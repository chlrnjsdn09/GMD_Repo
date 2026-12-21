using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>하단 툴바의 섹션 = 에디터 모드</summary>
public enum EditorSection { Build, Transform, Delete }

/// <summary>
/// 레벨 에디터의 중심. 현재 섹션, 입력 해석(PC 마우스/키보드 + 모바일 터치), 레벨 데이터 수정을 맡습니다.
/// 레벨을 바꾸는 모든 조작은 여기를 거쳐 CustomLevel 데이터, 화면 오브젝트, 실행 취소 기록을 함께 갱신합니다.
/// </summary>
public class EditorController : MonoBehaviour
{
    const string MoveStepKey = "GMD.Editor.MoveStep";
    const string RotateStepKey = "GMD.Editor.RotateStep";
    /// <summary>이 거리(px) 이하로 움직이고 떼면 탭, 넘으면 드래그</summary>
    const float TapThreshold = 10f;
    const float WheelZoomStep = 0.88f;

    public static readonly int[] MoveStepOptions = { 20, 4, 2, 1 };   // 5칸, 1칸, 0.5칸, 0.25칸 (1/4칸 단위)
    public static readonly int[] RotateStepOptions = { 90, 45, 15 };

    [Header("Data")]
    public ObjectCatalog catalog;

    [Header("Scene")]
    [Tooltip("배치한 오브젝트가 생성될 부모")]
    public Transform objectsRoot;
    [Tooltip("바닥이 생성될 부모")]
    public Transform groundRoot;
    public EditorGrid grid;
    public EditorCamera editorCamera;
    public EditorSelection selection;

    [Header("UI")]
    public EditorUI ui;
    public EditorToolbar toolbar;

    public CustomLevel Level { get; private set; }
    public UndoStack History { get; } = new UndoStack();
    public bool Dirty { get; private set; }
    public EditorSection Section { get; private set; } = EditorSection.Build;

    /// <summary>설치 섹션에서 놓을 오브젝트 ID (에디터를 나갈 때까지 기억)</summary>
    public int BuildObjectId
    {
        get
        {
            if (catalog.Get(buildObjectId) == null && catalog.objects.Count > 0) buildObjectId = catalog.objects[0].id;
            return buildObjectId;
        }
        set { buildObjectId = value; BuildSettingsChanged?.Invoke(); }
    }
    /// <summary>설치 섹션의 "놓을 방향" (회전 가능한 오브젝트만)</summary>
    public int BuildRotation
    {
        get { return buildRotation; }
        set { buildRotation = PlacedObject.NormalizeAngle(value); BuildSettingsChanged?.Invoke(); }
    }
    /// <summary>이동 간격 (1/4칸 단위)</summary>
    public int MoveStepUnits
    {
        get { return moveStepUnits; }
        set { moveStepUnits = value; PlayerPrefs.SetInt(MoveStepKey, value); }
    }
    public int RotateStep
    {
        get { return rotateStep; }
        set { rotateStep = value; PlayerPrefs.SetInt(RotateStepKey, value); }
    }
    /// <summary>삭제 섹션의 빠른 지우기 (누르는 오브젝트를 바로 지움)</summary>
    public bool QuickErase { get; set; }

    public event Action LevelChanged;
    public event Action SectionChanged;
    public event Action BuildSettingsChanged;

    // 놓을 오브젝트/방향은 테스트 플레이를 다녀와도 유지 (에디터를 나가면 초기화)
    static int buildObjectId = -1;
    static int buildRotation;
    int moveStepUnits;
    int rotateStep;

    readonly Dictionary<PlacedObject, GameObject> instances = new Dictionary<PlacedObject, GameObject>();

    // 진행 중인 위치/각도 편집 (방향 버튼 누르고 있기, 끌어서 이동을 실행 취소 1번으로 묶음)
    PlacedObject editTarget;
    TransformCommand.State editBefore;

    // 진행 중인 묶음 설치/지우기
    List<PlacedObject> batch;
    bool batchIsAdd;

    // 포인터 상태
    enum DragMode { None, Pan, MoveObject }
    bool pointerActive;      // 그리드 위에서 시작한 입력이 진행 중
    bool pointerOverUI;      // UI 위에서 시작한 입력
    bool pointerMoved;
    bool pointerMulti;       // 두 손가락이 닿았던 적이 있으면 탭이 아님
    Vector2 pointerStart, pointerLast;
    DragMode dragMode;
    bool canDragSelected;
    Vector2Int dragStartUnits;
    Vector2 dragGrabOffset;
    Vector2Int lastPaintCell;
    bool mousePanning;
    Vector2 mousePanLast;
    int touchId = -1;
    bool pinchValid;
    float pinchLastDist;
    Vector2 pinchLastMid;

    GameObject preview;
    int previewId = -1;
    int previewRot = -1;

    readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    PointerEventData uiPointer;

    // ───────────────────────── 시작 ─────────────────────────

    void Awake()
    {
        moveStepUnits = PlayerPrefs.GetInt(MoveStepKey, PlacedObject.UnitsPerCell);
        if (Array.IndexOf(MoveStepOptions, moveStepUnits) < 0) moveStepUnits = PlacedObject.UnitsPerCell;
        rotateStep = PlayerPrefs.GetInt(RotateStepKey, 90);
        if (Array.IndexOf(RotateStepOptions, rotateStep) < 0) rotateStep = 90;
        selection.Init(this);
    }

    void Start()
    {
        Level = LevelStorage.Load(GameSession.CustomLevelId);
        if (Level == null)
        {
            // 05.Editor를 바로 연 경우: 새 레벨을 만들어 시작
            Level = LevelStorage.CreateNew();
            GameSession.CustomLevelId = Level.id;
        }

        LevelBuilder.Clear(groundRoot);
        LevelBuilder.SpawnGround(catalog, groundRoot, LevelBuilder.GroundLeft, editorCamera.maxX + 50f);
        RebuildAll();

        if (GameSession.HasEditorCamera) editorCamera.Restore(GameSession.EditorCameraPosition, GameSession.EditorCameraSize);
        else editorCamera.ResetView();

        Dirty = false;
        SetSection(Section);
        LevelChanged?.Invoke();
        BuildSettingsChanged?.Invoke();
    }

    void RebuildAll()
    {
        LevelBuilder.Clear(objectsRoot);
        instances.Clear();
        grid.Clear();
        foreach (var o in Level.objects)
        {
            if (catalog.Get(o.id) == null) continue;
            instances[o] = LevelBuilder.Spawn(catalog, o, objectsRoot);
            grid.Add(o);
            RefreshGroupLabel(o);
        }
    }

    /// <summary>그룹 번호가 있는 오브젝트 위에 작은 숫자를 띄웁니다 (텔레포트 짝, 토글 대상 확인용).</summary>
    void RefreshGroupLabel(PlacedObject o)
    {
        var go = GetInstance(o);
        if (go == null) return;
        var existing = go.transform.Find("GroupLabel");
        if (o.group <= 0 && !o.freeFly)
        {
            if (existing != null) Destroy(existing.gameObject);
            return;
        }
        TMPro.TextMeshPro label;
        if (existing == null)
        {
            var labelGo = new GameObject("GroupLabel");
            labelGo.transform.SetParent(go.transform, false);
            label = labelGo.AddComponent<TMPro.TextMeshPro>();
            label.fontSize = 3f;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.color = Color.white;
            label.outlineWidth = 0.25f;
            label.outlineColor = Color.black;
            label.rectTransform.sizeDelta = new Vector2(1f, 0.5f);
            label.GetComponent<MeshRenderer>().sortingOrder = 70;
        }
        else label = existing.GetComponent<TMPro.TextMeshPro>();
        // 그룹 번호, 자유 비행 포탈이면 "FREE"
        label.text = o.group > 0 && o.freeFly ? $"{o.group} FREE" : o.group > 0 ? o.group.ToString() : "FREE";
        label.transform.position = go.transform.position + new Vector3(0.28f, 0.3f, 0f);
        label.transform.rotation = Quaternion.identity;
    }

    public GameObject GetInstance(PlacedObject o)
    {
        GameObject go;
        return o != null && instances.TryGetValue(o, out go) ? go : null;
    }

    public int CountOf(int objectId)
    {
        int n = 0;
        foreach (var o in Level.objects) if (o.id == objectId) n++;
        return n;
    }

    // ───────────────────────── 섹션 ─────────────────────────

    public void SetSection(EditorSection section)
    {
        if (editTarget != null) EndTransformEdit();
        FinishBatch();
        Section = section;
        if (section == EditorSection.Build) selection.RefreshHighlight();
        UpdatePreview(null);
        SectionChanged?.Invoke();
    }

    // ───────────────────────── 데이터 수정 (실행 취소 기록 없음, 명령에서 호출) ─────────────────────────

    public void AddObjectRaw(PlacedObject o)
    {
        if (!Level.objects.Contains(o)) Level.objects.Add(o);
        if (!instances.ContainsKey(o))
        {
            instances[o] = LevelBuilder.Spawn(catalog, o, objectsRoot);
            grid.Add(o);
            RefreshGroupLabel(o);
        }
        if (selection.Selected == o) selection.RefreshHighlight();
        MarkChanged();
    }

    public void RemoveObjectRaw(PlacedObject o)
    {
        if (selection.Selected == o) selection.Clear();
        Level.objects.Remove(o);
        GameObject go;
        if (instances.TryGetValue(o, out go))
        {
            Destroy(go);
            instances.Remove(o);
            grid.Remove(o);
        }
        MarkChanged();
    }

    public void SetTransformRaw(PlacedObject o, int x, int y, int rot)
    {
        var oldCell = PlacedObject.UnitsToCell(o.x, o.y);
        o.x = x;
        o.y = y;
        var entry = catalog.Get(o.id);
        o.rot = entry != null && entry.canRotate ? PlacedObject.NormalizeAngle(rot) : 0;
        grid.Reindex(o, oldCell);
        var go = GetInstance(o);
        if (go != null) LevelBuilder.Apply(catalog, o, go.transform);
        RefreshGroupLabel(o);
        MarkChanged();
    }

    public const int MaxGroup = 99;

    public void SetGroupRaw(PlacedObject o, int group)
    {
        group = Mathf.Clamp(group, 0, MaxGroup);
        if (o.group == group) return;
        o.group = group;
        var go = GetInstance(o);
        if (go != null) LevelObject.Ensure(go).group = group;
        RefreshGroupLabel(o);
        MarkChanged();
    }

    public void SetFreeFlyRaw(PlacedObject o, bool freeFly)
    {
        if (!CanToggleFreeFly(o)) freeFly = false;
        if (o.freeFly == freeFly) return;
        o.freeFly = freeFly;
        var go = GetInstance(o);
        if (go != null) LevelObject.Ensure(go).freeFly = freeFly;
        RefreshGroupLabel(o);
        MarkChanged();
    }

    /// <summary>천장·바닥 경계 옵션이 있는 오브젝트인지 (쉽, UFO, 웨이브, 스윙 포탈)</summary>
    public bool CanToggleFreeFly(PlacedObject o)
    {
        var entry = o != null ? catalog.Get(o.id) : null;
        var lo = entry != null && entry.prefab != null ? entry.prefab.GetComponent<LevelObject>() : null;
        return lo != null && LevelObject.HasBorderOption(lo.type);
    }

    /// <summary>선택한 모드 포탈의 경계 옵션을 켜고 끕니다 (실행 취소 1번).</summary>
    public void ToggleSelectedFreeFly() => EditOnce(() =>
    {
        var o = selection.Selected;
        SetFreeFlyRaw(o, !o.freeFly);
    });

    /// <summary>선택한 오브젝트의 그룹 번호를 바꿉니다 (실행 취소 1번).</summary>
    public void ChangeSelectedGroup(int delta) => EditOnce(() =>
    {
        var o = selection.Selected;
        SetGroupRaw(o, o.group + delta);
    });

    void MarkChanged()
    {
        Dirty = true;
        LevelChanged?.Invoke();
    }

    // ───────────────────────── 설치 ─────────────────────────

    /// <summary>칸 중앙에 현재 오브젝트를 놓습니다. 금지 구역이나 완전히 같은 겹침이면 null.</summary>
    PlacedObject TryPlace(Vector2Int cell)
    {
        var entry = catalog.Get(BuildObjectId);
        if (entry == null || !EditorGrid.IsBuildableCell(cell)) return null;
        var units = PlacedObject.CellCenterUnits(cell);
        var o = new PlacedObject(entry.id, units.x, units.y, entry.canRotate ? BuildRotation : 0);
        if (grid.HasExact(o)) return null;
        AddObjectRaw(o);
        return o;
    }

    void BeginBatch(bool isAdd)
    {
        FinishBatch();
        batch = new List<PlacedObject>();
        batchIsAdd = isAdd;
    }

    void FinishBatch()
    {
        if (batch == null) return;
        if (batch.Count > 0)
        {
            History.Push(new AddRemoveCommand(batch, batchIsAdd));
            // 방금 놓은 오브젝트는 자동 선택 → 바로 이동 섹션에서 다듬을 수 있음
            if (batchIsAdd) selection.Select(batch[batch.Count - 1]);
        }
        batch = null;
    }

    void PaintCell(Vector2Int cell)
    {
        var o = TryPlace(cell);
        if (o != null) batch.Add(o);
    }

    /// <summary>빠르게 끌어도 칸을 건너뛰지 않도록 두 칸 사이를 모두 칠합니다.</summary>
    void PaintLine(Vector2Int from, Vector2Int to)
    {
        int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            PaintCell(new Vector2Int(Mathf.RoundToInt(Mathf.Lerp(from.x, to.x, t)), Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, t))));
        }
    }

    // ───────────────────────── 삭제 ─────────────────────────

    public void DeleteObjects(List<PlacedObject> targets)
    {
        if (targets.Count == 0) return;
        var copy = new List<PlacedObject>(targets);
        foreach (var o in copy) RemoveObjectRaw(o);
        History.Push(new AddRemoveCommand(copy, false));
    }

    public void DeleteSelected()
    {
        if (selection.Selected != null) DeleteObjects(new List<PlacedObject> { selection.Selected });
    }

    public void DeleteAllOf(int objectId)
    {
        DeleteObjects(Level.objects.FindAll(o => o.id == objectId));
    }

    public void ClearLevel()
    {
        DeleteObjects(new List<PlacedObject>(Level.objects));
    }

    void EraseAt(Vector2 world)
    {
        var hits = grid.FindAt(world, catalog);
        if (hits.Count == 0) return;
        RemoveObjectRaw(hits[0]);
        batch.Add(hits[0]);
    }

    // ───────────────────────── 이동 / 회전 ─────────────────────────

    public void BeginTransformEdit()
    {
        if (editTarget != null) EndTransformEdit();
        editTarget = selection.Selected;
        if (editTarget != null) editBefore = TransformCommand.State.Of(editTarget);
    }

    public void EndTransformEdit()
    {
        if (editTarget == null) return;
        var after = TransformCommand.State.Of(editTarget);
        if (!after.Equals(editBefore)) History.Push(new TransformCommand(editTarget, editBefore, after));
        editTarget = null;
    }

    /// <summary>선택한 오브젝트를 옮깁니다 (BeginTransformEdit ~ EndTransformEdit 사이에서 호출). 바닥 아래/금지 구역으로는 안 감.</summary>
    public void MoveSelectedBy(int dxUnits, int dyUnits)
    {
        var o = selection.Selected;
        if (o == null) return;
        int x = o.x + dxUnits, y = o.y + dyUnits;
        if (!EditorGrid.IsAllowedUnits(x, o.y)) x = o.x;
        if (!EditorGrid.IsAllowedUnits(x, y)) y = o.y;
        if (x != o.x || y != o.y) SetTransformRaw(o, x, y, o.rot);
    }

    public void RotateSelectedBy(int degrees)
    {
        var o = selection.Selected;
        if (o == null || !CanRotateSelected) return;
        SetTransformRaw(o, o.x, o.y, o.rot + degrees);
    }

    public bool CanRotateSelected
    {
        get
        {
            var entry = selection.Selected != null ? catalog.Get(selection.Selected.id) : null;
            return entry != null && entry.canRotate;
        }
    }

    /// <summary>한 번에 끝나는 편집 (키보드, 회전 버튼, 칸에 맞추기)을 실행 취소 1번으로 기록</summary>
    public void EditOnce(Action edit)
    {
        if (selection.Selected == null) return;
        BeginTransformEdit();
        edit();
        EndTransformEdit();
    }

    public void ResetRotation() => EditOnce(() =>
    {
        var o = selection.Selected;
        SetTransformRaw(o, o.x, o.y, 0);
    });

    /// <summary>가장 가까운 칸 중앙으로 되돌립니다.</summary>
    public void SnapSelected() => EditOnce(() =>
    {
        var o = selection.Selected;
        var cell = EditorGrid.WorldToCell(o.WorldPosition);
        cell.x = Mathf.Max(cell.x, EditorGrid.FirstBuildableCellX);
        cell.y = Mathf.Max(cell.y, 0);
        var units = PlacedObject.CellCenterUnits(cell);
        SetTransformRaw(o, units.x, units.y, o.rot);
    });

    /// <summary>끌어서 이동: 이동 간격 단위로 맞춰지며 따라옵니다 (처음 위치 기준).</summary>
    void DragSelectedTo(Vector2 world)
    {
        var o = selection.Selected;
        if (o == null) return;
        int step = MoveStepUnits;
        Vector2 target = (world - dragGrabOffset) * PlacedObject.UnitsPerCell;
        int x = dragStartUnits.x + Mathf.RoundToInt((target.x - dragStartUnits.x) / step) * step;
        int y = dragStartUnits.y + Mathf.RoundToInt((target.y - dragStartUnits.y) / step) * step;
        while (x < EditorGrid.MinUnitsX) x += step;
        while (y < EditorGrid.MinUnitsY) y += step;
        if (x != o.x || y != o.y) SetTransformRaw(o, x, y, o.rot);
    }

    // ───────────────────────── 실행 취소 / 저장 / 나가기 / 테스트 ─────────────────────────

    public void Undo()
    {
        CancelPointer();
        History.Undo(this);
    }

    public void Redo()
    {
        CancelPointer();
        History.Redo(this);
    }

    public bool Save()
    {
        CancelPointer();
        if (!LevelStorage.Save(Level)) return false;
        Dirty = false;
        LevelChanged?.Invoke();
        ui.ShowToast("Saved");
        return true;
    }

    public void RequestExit()
    {
        CancelPointer();
        if (!Dirty) { ExitNow(); return; }
        ui.confirmDialog.Show("Save changes before leaving?",
            ("Save & Exit", () => { if (Save()) ExitNow(); }),
            ("Don't Save", ExitNow),
            ("Cancel", null));
    }

    void ExitNow()
    {
        // 04.Custom이 이 레벨의 정보 패널을 바로 엽니다.
        GameSession.CustomLevelId = Level.id;
        GameSession.ClearEditorCamera();
        buildObjectId = -1;
        buildRotation = 0;
        SceneChanger.GoCustom();
    }

    public void TestPlay()
    {
        if (!Save()) return;
        GameSession.SaveEditorCamera(editorCamera.transform.position, editorCamera.Cam.orthographicSize);
        GameSession.SelectCustom(Level.Clone(), PlayRoute.EditorTest);
        SceneChanger.GoInGame();
    }

    void OnApplicationPause(bool paused)
    {
        // 모바일은 백그라운드에서 앱이 그냥 종료될 수 있어 자동 저장 (에디터는 포커스만 잃어도 호출되므로 제외)
        if (paused && Dirty && !Application.isEditor) Save();
    }

    // ───────────────────────── 입력 ─────────────────────────

    void Update()
    {
        if (ui.confirmDialog.IsOpen)
        {
            CancelPointer();
            UpdatePreview(null);
            return;
        }

        HandleKeyboard();
        if (!HandleTouch()) HandleMouse();
    }

    void HandleKeyboard()
    {
        var k = Keyboard.current;
        if (k == null) return;
        bool ctrl = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
        bool shift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;

        if (ctrl)
        {
            if (k.zKey.wasPressedThisFrame) Undo();
            else if (k.yKey.wasPressedThisFrame) Redo();
            else if (k.sKey.wasPressedThisFrame) Save();
            return;
        }

        if (k.digit1Key.wasPressedThisFrame) SetSection(EditorSection.Build);
        if (k.digit2Key.wasPressedThisFrame) SetSection(EditorSection.Transform);
        if (k.digit3Key.wasPressedThisFrame) SetSection(EditorSection.Delete);
        if (k.gKey.wasPressedThisFrame) { grid.ToggleLines(); ui.RefreshGridButton(); }
        if (k.deleteKey.wasPressedThisFrame) DeleteSelected();
        if (k.escapeKey.wasPressedThisFrame) RequestExit();

        if (selection.Selected == null) return;
        int step = shift ? 5 * PlacedObject.UnitsPerCell : MoveStepUnits;
        if (k.leftArrowKey.wasPressedThisFrame) EditOnce(() => MoveSelectedBy(-step, 0));
        if (k.rightArrowKey.wasPressedThisFrame) EditOnce(() => MoveSelectedBy(step, 0));
        if (k.upArrowKey.wasPressedThisFrame) EditOnce(() => MoveSelectedBy(0, step));
        if (k.downArrowKey.wasPressedThisFrame) EditOnce(() => MoveSelectedBy(0, -step));
        if (k.qKey.wasPressedThisFrame) EditOnce(() => RotateSelectedBy(RotateStep));
        if (k.eKey.wasPressedThisFrame) EditOnce(() => RotateSelectedBy(-RotateStep));
    }

    /// <summary>터치 입력을 처리했으면 true (그 프레임은 마우스 입력을 무시)</summary>
    bool HandleTouch()
    {
        var ts = Touchscreen.current;
        if (ts == null) return false;

        TouchControl first = null, second = null;
        int count = 0;
        foreach (var t in ts.touches)
        {
            if (!t.isInProgress) continue;
            if (count == 0) first = t; else if (count == 1) second = t;
            count++;
        }

        if (count == 0)
        {
            if (!pointerActive && !pointerOverUI) return false;
            // 손가락을 뗌
            if (pointerActive) EndPointer(pointerLast, true);
            pointerActive = pointerOverUI = false;
            touchId = -1;
            pinchValid = false;
            return true;
        }

        UpdatePreview(null);
        grid.HideCursor();

        if (count >= 2)
        {
            // 두 손가락: 핀치 확대/축소 + 가운데 지점으로 화면 이동. 진행 중이던 탭/끌기는 취소
            pointerMulti = true;
            if (editTarget != null) EndTransformEdit();
            Vector2 a = first.position.ReadValue(), b = second.position.ReadValue();
            float dist = Vector2.Distance(a, b);
            Vector2 mid = (a + b) / 2f;
            if (pinchValid && !pointerOverUI && dist > 1f)
            {
                editorCamera.ZoomAt(mid, pinchLastDist / dist);
                editorCamera.Pan(mid - pinchLastMid);
            }
            pinchValid = true;
            pinchLastDist = dist;
            pinchLastMid = mid;
            return true;
        }

        pinchValid = false;
        Vector2 pos = first.position.ReadValue();
        int id = first.touchId.ReadValue();
        if (!pointerActive && !pointerOverUI)
        {
            touchId = id;
            BeginPointer(pos, false);
            return true;
        }
        if (id != touchId)
        {
            // 두 손가락 중 하나를 뗀 뒤 남은 손가락: 기준점만 옮기고 탭으로 치지 않음
            touchId = id;
            pointerLast = pos;
            pointerMulti = true;
            return true;
        }
        if (pointerActive) DragPointer(pos, false);
        return true;
    }

    void HandleMouse()
    {
        var m = Mouse.current;
        if (m == null) return;
        Vector2 pos = m.position.ReadValue();
        bool overUI = IsOverUI(pos);

        // 휠 확대/축소
        float scroll = m.scroll.ReadValue().y;
        if (!overUI && Mathf.Abs(scroll) > 0.01f) editorCamera.ZoomAt(pos, scroll > 0f ? WheelZoomStep : 1f / WheelZoomStep);

        // 오른쪽/가운데 버튼 끌기: 화면 이동
        if ((m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame) && !overUI)
        {
            mousePanning = true;
            mousePanLast = pos;
        }
        if (mousePanning)
        {
            if (m.rightButton.isPressed || m.middleButton.isPressed)
            {
                editorCamera.Pan(pos - mousePanLast);
                mousePanLast = pos;
            }
            else mousePanning = false;
        }

        // 왼쪽 버튼: 섹션에 따라 설치/선택/지우기
        if (m.leftButton.wasPressedThisFrame)
        {
            if (overUI) pointerOverUI = true;
            else BeginPointer(pos, true);
        }
        else if (m.leftButton.isPressed)
        {
            if (pointerActive) DragPointer(pos, true);
        }
        else if (m.leftButton.wasReleasedThisFrame || pointerActive || pointerOverUI)
        {
            if (pointerActive) EndPointer(pos, true);
            pointerActive = pointerOverUI = false;
        }

        // 커서 칸 표시와 설치 미리보기
        if (overUI || mousePanning || dragMode == DragMode.MoveObject)
        {
            grid.HideCursor();
            UpdatePreview(null);
        }
        else
        {
            var cell = EditorGrid.WorldToCell(grid.ScreenToWorld(pos));
            bool valid = EditorGrid.IsBuildableCell(cell);
            grid.ShowCursor(cell, Section != EditorSection.Build || valid);
            UpdatePreview(Section == EditorSection.Build && valid ? (Vector2Int?)cell : null);
        }
    }

    void BeginPointer(Vector2 screen, bool isMouse)
    {
        if (IsOverUI(screen))
        {
            pointerOverUI = true;
            return;
        }

        pointerActive = true;
        pointerMoved = false;
        pointerMulti = false;
        pointerStart = pointerLast = screen;
        dragMode = DragMode.None;
        Vector2 world = grid.ScreenToWorld(screen);

        // 선택한 오브젝트 위에서 시작한 끌기는 오브젝트 이동 (이동 섹션)
        canDragSelected = Section == EditorSection.Transform && selection.Selected != null
                          && grid.FindAt(world, catalog).Contains(selection.Selected);

        if (!isMouse) return;
        // PC: 누르는 즉시 설치/지우기, 끌면 연속
        if (Section == EditorSection.Build)
        {
            BeginBatch(true);
            lastPaintCell = EditorGrid.WorldToCell(world);
            PaintCell(lastPaintCell);
        }
        else if (Section == EditorSection.Delete && QuickErase)
        {
            BeginBatch(false);
            EraseAt(world);
        }
    }

    void DragPointer(Vector2 screen, bool isMouse)
    {
        Vector2 world = grid.ScreenToWorld(screen);
        if (!pointerMoved && (screen - pointerStart).magnitude > TapThreshold)
        {
            pointerMoved = true;
            if (canDragSelected)
            {
                dragMode = DragMode.MoveObject;
                BeginTransformEdit();
                var o = selection.Selected;
                dragStartUnits = new Vector2Int(o.x, o.y);
                dragGrabOffset = grid.ScreenToWorld(pointerStart) - o.WorldPosition;
            }
            else if (!isMouse)
            {
                dragMode = DragMode.Pan;   // 모바일: 한 손가락 끌기 = 화면 이동
            }
        }

        if (dragMode == DragMode.MoveObject) DragSelectedTo(world);
        else if (dragMode == DragMode.Pan) editorCamera.Pan(screen - pointerLast);
        else if (isMouse && batch != null)
        {
            if (batchIsAdd)
            {
                var cell = EditorGrid.WorldToCell(world);
                if (cell != lastPaintCell)
                {
                    PaintLine(lastPaintCell, cell);
                    lastPaintCell = cell;
                }
            }
            else EraseAt(world);
        }
        pointerLast = screen;
    }

    void EndPointer(Vector2 screen, bool isMouse)
    {
        pointerActive = false;
        if (dragMode == DragMode.MoveObject) EndTransformEdit();
        else if (batch != null) FinishBatch();
        else if (!pointerMoved && !pointerMulti) Tap(grid.ScreenToWorld(screen), isMouse);
        dragMode = DragMode.None;
    }

    /// <summary>탭/클릭: 설치 섹션은 놓기(모바일), 이동/삭제 섹션은 선택(겹치면 순환), 빠른 지우기는 바로 지움</summary>
    void Tap(Vector2 world, bool isMouse)
    {
        switch (Section)
        {
            case EditorSection.Build:
                if (isMouse) return;   // PC는 누르는 순간 이미 놓음
                BeginBatch(true);
                PaintCell(EditorGrid.WorldToCell(world));
                FinishBatch();
                break;

            case EditorSection.Delete when QuickErase:
                BeginBatch(false);
                EraseAt(world);
                FinishBatch();
                break;

            default:
                selection.SelectCycle(grid.FindAt(world, catalog));
                break;
        }
    }

    /// <summary>실행 취소/저장/확인창 등으로 진행 중인 입력을 끝냅니다.</summary>
    void CancelPointer()
    {
        if (editTarget != null) EndTransformEdit();
        FinishBatch();
        pointerActive = false;
        dragMode = DragMode.None;
    }

    bool IsOverUI(Vector2 screen)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        if (uiPointer == null) uiPointer = new PointerEventData(es);
        uiPointer.position = screen;
        uiHits.Clear();
        es.RaycastAll(uiPointer, uiHits);
        return uiHits.Count > 0;
    }

    // ───────────────────────── 설치 미리보기 (PC) ─────────────────────────

    void UpdatePreview(Vector2Int? cell)
    {
        var entry = catalog.Get(BuildObjectId);
        if (cell == null || entry == null || entry.prefab == null)
        {
            if (preview) preview.SetActive(false);
            return;
        }

        int rot = entry.canRotate ? BuildRotation : 0;
        if (preview == null || previewId != entry.id)
        {
            if (preview) Destroy(preview);
            preview = Instantiate(entry.prefab, transform);
            preview.name = "Preview";
            foreach (var col in preview.GetComponentsInChildren<Collider2D>()) col.enabled = false;
            foreach (var sr in preview.GetComponentsInChildren<SpriteRenderer>())
            {
                var c = sr.color;
                c.a *= 0.45f;
                sr.color = c;
                sr.sortingOrder += 50;
            }
            previewId = entry.id;
            previewRot = -1;
        }
        preview.SetActive(true);
        preview.transform.position = new Vector3(cell.Value.x + 0.5f, cell.Value.y + 0.5f, 0f);
        if (previewRot != rot)
        {
            preview.transform.rotation = Quaternion.Euler(0f, 0f, rot);
            previewRot = rot;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 월드 ↔ 칸 좌표 변환, 격자선 표시와 켜기/끄기, 칸별 오브젝트 목록, 설치 금지 구역, 커서 칸 표시.
/// 1칸 = 1유닛, 바닥 위 첫 줄이 y = 0.
/// </summary>
public class EditorGrid : MonoBehaviour
{
    const string ShowGridKey = "GMD.Editor.ShowGrid";

    /// <summary>이 칸부터 설치 가능 (스폰 x=0과 그 앞 몇 칸은 금지 구역)</summary>
    public const int FirstBuildableCellX = 5;
    /// <summary>오브젝트 중심의 최소 위치 (1/4칸 단위): 첫 설치 가능 칸 중앙, 바닥 위 첫 줄 중앙</summary>
    public static readonly int MinUnitsX = FirstBuildableCellX * PlacedObject.UnitsPerCell + PlacedObject.UnitsPerCell / 2;
    public static readonly int MinUnitsY = PlacedObject.UnitsPerCell / 2;

    public Camera cam;
    [Tooltip("Draw Mode = Tiled 격자선 스프라이트. 카메라를 따라 움직입니다.")]
    public SpriteRenderer gridLines;
    [Tooltip("커서가 있는 칸 표시")]
    public SpriteRenderer cursor;
    public Color cursorValidColor = new Color(1f, 1f, 1f, 0.22f);
    public Color cursorInvalidColor = new Color(1f, 0.25f, 0.25f, 0.3f);

    public bool ShowLines { get; private set; } = true;

    readonly Dictionary<Vector2Int, List<PlacedObject>> cells = new Dictionary<Vector2Int, List<PlacedObject>>();

    void Awake()
    {
        if (cam == null) cam = Camera.main;
        ShowLines = PlayerPrefs.GetInt(ShowGridKey, 1) == 1;
        ApplyLines();
        HideCursor();
    }

    void LateUpdate()
    {
        if (gridLines == null || !gridLines.enabled) return;

        // 카메라에 보이는 범위만 덮도록 격자 스프라이트를 옮기고 늘립니다.
        // 크기와 중심을 정수(짝수 크기)로 맞춰 격자선이 항상 정수 좌표에 오게 합니다.
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;
        int width = EvenCeil(halfW * 2f + 4f);
        float bottom = Mathf.Max(0f, Mathf.Floor(c.y - halfH - 1f));
        float top = Mathf.Ceil(c.y + halfH + 1f);
        int height = EvenCeil(Mathf.Max(2f, top - bottom));
        gridLines.size = new Vector2(width, height);
        gridLines.transform.position = new Vector3(Mathf.Round(c.x), bottom + height / 2f, 0f);
    }

    static int EvenCeil(float v)
    {
        int n = Mathf.CeilToInt(v);
        return n % 2 == 0 ? n : n + 1;
    }

    // ───────── 격자선 켜기/끄기 (사용자 설정, 레벨 데이터와 무관) ─────────

    public void ToggleLines()
    {
        ShowLines = !ShowLines;
        PlayerPrefs.SetInt(ShowGridKey, ShowLines ? 1 : 0);
        PlayerPrefs.Save();
        ApplyLines();
    }

    void ApplyLines()
    {
        if (gridLines) gridLines.enabled = ShowLines;
    }

    // ───────── 좌표 ─────────

    public Vector2 ScreenToWorld(Vector2 screen)
    {
        return cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
    }

    public static Vector2Int WorldToCell(Vector2 world)
    {
        return new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
    }

    public static bool IsBuildableCell(Vector2Int cell)
    {
        return cell.x >= FirstBuildableCellX && cell.y >= 0;
    }

    /// <summary>오브젝트 중심이 바닥 위, 금지 구역 밖인지</summary>
    public static bool IsAllowedUnits(int ux, int uy)
    {
        return ux >= MinUnitsX && uy >= MinUnitsY;
    }

    // ───────── 커서 ─────────

    public void ShowCursor(Vector2Int cell, bool valid)
    {
        if (cursor == null) return;
        cursor.enabled = true;
        cursor.color = valid ? cursorValidColor : cursorInvalidColor;
        cursor.transform.position = new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
    }

    public void HideCursor()
    {
        if (cursor) cursor.enabled = false;
    }

    // ───────── 칸별 오브젝트 목록 ─────────

    static Vector2Int KeyOf(PlacedObject o) => PlacedObject.UnitsToCell(o.x, o.y);

    public void Clear() => cells.Clear();

    public void Add(PlacedObject o)
    {
        var key = KeyOf(o);
        List<PlacedObject> list;
        if (!cells.TryGetValue(key, out list))
        {
            list = new List<PlacedObject>();
            cells.Add(key, list);
        }
        list.Add(o);
    }

    public void Remove(PlacedObject o)
    {
        var key = KeyOf(o);
        List<PlacedObject> list;
        if (!cells.TryGetValue(key, out list)) return;
        list.Remove(o);
        if (list.Count == 0) cells.Remove(key);
    }

    /// <summary>위치를 바꾸기 전에 Remove, 바꾼 뒤에 Add 해야 합니다.</summary>
    public void Reindex(PlacedObject o, Vector2Int oldCell)
    {
        List<PlacedObject> list;
        if (cells.TryGetValue(oldCell, out list))
        {
            list.Remove(o);
            if (list.Count == 0) cells.Remove(oldCell);
        }
        Add(o);
    }

    /// <summary>같은 위치, 같은 오브젝트, 같은 각도가 이미 있는지</summary>
    public bool HasExact(PlacedObject candidate)
    {
        List<PlacedObject> list;
        if (!cells.TryGetValue(KeyOf(candidate), out list)) return false;
        foreach (var o in list)
            if (o != candidate && o.SameAs(candidate)) return true;
        return false;
    }

    /// <summary>
    /// 월드 위치를 덮는 오브젝트들 (나중에 놓은 것이 먼저). 콜라이더가 아니라
    /// 저장된 위치와 카탈로그의 선택 크기로 찾으므로 작은 가시 히트박스도 쉽게 고를 수 있습니다.
    /// </summary>
    public List<PlacedObject> FindAt(Vector2 world, ObjectCatalog catalog)
    {
        var result = new List<PlacedObject>();
        var center = WorldToCell(world);
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            List<PlacedObject> list;
            if (!cells.TryGetValue(new Vector2Int(center.x + dx, center.y + dy), out list)) continue;
            foreach (var o in list)
            {
                var entry = catalog.Get(o.id);
                Vector2 size = entry != null ? entry.selectSize : Vector2.one;
                Vector2 d = world - o.WorldPosition;
                if (Mathf.Abs(d.x) <= size.x / 2f && Mathf.Abs(d.y) <= size.y / 2f) result.Add(o);
            }
        }
        return result;
    }
}

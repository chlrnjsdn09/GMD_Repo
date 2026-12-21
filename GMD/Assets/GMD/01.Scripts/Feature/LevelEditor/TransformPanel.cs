using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 이동 섹션: 이동 간격(5/1/0.5/0.25칸), 방향 버튼(누르고 있으면 반복), 회전 간격(90/45/15°)과 회전 버튼,
/// 0°로, 칸에 맞추기, 위치/각도 표시. 선택이 없으면 버튼을 끄고 안내를 띄웁니다.
/// </summary>
public class TransformPanel : MonoBehaviour
{
    public EditorController editor;

    [Tooltip("EditorController.MoveStepOptions 순서 (5, 1, 0.5, 0.25칸)")]
    public Button[] moveStepButtons = new Button[4];
    public HoldButton upButton, downButton, leftButton, rightButton;

    [Tooltip("EditorController.RotateStepOptions 순서 (90, 45, 15°)")]
    public Button[] rotateStepButtons = new Button[3];
    public Button rotateLeftButton;   // 반시계
    public Button rotateRightButton;  // 시계
    public Button resetRotationButton;
    public Button snapButton;

    [Tooltip("그룹 번호: 토글 오브 대상, 텔레포트 입구/출구 짝")]
    public Button groupMinusButton;
    public Button groupPlusButton;
    public TMP_Text groupText;
    [Tooltip("쉽, UFO, 웨이브, 스윙 포탈의 천장·바닥 경계 켜기/끄기")]
    public Button borderButton;

    public TMP_Text infoText;
    [Tooltip("선택이 있을 때만 누를 수 있는 버튼 묶음")]
    public CanvasGroup controls;

    void Awake()
    {
        for (int i = 0; i < moveStepButtons.Length; i++)
        {
            int units = EditorController.MoveStepOptions[i];
            if (moveStepButtons[i]) moveStepButtons[i].onClick.AddListener(() => { editor.MoveStepUnits = units; Refresh(); });
        }
        for (int i = 0; i < rotateStepButtons.Length; i++)
        {
            int degrees = EditorController.RotateStepOptions[i];
            if (rotateStepButtons[i]) rotateStepButtons[i].onClick.AddListener(() => { editor.RotateStep = degrees; Refresh(); });
        }

        BindHold(upButton, 0, 1);
        BindHold(downButton, 0, -1);
        BindHold(leftButton, -1, 0);
        BindHold(rightButton, 1, 0);

        if (rotateLeftButton) rotateLeftButton.onClick.AddListener(() => editor.EditOnce(() => editor.RotateSelectedBy(editor.RotateStep)));
        if (rotateRightButton) rotateRightButton.onClick.AddListener(() => editor.EditOnce(() => editor.RotateSelectedBy(-editor.RotateStep)));
        if (resetRotationButton) resetRotationButton.onClick.AddListener(editor.ResetRotation);
        if (snapButton) snapButton.onClick.AddListener(editor.SnapSelected);
        if (groupMinusButton) groupMinusButton.onClick.AddListener(() => editor.ChangeSelectedGroup(-1));
        if (groupPlusButton) groupPlusButton.onClick.AddListener(() => editor.ChangeSelectedGroup(1));
        if (borderButton) borderButton.onClick.AddListener(editor.ToggleSelectedFreeFly);
    }

    void BindHold(HoldButton button, int dx, int dy)
    {
        if (button == null) return;
        button.Pressed += editor.BeginTransformEdit;
        button.Repeated += () => editor.MoveSelectedBy(dx * editor.MoveStepUnits, dy * editor.MoveStepUnits);
        button.Released += editor.EndTransformEdit;
    }

    void OnEnable()
    {
        editor.selection.Changed += Refresh;
        editor.LevelChanged += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        if (editor == null) return;
        editor.selection.Changed -= Refresh;
        editor.LevelChanged -= Refresh;
    }

    void Refresh()
    {
        var selected = editor.selection.Selected;
        bool has = selected != null;

        for (int i = 0; i < moveStepButtons.Length; i++)
            EditorUIStyle.SetHighlighted(moveStepButtons[i], EditorController.MoveStepOptions[i] == editor.MoveStepUnits);
        for (int i = 0; i < rotateStepButtons.Length; i++)
            EditorUIStyle.SetHighlighted(rotateStepButtons[i], EditorController.RotateStepOptions[i] == editor.RotateStep);

        if (controls)
        {
            controls.interactable = has;
            controls.alpha = has ? 1f : 0.45f;
        }
        bool canRotate = has && editor.CanRotateSelected;
        foreach (var b in new[] { rotateLeftButton, rotateRightButton, resetRotationButton })
            if (b) b.interactable = canRotate;

        if (groupText) groupText.text = has && selected.group > 0 ? $"Group {selected.group}" : "Group -";
        if (groupMinusButton) groupMinusButton.interactable = has && selected.group > 0;
        if (groupPlusButton) groupPlusButton.interactable = has && selected.group < EditorController.MaxGroup;
        if (borderButton)
        {
            bool canBorder = has && editor.CanToggleFreeFly(selected);
            borderButton.interactable = canBorder;
            EditorUIStyle.SetLabel(borderButton, !canBorder ? "Border -" : selected.freeFly ? "Border OFF" : "Border ON");
        }

        if (infoText)
        {
            if (!has) infoText.text = "Select an object";
            else
            {
                Vector2 p = selected.WorldPosition;
                infoText.text = $"X {Format(p.x)}  Y {Format(p.y)}  {selected.rot}°";
            }
        }
    }

    static string Format(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}

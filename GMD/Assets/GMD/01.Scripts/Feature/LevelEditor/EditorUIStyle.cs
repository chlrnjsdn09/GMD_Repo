using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>에디터 UI의 강조색과 버튼 표시 도우미.</summary>
public static class EditorUIStyle
{
    public static readonly Color Normal = new Color(0.93f, 0.95f, 1f, 1f);
    public static readonly Color Highlight = new Color(1f, 0.82f, 0.25f, 1f);
    public static readonly Color Dimmed = new Color(0.55f, 0.58f, 0.65f, 1f);

    /// <summary>선택된 탭/버튼은 강조색으로</summary>
    public static void SetHighlighted(Button button, bool on)
    {
        if (button == null) return;
        var image = button.targetGraphic as Image;
        if (image) image.color = on ? Highlight : Normal;
    }

    public static void SetDimmed(Button button, bool dimmed)
    {
        if (button == null) return;
        var image = button.targetGraphic as Image;
        if (image) image.color = dimmed ? Dimmed : Normal;
    }

    public static void SetLabel(Button button, string text)
    {
        if (button == null) return;
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label) label.text = text;
    }
}

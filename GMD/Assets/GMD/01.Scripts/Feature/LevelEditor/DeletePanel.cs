using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 삭제 섹션: 선택 삭제, 같은 오브젝트(같은 ID) 모두 삭제(개수 표시 + 확인창), 빠른 지우기, 레벨 전체 비우기.
/// 모두 실행 취소 1번으로 되돌릴 수 있습니다.
/// </summary>
public class DeletePanel : MonoBehaviour
{
    public EditorController editor;

    public Button deleteSelectedButton;
    public Button deleteAllSameButton;
    public Button quickEraseButton;
    public Button clearAllButton;
    public TMP_Text infoText;

    void Awake()
    {
        if (deleteSelectedButton) deleteSelectedButton.onClick.AddListener(editor.DeleteSelected);
        if (deleteAllSameButton) deleteAllSameButton.onClick.AddListener(AskDeleteAllSame);
        if (quickEraseButton) quickEraseButton.onClick.AddListener(() =>
        {
            editor.QuickErase = !editor.QuickErase;
            editor.selection.Clear();
            Refresh();
        });
        if (clearAllButton) clearAllButton.onClick.AddListener(AskClearAll);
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
        var entry = selected != null ? editor.catalog.Get(selected.id) : null;

        if (deleteSelectedButton) deleteSelectedButton.interactable = selected != null;
        if (deleteAllSameButton)
        {
            deleteAllSameButton.interactable = entry != null;
            EditorUIStyle.SetLabel(deleteAllSameButton, entry != null
                ? $"Delete all {entry.name} ({editor.CountOf(entry.id)})"
                : "Delete all same");
        }
        if (clearAllButton) clearAllButton.interactable = editor.Level != null && editor.Level.objects.Count > 0;
        EditorUIStyle.SetHighlighted(quickEraseButton, editor.QuickErase);
        EditorUIStyle.SetLabel(quickEraseButton, editor.QuickErase ? "Quick Erase: ON" : "Quick Erase: OFF");

        if (infoText)
        {
            infoText.text = editor.QuickErase ? "Tap objects to erase"
                : selected == null ? "Select an object"
                : entry != null ? entry.name : "";
        }
    }

    void AskDeleteAllSame()
    {
        var selected = editor.selection.Selected;
        var entry = selected != null ? editor.catalog.Get(selected.id) : null;
        if (entry == null) return;
        int count = editor.CountOf(entry.id);
        editor.ui.confirmDialog.Show($"Delete all {count} {entry.name} objects?",
            ("Delete", () => editor.DeleteAllOf(entry.id)),
            ("Cancel", null));
    }

    void AskClearAll()
    {
        editor.ui.confirmDialog.Show($"Remove all {editor.Level.objects.Count} objects from the level?",
            ("Clear", editor.ClearLevel),
            ("Cancel", null));
    }
}

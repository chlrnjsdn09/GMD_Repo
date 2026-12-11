using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상단 바: 나가기, 제목(저장 안 됨이면 *), 실행 취소/다시 실행, 그리드 켜기/끄기, 저장, 테스트. "저장됨" 알림과 확인창.
/// </summary>
public class EditorUI : MonoBehaviour
{
    public EditorController editor;
    public ConfirmDialog confirmDialog;

    [Header("Top Bar")]
    public Button exitButton;
    public TMP_Text titleText;
    public Button undoButton;
    public Button redoButton;
    public Button gridButton;
    public Button saveButton;
    public Button testButton;

    [Header("Toast")]
    public CanvasGroup toast;
    public TMP_Text toastText;

    Coroutine toastRoutine;

    void Awake()
    {
        exitButton.onClick.AddListener(editor.RequestExit);
        undoButton.onClick.AddListener(editor.Undo);
        redoButton.onClick.AddListener(editor.Redo);
        gridButton.onClick.AddListener(() => { editor.grid.ToggleLines(); RefreshGridButton(); });
        saveButton.onClick.AddListener(() => editor.Save());
        testButton.onClick.AddListener(editor.TestPlay);

        editor.LevelChanged += RefreshTitle;
        editor.History.Changed += RefreshHistory;
        if (toast) toast.alpha = 0f;
    }

    void Start()
    {
        RefreshTitle();
        RefreshHistory();
        RefreshGridButton();
    }

    void OnDestroy()
    {
        if (editor == null) return;
        editor.LevelChanged -= RefreshTitle;
        editor.History.Changed -= RefreshHistory;
    }

    void RefreshTitle()
    {
        if (titleText && editor.Level != null)
            titleText.text = editor.Dirty ? editor.Level.name + " *" : editor.Level.name;
    }

    void RefreshHistory()
    {
        undoButton.interactable = editor.History.CanUndo;
        redoButton.interactable = editor.History.CanRedo;
    }

    /// <summary>그리드가 꺼져 있으면 버튼을 흐리게</summary>
    public void RefreshGridButton()
    {
        EditorUIStyle.SetDimmed(gridButton, !editor.grid.ShowLines);
    }

    public void ShowToast(string message)
    {
        if (toast == null) return;
        if (toastText) toastText.text = message;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    IEnumerator ToastRoutine()
    {
        toast.alpha = 1f;
        yield return new WaitForSecondsRealtime(0.9f);
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            toast.alpha = 1f - t / 0.4f;
            yield return null;
        }
        toast.alpha = 0f;
        toastRoutine = null;
    }
}

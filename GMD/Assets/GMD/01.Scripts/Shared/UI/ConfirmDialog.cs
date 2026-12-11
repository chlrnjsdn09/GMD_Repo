using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 버튼 최대 3개짜리 확인창. 레벨 삭제, 같은 오브젝트 모두 삭제, 저장 안 하고 나가기 등에 씁니다.
/// 버튼을 누르면 창이 닫힌 뒤 해당 동작을 실행합니다.
/// </summary>
public class ConfirmDialog : MonoBehaviour
{
    public GameObject root;
    public TMP_Text messageText;
    public Button[] buttons = new Button[3];

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Hide();
    }

    /// <summary>예: Show("Delete?", ("Delete", DoDelete), ("Cancel", null))</summary>
    public void Show(string message, params (string label, Action action)[] options)
    {
        if (messageText) messageText.text = message;
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = buttons[i];
            if (button == null) continue;
            bool used = i < options.Length;
            button.gameObject.SetActive(used);
            button.onClick.RemoveAllListeners();
            if (!used) continue;

            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = options[i].label;
            var action = options[i].action;
            button.onClick.AddListener(() =>
            {
                Hide();
                action?.Invoke();
            });
        }
        if (root) root.SetActive(true);
    }

    public void Hide()
    {
        if (root) root.SetActive(false);
    }
}

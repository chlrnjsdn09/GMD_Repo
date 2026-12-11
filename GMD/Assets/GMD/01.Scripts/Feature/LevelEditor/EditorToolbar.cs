using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 하단 툴바: 왼쪽 섹션 탭 3개(설치, 이동, 삭제), 오른쪽에 열린 섹션의 패널. 접기 버튼으로 화면을 넓게 씁니다.
/// </summary>
public class EditorToolbar : MonoBehaviour
{
    public EditorController editor;

    [Tooltip("Build, Transform, Delete 순서")]
    public Button[] tabs = new Button[3];
    public GameObject[] panels = new GameObject[3];

    [Header("Collapse")]
    [Tooltip("접으면 숨길 툴바 본체")]
    public GameObject body;
    public Button collapseButton;
    public Button expandButton;

    void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            var section = (EditorSection)i;
            if (tabs[i]) tabs[i].onClick.AddListener(() => editor.SetSection(section));
        }
        if (collapseButton) collapseButton.onClick.AddListener(() => SetCollapsed(true));
        if (expandButton) expandButton.onClick.AddListener(() => SetCollapsed(false));
        editor.SectionChanged += Refresh;
        SetCollapsed(false);
        Refresh();
    }

    void OnDestroy()
    {
        if (editor) editor.SectionChanged -= Refresh;
    }

    void Refresh()
    {
        int current = (int)editor.Section;
        for (int i = 0; i < tabs.Length; i++)
        {
            EditorUIStyle.SetHighlighted(tabs[i], i == current);
            if (panels[i]) panels[i].SetActive(i == current);
        }
    }

    public void SetCollapsed(bool collapsed)
    {
        if (body) body.SetActive(!collapsed);
        if (expandButton) expandButton.gameObject.SetActive(collapsed);
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 내가 만든 레벨 목록 (최근 수정순). 맨 위 "새 레벨" 버튼은 기본값으로 레벨을 만들어 저장하고 정보 패널을 엽니다.
/// </summary>
public class CustomLevelListUI : MonoBehaviour
{
    [HideInInspector] public CustomMenuUI menu;

    public Button newLevelButton;
    public Button backButton;
    [Tooltip("항목이 생성될 부모 (ScrollRect의 Content)")]
    public Transform content;
    [Tooltip("복제해서 쓰는 항목 원본 (비활성 상태로 둠)")]
    public CustomLevelItem itemTemplate;
    public TMP_Text emptyText;

    readonly List<CustomLevelItem> items = new List<CustomLevelItem>();

    void Awake()
    {
        if (newLevelButton) newLevelButton.onClick.AddListener(CreateLevel);
        if (backButton) backButton.onClick.AddListener(() => menu.ShowMain());
        if (itemTemplate) itemTemplate.gameObject.SetActive(false);
    }

    public void Refresh()
    {
        foreach (var item in items) Destroy(item.gameObject);
        items.Clear();

        var levels = LevelStorage.LoadAll();
        foreach (var level in levels)
        {
            var item = Instantiate(itemTemplate, content);
            item.gameObject.SetActive(true);
            item.Bind(level, () => menu.ShowInfo(level));
            items.Add(item);
        }
        if (emptyText) emptyText.gameObject.SetActive(levels.Count == 0);
    }

    void CreateLevel()
    {
        menu.ShowInfo(LevelStorage.CreateNew());
    }
}

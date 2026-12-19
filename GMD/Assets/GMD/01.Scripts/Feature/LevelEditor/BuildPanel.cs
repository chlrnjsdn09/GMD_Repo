using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설치 섹션 팔레트. ObjectCatalog에서 카테고리 탭과 오브젝트 버튼을 자동으로 만듭니다.
/// 카테고리가 2개 이상일 때만 탭 줄을 보여 주고, 그 전에는 모든 오브젝트를 한 줄에 보여 줍니다.
/// </summary>
public class BuildPanel : MonoBehaviour
{
    public EditorController editor;

    [Header("Category Tabs")]
    public GameObject categoryRow;
    public Button categoryTemplate;

    [Header("Objects")]
    public Transform objectRow;
    [Tooltip("버튼이 많을 때 가로 스크롤 (없어도 됨). 카테고리를 바꾸면 맨 앞으로")]
    public ScrollRect objectScroll;
    [Tooltip("자식 \"Icon\"(Image)을 가진 버튼 원본. 비활성 상태로 둠")]
    public Button objectTemplate;

    [Tooltip("놓을 방향: 누를 때마다 90°씩. 회전할 수 없는 오브젝트면 숨김")]
    public Button rotationButton;

    // 마지막으로 연 카테고리 (테스트 플레이를 다녀와도 유지)
    static int lastCategoryId = int.MinValue;

    readonly List<(Button button, int categoryId)> categoryButtons = new List<(Button, int)>();
    readonly List<(Button button, ObjectCatalog.Entry entry)> objectButtons = new List<(Button, ObjectCatalog.Entry)>();
    bool built;

    void Awake()
    {
        if (categoryTemplate) categoryTemplate.gameObject.SetActive(false);
        if (objectTemplate) objectTemplate.gameObject.SetActive(false);
        if (rotationButton) rotationButton.onClick.AddListener(() => editor.BuildRotation += 90);
    }

    void OnEnable()
    {
        if (!built) Build();
        editor.BuildSettingsChanged += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        if (editor) editor.BuildSettingsChanged -= Refresh;
    }

    void Build()
    {
        built = true;
        var catalog = editor.catalog;

        // 오브젝트가 실제로 있는 카테고리만 탭으로
        var usedCategories = new List<int>();
        foreach (var entry in catalog.objects)
            if (!usedCategories.Contains(entry.categoryId)) usedCategories.Add(entry.categoryId);

        bool showTabs = usedCategories.Count >= 2;
        if (categoryRow) categoryRow.SetActive(showTabs);
        if (showTabs)
        {
            foreach (int id in usedCategories)
            {
                var category = catalog.GetCategory(id);
                var button = Instantiate(categoryTemplate, categoryTemplate.transform.parent);
                button.gameObject.SetActive(true);
                EditorUIStyle.SetLabel(button, category != null ? category.name : $"Category {id}");
                int captured = id;
                button.onClick.AddListener(() =>
                {
                    lastCategoryId = captured;
                    Refresh();
                    if (objectScroll) objectScroll.horizontalNormalizedPosition = 0f;
                });
                categoryButtons.Add((button, id));
            }
            if (!usedCategories.Contains(lastCategoryId))
            {
                var current = catalog.Get(editor.BuildObjectId);
                lastCategoryId = current != null ? current.categoryId : usedCategories[0];
            }
        }

        foreach (var entry in catalog.objects)
        {
            var button = Instantiate(objectTemplate, objectRow);
            button.gameObject.SetActive(true);
            var icon = button.transform.Find("Icon");
            if (icon)
            {
                var image = icon.GetComponent<Image>();
                image.sprite = catalog.GetIcon(entry);
                image.preserveAspect = true;
                var sr = entry.prefab != null ? entry.prefab.GetComponentInChildren<SpriteRenderer>() : null;
                if (sr) image.color = sr.color;
            }
            EditorUIStyle.SetLabel(button, entry.name);
            var captured = entry;
            button.onClick.AddListener(() => editor.BuildObjectId = captured.id);
            objectButtons.Add((button, entry));
        }
    }

    void Refresh()
    {
        bool showTabs = categoryButtons.Count > 0;
        foreach (var (button, id) in categoryButtons) EditorUIStyle.SetHighlighted(button, id == lastCategoryId);

        foreach (var (button, entry) in objectButtons)
        {
            button.gameObject.SetActive(!showTabs || entry.categoryId == lastCategoryId);
            EditorUIStyle.SetHighlighted(button, entry.id == editor.BuildObjectId);
        }

        var selected = editor.catalog.Get(editor.BuildObjectId);
        if (rotationButton)
        {
            rotationButton.gameObject.SetActive(selected != null && selected.canRotate);
            EditorUIStyle.SetLabel(rotationButton, $"Dir {editor.BuildRotation}°");
        }
    }
}

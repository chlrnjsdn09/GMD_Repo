using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 04.Custom 씬의 패널 전환: 메인 → 크리에이트 레벨 리스트 → 레벨 정보.
/// 에디터나 커스텀 플레이에서 돌아오면 GameSession.CustomLevelId의 레벨 정보 패널을 바로 엽니다.
/// </summary>
public class CustomMenuUI : MonoBehaviour
{
    [Header("Panels")]
    public GameObject mainPanel;
    public CustomLevelListUI listPanel;
    public LevelInfoUI infoPanel;
    public ConfirmDialog confirmDialog;

    [Header("Main Panel")]
    public Button createButton;
    [Tooltip("온라인 공유는 범위 밖이라 비활성화")]
    public Button savedButton;
    public Button searchButton;
    public Button backButton;

    void Awake()
    {
        if (createButton) createButton.onClick.AddListener(ShowList);
        if (backButton) backButton.onClick.AddListener(SceneChanger.GoLobby);
        if (savedButton) savedButton.interactable = false;
        if (searchButton) searchButton.interactable = false;
        listPanel.menu = this;
        infoPanel.menu = this;
    }

    void Start()
    {
        var returning = LevelStorage.Load(GameSession.CustomLevelId);
        if (returning != null) ShowInfo(returning);
        else ShowMain();
    }

    void Update()
    {
        // ESC / Android 뒤로가기: 한 단계 뒤로
        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
        if (confirmDialog != null && confirmDialog.IsOpen) { confirmDialog.Hide(); return; }
        if (infoPanel.gameObject.activeSelf) ShowList();
        else if (listPanel.gameObject.activeSelf) ShowMain();
        else SceneChanger.GoLobby();
    }

    public void ShowMain()
    {
        GameSession.CustomLevelId = null;
        SetPanel(mainPanel);
    }

    public void ShowList()
    {
        GameSession.CustomLevelId = null;
        SetPanel(listPanel.gameObject);
        listPanel.Refresh();
    }

    public void ShowInfo(CustomLevel level)
    {
        GameSession.CustomLevelId = level.id;
        SetPanel(infoPanel.gameObject);
        infoPanel.Show(level);
    }

    void SetPanel(GameObject panel)
    {
        mainPanel.SetActive(panel == mainPanel);
        listPanel.gameObject.SetActive(panel == listPanel.gameObject);
        infoPanel.gameObject.SetActive(panel == infoPanel.gameObject);
    }
}

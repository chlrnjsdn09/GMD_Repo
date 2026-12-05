using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 레벨 선택: 이전/다음으로 넘기며 이름과 최고 진행률을 표시하고, StartBtn으로 InGame 시작.
/// </summary>
public class LevelSelectUI : MonoBehaviour
{
    public LevelDatabase database;

    [Header("UI")]
    public TMP_Text levelNameText;
    public TMP_Text bestProgressText;
    public Button prevButton;
    public Button nextButton;
    public Button startButton;
    public Button backButton;

    int index;

    void Awake()
    {
        if (prevButton) prevButton.onClick.AddListener(() => Move(-1));
        if (nextButton) nextButton.onClick.AddListener(() => Move(1));
        if (startButton) startButton.onClick.AddListener(StartLevel);
        if (backButton) backButton.onClick.AddListener(SceneChanger.GoLobby);
    }

    void Start()
    {
        int count = database != null ? database.Count : 0;
        index = count > 0 ? Mathf.Clamp(GameSession.SelectedIndex, 0, count - 1) : 0;
        Refresh();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.leftArrowKey.wasPressedThisFrame) Move(-1);
        if (keyboard.rightArrowKey.wasPressedThisFrame) Move(1);
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) StartLevel();
        if (keyboard.escapeKey.wasPressedThisFrame) SceneChanger.GoLobby();
    }

    void Move(int delta)
    {
        if (database == null || database.Count == 0) return;
        // 양 끝에서 반대쪽으로 넘어감
        index = (index + delta + database.Count) % database.Count;
        Refresh();
    }

    void Refresh()
    {
        LevelData level = database != null ? database.Get(index) : null;
        bool hasLevel = level != null;

        if (levelNameText) levelNameText.text = hasLevel ? level.levelName : "No Levels";
        if (bestProgressText)
            bestProgressText.text = hasLevel ? $"Best {Mathf.FloorToInt(GameSession.GetBestProgress(level) * 100f)}%" : "";

        bool canPage = hasLevel && database.Count > 1;
        if (prevButton) prevButton.interactable = canPage;
        if (nextButton) nextButton.interactable = canPage;
        if (startButton) startButton.interactable = hasLevel;
    }

    void StartLevel()
    {
        if (database == null || database.Count == 0) return;
        GameSession.Select(database, index);
        SceneChanger.GoInGame();
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 진행률 바, 시도 횟수, 일시정지 패널, 클리어 패널. 버튼은 GameManager 메서드에 연결됩니다.
/// </summary>
public class InGameUI : MonoBehaviour
{
    public GameManager game;

    [Header("HUD")]
    public TMP_Text levelNameText;
    public TMP_Text attemptText;
    public Image progressFill;
    public TMP_Text progressText;
    public Button pauseButton;

    [Header("Pause Panel")]
    public GameObject pausePanel;
    public Button resumeButton;
    public Button restartButton;
    public Button exitButton;
    [Tooltip("히트박스 표시 켜기/끄기")]
    public Button hitboxButton;

    [Header("Clear Panel")]
    public GameObject clearPanel;
    public TMP_Text clearInfoText;
    public Button clearRetryButton;
    public Button clearExitButton;

    void Awake()
    {
        if (pauseButton) pauseButton.onClick.AddListener(game.Pause);
        if (resumeButton) resumeButton.onClick.AddListener(game.Resume);
        if (restartButton) restartButton.onClick.AddListener(game.Restart);
        if (exitButton) exitButton.onClick.AddListener(game.ExitToLevelSelect);
        if (clearRetryButton) clearRetryButton.onClick.AddListener(game.Restart);
        if (clearExitButton) clearExitButton.onClick.AddListener(game.ExitToLevelSelect);
        if (hitboxButton) hitboxButton.onClick.AddListener(HitboxDisplay.Toggle);
        HidePanels();
    }

    void OnEnable()
    {
        HitboxDisplay.Changed += OnHitboxChanged;
        UpdateHitboxLabel();
    }

    void OnDisable()
    {
        HitboxDisplay.Changed -= OnHitboxChanged;
    }

    void OnHitboxChanged(bool _) => UpdateHitboxLabel();

    void UpdateHitboxLabel()
    {
        if (hitboxButton == null) return;
        var text = hitboxButton.GetComponentInChildren<TMP_Text>(true);
        if (text) text.text = HitboxDisplay.Visible ? "Hitbox ON" : "Hitbox OFF";
    }

    public void SetLevelName(string levelName)
    {
        if (levelNameText) levelNameText.text = levelName;
    }

    /// <summary>나가기 버튼 글자 (레벨 선택 / 레벨 정보 / 에디터)</summary>
    public void SetExitLabel(string label)
    {
        foreach (var button in new[] { exitButton, clearExitButton })
        {
            if (button == null) continue;
            var text = button.GetComponentInChildren<TMP_Text>(true);
            if (text) text.text = label;
        }
    }

    public void SetAttempt(int attempt)
    {
        if (attemptText) attemptText.text = $"Attempt {attempt}";
    }

    public void SetProgress(float progress)
    {
        if (progressFill) progressFill.fillAmount = progress;
        if (progressText) progressText.text = $"{Mathf.FloorToInt(progress * 100f)}%";
    }

    public void ShowPause(bool show)
    {
        if (pausePanel) pausePanel.SetActive(show);
        if (pauseButton) pauseButton.gameObject.SetActive(!show);
    }

    public void ShowClear(int attempts)
    {
        if (clearPanel) clearPanel.SetActive(true);
        if (pauseButton) pauseButton.gameObject.SetActive(false);
        if (clearInfoText) clearInfoText.text = $"Attempts: {attempts}";
    }

    public void HidePanels()
    {
        if (pausePanel) pausePanel.SetActive(false);
        if (clearPanel) clearPanel.SetActive(false);
        if (pauseButton) pauseButton.gameObject.SetActive(true);
    }
}

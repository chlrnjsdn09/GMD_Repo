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
        HidePanels();
    }

    public void SetLevelName(string levelName)
    {
        if (levelNameText) levelNameText.text = levelName;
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

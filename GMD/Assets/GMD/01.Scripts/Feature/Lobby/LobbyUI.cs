using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 로비: StartBtn → 레벨 선택, CustomBtn → 커스텀(04.Custom).
/// </summary>
public class LobbyUI : MonoBehaviour
{
    public Button startButton;
    public Button customButton;

    void Awake()
    {
        if (startButton) startButton.onClick.AddListener(SceneChanger.GoLevelSelect);
        if (customButton) customButton.onClick.AddListener(() =>
        {
            // 로비에서 들어가면 커스텀 메인 화면부터
            GameSession.CustomLevelId = null;
            SceneChanger.GoCustom();
        });
    }
}

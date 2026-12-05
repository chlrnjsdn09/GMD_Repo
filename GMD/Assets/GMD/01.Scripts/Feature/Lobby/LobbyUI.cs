using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 로비: StartBtn → 레벨 선택.
/// </summary>
public class LobbyUI : MonoBehaviour
{
    public Button startButton;

    void Awake()
    {
        if (startButton) startButton.onClick.AddListener(SceneChanger.GoLevelSelect);
    }
}

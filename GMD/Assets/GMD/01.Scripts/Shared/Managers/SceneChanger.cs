using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 씬 이동을 한 곳에서 관리합니다. 씬 이름 문자열은 여기에만 둡니다.
/// </summary>
public static class SceneChanger
{
    public const string LobbyScene = "01.Lobby";
    public const string LevelSelectScene = "02.LevelSelect";
    public const string InGameScene = "03.InGame";
    public const string CustomScene = "04.Custom";
    public const string EditorScene = "05.Editor";

    public static void GoLobby() => Load(LobbyScene);
    public static void GoLevelSelect() => Load(LevelSelectScene);
    public static void GoInGame() => Load(InGameScene);
    public static void GoCustom() => Load(CustomScene);
    public static void GoEditor() => Load(EditorScene);

    static void Load(string sceneName)
    {
        // 일시정지 중에 나가도 다음 씬이 멈춘 채로 시작하지 않도록 복구
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}

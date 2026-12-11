using UnityEngine;

/// <summary>어떤 경로로 InGame에 들어왔는지. 나가기 목적지와 기록 저장 여부가 달라집니다.</summary>
public enum PlayRoute
{
    /// <summary>공식 레벨 (레벨 선택 화면)</summary>
    Official,
    /// <summary>커스텀 레벨 플레이 (레벨 정보 화면)</summary>
    Custom,
    /// <summary>에디터 테스트 플레이 (기록 안 남김)</summary>
    EditorTest,
}

/// <summary>
/// 씬 사이로 선택한 레벨을 전달하고, 레벨별 최고 진행률을 저장합니다.
/// </summary>
public static class GameSession
{
    const string BestProgressKey = "GMD.BestProgress.";
    const string CustomBestProgressKey = "GMD.BestProgress.Custom.";

    public static int SelectedIndex { get; private set; }
    public static LevelData SelectedLevel { get; private set; }

    public static PlayRoute Route { get; private set; } = PlayRoute.Official;
    /// <summary>지금 다루는 커스텀 레벨 (플레이/테스트할 데이터)</summary>
    public static CustomLevel CustomLevel { get; private set; }
    /// <summary>지금 다루는 커스텀 레벨 ID. 04.Custom이 다시 열리면 이 레벨의 정보 패널을 띄웁니다.</summary>
    public static string CustomLevelId { get; set; }

    /// <summary>에디터 → 테스트 플레이 → 에디터 왕복 시 카메라 위치와 확대 유지</summary>
    public static bool HasEditorCamera { get; private set; }
    public static Vector3 EditorCameraPosition { get; private set; }
    public static float EditorCameraSize { get; private set; }

    public static void Select(LevelDatabase database, int index)
    {
        SelectedIndex = index;
        SelectedLevel = database != null ? database.Get(index) : null;
        Route = PlayRoute.Official;
        CustomLevel = null;
    }

    /// <summary>커스텀 레벨을 플레이(Custom) 또는 테스트(EditorTest)로 선택</summary>
    public static void SelectCustom(CustomLevel level, PlayRoute route)
    {
        CustomLevel = level;
        CustomLevelId = level != null ? level.id : null;
        Route = level != null ? route : PlayRoute.Official;
    }

    public static void SaveEditorCamera(Vector3 position, float size)
    {
        HasEditorCamera = true;
        EditorCameraPosition = position;
        EditorCameraSize = size;
    }

    public static void ClearEditorCamera()
    {
        HasEditorCamera = false;
    }

    /// <summary>0~1 사이 최고 진행률</summary>
    public static float GetBestProgress(LevelData level)
    {
        if (level == null) return 0f;
        return PlayerPrefs.GetFloat(BestProgressKey + level.Id, 0f);
    }

    /// <summary>기록을 갱신했으면 true</summary>
    public static bool SaveBestProgress(LevelData level, float progress)
    {
        if (level == null) return false;
        return SaveBest(BestProgressKey + level.Id, progress);
    }

    public static float GetCustomBestProgress(string levelId)
    {
        if (string.IsNullOrEmpty(levelId)) return 0f;
        return PlayerPrefs.GetFloat(CustomBestProgressKey + levelId, 0f);
    }

    public static bool SaveCustomBestProgress(string levelId, float progress)
    {
        if (string.IsNullOrEmpty(levelId)) return false;
        return SaveBest(CustomBestProgressKey + levelId, progress);
    }

    public static void ClearCustomBestProgress(string levelId)
    {
        if (string.IsNullOrEmpty(levelId)) return;
        PlayerPrefs.DeleteKey(CustomBestProgressKey + levelId);
    }

    static bool SaveBest(string key, float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (progress <= PlayerPrefs.GetFloat(key, 0f)) return false;
        PlayerPrefs.SetFloat(key, progress);
        PlayerPrefs.Save();
        return true;
    }
}

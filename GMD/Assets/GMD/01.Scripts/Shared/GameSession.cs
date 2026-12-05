using UnityEngine;

/// <summary>
/// 씬 사이로 선택한 레벨을 전달하고, 레벨별 최고 진행률을 저장합니다.
/// </summary>
public static class GameSession
{
    const string BestProgressKey = "GMD.BestProgress.";

    public static int SelectedIndex { get; private set; }
    public static LevelData SelectedLevel { get; private set; }

    public static void Select(LevelDatabase database, int index)
    {
        SelectedIndex = index;
        SelectedLevel = database != null ? database.Get(index) : null;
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
        progress = Mathf.Clamp01(progress);
        if (progress <= GetBestProgress(level)) return false;
        PlayerPrefs.SetFloat(BestProgressKey + level.Id, progress);
        PlayerPrefs.Save();
        return true;
    }
}

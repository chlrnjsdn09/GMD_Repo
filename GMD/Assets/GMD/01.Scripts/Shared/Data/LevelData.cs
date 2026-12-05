using UnityEngine;

/// <summary>
/// 레벨 1개 = 에셋 1개. 이름, BGM, 진행 속도, 맵 프리팹을 담습니다.
/// </summary>
[CreateAssetMenu(menuName = "GMD/Level Data", fileName = "LevelData")]
public class LevelData : ScriptableObject
{
    public string levelName = "New Level";
    public AudioClip bgm;
    [Tooltip("플레이어가 초당 이동하는 칸 수")]
    [Min(1f)] public float scrollSpeed = 10.4f;
    [Tooltip("Block/Spike/FinishLine 배치를 묶은 프리팹. LevelRoot 아래에 생성됩니다.")]
    public GameObject levelPrefab;

    /// <summary>PlayerPrefs 키 등에 쓰는 고유 ID (에셋 이름)</summary>
    public string Id => name;
}

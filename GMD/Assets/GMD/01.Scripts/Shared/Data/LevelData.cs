using UnityEngine;

/// <summary>
/// 레벨 1개 = 에셋 1개. 이름, BGM, 시작 배속, 맵 프리팹을 담습니다.
/// </summary>
[CreateAssetMenu(menuName = "GMD/Level Data", fileName = "LevelData")]
public class LevelData : ScriptableObject
{
    public string levelName = "New Level";
    public AudioClip bgm;
    [Tooltip("시작 배속. 가로 속도는 PhysicsTable의 속도 포탈 수치를 따릅니다.")]
    public SpeedType startSpeed = SpeedType.Normal;
    [Tooltip("Block/Spike/FinishLine 배치를 묶은 프리팹. LevelRoot 아래에 생성됩니다.")]
    public GameObject levelPrefab;

    /// <summary>PlayerPrefs 키 등에 쓰는 고유 ID (에셋 이름)</summary>
    public string Id => name;
}

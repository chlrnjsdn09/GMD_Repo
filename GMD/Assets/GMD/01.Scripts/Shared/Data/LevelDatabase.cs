using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 레벨 선택 화면이 읽는 LevelData 목록.
/// </summary>
[CreateAssetMenu(menuName = "GMD/Level Database", fileName = "LevelDatabase")]
public class LevelDatabase : ScriptableObject
{
    public List<LevelData> levels = new List<LevelData>();

    public int Count => levels.Count;

    public LevelData Get(int index)
    {
        if (levels.Count == 0) return null;
        return levels[Mathf.Clamp(index, 0, levels.Count - 1)];
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 커스텀 레벨이 고를 수 있는 내장 BGM 목록. 레벨 파일에는 번호(bgmIndex)만 저장됩니다.
/// </summary>
[CreateAssetMenu(menuName = "GMD/Bgm Catalog", fileName = "BgmCatalog")]
public class BgmCatalog : ScriptableObject
{
    [Serializable]
    public class Track
    {
        public string name;
        public AudioClip clip;
    }

    public List<Track> tracks = new List<Track>();

    public int Count => tracks.Count;

    public Track Get(int index)
    {
        return index >= 0 && index < tracks.Count ? tracks[index] : null;
    }

    public AudioClip GetClip(int index)
    {
        var track = Get(index);
        return track != null ? track.clip : null;
    }

    public string GetName(int index)
    {
        var track = Get(index);
        if (track == null) return "None";
        if (!string.IsNullOrEmpty(track.name)) return track.name;
        return track.clip != null ? track.clip.name : "None";
    }
}

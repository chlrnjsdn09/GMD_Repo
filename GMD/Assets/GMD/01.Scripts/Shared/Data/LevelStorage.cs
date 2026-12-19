using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 커스텀 레벨 파일 관리. persistentDataPath/CustomLevels/&lt;id&gt;.json 하나가 레벨 하나입니다.
/// 목록은 별도 인덱스 없이 폴더의 .json 파일을 읽어서 만듭니다.
/// </summary>
public static class LevelStorage
{
    const string FolderName = "CustomLevels";

    public static string Folder => Path.Combine(Application.persistentDataPath, FolderName);

    static string PathOf(string id) => Path.Combine(Folder, id + ".json");

    /// <summary>모든 레벨을 최근 수정순으로. 읽지 못하는 파일은 경고만 남기고 뺍니다.</summary>
    public static List<CustomLevel> LoadAll()
    {
        var result = new List<CustomLevel>();
        if (!Directory.Exists(Folder)) return result;

        foreach (var file in Directory.GetFiles(Folder, "*.json"))
        {
            var level = Read(file);
            if (level != null) result.Add(level);
        }
        result.Sort((a, b) => b.UpdatedAtUtc.CompareTo(a.UpdatedAtUtc));
        return result;
    }

    public static CustomLevel Load(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        string path = PathOf(id);
        return File.Exists(path) ? Read(path) : null;
    }

    public static bool Exists(string id)
    {
        return !string.IsNullOrEmpty(id) && File.Exists(PathOf(id));
    }

    /// <summary>
    /// 저장 시각을 갱신하고 저장합니다. .tmp 파일에 먼저 쓴 뒤 교체해서,
    /// 저장 중에 앱이 꺼져도 기존 파일이 깨지지 않습니다.
    /// </summary>
    public static bool Save(CustomLevel level)
    {
        if (level == null) return false;
        if (string.IsNullOrEmpty(level.id)) level.id = NewId();
        level.formatVersion = CustomLevel.CurrentFormatVersion;
        level.updatedAt = DateTime.UtcNow.ToString("o");

        try
        {
            Directory.CreateDirectory(Folder);
            string path = PathOf(level.id);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(level, true));
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, null);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Delete(path);
                    File.Move(tmp, path);
                }
            }
            else
            {
                File.Move(tmp, path);
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[LevelStorage] 저장 실패 ({level.id}): {e.Message}");
            return false;
        }
    }

    public static bool Delete(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        try
        {
            string path = PathOf(id);
            if (File.Exists(path)) File.Delete(path);
            GameSession.ClearCustomBestProgress(id);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[LevelStorage] 삭제 실패 ({id}): {e.Message}");
            return false;
        }
    }

    /// <summary>기본값으로 새 레벨을 만들어 바로 저장합니다.</summary>
    public static CustomLevel CreateNew()
    {
        var level = new CustomLevel
        {
            id = NewId(),
            name = NextDefaultName(),
            bgmIndex = 0,
            StartSpeed = CustomLevel.DefaultStartSpeed,
        };
        Save(level);
        return level;
    }

    public static string NewId()
    {
        return Guid.NewGuid().ToString("N").Substring(0, 16);
    }

    static string NextDefaultName()
    {
        var names = new HashSet<string>();
        foreach (var l in LoadAll()) names.Add(l.name);
        for (int i = 1; ; i++)
        {
            string name = $"My Level {i}";
            if (!names.Contains(name)) return name;
        }
    }

    static CustomLevel Read(string path)
    {
        try
        {
            var level = FromJson(File.ReadAllText(path));
            if (level == null) Debug.LogWarning($"[LevelStorage] 레벨 형식이 아니거나 더 새로운 형식이라 건너뜁니다: {path}");
            return level;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LevelStorage] 읽을 수 없는 파일이라 건너뜁니다: {path} ({e.Message})");
            return null;
        }
    }

    /// <summary>
    /// JSON 한 개를 읽어 현재 형식으로 바꿉니다. 레벨이 아니거나 지원하지 않는 새 형식이면 null.
    /// 버전 1 → 2: scrollSpeed(칸/초)는 버리고 1배속으로, 그룹은 모두 0.
    /// </summary>
    public static CustomLevel FromJson(string json)
    {
        var level = JsonUtility.FromJson<CustomLevel>(json);
        if (level == null || string.IsNullOrEmpty(level.id)) return null;
        if (level.formatVersion > CustomLevel.CurrentFormatVersion) return null;
        if (level.objects == null) level.objects = new List<PlacedObject>();

        if (level.formatVersion < 2)
        {
            level.StartSpeed = SpeedType.Normal;
            foreach (var o in level.objects) o.group = 0;
            level.formatVersion = 2;
        }
        level.StartSpeed = level.StartSpeed; // 범위를 벗어난 값은 가까운 배속으로
        return level;
    }
}

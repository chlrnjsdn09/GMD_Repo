using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 커스텀 레벨 1개 = JSON 파일 1개. JsonUtility로 그대로 저장됩니다.
/// </summary>
[Serializable]
public class CustomLevel
{
    public const int CurrentFormatVersion = 1;
    public const float DefaultScrollSpeed = 10.4f;

    public int formatVersion = CurrentFormatVersion;
    /// <summary>Guid로 만든 고유 문자열. 파일 이름과 최고 기록 키로도 씁니다.</summary>
    public string id;
    public string name = "New Level";
    /// <summary>BgmCatalog의 번호. 범위를 벗어나면 음악 없음.</summary>
    public int bgmIndex;
    public float scrollSpeed = DefaultScrollSpeed;
    /// <summary>마지막 저장 시각 (UTC, ISO 8601)</summary>
    public string updatedAt;
    public List<PlacedObject> objects = new List<PlacedObject>();

    public DateTime UpdatedAtUtc
    {
        get
        {
            DateTime t;
            return DateTime.TryParse(updatedAt, null, System.Globalization.DateTimeStyles.RoundtripKind, out t)
                ? t.ToUniversalTime()
                : DateTime.MinValue;
        }
    }

    public CustomLevel Clone()
    {
        return JsonUtility.FromJson<CustomLevel>(JsonUtility.ToJson(this));
    }
}

/// <summary>
/// 레벨에 놓인 오브젝트 하나. 위치는 1칸 = 4단위 정수라 0.25칸까지 오차 없이 저장됩니다.
/// </summary>
[Serializable]
public class PlacedObject
{
    /// <summary>1칸을 나누는 단위 수. 월드 위치 = (x, y) / UnitsPerCell</summary>
    public const int UnitsPerCell = 4;

    /// <summary>ObjectCatalog의 오브젝트 ID</summary>
    public int id;
    /// <summary>오브젝트 중심 위치 (1/4칸 단위). 바닥 위 첫 칸 중앙 = (2, 2)</summary>
    public int x;
    public int y;
    /// <summary>회전 각도 0~359, 반시계 방향</summary>
    public int rot;

    public PlacedObject() { }

    public PlacedObject(int id, int x, int y, int rot)
    {
        this.id = id;
        this.x = x;
        this.y = y;
        this.rot = NormalizeAngle(rot);
    }

    public Vector2 WorldPosition => new Vector2(x / (float)UnitsPerCell, y / (float)UnitsPerCell);

    /// <summary>칸 (cx, cy)의 중앙 위치를 단위 좌표로</summary>
    public static Vector2Int CellCenterUnits(Vector2Int cell)
    {
        return new Vector2Int(cell.x * UnitsPerCell + UnitsPerCell / 2, cell.y * UnitsPerCell + UnitsPerCell / 2);
    }

    /// <summary>단위 좌표가 들어 있는 칸</summary>
    public static Vector2Int UnitsToCell(int ux, int uy)
    {
        return new Vector2Int(Mathf.FloorToInt(ux / (float)UnitsPerCell), Mathf.FloorToInt(uy / (float)UnitsPerCell));
    }

    public static int NormalizeAngle(int angle)
    {
        angle %= 360;
        return angle < 0 ? angle + 360 : angle;
    }

    public bool SameAs(PlacedObject other)
    {
        return other != null && other.id == id && other.x == x && other.y == y && other.rot == rot;
    }
}

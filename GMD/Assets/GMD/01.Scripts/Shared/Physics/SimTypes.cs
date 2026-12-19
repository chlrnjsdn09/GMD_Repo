using UnityEngine;

/// <summary>게임모드. 저장 파일에는 쓰지 않습니다.</summary>
public enum GameMode { Cube, Ship, Ball, Wave, Ufo, Robot, Spider, Swing }

/// <summary>배속. 값은 레벨 파일(startSpeed)에 정수로 저장되므로 바꾸지 않습니다.</summary>
public enum SpeedType { Half = 0, Normal = 1, Double = 2, Triple = 3, Quadruple = 4 }

public static class SpeedLabels
{
    static readonly string[] labels = { "0.5x", "1x", "2x", "3x", "4x" };

    public static string Of(SpeedType speed) => labels[Mathf.Clamp((int)speed, 0, labels.Length - 1)];
}

public enum InteractableKind { None, Pad, Orb, Portal }

/// <summary>
/// 상호작용 오브젝트 종류. 프리팹(LevelObject)에 정수로 저장되므로 숫자를 바꾸거나 재사용하지 않습니다.
/// 100번대 패드, 200번대 오브, 300번대 이후 포탈.
/// </summary>
public enum InteractableType
{
    None = 0,

    PadYellow = 100,
    PadPink = 101,
    PadBlue = 102,
    PadRed = 103,
    PadSpider = 104,

    OrbYellow = 200,
    OrbPink = 201,
    OrbBlue = 202,
    OrbRed = 203,
    OrbGreen = 204,
    OrbBlack = 205,
    OrbDashGreen = 206,
    OrbDashPink = 207,
    OrbSpider = 208,
    OrbToggle = 209,
    OrbTeleport = 210,

    PortalCube = 300,
    PortalShip = 301,
    PortalBall = 302,
    PortalWave = 303,
    PortalUfo = 304,
    PortalRobot = 305,
    PortalSpider = 306,
    PortalSwing = 307,

    PortalGravityNormal = 320,
    PortalGravityFlip = 321,
    PortalGravityToggle = 322,

    PortalSpeedHalf = 340,
    PortalSpeedNormal = 341,
    PortalSpeedDouble = 342,
    PortalSpeedTriple = 343,
    PortalSpeedQuadruple = 344,

    PortalSizeMini = 360,
    PortalSizeNormal = 361,
    PortalMirrorOn = 362,
    PortalMirrorOff = 363,
    PortalDualOn = 364,
    PortalDualOff = 365,
    PortalTeleportIn = 366,
    PortalTeleportOut = 367,
}

public static class InteractableTypes
{
    public static InteractableKind KindOf(InteractableType type)
    {
        int v = (int)type;
        if (v >= 100 && v < 200) return InteractableKind.Pad;
        if (v >= 200 && v < 300) return InteractableKind.Orb;
        if (v >= 300) return InteractableKind.Portal;
        return InteractableKind.None;
    }

    /// <summary>모드 포탈이면 그 모드</summary>
    public static bool TryGetMode(InteractableType type, out GameMode mode)
    {
        int v = (int)type;
        if (v >= 300 && v <= 307)
        {
            mode = (GameMode)(v - 300);
            return true;
        }
        mode = GameMode.Cube;
        return false;
    }

    public static bool TryGetSpeed(InteractableType type, out SpeedType speed)
    {
        int v = (int)type;
        if (v >= 340 && v <= 344)
        {
            speed = (SpeedType)(v - 340);
            return true;
        }
        speed = SpeedType.Normal;
        return false;
    }
}

/// <summary>축 정렬 상자 (블록 단위)</summary>
public struct Aabb
{
    public float xMin, yMin, xMax, yMax;

    public Aabb(float xMin, float yMin, float xMax, float yMax)
    {
        this.xMin = xMin;
        this.yMin = yMin;
        this.xMax = xMax;
        this.yMax = yMax;
    }

    public static Aabb FromCenter(Vector2 center, Vector2 size)
    {
        return new Aabb(center.x - size.x / 2f, center.y - size.y / 2f, center.x + size.x / 2f, center.y + size.y / 2f);
    }

    public Vector2 Center => new Vector2((xMin + xMax) / 2f, (yMin + yMax) / 2f);
    public Vector2 Size => new Vector2(xMax - xMin, yMax - yMin);

    /// <summary>겹침 (경계만 닿는 것은 제외, eps만큼 안쪽까지 들어와야 겹침)</summary>
    public bool Overlaps(Aabb o, float eps = 0f)
    {
        return xMin < o.xMax - eps && xMax > o.xMin + eps && yMin < o.yMax - eps && yMax > o.yMin + eps;
    }

    public Aabb Expand(float x, float y) => new Aabb(xMin - x, yMin - y, xMax + x, yMax + y);
}

/// <summary>회전한 상자 (가시처럼 돌려 놓은 판정)</summary>
public struct Obb
{
    public Vector2 center;
    public Vector2 half;
    /// <summary>반시계 방향 각도 (도)</summary>
    public float angle;

    public Obb(Vector2 center, Vector2 size, float angle)
    {
        this.center = center;
        half = size / 2f;
        this.angle = angle;
    }

    public Aabb Bounds
    {
        get
        {
            float r = angle * Mathf.Deg2Rad;
            float c = Mathf.Abs(Mathf.Cos(r)), s = Mathf.Abs(Mathf.Sin(r));
            float ex = half.x * c + half.y * s;
            float ey = half.x * s + half.y * c;
            return new Aabb(center.x - ex, center.y - ey, center.x + ex, center.y + ey);
        }
    }

    /// <summary>분리축 검사로 AABB와 겹치는지 (eps만큼 안쪽까지 들어와야 겹침)</summary>
    public bool Overlaps(Aabb box, float eps = 0f)
    {
        if (!Bounds.Overlaps(box, eps)) return false;
        float r = angle * Mathf.Deg2Rad;
        if (Mathf.Abs(Mathf.Sin(r * 2f)) < 1e-5f) return true; // 0°/90°/180°/270°: 경계 상자가 곧 모양

        Vector2 boxCenter = box.Center;
        Vector2 boxHalf = box.Size / 2f;
        Vector2 ux = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        Vector2 uy = new Vector2(-ux.y, ux.x);
        Vector2 d = boxCenter - center;

        // OBB의 두 축 (AABB 축은 Bounds 검사로 이미 확인)
        return !Separated(ux, half.x, d, boxHalf, eps) && !Separated(uy, half.y, d, boxHalf, eps);
    }

    static bool Separated(Vector2 axis, float obbRadius, Vector2 d, Vector2 boxHalf, float eps)
    {
        float boxRadius = boxHalf.x * Mathf.Abs(axis.x) + boxHalf.y * Mathf.Abs(axis.y);
        return Mathf.Abs(Vector2.Dot(d, axis)) >= boxRadius + obbRadius - eps;
    }
}

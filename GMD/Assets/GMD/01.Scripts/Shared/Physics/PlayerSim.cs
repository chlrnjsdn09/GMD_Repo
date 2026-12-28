using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 이동 계산 전부. MonoBehaviour가 아닌 순수 C# 클래스라 Unity 씬 없이 테스트에서 틱을 돌릴 수 있습니다.
/// Step() 한 번이 1틱(1/240초)입니다.
///
/// 한 틱의 순서
///  1. 상호작용: 지금 위치에서 겹친 포탈 → 패드 → 오브(누름이 남아 있을 때) 순서로 발동
///  2. 모드 입력: 큐브 지상 점프, 볼 반전, UFO 점프 등
///  3. 힘: 중력, 쉽 추력 (패드, 오브, 착지 즉시 재점프로 속도가 정해진 틱에는 건너뜀)
///  4. 이동과 착지: 가로는 그대로, 세로는 중력 쪽 면(모드에 따라 반대쪽 면도)에서 멈춤
///  5. 사망 판정: 안쪽 판정이 블록에 끼거나, 가시 판정이 가시에 닿거나, 너무 멀리 떨어짐
///
/// 지상 첫 점프는 2단계에서 속도를 준 뒤 3단계 중력이 한 번 빠져 약 0.09블록 낮고,
/// 버퍼 입력(누른 채 착지), 패드, 오브는 초기 속도 그대로 첫 틱을 움직입니다.
///
/// y속도(Vel)는 중력 기준입니다: +는 중력 반대쪽(점프 방향). 화면 기준 세로 이동 = Vel × G × 틱당 계수.
/// </summary>
public class PlayerSim
{
    public const int TicksPerSecond = 240;
    public const float TickDt = 1f / TicksPerSecond;
    /// <summary>면에 닿았다고 보는 허용 오차 (블록)</summary>
    public const float Eps = 1e-3f;

    public readonly PhysicsTable Table;
    public SimWorld World;

    // ───────── 상태 ─────────

    /// <summary>몸 중심 (블록)</summary>
    public Vector2 Position;
    /// <summary>중력 기준 y속도 (Vel). +는 점프 방향</summary>
    public float Vel;
    /// <summary>중력 방향 부호. 정방향 +1, 반전 -1</summary>
    public int G = 1;
    public bool Mini { get; private set; }
    public SpeedType Speed = SpeedType.Normal;
    public GameMode Mode { get; private set; }
    public IPlayerMode ModeLogic { get; private set; }

    /// <summary>중력 쪽 면에 서 있음</summary>
    public bool Grounded;
    /// <summary>반대쪽 면에 닿아 있음 (쉽, 볼, UFO 등)</summary>
    public bool OnCeiling;

    /// <summary>이번 틱에 버튼을 누르고 있음</summary>
    public bool Held { get; private set; }
    /// <summary>이번 틱에 새로 누름</summary>
    public bool Pressed { get; private set; }

    public bool Dead { get; private set; }
    public string DeathReason { get; private set; }

    /// <summary>미러 포탈 상태 (화면 좌우 반전, 계산에는 영향 없음)</summary>
    public bool Mirrored;
    /// <summary>듀얼 포탈 상태. 두 번째 플레이어는 PlayerMovement가 만듭니다.</summary>
    public bool DualActive;

    /// <summary>
    /// 비행 모드 경계: 쉽, 볼, UFO, 웨이브, 스파이더, 스윙, 듀얼 포탈을 지나면 포탈 높이를 중심으로 바닥(BorderBottom)과
    /// 천장(BorderTop)이 생깁니다. 블록처럼 막지만 닿아도 죽지 않습니다. 자유 비행 포탈이나 다른 모드 포탈에서 사라집니다.
    /// </summary>
    public bool HasBorder { get; private set; }
    public float BorderBottom { get; private set; }
    public float BorderTop { get; private set; }

    public int TickCount { get; private set; }
    /// <summary>이번 틱에 순간이동함 (화면 보간 생략용)</summary>
    public bool TeleportedThisTick { get; private set; }
    /// <summary>이번 틱의 화면 기준 이동량 (블록)</summary>
    public Vector2 LastDelta { get; private set; }

    public bool IsDashing => dashing;
    public float DashAngle => dashAngle;

    // ───────── 틱 내부 상태 (모드 클래스가 씀) ─────────

    internal bool buffered;        // 아직 쓰지 않은 누름. 누르고 있는 동안만 유지
    internal bool skipForces;      // 이번 틱 3단계 생략 (로봇 등속 상승)
    internal int robotHoldTicks;
    internal bool robotRising;
    internal bool ignoreTerminal;  // UFO 검정 오브: 착지나 재점프 전까지 낙하 제한 무시

    bool prevHeld;
    bool launched;
    bool launchNext;
    bool dashing;
    bool dashPink;
    int dashHoldTicks;
    float dashAngle;

    readonly HashSet<int> used = new HashSet<int>();
    readonly List<SimObject> hits = new List<SimObject>();
    readonly List<SimObject> solids = new List<SimObject>();

    static readonly Comparison<SimObject> ByX = (a, b) =>
    {
        int c = a.bounds.xMin.CompareTo(b.bounds.xMin);
        return c != 0 ? c : a.index.CompareTo(b.index);
    };

    public PlayerSim(PhysicsTable table, SimWorld world)
    {
        Table = table != null ? table : PhysicsTable.CreateDefault();
        World = world ?? new SimWorld();
        SetModeImmediate(GameMode.Cube);
    }

    // ───────── 크기, 판정 ─────────

    public float Size => Mini ? Table.miniSize : Table.normalSize;
    public Aabb Body => Aabb.FromCenter(Position, new Vector2(Size, Size));

    public float HazardScale => Mode == GameMode.Wave ? Table.waveHitboxScale : Table.hazardHitboxScale;
    public Aabb HazardBox => Aabb.FromCenter(Position, Vector2.one * (Size * HazardScale));
    public Aabb InnerBox => Aabb.FromCenter(Position, Vector2.one * (Size * Table.innerHitboxScale));

    /// <summary>현재 배속에서 Vel 1당 세로 이동 (블록/틱)</summary>
    public float VerticalPerVel => Table.VerticalPerVel(Speed);
    public float HorizontalPerTick => Table.HorizontalPerTick(Speed);

    // ───────── 시작 ─────────

    public void Reset(Vector2 position, SpeedType speed, GameMode mode = GameMode.Cube, int gravity = 1, bool mini = false)
    {
        Position = position;
        Vel = 0f;
        G = gravity >= 0 ? 1 : -1;
        Mini = mini;
        Speed = speed;
        Grounded = OnCeiling = false;
        Held = Pressed = prevHeld = false;
        Dead = false;
        DeathReason = null;
        Mirrored = false;
        DualActive = false;
        TickCount = 0;
        TeleportedThisTick = false;
        LastDelta = Vector2.zero;
        buffered = skipForces = launched = launchNext = false;
        robotHoldTicks = 0;
        robotRising = false;
        ignoreTerminal = false;
        dashing = false;
        HasBorder = false;
        used.Clear();
        SetModeImmediate(mode);
    }

    /// <summary>듀얼 포탈: 같은 위치에서 중력만 반대인 두 번째 플레이어</summary>
    public PlayerSim CloneForDual()
    {
        var other = new PlayerSim(Table, World);
        other.Reset(Position, Speed, Mode, -G, Mini);
        other.Vel = Vel;
        other.Mirrored = Mirrored;
        other.DualActive = true;
        other.CopyBorderFrom(this);
        foreach (int i in used) other.used.Add(i);
        other.prevHeld = prevHeld;
        return other;
    }

    // ───────── 틱 ─────────

    public void Step(bool held)
    {
        if (Dead) return;
        TickCount++;
        TeleportedThisTick = false;
        Held = held;
        Pressed = held && !prevHeld;
        prevHeld = held;
        if (Pressed) buffered = true;
        if (!held) buffered = false;

        launched = launchNext;
        launchNext = false;
        skipForces = false;
        Vector2 start = Position;

        // 1. 상호작용
        HandleInteractions();
        if (Dead) { LastDelta = Position - start; return; }

        // 2~3. 모드 입력과 힘 (대시 중에는 대시 직선 이동)
        bool dashMove = UpdateDash();
        float dx = HorizontalPerTick;
        if (dashMove)
        {
            float dyWorld = Mathf.Tan(dashAngle * Mathf.Deg2Rad) * dx;
            Vel = dyWorld / (G * VerticalPerVel);
        }
        else
        {
            ModeLogic.HandleInput(this);
            if (!launched && !skipForces) ModeLogic.ApplyForces(this);
        }

        // 4. 이동과 착지
        Vector2 beforeMove = Position;
        Move(dx, Vel * G * VerticalPerVel);
        LastDelta = TeleportedThisTick ? Position - beforeMove : Position - start;

        // 5. 사망 판정
        CheckDeath();
    }

    // ───────── 모드 클래스가 쓰는 동작 ─────────

    /// <summary>누름을 썼음 (같은 누름으로 오브가 두 번 발동하지 않게)</summary>
    public void ConsumePress() => buffered = false;
    public bool HasPress => buffered && Held;

    /// <summary>모드 입력 점프: 이번 틱 중력이 그대로 적용됩니다 (지상 첫 점프 2.13블록).</summary>
    public void Jump(float velocity)
    {
        Vel = velocity;
        Grounded = OnCeiling = false;
        ignoreTerminal = false;
        ConsumePress();
    }

    /// <summary>패드, 오브: 이번 틱은 중력 없이 초기 속도 그대로 움직입니다.</summary>
    public void Launch(float velocity)
    {
        Vel = velocity;
        Grounded = OnCeiling = false;
        launched = true;
        robotRising = false;
        ignoreTerminal = false;
        dashing = false;
    }

    /// <summary>착지하는 틱에 바로 다시 점프 (누른 채 착지, 버퍼). 다음 틱은 중력 없이 시작합니다.</summary>
    public void LaunchNextTick(float velocity)
    {
        Vel = velocity;
        Grounded = false;
        launchNext = true;
        ConsumePress();
    }

    /// <summary>중력 적용. 이미 낙하 제한보다 빠르면 더 빨라지지 않을 뿐 늦추지는 않습니다.</summary>
    public void ApplyGravity(float gravityScale, float terminal)
    {
        float g = Table.gravity * gravityScale * Table.ForceScale(Speed);
        if (Vel > -terminal) Vel = Mathf.Max(Vel - g, -terminal);
    }

    /// <summary>중력 반전. preserveWorld면 화면 기준 속도를 유지(Vel 부호 반전)합니다.</summary>
    public void FlipGravity(bool preserveWorld, float velocityScale = 1f)
    {
        G = -G;
        if (preserveWorld) Vel = -Vel * velocityScale;
        Grounded = OnCeiling = false;
    }

    public void SetGravity(int gravity, bool preserveWorld, float velocityScale = 1f)
    {
        gravity = gravity >= 0 ? 1 : -1;
        if (G != gravity) FlipGravity(preserveWorld, velocityScale);
    }

    public void SetMode(GameMode mode)
    {
        if (mode == Mode) return;
        SetModeImmediate(mode);
    }

    void SetModeImmediate(GameMode mode)
    {
        Mode = mode;
        ModeLogic = PlayerModes.Get(mode);
        robotRising = false;
        robotHoldTicks = 0;
        ignoreTerminal = false;
        dashing = false;
        ModeLogic.OnEnter(this);
    }

    /// <summary>크기 변경. 중력 쪽 면(발밑) 위치를 유지합니다.</summary>
    public void SetMini(bool mini)
    {
        if (mini == Mini) return;
        float feet = Position.y - G * Size / 2f;
        Mini = mini;
        Position.y = feet + G * Size / 2f;
    }

    /// <summary>스파이더: 반대쪽의 가장 가까운 면으로 순간이동한 뒤 중력 반전</summary>
    public void SpiderTeleport()
    {
        float half = Size / 2f;
        float xMin = Position.x - half + Eps, xMax = Position.x + half - Eps;
        float dist = Table.spiderSearchDistance;
        float top = Position.y + half, bottom = Position.y - half;
        bool found = false;

        if (G > 0)
        {
            World.Query(new Aabb(xMin, top - Eps, xMax, top + dist), SimLayer.Solid, solids);
            float best = float.MaxValue;
            foreach (var o in solids)
                if (o.bounds.yMin >= top - Eps && o.bounds.yMin < best) { best = o.bounds.yMin; found = true; }
            if (HasBorder && BorderTop >= top - Eps && BorderTop < best) { best = BorderTop; found = true; }
            if (found) Position.y = best - half;
        }
        else
        {
            World.Query(new Aabb(xMin, bottom - dist, xMax, bottom + Eps), SimLayer.Solid, solids);
            float best = float.MinValue;
            foreach (var o in solids)
                if (o.bounds.yMax <= bottom + Eps && o.bounds.yMax > best) { best = o.bounds.yMax; found = true; }
            if (HasBorder && BorderBottom <= bottom + Eps && BorderBottom > best) { best = BorderBottom; found = true; }
            if (found) Position.y = best + half;
        }

        G = -G;
        Vel = 0f;
        Grounded = found;
        OnCeiling = false;
        launched = true;
        dashing = false;
        TeleportedThisTick = true;
        ConsumePress();
    }

    public void Kill(string reason)
    {
        if (Dead) return;
        Dead = true;
        DeathReason = reason;
    }

    // ───────── 상호작용 ─────────

    void HandleInteractions()
    {
        var body = Body;
        World.Query(body, SimLayer.Interactable, hits);
        if (hits.Count == 0) return;
        if (hits.Count > 1) hits.Sort(ByX);

        foreach (var o in hits)
        {
            if (used.Contains(o.index) || !o.shape.Overlaps(body)) continue;
            switch (o.Kind)
            {
                case InteractableKind.Portal:
                    used.Add(o.index);
                    ApplyPortal(o);
                    break;
                case InteractableKind.Pad:
                    used.Add(o.index);
                    ApplyPad(o);
                    break;
                case InteractableKind.Orb:
                    if (!HasPress) continue;
                    used.Add(o.index);
                    ConsumePress();
                    ApplyOrb(o);
                    break;
            }
            if (Dead || TeleportedThisTick) return;
        }
    }

    void ApplyPortal(SimObject o)
    {
        GameMode mode;
        SpeedType speed;
        if (InteractableTypes.TryGetMode(o.type, out mode))
        {
            SetMode(mode);
            if (IsBorderMode(mode))
            {
                if (!o.freeFly) SetBorderAround(o.shape.center.y);
                else ClearBorder();
            }
            else if (!DualActive) ClearBorder();   // 듀얼 중에는 큐브·로봇이 되어도 듀얼 경계를 유지
            return;
        }
        if (InteractableTypes.TryGetSpeed(o.type, out speed)) { Speed = speed; return; }

        switch (o.type)
        {
            case InteractableType.PortalGravityNormal: SetGravity(1, true, Table.gravityPortalVelocityScale); break;
            case InteractableType.PortalGravityFlip: SetGravity(-1, true, Table.gravityPortalVelocityScale); break;
            case InteractableType.PortalGravityToggle: FlipGravity(true, Table.gravityPortalVelocityScale); break;
            case InteractableType.PortalSizeMini: SetMini(true); break;
            case InteractableType.PortalSizeNormal: SetMini(false); break;
            case InteractableType.PortalMirrorOn: Mirrored = true; break;
            case InteractableType.PortalMirrorOff: Mirrored = false; break;
            case InteractableType.PortalDualOn:
                DualActive = true;
                // 듀얼 포탈도 모드와 상관없이 포탈 높이를 중심으로 천장·바닥 경계를 만듭니다.
                if (!o.freeFly) SetBorderAround(o.shape.center.y);
                break;
            case InteractableType.PortalDualOff:
                DualActive = false;
                // 듀얼이 끝나면 비행 모드가 아닐 때만 경계를 없앱니다.
                if (!IsBorderMode(Mode)) ClearBorder();
                break;
            case InteractableType.PortalTeleportIn:
                TeleportToExit(o);
                break;
        }
    }

    /// <summary>
    /// 같은 그룹 번호의 텔레포트 출구로 이동합니다. 입구 중심과의 세로 차이와 속도는 그대로 유지하고,
    /// 출구 포탈이 다시 발동하지 않도록 사용 처리합니다.
    /// </summary>
    void TeleportToExit(SimObject from)
    {
        var exit = World.FindTeleportExit(from.link);
        if (exit == null) return;
        used.Add(exit.index);
        Position = new Vector2(exit.shape.center.x, exit.shape.center.y + (Position.y - from.shape.center.y));
        TeleportedThisTick = true;
    }

    void ApplyPad(SimObject o)
    {
        var set = ModeLogic.Impulses;
        switch (o.type)
        {
            case InteractableType.PadYellow: if (set != ImpulseSet.None) Launch(Impulse(set, ImpulseKind.PadYellow)); break;
            case InteractableType.PadPink: if (set != ImpulseSet.None) Launch(Impulse(set, ImpulseKind.PadPink)); break;
            case InteractableType.PadRed: if (set != ImpulseSet.None) Launch(Impulse(set, ImpulseKind.PadRed)); break;
            case InteractableType.PadBlue:
                // 위를 향한 패드(바닥)는 중력을 위로, 아래를 향한 패드(천장)는 아래로 바꿉니다.
                int target = Mathf.Abs(Mathf.DeltaAngle(0f, o.angle)) < 90f ? -1 : 1;
                if (G == target) break;
                if (set == ImpulseSet.None) { FlipGravity(true); break; }
                Launch(Impulse(set, ImpulseKind.PadBlue));
                FlipGravity(true);
                break;
            case InteractableType.PadSpider:
                SpiderTeleport();
                break;
        }
    }

    void ApplyOrb(SimObject o)
    {
        var set = ModeLogic.Impulses;
        switch (o.type)
        {
            case InteractableType.OrbYellow: if (set != ImpulseSet.None) Launch(Impulse(set, ImpulseKind.OrbYellow)); break;
            case InteractableType.OrbPink: if (set != ImpulseSet.None) Launch(Impulse(set, ImpulseKind.OrbPink)); break;
            case InteractableType.OrbRed: if (set != ImpulseSet.None) Launch(Impulse(set, ImpulseKind.OrbRed)); break;
            case InteractableType.OrbBlue:
                // 속도 초기화 후 중력 반전
                Launch(0f);
                FlipGravity(false);
                break;
            case InteractableType.OrbGreen:
                // 중력을 반전하고 원래 낙하 방향(= 새 중력의 점프 방향)으로 속도 부여
                FlipGravity(false);
                if (Mode != GameMode.Wave) Launch(GreenOrbVelocity());
                break;
            case InteractableType.OrbBlack:
                ApplyBlackOrb();
                break;
            case InteractableType.OrbDashGreen:
            case InteractableType.OrbDashPink:
                StartDash(o, o.type == InteractableType.OrbDashPink);
                break;
            case InteractableType.OrbSpider:
                SpiderTeleport();
                break;
            case InteractableType.OrbToggle:
                World.ToggleGroup(o.link);
                break;
            case InteractableType.OrbTeleport:
                TeleportToExit(o);
                break;
        }
    }

    float GreenOrbVelocity()
    {
        float mini = Mini ? Table.miniImpulseScale : 1f;
        float scale = Table.ImpulseScale(Speed) * mini;
        switch (Mode)
        {
            case GameMode.Robot: return Table.orbYellow * Table.greenOrbRobotScale * scale;
            case GameMode.Ship: return Table.greenOrbShip * scale;
            case GameMode.Ufo: return Table.greenOrbUfo * scale;
            default: return Impulse(ModeLogic.Impulses, ImpulseKind.OrbYellow);
        }
    }

    void ApplyBlackOrb()
    {
        switch (Mode)
        {
            case GameMode.Wave: return;
            case GameMode.Ship:
            case GameMode.Swing:
                Launch(-Table.blackOrbShipSwing);
                break;
            case GameMode.Ufo:
                Launch(-Table.blackOrbUfo);
                ignoreTerminal = true;
                break;
            default:
                Launch(-Table.blackOrb);
                break;
        }
    }

    public enum ImpulseKind { PadYellow, PadPink, PadRed, PadBlue, OrbYellow, OrbPink, OrbRed }

    /// <summary>모드 묶음별 패드와 오브 세기 (미니, 배속 반영)</summary>
    public float Impulse(ImpulseSet set, ImpulseKind kind)
    {
        var t = Table;
        float v;
        switch (set)
        {
            case ImpulseSet.Ball:
                v = kind == ImpulseKind.PadYellow ? t.ballPadYellow : kind == ImpulseKind.PadPink ? t.ballPadPink
                  : kind == ImpulseKind.PadRed ? t.ballPadRed : kind == ImpulseKind.PadBlue ? t.ballPadBlue
                  : kind == ImpulseKind.OrbYellow ? t.ballOrbYellow : kind == ImpulseKind.OrbPink ? t.ballOrbPink : t.ballOrbRed;
                break;
            case ImpulseSet.Swing:
                v = kind == ImpulseKind.PadYellow ? t.swingPadYellow : kind == ImpulseKind.PadPink ? t.swingPadPink
                  : kind == ImpulseKind.PadRed ? t.swingPadRed : kind == ImpulseKind.PadBlue ? t.swingPadBlue
                  : kind == ImpulseKind.OrbYellow ? t.swingOrbYellow : kind == ImpulseKind.OrbPink ? t.swingOrbPink : t.swingOrbRed;
                break;
            default:
                v = kind == ImpulseKind.PadYellow ? t.padYellow : kind == ImpulseKind.PadPink ? t.padPink
                  : kind == ImpulseKind.PadRed ? t.padRed : kind == ImpulseKind.PadBlue ? t.padBlue
                  : kind == ImpulseKind.OrbYellow ? t.orbYellow : kind == ImpulseKind.OrbPink ? t.orbPink : t.orbRed;
                break;
        }
        if (Mini) v *= t.miniImpulseScale;
        return v * t.ImpulseScale(Speed);
    }

    // ───────── 대시 오브 ─────────

    void StartDash(SimObject o, bool pink)
    {
        Launch(Vel);
        dashing = true;
        dashPink = pink;
        dashHoldTicks = 0;   // 같은 틱의 UpdateDash에서 1이 됨 (발동 틱 = 홀드 1틱째)
        // 90°~270°로 놓인 오브는 180° - 각도로 바꾼 뒤 ±70°로 제한
        float a = Mathf.Repeat(o.angle, 360f);
        if (a > 90f && a < 270f) a = 180f - a;
        a = Mathf.DeltaAngle(0f, a);
        dashAngle = Mathf.Clamp(a, -Table.dashMaxAngle, Table.dashMaxAngle);
    }

    /// <summary>대시 진행. 이번 틱에 대시 직선 이동을 하면 true</summary>
    bool UpdateDash()
    {
        if (!dashing) return false;
        if (!Held)
        {
            EndDash();
            return false;
        }
        dashHoldTicks++;
        return dashHoldTicks >= Table.dashMinHoldTicks;
    }

    void EndDash()
    {
        bool tap = dashHoldTicks < Table.dashMinHoldTicks;
        dashing = false;
        if (tap)
        {
            // 초록: 무효. 분홍: y속도 × 0.5 후 중력 반전
            if (dashPink)
            {
                Vel *= Table.dashPinkTapScale;
                FlipGravity(true);
            }
            return;
        }
        // 떼면 y속도 0에서 기존 중력으로 낙하 (분홍은 떼는 순간 중력 반전)
        Vel = 0f;
        if (dashPink) FlipGravity(false);
    }

    // ───────── 이동, 착지 ─────────

    void Move(float dx, float dyWorld)
    {
        bool wasGrounded = Grounded;
        Grounded = OnCeiling = false;

        float half = Size / 2f;
        float oldBottom = Position.y - half, oldTop = Position.y + half;
        Position.x += dx;
        Position.y += dyWorld;
        float newBottom = Position.y - half, newTop = Position.y + half;
        float xMin = Position.x - half + Eps, xMax = Position.x + half - Eps;

        if (Vel <= 0f)
        {
            // 중력 쪽 면 (정방향이면 아래 블록의 윗면)
            float surface;
            bool hit = G > 0
                ? FindTop(xMin, xMax, oldBottom, newBottom, out surface)
                : FindBottom(xMin, xMax, oldTop, newTop, out surface);
            if (hit)
            {
                Position.y = G > 0 ? surface + half : surface - half;
                Vel = 0f;
                Grounded = true;
                if (!wasGrounded && !dashing) ModeLogic.OnLanded(this);
            }
        }
        else if (ModeLogic.AllowsCeiling)
        {
            // 반대쪽 면. 큐브와 로봇은 막지 않아서 파고들면 안쪽 판정으로 사망합니다.
            float surface;
            bool hit = G > 0
                ? FindBottom(xMin, xMax, oldTop, newTop, out surface)
                : FindTop(xMin, xMax, oldBottom, newBottom, out surface);
            if (hit)
            {
                Position.y = G > 0 ? surface - half : surface + half;
                Vel = 0f;
                OnCeiling = true;
            }
        }
    }

    // ───────── 비행 모드 경계 ─────────

    /// <summary>경계를 만드는 모드 (쉽, 볼, UFO, 웨이브, 스파이더, 스윙)</summary>
    public static bool IsBorderMode(GameMode mode)
    {
        return mode == GameMode.Ship || mode == GameMode.Ball || mode == GameMode.Ufo
            || mode == GameMode.Wave || mode == GameMode.Spider || mode == GameMode.Swing;
    }

    /// <summary>
    /// 포탈 중심 높이를 가운데로 하는 경계를 만듭니다. 바닥은 정수 칸에 맞추고 레벨 바닥보다 내려가지 않습니다.
    /// </summary>
    public void SetBorderAround(float centerY)
    {
        float height = Table.flyingBorderHeight;
        BorderBottom = Mathf.Max(Table.flyingBorderMinBottom, Mathf.Round(centerY - height / 2f));
        BorderTop = BorderBottom + height;
        HasBorder = true;
    }

    public void ClearBorder() => HasBorder = false;

    /// <summary>듀얼: 다른 플레이어와 같은 경계를 씁니다.</summary>
    public void CopyBorderFrom(PlayerSim other)
    {
        HasBorder = other.HasBorder;
        BorderBottom = other.BorderBottom;
        BorderTop = other.BorderTop;
    }

    /// <summary>위에서 내려오며 닿는 블록 윗면 중 가장 높은 것 (경계 바닥 포함)</summary>
    bool FindTop(float xMin, float xMax, float oldBottom, float newBottom, out float surface)
    {
        surface = float.MinValue;
        if (HasBorder && BorderBottom <= oldBottom + Eps && BorderBottom >= newBottom - Eps) surface = BorderBottom;
        World.Query(new Aabb(xMin, newBottom - Eps, xMax, oldBottom + Eps), SimLayer.Solid, solids);
        foreach (var o in solids)
        {
            float top = o.bounds.yMax;
            if (top <= oldBottom + Eps && top >= newBottom - Eps && top > surface) surface = top;
        }
        return surface > float.MinValue;
    }

    /// <summary>아래에서 올라가며 닿는 블록 아랫면 중 가장 낮은 것 (경계 천장 포함)</summary>
    bool FindBottom(float xMin, float xMax, float oldTop, float newTop, out float surface)
    {
        surface = float.MaxValue;
        if (HasBorder && BorderTop >= oldTop - Eps && BorderTop <= newTop + Eps) surface = BorderTop;
        World.Query(new Aabb(xMin, oldTop - Eps, xMax, newTop + Eps), SimLayer.Solid, solids);
        foreach (var o in solids)
        {
            float bottom = o.bounds.yMin;
            if (bottom >= oldTop - Eps && bottom <= newTop + Eps && bottom < surface) surface = bottom;
        }
        return surface < float.MaxValue;
    }

    void CheckDeath()
    {
        if (Position.y < Table.killBelowY || Position.y > Table.killAboveY) { Kill("Fall"); return; }
        if (World.AnyOverlap(SimLayer.Solid, InnerBox, Eps)) { Kill("Block"); return; }
        if (World.AnyOverlap(SimLayer.Hazard, HazardBox, 0f)) Kill("Hazard");
    }
}

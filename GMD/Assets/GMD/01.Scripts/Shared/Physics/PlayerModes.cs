using UnityEngine;

/// <summary>패드와 오브 세기를 어느 표에서 읽는지</summary>
public enum ImpulseSet { Cube, Ball, Swing, None }

/// <summary>
/// 게임모드 하나의 조작 규칙. 상태는 모두 PlayerSim에 있고 모드 클래스는 규칙만 가지므로 하나씩만 만들어 씁니다.
/// 모드 포탈은 PlayerSim.SetMode로 이 객체만 바꿉니다.
/// </summary>
public interface IPlayerMode
{
    GameMode Kind { get; }
    /// <summary>반대쪽 면(천장)에 닿으면 막히는지. false면 그대로 파고들어 안쪽 판정으로 사망합니다.</summary>
    bool AllowsCeiling { get; }
    ImpulseSet Impulses { get; }
    /// <summary>모드 포탈로 들어왔을 때</summary>
    void OnEnter(PlayerSim s);
    /// <summary>2단계: 버튼 입력</summary>
    void HandleInput(PlayerSim s);
    /// <summary>3단계: 중력과 추력 (패드, 오브로 속도가 정해진 틱에는 호출되지 않음)</summary>
    void ApplyForces(PlayerSim s);
    /// <summary>공중에서 중력 쪽 면에 닿은 틱</summary>
    void OnLanded(PlayerSim s);
}

public static class PlayerModes
{
    static readonly IPlayerMode[] modes =
    {
        new CubeMode(), new ShipMode(), new BallMode(), new WaveMode(),
        new UfoMode(), new RobotMode(), new SpiderMode(), new SwingMode(),
    };

    public static IPlayerMode Get(GameMode mode) => modes[(int)mode];
}

/// <summary>바닥에 있으면 점프, 누르고 있으면 착지 즉시 재점프</summary>
public class CubeMode : IPlayerMode
{
    public GameMode Kind => GameMode.Cube;
    public bool AllowsCeiling => false;
    public ImpulseSet Impulses => ImpulseSet.Cube;

    public static float JumpVelocity(PlayerSim s) =>
        s.Table.CubeJump(s.Speed) * (s.Mini ? s.Table.miniImpulseScale : 1f);

    public void OnEnter(PlayerSim s) { }

    public void HandleInput(PlayerSim s)
    {
        if (s.Grounded && s.Held) s.Jump(JumpVelocity(s));
    }

    public void ApplyForces(PlayerSim s) => s.ApplyGravity(1f, s.Table.terminalVelocity);

    public void OnLanded(PlayerSim s)
    {
        if (s.Held) s.LaunchNextTick(JumpVelocity(s));
    }
}

/// <summary>누르면 상승 추력, 떼면 하강. 상승 +8, 하강 -6.4 Vel 제한</summary>
public class ShipMode : IPlayerMode
{
    public GameMode Kind => GameMode.Ship;
    public bool AllowsCeiling => true;
    public ImpulseSet Impulses => ImpulseSet.Cube;

    public void OnEnter(PlayerSim s)
    {
        s.Vel = Mathf.Clamp(s.Vel, -s.Table.shipMaxFall, s.Table.shipMaxRise);
    }

    public void HandleInput(PlayerSim s) { }

    /// <summary>현재 상태의 틱당 속도 변화 (테스트에서도 씀)</summary>
    public static float Acceleration(PlayerSim s, bool held, float vel)
    {
        var t = s.Table;
        float a = t.shipAcceleration * t.ForceScale(s.Speed) * (s.Mini ? t.shipMiniAccelerationScale : 1f);
        if (held) return vel >= 0f ? a : a * t.shipHoldFallingScale;
        return vel <= 0f ? -a : -a * t.shipReleaseRisingScale;
    }

    public void ApplyForces(PlayerSim s)
    {
        var t = s.Table;
        if (s.Vel < -t.shipMaxFall)
        {
            // 검정 오브 등으로 제한보다 빨리 떨어지면 하강 제한 속도까지 감속
            float a = t.shipAcceleration * t.ForceScale(s.Speed) * t.shipHoldFallingScale;
            s.Vel = Mathf.Min(-t.shipMaxFall, s.Vel + a);
            return;
        }
        s.Vel = Mathf.Clamp(s.Vel + Acceleration(s, s.Held, s.Vel), -t.shipMaxFall, t.shipMaxRise);
    }

    public void OnLanded(PlayerSim s) { }
}

/// <summary>바닥이나 천장에 닿아 있을 때 누르면 중력 반전 후 반대편 면까지 포물선</summary>
public class BallMode : IPlayerMode
{
    public GameMode Kind => GameMode.Ball;
    public bool AllowsCeiling => true;
    public ImpulseSet Impulses => ImpulseSet.Ball;

    public void OnEnter(PlayerSim s) { }

    public void HandleInput(PlayerSim s)
    {
        if (!(s.Grounded || s.OnCeiling) || !s.HasPress) return;
        float v = s.Mini ? s.Table.ballMiniJump : s.Table.ballJump;
        s.Jump(v);
        s.FlipGravity(true);   // 원래 바닥에서 떨어지는 속도를 유지한 채 새 바닥 쪽으로 끌려감
    }

    public void ApplyForces(PlayerSim s) => s.ApplyGravity(s.Table.ballGravityScale, s.Table.terminalVelocity);

    public void OnLanded(PlayerSim s) { }
}

/// <summary>누르면 대각선 위, 떼면 대각선 아래 직선 이동. 일반 45°, 미니 63.43°</summary>
public class WaveMode : IPlayerMode
{
    public GameMode Kind => GameMode.Wave;
    public bool AllowsCeiling => true;
    public ImpulseSet Impulses => ImpulseSet.None;

    public void OnEnter(PlayerSim s) { }

    public void HandleInput(PlayerSim s)
    {
        float slope = s.Mini ? s.Table.waveMiniSlope : s.Table.waveSlope;
        float dyPerTick = slope * s.HorizontalPerTick;
        s.Vel = (s.Held ? 1f : -1f) * dyPerTick / s.VerticalPerVel;
    }

    public void ApplyForces(PlayerSim s) { }

    public void OnLanded(PlayerSim s) { }
}

/// <summary>누를 때마다 공중에서도 짧게 점프</summary>
public class UfoMode : IPlayerMode
{
    public GameMode Kind => GameMode.Ufo;
    public bool AllowsCeiling => true;
    public ImpulseSet Impulses => ImpulseSet.Cube;

    public void OnEnter(PlayerSim s)
    {
        s.Vel = Mathf.Max(s.Vel, -s.Table.ufoTerminalVelocity);
    }

    public void HandleInput(PlayerSim s)
    {
        if (!s.HasPress) return;
        s.Jump(s.Mini ? s.Table.ufoMiniJump : s.Table.ufoJump);
    }

    public void ApplyForces(PlayerSim s)
    {
        var t = s.Table;
        float terminal = s.ignoreTerminal ? Mathf.Max(t.terminalVelocity, t.blackOrbUfo) : t.ufoTerminalVelocity;
        s.ApplyGravity(s.Mini ? t.ufoMiniGravityScale : t.ufoGravityScale, terminal);
    }

    public void OnLanded(PlayerSim s) => s.ignoreTerminal = false;
}

/// <summary>누르는 동안 등속 상승 (최대 60틱), 떼면 포물선 감속</summary>
public class RobotMode : IPlayerMode
{
    public GameMode Kind => GameMode.Robot;
    public bool AllowsCeiling => false;
    public ImpulseSet Impulses => ImpulseSet.Cube;

    static float Rise(PlayerSim s) => s.Mini ? s.Table.robotMiniJump : s.Table.robotJump;

    public void OnEnter(PlayerSim s) { }

    public void HandleInput(PlayerSim s)
    {
        if (s.robotRising)
        {
            if (s.Held && s.robotHoldTicks < s.Table.robotMaxHoldTicks)
            {
                s.Vel = Rise(s);
                s.robotHoldTicks++;
                s.skipForces = true;
                return;
            }
            s.robotRising = false;
        }
        else if (s.Grounded && s.Held)
        {
            s.Jump(Rise(s));
            s.robotRising = true;
            s.robotHoldTicks = 1;
            s.skipForces = true;
        }
    }

    public void ApplyForces(PlayerSim s) => s.ApplyGravity(1f, s.Table.terminalVelocity);

    public void OnLanded(PlayerSim s)
    {
        if (!s.Held) return;
        // 누른 채 착지: 다음 틱부터 다시 등속 상승
        s.ConsumePress();
        s.robotRising = true;
        s.robotHoldTicks = 0;
        s.Grounded = false;
    }
}

/// <summary>바닥에 있을 때 누르면 반대쪽 가장 가까운 면으로 순간이동 후 중력 반전</summary>
public class SpiderMode : IPlayerMode
{
    public GameMode Kind => GameMode.Spider;
    public bool AllowsCeiling => true;
    public ImpulseSet Impulses => ImpulseSet.Ball;

    public void OnEnter(PlayerSim s) { }

    public void HandleInput(PlayerSim s)
    {
        if (s.Grounded && s.HasPress) s.SpiderTeleport();
    }

    public void ApplyForces(PlayerSim s) => s.ApplyGravity(s.Table.spiderGravityScale, s.Table.terminalVelocity);

    public void OnLanded(PlayerSim s) { }
}

/// <summary>누를 때마다 y속도 × 0.8, 중력 반전. 화면 기준 속도를 이어 가서 사인파처럼 흔들림</summary>
public class SwingMode : IPlayerMode
{
    public GameMode Kind => GameMode.Swing;
    public bool AllowsCeiling => true;
    public ImpulseSet Impulses => ImpulseSet.Swing;

    public void OnEnter(PlayerSim s) { }

    public void HandleInput(PlayerSim s)
    {
        if (!s.HasPress) return;
        s.ConsumePress();
        s.FlipGravity(true, s.Table.swingFlipVelocityScale);
    }

    public void ApplyForces(PlayerSim s) => s.ApplyGravity(s.Table.swingGravityScale, s.Table.swingTerminalVelocity);

    public void OnLanded(PlayerSim s) { }
}

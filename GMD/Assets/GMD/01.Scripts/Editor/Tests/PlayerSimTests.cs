using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PlayerSim을 씬 없이 틱 단위로 돌려 물리 수치 문서와 비교합니다.
/// 허용 오차: 높이 ±0.02블록, 속도 ±0.001 Vel.
/// Window > General > Test Runner > EditMode에서 실행합니다.
/// </summary>
public class PlayerSimTests
{
    const float HeightTolerance = 0.02f;
    const float VelTolerance = 0.001f;

    PhysicsTable table;

    [SetUp]
    public void SetUp() => table = PhysicsTable.CreateDefault();

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(table);

    // ───────── 도우미 ─────────

    static SimWorld GroundWorld()
    {
        var world = new SimWorld();
        world.AddSolid(new Aabb(-100f, -20f, 10000f, 0f));
        return world;
    }

    PlayerSim OnGround(SimWorld world = null, GameMode mode = GameMode.Cube, bool mini = false, SpeedType speed = SpeedType.Normal)
    {
        var sim = new PlayerSim(table, world ?? GroundWorld());
        float size = mini ? table.miniSize : table.normalSize;
        sim.Reset(new Vector2(0f, size / 2f), speed, mode, 1, mini);
        for (int i = 0; i < 10; i++) sim.Step(false);
        Assert.IsTrue(sim.Grounded, "바닥에 서 있어야 합니다");
        Assert.IsFalse(sim.Dead);
        return sim;
    }

    PlayerSim InAir(float y = 20f, GameMode mode = GameMode.Cube, bool mini = false, SimWorld world = null, SpeedType speed = SpeedType.Normal)
    {
        var sim = new PlayerSim(table, world ?? new SimWorld());
        sim.Reset(new Vector2(0f, y), speed, mode, 1, mini);
        return sim;
    }

    /// <summary>input(틱 번호 0부터)대로 누르며 ticks만큼 돌리고 시작 높이 대비 최고 높이를 돌려줍니다.</summary>
    static float MaxRise(PlayerSim sim, Func<int, bool> input, int ticks)
    {
        float startY = sim.Position.y, maxY = startY;
        for (int i = 0; i < ticks && !sim.Dead; i++)
        {
            sim.Step(input(i));
            maxY = Mathf.Max(maxY, sim.Position.y);
        }
        Assert.IsFalse(sim.Dead, $"사망: {sim.DeathReason}");
        return maxY - startY;
    }

    static void AddPad(SimWorld world, InteractableType type, float x, float angle = 0f)
    {
        world.AddInteractable(type, new Obb(new Vector2(x, 0.1f), new Vector2(0.8f, 0.2f), angle), angle);
    }

    // ───────── 큐브 ─────────

    [Test]
    public void Cube_GroundFirstJump_Is213()
    {
        var sim = OnGround();
        float h = MaxRise(sim, i => i == 0, 200);
        Assert.AreEqual(2.13f, h, HeightTolerance);
    }

    [Test]
    public void Cube_ContinuousHold_SecondJumpIs222()
    {
        var sim = OnGround();
        float groundY = sim.Position.y;
        var ys = new List<float>();
        for (int i = 0; i < 400; i++)
        {
            sim.Step(true);
            Assert.IsFalse(sim.Dead);
            ys.Add(sim.Position.y);
        }
        // 첫 점프 착지(다시 바닥 높이) 이후 두 번째 점프의 최고 높이
        int landing = -1;
        for (int i = 5; i < ys.Count; i++)
            if (Mathf.Abs(ys[i] - groundY) < 1e-4f) { landing = i; break; }
        Assert.Greater(landing, 0, "첫 점프 후 착지해야 합니다");
        float max = groundY;
        for (int i = landing + 1; i < ys.Count && ys[i] > groundY + 1e-4f; i++) max = Mathf.Max(max, ys[i]);
        Assert.AreEqual(2.22f, max - groundY, HeightTolerance);
    }

    [Test]
    public void Cube_Mini_GroundJumpIs136()
    {
        var sim = OnGround(mini: true);
        float h = MaxRise(sim, i => i == 0, 200);
        Assert.AreEqual(1.36f, h, HeightTolerance);
    }

    [Test]
    public void Cube_Mini_HitboxIs06()
    {
        var sim = OnGround(mini: true);
        Assert.AreEqual(0.6f, sim.Body.Size.x, 1e-5f);
    }

    // ───────── 패드, 오브 ─────────

    [TestCase(InteractableType.PadYellow, 4.51f)]
    [TestCase(InteractableType.PadPink, 1.92f)]
    [TestCase(InteractableType.PadRed, 7.03f)]
    public void Pad_HeightWithoutInput(InteractableType type, float expected)
    {
        var world = GroundWorld();
        AddPad(world, type, 3f);
        var sim = OnGround(world);
        float h = MaxRise(sim, i => false, 400);
        Assert.AreEqual(expected, h, HeightTolerance);
    }

    [TestCase(InteractableType.OrbYellow, 2.22f)]
    [TestCase(InteractableType.OrbPink, 1.16f)]
    [TestCase(InteractableType.OrbRed, 4.20f)]
    public void Orb_HeightWhenPressedInAir(InteractableType type, float expected)
    {
        var world = new SimWorld();
        world.AddInteractable(type, new Obb(new Vector2(0f, 20f), new Vector2(1.2f, 1.2f), 0f), 0f);
        var sim = InAir(20f, world: world);
        float h = MaxRise(sim, i => i == 0, 300);
        Assert.AreEqual(expected, h, HeightTolerance);
    }

    [Test]
    public void Orb_NeedsPress_AndFiresOnce()
    {
        var world = new SimWorld();
        world.AddInteractable(InteractableType.OrbYellow, new Obb(new Vector2(0f, 20f), new Vector2(1.2f, 1.2f), 0f), 0f);
        var sim = InAir(20f, world: world);
        sim.Step(false);
        Assert.Less(sim.Vel, 0f, "누르지 않으면 발동하지 않습니다");
        sim.Step(true);
        Assert.AreEqual(table.orbYellow, sim.Vel, VelTolerance);
        sim.Step(false);
        sim.Step(true);
        Assert.Less(sim.Vel, table.orbYellow, "같은 오브는 한 번만 발동합니다");
    }

    [Test]
    public void BlueOrb_ResetsVelocityAndFlipsGravity()
    {
        var world = new SimWorld();
        world.AddInteractable(InteractableType.OrbBlue, new Obb(new Vector2(0f, 20f), new Vector2(1.2f, 1.2f), 0f), 0f);
        var sim = InAir(20f, world: world);
        sim.Vel = -5f;
        sim.Step(true);
        Assert.AreEqual(-1, sim.G);
        Assert.AreEqual(0f, sim.Vel, VelTolerance);
        for (int i = 0; i < 30; i++) sim.Step(false);
        Assert.Greater(sim.Position.y, 20f, "반전 후 위로 떨어집니다");
    }

    [Test]
    public void BluePad_FlipsGravityToCeiling()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(-100f, 6f, 10000f, 26f));
        AddPad(world, InteractableType.PadBlue, 3f);
        var sim = OnGround(world);
        for (int i = 0; i < 300; i++) sim.Step(false);
        Assert.IsFalse(sim.Dead);
        Assert.AreEqual(-1, sim.G);
        Assert.IsTrue(sim.Grounded);
        Assert.AreEqual(6f - 0.5f, sim.Position.y, 1e-3f, "천장 아랫면에 서 있어야 합니다");
    }

    [Test]
    public void GravityPortal_FlipAndBack()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(-100f, 6f, 10000f, 26f));
        world.AddInteractable(InteractableType.PortalGravityFlip, new Obb(new Vector2(3f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f);
        world.AddInteractable(InteractableType.PortalGravityNormal, new Obb(new Vector2(12f, 4.5f), new Vector2(0.5f, 3f), 0f), 0f);
        var sim = OnGround(world);
        for (int i = 0; i < 400 && sim.Position.x < 10f; i++) sim.Step(false);
        Assert.AreEqual(-1, sim.G);
        Assert.IsTrue(sim.Grounded);
        for (int i = 0; i < 400; i++) sim.Step(false);
        Assert.IsFalse(sim.Dead);
        Assert.AreEqual(1, sim.G);
        Assert.IsTrue(sim.Grounded);
    }

    // ───────── 게임모드 ─────────

    [Test]
    public void Ufo_OneClickInAir_Is223()
    {
        var sim = InAir(20f, GameMode.Ufo);
        float h = MaxRise(sim, i => i == 0, 300);
        Assert.AreEqual(2.23f, h, HeightTolerance);
    }

    [Test]
    public void Ufo_Mini_OneClickInAir_Is182()
    {
        var sim = InAir(20f, GameMode.Ufo, mini: true);
        float h = MaxRise(sim, i => i == 0, 300);
        Assert.AreEqual(1.82f, h, HeightTolerance);
    }

    [Test]
    public void Robot_HoldRiseEndsAt60Ticks()
    {
        var sim = OnGround(mode: GameMode.Robot);
        int constantTicks = 0;
        bool stillConstant = true;
        for (int i = 0; i < 80; i++)
        {
            sim.Step(true);
            if (stillConstant && Mathf.Abs(sim.Vel - table.robotJump) < 1e-5f) constantTicks++;
            else stillConstant = false;
        }
        Assert.AreEqual(60, constantTicks);
    }

    [Test]
    public void Robot_ShortTapRisesLessThanFullHold()
    {
        var tap = OnGround(mode: GameMode.Robot);
        float hTap = MaxRise(tap, i => i < 10, 300);
        var full = OnGround(mode: GameMode.Robot);
        float hFull = MaxRise(full, i => i < 61, 300);
        Assert.Less(hTap, hFull);
        Assert.AreEqual(3.06f, hFull, 0.05f, "계산값 약 3.06블록");
    }

    static readonly float[][] ShipTable =
    {
        // 홀드 상승, 홀드 하강, 뗌 하강, 뗌 상승 (Vel/틱)
        new[] { 0.067074f, 0.134148f, -0.067074f, -0.201222f },
        new[] { 0.086238f, 0.172476f, -0.086238f, -0.258714f },
        new[] { 0.105402f, 0.210804f, -0.105402f, -0.316206f },
        new[] { 0.124566f, 0.249132f, -0.124566f, -0.373698f },
        new[] { 0.153312f, 0.306624f, -0.153312f, -0.459936f },
    };

    [TestCase(SpeedType.Half)]
    [TestCase(SpeedType.Normal)]
    [TestCase(SpeedType.Double)]
    [TestCase(SpeedType.Triple)]
    [TestCase(SpeedType.Quadruple)]
    public void Ship_AccelerationMatchesTable(SpeedType speed)
    {
        var row = ShipTable[(int)speed];
        var sim = InAir(50f, GameMode.Ship, speed: speed);

        // 홀드: 상승 중 +a, 하강 중 +2a, +8에서 멈춤
        sim.Vel = -1f;
        bool sawFalling = false, sawRising = false;
        for (int i = 0; i < 400; i++)
        {
            float before = sim.Vel;
            sim.Step(true);
            float expected = Mathf.Min(8f, before + (before >= 0f ? row[0] : row[1]));
            Assert.AreEqual(expected, sim.Vel, VelTolerance, $"홀드 {i}틱");
            sawFalling |= before < 0f;
            sawRising |= before >= 0f && before < 8f;
        }
        Assert.IsTrue(sawFalling && sawRising);
        Assert.AreEqual(8f, sim.Vel, VelTolerance);

        // 뗌: 상승 중 -3a, 하강 중 -a, -6.4에서 멈춤
        for (int i = 0; i < 600; i++)
        {
            float before = sim.Vel;
            sim.Step(false);
            float expected = Mathf.Max(-6.4f, before + (before > 0f ? row[3] : row[2]));
            Assert.AreEqual(expected, sim.Vel, VelTolerance, $"뗌 {i}틱");
        }
        Assert.AreEqual(-6.4f, sim.Vel, VelTolerance);
        Assert.IsFalse(sim.Dead);
    }

    [TestCase(false, 45f)]
    [TestCase(true, 63.43f)]
    public void Wave_Angle(bool mini, float expectedDegrees)
    {
        foreach (bool held in new[] { true, false })
        {
            var sim = InAir(50f, GameMode.Wave, mini);
            sim.Step(held);
            float angle = Mathf.Atan2(sim.LastDelta.y, sim.LastDelta.x) * Mathf.Rad2Deg;
            Assert.AreEqual(held ? expectedDegrees : -expectedDegrees, angle, 0.01f);
        }
    }

    [Test]
    public void Ball_FlipsBetweenFloorAndCeiling()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(-100f, 5f, 10000f, 25f));
        var sim = OnGround(world, GameMode.Ball);
        sim.Step(true);
        Assert.AreEqual(-1, sim.G);
        for (int i = 0; i < 300; i++) sim.Step(false);
        Assert.IsFalse(sim.Dead);
        Assert.IsTrue(sim.Grounded);
        Assert.AreEqual(4.5f, sim.Position.y, 1e-3f);
    }

    [Test]
    public void Spider_TeleportsToCeilingInOneTick()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(-100f, 5f, 10000f, 25f));
        var sim = OnGround(world, GameMode.Spider);
        sim.Step(true);
        Assert.AreEqual(-1, sim.G);
        Assert.AreEqual(4.5f, sim.Position.y, 1e-3f);
        Assert.IsTrue(sim.Grounded);
        sim.Step(false);
        Assert.IsTrue(sim.Grounded);
        Assert.IsFalse(sim.Dead);
    }

    [Test]
    public void Swing_ClickScalesVelocityAndFlipsGravity()
    {
        var sim = InAir(50f, GameMode.Swing);
        for (int i = 0; i < 30; i++) sim.Step(false);
        float before = sim.Vel;
        Assert.Less(before, 0f);
        sim.Step(true);
        Assert.AreEqual(-1, sim.G);
        // 화면 기준 속도를 0.8배로 이어 가고(중력 기준 부호 반전), 이번 틱 중력이 반대로 적용됨
        float g = table.gravity * table.swingGravityScale;
        Assert.AreEqual(-before * 0.8f - g, sim.Vel, VelTolerance);
    }

    [TestCase(SpeedType.Half, 8.372f)]
    [TestCase(SpeedType.Normal, 10.386f)]
    [TestCase(SpeedType.Double, 12.914f)]
    [TestCase(SpeedType.Triple, 15.6f)]
    [TestCase(SpeedType.Quadruple, 19.2f)]
    public void HorizontalSpeed_Per240Ticks(SpeedType speed, float expected)
    {
        var sim = OnGround(speed: speed);
        float x0 = sim.Position.x;
        for (int i = 0; i < 240; i++) sim.Step(false);
        Assert.AreEqual(expected, sim.Position.x - x0, 1e-3f);
    }

    [Test]
    public void SpeedPortal_ChangesHorizontalSpeed()
    {
        var world = GroundWorld();
        world.AddInteractable(InteractableType.PortalSpeedTriple, new Obb(new Vector2(3f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f);
        var sim = OnGround(world);
        for (int i = 0; i < 100; i++) sim.Step(false);
        Assert.AreEqual(SpeedType.Triple, sim.Speed);
        float x0 = sim.Position.x;
        sim.Step(false);
        Assert.AreEqual(15.6f / 240f, sim.Position.x - x0, 1e-5f);
    }

    [Test]
    public void TerminalVelocity_StopsAtMinus15()
    {
        var sim = InAir(100f);
        for (int i = 0; i < 200; i++) sim.Step(false);
        Assert.AreEqual(-15f, sim.Vel, VelTolerance);
    }

    [Test]
    public void ModePortal_SwitchesMode()
    {
        var world = GroundWorld();
        world.AddInteractable(InteractableType.PortalShip, new Obb(new Vector2(3f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f);
        world.AddInteractable(InteractableType.PortalWave, new Obb(new Vector2(8f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f);
        var sim = OnGround(world);
        for (int i = 0; i < 70; i++) sim.Step(false);
        Assert.AreEqual(GameMode.Ship, sim.Mode);
        for (int i = 0; i < 150; i++) sim.Step(false);
        Assert.AreEqual(GameMode.Wave, sim.Mode);
        Assert.IsFalse(sim.Dead);
    }

    // ───────── 배속 ─────────

    [Test]
    public void OtherSpeeds_UseCubeJumpTableAndScaledGravity()
    {
        var sim = OnGround(speed: SpeedType.Double);
        sim.Step(true);
        float g = table.gravity / 0.9f * 1.1f;
        Assert.AreEqual(11.42f - g, sim.Vel, VelTolerance);
    }

    // ───────── 판정 ─────────

    [Test]
    public void Cube_DiesOnBlockSide()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(5f, 0f, 6f, 1f));
        world.AddSolid(new Aabb(5f, 1f, 6f, 2f));
        var sim = OnGround(world);
        for (int i = 0; i < 200 && !sim.Dead; i++) sim.Step(false);
        Assert.IsTrue(sim.Dead);
        Assert.AreEqual("Block", sim.DeathReason);
    }

    [Test]
    public void Cube_LandsOnBlockTop()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(5f, 0f, 12f, 1f));
        var sim = OnGround(world);
        // 블록 앞에서 점프해 위에 착지
        for (int i = 0; i < 400 && !sim.Dead; i++) sim.Step(sim.Position.x > 2.2f && sim.Position.x < 2.5f);
        Assert.IsFalse(sim.Dead, sim.DeathReason);
        Assert.Greater(sim.Position.x, 12f);
    }

    [Test]
    public void Cube_DiesOnCeiling_ShipSlides()
    {
        var world = GroundWorld();
        world.AddSolid(new Aabb(-100f, 1.5f, 10000f, 20f));
        var cube = OnGround(world);
        for (int i = 0; i < 100 && !cube.Dead; i++) cube.Step(true);
        Assert.IsTrue(cube.Dead, "큐브는 천장에 부딪히면 사망");

        var ship = OnGround(world, GameMode.Ship);
        for (int i = 0; i < 300; i++) ship.Step(true);
        Assert.IsFalse(ship.Dead, ship.DeathReason);
        Assert.IsTrue(ship.OnCeiling);
    }

    [Test]
    public void Spike_Kills_RotatedSpikeUsesRotatedShape()
    {
        var world = GroundWorld();
        world.AddHazard(new Obb(new Vector2(5.5f, 0.4f), new Vector2(0.2f, 0.4f), 0f));
        var sim = OnGround(world);
        for (int i = 0; i < 200 && !sim.Dead; i++) sim.Step(false);
        Assert.IsTrue(sim.Dead);
        Assert.AreEqual("Hazard", sim.DeathReason);

        var obb = new Obb(new Vector2(0f, 0f), new Vector2(0.2f, 2f), 45f);
        Assert.IsFalse(obb.Overlaps(new Aabb(0.5f, 0.5f, 0.75f, 0.75f)), "45° 막대의 경계 상자 모서리는 겹치지 않음");
        Assert.IsTrue(obb.Overlaps(new Aabb(-0.8f, 0.5f, -0.4f, 0.9f)));
    }

    [Test]
    public void DashOrb_MovesStraightAtAngle_AndClampsTo70()
    {
        var world = new SimWorld();
        world.AddInteractable(InteractableType.OrbDashGreen, new Obb(new Vector2(0f, 20f), new Vector2(1.2f, 1.2f), 0f), 30f);
        var sim = InAir(20f, world: world);
        sim.Step(true);
        sim.Step(true);
        float angle = Mathf.Atan2(sim.LastDelta.y, sim.LastDelta.x) * Mathf.Rad2Deg;
        Assert.AreEqual(30f, angle, 0.01f);
        sim.Step(false);
        Assert.AreEqual(-table.gravity, sim.Vel, VelTolerance, "떼면 y속도 0에서 중력 낙하");

        var steep = new SimWorld();
        steep.AddInteractable(InteractableType.OrbDashGreen, new Obb(new Vector2(0f, 20f), new Vector2(1.2f, 1.2f), 0f), 85f);
        var sim2 = InAir(20f, world: steep);
        sim2.Step(true);
        sim2.Step(true);
        Assert.AreEqual(70f, Mathf.Atan2(sim2.LastDelta.y, sim2.LastDelta.x) * Mathf.Rad2Deg, 0.01f);
    }

    [Test]
    public void ToggleOrb_TogglesGroup()
    {
        var world = new SimWorld();
        world.AddInteractable(InteractableType.OrbToggle, new Obb(new Vector2(0f, 20f), new Vector2(1.2f, 1.2f), 0f), 0f, 0, 7);
        var block = world.AddSolid(new Aabb(30f, 0f, 31f, 1f), 7);
        Assert.IsTrue(world.IsEnabled(block));
        var sim = InAir(20f, world: world);
        sim.Step(true);
        Assert.IsFalse(world.IsEnabled(block));
        world.ResetGroups();
        Assert.IsTrue(world.IsEnabled(block));
    }

    [Test]
    public void TeleportPortal_MovesToLinkedExit()
    {
        var world = GroundWorld();
        world.AddInteractable(InteractableType.PortalTeleportIn, new Obb(new Vector2(3f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f, 0, 2);
        world.AddInteractable(InteractableType.PortalTeleportOut, new Obb(new Vector2(40f, 6.5f), new Vector2(0.5f, 3f), 0f), 0f, 0, 2);
        var sim = OnGround(world);
        for (int i = 0; i < 80 && !sim.TeleportedThisTick; i++) sim.Step(false);
        Assert.IsTrue(sim.TeleportedThisTick);
        // 같은 틱 안에서 출구로 옮긴 뒤 한 틱만큼 이동
        Assert.AreEqual(40f + sim.HorizontalPerTick, sim.Position.x, 1e-3f);
        Assert.AreEqual(5.5f, sim.Position.y, 0.05f);
    }

    // ───────── 비행 모드 경계 ─────────

    static SimObject AddPortal(SimWorld world, InteractableType type, float x, float y, bool freeFly = false)
    {
        var o = world.AddInteractable(type, new Obb(new Vector2(x, y), new Vector2(0.8f, 2.6f), 0f), 0f);
        o.freeFly = freeFly;
        return o;
    }

    [Test]
    public void ShipPortal_MakesBorder_HoldStopsAtCeiling()
    {
        var world = GroundWorld();
        AddPortal(world, InteractableType.PortalShip, 3f, 1.5f);
        var sim = OnGround(world);
        for (int i = 0; i < 240 * 4; i++) sim.Step(sim.Position.x > 3f);
        Assert.IsTrue(sim.HasBorder);
        Assert.AreEqual(0f, sim.BorderBottom, 1e-4f, "바닥 근처 포탈은 레벨 바닥이 경계 바닥");
        Assert.AreEqual(10f, sim.BorderTop, 1e-4f);
        Assert.IsFalse(sim.Dead);
        Assert.IsTrue(sim.OnCeiling, "천장 경계에 막혀야 합니다");
        Assert.AreEqual(10f - 0.5f, sim.Position.y, 1e-3f);
    }

    [Test]
    public void BallPortal_MakesBorder_FlipLandsOnCeiling()
    {
        var world = GroundWorld();
        AddPortal(world, InteractableType.PortalBall, 3f, 1.5f);
        var sim = OnGround(world);
        for (int i = 0; i < 40; i++) sim.Step(false);
        Assert.AreEqual(GameMode.Ball, sim.Mode);
        Assert.IsTrue(sim.HasBorder);
        sim.Step(true);
        for (int i = 0; i < 240 * 2; i++) sim.Step(false);
        Assert.IsFalse(sim.Dead);
        Assert.IsTrue(sim.Grounded, "뒤집힌 볼은 천장 경계에 붙어 굴러야 합니다");
        Assert.AreEqual(10f - 0.5f, sim.Position.y, 1e-3f);
    }

    [Test]
    public void SpiderPortal_MakesBorder_TeleportsToCeiling()
    {
        var world = GroundWorld();
        AddPortal(world, InteractableType.PortalSpider, 3f, 1.5f);
        var sim = OnGround(world);
        for (int i = 0; i < 40; i++) sim.Step(false);
        Assert.AreEqual(GameMode.Spider, sim.Mode);
        Assert.IsTrue(sim.HasBorder);
        sim.Step(true);
        Assert.IsTrue(sim.Grounded, "천장 경계로 순간이동");
        Assert.AreEqual(10f - 0.5f, sim.Position.y, 1e-3f);
    }

    [Test]
    public void DualPortal_MakesBorder_EvenAsCube_AndDualOffClears()
    {
        var world = GroundWorld();
        AddPortal(world, InteractableType.PortalDualOn, 3f, 1.5f);
        AddPortal(world, InteractableType.PortalCube, 8f, 1.5f);
        AddPortal(world, InteractableType.PortalDualOff, 14f, 1.5f);
        var sim = OnGround(world);
        for (int i = 0; i < 400 && sim.Position.x < 5f; i++) sim.Step(false);
        Assert.IsTrue(sim.DualActive);
        Assert.AreEqual(GameMode.Cube, sim.Mode);
        Assert.IsTrue(sim.HasBorder, "듀얼 포탈은 큐브에서도 경계를 만듦");
        Assert.AreEqual(0f, sim.BorderBottom, 1e-4f);
        Assert.AreEqual(10f, sim.BorderTop, 1e-4f);
        var dual = sim.CloneForDual();
        Assert.IsTrue(dual.HasBorder, "두 번째 플레이어도 같은 경계");

        for (int i = 0; i < 400 && sim.Position.x < 10f; i++) sim.Step(false);
        Assert.IsTrue(sim.HasBorder, "듀얼 중 큐브 포탈은 경계를 지우지 않음");

        for (int i = 0; i < 400 && sim.Position.x < 16f; i++) sim.Step(false);
        Assert.IsFalse(sim.DualActive);
        Assert.IsFalse(sim.HasBorder, "듀얼이 끝나면 큐브는 경계가 사라짐");
    }

    [Test]
    public void FreeFlyPortal_HasNoBorder()
    {
        var world = GroundWorld();
        AddPortal(world, InteractableType.PortalShip, 3f, 1.5f, true);
        var sim = OnGround(world);
        for (int i = 0; i < 240 * 4; i++) sim.Step(sim.Position.x > 3f);
        Assert.IsFalse(sim.HasBorder);
        Assert.Greater(sim.Position.y, 10f);
    }

    [Test]
    public void HighPortal_BorderFloorCatchesFall_CubePortalClears()
    {
        var world = GroundWorld();
        AddPortal(world, InteractableType.PortalUfo, 1f, 20.3f);
        AddPortal(world, InteractableType.PortalCube, 30f, 15.5f);
        var sim = InAir(20.3f, world: world);
        for (int i = 0; i < 400 && sim.Position.x < 20f; i++) sim.Step(false);
        Assert.IsTrue(sim.HasBorder);
        Assert.AreEqual(15f, sim.BorderBottom, 1e-4f, "round(20.3 - 5) = 15");
        Assert.AreEqual(25f, sim.BorderTop, 1e-4f);
        Assert.IsTrue(sim.Grounded, "경계 바닥에 착지");
        Assert.AreEqual(15.5f, sim.Position.y, 1e-3f);

        for (int i = 0; i < 400 && sim.Position.x < 31f; i++) sim.Step(false);
        Assert.AreEqual(GameMode.Cube, sim.Mode);
        Assert.IsFalse(sim.HasBorder, "비행이 아닌 모드 포탈은 경계를 없앰");
        for (int i = 0; i < 240; i++) sim.Step(false);
        Assert.IsTrue(sim.Grounded);
        Assert.AreEqual(0.5f, sim.Position.y, 1e-3f, "경계가 사라져 진짜 바닥까지 떨어짐");
        Assert.IsFalse(sim.Dead);
    }

    [Test]
    public void LevelFile_KeepsFreeFly_AndOldFilesDefaultToBorder()
    {
        var level = LevelStorage.CreateNew();
        level.objects.Add(new PlacedObject(17, 10, 6, 0) { freeFly = true });
        var loaded = LevelStorage.FromJson(JsonUtility.ToJson(level));
        Assert.IsTrue(loaded.objects[0].freeFly);
        Assert.IsTrue(loaded.objects[0].SameAs(level.objects[0]));

        const string noField = "{\"formatVersion\":2,\"id\":\"x\",\"name\":\"n\",\"startSpeed\":1,\"objects\":[{\"id\":17,\"x\":10,\"y\":6,\"rot\":0,\"group\":0}]}";
        Assert.IsFalse(LevelStorage.FromJson(noField).objects[0].freeFly);
    }

    [Test]
    public void TeleportOrb_NeedsPress_ThenMovesToLinkedExit()
    {
        var world = GroundWorld();
        world.AddInteractable(InteractableType.OrbTeleport, new Obb(new Vector2(3f, 1.5f), new Vector2(1.2f, 1.2f), 0f), 0f, 0, 3);
        world.AddInteractable(InteractableType.PortalTeleportOut, new Obb(new Vector2(40f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f, 0, 3);

        var idle = OnGround(world);
        for (int i = 0; i < 120; i++) idle.Step(false);
        Assert.Less(idle.Position.x, 10f, "누르지 않으면 발동하지 않음");

        var world2 = GroundWorld();
        world2.AddInteractable(InteractableType.OrbTeleport, new Obb(new Vector2(3f, 1.5f), new Vector2(1.2f, 1.2f), 0f), 0f, 0, 3);
        world2.AddInteractable(InteractableType.PortalTeleportOut, new Obb(new Vector2(40f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f, 0, 3);
        var sim = OnGround(world2);
        bool teleported = false;
        for (int i = 0; i < 120 && !teleported; i++)
        {
            // 오브 위를 지날 때 한 번 누름 (큐브 점프도 함께 일어나지만 오브가 먼저 발동)
            sim.Step(sim.Position.x > 2.6f && sim.Position.x < 3f);
            teleported = sim.TeleportedThisTick;
        }
        Assert.IsTrue(teleported);
        Assert.AreEqual(40f, sim.Position.x, 0.1f);
    }

    [Test]
    public void MiniPortal_KeepsFeetOnGround()
    {
        var world = GroundWorld();
        world.AddInteractable(InteractableType.PortalSizeMini, new Obb(new Vector2(3f, 1.5f), new Vector2(0.5f, 3f), 0f), 0f);
        var sim = OnGround(world);
        for (int i = 0; i < 100; i++) sim.Step(false);
        Assert.IsTrue(sim.Mini);
        Assert.AreEqual(0.3f, sim.Position.y, 1e-3f);
        Assert.IsTrue(sim.Grounded);
    }

    // ───────── 저장 파일 ─────────

    [Test]
    public void LevelFile_Version1_ReadsAsNormalSpeed()
    {
        const string v1 = "{\"formatVersion\":1,\"id\":\"abc\",\"name\":\"Old\",\"bgmIndex\":0,\"scrollSpeed\":11.5," +
                          "\"updatedAt\":\"\",\"objects\":[{\"id\":1,\"x\":50,\"y\":2,\"rot\":0}]}";
        var level = LevelStorage.FromJson(v1);
        Assert.IsNotNull(level);
        Assert.AreEqual(CustomLevel.CurrentFormatVersion, level.formatVersion);
        Assert.AreEqual(SpeedType.Normal, level.StartSpeed);
        Assert.AreEqual(1, level.objects.Count);
        Assert.AreEqual(0, level.objects[0].group);
    }

    [Test]
    public void LevelFile_Version2_KeepsStartSpeedAndGroup()
    {
        var level = new CustomLevel { id = "x", StartSpeed = SpeedType.Quadruple };
        level.objects.Add(new PlacedObject(3, 10, 2, 0) { group = 4 });
        var loaded = LevelStorage.FromJson(JsonUtility.ToJson(level));
        Assert.AreEqual(SpeedType.Quadruple, loaded.StartSpeed);
        Assert.AreEqual(4, loaded.objects[0].group);
    }
}

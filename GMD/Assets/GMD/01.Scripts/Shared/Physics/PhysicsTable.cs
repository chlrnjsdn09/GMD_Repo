using UnityEngine;

/// <summary>
/// 플레이어 물리 수치 한 곳. 모든 값은 1배속, 초당 240틱 기준입니다 (출처: 레벨 에디터 오브젝트 목록 문서의 "오브젝트별 물리 수치").
/// 다른 배속의 중력, 가속도, 패드와 오브 세기는 PlayerSim이 틱마다 1배속 값 ÷ 0.9 × 현재 배속의 시간 계수로 계산합니다.
/// 자료가 바뀌면 이 에셋(04.Data/PhysicsTable)만 고치면 됩니다.
/// </summary>
[CreateAssetMenu(menuName = "GMD/Physics Table", fileName = "PhysicsTable")]
public class PhysicsTable : ScriptableObject
{
    [Header("단위 (1블록 = 30유닛, 1 Vel = 60유닛/초)")]
    public float unitsPerBlock = 30f;
    public float unitsPerVelPerSecond = 60f;

    [Header("배속 (0.5, 1, 2, 3, 4배속 순서)")]
    [Tooltip("가로 이동 속도 (블록/초). 시간 계수를 곱하지 않습니다.")]
    public float[] speedBlocksPerSecond = { 8.372f, 10.386f, 12.914f, 15.6f, 19.2f };
    [Tooltip("세로 이동에만 곱하는 시간 계수")]
    public float[] timeFactor = { 0.7f, 0.9f, 1.1f, 1.3f, 1.6f };
    [Tooltip("1배속의 시간 계수. 다른 배속의 세기 = 1배속 값 ÷ 이 값 × 시간 계수")]
    public float baseTimeFactor = 0.9f;
    [Tooltip("켜면 패드와 오브 세기도 시간 계수에 비례합니다 (정해진 사항). 끄면 모든 배속에서 1배속 세기를 씁니다.")]
    public bool scaleImpulsesWithSpeed = true;

    [Header("크기와 히트박스 (블록)")]
    public float normalSize = 1f;
    public float miniSize = 0.6f;
    [Tooltip("미니 크기의 점프, 패드, 오브 초기 속도 배율")]
    public float miniImpulseScale = 0.8f;
    [Tooltip("가시 판정 크기 (몸 크기 대비)")]
    public float hazardHitboxScale = 0.9f;
    [Tooltip("블록에 끼면 사망하는 안쪽 판정 크기 (몸 크기 대비)")]
    public float innerHitboxScale = 0.3f;
    [Tooltip("웨이브의 가시 판정 크기 (몸 크기 대비)")]
    public float waveHitboxScale = 0.4f;

    [Header("공통 중력")]
    [Tooltip("큐브 중력 (Vel/틱)")]
    public float gravity = 0.2156f;
    [Tooltip("큐브, 로봇, 볼, 스파이더 최대 낙하 속도 (Vel)")]
    public float terminalVelocity = 15f;

    [Header("큐브")]
    [Tooltip("배속별 점프 초기 속도 (Vel). 시간 계수에 비례하지 않는 예외 값")]
    public float[] cubeJumpBySpeed = { 10.62f, 11.18f, 11.42f, 11.23f, 11.23f };

    [Header("로봇")]
    public float robotJump = 5.59f;
    public float robotMiniJump = 4.47f;
    [Tooltip("등속 상승을 유지할 수 있는 최대 홀드 틱 수")]
    public int robotMaxHoldTicks = 60;

    [Header("볼")]
    public float ballJump = 3.354f;
    public float ballMiniJump = 2.683f;
    public float ballGravityScale = 0.58f;

    [Header("스파이더")]
    public float spiderGravityScale = 0.58f;
    [Tooltip("순간이동할 반대쪽 면을 찾는 최대 거리 (블록)")]
    public float spiderSearchDistance = 60f;

    [Header("스윙")]
    public float swingGravityScale = 0.6f;
    [Tooltip("클릭할 때 y속도에 곱하는 값")]
    public float swingFlipVelocityScale = 0.8f;
    public float swingTerminalVelocity = 8f;

    [Header("UFO")]
    public float ufoJump = 7f;
    public float ufoMiniJump = 7.07f;
    public float ufoGravityScale = 0.38f;
    public float ufoMiniGravityScale = 0.47f;
    public float ufoTerminalVelocity = 6.4f;

    [Header("쉽 (1배속 Vel/틱)")]
    [Tooltip("홀드, 상승 중 가속도. 하강 중 홀드는 2배, 상승 중 뗌은 3배")]
    public float shipAcceleration = 0.086238f;
    public float shipHoldFallingScale = 2f;
    public float shipReleaseRisingScale = 3f;
    public float shipMaxRise = 8f;
    public float shipMaxFall = 6.4f;
    [Tooltip("미니 쉽 추력 배율. 자료에 수치가 없어 임시값")]
    public float shipMiniAccelerationScale = 1.2f;

    [Header("웨이브 (기울기 = tan 각도)")]
    public float waveSlope = 1f;      // 45°
    public float waveMiniSlope = 2f;  // 63.43°

    [Header("패드, 오브: 큐브, 로봇, 쉽, UFO (Vel)")]
    public float padYellow = 16f;
    public float padPink = 10.4f;
    public float padRed = 20f;
    [Tooltip("이 속도를 준 뒤 중력 반전")]
    public float padBlue = 6.4f;
    public float orbYellow = 11.18f;
    public float orbPink = 8.05f;
    public float orbRed = 15.43f;

    [Header("패드, 오브: 볼, 스파이더 (Vel)")]
    public float ballPadYellow = 9.6f;
    public float ballPadPink = 6.72f;
    public float ballPadRed = 12f;
    public float ballPadBlue = 3.84f;
    public float ballOrbYellow = 7.83f;
    public float ballOrbPink = 6.03f;
    public float ballOrbRed = 10.49f;

    [Header("패드, 오브: 스윙 (Vel)")]
    public float swingPadYellow = 9.6f;
    public float swingPadPink = 6.24f;
    public float swingPadRed = 12f;
    public float swingPadBlue = 3.84f;
    public float swingOrbYellow = 6.71f;
    public float swingOrbPink = 4.83f;
    public float swingOrbRed = 9.26f;

    [Header("특수 오브")]
    [Tooltip("초록 오브: 로봇은 큐브 값의 이 배율")]
    public float greenOrbRobotScale = 0.9f;
    public float greenOrbShip = 7.83f;
    public float greenOrbUfo = 8f;
    public float blackOrb = 15f;
    public float blackOrbShipSwing = 14f;
    public float blackOrbUfo = 11.2f;
    [Tooltip("대시 오브 이동 각도 제한 (±도)")]
    public float dashMaxAngle = 70f;
    [Tooltip("이 틱 수 이상 눌러야 대시가 시작됩니다")]
    public int dashMinHoldTicks = 2;
    [Tooltip("분홍 대시 오브를 짧게 눌렀을 때 y속도 배율")]
    public float dashPinkTapScale = 0.5f;

    [Header("포탈")]
    [Tooltip("중력 포탈로 중력이 바뀔 때 화면 기준 y속도에 곱하는 값. 자료에 없어 임시값")]
    public float gravityPortalVelocityScale = 0.5f;
    [Tooltip("쉽, UFO, 웨이브, 스윙 포탈이 만드는 바닥~천장 경계 높이 (블록). 자료에 없어 임시값 (화면 세로 10칸과 같음)")]
    public float flyingBorderHeight = 10f;
    [Tooltip("경계 바닥의 최저 높이 (레벨 바닥 윗면)")]
    public float flyingBorderMinBottom = 0f;

    [Header("사망 높이 (블록)")]
    public float killBelowY = -15f;
    public float killAboveY = 150f;

    /// <summary>에셋 없이 쓸 기본값 (테스트, 에셋이 연결 안 된 씬)</summary>
    public static PhysicsTable CreateDefault()
    {
        var table = CreateInstance<PhysicsTable>();
        table.name = "PhysicsTable (Default)";
        table.hideFlags = HideFlags.DontSave;
        return table;
    }

    public int SpeedIndex(SpeedType speed) => Mathf.Clamp((int)speed, 0, speedBlocksPerSecond.Length - 1);

    /// <summary>가로 이동 (블록/틱)</summary>
    public float HorizontalPerTick(SpeedType speed) => speedBlocksPerSecond[SpeedIndex(speed)] / PlayerSim.TicksPerSecond;

    public float TimeFactor(SpeedType speed) => timeFactor[SpeedIndex(speed)];

    /// <summary>세로 이동 (블록/틱) = y속도 × 60 × 시간 계수 ÷ 30 ÷ 240</summary>
    public float VerticalPerVel(SpeedType speed) =>
        unitsPerVelPerSecond * TimeFactor(speed) / unitsPerBlock / PlayerSim.TicksPerSecond;

    /// <summary>중력, 가속도의 배속 배율 (1배속 = 1)</summary>
    public float ForceScale(SpeedType speed) => TimeFactor(speed) / baseTimeFactor;

    /// <summary>패드와 오브 세기의 배속 배율</summary>
    public float ImpulseScale(SpeedType speed) => scaleImpulsesWithSpeed ? ForceScale(speed) : 1f;

    public float CubeJump(SpeedType speed) => cubeJumpBySpeed[SpeedIndex(speed)];
}

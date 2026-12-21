using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 플레이어 컨트롤러. 입력을 모아 FixedUpdate(1/240초)마다 PlayerSim을 1틱 돌리고,
/// 화면에는 두 틱 사이를 보간한 위치를 그립니다. 이동 계산은 모두 PlayerSim에 있습니다.
/// Rigidbody2D는 Kinematic으로 두어 Unity 중력과 충돌을 쓰지 않습니다.
/// 듀얼 포탈을 지나면 중력이 반대인 두 번째 PlayerSim과 그림을 만들어 같은 입력으로 움직입니다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Tooltip("물리 수치. 비우면 기본값")]
    public PhysicsTable table;

    [Header("Visual")]
    [Tooltip("모드별 그림의 부모. 회전 연출은 여기만 돌립니다.")]
    public Transform spriteRoot;
    public PlayerVisual visual;
    public PlayerHitbox hitbox;

    public PlayerSim Sim { get; private set; }
    /// <summary>듀얼 상태의 두 번째 플레이어 (없으면 null)</summary>
    public PlayerSim DualSim { get; private set; }
    public bool ControlEnabled { get; private set; }
    public bool IsGrounded => Sim.Grounded;
    public bool Mirrored => Sim.Mirrored;

    /// <summary>카메라가 따라갈 위치. 듀얼이면 두 플레이어의 가운데</summary>
    public Vector2 CameraFocus
    {
        get
        {
            Vector2 p = transform.position;
            if (dualView != null) p.y = (p.y + dualView.position.y) / 2f;
            return p;
        }
    }

    public event Action Died;

    Rigidbody2D rb;
    InputAction jumpAction;
    bool held;
    bool pendingPress;
    bool pressStartedOverUI;
    Vector2 prevPos, curPos;
    Vector2 dualPrev, dualCur;
    Transform dualView;
    PlayerVisual dualVisual;
    PlayerHitbox dualHitbox;
    FlyBorderView borderView;
    static bool timestepWarned;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.None;
        rb.freezeRotation = true;

        if (table == null) table = PhysicsTable.CreateDefault();
        Sim = new PlayerSim(table, new SimWorld());
        if (visual == null && spriteRoot != null) visual = spriteRoot.GetComponent<PlayerVisual>();
        borderView = FlyBorderView.Create(this);

        if (Mathf.Abs(Time.fixedDeltaTime - PlayerSim.TickDt) > 1e-6f)
        {
            if (!timestepWarned) Debug.LogWarning($"[PlayerMovement] Fixed Timestep이 {Time.fixedDeltaTime}초라 1/240초로 바꿉니다. Project Settings > Time을 확인하세요.");
            timestepWarned = true;
            Time.fixedDeltaTime = PlayerSim.TickDt;
        }

        // 프로젝트가 Input System 전용이므로 코드에서 Jump 액션을 만듭니다 (키보드/마우스/터치/패드).
        jumpAction = new InputAction("Jump", InputActionType.Button);
        jumpAction.AddBinding("<Keyboard>/space");
        jumpAction.AddBinding("<Keyboard>/upArrow");
        jumpAction.AddBinding("<Keyboard>/w");
        jumpAction.AddBinding("<Mouse>/leftButton");
        jumpAction.AddBinding("<Touchscreen>/primaryTouch/press");
        jumpAction.AddBinding("<Gamepad>/buttonSouth");
    }

    void OnEnable() => jumpAction.Enable();
    void OnDisable() => jumpAction.Disable();

    void OnDestroy()
    {
        jumpAction.Dispose();
        RemoveDual();
        if (borderView != null) Destroy(borderView.gameObject);
    }

    /// <summary>레벨이 만들어진 뒤 GameManager가 판정 월드를 넘겨줍니다.</summary>
    public void SetWorld(SimWorld world)
    {
        Sim.World = world;
        if (DualSim != null) DualSim.World = world;
    }

    // ───────────────────────── 입력 / 화면 ─────────────────────────

    void Update()
    {
        // UI 버튼(일시정지 등)을 누르려고 시작한 클릭/터치는 점프로 쓰지 않음
        if (jumpAction.WasPressedThisFrame())
        {
            bool isPointer = jumpAction.activeControl != null && jumpAction.activeControl.device is Pointer;
            pressStartedOverUI = isPointer && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            // 한 프레임 안에 눌렀다 뗀 짧은 입력도 다음 틱에 한 번은 누름으로 전달
            if (!pressStartedOverUI && ControlEnabled) pendingPress = true;
        }
        held = ControlEnabled && jumpAction.IsPressed() && !pressStartedOverUI;

        if (!ControlEnabled) return;
        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        transform.position = Vector2.Lerp(prevPos, curPos, alpha);
        if (dualView != null) dualView.position = Vector2.Lerp(dualPrev, dualCur, alpha);
        UpdateVisuals();
    }

    void UpdateVisuals()
    {
        float scale = Sim.Size / table.normalSize;
        transform.localScale = new Vector3(scale, scale, 1f);
        if (visual != null) visual.UpdateVisual(Sim, Time.deltaTime);
        if (hitbox != null) hitbox.Apply(Sim);
        if (dualView != null)
        {
            float s = DualSim.Size / table.normalSize;
            dualView.localScale = new Vector3(s, s, 1f);
            if (dualVisual != null) dualVisual.UpdateVisual(DualSim, Time.deltaTime);
            if (dualHitbox != null) dualHitbox.Apply(DualSim);
        }
    }

    // ───────────────────────── 틱 ─────────────────────────

    void FixedUpdate()
    {
        if (!ControlEnabled) return;

        bool input = held || pendingPress;
        pendingPress = false;

        prevPos = Sim.Position;
        if (DualSim != null) dualPrev = DualSim.Position;
        StepAll(input);
        curPos = Sim.Position;
        if (Sim.TeleportedThisTick) prevPos = curPos;
        if (DualSim != null)
        {
            dualCur = DualSim.Position;
            if (DualSim.TeleportedThisTick) dualPrev = dualCur;
        }

        if (Sim.Dead || (DualSim != null && DualSim.Dead))
        {
            transform.position = curPos;
            ControlEnabled = false;
            Died?.Invoke();
        }
    }

    struct SharedState
    {
        public GameMode mode;
        public SpeedType speed;
        public bool mini, mirrored, dual, border;
        public float borderBottom;

        public static SharedState Of(PlayerSim s) => new SharedState
        {
            mode = s.Mode, speed = s.Speed, mini = s.Mini, mirrored = s.Mirrored, dual = s.DualActive,
            border = s.HasBorder, borderBottom = s.BorderBottom,
        };
    }

    void StepAll(bool input)
    {
        var a0 = SharedState.Of(Sim);
        var b0 = DualSim != null ? SharedState.Of(DualSim) : default;

        Sim.Step(input);
        if (DualSim != null)
        {
            DualSim.Step(input);
            // 모드, 배속, 크기, 미러, 듀얼 포탈은 한 명이 지나면 둘 다 바뀝니다 (가로 위치를 맞추기 위해).
            Sync(Sim, a0, DualSim, b0);
            Sync(DualSim, b0, Sim, a0);
        }

        if (DualSim == null && Sim.DualActive) SpawnDual();
        else if (DualSim != null && !Sim.DualActive) RemoveDual();
    }

    static void Sync(PlayerSim from, SharedState before, PlayerSim to, SharedState toBefore)
    {
        if (from.Mode != before.mode && to.Mode == toBefore.mode) to.SetMode(from.Mode);
        if (from.Speed != before.speed && to.Speed == toBefore.speed) to.Speed = from.Speed;
        if (from.Mini != before.mini && to.Mini == toBefore.mini) to.SetMini(from.Mini);
        if (from.Mirrored != before.mirrored && to.Mirrored == toBefore.mirrored) to.Mirrored = from.Mirrored;
        if (from.DualActive != before.dual && to.DualActive == toBefore.dual) to.DualActive = from.DualActive;
        // 모드 포탈을 지나 경계가 바뀌었으면 다른 플레이어도 같은 경계를 씁니다.
        if (from.Mode != before.mode || from.HasBorder != before.border || from.BorderBottom != before.borderBottom)
            to.CopyBorderFrom(from);
    }

    void SpawnDual()
    {
        DualSim = Sim.CloneForDual();
        dualPrev = dualCur = DualSim.Position;
        if (spriteRoot == null) return;

        var root = new GameObject("DualPlayer").transform;
        root.position = DualSim.Position;
        var sprite = Instantiate(spriteRoot.gameObject, root, false);
        sprite.name = spriteRoot.name;
        sprite.transform.localPosition = Vector3.zero;
        dualView = root;
        dualVisual = sprite.GetComponent<PlayerVisual>();
        if (dualVisual != null) dualVisual.ResetVisual();

        // 히트박스 표시도 함께 (판정 계산은 DualSim이 함)
        if (hitbox != null)
        {
            var hb = Instantiate(hitbox.gameObject, root, false);
            hb.name = hitbox.name;
            hb.transform.localPosition = Vector3.zero;
            dualHitbox = hb.GetComponent<PlayerHitbox>();
            if (dualHitbox != null) dualHitbox.Apply(DualSim);
        }
    }

    void RemoveDual()
    {
        DualSim = null;
        if (dualView != null) Destroy(dualView.gameObject);
        dualView = null;
        dualVisual = null;
        dualHitbox = null;
    }

    // ───────────────────────── GameManager가 부르는 것 ─────────────────────────

    /// <summary>스폰 위치로 되돌리고 조작을 켭니다.</summary>
    public void ResetTo(Vector2 position, SpeedType startSpeed)
    {
        RemoveDual();
        if (Sim.World != null) Sim.World.ResetGroups();
        Sim.Reset(position, startSpeed);
        prevPos = curPos = position;
        rb.simulated = true;
        rb.position = position;
        transform.position = position;
        transform.localScale = Vector3.one;
        held = false;
        // 리셋 순간 이미 누르고 있던 입력은 무시하지 않음 (GD처럼 누른 채로 시작 가능)
        pressStartedOverUI = false;
        pendingPress = false;
        if (spriteRoot != null) spriteRoot.gameObject.SetActive(true);
        if (visual != null) visual.ResetVisual();
        if (hitbox != null) hitbox.Apply(Sim);
        ControlEnabled = true;
    }

    /// <summary>사망: 조작을 끄고 그림을 숨깁니다.</summary>
    public void Kill()
    {
        ControlEnabled = false;
        rb.simulated = false;
        if (spriteRoot != null) spriteRoot.gameObject.SetActive(false);
        if (dualView != null) dualView.gameObject.SetActive(false);
    }

    /// <summary>클리어: 제자리에 멈춥니다.</summary>
    public void Stop()
    {
        ControlEnabled = false;
        rb.simulated = false;
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 자동 전진, 점프, 착지 판정. 물리는 FixedUpdate에서, 입력은 "눌림 여부"만 Update에서 읽습니다.
/// 회전 연출은 spriteRoot(그림)만 돌리고 Rigidbody/히트박스는 회전시키지 않습니다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Move")]
    [Tooltip("초당 이동 칸 수. GameManager가 LevelData.scrollSpeed로 덮어씁니다.")]
    public float moveSpeed = 10.4f;

    [Header("Jump")]
    [Tooltip("점프 최고 높이 (칸)")]
    public float jumpHeight = 2.1f;
    [Tooltip("점프 후 최고점까지 걸리는 시간 (초)")]
    public float timeToApex = 0.21f;
    public float maxFallSpeed = 26f;

    [Header("Ground Check")]
    public LayerMask solidMask;
    public Vector2 groundCheckSize = new Vector2(0.9f, 0.08f);
    [Tooltip("플레이어 중심에서 발밑까지 거리")]
    public float groundCheckOffset = 0.5f;

    [Header("Visual")]
    public Transform spriteRoot;
    [Tooltip("공중 회전 속도 (도/초). 음수면 시계 방향")]
    public float airSpinSpeed = -430f;
    public float landSnapSpeed = 1080f;

    public bool IsGrounded { get; private set; }
    /// <summary>Solid의 옆면이나 천장에 부딪혔는지. PlayerHitbox가 읽어서 사망 처리합니다.</summary>
    public bool Crashed { get; private set; }
    public bool ControlEnabled { get; private set; }

    Rigidbody2D rb;
    InputAction jumpAction;
    float jumpVelocity;
    bool jumpHeld;
    bool pressStartedOverUI;
    readonly ContactPoint2D[] contacts = new ContactPoint2D[8];

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        ApplyJumpTuning();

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
    void OnDestroy() => jumpAction.Dispose();

    void OnValidate()
    {
        if (rb != null) ApplyJumpTuning();
    }

    /// <summary>점프 높이/시간으로 중력과 점프 속도를 계산합니다.</summary>
    public void ApplyJumpTuning()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        float gravity = 2f * jumpHeight / (timeToApex * timeToApex);
        rb.gravityScale = gravity / Mathf.Abs(Physics2D.gravity.y);
        jumpVelocity = gravity * timeToApex;
    }

    void Update()
    {
        // UI 버튼(일시정지 등)을 누르려고 시작한 클릭/터치는 점프로 쓰지 않음
        if (jumpAction.WasPressedThisFrame())
        {
            bool isPointer = jumpAction.activeControl != null && jumpAction.activeControl.device is Pointer;
            pressStartedOverUI = isPointer && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        jumpHeld = ControlEnabled && jumpAction.IsPressed() && !pressStartedOverUI;
        UpdateSpriteRotation();
    }

    void FixedUpdate()
    {
        if (!ControlEnabled) return;

        IsGrounded = CheckGround();

        Vector2 v = rb.linearVelocity;
        v.x = moveSpeed;
        // 누르고 있으면 착지하는 순간 바로 다시 점프 (GD식)
        if (IsGrounded && jumpHeld && v.y <= 0.01f)
        {
            v.y = jumpVelocity;
            IsGrounded = false;
        }
        v.y = Mathf.Max(v.y, -maxFallSpeed);
        rb.linearVelocity = v;
    }

    bool CheckGround()
    {
        Vector2 center = rb.position + Vector2.down * groundCheckOffset;
        return Physics2D.OverlapBox(center, groundCheckSize, 0f, solidMask) != null;
    }

    void OnCollisionEnter2D(Collision2D collision) => CheckCrash(collision);
    void OnCollisionStay2D(Collision2D collision) => CheckCrash(collision);

    void CheckCrash(Collision2D collision)
    {
        if (!ControlEnabled) return;
        if ((solidMask.value & (1 << collision.gameObject.layer)) == 0) return;

        int count = collision.GetContacts(contacts);
        for (int i = 0; i < count; i++)
        {
            Vector2 n = contacts[i].normal;
            // 진행 방향 앞의 벽(normal이 왼쪽) 또는 천장(normal이 아래)
            if (n.x < -0.7f || n.y < -0.7f)
            {
                Crashed = true;
                return;
            }
        }
    }

    void UpdateSpriteRotation()
    {
        if (spriteRoot == null || !ControlEnabled) return;

        float z = spriteRoot.localEulerAngles.z;
        if (IsGrounded)
        {
            float target = Mathf.Round(z / 90f) * 90f;
            z = Mathf.MoveTowardsAngle(z, target, landSnapSpeed * Time.deltaTime);
        }
        else
        {
            z += airSpinSpeed * Time.deltaTime;
        }
        spriteRoot.localRotation = Quaternion.Euler(0f, 0f, z);
    }

    /// <summary>스폰 위치로 되돌리고 조작을 켭니다.</summary>
    public void ResetTo(Vector2 position)
    {
        rb.simulated = true;
        rb.position = position;
        transform.position = position;
        rb.linearVelocity = Vector2.zero;
        Crashed = false;
        IsGrounded = false;
        jumpHeld = false;
        // 리셋 순간 이미 누르고 있던 입력은 무시하지 않음 (GD처럼 누른 채로 시작 가능)
        pressStartedOverUI = false;
        if (spriteRoot != null)
        {
            spriteRoot.gameObject.SetActive(true);
            spriteRoot.localRotation = Quaternion.identity;
        }
        ControlEnabled = true;
    }

    /// <summary>사망: 조작과 물리를 끄고 그림을 숨깁니다.</summary>
    public void Kill()
    {
        ControlEnabled = false;
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        if (spriteRoot != null) spriteRoot.gameObject.SetActive(false);
    }

    /// <summary>클리어: 제자리에 멈춥니다.</summary>
    public void Stop()
    {
        ControlEnabled = false;
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(transform.position + Vector3.down * groundCheckOffset, groundCheckSize);
    }
}

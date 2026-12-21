using UnityEngine;

/// <summary>
/// 플레이어 x는 고정 오프셋으로 바로 따라가고, y는 화면 위/아래 여유를 벗어날 때만 부드럽게 따라갑니다.
/// player가 연결돼 있으면 듀얼일 때 두 플레이어의 가운데를 따라가고, 미러 포탈 상태면 화면을 좌우로 뒤집습니다.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    [Tooltip("연결하면 듀얼 가운데 위치와 미러 상태를 씁니다")]
    public PlayerMovement player;
    [Tooltip("플레이어보다 얼마나 앞(오른쪽)을 비출지")]
    public float xOffset = 5f;
    [Tooltip("카메라가 내려갈 수 있는 최저 y (바닥이 화면 아래쪽에 보이도록)")]
    public float minY = 2.5f;
    [Tooltip("플레이어가 카메라 중심보다 이만큼 위로 가면 따라 올라감")]
    public float upperMargin = 2f;
    [Tooltip("플레이어가 카메라 중심보다 이만큼 아래로 가면 따라 내려감")]
    public float lowerMargin = 2.5f;
    public float ySmoothTime = 0.15f;
    [Tooltip("미러 전환에 걸리는 시간 (초)")]
    public float mirrorTime = 0.35f;
    [Tooltip("비행 모드 경계가 있을 때 경계 위아래로 더 보여 줄 여백 (블록)")]
    public float borderMargin = 0.5f;
    [Tooltip("경계에 맞춰 화면 크기가 바뀌는 속도 (orthographicSize/초)")]
    public float zoomSpeed = 4f;

    float targetY;
    float defaultSize;
    float yVelocity;
    float mirror = 1f;   // 1 = 보통, -1 = 좌우 반전
    Camera cam;

    void Awake()
    {
        cam = GetComponent<Camera>();
        defaultSize = cam.orthographicSize;
    }

    Vector2 Focus => player != null ? player.CameraFocus : (Vector2)target.position;

    void LateUpdate()
    {
        if (target == null && player == null) return;

        Vector3 p = transform.position;
        Vector2 focus = Focus;
        if (focus.y > targetY + upperMargin) targetY = focus.y - upperMargin;
        else if (focus.y < targetY - lowerMargin) targetY = focus.y + lowerMargin;
        targetY = Mathf.Max(minY, targetY);
        // 비행 모드 경계가 있으면 경계 가운데에 고정
        var sim = player != null ? player.Sim : null;
        if (sim != null && sim.HasBorder) targetY = (sim.BorderBottom + sim.BorderTop) / 2f;
        // 경계 전체와 바깥 여백이 보이도록 필요하면 화면을 넓힘
        float wantSize = sim != null && sim.HasBorder
            ? Mathf.Max(defaultSize, (sim.BorderTop - sim.BorderBottom) / 2f + borderMargin)
            : defaultSize;
        if (!Mathf.Approximately(cam.orthographicSize, wantSize))
        {
            cam.orthographicSize = Mathf.MoveTowards(cam.orthographicSize, wantSize, zoomSpeed * Time.deltaTime);
            if (!Mathf.Approximately(mirror, 1f)) ApplyMirror();
        }

        p.x = focus.x + xOffset;
        p.y = Mathf.SmoothDamp(p.y, targetY, ref yVelocity, ySmoothTime);
        transform.position = p;

        float want = player != null && player.Mirrored ? -1f : 1f;
        if (!Mathf.Approximately(mirror, want))
        {
            mirror = Mathf.MoveTowards(mirror, want, 2f / Mathf.Max(0.01f, mirrorTime) * Time.deltaTime);
            ApplyMirror();
        }
    }

    /// <summary>리셋 시 즉시 제자리로</summary>
    public void Snap()
    {
        if (target == null && player == null) return;
        Vector2 focus = Focus;
        targetY = Mathf.Max(minY, focus.y);
        yVelocity = 0f;
        if (cam == null) cam = GetComponent<Camera>();
        cam.orthographicSize = defaultSize;
        transform.position = new Vector3(focus.x + xOffset, targetY, transform.position.z);
        mirror = 1f;
        ApplyMirror();
    }

    void ApplyMirror()
    {
        if (cam == null) cam = GetComponent<Camera>();
        cam.ResetProjectionMatrix();
        if (Mathf.Approximately(mirror, 1f)) return;
        // 전환 중간의 0 배율은 행렬이 깨지므로 아주 작은 값으로 둡니다.
        float sx = Mathf.Abs(mirror) < 0.02f ? 0.02f * Mathf.Sign(mirror == 0f ? 1f : mirror) : mirror;
        cam.projectionMatrix = cam.projectionMatrix * Matrix4x4.Scale(new Vector3(sx, 1f, 1f));
    }
}

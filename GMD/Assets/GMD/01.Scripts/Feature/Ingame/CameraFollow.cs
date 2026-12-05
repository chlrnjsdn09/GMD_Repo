using UnityEngine;

/// <summary>
/// 플레이어 x는 고정 오프셋으로 바로 따라가고, y는 화면 위/아래 여유를 벗어날 때만 부드럽게 따라갑니다.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    [Tooltip("플레이어보다 얼마나 앞(오른쪽)을 비출지")]
    public float xOffset = 5f;
    [Tooltip("카메라가 내려갈 수 있는 최저 y (바닥이 화면 아래쪽에 보이도록)")]
    public float minY = 2.5f;
    [Tooltip("플레이어가 카메라 중심보다 이만큼 위로 가면 따라 올라감")]
    public float upperMargin = 2f;
    [Tooltip("플레이어가 카메라 중심보다 이만큼 아래로 가면 따라 내려감")]
    public float lowerMargin = 2.5f;
    public float ySmoothTime = 0.15f;

    float targetY;
    float yVelocity;

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 p = transform.position;
        float ty = target.position.y;
        if (ty > targetY + upperMargin) targetY = ty - upperMargin;
        else if (ty < targetY - lowerMargin) targetY = ty + lowerMargin;
        targetY = Mathf.Max(minY, targetY);

        p.x = target.position.x + xOffset;
        p.y = Mathf.SmoothDamp(p.y, targetY, ref yVelocity, ySmoothTime);
        transform.position = p;
    }

    /// <summary>리셋 시 즉시 제자리로</summary>
    public void Snap()
    {
        if (target == null) return;
        targetY = Mathf.Max(minY, target.position.y);
        yVelocity = 0f;
        transform.position = new Vector3(target.position.x + xOffset, targetY, transform.position.z);
    }
}

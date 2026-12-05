using UnityEngine;

/// <summary>
/// 레벨 프리팹 끝에 두는 골인 지점. 플레이어 x가 이 위치를 넘으면 GameManager가 클리어 처리합니다.
/// 진행률 계산의 끝 지점으로도 쓰입니다.
/// </summary>
public class FinishLine : MonoBehaviour
{
    public float X => transform.position.x;

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
        Vector3 p = transform.position;
        Gizmos.DrawLine(p + Vector3.down * 20f, p + Vector3.up * 20f);
    }
}

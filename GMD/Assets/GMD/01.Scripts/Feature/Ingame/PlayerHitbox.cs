using System;
using UnityEngine;

/// <summary>
/// GD식 이중 히트박스.
/// - SpikeHitbox(큰 판정)가 Hazard에 겹치면 사망
/// - BlockHitbox(작은 안쪽 판정)가 Solid에 겹치면 사망
/// - 블록 옆면/천장 충돌(PlayerMovement.Crashed), 낙사도 사망
/// 트리거 콜백 대신 매 물리 프레임 OverlapBox로 직접 검사합니다.
/// </summary>
public class PlayerHitbox : MonoBehaviour
{
    public PlayerMovement player;
    public BoxCollider2D spikeHitbox;
    public BoxCollider2D blockHitbox;
    public LayerMask hazardMask;
    public LayerMask solidMask;
    [Tooltip("이 높이 아래로 떨어지면 사망")]
    public float killY = -15f;

    /// <summary>true일 때만 판정합니다. 사망/클리어 시 꺼집니다.</summary>
    public bool Armed { get; set; }

    public event Action Died;

    void FixedUpdate()
    {
        if (!Armed || player == null) return;

        bool dead =
            Overlaps(spikeHitbox, hazardMask) ||
            Overlaps(blockHitbox, solidMask) ||
            player.Crashed ||
            player.transform.position.y < killY;

        if (dead)
        {
            Armed = false;
            Died?.Invoke();
        }
    }

    static bool Overlaps(BoxCollider2D box, LayerMask mask)
    {
        if (box == null) return false;
        Vector2 center = box.transform.TransformPoint(box.offset);
        Vector2 size = Vector2.Scale(box.size, box.transform.lossyScale);
        return Physics2D.OverlapBox(center, size, 0f, mask) != null;
    }
}

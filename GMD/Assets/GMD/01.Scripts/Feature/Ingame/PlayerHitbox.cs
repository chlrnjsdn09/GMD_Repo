using UnityEngine;

/// <summary>
/// 플레이어 판정의 화면 표시용 콜라이더. 실제 판정은 PlayerSim이 같은 크기로 계산합니다.
/// - SpikeHitbox: 가시 판정 (몸 크기 × hazardHitboxScale, 웨이브는 waveHitboxScale)
/// - BlockHitbox: 블록에 끼면 사망하는 안쪽 판정 (몸 크기 × innerHitboxScale)
/// 미니 크기는 플레이어 전체 크기(transform scale)로 반영됩니다.
/// </summary>
public class PlayerHitbox : MonoBehaviour
{
    public BoxCollider2D spikeHitbox;
    public BoxCollider2D blockHitbox;

    public void Apply(PlayerSim sim)
    {
        float scale = sim.Table.normalSize;
        SetSize(spikeHitbox, scale * sim.HazardScale);
        SetSize(blockHitbox, scale * sim.Table.innerHitboxScale);
    }

    static void SetSize(BoxCollider2D box, float size)
    {
        if (box == null) return;
        var v = new Vector2(size, size);
        if (box.size != v) box.size = v;
    }
}

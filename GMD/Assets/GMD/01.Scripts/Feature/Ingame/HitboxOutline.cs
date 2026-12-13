using UnityEngine;

public enum HitboxKind { Block, Spike }

/// <summary>
/// 판정 콜라이더의 테두리를 그립니다. Block = 파랑, Spike = 빨강.
/// 프리팹과 플레이어 히트박스에 붙여 두면 HitboxDisplay 상태에 따라 켜지고 꺼집니다.
/// 선은 콜라이더 기준 로컬 좌표라 회전한 오브젝트도 그대로 따라갑니다.
/// </summary>
public class HitboxOutline : MonoBehaviour
{
    static readonly Color BlockColor = new Color(0.2f, 0.55f, 1f);
    static readonly Color SpikeColor = new Color(1f, 0.2f, 0.2f);

    public BoxCollider2D target;
    public HitboxKind kind;
    public Material lineMaterial;
    [Tooltip("선 굵기 (칸)")]
    public float lineWidth = 0.05f;
    public int sortingOrder = 100;

    LineRenderer line;

    void Reset()
    {
        target = GetComponent<BoxCollider2D>();
    }

    void OnEnable()
    {
        HitboxDisplay.Changed += Apply;
        Apply(HitboxDisplay.ShouldDraw);
    }

    void OnDisable()
    {
        HitboxDisplay.Changed -= Apply;
    }

    void Apply(bool show)
    {
        if (show && line == null) line = CreateLine();
        if (line != null) line.enabled = show;
    }

    LineRenderer CreateLine()
    {
        if (target == null) target = GetComponent<BoxCollider2D>();
        if (target == null) return null;

        var go = new GameObject("HitboxOutline");
        go.layer = target.gameObject.layer;
        go.transform.SetParent(target.transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.sharedMaterial = lineMaterial;
        lr.widthMultiplier = lineWidth;
        lr.numCornerVertices = 0;
        lr.sortingOrder = sortingOrder;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.startColor = lr.endColor = kind == HitboxKind.Spike ? SpikeColor : BlockColor;

        // 선 중심이 콜라이더 경계에 오도록 그립니다.
        Vector2 half = target.size * 0.5f;
        Vector2 o = target.offset;
        lr.positionCount = 4;
        lr.SetPositions(new[]
        {
            new Vector3(o.x - half.x, o.y - half.y, 0f),
            new Vector3(o.x - half.x, o.y + half.y, 0f),
            new Vector3(o.x + half.x, o.y + half.y, 0f),
            new Vector3(o.x + half.x, o.y - half.y, 0f),
        });
        return lr;
    }
}

using UnityEngine;

/// <summary>
/// 비행 모드 경계(PlayerSim.HasBorder)를 화면에 그립니다: 바닥 아래와 천장 위를 어둡게 덮고 경계선을 긋습니다.
/// 판정은 PlayerSim이 하며, 이 그림은 플레이어 x를 따라다니는 띠일 뿐입니다. PlayerMovement가 실행 중에 만듭니다.
/// </summary>
public class FlyBorderView : MonoBehaviour
{
    public PlayerMovement player;
    [Tooltip("띠 가로 길이 (블록). 화면보다 넓으면 됩니다")]
    public float width = 80f;
    [Tooltip("경계 바깥을 덮는 두께 (블록)")]
    public float slabDepth = 12f;
    public float lineThickness = 0.08f;
    public Color slabColor = new Color(0.03f, 0.06f, 0.25f, 0.85f);
    public Color lineColor = new Color(0.85f, 0.92f, 1f);

    Transform floorSlab, floorLine, ceilSlab, ceilLine;

    public static FlyBorderView Create(PlayerMovement player)
    {
        var go = new GameObject("FlyBorder");
        var view = go.AddComponent<FlyBorderView>();
        view.player = player;
        return view;
    }

    void Awake()
    {
        var tex = Texture2D.whiteTexture;
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        floorSlab = Part("FloorSlab", sprite, slabColor, 3);
        ceilSlab = Part("CeilingSlab", sprite, slabColor, 3);
        floorLine = Part("FloorLine", sprite, lineColor, 4);
        ceilLine = Part("CeilingLine", sprite, lineColor, 4);
        SetVisible(false);
    }

    Transform Part(string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return go.transform;
    }

    void LateUpdate()
    {
        var sim = player != null ? player.Sim : null;
        bool show = sim != null && sim.HasBorder && player.ControlEnabled;
        SetVisible(show);
        if (!show) return;

        float x = player.transform.position.x;
        Place(floorSlab, x, sim.BorderBottom - slabDepth / 2f, slabDepth);
        Place(ceilSlab, x, sim.BorderTop + slabDepth / 2f, slabDepth);
        Place(floorLine, x, sim.BorderBottom - lineThickness / 2f, lineThickness);
        Place(ceilLine, x, sim.BorderTop + lineThickness / 2f, lineThickness);
    }

    void Place(Transform t, float x, float y, float height)
    {
        t.position = new Vector3(x, y, 0f);
        t.localScale = new Vector3(width, height, 1f);
    }

    void SetVisible(bool on)
    {
        foreach (Transform t in transform)
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
    }
}

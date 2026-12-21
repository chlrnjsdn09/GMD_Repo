using UnityEngine;

/// <summary>
/// 생성된 레벨 오브젝트(root 아래)를 읽어 SimWorld를 만듭니다.
/// - Solid 레이어 BoxCollider2D → 블록 (위아래, 옆 모두 판정)
/// - Hazard 레이어 BoxCollider2D → 가시 (회전 포함)
/// - LevelObject.type이 있는 오브젝트 → 포탈, 오브, 패드 (LevelObject.hitbox)
/// 콜라이더는 크기 정보로만 쓰고 Unity 물리는 쓰지 않습니다.
/// </summary>
public static class SimWorldBuilder
{
    public static SimWorld Build(Transform root)
    {
        var world = new SimWorld();
        if (root == null) return world;

        int solidLayer = LayerMask.NameToLayer("Solid");
        int hazardLayer = LayerMask.NameToLayer("Hazard");

        foreach (var col in root.GetComponentsInChildren<BoxCollider2D>(false))
        {
            if (!col.enabled) continue;
            var lo = col.GetComponentInParent<LevelObject>();
            var view = lo != null ? lo.gameObject : col.gameObject;
            var shape = ShapeOf(col);

            if (lo != null && lo.type != InteractableType.None)
            {
                if (col != lo.hitbox) continue;
                // 토글 오브와 텔레포트의 그룹 번호는 대상/연결 번호라 자신은 그룹에 넣지 않습니다.
                bool controller = lo.type == InteractableType.OrbToggle
                                  || lo.type == InteractableType.OrbTeleport
                                  || lo.type == InteractableType.PortalTeleportIn
                                  || lo.type == InteractableType.PortalTeleportOut;
                var added = world.AddInteractable(lo.type, shape, AngleOf(lo.transform),
                    controller ? 0 : lo.group, controller ? lo.group : 0, view);
                added.freeFly = lo.freeFly;
                continue;
            }

            int group = lo != null ? lo.group : 0;
            if (col.gameObject.layer == solidLayer) world.AddSolid(shape.Bounds, group, view);
            else if (col.gameObject.layer == hazardLayer) world.AddHazard(shape, group, view);
        }

        world.GroupChanged += (group, on) =>
        {
            foreach (var o in world.Objects)
                if (o.group == group && o.view != null) o.view.SetActive(on);
        };
        return world;
    }

    static Obb ShapeOf(BoxCollider2D col)
    {
        var t = col.transform;
        Vector2 center = t.TransformPoint(col.offset);
        Vector3 s = t.lossyScale;
        Vector2 size = new Vector2(Mathf.Abs(col.size.x * s.x), Mathf.Abs(col.size.y * s.y));
        return new Obb(center, size, AngleOf(t));
    }

    static float AngleOf(Transform t) => t.eulerAngles.z;
}

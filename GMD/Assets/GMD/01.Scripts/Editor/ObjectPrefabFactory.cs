using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 패드, 오브, 포탈 프리팹을 만들고 ObjectCatalog에 등록합니다 (LevelEditorSetup이 호출).
/// - 프리팹 루트에 LevelObject(종류, 판정)를 붙이고, 판정은 자식 "Hitbox"의 BoxCollider2D(초록 히트박스 표시)입니다.
/// - 오브젝트 ID는 한 번 정하면 바꾸지 않습니다 (저장 파일이 ID로 오브젝트를 찾음).
/// - 판정 크기는 문서에 없어 임시값입니다. 프리팹의 Hitbox 크기를 바꾸면 그대로 반영됩니다.
/// </summary>
public static class ObjectPrefabFactory
{
    const string PrefabDir = "Assets/GMD/02.Prefab/Objects/Interactive";

    public const int CategoryModes = 3, CategorySpeed = 4, CategoryPortals = 5, CategoryOrbs = 6, CategoryPads = 7;

    static readonly (int id, string name)[] Categories =
    {
        (CategoryModes, "Modes"), (CategorySpeed, "Speed"), (CategoryPortals, "Portals"), (CategoryOrbs, "Orbs"), (CategoryPads, "Pads"),
    };

    // 색
    static readonly Color Yellow = new Color(1f, 0.85f, 0.1f);
    static readonly Color Pink = new Color(1f, 0.4f, 0.8f);
    static readonly Color Blue = new Color(0.25f, 0.75f, 1f);
    static readonly Color Red = new Color(1f, 0.25f, 0.25f);
    static readonly Color Green = new Color(0.3f, 1f, 0.35f);
    static readonly Color Black = new Color(0.22f, 0.22f, 0.27f);
    static readonly Color Purple = new Color(0.65f, 0.35f, 1f);
    static readonly Color Orange = new Color(1f, 0.6f, 0.1f);
    static readonly Color White = new Color(0.95f, 0.95f, 0.95f);
    static readonly Color Cyan = new Color(0.3f, 1f, 0.95f);
    static readonly Color Dark = new Color(0.05f, 0.05f, 0.12f, 0.85f);

    // 판정 크기 (칸, 임시값)
    static readonly Vector2 PadHitbox = new Vector2(0.8f, 0.2f);      // 칸 바닥에서 0.2칸 높이
    static readonly Vector2 OrbHitbox = new Vector2(1.2f, 1.2f);
    static readonly Vector2 PortalHitbox = new Vector2(0.8f, 2.6f);   // 그림은 3칸 높이
    static readonly Vector2 SpeedHitbox = new Vector2(1f, 1.6f);      // 그림은 2칸 높이

    enum Shape { Pad, Orb, DashOrb, Portal, SpeedPortal }

    class Def
    {
        public int id;
        public string name;
        public int category;
        public InteractableType type;
        public Shape shape;
        public Color color;
        public string label;
        public bool canRotate;
    }

    /// <summary>
    /// 팔레트에 보이는 순서. 탭 순서는 카테고리가 처음 나오는 순서라 Modes, Speed, Portals, Orbs, Pads가 됩니다.
    /// ID는 구현 계획대로 3번부터 단계 순서로 매겼습니다.
    /// </summary>
    static readonly Def[] Defs =
    {
        // 게임 모드 포탈
        D(16, "Cube", CategoryModes, InteractableType.PortalCube, Shape.Portal, Green, "CUBE"),
        D(17, "Ship", CategoryModes, InteractableType.PortalShip, Shape.Portal, Pink, "SHIP"),
        D(18, "Ball", CategoryModes, InteractableType.PortalBall, Shape.Portal, Red, "BALL"),
        D(20, "UFO", CategoryModes, InteractableType.PortalUfo, Shape.Portal, Orange, "UFO"),
        D(19, "Wave", CategoryModes, InteractableType.PortalWave, Shape.Portal, Blue, "WAVE"),
        D(21, "Robot", CategoryModes, InteractableType.PortalRobot, Shape.Portal, White, "ROBOT"),
        D(29, "Spider", CategoryModes, InteractableType.PortalSpider, Shape.Portal, Purple, "SPIDER"),
        D(30, "Swing", CategoryModes, InteractableType.PortalSwing, Shape.Portal, Yellow, "SWING"),

        // 속도 포탈
        D(11, "0.5x", CategorySpeed, InteractableType.PortalSpeedHalf, Shape.SpeedPortal, Orange, "0.5x"),
        D(12, "1x", CategorySpeed, InteractableType.PortalSpeedNormal, Shape.SpeedPortal, Blue, "1x"),
        D(13, "2x", CategorySpeed, InteractableType.PortalSpeedDouble, Shape.SpeedPortal, Green, "2x"),
        D(14, "3x", CategorySpeed, InteractableType.PortalSpeedTriple, Shape.SpeedPortal, Pink, "3x"),
        D(15, "4x", CategorySpeed, InteractableType.PortalSpeedQuadruple, Shape.SpeedPortal, Red, "4x"),

        // 중력, 크기, 미러, 듀얼, 텔레포트 포탈
        D(9, "Grav Down", CategoryPortals, InteractableType.PortalGravityNormal, Shape.Portal, Blue, "GRAV DOWN"),
        D(10, "Grav Up", CategoryPortals, InteractableType.PortalGravityFlip, Shape.Portal, Yellow, "GRAV UP"),
        D(24, "Grav Flip", CategoryPortals, InteractableType.PortalGravityToggle, Shape.Portal, Green, "GRAV FLIP"),
        D(22, "Mini", CategoryPortals, InteractableType.PortalSizeMini, Shape.Portal, Green, "MINI"),
        D(23, "Big", CategoryPortals, InteractableType.PortalSizeNormal, Shape.Portal, Pink, "NORMAL"),
        D(35, "Mirror On", CategoryPortals, InteractableType.PortalMirrorOn, Shape.Portal, Orange, "MIRROR"),
        D(36, "Mirror Off", CategoryPortals, InteractableType.PortalMirrorOff, Shape.Portal, Blue, "MIRROR OFF"),
        D(37, "Dual On", CategoryPortals, InteractableType.PortalDualOn, Shape.Portal, Orange, "DUAL"),
        D(38, "Dual Off", CategoryPortals, InteractableType.PortalDualOff, Shape.Portal, Blue, "DUAL OFF"),
        D(39, "Tele In", CategoryPortals, InteractableType.PortalTeleportIn, Shape.Portal, Blue, "TP IN"),
        D(40, "Tele Out", CategoryPortals, InteractableType.PortalTeleportOut, Shape.Portal, Orange, "TP OUT"),

        // 오브
        D(6, "Yellow", CategoryOrbs, InteractableType.OrbYellow, Shape.Orb, Yellow),
        D(7, "Pink", CategoryOrbs, InteractableType.OrbPink, Shape.Orb, Pink),
        D(26, "Red", CategoryOrbs, InteractableType.OrbRed, Shape.Orb, Red),
        D(8, "Blue", CategoryOrbs, InteractableType.OrbBlue, Shape.Orb, Blue),
        D(27, "Green", CategoryOrbs, InteractableType.OrbGreen, Shape.Orb, Green),
        D(28, "Black", CategoryOrbs, InteractableType.OrbBlack, Shape.Orb, Black),
        D(31, "Dash", CategoryOrbs, InteractableType.OrbDashGreen, Shape.DashOrb, Green),
        D(32, "Dash Pink", CategoryOrbs, InteractableType.OrbDashPink, Shape.DashOrb, Pink),
        D(33, "Spider", CategoryOrbs, InteractableType.OrbSpider, Shape.Orb, Purple, "S"),
        D(41, "Toggle", CategoryOrbs, InteractableType.OrbToggle, Shape.Orb, White, "T"),
        D(42, "Teleport", CategoryOrbs, InteractableType.OrbTeleport, Shape.Orb, Cyan, "TP"),

        // 패드 (회전 가능: 천장에 거꾸로 붙이기)
        D(3, "Yellow", CategoryPads, InteractableType.PadYellow, Shape.Pad, Yellow),
        D(4, "Pink", CategoryPads, InteractableType.PadPink, Shape.Pad, Pink),
        D(25, "Red", CategoryPads, InteractableType.PadRed, Shape.Pad, Red),
        D(5, "Blue", CategoryPads, InteractableType.PadBlue, Shape.Pad, Blue),
        D(34, "Spider", CategoryPads, InteractableType.PadSpider, Shape.Pad, Purple),
    };

    static Def D(int id, string name, int category, InteractableType type, Shape shape, Color color, string label = null)
    {
        return new Def
        {
            id = id, name = name, category = category, type = type, shape = shape, color = color, label = label,
            // 패드, 대시 오브, 포탈은 방향이 의미가 있음 (패드: 천장, 대시: 돌진 각도, 포탈: 세워 두기/눕히기)
            canRotate = shape != Shape.Orb && shape != Shape.SpeedPortal,
        };
    }

    static Sprite square, triangle, circle;

    /// <summary>모든 프리팹을 새로 만들고 카탈로그 항목을 맞춥니다 (기존 ID와 다른 오브젝트는 유지).</summary>
    public static void EnsureAll(ObjectCatalog catalog)
    {
        square = CoreLoopSetup.ImportSprite("Square.png");
        triangle = CoreLoopSetup.ImportSprite("Triangle.png");
        circle = CoreLoopSetup.ImportSprite("Circle.png");
        CoreLoopSetup.SetupHitboxMaterial();
        EnsureFolder(PrefabDir);

        foreach (var (id, name) in Categories)
        {
            var category = catalog.GetCategory(id);
            if (category == null) catalog.categories.Add(new ObjectCatalog.Category { id = id, name = name });
            else category.name = name;
        }

        var ours = new List<ObjectCatalog.Entry>();
        foreach (var def in Defs)
        {
            var prefab = BuildPrefab(def);
            var entry = catalog.objects.Find(e => e.id == def.id) ?? new ObjectCatalog.Entry { id = def.id };
            entry.name = def.name;
            entry.categoryId = def.category;
            entry.prefab = prefab;
            entry.canRotate = def.canRotate;
            entry.selectSize = def.shape == Shape.Portal ? new Vector2(1f, 3f)
                             : def.shape == Shape.SpeedPortal ? new Vector2(1f, 2f)
                             : Vector2.one;
            ours.Add(entry);
        }

        // 순서: 기존 블록/가시 → 이 목록 → 그 밖에 추가된 항목
        var ids = new HashSet<int>();
        foreach (var def in Defs) ids.Add(def.id);
        var before = catalog.objects.FindAll(e => !ids.Contains(e.id) && e.id < 3);
        var after = catalog.objects.FindAll(e => !ids.Contains(e.id) && e.id >= 3);
        catalog.objects.Clear();
        catalog.objects.AddRange(before);
        catalog.objects.AddRange(ours);
        catalog.objects.AddRange(after);
        EditorUtility.SetDirty(catalog);
    }

    // ───────────────────────── 프리팹 ─────────────────────────

    static GameObject BuildPrefab(Def def)
    {
        var root = new GameObject(PrefabName(def));
        var lo = root.AddComponent<LevelObject>();
        lo.type = def.type;

        switch (def.shape)
        {
            case Shape.Pad: BuildPad(root, def, lo); break;
            case Shape.Orb: BuildOrb(root, def, lo, false); break;
            case Shape.DashOrb: BuildOrb(root, def, lo, true); break;
            case Shape.Portal: BuildPortal(root, def, lo); break;
            case Shape.SpeedPortal: BuildSpeedPortal(root, def, lo); break;
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{root.name}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static string PrefabName(Def def)
    {
        string kind = def.shape == Shape.Pad ? "Pad" : def.shape == Shape.Orb || def.shape == Shape.DashOrb ? "Orb" : "Portal";
        return $"{kind}_{def.type}";
    }

    /// <summary>칸 바닥에 붙은 납작한 발판. 위로 쏘아 올립니다 (180° 회전하면 천장용).</summary>
    static void BuildPad(GameObject root, Def def, LevelObject lo)
    {
        Sprite(root, "Base", square, def.color, 5, new Vector2(0f, -0.42f), new Vector2(0.9f, 0.16f));
        Sprite(root, "Glow", square, Fade(def.color, 0.35f), 4, new Vector2(0f, -0.28f), new Vector2(0.7f, 0.14f));
        lo.hitbox = Hitbox(root, new Vector2(0f, -0.5f + PadHitbox.y / 2f), PadHitbox);
    }

    /// <summary>공중 고리. 대시 오브는 돌진 방향(오른쪽 = 0°)을 화살표로 보여 줍니다.</summary>
    static void BuildOrb(GameObject root, Def def, LevelObject lo, bool dash)
    {
        Sprite(root, "Ring", circle, def.color, 5, Vector2.zero, Vector2.one * 0.8f);
        Sprite(root, "Inner", circle, Dark, 6, Vector2.zero, Vector2.one * 0.58f);
        if (dash)
            Sprite(root, "Arrow", triangle, def.color, 7, new Vector2(0.06f, 0f), new Vector2(0.4f, 0.34f), -90f);
        else
            Sprite(root, "Core", circle, def.color, 7, Vector2.zero, Vector2.one * 0.3f);
        if (!string.IsNullOrEmpty(def.label)) Label(root, def.label, Vector2.zero, 2.6f, 0f, new Vector2(0.6f, 0.4f), Color.black);
        lo.hitbox = Hitbox(root, Vector2.zero, OrbHitbox);
    }

    /// <summary>세로로 긴 타원 포탈 (3칸). 이름을 세로 글씨로 붙입니다.</summary>
    static void BuildPortal(GameObject root, Def def, LevelObject lo)
    {
        Sprite(root, "Frame", circle, def.color, 5, Vector2.zero, new Vector2(0.75f, 3f));
        Sprite(root, "Inner", circle, Dark, 6, Vector2.zero, new Vector2(0.5f, 2.6f));
        Label(root, def.label, Vector2.zero, 2.4f, 90f, new Vector2(2.4f, 0.5f), def.color);
        lo.hitbox = Hitbox(root, Vector2.zero, PortalHitbox);
    }

    /// <summary>2칸 높이 속도 포탈. 오른쪽을 가리키는 화살표와 배속 글씨.</summary>
    static void BuildSpeedPortal(GameObject root, Def def, LevelObject lo)
    {
        Sprite(root, "Frame", circle, def.color, 5, Vector2.zero, new Vector2(1f, 2f));
        Sprite(root, "Inner", circle, Dark, 6, Vector2.zero, new Vector2(0.72f, 1.7f));
        Sprite(root, "Arrow", triangle, def.color, 7, new Vector2(0.05f, 0.35f), new Vector2(0.4f, 0.3f), -90f);
        Label(root, def.label, new Vector2(0f, -0.25f), 3f, 0f, new Vector2(0.9f, 0.5f), def.color);
        lo.hitbox = Hitbox(root, Vector2.zero, SpeedHitbox);
    }

    // ───────────────────────── 도우미 ─────────────────────────

    static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

    static SpriteRenderer Sprite(GameObject parent, string name, Sprite sprite, Color color, int order, Vector2 pos, Vector2 scale, float rot = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    static void Label(GameObject parent, string text, Vector2 pos, float fontSize, float rot, Vector2 size, Color color)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = (RectTransform)go.transform;
        rt.localPosition = pos;
        rt.localRotation = Quaternion.Euler(0f, 0f, rot);
        rt.sizeDelta = size;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = color;
        tmp.sortingOrder = 8;
    }

    /// <summary>발동 판정. 화면 표시용 초록 테두리(HitboxOutline)를 함께 붙입니다.</summary>
    static BoxCollider2D Hitbox(GameObject root, Vector2 offset, Vector2 size)
    {
        var go = new GameObject("Hitbox");
        go.transform.SetParent(root.transform, false);
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.offset = offset;
        col.size = size;
        CoreLoopSetup.AddHitboxOutline(go, HitboxKind.Interact);
        return col;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}

using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 코어루프에 필요한 레이어, 스프라이트, 프리팹, 레벨 데이터, 씬 구성을 한 번에 만듭니다.
/// 메뉴: GMD > Setup Core Loop
/// 다시 실행하면 InGame 씬의 생성 오브젝트와 레벨 프리팹을 새로 만듭니다 (LevelData의 BGM 등 설정은 유지).
/// </summary>
public static class CoreLoopSetup
{
    const string Root = "Assets/GMD";
    const string ScenesDir = Root + "/00.Scenes";
    const string ObjectPrefabDir = Root + "/02.Prefab/Objects";
    const string LevelPrefabDir = Root + "/02.Prefab/Levels";
    const string SpriteDir = Root + "/03.Sprites";
    const string DataDir = Root + "/04.Data";
    const string MaterialDir = Root + "/05.Materials";
    const string HitboxMaterialPath = MaterialDir + "/HitboxLine.mat";
    const string PackageSpriteDir = "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2";

    static readonly Color BgColor = new Color(0.16f, 0.30f, 0.85f);
    static readonly Color GroundColor = new Color(0.07f, 0.17f, 0.55f);
    static readonly Color OutlineColor = new Color(0.85f, 0.92f, 1f);
    static readonly Color ObstacleColor = new Color(0.05f, 0.05f, 0.12f);
    static readonly Color PlayerColor = new Color(1f, 0.85f, 0.1f);
    static readonly Color FinishColor = new Color(0.4f, 1f, 0.55f, 0.55f);

    static int playerLayer, solidLayer, hazardLayer;
    static Sprite squareSprite, triangleSprite, circleSprite;
    static GameObject blockPrefab, spikePrefab, finishPrefab;
    static Material hitboxMaterial;

    [MenuItem("GMD/Setup Core Loop")]
    public static void SetupAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[CoreLoopSetup] 플레이 모드에서는 실행할 수 없습니다.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        SetupLayersAndPhysics();
        SetupSprites();
        SetupHitboxMaterial();
        SetupObjectPrefabs();
        var database = SetupLevels();
        SetupLobbyScene();
        SetupLevelSelectScene(database);
        SetupInGameScene(database);
        AssetDatabase.SaveAssets();
        Debug.Log("[CoreLoopSetup] 완료. 01.Lobby 씬부터 플레이하거나 03.InGame을 바로 실행하세요.");
    }

    // ───────────────────────── Layers / Physics ─────────────────────────

    static void SetupLayersAndPhysics()
    {
        playerLayer = EnsureLayer("Player", 6);
        solidLayer = EnsureLayer("Solid", 7);
        hazardLayer = EnsureLayer("Hazard", 8);

        // 필요한 조합만: Player-Solid, Player-Hazard
        int[] custom = { playerLayer, solidLayer, hazardLayer };
        foreach (int a in custom)
            foreach (int b in custom)
                Physics2D.IgnoreLayerCollision(a, b, true);
        Physics2D.IgnoreLayerCollision(playerLayer, solidLayer, false);
        Physics2D.IgnoreLayerCollision(playerLayer, hazardLayer, false);
        for (int i = 0; i < 32; i++)
            if (i != solidLayer && i != hazardLayer) Physics2D.IgnoreLayerCollision(playerLayer, i, true);

        var physicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset");
        if (physicsSettings.Length > 0) EditorUtility.SetDirty(physicsSettings[0]);

        SetupFixedTimestep();
    }

    /// <summary>플레이어 시뮬레이션은 1틱 = 1/240초로 고정입니다 (Project Settings > Time > Fixed Timestep).</summary>
    public static void SetupFixedTimestep()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
        if (assets.Length == 0) return;
        var time = new SerializedObject(assets[0]);
        var step = time.FindProperty("Fixed Timestep");
        if (step == null) return;
        // Unity 6은 유리수(분자/분모)로 저장합니다. 예전 형식(float)도 함께 처리합니다.
        if (step.propertyType == SerializedPropertyType.Float) step.floatValue = PlayerSim.TickDt;
        else
        {
            var count = step.FindPropertyRelative("m_Count");
            var rate = step.FindPropertyRelative("m_Rate");
            if (count != null && rate != null)
            {
                count.longValue = 1;
                rate.FindPropertyRelative("m_Numerator").uintValue = (uint)PlayerSim.TicksPerSecond;
                rate.FindPropertyRelative("m_Denominator").uintValue = 1;
            }
        }
        time.ApplyModifiedPropertiesWithoutUndo();
        Time.fixedDeltaTime = PlayerSim.TickDt;
    }

    /// <summary>물리 수치 에셋 (없으면 기본값으로 만듭니다)</summary>
    public static PhysicsTable EnsurePhysicsTable()
    {
        string path = $"{DataDir}/PhysicsTable.asset";
        var table = AssetDatabase.LoadAssetAtPath<PhysicsTable>(path);
        if (table != null) return table;
        EnsureFolder(DataDir);
        table = ScriptableObject.CreateInstance<PhysicsTable>();
        AssetDatabase.CreateAsset(table, path);
        return table;
    }

    static int EnsureLayer(string name, int preferredSlot)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (int i = 0; i < layers.arraySize; i++)
            if (layers.GetArrayElementAtIndex(i).stringValue == name) return i;

        int slot = -1;
        if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(preferredSlot).stringValue)) slot = preferredSlot;
        else
            for (int i = 8; i < layers.arraySize && slot < 0; i++)
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) slot = i;

        if (slot < 0) throw new System.Exception($"빈 레이어 슬롯이 없어 '{name}' 레이어를 만들 수 없습니다.");
        layers.GetArrayElementAtIndex(slot).stringValue = name;
        tagManager.ApplyModifiedPropertiesWithoutUndo();
        return slot;
    }

    // ───────────────────────── Sprites ─────────────────────────

    static void SetupSprites()
    {
        EnsureFolder(SpriteDir);
        squareSprite = ImportSprite("Square.png");
        triangleSprite = ImportSprite("Triangle.png");
        circleSprite = ImportSprite("Circle.png");
    }

    public static Sprite ImportSprite(string fileName)
    {
        EnsureFolder(SpriteDir);
        string dst = $"{SpriteDir}/{fileName}";
        if (!File.Exists(dst))
        {
            File.Copy(Path.GetFullPath($"{PackageSpriteDir}/{fileName}"), dst);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(dst);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        float ppu = texture != null ? texture.width : 256f; // 이미지 한 장 = 1칸
        if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(dst);
    }

    // ───────────────────────── Hitbox Display ─────────────────────────

    public static Material SetupHitboxMaterial()
    {
        hitboxMaterial = AssetDatabase.LoadAssetAtPath<Material>(HitboxMaterialPath);
        if (hitboxMaterial != null) return hitboxMaterial;
        EnsureFolder(MaterialDir);
        hitboxMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        AssetDatabase.CreateAsset(hitboxMaterial, HitboxMaterialPath);
        return hitboxMaterial;
    }

    public static void AddHitboxOutline(GameObject go, HitboxKind kind)
    {
        var outline = go.AddComponent<HitboxOutline>();
        outline.target = go.GetComponent<BoxCollider2D>();
        outline.kind = kind;
        outline.lineMaterial = hitboxMaterial != null ? hitboxMaterial : SetupHitboxMaterial();
    }

    // ───────────────────────── Object Prefabs ─────────────────────────

    static void SetupObjectPrefabs()
    {
        EnsureFolder(ObjectPrefabDir);

        // Block: 밝은 테두리 + 어두운 안쪽, 1x1 Solid
        // 콜라이더는 판정 모양 데이터로만 씁니다 (SimWorldBuilder가 읽어 PlayerSim이 직접 계산).
        var block = new GameObject("Block");
        block.layer = solidLayer;
        AddSprite(block, squareSprite, OutlineColor, 0);
        AddSprite(Child(block, "Fill", Vector3.zero, Vector3.one * 0.86f), squareSprite, ObstacleColor, 1);
        block.AddComponent<BoxCollider2D>().size = Vector2.one;
        AddHitboxOutline(block, HitboxKind.Block);
        blockPrefab = SavePrefab(block, $"{ObjectPrefabDir}/Block.prefab");

        // Spike: 그림보다 작은 판정 (억울한 죽음 줄이기)
        var spike = new GameObject("Spike");
        spike.layer = hazardLayer;
        AddSprite(spike, triangleSprite, OutlineColor, 0);
        AddSprite(Child(spike, "Fill", new Vector3(0f, -0.07f, 0f), Vector3.one * 0.72f), triangleSprite, ObstacleColor, 1);
        var spikeHitbox = Child(spike, "SpikeHitbox", Vector3.zero, Vector3.one);
        spikeHitbox.layer = hazardLayer;
        var spikeCol = spikeHitbox.AddComponent<BoxCollider2D>();
        spikeCol.isTrigger = true;
        spikeCol.size = new Vector2(0.2f, 0.4f);
        spikeCol.offset = new Vector2(0f, -0.1f);
        AddHitboxOutline(spikeHitbox, HitboxKind.Spike);
        spikePrefab = SavePrefab(spike, $"{ObjectPrefabDir}/Spike.prefab");

        // FinishLine: 진행률 끝 지점이자 클리어 지점
        var finish = new GameObject("FinishLine");
        finish.AddComponent<FinishLine>();
        AddSprite(Child(finish, "Visual", new Vector3(0f, 20f, 0f), new Vector3(0.25f, 40f, 1f)), squareSprite, FinishColor, 5);
        finishPrefab = SavePrefab(finish, $"{ObjectPrefabDir}/FinishLine.prefab");
    }

    // ───────────────────────── Levels ─────────────────────────

    static LevelDatabase SetupLevels()
    {
        EnsureFolder(LevelPrefabDir);
        EnsureFolder(DataDir);

        var level1Prefab = BuildLevelPrefab("Level_01", BuildLevel01);
        var level2Prefab = BuildLevelPrefab("Level_02", BuildLevel02);

        var level1 = EnsureLevelData("Level_01", "First Steps", SpeedType.Normal, level1Prefab);
        var level2 = EnsureLevelData("Level_02", "Spike Run", SpeedType.Normal, level2Prefab);

        string dbPath = $"{DataDir}/LevelDatabase.asset";
        var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(dbPath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<LevelDatabase>();
            AssetDatabase.CreateAsset(db, dbPath);
        }
        if (!db.levels.Contains(level1)) db.levels.Add(level1);
        if (!db.levels.Contains(level2)) db.levels.Add(level2);
        db.levels.RemoveAll(l => l == null);
        EditorUtility.SetDirty(db);
        return db;
    }

    static LevelData EnsureLevelData(string id, string displayName, SpeedType speed, GameObject prefab)
    {
        string path = $"{DataDir}/{id}.asset";
        var data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<LevelData>();
            data.levelName = displayName;
            data.startSpeed = speed;
            AssetDatabase.CreateAsset(data, path);
        }
        data.levelPrefab = prefab;
        EditorUtility.SetDirty(data);
        return data;
    }

    static GameObject BuildLevelPrefab(string name, System.Action<LevelBuilder> build)
    {
        var root = new GameObject(name);
        var builder = new LevelBuilder(root.transform);
        build(builder);
        builder.BuildGround();
        return SavePrefab(root, $"{LevelPrefabDir}/{name}.prefab");
    }

    // 좌표: x = 칸 번호, y = 바닥 위 몇 번째 칸 (0 = 바닥에 붙음). 플레이어는 x=0에서 출발.
    static void BuildLevel01(LevelBuilder b)
    {
        b.Spike(12);
        b.Spike(22);
        b.Spikes(32, 2);
        b.Blocks(42, 0, 3);
        b.Spike(52);
        b.Blocks(60, 0, 11);  // 계단: 1칸 → 2칸. 첫 점프 궤적이 2층 옆면에 닿지 않도록 6칸 띄움
        b.Blocks(66, 1, 5);
        b.Spikes(80, 2);
        b.Blocks(90, 0, 1);
        b.Blocks(96, 0, 1);
        b.Blocks(102, 0, 1);
        b.Spike(112);
        b.Spike(120);
        b.Spikes(128, 2);
        b.Finish(140);
    }

    static void BuildLevel02(LevelBuilder b)
    {
        b.Spikes(14, 2);
        b.Blocks(24, 0, 10);  // 블록 위에서 가시 넘기
        b.Spike(29, 1);
        b.Spikes(42, 2);
        b.Blocks(52, 0, 9);   // 계단
        b.Blocks(57, 1, 4);
        b.Spike(66);
        b.Spike(72);
        b.Blocks(78, 0, 6);   // 발판 → 공중 플랫폼, 아래는 가시밭
        b.Blocks(84, 1, 10);
        b.Spikes(84, 10);
        b.Spike(100);
        b.Spikes(108, 2);
        b.Finish(120);
    }

    class LevelBuilder
    {
        readonly Transform root;
        float maxX;

        public LevelBuilder(Transform root) { this.root = root; }

        public void Spike(int x, int y = 0) => Place(spikePrefab, x, y);
        public void Spikes(int x, int count, int y = 0) { for (int i = 0; i < count; i++) Place(spikePrefab, x + i, y); }
        public void Blocks(int x, int y, int width) { for (int i = 0; i < width; i++) Place(blockPrefab, x + i, y); }

        public void Finish(int x)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(finishPrefab, root);
            go.transform.localPosition = new Vector3(x, 0f, 0f);
            maxX = Mathf.Max(maxX, x);
        }

        void Place(GameObject prefab, int x, int y)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.localPosition = new Vector3(x + 0.5f, y + 0.5f, 0f);
            maxX = Mathf.Max(maxX, x + 1);
        }

        /// <summary>바닥 윗면이 y=0이 되도록 레벨 전체 길이의 바닥을 깝니다.</summary>
        public void BuildGround()
        {
            float left = -30f, right = maxX + 40f, depth = 20f;
            float width = right - left;
            var ground = new GameObject("Ground");
            ground.layer = solidLayer;
            ground.transform.SetParent(root, false);
            ground.transform.localPosition = new Vector3(left + width / 2f, -depth / 2f, 0f);
            ground.AddComponent<BoxCollider2D>().size = new Vector2(width, depth);
            AddSprite(Child(ground, "Visual", Vector3.zero, new Vector3(width, depth, 1f)), squareSprite, GroundColor, -10);
            AddSprite(Child(ground, "TopLine", new Vector3(0f, depth / 2f - 0.03f, 0f), new Vector3(width, 0.06f, 1f)), squareSprite, OutlineColor, -9);
            ground.transform.SetAsFirstSibling();
        }
    }

    // ───────────────────────── Scenes ─────────────────────────

    static void SetupLobbyScene()
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/01.Lobby.unity");
        var canvas = FindRoot("Canvas");
        var lobby = GetOrAdd<LobbyUI>(canvas);
        lobby.startButton = canvas.transform.Find("StartBtn").GetComponent<Button>();
        EditorUtility.SetDirty(lobby);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void SetupLevelSelectScene(LevelDatabase database)
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/02.LevelSelect.unity");
        var canvas = FindRoot("Canvas").transform;

        var nameText = canvas.Find("LevelNameTxt").GetComponent<TMP_Text>();
        nameText.rectTransform.sizeDelta = new Vector2(420f, 50f);
        nameText.alignment = TextAlignmentOptions.Center;

        var ui = GetOrAdd<LevelSelectUI>(canvas.gameObject);
        ui.database = database;
        ui.levelNameText = nameText;
        ui.startButton = canvas.Find("StartBtn").GetComponent<Button>();
        ui.bestProgressText = FindOrCreateText(canvas, "BestTxt", "Best 0%", new Vector2(0f, -38f), new Vector2(300f, 30f), 20);
        ui.prevButton = FindOrCreateButton(canvas, "PrevBtn", "<", new Vector2(-250f, 0f), new Vector2(50f, 50f), 30);
        ui.nextButton = FindOrCreateButton(canvas, "NextBtn", ">", new Vector2(250f, 0f), new Vector2(50f, 50f), 30);
        var back = FindOrCreateButton(canvas, "BackBtn", "Back", new Vector2(70f, -30f), new Vector2(100f, 30f), 20);
        SetAnchor((RectTransform)back.transform, new Vector2(0f, 1f));
        ui.backButton = back;

        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void SetupInGameScene(LevelDatabase database)
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/03.InGame.unity");

        // 이전 테스트 오브젝트와 이 도구가 만든 오브젝트를 정리하고 다시 만듭니다.
        foreach (var name in new[] { "Block", "Spike", "Player", "PlayerSpawner", "LevelRoot", "LevelController", "Canvas", "EventSystem" })
        {
            var old = FindRoot(name, false);
            if (old != null) Object.DestroyImmediate(old);
        }

        // Camera
        var cam = Camera.main != null ? Camera.main : FindRoot("Main Camera").GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BgColor;
        cam.transform.position = new Vector3(5f, 2.5f, -10f);
        var follow = GetOrAdd<CameraFollow>(cam.gameObject);

        // Spawner / LevelRoot
        var spawner = new GameObject("PlayerSpawner");
        spawner.transform.position = new Vector3(0f, 0.5f, 0f);
        var levelRoot = new GameObject("LevelRoot");

        // Player: 이동과 충돌은 PlayerSim이 직접 계산하므로 Rigidbody2D는 Kinematic (Unity 중력/충돌 미사용)
        var player = new GameObject("Player");
        player.layer = playerLayer;
        player.transform.position = spawner.transform.position;
        var rb = player.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.None;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

        var visual = BuildPlayerVisual(player);

        var hitboxRoot = Child(player, "PlayerHitbox", Vector3.zero, Vector3.one);
        var spikeHitbox = Child(hitboxRoot, "SpikeHitbox", Vector3.zero, Vector3.one).AddComponent<BoxCollider2D>();
        spikeHitbox.isTrigger = true;
        spikeHitbox.size = new Vector2(0.9f, 0.9f);
        var blockHitbox = Child(hitboxRoot, "BlockHitbox", Vector3.zero, Vector3.one).AddComponent<BoxCollider2D>();
        blockHitbox.isTrigger = true;
        blockHitbox.size = new Vector2(0.3f, 0.3f);
        AddHitboxOutline(spikeHitbox.gameObject, HitboxKind.Spike);
        AddHitboxOutline(blockHitbox.gameObject, HitboxKind.Block);
        SetLayerRecursive(player, playerLayer);

        var movement = player.AddComponent<PlayerMovement>();
        movement.table = EnsurePhysicsTable();
        movement.spriteRoot = visual.transform;
        movement.visual = visual;
        var hitbox = hitboxRoot.AddComponent<PlayerHitbox>();
        hitbox.spikeHitbox = spikeHitbox;
        hitbox.blockHitbox = blockHitbox;
        movement.hitbox = hitbox;

        follow.target = player.transform;
        follow.player = movement;

        // LevelController + BGM
        var controller = new GameObject("LevelController");
        var game = controller.AddComponent<GameManager>();
        var bgmGo = Child(controller, "BgmPlayer", Vector3.zero, Vector3.one);
        bgmGo.AddComponent<AudioSource>().playOnAwake = false;
        var bgm = bgmGo.AddComponent<BgmPlayer>();

        // UI
        var ui = BuildInGameCanvas(game);
        CreateEventSystem();

        game.database = database;
        game.fallbackLevel = database.Get(0);
        game.levelRoot = levelRoot.transform;
        game.playerSpawner = spawner.transform;
        game.player = movement;
        game.cameraFollow = follow;
        game.bgm = bgm;
        game.ui = ui;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static readonly Color PlayerAccent = new Color(0.3f, 0.9f, 1f);

    /// <summary>
    /// 모드별 그림(큐브, 쉽, 볼, 웨이브, UFO, 로봇, 스파이더, 스윙)을 PlayerSprite 아래에 만듭니다.
    /// 판정과 무관한 그림이며, PlayerVisual이 모드에 맞는 것만 켭니다.
    /// </summary>
    static PlayerVisual BuildPlayerVisual(GameObject player)
    {
        var root = Child(player, "PlayerSprite", Vector3.zero, Vector3.one);
        var visual = root.AddComponent<PlayerVisual>();
        var dark = ObstacleColor;
        var main = PlayerColor;
        var accent = PlayerAccent;

        GameObject Mode(string name) => Child(root, name, Vector3.zero, Vector3.one);
        void Part(GameObject parent, string name, Sprite s, Color c, int order, Vector2 pos, Vector2 scale, float rot = 0f)
        {
            var go = Child(parent, name, pos, new Vector3(scale.x, scale.y, 1f));
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            AddSprite(go, s, c, order);
        }

        var cube = Mode("Cube");
        Part(cube, "Body", squareSprite, dark, 10, Vector2.zero, Vector2.one);
        Part(cube, "Face", squareSprite, main, 11, Vector2.zero, Vector2.one * 0.8f);
        Part(cube, "Eye", squareSprite, accent, 12, new Vector2(0.18f, 0.12f), Vector2.one * 0.22f);

        var ship = Mode("Ship");
        Part(ship, "Hull", squareSprite, dark, 10, new Vector2(-0.05f, -0.2f), new Vector2(0.95f, 0.45f));
        Part(ship, "HullFill", squareSprite, main, 11, new Vector2(-0.05f, -0.2f), new Vector2(0.85f, 0.33f));
        Part(ship, "Nose", triangleSprite, dark, 10, new Vector2(0.52f, -0.2f), new Vector2(0.45f, 0.3f), -90f);
        Part(ship, "Pilot", squareSprite, dark, 10, new Vector2(-0.12f, 0.17f), Vector2.one * 0.42f);
        Part(ship, "PilotFill", squareSprite, accent, 11, new Vector2(-0.12f, 0.17f), Vector2.one * 0.3f);

        var ball = Mode("Ball");
        Part(ball, "Body", circleSprite, dark, 10, Vector2.zero, Vector2.one);
        Part(ball, "Fill", circleSprite, main, 11, Vector2.zero, Vector2.one * 0.8f);
        Part(ball, "StripeH", squareSprite, dark, 12, Vector2.zero, new Vector2(0.8f, 0.14f));
        Part(ball, "StripeV", squareSprite, dark, 12, Vector2.zero, new Vector2(0.14f, 0.8f));

        var wave = Mode("Wave");
        Part(wave, "Body", triangleSprite, dark, 10, Vector2.zero, new Vector2(0.75f, 0.8f), -90f);
        Part(wave, "Fill", triangleSprite, main, 11, new Vector2(-0.03f, 0f), new Vector2(0.5f, 0.52f), -90f);

        var ufo = Mode("Ufo");
        Part(ufo, "Dome", circleSprite, dark, 10, new Vector2(0f, 0.08f), Vector2.one * 0.66f);
        Part(ufo, "DomeFill", circleSprite, accent, 11, new Vector2(0f, 0.08f), Vector2.one * 0.52f);
        Part(ufo, "Disc", squareSprite, dark, 12, new Vector2(0f, -0.2f), new Vector2(1f, 0.32f));
        Part(ufo, "DiscFill", squareSprite, main, 13, new Vector2(0f, -0.2f), new Vector2(0.88f, 0.18f));

        var robot = Mode("Robot");
        Part(robot, "Body", squareSprite, dark, 10, new Vector2(0f, 0.12f), Vector2.one * 0.72f);
        Part(robot, "Fill", squareSprite, main, 11, new Vector2(0f, 0.12f), Vector2.one * 0.56f);
        Part(robot, "Eye", squareSprite, accent, 12, new Vector2(0.14f, 0.2f), Vector2.one * 0.18f);
        Part(robot, "LegL", squareSprite, dark, 10, new Vector2(-0.2f, -0.33f), new Vector2(0.18f, 0.34f));
        Part(robot, "LegR", squareSprite, dark, 10, new Vector2(0.2f, -0.33f), new Vector2(0.18f, 0.34f));

        var spider = Mode("Spider");
        Part(spider, "Body", squareSprite, dark, 10, new Vector2(0f, 0.1f), new Vector2(0.84f, 0.56f));
        Part(spider, "Fill", squareSprite, main, 11, new Vector2(0f, 0.1f), new Vector2(0.68f, 0.4f));
        for (int i = 0; i < 4; i++)
            Part(spider, $"Leg{i}", squareSprite, dark, 10, new Vector2(-0.36f + i * 0.24f, -0.3f), new Vector2(0.1f, 0.4f));

        var swing = Mode("Swing");
        Part(swing, "Body", circleSprite, dark, 10, Vector2.zero, Vector2.one * 0.9f);
        Part(swing, "Fill", circleSprite, main, 11, Vector2.zero, Vector2.one * 0.72f);
        Part(swing, "WingTop", triangleSprite, dark, 10, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.3f));
        Part(swing, "WingBottom", triangleSprite, dark, 10, new Vector2(0f, -0.5f), new Vector2(0.5f, 0.3f), 180f);

        // GameMode 순서와 같아야 합니다.
        visual.modeVisuals = new[] { cube, ship, ball, wave, ufo, robot, spider, swing };
        for (int i = 1; i < visual.modeVisuals.Length; i++) visual.modeVisuals[i].SetActive(false);
        return visual;
    }

    static InGameUI BuildInGameCanvas(GameManager game)
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(800f, 450f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var t = canvasGo.transform;
        var ui = canvasGo.AddComponent<InGameUI>();
        ui.game = game;

        // 진행률 바 (상단 중앙)
        var barBg = CreateImage(t, "ProgressBar", new Color(0f, 0f, 0f, 0.45f), new Vector2(0f, -16f), new Vector2(300f, 12f));
        SetAnchor(barBg.rectTransform, new Vector2(0.5f, 1f));
        var fill = CreateImage(barBg.transform, "Fill", new Color(0.45f, 1f, 0.45f), Vector2.zero, Vector2.zero);
        Stretch(fill.rectTransform, 2f);
        fill.sprite = squareSprite;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0f;
        ui.progressFill = fill;
        ui.progressText = CreateText(t, "ProgressTxt", "0%", new Vector2(190f, -16f), new Vector2(60f, 24f), 16);
        SetAnchor(ui.progressText.rectTransform, new Vector2(0.5f, 1f));
        ui.progressText.alignment = TextAlignmentOptions.Left;

        // 좌상단: 시도 횟수, 레벨 이름
        ui.attemptText = CreateText(t, "AttemptTxt", "Attempt 1", new Vector2(14f, -10f), new Vector2(240f, 28f), 22);
        SetAnchor(ui.attemptText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f));
        ui.attemptText.alignment = TextAlignmentOptions.TopLeft;
        ui.levelNameText = CreateText(t, "LevelNameTxt", "Level", new Vector2(14f, -36f), new Vector2(240f, 22f), 15);
        SetAnchor(ui.levelNameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f));
        ui.levelNameText.alignment = TextAlignmentOptions.TopLeft;

        // 우상단: 일시정지 버튼
        ui.pauseButton = CreateButton(t, "PauseBtn", "II", new Vector2(-28f, -28f), new Vector2(36f, 36f), 18);
        SetAnchor((RectTransform)ui.pauseButton.transform, new Vector2(1f, 1f));

        // 일시정지 패널
        var pause = CreateImage(t, "PausePanel", new Color(0f, 0f, 0f, 0.6f), Vector2.zero, Vector2.zero);
        Stretch(pause.rectTransform, 0f);
        CreateText(pause.transform, "Title", "Paused", new Vector2(0f, 80f), new Vector2(300f, 50f), 40);
        ui.resumeButton = CreateButton(pause.transform, "ResumeBtn", "Resume", new Vector2(0f, 15f), new Vector2(160f, 32f), 20);
        ui.restartButton = CreateButton(pause.transform, "RestartBtn", "Restart", new Vector2(0f, -27f), new Vector2(160f, 32f), 20);
        ui.exitButton = CreateButton(pause.transform, "ExitBtn", "Level Select", new Vector2(0f, -69f), new Vector2(160f, 32f), 20);
        ui.hitboxButton = CreateButton(pause.transform, "HitboxBtn", "Hitbox OFF", new Vector2(-333.6f, 146f), new Vector2(104.3f, 35.7f), 18);
        ui.pausePanel = pause.gameObject;

        // 클리어 패널
        var clear = CreateImage(t, "ClearPanel", new Color(0f, 0f, 0f, 0.6f), Vector2.zero, Vector2.zero);
        Stretch(clear.rectTransform, 0f);
        var title = CreateText(clear.transform, "Title", "Level Complete!", new Vector2(0f, 80f), new Vector2(500f, 60f), 44);
        title.color = PlayerColor;
        ui.clearInfoText = CreateText(clear.transform, "InfoTxt", "Attempts: 1", new Vector2(0f, 30f), new Vector2(300f, 30f), 22);
        ui.clearRetryButton = CreateButton(clear.transform, "RetryBtn", "Retry", new Vector2(0f, -20f), new Vector2(160f, 32f), 20);
        ui.clearExitButton = CreateButton(clear.transform, "ExitBtn", "Level Select", new Vector2(0f, -62f), new Vector2(160f, 32f), 20);
        ui.clearPanel = clear.gameObject;

        pause.gameObject.SetActive(false);
        clear.gameObject.SetActive(false);
        return ui;
    }

    static void CreateEventSystem()
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
    }

    // ───────────────────────── Helpers ─────────────────────────

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static GameObject SavePrefab(GameObject go, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject Child(GameObject parent, string name, Vector3 localPos, Vector3 localScale)
    {
        var go = new GameObject(name);
        go.layer = parent.layer;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        return go;
    }

    static SpriteRenderer AddSprite(GameObject go, Sprite sprite, Color color, int order)
    {
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static GameObject FindRoot(string name, bool required = true)
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go;
        if (required) throw new System.Exception($"씬에서 '{name}' 오브젝트를 찾을 수 없습니다.");
        return null;
    }

    static RectTransform CreateRect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static void SetAnchor(RectTransform rt, Vector2 anchor, Vector2? pivot = null)
    {
        Vector2 pos = rt.anchoredPosition;
        rt.anchorMin = rt.anchorMax = anchor;
        if (pivot.HasValue) rt.pivot = pivot.Value;
        rt.anchoredPosition = pos;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static Image CreateImage(Transform parent, string name, Color color, Vector2 pos, Vector2 size)
    {
        var img = CreateRect(parent, name, pos, size).gameObject.AddComponent<Image>();
        img.color = color;
        return img;
    }

    static TextMeshProUGUI CreateText(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize)
    {
        var tmp = CreateRect(parent, name, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    static Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, float fontSize)
    {
        var img = CreateImage(parent, name, Color.white, pos, size);
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        var button = img.gameObject.AddComponent<Button>();
        var text = CreateText(img.transform, "Label", label, Vector2.zero, Vector2.zero, fontSize);
        Stretch(text.rectTransform, 0f);
        text.color = new Color(0.12f, 0.12f, 0.16f);
        return button;
    }

    static TMP_Text FindOrCreateText(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing.GetComponent<TMP_Text>();
        return CreateText(parent, name, text, pos, size, fontSize);
    }

    static Button FindOrCreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, float fontSize)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing.GetComponent<Button>();
        return CreateButton(parent, name, label, pos, size, fontSize);
    }
}

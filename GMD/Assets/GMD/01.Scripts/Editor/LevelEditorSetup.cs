using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 레벨 에디터에 필요한 에셋과 씬을 한 번에 구성합니다.
/// 메뉴: GMD > Level Editor > Setup Level Editor
/// - 격자 스프라이트, 바닥 프리팹, ObjectCatalog / BgmCatalog 에셋
/// - Build Settings에 04.Custom 등록, 로비 CustomBtn 연결, InGame에 카탈로그 연결
/// - 04.Custom: 메인/리스트/레벨 정보 패널, 05.Editor: 에디터 화면 전체
/// 다시 실행하면 이 도구가 만든 오브젝트를 지우고 새로 만듭니다 (카탈로그 에셋 내용은 유지).
/// </summary>
public static class LevelEditorSetup
{
    const string Root = "Assets/GMD";
    const string ScenesDir = Root + "/00.Scenes";
    const string ObjectPrefabDir = Root + "/02.Prefab/Objects";
    const string SpriteDir = Root + "/03.Sprites";
    const string DataDir = Root + "/04.Data";

    static readonly string[] SceneOrder = { "00.Loading", "01.Lobby", "02.LevelSelect", "03.InGame", "04.Custom", "05.Editor" };

    static readonly Color BgColor = new Color(0.16f, 0.30f, 0.85f);
    static readonly Color GroundColor = new Color(0.07f, 0.17f, 0.55f);
    static readonly Color OutlineColor = new Color(0.85f, 0.92f, 1f);
    static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.18f, 0.92f);
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color TextDark = new Color(0.12f, 0.12f, 0.16f);

    static Sprite squareSprite, gridSprite, uiSprite;

    [MenuItem("GMD/Level Editor/Setup Level Editor")]
    public static void SetupAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[LevelEditorSetup] 플레이 모드에서는 실행할 수 없습니다.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        squareSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/Square.png");
        if (squareSprite == null) throw new System.Exception("Square.png가 없습니다. 먼저 GMD > Setup Core Loop를 실행하세요.");
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        gridSprite = CreateGridSprite();

        var groundPrefab = CreateGroundPrefab();
        var catalog = EnsureObjectCatalog(groundPrefab);
        var bgmCatalog = EnsureBgmCatalog();
        AssetDatabase.SaveAssets();

        SetupBuildSettings();
        SetupLobbyScene();
        SetupInGameScene(catalog, bgmCatalog);
        SetupCustomScene(bgmCatalog);
        SetupEditorScene(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log("[LevelEditorSetup] 완료. 01.Lobby → Custom → Create로 레벨을 만들어 보세요.");
    }

    // ───────────────────────── 에셋 ─────────────────────────

    /// <summary>왼쪽/아래 테두리만 그린 64px 칸. Draw Mode = Tiled로 반복하면 격자선이 됩니다.</summary>
    static Sprite CreateGridSprite()
    {
        string path = $"{SpriteDir}/GridCell.png";
        if (!File.Exists(path))
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = x < 2 || y < 2 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 64f;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;   // Tiled 그리기에 필요
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>폭 1칸, 윗면이 원점(y 0)인 바닥. LevelBuilder가 가로로 늘려 씁니다.</summary>
    static GameObject CreateGroundPrefab()
    {
        int solid = LayerMask.NameToLayer("Solid");
        if (solid < 0) throw new System.Exception("Solid 레이어가 없습니다. 먼저 GMD > Setup Core Loop를 실행하세요.");
        const float depth = 20f;

        var ground = new GameObject("Ground");
        ground.layer = solid;
        var col = ground.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1f, depth);
        col.offset = new Vector2(0f, -depth / 2f);
        AddSprite(Child(ground, "Visual", new Vector3(0f, -depth / 2f, 0f), new Vector3(1f, depth, 1f)), squareSprite, GroundColor, -10);
        AddSprite(Child(ground, "TopLine", new Vector3(0f, -0.03f, 0f), new Vector3(1f, 0.06f, 1f)), squareSprite, OutlineColor, -9);

        var prefab = PrefabUtility.SaveAsPrefabAsset(ground, $"{ObjectPrefabDir}/Ground.prefab");
        Object.DestroyImmediate(ground);
        return prefab;
    }

    static ObjectCatalog EnsureObjectCatalog(GameObject groundPrefab)
    {
        string path = $"{DataDir}/ObjectCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<ObjectCatalog>(path);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ObjectCatalog>();
            AssetDatabase.CreateAsset(catalog, path);
        }

        // 카테고리: 화면 분류용 (레벨 파일에는 저장 안 함)
        if (catalog.GetCategory(1) == null) catalog.categories.Add(new ObjectCatalog.Category { id = 1, name = "Blocks" });
        if (catalog.GetCategory(2) == null) catalog.categories.Add(new ObjectCatalog.Category { id = 2, name = "Hazards" });

        // 오브젝트 ID는 한 번 정하면 바꾸지 않음. 3번부터는 패드, 오브, 포탈 (ObjectPrefabFactory).
        if (catalog.objects.Find(e => e.id == 1) == null)
            catalog.objects.Add(new ObjectCatalog.Entry
            {
                id = 1, name = "Block", categoryId = 1, canRotate = false, selectSize = Vector2.one,
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ObjectPrefabDir}/Block.prefab"),
            });
        if (catalog.objects.Find(e => e.id == 2) == null)
            catalog.objects.Add(new ObjectCatalog.Entry
            {
                id = 2, name = "Spike", categoryId = 2, canRotate = true, selectSize = Vector2.one,
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ObjectPrefabDir}/Spike.prefab"),
            });
        ObjectPrefabFactory.EnsureAll(catalog);

        catalog.finishPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ObjectPrefabDir}/FinishLine.prefab");
        catalog.groundPrefab = groundPrefab;
        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    static BgmCatalog EnsureBgmCatalog()
    {
        string path = $"{DataDir}/BgmCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<BgmCatalog>(path);
        if (catalog != null) return catalog;
        catalog = ScriptableObject.CreateInstance<BgmCatalog>();
        AssetDatabase.CreateAsset(catalog, path);
        return catalog;
    }

    // ───────────────────────── Build Settings / 기존 씬 연결 ─────────────────────────

    static void SetupBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>();
        foreach (var name in SceneOrder)
        {
            string path = $"{ScenesDir}/{name}.unity";
            if (File.Exists(path)) scenes.Add(new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static void SetupLobbyScene()
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/01.Lobby.unity");
        var canvas = FindRoot("Canvas");
        var lobby = canvas.GetComponent<LobbyUI>();
        if (lobby == null) lobby = canvas.AddComponent<LobbyUI>();
        var custom = FindDeep(canvas.transform, "CustomBtn");
        if (custom != null) lobby.customButton = custom.GetComponent<Button>();
        EditorUtility.SetDirty(lobby);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void SetupInGameScene(ObjectCatalog catalog, BgmCatalog bgmCatalog)
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/03.InGame.unity");
        var game = Object.FindFirstObjectByType<GameManager>();
        if (game == null) throw new System.Exception("03.InGame에 GameManager가 없습니다. 먼저 GMD > Setup Core Loop를 실행하세요.");
        game.objectCatalog = catalog;
        game.bgmCatalog = bgmCatalog;
        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ───────────────────────── 04.Custom ─────────────────────────

    static void SetupCustomScene(BgmCatalog bgmCatalog)
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/04.Custom.unity");
        var canvasGo = FindRoot("Canvas");
        var canvas = canvasGo.transform;

        foreach (var name in new[] { "ListPanel", "InfoPanel", "ConfirmDialog" })
        {
            var old = canvas.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        // 메인 패널: 기존 TitleTxt, CreateBtn, SavedBtn, SearchBtn을 그대로 묶음
        var main = canvas.Find("MainPanel");
        if (main == null)
        {
            main = CreateRect(canvas, "MainPanel", Vector2.zero, Vector2.zero);
            Stretch((RectTransform)main, 0f);
            main.SetSiblingIndex(0);
            foreach (var name in new[] { "TitleTxt", "CreateBtn", "SavedBtn", "SearchBtn" })
            {
                var child = canvas.Find(name);
                if (child != null) child.SetParent(main, true);
            }
        }
        var oldBack = main.Find("BackBtn");
        if (oldBack != null) Object.DestroyImmediate(oldBack.gameObject);
        var mainBack = CreateButton(main, "BackBtn", "Back", new Vector2(70f, -34f), new Vector2(110f, 40f), 22);
        SetAnchor((RectTransform)mainBack.transform, new Vector2(0f, 1f));

        var menu = GetOrAdd<CustomMenuUI>(canvasGo);
        menu.mainPanel = main.gameObject;
        menu.createButton = FindButton(main, "CreateBtn");
        menu.savedButton = FindButton(main, "SavedBtn");
        menu.searchButton = FindButton(main, "SearchBtn");
        menu.backButton = mainBack;
        menu.listPanel = BuildListPanel(canvas);
        menu.infoPanel = BuildInfoPanel(canvas, bgmCatalog);
        menu.confirmDialog = BuildConfirmDialog(canvas, 26);

        menu.listPanel.gameObject.SetActive(false);
        menu.infoPanel.gameObject.SetActive(false);
        EnsureEventSystem();

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static CustomLevelListUI BuildListPanel(Transform canvas)
    {
        var panel = CreateRect(canvas, "ListPanel", Vector2.zero, Vector2.zero);
        Stretch(panel, 0f);
        var ui = panel.gameObject.AddComponent<CustomLevelListUI>();

        var title = CreateText(panel, "TitleTxt", "My Levels", new Vector2(0f, -40f), new Vector2(400f, 50f), 36);
        SetAnchor(title.rectTransform, new Vector2(0.5f, 1f));
        ui.backButton = CreateButton(panel, "BackBtn", "Back", new Vector2(70f, -34f), new Vector2(110f, 40f), 22);
        SetAnchor((RectTransform)ui.backButton.transform, new Vector2(0f, 1f));
        ui.newLevelButton = CreateButton(panel, "NewLevelBtn", "+ New Level", new Vector2(-100f, -34f), new Vector2(170f, 40f), 22);
        SetAnchor((RectTransform)ui.newLevelButton.transform, new Vector2(1f, 1f));

        // 스크롤 목록
        var scrollGo = DefaultControls.CreateScrollView(new DefaultControls.Resources { standard = uiSprite, background = uiSprite });
        scrollGo.name = "LevelList";
        SetLayerRecursive(scrollGo, LayerMask.NameToLayer("UI"));
        var scrollRt = (RectTransform)scrollGo.transform;
        scrollRt.SetParent(panel, false);
        scrollRt.anchorMin = new Vector2(0.5f, 0f);
        scrollRt.anchorMax = new Vector2(0.5f, 1f);
        scrollRt.sizeDelta = new Vector2(600f, -130f);
        scrollRt.anchoredPosition = new Vector2(0f, -40f);
        scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        if (scroll.horizontalScrollbar) Object.DestroyImmediate(scroll.horizontalScrollbar.gameObject);
        scroll.horizontalScrollbar = null;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        var content = scroll.content;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ui.content = content;

        // 항목 원본
        var itemButton = CreateButton(content, "ItemTemplate", "", Vector2.zero, new Vector2(560f, 64f), 20);
        Object.DestroyImmediate(itemButton.transform.Find("Label").gameObject);
        var item = itemButton.gameObject.AddComponent<CustomLevelItem>();
        item.button = itemButton;
        item.nameText = CreateText(itemButton.transform, "NameTxt", "Level", Vector2.zero, Vector2.zero, 24);
        item.nameText.color = TextDark;
        item.nameText.alignment = TextAlignmentOptions.Left;
        Fill(item.nameText.rectTransform, new Vector2(0f, 0.45f), Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, -4f));
        item.infoText = CreateText(itemButton.transform, "InfoTxt", "0 objects", Vector2.zero, Vector2.zero, 16);
        item.infoText.color = new Color(0.3f, 0.32f, 0.4f);
        item.infoText.alignment = TextAlignmentOptions.Left;
        Fill(item.infoText.rectTransform, Vector2.zero, new Vector2(1f, 0.45f), new Vector2(18f, 4f), new Vector2(-18f, 0f));
        ui.itemTemplate = item;
        itemButton.gameObject.SetActive(false);

        ui.emptyText = CreateText(panel, "EmptyTxt", "No levels yet.\nPress \"+ New Level\" to start.", new Vector2(0f, -40f), new Vector2(500f, 80f), 22);
        return ui;
    }

    static LevelInfoUI BuildInfoPanel(Transform canvas, BgmCatalog bgmCatalog)
    {
        var panel = CreateRect(canvas, "InfoPanel", Vector2.zero, Vector2.zero);
        Stretch(panel, 0f);
        var ui = panel.gameObject.AddComponent<LevelInfoUI>();
        ui.bgmCatalog = bgmCatalog;

        var title = CreateText(panel, "TitleTxt", "Level Info", new Vector2(0f, -40f), new Vector2(400f, 50f), 36);
        SetAnchor(title.rectTransform, new Vector2(0.5f, 1f));
        ui.backButton = CreateButton(panel, "BackBtn", "Back", new Vector2(70f, -34f), new Vector2(110f, 40f), 22);
        SetAnchor((RectTransform)ui.backButton.transform, new Vector2(0f, 1f));

        CreateText(panel, "NameLabel", "Name", new Vector2(-230f, 130f), new Vector2(100f, 40f), 22).alignment = TextAlignmentOptions.Right;
        var inputGo = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources { standard = uiSprite, inputField = uiSprite });
        inputGo.name = "NameInput";
        SetLayerRecursive(inputGo, LayerMask.NameToLayer("UI"));
        var inputRt = (RectTransform)inputGo.transform;
        inputRt.SetParent(panel, false);
        inputRt.anchoredPosition = new Vector2(40f, 130f);
        inputRt.sizeDelta = new Vector2(400f, 46f);
        ui.nameInput = inputGo.GetComponent<TMP_InputField>();
        ui.nameInput.characterLimit = 32;
        ui.nameInput.textComponent.fontSize = 24;
        ((TMP_Text)ui.nameInput.placeholder).fontSize = 24;
        ((TMP_Text)ui.nameInput.placeholder).text = "Level name";

        ui.bgmPrevButton = CreateButton(panel, "BgmPrevBtn", "<", new Vector2(-170f, 65f), new Vector2(46f, 40f), 24);
        ui.bgmText = CreateText(panel, "BgmTxt", "BGM: None", new Vector2(0f, 65f), new Vector2(280f, 40f), 22);
        ui.bgmNextButton = CreateButton(panel, "BgmNextBtn", ">", new Vector2(170f, 65f), new Vector2(46f, 40f), 24);
        ui.speedPrevButton = CreateButton(panel, "SpeedPrevBtn", "<", new Vector2(-170f, 15f), new Vector2(46f, 36f), 24);
        ui.speedText = CreateText(panel, "SpeedTxt", "Start Speed: 1x", new Vector2(0f, 15f), new Vector2(280f, 36f), 20);
        ui.speedNextButton = CreateButton(panel, "SpeedNextBtn", ">", new Vector2(170f, 15f), new Vector2(46f, 36f), 24);
        ui.statsText = CreateText(panel, "StatsTxt", "0 objects", new Vector2(0f, -25f), new Vector2(400f, 36f), 20);

        ui.editButton = CreateButton(panel, "EditBtn", "Edit", new Vector2(-150f, -110f), new Vector2(130f, 56f), 26);
        ui.playButton = CreateButton(panel, "PlayBtn", "Play", new Vector2(0f, -110f), new Vector2(130f, 56f), 26);
        ui.deleteButton = CreateButton(panel, "DeleteBtn", "Delete", new Vector2(150f, -110f), new Vector2(130f, 56f), 26);
        ((Image)ui.deleteButton.targetGraphic).color = new Color(1f, 0.6f, 0.6f);
        return ui;
    }

    /// <summary>화면 전체를 어둡게 덮는 확인창 (메시지 + 버튼 3개)</summary>
    static ConfirmDialog BuildConfirmDialog(Transform canvas, float fontSize)
    {
        var holder = CreateRect(canvas, "ConfirmDialog", Vector2.zero, Vector2.zero);
        Stretch(holder, 0f);
        var dialog = holder.gameObject.AddComponent<ConfirmDialog>();

        var dim = CreateImage(holder, "Root", DimColor, Vector2.zero, Vector2.zero);
        Stretch(dim.rectTransform, 0f);
        dialog.root = dim.gameObject;

        var box = CreateImage(dim.transform, "Box", PanelColor, Vector2.zero, new Vector2(520f, 220f));
        box.sprite = uiSprite;
        box.type = Image.Type.Sliced;
        dialog.messageText = CreateText(box.transform, "MessageTxt", "Are you sure?", new Vector2(0f, 40f), new Vector2(480f, 110f), fontSize);
        for (int i = 0; i < 3; i++)
            dialog.buttons[i] = CreateButton(box.transform, $"Option{i + 1}Btn", "OK", new Vector2(-165f + i * 165f, -65f), new Vector2(150f, 48f), fontSize * 0.8f);
        holder.SetAsLastSibling();
        return dialog;
    }

    // ───────────────────────── 05.Editor ─────────────────────────

    static void SetupEditorScene(ObjectCatalog catalog)
    {
        var scene = EditorSceneManager.OpenScene($"{ScenesDir}/05.Editor.unity");
        foreach (var go in scene.GetRootGameObjects())
            if (go.name != "Main Camera") Object.DestroyImmediate(go);

        // 카메라
        var camGo = FindRoot("Main Camera");
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BgColor;
        camGo.transform.position = new Vector3(8f, 2f, -10f);
        var editorCamera = GetOrAdd<EditorCamera>(camGo);
        editorCamera.defaultSize = 6f;
        editorCamera.defaultPosition = new Vector2(8f, 2f);
        editorCamera.bottomUiFraction = 120f / 450f;   // 하단 툴바 높이 / Canvas 기준 높이
        EditorUtility.SetDirty(editorCamera);

        // 에디터 본체
        var editorGo = new GameObject("EditorController");
        var controller = editorGo.AddComponent<EditorController>();
        var grid = editorGo.AddComponent<EditorGrid>();
        var selection = editorGo.AddComponent<EditorSelection>();
        controller.catalog = catalog;
        controller.grid = grid;
        controller.selection = selection;
        controller.editorCamera = editorCamera;
        controller.groundRoot = Child(editorGo, "Ground", Vector3.zero, Vector3.one).transform;
        controller.objectsRoot = Child(editorGo, "Objects", Vector3.zero, Vector3.one).transform;
        grid.cam = cam;

        var lines = AddSprite(Child(editorGo, "GridLines", Vector3.zero, Vector3.one), gridSprite, new Color(1f, 1f, 1f, 0.18f), -8);
        lines.drawMode = SpriteDrawMode.Tiled;
        lines.tileMode = SpriteTileMode.Continuous;
        lines.size = new Vector2(40f, 20f);
        grid.gridLines = lines;
        grid.cursor = AddSprite(Child(editorGo, "Cursor", new Vector3(5.5f, 0.5f, 0f), Vector3.one), squareSprite, new Color(1f, 1f, 1f, 0.22f), 40);

        // 설치 금지 구역 (스폰과 그 앞 몇 칸) + 스폰 표시
        float zoneLeft = -15f, zoneRight = EditorGrid.FirstBuildableCellX;
        AddSprite(Child(editorGo, "NoBuildZone", new Vector3((zoneLeft + zoneRight) / 2f, 30f, 0f), new Vector3(zoneRight - zoneLeft, 60f, 1f)),
            squareSprite, new Color(1f, 0.2f, 0.2f, 0.16f), -7);
        AddSprite(Child(editorGo, "SpawnMarker", new Vector3(0f, 0.5f, 0f), Vector3.one * 0.9f), squareSprite, new Color(1f, 0.85f, 0.1f, 0.6f), -6);

        // UI
        var canvas = CreateCanvas("Canvas", new Vector2(800f, 450f), 0.5f);
        EnsureEventSystem();
        var ui = canvas.gameObject.AddComponent<EditorUI>();
        ui.editor = controller;
        controller.ui = ui;
        BuildTopBar(canvas, ui);
        controller.toolbar = BuildToolbar(canvas, controller);
        ui.confirmDialog = BuildConfirmDialog(canvas, 22);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void BuildTopBar(Transform canvas, EditorUI ui)
    {
        var bar = CreateImage(canvas, "TopBar", PanelColor, Vector2.zero, Vector2.zero);
        var rt = bar.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, 40f);
        rt.anchoredPosition = Vector2.zero;
        var t = bar.transform;

        ui.exitButton = LeftButton(t, "ExitBtn", "Exit", 8f, 70f);
        ui.titleText = CreateText(t, "TitleTxt", "Level", Vector2.zero, Vector2.zero, 18);
        ui.titleText.alignment = TextAlignmentOptions.Left;
        Fill(ui.titleText.rectTransform, Vector2.zero, new Vector2(0.45f, 1f), new Vector2(90f, 0f), Vector2.zero);

        float x = -8f;
        ui.testButton = RightButton(t, "TestBtn", "Test", ref x, 64f);
        ui.saveButton = RightButton(t, "SaveBtn", "Save", ref x, 64f);
        ui.gridButton = RightButton(t, "GridBtn", "Grid", ref x, 60f);
        ui.redoButton = RightButton(t, "RedoBtn", "Redo", ref x, 60f);
        ui.undoButton = RightButton(t, "UndoBtn", "Undo", ref x, 60f);

        var toast = CreateImage(canvas, "Toast", new Color(0f, 0f, 0f, 0.7f), new Vector2(0f, -66f), new Vector2(160f, 34f));
        toast.sprite = uiSprite;
        toast.type = Image.Type.Sliced;
        toast.raycastTarget = false;
        SetAnchor(toast.rectTransform, new Vector2(0.5f, 1f));
        ui.toast = toast.gameObject.AddComponent<CanvasGroup>();
        ui.toast.blocksRaycasts = false;
        ui.toastText = CreateText(toast.transform, "Text", "Saved", Vector2.zero, Vector2.zero, 18);
        Stretch(ui.toastText.rectTransform, 0f);
    }

    static Button LeftButton(Transform parent, string name, string label, float x, float width)
    {
        var b = CreateButton(parent, name, label, Vector2.zero, new Vector2(width, 30f), 16);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        return b;
    }

    static Button RightButton(Transform parent, string name, string label, ref float x, float width)
    {
        var b = CreateButton(parent, name, label, Vector2.zero, new Vector2(width, 30f), 16);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        x -= width + 6f;
        return b;
    }

    static EditorToolbar BuildToolbar(Transform canvas, EditorController controller)
    {
        const float height = 120f;
        const float tabWidth = 86f;

        var holder = CreateRect(canvas, "Toolbar", Vector2.zero, Vector2.zero);
        holder.anchorMin = Vector2.zero;
        holder.anchorMax = new Vector2(1f, 0f);
        holder.pivot = new Vector2(0.5f, 0f);
        holder.sizeDelta = new Vector2(0f, height);
        holder.anchoredPosition = Vector2.zero;
        var toolbar = holder.gameObject.AddComponent<EditorToolbar>();
        toolbar.editor = controller;

        var body = CreateImage(holder, "Body", PanelColor, Vector2.zero, Vector2.zero);
        Stretch(body.rectTransform, 0f);
        toolbar.body = body.gameObject;

        // 섹션 탭 (왼쪽 세로)
        string[] tabNames = { "Build", "Move", "Delete" };
        for (int i = 0; i < 3; i++)
        {
            var tab = CreateButton(body.transform, $"{tabNames[i]}Tab", tabNames[i], Vector2.zero, new Vector2(tabWidth - 12f, 32f), 17);
            var rt = (RectTransform)tab.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(6f, -6f - i * 37f);
            toolbar.tabs[i] = tab;
        }

        // 섹션 패널 영역
        var area = CreateRect(body.transform, "Panels", Vector2.zero, Vector2.zero);
        Fill(area, Vector2.zero, Vector2.one, new Vector2(tabWidth, 4f), new Vector2(-40f, -4f));
        toolbar.panels[0] = BuildBuildPanel(area, controller).gameObject;
        toolbar.panels[1] = BuildTransformPanel(area, controller).gameObject;
        toolbar.panels[2] = BuildDeletePanel(area, controller).gameObject;

        // 접기 / 펴기
        toolbar.collapseButton = CreateButton(body.transform, "CollapseBtn", "v", Vector2.zero, new Vector2(30f, 30f), 18);
        var crt = (RectTransform)toolbar.collapseButton.transform;
        crt.anchorMin = crt.anchorMax = Vector2.one;
        crt.pivot = Vector2.one;
        crt.anchoredPosition = new Vector2(-5f, -5f);
        toolbar.expandButton = CreateButton(holder, "ExpandBtn", "^", Vector2.zero, new Vector2(44f, 30f), 18);
        var ert = (RectTransform)toolbar.expandButton.transform;
        ert.anchorMin = ert.anchorMax = new Vector2(1f, 0f);
        ert.pivot = new Vector2(1f, 0f);
        ert.anchoredPosition = new Vector2(-6f, 6f);
        return toolbar;
    }

    static RectTransform CreatePanel(Transform area, string name)
    {
        var panel = CreateRect(area, name, Vector2.zero, Vector2.zero);
        Stretch(panel, 0f);
        return panel;
    }

    static BuildPanel BuildBuildPanel(Transform area, EditorController controller)
    {
        var panel = CreatePanel(area, "BuildPanel");
        var ui = panel.gameObject.AddComponent<BuildPanel>();
        ui.editor = controller;

        // 카테고리 탭 줄 (카테고리가 2개 이상일 때만 보임)
        var row = CreateRect(panel, "CategoryRow", Vector2.zero, Vector2.zero);
        Fill(row, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -28f), new Vector2(-110f, 0f));
        var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 6f;
        rowLayout.childControlWidth = rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
        ui.categoryRow = row.gameObject;
        ui.categoryTemplate = CreateButton(row, "CategoryTemplate", "Category", Vector2.zero, new Vector2(72f, 26f), 14);

        // 오브젝트 버튼 줄: 한 카테고리에 10개가 넘을 수 있어 가로 스크롤 (드래그 또는 휠)
        var viewport = CreateRect(panel, "ObjectRow", Vector2.zero, Vector2.zero);
        Fill(viewport, Vector2.zero, Vector2.one, new Vector2(0f, 2f), new Vector2(-110f, -32f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var hitArea = viewport.gameObject.AddComponent<Image>();   // 버튼 사이 빈 곳도 드래그되도록
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        var objects = CreateRect(viewport, "Content", Vector2.zero, Vector2.zero);
        objects.anchorMin = Vector2.zero;
        objects.anchorMax = new Vector2(0f, 1f);
        objects.pivot = new Vector2(0f, 0.5f);
        objects.offsetMin = objects.offsetMax = Vector2.zero;
        var objLayout = objects.gameObject.AddComponent<HorizontalLayoutGroup>();
        objLayout.spacing = 8f;
        objLayout.childAlignment = TextAnchor.MiddleLeft;
        objLayout.childControlWidth = objLayout.childControlHeight = false;
        objLayout.childForceExpandWidth = objLayout.childForceExpandHeight = false;
        var fitter = objects.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = objects;
        scroll.viewport = viewport;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        ui.objectRow = objects;
        ui.objectScroll = scroll;

        var template = CreateButton(objects, "ObjectTemplate", "Object", Vector2.zero, new Vector2(72f, 74f), 13);
        var label = template.transform.Find("Label").GetComponent<RectTransform>();
        Fill(label, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 20f));
        var icon = CreateImage(template.transform, "Icon", Color.white, new Vector2(0f, 9f), new Vector2(46f, 46f));
        icon.raycastTarget = false;
        ui.objectTemplate = template;

        ui.rotationButton = CreateButton(panel, "RotationBtn", "Dir 0°", Vector2.zero, new Vector2(96f, 44f), 16);
        var rrt = (RectTransform)ui.rotationButton.transform;
        rrt.anchorMin = rrt.anchorMax = new Vector2(1f, 0.5f);
        rrt.pivot = new Vector2(1f, 0.5f);
        rrt.anchoredPosition = new Vector2(-4f, -14f);
        return ui;
    }

    static TransformPanel BuildTransformPanel(Transform area, EditorController controller)
    {
        var panel = CreatePanel(area, "TransformPanel");
        var ui = panel.gameObject.AddComponent<TransformPanel>();
        ui.editor = controller;

        // 이동 간격 (항상 누를 수 있음)
        CreateCornerText(panel, "StepLabel", "Step", new Vector2(4f, -2f), new Vector2(100f, 18f), 13);
        string[] steps = { "5", "1", "1/2", "1/4" };
        for (int i = 0; i < 4; i++)
            ui.moveStepButtons[i] = CornerButton(panel, $"Step{i}Btn", steps[i], new Vector2(4f + (i % 2) * 50f, -22f - (i / 2) * 34f), new Vector2(46f, 30f), 15);

        CreateCornerText(panel, "RotStepLabel", "Angle", new Vector2(268f, -2f), new Vector2(100f, 18f), 13);
        string[] rotSteps = { "90°", "45°", "15°" };
        for (int i = 0; i < 3; i++)
            ui.rotateStepButtons[i] = CornerButton(panel, $"RotStep{i}Btn", rotSteps[i], new Vector2(268f + i * 46f, -22f), new Vector2(42f, 30f), 14);

        // 선택이 있어야 누를 수 있는 버튼들
        var controls = CreateRect(panel, "Controls", Vector2.zero, Vector2.zero);
        Stretch(controls, 0f);
        ui.controls = controls.gameObject.AddComponent<CanvasGroup>();

        // 방향 버튼 (십자)
        Vector2 pad = new Vector2(168f, -54f);
        ui.upButton = HoldCornerButton(controls, "UpBtn", "^", pad + new Vector2(0f, 34f));
        ui.downButton = HoldCornerButton(controls, "DownBtn", "v", pad + new Vector2(0f, -34f));
        ui.leftButton = HoldCornerButton(controls, "LeftBtn", "<", pad + new Vector2(-40f, 0f));
        ui.rightButton = HoldCornerButton(controls, "RightBtn", ">", pad + new Vector2(40f, 0f));

        ui.rotateLeftButton = CornerButton(controls, "RotateLeftBtn", "CCW", new Vector2(268f, -56f), new Vector2(64f, 30f), 14);
        ui.rotateRightButton = CornerButton(controls, "RotateRightBtn", "CW", new Vector2(338f, -56f), new Vector2(64f, 30f), 14);
        ui.resetRotationButton = CornerButton(controls, "ResetRotBtn", "0°", new Vector2(268f, -88f), new Vector2(64f, 26f), 14);
        ui.snapButton = CornerButton(controls, "SnapBtn", "Snap", new Vector2(338f, -88f), new Vector2(64f, 26f), 14);

        ui.infoText = CreateCornerText(panel, "InfoTxt", "Select an object", new Vector2(420f, -30f), new Vector2(200f, 50f), 16);
        ui.infoText.alignment = TextAlignmentOptions.TopLeft;

        // 그룹 번호: 토글 오브 대상, 텔레포트 입구/출구 짝
        ui.groupMinusButton = CornerButton(panel, "GroupMinusBtn", "-", new Vector2(420f, -82f), new Vector2(30f, 26f), 16);
        ui.groupText = CreateCornerText(panel, "GroupTxt", "Group -", new Vector2(454f, -85f), new Vector2(90f, 24f), 15);
        ui.groupText.alignment = TextAlignmentOptions.Center;
        ui.groupPlusButton = CornerButton(panel, "GroupPlusBtn", "+", new Vector2(548f, -82f), new Vector2(30f, 26f), 16);

        // 쉽, UFO, 웨이브, 스윙 포탈: 천장·바닥 경계 켜기/끄기
        ui.borderButton = CornerButton(panel, "BorderBtn", "Border -", new Vector2(584f, -82f), new Vector2(86f, 26f), 13);
        return ui;
    }

    static DeletePanel BuildDeletePanel(Transform area, EditorController controller)
    {
        var panel = CreatePanel(area, "DeletePanel");
        var ui = panel.gameObject.AddComponent<DeletePanel>();
        ui.editor = controller;

        ui.deleteSelectedButton = CornerButton(panel, "DeleteSelectedBtn", "Delete", new Vector2(4f, -14f), new Vector2(110f, 40f), 17);
        ui.deleteAllSameButton = CornerButton(panel, "DeleteAllSameBtn", "Delete all same", new Vector2(122f, -14f), new Vector2(200f, 40f), 16);
        ui.quickEraseButton = CornerButton(panel, "QuickEraseBtn", "Quick Erase: OFF", new Vector2(4f, -62f), new Vector2(170f, 36f), 15);
        ui.clearAllButton = CornerButton(panel, "ClearAllBtn", "Clear Level", new Vector2(182f, -62f), new Vector2(140f, 36f), 15);
        ((Image)ui.clearAllButton.targetGraphic).color = new Color(1f, 0.6f, 0.6f);
        ui.infoText = CreateCornerText(panel, "InfoTxt", "Select an object", new Vector2(340f, -20f), new Vector2(280f, 60f), 16);
        ui.infoText.alignment = TextAlignmentOptions.TopLeft;
        return ui;
    }

    static Button CornerButton(Transform parent, string name, string label, Vector2 topLeft, Vector2 size, float fontSize)
    {
        var b = CreateButton(parent, name, label, Vector2.zero, size, fontSize);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = topLeft;
        return b;
    }

    static HoldButton HoldCornerButton(Transform parent, string name, string label, Vector2 center)
    {
        var b = CornerButton(parent, name, label, Vector2.zero, new Vector2(36f, 32f), 18);
        var rt = (RectTransform)b.transform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = center;
        return b.gameObject.AddComponent<HoldButton>();
    }

    static TextMeshProUGUI CreateCornerText(Transform parent, string name, string text, Vector2 topLeft, Vector2 size, float fontSize)
    {
        var tmp = CreateText(parent, name, text, Vector2.zero, size, fontSize);
        tmp.alignment = TextAlignmentOptions.TopLeft;
        var rt = tmp.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = topLeft;
        return tmp;
    }

    // ───────────────────────── 테스트용 메뉴 ─────────────────────────

    /// <summary>1단계 확인: 저장 → 다시 읽기 → 값 비교 → 삭제</summary>
    [MenuItem("GMD/Level Editor/Test Storage Roundtrip")]
    public static void TestStorageRoundtrip()
    {
        var level = new CustomLevel { id = LevelStorage.NewId(), name = "Roundtrip Test", bgmIndex = 1, StartSpeed = SpeedType.Triple };
        level.objects.Add(new PlacedObject(1, 50, 2, 0));
        level.objects.Add(new PlacedObject(2, 63, 3, 45));
        level.objects.Add(new PlacedObject(41, 81, 13, 0) { group = 7 });
        bool saved = LevelStorage.Save(level);
        var loaded = LevelStorage.Load(level.id);

        bool same = saved && loaded != null && loaded.name == level.name && loaded.bgmIndex == level.bgmIndex
                    && loaded.StartSpeed == level.StartSpeed && loaded.objects.Count == level.objects.Count;
        for (int i = 0; same && i < level.objects.Count; i++) same = loaded.objects[i].SameAs(level.objects[i]);

        LevelStorage.Delete(level.id);
        if (same) Debug.Log($"[LevelStorage] 왕복 테스트 통과: {LevelStorage.Folder}");
        else Debug.LogError("[LevelStorage] 왕복 테스트 실패: 다시 읽은 값이 다릅니다.");
    }

    /// <summary>2단계 확인용 샘플: 반칸 어긋난 가시와 45° 가시 포함</summary>
    [MenuItem("GMD/Level Editor/Create Sample Custom Level")]
    public static void CreateSampleLevel()
    {
        var level = new CustomLevel { id = LevelStorage.NewId(), name = "Sample Level" };
        void Cell(int id, int cx, int cy, int rot = 0, int dxUnits = 0, int dyUnits = 0)
        {
            var u = PlacedObject.CellCenterUnits(new Vector2Int(cx, cy));
            level.objects.Add(new PlacedObject(id, u.x + dxUnits, u.y + dyUnits, rot));
        }
        Cell(2, 12, 0);
        Cell(2, 22, 0, 0, 2);          // 반칸 오른쪽으로 어긋난 가시 (22.5칸 중앙 → 23.0)
        for (int i = 0; i < 4; i++) Cell(1, 32 + i, 0);
        Cell(2, 34, 1, 45);            // 블록 위 45° 가시
        Cell(1, 44, 0);
        Cell(1, 45, 0);
        Cell(1, 45, 1);
        Cell(2, 55, 0);
        Cell(2, 56, 0);
        LevelStorage.Save(level);
        Debug.Log($"[LevelEditorSetup] 샘플 레벨 저장: {LevelStorage.Folder}/{level.id}.json");
    }

    /// <summary>
    /// 물리 확인용 레벨: 카탈로그의 모든 오브젝트(ID 1~42)를 한 번씩 이상 지나가도록 배치합니다.
    /// 히트박스 표시를 켜고 플레이하면 포탈, 오브, 패드 판정(초록)과 발동을 차례로 확인할 수 있습니다.
    /// 손을 대지 않으면 패드, 포탈 구간을 통과하고, 오브는 누를 때만 발동합니다.
    /// 중력이 바뀌는 구간에는 천장(높이 4칸)을 깔아 두었습니다.
    /// </summary>
    [MenuItem("GMD/Level Editor/Create Physics Test Level")]
    public static void CreatePhysicsTestLevel()
    {
        // 다시 실행하면 같은 이름의 확인 레벨을 덮어씁니다.
        const string levelName = "Physics Test";
        var existing = LevelStorage.LoadAll().Find(l => l.name == levelName);
        var level = new CustomLevel { id = existing != null ? existing.id : LevelStorage.NewId(), name = levelName, StartSpeed = SpeedType.Normal };
        const int half = PlacedObject.UnitsPerCell / 2;

        // cx, cy = 칸 좌표 (바닥 윗면이 y 0). dy = 칸 중심에서 위아래로 옮길 단위 수 (1칸 = 4)
        void Put(int id, int cx, int cy, int rot = 0, int dy = 0, int group = 0)
        {
            var u = PlacedObject.CellCenterUnits(new Vector2Int(cx, cy));
            level.objects.Add(new PlacedObject(id, u.x, u.y + dy, rot) { group = group });
        }
        void Ceiling(int from, int to) { for (int x = from; x <= to; x++) Put(1, x, 4); }

        // 패드 (손대지 않아도 발동)
        Put(3, 10, 0);
        Put(4, 22, 0);
        Put(25, 34, 0);

        // 오브: 바닥에서 지나가며 누르면 발동
        Put(6, 50, 1);
        Put(7, 56, 1);
        Put(26, 64, 1);
        Put(28, 74, 1);

        // 속도 포탈 2x → 1x, 크기 포탈 미니 → 일반
        Put(13, 84, 1, 0, -half);
        Put(12, 100, 1, 0, -half);
        Put(22, 110, 1);
        Put(23, 120, 1);

        // 게임 모드 포탈
        Put(17, 130, 1);
        Put(18, 142, 1);
        Put(20, 154, 1);
        Put(19, 166, 1);
        level.objects[level.objects.Count - 1].freeFly = true;   // 웨이브는 자유 비행 (경계 없음) 예시
        Put(21, 178, 1);
        Put(30, 190, 1);
        Put(16, 202, 1);

        // 미러
        Put(35, 212, 1);
        Put(36, 224, 1);

        // 중력 구간 (천장 y 4): 노랑 포탈 → 천장 분홍 패드(180°) → 파랑 포탈 → 파랑 패드 → 초록 포탈 → 듀얼 → 스파이더
        Ceiling(234, 314);
        Put(10, 238, 1);
        Put(4, 244, 3, 180);
        Put(9, 252, 2);
        Put(5, 258, 0);
        Put(24, 266, 2);
        Put(37, 274, 1);
        Put(38, 284, 1);
        Put(29, 290, 1);
        Put(33, 294, 1);
        Put(16, 298, 1, 0, half);      // 중심 y 2: 바닥과 천장 어느 쪽에 있어도 닿음
        Put(34, 302, 0);
        Put(9, 308, 1, 0, half);

        // 텔레포트 포탈: 그룹 1 입구 → 가시밭 건너 출구
        Put(39, 320, 1, 0, 0, 1);
        for (int x = 324; x <= 332; x++) Put(2, x, 0);
        Put(40, 338, 1, 0, 0, 1);

        // 토글 오브 (그룹 2 블록을 끄고 켬), 텔레포트 오브 (그룹 3 출구)
        Put(41, 348, 1, 0, 0, 2);
        for (int x = 352; x <= 356; x++) Put(1, x, 5, 0, 0, 2);   // 점프로 닿지 않는 높이
        Put(42, 364, 1, 0, 0, 3);
        Put(40, 376, 1, 0, 0, 3);

        // 대시 오브 구간 (천장 y 4): 초록 대시(15°) → 분홍 대시(떼면 중력 반전) → 파랑 포탈
        Ceiling(384, 405);
        Put(31, 388, 1, 15);
        Put(32, 398, 1);
        Put(9, 403, 1, 0, half);

        // 초록, 파랑 오브 구간 (천장 y 8). 초록 오브는 중력을 뒤집고 원래 바닥 쪽으로 밀어내므로
        // 바닥에서 누르면 바닥에 부딪힙니다 (문서 그대로). 노랑 패드로 띄워 공중에서 누르게 배치했습니다.
        for (int x = 406; x <= 432; x++) Put(1, x, 8);
        Put(3, 410, 0);
        Put(27, 412, 4);               // 패드로 올라가는 길목 (누르면 천장으로)
        Put(8, 418, 7);                // 천장에 붙은 플레이어가 닿는 높이 (누르면 바닥으로)
        Put(9, 428, 1, 0, half);       // 바닥 쪽 플레이어용
        Put(9, 428, 6);                // 천장 쪽 플레이어용

        // 나머지 속도 포탈
        Put(11, 440, 1, 0, -half);
        Put(14, 450, 1, 0, -half);
        Put(15, 470, 1, 0, -half);
        Put(12, 500, 1, 0, -half);

        LevelStorage.Save(level);
        Debug.Log($"[LevelEditorSetup] 물리 확인 레벨 저장 ({level.objects.Count}개): {LevelStorage.Folder}/{level.id}.json");
    }

    // ───────────────────────── 도우미 ─────────────────────────

    static Transform CreateCanvas(string name, Vector2 reference, float match)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = reference;
        scaler.matchWidthOrHeight = match;
        go.AddComponent<GraphicRaycaster>();
        return go.transform;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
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

    static GameObject FindRoot(string name)
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go;
        throw new System.Exception($"씬에서 '{name}' 오브젝트를 찾을 수 없습니다.");
    }

    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            var found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    static Button FindButton(Transform parent, string name)
    {
        var t = FindDeep(parent, name);
        return t != null ? t.GetComponent<Button>() : null;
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

    static void SetAnchor(RectTransform rt, Vector2 anchor)
    {
        Vector2 pos = rt.anchoredPosition;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        Fill(rt, Vector2.zero, Vector2.one, new Vector2(inset, inset), new Vector2(-inset, -inset));
    }

    static void Fill(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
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
        var img = CreateImage(parent, name, EditorUIStyle.Normal, pos, size);
        img.sprite = uiSprite;
        img.type = Image.Type.Sliced;
        var button = img.gameObject.AddComponent<Button>();
        var text = CreateText(img.transform, "Label", label, Vector2.zero, Vector2.zero, fontSize);
        Stretch(text.rectTransform, 2f);
        text.color = TextDark;
        return button;
    }
}

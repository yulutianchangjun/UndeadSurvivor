using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;
using UndeadSurvivor.UI;
using UndeadSurvivor.Utilities;

/// <summary>
/// 阶段二一次性工程搭建脚本（在 Unity 菜单 Tools/Stage2/Setup Project 或批处理 -executeMethod Stage2Setup.Run 调用）。
/// 负责：修正素材导入设置 → 创建并分配 URP 2D 管线资产 → 生成 Tile 资产 → 生成 Game / MainMenu 场景与 Player 预制体。
/// 注意：本脚本只用于生成项目基础资产，不属于游戏运行时逻辑，后续阶段可继续扩展或保留。
/// </summary>
public static class Stage2Setup
{
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
    private const string RendererAssetPath = "Assets/Settings/URP_2D_Renderer.asset";
    private const string PipelineAssetPath = "Assets/Settings/URP_2D_Pipeline.asset";
    private const string SpriteLitMaterialPath = "Assets/Settings/Sprite_Lit.mat";

    private const string FarmerTexturePath = "Assets/Art/Characters/Farmer 1.png";
    private const string EnemyTexturePath = "Assets/Art/Enemies/Enemy 1.png";
    private const string PropsTexturePath = "Assets/Art/Weapons/Props.png";
    private const string UiTexturePath = "Assets/Art/UI/UI.png";
    private const string TilesTexturePath = "Assets/Art/Environment/Tiles.png";

    private const string PlayerAnimatorPath = "Assets/Animations/Player/Player.controller";

    // 地图：32 x 18 格，中心在原点，格子坐标 x∈[-16,15] y∈[-9,8]
    private const int MapMinX = -16;
    private const int MapMaxX = 15;
    private const int MapMinY = -9;
    private const int MapMaxY = 8;
    private static readonly Rect MapBounds = new Rect(-16f, -9f, 32f, 18f);

    [MenuItem("Tools/Stage2/Setup Project")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh();

            ConfigureSpriteSheets();
            SetupUrp();
            Material litMaterial = GetOrCreateSpriteLitMaterial();
            List<TileBase> tiles = CreateTileAssets();

            BuildGameScene(litMaterial, tiles);
            BuildMainMenuScene();

            ConfigureBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage2Setup] 阶段二工程搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage2Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 1. 素材导入设置
    // ------------------------------------------------------------------

    private static void ConfigureSpriteSheets()
    {
        ConfigureSpriteSheet(FarmerTexturePath, 16, SpriteAlignment.BottomCenter);
        ConfigureSpriteSheet(EnemyTexturePath, 16, SpriteAlignment.BottomCenter);
        ConfigureSpriteSheet(PropsTexturePath, 16, SpriteAlignment.Center);
        ConfigureSpriteSheet(UiTexturePath, 16, SpriteAlignment.Center);
        ConfigureSpriteSheet(TilesTexturePath, 18, SpriteAlignment.Center);
    }

    /// <summary>
    /// 修正像素素材导入设置：Point 过滤、关闭压缩、关闭 Mipmap、统一 PPU 与 Pivot 对齐。
    /// 不改动已有切片的矩形（保留美术原有分帧），只统一对齐与像素密度。
    /// </summary>
    private static void ConfigureSpriteSheet(string path, int pixelsPerUnit, SpriteAlignment alignment)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Stage2Setup] 找不到贴图：{path}");
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;

        SpriteMetaData[] spriteMetas = importer.spritesheet;
        if (spriteMetas != null)
        {
            Vector2 normalizedPivot = alignment == SpriteAlignment.BottomCenter
                ? new Vector2(0.5f, 0f)
                : new Vector2(0.5f, 0.5f);

            for (int i = 0; i < spriteMetas.Length; i++)
            {
                SpriteMetaData meta = spriteMetas[i];
                meta.alignment = (int)alignment;
                meta.pivot = normalizedPivot;
                spriteMetas[i] = meta;
            }

            importer.spritesheet = spriteMetas;
        }

        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------------
    // 2. URP 2D 管线
    // ------------------------------------------------------------------

    private static void SetupUrp()
    {
        Renderer2DData rendererData = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererAssetPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<Renderer2DData>();
            AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            ResourceReloader.ReloadAllNullIn(rendererData, UniversalRenderPipelineAsset.packagePath);
            EditorUtility.SetDirty(rendererData);
        }

        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, PipelineAssetPath);
        }

        GraphicsSettings.defaultRenderPipeline = pipeline;

        // 让所有质量等级都使用同一套 URP 管线，避免切画质后掉回内置管线
        int currentQuality = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = pipeline;
        }
        QualitySettings.SetQualityLevel(currentQuality, false);

        // 触发 URP 全局设置资产（UniversalRenderPipelineGlobalSettings）的创建（该 API 为 internal，使用反射调用）
        try
        {
            Type settingsType = typeof(UniversalRenderPipelineAsset).Assembly
                .GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
            MethodInfo ensureMethod = settingsType?.GetMethod(
                "Ensure",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            ensureMethod?.Invoke(null, new object[] { "Assets/Settings", true });
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Stage2Setup] 创建 URP GlobalSettings 失败（首次打开工程时 Unity 会自动补建）：{exception.Message}");
        }

        AssetDatabase.SaveAssets();
    }

    private static Material GetOrCreateSpriteLitMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(SpriteLitMaterialPath);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        if (shader == null)
        {
            Debug.LogError("[Stage2Setup] 找不到 Sprite-Lit-Default Shader，URP 可能尚未解析完成。");
            return null;
        }

        material = new Material(shader) { name = "Sprite_Lit" };
        AssetDatabase.CreateAsset(material, SpriteLitMaterialPath);
        return material;
    }

    // ------------------------------------------------------------------
    // 3. Tile 资产
    // ------------------------------------------------------------------

    private static List<TileBase> CreateTileAssets()
    {
        const string tileFolder = "Assets/Art/Tiles";
        if (!AssetDatabase.IsValidFolder(tileFolder))
        {
            AssetDatabase.CreateFolder("Assets/Art", "Tiles");
        }

        List<Sprite> sprites = LoadSprites(TilesTexturePath)
            .OrderBy(sprite => sprite.name, StringComparer.Ordinal)
            .ToList();

        var tiles = new List<TileBase>();
        for (int i = 0; i < sprites.Count; i++)
        {
            string assetPath = $"{tileFolder}/Grass_{i}.asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(assetPath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprites[i];
                tile.color = Color.white;
                tile.colliderType = Tile.ColliderType.None;
                AssetDatabase.CreateAsset(tile, assetPath);
            }

            tiles.Add(tile);
        }

        return tiles;
    }

    // ------------------------------------------------------------------
    // 4. Game 场景
    // ------------------------------------------------------------------

    private static void BuildGameScene(Material litMaterial, List<TileBase> tiles)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // --- GameManager（唯一全局流程管理者） ---
        var managerGo = new GameObject("GameManager");
        var gameManager = managerGo.AddComponent<GameManager>();

        // --- 相机 ---
        GameObject cameraGo = CreateMainCamera(new Color(0.06f, 0.11f, 0.08f, 1f), 5.5f);

        // --- 2D 全局光 ---
        CreateGlobalLight2D();

        // --- 地图：Grid + Tilemap ---
        var gridGo = new GameObject("Grid");
        gridGo.AddComponent<Grid>();

        var groundGo = new GameObject("Ground");
        groundGo.transform.SetParent(gridGo.transform, false);
        var tilemap = groundGo.AddComponent<Tilemap>();
        var tilemapRenderer = groundGo.AddComponent<TilemapRenderer>();
        tilemapRenderer.sharedMaterial = litMaterial;
        tilemapRenderer.sortingOrder = 0;

        FillGroundTilemap(tilemap, tiles);

        // --- 地图边界碰撞 ---
        var boundsGo = new GameObject("MapBounds");
        CreateBoxCollider(boundsGo, new Vector2(-16.5f, 0f), new Vector2(1f, 20f)); // 左墙
        CreateBoxCollider(boundsGo, new Vector2(16.5f, 0f), new Vector2(1f, 20f));  // 右墙
        CreateBoxCollider(boundsGo, new Vector2(0f, 9.5f), new Vector2(34f, 1f));   // 上墙
        CreateBoxCollider(boundsGo, new Vector2(0f, -9.5f), new Vector2(34f, 1f));  // 下墙

        // --- 玩家 ---
        GameObject playerGo = CreatePlayer(litMaterial, gameManager);

        // 相机跟随
        var follow = cameraGo.AddComponent<CameraFollow>();
        SetObjectReference(follow, "target", playerGo.transform);
        SetVector2(follow, "offset", Vector2.zero);
        SetRect(follow, "bounds", MapBounds);

        // 调试 HUD（阶段七删除）
        var debugHud = managerGo.AddComponent<DebugHud>();
        SetObjectReference(debugHud, "gameManager", gameManager);
        SetObjectReference(debugHud, "playerHealth", playerGo.GetComponent<CharacterHealth>());

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
    }

    private static GameObject CreatePlayer(Material litMaterial, GameManager gameManager)
    {
        var playerGo = new GameObject("Player");
        playerGo.tag = "Player";
        playerGo.transform.position = Vector3.zero;

        var spriteRenderer = playerGo.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = LoadSprite(FarmerTexturePath, "Farmer 1_0");
        spriteRenderer.sharedMaterial = litMaterial;
        spriteRenderer.sortingOrder = 10;

        var animator = playerGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerAnimatorPath);
        animator.applyRootMotion = false;

        var body = playerGo.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var collider = playerGo.AddComponent<CapsuleCollider2D>();
        collider.direction = CapsuleDirection2D.Vertical;
        collider.size = new Vector2(0.55f, 0.6f);
        collider.offset = new Vector2(0f, 0.32f);

        var inputReader = playerGo.AddComponent<PlayerInputReader>();

        var health = playerGo.AddComponent<CharacterHealth>();
        SetInt(health, "maxHealth", 100);

        var stateController = playerGo.AddComponent<CharacterStateController>();
        SetObjectReference(stateController, "health", health);

        var animation = playerGo.AddComponent<CharacterAnimation>();
        SetObjectReference(animation, "animator", animator);
        SetObjectReference(animation, "spriteRenderer", spriteRenderer);

        var controller = playerGo.AddComponent<PlayerController>();
        SetObjectReference(controller, "input", inputReader);
        SetObjectReference(controller, "health", health);
        SetObjectReference(controller, "stateController", stateController);
        SetObjectReference(controller, "characterAnimation", animation);
        SetObjectReference(controller, "gameManager", gameManager);
        SetFloat(controller, "moveSpeed", 4.5f);

        // 阶段二临时受伤测试探针（阶段三接入敌人后移除）
        var damageProbe = playerGo.AddComponent<DevDamageProbe>();
        SetObjectReference(damageProbe, "target", health);

        PrefabUtility.SaveAsPrefabAssetAndConnect(playerGo, PlayerPrefabPath, InteractionMode.AutomatedAction);
        return playerGo;
    }

    private static void FillGroundTilemap(Tilemap tilemap, List<TileBase> tiles)
    {
        if (tiles.Count == 0)
        {
            return;
        }

        // 用固定种子保证每次生成的地图一致，便于测试与截图对比
        var random = new System.Random(20261227);
        int plainCount = Mathf.Min(3, tiles.Count);
        int decorationStart = plainCount;

        for (int x = MapMinX; x <= MapMaxX; x++)
        {
            for (int y = MapMinY; y <= MapMaxY; y++)
            {
                TileBase tile = tiles[random.Next(0, plainCount)];

                bool nearCenter = Mathf.Abs(x) <= 2 && Mathf.Abs(y) <= 2 && tiles.Count > decorationStart;
                if (!nearCenter && tiles.Count > decorationStart && random.NextDouble() < 0.08)
                {
                    int decorationIndex = random.Next(decorationStart, tiles.Count);
                    tile = tiles[decorationIndex];
                }

                tilemap.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }
    }

    // ------------------------------------------------------------------
    // 5. MainMenu 场景
    // ------------------------------------------------------------------

    private static void BuildMainMenuScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateMainCamera(new Color(0.05f, 0.09f, 0.07f, 1f), 5f);
        CreateGlobalLight2D();

        // EventSystem（旧 Input 的 StandaloneInputModule，保证 Button 可点击）
        var eventSystemGo = new GameObject("EventSystem");
        eventSystemGo.AddComponent<EventSystem>();
        eventSystemGo.AddComponent<StandaloneInputModule>();

        // Canvas
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 标题两行拼合（素材 UI_20 = UNDEAD，UI_21 = SURVIVOR）
        Sprite titleTop = LoadSprite(UiTexturePath, "UI_20");
        Sprite titleBottom = LoadSprite(UiTexturePath, "UI_21");

        if (titleTop != null)
        {
            CreateImage(canvasGo.transform, "TitleUndead", titleTop, new Vector2(0f, 170f), 6f);
        }

        if (titleBottom != null)
        {
            CreateImage(canvasGo.transform, "TitleSurvivor", titleBottom, new Vector2(0f, 85f), 6f);
        }

        // 按钮
        Font font = GetBuiltinFont();
        Button startButton = CreateButton(canvasGo.transform, "StartButton", "开始游戏", new Vector2(0f, -110f), new Vector2(360f, 84f), font);
        Button quitButton = CreateButton(canvasGo.transform, "QuitButton", "退出游戏", new Vector2(0f, -220f), new Vector2(360f, 84f), font);

        // 底部提示
        CreateLabel(canvasGo.transform, "Footer", "WASD 移动 · Esc 暂停 · 阶段二：角色基础可运行", 22, new Vector2(0f, -460f), new Vector2(1200f, 40f), new Color(1f, 1f, 1f, 0.55f), font);

        var controllerGo = new GameObject("MainMenuController");
        var menuController = controllerGo.AddComponent<MainMenuController>();
        SetObjectReference(menuController, "startButton", startButton);
        SetObjectReference(menuController, "quitButton", quitButton);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, MainMenuScenePath);
    }

    private static Font GetBuiltinFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            Debug.LogWarning("[Stage2Setup] 无法加载内置字体 LegacyRuntime.ttf，按钮文字可能不显示。");
        }

        return font;
    }

    private static Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 anchoredPosition, float scale)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sprite != null ? sprite.rect.size : new Vector2(200f, 200f);
        rect.localScale = new Vector3(scale, scale, 1f);

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPosition, Vector2 size, Font font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.color = new Color(0.16f, 0.34f, 0.25f, 0.96f);

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        button.colors = colors;

        Text text = CreateLabel(go.transform, "Label", label, 38, Vector2.zero, size, Color.white, font);
        text.raycastTarget = false;

        return button;
    }

    private static Text CreateLabel(Transform parent, string name, string content, int fontSize, Vector2 anchoredPosition, Vector2 size, Color color, Font font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        var text = go.GetComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    // ------------------------------------------------------------------
    // 6. 通用场景元素
    // ------------------------------------------------------------------

    private static GameObject CreateMainCamera(Color backgroundColor, float orthographicSize)
    {
        var cameraGo = new GameObject("Main Camera");
        cameraGo.tag = "MainCamera";
        cameraGo.transform.position = new Vector3(0f, 0f, -10f);

        var camera = cameraGo.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = orthographicSize;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = backgroundColor;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;

        cameraGo.AddComponent<AudioListener>();

        var cameraData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = false;

        return cameraGo;
    }

    private static void CreateGlobalLight2D()
    {
        var lightGo = new GameObject("Global Light 2D");
        var light2D = lightGo.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.color = Color.white;
        light2D.intensity = 1f;
    }

    private static void CreateBoxCollider(GameObject go, Vector2 offset, Vector2 size)
    {
        var collider = go.AddComponent<BoxCollider2D>();
        collider.offset = offset;
        collider.size = size;
    }

    private static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainMenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true)
        };
    }

    // ------------------------------------------------------------------
    // 7. 资源辅助
    // ------------------------------------------------------------------

    private static Sprite LoadSprite(string texturePath, string spriteName)
    {
        Sprite sprite = LoadSprites(texturePath).FirstOrDefault(item => item.name == spriteName);
        if (sprite == null)
        {
            Debug.LogWarning($"[Stage2Setup] 在 {texturePath} 中找不到 Sprite：{spriteName}");
        }

        return sprite;
    }

    private static List<Sprite> LoadSprites(string texturePath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToList();
    }

    // ------------------------------------------------------------------
    // 8. 私有序列化字段设置辅助（避免为搭建脚本在运行时代码里开后门属性）
    // ------------------------------------------------------------------

    private static SerializedProperty Find(object target, string fieldName)
    {
        var serialized = new SerializedObject((UnityEngine.Object)target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage2Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
        }

        return property;
    }

    private static void SetObjectReference(object target, string fieldName, UnityEngine.Object value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null)
        {
            return;
        }

        property.objectReferenceValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetInt(object target, string fieldName, int value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null)
        {
            return;
        }

        property.intValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(object target, string fieldName, float value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null)
        {
            return;
        }

        property.floatValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetVector2(object target, string fieldName, Vector2 value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null)
        {
            return;
        }

        property.vector2Value = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetRect(object target, string fieldName, Rect value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null)
        {
            return;
        }

        property.rectValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
}

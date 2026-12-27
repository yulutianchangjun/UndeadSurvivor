using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Treasure;
using UndeadSurvivor.UI;
using UndeadSurvivor.Upgrades;
using UndeadSurvivor.Waves;

/// <summary>
/// 阶段七一次性搭建脚本（Unity 菜单 Tools/Stage7/Setup Project 或批处理 -executeMethod Stage7Setup.Run）。
/// 负责：生成 UI 预制体（UpgradeCard / ShopItemRow）→ 在 Game 场景重建完整 UGUI（HUD、升级、商店、宝箱奖励、暂停、结束面板、提示条）
/// → 挂载 UIManager 并完成全部数据接线 → 清理已删除的临时调试 UI 的 Missing Script。
/// 可重复执行（幂等：每次重建 GameCanvas 与 UIManager，不影响场景中其它对象）。
/// </summary>
public static class Stage7Setup
{
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    private const string UpgradeCardPrefabPath = "Assets/Prefabs/UI/UpgradeCard.prefab";
    private const string ShopRowPrefabPath = "Assets/Prefabs/UI/ShopItemRow.prefab";

    private static readonly Color PanelBackground = new Color(0.06f, 0.11f, 0.09f, 0.97f);
    private static readonly Color RowBackground = new Color(0.1f, 0.17f, 0.13f, 0.96f);
    private static readonly Color CardBackground = new Color(0.12f, 0.22f, 0.17f, 1f);
    private static readonly Color ButtonBackground = new Color(0.16f, 0.34f, 0.25f, 1f);
    private static readonly Color ButtonDangerBackground = new Color(0.36f, 0.16f, 0.14f, 1f);
    private static readonly Color TextMain = Color.white;
    private static readonly Color TextDim = new Color(0.82f, 0.9f, 0.85f, 1f);
    private static readonly Color TextGold = new Color(1f, 0.88f, 0.45f, 1f);
    private static readonly Color DimBackground = new Color(0f, 0f, 0f, 0.62f);
    private static readonly Color GameOverDim = new Color(0f, 0f, 0f, 0.78f);

    [MenuItem("Tools/Stage7/Setup Project")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh();

            Canvas canvas = BuildGameUi();
            if (canvas == null)
            {
                throw new InvalidOperationException("UI 构建失败。");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage7Setup] 阶段七搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage7Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 主流程
    // ------------------------------------------------------------------

    private static Canvas BuildGameUi()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // 清理历史临时组件（DebugHud / DebugStage5Overlay / DebugStage6Overlay 脚本已删除）
        foreach (Transform transform in scene.GetRootGameObjects()
                     .SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(transform.gameObject);
        }

        // UI 交互需要 EventSystem（旧 Input 的 StandaloneInputModule）
        if (GameObject.Find("EventSystem") == null)
        {
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<StandaloneInputModule>();
        }

        // 重复执行时先移除旧 UI
        GameObject oldCanvas = GameObject.Find("GameCanvas");
        if (oldCanvas != null) UnityEngine.Object.DestroyImmediate(oldCanvas);
        GameObject oldUiManager = GameObject.Find("UIManager");
        if (oldUiManager != null) UnityEngine.Object.DestroyImmediate(oldUiManager);

        UpgradeCardView cardPrefab = EnsureUpgradeCardPrefab();
        ShopItemRowView rowPrefab = EnsureShopRowPrefab();

        // 场景引用
        var gameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        var player = GameObject.Find("Player");
        var waveManager = GameObject.Find("WaveManager").GetComponent<WaveManager>();
        var shopManager = GameObject.Find("ShopManager").GetComponent<ShopManager>();
        var treasureManager = GameObject.Find("TreasureManager").GetComponent<TreasureManager>();

        // --- Canvas ---
        var canvasGo = new GameObject("GameCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // Expand：按宽/高中更紧的一边缩放，保证任意窗口比例（最大化、超宽屏、拖拽改变大小）下
        // 虚拟画布在宽高两个方向都不小于 1920×1080，靠边/居中的面板都不会被裁切。
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform canvasRect = (RectTransform)canvasGo.transform;

        // --- HUD ---
        HudView hud = BuildHud(canvasRect, gameManager, waveManager, player, out Button shopButton);

        // --- 面板 ---
        GameObject levelUpRoot = BuildLevelUpPanel(canvasRect, player.GetComponent<UpgradeManager>(), cardPrefab);
        ShopPanel shopPanel = BuildShopPanel(canvasRect, shopManager, gameManager, rowPrefab, out GameObject shopRoot);
        GameObject treasureRoot = BuildTreasurePanel(canvasRect, treasureManager);
        GameObject pauseRoot = BuildPausePanel(canvasRect, gameManager);
        GameObject gameOverRoot = BuildGameOverPanel(canvasRect, gameManager, waveManager);

        // --- Toast（最后加入，绘制在面板之上） ---
        Text toastText = CreateText(canvasRect, "ToastText", string.Empty, 29, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1500f, 46f), TextMain, bold: true);
        var outline = toastText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.6f, -1.6f);

        // --- UIManager ---
        var uiManagerGo = new GameObject("UIManager");
        var uiManager = uiManagerGo.AddComponent<UIManager>();
        var serialized = new SerializedObject(uiManager);
        serialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        serialized.FindProperty("hud").objectReferenceValue = hud;
        serialized.FindProperty("shopManager").objectReferenceValue = shopManager;
        serialized.FindProperty("waveManager").objectReferenceValue = waveManager;
        serialized.FindProperty("levelUpPanel").objectReferenceValue = levelUpRoot;
        serialized.FindProperty("shopPanel").objectReferenceValue = shopRoot;
        serialized.FindProperty("treasurePanel").objectReferenceValue = treasureRoot;
        serialized.FindProperty("pausePanel").objectReferenceValue = pauseRoot;
        serialized.FindProperty("gameOverPanel").objectReferenceValue = gameOverRoot;
        serialized.FindProperty("toastText").objectReferenceValue = toastText;
        serialized.FindProperty("shopKey").intValue = (int)KeyCode.B;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
        return canvas;
    }

    // ------------------------------------------------------------------
    // HUD
    // ------------------------------------------------------------------

    private static HudView BuildHud(RectTransform canvasRect, GameManager gameManager, WaveManager waveManager, GameObject player, out Button shopButton)
    {
        RectTransform hudRoot = CreateStretch(canvasRect, "HUD");
        var hud = hudRoot.gameObject.AddComponent<HudView>();

        // 左上状态面板
        RectTransform statusPanel = CreateRect(hudRoot, "StatusPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(440f, 170f));
        AddImage(statusPanel, new Color(0f, 0f, 0f, 0.38f), raycastTarget: false);

        // 生命条
        RectTransform hpBg = CreateRect(statusPanel, "HpBar", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(404f, 32f));
        AddImage(hpBg, new Color(0.16f, 0.07f, 0.07f, 0.95f), raycastTarget: false);
        RectTransform hpFill = CreateFill(hpBg, "Fill", new Color(0.78f, 0.25f, 0.25f, 1f));
        Text hpText = CreateText(hpBg, "HpText", "生命 100/100", 22, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextMain, bold: true);
        var hpBar = hpBg.gameObject.AddComponent<UIFillBar>();
        SetObjectReference(hpBar, "fill", hpFill);

        // 经验条
        RectTransform expBg = CreateRect(statusPanel, "ExpBar", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -54f), new Vector2(404f, 28f));
        AddImage(expBg, new Color(0.14f, 0.11f, 0.05f, 0.95f), raycastTarget: false);
        RectTransform expFill = CreateFill(expBg, "Fill", new Color(0.95f, 0.78f, 0.25f, 1f));
        Text expText = CreateText(expBg, "ExpText", "Lv 1   经验 0/20", 20, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextMain, bold: true);
        var expBar = expBg.gameObject.AddComponent<UIFillBar>();
        SetObjectReference(expBar, "fill", expFill);

        // 金币
        Text coinsText = CreateText(statusPanel, "CoinsText", "金币: 0", 29, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -88f), new Vector2(400f, 38f), TextGold, bold: true);

        // 顶部居中：波次信息
        Text waveText = CreateText(hudRoot, "WaveText", "准备迎战…", 32, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1000f, 44f), TextMain, bold: true);

        // 休整期商店按钮（仅 Resting 显示）
        shopButton = CreateButton(hudRoot, "ShopButton", "打开商店 [B]", 26,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(300f, 54f),
            ButtonBackground, out _);
        shopButton.gameObject.SetActive(false);

        // 右上：武器与弹药
        Text weaponText = CreateText(hudRoot, "WeaponText", "未装备武器", 28, TextAnchor.MiddleRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(620f, 110f), TextMain, bold: true);

        // 左下：操作提示
        CreateText(hudRoot, "HintText", "WASD 移动 · 鼠标瞄准 / 左键射击 · 右键/F 近战 · 双击方向键冲刺(无敌) · R 换弹 · Q / 1-3 切枪 · B 商店（休整） · F11 全屏 · Esc 暂停", 20, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 18f), new Vector2(1840f, 34f), new Color(1f, 1f, 1f, 0.62f));

        var serialized = new SerializedObject(hud);
        serialized.FindProperty("health").objectReferenceValue = player.GetComponent<CharacterHealth>();
        serialized.FindProperty("experience").objectReferenceValue = player.GetComponent<ExperienceManager>();
        serialized.FindProperty("wallet").objectReferenceValue = player.GetComponent<Wallet>();
        serialized.FindProperty("weaponInventory").objectReferenceValue = player.GetComponent<WeaponInventory>();
        serialized.FindProperty("waveManager").objectReferenceValue = waveManager;
        serialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        serialized.FindProperty("healthBar").objectReferenceValue = hpBar;
        serialized.FindProperty("healthText").objectReferenceValue = hpText;
        serialized.FindProperty("experienceBar").objectReferenceValue = expBar;
        serialized.FindProperty("experienceText").objectReferenceValue = expText;
        serialized.FindProperty("coinsText").objectReferenceValue = coinsText;
        serialized.FindProperty("waveText").objectReferenceValue = waveText;
        serialized.FindProperty("weaponText").objectReferenceValue = weaponText;
        serialized.FindProperty("shopButton").objectReferenceValue = shopButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        return hud;
    }

    // ------------------------------------------------------------------
    // 升级面板
    // ------------------------------------------------------------------

    private static GameObject BuildLevelUpPanel(RectTransform canvasRect, UpgradeManager upgradeManager, UpgradeCardView cardPrefab)
    {
        RectTransform root = CreateDimRoot(canvasRect, "LevelUpPanel", DimBackground);
        var panel = root.gameObject.AddComponent<LevelUpPanel>();

        RectTransform card = CreateCard(root, "Card", new Vector2(1180f, 560f), PanelBackground);
        CreateText(card, "Title", "升级！选择一个增幅", 44, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1000f, 58f), TextMain, bold: true);
        CreateText(card, "Subtitle", "选择一项增幅立即生效，随后恢复游戏", 24, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -94f), new Vector2(1000f, 34f), TextDim);

        RectTransform container = CreateRect(card, "CardContainer", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(1120f, 400f));

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("upgradeManager").objectReferenceValue = upgradeManager;
        serialized.FindProperty("cardContainer").objectReferenceValue = container;
        serialized.FindProperty("cardPrefab").objectReferenceValue = cardPrefab;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    // ------------------------------------------------------------------
    // 商店面板
    // ------------------------------------------------------------------

    private static ShopPanel BuildShopPanel(RectTransform canvasRect, ShopManager shopManager, GameManager gameManager, ShopItemRowView rowPrefab, out GameObject rootObject)
    {
        RectTransform root = CreateDimRoot(canvasRect, "ShopPanel", DimBackground);
        var panel = root.gameObject.AddComponent<ShopPanel>();
        rootObject = root.gameObject;

        RectTransform card = CreateCard(root, "Card", new Vector2(1080f, 730f), PanelBackground);
        CreateText(card, "Title", "商店", 42, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -26f), new Vector2(300f, 54f), TextMain, bold: true);
        Text coinsText = CreateText(card, "CoinsText", "金币: 0", 29, TextAnchor.MiddleRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-226f, -34f), new Vector2(320f, 42f), TextGold, bold: true);
        Button closeButton = CreateButton(card, "CloseButton", "关闭 [B]", 24,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(184f, 52f), ButtonBackground, out _);
        CreateText(card, "Info", "结算顺序：条件检查 → 扣除金币 → 应用商品效果；失败不扣款。", 21, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -84f), new Vector2(900f, 30f), TextDim);

        RectTransform rowContainer = CreateRect(card, "RowContainer", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(1012f, 500f));

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("shopManager").objectReferenceValue = shopManager;
        serialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        serialized.FindProperty("coinsText").objectReferenceValue = coinsText;
        serialized.FindProperty("rowContainer").objectReferenceValue = rowContainer;
        serialized.FindProperty("rowPrefab").objectReferenceValue = rowPrefab;
        serialized.FindProperty("closeButton").objectReferenceValue = closeButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        return panel;
    }

    // ------------------------------------------------------------------
    // 宝箱奖励面板
    // ------------------------------------------------------------------

    private static GameObject BuildTreasurePanel(RectTransform canvasRect, TreasureManager treasureManager)
    {
        RectTransform root = CreateDimRoot(canvasRect, "TreasurePanel", DimBackground);
        var panel = root.gameObject.AddComponent<TreasurePanel>();

        RectTransform card = CreateCard(root, "Card", new Vector2(800f, 480f), PanelBackground);
        Text title = CreateText(card, "Title", "宝箱奖励！", 42, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(720f, 56f), TextGold, bold: true);
        Text description = CreateText(card, "DescriptionText", string.Empty, 27, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(720f, 250f), TextMain);
        Text hint = CreateText(card, "HintText", string.Empty, 21, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(720f, 50f), TextDim);
        Button claimButton = CreateButton(card, "ClaimButton", "领取奖励", 30,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(300f, 62f), ButtonBackground, out _);

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("treasureManager").objectReferenceValue = treasureManager;
        serialized.FindProperty("titleText").objectReferenceValue = title;
        serialized.FindProperty("descriptionText").objectReferenceValue = description;
        serialized.FindProperty("hintText").objectReferenceValue = hint;
        serialized.FindProperty("claimButton").objectReferenceValue = claimButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    // ------------------------------------------------------------------
    // 暂停面板
    // ------------------------------------------------------------------

    private static GameObject BuildPausePanel(RectTransform canvasRect, GameManager gameManager)
    {
        RectTransform root = CreateDimRoot(canvasRect, "PausePanel", DimBackground);
        var panel = root.gameObject.AddComponent<PausePanel>();

        RectTransform card = CreateCard(root, "Card", new Vector2(560f, 400f), PanelBackground);
        CreateText(card, "Title", "已暂停", 48, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(500f, 62f), TextMain, bold: true);
        CreateText(card, "Hint", "按 Esc 或点击下方按钮继续游戏 · F11 切换全屏", 23, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(500f, 32f), TextDim);

        Button resumeButton = CreateButton(card, "ResumeButton", "继续游戏", 30,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(360f, 62f), ButtonBackground, out _);
        Button mainMenuButton = CreateButton(card, "MainMenuButton", "返回主菜单", 30,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(360f, 62f), ButtonDangerBackground, out _);

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        serialized.FindProperty("resumeButton").objectReferenceValue = resumeButton;
        serialized.FindProperty("mainMenuButton").objectReferenceValue = mainMenuButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    // ------------------------------------------------------------------
    // 游戏结束面板
    // ------------------------------------------------------------------

    private static GameObject BuildGameOverPanel(RectTransform canvasRect, GameManager gameManager, WaveManager waveManager)
    {
        RectTransform root = CreateDimRoot(canvasRect, "GameOverPanel", GameOverDim);
        var panel = root.gameObject.AddComponent<GameOverPanel>();

        RectTransform card = CreateCard(root, "Card", new Vector2(680f, 440f), PanelBackground);
        Text title = CreateText(card, "Title", "游戏结束", 52, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(600f, 68f), new Color(1f, 0.75f, 0.7f, 1f), bold: true);
        Text summary = CreateText(card, "SummaryText", "你坚持到了第 1 波", 32, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(600f, 44f), TextMain, bold: true);
        Button restartButton = CreateButton(card, "RestartButton", "重新开始", 30,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(360f, 60f), ButtonBackground, out _);
        Button mainMenuButton = CreateButton(card, "MainMenuButton", "返回主菜单", 30,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(360f, 60f), ButtonDangerBackground, out _);

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        serialized.FindProperty("waveManager").objectReferenceValue = waveManager;
        serialized.FindProperty("titleText").objectReferenceValue = title;
        serialized.FindProperty("summaryText").objectReferenceValue = summary;
        serialized.FindProperty("restartButton").objectReferenceValue = restartButton;
        serialized.FindProperty("mainMenuButton").objectReferenceValue = mainMenuButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    // ------------------------------------------------------------------
    // UI 预制体
    // ------------------------------------------------------------------

    private static UpgradeCardView EnsureUpgradeCardPrefab()
    {
        EnsureFolder("Assets/Prefabs/UI");

        var root = new GameObject("UpgradeCard", typeof(RectTransform));
        var rt = (RectTransform)root.transform;
        rt.sizeDelta = new Vector2(340f, 380f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        var image = root.AddComponent<Image>();
        image.color = CardBackground;
        image.raycastTarget = true;

        var button = root.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        button.colors = colors;

        Text nameText = CreateText(rt, "NameText", "增幅名称", 31, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(310f, 54f), TextMain, bold: true);
        Text descriptionText = CreateText(rt, "DescriptionText", "增幅描述", 24, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(300f, 190f), TextDim);
        Text stackText = CreateText(rt, "StackText", "已叠加 0/5 层", 22, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 36f), TextGold);
        CreateText(rt, "HintText", "点击选择", 20, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(300f, 28f), new Color(1f, 1f, 1f, 0.55f));

        var view = root.AddComponent<UpgradeCardView>();
        var serialized = new SerializedObject(view);
        serialized.FindProperty("button").objectReferenceValue = button;
        serialized.FindProperty("nameText").objectReferenceValue = nameText;
        serialized.FindProperty("descriptionText").objectReferenceValue = descriptionText;
        serialized.FindProperty("stackText").objectReferenceValue = stackText;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, UpgradeCardPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return AssetDatabase.LoadAssetAtPath<UpgradeCardView>(UpgradeCardPrefabPath);
    }

    private static ShopItemRowView EnsureShopRowPrefab()
    {
        EnsureFolder("Assets/Prefabs/UI");

        var root = new GameObject("ShopItemRow", typeof(RectTransform));
        var rt = (RectTransform)root.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 84f);

        var image = root.AddComponent<Image>();
        image.color = RowBackground;
        image.raycastTarget = false;

        Text infoText = CreateText(rt, "InfoText", "商品信息", 23, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-95f, 0f), new Vector2(-230f, -8f), TextMain);
        Button buyButton = CreateButton(rt, "BuyButton", "购买", 24,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(170f, 54f), ButtonBackground, out Text buttonText);

        var view = root.AddComponent<ShopItemRowView>();
        var serialized = new SerializedObject(view);
        serialized.FindProperty("infoText").objectReferenceValue = infoText;
        serialized.FindProperty("buttonText").objectReferenceValue = buttonText;
        serialized.FindProperty("buyButton").objectReferenceValue = buyButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, ShopRowPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return AssetDatabase.LoadAssetAtPath<ShopItemRowView>(ShopRowPrefabPath);
    }

    // ------------------------------------------------------------------
    // 基础绘制辅助
    // ------------------------------------------------------------------

    private static Font GetFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            Debug.LogWarning("[Stage7Setup] 无法加载内置字体 LegacyRuntime.ttf，文本可能不显示。");
        }

        return font;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = sizeDelta;
        return rt;
    }

    private static RectTransform CreateStretch(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    private static Image AddImage(RectTransform rt, Color color, bool raycastTarget)
    {
        var image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static RectTransform CreateFill(RectTransform parent, string name, Color color)
    {
        RectTransform fill = CreateRect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        AddImage(fill, color, raycastTarget: false);
        return fill;
    }

    private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, Color color, bool bold = false)
    {
        RectTransform rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);
        var text = rt.gameObject.AddComponent<Text>();
        text.font = GetFont();
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        return text;
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, Color background, out Text labelText)
    {
        RectTransform rt = CreateRect(parent, name, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);
        Image image = AddImage(rt, background, raycastTarget: true);

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        button.colors = colors;

        labelText = CreateText(rt, "Label", label, fontSize, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, bold: true);
        return button;
    }

    private static RectTransform CreateDimRoot(Transform parent, string name, Color dimColor)
    {
        RectTransform root = CreateStretch(parent, name);
        AddImage(root, dimColor, raycastTarget: true);
        return root;
    }

    private static RectTransform CreateCard(Transform parent, string name, Vector2 size, Color background)
    {
        RectTransform card = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        AddImage(card, background, raycastTarget: true);
        return card;
    }

    // ------------------------------------------------------------------
    // 资源辅助
    // ------------------------------------------------------------------

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        string folderName = Path.GetFileName(path);

        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }

        AssetDatabase.CreateFolder(parent, folderName);
    }

    private static void SetObjectReference(object target, string fieldName, UnityEngine.Object value)
    {
        var serialized = new SerializedObject((UnityEngine.Object)target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage7Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}

using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Spawning;
using UndeadSurvivor.Treasure;
using UndeadSurvivor.UI;
using UndeadSurvivor.Utilities;
using UndeadSurvivor.Waves;

/// <summary>
/// 阶段九（体验优化：窗口自适应 + 音效）一次性搭建脚本：
/// 菜单 Tools/Stage9/Setup Audio & Window 或批处理 -executeMethod Stage9Setup.Run。
/// 负责：
/// 1. 依据 Assets/Audio/*.wav 生成/更新 AudioLibrary.asset（SfxId → AudioClip + 条目音量）；
/// 2. 为三把武器资产写入 fireSfx 开火音效；
/// 3. Game 场景：添加 AudioManager、GameSfxListener（接线玩家/波次/商店/宝箱等事件源）、在 GameManager 上挂 WindowModeController；
/// 4. MainMenu 场景：添加 AudioManager、WindowModeController，更新底部操作提示文案；
/// 5. 两场景 Canvas 统一为 ScaleWithScreenSize(1920×1080) + ScreenMatchMode.Expand（任意窗口比例自适应）；
/// 6. 确保两个场景的主相机带 AudioListener。
/// 可重复执行（幂等）。执行顺序：先跑 Stage7Setup 重建正式 UI，再跑本脚本；若重跑 Stage7/Stage2 后，请再次运行本脚本。
/// </summary>
public static class Stage9Setup
{
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string AudioFolder = "Assets/Audio";
    private const string LibraryFolder = "Assets/ScriptableObjects/Audio";
    private const string LibraryPath = LibraryFolder + "/AudioLibrary.asset";
    private const string FooterHint = "左键射击 · 右键/F 近战 · 双击方向键无敌冲刺 · R 换弹 · Q/1-3 切枪 · B 商店 · F11 全屏 · Esc 暂停";

    /// <summary>SfxId → 音频文件（不含扩展名）/ 单条音量。</summary>
    private static readonly (SfxId id, string file, float volume)[] SfxTable =
    {
        (SfxId.PistolShot, "sfx_pistol", 0.85f),
        (SfxId.RifleShot, "sfx_rifle", 0.75f),
        (SfxId.ShotgunShot, "sfx_shotgun", 0.9f),
        (SfxId.Reload, "sfx_reload", 0.8f),
        (SfxId.DryFire, "sfx_dryfire", 0.7f),
        (SfxId.HitEnemy, "sfx_hit_enemy", 0.65f),
        (SfxId.EnemyDie, "sfx_enemy_die", 0.8f),
        (SfxId.PlayerHurt, "sfx_player_hurt", 0.95f),
        (SfxId.PlayerDie, "sfx_player_die", 1f),
        (SfxId.Coin, "sfx_coin", 0.6f),
        (SfxId.Experience, "sfx_experience", 0.5f),
        (SfxId.AmmoPickup, "sfx_ammo_pickup", 0.7f),
        (SfxId.LevelUp, "sfx_levelup", 0.9f),
        (SfxId.Purchase, "sfx_purchase", 0.85f),
        (SfxId.PurchaseFail, "sfx_purchase_fail", 0.8f),
        (SfxId.WaveStart, "sfx_wave_start", 0.85f),
        (SfxId.WaveComplete, "sfx_wave_clear", 0.85f),
        (SfxId.TreasureDrop, "sfx_treasure_drop", 0.85f),
        (SfxId.TreasureOpen, "sfx_treasure_open", 0.9f),
        (SfxId.UiClick, "sfx_ui_click", 0.55f),
        (SfxId.Dash, "sfx_dash", 0.8f),
        (SfxId.MeleeSwing, "sfx_melee_swing", 0.75f),
        (SfxId.MeleeHit, "sfx_melee_hit", 0.85f),
        (SfxId.Heal, "sfx_heal", 0.8f),
        (SfxId.EnemyShoot, "sfx_enemy_shoot", 0.7f),
        (SfxId.EnemySlam, "sfx_enemy_slam", 0.95f),
        (SfxId.EnemyCharge, "sfx_enemy_charge", 0.75f),
        (SfxId.Victory, "sfx_victory", 0.9f)
    };

    [MenuItem("Tools/Stage9/Setup Audio & Window")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh();

            AudioLibrary library = EnsureAudioLibrary();
            UpdateWeaponFireSfx();

            SetupGameScene(library);
            SetupMainMenuScene(library);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage9Setup] 窗口自适应与音效搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage9Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 音效库与武器配置
    // ------------------------------------------------------------------

    /// <summary>依据 SfxTable 生成/刷新 AudioLibrary（Stage10Setup 复用同一入口）。</summary>
    public static AudioLibrary EnsureAudioLibrary()
    {
        EnsureFolder(LibraryFolder);

        AudioLibrary library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<AudioLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        var serialized = new SerializedObject(library);
        SerializedProperty entries = serialized.FindProperty("entries");
        if (entries == null || !entries.isArray)
        {
            throw new InvalidOperationException("AudioLibrary 缺少 entries 列表字段。");
        }

        entries.arraySize = SfxTable.Length;
        for (int i = 0; i < SfxTable.Length; i++)
        {
            (SfxId id, string file, float volume) = SfxTable[i];
            string clipPath = $"{AudioFolder}/{file}.wav";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null)
            {
                throw new InvalidOperationException(
                    $"找不到音效文件 {clipPath}。请先运行 python scripts/generate_sfx.py 生成占位音效后再执行本脚本。");
            }

            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("id").intValue = (int)id;
            entry.FindPropertyRelative("clip").objectReferenceValue = clip;
            entry.FindPropertyRelative("volume").floatValue = volume;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
        Debug.Log($"[Stage9Setup] AudioLibrary 已写入 {SfxTable.Length} 条音效映射：{LibraryPath}");
        return library;
    }

    private static void UpdateWeaponFireSfx()
    {
        SetWeaponFireSfx("Assets/ScriptableObjects/Weapons/Weapon_Pistol.asset", SfxId.PistolShot);
        SetWeaponFireSfx("Assets/ScriptableObjects/Weapons/Weapon_Rifle.asset", SfxId.RifleShot);
        SetWeaponFireSfx("Assets/ScriptableObjects/Weapons/Weapon_Shotgun.asset", SfxId.ShotgunShot);
    }

    private static void SetWeaponFireSfx(string assetPath, SfxId sfx)
    {
        var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(assetPath);
        if (weapon == null)
        {
            Debug.LogWarning($"[Stage9Setup] 找不到武器配置 {assetPath}，跳过开火音效设置。");
            return;
        }

        var serialized = new SerializedObject(weapon);
        SerializedProperty property = serialized.FindProperty("fireSfx");
        if (property == null)
        {
            Debug.LogError($"[Stage9Setup] {weapon.name} 上找不到 fireSfx 字段。");
            return;
        }

        property.intValue = (int)sfx;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(weapon);
    }

    // ------------------------------------------------------------------
    // Game 场景
    // ------------------------------------------------------------------

    private static void SetupGameScene(AudioLibrary library)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        GameObject player = GameObject.Find("Player");
        GameObject gameManagerGo = GameObject.Find("GameManager");
        GameObject canvasGo = GameObject.Find("GameCanvas");
        if (player == null || gameManagerGo == null || canvasGo == null)
        {
            throw new InvalidOperationException("Game 场景缺少 Player / GameManager / GameCanvas，请先执行阶段七搭建脚本。");
        }

        // 音频播放服务
        AudioManager audioManager = EnsureRootComponent<AudioManager>("AudioManager");
        SetObjectReference(audioManager, "library", library);
        SetFloat(audioManager, "masterVolume", 0.8f);
        SetInt(audioManager, "sourceCount", 12);
        SetFloat(audioManager, "pitchJitter", 0.04f);

        // 事件 → 音效 监听器
        GameSfxListener listener = EnsureRootComponent<GameSfxListener>("GameSfxListener");
        SetObjectReference(listener, "playerHealth", player.GetComponent<CharacterHealth>());
        SetObjectReference(listener, "weaponController", player.GetComponent<WeaponController>());
        SetObjectReference(listener, "pickupCollector", player.GetComponent<PlayerPickupCollector>());
        SetObjectReference(listener, "experienceManager", player.GetComponent<ExperienceManager>());
        SetObjectReference(listener, "spawnManager", FindComponent<SpawnManager>("SpawnManager"));
        SetObjectReference(listener, "waveManager", FindComponent<WaveManager>("WaveManager"));
        SetObjectReference(listener, "shopManager", FindComponent<ShopManager>("ShopManager"));
        SetObjectReference(listener, "treasureManager", FindComponent<TreasureManager>("TreasureManager"));
        SetFloat(listener, "hitSoundMinInterval", 0.035f);

        // 窗口模式控制（F11 全屏切换 / 启动窗口过大自动收敛）
        WindowModeController window = gameManagerGo.GetComponent<WindowModeController>();
        if (window == null)
        {
            window = gameManagerGo.AddComponent<WindowModeController>();
        }

        SetInt(window, "toggleFullscreenKey", (int)KeyCode.F11);
        SetInt(window, "defaultWindowWidth", 1600);
        SetInt(window, "defaultWindowHeight", 900);

        // Canvas 自适应：ScaleWithScreenSize + Expand（任意窗口比例下虚拟画布不小于 1920×1080）
        ApplyExpandCanvasScaler(canvasGo.GetComponent<CanvasScaler>());

        EnsureAudioListener();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
        Debug.Log("[Stage9Setup] Game 场景：AudioManager / GameSfxListener / WindowModeController / Canvas Expand 已就绪。");
    }

    // ------------------------------------------------------------------
    // MainMenu 场景
    // ------------------------------------------------------------------

    private static void SetupMainMenuScene(AudioLibrary library)
    {
        Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

        AudioManager audioManager = EnsureRootComponent<AudioManager>("AudioManager");
        SetObjectReference(audioManager, "library", library);
        SetFloat(audioManager, "masterVolume", 0.8f);
        SetInt(audioManager, "sourceCount", 6);
        SetFloat(audioManager, "pitchJitter", 0.02f);

        var menuController = UnityEngine.Object.FindObjectOfType<MainMenuController>();
        if (menuController != null)
        {
            WindowModeController window = menuController.GetComponent<WindowModeController>();
            if (window == null)
            {
                window = menuController.gameObject.AddComponent<WindowModeController>();
            }

            SetInt(window, "toggleFullscreenKey", (int)KeyCode.F11);
            SetInt(window, "defaultWindowWidth", 1600);
            SetInt(window, "defaultWindowHeight", 900);
        }
        else
        {
            Debug.LogWarning("[Stage9Setup] MainMenu 场景缺少 MainMenuController，跳过 WindowModeController。");
        }

        GameObject canvasGo = GameObject.Find("Canvas");
        if (canvasGo != null)
        {
            ApplyExpandCanvasScaler(canvasGo.GetComponent<CanvasScaler>());
        }
        else
        {
            Debug.LogWarning("[Stage9Setup] MainMenu 场景缺少 Canvas。");
        }

        // 底部操作提示更新为最终文案（含 F11 全屏），并略放大字号提升可读性
        GameObject footerGo = GameObject.Find("Footer");
        Text footer = footerGo != null ? footerGo.GetComponent<Text>() : null;
        if (footer != null)
        {
            footer.text = FooterHint;
            footer.fontSize = 24;
            footer.color = new Color(1f, 1f, 1f, 0.62f);
            var footerRect = (RectTransform)footer.transform;
            footerRect.sizeDelta = new Vector2(1700f, 44f);
            EditorUtility.SetDirty(footer);
        }
        else
        {
            Debug.LogWarning("[Stage9Setup] MainMenu 场景缺少 Footer 文本。");
        }

        EnsureAudioListener();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        Debug.Log("[Stage9Setup] MainMenu 场景：AudioManager / WindowModeController / Canvas Expand / Footer 已更新。");
    }

    // ------------------------------------------------------------------
    // 公共辅助
    // ------------------------------------------------------------------

    private static void ApplyExpandCanvasScaler(CanvasScaler scaler)
    {
        if (scaler == null)
        {
            Debug.LogWarning("[Stage9Setup] 找不到 CanvasScaler，跳过 UI 自适应配置。");
            return;
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.referencePixelsPerUnit = 100f;
        EditorUtility.SetDirty(scaler);
    }

    private static void EnsureAudioListener()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            foreach (Camera candidate in UnityEngine.Object.FindObjectsOfType<Camera>())
            {
                camera = candidate;
                break;
            }
        }

        if (camera == null)
        {
            Debug.LogWarning("[Stage9Setup] 场景中没有相机，无法确认 AudioListener。");
            return;
        }

        if (camera.GetComponent<AudioListener>() == null)
        {
            camera.gameObject.AddComponent<AudioListener>();
            Debug.Log($"[Stage9Setup] 已为相机 {camera.name} 添加 AudioListener。");
        }
    }

    private static T EnsureRootComponent<T>(string objectName) where T : Component
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null)
        {
            go = new GameObject(objectName);
        }

        T component = go.GetComponent<T>();
        if (component == null)
        {
            component = go.AddComponent<T>();
        }

        return component;
    }

    private static T FindComponent<T>(string objectName) where T : Component
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null)
        {
            Debug.LogWarning($"[Stage9Setup] 找不到场景对象 {objectName}（{typeof(T).Name}）。");
            return null;
        }

        T component = go.GetComponent<T>();
        if (component == null)
        {
            Debug.LogWarning($"[Stage9Setup] 场景对象 {objectName} 上没有 {typeof(T).Name} 组件。");
        }

        return component;
    }

    private static void SetObjectReference(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage9Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(UnityEngine.Object target, string fieldName, float value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage9Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetInt(UnityEngine.Object target, string fieldName, int value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage9Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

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
}

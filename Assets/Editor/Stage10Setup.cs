using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Shop;
using UndeadSurvivor.UI;
using UndeadSurvivor.Upgrades;
using UndeadSurvivor.Waves;

/// <summary>
/// 阶段十（玩法扩展：普通/无尽模式、回血、武器贴图、近战、冲刺、自动吸附、刷怪优化、新怪物与技能）一次搭建脚本。
/// 菜单 Tools/Stage10/Setup Project 或批处理 -executeMethod Stage10Setup.Run。
/// 负责：
/// 1. 新怪物贴图（VIPSkill 素材包 Enemy 0/3/4）与音频导入设置、AudioLibrary 28 条映射；
/// 2. 生成/更新配置资产：GameModeConfig、MeleeDefinition、3 个 EnemySkillDefinition、2 张 DropTable、
///    3 个新 EnemyDefinition、HealShopItem、更新 Enemy_Basic / WaveConfig / ShopCatalog；
/// 3. 生成预制体：EnemyProjectile、Pickup_Health、Enemy_Runner / Enemy_Spitter / Enemy_Brute（各自 Animator）；
///    更新 Player 预制体：HeldWeapon / MeleeSwing 子物体 + WeaponVisual / MeleeController / PlayerDash；
/// 4. 更新 Game 场景（对象池、刷怪参数、DropManager、ModeProgressionManager、UIManager、HUD 提示、结算标题）；
/// 5. 更新 MainMenu 场景（普通/无尽模式按钮、底部提示）。
/// 可重复执行（幂等）。
/// </summary>
public static class Stage10Setup
{
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    private const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
    private const string EnemyBasicPrefabPath = "Assets/Prefabs/Enemies/Enemy_Basic.prefab";
    private const string EnemyRunnerPrefabPath = "Assets/Prefabs/Enemies/Enemy_Runner.prefab";
    private const string EnemySpitterPrefabPath = "Assets/Prefabs/Enemies/Enemy_Spitter.prefab";
    private const string EnemyBrutePrefabPath = "Assets/Prefabs/Enemies/Enemy_Brute.prefab";
    private const string BulletPrefabPath = "Assets/Prefabs/Projectiles/Bullet.prefab";
    private const string EnemyProjectilePrefabPath = "Assets/Prefabs/Projectiles/EnemyProjectile.prefab";
    private const string CoinPrefabPath = "Assets/Prefabs/Drops/Pickup_Coin.prefab";
    private const string ExpPrefabPath = "Assets/Prefabs/Drops/Pickup_Experience.prefab";
    private const string AmmoPrefabPath = "Assets/Prefabs/Drops/Pickup_Ammo.prefab";
    private const string ChestPrefabPath = "Assets/Prefabs/Drops/Pickup_TreasureChest.prefab";
    private const string HealthPrefabPath = "Assets/Prefabs/Drops/Pickup_Health.prefab";

    private const string PropsTexturePath = "Assets/Art/Weapons/Props.png";
    private const string RunnerTexturePath = "Assets/Art/Enemies/Enemy_Runner.png";
    private const string SpitterTexturePath = "Assets/Art/Enemies/Enemy_Spitter.png";
    private const string BruteTexturePath = "Assets/Art/Enemies/Enemy_Brute.png";
    private const string SpriteLitPath = "Assets/Settings/Sprite_Lit.mat";

    private const string ModeConfigPath = "Assets/ScriptableObjects/Waves/GameModeConfig.asset";
    private const string WaveConfigPath = "Assets/ScriptableObjects/Waves/WaveConfig.asset";
    private const string BasicDropTablePath = "Assets/ScriptableObjects/Drops/DropTable_Basic.asset";
    private const string EliteDropTablePath = "Assets/ScriptableObjects/Drops/DropTable_Elite.asset";
    private const string MeleePath = "Assets/ScriptableObjects/Weapons/Melee_Pitchfork.asset";
    private const string SkillChargePath = "Assets/ScriptableObjects/Enemies/Skills/Skill_Charge.asset";
    private const string SkillSpitPath = "Assets/ScriptableObjects/Enemies/Skills/Skill_Spit.asset";
    private const string SkillSlamPath = "Assets/ScriptableObjects/Enemies/Skills/Skill_Slam.asset";
    private const string EnemyBasicPath = "Assets/ScriptableObjects/Enemies/Enemy_Basic.asset";
    private const string EnemyRunnerPath = "Assets/ScriptableObjects/Enemies/Enemy_Runner.asset";
    private const string EnemySpitterPath = "Assets/ScriptableObjects/Enemies/Enemy_Spitter.asset";
    private const string EnemyBrutePath = "Assets/ScriptableObjects/Enemies/Enemy_Brute.asset";
    private const string HealShopItemPath = "Assets/ScriptableObjects/Shop/ShopItem_Heal_Medkit.asset";
    private const string ShopCatalogPath = "Assets/ScriptableObjects/Shop/ShopCatalog.asset";

    private const string RunnerControllerPath = "Assets/Animations/Enemies/Enemy_Runner.controller";
    private const string SpitterControllerPath = "Assets/Animations/Enemies/Enemy_Spitter.controller";
    private const string BruteControllerPath = "Assets/Animations/Enemies/Enemy_Brute.controller";

    private const string HintText =
        "WASD 移动 · 鼠标瞄准 / 左键射击 · 右键/F 近战 · 双击方向键冲刺(无敌) · R 换弹 · Q / 1-3 切枪 · B 商店（休整） · F11 全屏 · Esc 暂停";

    private const string FooterText =
        "左键射击 · 右键/F 近战 · 双击方向键无敌冲刺 · R 换弹 · Q/1-3 切枪 · B 商店 · F11 全屏 · Esc 暂停";

    [MenuItem("Tools/Stage10/Setup Project")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh();

            ConfigureImportedAssets();
            Stage9Setup.EnsureAudioLibrary();

            GameObject enemyProjectilePrefab = EnsureEnemyProjectilePrefab();
            GameObject healthPrefab = EnsureHealthPrefab();
            ConfigureExistingPickups();

            GameModeConfig modeConfig = EnsureGameModeConfig();
            MeleeDefinition melee = EnsureMeleeDefinition();
            DropTable basicTable = EnsureDropTable(BasicDropTablePath, false);
            DropTable eliteTable = EnsureDropTable(EliteDropTablePath, true);
            ChargeSkillDefinition chargeSkill = EnsureChargeSkill();
            RangedSkillDefinition spitSkill = EnsureSpitSkill(enemyProjectilePrefab);
            SlamSkillDefinition slamSkill = EnsureSlamSkill();

            EnemyDefinition runner = EnsureEnemyDefinition(EnemyRunnerPath, "enemy_runner", "迅捷猎犬",
                EnemyRunnerPrefabPath, 22, 3.1f, 6f, 0.8f, 0.9f, chargeSkill, basicTable, 1f);
            EnemyDefinition spitter = EnsureEnemyDefinition(EnemySpitterPath, "enemy_spitter", "毒囊喷吐者",
                EnemySpitterPrefabPath, 28, 1.5f, 7f, 1.1f, 0.9f, spitSkill, eliteTable, 1f);
            EnemyDefinition brute = EnsureEnemyDefinition(EnemyBrutePath, "enemy_brute", "重甲巨怪",
                EnemyBrutePrefabPath, 90, 1.15f, 16f, 1.3f, 1.25f, slamSkill, eliteTable, 1.15f);

            EnsureEnemyPrefab(EnemyRunnerPrefabPath, "Enemy_Runner", RunnerControllerPath, RunnerTexturePath);
            EnsureEnemyPrefab(EnemySpitterPrefabPath, "Enemy_Spitter", SpitterControllerPath, SpitterTexturePath);
            EnsureEnemyPrefab(EnemyBrutePrefabPath, "Enemy_Brute", BruteControllerPath, BruteTexturePath);

            UpdateBasicEnemy(basicTable);
            UpdateWaveConfig(runner, spitter, brute);
            HealShopItem healItem = EnsureHealShopItem();
            AppendToCatalog(healItem);

            UpdatePlayerPrefab(melee);

            UpdateGameScene(modeConfig, healthPrefab,
                AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRunnerPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(EnemySpitterPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(EnemyBrutePrefabPath),
                enemyProjectilePrefab);
            UpdateMainMenuScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage10Setup] 阶段十搭建完成：模式/回血/武器贴图/近战/冲刺/自动吸附/刷怪优化/新怪物与技能 已就绪。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage10Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 0. 导入设置
    // ------------------------------------------------------------------

    private static void ConfigureImportedAssets()
    {
        foreach (string path in new[] { RunnerTexturePath, SpitterTexturePath, BruteTexturePath })
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[Stage10Setup] 找不到贴图 {path}，跳过导入设置。");
                continue;
            }

            bool changed = false;
            if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, 16f)) { importer.spritePixelsPerUnit = 16f; changed = true; }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        // 预加载音频数据，首次播放无延迟
        string[] wavs = Directory.GetFiles("Assets/Audio", "*.wav");
        foreach (string wav in wavs)
        {
            string path = wav.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                continue;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (!settings.preloadAudioData)
            {
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }

    // ------------------------------------------------------------------
    // 1. 预制体：敌方子弹 / 治疗药水 / 旧拾取物补字段
    // ------------------------------------------------------------------

    private static GameObject EnsureEnemyProjectilePrefab()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(BulletPrefabPath);
        try
        {
            contents.name = "EnemyProjectile";
            var sr = contents.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = new Color(0.62f, 1f, 0.5f, 1f);
                sr.sortingOrder = 19;
            }

            contents.transform.localScale = new Vector3(1.25f, 1.25f, 1f);
            PrefabUtility.SaveAsPrefabAsset(contents, EnemyProjectilePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        return AssetDatabase.LoadAssetAtPath<GameObject>(EnemyProjectilePrefabPath);
    }

    private static GameObject EnsureHealthPrefab()
    {
        Sprite sprite = LoadSprite(PropsTexturePath, "Props_10");
        Material lit = AssetDatabase.LoadAssetAtPath<Material>(SpriteLitPath);
        var go = new GameObject("Pickup_Health");
        go.transform.localScale = new Vector3(0.75f, 0.75f, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = lit;
        sr.sortingOrder = 6;

        var pickup = go.AddComponent<Pickup>();
        SetInt(pickup, "type", (int)PickupType.Health);
        SetFloat(pickup, "magnetRadius", 2.0f);
        SetFloat(pickup, "collectRadius", 0.65f);
        SetFloat(pickup, "magnetSpeed", 6.5f);
        SetFloat(pickup, "maxLifetime", 25f);
        SetFloat(pickup, "autoCollectSpeed", 18f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, HealthPrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    private static void ConfigureExistingPickups()
    {
        foreach (string path in new[] { CoinPrefabPath, ExpPrefabPath, AmmoPrefabPath, ChestPrefabPath })
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                continue;
            }

            var pickup = prefab.GetComponent<Pickup>();
            if (pickup == null)
            {
                continue;
            }

            var serialized = new SerializedObject(pickup);
            SerializedProperty speed = serialized.FindProperty("autoCollectSpeed");
            if (speed != null)
            {
                speed.floatValue = 18f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pickup);
            }
        }
    }

    // ------------------------------------------------------------------
    // 2. 配置资产
    // ------------------------------------------------------------------

    private static GameModeConfig EnsureGameModeConfig()
    {
        return EnsureAsset<GameModeConfig>(ModeConfigPath, asset =>
        {
            SetFloat(asset, "waveClearHealPercent", 0.08f);
            SetInt(asset, "waveClearMinHeal", 3);
            SetFloat(asset, "endlessHealthPerWave", 12f);
            SetFloat(asset, "endlessDamagePercentPerWave", 0.06f);
            SetFloat(asset, "endlessFireRatePercentPerWave", 0.03f);
            SetFloat(asset, "endlessMoveSpeedPercentPerWave", 0.02f);
        });
    }

    private static MeleeDefinition EnsureMeleeDefinition()
    {
        return EnsureAsset<MeleeDefinition>(MeleePath, asset =>
        {
            SetString(asset, "id", "melee_pitchfork");
            SetString(asset, "displayName", "干草叉");
            SetString(asset, "description", "近战挥击，无需弹药；命中造成伤害并击退敌人。");
            SetFloat(asset, "baseDamage", 18f);
            SetFloat(asset, "range", 1.9f);
            SetFloat(asset, "arcAngle", 120f);
            SetFloat(asset, "cooldown", 0.55f);
            SetFloat(asset, "knockbackSpeed", 7f);
            SetFloat(asset, "knockbackDuration", 0.18f);
        });
    }

    private static DropTable EnsureDropTable(string path, bool elite)
    {
        return EnsureAsset<DropTable>(path, table =>
        {
            var serialized = new SerializedObject(table);
            SerializedProperty entries = serialized.FindProperty("entries");
            (PickupType type, int min, int max, float chance)[] rows = elite
                ? new[]
                {
                    (PickupType.Coin, 2, 5, 1f),
                    (PickupType.Experience, 4, 8, 1f),
                    (PickupType.Ammo, 3, 6, 0.4f),
                    (PickupType.Health, 8, 14, 0.35f)
                }
                : new[]
                {
                    (PickupType.Coin, 1, 3, 1f),
                    (PickupType.Experience, 2, 5, 0.9f),
                    (PickupType.Ammo, 2, 4, 0.25f),
                    (PickupType.Health, 8, 14, 0.12f)
                };

            entries.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("type").enumValueIndex = (int)rows[i].type;
                entry.FindPropertyRelative("minAmount").intValue = rows[i].min;
                entry.FindPropertyRelative("maxAmount").intValue = rows[i].max;
                entry.FindPropertyRelative("chance").floatValue = rows[i].chance;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static ChargeSkillDefinition EnsureChargeSkill()
    {
        return EnsureAsset<ChargeSkillDefinition>(SkillChargePath, asset =>
        {
            SetFloat(asset, "cooldown", 3.2f);
            SetFloat(asset, "triggerRange", 6.5f);
            SetFloat(asset, "castTime", 0.25f);
            SetInt(asset, "castSfx", (int)SfxId.EnemyCharge);
            SetFloat(asset, "minRange", 2.2f);
            SetFloat(asset, "speedMultiplier", 3.2f);
            SetFloat(asset, "chargeDuration", 0.3f);
        });
    }

    private static RangedSkillDefinition EnsureSpitSkill(GameObject projectilePrefab)
    {
        return EnsureAsset<RangedSkillDefinition>(SkillSpitPath, asset =>
        {
            SetFloat(asset, "cooldown", 2.4f);
            SetFloat(asset, "triggerRange", 7.5f);
            SetFloat(asset, "castTime", 0.35f);
            SetInt(asset, "castSfx", (int)SfxId.EnemyShoot);
            SetObjectReference(asset, "projectilePrefab", projectilePrefab);
            SetInt(asset, "projectileCount", 1);
            SetFloat(asset, "spreadAngle", 0f);
            SetFloat(asset, "projectileSpeed", 6.5f);
            SetFloat(asset, "projectileRange", 9f);
            SetFloat(asset, "hitRadius", 0.16f);
            SetFloat(asset, "damageMultiplier", 0.7f);
            SetFloat(asset, "minRange", 1.8f);
        });
    }

    private static SlamSkillDefinition EnsureSlamSkill()
    {
        return EnsureAsset<SlamSkillDefinition>(SkillSlamPath, asset =>
        {
            SetFloat(asset, "cooldown", 4.5f);
            SetFloat(asset, "triggerRange", 2.2f);
            SetFloat(asset, "castTime", 0.55f);
            SetInt(asset, "castSfx", (int)SfxId.EnemySlam);
            SetFloat(asset, "radius", 2.3f);
            SetFloat(asset, "damageMultiplier", 1.5f);
        });
    }

    private static EnemyDefinition EnsureEnemyDefinition(
        string path,
        string id,
        string displayName,
        string prefabPath,
        int maxHealth,
        float moveSpeed,
        float attackDamage,
        float attackInterval,
        float attackRange,
        EnemySkillDefinition skill,
        DropTable dropTable,
        float visualScale)
    {
        return EnsureAsset<EnemyDefinition>(path, asset =>
        {
            SetString(asset, "id", id);
            SetString(asset, "displayName", displayName);
            SetObjectReference(asset, "prefab", AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
            SetInt(asset, "maxHealth", maxHealth);
            SetFloat(asset, "moveSpeed", moveSpeed);
            SetFloat(asset, "attackDamage", attackDamage);
            SetFloat(asset, "attackInterval", attackInterval);
            SetFloat(asset, "attackRange", attackRange);
            SetColor(asset, "tintColor", Color.white);
            SetFloat(asset, "visualScale", visualScale);
            SetObjectReference(asset, "skill", skill);
            SetObjectReference(asset, "dropTable", dropTable);
        });
    }

    private static void EnsureEnemyPrefab(string prefabPath, string objectName, string controllerPath, string texturePath)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(EnemyBasicPrefabPath);
        try
        {
            contents.name = objectName;

            var animator = contents.GetComponent<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController =
                    AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            }

            var sr = contents.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                Sprite first = LoadSprite(texturePath, "Run 0");
                if (first != null)
                {
                    sr.sprite = first;
                }

                sr.color = Color.white;
                sr.sortingOrder = 9;
            }

            var runner = contents.GetComponent<EnemySkillRunner>();
            if (runner == null)
            {
                runner = contents.AddComponent<EnemySkillRunner>();
            }

            SetObjectReference(runner, "controller", contents.GetComponent<EnemyController>());
            SetObjectReference(runner, "movement", contents.GetComponent<EnemyMovement>());

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void UpdateBasicEnemy(DropTable basicTable)
    {
        EnemyDefinition basic = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyBasicPath);
        if (basic == null)
        {
            Debug.LogWarning("[Stage10Setup] 找不到 Enemy_Basic.asset。");
            return;
        }

        SetColor(basic, "tintColor", Color.white);
        SetFloat(basic, "visualScale", 1f);
        SetObjectReference(basic, "dropTable", basicTable);
    }

    private static void UpdateWaveConfig(EnemyDefinition runner, EnemyDefinition spitter, EnemyDefinition brute)
    {
        WaveConfig config = AssetDatabase.LoadAssetAtPath<WaveConfig>(WaveConfigPath);
        if (config == null)
        {
            Debug.LogWarning("[Stage10Setup] 找不到 WaveConfig.asset。");
            return;
        }

        EnemyDefinition basic = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyBasicPath);
        var serialized = new SerializedObject(config);
        serialized.FindProperty("normalModeFinalWave").intValue = 10;

        SerializedProperty pool = serialized.FindProperty("enemyPool");
        var groups = new List<(EnemyDefinition enemy, int minWave, float weight)>
        {
            (basic, 1, 1.0f),
            (runner, 2, 0.9f),
            (spitter, 3, 0.7f),
            (brute, 4, 0.55f)
        };

        pool.arraySize = groups.Count;
        for (int i = 0; i < groups.Count; i++)
        {
            SerializedProperty group = pool.GetArrayElementAtIndex(i);
            group.FindPropertyRelative("enemy").objectReferenceValue = groups[i].enemy;
            group.FindPropertyRelative("minWave").intValue = groups[i].minWave;
            group.FindPropertyRelative("weight").floatValue = groups[i].weight;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
    }

    private static HealShopItem EnsureHealShopItem()
    {
        return EnsureAsset<HealShopItem>(HealShopItemPath, item =>
        {
            SetString(item, "id", "heal_medkit");
            SetString(item, "displayName", "急救药箱");
            SetString(item, "description", "立即恢复 40 点生命；满血时无法购买。");
            SetInt(item, "price", 25);
            SetObjectReference(item, "icon", LoadSprite(PropsTexturePath, "Props_10"));
            SetInt(item, "healAmount", 40);
        });
    }

    private static void AppendToCatalog(ShopItemDefinition item)
    {
        ShopCatalog catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
        if (catalog == null || item == null)
        {
            Debug.LogWarning("[Stage10Setup] 找不到 ShopCatalog.asset 或治疗商品。");
            return;
        }

        var serialized = new SerializedObject(catalog);
        SerializedProperty items = serialized.FindProperty("items");
        for (int i = 0; i < items.arraySize; i++)
        {
            if (items.GetArrayElementAtIndex(i).objectReferenceValue == item)
            {
                return; // 已添加
            }
        }

        items.arraySize++;
        items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = item;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    // ------------------------------------------------------------------
    // 3. Player 预制体
    // ------------------------------------------------------------------

    private static void UpdatePlayerPrefab(MeleeDefinition melee)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(contents);

            var input = contents.GetComponent<PlayerInputReader>();
            var health = contents.GetComponent<CharacterHealth>();
            var inventory = contents.GetComponent<WeaponInventory>();
            var stats = contents.GetComponent<CharacterStats>();
            var stateController = contents.GetComponent<CharacterStateController>();
            var animation = contents.GetComponent<CharacterAnimation>();
            var bodyRenderer = contents.GetComponent<SpriteRenderer>();

            if (input != null)
            {
                SetInt(input, "meleeKey", (int)KeyCode.F);
                SetFloat(input, "dashDoubleTapWindow", 0.28f);
            }

            // ---- 手持武器贴图（子物体） ----
            Transform held = contents.transform.Find("HeldWeapon");
            if (held == null)
            {
                var heldGo = new GameObject("HeldWeapon");
                heldGo.transform.SetParent(contents.transform, false);
                held = heldGo.transform;
            }

            var heldRenderer = held.GetComponent<SpriteRenderer>();
            if (heldRenderer == null) heldRenderer = held.gameObject.AddComponent<SpriteRenderer>();
            WeaponDefinition pistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/ScriptableObjects/Weapons/Weapon_Pistol.asset");
            heldRenderer.sprite = pistol != null ? pistol.Icon : null;
            heldRenderer.sharedMaterial = bodyRenderer != null ? bodyRenderer.sharedMaterial : heldRenderer.sharedMaterial;
            heldRenderer.sortingOrder = 11;
            held.localPosition = new Vector3(0.38f, 0f, 0f);
            held.localScale = new Vector3(0.75f, 0.75f, 1f);

            // ---- 近战挥击特效（子物体：干草叉贴图，默认隐藏） ----
            Transform swing = contents.transform.Find("MeleeSwing");
            if (swing == null)
            {
                var swingGo = new GameObject("MeleeSwing");
                swingGo.transform.SetParent(contents.transform, false);
                swing = swingGo.transform;
            }

            var swingRenderer = swing.GetComponent<SpriteRenderer>();
            if (swingRenderer == null) swingRenderer = swing.gameObject.AddComponent<SpriteRenderer>();
            swingRenderer.sprite = LoadSprite(PropsTexturePath, "Props_7");
            swingRenderer.sharedMaterial = bodyRenderer != null ? bodyRenderer.sharedMaterial : swingRenderer.sharedMaterial;
            swingRenderer.sortingOrder = 15;
            swingRenderer.enabled = false;

            // ---- WeaponVisual ----
            var weaponVisual = contents.GetComponent<WeaponVisual>();
            if (weaponVisual == null) weaponVisual = contents.AddComponent<WeaponVisual>();
            SetObjectReference(weaponVisual, "inventory", inventory);
            SetObjectReference(weaponVisual, "input", input);
            SetObjectReference(weaponVisual, "health", health);
            SetObjectReference(weaponVisual, "heldRenderer", heldRenderer);
            SetFloat(weaponVisual, "holdOffset", 0.38f);
            SetFloat(weaponVisual, "heldScale", 0.75f);
            SetInt(weaponVisual, "sortingOrder", 11);

            // ---- MeleeController ----
            var meleeController = contents.GetComponent<MeleeController>();
            if (meleeController == null) meleeController = contents.AddComponent<MeleeController>();
            SetObjectReference(meleeController, "definition", melee);
            SetObjectReference(meleeController, "input", input);
            SetObjectReference(meleeController, "stats", stats);
            SetObjectReference(meleeController, "characterAnimation", animation);
            SetObjectReference(meleeController, "swingRenderer", swingRenderer);
            SetFloat(meleeController, "swingOffset", 0.7f);
            SetFloat(meleeController, "swingDuration", 0.16f);
            SetFloat(meleeController, "swingScale", 0.9f);

            // ---- PlayerDash ----
            var dash = contents.GetComponent<PlayerDash>();
            if (dash == null) dash = contents.AddComponent<PlayerDash>();
            SetObjectReference(dash, "input", input);
            SetObjectReference(dash, "health", health);
            SetObjectReference(dash, "stateController", stateController);
            SetObjectReference(dash, "characterAnimation", animation);
            SetObjectReference(dash, "bodyRenderer", bodyRenderer);
            SetFloat(dash, "dashDistance", 4.3f);
            SetFloat(dash, "dashDuration", 0.16f);
            SetFloat(dash, "cooldown", 0.9f);
            SetFloat(dash, "invulnerabilityGrace", 0.06f);
            SetFloat(dash, "dashAlpha", 0.55f);

            // ---- PlayerPickupCollector 补 health 引用（治疗拾取物） ----
            var collector = contents.GetComponent<PlayerPickupCollector>();
            if (collector != null)
            {
                SetObjectReference(collector, "health", health);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ------------------------------------------------------------------
    // 4. Game 场景
    // ------------------------------------------------------------------

    private static void UpdateGameScene(
        GameModeConfig modeConfig,
        GameObject healthPrefab,
        GameObject enemyRunnerPrefab,
        GameObject enemySpitterPrefab,
        GameObject enemyBrutePrefab,
        GameObject enemyProjectilePrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        GameObject player = GameObject.Find("Player");
        GameObject gameManagerGo = GameObject.Find("GameManager");
        if (player == null || gameManagerGo == null)
        {
            throw new InvalidOperationException("Game 场景缺少 Player / GameManager。");
        }

        var gameManager = gameManagerGo.GetComponent<GameManager>();
        var health = player.GetComponent<CharacterHealth>();
        var stats = player.GetComponent<CharacterStats>();

        // 对象池追加新池
        var pool = GameObject.Find("PoolManager") != null ? GameObject.Find("PoolManager").GetComponent<PoolManager>() : null;
        if (pool != null)
        {
            AppendPoolEntry(pool, enemyRunnerPrefab, 4, 16);
            AppendPoolEntry(pool, enemySpitterPrefab, 4, 16);
            AppendPoolEntry(pool, enemyBrutePrefab, 2, 12);
            AppendPoolEntry(pool, enemyProjectilePrefab, 16, 64);
            AppendPoolEntry(pool, healthPrefab, 8, 32);
        }

        // 刷怪点：最远点采样参数（minDistance 7.5 / 24 次采样）
        var spawnManager = GameObject.Find("SpawnManager") != null ? GameObject.Find("SpawnManager").GetComponent<UndeadSurvivor.Spawning.SpawnManager>() : null;
        if (spawnManager != null)
        {
            var serialized = new SerializedObject(spawnManager);
            SerializedProperty provider = serialized.FindProperty("spawnPointProvider");
            provider.FindPropertyRelative("minDistanceFromTarget").floatValue = 7.5f;
            provider.FindPropertyRelative("maxAttempts").intValue = 24;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawnManager);
        }

        var waveManager = GameObject.Find("WaveManager") != null ? GameObject.Find("WaveManager").GetComponent<WaveManager>() : null;

        // DropManager：波次自动吸附 + 治疗掉落
        var dropGo = GameObject.Find("DropManager");
        if (dropGo != null)
        {
            var dropManager = dropGo.GetComponent<DropManager>();
            var serialized = new SerializedObject(dropManager);
            serialized.FindProperty("waveManager").objectReferenceValue = waveManager;
            serialized.FindProperty("healthPrefab").objectReferenceValue = healthPrefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dropManager);
        }

        // ModeProgressionManager：波次回血 + 无尽成长
        var progressionGo = GameObject.Find("ModeProgressionManager");
        if (progressionGo == null) progressionGo = new GameObject("ModeProgressionManager");
        var progression = progressionGo.GetComponent<ModeProgressionManager>();
        if (progression == null) progression = progressionGo.AddComponent<ModeProgressionManager>();
        var progSerialized = new SerializedObject(progression);
        progSerialized.FindProperty("config").objectReferenceValue = modeConfig;
        progSerialized.FindProperty("waveManager").objectReferenceValue = waveManager;
        progSerialized.FindProperty("characterStats").objectReferenceValue = stats;
        progSerialized.FindProperty("playerHealth").objectReferenceValue = health;
        progSerialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        progSerialized.ApplyModifiedPropertiesWithoutUndo();

        // UIManager：新模式进度引用 + 结算标题 + HUD 提示
        var uiGo = GameObject.Find("UIManager");
        if (uiGo != null)
        {
            var uiManager = uiGo.GetComponent<UndeadSurvivor.UI.UIManager>();
            SetObjectReference(uiManager, "modeProgression", progression);
        }

        var gameOverPanel = FindInScene<UndeadSurvivor.UI.GameOverPanel>(scene);
        if (gameOverPanel != null)
        {
            Transform title = gameOverPanel.transform.Find("Card/Title");
            if (title != null)
            {
                SetObjectReference(gameOverPanel, "titleText", title.GetComponent<Text>());
            }
        }

        GameObject hintGo = FindDeep(scene, "HintText");
        if (hintGo != null)
        {
            var hint = hintGo.GetComponent<Text>();
            if (hint != null)
            {
                hint.text = HintText;
                hint.fontSize = 20;
                var rect = (RectTransform)hint.transform;
                rect.sizeDelta = new Vector2(1840f, 34f);
                rect.anchoredPosition = new Vector2(30f, 18f);
                EditorUtility.SetDirty(hint);
            }
        }

        // GameSfxListener：新事件源
        var sfxGo = GameObject.Find("GameSfxListener");
        if (sfxGo != null)
        {
            var listener = sfxGo.GetComponent<GameSfxListener>();
            SetObjectReference(listener, "gameManager", gameManager);
            SetObjectReference(listener, "meleeController", player.GetComponent<MeleeController>());
            SetObjectReference(listener, "playerDash", player.GetComponent<PlayerDash>());
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
        Debug.Log("[Stage10Setup] Game 场景已更新。");
    }

    private static void AppendPoolEntry(PoolManager pool, GameObject prefab, int prewarmCount, int maxSize)
    {
        if (prefab == null)
        {
            return;
        }

        var serialized = new SerializedObject(pool);
        SerializedProperty entries = serialized.FindProperty("entries");
        for (int i = 0; i < entries.arraySize; i++)
        {
            if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue == prefab)
            {
                // 已存在：只更新数量
                SerializedProperty existing = entries.GetArrayElementAtIndex(i);
                existing.FindPropertyRelative("prewarmCount").intValue = prewarmCount;
                existing.FindPropertyRelative("maxSize").intValue = maxSize;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
        }

        entries.arraySize++;
        SerializedProperty entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
        entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        entry.FindPropertyRelative("prewarmCount").intValue = prewarmCount;
        entry.FindPropertyRelative("maxSize").intValue = maxSize;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pool);
    }

    // ------------------------------------------------------------------
    // 5. MainMenu 场景（普通 / 无尽模式入口）
    // ------------------------------------------------------------------

    private static void UpdateMainMenuScene()
    {
        Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

        GameObject canvas = GameObject.Find("Canvas");
        if (canvas == null)
        {
            Debug.LogWarning("[Stage10Setup] MainMenu 场景缺少 Canvas。");
            return;
        }

        Transform startT = canvas.transform.Find("StartButton");
        Transform quitT = canvas.transform.Find("QuitButton");
        if (startT == null || quitT == null)
        {
            Debug.LogWarning("[Stage10Setup] MainMenu 缺少 StartButton / QuitButton。");
            return;
        }

        Transform endlessT = canvas.transform.Find("EndlessButton");
        if (endlessT == null)
        {
            GameObject clone = UnityEngine.Object.Instantiate(startT.gameObject, canvas.transform);
            clone.name = "EndlessButton";
            endlessT = clone.transform;
        }

        // 标题占上半部；三个按钮自上而下居中
        SetButtonRect(startT, new Vector2(0f, -60f), new Vector2(460f, 76f), "普通模式 · 10 波通关");
        SetButtonRect(endlessT, new Vector2(0f, -158f), new Vector2(460f, 76f), "无尽模式 · 无限成长");
        SetButtonRect(quitT, new Vector2(0f, -256f), new Vector2(460f, 76f), "退出游戏");

        var controller = UnityEngine.Object.FindObjectOfType<MainMenuController>();
        if (controller != null)
        {
            SetObjectReference(controller, "startButton", startT.GetComponent<Button>());
            SetObjectReference(controller, "endlessButton", endlessT.GetComponent<Button>());
            SetObjectReference(controller, "quitButton", quitT.GetComponent<Button>());
        }

        GameObject footerGo = GameObject.Find("Footer");
        if (footerGo != null)
        {
            var footer = footerGo.GetComponent<Text>();
            if (footer != null)
            {
                footer.text = FooterText;
                footer.fontSize = 21;
                var rect = (RectTransform)footer.transform;
                rect.sizeDelta = new Vector2(1880f, 44f);
                EditorUtility.SetDirty(footer);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        Debug.Log("[Stage10Setup] MainMenu 场景已更新（普通/无尽模式按钮）。");
    }

    private static void SetButtonRect(Transform button, Vector2 anchoredPosition, Vector2 size, string label)
    {
        var rect = (RectTransform)button;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Transform labelT = button.Find("Label");
        if (labelT != null)
        {
            var text = labelT.GetComponent<Text>();
            if (text != null)
            {
                text.text = label;
                text.fontSize = 34;
                ((RectTransform)labelT).sizeDelta = size;
                EditorUtility.SetDirty(text);
            }
        }
    }

    // ------------------------------------------------------------------
    // 通用辅助
    // ------------------------------------------------------------------

    private static T EnsureAsset<T>(string path, Action<T> configure) where T : ScriptableObject
    {
        string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(folder))
        {
            EnsureFolder(folder);
        }

        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }

        configure?.Invoke(asset);
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static GameObject FindDeep(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName)
                {
                    return t.gameObject;
                }
            }
        }

        return null;
    }

    private static Sprite LoadSprite(string texturePath, string spriteName)
    {
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(texturePath)
            .OfType<Sprite>()
            .FirstOrDefault(item => item.name == spriteName);
        if (sprite == null)
        {
            Debug.LogWarning($"[Stage10Setup] 在 {texturePath} 中找不到 Sprite：{spriteName}");
        }

        return sprite;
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

    private static void SetObjectReference(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage10Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetInt(UnityEngine.Object target, string fieldName, int value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage10Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.intValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(UnityEngine.Object target, string fieldName, float value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage10Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetString(UnityEngine.Object target, string fieldName, string value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage10Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.stringValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetColor(UnityEngine.Object target, string fieldName, Color value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage10Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
            return;
        }

        property.colorValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}

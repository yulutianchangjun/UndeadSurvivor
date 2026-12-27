using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Shop;
using UndeadSurvivor.UI;
using UndeadSurvivor.Upgrades;

/// <summary>
/// 阶段五一次性搭建脚本（Unity 菜单 Tools/Stage5/Setup Project 或批处理 -executeMethod Stage5Setup.Run）。
/// 负责：PlayerConfig → 9 个增幅定义 + 增幅池 → 玩家预制体接入 CharacterStats / UpgradeManager（初始仅手枪、初始金币 40）
/// → 商品定义（2 武器 / 1 弹药 / 2 增幅）+ ShopCatalog → 场景新增 ShopManager 与临时 DebugStage5Overlay。
/// 可重复执行（幂等）；只用于搭建资产，不属于运行时逻辑。
/// </summary>
public static class Stage5Setup
{
    private const string PropsTexturePath = "Assets/Art/Weapons/Props.png";
    private const string EnemyDefinitionPath = "Assets/ScriptableObjects/Enemies/Enemy_Basic.asset";
    private const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
    private const string GameScenePath = "Assets/Scenes/Game.unity";

    private const string PlayerConfigPath = "Assets/ScriptableObjects/Characters/PlayerConfig.asset";
    private const string UpgradesFolder = "Assets/ScriptableObjects/Upgrades";
    private const string UpgradePoolPath = "Assets/ScriptableObjects/Upgrades/UpgradePoolConfig.asset";
    private const string ShopFolder = "Assets/ScriptableObjects/Shop";
    private const string CatalogPath = "Assets/ScriptableObjects/Shop/ShopCatalog.asset";

    private const string WeaponPistolPath = "Assets/ScriptableObjects/Weapons/Weapon_Pistol.asset";
    private const string WeaponRiflePath = "Assets/ScriptableObjects/Weapons/Weapon_Rifle.asset";
    private const string WeaponShotgunPath = "Assets/ScriptableObjects/Weapons/Weapon_Shotgun.asset";

    private static readonly string[] UpgradeAssetNames =
    {
        "Upgrade_MaxHealth", "Upgrade_Damage", "Upgrade_FireRate", "Upgrade_MoveSpeed", "Upgrade_ReloadSpeed",
        "Upgrade_MagazineSize", "Upgrade_CritChance", "Upgrade_CritDamage", "Upgrade_ExperienceGain"
    };

    [MenuItem("Tools/Stage5/Setup Project")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh();

            // --- 1. 玩家基础属性配置 ---
            PlayerConfig playerConfig = EnsurePlayerConfig();

            // --- 2. 增幅定义与增幅池 ---
            EnsureFolder(UpgradesFolder);
            UpgradeDefinition maxHealth = EnsureUpgrade(
                "Upgrade_MaxHealth", "upgrade_max_health", "强健体魄", "最大生命值 +20",
                new[] { (StatType.MaxHealth, ModifierOperation.Flat, 20f) }, maxStacks: 5,
                LoadSprite(PropsTexturePath, "Props_10"));

            UpgradeDefinition damage = EnsureUpgrade(
                "Upgrade_Damage", "upgrade_damage", "凶悍火力", "伤害 +15%",
                new[] { (StatType.Damage, ModifierOperation.PercentAdd, 0.15f) }, maxStacks: 8,
                LoadSprite(PropsTexturePath, "Props_13"));

            UpgradeDefinition fireRate = EnsureUpgrade(
                "Upgrade_FireRate", "upgrade_fire_rate", "射速强化", "射速 +12%",
                new[] { (StatType.FireRate, ModifierOperation.PercentAdd, 0.12f) }, maxStacks: 6,
                LoadSprite(PropsTexturePath, "Props_16"));

            UpgradeDefinition moveSpeed = EnsureUpgrade(
                "Upgrade_MoveSpeed", "upgrade_move_speed", "疾步", "移动速度 +8%",
                new[] { (StatType.MoveSpeed, ModifierOperation.PercentAdd, 0.08f) }, maxStacks: 5,
                LoadSprite(PropsTexturePath, "Props_18"));

            UpgradeDefinition reloadSpeed = EnsureUpgrade(
                "Upgrade_ReloadSpeed", "upgrade_reload_speed", "快速装填", "装弹速度 +15%",
                new[] { (StatType.ReloadSpeed, ModifierOperation.PercentAdd, 0.15f) }, maxStacks: 5,
                LoadSprite(PropsTexturePath, "Props_11"));

            UpgradeDefinition magazineSize = EnsureUpgrade(
                "Upgrade_MagazineSize", "upgrade_magazine_size", "扩容弹匣", "弹匣容量 +2",
                new[] { (StatType.MagazineSize, ModifierOperation.Flat, 2f) }, maxStacks: 4,
                LoadSprite(PropsTexturePath, "Props_14"));

            UpgradeDefinition critChance = EnsureUpgrade(
                "Upgrade_CritChance", "upgrade_crit_chance", "精准射击", "暴击率 +5%",
                new[] { (StatType.CritChance, ModifierOperation.Flat, 0.05f) }, maxStacks: 5,
                LoadSprite(PropsTexturePath, "Props_9"));

            UpgradeDefinition critDamage = EnsureUpgrade(
                "Upgrade_CritDamage", "upgrade_crit_damage", "致命一击", "暴击伤害 +25%",
                new[] { (StatType.CritDamage, ModifierOperation.Flat, 0.25f) }, maxStacks: 5,
                LoadSprite(PropsTexturePath, "Props_17"));

            UpgradeDefinition experienceGain = EnsureUpgrade(
                "Upgrade_ExperienceGain", "upgrade_experience_gain", "求知若渴", "经验获取 +15%",
                new[] { (StatType.ExperienceGain, ModifierOperation.PercentAdd, 0.15f) }, maxStacks: 3,
                LoadSprite(PropsTexturePath, "Props_12"));

            UpgradePoolConfig poolConfig = EnsureUpgradePool(
                new[]
                {
                    (maxHealth, 1.0f), (damage, 1.0f), (fireRate, 0.9f), (moveSpeed, 0.7f), (reloadSpeed, 0.8f),
                    (magazineSize, 0.7f), (critChance, 0.7f), (critDamage, 0.7f), (experienceGain, 0.6f)
                });

            // --- 3. 商品定义与目录 ---
            EnsureFolder(ShopFolder);
            WeaponDefinition pistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponPistolPath);
            WeaponDefinition rifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponRiflePath);
            WeaponDefinition shotgun = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponShotgunPath);

            ShopItemDefinition weaponRifle = EnsureWeaponShopItem(
                "ShopItem_Weapon_Rifle", "shop_weapon_rifle", "连发步枪", "三连发射击，可穿透 1 个敌人。", 45, rifle, LoadSprite(PropsTexturePath, "Props_0"));

            ShopItemDefinition weaponShotgun = EnsureWeaponShopItem(
                "ShopItem_Weapon_Shotgun", "shop_weapon_shotgun", "霰弹枪", "一次喷射 5 枚弹丸，近距离威力巨大。", 60, shotgun, LoadSprite(PropsTexturePath, "Props_1"));

            ShopItemDefinition ammoSmall = EnsureAmmoShopItem(
                "ShopItem_Ammo_Small", "shop_ammo_small", "备用弹药 ×15", "为当前武器补充 15 发备用弹药。", 8, 15, LoadSprite(PropsTexturePath, "Props_14"));

            ShopItemDefinition upgradeDamageShop = EnsureUpgradeShopItem(
                "ShopItem_Upgrade_Damage", "shop_upgrade_damage", "火力强化", "伤害永久 +15%。", 40, damage, LoadSprite(PropsTexturePath, "Props_13"));

            ShopItemDefinition upgradeMaxHealthShop = EnsureUpgradeShopItem(
                "ShopItem_Upgrade_MaxHealth", "shop_upgrade_max_health", "体质强化", "最大生命值永久 +20。", 30, maxHealth, LoadSprite(PropsTexturePath, "Props_10"));

            ShopCatalog catalog = EnsureCatalog(new List<ShopItemDefinition>
            {
                weaponRifle, weaponShotgun, ammoSmall, upgradeDamageShop, upgradeMaxHealthShop
            });

            // --- 4. Player 预制体接线 ---
            UpdatePlayerPrefab(playerConfig, pistol, poolConfig);

            // --- 5. Game 场景接线 ---
            UpdateGameScene(catalog);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage5Setup] 阶段五搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage5Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 1. PlayerConfig
    // ------------------------------------------------------------------

    private static PlayerConfig EnsurePlayerConfig()
    {
        EnsureFolder("Assets/ScriptableObjects/Characters");
        PlayerConfig config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<PlayerConfig>();
            AssetDatabase.CreateAsset(config, PlayerConfigPath);
        }

        SetInt(config, "baseMaxHealth", 100);
        SetFloat(config, "baseMoveSpeed", 4.5f);
        SetFloat(config, "baseDamageMultiplier", 1f);
        SetFloat(config, "baseFireRate", 1f);
        SetFloat(config, "baseReloadSpeed", 1f);
        SetInt(config, "baseMagazineBonus", 0);
        SetFloat(config, "baseCritChance", 0.05f);
        SetFloat(config, "baseCritDamage", 1.5f);
        SetFloat(config, "baseExperienceGain", 1f);
        EditorUtility.SetDirty(config);
        return config;
    }

    // ------------------------------------------------------------------
    // 2. 增幅定义与增幅池
    // ------------------------------------------------------------------

    private static UpgradeDefinition EnsureUpgrade(
        string assetName,
        string id,
        string displayName,
        string description,
        (StatType stat, ModifierOperation operation, float value)[] modifiers,
        int maxStacks,
        Sprite icon)
    {
        string assetPath = $"{UpgradesFolder}/{assetName}.asset";
        UpgradeDefinition definition = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>(assetPath);
        if (definition == null)
        {
            definition = ScriptableObject.CreateInstance<UpgradeDefinition>();
            AssetDatabase.CreateAsset(definition, assetPath);
        }

        var serialized = new SerializedObject(definition);
        serialized.FindProperty("id").stringValue = id;
        serialized.FindProperty("displayName").stringValue = displayName;
        serialized.FindProperty("description").stringValue = description;
        serialized.FindProperty("icon").objectReferenceValue = icon;
        serialized.FindProperty("maxStacks").intValue = maxStacks;

        SerializedProperty list = serialized.FindProperty("modifiers");
        list.arraySize = modifiers.Length;
        for (int i = 0; i < modifiers.Length; i++)
        {
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("stat").enumValueIndex = (int)modifiers[i].stat;
            element.FindPropertyRelative("operation").enumValueIndex = (int)modifiers[i].operation;
            element.FindPropertyRelative("value").floatValue = modifiers[i].value;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        return definition;
    }

    private static UpgradePoolConfig EnsureUpgradePool((UpgradeDefinition upgrade, float weight)[] entries)
    {
        UpgradePoolConfig config = AssetDatabase.LoadAssetAtPath<UpgradePoolConfig>(UpgradePoolPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<UpgradePoolConfig>();
            AssetDatabase.CreateAsset(config, UpgradePoolPath);
        }

        var serialized = new SerializedObject(config);
        SerializedProperty list = serialized.FindProperty("entries");
        list.arraySize = entries.Length;
        for (int i = 0; i < entries.Length; i++)
        {
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("upgrade").objectReferenceValue = entries[i].upgrade;
            element.FindPropertyRelative("weight").floatValue = entries[i].weight;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
        return config;
    }

    // ------------------------------------------------------------------
    // 3. 商品
    // ------------------------------------------------------------------

    private static ShopItemDefinition EnsureWeaponShopItem(string assetName, string id, string displayName, string description, int price, WeaponDefinition weapon, Sprite icon)
    {
        string assetPath = $"{ShopFolder}/{assetName}.asset";
        WeaponShopItem item = AssetDatabase.LoadAssetAtPath<WeaponShopItem>(assetPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<WeaponShopItem>();
            AssetDatabase.CreateAsset(item, assetPath);
        }

        SetShopItemBase(item, id, displayName, description, price, icon);
        SetObjectReference(item, "weapon", weapon);
        EditorUtility.SetDirty(item);
        return item;
    }

    private static ShopItemDefinition EnsureAmmoShopItem(string assetName, string id, string displayName, string description, int price, int ammoAmount, Sprite icon)
    {
        string assetPath = $"{ShopFolder}/{assetName}.asset";
        AmmoShopItem item = AssetDatabase.LoadAssetAtPath<AmmoShopItem>(assetPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<AmmoShopItem>();
            AssetDatabase.CreateAsset(item, assetPath);
        }

        SetShopItemBase(item, id, displayName, description, price, icon);
        SetInt(item, "ammoAmount", ammoAmount);
        EditorUtility.SetDirty(item);
        return item;
    }

    private static ShopItemDefinition EnsureUpgradeShopItem(string assetName, string id, string displayName, string description, int price, UpgradeDefinition upgrade, Sprite icon)
    {
        string assetPath = $"{ShopFolder}/{assetName}.asset";
        UpgradeShopItem item = AssetDatabase.LoadAssetAtPath<UpgradeShopItem>(assetPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<UpgradeShopItem>();
            AssetDatabase.CreateAsset(item, assetPath);
        }

        SetShopItemBase(item, id, displayName, description, price, icon);
        SetObjectReference(item, "upgrade", upgrade);
        EditorUtility.SetDirty(item);
        return item;
    }

    private static void SetShopItemBase(ShopItemDefinition item, string id, string displayName, string description, int price, Sprite icon)
    {
        SetString(item, "id", id);
        SetString(item, "displayName", displayName);
        SetString(item, "description", description);
        SetInt(item, "price", price);
        SetObjectReference(item, "icon", icon);
    }

    private static ShopCatalog EnsureCatalog(List<ShopItemDefinition> items)
    {
        ShopCatalog catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        var serialized = new SerializedObject(catalog);
        SerializedProperty list = serialized.FindProperty("items");
        list.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    // ------------------------------------------------------------------
    // 4. Player 预制体
    // ------------------------------------------------------------------

    private static void UpdatePlayerPrefab(PlayerConfig playerConfig, WeaponDefinition pistol, UpgradePoolConfig poolConfig)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(contents);

            // 阶段五起玩家初始只带手枪，步枪/霰弹枪改为商店购买
            var inventory = contents.GetComponent<WeaponInventory>();
            var inventorySerialized = new SerializedObject(inventory);
            SerializedProperty startingWeapons = inventorySerialized.FindProperty("startingWeapons");
            startingWeapons.arraySize = 1;
            startingWeapons.GetArrayElementAtIndex(0).objectReferenceValue = pistol;
            inventorySerialized.ApplyModifiedPropertiesWithoutUndo();

            // 初始金币 40：便于验证商店购买流程（可调为 0）
            var wallet = contents.GetComponent<Wallet>();
            if (wallet == null) wallet = contents.AddComponent<Wallet>();
            SetInt(wallet, "startingCoins", 40);

            // 玩家属性组件（基础值来自 PlayerConfig，最大生命同步给 CharacterHealth）
            var stats = contents.GetComponent<CharacterStats>();
            if (stats == null) stats = contents.AddComponent<CharacterStats>();
            var statsSerialized = new SerializedObject(stats);
            statsSerialized.FindProperty("config").objectReferenceValue = playerConfig;
            statsSerialized.FindProperty("linkedHealth").objectReferenceValue = contents.GetComponent<CharacterHealth>();
            statsSerialized.ApplyModifiedPropertiesWithoutUndo();

            // 把属性组件接到已有使用者
            SetObjectReference(contents.GetComponent<PlayerController>(), "stats", stats);
            SetObjectReference(contents.GetComponent<WeaponController>(), "stats", stats);
            SetObjectReference(contents.GetComponent<PlayerPickupCollector>(), "stats", stats);

            // 增幅管理器（升级三选一 + 商店增幅效果）；GameManager 运行时回退到场景实例
            var upgradeManager = contents.GetComponent<UpgradeManager>();
            if (upgradeManager == null) upgradeManager = contents.AddComponent<UpgradeManager>();
            var upgradeSerialized = new SerializedObject(upgradeManager);
            upgradeSerialized.FindProperty("poolConfig").objectReferenceValue = poolConfig;
            upgradeSerialized.FindProperty("experienceManager").objectReferenceValue = contents.GetComponent<UndeadSurvivor.Experience.ExperienceManager>();
            upgradeSerialized.FindProperty("characterStats").objectReferenceValue = stats;
            upgradeSerialized.FindProperty("offersPerLevel").intValue = 3;
            upgradeSerialized.FindProperty("randomSeed").intValue = 0;
            upgradeSerialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ------------------------------------------------------------------
    // 5. Game 场景：ShopManager 与临时 UI
    // ------------------------------------------------------------------

    private static void UpdateGameScene(ShopCatalog catalog)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        GameObject playerGo = GameObject.Find("Player");
        if (playerGo == null)
        {
            throw new InvalidOperationException("Game 场景中找不到 Player。");
        }

        // --- ShopManager ---
        var shopGo = FindOrCreate("ShopManager");
        var shopManager = shopGo.GetComponent<ShopManager>();
        if (shopManager == null) shopManager = shopGo.AddComponent<ShopManager>();

        var shopSerialized = new SerializedObject(shopManager);
        shopSerialized.FindProperty("catalog").objectReferenceValue = catalog;
        shopSerialized.FindProperty("wallet").objectReferenceValue = playerGo.GetComponent<Wallet>();
        shopSerialized.FindProperty("weaponInventory").objectReferenceValue = playerGo.GetComponent<WeaponInventory>();
        shopSerialized.FindProperty("upgradeManager").objectReferenceValue = playerGo.GetComponent<UpgradeManager>();
        shopSerialized.FindProperty("characterStats").objectReferenceValue = playerGo.GetComponent<CharacterStats>();
        shopSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- 临时阶段五交互层（阶段七删除） ---
        var managerGo = GameObject.Find("GameManager");
        if (managerGo != null)
        {
            var overlay = managerGo.GetComponent<DebugStage5Overlay>();
            if (overlay == null) overlay = managerGo.AddComponent<DebugStage5Overlay>();

            var overlaySerialized = new SerializedObject(overlay);
            overlaySerialized.FindProperty("gameManager").objectReferenceValue = managerGo.GetComponent<UndeadSurvivor.Core.GameManager>();
            overlaySerialized.FindProperty("upgradeManager").objectReferenceValue = playerGo.GetComponent<UpgradeManager>();
            overlaySerialized.FindProperty("shopManager").objectReferenceValue = shopManager;
            overlaySerialized.FindProperty("shopKey").intValue = (int)KeyCode.B;
            overlaySerialized.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
    }

    private static GameObject FindOrCreate(string objectName)
    {
        GameObject go = GameObject.Find(objectName);
        return go != null ? go : new GameObject(objectName);
    }

    // ------------------------------------------------------------------
    // 通用辅助
    // ------------------------------------------------------------------

    private static Sprite LoadSprite(string texturePath, string spriteName)
    {
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(texturePath)
            .OfType<Sprite>()
            .FirstOrDefault(item => item.name == spriteName);

        if (sprite == null)
        {
            Debug.LogWarning($"[Stage5Setup] 在 {texturePath} 中找不到 Sprite：{spriteName}");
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

    private static SerializedProperty Find(object target, string fieldName)
    {
        var serialized = new SerializedObject((UnityEngine.Object)target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage5Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
        }

        return property;
    }

    private static void SetObjectReference(object target, string fieldName, UnityEngine.Object value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.objectReferenceValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetInt(object target, string fieldName, int value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.intValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(object target, string fieldName, float value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.floatValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetString(object target, string fieldName, string value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.stringValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
}

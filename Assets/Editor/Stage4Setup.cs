using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Spawning;
using UndeadSurvivor.UI;
using UndeadSurvivor.Waves;

/// <summary>
/// 阶段四一次性搭建脚本（Unity 菜单 Tools/Stage4/Setup Project 或批处理 -executeMethod Stage4Setup.Run）。
/// 负责：生成三种拾取物预制体 → 创建掉落表/经验曲线/波次成长/波次配置资产 → 关联敌人掉落表
/// → 更新 Player 预制体（Wallet / ExperienceManager / PlayerPickupCollector）
/// → 更新 Game 场景（移除临时刷怪器、扩充对象池、新增 SpawnManager / WaveManager / DropManager、更新 HUD 引用）。
/// 可重复执行（幂等）；只用于搭建资产，不属于运行时逻辑。
/// </summary>
public static class Stage4Setup
{
    private const string LitMaterialPath = "Assets/Settings/Sprite_Lit.mat";
    private const string PropsTexturePath = "Assets/Art/Weapons/Props.png";
    private const string EnemyDefinitionPath = "Assets/ScriptableObjects/Enemies/Enemy_Basic.asset";

    private const string WeaponPistolPath = "Assets/ScriptableObjects/Weapons/Weapon_Pistol.asset";
    private const string WeaponRiflePath = "Assets/ScriptableObjects/Weapons/Weapon_Rifle.asset";
    private const string WeaponShotgunPath = "Assets/ScriptableObjects/Weapons/Weapon_Shotgun.asset";

    private const string PickupsFolder = "Assets/Prefabs/Drops";
    private const string CoinPrefabPath = "Assets/Prefabs/Drops/Pickup_Coin.prefab";
    private const string ExperiencePrefabPath = "Assets/Prefabs/Drops/Pickup_Experience.prefab";
    private const string AmmoPrefabPath = "Assets/Prefabs/Drops/Pickup_Ammo.prefab";

    private const string WaveConfigPath = "Assets/ScriptableObjects/Waves/WaveConfig.asset";
    private const string WaveScalingPath = "Assets/ScriptableObjects/Waves/WaveScalingConfig.asset";
    private const string DropTablePath = "Assets/ScriptableObjects/Drops/DropTable_Basic.asset";
    private const string LevelCurvePath = "Assets/ScriptableObjects/Experience/LevelCurveConfig.asset";

    private const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
    private const string GameScenePath = "Assets/Scenes/Game.unity";

    [MenuItem("Tools/Stage4/Setup Project")]
    public static void Run()
    {
        try
        {
            AssetDatabase.Refresh();

            Material litMaterial = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
            if (litMaterial == null)
            {
                throw new InvalidOperationException($"找不到材质 {LitMaterialPath}，请先执行阶段二搭建。");
            }

            // --- 1. 拾取物预制体 ---
            EnsureFolder(PickupsFolder);
            Sprite coinSprite = LoadSprite(PropsTexturePath, "Props_12");       // 底部黄色圆币
            Sprite experienceSprite = LoadSprite(PropsTexturePath, "Props_9");  // 橙色小宝石
            Sprite ammoSprite = LoadSprite(PropsTexturePath, "Props_14");       // 红色弹药箱

            GameObject coinPrefab = EnsurePickupPrefab(CoinPrefabPath, "Pickup_Coin", coinSprite, PickupType.Coin, 0.65f, litMaterial);
            GameObject experiencePrefab = EnsurePickupPrefab(ExperiencePrefabPath, "Pickup_Experience", experienceSprite, PickupType.Experience, 0.8f, litMaterial);
            GameObject ammoPrefab = EnsurePickupPrefab(AmmoPrefabPath, "Pickup_Ammo", ammoSprite, PickupType.Ammo, 0.65f, litMaterial);

            // --- 2. 数据资产 ---
            LevelCurveConfig levelCurve = EnsureLevelCurve();
            WaveScalingConfig scaling = EnsureWaveScaling();
            EnemyDefinition basicEnemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyDefinitionPath);
            DropTable dropTable = EnsureDropTable();

            if (basicEnemy != null)
            {
                SetObjectReference(basicEnemy, "dropTable", dropTable);
                EditorUtility.SetDirty(basicEnemy);
            }

            EnsureWaveConfig(basicEnemy);

            // --- 3. 修正武器图标（手枪 / 步枪 / 霰弹枪） ---
            SetObjectReference(AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponPistolPath), "icon", LoadSprite(PropsTexturePath, "Props_2"));
            SetObjectReference(AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponRiflePath), "icon", LoadSprite(PropsTexturePath, "Props_0"));
            SetObjectReference(AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponShotgunPath), "icon", LoadSprite(PropsTexturePath, "Props_1"));

            // --- 4. Player 预制体：钱包 / 经验 / 拾取收集器 ---
            UpdatePlayerPrefab(levelCurve);

            // --- 5. Game 场景接线 ---
            UpdateGameScene(
                basicEnemy,
                coinPrefab,
                experiencePrefab,
                ammoPrefab,
                scaling,
                AssetDatabase.LoadAssetAtPath<WaveConfig>(WaveConfigPath));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage4Setup] 阶段四搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage4Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 1. 拾取物预制体
    // ------------------------------------------------------------------

    private static GameObject EnsurePickupPrefab(string prefabPath, string objectName, Sprite sprite, PickupType type, float scale, Material litMaterial)
    {
        var go = new GameObject(objectName);
        go.transform.localScale = new Vector3(scale, scale, 1f);

        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.sharedMaterial = litMaterial;
        spriteRenderer.sortingOrder = 5;

        var pickup = go.AddComponent<Pickup>();
        SetEnum(pickup, "type", (int)type);
        SetFloat(pickup, "magnetRadius", 1.8f);
        SetFloat(pickup, "collectRadius", 0.55f);
        SetFloat(pickup, "magnetSpeed", 6f);
        SetFloat(pickup, "maxLifetime", 25f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    // ------------------------------------------------------------------
    // 2. 数据资产
    // ------------------------------------------------------------------

    private static LevelCurveConfig EnsureLevelCurve()
    {
        EnsureFolder("Assets/ScriptableObjects/Experience");
        LevelCurveConfig asset = AssetDatabase.LoadAssetAtPath<LevelCurveConfig>(LevelCurvePath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<LevelCurveConfig>();
            AssetDatabase.CreateAsset(asset, LevelCurvePath);
        }

        SetInt(asset, "baseExperience", 20);
        SetInt(asset, "experienceGrowthPerLevel", 15);
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static WaveScalingConfig EnsureWaveScaling()
    {
        EnsureFolder("Assets/ScriptableObjects/Waves");
        WaveScalingConfig asset = AssetDatabase.LoadAssetAtPath<WaveScalingConfig>(WaveScalingPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<WaveScalingConfig>();
            AssetDatabase.CreateAsset(asset, WaveScalingPath);
        }

        SetFloat(asset, "healthGrowthPerWave", 0.12f);
        SetFloat(asset, "damageGrowthPerWave", 0.08f);
        SetFloat(asset, "moveSpeedGrowthPerWave", 0.03f);
        SetFloat(asset, "moveSpeedGrowthCap", 0.5f);
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static DropTable EnsureDropTable()
    {
        EnsureFolder("Assets/ScriptableObjects/Drops");
        DropTable table = AssetDatabase.LoadAssetAtPath<DropTable>(DropTablePath);
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<DropTable>();
            AssetDatabase.CreateAsset(table, DropTablePath);
        }

        var serialized = new SerializedObject(table);
        SerializedProperty entries = serialized.FindProperty("entries");
        entries.arraySize = 3;

        // 金币：必掉 1~3
        SerializedProperty coin = entries.GetArrayElementAtIndex(0);
        coin.FindPropertyRelative("type").enumValueIndex = (int)PickupType.Coin;
        coin.FindPropertyRelative("minAmount").intValue = 1;
        coin.FindPropertyRelative("maxAmount").intValue = 3;
        coin.FindPropertyRelative("chance").floatValue = 1f;

        // 经验：90% 掉 2~5
        SerializedProperty experience = entries.GetArrayElementAtIndex(1);
        experience.FindPropertyRelative("type").enumValueIndex = (int)PickupType.Experience;
        experience.FindPropertyRelative("minAmount").intValue = 2;
        experience.FindPropertyRelative("maxAmount").intValue = 5;
        experience.FindPropertyRelative("chance").floatValue = 0.9f;

        // 弹药：25% 掉 2~4
        SerializedProperty ammo = entries.GetArrayElementAtIndex(2);
        ammo.FindPropertyRelative("type").enumValueIndex = (int)PickupType.Ammo;
        ammo.FindPropertyRelative("minAmount").intValue = 2;
        ammo.FindPropertyRelative("maxAmount").intValue = 4;
        ammo.FindPropertyRelative("chance").floatValue = 0.25f;

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(table);
        return table;
    }

    private static void EnsureWaveConfig(EnemyDefinition basicEnemy)
    {
        EnsureFolder("Assets/ScriptableObjects/Waves");
        WaveConfig asset = AssetDatabase.LoadAssetAtPath<WaveConfig>(WaveConfigPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<WaveConfig>();
            AssetDatabase.CreateAsset(asset, WaveConfigPath);
        }

        var serialized = new SerializedObject(asset);

        SerializedProperty counts = serialized.FindProperty("explicitWaveCounts");
        counts.arraySize = 5;
        int[] values = { 10, 15, 20, 25, 30 };
        for (int i = 0; i < values.Length; i++)
        {
            counts.GetArrayElementAtIndex(i).intValue = values[i];
        }

        serialized.FindProperty("enemiesAddedPerWave").intValue = 5;
        serialized.FindProperty("initialDelay").floatValue = 1f;
        serialized.FindProperty("spawnInterval").floatValue = 0.6f;
        serialized.FindProperty("restDuration").floatValue = 8f;
        serialized.FindProperty("specialWaveInterval").intValue = 5;
        serialized.FindProperty("enableSpecialWaves").boolValue = true;

        SerializedProperty pool = serialized.FindProperty("enemyPool");
        pool.arraySize = basicEnemy != null ? 1 : 0;
        if (basicEnemy != null)
        {
            SerializedProperty group = pool.GetArrayElementAtIndex(0);
            group.FindPropertyRelative("enemy").objectReferenceValue = basicEnemy;
            group.FindPropertyRelative("minWave").intValue = 1;
            group.FindPropertyRelative("weight").floatValue = 1f;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }

    // ------------------------------------------------------------------
    // 3. Player 预制体
    // ------------------------------------------------------------------

    private static void UpdatePlayerPrefab(LevelCurveConfig levelCurve)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(contents);

            var wallet = contents.GetComponent<Wallet>();
            if (wallet == null) wallet = contents.AddComponent<Wallet>();
            SetInt(wallet, "startingCoins", 0);

            var experience = contents.GetComponent<ExperienceManager>();
            if (experience == null) experience = contents.AddComponent<ExperienceManager>();
            SetObjectReference(experience, "curveConfig", levelCurve);

            var collector = contents.GetComponent<PlayerPickupCollector>();
            if (collector == null) collector = contents.AddComponent<PlayerPickupCollector>();
            SetObjectReference(collector, "wallet", wallet);
            SetObjectReference(collector, "experienceManager", experience);
            SetObjectReference(collector, "weaponInventory", contents.GetComponent<WeaponInventory>());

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
        EnemyDefinition basicEnemy,
        GameObject coinPrefab,
        GameObject experiencePrefab,
        GameObject ammoPrefab,
        WaveScalingConfig scaling,
        WaveConfig waveConfig)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // 移除阶段三临时刷怪器（其脚本已删除）
        GameObject legacySpawner = GameObject.Find("DevEnemySpawner");
        if (legacySpawner != null)
        {
            UnityEngine.Object.DestroyImmediate(legacySpawner);
        }

        GameObject playerGo = GameObject.Find("Player");
        if (playerGo == null)
        {
            throw new InvalidOperationException("Game 场景中找不到 Player。");
        }

        Transform playerTransform = playerGo.transform;
        GameObject enemyPrefab = basicEnemy != null ? basicEnemy.Prefab : null;
        GameObject bulletPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Projectiles/Bullet.prefab");

        // --- PoolManager：敌人 / 子弹 / 三种拾取物 ---
        var poolGo = GameObject.Find("PoolManager");
        if (poolGo == null) poolGo = new GameObject("PoolManager");
        PoolManager poolManager = poolGo.GetComponent<PoolManager>();
        if (poolManager == null) poolManager = poolGo.AddComponent<PoolManager>();

        var poolSerialized = new SerializedObject(poolManager);
        SerializedProperty entries = poolSerialized.FindProperty("entries");
        entries.arraySize = 5;

        SetPoolEntry(entries.GetArrayElementAtIndex(0), enemyPrefab, 8, 32);
        SetPoolEntry(entries.GetArrayElementAtIndex(1), bulletPrefab, 32, 128);
        SetPoolEntry(entries.GetArrayElementAtIndex(2), coinPrefab, 16, 64);
        SetPoolEntry(entries.GetArrayElementAtIndex(3), experiencePrefab, 16, 64);
        SetPoolEntry(entries.GetArrayElementAtIndex(4), ammoPrefab, 8, 32);
        poolSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- SpawnManager ---
        var spawnGo = FindOrCreate("SpawnManager");
        var spawnManager = spawnGo.GetComponent<SpawnManager>();
        if (spawnManager == null) spawnManager = spawnGo.AddComponent<SpawnManager>();

        var spawnSerialized = new SerializedObject(spawnManager);
        spawnSerialized.FindProperty("playerTarget").objectReferenceValue = playerTransform;
        spawnSerialized.FindProperty("scalingConfig").objectReferenceValue = scaling;
        spawnSerialized.FindProperty("spawnPointProvider.spawnBounds").rectValue = new Rect(-15f, -8f, 30f, 16f);
        spawnSerialized.FindProperty("spawnPointProvider.edgeInset").floatValue = 0.6f;
        spawnSerialized.FindProperty("spawnPointProvider.minDistanceFromTarget").floatValue = 4f;
        spawnSerialized.FindProperty("spawnPointProvider.maxAttempts").intValue = 8;
        spawnSerialized.FindProperty("randomSeed").intValue = 0;
        spawnSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- WaveManager ---
        var waveGo = FindOrCreate("WaveManager");
        var waveManager = waveGo.GetComponent<WaveManager>();
        if (waveManager == null) waveManager = waveGo.AddComponent<WaveManager>();

        var gameManagerGo = GameObject.Find("GameManager");
        var gameManager = gameManagerGo != null ? gameManagerGo.GetComponent<GameManager>() : null;

        var waveSerialized = new SerializedObject(waveManager);
        waveSerialized.FindProperty("config").objectReferenceValue = waveConfig;
        waveSerialized.FindProperty("spawnManager").objectReferenceValue = spawnManager;
        waveSerialized.FindProperty("gameManager").objectReferenceValue = gameManager;
        waveSerialized.FindProperty("autoStart").boolValue = true;
        waveSerialized.FindProperty("randomSeed").intValue = 0;
        waveSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- DropManager ---
        var dropGo = FindOrCreate("DropManager");
        var dropManager = dropGo.GetComponent<DropManager>();
        if (dropManager == null) dropManager = dropGo.AddComponent<DropManager>();

        var dropSerialized = new SerializedObject(dropManager);
        dropSerialized.FindProperty("pickupTarget").objectReferenceValue = playerTransform;
        dropSerialized.FindProperty("pickupCollector").objectReferenceValue = playerGo.GetComponent<PlayerPickupCollector>();
        dropSerialized.FindProperty("coinPrefab").objectReferenceValue = coinPrefab;
        dropSerialized.FindProperty("experiencePrefab").objectReferenceValue = experiencePrefab;
        dropSerialized.FindProperty("ammoPrefab").objectReferenceValue = ammoPrefab;
        dropSerialized.FindProperty("randomSeed").intValue = 0;
        dropSerialized.FindProperty("dropScatterRadius").floatValue = 0.35f;
        dropSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- DebugHud 引用补齐（阶段七删除） ---
        var debugHud = UnityEngine.Object.FindObjectOfType<DebugHud>();
        if (debugHud != null)
        {
            var hudSerialized = new SerializedObject(debugHud);
            hudSerialized.FindProperty("gameManager").objectReferenceValue = gameManager;
            hudSerialized.FindProperty("playerHealth").objectReferenceValue = playerGo.GetComponent<UndeadSurvivor.Characters.CharacterHealth>();
            hudSerialized.FindProperty("weaponInventory").objectReferenceValue = playerGo.GetComponent<WeaponInventory>();
            hudSerialized.FindProperty("wallet").objectReferenceValue = playerGo.GetComponent<Wallet>();
            hudSerialized.FindProperty("experienceManager").objectReferenceValue = playerGo.GetComponent<ExperienceManager>();
            hudSerialized.FindProperty("waveManager").objectReferenceValue = waveManager;
            hudSerialized.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
    }

    private static void SetPoolEntry(SerializedProperty entry, GameObject prefab, int prewarmCount, int maxSize)
    {
        entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        entry.FindPropertyRelative("prewarmCount").intValue = prewarmCount;
        entry.FindPropertyRelative("maxSize").intValue = maxSize;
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
            Debug.LogWarning($"[Stage4Setup] 在 {texturePath} 中找不到 Sprite：{spriteName}");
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
            Debug.LogError($"[Stage4Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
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

    private static void SetEnum(object target, string fieldName, int value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.enumValueIndex = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
}

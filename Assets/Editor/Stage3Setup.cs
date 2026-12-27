using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.UI;
using UndeadSurvivor.Utilities;

/// <summary>
/// 阶段三一次性搭建脚本（Unity 菜单 Tools/Stage3/Setup Project 或批处理 -executeMethod Stage3Setup.Run）。
/// 负责：生成子弹占位贴图与预制体 → 生成 3 把枪的 WeaponDefinition → 生成敌人预制体与 EnemyDefinition
/// → 更新 Player 预制体（加入武器背包/控制器，移除阶段二临时探针）→ 更新 Game 场景（PoolManager、临时刷怪器、HUD 引用）。
/// 可重复执行（幂等）；只用于搭建资产，不属于运行时逻辑。
/// </summary>
public static class Stage3Setup
{
    private const string LitMaterialPath = "Assets/Settings/Sprite_Lit.mat";
    private const string PropsTexturePath = "Assets/Art/Weapons/Props.png";
    private const string EnemyTexturePath = "Assets/Art/Enemies/Enemy 1.png";

    private const string BulletTexturePath = "Assets/Art/Projectiles/Bullet_Placeholder.png";
    private const string BulletPrefabPath = "Assets/Prefabs/Projectiles/Bullet.prefab";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemies/Enemy_Basic.prefab";
    private const string EnemyDefinitionPath = "Assets/ScriptableObjects/Enemies/Enemy_Basic.asset";
    private const string WeaponsFolder = "Assets/ScriptableObjects/Weapons";
    private const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    private const string EnemyAnimatorPath = "Assets/Animations/Enemies/Enemy.controller";

    [MenuItem("Tools/Stage3/Setup Project")]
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

            Sprite bulletSprite = EnsureBulletSprite();
            GameObject bulletPrefab = EnsureBulletPrefab(litMaterial, bulletSprite);

            WeaponDefinition pistol = EnsureWeaponDefinition(
                "Weapon_Pistol", "Pistol", "pistol", "可靠的单发手枪，弹药充足。",
                FirePattern.Single, LoadSprite(PropsTexturePath, "Props_1"),
                baseDamage: 12f, fireInterval: 0.22f, magazineSize: 10, reloadTime: 1.2f,
                range: 11f, projectileSpeed: 16f, pierceCount: 0,
                projectilesPerShot: 1, spreadAngle: 0f, burstCount: 1, burstInterval: 0.05f,
                startingReserveAmmo: 80, maxReserveAmmo: 160,
                bulletPrefab, hitRadius: 0.12f);

            WeaponDefinition rifle = EnsureWeaponDefinition(
                "Weapon_Rifle", "Rifle", "rifle", "三连发步枪，适合中远距离压制。",
                FirePattern.Burst, LoadSprite(PropsTexturePath, "Props_0"),
                baseDamage: 9f, fireInterval: 0.34f, magazineSize: 24, reloadTime: 1.6f,
                range: 13f, projectileSpeed: 20f, pierceCount: 1,
                projectilesPerShot: 1, spreadAngle: 0f, burstCount: 3, burstInterval: 0.06f,
                startingReserveAmmo: 90, maxReserveAmmo: 180,
                bulletPrefab, hitRadius: 0.12f);

            WeaponDefinition shotgun = EnsureWeaponDefinition(
                "Weapon_Shotgun", "Shotgun", "shotgun", "近距离散射霰弹，一次五发。",
                FirePattern.Spread, LoadSprite(PropsTexturePath, "Props_2"),
                baseDamage: 7f, fireInterval: 0.75f, magazineSize: 6, reloadTime: 1.9f,
                range: 7.5f, projectileSpeed: 14f, pierceCount: 0,
                projectilesPerShot: 5, spreadAngle: 32f, burstCount: 1, burstInterval: 0.05f,
                startingReserveAmmo: 36, maxReserveAmmo: 72,
                bulletPrefab, hitRadius: 0.12f);

            GameObject enemyPrefab = EnsureEnemyPrefab(litMaterial);
            EnsureEnemyDefinition(enemyPrefab);

            UpdatePlayerPrefab(pistol, rifle, shotgun);

            EnemyDefinition enemyDefinition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyDefinitionPath);
            UpdateGameScene(enemyDefinition, enemyPrefab, bulletPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage3Setup] 阶段三搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage3Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 1. 子弹占位贴图 + 预制体
    // ------------------------------------------------------------------

    /// <summary>
    /// 生成子弹占位图（8x4 像素，暖黄色弹体 + 白色弹芯）。
    /// 标注：素材包未提供子弹帧，这里生成最小占位图；后续有正式素材时替换该 PNG 即可（GUID 可保留）。
    /// </summary>
    private static Sprite EnsureBulletSprite()
    {
        EnsureFolder("Assets/Art/Projectiles");

        if (!File.Exists(BulletTexturePath))
        {
            const int width = 8;
            const int height = 4;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color body = new Color(1f, 0.78f, 0.25f, 1f);
            Color core = new Color(1f, 1f, 0.92f, 1f);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isTip = x >= width - 2;
                    bool isEdgeRow = y == 0 || y == height - 1;
                    Color color = isTip || (x >= 2 && x <= width - 3 && !isEdgeRow) ? core : body;
                    if (isEdgeRow && x < 2)
                    {
                        color = body;
                    }

                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply();
            File.WriteAllBytes(BulletTexturePath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(BulletTexturePath, ImportAssetOptions.ForceUpdate);
        }

        TextureImporter importer = AssetImporter.GetAtPath(BulletTexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(BulletTexturePath);
    }

    private static GameObject EnsureBulletPrefab(Material litMaterial, Sprite bulletSprite)
    {
        EnsureFolder("Assets/Prefabs/Projectiles");

        var go = new GameObject("Bullet");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = bulletSprite;
        spriteRenderer.sharedMaterial = litMaterial;
        spriteRenderer.sortingOrder = 20;
        go.AddComponent<Projectile>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, BulletPrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    // ------------------------------------------------------------------
    // 2. 武器配置资产
    // ------------------------------------------------------------------

    private static WeaponDefinition EnsureWeaponDefinition(
        string assetName, string displayName, string id, string description,
        FirePattern pattern, Sprite icon,
        float baseDamage, float fireInterval, int magazineSize, float reloadTime,
        float range, float projectileSpeed, int pierceCount,
        int projectilesPerShot, float spreadAngle, int burstCount, float burstInterval,
        int startingReserveAmmo, int maxReserveAmmo,
        GameObject projectilePrefab, float hitRadius)
    {
        EnsureFolder(WeaponsFolder);
        string assetPath = $"{WeaponsFolder}/{assetName}.asset";
        WeaponDefinition definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(assetPath);
        if (definition == null)
        {
            definition = ScriptableObject.CreateInstance<WeaponDefinition>();
            AssetDatabase.CreateAsset(definition, assetPath);
        }

        SetString(definition, "id", id);
        SetString(definition, "displayName", displayName);
        SetString(definition, "description", description);
        SetObjectReference(definition, "icon", icon);
        SetFloat(definition, "baseDamage", baseDamage);
        SetFloat(definition, "fireInterval", fireInterval);
        SetInt(definition, "magazineSize", magazineSize);
        SetFloat(definition, "reloadTime", reloadTime);
        SetFloat(definition, "range", range);
        SetFloat(definition, "projectileSpeed", projectileSpeed);
        SetInt(definition, "pierceCount", pierceCount);
        SetEnum(definition, "firePattern", (int)pattern);
        SetInt(definition, "projectilesPerShot", projectilesPerShot);
        SetFloat(definition, "spreadAngle", spreadAngle);
        SetInt(definition, "burstCount", burstCount);
        SetFloat(definition, "burstInterval", burstInterval);
        SetInt(definition, "startingReserveAmmo", startingReserveAmmo);
        SetInt(definition, "maxReserveAmmo", maxReserveAmmo);
        SetObjectReference(definition, "projectilePrefab", projectilePrefab);
        SetFloat(definition, "projectileHitRadius", hitRadius);

        EditorUtility.SetDirty(definition);
        return definition;
    }

    // ------------------------------------------------------------------
    // 3. 敌人预制体 + 配置资产
    // ------------------------------------------------------------------

    private static GameObject EnsureEnemyPrefab(Material litMaterial)
    {
        EnsureFolder("Assets/Prefabs/Enemies");

        var go = new GameObject("Enemy_Basic");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = LoadSprite(EnemyTexturePath, "Enemy 1_0");
        spriteRenderer.sharedMaterial = litMaterial;
        spriteRenderer.sortingOrder = 9;

        var animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(EnemyAnimatorPath);
        animator.applyRootMotion = false;

        var body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        var collider = go.AddComponent<CircleCollider2D>();
        collider.isTrigger = true; // 敌人不参与物理阻挡；只用于子弹命中检测
        collider.radius = 0.3f;
        collider.offset = new Vector2(0f, 0.35f);

        var health = go.AddComponent<CharacterHealth>();
        SetInt(health, "maxHealth", 30);

        var stateController = go.AddComponent<CharacterStateController>();
        SetObjectReference(stateController, "health", health);

        var animation = go.AddComponent<CharacterAnimation>();
        SetObjectReference(animation, "animator", animator);
        SetObjectReference(animation, "spriteRenderer", spriteRenderer);

        var stats = go.AddComponent<EnemyStats>();
        var movement = go.AddComponent<EnemyMovement>();
        var attack = go.AddComponent<EnemyAttack>();

        var enemyHealth = go.AddComponent<EnemyHealth>();
        SetObjectReference(enemyHealth, "health", health);
        SetObjectReference(enemyHealth, "bodyCollider", collider);

        var controller = go.AddComponent<EnemyController>();
        SetObjectReference(controller, "stats", stats);
        SetObjectReference(controller, "movement", movement);
        SetObjectReference(controller, "attack", attack);
        SetObjectReference(controller, "enemyHealth", enemyHealth);
        SetObjectReference(controller, "health", health);
        SetObjectReference(controller, "stateController", stateController);
        SetObjectReference(controller, "characterAnimation", animation);
        SetFloat(controller, "deathDespawnDelay", 0.5f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, EnemyPrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    private static void EnsureEnemyDefinition(GameObject enemyPrefab)
    {
        EnsureFolder("Assets/ScriptableObjects");
        EnsureFolder("Assets/ScriptableObjects/Enemies");

        EnemyDefinition definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyDefinitionPath);
        if (definition == null)
        {
            definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            AssetDatabase.CreateAsset(definition, EnemyDefinitionPath);
        }

        SetString(definition, "id", "enemy_basic");
        SetString(definition, "displayName", "Basic Enemy");
        SetObjectReference(definition, "prefab", enemyPrefab);
        SetInt(definition, "maxHealth", 30);
        SetFloat(definition, "moveSpeed", 1.8f);
        SetFloat(definition, "attackDamage", 10f);
        SetFloat(definition, "attackInterval", 1f);
        SetFloat(definition, "attackRange", 0.9f);

        EditorUtility.SetDirty(definition);
    }

    // ------------------------------------------------------------------
    // 4. 更新 Player 预制体
    // ------------------------------------------------------------------

    private static void UpdatePlayerPrefab(WeaponDefinition pistol, WeaponDefinition rifle, WeaponDefinition shotgun)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            // 清理阶段二临时组件（DevDamageProbe 脚本已删除，预制体上会残留 Missing Script）
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(contents);

            WeaponInventory inventory = contents.GetComponent<WeaponInventory>();
            if (inventory == null)
            {
                inventory = contents.AddComponent<WeaponInventory>();
            }

            var inventorySerialized = new SerializedObject(inventory);
            SerializedProperty startingWeapons = inventorySerialized.FindProperty("startingWeapons");
            startingWeapons.arraySize = 3;
            startingWeapons.GetArrayElementAtIndex(0).objectReferenceValue = pistol;
            startingWeapons.GetArrayElementAtIndex(1).objectReferenceValue = rifle;
            startingWeapons.GetArrayElementAtIndex(2).objectReferenceValue = shotgun;
            inventorySerialized.ApplyModifiedPropertiesWithoutUndo();

            WeaponController weaponController = contents.GetComponent<WeaponController>();
            if (weaponController == null)
            {
                weaponController = contents.AddComponent<WeaponController>();
            }

            SetObjectReference(weaponController, "inventory", inventory);
            SetObjectReference(weaponController, "input", contents.GetComponent<PlayerInputReader>());
            SetObjectReference(weaponController, "characterAnimation", contents.GetComponent<CharacterAnimation>());

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ------------------------------------------------------------------
    // 5. 更新 Game 场景：PoolManager、临时刷怪器、HUD 引用
    // ------------------------------------------------------------------

    private static void UpdateGameScene(EnemyDefinition enemyDefinition, GameObject enemyPrefab, GameObject bulletPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // --- PoolManager ---
        var poolGo = GameObject.Find("PoolManager");
        if (poolGo == null)
        {
            poolGo = new GameObject("PoolManager");
        }

        PoolManager poolManager = poolGo.GetComponent<PoolManager>();
        if (poolManager == null)
        {
            poolManager = poolGo.AddComponent<PoolManager>();
        }

        var poolSerialized = new SerializedObject(poolManager);
        SerializedProperty entries = poolSerialized.FindProperty("entries");
        entries.arraySize = 2;

        SerializedProperty enemyEntry = entries.GetArrayElementAtIndex(0);
        enemyEntry.FindPropertyRelative("prefab").objectReferenceValue = enemyPrefab;
        enemyEntry.FindPropertyRelative("prewarmCount").intValue = 8;
        enemyEntry.FindPropertyRelative("maxSize").intValue = 32;

        SerializedProperty bulletEntry = entries.GetArrayElementAtIndex(1);
        bulletEntry.FindPropertyRelative("prefab").objectReferenceValue = bulletPrefab;
        bulletEntry.FindPropertyRelative("prewarmCount").intValue = 32;
        bulletEntry.FindPropertyRelative("maxSize").intValue = 128;

        poolSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- 临时刷怪器（阶段四删除） ---
        GameObject playerGo = GameObject.Find("Player");
        var spawnerGo = GameObject.Find("DevEnemySpawner");
        if (spawnerGo == null)
        {
            spawnerGo = new GameObject("DevEnemySpawner");
        }

        DevEnemySpawner spawner = spawnerGo.GetComponent<DevEnemySpawner>();
        if (spawner == null)
        {
            spawner = spawnerGo.AddComponent<DevEnemySpawner>();
        }

        SetObjectReference(spawner, "enemyDefinition", enemyDefinition);
        if (playerGo != null)
        {
            SetObjectReference(spawner, "target", playerGo.transform);
        }

        // --- DebugHud 绑定武器背包（阶段七删除） ---
        var debugHud = UnityEngine.Object.FindObjectOfType<DebugHud>();
        if (debugHud != null && playerGo != null)
        {
            SetObjectReference(debugHud, "weaponInventory", playerGo.GetComponent<WeaponInventory>());
            SetObjectReference(debugHud, "playerHealth", playerGo.GetComponent<CharacterHealth>());
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
    }

    // ------------------------------------------------------------------
    // 6. 通用辅助
    // ------------------------------------------------------------------

    private static Sprite LoadSprite(string texturePath, string spriteName)
    {
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(texturePath)
            .OfType<Sprite>()
            .FirstOrDefault(item => item.name == spriteName);

        if (sprite == null)
        {
            Debug.LogWarning($"[Stage3Setup] 在 {texturePath} 中找不到 Sprite：{spriteName}");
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
            Debug.LogError($"[Stage3Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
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

    private static void SetEnum(object target, string fieldName, int value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.enumValueIndex = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
}

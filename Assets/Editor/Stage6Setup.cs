using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UndeadSurvivor.Core;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Treasure;
using UndeadSurvivor.UI;

/// <summary>
/// 阶段六一次性搭建脚本（Unity 菜单 Tools/Stage6/Setup Project 或批处理 -executeMethod Stage6Setup.Run）。
/// 负责：生成宝箱拾取物预制体 → 扩充对象池（宝箱）→ 场景新增 TreasureManager 与临时宝箱界面 DebugStage6Overlay。
/// 可重复执行（幂等）；只用于搭建资产，不属于运行时逻辑。
/// </summary>
public static class Stage6Setup
{
    private const string LitMaterialPath = "Assets/Settings/Sprite_Lit.mat";
    private const string PropsTexturePath = "Assets/Art/Weapons/Props.png";
    private const string ChestPrefabPath = "Assets/Prefabs/Drops/Pickup_TreasureChest.prefab";
    private const string GameScenePath = "Assets/Scenes/Game.unity";

    private static readonly string[] PoolPrefabPaths =
    {
        "Assets/Prefabs/Enemies/Enemy_Basic.prefab",
        "Assets/Prefabs/Projectiles/Bullet.prefab",
        "Assets/Prefabs/Drops/Pickup_Coin.prefab",
        "Assets/Prefabs/Drops/Pickup_Experience.prefab",
        "Assets/Prefabs/Drops/Pickup_Ammo.prefab",
        "Assets/Prefabs/Drops/Pickup_TreasureChest.prefab"
    };

    private static readonly (int prewarm, int maxSize)[] PoolEntries =
    {
        (8, 32), (32, 128), (16, 64), (16, 64), (8, 32), (2, 4)
    };

    [MenuItem("Tools/Stage6/Setup Project")]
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

            GameObject chestPrefab = EnsureChestPrefab(litMaterial);
            UpdateGameScene(chestPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Stage6Setup] 阶段六搭建完成。");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Stage6Setup] 搭建失败：{exception}");
            throw;
        }
    }

    // ------------------------------------------------------------------
    // 1. 宝箱拾取物预制体
    // ------------------------------------------------------------------

    private static GameObject EnsureChestPrefab(Material litMaterial)
    {
        var go = new GameObject("Pickup_TreasureChest");
        // 宝箱素材 Props_15（17x12 像素）：比普通掉落物略大，不吸附、走近即可打开
        go.transform.localScale = new Vector3(1.05f, 1.05f, 1f);

        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = LoadSprite(PropsTexturePath, "Props_15");
        spriteRenderer.sharedMaterial = litMaterial;
        spriteRenderer.sortingOrder = 6;

        var pickup = go.AddComponent<Pickup>();
        SetEnum(pickup, "type", (int)PickupType.TreasureChest);
        SetFloat(pickup, "magnetRadius", 0f);      // 宝箱不自动吸附：需要玩家主动走近
        SetFloat(pickup, "collectRadius", 0.9f);
        SetFloat(pickup, "magnetSpeed", 0f);
        SetFloat(pickup, "maxLifetime", 120f);     // 给玩家充足时间拾取

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, ChestPrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    // ------------------------------------------------------------------
    // 2. Game 场景
    // ------------------------------------------------------------------

    private static void UpdateGameScene(GameObject chestPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        GameObject playerGo = GameObject.Find("Player");
        if (playerGo == null)
        {
            throw new InvalidOperationException("Game 场景中找不到 Player。");
        }

        // --- PoolManager：补入第 6 项宝箱池 ---
        var poolGo = FindOrCreate("PoolManager");
        var poolManager = poolGo.GetComponent<PoolManager>();
        if (poolManager == null) poolManager = poolGo.AddComponent<PoolManager>();

        var poolSerialized = new SerializedObject(poolManager);
        SerializedProperty entries = poolSerialized.FindProperty("entries");
        entries.arraySize = PoolPrefabPaths.Length;
        for (int i = 0; i < PoolPrefabPaths.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PoolPrefabPaths[i]);
            if (prefab == null)
            {
                Debug.LogWarning($"[Stage6Setup] 找不到池预制体：{PoolPrefabPaths[i]}");
            }

            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            entry.FindPropertyRelative("prewarmCount").intValue = PoolEntries[i].prewarm;
            entry.FindPropertyRelative("maxSize").intValue = PoolEntries[i].maxSize;
        }

        poolSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- TreasureManager ---
        var shopGo = GameObject.Find("ShopManager");
        var managerGo = GameObject.Find("GameManager");
        var treasureGo = FindOrCreate("TreasureManager");
        var treasureManager = treasureGo.GetComponent<TreasureManager>();
        if (treasureManager == null) treasureManager = treasureGo.AddComponent<TreasureManager>();

        var treasureSerialized = new SerializedObject(treasureManager);
        treasureSerialized.FindProperty("shopManager").objectReferenceValue = shopGo != null ? shopGo.GetComponent<ShopManager>() : null;
        treasureSerialized.FindProperty("chestPrefab").objectReferenceValue = chestPrefab;
        treasureSerialized.FindProperty("pickupTarget").objectReferenceValue = playerGo.transform;
        treasureSerialized.FindProperty("pickupCollector").objectReferenceValue = playerGo.GetComponent<PlayerPickupCollector>();
        treasureSerialized.FindProperty("gameManager").objectReferenceValue = managerGo != null ? managerGo.GetComponent<GameManager>() : null;
        treasureSerialized.FindProperty("randomSeed").intValue = 0;
        treasureSerialized.ApplyModifiedPropertiesWithoutUndo();

        // --- 临时宝箱界面（阶段七删除） ---
        if (managerGo != null)
        {
            var overlay = managerGo.GetComponent<DebugStage6Overlay>();
            if (overlay == null) overlay = managerGo.AddComponent<DebugStage6Overlay>();

            var overlaySerialized = new SerializedObject(overlay);
            overlaySerialized.FindProperty("treasureManager").objectReferenceValue = treasureManager;
            overlaySerialized.FindProperty("gameManager").objectReferenceValue = managerGo.GetComponent<GameManager>();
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
            Debug.LogWarning($"[Stage6Setup] 在 {texturePath} 中找不到 Sprite：{spriteName}");
        }

        return sprite;
    }

    private static SerializedProperty Find(object target, string fieldName)
    {
        var serialized = new SerializedObject((UnityEngine.Object)target);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError($"[Stage6Setup] 在 {target.GetType().Name} 上找不到序列化字段：{fieldName}");
        }

        return property;
    }

    private static void SetEnum(object target, string fieldName, int value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.enumValueIndex = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(object target, string fieldName, float value)
    {
        SerializedProperty property = Find(target, fieldName);
        if (property == null) return;
        property.floatValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
}

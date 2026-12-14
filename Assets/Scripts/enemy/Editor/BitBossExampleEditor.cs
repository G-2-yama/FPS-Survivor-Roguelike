using System;
using UnityEditor;
using UnityEngine;

/// <summary>既存Sceneの保存内容を変更せず、Play中にボスの例を呼び出す</summary>
public static class BitBossExampleEditor
{
    public const string PrefabPath = "Assets/Datas/enemyDatas/Boss/BitBoss/BitBoss.prefab";
<<<<<<< HEAD
    private const string ExPrefabPath = "Assets/Datas/enemyDatas/Boss/BitBoss ex/BitBossex.prefab";
    public const string HandPrefabPath = "Assets/Datas/enemyDatas/Boss/HandBoss/HandBoss.prefab";
=======
    private const string ExPrefabPath = "Assets/Datas/enemyDatas/Boss/BitBossEX/BitBossex.prefab";
>>>>>>> 79b1c7c187d86777b1accf8b86e6f1f9f6aeb39b
    private const string MenuPath = "Tools/Enemy/Bitボスを1体生成 (Play中)";
    private const string ExMenuPath = "Tools/Enemy/BitボスEXを1体生成 (Play中)";
    private const string HandMenuPath = "Tools/Enemy/Handボスを1体生成 (Play中)";

    [MenuItem(MenuPath)]
    public static void Spawn() => Spawn(PrefabPath);

    [MenuItem(ExMenuPath)]
    public static void SpawnEx() => Spawn(ExPrefabPath);

    [MenuItem(HandMenuPath)]
    public static void SpawnHand() => Spawn(HandPrefabPath);

    private static void Spawn(string prefabPath)
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("GameSceneをPlayしてから実行してください");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject player = GameObject.FindWithTag("Player");
        EnemyGenerator generator = Selection.activeGameObject != null
            ? Selection.activeGameObject.GetComponent<EnemyGenerator>() : null;
        if (generator == null)
        {
            foreach (EnemyGenerator candidate in UnityEngine.Object.FindObjectsByType<EnemyGenerator>(FindObjectsSortMode.None))
            {
                var serialized = new SerializedObject(candidate);
                if (!serialized.FindProperty("groundedSpawns").boolValue)
                {
                    generator = candidate;
                    break;
                }
            }
        }
        if (prefab == null || player == null || generator == null || PoolManager.Instance == null)
            throw new InvalidOperationException("ボスPrefab、Player、敵Generator、PoolManagerが必要です");

        // 生成器の候補位置に加えて、大型化したボス全体の空間を確認する。
        Vector3 position = default;
        bool placed = false;
        BoxCollider box = prefab.GetComponent<BoxCollider>();
        Vector3 halfSize = Vector3.Scale(box.size, prefab.transform.localScale) * 0.5f;
        Vector3 centerOffset = Vector3.Scale(box.center, prefab.transform.localScale);
        for (int attempt = 0; attempt < 10; attempt++)
        {
            if (!generator.TryGetRelocatePosition(prefab, out position)) continue;
            position.y = Mathf.Max(position.y, player.transform.position.y + 2f);
            if (Physics.CheckBox(position + centerOffset, halfSize, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            placed = true;
            break;
        }
        if (!placed)
            throw new InvalidOperationException("ボスを配置できる空間がありません。広い場所で再実行してください");
        PooledInstance spawned = PoolManager.Instance.Rent(prefab);
        spawned.Transform.SetPositionAndRotation(position, Quaternion.identity);
        if (spawned.Body != null)
        {
            spawned.Body.position = position;
            spawned.Body.rotation = Quaternion.identity;
            spawned.Body.linearVelocity = Vector3.zero;
            spawned.Body.angularVelocity = Vector3.zero;
        }
        spawned.GameObject.GetComponent<EnemyTargetProvider>().SetTarget(player.transform);
        spawned.Enemy.SetSpawner(generator, true, 1f);
        // 既存Generatorにデバッグ専用APIを追加せず、Play中の管理リストだけに登録する。
        var generatorState = new SerializedObject(generator);
        SerializedProperty active = generatorState.FindProperty("activeEnemies");
        int index = active.arraySize;
        active.InsertArrayElementAtIndex(index);
        active.GetArrayElementAtIndex(index).objectReferenceValue = spawned.GameObject;
        generatorState.ApplyModifiedPropertiesWithoutUndo();
        Selection.activeGameObject = spawned.GameObject;
<<<<<<< HEAD
        Debug.Log($"{prefab.name}を生成しました（HP {spawned.Enemy.Health.MaxHP}）", spawned.GameObject);
=======
        Debug.Log($"{prefab.name}を生成しました（HP {spawned.Enemy.Health.MaxHP}、HP半分以下で全方位射撃を追加）", spawned.GameObject);
>>>>>>> 79b1c7c187d86777b1accf8b86e6f1f9f6aeb39b
    }

    [MenuItem(MenuPath, true)]
    [MenuItem(ExMenuPath, true)]
    [MenuItem(HandMenuPath, true)]
    private static bool CanSpawn() => EditorApplication.isPlaying;

    [MenuItem("Tools/Enemy/Bitボス設定を検証")]
    public static void ValidateExample()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Check(prefab != null, "Prefab");
        var brain = prefab.GetComponent<EnemyBrain>();
        var boss = prefab.GetComponent<BossCombatController>();
        var attack = prefab.GetComponent<EnemyAttackController>();
        Check(prefab.GetComponent<Enemy>() != null && brain != null && boss != null && attack != null, "必須部品");
        Check(brain.Config != null && brain.Config.MaxHp == 1500 && brain.Config.KnockbackResistance == 1f, "ボス能力値");
        ValidateConfigReferences(prefab, brain.Config);

        GameObject exPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExPrefabPath);
        Check(exPrefab != null, "EX Prefab");
        var exConfig = AssetDatabase.LoadAssetAtPath<EnemyConfig>("Assets/Datas/enemyDatas/Boss/BitBossEX/BitBossEX_Config.asset");
        Check(exConfig != null && exConfig != brain.Config, "EX専用の能力値");
        ValidateConfigReferences(exPrefab, exConfig);

        var state = new SerializedObject(boss);
        SerializedProperty actions = state.FindProperty("actions");
        Check(actions.arraySize == 4, "4種類の行動");
        bool hasSpinFire = false;
        for (int i = 0; i < actions.arraySize; i++)
        {
            var action = actions.GetArrayElementAtIndex(i).objectReferenceValue as BossActionDefinition;
            Check(action != null && action.Attack != null, "行動と攻撃参照");
            Check(action.IsEligible(12f, 0.25f), "低HPでの行動候補");
            Check(action.IsEligible(12f, 1f) == (action.name != "BitBoss_Action_RageRing"), "全周弾はHP半分以下のみ");
            Check(action.Movement != null, "行動ごとの移動参照");
            if (action.name == "BitBoss_Action_SpinFire")
            {
                Check(action.Movement is SpinInPlaceMovement && action.Attack is ForwardRapidFirePattern,
                    "回転連射の移動と攻撃参照");
                var spinBullet = new SerializedObject(action.Attack).FindProperty("projectileOverride").objectReferenceValue as BulletData;
                Check(spinBullet != null && spinBullet.AmmpPrefab != null &&
                    spinBullet.AmmpPrefab.GetComponent<TimedEnemyProjectile>() != null, "回転連射の弾と寿命管理");
                hasSpinFire = true;
            }
        }
        Check(hasSpinFire, "回転連射を行動候補に登録");
        var launcher = new SerializedObject(attack).FindProperty("launcher").objectReferenceValue as ProjectileLauncher;
        Check(launcher != null, "発射担当");
        var bullet = new SerializedObject(launcher).FindProperty("bulletData").objectReferenceValue as BulletData;
        Check(bullet != null && bullet.AmmpPrefab != null && bullet.Speed == 12f, "通常の弾設定");
        var normal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Datas/enemyDatas/TestEnemy/Bit_00.prefab");
        Check(normal != null && normal.GetComponent<BossCombatController>() == null, "通常Bitからの独立");
        Debug.Log("BitBossExample: PASS (prefab, normal and EX configs, action references, HP gates, projectile lifetime, original Bit)");
    }

    private static void ValidateConfigReferences(GameObject prefab, EnemyConfig config)
    {
        foreach (Component owner in new Component[] {
            prefab.GetComponent<Enemy>(), prefab.GetComponent<EnemyBrain>(), prefab.GetComponent<EnemyAttackController>() })
            Check(owner != null && new SerializedObject(owner).FindProperty("config").objectReferenceValue == config,
                prefab.name + ": 能力値参照の一致");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("BitBoss: " + message);
    }
}

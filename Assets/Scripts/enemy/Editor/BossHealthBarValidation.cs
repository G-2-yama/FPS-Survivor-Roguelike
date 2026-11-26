using System;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>実際のGameSceneのUIで、出現・被弾・撃破・再利用を検証する。</summary>
public static class BossHealthBarValidation
{
    [MenuItem("Tools/Enemy/ボスHPバーを検証")]
    public static void Validate()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Playを停止してから検証してください");

        var scene = SceneManager.GetSceneByPath("Assets/Scenes/GameScene.unity");
        bool openedScene = !scene.isLoaded;
        if (openedScene)
            scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Additive);
        var root = new GameObject("Boss HP validation");
        root.SetActive(false);
        BossCombatController boss = null;
        BossCombatController second = null;
        try
        {
            BossHealthBarView view = null;
            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                view = sceneRoot.GetComponentInChildren<BossHealthBarView>(true);
                if (view != null) break;
            }
            Check(view != null, "GameSceneのHPバー配置");
            var state = new SerializedObject(view);
            var visibility = state.FindProperty("visibility").objectReferenceValue as CanvasGroup;
            var label = state.FindProperty("enemyName").objectReferenceValue as TMP_Text;
            var fill = state.FindProperty("healthFill").objectReferenceValue as RectTransform;
            Check(visibility != null && label != null && fill != null, "UI参照");
            Check(!visibility.blocksRaycasts && !label.raycastTarget, "操作を遮らない");
            Invoke(view, "LateUpdate");
            Check(visibility.alpha == 0f, "出現前は非表示");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BitBossExampleEditor.PrefabPath);
            boss = Object.Instantiate(prefab, root.transform).GetComponent<BossCombatController>();
            Invoke(boss, "Awake");
            var enemy = boss.GetComponent<Enemy>();
            var health = new Health(1500);
            SetHealth(enemy, health);
            Invoke(boss, "OnEnable");
            Invoke(view, "LateUpdate");
            Check(visibility.alpha == 1f && label.text == boss.DisplayName && label.text == "ビットボス",
                "出現時の名前と表示");
            Check(Mathf.Approximately(fill.anchorMax.x, 1f), "出現時は満タン");
            health.TakeDamage(600);
            Invoke(view, "LateUpdate");
            Check(Mathf.Approximately(fill.anchorMax.x, 0.6f), "被弾時のHP比率");
            health.Heal(300);
            Invoke(view, "LateUpdate");
            Check(Mathf.Approximately(fill.anchorMax.x, 0.8f), "回復時のHP比率");
            health.IncreaseHP(1500);
            Invoke(view, "LateUpdate");
            Check(Mathf.Approximately(fill.anchorMax.x, 0.9f), "最大HP補正を反映");

            second = Object.Instantiate(prefab, root.transform).GetComponent<BossCombatController>();
            Invoke(second, "Awake");
            var secondState = new SerializedObject(second);
            secondState.FindProperty("displayName").stringValue = "Second Boss";
            secondState.ApplyModifiedPropertiesWithoutUndo();
            SetHealth(second.GetComponent<Enemy>(), new Health(100));
            Invoke(second, "OnEnable");
            Invoke(view, "LateUpdate");
            Check(label.text == "Second Boss" && Mathf.Approximately(fill.anchorMax.x, 1f), "複数出現");
            Invoke(second, "OnDisable");
            Invoke(view, "LateUpdate");
            Check(label.text == boss.DisplayName && Mathf.Approximately(fill.anchorMax.x, 0.9f), "残存ボスへ復帰");

            health.TakeDamage(health.MaxHP);
            Invoke(view, "LateUpdate");
            Check(visibility.alpha == 0f, "撃破で非表示");
            Invoke(boss, "OnDisable");
            SetHealth(enemy, new Health(1500));
            Invoke(boss, "OnEnable");
            Invoke(view, "LateUpdate");
            Check(visibility.alpha == 1f && Mathf.Approximately(fill.anchorMax.x, 1f), "プール再利用で満タン");
            Invoke(boss, "OnDisable");
            Invoke(view, "LateUpdate");
            Check(visibility.alpha == 0f, "返却で非表示");
            Debug.Log("BossHealthBarValidation: PASS (scene references, name, spawn, damage, heal, scaling, multiple bosses, death, reuse, release)");
        }
        finally
        {
            if (boss != null) Invoke(boss, "OnDisable");
            if (second != null) Invoke(second, "OnDisable");
            Object.DestroyImmediate(root);
            if (openedScene) EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static void RunBatch()
    {
        try { Validate(); EditorApplication.Exit(0); }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static void SetHealth(Enemy enemy, Health health) => typeof(Enemy)
        .GetField("<Health>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemy, health);

    private static void Invoke(object owner, string method) => owner.GetType()
        .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("BossHealthBar: " + message);
    }
}

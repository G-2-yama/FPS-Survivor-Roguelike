using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>通常敵との分離、行動の進行・選択条件・中断・再利用を検証する</summary>
public static class BossCombatValidation
{
    [MenuItem("Tools/Enemy/ボス行動を検証")]
    public static void Validate()
    {
        var root = new GameObject("Boss validation");
        root.SetActive(false);
        var target = new GameObject("Boss validation target");
        var normal = new GameObject("Normal enemy validation");
        normal.SetActive(false);
        var config = ScriptableObject.CreateInstance<EnemyConfig>();
        var movement = ScriptableObject.CreateInstance<stop>();
        var action = ScriptableObject.CreateInstance<BossActionDefinition>();
        var second = ScriptableObject.CreateInstance<BossActionDefinition>();
        try
        {
            config.chaseMovedata = movement;
            config.combatMovedata = movement;
            string configBefore = JsonUtility.ToJson(config);
            var boss = root.AddComponent<BossCombatController>();
            var brain = root.GetComponent<EnemyBrain>();
            var enemy = root.GetComponent<Enemy>();
            var rb = root.AddComponent<Rigidbody>();
            var provider = root.AddComponent<EnemyTargetProvider>();
            provider.SetTarget(target.transform);
            Set(brain, "rb", rb);
            Set(brain, "config", config);
            Set(brain, "targetProvider", provider);
            Invoke(brain, "Awake");
            Invoke(boss, "Awake");
            Set(enemy, "<Health>k__BackingField", new Health(100));
            action.TelegraphDuration = action.ExecutionDuration = action.RecoveryDuration = 0f;
            action.Cooldown = 100f;
            second.TelegraphDuration = 0f;
            second.MinHealthRatio = 0f;
            second.MaxHealthRatio = 0.5f;
            var actions = new System.Collections.Generic.List<BossActionDefinition> { action, second };
            Set(boss, "actions", actions);
            string actionBefore = JsonUtility.ToJson(action);

            Assert(!second.IsEligible(0f, 1f) && second.IsEligible(0f, 0.5f), "HP条件");
            Assert(!action.IsEligible(action.MaxDistance + 1f, 1f), "距離条件");
            brain.ResetBrain();
            brain.ChangeState(brain.CombatState);
            boss.TickCombat();
            Assert(boss.CurrentAction == action && boss.Stage == BossCombatController.ActionStage.Telegraph, "候補選択と予兆");
            // BossCombatControllerの有効性に依存しないよう、非アクティブ個体を直接更新する。
            boss.TickCombat();
            Assert(boss.Stage == BossCombatController.ActionStage.Executing, "実行への遷移");
            boss.TickCombat();
            Assert(boss.Stage == BossCombatController.ActionStage.Recovery, "移動のみの行動完了");
            boss.TickCombat();
            boss.TickCombat();
            Assert(boss.CurrentAction == null, "クールタイム中の再選択を防ぐ");
            enemy.Health.TakeDamage(60);
            boss.TickCombat();
            Assert(boss.CurrentAction == second, "HP低下後の行動切替");
            brain.ChangeState(brain.ChaseState);
            Assert(boss.CurrentAction == null && boss.Stage == BossCombatController.ActionStage.Idle, "State離脱で中断");
            brain.ResetBrain();
            boss.TickCombat();
            Assert(boss.CurrentAction != null, "再取得でクールタイムを初期化");
            enemy.Health.TakeDamage(100);
            boss.TickCombat();
            Assert(boss.CurrentAction == null, "死亡個体は実行しない");
            Assert(configBefore == JsonUtility.ToJson(config) && actionBefore == JsonUtility.ToJson(action), "共有SOを変更しない");

            var normalBrain = normal.AddComponent<EnemyBrain>();
            Set(normalBrain, "config", config);
            Set(normalBrain, "targetProvider", provider);
            Invoke(normalBrain, "Awake");
            normalBrain.ResetBrain();
            normalBrain.ChaseState.Update();
            Assert(normalBrain.BossCombat == null && normalBrain.StateMachine.CurrentState == normalBrain.CombatState,
                "通常敵の追跡・戦闘遷移を維持");
            normalBrain.CombatState.Update();
            Debug.Log("BossCombatValidation: PASS (selection, stages, cooldown, HP, interruption, reuse, shared assets, normal enemy)");
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(normal);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(config);
            Object.DestroyImmediate(movement);
            Object.DestroyImmediate(action);
            Object.DestroyImmediate(second);
        }
    }

    public static void RunBatch()
    {
        try { Validate(); EditorApplication.Exit(0); }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }

    private static void Set(object owner, string name, object value) =>
        owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);

    private static void Invoke(object owner, string name) =>
        owner.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

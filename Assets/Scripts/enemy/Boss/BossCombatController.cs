using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>戦闘Stateから更新され、移動と攻撃を組み合わせた行動を選択・実行する</summary>
[DisallowMultipleComponent, RequireComponent(typeof(EnemyBrain), typeof(Enemy))]
public sealed class BossCombatController : MonoBehaviour
{
    public enum ActionStage { Idle, Telegraph, Executing, Recovery }

    [SerializeField, Tooltip("画面上部のHPバーに表示するボス名")]
    private string displayName;
    [SerializeField] private List<BossActionDefinition> actions = new();
    [SerializeField, Tooltip("選択できる行動がない間の移動。未設定なら停止")]
    private MovementPattern waitingMovement;
    [SerializeField] private bool avoidImmediateRepeat = true;
    [SerializeField] private UnityEvent onTelegraph = new();
    [SerializeField] private UnityEvent onExecution = new();
    [SerializeField] private UnityEvent onRecovery = new();

    private EnemyBrain brain;
    private Enemy enemy;
    private readonly Dictionary<BossActionDefinition, float> readyTimes = new();
    private BossActionDefinition lastAction;
    private float stageEndsAt;
    private bool attackStarted;

    private static readonly List<BossCombatController> activeBosses = new();
    public static IReadOnlyList<BossCombatController> ActiveBosses => activeBosses;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName)
        ? gameObject.name.Replace("(Clone)", "").Trim() : displayName;
    public Health Health => enemy != null ? enemy.Health : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => activeBosses.Clear();

    private void OnEnable()
    {
        if (!activeBosses.Contains(this)) activeBosses.Add(this);
    }

    public BossActionDefinition CurrentAction { get; private set; }
    public ActionStage Stage { get; private set; }
    public bool IsDead => enemy != null && enemy.Health != null && enemy.Health.IsDead;

    private void Awake()
    {
        brain = GetComponent<EnemyBrain>();
        enemy = GetComponent<Enemy>();
    }

    /// <summary>プールから取得した際に、前回の行動とクールタイムを破棄する</summary>
    public void ResetCombat()
    {
        StopCombat();
        readyTimes.Clear();
        lastAction = null;
        brain.Attack?.ResetAttackCooldown();
    }

    /// <summary>State離脱・死亡・無効化時に行動と攻撃を中断する</summary>
    public void StopCombat()
    {
        if (CurrentAction != null)
        {
            readyTimes[CurrentAction] = Time.time + CurrentAction.Cooldown;
            lastAction = CurrentAction;
        }
        CurrentAction = null;
        Stage = ActionStage.Idle;
        attackStarted = false;
        if (brain == null) brain = GetComponent<EnemyBrain>();
        if (brain == null) return;
        brain.Attack?.CancelAttack();
        StopMovement();
    }

    public void TickCombat()
    {
        if (enemy.Health == null || enemy.Health.IsDead || brain.Target == null)
        {
            StopCombat();
            return;
        }

        Transform target = brain.Target;
        Vector3 targetPosition = EnemyBrainRunner.GetTargetPosition(target);
        float distance = Vector3.Distance(brain.CachedTransform.position, targetPosition);
        float healthRatio = (float)enemy.Health.CurrentHP / enemy.Health.MaxHP;

        if (Stage == ActionStage.Idle)
        {
            CurrentAction = SelectAction(distance, healthRatio);
            if (CurrentAction == null)
            {
                Move(waitingMovement, target, targetPosition);
                return;
            }
            Stage = ActionStage.Telegraph;
            stageEndsAt = Time.time + CurrentAction.TelegraphDuration;
            StopMovement();
            onTelegraph.Invoke();
            return;
        }

        if (Stage == ActionStage.Telegraph)
        {
            StopMovement();
            if (Time.time < stageEndsAt) return;
            Stage = ActionStage.Executing;
            stageEndsAt = Time.time + CurrentAction.ExecutionDuration;
            attackStarted = false;
            onExecution.Invoke();
            return;
        }

        if (Stage == ActionStage.Executing)
        {
            if (!attackStarted)
            {
                // 攻撃できない設定のまま永久に待機しない。移動だけの行動も許容する。
                if (CurrentAction.Attack != null
                    && (brain.Attack == null || !brain.Attack.TryAttack(CurrentAction.Attack, 0f)))
                {
                    BeginRecovery();
                    return;
                }
                attackStarted = true;
            }
            if (Time.time >= stageEndsAt && (brain.Attack == null || !brain.Attack.IsAttacking))
            {
                BeginRecovery();
                return;
            }
            Move(CurrentAction.Movement, target, targetPosition);
            return;
        }

        StopMovement();
        if (Time.time >= stageEndsAt)
        {
            readyTimes[CurrentAction] = Time.time + CurrentAction.Cooldown;
            lastAction = CurrentAction;
            CurrentAction = null;
            Stage = ActionStage.Idle;
        }
    }

    private BossActionDefinition SelectAction(float distance, float healthRatio)
    {
        float total = GetTotalWeight(distance, healthRatio, avoidImmediateRepeat);
        bool excludeLast = avoidImmediateRepeat && total > 0f;
        if (!excludeLast) total = GetTotalWeight(distance, healthRatio, false);
        if (total <= 0f) return null;

        float choice = Random.value * total;
        BossActionDefinition fallback = null;
        foreach (BossActionDefinition action in actions)
        {
            if (!CanSelect(action, distance, healthRatio, excludeLast)) continue;
            fallback = action;
            choice -= action.Weight;
            if (choice < 0f) return action;
        }
        return fallback;
    }

    private float GetTotalWeight(float distance, float healthRatio, bool excludeLast)
    {
        float total = 0f;
        foreach (BossActionDefinition action in actions)
            if (CanSelect(action, distance, healthRatio, excludeLast)) total += action.Weight;
        return total;
    }

    private bool CanSelect(BossActionDefinition action, float distance, float healthRatio, bool excludeLast)
    {
        return action != null && (!excludeLast || action != lastAction)
            && action.IsEligible(distance, healthRatio)
            && (!readyTimes.TryGetValue(action, out float readyAt) || Time.time >= readyAt);
    }

    private void BeginRecovery()
    {
        brain.Attack?.CancelAttack();
        StopMovement();
        Stage = ActionStage.Recovery;
        stageEndsAt = Time.time + CurrentAction.RecoveryDuration;
        onRecovery.Invoke();
    }

    private void Move(MovementPattern movement, Transform target, Vector3 targetPosition)
    {
        if (movement == null) StopMovement();
        else movement.Move(brain.Rb, brain.CachedTransform, target, targetPosition, 1);
    }

    private void StopMovement()
    {
        if (brain.Rb == null || brain.Rb.isKinematic) return;
        // 重力による落下を保ち、前の行動の水平移動と回転を止める。
        Vector3 velocity = brain.Rb.linearVelocity;
        brain.Rb.linearVelocity = new Vector3(0f, brain.Rb.useGravity ? velocity.y : 0f, 0f);
        brain.Rb.angularVelocity = Vector3.zero;
    }

    private void OnDisable()
    {
        activeBosses.Remove(this);
        StopCombat();
    }
}

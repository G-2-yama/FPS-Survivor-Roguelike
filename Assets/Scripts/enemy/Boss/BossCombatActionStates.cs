using UnityEngine;

public sealed partial class BossCombatController
{
    private abstract class BossActionState : IState
    {
        protected readonly BossCombatController Boss;
        public ActionStage Stage { get; }

        protected BossActionState(BossCombatController boss, ActionStage stage)
        {
            Boss = boss;
            Stage = stage;
        }

        public virtual void Enter() { }
        public abstract void Update();
        public void Exit() { }
    }

    private sealed class IdleState : BossActionState
    {
        public IdleState(BossCombatController boss) : base(boss, ActionStage.Idle) { }

        public override void Enter() => Boss.SetActionAnimation(false, returnToIdle: true);

        public override void Update()
        {
            Transform target = Boss.brain.Target;
            Vector3 targetPosition = EnemyBrainRunner.GetTargetPosition(target);
            float distance = Vector3.Distance(Boss.brain.CachedTransform.position, targetPosition);
            Health health = Boss.enemy.Health;
            float healthRatio = (float)health.CurrentHP / health.MaxHP;
            Boss.CurrentAction = Boss.SelectAction(distance, healthRatio);
            if (Boss.CurrentAction == null)
            {
                Boss.Move(Boss.waitingMovement, target, targetPosition);
                return;
            }

            Boss.actionStateMachine.ChangeState(Boss.telegraphState);
        }
    }

    private sealed class TelegraphState : BossActionState
    {
        private float endsAt;

        public TelegraphState(BossCombatController boss) : base(boss, ActionStage.Telegraph) { }

        public override void Enter()
        {
            endsAt = Time.time + Boss.CurrentAction.TelegraphDuration;
            Boss.SetActionAnimation(true);
            Boss.StopMovement();
            Boss.onTelegraph.Invoke();
        }

        public override void Update()
        {
            Boss.StopMovement();
            if (Time.time < endsAt) return;
            Boss.actionStateMachine.ChangeState(Boss.executingState);
        }
    }

    private sealed class ExecutingState : BossActionState
    {
        private float endsAt;
        private bool attackStarted;

        public ExecutingState(BossCombatController boss) : base(boss, ActionStage.Executing) { }

        public override void Enter()
        {
            endsAt = Time.time + Boss.CurrentAction.ExecutionDuration;
            attackStarted = false;
            Boss.SetActionAnimation(true, executing: true);
            Boss.onExecution.Invoke();
        }

        public override void Update()
        {
            Transform target = Boss.brain.Target;
            Vector3 targetPosition = EnemyBrainRunner.GetTargetPosition(target);
            EnemyAttackController attackController = Boss.brain.Attack;
            if (!attackStarted)
            {
                AttackPattern attack = Boss.CurrentAction.Attack;
                // 移動のみの行動は実行し、指定された攻撃を開始できない場合は硬直へ進む。
                if (attack != null && (attackController == null || !attackController.TryAttack(attack, 0f)))
                {
                    Boss.actionStateMachine.ChangeState(Boss.recoveryState);
                    return;
                }
                attackStarted = true;
            }

            if (Time.time >= endsAt && (attackController == null || !attackController.IsAttacking))
            {
                Boss.actionStateMachine.ChangeState(Boss.recoveryState);
                return;
            }

            Boss.Move(Boss.CurrentAction.Movement, target, targetPosition);
        }
    }

    private sealed class RecoveryState : BossActionState
    {
        private float endsAt;

        public RecoveryState(BossCombatController boss) : base(boss, ActionStage.Recovery) { }

        public override void Enter()
        {
            Boss.brain.Attack?.CancelAttack();
            Boss.StopMovement();
            endsAt = Time.time + Boss.CurrentAction.RecoveryDuration;
            Boss.SetActionAnimation(false);
            Boss.onRecovery.Invoke();
        }

        public override void Update()
        {
            Boss.StopMovement();
            if (Time.time >= endsAt)
            {
                Boss.FinishAction();
                Boss.actionStateMachine.ChangeState(Boss.idleState);
            }
        }
    }
}

using UnityEngine;

public class CombatState : IState
{
    private readonly EnemyBrain enemy;
    private readonly StateMachine<IState> stateMachine;

    public CombatState(
        EnemyBrain enemy,
        StateMachine<IState> stateMachine)
    {
        this.enemy = enemy;
        this.stateMachine = stateMachine;

    }

    public void Enter()
    {
       
        if (enemy.Animator != null)
        {
            var boss = enemy.BossCombat;
            enemy.Animator.SetBool("Iscombat", boss == null || !boss.isActiveAndEnabled || !boss.AnimateCombatActions);
        }
        if (enemy.PoseSwitcher != null)
        {
            enemy.PoseSwitcher.SetCombat(true);
        }
        if(enemy.UniqueAnimation != null)
        {
            enemy.UniqueAnimation.Play();
        }
    }

    public void Update()
    {
        if (enemy.BossCombat != null && enemy.BossCombat.isActiveAndEnabled)
        {
            enemy.BossCombat.TickCombat();
            return;
        }

        Transform target = enemy.Target;
        if (target == null)
            return;

        Vector3 targetPosition = EnemyBrainRunner.GetTargetPosition(target);
        float distance = Vector3.Distance(
            enemy.CachedTransform.position,
            targetPosition);

        if (distance >
            enemy.EngageDistance + 1f)
        {
            stateMachine.ChangeState(
                enemy.ChaseState);

            return;
        }

        enemy.Config.combatMovedata.Move(
            enemy.Rb,
            enemy.CachedTransform,
            target,
            targetPosition,
            1);

        enemy.Attack?.TryAttack();
    }

    public void Exit()
    {
        enemy.BossCombat?.StopCombat();
        enemy.Attack?.CancelAttack();
    }
}

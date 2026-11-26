using UnityEngine;
using System.Collections;

public class EnemyAttackController : MonoBehaviour
{
    [SerializeField] private EnemyConfig config;
    [SerializeField] private EnemyTargetProvider targetProvider;
    [SerializeField] private ProjectileLauncher launcher;
    [SerializeField] private Transform shotPoint;

    private Coroutine currentAttackRoutine;
    private float nextAttackTime;

    public Transform CurrentTarget => targetProvider != null ? targetProvider.CurrentTarget : null;
    public Transform ShotPoint => shotPoint;
    public ProjectileLauncher Launcher => launcher;
    public int AttackPower => config != null ? config.AttackPower : 0;
    public bool IsAttacking => currentAttackRoutine != null;

    public bool CanAttack()
    {
        return CanAttack(config != null ? config.AttackPattern : null);
    }

    private bool CanAttack(AttackPattern pattern)
    {
        return config != null
            && pattern != null
            && shotPoint != null
            && launcher != null
            && CurrentTarget != null
            && currentAttackRoutine == null
            && Time.time >= nextAttackTime;
    }

    public void TryAttack()
    {
        if (config != null) TryAttack(config.AttackPattern, config.AttackInterval);
    }

    /// <summary>共有Configを変更せず、指定した行動の攻撃を一度だけ開始する</summary>
    public bool TryAttack(AttackPattern pattern, float interval)
    {
        if (!CanAttack(pattern)) return false;
        nextAttackTime = Time.time + Mathf.Max(0f, interval);
        currentAttackRoutine = StartCoroutine(RunPattern(pattern));
        return true;
    }

    public void ResetAttackCooldown()
    {
        CancelAttack();
        nextAttackTime = 0f;
    }

    public void CancelAttack()
    {
        if (currentAttackRoutine == null)
            return;

        StopCoroutine(currentAttackRoutine);
        currentAttackRoutine = null;
    }

    private IEnumerator RunPattern(AttackPattern pattern)
    {
        try
        {
            yield return pattern.Execute(new AttackContext(this));
        }
        finally
        {
            currentAttackRoutine = null;
        }
    }
}

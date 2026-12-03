using UnityEngine;

/// <summary>ボスの行動Stateと別に、固定されたミサイル箱を発射させる。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(BossCombatController), typeof(EnemyTargetProvider))]
public sealed class BossMissileBattery : MonoBehaviour
{
    [SerializeField] private EnemyAttackController[] launchers = System.Array.Empty<EnemyAttackController>();
    [SerializeField, Min(0f)] private float initialStagger = 1.5f;
    [SerializeField, Min(0f)] private float attackRange = 35f;

    private BossCombatController boss;
    private EnemyTargetProvider targetProvider;
    private Health observedHealth;
    private float firstInRangeAt = -1f;

    private void Awake()
    {
        boss = GetComponent<BossCombatController>();
        targetProvider = GetComponent<EnemyTargetProvider>();
    }

    private void OnEnable()
    {
        foreach (var launcher in launchers)
            launcher?.ResetAttackCooldown();
    }

    private void Update()
    {
        Health health = boss.Health;
        if (observedHealth != health)
        {
            StopFiring();
            ObserveHealth(health);
        }

        Transform target = targetProvider.CurrentTarget;
        if (health == null || health.IsDead || target == null ||
            (target.position - transform.position).sqrMagnitude > attackRange * attackRange)
        {
            if (firstInRangeAt >= 0f) StopFiring();
            return;
        }

        if (firstInRangeAt < 0f) firstInRangeAt = Time.time;
        for (int i = 0; i < launchers.Length; i++)
        {
            var launcher = launchers[i];
            if (launcher != null && launcher.isActiveAndEnabled && Time.time >= firstInRangeAt + initialStagger * i)
                launcher.TryAttack();
        }
    }

    private void ObserveHealth(Health health)
    {
        if (observedHealth != null) observedHealth.OnDeath -= StopFiring;
        observedHealth = health;
        if (observedHealth != null) observedHealth.OnDeath += StopFiring;
    }

    private void StopFiring()
    {
        firstInRangeAt = -1f;
        foreach (var launcher in launchers)
            launcher?.CancelAttack();
    }

    private void OnDisable()
    {
        StopFiring();
        ObserveHealth(null);
    }
}

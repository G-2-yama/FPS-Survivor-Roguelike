using UnityEngine;

/// <summary>共有可能なボス行動の設定。実行中の状態は個体側に保持する</summary>
[CreateAssetMenu(menuName = "Enemy/Boss/Action")]
public sealed class BossActionDefinition : ScriptableObject
{
    public MovementPattern Movement;
    public AttackPattern Attack;

    [Min(0f)] public float TelegraphDuration = 0.5f;
    [Min(0f), Tooltip("移動を続ける最低時間。攻撃が残っていれば完了まで待つ")]
    public float ExecutionDuration = 2f;
    [Min(0f)] public float RecoveryDuration = 1f;
    [Min(0f), Tooltip("行動終了・中断から再選択までの秒数")]
    public float Cooldown = 3f;

    [Min(0f)] public float MinDistance;
    [Min(0f)] public float MaxDistance = 100f;
    [Range(0f, 1f)] public float MinHealthRatio;
    [Range(0f, 1f)] public float MaxHealthRatio = 1f;
    [Min(0f)] public float Weight = 1f;

    public bool IsEligible(float distance, float healthRatio)
    {
        return Weight > 0f && distance >= MinDistance && distance <= MaxDistance
            && healthRatio >= MinHealthRatio && healthRatio <= MaxHealthRatio;
    }
}

using System.Collections;
using UnityEngine;

/// <summary>HandBossの剣の振り抜きごとに、その時点の銃口から斬撃を出す。</summary>
[CreateAssetMenu(menuName = "Enemy/AttackPattern/Hand Boss Slash")]
public sealed class HandBossSlashPattern : AttackPattern
{
    private static readonly int SwingState = Animator.StringToHash("Base Layer.Attack_001");
    private const float SwingEnd = 0.98f;

    // 剣先のボーンが大きく動く、47フレームのスイングの15フレーム目。
    [SerializeField, Range(0f, 1f)] private float swingPoint = 15f / 47f;
    [SerializeField, Min(1)] private int swingCount = 1;
    [SerializeField, Min(0.1f)] private float swingSpeedMultiplier = 1f;
    public float SwingSpeedMultiplier => swingSpeedMultiplier;
    [SerializeField] private BulletData projectileOverride;

    public override IEnumerator Execute(AttackContext context)
    {
        var animator = context.Owner.GetComponent<Animator>();
        if (animator == null || !animator.isActiveAndEnabled) yield break;

        int count = Mathf.Max(1, swingCount);
        int releasedSlashes = 0;
        bool releasedThisSwing = false;
        bool waitingForReplay = false;
        float deadline = Time.time + 3f;
        while (true)
        {
            Transform target = context.Target;
            Transform shotPoint = context.ShotPoint;
            if (target == null || shotPoint == null || !animator.isActiveAndEnabled) yield break;
            if (Time.time >= deadline)
            {
                Debug.LogWarning("HandBossのAnimatorが斬撃の発射位置に到達しませんでした。", context.Owner);
                yield break;
            }
            float progress = GetSwingProgress(animator);
            // Playが評価される前の、前回のスイング終了フレームを再利用しない。
            if (waitingForReplay && progress < SwingEnd) waitingForReplay = false;
            if (!waitingForReplay && !releasedThisSwing && progress >= swingPoint)
            {
                Vector3 direction = target.position - shotPoint.position;
                direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : shotPoint.forward;
                context.Launcher.Shoot(shotPoint, direction, context.AttackPower, projectileOverride);
                context.Launcher.Sounder?.Play(SoundCategory.Enemy);
                releasedSlashes++;
                if (count == 1) yield break;
                releasedThisSwing = true;
            }

            if (releasedThisSwing && progress >= SwingEnd)
            {
                if (releasedSlashes >= count) yield break;

                animator.Play(SwingState, 0, 0f);
                waitingForReplay = true;
                releasedThisSwing = false;
                deadline = Time.time + 3f;
            }

            yield return null;
        }
    }

    private static float GetSwingProgress(Animator animator)
    {
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash != SwingState && animator.IsInTransition(0))
            state = animator.GetNextAnimatorStateInfo(0);
        return state.fullPathHash == SwingState ? state.normalizedTime : -1f;
    }
}

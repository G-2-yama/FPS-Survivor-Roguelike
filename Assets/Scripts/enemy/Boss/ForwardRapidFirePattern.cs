using System.Collections;
using UnityEngine;

/// <summary>発射するたびに銃口の向きを取得し、その方向へ連射する。</summary>
[CreateAssetMenu(menuName = "Enemy/AttackPattern/Forward Rapid Fire")]
public sealed class ForwardRapidFirePattern : AttackPattern
{
    [SerializeField, Min(1)] private int shotCount = 60;
    [SerializeField, Min(0.01f)] private float shotInterval = 0.05f;
    [SerializeField, Tooltip("この連射で使う弾。未設定なら発射担当の弾を使う")]
    private BulletData projectileOverride;

    public override IEnumerator Execute(AttackContext context)
    {
        var delay = new WaitForSeconds(Mathf.Max(0.01f, shotInterval));
        for (int i = 0; i < shotCount; i++)
        {
            // 初弾の前にも待機し、回転が始まってから銃口の向きを読む。
            yield return delay;
            Transform muzzle = context.ShotPoint;
            if (context.Target == null || muzzle == null) yield break;

            context.Launcher.Shoot(muzzle, muzzle.forward, context.AttackPower, projectileOverride);
            if (i == 0) context.Launcher.Sounder?.Play(SoundCategory.Enemy);
        }
    }
}

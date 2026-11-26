using System.Collections;
using UnityEngine;

/// <summary>狙った方向への扇状弾、または水平全周弾を複数回発射する</summary>
[CreateAssetMenu(menuName = "Enemy/AttackPattern/SpreadShot")]
public sealed class SpreadShotPattern : AttackPattern
{
    [SerializeField, Min(1)] private int bulletCount = 5;
    [SerializeField, Range(0f, 360f)] private float spreadAngle = 70f;
    [SerializeField, Min(1)] private int burstCount = 3;
    [SerializeField, Min(0f)] private float burstInterval = 0.4f;

    public override IEnumerator Execute(AttackContext context)
    {
        int count = Mathf.Max(1, bulletCount);
        for (int burst = 0; burst < Mathf.Max(1, burstCount); burst++)
        {
            if (context.Target == null || context.ShotPoint == null) yield break;
            Vector3 direction = context.Target.position - context.ShotPoint.position;
            bool fullCircle = spreadAngle >= 360f;
            if (fullCircle) direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            direction.Normalize();

            for (int i = 0; i < count; i++)
            {
                // 全周は終端を重複させず、扇状は両端を含める。
                float angle = count == 1 ? 0f : fullCircle
                    ? 360f * i / count
                    : -spreadAngle * 0.5f + spreadAngle * i / (count - 1);
                context.Launcher.Shoot(context.ShotPoint,
                    Quaternion.AngleAxis(angle, Vector3.up) * direction, context.AttackPower);
            }
            context.Launcher.Sounder?.Play(SoundCategory.Enemy);
            if (burst + 1 < burstCount) yield return new WaitForSeconds(burstInterval);
        }
    }
}

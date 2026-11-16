using UnityEngine;

/// <summary>照準方向へ距離減衰する斬撃弾を発射する。</summary>
[CreateAssetMenu(menuName = "Weapons/FireMode/Beam Sword")]
public sealed class BeamSwordFire : FireModeData
{
    [SerializeField] private GameObject prefab;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0f, 0.6f);

    public override void Fire(Weapon weapon, Player weaponOwner)
    {
        Vector3 direction = GetFireDirection(weapon);
        if (direction.sqrMagnitude < 0.001f)
            return;

        PooledInstance projectile = PoolManager.Instance.Rent(prefab);
        Quaternion rotation = Quaternion.LookRotation(direction);
        projectile.Transform.SetPositionAndRotation(weapon.AimTransform.position + rotation * offset, rotation);
        // 発射位置を設定してから初期化し、プールの前回位置を減衰距離に含めない。
        projectile.RequireDamage().Initialize(GetDamageAmount(weapon, weaponOwner), GetKnockbackForce(weapon, weaponOwner));
    }
}

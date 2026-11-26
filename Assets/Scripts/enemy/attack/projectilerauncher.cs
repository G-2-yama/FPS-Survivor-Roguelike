using UnityEngine;
/// <summary>保持済みの弾の参照へ発射設定を渡す</summary>

public class ProjectileLauncher : MonoBehaviour
{
    [SerializeField] private BulletData bulletData;
    [SerializeField] private Sounder sounder;
    public Sounder Sounder => sounder;
    /// <summary>発射した個体へダメージを設定する</summary>

    public void Shoot(Transform shotPoint, Vector3 direction, int damage) =>
        Shoot(shotPoint, direction, damage, null);

    public void Shoot(Transform shotPoint, Vector3 direction, int damage, BulletData projectileOverride)
    {
        BulletData projectile = projectileOverride != null ? projectileOverride : bulletData;
        if (projectile == null || projectile.AmmpPrefab == null)
            return;

        PooledInstance bullet = projectile.SpawnInstance(shotPoint, direction);
       

        if (bullet!=null)
        {
            bullet.GameObject.GetComponent<IInitialize>()?.Initialize(
           damage,
           0f
           );

        }

       
    }

  
}

using UnityEngine;

/// <summary>ボスの弾幕が場外に蓄積しないよう、一定時間でプールへ返す敵弾</summary>
public sealed class TimedEnemyProjectile : basicenemyprojectile, ILifetimeOwner
{
    [SerializeField, Min(0.01f)] private float lifetime = 4f;
    public int LifetimeIndex { get; set; } = -1;

    public override void OnGet()
    {
        base.OnGet();
        LifetimeRunner.Register(this, lifetime);
    }

    public override void OnRelease()
    {
        LifetimeRunner.Unregister(this);
        base.OnRelease();
    }

    public void OnLifetimeExpired() => Release();
    private void OnDisable() => LifetimeRunner.Unregister(this);
}

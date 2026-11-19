using System.Collections.Generic;
using UnityEngine;

/// <summary>斬撃の見た目を保って直進し、対象ごとに一度だけ距離減衰ダメージを与える。</summary>
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class BeamSwordProjectile : DamageBase
{
    [SerializeField, Min(0.01f)] private float speed = 20f;
    [SerializeField, Min(0.01f)] private float maxDistance = 12f;
    [SerializeField, Min(0f)] private float fullDamageDistance = 2f;
    [SerializeField, Range(0f, 1f)] private float minimumDamageMultiplier = 0.25f;

    private readonly HashSet<IDamageable> hitTargets = new();
    private Rigidbody body;
    private ParticleSystem[] particles;
    private ParticleSystemRenderer[] particleRenderers;
    private MaterialPropertyBlock opacityBlock;
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private Vector3 launchPosition;
    private Vector3 direction;
    private bool initialized;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        particles = GetComponentsInChildren<ParticleSystem>(true);
        particleRenderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
        opacityBlock = new MaterialPropertyBlock();
    }

    public override void Initialize(int damage, float knockback)
    {
        base.Initialize(damage, knockback);
        launchPosition = transform.position;
        direction = transform.forward;
        body.position = launchPosition;
        body.rotation = transform.rotation;
        initialized = true;
        SetOpacity(1f);

        // パーティクルを弾に追従させ、射程いっぱいまで斬撃が見えるようにする。
        foreach (ParticleSystem particle in particles)
        {
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particle.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.loop = false;
            main.startLifetime = maxDistance / Mathf.Max(0.01f, speed);
            particle.Play(false);
        }
    }

    private void FixedUpdate()
    {
        if (!initialized || isReleased)
            return;

        float distance = Vector3.Distance(launchPosition, body.position);
        float remaining = maxDistance - distance;
        if (remaining <= 0.001f)
        {
            Release();
            return;
        }

        body.MovePosition(body.position + direction * Mathf.Min(speed * Time.fixedDeltaTime, remaining));
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!initialized || isReleased || AttackCollisionFilter.ShouldIgnore(other))
            return;

        if (DamageTargetRegistry.TryResolve(other, out IDamageable target))
        {
            if ((target.TeamType & targetTeam) == 0 || !hitTargets.Add(target))
                return;

            float distance = Vector3.Distance(launchPosition, body.position);
            int hitDamage = BeamSwordDamageFalloff.Evaluate(damage, distance, fullDamageDistance, maxDistance, minimumDamageMultiplier);
            target.TakeDamage(hitDamage, knockbackForce);
        }
        else if (!other.isTrigger)
        {
            // 壁では止まり、敵・敵弾には貫通する。
            Release();
        }
    }

    private void LateUpdate()
    {
        if (!initialized || isReleased)
            return;

        float distance = Vector3.Distance(launchPosition, body.position);
        SetOpacity(BeamSwordDamageFalloff.GetMultiplier(distance, fullDamageDistance, maxDistance, minimumDamageMultiplier));
    }

    private void SetOpacity(float opacity)
    {
        foreach (ParticleSystemRenderer particleRenderer in particleRenderers)
        {
            // 共有マテリアルを変更せず、弾ごとに透明度を設定する。
            particleRenderer.GetPropertyBlock(opacityBlock);
            opacityBlock.SetFloat(OpacityId, opacity);
            particleRenderer.SetPropertyBlock(opacityBlock);
        }
    }

    public override void OnGet()
    {
        base.OnGet();
        initialized = false;
        hitTargets.Clear();
        SetOpacity(1f);
    }

    public override void OnRelease()
    {
        initialized = false;
        hitTargets.Clear();
        SetOpacity(1f);
        foreach (ParticleSystem particle in particles)
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        base.OnRelease();
    }
}

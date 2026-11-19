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
    [SerializeField, Min(0.01f)] private float effectPlaybackSpeed = 0.35f;
    [SerializeField] private Transform effectRoot;
    [SerializeField, Range(0f, 1f)] private float minimumSizeMultiplier = 0.25f;

    private readonly HashSet<IDamageable> hitTargets = new();
    private Rigidbody body;
    private ParticleSystem[] particles;
    private ParticleSystemRenderer[] particleRenderers;
    private MaterialPropertyBlock opacityBlock;
    private Color[] baseColors;
    private Vector2[] baseScrollSpeeds;
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int AScrollSpeedId = Shader.PropertyToID("_AScrollSpeed");
    private static readonly int BScrollSpeedId = Shader.PropertyToID("_BScrollSpeed");
    private Vector3 launchPosition;
    private Vector3 direction;
    private bool initialized;
    private Vector3 initialEffectScale;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        particles = GetComponentsInChildren<ParticleSystem>(true);
        particleRenderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
        opacityBlock = new MaterialPropertyBlock();
        if (effectRoot != null)
            initialEffectScale = effectRoot.localScale;
        baseColors = new Color[particleRenderers.Length];
        baseScrollSpeeds = new Vector2[particleRenderers.Length];
        for (int i = 0; i < particleRenderers.Length; i++)
        {
            Material material = particleRenderers[i].sharedMaterial;
            baseColors[i] = material != null && material.HasProperty(ColorId) ? material.GetColor(ColorId) : Color.white;
            baseScrollSpeeds[i] = new Vector2(
                material != null && material.HasProperty(AScrollSpeedId) ? material.GetFloat(AScrollSpeedId) : 0f,
                material != null && material.HasProperty(BScrollSpeedId) ? material.GetFloat(BScrollSpeedId) : 0f);
        }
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
        SetEffectScale(1f);

        // パーティクルを弾に追従させ、射程いっぱいまで斬撃が見えるようにする。
        foreach (ParticleSystem particle in particles)
        {
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particle.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.loop = false;
            main.simulationSpeed = Mathf.Max(0.01f, effectPlaybackSpeed);
            // simulationSpeedで寿命も遅く進むため、実時間で射程まで持つ長さにする。
            main.startLifetime = maxDistance / Mathf.Max(0.01f, speed) * main.simulationSpeed;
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
        SetEffectScale(BeamSwordDamageFalloff.GetMultiplier(distance, fullDamageDistance, maxDistance, minimumSizeMultiplier));
    }

    private void SetEffectScale(float multiplier)
    {
        // Colliderを持つルートは拡縮せず、描画専用の子だけを縮小する。
        if (effectRoot != null)
            effectRoot.localScale = initialEffectScale * multiplier;
    }

    private void SetOpacity(float opacity)
    {
        for (int i = 0; i < particleRenderers.Length; i++)
        {
            ParticleSystemRenderer particleRenderer = particleRenderers[i];
            // 共有マテリアルを変更せず、弾ごとに透明度を設定する。
            particleRenderer.GetPropertyBlock(opacityBlock);
            opacityBlock.SetFloat(OpacityId, opacity);
            // HDR色はAlphaだけでは強く光り続けるため、RGBも同じ減衰率で落とす。
            Color color = baseColors[i];
            color.r *= opacity;
            color.g *= opacity;
            color.b *= opacity;
            opacityBlock.SetColor(ColorId, color);
            // Shader GraphのTimeによる模様のスクロールは、粒子の再生速度と別に調整する。
            float playbackSpeed = Mathf.Max(0.01f, effectPlaybackSpeed);
            opacityBlock.SetFloat(AScrollSpeedId, baseScrollSpeeds[i].x * playbackSpeed);
            opacityBlock.SetFloat(BScrollSpeedId, baseScrollSpeeds[i].y * playbackSpeed);
            particleRenderer.SetPropertyBlock(opacityBlock);
        }
    }

    public override void OnGet()
    {
        // 短い固定寿命で遠距離の減衰が途切れないよう、射程と弾速から計算する。
        lifetime = maxDistance / Mathf.Max(0.01f, speed) + Time.fixedDeltaTime;
        base.OnGet();
        initialized = false;
        hitTargets.Clear();
        SetOpacity(1f);
        SetEffectScale(1f);
    }

    public override void OnRelease()
    {
        initialized = false;
        hitTargets.Clear();
        SetOpacity(1f);
        SetEffectScale(1f);
        foreach (ParticleSystem particle in particles)
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        base.OnRelease();
    }
}

using UnityEngine;

/// <summary>プレイヤー武器から既存の刀身エフェクトの再生・停止を制御する。</summary>
public sealed class WeaponBeamSwordEffect : MonoBehaviour
{
    [SerializeField] private BeamSwordEffect beamSwordEffect;
    [SerializeField] private bool playOnEnable = true;
    [SerializeField] private Transform bladeRoot;
    [SerializeField, Range(0f, 1f)] private float swingLengthMultiplier = 0.4f;
    [SerializeField, Range(0f, 1f)] private float swingEmissionMultiplier = 0.03f;
    [SerializeField, Range(0f, 1f), Tooltip("Fireクリップが直接駆動する短縮・減光の強さ")]
    private float swingStrength;

    private bool hasStarted;
    private bool playRequested;
    private Vector3 defaultBladeScale;
    private Vector3 defaultBladePosition;
    private Renderer[] bladeRenderers;
    private ParticleSystem[] bladeParticles;
    private Vector3[] defaultParticleScales;
    private Color[] defaultEmissionColors;
    private MaterialPropertyBlock block;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        if (bladeRoot != null)
        {
            defaultBladeScale = bladeRoot.localScale;
            defaultBladePosition = bladeRoot.localPosition;
        }
        bladeRenderers = bladeRoot != null ? bladeRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        bladeParticles = bladeRoot != null ? bladeRoot.GetComponentsInChildren<ParticleSystem>(true) : new ParticleSystem[0];
        defaultParticleScales = new Vector3[bladeParticles.Length];
        for (int i = 0; i < bladeParticles.Length; i++)
            defaultParticleScales[i] = bladeParticles[i].transform.localScale;
        defaultEmissionColors = new Color[bladeRenderers.Length];
        block = new MaterialPropertyBlock();
        for (int i = 0; i < bladeRenderers.Length; i++)
        {
            Material material = bladeRenderers[i].sharedMaterial;
            defaultEmissionColors[i] = material != null && material.HasProperty(EmissionColorId) ? material.GetColor(EmissionColorId) : Color.black;
        }
    }

    private void LateUpdate()
    {
        if (!hasStarted || !playRequested)
            return;

        // 振り方と同じクリップの値で動かし、別タイマーや発射通知には依存しない。
        ApplySwingAppearance(swingStrength);
    }

    private void ApplySwingAppearance(float strength)
    {
        float length = Mathf.Lerp(1f, swingLengthMultiplier, strength);
        if (bladeRoot != null)
        {
            // 太さの点滅を保ち、長さだけを変える。中心も動かして柄との接続を保つ。
            Vector3 scale = bladeRoot.localScale;
            scale.z = defaultBladeScale.z * length;
            bladeRoot.localScale = scale;
            Vector3 position = defaultBladePosition;
            position.x *= length;
            bladeRoot.localPosition = position;
        }
        for (int i = 0; i < bladeParticles.Length; i++)
        {
            // Localモードの粒子は親の刀身スケールを無視するため、発光側も直接縮める。
            float particleScale = bladeParticles[i].main.scalingMode == ParticleSystemScalingMode.Local ? length : 1f;
            bladeParticles[i].transform.localScale = defaultParticleScales[i] * particleScale;
        }
        float emission = Mathf.Lerp(1f, swingEmissionMultiplier, strength);
        for (int i = 0; i < bladeRenderers.Length; i++)
        {
            Color color = defaultEmissionColors[i];
            color.r *= emission;
            color.g *= emission;
            color.b *= emission;
            bladeRenderers[i].GetPropertyBlock(block);
            block.SetColor(EmissionColorId, color);
            bladeRenderers[i].SetPropertyBlock(block);
        }
    }

    private void Start()
    {
        // 子のBeamSwordEffect.Awakeで初期スケールを取得してから再生する。
        hasStarted = true;
        if (playRequested)
            Play();
    }

    private void OnEnable()
    {
        if (playOnEnable)
            Play();
        else
            Stop();
    }

    private void OnDisable()
    {
        Stop();
    }

    // Animatorと同じ武器ルートに配置し、Animation Eventからも呼び出せる。
    public void Play()
    {
        playRequested = true;
        if (!hasStarted || !isActiveAndEnabled || beamSwordEffect == null)
            return;

        if (beamSwordEffect.isActiveAndEnabled)
            beamSwordEffect.Play();
    }

    public void Stop()
    {
        playRequested = false;
        swingStrength = 0f;
        if (hasStarted && beamSwordEffect != null)
            beamSwordEffect.Stop();
        ApplySwingAppearance(0f);
    }
}

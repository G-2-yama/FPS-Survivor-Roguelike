using UnityEngine;

/// <summary>プレイヤー武器から既存の刀身エフェクトの再生・停止を制御する。</summary>
public sealed class WeaponBeamSwordEffect : MonoBehaviour
{
    [SerializeField] private BeamSwordEffect beamSwordEffect;
    [SerializeField] private bool playOnEnable = true;
    [SerializeField] private GameObject bladeRoot;
    [SerializeField, Range(0f, 1f)] private float bladeFadeStart = 0.15f;
    [SerializeField, Range(0f, 1f)] private float bladeFadeEnd = 0.65f;

    private bool hasStarted;
    private bool playRequested;
    private bool isSwinging;
    private float swingStartedAt;
    private float swingDuration;
    private Animator animator;
    private Renderer[] bladeRenderers;
    private Color[] baseColors;
    private Color[] emissionColors;
    private bool[] originalForceRenderingOff;
    private MaterialPropertyBlock block;
    private static readonly int MeleeFireTag = Animator.StringToHash("MeleeFire");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        animator = GetComponent<Animator>();
        bladeRenderers = bladeRoot != null ? bladeRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        baseColors = new Color[bladeRenderers.Length];
        emissionColors = new Color[bladeRenderers.Length];
        originalForceRenderingOff = new bool[bladeRenderers.Length];
        block = new MaterialPropertyBlock();
        for (int i = 0; i < bladeRenderers.Length; i++)
        {
            Material material = bladeRenderers[i].sharedMaterial;
            baseColors[i] = material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
            emissionColors[i] = material != null && material.HasProperty(EmissionColorId) ? material.GetColor(EmissionColorId) : Color.black;
            originalForceRenderingOff[i] = bladeRenderers[i].forceRenderingOff;
        }
    }

    private void LateUpdate()
    {
        if (!hasStarted || !playRequested || animator == null)
            return;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        float opacity = 1f;
        if (isSwinging)
        {
            // 発射間隔を基準に消すため、Fireが遅い設定でも次の発射までに透明になる。
            float progress = (Time.time - swingStartedAt) / swingDuration;
            if (progress >= 1f && state.tagHash != MeleeFireTag)
                isSwinging = false;
            else
                opacity = GetSwingOpacity(progress, bladeFadeStart, bladeFadeEnd);
        }
        SetBladeOpacity(opacity);
    }

    /// <summary>実際の発射通知から刀身の透明化を開始する。</summary>
    public void BeginSwing(float duration)
    {
        Play();
        swingStartedAt = Time.time;
        swingDuration = Mathf.Max(0.01f, duration);
        isSwinging = true;
    }

    internal static float GetSwingOpacity(float progress, float start, float end)
    {
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, Mathf.Max(start + 0.001f, end), progress));
    }

    private void SetBladeOpacity(float opacity)
    {
        for (int i = 0; i < bladeRenderers.Length; i++)
        {
            Renderer bladeRenderer = bladeRenderers[i];
            bladeRenderer.GetPropertyBlock(block);
            Color color = baseColors[i];
            color.a *= opacity;
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            // HDR発光も落とし、Alphaがゼロでも光だけが残るのを防ぐ。
            block.SetColor(EmissionColorId, emissionColors[i] * opacity);
            bladeRenderer.SetPropertyBlock(block);
            bladeRenderer.forceRenderingOff = originalForceRenderingOff[i] || opacity <= 0.001f;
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
        SetBladeOpacity(1f);
        if (!hasStarted || !isActiveAndEnabled || beamSwordEffect == null)
            return;

        if (beamSwordEffect.isActiveAndEnabled)
            beamSwordEffect.Play();
    }

    public void Stop()
    {
        playRequested = false;
        isSwinging = false;
        SetBladeOpacity(1f);
        if (hasStarted && beamSwordEffect != null)
            beamSwordEffect.Stop();
    }
}

using UnityEngine;

/// <summary>プレイヤー武器から既存の刀身エフェクトの再生・停止を制御する。</summary>
public sealed class WeaponBeamSwordEffect : MonoBehaviour
{
    [SerializeField] private BeamSwordEffect beamSwordEffect;
    [SerializeField] private bool playOnEnable = true;

    private bool hasStarted;
    private bool playRequested;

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
        if (hasStarted && beamSwordEffect != null)
            beamSwordEffect.Stop();
    }
}

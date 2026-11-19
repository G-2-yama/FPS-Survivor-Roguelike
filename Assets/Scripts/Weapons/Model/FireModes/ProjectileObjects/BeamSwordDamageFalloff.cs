using System;

/// <summary>発射位置からの飛距離に応じた斬撃の威力。</summary>
public static class BeamSwordDamageFalloff
{
    public static int Evaluate(int damage, float distance, float fullDamageDistance, float maxDistance, float minimumMultiplier)
    {
        if (damage <= 0)
            return 0;

        float multiplier = GetMultiplier(distance, fullDamageDistance, maxDistance, minimumMultiplier);
        return Math.Max(1, (int)Math.Round(damage * multiplier, MidpointRounding.AwayFromZero));
    }

    /// <summary>威力と描画の透明度で共有する、丸め前の減衰率。</summary>
    public static float GetMultiplier(float distance, float fullDamageDistance, float maxDistance, float minimumMultiplier)
    {
        float start = Math.Max(0f, fullDamageDistance);
        float end = Math.Max(start + 0.001f, maxDistance);
        float progress = Math.Max(0f, Math.Min(1f, (distance - start) / (end - start)));
        float minimum = Math.Max(0f, Math.Min(1f, minimumMultiplier));
        return 1f - progress * (1f - minimum);
    }
}

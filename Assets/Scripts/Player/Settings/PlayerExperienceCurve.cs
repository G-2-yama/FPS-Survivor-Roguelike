using UnityEngine;

/// <summary>初期レベルからの必要EXPの推移を、付け替え可能なプリセットとして保持する。</summary>
[CreateAssetMenu(fileName = "ExperienceCurve", menuName = "Player/設定/成長曲線プリセット")]
public sealed class PlayerExperienceCurve : PlayerSettingsAsset
{
    [SerializeField, TextArea] private string description;
    [SerializeField, Min(1)] private float levelUpRequiredExp = 100;
    [SerializeField, Min(1)] private float levelUpRate = 1.1f;
    [SerializeField, HideInInspector] private float[] requiredExpByLevel;

    public bool UsesLevelRequirements => requiredExpByLevel != null && requiredExpByLevel.Length > 0;
    public int EditableLevelCount => requiredExpByLevel?.Length ?? 0;
    public float FirstRequirement => UsesLevelRequirements ? requiredExpByLevel[0] : levelUpRequiredExp;
    public float Rate => levelUpRate;
    public float[] CopyLevelRequirements() => requiredExpByLevel == null ? null : (float[])requiredExpByLevel.Clone();
    public double At(int initialLevel, int level) => BalanceSim.ExperienceRequirements.At(
        initialLevel, levelUpRequiredExp, levelUpRate, requiredExpByLevel, level);
    public double Total(int initialLevel, int start, int target) => BalanceSim.ExperienceRequirements.Total(
        initialLevel, levelUpRequiredExp, levelUpRate, requiredExpByLevel, start, target);

    public override bool Validate(out string error)
    {
        if (!IsFinite(levelUpRequiredExp) || levelUpRequiredExp < 1 || !IsFinite(levelUpRate) || levelUpRate < 1)
        { error = "初回必要EXPと増加倍率は1以上の有限値にしてください。"; return false; }
        if (requiredExpByLevel != null)
            for (int i = 0; i < requiredExpByLevel.Length; i++)
                if (!IsFinite(requiredExpByLevel[i]) || requiredExpByLevel[i] < 1)
                { error = $"{i + 1}番目の必要EXPは1以上の有限値にしてください。"; return false; }
        error = null;
        return true;
    }
}

using UnityEngine;

/// <summary>プレイヤーの初期レベルと経験値による成長設定を保持する</summary>
[CreateAssetMenu(fileName = "PlayerProgressionSettings", menuName = "Player/設定/レベル成長")]
public sealed class PlayerProgressionSettings : PlayerSettingsAsset
{
    [Header("Progression")]
    [SerializeField, Min(1f), PlayerSettingLabel("Initial Level"), Tooltip("開始時のプレイヤーレベル")]
    private int initialLevel = 1;

    /// <summary>開始時のプレイヤーレベル</summary>
    public int InitialLevel => initialLevel;

    [SerializeField, Tooltip("必要EXPの成長曲線。未指定なら以前の設定値を使用する")]
    private PlayerExperienceCurve experienceCurve;
    public PlayerExperienceCurve ExperienceCurve => experienceCurve;

    [SerializeField, Min(1f), PlayerSettingLabel("Level Up Required Exp"), Tooltip("最初のレベルアップに必要な経験値")]
    private float levelUpRequiredExp = 10f;

    /// <summary>最初のレベルアップに必要な経験値</summary>
    public float LevelUpRequiredExp => experienceCurve != null ? experienceCurve.FirstRequirement
        : UsesLevelRequirements ? requiredExpByLevel[0] : levelUpRequiredExp;

    [SerializeField, Min(1f), PlayerSettingLabel("Level Up Rate"), Tooltip("レベルアップするたびに次の必要経験値へ掛ける倍率")]
    private float levelUpRate = 1.2f;

    /// <summary>レベルアップするたびに次の必要経験値へ掛ける倍率</summary>
    public float LevelUpRate => experienceCurve != null ? experienceCurve.Rate : levelUpRate;

    [SerializeField, HideInInspector, PlayerSettingLabel("Experience By Level"), Tooltip("初期レベルから各レベルの必要EXP。最後のレベル以降は末尾の値で一定")]
    private float[] requiredExpByLevel;
    public bool UsesLevelRequirements => experienceCurve != null ? experienceCurve.UsesLevelRequirements
        : requiredExpByLevel != null && requiredExpByLevel.Length > 0;
    public int EditableLevelCount => experienceCurve != null ? experienceCurve.EditableLevelCount : requiredExpByLevel?.Length ?? 0;
    public float[] CopyLevelRequirements() => experienceCurve != null ? experienceCurve.CopyLevelRequirements()
        : requiredExpByLevel == null ? null : (float[])requiredExpByLevel.Clone();

    public double RequiredAtLevel(int level) => experienceCurve != null ? experienceCurve.At(initialLevel, level) : BalanceSim.ExperienceRequirements.At(
        initialLevel, levelUpRequiredExp, levelUpRate, requiredExpByLevel, level);

    public double RequiredForRange(int startLevel, int targetLevel) => experienceCurve != null ? experienceCurve.Total(initialLevel, startLevel, targetLevel) : BalanceSim.ExperienceRequirements.Total(
        initialLevel, levelUpRequiredExp, levelUpRate, requiredExpByLevel, startLevel, targetLevel);

    /// <summary>レベル成長の数値と関連する条件を検証する</summary>
    public override bool Validate(out string error)
    {
        if (initialLevel < 1) { error = "初期レベルの値が有効範囲外です"; return false; }
        if (experienceCurve != null) return experienceCurve.Validate(out error);
        if (!IsFinite(levelUpRequiredExp) || levelUpRequiredExp < 1f) { error = "初回の必要経験値の値が有効範囲外です"; return false; }
        if (!IsFinite(levelUpRate) || levelUpRate < 1f) { error = "必要経験値の増加倍率の値が有効範囲外です"; return false; }
        if (UsesLevelRequirements)
        {
            for (int i = 0; i < requiredExpByLevel.Length; i++)
                if (!IsFinite(requiredExpByLevel[i]) || requiredExpByLevel[i] < 1f)
                { error = $"Lv {(long)initialLevel + i}の必要経験値は1以上の有限値にしてください"; return false; }
        }
        error = null;
        return true;
    }

    /// <summary>参照先の曲線も値として固定し、Play中に共有プリセットを編集しても影響させない。</summary>
    public PlayerProgressionSettings CreateRuntimeCopy()
    {
        var copy = Instantiate(this);
        copy.hideFlags = HideFlags.HideAndDontSave;
        copy.levelUpRequiredExp = LevelUpRequiredExp;
        copy.levelUpRate = LevelUpRate;
        copy.requiredExpByLevel = CopyLevelRequirements();
        copy.experienceCurve = null;
        return copy;
    }
}


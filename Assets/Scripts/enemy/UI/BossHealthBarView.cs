using TMPro;
using UnityEngine;

/// <summary>出現中のボスの名前とHPを画面上部に表示する。撃破・返却時は非表示にする。</summary>
[DisallowMultipleComponent]
public sealed class BossHealthBarView : MonoBehaviour
{
    [SerializeField] private CanvasGroup visibility;
    [SerializeField] private TMP_Text enemyName;
    [SerializeField] private RectTransform healthFill;

    private BossCombatController displayedBoss;
    private int previousHp = -1;
    private int previousMaxHp = -1;

    private void Awake() => visibility.alpha = 0f;

    private void LateUpdate()
    {
        BossCombatController boss = null;
        // 複数いる場合は最後に出現したボスを表示し、撃破後は残っているボスへ戻す。
        var bosses = BossCombatController.ActiveBosses;
        for (int i = bosses.Count - 1; i >= 0; i--)
        {
            var candidate = bosses[i];
            if (candidate != null && candidate.Health != null && !candidate.Health.IsDead)
            {
                boss = candidate;
                break;
            }
        }

        if (boss == null)
        {
            visibility.alpha = 0f;
            displayedBoss = null;
            return;
        }

        Health health = boss.Health;
        if (displayedBoss != boss)
        {
            displayedBoss = boss;
            enemyName.text = boss.DisplayName;
            previousHp = previousMaxHp = -1;
        }
        if (health.CurrentHP != previousHp || health.MaxHP != previousMaxHp)
        {
            previousHp = health.CurrentHP;
            previousMaxHp = health.MaxHP;
            Vector2 anchor = healthFill.anchorMax;
            anchor.x = health.MaxHP > 0 ? Mathf.Clamp01((float)health.CurrentHP / health.MaxHP) : 0f;
            healthFill.anchorMax = anchor;
        }
        visibility.alpha = 1f;
    }

    private void OnDisable()
    {
        visibility.alpha = 0f;
        displayedBoss = null;
    }
}

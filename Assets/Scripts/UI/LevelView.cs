using APC.Core;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>HUD 좌상단 레벨 + 진행 바 (GDD 11.1, M5-1). 진행 = 누적으로 번 돈 `₩누적/₩다음 장 조건` (M46-1: 레벨 = 장, 최대 레벨이면 `MAX`). 레벨이 오르면 튄다.</summary>
    public sealed class LevelView : MonoBehaviour
    {
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] Site.FullMap fullMap; // 성 맵에만 (R15, 원본 FullMap.Instance)
        [Inject] Data.GameDatabase database;
        [Inject] Site.SiteExpansion siteExpansion; // R15: 원본 SiteExpansion.Instance
        [SerializeField] TMP_Text levelLabel;
        [SerializeField, Tooltip("Filled · Horizontal Image")] Image xpFill;
        [SerializeField] TMP_Text xpLabel;
        [SerializeField] RectTransform punchTarget;
        [SerializeField, Tooltip("경험치 아이콘 (별). XP가 오를 때마다 통통 튄다")] RectTransform xpIcon;
        [SerializeField, Min(0f)] float xpIconPunch = 0.35f;
        [SerializeField, Min(0.05f)] float xpIconPunchDuration = 0.35f;
        [SerializeField, Min(0.05f)] float fillDuration = 0.3f;

        LevelProgress progress;
        int lastTotalXp = -1;

        void Start()
        {
            progress = levelProgress;
            xpFill.fillAmount = 0f;
            castle = fullMap != null && fullMap.Config.Castle;
            if (castle) return; // 새 물류센터는 센터 레벨을 보인다 (Update)

            progress.Level
                .Subscribe(level =>
                {
                    levelLabel.text = $"Lv.{level}";
                    if (level <= 1 || punchTarget == null) return;
                    punchTarget.DOKill(true);
                    punchTarget.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.5f).SetLink(gameObject);
                })
                .AddTo(this);
            progress.Xp.Subscribe(_ => RefreshXp()).AddTo(this);
            progress.Level.Subscribe(_ => RefreshXp()).AddTo(this);
        }

        bool castle;
        int shownStage;

        /// <summary>새 물류센터: 센터 레벨 + 땅 크기 (GDD 11.1).</summary>
        void Update()
        {
            if (!castle || siteExpansion == null) return;
            var expansion = siteExpansion;
            if (shownStage == expansion.Stage.CurrentValue) return;
            shownStage = expansion.Stage.CurrentValue;
            var stages = database.Site.Stages;
            var size = stages[shownStage - 1].size;
            levelLabel.text = $"센터 Lv.{shownStage}";
            xpLabel.text = $"땅 {size.x} × {size.y}칸";
            xpFill.fillAmount = (float)shownStage / stages.Count;
        }

        /// <summary>글자는 누적 번 돈 (`₩1,240/₩2,000`), 바는 이번 레벨 안에서 찬 비율.</summary>
        void RefreshXp()
        {
            var xp = progress.TotalXp - progress.LevelStartXp;
            var toNext = progress.XpToNext;
            if (progress.IsMax) xpLabel.text = "MAX";
            else xpLabel.SetGrouped("₩", progress.TotalXp, "/₩", progress.NextLevelXp);

            // 오를 때만 별이 튄다 (처음 표시 · 같은 값은 제외)
            var total = progress.TotalXp;
            if (lastTotalXp >= 0 && total > lastTotalXp && xpIcon != null)
            {
                xpIcon.DOKill(true);
                xpIcon.DOPunchScale(Vector3.one * xpIconPunch, xpIconPunchDuration, 6, 0.5f).SetLink(gameObject);
            }
            lastTotalXp = total;
            xpFill.DOKill();
            xpFill.DOFillAmount(progress.IsMax ? 1f : toNext > 0 ? Mathf.Clamp01((float)xp / toNext) : 0f, fillDuration).SetEase(Ease.OutCubic).SetLink(gameObject);
        }
    }
}

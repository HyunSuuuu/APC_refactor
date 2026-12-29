using APC.Economy;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 파트 교대 배너 (기존 패널 + 상단 회전 다이얼 Concept A: 호 회전 + 중앙 상단 고정 삼각형 마커).
    /// 하이어라키에 배치된 오브젝트를 SetActive와 DOTween(무료 API만 사용)으로 제어한다.
    /// Anticipation(12°) → Snap → Spring Bounce(40%) · Duration(0.4s) 회전 애니메이션을 재생한다.
    /// 이 오브젝트는 항상 켜 두고 자식 banner만 켜고 끈다.
    /// </summary>
    public sealed class PartShiftBanner : MonoBehaviour
    {
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] BossRoomView bossRoom; // NewGame만
        [Header("기존 배너 참조")]
        [SerializeField] RectTransform banner;
        [SerializeField] CanvasGroup group;
        [SerializeField, Tooltip("아랫줄 `오전 → 오후`")] TMP_Text detailLabel;
        [SerializeField, Min(0.1f)] float holdSeconds = 1.6f;

        [Header("회전 다이얼 하이어라키 참조")]
        [SerializeField] RectTransform wheelRoot;
        [SerializeField] RectTransform topMarker;
        [SerializeField] RectTransform badgeRoot;
        [SerializeField] Image badgeBg;
        [SerializeField] TMP_Text badgeLabel;

        [Header("회전 다이얼 물리 수치 (샘플 UI 기준)")]
        [SerializeField, Range(0f, 30f)] float anticipationDeg = 12f;
        [SerializeField, Range(0.1f, 1f)] float springBounce = 0.4f;
        [SerializeField, Min(0.1f)] float dialDuration = 0.4f;

        static readonly string[] BadgeNames = { "오전 · AM", "오후 · PM", "새벽 · DAWN" };

        Sequence sequence;
        bool waiting; // 레벨업 배너가 떠 있어 끝나길 기다림

        /// <summary>떠 있거나 기다리는 중. 레벨업 배너는 이게 false일 때만 시작한다 (2026-12-10: 겹치면 파트 변경 먼저 → 레벨업).</summary>
        public static bool Busy { get; private set; }

        void Awake()
        {
            if (banner != null) banner.gameObject.SetActive(false);
        }

        void Start()
        {
            if (partService != null)
                partService.OnShift.Subscribe(_ => Request()).AddTo(this);
        }

        bool InBossRoom => bossRoom != null && bossRoom.IsOpen;

        void Request()
        {
            if (InBossRoom) return; // 사장실 화면 위에는 안 띄운다 (2026-12-28 사용자)
            if (LevelUpBanner.Showing) { waiting = Busy = true; return; } // 이미 도는 레벨업은 끊지 않고 끝난 뒤 바로
            Show();
        }

        void Update()
        {
            if (Busy && InBossRoom) // 떠 있거나 기다리는 중에 사장실에 들어감
            {
                sequence?.Kill();
                banner.gameObject.SetActive(false);
                waiting = Busy = false;
            }
            if (!waiting || LevelUpBanner.Showing) return;
            waiting = false;
            Show();
        }

        void OnDestroy()
        {
            sequence?.Kill();
            Busy = false;
        }

        void Show()
        {
            var parts = partService;
            if (parts == null) return;
            var toPart = Mathf.Clamp(parts.Part.CurrentValue, 1, PartService.PartsPerDay);
            var fromPart = toPart > 1 ? toPart - 1 : PartService.PartsPerDay;

            if (detailLabel != null)
            {
                var before = parts.Tutorial ? "하차" : PartService.PartName(fromPart);
                var after = parts.Tutorial ? "상차" : PartService.PartName(toPart);
                detailLabel.text = $"{before} → {after}";
            }

            PlayShift(fromPart, toPart);
        }

        /// <summary>파트 변경 회전 다이얼 애니메이션 재생 (1=오전, 2=오후, 3=새벽).</summary>
        public void PlayShift(int fromPart, int toPart)
        {
            if (banner == null) { Busy = false; return; }

            sequence?.Kill();
            Busy = true;

            var fromIdx = Mathf.Clamp(fromPart - 1, 0, 2);
            var toIdx = Mathf.Clamp(toPart - 1, 0, 2);

            if (detailLabel != null && (partService == null || !partService.Tutorial))
                detailLabel.text = $"{PartService.PartName(fromIdx + 1)} → {PartService.PartName(toIdx + 1)}";

            // Unity Z 양수 = 반시계 회전 (오전 0° → 오후 +120° → 새벽 +240° → 다음날 오전 +360°)
            var startAngle = fromIdx * 120f;
            var step = (toIdx - fromIdx + 3) % 3;
            if (step == 0) step = 1;
            var targetAngle = startAngle + step * 120f;

            if (wheelRoot != null) wheelRoot.localEulerAngles = new Vector3(0f, 0f, startAngle);
            if (topMarker != null) topMarker.localScale = Vector3.one;
            if (badgeRoot != null) badgeRoot.localScale = Vector3.one;
            ApplyBadge(fromIdx);

            banner.gameObject.SetActive(true);
            if (group != null) group.alpha = 0f;
            banner.localScale = new Vector3(1.12f, 0.85f, 1f);

            var latched = false;
            var dialTween = DOVirtual.Float(0f, 1f, dialDuration, t =>
            {
                var angle = EvaluateToonSpringAngle(t, startAngle, targetAngle, anticipationDeg, springBounce);
                if (wheelRoot != null) wheelRoot.localEulerAngles = new Vector3(0f, 0f, angle);

                if (!latched && t >= 0.56f)
                {
                    latched = true;
                    ApplyBadge(toIdx);
                    if (badgeRoot != null)
                    {
                        badgeRoot.DOKill();
                        badgeRoot.localScale = Vector3.one * 0.86f;
                        DOTween.Sequence()
                            .Append(badgeRoot.DOScale(1.08f, 0.12f).SetEase(Ease.OutQuad))
                            .Append(badgeRoot.DOScale(1f, 0.14f).SetEase(Ease.OutBack))
                            .SetLink(gameObject);
                    }

                    if (topMarker != null)
                    {
                        topMarker.DOKill();
                        topMarker.localScale = Vector3.one;
                        DOTween.Sequence()
                            .Append(topMarker.DOScale(new Vector3(1.16f, 0.88f, 1f), 0.06f).SetEase(Ease.OutQuad))
                            .Append(topMarker.DOScale(Vector3.one, 0.14f).SetEase(Ease.OutBack))
                            .SetLink(gameObject);
                    }
                }
            }).SetEase(Ease.Linear);

            sequence = DOTween.Sequence();
            if (group != null) sequence.Append(group.DOFade(1f, 0.16f).SetEase(Ease.OutQuad));
            sequence.Join(banner.DOScale(1f, 0.22f).SetEase(Ease.OutBack))
                .AppendInterval(0.08f)
                .Append(dialTween)
                .AppendInterval(holdSeconds);
            if (group != null) sequence.Append(group.DOFade(0f, 0.28f).SetEase(Ease.InQuad));
            sequence.Join(banner.DOScale(0.92f, 0.28f).SetEase(Ease.InQuad))
                .OnComplete(() => { banner.gameObject.SetActive(false); Busy = false; })
                .SetLink(gameObject);
        }

        /// <summary>
        /// HTML 샘플 UI의 evaluateToonSpringAngle 2단계 물리 커브:
        /// Stage 1 (0 ~ 0.24): Anticipation (반대 방향 뒤로 땡김, EaseOutQuad)
        /// Stage 2 (0.24 ~ 1.0): 급회전 + 감쇠 조화 진동(Spring Bounce)
        /// </summary>
        static float EvaluateToonSpringAngle(float t, float startAngle, float targetAngle, float antDeg, float bounce)
        {
            var delta = targetAngle - startAngle;
            if (Mathf.Abs(delta) < 0.001f) return targetAngle;

            var dir = delta >= 0f ? 1f : -1f;
            var scaleFactor = Mathf.Clamp(Mathf.Abs(delta) / 90f, 0.75f, 1.35f);
            var pullBack = startAngle - dir * (antDeg * scaleFactor);

            const float split = 0.24f;
            if (t < split)
            {
                var u = t / split;
                var easeOut = 1f - (1f - u) * (1f - u);
                return startAngle + (pullBack - startAngle) * easeOut;
            }

            var u2 = (t - split) / (1f - split);
            var travel = targetAngle - pullBack;
            var zeta = 0.42f - bounce * 0.20f;
            var omega = 9.5f + bounce * 6.5f;
            var decay = Mathf.Exp(-zeta * omega * u2);
            var springWave = decay * Mathf.Cos(omega * u2);
            var endCorrection = Mathf.Exp(-zeta * omega) * Mathf.Cos(omega) * u2;
            var progress = 1f - (springWave - endCorrection);
            return pullBack + travel * progress;
        }

        void ApplyBadge(int phaseIdx)
        {
            var bgColor = phaseIdx == 0 ? PartDialArt.PhaseAm
                : phaseIdx == 1 ? PartDialArt.PhasePm
                : PartDialArt.PhaseDawn;
            var textColor = phaseIdx == 0 ? PartDialArt.InkBrown : PartDialArt.PanelIvory;

            if (badgeBg != null) badgeBg.color = bgColor;
            if (badgeLabel != null)
            {
                badgeLabel.text = BadgeNames[phaseIdx];
                badgeLabel.color = textColor;
            }
        }
    }
}

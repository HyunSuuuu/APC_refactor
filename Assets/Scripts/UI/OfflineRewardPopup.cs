using System;
using APC.Ads;
using APC.Core;
using APC.Offline;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 오프라인 보상 월급 봉투 팝업 UI (샘플 02. 크래프트 월급 봉투 · DOTween 무료 API만 사용).
    /// 가로(landscape) · 세로(portrait) 레이아웃을 분리해 화면 방향에 맞춰 자동 전환한다.
    /// 닫힌 봉투 클릭 → 덮개 열림 + 정산 종이 슬라이드업 + 정산 완료 도장 쾅 →
    /// 하단 절반 폭 [보상 받기] / 절반 폭 [광고 2배](AdService 연동)로 수령한다.
    /// </summary>
    public sealed class OfflineRewardPopup : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Ads.AdService adService; // R2-5
        [Inject] Offline.OfflineRewardService offline; // R2-5
        const string AdPlacementId = "offline_double";

        [Serializable]
        public sealed class View
        {
            public GameObject root;

            [Header("1단계: 닫힌 월급 봉투")]
            public RectTransform closedRoot;
            public Button openButton;
            public RectTransform closedFlap;
            public RectTransform sealBadge;
            public TMP_Text closedMessageLabel;

            [Header("2단계: 열린 월급 봉투 + 정산 종이")]
            public RectTransform openedRoot;
            public RectTransform paperRect;
            public CanvasGroup paperGroup;
            public RectTransform stampBadge;
            public TMP_Text elapsedHeaderLabel;
            public TMP_Text netAmountLabel;
            public TMP_Text grossTitleLabel;
            public TMP_Text grossValueLabel;
            public TMP_Text wageValueLabel;
            public TMP_Text utilityValueLabel;
            public TMP_Text progressTextLabel;
            public Image progressFillBar;

            [Header("하단 2분할 버튼 (보상 받기 · 광고 2배)")]
            public Button claimButton;
            public TMP_Text claimButtonLabel;
            public Button adDoubleButton;
            public TMP_Text adDoubleButtonLabel;

            [NonSerialized] public Vector2 paperRestPos;
        }

        [Header("루트")]
        [SerializeField] GameObject overlay;
        [SerializeField] CanvasGroup overlayGroup;

        [Header("가로 / 세로 분리 레이아웃")]
        [SerializeField] View landscape = new();
        [SerializeField] View portrait = new();

        OfflineResult current;
        View activeView;
        bool isOpen;
        bool isEnvelopeOpened;
        bool isOpening;
        bool isClaiming;
        bool lastPortrait;
        Sequence activeSeq;
        Tween sealPulse;

        void Awake()
        {
            InitView(landscape);
            InitView(portrait);
            if (overlay != null) overlay.SetActive(false);
        }

        void InitView(View v)
        {
            if (v == null) return;
            if (v.paperRect != null) v.paperRestPos = v.paperRect.anchoredPosition;
            if (v.openButton != null) v.openButton.onClick.AddListener(OnClickOpenEnvelope);
            if (v.claimButton != null) v.claimButton.onClick.AddListener(OnClickClaim);
            if (v.adDoubleButton != null) v.adDoubleButton.onClick.AddListener(OnClickAdDouble);
        }

        void Start()
        {
            var svc = offline;
            if (svc == null) return;
            svc.OnRewardReady.Subscribe(Show).AddTo(this);
            if (svc.PendingResult is { } pending) Show(pending);
        }

        void Update()
        {
            if (!isOpen) return;
            var isPortraitNow = Screen.height > Screen.width;
            if (isPortraitNow != lastPortrait)
                ApplyOrientation(isPortraitNow, animate: false);
        }

        void OnDestroy()
        {
            activeSeq?.Kill();
            sealPulse?.Kill();
        }

        /// <summary>월급 봉투 팝업을 닫힌 상태로 띄운다.</summary>
        public void Show(OfflineResult result)
        {
            if (overlay == null) return;
            activeSeq?.Kill();
            sealPulse?.Kill();

            current = result;
            isOpen = true;
            isEnvelopeOpened = false;
            isOpening = false;
            isClaiming = false;

            gameManager?.OpenPopup();

            BindView(landscape, result);
            BindView(portrait, result);

            overlay.SetActive(true);
            ApplyOrientation(Screen.height > Screen.width, animate: true);
        }

        void ApplyOrientation(bool isPortraitNow, bool animate)
        {
            lastPortrait = isPortraitNow;
            var next = isPortraitNow && portrait != null && portrait.root != null ? portrait : landscape;
            if (landscape != null && landscape.root != null) landscape.root.SetActive(next == landscape);
            if (portrait != null && portrait.root != null) portrait.root.SetActive(next == portrait);
            activeView = next;
            if (activeView == null) return;

            sealPulse?.Kill();
            if (!isEnvelopeOpened)
            {
                if (activeView.closedRoot != null)
                {
                    activeView.closedRoot.gameObject.SetActive(true);
                    activeView.closedRoot.localScale = animate ? Vector3.one * 0.86f : Vector3.one;
                }
                if (activeView.closedFlap != null) activeView.closedFlap.localScale = Vector3.one;
                if (activeView.sealBadge != null) activeView.sealBadge.localScale = Vector3.one;
                if (activeView.openedRoot != null) activeView.openedRoot.gameObject.SetActive(false);

                if (animate)
                {
                    if (overlayGroup != null) overlayGroup.alpha = 0f;
                    activeSeq?.Kill();
                    activeSeq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
                    if (overlayGroup != null) activeSeq.Append(overlayGroup.DOFade(1f, 0.2f).SetEase(Ease.OutQuad));
                    if (activeView.closedRoot != null) activeSeq.Join(activeView.closedRoot.DOScale(1f, 0.28f).SetEase(Ease.OutBack));
                }

                if (activeView.sealBadge != null)
                {
                    sealPulse = activeView.sealBadge.DOScale(1.08f, 0.55f)
                        .SetLoops(-1, LoopType.Yoyo)
                        .SetEase(Ease.InOutSine)
                        .SetUpdate(true)
                        .SetLink(gameObject);
                }
            }
            else
            {
                if (activeView.closedRoot != null) activeView.closedRoot.gameObject.SetActive(false);
                if (activeView.openedRoot != null)
                {
                    activeView.openedRoot.gameObject.SetActive(true);
                    activeView.openedRoot.localScale = Vector3.one;
                }
                if (activeView.paperRect != null) activeView.paperRect.anchoredPosition = activeView.paperRestPos;
                if (activeView.paperGroup != null) activeView.paperGroup.alpha = 1f;
                if (activeView.stampBadge != null)
                {
                    activeView.stampBadge.gameObject.SetActive(true);
                    activeView.stampBadge.localScale = Vector3.one;
                    activeView.stampBadge.localEulerAngles = new Vector3(0f, 0f, 10f);
                }
            }
        }

        void BindView(View v, OfflineResult result)
        {
            if (v == null || v.root == null) return;

            var maxHours = gameManager != null ? database.Economy.OfflineMaxHours : 5f;
            var elapsedText = FormatDuration(result.ElapsedSeconds);
            var countedText = FormatDuration(result.CountedSeconds);
            var pct = maxHours > 0f ? Mathf.Clamp01((float)(result.CountedSeconds / (maxHours * 3600.0))) : 1f;

            if (v.closedMessageLabel != null)
                v.closedMessageLabel.text = $"알바 {result.WorkerCount}명이 <color=#C86D44>{elapsedText}</color> 동안\n일한 정산서가 도착했어요";

            if (v.elapsedHeaderLabel != null) v.elapsedHeaderLabel.text = $"{elapsedText} 근무 완료";
            if (v.netAmountLabel != null) v.netAmountLabel.text = $"{result.Net:N0}₩";
            if (v.grossTitleLabel != null) v.grossTitleLabel.text = $"알바 {result.WorkerCount}명 수익";
            if (v.grossValueLabel != null) v.grossValueLabel.text = $"+{result.Gross:N0}₩";
            if (v.wageValueLabel != null) v.wageValueLabel.text = $"-{result.Wages:N0}₩";
            if (v.utilityValueLabel != null) v.utilityValueLabel.text = $"-{result.Utility:N0}₩";
            if (v.progressTextLabel != null) v.progressTextLabel.text = $"{countedText} / {maxHours:0.#}시간";

            if (v.progressFillBar != null)
            {
                v.progressFillBar.gameObject.SetActive(pct > 0.001f);
                v.progressFillBar.rectTransform.anchorMax = new Vector2(pct, 1f);
            }

            if (v.claimButtonLabel != null) v.claimButtonLabel.text = $"보상 받기\n+₩{result.Net:N0}";
            if (v.adDoubleButtonLabel != null) v.adDoubleButtonLabel.text = $"광고 2배\n+₩{result.Net * 2:N0}";
            if (v.claimButton != null) v.claimButton.interactable = true;
            if (v.adDoubleButton != null) v.adDoubleButton.interactable = result.Net > 0;
        }

        void OnClickOpenEnvelope()
        {
            if (!isOpen || isOpening || isEnvelopeOpened || activeView == null) return;
            isOpening = true;
            sealPulse?.Kill();
            activeSeq?.Kill();

            var v = activeView;
            var slideDist = v == portrait ? 160f : 110f;

            // DOTween Free: 봉인 팝 + 덮개 열림 → 정산 종이 슬라이드업 + 정산 완료 도장 쾅
            activeSeq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (v.sealBadge != null) activeSeq.Append(v.sealBadge.DOScale(0f, 0.14f).SetEase(Ease.InBack));
            if (v.closedFlap != null) activeSeq.Join(v.closedFlap.DOScaleY(-0.35f, 0.20f).SetEase(Ease.InOutQuad));
            activeSeq.AppendCallback(() =>
            {
                isEnvelopeOpened = true;
                if (v.closedRoot != null) v.closedRoot.gameObject.SetActive(false);
                if (v.openedRoot != null)
                {
                    v.openedRoot.gameObject.SetActive(true);
                    v.openedRoot.localScale = Vector3.one;
                }
                if (v.paperRect != null) v.paperRect.anchoredPosition = v.paperRestPos + Vector2.down * slideDist;
                if (v.paperGroup != null) v.paperGroup.alpha = 0.2f;
                if (v.stampBadge != null)
                {
                    v.stampBadge.localScale = Vector3.one * 2.1f;
                    v.stampBadge.localEulerAngles = new Vector3(0f, 0f, 18f);
                    v.stampBadge.gameObject.SetActive(false);
                }
            });

            if (v.paperRect != null) activeSeq.Append(v.paperRect.DOAnchorPosY(v.paperRestPos.y, 0.42f).SetEase(Ease.OutBack));
            if (v.paperGroup != null) activeSeq.Join(v.paperGroup.DOFade(1f, 0.28f).SetEase(Ease.OutQuad));

            if (v.stampBadge != null)
            {
                activeSeq.AppendCallback(() => v.stampBadge.gameObject.SetActive(true));
                activeSeq.Append(v.stampBadge.DOScale(1f, 0.22f).SetEase(Ease.OutBack));
                activeSeq.Join(v.stampBadge.DOLocalRotate(new Vector3(0f, 0f, 10f), 0.22f).SetEase(Ease.OutQuad));
                if (v.openedRoot != null) activeSeq.Join(v.openedRoot.DOPunchScale(Vector3.one * 0.03f, 0.18f, 4, 0.5f));
            }
        }

        void OnClickClaim()
        {
            if (!isOpen || isClaiming) return;
            isClaiming = true;
            SetButtonsInteractable(false);
            if (offline != null) offline.AcceptReward(1);
            CloseAnimated();
        }

        void OnClickAdDouble()
        {
            if (!isOpen || isClaiming || current.Net <= 0) return;
            isClaiming = true;
            SetButtonsInteractable(false);

            var ads = adService;
            if (ads == null)
            {
                isClaiming = false;
                SetButtonsInteractable(true);
                return;
            }

            ads.ShowRewarded(
                AdPlacementId,
                onRewarded: () =>
                {
                    if (this == null) return;
                    if (offline != null) offline.AcceptReward(2);
                    CloseAnimated();
                },
                onFailed: reason =>
                {
                    if (this == null) return;
                    Debug.LogWarning($"[OfflineRewardPopup] 광고 실패: {reason}");
                    isClaiming = false;
                    SetButtonsInteractable(true);
                });
        }

        void SetButtonsInteractable(bool interactable)
        {
            SetViewButtons(landscape, interactable);
            SetViewButtons(portrait, interactable);
        }

        void SetViewButtons(View v, bool interactable)
        {
            if (v == null) return;
            if (v.claimButton != null) v.claimButton.interactable = interactable;
            if (v.adDoubleButton != null) v.adDoubleButton.interactable = interactable && current.Net > 0;
        }

        void CloseAnimated()
        {
            activeSeq?.Kill();
            sealPulse?.Kill();
            activeSeq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (overlayGroup != null) activeSeq.Append(overlayGroup.DOFade(0f, 0.22f).SetEase(Ease.InQuad));
            if (activeView != null && activeView.openedRoot != null)
                activeSeq.Join(activeView.openedRoot.DOScale(0.92f, 0.22f).SetEase(Ease.InQuad));
            activeSeq.OnComplete(() =>
            {
                isOpen = false;
                if (overlay != null) overlay.SetActive(false);
                gameManager?.ClosePopup();
            });
        }

        static string FormatDuration(double totalSeconds)
        {
            var totalMin = Mathf.Max(1, Mathf.FloorToInt((float)(totalSeconds / 60.0)));
            var h = totalMin / 60;
            var m = totalMin % 60;
            if (h == 0) return $"{m}분";
            if (m == 0) return $"{h}시간";
            return $"{h}시간 {m}분";
        }
    }
}

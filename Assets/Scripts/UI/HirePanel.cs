using APC.Core;
using APC.Economy;
using APC.Site;
using APC.Staff;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 인사 책상 창의 `공고` 탭 (GDD 10.1). 후보 카드 3장 + 오른쪽 위 다음 교체까지 남은 시간 · [새로고침](유료 ₩가격, M23-3).
    /// 파산 중이고 오늘 구제 광고를 아직 쓰지 않았으면 새로고침 버튼 자리에 [광고: 긴급 구제] 버튼을 표시한다.
    /// 도장(Stamp)은 팝업에 하나 있고 계약 탭과 같이 쓴다.
    /// 고용해도 팝업은 열린 채라 연달아 고용할 수 있다. 후보 · 고용 규칙은 StaffService가 정한다.
    /// </summary>
    public sealed class HirePanel : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.Wallet playerWallet; // R2-5
        [Inject] APC.Rules.IAds adService; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 새 물류센터 — 하루가 없어 공고 대신 [새 후보 보기]
        [SerializeField] HireCard[] cards;
        [SerializeField, Tooltip("알바 n/최대 · 보유 재화 (분리 패널이 없을 때)")] TMP_Text headerLabel;
        [SerializeField] TMP_Text staffCountLabel;
        [SerializeField] TMP_Text cashLabel;
        [SerializeField, Tooltip("다음 후보 자동 교체까지")] TMP_Text timerLabel;
        [SerializeField] Button refreshButton;
        [SerializeField] Button adReliefButton;

        [Header("도움말")]
        [SerializeField] Button helpButton;
        [SerializeField] GameObject helpOverlay;
        [SerializeField] Button helpCloseButton;
        [SerializeField] Button helpBackdropButton;

        TMP_Text refreshLabel;
        TMP_Text adReliefLabel;

        void Awake()
        {
            if (headerLabel != null)
            {
                headerLabel.enableAutoSizing = true;
                headerLabel.fontSizeMax = headerLabel.fontSize > 0f ? headerLabel.fontSize : 36f;
                headerLabel.fontSizeMin = 20f;
            }
            if (refreshButton != null)
            {
                refreshLabel = refreshButton.GetComponentInChildren<TMP_Text>(true);
                if (fullMap.IsCenter()) // 공고 횟수 줄이 없으니 칸 가운데로
                {
                    var rect = (RectTransform)refreshButton.transform;
                    rect.anchorMin = new Vector2(0f, 0.5f);
                    rect.anchorMax = new Vector2(1f, 0.5f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = Vector2.zero;
                }
                refreshButton.onClick.AddListener(() =>
                {
                    var staff = staffService;
                    if (staff != null && staff.TryPost()) Refresh(); // 공고 (M50-5). 돈이 모자라면 버튼이 꺼져 있어 오지 않는다
                });
            }
            if (adReliefButton != null)
            {
                adReliefLabel = adReliefButton.GetComponentInChildren<TMP_Text>(true);
                adReliefButton.onClick.AddListener(OnAdReliefClicked);
                adReliefButton.gameObject.SetActive(false);
            }
            if (helpOverlay != null) helpOverlay.SetActive(false);
            if (helpButton != null) helpButton.onClick.AddListener(() => { if (helpOverlay != null) helpOverlay.SetActive(!helpOverlay.activeSelf); });
            if (helpCloseButton != null) helpCloseButton.onClick.AddListener(() => { if (helpOverlay != null) helpOverlay.SetActive(false); });
            if (helpBackdropButton != null) helpBackdropButton.onClick.AddListener(() => { if (helpOverlay != null) helpOverlay.SetActive(false); });
        }

        void Start()
        {
            if (staffService != null)
            {
                staffService.OnCandidatesChanged.Subscribe(_ => Refresh()).AddTo(this);
                staffService.OnWorkersChanged.Subscribe(_ => Refresh()).AddTo(this);
            }
            if (partService != null)
                partService.Part.Subscribe(_ => Refresh()).AddTo(this);
            if (playerWallet != null)
                playerWallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnEnable()
        {
            if (helpOverlay != null) helpOverlay.SetActive(false);
            Refresh();
        }

        void OnDisable()
        {
            if (helpOverlay != null) helpOverlay.SetActive(false);
        }

        int shownSeconds = int.MinValue; // 글자가 바뀔 때만 넣는다 — 매 프레임 문자열 · TMP 메시 다시 만들기 (2026-11-25)

        void Update()
        {
            if (timerLabel == null) return;
            timerLabel.enabled = !fullMap.IsCenter();
            var staff = staffService;
            var posts = staff == null ? 0 : staff.PostsToday;
            if (posts == shownSeconds) return;
            shownSeconds = posts;
            timerLabel.text = $"오늘 공고 {posts}번"; // M50-5 (옛 다음 교체 시계)
        }

        /// <summary>도장이 후보 카드에 찍혔다. 고용했으면 true.</summary>
        public bool TryHire(HireCard card)
        {
            var staff = staffService;
            if (staff == null || card.Candidate == null) return false;
            if (staff.TryHire(card.Candidate, out var block))
            {
                card.ShowHired(); // 다시 그리기는 OnCandidatesChanged가
                return true;
            }
            card.ShowBlocked(block);
            return false;
        }

        void OnAdReliefClicked()
        {
            var parts = partService;
            if (parts == null || !parts.Bankrupt) return;
            var ads = adService;
            if (ads == null || ads.IsShowing || !ads.CanUseReliefToday(parts.Day)) return;

            if (adReliefButton != null) adReliefButton.interactable = false;
            var reliefDay = parts.Day;
            ads.ShowRewarded(
                "hire_bankrupt_relief",
                () =>
                {
                    ads.MarkReliefUsed(reliefDay);
                    var wallet = playerWallet;
                    if (wallet != null)
                    {
                        var relief = Mathf.Max(1, -wallet.Cash.CurrentValue);
                        wallet.Add(relief);
                    }
                    Refresh();
                },
                _ => Refresh());
        }

        void Refresh()
        {
            var staff = staffService;
            var gm = gameManager;
            if (staff == null || gm == null) return;

            var parts = partService;
            var cash = playerWallet.Cash.CurrentValue;
            var bankrupt = parts != null && parts.Bankrupt;
            var canUseAd = bankrupt && (adService == null || adService.CanUseReliefToday(parts.Day));
            var showAdRelief = canUseAd && adReliefButton != null;

            var limit = staffService.HireLimit;
            var countText = limit == int.MaxValue ? $"{staff.Workers.Count}" : $"{staff.Workers.Count}/{limit}"; // 뽑기 한도 = 자리 × 3 (M50-4, 옛 M46-1 제한 없음)
            if (staffCountLabel != null) staffCountLabel.text = countText;
            if (cashLabel != null) cashLabel.text = bankrupt ? $"<color=#D92626>-₩{Mathf.Max(0, -cash):N0}</color>" : $"{cash:N0}";

            if (headerLabel != null)
            {
                if (staffCountLabel != null && cashLabel != null)
                {
                    headerLabel.gameObject.SetActive(bankrupt);
                    if (bankrupt) headerLabel.text = $"<color=#D92626>파산 중 (부채 ₩{Mathf.Max(0, -cash):N0}) · 빚을 다 갚으면 불이 켜져요</color>";
                }
                else
                {
                    headerLabel.gameObject.SetActive(true);
                    headerLabel.text = bankrupt
                        ? $"<color=#D92626>파산 중 (부채 ₩{Mathf.Max(0, -cash):N0}) · 빚을 다 갚으면 불이 켜져요</color>"
                        : $"알바 {countText}   ·   보유 재화 {cash:N0}";
                }
            }

            var refreshCost = staff.PostCost;
            if (refreshButton != null)
            {
                refreshButton.gameObject.SetActive(!showAdRelief);
                refreshButton.interactable = !bankrupt && cash >= refreshCost;
            }
            if (refreshLabel != null) // 후보가 없으면 공고 올리기, 있으면 다시 공고 (M50-5)
                refreshLabel.text = fullMap.IsCenter() ? "새 후보 보기 · 무료" : $"{(staff.Candidates.Count == 0 ? "공고 올리기" : "다시 공고")} · {(refreshCost == 0 ? "무료" : $"₩{refreshCost:N0}")}";

            if (adReliefButton != null)
            {
                adReliefButton.gameObject.SetActive(showAdRelief);
                adReliefButton.interactable = showAdRelief && (adService == null || !adService.IsShowing);
                if (adReliefLabel != null) adReliefLabel.text = "광고: 긴급 구제";
            }

            if (cards == null) return;
            for (var i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null) continue;
                var visible = i < staff.Candidates.Count;
                cards[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var candidate = staff.Candidates[i];
                cards[i].Bind(i + 1, candidate, gm.Database.Staff, cash >= staff.GetHireCost(candidate) && !staff.HireFull, staff.HireFull);
            }
        }
    }
}

using System.Collections.Generic;
using APC.Core;
using APC.Economy;
using APC.Staff;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 하루 끝 영수증 출력기 (GDD 8.3, 12.3, UI 샘플 BillScene 방식 2026-11-20, M26 · UtilityCard). 새벽 파트가 끝나면 열리고 게임이 멈춘다.
    /// 배경이 어두워지고 출력기가 아래에서 올라온 뒤, 영수증이 끊기지 않고 한 번에 이어서 올라오며(2026-12-29, 옛: 줄마다 한 칸씩. 출력기 떨림 · LED 깜빡임)
    /// 머리(`[일일 물류 정산서]` · DAY N) → 오늘 수입 · 알바비 · 출고(트럭 · 상자) → 순수익 + `정산 완료` 도장 쾅 → 공과금 카드(UtilityCard) → 안내 · 뜯기 안내.
    /// 출력 중 화면을 누르면 끝까지 건너뛴다.
    /// 출력기 = 배출구 · 몸체를 틈 없이 쌓고, 영수증은 그 위 마스크 안에서 배출구 틈부터 올라온다 (2026-11-20).
    /// 영수증 윗부분은 나온 길이만큼 화면 안쪽(뒤)으로 말려 넘어간다 (ReceiptCurl, UI 샘플과 같음). 올라오는 동안 살짝 일렁이고, 뜯을 때 더 말린다.
    /// 출력이 끝나면 조금 더 밀려 나오고 배출구 바로 위에 절취선이 나타난다 (ReceiptTear, 2026-11-23).
    /// [확인] = 화면 어디를 눌러도 (배경 · 종이 · 출력기) → 절취선을 따라 왼쪽부터 '드-드-드-득' 뜯기며(단계마다 화면 흔들림, 끊길 때 크게)
    /// 위로 날아가고, 남은 조각은 배출구로 들어가고, 출력기가 내려간 뒤 PartService.Confirm (다음 1파트).
    /// 새 물류센터(NewGame): 주황 장난감 계산대 모양. 일급은 이미 나간 뒤라 끝난 하루를 보여 주기만 하고, 공과금 카드가 없다 (GDD 8.2).
    /// 이 오브젝트는 항상 켜 두고 자식 body만 켜고 끈다.
    /// </summary>
    public sealed class SettlementPopup : MonoBehaviour, IPointerClickHandler
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.Wallet playerWallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Rules.IAds adService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] BossRoomView bossRoom; // NewGame만
        [SerializeField, Tooltip("사장실에 있는 동안 지나간 정산을 다시 보는 버튼 (NewGame만)")] SettlementButton passedButton;
        [SerializeField] GameObject body;
        [SerializeField, Tooltip("배경 어둡게 + 출력 중 누르면 건너뛰기")] Button dim;
        [SerializeField, Range(0f, 1f)] float dimAlpha = 0.7f;

        [Header("출력기")]
        [SerializeField, Tooltip("올라오기 · 떨림 대상")] RectTransform printer;
        [SerializeField] Image led;
        [SerializeField, Tooltip("LED 뒤 번짐 (알파 · 크기로 깜빡임)")] Image ledGlow;
        [SerializeField] TMP_Text statusLabel;
        [SerializeField] Color printingColor = new(1f, 0.72f, 0.15f);
        [SerializeField] Color readyColor = new(0.25f, 0.9f, 0.45f);

        [Header("영수증")]
        [SerializeField, Tooltip("배출구 위로 나온 만큼 보이는 마스크 안, 위 끝 기준(pivot y 1) · 아래 가운데 고정")] RectTransform paper;
        [SerializeField] CanvasGroup paperGroup;
        [SerializeField, Tooltip("머리의 `DAY N`")] TMP_Text titleLabel;
        [SerializeField, Tooltip("출력 순서대로 (머리 · 수익 · 시급 · 출고 · 순수익(도장) · 공과금 카드 · 알바 안내 · 뜯기 안내). 줄마다 CanvasGroup")] CanvasGroup[] rows;
        [SerializeField, Tooltip("오늘 수입")] TMP_Text outboundValue;
        [SerializeField, Tooltip("알바비")] TMP_Text wageValue;
        [SerializeField, Tooltip("그 밖의 지출 (NewGame만)")] TMP_Text otherValue;
        [SerializeField, Tooltip("머리의 달력 날짜를 물어볼 HUD (NewGame만)")] PartDialHud calendar;
        [SerializeField, Tooltip("출고 트럭 · 상자")] TMP_Text shippedValue;

        [Header("공과금 카드 (UtilityCard)")]
        [SerializeField, Tooltip("공과금 카드 패널 (CanvasGroup)")] CanvasGroup utilityCard;
        [SerializeField, Tooltip("공과금 제목 라벨")] TMP_Text utilityLabel;
        [SerializeField, Tooltip("공과금 금액")] TMP_Text utilityValue;
        [SerializeField, Tooltip("공과금 하단 안내 줄")] TMP_Text utilityNoteLabel;
        [SerializeField, Tooltip("공과금 카드 테두리")] Graphic utilityBorder;
        [SerializeField, Tooltip("D-1 강조 배경 하이라이트")] Graphic utilityHighlight;
        [SerializeField, Tooltip("D-0 완납 도장 마크")] RectTransform utilityPaidStamp;
        [SerializeField] Color utilityNormalColor = new(0.35f, 0.25f, 0.16f);
        [SerializeField] Color utilityNoteColor = new(0.522f, 0.392f, 0.278f);
        [SerializeField] Color utilityNormalBorderColor = new(0.816f, 0.741f, 0.620f, 1f);
        [SerializeField] Color utilityD1BorderColor = new(0.88f, 0.16f, 0.28f, 1f);

        [SerializeField, Tooltip("순수익")] TMP_Text totalValue;
        [SerializeField, Tooltip("안내: 미납 · 벌금 · 딱지 · 파산 팁 (M26)")] TMP_Text staffLabel;
        [SerializeField, Tooltip("`정산 완료` 도장 (CanvasGroup)")] RectTransform stamp;
        [SerializeField] Button confirmButton;
        [SerializeField] Button adReliefButton;
        [SerializeField] Color incomeColor = new(0.02f, 0.59f, 0.41f);
        [SerializeField] Color expenseColor = new(0.88f, 0.11f, 0.28f);
        [SerializeField, Min(0.05f), Tooltip("한 항목만큼 올라오는 시간 (초)")] float feedDuration = 0.34f;
        [SerializeField, Min(0.1f), Tooltip("항목과 항목 사이 (초) — 올라오고 남는 시간만큼 멈춘다")] float rowInterval = 0.58f;
        [SerializeField, Min(0.1f), Tooltip("나오는 중에 눌렀을 때: 영수증 전체를 뽑는 데 걸리는 시간 (초), 남은 길이만큼만 쓴다 `임시`")] float hurrySeconds = 0.4f;

        [Header("[확인] 버튼 (M17-2)")]
        [SerializeField, Min(1f), Tooltip("출력이 끝난 뒤 이 시간(초) 안에 누르지 않으면 자동으로 넘어감 `임시`")] float autoConfirmSeconds = 5f;
        [SerializeField, Tooltip("흔들림 간격 (초)")] float shakeInterval = 1f;
        [SerializeField, Tooltip("흔들림 각도 (도)")] float shakeDegrees = 12f;

        [Header("장난감 계산대 (NewGame만)")]
        [SerializeField, Tooltip("줄이 나올 때마다 하나씩 눌리는 숫자 단추")] RectTransform[] keys;
        [SerializeField, Tooltip("출력이 끝나면 오른쪽에 누워 있다가 반시계로 돌아 서는 `OK!` 표지판 (아래 끝이 축)")] CanvasGroup flag;

        [Header("말림")]
        [SerializeField, Tooltip("영수증 루트의 말림 변형기")] ReceiptCurl curl;
        [SerializeField, Range(0f, 260f)] float curlMaxDegrees = 190f;
        [SerializeField, Tooltip("이만큼 나오면 최대 각도 (UI 유닛)")] float curlRampDistance = 560f;
        [SerializeField, Tooltip("한 항목이 올라올 때 펄럭임 (도)")] float feedFlutterDegrees = 18f;
        [SerializeField, Tooltip("뜯을 때 더 말리는 각도")] float tearCurlDegrees = 20f;

        [Header("절취선 뜯기 (2026-11-23)")]
        [SerializeField, Tooltip("영수증 루트의 뜯기 변형기 (비우면 실행 때 붙임)")] ReceiptTear tear;
        [SerializeField, Tooltip("출력이 끝난 뒤 더 밀어내는 길이 — 절취선이 글씨 아래 여백에 오게 `임시`")] float stubMargin = 40f;
        [SerializeField, Tooltip("뜯기 단계마다 화면 흔들림 세기 `임시`")] float stepShake = 5f;
        [SerializeField, Tooltip("마지막으로 끊길 때 화면 흔들림 세기 `임시`")] float snapShake = 16f;
        [SerializeField, Tooltip("끊길 때 출력기가 아래로 튕기는 거리 `임시`")] float snapPrinterKick = 10f;
        [SerializeField, Tooltip("영수증 마스크 최소 폭 — 기울어진 종이가 옆으로 잘리지 않게")] float viewportMinWidth = 1600f;
        [SerializeField, Tooltip("흔들 때 가장자리가 드러나지 않게 배경을 넓히는 여백")] float shakePadding = 80f;

        [Header("영수증 폭 = 배출구 구멍")]
        [SerializeField, Tooltip("배출구 이미지 (출력기 자식 Lip). 비우면 자동으로 찾음")] Image lip;
        [SerializeField, Tooltip("배출구 스프라이트에서 검은 틈의 가로 범위 (px, Receipt_1 기준 89 ~ 447)")] Vector2 slotSpriteRange = new(89f, 447f);
        [SerializeField, Min(0f), Tooltip("영수증 ↔ 틈 양쪽 가장자리 여백 `임시`")] float paperSlotGap = 14f;

        [Header("세로 화면 (임시)")]
        [SerializeField, Min(0f), Tooltip("세로: 출력기 + 영수증 묶음 ↔ 화면 가장자리 최소 여백")] float portraitMargin = 40f;
        [SerializeField, Range(0f, 0.3f), Tooltip("세로: 묶음 가운데를 화면 가운데보다 이만큼(화면 높이 비율) 아래로")] float portraitDrop = 0.02f;

        Sequence sequence;
        Sequence stampTween;
        Sequence utilityPaidStampTween;
        Tween screenShake;
        RectTransform bodyRect;
        Tween ledLoop;
        Tween shakeLoop;
        Tween buttonShake;
        TMP_Text confirmLabel;
        TMP_Text adReliefLabel;
        string confirmText;
        float autoRemaining = -1f; // 0 이상이면 자동 넘김 카운트다운 중
        float paperLength; // 다 나왔을 때 배출구 위 길이
        bool hurrying; // 나오는 중에 눌러 빠르게 뽑는 중
        float paperOut; // 배출구 위로 나온 길이
        float flutter;
        Tween flutterTween;
        float tearCurl;
        Vector2 printerHome;
        Vector2 paperHome;
        float paperHomeHeight;
        Vector2 staffHome;
        float staffHomeHeight;
        RectTransform hintRow;
        Vector2 hintHome;
        SettlementResult currentResult;
        int pendingAdRelief;
        bool open;
        bool printing;
        bool adShowing;

        public bool IsOpen => open;

        void Awake()
        {
            confirmButton.onClick.AddListener(Confirm);
            confirmLabel = confirmButton.GetComponentInChildren<TMP_Text>(true);
            confirmText = confirmLabel != null ? confirmLabel.text : "";
            if (adReliefButton != null)
            {
                adReliefLabel = adReliefButton.GetComponentInChildren<TMP_Text>(true);
                adReliefButton.onClick.AddListener(OnAdReliefClicked);
                adReliefButton.gameObject.SetActive(false);
            }
            // 어디를 눌러도 [확인] (출력 중이면 건너뛰기): 배경 · 종이 그래픽 · 그 밖은 OnPointerClick
            dim.onClick.AddListener(Confirm);
            foreach (var graphic in paper.GetComponentsInChildren<ReceiptPaperGraphic>(true)) graphic.Clicked += Confirm;
            FitPaperToSlot();
            printerHome = printer.anchoredPosition;
            paperHome = paper.anchoredPosition;
            paperHomeHeight = paper.sizeDelta.y;
            if (staffLabel != null)
            {
                staffHome = staffLabel.rectTransform.anchoredPosition;
                staffHomeHeight = staffLabel.rectTransform.sizeDelta.y;
            }
            if (rows != null && rows.Length > 0 && rows[rows.Length - 1] != null)
            {
                hintRow = (RectTransform)rows[rows.Length - 1].transform;
                hintHome = hintRow.anchoredPosition;
            }

            if (tear == null && !paper.TryGetComponent(out tear)) tear = paper.gameObject.AddComponent<ReceiptTear>();
            if (paper.parent is RectTransform viewport && viewport.sizeDelta.x < viewportMinWidth)
                viewport.sizeDelta = new Vector2(viewportMinWidth, viewport.sizeDelta.y);
            bodyRect = (RectTransform)body.transform;
            viewportRect = (RectTransform)paper.parent;
            landscape = (printer.anchoredPosition, printer.localScale, viewportRect.anchoredPosition, viewportRect.localScale);
            dim.image.rectTransform.offsetMin = -Vector2.one * shakePadding;
            dim.image.rectTransform.offsetMax = Vector2.one * shakePadding;
            body.SetActive(false);
        }

        void OnDestroy()
        {
            sequence?.Kill();
            stampTween?.Kill();
            utilityPaidStampTween?.Kill();
            screenShake?.Kill();
            flutterTween?.Kill();
            ledLoop?.Kill();
            shakeLoop?.Kill();
            buttonShake?.Kill();
        }

        /// <summary>처리기가 없는 그래픽(출력기 · 글씨 등)을 누르면 여기로 올라온다.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (adShowing) return;
            if (adReliefButton != null && eventData != null)
            {
                var target = eventData.pointerPress != null ? eventData.pointerPress : eventData.pointerCurrentRaycast.gameObject;
                if (target != null && target.transform.IsChildOf(adReliefButton.transform)) return;
            }
            Confirm();
        }

        /// <summary>
        /// 영수증을 배출구 구멍(배출구 스프라이트의 검은 틈)보다 양쪽 paperSlotGap만큼 좁게, 구멍 가운데에 맞춘다 (2026-11-26).
        /// 구멍 = 스프라이트 px 범위(slotSpriteRange)를 9-slice(왼 · 오른 테두리 고정, 가운데 늘어남)로 화면 폭에 옮긴 것. 영수증 안 줄들은 좌우로 늘어난다.
        /// </summary>
        void FitPaperToSlot()
        {
            if (lip == null && printer.Find("Lip") is { } found) lip = found.GetComponent<Image>();
            if (lip == null || lip.sprite == null || slotSpriteRange.y <= slotSpriteRange.x) return;
            var left = SpriteToLipX(slotSpriteRange.x);
            var right = SpriteToLipX(slotSpriteRange.y);
            var viewport = (RectTransform)paper.parent;
            var a = viewport.InverseTransformPoint(lip.rectTransform.TransformPoint(new Vector3(left, 0f, 0f)));
            var b = viewport.InverseTransformPoint(lip.rectTransform.TransformPoint(new Vector3(right, 0f, 0f)));
            paper.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) - paperSlotGap * 2f, paper.sizeDelta.y);
            // 마스크 피벗 = 아래 가운데, 영수증 앵커 = 아래 가운데 → 가운데 기준 x
            paper.anchoredPosition = new Vector2((a.x + b.x) * 0.5f - (0.5f - viewport.pivot.x) * viewport.rect.width, paper.anchoredPosition.y);
        }

        /// <summary>배출구 스프라이트 px x → 배출구 RectTransform 로컬 x (Sliced: 테두리는 그대로, 가운데만 늘어남).</summary>
        float SpriteToLipX(float px)
        {
            var sprite = lip.sprite;
            var ppu = lip.pixelsPerUnit; // 스프라이트 PPU ÷ 캔버스 기준 PPU × 배율
            var width = sprite.rect.width;
            var (borderL, borderR) = (sprite.border.x, sprite.border.z);
            var rect = lip.rectTransform.rect;
            if (lip.type != Image.Type.Sliced) return rect.xMin + px / width * rect.width;
            if (px <= borderL) return rect.xMin + px / ppu;
            if (px >= width - borderR) return rect.xMax - (width - px) / ppu;
            var middle = rect.width - (borderL + borderR) / ppu;
            return rect.xMin + borderL / ppu + (px - borderL) / (width - borderL - borderR) * middle;
        }

        RectTransform viewportRect;
        (Vector2 printerPos, Vector3 printerScale, Vector2 viewportPos, Vector3 viewportScale) landscape; // 씬 배치 = 가로
        bool? layoutPortrait; // 지금 적용된 배치 (null = 아직)

        /// <summary>
        /// 화면 방향 플래그(ScreenLayout.Portrait)에 맞춰 출력기 · 영수증 묶음 배치 (2026-11-26). 가로 = 씬 값 그대로.
        /// 세로 = 묶음(출력기 바닥 ~ 다 나온 영수증 위 끝)을 화면 폭 · 높이에 여백(portraitMargin)만 남기고 최대로 키우고,
        /// 묶음 가운데를 화면 가운데보다 portraitDrop만큼 아래에 둔다. 출력기 · 영수증 마스크는 둘 다 아래 가운데 기준이라 같은 배율 · 같은 원점으로 옮긴다.
        /// </summary>
        void ApplyLayout()
        {
            var portrait = ScreenLayout.Portrait;
            layoutPortrait = portrait;
            var (printerPos, printerScale, viewportPos, viewportScale) = landscape;
            if (!portrait)
            {
                (printer.localScale, viewportRect.anchoredPosition, viewportRect.localScale) = (printerScale, viewportPos, viewportScale);
                printerHome = printerPos;
                return;
            }

            var screen = bodyRect.rect.size;
            // 묶음 크기 (가로 배치 기준): 폭 = 출력기 폭, 높이 = 출력기 바닥 ↔ 영수증 마스크 바닥 + 영수증 길이
            var width = printer.rect.width * printerScale.x;
            var top = viewportPos.y - printerPos.y + (paper.rect.height + stubMargin) * viewportScale.y;
            var height = Mathf.Max(top, printer.rect.height * printerScale.y);
            var k = Mathf.Min((screen.x - portraitMargin * 2f) / width, (screen.y - portraitMargin * 2f) / height);
            var bottom = Mathf.Clamp(screen.y * (0.5f - portraitDrop) - height * k * 0.5f, portraitMargin, screen.y - portraitMargin - height * k);

            printer.localScale = printerScale * k;
            printerHome = new Vector2(printerPos.x * k, bottom);
            viewportRect.localScale = viewportScale * k;
            viewportRect.anchoredPosition = new Vector2(viewportPos.x * k, bottom + (viewportPos.y - printerPos.y) * k);
        }

        /// <summary>출력기가 화면 아래로 완전히 숨는 자리 (올라오기 전 · 내려간 뒤).</summary>
        Vector2 PrinterHidden => new(printerHome.x, -printer.rect.height * printer.localScale.y - 60f);

        void LateUpdate()
        {
            // 열린 채 화면이 돌면 다시 배치 (LateUpdate = CanvasScaler가 새 크기를 잡은 뒤)
            if (!open || layoutPortrait == ScreenLayout.Portrait) return;
            ApplyLayout();
            if (!printing) printer.anchoredPosition = printerHome;
        }

        void Update()
        {
            TickAutoConfirm();
            if (curl == null) return;
            var ramp = curlRampDistance > 0f ? Mathf.Clamp01(paperOut / curlRampDistance) : 1f;
            ramp = ramp * ramp * (3f - 2f * ramp);
            curl.degrees = Mathf.Clamp((curlMaxDegrees + flutter) * ramp + tearCurl, 0f, 300f);
        }

        void Start()
        {
            if (partService != null) partService.OnSettlementReady.Subscribe(OnReady).AddTo(this);
        }

        void OnReady(SettlementResult result)
        {
            if (bossRoom == null || !bossRoom.IsOpen)
            {
                Open(result, false);
                return;
            }
            partService.Confirm(); // 사장실 화면 동안은 창 없이 바로 정산하고 시간을 이어 간다 (2026-12-28 사용자)
            passedButton.Show(result);
        }

        /// <summary>이미 끝난 정산을 보기만 한다 (닫을 때 PartService.Confirm은 대기 중인 정산이 없어 아무 일도 안 한다).</summary>
        public void Review(SettlementResult result) => Open(result, true);

        void Open(SettlementResult result, bool review)
        {
            if (open) return;
            open = true;
            printing = true;
            hurrying = false;
            adShowing = false;
            pendingAdRelief = 0;
            currentResult = result;
            gameManager.OpenPopup();
            body.SetActive(true);

            titleLabel.text = result.Tutorial ? "튜토리얼" : calendar != null ? $"{calendar.DateOf(result.Day):M월 d일} · {result.Day}일차" : $"DAY {result.Day}";
            shippedValue.text = $"{result.Trucks}대 · {result.Boxes}개";
            outboundValue.text = $"+{result.Income:N0}";
            outboundValue.color = incomeColor;
            wageValue.text = $"-{result.Wages:N0}";
            wageValue.color = expenseColor;
            if (otherValue != null)
            {
                otherValue.text = $"-{result.Other:N0}";
                otherValue.color = expenseColor;
            }
            totalValue.text = $"{(result.Total >= 0 ? "+" : "-")}{Mathf.Abs(result.Total):N0}";
            totalValue.color = result.Total >= 0 ? incomeColor : expenseColor;

            var staffText = StaffText(result);
            staffLabel.text = staffText;
            SetupUtilityCard(result);
            LayoutBottomRows(result.Tutorial, staffText.Length > 0);

            sequence?.Kill();
            stampTween?.Kill();
            utilityPaidStampTween?.Kill();
            screenShake?.Kill();
            bodyRect.anchoredPosition = Vector2.zero;
            tear.ResetTear();
            tearCurl = 0f;
            foreach (var row in rows)
            {
                if (row != null) row.alpha = IsSkippedRow(row) ? 0f : 1f; // 이미 찍힌 채로 배출구에서 나온다
            }
            Fade(dim.image, 0f);
            paperGroup.alpha = 1f;
            paper.localRotation = Quaternion.identity;
            SetEmerged(0f);
            if (stamp != null)
            {
                stamp.gameObject.SetActive(false);
                stamp.localScale = Vector3.one;
                stamp.localEulerAngles = new Vector3(0f, 0f, 8f);
            }
            if (utilityPaidStamp != null)
            {
                utilityPaidStamp.gameObject.SetActive(false);
                utilityPaidStamp.localScale = Vector3.one;
                utilityPaidStamp.localEulerAngles = new Vector3(0f, 0f, -6f);
            }
            ResetConfirmButton();
            confirmButton.gameObject.SetActive(true); // 처음부터 보임 — 출력 중 누르면 빠르게 뽑기

            var reliefDay = partService != null ? partService.Day : result.Day;
            var showAdRelief = !review && !result.Tutorial
                && (result.Bankrupt || result.Arrears > 0)
                && (adService == null || adService.CanUseReliefToday(reliefDay));
            if (adReliefButton != null)
            {
                adReliefButton.gameObject.SetActive(showAdRelief);
                adReliefButton.interactable = showAdRelief;
                if (adReliefLabel != null) adReliefLabel.text = "광고: 긴급 구제";
            }

            ApplyLayout();
            printer.anchoredPosition = PrinterHidden;
            SetPrinting(false);
            statusLabel.text = "";

            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(dim.image.DOFade(dimAlpha, 0.3f))
                .Join(printer.DOAnchorPos(printerHome, 0.45f).SetEase(Ease.OutBack, 1.2f))
                .InsertCallback(0.5f, () => SetPrinting(true));

            if (flag != null)
            {
                flag.transform.DOKill();
                flag.DOKill();
                flag.alpha = 0f;
                flag.transform.localEulerAngles = new Vector3(0f, 0f, -95f);
            }

            // 항목마다: 종이가 그 줄 아래 끝까지 빠르게 올라와 탁 멈추고 → 값이 튀고, 숫자 단추가 눌리고, 순수익이면 도장 (나오는 중에 누르면 SkipPrinting)
            const float start = 0.55f;
            var emerged = 0f;
            var step = 0;
            var paidToday = !result.Tutorial && result.Charge > 0 && result.ChargePaid;
            if (keys != null) foreach (var key in keys) key.localScale = Vector3.one;
            foreach (var row in rows)
            {
                if (IsSkippedRow(row)) continue;
                var from = emerged;
                emerged = BottomOf(row);
                var t = start + rowInterval * step;
                sequence.InsertCallback(t, Flutter);
                sequence.Insert(t, DOVirtual.Float(from, emerged, feedDuration, SetEmerged).SetEase(Ease.OutQuint));
                t += feedDuration;
                if (keys != null && keys.Length > 0)
                    sequence.Insert(t, keys[step * 2 % keys.Length].DOScale(0.86f, 0.07f).From(1f).SetLoops(2, LoopType.Yoyo));
                step++;
                var value = ValueIn(row);
                if (value != null)
                {
                    value.localScale = Vector3.one;
                    sequence.Insert(t, value.DOScale(1.3f, 0.16f).SetEase(Ease.OutQuad));
                    sequence.Insert(t + 0.16f, value.DOScale(1f, 0.3f).SetEase(Ease.OutBack, 2f));
                }
                if (stamp != null && row.transform == stamp.parent) sequence.InsertCallback(t, SlamStamp);
                if (utilityCard != null && row == utilityCard && paidToday) sequence.InsertCallback(t, PlayUtilityPaidStamp);
            }
            // 마지막 줄 뒤 여백을 조금 더 밀어내 절취선이 글씨 아래에 오게
            paperLength = emerged + stubMargin;
            sequence.Append(DOVirtual.Float(emerged, paperLength, 0.22f, SetEmerged).SetEase(Ease.OutQuad));
            sequence.AppendInterval(0.2f).OnComplete(FinishPrinting);
        }

        /// <summary>종이 위 끝에서 그 줄 아래 끝까지 (+ 여백).</summary>
        static float BottomOf(CanvasGroup row)
        {
            var rect = (RectTransform)row.transform;
            return -rect.anchoredPosition.y + rect.rect.height * rect.pivot.y + 10f; // 더 크면 멈출 때 다음 줄 아이콘이 보인다
        }

        bool IsSkippedRow(CanvasGroup row)
            => row == null || !row.gameObject.activeSelf || (staffLabel != null && row.transform == staffLabel.transform && staffLabel.text.Length == 0);

        /// <summary>그 줄의 값 글자 (오늘 수입 · 알바비 · 출고 · 공과금 · 순수익), 없으면 null.</summary>
        RectTransform ValueIn(CanvasGroup row)
        {
            var parent = row.transform;
            if (outboundValue != null && outboundValue.transform.IsChildOf(parent)) return outboundValue.rectTransform;
            if (otherValue != null && otherValue.transform.IsChildOf(parent)) return otherValue.rectTransform;
            if (wageValue != null && wageValue.transform.IsChildOf(parent)) return wageValue.rectTransform;
            if (shippedValue != null && shippedValue.transform.IsChildOf(parent)) return shippedValue.rectTransform;
            if (utilityValue != null && utilityValue.transform.IsChildOf(parent)) return utilityValue.rectTransform;
            if (totalValue != null && totalValue.transform.IsChildOf(parent)) return totalValue.rectTransform;
            return null;
        }

        void LayoutBottomRows(bool tutorial, bool hasStaff)
        {
            var utilityShift = 0f;
            if (tutorial && utilityCard != null && staffLabel != null)
                utilityShift = ((RectTransform)utilityCard.transform).anchoredPosition.y - staffHome.y;

            var extraStaffHeight = 0f;
            if (staffLabel != null)
            {
                var staffRect = staffLabel.rectTransform;
                staffRect.anchoredPosition = staffHome + Vector2.up * utilityShift;
                var targetHeight = staffHomeHeight;
                if (hasStaff)
                {
                    var width = Mathf.Max(100f, paper.rect.width + staffRect.sizeDelta.x);
                    var preferred = staffLabel.GetPreferredValues(staffLabel.text, width, 0f).y;
                    staffLabel.ForceMeshUpdate();
                    preferred = Mathf.Max(preferred, staffLabel.preferredHeight);
                    targetHeight = Mathf.Max(staffHomeHeight, preferred + 8f);
                }
                staffRect.sizeDelta = new Vector2(staffRect.sizeDelta.x, targetHeight);
                extraStaffHeight = targetHeight - staffHomeHeight;
            }

            if (hintRow != null && (utilityCard == null || hintRow != utilityCard.transform))
            {
                var staffShift = !hasStaff && staffLabel != null ? staffHome.y - hintHome.y - 8f : -extraStaffHeight;
                hintRow.anchoredPosition = hintHome + Vector2.up * (utilityShift + staffShift);
            }

            var extraPaper = Mathf.Max(0f, extraStaffHeight - utilityShift);
            paper.sizeDelta = new Vector2(paper.sizeDelta.x, paperHomeHeight + extraPaper);
        }

        void SetupUtilityCard(SettlementResult result)
        {
            if (utilityCard == null) return;
            if (result.Tutorial)
            {
                utilityCard.gameObject.SetActive(false);
                return;
            }

            utilityCard.gameObject.SetActive(true);

            var economy = database.Economy;
            var ratePct = Mathf.Max(0f, economy.ArrearsInterest) * 100f;
            var interestNote = $"(미납 시 이자 {ratePct:0.#}%)";

            // D-1 붉은 강조: 평상시 NextUtilityDays==1(Charge==0) 또는 미납 상태에서 NextUtilityDays==1/DaysToBankrupt==1
            var isD1 = !result.GoBankrupt
                && (result.Charge == 0 || !result.ChargePaid)
                && (result.NextUtilityDays == 1 || result.DaysToBankrupt == 1);
            if (utilityHighlight != null) utilityHighlight.gameObject.SetActive(isD1);
            if (utilityBorder != null) utilityBorder.color = isD1 ? utilityD1BorderColor : utilityNormalBorderColor;

            if (utilityLabel != null)
            {
                utilityLabel.fontStyle = FontStyles.Normal;
                // 당일 완납 시 상단 행의 PaidStamp와 겹치지 않게 제목 우측 끝을 줄인다
                var titleRect = utilityLabel.rectTransform;
                var rightMargin = result.Charge > 0 && result.ChargePaid ? -246f : -140f;
                titleRect.offsetMax = new Vector2(rightMargin, titleRect.offsetMax.y);

                if (result.GoBankrupt)
                    utilityLabel.text = "공과금 파산!";
                else if (result.Charge > 0 && result.ChargePaid)
                    utilityLabel.text = "공과금 납부일 (D-0)";
                else if (result.Charge > 0)
                    utilityLabel.text = $"공과금 미납 (파산까지 D-{result.DaysToBankrupt})";
                else
                    utilityLabel.text = $"다음 공과금까지 D-{result.NextUtilityDays}";
            }

            if (utilityValue != null)
            {
                utilityValue.fontStyle = FontStyles.Normal;
                if (result.Charge > 0)
                {
                    utilityValue.text = result.ChargePaid ? $"-{result.Charge:N0}" : $"₩{result.Charge:N0}";
                    utilityValue.color = expenseColor;
                }
                else
                {
                    utilityValue.text = $"₩{result.NextUtilityAmount:N0}";
                    utilityValue.color = result.Bankrupt ? expenseColor : utilityNormalColor;
                }
            }

            if (utilityNoteLabel != null)
            {
                utilityNoteLabel.fontStyle = FontStyles.Normal;
                utilityNoteLabel.color = utilityNoteColor;
                utilityNoteLabel.text = BuildUtilitySubLabel(result, interestNote);
            }
        }

        static string BuildUtilitySubLabel(SettlementResult result, string interestNote)
        {
            var breakdown = "";
            if (result.UtilityToday > 0)
                breakdown = $"토지 ₩{result.Land:N0} · 전기 ₩{result.Electricity:N0} · 수도 ₩{result.Water:N0}";

            if (result.GoBankrupt)
            {
                var summary = $"<color=#E01C48>파산 · 재화 ₩{result.CashAfter:N0} · 알바 전원 퇴사</color>";
                return string.IsNullOrEmpty(breakdown) ? $"{summary} {interestNote}" : $"{summary} · {breakdown} {interestNote}";
            }
            if (result.Charge > 0 && result.ChargePaid)
                return string.IsNullOrEmpty(breakdown) ? interestNote : $"{breakdown} {interestNote}";
            if (result.Charge > 0)
            {
                var unpaid = $"<color=#E01C48>미납 ₩{result.Arrears:N0}</color>";
                return string.IsNullOrEmpty(breakdown) ? $"{unpaid} {interestNote}" : $"{unpaid} · {breakdown} {interestNote}";
            }
            if (result.Bankrupt)
                return $"<color=#E01C48>파산 중 · 빚 상환 시 복구</color> {interestNote}";
            return interestNote;
        }

        void PlayUtilityPaidStamp()
        {
            if (utilityPaidStamp == null) return;
            utilityPaidStampTween?.Kill();
            utilityPaidStamp.gameObject.SetActive(true);
            utilityPaidStamp.localScale = Vector3.one * 2.2f;
            utilityPaidStamp.localEulerAngles = new Vector3(0f, 0f, 12f);
            utilityPaidStampTween = DOTween.Sequence().SetUpdate(true).SetLink(utilityPaidStamp.gameObject)
                .Append(utilityPaidStamp.DOScale(0.9f, 0.18f).SetEase(Ease.InQuad))
                .Join(utilityPaidStamp.DOLocalRotate(new Vector3(0f, 0f, -6f), 0.18f))
                .Append(utilityPaidStamp.DOScale(1.08f, 0.08f).SetEase(Ease.OutQuad))
                .Append(utilityPaidStamp.DOScale(1f, 0.08f).SetEase(Ease.OutQuad));
        }

        void SetEmerged(float height)
        {
            paperOut = height;
            paper.anchoredPosition = paperHome + Vector2.up * height;
        }

        void Flutter()
        {
            flutterTween?.Kill();
            flutterTween = DOVirtual.Float(0f, 1f, 0.6f, t => flutter = feedFlutterDegrees * Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * (1f - t))
                .SetEase(Ease.Linear)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() => flutter = 0f);
        }

        void SlamStamp()
        {
            if (stamp == null) return;
            stampTween?.Kill();
            stamp.gameObject.SetActive(true);
            var group = stamp.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 0f;
            stamp.localScale = Vector3.one * 2.4f;
            stamp.localEulerAngles = new Vector3(0f, 0f, 18f);
            stampTween = DOTween.Sequence().SetUpdate(true).SetLink(stamp.gameObject)
                .Append(stamp.DOScale(0.92f, 0.2f).SetEase(Ease.InQuad));
            if (group != null) stampTween.Join(group.DOFade(1f, 0.14f));
            stampTween.Join(stamp.DOLocalRotate(new Vector3(0f, 0f, 7f), 0.2f))
                .Append(stamp.DOScale(1.06f, 0.075f))
                .Append(stamp.DOScale(1f, 0.06f))
                .Join(stamp.DOLocalRotate(new Vector3(0f, 0f, 8f), 0.06f));
        }

        void FinishPrinting()
        {
            printing = false;
            SetPrinting(false);
            if (flag != null)
            {
                flag.DOFade(1f, 0.16f).SetUpdate(true).SetLink(gameObject);
                flag.transform.DOLocalRotate(Vector3.zero, 0.42f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
            tear.ShowPerforation(SlotY());
            foreach (var row in rows)
            {
                if (row != null) row.alpha = IsSkippedRow(row) ? 0f : 1f;
            }

            // 넘어갈 수 있다는 표시: 1초마다 좌우로 흔들림 + `확인 (5)` 카운트다운 → 0이면 자동 [확인] (M17-2)
            var t = confirmButton.transform;
            buttonShake?.Kill();
            buttonShake = DOTween.Sequence().SetUpdate(true).SetLink(confirmButton.gameObject)
                .Append(t.DOPunchRotation(new Vector3(0f, 0f, shakeDegrees), 0.45f, 8, 0.6f))
                .AppendInterval(Mathf.Max(0f, shakeInterval - 0.45f))
                .SetLoops(-1, LoopType.Restart);
            autoRemaining = autoConfirmSeconds;
            UpdateCountdown();
        }

        /// <summary>출력 중이면 남은 영수증을 연출(값 튐 · 단추 · 도장 쾅 · 떨림) 없이 빠르게 끝까지 뽑는다 (넘어가지는 않음).</summary>
        void SkipPrinting()
        {
            if (!printing || hurrying) return;
            hurrying = true;
            sequence?.Kill();
            stampTween?.Kill();
            utilityPaidStampTween?.Kill();
            shakeLoop?.Kill();
            ApplyFinalRowAndStampStates();
            if (keys != null) foreach (var key in keys) key.localScale = Vector3.one;
            flutterTween?.Kill();
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(printer.DOAnchorPos(printerHome, paperOut > 0f ? 0f : 0.12f)) // 출력기가 올라오는 중이었으면 마저 올린다
                .Join(dim.image.DOFade(dimAlpha, 0.12f))
                .Append(DOVirtual.Float(paperOut, paperLength, hurrySeconds * (1f - paperOut / paperLength), SetEmerged).SetEase(Ease.Linear))
                .OnComplete(FinishPrinting);
        }

        void ApplyFinalRowAndStampStates()
        {
            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                var skipped = IsSkippedRow(row);
                row.alpha = skipped ? 0f : 1f;
                var value = ValueIn(row);
                if (value != null) value.localScale = Vector3.one;
            }
            if (stamp != null)
            {
                stamp.gameObject.SetActive(true);
                if (stamp.TryGetComponent<CanvasGroup>(out var g)) g.alpha = 1f;
                stamp.localScale = Vector3.one;
                stamp.localEulerAngles = new Vector3(0f, 0f, 8f);
            }
            if (utilityPaidStamp != null && currentResult != null)
            {
                var showPaid = !currentResult.Tutorial && currentResult.Charge > 0 && currentResult.ChargePaid;
                utilityPaidStamp.gameObject.SetActive(showPaid);
                if (showPaid)
                {
                    utilityPaidStamp.localScale = Vector3.one;
                    utilityPaidStamp.localEulerAngles = new Vector3(0f, 0f, -6f);
                }
            }
        }

        void TickAutoConfirm()
        {
            if (autoRemaining < 0f || !open || printing || adShowing) return;
            autoRemaining -= Time.unscaledDeltaTime; // 팝업 중엔 게임 시간이 멈춰 있다
            if (autoRemaining <= 0f) Confirm();
            else UpdateCountdown();
        }

        int shownCountdown = -1;

        void UpdateCountdown()
        {
            var seconds = Mathf.CeilToInt(autoRemaining);
            if (confirmLabel == null || seconds == shownCountdown) return; // R10-1: 매 프레임 불림 — 초가 바뀔 때만
            shownCountdown = seconds;
            confirmLabel.text = $"{confirmText} ({seconds})";
        }

        /// <summary>흔들림 · 카운트다운을 멈추고 버튼 모양 · 글자를 원래대로.</summary>
        void ResetConfirmButton()
        {
            buttonShake?.Kill();
            buttonShake = null;
            autoRemaining = -1f;
            confirmButton.transform.localRotation = Quaternion.identity;
            confirmButton.transform.localScale = Vector3.one;
            if (confirmLabel != null) confirmLabel.text = confirmText;
        }

        /// <summary>출력 중: 출력기 떨림 + LED 주황, 번짐이 퍼져 나가며 사라짐 반복 (UI 샘플 ping). 끝: LED 초록, 번짐은 일정하게 유지.</summary>
        void SetPrinting(bool on)
        {
            ledLoop?.Kill();
            shakeLoop?.Kill();
            statusLabel.text = on ? "PRINTING" : "DONE";
            var color = on ? printingColor : readyColor;
            led.color = Color.Lerp(Color.white, color, 0.85f);
            if (on)
            {
                ledGlow.color = new Color(color.r, color.g, color.b, 0.85f);
                ledGlow.rectTransform.localScale = Vector3.one;
                ledLoop = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Append(ledGlow.rectTransform.DOScale(2.2f, 0.7f).From(1f).SetEase(Ease.OutCubic))
                    .Join(ledGlow.DOFade(0f, 0.7f).From(0.85f).SetEase(Ease.OutCubic))
                    .SetLoops(-1, LoopType.Restart);
            }
            else
            {
                ledGlow.color = new Color(color.r, color.g, color.b, 0.35f);
                ledGlow.rectTransform.localScale = Vector3.one * 1.6f;
            }
            printer.anchoredPosition = printerHome;
            if (on) shakeLoop = printer.DOShakeAnchorPos(1f, 1.6f, 25, 90f, false, false).SetLoops(-1).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>안내 줄 (M26): 못 준 일급(M50-11) · 파산 팁.</summary>
        static string StaffText(SettlementResult result)
        {
            var lines = new List<string>();
            if (result.Unpaid.Count > 3) // 한 명씩 적으면 영수증이 너무 길어진다
            {
                var owed = 0;
                foreach (var (_, amount) in result.Unpaid) owed += amount;
                lines.Add($"<color=#D9262B>알바 {result.Unpaid.Count}명 일급 {owed:N0}원 → 다음 날</color>");
            }
            else if (result.Unpaid.Count > 0)
            {
                foreach (var (worker, owed) in result.Unpaid) // 못 준 줄 = 빨강 `이름 N원 → 다음 날` (M50-11)
                {
                    if (worker != null) lines.Add($"<color=#D9262B>{worker.DisplayName} 일급 {owed:N0}원 → 다음 날</color>");
                }
            }
            if (result.GoBankrupt)
                lines.Add($"<color=#D9262B>파산! 재화 ₩{result.CashAfter:N0} · 알바가 모두 떠났어요</color>\n빚을 다 갚으면 불이 다시 켜져요");
            else if (result.Bankrupt)
                lines.Add("<color=#D9262B>파산 중</color> — 재화가 0 이상이 되면 불이 켜져요");
            else if (result.Arrears > 0)
            {
                lines.Add($"<color=#D9262B>공과금 ₩{result.Arrears:N0} 미납 — 파산까지 {result.DaysToBankrupt}일</color>");
                lines.Add("팁: 벨트를 줄이거나 알바를 해고하면 공과금이 줄어요");
            }
            return string.Join("\n", lines);
        }

        static void Fade(Graphic graphic, float alpha) => graphic.color = new Color(graphic.color.r, graphic.color.g, graphic.color.b, alpha);

        /// <summary>배출구 틈(영수증 마스크 아래 끝)의 높이, 종이 로컬 y.</summary>
        float SlotY()
        {
            var viewport = (RectTransform)paper.parent;
            var world = viewport.TransformPoint(new Vector3(0f, viewport.rect.yMin, 0f));
            return paper.InverseTransformPoint(world).y;
        }

        /// <summary>화면(팝업 Body 전체) 흔들림. 앞의 흔들림은 끊고 새로.</summary>
        void ShakeScreen(float strength, float duration)
        {
            screenShake?.Kill();
            bodyRect.anchoredPosition = Vector2.zero;
            screenShake = bodyRect.DOShakeAnchorPos(duration, strength, 30, 90f, false, true)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() => bodyRect.anchoredPosition = Vector2.zero);
        }

        void OnTearStep(int step) => ShakeScreen(stepShake, 0.1f);

        void OnTearSnap()
        {
            ShakeScreen(snapShake, 0.28f);
            printer.DOPunchAnchorPos(Vector2.down * snapPrinterKick, 0.25f, 8, 0.6f).SetUpdate(true).SetLink(gameObject);
        }

        void OnAdReliefClicked()
        {
            if (!open || adShowing || currentResult == null || currentResult.Tutorial) return;
            if (!currentResult.Bankrupt && currentResult.Arrears <= 0) return;
            var reliefDay = partService != null ? partService.Day : currentResult.Day;
            var ads = adService;
            if (ads == null || ads.IsShowing || !ads.CanUseReliefToday(reliefDay)) return;

            if (printing) SkipPrinting();
            adShowing = true;
            if (adReliefButton != null) adReliefButton.interactable = false;

            ads.ShowRewarded(
                "settlement_debt_relief",
                () =>
                {
                    adShowing = false;
                    ads.MarkReliefUsed(reliefDay);
                    var wallet = playerWallet;
                    var currentCash = wallet != null ? wallet.Cash.CurrentValue : 0;
                    var debt = currentResult.Bankrupt
                        ? Mathf.Max(currentResult.Arrears, Mathf.Max(-currentResult.CashAfter, -currentCash))
                        : currentResult.Arrears;
                    var relief = Mathf.Max(1, debt);
                    pendingAdRelief = relief;
                    wallet?.Add(relief);

                    ApplyUtilityAdRelievedUI(relief);
                    if (adReliefButton != null) adReliefButton.gameObject.SetActive(false);
                    if (autoRemaining >= 0f && autoRemaining < 2f)
                    {
                        autoRemaining = 2f;
                        UpdateCountdown();
                    }
                },
                _ =>
                {
                    adShowing = false;
                    if (adReliefButton != null && open && currentResult != null)
                    {
                        var canRetry = !currentResult.Tutorial
                            && (currentResult.Bankrupt || currentResult.Arrears > 0)
                            && ads.CanUseReliefToday(reliefDay);
                        adReliefButton.gameObject.SetActive(canRetry);
                        adReliefButton.interactable = canRetry;
                    }
                });
        }

        void ApplyUtilityAdRelievedUI(int relief)
        {
            if (utilityCard == null) return;
            if (utilityHighlight != null) utilityHighlight.gameObject.SetActive(false);
            if (utilityBorder != null) utilityBorder.color = utilityNormalBorderColor;
            if (utilityLabel != null)
            {
                var titleRect = utilityLabel.rectTransform;
                titleRect.offsetMax = new Vector2(-140f, titleRect.offsetMax.y);
                utilityLabel.text = "긴급 지원금 지급 완료";
            }
            if (utilityValue != null)
            {
                utilityValue.text = $"+₩{relief:N0}";
                utilityValue.color = incomeColor;
            }
            if (utilityNoteLabel != null)
            {
                utilityNoteLabel.color = utilityNoteColor;
                utilityNoteLabel.text = "<color=#059669>광고 보상으로 긴급 지원금 지급 완료</color>";
            }
        }

        /// <summary>[확인]: 영수증이 절취선을 따라 뜯겨 위로 날아가고, 출력기가 내려가고, 배경이 밝아진 뒤 다음 파트.</summary>
        void Confirm()
        {
            if (!open || adShowing) return;
            if (printing)
            {
                SkipPrinting(); // 출력 중 [확인] = 빠르게 끝까지 뽑기
                return;
            }
            open = false;
            ResetConfirmButton();
            if (adReliefButton != null) adReliefButton.gameObject.SetActive(false);
            ledLoop?.Kill();
            shakeLoop?.Kill();
            flutterTween?.Kill();

            stampTween?.Kill();
            utilityPaidStampTween?.Kill();
            sequence?.Kill();
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Insert(0f, DOVirtual.Float(0f, tearCurlDegrees, 0.6f, v => tearCurl = v).SetEase(Ease.OutQuad))
                .Insert(0f, tear.CreateSequence(SlotY(), OnTearStep, OnTearSnap))
                .Append(printer.DOAnchorPos(PrinterHidden, 0.35f).SetEase(Ease.InBack))
                .Join(dim.image.DOFade(0f, 0.35f))
                .OnComplete(() =>
                {
                    if (paper != null && paperHomeHeight > 0f) paper.sizeDelta = new Vector2(paper.sizeDelta.x, paperHomeHeight);
                    if (staffLabel != null && staffHomeHeight > 0f)
                        staffLabel.rectTransform.sizeDelta = new Vector2(staffLabel.rectTransform.sizeDelta.x, staffHomeHeight);
                    body.SetActive(false);
                    gameManager?.ClosePopup();
                    partService?.Confirm(); // 게임이 다시 흐를 때 HUD 카운트가 보이도록 닫은 뒤에
                    if (pendingAdRelief > 0)
                    {
                        playerWallet?.Add(pendingAdRelief);
                        pendingAdRelief = 0;
                    }
                });
        }
    }
}

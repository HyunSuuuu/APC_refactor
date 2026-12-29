using System;
using System.Collections.Generic;
using APC.Core;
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
    /// 빠른 영수증 (GDD 11.4, 2026-12-29 사용자 샘플 `지출 빠른 영수증`): 사장실에서 쓴 내역을 모아 두었다가, 나오면 작은 장난감 프린터가 올라와 영수증 한 장으로 드드득 뽑는다.
    /// 화면을 누르면(안 누르면 `waitSeconds` 뒤 스스로) 칼 손잡이가 레일을 가로질러 샥 자르고 영수증이 위로 날아간다. 칼은 왼쪽 · 오른쪽을 번갈아 간다.
    /// 씬 `HudTop/QuickReceipt`는 항상 켜 두고 자식 body만 켜고 끈다. 일급은 하루 끝에 나가는 돈이라 뺀다(정산 영수증에 나온다).
    /// </summary>
    public sealed class QuickReceipt : MonoBehaviour
    {
        const float FeedSeconds = 0.42f, CutSeconds = 0.165f;
        const float RiseSeconds = 0.2f;
        const float HeadHeight = 150f, RowHeight = 66f, FootHeight = 236f; // 종이 = 머리 + 내역 줄 + 합계 · 남은 재화 · 바코드

        [Serializable]
        struct Row
        {
            public GameObject root;
            public Image icon;
            public TMP_Text name;
            public TMP_Text amount;
        }

        [SerializeField] GameObject body;
        [SerializeField, Tooltip("화면 전체 — 누르면 자른다. 자르기 시작하면 아래 화면을 다시 누를 수 있게 비킨다")] Button dim;
        [SerializeField, Tooltip("프린터 + 영수증 묶음")] RectTransform rig;
        [SerializeField, Tooltip("떨림 · 반동 대상")] RectTransform printer;
        [SerializeField, Min(0.1f), Tooltip("누르지 않으면 이 시간(초) 뒤 스스로 자른다 `임시`")] float waitSeconds = 2.5f;

        [Header("종이")]
        [SerializeField, Tooltip("배출구에서 올라오는 묶음 (영수증 + 남는 조각)")] RectTransform carrier;
        [SerializeField] RectTransform paper;
        [SerializeField] CanvasGroup paperGroup;
        [SerializeField] ReceiptCurl curl;
        [SerializeField, Tooltip("자르고 남는 조각")] RectTransform stub;
        [SerializeField, Tooltip("칼이 지나간 틈")] RectTransform gap;

        [Header("칼")]
        [SerializeField, Tooltip("가로로 레일을 꽉 채운 앵커, 손잡이는 이 안에서 움직인다")] RectTransform rail;
        [SerializeField] RectTransform knob;
        [SerializeField, Tooltip("칼이 지나간 빛줄기")] CanvasGroup streak;
        [SerializeField, Tooltip("`눌러서 자르기` 안내")] GameObject hint;

        [Header("글자")]
        [SerializeField, Tooltip("지출 종류 (SpendKind 순서)")] Sprite[] icons;
        [SerializeField, Tooltip("내역 줄 — 넘치면 마지막 줄이 `그 밖에 n건`")] Row[] rows;
        [SerializeField] TMP_Text dateLabel;
        [SerializeField, Tooltip("합계")] TMP_Text cost;
        [SerializeField] TMP_Text after;
        [SerializeField, Tooltip("프린터 화면의 보유 재화")] TMP_Text purse;
        [SerializeField, Tooltip("달력 날짜를 물어볼 HUD")] PartDialHud calendar;

        [Inject] Wallet wallet;
        [Inject] BossRoomView bossRoom;
        [Inject] PartService parts;
        [Inject] GameManager gameManager;

        readonly List<(SpendKind kind, string what, int count, int amount)> bought = new(); // 사장실에서 쓴 내역 (같은 것은 한 줄로)
        bool left; // 사장실을 나와 영수증을 뽑을 차례
        Sequence sequence;
        float rigHome;
        bool waiting;
        bool knobRight;

        /// <summary>뽑을 영수증이 있거나 떠 있다.</summary>
        public bool IsBusy => left || body.activeSelf;

        void Awake()
        {
            rigHome = rig.anchoredPosition.y;
            dim.onClick.AddListener(Tap);
            body.SetActive(false); // 씬에서 고치느라 켜 둔 채 저장해도 닫힌 채 시작
        }

        void Start()
        {
            wallet.Spent.Subscribe(OnSpent).AddTo(this);
            bossRoom.Left += OnLeft;
        }

        void OnDestroy()
        {
            sequence?.Kill();
            if (bossRoom != null) bossRoom.Left -= OnLeft;
        }

        void OnLeft() => left = bought.Count > 0;

        void OnSpent((SpendKind kind, int amount, string what) s)
        {
            if (s.amount <= 0 || s.kind == SpendKind.Wage || !bossRoom.IsOpen) return;
            var what = s.what ?? SpendLedger.Label(s.kind);
            var at = bought.FindIndex(b => b.kind == s.kind && b.what == what);
            if (at < 0) bought.Add((s.kind, what, 1, s.amount));
            else bought[at] = (s.kind, what, bought[at].count + 1, bought[at].amount + s.amount);
        }

        void LateUpdate()
        {
            if (!left || gameManager.State.CurrentValue != GameState.Playing) return; // 기찻길 그리기로 나왔거나 정산이 떠 있으면 끝난 뒤에
            left = false;
            Print();
            bought.Clear();
        }

        void Print()
        {
            var total = 0;
            var rest = 0; // 줄이 모자라 마지막 줄에 합친 돈
            var shownRows = Mathf.Min(bought.Count, rows.Length);
            var more = bought.Count > rows.Length;
            for (var i = 0; i < bought.Count; i++)
            {
                var (kind, what, count, amount) = bought[i];
                total += amount;
                if (more && i >= rows.Length - 1)
                {
                    rest += amount;
                    continue;
                }
                rows[i].icon.sprite = icons[(int)kind];
                rows[i].name.text = count > 1 ? $"{what} × {count}" : what;
                rows[i].amount.text = $"₩{amount:N0}";
            }
            if (more)
            {
                var last = rows[rows.Length - 1];
                last.icon.sprite = icons[(int)SpendKind.Facility];
                last.name.text = $"그 밖에 {bought.Count - rows.Length + 1}건";
                last.amount.text = $"₩{rest:N0}";
            }
            for (var i = 0; i < rows.Length; i++) rows[i].root.SetActive(i < shownRows);
            paper.sizeDelta = new Vector2(paper.sizeDelta.x, HeadHeight + RowHeight * shownRows + FootHeight);
            dateLabel.text = $"{calendar.DateOf(parts.Day):M월 d일}";
            cost.text = $"-₩{total:N0}";
            after.text = purse.text = $"₩{wallet.Cash.CurrentValue:N0}";

            sequence?.Kill();
            waiting = false;
            var shown = body.activeSelf;
            body.SetActive(true);
            hint.SetActive(false);
            dim.image.raycastTarget = true;
            paper.anchoredPosition = new Vector2(0f, stub.rect.height);
            paper.localRotation = Quaternion.identity;
            paperGroup.alpha = 1f;
            stub.anchoredPosition = Vector2.zero;
            gap.localScale = new Vector3(0f, 1f, 1f);
            streak.alpha = 0f;
            printer.anchoredPosition = Vector2.zero;
            curl.degrees = 0f;
            var height = paper.rect.height + stub.rect.height;
            carrier.anchoredPosition = new Vector2(0f, -height);

            var rise = shown ? 0f : RiseSeconds;
            if (!shown) rig.anchoredPosition = new Vector2(0f, -rig.rect.height);
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(rig.DOAnchorPosY(rigHome, RiseSeconds).SetEase(Ease.OutBack, 1.1f))
                .Insert(rise, DOVirtual.Float(0f, 1f, FeedSeconds, v =>
                {
                    carrier.anchoredPosition = new Vector2(0f, (v - 1f) * height);
                    var bent = Mathf.Max(0f, (v - 0.45f) / 0.55f);
                    curl.degrees = 145f * bent * bent;
                }).SetEase(Ease.Linear))
                .Insert(rise, printer.DOShakeAnchorPos(FeedSeconds, 4f, 40, 90f, false, false))
                .AppendCallback(() =>
                {
                    waiting = true;
                    hint.SetActive(true);
                })
                .AppendInterval(waitSeconds)
                .OnComplete(Cut);
        }

        /// <summary>뽑는 중이면 바로 다 나온 상태로, 다 나왔으면 자른다.</summary>
        void Tap()
        {
            if (waiting) Cut();
            else sequence.Goto(sequence.Duration() - waitSeconds, true);
        }

        void Cut()
        {
            waiting = false;
            hint.SetActive(false);
            dim.image.raycastTarget = false;
            knobRight = !knobRight;
            var side = knobRight ? 1f : -1f;
            var pivot = new Vector2(knobRight ? 0f : 1f, 0.5f); // 칼이 떠난 쪽부터 벌어진다
            gap.pivot = pivot;
            var line = (RectTransform)streak.transform;
            line.pivot = pivot;
            line.localScale = new Vector3(0f, 1f, 1f);
            streak.alpha = 1f;

            sequence?.Kill();
            sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(knob.DOAnchorPosX(side * (rail.rect.width - knob.rect.width) * 0.5f, CutSeconds).SetEase(Ease.OutCubic))
                .Join(gap.DOScaleX(1f, CutSeconds).SetEase(Ease.OutCubic))
                .Join(line.DOScaleX(1f, 0.1f))
                .Insert(0.1f, streak.DOFade(0f, 0.14f))
                .Insert(0.07f, printer.DOPunchAnchorPos(new Vector2(side * 12f, 0f), 0.2f, 6, 0.5f))
                // 잘린 영수증이 톡 튀어 올랐다가 날아간다
                .Insert(CutSeconds, paper.DOAnchorPosY(44f, 0.18f).SetRelative().SetEase(Ease.OutBack))
                .Insert(CutSeconds, paper.DOLocalRotate(new Vector3(0f, 0f, side * 5f), 0.18f).SetEase(Ease.OutBack))
                .Insert(CutSeconds, stub.DOAnchorPosY(-stub.rect.height, 0.2f).SetEase(Ease.InQuad))
                .Insert(0.48f, paper.DOAnchorPos(new Vector2(side * 52f, 700f), 0.38f).SetRelative().SetEase(Ease.InQuad))
                .Insert(0.48f, paper.DOLocalRotate(new Vector3(0f, 0f, side * 12f), 0.38f).SetEase(Ease.InQuad))
                .Insert(0.48f, paperGroup.DOFade(0f, 0.34f).SetEase(Ease.InQuad))
                .Insert(0.7f, rig.DOAnchorPosY(-rig.rect.height, 0.25f).SetEase(Ease.InBack))
                .OnComplete(() => body.SetActive(false));
        }
    }
}

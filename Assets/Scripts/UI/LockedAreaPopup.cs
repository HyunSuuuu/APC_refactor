using APC.Controls;
using APC.Core;
using APC.Interaction;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace APC.UI
{
    /// <summary>
    /// 잠긴 구역 개방 말풍선 (2026-12-28, UI 문서 12). 잠긴 구역의 발판이나 회색 건물을 짧게 누르면 발판 위에 붙어 뜬다. 시간은 흐른다.
    /// [돈 넣기] = 가진 돈을 남은 금액까지 한 번에. 다 넣으면 알림창 3 — 발판에 서서 넣어도 같다.
    /// 풍선은 씬에 놓아 두고 `SetActive`로 켠다.
    /// </summary>
    public sealed class LockedAreaPopup : MonoBehaviour
    {
        [SerializeField, Tooltip("말풍선 (꺼진 채, 피벗 = 아래 가운데)")] RectTransform bubble;
        [SerializeField, Tooltip("꼬리 — 풍선이 화면 끝에서 밀려도 구역을 가리킨다")] RectTransform tail;
        [SerializeField] TMP_Text cost;
        [SerializeField, Tooltip("게이지 가림막 — 너비 = 넣은 만큼")] RectTransform gauge;
        [SerializeField] Button payButton;

        const float TapSeconds = 0.35f, TapSlopPx = 20f; // `StaffDragger`의 짧은 탭과 같게
        const float Margin = 20f, TopMargin = 130f;
        const float GaugeSpeed = 3f; // 1초에 차는 비율

        [Inject] GameManager gameManager;
        [Inject] Wallet wallet;
        [Inject] DialogUI dialog;
        [Inject] SpaceOpenings openings;
        [Inject] Staff.StaffTaps staffTaps;
        [Inject] Registry<InteractionZone> zones;

        ExpansionPad pad;
        float gaugeWidth, shown;
        int shownCost = -1;
        int tapPointer = int.MinValue;
        Vector2 tapStart;
        float tapTime;
        int staffTapFrame = -1;
        string opened;

        /// <summary>잠긴 구역이 아닌 곳을 짧게 눌렀다 (화면 좌표) — 건물 원형 메뉴(<see cref="BuildingMenu"/>)가 듣는다.</summary>
        public event System.Action<Vector2> TappedElsewhere;

        public bool IsOpen => bubble.gameObject.activeSelf;

        void Awake()
        {
            gaugeWidth = gauge.sizeDelta.x;
            Close();
            payButton.onClick.AddListener(() => pad.PayAll());
        }

        void Start()
        {
            openings.Opened += OnOpened;
            staffTaps.Tapped += OnStaffTapped;
        }

        void OnDestroy()
        {
            if (openings != null) openings.Opened -= OnOpened;
            if (staffTaps != null) staffTaps.Tapped -= OnStaffTapped;
        }

        void OnOpened(string message) => opened = message;

        void OnStaffTapped(Staff.StaffWorker _) => staffTapFrame = Time.frameCount;

        public void Close()
        {
            pad = null;
            bubble.gameObject.SetActive(false);
        }

        void Update()
        {
            var playing = gameManager.State.CurrentValue == GameState.Playing && !dialog.IsOpen;
            if (opened != null && playing) // 땅이 넓어지는 연출(팝업 상태)이 끝난 뒤
            {
                dialog.Alert("새로운 공간 개방", opened);
                opened = null;
                playing = false;
            }
            if (!playing || gameManager.IsGameplayInputBlocked)
            {
                tapPointer = int.MinValue;
                if (IsOpen) Close();
                return;
            }
            if (Tapped(out var at))
            {
                var target = FindPad(at);
                Open(target);
                if (target == null) TappedElsewhere?.Invoke(at);
            }
            if (!IsOpen) return;
            if (pad == null || !pad.enabled) Close(); // 다 넣어 사라지는 중
        }

        void LateUpdate() // 카메라가 움직인 뒤
        {
            if (!IsOpen || pad == null) return;
            Place();
            Refresh();
        }

        /// <summary>UI 밖을 짧게 눌렀다 뗐는가. 끌기(화면 이동 · 조이스틱)와 알바 탭은 아니다.</summary>
        bool Tapped(out Vector2 at)
        {
            at = default;
            foreach (var pointer in PointerInput.Active)
            {
                if (pointer.Phase == TouchPhase.Began)
                {
                    tapPointer = PointerInput.Active.Count == 1 && !UiHitTest.IsOverUi(pointer.Position) ? pointer.Id : int.MinValue;
                    tapStart = pointer.Position;
                    tapTime = Time.unscaledTime;
                }
                else if (pointer.Id == tapPointer && pointer.IsEnding)
                {
                    tapPointer = int.MinValue;
                    at = pointer.Position;
                    return pointer.Phase == TouchPhase.Ended && Time.unscaledTime - tapTime < TapSeconds && Vector2.Distance(at, tapStart) <= TapSlopPx && staffTapFrame != Time.frameCount;
                }
            }
            return false;
        }

        ExpansionPad FindPad(Vector2 screen)
        {
            var ray = Camera.main.ScreenPointToRay(screen);
            ExpansionPad best = null;
            foreach (var zone in zones)
                if (zone is ExpansionPad { OpensSpace: true } candidate && candidate.IsHit(ray, out var onPad))
                {
                    if (onPad) return candidate; // 발판이 건물보다 먼저
                    best = candidate;
                }
            return best;
        }

        /// <summary>null(빈 곳)이거나 이미 뜬 구역이면 닫는다.</summary>
        void Open(ExpansionPad target)
        {
            if (target == null || target == pad)
            {
                Close();
                return;
            }
            pad = target;
            shown = pad.Progress.CurrentValue;
            bubble.gameObject.SetActive(true);
            bubble.DOKill();
            bubble.localScale = Vector3.one * 0.6f;
            bubble.DOScale(1f, 0.22f).SetEase(Ease.OutBack, 1.4f).SetLink(bubble.gameObject);
        }

        void Refresh()
        {
            if (shownCost != pad.Remaining) cost.text = $"{shownCost = pad.Remaining:N0}";
            shown = Mathf.MoveTowards(shown, pad.Progress.CurrentValue, GaugeSpeed * Time.deltaTime);
            gauge.sizeDelta = new Vector2(gaugeWidth * shown, gauge.sizeDelta.y);
            payButton.interactable = pad.CanPay && wallet.Cash.CurrentValue > 0;
        }

        /// <summary>발판 위 가장자리에 꼬리 끝. 화면 밖으로는 안 나가게 민다.</summary>
        void Place()
        {
            var camera = Camera.main;
            var rect = pad.WorldRect;
            var top = float.MinValue;
            for (var i = 0; i < 4; i++) top = Mathf.Max(top, camera.WorldToScreenPoint(new Vector3((i & 1) == 0 ? rect.xMin : rect.xMax, 0f, (i & 2) == 0 ? rect.yMin : rect.yMax)).y);
            var x = camera.WorldToScreenPoint(pad.transform.position).x;
            var scale = bubble.lossyScale.x / bubble.localScale.x;
            var half = bubble.rect.width * 0.5f;
            var side = (half + Margin) * scale;
            var at = new Vector2(Mathf.Clamp(x, side, Mathf.Max(side, Screen.width - side)),
                Mathf.Clamp(top + tail.rect.height * scale, Margin * scale, Screen.height - (TopMargin + bubble.rect.height) * scale));
            bubble.position = at;
            var reach = half - 60f; // 둥근 모서리 안쪽까지만
            tail.anchoredPosition = new Vector2(Mathf.Clamp((x - at.x) / scale, -reach, reach), tail.anchoredPosition.y);
        }
    }
}

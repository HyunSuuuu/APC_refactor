using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 지게차 열쇠 HUD 패널 (2026-12-10 사용자, GDD 18장 98): 씬 `HUD Canvas/ForkliftKeyPanel` 아래 **가로 `Landscape` · 세로 `Portrait` 패널을 따로** 둔다
    /// (화면 방향에 맞는 쪽만 켬 — 위치 · 크기 · 그림 · 글자를 각각 씬에서 손으로). 패널마다 위 열쇠 그림(`icon`, 샘플 = 정점 열쇠),
    /// 아래 `열쇠(n/m)`(지금 파트에 더 줄 수 있는 열쇠 / 가진 지게차). 누르면 **열쇠 모드** — 일하는 알바(대기실 빼고) 머리 위에 정사각형 박스.
    /// 빈 박스를 누르면 패널의 열쇠가 날아가 박스에 안착 → 그 알바가 같은 일을 지게차로(StaffService.ToggleKey, 지금 파트만, 보관 · 상차만 — 하차 · 분류는 빨강, M50-1). 열쇠가 든 박스를 누르면 열쇠가 패널로 돌아가고 거둠.
    /// 명부 지게차 칸과 같은 데이터(StaffService 파트별 직무)라 어느 쪽에서 바꿔도 같이 보인다.
    /// 지게차 0대 · 배치 화면 · GameState가 Playing이 아니면 CanvasGroup으로 숨고 열쇠 모드도 끝난다 (꺼 두면 Update가 안 돌아서).
    /// 머리 박스 · 날아가는 열쇠는 실행 중에 만드는 자기 캔버스에 둔다 — 알바 수만큼 바뀌어서.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ForkliftKeyHud : MonoBehaviour
    {
        [Inject] APC.Staff.ForkliftYards forkliftYards; // R3-1
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        /// <summary>가로 · 세로 패널 하나 (씬 오브젝트).</summary>
        [System.Serializable]
        sealed class View
        {
            public Button button;
            public TMP_Text label;
            [Tooltip("열쇠 그림 — 날아가는 열쇠의 출발 · 도착 지점")] public RectTransform icon;
            [Tooltip("패널 바탕 (열쇠 모드면 onColor)")] public Image background;
        }

        [SerializeField] View landscape = new();
        [SerializeField] View portrait = new();
        [SerializeField] Color offColor = new(1f, 0.985f, 0.95f, 0.92f);
        [SerializeField] Color onColor = new(1f, 0.78f, 0.15f, 1f);
        [SerializeField, Tooltip("머리 위 박스 한 변 (1080 × 1920 기준)")] float boxSize = 72f;
        [SerializeField, Tooltip("머리 위 박스 아래끝 = 발에서 이만큼 위 (m)")] float headHeight = 3.2f;
        [SerializeField, Tooltip("열쇠가 날아가는 시간 (초)")] float flySeconds = 0.45f;

        static readonly Color HolderColor = new(1f, 0.85f, 0.35f, 0.95f);
        static readonly Color GiveColor = new(1f, 1f, 1f, 0.9f);
        static readonly Color LockedColor = new(0.45f, 0.45f, 0.45f, 0.7f);
        static readonly Color WrongJobColor = new(0.9f, 0.3f, 0.3f, 0.7f); // 하차 · 분류 = 열쇠 못 받음 (M50-1)
        const float KeyUnit = 0.85f;     // 박스 안 · 날아가는 열쇠 크기 (설계 단위 1 = px)
        const float KeyHeight = 58f;     // LevelUpKeyGraphic 설계 높이 (끝 0 → 손잡이 아래 58)

        CanvasGroup group;
        Canvas headCanvas;
        readonly List<Head> heads = new();
        readonly List<StaffWorker> shownWorkers = new();
        readonly HashSet<StaffWorker> flying = new(); // 열쇠가 날아가는 중 (두 번 누르기 · 남은 열쇠 넘기기 막기)
        bool keyMode;

        sealed class Head
        {
            public Image box;
            public LevelUpKeyGraphic key;
            public Button button;
        }

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            foreach (var view in new[] { landscape, portrait })
            {
                if (view.button != null) view.button.onClick.AddListener(() => keyMode = !keyMode);
            }

            var go = new GameObject("ForkliftKeyHeads", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            headCanvas = go.GetComponent<Canvas>();
            headCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            headCanvas.sortingOrder = 1; // 날아가는 열쇠가 HUD 패널 위로. 팝업이 뜨면(Playing 아님) 열쇠 모드가 끝나 비어 있다
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        void OnDestroy()
        {
            if (headCanvas != null) Destroy(headCanvas.gameObject);
        }

        void LateUpdate()
        {
            var staff = staffService;
            var shop = siteExpansion;
            var placer = objectPlacer;
            var show = staff != null && shop != null && shop.Forklifts > 0 && forkliftYards.Open && Camera.main != null && gameManager != null
                       && gameManager.State.CurrentValue == GameState.Playing && (placer == null || !placer.IsActive);
            group.alpha = show ? 1f : 0f;
            group.interactable = group.blocksRaycasts = show;
            if (!show) keyMode = false;
            var isPortrait = ScreenLayout.Portrait;
            if (landscape.button != null) landscape.button.gameObject.SetActive(!isPortrait);
            if (portrait.button != null) portrait.button.gameObject.SetActive(isPortrait);
            var view = Current;
            if (show)
            {
                var free = FreeKeys(staff);
                if (view.label != null && (view.label != shownLabel || free != shownFree || staff.KeyCount != shownKeys))
                {
                    // 값이 바뀔 때만 글자를 만든다 — 매 프레임 문자열 할당 · TMP 다시 그리기 없앰 (최적화 3차 C4)
                    shownLabel = view.label;
                    shownFree = free;
                    shownKeys = staff.KeyCount;
                    view.label.text = $"지게차({free}/{shownKeys})";
                }
                if (view.background != null) view.background.color = keyMode ? onColor : offColor;
            }
            UpdateHeads(keyMode ? staff : null);
        }

        TMP_Text shownLabel;
        int shownFree = -1, shownKeys = -1;

        View Current => ScreenLayout.Portrait ? portrait : landscape;

        int FreeKeys(StaffService staff) => Mathf.Max(0, staff.FreeKeys - flying.Count); // 날아가는 열쇠는 이미 나간 것으로

        Vector2 ToCanvas(Vector3 screen) => new Vector2(screen.x, screen.y) / (headCanvas.scaleFactor > 0f ? headCanvas.scaleFactor : 1f);

        bool TryHeadPoint(StaffWorker worker, out Vector2 point)
        {
            var screen = Camera.main.WorldToScreenPoint(worker.transform.position + Vector3.up * headHeight);
            point = ToCanvas(screen) + Vector2.up * boxSize * 0.5f; // 박스 가운데
            return screen.z > 0f;
        }

        /// <summary>열쇠 모드: 일하는 알바(출근 · 대기실 아님) 머리 위마다 정사각형 박스. 열쇠 있음 = 노랑 + 열쇠, 줄 수 있음 = 흰 빈 박스, 남은 열쇠 없음 = 회색(못 누름).</summary>
        void UpdateHeads(StaffService staff)
        {
            shownWorkers.Clear();
            if (staff != null)
            {
                foreach (var worker in staff.Workers)
                {
                    if (worker != null && worker.isActiveAndEnabled && !worker.Fired && !worker.OffDuty && worker.Role != StaffRole.Idle) shownWorkers.Add(worker); // 하차 · 분류는 빨간 X (M50-1)
                }
            }
            var free = staff != null && FreeKeys(staff) > 0 && staff.KeysOpen;
            for (var i = 0; i < shownWorkers.Count; i++)
            {
                if (i == heads.Count) heads.Add(MakeHead(i));
                var worker = shownWorkers[i];
                var head = heads[i];
                var visible = TryHeadPoint(worker, out var point);
                head.box.gameObject.SetActive(visible);
                if (!visible) continue;
                ((RectTransform)head.box.transform).anchoredPosition = point;
                var holder = worker.HasKey;
                var pending = flying.Contains(worker);
                var wrongJob = !StaffWorker.CanHoldKey(worker.Role); // 하차 · 분류 = 못 받음 (M50-1)
                head.box.color = holder || pending ? HolderColor : wrongJob ? WrongJobColor : free ? GiveColor : LockedColor;
                head.key.enabled = holder && !pending; // 날아오는 중엔 안착할 때 켠다
                head.button.interactable = !pending && (holder || wrongJob || free);
            }
            for (var i = shownWorkers.Count; i < heads.Count; i++) heads[i].box.gameObject.SetActive(false);
        }

        Head MakeHead(int index)
        {
            var go = new GameObject($"Head{index}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(headCanvas.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = new Vector2(boxSize, boxSize);
            var box = go.GetComponent<Image>();
            var background = Current.background;
            if (background != null && background.sprite != null)
            {
                box.sprite = background.sprite; // 패널과 같은 둥근 바탕
                box.type = background.type;
                box.pixelsPerUnitMultiplier = background.pixelsPerUnitMultiplier;
            }
            var head = new Head { box = box, key = MakeKey(go.transform), button = go.GetComponent<Button>() };
            head.button.transition = Selectable.Transition.None; // 색은 UpdateHeads가 정한다
            head.button.onClick.AddListener(() =>
            {
                if (index < shownWorkers.Count) OnBoxClicked(shownWorkers[index], head);
            });
            return head;
        }

        LevelUpKeyGraphic MakeKey(Transform parent)
        {
            var go = new GameObject("Key", typeof(RectTransform), typeof(CanvasRenderer), typeof(LevelUpKeyGraphic));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = Vector2.up * KeyHeight * KeyUnit * 0.5f; // 피벗 = 열쇠 끝 → 열쇠 가운데가 박스 가운데
            var key = go.GetComponent<LevelUpKeyGraphic>();
            key.raycastTarget = false;
            SetUnit(key, KeyUnit);
            return key;
        }

        static void SetUnit(LevelUpKeyGraphic key, float unit)
        {
            // 열쇠 크기는 직렬화 값(unit)뿐이라 transform 배율로 맞춘다 (기본 unit 1.5)
            key.rectTransform.localScale = Vector3.one * (unit / 1.5f);
        }

        /// <summary>빈 박스 = 패널 → 박스로 열쇠가 날아가 안착한 뒤 지게차 직무. 열쇠 든 박스 = 바로 거두고 열쇠가 패널로 돌아감.</summary>
        void OnBoxClicked(StaffWorker worker, Head head)
        {
            var staff = staffService;
            if (staff == null || worker == null || flying.Contains(worker)) return;
            var icon = Current.icon;
            var from = icon != null ? ToCanvas(icon.position) : ToCanvas(transform.position);
            if (!worker.HasKey && !StaffWorker.CanHoldKey(worker.Role))
            {
                head.box.transform.DOShakePosition(0.25f, 8f, 20).SetLink(head.box.gameObject);
                toasts.Show(APC.Core.ToastKind.Info, database.AlbaMessage("msg_key_wrong_job")); // M50-15 · 16
                return;
            }
            if (worker.HasKey)
            {
                if (!staff.ToggleKey(worker)) return;
                TryHeadPoint(worker, out var start);
                Fly(() => start, from, null);
                return;
            }
            if (FreeKeys(staff) <= 0) return;
            flying.Add(worker);
            Fly(() => from, Vector2.zero, () =>
            {
                flying.Remove(worker);
                if (worker == null || worker.Fired) return;
                staff.ToggleKey(worker); // 열쇠 안착 → 지게차로 같은 일 (못 주면 그대로)
                head.box.transform.DOPunchScale(Vector3.one * 0.25f, 0.25f, 6).SetLink(head.box.gameObject);
            }, worker);
        }

        /// <summary>열쇠 하나를 from에서 to로 날린다 (알바 쪽 끝은 날아가는 동안 따라감). 끝나면 지운다.</summary>
        void Fly(System.Func<Vector2> from, Vector2 to, System.Action done, StaffWorker target = null)
        {
            var key = MakeKey(headCanvas.transform);
            var rect = key.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            var start = from();
            SetUnit(key, KeyUnit * 1.4f);
            DOVirtual.Float(0f, 1f, flySeconds, t =>
                {
                    var end = target != null && TryHeadPoint(target, out var p) ? p : to;
                    var pos = Vector2.LerpUnclamped(start, end, t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * 80f; // 위로 볼록하게
                    rect.anchoredPosition = pos + Vector2.up * KeyHeight * KeyUnit * 0.5f;
                    rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-30f, 0f, t));
                    SetUnit(key, KeyUnit * Mathf.Lerp(1.4f, 1f, t));
                })
                .SetEase(Ease.InOutQuad)
                .SetLink(key.gameObject)
                .OnComplete(() =>
                {
                    Destroy(key.gameObject);
                    done?.Invoke();
                });
        }
    }
}

using APC.Core;
using APC.Staff;
using UnityEngine;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 알바 정보 시트 (M50-14, GDD 11 `확정` 2026-12-14): 게임 화면에서 알바를 짧게 탭하면(`StaffDragger`) 화면 아래에 보기만 시트 —
    /// 이름 · 직무 · 능력치 · 일급 · 밀린 일급 · 스트레스. 게임은 멈추지 않고 글은 매 프레임 갱신. 다음 탭 · 팝업 · 해고 · 퇴근이면 닫힘.
    /// 처음 쓸 때 코드로 만든다 (씬 수정 없음).
    /// </summary>
    public sealed class StaffInfoSheet : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        static StaffInfoSheet instance;
        StaffWorker worker;
        TMPro.TextMeshProUGUI label;
        GameObject panel;
        CanvasScaler scaler;
        int openedFrame;
        float closedTime = -100f;
        StaffWorker closedWorker;

        public static StaffWorker Shown => instance != null && instance.panel.activeSelf ? instance.worker : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        public static void Show(StaffWorker target)
        {
            if (target == null) return;
            if (instance == null) instance = Build();
            instance.worker = target;
            instance.openedFrame = Time.frameCount;
            instance.panel.SetActive(true);
            instance.Refresh();
        }

        /// <summary>닫으면 카메라도 플레이어로 (알바 지켜보기 끝, 2026-12-16 사용자: 아무 데나 탭하면 돌아옴).</summary>
        public static void Hide()
        {
            if (instance == null || !instance.panel.activeSelf) return;
            instance.panel.SetActive(false);
            instance.closedTime = Time.unscaledTime;
            instance.closedWorker = instance.worker;
            var rig = instance.cameraRig;
            if (rig != null && rig.Watching != null) rig.Watch(null);
        }

        /// <summary>씬의 알바 탭에 묶는다 (GameLifetimeScope, R5-2: 옛 StaffDragger의 직접 호출).</summary>
        public static void Attach(StaffTaps taps) => taps.Tapped += OnTapped;

        /// <summary>시트가 열려 있으면 누른 순간 닫히며 카메라도 돌아온다(Hide) — 같은 알바를 다시 탭한 것이면 그대로 닫힌 채.</summary>
        static void OnTapped(StaffWorker who)
        {
            if (who == null || JustClosed(who)) return;
            Show(who);
            var rig = instance.cameraRig;
            if (rig != null) rig.Watch(who.transform); // 시트 + 카메라가 그 알바를 따라감
        }

        /// <summary>이번 탭이 막 이 알바의 시트를 닫았나 — 같은 알바를 다시 탭하면 닫힌 채로 (StaffDragger가 다시 열지 않음).</summary>
        public static bool JustClosed(StaffWorker who) => instance != null && instance.closedWorker == who && Time.unscaledTime - instance.closedTime < 0.5f; // 탭 = 누르고 떼기 (StaffDragger.HoldSeconds 안)

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            if (!panel.activeSelf) return;
            var gm = gameManager;
            if (worker == null || worker.Fired || worker.OffDuty || gm == null || gm.IsGameplayInputBlocked)
            {
                Hide();
                return;
            }
            if (Time.frameCount != openedFrame)
            {
                foreach (var pointer in Controls.PointerInput.Active)
                {
                    if (pointer.Phase != TouchPhase.Began) continue;
                    if (Controls.UiHitTest.IsOverUi(pointer.Position)) continue; // 시점 회전 등 버튼은 알바를 계속 보며 누름 (2026-12-16 사용자) — 창을 여는 버튼은 위 입력 막힘으로 닫힘
                    Hide(); // 바닥을 탭하면 닫힘 (그 탭이 다른 알바면 StaffDragger가 다시 연다)
                    return;
                }
            }
            Refresh();
        }

        void Refresh()
        {
            var landscape = Screen.width > Screen.height; // 화면 회전 — 가로는 1920 × 1080 기준
            scaler.referenceResolution = landscape ? new Vector2(1920f, 1080f) : new Vector2(1080f, 1920f);
            var rules = database.Staff;
            var part = partService != null ? Mathf.Max(1, partService.Part.CurrentValue) : 1;
            var role = worker.Duty.GetRoleForPart(part);
            var stats = worker.Stats;
            var head = role is { } r ? $"<color=#{ColorUtility.ToHtmlStringRGB(rules.GetRoleColor(r))}>{APC.Data.StaffRules.RoleName(r)}</color>" : "<color=#AAAAAA>대기 명단</color>";
            if (worker.Duty.HasKeyForPart(part) && role != null) head += "  <color=#E6B645>열쇠</color>";
            var unpaid = worker.Duty.UnpaidWage > 0 ? $"   <color=#FF8A4C>밀린 일급 ₩{worker.Duty.UnpaidWage:N0} · {worker.Duty.UnpaidDays}일</color>" : "";
            var stressColor = worker.Stress.Full ? "#FF6B5E" : "#FFFFFF";
            label.text = $"<size=120%>{worker.DisplayName}</size>   {head}\n"
                + $"이동 속도 {stats.moveSpeed}/{rules.StatMax}   정확도 {rules.GetAccuracy(stats.accuracy)}%   힘 {stats.carry}/{rules.StatMax}\n"
                + $"일급 ₩{rules.GetWage(stats.Total):N0}{unpaid}\n"
                + $"스트레스 <color={stressColor}>{Mathf.FloorToInt(worker.Stress.Value)}/{Mathf.RoundToInt(worker.Stress.Max)}</color>";
        }

        static StaffInfoSheet Build()
        {
            var root = new GameObject(nameof(StaffInfoSheet), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 450; // HUD 위, 끌기 링(500) 아래
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.matchWidthOrHeight = 0.5f;

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(root.transform, false);
            var panelRect = (RectTransform)panelGo.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 200f); // `임시` — 조이스틱 · 아래 버튼 위
            panelRect.sizeDelta = new Vector2(960f, 280f);
            var bg = panelGo.GetComponent<Image>();
            bg.color = new Color(0.16f, 0.12f, 0.09f, 0.92f);
            bg.raycastTarget = false; // 보기만 — 탭은 아래 게임으로 (닫힘은 Update가 봄)

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            labelGo.transform.SetParent(panelGo.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(36f, 20f);
            labelRect.offsetMax = new Vector2(-36f, -20f);
            var label = labelGo.GetComponent<TMPro.TextMeshProUGUI>();
            var bold = System.Array.Find(Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>(), f => f.name == "TmoneyRoundWindExtraBold SDF"); // StaffDragger와 같은 폰트
            if (bold != null) label.font = bold;
            label.fontSize = 38f;
            label.color = Color.white;
            label.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            label.richText = true;
            label.raycastTarget = false;

            var sheet = root.AddComponent<StaffInfoSheet>();
            Spawn.Inject(root); // R2-5 (Awake는 주입값을 안 씀)
            sheet.panel = panelGo;
            sheet.scaler = scaler;
            sheet.label = label;
            panelGo.SetActive(false);
            return sheet;
        }
    }
}

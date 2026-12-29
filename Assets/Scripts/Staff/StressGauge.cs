using APC.Site;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 머리 위 스트레스 게이지 (M27-2): 검은 바탕 + 채움 막대(초록 → 노랑 → 빨강). 휴게실이 있고 스트레스가 있을 때만 보인다.
    /// 막대 위 글자(처음 필요할 때 TMP를 만듦): 휴게실이 쓰레기 가득이라 못 쉬면 빨간 `화남 n초`(도망까지 남은 시간, M50-10),
    /// 아니면 일급이 밀렸을 때 주황 `₩ n일`(M50-11). 실행 때 알바마다 만든다 (스프라이트 2장, 그림자 없음).
    /// </summary>
    public sealed class StressGauge : MonoBehaviour, APC.Core.ILateUpdate
    {
        APC.Core.TickSlot tick; // R9-5: Unity LateUpdate 대신 Ticker, 카메라 방향은 Billboards 한 곳에서
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] Visuals.Billboards billboards;
        [Inject] APC.Core.Registry<APC.Staff.RestSeat> restSeats; // R3-1
        [Inject] APC.Core.Registry<APC.Staff.RestArea> restAreas; // R3-1
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        const float Width = 0.8f;
        const float Height = 0.1f;
        const float Lift = 2.3f; // 머리 위 높이 `임시`

        static Sprite sprite;

        StaffWorker worker;
        Transform fill;
        SpriteRenderer fillRenderer;
        GameObject back;
        float shown = -1f;
        bool visible = true; // 막대 둘이 켜져 있나 (만들 때 켜짐)
        TMPro.TextMeshPro angry; // `화남 n초` (M50-10) · `₩ n일` (M50-11)
        int shownSeconds = -1;   // 보이는 글자 키: 화남 = 초, 밀린 일급 = 1000 + 날 수, 없음 = −1

        public static StressGauge Attach(StaffWorker worker)
        {
            if (sprite == null) sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0f, 0.5f), 4f);
            var root = new GameObject("StressGauge");
            root.transform.SetParent(worker.transform, false);
            root.transform.localPosition = Vector3.up * Lift;
            var gauge = root.AddComponent<StressGauge>();
            APC.Core.Spawn.Resolver?.Inject(gauge); // R2-5 주입 (Awake는 주입값을 안 씀)
            gauge.worker = worker;
            var back = Bar(root.transform, "Back", new Color(0.1f, 0.1f, 0.1f, 0.8f), 0);
            back.transform.localScale = new Vector3(Width + 0.06f, Height + 0.06f, 1f);
            back.transform.localPosition = new Vector3(-(Width + 0.06f) * 0.5f, 0f, 0.001f);
            gauge.back = back.gameObject;
            gauge.fillRenderer = Bar(root.transform, "Fill", Color.green, 1);
            gauge.fill = gauge.fillRenderer.transform;
            gauge.fill.localPosition = new Vector3(-Width * 0.5f, 0f, 0f);
            return gauge;
        }

        static SpriteRenderer Bar(Transform parent, string name, Color color, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        void OnEnable() => tick.Start(this);
        void OnDisable() => tick.Stop(this);

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            if (worker.fullMap.IsCenter()) // 새 물류센터는 프리팹의 `StressTag`가 띄운다 (UI 문서 15)
            {
                gameObject.SetActive(false);
                return;
            }
            var ratio = worker.Stress.Max > 0f ? worker.Stress.Value / worker.Stress.Max : 0f;
            // 보임 · 색은 바뀔 때만 건드린다 (최적화 2차 4.6 — foreach (Transform)이 알바마다 매 프레임 GC를 냈다)
            var show = ratio > 0f && RestArea.AnyOpen(restAreas, restSeats);
            if (show != visible)
            {
                visible = show;
                back.SetActive(show);
                fill.gameObject.SetActive(show);
            }
            UpdateAngry();
            if (!show && shownSeconds < 0) return;
            if (billboards != null && billboards.HasCamera && transform.rotation != billboards.Facing) transform.rotation = billboards.Facing; // 화면을 본다 (같으면 안 씀)
            if (!show) return;
            if (!Mathf.Approximately(shown, ratio))
            {
                shown = ratio;
                fill.localScale = new Vector3(Width * ratio, Height, 1f);
            }
            var color = ratio < 0.5f ? Color.Lerp(Color.green, Color.yellow, ratio * 2f) : Color.Lerp(Color.yellow, Color.red, ratio * 2f - 1f);
            if (fillRenderer.color != color) fillRenderer.color = color;
        }

        void UpdateAngry()
        {
            var remaining = worker.Stress.RunawayRemaining;
            var seconds = remaining >= 0f ? Mathf.CeilToInt(remaining) : worker.Duty.UnpaidDays > 0 ? 1000 + worker.Duty.UnpaidDays : -1;
            if (seconds == shownSeconds) return;
            shownSeconds = seconds;
            if (angry == null)
            {
                if (seconds < 0) return;
                angry = new GameObject("Angry").AddComponent<TMPro.TextMeshPro>();
                angry.transform.SetParent(transform, false);
                angry.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                var font = gameManager != null ? database.Logistics.ScanFont : null;
                if (font != null) angry.font = font;
                angry.fontSize = 3f;
                angry.fontStyle = TMPro.FontStyles.Bold;
                angry.alignment = TMPro.TextAlignmentOptions.Center;
                angry.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                angry.outlineWidth = 0.25f;
                angry.outlineColor = Color.black;
            }
            angry.gameObject.SetActive(seconds >= 0);
            if (seconds < 0) return;
            var unpaid = seconds >= 1000;
            angry.color = unpaid ? new Color(1f, 0.6f, 0.1f) : new Color(0.95f, 0.2f, 0.15f);
            angry.text = unpaid ? $"₩ {seconds - 1000}일" : $"화남 {seconds}초";
        }
    }
}

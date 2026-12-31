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
        [Inject] APC.Data.GameDatabase database; // R2-5
        const float Width = 0.8f;
        const float Height = 0.1f;
        const float Lift = 2.3f; // 머리 위 높이 `임시`

        static Sprite sprite;

        StaffWorker worker;
        Transform fill;
        SpriteRenderer fillRenderer;
        GameObject back;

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
            gameObject.SetActive(false);
        }
    }
}

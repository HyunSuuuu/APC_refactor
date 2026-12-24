using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 지게차 대기 말풍선 (2026-12-10 사용자, 지게차KEY 기획 Q12): 열쇠를 받았는데 구역에 서 있는 지게차가 없어 기다리는 알바 머리 위 `·` → `··` → `···` 반복 (2026-12-10 사용자 — 옛: `지게차 대기` 글자).
    /// 스캔 말풍선(ScanIndicator)과 같은 월드 캔버스 · 스프라이트 · 글꼴 · 높이(LogisticsConfig). StaffWorker가 처음 기다릴 때 만든다.
    /// </summary>
    public sealed class ForkliftWaitBubble : MonoBehaviour, APC.Core.ILateUpdate
    {
        APC.Core.TickSlot tick; // R9-5: Unity LateUpdate 대신 Ticker, 카메라 방향은 Billboards 한 곳에서
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] Visuals.Billboards billboards;
        [Inject] APC.Data.GameDatabase database; // R2-5
        static readonly string[] Dots = { "·", "··", "···" };
        const float DotSeconds = 0.4f; // 점 하나 늘어나는 간격 `임시`

        TMP_Text text;
        int dots = -1;

        public static ForkliftWaitBubble Create(Transform owner, Data.LogisticsConfig config) // R2-5: 설정을 인자로
        {
            var rect = Build(owner, "ForkliftWaitBubble", config, out _, out var text);
            text.text = Dots[0];
            text.fontSize = 40f;
            rect.gameObject.SetActive(false);
            var view = rect.gameObject.AddComponent<ForkliftWaitBubble>();
            Core.Spawn.Resolver?.Inject(view); // R2-5 주입 (Awake는 주입값을 안 씀)
            view.text = text;
            return view;
        }

        /// <summary>머리 위 말풍선 판 (`SpeechBubble`도 쓴다). R15: 설정을 인자로 (원본 GameManager.Instance).</summary>
        internal static RectTransform Build(Transform owner, string name, Data.LogisticsConfig config, out Image bubble, out TextMeshProUGUI text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(owner, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(200f, 100f);
            rect.localScale = Vector3.one * 0.018f;

            var tail = AddImage("Tail", rect, new Vector2(0f, -26f), new Vector2(16f, 16f), null);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            bubble = AddImage("Bubble", rect, Vector2.zero, new Vector2(110f, 52f), config.ScanBubbleSprite);
            bubble.type = config.ScanBubbleSprite != null && config.ScanBubbleSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(bubble.transform, false);
            if (config.ScanFont != null) text.font = config.ScanFont;
            text.color = new Color(0.15f, 0.15f, 0.18f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            return rect;
        }

        static Image AddImage(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        public void Show(bool show)
        {
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
        }

        void OnEnable() => tick.Start(this);
        void OnDisable() => tick.Stop(this);

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            var owner = transform.parent;
            transform.position = owner.position + Vector3.up * database.Logistics.ScanIndicatorHeight;
            if (billboards != null && billboards.HasCamera) transform.rotation = billboards.Facing;
            var n = (int)(Time.time / DotSeconds) % Dots.Length;
            if (n != dots) text.text = Dots[dots = n];
        }
    }
}

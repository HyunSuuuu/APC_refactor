using System.Collections.Generic;
using APC.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>Toast 순위 (알바 기획서 v1.7 2.11, 숫자가 작을수록 먼저). 색 = 1 ~ 3 빨강 · 4 ~ 5 남색.</summary>
    public enum ToastKind { Runaway = 1, Unpaid = 2, TrashFull = 3, Shift = 4, Info = 5 }

    /// <summary>
    /// Toast 줄 (M50-15, GDD 11 `확정` · 값 `임시`): HUD 바로 아래에 한 번에 1개, 2.5초. 줄은 3개까지 — 넘치면 순위가 낮은 것(같으면 오래된 것)부터 버림.
    /// 위에서 0.2초 내려옴. 대상이 있으면 탭 = 그곳으로 카메라(`CameraRig.LookAt`, 자유 모드 → '내 캐릭터로'), 대상이 화면 밖이면 가장자리 화살표 + 이름표 5초.
    /// 처음 `Show` 때 코드로 만든다 (씬 수정 없음). 진동 · 소리는 아직 없음.
    /// </summary>
    public sealed class ToastQueue : MonoBehaviour
    {
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        const float ShowSeconds = 2.5f;  // `임시` (Toast_Time)
        const int QueueMax = 3;          // `임시` (Toast_Queue_Max)
        const float ArrowSeconds = 5f;   // `임시`
        const float DropSeconds = 0.2f;
        static readonly Color Red = new(0.78f, 0.22f, 0.2f, 0.96f);
        static readonly Color Navy = new(0.16f, 0.22f, 0.42f, 0.96f);

        struct Item
        {
            public ToastKind kind;
            public string text, label;
            public Vector3? at;
            public int order;
        }

        static ToastQueue instance;
        static int nextOrder;
        readonly List<Item> queue = new();
        Item current;
        float shownUntil = -1f;
        CanvasScaler scaler;
        RectTransform toast;
        Image toastBg;
        TMPro.TextMeshProUGUI toastLabel;
        RectTransform arrow;
        TMPro.TextMeshProUGUI arrowLabel;
        Vector3 arrowTarget;
        float arrowUntil = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            nextOrder = 0;
        }

        /// <summary>줄에 넣는다. at = 일이 일어난 곳(없으면 탭해도 그대로), label = 가장자리 화살표 이름표.</summary>
        public static void Show(ToastKind kind, string text, Vector3? at = null, string label = null)
        {
            if (string.IsNullOrEmpty(text) || Spawn.Resolver == null) return; // 게임 컨테이너가 없는 씬은 안 띄움 (R2-5: 옛 GameManager.Instance == null)
            if (instance == null) instance = Build();
            var q = instance.queue;
            q.Add(new Item { kind = kind, text = text, label = label, at = at, order = nextOrder++ });
            if (q.Count <= QueueMax) return;
            var drop = 0;
            for (var i = 1; i < q.Count; i++) // 순위 낮은 것(숫자 큼), 같으면 오래된 것
            {
                if (q[i].kind > q[drop].kind || (q[i].kind == q[drop].kind && q[i].order < q[drop].order)) drop = i;
            }
            q.RemoveAt(drop);
        }

        /// <summary>떠 있는 글 (테스트 · 디버그).</summary>
        public static string Current => instance != null && instance.toast.gameObject.activeSelf ? instance.current.text : null;

        public static int Waiting => instance != null ? instance.queue.Count : 0;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            var landscape = Screen.width > Screen.height;
            scaler.referenceResolution = landscape ? new Vector2(1920f, 1080f) : new Vector2(1080f, 1920f);
            var now = Time.unscaledTime;
            if (toast.gameObject.activeSelf && now >= shownUntil) toast.gameObject.SetActive(false);
            if (!toast.gameObject.activeSelf && queue.Count > 0) ShowNext(now);
            UpdateArrow(now);
        }

        void ShowNext(float now)
        {
            var best = 0;
            for (var i = 1; i < queue.Count; i++)
            {
                if (queue[i].kind < queue[best].kind || (queue[i].kind == queue[best].kind && queue[i].order < queue[best].order)) best = i;
            }
            current = queue[best];
            queue.RemoveAt(best);
            toastLabel.text = current.text;
            toastBg.color = current.kind <= ToastKind.TrashFull ? Red : Navy;
            toast.gameObject.SetActive(true);
            toast.DOKill();
            toast.anchoredPosition = new Vector2(0f, 120f);
            toast.DOAnchorPos(new Vector2(0f, -150f), DropSeconds).SetUpdate(true).SetLink(toast.gameObject); // HUD 바로 아래 `임시`
            shownUntil = now + ShowSeconds;
            if (current.at is { } at && !OnScreen(at))
            {
                arrowTarget = at;
                arrowLabel.text = current.label ?? "";
                arrowUntil = now + ArrowSeconds;
            }
        }

        void OnTap()
        {
            if (current.at is not { } at || cameraRig == null) return;
            cameraRig.LookAt(at);
        }

        static bool OnScreen(Vector3 world)
        {
            var camera = Camera.main;
            if (camera == null) return true;
            var v = camera.WorldToViewportPoint(world);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        // 가장자리 화살표: 화면 가운데 → 대상 방향 선이 화면 테두리(여백 안쪽)와 만나는 곳, 대상이 화면에 들어오거나 5초 지나면 숨김
        void UpdateArrow(float now)
        {
            var camera = Camera.main;
            var show = now < arrowUntil && camera != null && !OnScreen(arrowTarget);
            if (arrow.gameObject.activeSelf != show)
            {
                arrow.gameObject.SetActive(show);
                arrowLabel.gameObject.SetActive(show);
            }
            if (!show) return;
            var screen = camera.WorldToScreenPoint(arrowTarget);
            var center = new Vector2(Screen.width, Screen.height) * 0.5f;
            var dir = (Vector2)screen - center;
            if (screen.z < 0f) dir = -dir; // 카메라 뒤
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            var margin = Mathf.Min(Screen.width, Screen.height) * 0.08f;
            var half = center - Vector2.one * margin;
            var scale = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(dir.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
            arrow.position = center + dir * scale;
            arrow.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            arrowLabel.rectTransform.position = (Vector2)arrow.position - dir.normalized * arrow.rect.height * arrow.lossyScale.y * 1.1f; // 이름표는 화살표 안쪽
        }

        static ToastQueue Build()
        {
            var root = new GameObject(nameof(ToastQueue), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 460; // 정보 시트(450) 위, 끌기 링(500) 아래
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.matchWidthOrHeight = 0.5f;
            var font = System.Array.Find(Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>(), f => f.name == "TmoneyRoundWindExtraBold SDF"); // StaffDragger와 같은 폰트

            var toastGo = new GameObject("Toast", typeof(RectTransform), typeof(Image), typeof(Button));
            toastGo.transform.SetParent(root.transform, false);
            var toast = (RectTransform)toastGo.transform;
            toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 1f);
            toast.pivot = new Vector2(0.5f, 1f);
            toast.sizeDelta = new Vector2(860f, 96f);
            var bg = toastGo.GetComponent<Image>();
            var label = AddLabel(toast, font, 36f);
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 22f;
            label.fontSizeMax = 36f;

            var arrowGo = new GameObject("EdgeArrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(root.transform, false);
            var arrow = (RectTransform)arrowGo.transform;
            arrow.sizeDelta = new Vector2(72f, 72f);
            var arrowImage = arrowGo.GetComponent<Image>();
            arrowImage.sprite = TriangleSprite();
            arrowImage.color = new Color(1f, 0.85f, 0.2f, 1f);
            arrowImage.raycastTarget = false;
            var arrowLabel = AddLabel((RectTransform)root.transform, font, 28f);
            arrowLabel.rectTransform.anchorMin = arrowLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            arrowLabel.rectTransform.sizeDelta = new Vector2(320f, 48f);
            arrowLabel.alignment = TMPro.TextAlignmentOptions.Center;
            arrowLabel.outlineWidth = 0.25f;
            arrowLabel.outlineColor = Color.black;

            var queue = root.AddComponent<ToastQueue>();
            Spawn.Inject(root); // R2-5 (Awake는 주입값을 안 씀)
            queue.scaler = scaler;
            queue.toast = toast;
            queue.toastBg = bg;
            queue.toastLabel = label;
            queue.arrow = arrow;
            queue.arrowLabel = arrowLabel;
            toastGo.GetComponent<Button>().onClick.AddListener(queue.OnTap);
            toastGo.SetActive(false);
            arrowGo.SetActive(false);
            arrowLabel.gameObject.SetActive(false);
            return queue;
        }

        static TMPro.TextMeshProUGUI AddLabel(RectTransform parent, TMPro.TMP_FontAsset font, float size)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(24f, 8f);
            rect.offsetMax = new Vector2(-24f, -8f);
            var label = go.GetComponent<TMPro.TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        static Sprite TriangleSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ToastArrow", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                var halfWidth = (size - 1 - y) * 0.5f; // 위 꼭짓점 (위 = 가리키는 쪽)
                for (var x = 0; x < size; x++)
                {
                    var a = Mathf.Clamp01(halfWidth - Mathf.Abs(x - (size - 1) * 0.5f) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}

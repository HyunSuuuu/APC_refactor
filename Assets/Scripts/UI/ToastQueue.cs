using APC.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 공용 안내 메시지 (2026-12-28, UI 문서 4 — 옛 M50-15 알림 띠): 760 × 140 패널 한 장, 한 번에 1개, 2초. 줄(순위 · 3개까지)은 Game의 <see cref="Toasts"/>가 갖고, 여기는 꺼내 보여 주기만 한다 (R5-2).
    /// UI는 프리팹 `Resources/NoticeUI` — NewGame은 씬에 놓여 있고(`panel`은 꺼진 채), 안 놓인 시험 씬은 처음 뜰 때 불러온다. 배치 화면 안내는 줄을 서지 않고 <see cref="ShowNow"/>로 바로 바꾼다.
    /// 대상이 있으면 탭 = 그곳으로 카메라(`CameraRig.LookAt`, 자유 모드 → '내 캐릭터로'), 대상이 화면 밖이면 가장자리 화살표 + 이름표 5초. 진동 · 소리는 아직 없음.
    /// </summary>
    public sealed class ToastQueue : MonoBehaviour
    {
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] Toasts toasts;
        [SerializeField, Tooltip("안내 패널 (꺼진 채)")] Image panel;
        [SerializeField] TMPro.TMP_Text label;
        [SerializeField, Tooltip("가장자리 화살표 — 그림은 아래를 가리킴 (꺼진 채)")] RectTransform arrow;
        [SerializeField] TMPro.TMP_Text arrowLabel;
        const float ShowSeconds = 2f;    // UI 문서 4
        const float ArrowSeconds = 5f;   // `임시`
        const float PopSeconds = 0.2f;

        Toast current;
        float shownUntil = -1f;
        Vector3 arrowTarget;
        float arrowUntil = -1f;

        /// <summary>씬에 안내 UI가 없으면 처음 들어올 때 프리팹을 불러온다.</summary>
        public static void Attach(Toasts toasts)
        {
            var view = FindAnyObjectByType<ToastQueue>();
            toasts.Posted += () =>
            {
                if (view == null) view = Spawn.Instantiate(Resources.Load<ToastQueue>("NoticeUI"));
            };
        }

        void Awake() => panel.GetComponent<Button>().onClick.AddListener(OnTap);

        /// <summary>줄을 서지 않고 지금 것을 바꿔 보여 준다 (누를 때마다 바뀌는 배치 화면 안내).</summary>
        public void ShowNow(string text) => ShowNext(new Toast(ToastKind.Info, text, null, null, 0), Time.unscaledTime);

        public void Hide() => panel.gameObject.SetActive(false);

        void Update()
        {
            var now = Time.unscaledTime;
            if (panel.gameObject.activeSelf && now >= shownUntil) Hide();
            if (!panel.gameObject.activeSelf && toasts.TryTake(out var next)) ShowNext(next, now);
            UpdateArrow(now);
        }

        void ShowNext(Toast next, float now)
        {
            current = next;
            label.text = current.Text.Replace(" — ", "\n"); // 안내 + 이유 두 줄
            panel.raycastTarget = current.At != null; // 갈 곳이 없으면 뒤의 UI를 막지 않는다
            panel.gameObject.SetActive(true);
            var rect = panel.rectTransform;
            rect.DOKill();
            rect.localScale = Vector3.one * 0.9f;
            rect.DOScale(1f, PopSeconds).SetEase(Ease.OutBack).SetUpdate(true).SetLink(panel.gameObject);
            shownUntil = now + ShowSeconds;
            if (current.At is { } at && !OnScreen(at))
            {
                arrowTarget = at;
                arrowLabel.text = current.Label ?? "";
                arrowUntil = now + ArrowSeconds;
            }
        }

        void OnTap()
        {
            if (current.At is not { } at || cameraRig == null) return;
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
            arrow.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
            arrowLabel.rectTransform.position = (Vector2)arrow.position - dir.normalized * arrow.rect.height * arrow.lossyScale.y * 1.1f; // 이름표는 화살표 안쪽
        }
    }
}

using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 튜토리얼 강조 링 · 화살표 (UI 2D 작업 1번, 2026-12-28 사용자). UI 대상 전용 — 하나씩만 두고 <see cref="Show"/>로 대상을 바꾼다.
    /// 아직 부르는 곳 없음 (만들어만 둠).
    /// </summary>
    public sealed class TutorialPointer : MonoBehaviour
    {
        [SerializeField] RectTransform ring;
        [SerializeField, Tooltip("그림은 아래를 가리킴, 피벗 = 화살표 끝")] RectTransform arrow;
        [SerializeField, Tooltip("링이 대상보다 큰 만큼 (캔버스 단위)")] float ringMargin = 40f;
        [SerializeField, Tooltip("통통 움직이는 거리 (캔버스 단위)")] float bobAmplitude = 20f;
        [SerializeField, Min(0.1f), Tooltip("한 번 통통 (초)")] float bobPeriod = 0.6f;

        readonly Vector3[] corners = new Vector3[4];
        Canvas canvas;
        RectTransform target;

        void Awake() => canvas = GetComponent<Canvas>();

        /// <summary>그 UI를 링 · 화살표로 가리킨다. null이면 숨김.</summary>
        public void Show(RectTransform ui) => target = ui;

        void LateUpdate()
        {
            var on = target != null && target.gameObject.activeInHierarchy;
            var offX = 0; // 목록을 밀어야 보이는 대상: 왼쪽 -1 · 오른쪽 1
            var rect = default(Rect);
            if (on)
            {
                target.GetWorldCorners(corners); // Screen Space Overlay: 월드 = 화면 좌표
                rect = new Rect(corners[0] / canvas.scaleFactor, (corners[2] - corners[0]) / canvas.scaleFactor);
                offX = corners[2].x + corners[0].x < 0f ? -1 : corners[2].x + corners[0].x > Screen.width * 2f ? 1 : 0;
            }
            ring.gameObject.SetActive(on && offX == 0);
            arrow.gameObject.SetActive(on);
            if (!on) return;

            var screen = ((RectTransform)transform).rect.size;
            if (offX != 0)
            {
                PointArrow(new Vector2(offX < 0 ? 0f : screen.x, rect.center.y), Vector2.right * offX);
                return;
            }
            ring.anchoredPosition = rect.center;
            ring.sizeDelta = rect.size + Vector2.one * ringMargin;

            // 화면 아래 절반 = 위에서, 위 절반의 양옆 = 화면 안쪽 옆에서, 나머지 = 아래에서 (위쪽 말풍선 · HUD를 안 가림)
            Vector2 dir;
            if (rect.center.y < screen.y * 0.5f) dir = Vector2.down;
            else if (rect.center.x < screen.x * 0.3f) dir = Vector2.left;
            else if (rect.center.x > screen.x * 0.7f) dir = Vector2.right;
            else dir = Vector2.up;
            PointArrow(rect.center - Vector2.Scale(dir, ring.sizeDelta * 0.5f), dir);
        }

        // 화살표 끝을 tip에 두고 dir로 통통
        void PointArrow(Vector2 tip, Vector2 dir)
        {
            var bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime / bobPeriod * Mathf.PI)) * bobAmplitude;
            arrow.anchoredPosition = tip - dir * bob;
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 튜토리얼 끌기 손짓 (2026-12-11 사용자 — 아래 배너만으로는 잘 안 보임): 보관함의 그 모듈 → 도면 목표 칸으로 화살표가 미끄러진다.
    /// 도면에 놓았고 [적용] 전이면 [적용] 버튼 위에서 콕콕. 상태는 정적 — 가로 · 세로 화면의 ModulePanel 중 켜진 쪽이 그린다.
    /// 여러 개 (2026-12-13 사용자 — 하차 · 보관 · 상차를 한 번에): 보관함에 남은 첫 모듈부터 가리키고, 다 놓으면 [적용].
    /// </summary>
    public sealed partial class ModulePanel
    {
        const float HintPeriod = 1.4f;  // 한 번 미끄러지는 시간 (초)
        static readonly List<(string id, Vector2Int cell)> hints = new();
        Image dragHint;

        /// <summary>id = 보관함 모듈(배치 id), cell = 도면 칸(열, 행). null = 끔.</summary>
        public static void SetDragHint(string id, Vector2Int cell)
        {
            hints.Clear();
            hints.Add((id, cell));
        }

        /// <summary>손짓 목표를 하나 더 (SetDragHint · ClearDragHint 뒤에 이어 붙임).</summary>
        public static void AddDragHint(string id, Vector2Int cell) => hints.Add((id, cell));

        public static void ClearDragHint() => hints.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHint()
        {
            hints.Clear();
            PendingPlaceIds.Clear();
        }

        void LateUpdate()
        {
            RectTransform from = null;
            var to = hints.Count == 0 ? PlaceButton() : HintTarget(out from);
            if (dragHint != null) dragHint.gameObject.SetActive(to != null);
            if (to == null) return;
            if (dragHint == null) dragHint = CreateHintArrow(transform);
            dragHint.transform.SetAsLastSibling();
            var t = Mathf.Repeat(Time.unscaledTime, HintPeriod) / HintPeriod;
            Vector3 point;
            float alpha;
            if (from != null)
            {
                point = Vector3.Lerp(Center(from), Center(to), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f)));
                alpha = t < 0.85f ? 1f : (1f - t) / 0.15f; // 도착하면 사라졌다 다시
            }
            else
            {
                point = TapPoint(to);
                alpha = 1f;
            }
            dragHint.transform.position = point;
            var c = dragHint.color;
            dragHint.color = new Color(c.r, c.g, c.b, alpha);
        }

        /// <summary>끝점: 보관함에 남은 첫 목표 모듈이면 그 목표 칸(from = 보관함 칸), 다 놓아 바뀐 게 있으면 [적용] 버튼, 아니면 null.</summary>
        RectTransform HintTarget(out RectTransform from)
        {
            from = null;
            foreach (var (id, hintCell) in hints)
            {
                foreach (var cell in invCells)
                {
                    if (cell.InventoryId == id && cell.gameObject.activeInHierarchy) from = cell.Rect;
                }
                if (from != null) return cells.TryGetValue(hintCell, out var target) && target != null ? target.Rect : null;
            }
            return HasChanges && applyButton != null && applyButton.gameObject.activeInHierarchy ? (RectTransform)applyButton.transform : null;
        }

        /// <summary>오브젝트를 놓는 단계(ObjectPlacer.HintId)면 [오브젝트 배치] 버튼 (2026-12-14).</summary>
        RectTransform PlaceButton()
        {
            if (ObjectPlacer.HintId == null || Site.PlacedObjects.CountPlaced(placedObjects, ObjectPlacer.HintId) > 0) return null;
            var view = GetComponentInParent<ContractPopupView>();
            var button = view != null ? view.ObjectsButton : null;
            return button != null && button.gameObject.activeInHierarchy ? (RectTransform)button.transform : null;
        }

        /// <summary>손짓 화살표 — 꼭짓점(아래)이 가리키는 점. 배치 화면(ObjectPlacer)도 쓴다.</summary>
        internal static Image CreateHintArrow(Transform parent)
        {
            var arrow = new GameObject("DragHint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            arrow.sprite = GuideArrow.CreateTriangle();
            arrow.color = new Color(1f, 0.55f, 0.1f);
            arrow.raycastTarget = false;
            var r = arrow.rectTransform;
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(64f, 64f);
            r.pivot = new Vector2(0.5f, 0f);
            return arrow;
        }

        /// <summary>그 버튼을 콕콕 누르는 지금 자리.</summary>
        internal static Vector3 TapPoint(RectTransform to) =>
            Center(to) + to.up * (Mathf.Abs(Mathf.Sin(Time.unscaledTime / HintPeriod * Mathf.PI * 2f)) * 20f * to.lossyScale.y);

        static Vector3 Center(RectTransform r) => r.TransformPoint(r.rect.center);
    }
}

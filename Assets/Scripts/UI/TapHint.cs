using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 튜토리얼 손짓 화살표 (2026-12-11 사용자): 꼭짓점(아래)이 버튼을 콕콕 누른다. 오브젝트 배치 화면 · 책상 팝업 [배치] 탭이 쓴다.
    /// R6-4: 옛 `ModulePanel.Hint`(칸 지도 끌기 손짓)에서 누르기만 남겨 옮김.
    /// </summary>
    public static class TapHint
    {
        const float Period = 1.4f; // 한 번 누르는 시간 (초)

        public static Image CreateArrow(Transform parent)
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
        public static Vector3 TapPoint(RectTransform to) =>
            to.TransformPoint(to.rect.center) + to.up * (Mathf.Abs(Mathf.Sin(Time.unscaledTime / Period * Mathf.PI * 2f)) * 20f * to.lossyScale.y);

        /// <summary>arrow를 to 위에 두거나(to가 null이면 숨김). 없으면 parent 아래 만든다.</summary>
        public static void Show(ref Image arrow, Transform parent, RectTransform to)
        {
            if (arrow != null) arrow.gameObject.SetActive(to != null);
            if (to == null) return;
            if (arrow == null) arrow = CreateArrow(parent);
            arrow.transform.SetAsLastSibling();
            arrow.transform.position = TapPoint(to);
        }
    }
}

using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>적재량 말풍선 한 개 (UI 문서 14): 왼쪽 색 칸 + `실린 수 / 최대 수`. 피벗 = 꼬리 끝. 켜고 옮기는 것은 <see cref="LoadTags"/>.</summary>
    public sealed class LoadTag : MonoBehaviour
    {
        [SerializeField, Tooltip("받는 상자 색")] Image color;
        [SerializeField, Tooltip("한 색만 받을 때 켜는 동그라미 (안에 color)")] GameObject single;
        [SerializeField, Tooltip("여러 색을 받을 때 켜는 색 상자 더미")] GameObject mixed;
        [SerializeField] TMP_Text count;
        [SerializeField, Tooltip("상자 수가 바뀌면 튀는 부분")] RectTransform body;

        static readonly Color Ink = new Color32(0x27, 0x00, 0x10, 0xFF), Full = new Color32(0xD9, 0x3A, 0x2E, 0xFF);

        Component target;
        int loaded, max;
        bool warned;

        /// <summary>tint = null이면 여러 색. warn = 거의 찼다 (숫자 빨강).</summary>
        public void Show(Component owner, int now, int limit, Color? tint, bool warn)
        {
            var changed = target != owner;
            if (changed)
            {
                body.DOKill(true);
                target = owner;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            mixed.SetActive(tint == null);
            single.SetActive(tint != null);
            if (tint != null) color.color = tint.Value;
            if (warned != warn || changed) count.color = (warned = warn) ? Full : Ink;
            if (!changed && loaded == now && max == limit) return;
            loaded = now;
            max = limit;
            count.SetText("{0} / {1}", now, limit);
            if (changed) return;
            body.DOKill(true);
            body.DOPunchScale(Vector3.one * 0.12f, 0.2f, 6, 0.5f).SetLink(gameObject);
        }

        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            target = null;
            gameObject.SetActive(false);
        }
    }
}

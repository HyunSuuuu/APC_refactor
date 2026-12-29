using DG.Tweening;
using UnityEngine;

namespace APC.UI
{
    /// <summary>UI가 함께 쓰는 조각. 화면은 코드로 짓지 않고 씬에 놓는다 (TechStack 5절).</summary>
    static class UiKit
    {
        const float PopFrom = 0.9f, PopSeconds = 0.2f;

        /// <summary>창이 살짝 커지며 뜬다. 게임이 멈춘 화면에서도 움직인다.</summary>
        public static void Pop(RectTransform window)
        {
            window.DOKill();
            window.localScale = Vector3.one * PopFrom;
            window.DOScale(1f, PopSeconds).SetEase(Ease.OutBack).SetUpdate(true).SetLink(window.gameObject);
        }
    }
}

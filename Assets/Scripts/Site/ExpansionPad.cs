using System;
using APC.Interaction;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Site
{
    /// <summary>잠긴 구역을 여는 돈 발판 (GDD 4.5). `LockedArea`가 만들고 놓는다 — 누르면 개방 말풍선(`UI.LockedAreaPopup`)이 뜨고, 다 내면 알림창이 뜬다.</summary>
    public sealed class ExpansionPad : PurchasePad
    {
        [Inject] SpaceOpenings openings;
        [Header("잠긴 구역 (UI 문서 12)")]
        [SerializeField] Image icon;
        [SerializeField, Tooltip("잠긴 구역을 여는 발판의 그림")] Sprite lockIcon;

        string openedMessage;

        /// <summary>다 냈을 때.</summary>
        public event Action Purchased;

        /// <param name="message">열린 뒤 알림창에 쓸 문장.</param>
        public void Setup(string title, int cost, string message)
        {
            openedMessage = message;
            icon.sprite = lockIcon;
            SetupPad(title, cost);
        }

        /// <summary>화면에서 누른 광선이 발판에 닿는가.</summary>
        public bool IsHit(Ray ray)
        {
            if (!new Plane(Vector3.up, transform.position).Raycast(ray, out var enter)) return false;
            var p = ray.GetPoint(enter);
            return WorldRect.Contains(new Vector2(p.x, p.z));
        }

        protected override void OnPurchased(Interactor who)
        {
            Purchased?.Invoke();
            openings.Open(openedMessage);
        }
    }
}
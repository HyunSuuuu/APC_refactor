using System;
using APC.Core;
using APC.Site;
using APC.Staff;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 교육 고르는 창 (N6, GDD 10.6 · 11.3): 알바를 교육장에 놓으면 뜬다. 걷기 · 운동 · 상담 카드마다 지금 단계 → 다음 단계와 교육비 단추, 못 하면 까닭.
    /// 떠 있는 동안 이동 · 상호작용만 막고 시간은 흐른다 (`CenterDialogs`와 같음). 씬 `TrainingUI`에 있고 창(`panel`)만 꺼 둔다.
    /// 캔버스 순서 467 = Toast(460) 위, 확인창(`DialogUI` 470) 아래.
    /// </summary>
    public sealed class TrainingPanel : MonoBehaviour
    {
        [Serializable]
        struct Row
        {
            public Lesson lesson;
            public TMP_Text info, price;
            public Button buy;
        }

        [SerializeField, Tooltip("뒤 어둠 + 창 (꺼진 채)")] GameObject panel;
        [SerializeField] TMP_Text title;
        [SerializeField] Row[] rows;
        [SerializeField, Tooltip("[그만두기]")] Button close;
        [SerializeField, Tooltip("교육비 단추 색 — 할 수 있을 때 · 없을 때")] Color canBuy, cannotBuy;

        [Inject] GameManager game;
        [Inject] TrainingDesk desk;
        [Inject] Wallet wallet;
        StaffWorker worker;
        PlacedObject hall;

        public bool IsOpen => panel.activeSelf;

        void Awake()
        {
            panel.SetActive(false); // 씬에서 고치느라 켜 둔 채 저장해도 닫힌 채 시작
            foreach (var row in rows) row.buy.onClick.AddListener(() => Pick(row.lesson));
            close.onClick.AddListener(Close);
            desk.Asked += Open;
            wallet.Cash.Subscribe(_ => { if (IsOpen) Refresh(); }).AddTo(this);
        }

        void OnDestroy()
        {
            if (desk != null) desk.Asked -= Open;
        }

        void Open(StaffWorker who, PlacedObject at)
        {
            if (IsOpen) return;
            (worker, hall) = (who, at);
            title.text = $"{who.DisplayName} · 무엇을 배울까요?";
            Refresh();
            panel.SetActive(true);
            game.OpenPopup(stopTime: false);
        }

        void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            game.ClosePopup(stopTime: false);
        }

        void Refresh()
        {
            if (worker == null || worker.Fired || hall == null)
            {
                Close();
                return;
            }
            foreach (var row in rows)
            {
                var level = TrainingDesk.Level(worker.Stats, row.lesson);
                var why = desk.WhyNot(worker, hall, row.lesson);
                var top = level >= game.Database.Staff.StatMax;
                row.info.text = $"<size=42>{TrainingDesk.Name(row.lesson)}</size>\n" + (why != null
                    ? $"<color=#C8372D>{why}</color>" : $"<color=#8A7058>{TrainingDesk.StatName(row.lesson)} {level} → {level + 1}</color>");
                row.price.text = top ? "최고" : $"₩{desk.Price(worker, row.lesson):N0}";
                row.buy.interactable = why == null;
                row.buy.targetGraphic.color = why == null ? canBuy : cannotBuy;
            }
        }

        void Pick(Lesson lesson)
        {
            if (!desk.TryStart(worker, hall, lesson))
            {
                Refresh();
                return;
            }
            Close();
        }
    }
}

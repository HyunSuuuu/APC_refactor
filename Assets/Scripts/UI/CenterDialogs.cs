using System;
using System.Collections.Generic;
using APC.Core;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 새 물류센터의 확인창 · 공용 알림창 차례 (N1-1, GDD 11.3): 하나씩 띄우고, 떠 있는 동안 이동 · 상호작용만 막는다 (시간은 흐른다).
    /// 창 자체는 씬에 놓인 공용 <see cref="DialogUI"/> — 여기는 순서만. 다른 화면이 같은 창을 쓰는 중이면 닫힐 때까지 기다린다.
    /// </summary>
    public sealed class CenterDialogs : INotices, IUpdate
    {
        readonly DialogUI dialog;
        readonly GameManager game;
        readonly Queue<Action> waiting = new();
        bool showing;
        int serial; // 내가 띄운 창 — 다른 화면이 그 위에 새로 띄웠으면 달라진다

        public bool IsOpen => showing || waiting.Count > 0;

        public CenterDialogs(DialogUI dialog, GameManager game, Ticker ticker)
        {
            this.dialog = dialog;
            this.game = game;
            ticker.Add(this);
        }

        public void Show(string title, string body) => Show(title, body, null);

        /// <summary>알림창. action이 있으면 단추 하나 더 (예: `상점으로`).</summary>
        public void Show(string title, string body, Sprite icon, string action = null, Action onAction = null)
            => Push(() =>
            {
                if (action == null) dialog.Alert(title, body, icon);
                else dialog.Confirm(title, body, onAction, action, "확인");
            });

        /// <summary>확인창. blocked가 있으면 그 까닭을 빨갛게 보이고 `네`를 끈다.</summary>
        public void Ask(string title, string body, Action onYes, string blocked = null)
            => Push(() => dialog.Confirm(title, blocked == null ? body : $"{body}\n<color=#C8372D>{blocked}</color>", onYes, canYes: blocked == null));

        void Push(Action show)
        {
            waiting.Enqueue(show);
            OnUpdate();
        }

        public void OnUpdate()
        {
            if (showing)
            {
                if (dialog.IsOpen && dialog.Serial == serial) return;
                showing = false;
                game.ClosePopup(stopTime: false);
            }
            if (waiting.Count == 0 || dialog.IsOpen) return;
            showing = true;
            game.OpenPopup(stopTime: false);
            waiting.Dequeue()();
            serial = dialog.Serial;
        }

        /// <summary>단추를 누른 것과 같다 (자동 검사도 부른다).</summary>
        public void Answer(bool accept)
        {
            if (!showing) return;
            if (accept) dialog.Accept();
            else dialog.Close();
            OnUpdate();
        }
    }
}

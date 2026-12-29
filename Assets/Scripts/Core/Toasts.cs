using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Core
{
    /// <summary>Toast 순위 (알바 기획서 v1.7 2.11, 숫자가 작을수록 먼저). 색 = 1 ~ 3 빨강 · 4 ~ 5 남색.</summary>
    /// <remarks>새 물류센터 (GDD 10.7): Broken 선반 고장 > Tired 알바 지침 > Trained 교육 끝 > Info 고용 · 배치.</remarks>
    public enum ToastKind { Runaway = 1, Unpaid = 2, Broken = Runaway, Tired = Unpaid, TrashFull = 3, Shift = 4, Trained = Shift, Info = 5 }

    /// <summary>줄에 선 Toast 하나. at = 일이 일어난 곳(없으면 탭해도 그대로), label = 가장자리 화살표 이름표.</summary>
    public readonly struct Toast
    {
        public readonly ToastKind Kind;
        public readonly string Text, Label;
        public readonly Vector3? At;
        public readonly int Order;

        public Toast(ToastKind kind, string text, Vector3? at, string label, int order)
        {
            Kind = kind;
            Text = text;
            At = at;
            Label = label;
            Order = order;
        }
    }

    /// <summary>
    /// Toast 줄 (M50-15, GDD 10 `확정` · 값 `임시`) — 씬 서비스. 줄은 3개까지, 넘치면 순위가 낮은 것(같으면 오래된 것)부터 버리고, 꺼낼 때는 순위가 높은 것(같으면 오래된 것)부터.
    /// R5-2: 옛 `UI.ToastQueue.Show` 정적 호출을 떼어냄 — 게임은 여기 넣기만 하고, 화면(`UI.ToastQueue`)이 꺼내 보여 준다.
    /// </summary>
    public sealed class Toasts
    {
        const int QueueMax = 3; // `임시` (Toast_Queue_Max)

        readonly List<Toast> queue = new();
        int nextOrder;

        /// <summary>줄에 새로 들어왔을 때 (화면은 처음 들어올 때 만든다).</summary>
        public event Action Posted;

        public int Waiting => queue.Count;

        public void Show(ToastKind kind, string text, Vector3? at = null, string label = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            queue.Add(new Toast(kind, text, at, label, nextOrder++));
            if (queue.Count > QueueMax)
            {
                var drop = 0;
                for (var i = 1; i < queue.Count; i++) // 순위 낮은 것(숫자 큼), 같으면 오래된 것
                {
                    if (queue[i].Kind > queue[drop].Kind || (queue[i].Kind == queue[drop].Kind && queue[i].Order < queue[drop].Order)) drop = i;
                }
                queue.RemoveAt(drop);
            }
            Posted?.Invoke();
        }

        /// <summary>다음에 보여 줄 것 (순위 높은 것, 같으면 오래된 것)을 꺼낸다.</summary>
        public bool TryTake(out Toast toast)
        {
            toast = default;
            if (queue.Count == 0) return false;
            var best = 0;
            for (var i = 1; i < queue.Count; i++)
            {
                if (queue[i].Kind < queue[best].Kind || (queue[i].Kind == queue[best].Kind && queue[i].Order < queue[best].Order)) best = i;
            }
            toast = queue[best];
            queue.RemoveAt(best);
            return true;
        }
    }
}

using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using VContainer.Unity;

namespace APC.Core
{
    /// <summary>매 프레임 (옛 MonoBehaviour.Update) — `Ticker`에 들어 있는 동안.</summary>
    public interface IUpdate
    {
        void OnUpdate();
    }

    /// <summary>매 프레임 늦게 (옛 MonoBehaviour.LateUpdate) — `Ticker`에 들어 있는 동안.</summary>
    public interface ILateUpdate
    {
        void OnLateUpdate();
    }

    /// <summary>
    /// 게임 객체 틱 (R9-4). 수가 많은 게임 객체(선반 · 존 · 알바 · 벨트 …)의 Update · LateUpdate를 Unity가 하나씩 부르지 않고 목록 하나로 돈다.
    /// 할 일이 없을 때는 아예 빠진다 (수리 = 고장 동안만, 존 = 사람이 있는 동안만).
    /// 같은 단계 맨 뒤에 돈다 (VContainer PostTick = 모든 Update 뒤, PostLateTick = 모든 LateUpdate 뒤) — 옛 Update끼리 순서는 원래 정해져 있지 않았다.
    /// 한 객체가 예외를 내도 나머지는 돈다 (Unity와 같게). 프로파일러에는 형마다 `Tick.형이름`으로 보인다.
    /// </summary>
    public sealed class Ticker : IPostTickable, IPostLateTickable
    {
        readonly Lane<IUpdate> updates = new("Ticker.Update");
        readonly Lane<ILateUpdate> lates = new("Ticker.LateUpdate");

        /// <summary>owner가 구현한 쪽(IUpdate · ILateUpdate) 목록에 넣는다. 이미 있으면 그대로.</summary>
        public void Add(object owner)
        {
            if (owner is IUpdate u) updates.Add(u);
            if (owner is ILateUpdate l) lates.Add(l);
        }

        public void Remove(object owner)
        {
            if (owner is IUpdate u) updates.Remove(u);
            if (owner is ILateUpdate l) lates.Remove(l);
        }

        /// <summary>지금 도는 수 (측정 · 테스트).</summary>
        public int UpdateCount => updates.Live;
        public int LateUpdateCount => lates.Live;

        void IPostTickable.PostTick() => updates.Run(static u => u.OnUpdate());

        void IPostLateTickable.PostLateTick() => lates.Run(static l => l.OnLateUpdate());

        sealed class Lane<T> where T : class
        {
            struct Entry
            {
                public T Item;
                public ProfilerMarker Marker;
            }

            static readonly Dictionary<Type, ProfilerMarker> Markers = new();
            readonly List<Entry> entries = new();
            readonly Dictionary<T, int> index = new();
            readonly ProfilerMarker marker;
            int holes;

            public Lane(string name) => marker = new ProfilerMarker(name);

            public int Live => entries.Count - holes;

            public void Add(T item)
            {
                if (index.ContainsKey(item)) return;
                var type = item.GetType();
                if (!Markers.TryGetValue(type, out var m)) Markers[type] = m = new ProfilerMarker("Tick." + type.Name);
                index[item] = entries.Count;
                entries.Add(new Entry { Item = item, Marker = m });
            }

            // 도는 중에 빠져도 안전하게 자리만 비우고, 다 돈 뒤 순서를 지켜 당긴다
            public void Remove(T item)
            {
                if (!index.Remove(item, out var i)) return;
                entries[i] = default;
                holes++;
            }

            public void Run(Action<T> call)
            {
                using var _ = marker.Auto();
                var count = entries.Count; // 도는 중에 들어온 것은 다음 프레임부터 (Unity도 첫 Update는 다음 차례)
                for (var i = 0; i < count; i++)
                {
                    var e = entries[i];
                    if (e.Item == null) continue;
                    e.Marker.Begin();
                    try { call(e.Item); }
                    catch (Exception ex) { Debug.LogException(ex, e.Item as UnityEngine.Object); }
                    e.Marker.End();
                }
                Compact();
            }

            void Compact()
            {
                if (holes == 0) return;
                var w = 0;
                for (var r = 0; r < entries.Count; r++)
                {
                    var e = entries[r];
                    if (e.Item == null) continue;
                    entries[w] = e;
                    index[e.Item] = w;
                    w++;
                }
                entries.RemoveRange(w, entries.Count - w);
                holes = 0;
            }
        }
    }

    /// <summary>
    /// 컴포넌트가 `Ticker`에 드나드는 자리 (`Registration`과 같은 순서 규칙). 주입이 늦으면(씬 오브젝트 · AddComponent 뒤 주입) 주입 때 들어간다.
    /// 쓰는 법: `TickSlot tick; [Inject] void BindTicker(Ticker t) => tick.Bind(t, this);` 돌 때 `tick.Start(this)`, 멈출 때 `tick.Stop(this)` (OnDisable에서도).
    /// </summary>
    public struct TickSlot
    {
        Ticker ticker;
        bool wanted;

        public bool Running => wanted;

        public void Bind(Ticker target, object owner)
        {
            ticker = target;
            if (wanted) target?.Add(owner);
        }

        public void Start(object owner)
        {
            if (wanted) return;
            wanted = true;
            ticker?.Add(owner);
        }

        public void Stop(object owner)
        {
            if (!wanted) return;
            wanted = false;
            ticker?.Remove(owner);
        }
    }
}

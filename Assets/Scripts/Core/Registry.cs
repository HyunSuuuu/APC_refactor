using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Core
{
    /// <summary>
    /// 켜진 기능 목록 (R3-1). 씬 스코프 컨테이너에 형마다 하나(`GameLifetimeScope`, Scoped) — 씬이 닫히면 같이 사라져 정적 목록 비우기가 필요 없다.
    /// 컴포넌트는 `Registration&lt;T&gt;`로 `OnEnable`에 들어오고 `OnDisable`에 빠진다. 받는 쪽은 `[Inject] Registry&lt;T&gt;`로 읽는다.
    /// </summary>
    public sealed class Registry<T> : IReadOnlyList<T> where T : class
    {
        readonly List<T> items = new();

        public int Count => items.Count;
        public T this[int index] => items[index];
        public int IndexOf(T item) => items.IndexOf(item);

        internal void Add(T item) => items.Add(item);
        internal void Remove(T item) => items.Remove(item);
        internal void Swap(int a, int b) => (items[a], items[b]) = (items[b], items[a]); // 순서가 뜻을 갖는 목록 (지게차 자리 — ForkliftYards)

        /// <summary>구체 타입 열거자 — foreach 박싱 없음 (옛 정적 List와 같은 비용).</summary>
        public List<T>.Enumerator GetEnumerator() => items.GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
    }

    /// <summary>
    /// 컴포넌트가 `Registry&lt;T&gt;`에 드나드는 순서를 옛 정적 목록과 같게 맞춘다.
    /// 주입이 `OnEnable`보다 먼저면(씬 · `Spawn`) `OnEnable`에 들어가고, 늦으면(`AddComponent` 뒤 주입) 주입 때 들어간다.
    /// 쓰는 법: `Registration&lt;X&gt; registration; [Inject] void Bind(Registry&lt;X&gt; r) => registration.Bind(r, this); OnEnable → Enable(this), OnDisable → Disable(this)`.
    /// </summary>
    public struct Registration<T> where T : Behaviour
    {
        Registry<T> registry;
        bool waiting; // 켜졌는데 아직 주입 전

        /// <summary>주입받은 목록 (주입 전 · 컨테이너 없는 씬 = null).</summary>
        public Registry<T> Registry => registry;

        public void Bind(Registry<T> target, T owner)
        {
            registry = target;
            if (waiting && owner.isActiveAndEnabled) target?.Add(owner);
            waiting = false;
        }

        public void Enable(T owner)
        {
            if (registry != null) registry.Add(owner);
            else waiting = true;
        }

        public void Disable(T owner)
        {
            waiting = false;
            registry?.Remove(owner);
        }
    }
}

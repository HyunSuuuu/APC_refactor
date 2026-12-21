using System.Collections;
using System.Collections.Generic;

namespace APC.Logistics
{
    /// <summary>
    /// 고장 난 파레트 · 선반 목록 (씬 서비스, 옛 StorageRepair 정적 목록 — 남김 다시 고치기). 고장 난 순서대로.
    /// 알바가 고칠 것을 찾고(StaffWorker.TryRepair) 디버그가 한꺼번에 고친다.
    /// </summary>
    public sealed class BrokenStorages : IReadOnlyList<StorageRepair>
    {
        readonly List<StorageRepair> items = new();

        public int Count => items.Count;
        public StorageRepair this[int index] => items[index];

        internal void Add(StorageRepair repair)
        {
            if (!items.Contains(repair)) items.Add(repair);
        }

        internal void Remove(StorageRepair repair) => items.Remove(repair);

        /// <summary>디버그 (DebugMenu): 고장 난 것 전부 돈 수리처럼 바로 고침 (돈은 안 씀).</summary>
        public void DebugFixAll()
        {
            for (var i = items.Count - 1; i >= 0; i--) items[i].DebugFix();
        }

        public IEnumerator<StorageRepair> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
    }
}

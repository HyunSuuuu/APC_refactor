using APC.Logistics;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    public sealed class SharedStorageTests
    {
        /// <summary>창고를 열기 전의 창고행 자리는 꺼져 있어 Awake 전이다 — 알바 배치(`StaffZones`)가 그 수량을 읽는다.</summary>
        [Test]
        public void Stored_IsZeroBeforeAwake()
        {
            var go = new GameObject();
            go.SetActive(false);
            try { Assert.AreEqual(0, go.AddComponent<SharedStorage>().Stored); }
            finally { Object.DestroyImmediate(go); }
        }
    }
}

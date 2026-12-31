using APC.Rail;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>정차 지점의 보이는 발판과 싣고 내리는 자리가 같은 바닥인가 (2026-12-30: 4 × 2m 발판 밖에서도 실려 어디 설지 몰랐다).</summary>
    public sealed class RailStationTests
    {
        [Test]
        public void Pad_MatchesZone_OnBothSides()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Full/RailStation.prefab");
            var zones = prefab.GetComponentsInChildren<PlatformZone>(true);
            Assert.AreEqual(2, zones.Length, "기찻길 이쪽 · 건너편");
            foreach (var zone in zones)
            {
                var bounds = new Bounds(zone.transform.position, Vector3.zero);
                foreach (var pad in zone.transform.parent.Find("Art").GetComponentsInChildren<MeshFilter>(true))
                    foreach (var corner in pad.sharedMesh.vertices) bounds.Encapsulate(pad.transform.TransformPoint(corner));
                Assert.AreEqual(zone.Size.x, bounds.size.x, 0.01f);
                Assert.AreEqual(zone.Size.y, bounds.size.z, 0.01f);
                Assert.AreEqual(zone.transform.position.x, bounds.center.x, 0.01f);
                Assert.AreEqual(zone.transform.position.z, bounds.center.z, 0.01f);
            }
        }
    }
}

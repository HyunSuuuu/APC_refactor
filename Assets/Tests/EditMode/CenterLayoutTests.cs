using System.Collections.Generic;
using System.Linq;
using APC.Data;
using APC.Rail;
using APC.Site;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>가득 찬 센터 배치표 (N1-7): `CenterLayout.csv`가 땅 안에 겹치지 않게 놓이고, 기찻길이 건물을 피하고, 땅 표(`SiteLayout_Castle`)가 `CenterLevel.csv`와 맞는다.</summary>
    public sealed class CenterLayoutTests
    {
        const float Touch = 0.01f; // 딱 맞닿는 것은 겹침이 아니다

        static GameDatabase Database => AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");
        static CenterLayoutTable Layout => Database.Center.Layout;
        static Rect Land => CenterMap.Land(CenterMap.Cells(10));

        static Rect Box(CenterMap.Spot spot, Vector2 size)
        {
            if (Mathf.Abs(Mathf.Sin(spot.Yaw * Mathf.Deg2Rad)) > 0.5f) size = new Vector2(size.y, size.x);
            return new Rect(new Vector2(spot.X, spot.Z) - size * 0.5f, size);
        }

        static CenterBuildingRow Building(string id)
        {
            Assert.IsTrue(Database.Center.Buildings.TryGet(id, out var row), $"건물 표에 {id}가 없음");
            return row;
        }

        /// <summary>표에 있는 것과 그 몸체 (오브젝트 목록의 크기).</summary>
        static List<(CenterMap.Spot spot, Rect body)> Bodies() => CenterMap.Objects(Layout).ConvertAll(s =>
        {
            var item = Database.Objects.Get(s.Id);
            Assert.IsNotNull(item, $"오브젝트 목록에 {s.Id}가 없음");
            Assert.IsNotNull(item.prefab, $"{s.Id} 프리팹이 없음");
            return (s, Box(s, item.body));
        });

        /// <summary>둘이 부딪히는가. 하위 건물은 제 주요 건물의 본체 바닥에 서도 되고, 모델이 선 자리만 안 된다 (GDD 4.3).</summary>
        static bool Clash(CenterMap.Spot a, Rect bodyA, CenterMap.Spot b, Rect bodyB)
        {
            if (Building(a.Id).parent == b.Id) bodyB = Solid(b);
            else if (Building(b.Id).parent == a.Id) bodyA = Solid(a);
            return Overlaps(bodyA, bodyB);
        }

        /// <summary>모델이 선 자리 = 프리팹의 막는 상자.</summary>
        static Rect Solid(CenterMap.Spot spot)
        {
            var box = Database.Objects.Get(spot.Id).prefab.GetComponentsInChildren<BoxCollider>(true).First(c => !c.isTrigger);
            var at = spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * (box.transform.position + box.center);
            return Box(new CenterMap.Spot(spot.Id, at.x, at.z, spot.Yaw), new Vector2(box.size.x, box.size.z));
        }

        static bool Overlaps(Rect a, Rect b) => a.xMin < b.xMax - Touch && b.xMin < a.xMax - Touch && a.yMin < b.yMax - Touch && b.yMin < a.yMax - Touch;
        static string Name(CenterMap.Spot s) => $"{s.Id} ({s.X}, {s.Z})";

        [Test]
        public void Table_ImportsAndMatchesPlan()
        {
            Assert.That(Layout.ImportErrors, Is.Empty);
            var count = CenterMap.Objects(Layout).GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.Count());
            Assert.AreEqual(10, count["Unload"], "하차");
            Assert.AreEqual(10, count.Where(p => p.Key.StartsWith("Load")).Sum(p => p.Value), "상차");
            Assert.AreEqual(59, count.Where(p => p.Key.StartsWith("Shelf")).Sum(p => p.Value), "선반");
            Assert.AreEqual(6, CenterMap.Stations(Layout).Count, "정차 지점");
            foreach (var pair in count) if (Building(pair.Key).max > 0) Assert.LessOrEqual(pair.Value, Building(pair.Key).max, pair.Key);
        }

        [Test]
        public void Objects_InsideLand_NoOverlap()
        {
            var bodies = Bodies();
            var land = Land;
            var bad = new List<string>();
            for (var i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i].body;
                if (body.xMin < land.xMin - Touch || body.xMax > land.xMax + Touch || body.yMin < land.yMin - Touch || body.yMax > land.yMax + Touch) bad.Add($"땅 밖 {Name(bodies[i].spot)}");
                for (var j = 0; j < i; j++) if (Clash(bodies[i].spot, body, bodies[j].spot, bodies[j].body)) bad.Add($"겹침 {Name(bodies[i].spot)} · {Name(bodies[j].spot)}");
            }
            Assert.That(bad, Is.Empty);
        }

        /// <summary>주요 건물 본체끼리 안 겹치고, 하위 건물은 제 주요 건물의 본체 + 범위 안 (GDD 4.3).</summary>
        [Test]
        public void SubBuildings_InsideParentRange()
        {
            var spots = CenterMap.Objects(Layout);
            var mains = spots.Where(s => Building(s.Id).kind == CenterBuildingKind.Main).ToList();
            var bad = new List<string>();
            for (var i = 0; i < mains.Count; i++)
                for (var j = 0; j < i; j++)
                    if (Overlaps(Box(mains[i], Size(mains[i], 0f)), Box(mains[j], Size(mains[j], 0f)))) bad.Add($"본체 겹침 {Name(mains[i])} · {Name(mains[j])}");
            foreach (var sub in spots.Where(s => Building(s.Id).kind == CenterBuildingKind.Sub))
            {
                var body = Box(sub, Size(sub, 0f));
                if (!mains.Any(m => m.Id == Building(sub.Id).parent && Holds(Box(m, Size(m, Building(m.Id).range)), body))) bad.Add($"범위 밖 {Name(sub)}");
            }
            Assert.That(bad, Is.Empty);

            static Vector2 Size(CenterMap.Spot s, float range) => new Vector2(Building(s.Id).width, Building(s.Id).depth) + Vector2.one * (range * 2f);
            static bool Holds(Rect zone, Rect body) => body.xMin >= zone.xMin - Touch && body.xMax <= zone.xMax + Touch && body.yMin >= zone.yMin - Touch && body.yMax <= zone.yMax + Touch;
        }

        [Test]
        public void Rail_ClosedLoop_AvoidsObjects_StopsOnTrack()
        {
            Assert.IsTrue(RailLoop.TryBuild(CenterMap.Track(Layout), out var loop, out var why), why);
            var points = new List<Vector3>();
            for (var s = 0f; s < loop.Length; s += 0.25f)
            {
                loop.Sample(s, out var p, out _);
                points.Add(p);
            }
            var bad = Bodies().Where(b => Hits(b.body, RailLoop.HalfWidth - Touch)).Select(b => Name(b.spot)).ToList();
            Assert.That(bad, Is.Empty, "기찻길 위의 물건");
            foreach (var stop in CenterMap.Stations(Layout)) Assert.IsTrue(Hits(RailStation.Core(stop.At), 0f), $"기찻길을 벗어난 {Name(stop)}");

            bool Hits(Rect body, float half) => points.Any(p => p.x > body.xMin - half && p.x < body.xMax + half && p.z > body.yMin - half && p.z < body.yMax + half);
        }

        /// <summary>시작 세트도 레벨 1 땅 안에서 안 겹친다.</summary>
        [Test]
        public void StartSet_InsideFirstLand_NoOverlap()
        {
            var land = CenterMap.Land(CenterMap.Cells(Database.Center.Levels.Rows[0].cells));
            var bodies = CenterMap.Start.Select(s => (s, body: Box(s, Database.Objects.Get(s.Id).body))).ToList();
            for (var i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i].body;
                Assert.IsTrue(b.xMin >= land.xMin - Touch && b.xMax <= land.xMax + Touch && b.yMin >= land.yMin - Touch && b.yMax <= land.yMax + Touch, $"땅 밖 {Name(bodies[i].s)} {b} / {land}");
                for (var j = 0; j < i; j++) Assert.IsFalse(Clash(bodies[i].s, b, bodies[j].s, bodies[j].body), $"겹침 {Name(bodies[i].s)} · {Name(bodies[j].s)}");
            }
        }

        [Test]
        public void SiteLayout_MatchesLevels()
        {
            var levels = Database.Center.Levels;
            var cells = Database.Site.Modules.Where(m => !m.separate).ToDictionary(m => new Vector2Int(m.column, m.row));
            Assert.AreEqual(100, cells.Count);
            foreach (var pair in cells) Assert.AreEqual(CenterMap.LevelOf(levels, pair.Key.y, pair.Key.x), pair.Value.stage, pair.Value.id);
            Assert.AreEqual(1, Database.Site.Modules.Count(m => m.separate && m.id == CenterMap.RoomId), "사장실 방");
        }

        /// <summary>땅이 넓어지면 가까운 벽까지의 거리를 지키고, 가운데는 가운데로 (GDD 4.2).</summary>
        [Test]
        public void Follow_KeepsDistanceToNearestWall()
        {
            var before = CenterMap.Land(CenterMap.Cells(3));
            var after = CenterMap.Land(CenterMap.Cells(5));
            Assert.AreEqual(new Vector3(after.xMin + 2f, 0f, after.yMax - 3f), CenterMap.Follow(new Vector3(before.xMin + 2f, 0f, before.yMax - 3f), before, after));
            Assert.AreEqual(new Vector3(after.center.x, 0f, after.yMin + 4f), CenterMap.Follow(new Vector3(before.center.x, 0f, before.yMin + 4f), before, after));
        }
    }
}

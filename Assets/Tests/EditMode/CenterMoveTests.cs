using System.Collections.Generic;
using System.Linq;
using APC.Core;
using APC.Data;
using APC.Site;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>땅이 넓어질 때 옮기기 (N1-2, GDD 4.2): 무작위로 놓은 센터를 1 → 4단계까지 넓혀도 겹치거나 땅 · 범위 밖으로 나가는 것이 없다.</summary>
    public sealed class CenterMoveTests
    {
        const int Layouts = 150; // 배치 수 — 하나마다 세 번 넓힌다

        static GameDatabase Database => AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");

        [Test]
        public void RandomLayouts_ExpandWithoutClash()
        {
            var database = Database;
            var rules = new CenterRules(database, new Registry<PlacedObject>());
            var rows = database.Center.Buildings.Rows.Where(r => r.kind != CenterBuildingKind.Rail && r.id != CenterMap.Castle).ToList();
            var templates = new Dictionary<(string, int), CenterMove.Item>();
            var random = new System.Random(20261228);
            var bad = new List<string>();
            int moved = 0, nudged = 0, stored = 0;
            for (var n = 0; n < Layouts; n++)
            {
                var land = CenterMap.Land(CenterMap.Cells(database.Center.Levels.Rows[0].cells));
                var items = new List<CenterMove.Item> { Make(CenterMap.Castle, 0) };
                items[0].At = items[0].To = new Vector3(land.center.x, 0f, land.center.y);
                for (var level = 1; level < database.Center.Levels.Rows.Count; level++)
                {
                    Fill(items, land, level);
                    var next = CenterMap.Land(CenterMap.Cells(database.Center.Levels.Rows[level].cells));
                    CenterMove.Plan(items, land, next);
                    foreach (var item in items)
                    {
                        moved++;
                        if (item.Stored) stored++;
                        else if (item.Parent != null && (item.To - item.At - item.Parent.To + item.Parent.At).sqrMagnitude > 0.01f) nudged++;
                    }
                    items.RemoveAll(i => i.Stored);
                    Check(items, next, $"배치 {n} · {level} → {level + 1}단계");
                    foreach (var item in items) item.At = item.To;
                    land = next;
                }
            }
            Debug.Log($"[CenterMove] 옮김 {moved} · 겹쳐서 비켜남 {nudged} · 보관함 {stored}");
            Assert.That(bad, Is.Empty);
            Assert.Less(stored, moved * 0.01f, "보관함으로 간 것이 1%를 넘음");

            CenterMove.Item Make(string id, int yaw)
            {
                if (!templates.TryGetValue((id, yaw), out var t)) templates[(id, yaw)] = t = rules.Describe(id, database.Objects.Get(id).prefab.transform, Vector3.zero, yaw);
                return new CenterMove.Item { Id = id, Body = t.Body, Solid = t.Solid, Zones = t.Zones, Range = t.Range };
            }

            // 그 단계에서 살 수 있는 것을 아무 데나 던져 보고, 규칙에 맞으면 놓는다
            void Fill(List<CenterMove.Item> items, Rect land, int level)
            {
                for (var tries = 0; tries < 150 * level; tries++)
                {
                    var row = rows[random.Next(rows.Count)];
                    if (row.level > level || row.max == 1 && items.Any(i => i.Id == row.id)) continue;
                    var definition = database.Objects.Get(row.id);
                    var item = Make(row.id, definition.mount switch { WallMount.Left => 0, WallMount.Right => 180, _ => random.Next(4) * 90 });
                    float Along(float min, float max, float low, float high) => Mathf.Round(Mathf.Lerp(min - low, max - high, (float)random.NextDouble()) * 2f) * 0.5f;
                    var x = definition.mount switch
                    {
                        WallMount.Left => land.xMin - item.Body.xMin,
                        WallMount.Right => land.xMax - item.Body.xMax,
                        _ => Along(land.xMin, land.xMax, item.Body.xMin, item.Body.xMax),
                    };
                    item.At = item.To = new Vector3(x, 0f, Along(land.yMin, land.yMax, item.Body.yMin, item.Body.yMax));
                    rules.Link(item, items);
                    if (row.kind == CenterBuildingKind.Sub && item.Parent == null || items.Any(o => CenterMove.Clash(o, item))) continue;
                    items.Add(item);
                }
                rules.Link(items);
            }

            void Check(List<CenterMove.Item> items, Rect land, string where)
            {
                for (var i = 0; i < items.Count; i++)
                {
                    var a = items[i];
                    var body = CenterMove.Move(a.Body, a.To);
                    if (!CenterMove.Holds(land, body)) bad.Add($"{where}: 땅 밖 {a.Id} {a.To}");
                    if (a.Parent != null && !CenterMove.Holds(CenterMove.Move(a.Parent.Range, a.Parent.To), body)) bad.Add($"{where}: 범위 밖 {a.Id} {a.To}");
                    for (var j = 0; j < i; j++) if (CenterMove.Clash(a, items[j])) bad.Add($"{where}: 겹침 {a.Id} {a.To} · {items[j].Id} {items[j].To}");
                }
            }
        }

        /// <summary>주요 건물은 오른쪽 벽으로, 하위 건물은 그만큼 따라가다 가운데에 남은 것과 겹침 → 가까운 빈자리, 범위 안에 자리가 없으면 보관함.</summary>
        [TestCase(18f, false)]
        [TestCase(12.5f, true)]
        public void Clash_MovesAsideOrStores(float reach, bool stored)
        {
            var before = CenterMap.Land(CenterMap.Cells(3));
            var after = CenterMap.Land(CenterMap.Cells(5));
            var middle = new Vector3(before.center.x, 0f, before.center.y);
            CenterMove.Item Item(string id, float x, float z, Rect body) => new() { Id = id, At = middle + new Vector3(x, 0f, z), Body = body, Solid = body, Range = body, Zones = new Rect[0] };
            var main = Item("main", 1f, 14f, new Rect(-6f, -6f, 12f, 12f));
            main.Range = new Rect(-reach, -12.5f, reach * 2f, 25f);
            if (stored) main.Solid = new Rect(-reach, -9f, reach * 2f, 21.5f); // 범위에 남는 것은 아래쪽 띠뿐
            var other = Item("other", 0f, 3f, new Rect(-2f, -2f, 4f, 4f));
            var sub = Item("sub", -10f, 3f, new Rect(-1.5f, -1.5f, 3f, 3f));
            sub.Parent = main;
            if (stored) other.Body = other.Solid = new Rect(-8f, -2f, 60f, 4f); // 그 띠도 막는다
            var items = new[] { main, sub, other };
            CenterMove.Plan(items, before, after);
            Assert.AreEqual(stored, sub.Stored);
            if (stored) return;
            Assert.AreNotEqual(main.To - main.At, sub.To - sub.At, "비켜나지 않음");
            Assert.LessOrEqual((sub.To - sub.At - main.To + main.At).magnitude, 4.5f, "너무 멀리 비켜남");
            foreach (var item in new[] { main, other }) Assert.IsFalse(CenterMove.Clash(sub, item));
            Assert.IsTrue(CenterMove.Holds(CenterMove.Move(main.Range, main.To), CenterMove.Move(sub.Body, sub.To)), "범위 밖");
        }

        /// <summary>사람은 가장 가까운 건물과 같이, 둘레에 없으면 가까운 벽을 따라간다.</summary>
        [Test]
        public void Shift_FollowsBuildingUnderFoot()
        {
            var before = CenterMap.Land(CenterMap.Cells(3));
            var after = CenterMap.Land(CenterMap.Cells(5));
            var building = new CenterMove.Item { Id = "x", At = new Vector3(before.xMin + 8f, 0f, before.center.y), Body = new Rect(-6f, -6f, 12f, 12f), Range = new Rect(-14f, -14f, 28f, 28f), Zones = new Rect[0] };
            CenterMove.Plan(new[] { building }, before, after);
            var right = new Vector3(before.center.x + 1f, 0f, before.center.y); // 가운데보다 오른쪽이지만 건물에서 5m
            Assert.AreEqual(right + building.To - building.At, CenterMove.Shift(right, new[] { building }, before, after));
            var far = new Vector3(before.xMax - 1f, 0f, before.yMin + 1f);
            Assert.AreEqual(new Vector3(after.xMax - 1f, 0f, after.yMin + 1f), CenterMove.Shift(far, new[] { building }, before, after));
        }
    }
}

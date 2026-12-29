using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using APC.Data;
using APC.Offline;
using APC.Rules;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>
    /// R1-3: 회귀 기준(G3 · G4 · G6)과 세이브 JSON 왕복. R5-1: 게임 데이터 형(ObjectCatalog · SiteLayout · SaveDto)은 `APC.Data` 어셈블리라 직접 참조한다 (옛 Assembly-CSharp 리플렉션).
    /// </summary>
    public sealed class RulesTests
    {
        static string Fixture(string name) => Path.Combine(Application.dataPath, "Tests", "Fixtures", name);

        // G4: 실제 ObjectCatalog 값 × Pricing 공식 = 원본에서 잰 표
        [Test]
        public void G4_PriceTable_MatchesBaseline()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ObjectCatalog>("Assets/Data/ObjectCatalog.asset");
            var defs = catalog.Objects.ToDictionary(d => d.id);
            var rows = File.ReadAllLines(Fixture("price_of.csv")).Skip(2).Select(l => l.Split(',')).ToList();
            Assert.That(defs.Count, Is.EqualTo(rows.Count), "오브젝트 종류 수");
            foreach (var f in rows)
            {
                var d = defs[f[0]];
                var price = d.price;
                var rate = d.priceRate;
                Assert.That(price, Is.EqualTo(int.Parse(f[1])), f[0] + " price");
                Assert.That(rate, Is.EqualTo(float.Parse(f[2], CultureInfo.InvariantCulture)), f[0] + " priceRate");
                for (var k = 0; k < 10; k++)
                    Assert.That(Pricing.NextPrice(price, rate, k, 0), Is.EqualTo(int.Parse(f[5 + k])), $"{f[0]} p{k + 1}");
            }
        }

        [Test]
        public void Pricing_FreeCopiesAndFlatRate()
        {
            Assert.That(Pricing.NextPrice(300, 1.35f, 1, 1), Is.EqualTo(300)); // 시작 무료 1개만 가짐 = 첫 값
            Assert.That(Pricing.NextPrice(300, 1.35f, 0, 1), Is.EqualTo(300)); // 무료보다 적게 가져도 음수 지수 없음
            Assert.That(Pricing.NextPrice(60, 1f, 9, 0), Is.EqualTo(60));      // rate 1 = 고정 값
        }

        // 달력 지출 (UI 문서 22 · 23): 날 · 종류마다 더하고, 환불은 빼되 0 밑으로 안 내려간다
        [Test]
        public void SpendLedger_AddsPerDayAndKind()
        {
            using var wallet = new Core.Wallet(100);
            var ledger = new Economy.SpendLedger();
            var day = 1;
            using var sub = wallet.Spent.Subscribe(s => ledger.Add(day, s.kind, s.amount));
            Assert.That(wallet.TrySpend(30, Core.SpendKind.Hire), Is.True);
            Assert.That(wallet.TrySpend(500, Core.SpendKind.Hire), Is.False); // 못 낸 돈은 안 적힌다
            wallet.SpendUpTo(20);
            day = 2;
            wallet.TrySpend(10, Core.SpendKind.Training);
            wallet.Refund(10, Core.SpendKind.Training);
            Assert.That(ledger.Of(1, Core.SpendKind.Hire), Is.EqualTo(30));
            Assert.That(ledger.Total(1), Is.EqualTo(50));
            Assert.That(ledger.Total(2), Is.EqualTo(0));
            wallet.Refund(30, Core.SpendKind.Hire); // 어제 쓴 돈을 오늘 돌려받아도 음수로 안 보인다
            Assert.That(ledger.Total(2), Is.EqualTo(0));
        }

        // G3: 레벨 = 번 돈 누계 표 (SiteLayout.asset)
        static readonly int[] EarnedBaseline = { 0, 4000, 8000, 17000, 27000, 40500, 57500, 81500, 108500, 145000, 187500, 242500, 306500, 387000, 474500 };

        [Test]
        public void G3_LevelTable_MatchesBaseline()
        {
            var stages = AssetDatabase.LoadAssetAtPath<SiteLayout>("Assets/Data/SiteLayout.asset").Stages;
            Assert.That(stages.Count, Is.EqualTo(EarnedBaseline.Length), "최대 레벨");
            for (var lv = 1; lv <= stages.Count; lv++)
                Assert.That(Rules.LevelTable.EarnedFor(stages, s => s.earnedRequired, lv), Is.EqualTo(EarnedBaseline[lv - 1]), "Lv." + lv);
            Assert.That(Rules.LevelTable.EarnedFor(stages, s => 1, 0), Is.EqualTo(0));
            Assert.That(Rules.LevelTable.EarnedFor(stages, s => 1, stages.Count + 1), Is.EqualTo(0));
        }

        // G6: 오프라인 공식. 원본 G6 금액(13,619 · 68,099)은 그때 알바 상태라 다시 만들 수 없어 같은 공식을 손계산 값으로 본다
        [Test]
        public void G6_OfflineFormula()
        {
            var snap = new OfflineSnapshot { mode = 0, exitUnixMs = 1_000_000, grossPerDay = 120_000, wagePerDay = 60_000, utilityPerDay = 20_000, workerCount = 5 };
            const double day = 1200, max = 5 * 3600;
            var oneHour = OfflineFormula.Calculate(snap, snap.exitUnixMs + 3_600_000, max, day); // 3일
            Assert.That(oneHour.Net, Is.EqualTo(360_000 - 180_000 - 60_000));
            var eight = OfflineFormula.Calculate(snap, snap.exitUnixMs + 8 * 3_600_000L, max, day); // 상한 5시간 = 15일
            Assert.That(eight.CountedSeconds, Is.EqualTo(max));
            Assert.That(eight.Net, Is.EqualTo(15 * 40_000));
            var rewound = OfflineFormula.Calculate(snap, snap.exitUnixMs - 60_000, max, day); // 시계를 되돌림
            Assert.That(rewound.ElapsedSeconds, Is.EqualTo(0));
            var loss = new OfflineSnapshot { grossPerDay = 10, wagePerDay = 100, utilityPerDay = 0 };
            Assert.That(OfflineFormula.Calculate(loss, 3_600_000, max, day).Net, Is.EqualTo(0)); // 최소 0원
            // 내림 · 올림: 하루 7원 × 0.5일 → 번 돈 3, 월급 4
            var half = OfflineFormula.Calculate(new OfflineSnapshot { grossPerDay = 7, wagePerDay = 7 }, 600_000, max, day);
            Assert.That(half.Gross, Is.EqualTo(3));
            Assert.That(half.Wages, Is.EqualTo(4));
        }

        [Test]
        public void WeightedPick_FollowsWeights()
        {
            var items = new[] { "A", "B", "C" };
            var w = new Dictionary<string, float> { ["A"] = 40, ["B"] = 30, ["C"] = 30 };
            Assert.That(WeightedPick.Pick(items, s => w[s], 0f), Is.EqualTo("A"));
            Assert.That(WeightedPick.Pick(items, s => w[s], 0.399f), Is.EqualTo("A"));
            Assert.That(WeightedPick.Pick(items, s => w[s], 0.4f), Is.EqualTo("B"));
            Assert.That(WeightedPick.Pick(items, s => w[s], 0.99f), Is.EqualTo("C"));
            Assert.That(WeightedPick.Pick(items, s => 0f, 0.5f), Is.EqualTo("C")); // 합 0 = 마지막
        }

        // G5 일부: 세이브 JSON 왕복 — 불러온 뒤 다시 쓰면 같은 글이 나온다 (씬 왕복은 마일스톤 끝 Play로)
        [Test]
        public void SaveJson_RoundTripIsStable()
        {
            var first = JsonUtility.ToJson(JsonUtility.FromJson<SaveDto>(File.ReadAllText(Fixture("save_final_form.json"))));
            var second = JsonUtility.ToJson(JsonUtility.FromJson<SaveDto>(first));
            Assert.That(second, Is.EqualTo(first));
            Assert.That(first, Does.Contain("\"version\":11"));
            Assert.That(JsonUtility.FromJson<SaveDto>(first).staff.Length, Is.EqualTo(39));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using APC.Rules;
using NUnit.Framework;
using Trait = APC.Rules.TraitInheritance.Trait;

namespace APC.Tests
{
    /// <summary>아이디어 계산 테스트 (IdeaProposal 3.6 · 4.4): 작업대 비율 → 처리량, 재료 섞기, 특성 물려받기.</summary>
    public sealed class IdeaRulesTests
    {
        // 신선 라인: 개봉 4초에 냉팩 4 · 냉장고 8초에 4 · 조합 3초에 1
        static readonly float[] Rates = { WorkshopMath.PerMinute(4f, 4), WorkshopMath.PerMinute(8f, 4), WorkshopMath.PerMinute(3f, 1) };

        [TestCase(1, 1, 1, 20f, 2)]
        [TestCase(1, 1, 2, 30f, 1)]
        [TestCase(1, 2, 2, 40f, 2)]
        [TestCase(1, 2, 3, 60f, 2)]
        [TestCase(0, 2, 3, 0f, 0)]
        public void Throughput_FollowsRatio(int open, int chill, int pack, float expected, int bottleneck)
        {
            Assert.That(WorkshopMath.Throughput(new[] { open, chill, pack }, Rates, out var at), Is.EqualTo(expected).Within(0.01f));
            Assert.That(at, Is.EqualTo(bottleneck));
        }

        [TestCase(0, 0, 14, WorkshopMath.Mix.Goods)]
        [TestCase(10, 4, 14, WorkshopMath.Mix.Pack)]
        [TestCase(14, 14, 14, WorkshopMath.Mix.None)]
        [TestCase(20, 2, 14, WorkshopMath.Mix.Pack)]
        [TestCase(20, 16, 14, WorkshopMath.Mix.None)]
        public void PickMix_FillsTheShortSide(int goods, int packs, int target, WorkshopMath.Mix expected)
            => Assert.That(WorkshopMath.PickMix(goods, packs, target), Is.EqualTo(expected));

        [TestCase(0, -1, 4, 0f)]   // 재료가 하나뿐: 찬 비율 그대로
        [TestCase(3, -1, 4, 0.75f)]
        [TestCase(0, 0, 8, 0f)]    // 둘 다 빔
        [TestCase(0, 8, 8, -1f)]   // 짝이 가득 기다림 = 가장 급함
        [TestCase(6, 0, 8, 1f)]    // 이것만 많음 = 더 가져올 필요 없음
        [TestCase(4, 4, 8, 0.5f)]
        public void Fullness_PrefersTheMissingPartner(int mine, int partner, int capacity, float expected)
            => Assert.That(WorkshopMath.Fullness(mine, partner, capacity), Is.EqualTo(expected).Within(0.01f));

        static TraitInheritance.Settings Settings() => new() { Pool = Enumerable.Range(1, 10).ToArray() };

        static readonly Trait[] MasterA = { new(1, 3), new(2, 2), new(3, 1) };
        static readonly Trait[] MasterB = { new(1, 2), new(4, 2), new(5, 1) };

        [Test]
        public void Teach_NeverOverflowsOrDuplicates()
        {
            var rng = new Random(7);
            for (var n = 0; n < 5000; n++)
            {
                var student = Enumerable.Range(1, 10).OrderBy(_ => rng.Next()).Take(rng.Next(4)).Select(id => new Trait(id, 1 + rng.Next(3))).ToList();
                var before = student.ToDictionary(t => t.Id, t => t.Grade);
                var gains = TraitInheritance.Teach(MasterA, MasterB, student, Settings(), rng);
                Assert.That(student.Count, Is.LessThanOrEqualTo(3));
                Assert.That(student.Select(t => t.Id).Distinct().Count(), Is.EqualTo(student.Count), "같은 특성이 두 칸");
                foreach (var old in before) Assert.That(student.First(t => t.Id == old.Key).Grade, Is.GreaterThanOrEqualTo(old.Value), "가진 특성이 사라지거나 낮아지면 안 된다");
                foreach (var gain in gains) Assert.That(gain.Trait.Grade, Is.InRange(1, 3).And.GreaterThan(gain.Before));
            }
        }

        [Test]
        public void Teach_FullStudentOnlyUpgrades()
        {
            var rng = new Random(3);
            for (var n = 0; n < 500; n++)
            {
                var student = new List<Trait> { new(1, 1), new(8, 1), new(9, 1) };
                var gains = TraitInheritance.Teach(MasterA, MasterB, student, Settings(), rng);
                Assert.That(gains, Has.Count.EqualTo(1), "빈칸이 없으면 교육자보다 낮은 '1번' 등급 올리기 하나뿐");
                Assert.That(student[0].Grade, Is.EqualTo(3));
            }
        }

        [Test]
        public void Teach_NothingToLearnGivesNothing()
        {
            var student = new List<Trait> { new(1, 3), new(8, 1), new(9, 1) };
            Assert.That(TraitInheritance.Teach(MasterA, MasterB, student, Settings(), new Random(1)), Is.Empty);
        }

        [Test]
        public void Teach_ChancesMatchTheTable()
        {
            var rng = new Random(11);
            int total = 0, gradeUps = 0, shared = 0;
            var counts = new int[4];
            const int Runs = 20000;
            for (var n = 0; n < Runs; n++)
            {
                counts[TraitInheritance.DrawCount(new[] { 0.4f, 0.3f, 0.2f, 0.1f }, rng) - 1]++;
                var student = new List<Trait>();
                foreach (var gain in TraitInheritance.Teach(new Trait[] { new(1, 1) }, new Trait[] { new(1, 1) }, student, Settings(), rng).Take(1))
                {
                    total++;
                    if (gain.Random) continue;
                    shared++;
                    if (gain.GradeUp) gradeUps++;
                }
            }
            Assert.That(counts[0] / (float)Runs, Is.EqualTo(0.4f).Within(0.02f));
            Assert.That(counts[3] / (float)Runs, Is.EqualTo(0.1f).Within(0.02f));
            Assert.That(shared / (float)total, Is.EqualTo(0.75f).Within(0.02f), "교육자 특성이 나올 확률");
            Assert.That(gradeUps / (float)shared, Is.EqualTo(0.1f).Within(0.02f), "같은 특성 → 한 등급 위");
        }

        [Test]
        public void Teach_LecturerRaisesSilverToGold()
        {
            var settings = Settings();
            settings.GoldBonus = 1f;
            var gains = TraitInheritance.Teach(new Trait[] { new(3, 1) }, null, new List<Trait>(), settings, new Random(5));
            Assert.That(gains.All(g => g.Trait.Grade >= 2));
        }
    }
}

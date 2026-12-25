using System;
using System.Collections.Generic;

namespace APC.Rules
{
    /// <summary>
    /// 특성 물려받기 계산 (IdeaProposal 4.4 보완안). 특성 · 등급은 숫자로만 다룬다 (종류 이름은 `Data.TraitConfig`).
    /// 1. 받을 개수를 뽑고 빈칸까지만 2. 칸마다 `teacherChance`로 교육자 특성, 아니면 무작위 새 특성
    /// 3. 후보 = 두 교육자 특성을 모은 것 − 이미 가진 것 (더 높은 등급이면 남김 → 그 칸이 올라감) 4. 두 교육자가 같은 특성이면 낮은 확률로 한 등급 위.
    /// </summary>
    public static class TraitInheritance
    {
        public const int MaxGrade = 3;

        /// <summary>특성 하나 (종류 · 등급 1 ~ 3).</summary>
        public readonly struct Trait
        {
            public readonly int Id;
            public readonly int Grade;

            public Trait(int id, int grade)
            {
                Id = id;
                Grade = grade;
            }

            public override string ToString() => $"{Id}/{Grade}";
        }

        /// <summary>수료증 한 줄: 무엇을 얻었나. Before가 0보다 크면 이미 있던 특성의 등급이 올랐다.</summary>
        public readonly struct Gain
        {
            public readonly Trait Trait;
            public readonly int Before;
            public readonly bool Random;  // 교육자에게 없던 새 특성
            public readonly bool GradeUp; // 두 교육자가 같은 특성 → 한 등급 위

            public Gain(Trait trait, int before, bool random, bool gradeUp)
            {
                Trait = trait;
                Before = before;
                Random = random;
                GradeUp = gradeUp;
            }
        }

        public sealed class Settings
        {
            public int Slots = 3;
            public float[] CountWeights = { 0.4f, 0.3f, 0.2f, 0.1f };
            public float TeacherChance = 0.75f;
            public float GradeUpChance = 0.1f;
            /// <summary>무작위 특성이 골드로 나올 확률.</summary>
            public float RandomGoldChance = 0.1f;
            /// <summary>명강사: 골드 미만으로 나온 특성을 골드로 올릴 확률.</summary>
            public float GoldBonus;
            /// <summary>나올 수 있는 모든 특성 번호.</summary>
            public IReadOnlyList<int> Pool = Array.Empty<int>();
        }

        /// <summary>student를 바꾸고(칸 채움 · 등급 올림) 얻은 것을 순서대로 돌려준다. 빈칸도 올릴 등급도 없으면 빈 목록.</summary>
        public static List<Gain> Teach(IReadOnlyList<Trait> teacherA, IReadOnlyList<Trait> teacherB, List<Trait> student, Settings settings, Random rng)
        {
            var gains = new List<Gain>();
            var touched = new HashSet<int>(); // 한 번 교육에서 같은 특성을 두 번 건드리지 않는다
            var draws = DrawCount(settings.CountWeights, rng);
            for (var n = 0; n < draws; n++)
            {
                var free = settings.Slots - student.Count;
                var candidates = TeacherCandidates(teacherA, teacherB, student, touched, free > 0);
                var pool = free > 0 ? RandomCandidates(settings.Pool, student, touched) : new List<int>();
                if (candidates.Count == 0 && pool.Count == 0) break;
                var fromTeacher = pool.Count == 0 || (candidates.Count > 0 && rng.NextDouble() < settings.TeacherChance);
                Trait picked;
                var gradeUp = false;
                if (fromTeacher)
                {
                    picked = candidates[rng.Next(candidates.Count)];
                    if (Find(teacherA, picked.Id) >= 0 && Find(teacherB, picked.Id) >= 0 && picked.Grade < MaxGrade && rng.NextDouble() < settings.GradeUpChance)
                    {
                        picked = new Trait(picked.Id, picked.Grade + 1);
                        gradeUp = true;
                    }
                }
                else picked = new Trait(pool[rng.Next(pool.Count)], rng.NextDouble() < settings.RandomGoldChance ? 2 : 1);
                if (picked.Grade < 2 && settings.GoldBonus > 0f && rng.NextDouble() < settings.GoldBonus) picked = new Trait(picked.Id, 2);

                touched.Add(picked.Id);
                var own = Find(student, picked.Id);
                var before = own >= 0 ? student[own].Grade : 0;
                if (own >= 0) student[own] = picked;
                else student.Add(picked);
                gains.Add(new Gain(picked, before, !fromTeacher, gradeUp));
            }
            return gains;
        }

        /// <summary>받을 개수 1 ~ n (가중치 비율).</summary>
        public static int DrawCount(IReadOnlyList<float> weights, Random rng)
        {
            var total = 0f;
            for (var i = 0; i < weights.Count; i++) total += weights[i];
            var roll = rng.NextDouble() * total;
            for (var i = 0; i < weights.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0d) return i + 1;
            }
            return Math.Max(1, weights.Count);
        }

        // 두 교육자 특성을 모아(같으면 높은 등급) 교육생이 가진 것을 뺀다 — 더 높은 등급이면 남긴다. 빈칸이 없으면 등급 올리기만
        static List<Trait> TeacherCandidates(IReadOnlyList<Trait> a, IReadOnlyList<Trait> b, List<Trait> student, HashSet<int> touched, bool hasSlot)
        {
            var result = new List<Trait>();
            Collect(a);
            Collect(b);
            return result;

            void Collect(IReadOnlyList<Trait> teacher)
            {
                if (teacher == null) return;
                foreach (var trait in teacher)
                {
                    if (touched.Contains(trait.Id)) continue;
                    var own = Find(student, trait.Id);
                    if (own >= 0 ? student[own].Grade >= trait.Grade : !hasSlot) continue;
                    var seen = Find(result, trait.Id);
                    if (seen < 0) result.Add(trait);
                    else if (result[seen].Grade < trait.Grade) result[seen] = trait;
                }
            }
        }

        static List<int> RandomCandidates(IReadOnlyList<int> pool, List<Trait> student, HashSet<int> touched)
        {
            var result = new List<int>();
            foreach (var id in pool) if (!touched.Contains(id) && Find(student, id) < 0) result.Add(id);
            return result;
        }

        static int Find(IReadOnlyList<Trait> traits, int id)
        {
            if (traits == null) return -1;
            for (var i = 0; i < traits.Count; i++) if (traits[i].Id == id) return i;
            return -1;
        }
    }
}

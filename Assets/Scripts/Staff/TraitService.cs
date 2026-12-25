using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Rules;
using R3;
using UnityEngine;
using VContainer.Unity;
using Random = UnityEngine.Random;

namespace APC.Staff
{
    /// <summary>수료증 한 장: 누가 무엇을 얻었나 (화면이 뒤집어 공개).</summary>
    public sealed class TrainingCertificate
    {
        public StaffWorker Student;
        public string Title;
        public string Teachers;
        public readonly List<(TraitSlot slot, TraitGrade before, bool random, bool gradeUp)> Gains = new();
    }

    /// <summary>
    /// 알바 특성 · 교육 (IdeaProposal 4장) — 씬 서비스, 시연 씬에만 (다른 씬은 null).
    /// 고용 후보의 성격 · 특성 뽑기, 교육 시작 · 진행 · 결과(계산 = `Rules.TraitInheritance`), 특성 잊기, 사수 따라다니기, 도망 직전 붙잡기.
    /// </summary>
    public sealed class TraitService : ITickable, IDisposable
    {
        const float GatherLimit = 40f; // 자리에 다 못 모여도 이만큼(초) 지나면 온 사람끼리 시작 `임시`

        readonly GameDatabase database;
        readonly Registry<TrainingRoom> rooms;
        readonly Wallet wallet;
        readonly GrowthPerks perks;
        readonly Toasts toasts;
        readonly System.Random rng = new();
        readonly Subject<Unit> changed = new();

        public TraitService(GameDatabase database, Registry<TrainingRoom> rooms, Wallet wallet, GrowthPerks perks, Toasts toasts)
        {
            this.database = database;
            this.rooms = rooms;
            this.wallet = wallet;
            this.perks = perks;
            this.toasts = toasts;
        }

        public TraitConfig Config => database.Traits;
        public Registry<TrainingRoom> Rooms => rooms;

        /// <summary>아직 안 뒤집은 수료증 (먼저 끝난 것부터).</summary>
        public Queue<TrainingCertificate> Certificates { get; } = new();

        /// <summary>도망 직전인 특성 알바 (붙잡을 기회 — 화면이 버튼을 띄움). 없으면 null.</summary>
        public StaffWorker Leaving { get; private set; }

        /// <summary>교육 시작 · 끝, 특성 변화, 도망 경고.</summary>
        public Observable<Unit> Changed => changed;

        /// <summary>지금까지 끝낸 교육 수 (교육생 기준).</summary>
        public int Taught { get; private set; }

        public void Dispose() => changed.Dispose();

        // ── 고용 후보 ─────────────────────────────

        /// <summary>성격 하나를 뽑아 능력치에 넣는다.</summary>
        public StaffStats WithPersonality(StaffStats stats)
        {
            var all = Config.Personalities;
            if (all.Count > 0) stats.personalities = new[] { all[Random.Range(0, all.Count)].id };
            return stats;
        }

        /// <summary>후보 특성: 가끔 1개, 실버까지만 — 골드부터는 교육으로만 (문제 7).</summary>
        public List<TraitSlot> RollHireTraits()
        {
            var result = new List<TraitSlot>();
            if (Random.value < Config.HireTraitChance) result.Add(new TraitSlot(Config.Traits[Random.Range(0, Config.Traits.Count)].id, TraitGrade.Silver));
            return result;
        }

        // ── 교육 ─────────────────────────────

        public float TrainSeconds => Config.TrainSeconds * (perks != null ? perks.TrainingScale : 1f);

        /// <summary>교육에 낄 수 있는가: 맵에 나와 있고 다른 교육 · 따라다니기 중이 아니다.</summary>
        public static bool Available(StaffWorker worker)
            => worker != null && !worker.Fired && !worker.OffDuty && worker.isActiveAndEnabled && worker.training == null && worker.mentor == null;

        public TrainingRoom FreeRoom()
        {
            foreach (var room in rooms) if (room.Session == null) return room;
            return null;
        }

        /// <summary>교육을 시작한다. 안 되면 이유를 돌려준다 (null = 시작함).</summary>
        public string TryStart(TrainingRoom room, IReadOnlyList<StaffWorker> teachers, IReadOnlyList<StaffWorker> students)
        {
            if (room == null) return "교육 시설이 없어요";
            if (room.Session != null) return "이미 교육 중이에요";
            if (teachers.Count != room.TeacherCount) return $"교육자를 {room.TeacherCount}명 골라 주세요";
            if (students.Count == 0) return "교육생을 골라 주세요";
            if (students.Count > room.StudentCount) return $"교육생은 {room.StudentCount}명까지예요";
            var any = false;
            foreach (var teacher in teachers)
            {
                if (!Available(teacher)) return $"{teacher.DisplayName}은 지금 올 수 없어요";
                any |= teacher.Traits.Slots.Count > 0;
            }
            if (!any) return "특성이 있는 교육자가 한 명은 필요해요";
            foreach (var student in students) if (!Available(student)) return $"{student.DisplayName}은 지금 올 수 없어요";
            if (!wallet.TrySpend(Config.TrainPrice * students.Count)) return "돈이 모자라요";

            var session = new TrainingSession(room) { Seconds = TrainSeconds, StartedAt = Time.time };
            session.Teachers.AddRange(teachers);
            session.Students.AddRange(students);
            room.Session = session;
            foreach (var worker in session.Everyone())
            {
                worker.training = session;
                worker.Replan();
            }
            changed.OnNext(Unit.Default);
            return null;
        }

        public void Tick()
        {
            foreach (var room in rooms) TickRoom(room);
            if (Leaving != null && (Leaving.Fired || !Leaving.isActiveAndEnabled || Leaving.Stress.RunawayRemaining < 0f)) ClearLeaving();
        }

        void TickRoom(TrainingRoom room)
        {
            var session = room.Session;
            if (session == null) { room.Show("교육장", 0f); return; }
            session.Teachers.RemoveAll(Gone);
            session.Students.RemoveAll(Gone);
            if (session.Teachers.Count == 0 || session.Students.Count == 0) // 해고 · 도망으로 비었다
            {
                Close(session);
                return;
            }
            var seated = 0;
            var all = 0;
            foreach (var worker in session.Everyone())
            {
                all++;
                if (worker.state == StaffState.Training) seated++;
            }
            if (session.Elapsed <= 0f && seated < all && Time.time - session.StartedAt < GatherLimit)
            {
                room.Show($"모이는 중 {seated}/{all}", 0f);
                return;
            }
            session.Elapsed += Time.deltaTime;
            room.Show($"교육 중 {Mathf.CeilToInt(session.Seconds - session.Elapsed)}초", session.Progress);
            if (session.Elapsed >= session.Seconds) Finish(session);
        }

        static bool Gone(StaffWorker worker) => worker == null || worker.Fired;

        void Close(TrainingSession session)
        {
            session.Room.Session = null;
            foreach (var worker in session.Everyone())
            {
                if (worker == null) continue;
                worker.training = null;
                TrainingTripState.Sit(worker, false);
                worker.Replan();
            }
            changed.OnNext(Unit.Default);
        }

        void Finish(TrainingSession session)
        {
            var a = ToRules(session.Teachers[0]);
            var b = session.Teachers.Count > 1 ? ToRules(session.Teachers[1]) : null;
            var settings = Settings();
            var names = "";
            foreach (var teacher in session.Teachers)
            {
                settings.GoldBonus += teacher.Traits.LectureBonus;
                names += (names.Length > 0 ? " · " : "") + teacher.DisplayName;
            }
            foreach (var student in session.Students)
            {
                var traits = ToRules(student);
                var gains = TraitInheritance.Teach(a, b, traits, settings, rng);
                Award(student, traits, gains, "수료증", names);
            }
            Close(session);
        }

        TraitInheritance.Settings Settings()
        {
            var pool = new List<int>();
            foreach (var trait in Config.Traits) pool.Add((int)trait.id);
            return new TraitInheritance.Settings
            {
                Slots = TraitConfig.Slots,
                CountWeights = Config.CountWeights,
                TeacherChance = Config.TeacherChance,
                GradeUpChance = Config.GradeUpChance,
                RandomGoldChance = Config.RandomGoldChance,
                Pool = pool,
            };
        }

        static List<TraitInheritance.Trait> ToRules(StaffWorker worker)
        {
            var list = new List<TraitInheritance.Trait>();
            foreach (var slot in worker.Traits.Slots) list.Add(new TraitInheritance.Trait((int)slot.Id, (int)slot.Grade));
            return list;
        }

        void Award(StaffWorker student, List<TraitInheritance.Trait> traits, List<TraitInheritance.Gain> gains, string title, string teachers)
        {
            var slots = new List<TraitSlot>();
            foreach (var trait in traits) slots.Add(new TraitSlot((TraitId)trait.Id, (TraitGrade)trait.Grade));
            student.Traits.Set(slots);
            var certificate = new TrainingCertificate { Student = student, Title = title, Teachers = teachers };
            foreach (var gain in gains) certificate.Gains.Add((new TraitSlot((TraitId)gain.Trait.Id, (TraitGrade)gain.Trait.Grade), (TraitGrade)gain.Before, gain.Random, gain.GradeUp));
            Certificates.Enqueue(certificate);
            Taught++;
            changed.OnNext(Unit.Default);
        }

        // ── 특성 잊기 ─────────────────────────────

        public int ForgetPrice(StaffWorker worker, TraitId id) => Config.ForgetPrice(worker.Traits.Grade(id));

        public bool TryForget(StaffWorker worker, TraitId id)
        {
            if (worker == null || worker.Traits.Grade(id) == 0 || !wallet.TrySpend(ForgetPrice(worker, id))) return false;
            worker.Traits.Forget(id);
            changed.OnNext(Unit.Default);
            return true;
        }

        // ── 사수 따라다니기 (4.5) ─────────────────────────────

        /// <summary>신입이 사수 뒤를 따라다니며 배운다. 안 되면 이유 (null = 시작함).</summary>
        public string TryShadow(StaffWorker student, StaffWorker mentor)
        {
            if (student == mentor) return "자기를 따라다닐 수는 없어요";
            if (!Available(student)) return $"{student.DisplayName}은 지금 할 수 없어요";
            if (mentor == null || mentor.Fired || mentor.OffDuty || mentor.training != null || mentor.mentor != null) return "사수가 지금 일하고 있지 않아요";
            if (!Learnable(student, mentor)) return "이 사수에게 새로 배울 특성이 없어요";
            student.mentor = mentor;
            student.shadowTime = 0f;
            student.Replan();
            changed.OnNext(Unit.Default);
            return null;
        }

        /// <summary>지금 이 사수를 따라다니며 배울 것이 있나 (화면 단추).</summary>
        public bool CanShadow(StaffWorker student, StaffWorker mentor) => student != mentor && Available(student) && Available(mentor) && Learnable(student, mentor);

        static bool Learnable(StaffWorker student, StaffWorker mentor)
        {
            if (student.Traits.FreeSlots <= 0) return false;
            foreach (var slot in mentor.Traits.Slots) if (student.Traits.Grade(slot.Id) == 0) return true;
            return false;
        }

        /// <summary>다 따라다녔다: 사수 특성 하나를 실버로 (등급은 못 물려받는다 — 교육 시설과 다른 점).</summary>
        internal void FinishShadow(StaffWorker student)
        {
            var mentor = student.mentor;
            student.mentor = null;
            if (mentor == null || !Learnable(student, mentor)) return;
            var options = new List<TraitId>();
            foreach (var slot in mentor.Traits.Slots) if (student.Traits.Grade(slot.Id) == 0) options.Add(slot.Id);
            var picked = new TraitInheritance.Trait((int)options[Random.Range(0, options.Count)], (int)TraitGrade.Silver);
            var traits = ToRules(student);
            traits.Add(picked);
            Award(student, traits, new List<TraitInheritance.Gain> { new(picked, 0, false, false) }, "따라 배우기", mentor.DisplayName);
        }

        internal void CancelShadow(StaffWorker student)
        {
            student.mentor = null;
            changed.OnNext(Unit.Default);
        }

        // ── 도망 직전 붙잡기 (문제 8) ─────────────────────────────

        /// <summary>특성이 있는 알바가 못 쉬어 도망가려 한다 (RestQueueState). 알바마다 한 번만.</summary>
        internal void WarnLeaving(StaffWorker worker)
        {
            if (Leaving != null || worker.Traits.Held || worker.Traits.Slots.Count == 0) return;
            Leaving = worker;
            toasts.Show(ToastKind.Runaway, $"{worker.DisplayName}이 그만두려고 해요! 붙잡을 수 있어요", worker.transform.position, $"{worker.Number}번");
            changed.OnNext(Unit.Default);
        }

        /// <summary>일급이 밀려 도망가려는 특성 알바: 한 번은 참는다 (true). 그 뒤로는 보통 알바와 같다.</summary>
        internal bool Excuse(StaffWorker worker)
        {
            if (worker.Traits.Held || worker.Traits.Slots.Count == 0) return false;
            worker.Traits.Held = true;
            toasts.Show(ToastKind.Unpaid, $"{worker.DisplayName}이 이번만 참는대요. 일급을 챙겨 주세요", null, $"{worker.Number}번");
            return true;
        }

        /// <summary>[붙잡기]: 돈을 내고 스트레스를 덜어 준다. 이 알바는 다음엔 못 붙잡는다.</summary>
        public bool TryHold()
        {
            var worker = Leaving;
            if (worker == null || !wallet.TrySpend(Config.HoldPrice)) return false;
            worker.Traits.Held = true;
            worker.Stress.Recover(worker.Stress.Max * 0.7f);
            worker.Stress.ClearBlocked();
            worker.Replan();
            ClearLeaving();
            return true;
        }

        void ClearLeaving()
        {
            Leaving = null;
            changed.OnNext(Unit.Default);
        }
    }
}

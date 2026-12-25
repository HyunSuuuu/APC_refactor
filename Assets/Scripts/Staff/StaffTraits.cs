using System.Collections.Generic;
using APC.Data;
using APC.Logistics;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>배운 특성 하나 (종류 · 등급).</summary>
    public readonly struct TraitSlot
    {
        public readonly TraitId Id;
        public readonly TraitGrade Grade;

        public TraitSlot(TraitId id, TraitGrade grade)
        {
            Id = id;
            Grade = grade;
        }
    }

    /// <summary>
    /// 알바 1명의 타고난 성격 1칸 + 배우는 특성 3칸 (IdeaProposal 4.4). 효과는 여기서 숫자로만 내고, 쓰는 곳(이동 · 적재 · 스트레스 · 일급 · 작업대 · 수리)이 읽는다.
    /// `GameDatabase.Traits`가 비어 있는 씬에서는 모두 0 · 1배 — 옛 규칙 그대로.
    /// </summary>
    public sealed class StaffTraits
    {
        const float CheckInterval = 0.5f; // 조건 특성을 다시 보는 간격 (초)

        readonly StaffWorker owner;
        readonly List<TraitSlot> slots = new();
        float checkTimer;
        float conditionWalk; // 켜진 조건 특성의 이동 배율 합
        int shownPart = -1;
        TraitBadge badge;

        internal StaffTraits(StaffWorker owner) => this.owner = owner;

        TraitConfig Config => owner.database != null ? owner.database.Traits : null;

        public IReadOnlyList<TraitSlot> Slots => slots;
        public int FreeSlots => TraitConfig.Slots - slots.Count;

        /// <summary>교육으로 더 좋아질 수 있나 — 빈칸이 있거나 플래티넘이 아닌 특성이 있다.</summary>
        public bool CanImprove => FreeSlots > 0 || slots.Exists(s => s.Grade < TraitGrade.Platinum);

        public PersonalityDefinition Personality { get; private set; }

        /// <summary>도망 직전에 한 번 붙잡았다 — 다음엔 못 붙잡는다.</summary>
        public bool Held { get; internal set; }

        /// <summary>지금 켜져 있는 조건 특성 (머리 위 표시). 없으면 null.</summary>
        public TraitDefinition Active { get; private set; }

        /// <summary>특성이 바뀔 때마다 +1 (화면이 다시 그림).</summary>
        public int Version { get; private set; }

        internal void SetPersonality(Personality[] personalities)
        {
            Personality = Config != null && personalities is { Length: > 0 } ? Config.Get(personalities[0]) : null;
            Changed();
        }

        /// <summary>특성을 통째로 바꾼다 (고용 · 교육 결과 · 시연 배치). 빈칸 수까지만.</summary>
        public void Set(IReadOnlyList<TraitSlot> value)
        {
            slots.Clear();
            if (Config != null && value != null)
                for (var i = 0; i < value.Count && slots.Count < TraitConfig.Slots; i++)
                    if (Config.Get(value[i].Id) != null && Grade(value[i].Id) == 0) slots.Add(value[i]);
            Changed();
        }

        public bool Forget(TraitId id)
        {
            var removed = slots.RemoveAll(s => s.Id == id) > 0;
            if (removed) Changed();
            return removed;
        }

        /// <summary>그 특성의 등급 (없으면 0).</summary>
        public TraitGrade Grade(TraitId id)
        {
            foreach (var slot in slots) if (slot.Id == id) return slot.Grade;
            return 0;
        }

        /// <summary>화면용 한 줄: 성격 · 특성(등급). 고용 후보는 늘 실버라 등급을 뺀다. 기능이 없는 씬은 빈 글자.</summary>
        public static string Summarize(TraitConfig config, StaffStats stats, IReadOnlyList<TraitSlot> slots, bool grades = true)
        {
            if (config == null) return "";
            var text = stats.personalities is { Length: > 0 } && config.Get(stats.personalities[0]) is { } personality ? personality.displayName : "";
            foreach (var slot in slots)
                if (config.Get(slot.Id) is { } trait) text += $"{(text.Length > 0 ? " · " : "")}{trait.displayName}{(grades ? $"({TraitConfig.GradeName(slot.Grade)})" : "")}";
            return text;
        }

        float Value(TraitId id) => Grade(id) is var grade and > 0 ? Config.Get(id).Value(grade) : 0f;

        void Changed()
        {
            Version++;
            checkTimer = 0f;
            owner.ApplyTraits();
        }

        // ── 효과 ─────────────────────────────

        /// <summary>이동 단계에 더하는 수 (성격 — 성급함 · 야행성).</summary>
        internal int MoveSteps
        {
            get
            {
                if (Personality == null) return 0;
                var part = owner.partService != null ? owner.partService.Part.CurrentValue : 0;
                return Personality.moveSteps + (part == StaffDuty.Parts ? Personality.nightSteps : part > 0 ? Personality.daySteps : 0);
            }
        }

        /// <summary>이동 배율 = 1 + 빠른 발 + 켜진 조건 특성.</summary>
        internal float WalkScale => 1f + Value(TraitId.SwiftFoot) * 0.01f + conditionWalk;

        internal int CarryBonus => (int)Value(TraitId.Muscle);
        internal float StressMaxBonus => Value(TraitId.IronMental) + (Personality != null ? Personality.stressMax : 0f);

        /// <summary>이번 일로 스트레스가 안 오르나 (무념무상).</summary>
        internal bool RollNoStress() => Value(TraitId.Mindless) is var chance and > 0f && Random.value * 100f < chance;

        /// <summary>개봉 · 조합 속도 배율 (신선 담당).</summary>
        internal float StationSpeed => 1f + Value(TraitId.FreshHand) * 0.01f;

        /// <summary>싣고 내리는 속도 배율 (빠른 손).</summary>
        internal float HandScale => 1f + Value(TraitId.QuickHands) * 0.01f;

        /// <summary>이번 조합에서 하나 더 나오나 (덤 장인).</summary>
        internal bool RollExtra() => Value(TraitId.Extra) is var chance and > 0f && Random.value * 100f < chance;

        /// <summary>직접 수리 시간 (뚝딱이). 없으면 기본값 그대로.</summary>
        public float RepairSeconds(float normal) => Value(TraitId.Handy) is var seconds and > 0f ? Mathf.Min(normal, seconds) : normal;

        /// <summary>가르칠 때 골드 이상으로 올릴 확률에 더함 (명강사, 0 ~ 1).</summary>
        internal float LectureBonus => Value(TraitId.Lecturer) * 0.01f;

        /// <summary>정확도(%)에 더함 — 기계치는 지게차 · 분류에서 더 낮다.</summary>
        internal int AccuracyBonus => Personality == null ? 0 : Personality.accuracy + (owner.riding || owner.Role == StaffRole.Scan ? Personality.machineAccuracy : 0);

        internal float TheftChance => Personality != null ? Personality.theftChance : 0f;

        /// <summary>특성 점수만큼 일급이 오른다 (좋은 알바만 모으는 부담), 짠돌이 · 성격은 비율로.</summary>
        public int ApplyWage(int wage)
        {
            if (Config == null) return wage;
            foreach (var slot in slots) wage += Config.WageFor(slot.Grade);
            return Mathf.Max(0, Mathf.RoundToInt(wage * (1f - Value(TraitId.Thrifty) * 0.01f + (Personality != null ? Personality.wageRate : 0f))));
        }

        // ── 조건 특성 ─────────────────────────────

        internal void Tick(float deltaTime)
        {
            if (Config == null) return;
            var part = owner.partService != null ? owner.partService.Part.CurrentValue : 0;
            checkTimer -= deltaTime;
            if (checkTimer > 0f && part == shownPart) return;
            checkTimer = CheckInterval;
            var before = conditionWalk;
            conditionWalk = 0f;
            Active = null;
            foreach (var slot in slots)
            {
                var trait = Config.Get(slot.Id);
                if (slot.Id == TraitId.Guide && !owner.Carrying) conditionWalk += trait.Value(slot.Grade) * 0.01f; // 오갈 때마다 바뀌어 머리 위에는 안 띄운다
                if (trait == null || !trait.conditional || !IsOn(trait)) continue;
                Active = trait;
                if (slot.Id is TraitId.LastSpurt or TraitId.Alert) conditionWalk += trait.Value(slot.Grade) * 0.01f;
            }
            if (!Mathf.Approximately(before, conditionWalk) || part != shownPart) owner.ApplyTraits();
            shownPart = part;
            if (Active != null && badge == null) badge = TraitBadge.Attach(owner);
            if (badge != null) badge.Show(Active, Active != null ? Config.GradeColor(Grade(Active.id)) : default);
        }

        bool IsOn(TraitDefinition trait)
        {
            switch (trait.id)
            {
                case TraitId.LastSpurt: // 정차한 상차 트럭이 거의 참
                    foreach (var order in owner.orderService.Orders)
                    {
                        if (order.State.CurrentValue != Orders.OrderState.Docked) continue;
                        int loaded = 0, total = 0;
                        foreach (var line in order.Lines) { loaded += line.Loaded; total += line.Quantity; }
                        if (total > 0 && loaded < total && loaded >= total * trait.threshold) return true;
                    }
                    return false;
                case TraitId.Alert: // 하차 팔레트(성 맵 = 분류기 투입구)가 넘치기 직전 — 용량 기준(넘침 한도 1.5배 기준이면 그 전에 터져 거의 안 켜진다)
                    foreach (var storage in owner.sharedStorages)
                        if (storage.Kind == (owner.ByCannon ? StorageKind.Scan : StorageKind.Pallet) && storage.Capacity > 0 && storage.Stored >= storage.Capacity * trait.threshold) return true;
                    return false;
                case TraitId.FreshHand:
                case TraitId.Extra:
                    return owner.job.Scanning && owner.job.ScanStation is Workshop.StationInputZone && owner.State == StaffWorker.Phase.Working;
                case TraitId.Lecturer:
                    return owner.training != null && owner.training.IsTeacher(owner);
                case TraitId.Handy:
                    return owner.job.Repairing && owner.State == StaffWorker.Phase.Working;
                default:
                    return false;
            }
        }
    }
}

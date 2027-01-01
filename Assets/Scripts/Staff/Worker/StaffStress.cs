using APC.Site;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바 스트레스 (GDD 10.5, R6-1 나눔). 한 번 옮기기마다 오르고, 분류 알바는 분류기에 넣은 상자 수로 오른다. 놀이터가 있으면 덜 오른다.
    /// 소파에서 쉬면 준다. 가득 찼는데 쉴 자리가 없으면 느리게 일한다 (`StaffWorker.Tired`).
    /// </summary>
    public sealed class StaffStress
    {
        readonly StaffWorker owner;
        float value;
        int sortedBoxes; // 분류한 상자 수 (n개마다 +1, M50-7)

        internal StaffStress(StaffWorker owner) => this.owner = owner;

        /// <summary>지금 스트레스.</summary>
        public float Value => value;

        /// <summary>스트레스 최대치 = 스탯 (옛 저장 0이면 100).</summary>
        public float Max => owner.database.Staff.GetStressMax(owner.Stats.stressMax); // 단계 1 ~ 5 → 60 ~ 100 (M46-9)

        /// <summary>가득 차서 쉬어야 한다.</summary>
        public bool Full => value >= Max;

        /// <summary>스트레스를 올린다 (옮기기 · 분류 일에서만 — 기다리기 · 걷기 0).</summary>
        internal void Add(float amount)
        {
            if (owner.Fired || owner.rules == null || amount <= 0f) return;
            if (owner.placedObjects.CountPlaced(CenterMap.Playground) > 0) amount *= 1f - owner.database.Center.PlaygroundRelief;
            value = Mathf.Min(Max, value + amount);
        }

        /// <summary>분류(스캔) 자리가 상자를 끝냈다 (`Interactor.Worked`). 분류 중일 때만 센다.</summary>
        internal void OnSorted(int boxes)
        {
            if (owner.job.Scanning) Sorted(boxes);
        }

        /// <summary>한 번 옮기기를 끝냈거나(empty) 상자를 내려놓았다 (M50-7). 분류 알바는 넣은 상자 수로 센다.</summary>
        internal void OnDropped(int boxes, bool empty)
        {
            if (owner.Role == APC.Data.StaffRole.Scan) Sorted(boxes);
            else if (empty) Add(owner.rules.StressPerTrip);
        }

        void Sorted(int boxes)
        {
            var rules = owner.rules;
            if (rules == null) return;
            sortedBoxes += boxes;
            var per = Mathf.Max(1, rules.SortsPerStress);
            Add(sortedBoxes / per * rules.StressPerSort);
            sortedBoxes %= per;
        }

        internal void Recover(float amount) => value = Mathf.Max(0f, value - amount);

        internal void Restore(float saved) => value = Mathf.Clamp(saved, 0f, Max);
    }
}

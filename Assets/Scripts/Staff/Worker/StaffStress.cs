using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바 스트레스 (M27 · M50-7 · M50-10, R6-1 나눔). 한 번 옮기기 · 분류 n개 · 지게차 한 번마다 오르고(휴게실이 있을 때만), 휴게실에서 준다. 출근하면 0.
    /// 쉬어야 하는데 못 쉰(휴게실 앞에서 기다린) 시간도 여기서 잰다 — `RestRunawaySeconds` 지나면 도망.
    /// </summary>
    public sealed class StaffStress
    {
        readonly StaffWorker owner;
        float value;
        float blockedSince = -1f; // 쓰레기 가득 · 소파 자리가 다 차 못 쉬기 시작한 시각 (M50-10 · M53-3, −1 = 아님)
        int sortedBoxes; // 분류한 상자 수 (n개마다 +1, M50-7)

        internal StaffStress(StaffWorker owner) => this.owner = owner;

        /// <summary>지금 스트레스.</summary>
        public float Value => value;

        /// <summary>스트레스 최대치 = 스탯 (옛 저장 0이면 100).</summary>
        public float Max => Mathf.Max(10f, owner.database.Staff.GetStressMax(owner.Stats.stressMax) + owner.Traits.StressMaxBonus); // 단계 1 ~ 5 → 60 ~ 100 (M46-9)

        /// <summary>가득 차서 쉬어야 한다.</summary>
        public bool Full => value >= Max;

        /// <summary>휴게실을 못 써 도망가기까지 남은 초 (M50-10). 아니면 −1.</summary>
        public float RunawayRemaining => blockedSince < 0f || owner.rules == null ? -1f : Mathf.Max(0f, owner.rules.RestRunawaySeconds - (Time.time - blockedSince));

        /// <summary>스트레스를 올린다 (M50-7: 옮기기 · 분류 · 지게차 일에서만 — 기다리기 · 걷기 0). 휴게실이 없으면 오르지 않는다.</summary>
        internal void Add(float amount)
        {
            if (owner.Fired || owner.rules == null || amount <= 0f || !RestArea.AnyOpen(owner.restAreas, owner.restSeats) || owner.fullMap != null) return; // 전체 맵은 스트레스 없음 (원본 R14)
            if (owner.Traits.RollNoStress()) return; // 무념무상
            if (owner.perks != null) amount *= owner.perks.StressScale;
            value = Mathf.Min(Max, value + amount);
        }

        /// <summary>분류(스캔) 자리가 상자를 끝냈다 (`Interactor.Worked`). 분류 중일 때만 센다.</summary>
        internal void OnSorted(int boxes)
        {
            var rules = owner.rules;
            if (!owner.job.Scanning || rules == null) return;
            sortedBoxes += boxes;
            var per = Mathf.Max(1, rules.SortsPerStress);
            Add(sortedBoxes / per * rules.StressPerSort);
            sortedBoxes %= per;
        }

        internal void Recover(float amount) => value = Mathf.Max(0f, value - amount);

        internal void Restore(float saved) => value = Mathf.Clamp(saved, 0f, Max);

        /// <summary>출근: 스트레스 · 못 쉰 시간 · 분류 수 0 (M50-7 · M50-10).</summary>
        internal void ResetForShift()
        {
            value = 0f;
            blockedSince = -1f;
            sortedBoxes = 0;
        }

        /// <summary>못 쉬기 시작 (이미 셈 중이면 그대로).</summary>
        internal void MarkBlocked()
        {
            if (blockedSince < 0f) blockedSince = Time.time;
        }

        internal void ClearBlocked() => blockedSince = -1f;
    }
}

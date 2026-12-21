using APC.Data;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바 1명의 근무 칸 (R6-1, 옛 StaffWorker 필드): 파트별 직무 · 지게차 열쇠 · 시급 · 일급 비율 · 밀린 일급.
    /// 몸(이동 · 작업)과 상관없는 명부 데이터라 StaffService · 명부 UI · 세이브가 이것만 본다.
    /// </summary>
    public sealed class StaffDuty
    {
        /// <summary>파트 수: 1 오전 · 2 오후 · 3 새벽.</summary>
        public const int Parts = 3;

        /// <summary>
        /// 파트별 직무 (M37, 사용자 2026-12-03): [0] 오전 · [1] 오후 · [2] 새벽. null = 그 파트엔 일 안 함(퇴근).
        /// 셋 다 null = 보관함(대기실, 인사실 근처에서 대기). 지금 직무(`Role`)는 StaffService가 파트가 바뀔 때 이 칸에서 정한다.
        /// </summary>
        readonly StaffRole?[] partRoles = { null, null, null };

        // 지게차 열쇠 (M50-1, 알바 기획서 v1.7 4.4): 보관 · 상차 알바에게만, 직무는 그대로. 비트 0 오전 · 1 오후 · 2 새벽
        int keyParts;

        /// <summary>이번 파트에 낼 시급 비율. 고용한 파트는 고용 때 남은 시간 비율, 파트가 끝나면 1.</summary>
        public float PartShare { get; internal set; } = 1f;

        /// <summary>오늘 일했으면 1, 아니면 0 (M50-3 — 알바 1명 = 파트 1개, 일급 하루 1번. 옛: 근무한 파트 수). 알바비 = 일급 × 이 값, 영수증 뒤 0.</summary>
        public float DayShare { get; internal set; }

        /// <summary>오늘 이미 일했다 (출근한 적 있음).</summary>
        public bool WorkedToday => DayShare > 0f;

        /// <summary>오늘 이미 일한 뒤 남은 파트 칸에 놓임 → 내일부터 출근 (M50-3). 영수증 뒤 꺼짐.</summary>
        public bool StartsTomorrow { get; internal set; }

        /// <summary>밀린 일급 (M50-11): 정산 때 못 받은 `밀린 + 오늘` 전부. 다음 정산에서 먼저 낸다. 옛 미납 스트레스(M44-2)는 삭제.</summary>
        public int UnpaidWage { get; internal set; }

        /// <summary>일급을 못 받은 날 수 (연속, 다 받으면 0). 출근 때 1일 = 확률, `UnpaidRunawayDays`일 = 도망.</summary>
        public int UnpaidDays { get; internal set; }

        /// <summary>출근할 때 밀린 일급으로 도망가는가 (M50-11). 부르는 쪽이 `Quit`.</summary>
        internal bool RollUnpaidRunaway(StaffRules rules)
            => UnpaidDays > 0 && rules != null && (UnpaidDays >= rules.UnpaidRunawayDays || Random.value < rules.UnpaidRunawayChance);

        /// <summary>그 파트(1~3)의 직무. 파트 0(사무실 전)이면 첫 칸의 직무.</summary>
        public StaffRole? GetRoleForPart(int part)
        {
            if (part >= 1 && part <= Parts) return partRoles[part - 1];
            foreach (var r in partRoles) if (r != null) return r;
            return null;
        }

        internal void SetRoleForPart(int part, StaffRole? role)
        {
            if (part < 1 || part > Parts) return;
            partRoles[part - 1] = role == StaffRole.Idle ? null : role;
            if (!CanHoldKey(partRoles[part - 1])) SetKeyForPart(part, false); // 하차 · 분류 · 대기로 옮기면 열쇠 반납 (M50-1)
        }

        /// <summary>열쇠를 받을 수 있는 직무 = 보관(Sort) · 상차(Pick).</summary>
        public static bool CanHoldKey(StaffRole? role) => role is StaffRole.Sort or StaffRole.Pick;

        /// <summary>그 파트(1~3)에 열쇠를 가졌는가. 파트 0(사무실 전)은 어느 파트든.</summary>
        public bool HasKeyForPart(int part) => part >= 1 && part <= Parts ? (keyParts & (1 << (part - 1))) != 0 : keyParts != 0;

        internal void SetKeyForPart(int part, bool on)
        {
            if (part < 1 || part > Parts) return;
            if (on && !CanHoldKey(partRoles[part - 1])) return;
            var bit = 1 << (part - 1);
            keyParts = on ? keyParts | bit : keyParts & ~bit;
        }

        /// <summary>세이브용 열쇠 비트.</summary>
        internal int KeyParts => keyParts;

        /// <summary>어느 파트에도 직무가 없다 = 보관함(대기실).</summary>
        public bool InReserve => partRoles[0] == null && partRoles[1] == null && partRoles[2] == null;

        /// <summary>그 파트에 근무하는가. 파트 0(사무실 전)은 모두 근무.</summary>
        public bool WorksPart(int part) => part <= 0 || GetRoleForPart(part) != null;

        /// <summary>세이브용 파트 칸 (1 ~ 3, 0 = 대기 명단). 알바 1명 = 칸 1개 (M50-3).</summary>
        internal int SavePart()
        {
            for (var p = 1; p <= Parts; p++) if (partRoles[p - 1] != null) return p;
            return 0;
        }

        /// <summary>세이브 불러오기: 그 파트 칸에만 직무 · 열쇠, 오늘 일함 · 밀린 일급.</summary>
        internal void Restore(int part, StaffRole role, bool key, bool workedToday, int unpaidWage, int unpaidDays)
        {
            for (var p = 1; p <= Parts; p++) SetRoleForPart(p, p == part ? role : null);
            SetKeyForPart(part, key);
            DayShare = workedToday ? 1f : 0f;
            UnpaidWage = Mathf.Max(0, unpaidWage);
            UnpaidDays = Mathf.Max(0, unpaidDays);
        }
    }
}

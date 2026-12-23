using APC.Staff;
using UnityEngine;
using Duty = APC.Staff.WorkTeam.Duty;
using APC.Visuals;

namespace APC.Site
{
    /// <summary>
    /// 급한 일 (2026-12-23 사용자): 가끔 한 구역에 일이 몰리고, 사장이 이름표를 눌러 제때 조를 닿게 하면 알바 한 조가 더 온다. 놓쳐도 벌은 없다.
    /// 매니저는 급한 일을 맡지 않는다 — 자동으로 돌아가도 사장이 할 일이 남게. 대기 알바가 없으면 다른 구역의 조가 달려간다.
    /// </summary>
    public sealed partial class TeamShow
    {
        static readonly Color Alert = new(0.93f, 0.33f, 0.27f);

        WorkTeam urgentTeam;
        float nextUrgent, urgentEnds;

        /// <summary>급한 일이 생긴 구역. −1 = 없음.</summary>
        public int UrgentZone { get; private set; } = -1;
        public int UrgentDone { get; private set; }
        public int UrgentMissed { get; private set; }

        void ResetUrgent()
        {
            UrgentZone = -1;
            urgentTeam = null;
            UrgentDone = UrgentMissed = 0;
            nextUrgent = Time.time + Now.urgentEvery;
        }

        void TickUrgent(float now)
        {
            if (UrgentZone >= 0)
            {
                if (now < urgentEnds) return;
                UrgentMissed++;
                Say($"{zones[UrgentZone].name}의 급한 일을 놓쳤어요");
                EndUrgent();
                return;
            }
            if (now < nextUrgent) return;
            var pick = -1;
            var count = 0;
            for (var i = 0; i < zones.Length; i++)
                if (zones[i].kind == ZoneKind.Work && (Waiting >= TeamSize || Donor(i) != null) && Random.Range(0, ++count) == 0) pick = i;
            if (pick < 0) return; // 달려갈 사람이 생길 때까지 기다린다
            UrgentZone = pick;
            urgentEnds = now + Now.urgentTime;
            nextText = 0f;
        }

        void EndUrgent()
        {
            UrgentZone = -1;
            urgentTeam = null;
            nextUrgent = Time.time + Now.urgentEvery;
            nextText = 0f;
        }

        /// <summary>보내기 횟수 · 구역 정원과 상관없이 보낸다.</summary>
        void SendUrgent()
        {
            if (urgentTeam != null) return;
            var zone = UrgentZone;
            var stay = OnceADay ? float.PositiveInfinity : Now.work;
            if (Waiting >= TeamSize) urgentTeam = SendOut(zone, Duty.Work, TeamSize, stay, true);
            else
            {
                var from = Donor(zone);
                if (from == null) return;
                var crew = new System.Collections.Generic.List<TeamCrew>(from.Crew);
                from.Crew.Clear(); // 옛 조는 다음 프레임에 사라진다
                teams.Add(urgentTeam = new WorkTeam(this, zone, Duty.Work, crew, stay, true));
            }
            nextText = 0f;
        }

        /// <summary>달려갈 다른 구역의 조: 조가 많은 구역부터.</summary>
        WorkTeam Donor(int zone)
        {
            WorkTeam best = null;
            var most = 0;
            foreach (var team in teams)
            {
                if (team.Job != Duty.Work || team.Leaving || team.Away > 0 || team.Zone == zone || team.Crew.Count < TeamSize) continue;
                var count = TeamsIn(team.Zone, Duty.Work);
                if (count <= most) continue;
                best = team;
                most = count;
            }
            return best;
        }

        /// <summary>조가 첫 자리에 닿았다.</summary>
        internal void Reached(WorkTeam team)
        {
            if (team != urgentTeam) return;
            UrgentDone++;
            trained += TeamSize;
            if (Now.window > 0f) sendsLeft++; // 더 온 조를 보낼 기회도 함께
            Say($"{zones[UrgentZone].name} 해결! 알바 {TeamSize}명이 더 왔어요");
            EndUrgent();
        }

        /// <summary>달려가는 조가 서는 곳: 구역 건물의 사장실 쪽 앞.</summary>
        internal Vector3 UrgentSpot(int zone)
        {
            var to = office.position - zones[zone].at;
            to.y = 0f;
            return zones[zone].at + to.normalized * 8f;
        }

        string UrgentText => urgentTeam != null ? "달려가는 중!" : $"급해요! {Mathf.CeilToInt(urgentEnds - Time.time)}초";

        /// <summary>급한 구역 이름표는 붉게, 천천히 커졌다 작아진다.</summary>
        void PulseUrgent(float unit)
        {
            if (UrgentZone < 0) return;
            labels[UrgentZone].GetComponent<UIShape>().color = Alert;
            labels[UrgentZone].localScale = Vector3.one * (unit * (urgentTeam != null ? 1.05f : 1.08f + Mathf.Sin(Time.unscaledTime * 5f) * 0.05f));
        }
    }
}

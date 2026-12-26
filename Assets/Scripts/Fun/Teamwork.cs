using System.Collections.Generic;
using APC.Data;
using APC.Staff;
using APC.Workshop;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>한 구역의 팀워크 — 켜진 효과를 모두 더한 값.</summary>
    public sealed class TeamState
    {
        internal readonly int[] Counts = new int[5]; // Personality 번호마다 인원
        public float Walk { get; internal set; }
        public float NightWalk { get; internal set; }
        public float Hand { get; internal set; }
        public float Experience { get; internal set; }
        public int Carry { get; internal set; }

        /// <summary>다섯 성격이 모두 있다.</summary>
        public bool Dream { get; internal set; }

        /// <summary>켜진 조합 수 (화면 · 알림).</summary>
        public int Active { get; internal set; }

        /// <summary>구역 인원.</summary>
        public int People
        {
            get
            {
                var sum = 0;
                foreach (var n in Counts) sum += n;
                return sum;
            }
        }

        public int Count(Personality personality) => Counts[(int)personality];
    }

    /// <summary>
    /// 구역 팀워크 (오토체스의 조합 효과): 같은 구역에 같은 성격이 3명 · 5명(큰 구역은 30% · 45%) 모이거나 다섯 성격이 다 있으면 그 구역 알바 모두가 좋아진다.
    /// 구역 = 하차 · 보관 · 상차 · 냉장고 · 온장고. 누구를 어디로 옮길지가 퍼즐이 된다 ([알바] 화면의 옮기기). 임시 알바는 빼고 센다.
    /// </summary>
    public sealed class Teamwork
    {
        const float Interval = 1f;

        readonly FunPack fun;
        readonly Dictionary<(StaffRole role, StationWeb web), TeamState> teams = new();
        readonly List<(StaffRole role, StationWeb web)> keys = new();
        float next;

        internal Teamwork(FunPack fun) => this.fun = fun;

        /// <summary>그 구역의 팀워크. 아무도 없으면 null.</summary>
        public TeamState Of(StaffRole role, StationWeb web) => teams.TryGetValue((role, web), out var team) ? team : null;

        /// <summary>그 성격이 몇 명이면 다음 효과가 켜지나. 다 켜졌으면 0.</summary>
        public int NextGoal(int count, int people) => count < fun.Config.SmallTeam(people) ? fun.Config.SmallTeam(people) : count < fun.Config.BigTeam(people) ? fun.Config.BigTeam(people) : 0;

        internal void Tick()
        {
            if (!fun.Config.Teamwork || Time.time < next) return;
            next = Time.time + Interval;
            foreach (var team in teams.Values) System.Array.Clear(team.Counts, 0, team.Counts.Length);
            foreach (var worker in fun.Staff.Workers)
            {
                if (worker == null || worker.Traits.Personality == null) continue;
                if (worker.Role == StaffRole.Idle)
                {
                    worker.Career.Team = null;
                    continue;
                }
                var key = (worker.Role, worker.Web);
                if (!teams.TryGetValue(key, out var team))
                {
                    teams[key] = team = new TeamState();
                    keys.Add(key);
                }
                team.Counts[(int)worker.Traits.Personality.id]++;
                if (worker.Career.Team == team) continue;
                worker.Career.Team = team;
                fun.Refresh();
            }
            foreach (var key in keys) if (Measure(teams[key])) fun.Refresh();
        }

        /// <summary>효과를 다시 더한다. 바뀌었으면 true.</summary>
        bool Measure(TeamState team)
        {
            var config = fun.Config;
            var people = team.People;
            var (small, big) = (config.SmallTeam(people), config.BigTeam(people));
            float walk = 0f, night = 0f, hand = 0f, experience = 0f;
            int carry = 0, active = 0;
            foreach (var rule in config.Teams)
            {
                var count = team.Count(rule.personality);
                if (count < small) continue;
                active++;
                var value = count >= big ? rule.big : rule.small;
                switch (rule.effect)
                {
                    case TeamEffect.Walk: walk += value; break;
                    case TeamEffect.NightWalk: night += value; break;
                    case TeamEffect.Hand: hand += value; break;
                    case TeamEffect.Experience: experience += value; break;
                    case TeamEffect.Carry: carry += (int)value; break;
                }
            }
            var dream = System.Array.TrueForAll(team.Counts, n => n > 0);
            if (dream)
            {
                walk += config.DreamBonus;
                hand += config.DreamBonus;
                active++;
            }
            var same = walk == team.Walk && night == team.NightWalk && hand == team.Hand && experience == team.Experience && carry == team.Carry && dream == team.Dream && active == team.Active;
            (team.Walk, team.NightWalk, team.Hand, team.Experience, team.Carry, team.Dream, team.Active) = (walk, night, hand, experience, carry, dream, active);
            return !same;
        }
    }
}

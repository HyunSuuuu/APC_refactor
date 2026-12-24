using System;
using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 성 맵 강화 상태 (R15, 원본 2026-12-23 ~ 24 — `ZoneBuilding` · `MachinePart`의 정적 단계 · 목록): 구역 건물 단계, 분류기에 끼운 부품, 떨어진 · 든 부품.
    /// 전체 맵 씬 스코프에만 있고 Game 씬은 null — 부르는 쪽이 null이면 강화 없음(배율 1).
    /// </summary>
    public sealed class CastleWorks
    {
        readonly FullMap fullMap;
        readonly Registry<LandmarkSorter> sorters;
        readonly Registry<Staff.StaffWorker> workers;
        readonly int[] levels = new int[3];
        readonly List<MachinePart> parts = new();
        MachinePart waiting; // 나왔는데 아직 안 끼운 분류기 부품

        public CastleWorks(FullMap fullMap, Registry<LandmarkSorter> sorters, Registry<Staff.StaffWorker> workers)
        {
            this.fullMap = fullMap;
            this.sorters = sorters;
            this.workers = workers;
        }

        public int Level(ZoneBuilding.Kind kind) => levels[(int)kind];

        /// <summary>알바 이동 속도 배율 (휴식 공간).</summary>
        public float WalkScale => 1f + Level(ZoneBuilding.Kind.Rest) * fullMap.Config.RestSpeed;

        /// <summary>알바가 한 번에 드는 수 (알바 교육장).</summary>
        public int StaffCarry => fullMap.Config.StaffCarryAt(Level(ZoneBuilding.Kind.Training));

        /// <summary>분류기에 끼운 부품 수 (0 ~ 3).</summary>
        public int SorterLevel => Level(ZoneBuilding.Kind.Workshop);

        public float SorterScale => fullMap.Config.Castle ? fullMap.Config.SorterSteps[SorterLevel] : 1f + SorterLevel * fullMap.Config.WorkshopSpeed;

        public int[] Prices => fullMap.Config.ZonePrices;

        internal bool PartWaiting => waiting != null;

        /// <summary>구역 건물을 한 단계 올린다 (설비 수리소는 부품을 끼울 때).</summary>
        internal void Raise(ZoneBuilding.Kind kind, int to = -1)
        {
            levels[(int)kind] = to >= 0 ? to : levels[(int)kind] + 1;
            foreach (var worker in workers) worker.ApplyZoneBoost();
        }

        /// <summary>다음 분류기 부품을 내놓는다. 첫 톱니바퀴는 새 게임에서 공짜 (`FullMapStart`).</summary>
        public void DropSorterPart(Vector3 at) => waiting = SpawnPart(at, SorterLevel + 1,
            () => LandmarkSorter.Of(sorters, Data.CargoBranch.Main) is { } sorter ? sorter.transform : null, () => Raise(ZoneBuilding.Kind.Workshop));

        // ── 부품 (`MachinePart`) ─────────────────────────────

        /// <summary>플레이어가 들고 있는 부품. 없으면 null.</summary>
        public MachinePart Held { get; internal set; }

        /// <summary>안내 화살표가 가리킬 곳: 떨어진 첫 부품 · 든 부품을 끼울 기계. 없으면 null (R15: 원본은 UI 정적 GuideArrow.TutorialTarget을 바로 썼다).</summary>
        public Transform Pointing { get; internal set; }

        /// <summary>떨어져 있거나 든 부품 (먼저 나온 것부터 — 첫 것만 안내 화살표).</summary>
        internal IReadOnlyList<MachinePart> Parts => parts;

        /// <param name="level">1 = 톱니바퀴 · 2 = 엔진 · 3 = 로켓.</param>
        /// <param name="target">끼울 기계 — 성이 자라면 자리가 바뀌므로 매번 묻는다.</param>
        public MachinePart SpawnPart(Vector3 at, int level, Func<Transform> target, Action fitted)
        {
            var go = new GameObject($"MachinePart_{level}");
            go.transform.position = at;
            var part = go.AddComponent<MachinePart>();
            Spawn.Inject(go);
            part.Setup(level, target, fitted);
            return part;
        }

        internal void Add(MachinePart part) => parts.Add(part);

        internal void Remove(MachinePart part)
        {
            parts.Remove(part);
            if (waiting == part) waiting = null;
        }

        /// <summary>디버그 [최종 형태]: 남은 부품을 치운다.</summary>
        internal void ClearParts()
        {
            foreach (var part in parts.ToArray()) UnityEngine.Object.Destroy(part.gameObject);
        }
    }
}

using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Rail;
using APC.Site;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 보관 알바 구역 담당제 (성 맵 · 기차가 있을 때, GDD 13.1): 구역마다 2명부터 채우고 남는 알바는 밀린 구역으로 보낸다.
    /// 집기는 자기 구역에서만, 내려놓기는 어디든. 임시 알바(대방출)는 나누지 않고 어디서나 일한다.
    /// R15: 원본 정적 클래스 → 전체 맵 씬 서비스 (FullMapLifetimeScope, 메인 · 다른 씬은 null). 나누는 규칙(`Split` · `Order`)만 정적.
    /// </summary>
    public sealed class StaffZones
    {
        const float Interval = 10f; // 다시 나누는 간격 (초) `임시`
        const int First = 2;        // 구역마다 먼저 채우는 인원 `임시`
        const int TrainWeight = 4;  // 기차 위 상자 1개 = 바닥 상자 몇 개 — 안 내리면 칸을 차지해 모든 역이 못 싣는다 `임시`

        static readonly WorkZone[] All = { WorkZone.Sorter, WorkZone.Lower, WorkZone.Middle };
        readonly List<WorkZone> Open = new();
        readonly List<int> Backlog = new();
        readonly int[] Assigned = new int[All.Length + 1]; // WorkZone 번호마다 배정 인원
        readonly int[] Kept = new int[All.Length + 1];
        const float Turn = 30f; // 사람이 모자랄 때 맡는 구역을 바꾸는 간격 (초) `임시`
        int[] shares = System.Array.Empty<int>();
        int[] order = System.Array.Empty<int>();
        readonly List<int> Ordered = new();
        float next;
        int openMask;

        readonly FullMap fullMap;
        readonly Rail.RailTrack track;
        readonly Rail.RailNetwork network;
        readonly Rail.TrainService trains;
        readonly Registry<LandmarkSorter> sorters;
        readonly Registry<RailStation> stations;

        public StaffZones(FullMap fullMap, Rail.RailTrack track, Rail.RailNetwork network, Rail.TrainService trains, Registry<LandmarkSorter> sorters, Registry<RailStation> stations)
        {
            this.fullMap = fullMap;
            this.track = track;
            this.network = network;
            this.trains = trains;
            this.sorters = sorters;
            this.stations = stations;
        }

        /// <summary>성 맵이고 레일이 깔렸다.</summary>
        public bool Active => fullMap != null && fullMap.Config.Castle && track != null && track.Loop != null && (!fullMap.IsCenter() || trains.Running > 0);

        const float KeepOpen = 20f; // 짐이 끊긴 구역에서 알바를 빼기까지 (초) `임시`
        readonly float[] lastCargo = System.Array.ConvertAll(new int[All.Length + 1], _ => -KeepOpen);

        /// <summary>알바를 둘 구역인가. 새 물류센터는 기차 짐이 오는 구역만 — 정차 지점이 있어도 아무것도 안 오면 알바가 서 있게 된다.</summary>
        bool Needed(WorkZone zone)
        {
            if (!network.HasStop((int)zone)) return false;
            if (zone == WorkZone.Sorter || !fullMap.IsCenter()) return true;
            if (trains.CountFor((int)zone) > 0) lastCargo[(int)zone] = Time.time;
            return Time.time - lastCargo[(int)zone] < KeepOpen;
        }

        /// <summary>구역 순서대로 `First`명씩 채운 뒤, 남는 사람은 한 명씩 `밀린 상자 / 배정 인원`이 가장 큰 구역으로 (같으면 인원이 적은 쪽, 앞쪽).</summary>
        public static void Split(int workers, IReadOnlyList<int> backlog, int[] result)
        {
            for (var i = 0; i < backlog.Count; i++)
            {
                result[i] = Mathf.Min(First, workers);
                workers -= result[i];
            }
            for (; workers > 0 && backlog.Count > 0; workers--)
            {
                var best = 0;
                for (var i = 1; i < backlog.Count; i++)
                {
                    var more = backlog[i] * result[best] - backlog[best] * result[i]; // 나눗셈 비교를 곱으로
                    if (more > 0 || more == 0 && result[i] < result[best]) best = i;
                }
                result[best]++;
            }
        }

        /// <summary>구역을 채울 차례: 밀린 상자가 있는 구역부터, `turn`만큼 돌려서. 밀린 상자가 없는 구역은 뒤로.</summary>
        public static void Order(IReadOnlyList<int> backlog, int turn, int[] result)
        {
            var n = 0;
            for (var pass = 0; pass < 2; pass++)
                for (var i = 0; i < backlog.Count; i++)
                {
                    var at = (turn + i) % backlog.Count;
                    if (backlog[at] > 0 == (pass == 0)) result[n++] = at;
                }
        }

        /// <summary>이 알바가 그 구역에서 집어도 되는가: 자기 구역 · 임시 알바 · 닫혀서 아무도 안 맡은 구역. 사람이 모자라 빈 구역은 차례가 오면 맡는다(`Turn`).</summary>
        public bool Covers(StaffWorker worker, WorkZone zone) => worker.WorkZone == zone || worker.Commute.Temp || (openMask & 1 << (int)zone) == 0;

        /// <summary>집는 자리의 구역: 승강장 = 역, 나오는 자리 = 그 분류기. 그 밖은 None (누구나).</summary>
        public WorkZone Of(CargoZone zone)
        {
            if (zone is PlatformZone platform) return (WorkZone)platform.Station.District;
            if (zone is StorageZone { Storage: { } storage })
                foreach (var sorter in sorters)
                    if (System.Array.IndexOf(sorter.Lines, storage) >= 0) return WorkZone.Sorter;
            return WorkZone.None;
        }

        /// <summary>`Interval`초마다, 구역이 열리거나 닫히거나 아직 못 나눈 알바가 있으면 바로 다시 나눈다.</summary>
        internal void Tick(IReadOnlyList<StaffWorker> workers)
        {
            if (!Active)
            {
                if (openMask == 0) return;
                openMask = 0;
                System.Array.Clear(Assigned, 0, Assigned.Length);
                for (var i = 0; i < workers.Count; i++) workers[i].WorkZone = WorkZone.None;
                return;
            }
            var mask = 0;
            foreach (var zone in All) if (Needed(zone)) mask |= 1 << (int)zone;
            var due = Time.time >= next || mask != openMask;
            for (var i = 0; i < workers.Count && !due; i++) due = Here(workers[i]) && workers[i].Role == StaffRole.Sort != (workers[i].WorkZone != WorkZone.None);
            if (!due || mask == 0) return;
            next = Time.time + Interval;
            openMask = mask;
            Assign(workers);
        }

        /// <summary>맵에 나와 있는 알바만 나눈다 — 돈이 없어 안 오는 알바가 구역을 맡으면 그 구역이 멈춘다.</summary>
        static bool Here(StaffWorker worker) => worker.isActiveAndEnabled && !worker.OffDuty;

        void Assign(IReadOnlyList<StaffWorker> workers)
        {
            var total = 0;
            for (var i = 0; i < workers.Count; i++) if (Here(workers[i]) && workers[i].Role == StaffRole.Sort) total++;
            Open.Clear();
            Backlog.Clear();
            var zones = 0;
            foreach (var zone in All) if ((openMask & 1 << (int)zone) != 0) zones++;
            var few = total < zones * First; // 구역마다 2명이 안 되면 지금 할 일이 있는 구역만 돌아가며 맡는다
            foreach (var zone in All)
            {
                if ((openMask & 1 << (int)zone) == 0) continue;
                Open.Add(zone);
                Backlog.Add(BacklogOf(zone, few));
            }
            if (shares.Length != Open.Count) (shares, order) = (new int[Open.Count], new int[Open.Count]);
            Order(Backlog, few ? (int)(Time.time / Turn) : 0, order);
            Ordered.Clear();
            foreach (var at in order) Ordered.Add(Backlog[at]);
            Split(total, Ordered, shares);
            System.Array.Clear(Assigned, 0, Assigned.Length);
            System.Array.Clear(Kept, 0, Kept.Length);
            for (var i = 0; i < Open.Count; i++) Assigned[(int)Open[order[i]]] = shares[i];

            // 짐을 든 알바부터 제자리에 두고, 자리가 남는 만큼 빈손도 남긴다. 넘치는 빈손 · 새 알바만 옮긴다
            for (var pass = 0; pass < 2; pass++)
                for (var i = 0; i < workers.Count; i++)
                {
                    var worker = workers[i];
                    if (!Here(worker)) continue;
                    if (worker.Role != StaffRole.Sort)
                    {
                        worker.WorkZone = WorkZone.None;
                        continue;
                    }
                    var zone = (int)worker.WorkZone;
                    if (zone == 0 || worker.Carrying != (pass == 0)) continue;
                    if ((openMask & 1 << zone) != 0 && (pass == 0 || Kept[zone] < Assigned[zone])) Kept[zone]++;
                    else worker.WorkZone = WorkZone.None;
                }
            for (var i = 0; i < workers.Count; i++)
                if (Here(workers[i]) && workers[i].Role == StaffRole.Sort && workers[i].WorkZone == WorkZone.None)
                {
                    var zone = NearestShort(workers[i].transform.position);
                    workers[i].WorkZone = zone;
                    Kept[(int)zone]++;
                }
        }

        /// <summary>모자란 구역 중 역이 가장 가까운 곳. 짐을 든 알바가 다른 구역에 넘쳐 모자란 곳이 없으면 첫 구역.</summary>
        WorkZone NearestShort(Vector3 from)
        {
            var best = Open[0];
            var bestDistance = float.MaxValue;
            foreach (var station in stations)
            {
                var zone = station.District;
                if (!station.OnRail || Kept[zone] >= Assigned[zone]) continue;
                var distance = (station.transform.position - from).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = (WorkZone)zone;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>밀린 상자 = 그 구역 분류기에서 나온 것 + 그 구역에 내릴 기차 위 상자(`TrainWeight`배). soon = 곧 닿을 기차만.</summary>
        int BacklogOf(WorkZone zone, bool soon)
        {
            var n = trains == null ? 0 : (soon ? trains.SoonFor((int)zone) : trains.CountFor((int)zone)) * TrainWeight;
            if (zone == WorkZone.Sorter)
                foreach (var sorter in sorters)
                    foreach (var line in sorter.Lines) n += line.Stored;
            return n;
        }
    }
}

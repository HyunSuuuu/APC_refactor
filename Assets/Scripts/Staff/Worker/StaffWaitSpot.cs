using System.Collections.Generic;
using APC.Characters;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 할 일이 없는 알바의 대기 위치 (R6-1, 옛 StaffWorker Park 계열). 기다리는 알바가 가장 적은 작업 구역(M50-8) 가장자리에서 바깥으로 `waitOffset` 비켜 선 곳,
    /// 다른 알바와 겹치면 변을 따라 `waitSpacing`씩 옆으로. 작업 구역이 없으면 생성 지점 근처. 대기 중엔 아무 존도 막지 않는다.
    /// </summary>
    internal sealed class StaffWaitSpot
    {
        // 대기 위치 후보 · 정렬 기준 재사용 (Park마다 List · 클로저 할당 → 알바 100명 GC, 2026-11-25). 메인 스레드 · 재진입 없음
        static readonly List<Vector3> WaitCandidates = new();
        static readonly List<CargoZone> TriedWaitZones = new(); // 이번 고르기에서 이미 본 구역
        static Vector3 sortOrigin;
        static readonly System.Comparison<Vector3> ByOriginDistance = (a, b) => StaffTargeting.FlatDistance(a, sortOrigin).CompareTo(StaffTargeting.FlatDistance(b, sortOrigin));
        const float ClassFront = 7f; // 교육받는 알바는 교육장 앞(화면 쪽)에 선다 — 뒤에 서면 칠판에 가린다 (m)
        const float PostRadius = 8f; // 건물 한가운데에서 걸을 수 있는 바닥까지 (m)
        const int WaitZoneTries = 3; // 구역마다 후보 수십 곳을 보므로 몇 곳만 (붐빌 때 프레임 튐 방지)

        readonly StaffWorker w;

        /// <summary>대기 위치를 잡았다 (Point · Zone 유효). ReleaseAll이 끈다.</summary>
        public bool Has;
        public Vector3 Point; // 대기 위치 (월드)
        public CargoZone Zone; // 옆에서 기다리는 작업 구역 (M50-8). ReleaseAll로 지우지 않는다 (재배치 팝 확인 · 길 없음 기억)
        public CargoZone Unreachable; // 길이 없던 대기 구역 — 다음 고르기에서 뺀다
        public float RetryAt; // 대기 위치 찾기 실패 뒤 다시 찾는 시각

        internal StaffWaitSpot(StaffWorker worker) => w = worker;

        // ── 정비 알바 (2026-12-29 사용자): 고칠 것이 없으면 수리소 앞 · 크레인 · 작업대를 오가며 일하는 척한다. 고장이 나면 바로 간다 ──
        const float VisitMin = 4f, VisitMax = 7f; // 한 곳에 머무는 시간 (초) `임시`
        const float VisitSnap = 1.5f; // 서는 자리에서 걸을 수 있는 바닥까지 (m)
        static readonly List<PlacedObject> Machines = new();
        PlacedObject visiting;
        float visitUntil; // 0 = 일하는 중이 아님
        CharacterAnimator pose; // 일하는 자세를 켠 동안만

        /// <summary>한 곳에서 다 일했다 — 다음 곳으로.</summary>
        public bool VisitOver => visitUntil > 0f && Time.time >= visitUntil;

        /// <summary>다음에 들를 곳과 그 앞에 설 자리. 수리소 앞에서는 기계로, 기계에서는 반반으로 수리소 앞 · 다른 기계로.</summary>
        bool TryNextVisit(StaffNav nav, out Vector3 stand)
        {
            Machines.Clear();
            foreach (var placed in w.placedObjects)
                if (placed != visiting && placed.Id is CenterMap.Crane or CenterMap.Workbench && !VisitedByOther(placed)) Machines.Add(placed);
            var toMachine = Machines.Count > 0 && (visiting == w.Post || Random.value < 0.5f);
            visiting = toMachine ? Machines[Random.Range(0, Machines.Count)] : w.Post;
            var front = visiting.Id switch { CenterMap.Crane => new Vector3(1.6f, 0f, 0.3f), CenterMap.Workbench => new Vector3(0f, 0f, -1.5f), _ => new Vector3(Random.Range(-1.5f, 1.5f), 0f, -2.8f) }; // 크레인은 팔 밑을 피해 옆에
            if (nav.TrySnap(visiting.transform.position + visiting.transform.rotation * front, out stand, VisitSnap)) return true;
            visiting = w.Post; // 둘레가 막힌 기계 — 수리소 옆에서
            return false;
        }

        bool VisitedByOther(PlacedObject machine)
        {
            foreach (var other in w.Workers)
                if (other != w && other.wait.Has && other.wait.visiting == machine) return true;
            return false;
        }

        /// <summary>들를 곳에 닿았다: 일하는 자세. 수리소 앞이면 셔터가 열리고, 작업대면 망치질이 시작된다.</summary>
        public void BeginVisit()
        {
            if (w.Role != StaffRole.Repair || visiting == null) return;
            var seconds = Random.Range(VisitMin, VisitMax);
            visitUntil = Time.time + seconds;
            if (w.TryGetComponent(out pose)) pose.UsePacking = true;
            if (visiting.TryGetComponent<WorkshopDoor>(out var door)) door.Open(seconds);
            if (visiting.TryGetComponent<WorkbenchMotion>(out var bench)) bench.Work();
        }

        /// <summary>머무는 동안 그쪽을 본다 — 이동이 방향을 다시 잡아 프레임마다 (교육 · 휴게 자리와 같음).</summary>
        public void FaceVisit()
        {
            if (visitUntil <= 0f || visiting == null) return;
            var look = visiting.transform.position - w.transform.position;
            look.y = 0f;
            w.transform.rotation = Quaternion.LookRotation(look);
        }

        /// <summary>일이 생겼거나 다음 곳으로 간다 (ReleaseAll).</summary>
        public void EndVisit()
        {
            if (visitUntil > 0f && visiting != null && visiting.TryGetComponent<WorkbenchMotion>(out var bench)) bench.Stop();
            visitUntil = 0f;
            if (pose != null) pose.UsePacking = false;
            pose = null;
        }

        public bool TryChoose(out Vector3 point)
        {
            using var _ = StaffMarkers.WaitSpot.Auto();
            StaffTargeting.RefreshZoneLists(w.interactionZones);
            TriedWaitZones.Clear();
            if (Unreachable != null) TriedWaitZones.Add(Unreachable);
            for (var i = 0; i < WaitZoneTries && !w.Unplaced && !w.WaitsAtPost; i++)
            {
                Zone = QuietestWaitZone();
                if (Zone == null) break;
                TriedWaitZones.Add(Zone);
                CollectEdgePoints(Zone);
                if (TryNearest(w.transform.position, out point)) return true;
            }

            Zone = null; // 작업 구역이 없거나 둘레가 꽉 참 → 생성 지점 근처, 배치 안 한 알바 → 센터 확장 건물 옆
            var spawn = StaffSpawnPoint.Current;
            var center = w.Unplaced && w.cannonShow.Running ? w.cannonShow.WaitPoint : spawn != null ? spawn.transform.position : w.transform.position;
            if (w.WaitsAtPost && StaffNav.Ensure(w.siteGrid) is { } nav && (w.Role == StaffRole.Repair && TryNextVisit(nav, out var beside) || nav.TrySnap(w.Role == StaffRole.Train ? w.Post.transform.TransformPoint(0f, 0f, -ClassFront) : w.Post.transform.position, out beside, PostRadius))) center = beside; // 수리소 · 교육장 옆 (GDD 10.3)
            WaitCandidates.Clear();
            WaitCandidates.Add(center);
            for (var ring = 1; ring <= 4; ring++)
            {
                var count = ring * 8;
                for (var i = 0; i < count; i++)
                {
                    var angle = i * Mathf.PI * 2f / count;
                    WaitCandidates.Add(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (w.rules.WaitSpacing * ring));
                }
            }
            return TryNearest(center, out point);
        }

        /// <summary>기다리는 알바가 가장 적은 작업 구역, 같으면 가까운 곳 (M50-8). 자기 직무 구역부터 본다.</summary>
        CargoZone QuietestWaitZone()
        {
            CargoZone best = null;
            var bestRank = int.MaxValue;
            var bestDistance = float.MaxValue;
            foreach (var candidate in StaffTargeting.DropZones)
            {
                if (!StaffTargeting.IsSettled(candidate) || TriedWaitZones.Contains(candidate)) continue;
                var rank = WaitersAt(candidate) + (WaitsAt(candidate) ? 0 : 10000);
                if (rank > bestRank) continue;
                var distance = StaffTargeting.FlatDistance(candidate.transform.position, w.transform.position);
                if (rank == bestRank && distance >= bestDistance) continue;
                best = candidate;
                bestRank = rank;
                bestDistance = distance;
            }
            return best;
        }

        bool WaitsAt(CargoZone candidate) => w.Role switch
        {
            StaffRole.Scan => candidate is StorageZone storage && storage.Storage.Kind == StorageKind.Scan,
            _ => StaffTargeting.IsRoleZone(w.Role, candidate) && (w.Role != StaffRole.Sort || w.zones == null || !w.zones.Active || w.zones.Covers(w, w.zones.Of(candidate))), // 성 맵: 맡은 구역 옆에서 (원본 R15)
        };

        /// <summary>그 구역 옆에서 기다리거나 기다리러 가는 다른 알바 수 (직무 상관없음).</summary>
        int WaitersAt(CargoZone target)
        {
            var n = 0;
            foreach (var other in w.Workers)
            {
                if (other != w && other.wait.Has && other.wait.Zone == target) n++;
            }
            return n;
        }

        /// <summary>존 네 변 바깥 (내 위치에서 가장 가까운 변 위 점부터), 변을 따라 waitSpacing씩 옆으로 → WaitCandidates.</summary>
        void CollectEdgePoints(CargoZone target)
        {
            WaitCandidates.Clear();
            var t = target.transform;
            var half = target.Size * 0.5f;
            var local = t.InverseTransformPoint(w.transform.position);
            var offset = w.rules.WaitOffset;
            var spacing = w.rules.WaitSpacing;
            for (var side = 0; side < 4; side++)
            {
                var alongX = side < 2; // 0 · 1 = 앞뒤 변(z = ±), 2 · 3 = 좌우 변(x = ±)
                var sign = side % 2 == 0 ? 1f : -1f;
                var along = alongX ? Mathf.Clamp(local.x, -half.x, half.x) : Mathf.Clamp(local.z, -half.y, half.y);
                var extent = alongX ? half.x : half.y;
                var steps = Mathf.CeilToInt((extent * 2f + offset) / spacing) + 1;
                for (var k = -steps; k <= steps; k++)
                {
                    var a = along + k * spacing;
                    if (Mathf.Abs(a) > extent + offset) continue; // 변 밖으로 벗어난 점은 그 구역 옆이 아니다
                    var p = alongX
                        ? new Vector3(a, 0f, sign * (half.y + offset))
                        : new Vector3(sign * (half.x + offset), 0f, a);
                    WaitCandidates.Add(t.TransformPoint(p));
                }
            }
        }

        bool TryNearest(Vector3 origin, out Vector3 point)
        {
            sortOrigin = origin;
            WaitCandidates.Sort(ByOriginDistance);
            foreach (var candidate in WaitCandidates)
            {
                if (IsGood(candidate, out point)) return true;
            }
            point = default;
            return false;
        }

        /// <summary>걸을 수 있는 바닥 · 어떤 존 사각형에서도 비켜 섬 · 다른 알바와 waitSpacing 이상 · 소품과 겹치지 않음.</summary>
        bool IsGood(Vector3 candidate, out Vector3 point)
        {
            if (!w.mover.TrySnapWalkable(candidate, out point)) return false;
            if (w.targeting.CountNear(point, w.rules.WaitSpacing * 0.95f) > 0) return false; // 붐벼서 실패가 가장 흔하다 → 존 193개보다 먼저 (결과는 같음)
            return !StaffTargeting.NearAnyZone(w.interactionZones, point);
        }
    }

    /// <summary>휴게실 방문 데이터 (R6-1, 옛 StaffWorker 필드): 잡은 휴게실 · 자리 · 간식 · 쉬는 단계.</summary>
    internal sealed class StaffRestVisit
    {
        public RestArea Area;
        public Transform Seat; // 잡은 휴게실 자리 (M31-2: 자리 = 오브젝트의 점). 빈 의자가 없어 서서 쉬면 null
        public RestSeat Sofa; // 그 자리의 소파 (단계 배율, M50-8)
        public bool HasSeat; // 의자를 잡았다 (의자가 치워지면 다시 찾음)
        public Vector3 Spot; // 쉬는 자리 = 의자 점 또는 방 안 바닥 (2026-12-11 사용자)
        public Transform Snack; // 들를 간식 자리 (없으면 간식 없이 쉼, M44-4)
        public float SnackRelief; // 꺼낸 간식을 먹으면 바로 줄어드는 양 (M50-8)
        public bool Vended; // 간식을 꺼냈다 (그 뒤 자리로)
        public float VendTimer;
        public bool Seated;

        /// <summary>자리를 돌려주고 휴게실 · 자리 · 간식을 비운다.</summary>
        public void Release(StaffWorker worker)
        {
            if (Area != null) Area.ReleaseSeat(worker);
            Area = null;
            Seat = null;
            Sofa = null;
            HasSeat = false;
            Snack = null;
        }
    }
}

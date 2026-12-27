using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바가 갈 존 · 서는 위치 고르기 (R6-1, 옛 StaffWorker 메서드). 직무별 존 목록(정적 캐시) · 몰림 세기 · 분류 · 수리 대상 찾기.
    /// </summary>
    internal sealed class StaffTargeting
    {
        // 대기 위치는 어떤 존 사각형에서도 이만큼(m) 떨어진다 (몸이 존에 걸쳐 바닥 색이 켜지지 않게, 알바 반경 0.3 근처)
        const float WaitZoneClearance = 0.2f;

        /// <summary>분류 작업대 1개에 분류 알바 1명 (M54-1, GDD 7.3 — 옛: 같이 스캔 최대 `MaxScanners`). 플레이어는 같이 할 수 있다.</summary>
        const int StaffPerSortStation = 1;

        // 직무별로 볼 존을 미리 나눠 둔다 (2026-11-27). 판단마다 존 전체(TycoonTest 약 190개)를 돌며 직무와 상관없는 존까지 확인하던 것.
        // 종류(타입 · 보관 종류)만으로 나눈다 — IsRoleZone은 상태와 무관해 목록 안이면 그대로 맞다 (R6-1: 옛 IsRoleZone · CouldBeRoleZone 둘을 하나로)
        internal static readonly List<CargoZone> DropZones = new();
        static readonly List<CargoZone>[] RoleZones = { new(), new(), new(), new(), new(), new(), new(), new(), new() }; // StaffRole 값 순서 (8 = 신선 작업장, 3 = 옛 반품 · 5 = 스캔 · 6 = 검수 · 7 = 대기실, 비어 있음 — TryScan · M35-1)
        static int zoneListVersion = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => zoneListVersion = -1;

        readonly StaffWorker w;

        internal StaffTargeting(StaffWorker worker) => w = worker;

        /// <summary>
        /// 갈 존 고르기 (2026-11-19). drop = 들고 있는 화물을 받는 존, 아니면 할 일이 있는 역할 존.
        /// 점수 = 가장 가까운 서는 위치 후보까지 거리 + 그 존을 맡은 같은 직무 수 × 몰림 벌점. 동시 인원 상한은 없다.
        /// 집을 때 벌점(`WorkCrowdPenalty`)은 내려놓을 때(`CrowdPenalty`)보다 크다 — 먼 일감도 비지 않게 (M50-7).
        /// </summary>
        public bool Find(bool drop, out CargoZone bestZone)
        {
            bestZone = null;
            var bestScore = float.MaxValue;
            var from = w.transform.position;

            var zones = w.zones != null && w.zones.Active ? w.zones : null; // 성 맵 보관 알바 구역 담당 (원본 R15)
            var zoned = !drop && w.Role == StaffRole.Sort && zones != null;
            var leaveToUnload = zoned && EnoughCarry(w.trains.CountFor((int)w.WorkZone));
            var ride = drop ? RideFrom(from) : null;
            RefreshZoneLists(w.interactionZones);
            var candidates = drop ? DropZones : RoleZones[(int)w.Role];
            for (var i = 0; i < candidates.Count; i++)
            {
                var cargoZone = candidates[i];
                if (!IsSettled(cargoZone) || w.Web != null && WebOf(cargoZone) != w.Web) continue; // 작업대 알바는 그 안에서만
                if (drop && cargoZone is Rail.PlatformZone != (ride != null) || ride != null && cargoZone != ride) continue; // 기차를 탈 상자면 그 승강장만, 아니면 승강장은 빼고
                var ok = drop ? cargoZone.CanReceiveAny(w.interactor)
                    : Wants(cargoZone) && cargoZone.HasCargoFor(w.interactor); // 하차 칸 빈자리 · 선반 빈자리 · 수요는 존 규칙에 이미 들어 있다
                if (!ok) continue;
                if (zoned && !zones.Covers(w, zones.Of(cargoZone))) continue;
                if (leaveToUnload && cargoZone is StorageZone line && line.Storage.Stored < line.Storage.Capacity * StaffWorker.OnFootFill) continue;

                var score = NearestSlotDistance(cargoZone, from) + CountSameRoleAt(cargoZone, drop) * (drop ? w.rules.CrowdPenalty : w.rules.WorkCrowdPenalty);
                if (drop && zones != null && cargoZone is TruckLoadZone truck) score += truck.RemainingFor(w.stack.Items[^1].Item) * 2f; // 같은 색 트럭을 반반 채우면 둘 다 늦게 떠난다. 남은 1개 = 2m `임시`
                if (drop && zones != null && cargoZone is ShelfZone shelf) score += shelf.Shelf.Stored; // 비어 있는 적재함부터 — 역에서 가까운 것만 쌓이고 나머지가 비지 않게. 상자 1개 = 1m `임시`
                if (w.Role == StaffRole.Fresh && w.workshop != null) // 짝이 기다리는 · 비어 있는 작업대 재료부터 (IdeaProposal 3.5)
                    score += drop ? w.workshop.DropPenalty(cargoZone, w.stack.Items[^1].Item, CarriedTo(cargoZone, w.stack.Items[^1].Item)) : w.workshop.PickPenalty(cargoZone, w.interactor);
                if (score >= bestScore) continue;
                bestZone = cargoZone;
                bestScore = score;
            }
            if (drop && bestZone == null) FreeDistrict();
            return bestZone != null;
        }

        static Workshop.StationWeb WebOf(CargoZone zone) => zone switch
        {
            Workshop.StationOutputZone output => output.Station.Web,
            Workshop.StationInputZone input => input.Station.Web,
            _ => null,
        };

        /// <summary>든 상자를 기차에 태울 승강장 (전체 맵). 걸어갈 상자면 null. 하차 알바는 분류기보다 충분히 가까울 때만 (`TrainRules.Rides`).</summary>
        Rail.PlatformZone RideFrom(Vector3 from)
        {
            if (w.network == null || w.onFoot || w.interactor.PutsBack) return null;
            foreach (var cargo in w.stack.Items)
            {
                if (w.network.NearestFor(cargo, from) is not { } station) continue;
                if (cargo.Origin == CargoOrigin.Unscanned && LandmarkSorter.Of(w.sorters, CargoBranch.Main) is { } main
                    && !Rail.TrainRules.Rides(FlatDistance(from, main.transform.position), FlatDistance(from, station.transform.position))) continue;
                return station.Platform;
            }
            return null;
        }

        /// <summary>실을 상자를 맡은 알바가 충분한가 — 모두 들고 기다리면 기차에서 내려 줄 손이 없다. 내릴 상자를 한 번에 들 만큼(많아야 절반)은 빈손으로 둔다.</summary>
        bool EnoughCarry(int unload)
        {
            if (unload == 0) return false;
            var (people, carry) = (0, 0);
            foreach (var other in w.Workers)
            {
                if (other.WorkZone != w.WorkZone || other.OffDuty || other.Fired) continue;
                people++;
                if (other != w && (other.Carrying ? !other.stack.Items[^1].RodeTrain : other.State != StaffWorker.Phase.Idle && !other.job.Dropping && other.job.Zone is StorageZone)) carry++;
            }
            return carry >= people - Mathf.Min(people / 2, Mathf.CeilToInt((float)unload / w.stack.Capacity.CurrentValue));
        }

        /// <summary>기차에 내릴 상자만 차 있어 못 싣는데, 내려 줄 빈손도 이 구역에 없다 → 든 상자를 되돌려 놓고 내린다.</summary>
        internal bool MustUnload(Rail.PlatformZone platform)
        {
            var trains = w.trains;
            if (w.Role != StaffRole.Sort || trains == null || !trains.HasFor(platform.Station)) return false;
            foreach (var cargo in w.stack.Items) if (trains.CanLoad(platform.Station, cargo)) return false;
            foreach (var other in w.Workers) if (other.Role == w.Role && other.WorkZone == w.WorkZone && !other.OffDuty && !other.Fired && !other.Carrying) return false;
            return true;
        }

        /// <summary>기차에서 내린 상자를 놓을 자리가 그 구역에 없다 — 다음 판단부터 어느 구역이든 걸어서.</summary>
        void FreeDistrict()
        {
            foreach (var cargo in w.stack.Items) cargo.District = 0;
        }

        /// <summary>
        /// 직무 존 목록(종류만) 안에서 지금 상태로도 집으러 갈 곳인가 (M58): 분류 작업대가 있으면 분류 알바가 하차 팔레트 → 작업대,
        /// 하나도 없으면 운반 알바가 하차 팔레트 → 선반.
        /// </summary>
        bool Wants(CargoZone zone)
        {
            if (w.Role == StaffRole.Fresh || zone is not StorageZone { Storage: { Kind: StorageKind.Pallet } }) return true;
            var hasTable = SharedStorage.HasSortTable(w.sharedStorages);
            return w.Role == StaffRole.Scan ? hasTable : !hasTable;
        }

        /// <summary>다른 알바가 그 존에 놓으려고 들고 있는 그 물건 수.</summary>
        int CarriedTo(CargoZone target, ItemDefinition item)
        {
            var n = 0;
            foreach (var other in w.Workers)
            {
                if (other == w || !other.job.Dropping || other.TargetZone != target) continue;
                foreach (var cargo in other.stack.Items) if (cargo.Item == item) n++;
            }
            return n;
        }

        /// <summary>그 존에 가고 있거나 일하는 같은 직무 알바 수 (나 빼고). 집을 존이면 거기서 집어 나르는 중인 알바도 센다.</summary>
        int CountSameRoleAt(CargoZone target, bool drop)
        {
            var n = 0;
            foreach (var other in w.Workers)
            {
                if (other == w || other.Role != w.Role) continue;
                if (other.TargetZone == target || (!drop && other.pickZone == target && other.stack.Count.CurrentValue > 0)) n++;
            }
            return n;
        }

        /// <summary>아무도 고치지 않고 다른 알바도 가지 않는 가장 가까운 고장(터진 파레트 · 선반)의 둘레 존. 없으면 null.</summary>
        public CargoZone NearestRepair()
        {
            if (w.brokenStorages.Count == 0) return null;
            CargoZone best = null;
            var bestDistance = float.MaxValue;
            var from = w.transform.position;
            RefreshZoneLists(w.interactionZones);
            foreach (var candidate in DropZones)
            {
                if (candidate.Repair is not { IsBroken: true, Repairer: null } repair || !IsSettled(candidate) || RepairTaken(repair)) continue;
                var distance = NearestSlotDistance(candidate, from);
                if (distance >= bestDistance) continue;
                best = candidate;
                bestDistance = distance;
            }
            return best;
        }

        bool RepairTaken(StorageRepair repair)
        {
            foreach (var other in w.Workers)
            {
                if (other != w && other.job.Repairing && other.job.Zone != null && other.job.Zone.Repair == repair) return true;
            }
            return false;
        }

        /// <summary>
        /// 분류 알바가 갈 분류 작업대 (GDD 7.3): 분류할 상자가 있고 다른 분류 알바가 맡지 않은 가장 가까운 곳 (빈 분류대부터, M50-7).
        /// </summary>
        public InteractionZone NearestScanStation()
        {
            InteractionZone best = null;
            var bestDistance = float.MaxValue;
            var from = w.transform.position;
            foreach (var candidate in w.interactionZones)
            {
                if (candidate is not IScanStation station || candidate is Workshop.StationInputZone || candidate.Slots.Length == 0 || !IsSettled(candidate)) continue;
                if (!station.StaffScanWanted || !station.HasScanRoom(w.interactor) || ScanTakersOther(candidate) >= StaffPerSortStation) continue;
                var distance = NearestSlotDistance(candidate, from) + ScanTakersOther(candidate) * w.rules.WorkCrowdPenalty;
                if (distance >= bestDistance) continue;
                best = candidate;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// 신선 작업장 알바가 설 작업대 (IdeaProposal 3.5): 재료가 minBatch번 만들 만큼 있고 아무도 안 맡은 곳 중 완성에 가까운 종류(`StationInfo.staffOrder`) 먼저, 같으면 가까운 곳.
        /// </summary>
        public Workshop.StationInputZone NearestStation(int minBatch)
        {
            if (w.workshop == null) return null;
            Workshop.StationInputZone best = null;
            var bestScore = float.MaxValue;
            var from = w.transform.position;
            foreach (var station in w.workshop.Stations)
            {
                var zone = station.InputZone;
                if (w.Web != null && station.Web != w.Web || !station.NeedsWorker || station.ReadyCrafts < minBatch || !IsSettled(zone) || !zone.HasScanRoom(w.interactor) || ScanTakersOther(zone) > 0) continue;
                var score = station.Info.staffOrder * 1000f + NearestSlotDistance(zone, from);
                if (score >= bestScore) continue;
                best = zone;
                bestScore = score;
            }
            return best;
        }

        /// <summary>이 스캔 자리로 가거나 스캔 중인 다른 알바 수.</summary>
        int ScanTakersOther(InteractionZone target)
        {
            var n = 0;
            foreach (var other in w.Workers)
            {
                if (other != w && other.job.Scanning && other.job.ScanStation == target) n++;
            }
            return n;
        }

        /// <summary>
        /// 서는 위치 고르기 (2026-11-19). 부지 안 후보(WorkSlot) 중 다른 알바가 `standSpacing` 안에 가장 적은 곳 (같으면 가까운 곳).
        /// 모두 차 있으면 후보 둘레를 `standSpacing`씩 넓혀 가며 존 안 · 걸을 수 있는 빈 곳을 찾는다. 없으면 가장 덜 붐비는 후보 (겹쳐 섬).
        /// 어느 경우든 존 가장자리에서 `zoneEdgeMargin` 안쪽이다.
        /// </summary>
        public Vector3 ChooseStand(InteractionZone target)
        {
            var from = w.transform.position;
            var spacing = w.rules.StandSpacing;
            var best = ClampInside(target, target.transform.position);
            var bestCrowd = int.MaxValue;
            var bestDistance = float.MaxValue;
            foreach (var slot in target.Slots)
            {
                if (!slot.isActiveAndEnabled) continue;
                var p = ClampInside(target, slot.transform.position);
                // 사방 작업 지점(2026-12-01) 중 부지 밖 · 닫힌 칸 쪽은 건너뜀. A* 칸은 안 봄 — 몸체 둘레 장애물 부풀림에 앞 지점도 걸려 있고 길찾기가 가까운 칸으로 붙인다
                if (!w.space.IsWalkable(p) || w.OnTrack(p)) continue; // 레일 위(전체 맵)에는 서지 않음
                var crowd = CountNear(p, spacing);
                var distance = FlatDistance(p, from);
                if (crowd > bestCrowd || (crowd == bestCrowd && distance >= bestDistance)) continue;
                best = p;
                bestCrowd = crowd;
                bestDistance = distance;
            }
            if (bestCrowd <= 0) return best;

            // 다 차 있음 → 존 안에서 비켜 서기 (가까운 둘레부터)
            for (var ring = 1; ring <= 4; ring++)
            {
                var found = false;
                var ringBest = best;
                var ringDistance = float.MaxValue;
                foreach (var slot in target.Slots)
                {
                    if (!slot.isActiveAndEnabled) continue;
                    var center = slot.transform.position;
                    for (var i = 0; i < 8; i++)
                    {
                        var angle = i * Mathf.PI * 0.25f;
                        var p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (spacing * ring);
                        if (!TrySnapInside(target, p, out var snapped) || CountNear(snapped, spacing) > 0) continue;
                        var distance = FlatDistance(snapped, from);
                        if (distance >= ringDistance) continue;
                        ringBest = snapped;
                        ringDistance = distance;
                        found = true;
                    }
                }
                if (found) return ringBest;
            }
            return best;
        }

        /// <summary>존 사각형을 가장자리에서 zoneEdgeMargin만큼 줄인 안쪽으로 점을 넣는다.</summary>
        Vector3 ClampInside(InteractionZone target, Vector3 world)
        {
            var t = target.transform;
            var local = t.InverseTransformPoint(world);
            var hx = Mathf.Max(0f, target.Size.x * 0.5f - w.rules.ZoneEdgeMargin);
            var hz = Mathf.Max(0f, target.Size.y * 0.5f - w.rules.ZoneEdgeMargin);
            local.x = Mathf.Clamp(local.x, -hx, hx);
            local.z = Mathf.Clamp(local.z, -hz, hz);
            return t.TransformPoint(local);
        }

        /// <summary>점을 존 안쪽으로 넣고 바닥에 붙인다. 붙인 점이 여전히 존 안쪽(가장자리 여유 절반 이상)이면 true. 격자 칸이라 소품 검사도 포함.</summary>
        bool TrySnapInside(InteractionZone target, Vector3 world, out Vector3 snapped)
        {
            if (!w.mover.TrySnapWalkable(ClampInside(target, world), out snapped)) return false;
            var local = target.transform.InverseTransformPoint(snapped);
            var margin = w.rules.ZoneEdgeMargin * 0.5f;
            return Mathf.Abs(local.x) <= target.Size.x * 0.5f - margin && Mathf.Abs(local.z) <= target.Size.y * 0.5f - margin;
        }

        /// <summary>다른 알바(가는 · 일하는 · 대기 위치 포함, 나 빼고) 중 점에서 radius 안에 있는 수.</summary>
        public int CountNear(Vector3 point, float radius)
        {
            var n = 0;
            foreach (var other in w.Workers)
            {
                if (other == w || other.leaving) continue;
                if (FlatDistance(other.OccupiedPosition, point) < radius) n++;
            }
            return n;
        }

        public static void RefreshZoneLists(Registry<InteractionZone> all) // R3-1: 목록을 인자로
        {
            if (zoneListVersion == InteractionZone.ListVersion) return;
            zoneListVersion = InteractionZone.ListVersion;
            DropZones.Clear();
            foreach (var list in RoleZones) list.Clear();
            if (all == null) return; // 컨테이너 없는 씬
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] is not CargoZone zone || zone.Slots.Length == 0) continue;
                DropZones.Add(zone);
                for (var role = 0; role < RoleZones.Length; role++)
                    if (IsRoleZone((StaffRole)role, zone)) RoleZones[role].Add(zone);
            }
        }

        /// <summary>그 직무가 집으러 가는 존 (종류만 봄, 상태와 무관 — 분류 작업대 유무는 `Wants`).</summary>
        public static bool IsRoleZone(StaffRole role, CargoZone zone) => role switch
        {
            StaffRole.Unload => zone is TruckPickupZone, // 하차 = 트럭 → 하차 팔레트만 (M58)
            StaffRole.Scan => zone is StorageZone pallet && pallet.Storage.Kind == StorageKind.Pallet, // 분류 = 하차 팔레트 → 분류 작업대 (+ TryScan, M58)
            StaffRole.Sort => zone is Rail.PlatformZone or StorageZone { Storage: { Kind: StorageKind.Sorted or StorageKind.Pallet or StorageKind.Transfer } }, // 운반 = 색 라인 · 승강장 → 선반, 작업대가 없으면 하차 팔레트 → 선반도 (M58)
            StaffRole.Fresh => zone is Workshop.StationOutputZone or StorageZone { Storage: { Kind: StorageKind.Pallet } }, // 신선 작업장 = 하차 팔레트 · 작업대 출력칸 → 다음 작업대 (IdeaProposal 3.5)
            StaffRole.Pick => zone is ShelfZone or Workshop.StationOutputZone, // 조합대 완성품도 (IdeaProposal 3.5 — 받는 쪽이 가져온다). 상차 = 선반 → 트럭 바로 (2026-12-11, 옛 M24-3 중간 공간 삭제)
            _ => false,
        };

        static float NearestSlotDistance(InteractionZone target, Vector3 from)
        {
            var best = float.MaxValue;
            foreach (var slot in target.Slots)
            {
                if (!slot.isActiveAndEnabled) continue;
                best = Mathf.Min(best, FlatDistance(slot.transform.position, from));
            }
            return best < float.MaxValue ? best : FlatDistance(target.transform.position, from);
        }

        /// <summary>존이 제자리 크기(1)인가. 해금 · 재배치 팝 연출 중(크기 0 → 1)인 존은 위치 계산이 틀어지므로 쓰지 않는다.</summary>
        public static bool IsSettled(InteractionZone target) => Mathf.Abs(target.transform.lossyScale.x - 1f) < 0.01f;

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>어떤 존 사각형에서 WaitZoneClearance 안에 있는가 (대기 자리가 존 바닥을 막지 않게).</summary>
        public static bool NearAnyZone(Registry<InteractionZone> all, Vector3 point) // R3-1: 목록을 인자로
        {
            if (all == null) return false;
            foreach (var other in all)
            {
                var local = other.transform.InverseTransformPoint(point);
                if (Mathf.Abs(local.x) <= other.Size.x * 0.5f + WaitZoneClearance && Mathf.Abs(local.z) <= other.Size.y * 0.5f + WaitZoneClearance) return true;
            }
            return false;
        }
    }
}

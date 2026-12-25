using APC.Interaction;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 하차장 팔레트(공용 보관소) 둘레 존 (GDD 7.2). 근처에서 멈추면 **트럭 화물 내려놓기를 먼저** 하고,
    /// 내려놓을 것이 없으면 선반에 빈자리가 있는 품목만 집는다 (선반 빈자리 − 이미 들고 있는 수).
    /// </summary>
    public sealed class StorageZone : CargoZone, IScanStation
    {
        [SerializeField] SharedStorage storage;

        public SharedStorage Storage => storage;

        public override StorageRepair Repair => storage.Repair;

        // 플레이어는 여기서 집은 상자를 되돌려 놓을 수 있다 (2026-12-02) — 알바는 아니다(가장 가까운 놓을 곳이라 집고 놓기를 반복)
        protected override bool CanReceive(Cargo cargo, Interactor who) => storage.CanAccept(cargo.Info) || ((!who.RestrictToTarget || who.PutsBack) && !(who.PickedHere && cargo.Origin == CargoOrigin.Material) && storage.CanTakeBack(cargo)); // 재료도 방금 집은 것은 되돌리지 않는다 (GiveOrigin은 색 상자 것)

        // 하차 팔레트는 색 상자와 작업대 재료 둘 다 준다 (IdeaProposal 3.4) — 어느 쪽인지는 들고 있는 것에 맞춰 `SharedStorage.CanGive`가
        protected override bool CanPick(Interactor who) => base.CanPick(who) || (storage.Kind == StorageKind.Pallet && who.CanPickOrigin(CargoOrigin.Material));

        protected override void Receive(Cargo cargo, Interactor who)
        {
            if (storage.Kind == StorageKind.Pallet && cargo.Origin is CargoOrigin.Truck or CargoOrigin.Material) who.ReturnedHere = true; // 트럭 상자를 내려놓자마자 다시 집지 않게 — 나갔다 오면 집는다 (M58)
            storage.Store(cargo);
        }

        protected override CargoOrigin GiveOrigin => storage.Kind switch
        {
            StorageKind.Pallet => CargoOrigin.Unscanned, // 하차 팔레트 = 미분류만 줌 (SharedStorage.OriginOnTake와 같게 — 다르면 작업 고정에 걸려 1개만 집힘)
            StorageKind.Transfer => storage.IntakeOrigin,
            _ => CargoOrigin.Storage,
        };

        public override bool HasCargoFor(Interactor who) => storage.HasCargoForShelves(who, this);

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            if (HoldsPick(who)) return false; // 내려놓기 → 스캔 → 집기 (GDD 7.3)
            cargo = storage.TakeForShelves(who, this);
            // 상자는 있는데 하나도 못 집음 (플레이어만): 스캔 팔레트 = 그 색 선반이 다 참(GDD 7.4), 하차 팔레트 = 스캔 팔레트가 다 참
            if (cargo == null && storage.Count.CurrentValue > 0)
            {
                if (storage.Kind == StorageKind.Sorted) Notice(who, storage.CountLabel, LabelPosition, "선반 가득"); // 색 라인 (M24-2)
                else if (storage.Kind == StorageKind.Pallet) Notice(who, storage.CountLabel, LabelPosition, "분류 대기 칸 가득");
                else if (storage.Kind == StorageKind.Transfer) Notice(who, storage.CountLabel, LabelPosition, "창고 입구 가득");
            }
            return cargo != null;
        }

        // ── 스캔 (GDD 7.3, M17-4) — 분류 작업대 보관함(Scan)에서만 (2026-11-24, 옛 하차 칸 공간에서 옮김) ─────────────

        /// <summary>지금까지 끝낸 스캔 수 (모든 하차 칸, 튜토리얼 단계 5-1).</summary>
        public static int ScanCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetScanStatics() => ScanCount = 0;

        Interactor scanner;
        readonly System.Collections.Generic.List<Interactor> helpers = new(); // 같이 스캔하는 사람 (scanner 말고, 최대 MaxScanners − 1)
        float scanProgress;
        float scanElapsed;
        ScanIndicator indicator;

        /// <summary>이 칸 스캔을 이끄는 사람 (게이지 · 스트레스). 없으면 null. 같이 서 있는 사람은 helpers.</summary>
        public Interactor Scanner => scanner;

        /// <summary>같이 스캔하는 인원 (이끄는 사람 포함).</summary>
        public int ScannerCount => scanner == null ? 0 : 1 + helpers.Count;

        public bool HasScanRoom(Interactor who)
            => scanner == null || scanner == who || helpers.Contains(who) || ScannerCount < database.Logistics.MaxScanners;

        /// <summary>스캔 게이지 0~1.</summary>
        public float ScanProgress => scanProgress;

        bool IsPallet => storage != null && storage.Kind == StorageKind.Scan && fullMap == null; // 전체 맵은 LandmarkSorter가 혼자 분류 // 스캔하는 팔레트 (이름은 옛 그대로)

        /// <summary>하차 알바가 스캔하러 올 만한가: 스캔할 수 있다(미분류 1개 이상 · 남은 빈자리 있음). 최소 개수 규칙 없음 (GDD 7.3, M20-1).</summary>
        public bool StaffScanWanted => IsPallet && storage.CanScan;

        /// <summary>
        /// 집기를 미루는가 (플레이어만): 다른 사람이 이 칸을 스캔 중이면 끝날 때까지 기다리고, 내가 스캔할 수 있으면 스캔부터 한다.
        /// 알바(보관 알바)는 스캔 중에도 이미 스캔된 상자를 집는다.
        /// </summary>
        bool HoldsPick(Interactor who)
        {
            if (!IsPallet || who.RestrictToTarget) return false;
            if (scanner != null) return true;
            return who.AllowScan && storage.CanScan;
        }

        /// <summary>그 사람이 지금 이 칸 스캔을 시작 · 계속할 수 있는가 (멈춘 시간은 따로 본다).</summary>
        /// <param name="needRoom">false = 이미 스캔 중인 사람 확인 — 남은 빈자리가 0이 돼도 놓지 않고 게이지를 멈춰 둔다
        /// (다른 스캔 구역이 먼저 끝나 자리를 다 쓰면 이쪽 게이지가 0으로 돌아갔다, 2026-12-02).</param>
        bool CanScanBy(Interactor who, bool needRoom = true)
        {
            if (!who.AllowScan || who.CurrentZone != this) return false;
            if (!needRoom) return storage.UnsortedCount > 0 && (!who.RestrictToTarget || who.Target == this);
            if (who.RestrictToTarget) return who.Target == this && StaffScanWanted;
            // 플레이어: 내려놓을 것이 남았으면 내려놓기부터
            if (who.Stack != null)
            {
                foreach (var cargo in who.Stack.Items)
                {
                    if (storage.CanAccept(cargo.Info)) return false;
                }
            }
            return storage.CanScan; // 남은 빈자리가 없으면 스캔하지 않는다 — 스캔된 상자 · 찌그러진 상자 집기를 막지 않게
        }

        protected override bool AlwaysUpdates => IsPallet; // 스캔 팔레트: 떠난 사람 게이지 · 표시 정리도 매 프레임

        protected override void OnUpdate()
        {
            base.OnUpdate();
            if (!IsPallet) return;
            var config = database.Logistics;

            // 스캔하던 사람이 움직이거나 떠나면 게이지 0 (GDD 7.3)
            if (scanner != null && (!scanner.isActiveAndEnabled || !scanner.IsStill || !CanScanBy(scanner, needRoom: false)))
            {
                // 같이 하던 사람이 남아 있으면 그 사람이 이어받는다 (게이지 유지)
                scanner = null;
                foreach (var helper in helpers)
                {
                    if (helper != null && helper.isActiveAndEnabled && helper.IsStill && CanScanBy(helper, needRoom: false)) { scanner = helper; break; }
                }
                if (scanner == null) scanProgress = 0f;
            }
            if (scanner == null)
            {
                var occupants = Occupants;
                for (var i = 0; i < occupants.Count; i++) // foreach는 IReadOnlyList 열거자 박싱 — 팔레트마다 매 프레임 (2026-11-25 GC)
                {
                    var who = occupants[i];
                    if (who.StillTime < config.ScanStartDelay || !CanScanBy(who)) continue;
                    scanner = who;
                    scanProgress = 0f;
                    scanElapsed = 0f;
                    storage.BeginSort(); // 상자 1개를 작업대 판 위로 (M54-2)
                    break;
                }
            }

            // 같이 스캔하는 사람: 이끄는 사람 말고 멈춰 서서 스캔할 수 있는 사람 (최대 MaxScanners명, 2026-12-02)
            helpers.Clear();
            if (scanner != null)
            {
                var occupants = Occupants;
                for (var i = 0; i < occupants.Count && 1 + helpers.Count < config.MaxScanners; i++)
                {
                    var who = occupants[i];
                    if (who != scanner && who.IsStill && who.StillTime >= config.ScanStartDelay && CanScanBy(who, needRoom: false)) helpers.Add(who);
                }
            }

            // 게이지는 제 색 자리가 남은 상자가 있을 때만 찬다. 1개씩 분류 — 1개당 초 (M45-2 — 옛: 미분류 수 × 1개당 초, 10개까지)
            // 사람 수만큼 빨리 찬다 (2명 = 2배, 2026-12-02)
            if (scanner != null && storage.CanScan)
            {
                var rate = 1f + helpers.Count; // 사람 수만큼 (M56-10 보충 — 옛 M46-7 사람마다 작업 속도 합)
                scanElapsed += Time.deltaTime * rate;
                scanProgress = Mathf.Min(1f, scanElapsed / config.ScanSecondsPerBox);
                if (scanProgress >= 1f)
                {
                    scanner.NotifyWork(storage.SortOne()); // 스트레스 (M27-2)
                    ScanCount++;
                    scanner = null;
                    scanProgress = 0f;
                }
            }

            if (scanner != null && indicator == null) indicator = ScanIndicator.Create(transform, database.Logistics);
            if (indicator != null) indicator.Show(scanner, scanProgress);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            scanner = null;
            helpers.Clear();
            scanProgress = 0f;
            if (indicator != null) indicator.Show(null, 0f);
        }

        Vector3 LabelPosition => (storage.CountLabel != null ? storage.CountLabel.transform.position : transform.position) + Vector3.up * 0.5f;
    }
}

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
        [Inject] APC.Core.Registry<SharedStorage> storages;

        public SharedStorage Storage => storage;

        public override StorageRepair Repair => storage.Repair;

        // 플레이어는 여기서 집은 상자를 되돌려 놓을 수 있다 (2026-12-02) — 알바는 아니다(가장 가까운 놓을 곳이라 집고 놓기를 반복)
        protected override bool CanReceive(Cargo cargo, Interactor who) => storage.CanAccept(cargo.Info) || ((!who.RestrictToTarget || who.PutsBack) && storage.CanTakeBack(cargo));

        protected override void Receive(Cargo cargo, Interactor who)
        {
            if (storage.Kind == StorageKind.Pallet && cargo.Origin == CargoOrigin.Truck) who.ReturnedHere = true; // 트럭 상자를 내려놓자마자 다시 집지 않게 — 나갔다 오면 집는다 (M58)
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
                else if (storage.Kind == StorageKind.Pallet) Notice(who, storage.CountLabel, LabelPosition, SharedStorage.HasSortTable(storages) ? "분류기 가득" : "놓을 곳 없음");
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

        bool IsPallet => false; // 전체 맵은 LandmarkSorter가 혼자 분류 // 스캔하는 팔레트 (이름은 옛 그대로)

        /// <summary>하차 알바가 스캔하러 올 만한가: 스캔할 수 있다(미분류 1개 이상 · 남은 빈자리 있음). 최소 개수 규칙 없음 (GDD 7.3, M20-1).</summary>
        public bool StaffScanWanted => false;

        /// <summary>
        /// 집기를 미루는가 (플레이어만): 다른 사람이 이 칸을 스캔 중이면 끝날 때까지 기다리고, 내가 스캔할 수 있으면 스캔부터 한다.
        /// 알바(보관 알바)는 스캔 중에도 이미 스캔된 상자를 집는다.
        /// </summary>
        bool HoldsPick(Interactor who)
        {
            return false;
        }

        /// <summary>그 사람이 지금 이 칸 스캔을 시작 · 계속할 수 있는가 (멈춘 시간은 따로 본다).</summary>
        /// <param name="needRoom">false = 이미 스캔 중인 사람 확인 — 남은 빈자리가 0이 돼도 놓지 않고 게이지를 멈춰 둔다
        /// (다른 스캔 구역이 먼저 끝나 자리를 다 쓰면 이쪽 게이지가 0으로 돌아갔다, 2026-12-02).</param>
        bool CanScanBy(Interactor who, bool needRoom = true)
        {
            if (!who.AllowScan || who.CurrentZone != this) return false;
            if (!needRoom) return storage.UnsortedCount > 0 && (!who.RestrictToTarget || who.Target == this);
            if (who.RestrictToTarget) return false;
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

        protected override bool AlwaysUpdates => false; // 스캔 팔레트: 떠난 사람 게이지 · 표시 정리도 매 프레임

        protected override void OnUpdate()
        {
            base.OnUpdate();
            return;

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

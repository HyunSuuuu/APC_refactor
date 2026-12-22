using System.Collections.Generic;
using APC.Core;
using APC.Data;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>보관 더미의 쓰임 (GDD 7.2 · 7.2a).</summary>
    public enum StorageKind
    {
        /// <summary>하차장 팔레트: 트럭에서 꺼낸 일반 화물만 받는다.</summary>
        Pallet,

        // 1~5 = 옛 반품 팔레트 · 재포장 상자 팔레트 · (검수 출력) · 재포장 입력 · 쓰레기 출력 (M23-1 반품 · 쓰레기장 삭제, 2026-11-28) — 프리팹에 저장된 숫자를 지키려고 비워 둠

        /// <summary>스캔 작업대 (스캔 모듈 가운데, 2026-11-24 · M24-2): 하차 칸 공간에서 온 미분류 상자를 받는다. 스캔해 색이 정해지면 그 색 분류대(Sorted)로 옮겨 간다.</summary>
        Scan = 6,

        /// <summary>임시 분류대 (스캔 모듈 모서리, M24-2): `item` 색 상자만 스캔 작업대에서 자동으로 받고, 선반 빈자리만큼 준다 (운반 알바 · 플레이어).</summary>
        Sorted = 7,

        /// <summary>옛 상차 구역 중간 공간 (M24-3) — 2026-12-11 삭제(상차 모듈 팔레트 없앰, 선반 → 트럭 바로). 프리팹 번호를 지키려고 남김.</summary>
        Loading = 8,
    }

    /// <summary>
    /// 공용 보관소 본체 (GDD 7.2). 트럭에서 꺼낸 화물만 받고, 품목을 섞어 바닥 팔레트에 쌓는다.
    /// 존은 따로 있다 — 내려놓기 존(트럭 쪽) / 집기 존(선반 쪽). 스캔 모듈 팔레트도 같은 더미를 쓴다 (`kind`).
    /// </summary>
    public sealed class SharedStorage : MonoBehaviour, IBeltStart, IBeltEnd, IOverflowStorage
    {
        APC.Core.Registration<SharedStorage> registration; // 켜진 동안 Registry<SharedStorage>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<SharedStorage> registry) => registration.Bind(registry, this);
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] Warehouse warehouse; // R2-5
        [Inject] CarriedIndex carried; // R3-1
        [Inject] Visuals.LabelSpread labelSpread; // 옛 Billboard 정적 목록 (남김 다시 고치기)
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] CargoPool cargoPool; // R9-1: 더미에서 꺼낼 때 GameObject로 되살림
        [SerializeField] StorageKind kind = StorageKind.Pallet;
        [SerializeField, Tooltip("분류대(Sorted)가 받는 색 품목 (M24-2). 다른 종류는 비워 둔다")] ItemDefinition item;
        [SerializeField] Transform pileRoot;
        [SerializeField, Tooltip("하차 칸 = 2 × 2 한 층(4개)씩 위로 쌓기 (2026-11-17)")] CargoGridLayout layout = new(2, 2, 0.6f, 0.5f);
        [SerializeField] TMP_Text countLabel;
        [SerializeField, Tooltip("분류 작업대 판 위 자리 (M54-2, 임시 보관함 = Scan만): 분류하는 동안 상자 1개가 여기 와 있다. 비우면 보관함에서 바로 색 라인으로")] Transform bench;

        [SerializeField, Min(0), Tooltip("보이는 상자 수 (넘는 상자는 개수만, M54-1 색 라인 — 좁은 라인에 25개 탑이 되지 않게). 0 = 기본(임시 보관함은 LogisticsConfig, 그 밖은 모두)")] int visibleMax;

        /// <summary>분류 작업대 판 위 자리 (M54-2). 작업대가 없는 더미는 null — 벨트 설치는 이것으로 임시 보관함을 알아본다(M54-3).</summary>
        public Transform Bench => bench != null ? bench : null; // 비운 직렬화 필드는 C# null이 아님 — `is { }` 검사가 통과해 버림

        Cargo onBench; // 작업대 판 위에서 분류를 기다리는 상자 (더미 목록에는 남아 있음 — CargoPile.Detach)


        readonly ReactiveProperty<int> count = new(0);
        CargoPile pile;
        int capacity;

        // 분류 알바가 집으러 오는 중인 스캔된 상자 수 (품목별, 2026-11-26). 다른 알바 · 플레이어는 이만큼 덜 본다 — 상자 3개에 여러 명이 몰려가던 것
        readonly Dictionary<ItemDefinition, int> plannedBoxes = new();
        static readonly Dictionary<ItemDefinition, int> SkipScratch = new(); // 메인 스레드 · 재진입 없음


        public ReadOnlyReactiveProperty<int> Count => count;
        public int Capacity => capacity;
        /// <summary>쌓인 상자 데이터 (읽기만 — 넘침 · 그림, R9-1).</summary>
        public CargoPile Pile => pile;
        public StorageKind Kind => kind;

        /// <summary>분류대(Sorted)가 받는 색 품목. 다른 종류는 null.</summary>
        public ItemDefinition Item => item;

        /// <summary>수량 글자 (떠오르는 알림 글자의 폰트 · 모양 원본으로도 쓴다).</summary>
        public TMP_Text CountLabel => countLabel;
        public bool HasSpace => pile.Count < Limit;

        /// <summary>넣을 수 있는 최대 — 하차 팔레트(Pallet)는 정량 × `ShelfOverfillRatio`(1.5, 선반과 같음 · 2026-12-12 사용자), 그 밖은 정량. 고장(용량 0)이면 0.</summary>
        public int Limit => kind == StorageKind.Pallet ? Mathf.FloorToInt(capacity * database.Logistics.ShelfOverfillRatio) : capacity;


        // 보라(D)도 일반 상자와 같은 격자 (2026-12-09 큰 상자 삭제 — 옛 M38-2 절반 크기 · 한 줄 쌓기 없앰)
        void Awake()
        {
            pile = new CargoPile(pileRoot, layout.GetLocalPosition, () => database.Carry, () => cargoPool);
            Repair = StorageOverflow.Attach(gameObject, this, pileRoot, isShelf: false).Repair; // 90% 휘청 · 가득 5초 뒤 넘어짐 → 고장 (2026-12-09 · 10)
        }

        /// <summary>넘쳐서 고장 났을 때 수리 (2026-12-10).</summary>
        public StorageRepair Repair { get; private set; }

        public int Stored => pile.Count;

        /// <summary>넘침으로 쌓인 상자를 모두 뺀다 (StorageOverflow가 흩뿌린 뒤 Release).</summary>
        public void DumpAll(List<Cargo> into)
        {
            for (var i = pile.Count - 1; i >= 0; i--) into.Add(Take(i));
            count.Value = 0;
        }

        int savedCapacity; // 고장 난 동안 (용량 0) 원래 용량

        /// <summary>고장 (터진 뒤 수리 전, 2026-12-10): 용량 0 = 받기 · 벨트 · 빈자리 계산이 모두 막힌다.</summary>
        public void SetBroken(bool broken)
        {
            if (broken == (savedCapacity > 0)) return;
            if (broken) (savedCapacity, capacity) = (capacity, 0);
            else (capacity, savedCapacity) = (savedCapacity, 0);
            if (!broken) countLabel.SetText("{0}/{1}", count.Value, capacity);
        }

        void Put(Cargo cargo)
        {
            pile.Add(cargo);
            count.Value = pile.Count;
        }

        Cargo Take(int index) => pile.RemoveAt(index);

        // 쌓이는 자리 (첫 두 층, 실행 중엔 용량만큼)
        void OnDrawGizmos()
        {
            var n = Application.isPlaying && capacity > 0 ? capacity : layout.columns * layout.rows * 2;
            CargoGizmos.DrawSlots(pileRoot != null ? pileRoot : transform, layout.GetLocalPosition, n, new Color(1f, 0.8f, 0.2f), CargoGizmos.BoxSize);
        }

        void OnEnable()
        {
            registration.Enable(this);
            pile.Shown = true;
        }

        void OnDisable()
        {
            registration.Disable(this);
            pile.Shown = false;
        }

        /// <summary>쌓인 상자를 모두 없앤다 (팔레트를 배치에서 빼고 [적용], M31-5 — 남은 상자는 삭제).</summary>
        public void ClearCargo()
        {
            pile.Clear();
            count.Value = 0;
        }

        /// <summary>그 품목 보관 수.</summary>
        public int CountOf(ItemDefinition item)
        {
            var n = 0;
            for (var i = 0; i < pile.Count; i++)
            {
                ref readonly var cargo = ref pile[i];
                if (cargo.Item == item && cargo.State == CargoState.Normal && !cargo.Unsorted) n++; // 미분류 · 금은 그 색 재고가 아니다
            }
            return n;
        }

        void Start()
        {
            var config = database.Logistics;
            capacity = kind switch
            {
                StorageKind.Scan => config.ScanPalletCapacity,
                StorageKind.Sorted => config.SortPalletCapacity,
                _ => config.SharedStorageCapacity,
            };
            if (kind == StorageKind.Scan) pile.VisibleMax = config.ScanTableVisibleMax; // 한 줄 탑이 너무 높아지지 않게 (2026-12-13 사용자)
            if (visibleMax > 0) pile.VisibleMax = visibleMax;
            count.Subscribe(n => countLabel.SetText("{0}/{1}", n, capacity)).AddTo(this);
            if (cameraRig != null) cameraRig.HideWhenZoomedOut(countLabel, this); // 줌아웃하면 용량 글자 숨김 (2026-11-30)
            if (!countLabel.TryGetComponent<Visuals.Billboard>(out var billboard)) return;
            billboard.KeepApart(countLabel, labelSpread);
            billboard.PullToCamera = Shelf.LabelPull; // 높이 쌓인 상자 · 앞에 놓인 선반에 안 가리게 (선반 글자와 같게, 2026-12-14 사용자 — 옛 4m)
        }

        void OnDestroy()
        {
            count.Dispose();
            pile.Forget();
        }

        /// <summary>
        /// 빈자리가 있고: 하차 칸 공간 = **이 하차 칸 트럭**에서 꺼낸 화물 (하차 칸마다 따로, GDD 7.2),
        /// 스캔 팔레트 = 하차 칸 공간에서 꺼낸 미분류 상자.
        /// </summary>
        public bool CanAccept(in CargoInfo cargo)
        {
            if (pile.Count >= Limit) return false;
            return kind switch
            {
                StorageKind.Pallet => cargo.Origin == CargoOrigin.Truck && cargo.Home == this,
                StorageKind.Scan => cargo.Origin == CargoOrigin.Unscanned, // 미분류 · 벨트 스캔 구역에서 색이 정해진 상자 (M20-5)
                _ => false,
            };
        }

        /// <summary>여기서 꺼낸 상자를 그대로 되돌려 놓을 수 있는가 (플레이어만 — StorageZone, 2026-12-02).</summary>
        public bool CanTakeBack(Cargo cargo) => pile.Count < Limit && ReferenceEquals(cargo.TakenFrom, this) && cargo.Origin == OriginOnTake(cargo.Info);

        /// <summary>벨트 End: 받는 종류이고, 이 더미로 벨트에서 오는 수를 빼도 자리가 남음.</summary>
        public bool Wants(in CargoInfo cargo) => CanAccept(in cargo) && BeltRoom > 0;

        /// <summary>벨트로 받을 빈자리 = 용량 − 위 − 이 더미로 바로 들어오는 벨트 위 상자 (분리 지점이 줄을 고를 때도, M40-4).</summary>
        public int BeltRoom
        {
            get
            {
                var room = Limit - pile.Count;
                var belts = conveyorBelts;
                for (var i = 0; i < belts.Count; i++) // 벨트 · 지점이 매 프레임 묻는다 — 람다 · foreach 박싱 없이
                {
                    if (ReferenceEquals(belts[i].End, this)) room -= belts[i].CargoCount;
                }
                return room;
            }
        }

        public bool HasBeltSpace => BeltRoom > 0;

        public bool CanTakeFromBelt(ConveyorBelt from, in CargoInfo cargo) => CanAccept(in cargo);

        /// <summary>
        /// 벨트 Start (GDD 7.10): 사람이 집는 것과 같은 조건(FindForShelves)인 화물 중 End가 원하는 것을 최근 것부터.
        /// </summary>
        public Cargo TakeForBelt(IBeltEnd end)
        {
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                var candidate = pile[i]; // 사본 — End는 꺼낸 뒤 출처로 받을지 정한다
                if (!CanGive(in candidate) || !ConveyorBelt.Settled(candidate.LandedAt, database.Logistics)) continue;
                candidate.Origin = OriginOnTake(in candidate);
                if (!end.Wants(in candidate)) continue;
                var cargo = Take(i);
                cargo.Origin = OriginOnTake(cargo.Info);
                count.Value = pile.Count;
                return cargo;
            }
            return null;
        }

        /// <summary>벨트 끝 자리에서 GameObject로 만들어 더미로 날린다 (R9-1).</summary>
        public void ReceiveFromBelt(ConveyorBelt from, in CargoInfo cargo) => Store(from.Spawn(in cargo, from.Length));

        /// <summary>벨트 철거 · 회차: 이 더미 출처로 되돌려 쌓는다 (넘침 허용). 하차 칸 공간은 트럭 화물로.</summary>
        public void ReturnFromBelt(Cargo cargo)
        {
            if (kind == StorageKind.Pallet)
            {
                cargo.Origin = CargoOrigin.Truck;
                cargo.Home = this;
            }
            Store(cargo);
        }

        public void Store(Cargo cargo)
        {
            // 스캔 작업대에 색이 정해진 상자가 오면(스캔 완료 · 벨트 스캔 구역) 그 색 분류대로 (M24-2). 분류대가 없으면 작업대에 남김
            if (kind == StorageKind.Scan && !cargo.Unsorted && cargo.State == CargoState.Normal && SortedNear(cargo.Item) is { } sorted)
            {
                sorted.Put(cargo);
                return;
            }
            Put(cargo);
        }

        /// <summary>
        /// 선반에 빈자리가 남은 품목만 꺼낸다 (선반 빈자리 − 이미 들고 가는 수, GDD 7.2 확정 규칙).
        /// 최근에 들어온 것부터 찾는다 (착지한 것 먼저). 없으면 null.
        /// </summary>
        /// <param name="who">집는 사람 — 그 사람이 at 존에 잡아 둔 예약은 빼지 않는다 (2026-11-26). 벨트 · 플레이어 확인은 null.</param>
        public Cargo TakeForShelves(APC.Interaction.Interactor who = null, APC.Interaction.InteractionZone at = null)
        {
            var i = FindForShelves(who, at);
            if (i < 0) return null;

            var cargo = Take(i);
            cargo.Origin = OriginOnTake(cargo.Info);
            cargo.TakenFrom = this;
            count.Value = pile.Count;
            return cargo;
        }

        static CargoOrigin OriginOnTake(in CargoInfo cargo) => cargo.Unsorted ? CargoOrigin.Unscanned : CargoOrigin.Storage;

        /// <summary>TakeForShelves로 꺼낼 화물이 있는가 (꺼내지 않음, 분류 알바용).</summary>
        public bool HasCargoForShelves(APC.Interaction.Interactor who = null, APC.Interaction.InteractionZone at = null) => FindForShelves(who, at) >= 0;

        /// <summary>
        /// 분류 알바 예약용: 지금 집으면 선반에 갈 화물을 품목별로 최대 max개까지 센다 (꺼내지 않음).
        /// TakeForShelves와 같은 순서(최근 것부터) · 같은 조건. 결과는 plan에 비우고 채운다 (알바가 재사용 — 판단마다 new 방지, 2026-11-26). 합계를 돌려준다.
        /// </summary>
        public int PlanForShelves(int max, Dictionary<ItemDefinition, int> plan)
        {
            plan.Clear();
            FillSkip(null, null);
            var total = 0;
            for (var i = pile.Count - 1; i >= 0 && total < max; i--)
            {
                ref readonly var cargo = ref pile[i];
                var item = cargo.Item;
                if (cargo.State != CargoState.Normal || (cargo.Unsorted && (kind != StorageKind.Pallet || HasSortTable(Storages)))) continue; // 분류 전 상자는 분류해야 집는다 — 분류 테이블이 없으면 하차 칸에서 바로 (M45-3)
                if (SkipPlanned(item)) continue; // 다른 분류 알바가 이미 계획한 상자
                plan.TryGetValue(item, out var taken);
                if (ShelfAllowance(item) - taken <= 0) continue;
                plan[item] = taken + 1;
                total++;
            }
            return total;
        }

        int FindForShelves(APC.Interaction.Interactor who, APC.Interaction.InteractionZone at)
        {
            FillSkip(who, at);
            var flying = -1; // 아직 날아오는 중인 상자는 쌓인 상자가 없을 때만 — 하차 트럭이 방금 쏟은 상자가 먼저 집혔다 (2026-12-02)
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                ref readonly var candidate = ref pile[i];
                // 알바가 집으러 오는 중인 상자는 다른 알바만 건너뛴다 — 플레이어까지 막아 선반에 자리가 있는데 '선반 가득'이 떴음 (2026-12-12 사용자)
                if (candidate.State == CargoState.Normal && (!candidate.Unsorted || !HasSortTable(Storages)) && (who == null || who.RestrictToTarget) && SkipPlanned(candidate.Item)) continue;
                if (!CanGive(in candidate, who, at)) continue;
                if (Time.time >= candidate.LandedAt) return i;
                if (flying < 0) flying = i;
            }
            return flying;
        }

        /// <summary>분류 알바가 이 더미에서 집을 상자를 예약한다 (출발할 때, 품목별).</summary>
        public void ReserveBoxes(ItemDefinition item, int count)
        {
            plannedBoxes.TryGetValue(item, out var n);
            plannedBoxes[item] = n + count;
        }

        public void UnreserveBoxes(ItemDefinition item, int count)
        {
            if (!plannedBoxes.TryGetValue(item, out var n)) return;
            if (n - count > 0) plannedBoxes[item] = n - count;
            else plannedBoxes.Remove(item);
        }

        /// <summary>품목별로 건너뛸 수 = 계획된 상자 − 집는 사람 자신의 예약 (같은 품목 상자는 서로 바꿔도 되므로 위에서부터 그만큼 남의 몫으로 본다).</summary>
        void FillSkip(APC.Interaction.Interactor who, APC.Interaction.InteractionZone at)
        {
            SkipScratch.Clear();
            foreach (var pair in plannedBoxes)
            {
                var skip = pair.Value - (who != null ? who.Reserved(at, pair.Key) : 0);
                if (skip > 0) SkipScratch[pair.Key] = skip;
            }
        }

        static bool SkipPlanned(ItemDefinition item)
        {
            if (item == null || !SkipScratch.TryGetValue(item, out var skip)) return false;
            if (skip > 1) SkipScratch[item] = skip - 1;
            else SkipScratch.Remove(item);
            return true;
        }

        // ── 하차 스캔 (GDD 7.2a, M17-4) ─────────────────────────────

        /// <summary>미분류 상자 수.</summary>
        public int UnsortedCount
        {
            get
            {
                var n = 0;
                for (var i = 0; i < pile.Count; i++)
                {
                    if (pile[i].Unsorted) n++;
                }
                return n;
            }
        }

        /// <summary>분류 테이블(임시 보관함)이 놓였나 (M45-3, M54-1 분류 작업대). 없으면(Lv.1 · 작업대 전) 운반 알바가 하차 칸 → 선반 바로.</summary>
        public static bool HasSortTable(Core.Registry<SharedStorage> all) // R3-1: 목록을 인자로
        {
            foreach (var storage in all ?? None)
            {
                if (storage.kind == StorageKind.Scan) return true;
            }
            return false;
        }

        static readonly Core.Registry<SharedStorage> None = new(); // 컨테이너 없는 씬 = 빈 목록
        Core.Registry<SharedStorage> Storages => registration.Registry ?? None;

        /// <summary>분류할 수 있는가: 제 색에 남은 빈자리가 있는 분류 전 상자가 하나라도 있다 (M45-2).</summary>
        public bool CanScan => NextSortable() >= 0;

        static readonly Dictionary<ItemDefinition, int> SortRoom = new();

        /// <summary>다음에 분류할 상자 = 나중에 온 것부터(후입선출 — 하차 칸과 같음, 2026-12-10 사용자), 제 색 `ScanRoom` ≥ 1인 분류 전 상자 (M45-2). 없으면 −1.</summary>
        int NextSortable()
        {
            SortRoom.Clear();
            var flying = -1; // 날아오는 중인 상자는 쌓인 상자가 없을 때만 (FindForShelves와 같음)
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                ref readonly var cargo = ref pile[i];
                if (!cargo.Unsorted || cargo.Item == null) continue;
                if (!SortRoom.TryGetValue(cargo.Item, out var room)) SortRoom[cargo.Item] = room = ScanRoom(cargo.Item, this);
                if (room <= 0) continue;
                if (Time.time >= cargo.LandedAt) return i;
                if (flying < 0) flying = i;
            }
            return flying;
        }

        /// <summary>
        /// 하차 때 상자 색 (M45-2 — 옛: 스캔할 때). 들어올 수 있는 색 중 색 가중치(6.2)로 무작위.
        /// 새 지역 조건 (M45-5): 지역이 열렸고(회사 해금 레벨) · 그 색 선반 · 그 색 상차 칸(`OutboundBay.HasBayFor`, 2026-12-11)이 있고 · 분류 모듈이 있어야. 첫 지역(갈색, 해금 Lv.1)만 분류 모듈 없이.
        /// 들어올 색이 하나도 없으면 첫 회사 색.
        /// </summary>
        public static ItemDefinition PickInboundItem(Core.Registry<SharedStorage> storages, Core.Registry<OutboundBay> bays, Warehouse warehouse, GameDatabase database, int level) // R2-5: 창고 · 설정 · 레벨을 인자로, R3-1: 목록도
        {
            CollectScanColors(ScanColors, warehouse, database);
            var sorting = HasSortTable(storages);
            ScanColors.RemoveAll(c => c.UnlockLevel > level || (!sorting && c.UnlockLevel > 1) || !OutboundBay.HasBayFor(bays, c)); // 그 색 상차 칸도 있어야 (2026-12-11)
            if (ScanColors.Count > 0) return PickColor(ScanColors, null).Items[0];
            var companies = database.Companies;
            return companies.Count > 0 && companies[0].Items.Count > 0 ? companies[0].Items[0] : null;
        }

        /// <summary>스캔 결과로 나올 수 있는 색 = 선반이 놓인 색. D 가구는 `Warehouse.LargeOpen`일 때만 (M31-8 — 옛: D 제외, D 전용 트럭).</summary>
        static void CollectScanColors(List<CompanyDefinition> into, Warehouse warehouse, GameDatabase database)
        {
            into.Clear();
            if (warehouse == null) return;
            var largeOpen = Warehouse.LargeOpen(warehouse);
            foreach (var company in database.Companies)
            {
                if (company == null || (company.IsLarge && !largeOpen) || company.Items.Count == 0) continue;
                if (warehouse.HasShelf(company.Items[0])) into.Add(company);
            }
        }

        static readonly List<CompanyDefinition> ScanColors = new();

        /// <summary>
        /// 그 색으로 더 스캔해 줄 수 있는 수 = 선반 빈자리 − 하차 칸 공간에 그 색으로 스캔돼 있는 상자 − 들고 가는 상자 (선반행 · 회차 되돌릴 상차용).
        /// 보관 알바 예약은 공간에 있는 상자를 예약한 것이라 따로 빼지 않는다 (두 번 빠지지 않게).
        /// </summary>
        /// <param name="station">스캔하는 작업대 — 분류대 빈자리는 그 작업대 모듈 것만 (2026-12-02, 스캔 구역 2개). null = 모든 분류대.</param>
        public int ScanRoom(ItemDefinition item, SharedStorage station = null)
        {
            var warehouse = this.warehouse;
            if (warehouse == null) return 0;
            var room = warehouse.GetShelfFreeSpace(item) - warehouse.CountCarried(item, CargoOrigin.Storage) - warehouse.CountCarried(item, CargoOrigin.Shelf);
            foreach (var storage in Storages)
            {
                if (storage.kind is StorageKind.Scan or StorageKind.Sorted) room -= storage.CountOf(item); // 작업대 · 분류대에 그 색으로 스캔돼 기다리는 상자
            }
            // 벨트 스캔 구역에서 색이 정해져 스캔 팔레트로 가는 중인 상자 (M20-5)
            var onBelt = ConveyorBelt.CountOnBelts(conveyorBelts, _ => true, c => !c.Unsorted && c.Item == item && c.State == CargoState.Normal); // 벨트는 모두 스캔 작업대로 감 — 지점 앞 구간도 (M40-5)
            room -= onBelt;
            return Mathf.Min(room, SortedFree(item, station) - onBelt); // 분류대 빈자리까지만 (M24-2)
        }

        /// <summary>
        /// 분류 1회 (GDD 7.2a, M45-2): 분류 전 상자 1개를 (색은 하차 때 정해짐) 그 색 칸으로 옮긴다. 옮긴 수(0 · 1)를 돌려준다.
        /// 옛: 10개까지 한 번에 · 색은 이때 무작위 · 정확도로 오분류 (M25-1) — 없앴다.
        /// </summary>
        public int SortOne()
        {
            var i = BenchIndex();
            if (i < 0) i = NextSortable();
            onBench = null;
            if (i < 0) return 0;
            var info = pile[i];
            info.State = CargoState.Normal;
            info.Unsorted = false;
            if (kind == StorageKind.Scan && SortedNear(info.Item) is { } sorted)
            {
                // 그 색 라인으로 날아가며 겉모습이 바뀐다 (옛: 더미 안에서 Reveal → MoveRevealedToSorted)
                var cargo = pile.RemoveAt(i);
                cargo.Reveal(info.Item, CargoState.Normal, 0f);
                sorted.Put(cargo);
                count.Value = pile.Count;
            }
            else
            {
                pile.SetInfo(i, in info);
                pile.Punch(i, 0.35f, 0.25f);
            }
            MoveRevealedToSorted();
            return 1;
        }

        /// <summary>
        /// 분류 시작 (M54-2): 다음 상자 1개를 임시 보관함에서 작업대 판 위(`bench`)로 옮겨 둔다 — 분류가 끝나면 그 상자가 색 라인으로 간다.
        /// 더미 목록에는 남는다(개수 · 넘침 그대로). 판 위에 이미 분류할 상자가 있거나 `bench`가 없으면 그대로.
        /// </summary>
        public void BeginSort()
        {
            if (bench == null || BenchIndex() >= 0) return;
            var i = NextSortable();
            if (i < 0) return;
            onBench = pile.Detach(i); // 더미에 남긴 채 GameObject로 (보이는 수를 넘어 숨은 상자였어도)
            var carry = database.Carry;
            var t = onBench.transform;
            t.DOKill();
            t.DOJump(bench.position, carry.JumpPower, 1, carry.FlyDuration);
            t.DORotateQuaternion(bench.rotation, carry.FlyDuration);
        }

        /// <summary>판 위 상자의 더미 번호 — 아직 더미에 있고 분류할 수 있을 때만, 아니면 −1.</summary>
        int BenchIndex()
        {
            if (onBench == null || !onBench.Unsorted || onBench.Item == null || ScanRoom(onBench.Item, this) <= 0) return -1;
            return pile.IndexOfBody(onBench);
        }

        /// <summary>작업대에서 색이 정해진 상자를 그 색 분류대로 옮긴다 (M24-2). 분류대가 없는 색은 남긴다.</summary>
        void MoveRevealedToSorted()
        {
            if (kind != StorageKind.Scan) return;
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                ref readonly var info = ref pile[i];
                if (info.Unsorted || info.State != CargoState.Normal || SortedNear(info.Item) is not { } sorted) continue;
                sorted.Put(pile.RemoveAt(i));
            }
            count.Value = pile.Count;
        }

        /// <summary>그 색 분류대가 하나라도 놓였나 (M31-8 — 보라 분류대가 있어야 D가 열림).</summary>
        public static bool HasSorted(Core.Registry<SharedStorage> all, ItemDefinition item) // R3-1: 목록을 인자로
        {
            foreach (var storage in all ?? None)
            {
                if (storage.kind == StorageKind.Sorted && storage.item == item) return true;
            }
            return false;
        }

        /// <summary>같은 분류 작업대끼리 묶기 (M54-1: 분류 작업대 오브젝트 = `PlacedObject`, 옛 분류 모듈 = 그 공간 루트).</summary>
        Component Module => group != null ? group : group = (Component)GetComponentInParent<Site.PlacedObject>(true) ?? areas.Of(this)?.Root;

        Component group; // 작업대 · 라인은 서로 떨어지지 않는다 — 한 번 찾아 둠 (분류 판단마다 불림)

        /// <summary>그 분류대가 이 작업대 몫인가: 같은 작업대에 그 색 라인이 있으면 그것만, 없으면 모든 작업대 것.</summary>
        static bool Serves(SharedStorage sorted, ItemDefinition item, Component module, bool ownExists)
            => sorted.kind == StorageKind.Sorted && sorted.item == item && (!ownExists || sorted.Module == module);

        bool HasOwnSorted(ItemDefinition item, Component module) // R3-1: 인스턴스로 (목록)
        {
            if (module == null) return false;
            foreach (var storage in Storages)
            {
                if (storage.kind == StorageKind.Sorted && storage.item == item && storage.Module == module) return true;
            }
            return false;
        }

        /// <summary>
        /// 이 작업대에서 스캔한 그 색 상자를 보낼 분류대 (자리 있는 것 먼저). 없으면 null.
        /// 같은 모듈 분류대 먼저 — 스캔 구역이 2개면 두 번째 작업대 상자가 첫 번째 구역 분류대로 갔다 (2026-12-02).
        /// </summary>
        SharedStorage SortedNear(ItemDefinition item)
        {
            var module = Module;
            var own = HasOwnSorted(item, module);
            SharedStorage fallback = null;
            foreach (var storage in Storages)
            {
                if (!Serves(storage, item, module, own)) continue;
                if (storage.pile.Count < storage.capacity) return storage;
                fallback ??= storage;
            }
            return fallback;
        }

        /// <summary>그 색 분류대 빈자리 합 (station이 있으면 그 작업대 몫만). 분류대가 하나도 없으면 int.MaxValue (작업대에 남는다).</summary>
        int SortedFree(ItemDefinition item, SharedStorage station) // R3-1: 인스턴스로 (목록)
        {
            var module = station != null ? station.Module : null;
            var own = HasOwnSorted(item, module);
            var free = 0;
            var any = false;
            foreach (var storage in Storages)
            {
                if (!Serves(storage, item, module, own)) continue;
                any = true;
                free += storage.capacity - storage.pile.Count;
            }
            return any ? free : int.MaxValue;
        }

        /// <summary>색 가중치 비율로 무작위, 남은 빈자리 ≥ 1인 색만.</summary>
        static CompanyDefinition PickColor(List<CompanyDefinition> colors, Dictionary<CompanyDefinition, int> room)
        {
            var total = 0f;
            foreach (var company in colors)
            {
                if (room == null || room[company] > 0) total += company.Weight;
            }
            var roll = Random.value * total;
            CompanyDefinition last = null;
            foreach (var company in colors)
            {
                if (room != null && room[company] <= 0) continue;
                last = company;
                roll -= company.Weight;
                if (roll < 0f) return company;
            }
            return last;
        }

        /// <summary>
        /// 이 화물을 지금 내줘도 되는가. 하차 칸 공간 = 미분류 상자만, 스캔 팔레트에 자리가 있을 때 (스캔은 스캔 모듈에서만, 2026-11-24).
        /// 그 밖 = 스캔된 일반 상자만, 선반 여유가 있을 때.
        /// </summary>
        bool CanGive(in CargoInfo candidate, APC.Interaction.Interactor who = null, APC.Interaction.InteractionZone at = null) => kind switch
        {
            // 플레이어가 이미 든 수는 한도에서 뺀다 — 놓을 곳 없는 상자를 들지 않게 (CarriedIndex.HeldByPlayer, 2026-12-02)
            // 플레이어는 분류를 건너뛰고 선반으로 가져갈 수도 있다 — 그 색 선반에 자리가 있으면 (M45-2). 분류 테이블이 없으면 알바도 (M45-3, 운반 알바)
            StorageKind.Pallet => candidate.Unsorted
                                  && (ScanAllowance() - CarriedIndex.HeldByPlayer(who, null, default, unsortedOnly: true) > 0
                                      || (who != null && (!who.RestrictToTarget || !HasSortTable(Storages)) && Warehouse.CanHandle(who, candidate.Item) && ShelfAllowanceFor(who, candidate.Item) - CarriedIndex.HeldByPlayer(who, candidate.Item, CargoOrigin.Unscanned) > 0)),
            _ => !candidate.Unsorted && candidate.State == CargoState.Normal
                 && ShelfAllowanceFor(who, candidate.Item) + (who != null ? who.Reserved(at, candidate.Item) : 0)
                    - CarriedIndex.HeldByPlayer(who, candidate.Item, CargoOrigin.Storage) - CarriedIndex.HeldByPlayer(who, candidate.Item, CargoOrigin.Shelf) > 0,
        };

        /// <summary>스캔 팔레트에 더 보낼 수 있는 미분류 상자 수 = 스캔 팔레트 빈자리 합 − 들고 가는 · 벨트 위 미분류.</summary>
        public int ScanAllowance() // R3-1: 인스턴스로 (벨트 목록 주입)
        {
            var free = 0;
            foreach (var storage in Storages)
            {
                if (storage.kind == StorageKind.Scan) free += storage.capacity - storage.pile.Count;
            }
            if (free <= 0) return 0;
            free -= ConveyorBelt.CountOnBelts(conveyorBelts, _ => true, c => c.Unsorted);
            return free - carried.Unsorted;
        }

        /// <summary>
        /// 그 품목을 선반에 더 보낼 수 있는 수 = 선반 빈자리 − 이미 들고 가는 수 − 분류 알바 예약
        /// − 선반에서 꺼내 들고 있는 상차용 상자 수(회차하면 되돌릴 자리, M17-1).
        /// </summary>
        /// <summary>플레이어는 알바 예약(선반 자리)을 빼지 않는다 — 알바가 잡아 둔 자리 때문에 빈 선반을 두고 '선반 가득'이 떴음 (2026-12-12 사용자). 넘침 여유(1.5배)가 있어 조금 넘쳐도 됨.</summary>
        int ShelfAllowanceFor(APC.Interaction.Interactor who, ItemDefinition item)
            => ShelfAllowance(item) + (who != null && !who.RestrictToTarget ? warehouse.GetReservedShelfSpace(item) : 0);

        public int ShelfAllowance(ItemDefinition item)
        {
            var warehouse = this.warehouse;
            return warehouse.GetShelfFreeSpace(item) - warehouse.CountCarried(item, CargoOrigin.Storage) - warehouse.CountCarried(item, CargoOrigin.Shelf) - warehouse.GetReservedShelfSpace(item);
        }
    }
}

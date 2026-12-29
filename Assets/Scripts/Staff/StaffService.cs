using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Economy;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>고용 탭 후보 1명 (GDD 10.1). 고용하면 Hired가 켜지고 다음 교체(파트 · 새로고침)까지 그 자리에 남는다.</summary>
    public sealed class StaffCandidate
    {
        public StaffCandidate(StaffRole role, StaffStats stats, bool costume, bool free = false)
        {
            Role = role;
            Stats = stats;
            Costume = costume;
            Free = free;
        }

        /// <summary>고용금 0 (튜토리얼 첫 고용, GDD 12).</summary>
        public bool Free { get; }

        /// <summary>정해져 나온 직무 (고용 뒤 바꿀 수 없음, GDD 10.1 · 2026-11-18).</summary>
        public StaffRole Role { get; }
        public StaffStats Stats { get; }
        /// <summary>코스튬 알바 (아니면 물류 유니폼, GDD 10.1).</summary>
        public bool Costume { get; }
        public bool Hired { get; internal set; }
        internal int Look; // 코스튬 모델 번호 — 카드 얼굴과 고용한 알바가 같게 (0 = 아직 안 정함, 저장 안 함)
    }

    /// <summary>고용할 수 없는 이유.</summary>
    public enum HireBlock { None, Hired, Cash, NoForklift, Full } // Full = 알바 자리 수 × 3 (M50-4)

    /// <summary>
    /// 알바 명단 · 후보 · 고용 (GDD 10.1, 11.3). 씬에 하나 둔다 (Site/Logistics).
    /// 후보는 [공고]로만 다시 뽑는다 (M50-5: 하루 첫 공고 무료 · 뒤로 비싸짐, 날이 바뀌면 후보 사라짐 · 가격 처음으로 — 옛 30분 자동 교체 · 새로고침 삭제). 고용금은 보유 재화에서만 낸다.
    /// </summary>
    public sealed class StaffService : MonoBehaviour
    {
        [Inject] APC.Staff.ForkliftYards forkliftYards; // R3-1
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        [Inject] APC.Rules.IMetrics metrics; // R5-2
        [Inject] APC.Core.Registry<StaffSeat> staffSeats; // R3-3
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵에만 (R14) — 교대 없음 · 창고별 알바 수
        [Inject] APC.Core.Registry<Logistics.LandmarkSorter> sorters; // R14: 원본 LandmarkSorter.Of
        [Inject] APC.Site.CannonShow cannonShow; // 성 맵 대포 출퇴근에만 (R15)
        [Inject] APC.Core.Registry<Site.PlacedObject> placedObjects;
        [Inject] StaffZones zones; // 성 맵 구역 담당제에만 (R15, 원본 정적 StaffZones)
        [SerializeField] StaffWorker workerPrefab;

        readonly List<StaffWorker> workers = new(); // 고용 순서
        readonly List<StaffCandidate> candidates = new();
        readonly Subject<Unit> candidatesChanged = new();
        readonly Subject<Unit> workersChanged = new();
        int hireCount; // 알바 번호 (해고해도 다시 쓰지 않음)
        int postsToday; // 오늘 올린 공고 수 (M50-5)
        int postDay = -1; // postsToday를 센 날

        /// <summary>고용 순서대로 (시급 지급 순서, GDD 10.6).</summary>
        public IReadOnlyList<StaffWorker> Workers => workers;

        public IReadOnlyList<StaffCandidate> Candidates => candidates;

        /// <summary>후보가 새로 뽑히거나 누군가 고용됐다 (고용 탭이 다시 그린다).</summary>
        public Observable<Unit> OnCandidatesChanged => candidatesChanged;

        /// <summary>명단이 바뀌었다: 고용 · 해고 (배치 탭이 다시 그린다).</summary>
        public Observable<Unit> OnWorkersChanged => workersChanged;

        // ── 공고 (M50-5, 알바 기획서 v1.7 3.1 — 옛 30분 자동 교체 · [새로고침] 대체) ──

        /// <summary>오늘 올린 공고 수 (다음 날 0).</summary>
        public int PostsToday => postsToday;

        /// <summary>지금 공고 가격: 하루 첫 공고 무료, 뒤로 ₩20 · 30 · 40 … (`StaffRules` 새로고침 값 `임시`). 새 물류센터는 늘 무료 (GDD 10.1).</summary>
        public int PostCost => fullMap.IsCenter() || postsToday == 0 ? 0 : database.Staff.GetManualRefreshCost(postsToday - 1);

        /// <summary>[공고 올리기] · [다시 공고]: 가격을 내고 후보 3명을 새로 뽑는다. 돈이 모자라면 false.</summary>
        public bool TryPost()
        {
            if (!wallet.TrySpend(PostCost, SpendKind.Hire, "알바 공고")) return false;
            postsToday++;
            RefreshCandidates();
            return true;
        }

        /// <summary>날이 바뀌면: 공고 가격 처음으로 · 고르지 않은 후보 사라짐.</summary>
        void OnDayChanged(int day)
        {
            if (day == postDay) return;
            postDay = day;
            postsToday = 0;
            if (candidates.Count == 0) return;
            candidates.Clear();
            candidatesChanged.OnNext(Unit.Default);
        }

        /// <summary>세이브 (M50-5): 오늘 공고 수 · 그 날.</summary>
        internal (int posts, int day) SavePosts() => (postsToday, postDay);

        internal void RestorePosts(int posts, int day)
        {
            postsToday = Mathf.Max(0, posts);
            postDay = day;
        }

        void Awake()
        {
        }

        void Start()
        {
            RefreshCandidates(); // 새 게임 첫 후보 (튜토리얼 고용용, M50-5). 세이브가 있으면 불러오기가 덮어씀
            if (partService != null)
            {
                postDay = partService.Day; // 첫 후보를 바로 지우지 않게
                partService.Part.Subscribe(ApplyDuty).AddTo(this); // 근무 파트 교대 (M26-2)
                partService.Part.Subscribe(_ => OnDayChanged(partService.Day)).AddTo(this); // 날이 바뀌면 공고 초기화 (M50-5)
            }
            // 모듈을 놓거나 보관함으로 치우면 자리 수가 바뀐다 → 넘친 알바는 대기 명단 (M50-2)
            if (siteGrid != null) siteGrid.OnUnlocked.Subscribe(_ => EnforceSlots()).AddTo(this);
            if (siteExpansion != null) siteExpansion.OnShopChanged.Subscribe(_ => EnforceSlots()).AddTo(this);
        }

        // ── 모듈별 알바 자리 (M50-2, 알바 기획서 v1.7 4.2): 파트마다 자리 1명. 일 범위는 같은 직무 존 어디서나 (자리 = 인원 한도) ──

        /// <summary>분류 작업대 오브젝트 id (M54-1, `ObjectCatalog`).</summary>
        public const string SortStationId = "SortStation";

        /// <summary>그 직무의 자리 수 (한 파트) = 켜진 `StaffSeat` 합 (R3-3). 하차 칸(M53-7) · 분류 작업대(M54-1) · 선반(M53-4) · 상차 칸(M53-8)이 1개씩 준다. 부지가 없는 씬은 제한 없음.</summary>
        public int SlotCount(StaffRole role)
        {
            if (siteGrid == null || gameManager == null) return int.MaxValue;
            if (fullMap.IsCenter()) return CenterSeats(role);
            if (fullMap != null) return fullMap.Config.StaffCap(role, Logistics.LandmarkSorter.Of(sorters, APC.Data.CargoBranch.Cold) != null, Logistics.LandmarkSorter.Of(sorters, APC.Data.CargoBranch.Green) != null); // 전체 맵: 열린 창고마다 정해진 수 (원본 R14)
            var n = 0;
            foreach (var seat in staffSeats) // 씬에 고정된 분류 구역도 StaffSeat(분류)를 달면 센다 (원본 M58 CountSortBenches)
            {
                if (seat.Role == role) n += seat.Count;
            }
            return n;
        }

        /// <summary>새 물류센터의 자리 수 = 놓인 건물마다 `CenterBuilding.csv`의 자리 (GDD 10.3): 하차 게이트 · 분류기 · 선반 · 상차 게이트.</summary>
        int CenterSeats(StaffRole role)
        {
            var n = 0;
            foreach (var placed in placedObjects)
                if (RoleAt(placed.Id) == role && database.Center.Buildings.TryGet(placed.Id, out var row)) n += row.seats;
            return n;
        }

        /// <summary>그 물건에 놓인 알바의 직무. 직무가 없는 곳이면 null.</summary>
        public static StaffRole? RoleAt(string id) => id switch
        {
            "Unload" => StaffRole.Unload,
            Site.CenterMap.Sorter => StaffRole.Scan,
            Site.CenterMap.Workshop => StaffRole.Repair,
            Site.CenterMap.Wrap => StaffRole.Wrap,
            Site.CenterMap.Training => StaffRole.Train,
            _ when id.StartsWith("Shelf", System.StringComparison.Ordinal) => StaffRole.Sort,
            _ when id.StartsWith("Load", System.StringComparison.Ordinal) => StaffRole.Pick,
            _ => null,
        };

        /// <summary>그 건물에 남은 자리 (GDD 10.3).</summary>
        public int FreeSeats(PlacedObject at)
        {
            if (!database.Center.Buildings.TryGet(at.Id, out var row)) return 0;
            var free = row.seats;
            foreach (var worker in workers) if (worker.Post == at) free--;
            return free;
        }

        /// <summary>끌어서 건물에 놓기: 놓은 곳이 직무. 가득 찼거나 일하는 곳이 아니면 false.</summary>
        public bool AssignTo(StaffWorker worker, PlacedObject at)
        {
            if (worker == null || worker.Fired || RoleAt(at.Id) is not { } role) return false;
            if (worker.Post == at) return true;
            if (FreeSeats(at) <= 0) return false;
            var before = worker.Post;
            worker.Post = at;
            if (worker.Role == role || Assign(worker, role))
            {
                workersChanged.OnNext(Unit.Default);
                return true;
            }
            worker.Post = before;
            return false;
        }

        /// <summary>직무에 맞는 빈 건물에 앉힌다 (끌지 않고 직무를 준 알바 — 치트 · 시험).</summary>
        bool Seat(StaffWorker worker, StaffRole role)
        {
            if (worker.Post != null && RoleAt(worker.Post.Id) == role) return true;
            foreach (var placed in placedObjects)
            {
                if (RoleAt(placed.Id) != role || FreeSeats(placed) <= 0) continue;
                worker.Post = placed;
                return true;
            }
            return false;
        }

        /// <summary>있던 건물이 없어진 알바는 대기로 (GDD 10.3) — 센터 확장 건물 옆으로 걸어간다.</summary>
        void EnforcePosts()
        {
            var changed = false;
            foreach (var worker in workers)
            {
                if (worker.Duty.InReserve) continue;
                var lost = !ReferenceEquals(worker.Post, null) && (worker.Post == null || !worker.Post.isActiveAndEnabled);
                if (!lost && Seat(worker, worker.Role)) continue;
                worker.Post = null;
                for (var part = 1; part <= PartService.PartsPerDay; part++) worker.Duty.SetRoleForPart(part, null);
                ApplyPart(worker, CurrentPart);
                changed = true;
            }
            if (changed) workersChanged.OnNext(Unit.Default);
        }

        /// <summary>성 맵 대포 출퇴근 중 (R15, 원본 정적 CannonShow.Commutes): 출근은 대포가 정한다.</summary>
        bool Commutes => cannonShow != null && cannonShow.Running;

        /// <summary>뽑을 수 있는 수 = 알바 자리 수 × 3파트 (대기 명단 포함, M50-4). 부지가 없는 씬은 제한 없음.</summary>
        public int HireLimit
        {
            get
            {
                if (fullMap.IsCenter()) return database.Center.StaffMax; // 자리와 상관없이 — 남으면 센터 확장 건물 옆에서 기다린다 (GDD 10.1)
                var n = 0L;
                foreach (var role in SlotRoles) n += SlotCount(role);
                return (int)System.Math.Min(int.MaxValue, n * (fullMap != null ? 1 : PartService.PartsPerDay));
            }
        }

        /// <summary>한도에 닿음 — 고용 버튼 회색 (옛 세이브가 넘었으면 내보내지 않고 고용만 막음).</summary>
        public bool HireFull => workers.Count >= HireLimit;

        /// <summary>그 파트에 그 직무 빈자리가 있는가.</summary>
        public bool HasSlot(StaffRole role, int part) => CountRoleForPart(role, part) < SlotCount(role);

        static readonly StaffRole[] SlotRoles = { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick };

        /// <summary>자리보다 많이 놓인 직무는 뒤에 뽑은 알바부터 그 파트에서 뺀다 (모듈 · 선반을 치움 · 분류 자리가 줄어듦). 열쇠도 지게차 수까지.</summary>
        void EnforceSlots()
        {
            if (fullMap.IsCenter())
            {
                EnforcePosts();
                return;
            }
            var changed = false;
            for (var part = 1; part <= PartService.PartsPerDay; part++)
            {
                foreach (var role in SlotRoles)
                {
                    var excess = CountRoleForPart(role, part) - SlotCount(role);
                    for (var i = workers.Count - 1; i >= 0 && excess > 0; i--)
                    {
                        if (workers[i].Duty.GetRoleForPart(part) != role) continue;
                        workers[i].Duty.SetRoleForPart(part, null);
                        excess--;
                        changed = true;
                    }
                }
            }
            // 열쇠 = 지게차 주차 오브젝트 수 (M53-5) — 치워서 줄면 뒤에 뽑은 알바부터 거둔다 (탄 알바는 배달 → 남은 자리에 세움, 자리가 없으면 그 자리에서 내림)
            for (var part = 1; part <= PartService.PartsPerDay; part++)
            {
                var excess = CountKeysForPart(part) - KeyCount;
                for (var i = workers.Count - 1; i >= 0 && excess > 0; i--)
                {
                    if (!workers[i].Duty.HasKeyForPart(part)) continue;
                    workers[i].Duty.SetKeyForPart(part, false);
                    if (part == CurrentPart) workers[i].KeyChanged();
                    excess--;
                    changed = true;
                }
            }
            if (!changed) return;
            foreach (var worker in workers) ApplyPart(worker, CurrentPart);
            workersChanged.OnNext(Unit.Default);
        }

        /// <summary>
        /// 파트가 바뀌면: 알바마다 그 파트 직무로 바꿔 출근, 그 파트 직무가 없으면 퇴근 (M37 — 옛 M26-2 근무 파트 비트). 파트 0(사무실 전)은 첫 직무로 모두 근무.
        /// 꺼져 있던 알바의 출근(켜기 · 팝 · 첫 판단)은 줄을 세워 프레임마다 <see cref="ArrivalsPerFrame"/>명씩 (최적화 2차 4.5, 2026-12-05 — 교대 프레임에 몰려 끊겼다). 퇴근은 바로.
        /// </summary>
        string Msg(string key, params object[] args) => database.AlbaMessage(key, args); // M50-16 메시지 표

        int dutyPart = -1; // 교대 Toast용 지난 파트 (처음 구독 = −1 → 안 띄움)

        void ApplyDuty(int part)
        {
            // 교대 Toast (M50-16, 순위 4): 오전 → 오후 · 오후 → 새벽만 (새벽 끝 = 영수증). 1명 = 1파트(M50-3)라 퇴근 = 지난 파트 칸, 출근 = 이번 파트 칸
            if (dutyPart >= 1 && part == dutyPart + 1)
            {
                int off = 0, on = 0;
                foreach (var worker in workers)
                {
                    if (worker == null || worker.Fired) continue;
                    if (worker.Duty.GetRoleForPart(dutyPart) != null) off++;
                    if (worker.Duty.GetRoleForPart(part) != null && !worker.Duty.StartsTomorrow) on++;
                }
                toasts.Show(APC.Core.ToastKind.Shift, Msg("msg_shift", PartService.PartName(part), off, on));
            }
            dutyPart = part;
            arrivals.Clear();
            foreach (var worker in workers)
            {
                if (worker != null && !worker.gameObject.activeSelf && !worker.Fired) arrivals.Enqueue(worker); // 출근 여부는 켤 때 다시 본다
                else ApplyPart(worker, part);
            }
            workersChanged.OnNext(Unit.Default); // 명부 '퇴근' 표시
        }

        const int ArrivalsPerFrame = 2; // `임시`
        readonly Queue<StaffWorker> arrivals = new();

        void TickArrivals()
        {
            if (arrivals.Count == 0 || partService == null) return;
            var part = partService.Part.CurrentValue;
            for (var i = 0; i < ArrivalsPerFrame && arrivals.Count > 0; i++)
            {
                var worker = arrivals.Dequeue();
                // 일급이 밀렸으면 파트 시작 출근 때 도망 (M50-11) — 밀린 일급은 사라짐. 세이브 불러오기 · 대기 명단에서 놓기는 굴리지 않음
                if (worker != null && !worker.Fired && worker.Duty.GetRoleForPart(part) != null && !worker.Duty.StartsTomorrow && worker.Duty.RollUnpaidRunaway(database.Staff))
                {
                    toasts.Show(APC.Core.ToastKind.Runaway, Msg("msg_runaway", $"{worker.Number}번", Msg("msg_runaway_unpaid")), StaffSpawnPoint.Current != null ? StaffSpawnPoint.Current.transform.position : (Vector3?)null, $"{worker.Number}번"); // M50-15
                    worker.Quit();
                    continue;
                }
                ApplyPart(worker, part);
            }
            if (arrivals.Count == 0) workersChanged.OnNext(Unit.Default);
        }

        /// <summary>근무 파트 켜기 · 끄기 (디버그 [최종 형태]): 켜면 그 파트 직무 = 지금 직무, 끄면 그 파트 직무 없음.</summary>
        public void SetShift(StaffWorker worker, int part, bool on)
        {
            if (worker == null) return;
            var role = worker.Role != StaffRole.Idle ? worker.Role : worker.Duty.GetRoleForPart(0);
            AssignRole(worker, part, on ? role : null);
        }

        void SetDuty(StaffWorker worker, bool onDuty)
        {
            if (worker == null || worker.Fired) return;
            if (onDuty && !worker.gameObject.activeSelf)
            {
                // 출근: 사무실 생성 지점에서 다시 나타난다
                var spawn = StaffSpawnPoint.Current;
                var position = spawn != null ? spawn.transform.position : transform.position;
                if (StaffNav.Ensure(siteGrid) is { } nav && nav.TrySnap(position, out var snapped)) position = snapped;
                worker.transform.position = position;
            }
            worker.SetOffDuty(!onDuty);
        }

        void Update()
        {
            TickArrivals();
            zones?.Tick(workers);
            if (slotsDirty && Time.frameCount > slotsDirtyFrame)
            {
                slotsDirty = false;
                EnforceSlots();
            }
        }

        bool slotsDirty;
        int slotsDirtyFrame;

        /// <summary>오브젝트 배치 [적용] 뒤 (M53-5): 치운 선반은 프레임 끝 Destroy에서야 목록에서 빠지므로 다음 프레임에 자리 수를 다시 맞춘다.</summary>
        public void MarkSlotsDirty()
        {
            slotsDirty = true;
            slotsDirtyFrame = Time.frameCount;
        }

        void OnDestroy()
        {
            candidatesChanged.Dispose();
            workersChanged.Dispose();
        }

        /// <summary>후보를 모두 새로 뽑는다 (자동 교체 · 수동 새로고침 · 디버그, 돈은 부르는 쪽이 낸다).</summary>
        public void RefreshCandidates()
        {
            var rules = database.Staff;
            candidates.Clear();
            // 고정 직무 없음 (2026-12-02): 후보는 직무 없음(고용금 계산용 Unload), 고용하면 대기실 → 명부에서 배치 (M35-1)
            for (var i = 0; i < rules.CandidateCount; i++) candidates.Add(new StaffCandidate(StaffRole.Unload, rules.RollStats(), rules.RollCostume()));
            candidatesChanged.OnNext(Unit.Default);
        }

        int LookOf(StaffCandidate candidate)
        {
            if (candidate.Costume && candidate.Look == 0) candidate.Look = workerPrefab.RollCostumeLook();
            return candidate.Look;
        }

        /// <summary>후보의 외형 (고용 카드 얼굴 사진용, 프리팹 안의 모델).</summary>
        public GameObject ModelOf(StaffCandidate candidate) => workerPrefab.ModelAt(LookOf(candidate));

        public int GetHireCost(StaffCandidate candidate) => candidate.Free ? 0 : database.Staff.GetHireCost(candidate.Stats.Total);

        /// <summary>튜토리얼 첫 고용 (GDD 12): 첫 후보 자리를 무료 고정 알바로 바꾼다. 이미 있으면 그대로.</summary>
        public void OfferFreeCandidate(StaffRole role, StaffStats stats)
        {
            foreach (var c in candidates)
            {
                if (c.Free) return;
            }
            var free = new StaffCandidate(role, stats, false, true);
            if (candidates.Count > 0) candidates[0] = free;
            else candidates.Add(free);
            candidatesChanged.OnNext(Unit.Default);
        }

        public HireBlock GetBlock(StaffCandidate candidate)
        {
            if (candidate.Hired) return HireBlock.Hired;
            if (HireFull) return HireBlock.Full;
            return wallet.Cash.CurrentValue < GetHireCost(candidate) ? HireBlock.Cash : HireBlock.None;
        }

        /// <summary>
        /// 후보를 고용한다: 고용금(지갑) → 후보 직무로 사무실 생성 지점에 생성. 실패하면 이유를 돌려준다.
        /// </summary>
        public bool TryHire(StaffCandidate candidate, out HireBlock block)
        {
            block = GetBlock(candidate);
            if (block != HireBlock.None) return false;

            var gm = gameManager;
            var worker = Spawn(StaffRole.Idle, candidate.Stats, candidate.Costume, LookOf(candidate)); // 새 알바는 대기 명단으로 → 배치 (M35-1 → M50-4)
            if (worker == null) return false;
            worker.gameObject.SetActive(false); // 대기 명단 = 맵에 없음 (M50-4) — 놓으면 생성 지점에서 나온다
            ApplyPart(worker, CurrentPart);

            var cost = GetHireCost(candidate);
            wallet.TrySpend(cost, SpendKind.Hire, $"{worker.Number}번 알바 고용");
            candidate.Hired = true;
            toasts.Show(APC.Core.ToastKind.Info, Msg("msg_alba_hired", $"{worker.Number}번")); // M50-15
            metrics.Log(APC.Rules.MetricEvents.Hire, ("role", candidate.Role.ToString()), ("cost", cost));
            candidatesChanged.OnNext(Unit.Default);
            return true;
        }

        /// <summary>직무가 열렸는가. 지게차 직무는 없어져(M50-1) 늘 false, 나머지는 늘 true.</summary>
        public bool IsRoleOpen(StaffRole role) => role != StaffRole.Forklift && (role != StaffRole.Scan || !fullMap.IsPreview()); // 시안은 하차 알바가 분류기에 바로 넣는다

        /// <summary>열쇠를 줄 수 있는가: 지게차 구역이 있고(치우는 중 아님) 지게차를 한 대라도 샀다.</summary>
        public bool KeysOpen => forkliftYards.Open && (siteExpansion == null || siteExpansion.Forklifts > 0);

        /// <summary>명부에서 직무 칸에 배치한 횟수 (튜토리얼 '배치' 단계, M35-1 — 옛 StaffDragger.Assigned).</summary>
        public static int Assigned { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAssigned() => Assigned = 0;

        int CurrentPart => partService != null ? partService.Part.CurrentValue : 0;

        /// <summary>
        /// 지금 파트의 직무를 바꾼다 (끌어서 배치 StaffDragger · 튜토리얼). 사무실 전(파트 0)이면 세 파트 모두.
        /// 대기(Idle) = 보관함(모든 파트에서 뺌). 잠긴 직무 · 빈 지게차 없음이면 false.
        /// </summary>
        public bool Assign(StaffWorker worker, StaffRole role)
        {
            if (role == StaffRole.Idle) return MoveToReserve(worker);
            return AssignRole(worker, Mathf.Max(1, CurrentPart), role); // 사무실 전(파트 0)이면 오전 칸 (M50-3, 옛: 세 파트 모두)
        }

        /// <summary>열쇠 수 = 가진 지게차 대수 (열쇠, 2026-12-10).</summary>
        public int KeyCount => siteExpansion != null ? siteExpansion.Forklifts : 0;

        /// <summary>지금 파트에 더 줄 수 있는 열쇠 수 (HUD `n/전체`).</summary>
        public int FreeKeys => Mathf.Max(0, KeyCount - CountKeysForPart(CurrentPart));

        /// <summary>그 파트에 열쇠를 가진 알바 수.</summary>
        public int CountKeysForPart(int part)
        {
            var n = 0;
            foreach (var worker in workers) if (worker.Duty.HasKeyForPart(part)) n++;
            return n;
        }

        /// <summary>
        /// 열쇠 주기 · 거두기 (M50-1, 알바 기획서 v1.7 4.4): 그 파트(0 = 지금 파트)의 보관 · 상차 알바에게만 — 직무는 그대로.
        /// 키 1개 = 파트마다 1명이라 빈 열쇠가 있어야 준다. 타고 · 내리기는 알바가 지게차 구역에서 한다 (StaffWorker.GoYard). 배치 탭 열쇠 칸은 다른 파트도 (M50-13).
        /// </summary>
        public bool ToggleKey(StaffWorker worker, int part = 0)
        {
            if (part < 1) part = CurrentPart;
            if (worker == null || worker.Fired || part < 1) return false;
            var give = !worker.Duty.HasKeyForPart(part);
            if (give && (!KeysOpen || KeyCount - CountKeysForPart(part) <= 0 || !StaffDuty.CanHoldKey(worker.Duty.GetRoleForPart(part)))) return false;
            worker.Duty.SetKeyForPart(part, give);
            if (part == CurrentPart) worker.KeyChanged();
            workersChanged.OnNext(Unit.Default);
            return true;
        }

        /// <summary>디버그 [최종 형태]: 세 파트 모두 열쇠 (빈 열쇠 확인 없음).</summary>
        public void GiveKeyAllParts(StaffWorker worker)
        {
            for (var p = 1; p <= PartService.PartsPerDay; p++) worker.Duty.SetKeyForPart(p, true);
            worker.KeyChanged();
        }

        /// <summary>지금 파트에 줄 수 있는 빈 열쇠가 있는가.</summary>
        public bool HasFreeForklift => KeysOpen && FreeKeys > 0;

        public int CountRole(StaffRole role)
        {
            var n = 0;
            foreach (var worker in workers)
            {
                if (worker.Role == role) n++;
            }
            return n;
        }

        // ── 파트별 직무 (M37, 사용자 2026-12-03): 알바마다 오전 · 오후 · 새벽 직무 칸. 명부 파트 탭 · 끌어서 배치가 그 칸을 바꾼다 ──

        /// <summary>그 파트(1~3)의 직무를 바꾼다. role null = 그 파트엔 일 안 함. 지금 파트면 바로 출근 · 퇴근 · 직무 변경.</summary>
        public bool AssignRole(StaffWorker worker, int part, StaffRole? role)
        {
            if (worker == null || worker.Fired || !workers.Contains(worker) || part < 1 || part > PartService.PartsPerDay) return false;
            if (role == StaffRole.Idle) role = null;
            if (role != null)
            {
                if (!IsRoleOpen(role.Value)) return false;
                if (worker.Duty.GetRoleForPart(part) != role && !HasSlot(role.Value, part)) return false; // 자리 꽉 참 (M50-2)
                if (fullMap.IsCenter() && !Seat(worker, role.Value)) return false; // 건물마다 자리가 따로 (GDD 10.3)
                Assigned++;
                // 알바 1명 = 칸 1개 = 파트 1개 (M50-3): 다른 파트 칸에서 뺀다
                var workingNow = part == CurrentPart && worker.Duty.GetRoleForPart(part) != null && !worker.OffDuty && worker.gameObject.activeSelf;
                for (var p = 1; p <= PartService.PartsPerDay; p++) if (p != part) worker.Duty.SetRoleForPart(p, fullMap != null ? role : null); // 전체 맵은 교대 없음 — 세 파트 모두 같은 직무
                // 오늘 이미 일한 알바를 오늘 남은 파트 칸에 놓으면 내일부터 (지금 그 파트에서 일하는 중이면 직무만 바뀜)
                if (part >= CurrentPart && CurrentPart >= 1 && worker.Duty.WorkedToday && !workingNow) worker.Duty.StartsTomorrow = true;
            }
            var wasWorking = part == CurrentPart && worker.Duty.GetRoleForPart(part) != null && !worker.OffDuty && worker.gameObject.activeSelf;
            worker.Duty.SetRoleForPart(part, role);
            ApplyPart(worker, CurrentPart);
            if (role != null && part == CurrentPart && !wasWorking && !worker.Duty.StartsTomorrow) // 지금 파트 빈자리에 놓아 바로 출근 (M50-15 msg_alba_placed)
                toasts.Show(APC.Core.ToastKind.Info, Msg("msg_alba_placed", $"{worker.Number}번"), worker.Post != null ? worker.Post.transform.position : StaffSpawnPoint.Current != null ? StaffSpawnPoint.Current.transform.position : (Vector3?)null, $"{worker.Number}번");
            workersChanged.OnNext(Unit.Default);
            return true;
        }

        /// <summary>대기 명단으로 돌린다 = 모든 파트에서 뺌 → 퇴근하듯 나가 맵에서 사라짐 (M50-4, 옛 대기실).</summary>
        public bool MoveToReserve(StaffWorker worker)
        {
            if (worker == null || worker.Fired || !workers.Contains(worker) || worker.Duty.InReserve) return false;
            for (var p = 1; p <= PartService.PartsPerDay; p++) worker.Duty.SetRoleForPart(p, null);
            worker.Post = null;
            ApplyPart(worker, CurrentPart);
            workersChanged.OnNext(Unit.Default);
            return true;
        }

        /// <summary>
        /// 그 파트에 맞춰 알바를 둔다: 그 파트 직무가 있으면 그 직무로 출근(인사 담당실에서 나옴), 없으면 퇴근.
        /// 보관함(대기실) 알바도 퇴근 = 화면에 없음 (2026-12-14 사용자, 옛: 작업 구역 옆에서 대기).
        /// </summary>
        internal void ApplyPart(StaffWorker worker, int part)
        {
            if (worker == null || worker.Fired) return;
            var role = worker.Duty.GetRoleForPart(part);
            if (role == null || worker.Duty.StartsTomorrow) // 대기 명단 = 맵에 없음 (M50-4, 옛 대기실) · 내일부터 (M50-3)
            {
                if (worker.Duty.InReserve && worker.Role != StaffRole.Idle) worker.Assign(StaffRole.Idle);
                if (fullMap.IsCenter()) return; // 배치 전 · 자리를 잃은 알바도 맵에 있다 — 대포 옆에서 기다린다 (GDD 10.3). 아직 안 온 알바는 대포가 쏜다
                SetDuty(worker, false);
                return;
            }
            if (worker.Role != role.Value) worker.Assign(role.Value);
            if (Commutes) return; // 출근은 대포가 정한다
            SetDuty(worker, true);
            if (part >= 1 && role != StaffRole.Idle) worker.Duty.DayShare = 1f; // 오늘 일함 — 일급 하루 1번 (M50-3)
        }

        public bool IsInReserve(StaffWorker worker) => worker != null && !worker.Fired && worker.Duty.InReserve;

        public int CountReserve()
        {
            var n = 0;
            foreach (var worker in workers)
            {
                if (worker.Duty.InReserve) n++;
            }
            return n;
        }

        /// <summary>그 파트에 직무가 없는 알바 수 (옛 명부 칸 배치용).</summary>
        public int CountReserveForPart(int part)
        {
            var n = 0;
            foreach (var worker in workers)
            {
                if (worker.Duty.GetRoleForPart(part) == null) n++;
            }
            return n;
        }

        public int CountRoleForPart(StaffRole role, int part)
        {
            var n = 0;
            foreach (var worker in workers)
            {
                if (worker.Duty.GetRoleForPart(part) == role) n++;
            }
            return n;
        }

        /// <summary>디버그용: 무작위 스탯으로 바로 만든다 (고용금 · 최대 인원 없음).</summary>
        /// <summary>세이브 불러오기 (M31-9): 지원자 목록을 저장한 그대로.</summary>
        public void RestoreCandidates(IEnumerable<StaffCandidate> saved)
        {
            candidates.Clear();
            candidates.AddRange(saved);
            candidatesChanged.OnNext(Unit.Default);
        }

        public StaffWorker Spawn(StaffRole role)
        {
            var rules = database.Staff;
            return Spawn(role, rules.RollStats(), rules.RollCostume());
        }

        /// <summary>사무실 생성 지점(PC 책상 건너편)에 알바 1명을 만든다. 근처에 걸을 수 있는 A* 격자 칸이 없으면 null (2026-11-26, 예전 네비메시).</summary>
        public StaffWorker Spawn(StaffRole role, StaffStats stats, bool costume, int look = 0)
        {
            var spawn = StaffSpawnPoint.Current;
            var position = spawn != null ? spawn.transform.position : transform.position;
            var nav = StaffNav.Ensure(siteGrid);
            if (nav == null || !nav.TrySnap(position, out var snapped))
            {
                GameLog.Warn("[StaffService] 알바를 놓을 바닥(A* 격자)이 없습니다.", this);
                return null;
            }

            var worker = Core.Spawn.Instantiate(workerPrefab, snapped, spawn != null ? spawn.transform.rotation : Quaternion.identity, transform);
            worker.Number = ++hireCount;
            worker.name = $"Staff_{worker.Number}";
            worker.Setup(role, stats, costume, look);
            worker.Duty.PartShare = CurrentPartShare();
            var parts = partService;
            if (parts != null && parts.Part.CurrentValue > 0 && !parts.Tutorial && fullMap == null) // 고용한 파트만 그 직무 (M26-2 → M37 파트별 직무). 대기(Idle)면 원래 보관함
            {
                for (var p = 1; p <= PartService.PartsPerDay; p++)
                    if (p != parts.Part.CurrentValue) worker.Duty.SetRoleForPart(p, null);
            }
            workers.Add(worker);
            if (fullMap.IsCenter() && role != StaffRole.Idle) Seat(worker, role);
            if (worker.Duty.InReserve || Commutes) worker.HideInReserve(); // 직무를 받을 때까지 화면에 없다 (2026-12-14). 성 맵은 대포가 쏠 때까지
            else FacilityPop.Play(worker.transform, database.Logistics.FacilityPopDuration);
            workersChanged.OnNext(Unit.Default);
            return worker;
        }

        /// <summary>대방출 임시 알바 (`MassLaunch`): 명단에 넣지 않는다 — 정원 · 저장 · 인사 화면에 안 보인다. 유니폼 + 빨간 머리띠.</summary>
        internal StaffWorker SpawnTemp(StaffRole role)
        {
            var spawn = StaffSpawnPoint.Current;
            var worker = Core.Spawn.Instantiate(workerPrefab, ShowWalker.Ground(siteGrid, spawn != null ? spawn.transform.position : transform.position), Quaternion.identity, transform);
            worker.name = "Staff_Temp";
            worker.Commute.Temp = true;
            worker.Setup(role, BulkStats, false);
            var baked = worker.Model.GetComponentInChildren<Visuals.BoneSkin>();
            var head = baked != null ? baked.FollowHead() : System.Array.Find(worker.Model.GetComponentsInChildren<Transform>(), t => t.name == Visuals.BoneSkin.HeadBone);
            if (head != null) MachinePart.Shape(PrimitiveType.Cylinder, head, new Vector3(-0.38f, 0.03f, 0f), new Vector3(0.78f, 0.05f, 0.78f), new Vector3(0f, 0f, 90f), new Color(0.93f, 0.2f, 0.2f), cannonShow.Paint); // 머리뼈는 −x가 위
            worker.HideInReserve();
            return worker;
        }

        /// <summary>해고 (배치 탭, GDD 10.3). 고용금은 돌려받지 않는다. 밀린 일급(`UnpaidWage`)을 함께 낸다 — 재화가 모자라면 해고 못 함(false, M50-12).</summary>
        public bool Fire(StaffWorker worker)
        {
            if (worker == null || !CanFire(worker)) return false;
            if (worker.Duty.UnpaidWage > 0) wallet.TrySpend(worker.Duty.UnpaidWage, SpendKind.Wage);
            worker.Fire(); // Remove가 명단에서 뺀다
            return true;
        }

        static readonly StaffStats BulkStats = new(3, 3, 3, 3); // 한 번에 뽑는 알바는 모두 보통 `임시`

        /// <summary>한 번에 고용할 때 한 명 값 (알바 수 화면, 2026-12-23).</summary>
        public int BulkHireCost => database.Staff.GetHireCost(BulkStats.Total);

        /// <summary>그 직무 알바 수를 count로 맞춘다: 모자라면 미분류 알바부터 쓰고 고용(자리 · 돈이 되는 만큼), 넘치면 늦게 온 알바부터 해고.</summary>
        public void SetHeadcount(StaffRole role, int count)
        {
            count = Mathf.Clamp(count, 0, SlotCount(role));
            for (var i = CountRole(role); i < count; i++)
            {
                if (workers.Find(IsInReserve) is { } idle && Assign(idle, role)) continue;
                if (HireFull || wallet.Cash.CurrentValue < BulkHireCost) return;
                if (Spawn(role, BulkStats, database.Staff.RollCostume()) == null) return;
                wallet.TrySpend(BulkHireCost, SpendKind.Hire);
            }
            for (var i = workers.Count - 1; i >= 0 && CountRole(role) > count; i--)
                if (workers[i].Role == role) Fire(workers[i]);
        }

        /// <summary>해고할 수 있다 = 밀린 일급을 낼 재화가 있다 (M50-12, 해고 버튼 회색).</summary>
        public bool CanFire(StaffWorker worker)
            => worker != null && (worker.Duty.UnpaidWage <= 0 || wallet.Cash.CurrentValue >= worker.Duty.UnpaidWage);

        /// <summary>오늘 알바비 = 일급 × (오늘 일했으면 1) (M50-3, 옛 M26-4: 파트 수 × 남은 시간 비율). 밀린 일급(`UnpaidWage`)은 따로.</summary>
        public int GetDayWage(StaffWorker worker)
            => Mathf.CeilToInt(database.Staff.GetWage(worker.Stats.Total) * worker.Duty.DayShare - 0.001f);

        /// <summary>파트가 끝날 때 (PartService): 근무 중인 알바는 이 파트 몫을 오늘 근무에 더한다.</summary>
        public void CountPartWorked()
        {
            foreach (var worker in workers)
            {
                if (!worker.OffDuty && worker.Role != StaffRole.Idle)
                {
                    worker.Duty.DayShare = 1f; // 일급 하루 1번 (M50-3, 옛: 파트 수 × 비율). 옛 연속 스트레스 퇴사(M44-6)는 삭제 (M50-7)
                }
                worker.Duty.PartShare = 1f;
            }
        }

        /// <summary>새 물류센터의 하루 끝 (GDD 8.2): 일한 알바에게 일급(+ 밀린 일급)을 고용 순서로 준다. 다 못 주면 전액 밀림. 못 받은 알바와 밀린 금액을 돌려준다.</summary>
        public List<(StaffWorker worker, int owed)> PayWages()
        {
            CountPartWorked();
            var unpaid = new List<(StaffWorker, int)>();
            foreach (var worker in workers)
            {
                var owed = worker.Duty.UnpaidWage + GetDayWage(worker);
                var paid = wallet.TrySpend(owed, SpendKind.Wage);
                worker.Duty.UnpaidWage = paid ? 0 : owed;
                worker.Duty.UnpaidDays = paid ? 0 : worker.Duty.UnpaidDays + 1;
                if (!paid) unpaid.Add((worker, owed));
            }
            ResetDay();
            return unpaid;
        }

        /// <summary>영수증 [확인] 뒤: 오늘 근무를 0으로.</summary>
        public void ResetDay()
        {
            foreach (var worker in workers)
            {
                worker.Duty.DayShare = 0f;
                worker.Duty.StartsTomorrow = false; // 다음 날 그 칸으로 출근 (M50-3)
            }
            workersChanged.OnNext(Unit.Default);
        }

        float CurrentPartShare()
        {
            var parts = partService;
            if (parts == null || !parts.IsRunning || parts.CurrentPartLength <= 0f) return 1f;
            return Mathf.Clamp01(parts.Remaining.CurrentValue / parts.CurrentPartLength);
        }

        internal void Remove(StaffWorker worker)
        {
            if (workers.Remove(worker)) workersChanged.OnNext(Unit.Default);
        }
    }
}

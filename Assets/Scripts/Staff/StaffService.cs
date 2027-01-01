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
    /// <summary>고용 탭 후보 1명 (GDD 10.1). 고용하면 Hired가 켜지고 다음 공고까지 그 자리에 남는다. 직무는 고용한 뒤 건물에 놓으면 정해진다.</summary>
    public sealed class StaffCandidate
    {
        public StaffCandidate(StaffStats stats, bool costume)
        {
            Stats = stats;
            Costume = costume;
        }

        public StaffStats Stats { get; }
        /// <summary>코스튬 알바 (아니면 물류 유니폼, GDD 10.1).</summary>
        public bool Costume { get; }
        public bool Hired { get; internal set; }
        internal int Look; // 코스튬 모델 번호 — 카드 얼굴과 고용한 알바가 같게 (0 = 아직 안 정함, 저장 안 함)
    }

    /// <summary>고용할 수 없는 이유.</summary>
    public enum HireBlock { None, Hired, Cash, Full } // Full = 센터 단계와 상관없는 최대 인원 (`CenterConfig.StaffMax`)

    /// <summary>
    /// 알바 명단 · 후보 · 고용 (GDD 10.1, 11.3). 씬에 하나 둔다 (Site/Logistics).
    /// 후보는 [공고]로만 다시 뽑는다 (늘 무료). 고용한 알바는 대포로 날아와 (`CannonShow`) 건물에 놓일 때까지 기다리고, 놓은 건물이 직무를 정한다 (GDD 10.3).
    /// </summary>
    public sealed class StaffService : MonoBehaviour
    {
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        [Inject] APC.Rules.IMetrics metrics; // R5-2
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Site.CannonShow cannonShow;
        [Inject] APC.Core.Registry<Site.PlacedObject> placedObjects;
        [Inject] StaffZones zones;
        [SerializeField] StaffWorker workerPrefab;

        readonly List<StaffWorker> workers = new(); // 고용 순서
        readonly List<StaffCandidate> candidates = new();
        readonly Subject<Unit> candidatesChanged = new();
        readonly Subject<Unit> workersChanged = new();
        int hireCount; // 알바 번호 (해고해도 다시 쓰지 않음)

        /// <summary>고용 순서대로 (시급 지급 순서, GDD 10.6).</summary>
        public IReadOnlyList<StaffWorker> Workers => workers;

        public IReadOnlyList<StaffCandidate> Candidates => candidates;

        /// <summary>후보가 새로 뽑히거나 누군가 고용됐다 (고용 탭이 다시 그린다).</summary>
        public Observable<Unit> OnCandidatesChanged => candidatesChanged;

        /// <summary>명단이 바뀌었다: 고용 · 해고 (배치 탭이 다시 그린다).</summary>
        public Observable<Unit> OnWorkersChanged => workersChanged;

        /// <summary>[공고 올리기] 값. 늘 무료 (GDD 10.1).</summary>
        public int PostCost => 0;

        /// <summary>[공고 올리기]: 후보를 새로 뽑는다. 돈이 모자라면 false.</summary>
        public bool TryPost()
        {
            if (!wallet.TrySpend(PostCost, SpendKind.Hire, "알바 공고")) return false;
            RefreshCandidates();
            return true;
        }

        void Start()
        {
            RefreshCandidates(); // 새 게임 첫 후보
            // 모듈을 놓거나 보관함으로 치우면 자리 수가 바뀐다 → 자리를 잃은 알바는 대기로
            siteGrid.OnUnlocked.Subscribe(_ => EnforcePosts()).AddTo(this);
        }

        // ── 자리 (GDD 10.3): 놓은 건물마다 자리 수가 따로. 일 범위는 같은 직무 존 어디서나 (자리 = 인원 한도) ──

        /// <summary>그 직무의 자리 수 = 놓인 건물마다 `CenterBuilding.csv`의 자리: 하차 게이트 · 분류기 · 선반 · 상차 게이트 …</summary>
        public int SlotCount(StaffRole role)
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
                if (worker.Role == StaffRole.Idle) continue;
                var lost = !ReferenceEquals(worker.Post, null) && (worker.Post == null || !worker.Post.isActiveAndEnabled);
                if (!lost && Seat(worker, worker.Role)) continue;
                worker.Post = null;
                worker.Assign(StaffRole.Idle);
                changed = true;
            }
            if (changed) workersChanged.OnNext(Unit.Default);
        }

        /// <summary>뽑을 수 있는 수 — 자리와 상관없이. 남으면 센터 확장 건물 옆에서 기다린다 (GDD 10.1).</summary>
        public int HireLimit => database.Center.StaffMax;

        /// <summary>한도에 닿음 — 고용 버튼 회색.</summary>
        public bool HireFull => workers.Count >= HireLimit;

        string Msg(string key, params object[] args) => database.AlbaMessage(key, args); // M50-16 메시지 표

        void Update()
        {
            zones.Tick(workers);
            if (slotsDirty && Time.frameCount > slotsDirtyFrame)
            {
                slotsDirty = false;
                EnforcePosts();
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

        /// <summary>후보를 모두 새로 뽑는다 (공고 · 디버그, 돈은 부르는 쪽이 낸다).</summary>
        public void RefreshCandidates()
        {
            var rules = database.Staff;
            candidates.Clear();
            for (var i = 0; i < rules.CandidateCount; i++) candidates.Add(new StaffCandidate(rules.RollStats(), rules.RollCostume()));
            candidatesChanged.OnNext(Unit.Default);
        }

        int LookOf(StaffCandidate candidate)
        {
            if (candidate.Costume && candidate.Look == 0) candidate.Look = workerPrefab.RollCostumeLook();
            return candidate.Look;
        }

        /// <summary>후보의 외형 (고용 카드 얼굴 사진용, 프리팹 안의 모델).</summary>
        public GameObject ModelOf(StaffCandidate candidate) => workerPrefab.ModelAt(LookOf(candidate));

        public int GetHireCost(StaffCandidate candidate) => database.Staff.GetHireCost(candidate.Stats.Total);

        public HireBlock GetBlock(StaffCandidate candidate)
        {
            if (candidate.Hired) return HireBlock.Hired;
            if (HireFull) return HireBlock.Full;
            return wallet.Cash.CurrentValue < GetHireCost(candidate) ? HireBlock.Cash : HireBlock.None;
        }

        /// <summary>
        /// 후보를 고용한다: 고용금(지갑) → 대기 알바로 (대포가 쏠 때까지 맵에 없다). 실패하면 이유를 돌려준다.
        /// </summary>
        public bool TryHire(StaffCandidate candidate, out HireBlock block)
        {
            block = GetBlock(candidate);
            if (block != HireBlock.None) return false;

            var worker = Spawn(StaffRole.Idle, candidate.Stats, candidate.Costume, LookOf(candidate));
            if (worker == null) return false;

            var cost = GetHireCost(candidate);
            wallet.TrySpend(cost, SpendKind.Hire, $"{worker.Number}번 알바 고용");
            candidate.Hired = true;
            toasts.Show(APC.Core.ToastKind.Info, Msg("msg_alba_hired", $"{worker.Number}번")); // M50-15
            metrics.Log(APC.Rules.MetricEvents.Hire, ("cost", cost));
            candidatesChanged.OnNext(Unit.Default);
            return true;
        }

        /// <summary>알바를 건물에 배치한 횟수 (튜토리얼 틀의 '배치' 단계가 센다).</summary>
        public static int Assigned { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAssigned() => Assigned = 0;

        /// <summary>직무를 바꾼다: 그 직무의 빈 자리에 앉힌다. Idle = 대기. 빈 자리가 없으면 false.</summary>
        public bool Assign(StaffWorker worker, StaffRole role)
        {
            if (role == StaffRole.Idle) return MoveToReserve(worker);
            if (worker == null || worker.Fired || !workers.Contains(worker)) return false;
            if (worker.Role != role && CountRole(role) >= SlotCount(role)) return false;
            if (!Seat(worker, role)) return false; // 건물마다 자리가 따로 (GDD 10.3)
            Assigned++;
            var wasWorking = worker.Role != StaffRole.Idle && !worker.OffDuty;
            if (worker.Role != role) worker.Assign(role);
            if (!wasWorking) toasts.Show(APC.Core.ToastKind.Info, Msg("msg_alba_placed", $"{worker.Number}번"), worker.Post.transform.position, $"{worker.Number}번");
            workersChanged.OnNext(Unit.Default);
            return true;
        }

        public int CountRole(StaffRole role)
        {
            var n = 0;
            foreach (var worker in workers)
            {
                if (worker.Role == role) n++;
            }
            return n;
        }

        /// <summary>대기로 돌린다 — 센터 확장 건물 옆에서 기다린다.</summary>
        public bool MoveToReserve(StaffWorker worker)
        {
            if (worker == null || worker.Fired || !workers.Contains(worker) || worker.Role == StaffRole.Idle) return false;
            worker.Post = null;
            worker.Assign(StaffRole.Idle);
            workersChanged.OnNext(Unit.Default);
            return true;
        }

        /// <summary>아직 건물에 놓지 않은 알바 수.</summary>
        public int CountReserve() => CountRole(StaffRole.Idle);

        /// <summary>세이브 불러오기 (M31-9): 지원자 목록을 저장한 그대로.</summary>
        public void RestoreCandidates(IEnumerable<StaffCandidate> saved)
        {
            candidates.Clear();
            candidates.AddRange(saved);
            candidatesChanged.OnNext(Unit.Default);
        }

        /// <summary>디버그용: 무작위 스탯으로 바로 만든다 (고용금 · 최대 인원 없음).</summary>
        public StaffWorker Spawn(StaffRole role)
        {
            var rules = database.Staff;
            return Spawn(role, rules.RollStats(), rules.RollCostume());
        }

        /// <summary>알바 1명을 만든다 — 대포가 쏠 때까지 맵에 없다. 생성 지점 근처에 걸을 수 있는 칸이 없으면 null.</summary>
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
            workers.Add(worker);
            if (role != StaffRole.Idle) Seat(worker, role);
            worker.Hide(); // 대포가 쏠 때까지
            workersChanged.OnNext(Unit.Default);
            return worker;
        }

        /// <summary>대방출 임시 알바 (`MassLaunch`): 명단에 넣지 않는다 — 정원 · 저장 · 인사 화면에 안 보인다. 유니폼 + 빨간 머리띠.</summary>
        internal StaffWorker SpawnTemp(StaffRole role)
        {
            var spawn = StaffSpawnPoint.Current;
            var worker = Core.Spawn.Instantiate(workerPrefab, StaffNav.Ground(siteGrid, spawn != null ? spawn.transform.position : transform.position), Quaternion.identity, transform);
            worker.name = "Staff_Temp";
            worker.Commute.Temp = true;
            worker.Setup(role, BulkStats, false);
            var baked = worker.Model.GetComponentInChildren<Visuals.BoneSkin>();
            var head = baked != null ? baked.FollowHead() : System.Array.Find(worker.Model.GetComponentsInChildren<Transform>(), t => t.name == Visuals.BoneSkin.HeadBone);
            if (head != null) MachinePart.Shape(PrimitiveType.Cylinder, head, new Vector3(-0.38f, 0.03f, 0f), new Vector3(0.78f, 0.05f, 0.78f), new Vector3(0f, 0f, 90f), new Color(0.93f, 0.2f, 0.2f), cannonShow.Paint); // 머리뼈는 −x가 위
            worker.Hide();
            return worker;
        }

        /// <summary>해고 (배치 탭, GDD 10.3). 고용금은 돌려받지 않는다. 밀린 일급(`UnpaidWage`)을 함께 낸다 — 재화가 모자라면 해고 못 함(false).</summary>
        public bool Fire(StaffWorker worker)
        {
            if (worker == null || !CanFire(worker)) return false;
            if (worker.UnpaidWage > 0) wallet.TrySpend(worker.UnpaidWage, SpendKind.Wage);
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
                if (workers.Find(w => w.Role == StaffRole.Idle) is { } idle && Assign(idle, role)) continue;
                if (HireFull || wallet.Cash.CurrentValue < BulkHireCost) return;
                if (Spawn(role, BulkStats, database.Staff.RollCostume()) == null) return;
                wallet.TrySpend(BulkHireCost, SpendKind.Hire);
            }
            for (var i = workers.Count - 1; i >= 0 && CountRole(role) > count; i--)
                if (workers[i].Role == role) Fire(workers[i]);
        }

        /// <summary>해고할 수 있다 = 밀린 일급을 낼 재화가 있다 (M50-12, 해고 버튼 회색).</summary>
        public bool CanFire(StaffWorker worker)
            => worker != null && (worker.UnpaidWage <= 0 || wallet.Cash.CurrentValue >= worker.UnpaidWage);

        /// <summary>하루 끝 (GDD 8.2): 일하는 알바에게 일급(+ 밀린 일급)을 고용 순서로 준다. 다 못 주면 전액 밀림. 못 받은 알바와 밀린 금액을 돌려준다.</summary>
        public List<(StaffWorker worker, int owed)> PayWages()
        {
            var unpaid = new List<(StaffWorker, int)>();
            foreach (var worker in workers)
            {
                var worked = worker.Role != StaffRole.Idle && !worker.OffDuty;
                var owed = worker.UnpaidWage + (worked ? database.Staff.GetWage(worker.Stats.Total) : 0);
                var paid = wallet.TrySpend(owed, SpendKind.Wage);
                worker.UnpaidWage = paid ? 0 : owed;
                worker.UnpaidDays = paid ? 0 : worker.UnpaidDays + 1;
                if (!paid) unpaid.Add((worker, owed));
            }
            workersChanged.OnNext(Unit.Default);
            return unpaid;
        }

        internal void Remove(StaffWorker worker)
        {
            if (workers.Remove(worker)) workersChanged.OnNext(Unit.Default);
        }
    }
}

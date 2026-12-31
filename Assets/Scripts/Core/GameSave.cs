using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using APC.Data;
using APC.Economy;
using APC.Site;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Core
{
    /// <summary>
    /// 게임 세이브 (M31-9, GDD 15.1 2026-11-30): JSON 한 덩어리(`SaveDto` = 표 4개, 칼럼은 `Assets/Data/Schema/*.csv`)로 저장한다. **2026-12-09 로컬 우선**: 로컬 파일(`save_local.json`, `ServerService`)이 원본이고, 연결돼 있으면 서버에도 올린다 (서버가 더 새것이면 받아서 다시 시작).
    /// 상자 · 트럭 · 벨트 위 물건은 저장하지 않는다(불러오면 빈 상태). 저장 = 파트가 바뀔 때마다 + 앱을 내리거나 닫을 때.
    /// 불러오기 = 시작할 때 파일이 있으면, 저장한 파트를 남은 시간부터. 새로 시작 = 디버그 패널 · 에디터 메뉴 `DeleteAndRestart` · `Delete`.
    /// 경제(돈 · 레벨 · 날짜 · 파트 · 공과금 · 오브젝트 보관함)는 Start에서 바로, 구조(장 · 산 구역 · 구역 배치 · 지게차 · 발판 돈 · 놓인 오브젝트)는
    /// 다른 서비스 Start 뒤(한 프레임 뒤 — 장 확장 발판이 Start에서 생김)에 되살린다. 벨트 · 알바 · 강화는 다음 단계.
    /// Game 씬 GameManager 오브젝트에 붙는다 (TycoonTest 등 시험 씬에는 붙이지 않음).
    /// </summary>
    public sealed class GameSave : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.BeltJunction> beltJunctions; // R3-1
        [Inject] APC.Core.Registry<APC.Site.PlacedObject> placedObjects; // R3-1
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] APC.Rules.ISaveStore saveStore; // R5-2: 옛 정적 ServerService
        [Inject] APC.Rules.IMetrics metrics; // R5-2
        [Inject] APC.Core.TutorialProgress tutorialProgress; // R5-2: 옛 UI.TutorialGuide 정적 목록
        [Inject] APC.Site.ObjectInventory objectInventory; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Core.Toasts toasts; // R8: 앱보다 새 세이브 알림
        [Inject] APC.Characters.PlayerMover playerMover; // 불러온 뒤 사장실에서 시작 (2026-12-22 사용자)
        [Inject] APC.Cameras.CameraRig cameraRig;
        // 세이브 버전 = SaveMigrations.Current (R8 · R14, 2). 옛 개발 버전 12(M58)는 변환 사슬이 2로 받고, 1 · 4 ~ 11은 새로 시작 (옛 기록은 git `GameSave.cs` 원본)

        [SerializeField, Tooltip("끄면 시작할 때 불러오지 않는다 (저장은 그대로)")] bool loadOnStart = true;
        [SerializeField, Tooltip("끄면 저장하지 않는다 (NewGame은 저장 없음, GDD 15.1)")] bool writeSave = true;

        /// <summary>이 씬이 세이브를 쓰는가 (부재중 정산도 이때만).</summary>
        public bool Saves => writeSave;

        /// <summary>이번 실행에서 세이브를 불러왔나.</summary>
        public bool Loaded { get; private set; }

        string uid = ""; // 마지막으로 안 서버 계정 (오프라인 저장에도 남게)
        bool ready;   // 불러오기를 끝냈다 — 그전에는 저장하지 않음 (시작 상태로 덮어쓰지 않게)
        bool blocked; // 세이브를 지우고 다시 시작하는 중 — 나가며 저장하지 않음
        bool futureSave; // 앱보다 새 버전 세이브가 있다 — 읽지도 덮어쓰지도 않는다 (R8)

        /// <summary>디버그 · 측정 전용: 켜 두면 이번 실행은 저장하지 않는다 (사용자 세이브로 측정할 때, 2026-12-05).</summary>
        public static bool DebugBlockSave { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            DebugBlockSave = false;
        }

        void Awake()
        {
            saveStore.ServerSaveNewer += ReloadWithServerSave;
        }

        void OnDestroy()
        {
            if (saveStore != null) saveStore.ServerSaveNewer -= ReloadWithServerSave;
        }

        void Start()
        {
            DeleteLegacyLocalSave();

            // 로컬 우선 (2026-12-09): 로컬 세이브로 바로 시작한다. 서버는 뒤에서 연결 · 비교하고, 서버가 더 새것이면 ReloadWithServerSave
            var data = loadOnStart && saveStore.LocalSave != null ? Read(saveStore.LocalSave) : null;
            if (data != null) LoadEconomy(data);
            StartCoroutine(Finish(data));
        }

        /// <summary>서버 세이브가 로컬보다 새로워 로컬이 바뀌었다 (재설치 · 다른 기기) — 지금 상태를 저장하지 않고 씬을 다시 열어 그 세이브로 시작.</summary>
        void ReloadWithServerSave()
        {
            if (this == null) return;
            GameLog.Info("[GameSave] 서버 세이브가 더 새로워 씬을 다시 엽니다");
            blocked = true;
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }

        IEnumerator Finish(SaveDto data)
        {
            yield return null; // 다른 서비스 Start 뒤 (장 확장 발판 · 구역)
            if (data != null)
            {
                LoadStructure(data);
                LoadStaff(data); // 구역 · 길찾기 다음 (알바는 인사 담당실에서 나옴)
                SpawnInBossRoom();
            }
            ready = true;
            metrics.Log(APC.Rules.MetricEvents.SessionStart, ("level", levelProgress.Level.CurrentValue), ("day", partService != null ? partService.Day : 0));
            if (partService != null)
                partService.Part.Skip(1).Subscribe(_ => Save(reconnect: true)).AddTo(this); // 파트가 바뀔 때마다 (교대 · 다음 날). 오프라인이면 다시 연결도 시도
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save(sync: true);
        }

        void OnApplicationQuit() => Save(sync: true);

        /// <summary>
        /// 배치를 저장했을 때 부른다 (모듈 · 오브젝트 · 벨트 · 게이트 · 구역 확장). 구조 칼럼(모듈 · 벨트 · 산 구역)은 이때 서버에 올라간다.
        /// 서버에는 바뀐 칼럼만 가므로 정기 저장(파트 변경 · 백그라운드 · 종료)엔 구조 칼럼이 보통 안 실린다.
        /// 배치 비용으로 바뀐 cash도 같이 올라간다 — 따로 보내면 재설치 때 돈 안 낸 배치가 서버에 남을 수 있음.
        /// </summary>
        /// kind = 지표 이벤트 `place`의 종류 (object · module · belt · belt_remove · gate · gate_remove · expand).
        public void PlacementSaved(string kind)
        {
            metrics.Log(APC.Rules.MetricEvents.Place, ("kind", kind));
            Save();
        }

        /// <summary>지금 상태를 저장한다 (로컬은 바로, 서버는 연결돼 있으면 Task가 끝날 때). 게임 종료 버튼만 Task를 기다린다.</summary>
        /// reconnect = 오프라인이면 서버에 다시 연결을 시도 (파트가 바뀔 때만. 백그라운드 · 종료 직전엔 하지 않음)
        /// sync = 서버 쓰기가 끝날 때까지 멈춘다 (백그라운드 · 종료 직전만. 나머지는 비동기라 끊김 없음)
        public System.Threading.Tasks.Task Save(bool reconnect = false, bool sync = false)
        {
            var gm = gameManager;
            if (!ready || blocked || futureSave || DebugBlockSave || !writeSave || gm == null || partService == null || partService.Part.CurrentValue <= 0) return System.Threading.Tasks.Task.CompletedTask; // 파트 시작 전(튜토리얼 · 시작 연출)은 저장 안 함
            uid = saveStore.UserId ?? uid;
            var data = new SaveDto { user = CaptureUser(gm), staff = CaptureStaff(), modules = CaptureModules() };
            data.region = CaptureRegion(gm, data);
            return saveStore.Write(JsonUtility.ToJson(data), reconnect, sync); // 로컬 먼저 → 서버 (실패는 저장소가 로그)
        }

        const int Unused = -1; // 스키마에는 있지만 그 대상이 안 쓰는 스탯

        UserDto CaptureUser(GameManager gm)
        {
            var part = partService.Capture();
            var expansion = siteExpansion;
            var user = new UserDto
            {
                id = 1,
                uid = uid,
                day = part.settled,
                part = part.part,
                remaining = part.remaining,
                arrears = part.arrears,
                dayIncome = part.dayIncome,
                dayTrucks = part.dayTrucks,
                dayBoxes = part.dayBoxes,
                lastSettlement = part.lastSettlement,
                utilityMisses = part.misses,
                bankrupt = part.bankrupt,
                truckCounts = playerUpgrades.TruckCounts,
                truckStages = playerUpgrades.TruckStages,
                forklifts = expansion != null ? expansion.Forklifts : 0,
                ownedAreas = expansion != null ? expansion.OwnedIds.ToArray() : Array.Empty<string>(),
                padPaid = expansion != null && expansion.Pad != null ? expansion.Pad.Paid : 0,
                guides = tutorialProgress.Export().ToArray(),
                version = SaveMigrations.Current,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                strength = playerUpgrades.CarryStep.CurrentValue,
                accuracy = Unused,
                moveSpeed = playerUpgrades.SpeedStep.CurrentValue,
                stress = Unused,
                workSpeed = Unused, // 작업 속도 강화 삭제 (M56-10 보충)
                candidates = Array.Empty<CandidateDto>(),
                postDay = -1,
            };
            var service = staffService;
            if (service == null) return user;
            (user.posts, user.postDay) = service.SavePosts();
            user.candidates = service.Candidates.Select(c => new CandidateDto
            {
                role = c.Role, strength = c.Stats.carry, accuracy = c.Stats.accuracy, moveSpeed = c.Stats.moveSpeed, stressMax = c.Stats.stressMax,
                personalities = c.Stats.personalities, costume = c.Costume, free = c.Free, hired = c.Hired,
            }).ToArray();
            return user;
        }

        RegionDto CaptureRegion(GameManager gm, SaveDto data) => new()
        {
            id = 1,
            level = levelProgress.Level.CurrentValue,
            xp = levelProgress.Xp.CurrentValue,
            cash = wallet.Cash.CurrentValue,
            staffIds = data.staff.Select(s => s.id).ToArray(),
            moduleIds = data.modules.Select(m => m.id).ToArray(),
            reputation = 0, // 평판은 아직 없음
            belts = CaptureBelts(),
            inventory = objectInventory != null ? objectInventory.Export() : Array.Empty<StoredObjectDto>(),
        };

        /// <summary>모듈 자리 + 그 모듈에 놓인 오브젝트.</summary>
        ModuleDto[] CaptureModules()
        {
            var grid = siteGrid;
            if (grid == null) return Array.Empty<ModuleDto>();
            var objects = new Dictionary<string, List<PlacedObjectDto>>();
            foreach (var placed in placedObjects)
            {
                var moduleId = areas.Of(placed)?.Id;
                if (moduleId == null) continue;
                if (!objects.TryGetValue(moduleId, out var list)) objects[moduleId] = list = new List<PlacedObjectDto>();
                list.Add(new PlacedObjectDto
                {
                    id = placed.Id,
                    position = Round3(placed.transform.position), // 월드 (R4-4). 반올림 = float 오차가 저장마다 쌓여 서버에 매번 다시 가던 것 (2026-12-10)
                    yaw = Mathf.Round(placed.transform.eulerAngles.y / 90f) * 90f,
                    stage = placed.Stage,
                    world = true,
                });
            }
            var modules = new List<ModuleDto>();
            foreach (var entry in grid.Entries)
            {
                if (entry.instance == null) continue;
                var cell = grid.WorldToCell(entry.instance.transform.position);
                modules.Add(new ModuleDto
                {
                    id = entry.id, col = cell.x, row = cell.y, yaw = SiteGrid.YawOf(entry.instance), placed = entry.instance.gameObject.activeSelf,
                    objects = objects.TryGetValue(entry.id, out var list) ? list.ToArray() : Array.Empty<PlacedObjectDto>(),
                });
            }
            return modules.ToArray();
        }

        BeltsDto CaptureBelts()
        {
            var junctions = new List<Logistics.BeltJunction>(beltJunctions);
            var belts = new List<BeltDto>();
            foreach (var belt in conveyorBelts)
            {
                if (belt.Start is not Component start || belt.End is not Component end) continue;
                belts.Add(new BeltDto
                {
                    points = belt.Points.ToArray(), start = start is Logistics.SharedStorage pallet ? pallet.Center : start.transform.position, end = end.transform.position, cost = belt.Cost,
                    gates = belt.Gates.Select(g => g.Distance).ToArray(),
                    startNode = junctions.IndexOf(start as Logistics.BeltJunction) + 1,
                    endNode = junctions.IndexOf(end as Logistics.BeltJunction) + 1,
                });
            }
            return new BeltsDto
            {
                belts = belts.ToArray(),
                junctions = junctions.Select(j => new JunctionDto { position = j.transform.position, cost = j.Cost }).ToArray(),
            };
        }

        StaffDto[] CaptureStaff()
        {
            var service = staffService;
            var staff = new List<StaffDto>();
            if (service == null) return staff.ToArray();
            foreach (var w in service.Workers)
            {
                if (w == null || w.Fired) continue;
                var part = w.Duty.SavePart(); // 1 ~ 3, 0 = 대기 명단
                staff.Add(new StaffDto
                {
                    id = staff.Count + 1, // 고용 순서
                    name = "", // 이름은 아직 없음 (화면은 `알바 N`)
                    role = part > 0 ? w.Duty.GetRoleForPart(part).Value : StaffRole.Idle,
                    part = part - 1,
                    costume = w.Costume,
                    personalities = w.Stats.personalities,
                    hasForkliftKey = w.Duty.KeyParts != 0,
                    state = w.Duty.StartsTomorrow ? StaffDayState.Tomorrow : w.Duty.WorkedToday ? StaffDayState.Worked : StaffDayState.NotWorked, // 내일부터 = 오늘 이미 일함 (M50-3)
                    currentStress = w.Stress.Value,
                    unpaidDays = w.Duty.UnpaidDays,
                    unpaidWage = w.Duty.UnpaidWage,
                    strength = w.Stats.carry,
                    accuracy = w.Stats.accuracy,
                    moveSpeed = w.Stats.moveSpeed,
                    stressMax = w.Stats.stressMax,
                    workSpeed = Unused,
                });
            }
            return staff.ToArray();
        }

        StaffStats StatsOf(int moveSpeed, int strength, int accuracy, int stressMax, Personality[] personalities)
            => new(moveSpeed, strength, accuracy, stressMax) { personalities = personalities ?? Array.Empty<Personality>() };

        /// <summary>강화 · 지원자 목록 · 알바(인사 담당실에서 나옴 — Spawn, 근무 파트가 아니면 퇴근 상태).</summary>
        void LoadStaff(SaveDto data)
        {
            var user = data.user;
            var upgrades = playerUpgrades;
            upgrades.Restore(user.strength, user.moveSpeed);
            upgrades.RestoreTrucks(user.truckCounts, user.truckStages);
            tutorialProgress.Restore(user.guides);
            var service = staffService;
            if (service == null) return;
            service.RestorePosts(user.posts, user.postDay); // M50-5
            service.RestoreCandidates(user.candidates.Select(c => new Staff.StaffCandidate(c.role, StatsOf(c.moveSpeed, c.strength, c.accuracy, c.stressMax, c.personalities), c.costume, c.free) { Hired = c.hired }).ToList());
            var now = partService != null ? partService.Part.CurrentValue : 0;
            foreach (var s in data.staff)
            {
                var worker = service.Spawn(s.role, StatsOf(s.moveSpeed, s.strength, s.accuracy, s.stressMax, s.personalities), s.costume);
                if (worker == null) continue;
                worker.RestoreState(s.part + 1, s.role, s.hasForkliftKey, s.state != StaffDayState.NotWorked, s.currentStress, s.unpaidWage, s.unpaidDays);
                worker.Duty.StartsTomorrow = s.state == StaffDayState.Tomorrow;
                service.ApplyPart(worker, now); // 지금 파트 직무로 출근 · 없으면 퇴근 (M37)
            }
        }

        /// <summary>그 자리에서 3m 안의 그 종류 보관소 중 가장 가까운 것 (벨트 시작 · 끝 다시 찾기). 없으면 null.</summary>
        Logistics.SharedStorage NearestStorage(Vector3 at, Logistics.StorageKind kind)
        {
            Logistics.SharedStorage best = null;
            var bestDistance = 3f * 3f;
            foreach (var storage in sharedStorages)
            {
                if (storage == null || !storage.isActiveAndEnabled || storage.Kind != kind) continue;
                var d = (storage.Center - at).sqrMagnitude;
                if (d > bestDistance) continue;
                best = storage;
                bestDistance = d;
            }
            return best;
        }

        /// <summary>
        /// 합류 · 분리 지점 → 벨트 · 게이트를 다시 깐다. 시작 · 끝을 못 찾으면 빼고 설치비를 돌려준다 (GDD 4.3).
        /// 그 바람에 끊긴 구간 · 줄이 모자란 지점도 같은 규칙으로 빼거나 한 줄로 잇고 전액 돌려준다 (M40-7, GDD 7.7).
        /// </summary>
        void LoadBelts(BeltDto[] belts, JunctionDto[] junctionSaves)
        {
            var junctions = new List<Logistics.BeltJunction>();
            foreach (var j in junctionSaves)
            {
                var junction = Logistics.BeltJunction.Create(j.position, database.Logistics);
                junction.Cost = j.cost;
                junctions.Add(junction);
            }
            foreach (var b in belts)
            {
                Logistics.IBeltStart start = b.startNode > 0 && b.startNode <= junctions.Count ? junctions[b.startNode - 1] : NearestStorage(b.start, Logistics.StorageKind.Pallet);
                Logistics.IBeltEnd end = b.endNode > 0 && b.endNode <= junctions.Count ? junctions[b.endNode - 1] : NearestStorage(b.end, Logistics.StorageKind.Scan);
                if ((start as UnityEngine.Object) == null || (end as UnityEngine.Object) == null || b.points.Length < 2)
                {
                    if (b.cost > 0) wallet.Add(b.cost);
                    GameLog.Warn($"[GameSave] 벨트를 이을 곳을 못 찾아 빼고 ₩{b.cost:N0}을 돌려줬습니다 (시작 {b.start} → 끝 {b.end}).");
                    continue;
                }
                var belt = Logistics.ConveyorBelt.Create(start, end, b.points);
                belt.Cost = b.cost;
                foreach (var d in b.gates) Logistics.BeltGate.Create(belt, d);
            }
            if (junctions.Count == 0) return;
            var cut = new List<Logistics.ConveyorBelt>();
            var loose = new List<Logistics.BeltJunction>();
            Logistics.ConveyorBelt.CollectRemoval(conveyorBelts, beltJunctions, new Logistics.ConveyorBelt[0], cut, loose);
            if (cut.Count + loose.Count == 0) return;
            var refund = Logistics.ConveyorBelt.Remove(cut, loose, 1f);
            wallet.Add(refund);
            GameLog.Warn($"[GameSave] 끊긴 벨트 {cut.Count}개 · 지점 {loose.Count}개를 정리하고 ₩{refund:N0}을 돌려줬습니다.");
        }

        /// <summary>소수 3자리 반올림 (배치는 0.5 칸에 맞춰지므로 잃는 값 없음).</summary>
        Vector3 Round3(Vector3 v) => new(Mathf.Round(v.x * 1000f) / 1000f, Mathf.Round(v.y * 1000f) / 1000f, Mathf.Round(v.z * 1000f) / 1000f);

        /// <summary>
        /// 로컬 세이브 정리 (2026-12-04): 서버 세이브로 바꾸기 전 `persistentDataPath/save.json`이 남아 있으면 지운다 (옮기지 않음).
        /// 모든 기기에서 한 번씩 지워진 뒤에는 이 함수를 빼도 된다.
        /// </summary>
        void DeleteLegacyLocalSave()
        {
            var path = System.IO.Path.Combine(Application.persistentDataPath, "save.json");
            try
            {
                if (!System.IO.File.Exists(path)) return;
                System.IO.File.Delete(path);
                GameLog.Info($"[GameSave] 예전 로컬 세이브를 지웠습니다: {path}");
            }
            catch (Exception e)
            {
                GameLog.Warn($"[GameSave] 예전 로컬 세이브를 지우지 못했습니다: {e.Message}");
            }
        }

        SaveDto Read(string json)
        {
            try
            {
                switch (SaveMigrations.Migrate(json, out var migrated, out var from))
                {
                    case SaveVersionCheck.Future:
                        futureSave = true; // 업데이트 전까지 이 세이브를 지킨다 — 새 게임으로 덮어쓰지 않음
                        GameLog.Warn($"[GameSave] 세이브 버전 {from}이 앱({SaveMigrations.Current})보다 새로워 읽지 않고 저장도 하지 않습니다 — 앱을 업데이트하세요");
                        if (toasts != null) toasts.Show(ToastKind.Info, "새 버전에서 저장한 세이브예요 — 앱을 업데이트해 주세요");
                        return null;
                    case SaveVersionCheck.Migrated:
                        GameLog.Info($"[GameSave] 세이브 버전 {from} → {SaveMigrations.Current}");
                        break;
                    case SaveVersionCheck.TooOld:
                        GameLog.Warn($"[GameSave] 세이브 버전 {from}은 바꿀 수 없어 처음부터 시작합니다 — 옛 파일은 save_local.old.json으로 남깁니다");
                        saveStore.BackupLocal();
                        return null;
                }
                var data = JsonUtility.FromJson<SaveDto>(migrated);
                if (data?.user != null) return data; // 빠진 목록은 JsonUtility가 빈 목록으로 채운다
                GameLog.Warn("[GameSave] 세이브에 user가 없어 처음부터 시작합니다 — 옛 파일은 save_local.old.json으로 남깁니다");
            }
            catch (Exception e)
            {
                GameLog.Warn($"[GameSave] 세이브를 읽지 못해 처음부터 시작합니다: {e.Message}");
            }
            saveStore.BackupLocal();
            return null;
        }

        void LoadEconomy(SaveDto data)
        {
            var gm = gameManager;
            var user = data.user;
            var region = data.region;
            uid = user.uid;
            wallet.SettleDay(region.cash);
            levelProgress.Restore(region.level, region.xp);
            if (objectInventory != null) objectInventory.Import(region.inventory);
            if (partService != null)
                partService.Restore(new PartService.State
                {
                    settled = user.day, part = user.part, remaining = user.remaining, arrears = user.arrears, misses = user.utilityMisses,
                    dayIncome = user.dayIncome, dayTrucks = user.dayTrucks, dayBoxes = user.dayBoxes, lastSettlement = user.lastSettlement, bankrupt = user.bankrupt,
                });
            Loaded = true; // 튜토리얼은 이것을 보고 시작하지 않는다 (TutorialGuide.Start, M29에서 다시 정리)
            GameLog.Info($"[GameSave] 불러옴: {user.savedAt} · {user.day + 1}일 {PartService.PartName(user.part)} · ₩{region.cash:N0} · Lv.{region.level}");
        }

        /// <summary>장 → 구역 자리 → 오브젝트(지금 것을 지우고 저장대로) → 발판 · 길찾기.</summary>
        void LoadStructure(SaveDto data)
        {
            var grid = siteGrid;
            var expansion = siteExpansion;
            if (expansion != null) expansion.Restore(data.region.level, data.user.ownedAreas, data.user.forklifts, data.user.padPaid); // 레벨 = 장 (M46-1)
            if (grid == null) return;
            foreach (var m in data.modules) grid.RestoreModule(m.id, new Vector2Int(m.col, m.row), m.yaw, m.placed);
            grid.FixRoomDoors();

            var catalog = database.Objects;
            var saved = new HashSet<string>(data.modules.SelectMany(m => m.objects).Select(o => o.id));
            foreach (var placed in new List<PlacedObject>(placedObjects))
            {
                // 필수 오브젝트가 세이브에 없으면 지금 것을 남긴다 (빠진 채로 불러오지 않게)
                var definition = catalog != null ? catalog.Get(placed.Id) : null;
                if (definition != null && definition.required && !saved.Contains(placed.Id)) continue;
                placed.gameObject.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
                Destroy(placed.gameObject);
            }
            // R4-4: 월드 좌표 세이브는 방 Content의 바깥 벽 옮김(SiteWalls.ShowOfficeWalls, 1m)이 끝난 뒤에 되돌려야 한다 — 모듈 자리를 바꾼 뒤 벽을 먼저 다시 세움
            if (data.modules.Any(m => m.objects.Any(o => o.world))) grid.NotifyMoved();
            foreach (var m in data.modules)
            {
                var area = areas.Find(m.id);
                if (area == null) continue;
                foreach (var o in m.objects)
                {
                    var definition = catalog != null ? catalog.Get(o.id) : null;
                    if (definition == null || definition.prefab == null) continue;
                    var content = area.Content;
                    var go = Core.Spawn.Instantiate(definition.prefab, content);
                    if (o.world)
                    {
                        // 회전 · 위치만으로 되돌린다 — 배치 팝 동안 모듈 크기가 0이면 InverseTransformPoint가 NaN (SiteWalls와 같은 까닭). 모듈 크기는 1
                        var back = Quaternion.Inverse(content.rotation);
                        go.transform.localPosition = back * (o.position - content.position);
                        go.transform.localRotation = back * Quaternion.Euler(0f, o.yaw, 0f);
                    }
                    else
                    {
                        go.transform.localPosition = o.position; // 옛 세이브: Content 기준
                        go.transform.localRotation = Quaternion.Euler(0f, o.yaw, 0f);
                    }
                    KeepRestSeatInRoom(go.transform, area, m.id, o.id);
                    if (o.stage > 1 && go.TryGetComponent<Logistics.Shelf>(out var shelf)) StartCoroutine(ApplyStage(shelf, o.stage));
                    if (o.stage > 1 && go.TryGetComponent<Staff.RestSeat>(out var seat)) seat.Stage = o.stage; // M46-8
                }
            }
            LoadBelts(data.region.belts.belts, data.region.belts.junctions);
            if (expansion != null) expansion.MovePadToPiggy();
            grid.NotifyMoved(); // 벽 · 배경 · 알바 길찾기 다시
        }

        /// <summary>불러온 게임은 늘 사장실에서 시작 (2026-12-22 사용자 — 옛: 씬에 놓인 자리, 하차장 옆). 방 가운데에서 남쪽(문 쪽) 1/4 = 비어 있는 바닥.</summary>
        void SpawnInBossRoom()
        {
            var room = areas.Find(BossRoomId);
            if (room == null || playerMover == null) return;
            var b = room.Bounds;
            playerMover.Teleport(new Vector3(b.center.x, playerMover.transform.position.y, b.center.y - b.height * 0.25f), Quaternion.identity);
            if (cameraRig != null) cameraRig.SnapToTarget();
        }

        const string BossRoomId = "BossRoom";

        const float RoomInner = 3.6f; // 방 벽 안쪽 면(3.95m)에서 알바 반지름만큼 안 — 휴게 자리가 이 안이어야 들어가 앉는다

        /// <summary>
        /// 휴게실에 벽이 생기기 전 세이브(2026-12-11 사용자)는 의자 · 자판기 자리가 벽 밖(방 경계 쪽)에 있어 알바가 휴게실 밖에서 쉬었다 —
        /// 방 모듈의 휴게 오브젝트 자리가 하나라도 벽 안이 아니면 그 모듈 프리팹의 기본 자리(같은 id 오브젝트)로 옮긴다. 다음 저장부터 그대로 남는다.
        /// </summary>
        void KeepRestSeatInRoom(Transform placed, Area area, string moduleId, string objectId)
        {
            if (!placed.TryGetComponent<Staff.RestSeat>(out var seat) || !area.IsRoom) return;
            var inside = true;
            foreach (var point in seat.Points)
            {
                if (point == null) continue;
                var local = placed.parent.InverseTransformPoint(point.position);
                if (Mathf.Abs(local.x) > RoomInner || Mathf.Abs(local.z) > RoomInner) inside = false;
            }
            if (inside || !database.Site.TryGetPlacement(moduleId, out var placement) || placement.module == null) return;
            var defaults = placement.module.transform.Find("Content");
            if (defaults == null) return;
            foreach (var original in defaults.GetComponentsInChildren<PlacedObject>(true))
            {
                if (original.Id != objectId) continue;
                placed.localPosition = defaults.InverseTransformPoint(original.transform.position);
                placed.localRotation = Quaternion.Inverse(defaults.rotation) * original.transform.rotation;
                GameLog.Info($"[GameSave] {moduleId} {objectId} 휴게 자리가 벽 밖이라 기본 자리로");
                return;
            }
        }

        /// <summary>선반은 Start에서 1단계 용량으로 설정되므로 다음 프레임에 단계를 되살린다.</summary>
        IEnumerator ApplyStage(Logistics.Shelf shelf, int stage)
        {
            yield return null;
            if (shelf == null) yield break;
            shelf.Stage = stage;
            shelf.SetCapacity(shelf.CapacityAt(stage));
        }

        /// <summary>세이브를 지운다 (에디터 메뉴 · 디버그). 로컬은 바로, 서버는 연결돼 있으면 지금 · 아니면 다음 연결 때 (Play 밖에서도 됨).</summary>
        public void Delete() => saveStore.Delete();

        /// <summary>디버그 [세이브 지우고 다시 시작]: 로컬 · 서버 세이브를 지우고, 나가며 다시 저장하지 않게 막은 뒤 씬을 다시 연다.</summary>
        public void DeleteAndRestart()
        {
            blocked = true;
            Delete();
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }
    }
}

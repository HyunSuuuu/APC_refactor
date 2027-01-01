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
    /// 게임 세이브 (M31-9, GDD 15.1): JSON 한 덩어리(`SaveDto` = 표 4개, 칼럼은 `Assets/Data/Schema/*.csv`)로 저장한다. 로컬 파일(`save_local.json`, `ServerService`)이 원본이고, 연결돼 있으면 서버에도 올린다 (서버가 더 새것이면 받아서 다시 시작).
    /// 상자 · 트럭은 저장하지 않는다(불러오면 빈 상태). 저장 = 날이 바뀔 때마다 + 앱을 내리거나 닫을 때. 새로 시작 = 디버그 패널 · 에디터 메뉴 `DeleteAndRestart` · `Delete`.
    /// 돈 · 날짜 · 보관함은 Start에서 바로, 땅 · 놓인 오브젝트 · 알바 · 강화는 다른 서비스 Start 뒤(한 프레임 뒤)에 되살린다.
    /// NewGame은 아직 저장도 불러오기도 끈다 (`loadOnStart` · `writeSave`, GDD 15.1) — 틀만 둔다.
    /// </summary>
    public sealed class GameSave : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Site.PlacedObject> placedObjects; // R3-1
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] APC.Rules.ISaveStore saveStore; // R5-2: 옛 정적 ServerService
        [Inject] APC.Rules.IMetrics metrics; // R5-2
        [Inject] APC.Core.TutorialProgress tutorialProgress; // R5-2: 옛 UI.TutorialGuide 정적 목록
        [Inject] APC.Site.ObjectInventory objectInventory; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] DayService day; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Core.Toasts toasts; // R8: 앱보다 새 세이브 알림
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
            yield return null; // 다른 서비스 Start 뒤
            if (data != null)
            {
                LoadStructure(data);
                LoadStaff(data); // 구역 · 길찾기 다음
            }
            ready = true;
            metrics.Log(APC.Rules.MetricEvents.SessionStart, ("level", siteExpansion.Stage.CurrentValue), ("day", day.Day));
            day.OnNewDay.Subscribe(_ => Save(reconnect: true)).AddTo(this); // 날이 바뀔 때마다. 오프라인이면 다시 연결도 시도
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save(sync: true);
        }

        void OnApplicationQuit() => Save(sync: true);

        /// <summary>
        /// 배치를 저장했을 때 부른다 (오브젝트 · 센터 확장). 구조 칼럼(모듈)은 이때 서버에 올라간다.
        /// 서버에는 바뀐 칼럼만 가므로 정기 저장(다음 날 · 백그라운드 · 종료)엔 구조 칼럼이 보통 안 실린다.
        /// 배치 비용으로 바뀐 cash도 같이 올라간다 — 따로 보내면 재설치 때 돈 안 낸 배치가 서버에 남을 수 있음.
        /// </summary>
        /// kind = 지표 이벤트 `place`의 종류 (object · expand).
        public void PlacementSaved(string kind)
        {
            metrics.Log(APC.Rules.MetricEvents.Place, ("kind", kind));
            Save();
        }

        /// <summary>지금 상태를 저장한다 (로컬은 바로, 서버는 연결돼 있으면 Task가 끝날 때). 게임 종료 버튼만 Task를 기다린다.</summary>
        /// reconnect = 오프라인이면 서버에 다시 연결을 시도 (날이 바뀔 때만. 백그라운드 · 종료 직전엔 하지 않음)
        /// sync = 서버 쓰기가 끝날 때까지 멈춘다 (백그라운드 · 종료 직전만. 나머지는 비동기라 끊김 없음)
        public System.Threading.Tasks.Task Save(bool reconnect = false, bool sync = false)
        {
            if (!ready || blocked || futureSave || DebugBlockSave || !writeSave || !day.Started.CurrentValue) return System.Threading.Tasks.Task.CompletedTask; // 첫날 시계가 돌기 전은 저장 안 함
            uid = saveStore.UserId ?? uid;
            var data = new SaveDto { user = CaptureUser(), staff = CaptureStaff(), modules = CaptureModules() };
            data.region = CaptureRegion(data);
            return saveStore.Write(JsonUtility.ToJson(data), reconnect, sync); // 로컬 먼저 → 서버 (실패는 저장소가 로그)
        }

        const int Unused = -1; // 스키마에는 있지만 그 대상이 안 쓰는 스탯

        UserDto CaptureUser()
        {
            var today = day.Capture();
            return new UserDto
            {
                id = 1,
                uid = uid,
                day = today.settled,
                remaining = today.remaining,
                dayIncome = today.dayIncome,
                dayTrucks = today.dayTrucks,
                dayBoxes = today.dayBoxes,
                truckStages = new[] { playerUpgrades.LoadStage, playerUpgrades.UnloadStage },
                guides = tutorialProgress.Export().ToArray(),
                version = SaveMigrations.Current,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                strength = playerUpgrades.CarryStep.CurrentValue,
                accuracy = Unused,
                moveSpeed = playerUpgrades.SpeedStep.CurrentValue,
                stress = Unused,
                workSpeed = Unused, // 작업 속도 강화 삭제 (M56-10 보충)
                candidates = staffService.Candidates.Select(c => new CandidateDto
                {
                    strength = c.Stats.carry, accuracy = c.Stats.accuracy, moveSpeed = c.Stats.moveSpeed, stressMax = c.Stats.stressMax,
                    personalities = c.Stats.personalities, costume = c.Costume, hired = c.Hired,
                }).ToArray(),
            };
        }

        RegionDto CaptureRegion(SaveDto data) => new()
        {
            id = 1,
            level = siteExpansion.Stage.CurrentValue,
            xp = wallet.TotalEarned.CurrentValue,
            cash = wallet.Cash.CurrentValue,
            staffIds = data.staff.Select(s => s.id).ToArray(),
            moduleIds = data.modules.Select(m => m.id).ToArray(),
            reputation = 0, // 평판은 아직 없음
            inventory = objectInventory.Export(),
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

        StaffDto[] CaptureStaff()
        {
            var staff = new List<StaffDto>();
            foreach (var w in staffService.Workers)
            {
                if (w == null || w.Fired) continue;
                staff.Add(new StaffDto
                {
                    id = staff.Count + 1, // 고용 순서
                    name = "", // 이름은 아직 없음 (화면은 `알바 N`)
                    role = w.Role,
                    costume = w.Costume,
                    personalities = w.Stats.personalities,
                    currentStress = w.Stress.Value,
                    unpaidDays = w.UnpaidDays,
                    unpaidWage = w.UnpaidWage,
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

        /// <summary>강화 · 지원자 목록 · 알바 (고용한 알바처럼 대포로 날아온다).</summary>
        void LoadStaff(SaveDto data)
        {
            var user = data.user;
            playerUpgrades.Restore(user.strength, user.moveSpeed);
            playerUpgrades.RestoreTrucks(user.truckStages.ElementAtOrDefault(0), user.truckStages.ElementAtOrDefault(1));
            tutorialProgress.Restore(user.guides);
            staffService.RestoreCandidates(user.candidates.Select(c => new Staff.StaffCandidate(StatsOf(c.moveSpeed, c.strength, c.accuracy, c.stressMax, c.personalities), c.costume) { Hired = c.hired }).ToList());
            foreach (var s in data.staff)
            {
                var worker = staffService.Spawn(s.role, StatsOf(s.moveSpeed, s.strength, s.accuracy, s.stressMax, s.personalities), s.costume);
                if (worker == null) continue;
                worker.Stress.Restore(s.currentStress);
                worker.UnpaidWage = s.unpaidWage;
                worker.UnpaidDays = s.unpaidDays;
            }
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
            var user = data.user;
            var region = data.region;
            uid = user.uid;
            wallet.Restore(region.cash, region.xp);
            objectInventory.Import(region.inventory);
            day.Restore(new DayService.State
            {
                settled = user.day, remaining = user.remaining, dayIncome = user.dayIncome, dayTrucks = user.dayTrucks, dayBoxes = user.dayBoxes,
            });
            Loaded = true;
            GameLog.Info($"[GameSave] 불러옴: {user.savedAt} · {user.day + 1}일 · ₩{region.cash:N0} · Lv.{region.level}");
        }

        /// <summary>땅 → 구역 자리 → 오브젝트(지금 것을 지우고 저장대로) → 길찾기.</summary>
        void LoadStructure(SaveDto data)
        {
            var grid = siteGrid;
            siteExpansion.Restore(data.region.level);
            if (grid == null) return;
            foreach (var m in data.modules) grid.RestoreModule(m.id, new Vector2Int(m.col, m.row), m.yaw, m.placed);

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
                    if (o.stage > 1 && go.TryGetComponent<Logistics.Shelf>(out var shelf)) StartCoroutine(ApplyStage(shelf, o.stage));
                }
            }
            grid.NotifyMoved(); // 벽 · 배경 · 알바 길찾기 다시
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

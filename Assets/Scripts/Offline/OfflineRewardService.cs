using System;
using System.Threading.Tasks;
using APC.Core;
using APC.Economy;
using APC.Staff;
using R3;
using UnityEngine;

namespace APC.Offline
{
    /// <summary>
    /// 오프라인 수익 (GDD 9.7 · 하루 3파트 · 일평균 공과금 비례 차감 · 월급 봉투 팝업 수령).
    /// 앱이 백그라운드로 가거나 꺼질 때 상태(종료 시각 · 알바 하루 수익 · 3파트 월급 · 일평균 공과금)를 저장하고,
    /// 복귀 시 정산 결과를 계산해 OnRewardReady를 발행한다 (최소 0원 보장, 0원이어도 팝업 표시).
    /// 팝업에서 [보상 받기] 또는 [광고 보고 2배] 선택 시 AcceptReward로 지갑에 지급한다.
    /// </summary>
    public sealed class OfflineRewardService : MonoBehaviour
    {
        const string SnapshotKey = "APC.Offline.Snapshot";

        /// <summary>임시 오프라인 이윤율 (2026-12-02): 지급 = Σ(알바 하루 월급 × 이 값). EconomyConfig는 다른 담당 파일이라 여기 둠.</summary>
        const float TempProfitRate = 0.5f;
        const string ModeKey = "APC.Offline.Mode.v2"; // 2026-12-04 기본값을 ServerTime으로 바꾸며 키 교체 — 예전 키(Local 선택)는 무시

        public static OfflineRewardService Instance { get; private set; }

        readonly Subject<OfflineResult> rewardReady = new();
        readonly Subject<OfflineResult> granted = new();
        readonly DeviceClock deviceClock = new();
        GameServerClock serverClock;
        OfflineMode mode;
        bool claiming;

        /// <summary>다음 종료에 쓸 정산 방식 (기본 ServerTime = 뒤끝 서버 시계 — 2026-12-04, 디버그에서 Local 전환 가능).</summary>
        public OfflineMode Mode
        {
            get => mode;
            set
            {
                mode = value;
                PlayerPrefs.SetInt(ModeKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>오프라인 정산이 준비되어 월급 봉투 팝업을 띄워야 한다.</summary>
        public Observable<OfflineResult> OnRewardReady => rewardReady;

        /// <summary>사용자가 팝업에서 오프라인 수익을 수령했다.</summary>
        public Observable<OfflineResult> OnGranted => granted;

        /// <summary>아직 팝업에서 수령하지 않은 정산 결과.</summary>
        public OfflineResult? PendingResult { get; private set; }

        /// <summary>마지막 정산 결과 (디버그 표시).</summary>
        public OfflineResult? LastResult { get; private set; }

        /// <summary>마지막 상태 메시지 (디버그 표시).</summary>
        public string Status { get; private set; } = "-";

        public bool HasServerTime => serverClock != null && serverClock.HasAnchor;
        public bool HasPendingSnapshot => PlayerPrefs.HasKey(SnapshotKey);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>활성화 (2026-12-02: 3파트 · 공과금 차감 · 월급 봉투 팝업 · 광고 2배 반영).</summary>
        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // 씬을 다시 열면(세이브 지우고 다시 시작 · Firebase 세이브 받은 뒤 다시 열기) 옛 씬과 함께 지워지고
            // AfterSceneLoad는 다시 안 불린다 — 씬이 열릴 때마다 만든다 (2026-12-04, StaffDragger와 같은 방식)
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Create();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Create();

        static void Create()
        {
            if (!Enabled || Instance != null || GameManager.Instance == null) return;
            if (FindAnyObjectByType<GameSave>() == null) return; // 세이브 없는 시험 씬(TycoonTest) — 시험 알바 수가 Game의 부재중 정산으로 새지 않게 (2026-12-14 사용자)
            Spawn.Inject(new GameObject(nameof(OfflineRewardService), typeof(OfflineRewardService))); // R2-4 주입
        }

        void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            mode = (OfflineMode)PlayerPrefs.GetInt(ModeKey, (int)OfflineMode.ServerTime);
            serverClock = new GameServerClock(); // 게임 서버(뒤끝) 시각 (2026-12-04, 예전 google Date 헤더 · EconomyConfig.offlineTimeUrl 삭제)
        }

        void Start()
        {
            _ = RefreshServerTimeAsync();
            _ = ClaimAsync();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            rewardReady.Dispose();
            granted.Dispose();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveSnapshot();
            else _ = ClaimAsync();
        }

        void OnApplicationQuit() => SaveSnapshot();

        /// <summary>지금 상태로 종료 스냅샷을 저장한다. 계약 전(파트 0) 또는 튜토리얼 중에는 저장하지 않는다.</summary>
        public bool SaveSnapshot()
        {
            if (PartService.Instance == null || PartService.Instance.Part.CurrentValue <= 0 || PartService.Instance.Tutorial)
                return false;

            if (!ClockFor(mode).TryGetNow(out var now))
            {
                Status = "서버 시각 없음 — 종료 상태 저장 안 함";
                Debug.LogWarning($"[Offline] {Status}");
                return false;
            }
            Save(Capture(mode, now));
            Status = $"종료 저장 ({(int)mode + 1}.{mode})";
            return true;
        }

        /// <summary>
        /// 저장된 스냅샷으로 오프라인 정산을 계산하고 월급 봉투 팝업(OnRewardReady)을 띄운다.
        /// 최소 시간 이상 경과했다면 순수익이 0원이어도 팝업을 표시한다.
        /// </summary>
        public async Task ClaimAsync()
        {
            if (claiming || PendingResult.HasValue || !TryLoad(out var snapshot)) return;
            if (PartService.Instance != null && (PartService.Instance.Part.CurrentValue <= 0 || PartService.Instance.Tutorial))
                return;

            claiming = true;
            try
            {
                var (ok, now, latency) = await ClockFor(snapshot.Mode).FetchNowAsync();
                if (this == null) return;
                if (!ok)
                {
                    Status = "서버 시각 실패 — 다음 복귀 때 다시 시도";
                    return;
                }

                var result = Calculate(snapshot, now, latency);
                PlayerPrefs.DeleteKey(SnapshotKey);
                PlayerPrefs.Save();

                if (result.ElapsedSeconds < GameManager.Instance.Database.Economy.OfflineMinSeconds)
                {
                    Status = $"{result.ElapsedSeconds:0}초 — 최소 시간 미만, 지급 안 함";
                    return;
                }

                PendingResult = result;
                LastResult = result;
                Status = $"수령 대기 (+{result.Net:N0})";
                Debug.Log($"[Offline] 정산 준비 {result}");
                rewardReady.OnNext(result);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
            finally
            {
                claiming = false;
            }
        }

        /// <summary>팝업에서 [보상 받기](multiplier=1) 또는 [광고 2배](multiplier=2)를 눌렀을 때 지갑에 지급한다.</summary>
        public long AcceptReward(int multiplier = 1)
        {
            if (!PendingResult.HasValue) return 0;
            var result = PendingResult.Value;
            PendingResult = null;

            var mul = Math.Max(1, multiplier);
            var amount = result.Net * mul;
            if (amount > 0 && GameManager.Instance != null)
                GameManager.Instance.Wallet.Add((int)Math.Min(amount, int.MaxValue));

            Status = mul > 1 ? $"2배 지급 +{amount:N0}" : $"지급 +{amount:N0}";
            Debug.Log($"[Offline] 수령 완료 (x{mul}): +{amount:N0}");
            granted.OnNext(result);
            return amount;
        }

        /// <summary>디버그: 지금 상태로 N분 전에 종료한 것처럼 스냅샷을 만들고 바로 팝업을 띄운다.</summary>
        public void DebugSimulate(int minutes)
        {
            if (!ClockFor(mode).TryGetNow(out var now))
            {
                Status = "서버 시각 없음 — 먼저 'Fetch server time'";
                return;
            }
            PendingResult = null;
            Save(Capture(mode, now - minutes * 60_000L));
            _ = ClaimAsync();
        }

        /// <summary>디버그: 같은 상태 · 같은 N분으로 1 · 2번을 모두 계산해 로그로 남긴다 (지급 없음).</summary>
        public async Task DebugCompareAsync(int minutes)
        {
            var local = await CalculateFor(OfflineMode.Local, minutes);
            var server = await CalculateFor(OfflineMode.ServerTime, minutes);
            if (this == null) return;
            var line = $"[Offline 비교 {minutes}분] {local?.ToString() ?? "1.Local 실패"} | {server?.ToString() ?? "2.ServerTime 실패"}";
            Status = "비교 완료 (Console)";
            Debug.Log(line);
        }

        public Task RefreshServerTimeAsync() => serverClock.FetchNowAsync();

        async Task<OfflineResult?> CalculateFor(OfflineMode target, int minutes)
        {
            var clock = ClockFor(target);
            if (!clock.TryGetNow(out var exit)) return null;
            var snapshot = Capture(target, exit - minutes * 60_000L);
            var (ok, now, latency) = await clock.FetchNowAsync();
            return ok ? Calculate(snapshot, now, latency) : null;
        }

        IOfflineClock ClockFor(OfflineMode target) => target == OfflineMode.ServerTime ? serverClock : deviceClock;

        static OfflineResult Calculate(OfflineSnapshot snapshot, long now, long latency)
        {
            var economy = GameManager.Instance.Database.Economy;
            var dayLength = economy.PartLengthSeconds * PartService.PartsPerDay; // 하루 = 3파트 (오전 · 오후 · 새벽)
            return OfflineFormula.Calculate(snapshot, now, economy.OfflineMaxHours * 3600.0, dayLength, latency);
        }

        /// <summary>
        /// 현재 알바 명단 · 파트별 배치 · 부지/벨트/알바 공과금으로 하루 수익 · 3파트 월급 · 일평균 공과금을 스냅샷한다.
        /// </summary>
        static OfflineSnapshot Capture(OfflineMode target, long exitUnixMs)
        {
            var database = GameManager.Instance.Database;
            var economy = database.Economy;
            var snapshot = new OfflineSnapshot { mode = (int)target, exitUnixMs = exitUnixMs };
            var staff = StaffService.Instance;
            if (staff != null)
            {
                // 간단 공식 (2026-12-02): 수익 = 월급 + 공과금 + 이윤, 이윤 = 알바 하루 월급 × 이윤율.
                // 고용된 알바면 배치(대기실 · 근무 파트)와 무관하게 이윤 — 지급이 늘 양수, 알바가 많을수록 커진다.
                // shortcut: 실제 처리량 · 배치와 무관 — 알바 AI가 온라인에서 제대로 돌면 처리량 기반(병목) 공식으로 바꾼다
                var profit = 0f;
                foreach (var worker in staff.Workers)
                {
                    if (worker == null || worker.Fired) continue;
                    var wage = database.Staff.GetWage(worker.Stats.Total) * PartService.PartsPerDay;
                    profit += wage * TempProfitRate;
                    snapshot.wagePerDay += wage;
                    snapshot.workerCount++;
                }
                snapshot.grossPerDay = snapshot.wagePerDay + Mathf.FloorToInt(profit);
            }

            var utilityPerCycle = PartService.EstimateUtilityPerCycle();
            var intervalDays = Mathf.Max(1, economy.UtilityIntervalDays);
            snapshot.utilityPerDay = Mathf.RoundToInt((float)utilityPerCycle / intervalDays);
            if (snapshot.workerCount > 0) snapshot.grossPerDay += snapshot.utilityPerDay; // 공과금도 수익으로 상쇄 — 알바가 있으면 적자 없음
            return snapshot;
        }

        static void Save(OfflineSnapshot snapshot)
        {
            PlayerPrefs.SetString(SnapshotKey, JsonUtility.ToJson(snapshot));
            PlayerPrefs.Save();
        }

        static bool TryLoad(out OfflineSnapshot snapshot)
        {
            snapshot = null;
            var json = PlayerPrefs.GetString(SnapshotKey, null);
            if (string.IsNullOrEmpty(json)) return false;
            snapshot = JsonUtility.FromJson<OfflineSnapshot>(json);
            return snapshot != null;
        }
    }
}

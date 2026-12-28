using APC.Data;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Core
{
    /// <summary>
    /// 게임 상태와 Time.timeScale을 한곳에서 관리한다 (TechStack 5.3).
    /// timeScale은 이 클래스만 바꾼다. 다른 곳은 OpenPopup / SetPaused / SetGameSpeed 등을 호출한다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] GameDatabase database;

        readonly ReactiveProperty<GameState> state = new(GameState.Playing);
        readonly ReactiveProperty<float> gameSpeed = new(1f);

        int popupCount;
        int freezeCount; // 시간을 멈추는 팝업 수 (컴퓨터 창 · 튜토리얼 강조는 안 멈춤, 2026-12-14 사용자)
        int cutsceneCount;
        bool paused;
        bool active; // 설정이 맞아 켜졌다 — 꺼질 때 timeScale 되돌림 (R2-5: 옛 `Instance == this`)
        APC.Rules.IAds ads;

        public GameDatabase Database => database;
        public ReadOnlyReactiveProperty<GameState> State => state;

        /// <summary>배속 (디버그 ×1/×2/×4). 일시정지·팝업 중에는 적용되지 않는다.</summary>
        public ReadOnlyReactiveProperty<float> GameSpeed => gameSpeed;

        public bool IsPaused => paused;

        /// <summary>조이스틱 · 존 상호작용을 막아야 하는 상태인가.</summary>
        public bool IsGameplayInputBlocked => state.Value != GameState.Playing;

        // 상태 서비스 = 컨테이너 것 (R2-2). 밖에서는 각자 주입받는다 (R2-5: 다리 속성 닫음)
        Wallet Wallet { get; set; }
        LevelProgress Level { get; set; }
        PlayerUpgrades Upgrades { get; set; }

        /// <summary>오브젝트 보관함 (M31-3). 목록(`GameDatabase.Objects`)이 비면 null.</summary>
        Site.ObjectInventory Objects { get; set; }

        /// <summary>컨테이너가 Awake 전에 부른다 (스코프 실행 순서 −5000).</summary>
        [Inject]
        void Construct(Wallet wallet, LevelProgress level, PlayerUpgrades upgrades, Site.ObjectInventory objects, APC.Rules.IAds ads)
        {
            this.ads = ads;
            Wallet = wallet;
            Level = level;
            Upgrades = upgrades;
            Objects = objects;
        }

        void Awake()
        {
            // 기본 30 — 저사양 기기가 20~50fps로 흔들려 60 목표면 끊김이 더 보임. 설정 창 · DEBUG에서 고른 값이 있으면 그것 (M41-1)
            GameOptions.ApplyPowerSave(); // 프레임도 여기서
            Visuals.GraphicsTier.Apply();

            var missing = "database";
            if (database == null || !database.Validate(out missing))
            {
                Debug.LogError($"[GameManager] GameDatabase 설정이 비어 있습니다: {missing}", this);
                enabled = false;
                return;
            }

            active = true;
            if (ads != null) // 광고 재생 중엔 팝업처럼 멈춤 (R2-5: 옛 AdService가 GameManager.Instance를 불렀음)
            {
                ads.ShowStarted += OnAdStarted;
                ads.ShowEnded += OnAdEnded;
            }
            Wallet.Earned.Subscribe(Level.AddXp).AddTo(this); // 누적 번 돈 = 장 확장 조건 (M46-1, 레벨은 장)
            ApplyState();
            StartCoroutine(Visuals.GraphicsTier.Watch());
        }

        void OnDestroy()
        {
            if (active)
            {
                Time.timeScale = 1f;
                if (ads != null)
                {
                    ads.ShowStarted -= OnAdStarted;
                    ads.ShowEnded -= OnAdEnded;
                }
            }

            // Wallet · Level · Upgrades · Objects는 컨테이너가 Dispose (R2-2)
            state.Dispose();
            gameSpeed.Dispose();
        }

        void OnAdStarted() => OpenPopup();
        void OnAdEnded() => ClosePopup();

        /// <summary>팝업을 열 때 호출. 열린 수를 세므로 열 때마다 같은 stopTime으로 ClosePopup을 한 번씩 호출해야 한다.</summary>
        /// <param name="stopTime">false = 이동 · 상호작용만 막고 시간은 흐른다 (컴퓨터 창 · 튜토리얼 강조, 2026-12-14 사용자).</param>
        public void OpenPopup(bool stopTime = true)
        {
            popupCount++;
            if (stopTime) freezeCount++;
            ApplyState();
        }

        public void ClosePopup(bool stopTime = true)
        {
            if (popupCount == 0)
            {
                GameLog.Warn("[GameManager] 열린 팝업이 없는데 ClosePopup이 호출됐습니다.", this);
                return;
            }
            popupCount--;
            if (stopTime && freezeCount > 0) freezeCount--;
            ApplyState();
        }

        /// <summary>연출 시작. 시간은 흐르고 입력만 막힌다. EndCutscene과 짝을 맞춘다.</summary>
        public void BeginCutscene()
        {
            cutsceneCount++;
            ApplyState();
        }

        public void EndCutscene()
        {
            if (cutsceneCount == 0)
            {
                GameLog.Warn("[GameManager] 진행 중인 연출이 없는데 EndCutscene이 호출됐습니다.", this);
                return;
            }
            cutsceneCount--;
            ApplyState();
        }

        public void SetPaused(bool value)
        {
            paused = value;
            ApplyState();
        }

        public void SetGameSpeed(float speed)
        {
            gameSpeed.Value = Mathf.Max(0.1f, speed);
            ApplyState();
        }

        void ApplyState()
        {
            state.Value = popupCount > 0 ? GameState.Popup
                : paused ? GameState.Paused
                : cutsceneCount > 0 ? GameState.Cutscene
                : GameState.Playing;

            Time.timeScale = freezeCount > 0 || state.Value == GameState.Paused ? 0f : gameSpeed.Value;
        }
    }
}

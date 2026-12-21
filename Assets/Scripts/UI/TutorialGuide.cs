using System;
using System.Collections;
using System.Collections.Generic;
using APC.Cameras;
using APC.Contracts;
using APC.Core;
using APC.Economy;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 튜토리얼 (GDD 13, M56-12 `튜토리얼_v2` 2026-12-16). 사장실(오브젝트 6개)은 처음부터 있고 사장은 저금통 옆에서 시작 →
    /// 화면 누르기 → 전화기 앞까지 걷기 → 주문 전화기 → [물류]에서 하차장 · 갈색 선반 · 상차장을 반짝이는 자리(엑셀 `배치` 탭)에 바로 놓기 → [트럭]에서 하차 · 상차 트럭 받기(₩0)
    /// → 전화 끊기(하차 트럭 열림, 30상자) → 들기 → 선반 → 8개 → 꺼내기 → 상차 트럭 8개 → 돈(₩80) → 끝. 엑셀 `검수 보기`는 M45(검수 삭제)라 뺌.
    /// 그동안 `StartSequence.HoldForTutorial`로 파트 시계 · 하차 트럭(1대만)을 멈추고, 끝나면 `ReleaseTutorial` → 1일 오전.
    /// 잠금: 전화기는 그 단계 탭만(`ContractPopup.SetTutorialTab`) · 그 물건 카드만(`ObjectPlacer.HintRect`), HUD 카메라 버튼. 걷기는 자유.
    /// 단계가 시작할 때 카메라가 대상으로 날아가 확대 → `ControlsConfig.SpotlightHoldTime`초(또는 탭) 뒤 돌아오고, 그 뒤로는 가이드 화살표가 대상을 가리킨다.
    /// 안내 글은 화면 위 한 줄 배너 (단계가 끝날 때까지). 새 게임(세이브 없음)마다 처음부터 (M56-12 사용자: 새 게임마다 켬). 씬 `Site/Logistics`에 하나. UI는 실행 중 만든다.
    /// 끝나면(또는 세이브를 이어 하면) 열림 안내(M48, `TutorialGuide.Unlock.cs`)를 돌린다 — 같은 배너 · 화살표 · 탭 잠금.
    /// </summary>
    public sealed partial class TutorialGuide : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Staff.RestArea> restAreas; // R3-1
        [Inject] APC.Rules.IMetrics metrics; // R5-2
        APC.Core.TutorialProgress progress; // R5-2: 옛 정적 doneGuides

        [Inject]
        void BindProgress(APC.Core.TutorialProgress tutorialProgress)
        {
            progress = tutorialProgress;
            progress.BindGuide(() => Guiding);
        }
        [Inject] APC.Core.Registry<APC.Interaction.Interactor> interactors; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.InboundBay> inboundBays; // R3-1
        [Inject] APC.Core.Registry<APC.Site.PlacedObject> placedObjects; // R3-1
        [Inject] APC.Core.GameManager gameMgr; // R2-5
        [Inject] APC.Site.ObjectInventory objectInventory; // R2-5
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase gameDatabase; // R2-5
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.UI.ContractPopup contractPopup; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] BeltPlacer beltPlacer; // R2-5
        [Inject] VContainer.IObjectResolver resolver; // 켜진 기능 목록(Registry<T>)을 형마다 — 옛 Find<T> (남김 다시 고치기)
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // 옛 Find (남김 다시 고치기)
        [Inject] APC.Core.Registry<CameraModeButton> cameraButtons; // 옛 Find (남김 다시 고치기)
        [Inject] APC.Staff.RestTrashCarry trashCarry; // 옛 RestTrash 정적 (남김 다시 고치기)
        [Inject] APC.Core.Registry<Shelf> shelves; // 옛 Find (남김 다시 고치기)
        [Inject] Core.GameSave save; // R2-5
        sealed class Step
        {
            public string Message;
            public Func<Transform> Target; // null이면 강조 · 화살표 없음 (대상이 아직 없으면 생길 때까지 기다림)
            public Func<bool> Done;
            public Action Begin; // 단계가 시작할 때 한 번
            public string PlaceId; // 이 오브젝트를 놓는 단계 — 배치 화면까지 화살표로 안내 (ObjectPlacer.HintId)
            public bool NoSpotlight; // 줌인 강조 없이 화살표 · 배너만 (바로 앞 단계에 이어 하던 일을 끊지 않게)
        }

        /// <summary>디버그 메뉴: 시작할 때 튜토리얼을 건너뛴다.</summary>
        public static bool Disabled;

        /// <summary>디버그 [튜토리얼 다시]: 세이브를 지우고 새 게임 — 지금은 새 게임마다 튜토리얼이라 표시만 (M56-12. 옛 M51-4: 이게 켜야만 돌았음).</summary>
        public static bool ReplayFirst;

        [SerializeField, Tooltip("끄면 튜토리얼 없이 시작")] bool runOnStart = true;
        // 강조(줌인) 시간 · 확대 · 건너뛰는 거리 = ControlsConfig `튜토리얼 강조` (2026-12-13 사용자 — 옛: 이 컴포넌트 씬 값)
        Data.ControlsConfig Spot => gameDatabase.Controls;
        [SerializeField, Tooltip("반짝이는 칸 색 (알파 = 가장 밝을 때)")] Color glowColor = new(1f, 0.85f, 0.2f, 0.6f);

        [Header("하이어라키 참조 — 배너")]
        [SerializeField] TMP_Text banner;
        [SerializeField] GameObject bannerRoot;
        [SerializeField] CanvasScaler bannerScaler;
        bool portrait; // 배너 배치에 적용된 화면 방향 (세로 = true)
        bool atBottom; // 배너가 화면 아래에 있나 (컴퓨터가 열렸을 때)
        Interactor player;
        int stepIndex = -1;
        bool skipStep;
        bool bannerOn;
        bool spotlighting;
        Tween spotlightTween;
        bool spotlit;         // 이번 단계 강조를 마쳤나
        bool tapped;          // 이번 단계에서 화면을 눌렀나 (Update에서 모음)
        Vector3? tapGround;   // 그 탭이 가리킨 바닥 (y = 0)
        GameObject glow;      // 반짝이는 칸
        Material glowMaterial;
        readonly List<Button> lockedButtons = new();

        const string BossId = "BossRoom";

        // `튜토리얼_v2` `배치` 탭 (부지 왼쪽 위 = (0, 0) m, x 동 · y 남, 몸체) → 월드 x = 6 + x, z = 6 − y (Lv.1 3 × 3 = 36m, 칸 12m)
        static Rect ExcelRect(float x, float y, float w, float d) => Rect.MinMaxRect(6f + x, 6f - y - d, 6f + x + w, 6f - y);
        static readonly Rect UnloadSpot = ExcelRect(0f, 15f, 4f, 6f);  // 하차장 서쪽 벽
        static readonly Rect ShelfSpot = ExcelRect(19f, 14f, 3f, 2f);  // 갈색 선반
        static readonly Rect LoadSpot = ExcelRect(32f, 15f, 4f, 6f);   // 상차장 동쪽 벽
        static readonly Rect WalkSpot = ExcelRect(25.5f, 6.5f, 3f, 2f); // 전화기(26, 3) 앞 — 전화기 작업 자리 조금 아래
        static readonly Vector3 PlayerStart = new(18f, 0f, -1f);       // 사장 처음 자리 = 저금통 옆 `임시` (`튜토리얼_v2` 설정)

        public bool Running => stepIndex >= 0;

        /// <summary>튜토리얼 · 열림 안내가 화면에 떠 있는가 — 그동안 보관함이 넘쳐도 안 터진다 (StorageOverflow, 2026-12-12 사용자: 수리비가 안내의 돈 계산을 깨지 않게).</summary>
        public bool Guiding => stepIndex >= 0 || currentUnlock != null;
        public int StepIndex => stepIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ReplayFirst = false;
        }

        void Awake()
        {
            if (runOnStart && !Disabled) StartSequence.HoldForTutorial(); // 전화를 끊을 때까지 시계 · 트럭 멈춤 (세이브를 이어 하면 Start에서 풂)
        }

        void OnDestroy()
        {
            GuideArrow.TutorialTarget = null;
            if (glowMaterial != null) Destroy(glowMaterial);
        }

        // 배너는 팝업(정산 · 책상)이 열려 있으면 숨긴다 — 팝업 위를 가리지 않게. 강조 중(게임 멈춤)에는 보인다
        void Update()
        {
            if (Running && !spotlighting && Tapped())
            {
                tapped = true;
                tapGround = TapGround();
            }
            if (bannerRoot == null) return;
            var inPc = contractPopup != null && contractPopup.IsOpen; // 컴퓨터 단계는 화면 아래에 띄운다 (팝업 머리를 가리지 않게)
            if (IsPortrait() != portrait || inPc != atBottom) ApplyBannerLayout(IsPortrait(), inPc); // 화면 회전
            var show = bannerOn && (spotlighting || inPc || gameMgr.State.CurrentValue != GameState.Popup);
            if (bannerRoot.activeSelf != show) bannerRoot.SetActive(show);
            // 컴퓨터 화면 아래 배너는 잘 안 보여서 커졌다 작아졌다 (2026-12-11 사용자)
            bannerRoot.transform.localScale = Vector3.one * (inPc ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) : 1f);
        }

        IEnumerator Start()
        {
            if (!runOnStart) yield break;
            yield return null; // 모듈 · 선반 · 알바 서비스가 Start를 마칠 때까지
            if (bannerRoot != null)
            {
                ApplyBannerLayout(IsPortrait(), false);
                bannerRoot.SetActive(false);
            }
            foreach (var who in interactors)
            {
                if (who.GetComponent<StaffWorker>() == null) player = who;
            }
            var loaded = save != null && save.Loaded;
            if (loaded || Disabled)
            {
                if (loaded) StartSequence.ReleaseTutorial(partService); // 세이브를 이어 하면 튜토리얼 없음 (M31-9)
                yield return RunUnlocks(); // Disabled(디버그) 동안은 열림 안내도 쉰다 — 풀면 시작
                yield break;
            }
            ReplayFirst = false;
            MovePlayer(PlayerStart);
            LockCameraButtons();
            yield return Run();
            yield return RunUnlocks();
        }

        void LockCameraButtons()
        {
            foreach (var cameraButton in cameraButtons)
            {
                var button = cameraButton.GetComponent<Button>();
                if (!button.interactable) continue;
                button.interactable = false;
                lockedButtons.Add(button);
            }
        }

        void UnlockCameraButtons()
        {
            foreach (var button in lockedButtons)
            {
                if (button != null) button.interactable = true;
            }
            lockedButtons.Clear();
        }

        /// <summary>디버그: 지금 단계를 끝난 것으로 친다.</summary>
        public void SkipStep() => skipStep = true;

        /// <summary>디버그: 튜토리얼(또는 지금 열림 안내)을 끝낸다. 열림 안내는 계속 돈다.</summary>
        public void Stop()
        {
            StopAllCoroutines();
            if (spotlighting) // 강조 중에 끊으면 게임이 멈춘 채 남는다
            {
                spotlightTween.Kill();
                EndSpotlight(Camera.main.GetComponent<CameraRig>());
            }
            if (currentUnlock != null) EndUnlock();
            else Finish();
            StartCoroutine(RunUnlocks());
        }

        IEnumerator Run()
        {
            var steps = CreateSteps();
            yield return RunSteps(steps, true, (i, n) => metrics.Log(APC.Rules.MetricEvents.TutorialStep, ("step", i), ("total", n))); // 끝낸 단계 — step == total이면 튜토리얼 완료
            Finish();
        }

        /// <summary>단계들을 차례로 (배너 · 화살표 · 강조). spotlightEach = 단계마다 강조, 아니면 첫 단계만 (열림 안내 — 게임을 덜 멈춤).</summary>
        IEnumerator RunSteps(List<Step> steps, bool spotlightEach, Action<int, int> stepDone)
        {
            for (stepIndex = 0; stepIndex < steps.Count; stepIndex++)
            {
                var step = steps[stepIndex];
                skipStep = false;
                tapped = false;
                ObjectPlacer.HintId = step.PlaceId;
                step.Begin?.Invoke();
                ShowBanner(step.Message);

                // 대상이 생길 때까지 기다렸다가, 화면이 비어 있을 때(팝업 · 연출 없음) 한 번 강조한다
                Transform target = null;
                spotlit = step.Target == null || step.NoSpotlight || (!spotlightEach && stepIndex > 0);
                var stepStart = Time.unscaledTime;
                while (!skipStep && !step.Done())
                {
                    if (step.Target != null) target = step.Target() ?? target;
                    GuideArrow.TutorialTarget = Placing() || BeltPlacing() ? null : target; // 오브젝트 · 벨트를 놓는 동안엔 화살표 없음 (컴퓨터를 가리켜 거기 놓으라는 것처럼 보임)
                    if (!spotlit && target != null && gameMgr.State.CurrentValue == GameState.Playing
                        && Time.unscaledTime - stepStart >= Spot.SpotlightDelay)
                    {
                        if (NearPlayer(target.position))
                        {
                            spotlit = true; // 플레이어 가까이 = 이미 보임 — 멈추고 줌인하지 않음 (화살표 · 배너만)
                            continue;
                        }
                        yield return Spotlight(target.position);
                        spotlit = true;
                        tapped = false; // 강조를 넘긴 탭은 단계 탭이 아님
                        continue;
                    }
                    yield return null;
                }
                stepDone?.Invoke(stepIndex + 1, steps.Count);
            }
            stepIndex = -1;
        }

        void Finish()
        {
            stepIndex = -1;
            var grid = siteGrid;
            if (grid != null && !grid.IsUnlocked(BossId)) grid.Unlock(BossId); // 디버그로 멈춰도 사장실은 있게
            ShowGlow(null);
            ModulePanel.ClearDragHint();
            ObjectPlacer.HintId = null;
            ObjectPlacer.HintRect = null;
            if (contractPopup != null) contractPopup.SetTutorialTab(null);
            UnlockCameraButtons();
            StartSequence.ReleaseTutorial(partService); // 이제 보통 게임 (파트 시계 · 하차 트럭)
            GuideArrow.TutorialTarget = null;
            bannerOn = false;
        }

        bool NearPlayer(Vector3 point)
        {
            if (player == null) return false;
            var d = point - player.transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= Spot.SpotlightSkipDistance * Spot.SpotlightSkipDistance;
        }

        /// <summary>입력 막음(시간은 흐름) → 카메라 대상으로 이동 · 확대 → `SpotlightHoldTime`초 또는 탭 → 돌아와 재개.</summary>
        IEnumerator Spotlight(Vector3 point)
        {
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) yield break;
            var gm = gameMgr;
            gm.OpenPopup(stopTime: false); // 입력만 막고 시간은 흐른다 (2026-12-14 사용자, 옛: 게임 멈춤)
            spotlighting = true;
            spotlightTween = rig.Spotlight(point, Spot.SpotlightZoom, Spot.SpotlightFlyDuration);
            yield return spotlightTween.WaitForCompletion();
            for (var t = 0f; t < Spot.SpotlightHoldTime && !Tapped(); t += Time.unscaledDeltaTime) yield return null;
            EndSpotlight(rig);
        }

        void EndSpotlight(CameraRig rig)
        {
            rig.EndSpotlight();
            spotlighting = false;
            gameMgr.ClosePopup(stopTime: false);
        }

        bool Tapped()
        {
            var pointer = Pointer.current;
            return pointer != null && pointer.press.wasPressedThisFrame;
        }

        List<Step> CreateSteps()
        {
            var popup = contractPopup;
            var boxes = PartService.TutorialBoxes;
            var money = new Step { Message = "트럭이 떠나면 돈이 들어와요! (화면을 누르세요)", Done = () => tapped };
            money.Begin = () => money.Message = $"트럭이 떠나면 돈이 들어와요! +₩{wallet.Cash.CurrentValue:N0} (화면을 누르세요)";
            return new List<Step>
            {
                // 1. 시작 — 사장실은 처음부터 있다
                new() { Message = "오늘부터 물류센터 사장님! (화면을 누르세요)", Done = () => tapped },
                new()
                {
                    Message = "끌어서 걸어 보세요",
                    Begin = () => GlowRect(WalkSpot),
                    Target = () => glow.transform,
                    Done = () => popup.IsOpen || player != null && Grow(WalkSpot, 0.5f).Contains(new Vector2(player.transform.position.x, player.transform.position.z)), // 먼저 전화기를 열어도 넘어감
                },
                new()
                {
                    Message = "전화로 물건을 주문해요",
                    Begin = () => { ShowGlow(null); popup.SetTutorialTab(ContractPopup.Tab.Object); },
                    Target = () => DeskPc(Contracts.Desk.Phone),
                    Done = () => popup.IsOpen,
                },
                // 2. 설치 — 시작 세트(보관함, 무료)를 전화기 카드로 바로 놓기 (사용자 2026-12-16 '튜토리얼만 바로 놓기')
                PlaceStep("트럭이 상자를 내려 주는 곳", UnloadId, UnloadSpot),
                PlaceStep("상자를 넣어 두는 선반이에요", ShelfId, ShelfSpot),
                PlaceStep("트럭에 상자를 싣는 곳이에요", "LoadBrown", LoadSpot),
                TruckStep("상자를 싣고 오는 트럭이에요", () => playerUpgrades.UnloadTrucks > 0),
                TruckStep("이 트럭도 선물이에요", () => playerUpgrades.LoadTrucks > 0),
                new()
                {
                    Message = "준비 끝! 전화를 끊고 일을 시작해요",
                    Begin = () => popup.SetTutorialTab(null),
                    Done = () =>
                    {
                        if (popup.IsOpen || Placing()) return false;
                        StartSequence.OpenTrucks(); // 첫 하차 트럭 (튜토리얼 동안 1대만)
                        return true;
                    },
                },
                // 3. 하차장 → 선반
                new()
                {
                    Message = "트럭이 상자를 싣고 왔어요",
                    Target = () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet),
                    Done = () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet && z.Storage.Count.CurrentValue > 0) != null,
                },
                new()
                {
                    Message = $"발판을 밟으면 상자를 {playerUpgrades.Capacity}개 들어요",
                    Target = () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet),
                    Done = Carrying,
                },
                new()
                {
                    Message = "선반 발판을 밟아 넣어요",
                    Target = () => Find<Shelf>(s => s.Item != null),
                    Done = () => ShelvedCount() > 0,
                },
                new()
                {
                    // 트럭에 바로 실은 것도 센다 — 선반만 세면 몇 개를 먼저 상차했을 때 영영 8개가 안 됐다 (2026-12-14 사용자)
                    Message = $"선반에 {boxes}개를 모아요",
                    Target = () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet),
                    Done = () => ShelvedCount() + Loaded() >= boxes || Shipped(),
                },
                // 4. 선반 → 상차
                new()
                {
                    Message = "빈손으로 밟으면 꺼내요",
                    Target = () => Find<Shelf>(s => s.Item != null),
                    Done = () => Carrying() || Loaded() > 0 || Shipped(), // 이미 상차해 봤으면 넘어감
                },
                new()
                {
                    Message = "트럭에 바로 실어요",
                    Target = () => Find<TruckLoadZone>(_ => true),
                    Done = () => Loaded() > 0 || Shipped(),
                },
                new()
                {
                    Message = $"상자 {boxes}개를 채우면 떠나요",
                    Target = () => Find<Shelf>(s => s.Item != null),
                    NoSpotlight = true, // 1개 싣자마자 선반으로 줌인하면 나르던 흐름이 끊김 (2026-12-13 사용자)
                    Done = () => Shipped(),
                },
                // 5. 첫 돈 — 트럭이 떠나면 지갑에 바로 (M53-9)
                money,
                new() { Message = "잘했어요! 이제 혼자 해 봐요 (화면을 누르세요)", Done = () => tapped },
            };
        }

        const string ShelfId = "ShelfBrown"; // Lv.1은 첫 지역(갈색)만

        const string UnloadId = "Unload"; // 하차장 오브젝트 (M53-7)

        /// <summary>
        /// 주문 전화기 [물류]에서 그 물건 카드(보관함의 무료 시작 세트)를 눌러 바로 배치 화면 → 반짝이는 자리(spot)에만 놓고 [확인] · [닫기] → 전화기로 돌아옴 (M56-12).
        /// </summary>
        Step PlaceStep(string message, string id, Rect spot) => new()
        {
            Message = message,
            PlaceId = id,
            Begin = () =>
            {
                ObjectPlacer.HintRect = spot;
                contractPopup.SetTutorialTab(ContractPopup.Tab.Object);
                GlowRect(spot);
            },
            Target = () => Placing() || contractPopup.IsOpen ? null : DeskPc(Contracts.Desk.Phone),
            NoSpotlight = true, // 전화기 화면에서 이어서 — 줌인이 끊지 않게
            Done = () =>
            {
                if (Placing() || placedObjects.CountPlaced(id) == 0) return false;
                ObjectPlacer.HintRect = null;
                ShowGlow(null);
                return true;
            },
        };

        /// <summary>주문 전화기 [트럭]에서 첫 트럭(₩0)을 받는다.</summary>
        Step TruckStep(string message, Func<bool> done) => new()
        {
            Message = message,
            Begin = () => contractPopup.SetTutorialTab(ContractPopup.Tab.Truck),
            Target = () => Placing() || contractPopup.IsOpen ? null : DeskPc(Contracts.Desk.Phone),
            NoSpotlight = true,
            Done = done,
        };

        Rect Grow(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);

        void MovePlayer(Vector3 position)
        {
            if (player == null) return;
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false; // CharacterController는 꺼야 위치를 직접 바꿀 수 있다
            player.transform.position = new Vector3(position.x, player.transform.position.y, position.z);
            if (controller != null) controller.enabled = true;
        }

        bool Placing() => objectPlacer != null && objectPlacer.IsActive;

        bool BeltPlacing() => beltPlacer != null && beltPlacer.IsActive;

        bool Carrying() => player != null && player.Stack != null && player.Stack.Items.Count > 0;

        Vector2Int PlayerCell() => player == null || siteGrid == null ? new Vector2Int(-99, -99) : siteGrid.WorldToCell(player.transform.position);

        bool Shipped() => OutboundBay.ShippedCount > 0;

        /// <summary>정차한 상차 트럭들에 실린 수.</summary>
        int Loaded()
        {
            var n = 0;
            foreach (var bay in outboundBays)
            {
                if (bay.DockedTruck != null && bay.DockedTruck.Order != null) n += bay.DockedTruck.Order.LoadedCount;
            }
            return n;
        }

        Vector3? TapGround()
        {
            var cam = Camera.main;
            var pointer = Pointer.current;
            if (cam == null || pointer == null) return null;
            var ray = cam.ScreenPointToRay(pointer.position.ReadValue());
            return new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var d) ? ray.GetPoint(d) : null;
        }

        /// <summary>그 칸에 반짝이는 사각형 (SiteExpansion 넓히기 연출과 같은 재질). null = 끔.</summary>
        void ShowGlow(Vector2Int? cell)
        {
            if (cell == null)
            {
                GlowRect(null);
                return;
            }
            var size = gameDatabase.Site.CellSize - 0.2f;
            var center = siteGrid.CellCenter(cell.Value);
            GlowRect(new Rect(center.x - size * 0.5f, center.z - size * 0.5f, size, size));
        }

        /// <summary>월드 x · z 사각형에 반짝이는 판 (놓을 자리 = 몸체 크기, M56-12). null = 끔.</summary>
        void GlowRect(Rect? area)
        {
            if (glow != null) Destroy(glow);
            glow = null;
            if (area is not { } rect) return;
            {
                var half = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
                var mesh = new Mesh();
                mesh.SetVertices(new List<Vector3> { new(-half.x, 0f, -half.y), new(-half.x, 0f, half.y), new(half.x, 0f, half.y), new(half.x, 0f, -half.y) });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                glow = new GameObject("TutorialGlow");
                glow.AddComponent<MeshFilter>().sharedMesh = mesh;
                if (glowMaterial == null) glowMaterial = new Material(gameDatabase.Logistics.BeltOverlayMaterial) { color = glowColor };
                glow.AddComponent<MeshRenderer>().sharedMaterial = glowMaterial;
                DOTween.Sequence()
                    .Append(glowMaterial.DOFade(glowColor.a * 0.3f, 0.45f).SetEase(Ease.InQuad))
                    .Append(glowMaterial.DOFade(glowColor.a, 0.45f).SetEase(Ease.OutQuad))
                    .SetLoops(-1).SetUpdate(true).SetLink(glow);
            }
            glow.transform.position = new Vector3(rect.center.x, 0.07f, rect.center.y);
        }

        Transform DeskPc(Contracts.Desk desk) => Find<ContractPC>(pc => pc.Room == desk);

        int ShelvedCount()
        {
            var n = 0;
            foreach (var shelf in shelves) n += shelf.Count.CurrentValue;
            return n;
        }

        bool Built(string id) => siteGrid == null || siteGrid.IsUnlocked(id);

        /// <summary>켜진 T 중 match인 첫 것. 존(InteractionZone 계열)은 존 목록에서, 나머지는 Registry&lt;T&gt; — T는 Registration을 가져야 한다 (없으면 늘 null).</summary>
        Transform Find<T>(Predicate<T> match) where T : Component
        {
            if (typeof(APC.Interaction.InteractionZone).IsAssignableFrom(typeof(T)))
            {
                foreach (var zone in interactionZones)
                {
                    if (zone is T c && match(c)) return c.transform;
                }
                return null;
            }
            foreach (var c in resolver.Resolve<APC.Core.Registry<T>>())
            {
                if (match(c)) return c.transform;
            }
            return null;
        }

        void ShowBanner(string text)
        {
            if (banner == null) return;
            banner.text = text;
            bannerOn = true;
        }

        bool IsPortrait() => ScreenLayout.Portrait; // 화면 방향 플래그 (M21-1)

        /// <summary>
        /// 가로: 1920×1080 높이 기준, 가운데 고정 너비 1100.
        /// 세로: 1080×2340 너비 기준, 좌우 여백 20으로 화면 너비를 따라 늘어남, 화면 위에서 1/5 지점.
        /// bottom이면 화면 맨 아래 (컴퓨터 팝업이 열린 단계).
        /// </summary>
        void ApplyBannerLayout(bool toPortrait, bool bottom)
        {
            portrait = toPortrait;
            atBottom = bottom;
            var r = (RectTransform)bannerRoot.transform;
            if (portrait)
            {
                bannerScaler.referenceResolution = new Vector2(1080f, 2340f);
                bannerScaler.matchWidthOrHeight = OrientationCanvasScaler.ComputeMatch(Screen.width, Screen.height, bannerScaler.referenceResolution);
                r.anchorMin = new Vector2(0f, 0.8f); // 화면 위에서 1/5 지점 (기기 비율과 상관없이)
                r.anchorMax = new Vector2(1f, 0.8f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(-40f, 84f);
            }
            else
            {
                bannerScaler.referenceResolution = new Vector2(1920f, 1080f);
                bannerScaler.matchWidthOrHeight = OrientationCanvasScaler.ComputeMatch(Screen.width, Screen.height, bannerScaler.referenceResolution);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0f, -110f); // HUD 돈 · 저금통 줄 아래
                r.sizeDelta = new Vector2(1100f, 84f);
            }
            if (!bottom) return;
            r.anchorMin = new Vector2(r.anchorMin.x, 0f);
            r.anchorMax = new Vector2(r.anchorMax.x, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(0f, 8f);
        }
    }
}

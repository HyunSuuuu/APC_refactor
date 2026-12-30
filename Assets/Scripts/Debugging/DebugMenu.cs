using System.Collections;
using System.Collections.Generic;
using APC.Controls;
using APC.Core;
using APC.Data;
using APC.Site;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;

namespace APC.Debugging
{
    /// <summary>
    /// 테스트용 메뉴 (GDD 15.3). 에디터 · Development 빌드, 그리고 `releaseBuild`가 켜져 있으면 일반 빌드에서도 동작한다 (2026-11-20).
    /// 왼쪽 아래 작은 톱니 버튼을 누르면 버튼 두 개가 펼쳐진다 (2026-12-14). 둘로 나눠 연다 (2026-11-29): [CHEAT] = 게임 진행을 바꾸는 것(돈 · 레벨 · 무료 알바 · 해금 · 파트 종료 · 오프라인 지급),
    /// [DEBUG](F1) = 진행은 그대로인 확인 · 측정 도구(배속 · 일시정지 · 튜토리얼 · 시작 건너뛰기 · 제자리 복귀 · 성능 토글 · 알바 목록). 한 번에 하나만 열린다.
    /// 마일스톤마다 항목을 추가한다.
    /// </summary>
    public sealed class DebugMenu : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Staff.RestArea> restAreas; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.BeltJunction> beltJunctions; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Characters.PlayerMover playerMover; // R2-5
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig;
        [Inject] APC.UI.TutorialGuide tutorialGuide; // R2-5
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵에만 (R14) — 최종 형태가 따로
        [Inject] APC.Site.CenterShop centerShop; // 새 물류센터에만
        const float ReferenceHeight = 1080f;
        const float PanelWidth = 460f;
        static readonly float[] Speeds = { 1f, 2f, 4f };
        static readonly int[] CashAmounts = { 100, 1000, 10000 };

        [SerializeField] bool openOnStart;
        [SerializeField] Key toggleKey = Key.F1;
        [SerializeField, Tooltip("일반(Release) 빌드에서도 보인다 — 출시 전에 끈다")] bool releaseBuild = true;

        static DebugMenu active;
        static Rect toggleScreenRect;
        static Rect cheatToggleScreenRect;
        static Rect panelScreenRect;

        enum Tab { None, Cheat, Debug }

        Tab tab;
        bool dayPending; // [하루 넘기기]를 눌러 두었다 — 정산을 가리지 않게 메뉴를 닫을 때 넘긴다
        FloatingJoystick heldJoystick; // 카메라 뷰 동안 꺼 둔 조이스틱 — 어떻게 돌아오든 추적이 되면 다시 켠다
        bool expanded; // 톱니 버튼으로 [DEBUG] [CHEAT]를 펼쳤다
        Vector2 scroll;
        Texture2D gearIcon;
        GUIStyle labelStyle;
        GUIStyle buttonStyle;
        GUIStyle headerStyle;

        /// <summary>
        /// 화면 좌표(Input System 기준, 왼쪽 아래 원점)가 디버그 메뉴 위인가.
        /// IMGUI는 EventSystem 레이캐스트에 잡히지 않으므로 조이스틱이 따로 확인한다.
        /// </summary>
        public static bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (active == null) return false;
            return toggleScreenRect.Contains(screenPosition) || cheatToggleScreenRect.Contains(screenPosition) || (active.tab != Tab.None && panelScreenRect.Contains(screenPosition));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            active = null;
            StaffRules.ForceCostume = false;
        }

        void Awake()
        {
            if (!Debug.isDebugBuild && !releaseBuild)
            {
                Destroy(this);
                return;
            }
            active = this;
            UiHitTest.AddArea(ContainsScreenPoint); // R5-2: Controls가 DebugMenu를 직접 부르지 않게
            tab = openOnStart ? Tab.Debug : Tab.None;
            expanded = openOnStart;
        }

        void Start()
        {
            if (fullMap.IsCenter() && CenterSkip.Resume(train => BuildFinal(gameManager, train)) is { } skip) StartCoroutine(skip);
        }

        /// <summary>톱니 그림 (그림 파일 없이 코드로 한 번 그린다).</summary>
        Texture2D GearIcon
        {
            get
            {
                if (gearIcon != null) return gearIcon;
                const int size = 64;
                gearIcon = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var dx = x - size * 0.5f + 0.5f;
                    var dy = y - size * 0.5f + 0.5f;
                    var r = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                    var tooth = Mathf.Cos(Mathf.Atan2(dy, dx) * 8f) > 0.3f; // 이 8개
                    var outer = tooth ? 0.95f : 0.72f;
                    var on = r <= outer && r >= 0.3f;
                    pixels[y * size + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
                gearIcon.SetPixels32(pixels);
                gearIcon.Apply();
                return gearIcon;
            }
        }

        void OnDestroy()
        {
            if (active == this) active = null;
            UiHitTest.RemoveArea(ContainsScreenPoint);
            if (gearIcon != null) Destroy(gearIcon);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
            {
                expanded = true;
                Toggle(Tab.Debug);
            }
            if (heldJoystick != null && cameraRig.Mode.CurrentValue == APC.Cameras.CameraMode.Follow)
            {
                heldJoystick.InputEnabled = true;
                heldJoystick = null;
            }
            if (dayPending && tab == Tab.None && partService.IsRunning && gameManager.State.CurrentValue == GameState.Playing)
            {
                dayPending = false;
                partService.EndPart();
            }
        }

        void OnGUI()
        {
            EnsureStyles();
            var scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            // 왼쪽 아래 구석에 작은 톱니 그림 버튼 하나 — 누르면 오른쪽에 [DEBUG] [CHEAT]가 펼쳐진다 (2026-12-14 사용자: 큰 버튼 둘이 보관함을 가림)
            var iconRect = new Rect(8f, ReferenceHeight - 60f, 52f, 52f);
            var toggleRect = new Rect(68f, ReferenceHeight - 60f, 128f, 52f);
            var cheatRect = new Rect(204f, ReferenceHeight - 60f, 128f, 52f);
            if (Event.current.type == EventType.Repaint)
            {
                toggleScreenRect = ToScreenRect(iconRect, scale);
                cheatToggleScreenRect = expanded ? ToScreenRect(new Rect(toggleRect.x, toggleRect.y, cheatRect.xMax - toggleRect.x, toggleRect.height), scale) : default;
            }
            if (GUI.Button(iconRect, GearIcon, buttonStyle))
            {
                expanded = !expanded;
                if (!expanded) tab = Tab.None;
            }
            if (!expanded) return;
            if (GUI.Button(toggleRect, tab == Tab.Debug ? "CLOSE" : "DEBUG", buttonStyle)) Toggle(Tab.Debug);
            if (GUI.Button(cheatRect, tab == Tab.Cheat ? "CLOSE" : "CHEAT", buttonStyle)) Toggle(Tab.Cheat);
            if (tab == Tab.None) return;

            var area = new Rect(12f, 130f, PanelWidth, ReferenceHeight - 202f); // 아래 버튼 줄 위에서 끝남
            // 아래가 잘리므로 드래그(마우스 · 터치) · 휠로 스크롤. 버튼 위에서 끌어도 스크롤된다
            var e = Event.current;
            if (e.type == EventType.MouseDrag && area.Contains(e.mousePosition))
            {
                scroll.y -= e.delta.y;
                e.Use();
            }
            GUILayout.BeginArea(area);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.BeginVertical(GUI.skin.box);
            var gm = gameManager;
            if (gm == null) GUILayout.Label("GameManager not found", labelStyle);
            else
            {
                DrawStatus(gm);
                if (tab == Tab.Cheat) DrawCheats(gm);
                else DrawDebug(gm);
            }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (e.type == EventType.Repaint) panelScreenRect = ToScreenRect(area, scale); // 스크롤 영역 전체를 조이스틱에서 막는다
        }

        /// <summary>IMGUI 좌표(왼쪽 위 원점, 기준 해상도) → 화면 좌표(왼쪽 아래 원점, px)</summary>
        Rect ToScreenRect(Rect guiRect, float scale)
            => new(guiRect.x * scale, Screen.height - guiRect.yMax * scale, guiRect.width * scale, guiRect.height * scale);

        void Toggle(Tab target)
        {
            tab = tab == target ? Tab.None : target;
            scroll = Vector2.zero;
        }

        void DrawStatus(GameManager gm)
        {
            var level = levelProgress;
            GUILayout.Label(tab == Tab.Cheat ? "CHEAT" : "DEBUG", headerStyle);
            GUILayout.Label($"State  {gm.State.CurrentValue}   timeScale {Time.timeScale:0.##}", labelStyle);
            GUILayout.Label(fullMap.IsCenter() ? $"센터 Lv.{siteExpansion.Stage.CurrentValue}   알바 {staffService.Workers.Count}명" : $"Lv.{level.Level.CurrentValue}   번 돈 {level.TotalXp:N0}/{level.NextLevelXp:N0}", labelStyle);
            GUILayout.Label($"Cash  {wallet.Cash.CurrentValue:N0}   Piggy  {wallet.Piggy.CurrentValue:N0}", labelStyle);
        }

        /// <summary>치트: 게임 진행(돈 · 레벨 · 알바 · 해금 · 파트 · 오프라인 지급)을 바꾼다.</summary>
        void DrawCheats(GameManager gm)
        {
            var level = levelProgress;
            Header("Cash");
            GUILayout.BeginHorizontal();
            foreach (var amount in CashAmounts)
            {
                if (GUILayout.Button($"+{amount:N0}", buttonStyle)) wallet.Add(amount);
            }
            GUILayout.EndHorizontal();

            var center = fullMap.IsCenter(); // 새 물류센터에는 레벨 · 파트 · 오프라인 · 모듈이 없다
            if (center) DrawCenter();
            else
            {
                Header("Level");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Level Up", buttonStyle)) level.LevelUpNow(siteExpansion);
                if (GUILayout.Button("Earned +100", buttonStyle)) level.AddXp(100); // 누적 번 돈만 (지갑은 그대로)
                if (GUILayout.Button("Lv.5", buttonStyle)) // Lv.5로 넓히기 (GDD 9.2)
                {
                    while (!level.IsMax) level.LevelUpNow(siteExpansion);
                }
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button(APC.Logistics.InboundQueue.ForceGoldenNext ? "[Golden next]" : "Golden truck", buttonStyle)) APC.Logistics.InboundQueue.ForceGoldenNext = true; // 다음 도착 = 황금 트럭 (GDD 7.9)

            DrawOverflowCheats();
            if (!center) DrawOfflineCheats();
            DrawStaffCheats();
            if (!center) DrawUnlock(gm);
            Header("Final");
            if (GUILayout.Button("Final form (all max)", buttonStyle)) StartCoroutine(FinalForm(gm));
        }

        /// <summary>새 물류센터 (N8-3): 한 단계 넓히기 · 잠긴 구역 열기 · 구간 건너뛰기(씬을 다시 연다).</summary>
        void DrawCenter()
        {
            Header("Center");
            GUILayout.BeginHorizontal();
            GUI.enabled = !siteExpansion.IsMaxStage;
            if (GUILayout.Button(siteExpansion.IsMaxStage ? "가장 넓음" : $"센터 Lv.{siteExpansion.Stage.CurrentValue + 1}로", buttonStyle)) siteExpansion.Expand();
            GUI.enabled = !centerShop.AreaOpen;
            if (GUILayout.Button("잠긴 구역 열기", buttonStyle)) centerShop.AreaOpen = true;
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            Header("구간 건너뛰기 (새로 시작)");
            const int columns = 2;
            for (var i = 0; i < CenterSkip.Segments.Length; i++)
            {
                if (i % columns == 0) GUILayout.BeginHorizontal();
                if (GUILayout.Button($"{i + 1} {CenterSkip.Segments[i].Name}", buttonStyle, GUILayout.Width(PanelWidth / columns - 24f))) CenterSkip.Go(i + 1, gameObject.scene);
                if (i % columns == columns - 1 || i == CenterSkip.Segments.Length - 1) GUILayout.EndHorizontal();
            }
        }

        /// <summary>넘침 · 수리 (2026-12-10): 플레이어에게 가장 가까운 팔레트 · 선반을 채우거나(경고 → 5초 뒤) 바로 무너뜨림, 고장 전부 고침.</summary>
        void DrawOverflowCheats()
        {
            Header($"Overflow (broken {APC.Core.DebugServices.Get<APC.Logistics.BrokenStorages>()?.Count ?? 0})");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pallet fill", buttonStyle)) APC.Logistics.StorageOverflow.DebugNearest(false)?.DebugOverfill(false);
            if (GUILayout.Button("Pallet topple", buttonStyle)) APC.Logistics.StorageOverflow.DebugNearest(false)?.DebugOverfill(true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Shelf fill", buttonStyle)) APC.Logistics.StorageOverflow.DebugNearest(true)?.DebugOverfill(false);
            if (GUILayout.Button("Shelf burst", buttonStyle)) APC.Logistics.StorageOverflow.DebugNearest(true)?.DebugOverfill(true);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Fix all broken", buttonStyle)) APC.Core.DebugServices.Get<APC.Logistics.BrokenStorages>()?.DebugFixAll();
        }

        /// <summary>디버그: 진행은 그대로 두는 확인 · 측정 도구.</summary>
        void DrawDebug(GameManager gm)
        {
            Header("Speed");
            GUILayout.BeginHorizontal();
            foreach (var speed in Speeds)
            {
                var selected = Mathf.Approximately(gm.GameSpeed.CurrentValue, speed);
                if (GUILayout.Button(selected ? $"[x{speed:0}]" : $"x{speed:0}", buttonStyle)) gm.SetGameSpeed(speed);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal(); // 목표 프레임 — 다음 실행에도 유지 (M41-1, GDD 15.3)
            foreach (var fps in FrameLimit.Options)
                if (GUILayout.Button(Application.targetFrameRate == fps ? $"[{fps}fps]" : $"{fps}fps", buttonStyle)) FrameLimit.Set(fps);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(gm.IsPaused ? "Resume" : "Pause", buttonStyle)) gm.SetPaused(!gm.IsPaused);
            DrawCamera();
            DrawPart();
            var footprints = FindAnyObjectByType<APC.Visuals.Footprints>(); // 발자국 켜고 끄기 — Game 씬에만 있음 (2026-12-15)
            if (footprints != null && GUILayout.Button(footprints.enabled ? "[Footprints on]" : "Footprints off", buttonStyle)) footprints.enabled = !footprints.enabled;
            var save = DebugServices.Get<GameSave>(); // 게임 세이브 (M31-9)
            if (save != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Save now", buttonStyle)) save.Save();
                if (GUILayout.Button("세이브 지우고 다시 시작", buttonStyle)) save.DeleteAndRestart();
                GUILayout.EndHorizontal();
                if (GUILayout.Button("튜토리얼 다시 (세이브 지움)", buttonStyle)) // 새 게임 = 튜토리얼부터 (M56-12)
                {
                    APC.UI.TutorialGuide.ReplayFirst = true;
                    save.DeleteAndRestart();
                }
            }
            var tutorial = tutorialGuide; // 튜토리얼 (GDD 12)
            if (tutorial != null && tutorial.Running)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button($"Tutorial {tutorial.StepIndex + 1} → next", buttonStyle)) tutorial.SkipStep();
                if (GUILayout.Button("Tutorial off", buttonStyle)) tutorial.Stop();
                GUILayout.EndHorizontal();
            }

            DrawOffline();
            DrawStaff();
            DrawRestTrash();
            DrawSite();
        }

        /// <summary>카메라 뷰 (2026-12-30 사용자): 새 HUD에서 빠진 자유 카메라(끌기 = 이동, 핀치 · 휠 = 줌)와 시점 회전.</summary>
        void DrawCamera()
        {
            if (cameraRig == null) return;
            Header("Camera");
            GUILayout.BeginHorizontal();
            var free = cameraRig.Mode.CurrentValue == APC.Cameras.CameraMode.Free;
            if (GUILayout.Button(free ? "[내 캐릭터로]" : "카메라 뷰", buttonStyle))
            {
                cameraRig.ToggleMode();
                if (!free && (heldJoystick = FindAnyObjectByType<FloatingJoystick>()) != null) heldJoystick.InputEnabled = false;
            }
            if (GUILayout.Button("시점 90° 회전", buttonStyle)) cameraRig.RotateClockwise();
            GUILayout.EndHorizontal();
        }

        /// <summary>소파 쓰레기 (M49 → M53-6): 모든 소파 앞 쓰레기를 1개 · 최대까지 채움.</summary>
        void DrawRestTrash()
        {
            var area = APC.Staff.RestArea.Current(restAreas);
            if (area == null) return;
            Header($"Sofa trash (max {area.TrashPerSofa})");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fill 1", buttonStyle)) area.DebugFillTrash(1);
            if (GUILayout.Button($"Fill {area.TrashPerSofa}", buttonStyle)) area.DebugFillTrash(area.TrashPerSofa);
            GUILayout.EndHorizontal();
        }

        static readonly int[] OfflineMinutes = { 10, 60, 360 };

        /// <summary>오프라인 수익 (GDD 8.5, 디버그): 다음 종료에 쓸 모드 · 1 · 2번 비교(로그만) · 서버 시간 · 종료 저장.</summary>
        void DrawOffline()
        {
            var offline = DebugServices.Get<APC.Offline.OfflineRewardService>();
            if (offline == null) return;
            Header("Offline");
            GUILayout.Label($"Mode {(int)offline.Mode + 1}.{offline.Mode}   ServerTime {(offline.HasServerTime ? "ok" : "none")}   Saved {(offline.HasPendingSnapshot ? "yes" : "no")}", labelStyle);
            GUILayout.Label(offline.Status, labelStyle);
            if (offline.LastResult is { } last) GUILayout.Label(last.ToString(), labelStyle);
            GUILayout.BeginHorizontal();
            foreach (APC.Offline.OfflineMode m in System.Enum.GetValues(typeof(APC.Offline.OfflineMode)))
            {
                var label = $"{(int)m + 1}.{m}";
                if (GUILayout.Button(offline.Mode == m ? $"[{label}]" : label, buttonStyle)) offline.Mode = m;
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Compare 1h", buttonStyle)) _ = offline.DebugCompareAsync(60);
            if (GUILayout.Button("Fetch server time", buttonStyle)) _ = offline.RefreshServerTimeAsync();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Save exit", buttonStyle)) offline.SaveSnapshot();
        }

        /// <summary>오프라인 수익 지급 (치트): N분 경과 시뮬 · 받기.</summary>
        void DrawOfflineCheats()
        {
            var offline = DebugServices.Get<APC.Offline.OfflineRewardService>();
            if (offline == null) return;
            Header("Offline");
            GUILayout.BeginHorizontal();
            foreach (var minutes in OfflineMinutes)
            {
                if (GUILayout.Button($"+{FormatMinutes(minutes)}", buttonStyle)) offline.DebugSimulate(minutes);
            }
            if (GUILayout.Button("Claim", buttonStyle)) _ = offline.ClaimAsync();
            GUILayout.EndHorizontal();
        }

        string FormatMinutes(int minutes) => minutes >= 60 ? $"{minutes / 60}h" : $"{minutes}m";

        /// <summary>무료 알바 (치트): 직무 지정 생성 · 100명 섞어 생성. 고용금 · 최대 인원 없음.</summary>
        void DrawStaffCheats()
        {
            var staff = staffService;
            if (staff == null) return;

            Header($"Staff ({staff.Workers.Count})");
            var roles = fullMap.IsCenter() ? CenterRoles : StressRoles;
            // 1명씩 생성 (패널 폭에 맞춰 한 줄 3개)
            for (var r = 0; r < roles.Length; r++)
            {
                if (r % RowSize == 0) GUILayout.BeginHorizontal();
                if (GUILayout.Button($"+{roles[r]}", buttonStyle)) staff.Spawn(roles[r]);
                if (r % RowSize == RowSize - 1 || r == roles.Length - 1) GUILayout.EndHorizontal();
            }
            // 스트레스 테스트: 고른 직무(여러 개)를 돌아가며 섞어 100명 한 번에 (고용금 · 최대 인원 무시, 2026-11-25)
            GUILayout.Label("Hire 100 mixed — roles:", labelStyle);
            var picked = 0;
            for (var r = 0; r < roles.Length; r++)
            {
                if (r % RowSize == 0) GUILayout.BeginHorizontal();
                if (GUILayout.Button(stressPick[r] ? $"[{roles[r]}]" : roles[r].ToString(), buttonStyle)) stressPick[r] = !stressPick[r];
                if (stressPick[r]) picked++;
                if (r % RowSize == RowSize - 1 || r == roles.Length - 1) GUILayout.EndHorizontal();
            }
            GUI.enabled = picked > 0;
            if (GUILayout.Button($"Hire 100 mixed ({picked} roles)", buttonStyle))
            {
                for (int i = 0, r = 0; i < 100; r = (r + 1) % roles.Length)
                {
                    if (!stressPick[r]) continue;
                    staff.Spawn(roles[r]);
                    i++;
                }
            }
            GUI.enabled = true;
        }

        /// <summary>알바 확인 (디버그): 코스튬 강제 · 판단 간격 A/B · 앞 12명 상태.</summary>
        void DrawStaff()
        {
            var staff = staffService;
            if (staff == null) return;

            Header($"Staff ({staff.Workers.Count})");
            // 켜면 위 생성 · 고용 탭 새 후보가 모두 코스튬 (이미 뽑힌 후보는 [새로고침] 후)
            if (GUILayout.Button(StaffRules.ForceCostume ? "[Costume 100%]" : "Costume 100%", buttonStyle)) StaffRules.ForceCostume = !StaffRules.ForceCostume;
            // 성능 A/B (2026-11-26): 판단 간격 4배 — 실기기에서 알바 비용의 대부분이 일감 찾기임을 확인한 토글 (애니 · 그림자 · 해상도 토글은 효과 없어 지움)
            var thinkBudget = APC.Core.DebugServices.Get<APC.Staff.StaffThinkBudget>(); // R9-4: 옛 정적
            var slowThink = thinkBudget != null && thinkBudget.ThinkScale > 1f;
            if (GUILayout.Button(slowThink ? "[Think x4]" : "Think x4", buttonStyle) && thinkBudget != null) thinkBudget.ThinkScale = slowThink ? 1f : 4f;
            if (GUILayout.Button($"Move: {APC.Staff.StaffNav.Mode}", buttonStyle)) APC.Staff.StaffNav.Mode = (APC.Staff.StaffNav.MoveMode)(((int)APC.Staff.StaffNav.Mode + 1) % 3); // 이동 방식 비교 (다음 길 요청부터)
            if (GUILayout.Button(APC.Visuals.BoneSkin.Enabled ? "[Anim: baked]" : "Anim: Animator", buttonStyle)) // 본 베이킹 비교 (지금 모습만 — 역원 · 조 대원은 그대로)
            {
                APC.Visuals.BoneSkin.Enabled = !APC.Visuals.BoneSkin.Enabled;
                foreach (var worker in staff.Workers) worker.DebugRewear();
            }
            if (GUILayout.Button("Bench 100 workers (30min)", buttonStyle)) StaffMoveBench.Run(); // 최종 형태로 바꾸고 재며, 이번 실행은 저장 안 함
            // 100명이면 줄마다 문자열 → OnGUI GC가 측정을 흐린다: 앞 12명만
            const int ListMax = 12;
            for (var i = 0; i < staff.Workers.Count && i < ListMax; i++)
            {
                var worker = staff.Workers[i];
                var stats = worker.Stats;
                GUILayout.Label($"{worker.name}  spd{stats.moveSpeed} cap{stats.carry}  {worker.State}  {worker.Stack.Count.CurrentValue}/{worker.Stack.Capacity.CurrentValue}", labelStyle);
            }
            if (staff.Workers.Count > ListMax) GUILayout.Label($"... +{staff.Workers.Count - ListMax}", labelStyle);
        }

        const int RowSize = 3;
        static readonly StaffRole[] StressRoles = { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick };
        static readonly StaffRole[] CenterRoles = { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick, StaffRole.Repair, StaffRole.Wrap }; // 새 물류센터
        readonly bool[] stressPick = { true, true, true, true, true, true }; // 위 두 목록 중 긴 것과 같은 길이. 하차 · 분류 · 보관 · 상차 (지게차 직무 삭제 M50-1) · 수리 · 랩핑

        /// <summary>파트 테스트: 일차 · 남은 시간 · 밀린 공과금, 파트 즉시 종료 (새벽이면 영수증). 새 물류센터는 하루 넘기기 — 메뉴를 닫을 때.</summary>
        void DrawPart()
        {
            var parts = partService;
            if (parts == null) return;

            Header(parts.Partless ? "하루" : "Part");
            GUILayout.Label($"Day {parts.Day}  Part {parts.Part.CurrentValue}   {parts.Remaining.CurrentValue:0}s   밀림 {parts.Arrears:N0}{(parts.Bankrupt ? "  파산" : "")}", labelStyle);
            GUI.enabled = parts.IsRunning;
            if (parts.Partless)
            {
                if (GUILayout.Button(dayPending ? "[하루 넘기기 — 메뉴를 닫으면]" : "하루 넘기기", buttonStyle)) dayPending = !dayPending;
            }
            else if (GUILayout.Button("End Part", buttonStyle)) parts.EndPart();
            GUI.enabled = true;
        }

        /// <summary>부지 (디버그): 시작 순서 건너뛰기 · 제자리 복귀.</summary>
        void DrawSite()
        {
            var grid = siteGrid;
            if (grid == null) return;
            Header("Site");
            var start = DebugServices.Get<StartSequence>(); // 시작 순서 (옛 GDD 9.6)
            if (start != null && start.Running && GUILayout.Button("Skip start", buttonStyle)) start.Skip();
            // 임시: 고저차 모듈 사이 벽에 비비면 칸 밖으로 빠지는 문제(2026-11-19) — 가장 가까운 열린 칸 가운데로
            if (GUILayout.Button("Return to site", buttonStyle)) ReturnToSite(grid);
            if (GUILayout.Button(APC.Visuals.BlobShadow.Hidden ? "[Shadows off]" : "Shadows on", buttonStyle)) APC.Visuals.BlobShadow.SetHidden(!APC.Visuals.BlobShadow.Hidden);
            if (GUILayout.Button(APC.Visuals.OutlinePasses.Enabled ? "Outlines on" : "[Outlines off]", buttonStyle)) APC.Visuals.OutlinePasses.Enabled = !APC.Visuals.OutlinePasses.Enabled;
            // 시간대 조명 (DayLighting): 고정 시간대 · 파산 불 꺼짐 확인
            GUILayout.BeginHorizontal();
            string[] times = { "Auto", "AM", "PM", "Night" };
            for (var i = 0; i < times.Length; i++)
                if (GUILayout.Button(APC.Visuals.DayLighting.ForcePart == i ? $"[{times[i]}]" : times[i], buttonStyle)) APC.Visuals.DayLighting.ForcePart = i;
            var parts = partService;
            if (parts != null && GUILayout.Button(parts.Bankrupt ? "[Bankrupt]" : "Bankrupt", buttonStyle)) parts.SetBankrupt(!parts.Bankrupt);
            GUILayout.EndHorizontal();
        }

        /// <summary>모듈 해금 (치트). 해금 레벨이 낮은 잠긴 모듈부터 연다.</summary>
        void DrawUnlock(GameManager gm)
        {
            var grid = siteGrid;
            if (grid == null) return;

            string next = null;
            var nextLevel = int.MaxValue;
            foreach (var placement in gm.Database.Site.Modules)
            {
                // 묶인 배치는 대표와 같이 열리므로 따로 고르지 않는다
                if (placement.IsLinked || grid.IsUnlocked(placement.id) || placement.unlockLevel >= nextLevel) continue;
                next = placement.id;
                nextLevel = placement.unlockLevel;
            }

            Header("Unlock");
            var expansion = siteExpansion; // 장 확장 (M28-1)
            if (expansion != null)
            {
                GUI.enabled = !expansion.IsMaxStage;
                if (GUILayout.Button(expansion.IsMaxStage ? $"Stage {expansion.Stage.CurrentValue} (max)" : $"Expand → stage {expansion.Stage.CurrentValue + 1}", buttonStyle)) expansion.Expand();
                GUI.enabled = true;
            }
            GUI.enabled = next != null;
            if (GUILayout.Button(next != null ? $"Unlock {next} (Lv.{nextLevel})" : "All unlocked", buttonStyle)) grid.Unlock(next);
            GUI.enabled = true;
        }

        /// <summary>
        /// [최종 형태] (치트, 2026-12-03 · 배치 2026-12-12): 튜토리얼 끝 · 최대 레벨 · 플레이어 업그레이드 최대 → 마지막 장까지 넓히고 구역을 모두 지어 정해진 자리(FinalLayout)로
        /// → 오브젝트를 정해진 수(FinalObjects)만큼 동선 검사하며 놓기(ObjectPlacer.DebugFill, 벽 오브젝트는 벽에) → 열림 안내 모두 끝낸 것으로 → 알바 파트마다 20명(HireFinalCrew) → 다음 프레임 선반 단계 최대. 돈은 그대로.
        /// </summary>
        internal IEnumerator FinalForm(GameManager gm) => BuildFinal(gm, true);

        /// <summary>train = 새 물류센터에 기차도 (끄면 구간 13의 시작).</summary>
        IEnumerator BuildFinal(GameManager gm, bool train)
        {
            var tutorial = tutorialGuide;
            if (tutorial != null) tutorial.Stop(); // 아직 안 놓은 사장실도 여기서 생긴다
            var level = levelProgress;
            while (!level.IsMax) level.LevelUpNow(siteExpansion);
            var player = gm.Database.Player;
            playerUpgrades.Restore(player.CarrySteps.Length, player.SpeedSteps.Length);
            playerUpgrades.RestoreTrucks(new[] { player.OutboundTruckMax[player.OutboundTruckMax.Length - 1], 18 }, new[] { player.TruckSteps.Length, 4 }); // 하차 18 = 엑셀 Lv.15 하차 트럭 최대 // 상차 트럭 최대 대수 · 단계 (M56-5)

            var grid = siteGrid;
            var expansion = siteExpansion;
            if (grid == null || expansion == null) yield break;
            while (!expansion.IsMaxStage) expansion.Expand();
            if (fullMap != null)
            {
                yield return FullMapFinalForm.Create().Build(train); // 자리 · 알바 규칙이 달라 따로 (M59, 전체 맵 씬만)
                RaiseShelves(gm);
                yield break;
            }
            foreach (var zone in expansion.Catalog)
            {
                if (!grid.IsUnlocked(zone.id)) grid.Unlock(zone.id);
            }
            ArrangeFinal(gm, grid);
            foreach (var entry in grid.Entries) if (entry.instance != null) DG.Tweening.ShortcutExtensions.DOKill(entry.instance.transform, true); // 구역 팝 · 이동 연출 중에 놓으면 자리가 틀어진다 (M58)
            if (tutorial != null) tutorial.SkipGuides();

            // M56-14: 엑셀 `배치 좌표` Lv.15 자리 그대로(FinalFormLayout) — 벽(하차 · 상차) 먼저 → 하차 옆 분류 작업대 · 벨트(M54) → 선반 · 쉼.
            // 그 자리에 못 놓은 것(우리 모델 · 작업 자리가 엑셀과 다름)은 빈 바닥 자동 채우기로 수만 맞춘다
            var rows = new List<(string id, Vector3 center, float yaw)>();
            var want = new Dictionary<string, int>();
            foreach (var row in FinalFormLayout.Lv15.Split(';'))
            {
                var f = row.Split(',');
                float x = float.Parse(f[1]), y = float.Parse(f[2]), w = float.Parse(f[3]), d = float.Parse(f[4]);
                var def = gm.Database.Objects.Get(f[0]);
                if (def == null) continue;
                if (def.mount == APC.Data.WallMount.Left) w = def.body.x; // 엑셀 하차장은 옛 4m — 지금 12m (M58), 벽(왼쪽 변)은 그대로
                var yaw = def.mount == APC.Data.WallMount.Right ? 180f : def.mount == APC.Data.WallMount.Left ? 0f
                    : Mathf.Abs(def.body.x - w) < 0.01f ? 0f : 90f;
                rows.Add((f[0], new Vector3(6f + x + w * 0.5f, 0f, 6f - y - d * 0.5f), yaw)); // 부지 왼쪽 위 = 월드 (6, 6)
                want[f[0]] = (want.TryGetValue(f[0], out var n) ? n : 0) + 1;
            }
            foreach (var (id, count) in FinalObjects) want[id] = count;
            var placed = 0;
            foreach (var r in rows)
            {
                if (gm.Database.Objects.Get(r.id).mount != APC.Data.WallMount.None && objectPlacer.DebugPlaceAt(r.id, r.center, r.yaw) != null) placed++;
            }
            var linked = PlaceSortStations();
            placed += linked.stations;
            foreach (var r in rows)
            {
                if (gm.Database.Objects.Get(r.id).mount == APC.Data.WallMount.None && objectPlacer.DebugPlaceAt(r.id, r.center, r.yaw) != null) placed++;
            }
            var exact = placed;
            var ids = new List<string>(want.Keys);
            placed += objectPlacer.DebugFill(ids, ids.ConvertAll(id => want[id]));
            var staff = staffService;
            if (staff != null) HireFinalCrew(staff, expansion.Forklifts);
            grid.NotifyMoved(); // 벽 · 배경 · 알바 길찾기 다시 (세이브 불러오기와 같음)

            yield return null; // 새 선반은 Start에서 1단계 용량으로 잡힌다
            var (shelves, maxStage) = RaiseShelves(gm);
            GameLog.Info($"[DebugMenu] 최종 형태: Lv.{level.Level.CurrentValue} · {expansion.Stage.CurrentValue}장 · 오브젝트 {placed}개 놓음(엑셀 자리 {exact}) · 분류 작업대 {linked.stations}개(벨트 {linked.belts}줄) · 선반 {shelves}개 {maxStage}단계 · 지게차 {expansion.Forklifts}대 · 알바 {(staff != null ? staff.Workers.Count : 0)}명 · D 열림 {APC.Logistics.Warehouse.LargeOpen(warehouse)}");
        }

        /// <summary>놓인 선반을 모두 최대 단계로. 새 선반은 Start에서 1단계로 잡히므로 놓은 다음 프레임에 부른다.</summary>
        (int shelves, int stage) RaiseShelves(GameManager gm)
        {
            var maxStage = gm.Database.Economy.ShelfStageCosts.Length + 1;
            var shelves = FindObjectsByType<APC.Logistics.Shelf>(FindObjectsSortMode.None);
            foreach (var shelf in shelves)
            {
                while (shelf.Stage < maxStage) warehouse.RaiseShelfStage(shelf);
            }
            return (shelves.Length, maxStage);
        }

        // [최종 형태] 엑셀 자리 표(FinalFormLayout)에 없는 것 — 지게차 4 `임시`, 분류 작업대 9 = 엑셀 Lv.15 수(하차 팔레트 옆, PlaceSortStations)
        static readonly (string id, int count)[] FinalObjects =
        {
            ("Forklift", 4), (APC.Staff.StaffService.SortStationId, 9),
        };

        // 하차 팔레트 중심 → 분류 작업대(10 × 10m) 중심 거리 = 팔레트 존 반 2.5 + 벨트 곧은 끝 1.5 + 작업대 반 5
        const float SortStationDistance = 9f;
        const float SortStationShare = 5f; // 팔레트와 작업대의 벽 방향 거리가 이만큼 안이면 새로 놓지 않고 그 작업대에 이음
        static readonly float[] Shifts = { 0f, -1f, 1f, -2f, 2f, -3f, 3f, -4f, 4f, -5f, 5f };

        /// <summary>
        /// M54: 하차 팔레트를 위에서부터 — 가까운 분류 작업대(벽 방향 5m 안)가 있으면 그 보관함에 벨트를 잇고, 없으면 바깥(입구 반대)으로 새 작업대를 놓고 잇는다.
        /// 작업대는 보관함 −x(왼쪽 틈)가 팔레트를 보게 돌리고, 열린 바닥 밖 · 다른 작업대 존과 겹치면 벽 따라 옮겨 본다. 다른 작업대를 가로지르는 벨트가 안 생기게 팔레트 2개에 1개.
        /// </summary>
        (int stations, int belts) PlaceSortStations()
        {
            var pallets = new List<APC.Logistics.SharedStorage>();
            foreach (var storage in sharedStorages)
            {
                if (storage.Kind == APC.Logistics.StorageKind.Pallet && storage.isActiveAndEnabled) pallets.Add(storage);
            }
            pallets.Sort((a, b) => b.Center.z.CompareTo(a.Center.z));
            var max = 0;
            foreach (var (id, count) in FinalObjects)
            {
                if (id == APC.Staff.StaffService.SortStationId) max = count;
            }
            var placer = DebugServices.Get<APC.UI.BeltPlacer>();
            var buffers = new List<APC.Logistics.SharedStorage>();
            var belts = 0;
            foreach (var pallet in pallets)
            {
                var p = pallet.transform;
                APC.Logistics.SharedStorage target = null;
                foreach (var buffer in buffers)
                {
                    if (Mathf.Abs(Vector3.Dot(buffer.transform.position - pallet.Center, p.forward)) <= SortStationShare && APC.Logistics.ConveyorBelt.CanTakeBelt(conveyorBelts, buffer)) target = buffer;
                }
                if (target == null && buffers.Count < max) target = PlaceSortStation(pallet);
                if (target == null) continue;
                if (!buffers.Contains(target)) buffers.Add(target);
                if (placer != null && placer.DebugConnect(pallet, target)) belts++;
            }
            return (buffers.Count, belts);
        }

        APC.Logistics.SharedStorage PlaceSortStation(APC.Logistics.SharedStorage pallet)
        {
            var outward = pallet.transform.right; // 하차 팔레트 −x = 벽(입구)
            var yaw = Quaternion.LookRotation(outward).eulerAngles.y - 90f; // 작업대 −x = 팔레트 쪽
            foreach (var shift in Shifts)
            {
                var station = objectPlacer.DebugPlaceAt(APC.Staff.StaffService.SortStationId, pallet.Center + outward * SortStationDistance + pallet.transform.forward * shift, yaw);
                if (station == null) continue;
                foreach (var storage in station.GetComponentsInChildren<APC.Logistics.SharedStorage>(true))
                {
                    if (storage.Kind == APC.Logistics.StorageKind.Scan) return storage;
                }
            }
            return null;
        }

        // [최종 형태] 구역 자리 (5 × 5, 맨 위 = 행 1, M52-4 오른쪽 · 아래로 넓어짐) — 맨 위 줄 = 3 × 1 사무실(고정, 안 옮김) · 휴게실 2, 왼쪽 벽 상차 · 오른쪽 벽 하차 (M46-2) · 가운데 보관과 분류. "" = 빈 공간(가운데 통로)
        static readonly string[,] FinalLayout =
        {
            { "BossRoom", "BossRoom", "BossRoom", "", "" }, // 휴게실 모듈 삭제 (M53-3)
            { "", "", "", "", "" }, // 분류 모듈 삭제 (M54-1 — 분류 작업대 오브젝트)
            { "", "", "", "", "" },
            { "", "", "", "", "" },
            { "", "", "", "", "" }, // 보관 · 지게차 구역 모듈 삭제 (M53-4), 하차 · 상차 모듈 삭제 (M53-7 · 8 — 왼쪽 · 오른쪽 벽 오브젝트)
        };

        Vector2Int FinalCell(int row, int col) => new(col + 1, row + 1);

        /// <summary>지은 구역을 FinalLayout 자리로 옮긴다 (남는 빈 공간 타일은 "" 칸으로). 벨트는 자리가 어긋나므로 먼저 전액 환불, 플레이어는 사장실 문 앞으로.</summary>
        void ArrangeFinal(GameManager gm, SiteGrid grid)
        {
            var belts = new List<APC.Logistics.ConveyorBelt>();
            var junctions = new List<APC.Logistics.BeltJunction>();
            APC.Logistics.ConveyorBelt.CollectRemoval(conveyorBelts, beltJunctions, new List<APC.Logistics.ConveyorBelt>(conveyorBelts), belts, junctions);
            wallet.Add(APC.Logistics.ConveyorBelt.Remove(belts, junctions, 1f));

            var modules = new Dictionary<string, SiteModule>();
            var empties = new Queue<SiteModule>();
            foreach (var entry in grid.Entries)
            {
                if (entry.instance == null || !entry.instance.gameObject.activeSelf) continue;
                if (entry.instance.Kind == SiteModule.ModuleKind.Empty) empties.Enqueue(entry.instance);
                else modules[entry.id] = entry.instance;
            }
            var arrangement = new Dictionary<SiteModule, (Vector2Int cell, int yaw)>();
            for (var row = 0; row < FinalLayout.GetLength(0); row++)
            for (var col = 0; col < FinalLayout.GetLength(1); col++)
            {
                var id = FinalLayout[row, col];
                var cell = FinalCell(row, col);
                if (modules.TryGetValue(id, out var module))
                {
                    if (module.Size != Vector2Int.one) continue; // 3 × 1 사무실은 고정 (M52-3)
                    arrangement[module] = (cell, id.StartsWith("In") ? 180 : 0); // 하차는 오른쪽 바깥, 방 문은 아래(회전 0)
                }
                else if (empties.Count > 0) arrangement[empties.Dequeue()] = (cell, 0);
                else GameLog.Warn($"[DebugMenu] 최종 형태: '{id}' 구역이 없습니다.");
            }
            grid.ApplyArrangement(arrangement);
            MovePlayer(grid.CellCenter(FinalCell(1, 1))); // 사무실 문 앞
        }

        const int CrewPerPart = 20; // 40은 S20에서 너무 무겁다 (2026-12-03)
        // 파트마다 직무 인원 `임시` — 하차 4곳 · 분류 작업대 · 상차 4곳 기준. 남는 인원(20 − 지게차 − 이 합)은 운반(분류)
        static readonly (StaffRole role, int count)[] CrewPerRole = { (StaffRole.Unload, 4), (StaffRole.Scan, 3), (StaffRole.Pick, 4) };

        /// <summary>
        /// [최종 형태] 알바: 지금 알바를 모두 내보내고 파트(교대)마다 20명. 지게차 알바는 지게차 대수만큼 세 파트 모두 근무
        /// (지게차 알바 수 ≤ 지게차 대수 — 파트를 안 가림), 나머지는 그 파트만 근무. 고용금 · 최대 인원 없음 (StaffService.Spawn).
        /// </summary>
        void HireFinalCrew(APC.Staff.StaffService staff, int forklifts)
        {
            foreach (var worker in new List<APC.Staff.StaffWorker>(staff.Workers)) staff.Fire(worker);
            const int parts = APC.Economy.PartService.PartsPerDay;
            APC.Staff.StaffWorker Hire(StaffRole role, int shifts)
            {
                var worker = staff.Spawn(role);
                if (worker == null) return null;
                for (var p = 1; p <= parts; p++) staff.SetShift(worker, p, (shifts & (1 << (p - 1))) != 0);
                return worker;
            }
            for (var i = 0; i < forklifts; i++) // 열쇠 받은 보관 알바 (M50-1, 옛 지게차 직무)
            {
                var keyed = Hire(StaffRole.Sort, (1 << parts) - 1);
                if (keyed != null) staff.GiveKeyAllParts(keyed);
            }
            for (var part = 1; part <= parts; part++)
            {
                var sort = CrewPerPart - forklifts;
                foreach (var (role, count) in CrewPerRole)
                {
                    for (var i = 0; i < count; i++) Hire(role, 1 << (part - 1));
                    sort -= count;
                }
                for (var i = 0; i < sort; i++) Hire(StaffRole.Sort, 1 << (part - 1));
            }
        }

        /// <summary>플레이어를 가장 가까운 열린 칸 가운데로 순간이동 (CharacterController는 잠깐 꺼야 위치가 안 되돌아감).</summary>
        void ReturnToSite(SiteGrid grid)
        {
            var mover = playerMover; // R2-5
            if (mover == null || grid.OpenedCells.Count == 0) return;
            var player = mover.transform;
            var best = Vector3.zero;
            var bestDistance = float.MaxValue;
            foreach (var cell in grid.OpenedCells)
            {
                var center = grid.CellCenter(cell);
                var distance = (center - player.position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = center;
            }
            MovePlayer(best);
        }

        void MovePlayer(Vector3 point)
        {
            var mover = playerMover; // R2-5
            if (mover == null) return;
            var controller = mover.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            mover.transform.position = point + Vector3.up * 0.1f;
            if (controller != null) controller.enabled = true;
        }

        void Header(string text)
        {
            GUILayout.Space(10f);
            GUILayout.Label(text, headerStyle);
        }

        void EnsureStyles()
        {
            if (labelStyle != null) return;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 24 };
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 26, fixedHeight = 56f };
        }
    }
}

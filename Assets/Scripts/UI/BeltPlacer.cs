using System.Collections.Generic;
using APC.Cameras;
using APC.Controls;
using APC.Core;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 컨베이어 벨트 설치 상태 (GDD 7.10, M18-3). B책상 `벨트` 탭 [설치]로 들어온다.
    /// 게임 멈춤 + 카메라 위에서 내려다보기 · 열린 칸(옅게) · 시설 · 벨트 · 존 자리(붉게) → Start 존 누르기(파랑) → 가로 · 세로로 0.5m씩 늘인 미리보기를
    /// 눌러 꺾임 점 → End 존 위에 오면 축에 맞춘 연결 구간을 자동으로 붙여 초록 → [저장] = 길이(m, 올림) × beltCostPerMeter 지불 · 벨트 생성.
    /// M20-4: 격자 없음 · 시설 바로 옆 허용 · 다른 벨트와 교차 금지 · 저장 때 벨트 자리 사람 밀어내기.
    /// Start · End 끝은 존 중심을 지나는 가로 · 세로 축 위에서 존 변에 붙는다 (Start는 첫 구간이 존 중심에서 나가므로 저절로, End는 가까운 변으로 꺾임 자동 추가).
    /// 끌어 그리기 (M50-11, 2026-12-15): 시작 자리(하차 팔레트 · 깔린 벨트)나 그리던 끝을 잡고 끌면 지나간 1m 칸을 그대로 따라 깔린다(`Trace`, 되돌아오면 지워짐, 막힌 곳은 `TryRoute`로 돌아감), 떼면 거기까지 고정 · End 위면 완성.
    /// 끄는 동안 화면 가장자리에 닿으면 화면이 따라간다. 다른 바닥을 끌면 화면 이동, 짧게 누르면 그 자리까지 잇기. 손가락 · 마우스 같음. PC: 이동 = 미리보기, 휠 = 줌. 모바일: 두 손가락 = 이동 · 줌.
    /// [나가기](옛 [취소]) = 저장 안 한 것 버리고 나감, [저장]해도 설치 화면은 남는다 (M20-5).
    /// [게이트] 모드 (M28-4): 벨트 칸을 누르면 게이트 설치 · 게이트를 누르면 철거. 옛 [테이블](벨트 옆 스캔 구역)은 M32-2에서 삭제.
    /// M40-2 (GDD 7.10a): 하차 팔레트에서 시작한 줄을 깔린 벨트 위에서 끝내면 합류, 깔린 벨트 위에서 시작해 분류 테이블로 끝내면 분리 —
    /// [저장] 때 그 자리에 지점(`BeltJunction`)을 만들고 깔린 구간을 둘로 자른다(`ConveyorBelt.SplitAt`). 벨트 철거는 [철거] 모드로 옮김.
    /// </summary>
    public sealed class BeltPlacer : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.BeltJunction> beltJunctions; // R3-1
        [Inject] APC.Core.Registry<APC.Interaction.Interactor> interactors; // R3-1
        [Inject] APC.UI.LevelUpBanner levelUpBanner; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] Core.GameSave save; // R2-5
        [SerializeField, Tooltip("저장 · 취소 · 안내 · 비용 묶음 (꺼진 채)")] GameObject ui;
        [SerializeField] Button saveButton;
        [SerializeField] Button cancelButton;
        [SerializeField, Tooltip("선택 취소: 마지막 끌기 → … → Start 순으로 하나씩 되돌림")] Button undoButton;
        [SerializeField, Tooltip("설치 상태 동안 숨길 HUD (카메라 버튼)")] GameObject[] hideWhileActive;

        [Header("철거 확인 (M18-4)")]
        [SerializeField] GameObject removePanel;
        [SerializeField] TMP_Text removeLabel;
        [SerializeField] Button removeConfirmButton;
        [SerializeField] Button removeCancelButton;
        [SerializeField, Min(0.1f), Tooltip("누른 곳에서 벨트 경로까지 이 거리(m) 안이면 그 벨트를 고름")] float pickDistance = 1f;
        [SerializeField, Tooltip("미리보기 끝 옆 비용 숫자")] TMP_Text costLabel;
        [SerializeField, Tooltip("위쪽 안내 한 줄")] TMP_Text hintLabel;
        [SerializeField, Min(0.05f)] float cameraDuration = 0.5f;
        [SerializeField, Min(1f), Tooltip("누른 채 이만큼(px) 움직이면 화면 이동 (PC)")] float dragThreshold = 12f;
        [SerializeField, Tooltip("비용 숫자 위치 = 미리보기 끝 화면 위치 + 이만큼 (px)")] Vector2 costOffset = new(70f, 40f);

        [Header("모드")]
        [SerializeField, Tooltip("벨트 설치 모드")] Button beltModeButton;
        [SerializeField, Tooltip("게이트 모드 (M28-4, 옛 스캔 구역 버튼)"), UnityEngine.Serialization.FormerlySerializedAs("scanModeButton")] Button gateModeButton;
        [SerializeField, Tooltip("철거 모드 (M40-2): 벨트 누르기 = 철거 확인 — 벨트 모드에서 벨트 누르기는 분리 시작")] Button removeModeButton;

        [Header("색")]
        [SerializeField] Color gridColor = new(1f, 1f, 1f, 0.3f);
        [SerializeField] Color blockedColor = new(1f, 0.15f, 0.15f, 0.55f);
        [SerializeField] Color startColor = new(0.2f, 0.5f, 1f, 0.65f);
        [SerializeField] Color endColor = new(0.2f, 0.9f, 0.3f, 0.65f);
        [SerializeField] Color previewColor = new(0.35f, 0.65f, 1f, 0.55f);
        [SerializeField] Color noMoneyColor = new(1f, 0.2f, 0.2f, 0.65f);

        const float OverlayHeight = 0.04f;
        const float PathHeight = 0.08f;


        public bool IsActive { get; private set; }

        readonly HashSet<Vector2Int> openCells = new();  // 열린 모듈 칸 (SiteGrid 칸)
        readonly List<bool> hiddenWasActive = new();
        readonly List<Rect> facilityRects = new();       // 시설 · 깔린 벨트 자리 (x = 월드 x, y = 월드 z)
        readonly List<Vector3> points = new(); // 확정한 점. 0 = Start 존 중심
        readonly Stack<int> undoCounts = new(); // 끌기(누르기) 한 번마다 그 전 점 수 — 선택 취소가 통째로 되돌린다
        readonly List<Vector3> path = new();   // 지금 보이는 경로 (Start 변에서 시작, 미리보기 · 연결 구간 포함)
        readonly List<Vector3> samples = new();
        readonly List<Rect> blockRects = new();
        const float EndStraight = 1f;               // 존에 붙는 끝 곧은 길이 m (M40-9 `임시`, 타일 1칸)
        Bounds siteArea;
        readonly List<Vector3> tail = new();
        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();

        CameraRig rig;
        Camera cam;
        GameObject root;
        Mesh previewMesh;
        Mesh gridMesh;
        Material material;

        InteractionZone startZone;
        IBeltStart start;
        InteractionZone hoverZone;  // Start 고르기 전: 누르면 Start가 될 존
        Exit? hoverExit;            // Start 고르기 전: 누르면 시작할 하차 팔레트 출구 (M54-4)
        Exit? startExit;            // 시작한 출구 — 첫 점이 이미 존 변 (TrimStart 안 함), 앞 곧은 1칸은 지우지 않음
        bool fromExit => startExit != null;
        InteractionZone endZone;    // End가 될 (또는 된) 존
        IBeltEnd end;
        bool pathValid;
        bool done;
        Vector3 lastGround;        // 마지막 포인터 바닥 위치 (누른 벨트 찾기)
        ConveyorBelt selected;     // 철거 확인 중인 벨트

        Vector2 pressPosition;
        bool pressOverUi;
        bool dragging;
        bool multiTouch;
        bool drawing;         // 벨트를 끌어 그리는 중 (M50-11) — 아니면 끌기 = 화면 이동
        int strokeKeep;       // 이번 끌기 전의 점 수 — 끌기가 만든 점은 이 뒤만

        bool gateMode; // [게이트] 모드 (M28-4)
        bool removeMode; // [철거] 모드 (M40-2)

        /// <summary>깔린 벨트에 붙는 자리 (M40-2, GDD 7.10a): 이미 있는 지점, 또는 깔린 구간 위 한 점(저장 때 새 지점으로 자름).</summary>
        struct Tap
        {
            public BeltJunction Junction;
            public ConveyorBelt Belt;
            public float Along;
            public Vector3 Point;
        }

        Tap? startTap;  // 분리: 깔린 벨트 위에서 시작
        Tap? endTap;    // 합류: 깔린 벨트 위에서 끝남
        Tap? hoverTap;  // 시작 전: 누르면 분리 시작이 될 자리
        string drawHint;

        bool Started => start != null || startTap != null;

        Data.LogisticsConfig Config => database.Logistics;

        void Awake()
        {
            saveButton.onClick.AddListener(Save);
            cancelButton.onClick.AddListener(Finish);
            undoButton.onClick.AddListener(Undo);
            removeConfirmButton.onClick.AddListener(ConfirmRemove);
            removeCancelButton.onClick.AddListener(CloseRemove);
            beltModeButton.onClick.AddListener(() => SetMode(false));
            gateModeButton.onClick.AddListener(() => SetMode(true));
            if (removeModeButton != null) removeModeButton.onClick.AddListener(() => SetMode(false, true));
            removePanel.SetActive(false);
            ui.SetActive(false);
        }

        /// <summary>설치 상태 시작 (B책상 `벨트` 탭 [설치]).</summary>
        public void Begin()
        {
            if (IsActive || siteGrid == null || Camera.main == null) return;
            cam = Camera.main;
            rig = cam.GetComponent<CameraRig>();
            if (rig == null) return;
            IsActive = true;
            gameManager.OpenPopup(); // 게임 멈춤 + 이동 · 상호작용 막음
            var banner = levelUpBanner; // R2-5: 옛 FindFirstObjectByType
            if (banner != null) banner.Dismiss(); // 레벨업 배너는 게임 시간 연출 → 멈추면 화면에 남음
            hiddenWasActive.Clear();
            foreach (var go in hideWhileActive)
            {
                hiddenWasActive.Add(go.activeSelf);
                go.SetActive(false);
            }

            ResetDrawing();
            CollectArea(out var area);
            siteArea = area;
            root = new GameObject("BeltPlacer");
            material = new Material(Config.BeltOverlayMaterial);
            BuildGrid();
            var preview = NewMeshObject("Preview");
            previewMesh = preview.mesh = new Mesh();
            previewMesh.MarkDynamic();

            rig.BeginTopDown(area, cameraDuration);
            ui.SetActive(true);
            SetMode(false);
        }

        /// <summary>[벨트 설치] · [게이트] · [철거] 모드. 바꾸면 그리던 벨트 · 선택은 지운다.</summary>
        void SetMode(bool gate, bool remove = false)
        {
            gateMode = gate;
            removeMode = remove;
            ResetDrawing();
            CloseRemove();
            Hint(gateMode ? $"벨트 칸을 누르면 게이트 ₩{Config.BeltGateCost:N0} (플레이어만 지나감) · 게이트를 누르면 철거"
                : removeMode ? "철거할 벨트를 누르세요"
                : StartHint);
        }

        const string StartHint = "하차 팔레트에서 끌어 벨트를 그리세요 · 깔린 벨트에서 끌면 나눔(분리)";

        /// <summary>[나가기]: 저장 안 한 그리던 벨트는 버리고 게임으로 (M20-5).</summary>
        void Finish()
        {
            if (!IsActive) return;
            IsActive = false;
            EndStroke();
            CloseRemove();
            ui.SetActive(false);
            if (root != null) Destroy(root);
            if (material != null) Destroy(material);
            if (previewMesh != null) Destroy(previewMesh);
            if (gridMesh != null) Destroy(gridMesh);
            gridMesh = null;
            for (var i = 0; i < hideWhileActive.Length; i++) hideWhileActive[i].SetActive(hiddenWasActive[i]);
            rig.EndTopDown();
            gameManager.ClosePopup();
        }

        /// <summary>[저장] = 그린 벨트 설치, 설치 화면은 그대로 (M20-5). 게이트는 누를 때 바로 설치.</summary>
        void Save()
        {
            if (gateMode || removeMode || !done) return;
            var cost = Cost;
            if (!wallet.TrySpend(cost)) return;
            var from = startTap is { } s ? MakeJunction(s) : start;
            var to = endTap is { } e ? MakeJunction(e) : end;
            ConveyorBelt.Create(from, to, path).Cost = cost - NewJunctions * Config.BeltJunctionCost;
            PushPeopleOff(path);
            ResetDrawing();
            CollectArea(out siteArea); // 새 벨트가 막는 자리 · 교차 금지에 들어감
            BuildGrid();
            Hint("저장했어요 · 이어서 설치하거나 [나가기]");
            GameSave.PlacementSaved(save, "belt");
        }

        /// <summary>
        /// [최종 형태] (M54): from 하차 팔레트의 출구(to에 가까운 것부터)에서 to 보관함까지 벨트 1줄 — 설치 화면의 그리기 · 길 찾기를 그대로 쓰고 값은 돌려준다.
        /// to에 벨트가 이미 있으면 그 벨트에 합류(7.10a) — 작업대 여러 면으로 벨트를 넣으면 작업대 안이 벨트에 둘러싸여 알바가 못 들어간다.
        /// </summary>
        public bool DebugConnect(SharedStorage from, SharedStorage to)
        {
            var opened = !IsActive;
            if (opened) Begin();
            if (!IsActive) return false;
            CollectExits();
            var candidates = exits.FindAll(e => ReferenceEquals(AsStart(e.Zone), from));
            var targets = new List<Vector3>();
            foreach (var belt in conveyorBelts)
            {
                if (!ReferenceEquals(belt.End, to)) continue;
                for (var i = 1; i < belt.Points.Count; i++) // 합류 자리 = 깔린 벨트 1m마다 (시작 · 끝 2m는 빼고)
                {
                    var a = belt.Points[i - 1];
                    var b = belt.Points[i];
                    for (var t = 0f; t <= Vector3.Distance(a, b); t += 1f) targets.Add(Vector3.MoveTowards(a, b, t));
                }
                var first = belt.Points[0];
                var last = belt.Points[^1];
                targets.RemoveAll(p => Vector3.Distance(p, first) < 2f || Vector3.Distance(p, last) < 2f);
            }
            if (targets.Count == 0) targets.Add(to.transform.position);
            var home = from.transform.position;
            targets.Sort((a, b) => (a - home).sqrMagnitude.CompareTo((b - home).sqrMagnitude));
            var aim = targets[0];
            candidates.Sort((a, b) => (a.Edge - aim).sqrMagnitude.CompareTo((b.Edge - aim).sqrMagnitude));
            var linked = false;
            foreach (var target in targets)
            {
                foreach (var exit in candidates)
                {
                    ResetDrawing();
                    hoverExit = exit;
                    hoverZone = exit.Zone;
                    Click();
                    UpdatePreview(target);
                    Click();
                    if (!done) continue;
                    wallet.Add(Cost);
                    Save();
                    linked = true;
                    break;
                }
                if (linked) break;
            }
            ResetDrawing();
            if (opened) Finish();
            return linked;
        }

        int Cost => path.Count < 2 ? 0 : ConveyorBelt.CostOf(path, Config) + NewJunctions * Config.BeltJunctionCost;

        /// <summary>저장하면 새로 생길 지점 수 (깔린 구간 위에 붙는 끝마다 1, 이미 있는 지점은 0).</summary>
        int NewJunctions => (startTap is { Junction: null } ? 1 : 0) + (endTap is { Junction: null } ? 1 : 0);

        /// <summary>붙는 자리 → 지점: 이미 있으면 그것, 아니면 그 자리에 새 지점을 만들고 깔린 구간을 둘로 자른다.</summary>
        BeltJunction MakeJunction(Tap tap)
        {
            if (tap.Junction != null) return tap.Junction;
            var junction = BeltJunction.Create(tap.Point, Config);
            junction.Cost = Config.BeltJunctionCost;
            tap.Belt.SplitAt(tap.Along, junction);
            return junction;
        }

        void ResetDrawing()
        {
            points.Clear();
            undoCounts.Clear();
            path.Clear();
            startZone = hoverZone = endZone = null;
            startTap = endTap = hoverTap = null;
            hoverExit = null;
            startExit = null;
            shownReason = null;
            start = null;
            end = null;
            pathValid = done = false;
            dragging = multiTouch = pressOverUi = false;
            tail.Clear();
            routeKey = default;
            cellsKey = default;
            EndStroke();
        }

        void Update()
        {
            if (!IsActive) return;
            if (selected != null) // 철거 확인 창: 지도 입력 안 받음
            {
                Redraw();
                return;
            }
            ReadPointer(out var hover, out var click);
            if (hover.HasValue && rig.ScreenToGround(hover.Value, out var ground))
            {
                if (!gateMode && !removeMode) UpdatePreview(ground);
                else lastGround = ground;
            }
            if (click.HasValue && rig.ScreenToGround(click.Value, out var target))
            {
                if (gateMode) GateClick(target);
                else if (removeMode)
                {
                    var belt = BeltAt(target);
                    if (belt != null) SelectForRemoval(belt);
                }
                else
                {
                    UpdatePreview(target);
                    Click();
                }
                EndStroke();
            }
            Redraw();
        }

        void ReadPointer(out Vector2? hover, out Vector2? click)
        {
            hover = null;
            click = null;
            if (Touchscreen.current != null && Touch.activeTouches.Count > 0) // 터치 장치가 없으면 EnhancedTouch를 부르지 않음 (PointerInput과 같음)
            {
                var touches = Touch.activeTouches;
                var allEnding = true;
                foreach (var t in touches) allEnding &= t.phase is TouchPhase.Ended or TouchPhase.Canceled;
                if (touches.Count >= 2)
                {
                    if (drawing) CancelStroke(); // 그리다가 두 번째 손가락 = 화면 이동 · 줌
                    multiTouch = true;
                    var a = touches[0];
                    var b = touches[1];
                    var now = (a.screenPosition + b.screenPosition) * 0.5f;
                    rig.PanTopDown(now - (a.delta + b.delta) * 0.5f, now);
                    var before = Vector2.Distance(a.screenPosition - a.delta, b.screenPosition - b.delta);
                    var after = Vector2.Distance(a.screenPosition, b.screenPosition);
                    if (before > 1f && after > 1f) rig.ZoomTopDown(before / after);
                }
                else if (!multiTouch)
                {
                    var t = touches[0];
                    if (t.phase == TouchPhase.Began) PressAt(t.screenPosition);
                    else DragTo(t.screenPosition - t.delta, t.screenPosition);
                    if (t.phase == TouchPhase.Canceled) CancelStroke();
                    if (drawing) hover = t.screenPosition;
                    if (t.phase == TouchPhase.Ended && !pressOverUi && (drawing || !dragging)) click = t.screenPosition;
                }
                if (allEnding) multiTouch = false;
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null || Application.isMobilePlatform) return; // 휴대폰의 가상 마우스가 손을 뗀 뒤 미리보기를 엉뚱한 곳으로 끌지 않게
            var position = mouse.position.ReadValue();
            var button = mouse.leftButton;
            if (button.wasPressedThisFrame) PressAt(position);
            else if (button.isPressed) DragTo(position - mouse.delta.ReadValue(), position);
            if (button.wasReleasedThisFrame && !pressOverUi && (drawing || !dragging)) click = position;
            if (button.wasReleasedThisFrame && !drawing) dragging = false;
            var overUi = UiHitTest.IsOverUi(position);
            if (drawing || (!dragging && !overUi)) hover = position;
            var scroll = mouse.scroll.ReadValue().y;
            if (!overUi && !Mathf.Approximately(scroll, 0f)) rig.ZoomTopDown(scroll > 0f ? 0.9f : 1.1f);
        }

        // ── 끌어 그리기 (M50-11) ─────────────────────────────

        void PressAt(Vector2 position)
        {
            pressPosition = position;
            dragging = drawing = false;
            pressOverUi = UiHitTest.IsOverUi(position);
        }

        /// <summary>누른 채 움직임: 벨트 시작 자리나 그리던 끝을 잡았으면 그리기(가장자리면 화면이 따라감), 아니면 화면 이동.</summary>
        void DragTo(Vector2 from, Vector2 position)
        {
            if (pressOverUi) return;
            if (!dragging)
            {
                if ((position - pressPosition).magnitude <= Mathf.Max(dragThreshold, Screen.dpi * 0.08f)) return; // 약 2mm — 손가락은 눌러도 조금 흔들린다
                dragging = true;
                drawing = TryBeginStroke(pressPosition);
                from = pressPosition;
            }
            if (drawing) rig.DragEdgePan(position);
            else rig.PanTopDown(from, position);
        }

        bool TryBeginStroke(Vector2 position)
        {
            if (gateMode || removeMode || !rig.ScreenToGround(position, out var ground)) return false;
            strokeKeep = 1;
            if (!Started)
            {
                UpdatePreview(ground); // 누른 자리의 하차 팔레트 · 깔린 벨트
                if (hoverZone == null && hoverTap == null) return false;
                Click();
                return Started;
            }
            lastGround = ground;
            if (points.Count == 1 && startZone != null && startZone.Contains(ground)) return true;
            var reach = GrabRadius; // 손가락 굵기(약 9mm)만큼은 화면을 줄여도 잡힌다
            if (rig.ScreenToGround(position + Vector2.right * (Screen.dpi * 0.35f), out var side)) reach = Mathf.Max(reach, Vector3.Distance(ground, side));
            var toTip = points[^1] - ground;
            toTip.y = 0f;
            if (toTip.magnitude > reach) return false;
            if (done) // 이어진 뒤에도 끝을 다시 잡으면 되돌려 끌 수 있다 (2026-12-16 사용자)
            {
                done = false;
                Hint(drawHint);
                ShowPoints();
            }
            strokeKeep = points.Count;
            return true;
        }

        const float GrabRadius = 1.5f; // 그리던 끝을 잡는 거리 (m) `임시`

        void EndStroke()
        {
            drawing = dragging = false;
            if (rig != null) rig.EndDragPan();
        }

        /// <summary>끌던 미리보기는 버리고 고정한 점까지만 남긴다.</summary>
        void CancelStroke()
        {
            if (drawing && points.Count > strokeKeep) points.RemoveRange(strokeKeep, points.Count - strokeKeep);
            EndStroke();
            ShowPoints();
        }

        void ShowPoints()
        {
            path.Clear();
            path.AddRange(points);
            tail.Clear();
            end = null;
            endZone = null;
            endTap = null;
            pathValid = false;
        }

        // ── 그리기 ───────────────────────────────────────────

        /// <summary>선택 취소: End 확정 → 마지막 끌기(누르기) → … → Start 순으로 하나씩 되돌린다.</summary>
        void Undo()
        {
            if (done)
            {
                done = false;
                Hint(drawHint);
            }
            else if (undoCounts.Count > 0)
            {
                var keep = undoCounts.Pop();
                points.RemoveRange(keep, points.Count - keep);
            }
            else if (Started) ResetDrawing();
            if (!Started) Hint(StartHint);
            ShowPoints();
        }

        void Click()
        {
            if (done) return;
            if (!Started)
            {
                if (hoverZone != null && hoverExit is { } exit)
                {
                    startZone = hoverZone;
                    start = AsStart(startZone);
                    startExit = exit;
                    points.Add(exit.Edge); // 출구 = 존 변 (M54-4, 옛: 존 가운데 1m 칸에서 첫 방향으로)
                    points.Add(exit.Edge + exit.Out * (EndStraight + Config.BeltWidth * 0.5f)); // 끝 1칸은 곧게 (M40-9)
                    drawHint = "끝을 잡고 이어 끌어 분류 테이블이나 깔린 벨트(합류) 위에서 떼세요";
                }
                else if (hoverTap != null)
                {
                    startTap = hoverTap; // 분리 (M40-2): 깔린 벨트에서 직각으로 나가 분류 테이블로
                    points.Add(hoverTap.Value.Point);
                    drawHint = "끝을 잡고 이어 끌어 분류 테이블 위에서 떼세요";
                }
                else
                {
                    if (BeltAt(lastGround) == null) Hint("여기서는 벨트를 시작할 수 없어요");
                    return; // 벨트 위 못 붙는 자리: 이유는 미리보기가 안내
                }
                hoverTap = null;
                Hint(drawHint);
                return;
            }
            if (drawing && points.Count > strokeKeep) undoCounts.Push(strokeKeep);
            if (!pathValid) return;
            if (end != null || endTap != null)
            {
                done = true;
                Hint("[저장]을 누르면 설치돼요");
                return;
            }
            if (drawing) return; // 지나간 칸은 끄는 동안 이미 들어감 (Trace)
            undoCounts.Push(points.Count);
            points.AddRange(tail);
        }

        // ── 철거 (M18-4) ─────────────────────────────────────

        /// <summary>누른 곳에서 pickDistance 안의 가장 가까운 벨트.</summary>
        ConveyorBelt BeltAt(Vector3 ground)
        {
            ConveyorBelt best = null;
            var bestDistance = pickDistance;
            foreach (var belt in conveyorBelts)
            {
                var distance = belt.DistanceTo(ground);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = belt;
            }
            return best;
        }

        readonly List<ConveyorBelt> removalBelts = new();      // 철거 묶음: 누른 구간 + 끊기는 구간 (M40-6)
        readonly List<BeltJunction> removalJunctions = new();  // 없어지거나 한 줄로 이어질 지점

        void SelectForRemoval(ConveyorBelt belt)
        {
            selected = belt;
            ConveyorBelt.CollectRemoval(conveyorBelts, beltJunctions, new[] { belt }, removalBelts, removalJunctions);
            var refund = 0;
            foreach (var b in removalBelts) refund += Mathf.FloorToInt(b.Cost * Config.BeltRefundRate); // 벨트 Cost에 게이트 값도 들어 있음 (같은 비율)
            foreach (var j in removalJunctions) refund += Mathf.FloorToInt(j.Cost * Config.BeltRefundRate);
            var extra = removalBelts.Count > 1 ? $"\n끊기는 벨트 {removalBelts.Count - 1}개도 함께" : "";
            removeLabel.text = $"이 벨트를 철거할까요?{extra}\n₩{refund:N0} 돌려받음";
            removePanel.SetActive(true);
        }

        void ConfirmRemove()
        {
            if (selected == null) return;
            ConveyorBelt.CollectRemoval(conveyorBelts, beltJunctions, new[] { selected }, removalBelts, removalJunctions); // 창을 띄운 뒤 바뀌었을 수 있음
            wallet.Add(ConveyorBelt.Remove(removalBelts, removalJunctions, Config.BeltRefundRate)); // 위 물건은 처음 하차 팔레트로 (바로 꺼져 아래 수집에서 빠짐)
            CloseRemove();
            CollectArea(out siteArea); // 철거한 벨트 자리가 다시 비었음
            BuildGrid();
            GameSave.PlacementSaved(save, "belt_remove");
        }

        void CloseRemove()
        {
            selected = null;
            if (removePanel != null) removePanel.SetActive(false);
        }

        float ClampAlong(ConveyorBelt belt, float distance)
        {
            var snapped = Mathf.Round(distance / Config.BeltSnap) * Config.BeltSnap;
            return Mathf.Clamp(snapped, Mathf.Min(1f, belt.Length * 0.5f), Mathf.Max(belt.Length - 1f, belt.Length * 0.5f)); // 양 끝(올리고 내리는 자리)은 피함
        }

        /// <summary>그 벨트 칸(반 칸 안)에 다른 게이트가 있는가 (M28-4 — 칸마다 하나).</summary>
        static bool TileTaken(ConveyorBelt belt, float distance)
        {
            foreach (var gate in belt.Gates)
            {
                if (gate != null && Mathf.Abs(gate.Distance - distance) < 0.5f) return true;
            }
            return false;
        }

        /// <summary>
        /// [게이트] 모드 누르기 (M28-4): 게이트 = 철거(벨트와 같은 비율 환불), 벨트 칸 = 그 칸에 게이트 (바로 냄 — 저장 없음).
        /// </summary>
        void GateClick(Vector3 ground)
        {
            lastGround = ground;
            foreach (var b in conveyorBelts)
            {
                foreach (var gate in b.Gates)
                {
                    if (gate == null || Vector3.Distance(new Vector3(ground.x, 0f, ground.z), new Vector3(gate.transform.position.x, 0f, gate.transform.position.z)) > 0.6f) continue;
                    var refund = Mathf.FloorToInt(Config.BeltGateCost * Config.BeltRefundRate);
                    wallet.Add(refund);
                    b.Cost = Mathf.Max(0, b.Cost - Config.BeltGateCost);
                    Destroy(gate.gameObject);
                    Hint($"게이트를 철거했어요 (₩{refund:N0} 돌려받음)");
                    GameSave.PlacementSaved(save, "gate_remove");
                    return;
                }
            }
            var belt = BeltAt(ground);
            if (belt == null) return;
            var distance = ClampAlong(belt, belt.DistanceAlong(ground));
            if (TileTaken(belt, distance))
            {
                Hint("그 칸에는 이미 게이트가 있어요");
                return;
            }
            if (!wallet.TrySpend(Config.BeltGateCost))
            {
                Hint("돈이 모자라요");
                return;
            }
            BeltGate.Create(belt, distance);
            belt.Cost += Config.BeltGateCost; // 벨트 철거 · 재배치 환불에 같이 들어감
            Hint("게이트를 설치했어요 — 플레이어만 지나갈 수 있어요");
            GameSave.PlacementSaved(save, "gate");
        }

        void UpdatePreview(Vector3 ground)
        {
            var before = lastGround;
            lastGround = ground;
            if (done) return;
            if (!Started)
            {
                // 하차 팔레트는 출구 화살표에서만 시작 (M54-4) — 팔레트 안을 누르면 안내만
                hoverExit = NearestExit(ground);
                hoverZone = hoverExit?.Zone;
                hoverTap = null;
                string why = null;
                if (hoverZone == null && ZoneAt(ground, z => AsStart(z) != null) != null) why = "하차 팔레트 둘레의 화살표에서 끌어 시작하세요";
                else if (hoverZone == null && TryTap(ground, true, out var tap, out why)) hoverTap = tap;
                Reason(hoverZone == null && hoverTap == null ? why : null, StartHint);
                return;
            }

            ShowPoints();
            if (drawing)
            {
                Trace(before, ground);
                ShowPoints();
            }

            var target = ZoneAt(ground, z => AsEnd(z) != null);
            var candidate = AsEnd(target);
            if (candidate != null && target != startZone && ConveyorBelt.CanTakeBelt(conveyorBelts, candidate)) // 분류 테이블 1줄 (M28-3) · 분류 작업대 3줄 (M54)
            {
                endZone = target;
                string bent = null;
                if (ConnectBack(() => TryConnect(target, tail, out bent)) || TryRoute(ground, target, false, tail))
                {
                    bent = null;
                    ShowTail();
                    end = candidate;
                }
                TrimStart(path);
                Reason(bent, drawHint);
                return;
            }

            // 합류 (M40-2): 하차 팔레트에서 시작한 줄의 끝을 깔린 벨트 위에 — 벨트 → 벨트는 안 됨
            string reason = null;
            var under = BeltAt(ground);
            if (drawing && under != null && under.DistanceTo(ground) > Config.BeltWidth * 0.6f) under = null; // 끌 때는 벨트 바로 위에서만 붙는다 — 옆을 지나가는 길이 합류로 튀지 않게
            if (start != null && (under != null || NearJunction(ground) != null))
            {
                if (TryTap(ground, false, out var tap, out reason))
                {
                    endTap = tap;
                    string bent = null;
                    if (ConnectBack(() => TryConnectTap(tap.Point, tail, out bent)) || TryRoute(tap.Point, null, true, tail))
                    {
                        ShowTail();
                        TrimStart(path);
                        Reason(null, drawHint);
                        return;
                    }
                    endTap = null;
                    reason = bent ?? "거기로는 직각으로 이을 길이 없어요";
                }
            }
            else if (startTap != null && under != null && under != startTap.Value.Belt) reason = "깔린 벨트끼리는 이을 수 없어요 — 분류 테이블로 보내세요";

            if (drawing) pathValid = points.Count > strokeKeep;
            else if (TryRoute(ground, null, false, tail)) ShowTail();
            TrimStart(path);
            if (pathValid && reason == null && BentEndReason(path, false) is { } bentStart)
            {
                reason = bentStart; // 시작 쪽 꺾임이 너무 가까움 — 그 꺾임을 되돌려야 함 (M40-9)
                pathValid = false;
            }
            Reason(reason, drawHint);
        }

        /// <summary>고정한 점 + 이어 붙일 tail을 보이는 경로로 (ConnectBack이 점을 줄였을 수 있어 다시 쌓는다).</summary>
        void ShowTail()
        {
            path.Clear();
            path.AddRange(points);
            path.AddRange(tail);
            pathValid = true;
        }

        // ── 지나간 칸을 따라 깔기 (M50-11, 2026-12-15 사용자) ───────

        const float TraceStep = 0.65f; // 끝 칸 가운데에서 이만큼(칸) 벗어나야 다음 칸 — 칸 경계에서 손이 떨려도 톱니가 안 생기게 `임시`
        const int ConnectBackCells = 8; // 존 · 벨트에 곧게 붙으려고 되감아 보는 최대 칸 수 `임시`

        /// <summary>포인터가 앞 프레임 자리에서 지금 자리까지 지나간 칸을 차례로 잇는다 (빨리 끌어 건너뛴 칸도).</summary>
        void Trace(Vector3 from, Vector3 to)
        {
            var steps = Mathf.Max(1, Mathf.CeilToInt(Flat(to - from).magnitude / (Config.BeltSnap * 0.25f)));
            for (var i = 1; i <= steps; i++) Follow(Vector3.Lerp(from, to, (float)i / steps));
        }

        /// <summary>끝에서 ground 쪽 칸으로: 그리던 길 위면 거기까지 되감고, 빈 칸이면 잇는다. 막힌 칸은 건너뛰고, 다시 빈 칸에 나오면 돌아가는 길로 잇는다.</summary>
        void Follow(Vector3 ground)
        {
            var size = Config.BeltSnap;
            var tip = points[^1];
            var delta = Flat(ground - tip) / size;
            var x = Mathf.Abs(delta.x) < TraceStep ? 0 : Mathf.RoundToInt(delta.x);
            var z = Mathf.Abs(delta.z) < TraceStep ? 0 : Mathf.RoundToInt(delta.z);
            if (x == 0 && z == 0) return;
            if (Mathf.Abs(x) == 1 && Mathf.Abs(z) == 1) // 대각선 칸은 더 간 쪽부터 한 칸씩
            {
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.z)) z = 0;
                else x = 0;
            }
            var next = tip + new Vector3(x * size, 0f, z * size);
            if (Rewind(next) || !CellOpen(next) || !TryRoute(next, null, true, tail)) return;
            foreach (var q in tail)
            {
                // 곧게 이어지면 점을 늘리지 않고 끝만 옮긴다
                if (points.Count > strokeKeep && Vector3.Cross(points[^1] - points[^2], q - points[^1]).sqrMagnitude < 0.0001f) points[^1] = q;
                else points.Add(q);
            }
        }

        /// <summary>point가 그리던 길 위면 그 뒤를 지운다. 앞 끌기로 깐 곳까지 되돌아가면 그 끌기도 짧아진다 (선택 취소로 안 살아남).</summary>
        bool Rewind(Vector3 point)
        {
            for (var i = 1; i < points.Count; i++)
            {
                if (DistanceToSegment(point, points[i - 1], points[i]) > 0.01f) continue;
                points.RemoveRange(i, points.Count - i);
                if ((point - points[^1]).sqrMagnitude > 0.0001f) points.Add(point);
                if (startExit is { } se && points.Count < 2) points.Add(se.Edge + se.Out * (EndStraight + Config.BeltWidth * 0.5f)); // 출구 앞 곧은 1칸 (M54-4)
                else if (points.Count == 2 && startZone != null) // 하차 팔레트 앞 곧은 1칸보다 짧아지면 처음부터
                {
                    var out1 = points[1] - points[0];
                    var need = EndStraight + Config.BeltWidth * 0.5f;
                    if (fromExit) points[1] = points[0] + out1.normalized * need; // 출구 앞 곧은 1칸은 남긴다 (M54-4)
                    else if (out1.magnitude < (Mathf.Abs(out1.x) > Mathf.Abs(out1.z) ? startZone.WorldRect.width : startZone.WorldRect.height) * 0.5f + need - 0.01f) points.RemoveAt(1);
                }
                strokeKeep = Mathf.Min(strokeKeep, points.Count);
                while (undoCounts.Count > 0 && undoCounts.Peek() >= strokeKeep) undoCounts.Pop();
                routeKey = default;
                cellsKey = default;
                return true;
            }
            return false;
        }

        /// <summary>지금 끝에서 안 붙으면 이번에 깐 길을 한 칸씩 되감으며 붙여 본다 (끝 1칸은 곧아야 해서 존 바로 앞에서는 못 꺾는다). 다 안 되면 그대로 둔다.</summary>
        bool ConnectBack(System.Func<bool> connect)
        {
            if (connect()) return true;
            if (!drawing || points.Count <= strokeKeep) return false;
            var saved = new List<Vector3>(points);
            for (var i = 0; i < ConnectBackCells && points.Count > strokeKeep; i++)
            {
                Rewind(Vector3.MoveTowards(points[^1], points[^2], Config.BeltSnap));
                if (connect()) return true;
            }
            points.Clear();
            points.AddRange(saved);
            routeKey = default;
            cellsKey = default;
            return false;
        }

        // ── 저절로 꺾이는 길 (M50-11) — 누르기 · 막힌 곳 돌아가기 ──────

        const float MinTurnGap = 2f; // 꺾임과 꺾임 사이 곧은 길이 m — 짧으면 앞뒤 곡선 모델(반지름 0.5)이 겹친다 (2026-12-16 사용자) `임시`
        const int TurnCost = 4; // 한 번 꺾기 = 4칸 돌아가기와 같은 값 `임시` — 클수록 덜 꺾는다
        static readonly Vector3[] Directions = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back }; // (d + 2) % 4 = 반대쪽

        readonly List<int>[] buckets = new List<int>[32]; // 값 순서대로 꺼내는 통 (한 걸음 최대 = 1 + TurnCost < 32)
        readonly List<Vector3> route = new();
        readonly List<Vector3> drawnRoute = new();
        int[] routeCost = System.Array.Empty<int>(); // 칸 × 4방향
        int[] routeFrom = System.Array.Empty<int>();
        sbyte[] cellFree = System.Array.Empty<sbyte>(); // 0 = 아직 안 봄, 1 = 놓을 수 있음, −1 = 막힘
        (Vector3 from, int count, int cell, InteractionZone zone, bool exact) routeKey;
        bool routeFound;
        (Vector3 from, int count, Vector3 tap) cellsKey; // cellFree를 계산한 조건 — 끝만 옮기는 동안은 다시 검사하지 않는다 (검사가 길 찾기 시간의 대부분)

        /// <summary>
        /// 마지막 점에서 target 칸까지 1m 칸을 따라 막힌 곳을 피해 가장 덜 꺾이는 짧은 길 (꺾임 점 + 끝을 output에).
        /// zone이 있으면 그 존 변에 곧게 들어가는 길. exact가 아니면 못 가는 칸일 때 갈 수 있는 가장 가까운 칸까지. 가리키는 칸이 그대로면 앞 결과를 쓴다.
        /// </summary>
        bool TryRoute(Vector3 target, InteractionZone zone, bool exact, List<Vector3> output)
        {
            output.Clear();
            if (zone == null && !exact) target = siteArea.ClosestPoint(target); // 부지 밖을 가리키면 가장 가까운 안쪽으로
            var size = Config.BeltSnap;
            var p = points[^1]; // 칸은 이 점을 가운데로 나눈다 (1m 바닥 칸과 어긋난 깔린 벨트에서 나눠도 이어지게)
            var x0 = Mathf.FloorToInt((siteArea.min.x - p.x) / size) - 1;
            var z0 = Mathf.FloorToInt((siteArea.min.z - p.z) / size) - 1;
            var w = Mathf.CeilToInt(siteArea.size.x / size) + 4;
            var h = Mathf.CeilToInt(siteArea.size.z / size) + 4;

            int Cell(Vector3 q) // 칸 밖이면 −1
            {
                var x = Mathf.RoundToInt((q.x - p.x) / size) - x0;
                var z = Mathf.RoundToInt((q.z - p.z) / size) - z0;
                return x < 0 || z < 0 || x >= w || z >= h ? -1 : x + z * w;
            }
            Vector3 At(int cell) => new(p.x + (cell % w + x0) * size, 0f, p.z + (cell / w + z0) * size);

            var goal = Cell(target);
            var key = (p, points.Count, goal, zone, exact);
            if (key.Equals(routeKey) && goal >= 0)
            {
                output.AddRange(route);
                return routeFound;
            }
            routeKey = key;
            routeFound = false;
            route.Clear();

            var need = EndStraight + Config.BeltWidth * 0.5f;
            // 존으로 들어가는 네 자리: 변에서 need 이상 떨어진 축 위 칸 → 변
            var gates = new List<(int cell, int into, Vector3 edge)>();
            if (zone != null)
            {
                var rect = EndRect(zone, out var closed);
                var axis = EndAxis(zone, rect);
                for (var d = 0; d < 4; d++)
                {
                    var outward = -Directions[d];
                    if (outward == closed) continue; // 분류 작업대 쪽 변 (M54-3)
                    var edge = d % 2 == 0 ? new Vector3(outward.x > 0f ? rect.xMax : rect.xMin, 0f, axis.z) : new Vector3(axis.x, 0f, outward.z > 0f ? rect.yMax : rect.yMin);
                    var cell = Cell(edge + outward * (need + size * 0.5f - 0.01f)); // 반올림해도 need보다 가깝지 않게
                    if (cell < 0) continue;
                    var at = At(cell);
                    if (Mathf.Abs(d % 2 == 0 ? at.z - edge.z : at.x - edge.x) > 0.01f || !SegmentFree(at, edge, zone)) continue;
                    gates.Add((cell, d, edge));
                }
                if (gates.Count == 0) return false;
            }
            else if (exact && (goal < 0 || (At(goal) - target).sqrMagnitude > 0.0001f)) return false;

            var runCap = Mathf.Max(1, Mathf.RoundToInt(MinTurnGap / size));
            var states = w * h * 4 * runCap;
            if (routeCost.Length < states)
            {
                routeCost = new int[states];
                routeFrom = new int[states];
            }
            if (cellFree.Length < w * h) cellFree = new sbyte[w * h];
            System.Array.Fill(routeCost, int.MaxValue);
            var cells = (p, points.Count, endTap?.Point ?? Vector3.positiveInfinity);
            if (!cells.Equals(cellsKey)) System.Array.Clear(cellFree, 0, cellFree.Length);
            cellsKey = cells;
            for (var i = 0; i < buckets.Length; i++) (buckets[i] ??= new List<int>()).Clear();
            var waiting = 0;

            void Reach(int state, int cost, int from)
            {
                if (cost >= routeCost[state]) return;
                routeCost[state] = cost;
                routeFrom[state] = from;
                buckets[cost % buckets.Length].Add(state);
                waiting++;
            }
            bool Free(int cell)
            {
                if (cellFree[cell] == 0) cellFree[cell] = (sbyte)(CellOpen(At(cell)) ? 1 : -1);
                return cellFree[cell] > 0;
            }

            var first = Cell(p);
            if (first < 0) return false;
            // 상태 = (칸, 방향, 꺾은 뒤 곧게 온 칸 수 1 ~ runCap) — runCap 칸을 와야 다시 꺾을 수 있다 (MinTurnGap)
            int State(int c, int d, int run) => (c * 4 + d) * runCap + Mathf.Clamp(run, 1, runCap) - 1;
            for (var d = 0; d < 4; d++)
            {
                if (points.Count > 1)
                {
                    var run = StraightRun(points, true); // 이미 그린 마지막 꺾임부터
                    if (Vector3.Dot(points[^1] - points[^2], Directions[d]) > 0.01f) Reach(State(first, d, float.IsInfinity(run) ? runCap : Mathf.FloorToInt(run / size + 0.05f)), 0, -1);
                }
                else if (startZone == null) Reach(State(first, d, runCap), 0, -1); // 분리: 깔린 벨트 쪽은 칸 검사가 막는다
                else // 하차 팔레트: 변에서 1칸 곧게 나간 자리부터
                {
                    var extent = d % 2 == 0 ? startZone.WorldRect.width * 0.5f : startZone.WorldRect.height * 0.5f;
                    var n = Mathf.CeilToInt((extent + need - 0.01f) / size);
                    var exit = p + Directions[d] * (n * size);
                    if (Cell(exit) >= 0 && SegmentFree(p, exit, null)) Reach(State(Cell(exit), d, n), Mathf.Min(n, buckets.Length - 1), -1);
                }
            }

            var best = -1;
            var bestEdge = Vector3.zero;
            var bestScore = zone != null ? float.MaxValue : Flat(target - p).sqrMagnitude; // 제자리보다 가까워져야 길
            for (var cost = 0; waiting > 0 && !(zone != null && cost >= bestScore); cost++)
            {
                var bucket = buckets[cost % buckets.Length];
                var arrived = false;
                for (var i = 0; i < bucket.Count; i++)
                {
                    var state = bucket[i];
                    waiting--;
                    if (routeCost[state] != cost) continue; // 더 싼 길로 이미 지나감
                    var cell = state / (4 * runCap);
                    var dir = state / runCap % 4;
                    var straight = state % runCap + 1;
                    if (zone != null)
                    {
                        foreach (var gate in gates)
                        {
                            if (gate.cell != cell || dir == (gate.into + 2) % 4 || dir != gate.into && straight < runCap) continue;
                            var total = cost + (dir == gate.into ? 0 : TurnCost);
                            if (total >= bestScore) continue;
                            bestScore = total;
                            best = state;
                            bestEdge = gate.edge;
                        }
                    }
                    else
                    {
                        var distance = cell == goal ? -1f : Flat(target - At(cell)).sqrMagnitude;
                        if (distance < bestScore - 0.0001f && (cell == goal || !exact))
                        {
                            bestScore = distance;
                            best = state;
                        }
                        if (cell == goal)
                        {
                            arrived = true;
                            break;
                        }
                    }
                    for (var d = 0; d < 4; d++)
                    {
                        if (d == (dir + 2) % 4 || d != dir && straight < runCap) continue;
                        var next = Cell(At(cell) + Directions[d] * size);
                        if (next >= 0 && Free(next)) Reach(State(next, d, d == dir ? straight + 1 : 1), cost + 1 + (d == dir ? 0 : TurnCost), state);
                    }
                }
                bucket.Clear();
                if (arrived) break;
            }
            if (best < 0) return false;

            // 되짚어 꺾이는 점만 남긴다
            if (zone != null) route.Add(bestEdge);
            for (var state = best; state >= 0; state = routeFrom[state]) route.Add(At(state / (4 * runCap)));
            route.Add(p);
            route.Reverse();
            for (var i = route.Count - 2; i > 0; i--)
            {
                if (Vector3.Cross(route[i] - route[i - 1], route[i + 1] - route[i]).sqrMagnitude < 0.0001f) route.RemoveAt(i);
            }
            route.RemoveAt(0);

            // 누르기와 같은 판정으로 한 번 더 (존 예외 · 자기 겹침 · 끝 1칸 곧게)
            drawnRoute.Clear();
            drawnRoute.AddRange(points);
            routeFound = route.Count > 0;
            foreach (var q in route)
            {
                routeFound &= SegmentFree(drawnRoute[^1], q, zone) && !OverlapsSelf(drawnRoute[^1], q, drawnRoute);
                drawnRoute.Add(q);
            }
            TrimStart(drawnRoute);
            routeFound &= BentEndReason(drawnRoute, zone != null) == null;
            if (!routeFound) route.Clear();
            output.AddRange(route);
            return routeFound;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        /// <summary>길 찾기가 지나갈 수 있는 칸: 시설 · 존 · 깔린 벨트가 없고, 하차 팔레트 안과 이미 고정한 길 위가 아니다.</summary>
        bool CellOpen(Vector3 point)
        {
            if (startZone != null && startZone.Contains(point)) return false;
            for (var i = 1; i < points.Count; i++)
            {
                if (DistanceToSegment(point, points[i - 1], points[i]) < Config.BeltWidth - 0.05f) return false;
            }
            return PointFree(point, null);
        }

        /// <summary>
        /// End 존에 축 맞춰 잇기 (GDD 7.10): 마지막 점 P에서 존 중심 가로 축(옆 변으로 들어감) 또는 세로 축(위 · 아래 변)으로 꺾는다.
        /// P에 가까운 변을 먼저, 막혔으면 다른 쪽. 꺾임 점 = (P.x, 중심.z) 또는 (중심.x, P.z) — P가 이미 축 위면 꺾임 없이 일직선.
        /// 아직 꺾임 점이 없고 꺾임 점이 Start 존 안에 생기면, 두 존 변 사이 가운데에서 꺾는다 (Start 축으로 나가 End 축으로 들어감, Z 모양).
        /// </summary>
        bool TryConnect(InteractionZone zone, List<Vector3> tail, out string bent)
        {
            bent = null;
            var p = points[^1];
            var rect = EndRect(zone, out var closed);
            var c = new Vector3(rect.center.x, 0f, rect.center.y);
            var axis = EndAxis(zone, rect); // 들어가는 축 — 변까지 거리는 실제 중심 c 기준
            var gapX = Mathf.Abs(p.x - c.x) - rect.width * 0.5f;
            var gapZ = Mathf.Abs(p.z - c.z) - rect.height * 0.5f;
            var sideFirst = gapX >= gapZ;
            for (var i = 0; i < 2; i++)
            {
                tail.Clear();
                var horizontal = sideFirst == (i == 0); // true = End 옆 변(가로 축)으로 들어감
                if (horizontal ? gapX <= 0f : gapZ <= 0f) continue;
                var sign = Mathf.Sign(horizontal ? p.x - c.x : p.z - c.z); // End 중심에서 P 쪽
                if ((horizontal ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign)) == closed) continue; // 분류 작업대 쪽 변 (M54-3)
                var edge = horizontal
                    ? new Vector3(c.x + sign * rect.width * 0.5f, 0f, axis.z)
                    : new Vector3(axis.x, 0f, c.z + sign * rect.height * 0.5f);
                var corner = horizontal ? new Vector3(p.x, 0f, axis.z) : new Vector3(axis.x, 0f, p.z);
                if (points.Count == 1 && startZone != null && startZone.Contains(corner))
                {
                    // Start 변 ~ End 변 사이 가운데에서 꺾기
                    var startRect = startZone.WorldRect;
                    var from = horizontal ? p.x - sign * startRect.width * 0.5f : p.z - sign * startRect.height * 0.5f;
                    var to = horizontal ? edge.x : edge.z;
                    if ((from - to) * sign <= 0f) continue; // 두 존이 그 방향으로 겹침
                    var mid = (from + to) * 0.5f;
                    tail.Add(horizontal ? new Vector3(mid, 0f, p.z) : new Vector3(p.x, 0f, mid));
                    tail.Add(horizontal ? new Vector3(mid, 0f, axis.z) : new Vector3(axis.x, 0f, mid));
                }
                else tail.Add(corner);
                tail.Add(edge);

                var free = true;
                var drawn = new List<Vector3>(points);
                foreach (var q in tail)
                {
                    free &= SegmentFree(drawn[^1], q, zone) && !OverlapsSelf(drawn[^1], q, drawn);
                    drawn.Add(q);
                }
                if (!free) continue;
                TrimStart(drawn);
                bent = BentEndReason(drawn, true);
                if (bent == null) return true;
            }
            tail.Clear();
            return false;
        }

        /// <summary>경로 첫 점(Start 존 중심)을 첫 구간 방향의 존 변으로 옮긴다 — 벨트는 존 가장자리에서 나간다.</summary>
        void TrimStart(List<Vector3> line)
        {
            if (line.Count < 2 || startZone == null || fromExit) return; // 분리는 지점 점에서 바로 나감, 출구(M54-4)는 이미 변
            var rect = startZone.WorldRect;
            var offset = line[1] - line[0];
            var dir = offset.normalized;
            var extent = Mathf.Abs(dir.x) > 0.5f ? rect.width * 0.5f : rect.height * 0.5f;
            if (offset.magnitude > extent) line[0] += dir * extent; // shortcut: 첫 꺾임이 존 안이면 중심에서 시작 — 존이 2m 넘게 크면 그때 처리
        }

        /// <summary>
        /// M40-9 (2026-12-07 사용자): 하차 팔레트 · 분류 테이블에 붙는 끝 1칸(`EndStraight` `임시`)은 곧아야 한다 — 끝맺음은 1자 모델만 맡음(ㄱ자 모델에 끝 모양 없음).
        /// 꺾임 칸 가운데가 끝에서 EndStraight + 반 폭 이상. 지점(합류 · 분리) 쪽 끝은 예외(T · + 모델). 어기면 이유 글귀, 아니면 null.
        /// </summary>
        string BentEndReason(List<Vector3> line, bool endAtZone)
        {
            var need = EndStraight + Config.BeltWidth * 0.5f - 0.01f;
            if (startZone != null && StraightRun(line, false) < need) return "하차 팔레트에서 1칸은 곧게 나간 뒤 꺾어 주세요";
            if (endAtZone && StraightRun(line, true) < need) return "분류 테이블 앞 1칸은 곧게 들어가게 해 주세요";
            if (ShortestTurnGap(line) < MinTurnGap - 0.05f) return $"꺾은 뒤 {MinTurnGap:0}칸은 곧게 가야 해요";
            return null;
        }

        /// <summary>이웃한 두 꺾임 사이 곧은 길이 중 가장 짧은 것. 꺾임이 둘 미만이면 무한.</summary>
        static float ShortestTurnGap(List<Vector3> line)
        {
            var shortest = float.PositiveInfinity;
            var dir = Vector3.zero;
            var corner = Vector3.zero;
            var hasCorner = false;
            for (var i = 1; i < line.Count; i++)
            {
                var step = line[i] - line[i - 1];
                step.y = 0f;
                var length = step.magnitude;
                if (length < 0.001f) continue;
                var d = step / length;
                if (dir != Vector3.zero && Vector3.Dot(dir, d) < 0.99f)
                {
                    if (hasCorner) shortest = Mathf.Min(shortest, Flat(line[i - 1] - corner).magnitude);
                    corner = line[i - 1];
                    hasCorner = true;
                }
                dir = d;
            }
            return shortest;
        }

        /// <summary>끝(앞 또는 뒤)에서 처음 꺾이는 점까지 곧은 길이. 안 꺾이면 무한.</summary>
        static float StraightRun(List<Vector3> line, bool fromEnd)
        {
            var n = line.Count;
            Vector3 At(int i) => line[fromEnd ? n - 1 - i : i];
            var run = 0f;
            var dir = Vector3.zero;
            for (var i = 1; i < n; i++)
            {
                var step = At(i) - At(i - 1);
                var length = step.magnitude;
                if (length < 0.001f) continue; // 같은 점이 두 번(Z 모양 가운데 등)
                if (dir == Vector3.zero) dir = step / length;
                else if (Vector3.Dot(dir, step / length) < 0.99f) return run;
                run += length;
            }
            return float.PositiveInfinity;
        }

        // ── 깔린 벨트에 붙기 (합류 · 분리, M40-2) ─────────────────

        /// <summary>
        /// 그 바닥 점에서 깔린 벨트에 붙을 자리 (GDD 7.10a `임시` 규칙): 이미 있는 지점(합류/분리 섞임 금지 · 3줄까지) 또는
        /// 구간 위 1m 칸 가운데(꺾인 점 포함) — 양 끝(하차 팔레트 · 분류 테이블 · 지점) · 게이트에서 1m 이상. reason = 벨트 위인데 못 붙는 이유.
        /// asStart = 분리(나가는 줄 추가), 아니면 합류(들어오는 줄 추가).
        /// </summary>
        bool TryTap(Vector3 ground, bool asStart, out Tap tap, out string reason)
        {
            tap = default;
            reason = null;
            var junction = NearJunction(ground);
            if (junction != null)
            {
                if (asStart ? junction.IsMerge : junction.IsSplit)
                {
                    reason = asStart ? "합류 지점에서는 나눌 수 없어요 — 뒤 벨트에서 나누세요" : "분리 지점으로는 합칠 수 없어요 — 앞 벨트에 이으세요";
                    return false;
                }
                if ((asStart ? junction.Outputs.Count : junction.Inputs.Count) >= BeltJunction.MaxLines)
                {
                    reason = "한 지점에 줄은 3개까지예요";
                    return false;
                }
                var p = junction.transform.position;
                tap = new Tap { Junction = junction, Point = new Vector3(p.x, 0f, p.z) };
                return true;
            }
            var belt = BeltAt(ground);
            if (belt == null || (belt.Start as Object) == null || (belt.End as Object) == null) return false;
            belt.PoseAt(belt.DistanceAlong(ground), out var point, out var dir);
            var snapped = TileCenter(point);
            var q = Mathf.Abs(dir.x) > 0.5f ? new Vector3(snapped.x, 0f, point.z) : new Vector3(point.x, 0f, snapped.z);
            var along = belt.DistanceAlong(q);
            const float Gap = 1f - 0.01f;
            if (belt.DistanceTo(q) > 0.01f || along < Gap || along > belt.Length - Gap)
            {
                reason = "벨트 끝 · 지점에서 1m 떨어진 곳에 이어 주세요";
                return false;
            }
            // 꺾인 점도 됨 (사용자 2026-12-04): L의 빈 두 방향으로만 붙음 — 겹침 검사(SegmentFree)가 쓰인 방향을 막음
            foreach (var gate in belt.Gates)
            {
                if (gate == null || Mathf.Abs(gate.Distance - along) >= Gap) continue;
                reason = "게이트에서 1m 떨어진 곳에 이어 주세요";
                return false;
            }
            tap = new Tap { Belt = belt, Along = along, Point = q };
            return true;
        }

        BeltJunction NearJunction(Vector3 ground)
        {
            foreach (var junction in beltJunctions)
            {
                var p = junction.transform.position;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ground.x, ground.z)) < Config.BeltWidth * 0.75f) return junction;
            }
            return null;
        }

        /// <summary>붙는 자리에서 벨트 폭 안 — 깔린 벨트와 닿는 그 칸은 교차 금지 예외. 깔린 벨트를 따라 나란히 가면 폭 밖에서 막힌다 (= 직각만).</summary>
        bool NearTap(Tap? tap, Vector3 point)
            => tap is { } t && Vector2.Distance(new Vector2(t.Point.x, t.Point.z), new Vector2(point.x, point.z)) < Config.BeltWidth - 0.01f;

        /// <summary>합류 끝 잇기: 마지막 점 P에서 붙는 점 q로 한 번 꺾어(또는 일직선) 들어간다. 두 꺾는 방법 중 막히지 않는 것.</summary>
        bool TryConnectTap(Vector3 q, List<Vector3> tail, out string bent)
        {
            bent = null;
            var p = points[^1];
            for (var i = 0; i < 2; i++)
            {
                tail.Clear();
                var corner = i == 0 ? new Vector3(q.x, 0f, p.z) : new Vector3(p.x, 0f, q.z);
                if ((corner - p).sqrMagnitude > 0.0001f && (corner - q).sqrMagnitude > 0.0001f) tail.Add(corner);
                tail.Add(q);
                if ((q - p).sqrMagnitude < 0.0001f) break;
                var free = true;
                var drawn = new List<Vector3>(points);
                foreach (var next in tail)
                {
                    free &= SegmentFree(drawn[^1], next, null) && !OverlapsSelf(drawn[^1], next, drawn);
                    drawn.Add(next);
                }
                if (!free) continue;
                TrimStart(drawn);
                bent = BentEndReason(drawn, false); // 합류 끝(지점)은 예외 — 시작 쪽만
                if (bent == null) return true;
            }
            tail.Clear();
            return false;
        }

        /// <summary>
        /// 자기 벨트 겹침 (GDD 7.10): a → b(a = drawn의 끝)가 이미 그린 구간과 벨트 폭 안으로 가까워지는가.
        /// a 둘레(꺾이는 자리)는 뺀다 — 같은 자리를 오가는 지그재그 · 되돌아가기 · 자기 경로 가로지르기를 막는다.
        /// </summary>
        bool OverlapsSelf(Vector3 a, Vector3 b, List<Vector3> drawn)
        {
            for (var i = drawn.Count - 1; i > 0; i--) // 꺾임 칸에서는 온 쪽 빼고 세 방향만 — 1칸 되돌아가기는 아래 표본 검사에 안 걸림 (2026-12-07 버그)
            {
                var back = drawn[i] - drawn[i - 1];
                if (back.sqrMagnitude < 0.0001f) continue;
                if (Vector3.Dot(back, b - a) < -0.0001f) return true;
                break;
            }
            var width = Config.BeltWidth;
            var length = Vector3.Distance(a, b);
            var first = width + 0.05f; // 직각으로 꺾은 직후 표본은 앞 구간과 거리 = 정확히 폭 → 부동소수 오차로 겹침 판정 안 나게
            if (length <= first) return false;
            var dir = (b - a) / length;
            for (var d = first; d <= length + 0.001f; d += 0.5f)
            {
                var p = a + dir * Mathf.Min(d, length);
                for (var i = 1; i < drawn.Count; i++)
                {
                    if (DistanceToSegment(p, drawn[i - 1], drawn[i]) < width) return true;
                }
            }
            return false;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>
        /// a → b에 벨트를 놓을 수 있는가 (M20-4): 벨트 폭 사각형이 열린 모듈 칸 안이고, 시설 · **깔린 벨트(교차 금지)** · 다른 존과 겹치지 않음 —
        /// 겹칠 때만 막힘(여유 0)이라 시설 바로 옆 · 좁은 틈도 지나간다. Start 존 · allowedEnd 존 안의 표본은 건너뜀 (예외).
        /// </summary>
        bool SegmentFree(Vector3 a, Vector3 b, InteractionZone allowedEnd)
        {
            samples.Clear();
            ConveyorBelt.Footprint(a, b, samples);
            foreach (var point in samples)
            {
                if (!PointFree(point, allowedEnd)) return false;
            }
            return true;
        }

        /// <summary>그 점에 벨트 폭 사각형 하나를 놓을 수 있는가 (SegmentFree의 표본 하나).</summary>
        bool PointFree(Vector3 point, InteractionZone allowedEnd)
        {
            if ((startZone != null && startZone.Contains(point)) || (allowedEnd != null && allowedEnd.Contains(point))) return true;
            if (NearTap(startTap, point) || NearTap(endTap, point)) return true; // 붙는 칸만 교차 금지 예외 (GDD 7.10a)
            var half = Config.BeltWidth * 0.5f - 0.02f; // 경계에 딱 닿는 것은 겹침 아님
            var footprint = new Rect(point.x - half, point.z - half, half * 2f, half * 2f);
            if (!IsOpen(footprint.min) || !IsOpen(footprint.max) || !IsOpen(new Vector2(footprint.xMin, footprint.yMax)) || !IsOpen(new Vector2(footprint.xMax, footprint.yMin))) return false;
            foreach (var rect in facilityRects)
            {
                if (rect.Overlaps(footprint)) return false;
            }
            foreach (var zone in interactionZones)
            {
                if (zone != startZone && zone != allowedEnd && zone.WorldRect.Overlaps(footprint)) return false;
            }
            return true;
        }

        bool IsOpen(Vector2 xz) => openCells.Contains(siteGrid.WorldToCell(new Vector3(xz.x, 0f, xz.y)));

        // ── 밀어내기 (M20-4) — 길 막힘 검사는 삭제 (2026-12-14 사용자: 길을 막아도 설치) ──

        const float WalkStep = 0.5f; // 밀어낼 빈 바닥을 찾는 간격 (m)

        /// <summary>저장한 벨트 자리에 선 플레이어 · 알바를 가장 가까운 빈 바닥으로 옮긴다 (들고 있던 상자는 그대로, GDD 7.10 M20-4).</summary>
        void PushPeopleOff(IReadOnlyList<Vector3> beltPath)
        {
            var r = Config.BeltWalkerRadius;
            blockRects.Clear();
            ConveyorBelt.BlockRects(beltPath, Config.BeltWidth, r, blockRects);
            foreach (var who in interactors)
            {
                var p = who.transform.position;
                if (!InsideAny(blockRects, p) || !TryFindFloor(p, r, out var floor)) continue;
                floor.y = p.y;
                if (who.TryGetComponent<Staff.StaffWorker>(out var worker)) // 알바는 A* 이동이 위치를 쥐고 있다 (2026-11-26)
                {
                    worker.Warp(floor);
                    continue;
                }
                var body = who.GetComponent<CharacterController>();
                if (body != null) body.enabled = false; // 켠 채 옮기면 되돌아감
                who.transform.position = floor;
                if (body != null) body.enabled = true;
            }
        }

        /// <summary>p 둘레를 0.5m씩 넓혀 가며 열린 칸 · 시설 · 벨트 밖의 첫 자리.</summary>
        bool TryFindFloor(Vector3 p, float r, out Vector3 floor)
        {
            for (var ring = 1; ring <= 16; ring++)
            {
                var d = ring * WalkStep;
                for (var k = 0; k < 16; k++)
                {
                    var angle = k * Mathf.PI / 8f;
                    floor = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * d;
                    if (!IsOpen(new Vector2(floor.x, floor.z)) || InsideAny(blockRects, floor)) continue;
                    var clear = true;
                    foreach (var rect in facilityRects)
                    {
                        if (Rect.MinMaxRect(rect.xMin - r, rect.yMin - r, rect.xMax + r, rect.yMax + r).Contains(new Vector2(floor.x, floor.z))) clear = false;
                    }
                    if (clear) return true;
                }
            }
            floor = p;
            return false;
        }

        static bool InsideAny(List<Rect> rects, Vector3 p)
        {
            foreach (var rect in rects)
            {
                if (rect.Contains(new Vector2(p.x, p.z))) return true;
            }
            return false;
        }

        // 연결은 하차 칸 공간 → 스캔 모듈 팔레트뿐 (2026-11-24 축소, ConveyorBelt.CanConnect)
        static IBeltStart AsStart(InteractionZone zone) => zone is StorageZone { Storage: { Kind: StorageKind.Pallet } storage } ? storage : null;

        static IBeltEnd AsEnd(InteractionZone zone) => zone is StorageZone { Storage: { Kind: StorageKind.Scan } storage } ? storage : null;

        // ── 하차 팔레트 출구 (M54-4, GDD 7.10) ──────

        /// <summary>하차 팔레트 출구 하나: 존 변 위 점 · 바깥 방향.</summary>
        struct Exit
        {
            public InteractionZone Zone;
            public Vector3 Edge;
            public Vector3 Out;
        }

        static readonly float[] Lanes = { 0f, -1f, 1f }; // 가운데 출구 + 양옆 1m (1m 칸) `임시`
        const float ExitPickRadius = 0.9f; // 화살표를 누르는 거리 (m) `임시`
        readonly List<Exit> exits = new();

        /// <summary>
        /// 모든 하차 팔레트의 출구 = 하차 입구(바깥 벽 쪽 = 오브젝트 로컬 −x, M53-7)를 뺀 3면 × 가운데 · 좌 · 우 = 최대 9개.
        /// 이미 벨트가 나가는 출구와 앞 곧은 1칸이 막힌 출구는 뺀다 — 막힌 출구는 화살표가 없다.
        /// </summary>
        void CollectExits()
        {
            exits.Clear();
            var need = EndStraight + Config.BeltWidth * 0.5f;
            foreach (var zone in interactionZones)
            {
                if (AsStart(zone) is not SharedStorage storage) continue;
                var rect = zone.WorldRect;
                var c = new Vector3(rect.center.x, 0f, rect.center.y);
                var wall = -storage.transform.right;
                wall = new Vector3(Mathf.Round(wall.x), 0f, Mathf.Round(wall.z));
                foreach (var d in Directions)
                {
                    if (d == wall) continue;
                    var horizontal = d.x != 0f;
                    var along = horizontal ? Vector3.forward : Vector3.right;
                    // 면마다 가운데 + 양옆 3개, 변 가운데 기준 대칭 (2026-12-16 사용자) — 하차 · 분류 작업대는 중심이 1m 격자 위(ObjectDefinition.snap = 1)라 보관함 가운데 축과 맞는다
                    foreach (var offset in Lanes)
                    {
                        var lane = c + along * offset; // 칸 중심에 다시 맞추면 0.5m 치우친다
                        var edge = horizontal ? new Vector3(c.x + d.x * rect.width * 0.5f, 0f, lane.z) : new Vector3(lane.x, 0f, c.z + d.z * rect.height * 0.5f);
                        if (ExitUsed(storage, edge) || !SegmentFree(edge, edge + d * need, zone)) continue;
                        exits.Add(new Exit { Zone = zone, Edge = edge, Out = d });
                    }
                }
            }
        }

        bool ExitUsed(SharedStorage storage, Vector3 edge)
        {
            foreach (var belt in conveyorBelts)
            {
                if (ReferenceEquals(belt.Start, storage) && belt.Points.Count > 0 && Flat(belt.Points[0] - edge).sqrMagnitude < 0.25f) return true;
            }
            return false;
        }

        /// <summary>누른 자리에서 가장 가까운 출구 화살표 (화살표 = 변 바깥 0.5m).</summary>
        Exit? NearestExit(Vector3 ground)
        {
            CollectExits();
            Exit? best = null;
            var bestDistance = ExitPickRadius;
            foreach (var exit in exits)
            {
                var distance = Flat(exit.Edge + exit.Out * 0.5f - ground).magnitude;
                if (distance >= bestDistance) continue;
                best = exit;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>출구 화살표 (바깥을 가리키는 삼각형). 고른 것은 끝 색.</summary>
        /// <summary>분류 작업대 임시 보관함으로 들어가는 화살표 — 작업대 아닌 세 면에 하나씩 (2026-12-16 사용자). 벨트를 더 못 받으면 안 그림.</summary>
        void AddEntryArrows()
        {
            foreach (var storage in sharedStorages)
            {
                if (storage.Bench == null || !storage.isActiveAndEnabled || !ConveyorBelt.CanTakeBelt(conveyorBelts, storage)) continue;
                var zone = storage.GetComponentInChildren<StorageZone>();
                if (zone == null) continue;
                var rect = EndRect(zone, out var closed);
                var c = new Vector3(rect.center.x, 0f, rect.center.y);
                foreach (var d in Directions)
                {
                    if (d == closed) continue;
                    var edge = c + d * (rect.width * 0.5f);
                    var side = Vector3.Cross(Vector3.up, d) * 0.35f;
                    var up = Vector3.up * PathHeight;
                    var baseCenter = edge + d * 0.85f + up;
                    var tip = edge + d * 0.15f + up;
                    AddQuad(baseCenter + side, tip, tip, baseCenter - side, endColor);
                }
            }
        }

        void AddExitArrows()
        {
            CollectExits();
            foreach (var exit in exits)
            {
                var side = Vector3.Cross(Vector3.up, exit.Out) * 0.35f;
                var baseCenter = exit.Edge + exit.Out * 0.15f;
                var tip = exit.Edge + exit.Out * 0.85f + Vector3.up * PathHeight;
                var up = Vector3.up * PathHeight;
                var hovered = hoverExit is { } h && (h.Edge - exit.Edge).sqrMagnitude < 0.0001f;
                AddQuad(baseCenter - side + up, tip, tip, baseCenter + side + up, hovered ? endColor : startColor); // 위에서 시계 방향 (AddRect와 같게)
            }
        }

        /// <summary>
        /// 벨트 끝이 붙는 사각형 (M54-3, GDD 7.10): 분류 작업대 임시 보관함은 존(작업대 앞뒤 사람 자리까지 넓음)이 아니라 보관함 몸체(4 × 4칸 = 2m),
        /// 들어가는 축은 그 가운데의 1m 칸 — 0.5m 칸 배치라 연결 칸이 (2, 3) 또는 (1, 2) · (3, 4). 작업대 쪽 변은 막음(`closed` = 보관함 → 작업대 방향). 그 밖은 존 그대로.
        /// </summary>
        static Rect EndRect(InteractionZone zone, out Vector3 closed)
        {
            closed = Vector3.zero;
            if (zone is not StorageZone { Storage: { Bench: { } bench } storage }) return zone.WorldRect;
            const float Half = 2.5f * Data.ObjectDefinition.Cell; // 보관함 5칸(2.5m)의 절반 — 가운데 칸으로 벨트가 곧게 (2026-12-16 사용자, 옛 4칸)
            var c = storage.transform.position;
            var d = bench.position - c;
            closed = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
            return new Rect(c.x - Half, c.z - Half, Half * 2f, Half * 2f);
        }

        /// <summary>끝으로 들어가는 축: 분류 작업대 보관함 = 정확히 가운데 (5칸이라 가운데 칸), 옛 분류 테이블 = 1m 칸 가운데 (M28-3).</summary>
        Vector3 EndAxis(InteractionZone zone, Rect rect)
        {
            var c = new Vector3(rect.center.x, 0f, rect.center.y);
            return zone is StorageZone { Storage: { Bench: not null } } ? c : TileCenter(c);
        }

        /// <summary>그 자리의 벨트를 이을 수 있는 존. `InteractionZone.FindAt`은 겹친 존 중 하나만 줘서 트럭 픽업 존이 하차 팔레트를 가렸다 (2026-12-15 버그).</summary>
        InteractionZone ZoneAt(Vector3 ground, System.Predicate<InteractionZone> match)
        {
            foreach (var zone in interactionZones)
            {
                if (match(zone) && (zone.Contains(ground) || EndRect(zone, out _).Contains(new Vector2(ground.x, ground.z)))) return zone; // 분류 작업대 = 존(작업대 앞)이 아니라 보관함 몸체 위 (M54)
            }
            return null;
        }

        /// <summary>그 위치가 든 1m 바닥 칸의 가운데 (n + 0.5, M28-3).</summary>
        Vector3 TileCenter(Vector3 p)
        {
            var size = Config.BeltSnap;
            return new Vector3((Mathf.Floor(p.x / size) + 0.5f) * size, 0f, (Mathf.Floor(p.z / size) + 0.5f) * size);
        }

        static Vector3 Center(InteractionZone zone)
        {
            var rect = zone.WorldRect;
            return new Vector3(rect.center.x, 0f, rect.center.y);
        }

        void Hint(string text)
        {
            if (hintLabel != null) hintLabel.text = text;
        }

        string shownReason; // 미리보기가 띄운 '못 붙는 이유' — 바뀔 때만 안내를 고친다 (저장 · 클릭 안내를 매 프레임 덮지 않게)

        void Reason(string why, string fallback)
        {
            if (why == shownReason) return;
            shownReason = why;
            Hint(why ?? fallback);
        }

        // ── 격자 · 막힌 칸 ───────────────────────────────────

        /// <summary>열린 모듈 칸 + 시설 · 깔린 벨트 사각형을 모은다 (M20-4: 2m 격자 없음 — 판정은 사각형으로).</summary>
        void CollectArea(out Bounds area)
        {
            openCells.Clear();
            facilityRects.Clear();
            var grid = siteGrid;
            var moduleSize = database.Site.CellSize;
            area = default;
            var first = true;
            foreach (var cell in grid.OpenedCells)
            {
                openCells.Add(cell);
                var center = grid.CellCenter(cell);
                var b = new Bounds(new Vector3(center.x, 0f, center.z), new Vector3(moduleSize, 0f, moduleSize));
                if (first) area = b;
                else area.Encapsulate(b);
                first = false;
            }

            // 시설 자리: 충돌체(책상 · 저금통 · 소품 · 벽 · **깔린 벨트**, 바닥 · 사람 · 화물 빼고) + 선반 모델.
            // 보관 더미(SharedStorage)는 하차 칸에선 모듈 Content에 붙어 있어 경계를 쓰면 모듈 전체가 막힌다 → 옆 존이 막는 것으로 충분
            foreach (var hit in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (hit.isTrigger || hit is CharacterController || hit.bounds.max.y < 0.3f || hit.GetComponentInParent<Cargo>() != null || hit.GetComponentInParent<Interactor>() != null) continue;
                AddFacility(hit.bounds);
            }
            foreach (var shelf in FindObjectsByType<ShelfModel>(FindObjectsSortMode.None)) // 구역 보관함(Shelf) 전체가 아니라 모델마다 — 가운데 통로는 비움
            {
                var renderers = shelf.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                AddFacility(b);
            }
            // 분류 작업대 임시 보관함(M54): 충돌체 · 존이 없어 다른 벨트가 가로질렀다 — 안쪽 1m만 막음 (변에 붙는 벨트 끝은 0.5m 덜 들어가 안 닿음)
            foreach (var storage in sharedStorages)
            {
                if (storage.Bench == null) continue;
                var c = storage.transform.position;
                facilityRects.Add(new Rect(c.x - 0.5f, c.z - 0.5f, 1f, 1f));
                // 분류대 앞 통로(보관함 중심에서 3 ~ 5m, 분류대 폭 2m): 벨트가 지나가면 분류하는 알바가 못 들어감
                var d = storage.Bench.position - c;
                var toBench = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
                var side = new Vector3(toBench.z, 0f, toBench.x);
                var p0 = c + toBench * 3f - side;
                var p1 = c + toBench * 5f + side;
                facilityRects.Add(Rect.MinMaxRect(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.z, p1.z), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.z, p1.z)));
            }
        }

        void AddFacility(Bounds b) => facilityRects.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));

        // ── 그리기 (메시) ────────────────────────────────────

        MeshFilter NewMeshObject(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.AddComponent<MeshFilter>();
        }

        /// <summary>열린 모듈 칸은 옅게, 시설 · 깔린 벨트 · 존 자리는 붉게 (판정과 같은 사각형).</summary>
        void BuildGrid()
        {
            verts.Clear();
            colors.Clear();
            tris.Clear();
            var moduleSize = database.Site.CellSize;
            foreach (var cell in openCells)
            {
                AddRect(siteGrid.CellCenter(cell), new Vector2(moduleSize * 0.98f, moduleSize * 0.98f), OverlayHeight, gridColor);
            }
            foreach (var rect in facilityRects)
            {
                if (IsOpen(rect.center)) AddRect(new Vector3(rect.center.x, 0f, rect.center.y), rect.size, OverlayHeight * 1.5f, blockedColor);
            }
            foreach (var zone in interactionZones) AddRect(Center(zone), zone.WorldRect.size, OverlayHeight * 1.5f, blockedColor);
            if (gridMesh == null)
            {
                gridMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                NewMeshObject("Grid").mesh = gridMesh;
            }
            gridMesh.Clear();
            gridMesh.SetVertices(verts);
            gridMesh.SetColors(colors);
            gridMesh.SetTriangles(tris, 0);
        }

        void Redraw()
        {
            verts.Clear();
            colors.Clear();
            tris.Clear();
            var zone = startZone != null ? startZone : hoverZone;
            if (zone != null) AddRect(Center(zone), zone.WorldRect.size, PathHeight * 0.5f, startColor);
            if (endZone != null) AddRect(Center(endZone), endZone.WorldRect.size, PathHeight * 0.5f, end != null ? endColor : noMoneyColor);
            var tapSize = Vector2.one * (Config.BeltWidth * 1.2f);
            var startPoint = startTap ?? hoverTap;
            if (startPoint is { } st) AddRect(st.Point, tapSize, PathHeight * 1.2f, startColor);
            if (endTap is { } et) AddRect(et.Point, tapSize, PathHeight * 1.2f, endColor);
            if (Started && !done && points.Count > 1) AddRect(drawing ? path[^1] : points[^1], tapSize * 1.25f, PathHeight * 1.2f, startColor); // 잡고 이어 끌 끝 (M50-11)
            if (!gateMode && !removeMode) AddEntryArrows(); // 분류 작업대 입구
            if (!Started && !gateMode && !removeMode) AddExitArrows(); // 하차 팔레트 출구 (M54-4)

            var cost = Cost;
            var affordable = wallet.Cash.CurrentValue >= cost;
            var ending = end != null || endTap != null;
            var color = !affordable ? noMoneyColor : ending ? endColor : previewColor;
            var width = Config.BeltWidth;
            for (var i = 1; i < path.Count; i++) AddSegment(path[i - 1], path[i], width, color);
            if (selected != null)
            {
                foreach (var belt in removalBelts)
                {
                    if (belt == null) continue;
                    var line = belt.Points;
                    for (var i = 1; i < line.Count; i++) AddSegment(line[i - 1], line[i], width, noMoneyColor);
                }
            }
            previewMesh.Clear();
            previewMesh.SetVertices(verts);
            previewMesh.SetColors(colors);
            previewMesh.SetTriangles(tris, 0);

            var showCost = !gateMode && !removeMode && path.Count >= 2;
            costLabel.gameObject.SetActive(showCost);
            if (showCost)
            {
                costLabel.text = $"₩{cost:N0}";
                costLabel.color = affordable ? Color.white : noMoneyColor;
                costLabel.transform.position = (Vector2)cam.WorldToScreenPoint(path[^1]) + costOffset;
            }
            saveButton.interactable = !gateMode && !removeMode && done && affordable;
            undoButton.interactable = !gateMode && !removeMode && Started;
            beltModeButton.interactable = gateMode || removeMode;   // 지금 모드 버튼은 눌린 채(꺼짐)
            gateModeButton.interactable = !gateMode;
            if (removeModeButton != null) removeModeButton.interactable = !removeMode;
        }

        void AddRect(Vector3 center, Vector2 size, float height, Color color)
        {
            var hx = size.x * 0.5f;
            var hz = size.y * 0.5f;
            AddQuad(center + new Vector3(-hx, height, -hz), center + new Vector3(-hx, height, hz),
                center + new Vector3(hx, height, hz), center + new Vector3(hx, height, -hz), color);
        }

        void AddSegment(Vector3 a, Vector3 b, float width, Color color)
        {
            var dir = (b - a).normalized;
            if (dir == Vector3.zero) return;
            var side = Vector3.Cross(Vector3.up, dir) * (width * 0.5f);
            a -= dir * (width * 0.5f); // 꺾이는 곳이 이어지게 끝을 늘림
            b += dir * (width * 0.5f);
            var up = Vector3.up * PathHeight;
            AddQuad(a - side + up, b - side + up, b + side + up, a + side + up, color);
        }

        /// <summary>위에서 보이게 감긴 사각형 (p0 → p1 → p2 → p3, 위에서 보면 시계 방향).</summary>
        void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color color)
        {
            var i = verts.Count;
            verts.Add(p0);
            verts.Add(p1);
            verts.Add(p2);
            verts.Add(p3);
            for (var n = 0; n < 4; n++) colors.Add(color);
            tris.Add(i);
            tris.Add(i + 1);
            tris.Add(i + 2);
            tris.Add(i);
            tris.Add(i + 2);
            tris.Add(i + 3);
        }
    }
}

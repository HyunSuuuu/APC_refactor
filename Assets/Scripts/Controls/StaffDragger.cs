using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using UnityEngine;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using VContainer;

namespace APC.Controls
{
    /// <summary>
    /// 짧게 탭 = 정보 시트(`StaffInfoSheet`, M50-14). 알바 끌어다 배치 (M24-5, 콘텐츠 기획 엑셀 '배치'): 게임 화면에서 알바를 꾹 누르면(0.35초, 머리 위 링이 참 — 2026-12-01) 들어 올려 끌고, 놓은 자리의 작업 존으로 직무를 바꾼다.
    /// 하차 트럭 = 하차, 하차 팔레트 = 분류(분류 작업대가 있을 때) 또는 보관, 분류 작업대 보관함 = 분류, 색 라인 = 보관, 선반 · 상차 트럭 = 상차 (`RoleFor`).
    /// 새 물류센터(GDD 10.3): 작업 존이 아니라 **건물** 몸체에 놓는다 — 놓은 곳이 직무, 건물마다 자리 수 (`StaffService.AssignTo`).
    /// 작업 존이 아닌 곳에 놓으면 원래 자리로 돌아가고 직무는 그대로. 알바를 잡은 손가락은 조이스틱이 쓰지 않는다 (`ClaimsPointer`).
    /// M35-1에서 지웠다가 되살림 (2026-12-02, 사용자) — 명부 배치와 함께 쓴다. 직무 바꾸기는 `StaffService.Assign`(명부와 같은 길).
    /// 끄는 동안 표시 = UI 문서 11: 놓을 수 있는 구역만 초록, 손가락이 올라간 구역은 더 진하게, 알바는 손가락보다 살짝 위.
    /// `NewGame`은 씬에 놓인 것(`StaffDragUI`)을 쓰고, 없는 씬은 스스로 생긴다.
    /// </summary>
    [DefaultExecutionOrder(-50)] // 조이스틱(같은 프레임 Began)보다 먼저 손가락을 잡는다
    public sealed class StaffDragger : MonoBehaviour
    {
        [Inject] APC.Staff.ForkliftYards forkliftYards; // R3-1
        [Inject] APC.Staff.StaffTaps staffTaps; // R5-2
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Characters.PlayerMover playerMover;
        [Inject] APC.Core.Registry<SharedStorage> sharedStorages; // 분류 테이블이 있으면 팔레트 = 스캔 (M58)
        [Inject] APC.Site.FullMap fullMap; // 전체 맵에만 (R14) — 바닥 표시를 맨 아래로
        [Inject] APC.Core.Registry<PlacedObject> placedObjects; // 새 물류센터의 건물 (GDD 10.3)
        [Inject] SiteGrid siteGrid;
        [Inject] TrainingDesk trainingDesk; // 교육장에 놓으면 고르는 창 (GDD 10.6)
        CenterRules centerRules;
        const float BesideRadius = 8f; // 12m 건물 한가운데에서도 바깥이 닿게 (m)
        const int NoPointer = int.MinValue;
        const float PickRadiusPx = 60f; // 알바 화면 위치(가슴 높이)에서 이 반경 안을 누르면 잡는다 `임시`
        const float HoldSeconds = 0.35f; // 꾹 누르기 (2026-12-01 — 화면 이동 · 조이스틱과 겹치지 않게) `임시`
        const float HoldSlopPx = 20f;    // 누르는 동안 이만큼 넘게 움직이면 잡기 취소 (화면 이동 · 조이스틱으로) `임시`
        const float RingSizePx = 96f;    // 1920 높이 기준 버퍼링 링 지름
        const float PullToCamera = 30f;  // 화면 자리는 그대로 두고 카메라 쪽으로 당김 (직교 카메라) — 벽 · 선반(12.55m) · 그 용량 글자보다 앞에 보이게 (2026-12-13 사용자). 카메라 뒤까지 가므로 CameraRig.OrthographicNear와 짝

        const float LiftPx = 90f;        // 끄는 알바 발 = 손가락보다 화면에서 이만큼 위 (1920 높이 기준) — 손가락이 알바를 가리지 않게 (UI 문서 11) `임시`

        static StaffDragger instance;
        int pointerId = NoPointer;
        StaffWorker dragged;
        Vector3 startPosition;
        Vector3 lastGround; // 손가락 바로 아래 바닥 = 직무가 바뀌는 자리 = 놓으면 설 자리

        // 꾹 누르는 중 (아직 안 잡음 — 손가락을 차지하지 않아 움직이면 화면 이동 · 조이스틱이 쓴다)
        int holdPointer = NoPointer;
        StaffWorker holdWorker;
        Vector2 holdStart;
        float holdTime;
        [Header("화면 표시 — 비우면 코드가 만든다")]
        [SerializeField] UnityEngine.UI.Image ring;
        FloorMarks marks;   // 끄는 동안 놓을 수 있는 자리 전부 (2026-12-14 사용자)
        Transform dropSpot; // 지금 놓으면 설 바닥 (손가락 밑)
        Visuals.DecalBatch.Decal dropDecal;
        [SerializeField] TMPro.TextMeshProUGUI roleLabel; // 끄는 동안 작업 존 위면 머리 위에 바뀔 직무 이름 (2026-12-05)

        /// <summary>그 손가락을 알바 끌기가 쓰고 있는가 (조이스틱이 건너뛴다).</summary>
        public static bool ClaimsPointer(int id) => instance != null && instance.pointerId == id;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // 씬을 다시 열면(세이브 지우고 다시 시작) 옛 씬과 함께 지워지고 AfterSceneLoad는 다시 안 불린다 (2026-12-03)
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Create();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Create();

        static void Create()
        {
            if (instance != null || Spawn.Resolver == null) return; // 게임 컨테이너가 있는 씬만 (R2-5: 옛 GameManager.Instance)
            instance = new GameObject(nameof(StaffDragger)).AddComponent<StaffDragger>();
            Spawn.Inject(instance.gameObject); // R2-5 (Awake는 주입값을 안 씀)
        }

        void Awake() => instance = this; // 씬에 놓인 것이 있으면 Create가 새로 안 만든다

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            var gm = gameManager;
            if (gm == null || gm.IsGameplayInputBlocked || Camera.main == null)
            {
                CancelHold();
                Cancel();
                return;
            }
            if (dragged != null) Track();
            else if (holdWorker != null) TrackHold();
            else TryBegin();
        }

        /// <summary>누른 채 버티면 링이 차고, 다 차면 잡는다. 움직이거나 떼면 취소.</summary>
        void TrackHold()
        {
            // 짧게 탭 (안 움직이고 떼면) = 정보 시트, 보기만 (M50-14)
            if (PointerInput.TryGet(holdPointer, out var tap) && tap.IsEnding && holdWorker != null && holdTime < HoldSeconds
                && Vector2.Distance(tap.Position, holdStart) <= HoldSlopPx)
            {
                staffTaps.Tap(holdWorker); // 정보 시트 + 카메라 따라가기는 UI.StaffInfoSheet (R5-2)
                CancelHold();
                return;
            }
            if (!PointerInput.TryGet(holdPointer, out var pointer) || pointer.IsEnding || holdWorker == null || holdWorker.Fired || holdWorker.OffDuty
                || Vector2.Distance(pointer.Position, holdStart) > HoldSlopPx)
            {
                CancelHold();
                return;
            }
            holdTime += Time.unscaledDeltaTime;
            ShowRing(holdWorker, holdTime / HoldSeconds);
            if (holdTime < HoldSeconds) return;

            var worker = holdWorker;
            CancelHold();
            pointerId = pointer.Id; // 이제부터 이 손가락은 알바 끌기 차지 (조이스틱 · 카메라가 놓는다)
            dragged = worker;
            startPosition = worker.transform.position;
            lastGround = startPosition;
            worker.BeginDrag();
        }

        void CancelHold()
        {
            holdPointer = NoPointer;
            holdWorker = null;
            holdTime = 0f;
            HideRing();
        }

        void HideRing()
        {
            if (ring != null) ring.gameObject.SetActive(false);
            if (roleLabel != null) roleLabel.gameObject.SetActive(false);
        }

        static readonly Color ZoneColor = new(0.3f, 0.8f, 0.5f, 1f);  // 놓을 수 있는 구역 (UI 문서 11)
        static readonly Color HoverColor = new(0.1f, 0.62f, 0.32f, 1f); // 손가락이 올라간 구역 = 더 진하게
        const float ZoneFill = 0.3f, HoverFill = 0.7f; // 안쪽 칠 진하기 `임시`
        static readonly StaffRole[] DropRoles = { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick };

        /// <summary>끄는 동안 바닥에: 놓을 수 있는 구역만 초록, 손가락이 올라간 구역은 더 진하게 + 놓일 지점에 원판. 못 놓는 구역은 아무 표시도 없다.</summary>
        void ShowDropZones(bool canDrop)
        {
            if (marks == null)
            {
                marks = FloorMarks.Create(transform, database.Logistics.BeltOverlayMaterial, fullMap != null);
                dropSpot = new GameObject("DropSpot").transform;
                dropSpot.SetParent(transform, false);
                dropSpot.localScale = new Vector3(0.9f, 0.1f, 0.9f); // 원판 윗면 y = 크기 y
                dropDecal = Visuals.DecalBatch.AddRing(dropSpot);
                if (dropDecal != null) dropDecal.Color = DropColor;
            }
            var open = 0; // 놓을 수 있는 직무 — 구역마다 세지 않게 프레임에 한 번만
            foreach (var role in DropRoles) if (CanTake(role)) open |= 1 << (int)role;
            marks.Clear();
            if (fullMap.IsCenter())
            {
                foreach (var placed in placedObjects)
                    if (StaffService.RoleAt(placed.Id) != null && (placed == dragged.Post || staffService.FreeSeats(placed) > 0)) MarkZone(Rules.BodyOf(placed)); // 가득 찬 건물은 표시 안 함
            }
            else foreach (var zone in interactionZones)
            {
                var role = RoleFor(zone, dragged);
                if (role == null || (open & 1 << (int)role.Value) == 0) continue;
                MarkZone(zone.WorldRect);
            }
            if (CanBoardForklift(dragged))
            {
                foreach (var rect in forkliftYards.BoardRects()) MarkZone(rect);
            }
            marks.Apply();
            var pull = -Camera.main.transform.forward * PullToCamera; // 끄는 알바처럼 당겨 높은 선반 뒤의 자리도 보이게
            marks.transform.position = pull;
            marks.gameObject.SetActive(true);
            dropSpot.position = lastGround + pull;
            dropSpot.gameObject.SetActive(canDrop);

            void MarkZone(Rect rect)
            {
                var hover = canDrop && rect.Contains(new Vector2(lastGround.x, lastGround.z));
                marks.Add(rect, hover ? HoverColor : ZoneColor, hover ? HoverFill : ZoneFill);
            }
        }

        void HideDropZones()
        {
            if (marks == null) return;
            marks.gameObject.SetActive(false);
            dropSpot.gameObject.SetActive(false);
        }

        /// <summary>알바 머리 위 화면 위치에 채워지는 링 (씬에 없으면 처음 쓸 때 만든다 — 텍스처는 코드로 그린 고리).</summary>
        void ShowRing(StaffWorker worker, float progress)
        {
            if (ring == null)
            {
                var canvasGo = new GameObject("StaffHoldRing", typeof(Canvas));
                canvasGo.transform.SetParent(transform, false);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                var imageGo = new GameObject("Ring", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                imageGo.transform.SetParent(canvasGo.transform, false);
                ring = imageGo.GetComponent<UnityEngine.UI.Image>();
                ring.type = UnityEngine.UI.Image.Type.Filled;
                ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
                ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
                ring.fillClockwise = true;
                ring.raycastTarget = false;
                var labelGo = new GameObject("Role", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                labelGo.transform.SetParent(canvasGo.transform, false);
                roleLabel = labelGo.GetComponent<TMPro.TextMeshProUGUI>();
                roleLabel.alignment = TMPro.TextAlignmentOptions.Bottom;
                var bold = System.Array.Find(Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>(), f => f.name == "TmoneyRoundWindExtraBold SDF"); // 씬 UI가 이미 불러 둔 굵은 한글 폰트
                if (bold != null) roleLabel.font = bold;
                else roleLabel.fontStyle = TMPro.FontStyles.Bold; // 못 찾으면 TMP 기본(SUITE)을 굵게
                roleLabel.outlineWidth = 0.25f;
                roleLabel.outlineColor = Color.black;
                roleLabel.raycastTarget = false;
                var labelRect = roleLabel.rectTransform; // 아래 가운데가 알바 머리 위 (ShowDropTarget)
                labelRect.pivot = new Vector2(0.5f, 0f);
                labelRect.sizeDelta = new Vector2(600f, 120f);
            }
            if (ring.sprite == null) ring.sprite = RingSprite();
            ring.color = HoldColor;
            roleLabel.gameObject.SetActive(false);
            var screen = Camera.main.WorldToScreenPoint(worker.transform.position + Vector3.up * 2.4f);
            var rect = ring.rectTransform;
            rect.position = screen;
            var size = RingSizePx * Screen.height / 1920f;
            rect.sizeDelta = new Vector2(size, size);
            ring.fillAmount = Mathf.Clamp01(progress);
            ring.gameObject.SetActive(true);
        }

        static readonly Color HoldColor = new(1f, 0.85f, 0.2f, 0.95f);
        const float HeadHeight = 3.2f; // 직무 이름 아래끝 = 발에서 이만큼 위 — 손가락에 안 가리게 머리보다 위로 (2026-12-14 사용자, 옛 2m) `임시`
        const float RoleFontPx = 72f;  // 1920 높이 기준 직무 이름 크기 (2026-12-14 사용자, 옛 40) `임시`
        static readonly Color DropColor = new(0.3f, 1f, 0.4f, 0.95f);

        /// <summary>지금 파트(사무실 전이면 오전)에 그 직무 빈자리가 있는가.</summary>
        bool HasSlotNow(StaffRole role)
        {
            var part = partService != null ? Mathf.Max(1, partService.Part.CurrentValue) : 1;
            return staffService.HasSlot(role, part);
        }

        /// <summary>끌고 있는 알바를 그 직무 구역에 놓을 수 있는가 — 같은 직무거나, 열린 직무에 빈자리가 있을 때 (못 놓으면 제자리로).</summary>
        bool CanTake(StaffRole role) => role == dragged.Role || (staffService.IsRoleOpen(role) && HasSlotNow(role));

        /// <summary>끄는 동안: 지금 놓으면 일할 작업 존 위면 알바 머리 위에 초록 직무 이름, 아니면 숨김.</summary>
        void ShowDropTarget()
        {
            var at = fullMap.IsCenter() ? BuildingAt(lastGround) : null;
            var role = fullMap.IsCenter() ? (at != null ? StaffService.RoleAt(at.Id) : null) : RoleFor(InteractionZone.FindAt(interactionZones, lastGround), dragged);
            var board = role == null && CanBoardForklift(dragged) && forkliftYards.CanBoard(lastGround);
            if (role != null && (at != null ? at != dragged.Post && staffService.FreeSeats(at) <= 0 : !CanTake(role.Value))) role = null; // 자리 꽉 참 (M50-2 · GDD 10.3) = 못 놓는 구역
            ShowDropZones(role != null || board);
            if (role == null && !board)
            {
                HideRing();
                return;
            }
            if (ring == null) ShowRing(dragged, 1f); // 캔버스 · 이름표를 처음 만든다
            ring.gameObject.SetActive(false); // 링 없이 이름만 (2026-12-05 사용자)
            roleLabel.rectTransform.position = Camera.main.WorldToScreenPoint(dragged.transform.position + Vector3.up * HeadHeight);
            roleLabel.fontSize = RoleFontPx * Screen.height / 1920f;
            roleLabel.color = DropColor;
            roleLabel.text = board ? "지게차 열쇠" : database.RoleName(role.Value);
            roleLabel.gameObject.SetActive(true);
        }

        /// <summary>주차 지게차 위에 놓으면 열쇠를 받을 수 있는가 (M38-3 → M50-1: 지금 보관 · 상차 알바이고 열쇠가 없고 빈 열쇠가 있을 때).</summary>
        bool CanBoardForklift(StaffWorker worker) =>
            worker != null && StaffDuty.CanHoldKey(worker.Role) && !worker.HasKey && staffService.HasFreeForklift;

        static Sprite RingSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "StaffHoldRing", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center; // 0 가운데 · 1 가장자리
                    var a = Mathf.Clamp01((1f - d) * size * 0.5f) * Mathf.Clamp01((d - 0.62f) * size * 0.5f); // 바깥 · 안쪽 가장자리를 1px 부드럽게
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        void TryBegin()
        {
            var staff = staffService;
            if (staff == null) return;
            var camera = Camera.main;
            foreach (var pointer in PointerInput.Active)
            {
                if (pointer.Phase != TouchPhase.Began || UiHitTest.IsOverUi(pointer.Position)) continue;
                StaffWorker best = null;
                var bestDistance = PickRadiusPx;
                if (playerMover != null) // 내 캐릭터가 더 가까우면 알바를 고르지 않는다 (정보 시트를 닫으려고 누름, 2026-12-30 사용자)
                    bestDistance = Mathf.Min(bestDistance, Vector2.Distance(camera.WorldToScreenPoint(playerMover.transform.position + Vector3.up), pointer.Position));
                foreach (var worker in staff.Workers)
                {
                    if (worker == null || worker.Fired || worker.OffDuty || worker.Commute.Flying) continue; // 퇴근한 알바는 못 잡음 (M26-2)
                    var screen = camera.WorldToScreenPoint(worker.transform.position + Vector3.up);
                    if (screen.z <= 0f) continue;
                    var distance = Vector2.Distance(screen, pointer.Position);
                    if (distance >= bestDistance) continue;
                    best = worker;
                    bestDistance = distance;
                }
                if (best == null) continue;
                // 바로 잡지 않고 꾹 누르기 시작 (손가락은 아직 차지하지 않음)
                holdPointer = pointer.Id;
                holdWorker = best;
                holdStart = pointer.Position;
                holdTime = 0f;
                ShowRing(best, 0f);
                return;
            }
        }

        void Track()
        {
            if (!PointerInput.TryGet(pointerId, out var pointer))
            {
                Drop();
                return;
            }
            if (cameraRig != null) cameraRig.DragEdgePan(pointer.Position); // 화면 가장자리면 화면을 민다 (2026-12-13 사용자)
            if (TryGround(pointer.Position, out var ground))
            {
                lastGround = ground;
                if (TryGround(pointer.Position + Vector2.up * (LiftPx * Screen.height / 1920f), out var lifted)) ground = lifted;
                dragged.DragTo(ground - Camera.main.transform.forward * PullToCamera);
            }
            ShowDropTarget();
            if (pointer.IsEnding) Drop();
        }

        void Drop()
        {
            var worker = dragged;
            var at = fullMap.IsCenter() ? BuildingAt(lastGround) : null;
            var role = fullMap.IsCenter() ? null : RoleFor(InteractionZone.FindAt(interactionZones, lastGround), worker);
            Transform forklift = null;
            // 주차 지게차 위에 놓으면 열쇠 + 그 자리에서 탐 (M38-3 → M50-1: 보관 · 상차 알바만, 직무 그대로)
            var board = role == null && CanBoardForklift(worker) && forkliftYards.TryBoard(lastGround, out forklift);
            if (worker != null)
            {
                worker.DragTo(lastGround); // 당긴 자리에서 바닥으로 내려놓는다
                if (forklift != null)
                {
                    worker.DragTo(forklift.position);
                    worker.transform.rotation = forklift.rotation;
                }
                else if (at != null && StaffNav.Ensure(siteGrid) is { } nav && nav.TrySnap(lastGround, out var beside, BesideRadius)) worker.DragTo(beside); // 건물 모형 속에 놓으면 옆 바닥으로 — 안 그러면 길을 못 찾는다
                worker.EndDrag();
                // 명부와 같은 길로 바꾼다 (명부 갱신 · 빈 지게차 확인). 같은 직무면 그대로 일하러 간다
                var assigned = at != null ? at.Id == CenterMap.Training ? trainingDesk.Ask(worker, at) : staffService.AssignTo(worker, at) : board ? staffService.ToggleKey(worker)
                    : role.HasValue && (role.Value == worker.Role || staffService.Assign(worker, role.Value));
                if (!assigned) worker.DragTo(startPosition); // 작업 자리가 아니거나 못 바꾸면 제자리로
            }
            dragged = null;
            pointerId = NoPointer;
            HideRing();
            HideDropZones();
            if (cameraRig != null) cameraRig.EndDragPan();
        }

        void Cancel()
        {
            if (dragged == null) return;
            dragged.DragTo(startPosition);
            dragged.EndDrag();
            if (cameraRig != null) cameraRig.EndDragPan();
            dragged = null;
            pointerId = NoPointer;
            HideRing();
            HideDropZones();
        }

        static bool TryGround(Vector2 screen, out Vector3 ground)
        {
            var ray = Camera.main.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out var enter))
            {
                ground = ray.GetPoint(enter);
                return true;
            }
            ground = default;
            return false;
        }

        CenterRules Rules => centerRules ??= new CenterRules(database, placedObjects);

        /// <summary>새 물류센터: 그 바닥에 몸체가 있는, 알바를 놓을 수 있는 건물.</summary>
        PlacedObject BuildingAt(Vector3 ground)
        {
            foreach (var placed in placedObjects)
                if (StaffService.RoleAt(placed.Id) != null && Rules.BodyOf(placed).Contains(new Vector2(ground.x, ground.z))) return placed;
            return null;
        }

        /// <summary>그 존에서 하는 일의 직무. 작업 존이 아니면 null.</summary>
        StaffRole? RoleFor(InteractionZone zone, StaffWorker worker)
        {
            switch (zone)
            {
                case StorageZone storage when storage.Storage != null:
                    return storage.Storage.Kind switch
                    {
                        StorageKind.Pallet => SharedStorage.HasSortTable(sharedStorages) ? StaffRole.Scan : StaffRole.Sort, // 팔레트에서 나르는 직무 (M58)
                        StorageKind.Scan => StaffRole.Scan,
                        StorageKind.Sorted or StorageKind.Transfer => StaffRole.Sort,
                        _ => null,
                    };
                case APC.Rail.PlatformZone: // 성 맵 승강장도 보관이 나른다
                    return StaffRole.Sort;
                case ShelfZone:
                    return StaffRole.Pick; // 선반 = 상차 (2026-12-11 — 선반 → 트럭 바로, 옛 운반 M45-2)
                case TruckLoadZone:
                    return StaffRole.Pick;
                case TruckPickupZone:
                    return StaffRole.Unload;
                default:
                    return null;
            }
        }
    }
}

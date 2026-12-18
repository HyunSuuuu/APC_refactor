using System;
using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using APC.Site;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 계약 PC 팝업의 `모듈` 탭 (GDD 4.4): 6 × 4 부지 미니맵에서 하차 · 보관 · 반품 · 스캔 칸을 끌어다 놓거나, 눌러 고른 뒤 다른 칸을 눌러 자리를 바꾼다.
    /// 고른 모듈은 [회전]으로 90°씩 돌린다. 빈 공간에 놓으면 이동, 옮길 수 있는 모듈에 놓으면 서로 교체, 그 밖(고정 · 잠긴 칸 · 부지 밖)은 실패(흔들림 + 사유).
    /// 하차 모듈은 트럭이 들어오는 변(모듈 로컬 −x)이 **부지 바깥**을 보는 자리 · 방향만 된다 (M20-3).
    /// 바꾼 내용은 미니맵에만 쌓아 두고 **[적용]을 누르면** SiteGrid에 적용한다. 적용하지 않고 닫으면 확인창(ConfirmDiscard) → [확인]이면 버린다 (2026-11-26).
    /// [되돌리기] = 마지막으로 적용한(또는 팝업을 열었을 때) 배치로.
    /// 옮기거나 돌린 모듈(맞바꾸는 상대 포함)에 걸친 컨베이어 벨트는 옮길 때 안내하고, 적용할 때 철거 · 전액 환불 (GDD 7.10, M18-4).
    /// 화면 구성(시안 module_placement_ui_mobile, 가로 · 세로)은 ModulePanel.Layout.cs.
    /// </summary>
    public sealed partial class ModulePanel : MonoBehaviour
    {
        [Inject] APC.Staff.ForkliftYards forkliftYards; // R3-1
        [Inject] APC.Core.Registry<APC.Staff.StaffWorker> staffWorkers; // R3-1
        [Inject] APC.Core.Registry<APC.Site.PlacedObject> placedObjects; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.BeltJunction> beltJunctions; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] Core.GameSave save; // R2-5
        // 칸 지도 범위 = 마지막 장까지 열리는 칸 (M28-2, 5 × 5 — 오른쪽 · 아래로 넓어져 행 1 ~ 5, M52-4). 장이 없으면 옛 6 × 4 (보관함은 독립 패널)
        RectInt SiteRect
        {
            get
            {
                var db = database != null ? database : FindFirstObjectByType<GameManager>(FindObjectsInactive.Include) is { } gm ? gm.Database : null; // 주입 전(편집 화면)은 씬의 GameManager에서
                var site = db != null ? db.Site : null;
                return site != null && site.Stages.Count > 0 ? site.StageBounds(site.Stages.Count) : new RectInt(1, 1, 6, 4);
            }
        }

        int Columns => SiteRect.xMax - 1;
        int MinRow => SiteRect.yMin;
        int MaxRow => SiteRect.yMax - 1;
        bool HasShop => siteExpansion != null && database.Site.Stages.Count > 0;

        [SerializeField, Tooltip("칸 템플릿 (꺼진 채). 위치 = (1,1) 칸")] ModuleCell cellTemplate;
        [SerializeField, Tooltip("칸 간격 (px)")] Vector2 cellStep = new(210f, 160f);
        [SerializeField] Button resetButton;
        [SerializeField, Tooltip("옛 [회전] 버튼 (있으면 숨김 — [회전]은 설명 카드 안)")] Button rotateButton;
        [SerializeField, Tooltip("[배치 적용]. 비워 두면 [되돌리기]를 복사해 만든다 (자리 · 색은 Layout)")] Button applyButton;
        [SerializeField] TMP_Text reasonLabel;

        [Header("색")]
        [SerializeField] Color emptyColor = new(0.96f, 0.95f, 0.92f);
        [SerializeField] Color fixedColor = new(0.38f, 0.35f, 0.33f);
        [SerializeField] Color returnsColor = new(0.55f, 0.62f, 0.8f);
        [SerializeField] Color inboundColor = new(0.85f, 0.62f, 0.35f);
        [SerializeField] Color scanColor = new(0.45f, 0.7f, 0.62f);
        [SerializeField, Tooltip("보관 구역 칸 색 — 모든 보관 구역 같은 색 (M33-3)")] Color storageColor = new(0.55f, 0.36f, 0.2f);
        [SerializeField] Color lockedColor = new(0.55f, 0.55f, 0.55f, 0.45f);
        [SerializeField] Color darkText = new(0.25f, 0.22f, 0.2f);
        [SerializeField, Tooltip("고른 칸 크기")] float selectedScale = 1.04f;
        [SerializeField, Tooltip("상 · 하차장 차량 출입구 쪽 안쪽 영역 색")] Color truckBarColor = new(0.88f, 0.14f, 0.18f, 1f);
        [SerializeField, Min(1f), Tooltip("출입구 안쪽 영역 최소 두께 (px, 칸 내부)")] float truckBarThickness = 4f;

        // 시안 색 (칸 글자 · 테두리)
        static readonly Color EmptyText = new(0.52f, 0.45f, 0.36f);         // #85725c
        static readonly Color LockedText = new(0.29f, 0.27f, 0.25f);        // #4a4540
        static readonly Color EmptyBorder = new(0.78f, 0.70f, 0.58f);       // #c7b393
        static readonly Color FixedBorder = new(0.25f, 0.22f, 0.21f);       // #3f3935
        static readonly Color LockedBorder = new(0.47f, 0.44f, 0.42f, 0.6f); // stone-500/60
        static readonly Color ModuleBorder = new(0f, 0f, 0f, 0.15f);
        static readonly Color SelectedRing = new(0.96f, 0.62f, 0.04f);      // #f59e0b
        static readonly Color TargetRing = new(0.85f, 0.47f, 0.02f);        // #d97706
        static readonly Color PlacingBorder = new(0.88f, 0.18f, 0.20f, 1f);     // 배치중 점선 테두리 (붉은색)
        static readonly Color RoadColor = new(0.89f, 0.84f, 0.74f, 0.35f);  // #e3d6bd / 35%
        static readonly Color RoadText = new(0.70f, 0.62f, 0.49f, 0.6f);    // #b39d7c / 60%
        static readonly Color RoadBorder = new(0.80f, 0.72f, 0.59f, 0.45f); // #cbb896 / 45%

        // 모듈 로컬 −x(트럭 쪽)가 회전 0/90/180/270에서 가리키는 칸 방향 (x = 열, y = 행) — SiteLayout 회전 규칙: 0 = 서, 90 = 북, 180 = 동, 270 = 남
        static readonly Vector2Int[] TruckSide = { Vector2Int.left, Vector2Int.down, Vector2Int.right, Vector2Int.up };
        // 사무실 방 문(모듈 로컬 −z, Wall_door)이 회전 0/90/180/270에서 가리키는 칸 방향 (M36-2 D2)
        static readonly Vector2Int[] DoorSide = { Vector2Int.up, Vector2Int.left, Vector2Int.down, Vector2Int.right };
        static readonly Color DoorBarColor = new(0.35f, 0.75f, 1f); // 문 쪽 막대 `임시`

        readonly Dictionary<Vector2Int, ModuleCell> cells = new();
        readonly List<ModuleCell> invCells = new();
        readonly Dictionary<Vector2Int, SiteModule> staged = new();
        readonly Dictionary<Vector2Int, SiteModule> original = new();
        readonly Dictionary<SiteModule, int> stagedYaw = new();
        readonly Dictionary<SiteModule, int> originalYaw = new();
        readonly HashSet<Vector2Int> siteCells = new();
        readonly Dictionary<Vector2Int, Data.SiteLayout.ModulePlacement> cellPlacement = new(); // 잠긴 칸 이름 · 해금 조건
        // 보관함 (M28-2): 산 구역을 독립 보관함 패널에서 골라 빈 칸에 놓으면 [적용] 때 지어진다
        readonly List<string> stagedInventory = new();
        readonly Dictionary<Vector2Int, (string id, int yaw)> placing = new();
        readonly HashSet<SiteModule> stagedReturn = new();
        Vector2Int? selected; // 고른 도면 칸 (아무 칸 — 설명 카드). 옮길 수 있는 모듈이면 다음 탭 = 그 칸으로 이동, [회전] 가능
        string selectedInventory; // 고른 보관함 구역 id
        const bool showUnlockedOnly = true; // 해금된 구역만 보기 고정
        bool inventoryOpen => selected == null; // 평소엔 보관함, 도면 칸을 고른 동안만 설명 카드 (M33-4, 토글 버튼 없음)
        Tween reasonTween;
        bool built;
        IDisposable shopSub;

        // 칸 배치: 스크롤 도면 안 (Layout). portrait = 책상 팝업의 화면 방향 플래그
        Transform gridParent;
        Vector2 gridOrigin, gridStep, gridSize;
        bool portrait;
        Transform hint;
        TMP_Text applyLabel;

        // 확인창 (하이어라키 배치)
        [Header("하이어라키 참조 — 확인창")]
        [SerializeField] GameObject confirm;
        [SerializeField] Button confirmCancelButton;
        [SerializeField] Button confirmOkButton;
        Action onDiscard;
        Action onDiscardCancel;

        void Awake() => Build();

        void OnDestroy()
        {
            shopSub?.Dispose();
            shopSub = null;
        }

        /// <summary>
        /// [배치 적용] · 화면 구성 UI를 만든다 (한 번만). ContractPopup.Awake가 화면(가로 · 세로)마다 부른다.
        /// </summary>
        public void Build()
        {
            if (built) return;
            built = true;
            if (applyButton != null)
            {
                applyLabel = applyButton.GetComponentInChildren<TMP_Text>(true);
                applyButton.onClick.AddListener(ApplyNow);
            }
            if (resetButton != null) resetButton.onClick.AddListener(ResetArrangement);
            hint = transform.Find("Hint");

            BindSheetUi();
            BindConfirm();
            gridParent = transform; // Layout 전 임시
            gridOrigin = cellTemplate.Rect.anchoredPosition;
            gridStep = cellStep;
            gridSize = cellTemplate.Rect.sizeDelta;
        }

        /// <summary>팝업을 열 때: 지금 부지 배치를 미니맵에 옮겨 둔다.</summary>
        public void Begin()
        {
            var grid = siteGrid;
            if (grid == null) return;
            Build();
            FlushPending(); // 닫히지 않고 다시 열린 경우에도 저장한 배치는 짓고 시작
            if (shopSub == null && HasShop)
                shopSub = siteExpansion.OnShopChanged.Subscribe(_ => SyncShopInventory());
            EnsureCells();
            original.Clear();
            originalYaw.Clear();
            foreach (var cell in cells.Keys)
            {
                var module = grid.ModuleAt(cell);
                original[cell] = module;
                if (module != null) originalYaw[module] = SiteGrid.YawOf(module);
            }
            ResetArrangement();
            zoomScale = 1f;
            reasonLabel.gameObject.SetActive(false);
            if (sheetUi != null && sheetUi.activeSelf && hasLayout) Layout(portrait, layoutHeader, layoutBottom, layoutSide);
            ScrollToStart();
        }

        // [구역] 탭에서 산 동안엔 이 페이지가 꺼져 있어 못 받음 → [배치] 탭이 켜질 때 맞춘다 (사고 바로 넘어오면 보관함이 비어 보이던 것)
        void OnEnable()
        {
            if (shopSub != null) SyncShopInventory();
        }

        void SyncShopInventory()
        {
            if (!HasShop || !gameObject.activeInHierarchy) return;
            var changed = false;
            foreach (var id in siteExpansion.Inventory())
            {
                if (stagedInventory.Contains(id) || IsPlacing(id)) continue;
                stagedInventory.Add(id);
                changed = true;
            }
            if (changed) Render();
        }

        bool IsPlacing(string id)
        {
            foreach (var pair in placing)
            {
                if (pair.Value.id == id) return true;
            }
            return false;
        }

        /// <summary>적용하지 않은 배치 변경이 있는가 (자리 · 방향).</summary>
        public bool HasChanges => !forkliftYards.Closing && UnsavedChanges() > 0; // 지게차 반납을 기다리는 배치는 이미 적용한 것으로

        // 저장해 둔 배치 (2026-12-13 사용자): [적용]은 배치만 기억하고, 창을 닫을 때(ContractPopup.CloseThen → FlushPending) 부지에 짓는다 —
        // 창이 열린 채 바뀌면 창이 안 가린 곳이 빈 칸으로 보였다. null = 저장한 것 없음
        Dictionary<Vector2Int, SiteModule> pendingStaged;
        Dictionary<SiteModule, int> pendingYaw;
        HashSet<SiteModule> pendingReturn;
        Dictionary<Vector2Int, (string id, int yaw)> pendingPlacing;
        string pendingSignature;
        static readonly HashSet<string> PendingPlaceIds = new();

        /// <summary>[적용]으로 저장했고 창을 닫으면 지어질 보관함 구역 (튜토리얼 배치 단계가 지은 것으로 본다).</summary>
        public static bool IsPendingPlace(string id) => PendingPlaceIds.Contains(id);

        /// <summary>저장한 배치 뒤로 바뀐 것 수 — 저장한 그대로면 0.</summary>
        int UnsavedChanges() => pendingStaged != null && Signature() == pendingSignature ? 0 : CountChanges();

        string Signature()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var pair in staged) sb.Append(pair.Key).Append(pair.Value != null ? pair.Value.GetInstanceID() : 0).Append(pair.Value != null && stagedYaw.TryGetValue(pair.Value, out var yaw) ? yaw : -1).Append(';');
            foreach (var pair in placing) sb.Append(pair.Key).Append(pair.Value.id).Append(pair.Value.yaw).Append(';');
            foreach (var module in stagedReturn) sb.Append(module != null ? module.GetInstanceID() : 0).Append(',');
            return sb.ToString();
        }

        /// <summary>창을 닫을 때: 저장한 배치를 부지에 짓고 세이브한다 (닫기 확인창에서 버린 뒤 바꾼 것은 빠짐).</summary>
        public void FlushPending()
        {
            if (pendingStaged == null) return;
            Restore(staged, pendingStaged);
            Restore(stagedYaw, pendingYaw);
            stagedReturn.Clear();
            stagedReturn.UnionWith(pendingReturn);
            Restore(placing, pendingPlacing);
            ClearPending();
            Apply();
            GameSave.PlacementSaved(save, "module");
        }

        void ClearPending()
        {
            pendingStaged = null;
            pendingYaw = null;
            pendingReturn = null;
            pendingPlacing = null;
            pendingSignature = null;
            PendingPlaceIds.Clear();
        }

        /// <summary>
        /// 적용하지 않은 채 닫으려 할 때 (ContractPopup.Close): "반영되지 않습니다" 확인창. [확인] = 바꾼 배치를 버리고 onConfirm, [취소] = onCancel 후 창만 닫음.
        /// </summary>
        public void ConfirmDiscard(System.Action onConfirm, System.Action onCancel = null)
        {
            if (confirm == null) { onConfirm?.Invoke(); return; }
            BindConfirm(); // 가로 · 세로 패널이 확인창 하나를 같이 써서, 띄우는 패널이 버튼을 다시 잡는다 (2026-12-02 — 세로에서 [확인]이 다른 패널로 가 아무 일 없던 버그)
            onDiscard = onConfirm;
            onDiscardCancel = onCancel;
            confirm.transform.SetAsLastSibling();
            confirm.SetActive(true);
            var box = confirm.transform.GetChild(0);
            box.DOKill(true);
            box.localScale = Vector3.one * 0.85f;
            box.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(confirm);
        }

        /// <summary>[적용]: 미니맵 배치를 실제 부지에 적용하고, 그 배치를 새 기준(되돌리기 대상)으로 삼는다.</summary>
        void ApplyNow()
        {
            if (forkliftYards.Closing)
            {
                ShowReason("지게차를 구역에 세우는 중이에요 — 끝나면 배치가 적용돼요", 2f);
                return;
            }
            var changes = UnsavedChanges();
            if (changes == 0) return;
            if (BlockedDoor() is { } blocked)
            {
                Fail(cells[blocked], "방 문이 부지 밖 · 잠긴 칸을 보고 있어요"); // 외벽 쪽 변은 방 벽(문 포함)이 꺼져 방이 막힘 (SiteWalls.ShowOfficeWalls)
                return;
            }
            // 옛 '방 벽에 갇힌 칸' 검사(EnclosedCell) 삭제 (2026-12-12 사용자) — 방마다 둘레 복도(약 1.3m)가 있어 방 칸으로도 지나간다
            if (DeferForForklifts(changes)) return;
            pendingStaged = new Dictionary<Vector2Int, SiteModule>(staged);
            pendingYaw = new Dictionary<SiteModule, int>(stagedYaw);
            pendingReturn = new HashSet<SiteModule>(stagedReturn);
            pendingPlacing = new Dictionary<Vector2Int, (string id, int yaw)>(placing);
            pendingSignature = Signature();
            PendingPlaceIds.Clear();
            foreach (var pair in placing) PendingPlaceIds.Add(pair.Value.id);
            Render();
            ShowReason($"모듈 배치 {changes}건을 저장했어요 — 창을 닫으면 바뀌어요", 1.8f);
        }

        /// <summary>
        /// 지게차 구역을 보관함으로 치울 때 (2026-12-10 사용자): 모든 열쇠 반납(지게차 알바 → 대기실) → 탄 알바가 배달 뒤 구역에 다 세우면
        /// 이번 배치를 통째로 적용한다 (구역 치우기 → 그 칸에 올린 구역 짓기). 기다리는 동안 미니맵은 바꾼 배치 그대로, [적용]은 막는다.
        /// </summary>
        // shortcut: 기다리는 중 게임을 끄면 이번 배치는 저장 안 됨, 반납 중 재시작 처리가 필요해지면 저장에 대기 배치를 넣는다
        bool DeferForForklifts(int changes)
        {
            SiteModule yardModule = null;
            foreach (var module in stagedReturn)
            {
                if (module != null && module.GetComponentInChildren<Staff.ForkliftYard>(true) != null) yardModule = module;
            }
            if (yardModule == null) return false;
            staffService?.ReturnAllKeys();
            if (Staff.StaffWorker.CountRiding(staffWorkers) == 0) return false; // 탄 알바가 없으면 바로 적용
            Staff.ForkliftYard.Close(yardModule);

            var savedStaged = new Dictionary<Vector2Int, SiteModule>(staged);
            var savedYaw = new Dictionary<SiteModule, int>(stagedYaw);
            var savedReturn = new HashSet<SiteModule>(stagedReturn);
            var savedPlacing = new Dictionary<Vector2Int, (string id, int yaw)>(placing);
            ShowReason("지게차를 모두 구역에 세우면 배치가 적용돼요", 2.5f);
            Observable.EveryUpdate()
                .Where(_ => Staff.StaffWorker.CountRiding(staffWorkers) == 0)
                .Take(1)
                .Subscribe(_ =>
                {
                    Restore(staged, savedStaged);
                    Restore(stagedYaw, savedYaw);
                    stagedReturn.Clear();
                    stagedReturn.UnionWith(savedReturn);
                    Restore(placing, savedPlacing);
                    Apply();
                    if (gameObject.activeInHierarchy)
                    {
                        Begin();
                        ShowReason($"모듈 배치 {changes}건을 적용했어요", 1.5f);
                    }
                    GameSave.PlacementSaved(save, "module");
                })
                .AddTo(this);
            return true;
        }

        void Restore<TKey, TValue>(Dictionary<TKey, TValue> target, Dictionary<TKey, TValue> source)
        {
            target.Clear();
            foreach (var pair in source) target[pair.Key] = pair.Value;
        }

        /// <summary>미니맵 배치를 실제 부지에 적용한다 (바뀐 모듈만 옮겨지거나 돌아감).</summary>
        void Apply()
        {
            var grid = siteGrid;
            if (grid == null || staged.Count == 0) return;

            // 옮기거나 회수하기 전에: 걸친 구간 + 끊기는 구간(M40-6), 위 물건은 처음 하차 팔레트로(모듈과 같이 옮겨짐), 지점 값까지 전액 환불
            var belts = new List<ConveyorBelt>();
            var junctions = new List<BeltJunction>();
            ConveyorBelt.CollectRemoval(conveyorBelts, beltJunctions, BeltsOnMoved(), belts, junctions);
            wallet.Add(ConveyorBelt.Remove(belts, junctions, 1f));

            foreach (var module in stagedReturn)
            {
                if (module != null) grid.ReturnModuleToEmpty(module);
            }

            var arrangement = new Dictionary<SiteModule, (Vector2Int, int)>();
            var assignedModules = new HashSet<SiteModule>();
            foreach (var pair in staged)
            {
                if (pair.Value == null) continue;
                // 여러 칸 모듈(3 × 1 사무실)은 칸마다 같은 모듈로 들어 있어 마지막 칸이 이겨 한 칸 밀렸다 (2026-12-15 버그) — 고정이라 안 옮김
                if (pair.Value.Size != Vector2Int.one) { assignedModules.Add(pair.Value); continue; }
                arrangement[pair.Value] = (pair.Key, stagedYaw[pair.Value]);
                assignedModules.Add(pair.Value);
            }

            if (stagedReturn.Count > 0)
            {
                var freeEmpties = new List<SiteModule>();
                foreach (var entry in grid.Entries)
                {
                    if (entry.instance != null && entry.instance.gameObject.activeSelf && entry.instance.Kind == SiteModule.ModuleKind.Empty && !assignedModules.Contains(entry.instance))
                        freeEmpties.Add(entry.instance);
                }
                foreach (var pair in staged)
                {
                    if (pair.Value != null || !IsOpenCell(pair.Key) || freeEmpties.Count == 0) continue;
                    var pick = 0;
                    for (var i = 0; i < freeEmpties.Count; i++)
                    {
                        if (grid.WorldToCell(freeEmpties[i].transform.position) == pair.Key)
                        {
                            pick = i;
                            break;
                        }
                    }
                    arrangement[freeEmpties[pick]] = (pair.Key, 0);
                    freeEmpties.RemoveAt(pick);
                }
            }

            grid.ApplyArrangement(arrangement);
            var shop = siteExpansion;
            foreach (var pair in placing) // 보관함 구역 짓기 (M28-2)
            {
                if (grid.Place(pair.Value.id, pair.Key, pair.Value.yaw) && shop != null) shop.NotifyPlaced();
            }
        }

        /// <summary>고른 칸이 옮길 수 있는 모듈인가 (다음 탭 = 이동, [회전] 가능).</summary>
        bool SelectedMovable => selected is { } cell && IsMovableAt(cell);

        /// <summary>고른 칸이 회전할 수 있는 모듈인가 (기존 모듈 또는 놓을 예정 구역).</summary>
        bool SelectedRotatable => SelectedMovable;

        /// <summary>고른 칸이 보관함으로 회수할 수 있는 구역인가 (배치중 placing 또는 구매 배치된 구역).</summary>
        bool SelectedReturnable => selected is { } cell && (placing.ContainsKey(cell) || (!IsLockedAt(cell) && staged.TryGetValue(cell, out var module) && IsReturnableModule(module)));

        bool HasSelection => selected != null || !string.IsNullOrEmpty(selectedInventory);

        bool IsOpenCell(Vector2Int cell) => original.TryGetValue(cell, out var orig) && orig != null;

        bool IsLockedAt(Vector2Int cell) => !IsOpenCell(cell);

        bool IsEmptyAt(Vector2Int cell) => IsOpenCell(cell) && !placing.ContainsKey(cell) && (!staged.TryGetValue(cell, out var m) || m == null || m.Kind == SiteModule.ModuleKind.Empty);

        bool IsMovableAt(Vector2Int cell) => placing.ContainsKey(cell) || (staged.TryGetValue(cell, out var module) && module != null && module.Kind != SiteModule.ModuleKind.Empty && CanMove(module));

        bool IsReturnableModule(SiteModule module)
        {
            if (!HasShop || module == null || module.Kind == SiteModule.ModuleKind.Empty) return false;
            var grid = siteGrid;
            var id = grid != null ? grid.IdOf(module) : null;
            if (string.IsNullOrEmpty(id) || !database.Site.TryGetPlacement(id, out var placement)) return false;
            return !placement.isStartArea && !placement.IsLinked && (module.Kind != SiteModule.ModuleKind.Fixed || IsLot(module));
        }

        ModuleCell FindInventoryCell(string id)
        {
            for (var i = 0; i < invCells.Count; i++)
            {
                if (invCells[i].InventoryId == id) return invCells[i];
            }
            return null;
        }

        /// <summary>source 칸을 target 칸에 놓았다 (끌어 놓기 · 고른 뒤 탭). target이 null이면 미니맵 밖.</summary>
        public void Drop(ModuleCell source, ModuleCell target)
        {
            if (source == null) return;
            if (target == source)
            {
                Render(); // 제자리 (고른 채)
                return;
            }
            if (target == null || target.IsInventory || !siteCells.Contains(target.Cell))
            {
                selected = null;
                selectedInventory = null;
                Fail(source, "여기에는 놓을 수 없어요");
                return;
            }
            if (source.IsInventory) // 보관함 → 빈 칸 (M28-2)
            {
                var newId = source.InventoryId;
                if (placing.ContainsKey(target.Cell)) Fail(source, "놓을 구역이 이미 있는 칸이에요");
                else if (!IsEmptyAt(target.Cell)) Fail(source, "빈 공간에만 놓을 수 있어요");
                else if (!TryFitNew(newId, target.Cell, out var newYaw)) Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
                else
                {
                    placing[target.Cell] = (newId, newYaw);
                    stagedInventory.Remove(newId);
                    CompleteDrop(target.Cell, warnBelts: false);
                }
                return;
            }

            var from = source.Cell;
            var to = target.Cell;
            if (IsLockedAt(to))
            {
                Fail(source, "잠긴 칸에는 놓을 수 없어요");
                return;
            }

            MoveCell(source, from, to);
        }

        void MoveCell(ModuleCell source, Vector2Int from, Vector2Int to)
        {
            var fromIsPlacing = placing.TryGetValue(from, out var fromPending);
            var toIsPlacing = placing.TryGetValue(to, out var toPending);
            staged.TryGetValue(from, out var fromStaged);
            staged.TryGetValue(to, out var toStaged);

            if (fromIsPlacing && toIsPlacing)
            {
                if (!TryFitPlacing(fromPending.id, fromPending.yaw, to, out var newFromYaw)
                    || !TryFitPlacing(toPending.id, toPending.yaw, from, out var newToYaw))
                {
                    Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
                    return;
                }
                placing[to] = (fromPending.id, newFromYaw);
                placing[from] = (toPending.id, newToYaw);
                CompleteDrop(to, warnBelts: false);
                return;
            }

            if (fromIsPlacing)
            {
                if (toStaged == null || toStaged.Kind == SiteModule.ModuleKind.Empty)
                {
                    if (!TryFitPlacing(fromPending.id, fromPending.yaw, to, out var newFromYaw))
                    {
                        Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
                        return;
                    }
                    placing.Remove(from);
                    placing[to] = (fromPending.id, newFromYaw);
                    CompleteDrop(to, warnBelts: false);
                    return;
                }
                if (!CanMove(toStaged))
                {
                    Fail(source, "고정 시설에는 놓을 수 없어요");
                    return;
                }
                if (!TryFitPlacing(fromPending.id, fromPending.yaw, to, out var newPlacingYaw)
                    || !TryFitInbound(toStaged, from, out var newOtherYaw))
                {
                    Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
                    return;
                }
                placing.Remove(from);
                placing[to] = (fromPending.id, newPlacingYaw);
                staged[from] = toStaged;
                staged[to] = fromStaged;
                stagedYaw[toStaged] = newOtherYaw;
                CompleteDrop(to, warnBelts: true);
                return;
            }

            if (fromStaged == null || fromStaged.Kind == SiteModule.ModuleKind.Empty || !CanMove(fromStaged))
            {
                Fail(source, "고정 시설은 옮길 수 없어요");
                return;
            }

            if (toIsPlacing)
            {
                if (!TryFitInbound(fromStaged, to, out var newMovingYaw)
                    || !TryFitPlacing(toPending.id, toPending.yaw, from, out var newPlacingYaw))
                {
                    Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
                    return;
                }
                placing.Remove(to);
                placing[from] = (toPending.id, newPlacingYaw);
                staged[to] = fromStaged;
                staged[from] = toStaged;
                stagedYaw[fromStaged] = newMovingYaw;
                CompleteDrop(to, warnBelts: true);
                return;
            }

            if (toStaged == null) // 회수로 비워진 열린 빈 칸으로 이동
            {
                if (!TryFitInbound(fromStaged, to, out var movingYaw))
                    Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
                else
                {
                    staged[to] = fromStaged;
                    staged[from] = null;
                    stagedYaw[fromStaged] = movingYaw;
                    CompleteDrop(to, warnBelts: true);
                }
                return;
            }

            if (!CanMove(toStaged)) Fail(source, "고정 시설에는 놓을 수 없어요");
            else if (!TryFitInbound(fromStaged, to, out var swapMovingYaw) || !TryFitInbound(toStaged, from, out var swapOtherYaw))
                Fail(source, "트럭 출입구 · 방 문이 막히는 자리예요");
            else
            {
                staged[to] = fromStaged; // 빈 공간이면 이동, 옮길 수 있는 모듈이면 교체 (둘 다 자리 맞바꿈)
                staged[from] = toStaged;
                stagedYaw[fromStaged] = swapMovingYaw;
                stagedYaw[toStaged] = swapOtherYaw;
                CompleteDrop(to, warnBelts: true);
            }
        }

        void CompleteDrop(Vector2Int landedCell, bool warnBelts)
        {
            selected = null;
            selectedInventory = null;
            Render();
            if (warnBelts) WarnBelts();
            Punch(landedCell);
        }

        /// <summary>
        /// 칸을 눌렀다 (시안 탭 흐름): 보관함/옮길 수 있는 모듈을 고른 상태면 — 같은 칸 = 고르기 취소, 도면 칸 = 놓기/옮기기(Drop).
        /// 아니면 그 칸을 고른다 (설명 카드). 부지 밖(도로) 칸은 무시.
        /// </summary>
        public void Select(ModuleCell cell)
        {
            if (cell.IsInventory)
            {
                if (selectedInventory == cell.InventoryId) ClearSelection();
                else
                {
                    selected = null;
                    selectedInventory = cell.InventoryId;
                    Render();
                }
                return;
            }
            if (!siteCells.Contains(cell.Cell)) return;
            if (!string.IsNullOrEmpty(selectedInventory))
            {
                var invCell = FindInventoryCell(selectedInventory);
                if (invCell != null) Drop(invCell, cell);
                else ClearSelection();
                return;
            }
            if (SelectedMovable && selected is { } from)
            {
                if (from == cell.Cell) ClearSelection();
                else Drop(cells[from], cell);
                return;
            }
            selectedInventory = null;
            selected = cell.Cell;
            Render();
        }

        /// <summary>끌기 시작 (ModuleCell): 그 칸을 고르고 놓을 수 있는 칸을 표시. 칸 자리는 건드리지 않는다 (끄는 칸이 손가락을 따라가는 중).</summary>
        public void BeginDrag(ModuleCell cell)
        {
            if (cell.IsInventory)
            {
                selected = null;
                selectedInventory = cell.InventoryId;
            }
            else
            {
                selected = cell.Cell;
                selectedInventory = null;
            }
            RenderMarks();
            RenderPanels(siteGrid, database.Site);
        }

        /// <summary>[취소]: 고르기 해제.</summary>
        void ClearSelection()
        {
            selected = null;
            selectedInventory = null;
            Render();
        }

        /// <summary>
        /// [회전]: 고른 모듈을 돌린다 — 시계 90° 우선. 하차 · 상차 모듈은 트럭 쪽이 바깥, 사무실은 문 앞이 열려 있어야 해서,
        /// 시계 90°가 안 되면 시계 180°, 둘 다 안 되면 반시계 90°, 셋 다 안 되면 흔들림 + 사유 (2026-12-03 사용자 — 옛 90°만은
        /// 시계 · 반시계 90°만 오가 반대편(180°)에 되는 방향이 있어도 못 놓았다).
        /// </summary>
        void Rotate()
        {
            if (selected is not { } cell) return;
            if (placing.TryGetValue(cell, out var pending))
            {
                if (!database.Site.TryGetPlacement(pending.id, out var placement)) return;
                if (TryQuarterTurn(cell, pending.yaw, placement.module, out var next, out var clockwise))
                {
                    placing[cell] = (pending.id, next);
                    Render();
                    SpinCell(cell, clockwise, TurnQuarters(pending.yaw, next));
                    return;
                }
                Fail(cells[cell], "트럭 출입구 · 방 문이 막히지 않는 방향이 없어요");
                return;
            }
            if (!SelectedMovable) return;
            var module = staged[cell];
            var yawBefore = stagedYaw[module];
            if (TryQuarterTurn(cell, yawBefore, module, out var nextYaw, out var cw))
            {
                stagedYaw[module] = nextYaw;
                Render();
                WarnBelts();
                SpinCell(cell, cw, TurnQuarters(yawBefore, nextYaw));
                return;
            }
            Fail(cells[cell], "트럭 출입구 · 방 문이 막히지 않는 방향이 없어요");
        }

        /// <summary>회전 방향 고르기: 시계 90°(+90) → 시계 180°(+180) → 반시계 90°(+270). 하차 · 상차는 트럭 쪽이 바깥, 사무실은 문 앞이 열린 방향만 (Fits).</summary>
        bool TryQuarterTurn(Vector2Int cell, int yaw, SiteModule module, out int next, out bool clockwise)
        {
            foreach (var step in new[] { 1, 2, 3 })
            {
                next = (yaw + step * 90) % 360;
                clockwise = step != 3;
                if (Fits(module, cell, next)) return true;
            }
            next = yaw;
            clockwise = true;
            return false;
        }

        /// <summary>돌린 칸 연출 횟수: 180°면 2(90°씩 두 번), 시계 · 반시계 90°면 1.</summary>
        int TurnQuarters(int from, int to) => ((to - from) % 360 + 360) % 360 == 180 ? 2 : 1;

        /// <summary>[보관함]: 배치 예정 칸은 즉시 보관함으로, 이미 지어진 구매 구역은 회수 예약 후 그리드에서 빈 칸으로 표시.</summary>
        void ReturnToInventory()
        {
            if (selected is not { } cell) return;
            if (placing.TryGetValue(cell, out var pending))
            {
                placing.Remove(cell);
                stagedInventory.Add(pending.id);
                selected = null;
                selectedInventory = null;
                Render();
                return;
            }
            if (IsLockedAt(cell) || !staged.TryGetValue(cell, out var module) || !IsReturnableModule(module)) return;
            var id = siteGrid != null ? siteGrid.IdOf(module) : null;
            if (string.IsNullOrEmpty(id)) return;
            stagedReturn.Add(module);
            staged[cell] = null;
            stagedInventory.Add(id);
            selected = null;
            selectedInventory = null;
            Render();
            WarnBelts();
        }

        void ResetArrangement()
        {
            staged.Clear();
            foreach (var pair in original) staged[pair.Key] = pair.Value;
            stagedYaw.Clear();
            foreach (var pair in originalYaw) stagedYaw[pair.Key] = pair.Value;
            placing.Clear();
            stagedReturn.Clear();
            stagedInventory.Clear();
            if (HasShop) stagedInventory.AddRange(siteExpansion.Inventory());
            selected = null;
            selectedInventory = null;
            Render();
        }

        /// <summary>자리나 방향이 바뀐 모듈 수 (빈 공간 제외) + 놓을 보관함 구역 수 + 회수 구역 수.</summary>
        int CountChanges()
        {
            var count = placing.Count + stagedReturn.Count;
            foreach (var cell in staged.Keys)
            {
                if (IsChanged(cell)) count++;
            }
            return count;
        }

        bool IsChanged(Vector2Int cell)
        {
            if (!staged.TryGetValue(cell, out var module) || module == null || module.Kind == SiteModule.ModuleKind.Empty) return false;
            original.TryGetValue(cell, out var before);
            originalYaw.TryGetValue(module, out var yaw);
            return before != module || stagedYaw[module] != yaw;
        }

        /// <summary>끌 수 있는 모듈: 모두 (M28-2 — 사무실 칸도 따로). 장이 없으면 옛 규칙(보관 · 스캔 · 빈 공간 · 하차장).</summary>
        bool CanMove(SiteModule module) => module.Size == Vector2Int.one && (HasShop || module.Kind != SiteModule.ModuleKind.Fixed || IsInbound(module)); // 여러 칸 = 3 × 1 사무실, 못 옮기고 못 돌림 (M52-3)

        bool IsInbound(SiteModule module) => module != null && module.GetComponentInChildren<InboundBay>(true) != null;

        /// <summary>트럭이 서는 구역 (하차 · 상차): 트럭 쪽(로컬 −x)이 부지 바깥을 봐야 한다 (M28-2 — 옛: 하차만).</summary>
        bool IsLot(SiteModule module) => IsInbound(module) || (HasShop && module != null && module.GetComponentInChildren<OutboundBay>(true) != null);

        /// <summary>보관함 구역이 그 칸에 놓일 방향: 배치 기본 회전부터 시계 방향으로, 하차 · 상차면 트럭 쪽이 바깥인 첫 방향.</summary>
        bool TryFitNew(string id, Vector2Int cell, out int yaw)
        {
            yaw = 0;
            if (!database.Site.TryGetPlacement(id, out var placement) || placement.module == null) return false;
            return TryFitPlacing(id, placement.rotation, cell, out yaw);
        }

        /// <summary>배치 예정(placing) 구역이 그 칸에 놓일 방향: 지금 방향부터 시계 방향으로, 하차 · 상차면 트럭 쪽이 바깥인 첫 방향.</summary>
        bool TryFitPlacing(string id, int currentYaw, Vector2Int cell, out int yaw)
        {
            yaw = currentYaw;
            if (!database.Site.TryGetPlacement(id, out var placement) || placement.module == null) return false;
            if (!IsLot(placement.module) && !IsRoom(placement.module)) return true;
            for (var step = 0; step < 4; step++)
            {
                var candidate = (currentYaw + step * 90) % 360;
                if (!Fits(placement.module, cell, candidate)) continue;
                yaw = candidate;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 하차장이 cell에 놓일 방향. 지금 방향이 되면 그대로(GDD 4.4 방향 유지), 안 되면 시계 방향으로 되는 첫 방향 —
        /// 그대로만 두면 서쪽 하차장을 북쪽 테두리로 못 옮긴다 `임시`. 하차장이 아니면 방향 그대로 true.
        /// </summary>
        bool TryFitInbound(SiteModule module, Vector2Int cell, out int yaw)
        {
            yaw = stagedYaw[module];
            if (!IsLot(module) && !IsRoom(module)) return true;
            for (var step = 0; step < 4; step++)
            {
                var candidate = (yaw + step * 90) % 360;
                if (!Fits(module, cell, candidate)) continue;
                yaw = candidate;
                return true;
            }
            return false;
        }

        /// <summary>그 칸에서 yaw 방향 트럭 쪽 이웃 칸이 부지 밖인가. 장 확장이면 지금 열린 칸 기준(다음 장 칸은 밖), 아니면 잠긴 칸도 부지 안.</summary>
        bool TruckSideOutside(Vector2Int cell, int yaw)
        {
            var next = cell + TruckSide[yaw / 90 % 4];
            return HasShop ? !siteGrid.IsCellOpen(next) : !siteCells.Contains(next);
        }

        /// <summary>벽으로 둘러싼 방(사장실 · 사무실 · 인사 담당실 · 휴게실)인가 — 판정은 SiteWalls.IsRoom 하나.</summary>
        bool IsRoom(SiteModule module) => SiteWalls.IsRoom(module);

        /// <summary>그 칸 · 방향에 놓일 수 있는가: 하차 = 트럭 쪽이 오른쪽(동, 180) 바깥, 상차 = 왼쪽(서, 0) 바깥 (M46-2 엑셀 — 옛: 어느 쪽이든 바깥), 방 = 문 앞 칸이 열린 칸 (부지 밖 · 잠긴 칸 아님).
        /// 2026-12-12 사용자: 문 앞이 다른 방이어도 됨 — 방마다 둘레 복도가 있어 문이 자기 복도로 열린다 (옛 M36-2 D2 '다른 사무실 아님' 삭제).</summary>
        bool Fits(SiteModule module, Vector2Int cell, int yaw)
        {
            if (IsLot(module)) return yaw % 360 == (IsInbound(module) ? 180 : 0) && TruckSideOutside(cell, yaw);
            if (!IsRoom(module)) return true;
            var front = cell + DoorSide[yaw / 90 % 4];
            return IsOpenCell(front);
        }

        /// <summary>문 앞이 막힌 사무실 칸 (없으면 null). 방 문이 부지 밖 · 잠긴 칸을 보게 옮긴 경우를 [배치 적용]에서 막는다.</summary>
        Vector2Int? BlockedDoor()
        {
            foreach (var pair in placing)
            {
                if (database.Site.TryGetPlacement(pair.Value.id, out var placement) && IsRoom(placement.module) && !Fits(placement.module, pair.Key, pair.Value.yaw)) return pair.Key;
            }
            foreach (var pair in staged)
            {
                if (!IsRoom(pair.Value)) continue;
                // 처음 배치가 막혀 있어도 [적용]이 영영 막히지 않게, 방이나 문 앞 칸이 바뀐 경우만 본다
                var front = pair.Key + DoorSide[stagedYaw[pair.Value] / 90 % 4];
                if ((IsChanged(pair.Key) || IsChanged(front) || placing.ContainsKey(front)) && !Fits(pair.Value, pair.Key, stagedYaw[pair.Value])) return pair.Key;
            }
            return null;
        }

        /// <summary>도면 칸 막대: 하차 · 상차 = 트럭 쪽, 사무실 = 문 쪽.</summary>
        Vector2Int? SideOf(SiteModule module, int yaw)
            => IsLot(module) ? TruckSide[yaw / 90 % 4] : IsRoom(module) ? DoorSide[yaw / 90 % 4] : null;

        void WarnBelts()
        {
            var list = new List<ConveyorBelt>();
            ConveyorBelt.CollectRemoval(conveyorBelts, beltJunctions, BeltsOnMoved(), list, new List<BeltJunction>()); // 끊기는 구간까지 (M40-6)
            var belts = list.Count;
            if (belts > 0) ShowReason($"연결된 벨트 {belts}개가 철거됩니다 (전액 환불)", 2.5f);
        }

        void Punch(Vector2Int cell)
        {
            var rect = cells[cell].Rect;
            rect.DOKill(true);
            rect.DOPunchScale(Vector3.one * 0.12f, 0.25f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>
        /// [회전] 연출 (2026-12-02, DOTween 무료 기능만): 칸을 이전 방향(±90°)에서 시작해
        /// 반대로 살짝 젖힘(Anticipate) → 90° 회전(지나침) → 튕김(Bounce) → 정지. 0.5초. 글자는 돌지 않게 반대로 돌려 둔다.
        /// </summary>
        void SpinCell(Vector2Int cell, bool clockwise, int quarters = 1)
        {
            var rect = cells[cell].Rect;
            var texts = rect.GetComponentsInChildren<TMP_Text>(true);
            rect.DOKill(true);
            // 오른쪽 위 '바뀜' 점(ModuleCell `Changed`)은 도는 동안 숨겼다가 멈추면 다시 (2026-12-02)
            var changedDot = rect.Find("Changed");
            var showDot = changedDot != null && changedDot.gameObject.activeSelf;
            if (showDot) changedDot.gameObject.SetActive(false);
            var s = clockwise ? 1f : -1f; // UI z+ = 반시계 → 시계 회전이면 이전 방향은 +90
            var start = 90f * Mathf.Clamp(quarters, 1, 2);
            rect.localEulerAngles = new Vector3(0f, 0f, start * s);
            KeepTextsUpright(rect, texts);
            var spin = DOTween.Sequence()
                .Append(rect.DOLocalRotate(new Vector3(0f, 0f, (start + 12f) * s), 0.10f).SetEase(Ease.OutSine)); // Anticipate
            // 180°는 90°씩 두 번 — 한 번에 180°면 최단 경로가 정해지지 않아 반대로 돌 수 있다 (2026-12-03)
            if (start > 90f) spin.Append(rect.DOLocalRotate(new Vector3(0f, 0f, 90f * s), 0.16f).SetEase(Ease.InQuad));
            spin
                .Append(rect.DOLocalRotate(new Vector3(0f, 0f, -10f * s), start > 90f ? 0.18f : 0.24f).SetEase(start > 90f ? Ease.OutQuad : Ease.InOutQuad)) // 회전 (0을 지나침) — 100°↑라 최단 경로 = 맞는 방향
                .Append(rect.DOLocalRotate(new Vector3(0f, 0f, 4f * s), 0.08f).SetEase(Ease.OutSine)) // Bounce
                .Append(rect.DOLocalRotate(Vector3.zero, 0.08f).SetEase(Ease.OutSine)) // 정지
                .OnUpdate(() => KeepTextsUpright(rect, texts))
                .OnKill(() =>
                {
                    KeepTextsUpright(rect, texts);
                    if (showDot && changedDot != null) changedDot.gameObject.SetActive(true);
                })
                .SetTarget(rect) // rect.DOKill로 함께 정리
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        void KeepTextsUpright(RectTransform rect, TMP_Text[] texts)
        {
            if (rect == null) return;
            var upright = rect.parent != null ? rect.parent.rotation : Quaternion.identity; // 칸이 돌기 전 화면 기준
            foreach (var text in texts)
            {
                if (text != null) text.rectTransform.rotation = upright;
            }
        }

        void Fail(ModuleCell source, string reason)
        {
            Render(); // 제자리로
            if (source != null && source.gameObject.activeInHierarchy)
            {
                source.Rect.DOKill(true);
                source.Rect.DOShakeAnchorPos(0.4f, new Vector2(18f, 0f), 20, 0f).SetUpdate(true).SetLink(gameObject);
            }

            ShowReason(reason, 1.5f);
        }

        void ShowReason(string text, float hold)
        {
            reasonTween?.Kill();
            reasonLabel.text = text;
            reasonLabel.alpha = 1f;
            reasonLabel.gameObject.SetActive(true);
            // 다 사라지면 끈다 — 알파 0만 두면 화면을 돌릴 때 Layout이 색을 다시 칠해 글자가 되살아났다 (2026-11-26)
            reasonTween = reasonLabel.DOFade(0f, 0.4f).SetDelay(hold).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() => reasonLabel.gameObject.SetActive(false));
            ShowToastBack(text, hold);
        }

        /// <summary>지금 미니맵 배치대로 하면 자리나 방향이 바뀌거나 회수되는 모듈에 걸친 벨트 (Start · End가 있거나 경로가 지나감).</summary>
        List<ConveyorBelt> BeltsOnMoved()
        {
            var result = new List<ConveyorBelt>();
            var grid = siteGrid;
            if (grid == null || conveyorBelts.Count == 0) return result;
            var moved = new List<SiteModule>();
            foreach (var pair in staged)
            {
                if (pair.Value == null) continue;
                if (grid.WorldToCell(pair.Value.transform.position) != pair.Key || SiteGrid.YawOf(pair.Value) != stagedYaw[pair.Value]) moved.Add(pair.Value);
            }
            foreach (var module in stagedReturn)
            {
                if (module != null) moved.Add(module);
            }
            for (var i = 0; i < conveyorBelts.Count; i++)
            {
                var belt = conveyorBelts[i];
                for (var j = 0; j < moved.Count; j++)
                {
                    if (!belt.Touches(moved[j])) continue;
                    result.Add(belt);
                    break;
                }
            }
            return result;
        }

        void EnsureCells()
        {
            if (cells.Count > 0) return;
            var layout = database.Site;
            foreach (var placement in layout.Modules)
            {
                foreach (var cell in Data.SiteLayout.GetCells(placement))
                {
                    siteCells.Add(cell);
                    cellPlacement[cell] = placement;
                }
            }

            for (var row = MinRow; row <= MaxRow; row++)
            for (var column = 1; column <= Columns; column++)
            {
                var cell = Core.Spawn.Instantiate(cellTemplate, gridParent);
                cell.name = $"Cell_R{row}C{column}";
                cell.Cell = new Vector2Int(column, row);
                cell.InventoryId = null;
                cells[cell.Cell] = cell;
            }
        }

        void Render()
        {
            var grid = siteGrid;
            var layout = database.Site;
            GetVisibleBounds(out var minCol, out var maxCol, out var minRow, out var maxRow);
            var barThickness = Mathf.Max(truckBarThickness, Mathf.Round(gridSize.x * 0.06f));
            foreach (var pair in cells)
            {
                var view = pair.Value;
                var cell = pair.Key;
                if (view.transform.parent != gridParent) view.transform.SetParent(gridParent, false); // 끌던 칸 · 방향 전환 뒤 제자리 부모로
                var onSite = siteCells.Contains(cell);
                var inBounds = cell.x >= minCol && cell.x <= maxCol && cell.y >= minRow && cell.y <= maxRow;
                var hiddenLocked = showUnlockedOnly && (!onSite || IsLockedAt(cell));
                if (!inBounds || hiddenLocked)
                {
                    view.gameObject.SetActive(false);
                    continue;
                }
                view.gameObject.SetActive(true); // 부지 밖도 흐린 `ROAD` 칸 (시안)
                view.Resize(gridSize);
                view.Rect.anchoredPosition = gridOrigin + new Vector2((cell.x - minCol) * gridStep.x, -(cell.y - minRow) * gridStep.y);
                view.Rect.localScale = Vector3.one * (selected == cell ? selectedScale : 1f);
                staged.TryGetValue(cell, out var module);
                view.Draggable = IsMovableAt(cell);
                view.ShowTruckSide(module != null && !placing.ContainsKey(cell) ? SideOf(module, stagedYaw[module]) : null, IsRoom(module) ? DoorBarColor : truckBarColor, barThickness);
                if (placing.TryGetValue(cell, out var pending))
                {
                    layout.TryGetPlacement(pending.id, out var placement);
                    view.ShowTruckSide(SideOf(placement.module, pending.yaw), IsRoom(placement.module) ? DoorBarColor : truckBarColor, barThickness);
                    view.Show(layout.GetDisplayName(pending.id), NewColor(pending.id), darkText);
                }
                else if (!onSite) view.Show("<size=60%>ROAD</size>", RoadColor, RoadText);
                else if (HasShop && !grid.IsCellOpen(cell)) view.Show($"<size=70%>{StageOf(cell)}장에 열림</size>", lockedColor, LockedText);
                else if (IsLockedAt(cell)) view.Show($"{LockedName(cell, layout)}\n<size=70%>{UnlockText(cell, layout)}</size>", lockedColor, LockedText);
                else if (module == null) view.Show("빈 공간", emptyColor, EmptyText);
                else
                {
                    var (name, color, textColor) = Look(module, grid, layout);
                    view.Show(OfficeRoomName(module, cell) ?? name, color, textColor);
                }
            }
            RenderInventory(layout);
            RenderMarks();

            var changes = UnsavedChanges();
            resetButton.interactable = changes > 0;
            applyButton.interactable = changes > 0;
            RenderPanels(grid, layout);
        }

        /// <summary>칸 테두리: 고른 칸 = 굵은 호박색(배치중 칸은 굵은 붉은 점선), 고른 모듈을 놓을 수 있는 칸 = 깜박이는 호박색, 배치중 = 붉은 점선 테두리, 그 밖 = 종류별 얇은 테두리. 바뀐 모듈 = 초록 점.</summary>
        void RenderMarks()
        {
            var movable = SelectedMovable;
            var placingFromInventory = !string.IsNullOrEmpty(selectedInventory);
            foreach (var pair in cells)
            {
                var cell = pair.Key;
                staged.TryGetValue(cell, out var module);
                var onSite = siteCells.Contains(cell);
                if (!pair.Value.gameObject.activeSelf) continue;
                var isPlacingHere = placing.ContainsKey(cell);
                var isEmpty = IsEmptyAt(cell);
                var locked = IsLockedAt(cell);
                var target = placingFromInventory
                    ? onSite && isEmpty
                    : movable && onSite && selected != cell && !locked && (isPlacingHere || isEmpty || (module != null && CanMove(module)));
                Color border;
                float width;
                if (selected == cell) (border, width) = isPlacingHere ? (PlacingBorder, 9f) : (SelectedRing, 7f);
                else if (target) (border, width) = (TargetRing, 6f);
                else if (!onSite) (border, width) = (RoadBorder, 2f);
                else if (locked) (border, width) = (LockedBorder, 2f);
                else if (isPlacingHere) (border, width) = (PlacingBorder, 5f);
                else if (isEmpty) (border, width) = (EmptyBorder, 4f);
                else if (module.Kind == SiteModule.ModuleKind.Fixed && !IsInbound(module)) (border, width) = (FixedBorder, 2f);
                else (border, width) = (ModuleBorder, 4f);
                var changed = onSite && (IsChanged(cell) || isPlacingHere || (isEmpty && original.TryGetValue(cell, out var orig) && orig != null && orig.Kind != SiteModule.ModuleKind.Empty));
                pair.Value.SetMarks(border, width, target, changed, dashed: isPlacingHere);
            }
            RenderInventoryMarks();
        }

        static readonly string[] OfficeRooms = { "사장실", "사무실", "인사 담당실" }; // 3 × 1 사무실 왼쪽 칸부터 (M52-2, 고정 · 회전 없음)

        /// <summary>3 × 1 사무실 칸이면 그 칸의 방 이름 (2026-12-15 사용자 — 옛: 세 칸 모두 '사무실 3 × 1'). 아니면 null.</summary>
        string OfficeRoomName(SiteModule module, Vector2Int cell)
        {
            if (module.Size.x != OfficeRooms.Length) return null;
            var left = cell.x;
            foreach (var pair in staged)
            {
                if (pair.Value == module) left = Mathf.Min(left, pair.Key.x);
            }
            return OfficeRooms[Mathf.Clamp(cell.x - left, 0, OfficeRooms.Length - 1)];
        }

        /// <summary>칸에 보일 이름 · 칸 색 · 글자 색.</summary>
        (string name, Color color, Color text) Look(SiteModule module, SiteGrid grid, Data.SiteLayout layout)
        {
            var id = grid != null ? grid.IdOf(module) : null;
            var name = id != null ? layout.GetDisplayName(id) : module.name;
            if (IsInbound(module)) return (name, inboundColor, darkText);
            switch (module.Kind)
            {
                case SiteModule.ModuleKind.Empty: return (name, emptyColor, EmptyText);
                case SiteModule.ModuleKind.Fixed: return (name, fixedColor, Color.white);
                default:
                    var color = StoreColor(id);
                    return (name, color, color.grayscale < 0.5f ? Color.white : darkText); // 어두운 회사 색 위에는 흰 글자
            }
        }

        /// <summary>보관함 · 놓을 예정 구역 색: 하차 · 상차 = 하차 색, 그 밖 = 보관 색 (id).</summary>
        Color NewColor(string id)
        {
            var layout = database.Site;
            return layout.TryGetPlacement(id, out var placement) && IsLot(placement.module) ? inboundColor : StoreColor(id);
        }

        /// <summary>그 칸의 빈 공간이 열리는 장 (배치 `stage`).</summary>
        int StageOf(Vector2Int cell)
        {
            foreach (var placement in database.Site.Modules)
            {
                if (placement.stage > 1 && Data.SiteLayout.GetCells(placement).Contains(cell)) return placement.stage;
            }
            return 1;
        }

        string LockedName(Vector2Int cell, Data.SiteLayout layout) => cellPlacement.TryGetValue(cell, out var placement) ? layout.GetDisplayName(placement.id) : "잠긴 칸";

        /// <summary>잠긴 칸의 해금 조건: 레벨 미달이면 "n레벨에 해금", 레벨 충족 시 "₩nnn 해금".</summary>
        string UnlockText(Vector2Int cell, Data.SiteLayout layout)
        {
            if (!cellPlacement.TryGetValue(cell, out var placement)) return "잠김";
            if (layout.TryGetPlacement(layout.GetUnlockRoot(placement.id), out var root)) placement = root;
            var level = gameManager != null && levelProgress != null ? levelProgress.Level.CurrentValue : 1;
            if (level < placement.unlockLevel) return $"{placement.unlockLevel}레벨 해금";
            return $"₩{placement.cost:N0} 해금";
        }

        /// <summary>보관 = 보관 색 하나 (M33-3 — 옛: 회사 품목 띠 색), 스캔 = 스캔 색, 그 밖 = 반품 색.</summary>
        Color StoreColor(string id)
        {
            if (id == "Scan") return scanColor;
            return id != null && id.StartsWith("Store") ? storageColor : returnsColor;
        }

        // ── 확인창 (하이어라키 참조 리스너 연결) ────────────

        void BindConfirm()
        {
            if (confirm == null) return;
            if (confirmCancelButton != null)
            {
                confirmCancelButton.onClick.RemoveAllListeners();
                confirmCancelButton.onClick.AddListener(() =>
                {
                    confirm.SetActive(false);
                    var onCancel = onDiscardCancel;
                    onDiscard = null;
                    onDiscardCancel = null;
                    onCancel?.Invoke();
                });
            }
            if (confirmOkButton != null)
            {
                confirmOkButton.onClick.RemoveAllListeners();
                confirmOkButton.onClick.AddListener(() =>
                {
                    confirm.SetActive(false);
                    ResetArrangement(); // 버림 (다음에 열면 Begin이 부지 배치로 다시 채움)
                    var then = onDiscard;
                    onDiscard = null;
                    onDiscardCancel = null;
                    then?.Invoke();
                });
            }
            confirm.SetActive(false);
        }
    }
}

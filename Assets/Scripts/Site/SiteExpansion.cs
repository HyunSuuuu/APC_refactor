using System.Collections;
using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Data;
using R3;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 장 확장 (M28-1, 기획 발표 PPT 지역 1): 1장 3×3에서 시작해 장마다 한 줄씩 넓어진다 (SiteLayout.Stages).
    /// 다음 장 = ① 누적 번 돈(LevelProgress.TotalXp) ≥ 그 장의 earnedRequired + ② 사장실 저금통(발판)에 확장 비용을 다 넣음.
    /// 돈은 나눠서 넣어도 되지만 누적 금액 조건이 되기 전엔 발판이 잠긴다 (ExpansionPad.FinishGate, M46-1 엑셀 — 옛 '미리 넣고 99% 대기' 삭제).
    /// 넓어지면 레벨도 오른다 (레벨 = 장, LevelProgress.ReachLevel).
    /// 넓어지면: 그 장의 빈 공간 칸(SiteLayout `stage`)이 열리고, 넓어진 쪽 가장자리에서 바깥을 보던 하차 · 상차 구역은 새 가장자리로 한 칸 밀린다
    /// (PPT '상차 구역은 이 줄로 내려간다'), 배경(도로 · 주차장)을 다시 깐다.
    /// 저금통 발판은 사무실(사장실) 저금통 옆에 놓는다. SiteGrid 오브젝트에 붙는다.
    /// **새 물류센터(NewGame)는 발판이 없다** (N1-1, GDD 9.1): 센터 확장 건물 원형 메뉴 → 확인 `네` → `TryUpgrade`가 값(`CenterLevel.csv`)을 한 번에 받고, 보여 주기는 공용 알림창을 닫으면 끝난다.
    /// 발판으로 넓히면 새로 열린 칸을 보여 준다(2026-12-08 사용자): 게임 멈춤 → 카메라가 새 칸으로 → 칸이 빛남 → 시간이 지나거나 탭하면 돌아옴.
    /// </summary>
    public sealed class SiteExpansion : MonoBehaviour
    {
        [Inject] APC.Staff.ForkliftYards forkliftYards; // R3-1
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] APC.Core.Registry<Economy.PiggyBankView> piggyBanks; // 옛 Find (남김 다시 고치기)
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] Core.GameSave save; // R2-5
        [Inject] FullMap fullMap; // 전체 맵에만 (R14) — 상하차가 오브젝트라 가장자리 맞바꿈 없음
        [Inject] CenterArranger center; // 새 물류센터에만
        [Inject] INotices notices; // 새 물류센터에만 — 공용 알림창
        [Inject] Wallet wallet;
        [SerializeField, Tooltip("저금통 발판 위치: 사무실 저금통(PiggyBankView) 로컬 (m, −z = 앞)")] Vector3 padOffset = new(0f, 0f, -2.2f);
        [Header("새 칸 보여 주기")]
        [SerializeField, Tooltip("새 칸 빛 색 (알파 = 가장 밝을 때) `임시`")] Color revealColor = new(1f, 0.9f, 0.35f, 0.55f);
        [SerializeField, Min(0.1f), Tooltip("카메라 거리 배율 (기본 거리 ×) `임시`")] float revealZoom = 1.8f;
        [SerializeField, Min(0f), Tooltip("카메라가 새 칸까지 가는 시간 (초)")] float revealFly = 0.8f;
        [SerializeField, Min(0f), Tooltip("새 칸을 보여 주는 시간 (초, 탭하면 바로 돌아옴) `임시`")] float revealHold = 2.5f;

        readonly ReactiveProperty<int> stage = new(1);
        SiteGrid grid;
        SiteLayout layout;
        ExpansionPad pad;

        /// <summary>지금 장 (1부터).</summary>
        public ReadOnlyReactiveProperty<int> Stage => stage;

        /// <summary>새 물류센터: 돈을 내고 넓힌 뒤 보여 주기까지 끝났다 (넓어진 레벨) — 상점 추가 안내.</summary>
        public event System.Action<int> Upgraded;

        /// <summary>마지막 장인가.</summary>
        public bool IsMaxStage => stage.Value >= layout.Stages.Count;

        /// <summary>다음 장 조건 (마지막 장이면 default).</summary>
        public SiteLayout.Stage NextStage => IsMaxStage ? default : layout.Stages[stage.Value];

        /// <summary>새 물류센터: 다음 레벨로 넓히는 값 (끝까지 넓혔으면 0).</summary>
        public int UpgradePrice => IsMaxStage ? 0 : database.Center.Levels.Rows[stage.Value].price;

        /// <summary>새 물류센터: 값을 내고 한 단계 넓힌다. 돈이 모자라거나 끝까지 넓혔으면 false.</summary>
        public bool TryUpgrade()
        {
            if (IsMaxStage || !wallet.TrySpend(UpgradePrice)) return false;
            ExpandAndReveal();
            return true;
        }

        /// <summary>저금통 발판 (넣은 돈 = Paid). 마지막 장이거나 새 물류센터면 null.</summary>
        public ExpansionPad Pad => pad;

        /// <summary>누적 금액 조건이 됐나.</summary>
        public bool EarnedReady => !IsMaxStage && levelProgress.TotalXp >= NextStage.earnedRequired;

        // ── 구역 보관함 (M28-2): 옛 `구역` 탭에서 산 구역 · [배치]에서 뺀 구역 (M55-1 — 사기는 삭제) ──
        readonly HashSet<string> owned = new();
        readonly Subject<Unit> shopChanged = new();

        /// <summary>산 구역 · 보관함이 바뀌었다 (배치 화면이 다시 그린다).</summary>
        public Observable<Unit> OnShopChanged => shopChanged;

        /// <summary>파는 구역 = 시작 세트 · 빈 공간이 아닌 배치 (PPT 레벨표 항목, 각각 한 번).</summary>
        public IEnumerable<SiteLayout.ModulePlacement> Catalog
        {
            get
            {
                foreach (var placement in layout.Modules)
                {
                    if (placement.isStartArea || placement.IsLinked || placement.module == null || placement.module.Kind == SiteModule.ModuleKind.Empty) continue;
                    yield return placement;
                }
            }
        }

        /// <summary>샀는가 (보관함에 있거나 이미 놓음).</summary>
        public bool Owns(string id) => owned.Contains(id) || grid.IsUnlocked(id);

        [SerializeField, Tooltip("새 게임에 산 것으로 보관함에 드는 구역 (M46-3 무료 시작 세트 — 플레이어가 [배치]에서 놓음). M53부터 비어 있음")] string[] startOwned = { };

        /// <summary>가진 지게차 대수 = 놓인 지게차 오브젝트 수 (M53-4). 옛 [구역] 탭 구역 · 지게차 사기(`Buy` · `BuyForklift`)는 M55-1에서 삭제.</summary>
        public int Forklifts => forkliftYards.Count;

        /// <summary>세이브용 (M31-9): 산 구역 id (보관함 + 지은 것 중 산 것).</summary>
        public IReadOnlyCollection<string> OwnedIds => owned;

        /// <summary>
        /// 세이브 불러오기 (M31-9): 그 장까지 넓히고(Expand — 그 장 빈 칸이 열림), 산 구역 · 지게차 대수 · 발판에 넣은 돈을 되살린다.
        /// 구역 자리는 다음에 SiteGrid.RestoreModule이 덮는다.
        /// </summary>
        public void Restore(int savedStage, IEnumerable<string> ownedIds, int forklifts, int padPaid)
        {
            while (stage.Value < savedStage && !IsMaxStage) Expand();
            owned.Clear();
            if (ownedIds != null) foreach (var id in ownedIds) owned.Add(id);
            // 지게차 대수는 놓인 지게차 오브젝트로 되살아난다 (M53-4 — 저장된 forklifts는 안 씀)
            if (pad != null) pad.RestorePaid(padPaid);
            shopChanged.OnNext(Unit.Default);
        }

        void Awake()
        {
            grid = GetComponent<SiteGrid>();
            layout = database.Site;
            foreach (var id in startOwned) owned.Add(id); // 세이브를 불러오면 Restore가 덮음
        }

        void OnDestroy()
        {
            stage.Dispose();
            shopChanged.Dispose();
        }

        void Start()
        {
            if (layout.Stages.Count == 0) return;
            SpawnPad();
        }

        void Update()
        {
            if (pad == null) return;
            // 발판은 늘 저금통 앞에 고정 (2026-12-02 사용자) — 사장실 모듈을 옮기거나 돌리면 저금통이 OnMoved보다 늦게 자리 잡아 한 번 옮기기로는 어긋났다
            MovePadToPiggy();
            var earned = levelProgress.TotalXp;
            var ready = EarnedReady;
            if (earned == titleEarned && stage.Value == titleStage && ready == titleReady) return; // 글자는 바뀔 때만 만든다 (최적화 2차 4.6)
            titleEarned = earned;
            titleStage = stage.Value;
            titleReady = ready;
            var next = NextStage;
            pad.Retitle(ready ? $"{stage.Value + 1}장 확장" : $"{stage.Value + 1}장 확장\n<size=70%>누적 ₩{earned:N0} / ₩{next.earnedRequired:N0}</size>");
        }

        int titleEarned = -1, titleStage = -1;
        bool titleReady;

        Economy.PiggyBankView piggy;

        Economy.PiggyBankView FirstPiggy() => piggyBanks != null && piggyBanks.Count > 0 ? piggyBanks[0] : null;

        void SpawnPad()
        {
            if (IsMaxStage || fullMap.IsCenter()) return;
            var unlocker = GetComponent<SiteUnlocker>();
            piggy = FirstPiggy();
            if (unlocker == null || unlocker.PadPrefab == null || piggy == null)
            {
                GameLog.Warn("[SiteExpansion] 발판 프리팹이나 사무실 저금통이 없어 장 확장 발판을 놓지 못했습니다.", this);
                return;
            }
            pad = Core.Spawn.Instantiate(unlocker.PadPrefab, Vector3.zero, Quaternion.identity, transform);
            MovePadToPiggy();
            pad.name = $"StagePad_{stage.Value + 1}";
            pad.Setup(null, $"{stage.Value + 1}장 확장", NextStage.cost);
            pad.SetOpensSpace($"땅이 {NextStage.size.x} × {NextStage.size.y}칸으로 넓어졌어요.");
            pad.FinishGate = () => EarnedReady;
            pad.Purchased += ExpandAndReveal;
            FacilityPop.Play(pad.transform, database.Logistics.FacilityPopDuration);
        }

        /// <summary>배치 화면 [적용] 뒤: 발판은 저금통 앞으로, 구역 선은 옮긴 건물에 맞게.</summary>
        public void PlacementApplied()
        {
            MovePadToPiggy();
            if (fullMap.IsCenter()) center.Frames();
        }

        /// <summary>확장 저금통을 옮긴 뒤 (오브젝트 배치 [적용], M31-5): 장 확장 발판을 저금통 앞으로 다시 놓는다.</summary>
        public void MovePadToPiggy()
        {
            if (piggy == null) piggy = FirstPiggy();
            if (pad == null || piggy == null) return;
            var position = piggy.transform.position + piggy.transform.rotation * padOffset; // 저금통을 돌리면 발판도 그 앞으로
            position.y = 0f;
            if ((pad.transform.position - position).sqrMagnitude < 1e-8f) return; // 그대로면 안 씀 — 매 프레임 Update에서 불려 자식 렌더러 · 충돌체를 다시 계산시키지 않게 (최적화 3차 C8)
            pad.transform.position = position;
        }

        /// <summary>다음 장으로 넓힌다 (발판 완료 · 디버그).</summary>
        public void Expand()
        {
            if (IsMaxStage) return;
            if (pad != null && pad.enabled) Destroy(pad.gameObject); // 디버그로 부르면 발판을 치운다
            pad = null;

            var before = layout.Stages[stage.Value - 1].size;
            grid.TryGetOpenRect(out var landBefore);
            stage.Value++;
            levelProgress.ReachLevel(stage.Value);
            var after = layout.Stages[stage.Value - 1].size;

            foreach (var placement in layout.Modules)
            {
                if (placement.stage == stage.Value) grid.Unlock(placement.id);
            }
            ShiftEdgeLots(before, after);
            if (fullMap.IsCenter() && grid.TryGetOpenRect(out var land)) center.Expand(landBefore, land);
            var background = GetComponent<SiteBackground>();
            if (background != null) background.RequestRebuild(); // 프레임 끝에 한 번 (불러오기는 Expand를 여러 번 연달아 부른다)
            SpawnPad();
        }

        /// <summary>발판 완료: 넓히고 새로 열린 칸을 보여 준다 (세이브 불러오기 · 디버그의 Expand는 안 보여 줌).</summary>
        void ExpandAndReveal()
        {
            var before = OpenCells();
            Expand();
            var fresh = OpenCells();
            fresh.ExceptWith(before);
            if (fresh.Count > 0) StartCoroutine(Reveal(fresh));
            save?.PlacementSaved("expand");
        }

        HashSet<Vector2Int> OpenCells()
        {
            var result = new HashSet<Vector2Int>();
            var bounds = layout.StageBounds(layout.Stages.Count);
            for (var x = bounds.xMin - 1; x <= bounds.xMax; x++)
            for (var y = bounds.yMin - 1; y <= bounds.yMax; y++)
            {
                var cell = new Vector2Int(x, y);
                if (grid.IsCellOpen(cell)) result.Add(cell);
            }
            return result;
        }

        IEnumerator Reveal(HashSet<Vector2Int> cells)
        {
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var gm = gameManager;
            var cellSize = layout.CellSize;
            var center = Vector3.zero;
            foreach (var cell in cells) center += grid.CellCenter(cell);
            center /= cells.Count;

            // 칸마다 바닥 위 사각형 하나 (메시 하나), 색 알파를 깜빡인다
            var glow = new GameObject("ExpansionReveal");
            var mesh = new Mesh();
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var half = cellSize * 0.5f - 0.1f;
            foreach (var cell in cells)
            {
                var c = grid.CellCenter(cell) + Vector3.up * 0.07f;
                var i = verts.Count;
                verts.Add(c + new Vector3(-half, 0f, -half));
                verts.Add(c + new Vector3(-half, 0f, half));
                verts.Add(c + new Vector3(half, 0f, half));
                verts.Add(c + new Vector3(half, 0f, -half));
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            glow.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(gm.Database.Logistics.BeltOverlayMaterial) { color = new Color(revealColor.r, revealColor.g, revealColor.b, 0f) };
            glow.AddComponent<MeshRenderer>().sharedMaterial = material;
            var pulse = DOTween.Sequence()
                .Append(material.DOFade(revealColor.a, 0.45f).SetEase(Ease.OutQuad))
                .Append(material.DOFade(revealColor.a * 0.35f, 0.45f).SetEase(Ease.InQuad))
                .SetLoops(-1)
                .SetUpdate(true)
                .SetLink(glow);

            if (rig != null)
            {
                gm.OpenPopup();
                if (fullMap.IsCenter() && grid.TryGetOpenRect(out var land)) // 사방으로 넓어졌다 — 새 땅 전체를 보이고 알림창을 닫을 때까지
                {
                    yield return rig.Spotlight(new Vector3(land.center.x, 0f, land.center.y), rig.ZoomToFit(land), revealFly).WaitForCompletion();
                    var size = layout.Stages[stage.Value - 1].size;
                    notices.Show("센터 확장", $"센터가 {size.x} × {size.y}칸으로 넓어졌어요!");
                    while (notices.IsOpen) yield return null;
                }
                else
                {
                    yield return rig.Spotlight(center, revealZoom, revealFly).WaitForCompletion();
                    for (var t = 0f; t < revealHold && !Tapped(); t += Time.unscaledDeltaTime) yield return null;
                }
                rig.EndSpotlight();
                gm.ClosePopup();
            }
            else yield return new WaitForSecondsRealtime(revealHold);

            if (fullMap.IsCenter()) Upgraded?.Invoke(stage.Value);
            pulse.Kill();
            yield return material.DOFade(0f, 0.6f).SetUpdate(true).SetLink(glow).WaitForCompletion();
            Destroy(glow);
            Destroy(mesh);
            Destroy(material);
        }

        static bool Tapped()
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            return pointer != null && pointer.press.wasPressedThisFrame;
        }

        /// <summary>
        /// 오른쪽으로 넓어지면 옛 오른쪽 가장자리에서 바깥을 보던 하차 · 상차 구역을 새 가장자리 칸(빈 공간)과 맞바꾼다.
        /// 회전: 로컬 −x = 주차장 쪽 — 180 = 동(오른쪽). 아래로 넓어질 때는 할 것 없음 (M52-4, 옛 위) — 하차 · 상차는 왼쪽 · 오른쪽 벽에만 놓인다 (2026-12-11, 옛 아래 = 남 270).
        /// </summary>
        void ShiftEdgeLots(Vector2Int before, Vector2Int after)
        {
            var arrangement = new Dictionary<SiteModule, (Vector2Int cell, int yaw)>();
            if (after.x <= before.x || fullMap != null) return; // 전체 맵의 상하차는 오브젝트 — ObjectPlacer.FollowWalls가 옮긴다
            const int facing = 180;
            foreach (var entry in grid.Entries)
            {
                var module = entry.instance;
                if (module == null || !module.gameObject.activeSelf || module.Kind == SiteModule.ModuleKind.Empty) continue;
                if (SiteGrid.YawOf(module) != facing || !areas.Of(module).HasBay) continue;
                var cell = grid.WorldToCell(module.transform.position);
                if (cell.x != before.x) continue;
                var target = cell + Vector2Int.right;
                var empty = grid.ModuleAt(target);
                if (empty == null || empty.Kind != SiteModule.ModuleKind.Empty) continue;
                arrangement[module] = (target, facing);
                arrangement[empty] = (cell, SiteGrid.YawOf(empty));
            }
            if (arrangement.Count > 0) grid.ApplyArrangement(arrangement);
        }
    }
}

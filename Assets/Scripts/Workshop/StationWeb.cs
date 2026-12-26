using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Workshop
{
    /// <summary>
    /// 큰 냉장고 · 온장고 작업장 (성 맵, 2026-12-25 사용자): 건물(`hub`)을 열면 둘레가 작업장 땅이 되고, 플레이어가 개봉대 · 조합대를 그 안 어디든 놓는다 — 놓을수록 둘레가 채워지며 거미줄처럼 뻗어 나간다.
    /// 재료는 모두 건물을 거친다: 건물 → 개봉대 → 건물(얼리기 · 데우기) → 조합대 → 상차 트럭. 나르는 것도 만드는 것도 알바다 — 저절로 옮기는 것(벨트)이 없어 놓은 자리가 곧 걷는 거리고, 힘(한 번에 드는 수) · 이동 속도가 곧 생산량이다 (2026-12-26 사용자).
    /// 놓은 작업대는 이 건물의 자식이다 (성이 자라 건물이 옮겨지면 함께 간다). 파는 것은 `AnnexLandmark`(발판), 놓는 것은 배치 화면(`IObjectPlacing.OpenWorkshop`).
    /// 작업대 알바는 작업장마다 따로 뽑고 그 안에서만 일한다 (`StaffWorker.Web`).
    /// </summary>
    public sealed class StationWeb : MonoBehaviour
    {
        [SerializeField, Tooltip("받는 상자 · 하는 일 (Cold = 냉동 라인, Green = 온기 라인)")] CargoBranch branch;
        [SerializeField, Tooltip("가운데 냉장고 · 온장고")] Workstation hub;
        [SerializeField, Tooltip("상자가 들어오는 곳")] SharedStorage intake;
        [SerializeField, Tooltip("작업장 땅 테두리 (열면 켜지고 성이 자라면 넓어진다)")] MeshFilter land;
        [SerializeField, Tooltip("테두리 색 (팔레트 UV)")] Vector2 landUv;

        Registration<StationWeb> registration;
        [Inject] void BindRegistry(Registry<StationWeb> registry) => registration.Bind(registry, this);
        [Inject] GameDatabase database;
        [Inject] SiteGrid siteGrid;
        [Inject] WorkshopService workshop;
        [Inject] CannonShow show;
        [Inject] SiteExpansion expansion;
        [Inject] ObjectInventory inventory;
        [Inject] IObjectPlacing placing;

        MaterialLine line;
        Mesh landMesh;
        string id;

        public CargoBranch Branch => branch;
        public Workstation Hub => hub;
        public SharedStorage Intake => intake;
        public bool Opened { get; private set; }
        public string DisplayName => hub.DisplayName;

        /// <summary>건물의 배치 ID — 이 작업장에만 놓는 작업대의 `ObjectDefinition.home`.</summary>
        public string Id => id ??= GetComponent<PlacedObject>().Id;

        /// <summary>지금까지 뜯은 상자 수 (상자 수 점검용).</summary>
        public int Unpacked { get; private set; }

        /// <summary>이 작업장이 만드는 라인: 가운데 종류(냉장고 · 온장고)가 들어 있는 것.</summary>
        public MaterialLine Line
        {
            get
            {
                if (line != null || database == null || database.Workshop == null) return line;
                foreach (var one in database.Workshop.Lines) if (Array.IndexOf(one.stations, hub.Kind) >= 0) line = one;
                return line;
            }
        }

        /// <summary>이 작업장에서 만드는 레시피인가 — 개봉대 · 조합대는 두 라인이 같은 종류를 쓴다.</summary>
        internal bool Makes(StationRecipe recipe) => Line is { } own
            && (recipe.output == own.product || recipe.output == own.packBox || Array.IndexOf(own.packs, recipe.output) >= 0 || Array.IndexOf(own.goods, recipe.output) >= 0);

        void OnDestroy()
        {
            registration.Disable(this);
            if (landMesh != null) Destroy(landMesh);
        }

        // ── 땅 ─────────────────────────────

        /// <summary>작업대를 놓을 수 있는 땅 (월드 x · z). 성이 자라면 넓어진다.</summary>
        public Rect Land => At(CastleStages.WebLand(expansion.Stage.CurrentValue));

        /// <summary>건물 앞 발판 자리 (월드 x · z) — 비워 둔다.</summary>
        public Rect Pads => At(CastleStages.WebPads);

        Rect At(Rect local) => new(local.x + transform.position.x, local.y + transform.position.z, local.width, local.height);

        /// <summary>건물이 열렸다: 둘레가 작업장 땅이 된다.</summary>
        internal void Open()
        {
            if (Opened) return;
            Opened = true;
            registration.Enable(this);
            expansion.Stage.Subscribe(Spread).AddTo(this);
        }

        void Spread(int stage)
        {
            if (landMesh != null) Destroy(landMesh);
            land.sharedMesh = landMesh = CastleDecor.LandMesh(CastleStages.WebLand(stage), landUv);
            land.gameObject.SetActive(true);
            land.transform.DOKill();
            land.transform.localScale = new Vector3(0.4f, 1f, 0.4f);
            land.transform.DOScale(1f, 0.6f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(land.gameObject); // 배치 화면(게임 멈춤)에서도 펼쳐지게
        }

        // ── 작업대 ─────────────────────────────

        /// <summary>둘레에 놓인 작업대 (가운데 건물은 뺌).</summary>
        public IEnumerable<Workstation> Benches
        {
            get { foreach (var station in workshop.Stations) if (station != hub && station.Web == this) yield return station; }
        }

        public int BenchCount
        {
            get
            {
                var n = 0;
                foreach (var _ in Benches) n++;
                return n;
            }
        }

        IEnumerable<ObjectDefinition> Kinds
        {
            get { foreach (var definition in database.Objects.Objects) if (definition.home == Id) yield return definition; }
        }

        /// <summary>샀지만 아직 안 놓은 작업대 수.</summary>
        public int Waiting
        {
            get
            {
                var n = 0;
                foreach (var definition in Kinds) n += inventory.CountAll(definition.id);
                return n;
            }
        }

        /// <summary>이 작업장에 놓는 그 종류 작업대의 카탈로그 ID.</summary>
        public string BenchId(StationKind kind)
        {
            foreach (var definition in Kinds) if (definition.prefab.GetComponent<Workstation>().Kind == kind) return definition.id;
            return null;
        }

        /// <summary>배치 화면이 처음 제안하는 자리 (이 둘레의 빈자리): 건물에 가리지 않게 앞쪽 — 개봉대는 왼쪽, 조합대는 오른쪽.</summary>
        public Vector3 Suggest(string id)
        {
            var side = id == BenchId(StationKind.Pack) ? 1f : -1f;
            return new Vector3(Pads.center.x + side * (Pads.width * 0.5f + 4.5f), 0f, Pads.yMax);
        }

        /// <summary>화면 없이 하나 놓는다 (디버그 [최종 형태] · 검사): 건물에서 가까운 빈자리에, 앞이 건물을 보게. 자리가 없으면 false.</summary>
        public bool AutoPlace(StationKind kind)
        {
            for (var ring = 8f; ring < 20f; ring += 4f)
                foreach (var side in Sides)
                for (var reach = ring; reach < ring + 4f; reach += 1f)
                {
                    var at = transform.position + Quaternion.Euler(0f, side, 0f) * Vector3.forward * reach;
                    if (placing.PlaceAt(BenchId(kind), at, Mathf.Round(side / 90f) * 90f, out _) == null) continue;
                    siteGrid.NotifyMoved(); // 새 작업대만큼 길찾기 다시
                    return true;
                }
            return false;
        }

        static readonly float[] Sides = { 225f, 135f, 90f, 45f, 0f, 315f, 270f, 180f }; // 앞쪽(카메라 쪽) 양옆부터

        // ── 상자 → 재료 ─────────────────────────────

        /// <summary>
        /// 들어온 상자 1개를 뜯어 재료 1개로 (`LandmarkSorter`가 분류 간격마다): 팩과 상품 중 모자란 쪽. 놓을 자리가 없으면 상자는 입구에서 기다린다.
        /// </summary>
        internal void Unpack()
        {
            if (!Opened || NextSupply() is not { } item) return;
            var box = intake.TakeChewed();
            if (box == null) return;
            box.Release();
            hub.Supply(item);
            Unpacked++;
        }

        ItemDefinition NextSupply()
        {
            if (Line is not { } own) return null;
            ItemDefinition good = null; // 상품은 재고가 적은 것부터 — 자리만 보면 바로바로 집어 가는 첫 상품만 나온다
            int goods = 0, least = int.MaxValue;
            foreach (var item in own.goods)
            {
                var stock = workshop.Stock(item);
                goods += stock;
                if (stock < least && hub.SupplyRoom(item) > 0) (good, least) = (item, stock);
            }
            var packs = workshop.Stock(own.packBox) * own.packPerBox;
            foreach (var pack in own.packs) packs += workshop.Stock(pack);
            var pack0 = hub.SupplyRoom(own.packBox) > 0 ? own.packBox : null;
            return packs < goods ? pack0 ?? good : good ?? pack0;
        }

        // ── 알바 ─────────────────────────────

        /// <summary>첫 배치 때 대포에서 내리는 자리: 놓인 작업대 앞 아무 데나 (아직 없으면 건물 앞).</summary>
        internal Vector3 LandingSpot()
        {
            var benches = new List<Workstation>(Benches);
            var at = benches.Count > 0 ? benches[UnityEngine.Random.Range(0, benches.Count)].InputZone.transform.position : hub.InputZone.transform.position;
            var spread = UnityEngine.Random.insideUnitCircle;
            return ShowWalker.Ground(siteGrid, at + new Vector3(spread.x, 0f, spread.y));
        }

        /// <summary>디버그 [최종 형태]: 작업대를 끝까지 놓는다.</summary>
        internal void DebugMax(IReadOnlyList<WebBench> offers)
        {
            foreach (var offer in offers)
                for (var left = offer.Most(CastleStages.Count) - Count(offer.kind); left > 0 && AutoPlace(offer.kind); left--) { }
        }

        int Count(StationKind kind)
        {
            var n = 0;
            foreach (var bench in Benches) if (bench.Kind == kind) n++;
            return n;
        }
    }
}

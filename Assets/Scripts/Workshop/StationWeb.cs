using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Workshop
{
    /// <summary>
    /// 거미줄 작업장 (성 맵, 2026-12-25 사용자): 가운데 큰 냉장고 · 온장고(`hub`)에서 갈래가 여러 방향으로 뻗고, 갈래 끝마다 작업대가 하나씩 선다.
    /// 재료는 모두 가운데를 거친다 — 가운데 → 개봉대 → 가운데(얼리기 · 데우기) → 조합대 → 상차 트럭. 그래서 모양이 곧 일의 흐름이다.
    /// 열기 · 갈래 사기 · 벨트 사기는 `AnnexLandmark`가 발판으로 부른다. 작업대 알바는 거미줄마다 따로 뽑고 그 안에서만 일한다 (`StaffWorker.Web`).
    /// </summary>
    public sealed class StationWeb : MonoBehaviour
    {
        /// <summary>갈래 하나. 배열 순서 = 여는 순서.</summary>
        [Serializable]
        public sealed class Spoke
        {
            [Tooltip("갈래 끝 작업대 (처음엔 꺼져 있음)")] public Workstation station;
            [Tooltip("45° 칸 번호 (0 = +z, 시계 방향) — 이웃 갈래와 실을 잇는다")] public int slot;
            [Tooltip("이 갈래가 열리는 성 단계")] public int stage = 2;
            [Tooltip("가운데에서 뻗는 길")] public Transform strand;
            [Tooltip("그 방향 바닥을 채우는 부채꼴")] public Transform sector;
            [NonSerialized] public bool Open, Belted;
        }

        /// <summary>이웃한 두 칸 사이의 가로 실.</summary>
        [Serializable]
        public sealed class Thread
        {
            public int slot;
            public Transform line;
        }

        public const int Slots = 8;
        const float BeltHeight = 2.15f, BeltSide = 0.42f;

        [SerializeField, Tooltip("받는 상자 · 하는 일 (Cold = 냉동 라인, Green = 온기 라인)")] CargoBranch branch;
        [SerializeField, Tooltip("가운데 냉장고 · 온장고")] Workstation hub;
        [SerializeField, Tooltip("상자가 들어오는 곳")] SharedStorage intake;
        [SerializeField] Spoke[] spokes;
        [SerializeField] Thread[] threads;
        [SerializeField, Tooltip("상자가 드나드는 입구 길 (열리면 뻗는다)")] Transform gate;
        [SerializeField, Tooltip("가운데 몸통에서 벨트가 시작하는 거리 (m)")] float hubRadius = 3.6f;
        [SerializeField, Tooltip("가운데에서 작업대까지 (m)")] float reach = 9.2f;

        Registration<StationWeb> registration;
        [Inject] void BindRegistry(Registry<StationWeb> registry) => registration.Bind(registry, this);
        [Inject] GameDatabase database;
        [Inject] SiteGrid siteGrid;
        [Inject] WorkshopService workshop;
        [Inject] Registry<StationBelt> belts;
        [Inject] CannonShow show;

        MaterialLine line;

        public CargoBranch Branch => branch;
        public Workstation Hub => hub;
        public SharedStorage Intake => intake;
        public IReadOnlyList<Spoke> Spokes => spokes;
        public bool Opened { get; private set; }
        public string DisplayName => hub.DisplayName;

        /// <summary>지금까지 뜯은 상자 수 (상자 수 점검용).</summary>
        public int Unpacked { get; private set; }

        /// <summary>이 거미줄이 만드는 라인: 가운데 종류(냉장고 · 온장고)가 들어 있는 것.</summary>
        public MaterialLine Line
        {
            get
            {
                if (line != null || database == null || database.Workshop == null) return line;
                foreach (var one in database.Workshop.Lines) if (Array.IndexOf(one.stations, hub.Kind) >= 0) line = one;
                return line;
            }
        }

        public int OpenSpokes
        {
            get
            {
                var n = 0;
                foreach (var spoke in spokes) if (spoke.Open) n++;
                return n;
            }
        }

        /// <summary>이 거미줄에서 만드는 레시피인가 — 개봉대 · 조합대는 두 라인이 같은 프리팹 모양을 쓴다.</summary>
        internal bool Makes(StationRecipe recipe) => Line is { } own
            && (recipe.output == own.product || recipe.output == own.packBox || Array.IndexOf(own.packs, recipe.output) >= 0 || Array.IndexOf(own.goods, recipe.output) >= 0);

        void Awake()
        {
            foreach (var spoke in spokes)
            {
                spoke.station.gameObject.SetActive(false);
                Hide(spoke.strand);
                Hide(spoke.sector);
            }
            foreach (var thread in threads) Hide(thread.line);
            Hide(gate);
        }

        static void Hide(Transform part)
        {
            if (part != null) part.gameObject.SetActive(false);
        }

        void OnDestroy() => registration.Disable(this);

        // ── 뻗기 ─────────────────────────────

        /// <summary>창고가 열렸다: 입구 길이 뻗고, 공짜 갈래 `free`개가 선다.</summary>
        internal void Open(int free)
        {
            if (Opened) return;
            Opened = true;
            registration.Enable(this);
            Stretch(gate, 0f);
            for (var i = 0; i < free && i < spokes.Length; i++) Grow(i, i * 0.25f);
            siteGrid.NotifyMoved(); // 새 작업대만큼 길찾기 다시
        }

        /// <summary>갈래 하나를 뻗고 그 끝에 작업대를 세운다.</summary>
        public void GrowNext(int index)
        {
            Grow(index, 0f);
            siteGrid.NotifyMoved();
        }

        void Grow(int index, float delay)
        {
            var spoke = spokes[index];
            if (spoke.Open) return;
            spoke.Open = true;
            Stretch(spoke.sector, delay);
            Stretch(spoke.strand, delay);
            foreach (var thread in threads)
                if (IsOpen(thread.slot) && IsOpen((thread.slot + 1) % Slots) && !thread.line.gameObject.activeSelf) Stretch(thread.line, delay + 0.25f);
            var station = spoke.station.transform;
            station.gameObject.SetActive(true);
            // 크기 1이어야 상호작용 존 위치가 맞는다 — 세워 두고 모습만 튀게
            var art = station.Find("Model");
            art.DOKill(true);
            art.localScale = Vector3.zero;
            art.DOScale(1f, 0.35f).SetDelay(delay + 0.3f).SetEase(Ease.OutBack).SetLink(station.gameObject);
            if (show != null) show.Smoke(station.position + Vector3.up * 0.3f, 1.2f);
        }

        bool IsOpen(int slot)
        {
            foreach (var spoke in spokes) if (spoke.slot == slot) return spoke.Open;
            return Opened; // 입구 칸
        }

        /// <summary>가운데에서 바깥으로 자라난다 (모두 가운데가 원점인 메시).</summary>
        void Stretch(Transform part, float delay)
        {
            if (part == null) return;
            part.gameObject.SetActive(true);
            part.DOKill();
            part.localScale = new Vector3(0.3f, 1f, 0.3f);
            part.DOScale(1f, 0.55f).SetDelay(delay).SetEase(Ease.OutCubic).SetLink(gameObject);
        }

        // ── 벨트 ─────────────────────────────

        /// <summary>가운데와 그 갈래를 벨트로 잇는다: 조합대는 가는 것 하나, 개봉대는 가는 것 · 오는 것 둘.</summary>
        public bool AddBelt(int index)
        {
            var spoke = spokes[index];
            if (!spoke.Open || spoke.Belted) return false;
            spoke.Belted = true;
            var both = spoke.station.Kind == StationKind.Open;
            Link(hub, spoke.station, spoke.slot, both ? -BeltSide : 0f, false);
            if (both) Link(spoke.station, hub, spoke.slot, BeltSide, true);
            return true;
        }

        void Link(Workstation from, Workstation to, int slot, float side, bool inward)
        {
            var turn = Quaternion.Euler(0f, slot * 360f / Slots, 0f);
            Vector3 At(float distance) => turn * new Vector3(side, 0f, distance) + Vector3.up * BeltHeight;
            Vector3 near = At(hubRadius), far = At(reach - 0.2f);
            var path = inward ? new[] { far, (near + far) * 0.5f, near } : new[] { near, (near + far) * 0.5f, far };
            StationBelt.Connect(from, to, belts, database, path, transform);
        }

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

        /// <summary>첫 배치 때 대포에서 내리는 자리: 거미줄 둘레 아무 데나.</summary>
        internal Vector3 LandingSpot()
        {
            var turn = Quaternion.Euler(0f, (UnityEngine.Random.Range(0, Slots) + 0.5f) * 360f / Slots, 0f);
            return ShowWalker.Ground(siteGrid, transform.position + turn * new Vector3(0f, 0f, reach + 1.6f));
        }

        /// <summary>디버그 [최종 형태]: 갈래 · 벨트를 끝까지.</summary>
        internal void DebugMax()
        {
            for (var i = 0; i < spokes.Length; i++)
            {
                Grow(i, 0f);
                AddBelt(i);
            }
            siteGrid.NotifyMoved();
        }
    }
}

using APC.Data;
using APC.Core;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 메인 랜드마크 자동 분류기 (전체 맵, GDD 13.1): 입구(`intake`, Scan 더미)에 쌓인 갈색 상자를 사람 없이 초당 `PerSecond`개씩 색별 자리로 보낸다.
    /// 막힌 색은 건너뛴다 (`SharedStorage.SortOne`). 상자는 이 오브젝트 아래에 있어 랜드마크를 옮기면 함께 간다.
    /// R14: 원본의 정적 목록(`All` · `Of`)은 `Registry&lt;LandmarkSorter&gt;` + 목록을 받는 정적 함수로, Update는 Ticker로.
    /// </summary>
    public sealed class LandmarkSorter : MonoBehaviour, IUpdate
    {
        [SerializeField, Tooltip("상자를 받는 입구 더미 (Scan)")] SharedStorage intake;
        [SerializeField, Tooltip("초당 분류 수 — 하차 트럭 강화 단계마다 (넘으면 마지막 값) `임시`")] float[] perSecond = { 3f, 5f, 8f };
        [SerializeField, Tooltip("이 분류기가 맡는 상자 (메인 · 냉동 창고 · 온실 창고)")] CargoBranch branch;

        Registration<LandmarkSorter> registration;
        [Inject] void BindRegistry(Registry<LandmarkSorter> registry) => registration.Bind(registry, this);
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] PlayerUpgrades upgrades;
        [Inject] Site.FullMap fullMap; // 성 맵에만 (R15, 원본 FullMap.Instance.Config.Castle)
        [Inject] Site.CastleWorks works; // 성 맵에만 (R15) — 분류기 부품 단계만큼 빠르게
        [Inject] Site.CenterShop shop; // 새 물류센터에만 — 열린 색 자리만 보인다
        [Inject] GameDatabase database;

        /// <summary>몸체 한 변의 절반 (m).</summary>
        public const float HalfSize = 6f;

        public SharedStorage Intake => intake;
        public CargoBranch Branch => branch;

        /// <summary>그 분류기 (창고는 연 뒤에만). 없으면 null.</summary>
        public static LandmarkSorter Of(Registry<LandmarkSorter> all, CargoBranch branch)
        {
            if (all == null) return null;
            foreach (var sorter in all) if (sorter.branch == branch) return sorter;
            return null;
        }

        /// <summary>그 분류기 입구가 받는 상자 출처.</summary>
        public static CargoOrigin OriginOf(CargoBranch branch) => branch switch
        {
            CargoBranch.Cold => CargoOrigin.Cold,
            CargoBranch.Green => CargoOrigin.Green,
            _ => CargoOrigin.Unscanned,
        };

        /// <summary>트럭에서 꺼낸 상자가 갈 분류기. 열린 창고만, 메인 옆 창고행 자리가 가득이면 메인으로 (메인 입구가 창고 상자로 막히지 않게). 전체 맵이 아니면 메인.</summary>
        public static CargoBranch PickBranch(Site.FullMap fullMap, Registry<LandmarkSorter> all)
        {
            if (fullMap == null || Of(all, CargoBranch.Main) is not { } main) return CargoBranch.Main;
            return fullMap.Config.BranchFor(Random.value, main.TransferHasRoom(CargoBranch.Cold), main.TransferHasRoom(CargoBranch.Green));
        }

        bool TransferHasRoom(CargoBranch to) => intake.TransferOf(to) is { HasTransferRoom: true };

        SharedStorage[] lines;

        /// <summary>색별 자리 · 창고행 자리 (역이 자동으로 싣는다). 창고행 자리는 창고가 열릴 때 켜진다.</summary>
        public SharedStorage[] Lines => lines ??= System.Array.FindAll(GetComponentsInChildren<SharedStorage>(true), s => s.Kind is StorageKind.Sorted or StorageKind.Transfer);

        public float PerSecond => perSecond[Mathf.Min(upgrades != null ? upgrades.UnloadStage : 1, perSecond.Length) - 1] * (works != null ? works.SorterScale : 1f);

        float timer;

        void Start()
        {
            if (fullMap == null || !fullMap.Config.Castle) return;
            if (branch == CargoBranch.Main) intake.FeedMachine(new Vector3(0f, 0.6f, 1.2f), Slide, 0.3f); // 뒷벽 속으로 낮게 — 카메라가 보는 앞 · 왼쪽 면에 가려 안 보인다
            else intake.FeedMachine(new Vector3(0f, 3.2f, 0f), _ => (new Vector3(0f, 0.2f, -2.1f), null)); // 창고 지붕 · 앞벽
            Spawn.Resolver?.Inject(gameObject.AddComponent<SorterMotion>()); // 붙인 뒤 주입 — 값은 다음 Update부터
            if (fullMap.Config.AnnexItem(branch) is not { } made) return;
            for (var i = 1; i < Lines.Length; i++) lines[i].transform.parent.gameObject.SetActive(false); // 한 가지만 나온다 (프리팹은 NewGame_Teams와 같이 씀)
            lines = new[] { lines[0] };
            lines[0].Repurpose(made, 4);
        }

        /// <summary>모델의 색 미끄럼틀 4개: 왼쪽 면(`Box013`) A 분홍 · C 금색 메달, 앞면(`Box014`) B 초록 · D 보라 메달. A · C 자리가 왼쪽이라 상자가 몸통을 뚫고 날지 않는다.</summary>
        static (Vector3 from, Vector3? to) Slide(Data.ItemDefinition item)
        {
            const float gap = 0.86f, inside = -1.4f, tip = -2.3f; // 문 사이 절반 · 몸통 속 · 미끄럼틀 끝 (모델 크기 기준)
            var left = item.Id is "A" or "C";
            var along = item.Id is "A" or "D" ? gap : -gap;
            return left ? (new Vector3(inside, 0.5f, along), new Vector3(tip, 0.3f, along)) : (new Vector3(along, 0.5f, inside), new Vector3(along, 0.3f, tip));
        }

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
        }

        /// <summary>새 물류센터: 열린 색 자리만 켜고(GDD 7.3), 놓인 뒤 첫 톱니바퀴를 내놓는다. 배치 화면(시간 멈춤)에서는 아직 안 놓은 것일 수 있어 기다린다.</summary>
        void Settle()
        {
            if (shop == null || Time.deltaTime <= 0f || Time.time < nextSettle) return;
            nextSettle = Time.time + 0.5f;
            foreach (var line in Lines)
            {
                if (line.Kind != StorageKind.Sorted) continue;
                var cell = line.transform.parent.gameObject;
                var open = shop.ColorOpen(database.GetCompanyOf(line.Item));
                if (cell.activeSelf != open) cell.SetActive(open);
            }
            works.DropFirstPart();
        }

        float nextSettle;

        public void OnUpdate()
        {
            Settle();
            var interval = 1f / PerSecond;
            timer = Mathf.Min(timer + Time.deltaTime, interval * 2f); // 쉬는 동안 밀린 만큼 한꺼번에 나오지 않게
            if (timer < interval) return;
            timer -= interval;
            intake.SortOne(); // 한 프레임에 1개
        }
    }
}

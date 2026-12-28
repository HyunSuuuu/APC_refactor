using System.Collections;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Site;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 입고 트럭 뒷문 앞 존 (GDD 7.1). **M58 (2026-12-21)**: 트럭은 스스로 쏟지 않는다 — 플레이어 · 하차 알바가 여기서 꺼내
    /// 떨어진 하차 팔레트(이 칸 공간)까지 옮긴다. 팔레트에 놓을 자리가 있는 만큼만 준다.
    /// 황금 트럭(GDD 7.9)이면 금을 이 존 바닥에 쏟아 쌓고(하차 팔레트 칸 안 차지), 누구든 들어오면 하나씩 흡수해 저금통에 더한다.
    /// </summary>
    public sealed class TruckPickupZone : CargoZone
    {
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        [Inject] Visuals.CashFlyEffect cashFly; // R2-5
        [Inject] CarriedIndex carried; // R3-1
        [Inject] APC.Core.Registry<Interactor> interactors; // R3-1
        [Inject] CargoPool cargoPool; // R9-1: 쌓인 금은 데이터 — 흡수할 때 GameObject로
        [Inject] APC.Core.Registry<InboundBay> bays; // R14: 원본 InboundBay.All
        [Inject] APC.Core.Registry<LandmarkSorter> sorters; // R14: 원본 LandmarkSorter.Of 정적 목록
        [SerializeField] InboundBay bay;
        CargoPile gold;
        float nextDump;
        InboundTruck dumpingFrom;
        bool absorbing;
        float absorbReadyTime;

        protected override CargoOrigin GiveOrigin => FullMap ? CargoOrigin.Unscanned : CargoOrigin.Truck;

        /// <summary>전체 맵: 하차 팔레트 없이 꺼낸 상자를 바로 분류기 입구로 나른다. 새 물류센터는 분류기를 사기 전이면 팔레트를 거쳐 선반으로 (N1-5 — 늘 팔레트를 거치는 것은 N2-1).</summary>
        bool FullMap => fullMap != null && (fullMap.IsPreview() || LandmarkSorter.Of(sorters, CargoBranch.Main) != null);

        public InboundBay Bay => bay;

        /// <summary>이 칸 공간에 더 꺼내 올 수 있는 수 (다른 알바의 트럭 예약까지 뺌).</summary>
        public int Room
        {
            get
            {
                if (FullMap) return SorterRoom();
                var storage = bay.Storage;
                if (storage == null) return 0;
                var reserved = bay.DockedTruck != null ? bay.DockedTruck.Reserved : 0;
                return storage.Limit - storage.Count.CurrentValue - CountHeadingTo(storage) - reserved; // 1.5배까지 (2026-12-12)
            }
        }

        /// <summary>분류기 입구에 더 보낼 수 있는 수 = 빈자리 − 들고 가는 상자 − 모든 트럭에 걸린 예약.</summary>
        int SorterRoom()
        {
            if (LandmarkSorter.Of(sorters, CargoBranch.Main) is not { } sorter) return 0; // 분류기 없는 전체 맵 = 보낼 곳 없음
            var room = sorter.Intake.ScanAllowance(); // 같은 목록(Registry<SharedStorage>)을 본다 — 어느 더미에서 불러도 같은 값
            foreach (var other in bays)
            {
                if (other.DockedTruck != null) room -= other.DockedTruck.Reserved;
            }
            return room;
        }

        /// <summary>그 사람이 지금 더 꺼낼 수 있는 수 = 팔레트 자리 · 트럭에 남은 것 중 적은 쪽 (알바는 남의 예약을 빼고, 플레이어는 자기가 든 것을 뺌).</summary>
        int TakeableBy(Interactor who)
        {
            var truck = bay.DockedTruck;
            if (truck == null || truck.Golden || !truck.HasCargo) return 0; // 금은 이 존이 쏟는다
            if (who.RestrictToTarget)
            {
                var own = who.Reserved(this, null); // 자기 예약은 남의 것이 아니다
                return Mathf.Min(Room, truck.Available) + own;
            }
            if (FullMap) return Room + truck.Reserved - CarriedIndex.HeldByPlayer(who, null, default, unsortedOnly: true);
            var held = 0; // CarriedIndex는 플레이어가 든 것을 안 센다
            foreach (var cargo in who.Stack.Items)
            {
                if (cargo.Origin == CargoOrigin.Truck && cargo.Home == bay.Storage) held++;
            }
            return Room + truck.Reserved - held; // 플레이어는 알바가 예약한 것도 먼저 꺼낸다
        }

        public override bool HasCargoFor(Interactor who) => TakeableBy(who) > 0;

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            if (TakeableBy(who) <= 0)
            {
                var truck = bay.DockedTruck;
                if (FullMap && truck != null && truck.HasCargo && LandmarkSorter.Of(sorters, CargoBranch.Main) is { } sorter) Notice(who, sorter.Intake.CountLabel, transform.position + Vector3.up * 2.5f, "분류기 가득");
                else if (truck != null && !truck.Golden && truck.HasCargo && bay.Storage != null) Notice(who, bay.Storage.CountLabel, transform.position + Vector3.up * 2.5f, "하차 팔레트 가득");
                return false;
            }
            cargo = bay.DockedTruck.TakeCargo();
            cargo.Home = bay.Storage;
            if (FullMap) cargo.Origin = CargoOrigin.Unscanned; // 팔레트에서 집은 상자와 같은 상태 — 분류기 입구가 받는다
            bay.NotifyTaken();
            return true;
        }

        GoldenTruckConfig Golden => database.GoldenTruck;

        // 쌓는 모양은 config 값을 그때그때 읽는다 (Play 중 조절)
        void Awake() => gold = new CargoPile(transform, i => Golden.PileLayout.GetLocalPosition(i), () => database.Carry, () => cargoPool);

        static readonly Color MarkColor = new(1f, 1f, 1f, 0.8f); // 선반(ShelfZone)과 같게 `임시`

        // 어디 서야 꺼내는지 바닥에 늘 보인다 (M58)
        void Start()
        {
            var mark = FloorMarks.Create(transform, database.Logistics.BeltOverlayMaterial, fullMap != null, MarksNear);
            mark.Add(new Rect(-Size * 0.5f, Size), MarkColor, 0.2f);
            mark.Apply();
        }

        // 쌓인 금 그림 (CargoRenderer, R9-2): 꺼지면 안 그리고 지워지면 목록에서 뺀다
        protected override void OnEnable()
        {
            base.OnEnable();
            gold.Shown = true;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            gold.Shown = false;
        }

        void OnDestroy() => gold.Forget();

        protected override bool AlwaysUpdates => true; // 금 쏟기 · 흡수

        protected override void OnUpdate()
        {
            base.OnUpdate();
            var truck = bay.DockedTruck;
            var dumping = truck != null && truck.Golden && truck.HasCargo;
            if (dumping)
            {
                var config = Golden;
                if (dumpingFrom != truck)
                {
                    dumpingFrom = truck;
                    nextDump = Time.time + config.DumpDelay;
                }
                if (Time.time >= nextDump)
                {
                    nextDump = Time.time + config.DumpInterval;
                    gold.Add(truck.TakeCargo(), config.DumpJumpPower, config.DumpFlyDuration); // 다 쏟으면 InboundBay가 트럭을 보낸다
                    absorbReadyTime = Time.time + config.DumpFlyDuration + 0.2f; // 마지막 덩이가 착지한 뒤
                }
            }
            else dumpingFrom = null; // 트럭은 풀에서 다시 오므로 같은 객체가 다음 황금 트럭일 수 있다 → 매번 DumpDelay부터
            // 다 쌓인 뒤에만 회수 (2026-11-19 — 알바가 앞에 서 있으면 금이 보이기도 전에 바로 돈이 됐다)
            if (absorbing || gold.Count == 0 || dumping || Time.time < absorbReadyTime) return;
            foreach (var who in interactors)
            {
                if (!IsNear(who)) continue;
                StartCoroutine(AbsorbGold(who));
                return;
            }
        }

        bool IsNear(Interactor who)
        {
            var radius = database.Economy.CashPickupRadius + Golden.AbsorbRadiusBonus;
            var offset = who.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        /// <summary>금덩이 흡수 (GDD 7.9): 반경 안에 있는 동안 하나씩 날아가고, 닿으면 달러가 저금통으로 (1덩이 = 다발 × `goldValueMultiplier`).</summary>
        IEnumerator AbsorbGold(Interactor who)
        {
            absorbing = true;
            var gm = gameManager;
            var economy = gm.Database.Economy;
            var config = Golden;
            var value = Mathf.RoundToInt(economy.CashPerBundle * config.ValueMultiplier);
            while (who != null && gold.Count > 0 && IsNear(who))
            {
                var piece = gold.RemoveAt(gold.Count - 1);
                var t = piece.transform;
                t.DOKill();
                t.SetParent(null, true);
                var start = t.position;
                var startScale = t.localScale;
                var startYaw = t.eulerAngles.y;
                DOVirtual.Float(0f, 1f, config.AbsorbFlyDuration, k =>
                    {
                        var target = who != null ? who.transform.position + Vector3.up : start;
                        t.position = Vector3.Lerp(start, target, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * config.AbsorbArcHeight);
                        t.rotation = Quaternion.Euler(0f, startYaw + config.AbsorbSpin * config.AbsorbFlyDuration * k, 0f);
                        t.localScale = startScale * config.EvaluateAbsorbScale(k);
                    })
                    .SetEase(Ease.InQuad)
                    .SetLink(piece.gameObject)
                    .OnComplete(() =>
                    {
                        wallet.AddToPiggy(value); // 닿으면 바로 + 머리 위 +금액 (M41-9)
                        if (who != null && cashFly != null) cashFly.PopAmount(who.transform, value);
                        t.localScale = startScale; // 풀에 돌려줄 때 원래 크기
                        piece.Release();
                    });
                yield return new WaitForSeconds(config.AbsorbInterval);
            }
            absorbing = false;
        }

        /// <summary>트럭에서 꺼내 그 공간으로 들고 가는 중인 화물 수 (플레이어 · 알바).</summary>
        int CountHeadingTo(SharedStorage storage) => carried.TruckCargoHeadingTo(storage);
    }
}

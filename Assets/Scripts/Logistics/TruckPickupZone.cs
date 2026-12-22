using System.Collections;
using APC.Core;
using APC.Data;
using APC.Interaction;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 입고 트럭 옆 존 (GDD 7.1). **M24-1 (2026-11-28, 엑셀)**: 일반 트럭은 정차하면 상자를 **하차 팔레트(이 칸 공간)에 스스로 쏟는다** —
    /// 팔레트가 차면 기다렸다가 자리가 나면 마저 쏟고, 다 쏟으면 InboundBay가 트럭을 보낸다. 사람은 트럭에서 꺼내지 않는다.
    /// D(가구) 트럭만 예전처럼 지게차 알바가 여기서 꺼낸다 (D 흐름은 논의 중 — 그대로).
    /// 황금 트럭(GDD 6.4)이면 금을 이 존 바닥에 쏟아 쌓고(하차 칸 공간 칸 안 차지), 누구든 들어오면 하나씩 흡수해 저금통에 더한다.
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
        [SerializeField] InboundBay bay;
        CargoPile gold;
        float nextDump;
        InboundTruck dumpingFrom;
        bool absorbing;
        float absorbReadyTime;

        protected override CargoOrigin GiveOrigin => CargoOrigin.Truck;

        public InboundBay Bay => bay;

        /// <summary>이 칸 공간에 더 꺼내 올 수 있는 수 (다른 알바의 트럭 예약까지 뺌).</summary>
        public int Room
        {
            get
            {
                var storage = bay.Storage;
                if (storage == null) return 0;
                var reserved = bay.DockedTruck != null ? bay.DockedTruck.Reserved : 0;
                return storage.Limit - storage.Count.CurrentValue - CountHeadingTo(storage) - reserved; // 1.5배까지 (2026-12-12)
            }
        }

        /// <summary>예약하지 않은 화물이 있고 공간에 자리가 있는가 (알바용, 다른 알바의 예약은 뺀다).</summary>
        public override bool HasCargoFor(Interactor who)
        {
            var truck = bay.DockedTruck;
            var own = who.Reserved(this, null); // 자기 예약은 남의 것이 아니다
            if (truck == null || truck.Company == null || Dumps(truck) || truck.Available + own <= 0) return false; // 금 · 일반 트럭은 스스로 쏟음 (황금 트럭은 Company 없음)
            var item = truck.Company.Items[0];
            return who.Forklift && Warehouse.CanHandle(who, item) && warehouse.LargeRoom(item) > 0; // D 트럭 = 지게차 알바만 (M11-8)
        }

        /// <summary>그 트럭이 스스로 하차 팔레트에 쏟는가 = 일반 · 색 트럭 (금 · D 가구 제외).</summary>
        static bool Dumps(InboundTruck truck) => !truck.Golden && (truck.Company == null || !truck.Company.IsLarge);

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            var truck = bay.DockedTruck;
            if (truck == null || truck.Company == null || Dumps(truck) || !truck.HasCargo || !who.Forklift) return false; // 금 · 일반 트럭은 이 존이 쏟음 (황금 트럭은 Company 없음)
            var item = truck.Company.Items[0];
            // 지게차: 하차 칸 공간을 거치지 않고 팔레트 랙(또는 바로 상차)로 (GDD 11.3)
            if (!Warehouse.CanHandle(who, item) || warehouse.LargeRoom(item) <= 0) return false;
            cargo = truck.TakeCargo();
            return cargo != null;
        }

        GoldenTruckConfig Golden => database.GoldenTruck;

        // 쌓는 모양은 config 값을 그때그때 읽는다 (Play 중 조절)
        void Awake() => gold = new CargoPile(transform, i => Golden.PileLayout.GetLocalPosition(i), () => database.Carry, () => cargoPool);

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
            DumpBoxes(truck);
            // 다 쌓인 뒤에만 회수 (2026-11-19 — 알바가 앞에 서 있으면 금이 보이기도 전에 바로 돈이 됐다)
            if (absorbing || gold.Count == 0 || dumping || Time.time < absorbReadyTime) return;
            foreach (var who in interactors)
            {
                if (!IsNear(who)) continue;
                StartCoroutine(AbsorbGold(who));
                return;
            }
        }

        float nextBoxDump;

        /// <summary>일반 트럭 상자를 하차 팔레트에 하나씩 쏟는다 (M24-1). 팔레트가 차면 멈췄다가 자리가 나면 이어서 (집을 때는 쌓인 상자 먼저 — SharedStorage.FindForShelves).</summary>
        void DumpBoxes(InboundTruck truck)
        {
            var storage = bay.Storage;
            if (truck == null || storage == null || !Dumps(truck) || !truck.HasCargo || truck.Available <= 0 || !storage.HasSpace) return;
            if (Time.time < nextBoxDump) return;
            nextBoxDump = Time.time + database.Logistics.TruckDumpInterval;
            var cargo = truck.TakeCargo();
            if (cargo == null) return;
            cargo.Origin = CargoOrigin.Truck;
            cargo.Home = storage;
            storage.Store(cargo);
        }

        bool IsNear(Interactor who)
        {
            var radius = database.Economy.CashPickupRadius + Golden.AbsorbRadiusBonus;
            var offset = who.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        /// <summary>금덩이 흡수 (GDD 6.4): 반경 안에 있는 동안 하나씩 날아가고, 닿으면 달러가 저금통으로 (1덩이 = 다발 × `goldValueMultiplier`).</summary>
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

using APC.Interaction;
using APC.Logistics;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 역 승강장 (전체 맵): 기차가 서 있는 동안 사람이 든 상자를 싣고, 이 구역에 내릴 상자를 집는다. 상자는 여기 쌓이지 않는다.
    /// R15: 원본 정적 TrainService.Instance → 주입.
    /// </summary>
    public sealed class PlatformZone : CargoZone
    {
        RailStation station;
        public RailStation Station => station != null ? station : station = GetComponentInParent<RailStation>(true);

        [Inject] TrainService trains;
        TrainService Trains => trains;

        void Start()
        {
            var mark = FloorMarks.Create(transform, database.Logistics.BeltOverlayMaterial, true, MarksNear);
            mark.Add(new Rect(-Size * 0.5f, Size), new Color(1f, 1f, 1f, 0.8f), 0.2f); // `임시`
            mark.Apply();
        }

        protected override bool CanReceive(Cargo cargo, Interactor who) => Station.Boards(cargo);

        protected override bool CanReceiveNow(Cargo cargo) => Trains.CanLoad(Station, cargo);

        protected override void Receive(Cargo cargo, Interactor who) => Trains.Load(Station, cargo);

        /// <summary>기차가 서 있는데 다른 종류로 차서 못 실었다 — 사장에게만 알린다.</summary>
        protected override void OnNothingDropped(Interactor who)
        {
            if (Trains.StoppedAt(Station) && CanReceiveAny(who)) Notice(who, null, transform.position + Vector3.up * 2f, "기차 가득"); // 전체 맵은 글자 대신 느낌표라 글자 원본이 없어도 된다
        }

        protected override bool CanPick(Interactor who) => true; // 출처가 섞여 있어 상자마다 본다

        public override bool HasCargoFor(Interactor who) => Trains.HasFor(Station, who);

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = Trains.Unload(Station, who.transform.position, who);
            return cargo != null;
        }
    }
}

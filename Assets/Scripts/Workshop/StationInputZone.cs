using APC.Interaction;
using APC.Logistics;
using UnityEngine;
using VContainer;

namespace APC.Workshop
{
    /// <summary>
    /// 작업대 앞자리 (IdeaProposal 3.4): 서면 든 재료가 입력칸으로 가고, 다 놓은 뒤 그대로 서 있으면 작업이 진행된다 (게이지는 `Workstation`).
    /// 알바는 분류 작업대와 같은 길로 온다 — `IScanStation`으로 고르고 `Interactor.AllowScan`으로 일한다.
    /// </summary>
    public sealed class StationInputZone : CargoZone, IScanStation
    {
        [SerializeField] Workstation station;

        public Workstation Station => station;

        public bool StaffScanWanted => station.WantsWorker;
        public bool HasScanRoom(Interactor who) => station.HasRoom(who);

        protected override bool CanReceive(Cargo cargo, Interactor who) => station.Accepts(cargo, who);

        protected override void Receive(Cargo cargo, Interactor who) => station.Put(cargo);

        /// <summary>아직 놓을 재료가 남았다 — 놓기부터 하고 작업한다 (플레이어).</summary>
        internal bool StillDropping(Interactor who)
        {
            if (who.RestrictToTarget || who.Stack == null) return false;
            foreach (var cargo in who.Stack.Items) if (CanReceive(cargo, who)) return true;
            return false;
        }

        /// <summary>하나도 못 놓았다: 이 작업대에 안 맞는 물건만 들고 멈췄다 (일하는 중이면 알리지 않음).</summary>
        protected override void OnNothingDropped(Interactor who)
        {
            if (station.WorkerCount > 0) return;
            NoticeCannotDrop(who, station.WorkPoint.position + Vector3.up * 1.6f);
        }
    }
}

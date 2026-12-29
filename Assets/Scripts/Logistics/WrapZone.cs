using APC.Characters;
using APC.Interaction;
using APC.Site;
using APC.Staff;
using APC.Visuals;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 랩핑 건물 왼쪽 자리 (N5, GDD 7.7): 선반에서 꺼낸 상자를 내려놓고, 다 내려놓은 뒤 서 있으면 묶는다. 랩핑 알바는 분류 알바처럼 와서 선다(`IScanStation`).
    /// </summary>
    public sealed class WrapZone : CargoZone, IScanStation
    {
        [SerializeField] WrapHall hall;

        readonly List<Interactor> working = new(); // 묶는 모습인 사람

        public WrapHall Hall => hall;

        void Start() => Mark(this, database, fullMap);

        /// <summary>서는 자리 선 (선반 자리와 같은 모양).</summary>
        internal static void Mark(InteractionZone zone, Data.GameDatabase database, FullMap fullMap)
        {
            var mark = FloorMarks.Create(zone.transform, database.Logistics.BeltOverlayMaterial, fullMap != null);
            mark.Add(new Rect(-zone.Size * 0.5f, zone.Size), new Color(1f, 1f, 1f, 0.8f), 0f);
            mark.Apply();
        }

        // ── 내려놓기 ─────────────────────────────────────────

        protected override bool CanReceive(Cargo cargo, Interactor who)
            => cargo.State == CargoState.Normal && !cargo.Unsorted
               && (cargo.Origin == CargoOrigin.ToWrap || cargo.Origin == CargoOrigin.Shelf && !who.RestrictToTarget)
               && hall.Accepts(cargo.Item);

        protected override void Receive(Cargo cargo, Interactor who) => hall.Put(cargo);

        protected override void OnNothingDropped(Interactor who)
        {
            if (!hall.HasRack) Say(who, "랩핑재 보관대가 필요해요");
            else if (hall.ReadyWraps == 0) NoticeCannotDrop(who, transform.position + Vector3.up * 2f);
        }

        float saidAt = -9f;

        void Say(Interactor who, string text)
        {
            if (who.RestrictToTarget || Time.time - saidAt < 1.5f) return;
            saidAt = Time.time;
            hall.Say(text);
        }

        // ── 묶기 ─────────────────────────────────────────────

        public bool StaffScanWanted => hall.ReadyWraps > 0;
        public bool HasScanRoom(Interactor who) => true;

        protected override bool Work(Interactor who, float deltaTime)
        {
            if (!who.AllowScan || who.RestrictToTarget && who.Target != this) return false;
            var packing = hall.Work(deltaTime * who.Pace, out var finished);
            Pose(who, packing);
            if (finished && who.TryGetComponent<StaffWorker>(out var worker)) worker.Stress.Add(worker.rules.StressPerTrip); // 랩핑 1번 (GDD 10.5)
            return packing;
        }

        void Pose(Interactor who, bool on)
        {
            if (on == working.Contains(who)) return;
            if (on) working.Add(who);
            else working.Remove(who);
            if (who.TryGetComponent<CharacterAnimator>(out var animator)) animator.UsePacking = on;
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            for (var i = working.Count - 1; i >= 0; i--) // 걷기 시작했거나 다른 일로 넘어감
                if (!working[i].IsStill || !working[i].AllowScan) Pose(working[i], false);
        }

        protected override void OnExit(Interactor who)
        {
            base.OnExit(who);
            Pose(who, false);
        }

        protected override void OnDisable()
        {
            for (var i = working.Count - 1; i >= 0; i--) Pose(working[i], false);
            base.OnDisable();
        }
    }
}

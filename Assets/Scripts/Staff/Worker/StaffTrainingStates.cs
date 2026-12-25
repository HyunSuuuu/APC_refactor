using UnityEngine;

namespace APC.Staff
{
    /// <summary>교육장 자리로 가는 중 (IdeaProposal 4.4). 도착하면 <see cref="TrainingState"/>.</summary>
    sealed class TrainingTripState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        internal static void Sit(StaffWorker w, bool on)
        {
            if (w.TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseSitting = on;
        }

        internal static void Begin(StaffWorker w)
        {
            if (w.state == TrainingTrip || w.state == Training) return;
            var seat = w.training.SeatOf(w);
            if (seat == null) { w.training = null; return; }
            w.ReleaseAll();
            if (!w.mover.SetPath(seat.position)) { w.Hold(); return; }
            w.Enter(TrainingTrip);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (w.training == null) { w.Abort(); return; }
            if (!w.Arrived()) return;
            var seat = w.training.SeatOf(w);
            if (seat == null) { w.training = null; w.Abort(); return; }
            w.mover.Stop();
            w.transform.rotation = seat.rotation;
            Sit(w, !w.training.IsTeacher(w)); // 교육생은 의자에 앉는다
            w.Enter(Training);
        }
    }

    /// <summary>교육장 자리에서 가르치는 · 배우는 중. 끝나면 `TraitService`가 training을 비우고 다시 판단시킨다.</summary>
    sealed class TrainingState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Resting;
        public override StaffState Released => Idle;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (w.training == null) w.Abort();
        }
    }

    /// <summary>사수 따라다니기 (IdeaProposal 4.5): 사수 뒤 1m를 졸졸. 사수가 일하는 동안만 시간이 간다.</summary>
    sealed class ShadowState : StaffState
    {
        const float Behind = 1.1f;
        const float Repath = 0.4f;

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        internal static void Begin(StaffWorker w)
        {
            if (w.state == Shadow) return;
            w.ReleaseAll();
            w.shadowRepath = 0f;
            w.Enter(Shadow);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            var mentor = w.mentor;
            if (mentor == null || mentor.Fired || mentor.OffDuty || !mentor.isActiveAndEnabled || w.OffDuty || w.Fired || w.Stress.Full)
            {
                w.traitService.CancelShadow(w);
                w.Abort();
                return;
            }
            w.shadowTime += deltaTime;
            if (w.shadowTime >= w.database.Traits.ShadowSeconds)
            {
                w.traitService.FinishShadow(w);
                w.Abort();
                return;
            }
            w.shadowRepath -= deltaTime;
            if (w.shadowRepath > 0f) return;
            w.shadowRepath = Repath;
            var point = mentor.transform.position - mentor.transform.forward * Behind;
            if (StaffTargeting.FlatDistance(w.transform.position, point) < 0.4f) return;
            if (w.mover.TrySnapWalkable(point, out var snapped)) w.mover.SetPath(snapped);
        }
    }
}

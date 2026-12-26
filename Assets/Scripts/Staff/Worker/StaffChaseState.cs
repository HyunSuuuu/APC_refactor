namespace APC.Staff
{
    /// <summary>택배 도둑 너구리 쫓기 (성 맵 `Fun.ParcelThief`): 달아나는 쪽으로 길을 자주 다시 잡으며 뛴다. 잡거나 놓치면 `EndChase`가 풀어 준다.</summary>
    sealed class ChaseState : StaffState
    {
        const float Repath = 0.3f;

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        internal static void Begin(StaffWorker w)
        {
            w.ReleaseAll();
            w.shadowRepath = 0f;
            w.Enter(Chase);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (w.OffDuty || w.Fired || w.fun == null || !w.fun.Thief.Hunts(w))
            {
                w.Abort();
                return;
            }
            w.shadowRepath -= deltaTime;
            if (w.shadowRepath > 0f) return;
            w.shadowRepath = Repath;
            w.mover.SetPath(w.fun.Thief.Aim(w));
        }
    }
}

namespace APC.Staff
{
    /// <summary>
    /// 알바 상태 (R6-1 State 패턴, 옛 StaffWorker.Update의 `Phase + 플래그` switch). 상태 객체는 데이터 없이 하나씩만 있고(공유),
    /// 알바별 데이터는 StaffWorker의 부품(job · wait · rest · stress)에 있다. 화면에 보이는 단계는 <see cref="Phase"/>.
    /// </summary>
    internal abstract class StaffState
    {
        public abstract StaffWorker.Phase Phase { get; }

        /// <summary>ReleaseAll이 이 상태의 목적(대기 위치 · 지게차 구역 · 휴게 자리)을 지우면 바뀌는 상태. null = 그대로 (옛: 플래그만 끄고 Phase는 그대로).</summary>
        public virtual StaffState Released => null;

        public abstract void Tick(StaffWorker w, float deltaTime, bool think);

        // 판단만 하는 상태 (옛 switch의 default)
        public static readonly StaffState Idle = new ThinkState(StaffWorker.Phase.Idle);
        public static readonly StaffState Waiting = new ThinkState(StaffWorker.Phase.Waiting);
        public static readonly StaffState Parked = new ThinkState(StaffWorker.Phase.Parked);
        // 일
        public static readonly StaffState WorkTrip = new WorkTripState();
        public static readonly StaffState Work = new WorkState();
        // 할 일 없음 · 퇴근 · 지게차
        public static readonly StaffState ParkTrip = new ParkTripState();
        public static readonly StaffState LeaveTrip = new LeaveTripState();
        public static readonly StaffState YardTrip = new YardTripState();
        // 휴게
        public static readonly StaffState RestTrip = new RestTripState();
        public static readonly StaffState RestQueue = new RestQueueState();
        public static readonly StaffState QueueWaiting = new QueueWaitingState();
        public static readonly StaffState Rest = new RestState();
        // 교육 · 사수 따라다니기 (IdeaProposal 4장)
        public static readonly StaffState TrainingTrip = new TrainingTripState();
        public static readonly StaffState Training = new TrainingState();
        public static readonly StaffState Shadow = new ShadowState();
        // 택배 도둑 너구리 쫓기 (성 맵 `Fun.ParcelThief`)
        public static readonly StaffState Chase = new ChaseState();
    }

    /// <summary>판단 간격마다 할 일을 고른다 (Idle · Waiting · Parked).</summary>
    sealed class ThinkState : StaffState
    {
        readonly StaffWorker.Phase phase;
        public ThinkState(StaffWorker.Phase phase) => this.phase = phase;
        public override StaffWorker.Phase Phase => phase;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (think) w.Think();
        }
    }
}

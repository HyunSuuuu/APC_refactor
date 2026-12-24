using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 대포 출퇴근 (성 맵 `CannonShow`, 원본 2026-12-23 · R15 나눔 — 옛 StaffWorker 필드). 다른 맵은 모두 기본값 그대로다.
    /// 출근 = 포구에서 날아와 `Land`, 체력(남은 배달 횟수)이 다하면 퇴근해 걸어가 대포에 올라탄다(`Board`).
    /// </summary>
    public sealed class StaffCommute
    {
        const float TempSpeed = 1.5f; // 임시 알바 이동 속도 배수 `임시`

        readonly StaffWorker w;
        int tripsLeft; // 체력 = 남은 배달 횟수

        internal StaffCommute(StaffWorker worker) => w = worker;

        /// <summary>대방출로 온 임시 알바 (`MassLaunch`): 명단 · 정원 · 저장에 없다.</summary>
        public bool Temp { get; internal set; }

        /// <summary>대포로 나는 중 · 포신 안. 판단 · 길찾기를 멈춘다.</summary>
        public bool Flying { get; private set; }

        /// <summary>다음 출근에 일당을 내야 한다 (첫 출근은 고용금에 포함).</summary>
        internal bool ShiftOwed { get; private set; }

        /// <summary>교대 시간이 끝나는 시각.</summary>
        internal float ReturnAt { get; private set; }

        /// <summary>이번 출근에 나른 상자 수 · 처박혔나 · 한마디 했나 (퇴근 말풍선).</summary>
        internal int Delivered { get; private set; }
        internal bool Bonked { get; set; }
        internal bool Spoke { get; set; }

        internal float SpeedScale => Temp ? TempSpeed : 1f;

        /// <summary>포구에서 출근한다: 다른 모습으로 켜지고, `Land`까지 난다.</summary>
        internal void BeginShift(Vector3 muzzle, int trips)
        {
            Flying = true; // 켜기 전에 — OnEnable이 공중에서 길찾기에 등록하지 않게
            tripsLeft = trips;
            Delivered = 0;
            Bonked = Spoke = false;
            w.transform.position = muzzle;
            if (ShiftOwed) w.WearAnother(); // 지난번과 다른 모습
            ShiftOwed = true;
            w.SetOffDuty(false);
        }

        internal void Land(Vector3 ground)
        {
            w.transform.position = ground;
            Flying = false;
            w.mover.Register();
        }

        /// <summary>걸어서 대포 발밑에 왔다: 길찾기에서 빠지고 포신으로.</summary>
        internal void Board()
        {
            Flying = true;
            w.mover.Release();
            w.cannonShow.Board(w);
        }

        /// <summary>내려놓은 상자를 센다. 한 번 다 내려놓으면 체력 1 — 다하면 true (퇴근).</summary>
        internal void CountDropped(int boxes) => Delivered += boxes;

        internal bool TripDone() => --tripsLeft <= 0;

        /// <summary>맵에서 사라질 때: 퇴근이면 다음 교대 시각을 잡는다.</summary>
        internal void Vanished(bool commutes)
        {
            Flying = false;
            if (commutes) ReturnAt = Time.time + w.cannonShow.ShiftGap;
        }
    }
}

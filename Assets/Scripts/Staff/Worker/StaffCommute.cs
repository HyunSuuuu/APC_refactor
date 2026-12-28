using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 대포로 오기 (새 물류센터 `CannonShow`, R15 나눔 — 옛 StaffWorker 필드). 다른 맵은 모두 기본값 그대로다.
    /// 등장 = 포구에서 날아와 `Land`. 대방출 임시 알바만 걸어가 대포에 올라타 떠난다(`Board`). 퇴근 · 체력 · 일당은 없앴다 (N0-3).
    /// </summary>
    public sealed class StaffCommute
    {
        const float TempSpeed = 1.5f; // 임시 알바 이동 속도 배수 `임시`

        readonly StaffWorker w;

        internal StaffCommute(StaffWorker worker) => w = worker;

        /// <summary>대방출로 온 임시 알바 (`MassLaunch`): 명단 · 정원 · 저장에 없다.</summary>
        public bool Temp { get; internal set; }

        /// <summary>대포로 나는 중 · 포신 안. 판단 · 길찾기를 멈춘다.</summary>
        public bool Flying { get; private set; }

        internal float SpeedScale => Temp ? TempSpeed : 1f;

        /// <summary>포구에서 켜지고, `Land`까지 난다.</summary>
        internal void Launch(Vector3 muzzle)
        {
            Flying = true; // 켜기 전에 — OnEnable이 공중에서 길찾기에 등록하지 않게
            w.transform.position = muzzle;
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

        internal void Vanished() => Flying = false;
    }
}

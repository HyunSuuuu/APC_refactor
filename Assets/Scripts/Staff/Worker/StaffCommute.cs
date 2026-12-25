using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 대포로 처음 일터에 오기 (성 맵 `CannonShow`, R15 나눔). 다른 맵은 모두 기본값 그대로다.
    /// 배치할 때 한 번만 난다 — 포구에서 `Launch`, 내리면 `Land`. 그 뒤로는 퇴근하지 않는다 (2026-12-25 사용자).
    /// </summary>
    public sealed class StaffCommute
    {
        const float TempSpeed = 1.5f; // 임시 알바 이동 속도 배수 `임시`

        readonly StaffWorker w;

        internal StaffCommute(StaffWorker worker) => w = worker;

        /// <summary>대방출로 온 임시 알바 (`MassLaunch`): 명단 · 정원 · 저장에 없다.</summary>
        public bool Temp { get; internal set; }

        /// <summary>대포로 나는 중. 판단 · 길찾기를 멈춘다.</summary>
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
    }
}

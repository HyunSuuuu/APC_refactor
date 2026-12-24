using APC.Interaction;

namespace APC.Logistics
{
    /// <summary>알바가 가서 서는 스캔 자리 (스캔 작업대 · 검수 선반, GDD 7.3). StaffWorker가 같은 흐름으로 다룬다. 옛 벨트 스캔 구역은 M32-2에서 삭제.</summary>
    public interface IScanStation
    {
        /// <summary>알바가 와서 스캔할 만한가.</summary>
        bool StaffScanWanted { get; }

        /// <summary>그 사람이 이 자리 스캔에 낄 수 있는가 (여럿이 같이 하면 빨라짐, 최대 인원 LogisticsConfig.MaxScanners — 2026-12-02).</summary>
        bool HasScanRoom(Interactor who);
    }
}

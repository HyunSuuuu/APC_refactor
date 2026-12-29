using Unity.Profiling;

namespace APC.Staff
{
    /// <summary>알바 판단 구간 Profiler 마커 (측정 도구 `StaffMoveBench`가 이름으로 읽는다, 2026-12-28). 릴리즈 빌드에서는 비용 없음.</summary>
    static class StaffMarkers
    {
        public static readonly ProfilerMarker Think = new("Staff.Think");           // 할 일 고르기 전체 (아래 둘 포함)
        public static readonly ProfilerMarker WaitSpot = new("Staff.WaitSpot");     // 대기 위치 고르기
        public static readonly ProfilerMarker ChooseStand = new("Staff.ChooseStand"); // 서는 자리 고르기
    }
}

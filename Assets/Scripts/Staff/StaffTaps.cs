using System;

namespace APC.Staff
{
    /// <summary>
    /// 알바 짧게 탭 (M50-14) — 씬 서비스. 입력(`Controls.StaffDragger`)이 알리고 화면(`UI.StaffInfoSheet`)이 정보 시트를 연다.
    /// R5-2: 옛 StaffDragger → StaffInfoSheet 정적 호출 (Game 층이 UI 층을 모르게).
    /// </summary>
    public sealed class StaffTaps
    {
        public event Action<StaffWorker> Tapped;

        public void Tap(StaffWorker worker) => Tapped?.Invoke(worker);
    }
}

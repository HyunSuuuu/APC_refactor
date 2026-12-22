namespace APC.Rules
{
    /// <summary>유저 지표 보내기 (R5-2). 연결 전에 온 것은 구현(`APC.Server.Metrics`)이 모아 두었다가 보낸다.</summary>
    public interface IMetrics
    {
        /// <summary>이벤트 하나. 값은 int · long · float · double · bool · string.</summary>
        void Log(string name, params (string key, object value)[] values);
    }

    /// <summary>지표 이벤트 이름 — 두 서버 대시보드에 같은 이름으로 쌓이게 (2026-12-10).</summary>
    public static class MetricEvents
    {
        public const string SessionStart = "session_start"; // level, day
        public const string LevelUp = "level_up";           // level, day
        public const string TutorialStep = "tutorial_step"; // step(끝낸 단계 1부터), total
        public const string Bankrupt = "bankrupt";          // day, cash
        public const string AdView = "ad_view";             // placement
        public const string Hire = "hire";                  // role, cost
        public const string Place = "place";                // kind
        public const string Error = "error";                // type, message(앞 120자), where(첫 스택 줄) — R10-2 App.ErrorReporter
    }
}

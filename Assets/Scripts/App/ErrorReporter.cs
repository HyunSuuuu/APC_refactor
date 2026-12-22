using System.Collections.Generic;
using APC.Rules;
using UnityEngine;
using VContainer.Unity;

namespace APC.App
{
    /// <summary>
    /// 에러 · 예외 로그를 지표(`MetricEvents.Error`)로도 보낸다 (R10-2). Unity 것 · 우리 것 모두 `Application.logMessageReceived`로 받는다.
    /// 릴리즈 빌드에는 정보 · 경고 로그가 없으니(`GameLog`) 기기에서 생긴 문제는 이것으로만 보인다.
    /// </summary>
    public sealed class ErrorReporter : IStartable, System.IDisposable
    {
        const int MaxPerSession = 20; // shortcut: 세션당 20건 · 같은 글은 1번 — 지표 서버 비용. 많이 쌓이면 샘플링으로
        const int MaxLength = 120;

        readonly IMetrics metrics;
        readonly HashSet<string> sent = new();
        bool sending;

        public ErrorReporter(IMetrics metrics) => this.metrics = metrics;

        public void Start() => Application.logMessageReceived += OnLog;

        public void Dispose() => Application.logMessageReceived -= OnLog;

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (sending || sent.Count >= MaxPerSession) return; // 보내다가 난 에러는 다시 보내지 않는다
            var message = Cut(condition);
            if (!sent.Add(message)) return;
            sending = true;
            try { metrics.Log(MetricEvents.Error, ("type", type.ToString()), ("message", message), ("where", Cut(FirstLine(stackTrace)))); }
            finally { sending = false; }
        }

        // 스택 첫 줄 중 Debug · GameLog 호출 줄은 건너뛴다 — 부른 곳이 보이게
        static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var start = 0;
            while (start < s.Length)
            {
                var end = s.IndexOf('\n', start);
                if (end < 0) end = s.Length;
                if (!At(s, start, "UnityEngine.Debug") && !At(s, start, "APC.GameLog")) return s.Substring(start, end - start);
                start = end + 1;
            }
            return "";
        }

        static bool At(string s, int index, string prefix) => string.CompareOrdinal(s, index, prefix, 0, prefix.Length) == 0;

        static string Cut(string s) => s == null ? "" : s.Length <= MaxLength ? s : s.Substring(0, MaxLength);
    }
}

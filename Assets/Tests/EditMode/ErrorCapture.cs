using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace APC.Tests
{
    /// <summary>
    /// Play를 도는 테스트의 오류 · 예외 · Assert 로그 모으기 (R14). Play 진입(도메인 리로드)을 넘어 남도록 SessionState에 둔다 — LogAssert는 씬 로드 중 로그를 못 잡았다.
    /// </summary>
    static class ErrorCapture
    {
        const string OnKey = "APC.SceneSmoke.On", ErrorsKey = "APC.SceneSmoke.Errors";

        [InitializeOnLoadMethod]
        static void Hook() => Application.logMessageReceived += (message, stack, type) =>
        {
            if (!SessionState.GetBool(OnKey, false) || type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            SessionState.SetString(ErrorsKey, SessionState.GetString(ErrorsKey, "") + $"[{type}] {message}\n");
        };

        public static void Begin()
        {
            LogAssert.ignoreFailingMessages = true; // End에서 한꺼번에 본다
            SessionState.SetString(ErrorsKey, "");
            SessionState.SetBool(OnKey, true);
        }

        /// <summary>모은 로그 (없으면 빈 글자).</summary>
        public static string End()
        {
            SessionState.SetBool(OnKey, false);
            return SessionState.GetString(ErrorsKey, "");
        }
    }
}

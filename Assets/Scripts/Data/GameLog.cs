using System.Diagnostics;

namespace APC
{
    /// <summary>
    /// 게임 로그 (R10-2). 정보 · 경고는 에디터 · 개발 빌드(또는 심볼 `APC_LOG`)에서만 — 릴리즈 빌드는 호출째 빠져 인자 문자열도 만들지 않는다.
    /// 에러는 그대로 `Debug.LogError` · `LogException`(릴리즈에도 남음) — `App.ErrorReporter`가 지표로도 보낸다.
    /// 가장 아래 층(APC.Data)에 둬서 Game · UI · Services · Debug가 다 쓴다. 에디터 도구(APC.Editor)는 `Debug.Log` 그대로.
    /// </summary>
    public static class GameLog
    {
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("APC_LOG")]
        public static void Info(object message, UnityEngine.Object context = null) => UnityEngine.Debug.Log(message, context);

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("APC_LOG")]
        public static void Warn(object message, UnityEngine.Object context = null) => UnityEngine.Debug.LogWarning(message, context);
    }
}

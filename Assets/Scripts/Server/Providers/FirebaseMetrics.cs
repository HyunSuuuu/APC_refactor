using System;
using System.Collections.Generic;
using UnityEngine;
#if APC_FIREBASE
using Firebase.Analytics;
#endif

namespace APC.Server
{
    /// <summary>
    /// Firebase Analytics로 지표 보내기 (2026-12-10). 콘솔 → Analytics → Events · DebugView.
    /// Android · iOS에서만 실제로 보낸다 (에디터 · PC에서는 SDK가 아무것도 안 함). 콘솔 반영은 몇 시간 ~ 하루 — 바로 보려면 DebugView.
    /// </summary>
    public sealed class FirebaseMetrics : IMetricsSender
    {
        public void Send(string name, IReadOnlyList<(string key, object value)> values)
        {
#if APC_FIREBASE
            try
            {
                var parameters = new Parameter[values.Count];
                for (int i = 0; i < values.Count; i++)
                {
                    var (key, value) = values[i];
                    parameters[i] = value switch
                    {
                        int n => new Parameter(key, n),
                        long n => new Parameter(key, n),
                        float n => new Parameter(key, n),
                        double n => new Parameter(key, n),
                        bool b => new Parameter(key, b ? 1L : 0L), // Analytics에 bool 타입 없음
                        _ => new Parameter(key, value?.ToString() ?? ""),
                    };
                }
                FirebaseAnalytics.LogEvent(name, parameters);
            }
            catch (Exception e)
            {
                GameLog.Warn($"[Metrics] Firebase 이벤트 '{name}' 실패 : {e.Message}");
            }
#endif
        }
    }
}

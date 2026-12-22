using System.Collections.Generic;
using BackEnd;
using UnityEngine;

namespace APC.Server
{
    /// <summary>뒤끝 GameLog로 지표 보내기 (2026-12-10). 콘솔 → 로그 관리에서 이벤트 이름(로그 타입)별로 본다. 비동기 — 기다리지 않음.</summary>
    public sealed class BackendMetrics : IMetricsSender
    {
        public void Send(string name, IReadOnlyList<(string key, object value)> values)
        {
            var param = new Param();
            foreach (var (key, value) in values)
            {
                switch (value)
                {
                    case int i: param.Add(key, i); break;
                    case long l: param.Add(key, l); break;
                    case float f: param.Add(key, f); break;
                    case double d: param.Add(key, d); break;
                    case bool b: param.Add(key, b); break;
                    default: param.Add(key, value?.ToString() ?? ""); break;
                }
            }
            Backend.GameLog.InsertLogV2(name, param, bro =>
            {
                if (!bro.IsSuccess()) GameLog.Warn($"[Metrics] 뒤끝 로그 '{name}' 실패 : {bro}");
            });
        }
    }
}

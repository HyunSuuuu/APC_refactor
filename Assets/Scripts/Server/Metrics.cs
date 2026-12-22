using System.Collections.Generic;
using APC.Rules;
using UnityEngine;

namespace APC.Server
{
    /// <summary>
    /// 유저 지표(이벤트) 보내기 — 서버 구현(<see cref="IGameServer.Metrics"/>)이 받는다 (2026-12-10).
    /// 뒤끝 = GameLog(콘솔 로그), Firebase = Analytics(콘솔 대시보드). 어느 쪽인지는 ServerConfig.provider를 따른다.
    /// 게임 코드는 <see cref="IMetrics"/>만 주입받아 부른다 (R5-2: 옛 정적 창구). 연결 전(초기화 · 로그인 · 오프라인)에 온 것은 모아 두었다가 연결되면 보낸다.
    /// 이벤트 · 값 이름은 <see cref="MetricEvents"/>(Rules) — 두 서버 대시보드에 같은 이름으로 쌓이게.
    /// </summary>
    public sealed class Metrics : IMetrics
    {
        const int MaxPending = 200; // 오래 오프라인이면 오래된 것부터 버림

        readonly ServerService server;
        readonly Queue<(string name, (string key, object value)[] values)> pending = new();

        public Metrics(ServerService server)
        {
            this.server = server;
            server.Connected += Flush;
        }

        public void Log(string name, params (string key, object value)[] values)
        {
#if UNITY_EDITOR
            GameLog.Info($"[Metrics] {name} {string.Join(" ", System.Array.ConvertAll(values, v => $"{v.key}={v.value}"))}{(server.IsOnline ? "" : " (연결되면 보냄)")}");
#endif
            if (server.IsOnline && server.Server != null)
            {
                server.Server.Metrics.Send(name, values);
                return;
            }
            if (pending.Count >= MaxPending) pending.Dequeue();
            pending.Enqueue((name, values));
        }

        /// <summary>연결됐을 때 — 모아 둔 것을 보낸다.</summary>
        void Flush()
        {
            var sender = server.Server;
            if (sender == null) return;
            while (pending.Count > 0)
            {
                var (name, values) = pending.Dequeue();
                sender.Metrics.Send(name, values);
            }
        }
    }

    /// <summary>지표 보내기 구현 (서버마다 하나). 실패해도 게임에 영향 없게 — 예외를 던지지 않고 로그만.</summary>
    public interface IMetricsSender
    {
        void Send(string name, IReadOnlyList<(string key, object value)> values);
    }
}

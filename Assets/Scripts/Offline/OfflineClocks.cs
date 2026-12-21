using System;
using System.Diagnostics;
using System.Threading.Tasks;
using APC.Rules;
using UnityEngine;

namespace APC.Offline
{
    /// <summary>오프라인 정산용 시계 (GDD 9.7). 1번 = 기기 시계, 2번 = 서버 시계.</summary>
    public interface IOfflineClock
    {
        /// <summary>네트워크 없이 바로 알 수 있는 현재 시각 (종료 저장용). 모르면 false.</summary>
        bool TryGetNow(out long unixMs);

        /// <summary>현재 시각을 새로 받아온다 (복귀 정산용). 실패하면 ok = false.</summary>
        Task<(bool ok, long unixMs, long latencyMs)> FetchNowAsync();
    }

    /// <summary>1번: 기기 시계. 조작할 수 있다.</summary>
    public sealed class DeviceClock : IOfflineClock
    {
        public bool TryGetNow(out long unixMs)
        {
            unixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return true;
        }

        public Task<(bool ok, long unixMs, long latencyMs)> FetchNowAsync()
            => Task.FromResult((true, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 0L));
    }

    /// <summary>
    /// 2번: 서버 시계 (2026-12-04 google `Date` 헤더 → 게임 서버(<see cref="IServerClock"/>, 지금은 뒤끝 `GetServerTime`, ms 단위)).
    /// 받아온 시각을 `realtimeSinceStartup`(기기 시계와 무관하게 흐름)에 묶어 두므로, 실행 중 기기 시계를 바꿔도 종료 시각이 틀어지지 않는다.
    /// </summary>
    public sealed class GameServerClock : IOfflineClock
    {
        bool hasAnchor;
        long anchorUnixMs;
        double anchorRealtime;
        readonly IServerClock server; // R5-2: 옛 정적 ServerService

        public GameServerClock(IServerClock server) => this.server = server;

        /// <summary>한 번이라도 서버 시각을 받아왔는가.</summary>
        public bool HasAnchor => hasAnchor;

        public bool TryGetNow(out long unixMs)
        {
            unixMs = hasAnchor ? anchorUnixMs + (long)((Time.realtimeSinceStartupAsDouble - anchorRealtime) * 1000.0) : 0L;
            return hasAnchor;
        }

        public async Task<(bool ok, long unixMs, long latencyMs)> FetchNowAsync()
        {
            if (server == null || !server.IsReady)
            {
                UnityEngine.Debug.LogWarning("[Offline] 서버 시각을 받지 못했습니다: 게임 서버 초기화 안 됨");
                return (false, 0L, 0L);
            }
            var stopwatch = Stopwatch.StartNew();
            var (ok, serverMs) = await server.GetServerTimeAsync();
            stopwatch.Stop();
            if (!ok)
            {
                UnityEngine.Debug.LogWarning("[Offline] 서버 시각을 받지 못했습니다");
                return (false, 0L, stopwatch.ElapsedMilliseconds);
            }

            // 응답이 오는 데 걸린 시간의 절반만큼 앞당겨 보정
            var now = serverMs + stopwatch.ElapsedMilliseconds / 2;
            hasAnchor = true;
            anchorUnixMs = now;
            anchorRealtime = Time.realtimeSinceStartupAsDouble;
            return (true, now, stopwatch.ElapsedMilliseconds);
        }
    }
}

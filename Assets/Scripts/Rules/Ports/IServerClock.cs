using System.Threading.Tasks;

namespace APC.Rules
{
    /// <summary>게임 서버 시각 (R5-2). 오프라인 정산 2번 시계가 쓴다. 구현은 `APC.Server.ServerService`.</summary>
    public interface IServerClock
    {
        /// <summary>서버 초기화가 끝나 시각을 물을 수 있는지.</summary>
        bool IsReady { get; }

        /// <summary>서버 현재 시각 (UTC 유닉스 ms).</summary>
        Task<(bool ok, long unixMs)> GetServerTimeAsync();
    }
}

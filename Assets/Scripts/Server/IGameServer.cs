using System.Threading.Tasks;

namespace APC.Server
{
    /// <summary>서버 구현 종류. ServerConfig에서 하나를 고른다.</summary>
    public enum ServerProvider
    {
        /// <summary>뒤끝 — 메인</summary>
        Backend = 0,
        /// <summary>Firebase — 서브 (SDK를 넣고 APC_FIREBASE를 정의해야 동작)</summary>
        Firebase = 1,
        /// <summary>자체 서버 — 아직 구현 안 함</summary>
        SelfHosted = 2,
        // 3 = 뒤끝 데이터베이스(2026-12-08 ~ 09, 프리뷰 콘솔 버그로 그만 씀) — 2026-12-10 삭제. 번호는 다시 쓰지 않는다
    }

    /// <summary>
    /// 게임 코드가 서버에 접근하는 유일한 통로. 뒤끝 · Firebase · 자체 서버가 이걸 구현한다.
    /// 게임 코드는 SDK(BackEnd · Firebase)를 직접 부르지 않는다. 서버 시각은 다음 단계에서 추가한다.
    /// </summary>
    public interface IGameServer
    {
        ServerProvider Provider { get; }

        /// <summary>SDK 초기화. 성공하면 true. 메인 스레드에서 한 번만 부른다.</summary>
        Task<bool> InitializeAsync();

        /// <summary>로그인 (지금은 게스트 — 기기에 묶인 계정). 성공하면 true.</summary>
        Task<bool> LoginAsync();

        /// <summary>로그인한 계정 ID. 로그인 전이면 null.</summary>
        string UserId { get; }

        /// <summary>세이브 DAO (읽기 · 쓰기 · 지우기). 로그인 뒤에 쓴다.</summary>
        ISaveDao Save { get; }

        /// <summary>유저 지표 보내기. 게임 코드는 `Rules.IMetrics`(구현 `Metrics`)로 부른다 (연결 전엔 모아 둠).</summary>
        IMetricsSender Metrics { get; }

        /// <summary>서버 현재 시각 (UTC 유닉스 ms). 기기 시계를 바꿔도 영향 없음 — 오프라인 보상 2번 모드가 쓴다.</summary>
        Task<(bool ok, long unixMs)> GetServerTimeAsync();
    }
}

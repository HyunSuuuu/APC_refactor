using VContainer;

namespace APC.App
{
    /// <summary>
    /// 성 맵 `NewGame` 컨테이너 (2026-12-25 사용자: 성 맵이 본 게임): 전체 맵 등록 + 거미줄 작업장 · 날씨 · 특성 교육 · 성장 카드.
    /// 조별 출동 시안(`NewGame_Teams`)은 그대로 <see cref="FullMapLifetimeScope"/> 쪽이라 이 기능이 없다.
    /// </summary>
    public sealed class CastleLifetimeScope : FullMapLifetimeScope
    {
        protected override void ConfigureIdea(IContainerBuilder builder) => IdeaLifetimeScope.Register(builder);
    }
}

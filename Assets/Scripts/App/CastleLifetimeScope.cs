using VContainer;
using VContainer.Unity;

namespace APC.App
{
    /// <summary>
    /// 성 맵 `NewGame` 컨테이너 (2026-12-25 사용자: 성 맵이 본 게임): 전체 맵 등록 + 작업장 · 날씨 · 특성 교육 · 성장 카드 + 재미 기능 묶음(`Fun.FunPack`).
    /// 조별 출동 시안(`NewGame_Teams`)은 그대로 <see cref="FullMapLifetimeScope"/> 쪽이라 이 기능이 없다.
    /// </summary>
    public sealed class CastleLifetimeScope : FullMapLifetimeScope
    {
        protected override void ConfigureIdea(IContainerBuilder builder)
        {
            IdeaLifetimeScope.Register(builder);
            builder.RegisterEntryPoint<Fun.FunPack>(Lifetime.Scoped).AsSelf();
        }
    }
}

using VContainer;

namespace APC.App
{
    /// <summary>발표 시안 2 `NewGame_Teams` 컨테이너 (R14, 원본 2026-12-23): 전체 맵 + 조별 출동(`TeamShow`).</summary>
    public sealed class TeamShowLifetimeScope : FullMapLifetimeScope
    {
        protected override void ConfigureShow(IContainerBuilder builder) => Scene<Site.TeamShow>(builder);
    }
}

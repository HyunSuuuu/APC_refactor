using VContainer;

namespace APC.Core
{
    /// <summary>
    /// 디버그 · 에디터 도구 · MCP 전용 컨테이너 조회 (R2-6). 게임 코드는 쓰지 않는다 — 주입으로 받는다.
    /// 디버그 메뉴가 일반 빌드에서도 켜져 있어(`DebugMenu.releaseBuild`) 항상 컴파일된다. 출시 전 정리는 R13.
    /// MCP: `APC.Core.DebugServices.Get&lt;APC.Site.SiteGrid&gt;()` — Play 중 Game 스코프가 있을 때만, 없거나 등록 안 된 형이면 null.
    /// </summary>
    public static class DebugServices
    {
        public static T Get<T>() where T : class
            => Spawn.Resolver != null && Spawn.Resolver.TryResolve<T>(out var service) ? service : null;
    }
}

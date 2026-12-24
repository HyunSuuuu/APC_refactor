using VContainer;

namespace APC.App
{
    /// <summary>캡슐토이 맵 시안 `Lab/ToyLook/ToyLook_Test` 컨테이너 (R14, 원본 M57): Game 등록 + 2층 캡슐 맵 (세이브는 원본처럼 그대로).</summary>
    public sealed class CapsuleLifetimeScope : GameLifetimeScope
    {
        protected override void ConfigurePrototypes(IContainerBuilder builder)
        {
            builder.Register<Site.FullMap>(_ => null, Lifetime.Scoped);
            Scene<Site.CapsuleMap>(builder);
            builder.Register<Site.CannonShow>(_ => null, Lifetime.Scoped);
            builder.Register<Site.TeamShow>(_ => null, Lifetime.Scoped);
            Prototypes.RegisterNoRail(builder);
        }
    }
}

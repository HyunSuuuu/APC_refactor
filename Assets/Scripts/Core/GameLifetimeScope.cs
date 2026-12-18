using APC.Data;
using VContainer;
using VContainer.Unity;

namespace APC.Core
{
    /// <summary>
    /// Game 씬 컨테이너 (R2-1). 부모 = `ProjectLifetimeScope`(루트). 상태 서비스(R2-2) 등록, 씬 서비스는 R2-3에서 하나씩 여기로 옮긴다.
    /// </summary>
    public sealed class GameLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // 상태 서비스 (R2-2): 컨테이너가 만들고 씬이 닫힐 때 Dispose한다. 설정은 루트의 GameDatabase에서
            builder.Register(r => new Wallet(r.Resolve<GameDatabase>().Economy.StartingCash), Lifetime.Scoped);
            builder.Register(r => new LevelProgress(r.Resolve<GameDatabase>().Site), Lifetime.Scoped);
            builder.Register(r => new PlayerUpgrades(r.Resolve<GameDatabase>().Player, r.Resolve<GameDatabase>().Logistics, r.Resolve<Wallet>(), r.Resolve<LevelProgress>()), Lifetime.Scoped);
            builder.Register(r => r.Resolve<GameDatabase>().Objects is { } catalog ? new Site.ObjectInventory(catalog, r.Resolve<Wallet>(), r.Resolve<LevelProgress>()) : null, Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<GameManager>();
        }
    }
}

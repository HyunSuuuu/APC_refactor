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
            builder.RegisterComponentInHierarchy<GameSave>();

            // 씬 서비스 (R2-3): 씬에 놓인 것을 찾아 등록(꺼진 오브젝트 포함). `static Instance`는 받는 쪽이 주입받게 되는 R2-5까지 다리로 남는다
            builder.RegisterComponentInHierarchy<Site.SiteGrid>();
            builder.RegisterComponentInHierarchy<Site.SiteExpansion>();
            builder.RegisterComponentInHierarchy<Logistics.InboundQueue>();
            builder.RegisterComponentInHierarchy<Logistics.CargoPool>();
            builder.RegisterComponentInHierarchy<Logistics.Warehouse>();
            builder.RegisterComponentInHierarchy<Orders.OrderService>();
            builder.RegisterComponentInHierarchy<Contracts.ContractService>();
            builder.RegisterComponentInHierarchy<Staff.StaffService>();
            builder.RegisterComponentInHierarchy<Economy.PartService>();
            builder.RegisterComponentInHierarchy<Cameras.CameraRig>();
            builder.RegisterComponentInHierarchy<UI.TutorialGuide>();
            builder.RegisterComponentInHierarchy<UI.BeltPlacer>();
            builder.RegisterComponentInHierarchy<UI.ObjectPlacer>();
            builder.RegisterComponentInHierarchy<UI.CashFlyEffect>();
            builder.RegisterComponentInHierarchy<UI.ContractPopup>();
            builder.RegisterComponentInHierarchy<UI.SettingsPopup>();

            // R2-4: 씬의 모든 오브젝트에 주입 + 런타임 생성 통로(Spawn). 위에 등록한 컴포넌트는 두 번 주입되므로 [Inject] 메서드는 참조만 저장한다
            builder.RegisterBuildCallback(resolver =>
            {
                Spawn.Resolver = resolver;
                foreach (var root in gameObject.scene.GetRootGameObjects()) resolver.InjectGameObject(root);
            });
        }

        protected override void OnDestroy()
        {
            if (Spawn.Resolver == Container) Spawn.Resolver = null;
            base.OnDestroy();
        }
    }
}

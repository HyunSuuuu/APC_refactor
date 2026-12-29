using APC.Site;
using VContainer;

namespace APC.App
{
    /// <summary>
    /// 전체 맵 프로토타입 씬 `NewGame` 컨테이너 (R14, 원본 M59 · GDD 13.1): Game 등록 + 전체 맵 · 기차 · 대포 시안.
    /// 세이브 · 부재중 정산은 없다. 미니맵 · 건물 원형 메뉴는 씬에 놓아 둔다 (`HudTop`).
    /// </summary>
    public class FullMapLifetimeScope : GameLifetimeScope
    {
        protected override bool Saves => false;

        protected override void ConfigurePrototypes(IContainerBuilder builder)
        {
            Scene<Site.FullMap>(builder);
            builder.Register<Site.CapsuleMap>(_ => null, Lifetime.Scoped);
            Scene<Site.CannonShow>(builder);
            ConfigureShow(builder);
            Scene<Rail.RailTrack>(builder);
            Scene<Rail.TrainService>(builder);
            // 함수 등록: 생성자로 받으면 VContainer 순환 검사가 Warehouse.rail(→ RailNetwork)과 고리로 본다 (앞서 Game 씬을 돌아 형 분석이 캐시된 뒤에만 드러남)
            builder.Register(r => new Rail.RailNetwork(r.Resolve<Core.Registry<Rail.RailStation>>(), r.Resolve<Core.Registry<Logistics.LandmarkSorter>>(),
                r.Resolve<Core.Registry<Interaction.Interactor>>(), r.Resolve<Logistics.Warehouse>(), r.Resolve<Rail.TrainService>(), r.Resolve<Site.FullMap>()), Lifetime.Scoped);
            // 성 맵 (R15, 분류기 부품 = CastleWorks · StaffZones · 배치 = CenterArranger) — 같은 까닭으로 함수 등록. 성이 아닌 전체 맵에서는 상태만 있고 쓰이지 않는다
            builder.Register(r => new Site.CastleWorks(r.Resolve<Site.FullMap>(), r.Resolve<Core.Registry<Logistics.LandmarkSorter>>(), r.Resolve<Core.Wallet>()), Lifetime.Scoped);
            builder.Register(r => new Staff.StaffZones(r.Resolve<Site.FullMap>(), r.Resolve<Rail.RailTrack>(), r.Resolve<Rail.RailNetwork>(), r.Resolve<Rail.TrainService>(),
                r.Resolve<Core.Registry<Logistics.LandmarkSorter>>(), r.Resolve<Core.Registry<Rail.RailStation>>()), Lifetime.Scoped);
            builder.Register(r => new Site.CenterArranger(r.Resolve<Site.SiteGrid>(), r.Resolve<Data.GameDatabase>(), r.Resolve<Site.ObjectInventory>(), r.Resolve<Site.FullMap>(),
                r.Resolve<Core.Registry<Site.PlacedObject>>(), r.Resolve<Site.IObjectPlacing>(), r.Resolve<Rail.RailTrack>(), r.Resolve<Site.CannonShow>(),
                r.Resolve<Core.Registry<Staff.StaffWorker>>(), r.Resolve<Characters.PlayerMover>(), r.Resolve<Core.Toasts>()), Lifetime.Scoped);
            // 새 물류센터의 확인창 · 공용 알림창 (N1-1) — 시안 씬은 null
            builder.Register(r => r.Resolve<Site.FullMap>().IsCenter() ? new UI.CenterDialogs(r.Resolve<UI.DialogUI>(), r.Resolve<Core.GameManager>(), r.Resolve<Core.Ticker>()) : null, Lifetime.Scoped);
            builder.Register<Core.INotices>(r => r.Resolve<UI.CenterDialogs>(), Lifetime.Scoped);
            builder.Register(r => r.Resolve<Site.FullMap>().IsCenter() ? new Site.CenterShop(r.Resolve<Data.GameDatabase>(), r.Resolve<Site.SiteExpansion>(), r.Resolve<Core.Registry<Site.PlacedObject>>()) : null, Lifetime.Scoped);
            builder.Register(r => r.Resolve<Site.FullMap>().IsCenter() ? Logistics.DroppedCash.Create(r) : null, Lifetime.Scoped); // 떨어진 돈 (N2-2)
            builder.Register(r => r.Resolve<Site.FullMap>().IsCenter() ? Staff.TrainingDesk.Create(r) : null, Lifetime.Scoped); // 교육 (N6)
            Scene<UI.StartScreen>(builder);
            Scene<Site.FullMapStart>(builder);
            Scene<UI.ObjectBuyPage>(builder);
            Scene<UI.RailPlacer>(builder);
            builder.Register<Rail.IRailDrawing>(r => r.Resolve<UI.RailPlacer>(), Lifetime.Scoped);
            builder.RegisterBuildCallback(resolver =>
            {
                if (!resolver.Resolve<Site.FullMap>().IsCenter()) return;
                Site.LockedArea.Create(resolver); // 잠긴 구역 (N2-3)
                UI.ShopNews.Attach(resolver);
                if (resolver.Resolve<UI.StartScreen>() is { } start && resolver.Resolve<Data.GameDatabase>().Center.StartScreen) start.gameObject.SetActive(true);
            });
        }

        /// <summary>조별 출동 시안(`NewGame_Teams`)만 진짜 TeamShow.</summary>
        protected virtual void ConfigureShow(IContainerBuilder builder) => builder.Register<Site.TeamShow>(_ => null, Lifetime.Scoped);
    }
}

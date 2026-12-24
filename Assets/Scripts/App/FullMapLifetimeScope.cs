using VContainer;

namespace APC.App
{
    /// <summary>
    /// 전체 맵 프로토타입 씬 `NewGame` 컨테이너 (R14, 원본 M59 · 문서 `Full_설계.md`): Game 등록 + 전체 맵 · 기차 · 대포 시안.
    /// 세이브 · 부재중 정산은 없다. 미니맵은 여기서 만든다 (원본은 FullMap이 UI를 직접 불렀다 — 게임 층이 UI를 모르게).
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
                r.Resolve<Core.Registry<Logistics.OutboundBay>>(), r.Resolve<Logistics.Warehouse>(), r.Resolve<Rail.TrainService>()), Lifetime.Scoped);
            Scene<UI.RailPlacer>(builder);
            builder.Register<Rail.IRailDrawing>(r => r.Resolve<UI.RailPlacer>(), Lifetime.Scoped);
            builder.RegisterBuildCallback(resolver => UI.MiniMap.Create(resolver));
        }

        /// <summary>조별 출동 시안(`NewGame_Teams`)만 진짜 TeamShow.</summary>
        protected virtual void ConfigureShow(IContainerBuilder builder) => builder.Register<Site.TeamShow>(_ => null, Lifetime.Scoped);
    }
}

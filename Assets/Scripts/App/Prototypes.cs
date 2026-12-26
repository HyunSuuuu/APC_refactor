using APC.Core;
using VContainer;

namespace APC.App
{
    /// <summary>
    /// 프로토타입 기능 목록 (R14, 원본 2026-12-17 ~ 12-23 시안). Game 씬은 모두 빈 자리(null)로 두고, 프로토타입 씬 스코프가 자기 것만 진짜로 바꾼다.
    /// 게임 코드는 `[Inject]`로 받아 null이면 옛 규칙 — 원본의 `X.Instance == null` 분기와 같은 뜻.
    /// 새 프로토타입 기능을 넣으면 여기(빈 자리)와 그 씬 스코프(진짜) 두 곳에 적는다.
    /// </summary>
    static class Prototypes
    {
        public static void RegisterNone(IContainerBuilder builder)
        {
            builder.Register<Site.FullMap>(_ => null, Lifetime.Scoped);
            builder.Register<Site.CapsuleMap>(_ => null, Lifetime.Scoped);
            builder.Register<Site.CannonShow>(_ => null, Lifetime.Scoped);
            builder.Register<Site.TeamShow>(_ => null, Lifetime.Scoped);
            RegisterNoRail(builder);
        }

        /// <summary>아이디어 시연 기능 (IdeaProposal — 신선 작업장 · 특성 · 성장 카드): `IdeaLifetimeScope`만 진짜로 등록한다.</summary>
        public static void RegisterNoIdea(IContainerBuilder builder)
        {
            builder.Register<GrowthPerks>(_ => null, Lifetime.Scoped);
            builder.Register<Workshop.WorkshopService>(_ => null, Lifetime.Scoped);
            builder.Register<Workshop.MarketService>(_ => null, Lifetime.Scoped);
            builder.Register<Staff.TraitService>(_ => null, Lifetime.Scoped);
            RegisterNoFun(builder);
        }

        /// <summary>재미 기능 묶음 (경력 · 팀워크 · 방침 · 의뢰 · 황금 택배 · 너구리 · 콤보 · 알바왕): `CastleLifetimeScope`만 진짜로 등록한다.</summary>
        public static void RegisterNoFun(IContainerBuilder builder) => builder.Register<Fun.FunPack>(_ => null, Lifetime.Scoped);

        public static void RegisterNoRail(IContainerBuilder builder)
        {
            builder.Register<Rail.RailTrack>(_ => null, Lifetime.Scoped);
            builder.Register<Rail.TrainService>(_ => null, Lifetime.Scoped);
            builder.Register<Rail.RailNetwork>(_ => null, Lifetime.Scoped);
            builder.Register<Rail.IRailDrawing>(_ => null, Lifetime.Scoped);
            RegisterNoCastle(builder);
        }

        /// <summary>성 맵 서비스 (R15): 레일이 없는 씬엔 성 맵도 없다.</summary>
        static void RegisterNoCastle(IContainerBuilder builder)
        {
            builder.Register<Site.CastleWorks>(_ => null, Lifetime.Scoped);
            builder.Register<Site.CastleArranger>(_ => null, Lifetime.Scoped);
            builder.Register<Staff.StaffZones>(_ => null, Lifetime.Scoped);
        }
    }
}

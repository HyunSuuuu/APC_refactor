using APC.Core;
using APC.Data;
using VContainer;
using VContainer.Unity;

namespace APC.App
{
    /// <summary>
    /// 아이디어 시연 씬 `Scenes/IdeaDemo` 컨테이너 (IdeaProposal 6장): Game 등록 + 신선 작업장 · 날씨 · 급한 주문 · 특성 교육 · 레벨업 카드.
    /// 세이브 없음 — 시연 진행이 실제 게임 저장을 건드리지 않는다.
    /// </summary>
    public sealed class IdeaLifetimeScope : GameLifetimeScope
    {
        protected override bool Saves => false;

        protected override void ConfigureIdea(IContainerBuilder builder)
        {
            Register(builder);
            Prototypes.RegisterNoFun(builder);
        }

        /// <summary>아이디어 서비스 넷 — 성 맵(`CastleLifetimeScope`)도 같은 것을 쓴다.</summary>
        internal static void Register(IContainerBuilder builder)
        {
            builder.Register(r => new GrowthPerks(r.Resolve<GameDatabase>().Growth, r.Resolve<Wallet>(), r.Resolve<LevelProgress>()), Lifetime.Scoped);
            builder.Register<Workshop.WorkshopService>(Lifetime.Scoped);
            // 날씨는 하루를 보고 바뀐다 — PartService는 씬 컴포넌트라 부를 때 꺼낸다 (순환 피함)
            builder.Register(r => new Workshop.MarketService(r.Resolve<GameDatabase>(), r.Resolve<Workshop.WorkshopService>(), r.Resolve<GrowthPerks>(), r.Resolve<Wallet>(), r.Resolve<Toasts>(), () => r.Resolve<Economy.PartService>()), Lifetime.Scoped)
                .AsSelf().AsImplementedInterfaces();
            builder.RegisterEntryPoint<Staff.TraitService>().AsSelf();
        }
    }
}

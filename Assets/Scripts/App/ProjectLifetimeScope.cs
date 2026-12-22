using APC.Data;
using APC.Rules;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace APC.App
{
    /// <summary>
    /// 씬과 무관한 루트 컨테이너 (R2-1). `VContainerSettings`(Assets/Settings)가 이 프리팹을 루트로 띄우고, 씬의 `GameLifetimeScope`가 자식이 된다.
    /// 설정 SO · 서버 · 지표 · 광고 등록. R5-2: Services 층(APC.Server · APC.Ads)은 Rules 인터페이스(ISaveStore · IServerClock · IMetrics · IAds)로만 내보낸다.
    /// </summary>
    public sealed class ProjectLifetimeScope : LifetimeScope
    {
        [SerializeField] GameDatabase database;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(database);
            // 서버 (R5-2: 옛 BeforeSceneLoad 정적 싱글톤) — 만들 때 로컬 세이브를 동기로 읽는다. DontDestroyOnLoad
            var server = Server.ServerService.Create();
            var metrics = new Server.Metrics(server);
            builder.RegisterInstance(server).As<ISaveStore>().As<IServerClock>().AsSelf();
            builder.RegisterInstance(metrics).As<IMetrics>();
            var ads = Ads.AdService.Create(metrics); // 광고 (R2-5) — 씬과 무관, DontDestroyOnLoad
            builder.RegisterInstance(ads).As<IAds>();
            builder.RegisterEntryPoint<ErrorReporter>(); // R10-2: 에러 · 예외 → 지표
        }
    }
}

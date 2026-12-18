using APC.Data;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace APC.Core
{
    /// <summary>
    /// 씬과 무관한 루트 컨테이너 (R2-1). `VContainerSettings`(Assets/Settings)가 이 프리팹을 루트로 띄우고, 씬의 `GameLifetimeScope`가 자식이 된다.
    /// 설정 SO · 광고(R2-5) 등록. 서버(`ServerService`)는 정적 창구 그대로 (R2-5 메모).
    /// </summary>
    public sealed class ProjectLifetimeScope : LifetimeScope
    {
        [SerializeField] GameDatabase database;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(database);
            var ads = Ads.AdService.Create(); // 광고 (R2-5) — 씬과 무관, DontDestroyOnLoad
            builder.Register(_ => ads, Lifetime.Singleton);
        }
    }
}

using APC.Data;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace APC.Core
{
    /// <summary>
    /// 씬과 무관한 루트 컨테이너 (R2-1). `VContainerSettings`(Assets/Settings)가 이 프리팹을 루트로 띄우고, 씬의 `GameLifetimeScope`가 자식이 된다.
    /// 지금은 설정 SO만 등록 — 서버 · 광고 · 지표는 R2-3에서 옮긴다.
    /// </summary>
    public sealed class ProjectLifetimeScope : LifetimeScope
    {
        [SerializeField] GameDatabase database;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(database);
        }
    }
}

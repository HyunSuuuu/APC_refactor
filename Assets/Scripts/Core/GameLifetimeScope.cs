using VContainer;
using VContainer.Unity;

namespace APC.Core
{
    /// <summary>
    /// Game 씬 컨테이너 (R2-1). 부모 = `ProjectLifetimeScope`(루트). 씬 서비스는 R2-2 · R2-3에서 하나씩 여기로 옮긴다.
    /// </summary>
    public sealed class GameLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterComponentInHierarchy<GameManager>();
        }
    }
}

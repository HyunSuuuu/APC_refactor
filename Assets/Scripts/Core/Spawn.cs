using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace APC.Core
{
    /// <summary>
    /// 런타임 생성 통로 (R2-4). `Object.Instantiate`와 인자 · 결과가 같고, 만든 뒤 Game 컨테이너가 있으면 계층 전체에 주입한다.
    /// 생성 순서는 Unity 그대로(Awake · OnEnable → 주입) — 주입받은 값은 Start 이후에 쓴다. 풀은 만들 때 한 번만 주입된다.
    /// static 함수(`BeltJunction.Create` 등)에서도 쓰려고 정적 통로로 둔다. shortcut: 받는 쪽이 모두 주입받게 되면(R2-5) `IObjectResolver`를 직접 받아도 된다.
    /// </summary>
    public static class Spawn
    {
        /// <summary>지금 Game 스코프의 컨테이너 (`GameLifetimeScope`가 빌드할 때 넣고 사라질 때 비운다). 없으면 그냥 만든다.</summary>
        public static IObjectResolver Resolver { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Resolver = null;

        public static GameObject Instantiate(GameObject prefab) => Inject(Object.Instantiate(prefab));
        public static GameObject Instantiate(GameObject prefab, Transform parent) => Inject(Object.Instantiate(prefab, parent));
        public static GameObject Instantiate(GameObject prefab, Transform parent, bool worldPositionStays) => Inject(Object.Instantiate(prefab, parent, worldPositionStays));
        public static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation) => Inject(Object.Instantiate(prefab, position, rotation));
        public static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent) => Inject(Object.Instantiate(prefab, position, rotation, parent));

        public static T Instantiate<T>(T prefab) where T : Component => Inject(Object.Instantiate(prefab));
        public static T Instantiate<T>(T prefab, Transform parent) where T : Component => Inject(Object.Instantiate(prefab, parent));
        public static T Instantiate<T>(T prefab, Transform parent, bool worldPositionStays) where T : Component => Inject(Object.Instantiate(prefab, parent, worldPositionStays));
        public static T Instantiate<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component => Inject(Object.Instantiate(prefab, position, rotation));
        public static T Instantiate<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent) where T : Component => Inject(Object.Instantiate(prefab, position, rotation, parent));

        /// <summary>코드로 만든 오브젝트(`new GameObject` + `AddComponent`)에 주입.</summary>
        public static GameObject Inject(GameObject go)
        {
            if (Resolver != null && go != null) Resolver.InjectGameObject(go);
            return go;
        }

        static T Inject<T>(T component) where T : Component
        {
            if (component != null) Inject(component.gameObject);
            return component;
        }
    }
}

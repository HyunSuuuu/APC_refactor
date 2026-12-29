using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace APC.Core
{
    /// <summary>
    /// 런타임 생성 통로 (R2-4). `Object.Instantiate`와 인자 · 결과가 같고, Game 컨테이너가 있으면 계층 전체에 주입한다.
    /// 주입은 Awake 전(R2-5): 원본을 잠깐 끈 채 복제 → 주입 → 켬. 그래서 Awake · OnEnable에서 주입받은 값을 쓸 수 있고, 돌아왔을 때는 Awake까지 끝나 있다(Unity와 같음).
    /// 예외: 켜진 씬 오브젝트를 복제할 때는 원본을 끄면 OnDisable이 불리므로 복제 → 주입(Awake 뒤) 순서.
    /// static 함수(`BeltJunction.Create` 등)에서도 쓰려고 정적 통로로 둔다.
    /// </summary>
    public static class Spawn
    {
        /// <summary>지금 Game 스코프의 컨테이너 (`GameLifetimeScope`가 빌드할 때 넣고 사라질 때 비운다). 없으면 그냥 만든다.</summary>
        public static IObjectResolver Resolver { get; private set; }

        /// <summary>씬 컨테이너가 빌드될 때 (GameLifetimeScope, R5: App 층이라 setter 대신).</summary>
        public static void Bind(IObjectResolver resolver) => Resolver = resolver;

        /// <summary>그 컨테이너가 닫힐 때 — 다른 씬의 것이면 그대로.</summary>
        public static void Unbind(IObjectResolver resolver)
        {
            if (Resolver == resolver) Resolver = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Resolver = null;

        public static GameObject Instantiate(GameObject prefab) => Create(prefab, prefab, p => Object.Instantiate(p));
        public static GameObject Instantiate(GameObject prefab, Transform parent) => Create(prefab, prefab, p => Object.Instantiate(p, parent));
        public static GameObject Instantiate(GameObject prefab, Transform parent, bool worldPositionStays) => Create(prefab, prefab, p => Object.Instantiate(p, parent, worldPositionStays));
        public static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation) => Create(prefab, prefab, p => Object.Instantiate(p, position, rotation));
        public static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent) => Create(prefab, prefab, p => Object.Instantiate(p, position, rotation, parent));

        public static T Instantiate<T>(T prefab) where T : Component => Create(prefab, prefab.gameObject, p => Object.Instantiate(p));
        public static T Instantiate<T>(T prefab, Transform parent) where T : Component => Create(prefab, prefab.gameObject, p => Object.Instantiate(p, parent));
        public static T Instantiate<T>(T prefab, Transform parent, bool worldPositionStays) where T : Component => Create(prefab, prefab.gameObject, p => Object.Instantiate(p, parent, worldPositionStays));
        public static T Instantiate<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component => Create(prefab, prefab.gameObject, p => Object.Instantiate(p, position, rotation));
        public static T Instantiate<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent) where T : Component => Create(prefab, prefab.gameObject, p => Object.Instantiate(p, position, rotation, parent));

        /// <summary>코드로 만든 오브젝트(`new GameObject` + `AddComponent`)에 주입 — Awake 뒤라 주입값은 Start부터.</summary>
        public static GameObject Inject(GameObject go)
        {
            if (Resolver != null && go != null) Resolver.InjectGameObject(go);
            return go;
        }

        static T Create<T>(T prefab, GameObject source, Func<T, T> instantiate) where T : Object
        {
            var resolver = Resolver;
            if (resolver == null) return instantiate(prefab);
            var active = source.activeSelf;
            if (!active || source.scene.IsValid()) // 꺼진 템플릿 · 켜진 씬 오브젝트: 원본을 건드리지 않는다
            {
                var copy = instantiate(prefab);
                resolver.InjectGameObject(GameObjectOf(copy));
                return copy;
            }
#if UNITY_EDITOR
            var dirty = UnityEditor.EditorUtility.IsDirty(source);
#endif
            source.SetActive(false); // 프리팹 에셋: 꺼진 채 복제해 Awake 전에 주입
            T created;
            try { created = instantiate(prefab); }
            finally
            {
                source.SetActive(true);
#if UNITY_EDITOR // 껐다 켠 것만으로 '수정됨'이 남으면 다음 SaveAssets가 메모리의 옛 내용을 파일에 덮는다 (N0-1). 원래 고치던 프리팹은 그대로 둔다
                if (!dirty) UnityEditor.EditorUtility.ClearDirty(source);
#endif
            }
            var go = GameObjectOf(created);
            resolver.InjectGameObject(go);
            go.SetActive(true);
            return created;
        }

        static GameObject GameObjectOf(Object o) => o as GameObject ?? ((Component)o).gameObject;
    }
}

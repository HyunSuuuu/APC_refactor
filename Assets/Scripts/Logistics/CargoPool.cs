using System.Collections.Generic;
using APC.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace APC.Logistics
{
    /// <summary>화물 오브젝트 풀 (체크리스트 M2-1). 씬에 하나 둔다.</summary>
    public sealed class CargoPool : MonoBehaviour
    {

        [VContainer.Inject] GameDatabase database;
        [SerializeField] Cargo prefab;
        [SerializeField, Min(0)] int prewarm = 40;

        ObjectPool<Cargo> pool;

        void Awake()
        {
            pool = new ObjectPool<Cargo>(Create, OnGet, OnRelease, c => Destroy(c.gameObject),
                collectionCheck: true, defaultCapacity: prewarm, maxSize: 1000);

            var warm = new Cargo[prewarm];
            for (var i = 0; i < prewarm; i++) warm[i] = pool.Get();
            foreach (var cargo in warm) pool.Release(cargo);
        }

#if UNITY_EDITOR
        float shownScale;

        // 인스펙터에서 상자 크기 배율을 바꾸면 이미 나온 상자 · 쌓인 자리도 바로 맞춘다 (원본 2026-12-2x — 에디터 전용이라 찾기로)
        void Update()
        {
            var scale = Cargo.ScaleOf(database);
            if (shownScale == scale) return;
            var first = shownScale == 0f;
            shownScale = scale;
            if (first) return;
            foreach (var cargo in FindObjectsByType<Cargo>(FindObjectsSortMode.None)) cargo.ResetVisualScale();
            foreach (var storage in FindObjectsByType<SharedStorage>(FindObjectsSortMode.None)) storage.Relayout();
            foreach (var shelf in FindObjectsByType<Shelf>(FindObjectsSortMode.None)) shelf.Relayout();
            foreach (var stack in FindObjectsByType<CarryStack>(FindObjectsSortMode.None)) stack.Relayout();
        }
#endif
        /// <summary>화물을 꺼내 parent 아래 localPosition에 둔다.</summary>
        public Cargo Spawn(ItemDefinition item, CargoState state, Transform parent, Vector3 localPosition)
        {
            var cargo = pool.Get();
            var t = cargo.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.localRotation = Quaternion.identity;
            cargo.Setup(item, state);
            return cargo;
        }

        internal void Release(Cargo cargo) => pool.Release(cargo);

        /// <summary>상자가 한 번이라도 쌓인 더미 (CargoRenderer가 그린다, R9-2). 주인이 지워지면 그릴 때 빠진다.</summary>
        internal readonly List<ICargoDrawn> Drawn = new();

        Cargo Create()
        {
            var cargo = Core.Spawn.Instantiate(prefab, transform);
            cargo.Pool = this;
            cargo.gameObject.SetActive(false);
            return cargo;
        }

        static void OnGet(Cargo cargo) => cargo.gameObject.SetActive(true);

        void OnRelease(Cargo cargo)
        {
            cargo.ResetForPool();
            cargo.gameObject.SetActive(false);
            cargo.transform.SetParent(transform, false);
        }
    }
}

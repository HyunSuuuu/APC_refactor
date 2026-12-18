using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 부지에 놓인 오브젝트 표시 (M31-3, 2026-11-30): 오브젝트 프리팹 뿌리에 붙어 `ObjectCatalog` id를 들고, 켜져 있는 동안 `Registry<PlacedObject>`에 등록된다(R3-1, 옛 정적 `All`).
    /// 가진 개수 = 보관함 + 놓인 것(`CountPlaced`). 선반이면 강화 단계도 읽는다.
    /// </summary>
    public sealed class PlacedObject : MonoBehaviour
    {
        APC.Core.Registration<PlacedObject> registration; // 켜진 동안 Registry<PlacedObject>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<PlacedObject> registry) => registration.Bind(registry, this);
        [SerializeField, Tooltip("ObjectCatalog id")] string id;



        public string Id => id;

        /// <summary>강화 단계 (선반 · 휴게 물건 M46-8, 나머지 1 — 쓰레기통 강화는 M53-6에서 삭제).</summary>
        public int Stage => TryGetComponent<Logistics.Shelf>(out var shelf) ? shelf.Stage : TryGetComponent<Staff.RestSeat>(out var seat) ? seat.Stage : 1;


        void OnEnable() => registration.Enable(this);

        void OnDisable() => registration.Disable(this);
    }

    /// <summary>놓인 오브젝트 목록 질의 (R3-1: 옛 `PlacedObject` 정적 함수).</summary>
    public static class PlacedObjects
    {
        /// <summary>지금 부지에 놓인 그 종류 수 (목록이 없으면 0).</summary>
        public static int CountPlaced(this Core.Registry<PlacedObject> registry, string id)
        {
            var n = 0;
            if (registry == null) return n;
            foreach (var placed in registry)
            {
                if (placed.Id == id) n++;
            }
            return n;
        }
    }
}

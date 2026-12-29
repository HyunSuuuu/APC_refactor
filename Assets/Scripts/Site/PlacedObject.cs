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
        [Inject] Data.GameDatabase database;
        [SerializeField, Tooltip("ObjectCatalog id")] string id;


        public string Id => id;

        /// <summary>강화 단계 (선반 · 휴게 물건 M46-8, 나머지 1 — 쓰레기통 강화는 M53-6에서 삭제).</summary>
        public int Stage => TryGetComponent<Logistics.Shelf>(out var shelf) ? shelf.Stage : TryGetComponent<Staff.RestSeat>(out var seat) ? seat.Stage : 1;


        /// <summary>놓기 판정에서 작업 자리를 칸 단위로 지키지 않는 존 — 구매 발판, 방 컴퓨터(ContractPC: 알바는 안 가고, 플레이어가 닿는지는 [적용] 동선 검사만, 2026-12-08 사용자).</summary>
        public static bool Unguarded(Interaction.InteractionZone zone) => zone is Interaction.PurchasePad || zone is Contracts.ContractPC || zone is Rail.PlatformZone platform && platform.Station.Platform != platform; // 기찻길 건너편 승강장은 건물에 자리를 내준다

        /// <summary>root(놓인 오브젝트 또는 프리팹) 아래 상호작용 존들을 center · yaw에 놓았을 때의 월드 사각형.</summary>
        public static void ZoneRects(Transform root, Vector3 center, float yaw, List<Rect> result)
        {
            result.Clear();
            if (root == null) return;
            var place = Matrix4x4.TRS(center, Quaternion.Euler(0f, yaw, 0f), Vector3.one) * root.worldToLocalMatrix;
            foreach (var zone in root.GetComponentsInChildren<Interaction.InteractionZone>(true))
            {
                if (Unguarded(zone)) continue;
                var m = place * zone.transform.localToWorldMatrix;
                var half = zone.Size * 0.5f;
                var a = m.MultiplyPoint3x4(new Vector3(-half.x, 0f, -half.y));
                var b = m.MultiplyPoint3x4(new Vector3(half.x, 0f, half.y));
                result.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
            }
        }

        /// <summary>겉모습 크기 (`CenterSizeConfig`). 선반은 상자 자리도 판을 따라간다.</summary>
        void Start()
        {
            var shelf = GetComponent<Logistics.Shelf>();
            Visuals.SizedModel.Attach(gameObject, database, sizes => sizes.Of(id), Visuals.SizedModel.ModelOf(transform), _ => { if (shelf != null) shelf.Relayout(); }, transform.Find("NameLabel"));
        }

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

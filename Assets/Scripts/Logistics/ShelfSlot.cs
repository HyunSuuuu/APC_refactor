using System.Collections.Generic;
using APC.Data;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 선반 오브젝트 뿌리 (M31-2, `Assets/Prefabs/Objects/Shelf_*.prefab`): 자기 색(품목) · 용량을 들고 있다가,
    /// 생기면(Start) 같은 오브젝트의 보관함(`Shelf`)을 설정 · 등록한다. 스스로 등록하므로 어느 보관 구역에 놓이든 Warehouse가 찾는다.
    /// 옛 (M20-2): 색 보관 구역 모듈 가운데에 하나, 랙 4개 통합.
    /// </summary>
    public sealed class ShelfSlot : MonoBehaviour
    {
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        static readonly List<ShelfSlot> Registered = new();

        [SerializeField, Tooltip("이 자리 선반의 품목 (= 구역 색). 비우면 선반을 세우지 않음")] ItemDefinition item;
        [SerializeField, Min(0), Tooltip("선반 용량. 0이면 LogisticsConfig.shelfCapacity")] int capacity;
        [SerializeField, Min(1), Tooltip("이 레벨부터 쓸 수 있는 자리 (기본 모듈은 모두 1)")] int unlockLevel = 1;
        [SerializeField, Min(0), Tooltip("모듈 안 순서")] int order;
        [SerializeField, Tooltip("차지하는 바닥 반 길이 (m, 로컬). 선반 오브젝트 3 × 3칸 = 1.5 (M31-2), 옛 랙 4개 구역 3.6")] Vector2 footprintHalf = new(1.5f, 1.5f);

        public static IReadOnlyList<ShelfSlot> All => Registered;

        /// <summary>선반 + 작업 줄이 차지할 바닥 (발판 자리 피하기).</summary>
        public Rect WorldFootprint => APC.Interaction.InteractionZone.FootprintRect(transform, footprintHalf);

        public ItemDefinition Item => item;
        public int Capacity => capacity;
        public int UnlockLevel => unlockLevel;
        public int Order => order;
        public Shelf Occupant { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Registered.Clear();

        void OnEnable() => Registered.Add(this);

        void OnDisable() => Registered.Remove(this);

        void Start()
        {
            if (item == null || Occupant != null || warehouse == null) return;
            var shelf = GetComponentInChildren<Shelf>(true);
            if (shelf == null)
            {
                Debug.LogWarning($"[ShelfSlot] {name}에 보관함(Shelf)이 없습니다.", this);
                return;
            }
            warehouse.SetupShelf(this, shelf);
        }
    }
}

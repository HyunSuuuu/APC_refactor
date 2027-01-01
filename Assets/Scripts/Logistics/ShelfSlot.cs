using APC.Data;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 선반 오브젝트 뿌리 (M31-2, `Assets/Prefabs/Objects/Shelf_*.prefab`): 자기 색(품목)을 들고 있다가,
    /// 생기면(Start) 같은 오브젝트의 보관함(`Shelf`)을 설정 · 등록한다. 스스로 등록하므로 어디에 놓이든 Warehouse가 찾는다.
    /// </summary>
    public sealed class ShelfSlot : MonoBehaviour
    {
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5

        [SerializeField, Tooltip("이 선반의 품목 (= 색). 비우면 선반을 세우지 않음")] ItemDefinition item;

        public ItemDefinition Item => item;
        public Shelf Occupant { get; set; }

        void Start()
        {
            if (item == null || Occupant != null || warehouse == null) return;
            var shelf = GetComponentInChildren<Shelf>(true);
            if (shelf == null)
            {
                GameLog.Warn($"[ShelfSlot] {name}에 보관함(Shelf)이 없습니다.", this);
                return;
            }
            warehouse.SetupShelf(this, shelf);
        }
    }
}

using System.Collections.Generic;
using APC.Core;
using APC.Data;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>창고 전체의 선반 목록과 재고 집계. 씬에 하나 둔다.</summary>
    public sealed class Warehouse : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] CarriedIndex carried; // R3-1
        [Inject] Rail.RailNetwork rail; // 기차 · 역에 탄 상자도 센다
        readonly List<Shelf> shelves = new();

        public List<Shelf> Shelves => shelves; // 읽기만 한다 — 구체 타입은 foreach 박싱 방지

        /// <summary>그 품목 선반 중 빈자리가 있고 from에서 가장 가까운 것 (같은 색 선반이 여럿, GDD 7.4). 없으면 null.</summary>
        public Shelf NearestShelfWithSpace(ItemDefinition item, Vector3 from)
        {
            Shelf best = null;
            var bestDistance = float.MaxValue;
            foreach (var shelf in shelves)
            {
                if (shelf.Item != item || !shelf.HasSpace) continue;
                var d = (shelf.transform.position - from).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = shelf;
            }
            return best;
        }

        /// <summary>선반 오브젝트(랙 1개, M31-2)를 자리의 품목 · 용량으로 설정하고 등록한다 (팝 연출). ShelfSlot.Start가 부른다.</summary>
        public Shelf SetupShelf(ShelfSlot slot, Shelf shelf)
        {
            shelf.name = $"Shelf_{slot.Item.Id}";
            shelf.Setup(slot.Item, slot.Capacity > 0 ? slot.Capacity : database.Logistics.ShelfCapacity);
            slot.Occupant = shelf;
            shelves.Add(shelf);
            // 멈춘 시간에도 팝: 배치 화면(게임 멈춤)에서 꺼낸 선반이 크기 0에 머물러 안 보였다 (2026-12-01)
            FacilityPop.Play(shelf.transform, database.Logistics.FacilityPopDuration).SetUpdate(true);
            return shelf;
        }

        /// <summary>선반 오브젝트가 사라질 때 (배치에서 뺌 · 모듈 철거, M31-2).</summary>
        public void Unregister(Shelf shelf) => shelves.Remove(shelf);

        // ── 선반 단계 (GDD 7.4 · 19b, M31-2 2026-11-30: 선반마다 따로 — 옛 보관 모듈 단위). 용량 = Shelf.CapacityAt → 랙 1개 6 · 8 · 10 `임시`

        /// <summary>그 선반을 다음 단계로 (돈 · 최대 확인은 부르는 쪽).</summary>
        public void RaiseShelfStage(Shelf shelf)
        {
            shelf.Stage++;
            shelf.SetCapacity(shelf.CapacityAt(shelf.Stage));
            // 크기 0에서 키우는 FacilityPop은 쓰지 않는다 — 팝업으로 멈춘 동안 0에 머물러 그때 들어온 상자가 크기 0으로 붙음
            shelf.transform.DOKill(true);
            shelf.transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6, 0.5f).SetLink(shelf.gameObject);
        }

        readonly Dictionary<ItemDefinition, int> reservedShelfSpace = new();

        /// <summary>분류 알바가 채우러 오는 중인 선반 빈자리 (GDD 7.5 예약). 공용 보관소가 그만큼 덜 내준다.</summary>
        public int GetReservedShelfSpace(ItemDefinition item) => reservedShelfSpace.TryGetValue(item, out var n) ? n : 0;

        public void ReserveShelfSpace(ItemDefinition item, int count) => reservedShelfSpace[item] = GetReservedShelfSpace(item) + count;

        public void UnreserveShelfSpace(ItemDefinition item, int count) => reservedShelfSpace[item] = Mathf.Max(0, GetReservedShelfSpace(item) - count);

        /// <summary>그 품목 선반들의 빈자리 합.</summary>
        public int GetShelfFreeSpace(ItemDefinition item)
        {
            var free = 0;
            foreach (var shelf in shelves)
            {
                if (shelf.Item == item) free += shelf.FreeSpace;
            }
            return free;
        }

        /// <summary>선반(팔레트 랙 포함)에 올라가 있는 그 품목 수만 (상차 트럭 조건, 2026-11-19).</summary>
        public int GetShelfCount(ItemDefinition item)
        {
            var count = 0;
            foreach (var shelf in shelves)
            {
                if (shelf.Item == item) count += shelf.Count.CurrentValue;
            }
            return count;
        }

        /// <summary>알바가 든 그 색 래핑 박스 수 (N5).</summary>
        public int CountWrapped(ItemDefinition item) => carried.Wrapped(item);

        /// <summary>플레이어 · 알바가 지금 들고 있는 화물 + 기차에 실린 화물 중 조건에 맞는 수.</summary>
        public int CountCarried(ItemDefinition item, CargoOrigin origin)
        {
            return carried.Count(item, origin) + rail.InTransit(item, origin); // 손에 든 수는 한 번 세어 둔 값 (2026-11-26)
        }
    }
}

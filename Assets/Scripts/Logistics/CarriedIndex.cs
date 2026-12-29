using System.Collections.Generic;
using APC.Data;
using APC.Interaction;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 알바가 손에 든 화물 집계 (2026-11-26, 2026-12-01부터 플레이어 제외). 알바 판단마다 `Interactor.All` × 스택을 다시 세던 것
    /// (`CountCarried` · `ScanAllowance` · 하차 칸 `CountHeadingTo`)을 한 번 세어 둔다.
    /// 어느 스택이든 바뀌면(`CarryStack.Version`) 또는 프레임이 바뀌면 다시 센다. 벨트 위 화물은 세지 않는다 (부르는 쪽이 더함).
    /// </summary>
    /// R3-1: 정적 클래스 → 씬 서비스 (켜진 interactor 목록 = `Registry<Interactor>`).
    public sealed class CarriedIndex
    {
        readonly APC.Core.Registry<Interactor> all;
        readonly Dictionary<(ItemDefinition, int origin), int> ByItem = new(); // 출처는 int로 — 튜플 안 enum은 해시할 때마다 박싱된다
        readonly Dictionary<SharedStorage, int> TruckCargoByHome = new();
        readonly Dictionary<ItemDefinition, int> WrappedByItem = new(); // 래핑 박스 (N5) — 선반 출처 상자와 따로 센다
        int unsorted;
        int builtVersion = -1;
        int builtFrame = -1;

        public CarriedIndex(APC.Core.Registry<Interactor> all) => this.all = all;

        public int Count(ItemDefinition item, CargoOrigin origin)
        {
            Refresh();
            return ByItem.TryGetValue((item, (int)origin), out var n) ? n : 0;
        }

        /// <summary>알바가 든 그 색 래핑 박스 수.</summary>
        public int Wrapped(ItemDefinition item)
        {
            Refresh();
            return WrappedByItem.TryGetValue(item, out var n) ? n : 0;
        }

        /// <summary>플레이어가 든 그 색 래핑 박스 수 (알바는 0 — `Wrapped`에 들어 있다).</summary>
        public static int WrappedByPlayer(Interactor who, ItemDefinition item)
        {
            if (who == null || who.RestrictToTarget || who.Stack == null) return 0;
            var n = 0;
            foreach (var cargo in who.Stack.Items) if (cargo.State == CargoState.Wrapped && cargo.Item == item) n++;
            return n;
        }

        /// <summary>그 출처 전부 (품목 상관없이) — 냉동 · 온실 창고로 가는 상자.</summary>
        public int CountOrigin(CargoOrigin origin)
        {
            Refresh();
            var n = 0;
            foreach (var pair in ByItem) if (pair.Key.origin == (int)origin) n += pair.Value;
            return n;
        }

        /// <summary>
        /// 플레이어가 손에 든 그 품목 · 출처 수 (알바는 이미 Count에 들어 있어 0). 집기 한도에서 뺀다 —
        /// 안 빼면 플레이어가 놓을 곳 없는 상자를 계속 집었다 (2026-12-02, 선반 가득인데 집힘).
        /// item이 null이면 품목 상관없이, unsortedOnly면 메인으로 갈 미분류만 센다.
        /// </summary>
        public static int HeldByPlayer(Interactor who, ItemDefinition item, CargoOrigin origin, bool unsortedOnly = false)
        {
            if (who == null || who.RestrictToTarget || who.Stack == null) return 0;
            var n = 0;
            var items = who.Stack.Items;
            for (var i = 0; i < items.Count; i++)
            {
                var cargo = items[i];
                if (cargo == null) continue;
                if (unsortedOnly ? cargo.Unsorted && cargo.Origin is not (CargoOrigin.Cold or CargoOrigin.Green) : (item == null || cargo.Item == item) && cargo.Origin == origin) n += cargo.Boxes;
            }
            return n;
        }

        /// <summary>손에 든 미분류 상자 수.</summary>
        public int Unsorted
        {
            get
            {
                Refresh();
                return unsorted;
            }
        }

        /// <summary>그 하차 팔레트로 가는 트럭 화물 수 (Origin = Truck, Home = storage).</summary>
        public int TruckCargoHeadingTo(SharedStorage storage)
        {
            Refresh();
            return TruckCargoByHome.TryGetValue(storage, out var n) ? n : 0;
        }

        void Refresh()
        {
            var frame = Time.frameCount;
            if (builtVersion == CarryStack.Version && builtFrame == frame) return;
            builtVersion = CarryStack.Version;
            builtFrame = frame;
            ByItem.Clear();
            TruckCargoByHome.Clear();
            WrappedByItem.Clear();
            unsorted = 0;

            for (var i = 0; i < all.Count; i++)
            {
                // 플레이어가 든 상자는 세지 않는다 (2026-12-01 사용자): 세면 '갈 곳 있음'으로 잡혀 알바가 그만큼 일을 멈췄다.
                // 플레이어 상자는 자리가 없으면 다음 트럭 · 빈자리에 넣으면 된다. RestrictToTarget = 알바 (StaffWorker만 켬)
                if (!all[i].RestrictToTarget) continue;
                var stack = all[i].Stack;
                if (stack == null) continue;
                var items = stack.Items;
                for (var j = 0; j < items.Count; j++)
                {
                    var cargo = items[j];
                    if (cargo == null) continue;
                    if (cargo.State == CargoState.Wrapped)
                    {
                        WrappedByItem[cargo.Item] = WrappedByItem.TryGetValue(cargo.Item, out var w) ? w + 1 : 1;
                        continue;
                    }
                    var key = (cargo.Item, (int)cargo.Origin);
                    ByItem[key] = ByItem.TryGetValue(key, out var n) ? n + 1 : 1;
                    if (cargo.Unsorted && cargo.Origin == CargoOrigin.Unscanned) unsorted++; // 트럭 → 하차 팔레트로 가는 상자는 분류 자리를 안 차지 (M58)
                    if (cargo.Origin == CargoOrigin.Truck && cargo.Home != null) TruckCargoByHome[cargo.Home] = TruckCargoByHome.TryGetValue(cargo.Home, out var h) ? h + 1 : 1;
                }
            }
        }
    }
}

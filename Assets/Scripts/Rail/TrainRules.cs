using System;
using System.Collections.Generic;
using APC.Data;
using APC.Logistics;

namespace APC.Rail
{
    /// <summary>기차 한 칸에 같이 실을 수 있는 상자 종류: 분류된 상자는 품목까지, 분류 전은 갈 곳(출처)만 본다.</summary>
    public readonly struct BoxKind : IEquatable<BoxKind>
    {
        readonly ItemDefinition item;
        readonly CargoOrigin origin;

        BoxKind(ItemDefinition item, CargoOrigin origin)
        {
            this.item = item;
            this.origin = origin;
        }

        public static BoxKind Of(ItemDefinition item, CargoOrigin origin) => new(origin == CargoOrigin.Storage ? item : null, origin);

        public bool Equals(BoxKind other) => ReferenceEquals(item, other.item) && origin == other.origin;
        public override bool Equals(object obj) => obj is BoxKind other && Equals(other);
        public override int GetHashCode() => (item != null ? item.GetHashCode() : 0) * 31 + (int)origin;
    }

    /// <summary>기차 규칙 (계산만): 싣는 칸 · 내릴 구역 · 떠나는 때 · 탈지 걸을지.</summary>
    public static class TrainRules
    {
        /// <summary>기차가 이만큼(m) 넘게 줄여 줄 때만 탄다.</summary>
        const float RideGain = 15f;

        /// <summary>실을 칸: 같은 종류이고 빈자리가 있는 칸 → 빈 칸(null) → 없으면 −1.</summary>
        public static int CarFor(IReadOnlyList<BoxKind?> kinds, IReadOnlyList<int> free, BoxKind kind)
        {
            var empty = -1;
            for (var i = 0; i < kinds.Count; i++)
            {
                if (free[i] <= 0) continue;
                if (kinds[i] is not { } loaded)
                {
                    if (empty < 0) empty = i;
                }
                else if (loaded.Equals(kind)) return i;
            }
            return empty;
        }

        /// <summary>빈자리가 가장 많은 구역. 모두 없으면 0.</summary>
        public static int PickDistrict(IReadOnlyList<(int district, int room)> rooms)
        {
            var best = 0;
            var most = 0;
            foreach (var (district, room) in rooms)
            {
                if (room <= most) continue;
                (best, most) = (district, room);
            }
            return best;
        }

        /// <summary>다 내리고 실었거나, 기다릴 만큼 기다렸으면 떠난다.</summary>
        public static bool Leaves(float waited, float limit, int toUnload, int toLoad, int late = 0) => waited >= (late > 0 ? limit * 2f : limit) || toUnload <= 0 && toLoad <= 0;

        /// <summary>분류기까지보다 가까운 역이 충분히 가까우면 기차에 싣는다.</summary>
        public static bool Rides(float toSorter, float toStation) => toSorter - toStation > RideGain;
    }
}

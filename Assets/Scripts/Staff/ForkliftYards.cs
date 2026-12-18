using System.Collections.Generic;
using APC.Core;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 놓인 지게차 주차 자리들 (R3-1: 옛 `ForkliftYard` 정적 함수 · 목록). 씬 스코프 서비스 — `GameLifetimeScope`가 만든다.
    /// 자리 목록(`Registry&lt;ForkliftYard&gt;`)은 앞에서부터 `FreeCount`개가 '서 있는' 지게차 — 탈 때 · 세울 때 순서를 맞바꾼다 (M53-4).
    /// </summary>
    public sealed class ForkliftYards
    {
        readonly Registry<ForkliftYard> all;
        readonly Registry<StaffWorker> workers;

        public ForkliftYards(Registry<ForkliftYard> all, Registry<StaffWorker> workers)
        {
            this.all = all;
            this.workers = workers;
        }

        /// <summary>놓인 지게차 주차 자리 수 = 가진 지게차 대수 (M53-4, 옛 SiteExpansion.Forklifts 산 대수).</summary>
        public int Count => all.Count;

        /// <summary>열쇠를 줄 수 있는 자리가 있는가.</summary>
        public bool Open
        {
            get
            {
                foreach (var yard in all) if (!yard.IsClosing) return true;
                return false;
            }
        }

        /// <summary>보관함으로 치우려고 탄 지게차를 다 세우기를 기다리는 구역이 있는가 (ModulePanel이 그동안 [적용]을 막음).</summary>
        public bool Closing
        {
            get
            {
                foreach (var yard in all) if (yard.IsClosing) return true;
                return false;
            }
        }

        internal int IndexOf(ForkliftYard yard) => all.IndexOf(yard);

        /// <summary>지금 서 있는(아무도 안 탄) 지게차 수 = 자리 수 − 탄 알바 수 (열쇠, 2026-12-10).</summary>
        public int FreeCount => Mathf.Max(0, all.Count - StaffWorker.CountRiding(workers));

        /// <summary>
        /// 알바를 주차 지게차 위에 놓음 (M38-3, GDD 5.1): ground 가까이 서 있는 지게차를 찾아 그 자리를 돌려준다.
        /// 그 자리가 서 있는 것 중 마지막이 되게 맞바꾼다 — 지게차 알바가 늘면 Update가 바로 그것을 끈다.
        /// </summary>
        public bool TryBoard(Vector3 ground, out Transform spot)
        {
            spot = null;
            var index = Nearest(ground, ForkliftYard.BoardRadius * ForkliftYard.BoardRadius);
            if (index < 0) return false;
            spot = SwapToLastShown(index);
            return true;
        }

        /// <summary>
        /// 알바가 갈 주차 자리: board = from에서 가장 가까이 서 있는 지게차(없으면 **돌아올 지게차가 설 자리**에서 기다림 — 세울 자리와 같음, M56-8), 아니면 세울 빈 자리(서 있는 것 다음).
        /// 자리가 없으면 false.
        /// </summary>
        public bool TryGetSpot(bool board, Vector3 from, out Transform spot)
        {
            spot = null;
            if (all.Count == 0) return false;
            var shownNow = Mathf.Min(FreeCount, all.Count);
            var nearest = board ? NearestShown(from, shownNow) : -1;
            spot = all[nearest >= 0 ? nearest : Mathf.Min(shownNow, all.Count - 1)].Spot;
            return true;
        }

        /// <summary>
        /// 탈 때 (2026-12-10 사용자): ground에서 가장 가까이 서 있는 지게차 자리를 서 있는 것 중 마지막과 맞바꿔 돌려준다 — 탄 뒤 Update가 그것을 끈다.
        /// 서 있는 지게차가 없으면 null.
        /// </summary>
        public Transform ClaimForBoard(Vector3 ground)
        {
            var index = NearestShown(ground, Mathf.Min(FreeCount, all.Count));
            return index < 0 ? null : SwapToLastShown(index);
        }

        Transform SwapToLastShown(int index)
        {
            var last = Mathf.Min(FreeCount, all.Count) - 1;
            all.Swap(index, last);
            return all[last].Spot;
        }

        /// <summary>서 있는 자리(0 ~ count−1) 중 ground에서 가장 가까운 것. 없으면 −1.</summary>
        int NearestShown(Vector3 ground, int count)
        {
            var index = -1;
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var d = all[i].Spot.position - ground;
                d.y = 0f;
                if (d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                index = i;
            }
            return index;
        }

        /// <summary>알바를 놓으면 탈 수 있는 주차 지게차마다 바닥 사각형 (StaffDragger 표시) — 판정 원(BoardRadius)에 꼭 들어가는 크기라 안쪽은 늘 탄다.</summary>
        public IEnumerable<Rect> BoardRects()
        {
            var side = ForkliftYard.BoardRadius * Mathf.Sqrt(2f);
            for (var i = 0; i < Mathf.Min(FreeCount, all.Count); i++)
            {
                var p = all[i].Spot.position;
                yield return new Rect(p.x - side * 0.5f, p.z - side * 0.5f, side, side);
            }
        }

        /// <summary>ground 가까이 주차 지게차가 있는가 (StaffDragger 표시용 — TryBoard와 달리 아무것도 안 바꾼다).</summary>
        public bool CanBoard(Vector3 ground) => Nearest(ground, ForkliftYard.BoardRadius * ForkliftYard.BoardRadius) >= 0;

        int Nearest(Vector3 ground, float maxSqr)
        {
            var index = NearestShown(ground, Mathf.Min(FreeCount, all.Count));
            if (index < 0) return -1;
            var d = all[index].Spot.position - ground;
            d.y = 0f;
            return d.sqrMagnitude < maxSqr ? index : -1;
        }
    }
}

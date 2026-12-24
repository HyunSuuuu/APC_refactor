using System.Collections.Generic;
using UnityEngine;

namespace APC.Rail
{
    /// <summary>기차 목적지 계산 (계산만): 받을 곳과 가장 가까운 역.</summary>
    public static class RailRouting
    {
        /// <summary>targets 중 하나와 가장 가까운 역 번호. 그 역이 from이거나 받을 곳 · 역이 없으면 −1. from = −1이면 어느 역이든.</summary>
        public static int Destination(int from, IReadOnlyList<Vector3> stations, IReadOnlyList<Vector3> targets)
        {
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < stations.Count; i++)
            {
                for (var j = 0; j < targets.Count; j++)
                {
                    var d = (stations[i] - targets[j]).sqrMagnitude;
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = i;
                }
            }
            return best == from ? -1 : best;
        }
    }
}

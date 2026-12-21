using System.Collections.Generic;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바 판단(Think) 예산 (R6-1, 옛 StaffWorker 정적 필드). 한 프레임에 판단하는 알바 수를 `MaxThinksPerFrame`으로 묶고,
    /// 못 쓴 알바는 차례 큐에 세워 다음 프레임에 먼저 쓰게 한다. 성능 측정값(한 프레임 최대 판단 수)도 여기.
    /// </summary>
    public static class StaffThinkBudget
    {
        static int thinkFrame = -1;
        static int budgetFrame = -1;
        static int budgetUsed;
        static int thinksThisFrame;
        static int maxThinksPerFrame;
        static readonly Queue<StaffWorker> ThinkQueue = new();

        /// <summary>판단 간격 배수 (DEBUG `Think x4`, 2026-11-26 성능 A/B). 1 = 설정 그대로.</summary>
        public static float ThinkScale { get; set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            thinkFrame = budgetFrame = -1;
            budgetUsed = 0;
            ThinkQueue.Clear();
            thinksThisFrame = maxThinksPerFrame = 0;
            ThinkScale = 1f;
        }

        /// <summary>HUD 측정 구간 동안 한 프레임 Think 최대 수를 돌려주고 0으로 되돌린다.</summary>
        public static int TakeMaxThinksPerFrame()
        {
            var max = maxThinksPerFrame;
            maxThinksPerFrame = 0;
            return max;
        }

        /// <summary>판단 1번을 센다 (성능 측정).</summary>
        internal static void CountThink()
        {
            if (thinkFrame != Time.frameCount)
            {
                thinkFrame = Time.frameCount;
                thinksThisFrame = 0;
            }
            maxThinksPerFrame = Mathf.Max(maxThinksPerFrame, ++thinksThisFrame);
        }

        /// <summary>
        /// 이번 프레임 판단 예산. 쓰면 true. 못 쓰면 차례 큐에 서고, 다음 프레임 예산은 먼저 선 알바부터 —
        /// 옛: Update 순서가 앞인 알바가 늘 먼저 써서 100명 · 20FPS 아래면 뒤쪽 알바(상차)가 영영 판단을 못 했다 (2026-12-14).
        /// </summary>
        internal static bool Take(StaffWorker worker, int maxPerFrame)
        {
            var frame = Time.frameCount;
            if (budgetFrame != frame)
            {
                budgetFrame = frame;
                budgetUsed = 0;
                while (budgetUsed < maxPerFrame && ThinkQueue.Count > 0)
                {
                    var next = ThinkQueue.Dequeue();
                    if (next == null || !next.thinkQueued) continue; // 꺼지거나 사라진 알바
                    next.thinkQueued = false;
                    next.thinkTurn = true;
                    budgetUsed++;
                }
            }
            if (worker.thinkTurn)
            {
                worker.thinkTurn = false;
                return true;
            }
            if (worker.thinkQueued) return false;
            if (budgetUsed < maxPerFrame)
            {
                budgetUsed++;
                return true;
            }
            worker.thinkQueued = true;
            ThinkQueue.Enqueue(worker);
            return false;
        }
    }
}

using System.Collections.Generic;
using APC.UI;
using UnityEditor;
using UnityEngine;
using APC.Visuals;

namespace APC.EditorTools
{
    /// <summary>용량 글자 밀어내기(`Billboard.Separate`) 자가 점검 (M50-4): 겹친 글자는 떨어지고, 안 겹친 글자는 그대로, 두 번 풀어도 같은 자리.</summary>
    static class LabelSpreadSelfTest
    {
        [MenuItem("APC/Test/글자 밀어내기 자가 점검")]
        static void Run()
        {
            var far = new List<Rect> { new(0f, 0f, 2f, 1f), new(3f, 0f, 2f, 1f) };
            var stacked = new List<Rect>();
            for (var i = 0; i < 4; i++) stacked.Add(new Rect(0f, 0f, 2.7f, 1f)); // 같은 자리 4개
            var crowd = new List<Rect>();
            for (var x = 0; x < 4; x++)
            for (var z = 0; z < 4; z++) crowd.Add(new Rect((x + z) * 1.1f, (z - x) * 0.8f, 2.7f, 1f)); // 1.6m 간격 선반 16개
            var untouched = far[1];
            Billboard.Separate(far);
            var again = new List<Rect>(crowd);
            Billboard.Separate(stacked);
            Billboard.Separate(crowd);
            Billboard.Separate(again);
            var ok = far[1] == untouched && !Overlaps(stacked) && !Overlaps(crowd);
            for (var i = 0; i < crowd.Count; i++) ok &= crowd[i] == again[i];
            if (ok) Debug.Log("[글자 밀어내기] 자가 점검 통과");
            else Debug.LogError("[글자 밀어내기] 자가 점검 실패 — 겹침이 남거나 자리가 흔들림");
        }

        static bool Overlaps(List<Rect> rects)
        {
            for (var i = 0; i < rects.Count; i++)
            for (var k = i + 1; k < rects.Count; k++)
                if (Mathf.Min(rects[i].xMax, rects[k].xMax) - Mathf.Max(rects[i].xMin, rects[k].xMin) > 0.05f
                    && Mathf.Min(rects[i].yMax, rects[k].yMax) - Mathf.Max(rects[i].yMin, rects[k].yMin) > 0.05f) return true;
            return false;
        }
    }
}

using APC.Data;
using APC.Logistics;
using APC.Rail;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>레일 고리 계산 자가 점검: 길이 · 이어짐 · 못 만드는 모양. 성공은 `통과`, 실패는 줄마다 에러.</summary>
    static class RailSelfTest
    {
        static int failed;

        [MenuItem("APC/Test/레일 자가 점검")]
        static void Run()
        {
            failed = 0;
            // 20 × 10 사각 고리: 직선 60 − 모서리 4 × 6 + 곡선 4 × (π × 3 / 2)
            Check(RailLoop.TryBuild(Rect(20, 10), out var loop, out _) && Mathf.Abs(loop.Length - (60f - 24f + 6f * Mathf.PI)) < 0.01f, "20 × 10 길이");
            if (loop != null)
            {
                loop.Sample(0f, out var a, out _);
                loop.Sample(loop.Length, out var b, out _);
                Check((a - b).magnitude < 0.01f, "한 바퀴 = 제자리");
                loop.Sample(-1f, out var c, out _);
                loop.Sample(loop.Length - 1f, out var d, out _);
                Check((c - d).magnitude < 0.01f, "뒤로 가도 이어짐");
                var smooth = true;
                for (var s = 0f; s < loop.Length; s += 0.1f)
                {
                    loop.Sample(s, out var p, out var r);
                    loop.Sample(s + 0.1f, out var q, out _);
                    smooth &= Mathf.Abs((q - p).magnitude - 0.1f) < 0.005f && Vector3.Angle(r * Vector3.forward, q - p) < 3f;
                    smooth &= Mathf.Abs(Mathf.DeltaAngle(loop.Nearest(p) / loop.Length * 360f, s / loop.Length * 360f)) < 0.1f;
                }
                Check(smooth, "끊김 없이 앞을 보고 가고, Nearest가 제자리를 찾음");
                var points = RailTrack.Points(loop);
                var cells = new System.Collections.Generic.HashSet<Vector2Int>();
                RailTrack.AddCoveredCells(points, cells);
                var same = cells.Count > 0;
                for (var x = -5; x < 25; x++)
                for (var z = -5; z < 15; z++)
                    same &= cells.Contains(V(x, z)) == RailTrack.Covers(points, new Rect(x, z, 1f, 1f), 0f);
                Check(same, "덮는 칸 목록 = 칸마다 Covers");
            }
            Check(RailLoop.TryBuild(new[] { V(0, 0), V(0, 20), V(20, 20), V(20, 10), V(10, 10), V(10, 0) }, out _, out _), "ㄱ자 고리");
            Check(RailLoop.TryBuild(new[] { V(0, 0), V(8, 0), V(20, 0), V(20, 10), V(0, 10) }, out var straight, out _) && loop != null && Mathf.Abs(straight.Length - loop.Length) < 0.01f, "곧은 줄 위의 점은 무시");
            Check(!RailLoop.TryBuild(Rect(5, 10), out _, out _), "모서리 사이 6m보다 짧음");
            Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0), V(20, 20), V(10, 20), V(10, -10), V(0, -10) }, out _, out _), "스스로 교차");
            Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0) }, out _, out _), "고리가 아님");
            Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0), V(20, 10), V(5, 15) }, out _, out _), "비스듬함");
            ItemDefinition itemA = ScriptableObject.CreateInstance<ItemDefinition>(), itemB = ScriptableObject.CreateInstance<ItemDefinition>();
            BoxKind red = BoxKind.Of(itemA, CargoOrigin.Storage), blue = BoxKind.Of(itemB, CargoOrigin.Storage), raw = BoxKind.Of(itemA, CargoOrigin.Unscanned);
            Check(!red.Equals(blue) && raw.Equals(BoxKind.Of(itemB, CargoOrigin.Unscanned)) && !raw.Equals(BoxKind.Of(itemA, CargoOrigin.Cold)), "분류 전은 색을 안 가림");
            Check(TrainRules.CarFor(new BoxKind?[] { null, red }, new[] { 8, 3 }, red) == 1, "같은 종류 칸부터");
            Check(TrainRules.CarFor(new BoxKind?[] { red, null }, new[] { 0, 8 }, red) == 1, "가득이면 빈 칸");
            Check(TrainRules.CarFor(new BoxKind?[] { red, blue }, new[] { 5, 5 }, raw) == -1, "다른 종류와 안 섞임");
            Check(TrainRules.PickDistrict(new[] { (3, 4), (2, 9) }) == 2 && TrainRules.PickDistrict(new[] { (3, 0), (2, -1) }) == 0, "빈자리 많은 구역, 없으면 0");
            Check(!TrainRules.Leaves(5f, 20f, 1, 0) && !TrainRules.Leaves(5f, 20f, 0, 1) && TrainRules.Leaves(0.1f, 20f, 0, 0) && TrainRules.Leaves(20f, 20f, 9, 9), "다 옮기거나 20초");
            Check(!TrainRules.Leaves(20f, 20f, 9, 9, 1) && TrainRules.Leaves(40f, 20f, 9, 9, 1) && TrainRules.Leaves(20f, 20f, 9, 9, 0), "한 바퀴 놓친 상자가 있으면 두 배까지");
            Check(TrainRules.Rides(47.4f, 24.2f) && !TrainRules.Rides(40.3f, 31.1f), "위쪽 하차장 3곳만 기차");
            Object.DestroyImmediate(itemA);
            Object.DestroyImmediate(itemB);
            if (failed == 0) Debug.Log("[레일] 자가 점검 통과");
        }

        static Vector2Int V(int x, int y) => new(x, y);
        static Vector2Int[] Rect(int w, int h) => new[] { V(0, 0), V(w, 0), V(w, h), V(0, h) };

        static void Check(bool ok, string what)
        {
            if (ok) return;
            failed++;
            Debug.LogError($"[레일] 자가 점검 실패 — {what}");
        }
    }
}

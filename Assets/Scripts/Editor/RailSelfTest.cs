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
            }
            Check(RailLoop.TryBuild(new[] { V(0, 0), V(0, 20), V(20, 20), V(20, 10), V(10, 10), V(10, 0) }, out _, out _), "ㄱ자 고리");
            Check(RailLoop.TryBuild(new[] { V(0, 0), V(8, 0), V(20, 0), V(20, 10), V(0, 10) }, out var straight, out _) && loop != null && Mathf.Abs(straight.Length - loop.Length) < 0.01f, "곧은 줄 위의 점은 무시");
            Check(!RailLoop.TryBuild(Rect(5, 10), out _, out _), "모서리 사이 6m보다 짧음");
            Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0), V(20, 20), V(10, 20), V(10, -10), V(0, -10) }, out _, out _), "스스로 교차");
            Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0) }, out _, out _), "고리가 아님");
            Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0), V(20, 10), V(5, 15) }, out _, out _), "비스듬함");
            Vector3[] s3 = { new(0, 0, 30), new(0, 0, 0), new(0, 0, -30) };
            Vector3[] near1 = { new(3, 0, 2) };
            Check(RailRouting.Destination(0, s3, near1) == 1, "받을 곳과 가까운 역으로");
            Check(RailRouting.Destination(1, s3, near1) == -1, "이미 가장 가까운 역이면 안 태움");
            Check(RailRouting.Destination(-1, s3, near1) == 1, "타고 있는 상자가 내릴 역");
            Check(RailRouting.Destination(0, s3, new Vector3[] { new(0, 0, 50), new(0, 0, -31) }) == 2, "받을 곳이 여럿이면 가장 가까운 짝");
            Check(RailRouting.Destination(0, s3, System.Array.Empty<Vector3>()) == -1, "받을 곳 없음");
            Check(RailRouting.Destination(-1, System.Array.Empty<Vector3>(), near1) == -1, "역 없음");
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

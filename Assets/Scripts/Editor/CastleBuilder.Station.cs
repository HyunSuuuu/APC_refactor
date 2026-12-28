using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 장난감 기차역 건물(2026-12-28 사용자 그림: 종탑 · 시계 · 산호색 지붕 · 청록 현관)과 `Station_Building` 프리팹을 굽는다. 메시 하나 · 재질 하나, 앞 = −z.
    /// 도형은 성과 같이 쓴다. 색은 `C` 칸 배치를 그대로 두고 역 팔레트로만 바꾼다 (Stone = 종탑 벽, Blue = 창 유리, Ink = 받침 남색, TealLight = 연두 방울).
    /// </summary>
    static partial class CastleBuilder
    {
        const string StationFolder = "Assets/Art/Station";
        const string StationPrefabPath = "Assets/Prefabs/Full/Station_Building.prefab";
        const float StationSize = 0.5f; // 받침 12 × 8 → 6 × 4m `임시`

        static readonly Color32[] StationPalette =
        {
            new(255, 218, 160, 255), new(255, 238, 208, 255), new(246, 166, 128, 255), new(222, 138, 108, 255),
            new(48, 146, 226, 255), new(122, 214, 176, 255), new(255, 206, 40, 255), new(236, 166, 56, 255),
            new(196, 134, 88, 255), new(136, 88, 62, 255), new(34, 176, 166, 255), new(240, 92, 104, 255),
            new(208, 68, 72, 255), new(242, 112, 98, 255), new(24, 134, 176, 255), new(18, 92, 162, 255),
        };

        [MenuItem("APC/Art/Build Station")]
        static void BuildStation()
        {
            Directory.CreateDirectory(StationFolder);
            AssetDatabase.Refresh();
            if (!File.Exists(StationFolder + "/M_Station.mat")) AssetDatabase.CopyAsset(Folder + "/M_Castle.mat", StationFolder + "/M_Station.mat"); // 성과 같은 명암 값
            var material = BuildMaterial(StationFolder, "Station", StationPalette);
            (v, n, uv, t) = (new(), new(), new(), new());
            Station();
            for (var k = 0; k < v.Count; k++) v[k] *= StationSize;
            var mesh = Save("Station_Building", StationFolder);

            var root = new GameObject("Station_Building");
            Model("Art", mesh, material, root.transform);
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 1.5f, 0f);
            body.size = new Vector3(6f, 3f, 4f);
            PrefabUtility.SaveAsPrefabAsset(root, StationPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[기차역] 구움: 정점 {mesh.vertexCount} · 삼각형 {mesh.triangles.Length / 3} · 크기 {mesh.bounds.size}");
        }

        static void Station()
        {
            const float y = 0.6f; // 받침 윗면
            Plinth(6f, 4f, 0.9f, y);

            // 본관 (용마루 = x축, 박공이 +x를 봄)
            var hall = new Vector3(1.15f, y, 0.85f);
            Walls(hall, new Vector3(7.5f, 2.5f, 4.5f), C.Wall);
            Gable(hall + Vector3.up * 2.35f, -90f, 4.5f, 7.5f, 2.35f, 0.42f, 0.3f, 0.34f, C.Wall, C.Red);
            foreach (var x in new[] { -1.35f, 3.7f }) Opening(new Vector3(x, y + 0.75f, -1.4f), 0f, 0.5f, 0.75f, false);
            foreach (var x in new[] { -1.4f, 1.15f, 3.7f }) Opening(new Vector3(x, y + 0.75f, 3.1f), 180f, 0.5f, 0.75f, false);
            Opening(new Vector3(4.9f, y + 0.75f, 0.85f), -90f, 0.6f, 0.95f, false);
            RoundWindow(new Vector3(4.9f, y + 3.25f, 0.85f), -90f, 0.36f);
            RoundWindow(new Vector3(-2.6f, y + 3.25f, 0.85f), 90f, 0.36f);

            // 현관
            var porch = new Vector3(1.15f, y, -2f);
            Opening(new Vector3(porch.x, y, -1.4f), 0f, 0.72f, 1.35f, true);
            foreach (var s in new[] { -1f, 1f }) Column(porch + new Vector3(s * 1.2f, 0f, -0.45f), 0.32f, 2.3f);
            RBox(porch + new Vector3(0f, 2.42f, 0f), new Vector3(3.1f, 0.26f, 1.5f), C.WallLight, 0.12f);
            Gable(porch + Vector3.up * 2.5f, 0f, 2.7f, 1.35f, 0.85f, 0.25f, 0.12f, 0.24f, C.Stone, C.Teal);
            Face(porch + new Vector3(0f, 2.86f, -0.66f), 0.27f, 0.12f, C.Gold, 0f);

            // 종탑
            var tower = new Vector3(-3.9f, y, -0.75f); // 본관 처마가 종탑 앞으로 나오지 않는 자리
            Walls(tower, new Vector3(2.7f, 5.1f, 2.7f), C.Stone);
            RBox(tower + Vector3.up * 0.14f, new Vector3(3f, 0.28f, 3f), C.WallLight, 0.14f);
            RBox(tower + Vector3.up * 2.8f, new Vector3(3.05f, 0.36f, 3.05f), C.WallLight, 0.18f);
            RBox(tower + Vector3.up * 5.1f, new Vector3(3.2f, 0.44f, 3.2f), C.WallLight, 0.2f);
            Opening(tower + new Vector3(0f, 0.26f, -1.35f), 0f, 0.72f, 1.35f, true);
            Opening(tower + new Vector3(-1.35f, 0.85f, 0f), 90f, 0.5f, 0.75f, false);
            StationClock(tower + new Vector3(0f, 3.95f, -1.35f), 0f, 0.82f);
            StationClock(tower + new Vector3(-1.35f, 3.95f, 0f), 90f, 0.82f);
            StationClock(tower + new Vector3(0f, 3.95f, 1.35f), 180f, 0.82f);
            foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) Column(tower + new Vector3(sx * 1.12f, 5.3f, sz * 1.12f), 0.31f, 1.6f);
            Lathe(tower + Vector3.up * 5.55f, 20, C.Gold, (0.02f, 0.06f), (0.6f, 0.04f), (0.7f, 0.1f), (0.68f, 0.2f), (0.5f, 0.42f), (0.42f, 0.8f), (0.32f, 1.05f), (0.02f, 1.15f)); // 종
            Ball(tower + Vector3.up * 5.52f, Vector3.one * 0.17f, C.Gold, 10);
            RBox(tower + Vector3.up * 7.05f, new Vector3(3.9f, 0.5f, 3.9f), C.WallLight, 0.24f);
            var from = v.Count;
            const float rise = 2f;
            RBox(tower + Vector3.up * (7.2f + rise * 0.5f), new Vector3(3.6f, rise, 3.6f), C.Red, 0.24f);
            Warp(from, p =>
            {
                var k = Mathf.Lerp(1f, 0.24f, (p.y - tower.y - 7.2f) / rise);
                return new Vector3(tower.x + (p.x - tower.x) * k, p.y, tower.z + (p.z - tower.z) * k);
            });
            var top = tower + Vector3.up * 9.1f;
            Lathe(top, 20, C.WallLight, (0.4f, 0f), (0.56f, 0.08f), (0.6f, 0.2f), (0.54f, 0.32f), (0.36f, 0.4f), (0.02f, 0.42f));
            Pole(top + Vector3.up * 0.35f, 0.13f, 1.35f);
            Ball(top + Vector3.up * 1.88f, Vector3.one * 0.27f, C.Gold, 14);
            Pennant(top + new Vector3(0.1f, 1.62f, 0f), 1.3f, 0.75f);

            Topiary(new Vector3(-5.35f, y, -2.9f));
            Topiary(new Vector3(4.75f, y, -2.7f));
        }

        // ── 역 부품 ───────────────────────────────────────────

        /// <summary>모서리가 둥근 네모 받침: 남색 옆면 · 크림 윗면 · 노란 점선.</summary>
        static void Plinth(float x, float z, float corner, float h)
        {
            const int sides = 32;
            var from = v.Count;
            Lathe(Vector3.zero, sides, C.Ink, (corner - 0.08f, 0f), (corner, 0.08f), (corner, h * 0.6f));
            Lathe(Vector3.zero, sides, C.WallLight, (corner, h * 0.56f), (corner + 0.02f, h * 0.7f), (corner - 0.04f, h * 0.9f), (corner - 0.16f, h), (corner - 0.4f, h), (0.02f, h));
            var half = Quaternion.Euler(0f, 180f / sides, 0f); // 반 칸 돌려 축 위에 점이 없게 → 네 귀퉁이로 밀면 곧은 변이 생긴다
            Vector3 Push(Vector3 p) => p + new Vector3(Mathf.Sign(p.x) * (x - corner), 0f, Mathf.Sign(p.z) * (z - corner));
            Warp(from, p => half * p);
            Warp(from, Push);
            float ix = x - corner, iz = z - corner;
            const int cells = 10; // AO가 건물 둘레에만 지도록 잘게 나눈다
            for (var i = 0; i < cells; i++)
                for (var k = 0; k < cells; k++)
                {
                    Vector3 P(int a, int b) => new(Mathf.Lerp(-ix, ix, a / (float)cells) * 1.01f, h + 0.004f, Mathf.Lerp(-iz, iz, b / (float)cells) * 1.01f); // 살짝 겹쳐 이음매 틈을 막는다
                    Quad(P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), Vector3.up, C.WallLight);
                }

            // 점선: 안쪽 둥근 네모를 따라 같은 간격
            var r = corner - 0.4f;
            float sx = ix * 2f, sz = iz * 2f, arc = r * Mathf.PI * 0.5f, total = 2f * (sx + sz) + 4f * arc;
            var count = Mathf.RoundToInt(total / 0.62f);
            for (var i = 0; i < count; i++)
            {
                var d = i * total / count;
                var yaw = 0f;
                var at = new Vector3(-ix, h, -iz);
                for (var side = 0; side < 4; side++) // 앞(−z) 변부터 반시계로 +x
                {
                    var turn = Quaternion.Euler(0f, -90f * side, 0f);
                    var length = side % 2 == 0 ? sx : sz;
                    if (d < length) { at += turn * new Vector3(d, 0f, -r); yaw = -90f * side; break; }
                    d -= length;
                    at += turn * new Vector3(length, 0f, 0f);
                    if (d < arc) { yaw = -90f * side - 90f * d / arc; at += Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -r); break; }
                    d -= arc;
                }
                Box(at, new Vector3(0.36f, 0.08f, 0.12f), C.Gold, Quaternion.Euler(0f, yaw, 0f));
            }
        }

        /// <summary>박공지붕: 앞뒤 삼각 벽 · 크림 처마 · 색 지붕 두 쪽 · 용마루 (yaw 0 = 박공이 −z를 봄).</summary>
        static void Gable(Vector3 at, float yaw, float w, float d, float rise, float over, float ext, float thick, C wall, C roof)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            foreach (var s in new[] { -1f, 1f })
            {
                var peak = at + q * new Vector3(0f, rise, s * d * 0.5f);
                Quad(at + q * new Vector3(-w * 0.5f, 0f, s * d * 0.5f), at + q * new Vector3(w * 0.5f, 0f, s * d * 0.5f), peak, peak, q * Vector3.forward * s, wall);
            }
            float half = w * 0.5f + over, drop = rise * half / (w * 0.5f), length = Mathf.Sqrt(half * half + drop * drop);
            foreach (var s in new[] { -1f, 1f })
            {
                var tilt = q * Quaternion.Euler(0f, 0f, -s * Mathf.Atan2(drop, half) * Mathf.Rad2Deg);
                var mid = at + q * new Vector3(s * half * 0.5f, rise - drop * 0.5f, 0f);
                RBox(mid + tilt * Vector3.up * thick * 0.3f, new Vector3(length + 0.06f, thick * 0.8f, d + ext * 2f + 0.14f), C.WallLight, thick * 0.38f, tilt);
                RBox(mid + tilt * Vector3.up * thick * 1.05f, new Vector3(length + 0.1f, thick, d + ext * 2f), roof, thick * 0.45f, tilt);
            }
            RBox(at + Vector3.up * (rise + thick * 1.15f), new Vector3(thick * 1.7f, thick * 1.3f, d + ext * 2f), roof, thick * 0.6f, q);
        }

        /// <summary>아치 문(손잡이 둘) · 창(창턱). at = 벽면 위 아래 가운데, yaw 0 = −z를 봄.</summary>
        static void Opening(Vector3 at, float yaw, float r, float straight, bool door)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Arch(at, r, straight, 0.07f, door ? C.Teal : C.Blue, yaw);
            var path = new List<Vector3> { at + q * new Vector3(-r, 0f, -0.05f) };
            for (var k = 0; k <= 10; k++) path.Add(at + q * new Vector3(-Mathf.Cos(k * Mathf.PI / 10f) * r, straight + Mathf.Sin(k * Mathf.PI / 10f) * r, -0.05f));
            path.Add(at + q * new Vector3(r, 0f, -0.05f));
            Sweep(path, q * Vector3.back, 0.12f, C.WallLight, false);
            var h = straight + r;
            Box(at + q * new Vector3(0f, h * 0.5f, -0.08f), new Vector3(0.05f, h, 0.05f), C.WallLight, q);
            Box(at + q * new Vector3(0f, door ? straight : h * 0.5f, -0.08f), new Vector3(r * 2f, 0.05f, 0.05f), C.WallLight, q);
            if (door) foreach (var s in new[] { -1f, 1f }) Ball(at + q * new Vector3(s * 0.2f, h * 0.42f, -0.18f), Vector3.one * 0.15f, C.Gold, 12);
            else RBox(at + q * new Vector3(0f, -0.02f, -0.1f), new Vector3(r * 2f + 0.5f, 0.22f, 0.34f), C.WallLight, 0.1f, q);
        }

        static void RoundWindow(Vector3 at, float yaw, float r)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Face(at, r, 0.07f, C.Blue, yaw);
            Ring(at + q * Vector3.back * 0.05f, yaw, r, 0.11f, C.WallLight);
            Box(at + q * Vector3.back * 0.08f, new Vector3(0.05f, r * 2f, 0.05f), C.WallLight, q);
            Box(at + q * Vector3.back * 0.08f, new Vector3(r * 2f, 0.05f, 0.05f), C.WallLight, q);
        }

        static void StationClock(Vector3 at, float yaw, float r)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Face(at, r, 0.1f, C.WallLight, yaw);
            Ring(at + q * Vector3.back * 0.08f, yaw, r, 0.13f, C.Gold);
            for (var i = 0; i < 12; i++) Hand(i * 30f, r * 0.72f, i % 3 == 0 ? 0.17f : 0.12f, 0.05f);
            Hand(60f, r * 0.2f, r * 0.52f, 0.1f);
            Hand(-60f, r * 0.28f, r * 0.7f, 0.1f);
            Ball(at + q * Vector3.back * 0.17f, Vector3.one * 0.13f, C.Red, 12);

            void Hand(float angle, float middle, float length, float width)
            {
                var turn = Quaternion.Euler(0f, yaw, angle);
                Box(at + turn * new Vector3(0f, middle, -0.12f), new Vector3(width, length, 0.06f), C.TealDark, turn);
            }
        }

        static void Column(Vector3 at, float r, float h)
        {
            Lathe(at, 16, C.Gold, (r * 1.2f, 0f), (r * 1.5f, 0.07f), (r * 1.5f, 0.15f), (r * 1.2f, 0.24f));
            Lathe(at + Vector3.up * 0.2f, 16, C.Teal, (r * 1.1f, 0f), (r * 1.35f, 0.06f), (r * 1.35f, 0.13f), (r, 0.22f));
            Lathe(at, 16, C.WallLight, (r, 0.3f), (r * 0.92f, h - 0.25f), (r * 1.2f, h - 0.16f), (r * 1.25f, h - 0.06f), (r * 1.1f, h));
        }

        static void Topiary(Vector3 at)
        {
            Lathe(at, 16, C.Pink, (0.3f, 0f), (0.42f, 0.42f));
            Lathe(at + Vector3.up * 0.4f, 16, C.Pink, (0.4f, 0f), (0.52f, 0.05f), (0.52f, 0.16f), (0.42f, 0.22f), (0.02f, 0.2f));
            for (var i = 0; i < 3; i++) Ball(at + Vector3.up * (0.78f + i * 0.33f), new Vector3(0.52f - i * 0.09f, 0.24f, 0.52f - i * 0.09f), C.Teal, 16);
            Ball(at + Vector3.up * 1.76f, Vector3.one * 0.25f, C.TealLight, 14);
        }

        /// <summary>청록 · 크림 줄이 감긴 깃대.</summary>
        static void Pole(Vector3 at, float r, float h)
        {
            const int sides = 12, rows = 12;
            Vector3 D(int k) => Quaternion.Euler(0f, k * 360f / sides, 0f) * Vector3.forward;
            for (var y = 0; y < rows; y++)
                for (var k = 0; k < sides; k++) // 칸을 한 줄에 하나씩 비틀어 나선
                {
                    Vector3 a = D(k + y), b = D(k + y + 1), c = D(k + y + 2), low = at + Vector3.up * h * y / rows, high = at + Vector3.up * h * (y + 1) / rows;
                    Quad(low + a * r, low + b * r, high + c * r, high + b * r, b, k % 6 < 3 ? C.TealDark : C.WallLight);
                }
        }

        /// <summary>물결치는 두꺼운 깃발 (+x로 날림, at = 깃대 쪽 위).</summary>
        static void Pennant(Vector3 at, float w, float h)
        {
            const int steps = 10;
            const float half = 0.05f;
            Vector3 P(int i, float y, float z) => at + new Vector3(w * i / steps, y - 0.07f * Mathf.Sin(i * 0.75f), z + 0.12f * Mathf.Sin(i * 0.75f));
            foreach (var s in new[] { -1f, 1f })
            {
                var from = v.Count;
                for (var i = 0; i <= steps; i++)
                {
                    var side = Vector3.Cross(Vector3.up, P(i + 1, 0f, 0f) - P(i - 1, 0f, 0f)).normalized;
                    foreach (var y in new[] { 0f, -h }) Vert(P(i, y, s * half), side * (Mathf.Sign(side.z) * s), C.Red);
                }
                for (var i = from; i < from + steps * 2; i += 2) t.AddRange(new[] { i, i + 1, i + 2, i + 2, i + 1, i + 3 });
                for (var i = 0; i < steps; i++)
                {
                    var y = s < 0f ? -h : 0f;
                    Quad(P(i, y, -half), P(i, y, half), P(i + 1, y, half), P(i + 1, y, -half), Vector3.up * s, C.Red);
                }
            }
            Quad(P(steps, 0f, -half), P(steps, 0f, half), P(steps, -h, half), P(steps, -h, -half), Vector3.right, C.Red);
        }

        /// <summary>네 옆면을 잘게 나눈 벽 (at = 바닥 가운데) — 큰 면 하나면 처마 밑 AO가 벽 전체로 번져 탁해진다.</summary>
        static void Walls(Vector3 at, Vector3 size, C color)
        {
            for (var side = 0; side < 4; side++)
            {
                var q = Quaternion.Euler(0f, side * 90f, 0f);
                var (w, d) = side % 2 == 0 ? (size.x, size.z) : (size.z, size.x);
                int nx = Mathf.CeilToInt(w / 0.4f), ny = Mathf.CeilToInt(size.y / 0.4f);
                Vector3 P(int x, int y) => at + q * new Vector3((x / (float)nx - 0.5f) * w, size.y * y / ny, -d * 0.5f);
                for (var x = 0; x < nx; x++) for (var y = 0; y < ny; y++) Quad(P(x, y), P(x + 1, y), P(x + 1, y + 1), P(x, y + 1), q * Vector3.back, color);
            }
        }

        // ── 역 도형 ───────────────────────────────────────────

        static void Face(Vector3 at, float r, float thick, C color, float yaw) => Disc(at, r, thick, color, Quaternion.Euler(0f, yaw, 0f));

        static void Ring(Vector3 at, float yaw, float r, float tube, C color)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            var path = new List<Vector3>();
            for (var k = 0; k < 24; k++) path.Add(at + q * (Quaternion.Euler(0f, 0f, k * 15f) * Vector3.up * r));
            Sweep(path, q * Vector3.back, tube, color, true);
        }

        /// <summary>한 평면(normal) 위의 길을 따라 둥근 관을 만든다.</summary>
        static void Sweep(List<Vector3> path, Vector3 normal, float r, C color, bool closed)
        {
            const int sides = 8;
            var i = v.Count;
            var count = path.Count;
            var rings = closed ? count + 1 : count;
            for (var p = 0; p < rings; p++)
            {
                var before = closed ? path[(p + count - 1) % count] : path[Mathf.Max(0, p - 1)];
                var after = closed ? path[(p + 1) % count] : path[Mathf.Min(count - 1, p + 1)];
                var side = Vector3.Cross(after - before, normal).normalized;
                for (var k = 0; k <= sides; k++)
                {
                    var a = k * Mathf.PI * 2f / sides;
                    var d = side * Mathf.Cos(a) + normal * Mathf.Sin(a);
                    Vert(path[p % count] + d * r, d, color);
                }
            }
            for (var p = 0; p < rings - 1; p++)
                for (var k = 0; k < sides; k++)
                {
                    int a = i + p * (sides + 1) + k, b = a + sides + 1;
                    t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
        }

        /// <summary>from번 정점부터 모양을 바꾼다. 노멀은 면 위 두 방향을 같이 옮겨 다시 구한다.</summary>
        static void Warp(int from, Func<Vector3, Vector3> move)
        {
            const float step = 0.001f;
            for (var k = from; k < v.Count; k++)
            {
                var a = Vector3.Cross(n[k], Mathf.Abs(n[k].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var b = Vector3.Cross(n[k], a);
                var p = move(v[k]);
                n[k] = Vector3.Cross((move(v[k] + a * step) - p) / step, (move(v[k] + b * step) - p) / step).normalized;
                v[k] = p;
            }
        }
    }
}

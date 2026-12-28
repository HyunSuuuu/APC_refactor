using System.IO;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 장난감 기차역 건물(2026-12-28 사용자 그림 2: 노란 판자집 · 산호색 지붕 · 줄무늬 차양 · 의자 셋 · 앞 선로)을 굽는다. 메시 하나 · 재질 하나, 앞 = −z.
    /// 도형은 성과 같이 쓰고 재질은 `APC/Toon`(`M_Toon`의 변형)이라 색은 역 팔레트 32칸(`S`)으로만 낸다.
    /// </summary>
    static partial class CastleBuilder
    {
        const string StationFolder = "Assets/Art/Station";
        const string StationPrefabPath = "Assets/Prefabs/Full/Station_Building.prefab";
        const string ToonPath = "Assets/Art/Materials/M_Toon.mat";
        const float StationSize = 0.5f; // 받침 12 × 8 → 6 × 4m `임시`

        /// <summary>역 팔레트 칸 (순서 = `StationPalette`).</summary>
        static class S
        {
            public const C Yellow = 0, Groove = (C)1, Cream = (C)2, Joint = (C)3, Coral = (C)4, CoralLight = (C)5, Blue = (C)6, Navy = (C)7,
                Glass = (C)8, Lime = (C)9, Olive = (C)10, Bush = (C)11, Teal = (C)12, Grass = (C)13, Brown = (C)14, Tie = (C)15,
                Silver = (C)16, Orange = (C)17, Clay = (C)18, Pink = (C)19, Crimson = (C)20, White = (C)21, WallTeal = (C)22;
        }

        static readonly Color32[] StationPalette =
        {
            new(250, 200, 62, 255), new(222, 160, 38, 255), new(250, 238, 218, 255), new(222, 204, 182, 255),
            new(250, 98, 104, 255), new(255, 122, 124, 255), new(44, 108, 240, 255), new(26, 48, 128, 255),
            new(40, 104, 132, 255), new(140, 226, 62, 255), new(172, 222, 52, 255), new(104, 180, 74, 255),
            new(24, 188, 156, 255), new(176, 216, 118, 255), new(140, 72, 44, 255), new(122, 48, 42, 255),
            new(168, 186, 212, 255), new(250, 168, 40, 255), new(232, 104, 58, 255), new(246, 104, 160, 255),
            new(232, 42, 72, 255), new(255, 250, 240, 255), new(24, 134, 134, 255), new(255, 255, 255, 255),
            new(255, 255, 255, 255), new(255, 255, 255, 255), new(255, 255, 255, 255), new(255, 255, 255, 255),
            new(255, 255, 255, 255), new(255, 255, 255, 255), new(255, 255, 255, 255), new(255, 255, 255, 255),
        };

        [MenuItem("APC/Art/Build Station")]
        static void BuildStation()
        {
            Directory.CreateDirectory(StationFolder);
            AssetDatabase.Refresh();
            if (!File.Exists(StationFolder + "/M_Station.mat"))
            {
                var toon = AssetDatabase.LoadAssetAtPath<Material>(ToonPath);
                var fresh = new Material(toon) { parent = toon };
                fresh.SetFloat("_ShadowSaturation", 1.3f); // 원색 팔레트라 캐릭터 값(2.5)이면 그늘이 형광색이 된다 `임시`
                AssetDatabase.CreateAsset(fresh, StationFolder + "/M_Station.mat");
            }
            var material = BuildMaterial(StationFolder, "Station", StationPalette);
            (v, n, uv, t) = (new(), new(), new(), new());
            Station();
            for (var k = 0; k < v.Count; k++)
            {
                v[k] *= StationSize;
                uv[k] = new Vector2(uv[k].x, uv[k].y * 16f / StationPalette.Length); // Vert는 16칸 기준
            }
            var mesh = Save("Station_Building", StationFolder);
            (mesh.uv2, mesh.colors32) = (null, null); // 모서리 선 · AO는 APC/Toon이 쓰지 않는다

            if (!File.Exists(StationPrefabPath)) // 있으면 메시 · 재질만 바뀐다 — 다시 저장하면 Landmark_Train이 잡은 연결이 끊길 수 있다
            {
                var root = new GameObject("Station_Building");
                Model("Art", mesh, material, root.transform);
                var body = root.AddComponent<BoxCollider>();
                body.center = new Vector3(0f, 1.5f, 0f);
                body.size = new Vector3(6f, 3f, 4f);
                PrefabUtility.SaveAsPrefabAsset(root, StationPrefabPath);
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[기차역] 구움: 정점 {mesh.vertexCount} · 삼각형 {mesh.triangles.Length / 3} · 크기 {mesh.bounds.size}");
        }

        static void Station()
        {
            const float y = 1.3f; // 승강장 윗면
            Ground(y);

            // 집 (박공이 앞 −z를 봄)
            const float w = 5.2f, d = 3.9f, h = 2.9f, rise = 2.1f;
            var house = new Vector3(-0.9f, y, 1.15f);
            Cottage(house, w, d, h, rise);
            float front = house.z - d * 0.5f, back = house.z + d * 0.5f, left = house.x - w * 0.5f, right = house.x + w * 0.5f;
            Pane(new Vector3(house.x - 1.35f, y + 1.65f, front), 0f, 1.25f, 1.35f, false);
            Pane(new Vector3(house.x + 1.2f, y + 1.2f, front), 0f, 1.15f, 2.1f, true);
            foreach (var x in new[] { -1.3f, 1.3f }) Pane(new Vector3(house.x + x, y + 1.65f, back), 180f, 1.25f, 1.35f, false);
            Pane(new Vector3(left, y + 1.65f, house.z), 90f, 1.25f, 1.35f, false);
            RBox(new Vector3(house.x + 1.45f, y + h + 1.75f, 1.5f), new Vector3(0.72f, 2.3f, 0.72f), S.Blue, 0.06f);
            RBox(new Vector3(house.x + 1.45f, y + h + 2.98f, 1.5f), new Vector3(0.98f, 0.42f, 0.98f), S.Coral, 0.12f);

            Shelter(right, 5.05f, y);

            Tree(new Vector3(-4.75f, y, 2.1f), 1f);
            Tree(new Vector3(5.1f, y, 2.4f), -1f);
            Shrub(new Vector3(-4.75f, y, -0.35f));
            Shrub(new Vector3(5.25f, y, 0.35f));
            Planter(new Vector3(-4.75f, y, -1.3f));
            Planter(new Vector3(4.85f, y, -1.35f));
        }

        // ── 역 부품 ───────────────────────────────────────────

        /// <summary>파란 받침 · 풀밭 · 침목과 레일 · 타일 승강장(앞줄 주황 점선).</summary>
        static void Ground(float top)
        {
            RBox(new Vector3(0f, 0.25f, 0f), new Vector3(12f, 0.5f, 8f), S.Blue, 0.2f);
            RBox(new Vector3(0f, 0.55f, 0f), new Vector3(11.8f, 0.4f, 7.8f), S.Grass, 0.14f);
            for (var i = 0; i < 16; i++) Box(new Vector3((i - 7.5f) * 0.73f, 0.8f, -2.95f), new Vector3(0.38f, 0.2f, 1.6f), S.Tie, Quaternion.identity);
            foreach (var z in new[] { -3.4f, -2.45f })
            {
                Box(new Vector3(0f, 1f, z), new Vector3(12f, 0.22f, 0.16f), S.Navy, Quaternion.identity);
                RBox(new Vector3(0f, 1.14f, z), new Vector3(12.04f, 0.1f, 0.22f), S.Silver, 0.04f);
            }

            const float x0 = -5.7f, x1 = 5.7f, z0 = -1.95f, z1 = 3.75f, thick = 0.22f;
            const int nx = 12, nz = 6;
            var mid = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            Box(mid + Vector3.up * (top + 0.7f - thick) * 0.5f, new Vector3(x1 - x0, top - 0.7f - thick, z1 - z0), S.Brown, Quaternion.identity);
            Box(mid + Vector3.up * (top - thick * 0.5f - 0.02f), new Vector3(x1 - x0 - 0.04f, thick, z1 - z0 - 0.04f), S.Joint, Quaternion.identity);
            float tx = (x1 - x0) / nx, tz = (z1 - z0) / nz;
            for (var i = 0; i < nx; i++)
            {
                var x = x0 + (i + 0.5f) * tx;
                for (var k = 0; k < nz; k++) Box(new Vector3(x, top - thick * 0.5f, z0 + (k + 0.5f) * tz), new Vector3(tx - 0.05f, thick, tz - 0.05f), S.Cream, Quaternion.identity);
                Box(new Vector3(x, top, z0 + 0.3f), new Vector3(tx - 0.12f, 0.03f, 0.1f), S.Orange, Quaternion.identity);
            }
        }

        /// <summary>판자벽 집: 앞뒤 박공 · 갈색 오른쪽 벽 · 널지붕 두 쪽 · 용마루.</summary>
        static void Cottage(Vector3 at, float w, float d, float h, float rise)
        {
            Box(at + Vector3.up * h * 0.5f, new Vector3(w, h, d), S.Yellow, Quaternion.identity);
            foreach (var s in new[] { -1f, 1f })
            {
                Vector3 face = at + Vector3.forward * s * d * 0.5f, peak = face + Vector3.up * (h + rise);
                Quad(face + new Vector3(-w * 0.5f, h, 0f), face + new Vector3(w * 0.5f, h, 0f), peak, peak, Vector3.forward * s, S.Yellow);
                for (var i = 1; i < 13; i++)
                {
                    var x = (i / 13f - 0.5f) * w;
                    Groove(face + new Vector3(x, 0f, s * 0.012f), Vector3.forward * s, h + rise * (1f - Mathf.Abs(x) / (w * 0.5f)), S.Groove);
                }
            }
            Vector3 left = at + Vector3.left * (w * 0.5f + 0.012f), right = at + Vector3.right * (w * 0.5f + 0.012f), z = Vector3.forward * d * 0.5f, up = Vector3.up * h;
            Quad(right - z, right + z, right + z + up, right - z + up, Vector3.right, S.Brown);
            for (var i = 1; i < 10; i++) Groove(left + z * (i / 5f - 1f), Vector3.left, h, S.Groove);

            const float over = 0.55f, thick = 0.28f;
            const int planks = 9, tiles = 9;
            float half = w * 0.5f + over, drop = rise * half / (w * 0.5f), length = Mathf.Sqrt(half * half + drop * drop), depth = d + 0.7f;
            foreach (var s in new[] { -1f, 1f })
            {
                var q = Quaternion.Euler(0f, 0f, -s * Mathf.Atan2(drop, half) * Mathf.Rad2Deg);
                var mid = at + new Vector3(s * half * 0.5f, h + rise - drop * 0.5f, 0f) + q * Vector3.up * thick * 0.5f;
                for (var i = 0; i < planks; i++) RBox(mid + Vector3.forward * ((i + 0.5f) / planks - 0.5f) * depth, new Vector3(length, thick, depth / planks), i % 2 == 0 ? S.Coral : S.CoralLight, 0.05f, q);
                foreach (var e in new[] { -1f, 1f }) // 박공 쪽 가장자리 기와
                    for (var i = 0; i < tiles; i++) Box(mid + q * new Vector3(((i + 0.5f) / tiles - 0.5f) * length, -0.02f, e * depth * 0.5f), new Vector3(length / tiles, thick + 0.1f, 0.22f), i % 2 == 0 ? S.CoralLight : S.Coral, q);
            }
            var ridge = at + Vector3.up * (h + rise + thick * 0.9f);
            RBox(ridge, new Vector3(0.44f, 0.36f, depth + 0.1f), S.Coral, 0.17f);
            foreach (var e in new[] { -1f, 1f }) Ball(ridge + Vector3.forward * e * (depth * 0.5f + 0.08f), new Vector3(0.24f, 0.22f, 0.16f), S.Coral, 12);
        }

        static void Groove(Vector3 at, Vector3 normal, float h, C color)
        {
            var side = Vector3.Cross(Vector3.up, normal) * 0.018f;
            Quad(at - side, at + side, at + side + Vector3.up * h, at - side + Vector3.up * h, normal, color);
        }

        /// <summary>네모 창(십자살 · 창턱) · 문(손잡이 · 디딤판). at = 벽면 위 가운데, yaw 0 = −z를 봄.</summary>
        static void Pane(Vector3 at, float yaw, float w, float h, bool door)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            void Bar(float x, float y, float sx, float sy, float deep, C color, float r = 0f)
            {
                Vector3 c = at + q * new Vector3(x, y, -deep * 0.5f), size = new(sx, sy, deep);
                if (r > 0f) RBox(c, size, color, r, q);
                else Box(c, size, color, q);
            }
            Box(at + q * new Vector3(0f, 0f, -0.03f), new Vector3(w, h, 0.06f), S.Glass, q);
            foreach (var s in new[] { -1f, 1f })
            {
                Bar(s * (w * 0.5f + 0.02f), 0f, 0.1f, h + 0.14f, 0.13f, S.White);
                Bar(0f, s * (h * 0.5f + 0.02f), w + 0.14f, 0.1f, 0.13f, S.White);
                Bar(s * (w * 0.5f + 0.13f), 0f, 0.14f, h + 0.4f, 0.2f, S.Blue, 0.05f);
                Bar(0f, s * (h * 0.5f + 0.13f), w + 0.4f, 0.14f, 0.2f, S.Blue, 0.05f);
            }
            if (door)
            {
                Ball(at + q * new Vector3(w * 0.34f, -0.1f, -0.16f), Vector3.one * 0.1f, S.Orange, 12);
                Bar(0f, -h * 0.5f - 0.1f, w + 0.6f, 0.14f, 0.42f, S.Blue, 0.05f);
                return;
            }
            Bar(0f, 0f, 0.09f, h, 0.16f, S.Blue);
            Bar(0f, 0f, w, 0.09f, 0.15f, S.Blue);
            Bar(0f, -h * 0.5f - 0.2f, w + 0.75f, 0.17f, 0.4f, S.Blue, 0.07f);
        }

        /// <summary>집 오른쪽 대기소: 청록 뒷벽 · 줄무늬 차양 · 파란 기둥 · 의자 셋.</summary>
        static void Shelter(float x0, float x1, float y)
        {
            const float zBack = 1.55f, zFront = -0.85f, yBack = 2.65f, yFront = 2.2f; // 차양 뒤 · 앞 높이 (승강장 위)
            float w = x1 - x0, x = (x0 + x1) * 0.5f;
            Box(new Vector3(x, y + yBack * 0.5f, zBack + 0.08f), new Vector3(w, yBack, 0.16f), S.WallTeal, Quaternion.identity);
            for (var i = 1; i < 9; i++) foreach (var s in new[] { -1f, 1f }) Groove(new Vector3(x0 + w * i / 9f, y, zBack + 0.08f + s * 0.092f), Vector3.forward * s, yBack, S.Glass);

            Vector3 back = new(0f, y + yBack, zBack + 0.15f), front = new(0f, y + yFront, zFront);
            var q = Quaternion.LookRotation(back - front);
            const int stripes = 8;
            for (var i = 0; i < stripes; i++)
            {
                var at = Vector3.right * (x0 + 0.2f + (i + 0.5f) * (w + 0.1f) / stripes);
                var color = i % 2 == 0 ? S.Pink : S.White;
                RBox(at + (back + front) * 0.5f + q * Vector3.up * 0.16f, new Vector3((w + 0.1f) / stripes, 0.24f, (back - front).magnitude), color, 0.11f, q);
                Ball(at + front + new Vector3(0f, 0.06f, 0.02f), new Vector3((w + 0.1f) / stripes * 0.5f, 0.26f, 0.2f), color, 12);
            }
            RBox(new Vector3(x + 0.1f, y + yFront - 0.08f, zFront + 0.18f), new Vector3(w + 0.1f, 0.2f, 0.18f), S.Blue, 0.06f);
            RBox(Vector3.right * x1 + (back + front) * 0.5f - Vector3.up * 0.06f, new Vector3(0.18f, 0.2f, (back - front).magnitude), S.Blue, 0.06f, q);
            foreach (var (z, h) in new[] { (zFront + 0.18f, yFront - 0.15f), (zBack - 0.1f, yBack - 0.1f) })
            {
                Tube(new Vector3(x1, y, z), 0.15f, 0.15f, h, 14, S.Blue);
                Tube(new Vector3(x1, y + h - 0.2f, z), 0.21f, 0.21f, 0.16f, 14, S.Orange);
            }

            var colors = new[] { S.Crimson, S.Orange, S.Blue };
            for (var i = 0; i < 3; i++)
            {
                var at = new Vector3(x0 + 0.62f + i * 0.88f, y, 0.75f);
                RBox(at + Vector3.up * 0.24f, new Vector3(0.2f, 0.48f, 0.2f), S.Navy, 0.04f);
                RBox(at + Vector3.up * 0.55f, new Vector3(0.76f, 0.2f, 0.74f), colors[i], 0.1f);
                RBox(at + new Vector3(0f, 0.98f, 0.32f), new Vector3(0.74f, 0.95f, 0.2f), colors[i], 0.1f, Quaternion.Euler(8f, 0f, 0f));
            }
        }

        /// <summary>방울 셋 나무 (side = 작은 방울이 붙는 쪽).</summary>
        static void Tree(Vector3 at, float side)
        {
            Tube(at, 0.24f, 0.2f, 2.6f, 12, S.Brown);
            Ball(at + new Vector3(0.05f, 3.35f, 0f), new Vector3(1.02f, 1.1f, 1f), S.Lime, 20);
            Ball(at + new Vector3(-0.5f * side, 2.45f, -0.15f), Vector3.one * 0.8f, S.Teal, 18);
            Ball(at + new Vector3(0.52f * side, 2.55f, -0.35f), Vector3.one * 0.6f, S.Olive, 16);
        }

        static void Shrub(Vector3 at)
        {
            Ball(at + new Vector3(-0.4f, 0.4f, 0f), new Vector3(0.45f, 0.62f, 0.45f), S.Bush, 14);
            Ball(at + new Vector3(0.36f, 0.42f, 0.05f), new Vector3(0.5f, 0.66f, 0.48f), S.Bush, 14);
            Ball(at + new Vector3(0f, 0.4f, -0.2f), new Vector3(0.38f, 0.55f, 0.36f), S.Teal, 14);
        }

        /// <summary>꽃 다섯 송이 화분.</summary>
        static void Planter(Vector3 at)
        {
            RBox(at + Vector3.up * 0.24f, new Vector3(1.4f, 0.48f, 0.62f), S.Clay, 0.06f);
            RBox(at + Vector3.up * 0.5f, new Vector3(1.56f, 0.18f, 0.76f), S.White, 0.08f);
            var flowers = new[] { (-0.52f, 0.95f, 0.08f, S.Crimson), (-0.28f, 0.74f, -0.2f, S.White), (0f, 0.93f, 0.05f, S.Orange), (0.26f, 0.72f, -0.2f, S.Crimson), (0.52f, 0.9f, 0.06f, S.White) };
            var q = Quaternion.Euler(35f, 0f, 0f); // 앞 위를 본다
            foreach (var (x, y, z, color) in flowers)
            {
                var c = at + new Vector3(x, y, z);
                Ball(c + new Vector3(0f, -0.16f, 0.06f), new Vector3(0.2f, 0.17f, 0.18f), S.Teal, 10);
                for (var i = 0; i < 5; i++) Ball(c + q * (Quaternion.Euler(0f, 0f, i * 72f) * new Vector3(0f, 0.115f, 0f)), Vector3.one * 0.082f, color, 8);
                Ball(c + q * new Vector3(0f, 0f, -0.06f), Vector3.one * 0.075f, color == S.Orange ? S.Crimson : S.Orange, 8);
            }
        }
    }
}

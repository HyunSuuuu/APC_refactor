using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 퍼즐 매트 바닥 (2026-12-22 사용자 모델 `Floor_test.fbx` = 1m 퍼즐 4개가 맞물린 2m 한 장)에서 게임이 쓰는 에셋을 굽는다. 모델이나 `Scale`을 바꾸면 다시 실행한다.
    /// 8배로 키워 퍼즐 하나가 1m 바닥 타일 64개(8m × 8m)를 덮는다 (2026-12-22 사용자). 한 벌(16m)이 구역(12m)과 안 맞아 구역 4칸마다 되풀이되는 자리별로 잘라 16개(번호 = x % 4 + z % 4 × 4)를 굽는다.
    /// - `PuzzleFloor_Near0 ~ 15`: 구역(12m) 한 칸. 정점 색 RGBA 중 하나만 1 = 한 벌에서 몇 번째 퍼즐인지 → `APC/ToyTone`이 월드 자리로 조각마다 색을 뽑는다.
    /// - `PuzzleFloor_Far` + `PuzzleFloor_Pieces.png`: 조금만 멀어져도 쓰는 판 한 장(정점 4)과 퍼즐 모양 텍스처(색 규칙은 같다).
    /// 홈은 높이를 윗면에 맞추고 노멀 음영 · 어두운 색으로만 낸다 — 실제로 파 두면 손그림 외곽선(깊이로 찾음)이 홈마다 점선을 그린다.
    /// </summary>
    static class PuzzleFloorBuilder
    {
        const string Folder = "Assets/Art/Model/Floor/";
        const float Scale = 8f, Tile = 2f * Scale, Module = 12f;
        const int Phases = 4; // 구역 몇 칸마다 무늬가 되풀이되나: Module × Phases가 Tile의 배수여야 한다 (FloorChecker가 메시 수로 안다)
        const float Shift = 12f;  // 무늬 시작을 옮겨 퍼즐 경계가 10 × 10 · 6 × 6 땅 끝(x · z = 6m + 8m × n)에 딱 맞게 (2026-12-23 사용자). 셰이더 `puzzleUV`의 18 = 6 + 이 값
        const int Pixels = 512;
        const float Groove = 0.8f; // 홈 밝기 `임시`
        const float Thickness = 0.12f; // 바닥 두께 m (모델 원래 두께)

        [MenuItem("APC/Art/Build Puzzle Floor")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Floor_test.fbx");
            if (model == null)
            {
                Debug.LogError($"[퍼즐 바닥] {Folder}Floor_test.fbx가 없습니다.");
                return;
            }

            // 삼각형을 모델 좌표로 모은다
            var points = new List<Vector3>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var v = filter.sharedMesh.vertices;
                foreach (var i in filter.sharedMesh.triangles) points.Add(filter.transform.localToWorldMatrix.MultiplyPoint3x4(v[i]));
            }
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(p);
            if (Mathf.Abs(bounds.size.x * Scale - Tile) > 0.01f || Mathf.Abs(bounds.size.z * Scale - Tile) > 0.01f)
            {
                Debug.LogError($"[퍼즐 바닥] 모델 크기가 {Tile / Scale}m × {Tile / Scale}m가 아닙니다: {bounds.size}");
                return;
            }
            var origin = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z); // 가운데 · 윗면 = 0
            for (var i = 0; i < points.Count; i++) points[i] -= origin;

            var normals = new List<Vector3>();
            for (var t = 0; t < points.Count; t += 3) normals.Add(Vector3.Cross(points[t + 1] - points[t], points[t + 2] - points[t]).normalized);
            var piece = Pieces(points, normals);
            if (piece == null) return;
            for (var i = 0; i < points.Count; i++) points[i] *= Scale;

            for (var i = 0; i < Phases * Phases; i++)
            {
                var start = new Vector3(-(i % Phases * Module + Shift) % Tile, 0f, -(i / Phases * Module + Shift) % Tile) - new Vector3(Module / 2f, 0f, Module / 2f); // 첫 퍼즐 한 벌의 왼쪽 아래 (구역 가운데 기준)
                SaveNear(i, start, points, normals, piece);
            }
            SaveFar();
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Toy/M_Toy_Sponge.mat");
            material.SetFloat("_ToyScale", Tile / 2f); // 셰이더 · FloorChecker가 퍼즐 크기로 쓴다
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets(); // 텍스처를 다시 가져오기 전에 — 새로 만든 메시가 빈 채로 남은 적이 있다
            SavePieces(points, normals, piece);
        }

        /// <summary>삼각형마다 퍼즐 번호(0 ~ 3). 위를 보는 면 · 경사면을 변으로 이어 덩어리를 찾는다 — 옆면은 이웃 퍼즐과 겹쳐 빼고, 안 쓰므로 −1.</summary>
        static int[] Pieces(List<Vector3> points, List<Vector3> normals)
        {
            var parent = Enumerable.Range(0, normals.Count).ToArray();
            int Root(int i)
            {
                while (parent[i] != i) i = parent[i] = parent[parent[i]];
                return i;
            }
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 2000f); // 0.5mm
            var edges = new Dictionary<(Vector3Int, Vector3Int), int>();
            for (var t = 0; t < normals.Count; t++)
            {
                if (normals[t].y < 0.1f) continue;
                for (var k = 0; k < 3; k++)
                {
                    var a = Key(points[t * 3 + k]);
                    var b = Key(points[t * 3 + (k + 1) % 3]);
                    edges[(a, b)] = t;
                }
            }
            foreach (var pair in edges)
                // 같은 퍼즐의 이웃 면은 변을 반대로 돈다. 두 퍼즐이 맞닿은 홈 바닥도 그러므로, 둘 다 경사면이면 잇지 않는다
                if (edges.TryGetValue((pair.Key.Item2, pair.Key.Item1), out var other) && (normals[pair.Value].y > 0.99f || normals[other].y > 0.99f))
                    parent[Root(pair.Value)] = Root(other);

            var size = new Dictionary<int, float>();
            var sum = new Dictionary<int, Vector3>();
            for (var t = 0; t < normals.Count; t++)
            {
                if (normals[t].y < 0.99f) continue;
                var area = Vector3.Cross(points[t * 3 + 1] - points[t * 3], points[t * 3 + 2] - points[t * 3]).magnitude;
                var root = Root(t);
                size[root] = size.GetValueOrDefault(root) + area;
                sum[root] = sum.GetValueOrDefault(root) + (points[t * 3] + points[t * 3 + 1] + points[t * 3 + 2]) / 3f * area;
            }
            var ids = size.Keys.ToDictionary(r => r, r => (sum[r].x / size[r] > 0f ? 1 : 0) + (sum[r].z / size[r] > 0f ? 2 : 0)); // 무게중심이 있는 사분면
            if (ids.Count != 4 || ids.Values.Distinct().Count() != 4)
            {
                Debug.LogError($"[퍼즐 바닥] 퍼즐 4개로 나뉘지 않습니다 ({ids.Count}개).");
                return null;
            }
            // 윗면과 변이 안 닿는 모서리 경사면은 가장 가까운 윗면의 퍼즐
            var tops = Enumerable.Range(0, normals.Count).Where(t => normals[t].y > 0.99f).ToArray();
            Vector3 Center(int t) => (points[t * 3] + points[t * 3 + 1] + points[t * 3 + 2]) / 3f;
            return Enumerable.Range(0, normals.Count).Select(t =>
            {
                if (normals[t].y < 0.1f) return -1;
                if (ids.TryGetValue(Root(t), out var id)) return id;
                var nearest = tops.OrderBy(o => Enumerable.Range(0, 9).Min(k => (points[t * 3 + k / 3] - points[o * 3 + k % 3]).sqrMagnitude)).ThenBy(o => (Center(o) - Center(t)).sqrMagnitude).First();
                return ids[Root(nearest)];
            }).ToArray();
        }

        static Color32 Weight(int id, byte value = 255) => new(id == 0 ? value : (byte)0, id == 1 ? value : (byte)0, id == 2 ? value : (byte)0, id == 3 ? value : (byte)0);

        /// <summary>다각형에서 축(0 = x, 2 = z) 값 × sign이 limit 이하인 쪽만 남긴다.</summary>
        static List<Vector3> Clip(List<Vector3> polygon, int axis, float sign, float limit)
        {
            var kept = new List<Vector3>();
            for (var i = 0; i < polygon.Count; i++)
            {
                Vector3 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                float da = a[axis] * sign - limit, db = b[axis] * sign - limit;
                if (da <= 0f) kept.Add(a);
                if (da < 0f && db > 0f || da > 0f && db < 0f) kept.Add(Vector3.Lerp(a, b, da / (da - db)));
            }
            return kept;
        }

        static void SaveNear(int variant, Vector3 first, List<Vector3> points, List<Vector3> normals, int[] piece)
        {
            const float h = Module / 2f;
            var index = new Dictionary<(Vector3Int, Vector3Int, int), int>();
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color32>();
            var triangles = new List<int>();
            for (var z = first.z + Tile / 2f; z - Tile / 2f < h; z += Tile)
                for (var x = first.x + Tile / 2f; x - Tile / 2f < h; x += Tile)
                    for (var t = 0; t < normals.Count; t++)
                    {
                        if (piece[t] < 0) continue; // 밑면 · 퍼즐 사이 옆면은 안 보인다
                        var top = normals[t].y > 0.99f;
                        var normal = top ? Vector3.up : normals[t];
                        // 높이는 홈도 윗면도 0 — 모델의 두 메시는 윗면 높이가 조금 달라 낮은 쪽이 받침 판에 묻힌다
                        var polygon = Enumerable.Range(0, 3).Select(k => new Vector3(points[t * 3 + k].x + x, 0f, points[t * 3 + k].z + z)).ToList();
                        polygon = Clip(Clip(Clip(Clip(polygon, 0, 1f, h), 0, -1f, h), 2, 1f, h), 2, -1f, h);
                        if (polygon.Count < 3) continue;
                        var corners = polygon.Select(p =>
                        {
                            var key = (Vector3Int.RoundToInt(p * 2000f), Vector3Int.RoundToInt(normal * 50f), piece[t]);
                            if (index.TryGetValue(key, out var i)) return i;
                            index[key] = i = v.Count;
                            v.Add(p);
                            n.Add(normal);
                            c.Add(Weight(piece[t], (byte)(top ? 255 : 255 * Groove)));
                            return i;
                        }).ToArray();
                        for (var k = 2; k < corners.Length; k++)
                            if (corners[0] != corners[k - 1] && corners[k - 1] != corners[k] && corners[k] != corners[0])
                                triangles.AddRange(new[] { corners[0], corners[k - 1], corners[k] });
                    }

            void Quad(Vector3 normal, params Vector3[] corners)
            {
                var start = v.Count;
                foreach (var p in corners)
                {
                    v.Add(p);
                    n.Add(normal);
                    c.Add(new Color32(51, 51, 51, 51)); // 네 색을 섞어 어둡게
                }
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            // 받침 판: 조각마다 변을 나눈 자리가 달라 생기는 실틈으로 바닥 밑이 비치지 않게. 더 낮추면 실틈마다 외곽선이 점으로 찍힌다
            Quad(Vector3.up, new Vector3(-h, -0.001f, -h), new Vector3(-h, -0.001f, h), new Vector3(h, -0.001f, h), new Vector3(h, -0.001f, -h));
            // 구역 옆면: 바깥이 더 낮은 부지 끝에서 보인다
            for (var side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Quad(turn * Vector3.back, turn * new Vector3(-h, -Thickness, -h), turn * new Vector3(-h, 0f, -h), turn * new Vector3(h, 0f, -h), turn * new Vector3(h, -Thickness, -h));
            }

            var mesh = Mesh($"PuzzleFloor_Near{variant}");
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            Debug.Log($"[퍼즐 바닥] 구역 {variant} 정점 {v.Count} · 삼각형 {triangles.Count / 3}");
        }

        static void SaveFar()
        {
            const float h = Module / 2f;
            var mesh = Mesh("PuzzleFloor_Far");
            mesh.vertices = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.colors32 = new Color32[4]; // 모두 0 = 텍스처에서 읽는다 (자리는 셰이더가 월드 좌표로)
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        static Mesh Mesh(string name)
        {
            var path = $"{Folder}{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); // 있으면 그 메시에 다시 써서 씬 참조를 지킨다
            if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh { name = name }, path);
            mesh.Clear();
            return mesh;
        }

        static void SavePieces(List<Vector3> points, List<Vector3> normals, int[] piece)
        {
            var pixels = new Color32[Pixels * Pixels];
            for (var t = 0; t < normals.Count; t++)
            {
                if (piece[t] < 0) continue;
                var color = Weight(piece[t], (byte)(normals[t].y > 0.99f ? 255 : 255 * Groove));
                Vector2 P(int k) => new((points[t * 3 + k].x / Tile + 0.5f) * Pixels, (points[t * 3 + k].z / Tile + 0.5f) * Pixels);
                Vector2 a = P(0), b = P(1), d = P(2);
                float Side(Vector2 from, Vector2 to, Vector2 p) => (to.x - from.x) * (p.y - from.y) - (to.y - from.y) * (p.x - from.x);
                for (var y = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, d.y)))); y <= Mathf.Min(Pixels - 1, Mathf.Max(a.y, Mathf.Max(b.y, d.y))); y++)
                    for (var x = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, d.x)))); x <= Mathf.Min(Pixels - 1, Mathf.Max(a.x, Mathf.Max(b.x, d.x))); x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float s0 = Side(a, b, p), s1 = Side(b, d, p), s2 = Side(d, a, p);
                        if (s0 >= 0f && s1 >= 0f && s2 >= 0f || s0 <= 0f && s1 <= 0f && s2 <= 0f) pixels[y * Pixels + x] = color;
                    }
            }
            var empty = pixels.Count(c => c.r + c.g + c.b + c.a == 0);
            if (empty > 0) Debug.LogError($"[퍼즐 바닥] 모델에 빈 곳이 있습니다: 픽셀 {empty}개");
            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            var path = Folder + "PuzzleFloor_Pieces.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false; // 색이 아니라 퍼즐 번호
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.anisoLevel = 2; // 비스듬히 보는 바닥
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}

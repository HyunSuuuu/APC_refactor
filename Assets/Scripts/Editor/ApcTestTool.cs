using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using APC.Data;
using APC.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace APC.EditorTools
{
    /// <summary>
    /// APC_Test Tool (2026-12-02) — 팔레트 셰이딩을 한 번에 만들고 비교한다. 메뉴 `APC > APC_Test Tool`.
    /// 라이트맵 · 새 텍스처 없음: 면이 화면에서 윗면 · 왼쪽 면 · 오른쪽 면 중 어디인지로 밝기 3단을 정하고,
    /// 원래 색 × 밝기에 가장 가까운 `Color_Pallet` 칸으로 UV0만 옮긴다. 세 면은 서로 다른 칸을 강제 → 경계가 늘 보인다.
    /// 결과 = 오브젝트마다 UV0 전용 버퍼(회전 4개, `Art/PaletteShade/{프리팹}.asset`). 메시는 원본 fbx 그대로라 꼭짓점을 나눌 수 없다
    /// → 붙은 면들이 다른 칸을 원하는 꼭짓점(충돌)은 넓이가 큰 쪽을 따르고 표에 센다.
    /// [전체 적용] = 버퍼 + 비교 씬(원본 게임 조명 | 0 · 90 · 180 · 270°). 원본 프리팹은 [게임 프리팹에 적용]에서만 바뀐다.
    /// </summary>
    public sealed class ApcTestTool : EditorWindow
    {
        const string PalettePath = "Assets/Art/Model/Prop_1/Color_Pallet.png";
        const string LitPath = "Assets/Art/Materials/M_Prop.mat";
        const string UnlitPath = "Assets/Art/Materials/M_PropUnlit.mat";
        const string StreamFolder = "Assets/Art/PaletteShade";
        const string ScenePath = "Assets/Lab/PaletteShade/PaletteShade_Compare.unity";
        const float Spacing = 4f;
        // 둥근 모델 = 꼭짓점을 공유해 칸 사이 UV가 섞여 얼룩 (사용자 결정 2026-12-02) → 원래 재질 · 실시간 빛 그대로
        // shortcut: 프리팹 이름 목록, 둥근 오브젝트가 늘면 여기에 더한다
        static readonly HashSet<string> RoundModels = new() { "Decor_tree_s", "Decor_tree_L", "Decor_tree_plam", "Decor_Plant_Pot" };
        static readonly Vector3 ScreenRight = new Vector3(1f, 0f, 1f).normalized;  // Game 카메라 yaw -45°에서 화면 오른쪽
        static readonly Vector3 ScreenDown = new Vector3(1f, 0f, -1f).normalized;  // 화면 아래

        // 화면 기준 면 밝기 배율 `임시` — 해(yaw 330°)가 왼쪽 앞에서 오므로 왼쪽 면이 오른쪽 면보다 밝다
        [SerializeField] float topTone = 1f;
        [SerializeField] float leftTone = 0.82f;
        [SerializeField] float rightTone = 0.64f;
        [SerializeField] string report = "";
        Vector2 scroll;

        [MenuItem("APC/APC_Test Tool")]
        static void Open() => GetWindow<ApcTestTool>("APC_Test Tool");

        void OnGUI()
        {
            EditorGUILayout.LabelField("팔레트 셰이딩 (UV 버퍼)", EditorStyles.boldLabel);
            topTone = EditorGUILayout.Slider("윗면 배율", topTone, 0.5f, 1.5f);
            leftTone = EditorGUILayout.Slider("왼쪽 면 배율", leftTone, 0.3f, 1.2f);
            rightTone = EditorGUILayout.Slider("오른쪽 면 배율", rightTone, 0.2f, 1.2f);
            EditorGUILayout.Space();
            if (GUILayout.Button("전체 적용 (UV 버퍼 + 비교 씬)", GUILayout.Height(30))) report = Build(false);
            if (GUILayout.Button("게임 프리팹에 적용")) report = Build(true);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        // ───────── 팔레트 ─────────

        sealed class Palette
        {
            const int CellPx = 32; // Color_Pallet = 32px 칸 격자 (1024 = 32칸)
            public Color[] colors;  // sRGB
            public Vector2[] uvs;   // 칸 중앙
            Vector2Int[] cellOf;    // 격자 위치
            int[,] grid;            // 격자 → 칸 번호, 단색 아닌 칸 -1
            readonly Dictionary<int, int[]> toneCache = new();
            Color32[] pixels;
            int width, height;

            public static Palette Load()
            {
                var texture = new Texture2D(2, 2);
                texture.LoadImage(File.ReadAllBytes(PalettePath)); // 원본 PNG 그대로 (임포터 Read/Write와 무관)
                var p = new Palette { pixels = texture.GetPixels32(), width = texture.width, height = texture.height };
                DestroyImmediate(texture);
                int columns = p.width / CellPx, rows = p.height / CellPx;
                p.grid = new int[columns, rows];
                var colors = new List<Color>(); var uvs = new List<Vector2>(); var cells = new List<Vector2Int>();
                const int r = 12; // 중앙 ± 12px가 모두 같은 색인 칸만 (경계 섞임 · 빈 영역 제외)
                for (var cy = 0; cy < rows; cy++)
                for (var cx = 0; cx < columns; cx++)
                {
                    int x = cx * CellPx + CellPx / 2, y = cy * CellPx + CellPx / 2;
                    var c = p.At(x, y);
                    p.grid[cx, cy] = -1;
                    if (!Same(p.At(x - r, y - r), c) || !Same(p.At(x + r, y - r), c) || !Same(p.At(x - r, y + r), c) || !Same(p.At(x + r, y + r), c)) continue;
                    p.grid[cx, cy] = colors.Count;
                    colors.Add(c);
                    uvs.Add(new Vector2((float)x / p.width, (float)y / p.height));
                    cells.Add(new Vector2Int(cx, cy));
                }
                p.colors = colors.ToArray(); p.uvs = uvs.ToArray(); p.cellOf = cells.ToArray();
                return p;
            }

            Color32 At(int x, int y) => pixels[Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];
            static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

            /// <summary>
            /// 원래 UV 칸의 면별 칸 (윗면 · 왼쪽 · 오른쪽). 후보 = 원래 칸과 바로 붙은 8칸, 세 칸은 서로도 붙어야 한다 —
            /// 꼭짓점을 공유한 삼각형에서 UV가 섞여도 이웃 칸 사이라 중간 색 줄(무지개)이 생기지 않는다.
            /// 세 면은 늘 다른 칸 (후보가 없으면 앞 칸을 그대로 씀).
            /// </summary>
            public int[] Tones(Vector2 uv, float[] k)
            {
                var cx = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.x, 1f) * width) / CellPx, 0, grid.GetLength(0) - 1);
                var cy = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.y, 1f) * height) / CellPx, 0, grid.GetLength(1) - 1);
                var home = grid[cx, cy];
                if (home < 0) return null; // 단색 칸 밖 UV → 원래 UV 유지
                if (toneCache.TryGetValue(home, out var cached)) return cached;
                var candidates = new List<int>();
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x >= 0 && y >= 0 && x < grid.GetLength(0) && y < grid.GetLength(1) && grid[x, y] >= 0) candidates.Add(grid[x, y]);
                }
                var cells = new int[k.Length];
                for (var i = 0; i < k.Length; i++)
                {
                    var target = (colors[home].linear * k[i]).gamma;
                    var best = home; var bestD = float.MaxValue;
                    foreach (var c in candidates)
                    {
                        if (!Fits(c, cells, i)) continue;
                        var dr = colors[c].r - target.r; var dg = colors[c].g - target.g; var db = colors[c].b - target.b;
                        var d = 2f * dr * dr + 4f * dg * dg + 3f * db * db; // 사람 눈 가중 거리
                        if (d < bestD) { bestD = d; best = c; }
                    }
                    cells[i] = best;
                }
                return toneCache[home] = cells;
            }

            /// <summary>앞에서 고른 칸들과 다르고 모두 바로 붙어 있는지 — 세 칸이 서로 이웃이어야 어떤 삼각형도 2칸 넘게 섞이지 않는다.</summary>
            bool Fits(int c, int[] picked, int count)
            {
                for (var j = 0; j < count; j++)
                {
                    var d = cellOf[c] - cellOf[picked[j]];
                    if (picked[j] == c || Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) > 1) return false;
                }
                return true;
            }
        }

        // ───────── 굽기 (UV만) ─────────

        struct Result { public int vertices, conflicts; }

        /// <summary>렌더러 하나의 회전 4개 UV0. 꼭짓점마다 붙은 면들이 원하는 칸 중 넓이 합이 큰 것.</summary>
        Vector2[][] Shade(MeshRenderer renderer, Mesh mesh, Transform root, Palette palette, ref Result result)
        {
            var vertices = mesh.vertices; // 에디터에선 Read/Write가 꺼진 fbx도 읽힌다
            var sourceUV = mesh.uv;
            var toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var positions = vertices.Select(v => toRoot.MultiplyPoint3x4(v)).ToArray();
            var tones = new[] { topTone, leftTone, rightTone };
            var toneCells = sourceUV.Select(uv => palette.Tones(uv, tones)).ToArray();
            var output = new Vector2[4][];
            var conflicts = 0;
            for (var rotation = 0; rotation < 4; rotation++)
            {
                var turn = Quaternion.Euler(0f, rotation * 90f, 0f);
                var votes = new Dictionary<int, float>[vertices.Length];
                for (var s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s);
                    for (var t = 0; t < tris.Length; t += 3)
                    {
                        var cross = Vector3.Cross(positions[tris[t + 1]] - positions[tris[t]], positions[tris[t + 2]] - positions[tris[t]]);
                        var area = cross.magnitude;
                        if (area < 1e-9f) continue;
                        var face = Face(turn * (cross / area));
                        for (var j = 0; j < 3; j++)
                        {
                            var v = tris[t + j];
                            if (toneCells[v] == null) continue; // votes 없음 → 원래 UV
                            var cell = toneCells[v][face];
                            votes[v] ??= new Dictionary<int, float>();
                            votes[v].TryGetValue(cell, out var w);
                            votes[v][cell] = w + area;
                        }
                    }
                }
                var uvs = new Vector2[vertices.Length];
                var rotationConflicts = 0;
                for (var v = 0; v < vertices.Length; v++)
                {
                    if (votes[v] == null) { uvs[v] = sourceUV[v]; continue; }
                    if (votes[v].Count > 1) rotationConflicts++;
                    uvs[v] = palette.uvs[votes[v].OrderByDescending(p => p.Value).First().Key];
                }
                conflicts = Mathf.Max(conflicts, rotationConflicts);
                output[rotation] = uvs;
            }
            result.vertices += vertices.Length;
            result.conflicts += conflicts;
            return output;
        }

        /// <summary>월드 면 법선 → 0 윗면 · 1 화면 왼쪽 면 · 2 화면 오른쪽 면(아랫면 포함). 경사면은 가까운 쪽.</summary>
        static int Face(Vector3 n)
        {
            var side = new Vector2(n.x, n.z).magnitude;
            if (n.y >= side) return 0;
            if (-n.y >= side) return 2;
            return Vector3.Dot(n, ScreenRight) < 0f ? 1 : 2;
        }

        /// <summary>
        /// 삼각형마다 꼭짓점을 따로 가진 사본을 target에 쓴다 (2026-12-02). 꼭짓점을 공유하면 면 밝기가 다른 삼각형끼리 UV 하나를 나눠 써
        /// 삼각형 안에서 칸이 섞였다(저금통 — 면 가운데서 색이 바뀜). 충돌 꼭짓점이 있는 렌더러만 바꾼다.
        /// </summary>
        static void Flatten(Mesh source, Mesh target)
        {
            var vertices = source.vertices; var normals = source.normals; var uv = source.uv; var colors = source.colors;
            var outV = new List<Vector3>(); var outN = new List<Vector3>(); var outUV = new List<Vector2>(); var outC = new List<Color>();
            var subs = new List<int[]>();
            for (var s = 0; s < source.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s);
                var indices = new int[tris.Length];
                for (var i = 0; i < tris.Length; i++)
                {
                    var v = tris[i];
                    indices[i] = outV.Count;
                    outV.Add(vertices[v]);
                    if (normals.Length > 0) outN.Add(normals[v]);
                    if (uv.Length > 0) outUV.Add(uv[v]);
                    if (colors.Length > 0) outC.Add(colors[v]);
                }
                subs.Add(indices);
            }
            target.Clear();
            target.indexFormat = outV.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            target.SetVertices(outV);
            if (outN.Count > 0) target.SetNormals(outN);
            if (outUV.Count > 0) target.SetUVs(0, outUV);
            if (outC.Count > 0) target.SetColors(outC);
            target.subMeshCount = subs.Count;
            for (var s = 0; s < subs.Count; s++) target.SetTriangles(subs[s], s);
            target.RecalculateBounds();
        }

        /// <summary>
        /// 평면 사본(삼각형마다 꼭짓점)에서 위치 · 노멀 · 원래 UV · 색 · 회전 4개 팔레트 UV가 모두 같은 꼭짓점을 하나로 합친다 (최적화 2차 V1, 2026-12-05).
        /// 합친 꼭짓점은 값이 바이트까지 같아 모습이 그대로다 — 삼각형 순서도 그대로. 결과를 target에 쓰고 합친 UV 버퍼를 돌려준다.
        /// </summary>
        static Vector2[][] Weld(Mesh flat, Vector2[][] uvs, Mesh target)
        {
            var vertices = flat.vertices; var normals = flat.normals; var uv = flat.uv; var colors = flat.colors;
            var map = new Dictionary<(Vector3, Vector3, Vector2, Color, Vector2, Vector2, Vector2, (Vector2, int)), int>();
            var remap = new int[vertices.Length];
            var keep = new List<int>();
            for (var v = 0; v < vertices.Length; v++)
            {
                var key = (vertices[v], normals.Length > 0 ? normals[v] : default, uv.Length > 0 ? uv[v] : default, colors.Length > 0 ? colors[v] : default,
                    uvs[0][v], uvs[1][v], uvs[2][v], (uvs[3][v], 0));
                if (!map.TryGetValue(key, out var index))
                {
                    map[key] = index = keep.Count;
                    keep.Add(v);
                }
                remap[v] = index;
            }
            target.Clear();
            target.indexFormat = keep.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            target.SetVertices(keep.Select(v => vertices[v]).ToList());
            if (normals.Length > 0) target.SetNormals(keep.Select(v => normals[v]).ToList());
            if (uv.Length > 0) target.SetUVs(0, keep.Select(v => uv[v]).ToList());
            if (colors.Length > 0) target.SetColors(keep.Select(v => colors[v]).ToList());
            target.subMeshCount = flat.subMeshCount;
            for (var s = 0; s < flat.subMeshCount; s++) target.SetTriangles(flat.GetTriangles(s).Select(i => remap[i]).ToArray(), s);
            target.RecalculateBounds();
            var welded = new Vector2[4][];
            for (var r = 0; r < 4; r++) welded[r] = keep.Select(v => uvs[r][v]).ToArray();
            return welded;
        }

        static void CopyMesh(Mesh from, Mesh to)
        {
            var normals = from.normals; var uv = from.uv; var colors = from.colors;
            to.Clear();
            to.indexFormat = from.indexFormat;
            to.SetVertices(from.vertices);
            if (normals.Length > 0) to.SetNormals(normals);
            if (uv.Length > 0) to.SetUVs(0, uv);
            if (colors.Length > 0) to.SetColors(colors);
            to.subMeshCount = from.subMeshCount;
            for (var s = 0; s < from.subMeshCount; s++) to.SetTriangles(from.GetTriangles(s), s);
            to.RecalculateBounds();
        }

        /// <summary>UV0 하나만 든 메시 (위치 없음) — additionalVertexStreams 용.</summary>
        static void WriteStream(Mesh stream, Vector2[] uvs)
        {
            stream.Clear();
            // Float16 = 꼭짓점당 4바이트 (Float32의 절반). 칸 중앙 점(칸 ≈ 0.035)이라 half 오차(1 근처 ≈ 0.0005)는 칸을 벗어나지 않는다
            var half = new ushort[uvs.Length * 2];
            for (var i = 0; i < uvs.Length; i++) { half[i * 2] = Mathf.FloatToHalf(uvs[i].x); half[i * 2 + 1] = Mathf.FloatToHalf(uvs[i].y); }
            stream.SetVertexBufferParams(uvs.Length, new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
            stream.SetVertexBufferData(half, 0, 0, half.Length);
        }

        /// <summary>프리팹 하나의 버퍼 에셋 (이름이 같은 하위 에셋은 다시 씀 → 참조 유지).</summary>
        static Mesh[] SaveStreams(string prefabName, List<Vector2[][]> perRenderer, Mesh[] flatSources, Mesh[] built, out Mesh[] flats)
        {
            var path = $"{StreamFolder}/{prefabName}.asset";
            // 대표 객체 = 빈 메시 (다시 쓰지 않음) — 대표를 Clear · 다시 쓰면 두 번째 실행부터 "Main Object could not be found"
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CreateAsset(new Mesh { name = prefabName }, path);
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Where(m => !AssetDatabase.IsMainAsset(m)).ToDictionary(m => m.name);
            var streams = new Mesh[perRenderer.Count * 4];
            flats = new Mesh[perRenderer.Count];
            for (var i = 0; i < perRenderer.Count; i++)
            {
                if (flatSources[i] == null) continue;
                var name = $"{prefabName}_{i}_Flat"; // 이름이 같으면 다시 써서 프리팹 참조 유지
                if (!existing.Remove(name, out var flat)) AssetDatabase.AddObjectToAsset(flat = new Mesh { name = name }, path);
                if (built[i] != null) // 새로 나누고 합친 것 (지난번 사본이 그대로면 null)
                {
                    CopyMesh(built[i], flat);
                    APC.Visuals.SmoothNormals.Bake(flat); // 외곽선 헐용 uv3 — CopyMesh가 안 옮김 (2026-12-11)
                }
                EditorUtility.SetDirty(flat);
                flats[i] = flat;
            }
            for (var i = 0; i < perRenderer.Count; i++)
            for (var rotation = 0; rotation < 4; rotation++)
            {
                var name = $"{prefabName}_{i}_R{rotation}";
                if (!existing.Remove(name, out var stream)) AssetDatabase.AddObjectToAsset(stream = new Mesh { name = name }, path);
                WriteStream(stream, perRenderer[i][rotation]);
                EditorUtility.SetDirty(stream);
                streams[i * 4 + rotation] = stream;
            }
            foreach (var stale in existing.Values) DestroyImmediate(stale, true);
            return streams;
        }

        static bool IsPalette(MeshRenderer r, Texture palette)
        {
            if (!r.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null || filter.sharedMesh.vertexCount == 0) return false;
            var materials = r.sharedMaterials;
            return materials.Length > 0 && materials.All(m => m != null && m.GetTexturePropertyNameIDs().Any(id => m.GetTexture(id) == palette));
        }

        // ───────── 전체 적용 ─────────

        string Build(bool applyToPrefabs)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ObjectCatalog>("Assets/Data/ObjectCatalog.asset");
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);
            var lit = AssetDatabase.LoadAssetAtPath<Material>(LitPath);
            if (catalog == null || paletteTexture == null || lit == null) return "ObjectCatalog · Color_Pallet · M_Prop 중 없는 것이 있습니다.";
            if (!applyToPrefabs && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "취소";
            EnsureFolder(StreamFolder);
            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            var unlit = UnlitMaterial(paletteTexture);
            var palette = Palette.Load();
            var watch = System.Diagnostics.Stopwatch.StartNew();

            var table = new StringBuilder();
            table.AppendLine("오브젝트 | 렌더러 | 꼭짓점 | 충돌 꼭짓점 | 버퍼 KB");
            var total = new Result();
            var excluded = new List<string>();
            var jobs = new List<(GameObject prefab, int[] targets, Mesh[] streams, Mesh[] flats)>();
            foreach (var prefab in catalog.Objects.Select(d => d.prefab).Where(p => p != null).Distinct())
            {
                var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
                if (RoundModels.Contains(prefab.name)) { excluded.Add(prefab.name); continue; }
                var targets = Enumerable.Range(0, renderers.Length).Where(i => IsPalette(renderers[i], paletteTexture)).ToArray();
                if (targets.Length == 0) continue;
                var result = new Result();
                var uvs = new List<Vector2[][]>();
                var flatSources = new Mesh[targets.Length];
                var built = new Mesh[targets.Length];
                for (var k = 0; k < targets.Length; k++)
                {
                    var renderer = renderers[targets[k]];
                    var source = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var probe = new Result();
                    Shade(renderer, source, prefab.transform, palette, ref probe);
                    if (probe.conflicts == 0 && !AssetDatabase.GetAssetPath(source).StartsWith(StreamFolder))
                    {
                        uvs.Add(Shade(renderer, source, prefab.transform, palette, ref result)); // 원본 메시 그대로
                        continue;
                    }
                    // 충돌 꼭짓점이 있거나 지난번에 만든 사본이면: 삼각형마다 꼭짓점을 나눠 굽고(충돌 0) 같은 꼭짓점을 다시 합친다
                    flatSources[k] = source;
                    var flat = new Mesh();
                    Flatten(source, flat);
                    var flatUVs = Shade(renderer, flat, prefab.transform, palette, ref result);
                    built[k] = new Mesh();
                    uvs.Add(Weld(flat, flatUVs, built[k])); // 같은 꼭짓점 합치기 (V1) — 모습 그대로
                    result.vertices -= flat.vertexCount - built[k].vertexCount;
                    DestroyImmediate(flat);
                }
                jobs.Add((prefab, targets, SaveStreams(prefab.name, uvs, flatSources, built, out var flats), flats));
                foreach (var mesh in built) if (mesh != null) DestroyImmediate(mesh);
                table.AppendLine($"{prefab.name} | {targets.Length} | {result.vertices} | {result.conflicts} ({100f * result.conflicts / result.vertices:0}%) | {result.vertices * 4 * 4 / 1024f:0.0}");
                total.vertices += result.vertices;
                total.conflicts += result.conflicts;
            }
            AssetDatabase.SaveAssets();

            if (applyToPrefabs)
                foreach (var job in jobs) ApplyToPrefab(job.prefab, job.targets, job.streams, job.flats, unlit);
            else
                BuildScene(jobs, lit, unlit);
            AssetDatabase.SaveAssets();

            var head = $"{(applyToPrefabs ? "게임 프리팹에 적용" : "전체 적용")}: {jobs.Count}종 · {watch.ElapsedMilliseconds}ms · 팔레트 칸 {palette.colors.Length}개 · " +
                       $"제외(둥근 모델) {string.Join(", ", excluded)} · 꼭짓점 {total.vertices} · 충돌 {total.conflicts} ({100f * total.conflicts / Mathf.Max(1, total.vertices):0.0}%) · 버퍼 합계 {total.vertices * 4 * 4 / 1024f:0} KB";
            Debug.Log($"[APC_Test Tool] {head}\n{table}");
            return head + "\n\n" + table;
        }

        static Material UnlitMaterial(Texture palette)
        {
            var shader = Shader.Find("APC/Flat"); // 키워드 없음 = 빛 없이 팔레트 색 그대로 (최적화 2차 4.1)
            var material = AssetDatabase.LoadAssetAtPath<Material>(UnlitPath);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(shader), UnlitPath);
            material.shader = shader;
            material.SetTexture("_BaseMap", palette);
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Shade(GameObject root, int[] targets, Mesh[] streams, Mesh[] flats, Material unlit)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            var picked = targets.Select(i => renderers[i]).ToArray();
            for (var k = 0; k < picked.Length; k++)
                if (flats[k] != null) picked[k].GetComponent<MeshFilter>().sharedMesh = flats[k];
            foreach (var r in picked) r.sharedMaterials = Enumerable.Repeat(unlit, r.sharedMaterials.Length).ToArray();
            if (!root.TryGetComponent<PaletteShade>(out var shade)) shade = root.AddComponent<PaletteShade>();
            shade.Set(picked, streams);
        }

        static void ApplyToPrefab(GameObject prefab, int[] targets, Mesh[] streams, Mesh[] flats, Material unlit)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Shade(contents, targets, streams, flats, unlit);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        /// <summary>줄마다 한 오브젝트: 화면 왼쪽부터 원본(게임 조명) · 0 · 90 · 180 · 270°. 줄은 화면 아래로 (카메라 yaw -45° 기준).</summary>
        void BuildScene(List<(GameObject prefab, int[] targets, Mesh[] streams, Mesh[] flats)> jobs, Material lit, Material unlit)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Directional Light (게임 해)").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.color = new Color(1f, 0.957f, 0.839f);
            sun.transform.rotation = Quaternion.Euler(50f, 330f, 0f);
            RenderSettings.sun = sun;

            for (var row = 0; row < jobs.Count; row++)
            {
                var (prefab, targets, streams, flats) = jobs[row];
                var parent = new GameObject(prefab.name).transform;
                parent.position = ScreenDown * (row * Spacing);
                for (var column = 0; column < 5; column++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    go.transform.SetPositionAndRotation(parent.position + ScreenRight * (column * Spacing), Quaternion.Euler(0f, column == 0 ? 0f : (column - 1) * 90f, 0f));
                    go.name = column == 0 ? "원본" : $"R{(column - 1) * 90}";
                    if (column == 0)
                    {
                        // 이미 게임 프리팹에 적용했어도 원본 = 실시간 빛 재질
                        if (go.TryGetComponent<PaletteShade>(out var applied)) DestroyImmediate(applied);
                        var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
                        foreach (var i in targets)
                        {
                            renderers[i].additionalVertexStreams = null;
                            renderers[i].sharedMaterials = Enumerable.Repeat(lit, renderers[i].sharedMaterials.Length).ToArray();
                        }
                        continue;
                    }
                    Shade(go, targets, streams, flats, unlit);
                    go.GetComponent<PaletteShade>().Apply();
                }
            }

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.86f, 0.86f, 0.84f);
            cam.transform.rotation = Quaternion.Euler(45f, -45f, 0f); // Game 카메라 (ControlsConfig)
            cam.transform.position = ScreenRight * (2f * Spacing) + ScreenDown * (1f * Spacing) - cam.transform.forward * 40f; // 첫 세 줄 — 아래 줄은 카메라를 ScreenDown으로 옮겨 본다
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

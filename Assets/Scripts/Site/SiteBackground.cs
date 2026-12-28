using System.Collections.Generic;
using System.Linq;
using APC.Core;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 배경 모듈 (M14-7): 부지 밖 칸에 장식 프리팹을 놓는다.
    /// - 장 확장(SiteLayout.Stages, M28-1)이 있으면 **지금 장 크기에 맞춰 둘레를 다시 깐다**(`Rebuild`, 장이 넓어질 때마다):
    ///   하차 · 상차 구역이 바깥을 보는 칸 = 주차장 바닥(`parking`, 그 구역과 같은 회전), 위 · 아래 두 번째 줄 = 도로(`road`), 나머지 = 잔디.
    /// - 장이 없으면 옛 방식: `SiteLayout.Background` 표 그대로 처음 한 번.
    /// 걸을 수 없고 충돌체 · 해금 없음.
    /// 해금 · 이동 · 장 확장은 `RequestRebuild`로 표시만 하고 LateUpdate에서 프레임당 한 번 다시 깐다 (2026-12-03 — 세이브 불러오기 한 프레임에 약 40번 다시 깔아 11초 · 메시 +1.3GB).
    /// 실행 순서 −10: 같은 프레임 WallCutout.LateUpdate 스캔보다 먼저 깔아야 새 나무 · 가로등이 컷아웃 재질로 바뀐다.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class SiteBackground : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] FullMap fullMap; // 전체 맵에만 (R14) — 북 · 남 첫 줄이 주차장
        [Header("장 확장 둘레 (M28-1)")]
        [SerializeField, Tooltip("주차장 바닥 (Module_BgParking_1)")] GameObject parking;
        [SerializeField, Tooltip("가로 직선 도로 (Module_BgRoad_1)")] GameObject road;
        [SerializeField, Tooltip("위쪽 도로 회전")] int roadTopYaw = 270;
        [SerializeField, Tooltip("아래쪽 도로 회전")] int roadBottomYaw = 90;
        [SerializeField, Tooltip("잔디 (Module_BgGrass)")] GameObject grass;
        [SerializeField] int grassYaw = 90;
        [SerializeField, Min(2), Tooltip("부지 밖 몇 칸까지 깔까")] int ringDepth = 3;

        Transform root;
        bool dirty;

        void Start()
        {
            Rebuild();
            // 하차 · 상차 구역을 옮기면 주차장 바닥도 따라간다
            if (database.Site.Stages.Count > 0 && siteGrid != null)
                siteGrid.OnMoved.Subscribe(_ => RequestRebuild()).AddTo(this);
            if (database.Site.Stages.Count > 0 && siteGrid != null)
                siteGrid.OnUnlocked.Subscribe(_ => RequestRebuild()).AddTo(this); // 구역을 지으면 (M28-2 배치)
        }

        /// <summary>이번 프레임 끝(LateUpdate)에 한 번 다시 깐다. 한 프레임에 여러 번 불러도 한 번.</summary>
        public void RequestRebuild() => dirty = true;

        void LateUpdate()
        {
            if (!dirty) return;
            Rebuild();
        }

        /// <summary>배경을 지우고 다시 깐다 (장 확장 · 시작).</summary>
        public void Rebuild()
        {
            dirty = false;
            var layout = database.Site;
            if (root != null) Destroy(root.gameObject);
            foreach (var mesh in merged) Destroy(mesh);
            merged.Clear();
            root = new GameObject("Background").transform;
            root.SetParent(transform, false);

            var expansion = siteExpansion;
            if (layout.Stages.Count == 0 || expansion == null || parking == null || road == null || grass == null)
            {
                foreach (var placement in layout.Background)
                {
                    if (placement.prefab == null) continue;
                    Place(placement.prefab, placement.row, placement.column, placement.rotation);
                }
                MergeChunks();
                return;
            }

            var bounds = siteGrid.Crop ?? layout.StageBounds(expansion.Stage.CurrentValue); // 오른쪽 · 아래로 넓어짐 (M52-4, 2026-12-11 ~ 12-15는 위 · 오른쪽)
            var lots = new System.Collections.Generic.Dictionary<Vector2Int, int>(); // 주차장 칸 → 회전
            var grid = siteGrid;
            foreach (var entry in grid.Entries)
            {
                var module = entry.instance;
                if (module == null || !module.gameObject.activeSelf) continue;
                if (!areas.Of(module).HasBay) continue;
                var yaw = SiteGrid.YawOf(module);
                lots[grid.WorldToCell(module.transform.position) + Outward(yaw)] = yaw;
            }

            var castle = fullMap != null && fullMap.Config.Castle; // 성 맵: 서쪽 · 동쪽 첫 줄 = 상하차 주차장, 도로는 세로
            var full = fullMap != null && !castle; // 전체 맵: 북쪽 · 남쪽 첫 줄 = 상하차 주차장
            for (var row = bounds.yMin - ringDepth; row < bounds.yMax + ringDepth; row++)
            for (var column = bounds.xMin - ringDepth; column < bounds.xMax + ringDepth; column++)
            {
                if (bounds.Contains(new Vector2Int(column, row))) continue; // 부지 안
                var cell = new Vector2Int(column, row);
                GameObject prefab;
                int yaw;
                if (lots.TryGetValue(cell, out var lotYaw)) (prefab, yaw) = (parking, lotYaw);
                else if (castle && column == bounds.xMin - 1 && row >= bounds.yMin && row < bounds.yMax) (prefab, yaw) = (parking, 0);
                else if (castle && column == bounds.xMax && row >= bounds.yMin && row < bounds.yMax) (prefab, yaw) = (parking, 180);
                else if (castle && column == bounds.xMin - 2) (prefab, yaw) = (road, roadTopYaw - 90);
                else if (castle && column == bounds.xMax + 1) (prefab, yaw) = (road, roadBottomYaw - 90);
                else if (castle) (prefab, yaw) = (grass, grassYaw);
                else if (full && row == bounds.yMin - 1 && column >= bounds.xMin && column < bounds.xMax) (prefab, yaw) = (parking, 90);
                else if (full && row == bounds.yMax && column >= bounds.xMin && column < bounds.xMax) (prefab, yaw) = (parking, 270);
                else if (row == bounds.yMin - 2) (prefab, yaw) = (road, roadTopYaw);
                else if (row == bounds.yMax + 1) (prefab, yaw) = (road, roadBottomYaw);
                else (prefab, yaw) = (grass, grassYaw);
                Place(prefab, row, column, yaw);
            }
            MergeChunks();
        }

        const int ChunkCells = 3; // 묶음 한 변 (칸). 둘레 두께(ringDepth 3)와 같게
        readonly System.Collections.Generic.List<Mesh> merged = new();
        readonly System.Collections.Generic.Dictionary<Vector2Int, Transform> chunks = new();

        void Place(GameObject prefab, int row, int column, int yaw)
        {
            var key = new Vector2Int(Mathf.FloorToInt(row / (float)ChunkCells), Mathf.FloorToInt(column / (float)ChunkCells));
            if (!chunks.TryGetValue(key, out var chunk))
            {
                chunk = new GameObject($"Chunk_{key.x}_{key.y}").transform;
                chunk.SetParent(root, false);
                chunks[key] = chunk;
            }
            Core.Spawn.Instantiate(prefab, database.Site.CellCenter(row, column), Quaternion.Euler(0f, yaw, 0f), chunk);
        }

        readonly System.Collections.Generic.List<Renderer> mergedRenderers = new();
        readonly System.Collections.Generic.List<Renderer> sourceRenderers = new();
        bool zoomSubscribed;

        /// <summary>
        /// 배경을 3×3칸 묶음마다 머티리얼별로 합친다 (2026-12-01): 줌 아웃 때 배치 699 중 약 300이 배경 장식(데이지 · 튤립 · 나무 · 가로등 · 바닥) 렌더러였다 → 303.
        /// 모듈 하나씩 합치면 화면에 모듈 35개 × 재질 3~4 = 약 150이 남아 묶음으로 합친다.
        /// 합친 메시는 **줌 아웃(CameraRig.ZoomedOut)일 때만** 켠다: 가까이선 묶음이 화면에 조금만 걸려도 통째로 그려져 배치 174 → 194 · 삼각형 14만 → 34만이라 원본(렌더러별 컬링)이 낫다.
        /// 나무 · 가로등(컷아웃 대상)은 그것끼리 합쳐 이름을 지킨다 — WallCutout.Scan보다 먼저(같은 프레임) 불려야 원래 재질로 합쳐진다.
        /// </summary>
        void MergeChunks()
        {
            mergedRenderers.Clear();
            sourceRenderers.Clear();
            var cutout = Visuals.WallCutout.Active;
            foreach (var chunk in chunks.Values)
            {
                foreach (var r in chunk.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterials = NoOutline(r.sharedMaterials);
                SimplifyForFar(chunk);
                ModuleFloor.Combine(chunk, "BgMerged", cutout != null ? cutout.IsWall : null, merged, mergedRenderers, sourceRenderers);
            }
            chunks.Clear();

            var rig = cameraRig;
            if (rig == null) return; // 카메라가 없으면 합친 채로 둔다
            if (!zoomSubscribed)
            {
                zoomSubscribed = true;
                rig.ZoomedOut.Subscribe(UseMerged).AddTo(this);
            }
            else UseMerged(rig.ZoomedOut.CurrentValue);
        }

        static readonly Dictionary<Material, Material> noOutline = new();

        /// <summary>건물 밖 배경(나무 · 꽃 · 가로등 · 바닥)은 외곽선 Mask · Hull을 안 그린다 (2026-12-15 사용자) — 재질 자산은 건물 안 소품과 같이 써서 사본으로.</summary>
        static Material[] NoOutline(Material[] materials)
        {
            for (var i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null || !m.GetShaderPassEnabled("OutlineHull") && !m.GetShaderPassEnabled("OutlineMask")) continue;
                if (!noOutline.TryGetValue(m, out var copy))
                {
                    copy = new Material(m) { name = m.name + " (NoOutline)" };
                    copy.SetShaderPassEnabled("OutlineHull", false);
                    copy.SetShaderPassEnabled("OutlineMask", false);
                    noOutline[m] = copy;
                }
                materials[i] = copy;
            }
            return materials;
        }

        // 줌아웃 묶음에서 빼는 꽃 장식 (최적화 2차 V3) — shortcut: 메시 이름으로 고름, 배경 장식이 늘면 여기에 더한다
        static bool IsFlower(string mesh) => mesh.StartsWith("floor_tulip") || mesh.StartsWith("daisy") || mesh.StartsWith("floor_grass");

        // 메시 · 세로 축(±x/y/z) → 윗면 판 (메시 좌표 네 모서리 + 윗면 UV), 윗면이 한 팔레트 칸이 아니면 null
        readonly Dictionary<(Mesh, int), (Vector3[] corners, Vector2 uv)?> tops = new();

        /// <summary>
        /// 멀리서만 쓰는 묶음을 가볍게 (최적화 2차 V2 · V3, 2026-12-05).
        /// - 바닥: 배경 모듈도 `ModuleFloor`가 시작 때 타일을 모듈마다 합쳐 둔다(`FloorArt_*`, 모서리 경사 포함). 멀리서는 그 대신 타일마다 윗면 판 1장(4정점)을 묶음으로 —
        ///   모듈의 타일이 전부 판으로 바뀔 때만(윗면이 한 팔레트 칸), 아니면 그 모듈 바닥은 그대로 늘 켠다.
        /// - 꽃 장식은 묶음에서 빼고 원본만 가까이서.
        /// 바꾼 원본은 `sourceRenderers`(가까이서만 켬), 새 판은 `mergedRenderers`(멀리서만 켬).
        /// </summary>
        void SimplifyForFar(Transform chunk)
        {
            var toRoot = chunk.worldToLocalMatrix;
            var quads = new Dictionary<Material, (List<Vector3> v, List<Vector2> uv, List<int> i, Renderer first)>();
            foreach (var filter in chunk.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh != null && IsFlower(filter.sharedMesh.name) && filter.TryGetComponent<MeshRenderer>(out var flower) && flower.enabled)
                {
                    flower.enabled = false; // 합치기에서 빠짐 — UseMerged가 가까이서만 켠다
                    flower.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 높이 0.4m 이하 400개가 그림자 지도 삼각형의 대부분이었다 (2026-12-28)
                    sourceRenderers.Add(flower);
                }
            }
            foreach (var floor in chunk.GetComponentsInChildren<ModuleFloor>())
            {
                floor.FarByBackground = true; // 멀리용 바닥은 여기서 묶음으로 — ModuleFloor가 따로 안 만든다 (최적화 3차 V1)
                var art = floor.transform.Find(ModuleFloor.ArtName);
                if (art == null) continue;
                var tiles = new List<(MeshRenderer renderer, (Vector3[] corners, Vector2 uv)? quad, Mesh tris, Matrix4x4 toChunk)>();
                var all = true;
                foreach (var filter in art.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null || mesh.name.StartsWith(ModuleFloor.ArtName + "_") || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue; // 합친 것은 아래에서
                    if (!mesh.isReadable || renderer.sharedMaterial == null) { all = false; break; }
                    // 윗면이 한 팔레트 칸이면 판 1장, 아니면(차선 · 연석 타일) 위를 보는 삼각형만 (최적화 3차 V1 — 전엔 도로 · 주차장 모듈이 통째로 원본이었다)
                    var quad = TopOf(filter);
                    var tris = quad == null ? FloorTops.Of(mesh, filter.transform.InverseTransformDirection(Vector3.up)) : null;
                    if (quad == null && tris == null) { all = false; break; }
                    tiles.Add((renderer, quad, tris, toRoot * filter.transform.localToWorldMatrix));
                }
                if (!all || tiles.Count == 0) continue; // 판으로 못 바꾸는 타일이 있으면 이 모듈 바닥은 그대로
                foreach (var (renderer, quad, tris, toChunk) in tiles)
                {
                    var material = renderer.sharedMaterial;
                    if (!quads.TryGetValue(material, out var q)) quads[material] = q = (new List<Vector3>(), new List<Vector2>(), new List<int>(), renderer);
                    var start = q.v.Count;
                    if (quad is { } top)
                    {
                        foreach (var c in top.corners)
                        {
                            q.v.Add(toChunk.MultiplyPoint3x4(c));
                            q.uv.Add(top.uv);
                        }
                        var up = Vector3.Cross(q.v[start + 1] - q.v[start], q.v[start + 2] - q.v[start]).y > 0f;
                        q.i.AddRange(up ? new[] { start, start + 1, start + 2, start, start + 2, start + 3 } : new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                    }
                    else
                    {
                        var tv = tris.vertices;
                        var tuv = tris.uv;
                        foreach (var p in tv) q.v.Add(toChunk.MultiplyPoint3x4(p));
                        for (var k = 0; k < tv.Length; k++) q.uv.Add(tuv.Length == tv.Length ? tuv[k] : Vector2.zero);
                        foreach (var index in tris.triangles) q.i.Add(start + index); // 회전 · 이동뿐이라 감는 방향 그대로
                    }
                    if (renderer.enabled) // ModuleFloor가 못 합친 타일
                    {
                        renderer.enabled = false;
                        sourceRenderers.Add(renderer);
                    }
                }
                foreach (var r in art.GetComponentsInChildren<MeshRenderer>())
                    if (r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && f.sharedMesh.name.StartsWith(ModuleFloor.ArtName + "_")) sourceRenderers.Add(r);
            }
            foreach (var pair in quads)
            {
                var (v, uv, i, first) = pair.Value;
                var mesh = new Mesh { name = $"BgFloorFar_{pair.Key.name}", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(v);
                mesh.SetNormals(Enumerable.Repeat(toRoot.MultiplyVector(Vector3.up).normalized, v.Count).ToList());
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(i, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                merged.Add(mesh);
                var go = new GameObject(mesh.name) { layer = first.gameObject.layer };
                go.transform.SetParent(chunk, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = pair.Key;
                r.shadowCastingMode = first.shadowCastingMode;
                r.receiveShadows = first.receiveShadows;
                mergedRenderers.Add(r);
            }
        }

        /// <summary>타일 윗면 판: 세로 축이 메시 축과 나란하고 윗면(위를 보는 맨 위 꼭짓점) UV가 하나일 때만. 메시마다 한 번 계산.</summary>
        (Vector3[] corners, Vector2 uv)? TopOf(MeshFilter filter)
        {
            var up = filter.transform.InverseTransformDirection(Vector3.up);
            var axis = Mathf.Abs(up.x) > 0.99f ? 0 : Mathf.Abs(up.y) > 0.99f ? 1 : Mathf.Abs(up.z) > 0.99f ? 2 : -1;
            if (axis < 0) return null;
            var sign = up[axis] > 0f ? 1 : -1;
            var mesh = filter.sharedMesh;
            var key = (mesh, axis * 2 + (sign > 0 ? 1 : 0)); // ±축마다 다른 키
            if (tops.TryGetValue(key, out var cached)) return cached;
            var vertices = mesh.vertices; var normals = mesh.normals; var uvs = mesh.uv;
            (Vector3[] corners, Vector2 uv)? result = null;
            if (normals.Length == vertices.Length && uvs.Length == vertices.Length)
            {
                var height = float.MinValue;
                foreach (var p in vertices) height = Mathf.Max(height, p[axis] * sign);
                // 윗면 꼭짓점 UV가 모두 같은 팔레트 칸이면 한 색 — 판은 그 UV들의 평균(칸 안)
                // shortcut: 팔레트 = 32 × 32칸(Color_Pallet 1024px · 32px 칸, ApcTestTool과 같음), 팔레트가 바뀌면 여기도
                const int Cells = 32;
                Vector2Int? cell = null;
                var sum = Vector2.zero;
                var count = 0;
                var uniform = true;
                for (var k = 0; k < vertices.Length && uniform; k++)
                {
                    if (vertices[k][axis] * sign < height - 1e-4f || normals[k][axis] * sign < 0.99f) continue;
                    var c = Vector2Int.FloorToInt(uvs[k] * Cells);
                    cell ??= c;
                    uniform = cell.Value == c;
                    sum += uvs[k];
                    count++;
                }
                var uv = count > 0 ? sum / count : (Vector2?)null;
                if (uniform && uv != null)
                {
                    var b = mesh.bounds;
                    int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
                    var corners = new Vector3[4];
                    for (var k = 0; k < 4; k++)
                    {
                        var c = Vector3.zero;
                        c[axis] = height * sign;
                        c[a1] = k == 0 || k == 3 ? b.min[a1] : b.max[a1];
                        c[a2] = k < 2 ? b.min[a2] : b.max[a2];
                        corners[k] = c;
                    }
                    result = (corners, uv.Value);
                }
            }
            tops[key] = result;
            return result;
        }

        void UseMerged(bool far)
        {
            foreach (var r in mergedRenderers) if (r != null) r.enabled = far;
            foreach (var r in sourceRenderers) if (r != null) r.enabled = !far;
        }

        /// <summary>회전 → 주차장(로컬 −x)이 있는 칸 방향 (x = 열, y = 행). 0 = 서, 90 = 북, 180 = 동, 270 = 남.</summary>
        static Vector2Int Outward(int yaw) => yaw switch
        {
            90 => new Vector2Int(0, -1),
            180 => new Vector2Int(1, 0),
            270 => new Vector2Int(0, 1),
            _ => new Vector2Int(-1, 0),
        };
    }
}

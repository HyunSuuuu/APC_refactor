using System.Collections.Generic;
using APC.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace APC.Visuals
{
    /// <summary>
    /// 곡면 렌더링 시험 (2026-12-30): 셰이더(`CurvedWorld.hlsl`)에 휘는 값을 넣는다. 실제 위치 · 충돌 · 길찾기는 평평한 그대로.
    /// 메인 카메라를 그리는 동안만 켠다 — 증명사진 · 사장실 · 씬 뷰는 휘지 않는다. `CameraRig`가 새 물류센터에서만 붙인다.
    /// 터치 · 화면 위 UI · 월드 글자는 아직 안 맞춘다 (체크리스트 C2).
    /// </summary>
    public sealed class CurvedWorld : MonoBehaviour
    {
        const float BaseHeight = 30f;  // 세기를 정하는 화면 세로 (m) = 기본 거리 30
        const float MaxEdge = 2.2f;    // 휘는 판의 정점 간격 (m) `임시`
        const float ScanSeconds = 2f;  // 새로 놓인 것을 찾는 간격 `임시`
        const float ShadowPlane = 240f; // 휠 때 바닥 그림자 판 크기 (m) — 카메라를 따라간다

        static readonly int CenterId = Shader.PropertyToID("_CurvedCenter");
        static readonly int AxisId = Shader.PropertyToID("_CurvedAxis");

        Camera cam;
        Cameras.CameraRig rig;
        CurvedWorldConfig config;
        Transform shadow;
        Vector3 shadowScale, shadowAt;
        Color ground, sky; // 원래 배경색(DayLighting이 넣은 값) · 바꿔 넣은 하늘색
        bool on;
        float nextScan;
        Color lawnColor;

        readonly List<(MeshFilter filter, Mesh flat, Mesh dense)> split = new();
        readonly Dictionary<(Mesh, Vector3), Mesh> denseOf = new(); // 값 null = 나눌 필요 없음
        readonly HashSet<Renderer> seen = new(); // 이미 본 것 — 다시 볼 때 새로 놓인 것만
        readonly List<(Renderer renderer, Material flat, Material curved)> swapped = new();
        readonly Dictionary<Material, Material> curvedOf = new();

        public static void Attach(Cameras.CameraRig rig, Camera cam, GameDatabase database)
        {
            if (database.Center == null || database.Center.Curved == null) return;
            var world = rig.gameObject.AddComponent<CurvedWorld>();
            (world.rig, world.cam, world.config) = (rig, cam, database.Center.Curved);
            world.lawnColor = database.Center.LawnColor;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            Flat();
            if (cam != null) cam.ResetCullingMatrix();
            if (on) Restore();
        }

        void OnDestroy()
        {
            foreach (var mesh in denseOf.Values) if (mesh != null) Destroy(mesh);
            foreach (var material in curvedOf.Values) Destroy(material);
        }

        void LateUpdate()
        {
            if (on && !config.On) Restore();
            if (!config.On) return;
            PaintSky();
            for (var i = 0; on && i < split.Count; i++) // 확대하면 FloorChecker가 바닥 메시를 가까이용 · 멀리용으로 바꾼다
            {
                var filter = split[i].filter;
                if (filter == null || filter.sharedMesh == split[i].dense || DenseOf(filter) is not { } dense) continue;
                split[i] = (filter, filter.sharedMesh, dense);
                filter.sharedMesh = dense;
            }
            if (on && Time.unscaledTime < nextScan) return;
            on = true;
            nextScan = Time.unscaledTime + ScanSeconds;
            Adapt();
        }

        void Begin(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != cam || !config.On)
            {
                Flat();
                if (rendering == cam) cam.ResetCullingMatrix();
                return;
            }
            var t = cam.transform;
            var forward = t.forward;
            var half = cam.orthographicSize;
            var strength = config.Strength * (1f - rig.TopDownBlend) * (config.FitZoom ? BaseHeight * 0.5f / half : 1f);
            var center = t.position - forward * (t.position.y / Mathf.Min(forward.y, -0.01f)); // 화면 한가운데의 땅
            var axis = new Vector2(forward.x, forward.z).normalized;
            Shader.SetGlobalVector(AxisId, new Vector4(axis.x, axis.y, config.Shape == CurvedShape.Sphere ? 1f : 0f, cam.orthographic ? 0f : 1f));
            Shader.SetGlobalVector(CenterId, new Vector4(center.x, center.y, center.z, strength));
            if (cam.orthographic) FitCulling(strength, half);
            else FitPerspective(strength, center);
            if (shadow != null && on)
            {
                var step = MaxEdge * 2f; // 걸을 때 정점이 땅 위를 미끄러지지 않게 칸 단위로
                shadow.position = new Vector3(Mathf.Round(center.x / step) * step, shadowAt.y, Mathf.Round(center.z / step) * step);
            }
        }

        static void Flat()
        {
            Shader.SetGlobalVector(CenterId, Vector4.zero);
            Shader.SetGlobalVector(AxisId, Vector4.zero);
        }

        /// <summary>지평선 위 배경을 하늘색으로. DayLighting이 넣은 색(잔디색 × 시간대 빛)에서 시간대 빛만 옮겨 온다.</summary>
        void PaintSky()
        {
            if (cam.backgroundColor != sky) ground = cam.backgroundColor;
            Color now = ground.linear, lawn = lawnColor.linear, to = config.Sky.linear;
            sky = new Color(to.r * now.r / Mathf.Max(lawn.r, 0.01f), to.g * now.g / Mathf.Max(lawn.g, 0.01f), to.b * now.b / Mathf.Max(lawn.b, 0.01f), 1f).gamma;
            cam.backgroundColor = sky;
            sky = cam.backgroundColor;
        }

        /// <summary>원근: 거르는 범위의 위쪽을 수평선까지 넓히고, 지평선 너머로 완전히 가라앉은 것은 뺀다.</summary>
        void FitPerspective(float strength, Vector3 center)
        {
            if (strength <= 0f)
            {
                cam.ResetCullingMatrix();
                return;
            }
            const float tall = 15f; // 가장 높은 물체 (m) — 지평선 뒤에서도 꼭대기가 보인다
            var t = cam.transform;
            float near = cam.nearClipPlane, down = Mathf.Asin(-t.forward.y), tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var back = new Vector2(center.x - t.position.x, center.z - t.position.z).magnitude;
            var reach = Mathf.Sqrt(back * back + t.position.y / strength) + Mathf.Sqrt(tall / strength); // 카메라에서 잰 땅 위 거리
            var far = Mathf.Min(cam.farClipPlane, reach / Mathf.Cos(down) + tall);
            float wide = near * tan * cam.aspect, top = near * Mathf.Max(tan, Mathf.Tan(Mathf.Min(down + 0.05f, 1.4f)));
            cam.cullingMatrix = Matrix4x4.Frustum(-wide, wide, -near * tan, top, near, far) * cam.worldToCameraMatrix;
        }

        /// <summary>휘면 화면 위쪽 밖의 물체가 안으로 내려온다 → 거르는 범위를 보이는 땅 끝(지평선)까지 위로 넓힌다.</summary>
        void FitCulling(float strength, float half)
        {
            if (strength <= 0f)
            {
                cam.ResetCullingMatrix();
                return;
            }
            var pitch = Mathf.Asin(Mathf.Clamp(-cam.transform.forward.y, 0.01f, 1f));
            float sin = Mathf.Sin(pitch), bend = Mathf.Cos(pitch) * strength;
            var side = config.Shape == CurvedShape.Sphere ? half * cam.aspect : 0f;
            var top = half + bend * side * side;
            // 땅 위 거리 d의 화면 높이 = d·sin − bend·d². 이것이 top이 되는 d, 없으면 꼭대기(지평선)
            var root = sin * sin - 4f * bend * top;
            var reach = root > 0f ? (sin - Mathf.Sqrt(root)) / (2f * bend) : sin / (2f * bend);
            var up = Mathf.Max(half, reach * sin) + 2f;
            var wide = half * cam.aspect;
            cam.cullingMatrix = Matrix4x4.Ortho(-wide, wide, -half, up, cam.nearClipPlane, cam.farClipPlane) * cam.worldToCameraMatrix;
        }

        /// <summary>
        /// 휘지 못하는 것을 바꿔 끼운다: 정점이 드문 넓은 메시(바닥 12m · 잔디 · 그림자 판) → 촘촘한 메시, Unity 기본 셰이더(하차 통 · 바닥 선) → 휘는 셰이더.
        /// shortcut: 시험이라 켜진 동안 2초마다 새로 놓인 것을 찾는다. 게임에 넣기로 하면 프리팹 · 재질에서 고친다.
        /// </summary>
        void Adapt()
        {
            if (shadow == null && GameObject.Find("FloorShadow") is { } plane) // SunShadows가 만든다. 1km짜리라 카메라를 따라다니는 240m로 줄인다
            {
                shadow = plane.transform;
                (shadowScale, shadowAt) = (shadow.localScale, shadow.position);
            }
            if (shadow != null) shadow.localScale = new Vector3(ShadowPlane, ShadowPlane, 1f);

            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!seen.Add(renderer)) continue;
                var material = renderer.sharedMaterial;
                if (material == null) continue;
                if (CurvedOf(material) is { } curved)
                {
                    renderer.sharedMaterial = curved;
                    swapped.Add((renderer, material, curved));
                    continue;
                }
                if (material.shader.name.StartsWith("APC/") && renderer.TryGetComponent<MeshFilter>(out var filter) && DenseOf(filter) is { } dense)
                {
                    split.Add((filter, filter.sharedMesh, dense));
                    filter.sharedMesh = dense;
                }
            }
        }

        void Restore()
        {
            on = false;
            if (cam != null && cam.backgroundColor == sky) cam.backgroundColor = ground;
            foreach (var (filter, flat, dense) in split) if (filter != null && filter.sharedMesh == dense) filter.sharedMesh = flat; // 주인이 그새 새 메시로 바꿨으면 둔다
            foreach (var (renderer, flat, curved) in swapped) if (renderer != null && renderer.sharedMaterial == curved) renderer.sharedMaterial = flat;
            seen.Clear();
            split.Clear();
            swapped.Clear();
            if (shadow != null) (shadow.localScale, shadow.position) = (shadowScale, shadowAt);
        }

        Material CurvedOf(Material flat)
        {
            if (curvedOf.TryGetValue(flat, out var made)) return made;
            var lines = flat.shader.name == "Sprites/Default";
            if (!lines && flat.shader.name is not ("Universal Render Pipeline/Lit" or "Universal Render Pipeline/Baked Lit")) return null;
            made = new Material(Shader.Find(lines ? "APC/ParticleFlat" : "APC/Flat")) { name = flat.name + " (Curved)", renderQueue = flat.renderQueue };
            made.SetTexture("_BaseMap", flat.mainTexture);
            made.SetColor("_BaseColor", flat.color);
            var clear = flat.renderQueue >= (int)RenderQueue.Transparent;
            made.SetFloat("_SrcBlend", (float)(clear ? BlendMode.SrcAlpha : BlendMode.One));
            made.SetFloat("_DstBlend", (float)(clear ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            made.SetFloat("_ZWrite", clear ? 0f : 1f);
            made.SetFloat("_Cull", (float)(lines ? CullMode.Off : CullMode.Back));
            return curvedOf[flat] = made;
        }

        Mesh DenseOf(MeshFilter filter)
        {
            var mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable || mesh.subMeshCount != 1 || mesh.vertexCount > 2000) return null;
            var scale = filter.transform.lossyScale;
            var size = Vector3.Scale(mesh.bounds.size, scale);
            if (Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) <= MaxEdge) return null;
            var key = (mesh, scale);
            if (!denseOf.TryGetValue(key, out var dense)) denseOf[key] = dense = Split(mesh, scale, MaxEdge);
            return dense;
        }

        /// <summary>모든 변이 maxEdge(월드 m)보다 짧아질 때까지 가장 긴 변을 반으로 자른다. 이미 다 짧으면 null. 자를지는 변 길이로만 정해 이웃 삼각형과 틈이 안 생긴다.</summary>
        public static Mesh Split(Mesh source, Vector3 scale, float maxEdge)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector4>[4];
            source.GetVertices(points);
            source.GetNormals(normals);
            source.GetColors(colors);
            for (var i = 0; i < uvs.Length; i++) source.GetUVs(i, uvs[i] = new List<Vector4>());
            var count = points.Count;
            var middles = new Dictionary<(int, int), int>();
            var done = new List<int>();
            var work = new Stack<(int a, int b, int c)>();
            var triangles = source.triangles;
            for (var i = 0; i < triangles.Length; i += 3) work.Push((triangles[i], triangles[i + 1], triangles[i + 2]));
            while (work.Count > 0)
            {
                var (a, b, c) = work.Pop();
                float ab = Length(a, b), bc = Length(b, c), ca = Length(c, a);
                if (Mathf.Max(ab, bc, ca) <= maxEdge)
                {
                    done.Add(a);
                    done.Add(b);
                    done.Add(c);
                    continue;
                }
                if (bc > ab && bc >= ca) (a, b, c) = (b, c, a);
                else if (ca > ab && ca > bc) (a, b, c) = (c, a, b);
                var key = a < b ? (a, b) : (b, a);
                if (!middles.TryGetValue(key, out var m))
                {
                    middles[key] = m = points.Count;
                    points.Add((points[a] + points[b]) * 0.5f);
                    if (normals.Count > 0) normals.Add((normals[a] + normals[b]).normalized);
                    if (colors.Count > 0) colors.Add((colors[a] + colors[b]) * 0.5f);
                    foreach (var uv in uvs) if (uv.Count > 0) uv.Add((uv[a] + uv[b]) * 0.5f);
                }
                work.Push((a, m, c));
                work.Push((m, b, c));
            }
            if (points.Count == count) return null;
            var mesh = new Mesh { name = source.name + " (Curved)", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            if (normals.Count > 0) mesh.SetNormals(normals);
            if (colors.Count > 0) mesh.SetColors(colors);
            for (var i = 0; i < uvs.Length; i++) if (uvs[i].Count > 0) mesh.SetUVs(i, uvs[i]);
            mesh.SetTriangles(done, 0);
            mesh.RecalculateBounds();
            return mesh;

            float Length(int i, int k) => Vector3.Scale(points[i] - points[k], scale).magnitude;
        }
    }
}

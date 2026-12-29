using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Rail;
using APC.Site;
using APC.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 전체 맵 지도 바탕 (2026-12-28 사용자): 연 땅 · 분류기 · 적재함 · 레일 · 역 · 문 · 방 · 건물을 `RenderTexture` 한 장에 굽는다.
    /// 땅 · 배치 · 레일 · 카메라 방향이 바뀐 때만 다시 굽고(같은 장에 덮어씀), 기본 · 확대 지도가 같은 장을 쓴다. 움직이는 표시는 <see cref="MiniMapMarks"/>.
    /// 화면과 같은 방향으로 돌아가 있다. 건물 = 실제 모습 그림(`MiniMapIconBaker`가 굽는다).
    /// </summary>
    public sealed class MiniMap : MonoBehaviour
    {
        const float Interval = 0.2f;
        /// <summary>지도 한 변 (지도 단위). 화면에서는 부모 배율로 키운다 — 선 · 점도 같은 비율로 굵어진다.</summary>
        public const float Side = 360f;
        const float Pad = 26f; // 지도 단위
        const int Pixels = 1024; // 확대 지도(880px)보다 크게
        static readonly Color32 Sea = new(190, 229, 236, 255), LandEdge = new(143, 182, 248, 255), Land = new(221, 233, 166, 255),
            Room = new(239, 227, 255, 255), SorterEdge = new(255, 209, 92, 255), SorterZone = new(255, 240, 189, 255), ShelfEdge = new(213, 154, 120, 255), ShelfZone = new(247, 223, 200, 255),
            Inbound = new(244, 154, 74, 255), Outbound = new(91, 134, 214, 255), Track = new(181, 152, 124, 255), Station = new(132, 172, 240, 255),
            White = new(255, 255, 255, 255);

        /// <summary>건물 (`PlacedObject.Id`) → 그림 칸 · 그림 크기(m, 알아보기 쉽게 실제보다 크게 `임시`) · 땅과 같이 작아지나(많이 놓는 것). 성은 단계마다 다음 칸.</summary>
        public static readonly Dictionary<string, (int Cell, float Size, bool Small)> Icons = new()
        {
            [CenterMap.Castle] = (1, 15f, false), [CenterMap.Sorter] = (4, 16f, false),
            [CenterMap.Train] = (7, 13f, false), [CenterMap.Rest] = (8, 13f, false), [CenterMap.Training] = (9, 13f, false), [CenterMap.Workshop] = (10, 13f, false),
            ["ShelfBrown"] = (11, 7.5f, true), ["ShelfGreen"] = (12, 7.5f, true), ["ShelfBlue"] = (13, 7.5f, true), ["ShelfPurple"] = (14, 7.5f, true),
            [Desk] = (15, 8f, false),
            [CenterMap.Storage] = (16, 14f, false), [CenterMap.Office] = (17, 13f, false), [CenterMap.Wrap] = (18, 13f, false),
            [CenterMap.Cafe] = (19, 8f, true), [CenterMap.Playground] = (20, 8f, true), [CenterMap.Workbench] = (21, 6f, true), [CenterMap.Crane] = (22, 8f, true),
            [CenterMap.WrapRack] = (23, 6f, true), [CenterMap.Gym] = (24, 8f, true), [CenterMap.Counsel] = (25, 8f, true),
        };
        public const int Grid = 6; // 그림 한 장의 가로 · 세로 칸 수
        public const int CastleLooks = 3; // 센터 확장 건물 모습 수 (모델이 3단계뿐)
        const string Desk = "BossComputer";

        static readonly Vector2[] quad = new Vector2[4];
        static readonly List<(Vector2 at, string id)> marks = new();
        static readonly System.Comparison<(Vector2 at, string id)> BackFirst = (a, b) => b.at.y.CompareTo(a.at.y);
        readonly Vector2[] line = new Vector2[2];
        float next;
        Vector3 center; // 연 땅 가운데
        float scale;    // m → 지도 단위
        float sin, cos;
        int seen, baked; // 방금 본 상태 · 구운 상태
        RenderTexture target;
        Material material;
        Mesh mesh;
        [SerializeField, Tooltip("건물 그림 한 장 (Resources/MiniMapIcons)")] Texture icons;

        [Inject] SiteGrid grid;
        [Inject] CameraRig rig;
        [Inject] GameManager gameManager;
        [Inject] SiteExpansion siteExpansion;
        [Inject] Warehouse warehouse;
        [Inject] RailTrack track;
        [Inject] Registry<PlacedObject> placedObjects;
        [Inject] Registry<LandmarkSorter> sorters;
        [Inject] Registry<RailStation> stations;
        [Inject] Registry<SharedStorage> piles;
        [Inject] Registry<InboundBay> inboundBays;
        [Inject] Registry<OutboundBay> outboundBays;

        /// <summary>지도를 보여 줄 때인가 (걷는 중 · 땅이 있음).</summary>
        public bool Visible => grid != null && rig != null && grid.OpenedCells.Count > 0 && gameManager.State.CurrentValue == GameState.Playing;

        /// <summary>구운 바탕 (아직 안 구웠으면 null).</summary>
        public Texture Texture => target;
        /// <summary>구울 때마다 1씩 는다 — 이름표 자리를 다시 잡을 때.</summary>
        public int Version { get; private set; }
        /// <summary>거의 찬 곳이 있는가 (지도 버튼 느낌표).</summary>
        public bool AnyNearFull { get; private set; }

        void OnDestroy()
        {
            if (target != null) target.Release();
            Destroy(target);
            Destroy(material);
            Destroy(mesh);
        }

        void Update()
        {
            if (Time.unscaledTime < next || !Visible) return;
            next = Time.unscaledTime + Interval;

            AnyNearFull = false;
            foreach (var pile in piles) AnyNearFull |= NearFull(pile);

            var state = State();
            if (state != seen) // 카메라가 도는 중 · 놓는 중에는 기다렸다가 멈춘 뒤 한 번만
            {
                seen = state;
                if (target != null) return;
            }
            if (target != null && target.IsCreated() && state == baked) return; // 앱이 뒤로 갔다 오면 내용이 사라질 수 있다
            baked = state;
            Bake();
        }

        /// <summary>바탕에 그리는 것의 지금 상태. 이것이 바뀌면 다시 굽는다.</summary>
        int State()
        {
            var hash = new System.HashCode();
            hash.Add(rig.Yaw);
            hash.Add(grid.OpenedCells.Count);
            hash.Add(siteExpansion != null ? siteExpansion.Stage.CurrentValue : 0);
            hash.Add(track != null ? track.Loop : null);
            for (var i = 0; i < grid.Entries.Count; i++) hash.Add(grid.Entries[i].instance != null ? (int)grid.Entries[i].instance.Kind : -1);
            foreach (var placed in placedObjects) hash.Add((placed.Id, placed.transform.position));
            foreach (var sorter in sorters) hash.Add(sorter.transform.position);
            if (warehouse != null) foreach (var shelf in warehouse.Shelves) hash.Add(shelf.transform.position);
            foreach (var station in stations) hash.Add(station.transform.position);
            foreach (var bay in inboundBays) hash.Add(bay.transform.position);
            foreach (var bay in outboundBays) hash.Add(bay.transform.position);
            return hash.ToHashCode();
        }

        void Bake()
        {
            if (target == null)
            {
                target = new RenderTexture(Pixels, Pixels, 0) { name = "MiniMap", useMipMap = true }; // 밉맵: 기본 지도는 4분의 1 크기라 줄여도 깔끔하게
                mesh = new Mesh { name = "MiniMap" };
                material = new Material(Graphic.defaultGraphicMaterial) { mainTexture = icons };
            }
            using (var vh = new VertexHelper())
            {
                Draw(vh);
                vh.FillMesh(mesh);
            }
            var colors = mesh.colors; // 정점 색을 선형으로 — Canvas가 해 주던 일
            for (var i = 0; i < colors.Length; i++) colors[i] = colors[i].linear;
            mesh.colors = colors;
            Color clear = Sea;
            clear.a = 0f; // 빈 곳은 투명 — 바다색 · 테두리는 뒤의 틀
            var commands = new CommandBuffer { name = "MiniMap" };
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(false, true, clear.linear);
            commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-Side * 0.5f, Side * 0.5f, -Side * 0.5f, Side * 0.5f, -1f, 1f));
            commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
            Graphics.ExecuteCommandBuffer(commands);
            commands.Release();
            Version++;
        }

        void Draw(VertexHelper vh)
        {
            var half = grid.CellSize * 0.5f;
            Vector3 min = Vector3.one * float.MaxValue, max = -min;
            foreach (var cell in grid.OpenedCells)
            {
                min = Vector3.Min(min, grid.CellCenter(cell));
                max = Vector3.Max(max, grid.CellCenter(cell));
            }
            center = (min + max) * 0.5f;
            var yaw = rig.Yaw * Mathf.Deg2Rad;
            (sin, cos) = (Mathf.Sin(yaw), Mathf.Cos(yaw));
            var size = max - min + new Vector3(half, 0f, half) * 2f;
            var reach = Mathf.Max(Mathf.Abs(size.x * cos) + Mathf.Abs(size.z * sin), Mathf.Abs(size.x * sin) + Mathf.Abs(size.z * cos));
            scale = (Side - Pad * 2f) / reach;

            foreach (var cell in grid.OpenedCells) Floor(vh, grid.CellCenter(cell), half, half, 7f, White);
            foreach (var cell in grid.OpenedCells) Floor(vh, grid.CellCenter(cell), half, half, 5f, LandEdge);
            foreach (var cell in grid.OpenedCells) Floor(vh, grid.CellCenter(cell), half, half, 0f, Land);

            marks.Clear();
            foreach (var placed in placedObjects) if (placed.Id != Desk && Icons.ContainsKey(placed.Id)) marks.Add((Point(placed.transform.position), placed.Id));
            foreach (var sorter in sorters) Floor(vh, sorter.transform.position, half, half, 2f, SorterEdge);
            foreach (var sorter in sorters) Floor(vh, sorter.transform.position, half, half, 0f, SorterZone);
            if (warehouse != null)
            {
                foreach (var shelf in warehouse.Shelves) Floor(vh, shelf.transform.position, 4f, 2f, 2f, ShelfEdge); // 선반 한 자리 (작업 자리까지)
                foreach (var shelf in warehouse.Shelves) Floor(vh, shelf.transform.position, 4f, 2f, 0f, ShelfZone);
            }
            foreach (var entry in grid.Entries)
            {
                if (entry.instance == null || entry.instance.Kind == SiteModule.ModuleKind.Empty) continue;
                Floor(vh, entry.instance.transform.position, half, half, 5f, LandEdge);
                Floor(vh, entry.instance.transform.position, half, half, 0f, Room);
                marks.Add((Point(entry.instance.transform.position), Desk));
            }
            if (track != null && track.Loop is { } loop)
            {
                const float step = 2f;
                loop.Sample(0f, out var from, out _);
                for (var at = step; at < loop.Length + step; at += step)
                {
                    loop.Sample(at, out var to, out _);
                    Line(vh, from, to, 5f, Track);
                    from = to;
                }
            }
            min -= new Vector3(half, 0f, half);
            max += new Vector3(half, 0f, half);
            foreach (var bay in inboundBays) Gate(vh, bay.transform.position, bay.ParkPoint.forward, min, max, true);
            foreach (var bay in outboundBays) Gate(vh, bay.transform.position, bay.ParkPoint.forward, min, max, false);
            marks.Sort(BackFirst);
            foreach (var (at, id) in marks) Picture(vh, at, id);
            foreach (var station in stations) UIMesh.Ellipse(vh, Point(station.transform.position), 7f, 7f, Station, 12);
        }

        public bool NearFull(SharedStorage pile) => pile.Capacity > 0 && pile.Stored >= pile.Capacity * gameManager.Database.Logistics.OverflowWarnRatio;

        const float Cluster = 30f; // m — 떨어진 두 번째 보관 구역은 이름표 자리에 섞지 않게

        /// <summary>이름이 `id`로 시작하는 건물 무리의 가운데 (지도 안 자리). 아직 없으면 false.</summary>
        public bool TryFind(string id, out Vector2 at)
        {
            at = default;
            if (Version == 0) return false; // 아직 안 구움
            Vector3 first = default, sum = default;
            var count = 0;
            foreach (var placed in placedObjects)
            {
                if (!placed.Id.StartsWith(id, System.StringComparison.Ordinal)) continue;
                var position = placed.transform.position;
                if (count == 0) first = position;
                else if ((position - first).sqrMagnitude > Cluster * Cluster) continue;
                sum += position;
                count++;
            }
            if (count == 0) return false;
            at = Point(sum / count);
            return true;
        }

        /// <summary>월드 자리 → 지도 단위 (가운데 = 0). 구운 때의 방향 · 크기를 쓴다.</summary>
        public Vector2 Point(Vector3 world)
        {
            var d = world - center;
            return new Vector2(d.x * cos - d.z * sin, d.x * sin + d.z * cos) * scale;
        }

        /// <summary>바닥 네모. edge = 바깥으로 넓히는 px (테두리용).</summary>
        void Floor(VertexHelper vh, Vector3 at, float x, float z, float edge, Color32 c)
        {
            Quad(at, x, z);
            UIMesh.ConvexExpanded(vh, quad, 4, edge, c);
        }

        /// <summary>벽에 붙은 문 화살표: 하차 = 주황 · 안으로, 상차 = 파랑 · 밖으로.</summary>
        void Gate(VertexHelper vh, Vector3 at, Vector3 outward, Vector3 min, Vector3 max, bool inbound)
        {
            if (Mathf.Abs(outward.x) > Mathf.Abs(outward.z)) at.x = outward.x > 0f ? max.x : min.x;
            else at.z = outward.z > 0f ? max.z : min.z;
            var p = Point(at);
            var dir = (Point(at + outward) - p).normalized * (inbound ? -1f : 1f);
            var side = new Vector2(-dir.y, dir.x);
            var size = Mathf.Clamp(scale * 2.2f, 5f, 11f);
            Segment(vh, p - dir * size * 0.4f, p + dir * size * 0.4f, size * 2.4f, White);
            Segment(vh, p - dir * size * 0.4f, p + dir * size * 0.4f, size * 1.9f, inbound ? Inbound : Outbound);
            var tip = p + dir * size * 0.8f;
            Segment(vh, p - dir * size * 0.7f, tip, size * 0.35f, White);
            Segment(vh, tip, tip - (dir + side) * size * 0.5f, size * 0.35f, White);
            Segment(vh, tip, tip - (dir - side) * size * 0.5f, size * 0.35f, White);
        }

        /// <summary>건물 그림. 적재함 · 하위 건물은 다닥다닥 붙어 있어 땅과 같이 줄고, 나머지는 너무 작아지지 않게.</summary>
        void Picture(VertexHelper vh, Vector2 at, string id)
        {
            var (cell, metres, small) = Icons[id];
            if (id == CenterMap.Castle && siteExpansion != null) cell += Mathf.Clamp(siteExpansion.Stage.CurrentValue, 1, CastleLooks) - 1;
            var size = metres * scale;
            if (!small) size = Mathf.Max(size, 36f);
            var from = at + new Vector2(-0.5f, -0.35f) * size; // 바닥이 제자리에 오게 조금 위로
            var uv = new Vector2(cell % Grid, cell / Grid) / Grid;
            var start = vh.currentVertCount;
            for (var i = 0; i < 4; i++)
            {
                var corner = new Vector2(i is 1 or 2 ? 1f : 0f, i >= 2 ? 1f : 0f);
                vh.AddVert(from + corner * size, White, uv + corner / Grid);
            }
            vh.AddTriangle(start, start + 2, start + 1);
            vh.AddTriangle(start, start + 3, start + 2);
        }

        void Quad(Vector3 at, float x, float z)
        {
            quad[0] = Point(at + new Vector3(-x, 0f, -z));
            quad[1] = Point(at + new Vector3(x, 0f, -z));
            quad[2] = Point(at + new Vector3(x, 0f, z));
            quad[3] = Point(at + new Vector3(-x, 0f, z));
        }

        void Line(VertexHelper vh, Vector3 a, Vector3 b, float width, Color32 c) => Segment(vh, Point(a), Point(b), width, c);

        void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 c)
        {
            (line[0], line[1]) = (a, b);
            UIMesh.Stroke(vh, line, 2, width, c);
        }
    }
}

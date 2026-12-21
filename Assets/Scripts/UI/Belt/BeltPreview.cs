using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using UnityEngine;
using static APC.UI.BeltGeometry;

namespace APC.UI
{
    /// <summary>미리보기 색 (씬 값은 BeltPlacer 인스펙터).</summary>
    readonly struct BeltColors
    {
        public readonly Color Grid, Blocked, Start, End, Preview, NoMoney;

        public BeltColors(Color grid, Color blocked, Color start, Color end, Color preview, Color noMoney)
        {
            Grid = grid;
            Blocked = blocked;
            Start = start;
            End = end;
            Preview = preview;
            NoMoney = noMoney;
        }
    }

    /// <summary>
    /// 벨트 설치 화면의 바닥 그림 (R6-2, 옛 BeltPlacer 메시 부분). 설치 화면을 열 때 만들고 닫을 때 없앤다.
    /// 격자 = 열린 모듈 칸 옅게 · 시설 · 깔린 벨트 · 존 자리 붉게 (판정과 같은 사각형). 미리보기 = 존 · 붙는 자리 · 그리던 줄 · 출구 · 입구 화살표 · 철거 묶음.
    /// </summary>
    sealed class BeltPreview : System.IDisposable
    {
        readonly BeltSiteMap map;
        readonly Registry<SharedStorage> storages;
        readonly Registry<ConveyorBelt> belts;
        readonly BeltColors color;
        readonly float beltWidth;
        readonly GameObject root;
        readonly Material material;
        readonly Mesh previewMesh;
        Mesh gridMesh;
        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();

        public BeltPreview(BeltSiteMap map, Registry<SharedStorage> storages, Registry<ConveyorBelt> belts, Data.LogisticsConfig config, BeltColors color)
        {
            this.map = map;
            this.storages = storages;
            this.belts = belts;
            this.color = color;
            beltWidth = config.BeltWidth;
            root = new GameObject("BeltPlacer");
            material = new Material(config.BeltOverlayMaterial);
            BuildGrid();
            var preview = NewMeshObject("Preview");
            previewMesh = preview.mesh = new Mesh();
            previewMesh.MarkDynamic();
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            if (material != null) Object.Destroy(material);
            if (previewMesh != null) Object.Destroy(previewMesh);
            if (gridMesh != null) Object.Destroy(gridMesh);
            gridMesh = null;
        }

        MeshFilter NewMeshObject(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.AddComponent<MeshFilter>();
        }

        /// <summary>열린 모듈 칸은 옅게, 시설 · 깔린 벨트 · 존 자리는 붉게 (판정과 같은 사각형).</summary>
        public void BuildGrid()
        {
            Begin();
            foreach (var open in map.OpenRects)
            {
                AddRect(new Vector3(open.center.x, 0f, open.center.y), open.size * 0.98f, OverlayHeight, color.Grid);
            }
            foreach (var rect in map.FacilityRects)
            {
                if (map.IsOpen(rect.center)) AddRect(new Vector3(rect.center.x, 0f, rect.center.y), rect.size, OverlayHeight * 1.5f, color.Blocked);
            }
            foreach (var zone in map.Zones) AddRect(Center(zone.WorldRect), zone.WorldRect.size, OverlayHeight * 1.5f, color.Blocked);
            if (gridMesh == null)
            {
                gridMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                NewMeshObject("Grid").mesh = gridMesh;
            }
            Apply(gridMesh);
        }

        /// <summary>매 프레임: 그리던 줄 · 고른 존 · 화살표. drawMode = 벨트 모드(게이트 · 철거 아님), removal = 철거 확인 중인 묶음(없으면 null).</summary>
        public void Redraw(BeltDraft draft, bool drawMode, bool affordable, List<ConveyorBelt> removal)
        {
            Begin();
            var zone = draft.StartZone != null ? draft.StartZone : draft.HoverZone;
            if (zone != null) AddRect(Center(zone.WorldRect), zone.WorldRect.size, PathHeight * 0.5f, color.Start);
            if (draft.EndZone != null) AddRect(Center(draft.EndZone.WorldRect), draft.EndZone.WorldRect.size, PathHeight * 0.5f, draft.End != null ? color.End : color.NoMoney);
            var tapSize = Vector2.one * (beltWidth * 1.2f);
            var startPoint = draft.StartTap ?? draft.HoverTap;
            if (startPoint is { } st) AddRect(st.Point, tapSize, PathHeight * 1.2f, color.Start);
            if (draft.EndTap is { } et) AddRect(et.Point, tapSize, PathHeight * 1.2f, color.End);
            if (draft.Started && !draft.Done && draft.Points.Count > 1) AddRect(draft.Drawing ? draft.Path[^1] : draft.Points[^1], tapSize * 1.25f, PathHeight * 1.2f, color.Start); // 잡고 이어 끌 끝 (M50-11)
            if (drawMode) AddEntryArrows(); // 분류 작업대 입구
            if (!draft.Started && drawMode) AddExitArrows(draft.HoverExit); // 하차 팔레트 출구 (M54-4)

            var pathColor = !affordable ? color.NoMoney : draft.Ending ? color.End : color.Preview;
            var path = draft.Path;
            for (var i = 1; i < path.Count; i++) AddSegment(path[i - 1], path[i], pathColor);
            if (removal != null)
            {
                foreach (var belt in removal)
                {
                    if (belt == null) continue;
                    var line = belt.Points;
                    for (var i = 1; i < line.Count; i++) AddSegment(line[i - 1], line[i], color.NoMoney);
                }
            }
            Apply(previewMesh);
        }

        /// <summary>분류 작업대 임시 보관함으로 들어가는 화살표 — 작업대 아닌 세 면에 하나씩 (2026-12-16 사용자). 벨트를 더 못 받으면 안 그림.</summary>
        void AddEntryArrows()
        {
            foreach (var storage in storages)
            {
                if (storage.Bench == null || !storage.isActiveAndEnabled || !ConveyorBelt.CanTakeBelt(belts, storage)) continue;
                var zone = storage.GetComponentInChildren<StorageZone>();
                if (zone == null) continue;
                var rect = BeltSiteMap.EndRect(zone, out var closed);
                var c = new Vector3(rect.center.x, 0f, rect.center.y);
                foreach (var d in Directions)
                {
                    if (d == closed) continue;
                    var edge = c + d * (rect.width * 0.5f);
                    var side = Vector3.Cross(Vector3.up, d) * 0.35f;
                    var up = Vector3.up * PathHeight;
                    var baseCenter = edge + d * 0.85f + up;
                    var tip = edge + d * 0.15f + up;
                    AddQuad(baseCenter + side, tip, tip, baseCenter - side, color.End);
                }
            }
        }

        /// <summary>출구 화살표 (바깥을 가리키는 삼각형). 고른 것은 끝 색.</summary>
        void AddExitArrows(BeltExit? hoverExit)
        {
            map.CollectExits();
            foreach (var exit in map.Exits)
            {
                var side = Vector3.Cross(Vector3.up, exit.Out) * 0.35f;
                var baseCenter = exit.Edge + exit.Out * 0.15f;
                var tip = exit.Edge + exit.Out * 0.85f + Vector3.up * PathHeight;
                var up = Vector3.up * PathHeight;
                var hovered = hoverExit is { } h && (h.Edge - exit.Edge).sqrMagnitude < 0.0001f;
                AddQuad(baseCenter - side + up, tip, tip, baseCenter + side + up, hovered ? color.End : color.Start); // 위에서 시계 방향 (AddRect와 같게)
            }
        }

        static Vector3 Center(Rect rect) => new(rect.center.x, 0f, rect.center.y);

        void Begin()
        {
            verts.Clear();
            colors.Clear();
            tris.Clear();
        }

        void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
        }

        void AddRect(Vector3 center, Vector2 size, float height, Color c)
        {
            var hx = size.x * 0.5f;
            var hz = size.y * 0.5f;
            AddQuad(center + new Vector3(-hx, height, -hz), center + new Vector3(-hx, height, hz),
                center + new Vector3(hx, height, hz), center + new Vector3(hx, height, -hz), c);
        }

        void AddSegment(Vector3 a, Vector3 b, Color c)
        {
            var dir = (b - a).normalized;
            if (dir == Vector3.zero) return;
            var side = Vector3.Cross(Vector3.up, dir) * (beltWidth * 0.5f);
            a -= dir * (beltWidth * 0.5f); // 꺾이는 곳이 이어지게 끝을 늘림
            b += dir * (beltWidth * 0.5f);
            var up = Vector3.up * PathHeight;
            AddQuad(a - side + up, b - side + up, b + side + up, a + side + up, c);
        }

        /// <summary>위에서 보이게 감긴 사각형 (p0 → p1 → p2 → p3, 위에서 보면 시계 방향).</summary>
        void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color c)
        {
            var i = verts.Count;
            verts.Add(p0);
            verts.Add(p1);
            verts.Add(p2);
            verts.Add(p3);
            for (var n = 0; n < 4; n++) colors.Add(c);
            tris.Add(i);
            tris.Add(i + 1);
            tris.Add(i + 2);
            tris.Add(i);
            tris.Add(i + 2);
            tris.Add(i + 3);
        }
    }
}

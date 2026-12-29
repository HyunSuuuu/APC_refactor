using System.Collections.Generic;
using APC.Data;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>격자 색 (씬 값은 ObjectPlacer 인스펙터).</summary>
    readonly struct ObjectOverlayColors
    {
        public readonly Color Ok, Bad, GridLine, Free, Frame;
        public readonly float WorkAlpha;

        public ObjectOverlayColors(Color ok, Color bad, Color gridLine, Color free, Color frame, float workAlpha)
        {
            Ok = ok;
            Bad = bad;
            GridLine = gridLine;
            Free = free;
            Frame = frame;
            WorkAlpha = workAlpha;
        }
    }

    /// <summary>
    /// 배치 화면 바닥 그림 (R6-3, 옛 ObjectPlacer.Edit 격자 그리기). 배치 화면을 열 때 만들고 닫을 때 없앤다.
    /// 고른 오브젝트 = 그 모듈 0.5m 격자 + 작업 자리(연하게) + 몸체 칸(초록 · 빨강) + 걸린 상대 테두리, [적용]이 막힌 작업 자리는 깜빡임.
    /// </summary>
    sealed class ObjectOverlay : System.IDisposable
    {
        const float OverlayHeight = 0.06f;
        static readonly Color Range = new(1f, 0.85f, 0.25f, 0.95f);

        readonly ObjectRules rules;
        readonly Areas areas;
        readonly ObjectOverlayColors color;
        readonly GameObject root;
        readonly Material material;
        readonly Mesh mesh;
        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();
        readonly List<Rect> zoneRects = new();
        readonly Mesh freeMesh;
        readonly List<Rect> freeCells = new();
        PlacedObject freeFor; // 빈 칸을 잰 때의 고른 것 · 놓인 수 — 바뀌면 다시 잰다
        int freeCount = -1;

        readonly Rect? land; // 열린 땅 전체

        public ObjectOverlay(ObjectRules rules, Areas areas, Rect? land, Material baseMaterial, ObjectOverlayColors color)
        {
            this.land = land;
            this.rules = rules;
            this.areas = areas;
            this.color = color;
            root = new GameObject("ObjectPlacerOverlay");
            material = new Material(baseMaterial);
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            mesh = new Mesh();
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().mesh = mesh;
            if (color.Free.a <= 0f) return;
            var free = new GameObject("FreeCells");
            free.transform.SetParent(root.transform, false);
            var renderer = free.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = -1; // 고른 물건 칸 아래
            freeMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            free.AddComponent<MeshFilter>().mesh = freeMesh;
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            if (material != null) Object.Destroy(material);
            if (mesh != null) Object.Destroy(mesh);
            if (freeMesh != null) Object.Destroy(freeMesh);
        }

        /// <summary>놓을 수 있는 빈 칸을 바닥에 반투명하게 (UI 문서 35).</summary>
        public void DrawFree(PlacedObject selected, int placedCount)
        {
            if (freeMesh == null || freeFor == selected && freeCount == placedCount) return;
            freeFor = selected;
            freeCount = placedCount;
            rules.FreeCells(selected, freeCells);
            verts.Clear();
            colors.Clear();
            tris.Clear();
            foreach (var cell in freeCells) AddRect(cell.center, cell.size - new Vector2(0.1f, 0.1f), color.Free);
            Fill(freeMesh);
        }

        void Fill(Mesh target)
        {
            target.Clear();
            target.SetVertices(verts);
            target.SetColors(colors);
            target.SetTriangles(tris, 0);
        }

        /// <summary>ok · conflict = 고른 것의 판정 (`ObjectEditor.Check`).</summary>
        public void Draw(PlacedObject selected, bool ok, Rect? conflict, List<Rect> blockedRects)
        {
            const float s = ObjectDefinition.Cell;
            if (mesh == null) return;
            verts.Clear();
            colors.Clear();
            tris.Clear();
            if (selected != null && selected.gameObject.activeInHierarchy)
            {
                var t = selected.transform;
                var module = areas.At(t.position);
                if (module != null)
                {
                    var m = module.Bounds;
                    for (var x = 0; x <= Mathf.RoundToInt(m.width / s); x++) AddRect(new Vector2(m.xMin + x * s, m.center.y), new Vector2(0.04f, m.height), color.GridLine);
                    for (var z = 0; z <= Mathf.RoundToInt(m.height / s); z++) AddRect(new Vector2(m.center.x, m.yMin + z * s), new Vector2(m.width, 0.04f), color.GridLine);
                }
                var c = ok ? color.Ok : color.Bad;
                var work = new Color(c.r, c.g, c.b, c.a * color.WorkAlpha);
                // 작업 자리 = 실제 상호작용 존 (연하게, 칸 수 아님) → 그 위에 몸체 칸
                PlacedObject.ZoneRects(t, t.position, t.eulerAngles.y, zoneRects);
                foreach (var zoneRect in zoneRects) AddRect(zoneRect.center, zoneRect.size - new Vector2(0.08f, 0.08f), work);
                var body = rules.BodyOf(selected);
                for (var x = 0; x < Mathf.RoundToInt(body.width / s); x++)
                {
                    for (var z = 0; z < Mathf.RoundToInt(body.height / s); z++) AddRect(new Vector2(body.xMin + (x + 0.5f) * s, body.yMin + (z + 0.5f) * s), new Vector2(s - 0.08f, s - 0.08f), c);
                }
                if (color.Frame.a > 0f) AddFrame(body, color.Frame, 0.3f); // 고른 물건 강조 (UI 문서 36)
                rules.Ranges(selected, land, zoneRects);
                foreach (var range in zoneRects) AddFrame(range, Range); // 주요 건물 범위 (N1-3)
                if (!ok && conflict is { } hit) AddFrame(hit, Blink(color.Bad)); // 걸린 상대
            }
            // [적용]이 막힌 이유 = 알바가 못 가게 된 작업 자리 (ObjectEdits)
            foreach (var rect in blockedRects)
            {
                var blink = Blink(color.Bad);
                AddRect(rect.center, rect.size, new Color(blink.r, blink.g, blink.b, blink.a * 0.5f));
                AddFrame(rect, blink);
            }
            Fill(mesh);
        }

        /// <summary>사각형 테두리 (w = 두께, m).</summary>
        void AddFrame(Rect rect, Color c, float w = 0.15f)
        {
            AddRect(new Vector2(rect.center.x, rect.yMin), new Vector2(rect.width + w, w), c);
            AddRect(new Vector2(rect.center.x, rect.yMax), new Vector2(rect.width + w, w), c);
            AddRect(new Vector2(rect.xMin, rect.center.y), new Vector2(w, rect.height + w), c);
            AddRect(new Vector2(rect.xMax, rect.center.y), new Vector2(w, rect.height + w), c);
        }

        /// <summary>깜빡임 (0.35~1 배 알파, 초당 2번).</summary>
        static Color Blink(Color c) => new(c.r, c.g, c.b, Mathf.Lerp(0.35f, 1f, Mathf.PingPong(Time.unscaledTime * 4f, 1f)));

        void AddRect(Vector2 center, Vector2 size, Color c)
        {
            var hx = size.x * 0.5f;
            var hz = size.y * 0.5f;
            var i = verts.Count;
            verts.Add(new Vector3(center.x - hx, OverlayHeight, center.y - hz));
            verts.Add(new Vector3(center.x - hx, OverlayHeight, center.y + hz));
            verts.Add(new Vector3(center.x + hx, OverlayHeight, center.y + hz));
            verts.Add(new Vector3(center.x + hx, OverlayHeight, center.y - hz));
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

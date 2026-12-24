using APC.Cameras;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Rail;
using APC.Site;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using APC.Visuals;

namespace APC.UI
{
    /// <summary>
    /// 전체 맵 미니맵 (HUD 왼쪽 위, 2026-12-22 사용자): 연 땅 · 분류기 · 적재함 · 레일 · 역 · 기차 · 거의 찬 곳(빨강) · 지금 보는 곳 · 내 위치.
    /// 화면과 같은 방향으로 돌아가 있다. 그래픽 하나에 다 그리고 0.2초마다 다시 만든다.
    /// R14: 전체 맵 씬 스코프(`App.FullMapLifetimeScope`)가 빌드 뒤에 만들고 주입한다 (원본은 `FullMap.Start`가 만들고 정적 Instance · 목록을 읽음).
    /// </summary>
    public sealed class MiniMap : MaskableGraphic
    {
        const float Interval = 0.2f;
        const float Pad = 14f; // px
        static readonly Color32 Back = new(61, 42, 25, 235), Land = new(240, 226, 196, 255), Building = new(196, 160, 112, 255), Track = new(120, 84, 56, 255),
            Station = new(60, 130, 210, 255), Engine = new(225, 70, 55, 255), Cars = new(245, 180, 50, 255), Full = new(235, 50, 40, 255), Me = new(40, 170, 90, 255),
            White = new(255, 255, 255, 255), View = new(255, 255, 255, 60);

        static readonly Vector2[] quad = new Vector2[4];
        readonly Vector2[] line = new Vector2[2];
        float next;
        Vector3 center; // 연 땅 가운데
        float scale;    // m → px
        float sin, cos;

        [Inject] SiteGrid grid;
        [Inject] CameraRig rig;
        [Inject] GameManager gameManager;
        [Inject] Warehouse warehouse;
        [Inject] RailTrack track;
        [Inject] TrainService trains;
        [Inject] Registry<LandmarkSorter> sorters;
        [Inject] Registry<RailStation> stations;
        [Inject] Registry<SharedStorage> piles;
        [Inject] Registry<CashCollector> collectors;

        /// <summary>HUD 왼쪽 위, 레벨 · 돈 아래에 만든다 (팝업보다 뒤).</summary>
        public static void Create(IObjectResolver resolver)
        {
            var level = FindFirstObjectByType<LevelView>(FindObjectsInactive.Include);
            if (level == null) return;
            var after = level.transform;
            while (after.parent.parent != null) after = after.parent;
            var map = new GameObject("MiniMap", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<MiniMap>();
            map.raycastTarget = false;
            var rt = map.rectTransform;
            rt.SetParent(after.parent, false);
            rt.SetSiblingIndex(after.GetSiblingIndex() + 1);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(40f, -290f);
            rt.sizeDelta = new Vector2(360f, 360f);
            resolver.Inject(map);
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Application.isPlaying || grid == null || rig == null || grid.OpenedCells.Count == 0 || gameManager.State.CurrentValue != GameState.Playing) return;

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
            var rect = rectTransform.rect;
            scale = (rect.width - Pad * 2f) / reach;

            UIMesh.RoundRect(vh, rect, 28f, Back);
            foreach (var cell in grid.OpenedCells) Box(vh, grid.CellCenter(cell), half, half, Land);
            foreach (var entry in grid.Entries)
                if (entry.instance != null && entry.instance.Kind != SiteModule.ModuleKind.Empty) Box(vh, entry.instance.transform.position, half * 0.85f, half * 0.85f, Building);

            foreach (var sorter in sorters) Box(vh, sorter.transform.position, half * 0.85f, half * 0.85f, Building);
            if (warehouse != null) foreach (var shelf in warehouse.Shelves) Box(vh, shelf.transform.position, 1.5f, 1.5f, Building);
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
                if (trains != null)
                    foreach (var (head, length) in trains.Trains)
                    {
                        loop.Sample(head, out from, out _);
                        for (var back = step; back < length; back += step)
                        {
                            loop.Sample(head - back, out var to, out _);
                            Line(vh, from, to, 11f, back <= step ? Engine : Cars);
                            from = to;
                        }
                    }
            }
            foreach (var station in stations) UIMesh.Ellipse(vh, Point(station.transform.position), 6f, 6f, Station, 12);
            var warn = gameManager.Database.Logistics.OverflowWarnRatio;
            foreach (var pile in piles) if (pile.Capacity > 0 && pile.Stored >= pile.Capacity * warn) UIMesh.Ellipse(vh, Point(pile.transform.position), 7f, 7f, Full, 12);

            // 지금 보는 곳
            for (var i = 0; i < 4; i++)
            {
                if (!rig.ScreenToGround(new Vector2(i is 1 or 2 ? Screen.width : 0f, i >= 2 ? Screen.height : 0f), out var ground)) break;
                var p = Point(ground);
                quad[i] = new Vector2(Mathf.Clamp(p.x, rect.xMin + 6f, rect.xMax - 6f), Mathf.Clamp(p.y, rect.yMin + 6f, rect.yMax - 6f));
                if (i < 3) continue;
                UIMesh.Fan(vh, (quad[0] + quad[2]) * 0.5f, quad, 4, View);
                for (var k = 0; k < 4; k++) Segment(vh, quad[k], quad[(k + 1) % 4], 3f, White);
            }
            if (collectors.Count > 0) // 내 캐릭터
            {
                var me = Point(collectors[0].transform.position);
                UIMesh.Ellipse(vh, me, 11f, 11f, White, 16);
                UIMesh.Ellipse(vh, me, 8f, 8f, Me, 16);
            }
        }

        Vector2 Point(Vector3 world)
        {
            var d = world - center;
            return rectTransform.rect.center + new Vector2(d.x * cos - d.z * sin, d.x * sin + d.z * cos) * scale;
        }

        void Box(VertexHelper vh, Vector3 at, float x, float z, Color32 c)
        {
            quad[0] = Point(at + new Vector3(-x, 0f, -z));
            quad[1] = Point(at + new Vector3(x, 0f, -z));
            quad[2] = Point(at + new Vector3(x, 0f, z));
            quad[3] = Point(at + new Vector3(-x, 0f, z));
            UIMesh.Fan(vh, (quad[0] + quad[2]) * 0.5f, quad, 4, c);
        }

        void Line(VertexHelper vh, Vector3 a, Vector3 b, float width, Color32 c) => Segment(vh, Point(a), Point(b), width, c);

        void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 c)
        {
            (line[0], line[1]) = (a, b);
            UIMesh.Stroke(vh, line, 2, width, c);
        }
    }
}

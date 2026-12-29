using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Rail;
using APC.Site;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 전체 맵 미니맵 (HUD 왼쪽 위, 2026-12-22 사용자): 연 땅 · 분류기 · 적재함 · 레일 · 역 · 기차 · 거의 찬 곳(빨강) · 지금 보는 곳 · 내 위치.
    /// 화면과 같은 방향으로 돌아가 있다. 그래픽 하나에 다 그리고 0.2초마다 다시 만든다. `FullMap`이 만든다.
    /// 평소엔 [지도] 버튼으로 접혀 있고, 누르면 펼쳐지고(건물 = 실제 모습 그림, `MiniMapIconBaker`가 굽는다) 다시 누르면 접힌다 (2026-12-24). 크림색 카드 + 파스텔색.
    /// </summary>
    public sealed class MiniMap : MaskableGraphic, IPointerClickHandler
    {
        const float Interval = 0.2f;
        const float Folded = 132f, Opened = 720f; // 한 변 px `임시`
        const float Drawn = 360f; // 선 · 점 굵기를 맞춘 크기 — 지도를 키우면 같은 비율로 굵어진다
        const float Pad = 26f; // `Drawn` 크기일 때 px
        static readonly Color32 Shade = new(107, 77, 56, 51), Back = new(255, 250, 232, 255), Sea = new(190, 229, 236, 255), LandEdge = new(143, 182, 248, 255), Land = new(221, 233, 166, 255),
            Room = new(239, 227, 255, 255), SorterEdge = new(255, 209, 92, 255), SorterZone = new(255, 240, 189, 255), ShelfEdge = new(213, 154, 120, 255), ShelfZone = new(247, 223, 200, 255),
            Inbound = new(244, 154, 74, 255), Outbound = new(91, 134, 214, 255), Track = new(181, 152, 124, 255), Station = new(132, 172, 240, 255), Engine = new(248, 128, 138, 255), Cars = new(255, 217, 97, 255),
            Full = new(238, 74, 74, 255), Me = new(64, 188, 126, 255), White = new(255, 255, 255, 255), Ink = new(115, 84, 61, 255),
            Mint = new(205, 239, 219, 255), Paper = new(255, 247, 227, 255), Pin = new(238, 95, 92, 255);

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
        float scale;    // m → px
        float sin, cos;
        float zoom; // 지금 크기 / `Drawn` — 접고 펼치는 동안 선 · 점 굵기도 같이 바뀐다
        bool opened;
        Texture icons;
        RectTransform card; // 레벨 칸 — 바로 아래에 왼쪽을 맞춘다
        TMP_Text label; // 접었을 때 '지도'

        bool Detail => rectTransform.rect.width > Opened * 0.4f; // 펼치면 지도, 접으면 버튼

        /// <summary>건물 그림 한 장. 단색 도형은 왼쪽 아래 흰 자리(uv 0, 0)를 쓴다 — 한 드로우콜.</summary>
        public override Texture mainTexture => icons != null ? icons : base.mainTexture;

        [Inject] SiteGrid grid;
        [Inject] CameraRig rig;
        [Inject] GameManager gameManager;
        [Inject] SiteExpansion siteExpansion;
        [Inject] Warehouse warehouse;
        [Inject] RailTrack track;
        [Inject] TrainService trains;
        [Inject] Registry<PlacedObject> placedObjects;
        [Inject] Registry<LandmarkSorter> sorters;
        [Inject] Registry<RailStation> stations;
        [Inject] Registry<SharedStorage> piles;
        [Inject] Registry<InboundBay> inboundBays;
        [Inject] Registry<OutboundBay> outboundBays;
        [Inject] Registry<CashCollector> collectors;

        /// <summary>HUD 왼쪽 위, 레벨 · 돈 아래에 만든다 (팝업보다 뒤). R14: 전체 맵 씬 스코프가 빌드 뒤에 부르고 주입한다 (원본은 `FullMap.Start`가 만들고 정적 Instance · 목록을 읽음).</summary>
        public static void Create(IObjectResolver resolver)
        {
            var level = FindFirstObjectByType<LevelView>(FindObjectsInactive.Include);
            if (level == null) return;
            var after = level.transform;
            while (after.parent.parent != null) after = after.parent;
            var map = new GameObject("MiniMap", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<MiniMap>();
            map.icons = Resources.Load<Texture>("MiniMapIcons");
            var rt = map.rectTransform;
            rt.SetParent(after.parent, false);
            rt.SetSiblingIndex(after.GetSiblingIndex() + 1);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            map.card = (RectTransform)after;
            rt.sizeDelta = new Vector2(Folded, Folded);

            var source = level.GetComponentInChildren<TMP_Text>(true);
            map.label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            map.label.rectTransform.SetParent(rt, false);
            map.label.rectTransform.anchorMin = new Vector2(0f, 0.1f);
            map.label.rectTransform.anchorMax = new Vector2(0.9f, 0.32f); // 오른쪽 아래 + 자리를 비킨다
            map.label.rectTransform.sizeDelta = Vector2.zero;
            map.label.font = source.font;
            map.label.fontSharedMaterial = source.fontSharedMaterial;
            map.label.text = "지도";
            map.label.fontSize = 24f;
            map.label.alignment = TextAlignmentOptions.Center;
            map.label.textWrappingMode = TextWrappingModes.NoWrap;
            map.label.color = Ink;
            map.label.raycastTarget = false;
            resolver.Inject(map);
        }

        bool Visible => grid != null && rig != null && grid.OpenedCells.Count > 0 && gameManager.State.CurrentValue == GameState.Playing;

        public void OnPointerClick(PointerEventData eventData)
        {
            opened = !opened;
            var room = ((RectTransform)rectTransform.parent).rect.height + rectTransform.anchoredPosition.y - 40f; // 긴 폰을 가로로 들면 아래가 모자란다
            rectTransform.DOKill();
            rectTransform.DOSizeDelta(Vector2.one * (opened ? Mathf.Min(Opened, room) : Folded), 0.32f).SetEase(Ease.OutBack, 1.4f).SetUpdate(true).SetLink(gameObject); // 크기가 바뀌면 메시도 다시 만들어진다
        }

        void Update()
        {
            raycastTarget = Visible; // 안 보일 때 터치를 막지 않게
            label.enabled = raycastTarget && !Detail;
            var under = card.anchoredPosition + Vector2.down * (card.sizeDelta.y + 15f); // 가로 · 세로 배치가 다르다 (OrientationRect)
            if (rectTransform.anchoredPosition != under) rectTransform.anchoredPosition = under;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Application.isPlaying || !Visible) return;

            var rect = rectTransform.rect;
            zoom = rect.width / Drawn;
            var frame = Mathf.Lerp(7f, 12f, zoom);
            var radius = Mathf.Lerp(28f, 40f, zoom);
            UIMesh.RoundRect(vh, new Rect(rect.x, rect.y - rect.height * 0.04f - 3f, rect.width, rect.height), radius, Shade);
            UIMesh.RoundRect(vh, rect, radius, Back);
            var inner = new Rect(rect.x + frame, rect.y + frame, rect.width - frame * 2f, rect.height - frame * 2f);
            UIMesh.RoundRect(vh, inner, radius - frame, Detail ? Sea : Mint);
            var warn = gameManager.Database.Logistics.OverflowWarnRatio;
            if (!Detail)
            {
                Button(vh, rect, warn);
                return;
            }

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
            scale = (rect.width - Pad * 2f * zoom) / reach;

            foreach (var cell in grid.OpenedCells) Floor(vh, grid.CellCenter(cell), half, half, 7f * zoom, White);
            foreach (var cell in grid.OpenedCells) Floor(vh, grid.CellCenter(cell), half, half, 5f * zoom, LandEdge);
            foreach (var cell in grid.OpenedCells) Floor(vh, grid.CellCenter(cell), half, half, 0f, Land);

            marks.Clear();
            foreach (var placed in placedObjects) if (placed.Id != Desk && Icons.ContainsKey(placed.Id)) marks.Add((Point(placed.transform.position), placed.Id));
            foreach (var sorter in sorters) Floor(vh, sorter.transform.position, half, half, 2f * zoom, SorterEdge);
            foreach (var sorter in sorters) Floor(vh, sorter.transform.position, half, half, 0f, SorterZone);
            if (warehouse != null)
            {
                foreach (var shelf in warehouse.Shelves) Floor(vh, shelf.transform.position, 4f, 2f, 2f * zoom, ShelfEdge); // 선반 한 자리 (작업 자리까지)
                foreach (var shelf in warehouse.Shelves) Floor(vh, shelf.transform.position, 4f, 2f, 0f, ShelfZone);
            }
            foreach (var entry in grid.Entries)
            {
                if (entry.instance == null || entry.instance.Kind == SiteModule.ModuleKind.Empty || grid.RoomCells.Contains(grid.WorldToCell(entry.instance.transform.position))) continue; // 떨어진 방은 지도 밖
                Floor(vh, entry.instance.transform.position, half, half, 5f * zoom, LandEdge);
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
                    Line(vh, from, to, 5f * zoom, Track);
                    from = to;
                }
                if (trains != null)
                    foreach (var (head, length) in trains.Trains)
                    {
                        loop.Sample(head, out from, out _);
                        for (var back = step; back < length; back += step)
                        {
                            loop.Sample(head - back, out var to, out _);
                            Line(vh, from, to, 12f * zoom, back <= step ? Engine : Cars);
                            from = to;
                        }
                    }
            }
            min -= new Vector3(half, 0f, half);
            max += new Vector3(half, 0f, half);
            foreach (var bay in inboundBays) Gate(vh, bay.transform.position, bay.ParkPoint.forward, min, max, true);
            foreach (var bay in outboundBays) Gate(vh, bay.transform.position, bay.ParkPoint.forward, min, max, false);
            // 지금 보는 곳 (건물 뒤)
            for (var i = 0; i < 4; i++)
            {
                if (!rig.ScreenToGround(new Vector2(i is 1 or 2 ? Screen.width : 0f, i >= 2 ? Screen.height : 0f), out var ground)) break;
                var p = Point(ground);
                quad[i] = new Vector2(Mathf.Clamp(p.x, inner.xMin + 4f, inner.xMax - 4f), Mathf.Clamp(p.y, inner.yMin + 4f, inner.yMax - 4f));
                if (i < 3) continue;
                for (var k = 0; k < 4; k++) Segment(vh, quad[k], quad[(k + 1) % 4], Mathf.Max(2f, 4f * zoom), White);
            }
            marks.Sort(BackFirst);
            foreach (var (at, id) in marks) Picture(vh, at, id);
            foreach (var station in stations) UIMesh.Ellipse(vh, Point(station.transform.position), 7f * zoom, 7f * zoom, Station, 12);
            foreach (var pile in piles) if (NearFull(pile, warn)) UIMesh.Ellipse(vh, Point(pile.transform.position), 8f * zoom, 8f * zoom, Full, 12);

            if (collectors.Count > 0) // 내 캐릭터
            {
                var me = Point(collectors[0].transform.position);
                var dot = 10f * zoom;
                UIMesh.Ellipse(vh, me, dot * 1.3f, dot * 1.3f, White, 24);
                UIMesh.Ellipse(vh, me, dot, dot, Me, 24);
            }

            Badge(vh, rect);
        }

        static bool NearFull(SharedStorage pile, float warn) => pile.Capacity > 0 && pile.Stored >= pile.Capacity * warn;

        /// <summary>오른쪽 아래 + / − : 누르면 펼쳐지고 접힌다는 표시.</summary>
        void Badge(VertexHelper vh, Rect rect)
        {
            var unit = Mathf.Max(1f, zoom);
            var badge = new Vector2(rect.xMax - 20f * unit, rect.yMin + 20f * unit);
            UIMesh.Ellipse(vh, badge, 17f * unit, 17f * unit, Back, 24);
            UIMesh.Ellipse(vh, badge, 14f * unit, 14f * unit, Cars, 24);
            Segment(vh, badge + Vector2.left * 6f * unit, badge + Vector2.right * 6f * unit, 4f * unit, Ink);
            if (!opened) Segment(vh, badge + Vector2.down * 6f * unit, badge + Vector2.up * 6f * unit, 4f * unit, Ink);
        }

        /// <summary>접은 모습: 접힌 종이 지도 + 핀 ('지도' 글자는 `label`). 거의 찬 곳이 있으면 오른쪽 위 느낌표.</summary>
        void Button(VertexHelper vh, Rect rect, float warn)
        {
            var unit = rect.width / Folded;
            var middle = rect.center + Vector2.up * 13f * unit;
            Vector2 At(float x, float y) => middle + new Vector2(x, y) * unit;
            for (var pass = 0; pass < 2; pass++) // 흰 테두리 → 종이 세 쪽
                for (var i = 0; i < 3; i++)
                {
                    float x = -36f + i * 24f, left = i == 1 ? 28f : 20f, right = i == 1 ? 20f : 28f;
                    (quad[0], quad[1], quad[2], quad[3]) = (At(x, left - 48f), At(x + 24f, right - 48f), At(x + 24f, right), At(x, left));
                    UIMesh.ConvexExpanded(vh, quad, 4, pass == 0 ? 3f * unit : 0f, pass == 0 ? White : i == 1 ? Land : Paper);
                }
            for (var i = 0; i < 5; i++) UIMesh.Ellipse(vh, At(-28f + i * 8f, -12f + Mathf.Sin(i * 1.3f) * 5f), 2.2f * unit, 2.2f * unit, Inbound, 10); // 점선 길
            for (var pass = 0; pass < 2; pass++) // 핀
            {
                var grow = pass == 0 ? 2.5f : 0f;
                (quad[0], quad[1], quad[2]) = (At(14f, -10f - grow * 1.6f), At(23f + grow, 7f), At(5f - grow, 7f));
                UIMesh.Fan(vh, At(14f, 3f), quad, 3, pass == 0 ? White : Pin);
                UIMesh.Ellipse(vh, At(14f, 11f), (10f + grow) * unit, (10f + grow) * unit, pass == 0 ? White : Pin, 24);
            }
            UIMesh.Ellipse(vh, At(14f, 11f), 4f * unit, 4f * unit, White, 16);
            Badge(vh, rect);

            foreach (var pile in piles)
            {
                if (!NearFull(pile, warn)) continue;
                var alert = new Vector2(rect.xMax - 12f, rect.yMax - 12f);
                UIMesh.Ellipse(vh, alert, 17f, 17f, White, 24);
                UIMesh.Ellipse(vh, alert, 14f, 14f, Full, 24);
                Segment(vh, alert + Vector2.up * 7f, alert, 4f, White);
                UIMesh.Ellipse(vh, alert + Vector2.down * 6.5f, 2.3f, 2.3f, White, 12);
                return;
            }
        }

        Vector2 Point(Vector3 world)
        {
            var d = world - center;
            return rectTransform.rect.center + new Vector2(d.x * cos - d.z * sin, d.x * sin + d.z * cos) * scale;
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
            var size = Mathf.Clamp(scale / zoom * 2.2f, 5f, 11f) * zoom;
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
            if (!small) size = Mathf.Max(size, 36f * zoom);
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

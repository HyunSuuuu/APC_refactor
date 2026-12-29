using APC.Core;
using System;
using System.Collections.Generic;
using APC.Site;
using UnityEngine;
using VContainer;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("APC.Editor")] // 자가 점검(RailSelfTest)이 Points · Covers를 본다

namespace APC.Rail
{
    /// <summary>
    /// 깔린 레일 하나 (GDD 13.1): 고리를 따라 직선(1m) · 곡선(반지름 3m) 조각을 놓고 재질마다 메시 하나로 합친다. 길은 막지 않는다(충돌체 없음).
    /// 다른 오브젝트는 레일 위에 못 놓고(`ObjectRules.CanPlaceAt`), 오브젝트 · 사무실 위로는 레일을 못 깐다(`RailGround.Block`).
    /// R14: 원본 정적 Instance → 전체 맵 씬 스코프에 등록. 깔 수 있는지 판정(원본 `ObjectPlacer.RailBlock`)은 게임 층 `RailGround`로 옮겼다.
    /// </summary>
    public sealed class RailTrack : MonoBehaviour
    {
        [Inject] RailNetwork network;
        [Inject] FullMap fullMap;
        [Inject] Registry<PlacedObject> placedObjects;
        [Inject] IPlacementSpace space;
        [Inject] SiteGrid siteGrid;
        [Inject] Areas areas;

        readonly List<Mesh> made = new();
        List<Vector3> samples = new(); // 0.25m마다 — 배치 판정용
        readonly Dictionary<Vector2Int, float> near = new(); // 0.5m 칸 → 가장 가까운 레일 거리 (레일 둘레만)
        const float NearCell = 0.5f;
        const float NearRadius = 1.4f; // 기차 폭 절반 + 알바 몸
        GameObject view;

        /// <summary>깔린 고리. 아직 없으면 null.</summary>
        public RailLoop Loop { get; private set; }

        /// <summary>레일이 바뀌기 직전 (기차가 실린 상자를 역으로 돌려놓는다).</summary>
        public event Action Changing;
        public event Action Changed;

        void OnDestroy()
        {
            foreach (var mesh in made) Destroy(mesh);
        }

        /// <summary>레일을 새로 깐다. 못 깔면 false + why, 지금 레일은 그대로.</summary>
        public bool Set(IReadOnlyList<Vector2Int> corners, out string why)
        {
            if (!RailLoop.TryBuild(corners, out var loop, out why)) return false;
            why = Block(loop);
            if (why == null && !fullMap.IsCenter() && network.NoneBeside(loop)) why = "역이 하나는 레일 옆에 있어야 해요";
            if (why != null) return false;
            Changing?.Invoke();
            Loop = loop;
            samples = Points(loop);
            MarkNear();
            BuildView();
            Changed?.Invoke();
            return true;
        }

        /// <summary>디버그: 레일을 걷는다. 달리던 기차도 사라진다.</summary>
        public void Clear()
        {
            if (Loop == null) return;
            Changing?.Invoke();
            Loop = null;
            samples.Clear();
            near.Clear();
            Destroy(view);
            Changed?.Invoke();
        }

        /// <summary>고리를 0.25m마다 찍은 점.</summary>
        internal static List<Vector3> Points(RailLoop loop)
        {
            var points = new List<Vector3>();
            for (var s = 0f; s < loop.Length; s += 0.25f)
            {
                loop.Sample(s, out var p, out _);
                points.Add(p);
            }
            return points;
        }

        /// <summary>기차가 지나가면 부딪히는 자리인가. at = 레일 거리.</summary>
        public bool Near(Vector3 p, out float at) => near.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x / NearCell), Mathf.FloorToInt(p.z / NearCell)), out at);

        /// <summary>레일 위인가 (알바가 서서 기다리거나 일하지 않을 자리). 레일이 없는 씬은 늘 false.</summary>
        public bool OnTrack(Vector3 p) => Near(p, out _);

        void MarkNear()
        {
            near.Clear();
            var best = new Dictionary<Vector2Int, float>();
            var reach = Mathf.CeilToInt(NearRadius / NearCell);
            for (var i = 0; i < samples.Count; i++)
            {
                var c = new Vector2Int(Mathf.FloorToInt(samples[i].x / NearCell), Mathf.FloorToInt(samples[i].z / NearCell));
                for (var x = c.x - reach; x <= c.x + reach; x++)
                for (var z = c.y - reach; z <= c.y + reach; z++)
                {
                    var d = new Vector2((x + 0.5f) * NearCell - samples[i].x, (z + 0.5f) * NearCell - samples[i].z).sqrMagnitude;
                    var cell = new Vector2Int(x, z);
                    if (d > NearRadius * NearRadius || best.TryGetValue(cell, out var old) && old <= d) continue;
                    best[cell] = d;
                    near[cell] = i * 0.25f;
                }
            }
        }

        /// <summary>그 자리(x = 월드 x, y = 월드 z)에서 reach(m) 안에 레일이 지나는가. 0 = 레일 위.</summary>
        public bool Covers(Rect body, float reach = 0f) => Covers(samples, body, reach);

        public IReadOnlyList<Vector3> Samples => samples;

        internal static bool Covers(IReadOnlyList<Vector3> points, Rect body, float reach)
        {
            var r = RailLoop.HalfWidth + reach + (reach > 0f ? 0.01f : -0.01f); // 딱 맞닿는 것은 겹침이 아니고, 딱 reach는 안
            foreach (var p in points)
                if (Touches(p, body, r)) return true;
            return false;
        }

        static bool Touches(Vector3 p, Rect body, float r)
        {
            var dx = Mathf.Max(body.xMin - p.x, p.x - body.xMax, 0f);
            var dz = Mathf.Max(body.yMin - p.z, p.z - body.yMax, 0f);
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>레일이 덮는 1m 칸을 모두 더한다 — 칸마다 Covers를 부르면 넓은 땅에서 1초가 넘는다.</summary>
        public void AddCoveredCells(HashSet<Vector2Int> cells) => AddCoveredCells(samples, cells);

        internal static void AddCoveredCells(List<Vector3> points, HashSet<Vector2Int> cells)
        {
            const float r = RailLoop.HalfWidth - 0.01f; // Covers(reach 0)와 같은 폭
            foreach (var p in points)
            for (var x = Mathf.FloorToInt(p.x - r); x <= Mathf.FloorToInt(p.x + r); x++)
            for (var z = Mathf.FloorToInt(p.z - r); z <= Mathf.FloorToInt(p.z + r); z++)
                if (Touches(p, new Rect(x, z, 1f, 1f), r)) cells.Add(new Vector2Int(x, z));
        }

        void BuildView()
        {
            if (view != null) Destroy(view);
            foreach (var mesh in made) Destroy(mesh);
            made.Clear();
            view = new GameObject("RailView");
            view.transform.SetParent(transform, false);
            var config = fullMap.Config;
            foreach (var piece in Loop.Pieces)
            {
                var rotation = Quaternion.LookRotation(piece.Direction);
                if (piece.Turn != 0) // 곡선 모델은 오른쪽으로 돈다 — 왼쪽은 끝에서 거꾸로 놓는다
                {
                    Loop.Sample(piece.At + piece.Length - 0.0001f, out var end, out var endRotation);
                    if (piece.Turn > 0) Instantiate(config.RailCurve, piece.Start, rotation, view.transform);
                    else Instantiate(config.RailCurve, end, endRotation * Quaternion.Euler(0f, 180f, 0f), view.transform);
                    continue;
                }
                for (var i = 0; i < Mathf.RoundToInt(piece.Length); i++) Instantiate(config.RailStraight, piece.Start + piece.Direction * i, rotation, view.transform);
            }
            ModuleFloor.Combine(view.transform, "Rail", null, made);
        }

        // ── 깔 수 있는 땅 (원본 ObjectPlacer.RailBlock · RailObstacles) ──

        /// <summary>레일을 못 까는 자리: 놓인 오브젝트 몸체와 방(사무실) 구역. 그리기 화면(RailPlacer)이 빨갛게 그린다.</summary>
        public IEnumerable<Rect> Obstacles()
        {
            foreach (var placed in placedObjects)
                if (placed.gameObject.activeInHierarchy && !(placed.Id == RailStation.Id && fullMap.IsCenter())) yield return space.BodyOf(placed); // 새 물류센터의 정차 지점은 기찻길 위에 있다
            foreach (var area in areas.Open) if (!area.IsOpenFloor) yield return area.Bounds;
        }

        readonly List<Rect> obstacles = new();

        /// <summary>그 고리를 못 까는 까닭 (null = 됨): 열린 땅 밖이거나 오브젝트 · 사무실 위를 지난다.</summary>
        public string Block(RailLoop loop)
        {
            const float half = RailLoop.HalfWidth - 0.01f;
            obstacles.Clear();
            obstacles.AddRange(Obstacles());
            for (var s = 0f; s < loop.Length; s += 0.5f)
            {
                loop.Sample(s, out var p, out _);
                var strip = new Rect(p.x - half, p.z - half, half * 2f, half * 2f);
                for (var k = 0; k < 4; k++)
                    if (!siteGrid.IsCellOpen(siteGrid.WorldToCell(new Vector3((k & 1) == 0 ? strip.xMin : strip.xMax, 0f, k < 2 ? strip.yMin : strip.yMax)))) return "열린 땅 안에 그려 주세요";
                foreach (var rect in obstacles) if (rect.Overlaps(strip)) return "놓인 물건이나 사무실 위로는 지나갈 수 없어요";
            }
            return null;
        }
    }
}

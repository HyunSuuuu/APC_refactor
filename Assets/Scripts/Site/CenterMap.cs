using System.Collections.Generic;
using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>보관 알바와 기차가 나눠 맡는 구역 (새 물류센터). 순서 = 사람이 모자랄 때 채우는 순서.</summary>
    public enum WorkZone { None, Sorter, Lower, Middle }

    /// <summary>
    /// 새 물류센터(NewGame) 땅 · 배치의 셈 (N1-7, 2026-12-28 — 옛 정해진 단계 배치 `CastleStages` 대신). 순수 계산만 — 놓기는 <see cref="CenterArranger"/>.
    /// 배치표(`CenterLayout.csv`)는 땅 좌표(왼쪽 위 = (0, 0), m, y는 아래로), 월드는 <see cref="ToWorld"/>.
    /// </summary>
    public static class CenterMap
    {
        public readonly struct Spot
        {
            public readonly string Id;
            public readonly float X, Z, Yaw;
            public Spot(string id, float x, float z, float yaw = 0f) => (Id, X, Z, Yaw) = (id, x, z, yaw);
            public Vector3 At => new(X, 0f, Z);
        }

        public const string Castle = "LandmarkCastle", Office = "Office", Storage = "Storage", Sorter = "LandmarkMain", Train = "LandmarkTrain",
            Cafe = "Cafe", Playground = "Playground", Workbench = "Workbench", Crane = "Crane", WrapRack = "WrapRack", Gym = "Gym", Counsel = "Counsel",
            Rest = "LandmarkRest", Training = "LandmarkTraining", Workshop = "LandmarkWorkshop", Wrap = "LandmarkWrap";
        public const string RoomId = "BossRoom"; // 사장실 방 (`SiteLayout` 배치 id) — 땅에서 떨어진 칸

        public const float Cell = 12f;
        const int Largest = 10;                       // 가장 넓은 땅 한 변 (칸)
        const float Edge = Cell * 0.5f;               // 칸 (1, 1)의 왼쪽 위 = 월드 (6, 6)

        /// <summary>땅 좌표 → 월드.</summary>
        public static Vector3 ToWorld(float x, float y) => new(Edge + x, 0f, Edge - y);

        /// <summary>한 변이 cells칸인 땅 (x = 열, y = 행): 사방으로 넓어지도록 가운데를 맞춘다.</summary>
        public static RectInt Cells(int cells)
        {
            var from = cells >= Largest ? 1 : Largest / 2 + 1 - cells / 2;
            return new RectInt(from, from, cells, cells);
        }

        /// <summary>칸(1 ~ 10)이 열리는 센터 레벨. 끝까지 안 열리면 0.</summary>
        public static int LevelOf(CenterLevelTable levels, int row, int column)
        {
            for (var i = 0; i < levels.Rows.Count; i++) if (Cells(levels.Rows[i].cells).Contains(new Vector2Int(column, row))) return levels.Rows[i].level;
            return 0;
        }

        /// <summary>칸 범위 → 바닥 사각형 (x = 월드 x, y = 월드 z).</summary>
        public static Rect Land(RectInt cells) => Rect.MinMaxRect(cells.xMin * Cell - Edge, -(cells.yMax - 2) * Cell - Edge, (cells.xMax - 1) * Cell + Edge, -(cells.yMin - 1) * Cell + Edge);

        /// <summary>땅이 넓어질 때 따라갈 자리 (GDD 4.2): 가로 · 세로 따로, 가까운 벽까지의 거리를 지킨다. 딱 가운데면 가운데.</summary>
        public static Vector3 Follow(Vector3 at, Rect before, Rect after)
        {
            static float Axis(float v, float min, float max, float toMin, float toMax)
            {
                var middle = (min + max) * 0.5f;
                return Mathf.Abs(v - middle) < 0.01f ? (toMin + toMax) * 0.5f : v < middle ? toMin + (v - min) : toMax - (max - v);
            }
            return new Vector3(Axis(at.x, before.xMin, before.xMax, after.xMin, after.xMax), at.y, Axis(at.z, before.yMin, before.yMax, after.yMin, after.yMax));
        }

        /// <summary>사장실 방이 있는 칸 (x = 열, y = 행) — 카메라에 땅과 같이 잡히지 않게 멀리.</summary>
        public static readonly Vector2Int RoomCell = new(24, 6);

        // ── 배치표 ───────────────────────────────────────────

        /// <summary>표에 있는 것 전부 (기찻길 · 정차 지점 제외).</summary>
        public static List<Spot> Objects(CenterLayoutTable table) => Pick(table, id => id != CenterLayoutTable.Rail && id != APC.Rail.RailStation.Id);

        /// <summary>정차 지점.</summary>
        public static List<Spot> Stations(CenterLayoutTable table) => Pick(table, id => id == APC.Rail.RailStation.Id);

        /// <summary>기차 1대 — 놓지 않고 가진 수만큼 기찻길을 달린다 (GDD 7.8).</summary>
        public const string TrainCar = "Train";

        /// <summary>기찻길 모서리 (표의 차례대로, 닫힌 고리).</summary>
        public static Vector2Int[] Track(CenterLayoutTable table)
            => Pick(table, id => id == CenterLayoutTable.Rail).ConvertAll(s => new Vector2Int(Mathf.RoundToInt(s.X), Mathf.RoundToInt(s.Z))).ToArray();

        static List<Spot> Pick(CenterLayoutTable table, System.Predicate<string> match)
        {
            var list = new List<Spot>();
            foreach (var row in table.Rows)
            {
                if (!match(row.item)) continue;
                var at = ToWorld(row.x, row.y);
                list.Add(new Spot(row.item, at.x, at.z, row.yaw));
            }
            return list;
        }

        /// <summary>새 게임에 놓여 있는 것 — 나머지는 사서 놓는다 (GDD 4.1).</summary>
        public static readonly Spot[] Start = { new(Castle, 72f, -60f), new(Office, 72f, -72f) };

        public static Vector3 PlayerStart => new(72f, 0.1f, -54.5f);

        /// <summary>시작 돈이 놓인 바닥 (GDD 8.1).</summary>
        public static Vector3 StartingCashAt => new(72f, 0f, -50.5f);
    }
}

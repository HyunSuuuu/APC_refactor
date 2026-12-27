using System.Collections.Generic;
using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>보관 알바와 기차가 나눠 맡는 구역 (성 맵). 순서 = 사람이 모자랄 때 채우는 순서.</summary>
    public enum WorkZone { None, Sorter, Lower, Middle, Warm, Cold }

    /// <summary>
    /// 성이 키우는 전체 맵(NewGame)의 단계별 정해진 배치 (2026-12-23 사용자, 최종 형태 그림): 3 × 4 → 6 × 6 → 10 × 10.
    /// 하차 = 서쪽 벽, 상차 = 동쪽 벽(칸마다 하나), 성 = 땅 가운데, 사장실 = 오른쪽 아래 구석(1 → 2 → 3칸).
    /// 1 · 2단계는 바닥 퍼즐(8m, 경계 = 6m + 8m × n)에 맞춘다. 3단계(2026-12-27 사용자 "필요한 곳은 꽉 차 보이게")는 가로 세 줄 격자: z −28 · −54 · −80에 건물 · 적재함 · 작업장을 줄 세우고, 철길 고리와 작업장 땅의 위아래 끝을 맞춘다. 왼쪽 하차 통로와 맨 위 · 아래 잔디는 일부러 비운다. 게임 시작 · 성 업그레이드 · [최종 형태] 치트가 모두 이 표를 쓴다.
    /// R15: 표(순수 자료)만 남기고, 놓기 · 레일 깔기는 씬 서비스 <see cref="CastleArranger"/>로 (원본은 정적 함수가 SiteGrid · GameManager · RailTrack.Instance를 불렀다).
    /// </summary>
    public static class CastleStages
    {
        public readonly struct Spot
        {
            public readonly string Id;
            public readonly float X, Z, Yaw;
            public Spot(string id, float x, float z, float yaw = 0f) => (Id, X, Z, Yaw) = (id, x, z, yaw);
            public Vector3 At => new(X, 0f, Z);
        }

        public const int Count = 3;
        public const string Castle = "LandmarkCastle", Sorter = "LandmarkMain", Cold = "LandmarkCold", Warm = "LandmarkGreen", Train = "LandmarkTrain",
            Rest = "LandmarkRest", Training = "LandmarkTraining", Workshop = "LandmarkWorkshop";

        const float Cell = 12f, Upper = -28f, Center = -54f, Lower = -80f; // 3단계 세 줄의 z
        static readonly string[] Loads = { "LoadBrown", "LoadBlue", "LoadGreen", "LoadPurple" };
        static readonly string[] MiddleLoads = { "LoadBrown", "LoadCold", "LoadBlue", "LoadGreen", "LoadPurple" }; // 2단계: 큰 냉장고 옆에 냉동 상차
        static readonly string[] BigLoads = { "LoadBrown", "LoadBlue", "LoadCold", "LoadCold", "LoadBrown", "LoadPurple", "LoadWarm", "LoadWarm", "LoadGreen" }; // 3단계: 냉동 · 온기 상차는 자기 작업장 바로 옆
        static readonly string[] Shelves = { "ShelfBrown", "ShelfBlue", "ShelfGreen", "ShelfPurple" };

        /// <summary>그 단계 땅 (x = 열, y = 행).</summary>
        public static RectInt Cells(int stage) => stage switch { 1 => new RectInt(4, 4, 3, 4), 2 => new RectInt(3, 3, 6, 6), _ => new RectInt(1, 1, 10, 10) };

        /// <summary>칸(1 ~ 10)이 열리는 단계.</summary>
        public static int StageOf(int row, int column)
        {
            for (var stage = 1; stage < Count; stage++) if (Cells(stage).Contains(new Vector2Int(column, row))) return stage;
            return Count;
        }

        /// <summary>사장실 · 사무실 · 인사 담당실 칸. 구석이 사장실, 왼쪽으로 하나씩 늘어난다.</summary>
        public static readonly string[] Rooms = { "BossRoom", "OfficeRoom", "HrRoom" };

        public static Vector2Int RoomCell(int stage, int room)
        {
            var cells = Cells(stage);
            return new Vector2Int(cells.xMax - 1 - room, cells.yMax - 1);
        }

        /// <summary>문이 안쪽(북쪽)을 보게.</summary>
        public const int RoomYaw = 180;

        /// <summary>
        /// 작업장 땅 (큰 냉장고 · 온장고 기준 m) `임시`: 이 안이면 개봉대 · 조합대를 어디든 놓는다. 다른 배치물 · 레일 · 승강장과 안 겹친다 (`FullMapSelfTest`).
        /// 작업대를 끝까지 놓으면(7대 = 21 × 16m) 땅이 차 보이는 크기다. 넓은 땅이 좁은 땅을 품어야 한다 — 성이 자라 건물이 옮겨질 때 놓은 작업대가 그대로 따라온다.
        /// </summary>
        public static Rect WebLand(int stage) => stage < Count ? Rect.MinMaxRect(-10f, -11f, 10f, 11f) : Rect.MinMaxRect(-12f, -11f, 12f, 13f);

        /// <summary>건물 앞 발판 둘(개봉대 · 조합대) 자리 — 작업대를 못 놓는다.</summary>
        public static readonly Rect WebPads = Rect.MinMaxRect(-2.7f, -9.2f, 2.7f, -6.4f);

        /// <summary>적재함 한 자리 (가로 × 세로 m). 3단계는 작업 구역(5 × 4m)이 딱 맞닿게 붙인다.</summary>
        public static Vector2 ShelfSpot(int stage) => new(stage < Count ? 8f : 5f, 4f);

        /// <summary>기차 고리 모서리 (3단계): 분류기 · 성 · 적재함 · 차고 · 수리소를 감싸고 동쪽 변이 두 작업장 앞을 지난다.</summary>
        public static readonly Vector2Int[] Rail = { new(30, -14), new(81, -14), new(81, -94), new(30, -94) };

        /// <summary>역 5곳: 분류 · 위 보관 · 큰 냉장고 · 큰 온장고 · 아래 보관.</summary>
        public static readonly Spot[] Stations =
        {
            new(APC.Rail.RailStation.Id, 32f, Center, 270f), new(APC.Rail.RailStation.Id, 64f, -16f, 180f), new(APC.Rail.RailStation.Id, 83f, Upper, 270f),
            new(APC.Rail.RailStation.Id, 83f, Lower, 270f), new(APC.Rail.RailStation.Id, 64f, -92f, 0f),
        };

        /// <summary>`Stations`와 같은 차례로, 역이 맡은 구역.</summary>
        public static readonly WorkZone[] StationZones = { WorkZone.Sorter, WorkZone.Middle, WorkZone.Cold, WorkZone.Warm, WorkZone.Lower };

        public static Vector3 PlayerStart => new(63f, 0.1f, -59f);

        /// <summary>그 단계에 놓이는 것 전부 (방 안 가구 · 역 제외).</summary>
        public static List<Spot> Spots(int stage)
        {
            var list = new List<Spot>();
            var cells = Cells(stage);
            float west = cells.xMin * Cell - 6f, east = (cells.xMax - 1) * Cell + 6f;
            var loads = stage switch { 1 => Loads, 2 => MiddleLoads, _ => BigLoads };
            var n = 0;
            for (var row = cells.yMin; row < cells.yMax; row++)
            {
                var z = -(row - 1) * Cell;
                if (stage > 1 || row is 5 or 6) list.Add(new Spot("Unload", west + 3f, z, 0f)); // 1단계는 두 곳만
                if (row < cells.yMax - 1 && (stage > 1 || row is 5 or 6)) list.Add(new Spot(loads[n++ % loads.Length], east - 2f, z, 180f)); // 맨 아래 줄은 사장실
            }
            switch (stage)
            {
                case 1:
                    list.Add(new Spot(Castle, 58f, -54f));
                    list.Add(new Spot(Sorter, 52f, -36f, 270f));
                    for (var i = 0; i < 4; i++) list.Add(new Spot(Shelves[i / 2], 66f + i % 2 * ShelfSpot(stage).x, -36f - i / 2 * ShelfSpot(stage).y));
                    break;
                case 2:
                    list.Add(new Spot(Castle, 66f, -54f));
                    list.Add(new Spot(Sorter, 48f, -56f, 270f));
                    list.Add(new Spot(Cold, 84f, -36f));
                    list.Add(new Spot(Rest, 46f, -28f));
                    list.Add(new Spot(Training, 88f, -60f));
                    list.Add(new Spot(Workshop, 48f, -80f));
                    Storage(list, stage, 62f, -30f, 2, Shelves[0], Shelves[1], Shelves[2], Shelves[3]);
                    Storage(list, stage, 66f, -68f, 3, Shelves[0], Shelves[1], Shelves[2]);
                    break;
                default:
                    // 고리 안: 왼쪽 열 = 수리소 · 분류기 · 차고, 오른쪽 = 적재함 · 성 · 적재함
                    list.Add(new Spot(Workshop, 41f, Upper));
                    list.Add(new Spot(Sorter, 41f, Center, 270f));
                    list.Add(new Spot(Train, 42f, Lower + 1f)); // 발판이 왼쪽 앞에 있어 테두리(`CastleDecor`)가 열에 맞게
                    Storage(list, stage, 64f, Upper, 6, "ShelfBrown", "ShelfBrown", "ShelfBlue", "ShelfPurple");
                    list.Add(new Spot(Castle, 66f, Center));
                    Storage(list, stage, 64f, Lower, 6, "ShelfBrown", "ShelfBlue", "ShelfPurple", "ShelfGreen");
                    // 동쪽 열 (폭 24m): 냉장고 · 교육장 + 휴식 · 온장고
                    list.Add(new Spot(Cold, 102f, -27f)); // 땅 위 · 아래 끝 = 고리 위 · 아래 끝 (z −14 · −94)
                    list.Add(new Spot(Training, 96f, Center));
                    list.Add(new Spot(Rest, 108f, Center));
                    list.Add(new Spot(Warm, 102f, -83f));
                    break;
            }
            return list;
        }

        /// <summary>보관 구역: `columns`열, 북쪽 줄부터 줄마다 한 가지.</summary>
        static void Storage(List<Spot> list, int stage, float x, float z, int columns, params string[] rows)
        {
            var spot = ShelfSpot(stage);
            for (var row = 0; row < rows.Length; row++)
                for (var column = 0; column < columns; column++)
                    list.Add(new Spot(rows[row], x + (column - (columns - 1) * 0.5f) * spot.x, z + ((rows.Length - 1) * 0.5f - row) * spot.y));
        }
    }
}

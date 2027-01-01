using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace APC.Data
{
    /// <summary>
    /// 부지 배치 config (GDD 4.1, 9.1): 땅 칸마다 어떤 모듈을 깔고 몇 센터 레벨에 열리는지, 레벨마다 땅 크기, 바깥 배경.
    /// 값은 메뉴 `APC/Setup/…` 굽기(`CenterSiteBaker`)가 `CenterLevel.csv`에서 채운다. 행은 위에서 아래로, 열은 왼쪽에서 오른쪽으로 늘어난다.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Site Layout", fileName = "SiteLayout")]
    public sealed class SiteLayout : ScriptableObject
    {
        [Serializable]
        public struct ModulePlacement
        {
            [Tooltip("배치 이름 (예: StoreB) — 세이브 · 튜토리얼 · 회사 shelfAreaId가 이 값으로 찾음, 바꾸지 않음")] public string id;
            [Tooltip("붙일 모듈 프리팹 (SiteModule)")] public SiteModule module;
            [Min(1), Tooltip("모듈이 차지하는 칸 중 왼쪽 위 칸의 행")] public int row;
            [Min(0), Tooltip("모듈이 차지하는 칸 중 왼쪽 위 칸의 열")] public int column;
            [Tooltip("Y 회전 (0 / 90 / 180 / 270). 하차 · 상차장 모듈은 로컬 −x가 주차장(바깥) 쪽: 0 = 서, 90 = 북, 180 = 동, 270 = 남")] public int rotation;
            [Min(0), Tooltip("빈 공간 칸: 이 센터 레벨이 되면 열린다. 0 · 1 = 처음부터")] public int stage;
            [Tooltip("구역 종류 — 어떤 오브젝트를 놓을 수 있나 (R4-1, 옛: id 앞글자). 빈 바닥 모듈은 무시")] public ObjectZone zone;
            [Tooltip("방 벽 안쪽에만 놓음 — 모듈보다 방이 작은 휴게실 (2026-12-12 사용자, R4-2 옛: 구역 = Rest)")] public bool insideWalls;
        }

        [SerializeField, Min(1f), Tooltip("칸 한 변의 길이 (m). 모듈 프리팹이 이 크기로 만들어지므로 바꾸면 모듈도 다시 만들어야 한다")] float cellSize = 10f;

        [SerializeField, FormerlySerializedAs("cells"), Tooltip("모듈 배치 목록 — 한 줄 = 모듈 하나 (칸 · 회전 · 열리는 레벨)")] List<ModulePlacement> modules = new();

        /// <summary>배경 모듈 배치 (M14-7): 부지 밖 칸에 처음부터 놓는 장식 (주차장 바닥 · 도로 · 잔디). 걸을 수 없음, 해금 없음.</summary>
        [System.Serializable]
        public struct BackgroundPlacement
        {
            [Tooltip("배경 프리팹 (칸 하나 크기, 가운데 = 원점)")] public GameObject prefab;
            [Tooltip("행 (부지 1~4, 바깥은 0 이하 · 5 이상도 됨)")] public int row;
            [Tooltip("열 (부지 1~6, 바깥은 0 이하 · 7 이상도 됨)")] public int column;
            [Tooltip("Y 회전 (0 / 90 / 180 / 270). 주차장 바닥은 그 칸을 쓰는 시작 하차 · 상차 모듈과 같은 회전")] public int rotation;
        }

        [SerializeField, Tooltip("배경 모듈 (M14-7). SiteBackground가 시작할 때 놓는다")] List<BackgroundPlacement> background = new();

        /// <summary>센터 레벨마다 땅 크기. 0번 = 레벨 1. 값(₩)은 `CenterLevel.csv`.</summary>
        [Serializable]
        public struct Stage
        {
            [Tooltip("부지 크기 (x = 열, y = 행). 왼쪽 위 = (1, 1)")] public Vector2Int size;
        }

        [SerializeField, Tooltip("장 목록 (M28-1). 비어 있으면 장 확장 없음 (옛 부지)")] List<Stage> stages = new();

        public IReadOnlyList<Stage> Stages => stages;

        /// <summary>종류(id 앞부분)가 같은가 — 앞부분 뒤는 숫자거나 없음 (Store3 · Scan).</summary>
        public static bool IsKind(string id, string prefix)
        {
            if (string.IsNullOrEmpty(prefix) || id == null || !id.StartsWith(prefix, StringComparison.Ordinal)) return false;
            for (var i = prefix.Length; i < id.Length; i++) if (!char.IsDigit(id[i])) return false;
            return true;
        }

        public float CellSize => cellSize;
        public IReadOnlyList<ModulePlacement> Modules => modules;
        public IReadOnlyList<BackgroundPlacement> Background => background;

        public bool TryGetPlacement(string id, out ModulePlacement placement)
        {
            foreach (var m in modules)
            {
                if (m.id != id) continue;
                placement = m;
                return true;
            }
            placement = default;
            return false;
        }

        /// <summary>
        /// 그 장까지 열리는 칸 범위 (x = 열, y = 행) = 장 1 ~ stage 배치의 칸을 모두 감싼 사각형.
        /// 부지는 오른쪽 · 아래로 넓어진다 (M52-4, 2026-12-15 사용자 — 맨 위 행 = 3 × 1 사무실. 2026-12-11 ~ 12-15는 위 · 오른쪽) — 범위를 size로 계산하지 않는다.
        /// </summary>
        public RectInt StageBounds(int stage)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var placement in modules)
            {
                if (placement.stage < 1 || placement.stage > stage) continue;
                foreach (var cell in GetCells(placement))
                {
                    minX = Mathf.Min(minX, cell.x); maxX = Mathf.Max(maxX, cell.x);
                    minY = Mathf.Min(minY, cell.y); maxY = Mathf.Max(maxY, cell.y);
                }
            }
            return minX > maxX ? new RectInt(1, 1, 0, 0) : new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        /// <summary>배치가 차지하는 칸들 (x = 열, y = 행). 회전을 반영한다.</summary>
        public static List<Vector2Int> GetCells(ModulePlacement placement)
        {
            var size = RotatedSize(placement.module != null ? placement.module.Size : Vector2Int.one, placement.rotation);
            var cells = new List<Vector2Int>(size.x * size.y);
            for (var r = 0; r < size.y; r++)
            for (var c = 0; c < size.x; c++)
                cells.Add(new Vector2Int(placement.column + c, placement.row + r));
            return cells;
        }

        /// <summary>칸 (행, 열)의 중심 월드 좌표.</summary>
        public Vector3 CellCenter(int row, int column) => new(column * cellSize, 0f, -(row - 1) * cellSize);

        /// <summary>회전을 반영한 모듈 크기 (칸).</summary>
        public static Vector2Int RotatedSize(Vector2Int size, int rotation)
            => Mathf.Abs(rotation / 90) % 2 == 1 ? new Vector2Int(size.y, size.x) : size;

        public static Quaternion GetRotation(ModulePlacement placement) => Quaternion.Euler(0f, placement.rotation, 0f);

        /// <summary>모듈 루트가 놓일 위치 (차지하는 칸들의 중심).</summary>
        public Vector3 GetModuleCenter(ModulePlacement placement, Vector2Int moduleSize)
        {
            var size = RotatedSize(moduleSize, placement.rotation);
            return CellCenter(placement.row, placement.column)
                   + new Vector3((size.x - 1) * 0.5f * cellSize, 0f, -(size.y - 1) * 0.5f * cellSize);
        }
    }
}

using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 씬의 부지 (GDD 4.1, 4.2). SiteLayout config대로 붙은 땅 칸(모듈)을 관리한다.
    /// 아직 안 연 칸에는 아무것도 없고(보이지 않음 · 들어갈 수 없음), 열면(Unlock) 모듈 프리팹이 팝 연출과 함께 나타난다.
    /// 플레이어 · 알바는 열린 칸 안에서만 움직인다 (IsAreaWalkable).
    /// </summary>
    public sealed class SiteGrid : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Serializable]
        public sealed class Entry
        {
            public string id;
            [Tooltip("붙어 있는 모듈. 잠겨 있으면 비어 있다")] public SiteModule instance;
        }

        [SerializeField] List<Entry> entries = new();

        readonly Subject<string> unlocked = new();
        readonly Subject<Unit> movedSubject = new();
        readonly HashSet<Vector2Int> openCells = new(); // (열, 행)
        SiteLayout layout;

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>땅 칸이 붙을 때마다 그 id를 보낸다 (벽 · 배경 · 길찾기 등). 여러 칸을 열면 칸마다 한 번씩.</summary>
        public Observable<string> OnUnlocked => unlocked;

        /// <summary>놓인 것이 한꺼번에 옮겨졌을 때 (벽 문 자리 · 길찾기 · 알바 길 다시 찾기, GDD 4.2).</summary>
        public Observable<Unit> OnMoved => movedSubject;

        void Awake()
        {
            layout = database.Site;
            Spawn.Resolver?.Inject(gameObject.AddComponent<Visuals.SunShadows>()); // 실시간 바닥 그림자 (원본 2026-12-24, 옛: 구운 그림자 BakedShadows)

            foreach (var entry in entries)
            {
                if (entry.instance != null && layout.TryGetPlacement(entry.id, out var placement)) OpenCells(placement);
            }
            foreach (var placement in layout.Modules)
            {
                if (Find(placement.id) == null) entries.Add(new Entry { id = placement.id }); // 씬을 구운 뒤 config에 늘어난 칸도 열리게
            }
        }

        void OnDestroy()
        {
            unlocked.Dispose();
            movedSubject.Dispose();
        }

        /// <summary>모듈 인스턴스의 배치 id (없으면 null).</summary>
        public string IdOf(SiteModule module)
        {
            foreach (var entry in entries)
            {
                if (entry.instance == module) return entry.id;
            }
            return null;
        }

        /// <summary>땅 칸(모듈) 하나를 깔고 연다 (팝 연출). 이미 열려 있거나 config에 없으면 false.</summary>
        public bool Unlock(string id)
        {
            var entry = Find(id);
            if (entry == null || entry.instance != null) return false;

            if (!layout.TryGetPlacement(id, out var placement))
            {
                GameLog.Warn($"[SiteGrid] '{id}' 배치가 config에 없습니다.", this);
                return false;
            }
            if (placement.module == null)
            {
                GameLog.Warn($"[SiteGrid] '{id}' 모듈 프리팹이 config에 없습니다.", this);
                return false;
            }

            var module = Core.Spawn.Instantiate(placement.module, layout.GetModuleCenter(placement, placement.module.Size), SiteLayout.GetRotation(placement), transform);
            module.name = $"Module_{id}";
            entry.instance = module;
            OpenCells(placement);
            FacilityPop.Play(module.transform, database.Logistics.FacilityPopDuration);
            unlocked.OnNext(id);
            return true;
        }

        /// <summary>
        /// 세이브 불러오기 (M31-9): 그 배치의 모듈을 저장한 칸 · 방향 · 켜짐으로 둔다. 아직 없으면 프리팹으로 만든다(넓힌 땅).
        /// 팝 연출 없음. 모두 끝나면 NotifyMoved를 한 번 부른다.
        /// </summary>
        public void RestoreModule(string id, Vector2Int cell, int yaw, bool active)
        {
            var entry = Find(id);
            if (entry == null) return;
            var position = CellCenter(cell);
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            if (entry.instance == null)
            {
                if (!layout.TryGetPlacement(id, out var placement) || placement.module == null) return;
                var module = Core.Spawn.Instantiate(placement.module, position, rotation, transform);
                module.name = $"Module_{id}";
                entry.instance = module;
                openCells.Add(cell);
                unlocked.OnNext(id);
            }
            else
            {
                entry.instance.transform.SetPositionAndRotation(position, rotation);
                Visuals.PaletteShade.Refresh(entry.instance);
            }
            entry.instance.transform.localScale = Vector3.one;
            entry.instance.gameObject.SetActive(active);
        }

        /// <summary>놓인 것이 한꺼번에 바뀌었다 (땅 넓히기 · 세이브 불러오기) — 길찾기 · 벽이 다시 맞춘다.</summary>
        public void NotifyMoved() => movedSubject.OnNext(Unit.Default);

        /// <summary>월드 위치 → 칸 (x = 열, y = 행).</summary>
        public Vector2Int WorldToCell(Vector3 worldPosition)
        {
            var size = layout.CellSize;
            return new Vector2Int(Mathf.FloorToInt(worldPosition.x / size + 0.5f), 1 + Mathf.FloorToInt(-worldPosition.z / size + 0.5f));
        }

        /// <summary>칸 중심 월드 위치.</summary>
        public Vector3 CellCenter(Vector2Int cell) => layout.CellCenter(cell.y, cell.x);

        /// <summary>한 칸 길이 (m).</summary>
        public float CellSize => layout.CellSize;

        /// <summary>열린 칸 전체를 감싸는 바닥 사각형 (x · z, 월드). 열린 칸이 없으면 false.</summary>
        public bool TryGetOpenRect(out Rect rect)
        {
            rect = default;
            if (openCells.Count == 0) return false;
            var half = layout.CellSize * 0.5f;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var cell in openCells)
            {
                var c = CellCenter(cell);
                minX = Mathf.Min(minX, c.x - half);
                maxX = Mathf.Max(maxX, c.x + half);
                minZ = Mathf.Min(minZ, c.z - half);
                maxZ = Mathf.Max(maxZ, c.z + half);
            }
            rect = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
            return true;
        }

        /// <summary>모듈의 Y 회전을 90° 단위로 (0 / 90 / 180 / 270).</summary>
        public static int YawOf(SiteModule module) => ((Mathf.RoundToInt(module.transform.eulerAngles.y / 90f) % 4 + 4) % 4) * 90;

        /// <summary>그 위치가 열린 칸 안인가.</summary>
        public bool IsWalkable(Vector3 worldPosition)
        {
            return openCells.Contains(WorldToCell(worldPosition));
        }

        /// <summary>반지름 radius인 원(네 모서리)이 모두 열린 칸 안인가.</summary>
        public bool IsAreaWalkable(Vector3 center, float radius)
            => IsWalkable(center + new Vector3(radius, 0f, radius))
               && IsWalkable(center + new Vector3(radius, 0f, -radius))
               && IsWalkable(center + new Vector3(-radius, 0f, radius))
               && IsWalkable(center + new Vector3(-radius, 0f, -radius));

        /// <summary>칸 (x = 열, y = 행)이 열려 있는가.</summary>
        public bool IsCellOpen(Vector2Int cell) => openCells.Contains(cell);

        /// <summary>열린 칸 전부 (x = 열, y = 행). 벽(SiteWalls)이 바깥 테두리를 찾을 때 쓴다.</summary>
        public IReadOnlyCollection<Vector2Int> OpenedCells => openCells;

        void OpenCells(SiteLayout.ModulePlacement placement)
        {
            foreach (var cell in SiteLayout.GetCells(placement)) openCells.Add(cell);
        }

        Entry Find(string id)
        {
            foreach (var entry in entries)
            {
                if (entry.id == id) return entry;
            }
            return null;
        }
    }
}

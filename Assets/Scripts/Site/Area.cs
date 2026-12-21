using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 공간 하나 (R4-1): 월드 사각형(m) · 구역 종류(데이터) · 놓인 것의 부모(Content) · 방 안쪽 사각형.
    /// 바깥 코드(놓기 · 세이브 · 벨트 · 알바)는 이것만 본다 — 모듈 · 칸(SiteModule · SiteGrid)은 이 공간을 만드는 색인일 뿐.
    /// 위치 · 회전은 그때그때 읽는다 (모듈 재배치 · 팝 중에도 맞게). 만드는 곳 = <see cref="Areas"/>.
    /// </summary>
    public sealed class Area
    {
        const float RoomWallHalf = 0.4f; // 방 벽 두께 절반 (OfficeWall_side 0.8m)

        readonly Areas owner;
        readonly SiteModule module;
        readonly Transform content;

        internal Area(Areas owner, SiteModule module)
        {
            this.owner = owner;
            this.module = module;
            var c = module.transform.Find("Content");
            content = c != null ? c : module.transform;
        }

        internal SiteModule Module => module;
        public bool Alive => module != null;

        /// <summary>배치 id (SiteLayout). 잠긴 · 빠진 공간이면 null.</summary>
        public string Id => owner.IdOf(module);
        public string Name => module.name;
        public Transform Root => module.transform;
        /// <summary>놓인 오브젝트의 부모 — 공간을 옮기면 같이 간다.</summary>
        public Transform Content => content;
        public bool IsOpen => module.gameObject.activeInHierarchy;

        /// <summary>빈 바닥 — 칸 경계 없이 이어지고 무엇이든 놓임 (GDD 4.2 · M53-3).</summary>
        public bool IsOpenFloor => module.Kind == SiteModule.ModuleKind.Empty;
        /// <summary>구역 종류 (데이터: SiteLayout.zone, 옛: id 앞글자). 빈 바닥 = Empty.</summary>
        public ObjectZone Zone => IsOpenFloor ? ObjectZone.Empty : owner.ZoneOf(Id);
        /// <summary>놓는 것은 방 벽 안쪽에만 (데이터: SiteLayout.insideWalls, R4-2).</summary>
        public bool InsideWalls => !IsOpenFloor && owner.InsideWallsOf(Id);
        /// <summary>벽으로 둘러싼 방 (사무실 · 휴게실).</summary>
        public bool IsRoom => module.transform.Find("Walls/OfficeWall_side_N") != null;

        /// <summary>바닥 사각형 (월드 XZ, m).</summary>
        public Rect Bounds
        {
            get
            {
                var size = (Vector2)module.Size * owner.CellSize;
                if ((Mathf.RoundToInt(module.transform.eulerAngles.y / 90f) & 1) == 1) size = new Vector2(size.y, size.x);
                var c = module.transform.position;
                return new Rect(c.x - size.x * 0.5f, c.z - size.y * 0.5f, size.x, size.y);
            }
        }

        /// <summary>로컬 반 크기 (회전 전, m).</summary>
        public Vector2 HalfSize => (Vector2)module.Size * (module.CellSize * 0.5f);

        public bool Contains(Vector3 point) => Bounds.Contains(new Vector2(point.x, point.z));

        /// <summary>c가 이 공간 안에 놓인 것인가.</summary>
        public bool Owns(Component c) => c != null && c.GetComponentInParent<SiteModule>(true) == module;

        /// <summary>공간 안 기능 (꺼진 것 포함). 캐시하지 않는다 — 하차 · 상차 칸 · 지게차 구역은 놓는 오브젝트라 붙고 빠진다.</summary>
        public T Find<T>() where T : Component => module.GetComponentInChildren<T>(true);
        public Logistics.InboundBay Inbound => Find<Logistics.InboundBay>();
        public Logistics.OutboundBay Outbound => Find<Logistics.OutboundBay>();
        public Staff.ForkliftYard Yard => Find<Staff.ForkliftYard>();
        public RoomFloor Floor => Find<RoomFloor>();
        /// <summary>하차 또는 상차 칸 (주차장이 붙는 공간).</summary>
        public bool HasBay => Inbound != null || Outbound != null;

        /// <summary>
        /// 방 안쪽 바닥 네모 (월드 XZ). 네 옆벽 `OfficeWall_side_*`(문 벽 제외) 중 켜진 벽은 벽 안쪽 면, 꺼진 벽(외벽에 붙은 변 — GDD: 바깥 벽까지 놓음)은 공간 끝.
        /// 옆벽이 4개가 아니면 false (방 벽 없는 공간).
        /// </summary>
        public bool TryRoomRect(out Rect room)
        {
            var bounds = Bounds;
            float minX = bounds.xMin, maxX = bounds.xMax, minZ = bounds.yMin, maxZ = bounds.yMax;
            var center = bounds.center;
            var count = 0;
            foreach (var filter in module.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("OfficeWall_side_") || filter.name.EndsWith("_door") || filter.sharedMesh == null) continue;
                count++;
                if (!filter.gameObject.activeInHierarchy) continue; // 꺼진 벽 = 그 변은 공간 끝까지
                var c = filter.transform.TransformPoint(filter.sharedMesh.bounds.center);
                if (Mathf.Abs(c.x - center.x) > Mathf.Abs(c.z - center.y))
                {
                    if (c.x > center.x) maxX = c.x - RoomWallHalf;
                    else minX = c.x + RoomWallHalf;
                }
                else if (c.z > center.y) maxZ = c.z - RoomWallHalf;
                else minZ = c.z + RoomWallHalf;
            }
            // 벽 안쪽 면(예: 44.05)은 격자선(44)에서 0.05 안 — 그대로면 벽 안 가장자리 한 줄이 막혀 가까운 격자선에 맞춘다 (2026-12-13 사용자)
            static float Grid(float v) => Mathf.Round(v / ObjectDefinition.Cell) * ObjectDefinition.Cell; // 배치 격자 (CellSize는 구역 칸)
            room = Rect.MinMaxRect(Grid(minX), Grid(minZ), Grid(maxX), Grid(maxZ));
            return count >= 4 && room.width > 0f && room.height > 0f;
        }
    }
}

using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 배치 화면 — [적용] · [되돌리기] · 동선 검사 (M31-5 3단계, GDD 19b 2026-11-30).
    /// [적용] = 필수 오브젝트가 모두 놓였고 동선이 안 막혔으면 반영: 뺀 것은 지우고(남은 상자 삭제), A* 격자를 다시 굽고, 알바는 다시 판단, 장 확장 발판은 저금통 앞으로.
    /// [되돌리기] = 새로 꺼낸 것은 보관함으로, 옮긴 것은 원래 자리로, 뺀 것은 다시 켜고 보관함에서 뺀다.
    /// 동선 = 0.5m 격자에서 사람이 설 수 있는 가장 큰 덩어리(열린 모듈 − 오브젝트 몸체(작업 줄 빼고) − 벨트, 사람 반지름만큼 키움)에 작업 존이 닿는가.
    /// 시작할 때 닿던 존과 오브젝트의 존이 하나라도 안 닿게 되면 막힘 (옛 벨트 설치 길 검사와 같은 방식 — 벨트 쪽은 2026-12-14 삭제).
    /// </summary>
    public sealed partial class ObjectPlacer
    {
        const float WalkStep = 0.5f;

        HashSet<InteractionZone> reachableBefore = new();
        readonly List<Rect> blockedRects = new(); // [적용]이 막혔을 때 알바가 못 가게 된 작업 자리 (빨갛게 깜빡, 2026-12-02)

        bool HasChanges => edits.Count > 0;

        /// <summary>바뀐 것을 반영한다. 막히면(필수 빠짐 · 동선) false — 그대로 두고 안내.</summary>
        bool Apply()
        {
            if (!HasChanges)
            {
                Hint("바뀐 것이 없어요");
                return false;
            }
            foreach (var definition in Catalog.Objects)
            {
                if (!definition.required || PlacedObject.CountPlaced(definition.id) > 0 || GameManager.Instance.Objects.CountAll(definition.id) == 0) continue; // 빼서 보관함에 있을 때만 (방을 아직 안 지었으면 컴퓨터도 없음, M46-3)
                Hint($"필수 오브젝트 {definition.displayName}이(가) 빠져 있어요", true);
                return false;
            }
            if (RouteBlocked(out var blocked))
            {
                Hint("동선을 막을 수 없어요 — 빨갛게 깜빡이는 작업 자리에 갈 수 없어요", true);

                if (blocked != null) rig.PanTopDown(Camera.main.WorldToScreenPoint(blocked.transform.position), new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                return false;
            }

            // A* 격자: 옮긴 오브젝트의 전 · 후 자리 둘레를 다시 굽는다
            var points = new List<Vector3>();
            foreach (var edit in edits)
            {
                points.Add(edit.position);
                if (edit.obj != null) points.Add(edit.obj.transform.position);
            }
            foreach (var edit in edits)
            {
                if (!edit.removed || edit.obj == null) continue;
                if (edit.obj.TryGetComponent<Shelf>(out var shelf)) shelf.ClearCargo(); // 남은 상자는 삭제 (GDD 19b)
                if (edit.obj.TryGetComponent<SharedStorage>(out var storage)) storage.ClearCargo();
                Destroy(edit.obj.gameObject);
            }
            edits.Clear();
            blockedRects.Clear();
            Select(null);
            StaffNav.NotifyObstacleChanged(points, 3f);
            foreach (var worker in StaffWorker.All) worker.Replan();
            if (StaffService.Instance != null) StaffService.Instance.MarkSlotsDirty(); // 선반 수 = 보관 자리 수 (M53-5)
            if (SiteExpansion.Instance != null) SiteExpansion.Instance.MovePadToPiggy();
            reachableBefore = ReachableZones();
            Reshadow();
            Hint("적용했어요");
            GameSave.PlacementSaved(save, "object");
            return true;
        }

        void Revert()
        {
            var inventory = GameManager.Instance.Objects;
            for (var i = edits.Count - 1; i >= 0; i--)
            {
                var edit = edits[i];
                if (edit.obj == null) continue;
                if (edit.isNew)
                {
                    inventory?.Add(edit.obj.Id, edit.obj.Stage);
                    Destroy(edit.obj.gameObject);
                    continue;
                }
                if (edit.removed)
                {
                    inventory?.Take(edit.obj.Id, edit.obj.Stage);
                    edit.obj.gameObject.SetActive(true);
                }
                edit.obj.transform.SetParent(edit.parent, true);
                edit.obj.transform.SetPositionAndRotation(edit.position, edit.rotation);
                Visuals.PaletteShade.Refresh(edit.obj);
            }
            edits.Clear();
            blockedRects.Clear();
            Select(null);
            WallDoor.MarkDirty(); // 되돌린 벽 문 자리 (M53-7)
            Reshadow();
        }

        /// <summary>시작할 때 닿던 존 · 오브젝트의 존 중 지금 못 가는 것이 있나. blocked = 첫 존 (카메라), 전부는 blockedRects (빨갛게).</summary>
        bool RouteBlocked(out InteractionZone blocked)
        {
            var after = ReachableZones();
            blocked = null;
            blockedRects.Clear();
            foreach (var zone in InteractionZone.Active)
            {
                if (!Counts(zone)) continue;
                var needed = reachableBefore.Contains(zone) || zone.GetComponentInParent<PlacedObject>() != null;
                if (!needed || after.Contains(zone)) continue;
                blocked ??= zone;
                blockedRects.Add(zone.WorldRect);
            }
            return blocked != null;
        }

        // 방 컴퓨터(ContractPC)도 센다 — 알바는 안 가도 플레이어는 닿아야 한다 (2026-12-08 사용자)
        static bool Counts(InteractionZone zone) => zone != null && zone.isActiveAndEnabled && !(zone is PurchasePad);

        /// <summary>놓기 판정에서 작업 자리를 칸 단위로 지키지 않는 존 — 구매 발판, 방 컴퓨터(ContractPC: 알바는 안 가고, 플레이어가 닿는지는 [적용] 동선 검사만, 2026-12-08 사용자).</summary>
        static bool Unguarded(InteractionZone zone) => zone is PurchasePad || zone is Contracts.ContractPC;

        // ── 디버그 [최종 형태] (2026-12-03) ─────────────────────

        static readonly float[] FillYaws = { 0f, 180f, 90f, 270f };

        /// <summary>
        /// 디버그 [최종 형태]: 열린 칸(빈 바닥 포함, M53-10)마다 1m 칸을 훑으며 ids를 돌아가며 놓는다 (id마다 counts개까지, 돈 없음 · 보관함에 있으면 거기서 꺼냄).
        /// 판정은 배치 화면과 같은 CanPlaceAt, 놓을 때마다 동선 검사 — 닿던 작업 자리나 새 오브젝트의 작업 자리에 못 가게 되면 도로 뺀다. 벽 오브젝트는 그 줄 벽에 붙임. only = 그 구역에만. 놓은 수.
        /// </summary>
        public static int DebugFill(IReadOnlyList<string> ids, IReadOnlyList<int> counts, SiteModule only = null, bool fromEnd = false)
        {
            var grid = SiteGrid.Instance;
            if (grid == null || ids.Count == 0) return 0;
            var inventory = GameManager.Instance.Objects;
            var definitions = new ObjectDefinition[ids.Count];
            var left = new int[ids.Count];
            for (var i = 0; i < ids.Count; i++)
            {
                definitions[i] = Catalog.Get(ids[i]);
                left[i] = definitions[i] != null && definitions[i].prefab != null ? counts[i] - PlacedObject.CountPlaced(ids[i]) : 0;
            }
            // 막 지은 구역은 팝(크기 0부터) 중 — 크기 0 부모 아래로는 놓을 수 없고 작업 자리 사각형도 틀어진다
            foreach (var entry in grid.Entries)
            {
                if (entry.instance != null) entry.instance.transform.DOKill(true);
            }
            var reachable = ReachableZones();
            int placed = 0, next = 0;
            var entries = new List<SiteGrid.Entry>(grid.Entries);
            if (fromEnd) entries.Reverse(); // 반대 끝부터 (휴게 오브젝트를 지게차와 떨어뜨림, 2026-12-16)
            foreach (var entry in entries)
            {
                var module = entry.instance;
                if (module == null || only != null && module != only || !module.gameObject.activeInHierarchy) continue;
                var zone = ZoneOf(module);
                var rect = ModuleRect(module);
                for (var zi = 0; zi < (int)rect.height; zi++) // [최종 형태]는 1m 걸음으로 충분 (빠르게)
                {
                    var z = fromEnd ? rect.yMax - 0.5f - zi : rect.yMin + 0.5f + zi;
                    for (var xi = 0; xi < (int)rect.width; xi++)
                    {
                        var x = fromEnd ? rect.xMax - 0.5f - xi : rect.xMin + 0.5f + xi;
                        for (var k = 0; k < ids.Count; k++)
                        {
                            var i = (next + k) % ids.Count;
                            // 구역이 안 맞는 것은 판정 전에 거른다 (CanPlaceAt을 다 돌리면 15초 — 2026-12-03). 빈 바닥은 무엇이든 (M53-3)
                            if (left[i] <= 0 || zone != ObjectZone.Empty && (definitions[i].zones & zone) == 0 || !TryFill(definitions[i], module, new Vector3(x, 0f, z), ref reachable)) continue;
                            inventory?.Take(ids[i]);
                            left[i]--;
                            placed++;
                            next = i + 1; // 색을 고르게 섞는다
                            break;
                        }
                    }
                }
            }
            Reshadow();
            return placed;
        }

        /// <summary>[최종 형태] 정해진 자리에 하나 (M54 분류 작업대): 못 놓으면 null. 동선 검사는 뒤에 오는 DebugFill이 한다.</summary>
        public static GameObject DebugPlaceAt(string id, Vector3 point, float yaw)
        {
            var definition = Catalog.Get(id);
            if (definition == null || definition.prefab == null) return null;
            var center = Snap(definition, point, RotatedSize(definition, yaw));
            var module = ModuleAt(center);
            if (module == null || !CanPlaceAt(definition, null, center, yaw, out _)) return null;
            var go = Core.Spawn.Instantiate(definition.prefab, center, Quaternion.Euler(0f, yaw, 0f), ContentOf(module));
            if (ZonesOverlap(go.transform))
            {
                go.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
                Destroy(go);
                return null;
            }
            GameManager.Instance.Objects?.Take(id);
            return go;
        }

        /// <summary>added의 작업 존이 다른 존과 겹치나 (몸체 밖으로 나온 존 — 분류 작업대 색 라인 · 작업대 앞). 맞닿는 것은 괜찮음.</summary>
        static bool ZonesOverlap(Transform added)
        {
            foreach (var mine in added.GetComponentsInChildren<InteractionZone>())
            {
                var r = mine.WorldRect;
                var inner = Rect.MinMaxRect(r.xMin + 0.01f, r.yMin + 0.01f, r.xMax - 0.01f, r.yMax - 0.01f);
                foreach (var other in InteractionZone.Active)
                {
                    if (!other.transform.IsChildOf(added) && other.WorldRect.Overlaps(inner)) return true;
                }
            }
            return false;
        }

        static bool TryFill(ObjectDefinition definition, SiteModule module, Vector3 point, ref HashSet<InteractionZone> reachable)
        {
            var mounted = definition.mount != WallMount.None;
            foreach (var yaw in mounted ? new[] { MountYaw(definition) } : FillYaws)
            {
                Vector3 center;
                if (mounted)
                {
                    if (!FindWallSpot(definition, point, out center)) continue; // 벽 오브젝트 = 그 줄 바깥 벽 (M53-10)
                }
                else
                {
                    center = Snap(definition, point, RotatedSize(definition, yaw));
                    if (!CanPlaceAt(definition, null, center, yaw, out _)) continue;
                }
                var go = Core.Spawn.Instantiate(definition.prefab, center, Quaternion.Euler(0f, yaw, 0f), ContentOf(ModuleAt(center) ?? module));
                var after = ReachableZones();
                if (!LosesZone(reachable, after, go.transform))
                {
                    reachable = after;
                    return true;
                }
                go.SetActive(false); // Destroy는 프레임 끝 — 바로 목록(PlacedObject.All · InteractionZone.Active)에서 빠지게
                Destroy(go);
            }
            return false;
        }

        /// <summary>전에 닿던 존이나 added의 존 중 이제 못 가는 것이 있나.</summary>
        static bool LosesZone(HashSet<InteractionZone> before, HashSet<InteractionZone> after, Transform added)
        {
            foreach (var zone in InteractionZone.Active)
            {
                if (Counts(zone) && !after.Contains(zone) && (before.Contains(zone) || zone.transform.IsChildOf(added))) return true;
            }
            return false;
        }

        /// <summary>사람이 설 수 있는 가장 큰 덩어리에 닿는 작업 존.</summary>
        static HashSet<InteractionZone> ReachableZones()
        {
            var reached = new HashSet<InteractionZone>();
            var grid = SiteGrid.Instance;
            if (grid == null) return reached;
            var open = new List<Rect>();
            foreach (var entry in grid.Entries)
            {
                if (entry.instance != null && entry.instance.gameObject.activeInHierarchy) open.Add(ModuleRect(entry.instance));
            }
            if (open.Count == 0) return reached;
            var area = open[0];
            foreach (var r in open) area = Rect.MinMaxRect(Mathf.Min(area.xMin, r.xMin), Mathf.Min(area.yMin, r.yMin), Mathf.Max(area.xMax, r.xMax), Mathf.Max(area.yMax, r.yMax));

            var radius = GameManager.Instance.Database.Logistics.BeltWalkerRadius;
            var blockers = new List<Rect>();
            foreach (var placed in PlacedObject.All)
            {
                if (Catalog.Get(placed.Id) is { mount: not WallMount.None }) continue; // 하차 · 상차 오브젝트는 옛 모듈처럼 팔레트 · 작업 자리 위를 걷는다 (M53-7)
                var body = BodyOf(placed);
                // ㄷ자 선반 (M45-6): 몸체 8 × 8 안쪽(작업 자리)은 걸을 수 있다 — 모델 조각 충돌체만 막음.
                // 분류 작업대(M54)도 같음: 10 × 10 안 통로 · 작업 자리는 걷고 분류대 모델만 막음 (몸체 전체로 막으면 제 작업 자리에 못 가 '동선을 막을 수 없어요')
                if (placed.TryGetComponent<Shelf>(out _) || placed.TryGetComponent<SortColorCells>(out _))
                {
                    foreach (var col in placed.GetComponentsInChildren<BoxCollider>())
                    {
                        if (col.isTrigger) continue;
                        var b = col.bounds;
                        blockers.Add(Rect.MinMaxRect(b.min.x - radius, b.min.z - radius, b.max.x + radius, b.max.z + radius));
                    }
                    continue;
                }
                if (body.width > 0f && body.height > 0f) blockers.Add(Rect.MinMaxRect(body.xMin - radius, body.yMin - radius, body.xMax + radius, body.yMax + radius));
            }
            foreach (var belt in ConveyorBelt.All) ConveyorBelt.BlockRects(belt.Points, radius, blockers);

            var nx = Mathf.CeilToInt(area.width / WalkStep);
            var nz = Mathf.CeilToInt(area.height / WalkStep);
            var free = new bool[nx * nz];
            Vector2 CellPoint(int x, int z) => new(area.xMin + (x + 0.5f) * WalkStep, area.yMin + (z + 0.5f) * WalkStep);
            for (var z = 0; z < nz; z++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var p = CellPoint(x, z);
                    var ok = false;
                    foreach (var r in open) ok |= r.Contains(p);
                    free[z * nx + x] = ok;
                }
            }
            // 장애물은 덮는 칸만 본다 (칸마다 모든 장애물을 돌면 [최종 형태] 자동 배치에서 한 번 10ms — 2026-12-03)
            foreach (var b in blockers)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt((b.xMin - area.xMin) / WalkStep) - 1);
                var x1 = Mathf.Min(nx - 1, Mathf.CeilToInt((b.xMax - area.xMin) / WalkStep));
                var z0 = Mathf.Max(0, Mathf.FloorToInt((b.yMin - area.yMin) / WalkStep) - 1);
                var z1 = Mathf.Min(nz - 1, Mathf.CeilToInt((b.yMax - area.yMin) / WalkStep));
                for (var z = z0; z <= z1; z++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        if (b.Contains(CellPoint(x, z))) free[z * nx + x] = false;
                    }
                }
            }

            // 가장 큰 덩어리 (4방향)
            var labels = new int[free.Length];
            System.Array.Fill(labels, -1);
            var queue = new Queue<int>();
            int best = -1, bestSize = 0, label = 0;
            for (var i = 0; i < free.Length; i++)
            {
                if (!free[i] || labels[i] >= 0) continue;
                var size = 0;
                labels[i] = label;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    size++;
                    var cx = c % nx;
                    var cz = c / nx;
                    void Visit(int n)
                    {
                        if (!free[n] || labels[n] >= 0) return;
                        labels[n] = label;
                        queue.Enqueue(n);
                    }
                    if (cx > 0) Visit(c - 1);
                    if (cx < nx - 1) Visit(c + 1);
                    if (cz > 0) Visit(c - nx);
                    if (cz < nz - 1) Visit(c + nx);
                }
                if (size > bestSize)
                {
                    bestSize = size;
                    best = label;
                }
                label++;
            }

            foreach (var zone in InteractionZone.Active)
            {
                if (!Counts(zone)) continue;
                var rect = zone.WorldRect;
                // 방 컴퓨터 작업 자리는 제 책상 몸체(+반경) 안에 다 들어가 있다 — 1m 넓혀 책상 바로 옆에 설 수 있으면 닿는 것으로 (2026-12-08)
                if (zone is Contracts.ContractPC) rect = Rect.MinMaxRect(rect.xMin - 1f, rect.yMin - 1f, rect.xMax + 1f, rect.yMax + 1f);
                var x0 = Mathf.Max(0, Mathf.FloorToInt((rect.xMin - area.xMin) / WalkStep));
                var x1 = Mathf.Min(nx - 1, Mathf.FloorToInt((rect.xMax - area.xMin) / WalkStep));
                var z0 = Mathf.Max(0, Mathf.FloorToInt((rect.yMin - area.yMin) / WalkStep));
                var z1 = Mathf.Min(nz - 1, Mathf.FloorToInt((rect.yMax - area.yMin) / WalkStep));
                var touches = false;
                for (var z = z0; z <= z1 && !touches; z++)
                {
                    for (var x = x0; x <= x1 && !touches; x++) touches = labels[z * nx + x] == best;
                }
                if (touches) reached.Add(zone);
            }
            return reached;
        }
    }
}

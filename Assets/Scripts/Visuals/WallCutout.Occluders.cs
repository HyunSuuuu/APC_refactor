using System.Collections.Generic;
using APC.Data;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 벽이 아닌 오브젝트의 구멍 (2026-12-28 사용자): 플레이어를 가리는 것은 선반 · 나무 · 쌓인 상자 · 상하차 출구 · 간판 · 기차 · 방(사무실 · 휴게실) 안 오브젝트만 빼고 모두 — 건물 · 대포 · 작업대 · 장식 · 트럭 · 벨트.
    /// 벽 · 기둥 · 가로등은 이름으로 찾는 스캔(WallCutout.cs), 사무실 방 벽은 SiteWalls가 맡는다.
    /// 구멍과 겹칠 때만 재질 사본을 끼운다(`CutShelf`). 뺄 것은 `Excluded` 한 곳에서 정한다.
    /// </summary>
    public sealed partial class WallCutout
    {
        const float CheckInterval = 0.1f; // 초, 실제 시간
        static readonly ProfilerMarker GatherMarker = new("Cutout.Gather"), CheckMarker = new("Cutout.Check");

        [Inject] CargoPool cargoPool;
        [Inject] StaffService staffService;

        // 덩어리(부지 칸 · 씬 맨 위 오브젝트)마다 가릴 수 있는 렌더러. 트럭 · 산 물건이 드나들어 매 프레임 한 덩어리씩 다시 모은다
        readonly Dictionary<Transform, List<Renderer>> occluders = new();
        readonly List<Transform> units = new();
        readonly List<GameObject> sceneRoots = new();
        readonly List<Renderer> found = new();
        readonly HashSet<Renderer> holed = new(); // 여기서 구멍을 켠 것
        int nextUnit;
        float nextCheck;

        void UpdateOccluders()
        {
            if (siteGrid == null || cutoutMaterial == null) return;
            using (GatherMarker.Auto())
            {
                if (nextUnit >= units.Count) ListUnits();
                if (nextUnit < units.Count) Gather(units[nextUnit++]);
            }
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            using var _ = CheckMarker.Auto();

            foreach (var list in occluders.Values)
                foreach (var r in list)
                {
                    if (r == null) continue;
                    var cut = r.enabled && r.gameObject.activeInHierarchy && Covers(r.bounds);
                    if (cut ? holed.Add(r) : holed.Remove(r)) CutShelf(r, cut);
                }
            UpdateCaps();
            if (cargoPool == null) return;
            foreach (var drawn in cargoPool.Drawn) // 벨트 위 상자는 CargoRenderer가 따로 그린다. 쌓인 더미(CargoPile)는 안 뚫음
                if (drawn is ConveyorBelt belt && belt != null) belt.Holed = Covers(BoundsOf(belt));
        }

        readonly HashSet<PlacedObject> cutBuildings = new();
        readonly Dictionary<PlacedObject, MeshRenderer> caps = new(); // 건물 → 단면 판 (없으면 null)

        /// <summary>구멍이 뚫린 건물만 단면 판을 켠다.</summary>
        void UpdateCaps()
        {
            cutBuildings.Clear();
            foreach (var r in holed)
                if (r != null && r.GetComponentInParent<PlacedObject>() is { } building) cutBuildings.Add(building);
            foreach (var building in cutBuildings)
                if (!caps.ContainsKey(building)) caps[building] = CutoutCap.Create(building, baseHeight);
            foreach (var (building, cap) in caps)
                if (cap != null) cap.enabled = cutBuildings.Contains(building);
        }

        static Bounds BoundsOf(ConveyorBelt belt)
        {
            var bounds = new Bounds(belt.Points[0], Vector3.zero);
            foreach (var p in belt.Points) bounds.Encapsulate(p);
            bounds.Expand(new Vector3(1f, 3f, 1f));
            return bounds;
        }

        void ListUnits()
        {
            nextUnit = 0;
            units.Clear();
            var grid = siteGrid.transform;
            foreach (Transform child in grid)
            {
                if (child.name is "Background" or "Walls") continue; // 이름 스캔 · SiteWalls가 맡음 (배경은 렌더러 1만 개)
                if (child.TryGetComponent<SiteModule>(out var module) && SiteWalls.IsRoom(module)) continue; // 방 안 오브젝트 · 매달린 간판은 안 뚫음 (2026-12-28 사용자)
                units.Add(child);
            }
            gameObject.scene.GetRootGameObjects(sceneRoots);
            foreach (var root in sceneRoots)
            {
                if (!grid.IsChildOf(root.transform)) units.Add(root.transform);
                else
                    foreach (Transform child in root.transform)
                        if (child != grid) units.Add(child);
            }
            units.RemoveAll(u => u == transform || (cargoPool != null && u == cargoPool.transform) || (staffService != null && u == staffService.transform));
            stale.Clear();
            foreach (var r in holed)
                if (r == null) stale.Add(r);
            foreach (var r in stale)
            {
                holed.Remove(r);
                originals.Remove(r);
            }
            foreach (var gone in new List<Transform>(occluders.Keys))
                if (gone == null) occluders.Remove(gone);
            foreach (var gone in new List<PlacedObject>(caps.Keys))
                if (gone == null) caps.Remove(gone);
        }

        void Gather(Transform unit)
        {
            if (unit == null) return;
            if (!occluders.TryGetValue(unit, out var list)) occluders[unit] = list = new();
            foreach (var r in list) // 칸 사이로 옮겨 간 것(풀로 돌아간 트럭 등)은 원래 재질로 돌려놓고 새로 모은다
                if (r != null && !r.transform.IsChildOf(unit) && holed.Remove(r)) CutShelf(r, false);
            list.Clear();
            unit.GetComponentsInChildren(found);
            foreach (var r in found)
                if (holed.Contains(r) || (!originals.ContainsKey(r) && !Excluded(r))) list.Add(r);
        }

        /// <summary>구멍을 뚫지 않는 것 (방 안은 `ListUnits`에서 통째로 뺀다): 선반, 나무, 간판, 기차, 상하차 출구(`WallFadeTarget`이 Keep 비트를 켬), 캐릭터(플레이어 · 알바), 옮기는 중인 상자, 글자 · 효과 · 그림, 밑동(0.4m)보다 낮은 것, 컷아웃이 없는 셰이더. 벽은 다른 쪽이 맡는다.</summary>
        bool Excluded(Renderer r)
        {
            if (r is not (MeshRenderer or SkinnedMeshRenderer) || r.TryGetComponent<TMP_Text>(out _)) return true;
            if ((r.renderingLayerMask & KeepLayerBit) != 0 || r.bounds.max.y <= baseHeight || !CanCut(r.sharedMaterial) || IsWall(r.transform) || IsSign(r.transform)) return true;
            if (r is SkinnedMeshRenderer && r.GetComponentInParent<TruckRig>() == null) return true; // 스킨 모델 = 트럭 아니면 캐릭터
            if (r.name == BoneSkin.ChildName) return true; // 본 베이킹한 알바
            if (r.GetComponentInParent<Shelf>() != null || r.GetComponentInParent<Cargo>() != null) return true;
            if (r.GetComponentInParent<Rail.TrainService>() != null) return true; // 기관차 · 짐칸 (역 건물은 뚫음)
            if (r.GetComponentInParent<PlacedObject>() is { Id: CenterMap.Crane or CenterMap.Workbench }) return true; // 2026-12-30 사용자
            for (var t = r.transform.parent; t != null; t = t.parent)
                if (t.name == "Walls") return true; // 사무실 방 벽 (SiteWalls.ShowOfficeWalls)
            for (var t = r.transform; t != null; t = t.parent)
                if (t.name.StartsWith("tree_", System.StringComparison.OrdinalIgnoreCase)) return true; // 나무 장식 (모델 이름)
            return false;
        }

        bool CanCut(Material m) => m != null && CutoutCopy(m) != m;
    }
}

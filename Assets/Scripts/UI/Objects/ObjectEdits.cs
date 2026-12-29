using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 이번 배치 화면에서 건드린 오브젝트의 원래 상태 + [적용] · [되돌리기] (R6-3, 옛 ObjectPlacer.Apply · Edit의 edits).
    /// 실제 오브젝트를 바로 움직이고(게임은 멈춤), 처음 건드릴 때 원래 자리를 남긴다.
    /// [적용] = 필수 오브젝트가 모두 놓였고 동선이 안 막혔으면 반영: 뺀 것은 지우고(남은 상자 삭제), A* 격자를 다시 굽고, 알바는 다시 판단, 장 확장 발판은 저금통 앞으로.
    /// [되돌리기] = 새로 꺼낸 것은 보관함으로, 옮긴 것은 원래 자리로, 뺀 것은 다시 켜고 보관함에서 뺀다.
    /// </summary>
    sealed class ObjectEdits
    {
        public sealed class Edit
        {
            public PlacedObject obj;
            public bool isNew;     // 보관함에서 꺼내 놓음
            public int stage;      // 보관함 단계 (새것)
            public Transform parent;
            public Vector3 position;
            public Quaternion rotation;
            public bool removed;   // [빼기] 함 (원래 있던 것은 꺼 둠)

            public bool Changed => isNew || removed || obj != null && (obj.transform.position != position || obj.transform.rotation != rotation); // 눌러 보기만 한 것은 아님
        }

        const float ObstacleReach = 7f; // 가장 큰 건물(12m)의 가운데에서 모서리까지

        readonly List<Edit> edits = new();
        readonly ObjectRules rules;
        readonly ObjectRoutes routes;
        readonly Areas areas;
        readonly Registry<PlacedObject> placedObjects;
        readonly Registry<StaffWorker> staffWorkers;
        readonly ObjectInventory inventory;
        readonly StaffService staffService;
        readonly SiteExpansion siteExpansion;
        readonly GameSave save;
        readonly MonoBehaviour host;

        /// <summary>[적용]이 막혔을 때 알바가 못 가게 된 작업 자리 (빨갛게 깜빡, 2026-12-02).</summary>
        public readonly List<Rect> BlockedRects = new();

        public ObjectEdits(ObjectRules rules, ObjectRoutes routes, Areas areas, Registry<PlacedObject> placedObjects, Registry<StaffWorker> staffWorkers,
            ObjectInventory inventory, StaffService staffService, SiteExpansion siteExpansion, GameSave save, MonoBehaviour host)
        {
            this.rules = rules;
            this.routes = routes;
            this.areas = areas;
            this.placedObjects = placedObjects;
            this.staffWorkers = staffWorkers;
            this.inventory = inventory;
            this.staffService = staffService;
            this.siteExpansion = siteExpansion;
            this.save = save;
            this.host = host;
        }

        public bool HasChanges => edits.Exists(e => e.Changed);

        /// <summary>배치 화면 시작: 기록을 비우고 지금 닿는 작업 자리를 기준으로.</summary>
        public void Begin()
        {
            edits.Clear();
            routes.MarkBefore();
        }

        public Edit Find(PlacedObject obj) => edits.Find(e => e.obj == obj);

        public void Forget(Edit edit) => edits.Remove(edit);

        /// <summary>처음 건드릴 때 원래 자리를 남긴다.</summary>
        public void Remember(PlacedObject obj, bool isNew = false, int stage = 1)
        {
            foreach (var edit in edits)
            {
                if (edit.obj == obj) return;
            }
            edits.Add(new Edit
            {
                obj = obj, isNew = isNew, stage = stage,
                parent = obj.transform.parent, position = obj.transform.position, rotation = obj.transform.rotation,
            });
        }

        /// <summary>보관함에서 꺼낸 하나를 그 자리에 만든다 (단계 되살림 포함).</summary>
        public PlacedObject Spawn(ObjectDefinition definition, int stage, Vector3 position)
        {
            var module = areas.At(position);
            var go = Core.Spawn.Instantiate(definition.prefab, position, Quaternion.Euler(0f, ObjectRules.MountYaw(definition), 0f), module != null ? module.Content : null);
            var placed = go.GetComponent<PlacedObject>();
            Remember(placed, true, stage);
            if (stage > 1 && go.TryGetComponent<Shelf>(out var shelf)) host.StartCoroutine(ApplyStage(shelf, stage));
            if (stage > 1 && go.TryGetComponent<RestSeat>(out var seat)) seat.Stage = stage; // M46-8
            return placed;
        }

        /// <summary>선반은 Start에서 1단계 용량으로 설정되므로 다음 프레임에 단계를 되살린다 (보관함에서 꺼낸 강화 선반).</summary>
        static IEnumerator ApplyStage(Shelf shelf, int stage)
        {
            yield return null;
            if (shelf == null) yield break;
            shelf.Stage = stage;
            shelf.SetCapacity(shelf.CapacityAt(stage));
        }

        /// <summary>바뀐 것을 반영한다. 막히면(바뀐 것 없음 · 필수 빠짐 · 동선) false + 안내 글(warn = 경고 모양) · 못 가게 된 첫 작업 자리.</summary>
        public bool TryApply(out string message, out bool warn, out InteractionZone blocked)
        {
            blocked = null;
            warn = true;
            if (!HasChanges)
            {
                message = "바뀐 것이 없어요";
                warn = false;
                return false;
            }
            foreach (var definition in rules.Catalog.Objects)
            {
                if (!definition.required || placedObjects.CountPlaced(definition.id) > 0 || inventory.CountAll(definition.id) == 0) continue; // 빼서 보관함에 있을 때만 (방을 아직 안 지었으면 컴퓨터도 없음, M46-3)
                message = $"필수 오브젝트 {definition.displayName}이(가) 빠져 있어요";
                return false;
            }
            if (routes.Blocked(BlockedRects, out blocked))
            {
                message = "동선을 막을 수 없어요 — 빨갛게 깜빡이는 작업 자리에 갈 수 없어요";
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
                Discard(edit.obj);
            }
            edits.Clear();
            BlockedRects.Clear();
            Changed(points);
            message = "적용했어요";
            return true;
        }

        /// <summary>[판매]: 저장을 기다리지 않고 이것만 바로 없앤다. 돈은 부른 쪽이 준다.</summary>
        public void Sell(PlacedObject obj)
        {
            var points = new List<Vector3> { obj.transform.position };
            if (Find(obj) is { } edit)
            {
                points.Add(edit.position);
                edits.Remove(edit);
            }
            obj.gameObject.SetActive(false); // Destroy는 프레임 끝
            Discard(obj);
            BlockedRects.Clear();
            Changed(points);
        }

        static void Discard(PlacedObject obj)
        {
            if (obj.TryGetComponent<Shelf>(out var shelf)) shelf.ClearCargo(); // 남은 상자는 삭제 (GDD 4.3)
            if (obj.TryGetComponent<WrapHall>(out var wrapHall)) wrapHall.ClearCargo();
            if (obj.TryGetComponent<SharedStorage>(out var storage)) storage.ClearCargo();
            Object.Destroy(obj.gameObject);
        }

        void Changed(List<Vector3> points)
        {
            StaffNav.NotifyObstacleChanged(points, ObstacleReach);
            foreach (var worker in staffWorkers) worker.Replan();
            if (staffService != null) staffService.MarkSlotsDirty(); // 선반 수 = 보관 자리 수 (M53-5)
            if (siteExpansion != null) siteExpansion.PlacementApplied();
            routes.MarkBefore();
            save?.PlacementSaved("object");
        }

        public void Revert()
        {
            for (var i = edits.Count - 1; i >= 0; i--) Undo(edits[i]);
            edits.Clear();
            BlockedRects.Clear();
            WallDoor.MarkDirty(); // 되돌린 벽 문 자리 (M53-7)
        }

        /// <summary>[취소]: 이 오브젝트와 딸린 하위 건물만 처음대로 (꺼낸 것은 보관함으로). 원래 자리를 다른 것이 차지했으면 그대로 두고 false + 이유.</summary>
        public bool Cancel(PlacedObject obj, List<PlacedObject> family, out string why)
        {
            why = null;
            var edit = Find(obj);
            if (edit == null || !edit.Changed) return true;
            var group = new List<Edit> { edit };
            foreach (var sub in family) if (Find(sub) is { isNew: false } with) group.Add(with);
            if (!edit.isNew)
            {
                // 먼저 돌려놓고 본다 — 하위 건물은 주요 건물이 제자리에 있어야 놓일 수 있다
                var now = group.ConvertAll(e => (e.obj.transform.position, e.obj.transform.rotation));
                foreach (var each in group) each.obj.transform.SetPositionAndRotation(each.position, each.rotation);
                if (!rules.CanStay(obj, group.ConvertAll(e => e.obj).FindAll(o => o != obj), out why))
                {
                    for (var i = 0; i < group.Count; i++) group[i].obj.transform.SetPositionAndRotation(now[i].Item1, now[i].Item2);
                    return false;
                }
            }
            foreach (var each in group)
            {
                Undo(each);
                edits.Remove(each);
            }
            BlockedRects.Clear();
            WallDoor.MarkDirty();
            return true;
        }

        void Undo(Edit edit)
        {
            if (edit.obj == null) return;
            if (edit.isNew)
            {
                inventory?.Add(edit.obj.Id, edit.obj.Stage);
                Object.Destroy(edit.obj.gameObject);
                return;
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
    }
}

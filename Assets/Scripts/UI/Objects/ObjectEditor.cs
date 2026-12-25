using APC.Cameras;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Site;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>편집 동작이 쓰는 씬 값 (ObjectPlacer 인스펙터).</summary>
    readonly struct ObjectEditorView
    {
        public readonly GameObject SelectPanel;
        public readonly Button RemoveButton;
        public readonly Vector2 PanelOffset;
        public readonly int SpotSearch, RotateSearch;
        public readonly float EdgePan, EdgePanSpeed;

        public ObjectEditorView(GameObject selectPanel, Button removeButton, Vector2 panelOffset, int spotSearch, int rotateSearch, float edgePan, float edgePanSpeed)
        {
            SelectPanel = selectPanel;
            RemoveButton = removeButton;
            PanelOffset = panelOffset;
            SpotSearch = spotSearch;
            RotateSearch = rotateSearch;
            EdgePan = edgePan;
            EdgePanSpeed = edgePanSpeed;
        }
    }

    /// <summary>
    /// 배치 화면 편집 동작 (M31-5 2단계, R6-3에서 ObjectPlacer.Edit을 클래스로): 고르기 · 끌기 · 보관함에서 꺼내기 · [확인] · 돌리기 · 빼기.
    /// 판정은 `ObjectRules`, 원래 자리 기록 · 적용은 `ObjectEdits`. 실제 오브젝트를 바로 움직인다(게임은 멈춤).
    /// </summary>
    sealed class ObjectEditor
    {
        readonly ObjectRules rules;
        readonly ObjectEdits edits;
        readonly Registry<PlacedObject> placedObjects;
        readonly ObjectInventory inventory;
        readonly ObjectEditorView view;
        readonly System.Action<string, bool> hint;

        const int YardSearch = 20; // 작업장 땅 전체에서 자리를 찾는다 (m)

        Vector3 dragOffset;
        Vector3 lastValid; // 끄는 중 마지막으로 놓을 수 있던 자리 — 못 놓는 곳에서 떼면 여기로 (3단계: 못 놓는 배치는 미리 막음)

        public ObjectEditor(ObjectRules rules, ObjectEdits edits, Registry<PlacedObject> placedObjects, ObjectInventory inventory, ObjectEditorView view,
            System.Action<string, bool> hint)
        {
            this.rules = rules;
            this.edits = edits;
            this.placedObjects = placedObjects;
            this.inventory = inventory;
            this.view = view;
            this.hint = hint;
        }

        public CameraRig Rig { get; set; }
        public PlacedObject Selected { get; private set; }
        public bool DraggingObject { get; private set; }
        ObjectCatalog Catalog => rules.Catalog;

        /// <summary>배치 화면 시작 · 끝: 고른 것 · 끌기를 비운다.</summary>
        public void Reset()
        {
            Selected = null;
            DraggingObject = false;
        }

        public void End()
        {
            Select(null);
            DraggingObject = false;
            edits.BlockedRects.Clear();
        }

        // ── 고르기 · 끌기 ─────────────────────────────────────

        public void Press(Vector2 screen)
        {
            if (!Rig.ScreenToGround(screen, out var ground)) return;
            var hit = PickAt(ground);
            if (hit == null)
            {
                if (!edits.HasChanges) Select(null); // 확인 안 한 것이 있으면 [확인]이 남게 고른 채로 (2026-12-15)
                return;
            }
            if (hit != Selected && edits.HasChanges && !Apply()) return; // 다른 것을 잡으면 지금 것부터 확인 — 막히면 그대로
            edits.BlockedRects.Clear(); // 오브젝트를 다시 잡으면 막힘 표시를 지운다 (빈 곳 = 화면 이동은 그대로 둠)
            Select(hit);
            DraggingObject = true;
            dragOffset = hit.transform.position - ground;
            dragOffset.y = 0f;
            lastValid = hit.transform.position;
            edits.Remember(hit);
        }

        public void DragTo(Vector2 screen)
        {
            if (Selected == null) return;
            EdgePan(screen);
            if (!Rig.ScreenToGround(screen, out var ground)) return;
            var definition = Catalog.Get(Selected.Id);
            var size = ObjectRules.RotatedSize(definition, Selected.transform.eulerAngles.y);
            var target = ObjectRules.Snap(definition, ground + dragOffset, size);
            if (definition != null && definition.mount != WallMount.None && rules.SnapToWall(definition, target, out var onWall)) target = onWall; // 벽에 붙는 것은 벽을 따라서만 (M53-7)
            target.y = Selected.transform.position.y;
            Selected.transform.position = target;
            if (rules.CanPlace(Selected, target, Selected.transform.eulerAngles.y, out _)) lastValid = target;
        }

        public void EndDrag()
        {
            if (!DraggingObject) return;
            DraggingObject = false;
            if (Selected == null) return;
            var t = Selected.transform;
            var ok = rules.CanPlace(Selected, t.position, t.eulerAngles.y, out var why);
            if (!ok) t.position = lastValid; // 못 놓는 자리 → 마지막으로 놓을 수 있던 자리
            Settle(Selected);
            if (Selected.GetComponentInChildren<WallDoor>() != null) WallDoor.MarkDirty(); // 벽 문 자리가 바뀜 (M53-7)
            if (!ok) hint($"{why} — 원래 자리로 돌렸어요", true);
        }

        /// <summary>놓인 자리의 구역(작업장 작업대면 그 건물)에 딸리게 — 그것을 옮기면 같이 간다.</summary>
        void Settle(PlacedObject placed)
        {
            if (rules.ParentAt(Catalog.Get(placed.Id), placed.transform.position) is { } parent) placed.transform.SetParent(parent, true);
        }

        /// <summary>끄는 손가락이 화면 가장자리면 그쪽으로 카메라를 민다.</summary>
        void EdgePan(Vector2 screen)
        {
            var dir = Vector2.zero;
            if (screen.x < Screen.width * view.EdgePan) dir.x = -1f;
            else if (screen.x > Screen.width * (1f - view.EdgePan)) dir.x = 1f;
            if (screen.y < Screen.height * view.EdgePan) dir.y = -1f;
            else if (screen.y > Screen.height * (1f - view.EdgePan)) dir.y = 1f;
            if (dir == Vector2.zero) return;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Rig.PanTopDown(center + dir * (view.EdgePanSpeed * Time.unscaledDeltaTime), center);
        }

        /// <summary>그 바닥 지점을 차지 칸 안에 둔 오브젝트 (고른 것 먼저, 작은 것 먼저).</summary>
        PlacedObject PickAt(Vector3 ground)
        {
            var point = new Vector2(ground.x, ground.z);
            if (Selected != null && rules.BodyOf(Selected).Contains(point)) return Selected;
            PlacedObject best = null;
            var bestArea = float.MaxValue;
            foreach (var placed in placedObjects)
            {
                if (!rules.Editable(Catalog.Get(placed.Id))) continue;
                var rect = rules.BodyOf(placed);
                if (!rect.Contains(point) || rect.width * rect.height >= bestArea) continue;
                best = placed;
                bestArea = rect.width * rect.height;
            }
            return best;
        }

        public void Select(PlacedObject obj)
        {
            Selected = obj;
            if (view.SelectPanel == null) return;
            view.SelectPanel.SetActive(obj != null);
            if (obj == null) return;
            var definition = Catalog.Get(obj.Id);
            view.RemoveButton.gameObject.SetActive(definition != null && !definition.required); // 필수는 뺄 수 없음
        }

        public void PlaceSelectPanel()
        {
            if (Selected == null || view.SelectPanel == null || !view.SelectPanel.activeSelf) return;
            var screen = Camera.main.WorldToScreenPoint(Selected.transform.position);
            var canvas = view.SelectPanel.GetComponentInParent<Canvas>();
            var scale = canvas != null ? canvas.scaleFactor : 1f;
            var rt = (RectTransform)view.SelectPanel.transform;
            rt.position = (Vector2)screen + view.PanelOffset * scale;
        }

        // ── [적용] · [되돌리기] ────────────────────────────────

        /// <summary>바뀐 것을 반영한다. 막히면 안내하고(동선이면 그 작업 자리로 화면) false.</summary>
        public bool Apply()
        {
            if (!edits.TryApply(out var message, out var warn, out var blocked))
            {
                hint(message, warn);
                if (blocked != null) Rig.PanTopDown(Camera.main.WorldToScreenPoint(blocked.transform.position), new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                return false;
            }
            Select(null);
            hint(message, false);
            return true;
        }

        public void Revert()
        {
            edits.Revert();
            Select(null);
        }

        // ── 보관함에서 꺼내기 · 확인 · 돌리기 · 빼기 ─────────────────

        public void PickCard(string id, int stage)
        {
            var definition = Catalog.Get(id);
            if (definition == null || definition.prefab == null || inventory == null) return;
            if (!Rig.ScreenToGround(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out var center)) return;
            if (rules.Yard != null) center = rules.Yard.Suggest(id); // 건물 앞쪽 빈자리부터
            if (id == ObjectPlacer.HintId && ObjectPlacer.HintRect is { } spot) center = new Vector3(spot.center.x, 0f, spot.center.y); // 튜토리얼 자리 (M56-12)
            if (!rules.FindSpot(definition, center, rules.Yard != null ? YardSearch : view.SpotSearch, out var position))
            {
                hint(rules.Yard != null ? $"작업장 땅에 {definition.displayName}을(를) 놓을 자리가 없어요 — 다른 작업대를 옮겨 자리를 만드세요" : definition.mount != WallMount.None
                    ? $"{ObjectRules.MountName(definition)} 바깥 벽에 {definition.displayName}을(를) 놓을 자리가 없어요 — 벽 근처 바닥으로 화면을 옮기세요"
                    : $"화면 가운데 근처에 {definition.displayName}을(를) 놓을 자리가 없어요 — 놓을 구역으로 화면을 옮기세요", true);
                return;
            }
            if (edits.HasChanges && !Apply()) return; // 꺼내기 전에 지금 것부터 확인
            if (!inventory.Take(id, stage)) return;
            Select(edits.Spawn(definition, stage, position));
            hint("끌어서 옮기고 [확인] · 오브젝트 위 아이콘 = 확인 · 돌리기 · 빼기", false);
        }

        /// <summary>
        /// [확인] (2026-12-15 사용자): 적용하고, 보관함에서 꺼낸 것이었으면 같은 것을 옆에 하나 더 꺼낸다 (연속 배치 — 옛: 카드 한 번에 줄줄이 놓여 2개가 바로 나옴).
        /// 다음 자리 = 오른쪽(+x)으로 열린 바닥 끝까지, 없으면 그 근처 · 벽 오브젝트는 벽을 따라.
        /// </summary>
        public void ConfirmSelected()
        {
            var last = Selected;
            var edit = last != null ? edits.Find(last) : null;
            var chain = edit != null && edit.isNew;
            var stage = edit != null ? edit.stage : 1;
            var id = last != null ? last.Id : null;
            var position = last != null ? last.transform.position : Vector3.zero;
            if (edits.HasChanges)
            {
                if (!Apply()) return;
            }
            else Select(null);
            if (!chain || ObjectPlacer.HintRect != null) return; // 첫 튜토리얼은 하나씩 (M56-12)
            if (rules.Yard != null)
            {
                foreach (var (another, itsStage, _) in inventory.Entries())
                {
                    if (!rules.Editable(another)) continue;
                    PickCard(another.id, itsStage); // 받은 작업대를 다 놓을 때까지 이어서
                    return;
                }
                hint("다 놓았어요 — 끌어서 옮기거나 [닫기]", false);
                return;
            }
            var definition = Catalog.Get(id);
            if (definition == null || inventory == null || inventory.Count(id, stage) == 0) return;
            if (!rules.NextSpot(definition, position, view.SpotSearch, out var next))
            {
                hint($"옆에 {definition.displayName}을(를) 이어 놓을 자리가 없어요 — 카드를 눌러 꺼내세요", true);
                return;
            }
            if (!inventory.Take(id, stage)) return;
            Select(edits.Spawn(definition, stage, next));
            hint($"다음 {definition.displayName} · 남은 {inventory.Count(id, stage)}개 · 옮기고 [확인]", false);
        }

        public void RotateSelected()
        {
            if (Selected == null) return;
            if (Catalog.Get(Selected.Id) is { mount: not WallMount.None })
            {
                hint("벽에 붙는 오브젝트는 돌릴 수 없어요", true);
                return;
            }
            var t = Selected.transform;
            var yaw = Mathf.Round(t.eulerAngles.y / 90f) * 90f + 90f;
            var origin = ObjectRules.Snap(Catalog.Get(Selected.Id), t.position, ObjectRules.RotatedSize(Catalog.Get(Selected.Id), yaw)); // 짝 · 홀 크기가 바뀌면 칸에 다시 맞춤
            origin.y = t.position.y;
            if (!rules.FindRotateSpot(Selected, origin, yaw, view.RotateSearch, out var position, out var why))
            {
                hint($"돌리면 놓을 수 없어요 — {why}", true);
                return;
            }
            edits.Remember(Selected);
            t.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Settle(Selected);
            Visuals.PaletteShade.Refresh(t);
            hint("돌렸어요", false); // 옆으로 옮겨도 안내 안 함 (2026-12-13 사용자)
        }

        public void RemoveSelected()
        {
            if (Selected == null) return;
            var definition = Catalog.Get(Selected.Id);
            if (definition == null || definition.required) return;
            if (!rules.CanRemove(Selected, out var why))
            {
                hint(why, true);
                return;
            }
            edits.Remember(Selected);
            var boxes = (Selected.TryGetComponent<Shelf>(out var shelf) ? shelf.Count.CurrentValue : 0)
                + (Selected.TryGetComponent<SharedStorage>(out var storage) ? storage.Count.CurrentValue : 0)
                + (Selected.TryGetComponent<Workshop.Workstation>(out var station) ? station.CargoCount : 0);
            var stage = Selected.Stage;
            inventory.Add(Selected.Id, stage);
            var edit = edits.Find(Selected);
            if (edit.isNew)
            {
                edits.Forget(edit);
                Object.Destroy(Selected.gameObject);
            }
            else
            {
                edit.removed = true;
                Selected.gameObject.SetActive(false);
            }
            Select(null);
            // [빼기]는 바로 확인 (2026-12-15 — [적용] 버튼이 없어짐). 원래 있던 것은 올라간 상자가 사라진다
            if (edits.HasChanges) Apply();
            hint(boxes > 0 ? $"보관함에 넣었어요 — 올라간 상자 {boxes}개는 사라졌어요" : "보관함에 넣었어요", false);
        }
    }
}

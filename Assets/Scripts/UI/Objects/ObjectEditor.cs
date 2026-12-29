using System.Collections.Generic;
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
        public readonly Button RemoveButton, UpgradeButton, SellButton; // 뒤 둘은 배치 페이지만 (UI 문서 36)
        public readonly Vector2 PanelOffset;
        public readonly int SpotSearch, RotateSearch;
        public readonly float EdgePan, EdgePanSpeed;

        public ObjectEditorView(GameObject selectPanel, Button removeButton, Button upgradeButton, Button sellButton, Vector2 panelOffset, int spotSearch, int rotateSearch, float edgePan, float edgePanSpeed)
        {
            SelectPanel = selectPanel;
            RemoveButton = removeButton;
            UpgradeButton = upgradeButton;
            SellButton = sellButton;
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
        readonly Areas areas;
        readonly Registry<PlacedObject> placedObjects;
        readonly ObjectInventory inventory;
        readonly ObjectEditorView view;
        readonly System.Action<string, bool> hint;
        readonly bool saveLater; // 배치 페이지(UI 문서 35): [배치 저장] 때 한꺼번에 적용 — 옛 화면은 [확인]마다
        readonly DialogUI dialog; // [판매] 확인창
        readonly Wallet wallet;

        List<PlacedObject> family = new(); // 고른 주요 건물과 같이 움직이는 하위 건물 (N1-3)
        PlacedObject checkedFor;           // 아래 판정을 낸 것 · 자리
        Vector3 checkedAt;
        float checkedYaw;
        bool checkedOk;
        Rect? checkedConflict;
        string checkedWhy;
        Vector3 dragOffset;
        Vector2 pressedAt;
        bool dragMoved;
        Vector3 lastValid; // 끄는 중 마지막으로 놓을 수 있던 자리 — 못 놓는 곳에서 떼면 여기로 (3단계: 못 놓는 배치는 미리 막음)

        public ObjectEditor(ObjectRules rules, ObjectEdits edits, Areas areas, Registry<PlacedObject> placedObjects, ObjectInventory inventory, ObjectEditorView view,
            System.Action<string, bool> hint, bool saveLater, DialogUI dialog, Wallet wallet)
        {
            this.saveLater = saveLater;
            this.dialog = dialog;
            this.wallet = wallet;
            this.rules = rules;
            this.edits = edits;
            this.areas = areas;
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
                if (saveLater || !edits.HasChanges) Select(null); // 확인 안 한 것이 있으면 [확인]이 남게 고른 채로 (2026-12-15)
                return;
            }
            if (hit != Selected && !Settle()) return; // 다른 것을 잡으면 지금 것부터 확인 — 막히면 그대로
            edits.BlockedRects.Clear(); // 오브젝트를 다시 잡으면 막힘 표시를 지운다 (빈 곳 = 화면 이동은 그대로 둠)
            Select(hit);
            DraggingObject = true;
            pressedAt = screen;
            dragMoved = false;
            dragOffset = hit.transform.position - ground;
            dragOffset.y = 0f;
            lastValid = hit.transform.position;
            edits.Remember(hit);
            foreach (var sub in family) edits.Remember(sub);
        }

        public void DragTo(Vector2 screen)
        {
            if (Selected == null) return;
            if (!dragMoved && (screen - pressedAt).magnitude < Screen.height * 0.01f) return; // 누르기만 했는데 격자로 튀지 않게
            dragMoved = true;
            EdgePan(screen);
            if (!Rig.ScreenToGround(screen, out var ground)) return;
            var definition = Catalog.Get(Selected.Id);
            var size = ObjectRules.RotatedSize(definition, Selected.transform.eulerAngles.y);
            var target = ObjectRules.Snap(definition, ground + dragOffset, size);
            if (definition != null && definition.mount != WallMount.None && rules.SnapToWall(definition, target, out var onWall)) target = onWall; // 벽에 붙는 것은 벽을 따라서만 (M53-7)
            target.y = Selected.transform.position.y;
            if (target == Selected.transform.position) return;
            MoveSelected(target);
            if (Check(out _, out _)) lastValid = target;
        }

        /// <summary>고른 것을 옮긴다 — 딸린 하위 건물도 같이 (GDD 4.4).</summary>
        void MoveSelected(Vector3 to)
        {
            var by = to - Selected.transform.position;
            Selected.transform.position = to;
            foreach (var sub in family) sub.transform.position += by;
        }

        /// <summary>고른 것이 지금 자리에 놓일 수 있나 (자리가 바뀔 때만 다시 본다 — 하위 건물이 많으면 무겁다).</summary>
        public bool Check(out string why, out Rect? conflict)
        {
            var t = Selected.transform;
            if (checkedFor != Selected || checkedAt != t.position || checkedYaw != t.eulerAngles.y)
            {
                (checkedFor, checkedAt, checkedYaw) = (Selected, t.position, t.eulerAngles.y);
                checkedOk = rules.CanStay(Selected, family, out checkedWhy);
                checkedConflict = rules.HasConflict ? rules.ConflictRect : null;
            }
            why = checkedWhy;
            conflict = checkedConflict;
            return checkedOk;
        }

        public void EndDrag()
        {
            if (!DraggingObject) return;
            DraggingObject = false;
            if (Selected == null || !dragMoved) return;
            var t = Selected.transform;
            var ok = Check(out var why, out _);
            if (!ok) MoveSelected(lastValid); // 못 놓는 자리 → 마지막으로 놓을 수 있던 자리
            Attach(t);
            foreach (var sub in family) Attach(sub.transform);
            if (Selected.GetComponentInChildren<WallDoor>() != null) WallDoor.MarkDirty(); // 벽 문 자리가 바뀜 (M53-7)
            if (!ok) hint($"{why} — 원래 자리로 돌렸어요", true);
        }

        /// <summary>선 칸에 딸리게 — 모듈을 옮기면 같이 감.</summary>
        void Attach(Transform t)
        {
            var module = areas.At(t.position);
            if (module != null) t.SetParent(module.Content, true);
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
                var rect = rules.BodyOf(placed);
                if (!rules.CanPick(placed) || !rect.Contains(point) || rect.width * rect.height >= bestArea) continue;
                best = placed;
                bestArea = rect.width * rect.height;
            }
            return best;
        }

        public void Select(PlacedObject obj)
        {
            if (obj == null || obj != Selected) family = obj == null || edits.Find(obj) is { isNew: true } ? new List<PlacedObject>() : rules.FamilyOf(obj); // 끄는 중에 옆 건물 것이 섞이지 않게 고를 때 정한다
            checkedFor = null;
            Selected = obj;
            if (view.SelectPanel == null) return;
            view.SelectPanel.SetActive(obj != null);
            if (obj == null) return;
            var definition = Catalog.Get(obj.Id);
            var loose = definition != null && !definition.required; // 필수는 뺄 수 없음
            view.RemoveButton.gameObject.SetActive(loose);
            if (view.SellButton != null) view.SellButton.gameObject.SetActive(loose);
            if (view.UpgradeButton != null) view.UpgradeButton.gameObject.SetActive(obj.TryGetComponent<Shelf>(out _)); // 단계가 있는 것 = 선반
        }

        public void PlaceSelectPanel()
        {
            if (Selected == null || view.SelectPanel == null || !view.SelectPanel.activeSelf) return;
            var screen = Camera.main.WorldToScreenPoint(Selected.transform.position);
            var canvas = view.SelectPanel.GetComponentInParent<Canvas>();
            var scale = canvas != null ? canvas.scaleFactor : 1f;
            var rt = (RectTransform)view.SelectPanel.transform;
            if (saveLater)
            {
                PlaceAboveBody(rt, scale);
                return;
            }
            rt.position = (Vector2)screen + view.PanelOffset * scale;
        }

        /// <summary>배치 페이지: 몸체 바로 위 한 줄. 화면 옆과 위쪽 띠를 넘지 않게 민다 (UI 문서 36).</summary>
        void PlaceAboveBody(RectTransform rt, float scale)
        {
            const float topStrip = 560f; // 제목 · 탭 · 목록 높이
            const float margin = 20f;
            var body = rules.BodyOf(Selected);
            var camera = Camera.main;
            var top = float.MinValue;
            for (var i = 0; i < 4; i++) top = Mathf.Max(top, camera.WorldToScreenPoint(new Vector3((i & 1) == 0 ? body.xMin : body.xMax, 0f, (i & 2) == 0 ? body.yMin : body.yMax)).y);
            var center = camera.WorldToScreenPoint(Selected.transform.position);
            var half = rt.rect.size * 0.5f * scale;
            var side = half.x + margin * scale;
            rt.position = new Vector2(Mathf.Clamp(center.x, side, Mathf.Max(side, Screen.width - side)),
                Mathf.Clamp(top + view.PanelOffset.y * scale, half.y, Screen.height - topStrip * scale - half.y));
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

        /// <summary>다른 것을 잡거나 꺼내기 전: 옛 화면은 지금 것부터 적용(막히면 false), 배치 페이지는 저장 때까지 모아 둔다.</summary>
        bool Settle() => saveLater || !edits.HasChanges || Apply();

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
            if (id == ObjectPlacer.HintId && ObjectPlacer.HintRect is { } spot) center = new Vector3(spot.center.x, 0f, spot.center.y); // 튜토리얼 자리 (M56-12)
            if (!rules.FindSpot(definition, center, view.SpotSearch, out var position))
            {
                hint(rules.MissingParent(definition) is { } parent ? $"{parent}부터 놓으세요 — {definition.displayName}은(는) 그 범위 안에만 놓을 수 있어요"
                    : definition.mount != WallMount.None
                    ? $"{ObjectRules.MountName(definition)} 바깥 벽에 {definition.displayName}을(를) 놓을 자리가 없어요 — 벽 근처 바닥으로 화면을 옮기세요"
                    : $"화면 가운데 근처에 {definition.displayName}을(를) 놓을 자리가 없어요 — 놓을 구역으로 화면을 옮기세요", true);
                return;
            }
            if (!Settle()) return; // 꺼내기 전에 지금 것부터 확인
            if (!inventory.Take(id, stage)) return;
            Select(edits.Spawn(definition, stage, position));
            hint(saveLater ? "끌어서 옮기고 [배치]를 누르세요 — 다 놓으면 [배치 저장]" : "끌어서 옮기고 [확인] · 오브젝트 위 아이콘 = 확인 · 돌리기 · 빼기", false);
        }

        /// <summary>
        /// [확인] (2026-12-15 사용자): 적용하고, 보관함에서 꺼낸 것이었으면 같은 것을 옆에 하나 더 꺼낸다 (연속 배치 — 옛: 카드 한 번에 줄줄이 놓여 2개가 바로 나옴).
        /// 다음 자리 = 오른쪽(+x)으로 열린 바닥 끝까지, 없으면 그 근처 · 벽 오브젝트는 벽을 따라.
        /// </summary>
        public void ConfirmSelected()
        {
            if (saveLater)
            {
                Select(null);
                return;
            }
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
            if (family.Count > 0)
            {
                RotateInPlace(t);
                return;
            }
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
            var module = areas.At(position);
            if (module != null) t.SetParent(module.Content, true); // 옆으로 옮겨 다른 모듈에 들어가면 그 모듈과 같이 감 (EndDrag와 같음)
            Visuals.PaletteShade.Refresh(t);
            hint("돌렸어요", false); // 옆으로 옮겨도 안내 안 함 (2026-12-13 사용자)
        }

        /// <summary>[취소]: 고른 것만 (딸린 하위 건물과 함께) 처음대로 돌리고 고르기를 푼다.</summary>
        public void CancelSelected()
        {
            if (Selected == null) return;
            if (edits.Cancel(Selected, family, out var why)) Select(null);
            else hint($"원래 자리로 돌릴 수 없어요 — {why}", true);
        }

        /// <summary>하위 건물이 있는 주요 건물은 제자리에서만 돌린다 (하위 건물은 그대로).</summary>
        void RotateInPlace(Transform t)
        {
            var before = t.rotation;
            edits.Remember(Selected);
            t.rotation = Quaternion.Euler(0f, Mathf.Round(t.eulerAngles.y / 90f) * 90f + 90f, 0f);
            if (!Check(out var why, out _))
            {
                t.rotation = before;
                hint($"돌리면 놓을 수 없어요 — {why}", true);
                return;
            }
            Visuals.PaletteShade.Refresh(t);
            hint("돌렸어요", false);
        }

        /// <summary>[판매] (GDD 4.4): 확인창 → 바로 없애고 마지막으로 산 값의 일부를 돌려받는다. 되돌릴 수 없다. 저장 안 한 다른 변경은 그대로 둔다.</summary>
        public void AskSell()
        {
            if (Selected == null) return;
            var target = Selected;
            var definition = Catalog.Get(target.Id);
            if (definition == null || definition.required) return;
            if (!rules.CanRemove(target, out var why))
            {
                hint(why, true);
                return;
            }
            var broken = IsBroken(target);
            var price = broken ? 0 : inventory.SellPriceOf(definition);
            var boxes = BoxesOn(target);
            var body = $"{Korean.Object(definition.displayName)} 팔고 {price:N0}을 돌려받을까요?";
            if (broken) body += "\n<size=75%>고장 난 선반은 돌려받는 돈이 없어요</size>";
            if (boxes > 0) body += $"\n<size=75%>올라간 상자 {boxes}개는 사라져요</size>";
            dialog.Confirm("판매", body, () =>
            {
                if (target == null || Selected != target) return;
                Select(null);
                edits.Sell(target);
                wallet.Add(price);
                hint($"{Korean.Object(definition.displayName)} 팔았어요 — +{price:N0}", false);
            });
        }

        static bool IsBroken(PlacedObject obj) => obj.TryGetComponent<StorageRepair>(out var repair) && repair.IsBroken;

        static int BoxesOn(PlacedObject obj) => (obj.TryGetComponent<Shelf>(out var shelf) ? shelf.Count.CurrentValue : 0)
            + (obj.TryGetComponent<SharedStorage>(out var storage) ? storage.Count.CurrentValue : 0);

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
            if (saveLater && IsBroken(Selected)) // 넣었다 꺼내면 고쳐진다 — 새 물류센터는 수리하거나 판다 (GDD 7.6)
            {
                hint("고장 난 선반은 보관함에 넣을 수 없어요 — 판매하거나 수리하세요", true);
                return;
            }
            var target = Selected;
            var boxes = BoxesOn(target);
            inventory.Add(target.Id, target.Stage);
            edits.Remember(target);
            var edit = edits.Find(target);
            target.gameObject.SetActive(false); // Destroy는 프레임 끝
            if (edit.isNew)
            {
                edits.Forget(edit);
                Object.Destroy(target.gameObject);
            }
            else edit.removed = true;
            Select(null);
            // [빼기]는 바로 확인 (2026-12-15 — [적용] 버튼이 없어짐). 원래 있던 것은 올라간 상자가 사라진다
            if (!saveLater && edits.HasChanges) Apply();
            hint(boxes > 0 ? $"보관함에 넣었어요 — 올라간 상자 {boxes}개는 사라졌어요" : "보관함에 넣었어요", false);
        }
    }
}

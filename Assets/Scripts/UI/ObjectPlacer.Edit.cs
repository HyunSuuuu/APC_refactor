using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 배치 화면 — 놓기 · 옮기기 · 돌리기 · 빼기 · 검사 · 격자 (M31-5 2단계, GDD 19b 2026-11-30).
    /// 실제 오브젝트를 바로 움직인다(게임은 멈춤). 처음 건드릴 때 원래 자리를 `edits`에 남겨 3단계 [되돌리기] · [적용]이 쓴다.
    /// 칸 = 0.5m(`ObjectDefinition.Cell`, 바닥 타일 1장 = 2 × 2, GDD 4.2 M53), 오브젝트 뿌리 = 몸체(차지 칸) 가운데, 작업 자리 = 프리팹의 상호작용 존(칸에 안 들어감, M32-3).
    /// 못 놓음 = 몸체가 모듈 밖 · 경계 넘음 · 허용 구역 아님 · 다른 몸체와 겹침 · 벨트 칸 · 다른 작업 존을 덮음, 또는 내 작업 존을 다른 몸체가 덮음.
    /// 작업 자리(상호작용 존)는 칸 수에 안 들어가고 존끼리는 겹쳐도 된다 (2026-12-01).
    /// </summary>
    public sealed partial class ObjectPlacer
    {
        [Header("고른 오브젝트 (2단계)")]
        [SerializeField, Tooltip("고른 오브젝트 위 [확인] [돌리기] [빼기] 아이콘 묶음")] GameObject selectPanel;
        [SerializeField, Tooltip("[확인] = 적용 + 보관함에서 꺼낸 것이면 같은 것을 하나 더 (2026-12-15 사용자)")] Button confirmButton;
        [SerializeField] Button rotateButton;
        [SerializeField] Button removeButton;
        [SerializeField, Tooltip("고른 오브젝트 화면 위치에서 패널까지 (px)")] Vector2 selectPanelOffset = new(0f, 170f);
        [SerializeField] Color okColor = new(0.25f, 0.9f, 0.35f, 0.55f);
        [SerializeField] Color badColor = new(1f, 0.2f, 0.2f, 0.6f);
        [SerializeField, Range(0f, 1f), Tooltip("작업 자리 칸 색 진하기 (오브젝트 칸 대비)")] float workAlpha = 0.45f;
        [SerializeField] Color gridLineColor = new(1f, 1f, 1f, 0.35f);
        [SerializeField, Range(0f, 0.3f), Tooltip("화면 가장자리 이만큼(비율) 안으로 끌면 카메라가 따라감")] float edgePan = 0.08f;
        [SerializeField, Min(0f), Tooltip("가장자리 따라가기 속도 (px/초)")] float edgePanSpeed = 900f;
        [SerializeField, Min(0), Tooltip("카드에서 꺼낼 때 화면 가운데에서 놓을 자리를 찾는 반경 (m, 배치 칸 0.5m씩 찾음)")] int spotSearch = 8;
        [SerializeField, Min(0), Tooltip("돌린 모양이 제자리에 안 들어가면 옆으로 옮겨 찾는 반경 (m, 배치 칸 0.5m씩 찾음, M38 `임시`)")] int rotateSearch = 3;

        const float OverlayHeight = 0.06f;

        /// <summary>이번 배치 화면에서 건드린 오브젝트의 원래 상태 (3단계 되돌리기 · 적용).</summary>
        sealed class Edit
        {
            public PlacedObject obj;
            public bool isNew;     // 보관함에서 꺼내 놓음
            public int stage;      // 보관함 단계 (새것)
            public Transform parent;
            public Vector3 position;
            public Quaternion rotation;
            public bool removed;   // [빼기] 함 (원래 있던 것은 꺼 둠)
        }

        readonly List<Edit> edits = new();
        PlacedObject selected;
        bool draggingObject;
        Vector3 dragOffset;
        Vector3 lastValid; // 끄는 중 마지막으로 놓을 수 있던 자리 — 못 놓는 곳에서 떼면 여기로 (3단계: 못 놓는 배치는 미리 막음)
        GameObject overlayRoot;
        Mesh overlayMesh;
        Material overlayMaterial;
        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();

        static ObjectCatalog Catalog => GameManager.Instance.Database.Objects;
        static float CellSize => GameManager.Instance.Database.Site.CellSize;

        void BeginEditing()
        {
            edits.Clear();
            selected = null;
            draggingObject = false;
            overlayRoot = new GameObject("ObjectPlacerOverlay");
            overlayMaterial = new Material(GameManager.Instance.Database.Logistics.BeltOverlayMaterial);
            overlayRoot.AddComponent<MeshRenderer>().sharedMaterial = overlayMaterial;
            overlayMesh = new Mesh();
            overlayMesh.MarkDynamic();
            overlayRoot.AddComponent<MeshFilter>().mesh = overlayMesh;
            reachableBefore = ReachableZones();
        }

        void EndEditing()
        {
            Select(null);
            draggingObject = false;
            blockedRects.Clear();
            if (overlayRoot != null) Destroy(overlayRoot);
            if (overlayMaterial != null) Destroy(overlayMaterial);
            if (overlayMesh != null) Destroy(overlayMesh);
            overlayRoot = null;
        }

        // ── 고르기 · 끌기 ─────────────────────────────────────

        void Press(Vector2 screen)
        {
            if (!rig.ScreenToGround(screen, out var ground)) return;
            var hit = PickAt(ground);
            if (hit == null)
            {
                if (!HasChanges) Select(null); // 확인 안 한 것이 있으면 [확인]이 남게 고른 채로 (2026-12-15)
                return;
            }
            if (hit != selected && HasChanges && !Apply()) return; // 다른 것을 잡으면 지금 것부터 확인 — 막히면 그대로
            blockedRects.Clear(); // 오브젝트를 다시 잡으면 막힘 표시를 지운다 (빈 곳 = 화면 이동은 그대로 둠)
            Select(hit);
            draggingObject = true;
            dragOffset = hit.transform.position - ground;
            dragOffset.y = 0f;
            lastValid = hit.transform.position;
            Remember(hit);
        }

        void DragTo(Vector2 screen)
        {
            if (selected == null) return;
            EdgePan(screen);
            if (!rig.ScreenToGround(screen, out var ground)) return;
            var definition = Catalog.Get(selected.Id);
            var size = RotatedSize(definition, selected.transform.eulerAngles.y);
            var target = Snap(definition, ground + dragOffset, size);
            if (definition != null && definition.mount != WallMount.None && SnapToWall(definition, target, out var onWall)) target = onWall; // 벽에 붙는 것은 벽을 따라서만 (M53-7)
            target.y = selected.transform.position.y;
            selected.transform.position = target;
            if (CanPlace(selected, target, selected.transform.eulerAngles.y, out _)) lastValid = target;
        }

        void EndDrag()
        {
            if (!draggingObject) return;
            draggingObject = false;
            if (selected == null) return;
            var t = selected.transform;
            var ok = CanPlace(selected, t.position, t.eulerAngles.y, out var why);
            if (!ok) t.position = lastValid; // 못 놓는 자리 → 마지막으로 놓을 수 있던 자리
            var module = ModuleAt(t.position);
            if (module != null) t.SetParent(ContentOf(module), true); // 모듈을 옮기면 같이 감
            if (selected.GetComponentInChildren<WallDoor>() != null) WallDoor.MarkDirty(); // 벽 문 자리가 바뀜 (M53-7)
            if (!ok) Hint($"{why} — 원래 자리로 돌렸어요", true);
        }

        /// <summary>끄는 손가락이 화면 가장자리면 그쪽으로 카메라를 민다.</summary>
        void EdgePan(Vector2 screen)
        {
            var dir = Vector2.zero;
            if (screen.x < Screen.width * edgePan) dir.x = -1f;
            else if (screen.x > Screen.width * (1f - edgePan)) dir.x = 1f;
            if (screen.y < Screen.height * edgePan) dir.y = -1f;
            else if (screen.y > Screen.height * (1f - edgePan)) dir.y = 1f;
            if (dir == Vector2.zero) return;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            rig.PanTopDown(center + dir * (edgePanSpeed * Time.unscaledDeltaTime), center);
        }

        /// <summary>그 바닥 지점을 차지 칸 안에 둔 오브젝트 (고른 것 먼저, 작은 것 먼저).</summary>
        PlacedObject PickAt(Vector3 ground)
        {
            var point = new Vector2(ground.x, ground.z);
            if (selected != null && BodyOf(selected).Contains(point)) return selected;
            PlacedObject best = null;
            var bestArea = float.MaxValue;
            foreach (var placed in PlacedObject.All)
            {
                var rect = BodyOf(placed);
                if (!rect.Contains(point) || rect.width * rect.height >= bestArea) continue;
                best = placed;
                bestArea = rect.width * rect.height;
            }
            return best;
        }

        void Select(PlacedObject obj)
        {
            // 고른(옮기는) 오브젝트는 그림자를 빼고 굽는다 — 바닥에 남은 그림자를 바로 지우고, 놓고 고르기를 풀면 다시 그린다 (2026-12-01)
            if (obj != selected)
            {
                Visuals.BakedShadows.Excluded = obj != null ? obj.transform : null;
                Reshadow();
            }
            selected = obj;
            if (selectPanel == null) return;
            selectPanel.SetActive(obj != null);
            if (obj == null) return;
            var definition = Catalog.Get(obj.Id);
            removeButton.gameObject.SetActive(definition != null && !definition.required); // 필수는 뺄 수 없음
        }

        void PlaceSelectPanel()
        {
            if (selected == null || selectPanel == null || !selectPanel.activeSelf) return;
            var screen = Camera.main.WorldToScreenPoint(selected.transform.position);
            var canvas = selectPanel.GetComponentInParent<Canvas>();
            var scale = canvas != null ? canvas.scaleFactor : 1f;
            var rt = (RectTransform)selectPanel.transform;
            rt.position = (Vector2)screen + selectPanelOffset * scale;
        }

        /// <summary>처음 건드릴 때 원래 자리를 남긴다.</summary>
        void Remember(PlacedObject obj, bool isNew = false, int stage = 1)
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

        // ── 보관함에서 꺼내기 · 돌리기 · 빼기 ─────────────────────

        void PickCard(string id, int stage)
        {
            var definition = Catalog.Get(id);
            var inventory = GameManager.Instance.Objects;
            if (definition == null || definition.prefab == null || inventory == null) return;
            if (!rig.ScreenToGround(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out var center)) return;
            if (id == HintId && HintRect is { } hint) center = new Vector3(hint.center.x, 0f, hint.center.y); // 튜토리얼 자리 (M56-12)
            if (!FindSpot(definition, center, out var position))
            {
                Hint(definition.mount != WallMount.None
                    ? $"{(definition.mount == WallMount.Left ? "왼쪽" : "오른쪽")} 바깥 벽에 {definition.displayName}을(를) 놓을 자리가 없어요 — 벽 근처 바닥으로 화면을 옮기세요"
                    : $"화면 가운데 근처에 {definition.displayName}을(를) 놓을 자리가 없어요 — 놓을 구역으로 화면을 옮기세요", true);
                return;
            }
            if (HasChanges && !Apply()) return; // 꺼내기 전에 지금 것부터 확인
            if (!inventory.Take(id, stage)) return;
            Select(Spawn(definition, stage, position));
            Hint("끌어서 옮기고 [확인] · 오브젝트 위 아이콘 = 확인 · 돌리기 · 빼기");
        }

        /// <summary>
        /// [확인] (2026-12-15 사용자): 적용하고, 보관함에서 꺼낸 것이었으면 같은 것을 옆에 하나 더 꺼낸다 (연속 배치 — 옛: 카드 한 번에 줄줄이 놓여 2개가 바로 나옴).
        /// 다음 자리 = 오른쪽(+x)으로 열린 바닥 끝까지, 없으면 그 근처 · 벽 오브젝트는 벽을 따라.
        /// </summary>
        void ConfirmSelected()
        {
            var last = selected;
            var edit = last != null ? edits.Find(e => e.obj == last) : null;
            var chain = edit != null && edit.isNew;
            var stage = edit != null ? edit.stage : 1;
            var id = last != null ? last.Id : null;
            var position = last != null ? last.transform.position : Vector3.zero;
            if (HasChanges)
            {
                if (!Apply()) return;
            }
            else Select(null);
            if (!chain || HintRect != null) return; // 첫 튜토리얼은 하나씩 (M56-12)
            var definition = Catalog.Get(id);
            var inventory = GameManager.Instance.Objects;
            if (definition == null || inventory == null || inventory.Count(id, stage) == 0) return;
            if (!NextSpot(definition, position, out var next))
            {
                Hint($"옆에 {definition.displayName}을(를) 이어 놓을 자리가 없어요 — 카드를 눌러 꺼내세요", true);
                return;
            }
            if (!inventory.Take(id, stage)) return;
            Select(Spawn(definition, stage, next));
            Hint($"다음 {definition.displayName} · 남은 {inventory.Count(id, stage)}개 · 옮기고 [확인]");
        }

        bool NextSpot(ObjectDefinition definition, Vector3 from, out Vector3 spot)
        {
            if (definition.mount == WallMount.None)
            {
                var step = Body(definition, from, 0f).width;
                for (var x = from.x + step; ModuleAt(new Vector3(x, 0f, from.z)) != null; x += ObjectDefinition.Cell)
                {
                    spot = new Vector3(x, from.y, from.z);
                    if (CanPlaceAt(definition, null, spot, 0f, out _)) return true;
                }
            }
            return FindSpot(definition, from, out spot);
        }

        /// <summary>보관함에서 꺼낸 하나를 그 자리에 만든다 (단계 되살림 포함).</summary>
        PlacedObject Spawn(ObjectDefinition definition, int stage, Vector3 position)
        {
            var module = ModuleAt(position);
            var go = Core.Spawn.Instantiate(definition.prefab, position, Quaternion.Euler(0f, MountYaw(definition), 0f), module != null ? ContentOf(module) : null);
            var placed = go.GetComponent<PlacedObject>();
            Remember(placed, true, stage);
            if (stage > 1 && go.TryGetComponent<Shelf>(out var shelf)) StartCoroutine(ApplyStage(shelf, stage));
            if (stage > 1 && go.TryGetComponent<Staff.RestSeat>(out var seat)) seat.Stage = stage; // M46-8
            return placed;
        }


        /// <summary>center에서 가까운 칸부터 (배치 칸씩 바깥으로, 반경 spotSearch m) 놓을 수 있는 자리를 찾는다.</summary>
        bool FindSpot(ObjectDefinition definition, Vector3 center, out Vector3 spot)
        {
            var size = RotatedSize(definition, 0f);
            var origin = Snap(definition, center, size);
            if (definition.mount != WallMount.None) return FindWallSpot(definition, origin, out spot);
            for (var r = 0; r <= Rings(spotSearch); r++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    for (var dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue; // 이번 고리만
                        spot = origin + new Vector3(dx, 0f, dz) * Step(definition);
                        if (CanPlaceAt(definition, null, spot, 0f, out _)) return true;
                    }
                }
            }
            spot = origin;
            return false;
        }

        /// <summary>선반은 Start에서 1단계 용량으로 설정되므로 다음 프레임에 단계를 되살린다 (보관함에서 꺼낸 강화 선반).</summary>
        static IEnumerator ApplyStage(Shelf shelf, int stage)
        {
            yield return null;
            if (shelf == null) yield break;
            shelf.Stage = stage;
            shelf.SetCapacity(shelf.CapacityAt(stage));
        }

        void RotateSelected()
        {
            if (selected == null) return;
            if (Catalog.Get(selected.Id) is { mount: not WallMount.None })
            {
                Hint("벽에 붙는 오브젝트는 돌릴 수 없어요", true);
                return;
            }
            var t = selected.transform;
            var yaw = Mathf.Round(t.eulerAngles.y / 90f) * 90f + 90f;
            var origin = Snap(Catalog.Get(selected.Id), t.position, RotatedSize(Catalog.Get(selected.Id), yaw)); // 짝 · 홀 크기가 바뀌면 칸에 다시 맞춤
            origin.y = t.position.y;
            if (!FindRotateSpot(origin, yaw, out var position, out var why))
            {
                Hint($"돌리면 놓을 수 없어요 — {why}", true);
                return;
            }
            Remember(selected);
            t.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var module = ModuleAt(position);
            if (module != null) t.SetParent(ContentOf(module), true); // 옆으로 옮겨 다른 모듈에 들어가면 그 모듈과 같이 감 (EndDrag와 같음)
            Visuals.PaletteShade.Refresh(t);
            Hint("돌렸어요"); // 옆으로 옮겨도 안내 안 함 (2026-12-13 사용자)
        }

        /// <summary>
        /// 돌린 모양을 놓을 자리 (M38, 2026-12-04 사용자): 제자리가 안 되면 가까운 칸부터 `rotateSearch`칸 안을 찾는다 (같은 고리 안에선 가까운 것).
        /// 못 찾으면 제자리에서 막힌 이유를 돌려준다.
        /// </summary>
        bool FindRotateSpot(Vector3 origin, float yaw, out Vector3 spot, out string why)
        {
            spot = origin;
            if (CanPlace(selected, origin, yaw, out why)) return true;
            for (var r = 1; r <= Rings(rotateSearch); r++)
            {
                var found = false;
                var best = float.MaxValue;
                for (var dx = -r; dx <= r; dx++)
                {
                    for (var dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue; // 이번 고리만
                        var d = dx * dx + dz * dz;
                        if (d >= best) continue;
                        var p = origin + new Vector3(dx, 0f, dz) * Step(Catalog.Get(selected.Id));
                        if (!CanPlace(selected, p, yaw, out _)) continue;
                        best = d;
                        spot = p;
                        found = true;
                    }
                }
                if (found) return true;
            }
            spot = origin;
            return false;
        }

        void RemoveSelected()
        {
            if (selected == null) return;
            var definition = Catalog.Get(selected.Id);
            if (definition == null || definition.required) return;
            Remember(selected);
            var boxes = (selected.TryGetComponent<Shelf>(out var shelf) ? shelf.Count.CurrentValue : 0)
                + (selected.TryGetComponent<SharedStorage>(out var storage) ? storage.Count.CurrentValue : 0);
            var stage = selected.Stage;
            GameManager.Instance.Objects.Add(selected.Id, stage);
            var edit = edits.Find(e => e.obj == selected);
            if (edit.isNew)
            {
                edits.Remove(edit);
                Destroy(selected.gameObject);
            }
            else
            {
                edit.removed = true;
                selected.gameObject.SetActive(false);
            }
            Select(null);
            // [빼기]는 바로 확인 (2026-12-15 — [적용] 버튼이 없어짐). 원래 있던 것은 올라간 상자가 사라진다
            if (HasChanges) Apply();
            Hint(boxes > 0 ? $"보관함에 넣었어요 — 올라간 상자 {boxes}개는 사라졌어요" : "보관함에 넣었어요");
        }

        /// <summary>구운 그림자를 다음 프레임에 한 번 다시 굽는다 (고르기 바뀜 · 되돌림 · 적용, 2026-12-01). 고른 오브젝트는 `BakedShadows.Excluded`로 빠진다.</summary>
        static void Reshadow()
        {
            var grid = SiteGrid.Instance;
            if (grid != null && grid.TryGetComponent<Visuals.BakedShadows>(out var shadows)) shadows.BakeNextFrame();
        }

        // ── 칸 · 판정 ─────────────────────────────────────────

        /// <summary>반경 m → 배치 칸 고리 수.</summary>
        static int Rings(float meters) => Mathf.RoundToInt(meters / ObjectDefinition.Cell);

        static Vector2Int RotatedSize(ObjectDefinition definition, float yaw)
        {
            if (definition == null) return Vector2Int.one;
            var quarter = Mathf.RoundToInt(yaw / 90f) & 1;
            return quarter == 1 ? new Vector2Int(definition.size.y, definition.size.x) : definition.size;
        }

        /// <summary>차지 칸 가운데를 배치 칸(ObjectDefinition.Cell)에 맞춘다 (홀수 칸 = 칸 가운데, 짝수 칸 = 칸 경계).</summary>
        static Vector3 Snap(ObjectDefinition definition, Vector3 p, Vector2Int size)
        {
            var snapped = Snap(p, size);
            if (!BeltAligned(definition)) return snapped;
            // 벨트가 붙는 것(하차 팔레트 · 분류 작업대)은 짝수 칸 축의 중심을 1m 격자에 — 출구 3개 · 보관함 가운데 축이 같은 격자에 맞는다 (2026-12-16 사용자)
            if ((size.x & 1) == 0) snapped.x = Mathf.Round(p.x);
            if ((size.y & 1) == 0) snapped.z = Mathf.Round(p.z);
            return snapped;
        }

        static readonly Dictionary<ObjectDefinition, bool> beltAligned = new();

        /// <summary>하차 팔레트(Pallet 보관함) · 분류 작업대(작업대 있는 보관함)가 있는 오브젝트.</summary>
        static bool BeltAligned(ObjectDefinition definition)
        {
            if (definition == null || definition.prefab == null) return false;
            if (beltAligned.TryGetValue(definition, out var aligned)) return aligned;
            foreach (var storage in definition.prefab.GetComponentsInChildren<SharedStorage>(true))
            {
                if (storage.Kind == StorageKind.Pallet || storage.Bench != null) aligned = true;
            }
            beltAligned[definition] = aligned;
            return aligned;
        }

        /// <summary>둘레를 찾아볼 걸음: 벨트가 붙는 것은 1m (Snap과 같은 격자).</summary>
        static float Step(ObjectDefinition definition) => BeltAligned(definition) ? 1f : ObjectDefinition.Cell;

        static Vector3 Snap(Vector3 p, Vector2Int size)
        {
            const float s = ObjectDefinition.Cell;
            float Axis(float v, int n) => (n & 1) == 1 ? (Mathf.Floor(v / s) + 0.5f) * s : Mathf.Round(v / s) * s;
            return new Vector3(Axis(p.x, size.x), 0f, Axis(p.z, size.y));
        }

        /// <summary>
        /// 몸체 = 차지 칸 = 원점 가운데 size (월드 사각형, M32-3). 배치 겹침 · 경계 판정은 몸체만 본다 —
        /// 작업 자리(상호작용 존)는 칸 수에 안 들어가고, 존끼리는 겹쳐도 되지만 다른 몸체가 존을 덮으면 안 된다.
        /// </summary>
        static Rect Body(ObjectDefinition definition, Vector3 center, float yaw)
        {
            var hx = (definition != null ? definition.size.x : 1) * 0.5f * ObjectDefinition.Cell;
            var hz = (definition != null ? definition.size.y : 1) * 0.5f * ObjectDefinition.Cell;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var a = center + rotation * new Vector3(-hx, 0f, -hz);
            var b = center + rotation * new Vector3(hx, 0f, hz);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        static Rect BodyOf(PlacedObject placed) => Body(Catalog.Get(placed.Id), placed.transform.position, placed.transform.eulerAngles.y);

        /// <summary>root(놓인 오브젝트 또는 프리팹) 아래 상호작용 존들을 center · yaw에 놓았을 때의 월드 사각형.</summary>
        static void ZoneRects(Transform root, Vector3 center, float yaw, List<Rect> result)
        {
            result.Clear();
            if (root == null) return;
            var place = Matrix4x4.TRS(center, Quaternion.Euler(0f, yaw, 0f), Vector3.one) * root.worldToLocalMatrix;
            foreach (var zone in root.GetComponentsInChildren<InteractionZone>(true))
            {
                if (Unguarded(zone)) continue;
                var m = place * zone.transform.localToWorldMatrix;
                var half = zone.Size * 0.5f;
                var a = m.MultiplyPoint3x4(new Vector3(-half.x, 0f, -half.y));
                var b = m.MultiplyPoint3x4(new Vector3(half.x, 0f, half.y));
                result.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
            }
        }

        static readonly List<Rect> ownZones = new();

        static Rect Shrink(Rect r) => new(r.x + 0.05f, r.y + 0.05f, r.width - 0.1f, r.height - 0.1f);

        /// <summary>그 지점이 든 열린 모듈. 없으면 null.</summary>
        static SiteModule ModuleAt(Vector3 point)
        {
            var grid = SiteGrid.Instance;
            if (grid == null) return null;
            foreach (var entry in grid.Entries)
            {
                if (entry.instance == null || !entry.instance.gameObject.activeInHierarchy) continue;
                if (ModuleRect(entry.instance).Contains(new Vector2(point.x, point.z))) return entry.instance;
            }
            return null;
        }

        static Rect ModuleRect(SiteModule module)
        {
            var size = (Vector2)module.Size * CellSize;
            if ((Mathf.RoundToInt(module.transform.eulerAngles.y / 90f) & 1) == 1) size = new Vector2(size.y, size.x);
            var c = module.transform.position;
            return new Rect(c.x - size.x * 0.5f, c.z - size.y * 0.5f, size.x, size.y);
        }

        static Transform ContentOf(SiteModule module)
        {
            var content = module.transform.Find("Content");
            return content != null ? content : module.transform;
        }

        static string IdOf(SiteModule module)
        {
            foreach (var entry in SiteGrid.Instance.Entries)
            {
                if (entry.instance == module) return entry.id;
            }
            return "";
        }

        /// <summary>모듈의 구역 종류 (배치 id로, M31-5). shortcut: id 앞글자로 판단 — 구역 종류가 데이터에 생기면 바꾸기.</summary>
        static ObjectZone ZoneOf(SiteModule module)
        {
            if (module.Kind == SiteModule.ModuleKind.Empty) return ObjectZone.Empty;
            var id = IdOf(module);
            if (id.StartsWith("In")) return ObjectZone.Inbound;
            if (id.StartsWith("Out")) return ObjectZone.Outbound;
            if (id.StartsWith("Scan")) return ObjectZone.Scan;
            if (id.StartsWith("Store")) return ObjectZone.Storage;
            if (id.StartsWith("Office") || id.StartsWith("Boss") || id.StartsWith("Hr")) return ObjectZone.Office;
            if (id.StartsWith("Rest")) return ObjectZone.Rest;
            if (id.StartsWith("Forklift")) return ObjectZone.Forklift;
            return ObjectZone.Empty;
        }

        const float RoomWallHalf = 0.4f; // 방 벽 두께 절반 (OfficeWall_side 0.8m)

        /// <summary>
        /// 방 안쪽 바닥 네모 (월드 XZ). 네 옆벽 `OfficeWall_side_*`(문 벽 제외) 중 켜진 벽은 벽 안쪽 면, 꺼진 벽(외벽에 붙은 변 — GDD: 바깥 벽까지 놓음)은 모듈 끝.
        /// 옆벽이 4개가 아니면 false (방 벽 없는 모듈).
        /// </summary>
        static bool RoomRect(SiteModule module, out Rect room)
        {
            var bounds = ModuleRect(module);
            float minX = bounds.xMin, maxX = bounds.xMax, minZ = bounds.yMin, maxZ = bounds.yMax;
            var center = bounds.center;
            var count = 0;
            foreach (var filter in module.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("OfficeWall_side_") || filter.name.EndsWith("_door") || filter.sharedMesh == null) continue;
                count++;
                if (!filter.gameObject.activeInHierarchy) continue; // 꺼진 벽 = 그 변은 모듈 끝까지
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

        /// <summary>그 자리 · 방향에 놓을 수 있나. 안 되면 why에 이유.</summary>
        bool CanPlace(PlacedObject obj, Vector3 center, float yaw, out string why) => CanPlaceAt(Catalog.Get(obj.Id), obj, center, yaw, out why);

        /// <summary>definition을 그 자리 · 방향에 놓을 수 있나 (self = 옮기는 오브젝트 자신, 새로 놓을 땐 null).</summary>
        const float DoorGap = 1f; // 상 · 하차 입구 사이 최소 틈 = 벽 한 칸(SiteWalls.WallLength 1m) — 입구 사이엔 항상 벽이 하나 (2026-12-16 사용자)

        static Rect Grow(Rect r, float by) => new(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        /// <summary>상 · 하차 입구 모델(`Exit`)이 바닥에 차지하는 사각형. asPrefab = 프리팹을 center · yaw에 놓았을 때, 아니면 놓인 그대로.</summary>
        static bool DoorRect(Transform root, bool asPrefab, Vector3 center, float yaw, out Rect rect)
        {
            rect = default;
            if (root == null) return false;
            Renderer exit = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Exit") exit = r;
            }
            if (exit == null) return false;
            var b = exit.bounds;
            var toWorld = asPrefab ? Matrix4x4.TRS(center, Quaternion.Euler(0f, yaw, 0f), Vector3.one) * root.worldToLocalMatrix : Matrix4x4.identity;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var p = toWorld.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, 0f, (i & 2) == 0 ? b.min.z : b.max.z));
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            rect = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
            return true;
        }

        static bool CanPlaceAt(ObjectDefinition definition, PlacedObject self, Vector3 center, float yaw, out string why)
        {
            hasConflict = false;
            var rect = Body(definition, center, yaw);
            var module = ModuleAt(new Vector3(rect.center.x, 0f, rect.center.y));
            if (module == null) { why = "열린 구역 안에 놓으세요"; return false; }
            if (definition != null && definition.id == HintId && HintRect is { } hint && (rect.center - hint.center).sqrMagnitude > 0.3f * 0.3f)
            {
                why = "반짝이는 자리에 놓으세요"; // 첫 튜토리얼 (M56-12)
                return false;
            }
            var moduleRect = ModuleRect(module);
            if (!InsideFloor(rect, module, moduleRect))
            {
                why = module.Kind == SiteModule.ModuleKind.Empty ? "열린 바닥 안에 놓으세요" : "구역 경계를 넘을 수 없어요";
                return false;
            }
            if (definition != null && definition.mount != WallMount.None && !OnWall(definition, rect))
            {
                why = definition.mount == WallMount.Left ? "왼쪽 바깥 벽에 붙여 놓으세요" : "오른쪽 바깥 벽에 붙여 놓으세요";
                return false;
            }
            // 빈 바닥이면 무엇이든 (M53-3 · 선반도 M53-4, GDD 4.2 — 옛 ㄷ자 선반 구역 가운데 1개 M45-6 삭제), 남은 모듈 방은 구역 규칙 그대로
            var anywhere = module.Kind == SiteModule.ModuleKind.Empty;
            if (definition != null && !anywhere && (definition.zones & ZoneOf(module)) == 0) { why = $"{definition.displayName}은(는) 이 구역에 놓을 수 없어요"; return false; }
            // 휴게실은 모듈보다 방(벽)이 작다 — 벽 밖 띠(문 앞 등)에 놓이지 않게 방 안쪽만 (2026-12-12 사용자)
            if (ZoneOf(module) == ObjectZone.Rest && RoomRect(module, out var room)
                && (rect.xMin < room.xMin - 0.01f || rect.xMax > room.xMax + 0.01f || rect.yMin < room.yMin - 0.01f || rect.yMax > room.yMax + 0.01f))
            {
                why = "휴게실 벽 안에 놓으세요";
                SetConflict(room);
                return false;
            }
            var inner = Shrink(rect);
            foreach (var other in PlacedObject.All)
            {
                if (other == self || !inner.Overlaps(BodyOf(other))) continue;
                why = "다른 오브젝트와 겹쳐요";
                SetConflict(BodyOf(other));
                return false;
            }
            if (OverlapsBelt(inner)) { why = "컨베이어 벨트 위에는 놓을 수 없어요"; return false; }
            // 상 · 하차 입구 모델(6m)은 몸체(4m)보다 넓다 — 입구끼리 겹치면 겹쳐 그려져 깜빡인다 (2026-12-16 사용자)
            if (definition != null && definition.mount != WallMount.None && DoorRect(definition.prefab != null ? definition.prefab.transform : null, true, center, yaw, out var door))
            {
                foreach (var other in PlacedObject.All)
                {
                    if (other == self || Catalog.Get(other.Id) is not { mount: not WallMount.None }) continue;
                    // 딱 맞닿으면 끝 기둥 면이 같은 자리라 깜빡인다 — 사이에 벽 한 칸(DoorGap)이 들어가게
                    if (!DoorRect(other.transform, false, Vector3.zero, 0f, out var otherDoor) || !Grow(door, DoorGap * 0.5f).Overlaps(Grow(otherDoor, DoorGap * 0.5f))) continue;
                    why = "다른 상 · 하차 입구와 겹쳐요";
                    SetConflict(otherDoor);
                    return false;
                }
            }
            // 모델이 지금 서 있는 벽(바깥 벽 · 사무실 방 벽)과 겹치면 못 놓음 — 벽에 묻힘 방지 (M43-1). 외벽에 붙어 꺼진 방 벽은 안 봄
            if ((definition == null || definition.mount == WallMount.None) && OverlapsWall(definition, center, yaw, out var wall)) // 벽에 붙는 것은 벽 문이 벽을 비움
            {
                why = "벽과 겹쳐요";
                SetConflict(Rect.MinMaxRect(wall.min.x, wall.min.z, wall.max.x, wall.max.z));
                return false;
            }
            // 몸체가 다른 작업 자리를 덮음 (놓인 오브젝트 · 고정 시설 모두)
            foreach (var zone in InteractionZone.Active)
            {
                if (zone == null || !zone.isActiveAndEnabled || Unguarded(zone)) continue;
                var owner = zone.GetComponentInParent<PlacedObject>();
                if (owner != null && owner == self) continue;
                if (!inner.Overlaps(zone.WorldRect)) continue;
                why = "작업 자리를 막을 수 없어요";
                SetConflict(zone.WorldRect);
                return false;
            }
            // 내 작업 자리를 다른 몸체가 덮음
            ZoneRects(self != null ? self.transform : definition?.prefab != null ? definition.prefab.transform : null, center, yaw, ownZones);
            foreach (var zoneRect in ownZones)
            {
                foreach (var other in PlacedObject.All)
                {
                    if (other == self || !zoneRect.Overlaps(Shrink(BodyOf(other)))) continue;
                    why = "작업 자리가 다른 오브젝트에 막혀요";
                    SetConflict(BodyOf(other));
                    return false;
                }
            }
            why = null;
            return true;
        }

        /// <summary>
        /// 몸체가 놓일 바닥 안인가 (M53-2, GDD 4.2): 가운데가 빈 바닥 칸이면 몸체가 걸친 칸이 모두 열린 빈 바닥이면 된다(칸 경계 없음).
        /// 그 밖의 모듈(분류 · 하차 · 상차 등 아직 남은 방)은 그 모듈 안에만.
        /// </summary>
        static bool InsideFloor(Rect rect, SiteModule module, Rect moduleRect)
        {
            const float e = 0.01f;
            if (rect.xMin >= moduleRect.xMin - e && rect.xMax <= moduleRect.xMax + e && rect.yMin >= moduleRect.yMin - e && rect.yMax <= moduleRect.yMax + e) return true;
            if (module.Kind != SiteModule.ModuleKind.Empty) return false;
            // 걸친 칸마다 (칸 크기보다 촘촘히 찍어 본다) 열린 빈 바닥이어야 함
            // 정수 횟수로 돈다 — float 끝값 비교(x >= max)는 JIT 정밀도 차이로 영영 안 맞아 에디터가 멈췄다 (2026-12-15)
            var step = CellSize * 0.5f;
            var nx = Mathf.Max(1, Mathf.CeilToInt(rect.width / step));
            var nz = Mathf.Max(1, Mathf.CeilToInt(rect.height / step));
            for (var i = 0; i <= nx; i++)
            {
                var x = Mathf.Lerp(rect.xMin + e, rect.xMax - e, (float)i / nx);
                for (var j = 0; j <= nz; j++)
                {
                    var other = ModuleAt(new Vector3(x, 0f, Mathf.Lerp(rect.yMin + e, rect.yMax - e, (float)j / nz)));
                    if (other == null || other.Kind != SiteModule.ModuleKind.Empty) return false;
                }
            }
            return true;
        }

        // ── 벽에 붙는 오브젝트 (M53-7) ─────────────────────────

        /// <summary>벽에 붙는 것의 회전 — 왼쪽 0 · 오른쪽 180 (로컬 −x = 바깥).</summary>
        static float MountYaw(ObjectDefinition definition) => definition != null && definition.mount == WallMount.Right ? 180f : 0f;

        /// <summary>몸체 바깥 변(왼쪽 = xMin · 오른쪽 = xMax)이 열린 칸의 그쪽 끝이고, 그 너머가 안 열린 칸인가 (변 전체).</summary>
        static bool OnWall(ObjectDefinition definition, Rect rect)
        {
            const float e = 0.25f;
            var left = definition.mount == WallMount.Left;
            var edge = left ? rect.xMin : rect.xMax;
            var inward = left ? e : -e;
            var n = Mathf.Max(1, Mathf.CeilToInt(rect.height / (CellSize * 0.5f)));
            for (var j = 0; j <= n; j++) // 정수 횟수 (InsideFloor와 같은 이유)
            {
                var z = Mathf.Lerp(rect.yMin + 0.01f, rect.yMax - 0.01f, (float)j / n);
                var inside = ModuleAt(new Vector3(edge + inward, 0f, z));
                if (inside == null || ModuleAt(new Vector3(edge - inward, 0f, z)) != null) return false;
                var r = ModuleRect(inside);
                if (Mathf.Abs((left ? r.xMin : r.xMax) - edge) > 0.01f) return false;
            }
            return true;
        }

        /// <summary>p가 있는 열린 칸에서 그쪽(왼쪽 · 오른쪽)으로 열린 칸을 따라가 바깥 벽에 몸체를 붙인 자리 (z는 격자). 열린 칸이 아니면 false.</summary>
        static bool SnapToWall(ObjectDefinition definition, Vector3 p, out Vector3 snapped)
        {
            snapped = p;
            var module = ModuleAt(p);
            if (module == null) return false;
            var left = definition.mount == WallMount.Left;
            var size = RotatedSize(definition, MountYaw(definition));
            var half = size.x * 0.5f * ObjectDefinition.Cell;
            for (var guard = 0; guard < 256; guard++)
            {
                var r = ModuleRect(module);
                var edge = left ? r.xMin : r.xMax;
                var next = ModuleAt(new Vector3(edge + (left ? -0.25f : 0.25f), 0f, p.z));
                if (next == null)
                {
                    snapped = new Vector3(left ? edge + half : edge - half, p.y, Snap(definition, p, size).z);
                    return true;
                }
                module = next;
            }
            return false;
        }

        /// <summary>origin 높이에서 벽에 붙인 뒤 벽을 따라(z) 가까운 자리부터 찾는다.</summary>
        static bool FindWallSpot(ObjectDefinition definition, Vector3 origin, out Vector3 spot)
        {
            spot = origin;
            if (!SnapToWall(definition, origin, out var start)) return false;
            var yaw = MountYaw(definition);
            for (var r = 0; r <= Rings(WallSpotSearch); r++)
            {
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    if (r == 0 && sign > 0) continue;
                    var p = start + new Vector3(0f, 0f, sign * r * ObjectDefinition.Cell);
                    if (!SnapToWall(definition, p, out var onWall) || !CanPlaceAt(definition, null, onWall, yaw, out _)) continue;
                    spot = onWall;
                    return true;
                }
            }
            return false;
        }

        const float WallSpotSearch = 60f; // 벽을 따라 찾는 거리 (m) `임시`

        // 마지막 CanPlaceAt이 걸린 상대 (다른 몸체 · 작업 자리) — 격자에 빨갛게 (2026-12-02, 어디가 문제인지 못 찾았음)
        static Rect conflictRect;
        static bool hasConflict;

        static void SetConflict(Rect rect)
        {
            conflictRect = rect;
            hasConflict = true;
        }

        /// <summary>벨트 경로가 지나는 1m 칸과 겹치나 (경로를 0.25m씩 따라가며 칸을 본다).</summary>
        static bool OverlapsBelt(Rect inner)
        {
            foreach (var belt in ConveyorBelt.All)
            {
                var points = belt.Points;
                for (var i = 1; i < points.Count; i++)
                {
                    var a = points[i - 1];
                    var b = points[i];
                    var steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.25f));
                    for (var s = 0; s <= steps; s++)
                    {
                        var p = Vector3.Lerp(a, b, (float)s / steps);
                        var tile = new Rect(Mathf.Floor(p.x), Mathf.Floor(p.z), 1f, 1f);
                        if (inner.Overlaps(tile)) return true;
                    }
                }
            }
            return false;
        }

        // ── 격자 그리기 ────────────────────────────────────────

        void DrawOverlay()
        {
            const float s = ObjectDefinition.Cell;
            if (overlayMesh == null) return;
            verts.Clear();
            colors.Clear();
            tris.Clear();
            if (selected != null && selected.gameObject.activeInHierarchy)
            {
                var t = selected.transform;
                var module = ModuleAt(t.position);
                if (module != null)
                {
                    var m = ModuleRect(module);
                    for (var x = 0; x <= Mathf.RoundToInt(m.width / s); x++) AddRect(new Vector2(m.xMin + x * s, m.center.y), new Vector2(0.04f, m.height), gridLineColor);
                    for (var z = 0; z <= Mathf.RoundToInt(m.height / s); z++) AddRect(new Vector2(m.center.x, m.yMin + z * s), new Vector2(m.width, 0.04f), gridLineColor);
                }
                var definition = Catalog.Get(selected.Id);
                var ok = CanPlace(selected, t.position, t.eulerAngles.y, out _);
                var color = ok ? okColor : badColor;
                var work = new Color(color.r, color.g, color.b, color.a * workAlpha);
                // 작업 자리 = 실제 상호작용 존 (연하게, 칸 수 아님) → 그 위에 몸체 칸
                ZoneRects(t, t.position, t.eulerAngles.y, ownZones);
                foreach (var zoneRect in ownZones) AddRect(zoneRect.center, zoneRect.size - new Vector2(0.08f, 0.08f), work);
                var body = BodyOf(selected);
                for (var x = 0; x < Mathf.RoundToInt(body.width / s); x++)
                {
                    for (var z = 0; z < Mathf.RoundToInt(body.height / s); z++) AddRect(new Vector2(body.xMin + (x + 0.5f) * s, body.yMin + (z + 0.5f) * s), new Vector2(s - 0.08f, s - 0.08f), color);
                }
                if (!ok && hasConflict) AddFrame(conflictRect, Blink(badColor)); // 걸린 상대
            }
            // [적용]이 막힌 이유 = 알바가 못 가게 된 작업 자리 (ObjectPlacer.Apply)
            foreach (var rect in blockedRects)
            {
                var blink = Blink(badColor);
                AddRect(rect.center, rect.size, new Color(blink.r, blink.g, blink.b, blink.a * 0.5f));
                AddFrame(rect, blink);
            }
            overlayMesh.Clear();
            overlayMesh.SetVertices(verts);
            overlayMesh.SetColors(colors);
            overlayMesh.SetTriangles(tris, 0);
        }

        /// <summary>사각형 테두리 (두께 0.15m).</summary>
        void AddFrame(Rect rect, Color color)
        {
            const float w = 0.15f;
            AddRect(new Vector2(rect.center.x, rect.yMin), new Vector2(rect.width + w, w), color);
            AddRect(new Vector2(rect.center.x, rect.yMax), new Vector2(rect.width + w, w), color);
            AddRect(new Vector2(rect.xMin, rect.center.y), new Vector2(w, rect.height + w), color);
            AddRect(new Vector2(rect.xMax, rect.center.y), new Vector2(w, rect.height + w), color);
        }

        /// <summary>깜빡임 (0.35~1 배 알파, 초당 2번).</summary>
        static Color Blink(Color color) => new(color.r, color.g, color.b, Mathf.Lerp(0.35f, 1f, Mathf.PingPong(Time.unscaledTime * 4f, 1f)));

        void AddRect(Vector2 center, Vector2 size, Color color)
        {
            var hx = size.x * 0.5f;
            var hz = size.y * 0.5f;
            var i = verts.Count;
            verts.Add(new Vector3(center.x - hx, OverlayHeight, center.y - hz));
            verts.Add(new Vector3(center.x - hx, OverlayHeight, center.y + hz));
            verts.Add(new Vector3(center.x + hx, OverlayHeight, center.y + hz));
            verts.Add(new Vector3(center.x + hx, OverlayHeight, center.y - hz));
            for (var n = 0; n < 4; n++) colors.Add(color);
            tris.Add(i);
            tris.Add(i + 1);
            tris.Add(i + 2);
            tris.Add(i);
            tris.Add(i + 2);
            tris.Add(i + 3);
        }
    }
}

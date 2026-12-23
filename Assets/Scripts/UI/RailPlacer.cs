using System.Collections.Generic;
using APC.Cameras;
using APC.Controls;
using APC.Core;
using APC.Rail;
using APC.Site;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace APC.UI
{
    /// <summary>
    /// 레일 그리기 화면 (Full_설계 3.1): 바닥을 끌면 가로 · 세로로 레일이 따라오고 6m 넘게 옆으로 꺾으면 모서리가 생긴다. 처음 자리로 돌아오면 이어져 [저장]이 켜진다.
    /// 손을 떼도 남고, 끝을 다시 잡으면 이어 그린다. 다른 곳을 끌면 화면 이동. 저장 전에는 지금 레일이 그대로. 입력은 `BeltPlacer`와 같은 방식.
    /// </summary>
    public sealed class RailPlacer : MonoBehaviour
    {
        [SerializeField, Tooltip("저장 · 나가기 · 안내 묶음 (꺼진 채)")] GameObject ui;
        [SerializeField] Button saveButton;
        [SerializeField] Button cancelButton;
        [SerializeField, Tooltip("마지막 모서리 하나 되돌리기")] Button undoButton;
        [SerializeField] TMP_Text hintLabel;
        [SerializeField, Tooltip("그리는 동안 숨길 HUD")] GameObject[] hideWhileActive;
        [SerializeField] Color openColor = new(1f, 1f, 1f, 0.3f);
        [SerializeField] Color blockedColor = new(1f, 0.15f, 0.15f, 0.55f);
        [SerializeField] Color drawColor = new(0.35f, 0.65f, 1f, 0.6f);
        [SerializeField] Color doneColor = new(0.2f, 0.9f, 0.3f, 0.7f);

        const float MinSide = RailLoop.Radius * 2f; // 모서리 사이 최소 (m)
        const float CloseReach = 3f;                // 처음 자리에 이만큼 다가오면 이어짐
        const float GrabReach = 2.5f;               // 그리던 끝을 잡는 거리
        const float DragThreshold = 12f;            // px
        const string StartHint = "바닥을 끌어 레일을 그리세요 · 처음 자리로 돌아오면 이어져요";

        public static RailPlacer Instance { get; private set; }
        public bool IsActive { get; private set; }

        readonly List<Vector2Int> corners = new(); // 확정한 모서리 (0 = 처음 자리)
        readonly List<Vector2Int> closed = new();  // 이어진 고리 (비었으면 아직)
        readonly List<bool> hiddenWasActive = new();
        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();
        Vector2Int tip;
        CameraRig rig;
        GameObject root;
        Material material;
        Mesh areaMesh, drawMesh;
        Vector2 pressAt;
        bool overUi, dragging, drawing, multiTouch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            saveButton.onClick.AddListener(Save);
            cancelButton.onClick.AddListener(Finish);
            undoButton.onClick.AddListener(Undo);
            ui.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>그리기 화면을 연다 (기차역 랜드마크의 [레일 그리기]).</summary>
        public void Begin()
        {
            if (IsActive || RailTrack.Instance == null || Camera.main == null || !Camera.main.TryGetComponent(out rig)) return;
            IsActive = true;
            GameManager.Instance.OpenPopup(); // 게임 멈춤 + 이동 · 상호작용 막음
            hiddenWasActive.Clear();
            foreach (var go in hideWhileActive)
            {
                hiddenWasActive.Add(go.activeSelf);
                go.SetActive(false);
            }
            root = new GameObject("RailPlacer");
            material = new Material(GameManager.Instance.Database.Logistics.BeltOverlayMaterial);
            areaMesh = NewMesh("Area");
            drawMesh = NewMesh("Draw");
            ui.SetActive(true);
            corners.Clear();
            closed.Clear();
            dragging = drawing = multiTouch = false;
            Refresh(StartHint);
            rig.BeginTopDown(BuildArea(), 0.5f);
        }

        void Finish()
        {
            if (!IsActive) return;
            IsActive = false;
            rig.EndDragPan();
            ui.SetActive(false);
            Destroy(root);
            Destroy(material);
            Destroy(areaMesh);
            Destroy(drawMesh);
            for (var i = 0; i < hideWhileActive.Length; i++) hideWhileActive[i].SetActive(hiddenWasActive[i]);
            rig.EndTopDown();
            GameManager.Instance.ClosePopup();
        }

        void Save()
        {
            if (closed.Count == 0) return;
            if (RailTrack.Instance.Set(closed, out var why)) Finish();
            else Refresh(why);
        }

        void Undo()
        {
            if (closed.Count == 0 && corners.Count > 0) corners.RemoveAt(corners.Count - 1);
            closed.Clear();
            if (corners.Count > 0) tip = corners[^1];
            Refresh(StartHint);
        }

        void Update()
        {
            if (!IsActive) return;
            if (Touchscreen.current != null && Touch.activeTouches.Count > 0)
            {
                var touches = Touch.activeTouches;
                if (touches.Count >= 2)
                {
                    EndStroke();
                    multiTouch = true;
                    var a = touches[0];
                    var b = touches[1];
                    var now = (a.screenPosition + b.screenPosition) * 0.5f;
                    rig.PanTopDown(now - (a.delta + b.delta) * 0.5f, now);
                    var before = Vector2.Distance(a.screenPosition - a.delta, b.screenPosition - b.delta);
                    var after = Vector2.Distance(a.screenPosition, b.screenPosition);
                    if (before > 1f && after > 1f) rig.ZoomTopDown(before / after);
                    return;
                }
                var t = touches[0];
                var ended = t.phase is TouchPhase.Ended or TouchPhase.Canceled;
                if (!multiTouch)
                {
                    if (t.phase == TouchPhase.Began) Press(t.screenPosition);
                    else Drag(t.screenPosition - t.delta, t.screenPosition);
                    if (ended) EndStroke();
                }
                if (ended) multiTouch = false;
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null || Application.isMobilePlatform) return;
            var position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame) Press(position);
            else if (mouse.leftButton.isPressed) Drag(position - mouse.delta.ReadValue(), position);
            if (mouse.leftButton.wasReleasedThisFrame) EndStroke();
            var scroll = mouse.scroll.ReadValue().y;
            if (!Mathf.Approximately(scroll, 0f) && !UiHitTest.IsOverUi(position)) rig.ZoomTopDown(scroll > 0f ? 0.9f : 1.1f);
        }

        void Press(Vector2 position)
        {
            pressAt = position;
            dragging = drawing = false;
            overUi = UiHitTest.IsOverUi(position);
        }

        void Drag(Vector2 from, Vector2 position)
        {
            if (overUi) return;
            if (!dragging)
            {
                if ((position - pressAt).magnitude <= Mathf.Max(DragThreshold, Screen.dpi * 0.08f)) return;
                dragging = true;
                drawing = rig.ScreenToGround(pressAt, out var start) && Grab(start);
                from = pressAt;
            }
            if (!drawing)
            {
                rig.PanTopDown(from, position);
                return;
            }
            rig.DragEdgePan(position);
            if (rig.ScreenToGround(position, out var ground)) DrawTo(ground);
        }

        void EndStroke()
        {
            dragging = drawing = false;
            rig.EndDragPan();
        }

        /// <summary>처음이면 그 자리에서 시작, 아니면 그리던 끝을 잡았을 때만 이어 그린다.</summary>
        internal bool Grab(Vector3 ground)
        {
            if (corners.Count == 0)
            {
                corners.Add(Cell(ground));
                tip = corners[0];
                return true;
            }
            return new Vector2(ground.x - tip.x, ground.z - tip.y).magnitude <= GrabReach;
        }

        /// <summary>끝을 ground 쪽으로: 지금 줄은 한 축으로만 늘고, 옆으로 6m 넘게 벗어나면 거기서 꺾는다. 처음 자리 가까이면 잇는다.</summary>
        internal void DrawTo(Vector3 ground)
        {
            var cursor = Cell(ground);
            var last = corners[^1];
            var alongX = AlongX(cursor - last);
            var d = cursor - last;
            var along = alongX ? d.x : d.y;
            var side = alongX ? d.y : d.x;
            if (Mathf.Abs(side) >= MinSide && Mathf.Abs(along) >= MinSide)
            {
                last += alongX ? new Vector2Int(d.x, 0) : new Vector2Int(0, d.y);
                corners.Add(last);
                d = cursor - last;
                alongX = !alongX;
            }
            tip = last + (alongX ? new Vector2Int(d.x, 0) : new Vector2Int(0, d.y));

            closed.Clear();
            string why = null;
            if (corners.Count >= 3 && Vector2Int.Distance(cursor, corners[0]) <= CloseReach)
            {
                Close(alongX);
                if (!RailLoop.TryBuild(closed, out var loop, out why) || (why = ObjectPlacer.RailBlock(loop)) != null) closed.Clear();
            }
            Refresh(why ?? (closed.Count > 0 ? "이어졌어요 — [저장]을 누르면 깔려요" : StartHint));
        }

        /// <summary>지금 줄이 놓인 축: 첫 줄은 많이 움직인 쪽, 그다음은 앞 줄과 직각.</summary>
        bool AlongX(Vector2Int d)
        {
            if (corners.Count == 1) return Mathf.Abs(d.x) >= Mathf.Abs(d.y);
            return corners[^1].x == corners[^2].x;
        }

        /// <summary>마지막 줄을 첫 줄에 맞춘다: 직각이면 만나는 자리가 처음 모서리가 되고, 나란하면 마지막 모서리를 첫 줄로 민다. 처음 자리 자체는 버린다(지나쳐 닫아도 겹치지 않게).</summary>
        void Close(bool alongX)
        {
            closed.AddRange(corners);
            var first = corners[0];
            var last = corners[^1];
            var firstAlongX = corners[1].y == first.y;
            if (alongX != firstAlongX)
            {
                closed[0] = alongX ? new Vector2Int(first.x, last.y) : new Vector2Int(last.x, first.y);
                return;
            }
            closed[^1] = alongX ? new Vector2Int(last.x, first.y) : new Vector2Int(first.x, last.y);
            closed.RemoveAt(0);
        }

        static Vector2Int Cell(Vector3 p) => new(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        // ── 모습 ─────────────────────────────────────────────

        void Refresh(string hint)
        {
            hintLabel.text = hint;
            saveButton.interactable = closed.Count > 0;
            undoButton.interactable = corners.Count > 0;
            Clear();
            var line = closed.Count > 0 ? closed : corners;
            var color = closed.Count > 0 ? doneColor : drawColor;
            for (var i = 1; i < line.Count; i++) AddLine(line[i - 1], line[i], color);
            if (closed.Count > 0) AddLine(line[^1], line[0], color);
            else if (corners.Count > 0)
            {
                AddLine(corners[^1], tip, color);
                AddRect(new Rect(corners[0].x - 1.2f, corners[0].y - 1.2f, 2.4f, 2.4f), 0.12f, doneColor); // 돌아올 자리
                AddRect(new Rect(tip.x - 1.2f, tip.y - 1.2f, 2.4f, 2.4f), 0.13f, drawColor);
            }
            Fill(drawMesh);
        }

        /// <summary>열린 칸은 옅게, 오브젝트 · 사무실은 붉게. 돌려줌 = 보일 범위.</summary>
        Bounds BuildArea()
        {
            Clear();
            var grid = SiteGrid.Instance;
            var size = GameManager.Instance.Database.Site.CellSize;
            var area = default(Bounds);
            var first = true;
            foreach (var cell in grid.OpenedCells)
            {
                var center = grid.CellCenter(cell);
                AddRect(new Rect(center.x - size * 0.49f, center.z - size * 0.49f, size * 0.98f, size * 0.98f), 0.04f, openColor);
                var b = new Bounds(new Vector3(center.x, 0f, center.z), new Vector3(size, 0f, size));
                if (first) area = b;
                else area.Encapsulate(b);
                first = false;
            }
            foreach (var rect in ObjectPlacer.RailObstacles()) AddRect(rect, 0.06f, blockedColor);
            Fill(areaMesh);
            return area;
        }

        Mesh NewMesh(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var mesh = new Mesh();
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return mesh;
        }

        void Clear()
        {
            verts.Clear();
            colors.Clear();
            tris.Clear();
        }

        void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
        }

        void AddLine(Vector2Int a, Vector2Int b, Color color)
        {
            var min = Vector2.Min(a, b) - Vector2.one * RailLoop.HalfWidth;
            AddRect(new Rect(min, Vector2.Max(a, b) + Vector2.one * RailLoop.HalfWidth - min), 0.1f, color);
        }

        void AddRect(Rect r, float y, Color color)
        {
            var i = verts.Count;
            verts.Add(new Vector3(r.xMin, y, r.yMin));
            verts.Add(new Vector3(r.xMin, y, r.yMax));
            verts.Add(new Vector3(r.xMax, y, r.yMax));
            verts.Add(new Vector3(r.xMax, y, r.yMin));
            for (var k = 0; k < 4; k++) colors.Add(color);
            tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
    }
}

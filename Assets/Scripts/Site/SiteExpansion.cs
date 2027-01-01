using System.Collections;
using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Data;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 센터 확장 (N1-1, GDD 9.1): 센터 확장 건물 원형 메뉴 → 확인 `네` → <see cref="TryUpgrade"/>가 값(`CenterLevel.csv`)을 한 번에 받고 땅이 사방으로 넓어진다 (`SiteLayout.Stages`).
    /// 넓어지면 벽에 붙은 것과 정해 둔 자리의 건물이 따라 옮겨지고(`CenterArranger.Expand`), 게임을 멈춘 채 새 땅 전체를 비추고 새 칸을 빛낸다 — 알림창을 닫으면 끝난다.
    /// SiteGrid 오브젝트에 붙는다.
    /// </summary>
    public sealed class SiteExpansion : MonoBehaviour
    {
        [Inject] GameManager gameManager;
        [Inject] GameDatabase database;
        [Inject] GameSave save;
        [Inject] CenterArranger center;
        [Inject] INotices notices;
        [Inject] Wallet wallet;
        [Inject] CameraRig rig;

        [Header("새 칸 보여 주기")]
        [SerializeField, Tooltip("새 칸 빛 색 (알파 = 가장 밝을 때) `임시`")] Color revealColor = new(1f, 0.9f, 0.35f, 0.55f);
        [SerializeField, Min(0f), Tooltip("카메라가 새 땅까지 가는 시간 (초)")] float revealFly = 0.8f;

        readonly ReactiveProperty<int> stage = new(1);
        SiteGrid grid;
        SiteLayout layout;

        /// <summary>지금 센터 레벨 (1부터).</summary>
        public ReadOnlyReactiveProperty<int> Stage => stage;

        /// <summary>돈을 내고 넓힌 뒤 보여 주기까지 끝났다 (넓어진 레벨) — 상점 추가 안내.</summary>
        public event System.Action<int> Upgraded;

        public bool IsMaxStage => stage.Value >= layout.Stages.Count;

        /// <summary>다음 레벨의 땅 (끝까지 넓혔으면 default).</summary>
        public SiteLayout.Stage NextStage => IsMaxStage ? default : layout.Stages[stage.Value];

        /// <summary>다음 레벨로 넓히는 값 (끝까지 넓혔으면 0).</summary>
        public int UpgradePrice => IsMaxStage ? 0 : database.Center.Levels.Rows[stage.Value].price;

        void Awake()
        {
            grid = GetComponent<SiteGrid>();
            layout = database.Site;
        }

        void OnDestroy() => stage.Dispose();

        /// <summary>값을 내고 한 단계 넓힌다. 돈이 모자라거나 끝까지 넓혔으면 false.</summary>
        public bool TryUpgrade()
        {
            if (IsMaxStage || !wallet.TrySpend(UpgradePrice)) return false;
            var before = OpenCells();
            Expand();
            var fresh = OpenCells();
            fresh.ExceptWith(before);
            StartCoroutine(Reveal(fresh));
            save?.PlacementSaved("expand");
            return true;
        }

        /// <summary>한 단계 넓힌다 (돈 · 보여 주기 없이 — 디버그 · 불러오기).</summary>
        public void Expand()
        {
            if (IsMaxStage) return;
            grid.TryGetOpenRect(out var landBefore);
            stage.Value++;
            foreach (var placement in layout.Modules)
            {
                if (placement.stage == stage.Value) grid.Unlock(placement.id);
            }
            grid.TryGetOpenRect(out var land);
            center.Expand(landBefore, land);
            GetComponent<SiteBackground>().RequestRebuild(); // 프레임 끝에 한 번 (여러 번 연달아 부르기도 한다)
        }

        /// <summary>세이브 불러오기 (M31-9): 그 레벨까지 넓힌다. 구역 자리는 다음에 SiteGrid.RestoreModule이 덮는다.</summary>
        public void Restore(int savedStage)
        {
            while (stage.Value < savedStage && !IsMaxStage) Expand();
        }

        /// <summary>배치 화면 [적용] 뒤: 구역 선을 옮긴 건물에 맞게.</summary>
        public void PlacementApplied() => center.Frames();

        HashSet<Vector2Int> OpenCells()
        {
            var result = new HashSet<Vector2Int>();
            var bounds = layout.StageBounds(layout.Stages.Count);
            for (var x = bounds.xMin - 1; x <= bounds.xMax; x++)
            for (var y = bounds.yMin - 1; y <= bounds.yMax; y++)
            {
                var cell = new Vector2Int(x, y);
                if (grid.IsCellOpen(cell)) result.Add(cell);
            }
            return result;
        }

        IEnumerator Reveal(HashSet<Vector2Int> cells)
        {
            // 칸마다 바닥 위 사각형 하나 (메시 하나), 색 알파를 깜빡인다
            var glow = new GameObject("ExpansionReveal");
            var mesh = new Mesh();
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var half = layout.CellSize * 0.5f - 0.1f;
            foreach (var cell in cells)
            {
                var c = grid.CellCenter(cell) + Vector3.up * 0.07f;
                var i = verts.Count;
                verts.Add(c + new Vector3(-half, 0f, -half));
                verts.Add(c + new Vector3(-half, 0f, half));
                verts.Add(c + new Vector3(half, 0f, half));
                verts.Add(c + new Vector3(half, 0f, -half));
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            glow.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(database.Logistics.OverlayMaterial) { color = new Color(revealColor.r, revealColor.g, revealColor.b, 0f) };
            glow.AddComponent<MeshRenderer>().sharedMaterial = material;
            var pulse = DOTween.Sequence()
                .Append(material.DOFade(revealColor.a, 0.45f).SetEase(Ease.OutQuad))
                .Append(material.DOFade(revealColor.a * 0.35f, 0.45f).SetEase(Ease.InQuad))
                .SetLoops(-1)
                .SetUpdate(true)
                .SetLink(glow);

            gameManager.OpenPopup();
            grid.TryGetOpenRect(out var land);
            yield return rig.Spotlight(new Vector3(land.center.x, 0f, land.center.y), rig.ZoomToFit(land), revealFly).WaitForCompletion();
            var size = layout.Stages[stage.Value - 1].size;
            notices.Show("센터 확장", $"센터가 {size.x} × {size.y}칸으로 넓어졌어요!");
            while (notices.IsOpen) yield return null;
            rig.EndSpotlight();
            gameManager.ClosePopup();

            Upgraded?.Invoke(stage.Value);
            pulse.Kill();
            yield return material.DOFade(0f, 0.6f).SetUpdate(true).SetLink(glow).WaitForCompletion();
            Destroy(glow);
            Destroy(mesh);
            Destroy(material);
        }
    }
}

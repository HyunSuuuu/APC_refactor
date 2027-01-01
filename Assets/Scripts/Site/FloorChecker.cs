using R3;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 모듈 바닥을 퍼즐(스펀지) 바닥으로 바꾼다 — 이음매는 재질의 셰이더에 있다. `Floor_store`가 아닌 타일(연석 · 반칸)은 그대로.
    /// ModuleFloor.Awake가 타일을 합치기 직전에 만든다 — 실행 중에만 보인다.
    /// </summary>
    [DefaultExecutionOrder(-1000)] // 씬에 있는 모듈 Awake보다 먼저 훅을 건다
    public sealed class FloorChecker : MonoBehaviour
    {
        [SerializeField, Tooltip("바꿀 타일 메시 (P4 Floor_store)")] Mesh store;
        [SerializeField, Tooltip("바닥 재질 (스펀지 — 이음매가 셰이더에 있음)")] Material floor;

        [SerializeField, Tooltip("퍼즐 바닥 한 구역 메시 16개 (PuzzleFloor_Near0 ~ 15 = 자리 x % 4 + z % 4 × 4). 구역 · 방 바닥을 통째로 이것 + 위 재질로 바꾼다. 메뉴 APC/Art/Build Puzzle Floor가 굽는다")] Mesh[] puzzle = {};
        [SerializeField, Tooltip("홈이 안 보일 만큼 멀 때 퍼즐 바닥 (PuzzleFloor_Far, 정점 4개)")] Mesh puzzleFar;

        const float FarPixel = 0.01f; // 화면 한 픽셀(m)이 퍼즐 크기의 이 비율보다 크면 판으로 — 홈(퍼즐의 2%)이 두 픽셀이 안 된다 `임시`
        static readonly int ToyScaleId = Shader.PropertyToID("_ToyScale"); // 퍼즐 한 개 크기 m
        readonly System.Collections.Generic.List<MeshFilter> laid = new();
        bool far;
        [VContainer.Inject] SiteGrid siteGrid;

        void Awake() => ModuleFloor.BeforeCombine = Apply;

        void Start()
        {
            siteGrid.OnMoved.Subscribe(_ => Fit()).AddTo(this);
        }

        /// <summary>구역 자리와 거리에 맞는 메시로. 구역(사무실)을 돌려도 퍼즐은 돌리지 않는다 — 이웃 구역과 무늬가 어긋난다.</summary>
        void Fit()
        {
            laid.RemoveAll(f => f == null);
            foreach (var filter in laid)
            {
                var t = filter.transform;
                t.rotation = Quaternion.identity;
                var size = puzzle[0].bounds.size;
                int x = Mathf.RoundToInt(t.position.x / size.x), z = Mathf.RoundToInt(t.position.z / size.z), phases = Mathf.RoundToInt(Mathf.Sqrt(puzzle.Length));
                filter.sharedMesh = far ? puzzleFar : puzzle[(x % phases + phases) % phases + (z % phases + phases) % phases * phases];
            }
        }

        void LateUpdate()
        {
            if (laid.Count == 0) return;
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return;
            var now = cam.orthographicSize * 2f / cam.pixelHeight > FarPixel * floor.GetFloat(ToyScaleId);
            if (now == far) return;
            far = now;
            Fit();
        }

        void OnDestroy()
        {
            if (ModuleFloor.BeforeCombine == (System.Action<Transform>)Apply) ModuleFloor.BeforeCombine = null;
        }

        void Apply(Transform art)
        {
            if (LayPuzzle(art)) return;
            if (!art.gameObject.activeSelf) return; // 방은 RoomFloor를 쓴다
            foreach (var filter in art.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh == store && filter.TryGetComponent<MeshRenderer>(out var renderer)) renderer.sharedMaterial = floor;
        }

        /// <summary>1m 타일을 끄고 구역 크기 퍼즐 바닥 하나를 놓는다 — 구역들이 메시 16개를 나눠 쓴다. 방은 꺼 둔 FloorArt를 다시 쓰고 RoomFloor를 숨긴다. 방이 아닌데 `Floor_store`로 꽉 차 있지 않으면 그대로(false).</summary>
        bool LayPuzzle(Transform art)
        {
            var tiles = new System.Collections.Generic.List<MeshRenderer>();
            foreach (var filter in art.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh == store && filter.TryGetComponent<MeshRenderer>(out var renderer)) tiles.Add(renderer);
            var size = puzzle[0].bounds.size;
            var room = art.parent.GetComponentInChildren<RoomFloor>(true);
            var full = tiles.Count == Mathf.RoundToInt(size.x) * Mathf.RoundToInt(size.z);
            if (!full && room == null) return false;

            if (room != null) room.GetComponent<Renderer>().enabled = false;
            art.gameObject.SetActive(true);
            var bounds = full ? tiles[0].bounds : new Bounds(art.position, Vector3.zero); // 타일이 이미 합쳐진 방(사무실 · 인사 담당실)은 칸 가운데 · 높이 0
            foreach (var tile in tiles) if (full) bounds.Encapsulate(tile.bounds);
            foreach (Transform child in art) child.gameObject.SetActive(false);
            var go = new GameObject("PuzzleFloor", typeof(MeshFilter), typeof(MeshRenderer)) { layer = art.gameObject.layer };
            go.transform.SetParent(art, false);
            go.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            laid.Add(go.GetComponent<MeshFilter>());
            Fit();
            art.GetComponentInParent<ModuleFloor>(true).FarByBackground = true; // 멀리용 바닥은 여기서 바꾼다
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = floor;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }
    }
}

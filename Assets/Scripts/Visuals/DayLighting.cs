using APC.Economy;
using APC.Logistics;
using APC.Site;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 시간대 조명 (2026-11-30): 주변광은 늘 낮 그대로 두고, 월드 셰이더(APC/Flat · Toon · ParticleFlat의 `ApplyDayTint`, Shaders/APC_DayTint.hlsl)가
    /// 건물(SiteGrid 열린 칸) 밖 픽셀엔 실외 색, 안 픽셀엔 실내 색을 곱한다. 칸 마스크는 점 샘플링이라 벽 경계에서 안팎 색이 섞이지 않는다.
    /// **바뀜** (최적화 2차 4.1, 2026-12-05): 전엔 후처리 `Hidden/APC/DayTint`(Full Screen Pass, 깊이 필요)가 했다 — 값 이름은 그대로.
    /// 하늘: 방향광을 끄면 절차 스카이박스가 갈색으로 변해(빛을 읽음) 카메라를 단색 지우기로 바꾸고, 그 색에 실외 색을 곱한다 (최대 줌아웃 모서리에만 보임).
    /// 새 물류센터는 잔디색(`CenterConfig.LawnColor`), 떨어진 사장실 방 안에서만 원래 색.
    /// 실외 = 파트(오전 · 오후 · 새벽) 색, `transitionSeconds` 동안 바뀜. 실내 = 늘 흰색(낮), 파산이면 `EconomyConfig.BankruptLight` — 페이드 없이 한 번에 (M26-6).
    /// 밤 문 빛 (2026-12-01): 새벽이면 하차장 · 상차장 문 구멍으로 실내 빛이 툰 빛기둥처럼 새어 나온다 — 문 안쪽 높은 곳 가상 광원에서
    /// 문 구멍을 지나는 점만 실내(낮) 색이 되어 바닥 · 트럭에 경계가 또렷한 사다리꼴(2단)이 생긴다. Light 없음.
    /// 문 자리 = 베이 칸의 바깥쪽 칸 경계, 옆 위치는 ParkPoint (모듈이 옮겨져도 매 프레임 따라감).
    /// 씬에 없으면 PartService가 붙인다.
    /// </summary>
    public sealed class DayLighting : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.InboundBay> inboundBays; // R3-1
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Characters.PlayerMover player; // 새 물류센터: 사장실 방 안인가
        /// <summary>디버그: 0 = 파트 따름, 1 · 2 · 3 = 그 시간대로 고정.</summary>
        public static int ForcePart;

        static readonly int ExteriorId = Shader.PropertyToID("_DayExteriorShade");
        static readonly int InteriorId = Shader.PropertyToID("_DayInteriorShade");
        static readonly int MaskId = Shader.PropertyToID("_DayInteriorMask");
        static readonly int MaskStId = Shader.PropertyToID("_DayInteriorMaskST");
        static readonly int DoorLightsId = Shader.PropertyToID("_DoorLights");
        static readonly int DoorCountId = Shader.PropertyToID("_DoorLightCount");
        static readonly int DoorStrengthId = Shader.PropertyToID("_DoorLightStrength");
        static readonly int DoorShapeId = Shader.PropertyToID("_DoorLightShape");
        const int MaxDoors = 8;      // APC_DayTint.hlsl MAX_DOOR_LIGHTS와 같게
        const int NightPart = 3;

        [SerializeField, Tooltip("실외 오전 · 오후 · 새벽 색 (화면 색에 곱함) `임시`")]
        Color[] exteriorTints = { Color.white, new Color(1f, 0.82f, 0.65f), new Color(0.35f, 0.42f, 0.65f) };
        [SerializeField, Min(0f), Tooltip("실외 시간대가 바뀌는 데 걸리는 시간 (초) `임시`")] float transitionSeconds = 4f;
        [SerializeField, Tooltip("문 빛기둥: 문 반폭 · 문 높이 · 가상 광원이 문 안쪽으로 들어간 거리 · 광원 높이 (m). 광원 높이 > 문 높이여야 바닥에서 끝난다 바닥 길이 = 거리 × 문 높이 / (광원 높이 − 문 높이). 문 = P4 Exit 구멍 4 × 4.2m (2026-12-11, 옛 셔터 5.2 × 5.74) → 바닥 약 6.3m (옛 길이 유지) `임시`")]
        Vector4 doorLightShape = new(2f, 4.2f, 8f, 9.5f);
        [SerializeField, Tooltip("하늘 색 (카메라 단색 지우기, 낮). 옛 절차 스카이박스의 아래쪽 색 (2026-12-05 캡처) `임시`")]
        Color skyColor = new(104 / 255f, 97 / 255f, 91 / 255f);

        Color exterior = Color.white;
        float night;
        float cellSize;
        readonly Vector4[] doors = new Vector4[MaxDoors];
        Texture2D mask;
        Camera sky;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ForcePart = 0;

        void Start()
        {
            exterior = ExteriorTarget();
            night = CurrentPart() == NightPart ? 1f : 0f;
            BuildMask();
            SetupSky();
            var grid = siteGrid;
            if (grid != null) grid.OnUnlocked.Subscribe(_ => BuildMask()).AddTo(this);
        }

        void Update()
        {
            var target = ExteriorTarget();
            var step = transitionSeconds > 0f ? Time.deltaTime / transitionSeconds : 1f;
            exterior = new Color(Mathf.MoveTowards(exterior.r, target.r, step), Mathf.MoveTowards(exterior.g, target.g, step), Mathf.MoveTowards(exterior.b, target.b, step), 1f);
            var parts = partService;
            var interior = parts != null && parts.Bankrupt ? Color.white * database.Economy.BankruptLight : Color.white;
            Shader.SetGlobalColor(ExteriorId, Color.white - exterior.linear); // 전역 색은 linear로 (TechStack 5.7b)
            Shader.SetGlobalColor(InteriorId, Color.white - interior); // 파산 배율은 색이 아니라 밝기 배율 — 그대로
            if (sky != null) sky.backgroundColor = (Sky.linear * exterior.linear).gamma; // 셰이더처럼 선형에서 곱함
            night = Mathf.MoveTowards(night, CurrentPart() == NightPart ? 1f : 0f, step);
            UpdateDoorLights(night * interior.r); // 파산(실내 어두움)이면 문 빛도 그만큼 약하게
        }

        void UpdateDoorLights(float strength)
        {
            var grid = siteGrid;
            if (grid == null || cellSize <= 0f) strength = 0f;
            Shader.SetGlobalFloat(DoorStrengthId, strength);
            if (strength <= 0f) return;
            var count = 0;
            foreach (var bay in inboundBays) AddDoor(grid, bay.transform.position, bay.ParkPoint, ref count);
            foreach (var bay in outboundBays) AddDoor(grid, bay.transform.position, bay.ParkPoint, ref count);
            Shader.SetGlobalVectorArray(DoorLightsId, doors);
            Shader.SetGlobalFloat(DoorCountId, count);
            Shader.SetGlobalVector(DoorShapeId, doorLightShape);
        }

        void AddDoor(SiteGrid grid, Vector3 bayPosition, Transform park, ref int count)
        {
            if (park == null || count >= MaxDoors) return; // shortcut: 9번째 문부터 빛 없음, 베이가 8개를 넘으면 늘린다
            var outward = park.forward;
            // 문 = 베이 칸 가운데에서 바깥쪽으로 반 칸 (주차장 쪽 칸 경계, SiteWalls가 벽을 비우는 자리). 옆 위치는 주차 줄
            var center = grid.CellCenter(grid.WorldToCell(bayPosition));
            var door = park.position + outward * (Vector3.Dot(center - park.position, outward) + cellSize * 0.5f);
            doors[count++] = new Vector4(door.x, door.y, door.z, Mathf.Atan2(outward.z, outward.x));
        }

        int CurrentPart()
        {
            var parts = partService;
            var part = ForcePart > 0 ? ForcePart : parts != null ? parts.Part.CurrentValue : 1;
            return Mathf.Clamp(part, 1, 3); // 0(시작 전) = 오전
        }

        Color ExteriorTarget() => exteriorTints[CurrentPart() - 1];

        Color Sky => database.Center != null && !siteGrid.RoomCells.Contains(siteGrid.WorldToCell(player.transform.position)) ? database.Center.LawnColor : skyColor;

        /// <summary>열린 칸 = 1인 마스크 (칸 1개 = 텍셀 1개, 둘레 1칸 여백 = 0).</summary>
        void BuildMask()
        {
            var grid = siteGrid;
            if (grid == null || grid.OpenedCells.Count == 0) return;
            int minCol = int.MaxValue, minRow = int.MaxValue, maxCol = int.MinValue, maxRow = int.MinValue;
            foreach (var c in grid.OpenedCells)
            {
                minCol = Mathf.Min(minCol, c.x); maxCol = Mathf.Max(maxCol, c.x);
                minRow = Mathf.Min(minRow, c.y); maxRow = Mathf.Max(maxRow, c.y);
            }
            int w = maxCol - minCol + 3, h = maxRow - minRow + 3;
            if (mask == null || mask.width != w || mask.height != h)
            {
                if (mask != null) Destroy(mask);
                mask = new Texture2D(w, h, TextureFormat.R8, false) { name = "DayInteriorMask", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            var pixels = new Color32[w * h];
            foreach (var c in grid.OpenedCells) pixels[(c.y - minRow + 1) * w + (c.x - minCol + 1)] = new Color32(255, 255, 255, 255);
            mask.SetPixels32(pixels);
            mask.Apply(false);

            // SiteGrid.WorldToCell: 열 = floor(x/size + 0.5), 행 = 1 + floor(-z/size + 0.5)
            var size = grid.CellCenter(new Vector2Int(1, 0)).x - grid.CellCenter(Vector2Int.zero).x;
            cellSize = size;
            Shader.SetGlobalTexture(MaskId, mask);
            Shader.SetGlobalVector(MaskStId, new Vector4(1f / (size * w), (1.5f - minCol) / w, -1f / (size * h), (2.5f - minRow) / h));
        }

        void SetupSky()
        {
            sky = Camera.main;
            if (sky != null) sky.clearFlags = CameraClearFlags.SolidColor; // 씬 파일은 Skybox 그대로 — Play 중에만
        }

        void OnDestroy()
        {
            Shader.SetGlobalColor(ExteriorId, Color.clear);
            Shader.SetGlobalColor(InteriorId, Color.clear);
            Shader.SetGlobalFloat(DoorStrengthId, 0f);
            if (mask != null) Destroy(mask);
        }
    }
}

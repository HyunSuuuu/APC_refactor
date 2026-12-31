using System;
using System.Collections.Generic;
using APC.Core;
using APC.Interaction;
using APC.Site;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 벽 컷아웃. 이 오브젝트(플레이어)를 가리는 벽에 원형 구멍을 뚫는다. 셰이더는 최대 8개 배열을 받지만 지금은 [0] 플레이어만 쓴다 (트럭 대상 2026-11-23 삭제).
    /// 플레이어에 붙인다. 매 프레임 위치 · 반지름을 전역 셰이더 배열로 넘기고 (Assets/Shaders/WallCutout.hlsl),
    /// Play 중에만 이름이 structurePrefixes로 시작하는 렌더러(또는 그 부모)와 extraWalls 아래 렌더러의 재질을
    /// "원래 재질(APC/Flat) 사본 + `_WALL_CUTOUT` 키워드"로 바꾼다 — 색 · 텍스처는 원래 재질 그대로 (최적화 2차 4.1, 2026-12-05).
    /// 끄면 원래 재질로 돌린다. 에셋 · 프리팹 · 기존 스크립트는 바꾸지 않는다.
    /// </summary>
    public sealed partial class WallCutout : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        const string CutoutKeyword = "_WALL_CUTOUT";
        const string MatCapToonShader = "APC/MatCapToon"; // _WALL_CUTOUT이 multi_compile이라 빌드 변형은 재질 참조 없이도 들어간다
        const string MatteShader = "APC/Matte"; // 품목 상자 M_BoxMatte (셰이더 그래프, 2026-12-18)
        const string PropShaderPrefix = "APC/APC"; // 재질별 소품 APCClay · APCMetal · APCFur · APCWood · APCPlush (셰이더 그래프, 2026-12-31)
        const string ToyToneShader = "APC/ToyTone"; // 전체 맵 장난감 재질
        const string PropToneShader = "APC/PropTone"; // 옛 소품 언릿 3톤
        const string FlatShader = "APC/Flat"; // 간판 · 유리 통 (2026-12-28)
        const string ToonShader = "APC/Toon"; // 동물 트럭 (2026-12-28)
        const string SignPrefix = "sign"; // 간판(sign_색 · 공사 울타리 Sign)은 안 뚫음 (2026-12-28 사용자)
        const string SoftToneShader = "APC/SoftTone"; // 소품 언릿 부드러운 톤 (2026-12-23)
        const int MaxTargets = 8; // WallCutout.hlsl WALL_CUTOUT_MAX와 같아야 한다
        // 기둥 표시 (WallCutout.hlsl WALL_CUTOUT_WHOLE_BIT). 재질을 나누지 않아 SRP Batcher 그대로, 이름 있는 레이어(0~3)와 안 겹침 (2026-12-01)
        const uint WholeLayerBit = 1u << 7;
        const string WholePrefix = "pillar"; // 옛 pillar_S · L, 새 Pillar (2026-12-11)
        /// <summary>이 비트가 켜진 렌더러는 뚫지 않는다 (WallCutout.hlsl WALL_CUTOUT_KEEP_BIT). 벽 재질(M_Wall)은 처음부터 컷아웃 셰이더라 재질을 안 바꾸는 것만으론 못 막는다 (북쪽 벽, 2026-12-02)</summary>
        public const uint KeepLayerBit = 1u << 6;
        /// <summary>이 비트가 켜진 렌더러는 앞뒤 판정 없이 구멍 원기둥 안을 모두 뚫는다 (WallCutout.hlsl WALL_CUTOUT_FORCE_BIT) — 플레이어를 가린다고 이미 정한 사무실 방 변 (M41-3)</summary>
        public const uint ForceLayerBit = 1u << 5;
        /// <summary>Force 조각 중 모서리 — 두 변이 섞여 셰이더가 면마다 서 · 북쪽을 건너뛴다 (WallCutout.hlsl WALL_CUTOUT_CORNER_BIT, 2026-12-12)</summary>
        public const uint CornerLayerBit = 1u << 4;
        /// <summary>선반 모델 · 올라간 상자 — 판이 여러 장이라 픽셀마다 수평 앞뒤로 뚫는다 (WallCutout.hlsl WALL_CUTOUT_SHELF_BIT, 2026-12-13)</summary>
        const uint ShelfLayerBit = 1u << 8;
        static readonly int CentersId = Shader.PropertyToID("_WallCutoutCenters");
        static readonly int ShelfId = Shader.PropertyToID("_WallCutoutShelf");
        static readonly int CullId = Shader.PropertyToID("_Cull");
        static readonly int CountId = Shader.PropertyToID("_WallCutoutCount");
        static readonly int ParamsId = Shader.PropertyToID("_WallCutoutParams");
        readonly Vector4[] centers = new Vector4[MaxTargets];

        [SerializeField, Tooltip("M_WallCutout — 셰이더(APC/MatCap, 2026-12-09)를 가려내고, 빌드에 _WALL_CUTOUT 변형이 들어가도록 참조로 둔다")] Material cutoutMaterial;
        // 구조물 · 배경만. 그 밖의 오브젝트(건물 · 트럭 · 책상 등)는 WallCutout.Occluders.cs가 찾는다 (2026-12-28)
        [SerializeField, Tooltip("이름이 이것으로 시작하면 구조물로 본다 (대소문자 무시). 렌더러 자신 또는 바로 위 부모 이름")]
        string[] structurePrefixes =
        {
            "wall_", "pillar_", "window_", "blind", "DoorPost", "DoorLintel", // 벽 · 기둥 · 창문 · 문틀
            "parking", "truck_parking",                                        // 주차장 구조물
            "street_lamp", "background",                                       // 배경 (공장 밖 나무는 안 뚫음, 2026-12-12 사용자)
            "ConstructionFence",                                               // 잠긴 칸 울타리
        };
        [SerializeField, Tooltip("이름과 상관없이 구멍을 뚫을 벽. 아래 렌더러 전부가 바뀐다")] Transform[] extraWalls;
        [SerializeField, Min(0f), Tooltip("플레이어 구멍 반지름 (m)")] float radius = 1.5f;
        [SerializeField, Min(0f), Tooltip("가장자리 디더 폭 (m)")] float softness = 0.4f;
        [SerializeField, Tooltip("구멍 중심 높이 (발밑에서 m)")] float height = 1f;
        [SerializeField, Tooltip("발 구멍 중심 높이 (발밑에서 m). 몸 가운데 기준으론 발 높이의 낮은 면(기둥 밑단 윗면)이 '뒤'로 판정돼 안 지워져서 하나 더 둔다 (2026-11-27)")] float feetHeight = 0.15f;
        [SerializeField, Min(0f), Tooltip("발 구멍 반지름 (m)")] float feetRadius = 0.9f;
        // 디더는 4x4 바이어 고정 (2026-12-01, 노이즈 · 디버그 토글 삭제). 세기를 3단계로 끊어 툰처럼
        [SerializeField, Range(0f, 1f), Tooltip("디더 3단계 사이 그라데이션 폭 (단계 한 칸 비율). 0 = 딱 끊긴 계단, 1 = 끊김 없이 부드럽게 (2026-12-01 임시)")] float stepBlend = 0.3f;
        [SerializeField, Min(0f), Tooltip("플레이어보다 이만큼(m) 카메라 쪽에 있는 벽부터 뚫는다")] float depthBias = 0.3f;
        [SerializeField, Min(0f), Tooltip("앞뒤 경계 디더 폭 (m). 카메라 쪽으로 이만큼 갈수록 점점 비운다 — 플레이어 옆 기둥이 한 번에 뚝 사라지지 않게 (2026-11-30 임시)")] float depthSoftness = 0.8f;
        [SerializeField, Min(0f), Tooltip("뚫어도 남기는 밑동 높이 (m, 바닥에서). 벽 · 기둥 · 선반에 막힌 자리가 보이게. 0 = 바닥까지 다 뚫음 (2026-12-14 임시)")] float baseHeight = 0.4f;
        [SerializeField, Min(0f), Tooltip("해금 발판(ExpansionPad) 구멍 반지름 (m). 0이면 발판은 뚫지 않는다 (2026-11-27 임시 — 발판을 벽이 가림)")] float padRadius = 1.6f;
        [SerializeField, Tooltip("해금 발판 구멍 중심 높이 (발판에서 m)")] float padHeight = 0.3f;

        [SerializeField, Min(0f), Tooltip("선반에 뚫는 플레이어 구멍 반지름 (m) (2026-12-13 임시)")] float shelfRadius = 3.4f;
        [SerializeField, Min(0f), Tooltip("선반 구멍 가장자리 디더 폭 (m). 판 · 상자 무늬가 촘촘해 벽처럼 넓으면 지저분하다 (2026-12-13 임시)")] float shelfSoftness = 1.2f;
        [SerializeField, Min(0f), Tooltip("선반 앞뒤 경계 디더 폭 (m) — 플레이어 옆줄에서 이만큼 뒤까지 점점 남긴다 (2026-12-13 임시)")] float shelfDepthSoftness = 0.3f;

        static readonly Predicate<Renderer> Destroyed = r => r == null;

        readonly Dictionary<Renderer, Material[]> originals = new();
        readonly Dictionary<Material, Material> copies = new();
        readonly HashSet<Renderer> checkedRenderers = new(); // 한 번 이름을 본 렌더러 — 다음 스캔에선 새로 생긴 것만 본다 (2026-11-30)
        readonly List<Renderer> stale = new();
        readonly System.Diagnostics.Stopwatch scanWatch = new();
        int targets; // 지금 쓰는 centers 수
        bool dirty; // 부지가 바뀜 → 이번 프레임 끝에 한 번 벽을 찾는다

        // 성능 측정용 (PerformanceHUD가 읽는다): 벽 찾기 1회 시간 · 지금까지 최대 · 횟수 · 바꾼 렌더러 수
        public static float LastScanMs { get; private set; }
        public static float MaxScanMs { get; private set; }
        public static int ScanCount { get; private set; }
        public static double TotalScanMs { get; private set; }
        public static int SwappedCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStats()
        {
            LastScanMs = MaxScanMs = ScanCount = SwappedCount = 0;
            TotalScanMs = 0;
            axesFrame = -1;
        }

        /// <summary>지금 켜진 컷아웃 (플레이어). 없으면 null.</summary>
        public static WallCutout Active { get; private set; }

        void OnEnable()
        {
            Active = this;
            dirty = true;
        }

        /// <summary>
        /// 구조물을 만드는 쪽(SiteWalls)이 만든 즉시 컷아웃 재질로 바꾼다 — 해금 프레임 스캔이 벽 조각 수백 개를 다시 찾지 않게 (2026-11-30).
        /// 컷아웃이 아직 없으면 아무것도 안 함 (켜질 때 스캔이 찾는다).
        /// 이미 본 렌더러도 바꾼다 — 처음엔 컷아웃 제외(Keep)라 스캔이 건너뛴 주차장이 시점 회전으로 풀렸을 때 (2026-12-07 사용자, 하차장 회전 뒤 안 뚫림).
        /// </summary>
        public static void Adopt(Renderer r)
        {
            var active = Active;
            if (active == null || active.cutoutMaterial == null || r == null) return;
            active.checkedRenderers.Add(r);
            if (!active.originals.ContainsKey(r)) active.Swap(r);
        }

        /// <summary>
        /// 사무실 방 벽 조각에 구멍을 뚫거나(hole) 막는다 (M41-3, SiteWalls가 카메라 → 플레이어 선분에 걸린 변만 부른다).
        /// 뚫을 땐 컷아웃 재질로 바꾸고 Force 비트(모서리 조각이면 Corner 비트도), 막을 땐 Keep 비트(재질은 둠). 컷아웃이 없으면 아무것도 안 함.
        /// </summary>
        public static void Force(Renderer r, bool hole, bool corner)
        {
            var active = Active;
            if (r == null || active == null || active.cutoutMaterial == null) return;
            if (hole)
            {
                active.checkedRenderers.Add(r);
                if (!active.originals.ContainsKey(r)) active.Swap(r);
                r.renderingLayerMask = (r.renderingLayerMask | ForceLayerBit | (corner ? CornerLayerBit : 0u)) & ~KeepLayerBit;
            }
            else if (active.originals.ContainsKey(r)) r.renderingLayerMask = (r.renderingLayerMask & ~ForceLayerBit) | KeepLayerBit;
        }

        /// <summary>
        /// 이 경계 상자가 구멍 대상 앞(카메라 쪽)에서 구멍과 겹치나 — 선반이 매 프레임 묻고, 겹칠 때만 컷아웃 재질로 바꾼다
        /// (선반 · 상자가 화면을 많이 덮어 늘 픽셀 버리기를 켜 두지 않음). 경계 상자라 실제보다 넉넉하다. 컷아웃이 없으면 false.
        /// </summary>
        public static bool Covers(Bounds bounds)
        {
            var active = Active;
            if (active == null) return false;
            if (axesFrame != Time.frameCount) // 선반마다 카메라를 다시 읽지 않게
            {
                var cam = Camera.main;
                if (cam == null) return false;
                axesFrame = Time.frameCount;
                right = cam.transform.right;
                up = cam.transform.up;
                away = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            }
            if (away.sqrMagnitude < 0.05f) return false; // 배치 화면처럼 위에서 내려다봄 — 선반이 서 있는 사람을 안 가린다
            for (var i = 0; i < active.targets; i++)
            {
                Vector3 offset = bounds.center - (Vector3)active.centers[i];
                var radius = i == 0 ? active.shelfRadius : active.centers[i].w;
                if (Mathf.Abs(Vector3.Dot(offset, right)) < Reach(bounds, right) + radius
                    && Mathf.Abs(Vector3.Dot(offset, up)) < Reach(bounds, up) + radius
                    && Vector3.Dot(offset, away) < Reach(bounds, away) + active.shelfDepthSoftness) return true;
            }
            return false;
        }

        static int axesFrame = -1;
        static Vector3 right, up, away;

        static float Reach(Bounds b, Vector3 axis) => b.extents.x * Mathf.Abs(axis.x) + b.extents.y * Mathf.Abs(axis.y) + b.extents.z * Mathf.Abs(axis.z);

        /// <summary>구멍 뚫린 선반 · 상자가 켜는 렌더링 레이어 (CargoRenderer가 인스턴싱으로 그릴 때도, R9-2).</summary>
        internal const uint ShelfLayer = ShelfLayerBit;

        /// <summary>그 재질의 구멍 사본 (뚫지 않는 셰이더 · 컷아웃 없음이면 원본). 인스턴싱으로 그리는 상자용 (R9-2).</summary>
        internal static Material CutoutOf(Material original) => Active != null && Active.cutoutMaterial != null ? Active.CutoutCopy(original) : original;

        /// <summary>구멍을 켜기 전 재질.</summary>
        internal static Material OriginalOf(Renderer r, int slot) => Active != null && Active.originals.TryGetValue(r, out var materials) ? materials[slot] : r.sharedMaterials[slot];

        /// <summary>벽이 아닌 오브젝트에 구멍을 켜고 끈다 (WallCutout.Occluders.cs — 선반은 2026-12-28 뺌). 끄면 원래 재질로. 쌓인 상자는 CargoRenderer가 `CutoutOf`로 (R9-2).</summary>
        public static void CutShelf(Renderer r, bool cut)
        {
            var active = Active;
            if (r == null || active == null || active.cutoutMaterial == null) return;
            if (cut)
            {
                if (!active.originals.ContainsKey(r)) active.Swap(r);
                r.renderingLayerMask |= ShelfLayerBit;
            }
            else if (active.originals.Remove(r, out var materials))
            {
                var now = r.sharedMaterials; // 구멍 난 동안 다른 재질로 바뀐 칸(황금 트럭 · 강화 색)은 그대로 둔다
                for (var i = 0; i < now.Length && i < materials.Length; i++)
                    if (now[i] == active.CutoutCopy(materials[i])) now[i] = materials[i];
                r.sharedMaterials = now;
                r.renderingLayerMask &= ~ShelfLayerBit;
            }
        }

        void Start()
        {
            // 구조물은 해금(벽 다시 세움 · 모듈) · 모듈 이동 · 레벨업(공사 울타리) 때만 생긴다 — 모두 그 프레임 안에서 만들어지므로 LateUpdate에서 찾으면 된다
            var grid = siteGrid;
            if (grid != null)
            {
                grid.OnUnlocked.Subscribe(_ => dirty = true).AddTo(this);
                grid.OnMoved.Subscribe(_ => dirty = true).AddTo(this);
            }
            if (gameManager != null) levelProgress.Level.Subscribe(_ => dirty = true).AddTo(this);
        }

        void LateUpdate()
        {
            // [0] = 플레이어 몸, [1] = 발, [2..] = 해금 발판 (트럭 대상은 2026-11-23 삭제)
            var center = transform.position + Vector3.up * height;
            centers[0] = new Vector4(center.x, center.y, center.z, radius);
            var feet = transform.position + Vector3.up * feetHeight;
            centers[1] = new Vector4(feet.x, feet.y, feet.z, feetRadius);
            var count = transform.localScale == Vector3.zero ? 0 : 2; // 대포 안(크기 0)에서는 보일 몸이 없다
            if (count > 0 && padRadius > 0f)
            {
                var zones = interactionZones;
                for (var i = 0; i < zones.Count && count < MaxTargets; i++)
                {
                    if (zones[i] is not ExpansionPad pad) continue;
                    var p = pad.transform.position + Vector3.up * padHeight;
                    centers[count++] = new Vector4(p.x, p.y, p.z, padRadius);
                }
            }
            Shader.SetGlobalVectorArray(CentersId, centers);
            Shader.SetGlobalFloat(CountId, count);
            targets = count;
            Shader.SetGlobalVector(ParamsId, new Vector4(stepBlend, softness, depthBias, depthSoftness));
            Shader.SetGlobalVector(ShelfId, new Vector4(shelfRadius, shelfSoftness, shelfDepthSoftness, baseHeight));

            UpdateOccluders();

            // 예전엔 0.5초마다 훑었다 — 실기기 TycoonTest에서 1회 12.7ms · GC 절반이라 바꿈 (2026-11-20)
            if (!dirty || cutoutMaterial == null) return;
            dirty = false;

            scanWatch.Restart();
            Scan();
            scanWatch.Stop();
            LastScanMs = (float)scanWatch.Elapsed.TotalMilliseconds;
            MaxScanMs = Mathf.Max(MaxScanMs, LastScanMs);
            ScanCount++;
            TotalScanMs += LastScanMs;
            SwappedCount = originals.Count;
        }

        void Scan()
        {
            // 해금 때 지워진 옛 벽 조각은 목록에서 뺀다
            stale.Clear();
            foreach (var r in originals.Keys)
                if (r == null) stale.Add(r);
            foreach (var r in stale) originals.Remove(r);
            checkedRenderers.RemoveWhere(Destroyed);

            // 부지가 바뀔 때만 불린다 (타이쿤 시험 실기기 약 7ms, 해금 프레임에 한 번). 이름 비교는 처음 보는 렌더러만 (2026-11-30)
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (checkedRenderers.Add(r) && !originals.ContainsKey(r) && (r.renderingLayerMask & KeepLayerBit) == 0 && IsWall(r.transform)) Swap(r);
            if (extraWalls == null) return;
            foreach (var root in extraWalls)
                if (root != null)
                    foreach (var r in root.GetComponentsInChildren<Renderer>())
                        if (!originals.ContainsKey(r)) Swap(r);
        }

        public bool IsWall(Transform t) => !IsSign(t) && (HasWallName(t.name) || (t.parent != null && HasWallName(t.parent.name)));

        // 씬에 저장된 이름 목록에는 sign_이 남아 있어 먼저 거른다
        static bool IsSign(Transform t) => t.name.StartsWith(SignPrefix, StringComparison.OrdinalIgnoreCase) || (t.parent != null && t.parent.name.StartsWith(SignPrefix, StringComparison.OrdinalIgnoreCase));

        bool HasWallName(string objectName)
        {
            foreach (var prefix in structurePrefixes)
                if (!string.IsNullOrEmpty(prefix) && objectName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        void Swap(Renderer r)
        {
            var shared = r.sharedMaterials;
            originals[r] = shared;
            var swapped = new Material[shared.Length];
            for (var i = 0; i < shared.Length; i++) swapped[i] = CutoutCopy(shared[i]);
            r.sharedMaterials = swapped;
            if (IsPillar(r.transform)) r.renderingLayerMask |= WholeLayerBit; // 기둥은 피벗 하나로 앞뒤 판정
        }

        /// <summary>피벗 하나로 앞뒤를 정하는 기둥인가 (이름이 pillar로 시작). SiteWalls.Merge가 이것은 안 합친다.</summary>
        public static bool IsPillar(Transform t)
            => t.name.StartsWith(WholePrefix, StringComparison.OrdinalIgnoreCase)
               || (t.parent != null && t.parent.name.StartsWith(WholePrefix, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// cutoutMaterial과 같은 셰이더(APC/MatCap) 재질은 사본을 만들어 컷아웃 키워드를 켠다 — APC/Flat · APC/Toon도 (2026-12-28) (옛 URP Lit · fbx 내장 3ds Max 재질도 이제 APC/Flat — FlatMaterialImport).
        /// 이미 켜진 재질(M_Wall)과 다른 셰이더(TMP 등)는 그대로 둔다.
        /// APC/MatCapToon(P4 벽 M_P4Wall · 소품 M_Prop, 2026-12-11)도 뚫는다 — 컷아웃이 외곽선 패스에도 적용된다.
        /// </summary>
        Material CutoutCopy(Material original)
        {
            if (original == null || original.IsKeywordEnabled(CutoutKeyword)) return original;
            var boxShader = original.shader.name is MatCapToonShader or MatteShader or ToyToneShader or PropToneShader or SoftToneShader || original.shader.name.StartsWith(PropShaderPrefix, StringComparison.Ordinal);
            if (original.shader != cutoutMaterial.shader && !boxShader && original.shader.name is not (FlatShader or ToonShader)) return original;
            if (copies.TryGetValue(original, out var copy)) return copy;
            copy = new Material(original) { name = original.name + " (Cutout)" };
            copy.EnableKeyword(CutoutKeyword);
            if (boxShader && copy.HasProperty(CullId)) copy.SetFloat(CullId, 0f); // 양면: 셰이더가 뒷면을 밑동 안에서만 그려 잘린 단면을 채운다 (2026-12-15)
            copies[original] = copy;
            return copy;
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            checkedRenderers.Clear();
            Shader.SetGlobalFloat(CountId, 0f); // 대상 0개 → 셰이더가 아무것도 안 버림
            foreach (var (r, materials) in originals)
                if (r != null)
                {
                    r.sharedMaterials = materials;
                    r.renderingLayerMask &= ~(WholeLayerBit | ForceLayerBit | CornerLayerBit | ShelfLayerBit);
                }
            originals.Clear();
            holed.Clear();
            occluders.Clear();
            units.Clear();
            foreach (var copy in copies.Values) Destroy(copy);
            copies.Clear();
        }
    }
}

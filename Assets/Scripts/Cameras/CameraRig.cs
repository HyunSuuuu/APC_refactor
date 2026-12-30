using System.Collections.Generic;
using APC.Controls;
using APC.Core;
using APC.Data;
using DG.Tweening;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using VContainer;

namespace APC.Cameras
{
    public enum CameraMode
    {
        /// <summary>쿼터뷰 고정 각도로 플레이어를 따라간다.</summary>
        Follow,

        /// <summary>드래그로 맵 이동, 핀치로 줌. 조이스틱은 꺼진다.</summary>
        Free,
    }

    /// <summary>
    /// 쿼터뷰 카메라 (GDD 3.2). 바닥 위의 초점(focus)을 기준으로 고정 각도·거리에 카메라를 둔다.
    /// 각도 · 거리 · 렌즈는 모두 ControlsConfig에서 매 프레임 읽으므로 Play 중 수정이 바로 반영된다.
    /// Play 전 에디터에서도 config대로 플레이어를 비춰 미리 볼 수 있다. Main Camera에 붙인다.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] Vfx.VfxPool vfx; // R14: 이펙트 보이기 조건을 넣어 줌
        [SerializeField] Transform target;
        Transform watched; // 알바를 탭하면 그 알바를 따라감, 다시 탭하면 플레이어로 (2026-12-16 사용자)

        /// <summary>따라가는 대상: 지켜보는 알바(퇴근 · 해고로 꺼지면 플레이어) 또는 플레이어.</summary>
        Transform Followed => watched != null && watched.gameObject.activeInHierarchy ? watched : target;
        public Transform Watching => watched;

        /// <summary>지켜보는 동안 화면 아래를 덮는 창의 윗선 높이 (0 ~ 1). 그 위 빈 곳에 알바가 오게 화면을 민다 (2026-12-30).</summary>
        public float Covered { get; set; }
        float lift, liftVelocity;
        const float LiftDamping = 0.12f; // `임시`

        const float LabelShowMargin = 2f; // 숨김 거리 근처에서 깜빡이지 않게: 이만큼 더 가까워져야 다시 보임
        const float VfxScreenMargin = 0.1f; // `임시` 화면 밖이라도 이만큼(뷰포트 비율) 안이면 이펙트를 터뜨린다 — 큰 연기는 가장자리에서 퍼져 들어옴

        readonly ReactiveProperty<CameraMode> mode = new(CameraMode.Follow);
        readonly ReactiveProperty<bool> zoomedOut = new(false);
        readonly HashSet<int> uiPointers = new();
        readonly List<PointerSample> dragPointers = new();

        Camera cam;
        ControlsConfig config;
        Vector3 focus;
        Vector3 focusVelocity;
        float distance;
        float shownDefault; // 지난 프레임의 기본 거리 — 자유 모드에서도 인스펙터로 고친 값이 바로 보이게
        Tween returnTween;
        bool spotlight; // 튜토리얼 강조 중: 플레이어를 따라가지 않는다
        bool topDown;   // 벨트 설치 상태 (GDD 7.7): 따라가지 않고 바깥(BeltPlacer)이 이동 · 줌
        float topDownBlend; // 0 = config 각도, 1 = 위에서 보기 각도(topDownPitch · topDownYaw)
        float topDownPitch = 90f; // 벨트 = 수직 90, 오브젝트 배치 = PlacementCameraConfig (M31-5)
        float topDownYaw;
        bool topDownTurns; // 위에서 보기도 시점 회전(yawOffset)을 따르나 — 오브젝트 배치 = 예 (M43-3), 벨트 = 아니오 (격자가 화면과 나란히)
        float topDownMaxDistance;
        float yawOffset; // 시점 회전 (M38-1): 0 → 90 → 180 → 270, 도는 동안은 사이 값
        Tween rotateTween;
        Transform sun;
        Quaternion sunBase; // 셰이딩 빛 방향. 방향광 자체는 Play 중 그림자 방향으로 돌린다 (SunShadows)
        static readonly int ShadeDirId = Shader.PropertyToID("_APC_ShadeDir");
        static readonly int LightColorId = Shader.PropertyToID("_APC_LightColor");

        const float RideZoom = 1.9f;    // 대포를 타면 이만큼 물러난다 `임시`
        const float RideDamping = 0.08f; // 빠르게 나는 플레이어를 놓치지 않게 `임시`
        float rideZoom = 1f;

        /// <summary>플레이어가 대포를 타는 중 (`CannonRide`).</summary>
        public bool Riding { get; set; }

        const float RotateDuration = 0.3f; // `임시` (GDD 3.2)

        // 알바 끌기 화면 이동 (2026-12-13 사용자): 손가락이 화면 가장자리 띠에 들어가면 그쪽으로 민다 `임시`
        const float EdgeBand = 0.12f;     // 띠 두께 = 화면 짧은 변 × 이 값
        const float EdgePanSpeed = 18f;   // 띠 맨 끝에서 초당 m (기본 거리 기준, 줌아웃하면 비례해 빨라짐)
        bool dragPan;     // 알바를 끄는 중 — 추적 카메라도 플레이어를 따라가지 않는다
        bool dragPanned;  // 이번 끌기에서 실제로 밀었나 (놓으면 추적 모드는 플레이어로 돌아옴)

        public ReadOnlyReactiveProperty<CameraMode> Mode => mode;

        /// <summary>카메라 Yaw. 조이스틱 입력을 화면 기준 방향으로 바꿀 때 쓴다.</summary>
        public float Yaw => config != null ? BaseYaw + yawOffset : transform.eulerAngles.y;

        /// <summary>시점 회전 단계 0~3 (시계 방향 90°씩, M38-1). 다 돈 뒤에 바뀐다 — 셰이딩 · 바깥 벽이 따라 바뀐다.</summary>
        public static ReactiveProperty<int> Quarter { get; } = new(0);

        /// <summary>단계만큼 돌린 각도 (도).</summary>
        public static float QuarterYaw => Quarter.Value * 90f;

        /// <summary>줌아웃해서 `LabelHideDistance`보다 멀다 (용량 글자 숨김, 2026-11-30).</summary>
        public ReadOnlyReactiveProperty<bool> ZoomedOut => zoomedOut;

        /// <summary>곡면 시험의 자체 카메라 (원근 · 각도). 꺼졌으면 null = ControlsConfig 그대로.</summary>
        CurvedWorldConfig Lens => Application.isPlaying && database != null && database.Center != null && database.Center.Curved is { OwnCamera: true } own ? own : null;
        float BasePitch => Lens is { } own ? own.Pitch : config.Pitch;
        float BaseYaw => Lens is { } own ? own.Yaw : config.Yaw;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (!Application.isPlaying) return;
            zoomedOut.Subscribe(far => Visuals.OutlinePasses.GameZoomedOut = far).AddTo(this); // 렌더 콜백(static)에 값만 넘김 (R2-5)
        }

        /// <summary>이펙트를 터뜨릴 자리인가: 화면 밖(가장자리 여유 `VfxScreenMargin`)이면 아니고, 줌아웃(발자국 · 외곽선 · 용량 글자와 같은 기준)이면 큰 것만.</summary>
        bool ShowsVfx(Vector3 position, bool showZoomedOut)
        {
            if (zoomedOut.Value && !showZoomedOut) return false;
            var v = cam.WorldToViewportPoint(position);
            return v.z > 0f && v.x > -VfxScreenMargin && v.x < 1f + VfxScreenMargin && v.y > -VfxScreenMargin && v.y < 1f + VfxScreenMargin;
        }

        /// <summary>줌아웃하면 끄고 다시 다가가면 켠다 (선반 · 보관함 용량 글자). 꺼진 동안은 글자가 바뀌어도 메시를 다시 만들지 않는다.</summary>
        public void HideWhenZoomedOut(Behaviour target, Component owner)
        {
            if (target == null) return;
            zoomedOut.Subscribe(far => target.enabled = !far).AddTo(owner);
        }

        void Start()
        {
            var light = RenderSettings.sun;
            if (light != null)
            {
                sun = light.transform;
                sunBase = sun.rotation;
                // 빛 없는 셰이더(APC/Flat · Toon)의 가상 빛 (최적화 2차 4.1): 씬 방향광의 색 · 방향만 읽는다 (Play 중엔 아래에서 끔). 에디터에서도 보이게 Play 확인 전에
                Shader.SetGlobalColor(LightColorId, light.color.linear * light.intensity);
                Shader.SetGlobalVector(ShadeDirId, -sun.forward);
            }
            if (!Application.isPlaying) return;
            if (sun != null) TurnSun(0f);
            if (vfx != null) vfx.CanShow = ShowsVfx; // 보일 자리만 터뜨림 (R14: 원본 정적 VfxPool.CanShow → 주입 풀, 주입이 끝난 Start에서)
            config = database.Controls;
            distance = shownDefault = config.DefaultDistance;
            focus = target != null ? target.position : Vector3.zero;
            Quarter.Value = 0; // 세이브에 안 남김 `임시` — 씬을 다시 열면 처음 방향
            ApplyCamera();
            Visuals.CurvedWorld.Attach(this, cam, database); // 곡면 렌더링 시험 (2026-12-30)
        }

        /// <summary>0 = 게임 화면, 1 = 위에서 보는 화면 (배치 · 기찻길 그리기).</summary>
        public float TopDownBlend => topDownBlend;

        /// <summary>HUD [↻] 버튼 (M38-1, GDD 3.2): 시계 방향 90°. 빛도 같이 돌고, 다 돈 뒤 Quarter가 바뀐다.</summary>
        public void RotateClockwise()
        {
            if (config == null || rotateTween != null) return;
            var next = (Quarter.Value + 1) & 3;
            var from = yawOffset;
            rotateTween = DOVirtual.Float(from, from + 90f, RotateDuration, v =>
                {
                    yawOffset = v;
                    if (sun != null) TurnSun(v);
                })
                .SetEase(Ease.InOutCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    yawOffset = next * 90f;
                    rotateTween = null;
                    Quarter.Value = next;
                    foreach (var shade in FindObjectsByType<Visuals.PaletteShade>(FindObjectsInactive.Include, FindObjectsSortMode.None)) shade.Apply();
                });
        }

        /// <summary>셰이딩 빛과 그림자 빛을 시점과 같이 돌린다.</summary>
        void TurnSun(float yaw)
        {
            var shade = Quaternion.Euler(0f, yaw, 0f) * sunBase;
            Shader.SetGlobalVector(ShadeDirId, -(shade * Vector3.forward));
            sun.rotation = Visuals.SunShadows.Rotation(shade);
        }

        void OnDestroy()
        {
            if (Application.isPlaying) Visuals.OutlinePasses.GameZoomedOut = false;
            if (vfx != null && vfx.CanShow == (System.Func<Vector3, bool, bool>)ShowsVfx) vfx.CanShow = null;
            mode.Dispose();
            zoomedOut.Dispose();
        }

#if UNITY_EDITOR
        void OnEnable() => ControlsConfig.EditorValuesChanged += OnConfigEdited;

        void OnDisable() => ControlsConfig.EditorValuesChanged -= OnConfigEdited;

        void OnConfigEdited()
        {
            if (Application.isPlaying || this == null) return;
            PreviewInEditor();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
#endif

        void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                PreviewInEditor();
                return;
            }
            if (config == null) return;
            if (shownDefault != config.DefaultDistance && mode.Value == CameraMode.Free) distance = config.ClampDistance(config.DefaultDistance);
            shownDefault = config.DefaultDistance;

            if (mode.Value == CameraMode.Free)
            {
                HandleFreeInput();
                if (watched != null && watched.gameObject.activeInHierarchy && returnTween == null && !dragPan)
                    focus = Vector3.SmoothDamp(focus, watched.position, ref focusVelocity, config.FollowDamping);
                ClampFocusToSite();
            }
            else if (returnTween == null && !spotlight && !topDown && !dragPan)
            {
                rideZoom = Mathf.MoveTowards(rideZoom, Riding ? RideZoom : 1f, Time.unscaledDeltaTime * 2f);
                distance = config.DefaultDistance * rideZoom;
                if (Followed != null) focus = Vector3.SmoothDamp(focus, Followed.position, ref focusVelocity, Riding ? RideDamping : config.FollowDamping);
            }

            lift = Mathf.SmoothDamp(lift, watched != null && !spotlight && !topDown ? Covered : 0f, ref liftVelocity, LiftDamping, Mathf.Infinity, Time.unscaledDeltaTime);
            ApplyCamera();
        }

        /// <summary>에디터(Play 전): config대로 플레이어를 비춘다. 값이 같으면 건드리지 않아 씬이 바뀐 것으로 표시되지 않는다.</summary>
        void PreviewInEditor()
        {
            if (target == null) return;
            var manager = FindFirstObjectByType<GameManager>();
            var controls = manager != null && manager.Database != null ? manager.Database.Controls : null;
            if (controls == null) return;

            if (cam == null) cam = GetComponent<Camera>();
            config = controls;
            focus = target.position;
            distance = controls.DefaultDistance;
            ApplyCamera();
        }

        /// <summary>따라가는 대상 위치로 바로 (순간이동 뒤 화면이 미끄러지지 않게).</summary>
        public void SnapToTarget()
        {
            if (Followed == null || config == null) return;
            focus = Followed.position;
            focusVelocity = Vector3.zero;
            ApplyCamera();
        }

        /// <summary>HUD 카메라 버튼. 추적 ↔ 자유 전환.</summary>
        public void ToggleMode()
        {
            if (mode.Value == CameraMode.Follow)
            {
                EnterFree();
                return;
            }
            FollowPlayer(); // 버튼 = '내 캐릭터로'
        }

        void EnterFree()
        {
            returnTween?.Kill();
            returnTween = null;
            uiPointers.Clear();
            watched = null;
            mode.Value = CameraMode.Free;
        }

        /// <summary>알바 지켜보기 (null = 그만, 플레이어로): 그 알바에게 부드럽게 옮겨 간다. 자유(카메라) 모드면 모드 · 줌은 그대로 위치만 따라가고, 그만두면 자유 모드여도 플레이어로 돌아온다 (2026-12-30 사용자).</summary>
        public void Watch(Transform who)
        {
            if (who == null) watched = null; // 강조 · 설치 중에 시트가 닫혀도 풀린다
            if (spotlight || topDown) return;
            watched = who;
            if (who == null || mode.Value == CameraMode.Follow)
            {
                ReturnToFollow();
                return;
            }
            returnTween?.Kill(); // LookAt 이동 중이면 멈춤
            returnTween = null;
            focusVelocity = Vector3.zero;
        }

        /// <summary>Toast를 누르면 그곳으로 (M50-15): 자유 모드로 바꿔 초점만 옮긴다 — HUD 버튼이 '내 캐릭터로'가 된다. zoomTo가 있으면 그 거리까지 당기거나 물러난다.</summary>
        public void LookAt(Vector3 point, float zoomTo = 0f)
        {
            if (spotlight || topDown) return;
            EnterFree();
            var startFocus = focus;
            var startDistance = distance;
            var goal = zoomTo > 0f ? config.ClampDistance(zoomTo) : startDistance;
            returnTween = DOVirtual.Float(0f, 1f, config.ReturnDuration, t =>
                {
                    focus = Vector3.Lerp(startFocus, point, t);
                    if (zoomTo > 0f) distance = Mathf.Lerp(startDistance, goal, t);
                })
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() => returnTween = null);
        }

        /// <summary>플레이어 위치 · 기본 거리로 부드럽게 돌아온다 (0.4초).</summary>
        public void FollowPlayer()
        {
            watched = null;
            ReturnToFollow();
        }

        void ReturnToFollow()
        {
            returnTween?.Kill(); // LookAt 이동 중이면 멈춤
            mode.Value = CameraMode.Follow;
            var startFocus = focus;
            var startDistance = distance;
            returnTween = DOVirtual.Float(0f, 1f, config.ReturnDuration, t =>
                {
                    var goal = Followed != null ? Followed.position : startFocus;
                    focus = Vector3.Lerp(startFocus, goal, t);
                    distance = Mathf.Lerp(startDistance, config.DefaultDistance, t);
                })
                .SetEase(Ease.OutCubic)
                .SetUpdate(true) // 튜토리얼 강조 뒤 멈춘 시간에서도 돌아온다
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    returnTween = null;
                    focusVelocity = Vector3.zero;
                });
        }

        /// <summary>
        /// 튜토리얼 강조 (GDD 12): 카메라를 `point`로 옮기고 기본 거리 × `zoom`으로 확대한다. 시간이 멈춰 있어도 움직인다 (unscaled).
        /// 끝나면 EndSpotlight로 플레이어에게 돌아온다.
        /// </summary>
        public Tween Spotlight(Vector3 point, float zoom, float duration)
        {
            returnTween?.Kill();
            returnTween = null;
            mode.Value = CameraMode.Follow;
            spotlight = true;
            var startFocus = focus;
            var startDistance = distance;
            var goalDistance = config.DefaultDistance * zoom;
            return DOVirtual.Float(0f, 1f, duration, t =>
                {
                    focus = Vector3.Lerp(startFocus, point, t);
                    distance = Mathf.Lerp(startDistance, goalDistance, t);
                })
                .SetEase(Ease.InOutCubic)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        /// <summary>땅 전체가 화면에 들어오는 강조 배율 (<see cref="Spotlight"/>의 zoom). 비스듬히 봐서 대각선 길이로 잡는다.</summary>
        public float ZoomToFit(Rect land)
        {
            var across = land.size.magnitude * 1.05f; // 화면 가로로 필요한 m
            var high = across * Mathf.Sin(BasePitch * Mathf.Deg2Rad);
            var goal = Mathf.Max(high, across / Mathf.Max(0.1f, cam.aspect)) * 0.5f;
            return goal / (config.Orthographic ? OrthographicPerDistance : Mathf.Tan(config.FieldOfView * 0.5f * Mathf.Deg2Rad)) / config.DefaultDistance;
        }

        public void EndSpotlight()
        {
            spotlight = false;
            ReturnToFollow();
        }

        /// <summary>
        /// 벨트 설치 상태 (GDD 7.7): 위에서 수직으로 내려다보며(Yaw 0 = 격자가 화면과 나란히) area 전체가 보이게 줌아웃한다. 시간이 멈춰도 움직인다.
        /// 이동 · 줌은 PanTopDown · ZoomTopDown, 끝나면 EndTopDown으로 플레이어에게 돌아온다.
        /// </summary>
        public void BeginTopDown(Bounds area, float duration, float pitch = 90f, float yaw = 0f, bool turns = false)
        {
            returnTween?.Kill();
            returnTween = null;
            mode.Value = CameraMode.Follow;
            topDown = true;
            topDownPitch = pitch; // 오브젝트 배치 = 비스듬히 (M31-5)
            topDownYaw = yaw;
            topDownTurns = turns;
            // area가 들어가는 거리
            var halfHeight = Mathf.Max(area.extents.z, area.extents.x / Mathf.Max(0.1f, cam.aspect)) * 1.1f;
            var goal = config.Orthographic
                ? halfHeight / OrthographicPerDistance
                : halfHeight / Mathf.Tan(config.FieldOfView * 0.5f * Mathf.Deg2Rad);
            topDownMaxDistance = Mathf.Max(goal, config.MaxDistance) * 1.5f;
            var startFocus = focus;
            var startDistance = distance;
            var startBlend = topDownBlend;
            var center = new Vector3(area.center.x, 0f, area.center.z);
            returnTween = DOVirtual.Float(0f, 1f, duration, t =>
                {
                    focus = Vector3.Lerp(startFocus, center, t);
                    distance = Mathf.Lerp(startDistance, goal, t);
                    topDownBlend = Mathf.Lerp(startBlend, 1f, t);
                })
                .SetEase(Ease.InOutCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() => returnTween = null);
        }

        /// <summary>설치 상태: 화면의 from 아래 바닥 지점이 to로 따라오게 옮긴다.</summary>
        public void PanTopDown(Vector2 from, Vector2 to)
        {
            if (topDown && TryGroundPoint(from, out var a) && TryGroundPoint(to, out var b)) focus += a - b;
        }

        /// <summary>설치 상태: 거리 × factor (1보다 작으면 확대).</summary>
        public void ZoomTopDown(float factor)
        {
            if (topDown) distance = Mathf.Clamp(distance * factor, config.MinDistance, topDownMaxDistance);
        }

        public void EndTopDown()
        {
            if (!topDown) return;
            topDown = false;
            returnTween?.Kill();
            var startBlend = topDownBlend;
            DOVirtual.Float(startBlend, 0f, config.ReturnDuration, t => topDownBlend = t).SetUpdate(true).SetLink(gameObject);
            ReturnToFollow();
        }

        /// <summary>
        /// 알바를 끄는 동안(StaffDragger) · 벨트를 끌어 그리는 동안(BeltPlacer, M50-11) 매 프레임: 손가락이 화면 가장자리 띠 안이면 그쪽으로 화면을 민다 (깊이 들어갈수록 빠르게).
        /// 그 방향 화면 끝의 바닥이 부지(열린 칸) 밖 반 칸(6m)을 넘으면 더 안 민다.
        /// </summary>
        public void DragEdgePan(Vector2 pointer)
        {
            if (config == null || spotlight || (topDown && returnTween != null)) return; // 위에서 보기로 올라가는 중이면 끝난 뒤부터
            if (!dragPan)
            {
                dragPan = true;
                dragPanned = false;
                returnTween?.Kill();
                returnTween = null;
            }
            var size = new Vector2(Screen.width, Screen.height);
            var band = Mathf.Min(size.x, size.y) * EdgeBand;
            var push = new Vector2(EdgePush(pointer.x, size.x, band), EdgePush(pointer.y, size.y, band)); // −1 ~ 1
            if (push == Vector2.zero) return;
            // 화면 방향 → 바닥 방향 (카메라 오른쪽 · 위를 바닥에 눕힘)
            var right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            var up = Vector3.ProjectOnPlane(transform.up, Vector3.up).normalized;
            var move = (right * push.x + up * push.y) * (EdgePanSpeed * distance / config.DefaultDistance * Time.unscaledDeltaTime);
            // 미는 쪽 화면 끝의 바닥 지점이 부지 + 반 칸 밖으로 나가지 않게
            var grid = siteGrid;
            var edgeScreen = new Vector2(push.x > 0f ? size.x : push.x < 0f ? 0f : pointer.x, push.y > 0f ? size.y : push.y < 0f ? 0f : pointer.y);
            if (grid != null && grid.TryGetOpenRect(out var site) && TryGroundPoint(edgeScreen, out var edge))
            {
                var margin = grid.CellSize * 0.5f;
                var limit = Rect.MinMaxRect(site.xMin - margin, site.yMin - margin, site.xMax + margin, site.yMax + margin);
                move.x = move.x > 0f ? Mathf.Min(move.x, Mathf.Max(0f, limit.xMax - edge.x)) : Mathf.Max(move.x, Mathf.Min(0f, limit.xMin - edge.x));
                move.z = move.z > 0f ? Mathf.Min(move.z, Mathf.Max(0f, limit.yMax - edge.z)) : Mathf.Max(move.z, Mathf.Min(0f, limit.yMin - edge.z));
            }
            move.y = 0f;
            if (move.sqrMagnitude < 1e-8f) return;
            focus += move;
            dragPanned = true;
        }

        // 띠 안 깊이: 왼쪽 · 아래 끝 = −1, 오른쪽 · 위 끝 = 1, 띠 밖 = 0
        static float EdgePush(float p, float length, float band)
        {
            if (p < band) return -Mathf.Clamp01((band - p) / band);
            if (p > length - band) return Mathf.Clamp01((p - (length - band)) / band);
            return 0f;
        }

        /// <summary>알바를 놓거나 끌기가 끝남: 추적 모드에서 화면을 밀었으면 플레이어로 돌아온다.</summary>
        public void EndDragPan()
        {
            if (!dragPan) return;
            dragPan = false;
            if (dragPanned && mode.Value == CameraMode.Follow && !spotlight && !topDown) ReturnToFollow();
            dragPanned = false;
        }

        /// <summary>화면 위치 → 바닥(y = 0) 지점.</summary>
        public bool ScreenToGround(Vector2 screenPosition, out Vector3 point) => TryGroundPoint(screenPosition, out point);

        void HandleFreeInput()
        {
            var gm = gameManager;
            if (gm != null && gm.IsGameplayInputBlocked) return;

            CollectDragPointers();

            if (dragPointers.Count == 1)
            {
                // 손가락 아래의 바닥 지점이 손가락을 따라오도록 초점을 옮긴다.
                var pointer = dragPointers[0];
                if (pointer.Delta.sqrMagnitude > 0f &&
                    TryGroundPoint(pointer.PreviousPosition, out var from) &&
                    TryGroundPoint(pointer.Position, out var to))
                {
                    focus += from - to;
                }
            }
            else if (dragPointers.Count >= 2)
            {
                var a = dragPointers[0];
                var b = dragPointers[1];
                var before = Vector2.Distance(a.PreviousPosition, b.PreviousPosition);
                var now = Vector2.Distance(a.Position, b.Position);
                if (before > 1f && now > 1f) distance = config.ClampDistance(distance * before / now);
            }

            // 에디터 · PC: 마우스 휠 줌
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var scroll = mouse.scroll.ReadValue().y;
                if (!Mathf.Approximately(scroll, 0f))
                    distance = config.ClampDistance(distance - Mathf.Sign(scroll) * config.ScrollZoomStep);
            }
        }

        /// <summary>
        /// 자유 시점에서 화면 가운데(초점)가 건물(열린 칸) + 반 칸 밖으로 못 나가게 — 건물이 화면에서 사라질 만큼 벗어나지 않게 (2026-12-15 사용자).
        /// 최대 줌아웃 거리는 기획이 정한다(ControlsConfig.maxDistance).
        /// </summary>
        void ClampFocusToSite()
        {
            var grid = siteGrid;
            if (grid == null || !grid.TryGetOpenRect(out var site)) return;
            var margin = grid.CellSize * 0.5f;
            focus.x = Mathf.Clamp(focus.x, site.xMin - margin, site.xMax + margin);
            focus.z = Mathf.Clamp(focus.z, site.yMin - margin, site.yMax + margin);
        }

        /// <summary>UI 위에서 시작하지 않은 포인터만 모은다.</summary>
        void CollectDragPointers()
        {
            dragPointers.Clear();
            foreach (var pointer in PointerInput.Active)
            {
                if (pointer.Phase == TouchPhase.Began && UiHitTest.IsOverUi(pointer.Position)) uiPointers.Add(pointer.Id);

                if (pointer.IsEnding)
                {
                    uiPointers.Remove(pointer.Id);
                    continue;
                }
                // 알바를 잡은 손가락은 화면을 밀지 않는다 (2026-12-01 — 카메라 모드에서 알바 끌기와 화면 이동이 같이 됐다, 조이스틱과 같은 규칙)
                if (!uiPointers.Contains(pointer.Id) && !Controls.StaffDragger.ClaimsPointer(pointer.Id)) dragPointers.Add(pointer);
            }
        }

        bool TryGroundPoint(Vector2 screenPosition, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screenPosition);
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out var enter))
            {
                point = ray.GetPoint(enter);
                return true;
            }
            point = default;
            return false;
        }

        // 직교 카메라는 크기가 거리와 무관해 앞면이 카메라 뒤여도 된다. 0.3이면 줌인 · 화면 아래쪽에서 높은 선반(12.55m)이 잘려 속이 보인다 (2026-12-13)
        const float OrthographicNear = -50f;

        // 직교 투영은 거리로 크기가 안 바뀌므로 화면 세로 절반(m) = 거리 × 이 값. 기본 거리로 나누지 않는다 — 나누면 기본 거리를 바꿔도 추적 화면이 그대로다 (2026-12-14)
        const float OrthographicPerDistance = 0.5f;

        const float FlatFov = 6f; // 배치 화면으로 갈 때 이만큼 좁힌 뒤 직교로 바꾼다 — 갑자기 튀지 않게

        void ApplyCamera()
        {
            var rotation = Quaternion.Euler(Mathf.Lerp(BasePitch, topDownPitch, topDownBlend), Mathf.LerpAngle(BaseYaw + yawOffset, topDownYaw + (topDownTurns ? yawOffset : 0f), topDownBlend), 0f);
            var lens = topDownBlend < 0.999f ? Lens : null; // 배치 화면은 원래대로 직교
            var fov = lens != null ? Mathf.Lerp(lens.FieldOfView, FlatFov, topDownBlend) : config.FieldOfView;
            // 자체 카메라: 화면 가운데 크기가 직교일 때와 같은 거리만큼 물러난다 → 확대 · 강조 거리 값을 그대로 쓴다
            var boom = lens != null ? distance * OrthographicPerDistance / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) : distance;
            var position = focus + Vector3.up * config.FocusHeight + rotation * new Vector3(0f, 0f, -boom);
            if (lift != 0f)
            {
                // 창 위 빈 곳을 온 화면으로 친 자리로: 초점이 발보다 높아(FocusHeight) 가까이 볼수록 발이 아래에 있다 → 그만큼 더 민다
                var half = distance * (config.Orthographic ? OrthographicPerDistance : Mathf.Tan(config.FieldOfView * 0.5f * Mathf.Deg2Rad));
                position -= rotation * Vector3.up * (lift * (half + config.FocusHeight * Mathf.Cos(BasePitch * Mathf.Deg2Rad)));
            }
            var limit = config.LabelHideDistance;
            if (zoomedOut.Value ? distance < limit - LabelShowMargin : distance > limit) zoomedOut.Value = !zoomedOut.Value;
            if (transform.position != position || transform.rotation != rotation)
                transform.SetPositionAndRotation(position, rotation);

            var flat = config.Orthographic && lens == null;
            if (!flat && cam.nearClipPlane <= 0f) cam.nearClipPlane = 0.3f; // 직교에서만 음수를 쓸 수 있다
            if (cam.orthographic != flat) cam.orthographic = flat;
            if (lens != null)
            {
                cam.fieldOfView = fov;
                cam.orthographicSize = distance * OrthographicPerDistance; // 글자 크기 · 곡면 세기가 이 값으로 확대 정도를 잰다
                cam.nearClipPlane = Mathf.Max(0.3f, boom * 0.2f);
            }
            else if (config.Orthographic)
            {
                var size = distance * OrthographicPerDistance;
                if (!Mathf.Approximately(cam.orthographicSize, size)) cam.orthographicSize = size;
                if (cam.nearClipPlane != OrthographicNear) cam.nearClipPlane = OrthographicNear;
            }
            else if (!Mathf.Approximately(cam.fieldOfView, config.FieldOfView))
            {
                cam.fieldOfView = config.FieldOfView;
            }
        }
    }
}

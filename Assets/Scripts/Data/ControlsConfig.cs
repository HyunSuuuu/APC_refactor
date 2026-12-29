using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 조이스틱 · 카메라 (GDD 3.1, 3.2). 카메라 값은 Play 중에도 바로 적용되고,
    /// Play 전 에디터에서도 Game 뷰에 미리 보인다 (CameraRig).
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Controls Config", fileName = "ControlsConfig")]
    public sealed class ControlsConfig : ScriptableObject
    {
        [Header("조이스틱")]
        [SerializeField, Min(10f), Tooltip("최대 드래그 반경 (HUD 기준 해상도 1920×1080의 px)")] float joystickRadius = 80f;

        [SerializeField, Tooltip("넣으면 시점 · 렌즈 · 평소 줌을 그 파일에서 읽는다 (여기 적힌 값은 안 씀). 줌 최소 · 최대와 나머지는 이 파일 것")] ControlsConfig viewSource;

        [Header("카메라 — 시점")]
        [SerializeField, Range(10f, 89f), Tooltip("내려다보는 각도. 90에 가까울수록 위에서 수직으로 봄")] float pitch = 35f;
        [SerializeField, Range(-180f, 180f), Tooltip("45 = 부지가 마름모(아이소메트릭)로 보임 (GDD 4.1). 바닥 글자 방향은 Build Site를 다시 실행해야 맞춰짐")] float yaw = -45f;
        [SerializeField, Tooltip("카메라가 바라보는 높이 (플레이어 발 기준 m). 올리면 플레이어가 화면 아래로 내려감")] float focusHeight = 3.87f;
        [SerializeField, Min(0.01f), Tooltip("추적 감쇠 (초)")] float followDamping = 0.1f;

        [Header("카메라 — 렌즈")]
        [SerializeField, Tooltip("켜면 원근감 없는 직교 투영 (아이소메트릭 게임에서 흔함)")] bool orthographic = false;
        [SerializeField, Range(10f, 90f), Tooltip("원근 투영의 세로 시야각")] float fieldOfView = 38f;

        [Header("카메라 — 줌 (카메라 거리 m, 작을수록 확대)")]
        [SerializeField, Range(5f, 60f), Tooltip("평소 줌. Play 중에 밀면 바로 바뀐다. 직교 투영이면 화면 세로 절반 = 이 거리의 절반 (20 → 10m)")] float defaultDistance = 11.3f;
        [SerializeField, Min(1f), Tooltip("줌 최소 거리 (가장 가까이)")] float minDistance = 5f;
        [SerializeField, Min(1f), Tooltip("줌 최대 거리 (가장 멀리)")] float maxDistance = 60f;
        [SerializeField, Min(0.1f), Tooltip("에디터/PC 마우스 휠 한 칸당 거리 변화")] float scrollZoomStep = 2f;
        [SerializeField, Min(1f), Tooltip("이 거리보다 멀면 선반 · 보관함 용량 글자 · 트럭 개수 글자를 숨긴다 (드로 줄이기, 2026-11-30 임시). 2m 더 가까워지면 다시 보임")] float labelHideDistance = 40f;

        [Header("카메라 — 자유 이동")]
        [SerializeField, Min(0.01f), Tooltip("자유 모드 → 추적 복귀 시간 (초)")] float returnDuration = 0.4f;

        [Header("튜토리얼 강조 (줌인) — 2026-12-13 TutorialGuide 씬 값에서 옮김")]
        [SerializeField, Min(0.05f), Tooltip("카메라가 대상으로 날아가는 시간 (초, 실제 시간)")] float spotlightFlyDuration = 0.6f;
        [SerializeField, Min(0f), Tooltip("대상을 비추는 시간 (초, GDD 12 임시 1.5~2). 화면을 누르면 바로 돌아온다")] float spotlightHoldTime = 1.8f;
        [SerializeField, Range(0.2f, 1.5f), Tooltip("확대 = 기본 거리 × 이 값 (작을수록 더 확대)")] float spotlightZoom = 0.7f;
        [SerializeField, Min(0f), Tooltip("단계가 시작하고 강조(게임 멈춤)까지 기다리는 시간 (초, 실제 시간) — 해금 팝 연출이 멈춘 채 작게 남지 않게")] float spotlightDelay = 1f;
        [SerializeField, Min(0f), Tooltip("대상이 플레이어에게서 이 거리(m, 바닥 기준) 안이면 강조(줌인)를 건너뜀 — 이미 화면에 보이는 곳 (2026-12-12 사용자 `임시`)")] float spotlightSkipDistance = 15f;

        ControlsConfig View => viewSource != null ? viewSource : this;

        public float JoystickRadius => joystickRadius;
        public float Pitch => View.pitch;
        public float Yaw => View.yaw;
        public float FocusHeight => View.focusHeight;
        public float FollowDamping => View.followDamping;
        public bool Orthographic => View.orthographic;
        public float FieldOfView => View.fieldOfView;
        public float DefaultDistance => View.defaultDistance;
        public float MinDistance => minDistance;
        public float MaxDistance => maxDistance;
        public float ScrollZoomStep => scrollZoomStep;
        public float LabelHideDistance => labelHideDistance;
        public float ReturnDuration => returnDuration;
        public float SpotlightFlyDuration => spotlightFlyDuration;
        public float SpotlightHoldTime => spotlightHoldTime;
        public float SpotlightZoom => spotlightZoom;
        public float SpotlightDelay => spotlightDelay;
        public float SpotlightSkipDistance => spotlightSkipDistance;

        public float ClampDistance(float distance) => Mathf.Clamp(distance, minDistance, maxDistance);

#if UNITY_EDITOR
        /// <summary>인스펙터에서 값을 바꾸면 알린다 (Play 전 카메라 미리보기 갱신용).</summary>
        public static event System.Action EditorValuesChanged;

        void OnValidate() => EditorValuesChanged?.Invoke();
#endif
    }
}

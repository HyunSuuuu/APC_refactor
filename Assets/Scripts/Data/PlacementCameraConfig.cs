using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 배치 화면(오브젝트 탭) 카메라 (M31-1, GDD 4.3): 비스듬히 위에서 고른 구역 1칸을 크게. 시점을 바꾸려면 이 값만 고친다. 값은 `임시`.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Placement Camera Config", fileName = "PlacementCameraConfig")]
    public sealed class PlacementCameraConfig : ScriptableObject
    {
        [SerializeField, Range(30f, 90f), Tooltip("내려다보는 각도 (90 = 바로 위)")] float pitch = 60f;
        [SerializeField, Tooltip("수평 방향 (0 = 북쪽을 봄)")] float yaw;
        [SerializeField, Min(1f), Tooltip("구역 가운데에서 카메라까지 거리 (m) — 처음 줌")] float distance = 18f;
        [SerializeField, Min(1f), Tooltip("줌 최소 거리 (m)")] float minDistance = 10f;
        [SerializeField, Min(1f), Tooltip("줌 최대 거리 (m)")] float maxDistance = 30f;
        [SerializeField, Min(0f), Tooltip("두 손가락 · 휠 줌 감도")] float zoomSpeed = 1f;
        [SerializeField, Min(0f), Tooltip("끌어 옮기기 감도")] float panSpeed = 1f;
        [SerializeField, Min(0f), Tooltip("고른 구역으로 옮겨 가는 시간 (초)")] float moveDuration = 0.35f;
        [SerializeField, Range(10f, 90f), Tooltip("원근 카메라 시야각")] float fieldOfView = 40f;
        [SerializeField, Min(1f), Tooltip("배치 화면을 열 때 한눈에 담는 넓이 (모듈 칸 수, 1 = 가까운 구역 1칸만). 크면 더 줌아웃 (2026-12-13 사용자, 2 임시)")] float startModules = 2f;

        public float Pitch => pitch;
        public float Yaw => yaw;
        public float Distance => Mathf.Clamp(distance, minDistance, maxDistance);
        public float MinDistance => minDistance;
        public float MaxDistance => maxDistance;
        public float ZoomSpeed => zoomSpeed;
        public float PanSpeed => panSpeed;
        public float MoveDuration => moveDuration;
        public float FieldOfView => fieldOfView;
        public float StartModules => startModules;

        /// <summary>구역 가운데(focus)를 보는 카메라 자리 · 회전.</summary>
        public void Pose(Vector3 focus, float distanceNow, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(pitch, yaw, 0f);
            position = focus - rotation * Vector3.forward * distanceNow;
        }

        static PlacementCameraConfig fallback;

        public static PlacementCameraConfig OrDefault(PlacementCameraConfig config)
        {
            if (config != null) return config;
            if (fallback == null) fallback = CreateInstance<PlacementCameraConfig>();
            return fallback;
        }
    }
}

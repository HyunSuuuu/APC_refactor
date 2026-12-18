using R3;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 방 바닥 한 층 (2026-12-11 사용자 — 바닥 여러 층을 켜고 끄다 꼬여 다른 바닥이 보였다). 방이 바깥 벽 쪽으로 옮겨 간 방향(shift)마다
    /// 미리 구운 바닥 메시 9개(안 붙음 · 한 변 4 · 구석 4) 중 하나로 메시만 바꾼다. 메시는 OfficeWalls 메뉴가 굽는다(`P4Room_RoomFloor_{x}{z}`).
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class RoomFloor : MonoBehaviour
    {
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [SerializeField, Tooltip("옮긴 방향별 바닥 메시: (x + 1) + (z + 1) × 3, x · z = −1 · 0 · 1 (방 로컬)")] Mesh[] meshes = new Mesh[9];

        Mesh near; // 지금 방향의 바닥 (가까이)
        bool zoomedOut;

        // 줌아웃이면 같은 바닥의 윗면만 (FloorTops, 최적화 3차 V1 — 1개 3,300 → 약 660정점)
        void Start()
        {
            var rig = cameraRig;
            if (rig != null) rig.ZoomedOut.Subscribe(far => { zoomedOut = far; Apply(); }).AddTo(this);
        }

        /// <summary>shift = 방(벽)이 옮겨 간 방향, 방 로컬 (축마다 −1 · 0 · +1 m).</summary>
        public void Show(Vector3 shift)
        {
            var i = (Step(shift.x) + 1) + (Step(shift.z) + 1) * 3;
            if (i < meshes.Length && meshes[i] != null) near = meshes[i];
            Apply();
        }

        void Apply()
        {
            var filter = GetComponent<MeshFilter>();
            if (near == null) near = filter.sharedMesh;
            var top = zoomedOut ? FloorTops.Of(near, transform.InverseTransformDirection(Vector3.up)) : null;
            filter.sharedMesh = top != null ? top : near;
        }

        static int Step(float v) => v > 0.5f ? 1 : v < -0.5f ? -1 : 0;
    }
}

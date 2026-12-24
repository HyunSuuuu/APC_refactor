using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 팔레트 셰이딩 (2026-12-02). 메시는 원본 그대로, 회전(0 · 90 · 180 · 270°)마다 UV0만 담은 버퍼를
    /// `additionalVertexStreams`로 붙여 면마다 팔레트 칸(=밝기)을 바꾼다. 재질은 언릿이라 게임 라이트를 받지 않는다.
    /// 매 프레임 보지 않는다 — 생길 때(Start)와 놓을 때(배치 돌리기 · 되돌리기 · 모듈 옮기기 → `Refresh`)만 고정.
    /// `APC_Test Tool`(메뉴 `APC > APC_Test Tool`)이 프리팹에 붙이고 채운다.
    /// </summary>
    public sealed class PaletteShade : MonoBehaviour
    {
        [SerializeField] MeshRenderer[] renderers;
        [SerializeField, Tooltip("[렌더러 × 4 + 회전] UV0 버퍼")] Mesh[] uvStreams;

        /// <summary>월드 y 회전 → 0~3 (90° 단위).</summary>
        public static int Rotation(float yaw) => Mathf.RoundToInt(yaw / 90f) & 3;

        /// <summary>root 아래 전부 지금 회전으로 다시 고정.</summary>
        public static void Refresh(Component root)
        {
            if (root == null) return;
            foreach (var shade in root.GetComponentsInChildren<PaletteShade>(true)) shade.Apply();
        }

        void Start() => Apply();

        public void Apply()
        {
            if (renderers == null || uvStreams == null) return;
            var rotation = Rotation(transform.eulerAngles.y - Cameras.CameraRig.QuarterYaw); // 빛이 카메라와 같이 도니 카메라 기준 회전 (M38-1)
            for (var i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].additionalVertexStreams = uvStreams[i * 4 + rotation];
        }

#if UNITY_EDITOR
        public void Set(MeshRenderer[] targets, Mesh[] streams)
        {
            renderers = targets;
            uvStreams = streams;
        }
#endif
    }
}

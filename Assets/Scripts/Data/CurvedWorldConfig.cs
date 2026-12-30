using UnityEngine;

namespace APC.Data
{
    public enum CurvedShape
    {
        [InspectorName("원통 (앞뒤로만)")] Cylinder,
        [InspectorName("공 (사방으로)")] Sphere,
    }

    /// <summary>곡면 렌더링 시험 값 (2026-12-30, `Document/CurvedWorldCheckList.md`). `CenterConfig.Curved`로 읽는다 — 비면(옛 Game · 시안) 안 휜다. 인스펙터는 `CurvedWorldConfigEditor`.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Curved World Config", fileName = "CurvedWorldConfig")]
    public sealed class CurvedWorldConfig : ScriptableObject
    {
        [SerializeField, Tooltip("끄면 원래 화면 그대로입니다. 게임을 실행한 채로 켜고 끌 수 있습니다.")] bool on;
        [SerializeField, Tooltip("원통은 화면 위아래로만, 공은 사방으로 땅이 내려갑니다.")] CurvedShape shape;
        [SerializeField, Range(0f, 0.02f), Tooltip("클수록 많이 휩니다. 0.002 = 약하게, 0.005 = 보통, 0.0135 = 기본 확대에서 화면 위 끝에 지평선이 걸립니다.")] float strength = 0.005f;
        [SerializeField, Tooltip("켜면 어느 확대에서나 비슷하게 휘어 보입니다. 끄면 멀리 볼수록 훨씬 많이 휩니다.")] bool fitZoom = true;
        [SerializeField, Tooltip("땅이 휘어 지평선이 보일 때 그 위 색입니다. 밤에는 같이 어두워집니다.")] Color sky = new Color32(150, 214, 240, 255);

        [SerializeField, Tooltip("켜면 멀수록 작아 보이는 카메라로 바뀝니다. 끄면 원래 게임 카메라를 씁니다.")] bool ownCamera;
        [SerializeField, Range(20f, 70f), Tooltip("내려다보는 각도입니다. 작을수록 옆에서 보고 하늘이 많이 보입니다. 원래 카메라는 35입니다.")] float pitch = 42f;
        [SerializeField, Range(10f, 60f), Tooltip("클수록 가까운 것은 크고 먼 것은 작아집니다. 화면 가운데의 크기는 그대로입니다.")] float fieldOfView = 30f;
        [SerializeField, Range(-180f, 180f), Tooltip("카메라가 보는 방향입니다. 0, 90, -90, 180이면 땅과 건물을 똑바로 보고, -45면 원래 게임처럼 대각선으로 봅니다.")] float yaw;

        public bool On => on;
        public CurvedShape Shape => shape;
        public float Strength => strength;
        public bool FitZoom => fitZoom;
        public Color Sky => sky;
        /// <summary>원래 카메라 대신 아래 각도 · 시야각을 쓴다 (`CameraRig`).</summary>
        public bool OwnCamera => on && ownCamera;
        public float Pitch => pitch;
        public float FieldOfView => fieldOfView;
        public float Yaw => yaw;
    }
}

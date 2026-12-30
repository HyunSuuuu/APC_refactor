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

        public bool On => on;
        public CurvedShape Shape => shape;
        public float Strength => strength;
        public bool FitZoom => fitZoom;
    }
}

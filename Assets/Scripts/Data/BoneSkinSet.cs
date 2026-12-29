using System;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 미리 구운 알바 애니 (2026-12-29). 메뉴 `APC > Art > Bake Worker Animations`(`BoneSkinBaker`)가 만든다 — 손으로 고치지 않는다.
    /// 모델마다 텍스처 하나: 가로 = 뼈 × 3(3 × 4 행렬의 줄), 세로 = 프레임. 뼈 순서 = `SkinnedCombine`이 부품을 이어 붙이는 순서.
    /// 클립 끝에 첫 프레임이 한 번 더 있어 세로 보간이 끝 → 처음으로 이어진다. 읽는 쪽 = `Shaders/BoneSkin.hlsl`.
    /// </summary>
    [PreferBinarySerialization]
    public sealed class BoneSkinSet : ScriptableObject
    {
        public const float Fps = 30f; // BoneSkin.hlsl BONE_FPS와 같게

        /// <summary>굽는 상태 = Animator 컨트롤러 Base Layer의 상태 이름.</summary>
        public static readonly string[] States =
        {
            "idle", "walk", "carry_idle", "carry_move", "push_wagon_idle", "push_wagon", "push_rolltainer_idle", "push_rolltainer", "riding", "handling", "packing",
        };

        [Serializable]
        public sealed class Model
        {
            public string name; // 프리팹 안 모델 오브젝트 이름
            public int bones;
            public Texture2D texture;
            public Bounds bounds; // 모든 동작을 덮는 범위 (모델 루트 기준)
            public float[] clips; // States 순서: 첫 줄 × 256 + 프레임 수
            public Vector3[] headAt; // 줄마다 머리뼈 자리 (모델 루트 기준) — 머리띠처럼 뼈에 붙인 물건이 따라간다
            public Quaternion[] headTurn;
        }

        [SerializeField] Model[] models = Array.Empty<Model>();

        public Model[] Models { get => models; set => models = value; }

        public Model Find(string model) => Array.Find(models, m => m.name == model);
    }
}

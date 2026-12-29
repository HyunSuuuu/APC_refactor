using APC.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace APC.Visuals
{
    /// <summary>
    /// 본 베이킹 (2026-12-29): Animator · 스킨 메시 없이, 미리 구운 뼈 행렬 텍스처(<see cref="BoneSkinSet"/>)로 셰이더가 정점을 옮긴다.
    /// `SkinnedCombine`이 합친 메시와 함께 만든다. 상태가 바뀔 때만 값 4개를 넘긴다. 셰이더 쪽은 `Shaders/BoneSkin.hlsl`.
    /// </summary>
    public sealed class BoneSkin : MonoBehaviour
    {
        /// <summary>끄면 그 뒤에 입히는 모델을 옛 방식(Animator)으로 그린다 — 비교용.</summary>
        public static bool Enabled { get; set; } = true;

        internal const string ChildName = "BakedSkin";
        public const string HeadBone = "Bip001 Head";
        const string Keyword = "_BONE_SKIN";
        static readonly int[] States = System.Array.ConvertAll(BoneSkinSet.States, Animator.StringToHash);
        static readonly int BoneTexId = Shader.PropertyToID("_BoneTex"), BonePlayId = Shader.PropertyToID("_BonePlay");

        [SerializeField, HideInInspector] BoneSkinSet.Model model; // 직렬화 = 복제본(증명사진)도 그대로 쓴다
        MeshRenderer view;
        MaterialPropertyBlock block;
        Transform head;
        float clip; // 지금 클립 + 시작 지점 (0 ~ 1, 소수부)
        float started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Enabled = true;

        internal static BoneSkin Create(Transform root, Mesh mesh, Material[] materials, BoneSkinSet.Model model, Renderer like)
        {
            var go = new GameObject(ChildName, typeof(MeshFilter), typeof(MeshRenderer)) { layer = like.gameObject.layer };
            go.transform.SetParent(root, false); // 행렬을 모델 루트 기준으로 구웠다
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = go.GetComponent<MeshRenderer>();
            view.sharedMaterials = materials;
            view.shadowCastingMode = like.shadowCastingMode;
            view.receiveShadows = like.receiveShadows;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.renderingLayerMask = like.renderingLayerMask;
            var skin = go.AddComponent<BoneSkin>();
            skin.model = model;
            skin.Play(States[0]); // 첫 상태를 고르기 전에도 서 있는 자세
            return skin;
        }

        /// <summary>구운 텍스처를 읽는 재질 사본. 알바마다 다른 사본 대신 하나를 같이 써야 인스턴싱으로 묶인다.</summary>
        internal static Material[] Materials(Material[] sources, BoneSkinSet.Model model) => System.Array.ConvertAll(sources, source =>
        {
            var m = new Material(source) { enableInstancing = true };
            m.EnableKeyword(Keyword);
            m.SetTexture(BoneTexId, model.texture);
            return m;
        });

        internal static bool Supports(Material m) => m != null && m.HasProperty(BoneTexId);

        /// <summary>상태를 바꾼다 (바뀔 때만 부른다). stride = 클립을 몇 초 지점부터 틀지.</summary>
        public void Play(int state, float stride = 0f)
        {
            var now = Time.time; // 셰이더 _Time.y와 같은 시계
            var next = model.clips[System.Array.IndexOf(States, state)];
            next += Mathf.Min(Mathf.Repeat(stride * BoneSkinSet.Fps / (next % 256f), 1f), 0.99f);
            var first = block == null;
            if (first)
            {
                view = GetComponent<MeshRenderer>();
                view.localBounds = model.bounds; // 복제(증명사진)하면 빠진다 — 없으면 카메라가 그리지 않는다
                block = new MaterialPropertyBlock();
            }
            var play = first ? new Vector4(next, now, next, now) : new Vector4(next, now, clip, started);
            (clip, started) = (next, now);
            view.GetPropertyBlock(block); // 지게차 지붕 높이(_ClipY)를 지우지 않게
            block.SetVector(BonePlayId, play);
            view.SetPropertyBlock(block);
        }

        /// <summary>머리뼈에 붙인 물건이 따라가게 한다 (뼈는 원래 멈춰 있다). 돌려준 뼈 아래에 붙인다.</summary>
        public Transform FollowHead()
        {
            head = System.Array.Find(transform.parent.GetComponentsInChildren<Transform>(), t => t.name == HeadBone);
            MoveHead();
            return head;
        }

        /// <summary>매 프레임 (`CharacterAnimator`). 따라갈 것이 없으면 아무것도 안 한다.</summary>
        // shortcut: 동작이 바뀌는 0.12초의 섞임은 넣지 않는다, 머리띠가 튀어 보이면 넣는다
        internal void MoveHead()
        {
            if (head == null) return;
            var frames = Mathf.Floor(clip % 256f);
            var at = Mathf.Repeat((Time.time - started) * BoneSkinSet.Fps + clip % 1f * frames, frames);
            var row = (int)(clip / 256f) + (int)at;
            var root = transform;
            head.SetPositionAndRotation(
                root.TransformPoint(Vector3.Lerp(model.headAt[row], model.headAt[row + 1], at % 1f)),
                root.rotation * Quaternion.Slerp(model.headTurn[row], model.headTurn[row + 1], at % 1f));
        }
    }
}

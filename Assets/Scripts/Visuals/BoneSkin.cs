using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace APC.Visuals
{
    /// <summary>
    /// 본 베이킹 (2026-12-29, 알바 이동 비교 1안 시제품): Animator · 스킨 메시 대신 미리 구운 뼈 행렬 텍스처로 셰이더가 정점을 옮긴다.
    /// `SkinnedCombine`이 합친 렌더러에 붙는다. 처음 켤 때 같은 메시끼리 한 번만 굽고(클립 30fps, 뼈마다 3 × 4 행렬), 그 뒤엔 상태가 바뀔 때만 값 4개를 넘긴다.
    /// 구운 상태(idle · walk)가 아니면 <see cref="Play"/>가 false — 부른 쪽(`CharacterAnimator`)이 Animator로 돌아간다.
    /// 텍스처: 가로 = 뼈 × 3(행렬 줄), 세로 = 프레임. 클립 끝에 첫 프레임을 한 번 더 넣어 세로 보간이 끝 → 처음으로 이어진다. 셰이더 쪽은 `Shaders/BoneSkin.hlsl`.
    /// </summary>
    public sealed class BoneSkin : MonoBehaviour
    {
        /// <summary>켜면 구운 애니로 그린다 (비교용, 기본 끔). 디버그 메뉴 Staff에서 바꾼다.</summary>
        public static bool Enabled { get; set; }

        internal const string ChildName = "BakedSkin";
        const string Keyword = "_BONE_SKIN";
        const float Fps = 30f; // BoneSkin.hlsl BONE_FPS와 같게
        static readonly int[] States = { Animator.StringToHash("idle"), Animator.StringToHash("walk") };
        static readonly int BoneTexId = Shader.PropertyToID("_BoneTex"), BonePlayId = Shader.PropertyToID("_BonePlay");

        sealed class Baked
        {
            public Texture2D texture;
            public Material[] materials; // 알바마다 다른 툰 사본 대신 첫 알바 것의 사본 하나를 같이 쓴다 → 인스턴싱으로 묶인다
            public Bounds bounds;
            public readonly Dictionary<int, float> clips = new(); // 상태 → 첫 줄 × 256 + 프레임 수
        }

        static readonly Dictionary<Mesh, Baked> Cache = new();

        SkinnedMeshRenderer skin;
        Animator animator;
        MeshRenderer view;
        MaterialPropertyBlock block;
        Baked baked;
        int state;
        float clip; // 지금 클립 + 시작 지점 (0 ~ 1, 소수부)
        float started;

        /// <summary>지금 구운 애니로 그리는 중.</summary>
        public bool Showing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Enabled = false;
            foreach (var b in Cache.Values) // 도메인 리로드 없는 Play에서 지난 Play의 것
            {
                Destroy(b.texture);
                foreach (var m in b.materials) Destroy(m);
            }
            Cache.Clear();
        }

        void Awake()
        {
            skin = GetComponent<SkinnedMeshRenderer>();
            animator = GetComponentInParent<Animator>(true);
            if (transform.parent.Find(ChildName) is not { } copied) return;
            // 구운 채로 복제됨 (증명사진) — 복제본은 Animator로 그린다
            copied.gameObject.SetActive(false);
            Destroy(copied.gameObject);
            skin.enabled = animator.enabled = true;
        }

        /// <summary>구운 상태로 바꾼다. 안 구운 상태면 Animator로 되돌리고 false. 바뀔 때만 부른다. stride = 클립을 몇 초 지점부터 틀지.</summary>
        public bool Play(int next, float stride = 0f)
        {
            if (!Enabled || System.Array.IndexOf(States, next) < 0)
            {
                Stop();
                return false;
            }
            if (baked == null && !Cache.TryGetValue(skin.sharedMesh, out baked)) Cache[skin.sharedMesh] = baked = Bake();
            if (view == null) CreateView();

            var now = Time.time; // 셰이더 _Time.y와 같은 시계
            var start = baked.clips[next];
            start += Mathf.Min(Mathf.Repeat(stride * Fps / (start % 256f), 1f), 0.99f);
            var from = Showing ? clip : start; // shortcut: Animator에서 넘어올 때는 안 섞는다 (운반 → 걷기가 바로 바뀜), 상태 11개를 다 구우면 없어짐
            var fromStarted = Showing ? started : now;
            (state, clip, started) = (next, start, now);
            block.SetVector(BonePlayId, new Vector4(start, now, from, fromStarted));
            view.SetPropertyBlock(block);
            if (!Showing) Show(true);
            return true;
        }

        void Stop()
        {
            if (!Showing) return;
            Show(false);
            var frames = baked.clips[state] % 256f;
            animator.Play(state, 0, Mathf.Repeat((Time.time - started) * Fps / frames + clip % 1f, 1f)); // 보이던 자세에서 이어지게
            animator.Update(0f);
        }

        void Show(bool on)
        {
            Showing = on;
            view.enabled = on;
            skin.enabled = animator.enabled = !on;
        }

        void CreateView()
        {
            var go = new GameObject(ChildName, typeof(MeshFilter), typeof(MeshRenderer)) { layer = gameObject.layer };
            go.transform.SetParent(animator.transform, false); // 행렬을 모델 루트 기준으로 구웠다
            go.GetComponent<MeshFilter>().sharedMesh = skin.sharedMesh;
            view = go.GetComponent<MeshRenderer>();
            view.enabled = false;
            view.sharedMaterials = baked.materials;
            view.localBounds = baked.bounds;
            view.shadowCastingMode = skin.shadowCastingMode;
            view.receiveShadows = skin.receiveShadows;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.renderingLayerMask = skin.renderingLayerMask;
            block = new MaterialPropertyBlock();
        }

        /// <summary>이 알바의 Animator를 클립마다 프레임 순서로 돌려 뼈 행렬을 받아 적는다. 끝나면 부른 쪽이 상태를 새로 튼다.</summary>
        Baked Bake()
        {
            var result = new Baked();
            var root = animator.transform;
            var bones = skin.bones;
            var bind = skin.sharedMesh.bindposes;
            var boundsRoot = skin.rootBone != null ? skin.rootBone : skin.transform;
            var rows = new List<Color>();
            var width = bones.Length * 3;

            var culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면 밖이면 뼈를 안 쓴다
            foreach (var hash in States)
            {
                animator.Play(hash, 0, 0f);
                animator.Update(0f);
                var frames = Mathf.RoundToInt(animator.GetCurrentAnimatorStateInfo(0).length * Fps);
                result.clips[hash] = rows.Count / width * 256 + frames;
                for (var f = 0; f <= frames; f++)
                {
                    animator.Play(hash, 0, f % frames / (float)frames);
                    animator.Update(0f);
                    var toRoot = root.worldToLocalMatrix;
                    for (var b = 0; b < bones.Length; b++)
                    {
                        var m = toRoot * bones[b].localToWorldMatrix * bind[b];
                        for (var r = 0; r < 3; r++) rows.Add(m.GetRow(r));
                    }
                    Encapsulate(ref result.bounds, toRoot * boundsRoot.localToWorldMatrix, skin.localBounds);
                }
            }
            animator.cullingMode = culling;

            // Half: 모바일 GPU가 Float 텍스처는 보간하지 못한다
            result.texture = new Texture2D(width, rows.Count / width, TextureFormat.RGBAHalf, false, true)
            {
                name = "BoneTex", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            result.texture.SetPixels(rows.ToArray());
            result.texture.Apply(false, true);

            result.materials = skin.sharedMaterials;
            for (var i = 0; i < result.materials.Length; i++)
            {
                var m = result.materials[i] = new Material(result.materials[i]) { enableInstancing = true };
                m.EnableKeyword(Keyword);
                m.SetTexture(BoneTexId, result.texture);
            }
            return result;
        }

        static void Encapsulate(ref Bounds bounds, Matrix4x4 to, Bounds from)
        {
            for (var i = 0; i < 8; i++)
            {
                var p = to.MultiplyPoint3x4(from.center + Vector3.Scale(from.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                if (bounds.size == Vector3.zero) bounds = new Bounds(p, Vector3.one * 1e-4f);
                else bounds.Encapsulate(p);
            }
        }
    }
}

using System.Collections.Generic;
using APC.Data;
using APC.Visuals;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 본 베이킹 툴 (2026-12-29): 알바 · 역원 프리팹의 모델마다 11개 동작을 Animator로 한 프레임씩 돌려 뼈 행렬을 텍스처로 적는다.
    /// 결과 = `Assets/Data/BoneSkinSet.asset` 하나 (텍스처는 그 안에). 모델 · 애니를 바꾸면 다시 굽는다 — 안 구우면 콘솔 경고와 `BoneSkinTests`가 알린다.
    /// </summary>
    public static class BoneSkinBaker
    {
        public const string SetPath = "Assets/Data/BoneSkinSet.asset";
        const string Menu = "APC/Art/Bake Worker Animations (본 베이킹)";
        static readonly string[] Prefabs = { "Assets/Prefabs/StaffWorker.prefab", "Assets/Prefabs/Full/StationCrew.prefab" };

        [MenuItem(Menu)]
        public static void Bake()
        {
            var models = BakeModels();
            var set = AssetDatabase.LoadAssetAtPath<BoneSkinSet>(SetPath);
            if (set == null) AssetDatabase.CreateAsset(set = ScriptableObject.CreateInstance<BoneSkinSet>(), SetPath);
            foreach (var old in AssetDatabase.LoadAllAssetRepresentationsAtPath(SetPath)) Object.DestroyImmediate(old, true);
            foreach (var m in models) AssetDatabase.AddObjectToAsset(m.texture, set);
            set.Models = models;
            EditorUtility.SetDirty(set);

            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(GameDatabase)))
            {
                var database = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameDatabase>(AssetDatabase.GUIDToAssetPath(guid)));
                database.FindProperty("boneSkins").objectReferenceValue = set;
                database.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[BoneSkinBaker] 모델 {models.Length}종 × 동작 {BoneSkinSet.States.Length}개 → {SetPath}");
        }

        /// <summary>구운 것과 지금 모델 · 애니가 다른 모델 이름들. 비었으면 최신.</summary>
        public static List<string> Stale(BoneSkinSet set)
        {
            var stale = new List<string>();
            foreach (var now in BakeModels())
            {
                if (set == null || set.Find(now.name) is not { } saved || !Same(now, saved)) stale.Add(now.name);
                Object.DestroyImmediate(now.texture);
            }
            return stale;
        }

        static bool Same(BoneSkinSet.Model a, BoneSkinSet.Model b)
        {
            if (a.bones != b.bones || b.texture == null || a.texture.width != b.texture.width || a.texture.height != b.texture.height) return false;
            for (var i = 0; i < a.clips.Length; i++) if (i >= b.clips.Length || a.clips[i] != b.clips[i]) return false;
            var (x, y) = (a.texture.GetPixels(), b.texture.GetPixels());
            for (var i = 0; i < x.Length; i++)
                if (((Vector4)(x[i] - y[i])).sqrMagnitude > 1e-5f) return false;
            return true;
        }

        static BoneSkinSet.Model[] BakeModels()
        {
            var models = new Dictionary<string, BoneSkinSet.Model>();
            foreach (var path in Prefabs)
                foreach (var animator in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Animator>(true))
                {
                    if (models.ContainsKey(animator.name)) continue; // 역원은 알바와 같은 모델
                    var copy = Object.Instantiate(animator.gameObject);
                    copy.hideFlags = HideFlags.HideAndDontSave;
                    copy.name = animator.name;
                    copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    copy.SetActive(true);
                    try { models[animator.name] = BakeModel(copy); }
                    finally { Object.DestroyImmediate(copy); }
                }
            var result = new BoneSkinSet.Model[models.Count];
            models.Values.CopyTo(result, 0);
            return result;
        }

        static BoneSkinSet.Model BakeModel(GameObject copy)
        {
            var animator = copy.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면 밖이면 뼈를 안 쓴다
            var parts = SkinnedCombine.PartsOf(copy);
            var bones = new List<Transform>();
            var bind = new List<Matrix4x4>();
            foreach (var part in parts)
            {
                bones.AddRange(part.bones);
                bind.AddRange(part.sharedMesh.bindposes);
            }
            var head = System.Array.Find(copy.GetComponentsInChildren<Transform>(), t => t.name == BoneSkin.HeadBone);
            if (head == null) throw new System.InvalidOperationException($"{copy.name}: {BoneSkin.HeadBone} 뼈가 없습니다");

            var rows = new List<Color>();
            var clips = new List<float>();
            var headAt = new List<Vector3>();
            var headTurn = new List<Quaternion>();
            var bounds = new Bounds();
            foreach (var state in BoneSkinSet.States)
            {
                var hash = Animator.StringToHash(state);
                if (!animator.HasState(0, hash)) throw new System.InvalidOperationException($"{copy.name}: 컨트롤러에 {state} 상태가 없습니다");
                animator.Play(hash, 0, 0f);
                animator.Update(0f);
                var frames = Mathf.RoundToInt(animator.GetCurrentAnimatorStateInfo(0).length * BoneSkinSet.Fps);
                clips.Add(headAt.Count * 256 + frames);
                for (var f = 0; f <= frames; f++)
                {
                    var time = f % frames / (float)frames;
                    animator.Play(hash, 0, time);
                    for (var layer = 1; layer < animator.layerCount; layer++) // 꼬리: 몸 동작 한 번에 한 번 흔든다 (클립 길이가 같음)
                        animator.Play(animator.GetCurrentAnimatorStateInfo(layer).fullPathHash, layer, time);
                    animator.Update(0f);
                    var toRoot = copy.transform.worldToLocalMatrix;
                    for (var b = 0; b < bones.Count; b++)
                    {
                        var m = toRoot * bones[b].localToWorldMatrix * bind[b];
                        for (var r = 0; r < 3; r++) rows.Add(m.GetRow(r));
                    }
                    foreach (var part in parts)
                        Encapsulate(ref bounds, toRoot * (part.rootBone != null ? part.rootBone : part.transform).localToWorldMatrix, part.localBounds);
                    headAt.Add(copy.transform.InverseTransformPoint(head.position));
                    headTurn.Add(Quaternion.Inverse(copy.transform.rotation) * head.rotation);
                }
            }

            // Half: 모바일 GPU가 Float 텍스처는 보간하지 못한다
            var texture = new Texture2D(bones.Count * 3, headAt.Count, TextureFormat.RGBAHalf, false, true)
            {
                name = copy.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels(rows.ToArray());
            texture.Apply(false, false);
            return new BoneSkinSet.Model
            {
                name = copy.name, bones = bones.Count, texture = texture, bounds = bounds, clips = clips.ToArray(), headAt = headAt.ToArray(), headTurn = headTurn.ToArray(),
            };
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

        /// <summary>모델 · 애니가 바뀌었는데 다시 안 구웠으면 콘솔에 알린다 (게임에는 옛 동작이 나온다).</summary>
        sealed class StaleWarning : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (Application.isBatchMode || !System.Array.Exists(imported, p => p.StartsWith("Assets/Art/Model/Ani/") || p.StartsWith("Assets/Art/Model/Worker/"))) return;
                EditorApplication.delayCall -= Check;
                EditorApplication.delayCall += Check;
            }

            static void Check()
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var stale = Stale(AssetDatabase.LoadAssetAtPath<BoneSkinSet>(SetPath));
                if (stale.Count > 0) Debug.LogWarning($"[BoneSkinBaker] 구운 애니가 오래됨: {string.Join(", ", stale)} — 메뉴 {Menu}를 실행하세요");
            }
        }
    }
}

using System.Collections.Generic;
using APC.Data;
using APC.EditorTools;
using APC.Visuals;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>본 베이킹 (2026-12-29): 구운 애니가 지금 모델과 맞는가, 구운 자세가 Animator 자세와 같은가.</summary>
    public sealed class BoneSkinTests
    {
        static BoneSkinSet Set => AssetDatabase.LoadAssetAtPath<BoneSkinSet>(BoneSkinBaker.SetPath);

        [Test]
        public void Baked_IsUpToDate() =>
            Assert.IsEmpty(BoneSkinBaker.Stale(Set), "모델 · 애니가 바뀌었습니다 — 메뉴 APC > Art > Bake Worker Animations");

        [Test]
        public void Databases_ReferToTheSet()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(GameDatabase)))
                Assert.AreEqual(Set, AssetDatabase.LoadAssetAtPath<GameDatabase>(AssetDatabase.GUIDToAssetPath(guid)).BoneSkins);
        }

        /// <summary>모든 모델 · 동작의 중간 프레임에서, 텍스처로 옮긴 정점과 유니티 스키닝의 차이가 2mm 안.</summary>
        [Test]
        public void Baked_PoseMatchesAnimator([Values("Assets/Prefabs/StaffWorker.prefab", "Assets/Prefabs/Full/StationCrew.prefab")] string prefab)
        {
            var mesh = new Mesh();
            var expected = new List<Vector3>();
            foreach (var source in AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponentsInChildren<Animator>(true))
            {
                var model = Set.Find(source.name);
                Assert.IsNotNull(model, source.name);
                var copy = Object.Instantiate(source.gameObject);
                try
                {
                    copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    copy.SetActive(true);
                    var animator = copy.GetComponent<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var pixels = model.texture.GetPixels();
                    for (var s = 0; s < BoneSkinSet.States.Length; s++)
                    {
                        var frames = (int)model.clips[s] % 256;
                        var row = (int)model.clips[s] / 256 + frames / 2;
                        animator.Play(BoneSkinSet.States[s], 0, frames / 2 / (float)frames);
                        for (var layer = 1; layer < animator.layerCount; layer++) animator.Play(animator.GetCurrentAnimatorStateInfo(layer).fullPathHash, layer, frames / 2 / (float)frames);
                        animator.Update(0f);

                        var offset = 0;
                        foreach (var part in SkinnedCombine.PartsOf(copy))
                        {
                            part.quality = SkinQuality.Bone4;
                            part.BakeMesh(mesh, true);
                            mesh.GetVertices(expected);
                            var vertices = part.sharedMesh.vertices;
                            var weights = part.sharedMesh.boneWeights;
                            for (var v = 0; v < vertices.Length; v += 7)
                            {
                                var w = weights[v];
                                var at = Move(w.boneIndex0, w.weight0) + Move(w.boneIndex1, w.weight1) + Move(w.boneIndex2, w.weight2) + Move(w.boneIndex3, w.weight3);
                                var want = part.transform.TransformPoint(expected[v]);
                                Assert.Less((at - want).magnitude, 0.002f, $"{source.name} {BoneSkinSet.States[s]} {part.name} 정점 {v}");

                                Vector3 Move(int bone, float weight)
                                {
                                    if (weight <= 0f) return Vector3.zero;
                                    var x = row * model.texture.width + (offset + bone) * 3;
                                    var p = new Vector4(vertices[v].x, vertices[v].y, vertices[v].z, 1f);
                                    return new Vector3(Vector4.Dot(pixels[x], p), Vector4.Dot(pixels[x + 1], p), Vector4.Dot(pixels[x + 2], p)) * weight;
                                }
                            }
                            offset += part.bones.Length;
                        }
                    }
                }
                finally { Object.DestroyImmediate(copy); }
            }
            Object.DestroyImmediate(mesh);
        }
    }
}

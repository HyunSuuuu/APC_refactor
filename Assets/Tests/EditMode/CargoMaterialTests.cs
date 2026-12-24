using System.Collections.Generic;
using APC.Data;
using APC.Logistics;
using APC.Visuals;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>
    /// 쌓인 상자를 CargoRenderer가 GPU 인스턴싱으로 그린다 (R9-2). 재질 에셋에 인스턴싱이 꺼져 있으면 빌드가 셰이더의 인스턴싱 변형을 빼서
    /// (Graphics 설정 Instancing Variants = Strip Unused) 기기에서 선반 · 팔레트 상자가 안 보인다 — 에디터에서는 보여서 놓친다 (2026-12-23).
    /// </summary>
    public sealed class CargoMaterialTests
    {
        [Test]
        public void EveryCargoMaterial_HasGpuInstancing()
        {
            var cargo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cargo.prefab");
            Assert.That(cargo, Is.Not.Null);
            var modern = (Material)new SerializedObject(cargo.GetComponent<Cargo>()).FindProperty("modelMaterial").objectReferenceValue;
            var legacy = AssetDatabase.LoadAssetAtPath<LogisticsConfig>("Assets/Data/LogisticsConfig.asset").LegacyPropMaterial;

            var used = new HashSet<Material>();
            foreach (var r in cargo.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials) used.Add(m);
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ItemDefinition)))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (item.BoxModel == null) continue;
                foreach (var r in item.BoxModel.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var m in r.sharedMaterials) used.Add(PropPalette.Pick(m, modern, legacy)); // Cargo가 런타임에 갈아 끼우는 재질
            }

            // 분류 전 캡슐 · 냉동 · 온실 상자는 에셋 재질 그대로 그린다 (Cargo.ShowModel asIs, M57-8 · R14)
            foreach (var config in new[] { "Assets/Data/LogisticsConfig.asset", "Assets/Data/Full/LogisticsConfig_Full.asset" })
                AddModel(used, AssetDatabase.LoadAssetAtPath<LogisticsConfig>(config)?.UnsortedBoxModel);
            var full = AssetDatabase.LoadAssetAtPath<FullMapConfig>("Assets/Data/Full/FullMapConfig.asset");
            Assert.That(full, Is.Not.Null);
            AddModel(used, full.BoxModel(CargoBranch.Cold));
            AddModel(used, full.BoxModel(CargoBranch.Green));
            var missing = new List<string>();
            foreach (var m in used)
                if (m != null && !m.enableInstancing) missing.Add(AssetDatabase.GetAssetPath(m));
            Assert.That(missing, Is.Empty, "Enable GPU Instancing을 켜야 하는 상자 재질");
        }

        static void AddModel(HashSet<Material> used, GameObject model)
        {
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials) used.Add(m);
        }
    }
}

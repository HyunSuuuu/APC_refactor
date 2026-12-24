using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 열린 성 맵 씬(NewGame)에 1단계 땅과 건물을 실제 게임과 똑같이 깐다 (메뉴 `APC/Setup/Bake Castle Site`). `CastleStages` 표나 `SiteLayout_Castle`을 고치면 다시 누른다.
    /// </summary>
    static class CastleSiteBaker
    {
        [MenuItem("APC/Setup/Bake Castle Site")]
        static void Bake()
        {
            var grid = Object.FindFirstObjectByType<SiteGrid>();
            var full = Object.FindFirstObjectByType<FullMap>();
            var database = (GameDatabase)new SerializedObject(Object.FindFirstObjectByType<GameManager>()).FindProperty("database").objectReferenceValue;
            if (grid == null || full == null || !full.Config.Castle)
            {
                Debug.LogError("[성 단계] 성 맵 씬(NewGame)을 연 뒤 누르세요.");
                return;
            }

            for (var i = grid.transform.childCount - 1; i >= 0; i--)
                if (grid.transform.GetChild(i).GetComponent<SiteModule>() != null) Object.DestroyImmediate(grid.transform.GetChild(i).gameObject);
            var so = new SerializedObject(grid);
            var entries = so.FindProperty("entries");
            entries.ClearArray();
            var contents = new Dictionary<Vector2Int, Transform>();
            foreach (var placement in database.Site.Modules)
            {
                if (placement.stage != 1) continue;
                var module = (SiteModule)PrefabUtility.InstantiatePrefab(placement.module, grid.transform);
                module.name = $"Module_{placement.id}";
                module.transform.SetPositionAndRotation(database.Site.GetModuleCenter(placement, placement.module.Size), SiteLayout.GetRotation(placement));
                contents[new Vector2Int(placement.column, placement.row)] = module.transform.Find("Content") ?? module.transform;
                entries.arraySize++;
                var entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                entry.FindPropertyRelative("id").stringValue = placement.id;
                entry.FindPropertyRelative("instance").objectReferenceValue = module;
                if (placement.module.Kind == SiteModule.ModuleKind.Empty) continue;
                foreach (var placed in module.GetComponentsInChildren<PlacedObject>())
                    if (placed.GetComponentInChildren<Economy.PiggyBankView>() != null) Object.DestroyImmediate(placed.gameObject); // 저금통은 성이 맡는다
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var spots = CastleStages.Spots(1);
            foreach (var spot in spots)
            {
                var cell = new Vector2Int(Mathf.RoundToInt(spot.X / database.Site.CellSize), Mathf.RoundToInt(-spot.Z / database.Site.CellSize) + 1);
                var placed = (GameObject)PrefabUtility.InstantiatePrefab(database.Objects.Get(spot.Id).prefab, contents[cell]);
                placed.transform.SetPositionAndRotation(spot.At, Quaternion.Euler(0f, spot.Yaw, 0f));
            }
            EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
            Debug.Log($"[성 단계] 1단계를 씬에 깔았습니다: 칸 {contents.Count} · 놓인 것 {spots.Count}");
        }
    }
}

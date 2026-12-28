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
    /// 새 물류센터 땅 굽기 (N1-7 · N1-1, 메뉴 `APC/Setup/Bake Center Site`): `CenterLevel.csv`의 땅 크기로 `SiteLayout_Castle`의 칸 · 단계를 맞추고,
    /// 열린 `NewGame` 씬에 센터 레벨 1의 땅 · 사장실 방 · 시작 세트(`CenterMap.Start`)를 게임과 똑같이 깐다. 표나 시작 세트를 고치면 다시 누른다. 씬 저장은 손으로.
    /// </summary>
    static class CenterSiteBaker
    {
        [MenuItem("APC/Setup/Bake Center Site")]
        static void Bake()
        {
            var grid = Object.FindFirstObjectByType<SiteGrid>();
            var full = Object.FindFirstObjectByType<FullMap>();
            var database = (GameDatabase)new SerializedObject(Object.FindFirstObjectByType<GameManager>()).FindProperty("database").objectReferenceValue;
            if (grid == null || full == null || !full.IsCenter())
            {
                Debug.LogError("[센터 땅] NewGame 씬을 연 뒤 누르세요.");
                return;
            }
            SyncLayout(database);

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
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var spot in CenterMap.Start)
            {
                var cell = new Vector2Int(Mathf.FloorToInt(spot.X / CenterMap.Cell + 0.5f), 1 + Mathf.FloorToInt(-spot.Z / CenterMap.Cell + 0.5f));
                var placed = (GameObject)PrefabUtility.InstantiatePrefab(database.Objects.Get(spot.Id).prefab, contents[cell]);
                placed.transform.SetPositionAndRotation(spot.At, Quaternion.Euler(0f, spot.Yaw, 0f));
            }
            EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
            Debug.Log($"[센터 땅] 센터 레벨 1을 씬에 깔았습니다: 칸 {contents.Count} · 놓인 것 {CenterMap.Start.Length}");
        }

        /// <summary>빈 바닥 칸이 빠진 자리(옛 사무실 칸)를 채운다.</summary>
        static void FillCells(SerializedProperty modules, int cells)
        {
            var have = new HashSet<string>();
            Object tile = null;
            for (var i = 0; i < modules.arraySize; i++)
            {
                var module = modules.GetArrayElementAtIndex(i);
                var id = module.FindPropertyRelative("id").stringValue;
                have.Add(id);
                if (id.StartsWith("Empty_")) tile = module.FindPropertyRelative("module").objectReferenceValue;
            }
            for (var row = 1; row <= cells; row++)
                for (var column = 1; column <= cells; column++)
                {
                    var id = $"Empty_R{row}C{column}";
                    if (!have.Add(id)) continue;
                    modules.InsertArrayElementAtIndex(0);
                    var module = modules.GetArrayElementAtIndex(0);
                    module.FindPropertyRelative("id").stringValue = id;
                    module.FindPropertyRelative("module").objectReferenceValue = tile;
                    module.FindPropertyRelative("row").intValue = row;
                    module.FindPropertyRelative("column").intValue = column;
                    module.FindPropertyRelative("rotation").intValue = 0;
                    module.FindPropertyRelative("unlockLevel").intValue = 1;
                    module.FindPropertyRelative("cost").intValue = 0;
                    foreach (var text in new[] { "unlockWith", "content" }) module.FindPropertyRelative(text).stringValue = "";
                    module.FindPropertyRelative("zone").intValue = 0;
                    module.FindPropertyRelative("separate").boolValue = false;
                }
        }

        /// <summary>칸마다 열리는 센터 레벨, 레벨마다 땅 크기 · 값, 떨어진 사장실 방.</summary>
        static void SyncLayout(GameDatabase database)
        {
            var levels = database.Center.Levels;
            var so = new SerializedObject(database.Site);
            var modules = so.FindProperty("modules");
            FillCells(modules, levels.Rows[levels.Rows.Count - 1].cells);
            for (var i = modules.arraySize - 1; i >= 0; i--)
            {
                var module = modules.GetArrayElementAtIndex(i);
                var id = module.FindPropertyRelative("id").stringValue;
                if (id is "OfficeRoom" or "HrRoom") // 사장실 방 하나에 책상이 다 있다 (GDD 4.6)
                {
                    modules.DeleteArrayElementAtIndex(i);
                    continue;
                }
                var room = id == CenterMap.RoomId;
                if (room)
                {
                    module.FindPropertyRelative("column").intValue = CenterMap.RoomCell.x;
                    module.FindPropertyRelative("row").intValue = CenterMap.RoomCell.y;
                    module.FindPropertyRelative("rotation").intValue = 0;
                    module.FindPropertyRelative("separate").boolValue = true;
                }
                var level = room ? 1 : CenterMap.LevelOf(levels, module.FindPropertyRelative("row").intValue, module.FindPropertyRelative("column").intValue);
                module.FindPropertyRelative("stage").intValue = level;
                module.FindPropertyRelative("isStartArea").boolValue = level == 1;
            }
            var stages = so.FindProperty("stages");
            stages.arraySize = levels.Rows.Count;
            for (var i = 0; i < levels.Rows.Count; i++)
            {
                var stage = stages.GetArrayElementAtIndex(i);
                stage.FindPropertyRelative("size").vector2IntValue = Vector2Int.one * levels.Rows[i].cells;
                stage.FindPropertyRelative("earnedRequired").intValue = 0;
                stage.FindPropertyRelative("cost").intValue = levels.Rows[i].price;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(database.Site);
        }
    }
}

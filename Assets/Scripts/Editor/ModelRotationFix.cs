using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 3ds Max fbx 축 보정(X −90°)이 루트에 붙은 모델(메시 1개 — Unity가 빈 부모 없이 메시를 루트로 씀)을 `Preserve Hierarchy`로 고친다 (2026-12-07).
    /// 켜면 빈 루트(회전 0) 아래 자식 메시가 보정 회전을 가져, 루트 회전을 0으로 둬도 눕지 않는다. 메시 2개 이상 모델은 원래 이 구조.
    /// 이미 프리팹 · 씬에서 쓰는 모델은 렌더러가 자식으로 내려가 루트 오버라이드가 풀릴 수 있어 목록에 표시하고 확인을 받는다.
    /// </summary>
    static class ModelRotationFix
    {
        const string ModelRoot = "Assets/Art/Model";

        [MenuItem("Assets/APC/모델 회전 0으로 (선택한 FBX · 폴더)")]
        static void FixSelected()
        {
            var folders = Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Where(AssetDatabase.IsValidFolder).ToArray();
            var files = Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Where(p => !AssetDatabase.IsValidFolder(p));
            var paths = files.Concat(folders.Length > 0 ? AssetDatabase.FindAssets("t:Model", folders).Select(AssetDatabase.GUIDToAssetPath) : Enumerable.Empty<string>());
            Fix(paths.Distinct(), "선택한 FBX · 폴더");
        }

        [MenuItem("Assets/APC/모델 회전 0으로 (선택한 FBX · 폴더)", true)]
        static bool FixSelectedValid() => Selection.assetGUIDs.Length > 0;

        [MenuItem("APC/Art/Fix Model Rotation (Art/Model 전체 검사)")]
        static void FixAll() => Fix(AssetDatabase.FindAssets("t:Model", new[] { ModelRoot }).Select(AssetDatabase.GUIDToAssetPath), ModelRoot + " 전체");

        static void Fix(IEnumerable<string> paths, string scope)
        {
            var targets = paths.Where(NeedsFix).ToList();
            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("모델 회전", $"{scope}: 고칠 모델이 없습니다 (루트 회전이 모두 0).", "확인");
                return;
            }
            var used = UsedModels(targets);
            var lines = targets.Select(p => (used.Contains(p) ? "[사용 중] " : "") + Path.GetFileName(p)).ToList();
            var shown = string.Join("\n", lines.Take(25)) + (lines.Count > 25 ? $"\n… 외 {lines.Count - 25}개" : "");
            var warn = used.Count > 0 ? $"\n\n[사용 중] {used.Count}개는 프리팹 · 씬에서 쓰고 있습니다 — 렌더러가 자식으로 내려가 루트에 건 재질 · 회전 오버라이드가 풀릴 수 있습니다." : "";
            var message = $"{scope}: {targets.Count}개를 Preserve Hierarchy로 고칩니다.\n\n{shown}{warn}\n\n에디터 빌더(ModuleFloorEditor · CenterPropBuilder 등)가 경로로 불러오는 모델은 [사용 중]에 안 잡힙니다 — 기존 모델보다 새로 받은 모델에 쓰세요.";
            if (used.Count == 0)
            {
                if (!EditorUtility.DisplayDialog("모델 회전 0으로", message, "고치기", "취소")) return;
            }
            else
            {
                var choice = EditorUtility.DisplayDialogComplex("모델 회전 0으로", message, "모두 고치기", "취소", "사용 중 빼고 고치기");
                if (choice == 1) return;
                if (choice == 2) targets = targets.Where(p => !used.Contains(p)).ToList();
            }

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in targets)
                {
                    var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                    importer.preserveHierarchy = true;
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Debug.Log($"[ModelRotationFix] {targets.Count}개 고침:\n" + string.Join("\n", targets));
        }

        /// <summary>루트 회전이 0이 아니고 아직 Preserve Hierarchy가 꺼진 fbx.</summary>
        static bool NeedsFix(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer) || importer.preserveHierarchy) return false;
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return root != null && Quaternion.Angle(root.transform.localRotation, Quaternion.identity) > 0.5f;
        }

        /// <summary>targets 중 프리팹 · 씬 · 데이터 에셋이 직접 참조하는 것. shortcut: 코드가 경로 문자열로 불러오는 모델은 못 잡음 — 그런 로더가 생기면 경로 목록 추가.</summary>
        static HashSet<string> UsedModels(List<string> targets)
        {
            var set = new HashSet<string>(targets);
            var used = new HashSet<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab t:Scene t:ScriptableObject", new[] { "Assets" }))
            {
                foreach (var dep in AssetDatabase.GetDependencies(AssetDatabase.GUIDToAssetPath(guid), false))
                    if (set.Contains(dep)) used.Add(dep);
            }
            return used;
        }
    }
}

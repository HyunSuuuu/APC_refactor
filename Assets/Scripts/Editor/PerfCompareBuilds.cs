using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace APC.EditorTools
{
    /// <summary>
    /// 원본(f887c089) 대 리팩터링 사본 기기 성능 비교용 Android APK (2026-12-23). 두 프로젝트에 같은 파일을 두고 아래 두 상수만 다르다.
    /// 패키지 ID 끝에 접미사를 붙여 원본 앱 · 서로와 따로 설치되고 세이브도 따로 쓴다. 개발 빌드는 ".dev"를 더 붙인다.
    /// 서명은 디버그 키(키스토어 암호 없이 빌드) — 비교용이라 스토어 배포 불가. 빌드 뒤 ID · 이름 · 서명 설정은 원래대로 돌린다.
    /// 결과: Builds/Android/Perf/APC_{Label}_{Release|Dev}.apk, 로그 "[PerfCompareBuilds]".
    /// 씬에서 꺼져 있는 PerformanceHUD를 이 빌드에서만 켠다 (2026-12-23, 빌드용 씬 사본만 고침 — Game.unity 파일은 그대로).
    /// </summary>
    public static class PerfCompareBuilds
    {
        const string IdSuffix = ".refactor";   // 원본 프로젝트: ".base"
        const string Label = "Refactor";       // 원본 프로젝트: "Base"
        const string OutputFolder = "Builds/Android/Perf";

        /// <summary>성능 비교 빌드 중에만 true — 다른 빌드(AndroidBuilds)는 HUD를 켜지 않는다.</summary>
        internal static bool Building;

        [MenuItem("APC/Build/Android — 성능 비교 · 릴리즈")]
        static void BuildRelease() => EditorApplication.delayCall += () => Run(false);

        [MenuItem("APC/Build/Android — 성능 비교 · 개발 (GC · 드로우콜 값)")]
        static void BuildDevelopment() => EditorApplication.delayCall += () => Run(true);

        /// <summary>명령줄 빌드: Unity.exe -batchmode -quit -projectPath … -buildTarget Android -executeMethod APC.EditorTools.PerfCompareBuilds.BatchRelease (NewGame 씬은 뒤에 -newgame)</summary>
        public static void BatchRelease() => Run(false);
        public static void BatchDevelopment() => Run(true);

        static void Run(bool development)
        {
            var target = NamedBuildTarget.Android;
            var originalId = PlayerSettings.GetApplicationIdentifier(target);
            var originalName = PlayerSettings.productName;
            var originalKeystore = PlayerSettings.Android.useCustomKeystore;
            var kind = development ? "Dev" : "Release";
            var id = originalId + IdSuffix + (development ? ".dev" : "");
            var path = $"{OutputFolder}/APC_{Label}_{kind}.apk";
            Directory.CreateDirectory(OutputFolder);
            try
            {
                PlayerSettings.SetApplicationIdentifier(target, id);
                PlayerSettings.productName = $"APC {Label}{(development ? " Dev" : "")}";
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.buildAppBundle = false;
                Building = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { System.Environment.CommandLine.Contains("-newgame") ? "Assets/Scenes/NewGame.unity" : "Assets/Scenes/Game.unity" },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = development ? BuildOptions.Development : BuildOptions.None,
                });
                var s = report.summary;
                var line = $"[PerfCompareBuilds] {Label} {kind}: {s.result} · {path} · {s.totalSize / (1024f * 1024f):F1}MB · {s.totalTime.TotalSeconds:F0}초 · 에러 {s.totalErrors} · id {id}";
                if (s.result == BuildResult.Succeeded) Debug.Log(line);
                else Debug.LogError(line);
            }
            finally
            {
                Building = false;
                PlayerSettings.SetApplicationIdentifier(target, originalId);
                PlayerSettings.productName = originalName;
                PlayerSettings.Android.useCustomKeystore = originalKeystore;
                AssetDatabase.SaveAssets();
            }
        }
    }

    /// <summary>성능 비교 빌드에 들어가는 씬 사본에서 PerformanceHUD 오브젝트를 켠다 (Play 모드 · 다른 빌드는 그대로).</summary>
    sealed class PerfCompareEnableHud : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!PerfCompareBuilds.Building || report == null) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var hud in root.GetComponentsInChildren<APC.Debugging.PerformanceHUD>(true))
                {
                    hud.gameObject.SetActive(true);
                    Debug.Log($"[PerfCompareBuilds] PerformanceHUD 켬: {hud.name}");
                }
        }
    }
}

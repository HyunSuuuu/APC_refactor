using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace APC.EditorTools
{
    /// <summary>
    /// Android APK 2개 — Game 씬 · TycoonTest 씬을 따로 빌드해 한 기기에 같이 설치할 수 있게 한다 (2026-11-27).
    /// Tycoon은 패키지 ID 끝에 ".tycoon", 이름 끝에 " Tycoon"을 붙인다. 빌드 뒤 ID · 이름은 원래대로 돌린다.
    /// 결과: Builds/Android/APC_Game.apk · APC_Tycoon.apk, 로그 "[AndroidBuilds]".
    /// 디버그 창(DebugMenu) · 성능 패널(PerformanceHUD)은 빌드에도 들어간다 (2026-12-01 — 옛 StripDebugInBuild 삭제, 실기기에서 측정 · 치트).
    /// </summary>
    public static class AndroidBuilds
    {
        const string OutputFolder = "Builds/Android";

        [MenuItem("APC/Build/Android — Game + Tycoon (APK 2개)")]
        static void BuildBoth() => EditorApplication.delayCall += Run; // 메뉴를 바로 끝내고 다음 에디터 틱에 빌드 (MCP 호출이 빌드 시간 동안 막히지 않게)

        // R14: GameVertical 씬은 원본에서 지워져 그 빌드 메뉴도 뺐다
        static void Run()
        {
            var target = NamedBuildTarget.Android;
            var originalId = PlayerSettings.GetApplicationIdentifier(target);
            var originalName = PlayerSettings.productName;
            Directory.CreateDirectory(OutputFolder);
            try
            {
                Build("Game", new[] { "Assets/Scenes/Game.unity" }, originalId, originalName);
                Build("Tycoon", new[] { "Assets/Scenes/TycoonTest.unity" }, originalId + ".tycoon", originalName + " Tycoon");
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(target, originalId);
                PlayerSettings.productName = originalName;
                AssetDatabase.SaveAssets();
            }
            Debug.Log("[AndroidBuilds] 끝");
        }

        /// <summary>그래픽 API A/B — Tycoon을 OpenGL ES 3만으로 (기본은 Vulkan 먼저). 결과 APC_Tycoon_GLES.apk, ID + ".tycoon.gles"라 기존 Tycoon과 같이 설치됨.</summary>
        [MenuItem("APC/Build/Android — Tycoon GLES3 (그래픽 API A/B)")]
        static void BuildGles() => EditorApplication.delayCall += RunGles;

        static void RunGles()
        {
            var target = NamedBuildTarget.Android;
            var originalId = PlayerSettings.GetApplicationIdentifier(target);
            var originalName = PlayerSettings.productName;
            var originalApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            var originalAuto = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            Directory.CreateDirectory(OutputFolder);
            try
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
                Build("Tycoon_GLES", new[] { "Assets/Scenes/TycoonTest.unity" }, originalId + ".tycoon.gles", originalName + " GLES");
            }
            finally
            {
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, originalApis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, originalAuto);
                PlayerSettings.SetApplicationIdentifier(target, originalId);
                PlayerSettings.productName = originalName;
                AssetDatabase.SaveAssets();
            }
            Debug.Log("[AndroidBuilds] GLES 끝");
        }

        /// <summary>
        /// 렌더링 원인 가르기 (2026-12-04): RenderingTest 씬만 Windows Development 빌드 → 에디터 없이 같은 화면을 재서 에디터 탓인지 본다.
        /// Development라야 Batches · SetPass 같은 렌더 카운터가 나온다. 결과 Builds/Windows/RenderingTest/APC_RenderingTest.exe.
        /// </summary>
        [MenuItem("APC/Build/Windows — RenderingTest (Development)")]
        static void BuildRenderingTest() => EditorApplication.delayCall += () =>
        {
            const string path = "Builds/Windows/RenderingTest/APC_RenderingTest.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/RenderingTest.unity" },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development,
            });
            var summary = report.summary;
            var line = $"[AndroidBuilds] RenderingTest: {summary.result} · {path} · {summary.totalSize / (1024f * 1024f):F1}MB · {summary.totalTime.TotalSeconds:F0}초 · 에러 {summary.totalErrors}";
            if (summary.result == BuildResult.Succeeded) Debug.Log(line);
            else Debug.LogError(line);
        };

        /// <summary>발표용 (2026-12-23): NewGame · NewGame_Teams를 세로 창(540×960)으로. 이름이 달라 세이브 · 창 크기도 서로 섞이지 않는다. 결과 Builds/Windows/<씬 이름>/.</summary>
        [MenuItem("APC/Build/Windows — NewGame + NewGame_Teams (세로 창)")]
        static void BuildNewGames() => EditorApplication.delayCall += () =>
        {
            var name = PlayerSettings.productName;
            var width = PlayerSettings.defaultScreenWidth;
            var height = PlayerSettings.defaultScreenHeight;
            var native = PlayerSettings.defaultIsNativeResolution;
            var mode = PlayerSettings.fullScreenMode;
            try
            {
                PlayerSettings.defaultScreenWidth = 540;
                PlayerSettings.defaultScreenHeight = 960;
                PlayerSettings.defaultIsNativeResolution = false;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                foreach (var scene in new[] { "NewGame", "NewGame_Teams" })
                {
                    PlayerSettings.productName = "APC " + scene;
                    var summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { $"Assets/Scenes/{scene}.unity" },
                        locationPathName = $"Builds/Windows/{scene}/{scene}.exe",
                        target = BuildTarget.StandaloneWindows64,
                        targetGroup = BuildTargetGroup.Standalone,
                    }).summary;
                    var line = $"[AndroidBuilds] {scene}: {summary.result} · {summary.totalSize / (1024f * 1024f):F1}MB · {summary.totalTime.TotalSeconds:F0}초 · 에러 {summary.totalErrors}";
                    if (summary.result == BuildResult.Succeeded) Debug.Log(line);
                    else Debug.LogError(line);
                }
            }
            finally
            {
                PlayerSettings.productName = name;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.defaultIsNativeResolution = native;
                PlayerSettings.fullScreenMode = mode;
                AssetDatabase.SaveAssets();
            }
            Debug.Log("[AndroidBuilds] Windows 끝");
        };

        static void Build(string label, string[] scenes, string id, string productName)
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
            PlayerSettings.productName = productName;
            var path = $"{OutputFolder}/APC_{label}.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            var line = $"[AndroidBuilds] {label}: {summary.result} · {path} · {summary.totalSize / (1024f * 1024f):F1}MB · {summary.totalTime.TotalSeconds:F0}초 · 에러 {summary.totalErrors} · id {id}";
            if (summary.result == BuildResult.Succeeded) Debug.Log(line);
            else Debug.LogError(line);
        }
    }

}

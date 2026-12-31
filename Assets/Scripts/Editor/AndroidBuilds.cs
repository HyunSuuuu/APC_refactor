using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// `NewGame` 빌드 메뉴 — 게임 씬이 하나뿐이다 (2026-12-31 R16, 옛 Game · Tycoon · RenderingTest · NewGame_Teams 빌드는 씬과 함께 삭제).
    /// 바꾼 플레이어 설정(ID · 이름 · 그래픽 API · 창 크기)은 빌드 뒤 원래대로 돌린다. 로그 "[AndroidBuilds]".
    /// 디버그 창(DebugMenu) · 성능 패널(PerformanceHUD)은 빌드에도 들어간다 (2026-12-01 — 옛 StripDebugInBuild 삭제, 실기기에서 측정 · 치트).
    /// </summary>
    public static class AndroidBuilds
    {
        public const string GameScene = "Assets/Scenes/NewGame.unity";
        const string OutputFolder = "Builds/Android";

        /// <summary>결과 Builds/Android/APC_NewGame.apk.</summary>
        [MenuItem("APC/Build/Android — NewGame (APK)")]
        static void BuildApk() => EditorApplication.delayCall += () => Build("NewGame"); // 메뉴를 바로 끝내고 다음 에디터 틱에 빌드 (MCP 호출이 빌드 시간 동안 막히지 않게)

        /// <summary>그래픽 API A/B — OpenGL ES 3만으로 (기본은 Vulkan 먼저). 결과 APC_NewGame_GLES.apk, ID + ".gles"라 보통 APK와 같이 설치됨.</summary>
        [MenuItem("APC/Build/Android — NewGame GLES3 (그래픽 API A/B)")]
        static void BuildGles() => EditorApplication.delayCall += RunGles;

        static void RunGles()
        {
            var target = NamedBuildTarget.Android;
            var originalId = PlayerSettings.GetApplicationIdentifier(target);
            var originalName = PlayerSettings.productName;
            var originalApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            var originalAuto = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            try
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
                PlayerSettings.SetApplicationIdentifier(target, originalId + ".gles");
                PlayerSettings.productName = originalName + " GLES";
                Build("NewGame_GLES");
            }
            finally
            {
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, originalApis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, originalAuto);
                PlayerSettings.SetApplicationIdentifier(target, originalId);
                PlayerSettings.productName = originalName;
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>발표용 (2026-12-23): 세로 창(540×960). 결과 Builds/Windows/NewGame/NewGame.exe.</summary>
        [MenuItem("APC/Build/Windows — NewGame (세로 창)")]
        static void BuildWindows() => EditorApplication.delayCall += () =>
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
                PlayerSettings.productName = "APC NewGame";
                Log("Windows NewGame", BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { GameScene },
                    locationPathName = "Builds/Windows/NewGame/NewGame.exe",
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                }).summary);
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
        };

        static void Build(string label)
        {
            Directory.CreateDirectory(OutputFolder);
            var path = $"{OutputFolder}/APC_{label}.apk";
            Log($"{label} · {path} · id {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}", BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { GameScene },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            }).summary);
        }

        static void Log(string label, BuildSummary summary)
        {
            var line = $"[AndroidBuilds] {label}: {summary.result} · {summary.totalSize / (1024f * 1024f):F1}MB · {summary.totalTime.TotalSeconds:F0}초 · 에러 {summary.totalErrors}";
            if (summary.result == BuildResult.Succeeded) Debug.Log(line);
            else Debug.LogError(line);
        }
    }
}

using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace APC.EditorTools
{
    /// <summary>
    /// 이 컴퓨터의 git에 Unity 씬 병합 도구(UnityYAMLMerge)를 잇는다 (2026-12-31). 두 사람이 `NewGame.unity`의 서로 다른 곳을 고치면 저절로 합쳐진다.
    /// 어떤 파일에 쓸지는 `.gitattributes`(`*.unity`)가 정한다. 도구 자리는 컴퓨터 · Unity 버전마다 달라 이 저장소의 git 설정에만 적는다 — 버전을 올리면 다시 누른다.
    /// 안 누른 컴퓨터는 글자로 합친다(옛날 그대로). GitHub 웹에서 합칠 때도 글자로 합치므로, 씬이 겹치면 로컬에서 합친다.
    /// 같은 값을 서로 다르게 고쳤으면 git이 충돌이라고 알리고 씬에는 들어온 쪽 값이 남는다 — 충돌 표시 글자가 없으니 병합 출력에 적힌 항목을 씬에서 확인한다.
    /// </summary>
    static class SceneMergeSetup
    {
        [MenuItem("APC/Setup/Scene Merge Tool (이 컴퓨터의 git에 씬 병합 도구 연결)")]
        static void Connect()
        {
            var tool = $"{EditorApplication.applicationContentsPath}/Tools/UnityYAMLMerge{(Application.platform == RuntimePlatform.WindowsEditor ? ".exe" : "")}";
            if (!File.Exists(tool))
            {
                Debug.LogError($"[씬 병합] 도구가 없습니다: {tool}");
                return;
            }
            if (Write("name", "Unity scene merge") && Write("recursive", "binary") && Write("driver", $"'{tool}' merge -h -p --force --fallback none %O %B %A %A"))
                Debug.Log($"[씬 병합] 이 저장소의 git에 연결했습니다: {tool}");
        }

        static bool Write(string key, string value)
        {
            var start = new ProcessStartInfo("git") { WorkingDirectory = Directory.GetParent(Application.dataPath).FullName, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            foreach (var part in new[] { "config", "--local", $"merge.unityyamlmerge.{key}", value }) start.ArgumentList.Add(part);
            using var git = Process.Start(start);
            var error = git.StandardError.ReadToEnd();
            git.WaitForExit();
            if (git.ExitCode != 0) Debug.LogError($"[씬 병합] git 설정을 적지 못했습니다: {error}");
            return git.ExitCode == 0;
        }
    }
}

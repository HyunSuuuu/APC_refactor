using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace APC.Tests
{
    /// <summary>
    /// 씬 연기 테스트 (R14-4): 씬을 열고 Play로 몇 초 돌려 오류 · 예외 로그가 없는지 본다 — 주입 누락(씬 스코프 등록 빠짐)은 컴파일로 못 잡는다.
    /// 느려서(씬마다 약 10초) 평소 EditMode 실행에서는 빠진다: 이름이나 분류 `SceneSmoke`로 골라 돌린다.
    /// 오류는 `ErrorCapture`가 모은다.
    /// 주의: Game 씬은 세이브를 읽고 쓴다 — 사용자 세이브를 미리 옮겨 두고 돌린다.
    /// </summary>
    [Explicit, Category("SceneSmoke")]
    public sealed class SceneSmokeTests
    {
        const float Seconds = 10f;

        [UnityTest]
        public IEnumerator Scene_PlaysWithoutErrors(
            [Values("Assets/Scenes/NewGame.unity", "Assets/Scenes/NewGame_Teams.unity", "Assets/Lab/ToyLook/ToyLook_Test.unity", "Assets/Scenes/Game.unity", "Assets/Scenes/TycoonTest.unity", "Assets/Scenes/IdeaDemo.unity")] string path)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            ErrorCapture.Begin();
            yield return new EnterPlayMode();
            var until = Time.realtimeSinceStartup + Seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
            yield return new ExitPlayMode();
            Assert.That(ErrorCapture.End(), Is.Empty, path);
        }
    }
}

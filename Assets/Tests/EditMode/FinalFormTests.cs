using System.Collections;
using System.Linq;
using System.Reflection;
using APC.Core;
using APC.Site;
using APC.Staff;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace APC.Tests
{
    /// <summary>
    /// 디버그 [최종 형태] → (Game만) 저장 → 씬 다시 열기 → 같은 오브젝트 · 레벨 · 알바 수 (R14-6, 리팩터 CL G2 · G5 자동판).
    /// Explicit — Play를 돌리고 Game 씬은 사용자 세이브를 덮는다. 세이브 폴더 · PlayerPrefs를 백업한 뒤 돌린다. 결과 수치는 `[FinalForm]` 로그.
    /// 에러 로그는 `ErrorCapture`가 모은다.
    /// </summary>
    [Explicit, Category("FinalForm")]
    public sealed class FinalFormTests
    {
        static readonly string[] Scenes = { "Assets/Scenes/Game.unity", "Assets/Scenes/NewGame.unity" };

        [UnityTest]
        public IEnumerator FinalForm_BuildsAndRoundTrips([ValueSource(nameof(Scenes))] string scene)
        {
            ErrorCapture.Begin();
            EditorSceneManager.OpenScene(scene);
            yield return new EnterPlayMode();
            yield return Wait(3f);

            var menuType = System.Type.GetType("APC.Debugging.DebugMenu, APC.Debug");
            var menu = (MonoBehaviour)Object.FindAnyObjectByType(menuType, FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "DebugMenu 없음");
            var gm = DebugServices.Get<GameManager>();
            var routine = (IEnumerator)menuType.GetMethod("FinalForm", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(menu, new object[] { gm });
            menu.StartCoroutine(routine);
            yield return Wait(12f);

            var before = Snapshot();
            Debug.Log($"[FinalForm] {scene} 만든 뒤: {before} · 돈 {Money()}");
            Assert.Greater(DebugServices.Get<Registry<PlacedObject>>().Count, 0, "놓인 오브젝트 0");

            if (System.IO.Path.GetFileName(scene) == "Game.unity") // 세이브가 있는 씬만
            {
                var save = DebugServices.Get<GameSave>();
                var task = save.Save(sync: true);
                while (!task.IsCompleted) yield return null;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gm.gameObject.scene.name);
                yield return Wait(8f);
                var start = Time.realtimeSinceStartup;
                while (Snapshot() != before && Time.realtimeSinceStartup < start + 20f) yield return null; // 근무가 아닌 알바는 걸어 나간다 — PC가 바쁘면 8초로 모자란다
                var after = Snapshot();
                Debug.Log($"[FinalForm] {scene} 다시 연 뒤 (+{Time.realtimeSinceStartup - start:0.0}초): {after} · 돈 {Money()}");
                Assert.AreEqual(before, after, "세이브 왕복 뒤 달라짐");
            }

            yield return new ExitPlayMode();
            Assert.That(ErrorCapture.End(), Is.Empty, scene);
        }

        static string Snapshot()
        {
            var placed = DebugServices.Get<Registry<PlacedObject>>();
            var kinds = placed.GroupBy(p => p.Id).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}");
            var workers = DebugServices.Get<Registry<StaffWorker>>();
            var level = DebugServices.Get<LevelProgress>();
            return $"오브젝트 {placed.Count} ({string.Join(" ", kinds)}) · 알바 {workers.Count} · Lv.{level.Level.CurrentValue}"; // 돈은 도는 동안 바뀌어 Money()로 따로
        }

        static int Money() => DebugServices.Get<Wallet>().Cash.CurrentValue;

        static IEnumerator Wait(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }
    }
}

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
    /// 옛 본 게임(Game): 디버그 [최종 형태] → 저장 → 씬 다시 열기 → 같은 오브젝트 · 레벨 · 알바 수 (R14-6, N8-3에서 `FinalFormTests`에서 뗌).
    /// **사용자 세이브를 덮고 서버에도 올린다** — 세이브 폴더 · PlayerPrefs를 백업한 뒤 분류 `OldGameSave`로만 돌린다.
    /// </summary>
    [Explicit, Category("OldGameSave")]
    public sealed class OldGameSaveTests
    {
        const string Scene = "Assets/Scenes/Game.unity";

        [UnityTest]
        public IEnumerator FinalForm_RoundTrips()
        {
            ErrorCapture.Begin();
            EditorSceneManager.OpenScene(Scene);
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
            Debug.Log($"[OldGameSave] 만든 뒤: {before}");
            Assert.Greater(DebugServices.Get<Registry<PlacedObject>>().Count, 0, "놓인 오브젝트 0");

            var save = DebugServices.Get<GameSave>();
            var task = save.Save(sync: true);
            while (!task.IsCompleted) yield return null;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gm.gameObject.scene.name);
            yield return Wait(8f);
            Assert.AreEqual(before, Snapshot(), "세이브 왕복 뒤 달라짐");

            yield return new ExitPlayMode();
            Assert.That(ErrorCapture.End(), Is.Empty);
        }

        static string Snapshot()
        {
            var placed = DebugServices.Get<Registry<PlacedObject>>();
            var kinds = placed.GroupBy(p => p.Id).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}");
            var workers = DebugServices.Get<Registry<StaffWorker>>();
            var level = DebugServices.Get<LevelProgress>();
            return $"오브젝트 {placed.Count} ({string.Join(" ", kinds)}) · 알바 {workers.Count} · Lv.{level.Level.CurrentValue}"; // 돈은 도는 동안 바뀐다
        }

        static IEnumerator Wait(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }
    }
}

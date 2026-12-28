using System.Collections;
using System.Linq;
using APC.Core;
using APC.Data;
using APC.Debugging;
using APC.Site;
using APC.Staff;
using APC.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace APC.Tests
{
    /// <summary>
    /// 새 물류센터(NewGame)를 Play로 돌려 본다 (N8-3): 센터 레벨이 끝나는 구간(7 · 9 · 12) · 기차 앞(13) · 완성(14 = [최종 형태])으로 건너뛰어,
    /// 놓인 것이 모두 배치 규칙에 맞고 알바마다 자리가 있고 에러가 없는가. 완성은 확정 배치도(`CenterLayout.csv`)와 개수까지 같은가.
    /// 앞 구간들은 이 안에 들어 있다(차례로 쌓는다). 저장이 없는 씬이라 세이브를 건드리지 않는다. Play를 돌려 느리므로 Explicit — 분류 `FinalForm`으로 돌린다.
    /// </summary>
    [Explicit, Category("FinalForm")]
    public sealed class FinalFormTests
    {
        const string ScenePath = "Assets/Scenes/NewGame.unity";
        const int Full = 14, MostPerRole = 20; // 완성 구간 · 직무마다 채우는 최대 (FullMapFinalForm과 같음)
        static readonly (int Segment, int Level)[] Checked = { (7, 1), (9, 2), (12, 3), (13, 4), (Full, 4) };

        [UnityTest]
        public IEnumerator SkippedSegments_AreReady()
        {
            ErrorCapture.Begin();
            EditorSceneManager.OpenScene(ScenePath);
            yield return new EnterPlayMode();
            yield return Until(() => Object.FindAnyObjectByType<FullMapStart>() is { Done: true }, "씬 시작");
            foreach (var (segment, level) in Checked)
            {
                CenterSkip.Go(segment, SceneManager.GetActiveScene());
                yield return Until(() => CenterSkip.Arrived == segment, $"구간 {segment}");
                if (CenterSkip.Arrived != segment) break;
                for (var i = 0; i < 5; i++) yield return null; // 새 건물 · 기차의 Start

                var staff = Object.FindAnyObjectByType<StaffService>();
                Same(level, Object.FindAnyObjectByType<SiteExpansion>().Stage.CurrentValue, $"구간 {segment} 센터 레벨");
                Same(CenterSkip.Segments[segment - 1].Cash, DebugServices.Get<Wallet>().Cash.CurrentValue, $"구간 {segment} 돈");
                Same("", string.Join(" | ", Object.FindAnyObjectByType<ObjectPlacer>(FindObjectsInactive.Include).DebugBroken()), $"구간 {segment} 규칙에 안 맞는 것");
                Same(0, staff.Workers.Count(w => w.Post == null), $"구간 {segment} 자리 없는 알바");
                if (segment == Full) SameAsLayout(staff);
            }
            yield return new ExitPlayMode();
            Assert.That(ErrorCapture.End(), Is.Empty);
        }

        static void SameAsLayout(StaffService staff)
        {
            var layout = DebugServices.Get<GameManager>().Database.Center.Layout;
            var want = CenterMap.Objects(layout).Concat(CenterMap.Stations(layout)).GroupBy(s => s.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}");
            var placed = DebugServices.Get<Registry<PlacedObject>>()
                .Where(p => p.gameObject.activeInHierarchy && p.GetComponentInParent<SiteModule>() is not { Kind: SiteModule.ModuleKind.Fixed }) // 사장실 방 안 가구는 뺀다
                .GroupBy(p => p.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}");
            Same(string.Join(", ", want), string.Join(", ", placed), "배치표와 놓인 것");
            Same(2, DebugServices.Get<ObjectInventory>().CountAll(CenterMap.TrainCar), "기차");
            foreach (var role in new[] { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick, StaffRole.Repair, StaffRole.Wrap })
                Same(Mathf.Min(staff.SlotCount(role), MostPerRole), staff.CountRole(role), $"{role} 알바");
        }

        /// <summary>다르면 에러 로그로 남긴다 — 끝까지 돌고 Play를 끈 뒤 한꺼번에 본다.</summary>
        static void Same(object want, object got, string what)
        {
            if (!Equals(want, got)) Debug.LogError($"{what}: [{want}]이어야 하는데 [{got}]");
        }

        static IEnumerator Until(System.Func<bool> done, string what)
        {
            const float limit = 40f;
            var end = Time.realtimeSinceStartup + limit;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Debug.LogError($"{what}: {limit}초를 기다려도 안 끝남");
        }
    }
}

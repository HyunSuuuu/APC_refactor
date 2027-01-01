using System.Collections;
using System.Linq;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace APC.Debugging
{
    /// <summary>
    /// [구간 건너뛰기] (N8-3, GDD 15.3): 씬을 새로 열고, 고른 구간의 앞까지 플레이어가 할 일(놓기 · 잠긴 구역 · 넓히기 · 고용)을 차례로 해 준 뒤 그 구간에 쓸 돈을 준다.
    /// 놓기 · 넓히기는 진짜 규칙 그대로(`IObjectPlacing.PlaceAt` · `SiteExpansion.Expand`)라, 규칙이나 건물 크기가 바뀌어 못 놓게 되면 에러로 알린다.
    /// 구간 13 · 14는 확정 배치도 (`FullMapFinalForm` — 13은 기차를 뺀 것). 고르는 단추는 `DebugMenu`.
    /// </summary>
    public sealed class CenterSkip
    {
        /// <summary>구간 이름 · 그 구간에 쓸 돈 `임시`. 1은 시작 화면부터, 2의 돈은 바닥에 놓인 시작 돈.</summary>
        public static readonly (string Name, int Cash)[] Segments =
        {
            ("시작 화면", 0), ("게이트", 0), ("첫 물류", 600), ("보관 구역", 900), ("새로운 색", 2500), ("휴게실", 1500), ("1차 확장", 5000),
            ("선반 고장", 5000), ("2차 확장", 11000), ("랩핑", 8000), ("교육", 10000), ("3차 확장", 31000), ("기차", 25000), ("완성", 0),
        };

        const int AreaOpens = 5, FullFrom = 13; // 잠긴 구역을 여는 구간 · 확정 배치도로 시작하는 구간
        static bool Expands(int segment) => segment is 7 or 9; // 12의 마지막 확장은 확정 배치도가 한다

        // 그 구간에 새로 놓는 것 = 땅 왼쪽 위에서 가운데까지 (m, 그때의 땅 기준 — 넓어지면 앞서 놓은 것은 벽을 따라간다).
        // 시퀀스 `배치` 탭 자리에서 게이트 · 벽 · 작업 자리와 겹치는 것만 근처로 옮겼다 `임시`
        static readonly (int Segment, string Id, float X, float Y)[] Spots =
        {
            (2, "Unload", 6f, 6f), (2, "LoadBrown", 34f, 15f),
            (4, CenterMap.Storage, 30f, 6f), (4, "ShelfBrown", 25.5f, 2.5f), (4, "ShelfBrown", 25.5f, 6.5f), (4, "ShelfBrown", 24.5f, 15.5f),
            (5, "LoadBlue", 34f, 22f), (5, "ShelfBlue", 29.5f, 15f), (5, "ShelfBlue", 24.5f, 21f), (5, "ShelfBlue", 29.5f, 21f), (5, CenterMap.Sorter, 18f, 6f),
            (6, CenterMap.Rest, 6f, 29f),
            (7, CenterMap.Cafe, 16f, 56f), (7, CenterMap.Playground, 16f, 48.5f), (7, "Unload", 6f, 18f),
            (7, "ShelfBrown", 43.5f, 2.5f), (7, "ShelfBlue", 43.5f, 7.5f), (7, "ShelfBrown", 43.5f, 15f), (7, "ShelfBlue", 43.5f, 21f),
            (8, CenterMap.Workshop, 7f, 33f), (8, CenterMap.Workbench, 16f, 27f), (8, CenterMap.Crane, 17.5f, 36f),
            (10, CenterMap.Wrap, 68f, 42f), (10, CenterMap.WrapRack, 60f, 50.5f), (10, "LoadPurple", 82f, 57f), (10, CenterMap.Storage, 62f, 70f),
            (10, "ShelfPurple", 56f, 66f), (10, "ShelfPurple", 56f, 72f), (10, "ShelfPurple", 68.5f, 62f), (10, "ShelfBrown", 62f, 62f), (10, "ShelfBlue", 56f, 60f),
            (11, CenterMap.Training, 7f, 40f), (11, CenterMap.Gym, 17f, 36.5f), (11, CenterMap.Counsel, 17f, 44f),
        };

        static readonly (int Segment, StaffRole Role, int Count)[] Crew = // `임시`
        {
            (3, StaffRole.Unload, 1), (4, StaffRole.Sort, 1), (5, StaffRole.Unload, 1), (5, StaffRole.Scan, 2), (5, StaffRole.Sort, 2), (5, StaffRole.Pick, 2),
            (6, StaffRole.Sort, 1), (6, StaffRole.Pick, 2), (7, StaffRole.Unload, 2), (7, StaffRole.Sort, 4), (8, StaffRole.Repair, 2),
            (10, StaffRole.Sort, 5), (10, StaffRole.Wrap, 2), (10, StaffRole.Pick, 2),
        };

        static int pending; // 다시 연 씬에서 이어서 할 구간

        /// <summary>도착한 구간 (가는 중이면 0).</summary>
        public static int Arrived { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => pending = Arrived = 0;

        [Inject] SiteGrid grid;
        [Inject] SiteExpansion expansion;
        [Inject] CenterShop shop;
        [Inject] IObjectPlacing placing;
        [Inject] StaffService staff;
        [Inject] Wallet wallet;
        [Inject] Logistics.DroppedCash dropped;
        [Inject] CastleWorks works;
        [Inject] Logistics.Warehouse warehouse;
        [Inject] GameDatabase database;

        /// <summary>씬을 다시 열어 그 구간으로. 나머지는 다시 열린 씬의 `DebugMenu`가 <see cref="Resume"/>으로 잇는다.</summary>
        public static void Go(int segment, Scene scene)
        {
            pending = segment;
            Arrived = 0;
            Time.timeScale = 1f;
            DG.Tweening.DOTween.KillAll(); // 사라질 오브젝트의 연출이 경고를 내지 않게
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single)); // 빌드 씬 목록에 없어도 열린다
#else
            SceneManager.LoadScene(scene.name);
#endif
        }

        /// <summary>이어서 할 일. 없으면 null. final(기차도) = 확정 배치도로 채우기.</summary>
        internal static IEnumerator Resume(System.Func<bool, IEnumerator> final)
        {
            var segment = pending;
            pending = 0;
            if (segment < 1) return null;
            var skip = new CenterSkip();
            Spawn.Resolver.Inject(skip);
            return skip.Run(segment, final);
        }

        IEnumerator Run(int segment, System.Func<bool, IEnumerator> final)
        {
            var start = Object.FindFirstObjectByType<FullMapStart>();
            while (!start.Done) yield return null;
            if (segment > 1 && Object.FindFirstObjectByType<UI.StartScreen>() is { } screen) screen.Enter();
            if (segment >= FullFrom) yield return final(segment > FullFrom);
            else for (var done = 2; done < segment; done++)
            {
                if (done == AreaOpens) shop.AreaOpen = true;
                while (Busy()) yield return null;
                Do(done);
                yield return null; // 새 건물의 Start 뒤에 다음 구간 (넓히기가 하위 건물 · 알바를 같이 옮긴다)
            }
            if (segment > 2) dropped.Clear(); // 시작 돈은 구간 2에서 다 주웠다
            wallet.Add(Segments[segment - 1].Cash);
            Arrived = segment;
            Debug.Log($"[센터] 구간 {segment} {Segments[segment - 1].Name}부터: 센터 Lv.{expansion.Stage.CurrentValue} · 알바 {staff.Workers.Count}명 · ₩{wallet.Cash.CurrentValue:N0}");
        }

        /// <summary>놓을 자리가 아직 막혀 있나: 연 구역에 남은 자물쇠의 돈 발판 · 앞 구간에서 놓아 커지는 중인 선반(작업 자리가 잠깐 1.15배까지 넓어져 옆 자리를 막는다).</summary>
        bool Busy() => (shop.AreaOpen && Object.FindFirstObjectByType<LockedArea>() != null) || warehouse.Shelves.Any(s => DG.Tweening.DOTween.IsTweening(s.transform));

        /// <summary>그 구간에서 할 일을 한꺼번에.</summary>
        void Do(int segment)
        {
            if (Expands(segment)) expansion.Expand();
            grid.TryGetOpenRect(out var land);
            foreach (var (at, id, x, y) in Spots)
            {
                if (at != segment) continue;
                var yaw = database.Objects.Get(id).mount == WallMount.Right ? 180f : 0f;
                if (placing.PlaceAt(id, new Vector3(land.xMin + x, 0f, land.yMax - y), yaw, out var why) == null) Debug.LogError($"[센터] 구간 {segment}의 {id} ({x}, {y})를 못 놓음 — {why}");
                if (id == CenterMap.Sorter) works.DebugFit(1); // 공짜 톱니바퀴도 끼운 것으로 — 남겨 두면 플레이어가 시작하자마자 들어 상자를 못 든다
            }
            grid.NotifyMoved(); // 벽 · 길찾기 다시
            foreach (var (at, role, count) in Crew)
                for (var i = 0; at == segment && i < count; i++) staff.Spawn(role);
        }
    }
}

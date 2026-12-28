using System.Collections;
using APC.Core;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 전체 맵 새 게임 시작 (NewGame, GDD 13.1): 튜토리얼 · 안내를 건너뛰고 메인 랜드마크 · 하차 1 · 상차 2 · 적재함 4를 놓는다.
    /// 레벨은 최대(해금은 땅 단계와 돈으로만), 트럭은 상 · 하차 1대씩, 돈 ₩0 · 알바 0명 `임시`.
    /// </summary>
    public sealed class FullMapStart : MonoBehaviour
    {
        [System.Serializable]
        struct Placement
        {
            public string id;
            public Vector3 at;
            public float yaw;
        }

        [SerializeField, Tooltip("처음 놓이는 것 (위에서부터 차례로)")] Placement[] placements;
        [SerializeField] Vector3 playerStart = new(66f, 0.1f, -44f);

        [VContainer.Inject] SiteGrid siteGrid;
        [VContainer.Inject] LevelProgress level;
        [VContainer.Inject] PlayerUpgrades upgrades;
        [VContainer.Inject] TutorialProgress tutorial;
        [VContainer.Inject] Economy.PartService parts;
        [VContainer.Inject] IObjectPlacing placing;
        [VContainer.Inject] Characters.PlayerMover player;
        [VContainer.Inject] FullMap fullMap;
        [VContainer.Inject] CannonShow cannonShow; // 대포 출퇴근이 있는 씬에만
        [VContainer.Inject] CenterArranger center; // 새 물류센터에만
        [VContainer.Inject] Logistics.DroppedCash dropped; // 새 물류센터에만
        [VContainer.Inject] Data.GameDatabase database;
        [VContainer.Inject] CastleWorks works; // 성 맵에만 (R15, 원본 정적 ZoneBuilding)

        // R14: 튜토리얼 · 배치 화면은 UI 층 — 포트(TutorialProgress.SkipAll · IObjectPlacing)로 부른다 (원본 정적 Instance)
        IEnumerator Start()
        {
            while (siteGrid.OpenedCells.Count == 0 || !tutorial.CanSkip) yield return null;
            yield return null; // 튜토리얼이 첫 프레임에 깔린 뒤

            level.Restore(level.MaxLevel, 0); // ReachLevel은 레벨업 배너를 레벨마다 띄운다 (Restore는 조용히)
            upgrades.RestoreTrucks(new[] { 1, 1 }, new[] { 1, 1 });
            tutorial.SkipAll(); // 열림 안내는 최대 레벨 기준으로 끝낸 것으로
            StartSequence.ReleaseTutorial(parts); // 트럭 · 파트 시계 시작

            if (fullMap.Config.Castle)
            {
                center.PlaceStart();
                dropped.Drop(database.Center.StartingCash, CenterMap.StartingCashAt);
            }
            else foreach (var p in placements)
            {
                if (placing.PlaceAt(p.id, p.at, p.yaw, out var why) == null) Debug.LogError($"[전체 맵] 시작 세트를 못 놓음: {p.id} {p.at} — {why}");
            }
            if (cannonShow != null) cannonShow.Begin();
            siteGrid.NotifyMoved(); // 벽 · 길찾기 다시
            if (fullMap.Config.Castle) works.DropSorterPart(new Vector3(76f, 0f, -53f)); // 첫 톱니바퀴는 공짜

            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; // 켜 두면 위치를 직접 못 바꾼다
            player.transform.position = fullMap.Config.Castle ? CenterMap.PlayerStart : playerStart;
            controller.enabled = true;
        }
    }
}

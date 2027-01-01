using System.Collections;
using APC.Core;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>새 게임 시작 (GDD 13.1): 시작 건물 · 바닥의 시작 돈 · 대포 · 플레이어 자리 · 첫날 시계.</summary>
    public sealed class FullMapStart : MonoBehaviour
    {
        [Inject] SiteGrid siteGrid;
        [Inject] Economy.DayService day;
        [Inject] Characters.PlayerMover player;
        [Inject] CannonShow cannonShow;
        [Inject] CenterArranger center;
        [Inject] Logistics.DroppedCash dropped;
        [Inject] Data.GameDatabase database;

        /// <summary>시작 세트까지 끝났다 (구간 건너뛰기가 이 뒤에 이어서 놓는다).</summary>
        public bool Done { get; private set; }

        IEnumerator Start()
        {
            while (siteGrid.OpenedCells.Count == 0) yield return null;
            yield return null; // 다른 서비스가 Start를 마친 뒤

            day.Begin();

            center.PlaceStart();
            dropped.Drop(database.Center.StartingCash, CenterMap.StartingCashAt);
            cannonShow.Begin();
            siteGrid.NotifyMoved(); // 벽 · 길찾기 다시

            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; // 켜 두면 위치를 직접 못 바꾼다
            player.transform.position = CenterMap.PlayerStart;
            controller.enabled = true;
            Done = true;
        }
    }
}

using System.Collections;
using APC.Site;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>기차역 (N7, GDD 7.8): 놓으면 바로 열리고 정차 지점 2개를 준다. 기찻길은 그리고, 기차는 상점에서 산 수만큼 달린다.</summary>
    public sealed class TrainLandmark : MonoBehaviour
    {
        [SerializeField, Tooltip("열릴 때 톡 튀는 모습")] Transform art;
        [SerializeField, Tooltip("열리면 켜지는 것")] GameObject[] openParts;

        [Inject] TrainService trains;
        [Inject] ObjectInventory inventory;
        [Inject] CenterArranger center;
        [Inject] FullMap fullMap;

        bool opened;

        IEnumerator Start()
        {
            foreach (var part in openParts) part.SetActive(opened);
            yield return new WaitForSeconds(0.1f); // 배치 화면(멈춘 시간)에서 저장한 뒤
            Open();
        }

        void Open()
        {
            if (opened) return;
            opened = true;
            art.DOPunchScale(Vector3.one * 0.15f, 0.5f, 6, 0.5f).SetLink(gameObject);
            foreach (var part in openParts) part.SetActive(true);
            inventory.Changed.Subscribe(_ => MatchBought()).AddTo(this);
            MatchBought();
            center.GiveStations();
        }

        /// <summary>기차 수 = 상점에서 산 수.</summary>
        void MatchBought()
        {
            var bought = inventory.CountAll(CenterMap.TrainCar);
            if (bought != trains.Owned) trains.Configure(bought, fullMap.Config.TrainCars, fullMap.Config.TrainSpeed);
        }

        /// <summary>디버그 [최종 형태]: 바로 열고 기찻길을 깔고 기차를 채운다.</summary>
        public void DebugMax()
        {
            Open();
            center.LayRail();
            center.FillTrains();
        }
    }
}

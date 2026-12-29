using APC.Core;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>역원 (전체 맵, 2026-12-24 사용자): 역마다 1명, 승강장 끝에서 기차가 오면 깃발을 든다. 상자에는 손대지 않는다. 고용 명단에 없고 일급도 없다 `임시`.
    /// R14: 기차는 주입, Update는 Ticker로.</summary>
    public sealed class StationCrew : MonoBehaviour, IUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] TrainService trains;
        [Inject] GameManager gameManager;

        [SerializeField, Tooltip("켤 모델 하나를 무작위로")] GameObject[] models;
        [SerializeField, Tooltip("깃발 — 기차가 오면 세운다")] Transform flag;

        RailStation station;
        float along; // 역 앞에서 레일을 따라간 거리 (m)

        internal void Setup(RailStation owner)
        {
            station = owner;
            for (var i = 0; i < models.Length; i++) models[i].SetActive(i == 0);
            Visuals.SkinnedCombine.Combine(models[0], gameManager.Database.BoneSkins);
            Visuals.BlobShadow.Attach(gameObject, 1.1f);
            ToStation();
        }

        /// <summary>역이 옮겨졌거나 레일이 바뀌었다 — 제자리로.</summary>
        internal void ToStation()
        {
            along = station.EndAlong - 1.2f;
            transform.position = station.RailSide(along);
            var to = station.RailPoint(along) - transform.position;
            to.y = 0f;
            transform.rotation = Quaternion.LookRotation(to);
        }

        void OnEnable() => tick.Start(this);

        void OnDisable() => tick.Stop(this);

        public void OnUpdate()
        {
            if (station == null || Time.deltaTime <= 0f || !station.HasTrack) return;
            var up = station.OnRail && trains.Watched(station.At + along);
            flag.localRotation = Quaternion.RotateTowards(flag.localRotation, Quaternion.Euler(up ? 0f : 100f, 0f, 0f), 360f * Time.deltaTime);
        }
    }
}

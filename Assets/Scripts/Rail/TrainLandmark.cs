using APC.Site;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 기차역 랜드마크 (전체 맵, GDD 13.1): 발판에 돈을 내면 기본 레일 · 역 3곳 · 기차 1대가 생기고,
    /// 그 뒤로 짐칸 · 기차 · 속도 발판과 [레일 그리기] 자리가 나온다. 값은 `FullMapConfig` `임시`.
    /// R14: 역 놓기 · 그리기 화면은 UI 층이라 포트(`IObjectPlacing` · `IRailDrawing`)로 부른다 (원본 `ObjectPlacer` · `RailPlacer` 정적 호출).
    /// </summary>
    public sealed class TrainLandmark : LockedLandmark
    {
        [Inject] TrainService trains;
        [Inject] RailTrack track;
        [Inject] IObjectPlacing placing;
        [Inject] IRailDrawing drawing;
        [Inject] ObjectInventory inventory;
        [Inject] Site.CastleArranger castle; // 성 맵에만 (R15, 원본 정적 CastleStages.LayRail)
        [Inject] Site.CastleWorks works; // 성 맵에만 (R15) — 기차 부품을 떨군다 (원본 정적 MachinePart.Spawn)
        [Inject] Core.Registry<RailStation> stations; // R15: 원본 RailStation.All
        [Inject] Core.Registry<Logistics.LandmarkSorter> sorters; // R15: 원본 LandmarkSorter.Of 정적 목록

        protected override string Title => "기차 열기";
        protected override int Price => Config.TrainUnlockPrice;
        protected override string OpenedMessage => "기차역이 열렸어요.";

        /// <summary>강화 단계 = 1 + 산 기차 · 짐칸 · 끼운 부품 수.</summary>
        public int Level => trains.Owned + trains.Cars - Config.TrainCars + UnityEngine.Mathf.RoundToInt((trains.Speed - Config.TrainSpeed) / (Config.Castle ? Config.TrainSpeedStep : 1f));

        /// <summary>기본 레일 자리에 이미 무엇이 놓였으면 역은 보관함으로 주고 바로 그리게 한다.</summary>
        protected override void Opened()
        {
            trains.Configure(1, Config.TrainCars, Config.TrainSpeed);
            var laid = Config.Castle ? castle.LayRail() : track.Set(Config.DefaultRail, out _);
            if (!Config.Castle) foreach (var spot in Config.DefaultStations)
            {
                if (!laid || placing == null || placing.PlaceAt(RailStation.Id, spot.at, spot.yaw, out _) == null) inventory?.Add(RailStation.Id);
            }
            siteGrid.NotifyMoved(); // 길찾기 다시
            if (!laid) drawing?.Begin();
            NextCar(0);
            NextTrain(0);
            NextSpeed(0);
        }

        protected override void Maxed()
        {
            trains.Configure(1 + Config.TrainPrices.Length, Config.TrainCars + Config.CarPrices.Length, Config.TrainSpeed + Config.SpeedPrices.Length * Config.TrainSpeedStep);
            if (Config.Castle) trains.AddPart(Config.SpeedPrices.Length);
        }

        void NextCar(int bought)
        {
            if (bought >= Config.CarPrices.Length) return;
            SpawnPad(0, $"짐칸 +1 ({trains.Cars} → {trains.Cars + 1})", Config.CarPrices[bought], () =>
            {
                trains.Configure(trains.Owned, trains.Cars + 1, trains.Speed);
                NextCar(bought + 1);
            });
        }

        void NextTrain(int bought)
        {
            if (bought >= Config.TrainPrices.Length) return;
            SpawnPad(1, $"기차 +1 ({trains.Owned} → {trains.Owned + 1})", Config.TrainPrices[bought], () =>
            {
                trains.Configure(trains.Owned + 1, trains.Cars, trains.Speed);
                NextTrain(bought + 1);
            });
        }

        /// <summary>기차 부품을 끼울 역 = 분류기에서 가장 가까운 역.</summary>
        UnityEngine.Transform PartStation()
        {
            UnityEngine.Transform best = null;
            var sorter = Logistics.LandmarkSorter.Of(sorters, Data.CargoBranch.Main).transform.position;
            foreach (var station in stations)
                if (best == null || (station.transform.position - sorter).sqrMagnitude < (best.position - sorter).sqrMagnitude) best = station.transform;
            return best;
        }

        void NextSpeed(int bought)
        {
            if (bought >= Config.SpeedPrices.Length) return;
            if (Config.Castle) // 부품을 사서 역에 끼운다 (2026-12-24 사용자)
            {
                SpawnPad(2, "기차 부품", Config.SpeedPrices[bought], () => works.SpawnPart(transform.TransformPoint(padSpots[2] + UnityEngine.Vector3.back * 2.5f), bought + 1, PartStation, () =>
                {
                    trains.Configure(trains.Owned, trains.Cars, trains.Speed + Config.TrainSpeedStep);
                    trains.AddPart(bought + 1);
                    NextSpeed(bought + 1);
                }));
                return;
            }
            SpawnPad(2, $"속도 +1 ({trains.Speed:0} → {trains.Speed + 1f:0})", Config.SpeedPrices[bought], () =>
            {
                trains.Configure(trains.Owned, trains.Cars, trains.Speed + 1f);
                NextSpeed(bought + 1);
            });
        }
    }
}

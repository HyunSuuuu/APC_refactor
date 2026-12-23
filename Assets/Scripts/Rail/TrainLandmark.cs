using APC.Core;
using APC.Site;
using APC.UI;

namespace APC.Rail
{
    /// <summary>
    /// 기차역 랜드마크 (전체 맵, Full_설계 3.3): 발판에 돈을 내면 기본 레일 · 역 3곳 · 기차 1대가 생기고,
    /// 그 뒤로 짐칸 · 기차 · 속도 발판과 [레일 그리기] 자리가 나온다. 값은 `FullMapConfig` `임시`.
    /// </summary>
    public sealed class TrainLandmark : LockedLandmark
    {
        static TrainService Trains => TrainService.Instance;

        protected override string Title => "기차 열기";
        protected override int Price => Config.TrainUnlockPrice;

        /// <summary>기본 레일 자리에 이미 무엇이 놓였으면 역은 보관함으로 주고 바로 그리게 한다.</summary>
        protected override void Opened()
        {
            Trains.Configure(1, Config.TrainCars, Config.TrainSpeed);
            var laid = RailTrack.Instance.Set(Config.DefaultRail, out _);
            foreach (var spot in Config.DefaultStations)
            {
                if (!laid || ObjectPlacer.DebugPlaceAt(ObjectPlacer.StationId, spot.at, spot.yaw) == null) GameManager.Instance.Objects.Add(ObjectPlacer.StationId);
            }
            SiteGrid.Instance.NotifyMoved(); // 길찾기 다시
            if (!laid) RailPlacer.Instance.Begin();
            NextCar(0);
            NextTrain(0);
            NextSpeed(0);
        }

        protected override void Maxed()
            => Trains.Configure(1 + Config.TrainPrices.Length, Config.TrainCars + Config.CarPrices.Length, Config.TrainSpeed + Config.SpeedPrices.Length);

        void NextCar(int bought)
        {
            if (bought >= Config.CarPrices.Length) return;
            SpawnPad(0, $"짐칸 +1 ({Trains.Cars} → {Trains.Cars + 1})", Config.CarPrices[bought], () =>
            {
                Trains.Configure(Trains.Owned, Trains.Cars + 1, Trains.Speed);
                NextCar(bought + 1);
            });
        }

        void NextTrain(int bought)
        {
            if (bought >= Config.TrainPrices.Length) return;
            SpawnPad(1, $"기차 +1 ({Trains.Owned} → {Trains.Owned + 1})", Config.TrainPrices[bought], () =>
            {
                Trains.Configure(Trains.Owned + 1, Trains.Cars, Trains.Speed);
                NextTrain(bought + 1);
            });
        }

        void NextSpeed(int bought)
        {
            if (bought >= Config.SpeedPrices.Length) return;
            SpawnPad(2, $"속도 +1 ({Trains.Speed:0} → {Trains.Speed + 1f:0})", Config.SpeedPrices[bought], () =>
            {
                Trains.Configure(Trains.Owned, Trains.Cars, Trains.Speed + 1f);
                NextSpeed(bought + 1);
            });
        }
    }
}

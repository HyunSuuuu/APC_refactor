using APC.Site;
using R3;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 새 물류센터 (N7, GDD 7.8): 놓으면 바로 열리고 정차 지점 2개를 준다. 기찻길은 그리고, 기차는 상점에서 산 수만큼 달린다. 발판 · 강화 없음.
    /// 그 밖의 전체 맵 (GDD 13.1): 발판에 돈을 내면 기본 레일 · 역 3곳 · 기차 1대가 생기고,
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
        [Inject] Site.CenterArranger center; // 새 물류센터에만

        bool InCenter => true;
        protected override bool OpensFree => true;

        protected override string Title => "기차 열기";
        protected override int Price => Config.TrainUnlockPrice;
        protected override string OpenedMessage => "기차역이 열렸어요.";

        /// <summary>강화 단계 = 1 + 산 기차 · 짐칸 · 끼운 부품 수.</summary>
        public int Level => trains.Owned + trains.Cars - Config.TrainCars + UnityEngine.Mathf.RoundToInt((trains.Speed - Config.TrainSpeed) / Config.TrainSpeedStep);

        /// <summary>기본 레일 자리에 이미 무엇이 놓였으면 역은 보관함으로 주고 바로 그리게 한다.</summary>
        protected override void Opened()
        {
            inventory.Changed.Subscribe(_ => MatchBought()).AddTo(this);
            MatchBought();
            center.GiveStations();
        }

        /// <summary>기차 수 = 상점에서 산 수.</summary>
        void MatchBought()
        {
            var bought = inventory.CountAll(CenterMap.TrainCar);
            if (bought != trains.Owned) trains.Configure(bought, Config.TrainCars, Config.TrainSpeed);
        }

        protected override void Maxed()
        {
            center.LayRail();
            center.FillTrains();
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

        void NextSpeed(int bought)
        {
            return; // 새 물류센터는 기차 부품 강화가 없다 (GDD 7.8)
        }
    }
}

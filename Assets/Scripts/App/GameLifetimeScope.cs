using APC.Core;
using APC.Data;
using VContainer;
using VContainer.Unity;

namespace APC.App
{
    /// <summary>
    /// `NewGame` 씬 컨테이너 (R2-1 · R14). 부모 = `ProjectLifetimeScope`(루트). 상태 서비스(R2-2)는 여기서 만들고, 씬 서비스(R2-3)는 이 씬에 놓인 것을 찾아 등록한다.
    /// 미니맵 · 건물 원형 메뉴는 씬에 놓아 둔다 (`HudTop`).
    /// </summary>
    public sealed class GameLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            Scene<Site.FullMap>(builder);
            Scene<Site.CannonShow>(builder);
            Scene<Rail.RailTrack>(builder);
            Scene<Rail.TrainService>(builder);
            // 함수 등록: 생성자로 받으면 VContainer 순환 검사가 Warehouse.rail(→ RailNetwork)과 고리로 본다 (앞서 Game 씬을 돌아 형 분석이 캐시된 뒤에만 드러남)
            builder.Register(r => new Rail.RailNetwork(r.Resolve<Core.Registry<Rail.RailStation>>(), r.Resolve<Core.Registry<Logistics.LandmarkSorter>>(),
                r.Resolve<Core.Registry<Interaction.Interactor>>(), r.Resolve<Logistics.Warehouse>(), r.Resolve<Rail.TrainService>(), r.Resolve<Site.FullMap>()), Lifetime.Scoped);
            // 성 맵 (R15, 분류기 부품 = CastleWorks · StaffZones · 배치 = CenterArranger) — 같은 까닭으로 함수 등록. 성이 아닌 전체 맵에서는 상태만 있고 쓰이지 않는다
            builder.Register(r => new Site.CastleWorks(r.Resolve<Site.FullMap>(), r.Resolve<Core.Registry<Logistics.LandmarkSorter>>(), r.Resolve<Core.Wallet>()), Lifetime.Scoped);
            builder.Register(r => new Staff.StaffZones(r.Resolve<Site.FullMap>(), r.Resolve<Rail.RailTrack>(), r.Resolve<Rail.RailNetwork>(), r.Resolve<Rail.TrainService>(),
                r.Resolve<Core.Registry<Logistics.LandmarkSorter>>(), r.Resolve<Core.Registry<Rail.RailStation>>()), Lifetime.Scoped);
            builder.Register(r => new Site.CenterArranger(r.Resolve<Site.SiteGrid>(), r.Resolve<Data.GameDatabase>(), r.Resolve<Site.ObjectInventory>(), r.Resolve<Site.FullMap>(),
                r.Resolve<Core.Registry<Site.PlacedObject>>(), r.Resolve<Site.IObjectPlacing>(), r.Resolve<Rail.RailTrack>(), r.Resolve<Site.CannonShow>(),
                r.Resolve<Core.Registry<Staff.StaffWorker>>(), r.Resolve<Characters.PlayerMover>(), r.Resolve<Core.Toasts>()), Lifetime.Scoped);
            // 새 물류센터의 확인창 · 공용 알림창 (N1-1) — 시안 씬은 null
            builder.Register(r => new UI.CenterDialogs(r.Resolve<UI.DialogUI>(), r.Resolve<Core.GameManager>(), r.Resolve<Core.Ticker>()), Lifetime.Scoped);
            builder.Register<Core.INotices>(r => r.Resolve<UI.CenterDialogs>(), Lifetime.Scoped);
            builder.Register(r => new Site.CenterShop(r.Resolve<Data.GameDatabase>(), r.Resolve<Site.SiteExpansion>(), r.Resolve<Core.Registry<Site.PlacedObject>>()), Lifetime.Scoped);
            builder.Register(r => Logistics.DroppedCash.Create(r), Lifetime.Scoped); // 떨어진 돈 (N2-2)
            builder.Register(r => Staff.TrainingDesk.Create(r), Lifetime.Scoped); // 교육 (N6)
            Scene<UI.StartScreen>(builder);
            Scene<Site.FullMapStart>(builder);
            Scene<UI.ObjectBuyPage>(builder);
            Scene<UI.RailPlacer>(builder);
            builder.Register<Rail.IRailDrawing>(r => r.Resolve<UI.RailPlacer>(), Lifetime.Scoped);
            builder.RegisterBuildCallback(resolver =>
            {
                Site.LockedArea.Create(resolver); // 잠긴 구역 (N2-3)
                UI.ShopNews.Attach(resolver);
                if (resolver.Resolve<UI.StartScreen>() is { } start && resolver.Resolve<Data.GameDatabase>().Center.StartScreen) start.gameObject.SetActive(true);
            });
            // 씬 설정: 이 씬 GameManager의 GameDatabase가 루트 기본값을 덮는다 (R14: 전체 맵 · 캡슐 · 타이쿤 씬은 자기 설정 — 원본은 늘 GameManager.Database를 읽음)
            if (Find<GameManager>() is { Database: { } sceneDatabase }) builder.RegisterInstance(sceneDatabase);
            // 상태 서비스 (R2-2): 컨테이너가 만들고 씬이 닫힐 때 Dispose한다. 설정은 루트의 GameDatabase에서
            builder.Register(r => new Wallet(r.Resolve<GameDatabase>().Economy.StartingCash), Lifetime.Scoped);
            builder.Register(r => new LevelProgress(r.Resolve<GameDatabase>().Site, r.Resolve<APC.Rules.IMetrics>(), () =>
            {
                var parts = r.Resolve<Economy.PartService>(); // 씬 서비스라 부를 때 꺼냄 (없는 씬 = null)
                return parts != null ? parts.Day : 0;
            }, FullMapConfig.Level), Lifetime.Scoped); // 전체 맵은 땅 단계와 따로 최대 레벨
            builder.Register(r => r.Resolve<GameDatabase>().Objects is { } catalog ? new Site.ObjectInventory(catalog, r.Resolve<Wallet>(), r.Resolve<LevelProgress>(), r.Resolve<Registry<Site.PlacedObject>>(), DockCap(r), r.Resolve<GameDatabase>().Center is { } center ? center.SellRate : 0f, r.Resolve<Site.CenterShop>()) : null, Lifetime.Scoped);
            builder.Register(r => new PlayerUpgrades(r.Resolve<GameDatabase>().Player, r.Resolve<GameDatabase>().Logistics, r.Resolve<Wallet>(), r.Resolve<LevelProgress>(), r.Resolve<Registry<Logistics.InboundBay>>(), r.Resolve<Registry<Logistics.OutboundBay>>(),
                r.Resolve<GameDatabase>().Center != null ? () => r.Resolve<Site.SiteExpansion>().Stage.CurrentValue : null), Lifetime.Scoped); // 트럭 단계 = 센터 레벨 (N2-6) — 부를 때 꺼냄
            builder.Register(typeof(Registry<>), Lifetime.Scoped); // 켜진 기능 목록 (R3-1) — 형마다 하나, 씬과 함께 사라짐
            builder.Register<Staff.ForkliftYards>(Lifetime.Scoped);
            builder.Register(r => new Staff.RestTrashCarry(r), Lifetime.Scoped); // 휴게 쓰레기 줍기 · 풀 (옛 RestTrash 정적)
            builder.Register<Logistics.BrokenStorages>(Lifetime.Scoped); // 고장 목록 (옛 StorageRepair 정적)
            builder.Register<Visuals.LabelSpread>(Lifetime.Scoped); // 글자 밀어내기 (옛 Billboard 정적)
            builder.Register<TutorialProgress>(Lifetime.Scoped); // 끝낸 열림 안내 · 안내 중 (R5-2: 옛 UI.TutorialGuide 정적)
            builder.Register<Site.SpaceOpenings>(Lifetime.Scoped); // 잠긴 구역이 열림 → 알림창 (UI 문서 12)
            builder.Register<Staff.StaffTaps>(Lifetime.Scoped); // 알바 짧게 탭 → 정보 시트 (R5-2)
            builder.Register<Toasts>(Lifetime.Scoped); // Toast 줄 (R5-2: 옛 UI.ToastQueue 정적) — 화면은 아래 빌드 콜백에서 묶음
            builder.Register<UI.PlacementLabels>(Lifetime.Scoped); // 배치 화면 용량 글자 숨김 (옛 정적 클래스)
            builder.Register<Site.IPlacementSpace>(r => new Site.GridPlacementSpace(r.Resolve<Site.SiteGrid>(), r.Resolve<GameDatabase>(), r.Resolve<Registry<Site.PlacedObject>>(), r.Resolve<Registry<Logistics.ConveyorBelt>>()), Lifetime.Scoped); // 바닥 차지 질의 (R4-3)
            builder.Register(r => new Site.Areas(r.Resolve<Site.SiteGrid>(), r.Resolve<GameDatabase>()), Lifetime.Scoped); // 공간 찾기 (R4-1) — 바깥 코드는 SiteModule 대신 이것. 함수 등록 = SiteGrid → SiteExpansion → Areas 순환 검사를 피함
            builder.RegisterEntryPoint<Visuals.Billboards>().AsSelf(); // 월드 글자 · 머리 위 표시 카메라 보기 (R9-5)
            builder.RegisterEntryPoint<Vfx.VfxPool>().AsSelf(); // 한 번 터지는 파티클 풀 (R14, 원본 정적 VfxPool) — 매 프레임 Tick, 씬과 함께 Dispose
            builder.RegisterEntryPoint<Core.Ticker>().AsSelf(); // 게임 객체 Update · LateUpdate 목록 (R9-4) — 컴포넌트가 [Inject]로 받아 드나든다
            builder.Register<Staff.StaffThinkBudget>(Lifetime.Scoped); // 알바 판단 예산 (R9-4, 옛 정적)
            builder.RegisterEntryPoint<Logistics.CargoRenderer>(); // 쌓인 상자 인스턴싱 그림 (R9-2) — LateTick마다
            builder.Register<Logistics.CarriedIndex>(Lifetime.Scoped); // R3-1 // 지게차 주차 자리 질의 (R3-1, 옛 ForkliftYard 정적 함수)
            Scene<GameManager>(builder);
            Scene<GameSave>(builder);

            // 씬 서비스 (R2-3): 이 씬에 놓인 것을 등록(꺼진 오브젝트 포함). 없는 씬(TycoonTest 등)은 null — 옛 `Instance == null`과 같게
            Scene<Site.SiteGrid>(builder);
            Scene<Site.SiteExpansion>(builder);
            Scene<Logistics.InboundQueue>(builder);
            Scene<Logistics.CargoPool>(builder);
            Scene<Logistics.Warehouse>(builder);
            Scene<Orders.OrderService>(builder);
            Scene<Contracts.ContractService>(builder);
            Scene<Staff.StaffService>(builder);
            Scene<Economy.PartService>(builder);
            Scene<Cameras.CameraRig>(builder);
            Scene<UI.TutorialGuide>(builder);
            Scene<UI.BeltPlacer>(builder);
            Scene<UI.ObjectPlacer>(builder);
            builder.Register<Site.IObjectPlacing>(r => r.Resolve<UI.ObjectPlacer>(), Lifetime.Scoped); // 게임 층 → 배치 화면 (R14: 기차역 랜드마크가 역을 놓음)
            Scene<Visuals.CashFlyEffect>(builder);
            Scene<UI.ContractPopup>(builder);
            builder.Register<Contracts.IDeskScreen>(r => r.Resolve<UI.ContractPopup>(), Lifetime.Scoped); // 컴퓨터 → 책상 화면 (R5-2)
            Scene<UI.SettingsPopup>(builder);
            var dialog = Find<UI.DialogUI>();
            builder.Register(_ => dialog != null ? dialog : UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<UI.DialogUI>("DialogUI")), Lifetime.Scoped); // 공용 확인창 · 알림창 — NewGame만 씬에 놓여 있다
            Scene<UI.BossRoomView>(builder);
            Scene<UI.ToastQueue>(builder);
            Scene<UI.SettlementPopup>(builder);
            Scene<Site.StartSequence>(builder);
            // R2-5 Find 제거: 각자 FindFirstObjectByType으로 찾던 씬 하나짜리
            Scene<Characters.PlayerMover>(builder);
            Scene<UI.LevelUpBanner>(builder);
            Scene<Site.SiteWalls>(builder);
            Scene<Visuals.DayLighting>(builder); // 씬에 따로 두면 그쪽 값 — 없으면 PartService가 붙인다
            // 오프라인 수익 (R2-5): 세이브를 쓰는 씬에만 만들어 등록, 아니면 null — NewGame은 저장이 없어 꺼져 있다 (GDD 15.1)
            if (Offline.OfflineRewardService.Enabled && Find<GameSave>() is { Saves: true })
            {
                var offline = Offline.OfflineRewardService.CreateFor(gameObject.scene);
                builder.Register(_ => offline, Lifetime.Scoped);
            }
            else builder.Register<Offline.OfflineRewardService>(_ => null, Lifetime.Scoped);

            // R2-4: 씬의 모든 오브젝트에 한 번 주입(등록은 RegisterInstance라 따로 주입 안 함) + 런타임 생성 통로(Spawn)
            builder.RegisterBuildCallback(resolver =>
            {
                Spawn.Bind(resolver);
                UI.ToastQueue.Attach(resolver.Resolve<Toasts>(), resolver.Resolve<UI.ToastQueue>());
                UI.StaffInfoSheet.Attach(resolver.Resolve<Staff.StaffTaps>());
                foreach (var root in gameObject.scene.GetRootGameObjects()) resolver.InjectGameObject(root);
            });
        }

        /// <summary>전체 맵: 상하차 최대 수 = 땅 단계 표 (부지 확장이 없는 씬은 레벨 표). 다른 씬은 null.</summary>
        static System.Func<WallMount, int?> DockCap(IObjectResolver r)
        {
            var fullMap = r.Resolve<Site.FullMap>();
            return mount => r.Resolve<Site.SiteExpansion>() is { } expansion ? fullMap.Config.DockCap(mount, expansion.Stage.CurrentValue) : null;
        }

        /// <summary>이 씬에서 T를 찾아 등록, 없으면 null로 등록 (VContainer에는 선택 주입이 없어서).</summary>
        void Scene<T>(IContainerBuilder builder) where T : UnityEngine.Component
        {
            var found = Find<T>();
            builder.Register<T>(_ => found, Lifetime.Scoped); // 함수 등록: 서로 [Inject] 필드로 가리켜도 순환 검사에 안 걸림 (주입은 빌드 콜백이 따로)
        }

        T Find<T>() where T : UnityEngine.Component
        {
            foreach (var found in FindObjectsByType<T>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None))
                if (found.gameObject.scene == gameObject.scene) return found;
            return null;
        }

        protected override void OnDestroy()
        {
            Spawn.Unbind(Container);
            base.OnDestroy();
        }
    }
}

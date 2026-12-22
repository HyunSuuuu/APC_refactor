namespace APC.Data
{
    // 튜토리얼 · 열림 안내 표(`TutorialStep.csv` · `TutorialGuide.csv`, R7)의 종류. 코드는 종류만 알고, 단계 순서 · 글 · 묶음은 표가 정한다.
    // 이름을 바꾸면 CSV 칸도 같이 고친다 (가져올 때 모르는 이름 = 오류).

    /// <summary>화살표 · 강조가 가리킬 것. 인자(`targetArg`)가 필요한 것은 주석에.</summary>
    public enum TutorialTarget
    {
        None,
        Glow,            // 이 단계 자리(`spot`)의 반짝이는 칸
        NewCell,         // 사장실에서 가까운 새 빈 칸을 반짝이고 그 칸 — 단계가 끝나면 끔
        Desk,            // 그 컴퓨터 (인자 = Hr · Office · Boss · Phone)
        DeskIdle,        // 배치 화면 · 팝업이 없을 때만 그 컴퓨터
        DeskNotPlacing,  // 배치 화면이 없을 때만 그 컴퓨터
        BuyPlace,        // 보관함에 있으면 모형 탁자 [배치], 없으면 사는 탭 (인자 = 오브젝트|사는 탭) — 탭 잠금도 따라 바꿈
        PalletZone,
        ShelfWithItem,
        TruckLoadZone,
        Pad,
        FullRestArea,
        RestTrash,
        TrashBin,
        UpgradedShelf,
        NewestWorker,
        RestSeat,
        PalletStorage,
        ScanStorage,
        SortedAny,
        RegionShelf,     // 안내 지역 색 선반
        FirstBelt,
        OutboundBay,
        ForkliftYard,
        LastInboundBay,  // 하차 줄이 2개 이상일 때 마지막
    }

    /// <summary>단계가 끝나는 조건. 인자(`doneArg`)가 필요한 것은 주석에.</summary>
    public enum TutorialDone
    {
        Tap,
        PopupOpen,
        WalkSpot,          // 이 단계 자리(0.5m 넓힘)에 서거나 팝업을 염
        PlacedCount,       // 배치 화면을 닫았고 그 오브젝트가 N개 이상 (인자 = 오브젝트|N)
        RegionShelfPlaced, // 배치 화면을 닫았고 안내 지역 색 선반이 있음
        UnloadTruck,
        LoadTruck,
        HangUp,            // 팝업 · 배치 화면이 닫힘 → 첫 하차 트럭을 연다
        PalletHasBox,
        Carrying,
        Shelved,
        CollectBoxes,      // 선반 + 상차 트럭 ≥ 튜토리얼 상자 수
        TakeOut,
        Loaded,
        Shipped,
        PadPaid,           // 단계 시작 뒤 저금통에 돈이 더 들어감
        DeskOpen,          // 그 컴퓨터가 열림 (인자 = 컴퓨터)
        TrashPicked,
        TrashDropped,
        ShelfUpgraded,
        BossUpgraded,
        Hired,             // 단계 시작 뒤 알바가 늘어남
        Assigned,          // 단계 시작 뒤 배치가 늘어남
        PopupClosed,       // 팝업 · 배치 화면이 닫힘
        ScanFed,
        Sorted,
        RegionShelfFilled,
        BeltBuilt,
        BeltCarrying,
        LoadStage,         // 상차 트럭 단계 ≥ N (인자 = N)
        ForkliftKey,
        RestSeatUpgraded,
    }

    /// <summary>열림 안내의 저장 키 (다시 열리는 안내).</summary>
    public enum TutorialKey
    {
        Fixed,    // 행 키 그대로
        PadStage, // 저금통이 있으면 `안내@장`
        Stage,    // 2장부터 `안내@장`
        Level,    // `안내@레벨`
    }
}

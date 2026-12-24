namespace APC.Data
{
    /// <summary>열림 안내 조건 글자 `종류:인자:인자` 읽기 (표 검사 · 실행 공용).</summary>
    public static class TutorialConditions
    {
        public static bool TryParse(string token, out TutorialCondition kind, out string[] args)
        {
            var parts = (token ?? "").Trim().Split(':');
            args = parts.Length > 1 ? parts[1..] : System.Array.Empty<string>();
            return System.Enum.TryParse(parts[0], true, out kind) && System.Enum.IsDefined(typeof(TutorialCondition), kind);
        }
    }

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
        TruckPickupZone, // 하차 트럭 뒷문 앞 (M58: 트럭에서 직접 꺼냄)
        PalletOrTruck,   // 하차 팔레트에 상자가 있으면 팔레트, 비었으면 트럭 앞 (M58)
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
        TruckDocked,       // 하차 트럭이 닿음 (M58)
        TakenFromTruck,    // 트럭에서 꺼내 듦 · 이미 팔레트에 있음 (M58)
        DroppedOnPallet,   // 팔레트에 상자가 있고 빈손 (M58)
        PickedFromPallet,  // 팔레트에서 미분류 상자를 듦 · 이미 선반에 넣음 (M58)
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

    /// <summary>열림 안내의 열림 · 가짐 조건 (`TutorialGuide.csv`, `종류:인자`). 인자가 필요한 것은 주석에.</summary>
    public enum TutorialCondition
    {
        ExpandReady,       // 넓히기 조건(번 돈)이 됨
        PadPaid,           // 저금통에 넣기 시작함
        StageAtLeast,      // 장 ≥ N
        StageSeen,         // 지금 장 ≤ 열림 안내를 시작할 때의 장
        StartStageAtLeast, // 열림 안내를 시작할 때의 장 ≥ N
        Expanded,          // E11@N을 끝냈거나 시작할 때 장 ≥ N
        LevelAtLeast,      // 레벨 ≥ N
        LevelSeen,         // 지금 레벨 ≤ 열림 안내를 시작할 때의 레벨
        Done,              // 그 안내 키를 끝냄 (인자 = 키)
        CashAtLeast,       // 돈 ≥ N
        CashShelfUpgrade,
        CashBossUpgrade,
        CashHire,          // 돈 ≥ 고용금 (인자 = 능력치 합)
        CashRestUpgrade,
        CashRegion,        // 돈 ≥ 그 지역 상차 + 선반 값
        CashTruckStep,     // 돈 ≥ 트럭 k단계 값 (인자 = k, 0부터)
        CashDecor,         // 돈 ≥ 지금 레벨 가장 싼 꾸미기
        CanGet,            // 보관함에 있거나 살 돈 (인자 = 오브젝트)
        ObjectLevel,       // 레벨 ≥ 그 오브젝트 열림 레벨 (인자 = 오브젝트)
        Placed,            // 놓인 수 ≥ n (인자 = 오브젝트[:n])
        RegionLevel,       // 레벨 ≥ 지역 열림 레벨
        LoadLevel,         // 레벨 ≥ 지역 색 상차 열림 레벨
        RegionLoadLevel,   // 레벨 ≥ 둘 중 큰 것
        RegionReady,       // 지역 색 상차 + 선반이 있음
        BeltLevel,
        TruckStepLevel,    // 레벨 ≥ 트럭 k단계 열림 레벨 (인자 = k)
        HasShelf,
        ShelfUpgraded,
        BossUpgraded,
        HasWorker,
        HasRestSeat,
        RestSeatUpgraded,
        RestTrashFull,
        HasBelt,
        HasLoadTruck,
        LoadStageIs,       // 상차 트럭 단계 = N
        LoadStageAtLeast,  // 상차 트럭 단계 ≥ N
        DecorPlaced,
        HasForklift,
        HasGains,          // 이 레벨에 늘어난 것이 있음 (E22)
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

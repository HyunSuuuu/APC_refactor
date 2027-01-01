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
    // 이름을 바꾸면 CSV 칸도 같이 고친다 (가져올 때 모르는 이름 = 오류). 새 종류는 여기에 한 줄, `TutorialGuide.Steps.cs` · `TutorialGuide.Unlock.cs`에 한 줄.

    /// <summary>화살표 · 강조가 가리킬 것.</summary>
    public enum TutorialTarget
    {
        None,
        Glow,            // 이 단계 자리(`spot`)의 반짝이는 칸
        PalletZone,
        TruckPickupZone, // 하차 트럭 뒷문 앞 (M58: 트럭에서 직접 꺼냄)
        PalletOrTruck,   // 하차 팔레트에 상자가 있으면 팔레트, 비었으면 트럭 앞 (M58)
        ShelfWithItem,
        TruckLoadZone,
        UpgradedShelf,
        NewestWorker,
        PalletStorage,
        ScanStorage,     // 분류기 투입구
        SortedAny,
        RegionShelf,     // 안내 지역 색 선반
        OutboundBay,
        LastInboundBay,  // 하차 게이트가 2개 이상일 때 마지막
    }

    /// <summary>단계가 끝나는 조건. 인자(`doneArg`)가 필요한 것은 주석에.</summary>
    public enum TutorialDone
    {
        Tap,
        PopupOpen,         // 아무 창이나 열림
        PopupClosed,       // 창 · 배치 화면이 닫힘
        WalkSpot,          // 이 단계 자리(0.5m 넓힘)에 섬
        PlacedCount,       // 배치 화면을 닫았고 그 오브젝트가 N개 이상 (인자 = 오브젝트|N)
        RegionShelfPlaced, // 배치 화면을 닫았고 안내 지역 색 선반이 있음
        RegionShelfFilled,
        PalletHasBox,
        TruckDocked,       // 하차 트럭이 닿음 (M58)
        TakenFromTruck,    // 트럭에서 꺼내 듦 · 이미 팔레트에 있음 (M58)
        DroppedOnPallet,   // 팔레트에 상자가 있고 빈손 (M58)
        PickedFromPallet,  // 팔레트에서 미분류 상자를 듦 · 이미 선반에 넣음 (M58)
        Carrying,
        Shelved,
        CollectBoxes,      // 선반 + 상차 트럭 ≥ 첫 주문 상자 수
        TakeOut,
        Loaded,
        Shipped,
        ShelfUpgraded,
        BossUpgraded,
        Hired,             // 단계 시작 뒤 알바가 늘어남
        Assigned,          // 단계 시작 뒤 배치가 늘어남
        ScanFed,
        Sorted,
        LoadStage,         // 상차 트럭 단계 ≥ N (인자 = N)
    }

    /// <summary>열림 안내의 열림 · 가짐 조건 (`TutorialGuide.csv`, `종류:인자`). 인자가 필요한 것은 주석에.</summary>
    public enum TutorialCondition
    {
        StageAtLeast,      // 센터 레벨 ≥ N
        StageSeen,         // 지금 센터 레벨 ≤ 열림 안내를 시작할 때의 레벨
        StartStageAtLeast, // 열림 안내를 시작할 때의 센터 레벨 ≥ N
        Done,              // 그 안내 키를 끝냄 (인자 = 키)
        CashAtLeast,       // 돈 ≥ N
        CashShelfUpgrade,
        CashBossUpgrade,
        CashHire,          // 돈 ≥ 고용금 (인자 = 능력치 합)
        CashRegion,        // 돈 ≥ 그 지역 상차 게이트 + 선반 값
        CashTruckStep,     // 돈 ≥ 트럭 k단계 값 (인자 = k, 0부터)
        CashDecor,         // 돈 ≥ 가장 싼 꾸미기
        CanGet,            // 보관함에 있거나 살 돈 (인자 = 오브젝트)
        Placed,            // 놓인 수 ≥ n (인자 = 오브젝트[:n])
        RegionReady,       // 지역 색 상차 게이트 + 선반이 있음
        HasShelf,
        ShelfUpgraded,
        BossUpgraded,
        HasWorker,
        LoadStageIs,       // 상차 트럭 단계 = N
        LoadStageAtLeast,  // 상차 트럭 단계 ≥ N
        DecorPlaced,
    }

    /// <summary>열림 안내의 저장 키 (다시 열리는 안내).</summary>
    public enum TutorialKey
    {
        Fixed, // 행 키 그대로
        Stage, // 2장부터 `안내@장`
    }
}

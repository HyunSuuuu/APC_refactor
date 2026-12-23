# 전체 맵 프로토타입 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task (사용자 선택 2026-12-21: 이 대화에서 직접, 마지막에 전체 검토 한 번). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `NewGame` 씬에서 6 × 6 → 10 × 10 맵, 자동 분류 물류, 알바 70명, 순환 기차, 냉동 · 온실까지 플레이해 게임성을 확인한다.

**Architecture:** 지금 물류 · 알바 · 배치 코드를 그대로 쓰고, 씬에 `FullMap`이 있을 때만 새 규칙이 켜진다(지금 `CapsuleMap.Instance`와 같은 방식). 기차만 새로 만든다. 상자의 `Origin`이 이미 '다음에 갈 곳'을 뜻하므로 기차도 이 값으로 내릴 역을 정한다.

**Tech Stack:** Unity 6000.3.26f1 · URP 17.3.0 · DOTween Pro · R3 · UnityMCP

**Spec:** `Assets/Document/Full_설계.md` (규칙은 `Assets/Document/Full.md`)

## Global Constraints

- 브랜치 `TA`, 씬 `Assets/Scenes/NewGame.unity`. `Game.unity`와 그 데이터 · 프리팹 · 재질은 고치지 않는다. 새 데이터는 `Assets/Data/Full/`, 새 프리팹은 `Assets/Prefabs/Full/`.
- 공용 스크립트의 새 동작은 모두 `FullMap.Instance != null`일 때만. 없으면 지금과 똑같다.
- 새 프리팹은 루트 = 기능, 자식 `Art` = 모습. 스크립트는 `Art` 아래를 이름으로 찾지 않는다. 바닥 가운데 원점, +Z 앞, 1 단위 = 1m.
- 크기(m, 가로 × 깊이 × 높이): 메인 12 × 12 × 8 · 서브 8 × 8 × 6 · 역 4 × 2 × 1 · 기관차 1.6 × 3 × 2 · 짐칸 1.6 × 2.4 × 1 · 레일 폭 1.6, 직선 1, 곡선 반지름 3.
- 세이브는 이번에 만들지 않는다. `NewGame`의 `GameSave`는 지금처럼 `loadOnStart` · `writeSave` 둘 다 끔(켤 때마다 새 게임, `Game` 세이브를 덮지 않음).
- 자주 도는 코드에서 GC 할당을 만들지 않는다(TechStack 5.4). 연출은 무료 DOTween API.
- 테스트 프레임워크가 없으므로 점검은 `LabelSpreadSelfTest`처럼 에디터 메뉴 `APC/Test/…`로 만들고, 성공은 `통과`, 실패는 `Debug.LogError`로 남긴다.
- **성능 기준** `임시`: 기기 30fps(33ms). 에디터에서는 Play 중 `QualitySettings.renderPipeline = Mobile_RPAsset`로 바꾸고 `OptimizationProbe`로 잰다(PC 에셋은 SSAO 등으로 GPU가 약 3배). 자리 = 따라가기 · 최대 줌아웃 두 곳.
- **작업마다 Batches · SetPass · 정점 · 메인 평균 / 최대 ms를 앞 작업과 비교**해 `CheckList.md`에 적는다. 한 작업에서 Batches나 평균 ms가 20% 넘게 늘면 원인을 찾고 넘어간다.
- 새로 만드는 것은 처음부터: 공유 재질만(`sharedMaterial`), 움직이지 않는 조각은 재질별로 메시 합치기, 생겼다 없어지는 것은 풀, 새 `multi_compile` 키워드 없음.
- 작업마다 마지막에: 콘솔 에러 0 · `Game` 씬도 Play해 에러 0 · `CheckList.md` 갱신 · 커밋(끝에 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).

## Review Focus

- 기차에 상자가 실린 채 레일을 다시 그리거나 역을 치움 → 상자가 사라지거나 늘지 않는다 (작업 7)
- 역에서 집은 상자를 같은 역에 다시 넣어 끝없이 돎 → 기차에서 내린 상자는 역이 다시 받지 않는다 (작업 7)
- 한 색 적재함만 가득 참 → 다른 색은 계속 흐르고, 분류기 입구가 막힌 이유가 보인다 (작업 2)
- 상 · 하차가 있는 채 땅이 넓어짐 → 새 끝으로 옮겨지고, 정차한 트럭의 상자도 남는다 (작업 5)
- 랜드마크를 옮기는데 안에 상자가 있음 → 상자가 함께 옮겨진다 (작업 2)

---

### Task 1: 6 × 6 맵과 `FullMap` 스위치

**Files:**
- Create: `Assets/Scripts/Site/FullMap.cs`, `Assets/Scripts/Data/FullMapConfig.cs`, `Assets/Scripts/Editor/FullMapSelfTest.cs`, `Assets/Scripts/Editor/FullMapBuilder.cs`
- Create(에셋): `Assets/Data/Full/` — `FullMapConfig` · `SiteLayout_Full` · `ObjectCatalog_Full` · `LogisticsConfig_Full` · `GoldenTruckConfig_Full` · `GameDatabase_Full`
- Modify: `Scripts/Data/ObjectCatalog.cs`(`WallMount`), `Scripts/UI/ObjectPlacer.Edit.cs:221-222, 629-631, 730-790`, `Scripts/Site/ObjectInventory.cs:72`, `Scripts/Site/SiteBackground.cs`, 씬 `NewGame`

**Interfaces:**
- Produces: `FullMap.Instance`, `FullMap.Config : FullMapConfig` / `enum WallMount { None, Left, Right, North, South }`(뒤에 추가) / `static int FullMapConfig.StageOfCell(int row, int column)` / `int FullMapConfig.DockCap(WallMount mount, int stage)`

- [ ] **1. 점검 메뉴 `APC/Test/전체 맵 자가 점검`을 먼저 쓴다**
```csharp
Check(FullMapConfig.StageOfCell(3, 3) == 1 && FullMapConfig.StageOfCell(8, 8) == 1);
Check(FullMapConfig.StageOfCell(2, 5) == 2 && FullMapConfig.StageOfCell(9, 9) == 2);
Check(FullMapConfig.StageOfCell(1, 1) == 3 && FullMapConfig.StageOfCell(10, 6) == 3);
Check(config.DockCap(WallMount.North, 1) == 2 && config.DockCap(WallMount.North, 3) == 6);
Check(config.DockCap(WallMount.South, 1) == 4 && config.DockCap(WallMount.South, 2) == 6 && config.DockCap(WallMount.South, 3) == 8);
```
- [ ] **2. 실행해 실패(컴파일 에러)를 확인한다**
- [ ] **3. `FullMapConfig` · `FullMap`을 만든다.** 상한 배열은 하차 `{2, 4, 6}`, 상차 `{4, 6, 8}`
- [ ] **4. `FullMapBuilder`(메뉴 `APC/Full/데이터 만들기`)로 데이터를 만든다.** 부지 = `Module_Empty` 100칸, `stage = StageOfCell`, 단계 크기 6 · 8 · 10, `cellSize` 12, `BossRoom`은 (5, 4). 카탈로그 = 원본 복사 후 `Unload` → `North`, `Load*` → `South`, 모두 `unlockLevel` 1, 지게차 · 분류 작업대 줄 삭제. `shelfOverfillRatio` 1, 황금 트럭 확률 0
- [ ] **5. 벽 배치에 북 · 남을 더한다.** `MountYaw`: 북 90 · 남 270(로컬 −x가 바깥). `OnWall` · `SnapToWall` · `FindWallSpot`은 지금 x축 기준이라 북 · 남이면 z축 기준으로 같은 계산을 한다. 안내 글자는 `북쪽` · `남쪽 바깥 벽에 붙여 놓으세요`
- [ ] **6. `ObjectInventory.MaxOf`**: `FullMap`이 있고 벽에 붙는 것이면 `DockCap(mount, 지금 단계)`. 상차 4색은 `limitGroup` `Load`로 합쳐 센다
- [ ] **7. `SiteBackground`의 도로 · 주차장이 북쪽 하차 · 남쪽 상차 바깥에 오게 한다**
- [ ] **8. `NewGame` 씬**: `CapsuleMap` · `Upper` · `ElevatorShaft` · `ElevatorCab` · `BallPool` · `Slides` · `Landmark` · `CapsuleFinalForm`을 빼고 `FullMap`을 넣는다. `GameManager` 데이터베이스 = `GameDatabase_Full`. 오프라인 보상 UI는 끈다
- [ ] **9. 점검 메뉴 `통과`. Play: 바닥 36칸, 하차는 북쪽 · 상차는 남쪽 벽에만 놓이고 3번째 하차는 `최대`로 막힘**
- [ ] **10. 성능 기준값을 잰다**: 새 맵 6 × 6, 알바 0명, 두 자리. 뒤 작업은 이 값과 비교한다
- [ ] **11. 커밋** `feat: 전체 맵 6 × 6 부지 · 북남 벽 배치`

### Task 2: 메인 랜드마크 자동 분류기

**Files:**
- Create: `Assets/Scripts/Logistics/LandmarkSorter.cs`, `Assets/Prefabs/Full/Landmark_Main.prefab`
- Modify: `Scripts/Logistics/TruckPickupZone.cs`, `Scripts/Logistics/InboundBay.cs`(`Storage` 없음 허용), `Scripts/Logistics/StorageOverflow.cs`, `Scripts/Editor/FullMapBuilder.cs`
- Create(에셋): `Assets/Prefabs/Full/UnloadDock_Full.prefab`(팔레트 없음, 몸체 6 × 6m)

**Interfaces:**
- Consumes: `FullMap.Instance`, 있는 `SharedStorage.SortOne()` · `CanScan` · `ScanAllowance()`
- Produces: `LandmarkSorter { SharedStorage Intake; float PerSecond; static IReadOnlyList<LandmarkSorter> All }`, 카탈로그 id `LandmarkMain`(`required`)

- [ ] **1. `TruckPickupZone`**: `FullMap`이면 꺼낸 상자를 `Origin = Unscanned`, `Home = null`로 주고, 꺼낼 수 있는 수는 팔레트 대신 `ScanAllowance()`로 정한다. 지금 '팔레트에서 집은 상자'와 같은 상태라 플레이어 · 하차 알바가 그대로 분류기에 놓는다
- [ ] **2. `LandmarkSorter`**: `Intake`(`StorageKind.Scan`)에 `CanScan`이면 1 / `PerSecond`초마다 `SortOne()`. 처음 초당 3 `임시`. 여러 개가 밀려도 한 프레임에 1개
- [ ] **3. `Landmark_Main` 프리팹**: 루트에 `PlacedObject` · `LandmarkSorter`, 입구 1곳(용량 120 `임시`), 색별 자리 4곳(`StorageKind.Sorted`, 각 60 `임시`). `Art`에 `PlayableClawMachine` 모습. 상자는 루트 아래라 옮길 때 함께 간다
- [ ] **4. 분류 전 상자 모습을 갈색으로 한다.** `LogisticsConfig_Full.UnsortedBoxModel` = `Cargo.prefab`의 상자 모델 + `Full/M_Box_Unsorted`
- [ ] **5. `StorageOverflow`**: `FullMap`이면 터짐 · 수리 없이 90%(`overflowWarnRatio`)부터 위에 `가득` 표시만. 분류기 입구는 막힌 색 이름도 보인다(예: `빨강 적재함 가득`)
- [ ] **6. Play(알바 0명)**: 상자 1개를 하차 → 분류기 → 적재함 → 상차로 옮겨 돈이 오름. 빨강 적재함만 채웠을 때 파랑이 계속 나옴. 상자 20개가 든 랜드마크를 옮긴 뒤에도 20개
- [ ] **7. 커밋** `feat: 메인 랜드마크 자동 분류`

### Task 3: 새 게임 시작 세트와 끄는 시스템

**Files:**
- Create: `Assets/Scripts/Site/FullMapStart.cs`
- Modify: `Scripts/Staff/StaffWorker.cs:150`, 씬 `NewGame`

**Interfaces:**
- Consumes: `ObjectPlacer.DebugPlaceAt(id, point, yaw)`, `StartSequence.ReleaseTutorial()`, `TutorialGuide.Stop()` · `SkipGuides()` (쓰는 법은 `CapsuleFinalForm`)
- Produces: 새 게임 배치. 뒤 작업은 여기에 랜드마크를 더한다

- [ ] **1. `FullMapStart`**: 튜토리얼 · 안내를 건너뛰고 레벨은 최대로(해금은 땅 단계와 돈으로만), 트럭을 시작시킨다. 메인을 맵 중앙(5 · 6행과 5 · 6열이 만나는 점)에, 하차 1 · 상차 2(빨강 · 파랑) · 적재함 빨 2 · 파 2를 놓는다. 시작 돈 ₩0 `임시`, 알바 0명
- [ ] **2. 스트레스 끔**: `AddStress`는 `FullMap`이면 바로 return
- [ ] **3. 강화는 지금 값 그대로 0단계에서 시작한다.** 분류기 속도 강화 3 → 5 → 8개/초를 작업 속도 강화에 잇는다 `임시`
- [ ] **4. Play 3분**: 튜토리얼 · 휴게 · 황금 트럭 · 오프라인 창이 안 나오고, 플레이어 혼자 상차 트럭 1대를 채워 돈을 받음
- [ ] **5. 커밋** `feat: 전체 맵 시작 세트`

### Task 4: 직무별 최대 알바

**Files:**
- Modify: `Scripts/Staff/StaffService.cs:136-190`, `Scripts/Data/FullMapConfig.cs`, `Scripts/Editor/FullMapSelfTest.cs`

**Interfaces:**
- Produces: `int FullMapConfig.StaffCap(StaffRole role, bool cold, bool green)` — 냉동 · 온실이 열렸는지에 따른 합계

- [ ] **1. 점검을 더한다**
```csharp
Check(config.StaffCap(StaffRole.Unload, false, false) == 10);
Check(config.StaffCap(StaffRole.Sort, false, false) == 10 && config.StaffCap(StaffRole.Pick, false, false) == 10);
Check(config.StaffCap(StaffRole.Scan, true, true) == 0);
Check(config.StaffCap(StaffRole.Sort, true, true) == 30 && config.StaffCap(StaffRole.Pick, true, true) == 30); // 메인 10 + 냉동 10 + 온실 10
```
- [ ] **2. 실패 확인 → `StaffCap` 구현 → `통과` 확인**
- [ ] **3. `SlotCount`가 `FullMap`이면 `StaffCap`을 준다.** `HireLimit`은 3교대 곱하기를 빼고 합계(처음 30, 모두 열면 70). 직무를 주면 세 파트 모두 그 직무가 된다. 일급은 지금대로
- [ ] **4. Play**: 하차 · 보관 · 상차 1명씩으로 플레이어 없이 상차 트럭 1대가 떠남. 31번째 고용은 막힘
- [ ] **5. 성능**: 디버그 메뉴 `Hire 100 mixed`(이미 있음)로 100명, 2분 뒤 평균 · 최대 ms를 `CheckList.md`에 적는다. `Animator`(뼈 계산) · 스킨 드로 몫도 따로 적는다. 평균 33ms를 넘으면 다음 작업 전에 사용자에게 알리고, 그 몫이 가장 크면 뼈 텍스처 방식(설계 10장 2번)을 따로 계획한다
- [ ] **6. 커밋** `feat: 직무별 최대 알바 수`

### Task 5: 타일 확장 랜드마크 · 사무실 옮기기

**Files:**
- Create: `Assets/Prefabs/Full/Landmark_Piggy.prefab`
- Modify: `Scripts/UI/ModulePanel.cs:521-578, 773`, `Scripts/Site/SiteExpansion.cs:166-213`, `Scripts/Site/FullMapStart.cs`, `Assets/Data/Full/SiteLayout_Full.asset`

**Interfaces:**
- Consumes: `SiteExpansion.MovePadToPiggy()`, `ObjectPlacer.FollowWalls`(확장 때 벽 오브젝트를 새 벽으로 옮김, 이미 있음)
- Produces: 카탈로그 id `LandmarkPiggy`(`required`)

- [ ] **1. `Landmark_Piggy`**: `PiggyBankView`를 가진 루트 + `Art`에 저금통. 구역 (3, 3) 가운데에서 시작하고 사무실 저금통은 뺀다
- [ ] **2. 확장 비용** ₩3,000 → ₩10,000 `임시`, 누적 금액 조건 0. `ShiftEdgeLots`는 `FullMap`이면 부르지 않는다(모듈용)
- [ ] **3. Play**: 돈을 채워 8 × 8 · 10 × 10이 사방으로 넓어짐. 정차한 하차 트럭에 상자가 있는 채 넓혀 상자 수가 그대로인지, 상 · 하차가 새 끝에 붙었는지, 하차 6 · 상차 8까지 놓이는지 확인. 줄 중간에 못 놓는 것은 보관함으로 가고 안내가 뜸
- [ ] **4. 사무실 옮기기**: 사무실은 1구역짜리 방이라 모형 탁자의 [배치] 지도에서 이미 구역 단위로 옮길 수 있다(`ModulePanel.CanMove` → `SiteGrid.ApplyArrangement`). 전체 맵에서도 되는지 확인하고, 랜드마크 · 상하차가 걸친 구역에는 못 놓게 막는다(`랜드마크가 있는 구역에는 놓을 수 없어요`). 빈 구역의 적재함 등은 사무실이 있던 구역으로 함께 옮겨지므로 [적용] 전 지도에 보이는지 확인한다
- [ ] **5. Play**: 사무실을 네 방향 끝 구역으로 옮기고 한 번 돌린다. 문이 막히지 않고, 컴퓨터 · 인사 책상이 열리고, 새로 고용한 알바가 옮긴 방에서 나온다. 랜드마크 구역은 막힌다
- [ ] **6. 커밋** `feat: 타일 확장 랜드마크 · 사무실 옮기기`

### Task 6: 레일 고리

**Files:**
- Create: `Assets/Scripts/Rail/RailLoop.cs`(계산만), `Assets/Scripts/Rail/RailTrack.cs`(모습 · 배치 막기), `Assets/Scripts/UI/RailPlacer.cs`(그리기 화면), `Assets/Scripts/Editor/RailSelfTest.cs`
- Create(에셋): `Assets/Prefabs/Full/Rail_Straight.prefab`, `Rail_Curve.prefab`
- Modify: `Scripts/UI/ObjectPlacer.Edit.cs`(레일 위 금지), `Scripts/Data/FullMapConfig.cs`(레일 모델 칸)

**Interfaces:**
- Produces:
```csharp
public sealed class RailLoop {
    public static bool TryBuild(IReadOnlyList<Vector2Int> corners, out RailLoop loop, out string why); // 1m 칸, 마지막 → 첫 모서리로 닫힘
    public float Length { get; }
    public void Sample(float distance, out Vector3 position, out Quaternion rotation); // distance는 Length로 나눈 나머지
    public float Nearest(Vector3 world);
}
public sealed class RailTrack : MonoBehaviour { public static RailTrack Instance; public RailLoop Loop; public event Action Changed; public bool Set(IReadOnlyList<Vector2Int> corners, out string why); }
```

- [ ] **1. 점검 메뉴 `APC/Test/레일 자가 점검`을 먼저 쓴다**
```csharp
// 20 × 10 사각 고리: 직선 60 − 모서리 4 × 6 + 곡선 4 × (π × 3 / 2)
Check(RailLoop.TryBuild(Rect(20, 10), out var loop, out _) && Mathf.Abs(loop.Length - (60f - 24f + 6f * Mathf.PI)) < 0.01f);
loop.Sample(0f, out var a, out _); loop.Sample(loop.Length, out var b, out _); Check((a - b).magnitude < 0.01f);
Check(!RailLoop.TryBuild(Rect(5, 10), out _, out _));      // 모서리 사이 6m보다 짧음
Check(!RailLoop.TryBuild(FigureEight(), out _, out _));    // 스스로 교차
Check(!RailLoop.TryBuild(new[] { V(0, 0), V(20, 0) }, out _, out _)); // 고리가 아님
```
- [ ] **2. 실패 확인 → `RailLoop` 구현 → `통과` 확인.** 모서리마다 반지름 3m 곡선, 이웃 모서리 사이는 6m 이상
- [ ] **3. `RailTrack`**: 고리를 따라 직선 · 곡선 조각을 놓는다(모델은 `FullMapConfig` 칸). 충돌체 없음, 길찾기에서 막지 않음. 조각은 저장할 때 재질별 메시 하나로 합친다(`ModuleFloor.Combine` 방식, 모델 Read/Write 켬). 사무실도 레일이 지나는 구역에는 못 놓는다(작업 5의 막기에 더함). 레일 폭 1.6m 위에는 오브젝트를 못 놓고, 오브젝트가 있는 곳에는 레일을 못 깐다
- [ ] **4. `RailPlacer`**: 칸을 끌어 그리고, 처음 자리로 돌아오면 이어진다. 안 이어지면 [저장]이 꺼지고 `why`가 보인다. 그리기 · 화면 이동 · 가장자리 따라가기는 `BeltPlacer`의 방식을 따른다. 저장 전에는 지금 레일이 그대로 남는다
- [ ] **5. Play**: 레일을 다시 그려 저장, 사람이 레일을 건넘
- [ ] **6. 커밋** `feat: 이어진 레일 그리기`

### Task 7: 역과 기차

**Files:**
- Create: `Assets/Scripts/Rail/RailStation.cs`, `Assets/Scripts/Rail/RailRouting.cs`(계산만), `Assets/Scripts/Rail/Train.cs`
- Create(에셋): `Assets/Prefabs/Full/Landmark_Train.prefab` · `RailStation.prefab` · `Train_Engine.prefab` · `Train_Car.prefab`
- Modify: `Scripts/Logistics/SharedStorage.cs`(`StorageKind` 끝에 `StationIn` · `StationOut`), `Scripts/Logistics/Cargo.cs`(`bool RodeTrain`), `Scripts/Logistics/Warehouse.cs`(`CountCarried`), `Scripts/Staff/StaffWorker.cs:944-985`, `Scripts/Editor/RailSelfTest.cs`

**Interfaces:**
- Consumes: `RailLoop`, `RailTrack.Changed`, `LandmarkSorter.All`
- Produces:
```csharp
public static class RailRouting { public static int Destination(int from, IReadOnlyList<Vector3> stations, IReadOnlyList<Vector3> targets); } // 목표와 가장 가까운 역. from이면 -1
public sealed class Train : MonoBehaviour { public static int CountOnTrains(ItemDefinition item, CargoOrigin origin); public static int UnsortedOnTrains { get; } }
```

- [ ] **1. 점검을 더한다**
```csharp
Vector3[] s = { new(0, 0, 30), new(0, 0, 0), new(0, 0, -30) };
Check(RailRouting.Destination(0, s, new[] { new Vector3(3, 0, 2) }) == 1);
Check(RailRouting.Destination(1, s, new[] { new Vector3(3, 0, 2) }) == -1); // 이미 가장 가까운 역
Check(RailRouting.Destination(0, s, System.Array.Empty<Vector3>()) == -1); // 받을 곳 없음
```
- [ ] **2. 실패 확인 → `RailRouting` 구현 → `통과` 확인**
- [ ] **3. 목적지 규칙**: `Unscanned` → 분류기, `Storage` → 그 색 빈 적재함, `Shelf` → 그 색 트럭이 있는 상차장. 목적지가 −1이면 역이 받지 않는다
- [ ] **4. `RailStation`**: 레일 옆 1m 안에만 놓임. 싣는 자리 · 내리는 자리 각 용량 40 `임시`. `RodeTrain` 상자는 싣는 자리가 받지 않는다. 적재함이나 트럭에 들어가면 `RodeTrain`을 지운다. 분류기에서 3m 안이면 내리는 자리의 `Unscanned`를 `Intake`로, 색별 자리의 상자를 싣는 자리로 자동으로 옮긴다
- [ ] **5. 알바**: 하차 · 보관 · 상차 알바가 자기 `Origin`의 상자를 역의 내리는 자리에서 집는다. 놓는 곳은 있는 '가장 가까운 존' 규칙 그대로라 가까운 역을 저절로 고른다
- [ ] **6. `Train`**: 기관차 + 짐칸 3칸 × 4개, 6m/s, 싣거나 내릴 것이 있을 때만 1초 정차. 기차끼리 차 길이 + 2m를 지킨다. 기차 4대의 이동은 한 `Update`에서 하고, 기관차 · 짐칸은 풀에서 꺼낸다. 물리 · Animator 없음. 실린 수를 `ScanAllowance` · `Warehouse.CountCarried`가 함께 센다(적재함이 넘치게 보내지 않도록)
- [ ] **7. `RailTrack.Changed` · 역 치움**: 실린 상자를 처음 실은 역의 싣는 자리로 돌려놓는다. 그 역이 없으면 가장 가까운 역, 역이 하나도 없으면 레일 변경 · 역 빼기를 막는다
- [ ] **8. Play용 메뉴 `APC/Test/기차 상자 수 점검`**: 트럭 도착 · 출발을 멈추고 상자 수를 센 뒤, 레일 바꾸기 10번 · 역 옮기기 5번을 하고 다시 세어 같으면 `통과`. 60초 안에 끝낸다
- [ ] **9. 기차역 랜드마크**: 구역 (3, 8). 처음엔 회색, ₩2,000 `임시`를 내면 기본 고리 · 역 3곳(북쪽 · 분류기 · 남쪽) · 기차 1대가 생긴다. 랜드마크에서 짐칸(최대 6) · 기차(최대 4) · 속도(최대 9m/s)를 산다
- [ ] **10. Play**: 하차 알바 5명으로 3분씩, 기차가 없을 때와 있을 때 분류기에 들어간 상자 수를 비교해 `CheckList.md`에 적는다. 늘지 않으면 짐칸 · 속도 값을 고쳐 다시 잰다
- [ ] **11. 커밋** `feat: 순환 기차와 역`

### Task 8: 냉동 · 온실 창고

**Files:**
- Create: `Assets/Prefabs/Full/Landmark_Cold.prefab`, `Landmark_Green.prefab`
- Modify: `Scripts/Logistics/Cargo.cs`, `Scripts/Logistics/SharedStorage.cs`, `Scripts/Logistics/LandmarkSorter.cs`, `Scripts/Orders/Order.cs:86-110`, `Scripts/Staff/StaffWorker.cs`, `Scripts/Rail/RailStation.cs`

**Interfaces:**
- Produces: `enum CargoBranch { Main, Cold, Green }`, `Cargo.Branch`, `Cargo.Premium`(창고를 거친 상자), `LandmarkSorter.Branch`, `StaffWorker.Branch`

- [ ] **1. 분류 전 상자의 `Branch`를 정한다.** 창고가 열렸을 때만 냉동 20% · 온실 20% `임시`. 갈색 상자에 파란 · 초록 띠로 보인다
- [ ] **2. 메인 분류기**는 냉동 · 온실 상자를 색으로 나누지 않고 그 창고용 자리(메인에 2곳 추가)로 보낸다. 창고 분류기는 자기 `Branch`만 받아 4색으로 나누고 `Premium`을 켠다. 상차 때 그 상자 값의 50%를 더 준다
- [ ] **3. 기차와 역**: `Unscanned`이면서 `Branch`가 냉동 · 온실이면 목적지 = 그 창고 분류기
- [ ] **4. 알바**: 보관 · 상차는 고용 순서대로 메인 10 → 냉동 10 → 온실 10을 채운다. 창고 알바는 창고에서 24m 안의 존만 맡는다. 메인 보관 알바는 창고용 자리의 상자도 창고나 역으로 옮긴다
- [ ] **5. 여는 값** 냉동 ₩6,000 · 온실 ₩12,000 `임시`. 기차 → 냉동 → 온실 순서로만 열린다. 자리는 (8, 3) · (8, 8)
- [ ] **6. Play**: 냉동 상자가 메인 → 창고 → 적재함 → 상차로 가고, 값이 1.5배. 온실이 닫혀 있을 때 온실 상자가 나오지 않음. 고용 상한 30 → 50 → 70
- [ ] **7. 커밋** `feat: 냉동 · 온실 창고`

### Task 9: 장난감 재질 4종

**Files:**
- Rename: `Assets/Shaders/Capsule/CapsuleMatte.shadergraph` → `Matte.shadergraph`(`.meta`와 함께, 메뉴 이름 `APC/Matte`)
- Modify: `Scripts/Visuals/WallCutout.cs:22`, `Scripts/Editor/ToyLookCompareBuilder.cs`
- Create: `Assets/Shaders/Toy/ToySurface.hlsl`, `Assets/Shaders/Toy/ToyMatte.shadergraph`, `Assets/Art/Materials/Toy/M_Toy_Wood` · `M_Toy_Lego` · `M_Toy_Clay` · `M_Toy_Sponge`

- [ ] **1. 이름 변경** 뒤 `Game` · `NewGame`에 분홍색 재질 0개, 벽 컷아웃 정상인지 확인한다. 재질은 GUID로 이어져 있어 `.meta`를 함께 옮기면 유지된다
- [ ] **2. `ToyMatte`**: `Matte`를 복사해 월드 좌표 무늬를 더한다. 나무 = 굵고 연한 나뭇결, 레고 = 넓고 부드러운 반사, 클레이 = 광택 없음 + 낮은 굴곡, 스펀지 = 고운 알갱이 + 퍼즐 이음매 홈. 진짜 재료처럼 잔무늬를 넣지 않는다. 텍스처 없이 셰이더 하나 · 재질 4개. 무늬 종류는 키워드가 아니라 재질 값으로 고른다
- [ ] **3. 적용**: 스펀지 = 바닥, 나무 = 적재함 · 레일, 레고 = 벽 · 울타리, 클레이 = 랜드마크. 모두 `Full/` 프리팹에만
- [ ] **4. `Assets/Document/image.png`와 나란히 놓은 화면을 사용자에게 보여 확인받는다**
- [ ] **5. 커밋** `feat: 장난감 재질 4종`

### Task 10: 최적화

**Files:**
- Create(에셋): `Assets/Settings/Mobile_Renderer_Light.asset`, `Assets/Settings/PC_Renderer_Light.asset`(지금 렌더러 복사, `SketchOutline` 피처만 뺌)
- Modify: `Assets/Settings/Mobile_RPAsset.asset` · `PC_RPAsset.asset`(렌더러 목록 끝에 추가, 기본은 그대로), `Scripts/Site/FullMap.cs`, `Assets/Document/Optimization.md`

- [ ] **1. 같은 화면에서 잰다**: 10 × 10 · 알바 70명과 100명 · 기차 4대, 따라가기와 최대 줌아웃. 시간을 멈춘 같은 프레임으로 비교한다
- [ ] **2. 손그림 외곽선 `SketchOutline`**: 화면 해상도 깊이를 요구해, Depth Texture를 꺼 둔 모바일에서도 깊이를 만들게 한다. 줌아웃(`CameraRig.ZoomedOut`)이나 저사양(`GraphicsTier.Low`)이면 카메라 렌더러를 `Light`로 바꾼다(`UniversalAdditionalCameraData.SetRenderer`). `FullMap`이 있을 때만. 끄기 전 · 후 GPU ms와 화면을 남긴다
- [ ] **3. 가장 큰 몫부터 하나씩 고친다.** 볼 곳: 화면 밖 구역의 적재함 · 상자, 색별 자리의 보이는 상자 수(`VisibleMax`), 상자 띠(냉동 · 온실) 드로, 줌아웃 때 글자, `ToyMatte` 픽셀 비용. 하나 고칠 때마다 다시 재고, 5% 미만이면 되돌린다
- [ ] **4. GC**: 기차 4대 · 알바 100명에서 새 코드의 프레임당 할당 0B
- [ ] **5. 결과를 `Optimization.md`에 전 · 후 표로 적는다**
- [ ] **6. 커밋** `perf: 전체 맵 최적화`

### Task 11: 플레이 확인과 APK

**Files:** Modify: `Assets/Scripts/Editor/AndroidBuilds.cs`, `Assets/Document/` 4종(`CLAUDE.md` 표대로)

- [ ] **1. 처음부터 끝까지 한 번 플레이**하고 `Full.md` 0장의 확인 항목 3개에 답을 적는다. 막힌 시간 · 할 일이 없던 시간도 적는다
- [ ] **2. `GDD.md` · `Wiki.md` · `TechStack.md` 해당 절을 고친다.** GDD 4.5(2층 · 캡슐)는 옛 기록으로 표시한다
- [ ] **3. APK**: `AndroidBuilds`에 `NewGame` 메뉴를 더해(패키지 ID 끝 `.full`, 지금 Tycoon과 같은 방식) 만든다. 기기에서 100명 · 최대 줌아웃 프레임을 잰다(목표 30fps). `SketchOutline` 켬 · 끔도 기기에서 비교한다(에디터보다 차이가 클 수 있음)
- [ ] **4. 커밋** `docs: 전체 맵 프로토타입 확인`

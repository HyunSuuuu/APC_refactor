# 안 막히는 물류 1단계 (물류 · 지우기) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 성 맵 최종 형태에서 상자가 역 · 기차 · 적재함에 막히지 않고 흘러, 4배속 실제 5분에 트럭 12대 이상이 나간다 (지금 2대).

**Architecture:** 역 파레트를 없애고, 역 앞에 `CargoZone`을 상속한 승강장 존(`PlatformZone`) 하나를 둔다. 알바와 사장이 이 존에서 같은 규칙으로 서 있는 기차에 싣고 내린다. 계산(짐칸 종류 · 내릴 구역 · 떠나는 때 · 걷기/타기)은 `TrainRules`, 보관 알바의 구역 나누기는 `StaffZones`로 떼어 메뉴 자가 점검으로 확인한다. 냉동 · 온실 상자는 성 맵 데이터에만 있는 새 종류 2개다.

**Tech Stack:** Unity 6000.3 · URP · DOTween · R3 · UnityMCP

**Spec:** `docs/superpowers/specs/2026-12-24-castle-flow-design.md` 1절 · "측정" · "조심할 것". 2~5단계(알바 · 이글루/온실 · 정비 선로 · 설비 수리)는 이 계획에 없다.

## Global Constraints

- 브랜치 `ReportBuild`, 씬 `NewGame`. `Game`과 그 데이터는 바뀌지 않는다. 새 동작은 `FullMap.Instance != null`일 때만, 구역 · 냉동/온실 상자는 `Config.Castle`일 때만.
- `NewGame_Teams`는 새 역 방식만 같이 쓴다. 역 파레트 방식을 두 벌로 남기지 않는다.
- 저절로 움직이는 상자가 없다. 기계 안(투입구 → 미끄럼틀)만 예외.
- 수치(모두 `임시`): 기차 정차 최대 20초 · 기차 기다리기 30초 · 기차를 타는 기준 15m · 구역 최소 2명 · 재배치 10초 · 직접 나르기 8할 · 냉동/온실 상자 ₩26.
- `StorageKind`의 번호는 프리팹에 저장돼 있다. 값을 지워도 남은 번호(`Transfer = 11`)는 그대로 둔다.
- 매 프레임 도는 코드에서 GC 할당을 만들지 않는다 (TechStack 5.4). 무료 DOTween API만.
- 테스트 = 에디터 메뉴. 성공은 `통과`, 실패는 `Debug.LogError`. 컴파일 뒤 `read_console` 에러 0.
- Play 테스트: `GameSave.DebugBlockSave = true`를 `GameManager`가 생긴 뒤 켜고 다시 읽어 확인. Play 전후로 `Game.unity` · `NewGame.unity`가 dirty가 아닌지 본다.
- 커밋 · 푸시 · APK 빌드는 사용자가 말할 때만. 작업마다 `git diff --stat`으로 계획에 없는 파일이 안 바뀌었는지 본다. 이미 바뀌어 있던 `GeneratedLocalRepo` · `ProjectSettings` · `Assets/Settings` · `docs/drive-download-…`는 건드리지 않는다.

## Review Focus

1. 상자를 실은 채 레일을 바꾸거나 역 · 기차를 줄임 → 상자가 사라지지 않고 나온 자리(색 자리 · 투입구)로 돌아간다 (작업 4)
2. 기차를 기다리는 사이 알바가 해고 · 직무 변경됨 → 든 상자를 끝까지 배달하고, 잡아 둔 선반 자리가 풀린다 (작업 4)
3. 냉동 창고를 열기 전에 큰 주문이 냉동 상차 칸으로 옴 → 채울 수 없으니 오지 않아야 한다 (작업 2)
4. 보관 알바가 1~3명뿐 → 빈 구역도 그 알바들이 겸해서 흐름이 멈추지 않는다 (작업 5)
5. 기차가 서 있는 동안 사장이 상자를 싣고 바로 옆에서 내림 → 같은 상자가 되돌아 실리거나 되풀이되지 않는다 (작업 4)

---

### Task 1: 장식 지우기

**Files:**
- Modify: `Assets/Scripts/Site/CastleDecor.cs` (`Logistics` · `Slide` · `Pipe` · `Shuttle` · `PurpleTrain` · `made` 삭제, `Zones` · `Frames`는 유지, 클래스 설명 고침)
- Modify: `Assets/Scripts/Site/CastleStages.cs` (`Spurs`와 `LayRail`의 `CastleDecor.Logistics()` 삭제)
- Modify: `Assets/Scripts/Data/FullMapConfig.cs` (`slideMaterial` · `SlideMaterial` 삭제)
- Delete: `Assets/Art/Castle/M_Slide.mat` (+ `.meta`)

- [ ] **1.** `M_Slide.mat`의 guid(`6e1ab5c3d8e3bef4f9ea4bcbb936219a`)를 `Assets`에서 찾아 `FullMapConfig_Castle.asset`만 쓰는지 확인한다. 다른 곳이 쓰면 재질은 남긴다. `Art/Materials/Landmark/M_SlideRail.mat`은 분류기 모델 것이므로 건드리지 않는다.
- [ ] **2.** 위 목록을 지우고 컴파일한다. `Grep "Spurs|SlideMaterial|PurpleTrain"` 결과 0.
- [ ] **3.** Play → [최종 형태]: 보라 기차 2대 · 가지 선로 · 노란 미끄럼틀이 없고 구역 색 띠는 그대로다. 콘솔 에러 0.

### Task 2: 냉동 · 온실 상자 (종류 · 선반 · 상차 칸)

**Files:**
- Create(데이터): `Assets/Data/Castle/Item_E.asset` · `Item_F.asset` · `Company_E.asset` · `Company_F.asset`
- Create(프리팹 변형): `Assets/Prefabs/Full/Shelf_Cold_Full` · `Shelf_Warm_Full`(원본 `Shelf_Blue_Full`, `Shelf.item`만 E · F), `LoadDock_Cold_Full` · `LoadDock_Warm_Full`(원본 `LoadDock_Blue_Full`)
- Modify: `Assets/Data/Castle/{GameDatabase,ObjectCatalog,FullMapConfig}_Castle.asset`
- Modify: `Site/CastleStages.cs`, `Data/FullMapConfig.cs`, `Logistics/SharedStorage.cs`, `Logistics/LandmarkSorter.cs`, `Orders/BigOrder.cs`, `UI/MiniMap.cs:37`
- Test: `Editor/FullMapSelfTest.cs`

**Interfaces:**
- Produces: `ItemDefinition FullMapConfig.AnnexItem(CargoBranch branch)` (메인 · 성 맵이 아니면 null) · `void SharedStorage.Repurpose(ItemDefinition to, int scale)` (받는 품목을 바꾸고 용량을 scale배) · 카탈로그 ID `ShelfCold` `ShelfWarm` `LoadCold` `LoadWarm`

**데이터 값**

| | id | 이름 | 무게 | 해금 | 1개 값 | 띠 색 |
|---|---|---|---|---|---|---|
| 냉동 | E | 냉동 | 0 | 1 | 26 | 하늘 (0.55, 0.85, 1) |
| 온실 | F | 온실 | 0 | 1 | 26 | 주황 (1, 0.55, 0.2) |

나머지 칸은 `Company_C` · `Item_C`를 복사한다. 무게 0 = 하차 트럭으로는 안 들어온다. 회사 목록에는 **맨 뒤에** 더한다(튜토리얼 · 강화 화면이 번호로 부른다).

- [ ] **1. 점검을 먼저 쓴다** (`FullMapSelfTest.CheckCastle`)
```csharp
int Count(string id) => Site.CastleStages.Spots(3).FindAll(s => s.Id == id).Count;
Check(Count("ShelfBrown") == 9 && Count("ShelfBlue") == 6 && Count("ShelfPurple") == 6 && Count("ShelfGreen") == 3 && Count("ShelfCold") == 6 && Count("ShelfWarm") == 6, "선반 36 나누기");
Check(Count("LoadBrown") == 2 && Count("LoadBlue") == 1 && Count("LoadPurple") == 1 && Count("LoadGreen") == 1 && Count("LoadCold") == 2 && Count("LoadWarm") == 2, "상차 9 나누기");
var inbound = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset").Companies;
Check(inbound.Count == 6 && inbound[4].Weight == 0 && inbound[5].Weight == 0, "냉동 · 온실은 하차로 안 들어옴");
Check(AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/GameDatabase.asset").Companies.Count == 4, "Game 데이터는 그대로");
```
- [ ] **2.** 메뉴 `APC/Test/전체 맵 자가 점검` → 새 줄이 실패한다.
- [ ] **3. 배치표.** 1 · 2단계 상차 · 선반은 그대로 둔다. 3단계만:
  - 가운데 적재함 (66, −30), 북쪽 줄부터: 빨강 · 빨강 · 파랑 · 노랑 · 냉동 · 냉동
  - 아래 적재함 (82, −78), 북쪽 줄부터: 빨강 · 파랑 · 노랑 · 초록 · 온실 · 온실
  - 상차 1~9번째: 빨강 · 파랑 · 냉동 · 냉동 · 빨강 · 노랑 · 온실 · 온실 · 초록 (노랑 = `…Purple`)
  - `Storage(list, x, z, rows)`는 `Storage(list, x, z, params string[] rows)`로 바꾼다.
- [ ] **4. 창고에서 나올 때 종류를 바꾼다.** `SharedStorage`에 `ItemDefinition OutputOf(Cargo cargo)`(창고 분류기면 `AnnexItem`, 아니면 `cargo.Item`)를 두고 `SortOne`의 `Reveal`, `NextSortable`과 `BlockedItem`의 빈자리 계산이 모두 이것을 쓴다. 바꾼 상자는 `Premium = false`(₩26에 1.5배가 이미 들어 있다).
- [ ] **5. 나오는 자리 4곳 → 1곳.** 프리팹은 `NewGame_Teams`와 함께 쓰므로 고치지 않는다. `LandmarkSorter.Start`에서 `AnnexItem(branch) != null`이면 첫 `Sorted` 자리를 `Repurpose(item, 4)`하고 나머지 셋은 끈다. `Lines`에는 켜진 것만 남는다.
- [ ] **6. 하차 뽑기.** `CollectScanColors`가 `Weight <= 0`인 회사를 건너뛴다. (무게 0도 `PickColor`의 마지막 후보로 뽑힐 수 있다.)
- [ ] **7. 큰 주문** (Review Focus 3): `BigOrder`가 칸을 고를 때 `HasShelf`에 더해 `Warehouse.GetShelfCount(item) > 0`을 본다. 보통 트럭은 재고가 있어야 생기므로 고칠 것이 없다.
- [ ] **8.** 미니맵 표에 `ShelfCold` = 파랑 그림(13), `ShelfWarm` = 노랑 그림(14)을 더한다. 새 그림은 3단계에서.
- [ ] **9.** 자가 점검 통과. Play → [최종 형태] 뒤 `execute_code`로 확인: `PickInboundItem()` 1000번에 E · F가 0번 / 이글루 입구에 넣은 상자가 E로 나와 `ShelfCold` 선반에만 들어감 / 냉동을 열기 전에는 `LoadCold` 칸에 트럭 · 큰 주문이 없음. `Game` 씬도 한 번 Play해 에러 0.

### Task 3: 기차 계산 (`TrainRules`)

**Files:**
- Create: `Assets/Scripts/Rail/TrainRules.cs`
- Delete: `Assets/Scripts/Rail/RailRouting.cs` (작업 4에서 마지막 사용처와 함께)
- Test: `Editor/RailSelfTest.cs` (`RailRouting` 점검 6줄은 작업 4에서 뺀다)

**Interfaces — Produces:**
- `readonly struct BoxKind : IEquatable<BoxKind>` — `static BoxKind Of(ItemDefinition item, CargoOrigin origin)`. 출처가 `Storage`일 때만 품목을 구분한다 → 색 4 · 냉동 · 온실 상자 + 분류 전 · 냉동행 · 온실행 = 9종
- `static class TrainRules`
  - `int CarFor(IReadOnlyList<BoxKind?> kinds, IReadOnlyList<int> free, BoxKind kind)` — 같은 종류이고 빈자리가 있는 칸 → 빈 칸(`null`) → −1
  - `int PickDistrict(IReadOnlyList<(int district, int room)> rooms)` — 빈자리가 가장 많은 구역. 모두 0 이하면 0(= 없음)
  - `bool Leaves(float waited, float limit, int toUnload, int toLoad)`
  - `bool Rides(float toSorter, float toStation)` — `toSorter - toStation > 15f`

- [ ] **1. 점검을 먼저 쓴다** (`RailSelfTest`; `a` · `b`는 `ScriptableObject.CreateInstance<ItemDefinition>()`)
```csharp
BoxKind red = BoxKind.Of(a, CargoOrigin.Storage), blue = BoxKind.Of(b, CargoOrigin.Storage), raw = BoxKind.Of(a, CargoOrigin.Unscanned);
Check(!red.Equals(blue) && raw.Equals(BoxKind.Of(b, CargoOrigin.Unscanned)) && !raw.Equals(BoxKind.Of(a, CargoOrigin.Cold)), "분류 전은 색을 안 가림");
Check(TrainRules.CarFor(new BoxKind?[] { null, red }, new[] { 8, 3 }, red) == 1, "같은 종류 칸부터");
Check(TrainRules.CarFor(new BoxKind?[] { red, null }, new[] { 0, 8 }, red) == 1, "가득이면 빈 칸");
Check(TrainRules.CarFor(new BoxKind?[] { red, blue }, new[] { 5, 5 }, raw) == -1, "다른 종류와 안 섞임");
Check(TrainRules.PickDistrict(new[] { (3, 4), (2, 9) }) == 2 && TrainRules.PickDistrict(new[] { (3, 0), (2, -1) }) == 0, "빈자리 많은 구역, 없으면 0");
Check(!TrainRules.Leaves(5f, 20f, 1, 0) && !TrainRules.Leaves(5f, 20f, 0, 1) && TrainRules.Leaves(0.1f, 20f, 0, 0) && TrainRules.Leaves(20f, 20f, 9, 9), "다 옮기거나 20초");
Check(TrainRules.Rides(47.4f, 24.2f) && !TrainRules.Rides(40.3f, 31.1f), "위쪽 하차장 3곳만 기차");
```
- [ ] **2.** 컴파일 에러로 실패 확인 → 구현 → 메뉴 `APC/Test/레일 자가 점검` 통과.

### Task 4: 역 파레트 없애고 승강장에서 손으로 싣고 내리기

파레트를 쓰던 곳을 한 번에 바꿔야 상자 수가 맞으므로 한 작업이다.

**Files:**
- Create: `Assets/Scripts/Rail/PlatformZone.cs`
- Modify: `Rail/RailStation.cs`, `Rail/TrainService.cs`, `Rail/StationCrew.cs`, `Logistics/SharedStorage.Station.cs`, `Logistics/SharedStorage.cs`, `Logistics/StorageZone.cs`, `Logistics/Cargo.cs`, `Logistics/CargoPile.cs:69`, `Logistics/Warehouse.cs:183`, `Interaction/Interactor.cs`(`Works` 삭제), `Staff/StaffWorker.cs`, `Data/FullMapConfig.cs`, `Site/CastleStages.cs`, `UI/ObjectPlacer.Edit.cs:376-388`, `Debugging/FullMapFinalForm.cs:126`, `Assets/Prefabs/Full/RailStation.prefab`, `FullMapConfig` · `FullMapConfig_Castle` 에셋
- 확인만: `UI/MiniMap.cs:205`, `Site/TeamShow.Jobs.cs:49`(역 위치만 씀), `Staff/TeamCrew.cs:48`(역원 모습만 씀 — 프리팹 · 컴포넌트 이름 유지)
- Delete: `Rail/RailRouting.cs`
- Test: `Editor/TrainCargoCheck.cs`, `Editor/FullMapSelfTest.cs`

**Interfaces:**
- Consumes: 작업 3의 `BoxKind` · `TrainRules`
- Produces:
  - `enum WorkZone { None, Sorter, Lower, Middle, Warm, Cold }` (`CastleStages.cs`; 순서 = 사람이 모자랄 때 채우는 순서)
  - `WorkZone[] CastleStages.StationZones` = Sorter, Cold, Middle, Warm, Lower, Lower (`Stations`와 같은 차례)
  - `int RailStation.District` — 성 맵은 가장 가까운 `Stations` 자리의 `WorkZone`, 그 밖은 역마다 다른 번호(1부터)
  - `static int RailStation.DistrictFor(ItemDefinition item, CargoOrigin origin)` · `bool RailStation.Boards(Cargo cargo)` · `int RailStation.WaitingCount()`
  - `PlatformZone RailStation.Platform` · `RailStation PlatformZone.Station`
  - `int Cargo.District` — 기차에 실을 때 정한 내릴 구역. 0 = 없음. 더미 · 선반 · 기계에 놓이면(`CargoPile.Add`) `RodeTrain`과 함께 지운다
  - `TrainService`: `bool StoppedAt(RailStation)` · `bool CanLoad(RailStation, Cargo)` · `void Load(RailStation, Cargo)` · `bool HasFor(RailStation)` · `Cargo Unload(RailStation, Vector3 near)` · `void Rebind()` · `int OverTwoLaps`(실린 채 두 바퀴 넘게 돈 상자 수, 누적)
  - `static SharedStorage SharedStorage.HomeOf(Cargo cargo)` — 분류 전 → 메인 투입구, 냉동행 · 온실행 → 메인 옆 `Transfer`, 색 → 메인의 그 색 자리, 냉동 · 온실 상자 → 그 창고의 나오는 자리

**규칙 (설계 1.1 · 1.3 · 1.4 · 1.5)**
- **자리 계산.** 구역의 빈자리 = 그 구역 받을 곳(선반 또는 투입구)의 빈자리 합 − 그 구역으로 정해진 상자(기차 + 사람 손, `District`로 셈). 선반은 성 맵에서 z > −55면 `Middle`, 아니면 `Lower`, 그 밖의 맵은 가장 가까운 역. 전체 여유(`ShelfAllowance` · `ScanAllowance` · `AnnexRoom`)는 지금처럼 손 + `InTransit`을 빼되 `InTransit`은 **기차에 실린 것만** 센다. 두 계산은 서로 더하거나 빼지 않는다.
- **`Boards`** = `OnRail && !RodeTrain && Origin != Shelf && DistrictFor(…)`가 0도 이 역 구역도 아님.
- **`Load`** 하는 순간 `DistrictFor`를 캐시 없이 다시 계산해 `cargo.District`에 적는다. 0이면 `CanLoad`가 false라 싣지 않는다.
- **`Unload`** 는 `District`가 이 역 구역인 상자를 `near`에서 가장 가까운 칸부터 꺼내고 `RodeTrain = true`. `District`는 놓일 때까지 남고, 알바는 그 구역 선반에만 넣는다.
- **정차.** 역에 서는 때 = `HasFor(station) || WaitingCount() > 0`(실을 칸이 있을 때). 서는 순간 `WaitingCount()`를 몫으로 적고 실을 때마다 1 줄인다. `Leaves(waited, StationWait, 내릴 수, min(몫, 지금 실을 수 있는 수))`면 출발.
- **`WaitingCount`** = 그 구역 분류기 `Lines`의 상자 중 `Boards`이면서 받을 자리가 있는 수(품목별로 자리 수까지) + 이 승강장에서 기다리는 사람이 든 상자.
- **역 · 레일이 바뀔 때** (Review Focus 1): `Changing`과 기차 줄이기에서 실린 상자를 `HomeOf(cargo).Store(cargo)`로 돌려놓는다. 역이 꺼지거나 옮겨지면 `Rebind()`가 없는 구역의 상자를 다시 정한다. `HandOver`는 없앤다.

- [ ] **1. 점검을 먼저 고친다.**
  - `FullMapSelfTest`: 3단계에서 역마다 승강장 존 사각형(레일 가운데에서 1.6 ~ 3.0m, 길이 8m)이 다른 배치물 · 다른 승강장 · 레일과 안 겹침. `StationZones.Length == Stations.Length`.
  - `TrainCargoCheck`: 역 더미 대신 메인 분류기 색 자리에 30개를 넣고, 기차가 설 때마다 `CanLoad` → `Load`, `HasFor` → `Unload` → `HomeOf(…).Store`를 점검이 직접 부른다. 세는 곳은 더미 + 선반 + 기차. 기존 레일 바꾸기 10번 · 역 옮기기 5번 · 역 빼기 1번 · 기차 줄이기를 유지하고 두 가지를 더한다: 한 칸에 두 종류가 없음, 방금 내린 상자는 `Boards`가 false(Review Focus 5).
- [ ] **2. 역 프리팹.** `Boarding` · `Arrivals`를 지우고 `PlatformZone`(크기 8 × 1.4, 가운데 로컬 z −0.3, `WorkSlot` 7개 = x −3 ~ 3을 1m 간격으로, z −0.6 한 줄)을 넣는다. 더 깊게 하면 이글루 · 온실 자리(레일에서 3m부터)와 겹친다. 승강장 판은 걸어 올라설 수 있게 충돌체를 뺀다. 지금 `Locate`가 더미를 돌리던 방식 그대로 레일 반대쪽에 오게 돌린다. 서는 곳은 레일 가운데에서 2.6m여야 한다 — 2.5m보다 가까우면 `KeepClear`가 앞 1m를 보고 알바를 멈춰 세운다. `StaffRules.zoneEdgeMargin`이 0.4보다 크면 자리가 안쪽으로 당겨지므로, 실제 선 자리를 Play에서 잰다.
- [ ] **3. `PlatformZone : CargoZone`.** `CanReceive` = `Station.Boards(cargo)` / `ReadyToReceive` = 기차가 서 있고 든 상자 중 하나라도 `CanLoad` / `Receive` = `Load` / `HasCargoFor` · `TryGive` = `HasFor` · `Unload` / `CanPick`은 상자마다 `who.CanPickOrigin`. 알바는 보관 직무만 여기서 집는다. 기차가 다른 종류로 차서 못 실으면 사장에게만 기존 느낌표를 띄운다.
- [ ] **4. 알바.** `IsArrivals`를 없애고 보관의 역할 존에 `PlatformZone`을 넣는다. `StaffWorker`에 `bool onFoot`(손이 비면 false):
  - `Find(drop: true)`: `onFoot`이면 승강장을 뺀다. 하차 알바는 `Rides(투입구 거리, 가장 가까운 승강장 거리)`면 승강장만, 아니면 투입구만 본다. 색 · 냉동 · 온실 · 창고행 상자는 `Boards`인 승강장이 있으면 그곳만 본다. `cargo.District != 0`이면 그 구역의 선반 · 투입구만 본다.
  - 승강장에서 기다리는 동안은 `WorkIdleTimeout`으로 끝내지 않는다. 하차 알바는 30초가 지나면 `onFoot = true`. 나머지는 다음 기차를 기다리고, `Boards`가 false가 되면(자리가 없어짐 · 레일이 바뀜) 다시 고른다.
- [ ] **5. 역원.** `StationCrew`에는 `Setup` · `ToStation` · `Guard`만 남기고 역마다 1명 만든다. 설정에서 `crewPerStation` · `crewAtSorter` · `stationCapacity`를 지우고 `stationWait`를 두 에셋 모두 20으로.
- [ ] **6. 남은 사용처.** `StorageKind.StationIn/StationOut`, `IsStation`, `TakeAt`, `FindInStation`, `RoomBeyondStation`, `StationShelfRoom`, `PlanInStation`, `Boarding`, `Arrivals`, `RailRouting`, `HandOver`, `ForEachHeld`를 `Grep`해 코드에 0개로 만든다. 게이지의 `Icon.Up/Down`도 이제 안 쓰면 지운다.
- [ ] **7. 확인.** 자가 점검 두 개와 `기차 상자 수 점검` 통과. Play에서 `execute_code`와 화면으로:
  - 역마다 역원 1명이고 깃발만 움직인다
  - 사장이 역에서 상자를 내리고, 다른 상자를 싣는다. 내린 상자는 다시 안 실린다
  - 승강장에서 상자를 들고 기다리는 알바를 해고 → 배달을 마치고 떠나며 `Warehouse.GetReservedShelfSpace`가 모두 0으로 돌아온다 (Review Focus 2)
  - `NewGame_Teams`를 Play → [최종 형태] 1분, 콘솔 에러 0

### Task 5: 구역 담당제 (`StaffZones`)

**Files:**
- Create: `Assets/Scripts/Staff/StaffZones.cs`
- Modify: `Staff/StaffWorker.cs`(`WorkArea` 삭제, `Find` · `WaitsAt` · `Go`), `Staff/StaffService.cs`(`BranchOf` 삭제), `Site/CannonShow.cs:265, 279`, `Data/FullMapConfig.cs`(`StaffBranch` · `annexWorkRange` 삭제, `StaffCap`은 2단계까지 유지)
- Test: `Editor/FullMapSelfTest.cs` (`StaffBranch` 점검 2줄을 아래로 바꿈)

**Interfaces:**
- Consumes: `WorkZone` · `RailStation.District` · `Cargo.District`
- Produces:
  - `static void StaffZones.Split(int workers, IReadOnlyList<int> backlog, int[] result)` — 두 배열은 열린 구역만 `WorkZone` 순서로. 순서대로 2명씩 채운 뒤, 남는 사람은 한 명씩 `밀린 상자 / 배정 인원`이 가장 큰 구역으로(같으면 인원이 적은 쪽, 그래도 같으면 앞쪽)
  - `static bool StaffZones.Active` — 성 맵이고 레일이 깔렸음
  - `static bool StaffZones.Covers(StaffWorker worker, WorkZone zone)` — 자기 구역이거나, 임시 알바이거나, 그 구역 배정 인원이 0
  - `static WorkZone StaffZones.Of(CargoZone zone)` — 승강장 = 역 구역, 색 자리 · 창고행 자리 = 그 분류기 구역
  - `WorkZone StaffWorker.WorkZone { get; internal set; }` (보관 직무만, 나머지 `None`)

- [ ] **1. 점검을 먼저 쓴다**
```csharp
int[] Split(int workers, params int[] backlog) { var r = new int[backlog.Length]; Staff.StaffZones.Split(workers, backlog, r); return r; }
bool Same(int[] a, params int[] b) => System.Linq.Enumerable.SequenceEqual(a, b);
Check(Same(Split(5, 0, 0, 0, 0, 0), 2, 2, 1, 0, 0), "모자라면 분류기 → 아래 → 가운데 순");
Check(Same(Split(10, 90, 0, 0, 0, 0), 2, 2, 2, 2, 2), "밀려 있어도 구역마다 2명부터");
Check(Same(Split(20, 100, 0, 0, 0, 0), 12, 2, 2, 2, 2), "남는 알바는 밀린 구역으로");
Check(Same(Split(36, 0, 0, 0, 0, 0), 8, 7, 7, 7, 7), "안 밀렸으면 고르게");
Check(Same(Split(0, 5, 5), 0, 0), "알바 0명");
```
- [ ] **2.** 실패 확인 → `Split` 구현 → 통과.
- [ ] **3. 돌리기.** `StaffZones`가 10초마다(레일이 깔리거나 창고가 열리면 바로) 고용된 보관 알바를 나눈다. 임시 알바는 세지 않는다. 지금 구역에 남길 수 있는 알바는 그대로 두고, 넘치는 구역의 **빈손** 알바만 모자란 구역 중 가까운 곳으로 옮긴다. 밀린 상자 = 그 구역 `Lines`에 있는 수 + 그 구역으로 정해진 기차 위 상자. 별도 오브젝트 없이 `StaffService.Update`에서 부른다.
- [ ] **4. 적용.** 보관 알바의 `Find(drop: false)`와 `WaitsAt`은 `!Active || Covers(this, Of(zone))`인 존만 본다. 집기는 자기 구역에서만, 내려놓기는 작업 4 규칙대로 어디든. 상차의 24m 제한을 지운다. (Review Focus 4: 배정 0명인 구역은 가까운 알바가 겸한다.)
- [ ] **5. 직접 나르기.** `Go`로 색 자리 · 창고행 자리에 갈 때 그 자리가 용량의 8할을 넘으면 `onFoot = true`.
- [ ] **6. 대포 착지.** `LandingFor` · 퇴근 말의 `BranchOf`를 `worker.WorkZone`으로 바꾼다: `Cold` · `Warm`은 그 창고, `Sorter`는 분류기, `Middle` · `Lower`는 그 구역 선반.
- [ ] **7. 확인.** 자가 점검 통과. Play에서 보관 알바 1명 · 3명 · 30명일 때 `WorkZone`별 인원을 `execute_code`로 읽는다. 1명일 때 2분 동안 다섯 구역의 상자가 모두 한 번 이상 움직인다. 성 1 · 2단계(기차 없음)는 전처럼 걸어서 나른다.

### Task 6: 5분 측정 · 맞추기 · 문서

**Files:**
- Create: `Assets/Scripts/Editor/CastleFlowProbe.cs` (메뉴 `APC/Test/성 물류 측정 (4배속 5분)`)
- Modify: `Logistics/InboundBay.cs`(`static int TakenCount`), `Logistics/OutboundTruck.cs`(`static int LoadedCount`) — 둘 다 `SubsystemRegistration`에서 0으로
- Modify(문서): `CheckList.md` · `Full.md` 3.8 · `Full_설계.md` · `Wiki.md`(새 스크립트 4개 · 삭제 1개) · `GDD.md`/`TechStack.md`는 바뀐 규칙 · 메뉴가 있으면. 메인 대화에서 직접.

- [ ] **1. 측정 도구.** 저장 막기를 확인하고(아니면 시작하지 않는다) [최종 형태] → 돈 ₩5,000(지금 일당 규칙으로 멈추지 않게, 측정용) → 4배속 → 실제 300초. 끝나면 4배속을 되돌리고 한 줄씩 `통과` / `실패`로 적는다:

| 잴 것 | 기준 |
|---|---|
| 첫 출고 | 게임 240초 안 |
| 출고 트럭 | 12대 이상 |
| `OverTwoLaps` | 0 |
| 노는 인원 | 2명 넘는 구역마다(하차 · 상차 포함) `Parked · Waiting · Idle` 비율 평균 50% 이하. 승강장에서 기차를 기다리는 것도 노는 것으로 센다 |
| 상자 총수 | 시작 수 + `TakenCount` − `LoadedCount` = 끝 수 (더미 + 선반 + 손 + 기차) |
| 냉동 · 온실 상자 | 나간 E · F가 1개 이상이고 모두 제 색 트럭 |
| 프레임 시간 | 평균 · 최대 ms (기록만) |

- [ ] **2.** 돌린다. 기준에 못 미치면 막힌 곳(구역별 색 자리 수 · 기차 정차 시간 · 구역별 인원)을 먼저 읽고 원인 하나씩 고친다. 고칠 수 있는 값은 `stationWait` · 기차 수/칸/속도(성 맵 설정) · 알바 `StaffCap`까지다. 설계의 규칙을 바꿔야 하면 멈추고 사용자에게 묻는다.
- [ ] **3.** 통과한 값으로 한 번 더 돌려 두 번 모두 통과하는지 본다. 화면은 역 · 적재함 · 상차 쪽 세 장을 찍어 확인한다.
- [ ] **4.** Play를 끈 뒤 `Game.unity` · `NewGame.unity`가 바뀌지 않았는지 확인하고, `Game` 씬을 1분 Play해 에러 0.
- [ ] **5.** 문서를 고치고 측정값을 적는다. 사람 손 테스트는 "아직"으로 둔다.

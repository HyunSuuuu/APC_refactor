# 앙팡물류센터 — 스크립트 위키

이 문서는 **코드를 처음 보는 사람**을 위한 안내서다. 코드가 어떤 층(어셈블리)으로 나뉘고, 서로 어떻게 연결(주입)되며, 각 스크립트가 무엇을 하는지 적는다.

| 문서 | 내용 |
|---|---|
| [GDD.md](GDD.md) | 게임 규칙 · 수치 (무엇을 만드는가) |
| [TechStack.md](TechStack.md) | 패키지 · 사용 규칙 (어떤 도구를 어떻게 쓰는가) |
| [CheckList.md](CheckList.md) · [RefactorCheckList.md](RefactorCheckList.md) | 작업 진행 |
| **Wiki.md (이 문서)** | 코드 구조 · 동작 (코드가 어떻게 움직이는가) |

> **갱신 규칙** — 스크립트를 추가 · 삭제하거나 역할이 바뀌면 **같은 커밋에서** 이 문서를 고친다. 새 항목은 맨 아래 [항목 양식](#항목-양식)을 따른다.
> 이 문서는 **지금 코드**만 적는다. 언제 왜 바뀌었는지는 git 기록과 CheckList · RefactorCheckList에 있다.

## 목차

1. [한눈에 보기](#1-한눈에-보기) — 층 · 폴더 · 씬
2. [주입 — 서로 찾는 법](#2-주입--서로-찾는-법) — 컨테이너 · 등록 · 받기 · 포트
3. [주요 흐름](#3-주요-흐름)
4. [APC.Rules — 순수 계산 · 포트](#4-apcrules--순수-계산--포트)
5. [APC.Data — 설정 · 세이브 모양](#5-apcdata--설정--세이브-모양)
6. [참조 없는 모듈 — Navigation · Vfx](#6-참조-없는-모듈--navigation--vfx)
7. [APC.Game — 게임 세계](#7-apcgame--게임-세계)
8. [APC.Services — 서버 · 광고](#8-apcservices--서버--광고)
9. [APC.UI — 화면](#9-apcui--화면)
10. [APC.Debug — 치트 · 측정](#10-apcdebug--치트--측정)
11. [APC.App — 조립](#11-apcapp--조립)
12. [APC.Editor — 에디터 도구](#12-apceditor--에디터-도구)
13. [테스트](#13-테스트)
14. [자주 하는 작업](#14-자주-하는-작업)

---

## 1. 한눈에 보기

### 1.1 층 (어셈블리)

코드는 `Assets/Scripts/` 아래 어셈블리 10개로 나뉜다. **아래 층은 위 층을 모른다** — 거꾸로 참조하면 컴파일 에러가 난다. 화살표 = "참조한다".

```mermaid
graph TD
  Editor[APC.Editor<br/>에디터 전용] --> App
  App[APC.App<br/>조립 · 컨테이너] --> UI
  App --> Debug
  App --> Services
  Debug[APC.Debug<br/>치트 · 측정] --> UI
  UI[APC.UI<br/>화면] --> Game
  Game[APC.Game<br/>게임 세계] --> Rules
  Game --> Data
  Game --> Navigation
  Game --> Vfx
  Services[APC.Services<br/>서버 · 광고] --> Rules
  Services --> Data
  Rules[APC.Rules<br/>순수 계산 · 포트]
  Data[APC.Data<br/>설정 SO · 세이브 DTO]
  Navigation[APC.Navigation<br/>A* 코어]
  Vfx[APC.Vfx<br/>이펙트 풀]
```

| 어셈블리 | 폴더 | 참조 | 한 줄 |
|---|---|---|---|
| `APC.Rules` | `Rules` | 없음 (`noEngineReferences`) | Unity 없는 계산(가격 · 무게 뽑기 · 오프라인 공식) + Services 포트 인터페이스 |
| `APC.Data` | `Data` | CSVSystem · DOTween | 밸런스 ScriptableObject, 세이브 DTO · 마이그레이션. 진입점 `GameDatabase` |
| `APC.Navigation` | `Navigation` | 없음 | 방 단위 2층 A* 길찾기 코어 |
| `APC.Vfx` | `Vfx` | VContainer | 한 번 터지는 파티클 풀 |
| `APC.Game` | `Core`(asmdef) + asmref 폴더 12개 | Rules · Data · Navigation · Vfx | 게임 상태 · 월드 오브젝트 · 알바 · 물류 · 부지 · 기차 · 월드 표시 |
| `APC.Services` | `Server`(asmdef) + asmref `Ads` | Rules · Data | 서버(뒤끝 · Firebase) · 지표 · 광고. 게임 코드를 모르고 Rules 포트를 구현 |
| `APC.UI` | `UI` | Game · Rules · Data · Navigation | HUD · 팝업 · 배치 화면(오브젝트 · 레일) |
| `APC.Debug` | `Debugging` | Game · UI | 디버그 메뉴 · 성능 패널 · 최종 형태 · 구간 건너뛰기 |
| `APC.App` | `App` | 전부 | 컨테이너(`LifetimeScope`)만 — 모든 층을 아는 유일한 곳 |
| `APC.Editor` | `Editor` | 전부 (에디터 전용) | 씬 · 프리팹 · 데이터 생성 메뉴, 자가 점검 |

`APC.Game`은 asmdef 하나(`Core/APC.Game.asmdef`)에 폴더마다 asmref를 붙여 묶었다. 네임스페이스는 폴더 이름(`APC.<폴더>`)이고, 에디터만 `APC.EditorTools`.

**아래 층이 위 층을 불러야 할 때** — 직접 부르지 않고 아래 층에 인터페이스(포트)나 상태 객체를 두고 위 층이 구현 · 구독한다 ([2.5](#25-포트--아래-층이-위-층을-부를-때)).

### 1.2 APC.Game 폴더

| 폴더 | 하는 일 |
|---|---|
| `Core` | 게임 상태(`GameManager` · `Wallet` · `PlayerUpgrades`) · 세이브(`GameSave`) · 주입 도구(`Registry` · `Ticker` · `Spawn`) |
| `Economy` | 하루 시계 · 정산(`DayService`) · 쓴 돈 기록 |
| `Orders` | 상차 트럭 주문 · 수요 · 예약, 큰 주문 |
| `Offline` | 오프라인 수익 (종료 상태 저장 · 복귀 정산 — 저장이 꺼져 있어 지금은 안 돈다) |
| `Controls` | 터치 · 마우스 입력, 조이스틱, 알바 끌기 |
| `Cameras` | 쿼터뷰 카메라 (추적 · 자유 · 배치 화면 · 강조) |
| `Characters` | 플레이어 이동 · 애니메이션 |
| `Interaction` | 바닥 존 상호작용의 틀 (운반 존 · 게이지 존 · 작업 슬롯 · 구매 발판) |
| `Logistics` | 화물 · 운반 스택 · 트럭 · 하차 팔레트 · 분류기 · 선반 · 래핑 · 고장 |
| `Staff` | 알바 (상태 머신 · 길찾기 · 휴게 · 교육 · 명단) |
| `Site` | 부지 격자 · 센터 확장 · 벽 · 놓인 오브젝트 · 대포 · 구역 · 상점 규칙 |
| `Rail` | 기차 (레일 · 정차 지점 · 기차) |
| `Visuals` | 툰 · 외곽선 · 그림자 · 월드 글자 · 돈 날리기 연출 |

### 1.3 씬

게임 씬은 `Scenes/NewGame.unity` 하나다 (빌드 목록도 이것뿐). 스코프 = `GameLifetimeScope`, 설정 = `GameDatabase_Castle` · `FullMapConfig_Castle`.
센터 4레벨 땅(3 · 5 · 7 · 10칸) · 하차 서 / 상차 동 · 정차 지점 기차 · 대포로 알바 등장 · 땅 위 사장실 방. 레벨 1은 `CenterSiteBaker`로 씬에 구워 둔다. 세이브 없음(`GameSave.Saves` = false).

| 오브젝트 | 붙은 스크립트 |
|---|---|
| `GameLifetimeScope` (맨 위) | GameLifetimeScope — 씬 컨테이너 |
| `GameManager` | GameManager · GameSave |
| `DebugMenu` | DebugMenu |
| `Main Camera` | CameraRig |
| `Player` | PlayerMover · PlayerSetup · Interactor · CarryStack · CarryMaxIndicator · CashCollector |
| `CargoPool` | CargoPool |
| `FullMap` | FullMap · FullMapStart · RailTrack · TrainService · CannonShow |
| `Site` | FloorChecker, 아래 `SiteGrid`(SiteGrid · SiteWalls · SiteBackground · InboundQueue · SiteExpansion · RestArea) · `Logistics`(Warehouse · OrderService · DayService · StaffService · TutorialGuide) |
| `StartScreen` | 시작 · 다운로드 · 로딩 화면. 꺼 둔 채 저장하고 스코프가 켠다 |
| `HudTop` | 늘 떠 있는 HUD(조이스틱 · 재화 2칸 · `DayHud` · 메뉴 · 미니맵)와 창(건물 메뉴 · 사장실 · 구매 · 알바 · 플레이어 업그레이드 · 배치 화면 `ObjectPlace` · 수익 · 달력 · 빠른 영수증). 기준 1080 × 1920, 정렬 −1(`HUD Canvas`보다 뒤) |
| `HUD Canvas` | UiBootstrap + 안내 화살표 · CashFlyEffect · RailPlacer · ObjectPlacer · ContractPopup · SettlementPopup · OfflineRewardPopup. 꺼진 채 저장 → UiBootstrap이 **자식을 모두** 켠다 — 꺼진 채 시작해야 하는 것은 `HudTop`에 둔다 |
| `BossRoomModels` | 사장실 화면의 3D 물건과 전용 카메라 (`BossRoomView`가 켠다) |
| `SettingsUI` · `NoticeUI` · `DialogUI` · `TrainingUI` · `BoxWipe` · `StaffDragUI` | 설정 창 · Toast · 확인 / 알림창 · 교육 화면 · 상자 전환 · 알바 끌기 |

---

## 2. 주입 — 서로 찾는 법

스크립트끼리는 정적 `Instance`나 `FindObjectOfType`로 찾지 않는다. **VContainer 컨테이너가 등록된 것을 `[Inject]` 필드에 넣어 준다.** 규칙 전문은 [TechStack 5.2b](TechStack.md#52b-의존성-주입-vcontainer-2026-12-18-r2-1).

### 2.1 컨테이너 2층

```mermaid
graph TD
  Root["ProjectLifetimeScope (루트, DontDestroyOnLoad)<br/>GameDatabase · ISaveStore · IServerClock · IMetrics · IAds · ErrorReporter"]
  Game["GameLifetimeScope (NewGame 씬)<br/>상태 서비스 · 씬 서비스 · 센터 서비스 · 목록 · 틱"]
  Root --> Game
```

- **루트** `ProjectLifetimeScope` — 프리팹 `Prefabs/ProjectLifetimeScope.prefab`을 `Settings/VContainerSettings.asset`(Preloaded Assets)이 띄운다. 씬과 무관한 것: 기본 `GameDatabase`, 서버(`ServerService` → `ISaveStore` · `IServerClock`), 지표(`Metrics` → `IMetrics`), 광고(`AdService` → `IAds`), `ErrorReporter`.
- **씬** `GameLifetimeScope` — `NewGame` 맨 위 오브젝트. 부모는 자동으로 루트. 씬이 닫히면 등록한 것도 Dispose된다. 실행 순서 −5000이라 다른 스크립트의 Awake보다 먼저 만들어진다.

### 2.2 무엇이 등록되는가

| 종류 | 등록 | 예 |
|---|---|---|
| 씬 설정 | 씬 `GameManager.Database`가 있으면 루트 기본값을 덮음 | 지금은 둘 다 `GameDatabase_Castle` |
| 상태 서비스 | 컨테이너가 `new`, Scoped | `Wallet` · `PlayerUpgrades` · `ObjectInventory` |
| 씬 서비스 | `Scene<T>` — 이 씬에서 찾아 등록, **없으면 null** | `GameManager` · `GameSave` · `SiteGrid` · `CargoPool` · `Warehouse` · `OrderService` · `StaffService` · `DayService` · `CameraRig` · `ObjectPlacer` · `ContractPopup` · `FullMap` · `CannonShow` · `RailTrack` · `TrainService` … |
| 센터 서비스 | 함수 등록 `Register(r => new X(…))`, 오브젝트째 만드는 것은 `X.Create(r)` | `RailNetwork` · `CastleWorks` · `StaffZones` · `CenterArranger` · `CenterShop` · `CenterDialogs`, `DroppedCash` · `TrainingDesk` |
| 씬 상태 객체 | 일반 클래스, Scoped | `Toasts` · `TutorialProgress` · `StaffTaps` · `SpaceOpenings` · `BrokenStorages` · `LabelSpread` · `PlacementLabels` · `Areas` · `IPlacementSpace` · `StaffThinkBudget` · `CarriedIndex` |
| 켜진 기능 목록 | `Registry<T>` 열린 제네릭 | `Registry<Shelf>` · `Registry<StaffWorker>` · `Registry<InteractionZone>` … |
| 엔트리 포인트 | 매 프레임 도는 것 | `Ticker` · `Billboards` · `VfxPool` · `CargoRenderer` |
| 포트 구현 | 위 층 구현을 아래 층 인터페이스로 | `IObjectPlacing` = `ObjectPlacer`, `IRailDrawing` = `RailPlacer`, `INotices` = `CenterDialogs` |

- 씬 서비스는 `RegisterInstance`가 아닌 함수 등록(`Register<T>(_ => found)`) — 서로 `[Inject]`로 가리켜도 순환 검사에 안 걸린다. 생성자로 여러 서비스를 받는 일반 클래스도 같은 까닭으로 함수 등록한다.
- **null 등록**은 "이 씬엔 없다"는 뜻이다 (VContainer엔 선택 주입이 없다). 지금 null인 것은 `OfflineRewardService` 하나 — 저장을 켰을 때(`GameSave.Saves` · `OfflineRewardService.Enabled`)만 만든다.

### 2.3 받는 법

```csharp
public sealed class SomeZone : CargoZone
{
    [Inject] GameDatabase database;      // 이름 = 타입 이름 소문자 시작
    [Inject] Registry<Shelf> shelves;    // 켜진 선반 목록
    [Inject] OrderService orderService;  // 씬에 하나
}
```

| 언제 만들어지나 | 주입 시점 | 쓰는 법 |
|---|---|---|
| 씬에 놓인 오브젝트 | 컨테이너 빌드 콜백이 씬 전체에 한 번 (Awake 전) | 그냥 `[Inject]` — Awake부터 쓸 수 있다 |
| 프리팹 생성 | `Spawn.Instantiate(prefab, …)` — 원본을 잠깐 끄고 복제 → 주입 → 켬 (Awake 전) | `Object.Instantiate` 대신 이것 |
| 코드로 만든 오브젝트 | `new GameObject` + `AddComponent` 뒤 `Spawn.Inject(go)` (Awake 뒤) | 주입값은 Start부터 |
| 일반 클래스 | 주입 안 됨 | 만드는 쪽이 생성자 인자로 넘김 (`CenterRules(database, placed)`), 컨테이너가 만들면 함수 등록 |
| 정적 함수 | 주입 안 됨 | 서비스 · 목록을 인자로 받음 (`RestArea.Current(areas)`, `SharedStorage.HasSortTable(storages)`) |
| 디버그 · 에디터 도구 · MCP | — | `DebugServices.Get<T>` (게임 코드는 쓰지 않는다) |

- `[Inject]` 메서드는 참조 저장만 한다 — 구독 · 생성은 Awake · Start에서.
- 부모 · 자식 클래스에 같은 이름 `[Inject]` 필드를 두지 않는다 (VContainer `Duplicate injection` 예외 — 부모 것을 `protected`로).

### 2.4 목록과 틱 — 정적 `All` · `Update` 대신

**`Registry<T>`** — 켜진 컴포넌트 목록. 형마다 하나, 씬과 함께 사라진다.

```csharp
Registration<Shelf> registration;                       // 필드 (struct — readonly 금지)
[Inject] void BindRegistry(Registry<Shelf> r) => registration.Bind(r, this);
void OnEnable()  => registration.Enable(this);
void OnDisable() => registration.Disable(this);
```

받는 쪽은 `[Inject] Registry<Shelf> shelves` 후 `foreach`. 부모 클래스(`InteractionZone`)에 붙이면 자식 존이 전부 그 목록에 든다.

**`Ticker`** — 수가 많은 게임 오브젝트의 `Update` · `LateUpdate`를 Unity가 하나씩 부르지 않고 목록 하나로 돈다. `IUpdate.OnUpdate` / `ILateUpdate.OnLateUpdate` 구현 + `TickSlot` + `tick.Start(this)` · `tick.Stop(this)`. 새 게임 객체 컴포넌트는 `Update` 대신 이것을 쓴다. 싱글턴 · UI는 Unity `Update` 그대로.

### 2.5 포트 — 아래 층이 위 층을 부를 때

| 부르는 층 → 구현 층 | 포트 (아래 층에 둠) | 구현 |
|---|---|---|
| Game → Services | `Rules.ISaveStore` · `IServerClock` · `IMetrics` · `IAds` | `ServerService` · `Metrics` · `AdService` (루트 등록) |
| Game → UI (Toast) | `Core.Toasts` (줄에 넣기) | `UI.ToastQueue`가 꺼내 보여 줌 |
| Game → UI (튜토리얼) | `Core.TutorialProgress` (끝낸 안내 · 안내 중) | `UI.TutorialGuide`가 `BindGuide` |
| Game → UI (알바 탭) | `Staff.StaffTaps` 이벤트 | `UI.StaffInfoSheet` |
| Game → UI (알림창) | `Core.INotices` | `UI.CenterDialogs` |
| Game → UI (오브젝트 놓기) | `Site.IObjectPlacing` (`PlaceAt` · `MoveTo`) | `UI.ObjectPlacer` |
| Game → UI (레일 그리기) | `Rail.IRailDrawing` | `UI.RailPlacer` |

월드에 뜨는 표시(`Billboard` · `LabelSpread` · `FloatingNotice` · `CashFlyEffect` · `StorageGauge` · `UIShape`)는 게임 층이 쓰므로 UI가 아닌 `Visuals`에 있다.

### 2.6 남은 정적

| 정적 | 왜 |
|---|---|
| `Spawn.Resolver` | 정적 함수(`StorageRepair.Attach` 등)와 코드로 붙인 컴포넌트에도 주입하려고. 스코프가 `Bind` · `Unbind` |
| `DebugServices` | 디버그 · 에디터 · MCP 전용 창구 |
| `GameLog` · `NumberText` 버퍼 · 순수 계산 | 상태 없음 (또는 메인 스레드 전용 버퍼) |
| `OutlinePasses.GameZoomedOut` 등 | 렌더 콜백은 주입을 못 받아 서비스가 값을 밀어 넣는다 |

정적 필드는 `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] ResetStatics`로 Play마다 비운다 (Domain Reload를 꺼도 이전 값이 안 남게).

---

## 3. 주요 흐름

규칙 · 수치는 GDD, 여기는 **어느 클래스가 어떤 순서로** 움직이는지만 적는다.

### 3.0 씬이 켜지는 순서

```
ProjectLifetimeScope (앱 시작 때 한 번) — 서버가 로컬 세이브를 동기로 읽음
   ▼  씬 로드
GameLifetimeScope.Awake (−5000)
   ├ Configure: 센터 서비스 → 씬 DB → 상태 서비스 → 목록 · 틱 → 씬 서비스(Scene<T>)
   └ 빌드 콜백: LockedArea · ShopNews 만들기 · StartScreen 켜기 → Spawn.Bind → StaffInfoSheet 연결 → 씬 루트 전부 InjectGameObject
   ▼
GameManager.Awake (−1000) — 설정 검사, 실패하면 스스로 끔
UiBootstrap.Awake (−900)  — HUD Canvas 자식을 차례로 켬
   ▼  다른 Awake · OnEnable (Registry 등록, Ticker 시작) → Start
FullMapStart — 땅이 열린 다음 프레임: DayService.Begin(첫날 시계) → CenterArranger.PlaceStart(시작 건물)
   → DroppedCash.Drop(시작 돈) → CannonShow.Begin → 플레이어 자리 → Done
StartScreen — [게임 시작] → 로딩(Done까지)이 끝날 때까지 HUD를 덮고 조작을 막는다 (시간은 흐름)
```

- `GameSave`는 저장을 켠 씬에서만 일한다: 세이브가 있으면 돈 · 강화 · 날 → 한 프레임 뒤 땅 · 오브젝트 → 알바. 지금은 꺼져 있다.
- `TutorialGuide`는 표 두 개(`TutorialStep.csv` · `TutorialGuide.csv`)가 비어 있어 아무것도 띄우지 않는다 (GDD 12, CheckList N9).

### 3.1 한 프레임의 상호작용

```
Interactor.OnUpdate (Ticker — 플레이어 · 알바마다)
 ├ 위치 변화로 "멈춤 시간(stillTime)" 계산 (0.05 m/s 이하 = 멈춤)
 ├ InteractionZone.FindAt(Registry<InteractionZone>, 내 위치) → 존이 바뀌면 이전 존 Exit, 새 존 Enter
 └ 조건을 만족하면 zone.Tick(this, deltaTime)
      · 운반 존(CargoZone)  : 0.5초(interactionDelay) 이상 멈춰 있어야 함
      · 게이지 존(GaugeZone): 멈춰 있기만 하면 됨 (게이지가 대기 역할) — 잠긴 구역의 돈 발판 · 레일 그리기 자리
      · 알바(`RestrictToTarget`): `Target` 존이 아니면 아무것도 하지 않는다
CargoZone.Tick → 그 보관소가 고장이면 옮기기 대신 수리(`StorageRepair`), 아니면 간격마다 1개
 ├ 스택에서 받을 수 있는 화물이 있으면 → 내려놓기 (CanReceive → Receive)
 └ 없고 스택에 자리가 있으면          → 집기 (TryGive → CarryStack.TryAdd)
GaugeZone.Tick → 진행도 += deltaTime / duration → 1이 되면 OnCompleted
```

존은 물리 충돌체가 아니라 **바닥 사각형 판정**이다 (`InteractionZone.Contains`, 루트 기준 XZ). 존끼리 겹치지 않게 놓는다 — 오브젝트 놓기 판정(`ObjectRules`)이 작업 자리 겹침을 막는다.

### 3.2 상자가 흘러가는 길

상자는 `CargoOrigin`(마지막으로 꺼낸 곳)으로 갈 수 있는 곳이 정해진다. 트럭 상자를 선반에 바로 넣지 못하게 하는 장치다. 하차 상자의 색은 **트럭에서 꺼낼 때** 정해진다(`SharedStorage.PickInboundItem`, 상차 게이트가 놓인 색 중에서, GDD 6.2) — 분류 전에는 색이 안 보이는 상자다(`Cargo.Unsorted`).

```
하차 트럭 ──꺼냄──▶ 하차 팔레트 ──집음(Unscanned)──▶ 분류기 투입구 ──LandmarkSorter──▶ 색 자리
 (Truck)               │                                                        │ 집음(Storage)
                       │ 플레이어만: 분류 건너뜀                                       ▼
                       ├──────────────────────────────────────────────────▶ 그 색 선반
                       │                                                        │ 꺼냄(Shelf)
                       └──────────────────────────────────────────────────▶ 상차 트럭
```

| 단계 | 존 → 데이터 | Origin | 받는 조건 |
|---|---|---|---|
| 트럭에서 꺼냄 | `TruckPickupZone` → `InboundTruck.TakeCargo` | → `Truck` | — (마지막으로 꺼낸 시각을 남김 → 60초 뒤 출발) |
| 하차 팔레트에 둠 | `StorageZone`(Kind `Pallet`) → `SharedStorage.Store` | 유지 | Origin = `Truck`, 빈자리 |
| 하차 팔레트에서 집음 | 같은 존 | → `Unscanned` | 내려놓을 것이 없을 때 |
| 분류기 투입구에 둠 | `StorageZone`(Kind `Scan`) | 유지 | Origin = `Unscanned` |
| 분류 | 사람 없이 `LandmarkSorter` → `SharedStorage.SortOne` (초당 `PerSecond`개) | 색 자리로 | 그 색 자리에 빈자리 (막힌 색은 건너뜀) |
| 색 자리에서 집음 | `StorageZone`(Kind `Sorted`) | → `Storage` | 그 색 선반에 빈자리(− 이미 들고 가는 수) |
| 선반에 넣음 | `ShelfZone` → `Shelf.Store` | → `Shelf` | 같은 색 + Origin = `Storage`, 또는 `Unscanned`(플레이어 · 분류기가 없을 때 알바) |
| 선반에서 꺼냄 | 같은 존 → `Shelf.TakeOne` | 유지 | 그 색 **수요**(`OrderService.GetDemand` = 정차 트럭 남은 수 − 이미 들고 있는 수 − 예약) |
| 트럭에 실음 | `TruckLoadZone` → `OutboundTruck.Receive` | 풀로 반환 | 정차한 트럭 주문에 그 색이 남음 + Origin = `Shelf` 또는 `Unscanned`(플레이어만) |

- **기차**: 승강장(`PlatformZone`)에 서 있는 기차에 든 상자를 싣고 내린다. 내릴 구역은 `RailNetwork`가 상자마다 정하고(`CargoInfo`의 `District`), 알바는 그 구역 선반에만 넣는다.
- **래핑**: 래핑 알바가 선반에서 꺼낸 상자(`ToWrap`)를 래핑 건물(`WrapHall`)에서 4개씩 묶어 `CargoState.Wrapped`로 — 상차 트럭만 받고 손에서 2칸이다.
- **꽉 참**: 하차 팔레트 · 분류기는 정량까지만 받고 표시만 한다(팔레트는 90%부터 휘청). 선반만 가득 찬 채 `overflowBurstDelay`(20초)가 지나면 `StorageOverflow`가 터뜨려 고장 낸다 — 고칠 때까지(`StorageRepair`) 받지 않는다 (GDD 7.6).
- 상자는 데이터(`CargoInfo`)로 더미에 있고 `CargoRenderer`가 그린다. 들고 있는 · 날아가는 상자만 `Cargo` GameObject (`CargoPool`).

### 3.3 하루 · 정산

```
DayService — 하루 = EconomyConfig.DayLengthSeconds(540초), 첫날만 CenterConfig.FirstDayHour시부터
   │  Time.deltaTime으로 흐른다 (시간을 멈추는 창 · 일시정지 중엔 멈춤). 집계: Wallet.Earned → 번 돈, Wallet.Spent → SpendLedger, OutboundBay → CountShipment
   ▼  남은 시간 0 → EndDay
StaffService.PayWages — 고용 순서로 일급, 모자라면 그 알바는 밀림 (Toast `msg_unpaid`)
   ▼  SettlementResult를 만들고 바로 다음 날 시작 → OnNewDay (GameSave가 저장) → OnSettlementReady
SettlementPopup — 끝난 하루의 영수증 (보기만 함). 사장실 안이면 창 대신 지난 정산 단추(SettlementButton)
```

- 돈은 떨어진 돈(`DroppedCash`)을 플레이어가 주울 때 지갑(`Wallet.Cash`)으로 간다. 쓴 돈은 `SpendKind`로 나뉘어 달력(`CalendarPopup`) · 빠른 영수증(`QuickReceipt`)에 보인다.
- 시각(`ClockMinute` · `ClockPhase`)은 `DayHud`와 시간대 조명 `DayLighting`이 읽는다.

### 3.4 하차 트럭 한 대

`InboundQueue`가 도착 · 대수를, `InboundBay`(하차장 오브젝트 안)가 주차 · 출발을 맡는다 (GDD 7.1).

1. `InboundQueue`: 첫 하차 알바를 하차 게이트에 놓은 뒤부터(`Ready`) 하차 게이트마다 1대. 처음은 바로 온다.
2. 도착한 트럭은 그 게이트 칸이 비어 있으면 바로 넘기고, 아니면 칸 앞 도로에 줄 선다(칸마다 최대 `inboundQueueSize`).
3. `InboundBay`: 트럭을 자식으로 옮겨 `spawnPoint`에서 크기 0 → 1 팝 → `parkPoint`까지 후진 → `DockedTruck` 설정 → `TruckPickupZone`이 꺼낼 수 있음.
4. 상자 수 = 하차 트럭 단계(`LogisticsConfig.GetNormalTruckCapacity`). 꺼낼 때마다 색을 뽑는다 (3.2).
5. 다 빠지거나 마지막으로 꺼낸 지 `inboundIdleSeconds`(60초)가 지나면 앞으로 나가 사라짐 → 남은 상자는 버림 → `InboundQueue.Returned` → 단계별 `GetInboundReturn`초 뒤 다시 1.
6. 황금 트럭(`GoldenTruckConfig`, 확률)은 금을 쏟고 정해진 시간 뒤 떠난다 — 지나가기만 해도 흡수. 첫 트럭은 황금이 아니고, 지금 설정의 확률은 0이다.

트럭은 풀(`TruckPool`)에서 꺼내고 돌려준다. 도로 · 경로 없이 칸 방향만 써서 하차장이 벽 어디에 붙든 혼자 동작한다.

### 3.5 상차 트럭 한 대

`OutboundBay`(상차장 오브젝트 안)가 트럭을, `OrderService`가 주문 · 수요를 맡는다 (GDD 7.5).

```
OutboundBay — 상차 게이트마다 트럭 1대. 돌아올 시각(readyAt)을 들고 있다
   │  칸이 비고 트럭이 돌아와 있으면 → OrderService.CreateForTruck(이 게이트 색)  (큰 주문이 맡은 칸이면 BigOrder.Take)
   │     주문 = 1색 × 그 색 · 상차 트럭 단계가 싣는 수 (CompanyDefinition.GetOutboundCapacity). 첫 주문만 8개
   ▼  트럭이 칸 바깥에 나타나 후진 주차 (outboundReverseDuration) → 뒷문이 다 열림
MarkDocked ─ 상태 Docked → 이때부터 수요(GetDemand)에 잡힌다
   │  플레이어 · 상차 알바: 선반에서 수요만큼 집음 → TruckLoadZone → Order.TryLoad (1개 = outboundLoadSeconds)
   ▼  다 실으면 (IsFulfilled)
Complete ─ 상태 Departed → 수입(실은 수 × 그 색 단가)을 게이트 앞 바닥에 떨어뜨림(DroppedCash) · DayService.CountShipment → 문 닫고 나가 사라짐
   ▼  색 · 단계별 GetOutboundReturn초 뒤 돌아와 대기 (머리 위 트럭 아이콘)
```

- 선반에 상자가 없어도 온다. 플레이어는 하차 팔레트의 상자를 정차한 트럭에 남은 수만큼 바로 실을 수 있다(`SharedStorage.LoadsDirect`).
- 하루가 바뀌어도 정차한 트럭은 다 실을 때까지 남는다.
- 게이트 색 = 그 오브젝트 종류(`LoadBrown` 빨강 · `LoadBlue` 파랑 · `LoadPurple` 노랑 · `LoadGreen` 초록).

### 3.6 사장실 · 사기 · 놓기 · 넓히기

```
땅 위 사장실(`Office`) 방 안으로 걸어 들어감 → BossRoomView (상자 전환 BoxWipe, 시간은 흐름 · 이동만 막힘), [센터로] = 문 앞
   ├ 주문 전화기   → ObjectBuyPage: 사기 → ObjectInventory(보관함) 개수 +1. 살 수 있는지는 CenterShop(`CenterBuilding.csv`), 기차는 BuyTrain
   ├ 센터 모형 탁자 → ObjectPlacer (배치 화면)
   ├ 컴퓨터       → PlayerUpgradePage: 이동 속도 · 힘 → PlayerUpgrades, [설비 · 트럭] → ContractPopup(FacilityPanel 선반 단계 · UpgradePanel 트럭 단계)
   └ 인사 책상     → StaffPage: 공고 · 고용 · 명단 → StaffService, [인원수 조절] → ContractPopup(HeadcountPanel)
ObjectPlacer (배치 화면, 시간 멈춤, PlacementCameraConfig 카메라)
   │  보관함 카드 → 1개 꺼냄 → ObjectEditor 끌기 · [돌리기] · [빼기] → ObjectRules 판정(겹침 · 작업 자리 · 동선 ObjectRoutes)
   ▼  [적용] → ObjectEdits.TryApply: 프리팹 Spawn(주입) → PlacedObject가 Registry에 등록
      → 안의 Shelf · InboundBay · OutboundBay · 쉼 물건이 켜지며 스스로 동작 · StaffNav 격자 다시 굽기 · 알바는 다시 판단
```

```
주요 건물 탭 → BuildingMenu(정보 · 업그레이드 · 닫기) → 확인창(CenterDialogs.Ask)
   ├ 센터 확장 건물 → SiteExpansion.TryUpgrade — 값(`CenterLevel.csv`)을 한 번에 냄
   │     → SiteGrid.Unlock(새 칸) → CenterArranger.Expand(전, 후): 벽에 붙은 것 · 정해 둔 자리 건물을 옮김 → SiteBackground 다시 깔기
   │     → 게임을 멈추고 새 땅 보여 주기 + 알림창(INotices) → Upgraded → ShopNews(상점에 새로 열린 것)
   ├ 분류기 → CastleWorks: 부품(MachinePart)을 사서 끼우면 초당 분류 수가 오름
   └ 기차역 → RailPlacer: 기찻길 그리기
```

- 부지 모양은 `SiteLayout_Castle`의 단계(`Stages`)와 칸 모듈이 정한다. 칸 한 변 12m(`cellSize`), 칸 중심은 `SiteGrid.CellCenter`.
- 열리지 않은 칸은 보이지 않고 들어갈 수 없다 — `PlayerMover`는 `SiteGrid.IsAreaWalkable`, 알바는 `StaffNav` 격자로 막힌다.
- **잠긴 구역**: 첫 상차 게이트 옆에 `LockedArea`가 자물쇠와 돈 발판(`ExpansionPad`)을 세운다. 다 내면 `CenterShop.AreaOpen` — 두 번째 상차 게이트부터 살 수 있다.

### 3.7 알바 한 사이클

알바는 State 패턴이다. 상태 객체(`Idle` · `Waiting` · `Parked` · `WorkTrip` · `Work` · `ParkTrip` · `LeaveTrip` · `RestTrip` · `Rest`, 측정용 `Roam`)는 데이터 없이 하나씩만 있고, 알바별 데이터는 `StaffWorker`의 부품(`StaffJob` · `StaffWaitSpot` · `StaffRestVisit` · `StaffStress` · `StaffMover` · `StaffCommute`)에 있다. 직무는 **놓은 건물**이 정한다(`StaffService.RoleAt`).

| 직무 (`StaffRole`) | 놓는 곳 | 하는 일 |
|---|---|---|
| 하차 `Unload` | 하차 게이트 | 하차 트럭 → 그 게이트의 하차 팔레트 |
| 분류 `Scan` | 분류기 | 하차 팔레트(멀면 승강장) → 분류기 투입구 |
| 보관 `Sort` | 선반 | 색 자리 · 승강장 → 선반. 담당 구역은 `StaffZones` |
| 상차 `Pick` | 상차 게이트 | 선반 · 래핑 건물 출구 → 상차 트럭 |
| 래핑 `Wrap` | 래핑 건물 | 선반 → 래핑 건물, 건물 앞에서 묶기 |
| 수리 `Repair` | 수리소 | 터진 선반 고치기. 평소에는 수리소 앞과 기계를 오감 |
| 교육 `Train` | 교육장 | 정해진 시간 뒤 능력치 +1 (`TrainingDesk`) |
| 대기 `Idle` | — | 고용했지만 아직 안 놓음. 센터 확장 건물 옆에서 기다림 |

```
StaffWorker.OnUpdate (Ticker) → state.Tick
 ├ Idle / Waiting / Parked (ThinkState): thinkInterval마다 판단 — 한 프레임 판단 수는 StaffThinkBudget이 묶음
 │    · StaffTargeting: 직무 존(IsRoleZone) 중 거리 + 몰림 벌점이 가장 작은 곳 · 서는 자리 → StaffJob 예약
 │      (하차 = 트럭 Reserve, 보관 = 선반 빈자리 + 그 더미 상자, 상차 = OrderService.Reserve)
 │    · 할 일 없음 → ParkTrip (StaffWaitSpot: 기다리는 알바가 가장 적은 작업 구역 가장자리)
 ├ WorkTrip: StaffMover(A*)로 이동, 가는 중 대상이 사라지면 예약을 풀고 다시 고름
 ├ Work: Interactor.Target = 그 존 → CargoZone.Tick로 집기 · 내려놓기, 예약은 집을 때마다 1씩 줄임
 │    · 옮길 것이 workIdleTimeout 동안 없거나 가득 · 빈손 → 끝 → Idle
 ├ StaffStress가 가득 차면 배달을 끝낸 뒤 RestTrip → Rest (소파 · 테이블 · 자판기). 쉴 자리가 없으면 느리게 계속 일함 (`Tired`)
 └ 해고되면 들고 있던 상자를 내려놓고 LeaveTrip → 사라짐
```

- 고용하면 대포가 쏜다: `CannonShow` → `StaffCommute.Launch` · `StaffFlight` → `Land`(이때 길찾기에 등록). 퇴근은 없다.
- 존이 자기 예약을 더해서 보므로(`Interactor.Reserved`) 예약을 풀지 않고 확인한다.
- 오브젝트를 옮기면 그 자리 알바도 새 자리로, 보관함으로 치우면 대기(`Idle`)로 (`StaffService.EnforcePosts`).
- 기차가 지나갈 레일 앞에서는 `TrainService.KeepClear`가 멈추게 한다 (`StaffWorker.WaitForTrain`). 기차에 0.3초 넘게 밀리면 비켜선 자리(`AsideAt`)에서 기차가 떠날 때까지 선다.

### 3.8 센터 한 바퀴

```
FullMapStart → CenterArranger.PlaceStart (레벨 1 땅의 시작 건물) → CannonShow.Begin

하차 트럭 (서쪽 벽) → 하차 알바 → 하차 팔레트 → 분류 알바가 가까우면 걸어서 / 멀면 승강장(PlatformZone)에서 기차로
   ▼  분류기 투입구 → LandmarkSorter + SorterMotion: 초당 PerSecond개 × CastleWorks.SorterScale
색 자리 → 보관 알바(StaffZones 구역 담당, 멀면 기차로) → 선반 → 상차 알바(→ 래핑) → 상차 트럭 (동쪽 벽)
   ▼  트럭이 떠남 → DroppedCash(바닥의 돈) → 플레이어가 주움 → Wallet
```

- 센터 레벨 = 3 × 3 → 5 × 5 → 7 × 7 → 10 × 10칸. 넓어지면 놓인 것이 가까운 벽을 따라 옮겨진다. 가득 찬 배치는 `CenterLayout.csv`([최종 형태] `FullMapFinalForm`, 구간 건너뛰기 `CenterSkip`).
- 기차 = `TrainLandmark`(기차역 건물 — 놓으면 열림, 정차 지점 2개) → `RailPlacer`로 그리기(1m마다 값) → 상점에서 산 `Train` 수만큼 달림. [최종 형태]는 `CenterArranger.LayRail`(배치표 고리 + 정차 지점 6곳) · `FillTrains`. 역 앞 더미는 없다 — 사람이 든 채 서 있는 기차에 바로 싣고 내린다.
- 분류기 강화 단계는 `CastleWorks`에 있다. 첫 톱니바퀴(`MachinePart`)는 분류기를 놓은 뒤 `LandmarkSorter`가 내놓는다.
- 큰 주문 `BigOrder` · 대방출 `MassLaunch`는 `bigEvents` 스위치로 꺼 두었다 (GDD 13.2).

---

## 4. APC.Rules — 순수 계산 · 포트

Unity를 참조하지 않는다(`noEngineReferences`). 테스트가 바로 부르고, Services 층이 구현할 포트 인터페이스도 여기 있다.

### 4.1 순수 계산

#### OfflineFormula
[Rules/OfflineFormula.cs](../Scripts/Rules/OfflineFormula.cs) — 어셈블리 `APC.Rules`(네임스페이스는 `APC.Offline`)

- **역할**: `OfflineMode`(Local · ServerTime) · `OfflineSnapshot` · `OfflineResult` · 공식. Unity 의존 없음 — 3번(서버 계산)을 만들 때 서버에 그대로 복사한다.
- **동작**: 경과 = MAX(0, 지금 − 종료)(시계를 되돌려도 음수 아님), 인정 = MIN(경과, 상한), 일수 = 인정 ÷ 하루 길이, 번 돈 = 내림(하루 수익 × 일수), 일급 = 올림(하루 일급 × 일수), 지급 = MAX(0, 번 돈 − 일급). 전부 double · long.

#### Pricing
[Rules/Pricing.cs](../Scripts/Rules/Pricing.cs)

- **역할**: `NextPrice(price, rate, owned, free)` = price × rate^(owned − free, 0 아래 0). rate ≤ 1이면 price.
- **연결**: `ObjectInventory.PriceOf`가 가진 수 · 무료 수를 세서 부른다.
- **주의**: `Mathf.RoundToInt(float)`과 같게 곱을 `(float)`로 자른 뒤 `Math.Round`. 안 자르면 큰 값에서 1 차이(9만 경우 중 5천).

#### WeightedPick
[Rules/WeightedPick.cs](../Scripts/Rules/WeightedPick.cs)

- **역할**: `Pick(items, weight, roll01)` — 합 × roll01에서 앞부터 가중치를 빼 0 아래가 된 것, 못 고르면 마지막.
- **주의**: 지금은 테스트만 부른다 (하차 상자 색은 `SharedStorage.PickInboundItem`이 따로 뽑는다).

### 4.2 Services 포트

#### ISaveStore · IServerClock · IMetrics · IAds
[Rules/Ports/ISaveStore.cs](../Scripts/Rules/Ports/ISaveStore.cs) · [Rules/Ports/IServerClock.cs](../Scripts/Rules/Ports/IServerClock.cs) · [Rules/Ports/IMetrics.cs](../Scripts/Rules/Ports/IMetrics.cs) · [Rules/Ports/IAds.cs](../Scripts/Rules/Ports/IAds.cs)

- **역할**: 게임 층이 Services 층(서버 · 지표 · 광고)을 모른 채 부르는 인터페이스. `ISaveStore` = 로컬 세이브(원본) + 연결돼 있으면 서버 업로드 · 서버가 더 새로우면 `ServerSaveNewer`, `IServerClock` = 서버 시각(오프라인 정산 2번 시계), `IMetrics` = 지표 이벤트, `IAds` = 보상형 광고.
- **연결**: 구현은 `Server.ServerService`(ISaveStore · IServerClock) · `Server.Metrics` · `Ads.AdService` — 루트 `ProjectLifetimeScope`가 등록. 받는 쪽 `GameSave` · `GameManager` · `StaffService` · `OfflineRewardService` · `OfflineRewardPopup` 등.
- **주의**: Rules는 Unity를 참조하지 않는다 — 포트에 Unity 형을 넣지 않는다. 이벤트 · 값 이름은 `MetricEvents`(Rules)에 모아 두 서버 대시보드에 같은 이름으로 쌓이게.

---

## 5. APC.Data — 설정 · 세이브 모양

밸런스 ScriptableObject와 세이브 DTO. 게임 코드를 모른다. 진입점은 `GameDatabase` — 씬 `GameManager`가 들고, 스코프가 등록한다.

### 5.1 설정 에셋

#### GameLog
[Data/GameLog.cs](../Scripts/Data/GameLog.cs)

- **역할**: 게임 로그. `GameLog.Info` · `Warn` = `[Conditional("UNITY_EDITOR" · "DEVELOPMENT_BUILD" · "APC_LOG")]` — 릴리즈 빌드에서는 호출째 빠진다(인자 문자열도 안 만듦). 에러는 `Debug.LogError` · `LogException` 그대로(릴리즈에도 남고 `ErrorReporter`가 지표로).
- **연결**: 네임스페이스 `APC`, 어셈블리 `APC.Data`(가장 아래 층) — Game · UI · Services · Debug가 다 씀. 에디터 도구(`APC.Editor`)는 `Debug.Log` 그대로.
- **주의**: `Conditional`이라 인자에 부수 효과(`i++` · 메서드 호출로 상태 바꾸기)를 넣지 않는다 — 릴리즈에서 같이 빠진다.

모든 에셋은 `Assets/Data/`에 있고 `Castle/GameDatabase_Castle.asset`에 연결된다. 수치를 바꿀 때는 **코드가 아니라 에셋**을 고친다.
이름에 `_Castle` · `_Full`이 붙은 것이 게임이 읽는 파일이다 — 이름이 같은 옛 파일(`LogisticsConfig.asset` 등)은 [ConfigGuide](ConfigGuide.md)의 안 쓰는 목록에 있다.

| 스크립트 | 에셋 | 담는 값 |
|---|---|---|
| [GameDatabase](../Scripts/Data/GameDatabase.cs) | `Castle/GameDatabase_Castle` | 아래 테이블 전부의 참조. `Validate`(빠진 참조 검사), `GetCompanyOf(item)` |
| [ItemDefinition](../Scripts/Data/ItemDefinition.cs) | `Items/Item_A` ~ `Item_D` | 품목 id, 이름, **품목 색**(A 빨강 · B 초록 · C 파랑 · D 노랑 — UI · 선반 색), 단가, **상자 모델** `boxModel` · `boxMaterial` · `modelScale`(지금 모두 1) |
| [CompanyDefinition](../Scripts/Data/CompanyDefinition.cs) | `Companies/Company_A` ~ `Company_D` | **가중치**(`weight`, 하차 상자 색 비율 — 상차 게이트가 놓인 색끼리), 품목 1종, **단가**(`contractUnitPrice`, 출고 상자 1개당 현금), 상차 트럭 모델 · 싣는 수 · 돌아오는 시간(단계마다) |
| [CenterConfig](../Scripts/Data/CenterConfig.cs) | `Castle/CenterConfig` | 물류센터 설정 — 건물 · 레벨 · 배치 표와 시작 화면 · 시작 돈 · 첫날 시각 · 잠긴 구역(값 · 자물쇠 · 돈 발판) · 판매 비율 · 최대 인원 · 지침 · 수리 · 교육 · 래핑 값. `GameDatabase.Center` |
| [CenterSizeConfig](../Scripts/Data/CenterSizeConfig.cs) | `Castle/CenterSizeConfig` | 겉모습 크기 배율 — `CenterConfig.Sizes`. 건물은 `Of(id)`(사장실 `Office`는 맵 위의 방이라 없음), 대포 · 캐릭터 · 차량은 속성. 인스펙터는 `SizeDrawer`(한국어 이름 · 슬라이더 · 모두 1로) |
| [CenterBuildingTable](../Scripts/Data/CenterBuildingTable.cs) | `CenterBuildingTable` | 건물 표 — `Assets/Data/Tables/CenterBuilding.csv`(본체 · 범위 · 자리 · parent · 열리는 레벨 · 값). `CenterBuildingKind` = Main · Sub · Gate · Rail |
| [CenterLevelTable](../Scripts/Data/CenterLevelTable.cs) | `CenterLevelTable` | 센터 레벨 표 — `Assets/Data/Tables/CenterLevel.csv`(땅 칸 · 값) |
| [CenterLayoutTable](../Scripts/Data/CenterLayoutTable.cs) | `CenterLayoutTable` | 가득 찬 센터 배치표 — `Assets/Data/Tables/CenterLayout.csv`(no · item · 가운데 x · y · yaw, 땅 왼쪽 위가 (0, 0), 기찻길은 모서리 차례대로) |
| [CenterBuildingRow](../Scripts/Data/Generated/CenterBuildingRow.cs) · [CenterLevelRow](../Scripts/Data/Generated/CenterLevelRow.cs) · [CenterLayoutRow](../Scripts/Data/Generated/CenterLayoutRow.cs) | (자동 생성) | 위 세 표의 행 타입 — `CsvRowCodeGen` |
| [AlbaMessageTable](../Scripts/Data/AlbaMessageTable.cs) | `AlbaMessageTable` | 알바 메시지 표 (알바 기획서 v1.7 12.9) — `Assets/Data/Tables/AlbaMessage.csv`(key · text · showType, `#when` 메모 열) → `CsvTableAsset<AlbaMessageRow>`, 키 = `msg_*`. `Get(key, 인자…)` = `string.Format`, 없는 키는 키 그대로. 코드는 `GameDatabase.AlbaMessage(key, …)` |
| [AlbaMessageRow](../Scripts/Data/Generated/AlbaMessageRow.cs) | (자동 생성) | `AlbaMessageTable` 행 타입 (key · text · showType) — `CsvRowCodeGen` |
| [TutorialStepTable](../Scripts/Data/TutorialStepTable.cs) | `TutorialStepTable` | 튜토리얼 · 열림 안내 단계 표 (지금은 머리만, 내용은 N9) — `Assets/Data/Tables/TutorialStep.csv` → `CsvTableAsset<TutorialStepRow>`, 키 = 단계 id. `Steps(guide, brief)` = 그 안내의 단계(파일 순서). 가져올 때 검사(id 겹침 · `spot` = 월드 x · z · 폭 · 깊이 4개 · Glow/WalkSpot은 spot · PlacedCount 인자). 코드는 `GameDatabase.TutorialSteps(guide, brief)`(짧은 단계가 없으면 처음 단계) |
| [TutorialStepRow](../Scripts/Data/Generated/TutorialStepRow.cs) | (자동 생성) | `TutorialStepTable` 행 타입 — `CsvRowCodeGen` |
| [TutorialKinds](../Scripts/Data/TutorialKinds.cs) | `TutorialTarget` · `TutorialDone` · `TutorialCondition` · `TutorialKey` · `TutorialConditions` | 튜토리얼 표의 종류 enum — 화살표 대상 · 끝 조건 · 열림 안내 열림/가짐 조건 · 저장 키. `TutorialConditions.TryParse("종류:인자")`(표 검사 · 실행 공용). 이름을 바꾸면 CSV도 |
| [TutorialGuideTable](../Scripts/Data/TutorialGuideTable.cs) | `TutorialGuideTable` | 열림 안내 목록 (지금은 머리만) — `Assets/Data/Tables/TutorialGuide.csv`(key · guide · keyBy · region · opened · owned) → `CsvTableAsset<TutorialGuideRow>`, 파일 순서 = 같이 열릴 때 순서. 가져올 때 key 겹침 · 모르는 조건 검사. 코드는 `GameDatabase.TutorialGuides` |
| [TutorialGuideRow](../Scripts/Data/Generated/TutorialGuideRow.cs) | (자동 생성) | `TutorialGuideTable` 행 타입 — `CsvRowCodeGen` |
| [EconomyConfig](../Scripts/Data/EconomyConfig.cs) | `EconomyConfig` | 시작 보유 재화, 구매 패드 시간, **선반 단계 비용** `shelfStageCosts`, **떨어진 돈**(다발 금액 · 최대 보이는 수 · 흡수 반경 · 간격 · 날아가는 시간), **하루 길이** `dayLengthSeconds`(540초), 오프라인 수익(상한 · 최소 시간 · 스탯당 버는 돈) |
| [OrderRules](../Scripts/Data/OrderRules.cs) | `OrderRules` | 상차 트럭 1대 합계 수량 가중치 — 지금은 아무도 안 읽는다(주문 수 = 그 색 · 단계 트럭이 싣는 수) |
| [StaffRules](../Scripts/Data/StaffRules.cs) | `StaffRules` | 직무 `StaffRole`(숫자 고정 — 세이브 · 씬에 들어감) · 직무 이름 `RoleName`, 알바 스탯 생성 · 효과(`GetMoveSpeed` · `GetCarryCapacity` · `GetAccuracy` · `GetStressMax`), 고용금 · 일급(스탯 합 × 값), 작업 대기 · 집기 간격 · 판단 간격, 서는 자리 · 몰림 벌점, 스트레스, 후보 수, 코스튬 확률, 직무 색 |
| [PlayerConfig](../Scripts/Data/PlayerConfig.cs) | `PlayerConfig` | 이동 속도 · 회전 속도 · **벽 여유** `wallClearance`, 기본 적재(손 3개), **업그레이드 단계** `carrySteps` · `speedSteps`(`PlayerUpgradeStep` 이름 · 값 · 비용), **트럭 단계 비용** `truckSteps`(상차 · 하차 같은 표), 집기 간격, **상호작용 대기 시간**, 내려놓기 ↔ 집기 전환 쿨타임 |
| [ControlsConfig](../Scripts/Data/ControlsConfig.cs) | `Full/ControlsConfig_Full` | 조이스틱 반경, 카메라 각도 · 렌즈 · 줌(`defaultDistance` 하나 — 직교 화면 세로 절반 = 거리 × 0.5) · 복귀 시간 · 강조(줌인). `viewSource`를 넣으면 시점 · 렌즈 · 평소 줌은 그 파일에서 읽는다 |
| [WallFadeConfig](../Scripts/Data/WallFadeConfig.cs) | `WallFadeConfig` | 벽 반투명: 켜기 · 반투명 재질 · 알파 · 흐려짐/돌아옴 시간 · 가로/세로 여유 · 확인 높이 · 가까이 무시 · 확인 간격. `GameDatabase.WallFade`(비면 안 함) |
| [CarryConfig](../Scripts/Data/CarryConfig.cs) | `CarryConfig` | 상자 크기 배율 `boxScale` · 한 층 높이 `boxHeight`(0.8 × 배율), **스택 휘어짐**(`leanCurve` · `curveLevels` · `tiltAlongCurve`, `LeanFactor(층)`), 비행 · 착지 연출, 스택 흔들림 스프링, MAX 표시, '넣을 수 없음' 그림, **알림 글자 재질** `noticeMaterial`(TMP Overlay) |
| [LogisticsConfig](../Scripts/Data/LogisticsConfig.cs) | `Full/LogisticsConfig_Full` | 하차 팔레트 · 분류기 · 색 자리 · 선반 단계별 용량, 넘침(경고 비율 · 터지는 시간 · 연기), 수리 값 · 시간, 입고 · 출고 트럭(후진 · 출발 · 줄 · 단계별 상자 수 · 돌아오는 시간 · 싣는 시간 · 모델), 분류 전 상자 모델, 팝 연출 시간, 배치 화면(사람 반지름 · 바닥 표시 재질 `overlayMaterial`) |
| [SiteLayout](../Scripts/Data/SiteLayout.cs) | `Castle/SiteLayout_Castle` | 칸 크기(12m), **모듈 배치 목록**(칸 · 회전 · 열리는 센터 레벨 `stage` · 구역 종류), 센터 레벨마다 땅 크기 `Stages`. 값은 `CenterSiteBaker`가 `CenterLevel.csv`에서 채운다 |
| [CashFlyConfig](../Scripts/Data/CashFlyConfig.cs) | `CashFlyConfig` | 주운 현금 → HUD 지갑 **달러 아이콘 연출**: 비행 시간, **속도 그래프**(`moveCurve`, 시간 0~1 → 경로 진행 0~1, 기울기 = 속도, 1을 넘기면 지나쳤다 돌아옴), 포물선 높이, **출발 랜덤 반경**(`startRadius`, HUD px — 플레이어 화면 위치 둘레 원 안 무작위 지점에서 출발, 0 = 중앙), 기본 크기, **크기 그래프**(`scaleCurve`, 시간 → 배율), 도착 때 지갑 아이콘 튐. 씬 `CashFlyEffect`에 직접 연결 (비면 `OrDefault`) |
| [GoldenTruckConfig](../Scripts/Data/GoldenTruckConfig.cs) | `Full/GoldenTruckConfig_Full` | **황금 트럭** (GDD 7.9): 확률(지금 0 = 안 나옴) · 금 값 배율, 몸체 색(`solidColor` = `_BaseMap`을 흰색으로 덮어 단색) · 깜빡임, 반짝임 파티클(`M_GoldSparkle`, `APC/ParticleFlat`) — 점광원은 삭제(최적화 2차 4.1, 셰이더가 빛을 안 받음), 쏟기(지연 · 간격 · 튐 · 쌓는 모양 · 떠남 지연), 흡수(반경 · 간격 · 비행 · 회전 · 크기 그래프). `GameDatabase.GoldenTruck` (비면 `OrDefault`). 값은 매번 읽으므로 Play 중 조절 가능 |
| [ObjectCatalog](../Scripts/Data/ObjectCatalog.cs) | `Castle/ObjectCatalog_Castle` | 오브젝트 목록 45종: `ObjectDefinition` = id · 이름 · 설명 · `ObjectKind`(기능/꾸미기) · 몸체 `body`(m, **몸체만** — 작업 자리는 프리팹의 상호작용 존, 칸 수는 `Cells`가 뽑는 색인) · 배치 간격 `snap` · `walk`(`BodyWalk` 막음 / 충돌체만 / 위로) · 놓을 구역 `zones` · 벽 붙임 `mount` · 필수 · 값(`price` × `priceRate`^n, `priceGroup`) · 최대 개수(꾸미기만 — 건물은 `CenterBuilding.csv`) · 선반 색 회사 · 프리팹 · 아이콘. `Get(id)`, `OnValidate`가 id 중복 · 크기 오류를 경고. `GameDatabase.Objects` |
| [PlacementCameraConfig](../Scripts/Data/PlacementCameraConfig.cs) | `PlacementCameraConfig` | 배치 화면 카메라: 각도 60° · 방향 · 옮겨 가는 시간 · `startModules`(2 `임시`) = 열 때 가까운 구역 가운데로 땅 N칸 넓이를 담게 줌아웃(`ObjectPlacer.ZoneBounds`). `GameDatabase.PlacementCamera`(비면 기본값 `OrDefault`). 거리 · 줌 · 시야각 칸은 지금 아무도 안 읽는다 — 줌은 `ControlsConfig` 값 |
| [NavGridConfig](../Scripts/Data/NavGridConfig.cs) | `NavGridConfig` | A* 격자: 칸 0.5m · 장애물 키우기 0.5 · 타일 2m · 장애물 높이 띠 0.3~2.0 · 붙이기 반경 2m · 프레임당 길찾기 20 · 옆으로 벌어지는 폭 `laneOffset` 1m · 걷는 속도 차이 `paceSpread` ±8%(둘 다 0 = 예전처럼 한 줄). `GameDatabase.NavGrid`(비면 기본값 `OrDefault`, A* 토글) · 지금은 비어 있어 기본값을 쓴다 |
| [DataTypes](../Scripts/Data/DataTypes.cs) | — | 공용 구조체 `IntRange`(`Roll`로 무작위), `WeightedInt` |

#### CargoGridLayout
[Data/CargoGridLayout.cs](../Scripts/Data/CargoGridLayout.cs) — 설정 에셋이 쓰므로 `APC.Data`

- **역할**: "열 × 행 한 층을 채우고 위로 쌓기" 위치 계산 (구조체). 하차 팔레트 · 떨어진 돈 · 금덩이 더미가 쓴다. `rowSpacing`(세로 줄 간격, 0이면 `spacing`).

#### SiteModule
[Data/SiteModule.cs](../Scripts/Data/SiteModule.cs) — `SiteLayout`이 프리팹으로 가리키므로 `APC.Data`

- **역할**: 모듈 프리팹의 루트. 크기(칸 수, 회전 0° 기준)와 칸 크기를 가지고, Scene 뷰에 칸 경계를 그린다.

#### FullMapConfig
[Data/FullMapConfig.cs](../Scripts/Data/FullMapConfig.cs)

- **역할**: 센터의 레일 · 기차 모델, 기차 값(짐칸 수 · 속도 · 역에서 기다리는 시간), 분류기 부품 값 · 속도 배율. 에셋 `Castle/FullMapConfig_Castle`.
- **연결**: `FullMap.Config`로 읽는다 — `RailTrack` · `TrainService` · `TrainLandmark` · `CastleWorks` · `CenterArranger`.
- **주의**: 값은 대부분 `임시`. `GameDatabase`가 아니라 씬의 `FullMap`이 들고 있다.

### 5.2 세이브 버전

#### SaveMigrations
[Data/Save/SaveMigrations.cs](../Scripts/Data/Save/SaveMigrations.cs)

- **역할**: 세이브 버전 · 변환 사슬. `Current` = 지금 버전 2, `PreRelease` = 개발 마지막 버전 12(→ 2), `DevFirst` = 4 — 개발 버전 4 ~ 11은 Future가 아니라 TooOld(새로 시작).
- **동작**: `Migrate(json, out result, out from)` — `user.version`부터 `From`이 맞는 `ISaveMigration`을 차례로 `Apply(JObject)`, 단계마다 `user.version`을 `To`로. 결과 `SaveVersionCheck` = Current · Migrated · Future(앱보다 새 — 변환 없음) · TooOld(변환 길 없음). 깨진 JSON은 예외(`GameSave.Read`가 잡음). 사슬 · 버전을 넘기는 겹치기(`Migrate(json, chain, current, …)`)는 테스트용.
- **연결**: `GameSave.Read`. 스키마(`Assets/Data/Schema/*.csv`)를 바꾸면 `Current`를 올리고 `Chain`에 변환을 더하고 픽스처 테스트를 둔다.
- **주의**: 저장이 꺼진 동안 스키마에서 옛 게임 칸을 뺐다(R16-3) — **저장을 켤 때 `Current`를 3으로 올린다**. Newtonsoft(`com.unity.nuget.newtonsoft-json`)를 쓴다. 출시 버전이 4에 닿기 전에 개발 버전 처리(`DevFirst` · `PreRelease`)를 지운다 — 테스트 `Current_IsBelowDevVersions`가 막음. 테스트 = `Assets/Tests/EditMode/SaveMigrationTests.cs`(픽스처 `save_final_form.json` v11 · `save_v1.json`)

### 5.3 세이브 표 DTO (자동 생성)

#### UserDto · RegionDto · StaffDto · ModuleDto
[Data/Generated/UserDto.cs](../Scripts/Data/Generated/UserDto.cs) · [Data/Generated/RegionDto.cs](../Scripts/Data/Generated/RegionDto.cs) · [Data/Generated/StaffDto.cs](../Scripts/Data/Generated/StaffDto.cs) · [Data/Generated/ModuleDto.cs](../Scripts/Data/Generated/ModuleDto.cs)

- **역할**: 세이브 표 한 행의 모양 (유저 · 지역 · 알바 · 모듈). `SaveDto`가 이것들을 담는다.
- **동작**: `Assets/Data/Schema/*.csv`(1행 = 열 이름, 2행 = 타입)에서 `CsvRowCodeGen`이 만든다.
- **연결**: `SaveDto` · `GameSave` · `SaveColumns`(서버 컬럼은 DTO 필드에서 자동).
- **주의**: 직접 고치지 않는다 — CSV를 고치고 다시 만든다. 열을 바꾸면 세이브 버전 · `SaveMigrations`를 확인.

---

## 6. 참조 없는 모듈 — Navigation · Vfx

게임 코드를 모르는 독립 모듈. 게임이 필요한 값(보일지 · 막힌 칸)을 넣어 준다.

### 6.1 APC.Navigation — 방 단위 2층 A*

#### NavGrid · NavBox · INavObstacleSource
- **역할**: 0.5m 격자(방 = 20 × 20칸, 타일 = 4 × 4칸), 방 열림 표시, 칠하기(`Rasterize` — 키운 상자가 칸 중심을 덮으면 막힘, 바뀐 칸 수 · 테두리 변경 여부), 가까운 칸 붙이기, 시야 검사(꼭짓점을 지나면 양옆 칸도 검사). `NavBox` = XZ 회전 상자.

#### GridAStar · IntMinHeap
- **역할**: 사각형 범위 A* (8방향, 곧은 10 · 대각선 14, 모서리 자르기 금지). 방 안 길 · 한 장 격자 비교용. 버퍼 재사용(호출마다 할당 없음).

#### RoomGates
- **역할**: 방 변마다 이어진 열린 구간의 가운데에 문 한 쌍, 문마다 방 안 다익스트라 지도(거리 · 문 쪽 방향). 노드 = 방 × MaxGatesPerRoom + 문.
- **주의**: `RebuildRoom`은 공유 변 문이 바뀐 이웃도 다시 만들고 **모든 방의 건너편 문 번호를 다시 잇는다** (이웃 문 번호가 바뀌면 두 칸 떨어진 방도 틀어짐 — 자기 검사로 잡음).

#### RoomPathfinder
- **역할**: 같은 방이면 방 안 A*, 아니면 문 그래프 A* + 문 지도를 따라 칸 길 → 보이는 가장 먼 칸으로 건너뛰는 직선 펴기 → 웨이포인트. `FindPathFlat` = 한 장 격자(비교용). 마커 `Nav.Path`.
- **주의**: 문이 변 가운데 하나라 대각선 길은 한 장 격자보다 길 수 있음 (1000쌍 평균 1.05 · 최대 1.41배).

#### NavWorld
- **역할**: 격자 + 문 + 길찾기 + 다시 굽기 범위. `RebuildAll` · `RebuildRoom`(그 방 칸만 칠함 — 키운 장애물이 이웃에 걸치면 이웃도 따로) · `RebuildTiles`(걸친 2m 타일만, 테두리가 바뀌면 방별처럼) · `SetRoomOpen`(해금). `ChangedRooms` · `LastMapsBuilt`. 마커 `Nav.Bake`.

#### NavCrowd
- **역할**: 알바 이동 — 모든 알바를 한 `Tick`에서, 웨이포인트를 일정 속도로, 회피 · 가속 없음. `PathTouchesRooms` = 다시 구운 방을 지나는 알바만 다시 길찾기. 마커 `Nav.Move`.

#### NavLanes
[Navigation/NavLanes.cs](../Scripts/Navigation/NavLanes.cs)

- **역할**: 같은 길을 가는 알바끼리 겹치지 않게 A* 길을 알바마다 옆으로 민다 (`Spread`), 걷는 속도 배수 (`Pace`).
- **동작**: 출발 · 도착은 그대로, 가운데 점마다 좌우로 빈 폭을 재고(`LineOfSight`, 최대 `laneOffset`) 그 안의 자기 줄(`Of(번호)`, −1 ~ 1)에 세운다. 막히면 원래 길. 짧은 길은 길이의 15%까지만.
- **연결**: `StaffNav.Walk`가 길을 찾은 뒤 한 번. 길 하나에 약 13µs(PC 에디터), 매 프레임 비용은 없다.
- **주의**: 서로를 보고 피하는 것은 아니다 — 좁은 통로에 여럿이 몰리면 조금 겹친다. Flow 이동(비교용)에는 안 들어간다.

#### FlowField (이동 방식 비교용)
[Navigation/FlowField.cs](../Scripts/Navigation/FlowField.cs)

- **역할**: 목표 하나로 모이는 길 지도. 한 번 깔면 어느 칸에서든 탐색 없이 다음 칸을 안다 (`Build` · `Next` · `Distance`).
- **동작**: 목표에서 거꾸로 퍼뜨린다. 비용 규칙은 `GridAStar`와 같고(10 · 14, 모서리 자르기 금지), 한 걸음이 최대 14라 힙 대신 양동이 15개를 돌려 쓴다. 칸마다 거리 2바이트 + 방향 1바이트. 마커 `Nav.Flow`.
- **연결**: `NavCrowd.SetFlow`가 칸마다 따라가다가 자기 자리가 보이면(`LineOfSight`) 곧장 간다. Flow 끝에서도 안 보이면 `Strayed`에 넣고 `StaffNav`가 남은 길만 A*로 잇는다. 켜기 = `StaffNav.Mode`(DEBUG `Move:` 버튼).
- **주의**: 기본은 꺼짐(`AStar`) — A*보다 느리다(Optimization 2.4). 격자가 바뀌면 낡으므로 `StaffNav`가 전부 버린다.

#### NavMarkers · NavSelfTest
- **역할**: Profiler 마커 이름. 자기 검사(테스트 프레임워크 대신) `NavSelfTest.Run` → "OK 32" — MCP `execute_code`로 실행.

### 6.2 APC.Vfx — 이펙트 풀

#### VfxPool
[Vfx/VfxPool.cs](../Scripts/Vfx/VfxPool.cs)

- **역할**: 한 번 터지는 파티클 이펙트 풀. 부르는 쪽은 `[Inject] VfxPool vfx` 뒤 `vfx.Play(프리팹, 위치[, scale, burst, emitTime, showZoomedOut])` 한 줄 — 다 사라지면 스스로 풀로 돌아간다.
- **동작**: 프리팹(`ParticleSystem`)마다 `ObjectPool` 하나. 일반 클래스(`ITickable` · `IDisposable`) — Game 스코프 엔트리 포인트라 매 프레임 `Tick`, 씬이 닫히면 `Dispose`가 풀 오브젝트를 지운다. 새 사본은 꺼진 `Stash` 아래에서 만들어 Play On Awake가 원점에서 먼저 터지지 않게 한다. `Tick`에서 `emitTime`이 지난 것은 그만 뿜고, 자식까지 다 사라지면 풀로.
- **연결**: `CameraRig`가 `CanShow(위치, showZoomedOut)`를 넣는다(화면 밖이면 false, 줌아웃이면 큰 것만). 쓰는 곳 `StorageOverflow` · `StorageRepair`(작업 연기) · `CannonShow`. 성능 패널 `VFX live · made · capped`. 점검 메뉴 `APC/VFX/VFX 풀 자가 점검`([Editor/VfxPoolSelfTest.cs](../Scripts/Editor/VfxPoolSelfTest.cs) — 에디터에선 파티클이 안 돌아 시간을 `Tick`에 직접 넣음).
- **주의**: Looping 파티클(자식 하나라도)은 `emitTime`을 꼭 준다 — 없으면 에러 로그 · 안 터짐. 프리팹당 동시에 `MaxPerPrefab`(16 `임시`)개. 이펙트 프리팹 루트에 `ParticleSystem`이 있어야 한다. 대상을 따라다니는 이펙트는 다루지 않는다 — 많은 사람에게 붙는 것은 `Footprints`처럼 공용 파티클 하나에 `Emit`.

---

## 7. APC.Game — 게임 세계

게임 상태 · 월드 오브젝트 · 알바 · 물류 · 부지. UI · Services · Debug를 모른다 — 필요하면 포트로 ([2.5](#25-포트--아래-층이-위-층을-부를-때)).

### 7.1 Core — 게임 상태 · 주입 도구

#### Registry · Registration
[Core/Registry.cs](../Scripts/Core/Registry.cs)

- **역할**: 켜진 기능 목록. 형마다 하나, 씬 스코프와 함께 사라진다.
- **동작**: 컴포넌트는 `Registration<T>` 필드 + `[Inject] void BindRegistry(Registry<T>)` + `OnEnable` → `Enable(this)` · `OnDisable` → `Disable(this)`. 주입이 먼저(씬 · `Spawn`)면 `OnEnable`에, 늦으면(`AddComponent` 뒤 주입) 주입 때 들어간다. 받는 쪽은 `[Inject] Registry<T>`(읽기 전용, `foreach` 박싱 없음 · 인덱서 · `IndexOf`). 정적 질의 함수는 목록을 인자로 받는다.
- **쓰는 형**: `PlacedObject` · `InteractionZone` · `Interactor` · `StaffWorker` · `SharedStorage` · `StorageOverflow` · `Shelf` · `ShelfSlot` · `ShelfModel` · `LandmarkSorter` · `WrapHall` · `InboundBay` · `OutboundBay` · `InboundTruck` · `OutboundTruck` · `RailStation` · `RestArea` · `RestSeat` · `CashCollector` · `WallDoor` · `WallFadeTarget` · `ObserveOutline`.
- **주의**: 부모 클래스(`InteractionZone`)에 붙이면 자식 존 전부가 그 목록에 든다.

#### NumberText
[Core/NumberText.cs](../Scripts/Core/NumberText.cs)

- **역할**: 자주 바뀌는 숫자 글자를 문자열 없이 TMP에 넣는 확장 함수. `SetGrouped(n, prefix, suffix)` = 쉼표 숫자(`₩1,240` · `+180`), `SetGrouped(prefix, a, middle, b)` = 두 숫자(`₩9,380/₩17,000`), `SetClock(seconds, prefix)` = `mm:ss`.
- **동작**: 정적 `char[64]` 버퍼에 쓰고 `TMP_Text.SetCharArray`. `PutGrouped` · `PutClock`은 테스트용으로 공개(`NumberTextTests` — `ToString("N0")`와 같은 모양).
- **연결**: `CashView` · `DayHud` · `EarningsPopup` · `CalendarPopup` · `CashFlyEffect` · `PurchasePad`. 쉼표 없는 수는 TMP `SetText("{0}/{1}", a, b)`를 바로 쓴다.
- **주의**: 메인 스레드 전용(버퍼 공유). 같은 값이면 부르지 않게 호출하는 쪽에서 막는다(TMP는 같은 글자여도 다시 그림). `.text`를 읽으면 그때 문자열이 생긴다.

#### Korean
[Core/Korean.cs](../Scripts/Core/Korean.cs)

- **역할**: 한국어 조사 붙이기. `Josa(낱말, "이", "가")` = 받침이 있으면 앞 것, `Object(낱말)` = 낱말 + 을/를.

#### Ticker · TickSlot
[Core/Ticker.cs](../Scripts/Core/Ticker.cs)

- **역할**: 게임 객체 틱. 수가 많은 컴포넌트는 Unity가 `Update` · `LateUpdate`를 하나씩 부르는 대신 목록 하나로 돈다. `IUpdate.OnUpdate` · `ILateUpdate.OnLateUpdate`를 구현한 객체를 `Add` · `Remove`(두 번 넣어도 한 번).
- **동작**: VContainer `IPostTickable` · `IPostLateTickable` — 같은 단계 맨 뒤(모든 MonoBehaviour Update 뒤 · 모든 LateUpdate 뒤). 도는 중에 빠지면 자리만 비우고 끝나고 순서대로 당김, 도는 중에 들어오면 다음 프레임부터. 한 객체 예외는 `Debug.LogException` 뒤 나머지 계속. 프로파일러 = `Ticker.Update` 아래 형마다 `Tick.형이름`.
- **연결**: 컴포넌트는 `TickSlot tick` + `[Inject] void BindTicker(Ticker)` + 돌 때 `tick.Start(this)` · 멈출 때 `tick.Stop(this)`(OnDisable에서도). `Registration`처럼 주입이 늦으면(씬 오브젝트 · AddComponent 뒤 주입) 주입 때 들어간다. 등록 = `GameLifetimeScope`(`RegisterEntryPoint<Ticker>.AsSelf`).
- **쓰는 형**: 늘 — `Interactor` · `StaffWorker` · `InboundTruck` · `OutboundBay` · `LandmarkSorter` · `SorterMotion` · `SorterStars` · `StorageOverflow` · `RailStation` · `RestSeat` · `BigOrder` · `MassLaunch` · `CenterDialogs`, Late = `CarryStack` · `CharacterAnimator` · `TruckRig` · `RepairTag` · `StressTag` · `SunShadows`. 조건부 — `StorageRepair`(고장 난 동안만), `InteractionZone`(사람이 있는 동안만, `AlwaysUpdates`면 늘). 싱글턴 · UI(`CameraRig` · 팝업 · HUD …)는 Unity `Update` 그대로.
- **주의**: 새 게임 객체 컴포넌트는 `Update` 대신 이것을 쓴다. `Spawn`이나 `Resolver.Inject`를 거치지 않고 `AddComponent`만 하면 주입이 없어 돌지 않는다.

#### Toasts · TutorialProgress · FrameLimit · GameOptions
[Core/Toasts.cs](../Scripts/Core/Toasts.cs) · [Core/TutorialProgress.cs](../Scripts/Core/TutorialProgress.cs) · [Core/FrameLimit.cs](../Scripts/Core/FrameLimit.cs) · [Core/GameOptions.cs](../Scripts/Core/GameOptions.cs)

- **역할**: Game 층이 UI · Debug를 모르게 떼어낸 상태.
  - `Toasts` = 알림 줄. `Show(종류, 글, 자리, 단추 글)`로 넣고 화면이 `TryTake`로 꺼낸다. 종류(`ToastKind`)의 수가 순위 — 고장 · 밀린 일급/지침 · 교육 끝 · 정보.
  - `TutorialProgress` = 끝낸 안내 키(`Export` · `Restore` — 세이브) + 안내 중(`Guiding`, `TutorialGuide`가 `BindGuide`로 알림).
  - `FrameLimit` = 목표 프레임(PlayerPrefs, 절전 모드면 30). `GameOptions` = 설정 창 값(PlayerPrefs) — 배경음 · 효과음 · 알림 · 진동은 아직 읽는 곳이 없다. `ApplyPowerSave` = 프레임 + 그림자.
- **연결**: `Toasts`·`TutorialProgress`는 Game 스코프 Scoped. 화면은 `UI/ToastQueue` · `UI/TutorialGuide`. `FrameLimit`은 `GameOptions` · `SettingsPopup` · `SettingsRows` · `DebugMenu` · `FpsCounter`. `GameOptions`는 `GameManager`(시작) · `SettingsRows`.

#### Spawn
[Core/Spawn.cs](../Scripts/Core/Spawn.cs)

- **역할**: 런타임 생성 통로. `Instantiate` 10개 겹침(GameObject · Component × 부모 · 위치) + `Inject(go)`. 만든 뒤 `Resolver`(Game 컨테이너)가 있으면 계층에 주입, 없으면 그냥 만든다.
- **연결**: `GameLifetimeScope` 빌드 때 `Resolver`를 넣고 씬 루트 전부 주입, 스코프가 사라지면 비움. 게임 코드의 런타임 생성 43곳(`StorageRepair` 메시 복사 1곳 제외)과 `OfflineRewardService` 생성이 이걸 쓴다.
- **주의**: 원본을 잠깐 껐다 켜서 만들므로, 에디터에서는 원본의 "수정됨" 표시를 원래대로 돌린다(N0-1). 정적 통로라 static 함수에서도 쓴다. 주입은 Awake 뒤 — TechStack 5.2b.

#### GameManager
[Core/GameManager.cs](../Scripts/Core/GameManager.cs)

- **역할**: 게임 상태와 `Time.timeScale`을 한곳에서 관리한다. 돈 · 강화 같은 상태 서비스는 여기서 꺼내지 않고 각자 `[Inject]`로 받는다.
- **동작**: `Awake`에서 절전 · 그래픽 등급을 맞추고 `GameDatabase.Validate`로 빠진 참조가 없는지 확인한다(있으면 오류를 띄우고 꺼짐). 팝업 · 연출은 열린 **개수를 세므로** `OpenPopup`/`ClosePopup`, `BeginCutscene`/`EndCutscene`은 반드시 짝으로 부른다. 상태 우선순위는 Popup > Paused > Cutscene > Playing이고, Popup · Paused면 timeScale 0, 아니면 배속 값(`SetGameSpeed`)이다. `OpenPopup(stopTime: false)` = 상태는 Popup(이동 · 상호작용 막힘)이지만 시간은 멈추지 않음 — 열고 닫을 때 같은 값으로 짝을 맞춘다. 광고 재생 중 멈춤은 `IAds`의 시작 · 끝 알림으로 한다.
- **연결**: 거의 모든 스크립트가 `[Inject] GameManager`로 받는다.
- **주의**: 실행 순서 −1000. 씬에 하나만 둔다(두 개면 처음 찾은 것이 등록된다).

#### GameState
[Core/GameState.cs](../Scripts/Core/GameState.cs)

- **역할**: 상태 열거형 (Playing / Cutscene / Paused / Popup). `IsGameplayInputBlocked`는 Playing이 아니면 true이고, 조이스틱과 자유 카메라가 이 값을 본다.

#### Wallet
[Core/Wallet.cs](../Scripts/Core/Wallet.cs)

- **역할**: 돈 (GDD 8.1) — 보유 재화 하나(`Cash`)와 처음부터 번 돈(`TotalEarned`). 둘 다 R3.
- **동작**: `Earn` 주운 돈(번 돈으로 셈) / `Add` 번 돈으로 세지 않고 더함(판매 · 오프라인 수익 · 디버그) / `TrySpend(값, 종류, 산 것 이름)` 전액을 낼 수 있을 때만 / `SpendUpTo` 가진 만큼만(구매 패드) / `Refund` 그날 지출에서도 뺌.
- **연결**: `Earned` · `Spent`를 `DayService`(하루 집계 · 달력)와 `SettlementPopup`(빠른 영수증)이 구독한다. 종류는 `SpendKind`(시설 · 고용 · 일급 · 교육 · 수리).

#### PlayerUpgrades
[Core/PlayerUpgrades.cs](../Scripts/Core/PlayerUpgrades.cs)

- **역할**: 강화 단계 (GDD 5.2) — 사장의 `Carry`(한 번에 드는 상자 수) · `MoveSpeed`(이동 속도), 상차 · 하차 트럭 단계(`LoadStage` · `UnloadStage`, 1~4).
- **동작**: 사장 강화는 `TryBuy(kind)` — 다음 단계가 있고 돈이 되면 +1. 단계 0 = `PlayerConfig` 기본값, 그 뒤는 `CarrySteps` · `SpeedSteps`. 트럭은 `TryUpgradeLoadTrucks` · `TryUpgradeUnloadTrucks`(값 · 상자 수는 `CenterConfig`).
- **트럭 단계 잠금** (N2-6): `TruckStageLocked(단계)` — N단계 = 센터 레벨 N. `GameLifetimeScope`가 `SiteExpansion.Stage`를 함수로 넘긴다.
- **연결**: `PlayerSetup`(적재 수), `PlayerMover`(속도), `PlayerUpgradePage` · `UpgradePanel`(강화 화면), `InboundQueue` · `OrderService` · `LandmarkSorter`(트럭 단계로 상자 수 · 속도를 정함). 트럭 단계가 바뀌면 `TrucksChanged`.

#### GameSave
[Core/GameSave.cs](../Scripts/Core/GameSave.cs)

- **역할**: 게임 세이브 (GDD 15.1). **구조 · 경제만** 저장한다 — 상자 · 트럭은 저장 안 함.
- **지금은 꺼 둠**: `NewGame`의 `loadOnStart` · `writeSave`가 꺼져 있어 늘 새 게임으로 시작하고 저장하지 않는다(GDD 15.1). 켤 때는 세이브 버전을 3으로 올려 옛 모양 파일을 거른다.
- **불러오기**: `Start` = 돈 · 보관함 · 날짜 → 한 프레임 뒤 구조(센터 단계 → 구역 → 놓인 오브젝트 → `SiteGrid.NotifyMoved`) → 알바(강화 · 트럭 · 안내 키 · 지원자 · 알바) → 사장을 사장실에 세움. 구조가 한 프레임 뒤인 것은 씬 `Start`가 끝난 땅에 놓기 위해서다.
- **저장하기**: 새 날(`DayService.OnNewDay`) · 앱이 뒤로 감 · 종료 · 배치 저장(`GameSave.PlacementSaved(save, "object" | "expand")`).
- **모양**: [SaveDto](../Scripts/Data/SaveDto.cs) `user` · `region` · `staff[]` · `modules[]`, 칸 원본은 `Assets/Data/Schema/{User · Region · Staff · Module}.csv`(`CsvRowCodeGen`이 `{이름}Dto.cs` 생성). CSV에 칸을 더하면 DTO · 서버 칸은 자동, **값을 채우고 되살리는 줄은 `Capture*` · `Load*`에 손으로** 더한다.
- **로컬 우선**: 로컬 파일로 바로 시작하고 서버를 기다리지 않는다. 서버 세이브가 더 새것이면 `ReloadWithServerSave`(저장을 막고 씬을 다시 엶). 앱보다 새 버전 세이브는 읽지도 덮지도 않는다. 버전 사이 옮기기는 `SaveMigrations`.
- **측정용 저장 막기**: static `DebugBlockSave`를 켜면 이번 실행은 저장하지 않는다.

#### FacilityPop
[Core/FacilityPop.cs](../Scripts/Core/FacilityPop.cs)

- **역할**: "뿅" 하고 나타나는 연출 (크기 0 → 1, OutBack). 선반 생성과 모듈 해금이 같이 쓴다.
- **동작**: `FacilityPop.Play(transform)` 한 줄. 시간은 `LogisticsConfig.facilityPopDuration`.
- **주의**: 팝 동안(크기 0 → 1) 대상 아래 켜진 `MeshCollider`를 끄고 끝나면 다시 켠다 — 크기 0에서 켜지면 PhysX가 메시를 못 구워 `cleaning the mesh failed` 에러 · Error Pause (방 배치 때 SiteWalls가 모서리 막기를 켬).

#### DebugServices
[Core/DebugServices.cs](../Scripts/Core/DebugServices.cs)

- **역할**: 디버그 메뉴 · 에디터 도구 · MCP가 실행 중 씬 컨테이너에서 서비스를 꺼내는 창구. `DebugServices.Get<SiteGrid>`.
- **동작**: `Spawn.Resolver`(지금 Game 스코프)에서 꺼낸다. Play 중 스코프가 없거나 등록 안 된 형이면 null.
- **주의**: 게임 코드는 쓰지 않는다 — `[Inject]`로 받는다. 디버그 메뉴가 일반 빌드에서도 켜져 있어 항상 컴파일된다.

### 7.2 Economy — 하루 · 정산

#### DayService
[Economy/DayService.cs](../Scripts/Economy/DayService.cs)

- **역할**: 하루 시계와 정산 (GDD 8.2). 하루 길이 = `EconomyConfig.dayLengthSeconds`(540초).
- **동작**: `Begin`(첫날 시작, `FullMapStart`가 부름) → `Update`가 남은 시간을 줄임 → 0이면 `EndDay`: 일급을 주고 바로 다음 날로 넘긴 뒤 끝난 하루의 내역(`SettlementResult`)을 알린다. 화면 시각은 `ClockMinute`(10분 단위), 시간대 그림은 `ClockPhase`.
- **연결**: `OnSettlementReady` → `SettlementPopup`, `OnNewDay` → `GameSave` · 달력, `CountShipment` ← `OutboundBay`, `Spends`(`SpendLedger`) → 달력. 화면은 `DayHud`.
- **주의**: 일급이 모자라면 고용한 순서대로 전액 줄 수 있는 알바만 받고 나머지는 밀린다(`Unpaid`). 측정 도구는 static `Frozen`으로 시계를 멈춘다.

#### SpendLedger
[Economy/SpendLedger.cs](../Scripts/Economy/SpendLedger.cs)

- **역할**: 날마다 어디에 돈을 썼는지 (달력 · 지출 말풍선). 종류 = `Core.SpendKind`(시설 · 고용 · 일급 · 교육 · 수리), 보이는 순서 · 이름은 `Kinds` · `Label`.
- **주의**: 새 지출은 `Wallet.TrySpend(값, SpendKind)`로 종류를 넘긴다(안 넘기면 시설). 돌려줄 때는 `Wallet.Refund`. 세이브에는 없다 — `NewGame`이 저장을 하지 않아서.

### 7.3 Orders — 출고 주문

#### Order
[Orders/Order.cs](../Scripts/Orders/Order.cs)

- **역할**: 주문 1건 = 상차 트럭 1대 (MonoBehaviour 아님). 번호, 색 줄(`OrderLine`: 회사(색) · 품목 · 수량 · 실은 수), 상태(`OrderState`: Arriving → Docked → Departed), 큰 주문인가(`Big`).
- **동작**: `TryLoad(item, 개수)`(실음, `Changed` 알림 — 래핑 박스는 4개씩), `GetRemaining(item)`, `IsFulfilled`, `LoadedCount`, `GetReward`(= 줄마다 실린 수 × 그 색 단가의 합).
- **주의**: 상태는 `OrderService`만 바꾼다 (`SetState`는 internal).

#### OrderService
[Orders/OrderService.cs](../Scripts/Orders/OrderService.cs)

- **역할**: 상차 트럭 주문 (GDD 7.5, 8.2). 대기열이 없다 — 상차 게이트가 비면 그 자리에서 만든다. 씬에 하나 (`Site/Logistics`).
- **동작**:

  - 생성: `CreateForTruck(회사)` — 게이트마다 색이 하나이고, 수량 = 지금 상차 트럭 단계의 적재량(`CenterConfig`). 첫 트럭만 `FirstOrderBoxes` 8개.

  - 진행: `MarkDocked` → `Complete`(빼고 보상 금액을 돌려줌 — 돈은 게이트가 바닥에 떨어뜨림).

  - 수요: `GetDemand(item)` = 정차한 주문의 남은 수 − 선반에서 꺼내 들고 있는 수 − 예약 수 − 실을 수 있는 래핑 박스 × 4. `Reserve` / `Unreserve`는 알바가 작업을 고를 때 쓴다.

  - 래핑 박스 (N5): `CountWrapFits`(정차 트럭들이 받을 수) · `GetWrapDemand`(더 가져와도 되는 수) · `ReserveWraps`.

- **연결**: `OutboundBay`(만들기 · 끝내기), `ShelfZone` · `WrapDoneZone` · `StaffTargeting`(수요), `BigOrder`(`CreateBig`).

#### BigOrder
[Orders/BigOrder.cs](../Scripts/Orders/BigOrder.cs)

- **역할**: 큰 주문 — 다음에 비는 상차 게이트를 맡아 두고 30초 전에 알린 뒤 1.6배 트럭이 2배 수량을 90초 동안 받는다. 다 실으면 값 1.5배 + 대방출 게이지 가득, 못 채우면 실은 만큼만 (벌 없음). **지금은 꺼 둠**(`CannonShow.bigEvents`, GDD 13.2).
- **동작**: 상차 칸이 비면 `OutboundBay`가 `Holds`를 묻고, 맡은 칸이면 `Take`가 주문을 줄 때까지 기다린다. `Expired`면 덜 채워도 떠난다. 알림 카드(누르면 그 칸으로) · 경광등 · 바닥 테두리(`StorageGauge`). Ticker로 돈다.
- **연결**: `CannonShow`가 붙이고 주입(`CannonShow.BigOrder`). `OrderService.BigQuantity`(트럭 단계 적재량의 2배), `CameraRig` · `Warehouse` · `GameManager`. 시간은 `BigOrder` 상수 `임시`.
- **주의**: 남은 상자를 든 상차 알바는 받을 트럭이 없으면 적재함에 되돌린다(`ShelfZone`).

### 7.4 Offline — 오프라인 수익

#### OfflineRewardService
[Offline/OfflineRewardService.cs](../Scripts/Offline/OfflineRewardService.cs)

- **지금은 꺼 둠**: 저장을 켰을 때만 만든다(`GameLifetimeScope`) — `NewGame`은 저장을 하지 않아 늘 없다.
- **역할**: 오프라인 수익 (GDD 16 — 백로그). 종료 상태를 저장하고, 돌아오면 `알바 몫 − 일급`을 팝업으로 보여 주고 받게 한다 (`Wallet.Add`).
- **동작**: 씬에 두지 않는다 — `CreateFor(scene)`로 만들어 등록한다. 앱이 뒤로 가거나 꺼질 때 `SaveSnapshot`(지금 명단의 하루 수익 · 하루 일급 + 종료 시각, PlayerPrefs `APC.Offline.Snapshot`), 돌아오면 `ClaimAsync`(지금 시각 → `OfflineFormula` → 스냅샷 삭제 → `OnRewardReady`), 팝업의 [받기]가 `AcceptReward(배수)`(광고 2배). 하루 길이는 `EconomyConfig.dayLengthSeconds`.
- **연결**: `EconomyConfig` '오프라인 수익' 칸, `StaffRules.GetWage`, `StaffService.Workers`. 팝업은 `OfflineRewardPopup`.
- **주의**: 스냅샷은 지급 **전에** 지워 두 번 받지 않는다. 서버 시계 방식은 시각을 못 받으면 스냅샷을 남겨 다음 복귀 때 다시 시도한다. Windows 빌드는 `runInBackground`라 포커스를 잃어도 Pause가 오지 않는다 — PC에선 종료 → 재실행과 디버그로 시험한다.

#### OfflineClocks
[Offline/OfflineClocks.cs](../Scripts/Offline/OfflineClocks.cs)

- **역할**: `IOfflineClock` — `DeviceClock`(기기 시계, 조작할 수 있음) · `GameServerClock`(게임 서버 시각, 기본).
- **동작**: `GameServerClock`은 `IServerClock`(지금은 뒤끝)에서 받은 시각 + 응답 시간 절반을 `realtimeSinceStartup`에 묶어 둔다 — 실행 중 기기 시계를 바꿔도 틀어지지 않는다. `TryGetNow`는 네트워크 없이 바로(종료 저장용), `FetchNowAsync`는 새로 받아 온다(복귀 정산용).

### 7.5 Controls — 입력

#### PointerInput
[Controls/PointerInput.cs](../Scripts/Controls/PointerInput.cs)

- **역할**: 터치와 마우스를 하나의 목록(`Active`)으로 읽는다. 입력은 **이것만 통해서** 읽는다.
- **동작**: 지금 닿은 손가락이 있으면 터치, 없으면 마우스 왼쪽 버튼을 손가락 1개(id −1)로 본다. 터치스크린 장치 유무로 고르지 않는다 (장치가 잡혀 있어도 마우스가 무시되지 않게). 한 프레임에 한 번만 갱신해 캐시한다. 좌표가 NaN · 무한이면 그 입력은 버린다 (에디터에서 `FloatingJoystick`이 NaN 위치로 오류).
- **주의**: Input System의 `TouchSimulation`은 에디터 개인 설정에 따라 꺼지므로 쓰지 않는다.

#### UiHitTest
[Controls/UiHitTest.cs](../Scripts/Controls/UiHitTest.cs)

- **역할**: 화면 좌표가 UI 위인지 판정. UI 위에서 시작한 터치는 조이스틱과 카메라가 무시한다.
- **동작**: uGUI `EventSystem.RaycastAll` + 디버그 메뉴(IMGUI) 영역. **`raycastTarget`이 꺼진 Image는 잡히지 않는다** — 버튼 Image는 켜 둔다.

#### StaffDragger
[Controls/StaffDragger.cs](../Scripts/Controls/StaffDragger.cs)

- **역할**: 알바 끌어다 배치 (GDD 10.3). 놓은 **건물 = 직무**. 짧게 탭하면 정보 시트(`StaffTaps.Tap`).
- **잡기**: 알바(화면 위치 60px 안)를 0.35초 꾹 누르면 잡는다 — 누르는 동안 머리 위 노란 링이 찬다. 20px 넘게 움직이거나 떼면 취소(그동안 손가락은 화면 이동 · 조이스틱이 쓴다). 내 캐릭터가 더 가까우면 알바를 고르지 않는다. 날아오는 중인 알바 · 퇴근한 알바는 못 잡는다. 값 `임시`.
- **끌기**: `lastGround` = 손가락 바로 아래 바닥 = 놓을 자리. 알바는 화면에서 `LiftPx` 90 위에 떠 있다(손가락에 안 가리게). 놓을 수 있는 건물(`StaffService.RoleAt`이 있고 `FreeSeats` > 0)의 몸체를 `FloorMarks`에 초록으로, 손가락이 올라간 곳은 더 진하게 + 머리 위에 바뀔 직무 이름.
- **놓기**: 건물 몸체(`CenterRules.BodyOf`) 위면 `StaffService.AssignTo(worker, 건물)`, 교육장이면 `TrainingDesk.Ask`. 못 놓으면 제자리. 모형 속에 놓으면 `StaffNav.TrySnap`(반경 8m)으로 옆 바닥에 세운다.
- **화면 가장자리 이동**: 끄는 동안 매 프레임 `CameraRig.DragEdgePan(손가락)`, 놓기 · 취소 때 `EndDragPan`.
- **선반보다 앞**: 알바 · 자리 표시를 카메라 쪽으로 `PullToCamera` 30m 당긴다 — 직교 카메라라 화면 자리는 같다.
- **연결**: 링 · 직무 이름은 씬의 `StaffDragUI`. `[DefaultExecutionOrder(-50)]` — 같은 프레임에 조이스틱보다 먼저 손가락을 잡고, `FloatingJoystick` · `CameraRig`는 `ClaimsPointer`인 손가락을 건너뛴다.

#### FloatingJoystick
[Controls/FloatingJoystick.cs](../Scripts/Controls/FloatingJoystick.cs)

- **역할**: UI가 아닌 곳을 누르면 그 자리에 나타나는 조이스틱. `Value`(크기 0~1)를 낸다.
- **동작**: 누른 포인터 id를 붙잡고 따라간다. 반경은 1920×1080 기준 px(`joystickRadius`). 입력이 막힌 상태이거나 `InputEnabled = false`(자유 카메라)면 놓는다. `areaHeight`(캔버스 단위, 0 = 전체)를 넣으면 화면 아래 그 높이 안을 눌러야 나타난다 — 잡은 뒤에는 밖으로 끌어도 유지. `NewGame` = 640.

### 7.6 Cameras — 카메라

#### CameraRig
[Cameras/CameraRig.cs](../Scripts/Cameras/CameraRig.cs)

- **역할**: 쿼터뷰 카메라. `Main Camera`에 붙는다. 자유 카메라 화면 이동은 알바를 잡은 손가락(`StaffDragger.ClaimsPointer`)을 쓰지 않는다.
- **앞면 −50m**: 직교일 때 `nearClipPlane` = `OrthographicNear`(−50) — 카메라보다 앞 · 위로 나온 높은 선반이 잘려 검은 속이 보이던 것. `StaffDragger.PullToCamera`가 카메라 뒤까지 당기므로 짝.
- **동작**:

  - **추적 모드**: 초점이 플레이어를 `SmoothDamp`로 따라가고, 카메라는 초점에서 `pitch` · `yaw` · 거리만큼 떨어진다.

  - **튜토리얼 강조**: `Spotlight(point, zoom, duration)` = 초점을 대상으로 · 거리를 기본 × zoom으로 (unscaled, 멈춘 시간에도), 그동안 추적 안 함. `EndSpotlight` = 추적 복귀 (`ReturnToFollow`도 unscaled).

  - **자유 모드**: 한 손가락 드래그로 이동(손가락 아래 바닥 지점이 따라오게), 두 손가락 핀치나 마우스 휠로 줌.

  - 추적으로 돌아갈 때는 0.4초 동안 부드럽게 복귀한다. 알바 지켜보기를 그만두면(`Watch(null)`, 명찰 닫힘) 자유 모드였어도 추적으로 돌아온다.

- **주의**: `[ExecuteAlways]` — Play 전에도 config대로 플레이어를 비춘다. 값이 같으면 Transform을 건드리지 않아 씬이 수정된 것으로 표시되지 않는다. 조이스틱 방향 변환용 `Yaw`를 `PlayerMover`에 제공한다.
- **가상 빛** (최적화 2차 4.1): 씬 방향광의 색 × 세기(`.linear`) · 방향을 전역 `_APC_LightColor` · `_APC_ShadeDir`로 넣는다(Play 전에도, 시점 회전 `Quarter` 때 방향 다시) — `APC/Flat`(`_LAMBERT`) · `APC/Toon`이 읽는다. Play 중엔 방향광 컴포넌트를 **끈다**(어떤 셰이더도 안 읽음, 씬 파일은 그대로 — `BakedShadows`는 방향만 읽음).

### 7.7 Characters — 플레이어

#### PlayerMover
[Characters/PlayerMover.cs](../Scripts/Characters/PlayerMover.cs)

- **역할**: 조이스틱 입력으로 플레이어(CharacterController)를 움직인다.
- **동작**: 속도 = 입력 크기 × `PlayerUpgrades.MoveSpeed`(기본 `PlayerConfig.moveSpeed`), 방향은 카메라 Yaw 기준. 이동 전에 `ClampToSite`가 다음 위치가 열린 칸 안인지 확인하고, 막히면 X축 또는 Z축 한쪽으로만 움직여 벽을 따라 미끄러진다. 중력 처리 포함.
- **든 물건 벽 뚫림 막기**: 벽까지 지키는 거리 = 몸(`controller.radius` 0.4)과 `CarryReach`(든 상자 렌더러가 몸 중심에서 수평으로 가장 멀리 닿는 거리) 중 큰 것 + `PlayerConfig.wallClearance`. 방향 없는 원이라 벽 앞에서 돌아도 안 뚫린다. 이미 그 안쪽이면(벽 옆에서 집음 · 업그레이드) 지금보다 더 다가가지 못하게만 막는다.
- **벽 거리 기반**: 벽은 콜라이더 없이 이 거리 검사로만 막는다(물리 부하 없음). 소품 콜라이더에 비벼 `CharacterController`가 옆으로 밀어내는 경우는 이동 뒤 `KeepOffWalls`가 되돌린다.
- **주의**: 몸이 이미 칸 밖에 있으면(순간이동 등) 돌아올 수 있게 막지 않는다. 상자가 날아오는 중(점프 연출)에는 아직 몸 가까이에 있어 덜 막는다. 알바(네비메시)는 해당 없음. `MoveAmount` · `IsRunning`은 애니메이션용이다.

#### PlayerSetup
[Characters/PlayerSetup.cs](../Scripts/Characters/PlayerSetup.cs)

- **역할**: `PlayerConfig` 값을 `CarryStack`(최대 적재 = `PlayerUpgrades.Capacity`, 단계가 오르면 다시 넣음)과 `Interactor`(집기 간격, 대기 시간)에 넣는다. 알바는 `StaffWorker`가 같은 컴포넌트에 스탯 기반 값을 넣는다.
- **동작**: 적재 단계가 오르면 `CarryStack.SetCapacity`만 다시 넣는다. 작업 고정 · 전환 쿨타임(GDD 5.4)도 여기서 켠다(플레이어만). 플레이어 크기 배율(`CenterSizeConfig`)은 `SizedModel`로 붙인다. 적재 도구(구루마 · 롤테이너)는 안 쓴다 — 씬에 모델은 남아 있고 `Start`에서 늘 끈다.

#### CharacterAnimator
[Characters/CharacterAnimator.cs](../Scripts/Characters/CharacterAnimator.cs)

- **역할**: 캐릭터 모델 애니 (플레이어 = Animator, 알바 = 구운 애니 `BoneSkin`). 상태 = 빈손 `idle` / `walk`, 들기 `carry_idle` / `carry_move`, 끌려가는 중 `handling`(`UseHandling`), 직접 수리 `packing`(`UsePacking`). 끌려가기가 가장 먼저, 수리가 그다음.
- **박자**: `Stride`(초) 지점부터 클립을 튼다. `StaffWorker`가 알바마다 0 ~ 1초로 무작위 — 여럿이 걸어도 발이 안 맞는다.
- **동작**: `Ticker` Late에서 위치 변화로 실제 속도를 재고(`moveThreshold` 0.15 m/s), 상태가 바뀔 때만 이어 붙인다(0.12초). 켜진 모델의 것을 찾는다(알바 코스튬 교체 대응). 팝업으로 멈춘 동안은 그대로.
- **연결**: `stack`(`CarryStack`), 컨트롤러 `Assets/Art/Model/Ani/Character.controller`(상태 이름 = 클립 이름).

### 7.8 Interaction — 상호작용 존

#### Interactor
[Interaction/Interactor.cs](../Scripts/Interaction/Interactor.cs)

- **역할**: 존과 상호작용하는 주체 (플레이어, 알바). [3.1](#31-한-프레임의-상호작용)의 흐름을 실행한다.
- **동작**: 멈춤은 **위치 변화**로 판단하므로 조이스틱이든 네비메시든 같은 규칙이 적용된다. `IsStill`(이번 프레임 멈춤), `IsReady`(대기 시간 이상 멈춤), `ReadyProgress`(0~1, 바닥 색 표시용). 상호작용 조건이 깨지면 `TransferTimer`를 간격만큼 채워 둬서, 다시 시작할 때 첫 1개는 바로 옮긴다. 지금 존 = `InteractionZone.FindAt`, 단 알바(`RestrictToTarget`)는 `Target`이 그 자리를 덮으면 `Target` 먼저 (존이 겹친 곳의 작업 자리에서 이웃 선반 존에 잡혀 영영 못 내려놓았음).
- **연결**: `CarryStack` 참조 필요. `Registry<Interactor>`로 모든 interactor를 셀 수 있다.
- **플레이어 규칙** (`ConfigureRules(taskLock, switchCooldown)`, PlayerSetup이 켬, 알바는 끔):

  - `Worked`(event): 일 1번(집기 · 내려놓기 = 1). 알바가 스트레스로 받는다.

  - `Accuracy`: 분류 정확도 % — 플레이어 100, 알바는 스탯 정확도.

  - `CanTransfer(drop)` / `NotifyTransfer(drop)`: 내려놓기 ↔ 집기를 바꿀 때 `switchCooldown`(0.5초) 동안 막는다.

  - `CanPickOrigin(origin)`: **작업 고정** — 들고 있는 화물이 모두 그 출처일 때만 더 집는다 (손이 비면 무엇이든).

- **알바 규칙** (알바는 `ConfigureRules`를 부르지 않는다):

  - `RestrictToTarget` + `Target`: `Target` 존에서만 상호작용한다. 지나가거나 기다리다 걸린 다른 존은 무시하고 바닥 색도 밝히지 않는다.

  - `AllowDrop` / `AllowPick`: 작업 종류에 맞춰 끈다 (예: 하차 알바는 팔레트에서 집지 않음). `CanTransfer`에서 확인한다.

  - `OwnReservation` · `Reserved(존, 품목)`: 알바가 그 존에 잡아 둔 예약 수(트럭 예약은 품목 무관, 대상 존이 아니면 0). 존이 내줄 때 남의 예약만 빼도록 더한다. 플레이어는 null → 0.

  - `PutsBack`: 기차에 못 실은 상자를 집은 자리에 되돌려 놓는 중. `Wraps`: 래핑 알바. `Pace`: 수리 · 래핑 속도 배율(지치면 느림).

#### FloorMarks
[Interaction/FloorMarks.cs](../Scripts/Interaction/FloorMarks.cs)

- **역할**: 바닥 사각 표시(옅은 칠 + 진한 테두리) 메시 하나. 선반 상호작용 자리 · 알바를 끄는 동안 놓을 자리.
- **동작**: `Create(부모, 재질, 가까울 때만 보일 사람)` → `Clear` · `Add(Rect, 색, 칠 진하기)` · `Apply`. 사각형은 부모 로컬 XZ, 높이 0.06m. 재질 = `LogisticsConfig.OverlayMaterial`(정점 색).
- **연결**: `ShelfZone`(한 번 그림), `StaffDragger`(끄는 동안 매 프레임).

#### InteractionZone (추상)
[Interaction/InteractionZone.cs](../Scripts/Interaction/InteractionZone.cs)

- **역할**: 모든 존의 바탕. 영역(`size`, 루트 기준 XZ 사각형), 안에 있는 interactor 목록, 바닥 색 표시, 작업 지점(`Slots`, 자식 `WorkSlot`). 켜진 존 목록은 `Registry<InteractionZone>`.
- **동작**: `FindAt(목록, 위치)`는 등록된 존을 순서대로 보고 처음 맞는 것을 돌려준다 — 존 바닥 사각형(`WorldRect`)은 프레임마다 한 번만 계산한다. 바닥 색은 `FloorProgress`에 따라 idle → active로 바뀐다 (`MaterialPropertyBlock`으로 재질 복사 없이).
- **하위 클래스가 정하는 것**: `Tick`(필수), `WaitsForReadyDelay`, `FloorProgress`, `AlwaysUpdates`(사람이 없어도 돌아야 하면 true), `OnExit`.
- **바닥 사각형**: `WorldRect`, `FootprintRect(transform, half)`(로컬 사각형 → 월드, 회전은 90° 단위).
- **주의**: 루트 크기(scale)는 1로 둔다. `OnEnable`/`OnDisable`/`Update`를 덮어쓸 때는 `base.` 호출을 잊지 않는다.
- **바닥 판 없음**: 확장 발판 말고는 `floor`가 비어 있고 영역은 **에디터 기즈모**(노란 선 상자, `OnDrawGizmos`)로만 보인다.

#### CargoZone (추상)
[Interaction/CargoZone.cs](../Scripts/Interaction/CargoZone.cs)

- **역할**: 화물을 간격마다 1개씩 옮기는 존. **내려놓기가 집기보다 우선**이다.
- **하위 클래스가 정하는 것**: `CanReceive`(받을 수 있나) / `Receive`(받아서 보관) / `TryGive`(줄 화물 꺼내기) / **`GiveOrigin`(주는 화물의 출처 — 작업 고정 확인용, 주는 존은 꼭 지정)**. 받기만 하는 존은 `TryGive`를, 주기만 하는 존은 `CanReceive`를 덮어쓰지 않으면 된다.
- **되돌려놓기 핑퐁 막기**: `TryTransfer` — 이 칸에서 집은 뒤(`Interactor.PickedHere`)에는 `GiveOrigin` 상자를 다시 내려놓지 않고, 되돌려 놓은 뒤(`ReturnedHere`)에는 다시 집지 않는다. 두 표시는 `Interactor.SetZone`에서 다른 칸으로 옮길 때 지운다. 되돌려 받는 조건은 `StorageZone` · `ShelfZone`의 `CanReceive`(`Cargo.TakenFrom`이 그 팔레트 · 선반).
- **플레이어 규칙**: 내려놓기 · 집기 전에 `Interactor.CanTransfer`(전환 쿨타임), 집기 전에 `Interactor.CanPickOrigin(GiveOrigin)`(작업 고정)을 확인한다.
- **고장이면 수리 먼저**: `Repair`(그 존이 넣고 꺼내는 보관함의 수리)가 고장이면 옮기기 대신 `StorageRepair.Tick`. 옮길 것이 없을 때 서서 하는 일은 `Work`(래핑).
- **알바 판단용**: `CanReceiveAny(who)`(들고 있는 것 중 받을 것이 있나), `virtual HasCargoFor(who)`(줄 것이 있나 — 꺼내지 않고 확인만). 하위 클래스는 `HasCargoFor`를 구현한다.
- **알림**: 화물을 들고 하나도 못 내려놓으면 `virtual OnNothingDropped(who)`를 부른다. `Notice`(가득 — 느낌표) · `NoticeCannotDrop`(넣을 수 없음) 그림은 플레이어에게만, 존마다 1.5초에 한 번 `FloatingNotice`.
- **주의**: `Receive`에서는 화물이 이미 스택에서 빠진 상태다. 날아가는 연출은 받는 쪽(`CargoPile.Add`, `CarryStack.TryAdd`)이 한다.

#### WorkSlot
[Interaction/WorkSlot.cs](../Scripts/Interaction/WorkSlot.cs)

- **역할**: 알바 **서는 위치 후보** (예약 없음). 존 프리팹 안에 1~5개 둔다. 알바는 후보 중 다른 알바가 가장 적은 곳(같으면 가까운 곳)에 서고, 모두 차 있으면 존 안에서 비켜 선다(`StaffWaitSpot`). 자리가 없다고 일을 못 하지 않는다.
- **동작**: 데이터 없음 — 위치만. 화면에는 보이지 않고 Scene 뷰 기즈모로만 보인다.
- **연결**: `InteractionZone.Slots`로 찾는다. 알바만 쓴다.
- **주의**: 존 사각형 안에 둬야 한다 (알바가 서면 그 존이 잡히도록). 플레이어는 슬롯과 무관하다.

#### GaugeZone (추상)
[Interaction/GaugeZone.cs](../Scripts/Interaction/GaugeZone.cs)

- **역할**: 멈춰 있으면 게이지가 차고, 다 차면 `OnCompleted`를 한 번 부르는 존. 구매 발판(`PurchasePad`)과 [레일 그리기] 자리(`RailDrawZone`)가 상속한다.
- **동작**: `Progress`(0~1). 움직이거나 나가면 멈추고 진행도는 유지된다. 처음부터 다시 하려면 `ResetGauge`.
- **덮어쓸 수 있는 것**: `Advance`(진행 계산 — 구매 패드는 넣은 돈만큼 진행), `CanProgress`, `Duration`(코드에서 config 값으로 설정).
- **주의**: 다 찬 뒤에는 `ResetGauge` 전까지 다시 완료되지 않는다. 여럿이 서 있어도 **한 프레임에 한 번만** 진행한다 (플레이어 + 알바 = 1배).

#### PurchasePad (추상)
[Interaction/PurchasePad.cs](../Scripts/Interaction/PurchasePad.cs)

- **역할**: 돈을 넣어 여는 발판의 바탕 (GDD 4.4). 하위 클래스는 `ExpansionPad` 하나. `GaugeZone`을 상속해 **진행도 = 낸 금액 / 비용**으로 바꾼 것.
- **동작**: 멈춰 서 있으면 금액과 관계없이 전액이 `padFillDuration`(1.5초)에 들어가는 빠르기로 `Wallet.SpendUpTo`를 부른다. 모자라면 가진 만큼만 내고 멈추며 낸 금액은 유지된다. 다 차면 `OnPurchased` → 작아지며 사라짐. 서 있지 않고 버튼으로 넣는 길은 `PayAll`(`LockedAreaPopup`). 돈이 들어가는 동안 `bounceTarget`이 통통 튀고 몸에서 `moneyPrefab`이 포물선으로 빨려 들어간다.
- **하위 클래스가 정하는 것**: `SetupPad(이름, 비용)` 호출, `OnPurchased`(시설 생성 · 해금 등).
- **주의**: `CashCollector`가 있는 대상(플레이어)만 돈을 낸다.

#### GaugeRingView
[Interaction/GaugeRingView.cs](../Scripts/Interaction/GaugeRingView.cs)

- **역할**: 게이지 존 바닥의 원형 게이지. `Progress`를 구독해 Image `fillAmount`에 반영한다. **확장 발판만 쓴다** (나머지는 `HeadGaugeBar`).

#### HeadGaugeBar
[Interaction/HeadGaugeBar.cs](../Scripts/Interaction/HeadGaugeBar.cs)

- **역할**: 머리 위 가로 게이지 막대. 씬 Player에 붙고 자식 `HeadGauge`(월드 캔버스, y 1.9, 1.2 × 0.18m, `Fill` = Filled · Horizontal)를 쓴다.
- **동작**: `Interactor.CurrentZone`이 `GaugeZone`(구매 발판 제외)이고 진행도가 0~1 사이일 때만 켜고, 매 프레임 카메라 쪽을 본다.
- **주의**: 알바 머리 위에는 없다 (플레이어만).

### 7.9 Logistics — 물류

#### Cargo
[Logistics/Cargo.cs](../Scripts/Logistics/Cargo.cs)

- **역할**: 화물 1개. 품목(`Item`), 상태(`State`: Normal / Gold(황금 트럭 금덩이) / Wrapped(래핑 박스)), 출처(`Origin`: None / Truck / Storage / Shelf / Unscanned(하차 팔레트에서 집은 분류 전 상자) / 래핑으로 가는 상자), `Home`(트럭에서 꺼낸 화물이 가야 할 하차 팔레트), 래핑 박스의 `Boxes`(안에 든 수) · `HandSlots`(손에서 차지하는 칸).
- **동작**: 루트는 위치 이동(DOTween), 자식 `Visual`은 흔들림 · 펀치만 받는다. 상태에 맞는 모델(일반 = `Item.BoxModel`, 분류 전 = `LogisticsConfig`의 캡슐, 금 = `goldModel`)을 `Visual` 아래에 처음 한 번 만들고 켜고 끈다 — 풀에서 다시 써도 그대로. `HeightScale` = 모델 높이 / `CarryConfig.BoxHeight`.
- **분류 전 상자**: `MarkUnsorted(item)` = 하차 때 색을 정하고 `Unsorted` 표시. `Reveal(item)` = 분류됨 — 색은 바로, 겉모습은 다음 프레임에 팝과 함께.
- **펀치**: `Punch(amount, duration)` = `Visual`을 기본 크기로 되돌린 뒤 통 튀기. 분류 · 쌓기가 모두 이걸 쓴다 — 펀치끼리 겹쳐 부푼 크기에 멈추지 않게.
- **데이터**: 값은 `CargoInfo info` 하나에 — `Info`(ref readonly)로 내주고 속성은 그 필드를 읽고 쓴다. 더미에서 꺼낼 때 값을 넣고 모양을 맞춘다.
- **주의**: **`Instantiate`/`Destroy` 하지 않는다.** 주입받은 `CargoPool`의 `Spawn`으로 꺼내고 `Release`로 돌려준다. 반환 시 트윈 · 상태 · Origin이 모두 초기화된다.

#### CargoPool
[Logistics/CargoPool.cs](../Scripts/Logistics/CargoPool.cs)

- **역할**: 화물 오브젝트 풀 (Unity `ObjectPool`). 시작할 때 40개를 미리 만든다.
- **동작**: `Spawn(item, state, parent, localPosition)`.

#### CarriedIndex
[Logistics/CarriedIndex.cs](../Scripts/Logistics/CarriedIndex.cs)

- **역할**: 플레이어 · 알바가 손에 든 화물 집계 (씬 상태 객체). 알바 판단마다 스택을 다시 세지 않게 한 번 세어 둔다. 플레이어가 든 상자는 세지 않는다(`RestrictToTarget` = 알바만) — 세면 선반 빈자리 · 상차 수요가 그만큼 찬 것으로 잡혀 알바가 멈췄다.
- **동작**: `Count(item, origin)`(→ `Warehouse.CountCarried`), `Unsorted`(→ `SharedStorage.ScanAllowance`), `TruckCargoHeadingTo(storage)`(→ `TruckPickupZone`), `Wrapped(item)`(래핑 박스). 플레이어가 든 것은 따로 `HeldByPlayer` · `WrappedByPlayer`. `CarryStack.Version` 또는 프레임이 바뀌면 다시 센다.
- **주의**: 기차에 실린 화물은 세지 않는다(부르는 쪽이 더함). 스택 안 화물의 `Item` · `Origin` · `Home` · `State`를 들고 있는 동안 바꾸면 같은 프레임 안에서는 반영이 안 된다 — 지금은 모두 스택에 넣기 전에 정한다.

#### CarryStack
[Logistics/CarryStack.cs](../Scripts/Logistics/CarryStack.cs)

- **역할**: 운반 스택. 플레이어와 알바가 같이 쓴다. 품목이 섞여도 된다. 바닥(`anchor`)은 손 바로 위(큰 머리를 피해 앞으로). 찬 칸 수 = `Load` — 래핑 박스는 2칸.
- **동작**:

  - static `Version`: 어느 스택이든 화물이 들어오거나 나가거나 스택이 켜지고 꺼지면 +1 (`CarriedIndex`가 다시 셈)

  - `UseAnchor(새 바닥)`: 든 상자를 새 바닥으로 옮겨 다시 쌓는다

  - `TryAdd(cargo)`: 포물선으로 날아와 맨 위에 착지. 칸 높이 = 아래 화물들의 `HeightScale × BoxHeight` 합. `Fits(칸)` = 그만큼 더 들 수 있나(빈손이면 늘 1개는 든다)

  - `TakeTopMatching(조건)`: 위에서부터 조건에 맞는 화물을 빼고, 위 상자들을 내려앉힘

  - 매 프레임 관성 기울기: 이동 반대쪽으로 기울고 스프링으로 돌아옴. 층 i 오프셋 = 기울기 × `CarryConfig.LeanFactor(i)`((i + 1) × `leanCurve`) — 많이 쌓을수록 곡선으로 더 휜다. `tiltAlongCurve`면 상자 `Visual`이 아래 상자에서 이어진 방향으로 기운다 (뺄 때 회전 되돌림).

  - 넣고 뺄 때 출렁 연출

- **연결**: `Count` · `Capacity`를 `CarryMaxIndicator`가 구독한다.
- **주의**: `anchor`는 출렁 연출로 크기가 바뀌므로 다른 오브젝트를 자식으로 두지 않는다. `anchor`의 월드 크기는 늘 1이어야 한다(들쭉날쭉한 상자 크기 막기).

#### CarryMaxIndicator
[Logistics/CarryMaxIndicator.cs](../Scripts/Logistics/CarryMaxIndicator.cs)

- **역할**: 스택이 가득 차면 **머리 위**(`headHeight` 2.2m, 상자 수와 상관없이)에 MAX 그림을 띄우고 맥박처럼 커졌다 작아진다. `label` = 아무 `Component` — 지금은 씬 Player `MaxIcon`(루트, 연출로 1배 기준) / 자식 `Sprite`(SpriteRenderer, 높이 1.3m).
- **주의**: 머리 위 그대로면 든 상자에 가려서, 카메라 쪽으로 `towardCamera` 5m 당겨 상자보다 앞에 그린다 (화면 위치는 거의 그대로). `sideOffset`(화면 옆으로 비키기)은 0 (`임시`).

#### CargoPile
[Logistics/CargoPile.cs](../Scripts/Logistics/CargoPile.cs)

- **역할**: 시설에 쌓인 화물 목록 + 배치 연출 (MonoBehaviour 아님). `SharedStorage`와 `Shelf`가 쓴다.
- **경계**: `Cargo` GameObject = 날아오는 중 · 손에 든(`CarryStack`) · 기차에 실린 · 넘침으로 흩어지는 중. 더미에 앉은 상자 = 데이터(`CargoPile`), 그리기 = `CargoRenderer`.
- **동작**: `Add`는 포물선으로 자기 칸에 착지, `RemoveAt`은 뒤 화물들을 앞 칸으로 당긴다. 칸 위치는 생성자에 넘긴 함수가 정한다. 튀는 높이 · 비행 시간 설정(`CarryConfig`)도 생성자의 함수로 쓸 때 읽는다(일반 클래스라 주입을 못 받음). `Swallow`면 기계가 삼킨 것처럼 안 그린다(분류기).
- **VisibleMax**: 0보다 크면 그 순번부터 그리지 않는다(선반 칸 밖 · 작업대 한 줄 탑). 개수 · 집기는 그대로.

#### CargoInfo
[Logistics/CargoInfo.cs](../Scripts/Logistics/CargoInfo.cs)

- **역할**: 상자 하나의 값(struct) — `Item` · `State` · `Origin` · `Unsorted` · `Home` · `LandedAt` · `TakenFrom` · `RodeTrain` · `District`(기차로 내릴 구역). `Cargo`와 `CargoPile` 칸이 같이 쓴다.
- **연결**: `SharedStorage.CanAccept` · `CanGive`는 `in CargoInfo`를 받는다 — 상자가 GameObject든 데이터든 같은 판정.

#### CargoRenderer
[Logistics/CargoRenderer.cs](../Scripts/Logistics/CargoRenderer.cs)

- **역할**: 더미에 앉은 상자를 `Graphics.RenderMeshInstanced`로 그린다. 그릴 묶음 = `ICargoDrawn`(`CargoPile`, `CargoPool.Drawn`에 스스로 등록). VContainer 엔트리 포인트(`ILateTickable`, `GameLifetimeScope`).
- **동작**: 생김새 = (품목, 상태)마다 풀 `Cargo`를 한 번 꺼내 켜진 `MeshRenderer`의 메시 · 재질 · 로컬 행렬을 읽고 반납. 더미마다 묶음별 행렬 캐시(`PileCache`)를 두고 `Version`이 바뀌거나 연출 중일 때만 다시 계산한다. 1023개씩 끊어 그린다.
- **연결**: `CargoPool.Drawn`(묶음 목록), `ICargoDrawn.ForEachDrawn`(GameObject가 맡은 상자 · 숨은 칸 제외).
- **주의**: 프레임 할당 0B — 묶음 배열은 `PileCache.LookGroups`(모양마다 하나)에 두고 다시 쓴다. 상자 모델을 바꾸면 Play를 다시 시작해야 Look이 새로 읽힘(캐시). **상자 재질 에셋은 GPU Instancing을 켠다** — Graphics 설정 Instancing Variants = Strip Unused라 에셋이 꺼져 있으면 빌드에 인스턴싱 변형이 빠져 기기에서 쌓인 상자가 안 보인다(에디터는 보임). `Tests/EditMode/CargoMaterialTests`가 지킴.

#### CargoGizmos
[Logistics/CargoGizmos.cs](../Scripts/Logistics/CargoGizmos.cs)

- **역할**: 쌓이는 자리를 씬 뷰 기즈모로. `DrawSlots(root, 칸 위치 함수, 개수, 색, 크기)` — 칸 바닥 중앙마다 와이어 박스, 첫 칸은 채움. `SharedStorage`(노랑, 2층 · 실행 중 용량) · `Shelf`(하늘, 2단 · 실행 중 용량) 이 `OnDrawGizmos`에서 부른다. 모듈 프리팹을 열면 보인다.

#### SharedStorage
[Logistics/SharedStorage.cs](../Scripts/Logistics/SharedStorage.cs)

- **역할**: 보관 더미. `kind`(`StorageKind`)로 쓰임이 갈린다 — **Pallet**(하차 팔레트: 이 게이트 트럭에서 꺼낸 분류 전 상자), **Scan**(분류기 · 분류 작업대 입구: 분류 전 상자), **Sorted**(색 라인: 분류된 한 색, 선반 빈자리만큼 준다). **enum 숫자 고정**(0 · 6 · 7) — 프리팹에 int로 저장되므로 끼워 넣지 않는다.
- **넣기**: `CanAccept`(kind별 조건 + 빈자리) → `Store`. 최대 = 정량(`Limit`) — 선반과 달리 넘치지도 터지지도 않는다(GDD 7.2). 플레이어 · 되돌려 놓는 알바는 `CanTakeBack` → `PutBack`.
- **꺼내기**: `TakeForShelves(who, zone)` = 선반에 갈 자리가 있는 품목만, 최근에 들어온 것부터. 하차 팔레트는 분류기 쪽 자리가 있을 때만 준다(`ScanAllowance`). 꺼내지 않고 확인만 = `HasCargoForShelves`. 플레이어는 정차한 트럭에 바로 실을 상자도 집을 수 있다(`LoadsDirect`).
- **얼마나 내줄까** (`ShelfAllowance(item)`): 선반 빈자리 − 들고 가는 수 − 알바 예약 − 선반에서 꺼내 들고 있는 상차용 상자 수. 플레이어는 알바 예약을 빼지 않는다(`ShelfAllowanceFor`) — 빈 선반을 두고 '가득'이 뜨지 않게.
- **상자 예약**: `ReserveBoxes` · `UnreserveBoxes`(품목별) — 같은 상자에 여러 명이 몰려가지 않게. `PlanForShelves(max, plan)`은 지금 집으면 선반에 갈 수를 센다.
- **분류**: `SortOne` = 분류 전 상자 1개를 그 색 라인으로(나중에 온 것부터). `BlockedItem` = 제 색 자리가 가득 차 못 나가는 첫 색. `FeedMachine` = 분류기처럼 투입구로 삼켰다가 문에서 내보내는 연출.
- **들어올 색**: static `PickInboundItem(bays, database)` — 상차 게이트가 놓인 색 중 가중치로(GDD 6.2).
- **구덩이**: 하차 팔레트는 상자가 쏟아져 쌓인 모양 — 쌓일 자리 · 회전을 시작할 때 한 번만 정한다(물리 계산 없음). 크기 배율은 `CenterSizeConfig`.
- **연결**: `StorageZone`으로 넣고 꺼낸다. `Registry<SharedStorage>`에 스스로 등록한다.

#### IScanStation
[Logistics/IScanStation.cs](../Scripts/Logistics/IScanStation.cs)

- **역할**: 알바가 가서 서는 작업 자리 인터페이스 — 래핑 건물의 `WrapZone`이 쓴다.

#### StorageZone
[Logistics/StorageZone.cs](../Scripts/Logistics/StorageZone.cs)

- **역할**: 보관 더미(`SharedStorage`) 둘레 존. **내려놓기 먼저**(`CanAccept`/`Store`), 내려놓을 것이 없으면 선반에 갈 화물을 집는다(`TakeForShelves`). 주는 화물의 출처는 하차 팔레트 = `Unscanned`, 그 밖 = `Storage`.
- **알바 확인**: `HasCargoFor`(집기 전에), 고장이면 `Repair`.

#### Shelf
[Logistics/Shelf.cs](../Scripts/Logistics/Shelf.cs)

- **역할**: **선반 오브젝트 하나의 보관함** (GDD 7.4). 바로 아래 자식 선반 모델(`ShelfModel`)에 상자가 올라가고 수량(`3/6`)이 뜬다. 둘레 `ShelfZone`으로 넣고 꺼낸다.
- **동작**: `Setup(item, capacity)`, `Store`, `TakeOne`(마지막에 넣은 상자), `TakeReady`(그 색 상자, 상차용), `HasSpace` · `FreeSpace` · `CountReady`. 단계(`Stage`, 1부터)마다 용량이 는다(`CapacityAt`) — 모양 · 상자는 그대로. 실제로 넣을 수 있는 최대는 `Limit` = 정량 × `ShelfOverfillRatio`.
- **보이는 만큼만**: 제자리 칸 수(`ShelfModel.NaturalSlots`)까지만 그리고, 넘는 상자는 데이터로만 두었다가 앞 칸이 비면 당겨져 보인다.
- **용량 글자**: 카메라 쪽으로 `LabelPull` 14m 당긴다 — 앞에 있는 높은 선반에 가리지 않게. 높이는 `Billboard.SetHeight`.
- **연결**: 프리팹 `Assets/Prefabs/Objects/Shelf_Brown · Green · Blue · Purple`(뿌리 = `ShelfSlot` + `Shelf`, 자식 = 모델 · `Boxes` · `CountLabel` · `Zone`), 센터는 그 변형 `Full/Shelf_*_Full`. 터지면 `StorageOverflow` → `StorageRepair`.
- **주의**: 모델은 Shelf **바로 아래 자식**이어야 한다 — 칸 위치를 로컬 TRS로 계산한다(크기 0일 때도 맞게). `Boxes`는 Shelf 로컬 **원점**이어야 한다.

#### StorageOverflow
[Logistics/StorageOverflow.cs](../Scripts/Logistics/StorageOverflow.cs)

- **역할**: 선반이 넘쳐 터지는 것 (GDD 7.2 · 7.6). `SharedStorage` · `Shelf`가 Awake에서 `StorageOverflow.Attach`로 붙인다(프리팹 수정 없음).
- **동작**: 채움 비율이 `OverflowWarnRatio`(0.9) 이상이면 경고 표시. **터지는 것은 선반만** — 가득 찬 채 `OverflowBurstDelay`(20초) 지나면 부풀다가 사방으로 튕기고 연기가 난 뒤 고장(`StorageRepair.Break`). 덜 차면 시간은 처음부터. 팔레트 · 분류기는 표시만 하고 터지지 않는다.
- **주의**: 선반 뿌리는 배치가 옮기므로 흔들지 않고 자식만 흔든다. 멈춘 동안(timeScale 0)은 떨림도 타이머도 멈춘다.

#### RepairTag
[Logistics/RepairTag.cs](../Scripts/Logistics/RepairTag.cs)

- **역할**: 고장 난 선반 위 표시 (GDD 7.6) — 깜빡이는 경고 아이콘 / 렌치 + 진행 게이지.
- **동작**: `StorageRepair`가 `Show(꼭대기)` · `SetProgress(고치는 중, 비율, 남은 초)` · `Hide`를 부른다. 켜진 동안만 `Ticker` Late로 자리 · 크기를 맞춘다(`Billboards.PlaceTag`, `StressTag`와 같이 씀).
- **프리팹**: `Prefabs/UI/RepairTag`가 `Prefabs/Objects/Shelf_*` 4개 안에 꺼진 채 들어 있다(`Full/Shelf_*_Full`은 변형이라 따라온다). 새 선반 프리팹에는 `Shelf.repairTag` · `brokenOutline`(덮개, 선 순서) · `brokenFill`을 넣어야 뜬다.
- **테두리**: `StorageRepair`가 고장 동안 선반 렌더러 끝 슬롯에 재질 둘을 더했다가 뺀다 — `M_Outline_BrokenMask`(덮개: 몸통 자리에 스텐실 64) → `M_Outline_Broken`(선: 덮개 밖에만). 셰이더는 `APC/OutlineGroup` 하나, `OutlinePasses`의 OutlineOuter 패스에서 큐 순서로 그린다. 선반 프리팹의 `BrokenFill`(꺼진 상자)이 판 사이 · 두 짝 사이 틈을 막아 안쪽 선이 안 생긴다. 색 · 굵기는 `M_Outline_Broken`의 `_OuterColor` · `_OuterWidth`.

#### StorageRepair
[Logistics/StorageRepair.cs](../Scripts/Logistics/StorageRepair.cs)

- **역할**: 터진 보관함(팔레트 · 선반)의 고장 · 수리 (GDD 7.2). `StorageOverflow.Attach`가 함께 붙이고 `SharedStorage.Repair` · `Shelf.Repair`로 노출, 존은 `CargoZone.Repair`(StorageZone · ShelfZone이 재정의)로 찾는다.
- **동작**: `Break` = `SetBroken(true)`(용량 0) + 선반 모델 5~9° 기울기 · MPB `_BaseColor` 회색 · 글자 "수리 필요" 빨강. `CargoZone.Tick`이 고장이면 운반 대신 `Tick(who)` — 고치는 사람이 있으면 무시, 알바면 바로 `StartRepair`, 플레이어면 월드 캔버스 말풍선(`[₩비용 바로 수리]` → `Wallet.TrySpend` → `Fix(paid)` 반짝, `[직접 수리 N초]` → `StartRepair`). 수리 중 = `PlayerMover.Frozen` + 든 상자 숨김(`ShowCarried` — `Cargo.Visual` 끔, `StopRepair`에서 켬), 0.45초마다 두드림(모델 펀치 · 고치는 사람 끄덕임 · 연기 · "뚝딱"), 존을 벗어나면 멈춤, `RepairSeconds`면 `Fix`(되돌리고 `SetBroken(false)` · 연기 · "수리 완료!"). 공용 `Smoke(pos, scale, burst, emitTime)`.
- **연결**: 수치 `LogisticsConfig`의 `repairCost` · `repairSeconds` `임시`. 알바는 수리 직무만 `StaffWorker.TryRepair`(고장 · 고치는 사람 없음 · 다른 알바가 가는 중 아님 · 가장 가까운 것).
- **수리소** (N4): `CanFix` = 수리소가 있어야(없으면 `수리소가 필요해요`), 속도 = 작업대 · 크레인(`CenterConfig.workbenchRepair` · `craneRepair`, 더함) × `Interactor.Pace`(지치면 느림). 고장 난 동안 연기, 알림 `ToastKind.Broken`.
- **말풍선 자리**: 매 프레임 카메라 쪽으로 `Shelf.LabelPull`만큼 당긴다(화면 자리 · 누르기는 그대로) — 선반 팔에 단추가 가리지 않게.
- **주의**: 고장은 저장 안 함. 배치에서 빼면(Destroy) `OnDisable`이 목록 · 얼림 정리. 찌그러뜨리려면 메시가 읽기 가능해야 함 — `Box_Interaction.fbx` Read/Write 켬(꺼져 있으면 기울임 · 회색만). 말풍선 버튼 위 터치는 `UiHitTest`(EventSystem)가 막아 조이스틱 안 움직임.

#### ShelfModel
[Logistics/ShelfModel.cs](../Scripts/Logistics/ShelfModel.cs)

- **역할**: 선반 모델 하나. 모양 · 상자 칸 배치만 갖는다 (보관함 · 존 · 수량은 `Shelf`).
- **동작**: `SlotInParent(i)` = i번째 칸을 부모(Shelf) 로컬로. 한 단 = 가로 `boxesPerSide` × 세로 `boxRows`(0이면 정사각형), 다 차면 위 단. `Levels`(단 수)는 선반 단계마다 다르다.

#### ShelfZone
[Logistics/ShelfZone.cs](../Scripts/Logistics/ShelfZone.cs)

- **역할**: 선반 하나의 둘레 존 (GDD 7.4). **내려놓기 먼저** — 같은 품목, 팔레트 · 색 라인에서 집은 상자를 받고 Origin을 `Shelf`로 바꾼다. 내려놓을 것이 없으면 `OrderService.GetDemand(품목) > 0`일 때만 1개씩 꺼낸다 (GDD 7.5). 래핑 알바는 래핑 건물이 더 받을 만큼 꺼낸다(`WrapTarget`).
- **자리 표시**: `Start`에서 자식 `FloorMarks`로 존 크기만큼 흰 테두리 — 플레이어가 가까울 때만 보인다.
- **알림** (플레이어만): 이 색 상자를 들었는데 꽉 찼으면 '가득', 그 밖의 상자면 '넣을 수 없음'. 선반에서 꺼낸 상자(상차로 가는 중)는 안 센다.
- **분류 건너뛰기**: 플레이어는 하차 팔레트에서 집은 분류 전 상자(`Unscanned`)도 넣는다 — 넣을 때 `Reveal`.
- **주의**: 정차한 트럭이 없으면 수요가 0이라 집지 않는다.

#### ShelfSlot
[Logistics/ShelfSlot.cs](../Scripts/Logistics/ShelfSlot.cs)

- **역할**: **선반 오브젝트 뿌리**. 자기 색(품목) · 용량을 들고 있다가, 생기면(`Start`) 같은 오브젝트의 보관함(`Shelf`)을 `Warehouse.SetupShelf`로 설정 · 등록한다 → 어디에 놓이든 창고가 찾는다.
- **동작**: `item`(비우면 설정 안 함), `capacity`(0 = `LogisticsConfig.shelfCapacity`), `Occupant`(보관함).
- **주의**: 보관함이 없으면 경고만 낸다.

#### Warehouse
[Logistics/Warehouse.cs](../Scripts/Logistics/Warehouse.cs)

- **역할**: 창고 전체의 선반 목록과 재고 집계. 씬에 하나 (`Site/Logistics`).
- **동작**:

  - `SetupShelf(slot, shelf)`: 선반 보관함에 자리의 품목 · 용량을 넣고 목록에 등록한다 (팝 연출 — 배치 화면처럼 멈춘 동안에도 돌게 `SetUpdate(true)`). `Unregister(shelf)`는 선반이 사라질 때.

  - `RaiseShelfStage(shelf)`: 그 선반만 단계 +1 → 용량이 늘고 살짝 튄다. 돈 · 최대 확인은 부르는 쪽.

  - `NearestShelfWithSpace(item, from)`: 그 색 선반 중 빈자리 있는 가장 가까운 것.

  - `GetShelfFreeSpace(item)` · `GetShelfCount(item)`: 그 품목 선반들의 빈자리 합 · 올라간 수.

  - `CountCarried(item, origin)`: 플레이어 · 알바가 들고 있는 수 + 기차에 실린 수 (중복 운반 방지, 수요 계산). `CountWrapped(item)` = 알바가 든 래핑 박스.

  - `GetReservedShelfSpace(item)` · `ReserveShelfSpace` · `UnreserveShelfSpace`: 분류 알바가 채우러 가는 선반 빈자리 예약. 보관소가 그만큼 덜 내준다.

#### InboundTruck
[Logistics/InboundTruck.cs](../Scripts/Logistics/InboundTruck.cs)

- **역할**: 입고 트럭 1대. 실은 품목 목록과 남은 수량 표시만 가진다. 움직임은 `InboundBay`가 한다.
- **모델**: `LoadNormal`이 흰색 하차 트럭(트럭 단계)으로 갈아 끼운다 — 갈아 끼우기는 `TruckRig.SetModel`. 황금 트럭은 `GoldenTruckConfig`의 금 모델 · 반짝임.
- **풀**: `TruckPool`에서 꺼내 쓴다. `ResetForPool` = 실은 화물 · `Reserved` · `Company` · 황금(PropertyBlock 지움, 반짝임 오브젝트는 Destroy — 점광원은 삭제) 지우기. 모델은 다음 `Load`가 바꾼다.
- **동작**: `LoadNormal(count)` = 분류 전 상자 count개. `TakeCargo` = 뒷문 위치에 화물을 만들고 Origin = `Truck`. 하차 알바 예약: `Reserved`(집으러 오는 수), `Available`(= 남은 화물 − 예약), `Reserve(n)` · `Unreserve(n)`. 적재량 말풍선은 `LoadTags`가 `TagPoint`에 붙인다.

#### InboundBay
[Logistics/InboundBay.cs](../Scripts/Logistics/InboundBay.cs)

- **역할**: 하차 베이 1곳. 하차 게이트 오브젝트 안에 있다. [3.4](#34-하차-트럭-한-대)의 주차 · 출발을 코루틴으로 실행한다. 트럭 도착 · 색은 `InboundQueue`가 정한다.
- **칸 앞 줄 · 도로**: `LineSlot(i, spacing)` · `LineRotation` = 이 칸 대기 줄 자리(주차 방향 그대로, `spawnPoint`에서 바깥쪽 `lineOffset` 12m부터). 받은 트럭은 줄 맨 앞에서 도로를 건너 **후진으로 곧장** 주차(`TruckReverseDuration` 그대로 `임시`), 떠날 때 앞으로 나가 칸 앞 도로(`roadOffset` 4.8m)에서 왼쪽으로 꺾어 `exitDistance` 15m 가서 작아지며 사라진다.
- **황금 트럭**: 금은 `TruckPickupZone`이 쏟는다. 이 베이는 트럭이 빌 때까지 기다렸다가 보낸다. 떠난 트럭은 `TruckPool.Release`.
- **동작**: `InboundQueue.Request(this)` → `Receive(truck)`로 받을 때까지 대기. 꺼지면(`OnDisable`) 기다리는 목록에서 빠진다. `Storage` = 이 칸의 하차 팔레트(`Awake`에서 부모에서 찾음). 아무도 안 꺼낸 지 `InboundIdleSeconds`가 지나도 떠난다(`NotifyTaken`이 다시 셈).
- **연결**: `InboundQueue`(주입), `parkPoint`(주차 위치 · 방향), `spawnPoint`(주차 칸 바깥 끝 — 도로 · 줄을 여기서 잰다). `truckPrefab` 필드는 생성에 안 씀 (`InboundQueue`가 생성) — 기즈모가 `TruckRig.BackZ`를 읽는 데만 씀.
- **기즈모**: 빨간 선 · 점 = 주차한 트럭 뒷면 끝(`parkPoint` + 앞 × `BackZ` −2.2, 짐칸 문이 멈추는 곳), 주황 상자 = 차체(`Truck_White_Level2` 4.72 × 9.26m `임시`). 끝점을 옮기려면 `parkPoint`를 옮긴다 (줄 · 나가는 길은 `spawnPoint` 기준이라 그대로). 지금 뒷면 = 모듈 로컬 x −6.44 (모듈 끝 −6에서 0.44m 안쪽 벽에 붙음).
- **주의**: 트럭은 **베이 기준 로컬 좌표**로 움직인다 (`parkPoint` · `spawnPoint`는 베이 바로 아래 자식이어야 함). 게이트가 크기 0에서 커지는 중(`FacilityPop`)에도 맞게 — 월드 좌표를 쓰면 엉뚱한 곳에서 들어온다. `OutboundBay`도 같다.

#### InboundQueue
[Logistics/InboundQueue.cs](../Scripts/Logistics/InboundQueue.cs)

- **역할**: 하차 트럭 도착 (GDD 7.1). **첫 알바를 하차 게이트에 놓은 뒤부터** 게이트마다 1대씩 — 다 내리고 떠나면 그 자리는 트럭 단계의 돌아오는 시간(`LogisticsConfig.GetInboundReturn`) 뒤에 다시 온다. SiteGrid 오브젝트에 붙는다.
- **동작**: 비어 기다리는 게이트(`Request`)면 바로 넘기고, 아니면 그 게이트 앞 줄에 선다. 실리는 상자 수는 하차 트럭 단계(`PlayerUpgrades.UnloadStage`). `Returned`(트럭이 떠남) · `Cancel`(게이트가 사라짐 — 줄을 돌려보냄). 황금 트럭은 `GoldenTruckConfig`의 확률로(지금 0).
- **풀**: 트럭은 `TruckPool.Get`으로 꺼내고 떠나면 `TruckPool.Release`로 돌려준다.
- **주의**: 실행 코드에서 `Shader.Find`로 재질을 만들지 않는다 — 빌드에서 셰이더가 빠져 null 예외로 트럭이 안 나온다. 대기 자리 표시는 에셋 `markerMaterial`을 쓴다. 다음 트럭을 황금으로 = static `ForceGoldenNext`(디버그).

#### TruckPickupZone
[Logistics/TruckPickupZone.cs](../Scripts/Logistics/TruckPickupZone.cs)

- **역할**: 주차한 트럭 뒷문 앞의 집기 존. `bay.DockedTruck`에서 화물을 꺼낸다. 트럭이 없거나 이동 중이면 아무것도 안 준다.
- **동작** (GDD 7.2): `Room` = 하차 팔레트 빈자리 − 이 칸 트럭에서 꺼내 든 수 − 트럭 예약 → 팔레트에 놓을 자리가 있는 만큼만 준다. 플레이어가 막히면 트럭 위에 알림. 꺼낸 화물에 `Home = bay.Storage`를 넣는다. 알바는 자기 예약을 더해 본다(`Interactor.Reserved`).
- **금** (GDD 7.9): 황금 트럭이면 금을 이 존 바닥 `CargoPile`에 쏟는다 — 팔레트 칸 안 차지, 꺼내 들 수 없음. 마지막 덩이가 떨어진 뒤 반경 안의 누구든 하나씩 흡수 → `Wallet.Earn`. 값은 `GoldenTruckConfig`.

#### OutboundBay
[Logistics/OutboundBay.cs](../Scripts/Logistics/OutboundBay.cs)

- **역할**: 상차 베이 1곳. 상차 게이트 오브젝트 안에 있고, 게이트마다 색이 하나다(`Company` = 카탈로그 카드의 색). [3.5](#35-상차-트럭-한-대)의 트럭 부분을 코루틴으로 반복한다.
- **동작**: 트럭이 돌아와 있고 칸이 비면 `OrderService.CreateForTruck`으로 새 주문 → 트럭 · 후진 주차 → `MarkDocked` → 주문이 다 차면 마지막 상자가 들어갈 때까지 기다림 → **출발하는 순간** `Complete` → 돈을 게이트 앞 바닥에(`DroppedCash`) → 출발 → 색 · 단계마다 정해진 시간(`CompanyDefinition.GetOutboundReturn`) 뒤 다음 트럭. 하루가 바뀌어도 정차한 트럭은 다 실을 때까지 남는다.
- **연결**: `OrderService`, `DayService.CountShipment`, `TruckPool`, `parkPoint` · `spawnPoint`. 켜진 상차 칸은 `Registry<OutboundBay>`, 하차 칸은 `Registry<InboundBay>`. 큰 주문이 맡은 칸은 `BigOrder.Holds`가 막는다.

#### OutboundTruck
[Logistics/OutboundTruck.cs](../Scripts/Logistics/OutboundTruck.cs)

- **역할**: 출고 트럭 1대. 주문 1건을 맡고 실은 수 / 필요 수를 들고 있다 — 말풍선은 `UI.LoadTags` (GDD 11.2).
- **동작**: `Assign(order)`, `Receive(cargo)` — 주문에 기록하고 상자는 뒷문으로 날아 들어가 풀로 돌아간다. 단계별 싣는 간격이 지나야 다음 상자를 받는다(`ReadyToLoad`). 래핑 박스는 4개 분을 한 번에.
- **풀**: 주문 구독은 `AddTo(this)` 대신 필드로 들고 `Assign` · `ResetForPool` · `OnDestroy`에서 푼다(재사용 때 이전 주문 구독이 남지 않게).

#### TruckRig
[Logistics/TruckRig.cs](../Scripts/Logistics/TruckRig.cs)

- **역할**: 트럭 모델 갈아 끼우기 · 뒷문 · 바퀴. `InboundTruck` · `OutboundTruck` 프리팹 루트에 붙는다.
- **동작**: `SetModel(prefab)` = `modelRoot`(`Model`) 아래 모델을 켜고 끔(풀 트럭이라 한 번 만든 모델은 유지), 크기 `modelScale` 0.85, 재질 `modelMaterial`(M_Prop), 뒷면(로컬 −z 끝)을 `backZ` −2.2에 맞춤, 충돌체 삭제 → `Bind`. 모델 렌더러 `shadowCastingMode` = Off(구운 그림자에 찍히면 떠난 자리에 그림자가 남았다), 모델마다 트럭 로컬 바닥 크기 · 중심을 한 번 재 두고 `SetModel` 때 루트에 타원 블롭 그림자(차체 × 1.1 `임시`). `Bind`는 이름으로 `Left_Door` · `Right_Door` · `Wheel`을 찾아 닫힌 회전을 저장. `SetDoorsOpen(bool)` → 문을 수직축 ±`doorAngle`(95°)로 `doorDuration`(0.5초) 동안 SmoothStep. 바퀴는 `LateUpdate`에서 트럭이 모델 앞쪽으로 움직인 거리 ÷ `wheelRadius`(0.35 × 모델 크기)만큼 로컬 x축으로 굴림.
- **BackZ**: `backZ` 읽기 전용 — `InboundBay` 기즈모가 뒷면 끝점을 그린다. 새 Prop_2 모델은 피벗이 뒤쪽 가운데지만 정렬은 renderer bounds 기준이라 피벗과 무관.
- **연결**: `InboundBay` · `OutboundBay`: 주차 끝 → `SetDoorsOpen(true)` → `DoorsOpen`(다 열림)까지 기다린 뒤 `DockedTruck` = 트럭(하차 · 싣기 시작) → 다 비면(주문 완료) `DockedTruck` = null → `SetDoorsOpen(false)` → `DoorsClosed`까지 기다린 뒤 출발.
- **문 진행은 `!=`로 비교**: `Mathf.Approximately`로 멈추면 고정 120fps에서 0.9999997에 걸려 `DoorsOpen`이 영영 false가 된다(트럭이 문만 열고 안 내린다).
- **주의**: 금색 `*_Truck_Door_Wheel` 클립은 부품 이름 번호가 색 트럭과 달라 쓰지 않고 각도만 참고했다. 2m 넘게 뛴 프레임(풀 · 줄 자리 순간이동)은 바퀴를 굴리지 않는다. 크기 배율은 `CenterSizeConfig`.

#### TruckPool
[Logistics/TruckPool.cs](../Scripts/Logistics/TruckPool.cs)

- **역할**: 하차 · 상차 트럭 풀. 트럭 `Instantiate` 32ms · `Destroy` 56ms 끊김(TMP `Awake` · `OnDestroy`)을 없앤다. `IPooledTruck`(`ResetForPool`)을 구현한 트럭만.
- **동작**: 씬에 두지 않는다 — 처음 쓸 때 `TruckPool` 오브젝트가 지금 씬에 생기고, 씬과 함께 사라진다. 프리팹마다 `ObjectPool`(최대 64 `임시`). `Get(prefab, parent)` = 부모 아래 로컬 0 · 크기 1로 켬. `Release(truck)` = `DOKill` → `ResetForPool` → 끄고 풀 아래로. `Prewarm(prefab, n)` = n대(최대 64)까지 미리 만듦. 풀에서 꺼내지 않은 트럭을 돌려주면 경고 후 Destroy. 감시: `Created` · `Destroyed`(성능 패널 `Truck Pool: new / destroyed` — 시작 뒤 오르면 풀이 모자라거나 풀을 안 거친 트럭).
- **연결**: `InboundQueue`(생성 · 회차), `InboundBay`(하차 후), `OutboundBay`(생성 · 출발 후).
- **주의**: 같은 트럭 객체가 다시 오므로 트럭을 객체로 기억하는 코드는 비워 줘야 한다 (예: `TruckPickupZone`의 금 쏟기). 모델 교체는 프리팹별로 한 번 만들어 켜고 끈다.

#### TruckLoadZone
[Logistics/TruckLoadZone.cs](../Scripts/Logistics/TruckLoadZone.cs)

- **역할**: 출고 트럭 뒷문 앞 상차 존. Origin = `Shelf`(래핑 박스 포함)이고 정차한 트럭 주문에 남은 품목만 받는다. 받기만 한다. 플레이어가 하차 팔레트에서 바로 가져온 분류 전 상자(`Unscanned`)도 받는다 — 알바는 안 됨.

#### TrainingDesk · TrainingPanel
[Staff/TrainingDesk.cs](../Scripts/Staff/TrainingDesk.cs) · [UI/TrainingPanel.cs](../Scripts/UI/TrainingPanel.cs)

- **역할**: 알바 교육 (GDD 10.6). `TrainingDesk` = 규칙 · 진행, `TrainingPanel` = 걷기 · 운동 · 상담 고르는 창(씬 `TrainingUI`).
- **동작**: `StaffDragger`가 교육장에 놓으면 `Ask` → `Asked`(창) → `TryStart`(교육비 · 배치) → 교육장 앞에 서 있는 동안 시간 → `StaffWorker.Train`(능력치 +1) → 대기 + 알림 `msg_trained`. 자리(`Post`)가 바뀌면 교육비를 돌려준다.
- **연결**: `GameLifetimeScope`가 `TrainingDesk.Create`로 만든다. 수치는 `CenterConfig`(`trainingSeconds` · `trainingPricePerStep`). 서는 자리는 `StaffWaitSpot`(교육장 앞 7m).

#### WrapHall · WrapZone · WrapDoneZone
[Logistics/WrapHall.cs](../Scripts/Logistics/WrapHall.cs) · [Logistics/WrapZone.cs](../Scripts/Logistics/WrapZone.cs) · [Logistics/WrapDoneZone.cs](../Scripts/Logistics/WrapDoneZone.cs)

- **역할**: 랩핑 건물 (GDD 7.7). 같은 색 상자 4개를 래핑 박스 1개로 묶는다.
- **동작**: 색마다 줄 하나(`Lane`: 묶을 상자 8 · 완성 10 · 오는 중 · 가져갈 예약). `WrapZone`(앞 왼쪽)이 상자를 받고 서 있는 동안 `WrapHall.Work`, `WrapDoneZone`(앞 오른쪽)이 정차 트럭에 실을 수 있는 만큼만(`OrderService.GetWrapDemand`) 준다. 랩핑 알바가 든 상자는 Origin = `ToWrap`, 완성품은 `CargoState.Wrapped` + Origin = `Shelf`.
- **연결**: 랩핑재 보관대(`WrapRack`)가 놓여야 받는다. 알바는 `StaffTargeting`(가져오기 = `ShelfZone`, 묶기 = `IScanStation`). 수치는 `CenterConfig`. 보관함에 넣을 때 `ClearCargo`(`ObjectEdits`).
- **주의**: 손 칸은 `CarryStack.Count`가 아니라 `Load`로 센다(래핑 박스 = 2칸). 트럭에 실은 수는 `Cargo.Boxes`.

#### DroppedCash
[Logistics/DroppedCash.cs](../Scripts/Logistics/DroppedCash.cs)

- **역할**: 떨어진 돈 (GDD 7.5 · 8.1). 상차 트럭이 떨어뜨린 돈과 시작 돈.
- **동작**: `Drop(금액, 자리, 게이트)` → 게이트마다 한 더미로 합침 → 플레이어가 `CashPickupRadius` 안에 오면 다발이 하나씩 날아가 닿는 순간 `Wallet.Earn`. 게이트가 없어지면 남은 돈은 바로 지갑.
- **연결**: `OutboundBay` · `FullMapStart`가 부른다. `GameLifetimeScope`가 `DroppedCash.Create`로 만든다. `Clear`는 치트(`CenterSkip`)용.
- **주의**: 다발은 GameObject 없이 `RenderMeshInstanced`로 그려, 재질 `M_Cash` · `M_CashBand`의 GPU Instancing이 꺼지면 안 보인다(테스트 `CashBundle_DrawsInBuild`).

#### CashPile
[Logistics/CashPile.cs](../Scripts/Logistics/CashPile.cs)

- **역할**: 돈 더미 하나의 셈(순수 클래스). 최대 다발 수를 넘는 금액은 보이는 다발에 고르게 나눠 싣는다.

#### CashCollector
[Logistics/CashCollector.cs](../Scripts/Logistics/CashCollector.cs)

- **역할**: 현금을 흡수할 수 있는 대상 표시 (플레이어). `Registry<CashCollector>`에 스스로 등록한다.

#### LandmarkSorter
[Logistics/LandmarkSorter.cs](../Scripts/Logistics/LandmarkSorter.cs)

- **역할**: 분류기 (GDD 7.3): 입구(`intake`, Scan 더미)에 쌓인 갈색 상자를 사람 없이 초당 `PerSecond`개씩 색별 자리로 보낸다.
- **동작**: Ticker로 돈다. 막힌 색은 건너뛴다(`SharedStorage.SortOne`). 상자는 이 오브젝트 아래에 있어 랜드마크를 옮기면 함께 간다. 분류 속도는 하차 트럭 단계 × `CastleWorks.SorterScale`. 0.5초마다 열린 색 자리만 켜고(`CenterShop.ColorOpen`) 첫 톱니바퀴를 내놓는다.
- **연결**: `Registry<LandmarkSorter>` — 놓인 분류기는 하나뿐이라 `LandmarkSorter.In(all)`로 찾는다. 색별 자리 = `Lines`. 움직임은 `SorterMotion`, 유리 안 별은 `SorterStars`.

#### SorterMotion
[Logistics/SorterMotion.cs](../Scripts/Logistics/SorterMotion.cs)

- **역할**: 분류기의 꼭대기 손잡이와 기둥 스프링 회전 · 별 빠르기 · 강화될 때 연기. 내보낼 자리가 꽉 차면 멈춘다. 도는 것은 한 바퀴(360도)를 마치고 멈춘다. 몸통은 움직이지 않는다.
- **동작**: 0.2초마다 일하는 중인지와 `CastleWorks.SorterLevel`을 본다. Ticker로 돈다.
- **연결**: `LandmarkSorter`가 `AddComponent` 뒤 `Spawn.Resolver?.Inject`. `CastleWorks` · `CannonShow`(색) 주입. 상자 드나듦은 `SharedStorage.FeedMachine`(투입구 · 미끄럼틀) + `CargoPile.Swallow`.
- **주의**: 모델의 `Art` · `Object001` · `Shape005` · `Spring001` 이름을 쓴다. 건물이 크기 0에서 커지는 중에 시작하므로 부모를 바꿀 때 로컬 값만 쓴다(월드 값을 지키면 크기 0이 굳는다). 색마다 나오는 미끄럼틀은 `LandmarkSorter.Slide`.

#### SorterStars
[Logistics/SorterStars.cs](../Scripts/Logistics/SorterStars.cs)

- **역할**: 메인 분류기 유리(`Sphere001`) 안을 떠다니는 별. 수 · 색 = 입구 상자(`intake.Pile`), 상한 `max` 30 `임시`.
- **동작**: 색마다 `ObjectPool` · 재질 하나(`APC/SoftTone`의 `_HueTurn` · `_HueTurnSaturation` · `_BaseColor`로 색상 · 채도 · 밝기를 품목 `TapeColor`에 맞춤). 별 그림 색을 `StarColor`에 적어 두고 그 차이만큼 바꾸므로 별 그림을 바꾸면 이 값도 고친다. 물리 없이 Ticker 하나가 모두 옮기며 유리 · 바닥 · 기둥에서 튕긴다. `Tempo`는 `SorterMotion`이 정한다.
- **연결**: `Landmark_Main`의 `Art/Stars`에 붙어 있다. 별 프리팹 `Prefabs/Full/Sorter_Star`(`P6/Star`를 가운데 맞춘 것).

#### BrokenStorages
[Logistics/BrokenStorages.cs](../Scripts/Logistics/BrokenStorages.cs)

- **역할**: 고장 난 선반 목록 (씬 상태 객체, 고장 난 순서대로).
- **연결**: `StorageRepair`가 넣고 빼고, 알바가 고칠 것을 찾고(`StaffWorker.TryRepair`) 디버그가 한꺼번에 고친다. `GameLifetimeScope`가 Scoped 등록.

### 7.10 Staff — 알바 (시설 · 명단)

#### RestArea
[Staff/RestArea.cs](../Scripts/Staff/RestArea.cs)

- **역할**: 휴게 (GDD 10.5). 부지(SiteGrid)에 하나 — 어디에 놓였든 모든 `RestSeat`(소파 · 간식)를 쓴다.
- **동작**: `Join(알바, out 자리, out 설 곳)` = 가장 가까운 빈 소파 자리(다 찼으면 false), `HasRoom`, `ReleaseSeat`. `TakeSnack(자리)` = 그 소파에서 `vendingRange` 안 가장 가까운 재고 있는 간식에서 1개 → 먹으면 스트레스가 바로 준다. 초당 회복 = `RecoverPerSecond`.
- **연결**: `StaffRestStates`(쉬러 가기 · 쉬기), `RestSeat`. 지금 센터의 휴게 건물은 `Prefabs/Full/Castle_Rest`.

#### RestSeat
[Staff/RestSeat.cs](../Scripts/Staff/RestSeat.cs)

- **역할**: 앉는 자리들(`points`, forward = 앉아서 보는 방향). `vending`이 켜져 있으면 간식 — 앉지 않고 들러 하나 꺼내는 곳이고, 재고가 비면 플레이어가 가까이 가서 채운다.
- **센터**: `Castle_Rest`에 `RestSeat` 하나 + 자리 `Seat_1~4`(원형 소파 앞, 가운데를 본다). 간식은 없다. 카페가 놓여 있으면 회복이 빨라진다(`CenterConfig.CafeRecover`).

#### StressTag
[Staff/StressTag.cs](../Scripts/Staff/StressTag.cs)

- **역할**: 알바 머리 위 표정 + 스트레스 게이지 (UI 문서 15, GDD 10.5).
- **동작**: `Ticker` Late마다 머리 위에 놓고 카메라를 본다. 크기 1 = 문서 100px인 월드 스프라이트를 카메라 넓이에 맞춰 키운다. 게이지 색 = `colors`(그라데이션), 표정 경계 = `sosoFrom` · `badFrom`, 글 = `Tired` · `UnpaidDays`. 값이 바뀔 때만 그림을 고친다.
- **연결**: `Commute.Flying`이면 `Body`를 끈다. 배치 화면에서는 `UI.PlacementLabels`가 통째로 끈다(`StaffWorker.StressTag`). 높이는 `CenterSizeConfig`의 알바 배율을 따라간다 (2026-12-29).
- **프리팹**: `Prefabs/StaffWorker` → `StressTag/Body`. 그림은 `Art/UI/Face_*` · `Bar_S_*`(막대는 흰 그림에 색을 곱한다).

#### StaffService
[Staff/StaffService.cs](../Scripts/Staff/StaffService.cs)

- **역할**: 알바 명단 · 고용 후보 · 고용 · 배치 (GDD 10.1, 10.3). 씬에 하나 (`Site/Logistics`).
- **후보**: `Candidates`(`StaffCandidate` = 스탯 + 코스튬 + 고용됨) `StaffRules.candidateCount`명. 다시 뽑기는 [공고](`TryPost`)로만 — 늘 무료.
- **고용**: `GetBlock(candidate)` = 고용 못 하는 이유(`HireBlock`: 이미 고용 / 돈 / 정원). 정원 = `CenterConfig.StaffMax`(100) — 자리와 상관없이 뽑는다. `TryHire`가 돈을 내고 만들면 대포가 쏠 때까지 맵에 없다가(`StaffCommute`), 내려서 센터 확장 건물 옆에서 기다린다.
- **직무 = 놓은 건물**: `RoleAt(건물 id)`가 직무, `FreeSeats(건물)`가 남은 자리(`CenterBuilding.csv`의 `seats`). `AssignTo(알바, 건물)`이 앉히고(`StaffWorker.Post`), 자리만 차지할 뿐 같은 직무 일은 어디서나 한다. `Assign(알바, 직무)`는 빈 건물을 골라 준다(치트 · 시험). 건물이 없어지면 `EnforcePosts`가 대기로 돌린다(`MoveToReserve`).
- **해고 · 일급**: `Fire`는 밀린 일급을 함께 낸다 — 돈이 모자라면 못 한다(`CanFire`). 하루 끝에 `PayWages`가 고용 순서로 전액씩 주고, 못 주면 밀린다(`DayService.EndDay`가 부름).
- **한 번에 조절**: `SetHeadcount(직무, 수)` · `BulkHireCost` = 알바 관리 [인원수 조절](`HeadcountPanel`). 기다리는 알바부터 쓰고, 넘치면 늦게 온 알바부터 해고.
- **임시 알바**: `SpawnTemp` = 대방출(`MassLaunch`) — 명단 · 정원 · 저장에 없다.
- **연결**: `StaffSpawnPoint.Current`, `StaffRules`, `CannonShow`, `StaffPage`(고용 · 명부 화면), `StaffDragger`(끌어다 놓기).
- **주의**: 걸을 수 있는 칸이 없으면 `Spawn`은 null이고 고용도 실패한다 (돈은 나가지 않음). 알바 번호(`Number`)는 해고해도 다시 쓰지 않는다.

#### StaffNav
[Staff/StaffNav.cs](../Scripts/Staff/StaffNav.cs)

- **역할**: 알바 길찾기 = 방 단위 A* 하나(NavMesh 안 씀). 첫 알바(`StaffWorker.OnEnable`) · 첫 생성(`StaffService.Spawn`)이 `Ensure(siteGrid)`로 만든다.
- **동작**: 부지 격자(`SiteNavGrid`)를 굽고 `NavCrowd`로 A* 알바를 한 Update에서 움직인다. `OnUnlocked` = 그 방만 · `OnMoved` = 전체를 팝 연출(`FacilityPopDuration` + 0.05초) 뒤 다시 굽고, 다시 구운 방을 지나던 알바만 `RefreshPath`. 열린 칸이 격자 범위를 넘으면 새로 굽는다.
- **갇힌 알바 꺼내기**: 재배치로 전체를 다시 구운 뒤(`Finish(true)`) `RescueTrapped` — 출입구(`StaffSpawnPoint`) 칸에서 4방향 채우기(열린 방 · 걸을 수 있는 칸)로 닿는 칸을 구하고, 알바가 선 칸(길찾기처럼 `SnapCells` 안으로 붙임)이 거기 없으면 가장 가까운 닿는 칸으로 `StaffWorker.Rescue`(순간 이동 + `repathPending`).
- **연결**: `StaffWorker` OnEnable에서 `Register` · OnDisable에서 `Release`, `StaffService.Spawn`은 `TrySnap`(가장 가까운 걸을 수 있는 칸, 반경 `snapRadius` 2m)으로 생성 위치를 붙임. 서는 · 대기 위치도 격자 칸(`StaffWorker.TrySnapWalkable`). 설정 `GameDatabase.NavGrid`. 만들 때 팝 연출 뒤 전체를 한 번 더 굽는다(시작 직후 크기 0인 모듈 장애물 보정).
- **물건을 놓고 치울 때**: `NotifyObstacleChanged(점들, 폭)`이 그 자리 둘레 타일만 다시 굽고 그 방을 지나던 알바만 길을 다시 찾는다. `Ensure`는 **열린 칸이 생긴 뒤에만** 만든다 — 그 전이면 null, 알바는 첫 길찾기 때 늦게 등록한다.
- **주의**: 격자 장애물은 `SiteNavGrid`가 **충돌체**(`OverlapBoxNonAlloc`)에서 모은다 — 소품 충돌체를 없애면 A* 길이 소품을 지나가므로 장애물 입력(`INavObstacleSource`)을 데이터로 바꿔야 한다(미정).

#### StaffSpawnPoint
[Staff/StaffSpawnPoint.cs](../Scripts/Staff/StaffSpawnPoint.cs)

- **역할**: 알바 출입구 — 고용한 알바가 나타나고 해고한 알바가 걸어가 사라지는 곳. 사장실 건물(`Landmark_Castle`) 프리팹 안에 있다.
- **동작**: 켜질 때 static `Current`에 스스로 등록한다. `StaffService` · `StaffNav`(갇힌 알바 꺼내기)가 쓴다.

#### StaffZones
[Staff/StaffZones.cs](../Scripts/Staff/StaffZones.cs)

- **역할**: 구역 담당제 (기차가 달릴 때, GDD 10.4). 구역마다 2명부터 채우고 남는 알바는 밀린 구역으로 보낸다. 집기는 자기 구역에서만, 내려놓기는 어디든. 임시 알바(대방출)는 나누지 않는다.
- **동작**: `Tick`이 10초마다 `Split`(구역별 인원) · `Order`(할 일 있는 구역 차례, 30초마다 돌림)로 알바 `WorkZone`을 정한다. `Covers(worker, point)` = 그 알바가 그 자리에서 집어도 되나. `Active` = 레일이 있고 기차가 달린다. 최근 20초 안에 기차 짐이 온 구역만 연다(`Needed`).
- **연결**: `GameLifetimeScope`가 함수로 등록(`RailTrack` · `RailNetwork` · `TrainService` · `Registry<LandmarkSorter>` · `Registry<RailStation>`). 나누는 규칙 `Split` · `Order`만 정적(테스트용). 쓰는 곳 `StaffTargeting.Find` · `StaffWaitSpot`.
- **주의**: 상자 수를 세는 새 코드는 더미 + 선반 + 손 + 기차를 모두 더할 것. 물류 측정은 메뉴 `APC/Test/성 물류 …`(`CastleFlowProbe`).

#### StaffFlight · SpeechBubble
[Staff/StaffFlight.cs](../Scripts/Staff/StaffFlight.cs) · [Staff/SpeechBubble.cs](../Scripts/Staff/SpeechBubble.cs)

- **역할**: `StaffFlight` = 대포로 날아가는 알바 한 명의 포물선 · 꼬리 · 착지(`Landing`: 보통 · 낙하산 · 머리부터 처박힘). `SpeechBubble` = 떠나는 임시 알바의 한마디(한 번에 최대 3개 · 2.5초 · 줌아웃하면 숨김).
- **연결**: 둘 다 `CannonShow`가 쓴다. `StaffFlight`는 알바의 `cannonShow`에서 색(`Paint`) · 연기(`Smoke`)를 받는다. `SpeechBubble.Showing`(떠 있는 말풍선 목록 + `CameraRig` · `LogisticsConfig`)은 `CannonShow`가 하나 들고 `Say(showing, …)`로 넘긴다 (R15, 원본 정적 목록 · `CameraRig.Instance`).

### 7.11 Staff/Worker — 알바 한 명

#### StaffWorker
[Staff/Worker/StaffWorker.cs](../Scripts/Staff/Worker/StaffWorker.cs)

- **역할**: 알바 1명. 플레이어와 같은 `Interactor` · `CarryStack`을 쓰고, 이동은 부지 A* 격자(`StaffNav`)로 한다 (GDD 10). 이 클래스는 판단 · 상태 전환 · 공용 부품만 든다 — 상태별 동작은 `StaffState`, 나머지는 아래 부품.
- **직무**: `Role` = 놓은 건물이 정한다(`Post`, `StaffService`만 바꿈). 아직 안 놓았으면 `Idle`(`Unplaced`) — 일을 찾지 않고 센터 확장 건물 옆에서 기다린다. 수리 · 래핑 · 교육은 제 건물 옆에서 기다린다(`WaitsAtPost`).
- **일하는 순서** (GDD 10.4): 대기 → 대상 고르기 · 예약 → 집으러 이동 → 집기 → 운반 → 내려놓기. 집는 곳은 **직무**로(하차 = 트럭, 분류 = 하차 팔레트, 상차 = 선반 …), 내려놓는 곳은 **들고 있는 화물**로 정한다 — 그래서 직무를 바꿔도 들고 있던 것은 원래 목적지로 간다.
- **예약**: 화물(트럭 · 선반 빈자리 · 주문 수요)만 예약한다. 서는 자리(`WorkSlot`)는 예약하지 않는다 — 존 안에 들어가 멈추면 일한다. 가는 중 대상이 사라지면 예약을 풀고 다시 고른다.
- **할 일이 없으면**: 기다리는 알바가 가장 적은 작업 구역 가장자리에서 비켜 선다. 대기 중엔 아무 존도 막지 않는다.
- **지치면** (GDD 10.5): 스트레스가 가득인데 쉴 자리가 없으면 `Tired` — 걷기 · 집기 속도 × `CenterConfig.TiredPace`로 계속 일한다.
- **교육** (GDD 10.6): `Train(stats)`가 능력치를 바꾸고 드는 수 · 속도를 다시 넣는다.
- **해고**: 바로 명단에서 빠지고, 손에 든 것을 배달한 뒤 출입구로 걸어가 사라진다.
- **외형** (GDD 10.1): 프리팹 `Model` 아래 `models` = [0] 물류 유니폼 · [1..] 코스튬. 고른 모델만 남기고 나머지는 알바 옆 꺼진 `알바이름 Wardrobe`로 옮긴다(걸을 때 자식 수만큼 비싸서) — 모델은 `models` · `Model`로 찾고 자식에서 찾지 않는다. 새 코스튬은 메뉴 `Art > Bake Worker Animations`로 구운 애니(`BoneSkin`)를 만들어야 한다.
- **성능**: 판단은 `thinkInterval`마다, 한 프레임 수는 `StaffThinkBudget`이 묶는다. 같은 프레임에 몰리지 않게 시작 · 끝난 뒤의 판단 시각을 흩는다. 예약은 람다 대신 필드로 둔다(할당 없음).
- **주의**: 도착 후 3초 + 대기 시간 동안 존이 잡히지 않으면 경고 로그 `작업 지점 … 밖에 있습니다`. 프리팹에 충돌체가 없다 — 플레이어 · 알바와 겹쳐 지나간다. 배치가 바뀌면(`SiteGrid.OnMoved`) 옮겨 간 작업 지점으로 다시 간다.

#### StaffState · 상태들
[Staff/Worker/StaffState.cs](../Scripts/Staff/Worker/StaffState.cs) · [Staff/Worker/StaffWorkStates.cs](../Scripts/Staff/Worker/StaffWorkStates.cs) · [Staff/Worker/StaffTripStates.cs](../Scripts/Staff/Worker/StaffTripStates.cs) · [Staff/Worker/StaffRestStates.cs](../Scripts/Staff/Worker/StaffRestStates.cs)

- **역할**: 알바 상태 (State 패턴). 상태 객체는 데이터 없이 하나씩만 있고(공유), 알바별 데이터는 `StaffWorker`의 부품에 있다. 화면에 보이는 단계는 `StaffWorker.Phase`(Idle · Moving · Working · Parked · Waiting · Resting).
- **동작**: `Idle` · `Waiting` · `Parked` = 판단(`ThinkState`). `WorkTrip` · `Work` = 일하러 가기 · 일하기(가는 중 대상이 사라지면 예약을 풀고 다시 고름). `ParkTrip` = 대기 위치로, `LeaveTrip` = 해고 뒤 출입구로(임시 알바는 대포로). `RestTrip` → `Rest` = 쉬러 가기 · 쉬기(간식 → 소파 자리). `Roam` = 측정 전용.
- **주의**: 상태 클래스에 알바별 필드를 두지 않는다 — 모든 알바가 같은 객체를 쓴다.

#### StaffJob · StaffMover · StaffStress · StaffWaitSpot · StaffTargeting · StaffThinkBudget · StaffCommute
[Staff/Worker/StaffJob.cs](../Scripts/Staff/Worker/StaffJob.cs) · [Staff/Worker/StaffMover.cs](../Scripts/Staff/Worker/StaffMover.cs) · [Staff/Worker/StaffStress.cs](../Scripts/Staff/Worker/StaffStress.cs) · [Staff/Worker/StaffWaitSpot.cs](../Scripts/Staff/Worker/StaffWaitSpot.cs) · [Staff/Worker/StaffTargeting.cs](../Scripts/Staff/Worker/StaffTargeting.cs) · [Staff/Worker/StaffThinkBudget.cs](../Scripts/Staff/Worker/StaffThinkBudget.cs) · [Staff/Worker/StaffCommute.cs](../Scripts/Staff/Worker/StaffCommute.cs)

- **역할**: `StaffWorker` 한 명의 부품.
  - `StaffJob` = 지금 맡은 일감(대상 존 · 서는 위치 · 일 종류(집기 · 내려놓기 · 분류 · 수리) · 집을 수 · 작업 시간 + 화물 예약).
  - `StaffMover` = A* 이동(`StaffNav` 격자, crowdId · 마지막 목적지 · 길 실패). 길 요청 수 · 길 없음 수는 `PerformanceHUD`가 읽는다.
  - `StaffStress` = 스트레스 (GDD 10.5). 한 번 옮길 때마다 오르고, 분류 알바는 분류기에 넣은 상자 수로 센다. 놀이터가 있으면 덜 오르고 소파에서 쉬면 준다. 가득인데 쉴 자리가 없으면 느리게 일한다(`StaffWorker.Tired`).
  - `StaffWaitSpot` = 할 일 없을 때 대기 위치(기다리는 알바가 가장 적은 작업 구역 가장자리에서 `waitOffset` 비켜, 겹치면 `waitSpacing`씩 옆으로). 수리 알바는 수리소 앞 · 크레인 · 작업대를 번갈아 들러 일하는 자세(`BeginVisit` ~ `EndVisit`, 남이 있는 기계는 뺌).
  - `StaffTargeting` = 갈 존 · 서는 위치 고르기(직무별 존 목록 · 몰림 세기 · 분류 · 수리 대상).
  - `StaffThinkBudget` = 한 프레임 판단 수를 `MaxThinksPerFrame`으로 묶고, 못 쓴 알바는 다음 프레임에 먼저.
  - `StaffCommute` (`worker.Commute`) = 대포로 오는 상태: `Flying` · `Temp`(대방출, 이동 × 1.5). `Launch` → `Land`, 임시 알바만 `Board`로 올라타 떠난다. 나는 동안 판단 · 길찾기를 멈춘다.
- **기차가 있을 때**: `StaffMover`의 `GoAround`(역에 선 기차를 돌아감) · `Reached` · `BesideTrain`. 거의 다 찬 손(`OnFootFill` 80%)이나 기차를 30초 기다리면 걸어서 나른다(`onFoot`). `StaffTargeting.Find`가 `StaffZones.Covers` · `RideFrom`(어느 역에서 탈지) · 승강장 · `FreeDistrict`를 본다. 이동 속도 = 능력치 × `Commute.SpeedScale` × 그때 걸음 배율(지침 · 사람마다 차이), 드는 수 = 힘.
- **연결**: `StaffThinkBudget`만 Game 스코프 Scoped 등록(알바가 `[Inject]`), 나머지는 `StaffWorker`가 만든다.
- **주의**: 대기 중엔 아무 존도 막지 않는다. 레일 위(`RailTrack.OnTrack`) 자리를 대기 · 작업 자리에서 뺀다.

### 7.12 Site — 부지 · 오브젝트 · 센터

#### Area · Areas
[Site/Area.cs](../Scripts/Site/Area.cs) · [Site/Areas.cs](../Scripts/Site/Areas.cs)

- **역할**: 공간 하나(`Area`)와 공간 찾기 씬 서비스(`Areas`). 놓기 · 저장 · 알바는 `SiteModule` 대신 이것만 본다. 지금 공간을 만드는 색인은 땅 칸(`SiteGrid`) — 자유 배치가 오면 `Areas`의 색인만 바꾼다
- **동작**: `Area` = 월드 `Bounds`(m) · `Zone`(`SiteLayout.ModulePlacement.zone`, 빈 바닥은 Empty) · `IsOpenFloor` · `InsideWalls` · `TryRoomRect`(방 안쪽 네모) · `Content` · `Owns(c)` · 안의 기능 `Inbound`/`Outbound`/`Floor`/`HasBay`(매번 `GetComponentInChildren(true)` — 게이트는 놓는 오브젝트라 캐시하지 않는다). 위치 · 회전은 그때그때 읽는다. `Areas` = `At(위치)` · `Find(id)`(잠긴 것은 null, 꺼진 것은 포함) · `Of(놓인 것 / 모듈)` · `Open` · `All`
- **연결**: `GameLifetimeScope`에 함수 등록(`SiteGrid` → `SiteExpansion` → `Areas` 순환 검사를 피함). 쓰는 곳 `ObjectPlacer`와 그 규칙들 · `GameSave` · `StaffNav` · `SharedStorage` · `SiteWalls` · `SiteBackground` · `RailTrack` · `UI.BossRoomView`
- **구조**: `Module_이름`(`SiteModule`) → `Floor`(걷는 바닥, 충돌 있음) + `Content`(놓인 것의 부모). `NewGame`의 땅은 모두 빈 바닥 `Module_Empty`(10 × 10칸)이고, 사장실(`Module_BossRoom`)만 놓인 건물 안에 방으로 들어 있다

#### IPlacementSpace · GridPlacementSpace
[Site/IPlacementSpace.cs](../Scripts/Site/IPlacementSpace.cs) · [Site/GridPlacementSpace.cs](../Scripts/Site/GridPlacementSpace.cs)

- **역할**: 바닥 차지 질의 — 열린 바닥 · 걷는 바닥 · 몸체 사각형 · 몸체 겹침을 월드 좌표(m)로. 놓기 · 알바는 칸 집합을 직접 보지 않는다. 자유 배치가 오면 구현만 바꾼다
- **동작**: `GridPlacementSpace` = 열린 바닥은 `SiteGrid`의 칸, 몸체는 `ObjectDefinition.body` 사각형(회전 반영). 겹침은 놓인 것 등록소를 그때그때 훑는다
- **연결**: `GameLifetimeScope` 함수 등록(`IPlacementSpace`). 쓰는 곳 `ObjectPlacer` · `ObjectRules`(겹침 · 경계) · `RailTrack` · `RailStation` · `StaffWorker.ChooseStand`(`IsWalkable`)

#### SiteGrid
[Site/SiteGrid.cs](../Scripts/Site/SiteGrid.cs)

- **역할**: 씬의 부지. 깔린 땅 칸(모듈) 목록(`Entries`)과 열린 칸 집합을 관리한다. 플레이어와 알바는 열린 칸 안에서만 움직인다.
- **동작**: `Awake`에서 씬에 미리 깔린 칸(레벨 1의 9칸, 메뉴 `APC/Setup/Bake Center Site`)을 열고, 나머지 칸은 빈 항목으로 더한다. `Unlock(id)` = 그 칸의 모듈을 만들어 열고 톡 튀는 연출 뒤 `OnUnlocked`. `RestoreModule` = 저장한 칸 · 방향 · 켜짐으로(연출 없음), 끝나면 `NotifyMoved`.
- **묻기**: `IsWalkable(위치)` · `IsAreaWalkable(중심, 반지름)`(네 모서리로 검사) · `IsCellOpen(cell)` · `OpenedCells` · `TryGetOpenRect` · `WorldToCell` · `CellCenter` · `ModuleAt(cell)` · `Footprint(module)`. 칸은 (열, 행)이고 행이 늘수록 월드 −Z다.
- **신호**: `OnUnlocked`(칸마다 한 번) · `OnMoved`(자리가 한꺼번에 바뀜) — 벽 · 배경 · 바닥 무늬 · 길찾기가 듣는다.
- **연결**: `SiteExpansion`이 레벨마다 `Unlock`, `CenterArranger` · `FullMapStart` · `CannonShow`가 배치를 바꾼 뒤 `NotifyMoved`.

#### SiteWalls
[Site/SiteWalls.cs](../Scripts/Site/SiteWalls.cs)

- **역할**: 부지 바깥 벽. 열린 칸과 안 열린 칸 사이 변에만 세운다. 사장실(방 벽)의 구멍 뚫기도 맡는다.
- **바깥 벽**: 변 구간마다 직선 조각(P4 `Wall`) 하나를 길이만큼 늘이고, 볼록 모서리는 `Wall_curve`, 오목 모서리는 두 직선이 맞물린다. 조각 밑면은 바닥 타일 윗면 아래까지 늘인다(`SinkBelowFloor` — 틈으로 빛이 새던 것). 벽은 그림자를 드리우지 않는다(`NoShadow`). 충돌체도 없다 — 걷는 범위는 `SiteGrid.IsWalkable`과 길찾기가 정한다.
- **다시 세우는 때**: `Start`, `SiteGrid.OnUnlocked` · `OnMoved`, 카메라 시점 회전(`CameraRig.Quarter`), 벽 문이 바뀜(`WallDoor.Dirty`, 다음 프레임).
- **벽 문**: 게이트처럼 벽에 붙는 오브젝트 자리는 `WallDoor`가 알려 준 폭만 비운다(`SegmentAroundDoors`). 칸 경계에 걸쳐도 된다.
- **플레이어 구멍**: 남 · 동쪽을 보는 벽만 `WallCutout`이 뚫는다. 북 · 서쪽 벽과 그쪽 모서리는 플레이어를 가리지 않아 뺀다(`KeepLayerBit`). 시점을 돌리면 그 방향 기준으로 다시 정한다.
- **안쪽 면 색**: 벽 재질(`_WALL_GRADIENT`)에 아래 · 위 색과 높이(`gradientBottom` · `gradientTop` · `gradientStart` · `gradientEnd`)를 전역 셰이더 값으로 넘긴다. `Shader.SetGlobalColor`는 색 공간을 바꿔 주지 않아 `.linear`로 넘긴다. 바깥 면과 위쪽 갈색 띠는 원래 색이다.
- **벽 합치기**: 반투명(`WallFadeConfig`)이 꺼져 있으면 조각을 재질별로 한 메시(`wall_merged_<재질>`)로 합치고 원본은 지운다. 배치 화면의 벽 판정은 합치기 전에 재 둔 `PieceBounds`를 쓴다.
- **사장실 벽**: `Walls/OfficeWall_side_N`이 있는 모듈이 방이다(`IsRoom`). 카메라에서 플레이어 몸 네 점까지 선을 그어 반 이상 가려지면 닿은 벽만 `WallCutout.Force`로 뚫는다(매 프레임, 카메라와 발이 그대로면 건너뜀). 물건으로 놓인 방(`Standalone`)이라 바깥 벽에 붙이거나 늘리지 않는다.
- **반투명**: 값은 `WallFadeConfig`. `CheckInterval`마다 카메라 → 플레이어 선이 벽 조각이나 `WallFadeTarget`의 경계 상자를 지나면 흐려진다.
- **주의**: 합친 뒤 Play 중에 반투명을 켜면 합친 벽은 흐려지지 않는다. 벽 · 모서리 모델은 Read/Write가 켜져 있어야 합쳐진다.

#### WallDoor
[Site/WallDoor.cs](../Scripts/Site/WallDoor.cs)

- **역할**: 바깥 벽에 붙는 오브젝트(하차 · 상차 게이트)의 벽 문 — 이 자리를 가운데로 `width`(6m = 입구 모델 폭)만큼 벽을 비운다. 바깥 = 이 트랜스폼의 −x.
- **동작**: `Registry<WallDoor>`에 등록된다. 켜고 끌 때와 `MarkDirty`(배치 화면에서 옮긴 뒤) → `Dirty` → `SiteWalls`가 다음 프레임에 다시 세운다.
- **주의**: 입구끼리 맞닿으면 기둥이 겹쳐 깜빡이므로 배치 규칙이 사이에 벽 한 칸(1m)을 남긴다(`ObjectRules.DoorGap`).

#### WallFadeTarget
[Site/WallFadeTarget.cs](../Scripts/Site/WallFadeTarget.cs)

- **역할**: 플레이어를 가리면 벽처럼 반투명해질 오브젝트 표시. 자식 렌더러 전부가 대상이고, `Registry<WallFadeTarget>`을 `SiteWalls`가 읽는다.
- **구멍 제외**: 켜질 때 렌더러에 `WallCutout.KeepLayerBit`을 켜 상하차 출구에는 시점과 상관없이 구멍이 안 난다.
- **연결**: 하차 게이트(`Prefabs/Objects/UnloadDock`)와 상차 게이트 4색(`Prefabs/Center/Center_Load*`)에 붙어 있다.

#### SiteBackground
[Site/SiteBackground.cs](../Scripts/Site/SiteBackground.cs)

- **역할**: 부지 밖 배경. 지금 땅 크기에 맞춰 둘레 `ringDepth`칸(3)을 깐다 — 땅의 왼쪽 · 오른쪽 바로 옆 칸 = 주차장 바닥(`parking`), 그 바깥 줄 = 도로(`road`), 나머지 = 잔디(`grass`). 걸을 수 없고 충돌체도 없다.
- **동작**: 땅이 열리거나 자리가 바뀌면 `RequestRebuild`로 표시만 하고 `LateUpdate`에서 프레임당 한 번 다시 깐다 — 한 프레임에 여러 번 깔면 길게 멈춘다.
- **배치 줄이기**: 3 × 3칸 묶음(`Chunk_r_c`)마다 재질별로 합친 메시를 만들고, `CameraRig.ZoomedOut`일 때만 그것을 켠다(가까이선 원본이 컬링에 유리). 멀리서는 바닥 타일을 윗면 판으로 바꾸고 꽃은 뺀다(`SimplifyForFar`). 배경 재질은 외곽선을 끈 사본을 쓴다.
- **연결**: `SiteGrid` 오브젝트에 붙는다. 프리팹은 `Prefabs/Modules/Background/`. 장식 모델은 Read/Write가 켜져 있어야 합쳐진다.
- **주의**: 실행 순서 −10 — 같은 프레임의 `WallCutout` 스캔보다 먼저 깔아야 새 나무 · 가로등이 컷아웃 재질로 바뀐다.

#### RoomFloor
[Site/RoomFloor.cs](../Scripts/Site/RoomFloor.cs)

- **역할**: 방(사장실) 바닥 한 층. 방 프리팹의 자식 `RoomFloor`. `FloorChecker`가 퍼즐 바닥을 깔면 렌더러를 끈다.
- **동작**: `Show(shift)` — 방이 옮겨 간 방향에 맞는 미리 구운 메시 9개 중 하나로 메시만 바꾼다. 줌아웃이면 윗면만 남긴 메시(`FloorTops`)를 쓴다.
- **연결**: `SiteWalls.ShowOfficeWalls`가 부른다.

#### FloorTops
[Site/FloorTops.cs](../Scripts/Site/FloorTops.cs)

- **역할**: 바닥 타일 메시에서 위를 보는 삼각형만 남긴 사본 — 줌아웃 바닥용. 타일이 두께 있는 상자라 이어 깔면 옆면 · 밑면은 안 보이는데 정점의 약 80%.
- **동작**: `Of(mesh, up)` — 위를 보는 삼각형만 남긴 사본을 (메시, 위 축)마다 한 번 만들어 정적 캐시에 둔다(Play 시작 때 비움). 못 읽거나 남는 게 없으면 null. `CullHidden` = 합친 바닥에서 밑면과 이웃 타일에 묻힌 옆면을 뺀다.
- **연결**: `SiteBackground.SimplifyForFar` · `ModuleFloor`(멀리용 바닥 · 합친 바닥 다듬기) · `RoomFloor`.
- **주의**: 타일 윗면이 칸을 빈틈 없이 덮는다는 전제. 옆면이 보이던 곳(주차장 인도 줄무늬)은 줌아웃에서 안 보인다.

#### FloorChecker
[Site/FloorChecker.cs](../Scripts/Site/FloorChecker.cs)

- **역할**: 땅 · 방 바닥을 퍼즐(스펀지) 바닥으로 바꾼다 — 이음매는 재질의 셰이더에 있다. `Site` 오브젝트에 붙는다.
- **동작**: `Awake`에서 `ModuleFloor.BeforeCombine`을 걸고, 타일을 합치기 직전에 1m 타일을 끄고 칸 크기 퍼즐 메시 하나를 놓는다. 메시 16개(메뉴 `APC/Art/Build Puzzle Floor`)를 칸 자리에 따라 나눠 써서 이웃 칸과 무늬가 이어진다. 화면 한 픽셀이 홈보다 커지면 판 하나(`puzzleFar`)로 바꾼다. 배경 풀밭 · 도로 · 주차장은 그대로 둔다.
- **주의**: 실행 중에만 보인다(에디터 씬 뷰는 원래 타일). `DefaultExecutionOrder(-1000)`으로 씬 모듈의 `Awake`보다 먼저 건다.

#### ModuleFloor
[Site/ModuleFloor.cs](../Scripts/Site/ModuleFloor.cs)

- **역할**: 모듈 바닥 타일 데이터: 칸마다 타일 모델 + 회전. 모듈 루트에 붙는다.
- **동작**: `Awake`에서 타일 그림자를 끄고(평평해서 안 보이는데 그림자 패스만 비쌌다) 재질별로 한 메시(`FloorArt_<재질>`)로 합친다. `Start`에서 줌아웃용 윗면 바닥을 만든다.
- **연결**: 칠하기 · 깔기는 에디터 `ModuleFloorEditor`(인스펙터 팔레트 + 칸 격자) → 자식 `FloorArt`에 저장. 사용법은 TechStack `Add Module Floor`. `Combine`은 `SiteBackground`도 쓴다. 바닥 윗면 높이는 `ModuleFloorEditor.ArtY`(−0.02)다.
- **주의**: 합친 메시는 CPU 사본을 버리므로 다시 읽거나 합칠 수 없다. 바닥 모델은 Read/Write가 켜져 있어야 합쳐진다. 타일을 Static으로 두지 않는다 — 합쳐져도 모듈의 톡 튀는 연출을 따라가야 한다.

#### SiteExpansion
[Site/SiteExpansion.cs](../Scripts/Site/SiteExpansion.cs)

- **역할**: 센터 확장 (GDD 9.1). `SiteGrid` 오브젝트에 붙는다. 땅은 `SiteLayout.Stages`(3 × 3 → 5 × 5 → 7 × 7 → 10 × 10칸), 값은 `CenterLevel.csv`.
- **동작**: `TryUpgrade` = `UpgradePrice`를 한 번에 내고 `Expand` → 새 칸 보여 주기 → `Upgraded`. `Expand` = 레벨 +1 → 그 레벨의 칸 `Unlock` → 벽에 붙은 것과 정해 둔 건물을 옮김(`CenterArranger.Expand`) → 배경 다시. 디버그와 불러오기(`Restore`)는 `Expand`를 바로 불러 보여 주지 않는다.
- **새 칸 보여 주기**: 게임을 멈추고(`GameManager.OpenPopup`) 새 땅 전체가 보이게 물러나(`CameraRig.ZoomToFit` · `Spotlight`) 새 칸을 빛내고, `INotices` 알림창을 닫으면 돌아온다.
- **묻기**: `Stage`(1부터) · `NextStage` · `IsMaxStage` · `UpgradePrice`. 배치 화면 [적용] 뒤에는 `PlacementApplied`가 구역 선을 다시 그린다.
- **연결**: 센터 확장 건물 원형 메뉴(`UI.BuildingMenu`) → `TryUpgrade`. `ShopNews`가 `Upgraded`를 듣고, `CenterShop` · `LockedArea` · `SiteBackground`가 `Stage`를 읽는다.

#### ObjectInventory
[Site/ObjectInventory.cs](../Scripts/Site/ObjectInventory.cs)

- **역할**: 오브젝트 보관함 (GDD 4.3). 산 것과 배치에서 뺀 것을 **종류 + 단계별 개수**로 든다(칸 제한 없음). `GameManager.Objects`(MonoBehaviour 아님, `Wallet`처럼).
- **동작**: `Count(id, 단계)` · `CountAll(id)` · `Owned(id)` = 보관함 + 놓인 것. `CanBuy(id)` → `BuyBlock`(None · Unknown · Locked · Max · NoMoney) — 잠김과 최대 개수는 `CenterShop`이 정한다. `Buy(id)` = 돈을 내고 +1, `PriceOf` = 살수록 오르는 다음 1개 값(같은 `priceGroup`은 합쳐 셈), `SellPriceOf` = 마지막에 산 값 × `CenterConfig.SellRate`. `Add` · `Take`(배치에서 뺌 · 놓음) · `Entries` · `Changed`. `Export` · `Import` = 저장용.
- **주의**: 저장을 껐으므로(GDD 15.1) 게임 중 메모리만. 시작 세트는 보관함이 아니라 `FullMapStart`가 바로 놓는다.

#### PlacedObject
[Site/PlacedObject.cs](../Scripts/Site/PlacedObject.cs)

- **역할**: 부지에 놓인 오브젝트 표시. 놓는 프리팹의 뿌리에 붙어 `ObjectCatalog` id를 든다. 켜져 있는 동안 `Registry<PlacedObject>`에 등록된다. `CountPlaced(id)` · `Stage`(선반이면 `Shelf.Stage`, 아니면 1) · `ZoneRects`(작업 자리 네모) · 겉모습 크기(`CenterSizeConfig`).

#### ExpansionPad
[Site/ExpansionPad.cs](../Scripts/Site/ExpansionPad.cs)

- **역할**: 잠긴 구역을 여는 돈 발판 (`PurchasePad`, GDD 4.5). 겉모습 = 바닥에 눕힌 월드 캔버스(아래에서 위로 차는 게이지 · 자물쇠 · 남은 금액) + 이름. 캔버스에 `GraphicRaycaster`가 없어 화면 터치를 막지 않는다.
- **동작**: `Setup(이름, 값, 알림 문장)`. 누르면(`IsHit`) 개방 말풍선 `UI.LockedAreaPopup`이 뜨고, 다 내면 `Purchased` → `SpaceOpenings.Open(알림 문장)`([Site/SpaceOpenings.cs](../Scripts/Site/SpaceOpenings.cs), 씬 서비스) → 공용 알림창.
- **연결**: `LockedArea`가 만들고 놓는다. 프리팹은 `CenterConfig.LockPad`(`Prefabs/Full/Castle_Pad`, `Prefabs/ExpansionPad`의 변형).

#### SiteNavGrid
[Site/SiteNavGrid.cs](../Scripts/Site/SiteNavGrid.cs)

- **역할**: 게임 → 길찾기 코어(`Navigation/`) 어댑터. `SiteGrid`의 열린 칸 = 방, `Site` 아래 충돌체 = 장애물(`INavObstacleSource`). `StaffNav`가 만들어 알바 길찾기에 쓴다.
- **동작**: 만들 때 열린 칸 범위로 격자를 잡고 전체를 굽는다(`BuildMs`). 방 (rx, rz) = (열 − 최소 열, 최대 행 − 행). `Collect` = `OverlapBox`(높이 띠, 트리거 제외) → 위가 수직인 BoxCollider는 회전 상자, 나머지는 경계 상자.
- **주의**: 격자 범위는 만들 때의 열린 칸 기준이라 땅이 넓어지면 `StaffNav`가 새로 만든다.

#### CannonShow · CannonRide
[Site/CannonShow.cs](../Scripts/Site/CannonShow.cs) · [Site/CannonRide.cs](../Scripts/Site/CannonRide.cs)

- **역할**: 대포 등장 (GDD 10.1). `CannonShow` = 대포 · 발사 순서 · 말풍선 목록, `CannonRide` = 플레이어 타기(`playerRide`를 켰을 때만).
- **동작**: 고용했는데 아직 안 온(꺼진) 알바를 고용 순서로 골라(창이 열려 있어도) `Commute.Launch` → `StaffFlight` → `Commute.Land`, 내리면 가끔 한마디(`arriveLines` · `crashLines`), 해고면 `SayGoodbye`. 퇴근은 없다. 대방출 임시 알바만 대포까지 걸어가 `Commute.Board` → 담장 너머로 날아 `Vanish`. `bigEvents`(기본 꺼짐)를 켜면 `MassLaunch` · `BigOrder`가 생긴다 — 꺼져 있으면 `Release` · `BigOrder`는 null.
- **연결**: `FullMapStart`가 `Begin`, `CenterArranger`가 `Follow`. 만든 뒤 `CannonRide` · `MassLaunch` · `BigOrder`를 `Spawn.Inject`로 붙인다. 플레이어 탑승은 `PlayerMover` · `CharacterController` · `Interactor`를 끄고 `CameraRig.Riding`으로 따라간다. 상자를 들고 있으면(`CarryStack`) 단추가 없다. `Paint` · `Smoke`는 꼬리 · 부품 · 큰 주문이 같이 쓴다.
- **주의**: 나는 동안(`Commute.Flying`)은 길찾기에 등록되지 않는다 — `OnEnable` 전에 켠다. 기본 자리를 바꾸면 `FullMapSelfTest`의 대포 자리도 고친다.

#### ShowLabel
[Site/ShowLabel.cs](../Scripts/Site/ShowLabel.cs)

- **역할**: 화면 이름표 · 버튼을 코드로 만드는 도우미(대포 · 대방출 · 톱니바퀴가 쓴다).

#### FullMap
[Site/FullMap.cs](../Scripts/Site/FullMap.cs)

- **역할**: 기차 · 레일 · 분류기 설정(`FullMapConfig_Castle`)을 들고 있는 씬 서비스. 손그림 외곽선도 여기서 끈다(`*_Renderer_Light` — 기준 모습은 외곽선 없는 `APC/SoftTone`).
- **연결**: `Config`를 읽는 곳 `RailTrack` · `TrainService` · `TrainLandmark` · `CastleWorks` · `CenterArranger`. 같은 오브젝트에 `FullMapStart` · `RailTrack` · `TrainService` · `CannonShow`가 붙어 있다.

#### FullMapStart
[Site/FullMapStart.cs](../Scripts/Site/FullMapStart.cs)

- **역할**: 새 게임 시작 (GDD 12.1). 땅이 열린 다음 프레임에 `DayService.Begin` → 시작 세트(`CenterArranger.PlaceStart`) → 바닥의 시작 돈(`DroppedCash.Drop`, 값은 `CenterConfig`) → 대포(`CannonShow.Begin`) → 벽 · 길찾기 다시 → 플레이어 자리 → `Done`.
- **연결**: `Done`을 `StartScreen`의 로딩과 디버그 `CenterSkip`이 기다린다.
- **주의**: 시작 세트의 자리는 `ObjectCatalog_Castle`의 몸체(`body`) · 벽 붙음(`mount`)과 맞아야 한다 — 씬 연기 테스트(`SceneSmokeTests`)가 못 놓은 에러를 잡는다.

#### CastleWorks · CenterArranger
[Site/CastleWorks.cs](../Scripts/Site/CastleWorks.cs) · [Site/CenterArranger.cs](../Scripts/Site/CenterArranger.cs)

- **역할**: 센터의 씬 서비스 2개. `CastleWorks` = 분류기 강화 단계 · 강화 사기(`TryBuyPart`, 바로 오름) · 떨어진 / 든 톱니바퀴 · 화살표가 가리킬 곳(`Pointing`), `CenterArranger` = 시작 세트 · 가득 찬 배치 · 땅 넓히기 때 실제로 놓고 옮기기. 넓힐 때 갈 자리는 `CenterMove`가 정하고, 자리가 없는 하위 건물은 보관함으로 보내며 토스트로 알린다.
- **동작**: `PlaceStart` · `PlaceFull`은 있던 것을 자리로(`IObjectPlacing.MoveTo`), 없는 것은 새로, 남는 것은 보관함으로. `Expand(전, 후)`는 `CenterMap.Follow`로 가까운 벽을 따라 옮긴다. 끝나면 구역 선(`Frames`, 본체 + 범위) · 대포 · 벽 · 길찾기를 다시. `LayRail()`은 배치표의 고리와 정차 지점을 놓는다([최종 형태]). `GiveStations` = 첫 기차역의 무료 정차 지점 2개, `StoreStations` = 기찻길에서 벗어난 정차 지점을 보관함으로, `FillTrains` = 기차를 최대까지. `CastleWorks.SorterScale`은 끼운 부품 수에서 계산.
- **연결**: 둘 다 `GameLifetimeScope` 함수 등록. 쓰는 곳 `FullMapStart` · `SiteExpansion` · `TrainLandmark` · `FullMapFinalForm` · `LandmarkSorter` · `UI.BuildingMenu` · `MachinePart` · `UI.GuideArrow`(`Pointing`).
- **주의**: 게임 층이라 UI를 모른다 — 화살표는 `GuideArrow`가 `Pointing`을 읽는다.

#### CenterDialogs · UiKit
[UI/CenterDialogs.cs](../Scripts/UI/CenterDialogs.cs) · [UI/UiKit.cs](../Scripts/UI/UiKit.cs) · [Core/INotices.cs](../Scripts/Core/INotices.cs)

- **역할**: `CenterDialogs` = 확인창(`Ask`) · 공용 알림창(`Show`)을 하나씩 차례로 띄우는 줄. 창은 씬의 공용 `DialogUI`를 쓴다. `UiKit.Pop` = 창이 뜰 때 튀어나오는 움직임(확인창 · 수익 · 달력 · 알림이 같이 쓴다). `INotices` = 게임 층이 알림창을 부르는 포트.
- **연결**: `GameLifetimeScope`가 만들어 `INotices`로도 등록한다. `Ticker`에 들어가 창이 닫혔는지 본다(`DialogUI.Serial`).
- **주의**: 창이 떠 있는 동안 이동 · 상호작용만 막고 시간은 흐른다(`OpenPopup(stopTime: false)`).

#### StartScreen
[UI/StartScreen.cs](../Scripts/UI/StartScreen.cs)

- **역할**: 시작 화면 (N8-1, GDD 15.2). 로그인은 없다.
- **동작**: `PlayButton` → (`CenterConfig.AskDownload`를 켰을 때만 `Download` 창, 지금은 꺼짐) → 로딩 → `Enter()`: 팝업 잠금을 풀고 자신을 끈다. `SettingsButton` = `SettingsPopup.Open`, `QuitButton` = `SettingsPopup.AskQuit`. 그림과 버튼은 `Picture`(배경 · 로고 · 버튼 3개) 아래, 세로 전용. `Block`은 뒤 HUD 누름을 막는 투명 그림. 치트 · 자동 검사는 `Enter()`를 바로 부른다. [게임 시작]을 누르면 `Leave()` 코루틴: 구멍(`Loading/Iris`, `UIShape` 고리)이 버튼으로 오므라듦 → `Runner`(캐릭터 · 막대)가 `FullMapStart.Done`과 `loadSeconds`를 기다림 → 플레이어 자리에서 열림 → `Enter()`. `Enter()`를 바로 부르면 로딩 중이어도 끝난다(`CenterSkip`).
- **연결**: `NewGame` 씬의 `StartScreen`(꺼진 채 저장). `GameLifetimeScope` 빌드 콜백이 `CenterConfig.StartScreen`이 켜져 있으면 켠다. 캔버스 순서 464(설정 창 465 · 확인창 470 아래). 주입이 `Awake`보다 늦어 주입받은 것은 누를 때 읽는다. 그림은 `Art/Temp/Title`, 버튼은 `Art/UI/Button_Title_Yellow_31` · `Button_Beige_42`, 로딩의 뛰는 캐릭터는 `Art/Spine/TitleCharacter`(`SkeletonGraphic`), 글꼴은 `Fonts/Cafe24Ssurround TMP SDF`.

#### CenterRules · CenterMove
[Site/CenterRules.cs](../Scripts/Site/CenterRules.cs) · [Site/CenterMove.cs](../Scripts/Site/CenterMove.cs)

- **역할**: 주요 · 하위 건물 규칙 (N1-3, GDD 4.3 · 4.4). `CenterBuilding.csv`로 관계와 사각형만 셈한다.
- **동작**: `Solid` = 모델이 선 자리(프리팹의 막는 상자), `Zone` = 본체 + 범위, `ParentOf` = 범위 안에 드는 가장 가까운 주요 건물, `Family` = 따라다니는 하위 건물, `IsNeeded` = 없어지면 갈 곳 없는 하위 건물이 있나.
- **연결**: `ObjectPlacer`가 만들어 `ObjectRules`에 준다. `CenterMove`(순수 계산, 테스트 `CenterMoveTests`) = 땅이 넓어질 때 갈 자리(`Plan`)와 사람이 따라갈 자리(`Shift`) — `CenterRules.Describe` · `Link`가 놓인 것을 셈용 물건으로 바꿔 준다.

#### CenterShop · ShopNews
[Site/CenterShop.cs](../Scripts/Site/CenterShop.cs) · [UI/ShopNews.cs](../Scripts/UI/ShopNews.cs)

- **역할**: 상점 규칙 (N1-5, GDD 4.6 · 9.2) — 카드 묶음(`GroupOf`) · 잠긴 까닭(`LockOf`) · 최대 개수(`MaxOf`, 0 = 제한 없음) · 레벨마다 열리는 것(`OpenedAt`). `ShopNews` = 업그레이드 연출 뒤 상점 추가 안내.
- **연결**: `ObjectInventory.CanBuy` · `MaxOf`와 `UI.ObjectBuyPage`가 쓴다. `CenterBuilding.csv`에 없는 꾸미기는 잠기지 않고 카탈로그의 `maxCount`를 쓴다. `ShopNews`는 `SiteExpansion.Upgraded`를 듣는다([최종 형태] 치트에는 안 뜸).
- **주의**: `AreaOpen`(잠긴 구역)을 열기 전에는 파랑이 잠기고 상차 게이트는 색을 합쳐 1개까지다.

#### LockedArea
[Site/LockedArea.cs](../Scripts/Site/LockedArea.cs)

- **역할**: 잠긴 구역 (GDD 4.5). 첫 상차 게이트 옆 벽 자리의 자물쇠와 돈 발판(`ExpansionPad`). 다 내면 `CenterShop.AreaOpen` + 공용 알림창.
- **동작**: 0.4초마다 게이트 · 놓인 것을 보고 자리(`SpotBeside`, 순수 셈 — 아래쪽부터, 게이트 하나와 안쪽 돈 발판이 비는 곳)를 맞춘다. 게이트를 빼면 숨고 낸 돈은 남는다. 파랑이 이미 놓였으면([최종 형태]) 저절로 열리고 사라진다.
- **연결**: `GameLifetimeScope`의 빌드 콜백이 `LockedArea.Create`로 만든다. 값 · 모형 = `CenterConfig.lockedAreaPrice` · `lockModel`(메뉴 `APC/Art/Build Center Props`가 구움).

#### BossRoomSpot
[Site/BossRoomSpot.cs](../Scripts/Site/BossRoomSpot.cs)

- **역할**: 사장실 안 자리 표시(`Prefabs/Center/Center_Office`의 존). 하는 일은 없다 — 배치 검사(`UI.ObjectRoutes`)가 "플레이어가 여기까지 걸어 들어갈 수 있나"를 재서, 사장실 문을 건물로 막지 못하게 한다. 화면은 방에 들어가면 `UI.BossRoomView`가 연다.

#### CenterMap · CastleView · ZoneFrames
[Site/CenterMap.cs](../Scripts/Site/CenterMap.cs) · [Site/CastleView.cs](../Scripts/Site/CastleView.cs) · [Site/ZoneFrames.cs](../Scripts/Site/ZoneFrames.cs)

- **역할**: `CenterMap` = 땅 좌표 ↔ 월드 · 레벨별 칸 · 벽 따라 옮기기 셈(`Follow`) · 배치표 읽기 · 시작 세트(순수 계산, 테스트 `CenterLayoutTests`), `CastleView` = 성 모델 3개 바꾸기, `ZoneFrames` = 구역 선 테두리 메시 만들기(`Build`).
- **연결**: `CastleView`는 `SiteExpansion` · `GameDatabase` · `VfxPool` 주입. 에디터는 [Editor/CastleBuilder.cs](../Scripts/Editor/CastleBuilder.cs)(모델) · [Editor/CenterSiteBaker.cs](../Scripts/Editor/CenterSiteBaker.cs)(레벨 1 굽기).
- **주의**: 시작 세트나 `CenterLevel.csv`를 고치면 `APC/Setup/Bake Center Site` → 씬 저장 → `APC/Test/전체 맵 자가 점검`. 고용한 알바는 성 프리팹의 `StaffSpawn`에서 나온다(1단계에는 사무실이 없다).

#### WorkshopDoor · CraneMotion · WorkbenchMotion · StorageMotion
[Site/WorkshopDoor.cs](../Scripts/Site/WorkshopDoor.cs) · [Site/CraneMotion.cs](../Scripts/Site/CraneMotion.cs) · [Site/WorkbenchMotion.cs](../Scripts/Site/WorkbenchMotion.cs) · [Site/StorageMotion.cs](../Scripts/Site/StorageMotion.cs)
- **역할**: 수리소 셔터 · 크레인 · 작업대 · 곰돌이 젠가의 겉모습 움직임 (DOTween).
- **동작**: `WorkshopDoor.Open(초)` = 셔터가 위로 말렸다가 그만큼 뒤 닫힘. `CraneMotion` = 팔이 좌우 12도, 끝마다 집게발이 벌어졌다 오므림. 시작 시점은 대마다 다르다. `WorkbenchMotion.Work` ~ `Stop` = 망치가 벽에서 내려와 상판을 두드리고 바이스 손잡이가 돌다가, 끝나면 도로 걸린다. `StorageMotion` = 곰이 상자를 내려놓고 사다리로 새 상자를 가져오는 5.85초 되풀이, 등의 태엽은 1.6초에 한 바퀴 `임시`.
- **연결**: `Castle_Workshop` · `Center_Crane` · `Center_Workbench` · `Center_Storage` 뿌리에 붙는다. 셔터 · 작업대는 `StaffWaitSpot.BeginVisit`이 시작하고, 작업대는 `EndVisit`이 멈춘다.
- **주의**: FBX의 `Building_Fix` · `Fix_Crane`(본체 · 줄 · 바퀴 · 집게)를 끄고, 나눠 구운 메시(`Prop_6_release/Workshop_*.asset` · `Crane_*.asset` · 작업대 `Table_*.asset`)를 쓴다 — FBX 모양이 바뀌면 다시 나눠야 한다. `StorageMotion`은 P6 모델의 나뉜 메시를 그대로 쓰고 도는 축 위치가 코드에 있다 — `Building_Shelf.fbx` 모양이 바뀌면 다시 잰다.

#### MachinePart
[Site/MachinePart.cs](../Scripts/Site/MachinePart.cs)

- **역할**: 분류기를 놓은 맨 처음에만 나오는 톱니바퀴와 그 모습. 끼우면 사라진다. `Shape`(단색 도형)는 다른 연출도 쓴다.
- **동작**: `CastleWorks.DropFirstPart` → 빈손으로 닿으면 듦(`Interactor`를 꺼 상자 · 발판을 막음) → 기계 5m 안에 2초 서 있으면 끼움. 끼울 기계는 매번 다시 묻고, 처음 나올 때와 기계가 옮겨졌을 때 기계 앞 6m로 간다.
- **연결**: 단계 상태는 `CastleWorks`. `LandmarkSorter` → `DropFirstPart`. 다음 단계는 부품 없이 분류기 원형 메뉴 → `TryBuyPart`. 값은 `FullMapConfig_Castle`의 `sorterPartPrices`. 디버그 [최종 형태]는 `CastleWorks.DebugMax`, [구간 건너뛰기]는 `DebugFit(1)`.

#### MassLaunch
[Site/MassLaunch.cs](../Scripts/Site/MassLaunch.cs)

- **역할**: 대방출 — 출고 상자로 게이지가 차면 [대방출!]로 임시 알바를 쏟아낸다(공짜, GDD 13.2).
- **동작**: `StaffService.SpawnTemp`로 명단 밖 알바(`Commute.Temp`, 이동 1.5배)를 만들고 `CannonShow.FireIn`으로 쏜 뒤, 시간이 되면 대포로 내보낸다. 쏟아내는 동안 평소 발사 · 플레이어 탑승을 멈춘다. Ticker로 돈다.
- **연결**: `CannonShow`가 붙이고 주입(`StaffService` · `OrderService` · `Warehouse` · `Registry<StaffWorker>` · `Registry<SharedStorage>` · `Registry<InboundBay>`). 트럭이 떠날 때 `CannonShow.Shipped` → `Charge`. 값은 `CannonShow` Inspector.

#### IObjectPlacing
[Site/IObjectPlacing.cs](../Scripts/Site/IObjectPlacing.cs)

- **역할**: 게임 층이 오브젝트를 정해진 자리에 놓거나 옮기는 포트. `PlaceAt(id, point, yaw, out why)` = 배치 화면 규칙 그대로(검사 · 동선), `MoveTo` = 검사 없이(디버그 최종 형태).
- **연결**: 구현 `UI.ObjectPlacer`(→ `ObjectAutoFill`). 쓰는 곳 `FullMapStart` · `TrainLandmark`(역 놓기) · `CenterSkip`(구간 건너뛰기).

### 7.13 Rail — 기차

#### RailTrack
[Rail/RailTrack.cs](../Scripts/Rail/RailTrack.cs)

- **역할**: 깔린 레일 하나: 고리(`RailLoop`)를 따라 직선(1m) · 곡선(반지름 3m) 조각을 놓고 재질마다 메시 하나로 합친다.
- **동작**: 길은 막지 않는다(충돌체 없음). 다른 오브젝트는 레일 위에 못 놓고(`ObjectRules.CanPlaceAt`), 오브젝트 · 사장실 위로는 레일을 못 깐다(`Block` · `Obstacles` — 열린 구역 밖 · 몸체). `Near` = 레일 둘레 0.5m 칸 → 레일 거리, `OnTrack` = 레일 위인가.
- **연결**: `Areas` · `IPlacementSpace` · `SiteGrid` · `RailNetwork` 주입. 그리기 화면 `UI.RailPlacer`.

#### RailLoop · TrainRules
[Rail/RailLoop.cs](../Scripts/Rail/RailLoop.cs) · [Rail/TrainRules.cs](../Scripts/Rail/TrainRules.cs)

- **역할**: 계산만. `RailLoop` = 이어진 레일 고리(1m 격자 모서리 → 직선 + 반지름 3m 90° 곡선), 거리(m)로 자리와 앞 방향. 거리 0 = 첫 모서리의 곡선이 끝난 자리. `TrainRules` = 실을 칸(짐칸 하나에 같은 종류만) · 내릴 구역 · 떠나는 때 · 탈지 걸을지.
- **연결**: 점검 메뉴 `APC/Test/레일 자가 점검`(`RailSelfTest`).

#### RailStation · PlatformZone
[Rail/RailStation.cs](../Scripts/Rail/RailStation.cs) · [Rail/PlatformZone.cs](../Scripts/Rail/PlatformZone.cs)

- **역할**: 정차 지점 (GDD 7.8). 기찻길 위(4 × 4m)에 놓으면 승강장이 비어 있는 옆에 저절로 선다. 상자는 쌓아 두지 않는다 — `PlatformZone`(운반 존)에서 기차가 서 있는 동안 사람이 든 상자를 짐칸에 싣고, 이 구역에 내릴 상자를 집는다.
- **동작**: 상자가 내릴 곳은 역이 아니라 구역(`District` = 알바의 `WorkZone`)이다. `Boards(cargo)` = 이 역에서 태울 상자인가(내릴 구역이 다른 곳). `CollectWaiting` = 여기서 태울 상자 수(분류기의 나오는 자리 + 승강장에서 든 것). 레일에 안 닿으면(`OnRail` 거짓) 쉬는 역이다.
- **건너편 승강장**: 프리팹 `Across`(`Side`와 같은 발판 · 존). `LookAcross`가 0.5초마다 그 자리가 비었는지 보고 켜고 끈다. 건물 배치를 막지 않는다(`PlacedObject.Unguarded`). 알바는 `StaffTargeting`이 같은 역의 두 존 중 가까운 쪽을 고른다. 보이는 발판(`Side/Art` · `RailStation_Pad_Mesh`)과 존 크기가 다르면 `RailStationTests`가 실패한다.
- **연결**: `RailNetwork` · `RailTrack` · `IPlacementSpace` 주입. 카탈로그 id = `RailStation.Id`. `PlatformZone`의 바닥 표시는 플레이어가 가까울 때만 보인다(`CargoZone.MarksNear`).

#### RailNetwork
[Rail/RailNetwork.cs](../Scripts/Rail/RailNetwork.cs)

- **역할**: 역 · 기차 전체 질의 (씬 서비스). ① 내릴 구역: 받을 곳(분류기 투입구 · 그 품목 적재함)의 빈자리 − 그리로 정해진 상자(기차 + 손)가 가장 많은 구역(`RouteLife`초 동안 기억), `InDistrict` = 상자가 이 구역 것인가, `WorthRiding` = 걷기보다 기차가 나은가. ② 오가는 수: 기차에 실린 상자 수 — 적재함 · 분류기가 넘치게 보내지 않도록 들고 있는 수처럼 센다.
- **동작**: 바뀐 표시가 있을 때만 다시 센다. 역이 옮겨지면 `StationsMoved`.
- **연결**: `GameLifetimeScope` 함수 등록. 쓰는 곳 `RailStation` · `TrainService` · `ShelfZone` · `StaffTargeting` · `Warehouse`.

#### TrainService
[Rail/TrainService.cs](../Scripts/Rail/TrainService.cs)

- **역할**: 레일을 도는 기차 전부: 기관차 + 짐칸(칸마다 상자 8개), 한 방향.
- **동작**: 싣거나 내릴 것이 있는 역에만 서고, 그때 나와 있는 상자를 다 싣고 내리거나(`TrainRules`) `StationWait`초가 지나면 떠난다. 역에 **서 있는** 기차가 길을 막으면 알바는 기다리지 않고 가까운 끝으로 돌아간다(`StaffWorker.GoAround`). 짐칸은 `Load` · `Unload`. 알바는 기차가 지나갈 레일 앞에서 멈춰 기다리고(`KeepClear` → `StaffWorker.WaitForTrain` · `StaffNav.Nudge`), 이미 레일 위에 있으면 기차가 멈춰 준다. 앞 기차와 차 길이 + 2m. 물리 · Animator 없이 Update 하나가 모두 옮기고, 차량은 다시 쓴다. 실린 상자는 `BoxScale`배로 줄고, 내리면 `CarryStack` · `CargoPile`이 되돌린다.
- **연결**: `FullMap` · `RailNetwork` · `RailTrack` · `Registry<RailStation>` · `Registry<StaffWorker>` 주입. 점검 메뉴 `APC/Test/기차 상자 수 점검`.
- **주의**: 기관차 · 짐칸 메시(`Prop_6_release/Train_Engine.asset` · `Train_Car.asset`)는 `Train.fbx`를 나눈 사본이라 FBX가 바뀌면 다시 나눠야 한다. 굴뚝 연기는 `Train_Engine` 프리팹 `Art/ChimneySmoke` 파티클(`rateOverDistance` — 움직일 때만 뿜음, 한 대에 최대 20개). 플레이어는 대상이 아님. 기다리다 6초가 지나면 지나가므로 드물게 겹칠 수 있다.

#### TrainLandmark · RailDrawZone · IRailDrawing
[Rail/TrainLandmark.cs](../Scripts/Rail/TrainLandmark.cs) · [Rail/RailDrawZone.cs](../Scripts/Rail/RailDrawZone.cs) · [Rail/IRailDrawing.cs](../Scripts/Rail/IRailDrawing.cs)

- **역할**: `TrainLandmark` = 기차역 건물 — 놓으면 바로 열리고 정차 지점 2개를 준다(`CenterArranger.GiveStations`). 기차 수는 상점에서 산 `Train` 수를 따라간다. `RailDrawZone` = 그 앞 [레일 그리기] 자리(게이지를 채우면 그리기 화면). `IRailDrawing` = 그리기 화면 포트.
- **연결**: 그리기 화면은 UI 층(`UI.RailPlacer`)이라 포트로 부른다. 짐칸 수 · 속도는 `FullMapConfig` `임시`. 디버그 [최종 형태]는 `DebugMax`(열기 · 기찻길 · 기차 채우기).

### 7.14 Visuals — 그림 · 월드 표시

#### FloatingNotice
[Visuals/FloatingNotice.cs](../Scripts/Visuals/FloatingNotice.cs)

- **역할**: 월드에 잠깐 떠올랐다(0.8m, 1초) 사라지는 빨간 알림 글자 (static). `Show(template, position, text)` — 원본 월드 글자(폰트 · 외곽선 · `Billboard`)를 복제해 쓴다. 재질은 `CarryConfig.noticeMaterial`(`Fonts/TmoneyRoundWindExtraBold SDF Outline Overlay`, TMP Overlay)로 바꿔 **건물 · 지붕에 가리지 않는다** (원본과 아틀라스가 같을 때만). 그림(`ShowIcon`)은 그대로 가려질 수 있음.
- **그림**: `ShowIcon(sprite, position, height)` — SpriteRenderer를 만들어 카메라를 보게 두고 같은 연출(떠오르며 투명). '넣을 수 없음' = `CarryConfig.cannotDropIcon`(`Art/Temp/candoit`, 높이 1.2m), `CargoZone.NoticeCannotDrop`.
- **연결**: `CargoZone.Notice`(꽉 찼을 때 느낌표 그림) · `NoticeCannotDrop`(넣을 수 없음)을 `TruckPickupZone` · `StorageZone` · `ShelfZone` · `TruckLoadZone` · `WrapZone` · `PlatformZone`이 부른다. 글자(`Show`)는 `StorageRepair` · `WrapHall`이 쓴다.

#### UIShape
[Visuals/UIShape.cs](../Scripts/Visuals/UIShape.cs)

- **역할**: 스프라이트 없이 정점으로 그리는 UI 도형 — 원 · 고리 · 둥근 사각형(위 모서리만 가능) + 안쪽 테두리. 같은 파일의 정적 `UIMesh`(부채꼴 · 타원 · 고리 · 둥근 사각형 · 볼록 다각형 넓히기 · 굵은 선)를 열쇠 · 고리 · 별 그래픽이 같이 쓴다.
- **주의**: 텍스처가 기본 흰색 하나라 같은 Canvas 안 다른 정점 도형과 한 드로우콜로 묶인다(사이에 글자가 겹치면 나뉨). `UIMesh`는 공용 버퍼를 써서 할당이 없고 메인 스레드 전용.

#### CashFlyEffect
[Visuals/CashFlyEffect.cs](../Scripts/Visuals/CashFlyEffect.cs)

- **역할**: 주운 현금이 HUD 돈 칸 아이콘으로 날아가는 연출과 줍는 사람 머리 위 `+금액`. 돈은 줍는 순간 지갑에 이미 들어갔다.
- **동작**: `Fly(월드 위치)` — 달러 아이콘이 포물선(2차 베지어)으로 날아가 작아지고 도착하면 돈 칸 아이콘이 튄다. `PopAmount(줍는 사람, 금액)` — 머리 위에 떠오르며 흐려지고, `mergeWindow` 안에 또 주우면 같은 글자에 더한다. 둘 다 풀로 다시 쓴다. 속도 · 크기 그래프는 `CashFlyConfig`.
- **연결**: `DroppedCash`(돈다발) · `TruckPickupZone`(황금 트럭). HUD Canvas 아래 `CashFly` 전체 층(레이캐스트 안 막음).

#### Billboard · Billboards
[Visuals/Billboard.cs](../Scripts/Visuals/Billboard.cs)

- **역할**: 월드 글자(수량 등)가 항상 카메라를 보게 한다 (매 프레임 카메라 회전을 복사).
- **동작**: `PullToCamera`(m, 기본 0) > 0이면 놓인 자리(부모 로컬 기억)에서 카메라 쪽으로 그만큼 당겨 그린다 — 정사영이라 크기 · 화면 위치는 그대로, 앞에 그려질 뿐 (보관 수량 글자 = `StorageOverflow.LabelPull`).
- **겹침 밀어내기**: `KeepApart(글자)`를 부른 글자끼리(선반 `Shelf` · 팔레트 `SharedStorage`) 화면에서 겹치면 밀어낸다. 0.2초마다 한 번 `Spread`가 카메라 평면의 글자 네모를 모아 `Separate`(적게 겹친 축으로 반씩, 최대 16번)로 풀고, 글자마다 초당 8m로 그 자리까지 옮긴다. 줌아웃으로 꺼진 글자 · 빈 글자는 뺀다. 점검 메뉴 `APC/Test/글자 밀어내기 자가 점검`(`LabelSpreadSelfTest`).
- **주의**: 당기는 중엔 기억한 자리로 매 프레임 되돌리므로 `transform`을 직접 옮겨도 소용없다 — 높이는 `SetHeight(y)`로.

#### WallCutout
[Visuals/WallCutout.cs](../Scripts/Visuals/WallCutout.cs) · [Visuals/WallCutout.Occluders.cs](../Scripts/Visuals/WallCutout.Occluders.cs)

- **역할**: 플레이어를 가리는 벽 · 건물 · 배경에 원형 구멍을 뚫는다(`Shaders/WallCutout.hlsl`, 셰이더 키워드 `_WALL_CUTOUT`). `Player`에 붙는다. 에셋은 안 고치고 Play 중에만 재질 사본을 끼운다.
- **구멍 자리**: 매 프레임 플레이어(몸 가운데 + 발)와 잠긴 구역 발판(`ExpansionPad`)의 위치 · 반지름을 전역 배열(최대 8개)로 넘긴다. 셰이더는 카메라 쪽에 있는 면만 뚫고, 바닥에서 `baseHeight`(0.4m) 아래 밑동은 남긴다. 외곽선 패스는 밑동도 버린다 — 잘린 윗구멍으로 뒷면이 검게 보이지 않게.
- **벽 · 배경**: 이름이 `structurePrefixes`(wall_ · pillar_ · window_ · parking · street_lamp …)로 시작하는 렌더러를 찾는다. 켜질 때와 `SiteGrid.OnUnlocked` · `OnMoved` 때만 한 번 훑는다. `SiteWalls`가 세운 벽은 `Adopt`로 바로 넘겨받는다.
- **그 밖의 오브젝트**(`Occluders`): `SiteGrid` 자식과 씬 맨 위 오브젝트를 한 프레임에 하나씩 훑어 모으고, 0.1초마다 구멍과 겹치는 것만 재질 사본을 끼운다(`CutShelf`). 빼는 것은 `Excluded` 한 곳에서 정한다 — 선반 · 나무 · 간판 · 기차 · 크레인 · 작업대 · 상하차 출구 · 캐릭터 · 옮기는 상자 · 글자 · 방 안 오브젝트. 잘린 건물 단면은 `CutoutCap`이 채운다.
- **사장실 벽**: 스캔으로 뚫지 않고 `SiteWalls`가 가리는 변만 `Force`로 뚫는다.
- **렌더링 레이어 비트**: 6(`KeepLayerBit`) = 안 뚫음(북 · 서쪽 벽, 출구), 5(`ForceLayerBit`) = 가린다고 이미 정한 방 벽, 4(`CornerLayerBit`) = 그중 모서리, 8 = 선반처럼 판이 여러 장인 모델.
- **주의**: `SiteWalls` 반투명(`WallFadeConfig.enabled`)과 같이 켜면 같은 재질을 둘이 바꿔 충돌한다 — 하나만 켠다. 땅 열림 · 이동 신호 없이 벽을 새로 만드는 코드를 더하면 그 벽에는 구멍이 안 난다. 훑는 시간은 정적 `LastScanMs` · `MaxScanMs` · `ScanCount`로 남아 `PerformanceHUD`가 보여 준다.

#### CutoutCap
[Visuals/CutoutCap.cs](../Scripts/Visuals/CutoutCap.cs)

- **역할**: 컷아웃으로 잘린 면을 채우는 판. 건물을 밑동 높이(`WallCutout.baseHeight`)에서 수평으로 자른 단면을 가장 긴 벽의 재질로 칠한다.
- **동작**: `WallCutout.UpdateCaps`가 건물이 처음 뚫릴 때 `Create`로 한 번 만들고 뚫린 동안만 켠다. `Slice`는 0.05m 줄마다 벽을 만난 순서로 안쪽을 찾는다 — 두 방향 중 둘레가 덜 끊긴 쪽, 안 닫힌 줄(한 겹짜리 문틀)은 앞뒤 줄 중 좁은 쪽을 따른다.
- **주의**: 모델 fbx는 **Read/Write를 켠다** — 꺼진 조각은 단면에서 빠진다. 만든 뒤 밑동 모양이 바뀌어도 다시 만들지 않는다. 테스트 `CutoutCapTests`.

#### DayLighting
[Visuals/DayLighting.cs](../Scripts/Visuals/DayLighting.cs) · 셰이더 쪽 `Shaders/APC_DayTint.hlsl`(`ApplyDayTint`, `APC/Flat` · `APC/Toon` · `APC/ParticleFlat`이 부름)

- **역할**: 시간대 조명 — 건물(열린 칸) 밖은 시간대 색, 안은 늘 낮. 지금 게임은 하루 내내 오전 색(흰색)이고, 오후 · 새벽은 디버그 단추(`ForcePart`)에서만 켠다.
- **동작**: 방향광 · 주변광은 건드리지 않는다. `SiteGrid.OpenedCells`로 칸 마스크를 만들어 전역 값으로 넘기면(땅이 열리면 다시) 각 물체의 셰이더가 안팎 색을 곱한다. 실외 색은 `transitionSeconds` 동안 바뀐다.
- **하늘**: 카메라를 단색 지우기로 바꾸고 매 프레임 색을 넣는다. 잔디색(`CenterConfig.LawnColor`)이라 땅이 가장 넓을 때 화면 구석(잔디 바닥 끝 바깥)이 이어져 보인다. 사장실 방 안에서만 원래 색.
- **문 빛**: 새벽 색일 때 게이트 문(`Registry<InboundBay>` · `Registry<OutboundBay>`)으로 실내 빛이 툰 빛기둥처럼 새어 나온다. Light 없이 바깥 색을 곱하지 않는 자리만 셰이더가 셈한다.
- **연결**: 씬에 없으면 `DayService`가 붙인다.
- **주의**: 전역 값이 0이면 셰이더는 아무것도 안 바꾼다(에디터). 벽은 경계에 걸쳐 있어 바깥 면 = 실외 색, 안쪽 면 = 실내 색이다.

#### SizedModel
[Visuals/SizedModel.cs](../Scripts/Visuals/SizedModel.cs)

- **역할**: `CenterSizeConfig` 배율을 모델에만 건다 (겉모습만).
- **동작**: `Attach(주인, database, 배율 고르기, 모델, 건 뒤, 같이 올릴 것…)`. 모델에 붙은 `BoxCollider` · `NavMeshObstacle`은 거꾸로 나눠 실제 크기를 지키고, 이름표 · 손 자리는 크기는 두고 위치만 옮긴다. 인스펙터에서 값을 바꾸면(`EditorValuesChanged`) 바로 다시 건다.
- **연결**: `PlacedObject.Start`(건물 · 선반 · 게이트, 모델 = `ModelOf`: `ShelfModel` · `Art` · `Models` · `CatGate` · `Box_Interaction`), `SharedStorage`(하차 팔레트 — 통 벽에 걸고 `Resize`가 쌓인 상자 · 자리도 같은 배율로), `StaffWorker.Wear` · `PlayerSetup`(`CarryMaxIndicator.HeadScale`도), `TrainService.Take`. 트럭은 뒷면을 다시 맞춰야 해 `TruckRig.Fit`이, 대포는 기둥 높이와 같이 `CannonShow.FitHeight`가 직접 읽는다.
- **주의**: 크기 연출이 도는 노드에 걸면 연출이 배율을 덮는다 — 연출은 `Art` 안쪽 노드에 건다. 새 건물을 넣으면 `CenterSizeConfig.Of`에도 줄을 넣는다(`CenterConfigTests`가 잡음).

#### BlobShadow
[Visuals/BlobShadow.cs](../Scripts/Visuals/BlobShadow.cs) · 셰이더 `Shaders/BlobShadow.shader`(`APC/BlobShadow`) · 재질 `Resources/M_BlobShadow`

- **역할**: 캐릭터 발밑 원형 그림자. 메인 라이트 그림자(Mobile · PC 렌더 에셋 모두 끔)를 대신한다.
- **동작**: 정적 `Attach(대상, 지름)` — 자식 `BlobShadow` 쿼드(내장 Quad, 바닥에 눕힘, 발 위 0.14m — 바닥 타일 윗면 0.117 위)를 만들거나 지름만 바꾼다. 셰이더는 곱하기 합성 + UV 가운데에서 멀수록 옅게(텍스처 없음), SRP Batcher.
- **연결**: `PlayerSetup.Start` · `StaffWorker.SetRole`(1.1m), `TruckRig`(발자국 네모), `TrainService.AttachShadow`, `PlayerSetup.ToolShadow`(도구 — 플레이어 자식). 겹이름 `Attach(대상, 이름, 가로 · 세로 지름, 로컬 중심)`은 타원을 만든다.
- **디버그**: `SetHidden(bool)` — 블롭과 실시간 그림자(`SunShadows`)를 끄고 켠다. 새로 붙는 그림자도 `Hidden`을 따른다. DebugMenu Site 줄 `Shadows` · 설정 창 그림자 토글. **기본 켬**. 블롭은 저사양 등급에서만 그린다(보통 등급은 `SunShadows`).
- **주의**: GPU 인스턴싱(`Graphics.RenderMeshInstanced` · 재질 인스턴싱)으로는 이 프로젝트에서 그려지지 않아 뺐다(원인 미확인). 보통 등급에서는 움직이는 것 · 정적 물체 모두 `SunShadows`(R15), 블롭은 저사양 등급 대신용.

#### DecalBatch
[Visuals/DecalBatch.cs](../Scripts/Visuals/DecalBatch.cs) · 재질 `Resources/M_BlobShadow` · `Resources/M_RoleRing`(`APC/Flat` + `_LAMBERT` · `_VERTEX_COLOR`)

- **역할**: 움직이는 바닥 판 — 블롭 그림자 · 알바 역할 원판 — 을 종류마다 메시 하나로 그린다. 전엔 판마다 렌더러였고 원판은 MaterialPropertyBlock이라 SRP Batcher로도 안 묶였다.
- **동작**: static `AddBlob(표시)` · `AddRing(표시)` → `Decal`(`Marker` · `Color`). 처음 부를 때 `DecalBatch` 오브젝트와 `Blobs` · `RoleRings` 자식 렌더러(그림자 끔)를 만든다. `[DefaultExecutionOrder(1000)]` `LateUpdate`에서 켜진 표시마다 판(블롭 = 1 × 1 쿼드, 원판 = 로컬 y 1 · 반지름 0.5 · 20조각 원)을 월드 꼭짓점으로 다시 쓴다. 판 수가 바뀔 때만 삼각형 · UV를 다시 만든다. 원판 색은 정점 색(선형 공간이면 `.linear`로 바꿔 넣음). 지워진 표시는 빼고, 꺼진 표시는 건너뛰며, 블롭은 `BlobShadow.Hidden`이면 안 그린다.
- **연결**: `BlobShadow.Attach`, `StaffWorker.Awake`(`body` 원판).
- **주의**: Play 중이 아니거나 재질이 없으면 null(부르는 쪽이 옛 방식으로). `_VERTEX_COLOR`는 `shader_feature_local`이라 `M_RoleRing` 에셋이 켜 두어야 빌드에 들어간다. 측정(줌아웃, 알바 40명, 같은 프레임): 옛 원판 404 Batches · SetPass 77 → 382 · 51.

#### Footprints
[Visuals/Footprints.cs](../Scripts/Visuals/Footprints.cs) · 재질 `Art/VFX/Footprint/M_Footprint`(`APC/ParticleFlat`) · 그림 `T_Footprint.png`

- **역할**: 플레이어 · 걷는 알바의 발자국과 걷기 먼지. 씬의 `Footprints` 오브젝트 하나(ParticleSystem)를 모두가 같이 쓴다 = 드로 1.
- **동작**: `LateUpdate`에서 플레이어와 알바가 `stride`(0.7m) 움직일 때마다 왼 · 오른쪽(`side` 0.2m) 번갈아 자국 1개와 먼지를 찍는다. 끌려가는 중(`Dragged`)이거나 순간이동이면 안 찍는다. 화면 밖이거나 줌아웃(`CameraRig.ZoomedOut`)이면 안 찍는다.
- **연결**: 수명 1초 · 크기 0.7 · 색 · 옅어짐(0.3초 뒤부터)은 같은 오브젝트의 ParticleSystem 인스펙터에서.
- **주의**: 걷기 먼지(`VFX_WalkDust`)를 알바마다 붙이지 않는다 — 100명이면 매 프레임 비용이 된다.

#### SunShadows
[Visuals/SunShadows.cs](../Scripts/Visuals/SunShadows.cs) · 셰이더 `Shaders/FloorShadow.shader`(`APC/FloorShadow`) · `Shaders/ShadowCaster.hlsl` · 재질 `Resources/M_FloorShadow`

- **역할**: 방향광 실시간 그림자 (R15, GDD 14.2).
- **동작**: 바닥 높이(0.13m)의 큰 판 하나가 메인 라이트 그림자 지도를 9점 평균해 곱하기로 어둡게 한다. 빛 방향 = 셰이딩 빛 방위 + `SunTurn` 89°, 기울기 `SunTilt` 38° `임시`. 그림자 거리를 화면에 보이는 바닥까지로 맞추고(LateUpdate → Ticker `ILateUpdate`), 끝날 때 렌더 에셋 값을 되돌린다.
- **연결**: `SiteGrid.Awake`가 붙인다. 방향은 `CameraRig.TurnSun`이 시점과 같이 돌린다. `BlobShadow.Hidden`(설정 · 디버그 토글, 기본 켬)이거나 `GraphicsTier.Low`면 빛과 판을 끈다.
- **주의**: 물체 윗면 · 옆면에는 그림자가 안 생긴다. 벽은 드리우지 않는다(`SiteWalls.NoShadow` · `WallFadeTarget`). 새 월드 셰이더는 `ShadowCaster` 패스를 넣는다(`APC/SoftTone` · `Flat` · `MatCap` · `MatCapToon` · `Toon`에 있음).

#### PaletteShade
[Visuals/PaletteShade.cs](../Scripts/Visuals/PaletteShade.cs) · 재질 `Art/Materials/M_PropUnlit`(URP Unlit + `Color_Pallet`) · 버퍼 `Art/PaletteShade/{프리팹}.asset`

- **역할**: 팔레트 셰이딩. 메시는 원본 fbx 그대로, 회전(0 · 90 · 180 · 270°)마다 UV0만 담은 버퍼를 `additionalVertexStreams`로 붙여 면마다 팔레트 칸(밝기)을 바꾼다. 언릿이라 게임 라이트를 안 받는다.
- **동작**: `Start`에서 한 번, 그리고 `Refresh(root)`(아래 전부)를 부를 때만 월드 y 회전(`Rotation`, 90° 단위)의 버퍼를 붙인다. 매 프레임 보지 않는다.
- **연결**: `Refresh` 호출 = `ObjectPlacer.RotateSelected` · 되돌리기, `SiteGrid.RestoreModule`. `ApcTestTool`이 붙이고 채운다.
- **주의**: 실행 중 오브젝트를 돌리는 코드를 새로 넣으면 `Refresh`를 부른다. 버퍼를 붙인 렌더러는 정적 · 동적 배칭에서 빠진다(SRP 배처는 유지).

#### BoneSkin
[Visuals/BoneSkin.cs](../Scripts/Visuals/BoneSkin.cs) · [Data/BoneSkinSet.cs](../Scripts/Data/BoneSkinSet.cs) · [Editor/BoneSkinBaker.cs](../Scripts/Editor/BoneSkinBaker.cs)

- **역할**: 본 베이킹 — 알바를 Animator · 스킨 메시 없이, 미리 구운 뼈 행렬 텍스처로 셰이더(`Shaders/BoneSkin.hlsl`)가 움직인다. 플레이어만 Animator.
- **굽기**: 메뉴 `APC > Art > Bake Worker Animations`(`BoneSkinBaker`) → `Data/BoneSkinSet.asset`(모델 14종 × 동작 11개, 1.8MB, `GameDatabase.BoneSkins`). 게임 중에는 굽지 않는다.
- **동작**: `Create`가 모델 아래 `BakedSkin`(`MeshRenderer`)을 만들고, `Play(상태)`가 바뀔 때만 값 4개를 재질 블록에 넣는다. `FollowHead`를 부르면 멈춰 있는 머리뼈를 구운 자리로 매 프레임 옮긴다(대방출 머리띠).
- **연결**: `SkinnedCombine.Combine(모델, BoneSkins)`이 만들고 Animator를 끈다. `CharacterAnimator`가 상태마다 부름. `ObserveOutline`(탭) · `WallCutout`(가림 제외)는 이름 `BakedSkin`으로 알아본다.
- **주의**: 모델 · 애니를 바꾸면 **다시 굽는다** — 안 구우면 옛 동작이 나온다(콘솔 경고 · `BoneSkinTests`가 알림, 뼈 수까지 다르면 에러를 찍고 Animator로 그림). 동작을 더하면 `BoneSkinSet.States`에도. 뼈에 물건을 붙이려면 `FollowHead`처럼 따로 옮겨야 한다. `APC/Toon`에 패스를 더하면 `APC_BONE_SKIN`도 넣는다. 섞는 시간 0.12초 · 30fps는 셰이더와 같은 값. `M_Toon`의 GPU 인스턴싱을 끄면 빌드에서 변형이 빠진다. 비교 = `DebugMenu` `Anim:` 버튼(`BoneSkin.Enabled`, 알바의 지금 모습만).

#### SkinnedCombine
[Visuals/SkinnedCombine.cs](../Scripts/Visuals/SkinnedCombine.cs)

- **역할**: 알바 스킨 메시 합치기 — 드로 줄이기. 알바 1명 = 스킨 메시 6개 × (툰 + 외곽선 2패스 + PC는 깊이 · 노멀) 드로라 100명이면 배치 2000 가까이 됐다.
- **본 베이킹**: `Combine(루트, BoneSkins)`이면 합친 메시에 뼈 번호 · 가중치를 uv4 · uv5로 넣고 스킨 렌더러 대신 `BoneSkin`을 만든다. 아래 스킨 렌더러 길은 비교할 때 · 구운 것이 없을 때만.
- **동작**: 정적 `Combine(코스튬 루트)` — `StaffWorker.Setup`이 고른 코스튬에 부른다(CharacterToon이 이미 재질을 바꾼 뒤). 켜진 SkinnedMeshRenderer들의 정점 · 노멀 · 탄젠트 · UV · 색 · 뼈 가중치를 이어 붙이고(정점은 원래 메시 공간, bindpose 그대로 — 스킨 결과는 렌더러 위치와 무관), 뼈 배열은 부품 순서대로 이어 붙인다(중복 허용). 재질별 서브메시 → 새 자식 `CombinedSkin` 렌더러 하나, 원래 부품은 끈다(남겨 둠). 재질 2~4개가 셰이더 · 값 · 켜진 패스가 같고 텍스처만 다르면(유니폼 피부 · 옷 · 머리) `Graphics.CopyTexture`로 2×2 아틀라스(GPU만, 기기 압축 형식 그대로, 밉은 압축 블록 크기까지) + UV를 칸으로 옮겨 **서브메시 1개 · 공유 재질 1개**. 합친 메시 · 아틀라스는 코스튬(메시 · 재질 묶음)마다 한 번 만들어 캐시.
- **주의**: 메시 fbx는 Read/Write를 켠다(`Art/Model/Worker` — 꺼져 있으면 합치지 않는다). UV가 0~1 밖이면 아틀라스가 깨진다. 아틀라스 텍스처 형식을 기기가 못 쓰거나 크기가 압축 블록으로 나누어떨어지지 않으면 아틀라스 없이 합친다. 합친 뒤 `Animator.Rebind`가 필요하다 — 안 하면 늘 안 보임으로 판단해 뼈가 멈춘다. 플레이어는 합치지 않는다.

#### CharacterToon
[Visuals/CharacterToon.cs](../Scripts/Visuals/CharacterToon.cs)

- **역할**: 캐릭터 툰 + 검정 외곽선. 켜지면 자식 `SkinnedMeshRenderer`(꺼진 코스튬 포함)의 URP Lit 재질을 "원래 재질 사본 + `M_Toon`(`APC/Toon`, `Shaders/Toon/APC_Toon.shader`) 셰이더"로 바꾼다. 외곽선은 같은 셰이더의 Outline 3패스라 슬롯을 붙이지 않는다(2026-11-24부터. 전엔 마지막 슬롯에 `M_Outline`을 붙여 마지막 서브메시에만 선이 생겼고, 지금은 서브메시마다 생김). Lit에 없는 값(그림자 · 외곽선)은 `M_Toon`에서 복사, 사본은 `OutlineOuter` 끔. `outline` 체크를 끄면 외곽선 패스도 끔. 끄면 되돌림. 들고 있는 상자(MeshRenderer)는 건드리지 않음. 툰 사본은 `OnDestroy`에서만 지운다 — 합친 스킨(`SkinnedCombine`, 아틀라스 없을 때)이 사본을 직접 들고 있다.
- **연결**: 씬 `Player` · `StaffWorker` 프리팹 루트 (MCP).
- **주의**: Shader Graph → HLSL(같은 화면, 픽셀 차이 0). 그래프처럼 라이트 색 · 그림자 받기 · 안개 · `_BaseMap` 타일링은 안 쓰고 SSAO는 곱한다. 패스 = ForwardToon · ShadowCaster · DepthOnly · DepthNormals · OutlineMask · OutlineHull · OutlineOuter · OutlineHidden, 인스턴싱 변형 없음(스킨 메시 전용). 외곽선은 원래 노멀로만 민다 — 캐릭터 메시에는 uv3가 없고, 없는 채널은 0이 아니라 uv0이 읽혀 선이 한쪽으로 쏠리고 끊긴다(2026-12-30). 스텐실 규칙을 바꾸면 `APC_OutlineStencil.shader`와 함께 고친다(함수는 `Shaders/Outline/APC_Outline.hlsl` 공용). APC_Toon은 그림자색 = 채도(원색, `_ShadowSaturation` 0~3, 기본 1) × 명도(`_ShadowBrightness` 0~1, 기본 0.5) × 색조(`_BaseMap` A채널로 `_ShadowWarmColor`(검정) ↔ `_ShadowCoolColor`(흰색) 섞음, 둘 다 기본 흰색), 밝은 쪽 = 원색으로 따로 만든 뒤 빛 경계로 섞는다. 경계는 `smoothstep(0.5 ± _ShadowSoftness, N·L)`(0.001~0.5, 기본 0.1)로 그라데이션. 이 네 값은 Lit 재질에 없어서 사본을 만들 때 `M_Toon` 값을 복사한다. 사본은 켜질 때 만드므로 Play 중에 M_Toon 값을 바꾸면 컴포넌트를 껐다 켜야 반영된다.

#### ObserveOutline · ObserveOutlinePicker
[Visuals/ObserveOutline.cs](../Scripts/Visuals/ObserveOutline.cs) · [Visuals/ObserveOutlinePicker.cs](../Scripts/Visuals/ObserveOutlinePicker.cs)

- **역할**: 알바를 탭하면 외곽선을 흰색(`M_Outline_Observed`)으로 (한 번에 한 명, 다시 탭 · 빈 곳 탭 = 해제). Picker는 Play 시작 때 스스로 생김(DontDestroyOnLoad), 렌더러 범위로 고름(콜라이더 없음), 드래그 · UI 탭 무시.
- **동작**: 외곽선 슬롯(`APC/OutlineStencil`)은 `M_Outline_Observed`로, 툰 재질(`_StencilGroup` 있음)은 관찰 사본(그룹 255 · 색 · 바깥 테두리를 `M_Outline_Observed` 값으로, `OutlineOuter` 켬)으로 바꾼다. 사본은 해제 때 지움.
- **연결**: `ObserveOutline`은 `StaffWorker` 프리팹 루트.

#### OutlinePasses
[Visuals/OutlinePasses.cs](../Scripts/Visuals/OutlinePasses.cs)

- **역할**: 외곽선 셰이더(`APC/OutlineStencil` · `APC/Toon`)의 LightMode 패스 4개(Mask · Hull · Outer · Hidden)를 카메라마다 넣는다 — 렌더러 에셋 수정 없음. Play 중에만(편집 화면엔 외곽선 없음).
- **관찰 외곽선** (2026-12-30): `Enabled`가 꺼져 있어도 흰 외곽선이 켜진 동안(`Observed` > 0, `ObserveOutline`이 셈)은 Mask를 넣는다 — 없으면 팔 · 조끼 안쪽에도 흰 줄이 생긴다. 저사양도 같다. `APC/Toon`의 Outer는 양면으로 그린다 — 치마 밑단처럼 뚫린 메시는 뒷면만으로 선이 안 나온다(몸 위는 Mask가 막음).
- **가려진 알바 외곽선** (2026-12-30): `APC/Toon`의 `OutlineHidden`(ZTest Greater, 흰색). 몸 자리는 `ForwardToon`이 가려진 픽셀까지 스텐실 비트 32로 남겨 피한다(2026-12-31, 옛: 별도 몸 가리기 패스) — 다른 외곽선 패스는 비트 32를 건드리지 않는다(WriteMask 223). 본 베이킹한 알바만 그린다(`_BONE_SKIN`). 줌아웃(`GameZoomedOut`)이면 넣지 않는다(2026-12-31). 가까운 가림을 무시하는 거리는 셰이더의 `HIDDEN_GAP`. 캐릭터가 아닌 `APC/Toon` 재질(동물 트럭 2 · `M_Station`)은 `_BodyBit` 0 · `OutlineHidden` 끔 — 새로 만들 때도 그렇게 한다(안 하면 그 모양대로 뒤쪽 알바의 테두리가 지워진다).
- **주의**: 렌더러 에셋에 같은 LightMode Render Objects 피처를 넣으면 두 번 그려진다. 에디터 `OutlineValidator`가 확인.

#### GraphicsTier
[Visuals/GraphicsTier.cs](../Scripts/Visuals/GraphicsTier.cs)

- **역할**: 저사양 등급. 기기 RAM 4GB 이하(`LowMemoryMb` `임시`)면 `Low` — 렌더 배율 0.65(`LowRenderScale`), `OutlinePasses`가 Mask를 뺀다(흰 외곽선이 켜진 동안은 넣음), GPU Resident Drawer 끔(2026-12-31).
- **연결**: `GameManager.Awake`가 `Apply` 한 번. 결과는 로그 `[GraphicsTier] RAM …MB → 저사양/보통`.
- **주의**: 에디터는 건너뛴다(렌더 에셋 자산 `renderScale`을 고치게 됨). fuffi(2.8GB) = 저사양, 8GB 테스트 기기 = 보통.

#### PropPalette
[Visuals/PropPalette.cs](../Scripts/Visuals/PropPalette.cs)

- **역할**: 모델 색 팔레트 고르기. 새 모델(`Art/Model/Prop`)과 옛 모델(`Art/Model/Prop_old`)은 팔레트 텍스처가 달라, 갈아 끼운 모델에 `M_Prop`(새) 또는 `M_Prop_Old`(옛)를 입힌다. 정적 `Pick(fbx 재질, modern, legacy)` · `Apply(렌더러, modern, legacy)`.
- **동작**: fbx 렌더러 재질이 이미 legacy(`M_Prop_Old`)면 옛 모델로 본다 — fbx는 가져올 때 폴더대로 `M_Prop` · `M_Prop_Old`를 입고 나온다(`FlatMaterialImport` v4).
- **주의**: 그래서 `M_Prop`과 `M_Prop2`는 **셰이더를 늘 같이** 바꾼다 — 한쪽만 바꾸면 Prop_2가 `M_Prop`(다른 팔레트)으로 갈아 끼워진다. 지금 둘 다 `APC/MatCapToon`.
- **연결**: `Cargo.ShowModel` · `TruckRig`가 `LogisticsConfig.LegacyPropMaterial`(M_Prop_Old)과 함께 부른다.
- **주의**: shortcut — Prop_old 모델이 모두 새 모델로 바뀌면 클래스 · `legacyPropMaterial` · `M_Prop_Old`를 지운다. 프리팹 · 씬에 놓인 옛 모델 렌더러는 `M_Prop_Old`를 직접 단다.

#### CreaseEdges · CreaseLine.hlsl
[Visuals/CreaseEdges.cs](../Scripts/Visuals/CreaseEdges.cs) · `Shaders/CreaseLine.hlsl`

- **역할**: 내부 구분선 — 면이 꺾이는 모서리에 제 색보다 어두운 가는 선. 추가 패스 없음.
- **동작**: 두 삼각형이 나눠 쓰는 변에서 정점 노멀이 약 37도(`CreaseCos` `임시`) 넘게 꺾이면, 그 변까지 거리를 uv2에 굽는다(1 − 거리, 없으면 0 = 선 없음). 셰이더가 화면 픽셀 폭으로 선을 긋고 멀면 옅어진다. 손그림처럼 군데군데 끊기고 진하기가 다르다(물체 좌표 노이즈 — 움직여도 끊긴 자리가 그대로, `APC/Matte`만).
- **연결**: `FlatMaterialImport`가 소품 fbx마다 부른다(바닥 · 벽 재질 `M_PropFloor` 제외). `APC/MatCapToon` · 셰이더 그래프 `APC/Matte`의 `_CreaseColor` · `_CreaseWidth`.
- **주의**: 가져오기 중 `Mesh.Clear`를 부르면 읽기가 막혀 메시가 빈다 — 정점은 뒤에 덧붙인다. `SmoothNormals`보다 먼저 부른다.

#### TintedMaterials
[Visuals/TintedMaterials.cs](../Scripts/Visuals/TintedMaterials.cs)

- **역할**: 원본 재질 × 색마다 사본 하나를 만들어 같이 쓴다 — 렌더러마다 `MaterialPropertyBlock`을 넣지 않게.
- **연결**: `Cargo`(캡슐 아래쪽 · 옛 테이프), `Shelf.Setup`(아이콘).
- **주의**: 컷아웃 사본이 끼워진 렌더러에는 부르지 않는다(선반은 컷아웃을 안 끼워 안전). 색이 계속 바뀌는 것에는 쓰지 않는다.

#### StorageGauge
[Visuals/StorageGauge.cs](../Scripts/Visuals/StorageGauge.cs)

- **역할**: 월드 표시: 작은 아이콘 + 게이지 바. 옛 글자(`CountLabel` 등) 자리에 붙고 그 글자는 끈다. 대기 트럭 줄은 `Row`, 글자 하나는 `Swap`.
- **동작**: 비면 안 보이고, 거의 찼으면(`warn`) 빨강 + 느낌표로 커진다. 줌아웃이면(부르는 쪽이 넘김) 경고만 남는다. 그림은 코드로 그린 텍스처 한 장 — 모두 같은 재질.
- **연결**: `StorageOverflow.UpdateMark`(0.5초마다) · `OutboundBay`(대기 트럭) · `RailDrawZone`. 게임 층이 쓰므로 Visuals에 있다.

#### SmoothNormals
[Visuals/SmoothNormals.cs](../Scripts/Visuals/SmoothNormals.cs)

- **역할**: 외곽선 헐용 부드러운 노멀을 uv3에 굽는다 — 각진 메시는 모서리 노멀이 면 노멀이라 선이 얇아지고 끊긴다.
- **동작**: 같은 위치(0.1mm로 반올림) 정점들의 서로 다른 노멀 평균. 맞선 노멀(얇은 판 앞뒤)처럼 합이 거의 0이면 원래 노멀.
- **연결**: `FlatMaterialImport`(소품 · 벽 fbx) · `SiteWalls`(합친 벽).
- **주의**: `CombineMeshes`는 uv3를 돌리지 않으므로 합친 메시는 합친 뒤 다시 부른다.

---

## 8. APC.Services — 서버 · 광고

게임 코드를 모르고 Rules 포트(`ISaveStore` · `IServerClock` · `IMetrics` · `IAds`)를 구현한다. 루트 `ProjectLifetimeScope`가 만들어 등록한다.

### 8.1 Server — 서버 연결

#### ServerService · IGameServer · ISaveDao · ServerConfig · Providers
[Server/](../Scripts/Server/)
- **역할 나눔**: `IGameServer` = 초기화 · 로그인 · 서버 시각 + `Save`(`ISaveDao`). `ISaveDao` = 세이브 읽기 · 쓰기 · 지우기(GameSave JSON 한 덩어리를 주고받음, `SaveLoadResult`도 여기). 뒤끝 Base는 `BackendSaveDao`(칼럼 나눔 · 바뀐 칼럼만)로 분리. `ServerService`는 `Server.Save.*`로 부름. **Firebase도 같은 구조**: `FirebaseServer` = 초기화 · 익명 로그인 · 서버 시각만, 세이브 = `FirebaseSaveDao`(Firestore 문서 `users/{uid}`에 뒤끝과 같은 칼럼 이름 · 바뀐 필드만 `SetAsync(MergeAll)` · 같은 바이트 로그). 칼럼 규칙(`Map` · 나누기 `Split` · 합치기 `Merge` · 바뀐 것 `Changed` · `LogSent`)은 공용 `SaveColumns`(Server/) 한 곳 — 칼럼을 더하면 두 서버에 같이 적용. 자가 점검 `APC/Server/세이브 컬럼 자가 점검`(로컬 세이브 나누기 → 합치기 왕복, 뒤끝 = 글자 · Firestore = long).
- **보낸 바이트 로그**: `BackendSaveDao` · `FirebaseSaveDao`가 쓸 때마다 `[Server] 세이브 Update — 컬럼 N개 · 합계B (세이브 전체 B) : 컬럼별 B`. 바이트 = 값을 JSON으로 쓴 UTF-8 크기(HTTP 헤더 빼고). 글자 컬럼이 바뀌면 처음 다른 자리의 앞뒤 40자도 남긴다(`SaveColumns.LogFirstDiff`). 오브젝트 위치는 소수 3자리로 저장한다(`GameSave.Round3`) — 아니면 float 오차 때문에 저장할 때마다 바뀐 것으로 본다.
- **동기 / 비동기**: `ISaveDao.WriteSaveAsync(json, sync)`. `GameSave.Save(sync: true)` = 백그라운드(`OnApplicationPause`) · 종료(`OnApplicationQuit`)만 — 비동기면 프로세스가 먼저 죽어 안 올라감. 나머지(하루 끝 · 배치 · 디버그 · 접속 때 로컬 올리기)는 뒤끝 `UpdateMyData(…, callback)` 비동기 → 끊김 없음. Insert · Load · Delete는 그대로 동기. Firebase는 원래 비동기라 `sync` 무시.
- **유저 지표**: 게임 코드는 주입받은 `IMetrics.Log(이벤트, (키, 값)...)`만 부른다. `IGameServer.Metrics`(`IMetricsSender`)가 받음 — 뒤끝 `BackendMetrics` = `Backend.GameLog.InsertLogV2`(비동기, 콘솔 로그 관리), Firebase `FirebaseMetrics` = `FirebaseAnalytics.LogEvent`(Android · iOS만 실제 전송, 콘솔 반영 몇 시간 ~ 하루 · 바로 보려면 DebugView). 서버는 `ServerConfig.provider`를 따름. 이벤트 이름은 `MetricEvents`: `session_start`(센터 레벨 · 날짜, `GameSave`) · `tutorial_step`(단계 · 모두 몇 단계, 단계가 끝날 때, `TutorialGuide`) · `ad_view`(자리, 보상을 받았을 때, `AdService`) · `hire`(값, `StaffService`) · `place`(kind = `object` · `expand`, `GameSave.PlacementSaved(kind)`) · `error`(종류 · 글 앞 120자 · 부른 곳 한 줄, `App.ErrorReporter`, 세션당 20건 · 같은 글 1번). DAU · 신규 · 리텐션은 두 서버 모두 로그인 · 앱 실행으로 따로 집계한다(이벤트 안 심음).
- **동작**: `ServerService`는 씬에 두지 않는다 — 루트 컨테이너가 1개 만들고 `DontDestroyOnLoad`. `ServerConfig`(`Assets/Resources/ServerConfig.asset`, 없으면 뒤끝)에서 고른 구현(`BackendServer` · `FirebaseServer`)의 `InitializeAsync` 결과를 `IsInitialized`에.
- **지금 쓰는 서버 = 뒤끝 Base**: `ServerConfig.provider` 0(`BackendServer`) — 게임 정보 개인 테이블 `Save`의 행 하나(돈 · 배치가 한 번에 저장된다).
- **컬럼 27개**: `SaveColumns`가 DTO 필드에서 저절로 만든다 — `user_*` 17 · `region_*` 8(int · enum = int, 글자 그대로, 나머지 JSON 글자) + `staff` · `modules`(표 전체를 JSON 글자 하나로). `user_version`이 없으면 세이브 없음으로 본다. 저장 시각은 `user_savedAt`. 점검 메뉴 `APC/Server/세이브 컬럼 자가 점검`. 스키마 CSV에서 칸을 지워도 서버 행의 옛 컬럼은 남아 있고, 읽지 않는다.
- **지금은 저장이 꺼져 있다**: `NewGame`은 `GameSave.writeSave`가 꺼져 세이브를 쓰지 않는다(GDD 15.1). 연결과 지표는 그대로 돈다.
- **로컬 우선**: 서버가 없어도 게임이 돈다. 원본 = `persistentDataPath/save_local.json` — `Awake`에서 동기로 읽어 `LocalSave`(GameSave.Start가 바로 씀), `WriteSave(json, reconnect)`는 늘 로컬에 동기로 쓰고(임시 파일 → 바꿔 넣기) `IsOnline`이면 서버에 올림. 옛 `save_pending.json`은 로컬 파일이 없을 때 옮김.
  - 연결(`Connect`, 뒤에서): 초기화 → 로그인 → (미뤄 둔 서버 지우기) → 서버 세이브 읽기 → `savedAt` 비교(글자 순서): 서버가 더 새것 → 로컬에 받고 `OnServerSaveNewer`(GameSave가 저장 막고 씬 다시 열기) / 로컬이 더 새것 · 서버 없음 → 올림 / 같음 → 그대로. 어느 단계든 실패 → `IsOffline`(오프라인 표시), 하루 끝 저장(`reconnect: true`) 때 다시 시도. 백그라운드 · 종료 저장은 다시 연결 안 함(뒤끝 초기화가 동기라 멈출 수 있음).
  - 올리기 실패도 오프라인으로 돌려 다음 연결 때 `savedAt` 비교로 다시 올린다.
  - `DeleteSave`: `LocalSave = null` · 로컬 파일 지움(바로 다시 여는 씬이 옛 세이브를 안 읽게 먼저) + PlayerPrefs `save_delete_pending` → 연결돼 있으면 서버도 지금, 아니면 다음 연결 때 지움. Play 밖(에디터 메뉴)에서도 됨.

#### OfflineIndicator
[Server/OfflineIndicator.cs](../Scripts/Server/OfflineIndicator.cs)
- **역할**: 오프라인 표시. 게임은 멈추지 않는다.
- **동작**: 주입받은 `ServerService`의 `IsOffline` · `OfflineChanged`를 보고 `badge`를 켜고 끈다. 첫 연결 중에는 안 켬(시도가 실패한 뒤에만).
- **연결**: 씬 루트 `OfflineCanvas` → `Badge`(왼쪽 아래 24px, 170 × 48, 반투명 어두운 판 + "오프라인" 26pt, 꺼 둠).
- **주의**: 뒤끝 키 파일 `TheBackendSettings.asset`은 git에 안 올린다(.gitignore) — 키는 따로 받아 넣는다. `FirebaseServer`는 `#if APC_FIREBASE` 안(SDK 넣고 정의 추가해야 동작).

#### Metrics
[Server/Metrics.cs](../Scripts/Server/Metrics.cs)

- **역할**: `IMetrics` 구현 — 서버 구현(`IGameServer.Metrics`)으로 지표 이벤트를 보낸다. 뒤끝 = GameLog, Firebase = Analytics.
- **동작**: 연결 전(초기화 · 로그인 · 오프라인)에 온 것은 모아 두었다가 연결되면 보낸다.
- **연결**: 루트 `ProjectLifetimeScope`가 만들어 `IMetrics`로 등록. 부르는 곳 = `GameSave` · `StaffService` · `AdService` · `TutorialGuide` · `ErrorReporter`.

#### SaveColumns
[Server/SaveColumns.cs](../Scripts/Server/SaveColumns.cs)

- **역할**: 서버 세이브 컬럼 규칙 — 뒤끝 `Save` 테이블과 Firebase `users/{uid}` 문서가 같은 컬럼을 쓴다. 행 하나 = 유저 하나.
- **동작**: `user_{칼럼}` · `region_{칼럼}`은 DTO 필드에서 자동, `staff` · `modules`는 표 전체를 JSON 글자 하나로. int · enum = int 컬럼, 글자 = 그대로, 나머지 = JSON 글자.
- **연결**: `BackendSaveDao` · `FirebaseSaveDao`. 점검 메뉴 `APC/Server/세이브 컬럼 자가 점검`(`SaveColumnsSelfTest`).
- **주의**: 지역이 하나라 region은 컬럼 — 지역이 늘면 `regions` 목록으로.

### 8.2 Server/Providers — 뒤끝 · Firebase 구현

#### BackendServer · BackendSaveDao · BackendMetrics
[Server/Providers/BackendServer.cs](../Scripts/Server/Providers/BackendServer.cs) · [Server/Providers/BackendSaveDao.cs](../Scripts/Server/Providers/BackendSaveDao.cs) · [Server/Providers/BackendMetrics.cs](../Scripts/Server/Providers/BackendMetrics.cs)

- **역할**: 뒤끝 Base 구현 (메인). 서버 = 초기화 · 게스트 로그인 · 서버 시각, DAO = 게임 정보 테이블 `Save`(개인 테이블) 행 하나, 지표 = GameLog(로그 타입 = 이벤트 이름).
- **동작**: 키는 SDK `TheBackendSettings`(Resources). 쓸 때는 지난번과 달라진 컬럼만. 정기 저장 Update는 비동기, 백그라운드 · 종료 저장과 Load · Insert · Delete는 동기.
- **주의**: `Save` 테이블은 뒤끝 콘솔에서 만들어야 한다. 동기 호출 동안 잠깐 멈춘다.

#### FirebaseServer · FirebaseSaveDao · FirebaseMetrics
[Server/Providers/FirebaseServer.cs](../Scripts/Server/Providers/FirebaseServer.cs) · [Server/Providers/FirebaseSaveDao.cs](../Scripts/Server/Providers/FirebaseSaveDao.cs) · [Server/Providers/FirebaseMetrics.cs](../Scripts/Server/Providers/FirebaseMetrics.cs)

- **역할**: Firebase 구현 (서브). Auth 익명 로그인 + 서버 시각, 세이브 = Firestore 문서 `users/{uid}`(뒤끝과 같은 컬럼 + `serverTime`), 지표 = Analytics.
- **동작**: 쓸 때는 달라진 필드만 merge. 서버에만 저장하는 정책이라 Firestore 로컬 캐시를 끄고 읽기는 `Source.Server`.
- **주의**: SDK tgz와 Scripting Define `APC_FIREBASE`가 있어야 컴파일된다. Analytics는 Android · iOS에서만 실제로 보낸다.

### 8.3 Ads — 보상형 광고 (asmref)

#### AdService · IAdProvider · AdMobProvider · MockAdProvider
[Ads/AdService.cs](../Scripts/Ads/AdService.cs) · [Ads/IAdProvider.cs](../Scripts/Ads/IAdProvider.cs) · [Ads/AdMobProvider.cs](../Scripts/Ads/AdMobProvider.cs) · [Ads/MockAdProvider.cs](../Scripts/Ads/MockAdProvider.cs)

- **역할**: 보상형 광고. `AdService` = `IAds` 구현(DontDestroyOnLoad), `IAdProvider` = SDK 추상화, `AdMobProvider` = Google Mobile Ads, `MockAdProvider` = 에디터 · 테스트용 가상 광고(최상단 Canvas, 1.5초 뒤 보상 / 취소).
- **동작**: 루트가 `AdService.Create(metrics)`로 만든다. 기본 `MockAdProvider`, `SetProvider`로 실제 SDK. AdMob 콜백은 메인 스레드로 넘긴다.
- **연결**: `IAds`로 등록 → `OfflineRewardPopup`(광고 2배) · `StorageRepair`(광고 보고 바로 수리, GDD 7.6). 광고가 떠 있는 동안 `GameManager`가 팝업처럼 게임을 멈춘다. 지표 `IMetrics`.
- **주의**: 루트 서비스라 씬 것을 받지 않고 이벤트를 낸다.

---

## 9. APC.UI — 화면

HUD · 팝업 · 배치 화면. Game을 알고, Game은 UI를 모른다 — UI가 Game 포트를 구현하거나 Game 상태를 구독한다.

### 9.1 UI — HUD · 팝업

#### UiBootstrap
[UI/UiBootstrap.cs](../Scripts/UI/UiBootstrap.cs)

- **역할**: HUD 초기화. `HUD Canvas`에 붙는다. 씬에는 `HUD Canvas` 아래 UI를 모두 **꺼진 채** 저장하고, 실행하면 이것이 차례대로 켜서 각 UI의 `Awake`가 초기 상태를 잡게 한다. 켜 둔 채 저장된 팝업 딤이 클릭을 가로채는 일을 막는다.
- **동작**: `[DefaultExecutionOrder(-900)]`. `Awake`에서 자식을 모두 끈 뒤 순서대로 다시 켠다. 팝업은 다른 스크립트의 `Start` 전에 켜진다.
- **주의**: 팝업은 루트가 켜진 뒤 `Awake`에서 자기 `body`를 숨긴다. `HudTop` 아래 화면은 여기서 다루지 않는다 — 저마다 꺼진 채 저장한다.

#### ScreenLayout
[UI/ScreenLayout.cs](../Scripts/UI/ScreenLayout.cs)

- **역할**: 화면 방향 플래그 (static). 세로 = `Screen.height > Screen.width`. 가로 · 세로 판정은 여기 한 곳. 게임은 세로로 고정이고(GDD 1.2), 가로 배치는 에디터 · PC 창에서 깨지지 않게 남겨 둔 것이다.
- **동작**: `BeforeSceneLoad`에 숨은 오브젝트 `ScreenLayout`(DontDestroyOnLoad, 실행 순서 −1000)을 만들어 매 프레임 가장 먼저 화면 크기를 본다. `IsPortrait`(R3 `ReadOnlyReactiveProperty<bool>`)는 방향이 바뀔 때만 알리고, `Portrait`는 지금 값. Domain Reload를 꺼도 Play마다 새로 만든다.
- **연결**: `OrientationCanvasScaler` · `OrientationRect`가 구독하고, `SettlementPopup` · `BuildingMenu`는 `Portrait`를 읽는다.
- **주의**: −1000 순서라 구독한 스케일러가 CanvasScaler(0)보다 먼저 기준 해상도를 바꾼다. 캔버스 크기를 읽어 배치하는 UI는 `LateUpdate`에서 (같은 프레임에 CanvasScaler가 크기를 다시 잡은 뒤). 에디터 확인 = Game 뷰를 **Simulator**로 바꾸고 Rotate, 또는 Game 뷰 해상도를 세로로.

#### OrientationCanvasScaler
[UI/OrientationCanvasScaler.cs](../Scripts/UI/OrientationCanvasScaler.cs)

- **역할**: 같은 오브젝트 CanvasScaler의 기준 해상도 · Match를 화면 방향과 비율에 따라 바꾼다. `HUD Canvas`: 가로 1920×1080 / 세로 1080×2340. 기본 `dynamicMatch = true`로 `ComputeMatch(w, h, ref)`를 써서 화면비가 기준보다 좁으면 `0`(너비), 넓거나 같으면 `1`(높이)로 맞춰 어느 기기에서도 기준 해상도 영역이 잘리지 않게 한다. 붙은 곳 = `HUD Canvas` · `HudTop` · `StartScreen` · `TrainingUI` · `BoxWipe` · `SettingsUI`와 프리팹 `DialogUI` · `NoticeUI` · `TutorialUI`.
- **동작**: Play 중 = `ScreenLayout.IsPortrait` 구독 + `Update`에서 `Screen.width/height` 변화 감지. 에디터(Play 아님, `[ExecuteAlways]` + `EditorApplication.update`) = Game 뷰 해상도 크기(`Handles.GetMainGameViewSize`)를 따라감 → Game 뷰를 `mobile (1080x2340)`나 `720x1600` 등 임의 비율로 두면 실제 배율로 보며 고친다. 값이 같으면 다시 넣지 않는다.
- **주의**: 씬의 CanvasScaler 값은 이 컴포넌트가 덮어쓰므로 의미 없음(에디터에서 Game 뷰 방향에 따라 바뀐 채 저장될 수 있음). Play 중 인스펙터 값을 바꾸면 바로 반영. `TutorialGuide` 배너 스케일러도 `ComputeMatch`를 쓴다.

#### OrientationRect
[UI/OrientationRect.cs](../Scripts/UI/OrientationRect.cs)

- **역할**: UI 하나의 세로 배치. 씬 RectTransform 값 = 가로(`Awake`에 저장), 인스펙터 = 세로 앵커 · 피벗 · 위치 · 크기 · TMP 최소 글씨(0 = 그대로). 방향이 바뀌면 바꿔 끼운다. 지금 쓰는 곳 = 기찻길 그리기 안내 글 `HUD Canvas/RailPlacer/UI/Hint` 하나.
- **동작**: ⋮ 메뉴 `지금 RectTransform → 세로 값` — 세로 화면에서 맞춘 값을 복사(씬 값은 가로로 되돌려 둘 것).
- **주의**: 처음 켜질 때(`Awake`) 가로 값을 저장하므로 실행 중 코드가 같은 RectTransform을 옮기면 겹친다.

#### StaffPage · StaffHireCard · StaffRow
[UI/StaffPage.cs](../Scripts/UI/StaffPage.cs) · [UI/StaffHireCard.cs](../Scripts/UI/StaffHireCard.cs) · [UI/StaffRow.cs](../Scripts/UI/StaffRow.cs)

- **역할**: 사장실 인사 책상의 알바 페이지 — 고르기 · 고용 · 관리 · 능력치 · 해고 확인 (UI 문서 37 · 38 · 39 · 42, GDD 10.1 · 11.4).
- **동작**: 창 네 개 중 하나만 켠다(`Show`). 고용 = `StaffService.TryHire`, 새로고침 = `TryPost`, 해고 = `Fire`. 후보 · 알바 · 돈이 바뀌면 열린 창만 다시 그린다. 얼굴은 `StaffPortrait`로 모델마다 한 번만 찍어 같이 쓴다.
- **연결**: 씬 `HudTop/Staff`(꺼진 채) — `Desk` · `Hire` · `Manage` · `Stats` · `Confirm`, 알바 줄은 `RowTemplate` 복제. `BossRoomView.staffPage`가 연다. [인원수 조절] = `ContractPopup.Open(Tab.Headcount)` → `HeadcountPanel`.
- **주의**: 일터로 대포 출근을 하면 알바 모습이 바뀌어 얼굴도 바뀐다.

#### CapsuleFillBar
[UI/CapsuleFillBar.cs](../Scripts/UI/CapsuleFillBar.cs)

- **역할**: 부모 Filled Image의 `fillAmount`를 폭으로 바꿔 그리는 캡슐 막대. Filled는 스프라이트를 늘린 뒤 잘라 끝 반원이 찌그러지므로, 부모는 투명하게 두고 이 Sliced 캡슐의 폭을 바꾼다. 0보다 크면 폭 ≥ 높이.
- **연결**: 플레이어 머리 위 게이지 `Player/HeadGauge/Fill/Bar` — `Fill`(투명, `HeadGaugeBar`가 `fillAmount`를 바꿈)이 `source`, 자기 Image가 `bar`. 스프라이트 `Resources/HUD_Capsule`(64 × 32, Sliced 좌우 16).
- **주의**: 막대 높이를 바꾸면 PPU 배율도 32 ÷ 새 높이로 맞춘다 (끝이 높이를 지름으로 하는 반원이 되게).

#### GuideArrow
[UI/GuideArrow.cs](../Scripts/UI/GuideArrow.cs)

- **역할**: 가이드 화살표 (플레이어만, GDD 11.1). 들고 있는 화물의 목적지를 가리킨다 — 트럭 화물 → 가장 가까운 빈자리 하차 보관소, 하차 보관소 화물(안 분류) → 분류기 투입 → 그 품목 선반 → 상차 트럭 차례로 받는 곳, 선반 화물 → 그 품목이 필요한 정차 출고 트럭(없으면 래핑 건물).
- **손이 비면**: `CastleWorks.Pointing`(놓이거나 든 부품을 끼울 기계) → 없으면 정적 `TutorialTarget`(`TutorialGuide`가 넣는 단계 대상) → 둘 다 없으면 숨김.
- **동작**: 0.2초마다 목표를 다시 찾는다. 화면 안 = 목표 위에서 아래를 가리키며 통통, 화면 밖 = 화면 가장자리에서 목표 쪽으로 돌아 길이가 늘었다 줄었다. 화면 밖 방향은 카메라 공간 x · y로 잰다(직교 카메라라 화면 좌표를 뒤집으면 반대를 가리킨다). 삼각형 그림은 코드로 만든 임시.
- **연결**: 씬 `HUD Canvas/GuideArrowCanvas/GuideArrow`, 플레이어의 `CarryStack`. 사장실 화면 동안에는 `BossRoomView`가 캔버스를 끈다.

#### TutorialGuide
[UI/TutorialGuide.cs](../Scripts/UI/TutorialGuide.cs) · [UI/TutorialGuide.Steps.cs](../Scripts/UI/TutorialGuide.Steps.cs) · [UI/TutorialGuide.Unlock.cs](../Scripts/UI/TutorialGuide.Unlock.cs)

- **역할**: 튜토리얼 **틀** (GDD 12). 표의 단계를 차례로 보여 준다 — 한 줄 배너 · 대상을 가리키는 화살표 · 대상으로 날아가는 카메라. **지금은 두 표가 비어 있어 아무것도 뜨지 않는다**(N9에서 채운다).
- **표**: 첫 튜토리얼 = `TutorialStep.csv`의 안내 `T`(세이브를 이어 하면 건너뜀). 끝나면 0.5초마다 `TutorialGuide.csv`(열림 안내 — 새로 열린 건물 · 기능마다 짧은 안내)를 위에서부터 보고, 열렸고 아직 안 해 본 첫 안내를 돌린다. 이미 가진 것은 해 본 것으로 적는다(`TutorialProgress`).
- **단계 한 줄**: 글(`{cash}` · `{region}` 같은 자리는 지금 값으로) · 화살표 대상(`TutorialTarget`) · 끝 조건(`TutorialDone`) · 놓을 물건(`place` → `ObjectPlacer.HintId`) · 반짝이는 자리(`spot` = 월드 x · z · 폭 · 깊이) · 강조 안 함. 새 대상 · 끝 조건 · 열림 조건은 enum에 더하고 `TargetOf` · `DoneOf` · `Condition`에 한 줄씩.
- **강조**: 단계가 시작하고 `ControlsConfig.SpotlightDelay` 뒤, 걷는 중(`Playing`)이고 대상이 플레이어 가까이에 없으면 한 번. 입력만 막고 시간은 흐른다 → `SpotlightHoldTime`초 또는 탭이면 돌아온다.
- **연결**: 씬 `Site/Logistics`에 하나, 배너는 씬 `TutorialCanvas`(프리팹 `Prefabs/UI/TutorialUI`, 정렬 49). 창이 열려 있으면 배너를 화면 아래로 내린다. 디버그 메뉴 `SkipStep` · `Stop`.
- **주의**: 표를 채우기 전에 볼 것 — 배너 자리가 HUD의 돈 · 날짜와 겹치고, 배치 안내 화살표(`ObjectPlacer.HintTarget`)가 [배치 저장]을 가리키지 않는다.

#### CashView
[UI/CashView.cs](../Scripts/UI/CashView.cs)

- **역할**: 가진 돈 숫자 (GDD 11.1). `Wallet.Cash`가 바뀌면 숫자가 굴러가듯 바뀌고(`countDuration` 0.4초), 오를 때 튄다.
- **연결**: 씬 `HudTop/CashHud`와 책상 창의 `CashBadge`. 바닥 돈다발이 날아가는 곳도 `HudTop/CashHud`다(`CashFlyEffect`).

#### DayHud
[UI/DayHud.cs](../Scripts/UI/DayHud.cs)

- **역할**: 오른쪽 위 날짜 · 시각 HUD (GDD 8.2 · 11.1). 달력 날짜 · 흐르는 시각(24시간) · 시각에 맞는 그림(오전 · 오후 · 새벽). 게임이 시작되면(`DayService.Started`) 켜진다.
- **동작**: `DateOf(게임 날짜)` = 2026년 `startMonth`월 `startDay`일부터 센 달력 날짜. 시각은 `DayService.ClockMinute` · `ClockPhase`를 읽고, 보이는 값이 바뀔 때만 글자를 고친다.
- **연결**: 씬 `HudTop/DayHud`. 누르면 `CalendarPopup`. `SettlementPopup` · `QuickReceipt` · `CalendarPopup`이 날짜를 여기서 묻는다.

#### SettlementButton
[UI/SettlementButton.cs](../Scripts/UI/SettlementButton.cs)

- **역할**: 사장실 화면 동안 지나간 정산을 다시 보는 버튼 (GDD 8.2). 씬 `HudTop/SettlementButton`(꺼진 채, `BossRoom`보다 앞 순서라 사장실에 가려진다).
- **동작**: 하루가 끝났을 때 사장실이 열려 있으면(`BossRoomView.IsOpen`) `SettlementPopup`이 창 대신 `Show(result)`를 부른다. 5초는 사장실을 닫고 빠른 영수증까지 자른 때부터 세고, 크기 = 1 + 0.3 × sin. 누르면 `SettlementPopup.Open(result)`. 여러 번 지나갔으면 마지막 것만.

#### QuickReceipt
[UI/QuickReceipt.cs](../Scripts/UI/QuickReceipt.cs)

- **역할**: 사장실에서 쓴 내역을 나올 때 한 장으로 보여 주는 빠른 영수증 (GDD 11.4). 씬 `HudTop/QuickReceipt`(항상 켜 둠, `Body`만 켜고 끔, 사장실 페이지들보다 뒤 순서라 위에 그려짐).
- **동작**: `Wallet.Spent`를 받아 `BossRoomView.IsOpen`이고 일급이 아니면 `bought`에 모은다(같은 종류 · 이름은 한 줄). `BossRoomView.Left`(배치 화면으로 바뀔 때는 안 부름) 뒤 `GameState.Playing`이면 `LateUpdate`에서 `Print` — 기찻길 그리기 · 정산이 떠 있으면 끝난 뒤. 종이 길이는 줄 수(`rows` 6개)에 맞춘다. 올라오기 0.2초 → 뽑기 0.42초 → 기다리기 `waitSeconds` → `Cut`(손잡이가 좌우 번갈아 0.165초) → 날아감. 뽑는 중 누르면 끝으로 건너뛴다. 자르기 시작하면 `Dim`의 터치를 꺼서 바로 움직일 수 있다. `IsBusy`인 동안 `SettlementButton`은 5초를 세지 않는다.
- **연결**: 종이 = `ReceiptPaperGraphic` + `ReceiptCurl`. `icons`는 `SpendKind` 순서.
- **주의**: `Gap` · `Streak`은 피벗을 좌우로 바꾸므로 가로 stretch 앵커여야 자리가 안 밀린다.

#### SettlementPopup
[UI/SettlementPopup.cs](../Scripts/UI/SettlementPopup.cs)

- **역할**: 하루 끝 영수증 출력기 (GDD 8.2 · 11.4). 하루가 끝나면 열리고 게임이 멈춘다. 일급은 이미 나간 뒤라 끝난 하루를 보여 주기만 한다.
- **줄** (`rows` 순서): 머리(날짜 · N일차) → 오늘 수입 → 알바비 → 그 밖 → 출고(트럭 · 상자) → 순수익 + `정산 완료` 도장 → 못 준 일급 안내(있을 때만) → 뜯기 안내.
- **올라오기**: 배경이 어두워지고 출력기가 아래에서 올라온 뒤, 줄마다 종이가 그 줄 아래(`BottomOf`)까지 `feedDuration`(0.34초) 동안 올라와 멈추고 `rowInterval`(0.58초)마다 다음 줄로 간다. 글씨는 처음부터 찍혀 있고, 멈추는 순간 값이 튀고 단추(`keys`)가 눌리고 순수익 줄이면 도장이 찍힌다. 다 나오면 누워 있던 `OK!` 표지판(`flag`)이 반시계로 돌아 선다.
- **[확인] = 어디를 눌러도**: 배경 · 종이 · 출력기 모두 `Confirm`. 나오는 중이면 남은 길이를 `hurrySeconds`(전체 0.4초) 속도로 뽑기만 한다. 다 나오면 단추가 `shakeInterval`마다 흔들리고 `autoConfirmSeconds`(5초 `임시`) 뒤 스스로 넘어간다.
- **닫기**: `ReceiptTear`가 절취선을 따라 뜯고(단계마다 화면 흔들림) 종이는 위로 날아가고 출력기가 내려간 뒤 창이 닫힌다.
- **말림**: 종이 = `ReceiptPaperGraphic` + `ReceiptCurl`. 각도 = `curlMaxDegrees` × 나온 길이 비율 + 줄마다 펄럭임(`feedFlutterDegrees`) + 뜯을 때 `tearCurlDegrees`.
- **영수증 폭** (`FitPaperToSlot`, Awake): 배출구 `Lip` 그림의 검은 틈(`slotSpriteRange`)을 화면 폭으로 옮겨 양쪽 `paperSlotGap`만큼 좁게, 틈 가운데에 맞춘다. 영수증 안 줄은 좌우 stretch라 같이 늘어난다.
- **세로 화면** (`ApplyLayout`): 씬 값 = 가로. 세로는 출력기 + 영수증 묶음을 화면에 `portraitMargin`만 남기고 가장 크게 키우고, 가운데를 `portraitDrop`만큼 내린다.
- **연결**: 씬 `HUD Canvas/SettlementPopup`. `DayService.OnSettlementReady`를 듣고, 사장실에 있으면 창 대신 `SettlementButton`에 넘긴다. 날짜는 `DayHud.DateOf`. 그림 `Art/Temp/HUD/Toy_*`(주황 장난감 계산대, 임시).
- **주의**: 루트는 항상 켜 두고 `body`만 켜고 끈다. `Awake`가 실행 때 바꾸는 것 — `ReceiptTear`가 없으면 종이에 붙임, 마스크 폭을 `viewportMinWidth`까지 넓힘(기운 종이가 옆으로 잘리지 않게), 배경을 사방 `shakePadding` 넓힘(흔들릴 때 가장자리가 안 보이게).

#### ReceiptTear
[UI/ReceiptTear.cs](../Scripts/UI/ReceiptTear.cs)

- **역할**: 정산 영수증 절취선 뜯기 (HTML 샘플을 위아래 뒤집어 적용). 종이 루트(`ReceiptCurl`과 같은 오브젝트).
- **동작**: 상태 `Hidden`(출력 중) → `Ready`(절취선 = 배출구 틈 + `stubHeight` 26, 0.15초 나타남) → `Anticipate`(0.12초, 왼쪽 아래 모서리 들림) → `Tear`(0.48초, `tearU` 8단계 계단형, 절취 지점을 축으로 몸통 전체가 시계 방향으로 0 → 12° 회전, 붙은 오른쪽은 절취선 위 `bendHeight` 140 구간에서 묶임) → `Fly`(0.42초, +10° 돌며 위로 1150 InCubic, 58%부터 투명, 주름 펴짐) + 남은 조각은 0.12초 뒤 0.26초 동안 배출구로 내려감. `Deform(p, stub)` = 말림 다음에 거치는 변형.
- **깨짐 방지**: 각도 상한 `남은 오른쪽 × sinθ ≤ maxBendDrop(0.5) × bendHeight`, 주름은 음영 위주(변위 1.5 이하), 뜯기 · 날아가기는 같은 함수. 가드 = 매 프레임 거친 격자(17×12)로 면적 비율(야코비안) 최솟값을 재서 `minJacobian` 0.3 미만이면 변형 세기를 이분 탐색으로 줄임(`guardAmount`, 인스펙터에서 보임). 기본값 최솟값 0.48.
- **연결**: `SettlementPopup`이 `ShowPerforation` · `CreateSequence(slotY, onStep, onSnap)` · `ResetTear`를 부름. `ReceiptCurl.LateUpdate`가 `ConsumeDirty`(가드 계산)를 부르고 값이 바뀌면 모든 그래픽을 다시 그림.
- **주의**: 씬에는 아직 안 붙어 있음 → 실행 때 `SettlementPopup.Awake`가 붙이므로 값 조정은 Play 중에만 남지 않는다 (에디터에서 `Paper`에 붙이면 저장됨).

#### ReceiptCurl · ReceiptCurlVertex · ReceiptPaperGraphic
[UI/ReceiptCurl.cs](../Scripts/UI/ReceiptCurl.cs) · [UI/ReceiptCurlVertex.cs](../Scripts/UI/ReceiptCurlVertex.cs) · [UI/ReceiptPaperGraphic.cs](../Scripts/UI/ReceiptPaperGraphic.cs)

- **역할**: 일일 정산 영수증 윗부분 말림. `ReceiptCurl` = 종이 루트에 붙는 변형기(굽힘선 위 `curlLength` 구간을 반지름 `curlRadius`로 꺾고 남은 길이는 날개로 뻗음, 원근 · 광원 음영). `ReceiptCurlVertex` = 자식 Graphic(Image는 `ModifyMesh`, TMP는 `TEXT_CHANGED` 뒤 정점)을 같은 함수로 휨, 면이 기울면 글씨가 흐려짐. `ReceiptPaperGraphic` = 톱니 절단면 · 도트 질감 종이를 가로 띠로 잘게 나눈 메시로 그림(뒷면 색 따로).
- **연결**: `SettlementPopup.Update`가 `ReceiptCurl.degrees`를 정한다. `ReceiptCurl.Awake`가 자식 Graphic에 `ReceiptCurlVertex`를 붙인다 (실행 중 자식을 더하면 `RegisterChildren`).
- **절취선**: `ReceiptTear`가 있으면 정점은 말림 → 뜯기 순서로 변형. `ReceiptPaperGraphic`의 `PaperFlat`은 절취선이 보이면 `EmitTornFlat` = 몸통 · 남는 조각 2벌 격자(절취선 줄 정점 중복, 가로 `perforationPitch` 12 간격, 절취선 위 `bendHeight` 구간은 세로 10 간격) + 양옆 V 노치 + 점선(안 뜯긴 곳) + 톱니 단면 · 테두리(뜯긴 곳).
- **주의**: 뒤로 넘어가는 말림이라 그리는 순서 = 루트(말린 부분) → 첫 자식 `PaperFlat`(평평한 부분) → 글씨. 말리는 구간에 글씨를 두지 않는다 (위 84 여백).

#### ObjectBuyPage · ObjectBuyCard · ObjectInfoPopup · BuyTrain
[UI/BuyTrain.cs](../Scripts/UI/BuyTrain.cs) · [UI/ObjectBuyPage.cs](../Scripts/UI/ObjectBuyPage.cs) · [UI/ObjectBuyCard.cs](../Scripts/UI/ObjectBuyCard.cs) · [UI/ObjectInfoPopup.cs](../Scripts/UI/ObjectInfoPopup.cs)

- **역할**: 사장실 주문 전화기의 오브젝트 구매 페이지와 설명 팝업 (UI 문서 33 · 34, GDD 4.6 · 11.4).
- **동작**: 카탈로그(필수 제외)를 `ShopItem`으로 묶어 탭 3개로 나눈다(`TabOf`) — 꾸미기(`kind`), 주요 건물(`CenterShop.IsMain`), 나머지 = 하위 건물(게이트 · 선반 · 기찻길도). 잠긴 카드는 까닭을 보인다(`CenterShop.LockOf`). 카드 → `ObjectInfoPopup.Open(item)`. 합계 = `ObjectInventory.PriceOf(definition, ahead)`를 수량만큼 더함. 기찻길 카드는 사는 대신 그리기 화면을 연다(`ShopItem.Run`). 돈 · 보관함 · 트럭 단계가 바뀌면 다시 그린다.
- **연결**: 씬 `HudTop/ObjectShop`(꺼진 채) · `HudTop/ObjectInfo`(꺼진 채, 건물 원형 메뉴 `BuildingMenu`와 같이 씀), 카드는 `Stage/CardTemplate`을 처음 열 때 칸마다 모두 복제. `BossRoomView.shop`이 연다. 하는 일 문구 = 카탈로그 `description`.
- **기차** (`BuyTrain`, 2026-12-29): `Stage`(1080 × 1920, 화면 아래에 붙음) → `Rail` · `Train`(`Loco` + `Car_*` 3개) · `Top`(돈 · 닫기 · 칸 버튼). `Train`을 옮기면 `OnUpdate`에서 간 만큼 바퀴를 굴리고 몸통을 흔든다. 멈추는 자리 = 칸의 pivot(기둥 사이 가운데). 시간 · 흔들림은 인스펙터(`enterSeconds` 1.4 · `moveSeconds` 0.6 · `leaveSeconds` 0.5 · `shake` 0.2). 그림은 `Art/UI/Train`(임시 — 같은 이름 · 크기로 바꾸면 된다). 열린 동안 `BossRoomView.ShowButtons(false)`.
- **주의**: 낮은 화면(가로)에서는 기차 판을 줄여 다 보이고 옆 칸도 보인다.

#### PlacementLabels
[UI/PlacementLabels.cs](../Scripts/UI/PlacementLabels.cs)

- **역할**: 오브젝트 배치 화면 동안 시설 용량 글자(`Shelf` · `SharedStorage`의 `CountLabel`) · 선반 고장 표시 · 알바 머리 위 표시를 숨긴다.
- **연결**: `ObjectPlacer.Begin/End`가 `Enter` · `Exit`. 씬 서비스 — `Registry<T>`를 받아 훑는다.
- **주의**: 숨김은 GameObject 끄기라 줌아웃 숨김(TMP `enabled`)과 겹치지 않는다. 배치 중 새로 생긴 시설 글자는 안 숨겨진다.

#### FacilityPanel
[UI/FacilityPanel.cs](../Scripts/UI/FacilityPanel.cs)

- **역할**: 책상 창 `설비 강화` 탭 = **선반별 강화** (GDD 7.4). 놓인 선반마다 카드 한 장, 위 색 필터 [전체 · 빨강 · 초록 · 파랑 · 노랑](`filterButtons` ↔ `filterIds` 오브젝트 id).
- **동작**: 탭이 켜질 때 · 필터를 바꿀 때 `cardTemplate`(Frame · Icon · Name · Info · Owned · Buy)을 다시 만든다. 이름 = `빨강 선반 2번`(같은 색 선반 순서), 정보 = 지금 → 다음 단계 상자 수, 테두리 = 단계 색(`stageColors`, 흰 · 동 · 은 · 금). 사면 `Wallet.TrySpend` → `Warehouse.RaiseShelfStage(shelf)`. 비용 = `EconomyConfig.shelfStageCosts` 200 · 700 · 2,000(4단계, 단계 수 = 길이 + 1).
- **연결**: 씬 `HUD Canvas/ContractPopup/BodyPortrait/…/FacilityPage`. 같은 강화를 배치 화면의 `ObjectUpgradePopup`에서도 한다.

#### PlayerUpgradePage
[UI/PlayerUpgradePage.cs](../Scripts/UI/PlayerUpgradePage.cs)

- **역할**: 사장실 컴퓨터의 플레이어 업그레이드 페이지 · 업그레이드 창 (UI 문서 40 · 41, GDD 5.2).
- **동작**: 창 두 개(`Page` · `Ability`) 중 하나만 켠다(`Show`). 확인창(`DialogUI`) [네] → `PlayerUpgrades.TryBuy` → 알림창. 돈이 바뀌면 열린 창을 다시 그린다. 플레이어 그림은 `StaffPortrait`로 한 번 찍는다. 정확도는 `Abilities`에 종류가 없어(null) 늘 잠긴다.
- **연결**: 씬 `HudTop/PlayerUpgrade`(꺼진 채) — `Page` · `Ability` · `Confirm` · `Done`. `BossRoomView.upgradePage`가 연다. [설비 · 트럭] = `ContractPopup.Open(Tab.Facility)`.

#### UpgradePanel
[UI/UpgradePanel.cs](../Scripts/UI/UpgradePanel.cs)

- **역할**: 책상 창 `트럭 강화` 탭. 상차 · 하차 트럭 두 줄 — `지금 → 다음` 값과 [강화]. 같은 종류 트럭 전체가 한 번에 오르고, 단계는 센터 레벨이 연다(`PlayerUpgrades.TruckStageLocked`).
- **동작**: 버튼 → `PlayerUpgrades.TryUpgradeLoadTrucks` · `TryUpgradeUnloadTrucks`, 성공하면 값 글자가 튄다. 값 = `CompanyDefinition.GetOutboundCapacity` · `GetOutboundReturn`, `LogisticsConfig.GetNormalTruckCapacity` · `GetInboundReturn`.
- **연결**: 씬 `HUD Canvas/ContractPopup/BodyPortrait/…/TruckPage`. 트럭을 더 두는 것은 상하차 게이트를 사는 것과 같다(게이트마다 1대).

#### TapHint
[UI/TapHint.cs](../Scripts/UI/TapHint.cs)

- **역할**: 튜토리얼 손짓 화살표(정적) — `CreateArrow` · `TapPoint`(콕콕 누르는 자리) · `Show(ref 화살표, 부모, 대상)`. `ObjectPlacer`가 배치 안내(카드 → [배치] → [닫기])에 쓴다.

#### TutorialPointer
[UI/TutorialPointer.cs](../Scripts/UI/TutorialPointer.cs)

- **역할**: 튜토리얼 강조 링 · 화살표 (UI 대상 전용). **만들어만 둠 — 부르는 곳 없음**. 지금 튜토리얼 틀은 배너 · `GuideArrow` · `TapHint`를 쓴다.
- **동작**: `Show(RectTransform)` = 링(대상 + 40) + 화살표(100 × 120, 대상 자리에 따라 위 · 옆 · 아래에서), `Show(null)` = 숨김. 대상이 화면 밖이면 링 없이 화면 가장자리에서 그쪽을 가리킨다.
- **연결**: 프리팹 `Prefabs/UI/TutorialUI`(정렬 49, 1080 × 1920 기준) — `Bubble`(600 × 170, x240 · y140) · `Ring` · `Arrow`가 꺼진 채. 씬의 `TutorialCanvas`다. 그림은 `Art/Temp/Tutorial`.

#### ContractPopup
[UI/ContractPopup.cs](../Scripts/UI/ContractPopup.cs)

- **역할**: 사장실 클립보드 창. 페이지는 셋(`Tab`) — `Headcount`(알바 수, 알바 페이지 [인원수 조절])는 혼자 열리고, `Facility`(설비 강화) · `Truck`(트럭 강화)은 같이 열린다(플레이어 업그레이드 페이지 [설비 · 트럭]). 시간은 흐른다.
- **동작**: `Open(tab)` → 그 페이지들의 탭만 켜고 종이 아래에 가로로 놓음(`PlaceTabs` — 탭 수로 종이 더미 폭을 나눠 채움) → `GameManager.OpenPopup(stopTime: false)`. 고른 탭은 `tabsFront`로 옮겨 종이 앞으로 나오며 커지고 밝아지고, 나머지는 `tabsBehind`에서 조금 들어가 어두워진다. 탭을 바꾸면 종이가 흔들리고(셔플) 새 페이지가 아래에서 떠오르며 제목이 튄다.
- **셔플과 마스크**: `RectMask2D`는 회전을 지원하지 않아, 종이가 기운 동안만 앞 종이 안의 마스크를 스텐실 `Mask`로 바꿔 끼운다(`SwapToStencil`).
- **모양**: 씬 `HUD Canvas/ContractPopup/BodyPortrait` → `Panel`(나무 판 · 집게) → `PaperStack`(뒤 종이 2장 · `TabsBehind` · `PaperFront`(페이지 3개) · `TabsFront`). 탭 길이 · 사이 · 둥글기는 인스펙터 `인덱스 탭` — Play 중 바꾸면 바로 반영된다(`임시`).
- **연결**: 페이지 = `HeadcountPanel` · `FacilityPanel` · `UpgradePanel`. 여는 곳 = `StaffPage` · `PlayerUpgradePage`.
- **주의**: 루트는 항상 켜 두고 `body`만 켜고 끈다. 판은 가운데 고정 크기다 — 비율 앵커를 쓰면 넓은 화면에서 판만 늘어나 안쪽 칸과 어긋난다. 오른쪽 위 돈 글자는 100만이 넘으면 두 줄로 접힌다.

#### HeadcountPanel
[UI/HeadcountPanel.cs](../Scripts/UI/HeadcountPanel.cs)

- **역할**: 알바 수 화면 (GDD 11.4 `알바 관리`). 직무마다 원하는 수를 누르거나 직접 넣고 [적용]하면 모자란 만큼 고용, 넘치는 만큼 해고한다.
- **동작**: 최대 = `StaffService.SlotCount(직무)`, 드는 돈 = 모자란 수 × `BulkHireCost`(미분류 알바부터 쓴다). [적용] = 직무마다 `SetHeadcount`.
- **연결**: 씬 `HUD Canvas/ContractPopup/BodyPortrait/…/HeadcountPage`.

#### DialogUI
[UI/DialogUI.cs](../Scripts/UI/DialogUI.cs)

- **역할**: 공용 확인창(네 · 아니오, UI 문서 2) · 알림창(버튼 하나, UI 문서 3). 새 확인 · 알림은 화면마다 만들지 않고 `[Inject] DialogUI`로 이것을 쓴다.
- **동작**: `Confirm(제목, 문구, yes)` — [네]면 닫고 `yes`, [아니오]는 닫기만. `Alert(제목, 문구, 그림?)` — 그림을 주면 그림 칸이 켜지고 창이 440 → 820으로 커진다. `Close` = 아무 일 없이 닫기, `IsOpen`. 한 번에 하나만 뜬다. 0.2초 팝(시간 정지 중에도).
- **연결**: `PlayerUpgradePage` · `ObjectUpgradePopup` · `StaffPage` · `ObjectPlacer` · `BuildingMenu` · `SettingsPopup`(게임 종료), 차례로 띄우는 줄은 `CenterDialogs`.
- **씬**: 루트에 놓인 프리팹 `Resources/DialogUI`(오버레이 캔버스, 정렬 470 — 안내 메시지 460 위) — `Confirm` · `Alert`는 꺼진 채.
- **주의**: 루트 `DialogUI`는 늘 켜 두고 두 창만 `SetActive`로 바꾼다.

#### ToastQueue
[UI/ToastQueue.cs](../Scripts/UI/ToastQueue.cs)

- **역할**: 공용 안내 메시지 (GDD 10.7 · 11.3, UI 문서 4). 줄은 Game의 `Toasts`가 갖고 여기는 꺼내 보여 준다. `Toasts.Show(ToastKind, 글, 대상 위치?, 이름표?)`. 순위(`ToastKind`) = 선반 고장 1 · 일급 밀림 · 알바 지침 2 · 교육 끝 4 · 그 밖 5.
- **동작**: 760 × 140 패널(위 가운데 y600) 한 번에 1개 2초(실제 시간), 0.2초 팝. 글의 ` — `는 줄바꿈. `ShowNow` = 줄을 안 서고 바로 바꿈(배치 화면 안내). 줄 3개 — 넘치면 순위 낮은 것(같으면 오래된 것) 버림, 꺼낼 땐 순위 높은 것(같으면 먼저 온 것). 탭 = `CameraRig.LookAt(대상)`(대상이 없으면 터치를 막지 않음). 대상이 화면 밖이면 가장자리 화살표 + 안쪽 이름표 5초, 화면에 들어오면 숨김. 값은 모두 `임시` 상수.
- **연결**: 선반 고장(`StorageRepair`) · 일급 못 줌(`DayService`) · 알바 지침(`StaffWorker`) · 교육 끝(`TrainingDesk`) · 고용 · 배치(`StaffService`) · 보관함으로 돌아간 물건(`CenterArranger` · `ObjectWallPusher`) · 산 물건(`ObjectInfoPopup`) · 아직 없는 창(`MenuView` · `BossRoomView`).
- **씬**: 루트에 놓인 프리팹 `Resources/NoticeUI`(오버레이 캔버스, 정렬 460) — `Panel` · `EdgeArrow` · `EdgeLabel`은 꺼진 채.
- **주의**: 진동 · 소리 · 위로 밀어 닫기는 없음.

#### StaffInfoSheet
[UI/StaffInfoSheet.cs](../Scripts/UI/StaffInfoSheet.cs)

- **역할**: 알바 정보 시트, 보기만 (GDD 10.1). 명찰 모양 — 왼쪽 증명사진(`StaffPortrait`), 이름 · 직무, 능력치 게이지, 일급 · 밀린 일급, 스트레스.
- **동작**: 처음 `Show` 때 오버레이 캔버스(정렬 450)를 코드로 만든다. 화면 아래 가운데 960 × 280 `임시`, 기준 해상도는 화면 방향마다(세로 1080 × 1920 · 가로 1920 × 1080). 게임은 안 멈추고 매 프레임 글 갱신.
- **주의**: 다음 탭(`PointerInput` Began) · 팝업(`IsGameplayInputBlocked`) · 해고면 닫히고 카메라도 플레이어로 돌아온다. 레이캐스트 안 받음 — 탭은 게임으로 간다. 내 캐릭터 가슴이 옆 알바보다 손가락에 가까우면 알바를 고르지 않는다(`StaffDragger.TryBegin`).
- **화면 밀기** (2026-12-30): 창 윗선 높이를 `CameraRig.Covered`(0 ~ 1)에 넣으면, 지켜보는 동안 카메라가 아래로 밀려 알바가 창 위 빈 곳에 온다. 줌은 안 바꾼다.

#### FlatLabelAligner
[UI/FlatLabelAligner.cs](../Scripts/UI/FlatLabelAligner.cs)

- **역할**: 바닥에 눕힌 글자를 카메라 방향으로 돌린다. 오브젝트가 돌아서 놓여도 글자가 뒤집히지 않는다. 붙은 곳 = 잠긴 구역 발판 `ExpansionPad` · 기차 명판 `Landmark_Train`.
- **주의**: `OnEnable`에서 한 번만 맞춘다 (`[ExecuteAlways]`).

#### RailPlacer
[UI/RailPlacer.cs](../Scripts/UI/RailPlacer.cs)

- **역할**: 레일 그리기 화면 (GDD 7.8, `IRailDrawing` 구현): 바닥을 끌면 가로 · 세로로 레일이 따라오고 6m 넘게 옆으로 꺾으면 모서리가 생긴다. 처음 자리로 돌아오면 이어져 [저장]이 켜진다.
- **동작**: 손을 떼도 남고, 끝을 다시 잡으면 이어 그린다. 다른 곳을 끌면 화면 이동. 저장 전에는 지금 레일 그대로. [저장] 때 늘어난 길이만큼 낸다(`PriceOf`, 값 = 카탈로그 `Rail`).
- **연결**: `GameLifetimeScope`가 `Scene<RailPlacer>` + `IRailDrawing`. 깔 수 있는지는 `RailTrack.Block` · `Obstacles`.

#### MiniMap
[UI/MiniMap.cs](../Scripts/UI/MiniMap.cs)

- **역할**: 미니맵 바탕을 `RenderTexture` 한 장(1024², 밉맵, 5.3MB)에 굽는다: 연 땅 · 분류기 · 적재함 · 레일 · 역 · 문 · 방 · 건물.
- **동작**: 0.2초마다 상태(땅 · 단계 · 배치 자리 · 레일 · 카메라 방향)를 비교해 **바뀌고 멈춘 뒤 한 번만** 다시 굽는다(같은 장에 덮어씀). 텍스처 내용이 사라졌을 때(`IsCreated`)도 다시 굽는다. 걷는 중이 아니면 쉰다. `Point` = 월드 → 지도 단위(한 변 360, 가운데 0), `TryFind(id)` = 건물 무리 자리.
- **연결**: 씬 `HudTop/MiniMap`에 붙는다. 바탕을 보여 주는 것은 `MiniMapMarks`, 켜고 끄기는 `MiniMapView`.
- **그림**: 건물 id → 그림 칸 · 크기 = `Icons`, 그림 한 장(6 × 6칸) = `Resources/MiniMapIcons.png`. 건물을 더하거나 모델이 바뀌면 `Icons`에 줄을 넣고 메뉴 `APC/UI/Bake MiniMap Icons`.
- **주의**: Canvas를 거치지 않고 그려서 정점 색을 직접 선형으로 바꾼다. 바탕에 그리는 것을 늘리면 `State()`에도 넣는다.

#### MiniMapMarks
[UI/MiniMapMarks.cs](../Scripts/UI/MiniMapMarks.cs)

- **역할**: 바탕 위 움직이는 표시 — 내 위치 · 보는 곳 테두리 · 기차 · 거의 찬 곳. `MapBasic/Map` · `MapLarge/Map`에 하나씩.
- **동작**: 씬에 놓아 둔 오브젝트를 0.2초마다 옮기고 켜고 끈다. 따로 Canvas(`Marks`)라 HUD 전체를 다시 묶지 않는다.
- **주의**: 기차 토막 40개 · 빨간 점 24개까지만 보인다. 더 필요하면 씬에 늘린다.

#### BoxWipe · BoxHole
[UI/BoxWipe.cs](../Scripts/UI/BoxWipe.cs) · [UI/BoxHole.cs](../Scripts/UI/BoxHole.cs)

- **역할**: 택배 상자 화면 전환 (GDD 11.4). `BoxHole` = 화면을 덮고 상자 윤곽(육각) 구멍을 내는 그래픽.
- **동작**: `Play(from, to, swap, done)` — from에서 닫고, 다 가려진 순간 `swap`, to에서 열고 `done`. 자리는 매 프레임 읽는다(카메라가 움직여도 플레이어를 따라감). 멈춘 시간에도 돈다.
- **연결**: 씬 루트 `BoxWipe`(캔버스 463), 도는 동안만 `Cover`를 켠다. `BossRoomView.wipe`가 부른다. 그림 `Art/UI/BoxWipe/Box` · `Box_Tape`. 길이는 인스펙터 `seconds`.
- **주의**: `BoxHole.Corners`는 `Box.png` 윤곽과 같은 비율이다 — 그림을 바꾸면 같이 고친다.

#### BossRoomView
[UI/BossRoomView.cs](../Scripts/UI/BossRoomView.cs)

- **역할**: 사장실 화면 (UI 문서 32, GDD 4.6 · 11.4). 들어가면 화면 전체를 덮는다. 시간은 흐른다.
- **동작**: 걷는 중(`Playing`) 플레이어가 사장실 벽 안쪽(`Area.TryRoomRect`)에 들면 `OpenPopup(stopTime: false)` + `Body` · `BossRoomModels` 켜기. 물건(`Desk`): 주문 전화기는 `ObjectBuyPage.Open`, 인사 책상은 `StaffPage.Open`, 컴퓨터는 `PlayerUpgradePage.Open`, 센터 모형 탁자는 화면을 닫고 `ObjectPlacer.Begin`(플레이어가 방 안에 있어 끝나면 다시 뜬다), 창이 없으면 준비 중 알림(`Toasts.Show`). 문으로 드나들 때는 `BoxWipe`가 다 가린 순간에 화면을 켜고 끈다(`WalkIn` · `WalkOut`, 도는 동안도 `IsOpen`). [센터로] = 전환 뒤 문 앞(`DoorStep`), 기찻길 그리기는 전환 없이 `Leave`, 배치 화면에서 돌아올 때도 바로 뜬다. 방은 땅에 놓인 `Office`(사장실) 안의 `SiteModule`에서 찾는다. 열 때 `Follow`가 버튼을 화면에 보이는 물건 자리에 맞춘다. 열린 동안 본 카메라 `cullingMask` 0(가려진 센터를 안 그림), 안내 화살표 끔.
- **연결**: 씬 `HudTop/BossRoom`(UI)과 루트 `BossRoomModels`(3D 물건 6개 · 방 `Room` · 그림자 판 `FloorShadow` · 원근 카메라 `ModelCamera`). 방 전체를 `Art/Temp/HUD/BossRoom_Models.renderTexture`(1080 × 2400)에 찍고 `Body/Objects`의 `RawImage`가 화면에 꽉 채운다 — 폭은 늘 같고 짧은 화면은 위아래가 잘린다. 닫으면 텍스처를 놓아준다.
- **크기 고치기**: `BossRoomModels`를 켜고 `<물건>`의 Position · Rotation · Scale을 바꾼다. 버튼과 이름표는 열 때 물건을 따라온다(버튼 크기를 직접 고쳐도 덮어쓴다). 이름표 높이는 `Body/Objects/<물건>/NameTag`의 Pos Y. 켜 둔 채 저장해도 시작할 때 꺼진다.
- **모델**: `Art/Model/Prop_5/BossRoom/BossRoom_*.fbx` 물건 6개(각 900버텍스 이하)와 방 `BossRoom_Room`, 재질 하나 `M_BossRoom`(`APC/SoftTone`, 21색 팔레트). `Tools/Blender/boss_room_props.py`가 만든다 — 색 · 모양은 스크립트를 고치고 다시 내보낸다: `blender -b --factory-startup -P Tools/Blender/boss_room_props.py -- <프로젝트>/Assets/Art/Model/Prop_5/BossRoom -`. `Prop_5` 아래라 가져올 때 모서리 선 · AO가 구워진다.
- **주의**: `BossRoomModels`는 (60, 300, −54)에 둔다 — 늘 열린 땅 위라 실내 색(시간대 색 없음), 높아서 바닥 그라데이션 없음. 열 때 본 카메라 방향만큼 돌려 빛이 늘 앞에서 온다. 물건 모델을 바꾸면 같은 이름 자식을 바꾸고 `BossRoomView.items[].model`에 그 렌더러를 넣는다. 바닥 그림자는 본 화면과 같은 방향광 · `M_FloorShadow`라 저사양 등급에선 없다. 가로 화면 배치는 없다.

#### BuildingMenu
[UI/BuildingMenu.cs](../Scripts/UI/BuildingMenu.cs)

- **역할**: 주요 건물 원형 메뉴 (UI 문서 13, GDD 11.4).
- **동작**: `LockedAreaPopup.TappedElsewhere`(잠긴 구역이 아닌 곳의 짧은 탭)를 받아 `Registry<PlacedObject>`의 주요 건물(`CenterRules.IsMain`) 중 광선에 가장 먼저 닿는 것을 연다. 매 `LateUpdate`에 건물 중심으로 옮긴다.
- **연결**: 정보 = `ObjectInfoPopup.Open`(`ShopItem.Buy` = null이면 정보만), 업그레이드 = `DialogUI.Confirm` → 센터 확장 건물 `SiteExpansion.TryUpgrade`, 분류기 `CastleWorks.TryBuyPart`, 기차역은 바로 `IRailDrawing.Begin`. 뒤로가기 = `SettingsPopup.buildingMenu`.
- **씬**: `HudTop/BuildingMenu`(늘 켜 둠) → `Ring`(꺼진 채, 자체 캔버스 정렬 1).
- **주의**: 건물 이름 · 설명 · 그림은 `ObjectCatalog_Castle`. 그림은 `MiniMapIcons`에서 잘라 낸 것이라 모델이 바뀌면 다시 만든다.

#### LoadTags · LoadTag
[UI/LoadTags.cs](../Scripts/UI/LoadTags.cs) · [UI/LoadTag.cs](../Scripts/UI/LoadTag.cs)

- **역할**: 트럭 · 하차 팔레트 위 적재량 말풍선 (UI 문서 14, GDD 11.4). 늘 보인다.
- **동작**: 매 `LateUpdate`에 `Registry<OutboundTruck>` · `Registry<InboundTruck>` · `Registry<SharedStorage>`(Pallet)를 돌아 화면에 보이는 것만큼 말풍선을 `SetActive`로 켜고 옮긴다. 글자는 수가 바뀔 때만 고친다.
- **연결**: 자리 = `TruckRig.Top`(모델 지붕) · `SharedStorage.Center` + 쌓인 높이. 수 = `OutboundTruck.Loaded/Needed` · `InboundTruck.Remaining/Capacity`. `ObjectPlacer.IsActive`면 숨김.
- **씬**: `HudTop/LoadTags`(맨 앞 자식 = 다른 HUD 아래, 자체 캔버스) → `Trucks` 20개 · `Pallets` 10개(꺼진 채). 모양은 프리팹 `Prefabs/UI/LoadTag_Truck` · `LoadTag_Pallet`을 고치면 모두 바뀐다.
- **주의**: 한 화면에 20 · 10개를 넘으면 넘친 것은 안 보인다 — 씬에 더 놓고 배열에 넣는다.

#### LockedAreaPopup
[UI/LockedAreaPopup.cs](../Scripts/UI/LockedAreaPopup.cs)

- **역할**: 잠긴 구역 개방 말풍선 (UI 문서 12, GDD 4.5 · 11.4).
- **동작**: UI 밖 짧은 탭(0.35초 · 20px) → `Registry<InteractionZone>`의 `ExpansionPad` 중 `IsHit`(발판 바닥 또는 잠긴 건물)인 것을 연다. 잠긴 구역이 아니면 `TappedElsewhere`(`BuildingMenu`가 듣는다). 매 `LateUpdate`에 발판 위로 옮기고, 화면 끝에서 밀리면 꼬리만 구역 쪽으로. 빈 곳 · 같은 구역 탭 · 다른 창 · 뒤로가기(`SettingsPopup.lockedArea`)에 닫힌다.
- **연결**: [돈 넣기] = `PurchasePad.PayAll`. 알림창은 `SpaceOpenings.Opened`를 듣고 상태가 `Playing`이 되면 `DialogUI.Alert`(땅 보여 주기 연출 뒤).
- **씬**: `HudTop/LockedArea`(늘 켜 둠) → `Bubble`(꺼진 채, 자체 캔버스 정렬 1). 그림 `Art/UI/Bubble_Body` · `Bubble_Tail`(꼬리가 따로 움직여 나눔) · `Icon_Lock`.

#### EarningsPopup
[UI/EarningsPopup.cs](../Scripts/UI/EarningsPopup.cs)

- **역할**: 누적 수익 팝업 (UI 문서 24, GDD 11). 씬 `HudTop/Earnings`(스크립트, 늘 켬) 아래 `Panel`을 SetActive로 켜고 끈다.
- **동작**: `CashHud` 버튼 → `Open`(Playing일 때만, `OpenPopup(stopTime: false)`). 떠 있는 동안 `Wallet.TotalEarned` · `Wallet.Cash` · `SiteExpansion.Stage`가 바뀌면 글자를 다시 쓴다.
- **연결**: 뒤로가기는 `SettingsPopup.earnings`가 닫는다.
- **주의**: 다음 레벨까지 = `SiteExpansion.UpgradePrice` − 가진 돈 — 센터 레벨은 번 돈이 아니라 확장 값을 내면 오른다(GDD 9.1).

#### CalendarPopup · CalendarCell
[UI/CalendarPopup.cs](../Scripts/UI/CalendarPopup.cs) · [UI/CalendarCell.cs](../Scripts/UI/CalendarCell.cs)

- **역할**: 달력 + 지출 말풍선 (UI 문서 22 · 23, GDD 11.4). 씬 `HudTop/Calendar`(스크립트, 늘 켬) 아래 `Panel` · `Panel/Spending`을 SetActive로 켜고 끈다. 날짜 칸은 `Prefabs/UI/CalendarCell` 42개(여섯째 줄은 필요한 달만).
- **동작**: `DayHud/Content/Panel` 버튼 → `Open`(시간은 흐름). 날짜는 `DayHud.DateOf`, 지출은 `DayService.Spends`. 떠 있는 동안 지출 · 날이 바뀌면 다시 그린다.
- **연결**: 뒤로가기는 `SettingsPopup.calendar` → `Back`(말풍선 → 달력 순서).

#### MenuView
[UI/MenuView.cs](../Scripts/UI/MenuView.cs)

- **역할**: HUD 메뉴 (UI 문서 20, GDD 11.1). `MenuButton`을 누르면 X로 바뀌고 둥근 버튼 6개가 펼쳐진다.
- **동작**: `Items`를 `SetActive`로 켜고 끈다. 펼친 동안 날짜 칸(`covered`)을 숨긴다. `GameState.Playing`이 아니게 되면(설정 · 사장실 · 정산) 스스로 접는다. 가로 화면은 높이에 맞춰 줄 전체를 줄인다(`Fit`).
- **연결**: [설정] = `SettingsPopup.openButton`이 이 버튼(직접 듣는다), [게임 종료] = `SettingsPopup.AskQuit`, 나머지는 `soon`의 준비 중 안내(`Toasts`). 창을 만들면 `soon`에서 빼고 잇는다. 뒤로가기는 `SettingsPopup.menu`가 먼저 접는다.
- **씬**: `HudTop/Menu`(늘 켜 둠) → `Items`(꺼진 채, 자체 캔버스 정렬 1 — 안내 화살표 0보다 앞). 아이콘 `Art/Temp/HUD/Hud_IconMission` · `Book` · `News` · `Bug` · `Power`는 임시 그림, 설정은 `Art/UI/Icon_Gear`.

#### MiniMapView
[UI/MiniMapView.cs](../Scripts/UI/MiniMapView.cs)

- **역할**: 미니맵 세 모습 `MapButton` · `MapBasic` · `MapLarge` 중 하나만 `SetActive(true)`. 씬 `HudTop/MiniMap`에 붙는다.
- **동작**: `MapButton`으로 접힌 채 시작한다(`Awake`). 걷는 중(`Playing`)이 아니면 `Body`를 끈다. 거의 찬 곳이 있으면 지도 버튼에 느낌표(`Alert`). 확대 지도의 이름표는 `tags`(건물 이름 앞부분 · 오브젝트 · 옮기는 px) — 그 건물이 있을 때만 켜고 자리를 따라간다.

#### OfflineRewardPopup
[UI/OfflineRewardPopup.cs](../Scripts/UI/OfflineRewardPopup.cs)

- **역할**: 오프라인 보상 월급 봉투 팝업. 닫힌 봉투 클릭 → 덮개 열림 + 정산 종이 + 도장 → [보상 받기] / [광고 2배].
- **동작**: 가로 · 세로 레이아웃을 따로 두고 화면 방향에 맞춰 바꾼다. DOTween 무료 API만.
- **연결**: 저장을 켰을 때만 만들어지는 `OfflineRewardService`(지금은 꺼 둠) · `IAds` · `GameManager` · `GameDatabase` 주입. 하이어라키는 `OfflineRewardPopupBuilder`(메뉴 `APC/UI/Build Offline Reward Popup`).

#### StaffPortrait
[UI/StaffPortrait.cs](../Scripts/UI/StaffPortrait.cs)

- **역할**: 알바 증명사진: 켜진 모델(유니폼 · 코스튬)을 멀리 떨어진 곳에 복제해 정면 상반신을 한 장 찍고 바로 지운다.
- **연결**: `StaffInfoSheet` · `StaffPage` · `PlayerUpgradePage`.
- **주의**: 걷는 중이어도 복제본은 기본(서 있는) 자세다. 찍는 동안만 시간대 어둠(`_DayExteriorShade` 등)을 0으로, 명암 빛(`_APC_ShadeDir`)을 정면 위로 둬 밤 · 시점 회전과 상관없이 얼굴이 밝다. 본 베이킹 렌더러는 `localBounds`가 복제되지 않아 `BoneSkin.Play`가 처음 틀 때 다시 넣는다.

### 9.2 UI/Objects — 오브젝트 배치 화면

#### ObjectPlacer
[UI/Objects/ObjectPlacer.cs](../Scripts/UI/Objects/ObjectPlacer.cs)

- **역할**: 오브젝트 배치 화면 (GDD 4.4 · 11.4, UI 문서 35). 사장실 센터 모형 탁자 → 3D 부지를 비스듬히 위에서(`PlacementCameraConfig`) 본다. 게임은 멈춘다. 이 클래스 = 열기 · 닫기 · 확인창 · 보관함 카드(테두리 = 강화 단계) · 안내 화살표, 나머지는 부품([9.2](#92-uiobjects--오브젝트-배치-화면)).
- **한꺼번에 저장**: 바뀐 것을 모아 두었다가 [배치 저장](`Save`)에서 한꺼번에 적용한다. 저장 안 한 것이 있으면 [닫기]에서 확인창 → [네]면 되돌리고 나간다. 막힌 까닭은 공용 안내 메시지(`NoticeUI`)로.
- **고른 것의 버튼** (UI 문서 36): `SelectPanel` — 배치 · 회전 · 보관 · 취소 · 업그레이드 · 판매. 종류에 따라 `ObjectEditor.Select`가 켜고 끈다. 판매 값 = `ObjectInventory.SellPriceOf`(첫 개 값 × `CenterConfig.SellRate`), 저장할 때 받는다.
- **업그레이드** (UI 문서 43): [ObjectUpgradePopup](../Scripts/UI/ObjectUpgradePopup.cs), 씬 `HudTop/ObjectPlace/Upgrade` — 선반만. 값 `EconomyConfig.ShelfStageCosts`, 올리기 `Warehouse.RaiseShelfStage`. 배치 저장과 상관없이 바로 낸다.
- **탭 · 빈 칸**: 탭 분류 = `ObjectBuyPage.TabOf`, 놓을 수 있는 빈 칸 = `ObjectRules.FreeCells` → `ObjectOverlay.DrawFree`(고른 것 · 놓인 수가 바뀔 때만 다시).
- **연결**: 스크립트는 `HUD Canvas/ObjectPlacer`, 화면은 `HudTop/ObjectPlace`(꺼진 채). `IObjectPlacing` 구현(`PlaceAt` → `ObjectAutoFill`, `MoveTo`)이라 게임 층은 포트로 부른다. 튜토리얼은 정적 `HintId`(놓을 물건) · `HintRect`(놓을 자리).
- **주의**: 몸체 안에 작업 자리가 있는 물건은 카탈로그 `walk`를 `Colliders`나 `Over`로 둔다 — `Block`이면 늘 못 가는 자리로 세어 저장이 막힌다.

#### 배치 화면 부품
[UI/Objects/ObjectEditor.cs](../Scripts/UI/Objects/ObjectEditor.cs) · [UI/Objects/ObjectEdits.cs](../Scripts/UI/Objects/ObjectEdits.cs) · [UI/Objects/ObjectRules.cs](../Scripts/UI/Objects/ObjectRules.cs) · [UI/Objects/ObjectRoutes.cs](../Scripts/UI/Objects/ObjectRoutes.cs) · [UI/Objects/ObjectPointer.cs](../Scripts/UI/Objects/ObjectPointer.cs) · [UI/Objects/ObjectOverlay.cs](../Scripts/UI/Objects/ObjectOverlay.cs) · [UI/Objects/ObjectWallGeometry.cs](../Scripts/UI/Objects/ObjectWallGeometry.cs) · [UI/Objects/ObjectWallPusher.cs](../Scripts/UI/Objects/ObjectWallPusher.cs) · [UI/Objects/ObjectAutoFill.cs](../Scripts/UI/Objects/ObjectAutoFill.cs)

- **역할**: `ObjectPlacer`(화면 · 버튼)가 쓰는 부품.
  - `ObjectEditor` = 편집 동작: 고르기 · 끌기 · 보관함에서 꺼내기 · [배치] · 돌리기 · 보관 · 판매. 실제 오브젝트를 바로 움직인다(게임은 멈춤).
  - `ObjectEdits` = 건드린 오브젝트의 원래 상태 + [적용](필수 오브젝트 · 동선 확인 → 뺀 것 지우기 · A* 다시 굽기 · 알바 다시 판단) · [되돌리기].
  - `ObjectRules` = 놓기 판정: 칸 0.5m, 뿌리 = 몸체 가운데, 못 놓음 = 열린 구역 밖 · 경계 넘음 · 허용 구역 아님 · 몸체 겹침 · 다른 작업 존 덮음 · 기찻길 위 · 벽과 겹침. 벽에 붙는 오브젝트(`mount`)는 그 벽에 붙어야 하고, 하위 건물은 제 주요 건물 범위 안이어야 한다(GDD 4.3). 주요 건물은 하위 건물 · 작업 자리에 대해 모델이 선 자리만 막는다. 걸린 상대는 `HasConflict` · `ConflictRect`.
  - `ObjectRoutes` = 동선 검사: 0.5m 격자에서 사람이 설 수 있는 가장 큰 덩어리에 작업 존이 닿는가 — 열 때 닿던 존(`Before`)이 안 닿게 되면 막힘. 땅만 본다(사장실 방 안은 빼고).
  - `ObjectPointer` = 손가락 · 마우스: 오브젝트 위면 고르고 끌기, 빈 곳이면 카메라 이동, 두 손가락 · 휠 = 줌.
  - `ObjectOverlay` = 바닥 그림: 0.5m 격자 + 작업 자리 + 몸체 칸(초록 · 빨강) + 걸린 상대 테두리.
  - `ObjectWallGeometry` · `ObjectWallPusher` = 벽(부지 바깥 벽 · 사장실 방 벽)과 모델의 겹침 판정, 겹치면 벽 안쪽 가장 바깥 1m 격자로 밀고 그래도 안 되면 가까운 놓을 수 있는 칸. 땅이 열리거나 배치 화면을 나간 뒤 팝 연출이 끝나면 한 번.
  - `ObjectAutoFill` = 정해진 자리에 자동 놓기(`PlaceAt(id, point, yaw, out why)` — 못 놓으면 이유: "목록에 없음" · "열린 구역 밖" · 판정 이유 · "작업 자리가 다른 존과 겹침"). 디버그 [최종 형태] · `IObjectPlacing`.
- **연결**: 판정은 `IPlacementSpace`(몸체 겹침) · `Areas`(구역 · 방) · `RailTrack`. 칸 크기는 `ObjectCatalog`의 `body`(m) · `snap` · `walk`.

### 9.3 UI/Settings — 설정 창

#### SettingsPopup · SettingsRows · MorphToggle · UIRaycastArea
[UI/Settings/SettingsPopup.cs](../Scripts/UI/Settings/SettingsPopup.cs) · [UI/Settings/SettingsRows.cs](../Scripts/UI/Settings/SettingsRows.cs) · [UI/Settings/MorphToggle.cs](../Scripts/UI/Settings/MorphToggle.cs) · [UI/Settings/UIRaycastArea.cs](../Scripts/UI/Settings/UIRaycastArea.cs)

- **역할**: 설정 창 (UI 문서 6, GDD 11.3). `SettingsPopup` = 열기 · 닫기 · 뒤로가기 · 게임 종료, `SettingsRows` = 7줄(배경음 · 효과음 · 언어 · 알림 · 진동 · 절전 모드 · 프레임), `MorphToggle` = 스위치, `UIRaycastArea` = 그리지 않고 터치만 받는 투명 그래픽.
- **동작**: 줄은 켜질 때 `GameOptions` · `FrameLimit` 값으로 채우고 바꾸면 바로 저장한다. 프레임은 30 · 60, 절전 모드 동안은 30으로 묶인다. 열려 있는 동안 게임이 멈춘다.
- **뒤로가기** (모바일 Back = PC Esc): 떠 있는 것 하나를 닫는다 — 확인창 → 설정 → 메뉴 → 잠긴 구역 말풍선 → 건물 메뉴 → 누적 수익 → 달력. 아무 창도 없으면 게임 종료를 묻는다(`AskQuit`).
- **게임 종료**: [네] → 저장이 서버에 닿을 때까지 최대 3초 기다린 뒤 앱을 끈다(에디터는 Play를 멈춤).
- **씬**: 루트 `SettingsUI`(오버레이 캔버스, 정렬 465 — 안내 메시지 460 위 · 확인창 470 아래) → `SettingsPopup`(늘 켜 둠) → `Body`(꺼진 채) → `Window`. 여는 버튼 = HUD 메뉴의 [설정](`HudTop/Menu/Items/Settings`) · 시작 화면의 [설정]. 그림은 `Art/UI`(2D 담당 시안, 1080 × 1920 기준 1:1).
- **주의**: 언어는 번역이 없어 한국어 하나만 있다. 에디터에선 Game 뷰에 포커스가 없으면 Esc가 안 들어온다.

---

## 10. APC.Debug — 치트 · 측정

디버그 메뉴 · 성능 패널 · 최종 형태. Game · UI를 안다. 디버그 메뉴는 일반 빌드에서도 켜져 있다(`DebugMenu.releaseBuild`).

### 10.1 Debugging

#### DebugMenu
[Debugging/DebugMenu.cs](../Scripts/Debugging/DebugMenu.cs)

- **역할**: 치트 메뉴 (IMGUI, GDD 15.3). 에디터 · Development 빌드에서 동작하고, `releaseBuild`(기본 켬)면 일반 빌드에서도 동작한다 — 출시 전에 끈다. 열기 = 왼쪽 아래 톱니 버튼 또는 F1.
- **여는 버튼**: 왼쪽 아래 구석의 작은 톱니(52px, 그림 파일 없이 코드로 그림). 누르면 오른쪽에 `[DEBUG]` `[CHEAT]`가 펼쳐지고, 다시 누르면 패널까지 닫힌다. F1은 펼치고 DEBUG를 연다.
- **[CHEAT] = 진행을 바꾸는 것**:
  - 돈 · 무료 알바(`+직무`, `Hire 100 mixed` = 고른 직무를 섞어 100명) · 다음 트럭을 황금으로 · 오프라인 수익 지급(저장을 켰을 때만).
  - 센터: `센터 Lv.N로`(연출 없이 한 단계 넓힘) · `잠긴 구역 열기` · **구간 건너뛰기** 단추 14개(`CenterSkip`).
  - 넘침 · 고장: `Pallet fill` · `Shelf fill` = 가까운 것을 가득 채움(경고 뒤 무너짐), `Pallet topple` · `Shelf burst` = 바로, `Fix all broken`.
  - `Final form (all max)` = **[최종 형태]**: 튜토리얼 끔 → 사장 강화 · 트럭 단계 최대 → 끝 단계까지 넓힘 → `FullMapFinalForm.Build` → 선반 단계 최대. 돈은 그대로.
- **[DEBUG] = 진행은 그대로인 도구**: 배속 · 프레임 · 일시정지 · 발자국 · 저장 · `세이브 지우고 다시 시작` · 튜토리얼 넘기기 · 끄기 · `하루 넘기기`(메뉴를 닫을 때 넘어간다) · 카메라 뷰(자유 이동)와 시점 회전 · 제자리 복귀 · 그림자 · 외곽선 · 시간대 조명 · 알바 목록(앞 12명) · 코스튬 100% · 판단 간격 · 이동 방식 · 본 베이킹 비교 · `Bench 100 workers`(`StaffMoveBench`).
- **주의**: IMGUI는 EventSystem에 안 잡히므로 `ContainsScreenPoint`로 `UiHitTest`에 영역을 알려 준다. 새 항목은 진행을 바꾸면 `DrawCheats`, 아니면 `DrawDebug`에 더한다. 패널은 스크롤 뷰라 끌기 · 휠로 내린다.

#### PerformanceHUD
[Debugging/PerformanceHUD.cs](../Scripts/Debugging/PerformanceHUD.cs)

- **역할**: 성능 측정 패널. 왼쪽 아래 [PERF] 버튼 · F2로 열고 닫는다. 씬 루트 `PerformanceHUD`(꺼진 채 — 쓰려면 켠다. 성능 비교 빌드는 `PerfCompareBuilds`가 켠다).
- **동작**: 열려 있을 때만 0.5초마다 글자를 고친다 — FPS · 프레임 시간(지금 · 연 뒤 평균 · 33ms 넘은 수), CPU 메인 · 렌더 스레드 · GPU와 그중 병목, 스크립트 시간, 배치 · SetPass · 삼각형, 메모리 · 텍스처 · 메시 · GC, 벽 컷아웃 · VFX 풀 · 그림자 방식. 닫혀 있으면 프로파일러 기록도 끈다.
- **주의**: 켜면 목표 프레임을 인스펙터 `targetFPS`로 바꾼다. GC 할당은 Development 빌드에서만 값이 있고, 에디터 값은 에디터 몫이 섞여 크다. 패널은 터치를 막지 않는다.

#### FpsCounter
[Debugging/FpsCounter.cs](../Scripts/Debugging/FpsCounter.cs)

- **역할**: FPS 한 줄. 0.5초마다 평균 FPS · 프레임 시간을 글자로 — `TMP_Text.SetText` 서식이라 갱신해도 문자열을 만들지 않는다. 지금 씬에는 없다(측정 씬을 지웠음) — FPS만 볼 때 TMP 글자에 붙여 쓴다.
- **주의**: Awake에서 `Application.targetFrameRate = 120`(인스펙터 `targetFPS`) — 없으면 Android 기본 30에 묶여 실제 FPS가 안 보인다. `FrameLimit.Apply(targetFPS)` — DEBUG에서 고른 값이 있으면 그것.

#### StaffMoveBench
[Debugging/StaffMoveBench.cs](../Scripts/Debugging/StaffMoveBench.cs) · [Staff/StaffMarkers.cs](../Scripts/Staff/StaffMarkers.cs)

- **역할**: 알바 100명 이동 비용 비교. 에디터와 기기에서 같은 코드. DEBUG `Bench 100 workers` 또는 실행 인자 `-staffbench[=초]`(5초 미만 = 동작 확인용 한 바퀴)로 시작한다.
- **동작**: 최종 형태를 만들고 알바를 100명(전원 유니폼)으로 맞춘 뒤 장면 idle → busy → walk(`StaffWorker.DebugRoam`) → crowd(작업 자리가 가장 몰린 8m 안에서만 걷기) → fixed(100명이 제자리, `Toggles`를 하나씩 끔) → outline(〃, 가려진 테두리 · 드로어만 끄며 기본 거리도) → empty(알바 0명) → mixed(〃, 절반은 코스튬 · 절반은 상자 든 자세) → scale100 · 200 · 400(인원을 늘리며 base · managerFlow만), 화면 near · far에서 방식 base · moveOff(`StaffNav.Frozen`) · managerFlow(`StaffNav.Mode`, walk · busy만) · animator(본 베이킹 전 — `StaffWorker.DebugRewear`, 〃) · bodyOff를 차례를 바꿔 가며 잰다. 결과 = `persistentDataPath/StaffBench/시각.csv`, 개발 빌드는 오래 걸린 항목 25개도 `시각-top.csv`.
- **연결**: 구간 마커 `StaffMarkers`(`Staff.Think` · `Staff.WaitSpot` · `Staff.ChooseStand`), 횟수 `StaffMover.ParkRequests` · `StaffThinkBudget.TotalThinks`.
- **주의**: 이번 실행은 저장하지 않는다(`DebugBlockSave`). walk로 바꾼 알바는 되돌리지 않으므로 끝나면 다시 켠다. 장면을 고르면 `-staffbench=8:fixed,empty`(이름 앞부분, 쉼표로 여럿). fixed · empty는 최대 줌아웃만 재고 플레이어가 건물 옆을 계속 걷는다(`PlayerMover.DebugInput`). `active` 열(실제로 켜진 알바)이 `workers`와 다르면 그 줄은 버린다. idle · busy도 숨은 알바를 켜고 잰다(`StaffWorker.DebugShow`). 구간 값은 에디터 · 개발 빌드에만 있고 릴리즈는 NA.

#### OptimizationProbe
[Debugging/OptimizationProbe.cs](../Scripts/Debugging/OptimizationProbe.cs)

- **역할**: 최적화 단계 전 · 후 측정. 씬에 두지 않고 MCP · 디버그 코드가 붙인다.
- **동작**: `PrepareStandard(workers = 40)` = `GameSave.DebugBlockSave` 켬 · 품질 `Mobile` · 무작위 씨앗 1234 · 알바를 하차 · 분류 · 피킹 · 스캔 차례로 N명까지. `ZoomOutView` = 자유 모드 · 최대 거리 · 초점 (24, 0, −10)(`CameraRig` 비공개 값 리플렉션). `Run(label, frames = 300)` = Batches · SetPass · 정점 · 메시 메모리 · PlayerLoop 평균/최대 · GC를 재 콘솔 한 줄 `[OptimizationProbe] …` + static `LastResult`, 끝나면 스스로 지움.
- **주의**: 단계 사이 비교는 게임 상태가 흔들려 Batches ±50 — 효과를 정확히 보려면 `Time.timeScale = 0`으로 같은 프레임 A/B. 결과는 Optimization.md 1.2g.

#### FullMapFinalForm
[Debugging/FullMapFinalForm.cs](../Scripts/Debugging/FullMapFinalForm.cs)

- **역할**: [최종 형태] = 가득 찬 센터 만들기. `DebugMenu`가 끝 단계까지 넓힌 뒤 부른다.
- **동작**: `Build(train)` = `CenterArranger.PlaceFull`로 배치표(`CenterLayout.csv`)대로 놓고, 기차와 분류기 부품을 끝까지 열고(`TrainLandmark.DebugMax` · `CastleWorks.DebugMax`), 알바를 직무마다 최대 20명 채운다. `train`을 끄면 기차역 · 기찻길 · 기차를 뺀다(구간 13의 시작).
- **연결**: 자동 검사는 테스트 `FinalFormTests`, 물류 측정은 `CastleFlowProbe`.

#### CenterSkip
[Debugging/CenterSkip.cs](../Scripts/Debugging/CenterSkip.cs)

- **역할**: 구간 건너뛰기 (GDD 15.3) — 시퀀스 구간 1 ~ 14 중 고른 것이 막 시작하는 상태를 만든다.
- **동작**: `Go(구간, 씬)`이 씬을 새로 열고, 다시 열린 씬의 `DebugMenu.Start`가 `Resume`으로 잇는다 → `FullMapStart.Done`을 기다림 → 시작 화면 넘기기(`StartScreen.Enter`) → 앞 구간의 할 일을 차례로(표 `Spots` = 놓기 · `Crew` = 고용, 5에서 잠긴 구역 — `LockedArea`가 치워질 때까지 기다린다, 7 · 9에서 `SiteExpansion.Expand`, 분류기를 놓으면 공짜 톱니바퀴도 끼움 `CastleWorks.DebugFit`) → 바닥 돈을 치우고 `Segments`의 돈을 준다 → `Arrived`. 13 · 14는 `FullMapFinalForm`(13은 기차 없이).
- **연결**: 놓기는 `IObjectPlacing.PlaceAt`이라 배치 화면과 같은 규칙이고, 못 놓으면 `[센터] … 못 놓음` 에러. 자동 검사는 테스트 `FinalFormTests`(+ `ObjectPlacer.DebugBroken` = 규칙에 안 맞게 놓인 것 목록).
- **주의**: 자리는 그때 땅의 왼쪽 위에서 잰 m. 건물 크기 · 범위 · 배치 규칙을 바꾸면 표도 맞춘다.

---

## 11. APC.App — 조립

컨테이너만 있는 컴포지션 루트 — 모든 층을 아는 유일한 곳. 구조는 [2장](#2-주입--서로-찾는-법).

### 11.1 App

#### ProjectLifetimeScope · GameLifetimeScope
[App/ProjectLifetimeScope.cs](../Scripts/App/ProjectLifetimeScope.cs) · [App/GameLifetimeScope.cs](../Scripts/App/GameLifetimeScope.cs)

- **역할**: VContainer 컨테이너 2층 ([2장](#2-주입--서로-찾는-법)). `ProjectLifetimeScope`(루트) = 기본 `GameDatabase_Castle` · 서버(`ServerService` → `ISaveStore` · `IServerClock`) · `Metrics`(`IMetrics`) · `AdService`(`IAds`) · `ErrorReporter`. `GameLifetimeScope`(`NewGame` 씬) = 씬 DB · 상태 서비스 · `Registry<>` · 엔트리 포인트(`Ticker` · `Billboards` · `VfxPool` · `CargoRenderer`) · 센터 서비스 · 씬 서비스(`Scene<T>`) · 포트 구현.
- **동작**: 빌드 콜백 둘 — ① `LockedArea.Create` · `ShopNews.Attach` · `StartScreen` 켜기(`CenterConfig.StartScreen`), ② `Spawn.Bind` · `StaffInfoSheet.Attach` · 씬 루트 전부 `InjectGameObject`. `OnDestroy`에서 `Spawn.Unbind`. 오프라인 수익은 저장을 켰을 때만 만들고 아니면 null로 등록한다.
- **연결**: 루트 프리팹 `Assets/Prefabs/ProjectLifetimeScope.prefab` ← `Assets/Settings/VContainerSettings.asset`(Preloaded). 씬 스코프는 씬 맨 위 `GameLifetimeScope` 오브젝트, 부모는 자동으로 루트.
- **주의**: 씬 서비스는 함수 등록(`Register<T>(_ => found)`) — `RegisterInstance`는 서로 `[Inject]`로 가리키는 씬 서비스를 순환 검사가 막는다. 규칙 TechStack 5.2b.

#### ErrorReporter
[App/ErrorReporter.cs](../Scripts/App/ErrorReporter.cs)

- **역할**: 에러 · 예외 · Assert 로그를 지표 `MetricEvents.Error`로 보낸다 — 릴리즈엔 정보 · 경고 로그가 없어 기기 문제는 이것으로 본다.
- **동작**: 루트 스코프 엔트리 포인트(`IStartable`) — `Application.logMessageReceived` 구독, `Dispose`에서 끊음. 세션당 20건 · 같은 글(앞 120자)은 1번, 보내는 중에 난 에러는 안 보냄. `where` = 스택에서 `UnityEngine.Debug` · `APC.GameLog` 줄을 건너뛴 첫 줄.

---

## 12. APC.Editor — 에디터 도구

씬 · 프리팹 · 데이터 생성 메뉴와 자가 점검. 빌드에 안 들어간다. 네임스페이스 `APC.EditorTools`.

### 12.1 Editor

#### FurShellBuilder (털)
[Editor/FurShellBuilder.cs](../Scripts/Editor/FurShellBuilder.cs) · 셰이더 `Shaders/Toon/APC_MatCapToon.shader`의 `_FUR` · 재질 `Art/Materials/M_SofaFur` · 무늬 `Art/Textures/T_FurMap.png`

- **역할**: 메뉴 `APC/Art/Build Fur Shells` — 고른 fbx에서 정점 색 G를 칠한 면만 얇은 털 층 8겹으로 겹친 메시 하나(`{이름}_Fur.asset`)를 만든다. **지금 게임에 쓰는 곳은 없다**(도구와 셰이더만 남아 있다).
- **동작**: 재질은 `APC/MatCapToon`의 Fur Shells 체크를 켠 것. 층마다 부드러운 노멀(uv3) 쪽으로 밀고, `T_FurMap`이 층 높이보다 낮은 픽셀은 버린다(반투명 아님). 길이 · 굵기 · 처짐 · 색은 재질에서.
- **주의**: 모델을 다시 받으면 메뉴를 다시 누른다. fbx는 `Prop_1` · `Prop_2` 폴더에 있어야 uv3가 구워진다. `_WALL_GRADIENT`와는 같이 못 쓴다(uv1).

#### CsvRowCodeGen
- **역할**: 기획 CSV 1 · 2행(이름 · 타입) → 행 클래스 자동 생성 (`AssetPostprocessor`). 값 가져오기는 CSV 패키지 `com.company.csvsystem`의 `CsvTableAsset<T>`가 맡는다. 규칙은 TechStack 5.4.
- **동작**: `Assets/Data/Tables/*.csv` 가져오기 → 패키지 `CSVParser`로 읽음 → `Assets/Scripts/Data/Generated/{이름}Row.cs`(struct, namespace `APC.Data`)를 다시 씀(내용이 같으면 안 씀). 바뀌면 다음 틱 `Refresh` → 컴파일. 타입 별칭(int32 · single · boolean 등) · `T[]` · enum 이름. 이름 · 타입이 C# 이름이 아니면 쓰지 않고 에러.
- **스키마 → DTO**: `Assets/Data/Schema/*.csv`(값 줄 없이 이름 · 타입 · `#한글` 3행) → `{이름}Dto.cs`(`sealed class`, 한글은 주석).
- **연결**: `AlbaMessageTable`(`CsvTableAsset<AlbaMessageRow>`), `SaveDto`. 메뉴 `APC/Data/CSV 코드 생성 자가 점검`.
- **주의**: CSV는 UTF-8(엑셀 기본 CSV = CP949면 한글 깨짐). SO 에셋 Source에 CSV를 연결해야 값이 들어감.

#### BalanceSync
[Editor/BalanceSync.cs](../Scripts/Editor/BalanceSync.cs)
- **역할**: 밸런스 CSV 3개(`Assets/Data/Balance/{Economy · Upgrade · Price}.csv`) ↔ SO 양방향. 게임은 SO만 읽는다(빌드 · 서버에 CSV 없음, DTO와 무관).
- **동작**: CSV 저장 → `CsvToSo`, SO 저장(Ctrl+S) → `SoToCsv`(`OnPostprocessAllAssets` → 다음 틱 `Flush`). 같이 바뀌면 CSV 우선, 값이 같으면 안 씀. 값 오류(숫자 아님 · `[Min]` · `[Range]` 밖 · UTF-8 아님 · 모르는 줄) → 그 표는 SO에 안 넣고 콘솔 에러, 고칠 때까지 SO → CSV도 막음.
- **연결**: Economy = `EconomyConfig` · `StaffRules` · `GoldenTruckConfig_Full` · `LogisticsConfig_Full`, Upgrade = `PlayerConfig` + `EconomyConfig` 단계 비용 + `CompanyDefinition.outboundCapacity`(`truckLoad{회사 ID}{단계}` = 색별 상차 트럭 싣는 수), Price = `CompanyDefinition` · `ObjectCatalog_Castle`의 꾸미기 — 모두 `NewGame`이 쓰는 에셋이다. 건물 값 · 센터 레벨은 여기 없고 `Data/Tables/CenterBuilding.csv` · `CenterLevel.csv`가 원본. 메뉴 `APC/Data/밸런스 CSV 자가 점검`.
- **주의**: CSV로 줄을 더하고 빼는 것은 Upgrade 단계만(`truckStage` · `truckLoad` 제외). `truckStage`의 효과 값은 빈칸 — `PlayerConfig.truckSteps`의 `value`는 게임이 안 읽는다. 오브젝트는 SO에서 더한다. `#` 열은 설명이라 고쳐도 다시 쓰인다.

#### FlatMaterialImport
[Editor/FlatMaterialImport.cs](../Scripts/Editor/FlatMaterialImport.cs)

- **역할**: 소품 fbx를 가져올 때 내장 재질을 만들지 않고 폴더의 팔레트 재질 하나를 입힌다 (AssetPostprocessor) — `Prop_1` → `M_Prop`, `Prop_2` → `M_Prop2`, `Prop_old` → `M_Prop_Old`. 재질이 하나여야 GPU 인스턴싱 · SRP Batcher로 묶인다.
- **정점 색**: R 광택 · G 털 · A = AO(`AoBake`). 3ds Max가 딸려 보낸 (0,0,0,0) · 흰색뿐인 정점 색은 지운다(`IsLeftoverColor`) — 마스크로 읽히면 안 된다.

#### ModelRotationFix
[Editor/ModelRotationFix.cs](../Scripts/Editor/ModelRotationFix.cs)

- **역할**: 3ds Max fbx 중 메시가 1개라 축 보정(X −90°)이 **루트**에 붙은 모델을 `ModelImporter.preserveHierarchy = true`로 고친다 → 빈 루트(회전 0) + 자식 메시(270°). 메시 2개 이상 모델은 원래 이 구조.
- **동작**: Project 창 우클릭 `APC > 모델 회전 0으로 (선택한 FBX · 폴더)`(폴더는 안의 fbx 모두) · 메뉴 `APC > Art > Fix Model Rotation`(`Art/Model` 전체). 대상 = 루트 회전 ≠ 0 · Preserve Hierarchy 꺼짐. 목록 + 프리팹 · 씬 · 데이터 에셋이 참조하는 것은 `[사용 중]` 표시 → [모두 고치기] / [사용 중 빼고 고치기] / [취소].
- **주의**: **새로 받은 모델에만** 쓴다 — 이미 쓰는 모델에 쓰면 렌더러가 자식으로 내려가 루트에 건 오버라이드가 풀린다. 경로로 불러오는 빌더(`ModuleFloorEditor`)는 `[사용 중]`에 안 잡힌다. Bake Axis Conversion은 이 경우 안 맞는다(루트 90°로 바뀌고 계속 누움).

#### ObjectIconBaker
[Editor/ObjectIconBaker.cs](../Scripts/Editor/ObjectIconBaker.cs)

- **역할**: 오브젝트 카드 아이콘 굽기. `ObjectCatalog_Castle`의 프리팹마다 `PreviewRenderUtility`로 비스듬히 위에서 찍어 스프라이트(256)로 저장하고 목록 `icon`에 넣는다. 메뉴 둘 — `APC/Objects/Bake Center Icons` = 건물(건물 표에 있는 것, `Art/Icons/Objects/Center/`), `APC/Objects/Bake Icons` = 꾸미기 · 가구(`Art/Icons/Objects/`).
- **주의**: 정적 미리보기가 알파를 남기지 않아 바탕 = 카드 크림색(투명 아님, shortcut). 선반 · 상차 게이트(프리팹에 `Shelf` · `OutboundBay`)는 색마다 모양이 같아 오른쪽 아래에 색 점을 찍는다. 프리팹 모습을 바꾸면 다시 굽는다. 아트 아이콘이 나오면 교체.

#### ApcTestTool
[Editor/ApcTestTool.cs](../Scripts/Editor/ApcTestTool.cs)

- **역할**: 메뉴 `APC/APC_Test Tool` — 팔레트 셰이딩(`PaletteShade`) 버퍼를 굽고 원본과 비교하는 시험 도구. 팔레트 한 장을 쓰는 렌더러마다 면 방향별로 밝기가 다른 팔레트 칸으로 UV를 옮긴 버퍼를 만든다.
- **주의**: **지금은 그대로 돌지 않는다** — 비교 재질 `M_PropUnlit`과 비교 씬이 없고 옛 `ObjectCatalog.asset`을 읽는다. 다시 쓰려면 경로부터 고친다.

#### AndroidBuilds
[Editor/AndroidBuilds.cs](../Scripts/Editor/AndroidBuilds.cs)

- **역할**: `NewGame` 빌드 메뉴(`APC/Build/…`). 게임 씬은 하나뿐이다.
  - `Android — NewGame (APK)` → `Builds/Android/APC_NewGame.apk`.
  - `Android — NewGame GLES3` → `APC_NewGame_GLES.apk` — OpenGL ES 3만으로(그래픽 API 비교). ID + `.gles`라 보통 APK와 같이 설치된다.
  - `Windows — NewGame (세로 창)` → `Builds/Windows/NewGame/NewGame.exe`(540 × 960 창, 발표용).
- **동작**: 메뉴는 바로 끝나고 다음 에디터 틱(`delayCall`)에 빌드한다. 바꾼 플레이어 설정은 빌드 뒤 되돌린다. 콘솔 `[AndroidBuilds]`.
- **주의**: 메뉴를 스크립트 컴파일 도중에 부르면 예약이 사라져 빌드가 안 돈다(콘솔에 줄이 안 나옴) → 끝난 뒤 다시 누른다. 빌드에도 DEBUG · CHEAT가 들어간다(`DebugMenu.releaseBuild`, 출시 전에 끔).

#### PerfCompareBuilds
[Editor/PerfCompareBuilds.cs](../Scripts/Editor/PerfCompareBuilds.cs)

- **역할**: 원본(`f887c089`) 대 리팩터링 사본 기기 성능 비교용 Android APK. 메뉴 `APC/Build/Android — 성능 비교 · 릴리즈` · `… · 개발 (GC · 드로우콜 값)`, 명령줄 `-executeMethod APC.EditorTools.PerfCompareBuilds.BatchRelease` · `BatchDevelopment`.
- **동작**: `NewGame` 씬 하나. 패키지 ID + `.refactor`(개발 빌드는 + `.dev`), 이름 `APC Refactor`(` Dev`) — 원본 앱 · 서로와 따로 설치되고 세이브도 따로. 서명은 디버그 키(키스토어 암호 없이), App Bundle 끔. 끝나면 ID · 이름 · 서명 설정을 되돌린다. 결과 `Builds/Android/Perf/APC_Refactor_{Release|Dev}.apk`, 콘솔 `[PerfCompareBuilds]`.
- **HUD**: 씬에서 꺼져 있는 `PerformanceHUD`를 같은 파일의 `PerfCompareEnableHud`(`IProcessSceneWithReport`)가 이 빌드의 씬 사본에서만 켠다 (`Building` 플래그). 씬 파일 · 다른 빌드는 그대로.
- **연결**: 원본 쪽은 `D:\Git\APC_base`(APC_proto의 `f887c089` git worktree)에 같은 파일을 두고 상수 두 줄만 다름(`.base` · `Base`).
- **주의**: 디버그 키 서명이라 스토어 배포 불가. 원본 앱(같은 기본 ID)과 서명이 달라 덮어 설치되지 않는다.

#### SceneMergeSetup
[Editor/SceneMergeSetup.cs](../Scripts/Editor/SceneMergeSetup.cs)

- **역할**: 메뉴 `APC/Setup/Scene Merge Tool` — 이 컴퓨터의 git에 Unity 씬 병합 도구(UnityYAMLMerge)를 잇는다. 두 사람이 `NewGame.unity`의 서로 다른 곳을 고치면 저절로 합쳐진다.
- **연결**: 어떤 파일에 쓸지는 `.gitattributes`(`*.unity`)가 정하고, 도구 자리는 이 저장소의 git 설정에만 적는다.
- **주의**: **팀원마다 한 번씩 누르고, Unity 버전을 올리면 다시 누른다.** 안 누른 컴퓨터와 GitHub 웹 병합은 글자로 합친다 — 씬이 겹치면 로컬에서 합친다. 같은 값을 서로 다르게 고쳤으면 git이 충돌이라고 알리고 씬에는 들어온 쪽 값이 남는다(충돌 표시 글자는 없다).

#### 그 밖의 메뉴

| 메뉴 | 스크립트 | 하는 일 |
|---|---|---|
| `APC/Test/글자 밀어내기 자가 점검` | [LabelSpreadSelfTest](../Scripts/Editor/LabelSpreadSelfTest.cs) | 용량 글자 밀어내기(`Billboard.Separate`) 점검 |
| `APC/VFX/VFX 풀 자가 점검` | [VfxPoolSelfTest](../Scripts/Editor/VfxPoolSelfTest.cs) | 파티클 풀의 보이기 조건 · 재사용 · 최대 수 |
| `APC/측정/상자 부하 (R9)` | [CargoStressMeasure](../Scripts/Editor/CargoStressMeasure.cs) | Play 중에만. 선반은 정량의 85% · 보관소는 정량까지 채우고 10초 쉬고 10초 측정. 프레임 · 스크립트 · GC · Draw Calls를 콘솔에 |
| `APC/Art/Bake UI Font (Cafe24)` | [UiFontBaker](../Scripts/Editor/UiFontBaker.cs) | 코드 · 씬 · 프리팹 · 데이터에 나오는 글자를 Cafe24 정적 아틀라스에 굽는다 (TechStack 5.6) |
| `APC/Art/Bake Worker Animations` | [BoneSkinBaker](../Scripts/Editor/BoneSkinBaker.cs) | 알바 모델의 동작을 `Data/BoneSkinSet.asset`에 굽고 `GameDatabase`에 연결한다 (약 1초). 모델 · 애니를 바꾸면 다시 |
| `APC/Art/Add Module Floor` | [ModuleFloorEditor](../Scripts/Editor/ModuleFloorEditor.cs) | 모든 모듈 프리팹에 `ModuleFloor`를 붙인다. 바닥은 모듈 프리팹 루트 인스펙터에서 칠한다 (TechStack 5.7) |
| `APC/Lab/Apply ToyLook Mid To All MatCapToon` | [ToyLookApply](../Scripts/Editor/ToyLookApply.cs) | 새로 들어온 `APC/MatCapToon` 재질을 게임 톤(`Art/Materials/Toy`)으로 맞춘다 (GDD 14.1) |
| (인스펙터) | [SizeDrawer](../Scripts/Editor/SizeDrawer.cs) | `CenterSizeConfig`의 `[Size("이름")]` 배율 슬라이더와 안내 · 한 번에 되돌리기 |

#### PuzzleFloorBuilder
[Editor/PuzzleFloorBuilder.cs](../Scripts/Editor/PuzzleFloorBuilder.cs)

- **역할**: 메뉴 `APC/Art/Build Puzzle Floor` — 받은 `Art/Model/Floor/Floor_test.fbx`를 12m 구역 바닥으로 굽는다.
- **동작**: 2m 모델을 8배로 키워 깔고(퍼즐 1개 = 1m 타일 64개) 구역 경계에서 잘라(`Clip`) 자리별 16개를 만든다. 퍼즐 번호는 정점 색에 넣고, 옆면은 구역 가장자리에만 새로 붙인다. 멀리용 판과 퍼즐 번호 텍스처(512²)도 같이 만들고 재질의 퍼즐 크기(`_ToyScale`)를 맞춘다.
- **연결**: 결과를 `FloorChecker`(NewGame)와 `M_Toy_Sponge`(`APC/ToyTone`)가 쓴다.
- **주의**: 모델을 바꾸면 다시 실행. 규칙은 TechStack 5절 '퍼즐 바닥'.

#### ArtDeliveryCheck
[Editor/ArtDeliveryCheck.cs](../Scripts/Editor/ArtDeliveryCheck.cs)

- **역할**: 아트 납품 검사 — 삼각형 수 · 텍스처 원본 크기 · 이름 규칙 · 재질 셰이더. 메뉴 `APC/Art/Check Delivery`.
- **동작**: Project 창에서 고른 폴더 · 파일(없으면 `Art/Model` 전체)을 검사해 파일마다 경고 한 줄(누르면 그 에셋 선택) + 끝에 합계. 시작할 때 규칙 자가 점검.
- **주의**: 보고만 하고 고치지 않는다. 기준 값은 파일 위쪽 상수(`임시`, TechStack 5절).

#### 자가 점검 — FullMapSelfTest · RailSelfTest · SaveColumnsSelfTest · TrainCargoCheck
[Editor/FullMapSelfTest.cs](../Scripts/Editor/FullMapSelfTest.cs) · [Editor/RailSelfTest.cs](../Scripts/Editor/RailSelfTest.cs) · [Editor/SaveColumnsSelfTest.cs](../Scripts/Editor/SaveColumnsSelfTest.cs) · [Editor/TrainCargoCheck.cs](../Scripts/Editor/TrainCargoCheck.cs)

- **역할**: 메뉴 점검 — `APC/Test/전체 맵 자가 점검` · `레일 자가 점검` · `기차 상자 수 점검`, `APC/Server/세이브 컬럼 자가 점검`. 성공은 `통과`, 실패는 줄마다 에러.
  - `FullMapSelfTest` = 구역 나누기 · 분류기 속도 · 승강장 계산.
  - `RailSelfTest` = 레일 고리 길이 · 이어짐 · 못 만드는 모양.
  - `SaveColumnsSelfTest` = 견본 세이브를 컬럼으로 나눴다 서버가 돌려주는 꼴(뒤끝 = 전부 글자, Firestore = long)로 다시 합쳐 같은지.
  - `TrainCargoCheck` (Play, 약 30초) = 레일 바꾸기 10번 · 역 옮기기 5번 · 역 빼기 1번 동안 상자가 사라지거나 늘지 않는지.
- **연결**: `TrainCargoCheck`는 실행 중 씬 서비스를 `DebugServices`로 꺼낸다. 길찾기 점검은 메뉴 없이 `Navigation/NavSelfTest`.

#### SaveMenu
[Editor/SaveMenu.cs](../Scripts/Editor/SaveMenu.cs)

- **역할**: 메뉴 `APC/Save/Delete Save` — 로컬 세이브 지우기. Game 층이 Services를 모르므로 에디터 층에 있다.

#### OfflineRewardPopupBuilder
[Editor/OfflineRewardPopupBuilder.cs](../Scripts/Editor/OfflineRewardPopupBuilder.cs)

- **역할**: HUD Canvas에 `OfflineRewardPopup`을 가로(`Body`) · 세로(`BodyPortrait`) 하이어라키로 만든다. 진행 바는 9슬라이스 `PillBar.png`. 메뉴 `APC/UI/Build Offline Reward Popup`.

#### OutlineValidator · SoftToneApply · AoBake
[Editor/OutlineValidator.cs](../Scripts/Editor/OutlineValidator.cs) · [Editor/SoftToneApply.cs](../Scripts/Editor/SoftToneApply.cs) · [Editor/AoBake.cs](../Scripts/Editor/AoBake.cs)

- **역할**: `OutlineValidator` = 외곽선 재질(`APC/OutlineStencil` · `APC/Toon` · `APC/MatCapToon`) 점검 — 그룹 255(관찰)만 `OutlineOuter` 패스를 켜고, 일반 그룹이 127 이상이거나 16의 배수면 경고. `SoftToneApply` = 메뉴 `APC/Art/Apply SoftTone`, 소품 재질을 `APC/SoftTone`(부드러운 명암, R15 · 옛 `PropToneApply` → `APC/PropTone`)으로 — 부모 · 자식 재질 파일의 `m_Shader` 줄을 직접 바꾼다. `AoBake` = 메시 정점 색 A에 AO(1 = 트임)를 굽는다(`_AoStrength`가 읽음).
- **연결**: `AoBake`는 `FlatMaterialImport`(소품 fbx · `Prop_5` 랜드마크) · `CastleBuilder`(성)가 `CreaseEdges.Bake` 뒤에 부른다.
- **주의**: 부모만 바꾸면 자식 파일이 옛 셰이더로 남아 `WallCutout` 이름 판정이 어긋나므로 둘 다 고친다. 되돌리기 = git. `AoBake`는 메시 하나 안의 가림만 잰다. 정점 색 A는 AO 전용.

#### CastleBuilder · CenterPropBuilder · CenterSiteBaker · MiniMapIconBaker · CastleFlowProbe
[Editor/CastleBuilder.cs](../Scripts/Editor/CastleBuilder.cs) · [Editor/CenterPropBuilder.cs](../Scripts/Editor/CenterPropBuilder.cs) · [Editor/CenterSiteBaker.cs](../Scripts/Editor/CenterSiteBaker.cs) · [Editor/MiniMapIconBaker.cs](../Scripts/Editor/MiniMapIconBaker.cs) · [Editor/CastleFlowProbe.cs](../Scripts/Editor/CastleFlowProbe.cs)

- **역할**: 센터 에디터 도구.
  - `CastleBuilder` = `APC/Art/Build Castle` — 사장실 건물(성) 모델 3단계를 코드로 만든다(`Art/Castle/` · `Landmark_Castle.prefab`).
  - `CenterPropBuilder` = `APC/Art/Build Center Props` — 임시 모형(`Prefabs/Center/`)과 오브젝트 목록 줄. 진짜 모델이 오면 카탈로그의 프리팹만 바꾸고 여기서 그 줄을 지운다.
  - `CenterSiteBaker` = `APC/Setup/Bake Center Site` — `CenterLevel.csv`로 `SiteLayout_Castle`을 맞추고, 열린 `NewGame`에 레벨 1 땅 · 시작 세트를 깐다. 씬 저장은 손으로.
  - `MiniMapIconBaker` = `APC/UI/Bake MiniMap Icons` — 미니맵 건물 그림.
  - `CastleFlowProbe` = `APC/Test/성 물류 측정 (4배속 5분)` · `성 물류 훑어보기 (4배속 1분)` · `성 물류 적은 인원 (…)` — Play 중 [최종 형태]를 만들고 출고 · 밀림을 잰다.
- **기차역 건물** ([Editor/CastleBuilder.Station.cs](../Scripts/Editor/CastleBuilder.Station.cs), 2026-12-28): 메뉴 `APC/Art/Build Station` = 노란 판자집 · 줄무늬 차양 대기소 · 앞 선로가 있는 역 건물 모델을 굽는다. 도형 · 저장은 성과 같이 쓰고 색은 역 팔레트 32칸, 재질은 `M_Toon`의 변형(`APC/Toon`). 프리팹 `Station_Building`이 이미 있으면 메시 · 재질만 바꾼다(지금 쓰는 곳 없음 — `Landmark_Train`은 받은 모델을 쓴다).
- **연결**: 서비스는 `DebugServices.Get<T>()`, 목록은 `Registry<T>`. 상자 수는 `SharedStorage.Stored`.
- **주의**: 표(`CenterLevel.csv` · `CenterMap.Start`)를 고치면 다시 굽고 `APC/Test/전체 맵 자가 점검`.

## 13. 테스트

`Assets/Tests/EditMode` (어셈블리 `APC.Tests`, Rules · Data · Game · UI · Debug 참조, 에디터 전용). Test Runner → EditMode, 또는 배치 모드 `-runTests -testPlatform EditMode`.

| 파일 | 보는 것 |
|---|---|
| `RulesTests` | 순수 계산 — 가격 · 지출 장부 · 가중치 무작위 · 오프라인 공식, 세이브 JSON 왕복 |
| `FixtureTests` | 기준선 파일 — `Fixtures/price_of.csv`(오브젝트 가격 1 ~ 10번째) · `save_final_form.json`(최종 형태 세이브) |
| `SaveMigrationTests` | 세이브 버전 올리기 (`save_v2.json` 그대로 · 개발판 12 → 2 · 옛 버전은 너무 옛것) |
| `CargoMaterialTests` | 상자 모델 재질이 GPU 인스턴싱을 켰는지 |
| `NumberTextTests` | 문자열 없는 숫자 글자가 `ToString("N0")`와 같은지 |
| `TickerTests` | `Ticker` 드나들기 · 순서 · 예외 |
| `BoneSkinTests` | 구운 애니가 지금 모델과 맞는가, 구운 자세가 Animator 자세와 같은가(2mm 안) |
| `NavLanesTests` | 흩어져 걷기 — 가운데는 벌어지고 양 끝은 그대로, 벽은 안 뚫음 |
| `CutoutCapTests` | 컷아웃으로 잘린 면 채우기 |
| `RailStationTests` | 정차 지점의 보이는 발판 = 싣고 내리는 자리 |
| `SharedStorageTests` | 꺼져 있는 보관소의 수량을 읽어도 에러가 없는지 |
| `FlowFieldTests` | `FlowField` 길이가 A*와 같음 · 막힌 섬 · 닫힌 방, `NavCrowd.SetFlow`가 자기 자리에 정확히 섬 · 벽 뒤면 `Strayed` |
| `CenterConfigTests` | 센터 표(`CenterBuilding` · `CenterLevel`) — 오류 0, 열리는 차례, 시작 돈으로 첫 선반까지. 건물마다 크기 배율 · 모델이 있는지 |
| `CenterLayoutTests` | 가득 찬 배치표(`CenterLayout.csv`) — 겹침 · 땅 밖 · 범위 · 기찻길 |
| `CenterMoveTests` | 땅을 넓힐 때 옮길 자리(`CenterMove`) — 무작위 배치 150개, 겹침 · 땅 밖 · 범위 밖 0 |
| `FinalFormTests` | **Explicit** (Category `FinalForm`) — `NewGame`을 Play로 열어 구간 7 · 9 · 12 · 13 · 14로 건너뛰고 센터 레벨 · 돈 · 배치 규칙 · 알바 자리 · 에러 0, 14는 배치표와 개수까지. 세이브를 안 건드린다 |
| `SceneSmokeTests` | **Explicit** (Category `SceneSmoke`) — `NewGame`을 10초 Play, 에러 · 예외 로그 0. 세이브를 안 건드린다 |

- Explicit 테스트는 Play를 돌리므로 따로 고른 때만 돈다.
- 에러는 `ErrorCapture`가 `[InitializeOnLoadMethod]` 훅으로 `SessionState`에 모은다 — Play 진입 때 도메인이 다시 읽혀도 남게.
- Play가 필요한 점검은 메뉴 자가 점검([12장](#12-apceditor--에디터-도구))에 있다.

---

## 14. 자주 하는 작업

### 14.1 새 운반 존 만들기

예: `ShelfZone` · `StorageZone`(받기 + 주기), `TruckLoadZone`(받기만), `TruckPickupZone`(주기만).

1. `CargoZone`을 상속한다.
2. 받는 존이면 `CanReceive` + `Receive`, 주는 존이면 `TryGive`를 구현한다.
3. **`CargoOrigin` 규칙을 지킨다**: 받을 때 Origin을 확인하고, 내보낼 때 Origin을 바꾼다 ([3.2](#32-상자가-흘러가는-길)).
4. 프리팹에 놓고 `size`와 바닥 `Renderer`를 연결한다. 다른 존과 겹치지 않게 한다.

```csharp
public sealed class ExampleDropZone : CargoZone
{
    [Inject] Registry<SharedStorage> storages;   // 필요한 것은 주입으로
    protected override bool CanReceive(Cargo cargo, Interactor who) => cargo.Origin == CargoOrigin.Shelf;
    protected override void Receive(Cargo cargo, Interactor who) => cargo.Release();
}
```

`InteractionZone`이 이미 `Registry<InteractionZone>`에 등록하므로 존 목록은 따로 만들지 않는다.

### 14.2 새 게이지 존 만들기

1. `GaugeZone`을 상속하고 `OnCompleted`를 구현한다.
2. 게이지 시간은 `Start`에서 설정 값으로 `Duration = ...`.
3. 나갔다 들어오면 다시 해야 하는 존이면 `OnExit`에서 `ResetGauge`.
4. 바닥 원형 게이지가 필요하면 `GaugeRingView`를 붙인다.

`RailDrawZone` · `PurchasePad`가 따라 하기 좋은 예다. 화면을 여는 존은 UI를 직접 부르지 않고 포트(`IRailDrawing`)로 연다.

### 14.3 새 오브젝트(건물) 추가

1. 프리팹을 만든다. 작업 자리는 `InteractionZone` 계열, 밟히지 않을 곳은 충돌체.
2. `ObjectCatalog_Castle`에 줄을 더한다 — `id` · 이름 · 설명 · 프리팹 · 몸체 크기(`body`) · 벽 붙음(`mount`) · 막는 방식(`walk`).
3. 상점에 나오고 레벨에 묶이려면 `Data/Tables/CenterBuilding.csv`에도 줄을 더한다 — 값 · 열리는 센터 레벨 · 주요 건물 · 최대 개수.
4. 그림 둘을 굽는다 — 카드 `APC/Objects/Bake Center Icons`, 미니맵 `MiniMap.Icons`에 한 줄 + `APC/UI/Bake MiniMap Icons`.
5. `CenterConfigTests`를 돌린다 — 그림 · 묶음 · 여는 차례가 빠지면 여기서 걸린다.

오브젝트 안의 스크립트는 **씬 오브젝트를 직접 참조하지 않는다** — 씬 서비스는 `[Inject]`로 받고, 같은 종류 목록이 필요하면 `Registry<T>`에 등록한다 ([2.3](#23-받는-법) · [2.4](#24-목록과-틱--정적-all--update-대신)). 오브젝트는 실행 중 `Spawn.Instantiate`로 생기므로 Awake부터 주입값을 쓸 수 있다.

### 14.4 새 설정값 추가

- **기존 테이블에 추가**: 해당 config에 `[SerializeField, Tooltip("...")]` 필드 + 읽기 전용 프로퍼티. 기존 에셋에는 기본값이 들어간다.
- **새 테이블 추가**: ScriptableObject 작성 → `GameDatabase`에 필드 · 프로퍼티 · `Validate` 항목 추가 → 에셋을 `Assets/Data`에 만들어 `GameDatabase`에 연결.
- **DB는 하나다**: `NewGame`이 쓰는 것은 `Data/Castle/GameDatabase_Castle.asset`. 빠진 테이블이 있으면 `GameManager.Validate`가 실패해 GameManager가 꺼진다.

### 14.5 새 씬 서비스 추가

1. 씬에 하나뿐인 `MonoBehaviour`를 만든다 (정적 `Instance` 없이).
2. `App/GameLifetimeScope.Configure`에 `Scene<새서비스>(builder);` 한 줄.
3. 받는 쪽은 `[Inject] 새서비스 새서비스;` — 그 씬에 없으면 null이므로 null일 때 동작을 정한다.
4. 아래 층(Game)이 위 층(UI) 것을 불러야 하면 Game에 인터페이스를 두고 `builder.Register<IPort>(r => r.Resolve<UI구현>, Lifetime.Scoped)` ([2.5](#25-포트--아래-층이-위-층을-부를-때)).

씬 오브젝트가 아닌 상태 객체(목록 · 캐시)는 `builder.Register<T>(Lifetime.Scoped)` — 씬이 닫히면 같이 사라져 정적 비우기가 필요 없다.

### 14.6 손으로 확인

- Play 후 F1 → 디버그 메뉴로 배속 · 하루 넘기기, [CHEAT]로 돈 · 센터 레벨 · 구간 건너뛰기 · [최종 형태].
- 한 사이클: 하차 트럭에서 꺼내기 → 하차 보관소에 내려놓기 → 분류기에 넣기 → 나온 상자를 선반에 → 선반에서 집어 상차 트럭에 → 트럭 출발 · 바닥 돈 줍기.
- 테스트 중 세이브를 막으려면 Play를 시작한 **뒤** `GameSave.DebugBlockSave = true` (MCP · 측정 도구, Play 시작 때 false로 돌아간다).

---

## 항목 양식

새 스크립트를 추가하면 해당 층 · 폴더 절에 아래 형식으로 적는다. 해당 없는 줄은 뺀다. 변경 이력(날짜 · 작업 번호)은 적지 않는다.

```markdown
#### 클래스이름
[폴더/파일.cs](../Scripts/폴더/파일.cs)

- **역할**: 한 문장. 무엇을 책임지는가.
- **동작**: 주요 메서드 · 흐름. 다른 사람이 코드를 열기 전에 알아야 할 것.
- **연결**: 무엇을 주입받고, 누가 이것을 쓰는가. 어디에 등록되는가.
- **주의**: 실수하기 쉬운 점, 지켜야 할 규칙, 아직 임시인 부분.
```

새 폴더를 만들면 [1장](#1-한눈에-보기) 표와 asmref(어느 어셈블리에 들지)를 같이 고치고, 흐름이 바뀌면 [3장](#3-주요-흐름)도 고친다.

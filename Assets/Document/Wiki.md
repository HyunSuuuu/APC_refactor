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
6. [참조 없는 모듈 — Navigation · Vfx · ClawMachine](#6-참조-없는-모듈--navigation--vfx--clawmachine)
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
| `APC.Rules` | `Rules` | 없음 (`noEngineReferences`) | Unity 없는 계산(가격 · 레벨 표 · 오프라인 공식) + Services 포트 인터페이스 |
| `APC.Data` | `Data` | CSVSystem · DOTween | 밸런스 ScriptableObject, 세이브 DTO · 마이그레이션. 진입점 `GameDatabase` |
| `APC.Navigation` | `Navigation` | 없음 | 방 단위 2층 A* 길찾기 코어 |
| `APC.Vfx` | `Vfx` | VContainer | 한 번 터지는 파티클 풀 |
| `ithappy.ClawMachine` | `ClawMachine` | UGUI | 외부 에셋 인형 뽑기 기계 (손대지 않음) |
| `APC.Game` | `Core`(asmdef) + asmref 폴더 15개 | Rules · Data · Navigation · Vfx | 게임 상태 · 월드 오브젝트 · 알바 · 물류 · 부지 · 기차 · 월드 표시 |
| `APC.Services` | `Server`(asmdef) + asmref `Ads` | Rules · Data | 서버(뒤끝 · Firebase) · 지표 · 광고. 게임 코드를 모르고 Rules 포트를 구현 |
| `APC.UI` | `UI` | Game · Rules · Data · Navigation | HUD · 팝업 · 배치 화면(오브젝트 · 벨트 · 레일) |
| `APC.Debug` | `Debugging` | Game · UI | 디버그 메뉴 · 성능 패널 · 최종 형태 |
| `APC.App` | `App` | 전부 | 컨테이너(`LifetimeScope`)만 — 모든 층을 아는 유일한 곳 |
| `APC.Editor` | `Editor` | 전부 (에디터 전용) | 씬 · 프리팹 · 데이터 생성 메뉴, 자가 점검 |

`APC.Game`은 asmdef 하나(`Core/APC.Game.asmdef`)에 폴더마다 asmref를 붙여 묶었다. 네임스페이스는 폴더 이름(`APC.<폴더>`)이고, 에디터만 `APC.EditorTools`.

**아래 층이 위 층을 불러야 할 때** — 직접 부르지 않고 아래 층에 인터페이스(포트)나 상태 객체를 두고 위 층이 구현 · 구독한다 ([2.5](#25-포트--아래-층이-위-층을-부를-때)).

### 1.2 APC.Game 폴더

| 폴더 | 하는 일 |
|---|---|
| `Core` | 게임 상태(`GameManager` · `Wallet` · `LevelProgress` · `PlayerUpgrades`) · 세이브(`GameSave`) · 주입 도구(`Registry` · `Ticker` · `Spawn`) |
| `Economy` | 파트 타이머 · 하루 정산 · 사무실 저금통 |
| `Contracts` | 회사 입고 시작 · 컴퓨터 존 |
| `Orders` | 출고 주문 · 주문 큐 |
| `Offline` | 오프라인 수익 (종료 상태 저장 · 복귀 정산) |
| `Controls` | 터치 · 마우스 입력, 조이스틱, 알바 끌기 |
| `Cameras` | 쿼터뷰 카메라 (추적 · 자유 · 배치 화면) |
| `Characters` | 플레이어 이동 · 애니메이션 |
| `Interaction` | 바닥 존 상호작용의 틀 (운반 존 · 게이지 존 · 작업 슬롯 · 구매 발판) |
| `Logistics` | 화물 · 운반 스택 · 트럭 · 보관소 · 선반 · 벨트 · 창고 |
| `Staff` | 알바 (상태 머신 · 길찾기 · 휴게실 · 지게차 · 명단) |
| `Site` | 부지 격자 · 모듈 해금 · 장 확장 · 벽 · 놓인 오브젝트, 전체 맵 · 캡슐 맵 · 발표 시안 |
| `Rail` | 전체 맵 기차 (레일 · 역 · 역원 · 기차) |
| `Visuals` | 툰 · 외곽선 · 그림자 · 월드 글자 · 돈 날리기 연출 |

### 1.3 씬

| 씬 | 스코프 | 내용 |
|---|---|---|
| `Scenes/Game.unity` | `GameLifetimeScope` | 본 게임. 세이브 · 부재중 정산 있음 |
| `Scenes/NewGame.unity` | `FullMapLifetimeScope` | 새 물류센터 (N1: 센터 4레벨 땅 3 · 5 · 7 · 10칸 · 하차 서 / 상차 동 · 정차 지점 기차 · 대포로 알바 등장 · 땅 위 사장실 방). `GameDatabase_Castle` · `FullMapConfig_Castle`, 레벨 1은 `CenterSiteBaker`로 구워 둠. 세이브 없음 |
| `Scenes/NewGame_Teams.unity` | `TeamShowLifetimeScope` | 옛 전체 맵(북 하차 · 남 상차) + 조별 출동 시안 |
| `Lab/ToyLook/ToyLook_Test.unity` | `CapsuleLifetimeScope` | 캡슐토이 2층 맵 시안 |
| `Scenes/TycoonTest.unity` | `GameLifetimeScope` | 15 × 15 부지 시험 |
| `Scenes/Worker.unity` | 없음 | 알바 모델 모아 보기 — 14종이 서성거린다 (`WorkerShowcase`) |

`Game.unity`의 주요 오브젝트:

| 오브젝트 | 붙은 스크립트 |
|---|---|
| `GameLifetimeScope` (맨 위) | GameLifetimeScope — 씬 컨테이너 |
| `GameManager` | GameManager · GameSave |
| `DebugMenu` | DebugMenu |
| `Main Camera` | CameraRig |
| `Player` | PlayerMover · PlayerSetup · Interactor · CarryStack · CarryMaxIndicator · CashCollector |
| `CargoPool` | CargoPool |
| `HUD Canvas` | UiBootstrap + HUD · 팝업 · 배치 화면 (꺼진 채 저장 → UiBootstrap이 켬) |
| `HudTop` (`NewGame`만) | 늘 떠 있는 HUD: 조이스틱 · 재화 2칸 · 날짜 · 메뉴 · 미니맵. 기준 1080 × 1920, 정렬 −1(창보다 뒤). 안 쓰는 레벨 · 카메라 · 설정 버튼 · 지게차 패널은 꺼진 `Unused` 아래 — `HUD Canvas`에 두면 UiBootstrap이 켠다 |
| `Site` | SiteGrid · SiteExpansion · StartSequence + 시작 모듈 프리팹 인스턴스, 아래 `Logistics`(Warehouse · ContractService · OrderService · PartService · StaffService) |

---

## 2. 주입 — 서로 찾는 법

스크립트끼리는 정적 `Instance`나 `FindObjectOfType`로 찾지 않는다. **VContainer 컨테이너가 등록된 것을 `[Inject]` 필드에 넣어 준다.** 규칙 전문은 [TechStack 5.2b](TechStack.md#52b-의존성-주입-vcontainer-2026-12-18-r2-1).

### 2.1 컨테이너 2층

```mermaid
graph TD
  Root["ProjectLifetimeScope (루트, DontDestroyOnLoad)<br/>GameDatabase · ISaveStore · IServerClock · IMetrics · IAds · ErrorReporter"]
  Game["GameLifetimeScope (씬마다)<br/>상태 서비스 · 씬 서비스 · 목록 · 틱"]
  Full["FullMapLifetimeScope<br/>+ FullMap · RailTrack · TrainService · RailNetwork · CannonShow"]
  Team["TeamShowLifetimeScope<br/>+ TeamShow"]
  Cap["CapsuleLifetimeScope<br/>+ CapsuleMap"]
  Root --> Game
  Game -.물려받음.-> Full
  Full -.물려받음.-> Team
  Game -.물려받음.-> Cap
```

- **루트** `ProjectLifetimeScope` — 프리팹 `Prefabs/ProjectLifetimeScope.prefab`을 `Settings/VContainerSettings.asset`(Preloaded Assets)이 띄운다. 씬과 무관한 것: 기본 `GameDatabase`, 서버(`ServerService` → `ISaveStore` · `IServerClock`), 지표(`Metrics` → `IMetrics`), 광고(`AdService` → `IAds`), `ErrorReporter`.
- **씬** `GameLifetimeScope` — 각 씬 맨 위 오브젝트. 부모는 자동으로 루트. 씬이 닫히면 등록한 것도 Dispose된다. 실행 순서 −5000이라 다른 스크립트의 Awake보다 먼저 만들어진다.
- **프로토타입 씬** — `GameLifetimeScope`를 물려받아 `ConfigurePrototypes`만 바꾼다 ([2.6](#26-프로토타입-씬)).

### 2.2 무엇이 등록되는가

| 종류 | 등록 | 예 |
|---|---|---|
| 씬 설정 | 씬 `GameManager.Database`가 있으면 루트 기본값을 덮음 | `NewGame` = `GameDatabase_Castle`, `NewGame_Teams` = `GameDatabase_Full`, 캡슐 · 타이쿤도 자기 DB |
| 상태 서비스 | 컨테이너가 `new`, Scoped | `Wallet` · `LevelProgress` · `PlayerUpgrades` · `ObjectInventory` |
| 씬 서비스 | `Scene<T>` — 이 씬에서 찾아 등록, **없으면 null** | `GameManager` · `GameSave` · `SiteGrid` · `CargoPool` · `Warehouse` · `OrderService` · `StaffService` · `PartService` · `CameraRig` · `ObjectPlacer` · `ContractPopup` … |
| 씬 상태 객체 | 일반 클래스, Scoped | `Toasts` · `TutorialProgress` · `StaffTaps` · `BrokenStorages` · `RestTrashCarry` · `LabelSpread` · `Areas` · `IPlacementSpace` · `StaffThinkBudget` · `CarriedIndex` |
| 켜진 기능 목록 | `Registry<T>` 열린 제네릭 | `Registry<Shelf>` · `Registry<StaffWorker>` · `Registry<InteractionZone>` … |
| 엔트리 포인트 | 매 프레임 도는 것 | `Ticker` · `Billboards` · `VfxPool` · `CargoRenderer` |
| 포트 구현 | 위 층 구현을 아래 층 인터페이스로 | `IObjectPlacing` = `ObjectPlacer`, `IDeskScreen` = `ContractPopup`, `IRailDrawing` = `RailPlacer` |
| 프로토타입 | `Prototypes.RegisterNone` = 모두 null | `FullMap` · `CapsuleMap` · `CannonShow` · `TeamShow` · `RailTrack` · `TrainService` · `RailNetwork` · `IRailDrawing` |

- 씬 서비스는 `RegisterInstance`가 아닌 함수 등록(`Register<T>(_ => found)`) — 서로 `[Inject]`로 가리켜도 순환 검사에 안 걸린다.
- **null 등록**은 "이 씬엔 없다"는 뜻이다. VContainer엔 선택 주입이 없어서, 받는 쪽은 null이면 그 기능 없이 동작한다 (`fullMap != null`이면 전체 맵 규칙).
- 오프라인 수익 `OfflineRewardService`는 세이브가 있는 씬에서만 만들고, 아니면 null.

### 2.3 받는 법

```csharp
public sealed class StorageZone : CargoZone
{
    [Inject] GameDatabase database;      // 이름 = 타입 이름 소문자 시작
    [Inject] Registry<Shelf> shelves;    // 켜진 선반 목록
    [Inject] FullMap fullMap;            // 프로토타입: Game 씬에선 null
}
```

| 언제 만들어지나 | 주입 시점 | 쓰는 법 |
|---|---|---|
| 씬에 놓인 오브젝트 | 컨테이너 빌드 콜백이 씬 전체에 한 번 (Awake 전) | 그냥 `[Inject]` — Awake부터 쓸 수 있다 |
| 프리팹 생성 | `Spawn.Instantiate(prefab, …)` — 원본을 잠깐 끄고 복제 → 주입 → 켬 (Awake 전) | `Object.Instantiate` 대신 이것 |
| 코드로 만든 오브젝트 | `new GameObject` + `AddComponent` 뒤 `Spawn.Inject(go)` (Awake 뒤) | 주입값은 Start부터 |
| 일반 클래스 | 주입 안 됨 | 만드는 쪽이 생성자 인자로 넘김 (`ShowWalker(body, grid, track, trains)`) |
| 정적 함수 | 주입 안 됨 | 서비스 · 목록을 인자로 받음 (`PartService.OutboundOpen(parts)`, `HasSortTable(sharedStorages)`) |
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
| Game → UI (튜토리얼) | `Core.TutorialProgress` (끝낸 안내 · 안내 중 · 건너뛰기) | `UI.TutorialGuide`가 `BindGuide` · `BindSkip` |
| Game → UI (알바 탭) | `Staff.StaffTaps` 이벤트 | `UI.StaffInfoSheet` |
| Game → UI (컴퓨터) | `Contracts.IDeskScreen` | `UI.ContractPopup` |
| Game → UI (오브젝트 놓기) | `Site.IObjectPlacing` (`PlaceAt` · `MoveTo`) | `UI.ObjectPlacer` |
| Game → UI (레일 그리기) | `Rail.IRailDrawing` | `UI.RailPlacer` (전체 맵만) |

월드에 뜨는 표시(`Billboard` · `LabelSpread` · `FloatingNotice` · `CashFlyEffect` · `StorageGauge` · `UIShape`)는 게임 층이 쓰므로 UI가 아닌 `Visuals`에 있다.

### 2.6 프로토타입 씬

원본 프로젝트의 시안(전체 맵 · 발표 시안 · 캡슐 맵)은 `X.Instance == null`로 Game 씬과 갈랐다. 여기서는 **씬 스코프가 무엇을 등록하는가**로 가른다.

| 기능 | Game | NewGame | NewGame_Teams | ToyLook_Test |
|---|---|---|---|---|
| `FullMap` · `CannonShow` · `RailTrack` · `TrainService` · `RailNetwork` · `IRailDrawing` | null | 씬 것 | 씬 것 | null |
| `CastleWorks` · `CenterArranger` · `StaffZones` (R15) | null | 함수 등록 | null | null |
| `TeamShow` | null | null | 씬 것 | null |
| `CapsuleMap` | null | null | null | 씬 것 |
| 세이브 · 부재중 정산 | 있음 | 없음 (`Saves => false`) | 없음 | 있음 |
| 미니맵 | 없음 | 빌드 콜백이 만듦 | 만듦 | 없음 |

새 프로토타입 기능을 넣으면 `App/Prototypes.cs`(null 자리)와 그 씬 스코프(진짜) 두 곳에 적는다. 성 맵 서비스는 `Prototypes.RegisterNoCastle`(`RegisterNoRail`이 부름)이 null 자리다. 씬 컴포넌트가 아닌 일반 서비스는 `Register(r => new X(…))` 함수 등록으로 넣어 VContainer 순환 검사를 피한다.

### 2.7 남은 정적

| 정적 | 왜 |
|---|---|
| `Spawn.Resolver` | 정적 함수(`BeltJunction.Create` 등)에서도 주입하며 만들려고. 스코프가 `Bind` · `Unbind` |
| `DebugServices` | 디버그 · 에디터 · MCP 전용 창구 |
| `GameLog` · `NumberText` 버퍼 · 순수 계산 | 상태 없음 (또는 메인 스레드 전용 버퍼) |
| `OutlinePasses.GameZoomedOut` 등 | 렌더 콜백은 주입을 못 받아 서비스가 값을 밀어 넣는다 |

정적 필드는 `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] ResetStatics`로 Play마다 비운다 (Domain Reload를 꺼도 이전 값이 안 남게).

---

## 3. 주요 흐름

Game 씬 기준. 규칙 · 수치는 GDD, 여기는 **어느 클래스가 어떤 순서로** 움직이는지만 적는다.

### 3.0 씬이 켜지는 순서

```
ProjectLifetimeScope (앱 시작 때 한 번) — 서버가 로컬 세이브를 동기로 읽음
   ▼  씬 로드
GameLifetimeScope.Awake (−5000)
   ├ Configure: 프로토타입 자리(Game = null) → 씬 DB → 상태 서비스 → 목록 · 틱 → 씬 서비스(Scene<T>)
   └ 빌드 콜백: Spawn.Bind → ToastQueue · StaffInfoSheet 연결 → 씬 루트 전부 InjectGameObject
   ▼
GameManager.Awake (−1000) — 설정 검사, 실패하면 스스로 끔
   ▼  다른 Awake · OnEnable (Registry 등록, Ticker 시작)
   │    TutorialGuide.Awake: 튜토리얼을 돌릴 거면 StartSequence.HoldForTutorial — 첫 전화를 끊을 때까지 파트 시계 · 하차 트럭 멈춤
   ▼  Start
GameSave — 세이브가 있으면 불러오기(경제 → 구조 → 놓인 오브젝트), 있으면 튜토리얼은 시작하지 않음
ContractService (한 프레임 뒤) — 레벨이 된 색(회사)을 입고 시작 → OrderService · PartService가 구독
   ▼
전체 맵(NewGame)만: FullMapStart — 튜토리얼 건너뛰기 · 시작 세트 놓기 (IObjectPlacing.PlaceAt)
   └ 새 물류센터는 그 위에 StartScreen — [게임 시작] → 로딩이 끝날 때까지 HUD를 덮고 조작을 막는다 (시간은 흐름)
```

- `StartSequence`(빈 땅에서 건물 세우기, 옛 GDD 9.6)는 Game 씬에 없다. 정적 값 `TrucksOpen` · `OfficeBuilt`만 남아 튜토리얼이 트럭을 묶는 데 쓴다.
- `ContractService`는 이름만 옛것이다(계약 시스템은 삭제). 하는 일 = 레벨 ≥ `unlockLevel`인 색을 켜는 것.

### 3.1 한 프레임의 상호작용

```
Interactor.OnUpdate (Ticker — 플레이어 · 알바마다)
 ├ 위치 변화로 "멈춤 시간(stillTime)" 계산 (0.05 m/s 이하 = 멈춤)
 ├ InteractionZone.FindAt(Registry<InteractionZone>, 내 위치) → 존이 바뀌면 이전 존 Exit, 새 존 Enter
 └ 조건을 만족하면 zone.Tick(this, deltaTime)
      · 운반 존(CargoZone)  : 0.5초(interactionDelay) 이상 멈춰 있어야 함
      · 게이지 존(GaugeZone): 멈춰 있기만 하면 됨 (게이지가 대기 역할) — 사장실 오브젝트 · 저금통 · 수리
      · 알바(`RestrictToTarget`): `Target` 존이 아니면 아무것도 하지 않는다
CargoZone.Tick → 간격마다 1개
 ├ 스택에서 받을 수 있는 화물이 있으면 → 내려놓기 (CanReceive → Receive)
 └ 없고 스택에 자리가 있으면          → 집기 (TryGive → CarryStack.TryAdd)
GaugeZone.Tick → 진행도 += deltaTime / duration → 1이 되면 OnCompleted
```

존은 물리 충돌체가 아니라 **바닥 사각형 판정**이다 (`InteractionZone.Contains`, 루트 기준 XZ). 존끼리 겹치지 않게 놓는다 — 오브젝트 놓기 판정(`ObjectRules`)이 작업 자리 겹침을 막는다.

### 3.2 상자가 흘러가는 길

상자는 `CargoOrigin`(마지막으로 꺼낸 곳)으로 갈 수 있는 곳이 정해진다. 트럭 상자를 선반에 바로 넣지 못하게 하는 장치다. 하차 상자의 색은 **트럭에서 꺼낼 때** 정해진다(`SharedStorage.PickInboundItem`, GDD 6.2) — 분류 전에는 흰 상자로 보인다(`Cargo.Unsorted`).

```
하차 트럭 ──꺼냄──▶ 하차 팔레트 ──집음(Unscanned)──┬──▶ 선반 ──꺼냄(Shelf)──▶ 상차 트럭
 (Truck)                                    │      ▲
                                            │      └─ 색 라인 (Storage) ◀── 분류 작업대 (분류)
                                            ├──▶ 분류 작업대 보관함 ───────┘
                                            └──▶ 상차 트럭 (플레이어만, 분류 건너뜀)
```

| 단계 | 존 → 데이터 | Origin | 받는 조건 |
|---|---|---|---|
| 트럭에서 꺼냄 | `TruckPickupZone` → `InboundTruck.TakeCargo` | → `Truck` | — (마지막으로 꺼낸 시각을 남김 → 60초 뒤 출발) |
| 하차 팔레트에 둠 | `StorageZone`(Kind `Pallet`) → `SharedStorage.Store` | 유지 | Origin = `Truck`, 빈자리(넘침 한도까지) |
| 하차 팔레트에서 집음 | 같은 존 | → `Unscanned` | 내려놓을 것이 없을 때 |
| 분류 작업대 보관함에 둠 | `StorageZone`(Kind `Scan`) | 유지 | Origin = `Unscanned` |
| 분류 | 작업대 앞에 서 있기 → `SharedStorage` 분류 1회(1초) | 색 라인으로 | 그 색 라인에 빈자리 |
| 색 라인에서 집음 | `StorageZone`(Kind `Sorted`) | → `Storage` | 그 색 선반에 빈자리(− 이미 들고 가는 수) |
| 선반에 넣음 | `ShelfZone` → `Shelf.Store` | → `Shelf` | 같은 색 + Origin = `Storage`, 또는 `Unscanned`(플레이어 · 분류 작업대가 없을 때 알바) |
| 선반에서 꺼냄 | 같은 존 → `Shelf.TakeOne` | 유지 | 그 색 **수요**(`OrderService.GetDemand` = 정차 트럭 남은 수 − 이미 들고 있는 수) |
| 트럭에 실음 | `TruckLoadZone` → `OutboundTruck.Receive` | 풀로 반환 | 정차한 트럭 주문에 그 색이 남음 + Origin = `Shelf` 또는 `Unscanned`(플레이어만) |

- 분류 작업대는 Game에서 해금 Lv.99라 지금은 `Unscanned` → 선반 · 트럭 길만 쓴다 (GDD 17 #1).
- 꽉 찬 팔레트 · 선반은 `SharedStorage` · `Shelf`가 넘침 → 터짐 → 고장을 돌리고, 고친 동안(`StorageRepair`, 고장 동안만 Ticker) 받지 않는다 (GDD 7.6).
- 상자는 데이터(`CargoInfo`)로 더미에 있고 `CargoRenderer`가 그린다. 들고 있는 · 날아가는 상자만 `Cargo` GameObject (`CargoPool`).

### 3.3 하루 · 파트 · 영수증

```
PartService — 하루 = 3파트 × partLengthSeconds(180초)
   │  파트가 바뀔 때 OnShift → StaffService: 근무 파트가 아닌 알바 퇴근 · 근무 파트 알바 출근, 교대 배너
   │  튜토리얼 동안엔 하차 파트(1) → 상차 파트(2)만 (InboundOpen · OutboundOpen이 트럭을 막음)
   ▼  마지막 파트가 끝나면
BuildReceipt — 공과금(3일마다, 밀린 금액 + 이자 먼저) → 일급(고용 순서, 못 받으면 밀림) → SettlementResult
   ▼  settlementReady → SettlementPopup(영수증, 시간 멈춤) → [확인]
Settle — 밀린 일급 · 미납 횟수 갱신, 3번 미납이면 파산(알바 0명), Wallet.SettleDay
   ▼
다음 날 1파트 · GameSave 저장 (파트가 바뀔 때마다)
```

- 돈은 들어오는 즉시 지갑(`Wallet.Cash`)으로 간다 — 상차 수입 · 금덩이. 누적 번 돈(`LevelProgress.TotalXp`)은 이 둘만 센다 (GDD 8.1).
- 출근할 때 일급이 밀린 알바는 확률 · 일수로 도망 (`StaffDuty.UnpaidDays`, GDD 10.6).

### 3.4 하차 트럭 한 대

`InboundQueue`가 도착 · 대수를, `InboundBay`(하차장 오브젝트 안)가 주차 · 출발을 맡는다 (GDD 7.1).

1. `InboundQueue`: 튜토리얼이 트럭을 풀고(`StartSequence.TrucksOpen`) 선반이 하나라도 있으면 시작. 대수 = **산 하차 트럭**(`PlayerUpgrades.UnloadTrucks`)을 하차장마다 고르게(1곳 최대 `inboundTrucksPerDock` 2). 새로 산 트럭은 바로 온다.
2. 도착한 트럭은 그 하차장이 비어 있고 `PartService.InboundOpen`이면 바로 넘기고, 아니면 칸 앞 도로에 줄 선다(칸마다 최대 `inboundQueueSize` 3).
3. `InboundBay`: 트럭을 자식으로 옮겨 `spawnPoint`에서 크기 0 → 1 팝 → `parkPoint`까지 후진 → `DockedTruck` 설정 → `TruckPickupZone`이 꺼낼 수 있음.
4. 상자 수 = 트럭 단계(`normalTruckCapacity` 30 · 32 · 36 · 40). 꺼낼 때마다 색을 뽑는다 (3.2).
5. 다 빠지거나 마지막으로 꺼낸 지 `inboundIdleSeconds`(60초)가 지나면 앞으로 나가 사라짐 → 남은 상자는 버림 → `InboundQueue.Returned` → 단계별 `inboundReturnSeconds`(50 · 40 · 30 · 20초) 뒤 다시 1.
6. 황금 트럭(`GoldenTruckConfig`, 확률)은 금을 쏟고 정해진 시간 뒤 떠난다 — 지나가기만 해도 흡수.

**새 물류센터(N2-1)**: 1의 조건이 다르다 — 첫 하차 알바를 놓은 뒤 시작(`InboundQueue.Ready`), 대수를 안 사고 하차 게이트마다 1대, 첫 트럭은 황금이 아니다. 하차 팔레트는 60까지만 받고(`SharedStorage.Limit`) 90%부터 휘청이기만 한다. 색은 상차 게이트가 놓인 색 중에서 뽑는다(`PickInboundItem`).

트럭은 풀(`TruckPool`)에서 꺼내고 돌려준다. 도로 · 경로 없이 칸 방향만 써서 하차장이 벽 어디에 붙든 혼자 동작한다.

### 3.5 상차 트럭 한 대

`OutboundBay`(상차장 오브젝트 안)가 트럭을, `OrderService`가 주문 · 수요를 맡는다 (GDD 7.5).

```
OutboundBay — 산 상차 트럭(PlayerUpgrades.LoadTrucks)을 상차장마다 고르게 나눠 들고, 트럭마다 돌아올 시각을 따로 돈다
   │  칸이 비고 OutboundOpen이고 돌아온 트럭이 있으면 → OrderService.CreateForTruck(이 칸 색)
   │     주문 = 1색 × 그 색 · 트럭 단계 싣는 수 (Upgrade.csv truckLoad*)
   ▼  트럭이 칸 바깥에 나타나 후진 주차 (outboundReverseDuration)
MarkDocked ─ 상태 Docked → 이때부터 수요(GetDemand)에 잡힌다
   │  플레이어 · 상차 알바: 선반에서 수요만큼 집음 → TruckLoadZone → Order.TryLoad (1개 = outboundLoadSeconds)
   ▼  다 실으면 (IsFulfilled)
Complete ─ 상태 Departed → 수입(실은 수 × 그 색 단가) 지갑으로 + HUD로 지폐 연출 → 트럭이 나가 사라짐
   ▼  그 트럭은 색 · 단계별 outboundReturnSeconds 뒤 대기열로 (머리 위 '대기 n대')
```

**새 물류센터(N2-1)**: 상차 게이트마다 1대(`AssignedTrucks` = 1), 선반이 없어도 온다(`OrderService.Free`), 첫 주문은 8개. 플레이어는 하차 팔레트의 상자를 정차한 트럭에 남은 수만큼 바로 실을 수 있다(`SharedStorage.LoadsDirect`).

- 파트 · 하루가 바뀌어도 정차한 트럭은 다 실을 때까지 남는다.
- 상차장 색 = 그 상차장 오브젝트 종류(`LoadBrown` 빨강 · `LoadBlue` 파랑 · `LoadPurple` 노랑 · `LoadGreen` 초록).

### 3.6 사장실 · 사기 · 놓기 · 넓히기

```
사장실 오브젝트 앞에 0.5초 멈춤 (ContractPC = GaugeZone)
   ▼  IDeskScreen.Open(desk) = UI.ContractPopup (시간은 흐름, 이동 · 상호작용만 막힘)
      Phone(주문 전화기) → ObjectShopPanel: 사기 → ObjectInventory(보관함)에 개수 +1 · 트럭 · 지게차 대수 +1
      Office(센터 모형 탁자, `NewGame`은 바로 ObjectPlacer — 설비 · 트럭은 컴퓨터) → 설비 · 트럭 강화 / [배치] → ObjectPlacer / [벨트] → BeltPlacer
      Boss(컴퓨터) → UpgradePanel(`NewGame`은 PlayerUpgradePage): 사장 힘 · 속도 (PlayerUpgrades)
      Hr(인사 책상) → 공고 · 자리 배치 · 목록 (StaffService)
ObjectPlacer (배치 화면, 시간 멈춤, PlacementCameraConfig 카메라)
   │  보관함 카드 → 1개 꺼냄 → ObjectEditor 끌기 · [돌리기] · [빼기] → ObjectRules 판정(겹침 · 작업 자리 · 동선 ObjectRoutes)
   ▼  [확인] → ObjectEdits 적용: 프리팹 Spawn(주입) → PlacedObject가 Registry에 등록
      → 안의 Shelf · InboundBay · OutboundBay · 쉼 물건이 켜지며 스스로 동작 · StaffNav 격자 다시 굽기
```

```
돼지 저금통 (ExpansionPad = PurchasePad)
   │  누적 번 돈 ≥ 다음 레벨 earnedRequired 전엔 잠김 (FinishGate)
   ▼  서 있으면 지갑 돈이 들어감 (나눠 내도 저장), 다 차면
SiteExpansion — SiteGrid.Unlock(그 장의 빈 칸들) → 부지 한 줄 넓어짐 → LevelProgress.ReachLevel(레벨 = 장)
   → 벽 오브젝트(하차장 · 상차장)는 ObjectWallPusher가 새 벽으로 · 배경(도로 · 주차장) 다시 깔기
   → LevelUpBanner · 열림 안내(TutorialGuide, TutorialGuide.csv 조건)
```

- 부지 모양은 `SiteLayout`(사장실 `BossRoom` + 장마다 빈 칸 `Empty_RxCy`)과 `Level.csv`가 정한다. 칸 한 변 12m(`cellSize`), (행 R, 열 C) 중심 = `(C × 12, 0, −(R − 1) × 12)`.
- 잠긴 칸은 보이지 않고 들어갈 수 없다 — `PlayerMover`는 `SiteGrid.IsAreaWalkable`, 알바는 `StaffNav` 격자로 막힌다.
- `SiteUnlocker`(레벨별 모듈 해금 발판)는 씬에 남아 있지만, 모듈이 사장실 하나뿐이라 Game에서 할 일이 없다.

### 3.7 알바 한 사이클

알바는 State 패턴이다. 상태 객체(`Idle` · `Waiting` · `Parked` · `WorkTrip` · `Work` · `ParkTrip` · `LeaveTrip` · `YardTrip` · `RestTrip` · `RestQueue` · `Rest`)는 데이터 없이 하나씩만 있고, 알바별 데이터는 `StaffWorker`의 부품(`StaffJob` · `StaffWaitSpot` · `StaffStress` · `StaffMover` · `StaffDuty`)에 있다.

| 직무 (`StaffRole`) | 집는 곳 → 두는 곳 | 자리 |
|---|---|---|
| 하차 `Unload` | 하차 트럭 → 하차 팔레트 | 하차장 |
| 분류 `Scan` | 하차 팔레트 → 분류 작업대, 작업대 앞에서 분류 | 분류 작업대 1개당 1명 |
| 보관 `Sort` | 색 라인(작업대가 없으면 하차 팔레트) → 선반 | 선반 |
| 상차 `Pick` | 선반 → 상차 트럭 | 상차장 |

```
StaffWorker.OnUpdate (Ticker) → state.Tick
 ├ Idle / Waiting / Parked (ThinkState): thinkInterval마다 판단 — 한 프레임 판단 수는 StaffThinkBudget이 묶음
 │    · StaffTargeting: 직무 존(IsRoleZone) 중 거리 + 몰림 벌점이 가장 작은 곳 · 서는 자리 → StaffJob 예약
 │      (하차 = 트럭 Reserve, 보관 = 선반 빈자리 + 그 더미 상자, 상차 = OrderService.Reserve)
 │    · 할 일 없음 → ParkTrip (StaffWaitSpot: 기다리는 알바가 가장 적은 작업 구역 가장자리)
 ├ WorkTrip: StaffMover(A*)로 이동, 가는 중 대상이 사라지면 예약을 풀고 다시 고름
 ├ Work: Interactor.Target = 그 존 → CargoZone.Tick로 집기 · 내려놓기, 예약은 집을 때마다 1씩 줄임
 │    · 옮길 것이 workIdleTimeout 동안 없거나 가득 · 빈손 → 끝 → Idle
 ├ YardTrip: 지게차 열쇠를 받은 보관 · 상차 알바가 주차 자리로 가서 탐 → 같은 일을 적재 × 4로
 ├ StaffStress가 쉬어야 한다고 하면 RestTrip → RestQueue → Rest (소파 · 테이블 · 자판기), 쉴 곳 없이 오래 기다리면 도망
 └ 근무 파트가 끝나면 LeaveTrip → 퇴근 (들고 있던 상자는 내려놓고, 못 내려놓으면 버림)
```

- 존이 자기 예약을 더해서 보므로(`Interactor.Reserved`) 예약을 풀지 않고 확인한다.
- 오브젝트를 옮기면 그 자리 알바도 새 자리로, 보관함으로 치우면 대기 명단으로 (`StaffSeat`).
- 전체 맵: 기차가 지나갈 레일 앞에서는 `TrainService.KeepClear`가 멈추게 한다 (`StaffWorker.WaitForTrain`). 기차에 0.3초 넘게 밀리면 비켜선 자리(`AsideAt`)에서 기차가 떠날 때까지 선다 — 옛: 레일로 들어갔다 밀려나기를 되풀이하며 제자리걸음.

### 3.8 성 맵 한 바퀴 (NewGame, R15)

```
FullMapStart → CenterArranger.PlaceStart (레벨 1 땅 · 사장실 · 분류기 · 곰돌이 젠가 + 선반 4 · 하차 1 · 상차 2) → CannonShow.Begin

하차 트럭 (서쪽 벽) → 하차 알바가 꺼내 → 가까우면 걸어서 / 멀면 승강장(PlatformZone)에서 기차로
   ▼  분류기 투입구에 던져 넣음 → LandmarkSorter + SorterMotion: 초당 PerSecond개 × CastleWorks.SorterScale
색 자리 → 보관 알바(StaffZones 구역 담당) → 적재함 → 상차 알바 → 상차 트럭 (동쪽 벽) · 큰 주문 칸은 BigOrder가 맡음
트럭이 떠남 → CannonShow.Shipped → MassLaunch 게이지 (`bigEvents`를 켰을 때만)

알바: CannonShow가 꺼진 알바를 쏨 → StaffFlight → Commute.Land → 계속 일함 (N0-3: 퇴근 · 체력 · 일당 없음. 대방출 임시 알바만 대포로 걸어가 Board → Vanish)
센터 확장 건물 탭(BuildingMenu) → 확인창(CenterDialogs.Ask) → SiteExpansion.TryUpgrade → CenterArranger.Expand(전, 후) → CannonShow.Follow · 길찾기 다시 굽기 → 새 땅 보여 주기 + 알림창(INotices)
```

- 센터 레벨 = 3 × 3 → 5 × 5 → 7 × 7 → 10 × 10칸. 넓어지면 놓인 것이 가까운 벽을 따라 옮겨진다. 가득 찬 배치는 `CenterLayout.csv`([최종 형태]).
- 사장실: 땅에 놓인 `Office`(프리팹 `Center_Office` = 방 모듈 `Module_BossRoom`) 안으로 걸어 들어가면 `BossRoomView`, [센터로] = 문 앞.
- 기차 = `TrainLandmark`(놓으면 열림 · 정차 지점 2개) → `RailPlacer`로 그리기(1m마다 값) → 상점에서 산 `Train` 수만큼 달림. [최종 형태]는 `CenterArranger.LayRail`(배치표 고리 + 정차 지점 6곳) · `FillTrains`. 상자의 내릴 곳은 구역(`District`)이고 `RailNetwork`가 고른다. 역 앞 더미는 없다 — 사람이 든 채 서 있는 기차에 바로 싣고 내린다.
- 분류기 강화 단계는 `CastleWorks`에 있다. 첫 톱니바퀴(`MachinePart`)는 분류기를 놓은 뒤 `LandmarkSorter`가 내놓는다.
- 옛 전체 맵(북 하차 · 남 상차 · 저금통)은 `NewGame_Teams`에 남는다 (`FullMapConfig.Castle` 꺼짐).

## 4. APC.Rules — 순수 계산 · 포트

Unity를 참조하지 않는다(`noEngineReferences`). 테스트가 바로 부르고, Services 층이 구현할 포트 인터페이스도 여기 있다.

### 4.1 순수 계산

#### OfflineFormula
[Rules/OfflineFormula.cs](../Scripts/Rules/OfflineFormula.cs) — 어셈블리 `APC.Rules`(네임스페이스는 `APC.Offline`)

- **역할**: `OfflineMode`(Local · ServerTime) · `OfflineSnapshot` · `OfflineResult` · 공식. Unity 의존 없음 — 3번(서버 계산)을 만들 때 서버에 그대로 복사한다.
- **동작**: 경과 = MAX(0, 지금 − 종료)(시계를 되돌려도 음수 아님), 인정 = MIN(경과, 상한), 일수 = 인정 ÷ 하루(파트 길이 × 2), 번 돈 = 내림(하루 수익 × 일수), 월급 = 올림(하루 월급 × 일수), 지급 = MAX(0, 번 돈 − 월급). 전부 double · long.

#### Pricing
[Rules/Pricing.cs](../Scripts/Rules/Pricing.cs)

- **역할**: `NextPrice(price, rate, owned, free)` = price × rate^(owned − free, 0 아래 0). rate ≤ 1이면 price.
- **연결**: `ObjectInventory.PriceOf`가 가진 수 · 무료 수를 세서 부른다.
- **주의**: `Mathf.RoundToInt(float)`과 같게 곱을 `(float)`로 자른 뒤 `Math.Round`. 안 자르면 큰 값에서 1 차이(9만 경우 중 5천).

#### WeightedPick
[Rules/WeightedPick.cs](../Scripts/Rules/WeightedPick.cs)

- **역할**: `Pick(items, weight, roll01)` — 합 × roll01에서 앞부터 가중치를 빼 0 아래가 된 것, 못 고르면 마지막.
- **연결**: `OrderService`가 `Random.value`를 넘긴다(상차 주문 색, 옛 `StockBalancer.PickByWeight`).

#### LevelTable
[Rules/LevelTable.cs](../Scripts/Rules/LevelTable.cs)

- **역할**: `EarnedFor(stages, earnedRequired, lv)` — 레벨 lv의 누적 번 돈, 표 밖 0.
- **연결**: `LevelProgress.EarnedFor`.
- `OfflineFormula`도 이 어셈블리에 있다 (설명은 4.7c).

### 4.2 Services 포트

#### ISaveStore · IServerClock · IMetrics · IAds
[Rules/Ports/ISaveStore.cs](../Scripts/Rules/Ports/ISaveStore.cs) · [Rules/Ports/IServerClock.cs](../Scripts/Rules/Ports/IServerClock.cs) · [Rules/Ports/IMetrics.cs](../Scripts/Rules/Ports/IMetrics.cs) · [Rules/Ports/IAds.cs](../Scripts/Rules/Ports/IAds.cs)

- **역할**: 게임 층이 Services 층(서버 · 지표 · 광고)을 모른 채 부르는 인터페이스. `ISaveStore` = 로컬 세이브(원본) + 연결돼 있으면 서버 업로드 · 서버가 더 새로우면 `ServerSaveNewer`, `IServerClock` = 서버 시각(오프라인 정산 2번 시계), `IMetrics` = 지표 이벤트, `IAds` = 보상형 광고.
- **연결**: 구현은 `Server.ServerService`(ISaveStore · IServerClock) · `Server.Metrics` · `Ads.AdService` — 루트 `ProjectLifetimeScope`가 등록. 받는 쪽 `GameSave` · `OfflineRewardService` · `LevelProgress` · `OfflineRewardPopup` 등.
- **주의**: Rules는 Unity를 참조하지 않는다 — 포트에 Unity 형을 넣지 않는다. 이벤트 · 값 이름은 `MetricEvents`(Rules)에 모아 두 서버 대시보드에 같은 이름으로 쌓이게.

---

## 5. APC.Data — 설정 · 세이브 모양

밸런스 ScriptableObject와 세이브 DTO. 게임 코드를 모른다. 진입점은 `GameDatabase` — 씬 `GameManager`가 들고, 스코프가 등록한다.

### 5.1 설정 에셋

#### GameLog
[Data/GameLog.cs](../Scripts/Data/GameLog.cs)

- **역할**: 게임 로그. `GameLog.Info` · `Warn` = `[Conditional("UNITY_EDITOR" · "DEVELOPMENT_BUILD" · "APC_LOG")]` — 릴리즈 빌드에서는 호출째 빠진다(인자 문자열도 안 만듦). 에러는 `Debug.LogError` · `LogException` 그대로(릴리즈에도 남고 `ErrorReporter`가 지표로).
- **연결**: 네임스페이스 `APC`, 어셈블리 `APC.Data`(가장 아래 층) — Game · UI · Services · Debug가 다 씀. 옛 `Debug.Log` 36 · `LogWarning` 56곳(35파일)을 바꿈. 에디터 도구(`APC.Editor`)는 `Debug.Log` 그대로.
- **주의**: `Conditional`이라 인자에 부수 효과(`i++` · 메서드 호출로 상태 바꾸기)를 넣지 않는다 — 릴리즈에서 같이 빠진다.

모든 에셋은 `Assets/Data/`에 있고 `GameDatabase.asset`에 연결된다. 수치를 바꿀 때는 **코드가 아니라 에셋**을 고친다.

| 스크립트 | 에셋 | 담는 값 |
|---|---|---|
| [GameDatabase](../Scripts/Data/GameDatabase.cs) | `GameDatabase` | 아래 테이블 전부의 참조. `Validate`(빠진 참조 검사), `GetCompanyOf(item)` |
| [ItemDefinition](../Scripts/Data/ItemDefinition.cs) | `Items/Item_A` ~ `Item_D` | 품목 id, 이름, **품목 색**(A 빨강 · B 초록 · C 파랑 · D 노랑 — UI · 선반 색), 아이콘, 단가, **상자 모델** `boxModel` · `returnModel` · `openModel`(`*_Box`, `*_Return_Box`, `*_Open_Box`, D = `Purple_Big_*`) · `modelScale`(갈초파 1.667, D 1) |
| [CompanyDefinition](../Scripts/Data/CompanyDefinition.cs) | `Companies/Company_A` ~ `Company_D` | **입고 시작 레벨**(`unlockLevel`), **가중치**(`weight`, 입고 회사 비율), `isLarge`(D사, 지금은 표시만), 품목 1종, 입고 트럭 적재량, **선반 구역**(`shelfAreaId`, 임시), **단가**(`contractUnitPrice`, 출고 상자 1개당 현금) |
| [LevelTable](../Scripts/Data/LevelTable.cs) | `LevelTable` | 레벨(= 장)별 해금 메모 `rows`(`LevelTableRow` = level · unlockNote, 같은 파일). 보통 ScriptableObject — 값은 `Assets/Data/Balance/Level.csv`와 양방향([BalanceSync](#balancesync-2026-12-15)) |
| [CenterConfig](../Scripts/Data/CenterConfig.cs) | `CenterConfig` | 새 물류센터 설정 (N0-4) — 건물 · 레벨 표와 시작 돈 · 잠긴 구역 · 교육 · 랩핑 값. `GameDatabase.Center`(`GameDatabase_Castle`만, 나머지 null) |
| [CenterSizeConfig](../Scripts/Data/CenterSizeConfig.cs) | `CenterSizeConfig` | 새 물류센터 겉모습 크기 배율 — `CenterConfig.Sizes`. 건물은 `Of(id)`(사장실 `Office`는 맵 위의 방이라 없음), 대포 · 캐릭터 · 차량은 속성. 인스펙터는 `SizeDrawer`(한국어 이름 · 슬라이더 · 모두 1로) |
| [CurvedWorldConfig](../Scripts/Data/CurvedWorldConfig.cs) | `CurvedWorldConfig` | 곡면 렌더링 시험 (`feat/curved-world`) — `CenterConfig.Curved`. 켜기 · 모양(원통 / 공) · 세기 · 확대에 맞추기 · 하늘색 · 동물의 숲 카메라(각도 · 시야각 · 방향). 인스펙터는 `CurvedWorldConfigEditor` |
| [CenterBuildingTable](../Scripts/Data/CenterBuildingTable.cs) | `CenterBuildingTable` | 건물 표 — `Assets/Data/Tables/CenterBuilding.csv`(본체 · 범위 · 자리 · parent · 열리는 레벨 · 값). `CenterBuildingKind` = Main · Sub · Gate · Rail |
| [CenterLevelTable](../Scripts/Data/CenterLevelTable.cs) | `CenterLevelTable` | 센터 레벨 표 — `Assets/Data/Tables/CenterLevel.csv`(땅 칸 · 값) |
| [CenterLayoutTable](../Scripts/Data/CenterLayoutTable.cs) | `CenterLayoutTable` | 가득 찬 센터 배치표 — `Assets/Data/Tables/CenterLayout.csv`(no · item · 가운데 x · y · yaw, 땅 왼쪽 위가 (0, 0), 기찻길은 모서리 차례대로) |
| [AlbaMessageTable](../Scripts/Data/AlbaMessageTable.cs) | `AlbaMessageTable` | 알바 메시지 표 (알바 기획서 v1.7 12.9) — `Assets/Data/Tables/AlbaMessage.csv`(key · text · showType, `#when` 메모 열) → `CsvTableAsset<AlbaMessageRow>`, 키 = `msg_*`. `Get(key, 인자…)` = `string.Format`, 없는 키는 키 그대로. 코드는 `GameDatabase.AlbaMessage(key, …)`(표 연결 안 된 Tycoon · Vertical DB도 키 그대로) |
| [AlbaMessageRow](../Scripts/Data/Generated/AlbaMessageRow.cs) | (자동 생성) | `AlbaMessageTable` 행 타입 (key · text · showType) — `CsvRowCodeGen` |
| [TutorialStepTable](../Scripts/Data/TutorialStepTable.cs) | `TutorialStepTable` | 튜토리얼 · 열림 안내 단계 표 — `Assets/Data/Tables/TutorialStep.csv` → `CsvTableAsset<TutorialStepRow>`, 키 = 단계 id. `Steps(guide, brief)` = 그 안내의 단계(파일 순서). 가져올 때 검사(id 겹침 · spot 4개 · Glow/WalkSpot은 spot · PlacedCount 인자). 코드는 `GameDatabase.TutorialSteps(guide, brief)`(짧은 단계가 없으면 처음 단계) |
| [TutorialStepRow](../Scripts/Data/Generated/TutorialStepRow.cs) | (자동 생성) | `TutorialStepTable` 행 타입 — `CsvRowCodeGen` |
| [TutorialKinds](../Scripts/Data/TutorialKinds.cs) | `TutorialTarget` · `TutorialDone` · `TutorialCondition` · `TutorialKey` · `TutorialConditions` | 튜토리얼 표의 종류 enum — 화살표 대상 · 끝 조건 · 열림 안내 열림/가짐 조건 · 저장 키. `TutorialConditions.TryParse("종류:인자")`(표 검사 · 실행 공용). 이름을 바꾸면 CSV도 |
| [TutorialGuideTable](../Scripts/Data/TutorialGuideTable.cs) | `TutorialGuideTable` | 열림 안내 목록 — `Assets/Data/Tables/TutorialGuide.csv`(key · guide · keyBy · region · opened · owned) → `CsvTableAsset<TutorialGuideRow>`, 파일 순서 = 같이 열릴 때 순서. 가져올 때 key 겹침 · 모르는 조건 검사. 코드는 `GameDatabase.TutorialGuides` |
| [TutorialGuideRow](../Scripts/Data/Generated/TutorialGuideRow.cs) | (자동 생성) | `TutorialGuideTable` 행 타입 — `CsvRowCodeGen` |
| [EconomyConfig](../Scripts/Data/EconomyConfig.cs) | `EconomyConfig` | 시작 보유 재화, **시작 발판 비용** `startBuildCosts`(건물 20 · 하차 10 · A보관 10 · 상차 10 · 사무실 100), 구매 패드 시간, 업그레이드 비용, **선반 단계 비용** `shelfStageCosts`(150 · 300), **현금 더미**(다발 금액 · 최대 보이는 수 · 흡수 반경 · 날아가는 간격/시간), **파트 · 정산**(파트 길이 180 · 저금통 단계 3 · 가득 기준), **하루 · 고정지출 · 파산**(M26: 공과금 3일마다 · 토지 30/칸 · 전기 5/벨트 2m 칸 · 수도 20/명 · 탈주 벌금 100 · 이자 1.5% · 파산 3번 · 파산 조명 0.3, 옛 남은 시간 보너스 삭제), 경험치 |
| [OrderRules](../Scripts/Data/OrderRules.cs) | `OrderRules` | 상차 트럭 1대 합계 수량 가중치(3~6 = 40/30/20/10), |
| [StaffRules](../Scripts/Data/StaffRules.cs) | `StaffRules` | 알바 스탯 생성 · 스탯 효과 · 고용금 · 시급 · 직무 색(4개) · 코스튬 확률(`costumeChance` 0.2) · 작업 대기 · 집기 간격. **M46-9**: `StaffStats` 4개 = 단계 1 ~ 5(`Total` = 4개 합, `Upgraded` 옛 세이브 변환), `GetCarryCapacity`(**M56-10**: `carryByStrength` 4 · 6 · 8 · 10 · 12 — 옛 사장 힘 (n − 1)단계) · `GetAccuracy`(80 ~ 100%) · `GetStressMax`(60 ~ 100) · `RollStats` 고르게, 일급 합 × 3 · 고용금 합 × 9 |
| [PlayerConfig](../Scripts/Data/PlayerConfig.cs) | `PlayerConfig` | 이동 속도 · 회전 속도 · 뛰기 기준 · **벽 여유** `wallClearance`, 기본 적재(손 3개), **업그레이드 단계** `carrySteps` · `speedSteps` (`PlayerUpgradeStep` 이름 · 값 · 해금 레벨 · 비용), 집기 간격, **상호작용 대기 시간**, 내려놓기 ↔ 집기 전환 쿨타임 |
| [ControlsConfig](../Scripts/Data/ControlsConfig.cs) | `ControlsConfig` | 조이스틱 반경, 카메라 각도 · 렌즈 · 줌(`defaultDistance` 하나 — 직교 화면 세로 절반 = 거리 × 0.5, 옛 `orthographicSize` 삭제) · 복귀 시간 |
| [WallFadeConfig](../Scripts/Data/WallFadeConfig.cs) | `WallFadeConfig` | 벽 반투명: 켜기 · 반투명 재질 · 알파 · 흐려짐/돌아옴 시간 · 가로/세로 여유 · 확인 높이 · 가까이 무시 · 확인 간격. `GameDatabase.WallFade`(비면 안 함) |
| [CarryConfig](../Scripts/Data/CarryConfig.cs) | `CarryConfig` | 상자 높이(0.5 = 색 상자 0.3 × 배율 1.667), 쓰레기 모델 배율 2.5, **스택 휘어짐**(`leanCurve` · `curveLevels` · `tiltAlongCurve`, `LeanFactor(층)`), 비행 · 착지 연출, 스택 흔들림 스프링, MAX 표시, '넣을 수 없음' 그림, **알림 글자 재질** `noticeMaterial`(TMP Overlay) |
| [LogisticsConfig](../Scripts/Data/LogisticsConfig.cs) | `LogisticsConfig` | 보관소 · 선반 용량, **반품**(반품 확률 · 반품 팔레트 12 · 재포장 입력 6 · 성공 70% · 쓰레기 출력 6 · 재포장 팔레트 6 · 재포장 2초 · 쓰레기 들기 12), 입고 · 출고 트럭 후진 · 출발 · 재등장 시간, 사무실 게이지, 팝 연출 시간 |
| [SiteLayout](../Scripts/Data/SiteLayout.cs) | `SiteLayout` | 칸 크기, **모듈 배치 목록** (아래 설명) |
| [CashFlyConfig](../Scripts/Data/CashFlyConfig.cs) | `CashFlyConfig` | 주운 현금 → HUD 저금통 **달러 아이콘 연출**: 비행 시간, **속도 그래프**(`moveCurve`, 시간 0~1 → 경로 진행 0~1, 기울기 = 속도, 1을 넘기면 지나쳤다 돌아옴), 포물선 높이, **출발 랜덤 반경**(`startRadius`, HUD px — 플레이어 화면 위치 둘레 원 안 무작위 지점에서 출발, 0 = 중앙), 기본 크기, **크기 그래프**(`scaleCurve`, 시간 → 배율), 도착 때 저금통 아이콘 튐. Build Site가 `CashFlyEffect`에 직접 연결 (없으면 만듦, 비면 `OrDefault`) |
| [GoldenTruckConfig](../Scripts/Data/GoldenTruckConfig.cs) | `GoldenTruckConfig` | **황금 트럭** (GDD 7.9, `LogisticsConfig`에서 옮김): 확률 · 금 값 배율, 몸체 색(`solidColor` = `_BaseMap`을 흰색으로 덮어 단색) · 깜빡임, 반짝임 파티클(`M_GoldSparkle`, `APC/ParticleFlat`) — 점광원은 삭제(최적화 2차 4.1, 셰이더가 빛을 안 받음), 쏟기(지연 · 간격 · 튐 · 쌓는 모양 · 떠남 지연), 흡수(반경 · 간격 · 비행 · 회전 · 크기 그래프). `GameDatabase.GoldenTruck` (비면 `OrDefault`). 값은 매번 읽으므로 Play 중 조절 가능 |
| [StampConfig](../Scripts/Data/StampConfig.cs) | `StampConfig` | 책상 창 **도장 연출**: 누르기 배율 · 시간, 카드 위 머무는 시간, 복귀 시간 · 이징, 자국 · 필터, 흔들림 · 사유 시간, 계약 후 팝업 닫힘 지연. **`GameDatabase`가 아니라** Build Site가 `Stamp` · `StampCard` · `ContractPopup`에 직접 연결 (없으면 만들고, 연결이 비면 기본값 `OrDefault`) |
| [ObjectCatalog](../Scripts/Data/ObjectCatalog.cs) | `ObjectCatalog` | 오브젝트 목록: `ObjectDefinition` = id · 이름 · `ObjectKind`(기능/꾸미기) · 칸 수(**몸체만**, 프리팹 원점 = 몸체 가운데 — M32-3에서 `workRows` 삭제, 작업 자리 = 프리팹 상호작용 존) · `ObjectZone` 플래그(놓을 구역) · 필수 · 가격 · 해금 레벨 · 최대 개수 · 상자 수 · 선반 색 회사 · 프리팹(M31-2에서 채움) · 아이콘. `Get(id)`, `OnValidate`가 id 중복 · 크기 오류를 경고. `GameDatabase.Objects`. **R4-2**: 몸체 = `body`(m, 옛 0.5m 칸 수 `size` 삭제 — 칸 수는 `Cells`가 뽑는 색인) · `snap`(배치 간격 m, 하차 · 분류 작업대 1) · `walk`(`BodyWalk` 막음 / 충돌체만(선반 · 분류 작업대) / 위로(하차 · 상차)) — `ObjectPlacer`가 종류를 직접 고르지 않고 이 값을 읽는다. 지금 33종 — 기능 16(선반 4색 · 분류 팔레트 4색 · 분류 작업대 · 방 컴퓨터 3 · 저금통 · 휴게실 3) + 꾸미기 17(사무실 7 · 식물 5 · 물류 소품 5 `Objects/Decor_*`, 모델 = Prop fbx + `M_Prop`, 모델 가운데를 뿌리에 맞추고 BoxCollider), 수치 `임시` |
| [PlacementCameraConfig](../Scripts/Data/PlacementCameraConfig.cs) | `PlacementCameraConfig` | 배치 화면 카메라: 각도 60° · 거리 18(10~30) · 줌 · 끌기 감도 · 옮겨 가는 시간 · 시야각. `Pose(focus, distance)`로 자리 · 회전. `GameDatabase.PlacementCamera`(비면 기본값 `OrDefault`). `startModules`(2 `임시`) = 오브젝트 배치를 열 때 가까운 구역 가운데로 모듈 N칸 넓이를 담게 줌아웃(`ObjectPlacer.ZoneBounds`) |
| [NavGridConfig](../Scripts/Data/NavGridConfig.cs) | `NavGridConfig` | A* 격자: 칸 0.5m · 장애물 키우기 0.5 · 타일 2m · 장애물 높이 띠 0.3~2.0 · 붙이기 반경 2m · 프레임당 길찾기 20 · 옆으로 벌어지는 폭 `laneOffset` 1m · 걷는 속도 차이 `paceSpread` ±8%(둘 다 0 = 예전처럼 한 줄). `GameDatabase.NavGrid`(비면 기본값 `OrDefault`, A* 토글) · 측정 도구는 에셋 경로로 |
| [NavBenchmarkConfig](../Scripts/Data/NavBenchmarkConfig.cs) | `NavBenchmarkConfig` | 길찾기 비교 측정: 알바 수 · 예열 · 측정 · 반복, 보정(실제 알바 직무별 수 · 뽑는 간격 0.1초), 길 쌍 수 · 길이 비율 한도, 레일 크기 · 개수, Profiler 기록. 메뉴가 에셋 경로로 읽음 |
| [DataTypes](../Scripts/Data/DataTypes.cs) | — | 공용 구조체 `IntRange`(`Roll`로 무작위), `WeightedInt` |

#### CargoGridLayout
[Data/CargoGridLayout.cs](../Scripts/Data/CargoGridLayout.cs) — R5에서 Data로 옮김(`APC.Data`, 설정 에셋이 씀)

- **역할**: "열 × 행 한 층을 채우고 위로 쌓기" 위치 계산 (구조체). 공용 보관소 팔레트 · 현금 존 · 금덩이 더미가 쓴다. `rowSpacing`(세로 줄 간격, 0이면 `spacing`) — 현금 존 다발 0.65 × 0.36에 맞춰 0.66 · 0.37.

#### SiteModule
[Data/SiteModule.cs](../Scripts/Data/SiteModule.cs) — R5에서 Data로 옮김(`APC.Data`, `SiteLayout`이 프리팹으로 가리킴)

- **역할**: 모듈 프리팹의 루트. 크기(칸 수, 회전 0° 기준)와 칸 크기를 가지고, Scene 뷰에 칸 경계를 그린다.

#### CargoBranch
[Data/CargoBranch.cs](../Scripts/Data/CargoBranch.cs)

- **역할**: 상자가 나뉘는 분류기 종류 enum (전체 맵): 메인 · 냉동 · 온실.
- **연결**: `FullMapConfig`(박스 모델 · 값) · `LandmarkSorter.PickBranch` · `AnnexLandmark`.
- **주의**: 설정(Data)이 쓰므로 Data 층에 있다 — 게임 층에 두면 Data가 Game을 참조하게 된다.

#### FullMapConfig
[Data/FullMapConfig.cs](../Scripts/Data/FullMapConfig.cs)

- **역할**: 전체 맵 시안(`NewGame`) 값 — 땅 단계(6 × 6 → 8 × 8 → 10 × 10) · 단계별 상하차 최대 수(`DockCap`) · 최대 레벨(`Level`) · 랜드마크 값 · 기차 · 역원 · 알바 운반 수(`StaffCarry`) · 상자 모델(`BoxModel`).
- **연결**: `FullMap.Config`로 읽는다. `GameLifetimeScope`의 `ObjectInventory` 상한 · `LevelProgress` 최대 레벨, `TrainLandmark` · `LockedLandmark` · `StationCrew` · `StaffWorker`.
- **주의**: 값은 대부분 `임시`. 설계 GDD 13.1.

### 5.2 세이브 버전

#### SaveMigrations
[Data/Save/SaveMigrations.cs](../Scripts/Data/Save/SaveMigrations.cs)

- **역할**: 세이브 버전 · 변환 사슬. `Current` = 지금 버전(출시 1), `PreRelease` = 개발 마지막 버전 11(→ 1, 모양 같음), `DevFirst` = 4 — 개발 버전 4 ~ 10은 Future가 아니라 TooOld(옛처럼 새로 시작).
- **동작**: `Migrate(json, out result, out from)` — `user.version`부터 `From`이 맞는 `ISaveMigration`을 차례로 `Apply(JObject)`, 단계마다 `user.version`을 `To`로. 결과 `SaveVersionCheck` = Current · Migrated · Future(앱보다 새 — 변환 없음) · TooOld(변환 길 없음). 깨진 JSON은 예외(`GameSave.Read`가 잡음). 사슬 · 버전을 넘기는 겹치기(`Migrate(json, chain, current, …)`)는 테스트용.
- **연결**: `GameSave.Read`. 스키마(`Assets/Data/Schema/*.csv`)를 바꾸면 `Current`를 올리고 `Chain`에 변환을 더하고 픽스처 테스트를 둔다.
- **주의**: Newtonsoft(`com.unity.nuget.newtonsoft-json`)를 쓴다. 출시 버전이 4에 닿기 전에 개발 버전 처리(`DevFirst` · `PreRelease`)를 지운다 — 테스트 `Current_IsBelowDevVersions`가 막음. 테스트 = `Assets/Tests/EditMode/SaveMigrationTests.cs`(픽스처 `save_final_form.json` v11 · `save_v1.json`)

### 5.3 세이브 표 DTO (자동 생성)

#### UserDto · RegionDto · StaffDto · ModuleDto
[Data/Generated/UserDto.cs](../Scripts/Data/Generated/UserDto.cs) · [Data/Generated/RegionDto.cs](../Scripts/Data/Generated/RegionDto.cs) · [Data/Generated/StaffDto.cs](../Scripts/Data/Generated/StaffDto.cs) · [Data/Generated/ModuleDto.cs](../Scripts/Data/Generated/ModuleDto.cs)

- **역할**: 세이브 표 한 행의 모양 (유저 · 지역 · 알바 · 모듈). `SaveDto`가 이것들을 담는다.
- **동작**: `Assets/Data/Schema/*.csv`(1행 = 열 이름, 2행 = 타입)에서 `CsvRowCodeGen`이 만든다.
- **연결**: `SaveDto` · `GameSave` · `SaveColumns`(서버 컬럼은 DTO 필드에서 자동).
- **주의**: 직접 고치지 않는다 — CSV를 고치고 다시 만든다. 열을 바꾸면 세이브 버전 · `SaveMigrations`를 확인.

---

## 6. 참조 없는 모듈 — Navigation · Vfx · ClawMachine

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
- **주의**: 문이 변 가운데 하나라 대각선 길은 한 장 격자보다 길 수 있음 (TycoonTest 1000쌍 평균 1.05 · 최대 1.41배).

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

### 6.3 ithappy.ClawMachine — 인형 뽑기 (외부 에셋)

#### ClawMachine (외부 에셋)
[ClawMachine/ClawMachine.cs](../Scripts/ClawMachine/ClawMachine.cs) 외 14개 (`ClawMechanism` · `ClawFinger` · `ClawSwing` · `ClawKick` · `ClawInput` · `ClawReceiver` · `ClawToy` · `ClawObstacle` · `ClawPresentation` · `ClawFeedback` · `ClawHud` · `ClawHudGlyph` · `ClawHudShape` · `ClawImageStyle`)

- **역할**: 랜드마크 `PlayableClawMachine`을 움직이는 외부 에셋 스크립트 (네임스페이스 `ithappy`, 어셈블리 `ithappy.ClawMachine`).
- **연결**: 프리팹 `Prefabs/ClawMachine/`, 모델 · 재질 · 텍스처 `Art/Model/ClawMachine/`, 소리 `Art/Audio/ClawMachine/`, 셰이더 `Shaders/ClawImageStyle.shader`. 게임 코드는 이 어셈블리를 참조하지 않는다.
- **주의**: 손대지 않고 쓴다 (에셋 갱신 때 덮어씀).

---

## 7. APC.Game — 게임 세계

게임 상태 · 월드 오브젝트 · 알바 · 물류 · 부지. UI · Services · Debug를 모른다 — 필요하면 포트로 ([2.5](#25-포트--아래-층이-위-층을-부를-때)).

### 7.1 Core — 게임 상태 · 주입 도구

#### Registry · Registration
[Core/Registry.cs](../Scripts/Core/Registry.cs)

- **역할**: 켜진 기능 목록 — 옛 클래스마다 `static List<T> All`(+ `ResetStatics`)을 대신한다. 형마다 하나, 씬 스코프와 함께 사라짐.
- **동작**: 컴포넌트는 `Registration<T>` 필드 + `[Inject] void BindRegistry(Registry<T>)` + `OnEnable` → `Enable(this)` · `OnDisable` → `Disable(this)`. 주입이 먼저(씬 · `Spawn`)면 `OnEnable`에, 늦으면(`AddComponent` 뒤 주입) 주입 때 들어가 옛 목록과 순서가 같다. 받는 쪽은 `[Inject] Registry<T>`(읽기 전용, `foreach` 박싱 없음 · 인덱서 · `IndexOf`). 정적 질의 함수는 목록을 인자로 받고, 컨테이너 없는 씬(목록 null)은 빈 목록처럼.
- **쓰는 형**: `PlacedObject` · `ShelfSlot` · `WallDoor` · `WallFadeTarget` · `ObserveOutline` · `CashCollector` · `BeltJunction` · `InboundBay` · `OutboundBay` · `ConveyorBelt` · `SharedStorage` · `InteractionZone` · `RestSeat` · `RestArea` · `StaffWorker` · `ForkliftYard` · `Interactor`.
- **주의**: 부모 클래스(`InteractionZone`)에 붙이면 자식 존 전부가 그 목록에 든다. 순서가 뜻을 갖는 목록만 `Swap`(지게차 자리).

#### NumberText
[Core/NumberText.cs](../Scripts/Core/NumberText.cs)

- **역할**: 자주 바뀌는 숫자 글자를 문자열 없이 TMP에 넣는 확장 함수. `SetGrouped(n, prefix, suffix)` = 쉼표 숫자(`₩1,240` · `+180`), `SetGrouped(prefix, a, middle, b)` = 두 숫자(`₩9,380/₩17,000`), `SetClock(seconds, prefix)` = `mm:ss`.
- **동작**: 정적 `char[64]` 버퍼에 쓰고 `TMP_Text.SetCharArray`. `PutGrouped` · `PutClock`은 테스트용으로 공개(`NumberTextTests` — `ToString("N0")`와 같은 모양).
- **연결**: `CashView` · `LevelView` · `PartClockView` · `PartDialHud` · `CashFlyEffect` · `PurchasePad` · `PiggyBankView`. 쉼표 없는 수는 TMP `SetText("{0}/{1}", a, b)`를 바로 씀(`Shelf` · `SharedStorage` · `InboundTruck` · `RestSeat` · `OrderBubble`).
- **주의**: 메인 스레드 전용(버퍼 공유). 같은 값이면 부르지 않게 호출하는 쪽에서 막는다(TMP는 같은 글자여도 다시 그림). `.text`를 읽으면 그때 문자열이 생긴다.

#### Ticker · TickSlot
[Core/Ticker.cs](../Scripts/Core/Ticker.cs)

- **역할**: 게임 객체 틱. 수가 많은 컴포넌트의 옛 `Update` · `LateUpdate`를 Unity가 하나씩 부르지 않고 목록 하나로 돈다. `IUpdate.OnUpdate` · `ILateUpdate.OnLateUpdate`를 구현한 객체를 `Add` · `Remove`(두 번 넣어도 한 번).
- **동작**: VContainer `IPostTickable` · `IPostLateTickable` — 같은 단계 맨 뒤(모든 MonoBehaviour Update 뒤 · 모든 LateUpdate 뒤). 도는 중에 빠지면 자리만 비우고 끝나고 순서대로 당김, 도는 중에 들어오면 다음 프레임부터. 한 객체 예외는 `Debug.LogException` 뒤 나머지 계속. 프로파일러 = `Ticker.Update` 아래 형마다 `Tick.형이름`.
- **연결**: 컴포넌트는 `TickSlot tick` + `[Inject] void BindTicker(Ticker)` + 돌 때 `tick.Start(this)` · 멈출 때 `tick.Stop(this)`(OnDisable에서도). `Registration`처럼 주입이 늦으면(씬 오브젝트 · AddComponent 뒤 주입) 주입 때 들어간다. 등록 = `GameLifetimeScope`(`RegisterEntryPoint<Ticker>.AsSelf`).
- **쓰는 형**: 늘 — `StorageOverflow` · `Interactor` · `StaffWorker` · `RestSeat` · `RestTrash` · `OutboundBay` · `ConveyorBelt` · `ForkliftYard` · `ForkliftLift` · `InboundTruck` · `BeltGate`, Late = `Shelf` · `CarryStack` · `CharacterAnimator` · `TruckRig` · `ScanIndicator`. 조건부 — `StorageRepair`(고장 난 동안만), `InteractionZone`(사람이 있는 동안만, `AlwaysUpdates`면 늘 — 스캔 팔레트 `StorageZone` · `TruckPickupZone`). 싱글턴 · UI(`CameraRig` · 팝업 · HUD …)는 Unity `Update` 그대로. 머리 위 표시(`Billboard` · `StressGauge` · `ForkliftWaitBubble`)는 R9-5.
- **주의**: 새 게임 객체 컴포넌트는 `Update` 대신 이것을 쓴다. `Spawn`이나 `Resolver.Inject`를 거치지 않고 `AddComponent`만 하면 주입이 없어 돌지 않는다.

#### Toasts · TutorialProgress · FrameLimit · GameOptions
[Core/Toasts.cs](../Scripts/Core/Toasts.cs) · [Core/TutorialProgress.cs](../Scripts/Core/TutorialProgress.cs) · [Core/FrameLimit.cs](../Scripts/Core/FrameLimit.cs) · [Core/GameOptions.cs](../Scripts/Core/GameOptions.cs)

- **역할**: Game 층이 UI · Debug를 모르게 떼어낸 상태. `Toasts` = Toast 줄(`ToastKind` 순위 · 3개까지 · `Posted` 이벤트 · `TryTake`), `TutorialProgress` = 끝낸 열림 안내 키(`Export` · `Restore` — 세이브) + 안내 중(`Guiding`, `TutorialGuide`가 `BindGuide`로 알림), `FrameLimit` = 목표 프레임(PlayerPrefs, 옛 `Debugging`, 절전 모드면 30), `GameOptions` = 설정 창 값(PlayerPrefs) — 배경음 · 효과음 · 알림 · 진동은 아직 읽는 곳이 없다, `ApplyPowerSave` = 프레임 + 그림자.
- **연결**: `Toasts`·`TutorialProgress`는 Game 스코프 Scoped. 화면은 `UI/ToastQueue` · `UI/TutorialGuide`. `FrameLimit`은 `GameOptions` · `SettingsPopup` · `SettingsRows` · `DebugMenu` · `FpsCounter`. `GameOptions`는 `GameManager`(시작) · `SettingsRows`.

#### Spawn
[Core/Spawn.cs](../Scripts/Core/Spawn.cs)

- **역할**: 런타임 생성 통로. `Instantiate` 10개 겹침(GameObject · Component × 부모 · 위치) + `Inject(go)`. 만든 뒤 `Resolver`(Game 컨테이너)가 있으면 계층에 주입, 없으면 그냥 만든다.
- **연결**: `GameLifetimeScope` 빌드 때 `Resolver`를 넣고 씬 루트 전부 주입, 스코프가 사라지면 비움. 게임 코드의 런타임 생성 43곳(`StorageRepair` 메시 복사 1곳 제외)과 `OfflineRewardService` 생성이 이걸 쓴다.
- **주의**: 원본을 잠깐 껐다 켜서 만들므로, 에디터에서는 원본의 "수정됨" 표시를 원래대로 돌린다(N0-1). 정적 통로라 static 함수에서도 쓴다. 주입은 Awake 뒤 — TechStack 5.2b.

#### GameManager
[Core/GameManager.cs](../Scripts/Core/GameManager.cs)

- **역할**: 게임 상태와 `Time.timeScale`을 한곳에서 관리하고, `GameDatabase` · `Wallet` · `LevelProgress` · `Objects`(오브젝트 보관함 `ObjectInventory`, M31-3 — 목록이 비면 null)를 다른 스크립트에 제공한다. `Instance`와 다리 속성(`Wallet` · `Level` · `Upgrades` · `Objects`) 삭제 — 상태 서비스는 각자 `[Inject]`로 받는다. 광고 재생 중 멈춤은 `AdService.ShowStarted` · `ShowEnded`를 받아 `OpenPopup` · `ClosePopup`.
- **동작**: `Awake`에서 `GameDatabase.Validate`로 빠진 참조가 없는지 확인하고, 있으면 오류를 띄우고 꺼진다. 팝업 · 연출은 열린 **개수를 세므로** `OpenPopup`/`ClosePopup`, `BeginCutscene`/`EndCutscene`은 반드시 짝으로 부른다. 상태 우선순위는 Popup > Paused > Cutscene > Playing이고, Popup · Paused면 timeScale 0, 아니면 배속 값이다. `OpenPopup(stopTime: false)` · `ClosePopup(stopTime: false)` = 상태는 Popup(이동 · 상호작용 막힘)이지만 시간은 멈추지 않음 — `freezeCount`(stopTime true 팝업 수)가 0이면 배속. 쓰는 곳: `ContractPopup`(컴퓨터 창 3개) · `TutorialGuide.Spotlight`(강조 줌인). 열고 닫을 때 같은 stopTime으로 짝.
- **연결**: 거의 모든 스크립트가 `[Inject] GameManager`로 받는다(`GameLifetimeScope`가 `Construct`로 상태 서비스 · `AdService`를 넘김).
- **주의**: 실행 순서 −1000. 씬에 하나만 둔다(두 개면 처음 찾은 것이 등록된다).

#### GameState
[Core/GameState.cs](../Scripts/Core/GameState.cs)

- **역할**: 상태 열거형 (Playing / Cutscene / Paused / Popup). `IsGameplayInputBlocked`는 Playing이 아니면 true이고, 조이스틱과 자유 카메라가 이 값을 본다.

#### Wallet
[Core/Wallet.cs](../Scripts/Core/Wallet.cs)

- **역할**: 돈 두 칸 (GDD 8.1): `Cash` = **보유 재화**(쓰는 돈), `Piggy` = **저금통**(오늘 주운 돈, 못 씀). 둘 다 R3.
- **동작**: `Add` 보유 재화 입금(정산 · 디버그) / `AddToPiggy` 저금통 입금(현금 존, `DirectToCash`면 보유 재화로 — 사무실 전, 옛 GDD 9.6) / `SettlePiggy(조정액)` 파트 정산 — 저금통 + 조정액(보너스 − 시급)을 보유 재화로, 저금통 = 0 / `TrySpend` · `SpendUpTo` 보유 재화에서만 차감 (구매 패드 · 고용).

#### PlayerUpgrades
[Core/PlayerUpgrades.cs](../Scripts/Core/PlayerUpgrades.cs)

- **역할**: 플레이어 업그레이드 단계 (GDD 5.1): `Carry` = **적재량 1~5단계**(손으로 드는 상자 수) · `MoveSpeed` = **이동 속도 1~5단계** (M33-2 — M32-1에서 하나로 합쳤다가 다시 나눔, 카트는 없음) + **`Truck`**(하차 트럭 단계, B책상 · M16-4 — 같은 구매 규칙을 빌려 씀). 단계 0 = `PlayerConfig` 기본값, 그 뒤는 `PlayerConfig.CarrySteps` · `SpeedSteps` · `TruckSteps`(2단계 Lv.4 ₩400 · 3단계 Lv.5 ₩800, value = 표시용). `GameManager.Upgrades`.
- **동작**: `TryBuy(kind)` — 다음 단계가 있고 레벨 ≥ `unlockLevel`이고 **보유 재화**(`Wallet.TrySpend`)가 되면 단계 +1, XP `XpPurchase`(+3). `Capacity` · `MoveSpeed`가 지금 값. `CarryStep` · `SpeedStep`은 R3.
- **트럭 단계 잠금** (N2-6): `TruckStageLevel(단계)` · `TruckStageLocked(단계)`. 새 물류센터는 N단계 = 센터 레벨 N(`GameLifetimeScope`가 `SiteExpansion.Stage`를 함수로 넘김), 다른 씬은 `TruckSteps`의 `unlockLevel`.
- **연결**: `PlayerSetup`(적재 수 구독), `PlayerMover`(매 프레임 속도), `UpgradePanel`.

#### GameSave
- **불러온 뒤 위치**: `Finish`에서 구조 · 알바 다음 `SpawnInBossRoom` = `Areas.Find("BossRoom").Bounds` 가운데에서 남쪽 1/4로 `PlayerMover.Teleport` → `CameraRig.SnapToTarget`(화면이 미끄러지지 않게). 새 게임(세이브 없음)은 그대로 씬 자리
- **최종 스키마**: `Version` 6 → 7. 세이브 = [SaveDto](../Scripts/Data/SaveDto.cs) `user` · `region` · `staff[]` · `modules[]`, 칼럼 원본은 `Assets/Data/Schema/{User · Region · Staff · Module}.csv`(`CsvRowCodeGen`이 `{이름}Dto.cs` 생성). `CaptureUser` · `CaptureRegion` · `CaptureStaff` · `CaptureModules` · `CaptureBelts` ↔ `LoadEconomy` · `LoadStructure` · `LoadStaff` · `LoadBelts`. CSV에 칼럼을 더하면 DTO · 서버 컬럼은 자동, **값을 채우고 되살리는 줄은 여기 손으로** 더한다. 버전이 다르면 새로 시작하고 옛 파일은 `save_local.old.json`(`ServerService.BackupLocal`). 아래 덩어리(`LayoutData` 등) · `MigrateShelves` 설명은 옛 기록.

[Core/GameSave.cs](../Scripts/Core/GameSave.cs)

- **역할**: 게임 세이브 (GDD 15.1). **구조 · 경제만** JSON 하나(`persistentDataPath/save.json`, 에디터 = `AppData/LocalLow/DefaultCompany/prototype`). 상자 · 트럭 · 벨트 위 물건은 저장 안 함. Game 씬 GameManager 오브젝트에 붙는다(시험 씬엔 없음).
- **동작**: `Start` = 파일이 있으면(`loadOnStart`) 불러오기 → `Wallet.SettleDay(돈)` · `LevelProgress.Restore` · `ObjectInventory.Import` · `PartService.Restore`(저장한 파트 · 남은 시간), `Loaded` = true(튜토리얼이 보고 시작 안 함). 저장(`Save`) = `PartService.Part`가 바뀔 때마다 · `OnApplicationPause(true)` · `OnApplicationQuit`, 파트 0(시작 전)이면 안 함. `DeleteAndRestart` = 파일 지우고 나가며 저장 막고 씬 다시 열기(디버그 패널 `세이브 지우고 다시 시작` · `Save now`), 에디터 메뉴 `APC > Save > Delete Save`. 1단계 = 돈 · 레벨 · 날짜 · 파트 · 공과금 · 파산 · 하루 집계 · 오브젝트 보관함(`Start`에서 바로). **2단계(2a)** = 장 · 산 구역 · 지게차 대수 · 발판에 넣은 돈(`SiteExpansion.Restore` → 그 장까지 `Expand`), 구역 자리(`SiteGrid.RestoreModule` — 저장한 칸 · 방향 · 켜짐, 없으면 프리팹으로), 놓인 오브젝트(지금 것을 끄고 지운 뒤 저장대로 모듈 `Content` 기준 자리 · 방향 · 선반 단계 — 세이브에 없는 필수 오브젝트는 남김) → `MovePadToPiggy` → `SiteGrid.NotifyMoved`(길찾기 · 벽 다시). 구조는 한 프레임 뒤(`Finish`, 장 확장 발판이 Start에서 생김)이고 저장은 그 뒤부터. **2b** = 벨트(경로 점 · 시작 하차 팔레트 · 끝 분류 작업대 자리 · `Cost`(게이트 · 테이블 값 포함) · 게이트 거리 · 테이블 거리/방향) — 불러오면 오브젝트 다음에 저장 자리 3m 안의 같은 종류 보관소(`NearestStorage`)를 찾아 `ConveyorBelt.Create` · `BeltGate.Create` · `BeltScanZone.Create`, 못 찾으면 빼고 `Cost`를 돌려줌(로그). **M40-7**: 합류 · 분리 지점은 `junctions`(위치 · 값)에 따로, 벨트 끝이 지점이면 `startNode` · `endNode` = 지점 번호 + 1(0 = 보관소 찾기, 옛 세이브도 0). 불러올 때 지점부터 `BeltJunction.Create` → 벨트 → `ConveyorBelt.CollectRemoval(빈 목록)` + `Remove(1f)`로 끊긴 구간 · 줄 모자란 지점 정리(전액, 경고 로그). **3단계** = 강화(`PlayerUpgrades.Restore` 적재 · 속도 · 트럭) · 지원자 목록(`StaffService.RestoreCandidates`, 고용함 표시 포함) · 알바(직무 · 스탯 · 코스튬 → `StaffService.Spawn`(인사 담당실) → `StaffWorker.RestoreState` 근무 파트 · 오늘 일한 몫 · 스트레스, 지금 파트가 근무가 아니면 퇴근) — 구조 다음에.
- **덩어리 6개 (`version` 3)**: `Data` = `version` · `savedAt` + `layout`(`LayoutData` 장 · 산 구역 · 지게차 · 구역) · `objects`(`ObjectsData`) · `belts`(`BeltsData` 벨트 · 지점) · `staff`(`StaffData` 알바 · 지원자) · `progress`(`ProgressData` 레벨 · XP · 강화 3종) · `economy`(`EconomyData` 돈 · 파트 · 보관함 · 발판 돈). `Capture*`가 덩어리마다 만들고 JSON 하나로 `ServerService.WriteSave`에 넘긴다 — 뒤끝 DB는 맨 위 키를 컬럼 하나씩으로 나눠 쓴다. v2(덩어리 4개, 에디터에서만 몇 시간)는 읽지 않는다. v1(한 층) 세이브는 `Read`가 덩어리마다 같은 JSON을 `FromJson`해 옮긴다 — 필드 이름이 v1과 같아야 하므로 바꾸지 말 것.
- **로컬 우선**: `Start`는 `ServerService.LocalSave`(로컬 파일)로 바로 시작 — 서버를 기다리지 않음. 파트가 바뀔 때 `Save(reconnect: true)`(오프라인이면 다시 연결), 백그라운드 · 종료는 `Save`. 배치 저장(오브젝트 [적용] · 모듈 [적용] · 벨트 [저장] · 철거 · 게이트 · 구역 확장)은 `GameSave.PlacementSaved(save, kind)` → `Save` — 서버는 바뀐 칼럼만 받으므로 구조 칼럼(layout · objects · belts)은 이때 올라간다. 서버 세이브가 더 새것이면 `OnServerSaveNewer` → `ReloadWithServerSave`(저장 막고 씬 다시 열기). 자세한 건 [4.7d](#47d-server--서버-연결-2026-12-04).
- **주의**: 에디터 Play도 세이브를 이어 한다 — 처음부터 보려면 디버그 버튼이나 메뉴로 지우기. `version`이 1 · 2가 아니면 불러오지 않음.
- **측정용 저장 막기**: static `DebugBlockSave`를 켜면 이번 실행은 저장하지 않는다(사용자 세이브로 잴 때 — `OptimizationProbe.PrepareStandard`가 켬). 도메인 리로드 때 false.

#### LevelProgress
[Core/LevelProgress.cs](../Scripts/Core/LevelProgress.cs)

- **역할**: 레벨과 누적 번 돈. **M46-1**: 레벨 = 장(Lv.1~5) — 조건은 `SiteLayout.Stages.earnedRequired`(생성자에 `SiteLayout`), `LevelTable`은 안 봄. `Xp` · `TotalXp` = 처음부터 번 돈, `LevelStartXp` · `NextLevelXp` = 이번 · 다음 장 조건, `IsMax` · `MaxLevel` = 마지막 장. 최대 알바(`MaxStaff`) 삭제(제한 없음). `Restore(레벨, 누적)` = 세이브 불러오기(레벨업 이벤트 없이).
- **동작**: `AddXp` = 누적만 늘림(레벨 안 오름). `ReachLevel(n)` = `SiteExpansion.Expand`가 부름 — 지금보다 높을 때만 레벨마다 `LeveledUp` · `level_up` 지표. `LevelUpNow`(디버그) = 다음 장 조건만큼 벌고 `Expand`(부지가 없으면 레벨만), 최대면 아무것도 안 함.
- **연결**: `Xp`(이번 레벨 안에서 모은 양), 누적 표시용 `LevelStartXp` · `TotalXp` · `NextLevelXp` (레벨 표는 레벨마다 필요한 양 그대로, 누적은 계산).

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

### 7.2 Economy — 파트 · 정산 · 저금통

#### PartService
[Economy/PartService.cs](../Scripts/Economy/PartService.cs)

- **역할**: 시간 흐름(하루 3파트) · 하루 끝 영수증 · 공과금 · 파산 (GDD 8.2). 씬에 하나 (`Site/Logistics`).
- **파트**: 하루 = 오전(1) → 오후(2) → 새벽(3), 파트마다 `partLengthSeconds`(180초), `Time.deltaTime`이라 팝업 · 일시정지 중엔 멈춤. **모든 파트에 하차 · 상차** — 정적 `InboundOpen` · `OutboundOpen` = 파트 0 · 진행 중(`IsRunning`), 튜토리얼만 하차 1 · 상차 2 파트로 나눔. 정차 트럭은 파트 · 하루가 바뀌어도 남음. 파트가 바뀌면 `OnShift`(교대 배너), `Part`를 `StaffService`가 구독해 근무 교대. `PartName(n)`, `PartsPerDay` 3, `Day` = 끝낸 하루 + 1.
- **하루 끝** (4 · 5): 새벽이 끝나면(`EndPart`) `BuildReceipt` → `OnSettlementReady`(영수증 팝업, 게임 멈춤) → [확인] `Confirm`. 계산 (순서 바뀜): 쓸 돈 = 지갑 → 공과금 먼저 = 밀린 금액 + 이자(`arrearsInterest` 1.5%) + 오늘 공과금(`utilityIntervalDays` 3일마다: 토지 = 열린 칸 × 30 · 전기 = 벨트 칸(길이 ÷ `beltTileLength` 1m 올림) × 5 · 수도 = 지금 알바 × 20), **부분 납부 없음** — 못 내면 전액 `Arrears`, 공과금 날이면 `Misses` +1 → 남은 돈으로 알바비(`StaffService.GetDayWage`, 고용 순서, 못 받으면 `Unpaid` + 1명당 `runawayFine`, M44-2 전엔 탈주) → 벌금(모자라면 `Arrears`에 더함, `Misses`는 안 늚). `Charge` = 공과금 + 벌금, `ChargePaid` = 둘 다 냄. `Confirm` = 미납 알바 `AddUnpaidStress`(최대치 × `StaffRules.unpaidStressRatio` 0.5, **탈주 없음** M44-2) · `StaffService.ResetDay` · `Wallet.SettleDay(남은 돈)` · 다음 날 오전. 딱지 `Tickets`는 연출만.
- **파산**: `Misses`가 `bankruptMisses`(3)이면 밀린 금액만큼 재화 음수 · 알바 모두 `Quit` · 불 꺼짐은 `DayLighting`이 `Bankrupt`를 보고 실내만 한 번에 (`SetBankrupt`는 상태만, 디버그 public). 파산 중엔 공과금 청구 없음. `Wallet.Cash` ≥ 0이 되면(구독) 불 복구. `Bankrupt` · `Arrears`.
- **튜토리얼 파트**: `BeginTutorialPart`(파트 0 → 1, `Tutorial`, 시계 안 흐름) · `ShiftTutorial`(1 → 2 + `OnShift`). 1파트 `EndPart` = 교대만, 2파트 `EndPart` = 튜토리얼 영수증(`Day` · 공과금에 안 셈) → [확인] → 1일 오전. `TutorialBoxes` 5(`임시`) → **8**(M46-11 — 튜토리얼 하차 트럭 상자 = 첫 상차 트럭 수), 정적 `TutorialPhase`. M46-11부터 튜토리얼 파트는 안 불림(튜토리얼은 파트 0으로 진행).
- **연결**: `Part` · `Remaining`(HUD 시계), `OnShift`, `CountShipment`(OutboundBay, 영수증 출고 줄), `LastSettlement` · `PiggyFullAmount`, `CurrentPartLength`(고용한 파트 시급 비율). 수치는 `EconomyConfig` '하루 · 고정지출 · 파산'.
- **새 물류센터** (GDD 8.2): `Partless`(= `FullMap.IsCenter()`)면 하루가 1파트로 쭉 흐른다(파트 길이 × 3). 끝나면 `EndDay` → `StaffService.PayWages` → 바로 다음 날(`OnNewDay`) → 끝난 날의 `SettlementResult`를 `OnSettlementReady`로(보기만, `Confirm`할 것 없음) — 교대 · 공과금 · 파산 없음. `ClockMinute` = HUD 시각(24시간), `ClockPhase` = 오전 · 오후 · 새벽 그림.
- **지출 기록**: `Wallet.Spent`를 받아 `Spends`(`SpendLedger`)에 날 · 종류마다 더한다. `Spent`의 `what`(산 것의 이름)은 `TrySpend`를 부르는 쪽이 넘기고 `QuickReceipt`가 쓴다.
- **주의**: 영수증 대기 중(`IsRunning = false`)엔 시간이 흐르지 않는다. 영수증은 `EndPart`에서 계산하고 [확인] 때 그대로 적용한다. 옛 남은 시간 보너스 · 파트 정산 · 미지급(밀린 시급) 규칙은 M26에서 삭제.

#### PiggyBankView
- **안내 말풍선**: `Start`에서 월드 캔버스 `PiggyHint`(스캔 말풍선 스프라이트 · 글꼴 `LogisticsConfig`, 꼬리 포함)를 만들고, 매 프레임 플레이어(`PlayerMover`, 없으면 30프레임마다 찾음)가 `hintRadius`(3m `임시`) 안 · 확장 발판이 있을 때만 켠다(0.2초 팝, 배율 0.015), 저금통 위 `hintHeight`(3 → 5.5m `임시` — 45° 시점에서 말풍선 아래 끝이 저금통(2.67m) · 금액 글자(3.1m) 위)에서 카메라를 봄. 글자 `hintText` 인스펙터.
- **다음 확장 필요 레벨**: 말풍선이 보일 때 `UpdateHintLevel`이 셋째 줄 "다음 확장 Lv.N"(M46-1부터 지금 레벨 + 1 — 레벨 = 장)을 붙인다 — 레벨 · 달성이 바뀔 때만 글자를 다시 짬, `EarnedReady`면 그 줄만 `levelReadyColor`(초록 `임시`) 리치 텍스트. 말풍선 560×160(3줄). 처음 만든 항상 뜨는 `PiggyLevel` 알약은 지움.
  - 벽보다 앞: `DrawOnTop` = Image는 `defaultMaterial`, TMP는 `fontSharedMaterial` 복사본에 `unity_GUIZTestMode` = Always(복사본은 `OnDestroy`에서 지움). 말풍선도 같음.

[Economy/PiggyBankView.cs](../Scripts/Economy/PiggyBankView.cs)

- **역할**: 사무실 투명 저금통 (사무실 모듈 안). `Wallet.Piggy`에 따라 지폐 층이 **3단계**(`piggyStepCount`)로 차오르고 — 가득 기준을 넘어도 돈은 계속 모이고 모양만 멈춤 —, 돈이 들어오면 통이 튄다. 정산 때 비워진다. 위 글자 = 저금통 금액.
- **동작**: `layers`(아래부터 `FillPivot/Layer1~3`, 층마다 `Papper_Money` 30개 → (D2): 층마다 합친 메시 `Bills` 1개, 프리팹 렌더러 94 → 7 — 에디터에서 한 번 합친 것이라 저금통 모델을 다시 가져오면 다시 합친다)가 있으면 단계만큼 층을 켜고 새 층은 팝. 없으면 옛 방식 — `fill`(피벗 바닥)의 y 크기. 유리통 위에 `Piggy_Bank` 모델(`PiggyTop`).

### 7.3 Contracts — 회사 입고

#### SpendLedger
[Economy/SpendLedger.cs](../Scripts/Economy/SpendLedger.cs)

- **역할**: 날마다 어디에 돈을 썼는지 (달력 · 지출 말풍선). 종류 = `Core.SpendKind`(시설 · 고용 · 일급 · 교육 · 수리), 보이는 순서 · 이름은 `Kinds` · `Label`.
- **주의**: 새 지출은 `Wallet.TrySpend(값, SpendKind)`로 종류를 넘긴다(안 넘기면 시설). 돌려줄 때는 `Wallet.Refund`. 세이브에는 없다 — `NewGame`이 저장을 하지 않아서.

#### ContractService
[Contracts/ContractService.cs](../Scripts/Contracts/ContractService.cs)

- **역할**: 회사 입고 상태 (GDD 6.2, 계약 삭제). 씬에 하나 (`Site/Logistics`). 이름은 그대로 둠.
- **동작**: `Start`에서 한 프레임 기다린 뒤 레벨을 구독해, 레벨 ≥ `UnlockLevel`인 회사를 `Contracted`(= 입고 중인 회사)에 넣고 `OnContracted`를 보낸다. `HasAnyContract`. 선반은 세우지 않는다 (구역 모듈의 `ShelfSlot`이 세움).
- **연결**: `InboundBay`(트럭), `OrderService`(`OnContracted` → 첫 주문), `PartService`(→ 1파트).
- **주의**: 임시 선반 생성은 M11-5(회사별 선반 모듈)에서 지운다.

#### ContractPC
[Contracts/ContractPC.cs](../Scripts/Contracts/ContractPC.cs) · [Contracts/IDeskScreen.cs](../Scripts/Contracts/IDeskScreen.cs)

- **역할**: 사무실 방 컴퓨터 게이지 존 (GDD 4.2, **M30-2 방마다 컴퓨터**). `room`(`ContractPopup.Desk`) = `Hr`(인사 담당실 `Module_HrRoom`의 `ClipboardDesk` → `고용 | 명부`) · `Office`(사무실 `Module_Office`의 `ComputerDesk`, `unlockLevel` 1(옛 3) → `설비 | 트럭 | 구역 | 벨트`) · `Boss`(사장실 `Module_BossRoom`의 `ComputerDesk` → `스탯`). 다 차면 `ContractPopup.Instance.Open(room)`. 나가면 게이지를 되돌린다. 옛 bool `deskB`(A · B책상) 삭제.
- **동작**: `unlockLevel`이 2 이상이고 레벨이 모자라면 `CanProgress`가 false이고 **자식(책상 모델 전부)을 숨긴다**. 레벨이 되면 보이게 하고 `FacilityPop`으로 올라온다.
- **방 구성**: 사장실 = 컴퓨터 + 확장 저금통(`PiggyBankView`, 장 확장 발판이 그 앞), 사무실 = 컴퓨터 + 꾸미기(`Decor`), 인사 담당실 = 클립보드 책상 + `StaffSpawnPoint`(새 알바가 여기서 나옴). 세 프리팹은 `Module_Office` 복사본에서 필요 없는 것을 지운 것. **벽**: 세 프리팹 자식 `Walls` = 모서리 `Wall_curve_S` 4 · 변 `Wall_S`(1.5m, 길이 맞춰 줄임) · 앞(−z) 가운데 `Wall_door`, M_Prop. (D2): `OfficeWalls` 메뉴로 방마다 다른 벽(OPS = `Wall`, DEV = `Wall_S`, HR = `Wall_L` + 같은 크기 `_curve`), 문 뺀 조각에 `BoxCollider`(막힘), 문 위 방 이름 `RoomLabel`.
- **모델**: 세 방 책상(`OfficeComputer` · `BossComputer` · `HrDesk`)의 `Computer` = 새 `Prop_2/Computer_Office`(재질 `M_Prop2`, 모니터 · 키보드 한 덩어리, 책상 가운데 · 의자 쪽을 봄). 화면 판 `Screen`(Quad)을 새 모니터에 맞춤 (인사실은 화면 판 없음 그대로).
- **주의**: 사무실 모듈 프리팹 안에 있으므로 팝업을 직접 참조하지 않고 주입받은 `IDeskScreen`으로 연다. 클래스 이름은 옛 사장실 책상 그대로. `StandardModules`(Rebuild Standard Modules)는 아직 책상 1개만 만든다 — 프리팹은 손으로 고친 것.

### 7.4 Orders — 출고 주문

#### Order
[Orders/Order.cs](../Scripts/Orders/Order.cs)

- **역할**: 주문 1건 = 상차 트럭 1대 (MonoBehaviour 아님). 번호, 색 줄(`OrderLine`: 회사(색) · 품목 · 수량 · 실은 수, 1~2줄), 상태(`OrderState`: Arriving → Docked → Departed).
- **동작**: `TryLoad(item)`(1개 실음, `Changed` 알림), `GetRemaining(item)`, `IsFulfilled`, `LoadedCount`, `GetReward`(= 줄마다 실린 수 × 그 색 단가의 합).
- **주의**: 상태는 `OrderService`만 바꾼다 (`SetState`는 internal).

#### OrderService
[Orders/OrderService.cs](../Scripts/Orders/OrderService.cs)

- **역할**: 상차 트럭 주문 (GDD 7.5, 8.2). 주문서 큐 · 생성 간격은 없다. 씬에 하나 (`Site/Logistics`).
- **동작**:

  - 생성: `CreateForTruck` — 상차 칸이 비면 `OutboundBay`가 매 프레임 부른다. **선반에 주문 수량만큼 있을 때만** 주문을 만들고 아니면 null (GDD 7.5). 합계 = `OrderRules.RollQuantity`(3~6)를 `pendingQuantity`에 한 번 뽑아 두고 주문이 생길 때까지 그대로. 후보 색 = `ShelfFree(item)` > 0 (선반 · 랙 수 + 상차로 들고 가는 수 − 출발 안 한 주문들의 남은 수). 1색만 — 그 색만으로 수량을 채울 수 있는 색 중 가중치, `CanCreateForTruck`도 한 색 최대 여유로 봄. 옛 `CanRequest` · '갈색 기본'은 삭제. 첫 주문(`firstOrderMade` 전)만 합계를 선반 여유 합으로 줄인다 (튜토리얼 7단계).

  - `CanCreateForTruck`: 만들지 않고 '지금 새 트럭이 올 수 있나'만 (선반 여유 합 ≥ `pendingQuantity`, 첫 주문은 > 0) — `WorkCheck.CanLoad`가 쓴다.

  - 진행: `MarkDocked` → `Complete`(빼고 보상 금액 반환, 출고 XP 없음).

  - 래핑 박스 (N5): `CountWrapFits`(정차 트럭들이 받을 수) · `GetWrapDemand`(더 가져와도 되는 수) · `ReserveWraps`. `GetDemand`는 실을 수 있는 래핑 박스 × 4를 뺀다.

  - 수요: `GetDemand(item)` = Docked 주문의 남은 수 − 선반에서 꺼내 들고 있는 수 − 예약 수.

  - 예약: `Reserve` / `Unreserve` — M6 알바가 작업을 고를 때 쓴다.

- **연결**: `OnRemoved` → `PartService`(출발 대수). `OutboundBay`, `ShelfZone`, `StaffWorker`가 읽는다.

#### BigOrder
[Orders/BigOrder.cs](../Scripts/Orders/BigOrder.cs)

- **역할**: 성 맵 큰 주문 — 다음에 비는 상차 칸을 맡아 두고 30초 전에 알린 뒤 1.6배 트럭이 2배 수량을 90초 동안 받는다. 다 실으면 값 1.5배 + 대방출 게이지 가득, 못 채우면 실은 만큼만 (벌 없음).
- **동작**: 상차 칸이 비면 `OutboundBay`가 `Holds`를 묻고, 맡은 칸이면 `Take`가 주문을 줄 때까지 기다린다. `Expired`면 덜 채워도 떠난다. 알림 카드(누르면 그 칸으로) · 경광등 · 바닥 테두리(`StorageGauge`). Ticker로 돈다.
- **연결**: `CannonShow`가 붙이고 주입(`CannonShow.BigOrder`, R15 — 원본 정적 Instance). `OrderService.BigQuantity`(성 단계 기준 수량), `CameraRig` · `Warehouse` · `GameManager`. 시간은 `BigOrder` 상수 `임시`.
- **주의**: 남은 상자를 든 상차 알바는 받을 트럭이 없으면 적재함에 되돌린다(`ShelfZone`).

### 7.5 Offline — 오프라인 수익

#### OfflineRewardService
[Offline/OfflineRewardService.cs](../Scripts/Offline/OfflineRewardService.cs)

- **시험 씬 제외**: 씬에 `GameSave`가 없으면(TycoonTest · GameVertical) 만들지 않는다 — 시험 알바 100명이 Game의 부재중 정산으로 새던 것.
- **역할**: 오프라인 수익 (GDD 8.5). 종료 상태를 저장하고, 돌아오면 `알바 몫 − 월급`을 보유 재화에 바로 넣는다 (`Wallet.Add`).
- **동작**: 씬에 두지 않는다 — `GameLifetimeScope`가 `CreateFor(scene)`로 만들어 등록한다. 받는 쪽은 `[Inject]`. `OnApplicationPause(true)` · `OnApplicationQuit` → `SaveSnapshot`(현재 알바 명단으로 하루 수익 · 하루 월급 + 종료 시각 + 모드, PlayerPrefs `APC.Offline.Snapshot` JSON). `Start` · `OnApplicationPause(false)` → `ClaimAsync`(스냅샷의 모드 시계로 지금 시각 → `OfflineFormula` → 스냅샷 삭제 → 지급 → `OnGranted`). 모드는 PlayerPrefs `APC.Offline.Mode`에 기억.
- **연결**: `EconomyConfig` '오프라인 수익'(`offlineMaxHours` 5 · `offlineMinSeconds` 60 · `offlineIncomePerStat` 10 — 2026-12-02부터 안 씀, 임시 이윤율은 `OfflineRewardService.TempProfitRate` 0.5 · `offlineTimeUrl`), `StaffRules.GetWage`, `StaffService.Workers`. `OnGranted`는 복귀 팝업이 구독할 자리 (팝업은 아직 없음, 로그 `[Offline] 정산 …`).
- **주의**: 스냅샷은 지급 **전에** 지워 두 번 받지 않는다. 2번은 서버 시각이 없으면 종료 상태를 저장하지 않고, 복귀 때 못 받으면 스냅샷을 남겨 다음 복귀 때 다시 시도(그사이 다시 종료하면 덮어씀). Windows 빌드는 `runInBackground`라 포커스를 잃어도 Pause가 오지 않는다 — PC에선 종료 → 재실행 경로와 디버그로 테스트. 에디터는 Play 정지 = Quit라 다음 Play에서 정산된다.

#### OfflineClocks
[Offline/OfflineClocks.cs](../Scripts/Offline/OfflineClocks.cs)

- **역할**: `IOfflineClock` — `DeviceClock`(1번, 기기 시계) · `HttpDateClock`(2번, 임시 서버 시계).
- **동작**: `HttpDateClock`은 `offlineTimeUrl`에 HEAD 요청(5초 제한) → `Date` 헤더 + 응답 시간 절반. 받은 시각을 `realtimeSinceStartup`에 묶어 `TryGetNow`(종료 저장용, 네트워크 없음)를 만든다 — 실행 중 기기 시계를 바꿔도 틀어지지 않음.
- **주의**: 정밀도 ±1초. 뒤끝 `GetServerTime` · Firebase로 바꿀 때 이 클래스만 교체한다.

### 7.6 Controls — 입력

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

- **새 물류센터 (N3-2, GDD 10.3)**: 작업 존 대신 **건물 몸체**(`CenterRules.BodyOf`)에 놓는다. `BuildingAt` → `StaffService.AssignTo(worker, 건물)`, 직무는 `StaffService.RoleAt(id)`. 빈자리(`FreeSeats`)가 있는 건물만 노랑. 모형 속에 놓으면 `StaffNav.TrySnap`(반경 8m)으로 옆 바닥에 세운다.
- **주차 지게차에 놓기 — 바뀜**: 지게차 직무 대신 **열쇠**(`StaffService.ToggleKey`, 직무 그대로). `CanBoardForklift` = 지금 보관 · 상차 + 열쇠 없음 + 빈 열쇠. 머리 위 글 `지게차 열쇠`.
- **화면 가장자리 이동**: `Track`이 매 프레임 `CameraRig.DragEdgePan(손가락)`, 놓기 · 취소 때 `EndDragPan`. CameraRig: 띠 `EdgeBand` 0.12 · 속도 `EdgePanSpeed` 18m/s(× 거리 ÷ 기본 거리), 끄는 동안 추적 멈춤(`dragPan`), 미는 쪽 화면 끝 바닥이 `SiteGrid.TryGetOpenRect` + 반 칸(`CellSize` × 0.5)을 넘지 않게 축마다 자름. 밀었으면 놓을 때 `ReturnToFollow`(추적 모드만). 벨트 끌어 그리기(위에서 보기)도 같은 함수를 쓴다.
- **되살림**: 명부 배치와 **함께** 쓴다. 놓으면 직무를 `StaffService.Assign`(명부와 같은 길 — 명부 갱신 · 빈 지게차 확인 · `Assigned` +1)으로 바꾸고, 못 바꾸거나(잠김 · 빈 지게차 없음) 작업 존이 아니면 제자리. 같은 직무 존에 놓으면 그 자리에서 다시 판단. `FloatingJoystick` · `CameraRig`의 손가락 양보(`ClaimsPointer`)도 되살림. 옛 정적 `StaffDragger.Assigned`는 없음(`StaffService.Assigned`).
- **손가락 = 놓을 자리, 알바는 살짝 위**: `lastGround` = 손가락 광선이 바닥(y 0)과 만나는 점 — 놓을 존 판정 · 놓을 때 내려놓는 자리. 끄는 알바 발은 화면에서 `LiftPx` 90(1920 기준) 위, 크기 110%(`StaffWorker.BeginDrag`, `EndDrag`가 되돌림). 링 · 이름표는 `NewGame`의 `StaffDragUI/Canvas`에 꺼진 채 있고, 없는 씬은 코드가 만든다. 끄는 동안 `ShowDropTarget`: `RoleFor` + 지게차(`CanBoardForklift` · `ForkliftYard.CanBoard`)로 바뀔 직무가 있고 놓을 수 있으면(`CanTake` — 같은 직무거나 빈자리) 머리 위(발 + `HeadHeight` 3.2m, 크기 `RoleFontPx` 72) 초록 이름표(`HireCard.RoleName`, 폰트 `TmoneyRoundWindExtraBold SDF`를 불러온 폰트에서 찾음, 없으면 기본 폰트 굵게), 없으면 숨김. 노란 링은 꾹 누를 때만. 값 `임시`.
- **놓을 수 있는 자리**: `ShowDropTarget` → `ShowDropZones` — `RoleFor`가 있는 `InteractionZone.Active`의 `WorldRect` 전부 + 탈 수 있는 주차 지게차(`ForkliftYard.BoardRects`)를 `FloorMarks`에 매 프레임 다시 그림(`CanTake`인 직무만, 초록 — `lastGround`가 든 곳은 `HoverColor`로 더 진하게), 놓일 지점 = `DecalBatch.AddRing` 원판(놓을 수 있을 때만). 둘 다 `PullToCamera`만큼 당겨 높은 선반 뒤도 보임. `TruckPickupZone`은 팔레트 존 안이라 안 그림. 놓기 · 취소 때 `HideDropZones`.
- **선반보다 앞**: `DragTo`에 넘기는 자리를 카메라 쪽으로 `PullToCamera` 30m 당긴다 — 벽 · 선반(12.55m) · 용량 글자보다 앞. 직교 카메라라 화면 자리는 같고, 놓을 자리 `lastGround`는 당기기 전 값.
- **역할**: 알바 끌어다 배치 (엑셀 '배치'). 게임 화면에서 알바(화면 위치 60px 안)를 누르면 잡아 끌고, 놓은 자리의 존으로 직무를 바꾼다. **꾹 누르기 0.35초**로 잡는다 — 누르는 동안 알바 머리 위 노란 링이 참(코드로 그린 고리, 화면 오버레이 캔버스), 20px 넘게 움직이거나 떼면 취소(손가락은 그동안 차지하지 않아 화면 이동 · 조이스틱이 씀), 다 차면 손가락을 차지하고 `FloatingJoystick`은 그 손가락을 놓는다. 값 `임시`. 작업 자리에 놓을 때마다 정적 `Assigned` +1 (튜토리얼 끝 단계).
- **동작**: `PointerInput` Began → 가장 가까운 알바 `BeginDrag`(일 멈춤 · 예약 풀기) → 손가락 아래 바닥(y = 0 평면)으로 `DragTo`(= `Warp`) → 손을 떼면 `InteractionZone.FindAt`으로 존을 찾아 `RoleFor` → `EndDrag` → `StaffService.Assign`. 존이 아니면 제자리 · 직무 그대로. 팝업 등으로 입력이 막히면 취소.
- **직무 매핑**: 하차 팔레트(`Pallet`) · 트럭 옆(`TruckPickupZone`) = 하차, 작업대(`Scan`) · 벨트 스캔 구역 = 스캔, 색 라인(`Sorted`) = 운반, 일반 선반 · 트럭 적재 = 상차(옛: 선반 = 운반, 중간 공간 `Loading` = 상차), D 랙 = 지게차(열렸을 때).
- **연결**: `NewGame`은 씬의 `StaffDragUI`를 쓴다(`Awake`가 `instance`를 잡아 새로 안 만듦). 그 밖에 GameManager가 있는 씬이 열리면 스스로 생김(`Bootstrap` + `SceneManager.sceneLoaded` — 씬을 다시 열어도(세이브 지우고 다시 시작) 다시 생김). `[DefaultExecutionOrder(-50)]` — 같은 프레임에 조이스틱보다 먼저 손가락을 잡고, `FloatingJoystick`은 `ClaimsPointer`인 손가락을 건너뛴다.
- **주의**: 근무 파트는 바꾸지 않음(지금 근무 중인 알바만 잡힘). 대기실(Idle) 알바도 잡아서 작업 존에 놓으면 그 직무로. 존 종류를 새로 만들면 `RoleFor`에 넣어야 놓을 자리로 보인다.

#### FloatingJoystick
[Controls/FloatingJoystick.cs](../Scripts/Controls/FloatingJoystick.cs)

- **역할**: UI가 아닌 곳을 누르면 그 자리에 나타나는 조이스틱. `Value`(크기 0~1)를 낸다.
- **동작**: 누른 포인터 id를 붙잡고 따라간다. 반경은 1920×1080 기준 px(`joystickRadius`). 입력이 막힌 상태이거나 `InputEnabled = false`(자유 카메라)면 놓는다. `areaHeight`(캔버스 단위, 0 = 전체)를 넣으면 화면 아래 그 높이 안을 눌러야 나타난다 — 잡은 뒤에는 밖으로 끌어도 유지. `NewGame` = 640.

### 7.7 Cameras — 카메라

#### CameraRig
[Cameras/CameraRig.cs](../Scripts/Cameras/CameraRig.cs)

- **역할**: 쿼터뷰 카메라. `Main Camera`에 붙는다. 자유 카메라 화면 이동은 알바를 잡은 손가락(`StaffDragger.ClaimsPointer`)을 쓰지 않는다 — 카메라 모드에서 알바 끌기와 화면 이동이 같이 되던 것.
- **앞면 −50m**: 직교일 때 `nearClipPlane` = `OrthographicNear`(−50) — 카메라보다 앞 · 위로 나온 높은 선반이 잘려 검은 속이 보이던 것. `StaffDragger.PullToCamera`가 카메라 뒤까지 당기므로 짝.
- **동작**:

  - **추적 모드**: 초점이 플레이어를 `SmoothDamp`로 따라가고, 카메라는 초점에서 `pitch` · `yaw` · 거리만큼 떨어진다.

  - **튜토리얼 강조**: `Spotlight(point, zoom, duration)` = 초점을 대상으로 · 거리를 기본 × zoom으로 (unscaled, 멈춘 시간에도), 그동안 추적 안 함. `EndSpotlight` = 추적 복귀 (`ReturnToFollow`도 unscaled).

  - **자유 모드**: 한 손가락 드래그로 이동(손가락 아래 바닥 지점이 따라오게), 두 손가락 핀치나 마우스 휠로 줌.

  - 추적으로 돌아갈 때는 0.4초 동안 부드럽게 복귀한다. 알바 지켜보기를 그만두면(`Watch(null)`, 명찰 닫힘) 자유 모드였어도 추적으로 돌아온다.

- **주의**: `[ExecuteAlways]` — Play 전에도 config대로 플레이어를 비춘다. 값이 같으면 Transform을 건드리지 않아 씬이 수정된 것으로 표시되지 않는다. 조이스틱 방향 변환용 `Yaw`를 `PlayerMover`에 제공한다.
- **가상 빛** (최적화 2차 4.1): 씬 방향광의 색 × 세기(`.linear`) · 방향을 전역 `_APC_LightColor` · `_APC_ShadeDir`로 넣는다(Play 전에도, 시점 회전 `Quarter` 때 방향 다시) — `APC/Flat`(`_LAMBERT`) · `APC/Toon`이 읽는다. Play 중엔 방향광 컴포넌트를 **끈다**(어떤 셰이더도 안 읽음, 씬 파일은 그대로 — `BakedShadows`는 방향만 읽음).

### 7.8 Characters — 플레이어

#### PlayerMover
[Characters/PlayerMover.cs](../Scripts/Characters/PlayerMover.cs)

- **역할**: 조이스틱 입력으로 플레이어(CharacterController)를 움직인다.
- **동작**: 속도 = 입력 크기 × `PlayerUpgrades.MoveSpeed`(기본 `PlayerConfig.moveSpeed`), 방향은 카메라 Yaw 기준. 이동 전에 `ClampToSite`가 다음 위치가 열린 칸 안인지 확인하고, 막히면 X축 또는 Z축 한쪽으로만 움직여 벽을 따라 미끄러진다. 중력 처리 포함.
- **든 물건 벽 뚫림 막기**: 빈손이면 반지름 = 몸(`controller.radius` 0.4). 상자를 들었거나 도구가 켜져 있으면 반지름 = `CarryReach`(든 상자 · `PlayerSetup.ToolRenderers`의 렌더러 로컬 경계 꼭짓점 중 몸 중심에서 수평으로 가장 먼 거리 — 맨손 3개 0.78 · 구루마 1.52 · 롤테이너 1.32m) + `PlayerConfig.wallClearance`(0.25, 벽 조각이 경계 안쪽으로 들어온 두께). 방향 없는 원이라 벽 앞에서 돌아도 안 뚫린다. 이미 그 안쪽이면(벽 옆에서 집음 · 업그레이드) 0.05m씩 줄여 지금 여유를 찾고 그보다 더 다가가지 못하게만 막는다 (+0.01로 재서 프레임마다 밀려들지 않음).
- **벽 거리 기반**: 벽은 콜라이더 없이 이 거리 검사로만 막는다(물리 부하 없음). ① 맨손도 반지름 = 몸 0.4 + `wallClearance` 0.25 — 몸이 벽에 파묻히던 것. ② `KeepOffWalls(이동 전 위치)`: `controller.Move` 뒤 이번 프레임 벽 거리(`wallRadius`)를 어기면(이동 전엔 지켰을 때만) 수평 위치를 이동 전으로 되돌린다(CharacterController 껐다 켬) — 벽 근처 소품 BoxCollider(정수기 · 소파 등)에 비비면 CharacterController가 옆으로 밀어 벽을 넘던 것.
- **주의**: 몸이 이미 칸 밖에 있으면(순간이동 등) 돌아올 수 있게 막지 않는다. 상자가 날아오는 중(점프 연출)에는 아직 몸 가까이에 있어 덜 막는다. 알바(네비메시)는 해당 없음. `MoveAmount` · `IsRunning`은 애니메이션용이다.

#### PlayerSetup
[Characters/PlayerSetup.cs](../Scripts/Characters/PlayerSetup.cs)

- **역할**: `PlayerConfig` 값을 `CarryStack`(최대 적재 = `PlayerUpgrades.Capacity`, 단계가 오르면 다시 넣음)과 `Interactor`(집기 간격, 대기 시간)에 넣는다. 알바는 `StaffWorker`가 같은 컴포넌트에 스탯 기반 값을 넣는다.
- **동작**: **M32-1부터 카트 밀기 삭제** — `tools`(씬 Player `Tools/Wagon` · `Tools/Rolltainer`)는 Start에서 늘 끄고, `PushTool` 0 · 손 앵커 · `ToolRenderers` 빈 배열. 단계가 오르면 `CarryStack.SetCapacity`만 다시 넣는다. `ToolShadow` · 도구 모델은 안 쓰지만 남아 있음.

#### CharacterAnimator
[Characters/CharacterAnimator.cs](../Scripts/Characters/CharacterAnimator.cs)

- **역할**: 캐릭터 모델 애니 (플레이어 = Animator, 알바 · 역원 · 조 대원 = 구운 애니 `BoneSkin`). 상태 = 빈손 `idle` / `walk`, 맨손으로 들기 `carry_idle` / `carry_move`, 밀기 도구(`UsePush`) `idle` / `push` (서기 / 걷기).
- **박자**: `Stride`(초) 지점부터 클립을 튼다. `StaffWorker`가 알바마다 0 ~ 1초로 무작위 — 여럿이 걸어도 발이 안 맞는다. 본 베이킹(`BoneSkin.Play`)도 같다.
- **지게차**: `UseRiding`이면 늘 `riding` (컨트롤러 상태는 `CharacterArt.PrepareAssets`가 더함).
- **잡혀 끌림**: `UseHandling`이면 늘 `handling` — 다른 모든 상태보다 먼저. `StaffWorker.BeginDrag` · `EndDrag`가 켜고 끈다. 지게차 탄 알바는 안 켬(탄 모습 그대로).
- **수리**: `UsePacking`이면 `packing`(컨트롤러 상태 추가) — `handling` 다음, `riding`보다 먼저. `StorageRepair`가 켜고 끈다.
- **지붕 자르기**: `UseRiding` 동안 자식 SkinnedMeshRenderer 전부에 MPB `_ClipY` = 내 높이 + `RoofClipHeight` 1.66m `임시`(지게차 지붕 1.77) — `APC/Toon`이 그보다 높은 정점을 그 높이로 눌러(외곽선 · 그림자 포함) 지붕 위 머리 · 코스튬이 안 보임. 안 탈 때 100000. 값이 바뀔 때만 넣고, 한 번도 안 탄 캐릭터는 건너뜀.
- **패킹**: 멈춰 있고 `Interactor.CurrentZone`이 `RepackTable`이며 그 테이블이 `IsTicking`(게이지를 채우는 중)이면 `packing`(루프, `Character.controller`에 MCP로 더함). 컨트롤러에 상태가 없으면 건너뜀(`HasState`).
- **밀기 애니**: `PushTool`(`PlayerSetup`이 적재 도구 단계로 넣음) 1 = `push_wagon_idle` / `push_wagon`, 2 = `push_rolltainer_idle` / `push_rolltainer`.
- **동작**: `LateUpdate`에서 위치 변화로 실제 속도를 재고(`moveThreshold` 0.15 m/s), 상태가 바뀔 때만 `CrossFadeInFixedTime`(0.12초). Animator는 자식 중 켜진 모델의 것을 찾는다 (알바 모델 교체 대응). `Time.deltaTime` 0(팝업 멈춤)이면 그대로.
- **연결**: `stack`(`CarryStack`), 컨트롤러 `Assets/Art/Model/Ani/Character.controller`(상태 이름 = 클립 이름). 만들기는 `CharacterArt`(에디터).

### 7.9 Interaction — 상호작용 존

#### Interactor
[Interaction/Interactor.cs](../Scripts/Interaction/Interactor.cs)

- **역할**: 존과 상호작용하는 주체 (플레이어, 알바). [3.1](#31-한-프레임의-상호작용)의 흐름을 실행한다.
- **동작**: 멈춤은 **위치 변화**로 판단하므로 조이스틱이든 네비메시든 같은 규칙이 적용된다. `IsStill`(이번 프레임 멈춤), `IsReady`(대기 시간 이상 멈춤), `ReadyProgress`(0~1, 바닥 색 표시용). 상호작용 조건이 깨지면 `TransferTimer`를 간격만큼 채워 둬서, 다시 시작할 때 첫 1개는 바로 옮긴다. 지금 존 = `InteractionZone.FindAt`, 단 알바(`RestrictToTarget`)는 `Target`이 그 자리를 덮으면 `Target` 먼저 (존이 겹친 곳의 작업 자리에서 이웃 선반 존에 잡혀 영영 못 내려놓았음).
- **연결**: `CarryStack` 참조 필요. `Registry<Interactor>`로 모든 interactor를 셀 수 있다.
- **플레이어 규칙** (`ConfigureRules(taskLock, switchCooldown)`, PlayerSetup이 켬, 알바는 끔):

  - `Worked`(event) · `NotifyWork(n)`: 일 1번(`NotifyTransfer` 집기 · 내려놓기 = 1, 스캔 자리 · 선반 검수가 상자 수만큼 부름) — 알바 스트레스. 스트레스가 시간으로 바뀌어 지금은 구독하는 곳 없음(M45에서 스캔 · 검수와 함께 정리).

  - `Accuracy`: 스캔 정확도 % — 플레이어 100, 알바는 `StaffWorker.Setup`이 스탯 정확도로. 스캔 자리가 `RevealUnsorted` · `RevealOne`에 넘긴다.

  - `CanTransfer(drop)` / `NotifyTransfer(drop)`: 내려놓기 ↔ 집기를 바꿀 때 `switchCooldown`(0.5초) 동안 막는다.

  - `CanPickOrigin(origin)`: **작업 고정** — 들고 있는 화물이 모두 그 출처일 때만 더 집는다 (손이 비면 무엇이든).

- **알바 규칙** (알바는 `ConfigureRules`를 부르지 않는다):

  - `RestrictToTarget` + `Target`: `Target` 존에서만 상호작용한다. 지나가거나 기다리다 걸린 다른 존은 무시하고 바닥 색도 밝히지 않는다.

  - `AllowDrop` / `AllowPick`: 작업 종류에 맞춰 끈다 (예: 하차 알바는 팔레트에서 집지 않음). `CanTransfer`에서 확인한다.

  - `OwnReservation` · `Reserved(존, 품목)`: 알바가 그 존에 잡아 둔 예약 수(트럭 예약은 품목 무관, 대상 존이 아니면 0). 존(`ShelfZone` · `TruckPickupZone` · `StorageZone`)이 내줄 때 남의 예약만 빼도록 더한다. 플레이어는 null → 0.

#### FloorMarks
[Interaction/FloorMarks.cs](../Scripts/Interaction/FloorMarks.cs)

- **역할**: 바닥 사각 표시(옅은 칠 + 진한 테두리) 메시 하나. 선반 상호작용 자리 · 알바를 끄는 동안 놓을 자리.
- **동작**: `Create(부모)` → `Clear` · `Add(Rect, 색, 칠 진하기)` · `Apply`. 사각형은 부모 로컬 XZ, 높이 0.06m. 재질 = `LogisticsConfig.BeltOverlayMaterial`(정점 색).
- **연결**: `ShelfZone`(한 번 그림), `StaffDragger`(끄는 동안 매 프레임).

#### InteractionZone (추상)
[Interaction/InteractionZone.cs](../Scripts/Interaction/InteractionZone.cs)

- **역할**: 모든 존의 바탕. 영역(`size`, 루트 기준 XZ 사각형), 안에 있는 interactor 목록, 바닥 색 표시, 작업 지점(`Slots`, 자식 `WorkSlot`). `Active`로 켜진 모든 존을 본다.
- **동작**: `FindAt(위치)`는 등록된 존을 순서대로 보고 처음 맞는 것을 돌려준다 — 존 바닥 사각형(`WorldRect`)을 프레임마다 한 번 계산해 두고 비교 (사람마다 `InverseTransformPoint`면 알바 100명 × 존 193개 = 5ms). 존이 켜지고 꺼지면 다시 계산. `Active`(List) · `Slots`(배열)는 foreach 박싱을 없애려고 구체 타입 — 읽기만 한다. 바닥 색은 `FloorProgress`에 따라 idle → active로 바뀐다 (`MaterialPropertyBlock`으로 재질 복사 없이).
- **하위 클래스가 정하는 것**: `Tick`(필수), `WaitsForReadyDelay`, `TicksWhileMoving`(true면 멈추지 않아도 Tick — 쓰레기장), `FloorProgress`, `OnEnter`/`OnExit`.
- **겹침 확인**: `WorldRect`(바닥 사각형), `AnyOverlap(rect)`(어떤 존과든 겹치나 — 나중에 놓는 패드 자리 찾기), `FootprintRect(transform, half)`(로컬 사각형 → 월드).
- **주의**: 루트 크기(scale)는 1로 둔다. `OnEnable`/`OnDisable`/`Update`를 덮어쓸 때는 `base.` 호출을 잊지 않는다.
- **바닥 판 없음**: 확장 패드 말고는 `floor`가 비어 있고(판 · 바닥 글자 · 바닥 게이지 삭제) 영역은 **에디터 기즈모**(노란 선 상자, `OnDrawGizmos`)로만 보인다. `BuildKit.Zone`도 구매 패드에만 판 · 글자를 만든다.

#### CargoZone (추상)
[Interaction/CargoZone.cs](../Scripts/Interaction/CargoZone.cs)

- **역할**: 화물을 간격마다 1개씩 옮기는 존. **내려놓기가 집기보다 우선**이다.
- **하위 클래스가 정하는 것**: `CanReceive`(받을 수 있나) / `Receive`(받아서 보관) / `TryGive`(줄 화물 꺼내기) / **`GiveOrigin`(주는 화물의 출처 — 작업 고정 확인용, 주는 존은 꼭 지정)**. 받기만 하는 존은 `TryGive`를, 주기만 하는 존은 `CanReceive`를 덮어쓰지 않으면 된다.
- **되돌려놓기 핑퐁 막기**: `TryTransfer` — 이 칸에서 집은 뒤(`Interactor.PickedHere`)에는 `GiveOrigin` 상자를 다시 내려놓지 않고, 되돌려 놓은 뒤(`ReturnedHere`)에는 다시 집지 않는다. 두 표시는 `Interactor.SetZone`에서 다른 칸으로 옮길 때 지운다. 되돌려 받는 조건은 `StorageZone` · `ShelfZone.CanReceive`(플레이어만, `Cargo.TakenFrom`이 그 팔레트 · 선반).
- **플레이어 규칙**: 내려놓기 · 집기 전에 `Interactor.CanTransfer`(전환 쿨타임), 집기 전에 `Interactor.CanPickOrigin(GiveOrigin)`(작업 고정)을 확인한다. 쓰레기는 Origin `Trash`라 작업 고정으로 상자와 섞이지 않는다.
- **`IgnoresCarryCapacity`**: true면 적재 수(손 3 · 구루마 8 …)를 넘어서도 준다 — 상한은 `TryGive`가 정함 (쓰레기 출력 = `trashCarryMax` 12). `CarryStack.TryAdd(cargo, ignoreCapacity)`.
- **알바 판단용**: `CanReceiveAny(who)`(들고 있는 것 중 받을 것이 있나), `virtual HasCargoFor(who)`(줄 것이 있나 — 꺼내지 않고 확인만). 하위 클래스는 `HasCargoFor`를 구현한다.
- **알림**: 화물을 들고 하나도 못 내려놓으면 `virtual OnNothingDropped(who)`를 부른다. `Notice(who, template, position, text)` = 플레이어만(`RestrictToTarget`이 아닐 때), 존마다 1.5초에 한 번 `FloatingNotice`.
- **주의**: `Receive`에서는 화물이 이미 스택에서 빠진 상태다. 날아가는 연출은 받는 쪽(`CargoPile.Add`, `CarryStack.TryAdd`)이 한다.

#### WorkSlot
[Interaction/WorkSlot.cs](../Scripts/Interaction/WorkSlot.cs)

- **역할**: 알바 **서는 위치 후보** (예약 삭제). 존 프리팹 안에 1~5개 둔다. 알바는 후보 중 다른 알바가 `standSpacing` 안에 가장 적은 곳(같으면 가까운 곳)에 서고, 모두 차 있으면 존 안에서 비켜 선다 (`StaffWorker.ChooseStand`). 자리가 없다고 일을 못 하지 않는다 ([GDD 10.4](GDD.md#114-작업-ai-상태-머신-1순위)).
- **동작**: 데이터 없음 — 위치만. 화면에는 보이지 않고 Scene 뷰 기즈모로만 보인다. 재포장 테이블 1명 제한은 `RepackTable.TryClaim`이 한다.
- **연결**: `InteractionZone.Slots`로 찾는다. `StaffWorker`가 쓴다. 기본 배치는 `StandardModules.WorkSlots(zone, offsets)`.
- **주의**: 존 사각형 안에 둬야 한다 (알바가 서면 그 존이 잡히도록). 플레이어는 슬롯과 무관하다.

#### GaugeZone (추상)
[Interaction/GaugeZone.cs](../Scripts/Interaction/GaugeZone.cs)

- **역할**: 멈춰 있으면 게이지가 차고, 다 차면 `OnCompleted`를 한 번 부르는 존. 사장실 책상, 구매 패드가 상속한다.
- **동작**: `Progress`(0~1). 움직이거나 나가면 멈추고 진행도는 유지된다. 처음부터 다시 하려면 `ResetGauge`.
- **덮어쓸 수 있는 것**: `Advance`(진행 계산 — 구매 패드는 넣은 돈만큼 진행), `CanProgress`, `Duration`(코드에서 config 값으로 설정).
- **주의**: 다 찬 뒤에는 `ResetGauge` 전까지 다시 완료되지 않는다. `ContractPC`는 `OnExit`에서 되돌려, 존을 나갔다 들어오면 다시 열린다. 여럿이 서 있어도 **한 프레임에 한 번만** 진행한다 (`lastTickFrame`, 플레이어 + 알바 = 1배).

#### PurchasePad (추상)
[Interaction/PurchasePad.cs](../Scripts/Interaction/PurchasePad.cs)

- **역할**: 구매 패드의 바탕 (GDD 4.4). 하위 클래스: `ExpansionPad`(모듈 해금 발판). `GaugeZone`을 상속해 **진행도 = 낸 금액 / 비용**으로 바꾼 것.
- **동작**: 멈춰 서 있으면 `비용 × deltaTime / padFillDuration(1.5초)`씩 `Wallet.SpendUpTo`로 낸다. 모자라면 가진 만큼만 내고 멈추며 낸 금액은 유지된다. 다 차면 `OnPurchased` → XP(`xpPurchase` +3) → 작아지며 사라짐. 남은 금액은 `costLabel`에 표시. 돈이 들어가는 동안 `moneyInterval`(0.07초)마다 `bounceTarget`(UnlockBox)이 통통 튀고 몸에서 `moneyPrefab`(CashBundle)이 포물선으로 박스에 빨려 들어간다 (날아간 다발은 Destroy).
- **하위 클래스가 정하는 것**: `SetupPad(이름, 비용)` 호출, `OnPurchased`(시설 생성 · 해금 등).
- **주의**: `CashCollector`가 있는 대상(플레이어)만 돈을 낸다. 업그레이드 · 시설 구매 패드도 이걸 상속한다.

#### GaugeRingView
[Interaction/GaugeRingView.cs](../Scripts/Interaction/GaugeRingView.cs)

- **역할**: 게이지 존 바닥의 원형 게이지. `Progress`를 구독해 Image `fillAmount`에 반영한다. `BuildKit.GaugeRing`이 만든다. **확장 패드만 쓴다** (나머지는 `HeadGaugeBar`).

#### HeadGaugeBar
[Interaction/HeadGaugeBar.cs](../Scripts/Interaction/HeadGaugeBar.cs)

- **역할**: 머리 위 가로 게이지 막대. 씬 Player에 붙고 자식 `HeadGauge`(월드 캔버스, y 1.9, 1.2 × 0.18m, `Fill` = Filled · Horizontal)를 쓴다.
- **동작**: `Interactor.CurrentZone`이 `GaugeZone`(구매 패드 제외)이고 진행도가 0~1 사이일 때만 켜고, 매 프레임 카메라 쪽을 본다. 대상 = 고용 · 업그레이드 책상, 재포장 테이블.
- **주의**: 알바 머리 위에는 없다 (플레이어만).

### 7.10 Logistics — 물류

#### Cargo
[Logistics/Cargo.cs](../Scripts/Logistics/Cargo.cs)

- **역할**: 화물 1개. 품목(`Item`), 상태(`State`: Normal / Return(찌그러짐) / Trash(포장 쓰레기)), 출처(`Origin`: None / Truck / Storage / Shelf / ReturnPallet(반품 팔레트에서 꺼냄) / Trash), `HeightScale`(쌓기 높이 배율), `Repacked`(찌그러진 상자를 재포장한 일반 상자), `Home`(트럭에서 꺼낸 화물이 가야 할 하차 팔레트, `TruckPickupZone`이 넣음 — 하차 칸마다 따로).
- **동작**: 루트는 위치 이동(DOTween), 자식 `Visual`은 흔들림 · 펀치만 받는다. **모델**: 상태에 맞는 모델(일반 = `Item.BoxModel`, 찌그러진 = `Item.ReturnModel`, 쓰레기 = `trashModel`)을 `Visual` 아래에 처음 한 번 만들고(바닥 중앙을 원점에, `modelMaterial` M_Prop, 그림자 끔, 충돌체 지움) 켜고 끈다 — 풀에서 다시 써도 그대로. 모델이 있으면 옛 `Box` · `Tape`를 끄고 `HeightScale` = 모델 높이 / `CarryConfig.BoxHeight`(0.3). 금은 `goldModel` 그대로. 모델이 없을 때만 아래 옛 모양. 옛 색은 `MaterialPropertyBlock` — 테이프 = 품목 색(찌그러진 상자도 원래 색 띠), 상자(`boxRenderer`) = 기본 재질(찌그러진 = 회색, 재포장 필요 = 밝은 회색 · `Visual` 높이 0.6배, 쓰레기 = 회갈색 · 높이 0.25배 · 띠 숨김 — 임시 모양, 옛 GDD 7.7 · 7.9). `Repack` = 같은 품목(색) Normal 상자 + `Repacked` — 겉모습은 일반 상자.
- **분류 전 상자**: `MarkUnsorted(item)` = 하차 때 색을 정하고 `Unsorted` 표시만 — 겉모습은 그 색 상자 그대로. `Reveal(item, state, delay)` = 분류됨. 검수(`Inspected` · `TrueItem` · `Inspect` · 체크 표시)는 삭제. `Restore`는 R9-1에서 삭제(더미의 `SetInfo`가 대신).
- **펀치**: `Punch(amount, duration)` = `Visual`을 기본 크기(모델 · 금 1, 옛 상자 1 × HeightScale × 1)로 되돌린 뒤 통 튀기. 분류(`Reveal`) · `CargoPile` · `CarryStack` 쌓기가 모두 이걸 씀 — 펀치끼리 겹치면 부푼 크기에 멈추던 버그.
- **데이터**: 값은 `CargoInfo info` 하나에 — `Info`(ref readonly)로 내주고 `Item` · `State` · `Origin` · `Home` · `LandedAt` · `TakenFrom` · `Unsorted`는 그 필드를 읽고 씀. `Become(in info)` = 더미에서 꺼낼 때 값을 넣고 모양을 맞춤. 옛 `SetCut`(선반 구멍)은 삭제 — 더미 위 상자는 `CargoRenderer`가 컷 머티리얼로 그림.
- **주의**: **`Instantiate`/`Destroy` 하지 않는다.** 주입받은 `CargoPool`의 `Spawn`으로 꺼내고 `Release`로 돌려준다. 반환 시 트윈 · 상태 · Origin이 모두 초기화된다.

#### CargoPool
[Logistics/CargoPool.cs](../Scripts/Logistics/CargoPool.cs)

- **역할**: 화물 오브젝트 풀 (Unity `ObjectPool`). 시작할 때 40개를 미리 만든다.
- **동작**: `Spawn(item, state, parent, localPosition)`.

#### CarriedIndex
[Logistics/CarriedIndex.cs](../Scripts/Logistics/CarriedIndex.cs)

- **역할**: 플레이어 · 알바가 손에 든 화물 집계 (씬 상태 객체). 알바 판단마다 스택을 다시 세지 않게 한 번 세어 둔다. 플레이어가 든 상자는 세지 않는다(`RestrictToTarget` = 알바만) — 세면 선반 빈자리 · 상차 수요가 그만큼 찬 것으로 잡혀 알바가 멈췄다.
- **동작**: `Count(item, origin)`(→ `Warehouse.CountCarried`), `Unsorted`(→ `SharedStorage.ScanAllowance`), `Returns(origin)`(→ `SharedStorage.Allowance`), `TruckCargoHeadingTo(storage)`(→ `TruckPickupZone.Room`). `CarryStack.Version` 또는 프레임이 바뀌면 다시 센다.
- **주의**: 벨트 위 화물은 세지 않는다(부르는 쪽이 `ConveyorBelt.CountOnBelts`를 더함). 스택 안 화물의 `Item` · `Origin` · `Home` · `State`를 들고 있는 동안 바꾸면 같은 프레임 안에서는 반영이 안 된다 — 지금은 모두 스택에 넣기 전에 정한다.

#### CarryStack
[Logistics/CarryStack.cs](../Scripts/Logistics/CarryStack.cs)

- **고친 버그**: 든 상자 크기가 들쭉날쭉 — `Bounce`로 `anchor` 크기가 1이 아닐 때 `SetParent(anchor, true)`하면 되돌리는 크기가 상자에 남음 → 붙인 뒤 `localScale` = 1. `anchor`의 월드 크기는 늘 1이어야 한다.
- **역할**: 운반 스택. 플레이어와 알바가 같이 쓴다. 품목이 섞여도 된다. 바닥(`anchor`)은 맨손 = 손 바로 위 `(0, 0.55, 0.45)`(큰 머리를 피해 앞으로), 도구 = 도구 바닥. `UseAnchor(anchor, perSide, spacing)` — perSide > 1이면 한 층 perSide × perSide 격자로 깔고 위로(층 높이 = `BoxHeight`, 기울기도 층 단위). 지게차 = `StaffWorker.forkliftGrid` 2 · `forkliftSpacing` 0.6 `임시`. `UseAnchor(null)` = 처음 바닥(머리 위)으로 — 지게차에서 내리면.
- **동작**:

  - static `Version`: 어느 스택이든 화물이 들어오거나 나가거나 스택이 켜지고 꺼지면 +1 (`CarriedIndex`가 다시 셈)

  - `UseAnchor(새 바닥)`: 든 상자를 새 바닥으로 옮겨 다시 쌓는다 (맨손 ↔ 구루마 · 롤테이너)

  - `TryAdd(cargo, ignoreCapacity)`: 포물선으로 날아와 맨 위에 착지. 칸 높이 = 아래 화물들의 `HeightScale × BoxHeight` 합 (쓰레기는 촘촘히)

  - `TakeTopMatching(조건)`: 위에서부터 조건에 맞는 화물을 빼고, 위 상자들을 내려앉힘

  - 매 프레임 관성 기울기: 이동 반대쪽으로 기울고 스프링으로 돌아옴. 층 i 오프셋 = 기울기 × `CarryConfig.LeanFactor(i)`((i + 1) × `leanCurve`) — 많이 쌓을수록 곡선으로 더 휜다. `tiltAlongCurve`면 상자 `Visual`이 아래 상자에서 이어진 방향으로 기운다 (뺄 때 회전 되돌림).

  - 넣고 뺄 때 출렁 연출

- **연결**: `Count` · `Capacity`를 `CarryMaxIndicator`가 구독한다.
- **주의**: `anchor`는 출렁 연출로 크기가 바뀌므로 다른 오브젝트를 자식으로 두지 않는다.

#### CarryMaxIndicator
[Logistics/CarryMaxIndicator.cs](../Scripts/Logistics/CarryMaxIndicator.cs)

- **역할**: 스택이 가득 차면 **머리 위**(`headHeight` 2.2m, 상자 수와 상관없이)에 MAX 그림을 띄우고 맥박처럼 커졌다 작아진다. `label` = 아무 `Component` — 지금은 씬 Player `MaxIcon`(루트, 연출로 1배 기준) / 자식 `Sprite`(SpriteRenderer `Art/Temp/max`, 높이 1.3m) (옛 TMP 'MAX' 글자 대체).
- **주의**: 머리 위 그대로면 든 상자에 가려서, 카메라 쪽으로 `towardCamera` 5m 당겨 상자보다 앞에 그린다 (화면 위치는 거의 그대로). `sideOffset`(화면 옆으로 비키기)은 0 (`임시`).

#### CargoPile
[Logistics/CargoPile.cs](../Scripts/Logistics/CargoPile.cs)

- **역할**: 시설에 쌓인 화물 목록 + 배치 연출 (MonoBehaviour 아님). `SharedStorage`와 `Shelf`가 쓴다.
- **경계**: `Cargo` GameObject = 날아오는 중 · 손에 든(`CarryStack`) · 색 라인 위 · 벨트로 뛰어오르는 중 · 넘침으로 흩어지는 중. 더미에 앉은 상자 · 벨트 위 상자 = 데이터(`CargoPile` · `ConveyorBelt`), 그리기 = `CargoRenderer`.
- **동작**: `Add`는 포물선으로 자기 칸에 착지, `RemoveAt`은 뒤 화물들을 앞 칸으로 당긴다. 칸 위치는 생성자에 넘긴 함수가 정한다. 튀는 높이 · 비행 시간 설정(`CarryConfig`)도 생성자의 함수로 쓸 때 읽는다(R2-5 — 일반 클래스라 주입을 못 받음, 옛 `GameManager.Instance`). `TruckPickupZone`(황금 상자)도 쓴다.
- **VisibleMax**: 0보다 크면 그 순번부터 모델(`Cargo.Visual`)을 숨긴다 — 날아와 앉을 때 숨기고, 앞이 빠져 당겨지면 다시 켬. 빼낸 상자 · 풀로 돌아간 상자는 켬. 개수 · 집기는 그대로. 분류 테이블(`SharedStorage` Scan)이 `LogisticsConfig.ScanTableVisibleMax`(30)로 켠다 — 테이블 오른쪽 빈 판(`Pile` (0.49, 0.73, −0.03))에 1 × 1 한 줄 탑. R9-1부터 진열대 숨은 칸도 이걸로.

#### CargoInfo
[Logistics/CargoInfo.cs](../Scripts/Logistics/CargoInfo.cs)

- **역할**: 상자 하나의 값(struct) — `Item` · `State` · `Origin` · `Unsorted` · `Home` · `LandedAt` · `TakenFrom`. `Cargo`와 `CargoPile` 칸이 같이 쓴다.
- **연결**: `IBeltEnd.Wants` · `SharedStorage.CanAccept` · `Wants` · `CanGive` · `OriginOnTake`는 `in CargoInfo`를 받음(상자가 GameObject든 데이터든 같은 판정).

#### CargoRenderer
[Logistics/CargoRenderer.cs](../Scripts/Logistics/CargoRenderer.cs)

- **역할**: 더미에 앉은 상자 · 벨트 위 상자를 `Graphics.RenderMeshInstanced`로 그림. 그릴 묶음 = `ICargoDrawn`(`CargoPile` · `ConveyorBelt`, `CargoPool.Drawn`에 스스로 등록) — 더미는 `Visit`(로컬 위치 · 크기), 벨트는 `VisitWorld`(월드 위치 · 방향). VContainer 엔트리 포인트(`ILateTickable`, `GameLifetimeScope`).
- **동작**: 생김새(Look) = (품목, 상태)마다 풀 `Cargo`를 한 번 꺼내 켜진 `MeshRenderer`의 메시 · 서브메시 · 머티리얼(에셋에 Enable GPU Instancing이 켜져 있어야 함 — 꺼져 있으면 에러 로그 + 에디터용 사본) · MPB · 로컬 행렬 · 그림자 · 레이어를 읽고 반납. 묶음 = (부분, 컷). 더미마다 묶음별 행렬 캐시(`PileCache`), `Version` 변경 · 애니메이션 중 · `Root.hasChanged`일 때만 다시 계산, 아무 것도 안 바뀌면 행렬 복사도 건너뜀. 1023개씩 끊어 그림. 컷(`CargoPile.Cut`) = `WallCutout.CutoutOf` 머티리얼 + `ShelfLayer`.
- **연결**: `CargoPool.Drawn`(묶음 목록), `ICargoDrawn.ForEachDrawn`(GameObject가 맡은 상자 · 숨은 칸 제외).
- **주의**: 프레임 할당 0B — 묶음 배열은 `PileCache.LookGroups`(모양마다 하나)에 두고 다시 쓴다. 상자 모델을 바꾸면 Play를 다시 시작해야 Look이 새로 읽힘(캐시). **상자 재질 에셋은 GPU Instancing을 켠다** — Graphics 설정 Instancing Variants = Strip Unused라 에셋이 꺼져 있으면 빌드에 인스턴싱 변형이 빠져 기기에서 쌓인 상자가 안 보인다(에디터는 보임). `Tests/EditMode/CargoMaterialTests`가 지킴.

#### CargoGizmos
[Logistics/CargoGizmos.cs](../Scripts/Logistics/CargoGizmos.cs)

- **역할**: 쌓이는 자리를 씬 뷰 기즈모로. `DrawSlots(root, 칸 위치 함수, 개수, 색, 크기)` — 칸 바닥 중앙마다 와이어 박스, 첫 칸은 채움. `SharedStorage`(노랑, 2층 · 실행 중 용량) · `Shelf`(하늘, 2단 · 실행 중 용량) · `CashZone`(초록, 1층)이 `OnDrawGizmos`에서 부른다. 모듈 프리팹을 열면 보인다.

#### SharedStorage
[Logistics/SharedStorage.cs](../Scripts/Logistics/SharedStorage.cs)

- **역할**: 보관 더미. `kind`(`StorageKind`)로 쓰임이 갈린다 — **Pallet**(하차 팔레트: 이 칸 트럭에서 꺼낸 화물, 찌그러진 상자 포함), **Returns**(반품 팔레트: 하차 칸 공간에서 꺼낸(Origin Storage) 찌그러진 상자만 받고, 재포장 입력 여유만큼 준다 — Origin ReturnPallet), **RepackInput**(재포장 테이블 입력: Origin ReturnPallet인 찌그러진 상자만 받고 주지 않음), **Trash**(쓰레기 출력: 재포장 테이블만 `Store`, 쓰레기를 Origin Trash로 준다), **Repacked**(재포장 상자 팔레트: 재포장 테이블만 `Store`, 선반 빈자리만큼 준다). 용량은 `LogisticsConfig` (하차 팔레트 10 · 반품 팔레트 12 · 재포장 입력 6 · 쓰레기 출력 6 · 재포장 팔레트 6). **enum 숫자 고정** (Returns 1 · Repacked 2 · RepackInput 4 · Trash 5, 3 = 삭제된 InspectOutput) — 프리팹에 int로 저장되므로 끼워 넣지 않는다. 팔레트는 하차장 모듈 Content에 붙고, 같은 모듈의 `InboundBay.Storage`가 이것을 가리킨다. 쌓는 자리 = 모든 상자 `layout` 격자 (큰 상자 삭제 — 옛 보라 절반 크기 · 한 줄 쌓기 `LargePalletScale` 없앰, 보라 분류 팔레트 layout도 2 × 2 · 0.6 · 0.5).
- **스캔 구역 여러 개**: 스캔한 상자를 보낼 색 라인 = `SortedNear`(인스턴스) — 작업대와 같은 `SiteModule`의 그 색 라인(자리 있는 것 먼저), 같은 모듈에 그 색이 없을 때만 모든 모듈(`Serves` · `HasOwnSorted`). `ScanRoom(item, station)` · `SortedFree(item, station)`도 같은 기준(`CanScan` · `SortOne`이 this를 넘김). 옛 정적 `SortedFor`는 등록 순서로 첫 색 라인을 골라 두 번째 스캔 구역 상자가 첫 번째 구역 색 라인으로 갔다. 선반 빈자리 한도는 그대로 창고 전체.
- **동작**: `CanAccept`(kind별 조건 + 빈자리, 팔레트는 `cargo.Home == this`인 트럭 화물만), `CountLabel`(떠오르는 글자 원본), `Take(state)` · `Has(state)`(재포장 테이블이 꺼냄), static `ReturnsOpen`(반품 팔레트가 있으면 찌그러진 상자가 섞임), `HasSpace`, `Store`, `TakeForShelves`(선반에 갈 자리가 있는 품목만 + 찌그러진 상자는 하차 팔레트 → 반품 팔레트 여유, 반품 팔레트 → 재포장 입력 여유가 있을 때만 + 쓰레기 출력의 쓰레기, 최근에 들어온 것부터. Origin = Storage / ReturnPallet(반품 팔레트에서) / Trash(쓰레기)), `CountOf(item)`(반품 제외), `HasCargoForShelves`(알바 판단용, 꺼내지 않음), **상자 예약**: `ReserveBoxes` · `UnreserveBoxes`(품목별 `plannedBoxes`) — 분류 알바가 집으러 오는 중인 스캔된 상자. `PlanForShelves` · `FindForShelves`는 품목마다 위에서부터 `계획 수 − 집는 사람 자신의 예약`(`Interactor.Reserved`)만큼을 남의 몫으로 건너뛴다(`FillSkip` · `SkipPlanned`, 정적 Dictionary 재사용). 같은 상자에 여러 명이 몰려가던 것(상자 5개에 25명). 벨트(`TakeForBelt`)는 보지 않는다. `PlanForShelves(max, plan)`(분류 알바 예약용: 지금 집으면 선반에 갈 품목별 수를 최대 max까지 받은 Dictionary에 비우고 채움 · 합계 반환, 꺼내지 않음 — 판단마다 new 하던 것을 알바가 재사용). `TakeForShelves`의 판정은 `FindForShelves`로 분리했다. 모듈 안에 있으므로 `SharedStorage.All`에 스스로 등록한다. `All` · `Items`(그리고 `CargoPile.Items` · `GameDatabase.Companies`)는 2026-11-26부터 `List` 그대로 내준다(읽기만) — `IReadOnlyList` foreach 열거자 박싱이 알바 판단마다 쌓이던 것.
- **`Allowance(종류, 출처)`** (private): 그 종류 더미에 더 보낼 수 있는 찌그러진 상자 수 = 빈자리 합 − 이미 꺼내 들고 가는(그 출처) 찌그러진 상자. 재포장 입력은 받은 상자를 다시 주지 않는다.
- **`ShelfAllowance(item)`**: 그 품목을 선반에 더 보낼 수 있는 수 = 선반 빈자리 − 들고 가는 수 − 분류 알바 예약 − **선반에서 꺼내 들고 있는 상차용 상자 수**(되돌릴 자리, M17-1. 지게차 `Warehouse.LargeRoom`도 같음). `FindForShelves`(→ `TakeForShelves` · `HasCargoForShelves`)가 이 값으로 판정한다. 두 함수는 `(who, at)`을 받아 집는 알바가 그 존에 잡아 둔 선반 빈자리 예약을 더해 본다(`StorageZone`이 넘김, 벨트, `WorkCheck`는 null).
- **연결**: 하차장 모듈마다 팔레트 하나, 반품 구역에 반품 팔레트 · 재포장 입력 · 쓰레기 출력 · 재포장 팔레트 하나씩. 각각 `StorageZone` 하나로 넣고 꺼낸다 (보관 알바 = Pallet · Repacked 존에서 집음, 반품 알바 = Returns · Trash 존에서 집음 — `StaffWorker.IsRoleZone`).
- **주의**: 플레이어 · 분류 알바가 같은 `ShelfAllowance`를 쓴다. 예약된 수만큼은 플레이어도 덜 받는다.
- **찌그러진 상자 내주기** (수정): 스캔 팔레트(`Scan`)의 스캔된 찌그러진 상자 → 반품 팔레트 빈자리가 있으면 준다 (`CanGive`). 옛 코드는 하차 팔레트(`Pallet`) 기준으로 남아 있어 스캔 팔레트에서 못 집고 '선반 가득'만 뜨고, 반품 팔레트가 비어 반품 알바도 서 있었음.
- **스캔 팔레트 · 벨트** (`conveyor-scan`): 종류 `Scan = 6`(분류 작업대 보관함) — 하차 팔레트(`Pallet`)은 미분류만 내주고(`ScanAllowance` = 스캔 팔레트 빈자리 − 손 · 벨트 위 미분류, 출처 `CargoOrigin.Unscanned`), `Scan`은 미분류를 받아 스캔 뒤 색 상자를 선반 · 반품 팔레트로 준다. `ScanRoom`은 스캔 팔레트에 스캔돼 기다리는 수를 뺀다. 벨트 Start / End(`IBeltStart` · `IBeltEnd`): 연결은 `Pallet → Scan`뿐 (`ConveyorBelt.CanConnect`).

#### ConveyorBelt · BeltPlacer
[Logistics/ConveyorBelt.cs](../Scripts/Logistics/ConveyorBelt.cs) · [UI/Belt/BeltPlacer.cs](../Scripts/UI/Belt/BeltPlacer.cs)

- **역할**: 컨베이어 벨트 (GDD 7.7, 축소). 2m 격자 경로로 화물을 초당 1칸 옮김, End가 차면 줄지어 멈춤, 착지 0.3초 뒤 가져감, '찼다' 계산에 벨트 위 수 포함(`CountOnBelts`). `BeltPlacer` = B책상 `벨트` 탭 [설치] 화면(위에서 보기 · 격자 · 비용 · 저장/취소 · 철거 확인). 재배치 때 걸친 벨트 철거는 `ModulePanel`.
- **연결**: 하차 팔레트 → 분류 작업대 보관함 하나뿐. 씬 `HUD Canvas/BeltPlacer`, `ContractPopup` `beltTab` · `beltPage` · `beltInstallButton`.

  - `ConveyorBelt`: 구간마다 `BeltBlock`(BoxCollider 높이 `beltBlockHeight` 1m + `NavMeshObstacle` carving) → 플레이어 · 알바가 못 지나가고 알바는 돌아감, 루트 `NavMeshModifier.ignoreFromBuild`. `Width`(1.4m), `Footprint`(0.25m 표본), `PathLength`, `CostOf` = 길이 올림 × `beltCostPerMeter`(10), `BlockRects`(막는 사각형). 옛 `TileOf` · `TileCenter` · `CellCount` 삭제. 화물 간격 2m(`beltCellSize`)는 그대로.

  - `BeltPlacer`: 2m 격자 대신 `beltSnap`(0.5m)씩 늘임. 판정 `SegmentFree` = 벨트 폭 사각형이 열린 모듈 칸 안 · 시설 · **깔린 벨트(충돌체라 시설로 모임 → 교차 금지)** · 다른 존과 안 겹침(바로 옆은 됨). 화면 = 열린 칸 옅게 + 시설 · 벨트 · 존 사각형 붉게. **길 막힘 검사** — **삭제 (길을 막아도 설치, `CheckBlocked`, `ReachableTargets`, `pathBlocked` 지움, 밀어내기 `PushPeopleOff`는 그대로)**. 옛: `CheckBlocked`: 0.5m 격자에 시설 · 벨트(+ 사람 반지름 `beltWalkerRadius` 0.4)를 칠해 가장 큰 덩어리가 닿는 목표(모든 존 + 열린 칸) — 설치 전보다 하나라도 줄면 `pathBlocked` → 경로 빨강 · [저장] 꺼짐 · `길이 막힙니다`. 저장 때 `PushPeopleOff` = 벨트 자리의 `Interactor`를 0.5m씩 넓혀 찾은 빈 바닥으로(알바 `NavMeshAgent.Warp`, 플레이어 `CharacterController` 끄고 옮김). 철거하면 `CollectArea` 다시.

- **주의**: 경로는 가로 · 세로 구간만 (`BlockRects`가 축 정렬 사각형). 검사 기준 = 설치 화면을 연 때의 시설 (그 사이 해금 · 재배치는 게임이 멈춰 있어 없음).

  - `ConveyorBelt`: `ScanZone`(벨트당 1개), 미분류 상자는 `ScanZone.Distance`에서 멈춤(뒤 상자 줄지어), `CargoAtScan`(지점에 멈춘 미분류) · `UnsortedBeforeScan`(오는 중 + 기다림) · `Length` · `PoseAt` · `DistanceAlong`. 스캔 구역 값은 저장 때 `Cost`에 더해 철거 · 재배치 환불에 같이 들어감.

  - **벨트 망**: `ConveyorBelt` 1개 = **구간**. 양 끝이 `BeltJunction`일 수 있음(`CanConnect` = 하차 팔레트 · 지점 → 분류 작업대(1줄) · 지점). `Create`가 지점에 `Attach`, `Dismantle`이 `Detach`. 지점용 `ReadyToFeed`(첫 칸 빔, internal) · `HasArrived`(맨 앞 상자가 End에 닿음, R9-1 옛 `Arrived`) · `PushFromStart(in CargoInfo)`(지점이 넘긴 상자를 거리 0에 바로 놓음 — 점프 없음).
  - **데이터**: 위 상자 = `Slot`(`CargoInfo` · 거리 · 내려앉는 시각 · `Body`) 목록. GameObject는 Start → 첫 칸 점프 중만(내려앉으면 풀로), 그리기는 `CargoRenderer`(`ICargoDrawn`, 꺾인 곳 방향 그대로). 끝에서 더미로 날아갈 때 · 철거로 되돌릴 때 `Spawn(info, 거리)`로 GameObject를 만듦. `IBeltEnd.CanTakeFromBelt` · `ReceiveFromBelt`는 `(ConveyorBelt from, in CargoInfo)`, `CountOnBelts`의 조건은 `Func<CargoInfo, bool>`, 옛 `Cargos` → `CargoCount`, 옛 `Cargo.BeltLandTime` 삭제.

  - **M40-2 설치 화면 합류 · 분리**: `ConveyorBelt.SplitAt(along, junction)` = 깔린 구간을 그 자리에서 Start → 지점 · 지점 → End 둘로 새로 만들고 위 상자(거리대로) · 게이트(다시 만듦) · `Cost`(길이 비율)를 나눈 뒤 옛 구간을 없앰. `BeltPlacer`: 벨트 모드에서 하차 팔레트 대신 깔린 벨트를 누르면 **분리 시작**(`startTap`), 하차 팔레트에서 그린 줄을 깔린 벨트 위로 가져가면 **합류 끝**(`endTap`). `TryTap` = 이미 있는 지점(섞임 · 3줄 검사) 또는 구간 위 1m 칸 가운데(꺾인 점 포함, 끝 · 게이트에서 1m — 꺾인 점은 허용, `SplitAt`이 그 점을 자른 점으로), 못 붙으면 이유를 `Reason`으로 안내(바뀔 때만 고침). `NearTap` = 붙는 점에서 벨트 폭 안 표본은 `SegmentFree` 교차 검사 예외 — 나란히 가면 폭 밖에서 막혀 직각만 됨. 합류 끝은 `TryConnectTap`(두 꺾는 방법 중 막히지 않는 것). [저장] = `Cost`(길이 + 새 지점 × `beltJunctionCost`) 지불 → `MakeJunction`(새 지점이면 `BeltJunction.Create` + `SplitAt`) → 새 구간. 벨트 철거는 새 **[철거] 모드**(`removeModeButton`, 씬 `UI/RemoveMode`)로 옮김.

  - **M40-6 철거 묶음**: `ConveyorBelt.CollectRemoval(seeds, belts, junctions)` = seeds + 끊기는 구간(Start가 지점인데 남는 들어오는 줄 없음 · End가 지점인데 남는 나가는 줄 없음, 고정점까지 반복) + 값 돌려줄 지점(남는 줄 0 · 또는 1 · 1). `Remove(belts, junctions, rate)` = 철거 + 환불 합 반환(설치 화면 `beltRefundRate`, `ModulePanel.Apply` 재배치 1). `JoinAt(junction)` = 두 토막을 한 벨트로(곧으면 지점 점 뺌). `SplitAt` · `JoinAt` 공통 `MoveContents`(상자 · 게이트를 거리 + shift로) · `Retire`(옮긴 뒤 이 벨트만 없앰). `BeltPlacer` 철거 확인 = 묶음 전체 빨강 · "끊기는 벨트 n개도 함께" · 환불 합, `ModulePanel.WarnBelts` 수도 묶음.

  - `BeltPlacer`: 오른쪽 모드 버튼 `BeltMode` · `ScanMode`(지금 모드는 꺼진 모양), [저장]해도 화면 유지(벨트 모드 = 벨트 생성 후 `CollectArea` 다시), [나가기] = `RevertScans` 후 끝. 스캔 모드 `ScanClick` = 구역 누르기 → 선택(노란 아웃라인), 선택된 것 다시 → `Flip`(반대편), 누른 채 끌기 → `MoveScan`(벨트 따라 0.5m, 양 끝 1m 피함), 빈 벨트 → 새 구역(`WorkFree`: 작업 존 1.6m가 열린 칸 · 시설 · 벨트 · 존과 안 겹치는 쪽, 누른 쪽 먼저). 저장 안 한 것 = `createdScans`(새 구역) · `savedScans`(옮기기 전 자리). 선택 중 `ScanRemove` → 철거 확인 창 재사용 → 저장된 것만 `beltRefundRate` 환불. 스캔 모드 그리기는 벨트 윗면 위(`ScanDrawHeight`), 포인터 자리 미리보기 `AddScanGhost`(진한 초록 + 흰 테두리 / 빨강). 벨트 폭 = `LogisticsConfig.beltWidth`(1.0m, `ConveyorBelt.Width`).

  - **주의**: 길이는 벨트 시작점(`TrimStart` 뒤, 존 변이 아니라 1m 칸 가운데 기준이라 존 안쪽 0.5m일 수 있음)에서 잼. 깔린 · 세이브된 벨트는 검사 안 함.

  - 그리는 동안 `Trace`(앞 프레임 → 지금 자리를 1/4칸 간격으로) → `Follow`가 지나간 칸을 `points`에 바로 넣는다. 그리던 길 위면 `Rewind`(그 뒤를 지움), 막힌 칸은 건너뜀. 끝 존 · 합류에 바로 안 붙으면 `ConnectBack`이 한 칸씩(최대 8) 되감으며 다시 붙여 본다.
  - `TryRoute`(짧게 누르기 · 막힌 곳 돌아가기) = 1m 칸 × 4방향 최단 길(꺾기 벌점 `TurnCost`), 못 가는 칸이면 가장 가까운 칸까지. 가리키는 칸이 같으면 앞 결과(`routeKey`), 시작점이 같으면 막힌 칸 검사(`cellsKey`)를 다시 쓴다. 끝 존 · 합류는 옛 `TryConnect` · `TryConnectTap`이 먼저, 안 되면 `TryRoute`.
  - **주의**: 존은 `ZoneAt`(벨트를 이을 수 있는 존만)으로 찾는다 — `InteractionZone.FindAt`은 겹친 존 중 하나만 줘서 트럭 픽업 존이 하차 팔레트를 가린다. `undoCounts` = 끌기마다 그 전 점 수([선택 취소]).
- **흐르는 삼각형**: `BuildArrows` = 경로를 따라 띠 메시 하나(꺾인 점은 반지름 0.5m 호, uv = 옆 거리 · 경로 거리 · 양 끝까지 거리, m) + `LogisticsConfig.BeltArrowMaterial`(`M_BeltArrow`, `APC/BeltArrow`) 사본. `Place`가 조각의 `*_Arrow` 자식을 지운다(재질을 비우면 옛 멈춘 삼각형 그대로). `FlowArrows` = `Update`에서 상자와 같은 거리만큼 `_Offset`을 올림 — `Halted`(게이트)거나 `Arrived`(맨 앞 상자가 기다림)거나 빈 벨트인데 `IBeltEnd.HasBeltSpace`가 거짓(분류 작업대 = `BeltRoom` ≤ 0, 지점 = `RoomExcept(null)` ≤ 0)이면 안 올림. 지점 쪽 끝은 지붕 밑 0.3m에서 끝난다. 메시 · 재질 사본은 `OnDestroy`에서 지움.
  - **주의**: 커브는 경로 거리(1m)가 호 길이(0.79m)보다 길어 삼각형이 약 21% 짧고 느리다 — 상자 거리와 맞추려고 그대로 둠.
  - **주의**: 모델 앞(들어오는 쪽)이 +Z가 아니면 `yaw`로 맞춤 — 지금(모델) 커브 우회전 `Curve_2` 90 · 좌회전 `Curve_1` 180(12-09 모양 180° 보정), 시작 끝 `Line_2` 0 · 도착 끝 `Line_3` 180. 조각 하나 = 오브젝트 하나(긴 벨트면 수십 개).

#### BeltJunction
[Logistics/BeltJunction.cs](../Scripts/Logistics/BeltJunction.cs)

- **역할**: 컨베이어 합류 · 분리 지점 (GDD 7.7). 벨트 구간의 End이자 Start(`IBeltEnd` · `IBeltStart`). 들어온 상자를 멈추지 않고 나가는 구간 첫 칸에 바로 넘긴다(`ConveyorBelt.PushFromStart`). 합류 차례는 상자가 아니라 줄로 판단(`IsTurnOf(from)`) — 상자는 데이터라 GameObject를 거치지 않음.
- **동작**: `Create(point)` = 지점 오브젝트 + `beltJunction` 모델(`ContainerBelt_Middle`, M40-8 — 비면 옛 사각판). `Attach`가 첫 들어오는 줄 마지막 방향으로 지점을 돌림. `Inputs` · `Outputs`(최대 `MaxLines` 3), `IsMerge`(들어옴 2↑) · `IsSplit`(나감 2↑). `CanTakeFromBelt` = 넘길 줄(`PickOutput`)이 있고 합류 차례(`IsTurnOf` — 지점에 닿아 기다리는 줄 중 `lastServed`가 가장 오래된 줄의 맨 앞). `PickOutput` = 합류(나감 1)면 첫 칸이 빈 그 줄, 분리면 끝이 `Wants`하는 줄 중 빈자리(`RoomVia`) 가장 많은 줄(같으면 `nextOutput`부터 = 번갈아), 그 줄 첫 칸이 차 있으면 기다림. `RoomVia` = 끝이 작업대면 `SharedStorage.BeltRoom`, 지점이면 `RoomExcept`(그 지점 나가는 줄 빈자리 합 − 다른 들어오는 줄 위 상자) − 구간 위 상자. `Wants` = 지점 뒤 빈자리 합 − 들어오는 줄 위 상자 모두(`RoomExcept(null)`) > 0 이고 나가는 줄 끝 중 하나라도 원함 — 하차 팔레트가 지점 쪽 벨트에 넘치게 올리지 않음. `TakeForBelt` = null(지점은 직접 넘김), `ReturnFromBelt` = 들어오는 줄의 Start로 거슬러 되돌림(없으면 없앰).
- **연결**: 설치 화면(`BeltPlacer.MakeJunction`)이 [저장] 때 만든다.
- **철거**: `ConveyorBelt.CollectRemoval` · `Remove`가 줄 0개 지점은 없애고 들어옴 1 · 나감 1 지점은 `ConveyorBelt.JoinAt`으로 한 벨트로. `ReturnFromBelt` = `Cargo.Home`(처음 하차 팔레트) 먼저, 없으면 들어오는 줄 Start, 그것도 없으면 없앰.
- **주의**: `Create`는 `Spawn.Resolver.Inject`로 `Registry<BeltJunction>`에 Bind한다 — 빠지면 세이브 · 철거(`CollectRemoval`) · 설치 화면이 지점을 못 본다.
- **세이브**: `GameSave`가 지점 위치 · 값을 저장하고 벨트는 지점 번호로 가리킴. 합류/분리 종류는 줄 수로 정해져 따로 안 씀. 지점이 여러 번 겹친 망의 빈자리는 어림(`RoomExcept` — 뒤 합류 지점의 다른 줄 상자를 다 뺌).

#### BeltGate
[Logistics/BeltGate.cs](../Scripts/Logistics/BeltGate.cs)
- **역할**: 컨베이어 게이트 — 벨트 한 칸을 플레이어만 지나가게. 플레이어가 게이트 칸(벨트 방향 ±0.5 · 옆 여유 0.6)에 들어오면 그 벨트 `BeltBlock` 충돌체와 `Physics.IgnoreCollision` → 나가면 되돌림. `Occupied`면 벨트 `Halted`(멈춤). 알바 A* 격자는 그대로 막힘.
- **연결**: 벨트 설치 화면 [게이트] 모드(`BeltPlacer.GateClick`, ₩30 `beltGateCost` 바로 냄, 다시 누르면 철거 · 환불), `ConveyorBelt.Gates`. 모양 = 노란 판 + 기둥 2 + 가로대 `임시`.

#### SortColorCells
[Logistics/SortColorCells.cs](../Scripts/Logistics/SortColorCells.cs)

- **역할**: 분류 모듈(`Module_Scan` 뿌리)의 색 칸 켜기. 레벨이 바뀔 때마다 꺼진 `Sorted` 칸 중 그 색 회사 `UnlockLevel` ≤ 지금 레벨인 칸을 켠다. 끄지는 않는다(레벨은 오르기만 함).
- **연결**: `Module_Scan/Content` = `ScanTable`(분류 테이블 = 대기 칸) + `SortPallet_Brown`(−4, 4) · `_Green`(4, −4) · `_Blue`(−4, −4) · `_Purple`(4, 4, 마지막 모서리) — 모두 모듈 고정 부품(`PlacedObject` 뗌, 색 칸은 꺼진 채 저장). 오브젝트 목록(`ObjectCatalog`)에서 `ScanTable` · `SortPallet*` 삭제.
- **주의**: 옛 세이브에 놓였던 분류 테이블 · 색 칸 오브젝트는 카탈로그에 없어 불러올 때 빠진다(모듈 고정 부품이 대신). 옛 `Scan2` 구역은 배치에서 빠져 불러오지 않음(환불 없음).

#### IScanStation
[Logistics/IScanStation.cs](../Scripts/Logistics/IScanStation.cs)

- **역할**: 알바가 가서 서는 스캔 자리 인터페이스(`StaffScanWanted` · `HasScanRoom(who)` — M34-1: 옛 `Scanner`(한 자리 한 사람) 대신 최대 인원 안이면 낄 수 있음) — `StorageZone`(분류 테이블)만 (M45-2: `ShelfZone` 검수 삭제). `StaffWorker.NearestScanStation`이 고른다.
- **주의**: M32-2에서 `BeltScanZone`(컨베이어 테이블 · 옛 벨트 스캔 구역)을 지우며 이 인터페이스만 따로 파일로 뺌. 벨트 상자는 미분류로 분류 작업대까지 간다.

#### StorageZone
[Logistics/StorageZone.cs](../Scripts/Logistics/StorageZone.cs)

- **역할**: 팔레트 둘레 존 (4.2 × 3.8m). **트럭 화물 내려놓기 먼저**(`CanAccept`/`Store`), 내려놓을 것이 없으면 선반에 갈 화물을 집는다(`TakeForShelves`). `ShelfZone`과 같은 구조. `HasCargoFor`(분류 알바가 집기 전에 확인)를 구현한다. 하차 팔레트(`UnloadSpace`) · 상차 중간 공간(`LoadingSpace`) 존 4 × 4 → 5 × 5(모듈 프리팹 4개), 분류 팔레트 5 × 5 — 모든 팔레트 사방 1m. 분류 팔레트(`SortPallet_*` 5종)는 모델 없이 바닥 테두리 `Zone/Line`(월드 Canvas Image, 2 × 2m) · 몸체 2 × 2칸 · 존 4 × 4 · WorkSlot ±1.5 · 충돌체 없음(밟고 지나감). 작업 지점(WorkSlot)도 사방 — 분류 작업대 · 분류 팔레트 · 선반 = 앞 2 + 뒤 · 왼 · 오른, 분류 작업대 존 5 × 5. 부지 밖 · 닫힌 칸 지점은 `StaffWorker.ChooseStand`가 건너뜀(`SiteGrid.IsWalkable`).
- **같이 스캔**: 분류 작업대 = 이끄는 `scanner` + `helpers`(멈춰 선 지 `ScanStartDelay` 지난 사람, 최대 `LogisticsConfig.MaxScanners` 3명까지). 게이지 시간 × `ScannerCount`(2명 = 2배). 이끄는 사람이 떠나면 helper가 이어받아 게이지 유지. 스트레스(`NotifyWork`)는 이끄는 사람만. `StaffWorker.ScanTakersOther`로 같은 작업대에 최대 인원까지 감.
- **스캔 구역 여러 개**: 이미 스캔 중인 사람은 `CanScanBy(who, needRoom: false)`(미분류만 있으면 됨)로 확인 — 남은 빈자리가 0이 돼도 놓지 않고 게이지를 멈춰 둔다(게이지는 `CanScan`일 때만 참). 옛: 다른 작업대 스캔이 끝나 자리를 다 쓰면 이쪽 게이지가 0으로. 새로 시작할 때는 그대로 자리 필요.
- **쓰레기 출력** (`Trash`): `GiveOrigin` = Trash, 적재 수 무시 · 쓰레기 `trashCarryMax`(12)개까지 (`CanCarryMoreTrash`). 반품 팔레트(`Returns`)는 `GiveOrigin` = ReturnPallet.
- **스캔** (스캔 팔레트만, GDD 7.3): 멈추고 `scanStartDelay` 뒤 한 사람이 스캔(`Scanner` · `ScanProgress`). 시간 = 시작 때 미분류 수 × `scanSecondsPerBox`(1초), 스캔 중 미분류가 늘면 그만큼 늘어 게이지가 줄었다 다시 참. `StaffScanWanted` = `CanScan`(미분류 1개 이상 · 남은 빈자리) — 최소 개수 규칙 없음. 다 차면 `RevealUnsorted`. **1개씩** — 게이지 = `scanSecondsPerBox`(1초) ÷ 사람 수, 다 차면 `SortOne`. 옛 `scanBoxes` · `scanMaxBoxes` · `scanMaxSeconds`(10개 묶음) 삭제.
- **알림** (플레이어만): 팔레트에 상자는 있는데 하나도 못 집으면(그 색 선반이 다 참) '선반 가득'. **고침**: `FindForShelves`의 `SkipPlanned`(알바가 계획한 상자 건너뛰기)는 알바만, `CanGive`는 플레이어면 `ShelfAllowanceFor` = `ShelfAllowance` + 알바 선반 자리 예약(빼지 않음) — 알바 예약 때문에 플레이어가 빈 선반을 두고 '선반 가득'을 보던 것. 반품 팔레트 · 재포장 입력에서 하나도 못 넣으면 찌그러진 상자면 '가득', 아니면 '넣을 수 없음' (선반에서 꺼낸 상자는 안 셈).

#### Shelf
[Logistics/Shelf.cs](../Scripts/Logistics/Shelf.cs)

- **역할**: **선반 오브젝트 하나의 보관함** (랙 1개 = 선반 1개. 옛 M20-2: 구역 하나에 랙 4개 통합). 바로 아래 자식 선반 모델(`ShelfModel`)에 실제 상자가 올라가고 수량(`3/6`)이 뜬다. 둘레(사방) `ShelfZone`으로 넣고 꺼낸다. `ShelfSlot.footprintHalf` = 몸체 반 크기(3 × 2칸 → 1.5, 1).
- **동작**: `boxScale`(0.8 `임시`) — `Store`할 때 상자를 이 배율로 줄이고 꺼낼 때(`Remove`) 1로 되돌린다(남은 상자는 당겨지며 크기 트윈이 끊겨 다시 맞춤). `Setup(item, capacity)`(`BaseCapacity` 기억, 모델마다 아이콘 색), `Stage`(선반마다 강화 단계, 1부터), `CapacityAt(stage)` = 기본 + `shelfStageStepPerModel`(2) × 모델 수 × (단계 − 1) → 선반 6 · 8 · 10 / 보라 랙 4 · 6 · 8, `SetCapacity(value)`, 사라지면(`OnDestroy`) `Warehouse.Unregister`, `ClearCargo`(올라간 상자 모두 `Release`, 오브젝트 배치에서 빼고 [적용] M31-5), `Store`, `TakeOne`(마지막에 넣은 상자), `HasSpace` · `FreeSpace` · `ModelCount`. `CountReady`(이 색 상자 수) · `TakeReady`(상차용) — M45-2에서 검수(`CountUninspected` · `InspectNext` · `CountMisplaced` · `MisplacedItem` · `TakeMisplaced`) 삭제. 칸 순서 = **모델을 돌아가며 하나씩**(빈 선반에 하나씩 채워짐).
- **연결**: 선반 오브젝트 프리팹 `Assets/Prefabs/Objects/Shelf_Brown · Green · Blue · Purple`(뿌리 = ShelfSlot + Shelf, 자식 = 모델 `Shelf_A`(보라는 `PalletRack`) z +0.5 · `Boxes` · `CountLabel` · `Zone` 2.6 × 1.0m z −1.0) — 3 × 3칸, 앞(−z) 1줄이 작업 자리 (`ObjectCatalog` Shelf*의 `prefab`). 보관 모듈 = `Module_Storage`(빈 칸) 하나 — 시작 보관 구역 `Store1`도 같음, 갈색 선반 4개는 새 게임 보관함(`ObjectDefinition.startCount`)에서 직접 놓음 (`Module_Storage_Start` 삭제). `Warehouse.SetupShelf`가 품목 · 용량을 넣는다. 옛 `Module_ShelfArea_A~E`는 레이아웃에서 빠짐(파일만 남음).
- **막힘 고침 (사용자 테스트)**: ㄷ자 선반의 양팔을 잇는 뒤쪽(윗다리, 로컬 z 2~4)에 충돌체가 없어 플레이어 · 알바가 뚫고 지나감 → 네 프리팹에 `ArmBack`(로컬 z 3, `BoxCollider` 4.2 × 4 × 2m + `NavMeshObstacle` 같은 크기, `ShelfModel` 없음 — 상자 칸 수 그대로). A* 격자가 그 칸을 막고 가운데 작업 자리는 그대로 걸을 수 있음.
- **플레이어를 가려도 그대로 보임** (2026-12-28 사용자): 모델 · 올라간 상자 모두 구멍을 안 뚫는다(`WallCutout.Excluded`).
- **용량 글자**: `LabelPull` 14m 당김(2026-12-14부터 팔레트 `SharedStorage`도 이 값, 옛 `StorageOverflow.LabelPull` 4m 삭제) — 4단계 선반이 앞에 있어도 1단계 글자가 그 위로 나오는 거리. **고친 버그**: 강화 뒤에도 글자가 1단계 높이(4.6m)에 남아 선반 속에 묻힘 → 높이는 `Billboard.SetHeight`로.
- **주의**: 모델은 Shelf **바로 아래 자식**이어야 한다 — 칸 위치를 로컬 TRS로 계산(팝 연출로 크기 0일 때도 맞게). `boxRoot`(`Boxes`)는 Shelf 로컬 **원점**이어야 한다 — 네 프리팹 모두 z −0.5여서 앞줄 상자가 선반 앞면 밖으로 0.27m 튀어나왔음 (고침).

#### StorageOverflow
[Logistics/StorageOverflow.cs](../Scripts/Logistics/StorageOverflow.cs)

- **역할**: 상자 보관 오브젝트의 넘침 (GDD 7.2). `IOverflowStorage`(`Stored` · `Capacity` · `DumpAll`) — `SharedStorage`(모든 팔레트) · `Shelf`가 구현하고 Awake에서 `StorageOverflow.Attach`로 붙인다 (프리팹 수정 없음).
- **동작**: 매 프레임 채움 비율 확인. `OverflowWarnRatio`(0.9) 이상 = 경고(세기는 비율 · 가득 찬 시간에 따라 커짐) — 팔레트 `Sway`: 상자마다 `Cargo.Visual`을 옆으로, 폭 = 높이 비율² × (0.3 + 0.7 × 세기)m, 위일수록 위상이 늦음(CarryStack 휘어짐과 같은 방식). 선반 `Bulge`: 상자 뿌리 + `ShelfModel`들을 떨게 하고 크기를 부풀었다 줄였다(최대 12%, 빨라짐). 가득 찬 채 `OverflowBurstDelay`(20초) = `DumpAll` → 팔레트는 한 방향으로 넘어지듯(높이 있던 상자일수록 멀리), 선반은 사방으로 튕기고 `OverflowSmoke`(VFX_WorkDust × 3, 처음 25개 뿜기) · 펀치 스케일. 흩어진 상자는 1.6초 뒤 줄어들며 `Release`. 덜 차면 시간 0.
- **전체 맵**: 발표 시안(`IsPreview`)은 모두 게이지만, 새 물류센터는 선반만 넘치고 터진다(팔레트 · 분류기는 게이지만, GDD 7.2 · 7.6).
- **주의**: 선반 뿌리(`Shelf` = 프리팹 뿌리)는 배치가 옮기므로 흔들지 않고 자식만. 꺼낸 상자의 Visual 위치 · 회전은 `CargoPile.RemoveAt`이 되돌림. `LabelPull`(4m) = 보관 수량 글자 `Billboard.PullToCamera`. 멈춘 동안(timeScale 0)은 선반 떨림 없음, 타이머도 안 감. 경고가 꺼지면(`OnDisable` 포함) 위치 · 회전 되돌림.

#### RepairTag
[Logistics/RepairTag.cs](../Scripts/Logistics/RepairTag.cs)

- **역할**: 고장 난 선반 위 표시 (UI 문서 16, GDD 7.6) — 깜빡이는 경고 아이콘 / 렌치 + 진행 게이지. 새 물류센터의 선반만.
- **동작**: `StorageRepair`가 `Show(꼭대기)` · `SetProgress(고치는 중, 비율, 남은 초)` · `Hide`를 부른다. 켜진 동안만 `Ticker` Late로 자리 · 크기를 맞춘다(`Billboards.PlaceTag`, `StressTag`와 같이 씀).
- **프리팹**: `Prefabs/UI/RepairTag`가 `Prefabs/Objects/Shelf_*` 4개 안에 꺼진 채 들어 있다(`Full/Shelf_*_Full`은 변형이라 따라온다). 새 선반 프리팹에는 `Shelf.repairTag` · `brokenOutline`(덮개, 선 순서) · `brokenFill`을 넣어야 뜬다.
- **테두리**: `StorageRepair`가 고장 동안 선반 렌더러 끝 슬롯에 재질 둘을 더했다가 뺀다 — `M_Outline_BrokenMask`(덮개: 몸통 자리에 스텐실 64) → `M_Outline_Broken`(선: 덮개 밖에만). 셰이더는 `APC/OutlineGroup` 하나, `OutlinePasses`의 OutlineOuter 패스에서 큐 순서로 그린다. 선반 프리팹의 `BrokenFill`(꺼진 상자)이 판 사이 · 두 짝 사이 틈을 막아 안쪽 선이 안 생긴다. 색 · 굵기는 `M_Outline_Broken`의 `_OuterColor` · `_OuterWidth`.

#### StorageRepair
[Logistics/StorageRepair.cs](../Scripts/Logistics/StorageRepair.cs)

- **역할**: 터진 보관함(팔레트 · 선반)의 고장 · 수리 (GDD 7.2). `StorageOverflow.Attach`가 함께 붙이고 `SharedStorage.Repair` · `Shelf.Repair`로 노출, 존은 `CargoZone.Repair`(StorageZone · ShelfZone이 재정의)로 찾는다.
- **동작**: `Break` = `SetBroken(true)`(용량 0) + 선반 모델 5~9° 기울기 · MPB `_BaseColor` 회색 · 글자 "수리 필요" 빨강, `AllBroken` 목록에 넣음. `CargoZone.Tick`이 고장이면 운반 대신 `Tick(who)` — 고치는 사람이 있으면 무시, 알바면 바로 `StartRepair`, 플레이어면 월드 캔버스 말풍선(`[₩비용 바로 수리]` → `Wallet.TrySpend` → `Fix(paid)` 반짝, `[직접 수리 N초]` → `StartRepair`). 수리 중 = `PlayerMover.Frozen` + 든 상자 숨김(`ShowCarried` — `Cargo.Visual` 끔, `StopRepair`에서 켬), 0.45초마다 두드림(모델 펀치 · 고치는 사람 끄덕임 · 연기 · "뚝딱"), 존을 벗어나면 멈춤, `RepairSeconds`면 `Fix`(되돌리고 `SetBroken(false)` · 연기 · "수리 완료!"). 공용 `Smoke(pos, scale, burst, emitTime)`.
- **연결**: 수치 `LogisticsConfig.repairCost`(300) · `repairSeconds`(코드 5 · 에셋 60) `임시`. 알바는 `StaffWorker.TryRepair`(판단 때 스캔보다 먼저, 고장 · 고치는 사람 없음 · 다른 알바가 가는 중 아님 · 가장 가까운 것).
- **새 물류센터** (N4): `CanFix` = 수리소가 있어야(없으면 `수리소가 필요해요`), `Speed` = 작업대 · 크레인(`CenterConfig.workbenchRepair` · `craneRepair`, 더함) × `Interactor.Pace`(지침 절반). 고장 난 동안 1.6초마다 연기, 알림 `ToastKind.Broken`. 고치는 알바는 직무 `Repair`만(`StaffWorker.TryRepair`), 쉴 때 `WaitsAtPost`로 수리소 옆.
- **말풍선 자리**: 선반 가운데 높이 3.6m라 앞쪽 팔에 [직접 수리]가 통째로 가렸음 → 매 프레임 카메라 쪽으로 `Shelf.LabelPull`만큼 당김(화면 자리 · 누르기 그대로).
- **주의**: 고장은 저장 안 함. 배치에서 빼면(Destroy) `OnDisable`이 목록 · 얼림 정리. 찌그러뜨리려면 메시가 읽기 가능해야 함 — `Box_Interaction.fbx` Read/Write 켬(꺼져 있으면 기울임 · 회색만). 말풍선 버튼 위 터치는 `UiHitTest`(EventSystem)가 막아 조이스틱 안 움직임.

#### ShelfModel
[Logistics/ShelfModel.cs](../Scripts/Logistics/ShelfModel.cs)

- **역할**: 보관 구역 선반 모델 하나. 모양 · 상자 칸 배치 · 장애물만 갖는다 (보관함 · 존 · 수량 없음). 정리: `ShelfModel_*` 변형에서 꺼진 옛 `Shelf` 메시 2개 · 빈 `Boxes`(boxRoot 없음 = 모델 원점) 제거, 선반 오브젝트 `Shelf_*` 작업 지점은 존 안 앞 2개(±0.7, 선반 쪽 봄)로 — 옛 4개는 3번이 존 밖 · 4번이 랙 안이었음.
- **보라 선반**: `Shelf_Purple`의 `ShelfModel_Purple/Model` 아래 `Purple_Shelf` 2개는 끄고(프리팹 오버라이드) `Purple_Pallet.fbx`(M_PropUnlit) 하나를 가운데에, 칸 = `boxesPerSide` 1 · `boxRows` 1 · `firstLevelHeight` 0.16(팔레트 윗면) · `levelHeight` 0.7(보라 큰 상자 0.86 × `boxScale` 0.8) → 한 줄로 위로 쌓임. (큰 상자 삭제): `boxesPerSide` 2 · `boxRows` 2 · `boxSpacing` 0.5 · `levelHeight` 0.4(일반 상자 0.5 × 0.8) — 팔레트(1.15m) 위 2 × 2 격자.
- **동작**: `SlotInParent(i)` = i번째 칸을 부모(Shelf) 로컬로. 한 단 = 가로 `boxesPerSide` × 세로 `boxRows`(0이면 정사각형), 다 차면 위 단. `IconRenderer`(구역이 색칠). `Shelf.prefab` = 모델 `Shelf` 1.2배 2개 등 맞대기(2.15 × 1.6m, 3 × 2칸, 첫 단 0.29, 단 높이 0.59), `PalletRack.prefab` = 1 × 1, 단 높이 1.45.
- **연결**: `ShelfArea` 네 모서리(±2.4)에 중첩 프리팹 — `Shelf.prefab`을 고치면 A~C 구역 선반 전부에 반영. `BeltPlacer`는 모델마다 막힘으로 본다(가운데 통로는 비움).

#### ShelfZone
- **자리 표시**: `Start`에서 자식 `FloorMarks`로 존 크기만큼 흰 테두리.
- **상호작용 구간 4 × 4m**: 색 선반 프리팹 4개(`Shelf_Brown · Green · Blue · Purple`) `Zone` 크기 2 → 4 (ㄷ자 안쪽 폭 약 4.2m 안). 작업 자리(`WorkSlot`)는 그대로.

[Logistics/ShelfZone.cs](../Scripts/Logistics/ShelfZone.cs)

- **역할**: 보관 구역 가운데 존 하나 (2.4 × 2.4m, M20-2 — 옛 선반마다 둘레 존 대체). **내려놓기 먼저** — 같은 품목, Origin = Storage, Normal 상태 화물을 받고 Origin을 Shelf로 바꾼다 (재포장 상자면 `Warehouse.NotifyRepackedShelved`). 내려놓을 것이 없으면 `OrderService.GetDemand(품목) > 0`일 때만 1개씩 꺼낸다 (GDD 7.5). `Shelf` 프로퍼티로 붙은 선반을 읽고, `HasCargoFor`(알바 판단용)를 구현한다. 선반 오브젝트(`Shelf_*`) 존 = 몸체 둘레 5 × 4(존 위치 선반 로컬 z 0.5, 사방에서 넣고 꺼냄) — 옛 앞 2.6 × 1.
- **지게차**: `Warehouse.CanHandle` — D 팔레트 랙은 지게차 알바만 넣고(Origin = **Truck**, 하차 팔레트 안 거침) 꺼내고, 일반 선반은 지게차가 못 쓴다. 지게차는 모든 선반 · 분류 팔레트를 씀 (D는 여전히 지게차만 → 누구나).
- **알림** (플레이어만): 하나도 못 넣으면 이 색 상자(Origin = Storage)를 들었으면 '가득'(선반 꽉 참), 그 밖의 상자(다른 색 · 트럭 화물 · 반품)면 '넣을 수 없음'. 선반에서 꺼낸 상자(상차로 가는 중)는 안 센다. 글자 원본 = `Shelf.CountLabel`.
- **되돌리기**: `PartService.OutboundOpen`이 아니면(2파트가 끝나 회차한 뒤) Origin = Shelf인 같은 품목도 받는다 — 플레이어 · 알바(`StaffWorker`가 배달할 곳으로 찾아감) 모두. 2파트 중엔 들고 기다린다.
- **주의**: 정차한 트럭이 없으면 수요가 0이라 집지 않는다. 꺼낸 화물의 Origin은 `Shelf` 그대로 — 상차 시간엔 상차 존만 받는다.
- **분류 건너뛰기**: 플레이어는 하차 칸에서 집은 분류 전 상자(Origin = `Unscanned`)도 넣는다 — 넣을 때 `Reveal`로 분류됨. 알바는 분류 테이블이 없을 때만(운반 알바). 검수(`IScanStation` · `Update` 게이지 · 오분류 옮기기)는 삭제.

> **M23-1**: `TrashDropZone` · `RepackTable` 스크립트와 반품 · 쓰레기장 모듈 프리팹(`Module_Returns` · `Module_Trash`) 삭제 — 반품 · 쓰레기장이 기획에서 빠짐. `CargoState` Return · Trash, `CargoOrigin` ReturnPallet · Trash, `StorageKind` Returns · Repacked · RepackInput · Trash, `StaffRole.Returns`도 삭제(남은 값의 저장 숫자는 그대로). `Cargo.Repack` · `Warehouse.NotifyRepackedShelved`(프로토타입 목표 집계) · 정산 '반품 처리' 줄 · 반품 알바 직무 열도 없음.

#### ShelfSlot
[Logistics/ShelfSlot.cs](../Scripts/Logistics/ShelfSlot.cs)

- **역할**: **선반 오브젝트 뿌리** (옛 M20-2: 색 보관 구역 모듈 가운데 자리). 켜질 때 `Registry<ShelfSlot>`에 스스로 등록하고, **`Start`에서 같은 오브젝트의 보관함(`Shelf`)을 설정 · 등록한다** → 어느 보관 구역에 놓이든 선반이 생기는 순간 Warehouse가 찾는다. 선반 모델은 중첩 프리팹.
- **동작**: `item`(선반 색 품목, 비우면 설정 안 함), `capacity`(선반 6 · 보라 4, 0 = `LogisticsConfig.shelfCapacity`), `unlockLevel`, `order`, `Occupant`(보관함), `footprintHalf`(바닥 반 길이, 3 × 3칸 = 1.5) → `WorldFootprint`(패드가 피함).
- **연결**: `Warehouse.SetupShelf(slot, shelf)`. 프리팹은 MCP로 만든 것 — `StandardModules.BuildShelfGroup`은 아직 옛 모양.
- **주의**: 보관함이 없으면 경고만 낸다.

#### Warehouse
[Logistics/Warehouse.cs](../Scripts/Logistics/Warehouse.cs)

- **역할**: 창고 전체의 선반 목록과 재고 집계. 씬에 하나 (`Site/Logistics`). `SetupShelf`의 팝(`FacilityPop`)은 `SetUpdate(true)` — 배치 화면(게임 멈춤)에서 꺼낸 선반이 크기 0에 머물러 모델이 안 보이던 버그.
- **선반 단계** (GDD 7.4 · 19b, **M31-2 선반마다 따로** — 옛 보관 모듈 단위 · `ShelfModules` · `FirstShelfOf` 삭제): `GetShelfStage(shelf)` = `Shelf.Stage`, `RaiseShelfStage(shelf)` = 단계 +1 → `SetCapacity(CapacityAt(단계))` + 살짝 튀기(`DOPunchScale`) → 6 · 8 · 10. `Unregister(shelf)` = 선반이 사라질 때 목록에서 뺌. **크기 0에서 키우는 `FacilityPop`은 쓰지 않는다** — 팝업으로 멈춘 동안 0에 머물러 그때 들어온 상자가 크기 0으로 붙는다 (`CargoPile.Add`는 `SetParent(root, true)`).
- **지게차 규칙**: static `IsLarge(item)`(`GameDatabase.GetCompanyOf.IsLarge`), `CanHandle(who, item)` = 지게차 알바(`Interactor.Forklift`)는 모든 색(옛 D만) · 나머지(플레이어 포함)는 D 말고만. `SharedStorage.CanGive` · `PlanForShelves(forklift)` · `StaffWorker.IsRoleZone`(지게차 = 모든 분류 팔레트 · 선반)도 같은 규칙. `LargeRoom(item)` · `DirectLoad(item)`은 옛 D 전용 트럭용 — M31-8 뒤로 부르는 곳은 `TruckPickupZone`(지게차가 D 트럭에서 꺼내기)뿐인데 D 트럭이 안 오므로 쓰이지 않음. `CanHandle` = 누구나(D도 일반 상자), `PlanForShelves` forklift 인자 · `SharedStorage` 중간 공간 · 분류 칸 · `StaffWorker` 운반의 D 제외 삭제. 지게차 차이는 적재량(`StaffRules.forkliftCarryMultiplier`)뿐.
- **D 물류 열림**: static `LargeOpen` = 지게차 구역 열림 + `SiteExpansion.Forklifts` ≥ 1 + 보라 색 라인(`SharedStorage.HasSorted`) + 보라 선반(`HasShelf`). 열리면 스캔 색 후보에 D가 들어간다(`SharedStorage.CollectScanColors`). 지게차 구역 · 대수 조건 삭제 — 보라 분류 칸 + 보라 선반만.
- **동작**:

  - `SetupShelf(slot, shelf)`: 선반 보관함에 자리의 품목 · 용량을 넣고 목록에 등록한다 (팝 연출). 선반을 만들지 않는다. 목록 = **선반 오브젝트마다 1개**, 같은 색 선반은 여러 개.

  - `NearestShelfWithSpace(item, from)`: 그 색 선반 중 빈자리 있는 가장 가까운 것 (가이드 화살표)

  - `HasShelf(item)`: 그 색 선반이 하나라도 있나 = 보관 구역이 지어졌나 (하차 트럭 후보)

- **주의**: 선반을 월드 좌표로 세우면 안 된다 — 해금 모듈은 팝 연출로 크기 0에서 시작해 모듈 중심에 붙는다.

  - `GetShelfFreeSpace(item)`: 그 품목 선반들의 빈자리 합

  - `GetStock(item)`: 선반 + 공용 보관소의 그 품목 수 (교착 방지 가중치용)

  - `CountCarried(item, origin)`: 모든 interactor가 들고 있는 수 (중복 운반 방지, 수요 계산)

  - `GetReservedShelfSpace(item)` · `ReserveShelfSpace(item, n)` · `UnreserveShelfSpace(item, n)`: 분류 알바가 채우러 가는 선반 빈자리 예약 ([GDD 7.5](GDD.md#84-수요-계산)). 공용 보관소가 그만큼 덜 내준다.

  - `RepackedShelved` · `NotifyRepackedShelved`: 재포장한 반품이 선반에 들어간 수 (`ShelfZone`이 부름). 1이 되면 프로토타입 목표 달성 로그 (완료 표시는 2순위).

#### InboundTruck
[Logistics/InboundTruck.cs](../Scripts/Logistics/InboundTruck.cs)

- **역할**: 입고 트럭 1대. 실은 품목 목록과 남은 수량 표시만 가진다. 움직임은 `InboundBay`가 한다.
- **모델**: `Load` 때 `CompanyDefinition.GetTruckModel(트럭 단계)`(색 × Small · Middle · Big)로 모델을 갈아 끼운다 — 갈아 끼우기는 `TruckRig.SetModel`(같은 오브젝트, `rig`)이 한다. 황금 트럭은 `goldModels[단계]`로 바꾸고 금색 칠하기는 안 함(빛 · 반짝임만, 금 모델이 없을 때만 칠함).
- **풀**: `TruckPool`에서 꺼내 쓴다. `ResetForPool` = 실은 화물 · `Reserved` · `Company` · 황금(PropertyBlock 지움, 반짝임 오브젝트는 Destroy — 점광원은 삭제) 지우기. 모델은 다음 `Load`가 바꾼다.
- **동작**: `Load(company, items)`, `TakeCargo`(뒷문 `cargoExit` 위치에 화물을 만들고 Origin = Truck. `SharedStorage.ReturnsOpen`이면 `returnChance`(10%) 확률로 반품 상자). 하차 알바 예약: `Reserved`(집으러 오는 수), `Available`(= 남은 화물 − 예약), `Reserve(n)` · `Unreserve(n)`. `CountOf(item)` = 남은 그 품목 수 (상차 주문 색 후보).

#### InboundBay
[Logistics/InboundBay.cs](../Scripts/Logistics/InboundBay.cs)

- **회차 삭제**: 옛 '상차 파트 시작에 정차 트럭 회차' 없음 — 트럭은 다 비울 때까지 남는다.
- **역할**: 하차 베이 1곳. 하차장 오브젝트 안에 있다. [3.4](#34-하차-트럭-한-대)의 주차 · 출발을 코루틴으로 실행한다. 트럭 도착 · 색은 `InboundQueue`가 정한다.
- **칸 앞 줄 · 도로**: `LineSlot(i, spacing)` · `LineRotation` = 이 칸 대기 줄 자리(주차 방향 그대로, `spawnPoint`에서 바깥쪽 `lineOffset` 12m부터). 받은 트럭은 줄 맨 앞에서 도로를 건너 **후진으로 곧장** 주차(`TruckReverseDuration` 그대로 `임시`), 떠날 때 앞으로 나가 칸 앞 도로(`roadOffset` 4.8m)에서 왼쪽으로 꺾어 `exitDistance` 15m 가서 작아지며 사라진다.
- **황금 트럭**: 금은 `TruckPickupZone`이 쏟는다. 이 베이는 트럭이 빌 때까지 기다렸다가 보낸다. 떠난 트럭은 `TruckPool.Release`.
- **동작**: `InboundQueue.Request(this)` → `Receive(truck)`로 받을 때까지 대기. 꺼지면(`OnDisable`) 기다리는 목록에서 빠진다. `Storage` = 이 칸의 상자 두는 공간 (`Awake`에서 `GetComponentInParent<SharedStorage>`, M13-2).
- **연결**: `InboundQueue`(주입), `parkPoint`(주차 위치 · 방향), `spawnPoint`(주차 칸 바깥 끝 — 도로 · 줄을 여기서 잰다). `truckPrefab` 필드는 생성에 안 씀 (`InboundQueue`가 생성) — 기즈모가 `TruckRig.BackZ`를 읽는 데만 씀.
- **기즈모**: 빨간 선 · 점 = 주차한 트럭 뒷면 끝(`parkPoint` + 앞 × `BackZ` −2.2, 짐칸 문이 멈추는 곳), 주황 상자 = 차체(`Truck_White_Level2` 4.72 × 9.26m `임시`). 끝점을 옮기려면 `parkPoint`를 옮긴다 (줄 · 나가는 길은 `spawnPoint` 기준이라 그대로). 지금 뒷면 = 모듈 로컬 x −6.44 (모듈 끝 −6에서 0.44m 안쪽 벽에 붙음).
- **주의**: 트럭은 **베이 기준 로컬 좌표**로 움직인다 (`parkPoint` · `spawnPoint`는 베이 바로 아래 자식이어야 함). 확장 모듈은 크기 0에서 커지는 중(`FacilityPop`)에 첫 트럭이 나오므로, 월드 좌표를 쓰면 엉뚱한 곳에서 들어온다 (수정). `OutboundBay`도 같다.

#### InboundQueue
[Logistics/InboundQueue.cs](../Scripts/Logistics/InboundQueue.cs)

- **역할**: 하차 트럭 도착 · 차량 대기열 (GDD 7.1). 하차장에 넘기는 것은 `PartService.InboundOpen`일 때만 — 아니면 `Request`가 기다리는 목록에 넣고 `Update`가 열릴 때 줄 맨 앞부터 `Dispatch`. SiteGrid 오브젝트에 붙는다 (`SiteBuilder.BakeGrid`).
- **동작** (한 줄 → 하차 칸마다 칸 앞 줄): 도착 루프 = 줄 합계가 `InboundQueueSize` 미만이고 선반 있는 입고 색이 있고 받을 칸이 있을 때 트럭 생성 → `InboundArrivalInterval` 대기. 받을 칸(`PickBay`) = 줄이 몫(합계 ÷ 칸 수, 올림)보다 짧은 칸 중 (줄 + 주차 중 1)이 가장 적은 칸 — 비어 기다리는 칸이면 칸 앞에서 바로 넘기고, 아니면 그 칸 줄 끝(`InboundBay.LineSlot`)에 팝. `Request(bay)` = 그 칸 줄 맨 앞을 넘기고 나머지를 당김 (0.6초). 한 시계 + `PickBay`(동점이면 늘 첫 칸 → 한 하차장에만 옴) 삭제 → 칸마다 `nextArrival` 시각. 매 프레임 칸을 돌며 시각이 지났고 줄이 몫보다 짧으면 `Arrive(칸)`, 다음 = 지금 + 간격 × 0.7 ~ 1.3 `임시`(줄이 차 있으면 시각만 미룸). 처음 시각 = 무작위 0 ~ 간격(첫 트럭은 0), `Cancel`이 지움. 대기 자리 표시(반투명 판 `TruckWaitSlot_칸_n`)는 칸마다 줄이 처음 그 길이가 될 때 만든다 — 재질은 에셋 `markerMaterial`(`Art/Materials/M_TruckWaitSlot`, URP Unlit 반투명).
- **바로 채우기** (TycoonTest): `FillAtOnce`(TycoonTest가 켬, 이 오브젝트가 사라지면 꺼짐)면 도착 간격 대신 한 프레임에 한 대 — 줄을 바로 채우고 빠지면 바로 보충, `OnShift` 때 줄을 돌려보내지 않는다. TycoonTest 줄 75 = 15칸 × 5대 (옛 8칸 40대).
- **풀**: 트럭은 `TruckPool.Get`으로 꺼내고 회차 · 하차 후 `TruckPool.Release`로 돌려준다(Destroy 안 함). 시작 때 `Prewarm(InboundQueueSize + 하차 칸 수)`(동시에 나오는 최대, 확장으로 는 칸은 도중에 만듦).
- **회차 삭제**: 옛 '상차 파트 시작에 줄 트럭 돌려보냄' 없음. `SendAway(줄)`은 칸이 사라질 때만.
- **주의**: 실행 코드에서 `Shader.Find`로 재질을 만들지 않는다 — 빌드에서 셰이더가 빠져 null 예외 → 도착 코루틴이 멈춰 **트럭이 안 나오고** 판이 분홍이 됐다 (빌드 버그).
- **연결**: `truckPrefab`(`InboundTruck.prefab`), `headPosition`(0, 0, −21 = 서쪽 도로 하차 1 옆) · `lineDirection`(+z) · `spacing` 7 · `truckYaw` 180 `임시`, `LogisticsConfig.InboundArrivalInterval` · `InboundQueueSize`.
- **주의**: 대기 자리 표시는 기본 큐브 + URP Unlit 재질을 실행 중 만든다 (에셋이 오면 프리팹으로). 줄 자리는 월드 좌표라 부지 · 배경이 바뀌면 같이 고친다.

#### TruckPickupZone
[Logistics/TruckPickupZone.cs](../Scripts/Logistics/TruckPickupZone.cs)

- **전체 맵**: 발표 시안(`IsPreview`)만 꺼낸 상자를 바로 분류기로 보낸다. 새 물류센터는 늘 하차 팔레트를 거친다 (N2-1).
- **역할**: 주차한 트럭 뒷문 앞의 집기 존. `bay.DockedTruck`에서 화물을 꺼낸다. 트럭이 없거나 이동 중이면 아무것도 안 준다. `Bay` 프로퍼티로 베이를 노출한다 (알바가 예약할 트럭을 찾음). `HasCargoFor`(알바 판단용)는 트럭의 `Available > 0`이고 `Room > 0`일 때만 참이다. 둘 다 집는 알바의 자기 트럭 예약(`Interactor.Reserved(this, null)`)을 더해 본다(`TryGive`의 `Room`도).
- **지게차**: D 트럭은 지게차 알바만 꺼낸다 (`LargeRoom > 0`, `Home` 없음 — 하차 팔레트 안 거침). 일반 트럭은 지게차가 못 꺼낸다.
- **동작** (GDD 7.2): `Room` = 이 칸 공간 용량 − 공간 수 − 이 칸 트럭에서 꺼내 든 수(플레이어 · 알바, `Cargo.Home`) − 트럭 예약. 0이면 플레이어도 알바도 못 꺼낸다 → 공간이 넘치지 않는다. 플레이어가 막히면 트럭 위에 '공간 가득' (`CargoZone.Notice`, 1.5초마다 최대 1번). 꺼낸 화물에 `Home = bay.Storage`를 넣는다.
- **금** (GDD 7.9, 바뀜: 하차 팔레트 → 이 존): 황금 트럭이면 `Update`에서 0.08초마다 금을 이 존 바닥 `CargoPile`(`GoldenTruckConfig.PileLayout`)에 쏟는다 — 공간 칸 안 차지, 꺼내 들 수 없음. **쏟는 중 · 마지막 덩이 착지 전(`absorbReadyTime`)엔 흡수 안 함**. 그 뒤 `Interactor.All` 중 반경(`cashPickupRadius` + `AbsorbRadiusBonus`) 안의 누구든 하나씩 흡수(`AbsorbGold`) → 닿으면 `Wallet.AddToPiggy(다발 × ValueMultiplier)` + 머리 위 `+금액`(`CashFlyEffect.PopAmount`). 쏟기 · 흡수 값은 `GoldenTruckConfig`.

#### OutboundBay
[Logistics/OutboundBay.cs](../Scripts/Logistics/OutboundBay.cs)

- **주차 자리 ('입구와 더 가깝게')**: `Module_LotOutbound(_M)`의 `ParkPoint` x −11.14 → **−8.64**(하차 칸과 같음) — 트럭 뒷면이 모듈 로컬 x −6.44(입구 벽, 모듈 끝 −6)에 붙음. 싣는 존(`LoadZone` −4.32)은 그대로.
- **역할**: 상차 베이 1곳. 상차장 오브젝트 안에 있다. [3.5](#35-상차-트럭-한-대)의 트럭 부분을 코루틴으로 반복한다.
- **동작**: 칸이 비고 `PartService.OutboundOpen`(사무실 전 또는 상차 파트)이면 `OrderService.CreateForTruck`으로 새 주문 → 트럭 생성 · 후진 주차 → `MarkDocked` → 주문이 다 차면 마지막 상자가 들어갈 때까지 기다림 → **출발하는 순간** `Complete` → 돈(줄마다 실은 수 × 색 단가)을 지갑에 바로(새 물류센터는 `DroppedCash`로 게이트 앞 바닥에) → 출발 → `OutboundRespawnDelay` 뒤 다음 트럭. 트럭은 `TruckPool.Get` · `Release`(시작 때 `Prewarm(2)` `임시`).
- **연결**: `OrderService`(주입), `truckPrefab`(OutboundTruck), `parkPoint`, `spawnPoint`, `cashZone`. 하차 베이(`InboundBay`)와 구조가 같다. 켜진 상차 칸은 `Registry<OutboundBay>`, 하차 칸은 `Registry<InboundBay>`.

> **M26**: `WorkCheck` 삭제 — 남은 시간 보너스가 없어짐.

#### OutboundTruck
[Logistics/OutboundTruck.cs](../Scripts/Logistics/OutboundTruck.cs)

- **역할**: 출고 트럭 1대. 주문 1건을 맡고 위에 **주문 말풍선**(`OrderBubble`, 새 물류센터는 `UI.LoadTags`)을 띄운다 (GDD 11.2): 모든 줄 합 `실은 / 필요` + 막대, 색 = 덜 실은 첫 줄 `TapeColor`, 다 실으면 초록.

#### OrderBubble
[Logistics/OrderBubble.cs](../Scripts/Logistics/OrderBubble.cs)

- **역할**: 상차 트럭 주문 말풍선 (시안 A). 월드 캔버스 · 둥근 그림(9-slice)을 모두 코드로 만든다 — 프리팹 · 텍스처 파일 없음.
- **동작**: `Create(parent, 자리, 글꼴)` → `Set(실은, 필요, 색)` · `Punch`(실을 때). `Billboard.PullToCamera = 8` — 상차 문 벽에 가리지 않게.
- **주의**: 숫자는 `enableAutoSizing`(30~56) · 줄바꿈 없음, ` / 필요`는 `<size=60%>` — 절대 크기 태그를 쓰면 자동 크기에서 안 줄어든다.
- **모델**: `Assign` 때 `TruckRig.SetModel(GameDatabase.GetRandomTruckModel(트럭 단계))` = 회사 트럭 색(갈 · 초 · 파 · 보) 중 무작위 × 단계. 일반 하차 트럭(`InboundTruck.LoadNormal`)도 같은 함수.

#### TruckRig
[Logistics/TruckRig.cs](../Scripts/Logistics/TruckRig.cs)

- **역할**: 트럭 모델 갈아 끼우기 · 뒷문 · 바퀴. `InboundTruck` · `OutboundTruck` 프리팹 루트에 붙는다.
- **동작**: `SetModel(prefab)` = `modelRoot`(`Model`) 아래 모델을 켜고 끔(풀 트럭이라 한 번 만든 모델은 유지), 크기 `modelScale` 0.85, 재질 `modelMaterial`(M_Prop · 옛 모델은 옛 팔레트), 뒷면(로컬 −z 끝)을 `backZ` −2.2에 맞춤, 충돌체 삭제 → `Bind`. 모델 렌더러 `shadowCastingMode` = Off(구운 그림자에 찍히면 떠난 자리에 그림자가 남았다), 모델마다 트럭 로컬 바닥 크기 · 중심을 한 번 재 두고 `SetModel` 때 루트에 타원 블롭 그림자(차체 × 1.1 `임시`). `Bind`는 이름으로 `Left_Door` · `Right_Door` · `Wheel`을 찾아 닫힌 회전을 저장. `SetDoorsOpen(bool)` → 문을 수직축 ±`doorAngle`(95°)로 `doorDuration`(0.5초) 동안 SmoothStep. 바퀴는 `LateUpdate`에서 트럭이 모델 앞쪽으로 움직인 거리 ÷ `wheelRadius`(0.35 × 모델 크기)만큼 로컬 x축으로 굴림.
- **BackZ**: `backZ` 읽기 전용 — `InboundBay` 기즈모가 뒷면 끝점을 그린다. 새 Prop_2 모델은 피벗이 뒤쪽 가운데지만 정렬은 renderer bounds 기준이라 피벗과 무관.
- **연결**: `InboundBay` · `OutboundBay`: 주차 끝 → `SetDoorsOpen(true)` → `DoorsOpen`(다 열림)까지 기다린 뒤 `DockedTruck` = 트럭(쏟기 · 지게차 하차 · 싣기 시작) → 다 비면(주문 완료) `DockedTruck` = null → `SetDoorsOpen(false)` → `DoorsClosed`까지 기다린 뒤 출발.
- **버그 수정**: 문 진행(`door`)은 `Mathf.Approximately`가 아니라 `!=`로 멈춘다 — 고정 120fps(Δ 1/120)에서 0.9999997에 멈춰 `DoorsOpen`(>= 1)이 영영 false → `DockedTruck`이 안 정해져 하차 트럭이 문만 열고 안 쏟았다(안드로이드). `MoveTowards`는 목표에 딱 닿는다.
- **주의**: 금색 `*_Truck_Door_Wheel` 클립은 부품 이름 번호가 색 트럭과 달라(`Door001` · `Door002`) 쓰지 않고 각도만 참고. 2m 넘게 뛴 프레임(풀 · 줄 자리 순간이동)은 바퀴를 굴리지 않는다. 트럭 크기가 0이어도 `CreateModel`은 잠깐 크기 1로 재고 되돌린다.
- **측정용 모드**: static `DebugView` (기본 `Normal`, `RenderingProbe`만 바꿈). `NoRig` = 바퀴 안 돌리고 문은 목표 각도로 즉시 · Animator 삭제, `Plain` = 모델 대신 큐브 1개(꺼 둔 템플릿 복제, M_Prop), `Hidden` = 모델 렌더러 `forceRenderingOff`(트럭 번호 글자는 남음). 트럭 fbx는 Generic이지만 Play 중 모델에 Animator가 없다(0개 확인) → 트럭 움직임은 Animator 애니가 아니라 이 코드뿐.
- **동작**: `Assign(order)`, `Receive(cargo)` — 주문에 기록하고 상자는 뒷문(`cargoEntry`)으로 날아 들어가 풀로 돌아간다.
- **풀**: `TruckPool`에서 꺼내 쓴다. 주문 구독은 `AddTo(this)` 대신 필드로 들고 `Assign` · `ResetForPool` · `OnDestroy`에서 푼다(재사용 때 이전 주문 구독이 남지 않게).

#### TruckPool
[Logistics/TruckPool.cs](../Scripts/Logistics/TruckPool.cs)

- **역할**: 하차 · 상차 트럭 풀. 트럭 `Instantiate` 32ms · `Destroy` 56ms 끊김(TMP `Awake` · `OnDestroy`)을 없앤다. `IPooledTruck`(`ResetForPool`)을 구현한 트럭만.
- **동작**: 씬에 두지 않는다 — 처음 쓸 때 `TruckPool` 오브젝트가 지금 씬에 생기고, 씬과 함께 사라진다. 프리팹마다 `ObjectPool`(최대 64 `임시`, 16이면 TycoonTest 줄 30대 회차 때 넘친 만큼 지워졌다). `Get(prefab, parent)` = 부모 아래 로컬 0 · 크기 1로 켬. `Release(truck)` = `DOKill` → `ResetForPool` → 끄고 풀 아래로. `Prewarm(prefab, n)` = n대(최대 64)까지 미리 만듦. 풀에서 꺼내지 않은 트럭을 돌려주면 경고 후 Destroy. 감시: `Created` · `Destroyed`(성능 패널 `Truck Pool: new / destroyed` — 시작 뒤 오르면 풀이 모자라거나 풀을 안 거친 트럭).
- **연결**: `InboundQueue`(생성 · 회차), `InboundBay`(하차 후), `OutboundBay`(생성 · 출발 후).
- **주의**: 같은 트럭 객체가 다시 오므로 트럭을 객체로 기억하는 코드는 비워 줘야 한다 — `TruckPickupZone.dumpingFrom`은 쏟기가 끝나면 null (안 그러면 다음 황금 트럭이 `DumpDelay` 없이 쏟음). 모델 교체(`InboundTruck.SetModel`)는 프리팹별로 한 번 만들어 켜고 끈다.

#### TruckLoadZone
[Logistics/TruckLoadZone.cs](../Scripts/Logistics/TruckLoadZone.cs)

- **역할**: 출고 트럭 뒷문 앞 상차 존. Origin = Shelf이고 정차한 트럭 주문에 남은 품목만 받는다. 받기만 한다.
- **분류 건너뛰기**: 플레이어가 하차 칸에서 바로 가져온 분류 전 상자(Origin = `Unscanned`)도 받는다. 알바는 안 됨.
- **D**: 지게차가 D 선반에서 꺼낸 D(Origin = Shelf)를 바로 받는다(중간 공간은 D를 안 받음). **삭제**: 옛 지게차 예외(트럭에서 바로 꺼낸 D · `CanLoadDirect`) — D 전용 하차 트럭이 없어짐.

#### TrainingDesk · TrainingPanel
[Staff/TrainingDesk.cs](../Scripts/Staff/TrainingDesk.cs) · [UI/TrainingPanel.cs](../Scripts/UI/TrainingPanel.cs)

- **역할**: 새 물류센터의 알바 교육 (GDD 10.6). `TrainingDesk` = 규칙 · 진행, `TrainingPanel` = 걷기 · 운동 · 상담 고르는 창(씬 `TrainingUI`, 2026-12-29).
- **동작**: `StaffDragger`가 교육장에 놓으면 `Ask` → `Asked`(창) → `TryStart`(교육비 · 배치) → 교육장 앞에 서 있는 동안 시간 → `StaffWorker.Train`(능력치 +1) → 대기 + 알림 `msg_trained`. 자리(`Post`)가 바뀌면 교육비를 돌려준다.
- **연결**: `FullMapLifetimeScope`가 `IsCenter()`일 때만, 다른 씬은 null(`Prototypes`). 수치는 `CenterConfig`(`trainingSeconds` · `trainingPricePerStep`). 서는 자리는 `StaffWaitSpot`(교육장 앞 7m).

#### WrapHall · WrapZone · WrapDoneZone
[Logistics/WrapHall.cs](../Scripts/Logistics/WrapHall.cs) · [Logistics/WrapZone.cs](../Scripts/Logistics/WrapZone.cs) · [Logistics/WrapDoneZone.cs](../Scripts/Logistics/WrapDoneZone.cs)

- **역할**: 새 물류센터의 랩핑 건물 (GDD 7.7). 같은 색 상자 4개를 래핑 박스 1개로 묶는다.
- **동작**: 색마다 줄 하나(`Lane`: 묶을 상자 8 · 완성 10 · 오는 중 · 가져갈 예약). `WrapZone`(앞 왼쪽)이 상자를 받고 서 있는 동안 `WrapHall.Work`, `WrapDoneZone`(앞 오른쪽)이 정차 트럭에 실을 수 있는 만큼만(`OrderService.GetWrapDemand`) 준다. 랩핑 알바가 든 상자는 Origin = `ToWrap`, 완성품은 `CargoState.Wrapped` + Origin = `Shelf`.
- **연결**: 랩핑재 보관대(`WrapRack`)가 놓여야 받는다. 알바는 `StaffTargeting`(가져오기 = `ShelfZone`, 묶기 = `IScanStation`). 수치는 `CenterConfig`. 보관함에 넣을 때 `ClearCargo`(`ObjectEdits`).
- **주의**: 손 칸은 `CarryStack.Count`가 아니라 `Load`로 센다(래핑 박스 = 2칸). 트럭에 실은 수는 `Cargo.Boxes`.

#### DroppedCash
[Logistics/DroppedCash.cs](../Scripts/Logistics/DroppedCash.cs)

- **역할**: 새 물류센터의 떨어진 돈 (GDD 7.5 · 8.1). 상차 트럭이 떨어뜨린 돈과 시작 돈.
- **동작**: `Drop(금액, 자리, 게이트)` → 게이트마다 한 더미로 합침 → 플레이어가 `CashPickupRadius` 안에 오면 다발이 하나씩 날아가 닿는 순간 `Wallet.AddToPiggy`. 게이트가 없어지면 남은 돈은 바로 지갑.
- **연결**: `OutboundBay.Pay` · `FullMapStart`가 부른다. `Clear`는 치트(`CenterSkip`)용. 다른 씬에서는 null(`Prototypes`) — 상차 돈이 지갑에 바로.
- **주의**: 다발은 GameObject 없이 `RenderMeshInstanced`로 그려, 재질 `M_Cash` · `M_CashBand`의 GPU Instancing이 꺼지면 안 보인다(테스트 `CashBundle_DrawsInBuild`).

#### CashPile
[Logistics/CashPile.cs](../Scripts/Logistics/CashPile.cs)

- **역할**: 돈 더미 하나의 셈(순수 클래스). 최대 다발 수를 넘는 금액은 보이는 다발에 고르게 나눠 싣는다.

#### CashCollector
[Logistics/CashCollector.cs](../Scripts/Logistics/CashCollector.cs)

- **역할**: 현금을 흡수할 수 있는 대상 표시 (플레이어). `Registry<CashCollector>`에 스스로 등록한다. Build Site가 Player에 붙인다.

#### LandmarkFeeder
[Logistics/LandmarkFeeder.cs](../Scripts/Logistics/LandmarkFeeder.cs)

- **역할**: 랜드마크 뽑기 기계 (GDD 13.4). 볼풀(`pool`, Scan 더미) 캡슐을 1개씩 까는 구역(`buffer`, 분류 작업대 Buffer)으로 보낸다
- **동작**: `interval`(1초 `임시`)마다 까는 구역 빈자리(`BeltRoom` − 이동 중)가 있으면 `pool.TakeTop` → `path` 점(미끄럼틀 위 · 아래) → buffer 위로 `DOPath`(`travelSeconds` 1.5초) → `ReceiveFromBelt`
- **연결**: `NewGame` `Site/Landmark` 루트. 까기 · 색 줄은 분류 작업대(`SortBench`) 그대로
- **주의**: 색별 미끄럼틀 줄 없이 까는 구역 하나로 보냄(shortcut). 알바가 캡슐을 볼풀 대신 Buffer에 바로 놓을 수 있음

#### SharedStorage.Station
[Logistics/SharedStorage.Station.cs](../Scripts/Logistics/SharedStorage.Station.cs)

- **역할**: 전체 맵 분류기끼리의 규칙 — 메인 분류기 옆 냉동 · 온실 창고행 자리(`Transfer`)와 창고 입구에 더 보낼 수 있는 수(빈자리 − 들고 가는 상자 − 기차의 상자).
- **연결**: 주입한 `Registry<SharedStorage>` · `RailNetwork rail`(기차 없는 씬 null) · `CarriedIndex`. 기차에서 되돌아온 상자의 제자리는 `RailNetwork.HomeOf`.
- **주의**: 역에는 상자가 쌓이지 않는다(R15, `PlatformZone`) — 옛 역 칸(`StationIn` · `StationOut`)은 없다.

#### LandmarkSorter
[Logistics/LandmarkSorter.cs](../Scripts/Logistics/LandmarkSorter.cs)

- **역할**: 메인 랜드마크 자동 분류기 (전체 맵): 입구(`intake`, Scan 더미)에 쌓인 갈색 상자를 사람 없이 초당 `PerSecond`개씩 색별 자리로 보낸다.
- **동작**: Ticker로 돈다. 막힌 색은 건너뛴다(`SharedStorage.SortOne`). 상자는 이 오브젝트 아래에 있어 랜드마크를 옮기면 함께 간다. 분류 속도는 `PlayerUpgrades` × `CastleWorks.SorterScale`. 새 물류센터에서는 0.5초마다 열린 색 자리만 켜고(`CenterShop.ColorOpen`) 첫 톱니바퀴를 내놓는다.
- **연결**: `Registry<LandmarkSorter>` + 목록을 받는 정적 함수 — `Of(all, branch)`, `PickBranch(fullMap, all)`(하차 트럭 상자의 분류기 고르기, `InboundTruck`이 부름). `RailNetwork` · `LandmarkFeeder` · `AnnexLandmark`.
- **주의**: `Landmark_Main`에 창고행 자리(`StorageKind.Transfer`)가 없어(2026-12-29 지움) `PickBranch`는 늘 메인을 고른다.

#### SorterMotion
[Logistics/SorterMotion.cs](../Scripts/Logistics/SorterMotion.cs)

- **역할**: 성 맵 분류기의 꼭대기 손잡이와 기둥 스프링 회전 · 별 빠르기 · 강화될 때 연기. 내보낼 자리가 꽉 차면 멈춘다. 도는 것은 한 바퀴(360도)를 마치고 멈춘다. 몸통은 움직이지 않는다.
- **동작**: 0.2초마다 일하는 중인지와 `CastleWorks.SorterLevel`을 본다. Ticker로 돈다.
- **연결**: `LandmarkSorter`가 성 맵일 때 `AddComponent` 뒤 `Spawn.Resolver?.Inject`. `CastleWorks` · `CannonShow`(색) 주입. 상자 드나듦은 `SharedStorage.FeedMachine`(투입구 · 미끄럼틀) + `CargoPile.Swallow`.
- **주의**: 모델의 `Art` · `Object001` · `Shape005` · `Spring001` 이름을 쓴다. 건물이 크기 0에서 커지는 중에 시작하므로 부모를 바꿀 때 로컬 값만 쓴다(월드 값을 지키면 크기 0이 굳는다). 색마다 나오는 미끄럼틀은 `LandmarkSorter.Slide`.

#### SorterStars
[Logistics/SorterStars.cs](../Scripts/Logistics/SorterStars.cs)

- **역할**: 메인 분류기 유리(`Sphere001`) 안을 떠다니는 별. 수 · 색 = 입구 상자(`intake.Pile`), 상한 `max` 30 `임시`.
- **동작**: 색마다 `ObjectPool` · 재질 하나(`APC/SoftTone`의 `_HueTurn` · `_HueTurnSaturation` · `_BaseColor`로 색상 · 채도 · 밝기를 품목 `TapeColor`에 맞춤). 별 그림 색을 `StarColor`에 적어 두고 그 차이만큼 바꾸므로 별 그림을 바꾸면 이 값도 고친다. 물리 없이 Ticker 하나가 모두 옮기며 유리 · 바닥 · 기둥에서 튕긴다. `Tempo`는 `SorterMotion`이 정한다.
- **연결**: `Landmark_Main`의 `Art/Stars`에 붙어 있다. 별 프리팹 `Prefabs/Full/Sorter_Star`(`P6/Star`를 가운데 맞춘 것).

#### BrokenStorages
[Logistics/BrokenStorages.cs](../Scripts/Logistics/BrokenStorages.cs)

- **역할**: 고장 난 파레트 · 선반 목록 (씬 상태 객체, 고장 난 순서대로).
- **연결**: `StorageRepair`가 넣고 빼고, 알바가 고칠 것을 찾고(`StaffWorker.TryRepair`) 디버그가 한꺼번에 고친다. `GameLifetimeScope`가 Scoped 등록.

#### ScanIndicator
[Logistics/ScanIndicator.cs](../Scripts/Logistics/ScanIndicator.cs)

- **역할**: 하차 스캔 표시 (GDD 7.3): 스캔하는 사람 머리 위 원형 게이지 + 말풍선(`스캔 중`).
- **동작**: 하차 칸 둘레 존(`StorageZone`)마다 하나를 실행 중에 만든다. 월드 캔버스, 카메라를 향해 돌린다(LateUpdate는 Ticker).
- **연결**: 스프라이트 · 글꼴 · 글자 · 높이는 `LogisticsConfig`.

### 7.11 Staff — 알바 (시설 · 명단)

#### ForkliftYard · ForkliftYards
[Staff/ForkliftYards.cs](../Scripts/Staff/ForkliftYards.cs)
[Staff/ForkliftYard.cs](../Scripts/Staff/ForkliftYard.cs)
- **역할**: 지게차 구역 (`Module_ForkliftZone` 1칸, `Content/ForkliftYard`). 주차 자리 `spots` 4개에 **알바가 안 탄 지게차**(= `SiteExpansion.Forklifts` − 지게차 알바 수)만큼 `forkliftModel`(Prop `Forklift`, M_Prop)을 켠다 (자리마다 처음 한 번 만들고 팝). `forkliftModel` = `Prefabs/Objects/ForkliftModel.prefab` — 새 `Forklift.fbx`가 본체 z≈15 · 포크 −z라 자식을 회전 (0,180,0) · z 14.85로 보정해 가운데에 둠. `CanBoard(ground)` = 근처 주차 지게차가 있는지만 봄(`TryBoard`와 같은 `Nearest`, 자리 맞바꾸기 없음 — StaffDragger가 매 프레임 표시용). **바뀜 — 열쇠**: 켜는 수 = `FreeCount`(`Forklifts` − `StaffWorker.CountRiding` = 아무도 안 탄 지게차). `TryGetSpot(board)` = 탈 자리(켜진 것 중 마지막, 없으면 첫 자리에서 기다림) · 세울 자리(다음에 켜지는 자리). 첫 구역만 봄(`shortcut`).
- **그림자**: 서 있는 지게차는 그림자 끔(굽기 제외) + 블롭 지름 `ShadowSize` 2.4m(탄 알바 `StaffWorker.ApplyRide`와 같은 값).
- `BoardRects`: 서 있는 지게차마다 놓으면 타는 바닥 사각형(판정 원 안) — `StaffDragger` 표시용.
- **탈 지게차 · 치우기**: `ClaimForBoard(ground)` = 가장 가까이 서 있는 지게차 자리를 켜진 것 중 마지막과 맞바꿔 돌려줌(탄 뒤 Update가 끔). 같은 지게차로 가던 두 알바 중 늦은 쪽은 남은 가장 가까운 자리로 순간 이동해 탐. 보관함으로 치울 때 `Close(module)` → `closing` — `Open`(치우는 중이 아닌 구역이 있음 = 열쇠를 줄 수 있음) · `Closing`(ModulePanel이 [적용]을 막음).

#### ForkliftWaitBubble
[Staff/ForkliftWaitBubble.cs](../Scripts/Staff/ForkliftWaitBubble.cs)

- **역할**: 지게차 대기 말풍선 (사용자 — GDD 5.1 `지게차 열쇠`). 열쇠를 받았는데 구역에 서 있는 지게차가 없어 구역 앞에서 기다리는 알바 머리 위 `·` → `··` → `···` 반복 (`DotSeconds` 0.4초 `임시`, 옛 `지게차 대기` 글자).
- **연결**: `StaffWorker`가 처음 기다릴 때 만든다(`UpdateWaitBubble` · `waitingAtYard`). 스캔 말풍선(`ScanIndicator`)과 같은 월드 캔버스 · 스프라이트 · 글꼴 · 높이(`LogisticsConfig`).
- **주의**: 길을 못 찾아 멈춘 경우에도 그 자리에서 뜬다 (알려진 한계).

#### ForkliftLift
[Staff/ForkliftLift.cs](../Scripts/Staff/ForkliftLift.cs)

- **역할**: 지게차 포크 올리기. `StaffWorker` 프리팹 `Forklift`에 붙는다. 위 `CarryStack`에 짐이 있으면 `raised`(포크 `Forkliift_Fork` · `Plastic_Pallet` · `ForkliftAnchor`)를 `height` 0.28m(fbx 클립 포크 높이)만큼 `duration` 0.3초에 올리고, 비면 내린다. 꺼지면(지게차 직무 아님) 내린 채로.
- **주의**: 알바 프리팹의 지게차 모델 `Forklift/Forklift`는 회전 (0,180,0) · z 14.85, 팔레트 · `ForkliftAnchor` z 0.8 (운전석에 알바가 앉게).
- **연결**: `SiteExpansion.BuyForklift`(구역을 놓아야, `구역` 탭 '지게차' 줄), `StaffService.IsRoleOpen(Forklift)` = 1대 이상 · `HasFreeForklift`(고용 · 끌어서 배치 막기, `HireBlock.NoForklift`).

#### RestArea
[Staff/RestArea.cs](../Scripts/Staff/RestArea.cs)

- **역할**: 휴게실. `Module_Rest` 안 `Content/RestArea`. **M31-2 3단계**: 자리 · 쓰레기통은 따로 놓는 오브젝트 — 같은 모듈(`SiteModule`) 안의 `RestSeat` · `TrashBinZone`을 그때그때 모은다.
- **동작**: 정적 `AnyOpen`(켜진 휴게실이 있어야 스트레스가 오름) · `Nearest(위치)`(쓸 수 있는 = 쓰레기통이 하나라도 가득이 아닌 것 중 가장 가까운). `TakeSeat(알바)` = 빈 자리(Transform) 중 회복이 빠른 곳(자판기 먼저), 없으면 null. `ReleaseSeat`. static `RecoverRate(자리)` = 자리의 `RestSeat` 회복량(치워졌으면 0). `AddTrash` = 가득 차지 않은 첫 쓰레기통에 1개. `QueuePosition(번호, 위치)` = 그 위치에서 **가장 가까운 자리 앞**(물건 반대쪽 1.2m)에서 0.7m씩 비켜 섬.
- **연결**: `StaffWorker.GoRest`(자리를 Transform `restSeat`로 기억), `RestSeat`, `TrashBinZone`. 오브젝트 프리팹 `Assets/Prefabs/Objects/RestSofa`(자리 2 · 초당 3) · `RestVending`(자리 1 · 초당 6) · `RestSnackBasket`(자판기 복사, 모델 = `Prop_old/Brown_Open_Box` ×1.667 임시, id `SnackBasket` ₩100) · `RestTrashBin`(존이 앞 −z) — `Module_Rest`에 하나씩 깔림. 간식 바구니 = 테이블(`Table`, `Prop/Sofa_Table`) + 위에 바구니(높이 0.7), 카탈로그 크기 1 × 1 → 3 × 2, 휴게실 가운데(0, 0). 쓰레기는 자리 점(소파 뒤)을 소파 기준 앞뒤로 뒤집은 곳(카메라 쪽)에 — 소파에 가려졌음 (`DropTrash`). 벽에 붙이기 — 세 프리팹 모델 뒷면 = 몸체 −z 끝(소파 3 × 1 → −0.5, 간식 3 × 2 → −1, 자판기 → −0.5), 자리 점은 모델 **앞(+z)**으로 옮김(옛: 모델 뒤에 있어 `Module_Rest` 기본 자리가 벽 속 z 4.6이었음). 자판기 모델 = `Prop_3/Vendingmachine` + 새 재질 `M_Prop3`(팔레트 `Prop_3/background_pallet`, `M_Prop2` 사본 — Prop_3은 가져오기 규칙 밖이라 프리팹에서 직접 지정), 카탈로그 1 × 1 → 2 × 1. `Module_Rest` 기본: 소파 (−1.5, 3.5) · 자판기 (2, 3.5), 둘 다 180° → 뒷면이 북쪽 벽. `Module_Office`의 `Decor_Vending` 삭제.

#### RestSeat
[Staff/RestSeat.cs](../Scripts/Staff/RestSeat.cs)

- **새 물류센터 휴게실**: `Prefabs/Full/Castle_Rest`에 `RestSeat` 하나 + 자리 `Seat_1~4`(원형 소파 앞, 가운데를 본다). 간식 · 쓰레기 · 강화 없음. 카페가 놓여 있으면 `RestState`가 회복 × (1 + `CenterConfig.CafeRecover`).
- **역할**: 휴게실 의자 · 자판기 오브젝트의 앉는 자리들(`points`, forward = 앉아서 보는 방향) + 초당 회복(`recoverPerSecond`) (M31-2 3단계). 같은 모듈의 `RestArea`가 모아 쓴다. `vending` = 자판기(`RestVending` 프리팹에서 켬) — 알바가 먼저 와서 뽑는 곳.

#### RestTrash
[Staff/RestTrash.cs](../Scripts/Staff/RestTrash.cs)

- **역할**: 휴게실 쓰레기 1개 (GDD 10.5).간식을 먹고 다 쉰 알바가 `RestArea.DropTrash(앉았던 자리)`로 남긴다. → 확률로 휴게실 바닥 무작위 자리 (`RestArea.DropTrash`).
- **동작**: 매 프레임 플레이어(`Registry<CashCollector>`의 첫째)가 1.2m `임시` 안이면 주움 → `RestArea.Remove` · `RestTrashCarry`에 +1 · 손으로 날아가 사라짐. 플레이어 머리 위 TMP 라벨 "쓰레기 N"(`Billboard`, 처음 주울 때 만듦, 0이면 숨김). `ClearCarried` = 쓰레기통이 부름. **M44-5**: `MaxCarried` 10 `임시`까지, 플레이어가 상자를 들고 있으면 안 주움. 쓰레기를 들고 있으면 `Interactor.CanPickOrigin`이 상자 집기를 막음(플레이어만).
- **주의**: `Carried`는 플레이어 한 명 기준 · 저장 안 함. 콜라이더 · 그림자 없음.

#### TrashBinZone
[Staff/TrashBinZone.cs](../Scripts/Staff/TrashBinZone.cs)

- **역할**: 휴게실 쓰레기통 둘레 존. 쉬고 나온 알바가 `TryAdd`로 1개씩, `capacity` 6 `임시`가 차면 `Full` → 그 휴게실 못 씀. 플레이어가 존에 멈추면(`Tick`, 알바는 무시) 한 번에 비우고 모델 펀치. 수량 `countLabel`(`3/6`, 가득이면 빨강).

#### StressGauge
[Staff/StressGauge.cs](../Scripts/Staff/StressGauge.cs)

- **새 물류센터**: 쓰지 않는다(첫 틱에 스스로 꺼짐) — 프리팹의 `StressTag`가 대신한다.
- **역할**: 알바 머리 위(2.3m) 스트레스 게이지. `StaffWorker.Awake`가 `Attach` — 스프라이트 2장(검은 바탕 · 채움, 흰 텍스처로 만듦), 카메라 방향을 본다. 휴게실이 있고 스트레스 > 0일 때만 보임, 색 초록 → 노랑 → 빨강 (도망 깜빡임은 M44-3에서 삭제). M50-7 삭제. (최적화 2차 4.6): `LateUpdate`는 보임이 바뀔 때만 바탕 · 채움을 켜고 끄고(자식 열거 없음), 색이 다를 때만 넣는다.

#### StressTag
[Staff/StressTag.cs](../Scripts/Staff/StressTag.cs)

- **역할**: 알바 머리 위 표정 + 스트레스 게이지 (UI 문서 15, GDD 10.5). 새 물류센터에서만 — 다른 씬에서는 스스로 꺼진다.
- **동작**: `Ticker` Late마다 머리 위에 놓고 카메라를 본다. 크기 1 = 문서 100px인 월드 스프라이트를 카메라 넓이에 맞춰 키운다. 게이지 색 = `colors`(그라데이션), 표정 경계 = `sosoFrom` · `badFrom`, 글 = `Tired` · `Duty.UnpaidDays`. 값이 바뀔 때만 그림을 고친다.
- **연결**: `Commute.Flying`이면 `Body`를 끈다. 배치 화면에서는 `UI.PlacementLabels`가 통째로 끈다(`StaffWorker.StressTag`). 높이는 `CenterSizeConfig`의 알바 배율을 따라간다 (2026-12-29).
- **프리팹**: `Prefabs/StaffWorker` → `StressTag/Body`. 그림은 `Art/UI/Face_*` · `Bar_S_*`(막대는 흰 그림에 색을 곱한다).

#### StaffSeat
[Staff/StaffSeat.cs](../Scripts/Staff/StaffSeat.cs)

- **역할**: 알바 자리 — `role` 직무 자리를 파트마다 `count`개 준다. `Registry<StaffSeat>`에 들고 남.
- **붙은 곳**: 하차 칸 `InboundBay`(하차) · 상차 칸 `OutboundBay`(상차) · 선반 `Shelf`(보관)와 같은 오브젝트, `SortStation` 루트(분류). 프리팹: `Objects/UnloadDock` · `LoadDock_*`(Blue는 Brown 변형이라 물려받음) · `Shelf_*` · `SortStation`, `Modules/Module_Lot*` · `Module_ShelfArea_*`.
- **주의**: 자리를 주는 새 오브젝트는 이 컴포넌트만 붙이면 된다 (`StaffService` 고칠 필요 없음).

#### StaffService
[Staff/StaffService.cs](../Scripts/Staff/StaffService.cs)

- **대기 명단 · 뽑기 한도**: `ApplyPart`는 그 파트 직무가 없으면 퇴근(대기 명단 = 맵에 없음, 옛 대기실 Idle 출근 삭제). `TryHire`가 만든 알바를 바로 꺼서 대기 명단으로. `HireLimit` = `SlotCount` 합 × 3, `HireFull` → `HireBlock.Full`(HireCard `자리 꽉 참` · `알바 자리가 꽉 찼어요`, HirePanel `알바 n/한도`). 옛 세이브가 넘으면 고용만 막음.
- **공고**: 자동 후보 교체 · `TryManualRefresh` · `CandidateRefreshRemaining` 삭제 → `TryPost`(가격 `PostCost` = 그날 첫 0, 뒤로 `StaffRules.GetManualRefreshCost(n−1)` ₩20 · 30 …). `PartService.Part`를 구독해 `Day`가 바뀌면 `OnDayChanged` = 횟수 0 + 후보 비움. 세이브 `SavePosts` / `RestorePosts`(`StaffData.posts` · `postDay`).
- **알바 1명 = 칸 1개 = 파트 1개**: `AssignRole`이 직무를 정하면 다른 파트 칸을 비움. 지금 그 파트에서 일하는 중이 아닌데 오늘 이미 일했고(`WorkedToday` = `DayShare` > 0) 오늘 남은 파트면 `StartsTomorrow` → `ApplyPart`가 퇴근으로 둠, `ResetDay`가 끔. `DayShare` = 출근하거나 파트를 끝내면 1(일급 하루 1번, 대기실 제외). `Assign`은 파트 0이면 오전 칸.
- **모듈별 알바 자리**: `SlotCount(role)` = 놓인 모듈 수(`PlacedModules`, 보관함 안 셈) — 하차 `In` · 분류 = `Scan`이 있으면 `In` 수(최대 3) · 보관 `Store` · 상차 `Out`, 부지 없는 씬은 무제한. `HasSlot(role, part)`, `AssignRole`이 다른 직무에서 올 때 자리가 없으면 false. `EnforceSlots` = `SiteGrid.OnUnlocked` · `SiteExpansion.OnShopChanged` 때 넘친 직무를 뒤에 뽑은 알바부터 그 파트에서 뺌. `Spawn`(디버그 · 불러오기)은 검사 안 함.
- **지게차 열쇠 — 바뀜**: `FreeKeys` = `KeyCount` − `CountKeysForPart`, `KeysOpen`(구역 있음 + 지게차 1대 이상), `ToggleKey` = 지금 파트 열쇠만 켜고 끔(보관 · 상차 · 빈 열쇠일 때 줌, 직무 그대로), `ReturnAllKeys` = 열쇠만 모두 지움(직무 그대로), `GiveKeyAllParts`(디버그), `IsRoleOpen(Forklift)` = 늘 false. 옛 설명 — (사용자 — GDD 5.1 `지게차 열쇠`): `KeyCount` = 지게차 대수, `FreeKeys` = 지금 파트에 더 줄 수 있는 열쇠(`KeyCount` − 그 파트 지게차 직무 수). `ToggleKey(worker)` = 있으면 거둬 `KeyReturnRole`(받기 전 직무, 모르면 운반)로 · 없으면 줌(지금 파트만). `ReturnAllKeys` = 지게차 구역을 보관함으로 치울 때 모든 파트 지게차 알바를 대기실로. 고용금 = `StaffRules.GetHireCost(statTotal)` — 옛 지게차 추가금 +300 삭제.
- **역할**: 알바 명단 · 고용 후보 · 고용 (GDD 10.1). 씬 `Site/Logistics`에 하나 (씬 서비스).
- **동작**:

  - 후보: `Candidates`(`StaffCandidate` = **직무 `Role`**(열린 직무 중 같은 확률 무작위) + 스탯 + `Costume`(`StaffRules.RollCostume`, 10%) + `Hired` + `Free`(튜토리얼 첫 고용 0원, `OfferFreeCandidate`가 첫 후보 자리에 넣음), `StaffRules.candidateCount` 3명). `Start`에서 처음 후보를 뽑고, `Update`의 **후보 교체 타이머**(`CandidateRefreshRemaining`, `StaffRules.CandidateRefreshSeconds` 180 임시)가 0이 될 때마다 `RefreshCandidates` (파트와 분리). 타이머는 `PartService.Part`가 1 이상이 되면 시작(그 전엔 음수), `GameState.Popup`이면 `Time.unscaledDeltaTime`으로 흘러 팝업 중에도 줄고, `Paused`면 멈춤. 고용 탭 [새로고침]도 같은 함수(타이머는 그대로). 바뀌면 `OnCandidatesChanged`.

  - 고용: `GetBlock(candidate)` = `Hired` / `Cash`(최대 알바 제한은 M46-1에서 삭제)(보유 재화 < 고용금) / `None`. `TryHire(candidate, out block)` = 막히지 않으면 **후보 직무로** 생성 → `Wallet.TrySpend(고용금)` → `Hired = true` → `OnCandidatesChanged`. 고용 XP 없음.

  - 생성: `Spawn(role, stats, costume)` = 사무실 생성 지점(`StaffSpawnPoint`, PC 존 바로 앞)에 `StaffWorker` 프리팹 + 팝 연출. `Spawn(role)`은 무작위 스탯(디버그 메뉴용, 고용금 · 최대 인원 없음).

  - 명단 변경: `Fire(worker)`(고용금 환불 없음)만 — 직무 변경 삭제. 고용 · 해고마다 `OnWorkersChanged`. 고용금 = `StaffRules.GetHireCost(role, 스탯 합)`(지게차 +300). 알바 번호(`Number`)는 해고해도 다시 쓰지 않는다.

  - 알바비 · 근무: `GetDayWage(worker)` = `올림(파트 시급 × DayShare)`. `CountPartWorked`(파트 끝, 근무 중인 알바만 `DayShare += PartShare` + M50-7 삭제) · `ResetDay`(영수증 뒤). `Part` 구독 `ApplyDuty` → 근무 파트가 아니면 퇴근 · 맞으면 생성 지점에서 출근(`SetDuty`). `SetShift(worker, 파트, on)`(명부 카드 토글, 지금 파트면 바로 반영). 새 알바 = 고용한 파트만(파트 0 · 튜토리얼이면 모두).

  - `Workers`는 고용 순서대로 (시급 지급 순서, GDD 10.6). `IsRoleOpen(role)` = 반품은 `SiteGrid.IsUnlocked("Ret1")`, 지게차는 `IsUnlocked("StoreD")` 뒤에만 (`NextEmptyRole`, 자동 배정 삭제). `CountRole(role)`.

  - **출근 나눠 켜기** (최적화 2차 4.5): `ApplyDuty`는 꺼져 있던(출근할) 알바를 `arrivals` 줄에 넣고, `Update` 첫머리 `TickArrivals`가 프레임마다 `ArrivalsPerFrame`(2 `임시`)명씩 지금 파트로 `ApplyPart` — 한 프레임에 20명 켜면 에디터 4.8ms(명당 0.24ms)였다. 이미 켜진 알바 · 퇴근은 바로. 줄이 비면 `OnWorkersChanged`.

- **새 물류센터**: 대포가 서 있으면(`CannonShow.Running`) `Spawn`은 알바를 숨겨 두고(대포가 쏨), `ApplyPart`는 출근시키지 않고, `GetDayWage`는 0. 한도는 자리와 상관없이 `CenterConfig.StaffMax`(100), 새 후보는 무료, 직무 없는 알바도 맵에 남는다(`StaffWorker.Unplaced` → 일을 찾지 않고 대포 옆 `CannonShow.WaitPoint` 둘레에서 대기). 알바마다 놓은 건물 = `StaffWorker.Post`, 자리 = `CenterBuilding.csv`의 `seats`. `Assign`(직무만 줌 — 치트)이면 `Seat`가 빈 건물을 골라 준다. 건물이 없어지면 `EnforcePosts`가 대기로 돌린다. `SpawnTemp` = 대방출 임시 알바(명단 밖, `ShowWalker.Ground`로 대포 옆 바닥에). `SetHeadcount(role, n)` · `BulkHireCost` = 알바 관리 [인원수 조절](`HeadcountPanel`)의 한 번에 고용 · 해고 — 기다리는 알바가 있으면 돈 없이 먼저 쓴다. `ModelOf(candidate)` = 후보 얼굴 사진용 모델(고용하면 같은 모습).
- **연결**: `StaffSpawnPoint.Current`, `StaffRules`, `PartService`(후보 교체), `HirePanel`(고용 탭), `RosterPanel`(배치 탭), 디버그 메뉴 `Staff` 절.
- **주의**: 네비메시가 없으면 `Spawn`은 null이고 고용도 실패한다 (돈은 나가지 않음).

#### StaffNav
[Staff/StaffNav.cs](../Scripts/Staff/StaffNav.cs)

- **역할**: 알바 길찾기 = 방 단위 A* 하나 (토글 → **NavMesh 삭제, A*만**). DEBUG `Path A*` 토글 · `NavGridConfig.staffDefault`는 없앴다. 첫 알바(`StaffWorker.OnEnable`) · 첫 생성(`StaffService.Spawn`)이 `Ensure(siteGrid)`로 만든다.
- **동작**: 부지 격자(`SiteNavGrid`)를 굽고 `NavCrowd`로 A* 알바를 한 Update에서 움직인다. `OnUnlocked` = 그 방만 · `OnMoved` = 전체를 팝 연출(`FacilityPopDuration` + 0.05초) 뒤 다시 굽고, 다시 구운 방을 지나던 알바만 `RefreshPath`. 열린 칸이 격자 범위를 넘으면 새로 굽는다.
- **갇힌 알바 꺼내기**: 재배치로 전체를 다시 구운 뒤(`Finish(true)`) `RescueTrapped` — 출입구(`StaffSpawnPoint`) 칸에서 4방향 채우기(열린 방 · 걸을 수 있는 칸)로 닿는 칸을 구하고, 알바가 선 칸(길찾기처럼 `SnapCells` 안으로 붙임)이 거기 없으면 가장 가까운 닿는 칸으로 `StaffWorker.Rescue`(순간 이동 + `repathPending`).
- **연결**: `StaffWorker` OnEnable에서 `Register` · OnDisable에서 `Release`, `StaffService.Spawn`은 `TrySnap`(가장 가까운 걸을 수 있는 칸, 반경 `snapRadius` 2m)으로 생성 위치를 붙임. 서는 · 대기 위치도 격자 칸(`StaffWorker.TrySnapWalkable`). 설정 `GameDatabase.NavGrid`. 만들 때 팝 연출 뒤 전체를 한 번 더 굽는다(시작 직후 크기 0인 모듈 장애물 보정).
- **main 머지**: 벨트(씬 루트에 생김)의 막는 상자 충돌체도 장애물로 모은다(`SiteNavGrid.Collect`). 벨트 설치 · 철거 때 `ConveyorBelt`가 `NotifyObstacleChanged`를 불러 경로 둘레 타일만 다시 굽고(예전 NavMeshObstacle carving 대신) 그 방을 지나던 알바만 길을 다시 찾는다. 벨트 자리에 선 알바는 `BeltPlacer.PushPeopleOff` → `StaffWorker.Warp`(`NavCrowd.Warp`). `Ensure`는 **열린 칸이 생긴 뒤에만** 만든다 — Game 씬 시작 연출 중(열린 칸 0)엔 null, 알바는 첫 길찾기 때 늦게 등록한다.
- **주의**: 격자 장애물은 `SiteNavGrid`가 **충돌체**(`OverlapBoxNonAlloc`)에서 모은다 — 소품 충돌체를 없애면 A* 길이 소품을 지나가므로 장애물 입력(`INavObstacleSource`)을 데이터로 바꿔야 한다(미정).

#### StaffSpawnPoint
[Staff/StaffSpawnPoint.cs](../Scripts/Staff/StaffSpawnPoint.cs)

- **역할**: 사무실 모듈 안의 알바 생성 위치 — 사장실 책상 책상 건너편 (PC 존 바로 앞, PC 쪽을 바라봄).
- **동작**: 켜질 때 static `Current`에 스스로 등록한다. `StaffService.Spawn`이 쓴다.
- **연결**: `StandardModules`가 사무실 모듈 프리팹에 붙인다.

#### RestTrashCarry
[Staff/RestTrashCarry.cs](../Scripts/Staff/RestTrashCarry.cs)

- **역할**: 휴게실 쓰레기 줍기 · 버리기 (씬 상태 객체). 플레이어 손에 든 쓰레기(맨 아래부터)와 모델별로 꺼 둔 쓰레기 풀을 갖는다.
- **연결**: `RestTrash`(소파 쓰레기) · `TrashBinZone`(버리기). `GameLifetimeScope`가 `new RestTrashCarry(resolver)`로 등록.

#### StaffZones
[Staff/StaffZones.cs](../Scripts/Staff/StaffZones.cs)

- **역할**: 구역 담당제 (성 맵 · 레일이 깔렸을 때, GDD 13.1). 구역마다 2명부터 채우고 남는 알바는 밀린 구역으로 보낸다. 집기는 자기 구역에서만, 내려놓기는 어디든. 임시 알바(대방출)는 나누지 않는다.
- **동작**: `Tick`이 10초마다 `Split`(구역별 인원) · `Order`(할 일 있는 구역 차례, 30초마다 돌림)로 알바 `WorkZone`을 정한다. `Covers(worker, point)` = 그 알바가 그 자리에서 집어도 되나. `Active` = 성 맵이고 레일이 있다(새 물류센터는 기차가 달릴 때만). 새 물류센터는 최근 20초 안에 기차 짐이 온 구역만 연다(`Needed`).
- **연결**: R15 — 원본 정적 클래스 → `FullMapLifetimeScope` 함수 등록(`FullMap` · `RailTrack` · `RailNetwork` · `TrainService` · `Registry<LandmarkSorter>` · `Registry<RailStation>`), 다른 씬은 null. 나누는 규칙 `Split` · `Order`만 정적(테스트용). 쓰는 곳 `StaffTargeting.Find` · `StaffWaitSpot.WaitsAt`.
- **주의**: 상자 수를 세는 새 코드는 더미 + 선반 + 손 + 기차를 모두 더할 것. 물류 측정은 메뉴 `APC/Test/성 물류 …`(`CastleFlowProbe`).

#### StaffFlight · SpeechBubble
[Staff/StaffFlight.cs](../Scripts/Staff/StaffFlight.cs) · [Staff/SpeechBubble.cs](../Scripts/Staff/SpeechBubble.cs)

- **역할**: `StaffFlight` = 대포로 날아가는 알바 한 명의 포물선 · 꼬리 · 착지(`Landing`: 보통 · 낙하산 · 머리부터 처박힘). `SpeechBubble` = 떠나는 임시 알바의 한마디(한 번에 최대 3개 · 2.5초 · 줌아웃하면 숨김).
- **연결**: 둘 다 `CannonShow`가 쓴다. `StaffFlight`는 알바의 `cannonShow`에서 색(`Paint`) · 연기(`Smoke`)를 받는다. `SpeechBubble.Showing`(떠 있는 말풍선 목록 + `CameraRig` · `LogisticsConfig`)은 `CannonShow`가 하나 들고 `Say(showing, …)`로 넘긴다 (R15, 원본 정적 목록 · `CameraRig.Instance`).

### 7.12 Staff/Worker — 알바 한 명

#### StaffWorker
[Staff/Worker/StaffWorker.cs](../Scripts/Staff/Worker/StaffWorker.cs)

- **지게차 열쇠 — 바뀜**: 지게차 직무 없음. `keyParts`(파트 비트, 세이브 `keyParts`) · `CanHoldKey`(보관 Sort · 상차 Pick만) · `HasKeyForPart` · `SetKeyForPart` · `HasKey`(지금 직무 + 지금 파트) · `KeyChanged`(다시 판단). `SetRoleForPart`가 하차 · 분류 · 대기로 바뀌면 그 파트 열쇠를 지움. 일 범위는 직무 그대로, 아래 `NeedsYard` · 대기 말풍선이 `Role == Forklift` 대신 `HasKey`. `KeyReturnRole` 삭제. 불러오기: 옛 지게차 직무 → 대기 명단(`RestoreState`). 옛 설명 — (사용자 — GDD 7.8): 지게차 직무 = 그 파트 열쇠, 타고 있는지는 `riding`으로 따로(`Riding` · `CountRiding`). `ApplyRide`가 모습 · 적재량(탔을 때만 × 4) · 상자 자리 · 그림자를 맞춤. `Think` 맨 앞 `NeedsYard`(빈손일 때): 열쇠 있는데 안 탐 → `GoYard`로 구역까지 걸어가 탐(서 있는 지게차가 없으면 `Hold`로 기다림), 탔는데 열쇠 없음 · 쉬러(`WantsRest`) · 퇴근 · 해고 → 배달을 먼저 끝낸 뒤 구역에 세우고 내림. `KeyReturnRole` = 열쇠를 받기 전 직무(HUD에서 거두면 여기로, 저장 안 함 — 모르면 대기실). 옛 '그 자리에 세워 두고 쉬기'(`ParkForklift` · `GoBackToForklift`) 삭제, 꺼지면(`OnDisable`) `riding = false`.
- **파트별 직무**: `partRoles[3]`(오전 · 오후 · 새벽, null = 그 파트 퇴근). `GetRoleForPart(part)`(파트 0 = 첫 직무) · `SetRoleForPart`(StaffService만) · `InReserve`(셋 다 null) · `Shifts`(칸에서 계산한 비트, 읽기만) · `WorksPart`. `Setup(role)`은 세 칸 모두 그 직무(Idle이면 비움). 지금 직무 `Role`은 `StaffService.ApplyPart`가 파트마다 `Assign`으로 바꾼다. 세이브 `SavePart`(1 ~ 3, 0 = 대기) · `RestoreState(part, role, key, workedToday, …)` — 1명 1파트라 직무 + 파트 두 칸만.
- **역할**: 알바 1명. 플레이어와 같은 `Interactor` · `CarryStack`을 쓰고, 이동은 부지 A* 격자(`StaffNav` · `NavCrowd`)로 한다 — NavMeshAgent 삭제 ([GDD 10](GDD.md#11-알바생)).
- **지게차 직무**: `SetRole(Forklift)` = `Interactor.Forklift` · 자식 `Forklift`(Prop `Forklift` + 포크 `Plastic_Pallet`, M_Prop, 꺼진 채) 켬 · 스택 바닥 `ForkliftAnchor`(팔레트 위) · `CharacterAnimator.UseRiding`. 작업 존 = `TruckPickupZone`(D 트럭) · D 랙 `ShelfZone`, 트럭 예약 수 = `LargeRoom`. 적재 4 고정 (`StaffRules.GetCarry`).
- **판단 분산 · 대기 위치 재시도** (알바 100명 프로파일): 판단 타이머는 고용 때 무작위로 시작하고 되감을 때 위상을 지킨다(긴 프레임 한 번에 전원이 같은 프레임에 판단하게 굳던 문제). `Park`가 대기 위치를 못 찾으면 1초(`ParkRetryDelay` `임시`) 동안 다시 찾지 않는다 — 일 찾기(`Find`)는 그대로 0.25초마다. 후보 목록 · 정렬은 정적으로 재사용.
- **알바 최적화**: ① 예약은 람다 대신 필드(`Reservation` 종류 · `reservedTruck` · `reservedItem` · `reservedCount` · 알바마다 `reservedPlan` Dictionary 재사용) — `StillValid`가 판단마다 풀고 다시 잡아 클로저 · Dictionary가 쌓이던 것. ② 경고 로그 2개(길 없음 · 존 밖)는 `EditorWarning`(`[Conditional("UNITY_EDITOR")]`) — 빌드에선 문자열 · 스택트레이스 없음. ③ `FinishWork` · `Abort`는 다음 판단을 0 ~ 간격 절반 뒤로 흩는다(`ScatterNextThink`, 같은 프레임에 끝난 알바끼리 위상이 묶이던 것). ④ 바닥 붙이기 `TrySnapWalkable`: A*면 격자 칸 하나(장애물을 알바 반경만큼 키워 구웠으므로 소품 검사 포함 — `SamplePosition` · `CheckCapsule` 없음), NavMesh면 `SamplePosition` + `ClearOfProps`(=`IsClear`)를 다른 알바 검사 **뒤에**. ⑤ 대기 위치로 가다 부분 경로로 못 닿았어도 존 근처(`NearAnyZone`)가 아니면 그 자리에서 `Parked`(예전엔 멈췄다 다시 골라 또 걸어감), 존 근처면 `Hold` + 1초 쉬기. ⑥ 측정용 `PathPending` · `Parking` · `TakeMaxThinksPerFrame`(`PerformanceHUD`). ⑦ (오후) 판단 예산 `TakeThinkBudget` — 한 프레임에 `StaffRules.maxThinksPerFrame`(15 `임시`)명까지만 판단, 넘으면 다음 프레임(Update 순서가 앞인 알바 우선 — `shortcut`). ⑧ 할 일 없음(대기 중 · 들고 있는데 배달할 곳 없음)이면 다음 판단을 `idleThinkMultiplier`(4 `임시`) × 간격 × 0.75~1.25 뒤로(`IdleBackoff`). ⑨ 직무별 존 목록 `RoleZones`(StaffRole 순서) · 배달용 `DropZones`(슬롯 있는 CargoZone) — `InteractionZone.ListVersion`(존 켜기 · 끄기마다 +1)이 바뀔 때만 다시 나눔(`RefreshZoneLists`). 나누기는 종류만 보는 `CouldBeRoleZone`(IsRoleZone을 바꾸면 같이), 지금 상태 조건(반품 focus · 랙 품목)은 `Find`에서 IsRoleZone이 그대로 본다.
- **판단 차례 큐**: 한 프레임 판단 수가 `maxThinksPerFrame`(15)를 넘으면 `ThinkQueue`에 서고, 다음 프레임 예산은 먼저 선 알바부터 받는다(`TakeThinkBudget`). 옛 방식은 Update 순서가 앞인 알바가 늘 먼저 써서 TycoonTest 100명 · 20FPS 아래에서 뒤쪽 상차 알바가 영영 판단을 못 했다. 상한 안이면 예전과 같다.
- **동작**: 상태 `Phase` = `Idle / Moving / Working / Parked / Waiting`. 집는 곳은 직무로 정한다 (하차 `TruckPickupZone`, 보관(`Sort`) `StorageZone` 중 Pallet · Repacked, 상차(`Pick`) `ShelfZone`, 반품 = Returns · Trash `StorageZone` + 재포장 테이블). **반품 알바**(`ReturnsWork`): 막히는 곳부터 — `TrashFull`이면 쓰레기 출력에서 줍기 → 재포장(`TryGauge`: 가장 가까운 `RepackTable.HasWork` 테이블 슬롯으로 가서 `gauge`로 두고, `HasWork`인 동안 서 있음) → 반품 팔레트에서 줍기 → 쓰레기 줍기 (`ReturnsFocus`로 `IsRoleZone`을 좁힘). 적재 = `StaffRules.returnsCarry` 12 (스탯 무관, `SetRole`에서). 내려놓는 곳은 들고 있는 화물을 받는 존(`CargoZone.CanReceiveAny`)이라서, 역할을 바꿔도 화물은 원래 목적지로 간다. 가장 가까운 빈 `WorkSlot`을 출발할 때 예약하고, 도착하면 `Interactor.Target`을 그 존으로 두고 `AllowDrop` · `AllowPick`을 작업에 맞춘다. 옮길 것이 `workIdleTimeout`(0.5초) 동안 없거나 가득 · 빈손이 되면 작업을 끝낸다. 예약은 3역할 공통 ([GDD 7.5](GDD.md#84-수요-계산)): 출발할 때 가져갈 만큼 `Reserve`로 잡고, 출발할 때 잡은 예약은 **도착 뒤에도 유지**하고 집은 만큼만 줄인다(`ConsumeReservation`). 존은 내줄 때 남의 예약만 빼고 보도록 `Interactor.Reserved(존, 품목)`(=`OwnReservation`)을 더한다 (도착 즉시 풀면 집기 전 0.5초 사이 다른 알바가 가져가 둘 다 헛걸음 · 상차 정지). 남은 것은 `ReleaseAll` → `ReleaseReservation`. 해제는 `reserved` 종류별 switch (예전 `releaseReservation` 람다). 하차 = `InboundTruck.Reserve`, 분류 = `Warehouse.ReserveShelfSpace` + `SharedStorage.ReserveBoxes`(`PlanForShelves` 품목별, 상자를 잡은 더미는 `reservedStorage`), 피킹 = `OrderService.Reserve`.
- **연결**: `Setup(role, stats, costume)`(`StaffService.Spawn`이 부른다), `SetRole`은 `Setup` 안에서만 (직무 변경 삭제 적재 = `StaffRules.GetCarry(role, carry)` — 반품 12 · 지게차 = 힘 적재량 × `forkliftCarryMultiplier` 4 `임시`), `Fire`(해고), `Role` · `Stats` · `State` · `Stack` · `Number`(고용 순 번호, `DisplayName` = `알바 N`) · `Fired`. 설정값은 `StaffRules`.
- **주의**:

  - 가는 중 대상이 사라지면 예약을 풀고, `thinkInterval`(0.25초)마다 다시 고른다. 가는 중 확인(`StillValid`)은 예약을 그대로 두고 확인한다(존이 자기 예약을 더함).

  - **알바 상호작용 개편**: 작업 자리(`WorkSlot`)는 예약하지 않는다 — 존 안에서 멈추면 일한다(플레이어와 같음). 존 고르기 `Find` = 서는 위치 후보까지 거리 + 그 존을 맡은 같은 직무 수 × 벌점, 인원 상한 없음. 벌점 = 집을 때 `workCrowdPenalty`(24m `임시`) · 내려놓을 때 `crowdPenalty`(4m). 집을 때는 거기서 집어 나르는 중인 알바(`pickZone`)도 맡은 것으로 센다. 분류 알바(`NearestScanStation`)도 같은 벌점. 서는 위치 `ChooseStand` = 후보 중 덜 붐비는 곳 → 다 차면 `standSpacing`(0.5m)씩 넓혀 존 안 · 네비메시 위 빈 곳, 가장자리에서 `zoneEdgeMargin`(0.3m) 안. 재포장 테이블만 1명(`RepackTable.TryClaim`). 화물 예약(트럭 · 선반 빈자리 · 주문 수요)은 그대로.

  - 할 일이 없으면 `Park` — **기다리는 알바가 가장 적은 작업 구역**(`QuietestWaitZone`, 같으면 가까운 곳 — 그 직무 구역부터, M50-8. 대기실 알바는 화면에 없어 해당 없음) 가장자리에서 바깥으로 `waitOffset`(0.6m) 비켜 선 곳(겹치면 변을 따라 `waitSpacing` 0.6m씩 옆으로)에서 `Parked`. 구역 3곳을 봐도 자리가 없으면 생성 지점 근처, 길이 없던 구역은 다음 고르기에서 뺀다. 대기 중엔 아무 존도 막지 않는다.

  - 도착 후 3초 + 대기 시간 동안 존이 잡히지 않으면 경고 로그 `작업 지점 … 밖에 있습니다`.

  - **옷장** (2026-12-28): `Wear`가 입은 모델만 `Model` 아래 두고 나머지는 알바 옆 꺼진 `알바이름 Wardrobe`로 옮긴다(걸을 때 자식 수만큼 비싸서). 알바가 지워지면 같이 지움 — 모델은 `models` · `Model`로 찾고 자식에서 찾지 않는다.
  - 외형 (GDD 10.1): 프리팹 `Model` 아래 `models` = [0] `uniformT`(물류 유니폼) · [1..] macaron · rabbit · macaron2 · **oceansunfish · takoyaki**(코스튬, M22 — Animator `Character`, fbx 아바타 `Create From This Model`, 재질 `M_Char_worker_oceansunfish`(조개 메시 `M`만 `M_Char_worker_oceansunfishM` = 텍스처 `oceansunfishM_P`) · `M_Char_worker_takoyaki`) · **minticecream**(`CharacterArt.Model`로 추가 — 재질 `M_Char_worker_minticecream` = `worker_minticecream_P.psd`, 아바타, Read/Write 켬) · **mushroom**([7] — 같은 방식, 재질 `M_Char_worker_mushroom` = 민트 재질 복사(APC/Toon) + `worker_mushroom_P.psd`, fbx 애니 Generic · 아바타 · Read/Write 켬) · **puppy**([8] — 같은 방식, 재질 `M_Char_worker_puppy` = 버섯 재질 복사(APC/Toon) + `worker_puppy_P.psd`. 꼬리 = `Character.controller` 2번째 레이어 `Tail`(가중치 1, Override, 마스크 `PuppyTail.mask` = `Bip001 Tail` 줄기만) 상태 `wag` = `Ani/puppy_tail.anim`(루프 켬, 0.47초) — 다른 모델엔 그 뼈가 없어 영향 없음. `.bip`은 Unity가 못 읽어 안 씀). 코스튬 fbx는 Read/Write를 켜야 `SkinnedCombine`이 메시를 합친다. `APC/Art/Apply Character Models`의 `Workers` 배열엔 3개뿐이라 그 메뉴로 다시 만들면 macaron2 · oceansunfish · takoyaki · minticecream · mushroom이 빠진다(프리팹은 손으로 관리). macaron2 = macaron 모델 복제 + 재질 `M_Char_worker_macaron2`(텍스처 `macaron2_P`) — 텍스처만 다른 코스튬은 이렇게 모델을 복제해 재질만 바꾸고 `models`에 넣는다. 마카롱 두 모델의 Animator = `Character_Macaron.overrideController`(`Character.controller`에서 `idle`만 `idle_macaron`, 루프 켬). SBS는 플레이어 아바타 `player_SBS`로 옮겨 빠짐. `Setup`에서 `costume`이면 코스튬 중 무작위, 아니면 유니폼을 켠다 (`Costume`). 역할 색은 모델이 아니라 발밑 원판 `RoleRing`(`body`)에 칠한다. 퇴사 연출은 `Model`째 뛴다. (4.5): 원판은 `DecalBatch.AddRing(body)`로 모든 알바 것을 메시 하나로 그리고 `body` 렌더러는 끈다 — `SetColor`는 `Decal.Color`만 바꾼다(묶음이 없으면 옛 MaterialPropertyBlock). 퇴근 중(`leaving`)엔 판단(`Think`)을 건너뛰고 길만 따라간다.

  - 해고(`Fire`): 바로 `StaffService` 명단에서 빠진다. 배달하러 가는 중 · 내려놓는 중이면 끝내고, 아니면 일을 멈춘다. 손에 화물이 있으면 배달부터 하고, 빈손이 되면 `Leave` — 생성 지점으로 걸어가 도착하면 `Destroy`.

  - 모듈 재배치(GDD 4.3): `SiteGrid.OnMoved` → `Repath`. 가던(`Moving`) · 기다리던(`Parked`) · 일하던(`Working`) 작업 지점이 1m 넘게 옮겨갔으면 그 지점으로 다시 간다 (`Working`이면 `Moving`으로). 예약 · 대상 존은 모듈과 같이 옮겨지므로 그대로.

  - 알바비 · 근무: `PartShare`(이번 파트 비율, 고용 파트는 남은 시간 비율) · `DayShare`(오늘 근무 파트 수) · `partRoles`(`StaffRole?[3]`, 오전·오후·새벽 파트별 직무 또는 `null` 보관함). `GetRoleForPart(part)` / `SetRoleForPart(part, role)` / `ApplyRole(role)`. `SetOffDuty(true)` = 퇴근(생성 지점 복귀 후 비활성), `false` = 켜고 팝 연출 · 다시 판단. 보관함 대기 중(`null`)일 때도 비활성이지만 일급은 동일하게 정산(`CountPartWorked`). `Quit` = 탈주 · 퇴사. **M44-6 퇴사 판정**: `QuitStreak`(최대치로 파트를 끝낸 연속 일) · `Discontent`(= min(3, 연속)) · `JudgeQuit(날)` = 최대치면 그날 처음일 때만 연속 +1 → 연속 ≥ `StaffRules.quitStreakDays`(4) 확정 또는 확률 연속 × `quitChancePerDay`(0.2), 최대치 아니면 0. 세이브 `StaffSave.quitStreak` · `quitDay`.

  - 후보 및 고용: `Candidates`(`StaffCandidate` — 초기/추천 직무 없이 스탯 + `Costume` + `Hired` + `Free`). `TryHire(candidate, out block)` = 막히지 않으면 `StaffRole.Idle`(대기실 = 명부 보관함)로 생성, **화면에 없음**(`HideInReserve` = 퇴근 + 꺼짐) — 직무를 받으면 `ApplyPart` → `SetDuty`가 인사 담당실 생성 지점에서 켠다. `MoveToReserve`는 배달 뒤 걸어 나가 사라짐. 대기 명단은 일급도 없음. **파트별 직무**: `AssignRole(worker, part, role)` = 그 파트 칸만 바꿈(null = 그 파트 퇴근, 잠긴 직무 · 그 파트 빈 지게차 없음이면 false), `Assign(worker, role)` = 지금 파트 칸(끌어서 배치 · 튜토리얼, 사무실 전이면 세 파트, Idle = 보관함), `MoveToReserve` = 세 칸 비움. `ApplyPart(worker, part)` = 보관함 → Idle 출근(인사실 근처) · 그 파트 직무 → 그 직무로 출근(`StaffWorker.Assign`) · 없음 → 퇴근, 파트가 바뀌면 `ApplyDuty`가 모두에게. `SetShift`(디버그) = 그 파트 칸 켜기(지금 직무) · 끄기. `IsInReserve` · `CountReserve` · `CountReserveForPart`(그 파트 칸이 빈 수) · `CountRoleForPart` · `HasFreeForkliftForPart`. 고용(`Spawn`)은 지금 파트 칸에만 직무(Idle이면 보관함).

  - 프리팹에 충돌체가 없고 회피를 끈다 (`StaffWorkerPrefab`, 머리 위 `UnpaidIcon` 꺼진 채). 플레이어 · 알바와 겹쳐 지나간다.

#### StaffState · 상태들
[Staff/Worker/StaffState.cs](../Scripts/Staff/Worker/StaffState.cs) · [Staff/Worker/StaffWorkStates.cs](../Scripts/Staff/Worker/StaffWorkStates.cs) · [Staff/Worker/StaffTripStates.cs](../Scripts/Staff/Worker/StaffTripStates.cs) · [Staff/Worker/StaffRestStates.cs](../Scripts/Staff/Worker/StaffRestStates.cs)

- **역할**: 알바 상태 (State 패턴). 상태 객체는 데이터 없이 하나씩만 있고(공유), 알바별 데이터는 `StaffWorker`의 부품에 있다. 화면에 보이는 단계는 `StaffWorker.Phase`(Idle · Moving · Working · Parked · Waiting · Resting).
- **동작**: `Idle` · `Waiting` · `Parked` = 판단(`ThinkState`). `WorkTrip` · `Work` = 일하러 가기 · 일하기(가는 중 대상이 사라지면 예약을 풀고 다시 고름). `ParkTrip` = 대기 위치로, `LeaveTrip` = 퇴근, `YardTrip` = 지게차 주차. `RestTrip` → `RestQueue` → `QueueWaiting` → `Rest` = 휴게실(정원 · 빈 의자 · 간식, 자리가 없으면 화난 채 기다리다 `RestRunawaySeconds` 뒤 도망).
- **주의**: 상태 클래스에 알바별 필드를 두지 않는다 — 모든 알바가 같은 객체를 쓴다.

#### StaffJob · StaffDuty · StaffMover · StaffStress · StaffWaitSpot · StaffTargeting · StaffThinkBudget
[Staff/Worker/StaffJob.cs](../Scripts/Staff/Worker/StaffJob.cs) · [Staff/Worker/StaffDuty.cs](../Scripts/Staff/Worker/StaffDuty.cs) · [Staff/Worker/StaffMover.cs](../Scripts/Staff/Worker/StaffMover.cs) · [Staff/Worker/StaffStress.cs](../Scripts/Staff/Worker/StaffStress.cs) · [Staff/Worker/StaffWaitSpot.cs](../Scripts/Staff/Worker/StaffWaitSpot.cs) · [Staff/Worker/StaffTargeting.cs](../Scripts/Staff/Worker/StaffTargeting.cs) · [Staff/Worker/StaffThinkBudget.cs](../Scripts/Staff/Worker/StaffThinkBudget.cs)

- **역할**: `StaffWorker` 한 명의 부품.
  - `StaffJob` = 지금 맡은 일감(대상 존 · 서는 위치 · 일 종류(집기 · 내려놓기 · 분류 · 수리) · 집을 수 · 작업 시간 + 화물 예약).
  - `StaffDuty` = 근무 칸(파트별 직무 · 지게차 열쇠 · 시급 · 일급 비율 · 밀린 일급) — 몸과 무관한 명부 데이터라 `StaffService` · 명부 UI · 세이브가 이것만 본다.
  - `StaffMover` = A* 이동(`StaffNav` 격자, crowdId · 마지막 목적지 · 길 실패). 길 요청 수 · 길 없음 수는 `PerformanceHUD`가 읽는다.
  - `StaffStress` = 스트레스(옮기기 · 분류 · 지게차마다 오르고 휴게실에서 줌, 휴게실이 있을 때만) + 못 쉰 시간. 새 물류센터(GDD 10.5)는 처음부터 오르고, 분류 알바는 `OnDropped`가 넣은 상자 수로 세고, 놀이터가 있으면 덜 오른다. 가득인데 `RestTripState.HasSpot`이 없으면 줄 서기 · 도망 대신 `StaffWorker.SetTired` → `ApplyPace`(걷기 · 집기 속도 × `CenterConfig.TiredPace`).
  - `StaffWaitSpot` = 할 일 없을 때 대기 위치(기다리는 알바가 가장 적은 작업 구역 가장자리에서 `waitOffset` 비켜, 겹치면 `waitSpacing`씩 옆으로). 수리 알바는 수리소 앞 · 크레인 · 작업대를 번갈아 들러 일하는 자세(`BeginVisit` ~ `EndVisit`, 남이 있는 기계는 뺌).
  - `StaffTargeting` = 갈 존 · 서는 위치 고르기(직무별 존 목록 · 몰림 세기 · 분류 · 수리 대상).
  - `StaffThinkBudget` = 한 프레임 판단 수를 `MaxThinksPerFrame`으로 묶고, 못 쓴 알바는 다음 프레임에 먼저.
  - `StaffCommute` (R15, `worker.Commute`) = 대포로 오는 상태(새 물류센터): `Flying` · `Temp`(대방출, 이동 × 1.5). `Launch` → `Land`, 임시 알바만 `Board` → `Vanished`. 나는 동안 판단 · 길찾기를 멈춘다. 퇴근 · 체력 · 일당은 삭제(N0-3).
- **성 맵 이동** (R15): `StaffMover`의 `GoAround`(역에 선 기차를 돌아감) · `Reached` · `BesideTrain`. 거의 다 찬 손(`OnFootFill` 80%)이나 기차를 30초 기다리면 걸어서 나른다(`onFoot`). `StaffTargeting.Find`가 `StaffZones.Covers` · `RideFrom`(어느 역에서 탈지) · 승강장 · `FreeDistrict`를 본다. 이동 속도 = 능력치 × `CastleWorks.WalkScale` × `Commute.SpeedScale`, 드는 수 = 힘(발표 시안만 `StaffCarryAt(0)`이 상한).
- **연결**: `StaffThinkBudget`만 Game 스코프 Scoped 등록(알바가 `[Inject]`), 나머지는 `StaffWorker`가 만든다.
- **주의**: 대기 중엔 아무 존도 막지 않는다. 전체 맵에서는 레일 위(`RailTrack.OnTrack`) 자리를 대기 · 작업 자리에서 뺀다.

### 7.13 Site — 부지 · 오브젝트 · 시안

#### MapBoard
[Site/MapBoard.cs](../Scripts/Site/MapBoard.cs)

- **역할**: 사장실 뒷벽 지도 — 다음 센터로 가는 입구. 다음 센터 규칙은 기획 미정이라 알림만.
- **동작**: `GaugeZone` — 앞에 서서 게이지가 차면 토스트. `IsOpen` = 최대 레벨 + 누적 번 돈 ≥ `earnedRequired`(₩573,000 `임시`) → '다음 센터는 준비 중이에요', 아니면 'Lv.15에서 ₩573,000을 벌면 열려요'. 잠긴 동안 `board`를 회색(`_BaseColor` 프로퍼티 블록), 열리면 원래 색.
- **연결**: `Module_OfficeSuite` `Content/Map`(판 `Board` 6 × 2m · 존 `MapZone` 2.2 × 1.9m).

#### Area · Areas
[Site/Area.cs](../Scripts/Site/Area.cs) · [Site/Areas.cs](../Scripts/Site/Areas.cs)

- **역할**: 공간 하나(`Area`)와 공간 찾기 씬 서비스(`Areas`). 놓기 · 세이브 · 벨트 · 알바는 `SiteModule` 대신 이것만 본다. 지금 공간을 만드는 색인은 모듈 칸 — 자유 배치가 오면 `Areas`의 색인만 바꾼다
- **동작**: `Area` = 월드 `Bounds`(m) · `Zone`(`SiteLayout.ModulePlacement.zone`, 빈 바닥은 Empty) · `IsOpenFloor` · `IsRoom` · `InsideWalls` · `TryRoomRect`(방 안쪽, 옛 `ObjectPlacer.RoomRect`) · `Content` · `Owns(c)` · 안의 기능 `Inbound`/`Outbound`/`Yard`/`Floor`/`HasBay`(매번 `GetComponentInChildren(true)` — 칸은 놓는 오브젝트라 캐시 안 함). 위치 · 회전은 그때그때 읽는다. `Areas` = `At(위치)` · `Find(id)`(잠긴 건 null, 꺼진 건 포함) · `Of(놓인 것 / 모듈)` · `Open` · `All`
- **연결**: `GameLifetimeScope`에 함수 등록(`SiteGrid` → `SiteExpansion` → `Areas` 순환 검사를 피함). 쓰는 곳 `ObjectPlacer` · `GameSave` · `StaffNav` · `ConveyorBelt.Touches` · `OutboundBay` · `SharedStorage` · `RoomSign` · `ForkliftYard.Close` · `SiteWalls` · `SiteBackground` · `SiteExpansion` · `ModulePanel`
- **주의**: 새 배치(`SiteLayout`)를 넣으면 `zone`을 꼭 고른다 — 비워 두면 None이라 아무것도 못 놓는다
- **구조**: `Module_이름` (SiteModule) → `Floor`(걷는 바닥, 충돌 있음) + `Content`(존 · 시설을 넣는 곳). 루트 위치 = 차지하는 칸들의 중심.
- **`Kind`** (GDD 4.3): `Fixed`(사무실 · 쓰레기장 · 하차 · 상차) / `Empty`(빈 공간 `Module_Empty`) / `Movable`(보관 `Module_ShelfArea_A~D` · 반품 `Module_Returns`). M12-2 재배치가 쓴다. `StandardModules.Builders`가 정한다.

#### IPlacementSpace · GridPlacementSpace
[Site/IPlacementSpace.cs](../Scripts/Site/IPlacementSpace.cs) · [Site/GridPlacementSpace.cs](../Scripts/Site/GridPlacementSpace.cs)

- **역할**: 바닥 차지 질의 — 열린 바닥 · 걷는 바닥 · 몸체 사각형 · 몸체 겹침 · 벨트 자리를 월드 좌표(m)로. 놓기 · 벨트 · 알바는 칸 집합을 직접 보지 않는다. 자유 배치가 오면 구현만 바꾼다
- **동작**: `GridPlacementSpace` = 열린 바닥은 `SiteGrid` 모듈 칸, 몸체는 `ObjectDefinition.body` 사각형(회전 반영), 벨트 자리는 경로가 지나는 1m 칸(0.25m씩 따라감). 몸체 · 벨트는 등록소를 그때그때 훑는다. 부지 없는 씬에서 `IsWalkable` = true
- **연결**: `GameLifetimeScope` 함수 등록(`IPlacementSpace`). 쓰는 곳 `ObjectPlacer`(`CanPlaceAt` · 고르기 · 그리기) · `BeltPlacer`(`IsOpen` · `OpenRects`) · `StaffWorker.ChooseStand`(`IsWalkable`)

#### SiteGrid
[Site/SiteGrid.cs](../Scripts/Site/SiteGrid.cs)

- **역할**: 씬의 부지. 붙은 모듈 목록(`Entries`)과 열린 칸 집합을 관리한다.
- **동작**:

  - `Awake`: Build Site가 구운 시작 모듈들의 칸을 연다. 씬 목록에 없는 config 구역(씬을 구운 뒤 늘어난 `Store7~9`)은 빈 항목으로 더한다 (없으면 `Place` · `Unlock`이 실패).

  - `Unlock(id)`: **같이 해금되는 묶음 전체**를 연다 — 묶음 안 어느 id를 넘겨도 같다. 모듈마다 config에서 배치를 찾아 만들고, 칸을 열고, 팝 연출 후 `OnUnlocked`를 보낸다(모듈마다 한 번). 새로 붙은 모듈이 없으면 false.

  - `IsWalkable(위치)` / `IsAreaWalkable(중심, 반지름)`: 열린 칸 안인지 (반지름은 네 모서리로 검사). `SetExtraWalkable(cells)`로 준 칸도 걸을 수 있다 (시작 전 빈 땅 · 입구).

  - 시작 순서(`StartSequence`): `Park(id)` = 씬에 놓인 모듈을 꺼서 잠금(`Awake` 전에 불러야 칸이 안 열림) → 나중 `Unlock`은 새로 만들지 않고 그것을 켠다(손으로 고친 회전 등 유지). `OpenCell(cell)` = 모듈 없이 칸만 열고 `OnUnlocked("")`.

  - `IsCellOpen(cell)`: 칸 (열, 행)이 열렸나 (인접 확인용).

  - 빈 공간: `Unlock`이 붙일 모듈의 칸에 있는 `Empty` 모듈을 **끈다** (`SetActive(false)`, instance는 남아 해금된 것으로 침 → 바닥 충돌체가 빠져 네비메시에서도 빠짐). 빈 공간 칸에 놓이는 1칸 모듈은 처음 칸이 차 있으면 `TryFindEmptyCell`(가장 가까운 빈 공간)에 붙는다 — 발판 자리와 같은 규칙.

  - 칸 조회는 **모듈 실제 위치**로 한다 (재배치 뒤 config `row` · `column`과 다름): `WorldToCell`, `CellCenter(cell)`, `ModuleAt(cell)`(켜진 모듈 — 여러 칸 모듈은 차지한 칸 모두), `Footprint(module)`(차지한 칸 RectInt, 회전 반영 · 홀수 크기만), `RestoreModule`은 여러 칸 모듈을 세이브 칸 대신 레이아웃 자리로(버그), `IsEmptyTile(cell)`, `TryFindEmptyCell(preferred)`, `IdOf(module)`. `OpenedCells` = 열린 칸 전부 (`SiteWalls`가 씀).

  - `ApplyArrangement(모듈 → (칸, yaw))`: 자리나 방향이 바뀐 모듈만 옮기고 돌림 + 팝, 하나라도 바뀌면 `OnMoved`. `YawOf(module)` = Y 회전을 0 / 90 / 180 / 270으로.

#### SiteWalls
- **고침 ('상 · 하차 벽이 불규칙하게 빔')**: `IsTruckSide`가 빈 바닥 칸 Content 아래 벽 오브젝트의 베이까지 세어, 칸 회전에 따라 칸 가운데 벽이 6m씩 엉뚱하게 비었다 → `IsModuleBay`(`PlacedObject` 안 베이는 뺌). 벽 오브젝트의 틈은 `WallDoor`만.

[Site/SiteWalls.cs](../Scripts/Site/SiteWalls.cs)

#### WallDoor
- **다시 바뀜 (M54 팀원)**: `width` 다시 **6m**(입구 모델 폭 — 4m면 양옆 벽이 입구 기둥과 겹침). 대신 입구끼리 겹쳐 놓지 못하고 사이에 벽 한 칸(`ObjectPlacer.DoorGap` 1m).

[Site/WallDoor.cs](../Scripts/Site/WallDoor.cs)

- **역할**: 외곽 벽에 붙는 오브젝트(하차 · 상차)의 벽 문 — 이 자리(벽 줄 위) 가운데로 `width`(6m) 벽을 비움. 바깥 = 이 트랜스폼 −x.
- **동작**: `Registry<WallDoor>`, 켜고 끌 때 · `MarkDirty`(배치 화면 끌기 끝 · 되돌리기) → `Dirty` → SiteWalls가 다음 프레임에 다시 세움.
- **역할**: 부지 바깥 벽. 열린 칸과 안 열린 칸 · 부지 밖 사이 변에만 1m 조각(`wall_s` 앞 · `wall_l` 뒤)을 이어 세우고 꼭짓점에 기둥(`pillar_s` · `pillar_L`). 앞 / 뒤 = 변 바깥 방향이 카메라 쪽이면 앞(낮은 벽). **부지 맨 아래(남쪽) 변만 낮은 벽**, 나머지는 모두 높은 벽 — `IsBottomEdge` = 남쪽을 보는 변이고 그 열에 더 아래 **부지 칸**(잠긴 칸 포함, `SiteLayout.Modules`)이 없을 때 — 열린 칸만 보면 아래 칸이 잠겼을 때 중간 벽이 낮아짐 (수정). `IsFrontEdge` — 화면 왼쪽 아래(남, 행 +1) **와 오른쪽 아래(동, 열 +1)** 맨 바깥 변 모두 낮은 벽 (카메라 yaw −45° 기준, 같은 '그 방향에 부지 칸 없음' 판정). 하차 · 상차장 트럭 쪽 변은 비우되, 주차장 모델(가운데 10m)이 못 덮는 **양 끝 조각 1개씩 + 끝 기둥은 높은 벽**(`wall_outside_L`)으로 메운다 (틈). 앞(남 · 동) 낮은 벽 · 기둥 높이 × `lowHeightScale` 0.55(wall_s 3.6m → 약 2m, `임시`) — 벽에 붙은 캐릭터 얼굴이 보이게. 위쪽 로컬 축만 줄인다(`ScaleAlong`, fbx는 로컬 z가 위). 낮은 벽 = 지금 열린 구역의 남 · 동쪽 바깥 벽 전부(`IsFrontSide`, 단계와 상관없음) — 옛 `IsFrontEdge`(더 나가면 잠긴 부지 칸이 없을 때만)는 1단계부터 캐릭터를 가렸다. 창문(`window_outside`, 8m)은 높은 벽에만 — 낮은 벽 쪽 사무실은 `wall_outside_S` 조각. (사용자 — 벽 경계 빛 샘): ① 모든 조각 밑면을 바닥 타일 윗면(−0.4) 아래 `FloorTop` −0.42까지 늘림(`SinkBelowFloor`, 윗면 높이 그대로) — 밑면 y 0이 바닥보다 떠서 그 틈으로 건너편 바닥 가장자리가 보였다(밤 = 안 빛이 밖으로, 아침 · 파산 = 바깥 빛이 안으로) ② 창문 몸통 두께 0.6 → 벽 0.7m(× `WallDepth / WindowDepth`) + 중심을 벽 선에(`WindowInset` 1.8mm) — 벽 조각 끝면(팔레트 연두 칸)이 이음매에 세로 줄로 보였다. 기둥(`pillar_s` · `pillar_L`)만 가로 · 세로 × `PillarGrow` 1.01 `임시` — 사장실 벽(두께 0.6) 늘림 조각 끝면이 기둥 면과 같은 평면이라 z-fighting.
- **동작**: `Start`와 `SiteGrid.OnUnlocked` · `OnMoved`(하차장 이동, 회전)마다 `Walls` 자식을 지우고 다시 세운다 → 해금되면 칸 사이 벽이 사라지고 새 테두리에 생긴다. 하차 · 상차장 모듈(`InboundBay` · `OutboundBay`)의 주차장 쪽(모듈 로컬 −x) 변은 비운다.
- **연결**: Build Site `AddWalls`가 `SiteGrid` 오브젝트에 붙이고 Prop fbx · `M_Prop` · `M_Wall`을 연결한다.
- **안쪽 면 그라데이션**: 벽 조각만 `wallMaterial`(`M_Wall` = `APC/Flat` + `_WALL_GRADIENT` · `_WALL_CUTOUT`, 전엔 `APC/WallCutout`), 기둥 · 창문은 `material`. `Start` · `OnValidate`(인스펙터 수정 즉시, Play 중 포함)에서 `gradientBottom`(**238, 219, 183** — 옛 그라데이션의 벽 가운데 높이 색, 옛 234, 198, 154) · `gradientTop`(242, 235, 204) · `gradientStart`(0m) · `gradientEnd`(6.8m, 벽 2배)를 전역 `_WallGradientBottom` · `_WallGradientTop` · `_WallGradientStart` · `_WallGradientEnd`로 넘김 → 셰이더가 메시 로컬 +y 면(부지 안쪽)의 albedo를 Start 아래는 아래 색, End 위는 위 색, 사이는 높이에 비례해 섞음. 바깥 면 · 위 갈색 띠는 원래 색 — 띠는 높이 대신 **UV u < 0.2(`WALL_FACE_UV_MAX`) = 안쪽 면**으로 가린다 (새 `wall_outside_L/S`는 띠 높이가 3.696, 1.552m로 달라 옛 `WALL_BAND_BOTTOM` 3.6955m 하나로 못 맞춤).
- **주의**: 색은 `.linear`로 바꿔 넘긴다 — `Shader.SetGlobalColor`는 `Material.SetColor`와 달리 sRGB → 선형 변환을 안 해서, 그냥 넘기면 밝고 흐리게 나온다 (측정으로 확인). 화면 색은 조명을 받아 바뀐다: 해가 비치는 북쪽 벽은 넣은 색과 거의 같고(파랑만 약 8 낮음), 동쪽 벽처럼 해 반대쪽은 어둡다.
- **여러 칸 방**: 사무실 3 × 1(`Module_OfficeSuite`) — `IsOuterSide` = 그 변 바깥 칸(`Footprint` 둘레)이 **모두** 닫혀야 바깥 벽(일부만 열리면 방 벽 남김), `LinkTouchingSides`는 변 바깥 칸마다 `ModuleAt`으로 옆 방을 찾음.
- **방 판정**: `IsRoom`(public) = `Walls/OfficeWall_side_N`이 있는 모듈 — 휴게실 포함, `ModulePanel.IsRoom`도 이걸 씀(옛 판정 = 사장실 책상 있는 모듈). 같은 날 넣은 구역 노란 선(`BuildZoneLines`)은 사용자 요청으로 지움.
- **사무실 방 컷아웃**: `MarkOfficeWalls`는 Build마다 열린 사무실 방과 그 `OfficeWall_` 조각(렌더러 · 변 비트 `PieceBits` · 모서리면 `CornerCollider_` 곡선 충돌체)을 모으고, `UpdateOfficeWalls`가 `LateUpdate` 맨 앞에서 **매 프레임** 카메라 → 플레이어 몸 점 `OfficeBodySamples` 4개(CharacterController 발 ~ 머리) 선분을 켜진 조각마다 시험 — 곧은 조각 = 렌더러 경계 상자 `IntersectRay`, 모서리 = 그 뒤 `OfficeCurveHit`(보이는 메시 로컬 좌표 그대로 충돌체 공간으로 옮겨 `Collider.Raycast` — 충돌체는 같은 곡선을 높이 3m로 줄인 것이라 보이는 벽 3.46m와 같은 판정). **반 이상(2점) 가려질 때만** 닿은 조각의 변 비트(cap = 그 변, 모서리 = 두 변, 문 = S)를 뚫음, 방 안 · 밖 구분 없음. 이어 `LinkTouchingSides` — 뚫는 변 너머 칸에 다른 사무실 방이 붙어 있으면 그 방의 마주 보는 변도 뚫음(맞닿은 두 겹 = 한 벽, 원래 컷만 보고 한 번 옮김). 비트가 바뀐 방만 `ShowOfficeWalls(…, cut)` → `WallCutout.Force`. 같은 날 오전의 낮은 벽(`OfficeLow_`)과 방별 비교(`OfficeMode`)는 삭제. 첫 컷아웃 판정(칸 테두리 직선 + 끝 1.5m 여유 + 몸 가운데 한 점)은 둥근 모서리 빈 자리 · 방 밖 연장선도 벽으로 쳐(사장실 동남 구석에서 안 가리는 사무실 벽 6조각이 뚫림) 실제 벽 모양 판정으로 바꿈.
- **방 밖 바닥 띠**: `ShowOfficeWalls`가 `floor_{변들}` 이름 조각(`OfficeFloor_floor_X`, OfficeWalls `StripFloor`)을 그 변 모두가 바깥 벽일 때만 켜고, `basic_{변들}`(floor_basic)은 그 반대로 켠다 — 방이 바깥 벽까지 이어진 쪽만 사무실 바닥, 나머지 띠는 공장 바닥(걸어 다님).
- **방 안 늘 8 × 8**: 변 하나가 바깥 벽이면(마주 보는 변은 아님) `ShowOfficeWalls`가 벽 조각 · `Blocker_` · `CornerCollider_` · `RoomLabel` 전부를 바깥 벽 쪽으로 `OfficeShift`(1m = 바닥 한 줄) 옮긴다 — 방이 바깥 벽(안쪽 면 5.65m)까지 늘어난 만큼 반대 변이 1줄 들어와 타일 8줄 유지(벽 안쪽 면 4.3m · 두께 0.7m). 바깥 벽 쪽으로 켜진 `cap_X_Y`는 끝을 그대로 두고 옮긴 만큼 줄임(`PlaceShifted`). 처음 자리는 `officeBase`에 기억해 컷이 바뀌어 다시 불려도 누적 안 됨. 바닥은 축마다 5구간(띠 W · E / S · N · 가장자리 줄 L · R / D · U · 안쪽 0) `floor_{x}{z}` / `basic_{x}{z}`를 `InRoom`으로 켬 — 안쪽 줄이 비면 공장 바닥. 마주 보는 두 변이 다 바깥 벽이면 그 축은 안 옮김(1칸 폭 부지 없음). 놓기 판정 · 밀어내기 · 알바 길찾기는 켜진 벽을 읽어 그대로 따라옴. 모듈의 `Content`(방 안 오브젝트 부모)도 같은 만큼 옮겨 8 × 8 배치가 그대로 따라감 — 세이브 `ObjectSave.position`은 Content 기준이라 늘 옮기기 전 8 × 8 자리. 세이브는 월드 좌표(`PlacedObjectDto.world`) — 불러올 때 벽을 먼저 다시 세워(옮김 끝) Content 기준으로 되돌린다
- **방 모서리 둥근 바닥** ((5) 사용자): `OfficeCurveFloor_corner_XY`(OfficeWalls)는 이름에 `corner_`가 있어 `ShowOfficeWalls`가 모서리 `Wall_curve`와 같은 규칙(두 변 모두 바깥 벽 아님)으로 켜고, `OfficeFloor_`로 시작하지 않아 `PlaceShifted`로 방과 같이 옮긴다 — 바깥 벽에 붙은 모서리는 평 타일만.
- **기둥 컷아웃 제외**: 북 · 서쪽을 보는 변(트럭 쪽 빈 변 포함, `backCorners`)의 끝에 있는 기둥은 모서리까지 `WallCutout.Adopt`를 안 부르고 이름을 `BackPillar`로 바꿔 스캔(`pillar_` 이름)에서도 빠진다 — 플레이어를 가리지 않는데 흐려지던 것. 컷아웃 대상은 남 · 동쪽 변에만 붙은 기둥(남동 모서리 포함).
- **반투명** (값은 `WallFadeConfig`): 대상 = 벽 조각 + `WallFadeTarget` 렌더러(하차 · 상차 모듈 `Parking`). `CheckInterval`마다 카메라 → 플레이어 확인 높이(`CheckHeights`) 선이 경계(`HorizontalMargin` · `VerticalMargin` 넓힘, 플레이어 `IgnoreNear` 안은 무시)를 지나면 가림. 알파는 매 프레임 목표(`FadedAlpha` / 1)로 `FadeOut` · `FadeInDuration`에 맞춰 움직이고, 1 미만이 되면 재질을 `FadeMaterial`(`M_PropFade`)로 바꿔 MaterialPropertyBlock `_BaseColor` 알파로 칠함, 1이 되면 원래 재질 · 블록 되돌림. 설정이 없거나 꺼지면 모두 되돌림.
- **벽 합치기**: 반투명(`WallFadeConfig.Enabled`)이 꺼져 있으면 `Build` 끝에 `Merge` — 조각을 (원래 재질, `renderingLayerMask`)별로 `Walls` 로컬 한 메시 `wall_merged_<재질>`로 합치고 원본 조각은 지운다(68 → 렌더러 9, 모습 같음). 컷아웃 기둥(`WallCutout.IsPillar`, 피벗 하나로 앞뒤 판정)과 읽을 수 없는 메시 · 재질 여러 개 · 2개 미만 묶음은 그대로. `_WALL_GRADIENT` 재질이면 uv1 = (조각 피벗에서 잰 높이, 2 + 원래 노멀 y) — 셰이더가 합친 벽도 조각처럼 그라데이션. 합친 렌더러는 `WallCutout.Adopt`(KeepLayerBit 아니면). 세울 때 잰 조각 경계 상자는 `PieceBounds`(`ObjectPlacer.Walls`가 씀). 벽 · 기둥 · 창문 fbx Read/Write 켬. `LateUpdate`는 반투명이 꺼져 있고 다 제자리면 바로 return(4.6).
- **주의**: 충돌체 없음 (걷는 범위는 `IsWalkable` · 네비메시). 재배치는 열린 칸이 안 바뀌어 다시 세우지 않는다. 합친 뒤 Play 중에 반투명을 켜면 합친 벽은 흐려지지 않는다(다시 세우면 안 합침). 허물어지는 연출은 아직. 반투명 대상은 모두 `M_Prop` 재질 기준(재질이 다른 오브젝트에 붙이면 반투명일 때 `M_PropFade` 모습이 됨).

#### WallFadeTarget
[Site/WallFadeTarget.cs](../Scripts/Site/WallFadeTarget.cs)

- **역할**: 플레이어를 가리면 벽처럼 반투명해질 오브젝트 표시. 자식 렌더러 전부가 대상, 스스로 `All`에 등록 → `SiteWalls`가 읽는다.
- **구멍 제외** (2026-12-28 사용자): 켜질 때 렌더러에 `WallCutout.KeepLayerBit`을 켜 상하차 출구에는 시점과 상관없이 구멍이 안 난다 (옛: `SiteWalls.Build`가 화면 위쪽 출구만 뺌).
- **연결**: `Module_LotInbound(_M)` · `Module_LotOutbound(_M)`의 `Content/TruckDock/Parking`에 MCP로 붙임.

#### SiteBackground
- **디바운스**: `OnUnlocked` · `OnMoved` · `SiteExpansion.Expand`는 `RequestRebuild`(dirty)만 하고 `LateUpdate`에서 프레임당 한 번 `Rebuild`. `Start`의 첫 배치는 즉시. `[DefaultExecutionOrder(-10)]` — 같은 프레임 `WallCutout.LateUpdate` 스캔보다 먼저 깔아야 새 `tree_*` · `street_lamp`가 컷아웃 재질로 바뀐다. 세이브 불러오기(5장 · 알바 112명, PC 에디터): 불러오기 프레임 11.1초 → 1.8초, 메시 메모리 최고 1,476MB → 192MB (한 프레임에 약 40번 다시 깔던 것).

[Site/SiteBackground.cs](../Scripts/Site/SiteBackground.cs)

- **역할**: 배경 모듈. `SiteLayout.background` 표(프리팹 · 행 · 열 · 회전)대로 부지 밖 칸에 장식을 `Start`에서 놓는다 (`Background` 자식).
- **연결**: Build Site가 `SiteGrid` 오브젝트에 붙인다. 지금 표 30칸 = 주차장 바닥 `Module_BgParking` × 3 — (4,1) 회전 0 · (2,5) 180 · (2,6) 90 (그 칸을 쓰는 하차 · 상차 모듈과 같은 회전) + 도로 `Module_BgRoad` × 17 + 잔디 `Module_BgGrass` × 10 (6 × 4 바깥 한 줄 + 안의 빈 칸 (1,4~6)). 프리팹은 `Prefabs/Modules/Background/`, 모두 `SiteModule` + `ModuleFloor`(인스펙터로 칠함). 행 · 열은 0 · 7까지 쓴다(부지 밖). 장식: 잔디 `Decor`에 화분 2 · 나무 3(`tree_L` · `tree_s` ×2 → `Prop_4` `tree_p4_a/b/c` + `RandomScatter`로 칸마다 랜덤) · `tulip` ×3, 도로 `Decor`에 `street_lamp` — 잔디 칸은 표에서 칸마다 회전이 달라 반복이 덜 보임. 장식에 충돌체 없음.
- **주의**: 하차 · 상차 모듈은 문 · 지붕 · 기둥(`Content/TruckDock/Parking/TruckParking`)만 갖고 바닥은 여기서 깔린다 — 두 모듈이 한 주차 칸을 같이 써도 바닥이 안 겹친다. 충돌체 · 해금 없음.
- **배치 줄이기**: 모듈은 `Background/Chunk_r_c`(3×3칸 묶음) 아래 놓이고, 묶음마다 머티리얼별로 합친 메시(`BgMerged_*`, 나무 · 가로등은 원본 이름)를 만든다(`ModuleFloor.Combine`). `CameraRig.ZoomedOut`이면 합친 메시, 아니면 원본 렌더러를 켠다(가까이선 원본이 컬링에 유리). 장식 fbx는 Read/Write가 켜져 있어야 합쳐진다. 합친 메시는 `WallCutout.Scan`보다 먼저 만들어져야 컷아웃 재질로 바뀐다(같은 Start/Rebuild 프레임).
- **먼 묶음 가볍게** (V3, `SimplifyForFar`): 묶음을 합치기 전에 ① 모듈 바닥 타일이 전부 윗면 한 팔레트 칸이면 타일마다 윗면 판 1장(4정점)으로 `BgFloorFar_<재질>`을 만들어 멀리서만 켜고(타일 · `FloorArt_*`는 가까이서만), 아니면(도로 · 주차) 그 모듈 바닥은 늘 켠다 ② 꽃(`floor_tulip` · `daisy` · `floor_grass` 메시)은 합치기에서 빼고 가까이서만. 배경 바닥 정점 544,684 → 29,952(모듈 72 중 52). 멀리서 구운 그림자를 구우면 꽃은 다음 굽기까지 그림자 없음.

#### RandomScatter
[Site/RandomScatter.cs](../Scripts/Site/RandomScatter.cs)

- **역할**: 배경 모듈 장식(`targets`)을 칸마다 다르게 흩는다 (잔디 모듈 나무 3그루).
- **동작**: `Awake`에서 월드 위치로 시드 → x · z ±`range`(4.5m) 안, 서로 `minGap`(2.2m) 떨어진 자리(12번 시도) · 회전 0~360 · 크기 `scale`(0.85~1.15).
- **주의**: 같은 칸이면 `SiteBackground.Rebuild` 뒤에도 같은 자리. `Awake`가 `MergeChunks`보다 먼저라 줌아웃 합친 메시에도 반영. 다른 장식(튤립 · 꽃)과는 안 피한다.

#### RoomFloor
- **역할**: 방(사무실 · 사장실 · 인사 담당실 · 휴게실) 바닥 한 층. 방 프리팹 루트 자식 `RoomFloor`.
- **동작**: `Show(shift)` — 방(벽)이 바깥 벽 쪽으로 옮겨 간 방향(방 로컬, 축마다 −1 · 0 · +1)에 맞는 미리 구운 메시 9개 중 하나로 `MeshFilter.sharedMesh`만 바꾼다. 켜고 끄는 바닥 없음.
- **연결**: `SiteWalls.ShowOfficeWalls`가 부른다. 메시는 `OfficeWalls.BuildRoomFloor`(메뉴 `APC/Setup/Office Walls`)가 굽는다.

#### FloorTops
[Site/FloorTops.cs](../Scripts/Site/FloorTops.cs)

- **역할**: 바닥 타일 메시에서 위를 보는 삼각형만 남긴 사본 — 줌아웃 바닥용. 타일이 두께 있는 상자라 이어 깔면 옆면 · 밑면은 안 보이는데 정점의 약 80%.
- **동작**: `Of(mesh, up)` — 면 노멀 · up > 0.99인 삼각형만, UV · 정점 색 그대로, 노멀 = up. (메시, 위 축)마다 한 번 만들어 정적 캐시(Play 시작 때 비움). 못 읽거나 남는 게 없으면 null. 사본은 읽기 가능(SiteBackground가 정점을 읽음).
- **연결**: `SiteBackground.SimplifyForFar`(차선 타일) · `ModuleFloor`(사이트 모듈 멀리용) · `RoomFloor`.
- **주의**: 타일 윗면이 칸을 빈틈 없이 덮는다는 전제(지금 타일 9종 모두 윗면 넓이 = 1칸). 옆면이 보이던 곳(주차장 인도 줄무늬)은 줌아웃에서 안 보인다.

#### FloorChecker
[Site/FloorChecker.cs](../Scripts/Site/FloorChecker.cs)

- **역할**: 사무실 밖 모듈 바닥을 체크무늬로 — 4줄마다 3줄은 `Floor_store` / `Floor_store2`(`M_P4_Bright`, 팔레트 명도 ×1.2 · 채도 그대로 — 12-15 채도 ×2에서 바뀜) 번갈아, 1줄은 `Floor_store`만. `Game.unity`의 `Site`에 붙어 있다 (12-15 `Game_duple` 실험 씬을 Game에 합치고 Game_duple 삭제).
- **동작**: Awake에서 `ModuleFloor.BeforeCombine`을 걸고, 모듈마다 합치기 직전 P4 `Floor_store` 타일만 월드 1m 격자(칸 = floor(x), 줄 = floor(z)) 기준으로 바꾼다. 방(FloorArt 꺼짐) · 배경 풀밭 · 도로 · 주차장은 그대로.
- **주의**: 실행 중에만 보인다(에디터 씬 뷰는 원래 타일). `DefaultExecutionOrder(-1000)`로 씬 모듈 Awake보다 먼저 건다.

#### ModuleFloor
[Site/ModuleFloor.cs](../Scripts/Site/ModuleFloor.cs)

- **역할**: 모듈 바닥 타일 데이터: 2m 칸마다 타일 fbx + 회전. 모듈 루트에 붙는다. 실행 중엔 `Awake`에서 `FloorArt` 타일 그림자(Cast Shadows)만 끈다 — 평평해서 안 보이는데 그림자 패스 드로우만 수천 개라서.
- **연결**: 칠하기 · 깔기는 에디터 `ModuleFloorEditor`(인스펙터 팔레트 + 칸 격자) → 자식 `FloorArt`에 저장. 사용법은 TechStack `Add Module Floor`. `Combine(root, prefix, keepApart, made, mergedOut, sourcesOut)`는 `SiteBackground`도 쓴다. 만든 메시는 `OnDestroy`에서 지운다. 합친 메시는 `UploadMeshData(true)`로 CPU 사본을 버린다 — 합친 것을 다시 읽거나 합칠 수 없다(`BakedShadows`는 `DrawRenderer`라 괜찮음).
- **주의**: 모듈 프리팹 24개(배경 포함) `FloorArt` 로컬 y = `ModuleFloorEditor.ArtY`(**−0.02**) · 가장 많은 타일 윗면 = FloorArt 로컬 0 → 바닥 윗면 −0.02(도로 연석 +0.04). 옛 −0.1 + 타일 두께 상수 오류(0.6, 실제 0.3)로 윗면이 −0.4라 오브젝트가 떠 보였음. `Rebuild`가 깔고 나서 `LevelMostCommonTop`으로 윗면을 맞춘다(사무실 `Floor`는 0.2m라 바닥면 기준이면 0.1 낮았음). `SiteWalls.FloorTop` · `OfficeWalls.FloorY` = −0.04.

  - 재배치(GDD 4.3): `ApplyArrangement(모듈 → 칸)` — 보관 · 반품 · 빈 공간 모듈의 자리 맞바꿈이라 열린 칸은 그대로. 모듈 **통째로** 옮기므로 선반 · 상자 · 작업 지점이 같이 간다. 옮긴 모듈은 팝 연출, `OnMoved`(네비메시 · 알바 · 발판이 구독).

- **주의**: 타일을 Static(정적 배칭)으로 두지 않는다 — 재배치로 모듈이 움직여도 타일이 제자리에 남는다.
- **타일 합치기** (`CombineTiles`): `Awake`에서 `FloorArt` 타일(서브메시 1개)을 머티리얼별로 한 메시 `FloorArt_<재질>`(FloorArt 자식, 로컬 좌표 — 재배치 · 팝 연출을 따라감)로 합치고 원래 렌더러는 끈다. 읽을 수 없는 메시는 건너뛰므로 바닥 fbx 30개(`Art/Model/Prop/*floor*`)는 **Read/Write 켬**. TycoonTest(모듈 64): 렌더러 4277 → 1536, 배치 1066 → 689(에디터, 같은 화면). 새 바닥 fbx도 Read/Write를 켜야 합쳐진다.
- **주의**: `Unlock`은 레벨 · 인접 조건을 확인하지 않는다. 그 조건은 `SiteUnlocker`가 확인한다 (디버그 메뉴는 조건 없이 연다). 재배치는 1칸 모듈만 가정한다.

#### SiteExpansion
- **넓어진 칸 보여 주기**: 발판 `Purchased` → `ExpandAndReveal` = `Expand` 앞뒤 열린 칸(`SiteGrid.IsCellOpen`) 차이 → `Reveal` 코루틴: 새 칸마다 바닥 위 사각형(메시 하나, `M_BeltOverlay` 복사본 알파 깜빡임) + `GameManager.OpenPopup` · `CameraRig.Spotlight`(튜토리얼과 같은 방식) → `revealHold`초 또는 탭 → `EndSpotlight` · `ClosePopup` → 빛 0.6초 사라짐. 인스펙터 `새 칸 보여 주기`(색 · 줌 · 이동 · 보여 주는 시간). 불러오기(`Restore`) · 디버그는 `Expand`를 바로 불러 안 보여 줌.
- **새 물류센터(N1-1)**: 발판이 없다. `TryUpgrade` = `UpgradePrice`(`CenterLevel.csv`)를 한 번에 내고 `ExpandAndReveal` — 땅 전체가 보이게 물러나고(`CameraRig.ZoomToFit`) `INotices` 알림창을 닫을 때까지 보여 준다.
- **최적화 2차 4.6**: `Update`는 누적 번 돈 · 장 · 준비 상태가 바뀔 때만 발판 이름 글자를 다시 만든다(전엔 매 프레임 문자열). `MovePadToPiggy`는 그대로 매 프레임.
- **구역 구매**: `Catalog`(시작 세트 · 빈 공간이 아닌 배치 = PPT 레벨표 항목) · `Owns` · `Inventory`(샀지만 안 놓은 것) · `Buy(id)`(레벨 · 한 번 · `TrySpend`) · `NotifyPlaced` · `OnShopChanged`. 산 상태는 이 컴포넌트의 `owned`(저장 없음).
[Site/SiteExpansion.cs](../Scripts/Site/SiteExpansion.cs)

- **역할**: 장 확장 (기획 발표 PPT 지역 1). SiteGrid 오브젝트에 붙는다. `SiteLayout.Stages`(1장 3×3 → 4×3 → 4×4 → 5×4 → 5×5, 장마다 누적 금액 · 확장 비용 `임시`).
- **동작**: 사무실 저금통(`PiggyBankView`) 옆(`padOffset`)에 장 확장 발판(`ExpansionPad`, 배치 id 없음) — 누적 번 돈(`LevelProgress.TotalXp`) ≥ `earnedRequired`가 되기 전엔 **잠김**(`FinishGate`, M46-1 — 옛 미리 넣기 · 99% 대기 삭제), 이름에 `누적 ₩a / ₩b`. 다 되면 `Expand`: 장 +1 → `LevelProgress.ReachLevel(장)`(레벨 = 장) → 그 장의 빈 공간 칸(배치 `stage`) `Unlock` → 넓어진 쪽 옛 가장자리에서 바깥을 보던 하차 · 상차 구역(회전 180 동 · 270 남)을 새 가장자리 빈 칸과 맞바꿈(`ApplyArrangement`) → `SiteBackground.RequestRebuild`(프레임 끝 한 번) → 다음 발판. `Stage` · `IsMaxStage` · `NextStage` · `Pad` · `EarnedReady`. 디버그 CHEAT `Expand → stage N`.

#### SiteUnlocker
[Site/SiteUnlocker.cs](../Scripts/Site/SiteUnlocker.cs)

- **역할**: 해금 발판으로 부지 확장 (SiteGrid 오브젝트, GDD 4.4 · 9.3). 레벨 자동 해금은 없다.
- **동작**: 레벨 · 해금(`OnUnlocked`) · 재배치(`OnMoved`)마다 `Refresh`. 열린 칸과 맞닿은 잠긴 대표 배치를 모아 (섬 금지) 아래 둘을 정한다 (같은 레벨 여러 개 동시).

  - ① 울타리: **잠긴 칸이 있는** 배치 중 레벨이 된 것 + 다음 해금 레벨(현재보다 높은 것 중 가장 낮은 레벨) 것 **모두**. 배치마다 칸마다 `ConstructionFence`를 팝으로 놓고, 표지는 배치마다 한 곳. 빈 공간 칸 모듈은 울타리 없음.

  - ② 발판: `unlockLevel`이 된 배치(빈 공간 칸 모듈 포함) **모두**에 `ExpansionPad`(배치 id별 사전). 칸이 모두 열려 있으면(빈 공간 칸 모듈) **그 칸 중앙**, 차 있으면 가장 가까운 빈 공간 중앙 (`SiteGrid.TryFindEmptyCell`). 이미 놓인 빈 공간 발판은 재배치로 칸이 차면 가장 가까운 빈 공간으로 옮긴다 (채운 돈 유지, 빈 공간이 없으면 숨김). 잠긴 칸이면 맞닿은 열린 칸(host)의 경계 안쪽 (위 · 왼 · 오른 · 아래 host 순, 다른 존 · 선반과 겹치지 않는 자리). 안 지은 이전 레벨 발판도 남는다.

- **연결**: `fencePrefab`(`Assets/Prefabs/ConstructionFence.prefab`), `padPrefab`(`Assets/Prefabs/ExpansionPad.prefab`), `SiteLayout`의 `unlockLevel` · `cost`.
- **주의**: 해금된 배치의 발판 · 울타리는 지운다. 빈 공간 칸 발판 둘이 같은 빈 칸을 고르면 겹친다 (재배치로 빈 칸이 모자랄 때만, shortcut).

#### ObjectInventory
[Site/ObjectInventory.cs](../Scripts/Site/ObjectInventory.cs)

- **역할**: 오브젝트 보관함 (GDD 4.3). 산 · 배치에서 뺀 오브젝트를 **종류 + 단계별 개수**로 든다(칸 제한 없음 · 판매는 새 물류센터만 `SellPriceOf`). `GameManager.Objects`(MonoBehaviour 아님, `Wallet`처럼). 새 게임은 카탈로그 `startCount`만큼 들고 시작(M56-11: 하차장 · 갈색 상차장 1 · 갈색 선반 4 · 소파 · 자판기 · 쓰레기통 1) — 세이브를 불러오면 `Import`가 덮음.
- **동작**: `Count(id, 단계)` · `CountAll(id)` · `Owned(id)` = 보관함 + 놓인 것(`PlacedObject.CountPlaced`). `CanBuy(id)` → `BuyBlock`(None · Unknown · Locked 해금 레벨 · Max 최대 개수 · NoMoney). `Buy(id)` = 돈 내고 +1(1단계). `Add(id, 단계)` · `Take(id, 단계)`(배치에서 뺌 · 놓음). `Entries` = 0개 아닌 (정의 · 단계 · 개수). `Changed`. `Export` · `Import(StoredObjectDto[])`(목록에 없는 id는 버림) — 세이브용.
- **주의**: 게임 중 메모리만 — 지금 게임 세이브 없음. 처음엔 비어 있고, 시작 구역에 깔린 오브젝트는 '놓인 것'.

#### PlacedObject
[Site/PlacedObject.cs](../Scripts/Site/PlacedObject.cs)

- **역할**: 부지에 놓인 오브젝트 표시. `Assets/Prefabs/Objects/*` 23종 뿌리에 붙어 `ObjectCatalog` id를 든다. 켜져 있는 동안 `Registry<PlacedObject>`에 등록, `CountPlaced(id)`. `Stage` = 선반이면 `Shelf.Stage`, 아니면 1.

#### ExpansionPad
[Site/ExpansionPad.cs](../Scripts/Site/ExpansionPad.cs)

- **역할**: 모듈 해금 발판 (`PurchasePad`, GDD 4.4). 겉모습 = 중첩 프리팹 `Prefabs/UnlockBox_`(바닥에 눕힌 월드 캔버스: `Fill` 아래→위 게이지 = `GaugeRingView.fill`, `Frame`, 돈 아이콘, `CostText` = 남은 금액) + 모듈 이름(`NameLabel`). 바닥판(`floor`) 없음. 캔버스에 `GraphicRaycaster` 없음 · `raycastTarget` 끔 — 화면 터치를 막지 않게.
- **동작**: `Setup(placementId, 이름, 비용)`. 다 내면 `SiteGrid.Unlock(placementId)`(id가 비면 안 함) → `Purchased` 이벤트 → XP +3(`RewardXp` false면 없음) → 사라짐.
- **잠긴 구역**: `SetOpensSpace(알림 문장, 잠긴 건물)`을 부르면 그림이 자물쇠로 바뀌고 `OpensSpace` = true — `SiteExpansion`(땅) · `LockedLandmark`(첫 발판)가 부른다. 다 내면 `SpaceOpenings.Open`(씬 서비스, [Site/SpaceOpenings.cs](../Scripts/Site/SpaceOpenings.cs)).
- **연결**: `SiteUnlocker` · `StartSequence`가 만든다. 프리팹은 `StandardModules.ExpansionPadPrefab` (M5에 있다가 v0.3에서 지웠던 것을 M11-3 때 되살림).

#### StartSequence
[Site/StartSequence.cs](../Scripts/Site/StartSequence.cs)

- **역할**: 시작 — 빈 땅에서 건물 세우기 (옛 GDD 9.6). SiteGrid 오브젝트에 붙는다. 없거나 꺼져 있으면 옛 Lv.1 시작.
- **동작**:

  - `Awake`(실행 순서 −950, SiteGrid보다 먼저): 시작 모듈(`isStartArea`)을 모두 `SiteGrid.Park`, 걷기 = 13칸 + 입구 칸(`entranceCell` (0,2)), `Wallet.DirectToCash` 켬, `OfficeBuilt` · `TrucksOpen` = false.

  - `Start`: 플레이어를 입구 칸으로(원래 자리는 기억), 13칸 바깥 둘레에 `ConstructionFence`(안쪽 · 입구 변 조각 · 표지 끔), 13칸에 빈 공간 타일 자리표시 + 입구 칸 보이지 않는 바닥 → 첫 발판.

  - 발판 차례(`ExpansionPad`, XP 없음, 비용 `EconomyConfig.StartBuildCost(i)`): 건물(입구 안쪽) → `In1` → `Scan` → `Store1`(옛 `StoreA1`) → `Out1`(→ `TrucksOpen`) → `Office`(→ 끝).

  - 건물: 울타리 걷고 플레이어 칸부터 가까운 순서로 `buildDuration`(1초) 동안 칸을 연다 — 쓰레기장 · 빈 공간은 `Unlock`, 나머지 넷은 자리표시 그대로 `OpenCell`. 모듈이 붙으면 그 칸 자리표시를 지운다.

  - 끝(`Finish`): `OfficeBuilt` true, 저금통으로 되돌림, `PartService.BeginFirstPart`, `SiteUnlocker.Refresh`(레벨 건설 타일).

  - `Skip`: 디버그 `Skip start` — 남은 모듈 다 붙이고 플레이어 원래 자리 → `Finish`.

- **연결**: 발판 · 울타리 프리팹은 `SiteUnlocker.PadPrefab` · `FencePrefab`. `OfficeBuilt`를 `SiteUnlocker.Refresh` · `PartService` · `TutorialGuide`가, `TrucksOpen`을 `InboundQueue`가 본다.
- **주의**: 부지 땅(`Ground`)은 y −1.79라 모듈 바닥 충돌체 없이는 떨어진다 — 그래서 자리표시 바닥 · 입구 바닥. 정적 플래그(`OfficeBuilt` 등)는 컴포넌트가 없으면 true.

#### ConstructionFence
[Site/ConstructionFence.cs](../Scripts/Site/ConstructionFence.cs)

- **역할**: 다음 해금 칸을 두르는 공사장 가설 울타리 (칸 1개). `SetLevel(level, showLabel)` → 표지 `잠금해제 : LV N`. 충돌체 없음 (칸 판정으로 막힘).

#### SiteNavGrid
[Site/SiteNavGrid.cs](../Scripts/Site/SiteNavGrid.cs)

- **역할**: 게임 → A* 코어 어댑터 (측정용, 알파 후보). `SiteGrid` 열린 칸 = 방, Site 아래 충돌체 = 장애물(`INavObstacleSource`).
- **동작**: 만들 때 열린 칸 범위로 격자를 잡고 전체 굽기(`BuildMs`). 방 (rx, rz) = (열 − 최소 열, 최대 행 − 행). `Collect` = `OverlapBox`(높이 띠, 트리거 제외) → 위가 수직인 BoxCollider는 회전 상자, 나머지는 경계 상자.
- **주의**: 게임에는 아직 안 붙임(알바는 NavMesh). 격자 범위는 만들 때 열린 칸 기준 — 범위 밖 해금은 다시 만들어야 한다.

#### CannonShow · CannonRide
[Site/CannonShow.cs](../Scripts/Site/CannonShow.cs) · [Site/CannonRide.cs](../Scripts/Site/CannonRide.cs)

- **역할**: 새 물류센터 대포 등장(R15 · N0-3, GDD 10.1). `CannonShow` = 대포 · 발사 순서 · 말풍선 목록, `CannonRide` = 플레이어 타기(`playerRide`를 켰을 때만).
- **동작**: 고용했는데 아직 안 온(꺼진) 알바를 고용 순서로 골라(창이 열려 있어도) `Commute.Launch` → `StaffFlight` → `Commute.Land`, 내리면 가끔 한마디(`arriveLines` · `crashLines`), 해고면 `SayGoodbye`. 퇴근은 없다. 대방출 임시 알바만 대포까지 걸어가 `Commute.Board` → 담장 너머로 날아 `Vanish`. `bigEvents`(기본 꺼짐)를 켜면 `MassLaunch` · `BigOrder`가 생긴다 — 꺼져 있으면 `Release` · `BigOrder`는 null.
- **연결**: `FullMapLifetimeScope`가 `Scene<CannonShow>`, Game 씬은 null. `FullMapStart`가 `Begin`, `CenterArranger`가 `Follow`. 만든 뒤 `CannonRide` · `MassLaunch` · `BigOrder`를 `Spawn.Inject`로 붙인다. 플레이어 탑승은 `PlayerMover` · `CharacterController` · `Interactor`를 끄고 `CameraRig.Riding`으로 따라간다. 상자를 들고 있으면(`CarryStack`) 단추가 없다. `Paint` · `Smoke`는 꼬리 · 부품 · 큰 주문이 같이 쓴다.
- **주의**: 나는 동안(`Commute.Flying`)은 길찾기에 등록되지 않는다 — `OnEnable` 전에 켠다. 기본 자리를 바꾸면 `FullMapSelfTest`의 대포 자리도 고친다.

#### TeamShow · WorkTeam · TeamCrew
[Site/TeamShow.cs](../Scripts/Site/TeamShow.cs) · [Site/TeamShow.Managers.cs](../Scripts/Site/TeamShow.Managers.cs) · [Site/TeamShow.Urgent.cs](../Scripts/Site/TeamShow.Urgent.cs) · [Site/TeamShow.Jobs.cs](../Scripts/Site/TeamShow.Jobs.cs) · [Site/TeamShow.Select.cs](../Scripts/Site/TeamShow.Select.cs) · [Site/FanSectors.cs](../Scripts/Site/FanSectors.cs) · [Staff/WorkTeam.cs](../Scripts/Staff/WorkTeam.cs) · [Staff/TeamCrew.cs](../Scripts/Staff/TeamCrew.cs)

- **역할**: 사장이 알바를 조별로 구역에 보내는 발표용 시안(씬 `NewGame_Teams`). `TeamShow` = 구역 · 시간 방식 · 대기 인원 · 매니저 · 화면 글자, `WorkTeam` = 한 조가 어디서 무엇을 할지, `TeamCrew` = 한 명의 걷기 · 자세 · 든 것, `FanSectors` = 사장실에서 부채꼴로 나누는 계산.
- **동작**: 구역 표(`zones`)와 시간 방식 표(`paces`)는 `FullMap` 오브젝트의 `TeamShow`에 있다. `Send(zone)`가 구역 종류(일 · 교육 · 휴식 · 설비)마다 다르게 보내고, 이름표 누르기는 `Press`(급한 일이 있으면 그것부터). 이름표는 `UrgentZone`과 `Opened`(건물을 짧게 눌러 연 구역, `TeamShow.Select`)만 보인다 — 누르는 범위와 이름표 높이는 시작할 때 `MeasureZones`가 건물 메시로 잰다. 매니저(`Hire`)는 보낼 수 있게 된 지 성격만큼 지나면 조가 가장 적은 구역부터 `Send`를 대신 부르고, 성격이 그 구역 알바의 기운이 빠지는 속도도 정한다. 급한 일은 조의 첫 사람이 닿으면(`Reached`) 성공. 일하는 조 · 설비는 `TeamShow.NewRoute`가 고른 집는 곳 → 놓는 곳(`PlacedObject` · `RailStation`)을 한 명씩 오가고(`WorkTeam.TickHaul`) 25초마다 다른 물건으로 바꾼다. `SetPace`는 처음부터 다시 시작한다(매니저는 남음). 퇴근한 사람은 끄고 다시 쓴다.
- **연결**: `FullMapFinalForm.Build`가 `Begin`. 카메라는 `CameraRig.LookAt(point, zoomTo)`로 물러난다. 상자를 든 자세는 `CharacterAnimator.UseCarrying`. 점검은 메뉴 `APC/Test/전체 맵 자가 점검`.
- **주의**: 고용 명단 · 돈 · 상자 흐름과 무관하다. `FanSectors.Site`는 [최종 형태] 3 × 4 부지 고정이다. 이름표가 겹치면 `SpreadLabels`가 서로 밀어낸다. 시작한 뒤 사장실을 옮기면 부채꼴은 따라가지 않는다.

#### ShowWalker · ShowLabel
[Staff/ShowWalker.cs](../Scripts/Staff/ShowWalker.cs) · [Site/ShowLabel.cs](../Scripts/Site/ShowLabel.cs)

- **역할**: 발표용 시안 2개가 함께 쓰는 걷기(길찾기 + 레일 앞 대기)와 화면 이름표 · 버튼 만들기.

#### FullMap
[Site/FullMap.cs](../Scripts/Site/FullMap.cs)

- **역할**: 전체 맵 시안 스위치 — 씬에 있으면 새 규칙(자동 분류 · 기차, `Config.Castle`이면 성 맵: 하차 서 · 상차 동 · 정해진 자리)을 켠다. 값은 `Config`(`FullMapConfig`, `NewGame` = `FullMapConfig_Castle`).
- **연결**: `FullMapLifetimeScope`가 `Scene<FullMap>`으로 등록, Game 씬은 null. 게임 코드는 `[Inject] FullMap fullMap`이 null인지, 두 씬을 나눌 때는 `FullMapKind`의 `IsCenter()`(새 물류센터) · `IsPreview()`(발표 시안, null이면 둘 다 false)로 가른다(`OutboundBay` · `StorageZone` · `TruckLoadZone` · `StaffWorker` · `LockedLandmark` …). 구역 표(`CannonShow` · `TeamShow`)도 이 오브젝트에 있다.
- **주의**: 새 전체 맵 규칙은 `fullMap != null` 분기로 넣고, Game 씬 동작을 바꾸지 않는다.

#### FullMapStart
[Site/FullMapStart.cs](../Scripts/Site/FullMapStart.cs)

- **역할**: 전체 맵 새 게임 시작: 튜토리얼 · 안내를 건너뛰고 시작 세트를 놓는다(새 물류센터 = `CenterArranger.PlaceStart` + `CannonShow.Begin`, `NewGame_Teams` = 메인 랜드마크 · 하차 1 · 상차 2 · 적재함 4). 레벨 최대(해금은 땅 단계와 돈으로만), 트럭 상 · 하차 1대씩, 알바 0명. 시작 돈은 새 물류센터만 바닥에(`DroppedCash`), 나머지는 ₩0 `임시`.
- **동작**: 레벨 · 트럭을 정한 뒤 `TutorialProgress.SkipAll`, 오브젝트는 `IObjectPlacing.PlaceAt(id, point, yaw, out why)` — 못 놓으면 `[전체 맵] 시작 세트를 못 놓음: … — 이유` 에러.
- **주의**: 자리는 `ObjectCatalog_Full` · `ObjectCatalog_Castle`의 몸체(`body`) · 벽 붙음(`mount`)과 맞아야 한다. 씬 연기 테스트(`SceneSmokeTests`)가 이 에러를 잡는다.

#### CastleWorks · CenterArranger
[Site/CastleWorks.cs](../Scripts/Site/CastleWorks.cs) · [Site/CenterArranger.cs](../Scripts/Site/CenterArranger.cs)

- **역할**: 성 맵 씬 서비스 2개 (R15 — 원본의 정적 단계 · 목록 · `Arrange`를 옮김). `CastleWorks` = 분류기 강화 단계 · 강화 사기(`TryBuyPart`, 바로 오름) · 떨어진 / 든 톱니바퀴 · 화살표가 가리킬 곳(`Pointing`), `CenterArranger` = 시작 세트 · 가득 찬 배치 · 땅 넓히기 때 실제로 놓고 옮기기(N1-7, 옛 `CastleArranger`). 넓힐 때 갈 자리는 `CenterMove`가 정하고, 자리가 없는 하위 건물은 보관함으로 보내며 토스트로 알린다(N1-2).
- **동작**: `PlaceStart` · `PlaceFull`은 있던 것을 자리로(`IObjectPlacing.MoveTo`), 없는 것은 새로, 남는 것은 보관함으로. `Expand(전, 후)`는 `CenterMap.Follow`로 가까운 벽을 따라 옮긴다(겹침 풀기는 N1-2). 끝나면 구역 선(`Frames`, 본체 + 범위) · 대포 · 벽 · 길찾기를 다시. `LayRail()`은 배치표의 고리와 정차 지점을 놓는다([최종 형태]). `GiveStations` = 첫 기차역의 무료 정차 지점 2개, `StoreStations` = 기찻길에서 벗어난 정차 지점을 보관함으로, `FillTrains` = 기차를 최대까지. `CastleWorks.SorterScale`은 끼운 부품 수에서 계산.
- **연결**: 둘 다 `FullMapLifetimeScope` 함수 등록, Game · 다른 시안 씬은 `Prototypes.RegisterNoCastle`로 null — 부르는 쪽이 null이면 강화 · 배치 없음. 쓰는 곳 `FullMapStart` · `SiteExpansion` · `TrainLandmark` · `FullMapFinalForm` · `LandmarkSorter` · `UI.BuildingMenu` · `MachinePart` · `UI.GuideArrow`(`Pointing`).
- **주의**: 게임 층이라 UI를 모른다 — 화살표는 `GuideArrow`가 `Pointing`을 읽는다(원본은 부품이 `GuideArrow.TutorialTarget`을 직접 씀).

#### CenterDialogs · UiKit
[UI/CenterDialogs.cs](../Scripts/UI/CenterDialogs.cs) · [UI/UiKit.cs](../Scripts/UI/UiKit.cs) · [Core/INotices.cs](../Scripts/Core/INotices.cs)

- **역할**: `CenterDialogs` = 확인창(`Ask`) · 공용 알림창(`Show`)을 하나씩 차례로 띄우는 줄. 창은 씬의 공용 `DialogUI`를 쓴다. `UiKit.Pop` = 창이 뜰 때 튀어나오는 움직임(확인창 · 수익 · 달력 · 알림이 같이 쓴다). `INotices` = 게임 층이 알림창을 부르는 포트.
- **연결**: `FullMapLifetimeScope`가 새 물류센터에서만 만든다(다른 씬은 null). `Ticker`에 들어가 창이 닫혔는지 본다(`DialogUI.Serial`).
- **주의**: 창이 떠 있는 동안 이동 · 상호작용만 막고 시간은 흐른다(`OpenPopup(stopTime: false)`).

#### StartScreen
[UI/StartScreen.cs](../Scripts/UI/StartScreen.cs)

- **역할**: 새 물류센터의 시작 화면 (N8-1, GDD 15.2). 로그인은 없다 (2026-12-29 뺌).
- **동작**: `PlayButton` → (`CenterConfig.AskDownload`를 켰을 때만 `Download` 창, 지금은 꺼짐) → 로딩 → `Enter()`: 팝업 잠금을 풀고 자신을 끈다. `SettingsButton` = `SettingsPopup.Open`, `QuitButton` = `SettingsPopup.AskQuit`. 그림과 버튼은 `Picture`(배경 · 로고 · 버튼 3개) 아래, 세로 전용. `Block`은 뒤 HUD 누름을 막는 투명 그림. 치트 · 자동 검사는 `Enter()`를 바로 부른다. [게임 시작]을 누르면 `Leave()` 코루틴: 구멍(`Loading/Iris`, `UIShape` 고리)이 버튼으로 오므라듦 → `Runner`(캐릭터 · 막대)가 `FullMapStart.Done`과 `loadSeconds`를 기다림 → 플레이어 자리에서 열림 → `Enter()`. `Enter()`를 바로 부르면 로딩 중이어도 끝난다(`CenterSkip`).
- **연결**: `NewGame` 씬의 `StartScreen`(꺼진 채 저장). `FullMapLifetimeScope` 빌드 콜백이 `CenterConfig.StartScreen`이 켜져 있으면 켠다. 캔버스 순서 464(설정 창 465 · 확인창 470 아래). 주입이 `Awake`보다 늦어 주입받은 것은 누를 때 읽는다. 그림은 `Art/Temp/Title`, 버튼은 `Art/UI/Button_Title_Yellow_31` · `Button_Beige_42`, 로딩의 뛰는 캐릭터는 `Art/Spine/TitleCharacter`(`SkeletonGraphic`), 글꼴은 `Fonts/Cafe24Ssurround TMP SDF`.

#### CenterRules · CenterMove
[Site/CenterRules.cs](../Scripts/Site/CenterRules.cs) · [Site/CenterMove.cs](../Scripts/Site/CenterMove.cs)

- **역할**: 새 물류센터의 주요 · 하위 건물 규칙 (N1-3, GDD 4.3 · 4.4). `CenterBuilding.csv`로 관계와 사각형만 셈한다.
- **동작**: `Solid` = 모델이 선 자리(프리팹의 막는 상자), `Zone` = 본체 + 범위, `ParentOf` = 범위 안에 드는 가장 가까운 주요 건물, `Family` = 따라다니는 하위 건물, `IsNeeded` = 없어지면 갈 곳 없는 하위 건물이 있나.
- **연결**: `ObjectPlacer`가 새 물류센터에서만 만들어 `ObjectRules`에 준다(다른 씬은 null). `CenterMove`(순수 계산, 테스트 `CenterMoveTests`) = 땅이 넓어질 때 갈 자리(`Plan`)와 사람이 따라갈 자리(`Shift`) — `CenterRules.Describe` · `Link`가 놓인 것을 셈용 물건으로 바꿔 준다.

#### CenterShop · ShopNews
[Site/CenterShop.cs](../Scripts/Site/CenterShop.cs) · [UI/ShopNews.cs](../Scripts/UI/ShopNews.cs)

- **역할**: 새 물류센터 상점 규칙 (N1-5, GDD 4.6 · 9.2) — 카드 묶음(`GroupOf`) · 잠긴 까닭(`LockOf`) · 최대 개수(`MaxOf`, 0 = 제한 없음) · 레벨마다 열리는 것(`OpenedAt`). `ShopNews` = 업그레이드 연출 뒤 상점 추가 안내.
- **연결**: `ObjectInventory.CanBuy` · `MaxOf`와 `ObjectShopPanel`이 쓴다. 다른 씬은 null — 카탈로그의 `unlockLevel` · `maxCount`를 쓴다. `ShopNews`는 `SiteExpansion.Upgraded`를 듣는다([최종 형태] 치트에는 안 뜸).
- **주의**: `AreaOpen`(잠긴 구역)을 열기 전에는 파랑이 잠기고 상차 게이트는 색을 합쳐 1개까지다.

#### LockedArea
[Site/LockedArea.cs](../Scripts/Site/LockedArea.cs)

- **역할**: 잠긴 구역 (GDD 4.5). 첫 상차 게이트 옆 벽 자리의 자물쇠와 돈 발판(`ExpansionPad`). 다 내면 `CenterShop.AreaOpen` + 공용 알림창.
- **동작**: 0.4초마다 게이트 · 놓인 것을 보고 자리(`SpotBeside`, 순수 셈 — 아래쪽부터, 게이트 하나와 안쪽 돈 발판이 비는 곳)를 맞춘다. 게이트를 빼면 숨고 낸 돈은 남는다. 파랑이 이미 놓였으면([최종 형태]) 저절로 열리고 사라진다.
- **연결**: `FullMapLifetimeScope`가 새 물류센터에서만 만든다. 값 · 모형 = `CenterConfig.lockedAreaPrice` · `lockModel`(메뉴 `APC/Art/Build Center Props`가 구움).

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

- **역할**: 대방출 — 출고 상자로 게이지가 차면 [대방출!]로 임시 알바를 쏟아낸다(공짜, GDD 13.1).
- **동작**: `StaffService.SpawnTemp`로 명단 밖 알바(`Commute.Temp`, 이동 1.5배)를 만들고 `CannonShow.FireIn`으로 쏜 뒤, 시간이 되면 대포로 내보낸다. 쏟아내는 동안 평소 발사 · 플레이어 탑승을 멈춘다. Ticker로 돈다.
- **연결**: `CannonShow`가 붙이고 주입(`StaffService` · `OrderService` · `Warehouse` · `Registry<StaffWorker>` · `Registry<SharedStorage>` · `Registry<InboundBay>`). 트럭이 떠날 때 `CannonShow.Shipped` → `Charge`. 값은 `CannonShow` Inspector.

#### LockedLandmark · AnnexLandmark
[Site/LockedLandmark.cs](../Scripts/Site/LockedLandmark.cs) · [Site/AnnexLandmark.cs](../Scripts/Site/AnnexLandmark.cs)

- **역할**: 돈을 내고 여는 랜드마크 (전체 맵: 기차역 · 냉동 · 온실). 처음엔 회색, 차례가 되면 앞에 발판이 나온다. `AnnexLandmark` = 냉동 · 온실 창고 — 열리면 자기 분류기가 켜지고, 메인 분류기 옆에 창고행 자리가 생기고, 트럭에 그 상자가 섞여 온다. 창고에서 나뉜 상자는 값을 더 받는다.
- **동작**: 열 차례 = 기차 → 냉동 → 온실. 발판은 `Spawn.Instantiate`로 만들어 `PlayerMover`가 서 있으면 돈을 채운다.
- **연결**: `FullMap` · `SiteGrid` · `PlayerMover` · `GameDatabase` 주입, `Registry<LandmarkSorter>`. 기차역은 `TrainLandmark` — 새 물류센터에서는 `OpensFree`라 발판 없이 열린다.
- **주의**: `DebugMax`는 디버그 [최종 형태]용 — 모두 연 상태로.

#### CapsuleMap
[Site/CapsuleMap.cs](../Scripts/Site/CapsuleMap.cs)

- **역할**: 캡슐토이 시험 맵(`ToyLook_Test`): 2층 = 맨 위 행(부지 z > `boundaryZ`) · 높이 `upperHeight`. 1층 ↔ 2층은 엘리베이터로만.
- **동작**: 플레이어는 정거장에 서면 타고, 알바는 `StaffNav`가 층이 다르면 엘리베이터를 거쳐 걷게 한다.
- **연결**: `CapsuleLifetimeScope`가 등록, 다른 씬은 null — 모든 게 평면 그대로. `SiteGrid` 주입. 시작 배치는 `CapsuleFinalForm`.

#### IObjectPlacing
[Site/IObjectPlacing.cs](../Scripts/Site/IObjectPlacing.cs)

- **역할**: 게임 층이 오브젝트를 정해진 자리에 놓거나 옮기는 포트. `PlaceAt(id, point, yaw, out why)` = 배치 화면 규칙 그대로(검사 · 동선), `MoveTo` = 검사 없이(디버그 최종 형태).
- **연결**: 구현 `UI.ObjectPlacer`(→ `ObjectAutoFill`). 쓰는 곳 `FullMapStart` · `TrainLandmark`(역 놓기) · `CenterSkip`(구간 건너뛰기).

### 7.14 Rail — 전체 맵 기차

#### StationCrew
[Rail/StationCrew.cs](../Scripts/Rail/StationCrew.cs)

- **역할**: 역마다 1명인 역원 (전체 맵). 승강장 끝에서 기차가 오면 깃발만 든다. 상자는 만지지 않는다 (R15, 옛: 짐칸 ↔ 역 더미 ↔ 분류기를 나름 · 감시원 따로).
- **연결**: `RailStation.Locate`가 만들고(발표 시안만, N0-3) 역이 꺼지면 지움. `TrainService` 주입, Ticker로 돈다. 프리팹 `Prefabs/Full/StationCrew`.
- **주의**: 고용 명단에 없고 일급도 없음 `임시`.

#### RailTrack
[Rail/RailTrack.cs](../Scripts/Rail/RailTrack.cs)

- **역할**: 깔린 레일 하나 (전체 맵): 고리(`RailLoop`)를 따라 직선(1m) · 곡선(반지름 3m) 조각을 놓고 재질마다 메시 하나로 합친다.
- **동작**: 길은 막지 않는다(충돌체 없음). 다른 오브젝트는 레일 위에 못 놓고(`ObjectRules.CanPlaceAt`), 오브젝트 · 사무실 위로는 레일을 못 깐다(`Block` · `Obstacles` — 열린 구역 밖 · 몸체). `Near` = 레일 둘레 0.5m 칸 → 레일 거리, `OnTrack` = 레일 위인가.
- **연결**: `FullMapLifetimeScope`가 `Scene<RailTrack>`. `Areas` · `IPlacementSpace` · `SiteGrid` · `RailNetwork` 주입. 그리기 화면 `UI.RailPlacer`.

#### RailLoop · TrainRules
[Rail/RailLoop.cs](../Scripts/Rail/RailLoop.cs) · [Rail/TrainRules.cs](../Scripts/Rail/TrainRules.cs)

- **역할**: 계산만. `RailLoop` = 이어진 레일 고리(1m 격자 모서리 → 직선 + 반지름 3m 90° 곡선), 거리(m)로 자리와 앞 방향. 거리 0 = 첫 모서리의 곡선이 끝난 자리. `TrainRules` = 실을 칸(짐칸 하나에 같은 종류만) · 내릴 구역 · 떠나는 때 · 탈지 걸을지 (옛 `RailRouting` 대신, R15).
- **연결**: 점검 메뉴 `APC/Test/레일 자가 점검`(`RailSelfTest`).

#### RailStation · PlatformZone
[Rail/RailStation.cs](../Scripts/Rail/RailStation.cs) · [Rail/PlatformZone.cs](../Scripts/Rail/PlatformZone.cs)

- **역할**: 역 (전체 맵): 레일 옆 1m 안에 놓는 승강장. 상자는 쌓아 두지 않는다 — `PlatformZone`(운반 존)에서 기차가 서 있는 동안 사람이 든 상자를 짐칸에 싣고, 이 구역에 내릴 상자를 집는다 (R15, 옛: 싣는 자리 · 내리는 자리 더미 · 역원이 나름).
- **동작**: 상자가 내릴 곳은 역이 아니라 구역(`District`) — 성 맵은 알바 `WorkZone`, 그 밖은 역마다 하나. `Boards(cargo)` = 이 역에서 태울 상자인가(내릴 구역이 다른 곳). 레일을 바꿔 1m 밖이 되면 쉬는 역. Ticker로 돈다.
- **건너편 승강장** (2026-12-30): 프리팹 `Across`(`Side`와 같은 발판 · 존). `LookAcross`가 0.5초마다 그 자리가 비었는지 보고 켜고 끈다. 건물 배치를 막지 않는다(`PlacedObject.Unguarded`). 알바는 `StaffTargeting`이 같은 역의 두 존 중 가까운 쪽을 고른다. 보이는 발판(`Side/Art` · `RailStation_Pad_Mesh`)과 존 크기가 다르면 `RailStationTests`가 실패한다.
- **연결**: `FullMap` · `RailNetwork` · `RailTrack` · `TrainService` 주입. 카탈로그 id = `RailStation.Id`. `PlatformZone`은 `TrainService` 주입, 바닥 표시는 `CargoZone.MarksNear`(성 맵은 6m 안만).

#### RailNetwork
[Rail/RailNetwork.cs](../Scripts/Rail/RailNetwork.cs)

- **역할**: 역 · 기차 전체 질의 (씬 상태 객체, 전체 맵만 — 다른 씬은 null). ① 내릴 구역: 받을 곳(분류기 투입구 · 그 품목 적재함)의 빈자리 − 그리로 정해진 상자(기차 + 손)가 가장 많은 구역(`RouteLife`초 동안 기억), `InDistrict` = 상자가 이 구역 것인가, `WorthRiding` = 걷기보다 기차가 나은가(새 물류센터). ② 오가는 수: 기차에 실린 상자 수 — 적재함 · 분류기가 넘치게 보내지 않도록 들고 있는 수처럼 센다.
- **동작**: 바뀐 표시가 있을 때만 다시 센다. 역이 옮겨지면 `StationsMoved`.
- **연결**: `FullMapLifetimeScope` 함수 등록(`Registry<Interactor>` · `FullMap` 포함). `RailStation` · `TrainService` · `ShelfZone` · `StaffTargeting` · `Warehouse`.

#### TrainService
[Rail/TrainService.cs](../Scripts/Rail/TrainService.cs)

- **역할**: 레일을 도는 기차 전부 (전체 맵): 기관차 + 짐칸(칸마다 상자 8개), 한 방향.
- **동작**: 싣거나 내릴 것이 있는 역에만 서고, 그때 나와 있는 상자를 다 싣고 내리거나(`TrainRules`) `StationWait`초가 지나면 떠난다. 역에 **서 있는** 기차가 길을 막으면 알바는 기다리지 않고 가까운 끝으로 돌아간다(`StaffWorker.GoAround`). 짐칸은 `Load` · `Unload`. 알바는 기차가 지나갈 레일 앞에서 멈춰 기다리고(`KeepClear` → `StaffWorker.WaitForTrain` · `StaffNav.Nudge`), 이미 레일 위에 있으면 기차가 멈춰 준다. 앞 기차와 차 길이 + 2m. 물리 · Animator 없이 Update 하나가 모두 옮기고, 차량은 다시 쓴다. 실린 상자는 `BoxScale`배로 줄고, 내리면 `CarryStack` · `CargoPile`이 되돌린다.
- **연결**: `FullMapLifetimeScope`가 `Scene<TrainService>`. `FullMap` · `RailNetwork` · `RailTrack` · `Registry<RailStation>` · `Registry<StaffWorker>` 주입. 점검 메뉴 `APC/Test/기차 상자 수 점검`.
- **주의**: 기관차 · 짐칸 메시(`Prop_6_release/Train_Engine.asset` · `Train_Car.asset`)는 `Train.fbx`를 나눈 사본이라 FBX가 바뀌면 다시 나눠야 한다. 굴뚝 연기는 `Train_Engine` 프리팹 `Art/ChimneySmoke` 파티클(`rateOverDistance` — 움직일 때만 뿜음, 한 대에 최대 20개). 플레이어는 대상이 아님. 기다리다 6초가 지나면 지나가므로 드물게 겹칠 수 있다.

#### TrainLandmark · RailDrawZone · IRailDrawing
[Rail/TrainLandmark.cs](../Scripts/Rail/TrainLandmark.cs) · [Rail/RailDrawZone.cs](../Scripts/Rail/RailDrawZone.cs) · [Rail/IRailDrawing.cs](../Scripts/Rail/IRailDrawing.cs)

- **역할**: `TrainLandmark` = 기차역 랜드마크 — 새 물류센터는 놓으면 바로 열리고 기차 수를 보관함의 `Train` 수에 맞춘다(N7). 그 밖의 전체 맵은 발판에 돈을 내면 기본 레일 · 역 3곳 · 기차 1대가 생기고, 그 뒤로 짐칸 · 기차 · 속도 발판(새 물류센터는 속도 없음, N0-3)과 [레일 그리기] 자리가 나온다. `RailDrawZone` = 그 자리(게이지를 채우면 그리기 화면). `IRailDrawing` = 그리기 화면 포트.
- **연결**: 역 놓기 · 그리기 화면은 UI 층이라 포트(`IObjectPlacing` · `IRailDrawing`)로 부른다. 값은 `FullMapConfig` `임시`.

### 7.15 Visuals — 그림 · 월드 표시

#### FloatingNotice
[Visuals/FloatingNotice.cs](../Scripts/Visuals/FloatingNotice.cs) — R5에서 Visuals로 옮김(`APC.Visuals`, 월드 글자)

- **역할**: 월드에 잠깐 떠올랐다(0.8m, 1초) 사라지는 빨간 알림 글자 (static). `Show(template, position, text)` — 원본 월드 글자(폰트 · 외곽선 · `Billboard`)를 복제해 쓴다. 재질은 `CarryConfig.noticeMaterial`(`Fonts/TmoneyRoundWindExtraBold SDF Outline Overlay`, TMP Overlay)로 바꿔 **건물 · 지붕에 가리지 않는다** (원본과 아틀라스가 같을 때만). 그림(`ShowIcon`)은 그대로 가려질 수 있음.
- **그림**: `ShowIcon(sprite, position, height)` — SpriteRenderer를 만들어 카메라를 보게 두고 같은 연출(떠오르며 투명). '넣을 수 없음' = `CarryConfig.cannotDropIcon`(`Art/Temp/candoit`, 높이 1.2m), `CargoZone.NoticeCannotDrop` (옛 글자 대체).
- **연결**: `CargoZone.Notice` · `NoticeCannotDrop`이 부른다 — `TruckPickupZone`('공간 가득'), `ShelfZone`(금지 그림 · '가득'), `StorageZone`('선반 가득', 반품 팔레트 · 재포장 입력 금지 그림 · '가득').

#### UIShape
[Visuals/UIShape.cs](../Scripts/Visuals/UIShape.cs)

- **역할**: 스프라이트 없이 정점으로 그리는 UI 도형 — 원 · 고리 · 둥근 사각형(위 모서리만 가능) + 안쪽 테두리. 같은 파일의 정적 `UIMesh`(부채꼴 · 타원 · 고리 · 둥근 사각형 · 볼록 다각형 넓히기 · 굵은 선)를 열쇠 · 고리 · 별 그래픽이 같이 쓴다.
- **주의**: 텍스처가 기본 흰색 하나라 같은 Canvas 안 다른 정점 도형과 한 드로우콜로 묶인다(사이에 글자가 겹치면 나뉨). `UIMesh`는 공용 버퍼를 써서 할당이 없고 메인 스레드 전용.

#### CashFlyEffect
[Visuals/CashFlyEffect.cs](../Scripts/Visuals/CashFlyEffect.cs)

- **머리 위 +금액**: `PopAmount(줍는 사람, 금액)` — 상차장 현금(`CashZone`) · 금(`TruckPickupZone`)은 닿는 즉시 `AddToPiggy` 후 이걸 부른다. `amountTemplate`(TMP, 공유 외곽선 재질) 복제를 머리 위(`headHeight`) 화면 자리에 `LateUpdate`로 붙이고 `riseDistance`만큼 떠오르며 끝 40%에 흐려짐. 같은 사람이 `mergeWindow` 안에 또 주우면 새 글자 대신 금액을 더하고 튐. 템플릿은 Build Site HUD가 `SiteBuilder.CashAmountTemplate`로 만듦.
- **역할**: 주운 현금이 HUD 저금통 아이콘(`CashHud/PiggyIcon`)으로 날아가는 연출 (출고 돈: `OutboundBay.Pay`가 트럭에서 지폐 1~8장). 달러 아이콘(`Art/Temp/Dollor`, Build Site가 Sprite로 가져옴)이 플레이어 화면 위치에서 포물선(2차 베지어)으로 날아가 작아지고, 도착하면 콜백(저금통 +) + 아이콘 튐.
- **동작**: 주입받은 `CashFlyEffect`의 `Fly(월드 위치, onArrive)`. 아이콘은 풀로 재사용. 값은 `CashFlyConfig` — 시간은 일정하게(Linear) 흐르고 위치는 `moveCurve`, 크기는 `scaleCurve`로 정한다. DOTween(`DOVirtual.Float`) — 파티클 대신 쓴 이유: 움직이는 UI 목표 · 한 장씩 도착 콜백.
- **주의**: HUD Canvas 아래 `CashFly` 전체 층 (레이캐스트 안 막음). 날아가는 중 파트가 끝나면 그 돈은 다음 파트 저금통으로 들어간다.

#### Billboard · Billboards
[Visuals/Billboard.cs](../Scripts/Visuals/Billboard.cs)

- **역할**: 월드 글자(수량 등)가 항상 카메라를 보게 한다 (매 프레임 카메라 회전을 복사).
- **동작**: `PullToCamera`(m, 기본 0) > 0이면 놓인 자리(부모 로컬 기억)에서 카메라 쪽으로 그만큼 당겨 그린다 — 정사영이라 크기 · 화면 위치는 그대로, 앞에 그려질 뿐 (보관 수량 글자 = `StorageOverflow.LabelPull`).
- **겹침 밀어내기**: `KeepApart(글자)`를 부른 글자끼리(선반 `Shelf` · 팔레트 `SharedStorage`) 화면에서 겹치면 밀어낸다. 0.2초마다 한 번 `Spread`가 카메라 평면의 글자 네모를 모아 `Separate`(적게 겹친 축으로 반씩, 최대 16번)로 풀고, 글자마다 초당 8m로 그 자리까지 옮긴다. 줌아웃으로 꺼진 글자 · 빈 글자는 뺀다. 점검 = 메뉴 `APC/Test/글자 밀어내기 자가 점검`(`LabelSpreadSelfTest`).
- **주의**: 당기는 중엔 기억한 자리로 매 프레임 되돌리므로 `transform`을 직접 옮겨도 소용없다 — 높이는 `SetHeight(y)`로.

#### WallCutout
[Visuals/WallCutout.cs](../Scripts/Visuals/WallCutout.cs)

- **밑동 남기기**: `baseHeight` 0.4m `임시` → `_WallCutoutShelf.w`. hlsl이 월드 y가 이보다 낮은 픽셀은 안 버린다. 외곽선 헐 패스는 예외(그대로 버림) — 잘린 윗구멍으로 뒷면이 검게 보이지 않게.
- **역할**: 플레이어를 가리는 구조물 · 배경에 원형 구멍 (셰이더 `APC/Flat`의 `_WALL_CUTOUT` 키워드 + `Shaders/WallCutout.hlsl`, 재질 `M_WallCutout` — 옛 `APC/WallCutout`(URP Lit 복사본) 삭제). Game 씬 · ShaderTestScene의 Player에 붙음. `APC/Flat`의 `_WALL_GRADIENT` 키워드(`M_Wall`)는 `SiteWalls` 안쪽 면 그라데이션. `M_Wall`은 컷아웃 키워드가 이미 켜져 있어 이 스크립트가 사본을 만들지 않고 그대로 씀. 렌더링 레이어 비트 6(`KeepLayerBit`)이 켜진 렌더러는 셰이더가 안 뚫고 스캔도 건너뜀 — `SiteWalls`가 북쪽 벽 · 창문 · 뒤(북 · 서) 기둥, 북쪽을 보는 주차장(`WallFadeTarget`)에 켬. 셰이더는 대상 뒤쪽(카메라가 보는 쪽, 기본 시점 북 · 서)에 있는 벽을 안 뚫음 — 기둥(비트 7)은 피벗으로. 픽셀 위치(`x < 0 || z > 0`)로 재서 동쪽 벽의 대상보다 북쪽 부분 · 남쪽 벽의 서쪽 부분이 구멍 안인데도 안 뚫렸다 → 세운 면은 그 면이 마주 보는 축으로만(동 · 서 벽 = x, 남 · 북 벽 = z), 윗면은 대상 뒤 사분면일 때만 건너뜀. 방향은 카메라 축 부호(`sign(axis.xz)`)라 시점 회전을 따른다(전엔 월드 고정). 사무실 방 벽은 스캔으로 뚫지 않는다 — 판 비트(4 · 5) · `AdoptOccluder`는 지웠다. **추가**: `Force(renderer, hole)` — `SiteWalls`가 사무실 방의 걸린 변만 뚫을 때, 켜면 컷아웃 사본으로 바꾸고 렌더링 레이어 비트 5(`ForceLayerBit`)를 켜며 KEEP(6)을 끔 → 셰이더(`WALL_CUTOUT_FORCE_BIT`)가 뒤쪽 건너뛰기 · 기둥 깊이 판정 없이 구멍. 끄면 비트 5 끄고 KEEP 켬. `OnDisable`에서도 비트 5를 지움.
 (서 · 북쪽 벽은 캐릭터를 안 가림): FORCE도 뒤쪽 건너뛰기를 따른다(`if (skip) continue;`, 전엔 `skip && !force`). 모서리 조각이 선분에 걸리면 `PieceBits`가 그 모서리의 두 변을 다 뚫고 `LinkTouchingSides`가 붙은 방 변까지 넘겨, 대상 북 · 서쪽 방 벽(예: 인사 담당실 위 사무실 남쪽 벽)이 뚫렸었다. 지금은 대상 남 · 동쪽 면(카메라 축 기준)만 뚫린다.
 ((2) 사용자 — 컷아웃 다시): ① 검정 = 외곽선 헐 패스(벽 뒷면을 검정으로)가 벽에 붙으면 앞뒤 디더 폭(`depthSoftness`) 안에 걸려 반만 지워져 구멍 안이 검게 보였음 → `WallCutoutClipMode(pos, hull)`, `APC_Outline.hlsl`의 `OutlineCutout`은 hull = true: 기둥 아니면 대상보다 카메라 쪽(`hit < 0`)이면 앞뒤 디더 없이 다 지움 ② 강제 뚫기(FORCE)의 뒤쪽 건너뛰기는 **모서리 조각만**(비트 4 `CornerLayerBit` · hlsl `WALL_CUTOUT_CORNER_BIT`, `Force(renderer, hole, corner)`) — 직선 조각(변 · cap · 문)은 면 축으로 재면 남쪽 변 문틀 옆면(x 면)이 '뒤'로 남아 세로 조각이 떴다 ③ `structurePrefixes`에서 `tree_` 뺌(공장 밖 나무는 안 뚫음 — 4개 씬 값도). MCP Play: 남 · 동 외벽에 붙어도 검정 없음, 서쪽 외벽 위 안 뚫림, 나무 그대로, 사장실 문 앞 · 동쪽 변 세로 조각 · 검정 없음, 북쪽 외벽 구멍 없음.
 (M41-7 — 하차장 회전 뒤 안 뚫림): `Adopt`는 이미 스캔이 본 렌더러도 컷아웃 재질로 바꾼다 — 처음 시점에서 Keep이라 건너뛴 주차장을 `SiteWalls.Build`가 회전으로 제외를 풀 때 넘긴다(스캔은 해금 · 이동 · 레벨업 때만 돌아 회전 뒤엔 다시 안 봄).

- **벽이 아닌 오브젝트** ([WallCutout.Occluders.cs](../Scripts/Visuals/WallCutout.Occluders.cs), 2026-12-28 사용자): `SiteGrid` 자식(칸 · 대포)과 씬 맨 위 오브젝트를 한 프레임에 하나씩 훑어 렌더러를 모으고, 0.1초마다 `Covers`로 가리는 것만 `CutShelf`. 벨트 위 상자는 `ConveyorBelt.Holed`. **빼는 것**(`Excluded`): 선반, 나무(`tree_` 모델), 크레인 · 작업대(`PlacedObject.Id`), 쌓인 상자(`CargoPile`은 늘 `Cut` false), 상하차 출구(`WallFadeTarget`이 `KeepLayerBit`을 켬), 간판(`sign_` 모델), 기차(`TrainService` 자식 — 기관차 · 짐칸), 방 모듈(`SiteWalls.IsRoom` — 사무실 · 휴게실, 안의 오브젝트 · `RoomSign`까지 통째로), 스킨 모델 중 트럭 아닌 것(캐릭터), `Cargo` 오브젝트, TMP · 스프라이트 · 파티클, 꼭대기가 0.4m 아래, 구멍을 지원하지 않는 셰이더. 덩어리째 빼는 것: 플레이어 · `StaffService` · `CargoPool`. 배경은 이름 스캔이 맡는다. 대포 안(플레이어 크기 0)에서는 대상 0개.
- **오브젝트 구멍 판정** (옛 선반 구멍): `Covers(bounds)` = 경계 상자가 구멍 대상(플레이어 · 켜진 발판) 앞에서 구멍과 겹치나(위에서 내려다보는 벨트 설치 화면은 늘 false), `CutShelf(r, on)` = 재질 사본 + 비트 8 `ShelfLayerBit` / 원래대로 — `WallCutout.Occluders`가 부른다. 셰이더는 픽셀의 수평 위치를 x · z 축마다 재서 앞이면 뚫는다(벽처럼 면으로 재면 판 · 옆판 · 상자마다 갈려 조각이 남고, 대각선 하나로 재면 톱니). 외곽선 뒷면은 1m 뒤까지 지움(`SHELF_HULL_MARGIN` — 기둥 속 검은 면). 값 `shelfRadius` 3.4 · `shelfSoftness` 1.2 · `shelfDepthSoftness` 0.3 `임시`(전역 `_WallCutoutShelf`).
- **동작**: 매 프레임 구멍 대상 배열 `_WallCutoutCenters`(최대 8 = `MaxTargets` = hlsl `WALL_CUTOUT_MAX`, [0] = 플레이어 발 + `height` · `radius`만 씀 — 트럭 대상 `WallCutoutTarget`은 삭제) · `_WallCutoutCount`(= 1) · 디더 폭 · `depthBias`를 전역 셰이더 값으로 (배열로 바뀜). 픽셀마다 대상 수만큼 반복해 가장 많이 버리는 값을 씀. 부지가 바뀔 때만(켜질 때, `SiteGrid.OnUnlocked`, `OnMoved`, 레벨 변경 = 공사 울타리, 전에는 0.5초마다) 그 프레임 LateUpdate에서 씬 렌더러를 한 번 훑어, 이름이 `structurePrefixes`(wall_ · pillar_ · window_ · parking 등, `tree_`는 뺌)로 시작하는 렌더러(또는 부모)와 `extraWalls` 아래 렌더러의 URP Lit 재질을 사본 + 컷아웃 셰이더로 바꿈. 지워진 옛 벽 조각은 그때 목록에서 뺌. 끄면 되돌림.
- **주의**: `SiteWalls` 반투명(`WallFadeConfig.enabled`)과 같이 켜면 같은 재질을 둘이 바꿔 충돌 — 하나만 켠다. 해금 · 레벨업 신호 없이 구조물을 새로 만드는 코드를 추가하면 그 벽에는 구멍이 안 난다 → 그 코드에서도 신호를 내거나 여기 구독을 더한다.
- **해금 → 사무실 타일 구매 · 직접 배치로 바뀔 때 (예정)**: ① 권장 — 배치 순간 기존 `SiteGrid` 이벤트를 낸다(새 칸 `OnUnlocked`, 옮김 `OnMoved`). `SiteWalls` · `SiteUnlocker`도 같은 이벤트를 구독하므로 WallCutout은 고칠 것 없음. ② 새 이벤트(예: `OnTilePlaced`)를 만들면 `WallCutout.Start`에 `grid.OnTilePlaced.Subscribe(_ => dirty = true).AddTo(this);` 한 줄 추가(+ `SiteWalls` · `SiteUnlocker`에도). 신호는 배치 연출이 끝나 구조물이 **다 생긴 뒤** 낸다 — 벽 찾기는 신호가 온 프레임 끝에 한 번만 돈다. 드래그 미리보기(고스트)는 훑지 않아 구멍이 안 남(의도). 훑는 시간 · 바꾼 렌더러 수를 정적 `LastScanMs` · `MaxScanMs` · `ScanCount` · `TotalScanMs` · `SwappedCount`로 남김 → `PerformanceHUD`가 표시. 예전 0.5초 방식은 실기기 비교(1회 12.7ms, GC의 절반) 뒤 지움.

#### CutoutCap
[Visuals/CutoutCap.cs](../Scripts/Visuals/CutoutCap.cs)

- **역할**: 컷아웃으로 잘린 면을 채우는 판. 건물을 밑동 높이(`WallCutout.baseHeight`)에서 수평으로 자른 단면을 가장 긴 벽의 재질로 칠한다.
- **동작**: `WallCutout.UpdateCaps`가 건물이 처음 뚫릴 때 `Create`로 한 번 만들고 뚫린 동안만 켠다. `Slice`는 0.05m 줄마다 벽을 만난 순서로 안쪽을 찾는다 — 두 방향 중 둘레가 덜 끊긴 쪽, 안 닫힌 줄(한 겹짜리 문틀)은 앞뒤 줄 중 좁은 쪽을 따른다.
- **주의**: 모델 fbx는 **Read/Write를 켠다** — 꺼진 조각은 단면에서 빠진다. 만든 뒤 밑동 모양이 바뀌어도 다시 만들지 않는다. 테스트 `CutoutCapTests`.

#### DayLighting
[Visuals/DayLighting.cs](../Scripts/Visuals/DayLighting.cs) · 셰이더 쪽 `Shaders/APC_DayTint.hlsl`(`ApplyDayTint`, `APC/Flat` · `APC/Toon` · `APC/ParticleFlat`이 부름)

- **역할**: 시간대 조명 — 건물(열린 칸) 밖은 파트(오전 · 오후 · 새벽) 색, 안은 늘 낮. 파산이면 안만 어둡게. 새벽엔 하차 · 상차장 문 밖으로 실내 빛이 샌다.
- **동작**: 방향광 · 주변광은 건드리지 않는다. `SiteGrid.OpenedCells`로 칸 마스크를 만들어 전역 `_DayInteriorMask` · `_DayInteriorMaskST`, 해금(`OnUnlocked`) 때 다시. 매 프레임 `_DayExteriorShade` · `_DayInteriorShade`(= 1 − 색) — 실외는 `transitionSeconds`(4초) 동안 `MoveTowards`, 실내 파산(`BankruptLight` 0.3)은 페이드 없이 한 번에. 후처리가 깊이로 월드 위치를 되돌려 마스크 안이면 실내, 밖(하늘 포함)이면 실외를 곱한다.
  - **하늘**: 카메라를 단색 지우기로 바꾸고 매 프레임 색을 넣는다. 새 물류센터는 잔디색(`CenterConfig.LawnColor`) — 10 × 10을 멀리서 보면 화면 구석이 잔디 바닥 끝 바깥이다.
  - **문 빛**: 새벽 정도 `night`(실외와 같은 속도로 0 ↔ 1) × 실내 밝기 → `_DoorLightStrength`. 0보다 크면 매 프레임 `Registry<InboundBay>` · `Registry<OutboundBay>`마다 문 자리(베이 칸 가운데에서 `ParkPoint` 바깥 방향으로 반 칸 = 주차장 쪽 칸 경계, 옆 위치는 주차 줄)를 `_DoorLights`(최대 8) · `_DoorLightShape`로. 후처리가 픽셀마다 문 안쪽 가상 광원(문 안 8m · 높이 13m `임시`)에서 그 점까지 선이 문 구멍(셔터 `truck_exit` 크기 = 반폭 2.6 · 높이 5.74m)을 지나는지 보고, 지나면 그 픽셀에 **실내(낮) 색**을 곱한다 — 툰 빛기둥, 경계 1픽셀만 부드럽게, 2단(문 가까이 낮 색 그대로 · 멀리 밤과 반쯤 섞음). 끝(문 위쪽 경계 쪽 35% `임시`)은 제곱 감쇠로 흐리게 사라진다 — 옆 경계만 또렷. 바닥 빛은 문에서 약 6.3m (= 거리 × 문 높이 / (광원 높이 − 문 높이)). 빛을 더하지 않고 곱하는 색만 바꾸므로 모바일(HDR 꺼짐)에서도 그대로.

- **연결**: `PartService.Awake`가 씬에 없으면 붙인다. 디버그 Site 줄 `Auto/AM/PM/Night`(`ForcePart`) · `Bankrupt`.
- **주의**: 전역 값이 0이면 셰이더는 아무것도 안 바꾼다(DayLighting 없는 씬 · 에디터). 위 동작 설명의 "후처리"는 지금은 각 물체 셰이더. 벽은 경계에 걸쳐 있어 바깥 면 = 실외 색, 안쪽 면 = 실내 색. 하차 · 상차장 모듈도 열린 칸이라 실내.

#### SizedModel
[Visuals/SizedModel.cs](../Scripts/Visuals/SizedModel.cs)

- **역할**: `CenterSizeConfig` 배율을 모델에만 건다 (새 물류센터, 겉모습만 — 2026-12-29 사용자).
- **동작**: `Attach(주인, database, 배율 고르기, 모델, 건 뒤, 같이 올릴 것…)`. 모델에 붙은 `BoxCollider` · `NavMeshObstacle`은 거꾸로 나눠 실제 크기를 지키고, 이름표 · 손 자리는 크기는 두고 위치만 옮긴다. 인스펙터에서 값을 바꾸면(`EditorValuesChanged`) 바로 다시 건다.
- **연결**: `PlacedObject.Start`(건물 · 선반 · 게이트, 모델 = `ModelOf`: `ShelfModel` · `Art` · `Models` · `CatGate` · `Box_Interaction`), `SharedStorage`(하차 팔레트 — 통 벽에 걸고 `Resize`가 쌓인 상자 · 자리도 같은 배율로), `StaffWorker.Wear` · `PlayerSetup`(`CarryMaxIndicator.HeadScale`도), `TrainService.Take`. 트럭은 뒷면을 다시 맞춰야 해 `TruckRig.Fit`이, 대포는 기둥 높이와 같이 `CannonShow.FitHeight`가 직접 읽는다.
- **주의**: `CenterConfig`가 없는 씬(옛 Game · 시안)에서는 붙지 않는다. 크기 연출이 도는 노드에 걸면 연출이 배율을 덮는다 — 연출은 `Art` 안쪽 노드에 건다. 새 건물을 넣으면 `CenterSizeConfig.Of`에도 줄을 넣는다(`CenterConfigTests`가 잡음).

#### CurvedWorld
[Visuals/CurvedWorld.cs](../Scripts/Visuals/CurvedWorld.cs) · 셰이더 함수 `Shaders/CurvedWorld.hlsl`

- **역할**: 땅이 둥글게 휘어 보이게 한다 (시험, `CurvedWorldConfig`로 켜고 끔 — 2026-12-30). 그림만 휘고 물리 · 길찾기 · 배치는 평평한 그대로.
- **동작**: 메인 카메라를 그리는 동안만 전역 값 `_CurvedCenter` · `_CurvedAxis`를 넣고, 셰이더의 `CurvedHClip`이 화면 자리만 `세기 × 거리²`만큼 내린다. 켠 동안 정점이 드문 메시는 촘촘한 것으로, Unity 기본 셰이더 재질은 휘는 것으로 바꿔 끼우고 끄면 되돌린다. 배치 화면에서는 세기 0. 배경은 하늘색으로 바꾼다(시간대 빛은 따라감).
- **연결**: `CameraRig.Start`가 `CenterConfig.Curved`가 있을 때만 붙인다. `OwnCamera`면 `CameraRig`가 원근 · 각도 · 방향을 이 설정에서 읽는다(`Lens`, `ControlsConfig` 값은 안 씀).
- **주의**: 터치 · 화면 위 UI · 월드 글자 · 스프라이트는 아직 평평한 자리를 쓴다 ([CurvedWorldCheckList.md](CurvedWorldCheckList.md) C2). 땅 위 물체에 쓸 새 셰이더는 모든 화면 패스에서 `TransformWorldToHClip` 대신 `CurvedHClip`을 부른다(ShadowCaster 빼고).

#### BlobShadow
[Visuals/BlobShadow.cs](../Scripts/Visuals/BlobShadow.cs) · 셰이더 `Shaders/BlobShadow.shader`(`APC/BlobShadow`) · 재질 `Resources/M_BlobShadow`

- **역할**: 캐릭터 발밑 원형 그림자. 메인 라이트 그림자(Mobile · PC 렌더 에셋 모두 끔)를 대신한다.
- **동작**: 정적 `Attach(대상, 지름)` — 자식 `BlobShadow` 쿼드(내장 Quad, 바닥에 눕힘, 발 위 0.14m — 바닥 타일 윗면 0.117 위)를 만들거나 지름만 바꾼다. 셰이더는 곱하기 합성 + UV 가운데에서 멀수록 옅게(텍스처 없음), SRP Batcher.
- **연결**: `PlayerSetup.Start`(1.1m), `StaffWorker.SetRole`(1.1m, 지게차 2.4m), `PlayerSetup.ToolShadow`(도구 구루마, 롤테이너 — 플레이어 자식 `ToolShadow`, 도구 발자국 × 1.5 타원, 도구 없으면 끔). 겹이름 `Attach(대상, 이름, 가로·세로 지름, 로컬 중심)`. 도구 아래가 아니라 플레이어 자식인 이유: `ToolRenderers`(PlayerMover 벽 거리)에 섞이지 않게.
- **디버그**: `SetHidden(bool)` — 블롭과 실시간 그림자(`SunShadows`)를 끄고 켠다. 새로 붙는 그림자도 `Hidden`을 따른다. DebugMenu Site 줄 `Shadows` · 설정 창 그림자 토글. **기본 켬** (R15, 옛: 숨김). 블롭은 저사양 등급에서만 그린다(보통 등급은 `SunShadows`).
- **주의**: GPU 인스턴싱(`Graphics.RenderMeshInstanced` · 재질 인스턴싱)으로는 이 프로젝트에서 그려지지 않아 뺐다(원인 미확인). 보통 등급에서는 움직이는 것 · 정적 물체 모두 `SunShadows`(R15), 블롭은 저사양 등급 대신용.

#### DecalBatch
[Visuals/DecalBatch.cs](../Scripts/Visuals/DecalBatch.cs) · 재질 `Resources/M_BlobShadow` · `Resources/M_RoleRing`(`APC/Flat` + `_LAMBERT` · `_VERTEX_COLOR`)

- **역할**: 움직이는 바닥 판 — 블롭 그림자 · 알바 역할 원판 — 을 종류마다 메시 하나로 그린다. 전엔 판마다 렌더러였고 원판은 MaterialPropertyBlock이라 SRP Batcher로도 안 묶였다.
- **동작**: static `AddBlob(표시)` · `AddRing(표시)` → `Decal`(`Marker` · `Color`). 처음 부를 때 `DecalBatch` 오브젝트와 `Blobs` · `RoleRings` 자식 렌더러(그림자 끔)를 만든다. `[DefaultExecutionOrder(1000)]` `LateUpdate`에서 켜진 표시마다 판(블롭 = 1 × 1 쿼드, 원판 = 로컬 y 1 · 반지름 0.5 · 20조각 원)을 월드 꼭짓점으로 다시 쓴다. 판 수가 바뀔 때만 삼각형 · UV를 다시 만든다. 원판 색은 정점 색(선형 공간이면 `.linear`로 바꿔 넣음). 지워진 표시는 빼고, 꺼진 표시는 건너뛰며, 블롭은 `BlobShadow.Hidden`이면 안 그린다.
- **연결**: `BlobShadow.Attach`, `StaffWorker.Awake`(`body` 원판).
- **주의**: Play 중이 아니거나 재질이 없으면 null(부르는 쪽이 옛 방식으로). `_VERTEX_COLOR`는 `shader_feature_local`이라 `M_RoleRing` 에셋이 켜 두어야 빌드에 들어간다. 측정(줌아웃, 알바 40명, 같은 프레임): 옛 원판 404 Batches · SetPass 77 → 382 · 51.

#### Footprints
[Visuals/Footprints.cs](../Scripts/Visuals/Footprints.cs) · 재질 `Art/VFX/Footprint/M_Footprint`(`APC/ParticleFlat`) · 그림 `T_Footprint.png`

- **역할**: 플레이어 · 걷는 알바의 발자국. **Game 씬에만** 있는 `Footprints` 오브젝트(ParticleSystem 하나를 모두가 같이 씀 = 드로 1).
- **동작**: `LateUpdate`에서 `Registry<StaffWorker>`와 플레이어가 `stride`(0.7m) 움직일 때마다 왼 · 오른쪽(`side` 0.2m) 번갈아 `Emit` 1개, 방향 = 움직인 방향. 지게차를 탔거나(`Riding`) 끌려가는 중(`Dragged`) · 2.8m 넘게 순간이동이면 안 찍음. **LOD**: 걸음마다 화면 안인지 재서 밖이면 안 찍고, `CameraRig.ZoomedOut`(40m 넘음 — 외곽선 · 용량 글자와 같은 기준)이면 아무도 안 찍음.
- **연결**: 수명 1초 · 크기 0.7 · 색 · 옅어짐(0.3초 뒤부터)은 같은 오브젝트의 ParticleSystem 인스펙터에서.
- **주의**: TycoonTest는 Game 씬을 복사해 만들므로 `TycoonTestBuilder.BuildScene`이 지운다. 걷기 먼지(`VFX_WalkDust`)도 여기서 걸음마다 뿜는다 — 알바마다 붙이지 않는다(2026-12-28 뺌, 100명이면 매 프레임 비용). 플레이어 것은 그대로 붙어 있다.

#### SunShadows
[Visuals/SunShadows.cs](../Scripts/Visuals/SunShadows.cs) · 셰이더 `Shaders/FloorShadow.shader`(`APC/FloorShadow`) · `Shaders/ShadowCaster.hlsl` · 재질 `Resources/M_FloorShadow`

- **역할**: 방향광 실시간 그림자 (R15, 옛 `BakedShadows` 구운 그림자 — 움직이는 물체의 그림자가 멈춰 있던 문제, GDD 14.2).
- **동작**: 바닥 높이(0.13m)의 큰 판 하나가 메인 라이트 그림자 지도를 9점 평균해 곱하기로 어둡게 한다. 빛 방향 = 셰이딩 빛 방위 + `SunTurn` 89°, 기울기 `SunTilt` 38° `임시`. 그림자 거리를 화면에 보이는 바닥까지로 맞추고(LateUpdate → Ticker `ILateUpdate`), 끝날 때 렌더 에셋 값을 되돌린다.
- **연결**: `SiteGrid.Awake`가 붙인다. 방향은 `CameraRig.TurnSun`이 시점과 같이 돌린다. `BlobShadow.Hidden`(설정 · 디버그 토글, 기본 켬)이거나 `GraphicsTier.Low`면 빛과 판을 끈다.
- **주의**: 물체 윗면 · 옆면에는 그림자가 안 생긴다. 벽은 드리우지 않는다(`SiteWalls.NoShadow` · `WallFadeTarget`). 새 월드 셰이더는 `ShadowCaster` 패스를 넣는다(`APC/SoftTone` · `Flat` · `MatCap` · `MatCapToon` · `Toon`에 있음).

#### PaletteShade
[Visuals/PaletteShade.cs](../Scripts/Visuals/PaletteShade.cs) · 재질 `Art/Materials/M_PropUnlit`(URP Unlit + `Color_Pallet`) · 버퍼 `Art/PaletteShade/{프리팹}.asset`

- **역할**: 팔레트 셰이딩. 메시는 원본 fbx 그대로, 회전(0 · 90 · 180 · 270°)마다 UV0만 담은 버퍼를 `additionalVertexStreams`로 붙여 면마다 팔레트 칸(밝기)을 바꾼다. 언릿이라 게임 라이트를 안 받는다.
- **동작**: `Start`에서 한 번, 그리고 `Refresh(root)`(아래 전부)를 부를 때만 월드 y 회전(`Rotation`, 90° 단위)의 버퍼를 붙인다. 매 프레임 보지 않는다.
- **연결**: `Refresh` 호출 = `ObjectPlacer.RotateSelected` · 되돌리기, `SiteGrid` 모듈 옮기기 · 돌리기(`ApplyArrangement` · 기존 모듈 자리 바꿈). `ApcTestTool`이 붙이고 채운다.
- **주의**: 실행 중 오브젝트를 돌리는 코드를 새로 넣으면 `Refresh`를 부른다. 버퍼를 붙인 렌더러는 정적 · 동적 배칭에서 빠진다(SRP 배처는 유지).

#### BoneSkin
[Visuals/BoneSkin.cs](../Scripts/Visuals/BoneSkin.cs) · [Data/BoneSkinSet.cs](../Scripts/Data/BoneSkinSet.cs) · [Editor/BoneSkinBaker.cs](../Scripts/Editor/BoneSkinBaker.cs)

- **역할**: 본 베이킹 — 알바 · 역원 · 조 대원을 Animator · 스킨 메시 없이, 미리 구운 뼈 행렬 텍스처로 셰이더(`Shaders/BoneSkin.hlsl`)가 움직인다. 플레이어만 Animator.
- **굽기**: 메뉴 `APC > Art > Bake Worker Animations`(`BoneSkinBaker`) → `Data/BoneSkinSet.asset`(모델 14종 × 동작 11개, 1.8MB, `GameDatabase.BoneSkins`). 게임 중에는 굽지 않는다.
- **동작**: `Create`가 모델 아래 `BakedSkin`(`MeshRenderer`)을 만들고, `Play(상태)`가 바뀔 때만 값 4개를 재질 블록에 넣는다. `FollowHead`를 부르면 멈춰 있는 머리뼈를 구운 자리로 매 프레임 옮긴다(대방출 머리띠).
- **연결**: `SkinnedCombine.Combine(모델, BoneSkins)`이 만들고 Animator를 끈다. `CharacterAnimator`가 상태마다 부름. `ObserveOutline`(탭) · `WallCutout`(가림 제외) · 지게차 지붕 자르기는 이름 `BakedSkin`으로 알아본다.
- **주의**: 모델 · 애니를 바꾸면 **다시 굽는다** — 안 구우면 옛 동작이 나온다(콘솔 경고 · `BoneSkinTests`가 알림, 뼈 수까지 다르면 에러를 찍고 Animator로 그림). 동작을 더하면 `BoneSkinSet.States`에도. 뼈에 물건을 붙이려면 `FollowHead`처럼 따로 옮겨야 한다. `APC/Toon`에 패스를 더하면 `APC_BONE_SKIN`도 넣는다. 섞는 시간 0.12초 · 30fps는 셰이더와 같은 값. `M_Toon`의 GPU 인스턴싱을 끄면 빌드에서 변형이 빠진다. 비교 = `DebugMenu` `Anim:` 버튼(`BoneSkin.Enabled`, 알바의 지금 모습만).

#### SkinnedCombine
[Visuals/SkinnedCombine.cs](../Scripts/Visuals/SkinnedCombine.cs)

- **역할**: 알바 스킨 메시 합치기 — 드로 줄이기. 알바 1명 = 스킨 메시 6개 × (툰 + 외곽선 2패스 + PC는 깊이 · 노멀) 드로라 100명이면 배치 2000 가까이 됐다.
- **본 베이킹**: `Combine(루트, BoneSkins)`이면 합친 메시에 뼈 번호 · 가중치를 uv4 · uv5로 넣고 스킨 렌더러 대신 `BoneSkin`을 만든다. 아래 스킨 렌더러 길은 비교할 때 · 구운 것이 없을 때만.
- **동작**: 정적 `Combine(코스튬 루트)` — `StaffWorker.Setup`이 고른 코스튬에 부른다(CharacterToon이 이미 재질을 바꾼 뒤). 켜진 SkinnedMeshRenderer들의 정점 · 노멀 · 탄젠트 · UV · 색 · 뼈 가중치를 이어 붙이고(정점은 원래 메시 공간, bindpose 그대로 — 스킨 결과는 렌더러 위치와 무관), 뼈 배열은 부품 순서대로 이어 붙인다(중복 허용). 재질별 서브메시 → 새 자식 `CombinedSkin` 렌더러 하나, 원래 부품은 끈다(남겨 둠). 재질 2~4개가 셰이더 · 값 · 켜진 패스가 같고 텍스처만 다르면(유니폼 피부 · 옷 · 머리) `Graphics.CopyTexture`로 2×2 아틀라스(GPU만, 기기 압축 형식 그대로, 밉은 압축 블록 크기까지) + UV를 칸으로 옮겨 **서브메시 1개 · 공유 재질 1개**. 합친 메시 · 아틀라스는 코스튬(메시 · 재질 묶음)마다 한 번 만들어 캐시.
- **주의**: 메시 fbx는 Read/Write 켬(`Art/Model/Worker` 알바 fbx 5개, 꺼져 있으면 합치지 않음). UV가 0~1 밖이면 아틀라스가 깨진다(유니폼 0.014~0.987 확인). 플레이어는 합치지 않음. 결과(TycoonTest 알바 100명): PC 기본 화면 배치 2323 → 1376(합치기만), 줌아웃 추정 알바 1명 스킨 드로 8.2 → 3.2(아틀라스 포함), 유니폼 95명 서브메시 1 · 코스튬 5명은 재질 1~2라 그대로. 아틀라스 텍스처 형식(Android 빌드 설정이면 ASTC)을 이 기기가 못 쓰면(`SystemInfo.IsFormatSupported`, PC 에디터) 아틀라스 없이 합친다 (전에는 `new Texture2D` 실패 NRE로 TycoonTest 알바 뽑기가 첫 명에서 멈춤). 텍스처 크기(밉마다)가 압축 블록(ASTC 6×6 등)으로 나누어떨어지지 않으면 아틀라스를 안 만든다 — 512²는 Android에서 아틀라스 없음(깨짐 방지). 합친 뒤 `Animator.Rebind` — 알바 Animator가 CullUpdateTransforms라 묶을 때 본 렌더러(합치며 끈 것)만 알면 늘 안 보임으로 판단해 뼈가 멈춘다.

#### CharacterToon
[Visuals/CharacterToon.cs](../Scripts/Visuals/CharacterToon.cs)

- **역할**: 캐릭터 툰 + 검정 외곽선. 켜지면 자식 `SkinnedMeshRenderer`(꺼진 코스튬 포함)의 URP Lit 재질을 "원래 재질 사본 + `M_Toon`(`APC/Toon`, `Shaders/Toon/APC_Toon.shader`) 셰이더"로 바꾼다. 외곽선은 같은 셰이더의 Outline 3패스라 슬롯을 붙이지 않는다(2026-11-24부터. 전엔 마지막 슬롯에 `M_Outline`을 붙여 마지막 서브메시에만 선이 생겼고, 지금은 서브메시마다 생김). Lit에 없는 값(그림자 · 외곽선)은 `M_Toon`에서 복사, 사본은 `OutlineOuter` 끔. `outline` 체크를 끄면 외곽선 패스도 끔. 끄면 되돌림. 들고 있는 상자(MeshRenderer)는 건드리지 않음. (버그): 툰 사본은 `OnDestroy`에서만 지운다 — 합친 스킨(SkinnedCombine, 아틀라스 없을 때)이 사본을 직접 들고 있어, 퇴근(꺼짐) 때 지우면 다음 파트에 코스튬이 재질 없음(보라색)이 됐다.
- **연결**: 씬 `Player` · `StaffWorker` 프리팹 루트 (MCP).
- **주의**: Shader Graph → HLSL(같은 화면, 픽셀 차이 0). 그래프처럼 라이트 색 · 그림자 받기 · 안개 · `_BaseMap` 타일링은 안 쓰고 SSAO는 곱한다. 패스 = ForwardToon · ShadowCaster · DepthOnly · DepthNormals · OutlineMask · OutlineHull · OutlineOuter · OutlineHiddenMask · OutlineHidden, 인스턴싱 변형 없음(스킨 메시 전용). 외곽선은 원래 노멀로만 민다 — 캐릭터 메시에는 uv3가 없고, 없는 채널은 0이 아니라 uv0이 읽혀 선이 한쪽으로 쏠리고 끊긴다(2026-12-30). 스텐실 규칙을 바꾸면 `APC_OutlineStencil.shader`와 함께 고친다(함수는 `Shaders/Outline/APC_Outline.hlsl` 공용). APC_Toon은 그림자색 = 채도(원색, `_ShadowSaturation` 0~3, 기본 1) × 명도(`_ShadowBrightness` 0~1, 기본 0.5) × 색조(`_BaseMap` A채널로 `_ShadowWarmColor`(검정) ↔ `_ShadowCoolColor`(흰색) 섞음, 둘 다 기본 흰색), 밝은 쪽 = 원색으로 따로 만든 뒤 빛 경계로 섞는다. 경계는 `smoothstep(0.5 ± _ShadowSoftness, N·L)`(0.001~0.5, 기본 0.1)로 그라데이션. 이 네 값은 Lit 재질에 없어서 사본을 만들 때 `M_Toon` 값을 복사한다. 사본은 켜질 때 만드므로 Play 중에 M_Toon 값을 바꾸면 컴포넌트를 껐다 켜야 반영된다.

#### ObserveOutline · ObserveOutlinePicker
[Visuals/ObserveOutline.cs](../Scripts/Visuals/ObserveOutline.cs) · [Visuals/ObserveOutlinePicker.cs](../Scripts/Visuals/ObserveOutlinePicker.cs)

- **역할**: 알바를 탭하면 외곽선을 흰색(`M_Outline_Observed`)으로 (한 번에 한 명, 다시 탭 · 빈 곳 탭 = 해제). Picker는 Play 시작 때 스스로 생김(DontDestroyOnLoad), 렌더러 범위로 고름(콜라이더 없음), 드래그 · UI 탭 무시.
- **동작**: 외곽선 슬롯(`APC/OutlineStencil`)은 `M_Outline_Observed`로, 툰 재질(`_StencilGroup` 있음)은 관찰 사본(그룹 255 · 색 · 바깥 테두리를 `M_Outline_Observed` 값으로, `OutlineOuter` 켬)으로 바꾼다. 사본은 해제 때 지움.
- **연결**: `ObserveOutline`은 `StaffWorker` 프리팹 루트.

#### OutlinePasses
[Visuals/OutlinePasses.cs](../Scripts/Visuals/OutlinePasses.cs)

- **역할**: 외곽선 셰이더(`APC/OutlineStencil` · `APC/Toon`)의 LightMode 패스 5개(Mask · Hull · Outer · HiddenMask · Hidden)를 카메라마다 넣는다 — 렌더러 에셋 수정 없음. Play 중에만(편집 화면엔 외곽선 없음).
- **관찰 외곽선** (2026-12-30): `Enabled`가 꺼져 있어도 흰 외곽선이 켜진 동안(`Observed` > 0, `ObserveOutline`이 셈)은 Mask를 넣는다 — 없으면 팔 · 조끼 안쪽에도 흰 줄이 생긴다. 저사양도 같다. `APC/Toon`의 Outer는 양면으로 그린다 — 치마 밑단처럼 뚫린 메시는 뒷면만으로 선이 안 나온다(몸 위는 Mask가 막음).
- **가려진 알바 외곽선** (2026-12-30): `APC/Toon`의 `OutlineHiddenMask`(몸 자리에 스텐실 128) → `OutlineHidden`(ZTest Greater, 흰색). 본 베이킹한 알바 · 역원 · 조 대원만 그린다(`_BONE_SKIN`). 가까운 가림을 무시하는 거리는 셰이더의 `HIDDEN_GAP`. Outer가 쓴 스텐실 비트를 다시 쓰므로 순서를 바꾸지 않는다. 캐릭터가 아닌 `APC/Toon` 재질(동물 트럭 2 · `M_Station`)은 두 패스를 꺼 둔다 — 새로 만들 때도 끈다(켜 두면 그 모양대로 뒤쪽 알바의 테두리가 지워진다).
- **주의**: 렌더러 에셋에 같은 LightMode Render Objects 피처를 넣으면 두 번 그려진다. 에디터 `OutlineValidator`가 확인.

#### GraphicsTier
[Visuals/GraphicsTier.cs](../Scripts/Visuals/GraphicsTier.cs)

- **역할**: 저사양 등급. 기기 RAM 4GB 이하(`LowMemoryMb` `임시`)면 `Low` — 렌더 배율 0.65(`LowRenderScale`), `OutlinePasses`가 Mask를 뺀다(흰 외곽선이 켜진 동안은 넣음).
- **연결**: `GameManager.Awake`가 `Apply` 한 번. 결과는 로그 `[GraphicsTier] RAM …MB → 저사양/보통`.
- **주의**: 에디터는 건너뛴다(렌더 에셋 자산 `renderScale`을 고치게 됨). fuffi(2.8GB) = 저사양, 8GB 테스트 기기 = 보통.

#### PropPalette
[Visuals/PropPalette.cs](../Scripts/Visuals/PropPalette.cs)

- **역할**: 모델 색 팔레트 고르기. 새 모델(`Art/Model/Prop`)과 옛 모델(`Art/Model/Prop_old`)은 팔레트 텍스처가 달라, 갈아 끼운 모델에 `M_Prop`(새) 또는 `M_Prop_Old`(옛)를 입힌다. 정적 `Pick(fbx 재질, modern, legacy)` · `Apply(렌더러, modern, legacy)`.
- **동작**: fbx 렌더러 재질이 이미 legacy(`M_Prop_Old`)면 옛 모델로 본다 — fbx는 가져올 때 폴더대로 `M_Prop` · `M_Prop_Old`를 입고 나온다(`FlatMaterialImport` v4).
- **주의**: 그래서 `M_Prop`과 `M_Prop2`는 **셰이더를 늘 같이** 바꾼다 — 한쪽만 바꾸면 Prop_2가 `M_Prop`(다른 팔레트)으로 갈아 끼워진다. 지금 둘 다 `APC/MatCapToon`.
- **연결**: `Cargo.ShowModel` · `RepackTable`(열린 상자) · `InboundTruck.SetModel`이 `LogisticsConfig.LegacyPropMaterial`(M_Prop_Old)과 함께 부른다.
- **주의**: shortcut — Prop_old 모델이 모두 새 모델로 바뀌면 클래스 · `legacyPropMaterial` · `M_Prop_Old`를 지운다. 프리팹 · 씬에 놓인 옛 모델 렌더러는 `M_Prop_Old`를 직접 단다.

#### InstancedLid
[Visuals/InstancedLid.cs](../Scripts/Visuals/InstancedLid.cs)

- **역할**: 캡슐 투명 뚜껑을 모아 드로 하나로 그린다.
- **동작**: 켜지면 제 `MeshRenderer`를 끄고 목록에 든다. 목록의 첫 뚜껑이 `LateUpdate`(순서 1000)에서 화면 안의 것만 먼 순서로 늘어놓아 `RenderMeshInstanced`.
- **연결**: 프리팹 `CapsuleCargo`의 `Capsule_top`, 재질 `M_CapsuleClear`(GPU Instancing 켬).
- **주의**: 첫 뚜껑의 메시 · 재질로 전부 그린다 — 뚜껑 모양이 둘 이상이 되면 나눠야 한다.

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

- **역할**: 전체 맵의 월드 표시: 작은 아이콘 + 게이지 바. 옛 글자(`CountLabel` 등) 자리에 붙고 그 글자는 끈다. 대기 트럭 줄은 `Row`, 글자 하나는 `Swap`.
- **동작**: 비면 안 보이고, 거의 찼으면(`warn`) 빨강 + 느낌표로 커진다. 줌아웃이면(부르는 쪽이 넘김) 경고만 남는다. 그림은 코드로 그린 텍스처 한 장 — 모두 같은 재질.
- **연결**: `StorageOverflow.UpdateMark`(0.5초마다) · `OutboundBay`(대기 트럭) · `RailDrawZone`. 게임 층이 쓰므로 Visuals에 있다.
- **주의**: `Game` 씬은 옛 글자 그대로.

#### SmoothNormals
[Visuals/SmoothNormals.cs](../Scripts/Visuals/SmoothNormals.cs)

- **역할**: 외곽선 헐용 부드러운 노멀을 uv3에 굽는다 — 각진 메시는 모서리 노멀이 면 노멀이라 선이 얇아지고 끊긴다.
- **동작**: 같은 위치(0.1mm로 반올림) 정점들의 서로 다른 노멀 평균. 맞선 노멀(얇은 판 앞뒤)처럼 합이 거의 0이면 원래 노멀.
- **연결**: `FlatMaterialImport`(소품 · 벽 fbx) · `OfficeWalls` · `SiteWalls`.
- **주의**: `CombineMeshes`는 uv3를 돌리지 않으므로 합친 메시는 합친 뒤 다시 부른다.

---

## 8. APC.Services — 서버 · 광고

게임 코드를 모르고 Rules 포트(`ISaveStore` · `IServerClock` · `IMetrics` · `IAds`)를 구현한다. 루트 `ProjectLifetimeScope`가 만들어 등록한다.

### 8.1 Server — 서버 연결

#### ServerService · IGameServer · ISaveDao · ServerConfig · Providers
[Server/](../Scripts/Server/)
- **역할 나눔**: `IGameServer` = 초기화 · 로그인 · 서버 시각 + `Save`(`ISaveDao`). `ISaveDao` = 세이브 읽기 · 쓰기 · 지우기(GameSave JSON 한 덩어리를 주고받음, `SaveLoadResult`도 여기). 뒤끝 Base는 `BackendSaveDao`(칼럼 나눔 · 바뀐 칼럼만)로 분리. `ServerService`는 `Server.Save.*`로 부름. **Firebase도 같은 구조**: `FirebaseServer` = 초기화 · 익명 로그인 · 서버 시각만, 세이브 = `FirebaseSaveDao`(Firestore 문서 `users/{uid}`에 뒤끝과 같은 칼럼 이름 · 바뀐 필드만 `SetAsync(MergeAll)` · 같은 바이트 로그, 옛 문서 `data` 한 칸도 읽음 — 옛 필드는 안 지움). 칼럼 규칙(`Map` · 나누기 `Split` · 합치기 `Merge` · 바뀐 것 `Changed` · `LogSent`)은 공용 `SaveColumns`(Server/) 한 곳 — 칼럼을 더하면 두 서버에 같이 적용. 자가 점검 `APC/Server/세이브 컬럼 자가 점검`(로컬 세이브 나누기 → 합치기 왕복, 뒤끝 = 글자 · Firestore = long).
- **보낸 바이트 로그**: `BackendSaveDao` · `FirebaseSaveDao`가 쓸 때마다 `[Server] 세이브 Update — 컬럼 N개 · 합계B (세이브 전체 B) : 컬럼별 B`. 바이트 = 값을 JSON으로 쓴 UTF-8 크기(HTTP 헤더 빼고). 글자 컬럼이 바뀌면 `[Server] objects 바뀜 @위치 (길이 a→b)` + 서버 · 지금 앞뒤 40자 (`SaveColumns.LogFirstDiff`). 오브젝트 위치는 `GameSave.Round3`(소수 3자리)로 저장 — `InverseTransformPoint` float 오차가 저장마다 바뀌어 objects가 매번 다시 가던 것.
- **동기 / 비동기**: `ISaveDao.WriteSaveAsync(json, sync)`. `GameSave.Save(sync: true)` = 백그라운드(`OnApplicationPause`) · 종료(`OnApplicationQuit`)만 — 비동기면 프로세스가 먼저 죽어 안 올라감. 나머지(파트 변경 · 배치 · 디버그 · 접속 때 로컬 올리기)는 뒤끝 `UpdateMyData(…, callback)` 비동기 → 끊김 없음. Insert · Load · Delete는 그대로 동기. Firebase는 원래 비동기라 `sync` 무시.
- **유저 지표 (사용자 — 강사님 요청 대시보드)**: 게임 코드는 주입받은 `IMetrics.Log(이벤트, (키, 값)...)`만 부른다. `IGameServer.Metrics`(`IMetricsSender`)가 받음 — 뒤끝 `BackendMetrics` = `Backend.GameLog.InsertLogV2`(비동기, 콘솔 로그 관리), Firebase `FirebaseMetrics` = `FirebaseAnalytics.LogEvent`(Android · iOS만 실제 전송, 콘솔 반영 몇 시간 ~ 하루 · 바로 보려면 DebugView). 서버는 `ServerConfig.provider`를 따름. 연결 전(`IsOnline` false) 이벤트는 최대 200개 모아 두고 `SetOnline(true)` 때 `Flush`. 에디터에선 `[Metrics] 이름 키=값` 로그. 이벤트 이름은 `MetricEvents`: `session_start`(level · day, `GameSave.Finish`) · `level_up`(level · day, `LevelProgress.ReachLevel`) · `tutorial_step`(step · total, 단계 끝날 때 — step == total = 완료, `TutorialGuide.Run`) · `bankrupt`(day · cash, `PartService` 정산) · `ad_view`(placement, 보상 받았을 때 `AdService`) · `hire`(role · cost, `StaffService.TryHire`) · `place`(kind = object · module · belt · belt_remove · gate · gate_remove · expand — `GameSave.PlacementSaved(save, kind)` 부르는 곳) · `error`(type · message 앞 120자 · where = 부른 곳 스택 한 줄, `App.ErrorReporter` — R10-2, 세션당 20건 · 같은 글 1번). DAU · 신규 · 리텐션은 두 서버 모두 로그인 · 앱 실행으로 따로 집계(이벤트 안 심음).
- **동작**: `ServerService`는 씬에 두지 않는다 — 루트 컨테이너가 1개 만들고 `DontDestroyOnLoad`. `ServerConfig`(`Assets/Resources/ServerConfig.asset`, 없으면 뒤끝)에서 고른 구현(`BackendServer` · `FirebaseServer`)의 `InitializeAsync` 결과를 `IsInitialized`에.
- **지금 쓰는 서버 = Base**: `ServerConfig.provider` 0(`BackendServer`) — 게임 정보 개인 테이블 `Save`. **컬럼 나눔**: `version` · `saved_at` + int `level` · `xp` · `carry_step` · `speed_step` · `truck_step` · `cash` · `pad_paid` + JSON 글자 `layout` · `objects` · `belts` · `staff` · `part` · `inventory`. GameSave JSON ↔ 컬럼은 `BackendSaveDao.Map` 한 곳(세이브 필드를 서버에 더하면 한 줄), 바뀐 컬럼만 `UpdateMyData`. 옛 행(`version` 없음)은 `data` 통째로 읽고 다음 저장이 컬럼으로 씀(`data`는 안 지움 — 남은 옛 값). 뒤끝 DB(프리뷰 1.0.1)를 그만 씀: 콘솔 테이블 에디터가 json 컬럼 있는 행을 고치거나 지우지 못함(where에 `"[object Object]"`) · string 컬럼 7개 테이블 생성이 이유 없는 500. `DeleteSaveAsync`는 `rowInDate`를 모르면 먼저 읽어서 찾음(접속 직후 예약 삭제가 Load보다 먼저라 옛 세이브가 되살아나던 것).
- **최종 스키마 컬럼**: 서버는 여전히 **행 하나**(표 4개로 나누지 않음 — 돈 · 배치가 한 번에 저장됨). 컬럼 = DTO 필드를 `SaveColumns`가 리플렉션으로 자동: `user_*` · `region_*`(int · enum = int, string 그대로, 나머지 JSON 글자) + `staff` · `modules`(JSON 글자), 모두 39개. `user_version`이 없으면 세이브 없음으로 본다. 위 옛 컬럼 이름은 안 씀. 점검 메뉴 `APC/Server/세이브 컬럼 자가 점검`. 뒤끝 실제 쓰기 · 다시 읽기 확인. 저장 시각은 `user_savedAt` — 옛 `saved_at` 등 옛 컬럼은 행에 남아 있어도 더는 안 바뀐다.
- **뒤끝 DB (~ 09) 삭제**: `BackendDatabaseServer` · `SaveRow` · `ServerProvider.BackendDatabase`(번호 3, 다시 쓰지 않음) · `ServerConfig.databaseUuid` · 패키지 `com.backnd.database` · `com.backnd.tools` · `backnd` 레지스트리 지움. 옛 코드는 git(`d2a9d02` 이전)에.
- **로컬 우선 ("로컬 먼저 쓰기"를 바꿈)**: 서버가 없어도 게임이 돈다. 원본 = `persistentDataPath/save_local.json` — `Awake`에서 동기로 읽어 `LocalSave`(GameSave.Start가 바로 씀), `WriteSave(json, reconnect)`는 늘 로컬에 동기로 쓰고(임시 파일 → 바꿔 넣기) `IsOnline`이면 서버에 올림. 옛 `save_pending.json`은 로컬 파일이 없을 때 옮김.
  - 연결(`Connect`, 뒤에서): 초기화 → 로그인 → (미뤄 둔 서버 지우기) → 서버 세이브 읽기 → `savedAt` 비교(글자 순서): 서버가 더 새것 → 로컬에 받고 `OnServerSaveNewer`(GameSave가 저장 막고 씬 다시 열기) / 로컬이 더 새것 · 서버 없음 → 올림 / 같음 → 그대로. 어느 단계든 실패 → `IsOffline`(오프라인 표시), 다음 파트 바뀜 저장(`reconnect: true`) 때 다시 시도. 백그라운드 · 종료 저장은 다시 연결 안 함(뒤끝 초기화가 동기라 멈출 수 있음).
  - 올리기 실패도 오프라인으로 돌려 다음 연결 때 `savedAt` 비교로 다시 올린다.
  - `DeleteSave`: `LocalSave = null` · 로컬 파일 지움(바로 다시 여는 씬이 옛 세이브를 안 읽게 먼저) + PlayerPrefs `save_delete_pending` → 연결돼 있으면 서버도 지금, 아니면 다음 연결 때 지움. Play 밖(에디터 메뉴)에서도 됨.

#### OfflineIndicator
[Server/OfflineIndicator.cs](../Scripts/Server/OfflineIndicator.cs)
- **역할**: 오프라인 표시 (`ServerErrorPopup` 지움 — 게임 멈춤, 종료 버튼 없음).
- **동작**: 주입받은 `ServerService`의 `IsOffline` · `OfflineChanged`를 보고 `badge`를 켜고 끈다. 첫 연결 중에는 안 켬(시도가 실패한 뒤에만).
- **연결**: Game 씬 `OfflineCanvas` → `Badge`(왼쪽 아래 24px, 170×48, 반투명 어두운 판 + "오프라인" 26pt, 꺼 둠).
- **주의**: 뒤끝 키 파일 `TheBackendSettings.asset`은 git에 안 올린다(.gitignore) — 키는 따로 받아 넣는다. `FirebaseServer`는 `#if APC_FIREBASE` 안(SDK 넣고 정의 추가해야 동작). 자세한 정리는 나중에.

#### Metrics
[Server/Metrics.cs](../Scripts/Server/Metrics.cs)

- **역할**: `IMetrics` 구현 — 서버 구현(`IGameServer.Metrics`)으로 지표 이벤트를 보낸다. 뒤끝 = GameLog, Firebase = Analytics.
- **동작**: 연결 전(초기화 · 로그인 · 오프라인)에 온 것은 모아 두었다가 연결되면 보낸다.
- **연결**: 루트 `ProjectLifetimeScope`가 만들어 `IMetrics`로 등록. `AdService` · `ErrorReporter` · `LevelProgress` 등.

#### SaveColumns
[Server/SaveColumns.cs](../Scripts/Server/SaveColumns.cs)

- **역할**: 서버 세이브 컬럼 규칙 — 뒤끝 `Save` 테이블과 Firebase `users/{uid}` 문서가 같은 컬럼을 쓴다. 행 하나 = 유저 하나.
- **동작**: `user_{칼럼}` · `region_{칼럼}`은 DTO 필드에서 자동, `staff` · `modules`는 표 전체를 JSON 글자 하나로. int · enum = int 컬럼, 글자 = 그대로, 나머지 = JSON 글자. 스키마 전(세이브 6까지) 컬럼은 읽지 않는다.
- **연결**: `BackendSaveDao` · `FirebaseSaveDao`. 점검 메뉴 `APC/Server/세이브 컬럼 자가 점검`(`SaveColumnsSelfTest`).
- **주의**: 지역이 하나라 region은 컬럼 — 지역이 늘면 `regions` 목록으로.

### 8.2 Server/Providers — 뒤끝 · Firebase 구현

#### BackendServer · BackendSaveDao · BackendMetrics
[Server/Providers/BackendServer.cs](../Scripts/Server/Providers/BackendServer.cs) · [Server/Providers/BackendSaveDao.cs](../Scripts/Server/Providers/BackendSaveDao.cs) · [Server/Providers/BackendMetrics.cs](../Scripts/Server/Providers/BackendMetrics.cs)

- **역할**: 뒤끝 Base 구현 (메인). 서버 = 초기화 · 게스트 로그인 · 서버 시각, DAO = 게임 정보 테이블 `Save`(개인 테이블) 행 하나, 지표 = GameLog(로그 타입 = 이벤트 이름).
- **동작**: 키는 SDK `TheBackendSettings`(Resources). 쓸 때는 지난번과 달라진 컬럼만. 정기 저장 Update는 비동기, 백그라운드 · 종료 저장과 Load · Insert · Delete는 동기.
- **주의**: `Save` 테이블은 뒤끝 콘솔에서 만들어야 한다. 동기 호출 동안 잠깐 멈춘다 (프로토타입).

#### FirebaseServer · FirebaseSaveDao · FirebaseMetrics
[Server/Providers/FirebaseServer.cs](../Scripts/Server/Providers/FirebaseServer.cs) · [Server/Providers/FirebaseSaveDao.cs](../Scripts/Server/Providers/FirebaseSaveDao.cs) · [Server/Providers/FirebaseMetrics.cs](../Scripts/Server/Providers/FirebaseMetrics.cs)

- **역할**: Firebase 구현 (서브). Auth 익명 로그인 + 서버 시각, 세이브 = Firestore 문서 `users/{uid}`(뒤끝과 같은 컬럼 + `serverTime`), 지표 = Analytics.
- **동작**: 쓸 때는 달라진 필드만 merge. 옛 문서(`data` 한 칸)도 읽는다. 서버에만 저장하는 정책이라 Firestore 로컬 캐시를 끄고 읽기는 `Source.Server`.
- **주의**: SDK tgz와 Scripting Define `APC_FIREBASE`가 있어야 컴파일된다. Analytics는 Android · iOS에서만 실제로 보낸다.

### 8.3 Ads — 보상형 광고 (asmref)

#### AdService · IAdProvider · AdMobProvider · MockAdProvider
[Ads/AdService.cs](../Scripts/Ads/AdService.cs) · [Ads/IAdProvider.cs](../Scripts/Ads/IAdProvider.cs) · [Ads/AdMobProvider.cs](../Scripts/Ads/AdMobProvider.cs) · [Ads/MockAdProvider.cs](../Scripts/Ads/MockAdProvider.cs)

- **역할**: 보상형 광고. `AdService` = `IAds` 구현(DontDestroyOnLoad), `IAdProvider` = SDK 추상화, `AdMobProvider` = Google Mobile Ads, `MockAdProvider` = 에디터 · 테스트용 가상 광고(최상단 Canvas, 1.5초 뒤 보상 / 취소).
- **동작**: 루트가 `AdService.Create(metrics)`로 만든다. 기본 `MockAdProvider`, `SetProvider`로 실제 SDK. AdMob 콜백은 메인 스레드로 넘긴다.
- **연결**: `IAds`로 등록 → `OfflineRewardPopup`(광고 2배). 지표 `IMetrics`.
- **주의**: 루트 서비스라 씬 것을 받지 않고 이벤트를 낸다.

---

## 9. APC.UI — 화면

HUD · 팝업 · 배치 화면. Game을 알고, Game은 UI를 모른다 — UI가 Game 포트를 구현하거나 Game 상태를 구독한다.

### 9.1 UI — HUD · 팝업

#### UiBootstrap
[UI/UiBootstrap.cs](../Scripts/UI/UiBootstrap.cs)

- **역할**: HUD 초기화. `HUD Canvas`에 붙는다. 씬에는 HUD 자식 UI를 모두 **꺼진 채** 저장하고(Build Site), 실행하면 이것이 차례대로 켜서 각 UI의 `Awake`가 초기 상태를 잡게 한다. 켜 둔 채 저장된 팝업 딤이 클릭을 가로채는 일을 막는다.
- **동작**: `[DefaultExecutionOrder(-900)]`. `Awake`에서 자식을 모두 끈 뒤 순서대로 다시 켠다. 팝업은 다른 스크립트의 `Start` 전에 켜진다.
- **주의**: 팝업은 루트가 켜진 뒤 `Awake`에서 자기 `body`를 숨긴다 (4.9 팝업 규칙 그대로).

#### ScreenLayout
[UI/ScreenLayout.cs](../Scripts/UI/ScreenLayout.cs)

- **역할**: 화면 방향 플래그 (static). 세로 = `Screen.height > Screen.width`. 가로 · 세로 판정은 여기 한 곳 — 씬은 `Game` 하나로 양쪽을 쓴다 (GDD 1.2).
- **동작**: `BeforeSceneLoad`에 숨은 오브젝트 `ScreenLayout`(DontDestroyOnLoad, 실행 순서 −1000)을 만들어 매 프레임 가장 먼저 화면 크기를 본다. `IsPortrait`(R3 `ReadOnlyReactiveProperty<bool>`)는 방향이 바뀔 때만 알리고, `Portrait`는 지금 값. Domain Reload를 꺼도 Play마다 새로 만든다.
- **연결**: `OrientationCanvasScaler` · `OrientationRect`가 구독, `ContractPopup`(`LateUpdate`) · `TutorialGuide`(`Update`)는 `Portrait`를 읽어 자기 배치와 다르면 다시 잡는다.
- **주의**: −1000 순서라 구독한 스케일러가 CanvasScaler(0)보다 먼저 기준 해상도를 바꾼다. 캔버스 크기를 읽어 배치하는 UI는 `LateUpdate`에서 (같은 프레임에 CanvasScaler가 크기를 다시 잡은 뒤). 에디터 확인 = Game 뷰를 **Simulator**로 바꾸고 Rotate, 또는 Game 뷰 해상도를 세로로.

#### OrientationCanvasScaler
[UI/OrientationCanvasScaler.cs](../Scripts/UI/OrientationCanvasScaler.cs)

- **역할**: 같은 오브젝트 CanvasScaler의 기준 해상도 · Match를 화면 방향과 비율에 따라 바꾼다. `HUD Canvas`: 가로 1920×1080 / 세로 1080×2340. 기본 `dynamicMatch = true`로 `ComputeMatch(w, h, ref)`를 써서 화면비가 기준보다 좁으면 `0`(너비), 넓거나 같으면 `1`(높이)로 맞춰 어느 기기에서도 기준 해상도 영역이 잘리지 않게 한다.
- **동작**: Play 중 = `ScreenLayout.IsPortrait` 구독 + `Update`에서 `Screen.width/height` 변화 감지. 에디터(Play 아님, `[ExecuteAlways]` + `EditorApplication.update`) = Game 뷰 해상도 크기(`Handles.GetMainGameViewSize`)를 따라감 → Game 뷰를 `mobile (1080x2340)`나 `720x1600` 등 임의 비율로 두면 실제 배율로 보며 고친다. 값이 같으면 다시 넣지 않는다.
- **주의**: 씬의 CanvasScaler 값은 이 컴포넌트가 덮어쓰므로 의미 없음(에디터에서 Game 뷰 방향에 따라 바뀐 채 저장될 수 있음). Play 중 인스펙터 값을 바꾸면 바로 반영. `TutorialGuide` 배너 스케일러도 `ComputeMatch`를 공유한다.

#### OrientationRect
[UI/OrientationRect.cs](../Scripts/UI/OrientationRect.cs)

- **역할**: UI 하나의 세로 배치. 씬 RectTransform 값 = 가로(`Awake`에 저장), 인스펙터 = 세로 앵커 · 피벗 · 위치 · 크기 · TMP 최소 글씨(0 = 그대로). 방향이 바뀌면 바꿔 끼운다. 지금 = `BeltPlacer/UI/Hint`(세로 좌우 늘림 −80 · 최소 24).
- **동작**: ⋮ 메뉴 `지금 RectTransform → 세로 값` — 세로 화면에서 맞춘 값을 복사(씬 값은 가로로 되돌려 둘 것).
- **주의**: 처음 켜질 때(`Awake`) 가로 값을 저장하므로 실행 중 코드가 같은 RectTransform을 옮기면 겹친다. `ContractPopup` body 안에는 붙이지 않는다(팝업이 자기 배치를 저장 · 복원).

#### LevelView
[UI/LevelView.cs](../Scripts/UI/LevelView.cs)

- **역할**: HUD 좌상단 `Lv.N`(줄바꿈 없이 자동 크기) + 경험치 아이콘(`Art/Temp/Star`, Build Site, **XP가 오를 때마다 통통 튐** `xpIconPunch`) + 경험치 바 + **누적** `TotalXp/NextLevelXp` (Lv.1 `0/30` → Lv.2 `30/80`). 바는 이번 레벨 안에서 찬 비율로 부드럽게 차고, 레벨이 오르면 패널이 튄다. **M46-1**: 글자 = `₩누적/₩다음 장 조건`, 바 = (누적 − 이번 장 조건) / 두 조건 차, 최대 레벨이면 `MAX` · 바 가득. 새 물류센터는 레벨 대신 `센터 Lv.N` · `땅 N × N칸`(N1-1).

#### StaffPage · StaffHireCard · StaffRow
[UI/StaffPage.cs](../Scripts/UI/StaffPage.cs) · [UI/StaffHireCard.cs](../Scripts/UI/StaffHireCard.cs) · [UI/StaffRow.cs](../Scripts/UI/StaffRow.cs)

- **역할**: `NewGame` 인사 책상의 알바 페이지 — 고르기 · 고용 · 관리 · 능력치 · 해고 확인 (UI 문서 37 · 38 · 39 · 42, GDD 13.1).
- **동작**: 창 네 개 중 하나만 켠다(`Show`). 고용 = `StaffService.TryHire`, 새로고침 = `TryPost`, 해고 = `Fire`. 후보 · 알바 · 돈이 바뀌면 열린 창만 다시 그린다. 얼굴은 `StaffPortrait`로 모델마다 한 번만 찍어 같이 쓴다.
- **연결**: 씬 `HudTop/Staff`(꺼진 채) — `Desk` · `Hire` · `Manage` · `Stats` · `Confirm`, 알바 줄은 `RowTemplate` 복제. `BossRoomView.staffPage`가 연다. [인원수 조절] = `IDeskScreen.Open(Desk.Hr)` → `HeadcountPanel`(씬 `ContractPopup/BodyPortrait/…/HeadcountPage`, `ContractPopupView.headcountPage`).
- **주의**: 성 맵은 스트레스가 쌓이지 않아 관리 창 게이지가 늘 0이다. 대포로 다시 출근하면 알바 모습이 바뀌어 얼굴도 바뀐다.

#### CapsuleFillBar
[UI/CapsuleFillBar.cs](../Scripts/UI/CapsuleFillBar.cs)

- **역할**: 부모 Filled Image의 `fillAmount`를 폭으로 바꿔 그리는 캡슐 막대. Filled는 스프라이트를 늘린 뒤 잘라 끝 반원이 찌그러지므로, 부모는 투명하게 두고 이 Sliced 캡슐의 폭을 바꾼다. 0보다 크면 폭 ≥ 높이.
- **연결**: `LevelHud/XpBack/XpFill/Bar`. `XpFill`(투명, `LevelView`가 `fillAmount`를 트윈) → `source`, 자기 Image → `bar`. 스프라이트 `Resources/HUD_Capsule`(64×32, Sliced 좌우 16) — `XpBack` · `Bar` 모두 PPU 배율 = 32 ÷ 막대 높이(22 → 1.4545)라 끝이 높이를 지름으로 하는 반원.
- **연결 (2)**: 플레이어 머리 위 게이지 `Player/…/HeadGauge/Fill/Bar` — `Fill`(투명, `HeadGaugeBar`가 `fillAmount`)이 `source`. `Back` 지름 18(PPU 배율 32 ÷ 18), `Bar` 지름 = 여백 뺀 높이 12(32 ÷ 12). Game 씬만.
- **주의**: 막대 높이를 바꾸면 PPU 배율도 32 ÷ 새 높이로 맞춘다.

#### PartShiftBanner
[UI/PartShiftBanner.cs](../Scripts/UI/PartShiftBanner.cs)

- **역할**: 파트 교대 배너 — 파트 전환(`PartService.OnShift`) 시 게임을 멈추지 않고(CanvasGroup `blocksRaycasts = false`) 화면 상단에 회전 다이얼 패널을 잠깐 띄웠다 사라진다. HUD Canvas `PartShiftBanner`(항상 활성) 아래 `Banner`(평소 비활성). 레벨업 배너가 떠 있으면 끝난 뒤 뜸(`waiting`), 떠 있거나 기다리는 동안 `Busy` = true → 레벨업 배너가 그 뒤로 미룸. 사장실 화면(`BossRoomView.IsOpen`) 동안은 안 뜨고, 떠 있을 때 들어가면 바로 끈다.
- **PartDialHud** (오른쪽 위 시계 패널): 새 물류센터는 날짜 · 시간대 그림 · 흐르는 시각(`partLabel`은 씬에서 비움). 그림 뒤 판 = `iconPlate` · `plateColors`(비우면 없음). `startMonth` · `startDay`를 넣으면 `n일차` 대신 날짜(1일차부터 하루씩), `panelBg`를 비우면 파트 색을 안 칠한다 (`NewGame`). 튜토리얼 동안(`PartService.TutorialPhase`)은 파트 0(트럭 뒷문 전)이어도 오전 색 · '튜토리얼' · '하차'로 띄워 둔다 — 시간은 안 셈. 파트 0의 튜토리얼 여부는 파트 변경 없이 바뀔 수 있어 `Update`에서 확인.

#### LevelUpBanner
[UI/LevelUpBanner.cs](../Scripts/UI/LevelUpBanner.cs)

- **역할**: 레벨업 연출 v2 (GDD 9.1) — 자물쇠 해금 배너. `LEVEL UP! Lv.N` + 해금 내용 칩(`LevelTable.GetUnlockNote`를 `·` · 줄 바꿈으로 나눔, `이름: 내용`은 이름을 라벨 칩으로) + 그 레벨 합류 `새 트럭: 색`(`CompanyDefinition.UnlockLevel`). 해금 순간 플레이어 위 색종이(`LevelUpConfetti`)도 터진다.
- **동작**: 레벨마다 DOTween Sequence 하나 — 팝인 0 → 열쇠 올라와 꽂힘 0.2 · 0.65 → 자물쇠 흔들림 0.8(축 `Lock`) → 열쇠 90° 돌림 1.13(`LevelUpKeyGraphic.Turn`) → 고리 뽑힘 1.28 → 뱃지 펀치 · 플래시 · 고리 2개 · 별(`LevelUpBurst.Time`) · 색종이 1.4 → 글자 1.46 → 칩 1.64부터 70ms 간격 → `holdDuration`(2초 `임시`) 뒤 위로 67px 떠오르며 사라짐. 칩 칸 8개는 미리 만들어 두고 켜고 끄기만, 줄 바꿈 배치 · 배너 높이도 코드가 맞춘다.
- **연결**: 구조는 `SiteBuilder.BuildLevelUpBanner`가 만든다(루트에 **하위 Canvas** — 연출 중 열쇠 · 별 메시 갱신이 HUD 전체를 다시 묶지 않게). `BeltPlacer`가 `Dismiss`.
- **주의**: 게임을 멈추지 않고 입력도 막지 않는다 (CanvasGroup `blocksRaycasts = false`). 여러 레벨이 한꺼번에 오르면 차례로 보여준다. 게임 시간 연출. 파트 교대 배너와 겹치면 파트 변경 먼저 → 레벨업 — `Update`에서 `PartShiftBanner.Busy`가 false일 때만 다음 레벨 시작(같은 프레임 순서 무관하게 한 프레임 기다림), 연출 중엔 `Showing` true → 그 사이 온 파트 교대는 끝난 뒤 뜸. 제목 두 줄 `LEVEL UP!` / `Lv.N`(`\n`, 폭 그대로) — `TitleBottom` 168 → 251, 씬 `Title` 높이 72 → 155 · y −132 → −173.5(위 끝 그대로). v1 구조로 저장된 씬(TycoonTest · ShaderTestScene)에서는 경고를 내고 꺼진다 → 그 씬도 쓰려면 Build Site(또는 해당 빌더)로 다시 만든다.

#### LevelUpKeyGraphic · LevelUpShackleGraphic · LevelUpBurst
[UI/LevelUpKeyGraphic.cs](../Scripts/UI/LevelUpKeyGraphic.cs) · [UI/LevelUpShackleGraphic.cs](../Scripts/UI/LevelUpShackleGraphic.cs) · [UI/LevelUpBurst.cs](../Scripts/UI/LevelUpBurst.cs)

- **역할**: 레벨업 배너 뱃지 그림. 좌표는 설계 단위(뱃지 지름 100, 아래로 +y) × `unit` 1.5px.

  - 열쇠: 뾰족한 끝 · 왼쪽으로 튀어나온 톱니 2개 · 둥근 손잡이(구멍). 톱니가 자물쇠 밖으로 보여 어색 → 몸통 50 → 32, 톱니 8~22(자물쇠 몸통 아래 가장자리 = 끝에서 24.3 안쪽), 손잡이 중심 62 → 44 — 꽂히면 톱니는 몸통 안, 연결부만 약 6(9px) 보인 채 돈다. `Turn` 0 → 1에 앞면 폭 cosθ, 옆면 폭 두께 × sinθ(몸통 5.5 · 손잡이 10) — 검은 테두리 → 회색 옆면(왼쪽 밝게) → 앞면 순. 피벗 = 열쇠 끝.

  - 고리: 왼쪽 다리 짧게(50), 오른쪽 다리 길게(72) → 13 뽑혀도 오른쪽은 몸통(46~75) 안. 검은 굵은 선 위 크림색 선.

  - 별: 별 20 + 동그라미 6을 **Graphic 하나 · 메시 하나**로. 값 배열은 처음 한 번 만들고 `Restart`에서 다시 섞기만, `Time` < 0이면 정점 0개(숨김). 오브젝트 생성 · SetActive 없음.

#### GuideArrow
[UI/GuideArrow.cs](../Scripts/UI/GuideArrow.cs)

- **역할**: 가이드 화살표 (플레이어만, GDD 5.4). 들고 있는 화물의 목적지를 가리킨다 — 트럭 화물 → 가장 가까운 빈자리 팔레트(`StorageZone`), 팔레트 화물 → 그 품목 선반, 선반 화물 → 그 품목이 필요한 정차 출고 트럭(`TruckLoadZone`), 쓰레기(Origin Trash) → 쓰레기통 앞 `TrashDropZone`. **손이 비면 숨김.**
- **동작**: 0.2초마다 목표를 다시 찾는다. 화면 안 = 목표 위 4m에서 아래를 가리키며 통통, 화면 밖 = 화면 가장자리에서 목표 쪽으로 돌아 길이가 늘었다 줄었다. 삼각형 스프라이트는 코드로 만든 임시.
- **고침**: 화면 밖 방향 = 카메라 공간 x · y(`InverseTransformPoint`). 옛 코드는 화면 좌표를 카메라 뒤(z < 0)에서 뒤집었는데(원근 전제) 카메라가 직교라 카메라 쪽 먼 목표(화면 아래 방향)에서 화살표가 정반대를 가리켰음.
- **튜토리얼**: 손이 비었으면 static `TutorialTarget`(TutorialGuide가 넣는 단계 대상)을 가리킨다. 성 맵은 그보다 먼저 `CastleWorks.Pointing`(놓인 · 든 부품이 가리킬 기계, R15).
- **연결**: HUD `GuideArrow/Arrow` (Build Site), Player의 `CarryStack`.

#### TutorialGuide
[UI/TutorialGuide.cs](../Scripts/UI/TutorialGuide.cs)

- **역할**: 튜토리얼 (GDD 12). 씬 `Site/Logistics`에 하나. 저장이 없어 새 게임마다 처음부터. + 열림 안내(`TutorialGuide.Unlock.cs` partial).
- **튜토리얼 파트**: 트럭 꺼내기 단계에서 `PartService.BeginTutorialPart`(시계 없는 1파트), 선반 단계 = 선반 위 상자 합계가 `PartService.TutorialBoxes`(5)가 되면 `ShiftTutorial`(2파트 + 교대 배너). 돈 줍기 다음 단계 `2파트(상차)가 끝났어요. 정산을 확인하세요`가 `EndPart` → 튜토리얼 정산 → [확인] 뒤 진짜 1파트면 끝.
- **동작**: 단계 14개(GDD 12 단계 표, M16-6 — 시작 발판 건물 · `In1` · `StoreA1` · `Out1`(`StartPadStep`) → 트럭에서 꺼내기 → 선반 → 상차 → 돈 줍기(현금 존이 비면 끝) → 사무실 발판 → 무료 하차 알바 → 한 명 더 고용(알바 2 또는 팝업 열었다 닫음) → 정산 → B보관 → Ret1)를 처음부터(빈 땅) 0.2초(실제 시간)마다 완료 조건으로 확인. 단계 대상이 생기고 게임이 `Playing`이고 단계 시작 뒤 `spotlightDelay`(1초, 해금 팝 연출이 멈춘 채 작게 남지 않게)가 지나면 한 번 강조: `GameManager.OpenPopup`(멈춤) → `CameraRig.Spotlight` → `holdTime` 1.8초 `임시` 또는 탭(`Pointer.press`) → `EndSpotlight` · `ClosePopup`. 그 뒤로 `GuideArrow.TutorialTarget` = 대상. 고용 단계에서는 `StaffService.OfferFreeCandidate(Unload, 속도 1 · 적재 3)`를 계속 확인해 넣는다.
- **연결**: 배너는 실행 중 만든 오버레이 캔버스(sortingOrder 49, 레이캐스트 안 막음). `ApplyBannerLayout(portrait)`가 화면 방향 플래그(`ScreenLayout.Portrait`)로 배치를 고른다 — 가로 1920×1080 높이 기준 · 가운데 너비 1100 · y -110, 세로 1080×2340 너비 기준 · 좌우 여백 20 늘림 · 중심이 화면 위에서 1/5(앵커 y 0.8) `임시`. `Update`에서 방향이 바뀌면 다시 적용(자동회전 대비) — 팝업(`GameState.Popup`)이 열리면 숨김, 강조 중에는 보임. 디버그 메뉴 `SkipStep` · `Stop`, static `Disabled`.
- **주의**: 대상 찾기는 `FindObjectsByType`(단계 시작 뒤 대상이 생길 때까지 0.2초마다).

#### CashView
[UI/CashView.cs](../Scripts/UI/CashView.cs)

- **역할**: HUD 왼쪽 위(레벨 패널 오른쪽) 돈 — 아이콘 `Icon` = `Art/Temp/money`(돈 다발) + **지갑 한 칸**(`Wallet.Cash`, 크게) + 패널 바로 오른쪽 작은 저금통 아이콘 `PiggyIcon` · `+N`(`Wallet.Piggy`, 달러가 날아가는 곳). 각 숫자가 굴러가듯 바뀌고(`DOVirtual.Float`) 오를 때 튄다. 정산 때 저금통이 줄고 보유 재화가 오르는 모습이 그대로 보인다.

#### PartClockView
[UI/PartClockView.cs](../Scripts/UI/PartClockView.cs)

- **역할**: HUD 파트 시계(레벨 패널 아래) `2파트 상차 · 02:47` (1 = 하차, 2 = 상차). 계약 전(파트 0)엔 숨고, 10초 남으면 빨갛게. 튜토리얼 파트 중엔 시간 대신 `튜토리얼`.

#### SettlementButton
[UI/SettlementButton.cs](../Scripts/UI/SettlementButton.cs)

- **역할**: 사장실 화면 동안 지나간 정산을 다시 보는 버튼 (GDD 13.1). 씬 `HudTop/SettlementButton`(꺼진 채, `BossRoom`보다 앞 순서라 사장실에 가려진다).
- **동작**: `SettlementPopup.OnReady`가 사장실이 열려 있으면(`BossRoomView.IsOpen`) `PartService.Confirm`을 바로 부르고 `Show(result)`. 5초는 사장실을 닫고 빠른 영수증까지 자른 때부터 세고, 크기 = 1 + 0.3 × sin. 누르면 `SettlementPopup.Review` — 보기만 하고 정산은 다시 안 한다. 여러 번 지나갔으면 마지막 것만.

#### QuickReceipt
[UI/QuickReceipt.cs](../Scripts/UI/QuickReceipt.cs)

- **역할**: 사장실에서 쓴 내역을 나올 때 한 장으로 보여 주는 빠른 영수증 (GDD 11.4). 씬 `HudTop/QuickReceipt`(항상 켜 둠, `Body`만 켜고 끔, 사장실 페이지들보다 뒤 순서라 위에 그려짐).
- **동작**: `Wallet.Spent`를 받아 `BossRoomView.IsOpen`이고 일급이 아니면 `bought`에 모은다(같은 종류 · 이름은 한 줄). `BossRoomView.Left`(배치 화면으로 바뀔 때는 안 부름) 뒤 `GameState.Playing`이면 `LateUpdate`에서 `Print` — 기찻길 그리기 · 정산이 떠 있으면 끝난 뒤. 종이 길이는 줄 수(`rows` 6개)에 맞춘다. 올라오기 0.2초 → 뽑기 0.42초 → 기다리기 `waitSeconds` → `Cut`(손잡이가 좌우 번갈아 0.165초) → 날아감. 뽑는 중 누르면 끝으로 건너뛴다. 자르기 시작하면 `Dim`의 터치를 꺼서 바로 움직일 수 있다. `IsBusy`인 동안 `SettlementButton`은 5초를 세지 않는다.
- **연결**: 종이 = `ReceiptPaperGraphic` + `ReceiptCurl`. `icons`는 `SpendKind` 순서.
- **주의**: `Gap` · `Streak`은 피벗을 좌우로 바꾸므로 가로 stretch 앵커여야 자리가 안 밀린다.

#### SettlementPopup
[UI/SettlementPopup.cs](../Scripts/UI/SettlementPopup.cs)

- **새 물류센터 모양** (2026-12-29): `NewGame`은 그림이 `Art/Temp/HUD/Toy_*`(주황 계산대)이고 `keys`(줄마다 눌리는 단추) · `flag`(`OK!`) · `otherValue`(그 밖의 지출) · `calendar`(날짜)를 쓴다. 공과금 카드는 꺼 두고 연결을 비웠다. `lip` = 구멍 그림 `Slot`. 아래 그림 설명은 옛 씬 기준.
- **올라오기** (2026-12-29): 줄마다 종이가 그 줄 아래(`BottomOf`)까지 `feedDuration`(0.34초, OutQuint) 동안 올라와 멈추고, `rowInterval`(0.58초)마다 다음 줄로 간다. 글씨는 처음부터 찍혀 있고, 멈추는 순간 값이 튀고 단추가 눌리고 도장이 찍힌다. 나오는 중에 누르면 `SkipPrinting`이 연출을 끄고 남은 길이를 `hurrySeconds`(전체 기준 0.4초) 속도로 뽑는다.
- **`OK!` 표지판**: `Body/Printer/Flag`. 출력기 자식이지만 자기 `Canvas`(Override Sorting, order 1)로 영수증 앞에 그린다. 다 나오면 오른쪽에 누워 있던 것이(-95도) 반시계로 돌아 선다(0.42초 OutBack, 아래 끝이 축). 자리 = `Flag`의 Pos X · Y(아래 끝 기준), 기둥 = `Stem`, 판 = `Head`.
- **역할**: 일일 정산 = 영수증 출력기 (2파트 끝, 게임 멈춤, UI 샘플 `BillScene` 방식). 스프라이트 = `Resources/Receipt`(배출구 `_1`(9-slice 왼 110 · 오른 40, 몸체와 같은 열) · 몸체 `_2`(9-slice 왼 110, 아래 60, 오른 40, 위 130 — 늘려도 그려진 LED 구간, 모서리는 그대로) · LED `_4` · 도장 `_6` · 아이콘 `_7` `_8` `_9` `_10` `_13`) + LED 번짐 `Resources/LedGlow`(원형 흰 그라디언트 128px, `_5`는 사각으로 번져 안 씀). 출력기 = 배출구 · 몸체(덮개 `_0`은 사용자가 뺌, 위치 · 크기는 사용자가 씬에서 조정), 영수증 마스크 아래 끝 = 배출구 틈. [확인]은 출력기 자식 맨 뒤(맨 위에 그려짐).
- **말림** (UI 샘플과 같음): 종이 = `ReceiptPaperGraphic`(톱니 · 도트 질감 메시, 루트 = 말린 부분 `Part.Curl`, 첫 자식 `PaperFlat` = 평평한 부분) + `ReceiptCurl`(위 90 구간, 반지름 28, 원근 588, `towardViewer` 끔 = 화면 안쪽으로 넘어감). 글씨 · 아이콘엔 `ReceiptCurlVertex`가 실행 때 붙는다. 각도 = `curlMaxDegrees`(190) × smoothstep(나온 길이 / `curlRampDistance` 560) + 줄마다 펄럭임(`feedFlutterDegrees` 18, 0.6초 감쇠 사인) + 뜯을 때 `tearCurlDegrees` 20. 위 84는 빈 여백(글씨가 접히지 않게).
- **동작**: `Open` → 배경 `dim` 검정 0.7 페이드 + 출력기(`printer`)가 아래에서 OutBack으로 올라옴 → 출력 중(떨림 루프 + LED 주황, 번짐 `ledGlow`(40px)가 1 → 2.2배로 퍼지며 0.85 → 0으로 사라짐 0.7초 반복 = UI 샘플 ping, 글자 `PRINTING`) → `rows`(머리 `APC 물류센터 공식 정산표` · `[일일 물류 정산서]` · `DAY N` → 상차 수익 · 알바 시급 · 출고(트럭 · 상자) · 반품 처리 → 순수익 `NET PROFIT`(도장 칸 포함) → 알바 안내 → 뜯기 안내, 익일 예보 없음) → 종이(`paper`, 위 끝 기준)가 줄마다 올라와 멈춤, 값 1 → 1.3 → 1 튐 → 순수익 줄이면 `정산 완료` 쾅(2.4 → 0.92 → 1.06 → 1). 끝나면 LED 초록 + 번짐 1.6배 · 알파 0.35 고정 · `DONE` · [확인] 튀어나옴. 마지막 줄 뒤 `stubMargin`(40)만큼 더 밀어낸 뒤 `FinishPrinting`에서 `ReceiptTear.ShowPerforation(SlotY)`로 절취선 표시. [확인] → `ReceiptTear.CreateSequence`(절취선 뜯기, 단계마다 `ShakeScreen(stepShake 5)`, 끊길 때 `snapShake` 16 + 출력기 아래로 툭) → 출력기 내려감 · 배경 밝아짐 → `ClosePopup` → `PartService.Confirm`. 알바 안내 줄(미지급 · 퇴사)은 내용이 있을 때만.
- **시간 보너스 줄**: 씬 영수증 `Paper/Bonus`(반품 처리 줄 복제, 아이콘 `Receipt_13`, 줄 간격 62 — 아래 줄 · 종이 높이 844 → 906), `rows` 6번째 · `bonusValue` = `+N`(그날 `SettlementResult.TimeBonus`, 0이어도 표시).
- **[확인] 버튼**: 열 때부터 보임. 출력 중 [확인] · 배경 탭 = `SkipPrinting`(빠르게 끝까지 뽑기, 넘어가지 않음). 출력이 끝나면 `shakeInterval`(1초)마다 `DOPunchRotation`(`shakeDegrees` 12) 반복 + 글자 `확인 (N)`, `autoConfirmSeconds`(5, `임시`, 비시간 `unscaledDeltaTime`) 뒤 자동 `Confirm`. 닫을 때 `ResetConfirmButton`으로 글자 · 회전 복원.
- **어디를 눌러도 [확인]**: `dim.onClick` · 종이 `ReceiptPaperGraphic.Clicked` · `IPointerClickHandler`(처리기 없는 출력기 이미지 · 글씨 클릭이 올라옴) 모두 `Confirm`. 출력 중이면 건너뛰기만.
- **주의**: 루트는 항상 켜 두고 `body`만 켜고 끈다 (계약 팝업과 같은 구조). `Awake`가 실행 때 바꾸는 것: `ReceiptTear`가 없으면 종이에 붙임, 마스크 `PaperViewport` 폭 600 → `viewportMinWidth` 1600(기운 종이가 옆으로 잘리지 않게), Dim을 사방 `shakePadding` 80 넓힘(화면 흔들림 때 가장자리가 안 보이게).
- **영수증 폭** (`FitPaperToSlot`, Awake): 배출구 `Lip` 스프라이트의 검은 틈(`slotSpriteRange` px 89 ~ 447)을 9-slice(왼 110 · 오른 40 고정)로 화면 폭에 옮겨, 영수증 폭 = 틈 폭 − 양쪽 `paperSlotGap` 14, 가운데 = 틈 가운데(배출구 가운데보다 약간 왼쪽). 영수증 안 줄은 좌우 stretch라 같이 늘어남. 가로 · 세로 공통.
- **세로 화면** (`ApplyLayout`, 열 때, 열린 채 회전하면 `LateUpdate`): 판정 = `ScreenLayout.Portrait`. 가로 = 씬 값. 세로 = 출력기 + 영수증 묶음(출력기 바닥 ~ 마스크 바닥 + 영수증 길이 + `stubMargin`)을 화면 폭 · 높이에 `portraitMargin` 40만 남기고 최대 배율(1080 폭에서 약 1.55배), 묶음 가운데 = 화면 가운데 − 높이 × `portraitDrop` 0.02. 출력기 · `PaperViewport` 둘 다 아래 가운데 기준이라 같은 배율 · 원점으로 옮기고 `printerHome`도 바꾼다. 출력기가 숨는 자리 = `PrinterHidden`(자기 높이만큼 아래, 예전 고정 −700 대신).

#### ReceiptTear
[UI/ReceiptTear.cs](../Scripts/UI/ReceiptTear.cs)

- **역할**: 정산 영수증 절취선 뜯기 (HTML 샘플을 위아래 뒤집어 적용). 종이 루트(`ReceiptCurl`과 같은 오브젝트).
- **동작**: 상태 `Hidden`(출력 중) → `Ready`(절취선 = 배출구 틈 + `stubHeight` 26, 0.15초 나타남) → `Anticipate`(0.12초, 왼쪽 아래 모서리 들림) → `Tear`(0.48초, `tearU` 8단계 계단형, 절취 지점을 축으로 몸통 전체가 시계 방향으로 0 → 12° 회전, 붙은 오른쪽은 절취선 위 `bendHeight` 140 구간에서 묶임) → `Fly`(0.42초, +10° 돌며 위로 1150 InCubic, 58%부터 투명, 주름 펴짐) + 남은 조각은 0.12초 뒤 0.26초 동안 배출구로 내려감. `Deform(p, stub)` = 말림 다음에 거치는 변형.
- **깨짐 방지**: 각도 상한 `남은 오른쪽 × sinθ ≤ maxBendDrop(0.5) × bendHeight`, 주름은 음영 위주(변위 1.5 이하), 뜯기 · 날아가기는 같은 함수. 가드 = 매 프레임 거친 격자(17×12)로 면적 비율(야코비안) 최솟값을 재서 `minJacobian` 0.3 미만이면 변형 세기를 이분 탐색으로 줄임(`guardAmount`, 인스펙터에서 보임). 기본값 최솟값 0.48.
- **연결**: `SettlementPopup`이 `ShowPerforation` · `CreateSequence(slotY, onStep, onSnap)` · `ResetTear`를 부름. `ReceiptCurl.LateUpdate`가 `ConsumeDirty`(가드 계산)를 부르고 값이 바뀌면 모든 그래픽을 다시 그림.
- **주의**: 씬에는 아직 안 붙어 있음 → 실행 때 `SettlementPopup.Awake`가 붙이므로 값 조정은 Play 중에만 남지 않는다 (에디터에서 `Paper`에 붙이면 저장됨).

#### ReceiptCurl · ReceiptCurlVertex · ReceiptPaperGraphic
[UI/ReceiptCurl.cs](../Scripts/UI/ReceiptCurl.cs) · [UI/ReceiptCurlVertex.cs](../Scripts/UI/ReceiptCurlVertex.cs) · [UI/ReceiptPaperGraphic.cs](../Scripts/UI/ReceiptPaperGraphic.cs)

- **역할**: 일일 정산 영수증 윗부분 말림 (UI 샘플 `SettlementReceipt`에서 그대로 가져옴, 네임스페이스만 `APC.UI`). `ReceiptCurl` = 종이 루트에 붙는 변형기(굽힘선 위 `curlLength` 구간을 반지름 `curlRadius`로 꺾고 남은 길이는 날개로 뻗음, 원근 · 광원 음영). `ReceiptCurlVertex` = 자식 Graphic(Image는 `ModifyMesh`, TMP는 `TEXT_CHANGED` 뒤 정점)을 같은 함수로 휨, 면이 기울면 글씨가 흐려짐. `ReceiptPaperGraphic` = 톱니 절단면 · 도트 질감 종이를 가로 띠로 잘게 나눈 메시로 그림(뒷면 색 따로).
- **연결**: `SettlementPopup.Update`가 `ReceiptCurl.degrees`를 정한다. `ReceiptCurl.Awake`가 자식 Graphic에 `ReceiptCurlVertex`를 붙인다 (실행 중 자식을 더하면 `RegisterChildren`).
- **절취선**: `ReceiptTear`가 있으면 정점은 말림 → 뜯기 순서로 변형. `ReceiptPaperGraphic`의 `PaperFlat`은 절취선이 보이면 `EmitTornFlat` = 몸통 · 남는 조각 2벌 격자(절취선 줄 정점 중복, 가로 `perforationPitch` 12 간격, 절취선 위 `bendHeight` 구간은 세로 10 간격) + 양옆 V 노치 + 점선(안 뜯긴 곳) + 톱니 단면 · 테두리(뜯긴 곳).
- **주의**: 뒤로 넘어가는 말림이라 그리는 순서 = 루트(말린 부분) → 첫 자식 `PaperFlat`(평평한 부분) → 글씨. 말리는 구간에 글씨를 두지 않는다 (위 84 여백).

#### ObjectBuyPage · ObjectBuyCard · ObjectInfoPopup · BuyTrain
[UI/BuyTrain.cs](../Scripts/UI/BuyTrain.cs) · [UI/ObjectBuyPage.cs](../Scripts/UI/ObjectBuyPage.cs) · [UI/ObjectBuyCard.cs](../Scripts/UI/ObjectBuyCard.cs) · [UI/ObjectInfoPopup.cs](../Scripts/UI/ObjectInfoPopup.cs)

- **역할**: `NewGame` 주문 전화기의 오브젝트 구매 페이지와 설명 팝업 (UI 문서 33 · 34, GDD 13.1).
- **동작**: 카탈로그(필수 제외)와 트럭 2종을 `ShopItem`으로 묶어 탭 3개로 나눈다 — 벽에 붙는 것(`mount`) · 역 = 주요 건물, 꾸미기(`kind`) = 꾸미기, 나머지 + 트럭 = 하위 건물. 카드 → `ObjectInfoPopup.Open(item)`. 합계 = `ObjectInventory.PriceOf(definition, ahead)` · `PlayerUpgrades.LoadTruckCostAt` · `UnloadTruckCostAt`를 수량만큼 더함. 돈 · 레벨 · 보관함 · 트럭이 바뀌면 다시 그린다.
- **연결**: 씬 `HudTop/ObjectShop`(꺼진 채) · `HudTop/ObjectInfo`(꺼진 채, 건물 원형 메뉴 `BuildingMenu`와 같이 씀), 카드는 `Stage/CardTemplate`을 처음 열 때 칸마다 모두 복제. `BossRoomView.shop`이 연다. 하는 일 문구 = 카탈로그 `description`, 트럭 이름 · 문구 · 그림 = `ObjectBuyPage` 인스펙터.
- **기차** (`BuyTrain`, 2026-12-29): `Stage`(1080 × 1920, 화면 아래에 붙음) → `Rail` · `Train`(`Loco` + `Car_*` 3개) · `Top`(돈 · 닫기 · 칸 버튼). `Train`을 옮기면 `OnUpdate`에서 간 만큼 바퀴를 굴리고 몸통을 흔든다. 멈추는 자리 = 칸의 pivot(기둥 사이 가운데). 시간 · 흔들림은 인스펙터(`enterSeconds` 1.4 · `moveSeconds` 0.6 · `leaveSeconds` 0.5 · `shake` 0.2). 그림은 `Art/UI/Train`(임시 — 같은 이름 · 크기로 바꾸면 된다). 열린 동안 `BossRoomView.ShowButtons(false)`.
- **주의**: 낮은 화면(가로)에서는 기차 판을 줄여 다 보이고 옆 칸도 보인다. 상하차장 · 트럭 아이콘은 `Art/Icons/Objects`에 구운 임시 그림이고 상차장 5개는 색만 칠했다. 다른 시험 씬은 아직 클립보드의 `ObjectShopPanel`을 쓴다.

#### ObjectShopPanel
[UI/ObjectShopPanel.cs](../Scripts/UI/ObjectShopPanel.cs)
- **역할**: 주문 전화기 `물류 · 쉼 · 꾸미기` 탭 = 오브젝트 구매 페이지 (GDD 4.3). 하위 탭 [기능] [꾸미기](`functionTab` · `decorTab`, 고른 쪽 `tabOn` 색) + 스크롤 카드 격자. 필수 오브젝트는 안 보임, 열리는 레벨 · 가격 순.
- **동작**: 카드 = `cardTemplate` 복제 — `Frame`(`ui_rounded_frame`, 상점은 늘 흰색 · 강화 색은 보관함 카드 M31-5) · `Icon`(`ObjectDefinition.icon`, 잠기면 `lockedTint`) · `Name` · `Info`(n×m칸 · 놓을 구역) · `Owned`(`가진 개수 n/최대` 또는 `Lv.N에 열림`) · `Buy`(`₩가격` / `잠김` / `최대`, `ObjectInventory.CanBuy`가 None일 때만 눌림). 사면 `ObjectInventory.Buy` → 카드 튐. 돈 · 레벨 · 보관함이 바뀌면 다시 그림.
- **새 물류센터(N1-5)**: 탭은 `주요 건물 · 하위 건물 · 꾸미기`(같은 `Category`를 씀), 묶음 · 잠긴 까닭은 `CenterShop`, 사기는 `CenterDialogs` 확인창 → 완료창. 필터 칩은 옆으로 민다.
- **연결**: 씬 `ObjectPage`(가로 `Body` · 세로 `BodyPortrait`, MCP로 만듦): 하위 탭 = 설비 줄 `Buy` 버튼 복제, `Scroll`(ScrollRect 세로) / `Viewport`(RectMask2D) / `Content`(GridLayoutGroup 칸 가로 250×340 · 세로 275×360, ContentSizeFitter) / `CardTemplate`(바탕 `ui_rounded_square` 크림). 탭 `ObjectTab` = `BeltTab` 복제.
- **주의**: 아이콘은 `ObjectIconBaker`가 카드 크림색 바탕으로 굽는다 — 카드 색을 바꾸면 다시 굽기.

#### PlacementLabels
[UI/PlacementLabels.cs](../Scripts/UI/PlacementLabels.cs)

- **역할**: 오브젝트 배치 화면 동안 시설 용량 글자(`Shelf` · `SharedStorage`의 `CountLabel`)를 숨김. 벨트 화면 이름 표시는 `conveyorBelt` 브랜치.
- **연결**: `ObjectPlacer.Begin/End`가 `Enter` · `Exit`. 씬 서비스(옛 정적 클래스 + Find) — `Registry<Shelf>` · `Registry<SharedStorage>`를 받아 훑는다.
- **주의**: 숨김은 GameObject 끄기라 줌아웃 숨김(TMP `enabled`)과 겹치지 않는다. 배치 중 새로 생긴 시설 글자는 안 숨겨진다.

#### FacilityPanel
[UI/FacilityPanel.cs](../Scripts/UI/FacilityPanel.cs)

- **역할**: 센터 모형 탁자 `설비` 탭 = **선반별 강화** (GDD 7.4 · 19b, **M31-7 선반 카드 격자** — 옛 M31-2 줄 목록 · M16-3 모듈 단위). 놓인 선반마다 카드 한 장, 위 색 필터 [전체 · 빨강 · 초록 · 파랑 · 노랑](`filterButtons` ↔ `filterIds` 오브젝트 id). 레벨 제한 · XP 없음, 지갑 돈만.
- **동작**: 탭이 켜질 때 · 필터를 바꿀 때 `cardTemplate`(구매 페이지 카드 복제: Frame · Icon · Name · Info · Owned · Buy)을 다시 만든다. Name = `보관 구역 N · 색 M번`(N = SiteGrid 배치 순서 중 선반이 있는 모듈, M = 그 모듈 안 같은 색 순서), Info = `상자 6 → 8` / `상자 12개 (최대)`, Owned = `N단계 · 상자 지금/용량`, Frame 색 = `stageColors`(흰 · 동 · 은 · 금 — ObjectPlacer 보관함 카드와 같게). 사면 `Wallet.TrySpend` → `Warehouse.RaiseShelfStage(shelf)` → 카드 튐. 비용 = `EconomyConfig.shelfStageCosts` **150 · 300 · 600**(4단계, 단계 수 = 길이 + 1). 선반이 없으면 `emptyLabel`.
- **연결**: 씬 `FacilityPage`(가로 · 세로) = `ObjectPage` 복제(하위 탭 → 색 필터 5개, `Empty` = 옛 페이지 `Label` 복제). 옛 `FacilityPage`(줄 템플릿)는 지움.
- **주의**: 씬 `ContractPopup`의 `FacilityPage`에 MCP로 붙였다 — Build Site 빌더에는 없다.

#### PlayerUpgradePage
[UI/PlayerUpgradePage.cs](../Scripts/UI/PlayerUpgradePage.cs)

- **역할**: `NewGame` 컴퓨터의 플레이어 업그레이드 페이지 · 업그레이드 창 (UI 문서 40 · 41, GDD 13.1).
- **동작**: 창 두 개(`Page` · `Ability`) 중 하나만 켠다(`Show`). 확인창(`DialogUI`) [네] → `PlayerUpgrades.TryBuy` → 알림창. 돈이 바뀌면 열린 창을 다시 그린다. 플레이어 그림은 `StaffPortrait`로 한 번 찍는다. 정확도는 `Abilities`에 종류가 없어(null) 늘 잠긴다.
- **연결**: 씬 `HudTop/PlayerUpgrade`(꺼진 채) — `Page` · `Ability` · `Confirm` · `Done`. `BossRoomView.upgradePage`가 연다. [설비 · 트럭] = `IDeskScreen.Open(Desk.Office)`.

#### UpgradePanel
[UI/UpgradePanel.cs](../Scripts/UI/UpgradePanel.cs)

- **역할**: A책상 `스탯` 탭 페이지 (GDD 5.1). 줄 2개 **적재량 · 이동 속도** (씬 줄 이름 `적재 도구` → `적재량`. M32-1의 한 줄 `FillPlayer`는 삭제). `truckPage`를 켜면 B책상 `트럭` 탭 — 첫 줄만 하차 트럭 단계(값 = 갈색 기준 상자 수), 둘째 줄 숨김 (씬 `TruckPage` = `UpgradePage` 복제): `지금 이름 값 → 다음 이름 값` + 버튼(`₩비용` / `Lv.N 해금` / `최대`). 돈 · 레벨이 바뀌거나 탭이 켜지면 다시 그린다.
- **동작**: 버튼 → `PlayerUpgrades.TryBuy`(보유 재화 · XP +3), 성공하면 값 글자가 튐. 열고 닫기 · 게임 멈춤은 `ContractPopup`.
- **주의**: Build Site가 `ContractPopup` 안에 만든다 (`BuildUpgradePage`). 옛 `UpgradePopup`(따로 뜨던 팝업) · `UpgradeDesk`(사무실 책상)는 M11-3에서 삭제 — 스크립트 GUID는 `UpgradePanel`이 이어받음.

#### TapHint
[UI/TapHint.cs](../Scripts/UI/TapHint.cs)

- **역할**: 튜토리얼 손짓 화살표(정적) — `CreateArrow` · `TapPoint`(콕콕 누르는 자리) · `Show(ref 화살표, 부모, 대상)`. `ObjectPlacer`(카드 → [확인] → [닫기]) · `ContractPopup`([배치] 탭)이 쓴다.

#### TutorialPointer
[UI/TutorialPointer.cs](../Scripts/UI/TutorialPointer.cs)

- **역할**: 튜토리얼 강조 링 · 화살표 (UI 대상 전용). **만들어만 둠 — 부르는 곳 없음**, 지금 튜토리얼은 옛 배너 · `TapHint`를 그대로 쓴다.
- **동작**: `Show(RectTransform)` = 링(대상 + 40) + 화살표(100 × 120, 대상 자리에 따라 위 · 옆 · 아래에서), `Show(null)` = 숨김. 대상이 화면 밖이면 링 없이 화면 가장자리에서 그쪽을 가리킨다.
- **연결**: 프리팹 `Prefabs/UI/TutorialUI`(정렬 49, 1080 × 1920 기준) — `Bubble`(600 × 170, x240 · y140) · `Ring` · `Arrow`가 꺼진 채. `NewGame` 씬 `Site/Logistics`에만 있다. 그림은 `Art/Temp/Tutorial`.

#### ContractPopup
[UI/ContractPopup.cs](../Scripts/UI/ContractPopup.cs)

- **역할**: 사무실 책상 팝업 — 두 책상이 같이 쓴다. **A책상 `고용 | 배치 | 스탯`**(스탯 = `upgradeTab` · `UpgradePanel`), **B책상 `설비 | 트럭 | 모듈`** (GDD 4.2). 열려 있는 동안 게임이 멈춘다. 고용 탭(`HirePanel`)은 고용해도 열린 채다.
- **모양** (UI 샘플 `ClipboardScene` 방식): `Panel` = 나무 판 + 위 가운데 `MetalClip`, 그 안 `PaperStack` = `PaperBack2` · `PaperBack1`(살짝 기움) · `TabsBehind` · `PaperFront`(페이지 6개 · `SheetTitle` · `SheetDesc` · 구분선) · `TabsFront`. 탭은 오른쪽 가장자리 인덱스 탭(왼쪽 12가 종이 밑, 탭마다 색 = 씬에 칠한 색). 둥근 모서리 = `UISprite` Sliced의 `pixelsPerUnitMultiplier`(판 0.15 · 종이 0.22 · 탭 0.5, 작을수록 둥긂). 스탯 · 트럭 페이지는 줄마다 테두리 칸 `RowNBox`. 씬에서 MCP로 만듦 (빌더 코드에 없음).
- **동작**: `Open(deskB)` → `modulePage.Begin`(지금 배치를 미니맵에) → 그 책상 탭 3개만 켜고 위에서부터 세 자리(`tabY` = 처음 고용 · 배치 · 스탯 자리, `Awake`에 저장)에 놓음 → 고용 / 설비 탭 → `GameManager.OpenPopup`. `SelectTab(Tab, instant)`이 페이지를 켜고 끄고 제목 · 설명을 바꾼다. 선택 탭은 `tabsFront`로 옮겨 앞으로 나오며 1.03배 · 밝게, 나머지는 `tabsBehind`에서 7 들어가 0.97배 · 어둡게(0.84). 탭을 바꾸면 새 페이지가 아래 16에서 떠오르며 페이드(`CanvasGroup`, 없으면 붙임), 앞 종이 셔플(들림 → 흔들림 → OutBack 착지) · 뒤 종이 흔들림, 제목 튐. 이미 선택된 탭을 누르면 탭만 튐. 셔플 동안(0.42초)은 앞 종이 안의 `RectMask2D`(명부 목록 · 모듈 도면)를 스텐실 `Mask`로 바꿔 끼우고 끝나면 되돌린다(`SwapToStencil`, 그래픽 없는 마스크는 보이지 않는 모양 Image를 붙임) — RectMask2D는 회전을 지원하지 않고, 끄기만 하면 스크롤 영역 바깥 내용이 잠깐 보였다 (가로, 세로 공통, 연달아 바꾸면 앞 마스크부터 되살림). 닫기(X) 버튼은 `Awake`에서 `closeButtonScale` 1.875배(1.5 → × 1.25, 배치 기억 전). 설비 · 트럭 페이지는 지금 '준비 중' 글자만 (씬에서 MCP로 만듦 — `FacilityTab`, `TruckTab` = `ModuleTab` 복제). 도장 · 안내 글자 묶음(`stampArea`)은 고용 탭에서만 보인다. `Close` → `modulePage.Apply`(모듈 재배치 적용) → 닫힘 연출이 끝나면 `ClosePopup`. 트윈은 `SetUpdate(true)`.
- **세로 화면** (코드 배치 → 씬 `BodyPortrait`, UI 시안 `office_clipboard_ui_mobile`): 판 · 종이 · 고용 카드 · 도장 받침 · 스탯/트럭/설비 줄 · 명부(카드 398×230, 2열)는 모두 `BodyPortrait` 씬 값 — 바꾸려면 `BodyPortrait`를 켜고 직접 고친 뒤 다시 끈다. 아직 코드([UI/ContractPopup.Portrait.cs](../Scripts/UI/ContractPopup.Portrait.cs)): 아래 가로 인덱스 탭(`PlaceTabs`: 가로 탭을 -90° 돌려 길이 `tabLength` 130, 보이는 탭 수로 종이 더미 폭을 나눠 채움(사이 `tabGap` 12), 세로에서만 Sliced(`Index` 스프라이트 테두리, `tabRound` 1.4), 윗변이 종이 밑으로 `portraitTabTuck` 28(안 고른 탭 +7), 글자 +90° 자동 크기 22~38 — 인스펙터 `세로 인덱스 탭`, Play 중 바꾸면 `OnValidate`로 바로 반영) · 모듈 탭(`LayoutModules` → `ModulePanel.Layout(portrait, …)`, 가로도 같은 함수). 세로에서는 탭을 바꿀 때 `stampArea`(받침 · 도장)도 앞 종이와 같이 셔플된다. 값은 모두 `임시`.
- **화면 한 벌 분리** (세로 UI 분리 1단계): 판 · 탭 · 페이지 · 종이 · 도장 참조 26개는 `Body`의 `ContractPopupView`로 옮겼다. ContractPopup은 `landscapeView`(`Body`) · `portraitView`(`BodyPortrait`, 2단계)를 들고 지금 화면 `view`를 거쳐 읽는다. `Awake`가 화면마다 `Wire`(닫기 · 탭 · 벨트 버튼 연결, 탭 색 · 가로 탭 자리는 `ContractPopupView.TabColors` · `TabY` · `TabX`에 기억, `ModulePanel.Build`, 닫기 버튼 배율). `portraitView`가 있으면 `SetLayout`은 코드 배치 대신 `view`만 바꾸고, `Open` · 열린 채 회전(`LateUpdate`)은 `ShowView(tab)` = 그 화면을 켜고 같은 책상 탭 · 같은 탭 페이지를 바로 보인다(이전 화면은 끔). 모듈 탭(`LayoutModules`)과 세로 탭 자리(`PlaceTabs`, 책상마다 탭 3 · 4개)는 아직 코드 — 둘 다 **화면을 켠 뒤** `Canvas.ForceUpdateCanvases` 하고 읽는다(꺼진 화면의 RectTransform 크기는 회전 전 값이라 탭이 1108로 넓어지고 모듈 도면이 삐져나갔음).
- **`BodyPortrait`** (2단계): `Body` 복제에 그때의 세로 배치 코드를 에디터에서 한 번 적용해 씬 값으로 굽기(`BakePortrait`, 캔버스 1080×2340 기준, 도장 받침 `StampTray`도 씬 오브젝트로). 명부 카드 템플릿 = 세로 카드(398×230, 2열). 씬에서는 꺼 둠.
- **화면 비율**: 판 `Panel` · `BoardShadow`는 가운데 고정 크기(가로 1500×900 · 세로 1032×1560, 그림자 +20 × +8 · y −14) — `OrientationCanvasScaler` 동적 Match가 기준 해상도(1920×1080 · 1080×2340)를 늘 화면 안에 넣으므로, 남는 곳은 판 바깥 여백이 되고 판 안 모양은 모든 비율에서 같다. **판에 비율 Anchor를 쓰지 않는다** — 넓은 화면에서 판만 늘어나 안쪽 고정 크기 칸과 어긋남(트럭 [구매]가 줄 상자 밖으로 나갔음).
- **가로 도장 받침** (씬 값): `Body/.../StampArea/StampTray` = 세로 받침 복제를 오른쪽 세로 칸으로 — 판 왼쪽 아래 기준 (1143, 88) 300×532(카드 아래선과 맞춤, [새로고침] 아래), 위에서부터 제목 `고용 승인 도장`(36, 가운데) · `Hint` `끌어서 카드에 찍기`(26) · 둥근 칸 `Slot` 240 위에 도장 200(중심 1293, 294). 가로에서는 탭을 바꿀 때 받침이 종이와 같이 흔들리지 않는다(`ShufflePaper`가 세로에서만 `stampArea`를 흔듦).
- **주의**: 루트 오브젝트는 항상 켜 두고 자식 `body`만 켜고 끈다. Build Site(`SiteBuilder.BuildContractPopup`)는 옛 필드 이름(`body` · `hireTab` 등)으로 ContractPopup에 참조를 넣으므로 지금 구조와 안 맞는다. Build Site가 UI를 통째로 다시 만든다 — 빌더 코드에는 설비 · 트럭 탭이 없어서 다시 만들면 빠진다 (shortcut: Build Site 금지 중이라 빌더는 안 고침).

#### ContractPopupView
[UI/ContractPopupView.cs](../Scripts/UI/ContractPopupView.cs)

- **역할**: 책상 팝업 화면 한 벌의 참조 묶음 (판 `Panel` · `CanvasGroup` · 닫기 · 탭 8개 · 페이지 8개(`ModulePanel` 포함, 8번째 = `objectTab` · `objectPage` M31-4) · 벨트 [설치] · `StampArea` · 종이 3장 · 탭 층 2개 · 제목 · 설명). 이 오브젝트 = 켜고 끄는 body. 로직은 없음.
- **연결**: `ContractPopup.landscapeView`(`Body`) · `portraitView`(`BodyPortrait`). 모양은 씬에서 각각 잡는다. 실행 중 값 `TabColors` · `TabY` · `TabX`는 ContractPopup이 채운다.

#### StampCard (추상)
[UI/StampCard.cs](../Scripts/UI/StampCard.cs)

- **역할**: 도장을 찍을 수 있는 카드의 바탕 (`HireCard`, `ContractCard`는 삭제). 회색 필터 + 붉은 도장 자국(25° 기울임) + 사유 글자.
- **동작**: 하위 클래스가 `TryStamp`(찍혔으면 true)를 구현한다. `SetStamped(bool)`(연출 없이), `PlayStamped`(자국이 크게 나타났다 쾅 내려앉고 필터가 서서히), `Flash(사유)`(좌우 흔들림 + 사유). 연출 값은 `StampConfig`, 모두 `SetUpdate(true)`.
- **주의**: 사유 글자 · 필터 · 자국은 Build Site(`StampOverlay`)가 **꺼진 채** 만든다. `Awake`에서 끄면 부모 `OnEnable`의 `Bind` 뒤에 다시 꺼지므로 그렇게 하지 않는다. 카드 바탕 Image의 `raycastTarget`은 켜 둔다 (도장이 놓일 곳).

#### HirePanel
[UI/HirePanel.cs](../Scripts/UI/HirePanel.cs)

- **역할**: 인사 책상 창의 `공고` 탭 (GDD 10.1). 위 왼쪽 `알바 n/최대 · 보유 재화`, 위 오른쪽 `다음 교체 mm:ss`(= `StaffService.CandidateRefreshRemaining`, 팝업 중에도 흐름, 1파트 전엔 안내 글자) + [새로고침](무료), 후보 카드 3장, 도장은 팝업에 하나(`Stamp`, 계약 탭과 같이 씀).
- **동작**: `StaffService.OnCandidatesChanged` · `Wallet.Cash`를 구독해 카드를 다시 그린다. `TryHire(card)`(`HireCard.TryStamp`가 부름) → `StaffService.TryHire` → 성공이면 `card.ShowHired` 후 true, 실패면 `card.ShowBlocked(block)` 후 false.
- **연결**: `HireCard` × 3, `StaffService`, `PartService`.

#### HireCard
[UI/HireCard.cs](../Scripts/UI/HireCard.cs)

- **역할**: 후보 이력서 1줄 (`StampCard`, 모양 = UI 샘플 `ClipboardScene` 이력서): 왼쪽 범용 색 둥근 `avatar` + `알`(`avatarLabel`) · 제목 `후보 N`(추천/초기 직무 제거) · 상태(`statusLabel`), 가운데 이동 속도(`이동 속도 n/10`, `speedBar`) · 정확도(`정확도 n%`, `accuracyBar` 0~100% 비율, 추가) · 적재량, 오른쪽 고용금 · 시급(`시급 n`, `/ 파트` 제거). 고용되면 `[ 고용 ]` 자국 + 회색 필터.
- **동작**: `Bind(번호, 후보, rules, canAfford)` — 같은 후보가 방금 고용됐으면 찍는 연출을 끊지 않는다. `TryStamp` → 부모 `HirePanel.TryHire(this)`. 사유: 이미 고용함 / 최대 인원 / 보유 재화 부족.

#### Stamp
[UI/Stamp.cs](../Scripts/UI/Stamp.cs)

- **역할**: 책상 창 오른쪽 아래 도장 (계약 · 고용 탭 공용). 평소엔 앞모습(`Art/Temp/Stamp_Front`), 들면 윗모습(`Stamp_Top`). 끌어서 `StampCard`에 놓으면 그 카드의 `TryStamp`.
- **동작**: 드래그 중엔 `CanvasGroup.blocksRaycasts = false`로 아래 카드가 잡히게 하고, 놓으면 `EventSystem.RaycastAll`로 `StampCard`를 찾는다. 찍혔으면 꾹 누르듯 커졌다 돌아와 카드 위에 잠깐 머문 뒤 제자리로, 못 찍었으면 바로 제자리로 (앞모습으로 바뀜). 제자리(`home`)는 `Awake`의 위치, 계약 팝업 가로 · 세로 배치가 바뀌면 `SetHome`으로 다시 잡는다. 값은 `StampConfig`(누르기 1.25배 · 머무름 0.35초 · 복귀 0.35초 기본), `SetUpdate(true)`.
- **주의**: Screen Space Overlay 캔버스 기준 (월드 좌표 = 화면 좌표). 스프라이트는 Multiple 모드여도 Build Site의 `LoadSprite`가 첫 스프라이트를 쓴다. MCP 스크린샷은 찍는 순간 Game 뷰 해상도를 바꾸므로, 자동 테스트에서 드롭 좌표는 같은 호출 안에서 구한다.

#### DialogUI
[UI/DialogUI.cs](../Scripts/UI/DialogUI.cs)

- **역할**: 공용 확인창(네 · 아니오, UI 문서 2) · 알림창(버튼 하나, UI 문서 3). 새 확인 · 알림은 화면마다 만들지 않고 `[Inject] DialogUI`로 이것을 쓴다.
- **동작**: `Confirm(제목, 문구, yes)` — [네]면 닫고 `yes`, [아니오]는 닫기만. `Alert(제목, 문구, 그림?)` — 그림을 주면 그림 칸이 켜지고 창이 440 → 820으로 커진다. `Close` = 아무 일 없이 닫기, `IsOpen`. 한 번에 하나만 뜬다. 0.2초 팝(시간 정지 중에도).
- **연결**: `PlayerUpgradePage` · `ObjectUpgradePopup` · `StaffPage` · `ObjectPlacer` · `SettingsPopup`(게임 종료) · `RosterPanel`(옛 해고).
- **씬**: 프리팹 `Resources/DialogUI`(오버레이 캔버스, 정렬 470 — 안내 메시지 460 위) — `Confirm` · `Alert`는 꺼진 채. `NewGame`은 루트에 놓여 있고, 안 놓인 씬은 `GameLifetimeScope`가 프리팹을 불러온다.
- **주의**: 루트 `DialogUI`는 늘 켜 두고 두 창만 `SetActive`로 바꾼다. Game · 시험 씬의 옛 `QuitConfirm` · `DiscardConfirm` · 명단 `Confirm`은 꺼진 채 남아 있고 안 쓴다.

#### ToastQueue
[UI/ToastQueue.cs](../Scripts/UI/ToastQueue.cs)

- **역할**: Toast 줄 (알바 기획서 v1.7 2.11, 2.12). `Toasts.Show(ToastKind, 글, 대상 위치?, 이름표?)`. 순위 `Runaway 1 · Unpaid 2 · TrashFull 3 · Shift 4 · Info 5`. 모양은 공용 안내 메시지(UI 문서 4) 하나.
- **동작**: 760 × 140 패널(위 가운데 y600) 한 번에 1개 2초(실제 시간), 0.2초 팝. 글의 ` — `는 줄바꿈. `ShowNow` = 줄을 안 서고 바로 바꿈(`ObjectPlacer.notice` — 배치 화면 안내). 줄 3개 — 넘치면 순위 낮은 것(같으면 오래된 것) 버림, 꺼낼 땐 순위 높은 것(같으면 먼저 온 것). 탭 = `CameraRig.LookAt(대상)`(대상이 없으면 터치를 막지 않음). 대상이 화면 밖이면 가장자리 화살표 + 안쪽 이름표 5초, 화면에 들어오면 숨김. 값은 모두 `임시` 상수.
- **연결**: 도망(`StaffService.TickArrivals` 일급 밀림 · `StaffWorker.WaitAngry` 못 쉼) · 일급 못 줌(`PartService` 확인 뒤, 파산 아니면) · 쓰레기통 꽉 참(`WaitAngry`, 못 쉬는 알바가 없다가 처음 생길 때) · 고용(`TryHire`) · 배치(`AssignRole` 지금 파트에 놓아 바로 출근) · 열쇠 잘못(`ForkliftKeyHud`).
- **씬**: 프리팹 `Resources/NoticeUI`(오버레이 캔버스, 정렬 460) — `Panel` · `EdgeArrow` · `EdgeLabel`은 꺼진 채. `NewGame`은 루트에 놓여 있고, 안 놓인 시험 씬은 처음 `Show` 때 프리팹을 불러온다.
- **주의**: `NewGame`의 옛 배치 토스트(`HUD Canvas/ObjectPlacer/UI/Toast`)는 꺼진 채 남아 있고 안 쓴다 — 시험 씬은 아직 그것을 쓴다. 진동 · 소리 · 위로 밀어 닫기는 없음.

#### StaffInfoSheet
[UI/StaffInfoSheet.cs](../Scripts/UI/StaffInfoSheet.cs)

- **역할**: 알바 정보 시트, 보기만 (GDD 10). 이름 · 직무(색) · 열쇠 · 이동 속도 · 정확도 · 힘 · 일급 · 밀린 일급(₩ · 일) · 스트레스(쉬어야 하면 빨강).
- **동작**: 처음 `Show` 때 오버레이 캔버스(정렬 450)를 코드로 만든다. 화면 아래 가운데 960 × 280 `임시`, 기준 해상도는 화면 방향마다(세로 1080 × 1920 · 가로 1920 × 1080). 게임은 안 멈추고 매 프레임 글 갱신.
- **주의**: 다음 탭(`PointerInput` Began) · 팝업(`IsGameplayInputBlocked`) · 해고 · 퇴근이면 닫힘. 레이캐스트 안 받음 — 탭은 게임으로 간다. 내 캐릭터 가슴이 옆 알바보다 손가락에 가까우면 알바를 고르지 않는다(`StaffDragger.TryBegin`).
- **화면 밀기** (2026-12-30): 창 윗선 높이를 `CameraRig.Covered`(0 ~ 1)에 넣으면, 지켜보는 동안 카메라가 아래로 밀려 알바가 창 위 빈 곳에 온다. 줌은 안 바꾼다.

#### RosterPanel
[UI/RosterPanel.cs](../Scripts/UI/RosterPanel.cs)

- **역할**: 클립보드 책상 팝업의 `명부` 탭 (인덱스 개편). 상단 `PartTabs`(오전·오후·새벽) 아래 직무별 인덱스 `RoleIndexBar`(`RosterRoleTab` × 6: 하차·분류·운반·상차·검수·지게차 — M45-2에서 `RoleTab_Inspect` · `Column_Inspect`는 씬에서 꺼 둠)를 두고, 선택된 직무 칸(`PartBox/List`)만 표시한다. 보관함(`Column_Reserve`)은 파트 구분 없이 미배치 알바(`StaffService.IsInReserve`)를 이름 사각형(`RosterReserveChip`)으로 표시하며, 클릭(터치) 시 동일 가로의 스테이터스 팝업(`InspectOverlay` + `InspectCard`)을 연다.
- **동작**: `StaffService.OnWorkersChanged` · `OnEnable`마다 `Refresh` — `StaffService.IsInReserve`인 알바는 `RosterReserveChip`으로 보관함에, `GetRoleForPart(selectedPart) == selectedRole`인 알바는 활성 직무 칸에 `RosterCard`로 배치한다. 드래그 앤 드롭으로 보관함 → 직무 인덱스/직무 칸(`DropWorkerToRole`), 직무 카드 → 다른 직무 인덱스(`DropWorkerToRole`) 또는 보관함(`StaffService.MoveToReserve`) 이동을 지원한다.
- **연결**: `RosterRoleTab` × 6, `RosterColumn` × 7(`Column_Reserve` + 직무 6개), `CardTemplate` / `InspectCard` (세로 `820 × 218`, 가로 `790 × 218`), `ReserveChipTemplate` (`RosterReserveChip`), `InspectOverlay`, 해고 확인 `DialogUI`.
- **주의**: 탭이 꺼지면 확인 창과 `InspectOverlay`도 닫힌다.
- **대기실 연결** (M35-1 + UI 개편 머지, → **바뀜 M37 2026-12-03**): 보관함 = 어느 파트에도 직무가 없는 알바(화면에 없음 — `StaffWorker.HideInReserve`, `StaffRole.Idle`). 파트 탭은 그 파트 직무 칸(`StaffWorker.GetRoleForPart`)으로 보여 주고, 파트 탭에서 직무에 놓으면 `StaffService.AssignRole` = **그 파트 칸만** 바뀜, 보관함에 놓으면 `MoveToReserve` = 세 칸 비움. 칸 고르고 누르기(`SelectCard` → `SelectColumn`)와 끌어 놓기 둘 다 된다.

#### RosterCard
[UI/RosterCard.cs](../Scripts/UI/RosterCard.cs)

- **역할**: 명부 탭 직무 목록 및 보관함 팝업의 알바 스테이터스 카드. 정사각형 `Avatar`(`150×150`), 이름(`36pt`) + 3행 스탯 게이지(`Speed` · `Accuracy` · `Carry`, `30pt`), 우측 상단 코인 아이콘(`money.png`) 포함 시급 패널(`WagePanel`, `32pt`, `wageValueOnly`), 우측 하단 정사각형 `FireButton`(`96×96`, `32pt`). `InspectCard`로 쓸 때는 `SetDraggable(false)`로 드래그를 끈다.

#### RosterRoleTab
[UI/RosterRoleTab.cs](../Scripts/UI/RosterRoleTab.cs)

- **역할**: `PartTabs` 아래 직무별 인덱스 탭 1개. 직무 이름·인원 수(`(잠김)` 포함)를 표시하고, 클릭 시 `RosterPanel.SelectRole`로 직무를 전환하며 드래그 중 호버 하이라이트(`SetDropHover`)와 드롭 대상 역할을 한다.

#### RosterReserveChip
[UI/RosterReserveChip.cs](../Scripts/UI/RosterReserveChip.cs)

- **역할**: 보관함 내 이름만 표시되는 직사각형 칩 (`32pt`). 클릭 시 `RosterPanel.ToggleInspect`로 동일 가로 스테이터스 팝업을 열고, 드래그 시 `RosterRoleTab` 또는 활성 직무 칸으로 배치한다.

#### RosterColumn
[UI/RosterColumn.cs](../Scripts/UI/RosterColumn.cs)

- **역할**: 명부 탭의 직군 칸 (`role`, 제목 · 구분선 · `Content` 2열 격자, 세로 레이아웃으로 높이가 줄 수에 맞춰짐). `SetCount(count, open, target)` — 닫힌 직군은 제목 `(잠김)` · 배경 어둡게, 알바를 고른 동안 옮길 수 있는 칸은 `◀ 여기로`.

#### ForkliftKeyHud
[UI/ForkliftKeyHud.cs](../Scripts/UI/ForkliftKeyHud.cs)

- **역할**: 지게차 열쇠 HUD 패널 (사용자 — GDD 7.8). 씬 `HUD Canvas/ForkliftKeyPanel` — 위 열쇠 그림 `KeyIcon`(샘플 = 레벨업 배너의 정점 열쇠 `LevelUpKeyGraphic`, −30° 기울임), 아래 `지게차(n/m)`(옛 `열쇠(n/m)`, `StaffService.FreeKeys` − 날아가는 수 / `KeyCount`). 누르면 **열쇠 모드** — 일하는 알바(출근 · 대기실 빼고) 머리 위에 정사각형 박스(흰 빈 박스 = 줄 수 있음 · 노랑 + 열쇠 = 열쇠 있음 · 회색 = 남은 열쇠 없음). 빈 박스를 누르면 패널 열쇠가 위로 볼록하게 날아가(`flySeconds` 0.45초, 알바를 따라감) 박스에 안착 → `StaffService.ToggleKey` = 지게차 직무 + 박스 펀치. 열쇠 든 박스를 누르면 바로 거두고 열쇠가 패널로 돌아감. 명부 지게차 칸과 같은 데이터(파트별 직무, `OnWorkersChanged`)라 양쪽 어디서 바꿔도 같이 바뀜.
- **동작**: 씬 `HUD Canvas/ForkliftKeyPanel`(전체 펼침 · `CanvasGroup` · 이 컴포넌트) 아래 **가로 `Landscape` · 세로 `Portrait` 패널**(각각 `Image` · `Button` · 자식 `KeyIcon` · `Label`)을 따로 둠 (각각 손으로 고치게). `ScreenLayout.Portrait`에 맞는 쪽만 켜고, 글자 · 바탕색 · 날아가는 열쇠 출발점 · 머리 박스 스프라이트는 켜진 쪽(`Current`)을 씀. 숨길 때는 부모 `CanvasGroup`(알파 0 · 입력 막음) — 지게차 0대 · 배치 화면 · GameState가 Playing이 아닐 때, 열쇠 모드도 끝남. 머리 박스 · 날아가는 열쇠는 실행 중 만드는 `ForkliftKeyHeads` 캔버스(순서 1 = HUD 위, 1080 × 1920 · match 0.5), 박스는 풀로 재사용. 날아가는 중인 알바는 `flying`에 넣어 두 번 누르기 · 남은 열쇠 넘기기를 막음.
- **주의**: 가로 · 세로 패널은 `OrientationRect`를 쓰지 않음(오브젝트를 나눔). 박스 크기 · 높이(`boxSize` 72 · `headHeight` 3.2m — 스트레스 막대 위) `임시`. 열쇠 그림은 샘플(정식 아이콘이 오면 `KeyIcon`을 Image로 바꾸고 날아가는 열쇠도 같은 스프라이트로).

#### UIVerticalGradient
[UI/UIVerticalGradient.cs](../Scripts/UI/UIVerticalGradient.cs)

- **역할**: `BaseMeshEffect` — Graphic 정점 색을 위 · 아래 두 색으로 바꿈(`SetColors`). Graphic `color`는 무시하고 알파만 곱함. 쓰는 곳:.

#### CameraModeButton
[UI/CameraModeButton.cs](../Scripts/UI/CameraModeButton.cs)

- **역할**: HUD 오른쪽 아래 카메라 버튼. 추적 ↔ 자유 전환, 자유 모드에서는 조이스틱을 끄고 버튼이 **'내 캐릭터로'** 가 된다. 글자는 TMP(`label`).
- **주의**: 씬 `HUD Canvas/CameraButton`에서 `OrientationRect`를 뗐다 (사용자 — 세로에서 세로 값 x −40이 씬 배치를 덮어써서). 가로 · 세로 모두 씬 RectTransform 값 그대로.

#### RoomSign
[UI/RoomSign.cs](../Scripts/UI/RoomSign.cs) (샘플 '구역 텍스트 표시' 시안 02)

- **역할**: 방(사무실 · 인사 담당실 · 휴게실, 3 × 1 사무실) 이름 매달린 **3D** 안내판. 1칸 사장실(`Module_BossRoom`, `NewGame`)은 뺐다 (2026-12-29 사용자) — 방 모듈 바로 아래 `RoomSign`(상자 메시 + TextMeshPro 3D + 아이콘 SpriteRenderer, `Walls` 밖이라 벽 판정 · 그림자 · 컷아웃에 안 잡힘). 옛 `Walls/RoomLabel` 떠 있는 TMP 글자를 대체. 방 가운데 위, 세워진 판 — `Start`에서 한 번 월드 yaw = 기본 시점 yaw(`Controls.Yaw`) − `FaceOffset` 45°(모듈 회전과 상관없이 기본 시점에서 앞면이 화면 우하단), 시점을 돌려도 판은 안 돎 — 판 뒤쪽에 같은 내용(`Board/Back` = `Front` 180° 복사)이 있어 반대 시점에서도 읽힘. (문 위 → 방 가운데, 빌보드 → 세운 판, 캔버스 → 3D, 시점 따라 돎 → 고정 + 앞뒤 양면)
- **동작**: `board`(피벗 위 가운데)를 ±`swingDegrees` 1.2° · `swingPeriod` 3.6초로 흔듦(방마다 위상 다름). 플레이어(`Registry<CashCollector>`의 첫째)가 방 안(모듈 로컬 |x|, |z| ≤ `roomHalf`)이면 알파 → `insideAlpha` 0.15, `fadeSeconds` 0.25초 (모두 `임시`). 흐린 동안만 메시 재질을 반투명 복사본(APC/Flat `_SrcBlend` SrcAlpha, ZWrite 켠 채 Transparent 큐)으로 바꾸고 다 돌아오면 공용 재질로. 글자 `TMP_Text.alpha` · 스프라이트 색 알파도 같이.
- **연결**: 만드는 곳 = `RoomSignBuilder`.

#### FlatLabelAligner
[UI/FlatLabelAligner.cs](../Scripts/UI/FlatLabelAligner.cs)

- **역할**: 바닥에 눕힌 글자를 카메라 방향으로 돌린다. 모듈이 180° 돌아서 붙어도 글자가 뒤집히지 않는다.
- **주의**: `OnEnable`에서 한 번만 맞춘다 (`[ExecuteAlways]`). 카메라 Yaw를 바꾸면 Build Site를 다시 실행한다.

#### RailPlacer
[UI/RailPlacer.cs](../Scripts/UI/RailPlacer.cs)

- **역할**: 레일 그리기 화면 (전체 맵, `IRailDrawing` 구현): 바닥을 끌면 가로 · 세로로 레일이 따라오고 6m 넘게 옆으로 꺾으면 모서리가 생긴다. 처음 자리로 돌아오면 이어져 [저장]이 켜진다.
- **동작**: 손을 떼도 남고, 끝을 다시 잡으면 이어 그린다. 다른 곳을 끌면 화면 이동. 저장 전에는 지금 레일 그대로. 입력은 `BeltPlacer`와 같은 방식. 새 물류센터는 [저장] 때 늘어난 길이만큼 낸다(`PriceOf`, 값 = 카탈로그 `Rail`).
- **연결**: `FullMapLifetimeScope`가 `Scene<RailPlacer>` + `IRailDrawing`. 깔 수 있는지는 `RailTrack.Block` · `Obstacles`.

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

- **역할**: `NewGame` 사장실 화면 (UI 문서 32, GDD 13.1). 들어가면 화면 전체를 덮는다.
- **동작**: 걷는 중(`Playing`) 플레이어가 사장실 벽 안쪽(`Area.TryRoomRect`)에 들면 `OpenPopup(stopTime: false)` + `Body` · `BossRoomModels` 켜기. 물건 버튼 = `IDeskScreen.Open`, 주문 전화기는 `ObjectBuyPage.Open`, 인사 책상은 `StaffPage.Open`, 컴퓨터는 `PlayerUpgradePage.Open`, 센터 모형 탁자는 화면을 닫고 `ObjectPlacer.Begin`(플레이어가 방 안에 있어 끝나면 다시 뜬다), 창이 없으면 준비 중 알림(`Toasts.Show`). 문으로 드나들 때는 `BoxWipe`가 다 가린 순간에 화면을 켜고 끈다(`WalkIn` · `WalkOut`, 도는 동안도 `IsOpen`). [센터로] = 전환 뒤 문 앞(`DoorStep`), 기찻길 그리기는 전환 없이 `Leave`, 배치 화면에서 돌아올 때도 바로 뜬다. 방은 `Office` 안의 `SiteModule`에서 찾는다. 열 때 `Follow`가 버튼을 화면에 보이는 물건 자리에 맞춘다. 열린 동안 본 카메라 `cullingMask` 0(가려진 센터를 안 그림), 안내 화살표 끔.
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

- **역할**: 트럭 · 하차 팔레트 위 적재량 말풍선 (UI 문서 14, GDD 11.4). 새 물류센터에서만.
- **동작**: 매 `LateUpdate`에 `Registry<OutboundTruck>` · `Registry<InboundTruck>` · `Registry<SharedStorage>`(Pallet)를 돌아 화면에 보이는 것만큼 말풍선을 `SetActive`로 켜고 옮긴다. 글자는 수가 바뀔 때만 고친다.
- **연결**: 자리 = `TruckRig.Top`(모델 지붕) · `SharedStorage.Center` + 쌓인 높이. 수 = `OutboundTruck.Loaded/Needed` · `InboundTruck.Remaining/Capacity`. `ObjectPlacer.IsActive`면 숨김.
- **씬**: `HudTop/LoadTags`(맨 앞 자식 = 다른 HUD 아래, 자체 캔버스) → `Trucks` 20개 · `Pallets` 10개(꺼진 채). 모양은 프리팹 `Prefabs/UI/LoadTag_Truck` · `LoadTag_Pallet`을 고치면 모두 바뀐다.
- **주의**: 한 화면에 20 · 10개를 넘으면 넘친 것은 안 보인다 — 씬에 더 놓고 배열에 넣는다.

#### LockedAreaPopup
[UI/LockedAreaPopup.cs](../Scripts/UI/LockedAreaPopup.cs)

- **역할**: 잠긴 구역 개방 말풍선 (UI 문서 12, GDD 13.1).
- **동작**: UI 밖 짧은 탭(0.35초 · 20px) → `Registry<InteractionZone>`에서 `ExpansionPad.OpensSpace`인 것을 `IsHit`(발판 바닥 또는 잠긴 건물 경계)으로 찾아 연다. 매 `LateUpdate`에 발판 위로 옮기고, 화면 끝에서 밀리면 꼬리만 구역 쪽으로. 빈 곳 · 같은 구역 탭 · 다른 창 · 뒤로가기(`SettingsPopup.lockedArea`)에 닫힌다.
- **연결**: [돈 넣기] = `PurchasePad.PayAll`. 알림창은 `SpaceOpenings.Opened`를 듣고 상태가 `Playing`이 되면 `DialogUI.Alert`(땅 보여 주기 연출 뒤).
- **씬**: `HudTop/LockedArea`(늘 켜 둠) → `Bubble`(꺼진 채, 자체 캔버스 정렬 1). 그림 `Art/UI/Bubble_Body` · `Bubble_Tail`(꼬리가 따로 움직여 나눔) · `Icon_Lock`.

#### EarningsPopup
[UI/EarningsPopup.cs](../Scripts/UI/EarningsPopup.cs)

- **역할**: 누적 수익 팝업 (UI 문서 24, GDD 11). 씬 `HudTop/Earnings`(스크립트, 늘 켬) 아래 `Panel`을 SetActive로 켜고 끈다.
- **동작**: `CashHud` 버튼 → `Open`(Playing일 때만, `OpenPopup(stopTime: false)`). 떠 있는 동안 `LevelProgress.Xp` · `Wallet.Cash` · `SiteExpansion.Stage`가 바뀌면 글자를 다시 쓴다.
- **연결**: 뒤로가기는 `SettingsPopup.earnings`가 닫는다.
- **주의**: 다음 레벨까지 = `SiteExpansion.UpgradePrice` − 가진 돈. `LevelProgress.NextLevelXp`(옛 장 확장 조건)를 쓰지 않는다.

#### CalendarPopup · CalendarCell
[UI/CalendarPopup.cs](../Scripts/UI/CalendarPopup.cs) · [UI/CalendarCell.cs](../Scripts/UI/CalendarCell.cs)

- **역할**: 달력 + 지출 말풍선 (UI 문서 22 · 23, GDD 11.4). 씬 `HudTop/Calendar`(스크립트, 늘 켬) 아래 `Panel` · `Panel/Spending`을 SetActive로 켜고 끈다. 날짜 칸은 `Prefabs/UI/CalendarCell` 42개(여섯째 줄은 필요한 달만).
- **동작**: `PartDialHud/Content/Panel` 버튼 → `Open`(시간은 흐름). 날짜는 `PartDialHud.DateOf`, 지출은 `PartService.Spends`. 떠 있는 동안 지출 · 날이 바뀌면 다시 그린다.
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
- **주의**: `NewGame`에만 있다 — `NewGame_Teams`에는 미니맵이 없다.

#### OfflineRewardPopup
[UI/OfflineRewardPopup.cs](../Scripts/UI/OfflineRewardPopup.cs)

- **역할**: 오프라인 보상 월급 봉투 팝업. 닫힌 봉투 클릭 → 덮개 열림 + 정산 종이 + 도장 → [보상 받기] / [광고 2배].
- **동작**: 가로 · 세로 레이아웃을 따로 두고 화면 방향에 맞춰 바꾼다. DOTween 무료 API만.
- **연결**: `OfflineRewardService` · `IAds` · `GameManager` · `GameDatabase` 주입. 하이어라키는 `OfflineRewardPopupBuilder`(메뉴 `APC/UI/Build Offline Reward Popup`).

#### StaffPortrait
[UI/StaffPortrait.cs](../Scripts/UI/StaffPortrait.cs)

- **역할**: 알바 증명사진: 켜진 모델(유니폼 · 코스튬)을 멀리 떨어진 곳에 복제해 정면 상반신을 한 장 찍고 바로 지운다.
- **연결**: `StaffInfoSheet` · 명부 카드.
- **주의**: 걷는 중이어도 복제본은 기본(서 있는) 자세다. 찍는 동안만 시간대 어둠(`_DayExteriorShade` 등)을 0으로, 명암 빛(`_APC_ShadeDir`)을 정면 위로 둬 밤 · 시점 회전과 상관없이 얼굴이 밝다. 본 베이킹 렌더러는 `localBounds`가 복제되지 않아 `BoneSkin.Play`가 처음 틀 때 다시 넣는다.

#### PlacementModeToggle
[UI/PlacementModeToggle.cs](../Scripts/UI/PlacementModeToggle.cs)

- **역할**: 알약형 세그먼트 토글. 누르면 Thumb가 DOTween 리퀴드 애니메이션으로 옮겨 간 뒤 전환 콜백을 부른다. 확인창에서 취소되면 `SetMode(originalMode, false)`로 되돌린다.
- **연결**: `ObjectShopPanel`.

#### PartDialArt
[UI/PartDialArt.cs](../Scripts/UI/PartDialArt.cs)

- **역할**: 파트 변경 회전 다이얼용 스프라이트 생성기 — 외부 SVG 없이 SDF 안티앨리어싱으로 하우징 · 반원 마스크 · 3등분 휠 · 삼각형 마커 · 배지를 만든다.
- **연결**: `PartDialHud` · `PartShiftBanner`.

### 9.2 UI/Objects — 오브젝트 배치 화면

#### ObjectPlacer
[UI/Objects/ObjectPlacer.cs](../Scripts/UI/Objects/ObjectPlacer.cs)

- **배치 페이지** (`NewGame`, UI 문서 35, GDD 13.1): `saveButton`을 넣으면 켜진다. UI는 씬 `HudTop/ObjectPlace`(꺼진 채) — `Top`(제목 줄 · 탭 · 목록 `CardTemplate`) · `SelectPanel`, 확인 · 알림은 `DialogUI`. `ObjectEditor.saveLater` = [배치]마다 적용하지 않고 [배치 저장](`Save`)에서 한꺼번에. 탭 분류 = `ObjectBuyPage.TabOf`, 빈 칸 = `ObjectRules.FreeCells` → `ObjectOverlay.DrawFree`(고른 것 · 놓인 수가 바뀔 때만 다시). 시험 씬은 옛 화면(`HUD Canvas/ObjectPlacer/UI`) 그대로.
- **고른 것의 버튼** (UI 문서 36): `SelectPanel`(가로 레이아웃) — `ObjectEditor.Select`가 종류에 따라 켜고 끄고 `PlaceAboveBody`가 자리를 잡는다. 취소 = `ObjectEdits.Cancel`, 판매 = `TakeAway(true)` → `Edit.sold` → 저장 때 `Wallet.Add(SellPrice)`(첫 개 값 × `LogisticsConfig.BeltRefundRate`, 벨트 철거와 같은 값). 테두리 = `ObjectOverlayColors.Frame`.
- **업그레이드** (UI 문서 43): [ObjectUpgradePopup](../Scripts/UI/ObjectUpgradePopup.cs), 씬 `HudTop/ObjectPlace/Upgrade` — 값 `EconomyConfig.ShelfStageCosts`, 올리기 `Warehouse.RaiseShelfStage`.
- **주의**: 몸체 안에 작업 자리가 있는 물건은 카탈로그 `walk`를 `Colliders`나 `Over`로 둔다 — `Block`이면 늘 못 가는 자리로 세어 저장이 막힌다(성 맵 랜드마크가 그랬다, 2026-12-28).
- **역할**: 오브젝트 배치 화면 (GDD 4.3). 사장실 [배치] 탭의 [오브젝트] → 팝업을 닫고 3D 부지를 비스듬히 위에서(`PlacementCameraConfig`) 본다. 게임은 멈춘다. 이 클래스 = 열기 · 닫기 · 확인창 · 카드 줄(보관함, 테두리 = 강화 단계) · 안내 토스트 · 화살표, 나머지는 부품([9.2](#92-uiobjects--오브젝트-배치-화면)).
- **동작**: `Begin` = `CameraRig.BeginTopDown` + 격자 · 카드 줄, `BeginWith(id, onEnd)` = 그 물건을 바로 놓기로 열고 닫은 뒤 돌아감(전화기). 고른 오브젝트 위 [확인] · [돌리기] · [빼기], 오른쪽 아래 [시점 회전] · [되돌리기]. 적용 안 한 변경이 있으면 [닫기]에서 확인창(`DialogUI`) → [네]면 되돌리고 나간다. 열 때 장 확장 팝(`FacilityPop`)이 돌던 모듈은 멈춘 시간에도 다시 재생.
- **연결**: `IObjectPlacing` 구현(`PlaceAt` → `ObjectAutoFill`, `MoveTo`) — `GameLifetimeScope`가 `Scene<ObjectPlacer>` + 포트 등록. 디버그 `DebugFill` · `DebugPlaceAt` · `DebugMoveTo`. 튜토리얼은 정적 `HintId`(그 오브젝트 카드 → 자리를 가리킴, 몸체 자리 고정).
- **주의**: 씬 `HUD Canvas/ObjectPlacer` 하이어라키(버튼 · 카드 템플릿 · 선택 패널 `SelectPanel`의 Confirm · Rotate · Remove)가 빠지면 Awake에서 예외 — 시험 씬도 같은 구성을 갖춘다.

#### 배치 화면 부품
[UI/Objects/ObjectEditor.cs](../Scripts/UI/Objects/ObjectEditor.cs) · [UI/Objects/ObjectEdits.cs](../Scripts/UI/Objects/ObjectEdits.cs) · [UI/Objects/ObjectRules.cs](../Scripts/UI/Objects/ObjectRules.cs) · [UI/Objects/ObjectRoutes.cs](../Scripts/UI/Objects/ObjectRoutes.cs) · [UI/Objects/ObjectPointer.cs](../Scripts/UI/Objects/ObjectPointer.cs) · [UI/Objects/ObjectOverlay.cs](../Scripts/UI/Objects/ObjectOverlay.cs) · [UI/Objects/ObjectWallGeometry.cs](../Scripts/UI/Objects/ObjectWallGeometry.cs) · [UI/Objects/ObjectWallPusher.cs](../Scripts/UI/Objects/ObjectWallPusher.cs) · [UI/Objects/ObjectAutoFill.cs](../Scripts/UI/Objects/ObjectAutoFill.cs)

- **역할**: `ObjectPlacer`(화면 · 버튼)가 쓰는 부품.
  - `ObjectEditor` = 편집 동작: 고르기 · 끌기 · 보관함에서 꺼내기 · [확인] · 돌리기 · 빼기. 실제 오브젝트를 바로 움직인다(게임은 멈춤).
  - `ObjectEdits` = 건드린 오브젝트의 원래 상태 + [적용](필수 오브젝트 · 동선 확인 → 뺀 것 지우기 · A* 다시 굽기 · 알바 다시 판단) · [되돌리기].
  - `ObjectRules` = 놓기 판정: 칸 0.5m, 뿌리 = 몸체 가운데, 못 놓음 = 모듈 밖 · 경계 넘음 · 허용 구역 아님 · 몸체 겹침 · 벨트 칸 · 다른 작업 존 덮음 · 레일 위. 벽에 붙는 오브젝트(`mount`)는 그 벽에 붙어야 한다. 걸린 상대는 `HasConflict` · `ConflictRect`. 새 물류센터(N1-3)는 하위 건물이 제 주요 건물 범위 안이어야 하고, 주요 건물은 하위 건물 · 작업 자리에 대해 모델이 선 자리만 막는다.
  - `ObjectRoutes` = 동선 검사: 0.5m 격자에서 사람이 설 수 있는 가장 큰 덩어리에 작업 존이 닿는가 — 열 때 닿던 존(`Before`)이 안 닿게 되면 막힘. 새 물류센터는 땅만 본다.
  - `ObjectPointer` = 손가락 · 마우스: 오브젝트 위면 고르고 끌기, 빈 곳이면 카메라 이동, 두 손가락 · 휠 = 줌.
  - `ObjectOverlay` = 바닥 그림: 0.5m 격자 + 작업 자리 + 몸체 칸(초록 · 빨강) + 걸린 상대 테두리.
  - `ObjectWallGeometry` · `ObjectWallPusher` = 벽(부지 바깥 벽 · 사무실 방 벽)과 모델의 겹침 판정, 겹치면 벽 안쪽 가장 바깥 1m 격자로 밀고 그래도 안 되면 가까운 놓을 수 있는 칸. 모듈 이동 · 회전 · 해금 · 배치 화면을 나간 뒤 팝 연출이 끝나면 한 번.
  - `ObjectAutoFill` = 정해진 자리에 자동 놓기(`PlaceAt(id, point, yaw, out why)` — 못 놓으면 이유: "목록에 없음" · "열린 구역 밖" · 판정 이유 · "작업 자리가 다른 존과 겹침"). 디버그 [최종 형태] · `IObjectPlacing`.
- **연결**: 판정은 `IPlacementSpace`(몸체 · 벨트 겹침) · `Areas`(구역 · 방) · `RailTrack`. 칸 크기는 `ObjectCatalog`의 `body`(m) · `snap` · `walk`.

### 9.3 UI/Belt — 벨트 설치 화면

#### 벨트 설치 화면 부품
[UI/Belt/BeltDraft.cs](../Scripts/UI/Belt/BeltDraft.cs) · [UI/Belt/BeltPointer.cs](../Scripts/UI/Belt/BeltPointer.cs) · [UI/Belt/BeltRouter.cs](../Scripts/UI/Belt/BeltRouter.cs) · [UI/Belt/BeltSiteMap.cs](../Scripts/UI/Belt/BeltSiteMap.cs) · [UI/Belt/BeltPreview.cs](../Scripts/UI/Belt/BeltPreview.cs) · [UI/Belt/BeltBuilder.cs](../Scripts/UI/Belt/BeltBuilder.cs) · [UI/Belt/BeltGeometry.cs](../Scripts/UI/Belt/BeltGeometry.cs)

- **역할**: `BeltPlacer`(화면 · 버튼)가 쓰는 부품.
  - `BeltDraft` = 그리던 줄 · 모드 · 위쪽 안내 한 줄(못 붙는 이유는 바뀔 때만 고침).
  - `BeltPointer` = 손가락 · 마우스: 시작 자리나 그리던 끝을 끌면 그리기(가장자리면 화면이 따라감), 다른 바닥은 화면 이동, 짧게 누르면 누르기. PC 휠 = 줌, 모바일 두 손가락 = 이동 · 줌.
  - `BeltRouter` = 저절로 꺾이는 길 — 마지막 점에서 1m 칸을 따라 막힌 곳을 피해 가장 덜 꺾이는 짧은 길(가리키는 칸이 그대로면 앞 결과).
  - `BeltSiteMap` = 깔린 벨트에 붙는 자리(이미 있는 지점, 또는 구간 위 한 점 — 저장 때 새 지점으로 자름, GDD 7.7).
  - `BeltPreview` = 바닥 그림(열 때 만들고 닫을 때 없앰): 격자 · 막힌 칸 · 존 · 붙는 자리 · 그리던 줄 · 화살표 · 철거 묶음.
  - `BeltBuilder` = 세상을 바꾸는 일: [저장] = 지불 · 지점 · 벨트 생성 · 사람 밀어내기, [게이트] 모드 = 바로 설치 · 철거, [철거] 모드 = 끊기는 구간까지 묶어 환불.
  - `BeltGeometry` = 같이 쓰는 규칙 값 · 선 계산.
- **연결**: 값은 `Wallet`, 안내 `BeltHint`, 기록 `GameSave`. 막힌 칸 판정은 `IPlacementSpace`.

### 9.4 UI/Settings — 설정 창

#### 설정 창 — SettingsPopup · PressButton · FpsNotchSelector · MorphToggle · MorphIcon · SettingsAccountView · UIRaycastArea · SettingsRows
[UI/Settings/](../Scripts/UI/Settings/)

- **`NewGame`** (UI 문서 6): 루트 `SettingsUI`(오버레이 캔버스, 정렬 465 — 안내 메시지 460 위 · 확인창 470 아래) → `SettingsPopup`(늘 켜 둠) → `Body`(꺼진 채: 어두운 배경 + `Window`). 가로 · 세로가 같은 창이라 `landscape`에만 넣고 `portrait`는 비운다. 줄 7개는 `SettingsRows`가 켜질 때 `GameOptions` · `FrameLimit` 값으로 채우고 바꾸면 바로 저장. 여는 버튼 = HUD 메뉴의 [설정](`HudTop/Menu/Items/Settings`). `quitButton`이 비어 있어 닫힌 채 뒤로가기 = 종료 확인창. 그림은 `Art/UI`(2D 담당 시안, 1080 × 1920 기준 1:1) — 토글은 `MorphToggle.trackImage`에 켜짐 · 꺼짐 그림을 바꿔 끼우고(`track`은 비움), 프레임 버튼은 `pickedFrame` · `plainFrame`. 아래 설명은 Game · 시험 씬의 옛 창이다.

- **역할**: 설정 창 (시안 `설정샘플UI.html`). 열기 · 닫기 · 시간 정지 · 가로/세로 전환 · 두 화면 값 맞추기까지. 실제 기능(FPS 적용 · 그림자 · 계정 연동 · 게임 종료)은 `SettingsPopup` 이벤트로 넘김 — 기능 담당 팀원 몫. **추가**: 프레임 · 그림자는 디버그 메뉴와 같은 기능에 연결 — `Awake`에서 `onFpsChanged` → `FrameLimit.Set`(PlayerPrefs 저장), `onShadowChanged` → `BlobShadow.SetHidden(!on)`, `Open`마다 `SetFps(Application.targetFrameRate)` · `SetShadow(!BlobShadow.Hidden)`(디버그에서 바꾼 값도 보이게).
- **하이어라키**: ContractPopup과 같은 구조. `HUD Canvas/SettingsPopup`(루트, 씬엔 꺼진 채 저장 → `UiBootstrap`이 켬, 실행 중 항상 켜 둠) → `Body`(가로) · `BodyPortrait`(세로) — 둘 다 꺼진 채 시작, 각자 `Dim`(뒤 터치 막음) · `Popup` → `DropShadow` · `Frame` · `HazardMask/Hazard`(`HUD_HazardStripe` Tiled, 둥근 `Mask`) · `Body` → `Header`(닫기 `CloseButton`) · `Fps` · `Shadow` · `Account` · `Actions`(`ResumeButton` · `QuitButton`). 가로 = 2열(프레임 | 그림자) + 계정 한 줄, 세로 = 1열. 설정 버튼 `HUD Canvas/SettingsButton`(톱니, 프레스) — 가로 = 시계 패널 왼쪽, 세로 = 시계 패널 아래(`OrientationRect`, 돈 패널과 겹쳐서).
- **동작**: `SettingsPopup` — 설정 버튼 · 뒤로가기(Input System `Keyboard.escapeKey` = Android Back · PC Esc)로 열고, X · 게임 재개 · 뒤로가기로 닫는다. 열 때 `GameManager.OpenPopup`(timeScale 0) · 닫을 때 `ClosePopup`. `ScreenLayout.IsPortrait`에 맞는 한 벌만 켜고, 열린 채 회전하면 바꿔 켬. 다른 팝업이 열려 있으면(State = Popup) 뒤로가기로 열지 않음. 한 화면에서 바꾼 프레임 · 그림자는 다른 화면에 이벤트 없이 맞춤. [게임 종료] → 공용 확인창(`DialogUI`). [아니오] · 뒤로가기 = 확인창만 닫음, 설정 창을 닫으면 확인창도 닫힘. [네] = `onQuitConfirmed` → `GameSave.Save`의 Task(서버 쓰기까지)를 최대 3초 기다림(뒤끝 DB가 비동기라) → `Application.Quit`(에디터는 Play 멈춤). 3초 넘으면 그냥 끄고 로컬 `save_pending.json`이 다음 실행 때 올라감. `PressButton` — 누르면 `Face`가 그림자 쪽으로 내려가고(OutQuad) 떼면 OutBack으로 튀며 올라옴, 터치 영역은 루트 `UIRaycastArea`라 고정. `FpsNotchSelector` — 30 · 60 · 120 칸, 노치가 OutBack(1.6)으로 미끄러지고 고른 글자 밝게 · 위로. `MorphToggle` — 썸 이동 + 아이콘 회전(오른쪽 = 시계 −360°, 왼쪽 = 반시계) + `MorphIcon` X ↔ 체크 모프, OutBack(1.2) 약 5% 지나쳤다 돌아옴(위치 · 회전만, 모양 · 색은 0~1로 자름). `SettingsAccountView.SetLinked` — 상태 글 · 배지 · 버튼 색만 바꿈(Google만).
- **연결**: 기능 쪽은 주입받은 `SettingsPopup`의 두 화면 공통 이벤트 `onFpsChanged`(int FPS) · `onShadowChanged`(bool) · `onGoogleClicked` · `onQuitConfirmed`(종료 직전) · `onOpenChanged`(bool)를 구독. 저장값 표시는 `SetFps` · `SetShadow` · `SetLinked`(두 화면 다, 이벤트 없음). `Open` · `Close` · `IsOpen`. 만드는 메뉴 = `SettingsPopupBuilder`(4.11).
- **주의**: 트윈은 전부 `SetUpdate(true)`(시간 정지 중에도 움직임). `TutorialCanvas`(정렬 49)가 HUD Canvas보다 위라 튜토리얼 배너가 설정 창 위에 그려질 수 있다. 에디터에선 Game 뷰에 포커스가 없으면 Esc가 안 들어온다(Input System 설정).

---

## 10. APC.Debug — 치트 · 측정

디버그 메뉴 · 성능 패널 · 최종 형태. Game · UI를 안다. 디버그 메뉴는 일반 빌드에서도 켜져 있다(`DebugMenu.releaseBuild`).

### 10.1 Debugging

#### DebugMenu
[Debugging/DebugMenu.cs](../Scripts/Debugging/DebugMenu.cs)

- **역할**: 치트 메뉴 (IMGUI). 에디터 · Development 빌드에서 동작하고, `releaseBuild`(기본 켬)면 일반 빌드에서도 동작한다 — 출시 전에 끈다. **왼쪽 아래** `DEBUG` 버튼 또는 F1.
- **여는 버튼** (큰 버튼 둘이 보관함을 가림): 왼쪽 아래 구석에 작은 톱니 그림 버튼(52px, `GearIcon` — 그림 파일 없이 코드로 그림) 하나. 누르면 오른쪽에 `[DEBUG]` `[CHEAT]`가 펼쳐지고, 다시 누르면 패널까지 닫힌다. F1은 펼치고 DEBUG를 연다.
- **탭 둘**: `[CHEAT]` = 진행을 바꾸는 것 — 현금 · 현금 존 · 레벨 · 황금 트럭 · 오프라인 지급(+N분 · Claim) · 무료 알바(`+직무` 한 줄 3개, 100명 섞어 생성) · 해금(`Unlock`). `[DEBUG]`(F1) = 진행은 그대로인 도구 — 배속 · 일시정지 · 파트 종료(새 물류센터는 `하루 넘기기` — 눌러 두면 메뉴를 닫을 때 넘어간다, `dayPending`) · 튜토리얼 넘기기 · 끄기 · 오프라인 모드 · 비교 · 서버 시간 · 종료 저장 · 코스튬 100% · Think x4 · 알바 목록 · 시작 건너뛰기 · 제자리 복귀. 한 번에 한 탭만 (`Tab`). 아래 항목 목록은 탭 나누기 전 순서.
- **Overflow** (`[CHEAT]` 황금 트럭 아래, `DrawOverflowCheats`): 플레이어에게 가장 가까운 고장 안 난 팔레트 · 선반(`StorageOverflow.DebugNearest`)을 — `Pallet fill` · `Shelf fill` = 가득 채움(경고 → 5초 뒤 무너짐 / 터짐, 그사이 알바가 빼 가면 처음부터), `Pallet topple` · `Shelf burst` = 채우고 바로(`DebugOverfill(true)`). 채우는 상자 = 그 보관함에 원래 오는 것: 하차 · 분류 작업대 = 미분류(`MarkUnsorted`, 트럭처럼), 색 라인 = 제 색, 선반 = 제 품목, 상차 = 있는 상자 색(없으면 첫 품목) — 예전엔 더미 첫 상자 색을 베껴 미분류 더미에 색 없는 '분류된' 상자가 생겨 `PlanForShelves` null 키 에러(고침). `Fix all broken` = 고장 전부 바로 고침(돈 안 씀, `StorageRepair.DebugFixAll`). 머리에 고장 수.
- **Camera** (`[DEBUG]` Pause 아래, `DrawCamera`): `카메라 뷰` = 자유 이동 ↔ `[내 캐릭터로]`(`CameraRig.ToggleMode`), `시점 90° 회전`(`RotateClockwise`). 카메라 뷰 동안 조이스틱을 끄고, 어떻게든 추적으로 돌아오면 다시 켠다. 새 HUD(`NewGame`)에서 카메라 버튼이 빠져서 넣음.
- **Footprints** (`[DEBUG]` Pause 아래): 발자국 켜고 끄기(`Footprints.enabled`). `Footprints`가 있는 Game 씬에서만 보임, 저장 안 함(시작하면 켜짐).
- **Rest trash** (`[DEBUG]` Staff 아래, `DrawRestTrash`): 휴게실이 있을 때만. `Fill 30` · `Fill 50` = 모든 휴게실 바닥 쓰레기를 그 수까지 채움(확률 무시, `RestArea.DebugFillTrash`, 이미 많으면 그대로). 머리에 첫 휴게실 `n/50`.
- **항목**: 상태 · 레벨 · 현금 표시 / 현금 +100 · +1,000 · +10,000 / 레벨업 · XP +10 · **Lv.5**(목표 레벨) / 배속 ×1 · ×2 · ×4 / 일시정지 / **다음 모듈 해금**(해금 레벨이 가장 낮은 잠긴 대표 배치 — 묶인 칸은 같이 열림). **Staff (n)** 절: Auto(빈 역할) / Unload / Sort / Pick / Returns 생성, **스트레스 테스트**: 직무 버튼 여러 개를 켜고 끄고 `Hire 100 mixed (n roles)` = 고른 직무를 돌아가며 100명 생성(`StaffService.Spawn`, 고용금 · 최대 인원 무시, 기본 하차 · 분류 · 피킹), **Costume 100%** 토글(켜면 생성 · 고용 탭 새 후보가 모두 코스튬, `StaffRules.ForceCostume`, Play마다 꺼짐), **성능 A/B** `Think x4`(판단 간격 4배, `StaffWorker.ThinkScale`, 켜지면 성능 패널 `A/B:` 줄, 함께 넣었던 `Anim off`, `Shadow off`, `Res 1/2`는 실기기에서 효과가 없어 지움), 알바별 `이름 spd cap 상태 들고있는수/최대`(앞 12명만, 나머지는 `... +n` — 100줄이면 OnGUI GC가 측정을 흐림). 튜토리얼 중이면 `Tutorial n → next`(단계 건너뛰기) · `Tutorial off`.
- **새 물류센터** (`FullMap.IsCenter`, `DrawCenter`): 레벨 · 파트 · 오프라인 · 해금 절 대신 `센터 Lv.N로`(연출 없이 한 단계 넓힘) · `잠긴 구역 열기` · **구간 건너뛰기** 단추 14개(`CenterSkip`). 알바 직무에 수리 · 랩핑이 더해진다. 아래 [최종 형태]도 여기서는 `FullMapFinalForm.BuildCenter`.
- **최종 형태** (배치, 튜토리얼): CHEAT 탭 맨 아래 `Final form (all max)` → 코루틴 `FinalForm`: `TutorialGuide.Stop`(사장실도 생김) → 최대 레벨 → `PlayerUpgrades.Restore`(적재 · 속도 · 트럭 최대) → `Expand`를 마지막 장까지 → `SiteExpansion.Catalog` 구역 모두 `Unlock` → `ArrangeFinal`: 벨트 전액 환불, `FinalLayout`(5 × 5 표, `""` = 통로, M52-4: 맨 위 줄 = 3 × 1 사무실(여러 칸 모듈은 안 옮김) · 휴게실 2, 방 회전 0 = 문 아래) 자리로 `SiteGrid.ApplyArrangement`, 플레이어는 사무실 문 앞 → `TutorialGuide.SkipGuides` → `FinalObjects` 표 수만큼 `ObjectPlacer.DebugFill(ids, counts)`(하차 4 · 상차 색마다 1 · 선반 색마다 2 · 지게차 4 · 소파 4 · 자판기 · 쓰레기통 `임시`, 모듈 자리표는 사무실 · 분류만) → 알바 `HireFinalCrew`: 기존 알바 모두 `Fire` 후 파트(교대 3)마다 20명(S20 부하로 40→20) `Spawn` + `SetShift` — 지게차 알바는 지게차 대수만큼 세 파트 모두 근무(지게차 알바 수 ≤ 대수 규칙이 파트를 안 가림), 나머지는 그 파트만: 하차 4 · 분류 3 · 상차 4(M45-2 검수 2 삭제) · 운반 = 나머지(`CrewPerRole` `임시`) → `SiteGrid.NotifyMoved` → 다음 프레임 모든 선반 `Warehouse.RaiseShelfStage`로 최대 단계. 돈은 그대로. 한 번에 약 12초 멈춤(해금 · 확장마다 벽 · 배경 · 길찾기를 다시 만듦).
- **주의**: IMGUI는 EventSystem에 안 잡히므로 `ContainsScreenPoint`로 `UiHitTest`에 영역을 알려 준다. 새 항목은 진행을 바꾸면 `DrawCheats`, 아니면 `DrawDebug`에 추가한다. 패널은 스크롤 뷰 — 마우스 · 터치 드래그(버튼 위에서도) · 휠로 내린다. 조이스틱 차단 영역은 패널 영역 전체.

#### PerformanceHUD
[Debugging/PerformanceHUD.cs](../Scripts/Debugging/PerformanceHUD.cs)

- **역할**: 성능 측정 패널 (사용자 제공 코드). 지금은 `TycoonTest.unity`에만 있음 (`TycoonTestBuilder`가 `PerformanceHUD` 캔버스 · 정렬 1000으로 만듦).
- **동작**: 왼쪽 아래 DEBUG 오른쪽 [PERF] 버튼 · F2로 열고 닫음 (처음 열림, `startOpen`). 열려 있을 때만 0.5초마다 FPS · 프레임 시간, CPU 메인 · 렌더 · GPU 시간(`ProfilerRecorder`), 정점 · 삼각형 · 드로우콜 · 배치 · SetPass, Unity 할당 · 예약 · 관리 힙 · 기기 RAM을 글자로. 추가: 구간 안 가장 긴 프레임(`max`), 벽 찾기 시간(마지막 · 최대) · 바꾼 벽 수(`WallCutout` 정적 값), GC 할당 KB/s · 프레임 최대(`GC Allocated In Frame`). **누적 평균 `[Avg n s]`**: 패널을 연 때부터(닫았다 열면 처음부터) FPS · 프레임 평균 · 최대 · 33ms 넘은 프레임 수(끊김, 20ms는 실기기 평균 근처라 올림) · 벽 찾기 평균 × 횟수 · GC KB/s · 늘어난 GC 횟수. 추가: `NavMesh Build` 마지막 · 최대 ms · 횟수(`SiteNavMesh`), 누적 `Paths` 초당 길 요청 · 길 없음 수 · 알바 수(`StaffWorker.PathRequests` · `NoPathCount`). 추가: `Staff:` 상태별 알바 수(Go = 일하러 이동 · Work · Hold(짐 든 수) · ToPark = 대기 위치로 이동 · Parked · Idle), `Think max n/frame`(구간 안 한 프레임 판단 최대, `StaffWorker.TakeMaxThinksPerFrame`이 읽고 0으로). **바뀜 (알바 최적화 측정용으로 줄임)**: 남은 것 = 지금 FPS · 프레임(max) · CPU 메인 · GPU · GC KB/s(프레임 max), 누적 평균 FPS · 프레임 · max · 33ms 넘은 수 · GC KB/s · GC 횟수, 메모리(`Mem 할당/예약MB  Heap 관리 힙MB`, 다시 넣음 — 기기 RAM 판단용), 알바 수 · 상태 분포 · Think max · 길 요청/s · 길 없음. 뺀 것 = 벽 찾기 · NavMesh 굽기 · 트럭 풀 · 정점/삼각형/드로우콜/배치/SetPass · PathPending(NavMesh 삭제). 세로 화면: Awake의 `FitPortrait`가 씬 배치를 무시하고 패널을 왼쪽 가운데(x 12) 456 × 530, 글자 21로 맞춘다(1080 높이 기준 세로 캔버스 폭 약 480). 패널 · 글자는 터치를 막지 않음(`raycastTarget` 끔).
- **주의**: Awake에서 `Application.targetFrameRate = 120`(인스펙터 `targetFPS`). CPU 렌더 · GPU 시간은 Frame Timing Stats가 꺼져 있거나 에디터에서는 N/A일 수 있음. GC 할당은 Development 빌드에서만 값이 있음(일반 빌드 N/A), 에디터 값은 에디터 할당까지 섞여 큼. 패널 380 × 580 → 480 × 880 (글자 줄 늘어서, 씬은 위쪽 왼쪽 모서리 유지 — 씬 패널 위치는 빌더와 다름).

#### TycoonTest
[Debugging/TycoonTest.cs](../Scripts/Debugging/TycoonTest.cs)

- **역할**: 타이쿤 시험 씬 `Scenes/TycoonTest.unity` 전용. Game 씬에는 두지 않는다. `Site/Logistics`에 붙음.
- **동작**: Start에 `PartService.AlwaysOpen` 켬 → `targetLevel`(5, 회사 4곳 전부)까지 레벨업 → 지갑에 `startCash`(100,000) → 네비메시가 생기면 직무별 수(인스펙터, 기본 0)만큼 `StaffService.Spawn`을 `spawnInterval`(0.1초) 간격으로 (고용금 · 최대 인원 무시). 자동 78명 → 기본 0명, 알바는 고용 탭이나 DEBUG Staff 버튼으로 직접 (최적화 시험용). 빌더가 자동 100명(하차 15 · 스캔 15 · 분류 35 · 상차 35)을 넣고, 시작할 때 상차 트럭을 색마다 최대 대수 · 최대 단계로 준다(트럭은 사야 오므로). `AlwaysOpen`이면 `PartService` 시계가 멈춘다 — 흐르면 180초 뒤 교대 때 1파트 직무만 있는 알바가 모두 퇴근했다.
- **연결**: 씬 · 데이터는 `TycoonTestBuilder`가 만든다.
- **측정 씬 `Scenes/TestOne.unity`** (TycoonTest 복사): DEBUG 메뉴 · 성능 패널을 빼고 `FpsCounter`만 왼쪽 아래, `TycoonTest` 직무별 수 = 하차 25 · 보관 35 · 상차 30 · 지게차 10 = **알바 100명**(시작 때 0.1초 간격). 빌드 설정에는 넣지 않았다. 빌더로 다시 만들지 않으므로 TycoonTest를 다시 빌드해도 그대로.
- **주의 (main 머지)**: TycoonTest · TestOne의 `BeltPlacer`에 main M20-5 버튼(`BeltMode` · `ScanMode` · `ScanRemove`)이 없어 Play하자마자 NRE — Game 씬 것을 복사해 연결했다. `TycoonTestBuilder`로 다시 만들면 Game 씬을 복사하므로 문제없다.

#### FpsCounter
[Debugging/FpsCounter.cs](../Scripts/Debugging/FpsCounter.cs)

- **역할**: FPS 한 줄 (`TestOne` 씬). 0.5초마다 `FPS n  ms` — `TMP_Text.SetText` 서식이라 갱신해도 문자열을 만들지 않는다.
- **주의**: Awake에서 `Application.targetFrameRate = 120`(인스펙터 `targetFPS`) — 없으면 Android 기본 30에 묶여 실제 FPS가 안 보인다. `FrameLimit.Apply(targetFPS)` — DEBUG에서 고른 값이 있으면 그것.

#### RenderingProbe
[Debugging/RenderingProbe.cs](../Scripts/Debugging/RenderingProbe.cs)

- **역할**: 렌더링 원인 가르기. `Scenes/RenderingTest.unity`(Game 씬 복사, Static 실험은 뺌)에만 있다. `mobilePipeline`(= `Mobile_RPAsset`)을 F5 · `startMobile` · 실행 인수 `-rp=mobile`로 바꿔 끼우고(오른쪽 위 IMGUI 한 줄에 지금 에셋) OnDestroy에서 되돌린다. 실행 인수 `-measureView` = 5초 뒤 에디터 측정과 같은 시점(카메라 모드 · 최대 거리 · 초점 (24, 0, −10), `CameraRig` 비공개 값을 리플렉션). 결과 줄은 빌드에선 Player.log, `api=`(그래픽 API)도 남긴다. 결과 줄에 `rp=` · `editorLoop` · `presentSpikesWithEditorLoop>5ms`도 남긴다.
- **동작**: `[DefaultExecutionOrder(-1000)]` Awake에서 `TruckRig.DebugView = truckMode`, OnDestroy에서 `Normal`로 되돌림. 모드는 트럭이 모델을 처음 만들 때 적용 → 모드를 바꾸면 Play를 다시 한다. `measure`(기본 켬)면 Play `settleSeconds`(30초) 뒤 `frames`(600)프레임을 ProfilerRecorder로 재서 콘솔 한 줄 `[RenderingProbe] mode=… batches setPass verts mainMs gpuMs present · presentGpu · targetFps(평균 · 최대 · 10ms 넘은 수)` + static `LastResult`. 마커 = `GfxDeviceD3D12.WaitForLastPresentation`(.WaitForGPU), `WaitForTargetFPS` — D3D12 아니면 n/a.
- **연결**: `TruckRig` (모드 뜻은 그 항목).

#### WorkerShowcase
[Debugging/WorkerShowcase.cs](../Scripts/Debugging/WorkerShowcase.cs)

- **역할**: 알바 모델 모아 보기. `Scenes/Worker.unity` 전용 (빌드 설정에는 없음). 가운데 `Featured` = 새 모델 3종(마카롱 · 꿀벌 · 고양이), 둘레 `Others` = `StaffWorker.prefab`의 나머지 `models` 11종.
- **동작**: 모델마다 처음 자리 둘레(`featuredRadius` · `othersRadius`)를 걷다 쉰다(idle · walk). 드래그 = 화면 이동, 휠 = 확대 · 축소, O = 외곽선(`OutlinePasses.Enabled`, 게임 기본 = 끔). 왼쪽 위 [상자 들기] 버튼(IMGUI) = 모두 자식 `Box`를 켜고 carry_idle · carry_move — 상자는 게임의 색 상자(`Item_A` ~ `D`의 모델 · 재질), 자리는 `StackAnchor`와 같음. 빛 방향 · 바닥 그림자는 `CameraRig` · `SunShadows`와 같은 값.
- **주의**: 모델은 씬에 놓인 fbx 인스턴스 — 프리팹에 모델을 더하면 씬에도 `Featured`나 `Others` 자식으로 넣는다(빈 오브젝트 아래 모델 + Animator 컨트롤러 + `M_Char_*` 재질 + 꺼진 `Box`). 컨테이너가 없어 주입에 기대는 기능(직무 링 · 관찰 테두리 · 스트레스)은 안 나온다.

#### StaffMoveBench
[Debugging/StaffMoveBench.cs](../Scripts/Debugging/StaffMoveBench.cs) · [Staff/StaffMarkers.cs](../Scripts/Staff/StaffMarkers.cs)

- **역할**: 알바 100명 이동 비용 비교. 에디터와 기기에서 같은 코드. DEBUG `Bench 100 workers` 또는 실행 인자 `-staffbench[=초]`(5초 미만 = 동작 확인용 한 바퀴)로 시작한다.
- **동작**: 최종 형태를 만들고 알바를 100명(전원 유니폼)으로 맞춘 뒤 장면 idle → busy → walk(`StaffWorker.DebugRoam`) → crowd(작업 자리가 가장 몰린 8m 안에서만 걷기) → mixed(〃, 절반은 코스튬 · 절반은 상자 든 자세) → scale100 · 200 · 400(인원을 늘리며 base · managerFlow만), 화면 near · far에서 방식 base · moveOff(`StaffNav.Frozen`) · managerFlow(`StaffNav.Mode`, walk · busy만) · animator(본 베이킹 전 — `StaffWorker.DebugRewear`, 〃) · bodyOff를 차례를 바꿔 가며 잰다. 결과 = `persistentDataPath/StaffBench/시각.csv`, 개발 빌드는 오래 걸린 항목 25개도 `시각-top.csv`.
- **연결**: 구간 마커 `StaffMarkers`(`Staff.Think` · `Staff.WaitSpot` · `Staff.ChooseStand`), 횟수 `StaffMover.ParkRequests` · `StaffThinkBudget.TotalThinks`.
- **주의**: 이번 실행은 저장하지 않는다(`DebugBlockSave`). walk로 바꾼 알바는 되돌리지 않으므로 끝나면 다시 켠다. 장면 하나만 = `-staffbench=8:crowd`(이름 앞부분). **NewGame에서 잰다** — Game에서는 알바가 화면에 거의 안 잡힌다(`inView` 열로 확인). NewGame의 idle · busy는 대포 출근이라 그대로 쓰지 않는다. 구간 값은 에디터 · 개발 빌드에만 있고 릴리즈는 NA.

#### OptimizationProbe
[Debugging/OptimizationProbe.cs](../Scripts/Debugging/OptimizationProbe.cs)

- **역할**: 최적화 2차 단계 전 · 후 측정 (설계 5장). 씬에 두지 않고 MCP · 디버그 코드가 붙인다.
- **동작**: `PrepareStandard(workers = 40)` = `GameSave.DebugBlockSave` 켬 · 품질 `Mobile` · 무작위 씨앗 1234 · 알바를 하차 · 분류 · 피킹 · 스캔 차례로 N명까지. `ZoomOutView` = 자유 모드 · 최대 거리 · 초점 (24, 0, −10)(`CameraRig` 비공개 값 리플렉션). `Run(label, frames = 300)` = Batches · SetPass · 정점 · 메시 메모리 · PlayerLoop 평균/최대 · GC를 재 콘솔 한 줄 `[OptimizationProbe] …` + static `LastResult`, 끝나면 스스로 지움.
- **주의**: 단계 사이 비교는 게임 상태가 흔들려 Batches ±50 — 효과를 정확히 보려면 `Time.timeScale = 0`으로 같은 프레임 A/B. 결과는 Optimization.md 1.2g.

#### NavBenchmark (+ NavBenchmarkEvents · NavBenchAgents · NavBenchRecorder · NavBenchReport)
[Debugging/NavBenchmark.cs](../Scripts/Debugging/NavBenchmark.cs)

- **역할**: NavMesh vs 방 단위 A* 비교 측정. 씬에 두지 않고 메뉴가 Play 중에 붙인다.
- **동작**: 0 보정(실제 알바 100명을 0.1초 간격으로 뽑아 초당 길 요청 수 → 측정 알바 길 요청 간격, 끝나면 끔) → 1 기준 · NavMesh 100명 · A* 100명 × 반복(같은 캡슐 · 속도 · 시드) → 2 길 1개(1000쌍 + 자기 검사) → 3 해금(방 닫았다 열기) · 4 레일(6×1m 상자 1 · 10개, A* 타일별 · 방별 · 전체 / NavMesh carving · 전체 굽기, 예열 1회 + 중앙값). `ProfilerRecorder`로 `PlayerLoop` · `AI 메인` · `Nav.*` 등을 모아 `Logs/NavBench/<시각>/result.md` + 첫 반복 Profiler 기록(.raw).
- **주의**: Deep Profile이 켜져 있으면 C#만 약 100배 느려져 비교가 무의미 — 메뉴가 측정 동안 끈다. 한 프레임에 실제 알바 100명을 뽑자 에디터가 GPU 장치 오류로 꺼진 적 있음(그래서 간격). 실제 알바는 지우지 않고 끈다(들고 있던 화물 풀 보호).

#### FullMapFinalForm
[Debugging/FullMapFinalForm.cs](../Scripts/Debugging/FullMapFinalForm.cs)

- **역할**: 전체 맵의 [최종 형태] 자리 표와 만들기. 새 물류센터(`NewGame`)는 `BuildCenter(train)` — `CenterArranger.PlaceFull`로 배치표대로 놓고 기차 · 분류기 부품(`CastleWorks.DebugMax`)을 연 뒤 알바를 직무마다 최대 20명 채운다. `train`을 끄면 기차역 · 기찻길 · 기차를 뺀다(구간 13의 시작). 아래 `Build`는 `NewGame_Teams`.
- **동작** (3 × 4로 바뀜): `Build` = 랜드마크 `LockedLandmark.DebugMax` → 알바 내보냄 → `RailTrack.Clear`(레일 · 기차 없앰) → `CenterOffice`(사장실을 가운데로) → `Arrange`(놓인 것은 자리 표 `Landmarks` · `Objects`로 옮기고 남는 것은 보관함) → `SiteGrid.DebugCrop`(열 4 ~ 6 · 행 4 ~ 7만 남김) → 모자란 것을 새로 놓음 → `PlaceShelfLandmark`(적재함 상자 탑, `FullMapConfig.ShelfLandmark` — 카탈로그 밖 꾸밈이라 상점 · 저장에 없음) → `CannonShow.Begin` 또는 `TeamShow.Begin` → 알바를 `StaffService.SlotCount`까지. 못 놓은 것은 로그 `못 놓음`에 남긴다.
- **연결**: `DebugMenu.FinalForm`이 `FullMap`이 있을 때(전체 맵 씬) 땅을 끝까지 넓힌 뒤 부르고, 끝나면 선반을 최대 단계로(`RaiseShelves`).
- **주의**: 땅 단계는 최대로 둔 채 자르므로 이 뒤로는 확장이 없다. `SiteBackground`는 `SiteGrid.Crop`이 있으면 그 크기로 둘레를 깐다. 상 · 하차는 7.5m, 적재함은 6 × 4m보다 좁으면 안 놓인다. 부지를 바꾸면 `FanSectors.Site`와 두 씬의 구역 좌표도 같이 고친다.

#### CenterSkip
[Debugging/CenterSkip.cs](../Scripts/Debugging/CenterSkip.cs)

- **역할**: 새 물류센터의 구간 건너뛰기 (GDD 15.3) — 시퀀스 구간 1 ~ 14 중 고른 것이 막 시작하는 상태를 만든다.
- **동작**: `Go(구간, 씬)`이 씬을 새로 열고, 다시 열린 씬의 `DebugMenu.Start`가 `Resume`으로 잇는다 → `FullMapStart.Done`을 기다림 → 시작 화면 넘기기(`StartScreen.Enter`) → 앞 구간의 할 일을 차례로(표 `Spots` = 놓기 · `Crew` = 고용, 5에서 잠긴 구역 — `LockedArea`가 치워질 때까지 기다린다, 7 · 9에서 `SiteExpansion.Expand`, 분류기를 놓으면 공짜 톱니바퀴도 끼움 `CastleWorks.DebugFit`) → 바닥 돈을 치우고 `Segments`의 돈을 준다 → `Arrived`. 13 · 14는 `FullMapFinalForm`(13은 기차 없이).
- **연결**: 놓기는 `IObjectPlacing.PlaceAt`이라 배치 화면과 같은 규칙이고, 못 놓으면 `[센터] … 못 놓음` 에러. 자동 검사는 테스트 `FinalFormTests`(+ `ObjectPlacer.DebugBroken` = 규칙에 안 맞게 놓인 것 목록).
- **주의**: 자리는 그때 땅의 왼쪽 위에서 잰 m. 건물 크기 · 범위 · 배치 규칙을 바꾸면 표도 맞춘다.

#### CapsuleFinalForm
[Debugging/CapsuleFinalForm.cs](../Scripts/Debugging/CapsuleFinalForm.cs)

- **역할**: 캡슐토이 시험 맵 시작 = 튜토리얼 · 안내를 모두 건너뛴 최종 형태(최대 레벨 · 플레이어 강화 최대). 부지는 씬 배치(3 × 3, 맨 위 행 = 2층) 그대로, 핵심 루프만 놓는다 — 2층 = 하차장 + 하차 알바, 1층 = 상차장 · 선반 + 까기 · 보관 · 상차 알바. 자리 · 인원 `임시`.
- **연결**: `CapsuleMap` · `SiteGrid` · `Areas` · `LevelProgress` · `PlayerUpgrades` · `TutorialProgress` · `PartService` · `UI.ObjectPlacer` · `StaffService` 주입 (Debug 층은 UI를 직접 안다).

---

## 11. APC.App — 조립

컨테이너만 있는 컴포지션 루트 — 모든 층을 아는 유일한 곳. 구조는 [2장](#2-주입--서로-찾는-법).

### 11.1 App

#### ProjectLifetimeScope · GameLifetimeScope
[App/ProjectLifetimeScope.cs](../Scripts/App/ProjectLifetimeScope.cs) · [App/GameLifetimeScope.cs](../Scripts/App/GameLifetimeScope.cs)

- **역할**: VContainer 컨테이너 2층 ([2장](#2-주입--서로-찾는-법)). `ProjectLifetimeScope`(루트) = 기본 `GameDatabase` · 서버(`ServerService` → `ISaveStore` · `IServerClock`) · `Metrics`(`IMetrics`) · `AdService`(`IAds`) · `ErrorReporter`. `GameLifetimeScope`(씬) = 씬 DB · 상태 서비스 · 씬 상태 객체 · `Registry<>` · 엔트리 포인트(`Ticker` · `Billboards` · `VfxPool` · `CargoRenderer`) · 씬 서비스(`Scene<T>`) · 포트 구현 · 오프라인 수익(세이브 있는 씬만).
- **동작**: `Configure` 순서 = `ConfigurePrototypes`(가상) → 씬 `GameManager.Database`가 있으면 등록 → 상태 서비스 → 목록 · 틱 → `Scene<T>`. 빌드 콜백 = `Spawn.Bind` → `ToastQueue.Attach` · `StaffInfoSheet.Attach` → 씬 루트 전부 `InjectGameObject`. `OnDestroy`에서 `Spawn.Unbind`. `Saves`(가상) = 세이브 · 부재중 정산이 있는 씬인가.
- **연결**: 루트 프리팹 `Assets/Prefabs/ProjectLifetimeScope.prefab` ← `Assets/Settings/VContainerSettings.asset`(Preloaded). 씬 스코프는 각 씬 맨 위 `GameLifetimeScope` 오브젝트, 부모는 자동으로 루트. 프로토타입 씬은 이것을 물려받은 스코프.
- **주의**: 씬 서비스는 함수 등록(`Register<T>(_ => found)`) — `RegisterInstance`는 서로 `[Inject]`로 가리키는 씬 서비스를 순환 검사가 막는다. 규칙 TechStack 5.2b.

#### ErrorReporter
[App/ErrorReporter.cs](../Scripts/App/ErrorReporter.cs)

- **역할**: 에러 · 예외 · Assert 로그를 지표 `MetricEvents.Error`로 보낸다 — 릴리즈엔 정보 · 경고 로그가 없어 기기 문제는 이것으로 본다.
- **동작**: 루트 스코프 엔트리 포인트(`IStartable`) — `Application.logMessageReceived` 구독, `Dispose`에서 끊음. 세션당 20건 · 같은 글(앞 120자)은 1번, 보내는 중에 난 에러는 안 보냄. `where` = 스택에서 `UnityEngine.Debug` · `APC.GameLog` 줄을 건너뛴 첫 줄.

#### FullMapLifetimeScope · TeamShowLifetimeScope · CapsuleLifetimeScope · Prototypes
[App/FullMapLifetimeScope.cs](../Scripts/App/FullMapLifetimeScope.cs) · [App/TeamShowLifetimeScope.cs](../Scripts/App/TeamShowLifetimeScope.cs) · [App/CapsuleLifetimeScope.cs](../Scripts/App/CapsuleLifetimeScope.cs) · [App/Prototypes.cs](../Scripts/App/Prototypes.cs)

- **역할**: 프로토타입 씬 컨테이너. `GameLifetimeScope`를 물려받아 `ConfigurePrototypes`만 바꾼다. `Prototypes.RegisterNone` = Game 씬용 null 자리(`FullMap` · `CapsuleMap` · `CannonShow` · `TeamShow` + `RegisterNoRail`: `RailTrack` · `TrainService` · `RailNetwork` · `IRailDrawing` + `RegisterNoCastle`: `CastleWorks` · `CenterArranger` · `StaffZones`).
- **동작**: `FullMapLifetimeScope`(`NewGame`) = `FullMap` · `CannonShow` · 레일 · 기차 · `RailNetwork` · `RailPlacer`(+ `IRailDrawing`) 등록, 성 맵 서비스 `CastleWorks` · `CenterArranger` · `StaffZones`는 함수 등록(R15), `Saves => false`(세이브 · 부재중 정산 없음), 빌드 콜백에서 잠긴 구역 · 사장실 드나들기 · 교육 창 · 상점 추가 안내 · 시작 화면을 만든다(미니맵 · 원형 메뉴는 씬에 있음). `TeamShowLifetimeScope`(`NewGame_Teams`) = 그 위에 `ConfigureShow`로 진짜 `TeamShow`. `CapsuleLifetimeScope`(`ToyLook_Test`) = `CapsuleMap`만, 세이브는 있음.
- **주의**: 새 프로토타입 기능은 `Prototypes`(null)와 씬 스코프(진짜) 두 곳에 적는다 ([14.6](#146-새-프로토타입-기능)).

---

## 12. APC.Editor — 에디터 도구

씬 · 프리팹 · 데이터 생성 메뉴와 자가 점검. 빌드에 안 들어간다. 네임스페이스 `APC.EditorTools`.

### 12.1 Editor

#### 털 — APC/MatCapToon `_FUR` · FurShellBuilder · FurLod
`Shaders/Toon/APC_MatCapToon.shader` · [Editor/FurShellBuilder.cs](../Scripts/Editor/FurShellBuilder.cs) · [Visuals/FurLod.cs](../Scripts/Visuals/FurLod.cs) · 재질 `Art/Materials/M_SofaFur` · 무늬 `Art/Textures/T_FurMap.png` · 시험 프리팹 `Prefabs/Objects/sofa_rim`

- **역할**: 소파 털. 얇은 털 층 8겹(`Shells` `임시`, 털 5cm에서 16겹과 구분 안 됨 — 10cm 넘게 늘리면 16)을 **메시 하나로 미리 합쳐**(`Vertex_Paint_Sofa_Fur.asset`) 드로를 몇 개만 늘린다. 셰이더는 따로 없이 `APC/MatCapToon`의 **Fur Shells** 체크(`_FUR`, `shader_feature`) — 끈 재질은 변형 · 그림이 그대로(사용자: 새로 만들지 말고 MatCapToon에).
- **동작**: 털 자리 = 모델 **정점 색 G**(기존 마스크 규칙, 값 = 털 길이 배율). 층마다 부드러운 노멀(uv3) 쪽으로 밀고 끝은 아래로 처짐 → `T_FurMap`(R 높이, G 밝기)이 층 높이보다 낮은 픽셀은 버림(반투명 아님). 앞 패스 · 깊이 · 깊이노멀 · 스텐실 마스크가 같은 모양으로 버림. 색 = 팔레트 × 뿌리 → 끝 색 뒤로는 MatCapToon 순서 그대로(툰 음영 · 림 · SSAO · 시간대 색). 외곽선은 바깥 층 하나를 털 길이 70% 자리에 검게 — 털 끝이 선 밖으로 나온다.
- **연결**: `sofa_rim` = `Sofa` + `Fur`(털 층, `FurLod`). `FurLod`는 `CameraRig.ZoomedOut`이면 털만 끔(`LODGroup`은 Mobile · PC의 lodBias가 달라 안 씀). 길이 · 굵기(`Fur Tile`이 작을수록 굵음) · 처짐 · 색은 `M_SofaFur`에서.
- **주의**: 모델을 다시 받으면 fbx를 골라 `APC > Art > Build Fur Shells`. fbx는 `Prop_1` · `Prop_2` 폴더에 있어야 uv3가 구워진다(폴더만 옮겼으면 Reimport). 벽 컷아웃 같이 됨(컴파일만 확인). `_WALL_GRADIENT`와는 같이 못 씀(uv1). 그늘 채도는 `M_SofaFur`만 1.1(소품 2.5면 자주색이 튐). 소파 1개 = PC 드로 +3 ~ 4 · 정점 +13,200 · 삼각형 +8,900(앞 · 깊이노멀 · 마스크 · 외곽선). Mobile은 깊이 프리패스가 없으면 +3(안 잼). 휴게실 · 사무실 소파에는 아직 안 씀.

#### CsvRowCodeGen
- **역할**: 기획 CSV 1 · 2행(이름 · 타입) → 행 클래스 자동 생성 (`AssetPostprocessor`). 값 가져오기는 CSV 패키지 `com.company.csvsystem`의 `CsvTableAsset<T>`가 맡는다. 규칙은 TechStack 5.4.
- **동작**: `Assets/Data/Tables/*.csv` 가져오기 → 패키지 `CSVParser`로 읽음 → `Assets/Scripts/Data/Generated/{이름}Row.cs`(struct, namespace `APC.Data`)를 다시 씀(내용이 같으면 안 씀). 바뀌면 다음 틱 `Refresh` → 컴파일. 타입 별칭(int32 · single · boolean 등) · `T[]` · enum 이름. 이름 · 타입이 C# 이름이 아니면 쓰지 않고 에러.
- **스키마 → DTO**: `Assets/Data/Schema/*.csv`(값 줄 없이 이름 · 타입 · `#한글` 3행) → `{이름}Dto.cs`(`sealed class`, 한글은 주석).
- **연결**: `AlbaMessageTable`(`CsvTableAsset<AlbaMessageRow>`), `SaveDto`. 메뉴 `APC/Data/CSV 코드 생성 자가 점검`.
- **주의**: CSV는 UTF-8(엑셀 기본 CSV = CP949면 한글 깨짐). SO 에셋 Source에 CSV를 연결해야 값이 들어감. 옛 이름 `CsvTables`(같은 날 자체 동기화까지 했으나 기존 패키지와 겹쳐 코드 생성만 남김).

#### BalanceSync
[Editor/BalanceSync.cs](../Scripts/Editor/BalanceSync.cs)
- **역할**: 밸런스 CSV 4개(`Assets/Data/Balance/{Economy · Level · Upgrade · Price}.csv`) ↔ SO 양방향. 게임은 SO만 읽는다(빌드 · 서버에 CSV 없음, DTO와 무관).
- **동작**: CSV 저장 → `CsvToSo`, SO 저장(Ctrl+S) → `SoToCsv`(`OnPostprocessAllAssets` → 다음 틱 `Flush`). 같이 바뀌면 CSV 우선, 값이 같으면 안 씀. 값 오류(숫자 아님 · `[Min]` · `[Range]` 밖 · UTF-8 아님 · 모르는 줄) → 그 표는 SO에 안 넣고 콘솔 에러, 고칠 때까지 SO → CSV도 막음.
- **연결**: Economy = `EconomyConfig` · `StaffRules` · `GoldenTruckConfig` · `LogisticsConfig`, Level = `SiteLayout.Stages` + `LevelTable`, Upgrade = `PlayerConfig` + `EconomyConfig` 단계 비용 + `CompanyDefinition.outboundCapacity`(`truckLoad{회사 ID}{단계}` = 색별 상차 트럭 싣는 수), Price = `CompanyDefinition` · `SiteLayout` 모듈 · `ObjectCatalog`. 메뉴 `APC/Data/밸런스 CSV 자가 점검`.
- **주의**: CSV로 줄을 더하고 빼는 것은 Upgrade 단계만(`truckStage` · `truckLoad` 제외). `truckStage`의 효과 값은 빈칸 — `PlayerConfig.truckSteps`의 `value`는 게임이 안 읽는다. 모듈 · 오브젝트 · 레벨은 SO에서 더한다. `#` 열은 설명이라 고쳐도 다시 쓰인다.

#### SettingsPopupBuilder
[Editor/SettingsPopupBuilder.cs](../Scripts/Editor/SettingsPopupBuilder.cs)

- **역할**: 메뉴 `APC/UI/Build Settings Popup` — 열린 씬 `HUD Canvas`에 설정 창(4.9 설정 창)을 가로 `Body` · 세로 `BodyPortrait` 두 벌 하이어라키로, 설정 버튼 `SettingsButton`(시계 패널 옆, 세로 값 `OrientationRect`)을 만들고 씬 저장. 틀(`BuildFrame`) · 헤더(`BuildHeader`)는 설정 창이 쓴다. 치수 = 시안 px × 배율(가로 2.3 · 세로 2.8), 폰트 TmoneyRoundWind ExtraBold.
- **주의**: 이미 있으면 멈춘다. `APC/UI/Rebuild Settings Popup`은 지우고 다시 만든다 — **손으로 고친 값이 사라짐**.

#### RoomSignBuilder
[Editor/RoomSignBuilder.cs](../Scripts/Editor/RoomSignBuilder.cs)

- **역할**: 방 이름 3D 안내판(4.9 RoomSign)을 모듈 바로 아래 `RoomSign`으로 만든다 — 천장 고정쇠 + 와이어 2줄 + 금색 리벳(구), 판 = 진한 몸통(두께 0.18m) + 왼쪽 방 색 띠 · 크림 앞판(0.04m 튀어나옴) · 아이콘 칸(`Art/Icons/Objects` HrDesk · OfficeComputer · BossComputer · Sofa) · 이름(TMP 3D 4.4) · 영문(2.2) — 판 내용은 `Board/Front`에 묶고 180° 돌린 복사본 `Board/Back`(복사 뒤 자식 위치를 앞면에서 다시 넣음 — TMP 위치가 (0,0)으로 풀리는 일 있음). 루트 yaw = `Controls.Yaw` − 45°(런타임 `RoomSign.Start`가 모듈 회전을 빼고 다시 맞춤). 재질 = 색마다 `Art/Materials/RoomSign/M_RoomSign_{색}.mat`(APC/Flat + `_LAMBERT` — 면마다 밝기가 달라 입체, 시간대 색 받음), 그림자 안 드리움. 방 색: 인사 담당실 #C86D44 · 사무실 #D49B35 · 사장실 #4A3728 · 휴게실 #6F825A. 판 아래끝 = 방 가운데, 벽 윗면(벽 메시 가장 높은 곳) + `Lift` 0.6m, 치수 모두 `임시`.
- **연결**: `OfficeWalls.BuildRoom`이 방을 세울 때 부름. 메뉴 `APC/UI/Build Room Signs` = 세 방(1칸 사장실 제외) 프리팹의 안내판만 다시 만듦(벽 메시 안 건드림, 옛 TMP 글자면 그 자리에서 바꿈).

#### FlatMaterialImport
[Editor/FlatMaterialImport.cs](../Scripts/Editor/FlatMaterialImport.cs)

- **역할**: `Art/Model/Prop` fbx를 가져올 때 재질을 만들지 않고 `M_Prop` 하나를 입힌다 (AssetPostprocessor). 옛 (최적화 2차 4.1 ~): 내장 재질(3ds Max 물리 재질)을 `APC/Flat` + `_LAMBERT`로 바꿈.
- **정점 색 지우기** (버전 5): Prop · Prop_old 메시의 정점 색이 (0,0,0,0) · 흰색(255) 두 값뿐이면 지운다(`IsLeftoverColor`) — 3ds Max가 딸려 보낸 값이라 `APC/MatCap` 마스크로 읽히면 메탈 0(평면 색)이 됨. 다른 값이 섞인 진짜 마스크는 남긴다.
- **주의**: 에디터 빌더(`BuildKit` · `ArtModuleBuilder` · `OfficeWalls`)도 새 재질을 `APC/Flat`으로 만든다.

#### ModelRotationFix
[Editor/ModelRotationFix.cs](../Scripts/Editor/ModelRotationFix.cs)

- **역할**: 3ds Max fbx 중 메시가 1개라 축 보정(X −90°)이 **루트**에 붙은 모델을 `ModelImporter.preserveHierarchy = true`로 고친다 → 빈 루트(회전 0) + 자식 메시(270°). 메시 2개 이상 모델(벨트 Line · Curve 등)은 원래 이 구조.
- **동작**: Project 창 우클릭 `APC > 모델 회전 0으로 (선택한 FBX · 폴더)`(폴더는 안의 fbx 모두) · 메뉴 `APC > Art > Fix Model Rotation`(`Art/Model` 전체). 대상 = 루트 회전 ≠ 0 · Preserve Hierarchy 꺼짐. 목록 + 프리팹 · 씬 · 데이터 에셋이 참조하는 것은 `[사용 중]` 표시 → [모두 고치기] / [사용 중 빼고 고치기] / [취소].
- **주의**: 기준 `Art/Model` 191개 중 146개가 대상(기존 Prop 대부분이 메시 1개) — 기존 모델에 쓰면 렌더러가 자식으로 내려가 루트에 건 오버라이드가 풀리고, 경로로 불러오는 빌더(`SiteBuilder` · `ModuleFloorEditor` · `OfficeWalls` · `ArtModuleBuilder`)는 `[사용 중]`에 안 잡힌다. **새로 받은 모델에만** 쓴다. Bake Axis Conversion은 이 경우 안 맞음(루트 90°로 바뀌고 계속 누움).

#### OfficeWalls
[Editor/OfficeWalls.cs](../Scripts/Editor/OfficeWalls.cs)

- **역할**: 메뉴 `APC/Setup/Office Walls (벽 비교)` — 사무실 방 프리팹(`Module_BossRoom` OPS · `Module_Office` DEV, `Module_HrRoom` HR은 M51-2에서 삭제)의 `Walls`를 비우고 다시 세운다.
- **동작**: 직선 · 모서리 · 문 fbx를 놓아 경계 상자를 잰 뒤, 바깥 면이 칸 경계(±CellSize/2)에 닿게 모서리 4개(회전 0 = +x+z) → 변마다 직선 조각 하나를 길이만큼 늘임(1m 조각을 이으면 조각마다 막힌 끝면이 컷아웃 구멍 안에 세로 줄로 보였다 — 바깥 벽 `wall_outside_L`은 끝면이 없음) → 앞(−z) 가운데 `Wall_door`(묶음 `side_S_door` — 이름에 side_S가 있어 그 변과 같이 켜고 꺼지고 뚫림) → 문 위 `RoomLabel`(BuildKit.BillboardLabel). 뺌(세 방 프리팹에서도 지움). 막기 = 변마다 높이 3m `Blocker` 상자 + 모서리 = 합친 곡선 메시 `MeshCollider`(바닥 y −0.4 기준으로 3m까지 늘림). 조각은 변 · 모서리별로 합친 메시(`Art/Model/OfficeWalls`)로 바꾸고 지운다 — 이름 `OfficeWall_{묶음}`, 재질 M_Prop. 그날 만든 낮은 세트(`OfficeLow_`)는 M41-3에서 메시 · 코드 모두 삭제 — 방 벽은 `SiteWalls`가 걸린 변만 컷아웃. 열린 씬의 세 방을 회전 270(문 = 동쪽)으로 돌림(씬 저장은 사람이). 변마다 양 끝 늘림 조각 `cap_{변}_{쪽}`(모서리 안쪽 끝 ~ 칸 경계 − 바깥 벽 반두께 0.35)도 만들어 꺼 둔다. 막기 이름 = `Blocker_{묶음}` · `CornerCollider_{묶음}`.
- **그라데이션**: 벽 재질 = `M_OfficeWall`(`WallMaterial` — 없으면 M_Prop 복사 + `_WALL_GRADIENT`로 만듦). `Merge`가 합친 메시마다 `AddGradientHeights` — uv1 = ((정점 y − FloorY) × `OuterFaceTop` 7.39 / 벽 높이, 2 + 면 여부) → APC/Flat 합친 벽 형식이라 `SiteWalls` 전역 그라데이션(0 ~ 6.8m)을 바깥 벽과 같은 비율로 씀 `임시`. 면 여부 1 = 옆을 보는 면 중 팔레트 u < 0.1(벽 면 칸 u ≈ 0.05)만, 윗면 · 문틀(u 0.17)은 원래 색. 안 · 밖 양쪽 면. 기존 메시 51개 · 세 프리팹 벽 재질은 같은 함수로 한 번 적용(메뉴 다시 실행 안 함).
- **P4**: `Rooms`의 `p4`가 참인 방(2026-12-11부터 세 방 모두 — 사무실 · 인사 담당실도 옛 `Wall_L` 대신)은 `Assets/Prefabs/P4` 벽(`Wall` · `Wall_curve` · `Wall_door`)을 바깥 면 = 반 변 − `P4Inset` 0.35(4.65m, 타일 안쪽)에 세우고, `P4FloorArt`가 `FloorArt` 타일을 `Floor_inside`(방 모서리 칸은 `Floor_inside_curve`, 둥근 쪽 바깥)로 바꾸며, `StripFloor`의 `basic_`은 `Module_Empty` 대신 `Floor_store`. 재질 `M_P4Wall` · `M_P4`(`P4Material` — 원본 복사 + 팔레트 `background_pallet`). 그라데이션 면 = 팔레트 u ≈ `P4FaceU` 0.17(문틀 0.05). 모서리 `Wall_curve`는 옛 모델과 둥근 쪽이 반대라 `cornerYaw` 180°. 방 하나만 다시 구울 땐 `BuildPrefab(경로)`(메뉴는 세 방 모두 + 씬 회전).
- **여러 칸 방**: `Rooms`에 `Module_OfficeSuite`(이름 `사장실|사무실|인사 담당실`). 방 반 크기 = 모듈 `Size` × 칸 반 − 1m를 x · z 따로(`BuildRoom` · `BuildRoomFloor`가 `Vector2`), 문은 앞 가운데 하나, 이름 판은 `|`로 나눠 칸마다 `RoomSign_i`. 1칸 P4 방만 `P4Room` 메시를 같이 쓰고 여러 칸은 프리팹 이름(`Module_OfficeSuite_*`). `TurnSceneRooms`는 1칸 방만 돌림.
- **연결**: `SiteWalls.ShowOfficeWalls`가 이름 꼬리(side_X · corner_XY · cap_X_Y)로 켜고 끄고, 머리 `OfficeWall_`인 조각만 뚫음 — 이름 규칙을 바꾸면 둘 다 고칠 것.
- **바닥 구역** : `StripFloor`가 방 바닥을 타일 **가운데**(`bounds.center` — 피벗은 모서리라 반 칸 밀렸음) 기준 축마다 5구간(`Zone`: 띠 W · E / S · N, 가장자리 줄 L · R / D · U, 안쪽 0)으로 나눠 안쪽 8 × 8만 `FloorArt`에 두고 나머지 24구역을 `OfficeFloor_floor_{x}{z}` · `OfficeFloor_basic_{x}{z}`로 굽는다. 처음엔 띠만 basic. 글자는 대소문자만 다르면 안 됨 — 메시 파일 이름이 Windows에서 겹쳐 서로 덮어써 구역 절반이 빈 메시였다(처음 구움 → 같은 날 고침, 방 안 빠진 줄 · 바닥 틈). 옛 `Module_*_floor_N` · `basic_N` 등 메시 48개는 아무 데서도 안 쓰지만 아직 지우지 않음.
- **주의**: 이름이 `wall_`로 시작하면 `WallCutout` 스캔이 컷아웃 재질로 바꾼다 — 방 벽에 `wall_`을 쓰지 말 것.
- **주의**: 방별 벽 세트는 `Rooms` 표. 모서리 조각은 축 기준 대칭이라고 가정(안쪽 끝 = 직선 시작).
- **P4 Floors 메뉴** ((7) 사용자): `BuildP4Floors` — 부지 모듈(배경 · 사무실 방 3곳 빼고) `FloorArt` 타일을 `Floor_store`, `Module_Rest`만 `Floor_inside`로 바꿈(`PlaceTile` + 윗면을 FloorArt 로컬 0에). 이름 · 순서 그대로. `ModuleFloor` 칠하기 데이터는 옛 타일이라 [다시 깔기]하면 되돌아감(코드 `shortcut:`).

#### ObjectIconBaker
[Editor/ObjectIconBaker.cs](../Scripts/Editor/ObjectIconBaker.cs)

- **역할**: 메뉴 `APC > Objects > Bake Icons` — `ObjectCatalog` 프리팹마다 `PreviewRenderUtility`로 비스듬히 위(35°, −35°)에서 찍어 `Assets/Art/Icons/Objects/{id}.png`(256, 스프라이트)로 저장하고 목록 `icon`에 넣는다. 수량 글자(TMP)는 빼고 찍는다.
- **주의**: 정적 미리보기가 알파를 남기지 않아 바탕 = 카드 크림색(투명 아님, shortcut). 선반 · 상차 게이트(프리팹에 `Shelf` · `OutboundBay`)는 색마다 모양이 같아 오른쪽 아래에 색 점을 찍는다. 프리팹 모습을 바꾸면 다시 굽는다. 새 물류센터는 메뉴 `Bake Center Icons`(건물 표에 있는 것만, `Objects/Center/`). 아트 아이콘이 나오면 교체.

#### ApcTestTool
[Editor/ApcTestTool.cs](../Scripts/Editor/ApcTestTool.cs)

- **역할**: 메뉴 `APC > APC_Test Tool` — 팔레트 셰이딩 버퍼를 한 번에 만들고 원본과 비교한다.
- **동작**: 대상 = 재질이 전부 `Art/Model/Prop/Color_Pallet.png`를 쓰는 렌더러. 팔레트 PNG에서 칸 안쪽 색 900개를 모으고, 삼각형마다 회전한 면 법선으로 화면 면을 고른다(`Face`: 윗면 · 왼쪽 · 오른쪽, 아랫면은 오른쪽) → 원래 UV 칸마다 면별 칸 3개(`Palette.Tones`: 팔레트 32px 격자에서 원래 칸과 바로 붙은 8칸 중, 세 칸이 서로도 붙고 늘 다르게)로 UV0를 옮긴다(칸 중앙). 꼭짓점을 공유한 삼각형에서 UV가 섞여도 이웃 칸 사이라 중간 색 줄이 안 생긴다. 충돌(꼭짓점을 공유한 면들이 다른 칸을 원함)이 있는 렌더러는 **삼각형마다 꼭짓점을 나눈 사본**(`Flatten` → 버퍼 에셋 안 `{프리팹}_{i}_Flat`)으로 굽고 그 프리팹 `MeshFilter`를 사본으로 바꾼다(저금통이 삼각형 가운데서 색이 바뀌었음). 다시 굽을 때 이미 사본이면 그대로 쓴다. [전체 적용] = 버퍼 + 비교 씬, [게임 프리팹에 적용] = 원본 프리팹 재질 · `PaletteShade`.
- **꼭짓점 합치기**: 삼각형마다 나눈 평면 사본을 구운 뒤 `Weld`가 위치 · 노멀 · 원래 UV · 색 · 회전 4개 팔레트 UV가 모두 같은 꼭짓점을 하나로 합친다(삼각형 순서 그대로, 모습 같음). 지난번에 만든 평면 사본도 다시 나눠 합친다. 팔레트 렌더러 133개 꼭짓점 199,680 → 108,718. 비교 씬 재질은 `APC/Flat`(키워드 없음).
- **주의**: 둥근 모델(`RoundModels` — 나무 3종 · 화분)은 제외, 둥근 오브젝트를 새로 넣으면 목록에 더한다. 버퍼 에셋 대표 객체는 빈 메시(다시 쓰면 대표를 잃음), 같은 이름 하위 에셋을 다시 써서 참조가 유지된다. 비교 씬은 다시 만들 수 있다. 빛 값 `임시`.

#### AndroidBuilds
[Editor/AndroidBuilds.cs](../Scripts/Editor/AndroidBuilds.cs)

- **역할**: 메뉴 `APC > Build > Android — Game + Tycoon (APK 2개)` — Game 씬 · TycoonTest 씬을 따로 빌드해 한 기기에 같이 설치할 수 있게. 디버그 창 · 성능 패널을 빌드에서 빼던 `StripDebugInBuild` 삭제 — 빌드에도 DEBUG · CHEAT · PERF가 들어간다(DebugMenu `releaseBuild` 켬, 출시 전에 끔).
- **동작**: 메뉴는 바로 끝나고 다음 에디터 틱(`delayCall`)에 빌드. Game = 지금 패키지 ID · 이름 그대로, Tycoon = ID + `.tycoon` · 이름 + ` Tycoon`. 씬은 빌드 설정 목록과 상관없이 하나씩 넘긴다. 끝나면 ID · 이름을 되돌린다. 결과 `Builds/Android/APC_Game.apk` · `APC_Tycoon.apk`(git 제외), 콘솔 `[AndroidBuilds]` 줄. 메뉴 `APC > Build > Android — GameVertical` = GameVertical 씬 하나만 `APC_Vertical.apk`(ID + `.vertical`, 이름 + ` Vertical`).
- **Windows 측정 빌드**: 메뉴 `APC > Build > Windows — RenderingTest (Development)` = RenderingTest 씬 하나만 Windows 64 Development(렌더 카운터가 나오게) → `Builds/Windows/RenderingTest/APC_RenderingTest.exe`. 에디터 탓인지 가르는 용도 — 실행 인수 · F5는 `RenderingProbe` 항목.
- **주의**: 메뉴를 스크립트 컴파일 · 다시 불러오기 도중에 부르면 `delayCall` 예약이 사라져 빌드가 안 돈다(콘솔에 `[AndroidBuilds]` 줄이 안 나옴) → 끝난 뒤 다시 부른다. TycoonTest 씬은 커밋하지 않으므로 먼저 `APC > Test > Build Tycoon 15x15`로 만든다(Game 씬을 복사하므로 Game의 UI가 그대로 들어간다). 활성 대상이 Android가 아니면 처음 한 번 전환 · 재임포트로 오래 걸린다(Game 515초, Tycoon 85초, APK 각 약 56MB).

#### PerfCompareBuilds
[Editor/PerfCompareBuilds.cs](../Scripts/Editor/PerfCompareBuilds.cs)

- **역할**: 원본(`f887c089`) 대 리팩터링 사본 기기 성능 비교용 Android APK. 메뉴 `APC > Build > Android — 성능 비교 · 릴리즈` · `… · 개발 (GC · 드로우콜 값)`, 명령줄 `-executeMethod APC.EditorTools.PerfCompareBuilds.BatchRelease` · `BatchDevelopment`.
- **동작**: Game 씬 하나(명령줄에 `-newgame`을 붙이면 NewGame). 패키지 ID + `.refactor`(개발 빌드는 + `.dev`), 이름 `APC Refactor`(` Dev`) — 원본 앱 · 서로와 따로 설치되고 세이브도 따로. 서명은 디버그 키(키스토어 암호 없이), App Bundle 끔. 끝나면 ID · 이름 · 서명 설정을 되돌린다. 결과 `Builds/Android/Perf/APC_Refactor_{Release|Dev}.apk`, 콘솔 `[PerfCompareBuilds]`.
- **HUD**: 씬에서 꺼져 있는 `PerformanceHUD`를 같은 파일의 `PerfCompareEnableHud`(`IProcessSceneWithReport`)가 이 빌드의 씬 사본에서만 켠다 (`Building` 플래그). `Game.unity` · 다른 빌드는 그대로
- **연결**: 원본 쪽은 `D:\Git\APC_base`(APC_proto의 `f887c089` git worktree)에 같은 파일을 두고 상수 두 줄만 다름(`.base` · `Base`).
- **주의**: 디버그 키 서명이라 스토어 배포 불가. 원본 앱(같은 기본 ID)과 서명이 달라 덮어 설치되지 않는다.

| 메뉴 | 스크립트 | 하는 일 |
|---|---|---|
| `APC > Art > Background Layout` | [BackgroundLayoutWindow](../Scripts/Editor/BackgroundLayoutWindow.cs) | 배경 모듈 배치 격자 창. `SiteLayout.background`를 칸 클릭으로 고친다(놓기 · 돌리기 · 지우기, 부지 바깥 칸 수 조절), 씬 미리보기 `[BackgroundPreview]`(DontSave, Play · 창 닫기 때 지움) |
| `APC > Setup > Build Site` | [SiteBuilder](../Scripts/Editor/SiteBuilder.cs) | `Site` 오브젝트를 지우고 config대로 다시 만든다: 프리팹 확인 → 빈 모듈 참조 채우기 → Ground(네비메시 제외) · NavMeshSurface · Logistics(Warehouse · ContractService · OrderService · StaffService) → 시작 모듈 인스턴스 + SiteUnlocker → HUD(레벨 · 현금 · 레벨업 배너 + 색종이 · (옛 주문서 큐는 지움) · 책상 창(고용 · 배치 · 업그레이드 · 모듈 탭) · 정산 팝업 · 현금 아이콘 층 `CashFly`, 자식은 꺼진 채 저장 + `UiBootstrap`) → 플레이어 위치 + CashCollector → 씬 저장 |
| `APC > Test > Build Tycoon 15x15 (TycoonTest 씬 덮어쓰기)` | [TycoonTestBuilder](../Scripts/Editor/TycoonTestBuilder.cs) | 타이쿤 시험. 데이터 복사본 `Assets/Data/Tycoon/*_Tycoon`(GameDatabase · SiteLayout · LogisticsConfig · LevelTable · ControlsConfig — 빌드마다 원본 내용으로 다시 채움, 원본 안 바꿈)에 **15 × 15 배치**(옛 8 × 8 — 한 변 = `Size`. 1열 하차장 15, 회전 0, 15열 상차장 15, 회전 180, 2열 = 사무실, 인사 담당실, 사장실 + 스캔 12, 가운데 = 보관 A~D 대각선 섞기 180칸, 하나만 id `StoreD`), 주차 칸 배경, 트럭 간격 2초 · 줄 75, 카메라 최대 거리 225, 장 = 같은 크기 5개(장 수 = 최대 레벨), 넘침 터짐 끔(`overflowBurstDelay` · `shelfBurstRollInterval` 1e9) → `Game.unity`를 `TycoonTest.unity`로 복사 → GameManager 데이터 교체, `StartSequence` · `SiteExpansion` · `TutorialGuide` · `GameSave`(사용자 세이브를 안 건드리게) 제거, 모듈 225개 배치, 대기 줄(부지 아래, 남쪽으로) · 바닥(줄 끝까지) · 플레이어 자리, `TycoonTest` · 성능 패널(`PerformanceHUD`) 추가 → 저장 |
| `APC > Test > 글자 밀어내기 자가 점검` | [LabelSpreadSelfTest](../Scripts/Editor/LabelSpreadSelfTest.cs) | 용량 글자 밀어내기(`Billboard.Separate`) 점검 |
| `APC > 측정 > 상자 부하` | [CargoStressMeasure](../Scripts/Editor/CargoStressMeasure.cs) | Play 중에만. `DebugBlockSave` 켜고 프레임 제한 풀고 진열대는 용량 85% · 켜진 보관소는 가득 채움(프레임당 100개) → 10초 쉬고 10초 측정. 프레임 · 스크립트 · GC · Draw Calls 평균/p99와 상자 · Cargo GameObject · MeshRenderer · Transform 수를 콘솔과 `SessionState "APC.CargoStress"`에 |
| `APC > Test > Nav Benchmark (A* vs NavMesh)` | [NavBenchmarkMenu](../Scripts/Editor/NavBenchmarkMenu.cs) | TycoonTest 씬에서 Play를 시작하고 `NavBenchmark`를 붙임 (씬 파일 안 고침). Deep Profile이 켜져 있으면 측정 동안 끄고 Play가 끝나면 다시 켬. 약 7분, 콘솔 `[NavBench] 끝` |
| `APC > Module > New Module...` | [ModuleFactory](../Scripts/Editor/ModuleFactory.cs) (`ModuleCreatorWindow`) | 빈 n × m 모듈 틀을 `Assets/Prefabs/Modules/Module_이름.prefab`으로 만든다 |
| `APC > Art > Build Test Module` | [ArtModuleBuilder](../Scripts/Editor/ArtModuleBuilder.cs) | 아트 시험용 빈 모듈 `Assets/Prefabs/Modules/Test/Module_ArtTest.prefab`: 바닥 `floor1_basic.fbx` 10 × 10장(1장 = 1m, 메시 실제 크기를 재서 맞춤) + 공용 재질 `M_Prop`(`Color_Pallet.png`). 바닥 충돌체는 그대로 두고 큐브 렌더러만 끔. 게임 배치(SiteLayout)에는 안 들어감 |
| `APC > Art > Apply Character Models` | [CharacterArt](../Scripts/Editor/CharacterArt.cs) | 캐릭터 모델 적용: 애니 idle · walk · carry · pull 반복 켜기, 모델 아바타 생성, 재질 `M_Char_모델`(`*_P.psd`, 없으면 부위별 `M_Char_모델_body · _head` — 메시 top · bottom = `_body.psd` / 나머지 `_head.psd`. 같은 이름 `.tga`는 색 없는 마스크라 안 씀), 컨트롤러 `Ani/Character.controller`. 씬 Player에 모델 + `CharacterAnimator`(임시 몸통 렌더러는 끔, 스택 높이 1.6) → 씬 저장, 알바 프리팹 다시 만들기(`StaffWorkerPrefab`). 플레이어 = `player_SBS2`, 기본 알바(`Workers[0]`, `StaffWorker.models[0]`) = `worker_uniformT2`. 옛 `player` · `player_SBS` · `uniformT` 모델 · 텍스처 · 재질 삭제. **StaffWorker를 덮어쓰므로 쓰지 않는다** (코스튬 macaron2 · oceansunfish · takoyaki가 프리팹에만 있음): 모델만 바꿀 땐 `Model` 아래 해당 자식만 갈아 끼운다 |
| `APC > Art > Bake UI Font (Cafe24)` | [UiFontBaker](../Scripts/Editor/UiFontBaker.cs) | 코드 · 씬 · 프리팹 · 데이터에 나오는 글자를 Cafe24 정적 아틀라스에 굽는다 (TechStack 5.6) |
| `APC > Art > Bake Worker Animations` | [BoneSkinBaker](../Scripts/Editor/BoneSkinBaker.cs) | 알바 · 역원 모델 14종의 동작 11개를 `Data/BoneSkinSet.asset`에 굽고 `GameDatabase`에 연결한다 (약 1초). 모델 · 애니를 바꾸면 다시 |
| `APC > Art > Group Module Children` | [ModuleGrouping](../Scripts/Editor/ModuleGrouping.cs) | 하차 · 상차 · 반품 모듈 프리팹의 `Content` 자식을 기능 묶음(`TruckDock` · `UnloadSpace` · `ReturnShelf` · `RepackOutputArea`) 빈 부모로 모은다 (월드 위치 그대로, 여러 번 실행해도 같음) |
| `APC > Art > Add Module Floor` | [ModuleFloorEditor](../Scripts/Editor/ModuleFloorEditor.cs) | 모든 모듈 프리팹에 `ModuleFloor`를 붙인다. 바닥은 모듈 프리팹 루트 인스펙터에서 칠한다 (TechStack 참고) |
| `APC > Art > Build Fur Shells (고른 모델)` | [FurShellBuilder](../Scripts/Editor/FurShellBuilder.cs) | 고른 fbx의 정점 색 G 면으로 털 층 메시 `{이름}_Fur.asset`을 만든다(덮어씀) |
| `APC > Art > Log Prop Sizes` | [ArtModuleBuilder](../Scripts/Editor/ArtModuleBuilder.cs) | `Art/Model/Prop` fbx마다 실제 크기(m)와 import `globalScale`을 콘솔에 찍는다 (스케일 통일 기준) |
| `APC > Module > Rebuild Standard Modules` | [StandardModules](../Scripts/Editor/StandardModules.cs) | 기본 모듈 12종(빈 공간 `Module_Empty` · 쓰레기장 `Module_Trash` 포함)을 코드 기준으로 **덮어써서** 다시 만든다 (사무실도 덮어씀) |

#### BuildKit
[Editor/BuildKit.cs](../Scripts/Editor/BuildKit.cs)

- **역할**: 에디터 생성 코드가 같이 쓰는 도우미.

  | 함수 | 용도 |

  |---|---|

  | `Mat(name, color)` | `Assets/Art/Materials`에 URP Lit 재질을 만들거나 불러옴 |

  | `Cube(...)` | 박스 생성 (기본은 충돌체 제거) |

  | `Zone<T>(...)` | 존 + 바닥 판 + 바닥 글자를 한 번에 생성 |

  | `GaugeRing(zone, parent)` | 게이지 존 바닥 원형 게이지 |

  | `BillboardLabel` / `FlatLabel` | 카메라를 보는 글자 / 바닥에 눕힌 글자 (외곽선 재질 공유). 둘 다 TMP를 돌려준다 |

  | `ParticleMat(name)` | URP Particles/Unlit 재질 (색종이 등) |

  | `UIRect` · `UIImage` · `UIText` · `BuiltinSprite` | uGUI 생성 |

  | `SetRef` · `SetInt` · `SetList` | `[SerializeField]` private 필드에 값 넣기 (SerializedObject) |

  | `Database`, `TitleFont`, `BodyFont`, `DestroyIfExists` | 에셋 · 씬 정리 |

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

#### ToyLookCompareBuilder
[Editor/ToyLookCompareBuilder.cs](../Scripts/Editor/ToyLookCompareBuilder.cs)

- **역할**: 장난감 재질 톤 3종 비교 씬 `Lab/ToyLook/ToyLook_Compare.unity`를 만든다(GDD 14.1 · 17 #15). 메뉴 `APC/Lab/Build ToyLook Compare`.
- **동작**: 공 5색 줄 + 소품 프리팹 9종을 세 열(Soft · Mid · Vivid)로 놓고, `APC/MatCapToon` 재질을 `M_Toy_Soft` / `M_Toy_Vivid`의 Material Variant(색 · 팔레트만 덮어씀)로 바꾼다. Mid = Soft + `M_Ball0~4` · `M_Tape`만 Vivid. 변형 재질은 `Lab/ToyLook/compare/`.
- **중간 톤 적용**: 메뉴 `APC/Lab/Apply ToyLook Mid To All MatCapToon`(`ApplyMid`) — 프로젝트의 `APC/MatCapToon` 재질(.mat)을 전부 같은 방식의 변형으로 바꾼다. 팔레트 · 색 · `_Cull` · `_WALL_CUTOUT`만 남긴다. 2026-12-21에 60개 적용(`Game` · `NewGame` 공용).
- **연결**: 톤 값은 `Art/Materials/Toy/M_Toy_Soft` · `M_Toy_Vivid`만 고치면 게임 재질 · 비교 씬이 따라간다.
- **주의**: 다시 누르면 씬 · `compare/` 폴더를 지우고 새로 만든다. 복사본의 게임 스크립트는 뺀다(그림만). `M_Tape`는 흰색이고 색은 게임 중에 입혀져 이 씬에선 톤 차이가 안 보인다.

#### 자가 점검 — FullMapSelfTest · RailSelfTest · SaveColumnsSelfTest · TrainCargoCheck
[Editor/FullMapSelfTest.cs](../Scripts/Editor/FullMapSelfTest.cs) · [Editor/RailSelfTest.cs](../Scripts/Editor/RailSelfTest.cs) · [Editor/SaveColumnsSelfTest.cs](../Scripts/Editor/SaveColumnsSelfTest.cs) · [Editor/TrainCargoCheck.cs](../Scripts/Editor/TrainCargoCheck.cs)

- **역할**: 메뉴 점검 — `APC/Test/전체 맵 자가 점검` · `레일 자가 점검` · `기차 상자 수 점검`, `APC/Server/세이브 컬럼 자가 점검`. 성공은 `통과`, 실패는 줄마다 에러.
  - `FullMapSelfTest` = 전체 맵 칸이 열리는 단계 · 상하차 상한.
  - `RailSelfTest` = 레일 고리 길이 · 이어짐 · 못 만드는 모양.
  - `SaveColumnsSelfTest` = 견본 세이브를 컬럼으로 나눴다 서버가 돌려주는 꼴(뒤끝 = 전부 글자, Firestore = long)로 다시 합쳐 같은지.
  - `TrainCargoCheck` (Play, 전체 맵, 약 30초) = 레일 바꾸기 10번 · 역 옮기기 5번 · 역 빼기 1번 동안 상자가 사라지거나 늘지 않는지.
- **연결**: `TrainCargoCheck`는 실행 중 씬 서비스를 `DebugServices`로 꺼낸다. 그 밖의 점검 메뉴는 `ApcTestTool` · `VfxPoolSelfTest` · `NavSelfTest`.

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

- **역할**: 성 맵 에디터 도구 (R15). `CastleBuilder` = 메뉴 `APC/Art/Build Castle`, 성 모델 3단계를 코드로 만든다(`Art/Castle/` · `Landmark_Castle.prefab`, 크기 `Sizes` · 충돌체 `bodies`). `CenterPropBuilder` = `APC/Art/Build Center Props`, 임시 모형(`Prefabs/Center/`, 실제 모델이 온 젠가 · 크레인 · 작업대는 뺌)과 오브젝트 목록 줄을 만든다. `CenterSiteBaker` = `APC/Setup/Bake Center Site`, `CenterLevel.csv`로 `SiteLayout_Castle`을 맞추고 열린 `NewGame`에 레벨 1 땅 · 사장실 방 · 시작 세트를 깐다. `MiniMapIconBaker` = 미니맵 아이콘 굽기. `CastleFlowProbe` = 메뉴 `APC/Test/성 물류 측정 (4배속 5분)` · `성 물류 훑어보기 (4배속 1분)` · `성 물류 적은 인원 (…)` — Play 중 [최종 형태]를 만들고 출고 · 밀림을 잰다.
- **기차역 건물** ([Editor/CastleBuilder.Station.cs](../Scripts/Editor/CastleBuilder.Station.cs), 2026-12-28): 메뉴 `APC/Art/Build Station` = 노란 판자집 · 줄무늬 차양 대기소 · 앞 선로가 있는 역 건물 모델을 굽는다. 도형 · 저장은 성과 같이 쓰고 색은 역 팔레트 32칸, 재질은 `M_Toon`의 변형(`APC/Toon`). 프리팹 `Station_Building`이 이미 있으면 메시 · 재질만 바꾼다(지금 쓰는 곳 없음 — `Landmark_Train`은 `P6/Train Station`을 쓴다). 게임 기능은 `TrainLandmark` 쪽에만 있다.
- **연결**: 서비스는 `DebugServices.Get<T>()`, 목록은 `Registry<T>`(R15 — 원본 `Instance` · `All`). 상자 수는 `SharedStorage.Stored`.
- **주의**: 표(`CenterLevel.csv` · `CenterMap.Start`)를 고치면 다시 굽고 `APC/Test/전체 맵 자가 점검`.

## 13. 테스트

`Assets/Tests/EditMode` (어셈블리 `APC.Tests`, Rules · Data · Game · UI · Debug 참조, 에디터 전용). Test Runner → EditMode, 또는 배치 모드 `-runTests -testPlatform EditMode`.

| 파일 | 보는 것 |
|---|---|
| `RulesTests` | 순수 계산 — 가격 · 가중치 무작위 · 레벨 표 · 오프라인 공식 |
| `FixtureTests` | 기준선 파일 — `Fixtures/price_of.csv`(오브젝트 가격 1 ~ 10번째) · `save_final_form.json`(최종 형태 세이브) |
| `SaveMigrationTests` | 세이브 버전 올리기 (`save_v2.json` 그대로 · 개발판 12 → 2 · 옛 버전은 너무 옛것) |
| `CargoMaterialTests` | 상자 모델 재질이 GPU 인스턴싱을 켰는지 |
| `NumberTextTests` | 문자열 없는 숫자 글자가 `ToString("N0")`와 같은지 |
| `TickerTests` | `Ticker` 드나들기 · 순서 · 예외 |
| `FlowFieldTests` | `FlowField` 길이가 A*와 같음 · 막힌 섬 · 닫힌 방, `NavCrowd.SetFlow`가 자기 자리에 정확히 섬 · 벽 뒤면 `Strayed` |
| `CenterConfigTests` | 새 물류센터 표(`CenterBuilding` · `CenterLevel`) — 오류 0, 열리는 차례, 시작 돈으로 첫 선반까지. 건물마다 크기 배율 · 모델이 있는지 |
| `CenterLayoutTests` | 가득 찬 배치표(`CenterLayout.csv`) — 겹침 · 땅 밖 · 범위 · 기찻길 |
| `CenterMoveTests` | 땅을 넓힐 때 옮길 자리(`CenterMove`) — 무작위 배치 150개, 겹침 · 땅 밖 · 범위 밖 0 |
| `FinalFormTests` | **Explicit** (Category `FinalForm`) — `NewGame`을 Play로 열어 구간 7 · 9 · 12 · 13 · 14로 건너뛰고 센터 레벨 · 돈 · 배치 규칙 · 알바 자리 · 에러 0, 14는 배치표와 개수까지. 세이브를 안 건드린다 |
| `OldGameSaveTests` | **Explicit** (Category `OldGameSave`) — 옛 `Game`의 [최종 형태] → 저장 → 다시 열기. **세이브를 덮는다** |
| `SceneSmokeTests` | **Explicit** (Category `SceneSmoke`) — 씬 5개(`Game` · `NewGame` · `NewGame_Teams` · `ToyLook_Test` · `TycoonTest`)를 10초씩 Play, 에러 · 예외 로그 0 |

- Explicit 테스트는 Play를 돌리므로 따로 고른 때만 돈다. `Game` 씬을 여는 것(`SceneSmokeTests` · `OldGameSaveTests`)은 **사용자 세이브를 덮어쓴다** — 세이브 폴더(`%USERPROFILE%/AppData/LocalLow/DefaultCompany/<제품>`)와 PlayerPrefs를 백업한 뒤 돌린다.
- 에러는 `[InitializeOnLoadMethod]` 훅이 `SessionState`에 모은다 — Play 진입 때 도메인이 다시 읽혀도 남게.
- Play가 필요한 점검은 메뉴 자가 점검([12장](#12-apceditor--에디터-도구))에 있다.

---

## 14. 자주 하는 작업

### 14.1 새 운반 존 만들기

예: `ShelfZone` · `StorageZone`(받기 + 주기), `TruckLoadZone`(받기만), `TruckPickupZone`(주기만).

1. `CargoZone`을 상속한다.
2. 받는 존이면 `CanReceive` + `Receive`, 주는 존이면 `TryGive`를 구현한다.
3. **`CargoOrigin` 규칙을 지킨다**: 받을 때 Origin을 확인하고, 내보낼 때 Origin을 바꾼다 ([3.2](#32-상자가-흘러가는-길)).
4. 프리팹에 놓을 때는 `BuildKit.Zone<T>`를 쓰거나, 직접 놓고 `size`와 바닥 `Renderer`를 연결한다. 다른 존과 겹치지 않게 한다.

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
4. 바닥 원형 게이지가 필요하면 `BuildKit.GaugeRing`.

`ContractPC` · `RailDrawZone`이 따라 하기 좋은 예다. 화면을 여는 존은 UI를 직접 부르지 않고 포트(`IDeskScreen` · `IRailDrawing`)로 연다.

### 14.3 새 모듈 추가

TechStack 5.7 "새 모듈 추가 절차"를 따른다. 요약: New Module 생성 → 프리팹의 `Content`에 내용 → `SiteLayout`에 배치 추가 → Build Site.

모듈 안의 스크립트는 **씬 오브젝트를 직접 참조하지 않는다** — 씬 서비스는 `[Inject]`로 받고, 같은 종류 목록이 필요하면 `Registry<T>`에 등록한다 ([2.3](#23-받는-법) · [2.4](#24-목록과-틱--정적-all--update-대신)). 모듈은 실행 중 `Spawn.Instantiate`로 생기므로 Awake부터 주입값을 쓸 수 있다.

### 14.4 새 설정값 추가

- **기존 테이블에 추가**: 해당 config에 `[SerializeField, Tooltip("...")]` 필드 + 읽기 전용 프로퍼티. 기존 에셋에는 기본값이 들어간다.
- **새 테이블 추가**: ScriptableObject 작성 → `GameDatabase`에 필드 · 프로퍼티 · `Validate` 항목 추가 → 에셋을 `Assets/Data`에 만들어 `GameDatabase`에 연결.
- **씬마다 DB가 다르다**: `Game` = `GameDatabase`, `NewGame` = `Castle/GameDatabase_Castle`, `NewGame_Teams` = `Full/GameDatabase_Full`, 캡슐 = `GameDatabase_Capsule`, 타이쿤 = `Tycoon/GameDatabase_Tycoon`. 새 테이블은 다섯 DB 모두에 연결한다 — 빠지면 `GameManager.Validate`가 실패해 GameManager가 꺼진다.

### 14.5 새 씬 서비스 추가

1. 씬에 하나뿐인 `MonoBehaviour`를 만든다 (정적 `Instance` 없이).
2. `App/GameLifetimeScope.Configure`에 `Scene<새서비스>(builder);` 한 줄.
3. 받는 쪽은 `[Inject] 새서비스 새서비스;` — 그 씬에 없으면 null이므로 null일 때 동작을 정한다.
4. 아래 층(Game)이 위 층(UI) 것을 불러야 하면 Game에 인터페이스를 두고 `builder.Register<IPort>(r => r.Resolve<UI구현>, Lifetime.Scoped)` ([2.5](#25-포트--아래-층이-위-층을-부를-때)).

씬 오브젝트가 아닌 상태 객체(목록 · 캐시)는 `builder.Register<T>(Lifetime.Scoped)` — 씬이 닫히면 같이 사라져 정적 비우기가 필요 없다.

### 14.6 새 프로토타입 기능

1. 기능 컴포넌트를 프로토타입 씬에 놓는다.
2. `App/Prototypes.RegisterNone`에 null 등록(다른 씬용), 그 씬 스코프(`FullMapLifetimeScope` 등) `ConfigurePrototypes`에 `Scene<T>`.
3. 게임 코드는 `[Inject] T t`가 null인지로 가른다 — `Game` 씬 동작을 바꾸지 않는다.
4. 새 씬이면 `GameLifetimeScope`를 물려받은 스코프를 만들어 씬 맨 위 오브젝트에 붙이고, `SceneSmokeTests` 목록에 씬을 더한다.

### 14.7 손으로 확인

- Play 후 F1 → 디버그 메뉴로 현금 · 레벨 · 배속 · 주문 추가 · 모듈 해금 · [최종 형태].
- 한 사이클: 컴퓨터에서 회사 입고 시작 → 하차장 트럭에서 꺼내기 → 팔레트 둘레(내려놓고 바로 집기) → 선반 둘레 → (출고 트럭 도착 후) 선반 둘레에서 집기 → 상차장 상차 존 → 트럭 출발 · 돈.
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

# 앙팡물류센터 — 스크립트 위키



이 문서는 **코드를 처음 보는 사람**을 위한 안내서다. 각 스크립트가 맡은 일, 동작 방식, 다른 스크립트와의 연결, 고칠 때 주의할 점을 적는다.



| 문서 | 내용 |

|---|---|

| [GDD.md](GDD.md) | 게임 규칙 · 수치 (무엇을 만드는가) |

| [TechStack.md](TechStack.md) | 패키지 · 사용 규칙 (어떤 도구를 어떻게 쓰는가) |

| [CheckList.md](CheckList.md) | 마일스톤별 작업 진행 |

| **Wiki.md (이 문서)** | 스크립트 구조 · 동작 (코드가 어떻게 움직이는가) |



> **갱신 규칙** — 스크립트를 추가 · 삭제하거나 역할이 바뀌면 **같은 커밋에서** 이 문서를 고친다.

> 새 항목은 맨 아래 [항목 양식](#항목-양식)을 따른다.



---



## 목차



1. [한눈에 보기](#1-한눈에-보기)

2. [공통 패턴](#2-공통-패턴)

3. [주요 흐름](#3-주요-흐름)

4. [스크립트별 설명](#4-스크립트별-설명)

   - [Core](#41-core--게임-상태)

   - [Data](#42-data--설정-에셋)

   - [Controls · Cameras · Characters](#43-controls--cameras--characters--조작)

   - [Interaction](#44-interaction--상호작용-존)

   - [Logistics](#45-logistics--물류)

   - [Staff](#45b-staff--알바)

   - [Contracts](#46-contracts--계약)

   - [Orders](#47-orders--주문)

   - [Site](#48-site--부지-모듈)

   - [UI](#49-ui)

   - [BrokeCash](#49c-brokecash--정산-저금통-깨기-rd)

   - [Debugging](#410-debugging)

   - [Editor](#411-editor--에디터-도구)

5. [자주 하는 작업](#5-자주-하는-작업)

6. [항목 양식](#항목-양식)



---



## 1. 한눈에 보기



모든 코드는 `Assets/Scripts/` 아래에 있고, 폴더 이름이 곧 네임스페이스다 (`APC.<폴더>`, Editor만 `APC.EditorTools`).



| 폴더 | 하는 일 |

|---|---|

| `Core` | 게임 상태 · 시간 정지 · 현금 · 레벨. 모든 시스템의 출발점인 `GameManager` |

| `Data` | 밸런스 수치를 담는 ScriptableObject. 진입점은 `GameDatabase` 하나 |

| `Controls` | 터치/마우스 입력, 플로팅 조이스틱 |

| `Cameras` | 쿼터뷰 카메라 (추적 · 자유 모드) |

| `Characters` | 플레이어 이동과 초기 설정 |

| `Interaction` | 바닥 존 상호작용의 틀 (운반 존 · 게이지 존 · 작업 슬롯) |

| `Logistics` | 화물, 운반 스택, 입고 · 출고 트럭, 보관소, 선반, 현금 존 |

| `Staff` | 알바 (작업 상태 머신 · 스탯 · 명단 · 생성) |

| `Contracts` | 회사 계약 |

| `Orders` | 주문 데이터 · 주문 큐 · 수요 계산 · 교착 방지 가중치 |

| `Economy` | 파트 타이머 · 파트 종료 정산 · 사무실 투명 저금통 |

| `BrokeCash` | 정산 저금통 깨기 연출 R&D (DOTween · 2D 스켈레톤 비교용, 별도 씬 `BrokeCashScene`). 아직 게임 흐름에 연결 안 됨 |

| `Site` | 부지 격자와 모듈 해금 |

| `Navigation` | 방 단위 2층 A* 길찾기 코어 (2026-11-24, 측정용 · 알파 후보). 어셈블리 `APC.Navigation` — 게임 코드를 참조하지 않는다 |

| `UI` | 팝업, 월드 글자 정렬, HUD 초기화 (`UiBootstrap`) |

| `Offline` | 오프라인 수익 — 종료 상태 저장 · 복귀 정산 (GDD 9.7, 방식 1 · 2) |
| `Rules` (`APC.Rules`, 2026-12-18 R1-2) | Unity를 안 쓰는 순수 계산 — 가격 · 가중치 무작위 · 레벨 표 · 오프라인 공식. 테스트 `APC.Tests`가 이것만 부른다 (4.8c) |
| `Server` | 서버 연결 — 뒤끝(메인) · Firebase(서브) 구현을 `ServerConfig`로 바꿔 끼움 (`ServerService`, 씬에 두지 않고 스스로 생김) |
| `Debugging` | 치트 메뉴 (에디터 · 개발 빌드 전용) |

| `Editor` | 씬 · 프리팹 · 데이터 자동 생성 메뉴 (빌드에 포함 안 됨) |

| `Assets/Lab/LightBaking` (실험, `APC.Lab`) | 라이트 베이킹 실험실 — 부지 굽기 실험 씬 · 프리팹 라이트맵. 게임 흐름에 연결 안 됨 (4.12) |
| `Assets/Tests` (`APC.Tests`, 2026-12-18 R1-1) | EditMode 테스트 (`EditMode/`) · 기준선 파일 (`Fixtures/` — `price_of.csv` · `save_final_form.json`, R0-3). 빌드에 안 들어감 |



**어셈블리 (2026-12-21 R5)** — 층을 거꾸로 참조하면 컴파일 에러. 화살표 = "참조한다"

| 어셈블리 | 폴더 | 참조 |
|---|---|---|
| `APC.Rules` | `Rules` | 없음 (`noEngineReferences`). 순수 계산 + Services 포트(`Rules/Ports`) |
| `APC.Data` | `Data` | 없음 (CSVSystem · DOTween만) |
| `APC.Navigation` | `Navigation` | 없음 |
| `APC.Game` | `Core`(asmdef) + asmref: `Site` · `Logistics` · `Staff` · `Orders` · `Economy` · `Contracts` · `Interaction` · `Characters` · `Cameras` · `Controls` · `Visuals` · `Offline` · `BrokeCash` | Rules · Data · Navigation |
| `APC.UI` | `UI` | Game · Rules · Data |
| `APC.Services` | `Server`(asmdef) + asmref `Ads` | Rules · Data (게임 코드를 모름 — Rules 포트를 구현) |
| `APC.Debug` | `Debugging` | Game · UI |
| `APC.App` | `App` | 전부 — 컴포지션 루트(`ProjectLifetimeScope` · `GameLifetimeScope`)만 |
| `APC.Editor` | `Editor` | 전부 (에디터 전용) |

```
App ─→ UI ─→ Game ─→ Rules
 │      Debug ─┘  └─→ Data · Navigation
 └─→ Services ─→ Rules · Data
Editor ─→ 전부
```

**끊은 역참조 (R5-2)** — 아래 층이 위 층을 부르던 곳

| 옛 참조 | 지금 |
|---|---|
| Data → Logistics · Site (`CargoGridLayout` · `SiteModule`) | 두 형을 Data로 옮김 (`APC.Data`) |
| Game → Services (`ServerService` · `Metrics` 정적, `AdService`) | Rules 포트 `ISaveStore` · `IServerClock` · `IMetrics` · `IAds`를 주입 — 구현은 루트(`ProjectLifetimeScope`)가 등록 |
| Game → UI (`ToastQueue.Show`) | 씬 서비스 `Core/Toasts`에 넣고, 화면 `UI/ToastQueue`가 꺼내 보여 줌 |
| Game → UI (`TutorialGuide` 정적 안내 목록 · `Guiding`) | 씬 서비스 `Core/TutorialProgress` |
| Game → UI (`StaffInfoSheet.Show`) | 씬 서비스 `Staff/StaffTaps` 이벤트 → `StaffInfoSheet`가 받음 |
| Game → UI (`ContractPopup.Open`, `ContractPopup.Desk`) | 인터페이스 `Contracts/IDeskScreen` + `Desk` enum (구현 `ContractPopup`) |
| Game → UI (`Billboard` · `LabelSpread` · `FloatingNotice` · `CashFlyEffect`) | 월드 표시라 Visuals로 옮김 |
| Game → UI (`HireCard.RoleName`) | `Data/StaffRules.RoleName` |
| Game → Debug (`FrameLimit`, `DebugMenu.ContainsScreenPoint`) | `FrameLimit` → Core, `UiHitTest.AddArea`에 Debug가 스스로 등록 |
| Core → 컨테이너 (`GameLifetimeScope` · `ProjectLifetimeScope`) | `App` 층으로 (`Spawn.Bind` · `Unbind`) |

**씬 구성** (`Assets/Scenes/Game.unity`)



| 오브젝트 | 붙은 스크립트 | 만든 곳 |

|---|---|---|

| `GameManager` | GameManager | M0 Setup |

| `DebugMenu` | DebugMenu | M0 Setup |

| `Main Camera` | CameraRig | M1 |

| `Player` | PlayerMover, PlayerSetup, Interactor, CarryStack, CarryMaxIndicator, CashCollector | M1 · M2 · Build Site |

| `CargoPool` | CargoPool | M2 |

| `HUD Canvas` | UiBootstrap, 자식 `Joystick`(FloatingJoystick), `CameraButton`(CameraModeButton) | M0 · M1 · M6 |

| └ `LevelHud` · `CashHud` · `PartClock` · `LevelUpBanner` · `GuideArrow` · `ContractPopup` · `SettlementPopup` | LevelView · CashView · PartClockView · LevelUpBanner · GuideArrow · ContractPopup · SettlementPopup | Build Site (지우고 다시 만듦, 꺼진 채 저장 → UiBootstrap이 켬) |

| └ `CameraButton` | CameraModeButton (글자는 Build Site가 TMP로 바꿈) | M1 · Build Site |

| └ Player 자식 `LevelUpConfetti` | ParticleSystem (레벨업 색종이) | Build Site |

| `Site` | NavMeshSurface(측정용) + 아래 참고 | **Build Site** (지우고 다시 만듦) |

| └ `Ground` | 초록 바닥 (임시 — 모듈 바닥으로 충분해지면 삭제 예정). NavMeshModifier로 네비메시에서 제외 | Build Site |

| └ `Logistics` | Warehouse, ContractService, OrderService, PartService, StaffService | Build Site |

| └ `SiteGrid` | SiteGrid, SiteUnlocker, StartSequence(M16-5, 시작 모듈을 꺼 두고 발판 차례로 켬 — Build Site는 안 붙임, MCP로 붙임) + 시작 모듈 프리팹 인스턴스 13개 (모듈 5 + 빈 공간 8, GDD 4.2 6 × 4). 실행 중 해금 모듈 · 공사장 울타리가 여기 붙음. 사무실 모듈 안에 `StaffSpawnPoint`(알바 생성 위치) | Build Site |



---



## 2. 공통 패턴



코드 전체에서 반복되는 약속이다. 새 스크립트도 이 방식을 따른다.



### 2.1 씬에 하나뿐인 서비스 — `Instance`



`GameManager`, `CargoPool`, `Warehouse`, `ContractService`, `OrderService`, `SiteGrid`, `ContractPopup`, `StaffService`이 이 형태다.



```csharp

public static Foo Instance { get; private set; }



[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]

static void ResetStatics() => Instance = null;   // Domain Reload를 꺼도 Play마다 초기화



void Awake() { if (Instance != null) { /* 오류 + 삭제 */ return; } Instance = this; }

void OnDestroy() { if (Instance == this) Instance = null; }

```



- `static` 필드는 반드시 `ResetStatics`로 비운다 (에디터에서 Play를 반복해도 이전 값이 남지 않게).

- `GameManager`는 `[DefaultExecutionOrder(-1000)]`이라 다른 스크립트의 `Awake`보다 먼저 준비된다. 주입은 그보다 먼저(스코프 −5000)라 다른 스크립트는 `Awake`에서도 주입받은 `gameManager`를 쓸 수 있다(R2-5).



### 2.2 스스로 등록하는 목록 — `All`



모듈 프리팹 안의 오브젝트는 씬을 직접 참조할 수 없다. 대신 켜질 때 정적 목록에 스스로 들어간다.



| 목록 | 쓰는 곳 |

|---|---|

| `InteractionZone.All` (private, 공개 `Active`) | `InteractionZone.FindAt` — 위치로 존 찾기 |

| `Interactor.All` | `Warehouse.CountCarried` — 들고 있는 화물 집계 |

| `ShelfSlot.All` | `SiteUnlocker` — 패드가 선반 자리를 피함 |

| `SharedStorage.All` | `Warehouse.GetStock` — 재고 집계 |

| `CashCollector.All` | 플레이어 찾기 (구매 발판 · 소파 쓰레기 · 넘침 — M53-9에 `CashZone` 삭제) |



### 2.3 설정값 읽기



수치는 코드에 쓰지 않고 config에서 읽는다: 주입받은 `GameDatabase`의 `database.<테이블>.<값>` (R2-5, 옛 `GameManager.Instance.Database`).

보통 `Start`에서 한 번 읽는다. 카메라처럼 Play 중 수정을 바로 보고 싶은 값은 매 프레임 읽는다.



### 2.4 값 알림 — R3



- 바뀌면 다른 곳이 반응해야 하는 값은 `ReactiveProperty`로 두고, 밖에는 `ReadOnlyReactiveProperty`로 연다 (예: `Wallet.Cash`, `Shelf.Count`).

- 일회성 사건은 `Subject` → `Observable`로 연다 (예: `SiteGrid.OnUnlocked`, `ContractService.OnContracted`).

- 구독은 `.AddTo(this)`, 직접 만든 `ReactiveProperty`/`Subject`는 `OnDestroy`에서 `Dispose()`.



### 2.5 연출 — DOTween



- 일반 오브젝트 트윈은 `.SetLink(gameObject)`로 수명을 묶는다.

- 풀링하는 화물은 반환할 때 `DOKill()` (`Cargo.ResetForPool`).

- 팝업처럼 게임이 멈춘 동안 재생할 UI 트윈은 `.SetUpdate(true)`.



### 2.6 시간 정지



`Time.timeScale`은 **`GameManager`만** 바꾼다. 다른 곳은 `OpenPopup`/`ClosePopup`, `SetPaused`, `SetGameSpeed`를 부른다.

`Interactor`와 `PlayerMover`는 `deltaTime <= 0`이면 아무것도 하지 않으므로, 팝업이 열리면 상호작용과 이동이 자연히 멈춘다.



---



## 3. 주요 흐름



### 3.1 한 프레임의 상호작용



```

Interactor.Update (플레이어 · 알바마다)

 ├ 위치 변화로 "멈춤 시간(stillTime)" 계산 (0.05 m/s 이하 = 멈춤)

 ├ InteractionZone.FindAt(내 위치) → 존이 바뀌면 이전 존 Exit, 새 존 Enter

 └ 조건을 만족하면 zone.Tick(this, deltaTime)

      · 운반 존(CargoZone)  : 0.5초(interactionDelay) 이상 멈춰 있어야 함

      · 게이지 존(GaugeZone): 멈춰 있기만 하면 됨 (게이지가 대기 역할)

      · 알바(`RestrictToTarget`): `Target` 존이 아니면 아무것도 하지 않는다



CargoZone.Tick → 간격(0.15초)마다 1개

 ├ 스택에서 받을 수 있는 화물이 있으면 → 내려놓기 (CanReceive → Receive)

 └ 없고 스택에 자리가 있으면          → 집기 (TryGive → CarryStack.TryAdd)



GaugeZone.Tick → 진행도 += deltaTime / duration → 1이 되면 OnCompleted

```



존은 물리 충돌체가 아니라 **바닥 사각형 판정**이다 (`InteractionZone.Contains`, 루트 기준 XZ). 존끼리 겹치지 않게 배치한다.



### 3.2 화물이 흘러가는 길



화물은 `CargoOrigin`(마지막으로 꺼낸 곳)으로 갈 수 있는 곳이 정해진다. 트럭 화물을 선반에 바로 넣는 것을 막는 장치다.



| 단계 | 스크립트 | Origin 변화 | 받는 조건 |

|---|---|---|---|

| 트럭에서 꺼냄 | `TruckPickupZone` → `InboundTruck.TakeCargo` | → `Truck` | — |

| 보관소에 내려놓음 | `StorageZone`(팔레트 둘레) → `SharedStorage.Store` | 유지 | Origin = `Truck`, 빈자리 있음 (내려놓기가 먼저) |

| 보관소에서 집음 | `StorageZone`(같은 존) → `SharedStorage.TakeForShelves` | → `Storage` | 내려놓을 것이 없고, 그 품목 선반에 빈자리(− 이미 들고 가는 수)가 있을 때만 |

| 선반에 넣음 | `ShelfZone`(둘레 존) → `Shelf.Store` | → `Shelf` | 같은 품목, Origin = `Storage`, 빈자리 있음 (내려놓기가 먼저) |

| 선반에서 꺼냄 | `ShelfZone`(같은 존) → `Shelf.TakeOne` | 유지 (`Shelf`) | 내려놓을 것이 없고, 그 품목의 **수요**(정차 트럭 남은 수 − 이미 들고 있는 수)가 있을 때만 |

| 트럭에 실음 | `TruckLoadZone` → `OutboundTruck.Receive` | 풀로 반환 | Origin = `Shelf`, 정차한 트럭 주문에 그 품목이 남아 있음 |



### 3.3 계약



```

ContractService (Start 한 프레임 뒤) → Level 구독: 레벨 ≥ 회사 unlockLevel인 회사를 입고 시작 (계약 없음, 2026-11-13)

       ├ 첫 OnContracted 이벤트 → OrderService가 첫 주문 1건 · PartService가 1파트 시작 (게임 시작 = A사, 이후 회사는 주문 즉시 생성 없음)

       └ Warehouse.BuildShelf (임시, M11-5 전): 선반 없는 품목에 1개, shelfAreaId → 없으면 아무 빈 자리

InboundBay 코루틴: 선반 있는 입고 색이 생기면 트럭을 부르기 시작 (색 = 가중치 비율, 같은 색 최대 3연속)

ContractPC (게이지 0.5초) → ContractPopup.Open(room) (M30-2: 인사 담당실 = 고용 · 명부, 사무실(처음부터) = 설비 · 트럭 · 구역 · 벨트, 사장실 = 스탯) → GameManager.OpenPopup (timeScale 0)

OrderService.Update: 이후 레벨 구간 간격(Lv.1~3 15초)마다 주문 1건 (큐 8건이면 멈춤)

```



### 3.4 입고 트럭 한 대



`InboundQueue`가 도착을, `InboundBay`가 주차를 맡는다 (M13-9, GDD 7.1 차량 대기열).



1. `InboundQueue`: 시작 때 1대, 그 뒤 **하차 칸마다 따로** `inboundArrivalInterval`(30초 정확히, M46-4)마다 그 칸으로 트럭 1대 도착(2026-12-10) (색 뽑기 없음 — 2026-11-24 하차 스캔으로 삭제, GDD 6.3). 기다리는 하차 칸이 있으면 바로 넘기고, 없으면 도로 대기 자리에 줄 (최대 `inboundQueueSize` 3대, 차면 도착 멈춤)

2. `InboundBay`: 빈 칸이 되면 `Request` → 줄 맨 앞이 작아지며 사라지고 줄이 한 칸씩 당겨짐 (줄이 비면 다음 도착을 기다림)

3. 받은 트럭을 베이 자식으로 옮겨 `spawnPoint`에서 크기 0→1 팝 → `parkPoint`까지 후진 (`truckReverseDuration`)

4. `DockedTruck` 설정 → 픽업 존이 화물을 꺼낼 수 있음

5. 화물이 다 빠지면 `spawnPoint`로 나가며 작아짐 → 삭제 → 2로



도로나 경로가 없어서 주차장 모듈이 어디에 붙든 혼자 동작한다.



### 3.5 부지 해금



```

SiteLayout(config) : 어떤 모듈을 어디(행·열·회전)에, 언제(레벨·비용) 붙일지

   │  에디터 Build Site → 시작 모듈만 프리팹 인스턴스로 씬에 굽기

   ▼

SiteUnlocker : 잠긴 칸이 있는 다음 구역 1곳에 공사장 울타리 + `잠금해제 : LV N`

   │  다음 해금 배치(레벨 가장 낮은 1곳)의 레벨이 되면 ExpansionPad(남은 금액)

   │    — 빈 공간 칸 모듈이면 그 칸 중앙, 잠긴 칸이면 울타리 옆 열린 칸 → 플레이어가 서 있으면 보유 재화로 채움

   ▼  다 채우면 SiteGrid.Unlock + XP +3

SiteGrid(씬) : 붙은 모듈 목록 + 열린 칸 집합

   │  Unlock(id) → 그 칸의 빈 공간 타일 끄기 → 모듈 Instantiate → 칸 열기 → 팝 연출 → OnUnlocked

   ▼

PlayerMover : 이동 전에 SiteGrid.IsAreaWalkable로 열린 칸 안인지 확인

StaffNav : 팝 연출이 끝나면 A* 격자 다시 굽기 (알바용, 2026-11-26 네비메시 대신)

SiteUnlocker : 울타리를 다음 구역으로 옮김



모듈 재배치 (GDD 4.4): ~~계약 PC `모듈` 탭(ModulePanel) 미니맵~~ R6-4 삭제 — 지금 부르는 곳은 장 확장(`SiteExpansion`) · [최종 형태]뿐

SiteGrid.ApplyArrangement(칸 + yaw) → 모듈 통째로 이동 · 회전(선반 · 상자 · 작업 지점 · 주차 트럭 함께) → OnMoved

   → StaffNav A* 격자 다시 굽기 · StaffWorker.Repath · SiteUnlocker 빈 공간 발판 자리 · SiteWalls 다시 짓기

```



잠긴 칸에는 아무것도 없다 (보이지 않고 들어갈 수 없음). 해금하면 그 모듈 안의 `ShelfSlot`, `InboundBay` 등이 켜지면서 스스로 동작을 시작한다.



**같이 해금 묶음** — 배치의 `unlockWith`에 대표 id를 적으면 대표와 한꺼번에 열린다. 빈 타일 `Module_Empty`와 묶으면 ㄱ자처럼 직사각형이 아닌 구역을 만들 수 있다 (절차는 TechStack 5.7).



**칸 좌표** — 칸 한 변 10m. (행 R, 열 C)의 중심 = `(C × 10, 0, −(R − 1) × 10)`. R1이 맨 위, 아래로 갈수록 R이 커진다.



### 3.6 주문 한 건



```

OrderService.TryGenerate ─ 상태 Waiting ("대기" 카드가 큐 왼쪽에 추가)

   │  OutboundBay: 채울 수 있는 대기 주문이 있으면 AssignOldestWaiting → Arriving (대형 주문은 지게차 전까지 건너뜀)

   ▼  출고 트럭이 나타나 후진 주차 (outboundReverseDuration 3초)

MarkDocked ─ 상태 Docked ("도착") → 이때부터 수요(GetDemand)에 잡힌다

   │  플레이어: 선반 둘레 존에서 수요만큼 집음 → 상차 존에 내려놓음 → Order.TryLoad

   ▼  주문 품목이 다 차면 (IsFulfilled)

(마지막 상자가 들어갈 때까지 잠깐 대기 = 출발 순간)

Complete ─ 상태 Departed ("출발") → 큐에서 빠짐, XP 지급, 출고 현금(실린 상자 수 × 계약 단가) 반환

   │  OutboundBay: 출고 돈을 지갑에 바로(+ HUD 지갑으로 지폐 연출, M53-9) → 트럭이 앞으로 나가 사라짐 → 1초 뒤 다음 주문

   ▼

(옛 CashZone 돈 더미 줍기는 M53-9에 삭제)

   ▼

PartService: 하루 3파트(오전 · 오후 · 새벽, 180초씩) — 새벽이 끝나면 영수증 → [확인] → Wallet.SettleDay (저금통 → 보유 재화, 알바비 · 공과금 · 벌금 뺀 값) → 다음 날 오전 (M26)

```



**회사 가중치** (GDD 6.3 · 8.1): 상차 주문 색을 `weight` 비율(40/30/20/10)로 고른다(`Rules.WeightedPick`). 하차 트럭 색 뽑기 · 3대 연속 제한은 2026-11-24 삭제. 교착 방지 규칙(GDD 7.8)은 2026-11-13 삭제 — 흐름이 막혀도 둔다. 주문은 아직 재고 비례 (M11-2에서 바꿈).



### 3.7 알바 한 사이클



```

StaffWorker (thinkInterval 0.25초마다 판단)

 ├ 빈손 + 역할 존에 할 일 있음 → 존의 가장 가까운 빈 WorkSlot 예약 → Moving

 │    · 예약 (3역할, 출발할 때): 하차 = 트럭 `Reserve(min(남은 적재, Available, 그 칸 Room))`, 분류 = 선반 빈자리 `ReserveShelfSpace` + 그 더미 상자 `SharedStorage.ReserveBoxes`(품목별, 2026-11-26), 피킹 = `OrderService.Reserve(min(남은 적재, 수요))`

 ├ 도착 → Interactor.Target = 그 존, AllowDrop/AllowPick 설정 → Working

 │    · 슬롯에서 interactionDelay(0.5초) 뒤부터 CargoZone.Tick (슬롯 밖이면 상호작용 없음)

 │    · 내려놓기 대상 = 들고 있는 화물을 받는 존 (역할을 바꿔도 원래 목적지로)

 │    · 도착해도 예약 유지, 집을 때마다 1씩 줄임 · 끝 · 포기 · 해고 때 남은 것 해제 (2026-11-26)

 ├ 옮길 것이 workIdleTimeout(0.5초) 없거나 가득 · 빈손 → 작업 끝 → 슬롯 Release → Idle

 └ 할 일 없음 → 역할 존의 빈 슬롯에서 Parked 대기 / 빈 슬롯도 없음 → 제자리 Waiting

```



- 가는 중 대상이 사라지면 예약을 풀고 다시 고른다. 존이 자기 예약을 더해서 보므로(`Interactor.Reserved`) 풀지 않고 확인한다 (2026-11-26).

- 플레이어와 달리 작업 고정 · 전환 쿨타임 · 가이드 화살표가 없다 (GDD 5.3).



---



## 4. 스크립트별 설명



### 4.1 Core — 게임 상태



#### Registry · Registration

- **추가 (2026-12-21, 옛 Find 제거)**: `Shelf` · `ShelfModel` · `RestTrash` · `CameraModeButton` · `PiggyBankView` · `StorageOverflow`도 등록. `TutorialGuide.Find<T>`는 존 계열이면 `Registry<InteractionZone>`, 나머지는 `IObjectResolver`로 `Registry<T>` — 새 형을 찾게 하려면 그 형에 `Registration`을 붙인다

[Core/Registry.cs](../Scripts/Core/Registry.cs)

- **역할**: 켜진 기능 목록 (R3-1, 2026-12-18) — 옛 클래스마다 `static List<T> All`(+ `ResetStatics`)을 대신한다. 형마다 하나, 씬 스코프와 함께 사라짐.
- **동작**: 컴포넌트는 `Registration<T>` 필드 + `[Inject] void BindRegistry(Registry<T>)` + `OnEnable` → `Enable(this)` · `OnDisable` → `Disable(this)`. 주입이 먼저(씬 · `Spawn`)면 `OnEnable`에, 늦으면(`AddComponent` 뒤 주입) 주입 때 들어가 옛 목록과 순서가 같다. 받는 쪽은 `[Inject] Registry<T>`(읽기 전용, `foreach` 박싱 없음 · 인덱서 · `IndexOf`). 정적 질의 함수는 목록을 인자로 받고, 컨테이너 없는 씬(목록 null)은 빈 목록처럼.
- **쓰는 형**: `PlacedObject` · `ShelfSlot` · `WallDoor` · `WallFadeTarget` · `ObserveOutline` · `CashCollector` · `BeltJunction` · `InboundBay` · `OutboundBay` · `ConveyorBelt` · `SharedStorage` · `InteractionZone` · `RestSeat` · `RestArea` · `StaffWorker` · `ForkliftYard` · `Interactor`.
- **주의**: 부모 클래스(`InteractionZone`)에 붙이면 자식 존 전부가 그 목록에 든다. 순서가 뜻을 갖는 목록만 `Swap`(지게차 자리).

#### NumberText

[Core/NumberText.cs](../Scripts/Core/NumberText.cs) — R10-1 (2026-12-22)

- **역할**: 자주 바뀌는 숫자 글자를 문자열 없이 TMP에 넣는 확장 함수. `SetGrouped(n, prefix, suffix)` = 쉼표 숫자(`₩1,240` · `+180`), `SetGrouped(prefix, a, middle, b)` = 두 숫자(`₩9,380/₩17,000`), `SetClock(seconds, prefix)` = `mm:ss`.
- **동작**: 정적 `char[64]` 버퍼에 쓰고 `TMP_Text.SetCharArray`. `PutGrouped` · `PutClock`은 테스트용으로 공개(`NumberTextTests` — `ToString("N0")`와 같은 모양).
- **연결**: `CashView` · `LevelView` · `PartClockView` · `PartDialHud` · `CashFlyEffect` · `PurchasePad` · `PiggyBankView` · `BrokeCashHud`. 쉼표 없는 수는 TMP `SetText("{0}/{1}", a, b)`를 바로 씀(`Shelf` · `SharedStorage` · `InboundTruck` · `RestSeat` · `OrderBubble`).
- **주의**: 메인 스레드 전용(버퍼 공유). 같은 값이면 부르지 않게 호출하는 쪽에서 막는다(TMP는 같은 글자여도 다시 그림). `.text`를 읽으면 그때 문자열이 생긴다.

#### Ticker · TickSlot

[Core/Ticker.cs](../Scripts/Core/Ticker.cs) — R9-4 (2026-12-22)

- **역할**: 게임 객체 틱. 수가 많은 컴포넌트의 옛 `Update` · `LateUpdate`를 Unity가 하나씩 부르지 않고 목록 하나로 돈다. `IUpdate.OnUpdate` · `ILateUpdate.OnLateUpdate`를 구현한 객체를 `Add` · `Remove`(두 번 넣어도 한 번).
- **동작**: VContainer `IPostTickable` · `IPostLateTickable` — 같은 단계 맨 뒤(모든 MonoBehaviour Update 뒤 · 모든 LateUpdate 뒤). 도는 중에 빠지면 자리만 비우고 끝나고 순서대로 당김, 도는 중에 들어오면 다음 프레임부터. 한 객체 예외는 `Debug.LogException` 뒤 나머지 계속. 프로파일러 = `Ticker.Update` 아래 형마다 `Tick.형이름`.
- **연결**: 컴포넌트는 `TickSlot tick` + `[Inject] void BindTicker(Ticker)` + 돌 때 `tick.Start(this)` · 멈출 때 `tick.Stop(this)`(OnDisable에서도). `Registration`처럼 주입이 늦으면(씬 오브젝트 · AddComponent 뒤 주입) 주입 때 들어간다. 등록 = `GameLifetimeScope`(`RegisterEntryPoint<Ticker>().AsSelf()`).
- **쓰는 형**: 늘 — `StorageOverflow` · `Interactor` · `StaffWorker` · `RestSeat` · `RestTrash` · `OutboundBay` · `ConveyorBelt` · `ForkliftYard` · `ForkliftLift` · `InboundTruck` · `BeltGate`, Late = `Shelf` · `CarryStack` · `CharacterAnimator` · `TruckRig` · `ScanIndicator`. 조건부 — `StorageRepair`(고장 난 동안만), `InteractionZone`(사람이 있는 동안만, `AlwaysUpdates`면 늘 — 스캔 팔레트 `StorageZone` · `TruckPickupZone`). 싱글턴 · UI(`CameraRig` · 팝업 · HUD …)는 Unity `Update` 그대로. 머리 위 표시(`Billboard` · `StressGauge` · `ForkliftWaitBubble`)는 R9-5.
- **주의**: 새 게임 객체 컴포넌트는 `Update` 대신 이것을 쓴다. `Spawn`이나 `Resolver.Inject`를 거치지 않고 `AddComponent`만 하면 주입이 없어 돌지 않는다.

#### ProjectLifetimeScope · GameLifetimeScope

[App/ProjectLifetimeScope.cs](../Scripts/App/ProjectLifetimeScope.cs) · [App/GameLifetimeScope.cs](../Scripts/App/GameLifetimeScope.cs)

- **바뀜 (R5, 2026-12-21)**: 폴더 `App`(어셈블리 `APC.App`, 네임스페이스 `APC.App`) — 모든 층을 아는 유일한 곳. 루트가 서버(`ServerService.Create`) · 지표(`Metrics`) · 광고(`AdService.Create(metrics)`)를 Rules 포트로 등록. Game 스코프가 `Toasts` · `TutorialProgress` · `StaffTaps` · `IDeskScreen`(= `ContractPopup`) 등록, 빌드 콜백에서 `ToastQueue.Attach` · `StaffInfoSheet.Attach`

- **역할**: VContainer 컨테이너 (2026-12-18 R2-1). 루트 = `GameDatabase` 등록, Game = 상태 서비스 4개(`Wallet` · `LevelProgress` · `PlayerUpgrades` · `ObjectInventory`, R2-2, Scoped — 만들기 · Dispose) + `GameManager`(씬에서 찾아 `Construct`로 넘김) + 씬에 놓인 서비스 17개(`Scene<T>` = 이 씬에서 찾아 함수 등록 `Register<T>(_ => found)` — R2-5: `RegisterInstance`는 서로 `[Inject]`로 가리키면 순환 검사 예외, 꺼진 오브젝트 포함 — `GameSave` · `SiteGrid` · `SiteExpansion` · `InboundQueue` · `CargoPool` · `Warehouse` · `OrderService` · `ContractService` · `StaffService` · `PartService` · `CameraRig` · `TutorialGuide` · `BeltPlacer` · `ObjectPlacer` · `CashFlyEffect` · `ContractPopup` · `SettingsPopup`, R2-3). R2-5: `StartSequence` · `PlayerMover` · `LevelUpBanner` · `SiteWalls` · `DayLighting`(Find 대신) 등록, `OfflineRewardService`는 스코프가 만들어 등록(세이브 있는 씬만). 루트는 `AdService`도 만들어 등록(`AdService.Create`, DontDestroyOnLoad — 옛 `Instance` 지연 생성 삭제, `AdMobProvider`는 생성자로 받아 메인 스레드로 넘김). `ServerService`는 정적 창구(`Server` · `IsOnline` · 이벤트) 그대로. R3-1: 켜진 기능 목록 `Registry<>`(열린 제네릭, Scoped — `Core/Registry.cs`) · `ForkliftYards` · `CarriedIndex` 등록, `PlayerUpgrades` · `ObjectInventory`는 생성자로 목록을 받음.
- **연결**: 루트 프리팹 `Assets/Prefabs/ProjectLifetimeScope.prefab` ← `Assets/Settings/VContainerSettings.asset`(Preloaded). Game 스코프는 `Game.unity` 맨 위 `GameLifetimeScope` 오브젝트, 부모는 자동으로 루트.
- **주의**: 규칙 TechStack 5.2b.

#### ErrorReporter

[App/ErrorReporter.cs](../Scripts/App/ErrorReporter.cs) — R10-2 (2026-12-22)

- **역할**: 에러 · 예외 · Assert 로그를 지표 `MetricEvents.Error`로 보낸다 — 릴리즈엔 정보 · 경고 로그가 없어 기기 문제는 이것으로 본다.
- **동작**: 루트 스코프 엔트리 포인트(`IStartable`) — `Application.logMessageReceived` 구독, `Dispose`에서 끊음. 세션당 20건 · 같은 글(앞 120자)은 1번, 보내는 중에 난 에러는 안 보냄. `where` = 스택에서 `UnityEngine.Debug` · `APC.GameLog` 줄을 건너뛴 첫 줄.

#### Toasts · TutorialProgress · FrameLimit (R5, 2026-12-21)

[Core/Toasts.cs](../Scripts/Core/Toasts.cs) · [Core/TutorialProgress.cs](../Scripts/Core/TutorialProgress.cs) · [Core/FrameLimit.cs](../Scripts/Core/FrameLimit.cs)

- **역할**: Game 층이 UI · Debug를 모르게 떼어낸 상태. `Toasts` = Toast 줄(`ToastKind` 순위 · 3개까지 · `Posted` 이벤트 · `TryTake`), `TutorialProgress` = 끝낸 열림 안내 키(`Export` · `Restore` — 세이브) + 안내 중(`Guiding`, `TutorialGuide`가 `BindGuide`로 알림), `FrameLimit` = 목표 프레임(PlayerPrefs, 옛 `Debugging`).
- **연결**: `Toasts`·`TutorialProgress`는 Game 스코프 Scoped. 화면은 `UI/ToastQueue` · `UI/TutorialGuide`. `FrameLimit`은 `GameManager` · `SettingsPopup` · `DebugMenu` · `FpsCounter`.

#### Spawn

[Core/Spawn.cs](../Scripts/Core/Spawn.cs)

- **역할**: 런타임 생성 통로 (2026-12-18 R2-4). `Instantiate` 10개 겹침(GameObject · Component × 부모 · 위치) + `Inject(go)`. 만든 뒤 `Resolver`(Game 컨테이너)가 있으면 계층에 주입, 없으면 그냥 만든다.
- **연결**: `GameLifetimeScope` 빌드 때 `Resolver`를 넣고 씬 루트 전부 주입, 스코프가 사라지면 비움. 게임 코드의 런타임 생성 43곳(`StorageRepair` 메시 복사 1곳 제외)과 `OfflineRewardService` 생성이 이걸 쓴다.
- **주의**: 정적 통로라 static 함수에서도 쓴다. 주입은 Awake 뒤 — TechStack 5.2b.

#### GameManager

[Core/GameManager.cs](../Scripts/Core/GameManager.cs)

- **역할**: 게임 상태와 `Time.timeScale`을 한곳에서 관리하고, `GameDatabase` · `Wallet` · `LevelProgress` · `Objects`(오브젝트 보관함 `ObjectInventory`, M31-3 — 목록이 비면 null)를 다른 스크립트에 제공한다. **바뀜 (R2-5)**: `Instance`와 다리 속성(`Wallet` · `Level` · `Upgrades` · `Objects`) 삭제 — 상태 서비스는 각자 `[Inject]`로 받는다. 광고 재생 중 멈춤은 `AdService.ShowStarted` · `ShowEnded`를 받아 `OpenPopup` · `ClosePopup`.

- **동작**: `Awake`에서 `GameDatabase.Validate`로 빠진 참조가 없는지 확인하고, 있으면 오류를 띄우고 꺼진다. 팝업 · 연출은 열린 **개수를 세므로** `OpenPopup`/`ClosePopup`, `BeginCutscene`/`EndCutscene`은 반드시 짝으로 부른다. 상태 우선순위는 Popup > Paused > Cutscene > Playing이고, Popup · Paused면 timeScale 0, 아니면 배속 값이다. **바뀜 (2026-12-14 사용자)**: `OpenPopup(stopTime: false)` · `ClosePopup(stopTime: false)` = 상태는 Popup(이동 · 상호작용 막힘)이지만 시간은 멈추지 않음 — `freezeCount`(stopTime true 팝업 수)가 0이면 배속. 쓰는 곳: `ContractPopup`(컴퓨터 창 3개) · `TutorialGuide.Spotlight`(강조 줌인). 열고 닫을 때 같은 stopTime으로 짝.

- **연결**: 거의 모든 스크립트가 `[Inject] GameManager`로 받는다(`GameLifetimeScope`가 `Construct`로 상태 서비스 · `AdService`를 넘김).

- **주의**: 실행 순서 −1000. 씬에 하나만 둔다(두 개 검사는 R2-5에서 삭제 — 등록은 처음 찾은 것).



#### GameState

[Core/GameState.cs](../Scripts/Core/GameState.cs)

- **역할**: 상태 열거형 (Playing / Cutscene / Paused / Popup). `IsGameplayInputBlocked`는 Playing이 아니면 true이고, 조이스틱과 자유 카메라가 이 값을 본다.



#### Wallet

[Core/Wallet.cs](../Scripts/Core/Wallet.cs)

- **역할**: 돈 두 칸 (GDD 9.1): `Cash` = **보유 재화**(쓰는 돈), `Piggy` = **저금통**(오늘 주운 돈, 못 씀). 둘 다 R3.

- **M28-1 (2026-11-29)**: `DirectToCash` 늘 true — 주운 돈(`AddToPiggy`)은 바로 보유 재화, `Piggy`는 안 씀(저금통 = 장 확장 발판). 영수증 '오늘 수입'은 `PartService`가 `Earned`를 더한 값.
- **M26 (2026-11-29)**: `SettlePiggy` → `SettleDay(남은 돈)` — 하루 끝 영수증 계산 결과로 보유 재화를 정하고 저금통을 비움. **파산이면 음수**, 그때 `TrySpend`는 실패 · `SpendUpTo`는 0.

- **M23-4 (2026-11-28)**: `Earned`(R3 Subject) = `AddToPiggy`로 들어온 번 돈(상차 보상 · 금 · 보너스). `Add`(디버그 · 환불)는 안 셈.

- **동작**: `Add` 보유 재화 입금(정산 · 디버그) / `AddToPiggy` 저금통 입금(현금 존, `DirectToCash`면 보유 재화로 — 사무실 전, GDD 9.6) / `SettlePiggy(조정액)` 파트 정산 — 저금통 + 조정액(보너스 − 시급)을 보유 재화로, 저금통 = 0 / `TrySpend` · `SpendUpTo` 보유 재화에서만 차감 (구매 패드 · 고용).



#### PlayerUpgrades

- **M56-12 (2026-12-16)**: 하차 트럭 새 게임 0대(옛 1), 첫 1대 ₩0 — 튜토리얼에서 받음(사용자). 옛 세이브에 칸이 없으면 1.
- **M56-10 (2026-12-16)**: 사장 힘 · 이동 강화 4단계(에셋 `carrySteps` 8 · 12 · 16 · 20, `speedSteps` 4.5 · 5 · 5.5 · 6, ₩300 · 1,500 · 6,000 · 20,000). `Restore`는 단계 수로 자름(옛 5단계 세이브). **보충**: 작업 속도 강화 삭제(사용자) — `PlayerUpgradeKind.WorkSpeed` · `workSteps` · `Interactor.WorkSpeed` · `UpgradePanel` 셋째 줄 지움, `Restore(carry, speed)`, 세이브 `workSpeed` = −1, 분류 속도 = 사람 수

- **M56-7 (2026-12-16)**: `TryGetNextUnloadStage` · `CanUpgradeUnloadTrucks` · `TryUpgradeUnloadTrucks` — 레벨 · 비용은 상차와 같은 `truckSteps`(Lv.4 · 8 · 12, ₩1,200 · 4,500 · 12,000)
- **M56-6 (2026-12-16)**: 하차 트럭 `UnloadTrucks`(새 게임 1대) · `UnloadStage` · `UnloadTruckCost` · `UnloadTruckCap`(max(1, 하차장 × 2)) · `TryBuyUnloadTruck`. 생성자에 `LogisticsConfig` 추가. 세이브 칸 [상차, 하차]
- **M56-5 (2026-12-16)**: 상차 트럭 = 색 없이 `LoadTrucks`(= `TruckStep`) · `LoadStage` 하나. `LoadTruckCost`(첫 1대 0, 뒤 `PlayerConfig.outboundTruckPrice × outboundTruckRate^(n−1)`), `LoadTruckCap` = max(1, min(레벨 최대 `outboundTruckMax`, 상차장 수 × `outboundTrucksPerDock`)), `TryBuyLoadTruck` · `TryUpgradeLoadTrucks`. 세이브는 `truckCounts` · `truckStages` 길이 1 — 옛 색마다 세이브는 합 · 최대로 불러옴. 옛 `TruckCount(color)` · `TruckStage(color)` · `truckBuyCosts` 삭제

[Core/PlayerUpgrades.cs](../Scripts/Core/PlayerUpgrades.cs)

- **2026-12-12 (사용자: 트럭 구매 · 강화 분리)**: 상차 트럭 = 색(`Database.Companies` 순서)마다 `TruckCount` · `TruckStage`(1~4) — `TryBuyTruck`(`PlayerConfig.truckBuyCosts[n]`) · `TryUpgradeTruck`(그 색 1대 이상, `truckSteps[단계]` 비용 · 레벨), `RestoreTrucks`, `TrucksChanged`. `TruckStep` = 대수 합계(0 = 아직 안 삼 — 튜토리얼 · 사장실 [트럭] 탭 조건 그대로). `PlayerUpgradeKind.Truck` 삭제, `Restore`는 트럭 인자 빠짐. `ColorOf(회사)`. 세이브 `ProgressData.truckCounts` · `truckStages`(옛 `truckStep` = 모든 색 1대 · n단계로 읽음, GameSave).
- **M46-7 (2026-12-11)**: `WorkSpeed` = 사장 작업 속도 1 ~ 5단계(`PlayerConfig.workSteps` 배수 1.1 ~ 1.5) → `PlayerSetup`이 `Interactor.WorkSpeed`에 넣음. `Restore(carry, speed, truck, work)`
- **M46-5 (2026-12-11)**: `Truck` = **상차 트럭** 단계 0 ~ 4 (0 = 아직 안 삼 → 상차 트럭 안 옴, 이름 `없음`). `PlayerConfig.truckSteps` 1단계 ₩0 Lv.1 · 2단계 ₩450 Lv.2 · 3단계 ₩2,200 Lv.3 · 4단계 ₩3,800 Lv.4. 하차 트럭 단계는 없다(M46-4, 30상자 고정)

- **역할**: 플레이어 업그레이드 단계 (GDD 5.1): `Carry` = **적재량 1~5단계**(손으로 드는 상자 수) · `MoveSpeed` = **이동 속도 1~5단계** (M33-2 — M32-1에서 하나로 합쳤다가 다시 나눔, 카트는 없음) + **`Truck`**(하차 트럭 단계, B책상 · M16-4 — 같은 구매 규칙을 빌려 씀). 단계 0 = `PlayerConfig` 기본값, 그 뒤는 `PlayerConfig.CarrySteps` · `SpeedSteps` · `TruckSteps`(2단계 Lv.4 ₩400 · 3단계 Lv.5 ₩800, value = 표시용). `GameManager.Upgrades`.

- **동작**: `TryBuy(kind)` — 다음 단계가 있고 레벨 ≥ `unlockLevel`이고 **보유 재화**(`Wallet.TrySpend`)가 되면 단계 +1, XP `XpPurchase`(+3). `Capacity` · `MoveSpeed`가 지금 값. `CarryStep` · `SpeedStep`은 R3.

- **연결**: `PlayerSetup`(적재 수 구독), `PlayerMover`(매 프레임 속도), `UpgradePanel`.



#### SaveMigrations

[Data/Save/SaveMigrations.cs](../Scripts/Data/Save/SaveMigrations.cs)

- **역할**: 세이브 버전 · 변환 사슬 (R8, 2026-12-22). `Current` = 지금 버전(출시 1), `PreRelease` = 개발 마지막 버전 11(→ 1, 모양 같음), `DevFirst` = 4 — 개발 버전 4 ~ 10은 Future가 아니라 TooOld(옛처럼 새로 시작).
- **동작**: `Migrate(json, out result, out from)` — `user.version`부터 `From`이 맞는 `ISaveMigration`을 차례로 `Apply(JObject)`, 단계마다 `user.version`을 `To`로. 결과 `SaveVersionCheck` = Current · Migrated · Future(앱보다 새 — 변환 없음) · TooOld(변환 길 없음). 깨진 JSON은 예외(`GameSave.Read`가 잡음). 사슬 · 버전을 넘기는 겹치기(`Migrate(json, chain, current, …)`)는 테스트용.
- **연결**: `GameSave.Read`. 스키마(`Assets/Data/Schema/*.csv`)를 바꾸면 `Current`를 올리고 `Chain`에 변환을 더하고 픽스처 테스트를 둔다.
- **주의**: Newtonsoft(`com.unity.nuget.newtonsoft-json`)를 쓴다. 출시 버전이 4에 닿기 전에 개발 버전 처리(`DevFirst` · `PreRelease`)를 지운다 — 테스트 `Current_IsBelowDevVersions`가 막음. 테스트 = `Assets/Tests/EditMode/SaveMigrationTests.cs`(픽스처 `save_final_form.json` v11 · `save_v1.json`)

#### GameSave

- **불러온 뒤 위치 (2026-12-22 사용자)**: `Finish`에서 구조 · 알바 다음 `SpawnInBossRoom` = `Areas.Find("BossRoom").Bounds` 가운데에서 남쪽 1/4로 `PlayerMover.Teleport` → `CameraRig.SnapToTarget`(화면이 미끄러지지 않게). 새 게임(세이브 없음)은 그대로 씬 자리
- **바뀜 (R5, 2026-12-21)**: 세이브 저장소 = 주입 `ISaveStore`(옛 정적 `ServerService`), 지표 = `IMetrics`, 끝낸 안내 = `TutorialProgress`. `Delete` · `PlacementSaved(kind)`는 인스턴스(호출 = `save?.PlacementSaved(...)`). 에디터 메뉴 `APC/Save/Delete Save`는 `Editor/SaveMenu`로

- **M56-6 (2026-12-16)**: `Version` 10 → 11 — `truckCounts` · `truckStages` = [상차, 하차] (옛 색마다 칸).

- **바뀜 (R4-4, 2026-12-18)**: 놓인 오브젝트 `PlacedObjectDto.position` · `yaw`는 월드 좌표 + `world = true`. 옛 세이브(`world` 없음)는 Content 기준으로 읽음. 불러올 때 월드 세이브가 있으면 오브젝트 만들기 전에 `grid.NotifyMoved()`(방 Content 바깥 벽 옮김을 끝냄), 되돌리기는 회전 · 위치만(배치 팝 중 크기 0 대비). 모듈 자리는 칸 번호(`ModuleDto.col · row`, 서버 스키마) 그대로
- **M56-1 (2026-12-16)**: `Version` 9 → 10 — 15레벨 · 10 × 10 부지로 옛 세이브는 안 읽음.
- **바뀜 (R8, 2026-12-22)**: 버전 상수 삭제 → [Data/Save/SaveMigrations.cs](../Scripts/Data/Save/SaveMigrations.cs) `Current`(= 1). `Read`는 `SaveMigrations.Migrate`로 — Migrated(옛 버전 → 변환) · Current는 읽고, TooOld는 `BackupLocal` 뒤 새로 시작, **Future(앱보다 새 버전)는 읽지 않고 `futureSave` = `Save`가 아무것도 안 씀** + `Toasts` 알림. 서버 세이브도 로컬 JSON이 된 뒤 같은 `Read`
- **최종 스키마 (2026-12-15)**: `Version` 6 → 7. 세이브 = [SaveDto](../Scripts/Data/SaveDto.cs) `user` · `region` · `staff[]` · `modules[]`, 칼럼 원본은 `Assets/Data/Schema/{User · Region · Staff · Module}.csv`(`CsvRowCodeGen`이 `{이름}Dto.cs` 생성). `CaptureUser` · `CaptureRegion` · `CaptureStaff` · `CaptureModules` · `CaptureBelts` ↔ `LoadEconomy` · `LoadStructure` · `LoadStaff` · `LoadBelts`. CSV에 칼럼을 더하면 DTO · 서버 컬럼은 자동, **값을 채우고 되살리는 줄은 여기 손으로** 더한다. 버전이 다르면 새로 시작하고 옛 파일은 `save_local.old.json`(`ServerService.BackupLocal`). 아래 덩어리(`LayoutData` 등) · `MigrateShelves` 설명은 옛 기록.
- **M52-3 (2026-12-15)**: `Version` 5 → 6 — 사무실 3 × 1 모듈이 맨 위 행으로 옮겨 옛 세이브는 안 읽음.
- **M51-2 (2026-12-14)**: `Version` 4 → 5 — 인사 담당실 · 사무실 모듈 삭제로 옛 세이브는 안 읽고 새로 시작.
- **M48-1 (2026-12-11)**: `ProgressData.guides` = 끝낸 열림 안내 키(`TutorialGuide.ExportGuides` · `RestoreGuides`). `SaveColumns`엔 안 넣음(뒤끝 테이블 컬럼이 없음 — 서버에서 불러오면 빈 목록, 가진 것 = 해 본 것으로 대부분 건너뜀). `workStep`도 서버 컬럼 없음(M46-7부터).
- **M45-6 (2026-12-10)**: `MigrateShelves` — 옛 세이브에서 구역마다 선반 1개만(가장 많이 놓인 색 하나를 정가운데로), 나머지는 단계 그대로 보관함(`ObjectInventory.Add`).

[Core/GameSave.cs](../Scripts/Core/GameSave.cs)

- **역할**: 게임 세이브 (M31-9, 2026-11-30, GDD 19b). **구조 · 경제만** JSON 하나(`persistentDataPath/save.json`, 에디터 = `AppData/LocalLow/DefaultCompany/prototype`). 상자 · 트럭 · 벨트 위 물건은 저장 안 함. Game 씬 GameManager 오브젝트에 붙는다(시험 씬엔 없음).

- **동작**: `Start` = 파일이 있으면(`loadOnStart`) 불러오기 → `Wallet.SettleDay(돈)` · `LevelProgress.Restore` · `ObjectInventory.Import` · `PartService.Restore`(저장한 파트 · 남은 시간), `Loaded` = true(튜토리얼이 보고 시작 안 함). 저장(`Save`) = `PartService.Part`가 바뀔 때마다 · `OnApplicationPause(true)` · `OnApplicationQuit`, 파트 0(시작 전)이면 안 함. `DeleteAndRestart()` = 파일 지우고 나가며 저장 막고 씬 다시 열기(디버그 패널 `세이브 지우고 다시 시작` · `Save now`), 에디터 메뉴 `APC > Save > Delete Save`. 1단계 = 돈 · 레벨 · 날짜 · 파트 · 공과금 · 파산 · 하루 집계 · 오브젝트 보관함(`Start`에서 바로). **2단계(2a)** = 장 · 산 구역 · 지게차 대수 · 발판에 넣은 돈(`SiteExpansion.Restore` → 그 장까지 `Expand`), 구역 자리(`SiteGrid.RestoreModule` — 저장한 칸 · 방향 · 켜짐, 없으면 프리팹으로), 놓인 오브젝트(지금 것을 끄고 지운 뒤 저장대로 모듈 `Content` 기준 자리 · 방향 · 선반 단계 — 세이브에 없는 필수 오브젝트는 남김) → `MovePadToPiggy` → `SiteGrid.NotifyMoved`(길찾기 · 벽 다시). 구조는 한 프레임 뒤(`Finish`, 장 확장 발판이 Start에서 생김)이고 저장은 그 뒤부터. **2b** = 벨트(경로 점 · 시작 하차 팔레트 · 끝 스캔 작업대 자리 · `Cost`(게이트 · 테이블 값 포함) · 게이트 거리 · 테이블 거리/방향) — 불러오면 오브젝트 다음에 저장 자리 3m 안의 같은 종류 보관소(`NearestStorage`)를 찾아 `ConveyorBelt.Create` · `BeltGate.Create` · `BeltScanZone.Create`, 못 찾으면 빼고 `Cost`를 돌려줌(로그). **M40-7**: 합류 · 분리 지점은 `junctions`(위치 · 값)에 따로, 벨트 끝이 지점이면 `startNode` · `endNode` = 지점 번호 + 1(0 = 보관소 찾기, 옛 세이브도 0). 불러올 때 지점부터 `BeltJunction.Create` → 벨트 → `ConveyorBelt.CollectRemoval(빈 목록)` + `Remove(1f)`로 끊긴 구간 · 줄 모자란 지점 정리(전액, 경고 로그). **3단계** = 강화(`PlayerUpgrades.Restore` 적재 · 속도 · 트럭) · 지원자 목록(`StaffService.RestoreCandidates`, 고용함 표시 포함) · 알바(직무 · 스탯 · 코스튬 → `StaffService.Spawn`(인사 담당실) → `StaffWorker.RestoreState` 근무 파트 · 오늘 일한 몫 · 스트레스, 지금 파트가 근무가 아니면 퇴근) — 구조 다음에.

- **덩어리 6개 (2026-12-08, `version` 3)**: `Data` = `version` · `savedAt` + `layout`(`LayoutData` 장 · 산 구역 · 지게차 · 구역) · `objects`(`ObjectsData`) · `belts`(`BeltsData` 벨트 · 지점) · `staff`(`StaffData` 알바 · 지원자) · `progress`(`ProgressData` 레벨 · XP · 강화 3종) · `economy`(`EconomyData` 돈 · 파트 · 보관함 · 발판 돈). `Capture*`가 덩어리마다 만들고 JSON 하나로 `ServerService.WriteSave`에 넘긴다 — 뒤끝 DB는 맨 위 키를 컬럼 하나씩으로 나눠 쓴다. v2(덩어리 4개, 에디터에서만 몇 시간)는 읽지 않는다. v1(한 층) 세이브는 `Read`가 덩어리마다 같은 JSON을 `FromJson`해 옮긴다 — 필드 이름이 v1과 같아야 하므로 바꾸지 말 것.
- **로컬 우선 (2026-12-09)**: `Start`는 `ServerService.LocalSave`(로컬 파일)로 바로 시작 — 서버를 기다리지 않음. 파트가 바뀔 때 `Save(reconnect: true)`(오프라인이면 다시 연결), 백그라운드 · 종료는 `Save()`. 배치 저장(오브젝트 [적용] · 모듈 [적용] · 벨트 [저장] · 철거 · 게이트 · 구역 확장)은 `GameSave.PlacementSaved(save, kind)` → `Save()`(R2-5: 세이브는 주입받아 인자로) — 서버는 바뀐 칼럼만 받으므로 구조 칼럼(layout · objects · belts)은 이때 올라간다 (2026-12-09). 서버 세이브가 더 새것이면 `OnServerSaveNewer` → `ReloadWithServerSave`(저장 막고 씬 다시 열기). 자세한 건 [4.7d](#47d-server--서버-연결-2026-12-04).
- **주의**: 에디터 Play도 세이브를 이어 한다 — 처음부터 보려면 디버그 버튼이나 메뉴로 지우기. `version`이 1 · 2가 아니면 불러오지 않음.
- **측정용 저장 막기** (2026-12-05): static `DebugBlockSave`를 켜면 이번 실행은 저장하지 않는다(사용자 세이브로 잴 때 — `OptimizationProbe.PrepareStandard`가 켬). 도메인 리로드 때 false.

#### LevelProgress

- **M56-1 (2026-12-16)**: 장 15개(Lv.1 ~ 15 = 3 × 3 → 10 × 10) — 코드는 그대로, `SiteLayout` 데이터만 늘림(`MaxLevel` = 장 수).
[Core/LevelProgress.cs](../Scripts/Core/LevelProgress.cs)

- **역할**: 레벨과 누적 번 돈. **M46-1 (2026-12-11)**: 레벨 = 장(Lv.1~5) — 조건은 `SiteLayout.Stages.earnedRequired`(생성자에 `SiteLayout`), `LevelTable`은 안 봄. `Xp` · `TotalXp` = 처음부터 번 돈, `LevelStartXp` · `NextLevelXp` = 이번 · 다음 장 조건, `IsMax` · `MaxLevel` = 마지막 장. 최대 알바(`MaxStaff`) 삭제(제한 없음). `Restore(레벨, 누적)` = 세이브 불러오기(레벨업 이벤트 없이, M31-9).

- **M23-4 (2026-11-28)**: XP = **누적으로 번 돈(₩)**. `GameManager`가 `Wallet.Earned`를 `AddXp`에 연결, 구매 XP(`PurchasePad.GivesXp` · `ExpansionPad.RewardXp` · `PlayerUpgrades` · `EconomyConfig.xpPurchase`) 삭제. 이름은 그대로(Xp · XpToNext), ~~`LevelTable.xpToNext`~~ → M46-1에서 장 조건으로 대체.

- **동작**: `AddXp` = 누적만 늘림(레벨 안 오름). `ReachLevel(n)` = `SiteExpansion.Expand`가 부름 — 지금보다 높을 때만 레벨마다 `LeveledUp` · `level_up` 지표. `LevelUpNow`(디버그) = 다음 장 조건만큼 벌고 `Expand`(부지가 없으면 레벨만), 최대면 아무것도 안 함.

- **연결**: `Xp`(이번 레벨 안에서 모은 양), 누적 표시용 `LevelStartXp` · `TotalXp` · `NextLevelXp` (레벨 표는 레벨마다 필요한 양 그대로, 누적은 계산).

- **M43-4 (2026-12-08)**: `LevelAtTotal(누적)` = 그 누적 XP(₩)로 도달하는 레벨(표를 1부터 더해 감). 저금통 "다음 확장 Lv.N"이 장 조건 `earnedRequired`로 부른다.



#### FacilityPop

[Core/FacilityPop.cs](../Scripts/Core/FacilityPop.cs)

- **역할**: "뿅" 하고 나타나는 연출 (크기 0 → 1, OutBack). 선반 생성과 모듈 해금이 같이 쓴다.

- **동작**: `FacilityPop.Play(transform)` 한 줄. 시간은 `LogisticsConfig.facilityPopDuration`.

- **주의** (2026-12-11 사용자): 팝 동안(크기 0 → 1) 대상 아래 켜진 `MeshCollider`를 끄고 끝나면 다시 켠다 — 크기 0에서 켜지면 PhysX가 메시를 못 구워 `cleaning the mesh failed` 에러 · Error Pause (방 배치 때 SiteWalls가 모서리 막기를 켬).



### 4.2 Data — 설정 에셋

#### GameLog

[Data/GameLog.cs](../Scripts/Data/GameLog.cs) — R10-2 (2026-12-22)

- **역할**: 게임 로그. `GameLog.Info` · `Warn` = `[Conditional("UNITY_EDITOR" · "DEVELOPMENT_BUILD" · "APC_LOG")]` — 릴리즈 빌드에서는 호출째 빠진다(인자 문자열도 안 만듦). 에러는 `Debug.LogError` · `LogException` 그대로(릴리즈에도 남고 `ErrorReporter`가 지표로).
- **연결**: 네임스페이스 `APC`, 어셈블리 `APC.Data`(가장 아래 층) — Game · UI · Services · Debug가 다 씀. 옛 `Debug.Log` 36 · `LogWarning` 56곳(35파일)을 바꿈. 에디터 도구(`APC.Editor`)는 `Debug.Log` 그대로.
- **주의**: `Conditional`이라 인자에 부수 효과(`i++` · 메서드 호출로 상태 바꾸기)를 넣지 않는다 — 릴리즈에서 같이 빠진다.



모든 에셋은 `Assets/Data/`에 있고 `GameDatabase.asset`에 연결된다. 수치를 바꿀 때는 **코드가 아니라 에셋**을 고친다.



| 스크립트 | 에셋 | 담는 값 |

|---|---|---|

| [GameDatabase](../Scripts/Data/GameDatabase.cs) | `GameDatabase` | 아래 테이블 전부의 참조. `Validate`(빠진 참조 검사), `GetCompanyOf(item)` |

| [ItemDefinition](../Scripts/Data/ItemDefinition.cs) | `Items/Item_A` ~ `Item_D` | 품목 id, 이름, **품목 색**(A 갈색 · B 초록 · C 파랑 · D 보라 — UI · 선반 색), 아이콘, 단가, **상자 모델** `boxModel` · `returnModel` · `openModel`(M15-2, `*_Box` · `*_Return_Box` · `*_Open_Box`, D = `Purple_Big_*`) · `modelScale`(갈초파 1.667, D 1) |

| [CompanyDefinition](../Scripts/Data/CompanyDefinition.cs) | `Companies/Company_A` ~ `Company_D` | **입고 시작 레벨**(`unlockLevel`), **가중치**(`weight`, 입고 회사 비율), `isLarge`(D사, 지금은 표시만), 품목 1종, 입고 트럭 적재량, **선반 구역**(`shelfAreaId`, 임시), **단가**(`contractUnitPrice`, 출고 상자 1개당 현금) |

| [LevelTable](../Scripts/Data/LevelTable.cs) | `LevelTable` | 레벨(= 장)별 해금 메모 `rows`(`LevelTableRow` = level · unlockNote, 같은 파일). 보통 ScriptableObject — 값은 `Assets/Data/Balance/Level.csv`와 양방향([BalanceSync](#balancesync-2026-12-15)) |
| [AlbaMessageTable](../Scripts/Data/AlbaMessageTable.cs) | `AlbaMessageTable` | 알바 메시지 표 (M50-16, 알바 기획서 v1.7 12.9) — `Assets/Data/Tables/AlbaMessage.csv`(key · text · showType, `#when` 메모 열) → `CsvTableAsset<AlbaMessageRow>`, 키 = `msg_*`. `Get(key, 인자…)` = `string.Format`, 없는 키는 키 그대로. 코드는 `GameDatabase.AlbaMessage(key, …)`(표 연결 안 된 Tycoon · Vertical DB도 키 그대로) |
| [AlbaMessageRow](../Scripts/Data/Generated/AlbaMessageRow.cs) | (자동 생성) | `AlbaMessageTable` 행 타입 (key · text · showType) — `CsvRowCodeGen` |
| [TutorialStepTable](../Scripts/Data/TutorialStepTable.cs) | `TutorialStepTable` | 튜토리얼 · 열림 안내 단계 표 (R7) — `Assets/Data/Tables/TutorialStep.csv` → `CsvTableAsset<TutorialStepRow>`, 키 = 단계 id. `Steps(guide, brief)` = 그 안내의 단계(파일 순서). 가져올 때 검사(id 겹침 · spot 4개 · Glow/WalkSpot은 spot · PlacedCount 인자). 코드는 `GameDatabase.TutorialSteps(guide, brief)`(짧은 단계가 없으면 처음 단계) |
| [TutorialStepRow](../Scripts/Data/Generated/TutorialStepRow.cs) | (자동 생성) | `TutorialStepTable` 행 타입 — `CsvRowCodeGen` |
| [TutorialKinds](../Scripts/Data/TutorialKinds.cs) | `TutorialTarget` · `TutorialDone` · `TutorialCondition` · `TutorialKey` · `TutorialConditions` | 튜토리얼 표의 종류 enum (R7) — 화살표 대상 · 끝 조건 · 열림 안내 열림/가짐 조건 · 저장 키. `TutorialConditions.TryParse("종류:인자")`(표 검사 · 실행 공용). 이름을 바꾸면 CSV도 |
| [TutorialGuideTable](../Scripts/Data/TutorialGuideTable.cs) | `TutorialGuideTable` | 열림 안내 목록 (R7-3) — `Assets/Data/Tables/TutorialGuide.csv`(key · guide · keyBy · region · opened · owned) → `CsvTableAsset<TutorialGuideRow>`, 파일 순서 = 같이 열릴 때 순서. 가져올 때 key 겹침 · 모르는 조건 검사. 코드는 `GameDatabase.TutorialGuides` |
| [TutorialGuideRow](../Scripts/Data/Generated/TutorialGuideRow.cs) | (자동 생성) | `TutorialGuideTable` 행 타입 — `CsvRowCodeGen` |

| [EconomyConfig](../Scripts/Data/EconomyConfig.cs) | `EconomyConfig` | 시작 보유 재화, **시작 발판 비용** `startBuildCosts`(건물 20 · 하차 10 · A보관 10 · 상차 10 · 사무실 100), 구매 패드 시간, 업그레이드 비용, **선반 단계 비용** `shelfStageCosts`(150 · 300), **현금 더미**(다발 금액 · 최대 보이는 수 · 흡수 반경 · 날아가는 간격/시간), **파트 · 정산**(파트 길이 180 · 저금통 단계 3 · 가득 기준), **하루 · 고정지출 · 파산**(M26: 공과금 3일마다 · 토지 30/칸 · 전기 5/벨트 2m 칸 · 수도 20/명 · 탈주 벌금 100 · 이자 1.5% · 파산 3번 · 파산 조명 0.3, 옛 남은 시간 보너스 삭제), 경험치 |

| [OrderRules](../Scripts/Data/OrderRules.cs) | `OrderRules` | 상차 트럭 1대 합계 수량 가중치(3~6 = 40/30/20/10), ~~두 색 확률 `twoColorChance`~~ (M45-5 삭제 — 1색만) |

| [StaffRules](../Scripts/Data/StaffRules.cs) | `StaffRules` | 알바 스탯 생성 · 스탯 효과 · 고용금 · 시급 · 직무 색(4개) · 코스튬 확률(`costumeChance` 0.2) · 작업 대기 · 집기 간격 (M6, M13-7). **M46-9**: `StaffStats` 4개 = 단계 1 ~ 5(`Total` = 4개 합, `Upgraded()` 옛 세이브 변환), `GetCarryCapacity`(**M56-10**: `carryByStrength` 4 · 6 · 8 · 10 · 12 — 옛 사장 힘 (n − 1)단계) · `GetAccuracy`(80 ~ 100%) · `GetStressMax`(60 ~ 100) · `RollStats` 고르게, 일급 합 × 3 · 고용금 합 × 9 |

| [PlayerConfig](../Scripts/Data/PlayerConfig.cs) | `PlayerConfig` | 이동 속도 · 회전 속도 · 뛰기 기준 · **벽 여유** `wallClearance`, 기본 적재(손 3개), **업그레이드 단계** `carrySteps` · `speedSteps` (`PlayerUpgradeStep` 이름 · 값 · 해금 레벨 · 비용), 집기 간격, **상호작용 대기 시간**, 내려놓기 ↔ 집기 전환 쿨타임 |

| [ControlsConfig](../Scripts/Data/ControlsConfig.cs) | `ControlsConfig` | 조이스틱 반경, 카메라 각도 · 렌즈 · 줌(`defaultDistance` 하나 — 직교 화면 세로 절반 = 거리 × 0.5, 옛 `orthographicSize` 삭제 2026-12-14) · 복귀 시간 |

| [WallFadeConfig](../Scripts/Data/WallFadeConfig.cs) | `WallFadeConfig` | 벽 반투명 (2026-11-19): 켜기 · 반투명 재질 · 알파 · 흐려짐/돌아옴 시간 · 가로/세로 여유 · 확인 높이 · 가까이 무시 · 확인 간격. `GameDatabase.WallFade`(비면 안 함) |

| [CarryConfig](../Scripts/Data/CarryConfig.cs) | `CarryConfig` | 상자 높이(0.5 = 색 상자 0.3 × 배율 1.667, M15-2), 쓰레기 모델 배율 2.5, **스택 휘어짐**(`leanCurve` · `curveLevels` · `tiltAlongCurve`, `LeanFactor(층)`), 비행 · 착지 연출, 스택 흔들림 스프링, MAX 표시, '넣을 수 없음' 그림, **알림 글자 재질** `noticeMaterial`(TMP Overlay) |

| [LogisticsConfig](../Scripts/Data/LogisticsConfig.cs) | `LogisticsConfig` | 보관소 · 선반 용량, **반품**(반품 확률 · 반품 팔레트 12 · 재포장 입력 6 · 성공 70% · 쓰레기 출력 6 · 재포장 팔레트 6 · 재포장 2초 · 쓰레기 들기 12), 입고 · 출고 트럭 후진 · 출발 · 재등장 시간, 사무실 게이지, 팝 연출 시간 |

| [SiteLayout](../Scripts/Data/SiteLayout.cs) | `SiteLayout` | 칸 크기, **모듈 배치 목록** (아래 설명) |

| [BrokeCashConfig](../Scripts/Data/BrokeCashConfig.cs) | `BrokeCashConfig` | 정산 저금통 깨기 연출 (R&D, 2026-11-20): 번 돈 ÷ 기준 = 비율 → `maxRatio`(2)까지 `amountCurve`로 t → 조각 수(8~120) · 흘러내리는 시간 · 더미 반경 · 높이 · 출렁 각도 · 카메라 흔들림을 (최소, 최대) 보간, 저금통 안 돈 높이(비율 0~1), 돈 종류 단계(`billRatio` 0.3 · `bundleRatio` 1), 타이밍(내려옴 0.75 · 쩌적까지 0.35 · 깨짐까지 0.3), 금액 가중치(동전 1 · 지폐 3 · 다발 8). 값은 모두 `임시`. GameDatabase에 안 넣음 — BrokeCashScene의 `BrokeCashDirector`가 직접 참조 |

| [CashFlyConfig](../Scripts/Data/CashFlyConfig.cs) | `CashFlyConfig` | 주운 현금 → HUD 저금통 **달러 아이콘 연출**: 비행 시간, **속도 그래프**(`moveCurve`, 시간 0~1 → 경로 진행 0~1, 기울기 = 속도, 1을 넘기면 지나쳤다 돌아옴), 포물선 높이, **출발 랜덤 반경**(`startRadius`, HUD px — 플레이어 화면 위치 둘레 원 안 무작위 지점에서 출발, 0 = 중앙), 기본 크기, **크기 그래프**(`scaleCurve`, 시간 → 배율), 도착 때 저금통 아이콘 튐. Build Site가 `CashFlyEffect`에 직접 연결 (없으면 만듦, 비면 `OrDefault`) |

| [GoldenTruckConfig](../Scripts/Data/GoldenTruckConfig.cs) | `GoldenTruckConfig` | **황금 트럭** (GDD 6.4, 2026-11-18 `LogisticsConfig`에서 옮김): 확률 · 금 값 배율, 몸체 색(`solidColor` = `_BaseMap`을 흰색으로 덮어 단색) · 깜빡임, 반짝임 파티클(`M_GoldSparkle`, `APC/ParticleFlat`) — 점광원은 2026-12-05 삭제(최적화 2차 4.1, 셰이더가 빛을 안 받음), 쏟기(지연 · 간격 · 튐 · 쌓는 모양 · 떠남 지연), 흡수(반경 · 간격 · 비행 · 회전 · 크기 그래프). `GameDatabase.GoldenTruck` (비면 `OrDefault`). 값은 매번 읽으므로 Play 중 조절 가능 |

| [StampConfig](../Scripts/Data/StampConfig.cs) | `StampConfig` | 계약 PC **도장 연출**: 누르기 배율 · 시간, 카드 위 머무는 시간, 복귀 시간 · 이징, 자국 · 필터, 흔들림 · 사유 시간, 계약 후 팝업 닫힘 지연. **`GameDatabase`가 아니라** Build Site가 `Stamp` · `StampCard` · `ContractPopup`에 직접 연결 (없으면 만들고, 연결이 비면 기본값 `OrDefault`) |

| [ObjectCatalog](../Scripts/Data/ObjectCatalog.cs) | `ObjectCatalog` | 오브젝트 목록 (M31-1, 2026-11-30): `ObjectDefinition` = id · 이름 · `ObjectKind`(기능/꾸미기) · 칸 수(**몸체만**, 프리팹 원점 = 몸체 가운데 — M32-3에서 `workRows` 삭제, 작업 자리 = 프리팹 상호작용 존) · `ObjectZone` 플래그(놓을 구역) · 필수 · 가격 · 해금 레벨 · 최대 개수 · 상자 수 · 선반 색 회사 · 프리팹(M31-2에서 채움) · 아이콘. `Get(id)`, `OnValidate`가 id 중복 · 크기 오류를 경고. `GameDatabase.Objects`. **R4-2 (2026-12-18)**: 몸체 = `body`(m, 옛 0.5m 칸 수 `size` 삭제 — 칸 수는 `Cells`가 뽑는 색인) · `snap`(배치 간격 m, 하차 · 분류 작업대 1) · `walk`(`BodyWalk` 막음 / 충돌체만(선반 · 분류 작업대) / 위로(하차 · 상차)) — `ObjectPlacer`가 종류를 직접 고르지 않고 이 값을 읽는다. 지금 33종 — 기능 16(선반 4색 · 분류 팔레트 4색 · 스캔 작업대 · 방 컴퓨터 3 · 저금통 · 휴게실 3) + 꾸미기 17(사무실 7 · 식물 5 · 물류 소품 5 `Objects/Decor_*`, 모델 = Prop fbx + `M_Prop`, 모델 가운데를 뿌리에 맞추고 BoxCollider), 수치 `임시` |
| [PlacementCameraConfig](../Scripts/Data/PlacementCameraConfig.cs) | `PlacementCameraConfig` | 배치 화면 카메라 (M31-1): 각도 60° · 거리 18(10~30) · 줌 · 끌기 감도 · 옮겨 가는 시간 · 시야각. `Pose(focus, distance)`로 자리 · 회전. `GameDatabase.PlacementCamera`(비면 기본값 `OrDefault`). `startModules`(2026-12-13, 2 `임시`) = 오브젝트 배치를 열 때 가까운 구역 가운데로 모듈 N칸 넓이를 담게 줌아웃(`ObjectPlacer.ZoneBounds`) |
| [NavGridConfig](../Scripts/Data/NavGridConfig.cs) | `NavGridConfig` | A* 격자 (2026-11-24): 칸 0.5m · 장애물 키우기 0.5 · 타일 2m · 장애물 높이 띠 0.3~2.0 · 붙이기 반경 2m · 프레임당 길찾기 20. `GameDatabase.NavGrid`(비면 기본값 `OrDefault`, 2026-11-25 A* 토글) · 측정 도구는 에셋 경로로 |

| [NavBenchmarkConfig](../Scripts/Data/NavBenchmarkConfig.cs) | `NavBenchmarkConfig` | 길찾기 비교 측정: 알바 수 · 예열 · 측정 · 반복, 보정(실제 알바 직무별 수 · 뽑는 간격 0.1초), 길 쌍 수 · 길이 비율 한도, 레일 크기 · 개수, Profiler 기록. 메뉴가 에셋 경로로 읽음 |

| [DataTypes](../Scripts/Data/DataTypes.cs) | — | 공용 구조체 `IntRange`(`Roll()`로 무작위), `WeightedInt` |



#### SiteLayout (자세히)

- **역할**: 부지의 설계도. 모듈 하나마다 `ModulePlacement`가 있다.
- **`insideWalls` (R4-2)**: 방 벽 안쪽에만 놓음(옛: 구역 = Rest 코드 분기) — 지금 켠 배치 없음
- **`zone` (R4-1, 2026-12-18)**: 그 배치의 구역 종류(`ObjectZone`) — 어떤 오브젝트를 놓을 수 있나. 옛 id 앞글자 규칙(In · Out · Scan · Store · Office/Boss/Hr · Rest · Forklift, 나머지 Empty)으로 세 에셋을 채움. 빈 바닥 모듈은 무시
- **오른쪽 · 아래로 넓어짐 (M52-4, 2026-12-15 사용자)**: 맨 위 행 = 3 × 1 사무실. 에셋의 0행 → **4행**, −1행 → **5행**(id `Empty_R4C*` · `Empty_R5C*`가 다시 이름과 맞음). 아래 줄은 옛 기록.
- ~~**위 · 오른쪽으로 넓어짐 (2026-12-11, 사용자)**~~: 3 · 5장 빈 칸(`Empty_R4C*` · `Empty_R5C*`, id는 옛 이름 그대로)과 그 줄 기본 자리 모듈이 4 → **0행**, 5 → **−1행**. 칸 범위는 `StageBounds(장)` = 장 1 ~ n 배치 칸을 감싼 `RectInt` — `Stage.size`(1행부터 셈)로 범위를 구하지 않는다.



  | 필드 | 뜻 |

  |---|---|

  | `id` | 역할 이름 (`Office` · `Trash` · `In1` · `Out1` · `Store1`~`Store6`(보관, M33-3 — 옛 `StoreA1` · `StoreB`… 회사 글자 없앰) · `Ret1` …) 또는 빈 공간 `Empty_R{행}C{열}`. 부지 6 × 4 = R1~R4 × C1~C6 (GDD 4.2) |

  | `module` | 붙일 모듈 프리팹 (비어 있으면 Build Site가 기본 모듈로 채움) |

  | `row`, `column` | 모듈이 차지하는 칸 중 **왼쪽 위** 칸 |

  | `rotation` | 0 / 90 / 180 / 270. 상차 주차장은 하차 주차장을 180° 돌린 것 |

  | `isStartArea` | 처음부터 열림 |

  | `unlockLevel`, `cost` | 해금 조건 (M5 구매 패드가 확인) |

  | `unlockWith` | 다른 배치 id를 적으면 그 배치와 **같이 해금**된다 (ㄱ자 구역 등). 이때 자기 시작 여부 · 레벨 · 비용은 무시 |

  | `content` | 메모 (화면에는 안 나옴) |



- **동작**: `CellCenter(row, col)`, `GetModuleCenter(placement, size)`(여러 칸 모듈의 중심), `RotatedSize`(90°/270°면 가로세로 교체).

  - `GetDisplayName(id)`: content의 괄호 앞부분 (예: "선반 구역 B") — 계약 카드 · 패드 이름용.

  - `GetCells(placement)`: 배치가 차지하는 칸들 (회전 반영).

  - 같이 해금: `GetUnlockRoot(id)`(사슬을 따라 대표 id), `GetUnlockGroup(rootId)`(대표 + 묶인 배치 전부), `IsStartOpen(placement)`(묶인 배치는 대표의 시작 여부를 따름). 에디터에서 없는 id · 자기 자신을 적으면 경고한다.

  - 빈 공간 칸에 놓이는 해금 모듈(B보관 · 반품 · A보관 2)은 그 칸의 `Empty_…` 배치와 **같은 칸**을 쓴다. 해금되면 `SiteGrid`가 빈 공간 타일을 끈다. `EmptyCells` = 빈 공간 id 목록.

- **주의**: 인스펙터 우클릭 메뉴 "배치 목록을 GDD 기본값으로 되돌리기"는 목록을 덮어쓴다.



#### ControlsConfig

- **주의**: 에디터에서 값을 바꾸면 `EditorValuesChanged` 이벤트로 `CameraRig`가 Play 전에도 Game 뷰를 갱신한다. `yaw`를 바꾸면 바닥 글자 방향은 Build Site를 다시 실행해야 맞는다.



### 4.3 Controls · Cameras · Characters — 조작



#### PointerInput

[Controls/PointerInput.cs](../Scripts/Controls/PointerInput.cs)

- **역할**: 터치와 마우스를 하나의 목록(`Active`)으로 읽는다. 입력은 **이것만 통해서** 읽는다.

- **동작**: 지금 닿은 손가락이 있으면 터치, 없으면 마우스 왼쪽 버튼을 손가락 1개(id −1)로 본다. 터치스크린 장치 유무로 고르지 않는다 (장치가 잡혀 있어도 마우스가 무시되지 않게). 한 프레임에 한 번만 갱신해 캐시한다. 좌표가 NaN · 무한이면 그 입력은 버린다 (2026-12-11 — 에디터에서 `FloatingJoystick`이 NaN 위치로 오류).

- **주의**: Input System의 `TouchSimulation`은 에디터 개인 설정에 따라 꺼지므로 쓰지 않는다.



#### UiHitTest

[Controls/UiHitTest.cs](../Scripts/Controls/UiHitTest.cs)

- **역할**: 화면 좌표가 UI 위인지 판정. UI 위에서 시작한 터치는 조이스틱과 카메라가 무시한다.
- **바뀜 (R5)**: EventSystem에 안 잡히는 영역(IMGUI 디버그 메뉴)은 `AddArea` · `RemoveArea`로 등록 — `DebugMenu`가 Awake · OnDestroy에서 스스로 (옛: 여기서 `DebugMenu` 직접 호출)

- **동작**: uGUI `EventSystem.RaycastAll` + 디버그 메뉴(IMGUI) 영역. **`raycastTarget`이 꺼진 Image는 잡히지 않는다** — 버튼 Image는 켜 둔다.



#### StaffDragger (M35-1에서 삭제 → 2026-12-02 되살림)

[Controls/StaffDragger.cs](../Scripts/Controls/StaffDragger.cs)

- **M50-14 (2026-12-14)**: 짧게 탭 = `TrackHold`에서 꾹 누르기(0.35초) 전에 안 움직이고(20px) 떼면 `StaffInfoSheet.Show`. 겹치면 가장 가까운 알바(기존 `TryBegin` 그대로).
- **주차 지게차에 놓기 — 바뀜 (M50-1)**: 지게차 직무 대신 **열쇠**(`StaffService.ToggleKey`, 직무 그대로). `CanBoardForklift` = 지금 보관 · 상차 + 열쇠 없음 + 빈 열쇠. 머리 위 글 `지게차 열쇠`.
- **화면 가장자리 이동** (2026-12-13 사용자): `Track`이 매 프레임 `CameraRig.DragEdgePan(손가락)`, 놓기 · 취소 때 `EndDragPan`. CameraRig: 띠 `EdgeBand` 0.12 · 속도 `EdgePanSpeed` 18m/s(× 거리 ÷ 기본 거리), 끄는 동안 추적 멈춤(`dragPan`), 미는 쪽 화면 끝 바닥이 `SiteGrid.TryGetOpenRect` + 반 칸(`CellSize` × 0.5)을 넘지 않게 축마다 자름. 밀었으면 놓을 때 `ReturnToFollow`(추적 모드만). 벨트 끌어 그리기(위에서 보기, M50-11)도 같은 함수를 쓴다.

- **되살림** (2026-12-02, 사용자): 명부 배치와 **함께** 쓴다. 놓으면 직무를 `StaffService.Assign`(명부와 같은 길 — 명부 갱신 · 빈 지게차 확인 · `Assigned` +1)으로 바꾸고, 못 바꾸거나(잠김 · 빈 지게차 없음) 작업 존이 아니면 제자리. 같은 직무 존에 놓으면 그 자리에서 다시 판단. `FloatingJoystick` · `CameraRig`의 손가락 양보(`ClaimsPointer`)도 되살림. 옛 정적 `StaffDragger.Assigned`는 없음(`StaffService.Assigned`).

- **손가락 = 알바 = 놓을 자리** (2026-12-14, 사용자): `lastGround` = 손가락 광선이 바닥(y 0)과 만나는 점 — 알바 발 · 놓을 존 판정 · 놓을 때 내려놓는 자리가 모두 이 점. 옛 `LiftHeight` 3.5m 들어 올리기(2026-12-05)는 자리가 어긋나 삭제. 끄는 동안 `ShowDropTarget`: `RoleFor` + 지게차(`CanBoardForklift` · `ForkliftYard.CanBoard`)로 바뀔 직무가 있으면 머리 위(발 + `HeadHeight` 3.2m, 크기 `RoleFontPx` 72 — 2026-12-14) 초록 이름표(`HireCard.RoleName`, 폰트 `TmoneyRoundWindExtraBold SDF`를 불러온 폰트에서 찾음, 없으면 기본 폰트 굵게), 없으면 숨김. 노란 링은 꾹 누를 때만. 값 `임시`.
- **놓을 수 있는 자리** (2026-12-14, 사용자): `ShowDropTarget` → `ShowDropZones` — `RoleFor`가 있는 `InteractionZone.Active`의 `WorldRect` 전부 + 탈 수 있는 주차 지게차(`ForkliftYard.BoardRects`)를 `FloorMarks`에 매 프레임 다시 그림(노랑, `lastGround`가 든 곳은 초록), 놓일 지점 = `DecalBatch.AddRing` 원판. 둘 다 `PullToCamera`만큼 당겨 높은 선반 뒤도 보임. `TruckPickupZone`은 팔레트 존 안이라 안 그림. 놓기 · 취소 때 `HideDropZones`.
- **선반보다 앞** (2026-12-13, 사용자): `DragTo`에 넘기는 자리를 카메라 쪽으로 `PullToCamera` 30m 당긴다 — 벽 · 선반(12.55m) · 용량 글자보다 앞. 직교 카메라라 화면 자리는 같고, 놓을 자리 `lastGround`는 당기기 전 값.
- **역할**: 알바 끌어다 배치 (M24-5, 2026-11-28 — 엑셀 '배치'). 게임 화면에서 알바(화면 위치 60px 안)를 누르면 잡아 끌고, 놓은 자리의 존으로 직무를 바꾼다. **바뀜** (2026-12-01, 사용자): **꾹 누르기 0.35초**로 잡는다 — 누르는 동안 알바 머리 위 노란 링이 참(코드로 그린 고리, 화면 오버레이 캔버스), 20px 넘게 움직이거나 떼면 취소(손가락은 그동안 차지하지 않아 화면 이동 · 조이스틱이 씀), 다 차면 손가락을 차지하고 `FloatingJoystick`은 그 손가락을 놓는다. 값 `임시`. 작업 자리에 놓을 때마다 정적 `Assigned` +1 (튜토리얼 끝 단계, M29-1).

- **동작**: `PointerInput` Began → 가장 가까운 알바 `BeginDrag`(일 멈춤 · 예약 풀기) → 손가락 아래 바닥(y = 0 평면)으로 `DragTo`(= `Warp`) → 손을 떼면 `InteractionZone.FindAt`으로 존을 찾아 `RoleFor` → `EndDrag()` → `StaffService.Assign`. 존이 아니면 제자리 · 직무 그대로. 팝업 등으로 입력이 막히면 취소.

- **직무 매핑**: 하차 팔레트(`Pallet`) · 트럭 옆(`TruckPickupZone`) = 하차, 작업대(`Scan`) · 벨트 스캔 구역 = 스캔, 분류대(`Sorted`) = 운반, 일반 선반 · 트럭 적재 = 상차(2026-12-11 — 옛: 선반 = 운반, 중간 공간 `Loading` = 상차), D 랙 = 지게차(열렸을 때).

- **연결**: GameManager가 있는 씬이 열리면 스스로 생김(`Bootstrap` + `SceneManager.sceneLoaded` — 씬을 다시 열어도(세이브 지우고 다시 시작) 다시 생김, 2026-12-03). `[DefaultExecutionOrder(-50)]` — 같은 프레임에 조이스틱보다 먼저 손가락을 잡고, `FloatingJoystick`은 `ClaimsPointer`인 손가락을 건너뛴다.

- **주의**: 근무 파트는 바꾸지 않음(지금 근무 중인 알바만 잡힘). 대기실(Idle) 알바도 잡아서 작업 존에 놓으면 그 직무로. 존 종류를 새로 만들면 `RoleFor`에 넣어야 놓을 자리로 보인다.



#### FloatingJoystick

[Controls/FloatingJoystick.cs](../Scripts/Controls/FloatingJoystick.cs)

- **역할**: UI가 아닌 곳을 누르면 그 자리에 나타나는 조이스틱. `Value`(크기 0~1)를 낸다.

- **동작**: 누른 포인터 id를 붙잡고 따라간다. 반경은 1920×1080 기준 px(`joystickRadius`). 입력이 막힌 상태이거나 `InputEnabled = false`(자유 카메라)면 놓는다.



#### CameraRig

- **2026-12-16 (해제)**: 알바 지켜보기는 `StaffInfoSheet.Hide`가 풂 — 시트가 열린 채 바닥을 탭하면 닫히며 플레이어로, UI(시점 회전 등) 탭은 그대로.
- **2026-12-16**: `Watch(Transform)` = 알바 지켜보기(추적 대상을 그 알바로, null이면 플레이어). `StaffDragger` 탭이 부르고 같은 알바를 다시 탭하면 풀림. 자유 모드로 바뀌거나 알바가 꺼지면 플레이어로.
[Cameras/CameraRig.cs](../Scripts/Cameras/CameraRig.cs)

- **M50-15 (2026-12-14)**: `LookAt(point)` — Toast 탭: 자유 모드로 바꾸고 초점만 `ReturnDuration`(0.4초)에 옮김 → HUD 버튼이 '내 캐릭터로'. 강조 · 위에서 보기 중엔 무시. `ReturnToFollow`는 남은 이동 트윈을 끊고 돌아옴.
- **바뀜 (2026-12-15 사용자)**: 자유 시점에서 초점(화면 가운데)을 건물(열린 칸) + 반 칸 안으로 묶는다(`ClampFocusToSite`) — 건물이 화면에서 사라질 만큼 못 벗어남. 최대 줌아웃 거리는 기획 결정 대기.
- **역할**: 쿼터뷰 카메라. `Main Camera`에 붙는다. **바뀜** (2026-12-01): 자유 카메라 화면 이동은 알바를 잡은 손가락(`StaffDragger.ClaimsPointer`)을 쓰지 않는다 — 카메라 모드에서 알바 끌기와 화면 이동이 같이 되던 것.

- **M31-5 (2026-11-30)**: `BeginTopDown(area, 시간, pitch = 90, yaw = 0)` — 위에서 보기 각도를 받는다(벨트 = 수직 90, 오브젝트 배치 = `PlacementCameraConfig` 60°). `ApplyCamera`가 config 각도 ↔ `topDownPitch` · `topDownYaw`를 섞는다.

- **M43-3 (2026-12-08)**: `BeginTopDown(..., turns = true)`면 위에서 보기 yaw에 시점 회전 `yawOffset`을 더한다(오브젝트 배치 화면만 — 벨트는 그대로). 배치 화면 [시점 회전]이 `RotateClockwise`를 부르므로 나가도 돌린 시점 유지.
- **앞면 −50m** (2026-12-13): 직교일 때 `nearClipPlane` = `OrthographicNear`(−50) — 카메라보다 앞 · 위로 나온 높은 선반이 잘려 검은 속이 보이던 것. `StaffDragger.PullToCamera`가 카메라 뒤까지 당기므로 짝.

- **동작**:

  - **추적 모드**: 초점이 플레이어를 `SmoothDamp`로 따라가고, 카메라는 초점에서 `pitch` · `yaw` · 거리만큼 떨어진다.

  - **튜토리얼 강조** (M13-17): `Spotlight(point, zoom, duration)` = 초점을 대상으로 · 거리를 기본 × zoom으로 (unscaled, 멈춘 시간에도), 그동안 추적 안 함. `EndSpotlight()` = 추적 복귀 (`ReturnToFollow`도 unscaled).

  - **자유 모드**: 한 손가락 드래그로 이동(손가락 아래 바닥 지점이 따라오게), 두 손가락 핀치나 마우스 휠로 줌.

  - 추적으로 돌아갈 때는 0.4초 동안 부드럽게 복귀한다.

- **주의**: `[ExecuteAlways]` — Play 전에도 config대로 플레이어를 비춘다. 값이 같으면 Transform을 건드리지 않아 씬이 수정된 것으로 표시되지 않는다. 조이스틱 방향 변환용 `Yaw`를 `PlayerMover`에 제공한다.

- **가상 빛** (2026-12-05, 최적화 2차 4.1): 씬 방향광의 색 × 세기(`.linear`) · 방향을 전역 `_APC_LightColor` · `_APC_ShadeDir`로 넣는다(Play 전에도, 시점 회전 `Quarter` 때 방향 다시) — `APC/Flat`(`_LAMBERT`) · `APC/Toon`이 읽는다. Play 중엔 방향광 컴포넌트를 **끈다**(어떤 셰이더도 안 읽음, 씬 파일은 그대로 — `BakedShadows`는 방향만 읽음).



#### PlayerMover

[Characters/PlayerMover.cs](../Scripts/Characters/PlayerMover.cs)

- **역할**: 조이스틱 입력으로 플레이어(CharacterController)를 움직인다.

- **동작**: 속도 = 입력 크기 × `PlayerUpgrades.MoveSpeed`(기본 `PlayerConfig.moveSpeed`), 방향은 카메라 Yaw 기준. 이동 전에 `ClampToSite`가 다음 위치가 열린 칸 안인지 확인하고, 막히면 X축 또는 Z축 한쪽으로만 움직여 벽을 따라 미끄러진다. 중력 처리 포함.

- **든 물건 벽 뚫림 막기** (2026-11-19): 빈손이면 반지름 = 몸(`controller.radius` 0.4). 상자를 들었거나 도구가 켜져 있으면 반지름 = `CarryReach()`(든 상자 · `PlayerSetup.ToolRenderers`의 렌더러 로컬 경계 꼭짓점 중 몸 중심에서 수평으로 가장 먼 거리 — 맨손 3개 0.78 · 구루마 1.52 · 롤테이너 1.32m) + `PlayerConfig.wallClearance`(0.25, 벽 조각이 경계 안쪽으로 들어온 두께). 방향 없는 원이라 벽 앞에서 돌아도 안 뚫린다. 이미 그 안쪽이면(벽 옆에서 집음 · 업그레이드) 0.05m씩 줄여 지금 여유를 찾고 그보다 더 다가가지 못하게만 막는다 (+0.01로 재서 프레임마다 밀려들지 않음).

- **벽 거리 기반 (2026-11-27)**: 벽은 콜라이더 없이 이 거리 검사로만 막는다(물리 부하 없음). ① 맨손도 반지름 = 몸 0.4 + `wallClearance` 0.25 — 몸이 벽에 파묻히던 것. ② `KeepOffWalls(이동 전 위치)`: `controller.Move` 뒤 이번 프레임 벽 거리(`wallRadius`)를 어기면(이동 전엔 지켰을 때만) 수평 위치를 이동 전으로 되돌린다(CharacterController 껐다 켬) — 벽 근처 소품 BoxCollider(정수기 · 소파 등)에 비비면 CharacterController가 옆으로 밀어 벽을 넘던 것.

- **주의**: 몸이 이미 칸 밖에 있으면(순간이동 등) 돌아올 수 있게 막지 않는다. 상자가 날아오는 중(점프 연출)에는 아직 몸 가까이에 있어 덜 막는다. 알바(네비메시)는 해당 없음. `MoveAmount` · `IsRunning`은 애니메이션용이다.



#### PlayerSetup

[Characters/PlayerSetup.cs](../Scripts/Characters/PlayerSetup.cs)

- **역할**: `PlayerConfig` 값을 `CarryStack`(최대 적재 = `PlayerUpgrades.Capacity`, 단계가 오르면 다시 넣음)과 `Interactor`(집기 간격, 대기 시간)에 넣는다. 알바는 `StaffWorker`가 같은 컴포넌트에 스탯 기반 값을 넣는다.

- **동작**: **M32-1부터 카트 밀기 삭제** — `tools`(씬 Player `Tools/Wagon` · `Tools/Rolltainer`)는 Start에서 늘 끄고, `PushTool` 0 · 손 앵커 · `ToolRenderers` 빈 배열. 단계가 오르면 `CarryStack.SetCapacity`만 다시 넣는다. `ToolShadow` · 도구 모델은 안 쓰지만 남아 있음.



#### CharacterAnimator

[Characters/CharacterAnimator.cs](../Scripts/Characters/CharacterAnimator.cs)

- **역할**: 캐릭터 모델 애니 (플레이어 · 알바 공용). 상태 = 빈손 `idle` / `walk`, 맨손으로 들기 `carry_idle` / `carry_move`, 밀기 도구(`UsePush`) `idle` / `push` (M14-4, 서기 / 걷기).

- **지게차** (M11-8): `UseRiding`이면 늘 `riding` (컨트롤러 상태는 `CharacterArt.PrepareAssets`가 더함).
- **잡혀 끌림** (2026-12-04): `UseHandling`이면 늘 `handling` — 다른 모든 상태보다 먼저. `StaffWorker.BeginDrag` · `EndDrag`가 켜고 끈다. 지게차 탄 알바는 안 켬(탄 모습 그대로, 2026-12-10).
- **수리** (2026-12-12): `UsePacking`이면 `packing`(컨트롤러 상태 추가) — `handling` 다음, `riding`보다 먼저. `StorageRepair`가 켜고 끈다.
- **지붕 자르기** (2026-12-10): `UseRiding` 동안 자식 SkinnedMeshRenderer 전부에 MPB `_ClipY` = 내 높이 + `RoofClipHeight` 1.66m `임시`(지게차 지붕 1.77) — `APC/Toon`이 그보다 높은 정점을 그 높이로 눌러(외곽선 · 그림자 포함) 지붕 위 머리 · 코스튬이 안 보임. 안 탈 때 100000. 값이 바뀔 때만 넣고, 한 번도 안 탄 캐릭터는 건너뜀.

- **패킹** (2026-11-19): 멈춰 있고 `Interactor.CurrentZone`이 `RepackTable`이며 그 테이블이 `IsTicking`(게이지를 채우는 중)이면 `packing`(루프, `Character.controller`에 MCP로 더함). 컨트롤러에 상태가 없으면 건너뜀(`HasState`).

- **밀기 애니** (2026-11-18): `PushTool`(`PlayerSetup`이 적재 도구 단계로 넣음) 1 = `push_wagon_idle` / `push_wagon`, 2 = `push_rolltainer_idle` / `push_rolltainer` (옛 `UsePush` · `push` 삭제).

- **동작**: `LateUpdate`에서 위치 변화로 실제 속도를 재고(`moveThreshold` 0.15 m/s), 상태가 바뀔 때만 `CrossFadeInFixedTime`(0.12초). Animator는 자식 중 켜진 모델의 것을 찾는다 (알바 모델 교체 대응). `Time.deltaTime` 0(팝업 멈춤)이면 그대로.

- **연결**: `stack`(`CarryStack`), 컨트롤러 `Assets/Art/Model/Ani/Character.controller`(상태 이름 = 클립 이름). 만들기는 `CharacterArt`(에디터).



### 4.4 Interaction — 상호작용 존



새 존은 거의 항상 `CargoZone` 또는 `GaugeZone`을 상속해서 만든다. [5.1](#51-새-운반-존-만들기), [5.2](#52-새-게이지-존-만들기) 참고.



#### Interactor

[Interaction/Interactor.cs](../Scripts/Interaction/Interactor.cs)

- **바뀜 (R3-1, 2026-12-18)**: 정적 `All` 삭제 → `Registry<Interactor>` (`CarriedIndex` · `TruckPickupZone` 금 회수 · `TutorialGuide` 플레이어 찾기 · `BeltPlacer.PushPeopleOff`)

- **M46-7**: `WorkSpeed`(기본 1, 플레이어 = 사장 작업 속도) — `CargoZone` 옮기기 타이머 · `StorageZone` 분류 · `StorageRepair` 직접 수리에 곱한다
- **역할**: 존과 상호작용하는 주체 (플레이어, 알바). [3.1](#31-한-프레임의-상호작용)의 흐름을 실행한다.

- **동작**: 멈춤은 **위치 변화**로 판단하므로 조이스틱이든 네비메시든 같은 규칙이 적용된다. `IsStill`(이번 프레임 멈춤), `IsReady`(대기 시간 이상 멈춤), `ReadyProgress`(0~1, 바닥 색 표시용). 상호작용 조건이 깨지면 `TransferTimer`를 간격만큼 채워 둬서, 다시 시작할 때 첫 1개는 바로 옮긴다. 지금 존 = `InteractionZone.FindAt`, 단 알바(`RestrictToTarget`)는 `Target`이 그 자리를 덮으면 `Target` 먼저 (2026-12-02 — 존이 겹친 곳의 작업 자리에서 이웃 선반 존에 잡혀 영영 못 내려놓았음).

- **연결**: `CarryStack` 참조 필요. `Interactor.All`로 모든 interactor를 셀 수 있다.

- **플레이어 규칙** (`ConfigureRules(taskLock, switchCooldown)`, PlayerSetup이 켬, 알바는 끔):

  - `Worked`(event, M27-2) · `NotifyWork(n)`: 일 1번(`NotifyTransfer` 집기 · 내려놓기 = 1, 스캔 자리 · 선반 검수가 상자 수만큼 부름) — 알바 스트레스. **바뀜 (M44-1)**: 스트레스가 시간으로 바뀌어 지금은 구독하는 곳 없음(M45에서 스캔 · 검수와 함께 정리).

  - `Accuracy` (M25-1): 스캔 정확도 % — 플레이어 100, 알바는 `StaffWorker.Setup`이 스탯 정확도로. 스캔 자리가 `RevealUnsorted` · `RevealOne`에 넘긴다.

  - `CanTransfer(drop)` / `NotifyTransfer(drop)`: 내려놓기 ↔ 집기를 바꿀 때 `switchCooldown`(0.5초) 동안 막는다.

  - `CanPickOrigin(origin)`: **작업 고정** — 들고 있는 화물이 모두 그 출처일 때만 더 집는다 (손이 비면 무엇이든).

- **알바 규칙** (M6, 알바는 `ConfigureRules`를 부르지 않는다):

  - `RestrictToTarget` + `Target`: `Target` 존에서만 상호작용한다. 지나가거나 기다리다 걸린 다른 존은 무시하고 바닥 색도 밝히지 않는다.

  - `AllowDrop` / `AllowPick`: 작업 종류에 맞춰 끈다 (예: 하차 알바는 팔레트에서 집지 않음). `CanTransfer`에서 확인한다.

  - `OwnReservation` · `Reserved(존, 품목)` (2026-11-26): 알바가 그 존에 잡아 둔 예약 수(트럭 예약은 품목 무관, 대상 존이 아니면 0). 존(`ShelfZone` · `TruckPickupZone` · `StorageZone`)이 내줄 때 남의 예약만 빼도록 더한다. 플레이어는 null → 0.



#### FloorMarks

[Interaction/FloorMarks.cs](../Scripts/Interaction/FloorMarks.cs) (2026-12-14)

- **역할**: 바닥 사각 표시(옅은 칠 + 진한 테두리) 메시 하나. 선반 상호작용 자리 · 알바를 끄는 동안 놓을 자리.
- **동작**: `Create(부모)` → `Clear` · `Add(Rect, 색, 칠 진하기)` · `Apply`. 사각형은 부모 로컬 XZ, 높이 0.06m. 재질 = `LogisticsConfig.BeltOverlayMaterial`(정점 색).
- **연결**: `ShelfZone`(한 번 그림), `StaffDragger`(끄는 동안 매 프레임).

#### InteractionZone (추상)

[Interaction/InteractionZone.cs](../Scripts/Interaction/InteractionZone.cs)

- **역할**: 모든 존의 바탕. 영역(`size`, 루트 기준 XZ 사각형), 안에 있는 interactor 목록, 바닥 색 표시, 작업 지점(`Slots`, 자식 `WorkSlot`). `Active`로 켜진 모든 존을 본다.
- **R9-4 (2026-12-22)**: 옛 `Update` → `OnUpdate`(자식은 override, `base.OnUpdate()`). `Ticker`에는 사람이 있는 동안만 든다(`Enter` · `Exit` · `OnEnable`에서 `RefreshTick`). 사람이 없어도 돌아야 하는 존은 `AlwaysUpdates` = true(스캔 팔레트 · 금 존).

- **동작**: `FindAt(위치)`는 등록된 존을 순서대로 보고 처음 맞는 것을 돌려준다 — 존 바닥 사각형(`WorldRect`)을 프레임마다 한 번 계산해 두고 비교 (2026-11-25, 사람마다 `InverseTransformPoint`면 알바 100명 × 존 193개 = 5ms). 존이 켜지고 꺼지면 다시 계산. `Active`(List) · `Slots`(배열)는 foreach 박싱을 없애려고 구체 타입 — 읽기만 한다. 바닥 색은 `FloorProgress`에 따라 idle → active로 바뀐다 (`MaterialPropertyBlock`으로 재질 복사 없이).

- **하위 클래스가 정하는 것**: `Tick`(필수), `WaitsForReadyDelay`, `TicksWhileMoving`(true면 멈추지 않아도 Tick — 쓰레기장, M13-11), `FloorProgress`, `OnEnter`/`OnExit`.

- **겹침 확인**: `WorldRect`(바닥 사각형), `AnyOverlap(rect)`(어떤 존과든 겹치나 — 나중에 놓는 패드 자리 찾기), `FootprintRect(transform, half)`(로컬 사각형 → 월드).

- **주의**: 루트 크기(scale)는 1로 둔다. `OnEnable`/`OnDisable`/`Update`를 덮어쓸 때는 `base.` 호출을 잊지 않는다.

- **바닥 판 없음** (2026-11-17): 확장 패드 말고는 `floor`가 비어 있고(판 · 바닥 글자 · 바닥 게이지 삭제) 영역은 **에디터 기즈모**(노란 선 상자, `OnDrawGizmos`)로만 보인다. `BuildKit.Zone`도 구매 패드에만 판 · 글자를 만든다.



#### CargoZone (추상)

[Interaction/CargoZone.cs](../Scripts/Interaction/CargoZone.cs)

- **M46-7**: 옮기기 타이머에 `who.WorkSpeed`를 곱함. **M46-6**: `ReadyToReceive`(기본 true) — false면 내려놓기만 기다림(상차 트럭 싣는 속도)
- **역할**: 화물을 간격마다 1개씩 옮기는 존. **내려놓기가 집기보다 우선**이다.

- **하위 클래스가 정하는 것**: `CanReceive`(받을 수 있나) / `Receive`(받아서 보관) / `TryGive`(줄 화물 꺼내기) / **`GiveOrigin`(주는 화물의 출처 — 작업 고정 확인용, 주는 존은 꼭 지정)**. 받기만 하는 존은 `TryGive`를, 주기만 하는 존은 `CanReceive`를 덮어쓰지 않으면 된다.

- **되돌려놓기 핑퐁 막기** (2026-12-02): `TryTransfer` — 이 칸에서 집은 뒤(`Interactor.PickedHere`)에는 `GiveOrigin` 상자를 다시 내려놓지 않고, 되돌려 놓은 뒤(`ReturnedHere`)에는 다시 집지 않는다. 두 표시는 `Interactor.SetZone`에서 다른 칸으로 옮길 때 지운다. 되돌려 받는 조건은 `StorageZone` · `ShelfZone.CanReceive`(플레이어만, `Cargo.TakenFrom`이 그 팔레트 · 선반).

- **플레이어 규칙**: 내려놓기 · 집기 전에 `Interactor.CanTransfer`(전환 쿨타임), 집기 전에 `Interactor.CanPickOrigin(GiveOrigin)`(작업 고정)을 확인한다. 쓰레기는 Origin `Trash`라 작업 고정으로 상자와 섞이지 않는다.

- **`IgnoresCarryCapacity`**: true면 적재 수(손 3 · 구루마 8 …)를 넘어서도 준다 — 상한은 `TryGive`가 정함 (쓰레기 출력 = `trashCarryMax` 12). `CarryStack.TryAdd(cargo, ignoreCapacity)`.

- **알바 판단용**: `CanReceiveAny(who)`(들고 있는 것 중 받을 것이 있나), `virtual HasCargoFor(who)`(줄 것이 있나 — 꺼내지 않고 확인만). 하위 클래스는 `HasCargoFor`를 구현한다.

- **알림** (M13-3): 화물을 들고 하나도 못 내려놓으면 `virtual OnNothingDropped(who)`를 부른다. `Notice(who, template, position, text)` = 플레이어만(`RestrictToTarget`이 아닐 때), 존마다 1.5초에 한 번 `FloatingNotice`.

- **주의**: `Receive`에서는 화물이 이미 스택에서 빠진 상태다. 날아가는 연출은 받는 쪽(`CargoPile.Add`, `CarryStack.TryAdd`)이 한다.



#### WorkSlot

[Interaction/WorkSlot.cs](../Scripts/Interaction/WorkSlot.cs)

- **역할**: 알바 **서는 위치 후보** (2026-11-19 개편, 예약 삭제). 존 프리팹 안에 1~5개 둔다. 알바는 후보 중 다른 알바가 `standSpacing` 안에 가장 적은 곳(같으면 가까운 곳)에 서고, 모두 차 있으면 존 안에서 비켜 선다 (`StaffWorker.ChooseStand`). 자리가 없다고 일을 못 하지 않는다 ([GDD 11.4](GDD.md#114-작업-ai-상태-머신-1순위)).

- **동작**: 데이터 없음 — 위치만. 화면에는 보이지 않고 Scene 뷰 기즈모로만 보인다. 재포장 테이블 1명 제한은 `RepackTable.TryClaim`이 한다.

- **연결**: `InteractionZone.Slots`로 찾는다. `StaffWorker`가 쓴다. 기본 배치는 `StandardModules.WorkSlots(zone, offsets)`.

- **주의**: 존 사각형 안에 둬야 한다 (알바가 서면 그 존이 잡히도록). 플레이어는 슬롯과 무관하다.



#### GaugeZone (추상)

[Interaction/GaugeZone.cs](../Scripts/Interaction/GaugeZone.cs)

- **역할**: 멈춰 있으면 게이지가 차고, 다 차면 `OnCompleted`를 한 번 부르는 존. 계약 PC, 구매 패드가 상속한다.

- **동작**: `Progress`(0~1, R3). 움직이거나 나가면 멈추고 진행도는 유지된다. 처음부터 다시 하려면 `ResetGauge()`.

- **덮어쓸 수 있는 것**: `Advance`(진행 계산 — 구매 패드는 넣은 돈만큼 진행), `CanProgress`, `Duration`(코드에서 config 값으로 설정).

- **주의**: 다 찬 뒤에는 `ResetGauge` 전까지 다시 완료되지 않는다. `ContractPC`는 `OnExit`에서 되돌려, 존을 나갔다 들어오면 다시 열린다. 여럿이 서 있어도 **한 프레임에 한 번만** 진행한다 (`lastTickFrame`, 플레이어 + 알바 = 1배, M13-12).



#### PurchasePad (추상)

[Interaction/PurchasePad.cs](../Scripts/Interaction/PurchasePad.cs)

- **역할**: 구매 패드의 바탕 (GDD 9.2). 하위 클래스: `ExpansionPad`(모듈 해금 발판). `GaugeZone`을 상속해 **진행도 = 낸 금액 / 비용**으로 바꾼 것.

- **동작**: 멈춰 서 있으면 `비용 × deltaTime / padFillDuration(1.5초)`씩 `Wallet.SpendUpTo`로 낸다. 모자라면 가진 만큼만 내고 멈추며 낸 금액은 유지된다. 다 차면 `OnPurchased` → XP(`xpPurchase` +3) → 작아지며 사라짐. 남은 금액은 `costLabel`에 표시. 돈이 들어가는 동안 `moneyInterval`(0.07초)마다 `bounceTarget`(UnlockBox)이 통통 튀고 몸에서 `moneyPrefab`(CashBundle)이 포물선으로 박스에 빨려 들어간다 (2026-11-19, 날아간 다발은 Destroy).

- **하위 클래스가 정하는 것**: `SetupPad(이름, 비용)` 호출, `OnPurchased`(시설 생성 · 해금 등).

- **주의**: `CashCollector`가 있는 대상(플레이어)만 돈을 낸다. 업그레이드 · 시설 구매 패드(M8, M10)도 이걸 상속한다.



#### GaugeRingView

[Interaction/GaugeRingView.cs](../Scripts/Interaction/GaugeRingView.cs)

- **역할**: 게이지 존 바닥의 원형 게이지. `Progress`를 구독해 Image `fillAmount`에 반영한다. `BuildKit.GaugeRing`이 만든다. **확장 패드만 쓴다** (2026-11-17, 나머지는 `HeadGaugeBar`).



#### HeadGaugeBar

[Interaction/HeadGaugeBar.cs](../Scripts/Interaction/HeadGaugeBar.cs)

- **역할**: 머리 위 가로 게이지 막대 (2026-11-17). 씬 Player에 붙고 자식 `HeadGauge`(월드 캔버스, y 1.9, 1.2 × 0.18m, `Fill` = Filled · Horizontal)를 쓴다.

- **동작**: `Interactor.CurrentZone`이 `GaugeZone`(구매 패드 제외)이고 진행도가 0~1 사이일 때만 켜고, 매 프레임 카메라 쪽을 본다. 대상 = 고용 · 업그레이드 책상, 재포장 테이블.
- **바뀜 (2026-12-11 사용자)**: 맨 앞에 그림 — `Start`에서 막대 아래 모든 `Image`에 공용 재질 `HeadGaugeOnTop`(`UI/Default` 복사, `unity_GUIZTestMode` = Always)을 씀. 손에 든 쓰레기 · 상자 · 벽에 가리지 않음.

- **주의**: 알바 머리 위에는 없다 (플레이어만).



### 4.5 Logistics — 물류



#### Cargo

[Logistics/Cargo.cs](../Scripts/Logistics/Cargo.cs)

- **역할**: 화물 1개. 품목(`Item`), 상태(`State`: Normal / Return(찌그러짐) / Trash(포장 쓰레기)), 출처(`Origin`: None / Truck / Storage / Shelf / ReturnPallet(반품 팔레트에서 꺼냄) / Trash), `HeightScale`(쌓기 높이 배율), `Repacked`(찌그러진 상자를 재포장한 일반 상자), `Home`(트럭에서 꺼낸 화물이 가야 할 하차 칸 공간, `TruckPickupZone`이 넣음 — 하차 칸마다 따로, M13-2).

- **동작**: 루트는 위치 이동(DOTween), 자식 `Visual`은 흔들림 · 펀치만 받는다. **모델(M15-2)**: 상태에 맞는 모델(일반 = `Item.BoxModel`, 찌그러진 = `Item.ReturnModel`, 쓰레기 = `trashModel`)을 `Visual` 아래에 처음 한 번 만들고(바닥 중앙을 원점에, `modelMaterial` M_Prop, 그림자 끔, 충돌체 지움) 켜고 끈다 — 풀에서 다시 써도 그대로. 모델이 있으면 옛 `Box` · `Tape`를 끄고 `HeightScale` = 모델 높이 / `CarryConfig.BoxHeight`(0.3). 금은 `goldModel` 그대로. 모델이 없을 때만 아래 옛 모양. 옛 색은 `MaterialPropertyBlock` — 테이프 = 품목 색(찌그러진 상자도 원래 색 띠), 상자(`boxRenderer`) = 기본 재질(찌그러진 = 회색, 재포장 필요 = 밝은 회색 · `Visual` 높이 0.6배, 쓰레기 = 회갈색 · 높이 0.25배 · 띠 숨김 — 임시 모양, GDD 7.7 · 7.9). `Repack()` = 같은 품목(색) Normal 상자 + `Repacked` — 겉모습은 일반 상자 (M13-10).

- **분류 전 상자** (M45-2, 2026-12-10): `MarkUnsorted(item)` = 하차 때 색을 정하고 `Unsorted` 표시만 — 겉모습은 그 색 상자 그대로(옛 미분류 모델 `UnsortedBoxModel` · 윗면 `?` 삭제). `Reveal(item, state, delay)` = 분류됨. 검수(`Inspected` · `TrueItem` · `Inspect()` · 체크 표시)는 삭제. `Restore`는 R9-1에서 삭제(더미의 `SetInfo`가 대신).

- **펀치** (2026-12-08): `Punch(amount, duration)` = `Visual`을 기본 크기(모델 · 금 1, 옛 상자 1 × HeightScale × 1)로 되돌린 뒤 통 튀기. 분류(`Reveal`) · `CargoPile` · `CarryStack` 쌓기가 모두 이걸 씀 — 펀치끼리 겹치면 부푼 크기에 멈추던 버그.
- **데이터** (R9-1, 2026-12-22): 값은 `CargoInfo info` 하나에 — `Info`(ref readonly)로 내주고 `Item` · `State` · `Origin` · `Home` · `LandedAt` · `TakenFrom` · `Unsorted`는 그 필드를 읽고 씀. `Become(in info)` = 더미에서 꺼낼 때 값을 넣고 모양을 맞춤. 옛 `SetCut`(선반 구멍)은 삭제 — 더미 위 상자는 `CargoRenderer`가 컷 머티리얼로 그림.

- **주의**: **`Instantiate`/`Destroy` 하지 않는다.** `CargoPool.Instance.Spawn`으로 꺼내고 `Release()`로 돌려준다. 반환 시 트윈 · 상태 · Origin이 모두 초기화된다.



#### CargoPool

[Logistics/CargoPool.cs](../Scripts/Logistics/CargoPool.cs)

- **역할**: 화물 오브젝트 풀 (Unity `ObjectPool`). 시작할 때 40개를 미리 만든다.

- **동작**: `Spawn(item, state, parent, localPosition)`.



#### CarriedIndex (2026-11-26)

- **바뀜 (R3-1, 2026-12-18)**: 정적 클래스 → 씬 서비스(`GameLifetimeScope` Scoped, 생성자 `Registry<Interactor>`). `Count` · `Unsorted` · `TruckCargoHeadingTo`는 인스턴스, 받는 쪽 `[Inject] CarriedIndex`(`Warehouse` · `SharedStorage` · `TruckPickupZone`). `HeldByPlayer`만 정적

[Logistics/CarriedIndex.cs](../Scripts/Logistics/CarriedIndex.cs)

- **추가** (2026-12-02, M35-3): `HeldByPlayer(who, item, origin, unsortedOnly)` = 플레이어 손 상자 수(알바면 0 — 이미 집계에 있음). `SharedStorage.CanGive` · `ShelfZone.TryGive`가 플레이어 집기 한도에서 뺀다 (놓을 곳 없는 상자를 들지 않게).

- **역할**: 플레이어 · 알바가 손에 든 화물 집계 (정적). 알바 판단마다 `Interactor.All` × 스택을 다시 세던 것을 한 번 세어 둔다. **바뀜** (2026-12-01, 사용자): 플레이어가 든 상자는 세지 않는다(`RestrictToTarget` = 알바만) — 세면 선반 빈자리 · 상차 수요가 그만큼 찬 것으로 잡혀 알바가 멈췄다.

- **동작**: `Count(item, origin)`(→ `Warehouse.CountCarried`), `Unsorted`(→ `SharedStorage.ScanAllowance`), `Returns(origin)`(→ `SharedStorage.Allowance`), `TruckCargoHeadingTo(storage)`(→ `TruckPickupZone.Room`). `CarryStack.Version` 또는 프레임이 바뀌면 다시 센다.

- **주의**: 벨트 위 화물은 세지 않는다(부르는 쪽이 `ConveyorBelt.CountOnBelts`를 더함). 스택 안 화물의 `Item` · `Origin` · `Home` · `State`를 들고 있는 동안 바꾸면 같은 프레임 안에서는 반영이 안 된다 — 지금은 모두 스택에 넣기 전에 정한다.



#### CarryStack

[Logistics/CarryStack.cs](../Scripts/Logistics/CarryStack.cs)

- **고친 버그 (2026-12-14)**: 든 상자 크기가 들쭉날쭉 — `Bounce`로 `anchor` 크기가 1이 아닐 때 `SetParent(anchor, true)`하면 되돌리는 크기가 상자에 남음 → 붙인 뒤 `localScale` = 1. `anchor`의 월드 크기는 늘 1이어야 한다.

- **역할**: 운반 스택. 플레이어와 알바가 같이 쓴다. 품목이 섞여도 된다. 바닥(`anchor`)은 맨손 = 손 바로 위 `(0, 0.55, 0.45)`(M14-4, 큰 머리를 피해 앞으로), 도구 = 도구 바닥. **바뀜** (2026-12-09): `UseAnchor(anchor, perSide, spacing)` — perSide > 1이면 한 층 perSide × perSide 격자로 깔고 위로(층 높이 = `BoxHeight`, 기울기도 층 단위). 지게차 = `StaffWorker.forkliftGrid` 2 · `forkliftSpacing` 0.6 `임시`. `UseAnchor(null)` = 처음 바닥(머리 위)으로 — 지게차에서 내리면.

- **동작**:

  - static `Version`: 어느 스택이든 화물이 들어오거나 나가거나 스택이 켜지고 꺼지면 +1 (`CarriedIndex`가 다시 셈, 2026-11-26)

  - `UseAnchor(새 바닥)`: 든 상자를 새 바닥으로 옮겨 다시 쌓는다 (맨손 ↔ 구루마 · 롤테이너)

  - `TryAdd(cargo, ignoreCapacity)`: 포물선으로 날아와 맨 위에 착지. 칸 높이 = 아래 화물들의 `HeightScale × BoxHeight` 합 (쓰레기는 촘촘히, M13-11)

  - `TakeTopMatching(조건)`: 위에서부터 조건에 맞는 화물을 빼고, 위 상자들을 내려앉힘

  - 매 프레임 관성 기울기: 이동 반대쪽으로 기울고 스프링으로 돌아옴. 층 i 오프셋 = 기울기 × `CarryConfig.LeanFactor(i)`((i + 1) × `leanCurve`) — 많이 쌓을수록 곡선으로 더 휜다(2026-11-19). `tiltAlongCurve`면 상자 `Visual`이 아래 상자에서 이어진 방향으로 기운다 (뺄 때 회전 되돌림).

  - 넣고 뺄 때 출렁 연출

- **연결**: `Count` · `Capacity`(R3)를 `CarryMaxIndicator`가 구독한다.

- **주의**: `anchor`는 출렁 연출로 크기가 바뀌므로 다른 오브젝트를 자식으로 두지 않는다.



#### CarryMaxIndicator

[Logistics/CarryMaxIndicator.cs](../Scripts/Logistics/CarryMaxIndicator.cs)

- **역할**: 스택이 가득 차면 **머리 위**(`headHeight` 2.2m, 상자 수와 상관없이)에 MAX 그림을 띄우고 맥박처럼 커졌다 작아진다. `label` = 아무 `Component` — 지금은 씬 Player `MaxIcon`(루트, 연출로 1배 기준) / 자식 `Sprite`(SpriteRenderer `Art/Temp/max`, 높이 1.3m) (2026-11-18, 옛 TMP 'MAX' 글자 대체).
- **주의**: 머리 위 그대로면 든 상자에 가려서, 카메라 쪽으로 `towardCamera` 5m 당겨 상자보다 앞에 그린다 (화면 위치는 거의 그대로). `sideOffset`(화면 옆으로 비키기)은 0 (2026-12-14 사용자 `임시`).



#### CargoPile

[Logistics/CargoPile.cs](../Scripts/Logistics/CargoPile.cs)

- **역할**: 시설에 쌓인 화물 목록 + 배치 연출 (MonoBehaviour 아님). `SharedStorage`와 `Shelf`가 쓴다.
- **R9-1 (2026-12-22) 데이터 더미**: 칸마다 `Entry`(`CargoInfo` + 날아오는 중이면 `Body` = `Cargo` + 재배치 · 펀치 · 흔들림 오프셋). 착지하면(`Land`) 값을 복사하고 `Cargo`는 풀에 반납, 그 뒤로는 `CargoRenderer`가 그림. `RemoveAt`은 데이터 칸이면 풀에서 `Cargo`를 꺼내 `Become` 후 돌려줌, `Detach` = 분류대에 올린 상자(Body로 남김). 인덱서 `pile[i]`은 `ref readonly CargoInfo`. 그 밖에 `SetInfo` · `Punch(i)` · `SetOffset(i)`(넘침 흔들림) · `SlotHeight` · `DropFrom` · `Relayout` · `Shown`(오너 OnEnable/OnDisable) · `Forget()`(OnDestroy). 처음 `Add` 때 `CargoPool.Drawn`에 등록. 옛 `Items`(List<Cargo>)는 삭제.
- **경계** (R9-1): `Cargo` GameObject = 날아오는 중 · 손에 든(`CarryStack`) · 분류대 위 · 벨트로 뛰어오르는 중 · 넘침으로 흩어지는 중. 더미에 앉은 상자 · 벨트 위 상자 = 데이터(`CargoPile` · `ConveyorBelt`), 그리기 = `CargoRenderer`.

- **동작**: `Add`는 포물선으로 자기 칸에 착지, `RemoveAt`은 뒤 화물들을 앞 칸으로 당긴다. 칸 위치는 생성자에 넘긴 함수가 정한다. 튀는 높이 · 비행 시간 설정(`CarryConfig`)도 생성자의 함수로 쓸 때 읽는다(R2-5 — 일반 클래스라 주입을 못 받음, 옛 `GameManager.Instance`). `TruckPickupZone`(황금 상자)도 쓴다.
- **VisibleMax** (2026-12-13): 0보다 크면 그 순번부터 모델(`Cargo.Visual`)을 숨긴다 — 날아와 앉을 때 숨기고, 앞이 빠져 당겨지면 다시 켬. 빼낸 상자 · 풀로 돌아간 상자는 켬. 개수 · 집기는 그대로. 분류 테이블(`SharedStorage` Scan)이 `LogisticsConfig.ScanTableVisibleMax`(30)로 켠다 — 테이블 오른쪽 빈 판(`Pile` (0.49, 0.73, −0.03))에 1 × 1 한 줄 탑. R9-1부터 진열대 숨은 칸(옛 `Shelf.Packed`)도 이걸로.



#### CargoInfo

[Logistics/CargoInfo.cs](../Scripts/Logistics/CargoInfo.cs) — R9-1 (2026-12-22)

- **역할**: 상자 하나의 값(struct) — `Item` · `State` · `Origin` · `Unsorted` · `Home` · `LandedAt` · `TakenFrom`. `Cargo`와 `CargoPile` 칸이 같이 쓴다.
- **연결**: `IBeltEnd.Wants` · `SharedStorage.CanAccept` · `Wants` · `CanGive` · `OriginOnTake`는 `in CargoInfo`를 받음(상자가 GameObject든 데이터든 같은 판정).



#### CargoRenderer

[Logistics/CargoRenderer.cs](../Scripts/Logistics/CargoRenderer.cs) — R9-2 (2026-12-22)

- **역할**: 더미에 앉은 상자 · 벨트 위 상자를 `Graphics.RenderMeshInstanced`로 그림. 그릴 묶음 = `ICargoDrawn`(`CargoPile` · `ConveyorBelt`, `CargoPool.Drawn`에 스스로 등록) — 더미는 `Visit`(로컬 위치 · 크기), 벨트는 `VisitWorld`(월드 위치 · 방향). VContainer 엔트리 포인트(`ILateTickable`, `GameLifetimeScope`).
- **동작**: 생김새(Look) = (품목, 상태)마다 풀 `Cargo`를 한 번 꺼내 켜진 `MeshRenderer`의 메시 · 서브메시 · 머티리얼(에셋에 Enable GPU Instancing이 켜져 있어야 함 — 꺼져 있으면 에러 로그 + 에디터용 사본) · MPB · 로컬 행렬 · 그림자 · 레이어를 읽고 반납. 묶음 = (부분, 컷). 더미마다 묶음별 행렬 캐시(`PileCache`), `Version` 변경 · 애니메이션 중 · `Root.hasChanged`일 때만 다시 계산, 아무 것도 안 바뀌면 행렬 복사도 건너뜀. 1023개씩 끊어 그림. 컷(`CargoPile.Cut`) = `WallCutout.CutoutOf` 머티리얼 + `ShelfLayer`.
- **연결**: `CargoPool.Drawn`(묶음 목록), `ICargoDrawn.ForEachDrawn`(GameObject가 맡은 상자 · 숨은 칸 제외).
- **주의**: 프레임 할당 0B — 묶음 배열은 `PileCache.LookGroups`(모양마다 하나)에 두고 다시 쓴다(R10: 옛 코드는 움직이는 벨트를 다시 모을 때마다 `new Group[]`, 0.45KB/프레임). 상자 모델을 바꾸면 Play를 다시 시작해야 Look이 새로 읽힘(캐시). **상자 재질 에셋은 GPU Instancing을 켠다**(2026-12-23) — Graphics 설정 Instancing Variants = Strip Unused라 에셋이 꺼져 있으면 빌드에 인스턴싱 변형이 빠져 기기에서 쌓인 상자가 안 보인다(에디터는 보임). `Tests/EditMode/CargoMaterialTests`가 지킴.



#### CargoGizmos

[Logistics/CargoGizmos.cs](../Scripts/Logistics/CargoGizmos.cs)

- **역할**: 쌓이는 자리를 씬 뷰 기즈모로 (2026-11-19). `DrawSlots(root, 칸 위치 함수, 개수, 색, 크기)` — 칸 바닥 중앙마다 와이어 박스, 첫 칸은 채움. `SharedStorage`(노랑, 2층 · 실행 중 용량) · `Shelf`(하늘, 2단 · 실행 중 용량) · `CashZone`(초록, 1층)이 `OnDrawGizmos`에서 부른다. 모듈 프리팹을 열면 보인다.



#### CargoGridLayout

[Data/CargoGridLayout.cs](../Scripts/Data/CargoGridLayout.cs) — R5에서 Data로 옮김(`APC.Data`, 설정 에셋이 씀)

- **역할**: "열 × 행 한 층을 채우고 위로 쌓기" 위치 계산 (구조체). 공용 보관소 팔레트 · 현금 존 · 금덩이 더미가 쓴다. `rowSpacing`(세로 줄 간격, 0이면 `spacing`) — 현금 존 다발 0.65 × 0.36에 맞춰 0.66 · 0.37 (2026-11-19).



#### SharedStorage

[Logistics/SharedStorage.cs](../Scripts/Logistics/SharedStorage.cs)

- **M54-1 · 2 (2026-12-15)**: 분류 작업대 오브젝트(`Assets/Prefabs/Objects/SortStation` — 뿌리 `PlacedObject` + `SortColorCells`, 20 × 20칸(옛 `Module_Scan` 배치) = 가운데 `Buffer`(Scan, 임시 보관함 2 × 2 쌓기 · 존 = 앞 작업대 자리) · 앞 `Bench`(작업대 모델) · (±3, ±3)m 귀퉁이 `Line_Brown · Purple · Blue · Green/Storage`(옛 `SortPallet_*` 풀어 넣음, Sorted, 존 = 라인 + 바깥 두 면 1m · `visibleMax`)). 새 필드 `bench`(작업대 판 자리) · `visibleMax`(0보다 크면 `CargoPile.VisibleMax`). `BeginSort()` = 스캐너가 서면(`StorageZone`) 상자 1개를 판 위로 점프 → `SortOne`이 그 상자(`BenchIndex`)부터 색 라인으로. 같은 작업대 묶음 = `PlacedObject`(없으면 옛 `SiteModule`).
- **역할**: 보관 더미. `kind`(`StorageKind`)로 쓰임이 갈린다 — **Pallet**(하차 칸 공간: 이 칸 트럭에서 꺼낸 화물, 찌그러진 상자 포함), **Returns**(반품 팔레트: 하차 칸 공간에서 꺼낸(Origin Storage) 찌그러진 상자만 받고, 재포장 입력 여유만큼 준다 — Origin ReturnPallet), **RepackInput**(재포장 테이블 입력: Origin ReturnPallet인 찌그러진 상자만 받고 주지 않음), **Trash**(쓰레기 출력: 재포장 테이블만 `Store`, 쓰레기를 Origin Trash로 준다), **Repacked**(재포장 상자 팔레트: 재포장 테이블만 `Store`, 선반 빈자리만큼 준다). 용량은 `LogisticsConfig` (하차 칸 공간 10 · 반품 팔레트 12 · 재포장 입력 6 · 쓰레기 출력 6 · 재포장 팔레트 6). **enum 숫자 고정** (Returns 1 · Repacked 2 · RepackInput 4 · Trash 5, 3 = 삭제된 InspectOutput) — 프리팹에 int로 저장되므로 끼워 넣지 않는다. 팔레트는 하차장 모듈 Content에 붙고, 같은 모듈의 `InboundBay.Storage`가 이것을 가리킨다. 쌓는 자리 = 모든 상자 `layout` 격자 (2026-12-09 큰 상자 삭제 — 옛 보라 절반 크기 · 한 줄 쌓기 `LargePalletScale` 없앰, 보라 분류 팔레트 layout도 2 × 2 · 0.6 · 0.5).

- **2026-12-09 용량 · 넘침**: 하차 팔레트 **500** · layout **3 × 3**(`Module_LotInbound` · `_M`), 스캔 작업대 · 분류대 · 상차 중간 공간 **100** (`LogisticsConfig`). **바뀜 (M45-4, 2026-12-10)**: 분류 대기 칸(작업대) **50** · 색 칸 **25**, 벨트 해금 Lv.2. `Stored` · `DumpAll` = `IOverflowStorage`, 넘침은 `StorageOverflow`.

- **2026-12-02 (플레이 버그 2차)**: `FindForShelves` — 최근 것부터 찾되 **착지한 상자**(`Time.time >= LandedAt`)를 먼저, 날아오는 상자는 쌓인 상자가 없을 때만. `TakeForShelves`가 `Cargo.TakenFrom = this`, `CanTakeBack(상자)` = 자리 있음 + 여기서 집었음 + 출처가 집을 때 그대로 (플레이어 되돌려놓기, `StorageZone.CanReceive`).

- **2026-12-04 (M40-4)**: `BeltRoom` = 용량 − 위 − 이 더미로 바로 들어오는 벨트 위 상자. 벨트 End `Wants` = `CanAccept && BeltRoom > 0`, 분리 지점(`BeltJunction.RoomVia`)이 줄 고를 때도 같은 값.

- **스캔 구역 여러 개** (2026-12-02): 스캔한 상자를 보낼 분류대 = `SortedNear`(인스턴스) — 작업대와 같은 `SiteModule`의 그 색 분류대(자리 있는 것 먼저), 같은 모듈에 그 색이 없을 때만 모든 모듈(`Serves` · `HasOwnSorted`). `ScanRoom(item, station)` · `SortedFree(item, station)`도 같은 기준(`CanScan` · `SortOne`이 this를 넘김). 옛 정적 `SortedFor`는 등록 순서로 첫 분류대를 골라 두 번째 스캔 구역 상자가 첫 번째 구역 분류대로 갔다. 선반 빈자리 한도는 그대로 창고 전체.

- **M45-5 (2026-12-10)**: `PickInboundItem` = 선반이 놓인 색 중 회사 `UnlockLevel` ≤ 지금 레벨, 분류 테이블이 없으면 해금 Lv.1 색(갈색)만. 들어올 색이 없으면 첫 회사 색.
- **M45-3 (2026-12-10)**: `HasSortTable` = 분류 테이블(`Scan`)이 하나라도 놓임. 없으면(Lv.1 · 분류 모듈 전) 하차 칸 `CanGive` · `PlanForShelves` · `FindForShelves`가 분류 전 상자를 알바에게도 내줌 → 운반 알바가 하차 칸 → 선반 바로.
- **M45-2 (2026-12-10)**: 색은 하차 때 정함 — `PickInboundItem()`(선반이 놓인 색 중 색 가중치, 선반이 없으면 D 말고 모든 색, `InboundTruck` · `StorageOverflow`가 씀). 분류 = `SortOne()` — `NextSortable()`(**나중에 온 것부터** — 후입선출, 하차 칸과 같음 · 날아오는 중인 상자는 마지막, 2026-12-10, 제 색 `ScanRoom` ≥ 1인 분류 전 상자) 1개를 그 색 칸으로. `CanScan` = 그런 상자가 있음. 하차 칸(`Pallet`) `CanGive` = 분류 대기 칸 여유 **또는** 플레이어면 그 색 `ShelfAllowance` > 0(분류 건너뛰기, D는 `CanHandle`). 옛 `RevealUnsorted` · `RevealOne` · `MisscanColor` · `RevealAs` · `AnyScanRoom`(M25-1 오분류 · 10개 묶음) 삭제.

- **2026-12-11 중간 공간 삭제**: 상차 모듈 프리팹(`Module_LotOutbound` · `_M`)의 `Content/LoadingSpace` 삭제. `LoadingAllowance` · `CountInLoading` · `LoadingRoom` · `LogisticsConfig.loadingSpaceCapacity` 삭제, `StorageKind.Loading`(8) · `CargoOrigin.Loading`(7)은 번호만 남김(코드에서 안 씀). 아래 M24-3 줄은 옛 내용.
- **M24-3 (2026-11-28)**: `Loading`(8) = 상차 구역 중간 공간. 받기 = Origin Shelf, 주기 = `LoadingAllowance`(정차 트럭 남은 수 − 들고 가는 `CargoOrigin.Loading`), 꺼낸 상자 출처 `Loading`. `CountInLoading` · `LoadingRoom`은 주문 수요 · 보관 알바 판단용.

- **M24-2 (2026-11-28)**: `Sorted`(7) = 스캔 모듈 모서리 색별 분류대(`item` 색, 용량 `sortPalletCapacity`). 스캔 작업대(`Scan`)에 색이 정해진 상자가 오면 `Store` · `MoveRevealedToSorted`가 `SortedFor(item)` 분류대로 옮김(없으면 작업대에 남음). `ScanRoom` = min(선반 기준, `SortedFree` − 벨트 위).

- **M31-2 2단계 (2026-11-30)**: 스캔 작업대 · 분류대가 **오브젝트 프리팹**이 됨 — `Assets/Prefabs/Objects/ScanTable` · `SortPallet_Brown · Green · Blue · Purple`(뿌리 = SharedStorage, 3 × 4칸: 팔레트 z +0.5 · 앞(−z) 1줄 작업 자리, `StorageZone` 3 × 4m · `WorkSlot` 앞 2개 — 옛 4 × 4m · 사방 4개). `Module_Scan` = 작업대(0.5, 0) + 갈색 분류대만(−3.5, 3 — M31-5에서 1m 칸에 맞춤)(M29 전까지 시작 구성, 다른 색은 사서 놓음). 보라 분류대는 M31-8(D가 스캔을 거침) 전까지 상자가 안 들어옴. `ClearCargo()` = 쌓인 상자를 모두 `Release`(오브젝트 배치에서 빼고 [적용], M31-5). **M31-8 D**: `CollectScanColors`가 `Warehouse.LargeOpen`이면 D도 넣음(D는 오분류 없음, 일반 상자를 D로 잘못 보지도 않음) → 스캔된 D는 보라 분류대로. `CanGive`(분류대) = D는 지게차만 · 일반은 지게차 말고, `PlanForShelves(max, plan, large)` = 운반 알바는 D 빼고 · 지게차는 D만, 중간 공간(`Loading`)은 D를 안 받음. `HasSorted(item)` · `Item`(분류대 색) 추가.

- **M23-1 (2026-11-28)**: 반품 팔레트 · 재포장 입력 · 재포장 상자 팔레트 · 쓰레기 출력 종류와 찌그러진 상자 판정(`ReturnsOpen` · `Allowance` · 스캔 때 찌그러짐) 삭제 — 아래 설명 중 반품 · 쓰레기 부분은 옛 내용.

- **동작**: `CanAccept`(kind별 조건 + 빈자리, 팔레트는 `cargo.Home == this`인 트럭 화물만), `CountLabel`(떠오르는 글자 원본), `Take(state)` · `Has(state)`(재포장 테이블이 꺼냄), static `ReturnsOpen`(반품 팔레트가 있으면 찌그러진 상자가 섞임), `HasSpace`, `Store`, `TakeForShelves`(선반에 갈 자리가 있는 품목만 + 찌그러진 상자는 하차 칸 공간 → 반품 팔레트 여유, 반품 팔레트 → 재포장 입력 여유가 있을 때만 + 쓰레기 출력의 쓰레기, 최근에 들어온 것부터. Origin = Storage / ReturnPallet(반품 팔레트에서) / Trash(쓰레기)), `CountOf(item)`(반품 제외), `HasCargoForShelves()`(알바 판단용, 꺼내지 않음), **상자 예약** (2026-11-26): `ReserveBoxes` · `UnreserveBoxes`(품목별 `plannedBoxes`) — 분류 알바가 집으러 오는 중인 스캔된 상자. `PlanForShelves` · `FindForShelves`는 품목마다 위에서부터 `계획 수 − 집는 사람 자신의 예약`(`Interactor.Reserved`)만큼을 남의 몫으로 건너뛴다(`FillSkip` · `SkipPlanned`, 정적 Dictionary 재사용). 같은 상자에 여러 명이 몰려가던 것(상자 5개에 25명). 벨트(`TakeForBelt`)는 보지 않는다. `PlanForShelves(max, plan)`(분류 알바 예약용: 지금 집으면 선반에 갈 품목별 수를 최대 max까지 받은 Dictionary에 비우고 채움 · 합계 반환, 꺼내지 않음 — 2026-11-26 판단마다 new 하던 것을 알바가 재사용). `TakeForShelves`의 판정은 `FindForShelves`로 분리했다. 모듈 안에 있으므로 `SharedStorage.All`에 스스로 등록한다. `All` · `Items`(그리고 `CargoPile.Items` · `GameDatabase.Companies`)는 2026-11-26부터 `List` 그대로 내준다(읽기만) — `IReadOnlyList` foreach 열거자 박싱이 알바 판단마다 쌓이던 것.

- **`Allowance(종류, 출처)`** (private): 그 종류 더미에 더 보낼 수 있는 찌그러진 상자 수 = 빈자리 합 − 이미 꺼내 들고 가는(그 출처) 찌그러진 상자. 재포장 입력은 받은 상자를 다시 주지 않는다.

- **`ShelfAllowance(item)`**: 그 품목을 선반에 더 보낼 수 있는 수 = 선반 빈자리 − 들고 가는 수 − 분류 알바 예약 − **선반에서 꺼내 들고 있는 상차용 상자 수**(되돌릴 자리, M17-1. 지게차 `Warehouse.LargeRoom`도 같음). `FindForShelves`(→ `TakeForShelves` · `HasCargoForShelves`)가 이 값으로 판정한다. 두 함수는 `(who, at)`을 받아 집는 알바가 그 존에 잡아 둔 선반 빈자리 예약을 더해 본다(2026-11-26, `StorageZone`이 넘김 · 벨트 · `WorkCheck`는 null).

- **연결**: 하차장 모듈마다 팔레트 하나, 반품 구역에 반품 팔레트 · 재포장 입력 · 쓰레기 출력 · 재포장 팔레트 하나씩. 각각 `StorageZone` 하나로 넣고 꺼낸다 (보관 알바 = Pallet · Repacked 존에서 집음, 반품 알바 = Returns · Trash 존에서 집음 — `StaffWorker.IsRoleZone`).

- **주의**: 플레이어 · 분류 알바가 같은 `ShelfAllowance`를 쓴다. 예약된 수만큼은 플레이어도 덜 받는다.

- **찌그러진 상자 내주기** (2026-11-27 수정): 스캔 팔레트(`Scan`)의 스캔된 찌그러진 상자 → 반품 팔레트 빈자리가 있으면 준다 (`CanGive`). 옛 코드는 하차 칸 공간(`Pallet`) 기준으로 남아 있어 스캔 팔레트에서 못 집고 '선반 가득'만 뜨고, 반품 팔레트가 비어 반품 알바도 서 있었음.



- **스캔 팔레트 · 벨트** (2026-11-24, `conveyor-scan`): 종류 `Scan = 6`(스캔 모듈 팔레트) — 하차 칸 공간(`Pallet`)은 미분류만 내주고(`ScanAllowance()` = 스캔 팔레트 빈자리 − 손 · 벨트 위 미분류, 출처 `CargoOrigin.Unscanned`), `Scan`은 미분류를 받아 스캔 뒤 색 상자를 선반 · 반품 팔레트로 준다. `ScanRoom`은 스캔 팔레트에 스캔돼 기다리는 수를 뺀다. 벨트 Start / End(`IBeltStart` · `IBeltEnd`): 연결은 `Pallet → Scan`뿐 (`ConveyorBelt.CanConnect`).



#### ConveyorBelt · BeltPlacer

- **2026-12-16 (꺾임 사이)**: `MinTurnGap` 2m — `TryRoute` 상태 = 칸 × 방향 × 꺾은 뒤 곧게 온 칸 수(1 ~ `runCap`), runCap 전엔 못 꺾음(문 도착 포함). `BentEndReason`에 `ShortestTurnGap` 검사를 더해 그리기 · 직각 잇기 · 합류도 막음.
- **2026-12-16**: 하차 출구 = 면마다 3개(변 가운데 + 양옆 1m, 정확한 자리). `EndRect` 보관함 = 5칸(2.5m), `EndAxis` = 분류 작업대 보관함은 정확히 가운데 축(옛 분류 테이블은 1m 칸 가운데). 이어진 뒤에도 끝을 다시 누르면(`TryBeginStroke`) 그리던 상태로 돌아가 되돌려 끌 수 있다. `AddEntryArrows` = 분류 작업대 보관함 세 면에 들어가는 화살표 1개씩(벨트를 더 못 받으면 없음).
- **M54-3 · 4 (2026-12-15)**: `EndRect` = 끝이 분류 작업대 보관함(`Storage.Bench` 있음)이면 몸체 2 × 2m 사각형 + 작업대 쪽 면 막음 → 나머지 3면 어디로든 붙음(`TryConnect` · `TryRoute`). 하차 팔레트 **출구** = `CollectExits`(벽 쪽 뺀 3면 × 1m 간격 3개, 쓴 출구 `ExitUsed` · 막힌 출구 `SegmentFree` 빼고) → 설치 화면에 화살표(`AddExitArrows`), 벨트는 화살표에서만 시작(`startExit`, 첫 직선 고정 — `TrimStart` · `Rewind`). 라운드로빈은 기존 `FeedAll`(막힌 벨트 건너뜀). `ZoneAt`도 `EndRect`로 봄(작업대 존이 보관함 밖이라). `DebugConnect(from, to)` = [최종 형태]가 설치 화면 그리기(Click · UpdatePreview · Save)를 그대로 흉내, 값은 돌려줌. to에 벨트가 있으면 그 벨트 1m마다에 합류를 시도. `CollectArea`가 분류 작업대 보관함 안쪽 1m · 분류대 앞 통로를 막음. `ConveyorBelt.CanTakeBelt` = 분류 작업대 보관함 3줄 · 옛 분류 테이블 1줄.
- **M32-2 (2026-12-01)**: 테이블(`BeltScanZone`) 삭제 — 설치 화면 모드 = `BeltMode` · `GateMode`(씬 버튼, 옛 `ScanMode` 이름 바꿈, 필드 `gateModeButton`) 두 개, `ScanRemove` 버튼 삭제. `ConveyorBelt.ScanZones` · `UnsortedBefore` · `TakeUnsortedNear`, `LogisticsConfig.beltScanZoneCost`, 세이브 `tables` · `tableSides` 삭제. `TileTaken`은 게이트만 본다. 아래 M28-4 · M20-5의 테이블 · 스캔 구역 내용은 옛 기록.
- **M28-4 (2026-11-29)**: 설치 화면 모드 = [벨트] · [테이블](옛 [스캔 구역], `scanMode`) · [게이트](새, 버튼은 실행 때 [테이블] 복제, `gateMode`). 칸마다 테이블 · 게이트 하나(`TileTaken`), 벨트당 테이블 여러 개. `ConveyorBelt`: `ScanZones` · `Gates` · `UnsortedBefore(d)` · `TakeUnsortedNear` · `Halted`(게이트에 플레이어 → 멈춤).
- **M28-3 (2026-11-29)**: 1m 바닥 칸 맞춤 — 시작점 `TileCenter`(n + 0.5), 늘이기 `beltSnap`(1) 칸 가운데마다, 끝 존에 들어가는 축도 칸 가운데(변까지 거리는 실제 중심). 칸당 ₩20. `CanConnect` = 하차 팔레트 → 스캔 작업대 + `HasBeltInto(end)`가 없을 때만(작업대마다 1줄). `벨트` 탭은 Lv.7부터(`LogisticsConfig.beltUnlockLevel`, `ContractPopup`이 탭을 숨김).
[Logistics/ConveyorBelt.cs](../Scripts/Logistics/ConveyorBelt.cs) · [UI/Belt/BeltPlacer.cs](../Scripts/UI/Belt/BeltPlacer.cs)

- **R6-2 나눔 (2026-12-21)**: `UI/Belt/` — `BeltPlacer`(열기 · 닫기 · 모드 · 버튼 · 철거 확인 창 · `DebugConnect`) · `BeltPointer`(손가락 · 마우스, 옛 `ReadPointer` · `PressAt` · `DragTo`) · `BeltSiteMap`(옛 `CollectArea` · `PointFree`의 부지 부분 · `BeltAt` · `NearJunction` · `ZoneAt` · `EndRect` · `EndAxis` · `TryTap` · 출구 `CollectExits` · `NearestExit`, 구조체 `BeltTap` · `BeltExit`) · `BeltDraft`(그리던 점 · `Click` · `UpdatePreview` · `Trace` · `Rewind` · `ConnectBack` · `TryConnect` · `TryConnectTap` · `BentEndReason` · `OverlapsSelf` · `SegmentFree`, 안내 `BeltHint`) · `BeltRouter`(`TryRoute`, 캐시는 `Forget`) · `BeltPreview`(격자 · 미리보기 메시, 열 때 만들고 닫을 때 `Dispose`) · `BeltBuilder`(`TryBuild` · `MakeJunction` · `PushPeopleOff` · 게이트 · 철거 묶음) · `BeltGeometry`(`EndStraight` · `MinTurnGap` · 선 계산). 아래 옛 기록의 메서드 이름은 이 클래스들에 그대로 있다.

- **역할**: 컨베이어 벨트 (GDD 7.10, 2026-11-24 축소). 2m 격자 경로로 화물을 초당 1칸 옮김, End가 차면 줄지어 멈춤, 착지 0.3초 뒤 가져감, '찼다' 계산에 벨트 위 수 포함(`CountOnBelts`). `BeltPlacer` = B책상 `벨트` 탭 [설치] 화면(위에서 보기 · 격자 · 비용 · 저장/취소 · 철거 확인). 재배치 때 걸친 벨트 철거는 `ModulePanel`.

- **연결**: 하차 칸 공간 → 스캔 모듈 팔레트 하나뿐. 씬 `HUD Canvas/BeltPlacer`, `ContractPopup` `beltTab` · `beltPage` · `beltInstallButton`.

- **M20-4 (2026-11-26) 자유 배치 · 통과 불가**:

  - `ConveyorBelt`: 구간마다 `BeltBlock`(BoxCollider 높이 `beltBlockHeight` 1m + `NavMeshObstacle` carving) → 플레이어 · 알바가 못 지나가고 알바는 돌아감, 루트 `NavMeshModifier.ignoreFromBuild`. `Width`(1.4m), `Footprint`(0.25m 표본), `PathLength`, `CostOf` = 길이 올림 × `beltCostPerMeter`(10), `BlockRects`(막는 사각형). 옛 `TileOf` · `TileCenter` · `CellCount` 삭제. 화물 간격 2m(`beltCellSize`)는 그대로.

  - `BeltPlacer`: 2m 격자 대신 `beltSnap`(0.5m)씩 늘임. 판정 `SegmentFree` = 벨트 폭 사각형이 열린 모듈 칸 안 · 시설 · **깔린 벨트(충돌체라 시설로 모임 → 교차 금지)** · 다른 존과 안 겹침(바로 옆은 됨). 화면 = 열린 칸 옅게 + 시설 · 벨트 · 존 사각형 붉게. **길 막힘 검사** — **삭제 (2026-12-14 사용자: 길을 막아도 설치, `CheckBlocked` · `ReachableTargets` · `pathBlocked` 지움, 밀어내기 `PushPeopleOff`는 그대로)**. 옛: `CheckBlocked`: 0.5m 격자에 시설 · 벨트(+ 사람 반지름 `beltWalkerRadius` 0.4)를 칠해 가장 큰 덩어리가 닿는 목표(모든 존 + 열린 칸) — 설치 전보다 하나라도 줄면 `pathBlocked` → 경로 빨강 · [저장] 꺼짐 · `길이 막힙니다`. 저장 때 `PushPeopleOff` = 벨트 자리의 `Interactor`를 0.5m씩 넓혀 찾은 빈 바닥으로(알바 `NavMeshAgent.Warp`, 플레이어 `CharacterController` 끄고 옮김). 철거하면 `CollectArea` 다시.

- **주의**: 경로는 가로 · 세로 구간만 (`BlockRects`가 축 정렬 사각형). 검사 기준 = 설치 화면을 연 때의 시설 (그 사이 해금 · 재배치는 게임이 멈춰 있어 없음).

- **M20-5 (2026-11-26) 스캔 구역 · 화면 유지**:

  - `ConveyorBelt`: `ScanZone`(벨트당 1개), 미분류 상자는 `ScanZone.Distance`에서 멈춤(뒤 상자 줄지어), `CargoAtScan`(지점에 멈춘 미분류) · `UnsortedBeforeScan`(오는 중 + 기다림) · `Length` · `PoseAt` · `DistanceAlong`. 스캔 구역 값은 저장 때 `Cost`에 더해 철거 · 재배치 환불에 같이 들어감.

  - **M40-1 (2026-12-04) 벨트 망**: `ConveyorBelt` 1개 = **구간**. 양 끝이 `BeltJunction`일 수 있음(`CanConnect` = 하차 팔레트 · 지점 → 스캔 작업대(1줄) · 지점). `Create`가 지점에 `Attach`, `Dismantle`이 `Detach`. 지점용 `ReadyToFeed`(첫 칸 빔, internal) · `HasArrived`(맨 앞 상자가 End에 닿음, R9-1 옛 `Arrived`) · `PushFromStart(in CargoInfo)`(지점이 넘긴 상자를 거리 0에 바로 놓음 — 점프 없음).
  - **R9-1 (2026-12-22) 데이터**: 위 상자 = `Slot`(`CargoInfo` · 거리 · 내려앉는 시각 · `Body`) 목록. GameObject는 Start → 첫 칸 점프 중만(내려앉으면 풀로), 그리기는 `CargoRenderer`(`ICargoDrawn`, 꺾인 곳 방향 그대로). 끝에서 더미로 날아갈 때 · 철거로 되돌릴 때 `Spawn(info, 거리)`로 GameObject를 만듦. `IBeltEnd.CanTakeFromBelt` · `ReceiveFromBelt`는 `(ConveyorBelt from, in CargoInfo)`, `CountOnBelts`의 조건은 `Func<CargoInfo, bool>`, 옛 `Cargos` → `CargoCount`, 옛 `Cargo.BeltLandTime` 삭제.

  - **M40-2 (2026-12-04) 설치 화면 합류 · 분리**: `ConveyorBelt.SplitAt(along, junction)` = 깔린 구간을 그 자리에서 Start → 지점 · 지점 → End 둘로 새로 만들고 위 상자(거리대로) · 게이트(다시 만듦) · `Cost`(길이 비율)를 나눈 뒤 옛 구간을 없앰. `BeltPlacer`: 벨트 모드에서 하차 팔레트 대신 깔린 벨트를 누르면 **분리 시작**(`startTap`), 하차 팔레트에서 그린 줄을 깔린 벨트 위로 가져가면 **합류 끝**(`endTap`). `TryTap` = 이미 있는 지점(섞임 · 3줄 검사) 또는 구간 위 1m 칸 가운데(꺾인 점 포함, 끝 · 게이트에서 1m — 꺾인 점은 2026-12-04 허용, `SplitAt`이 그 점을 자른 점으로), 못 붙으면 이유를 `Reason`으로 안내(바뀔 때만 고침). `NearTap` = 붙는 점에서 벨트 폭 안 표본은 `SegmentFree` 교차 검사 예외 — 나란히 가면 폭 밖에서 막혀 직각만 됨. 합류 끝은 `TryConnectTap`(두 꺾는 방법 중 막히지 않는 것). [저장] = `Cost`(길이 + 새 지점 × `beltJunctionCost`) 지불 → `MakeJunction`(새 지점이면 `BeltJunction.Create` + `SplitAt`) → 새 구간. 벨트 철거는 새 **[철거] 모드**(`removeModeButton`, 씬 `UI/RemoveMode`)로 옮김.

  - **M40-6 (2026-12-04) 철거 묶음**: `ConveyorBelt.CollectRemoval(seeds, belts, junctions)` = seeds + 끊기는 구간(Start가 지점인데 남는 들어오는 줄 없음 · End가 지점인데 남는 나가는 줄 없음, 고정점까지 반복) + 값 돌려줄 지점(남는 줄 0 · 또는 1 · 1). `Remove(belts, junctions, rate)` = 철거 + 환불 합 반환(설치 화면 `beltRefundRate`, `ModulePanel.Apply` 재배치 1). `JoinAt(junction)` = 두 토막을 한 벨트로(곧으면 지점 점 뺌). `SplitAt` · `JoinAt` 공통 `MoveContents`(상자 · 게이트를 거리 + shift로) · `Retire`(옮긴 뒤 이 벨트만 없앰). `BeltPlacer` 철거 확인 = 묶음 전체 빨강 · "끊기는 벨트 n개도 함께" · 환불 합, `ModulePanel.WarnBelts` 수도 묶음.

  - `BeltPlacer`: 오른쪽 모드 버튼 `BeltMode` · `ScanMode`(지금 모드는 꺼진 모양), [저장]해도 화면 유지(벨트 모드 = 벨트 생성 후 `CollectArea` 다시), [나가기](옛 `Cancel`) = `RevertScans` 후 끝. 스캔 모드 `ScanClick` = 구역 누르기 → 선택(노란 아웃라인), 선택된 것 다시 → `Flip`(반대편), 누른 채 끌기 → `MoveScan`(벨트 따라 0.5m, 양 끝 1m 피함), 빈 벨트 → 새 구역(`WorkFree`: 작업 존 1.6m가 열린 칸 · 시설 · 벨트 · 존과 안 겹치는 쪽, 누른 쪽 먼저). 저장 안 한 것 = `createdScans`(새 구역) · `savedScans`(옮기기 전 자리). 선택 중 `ScanRemove` → 철거 확인 창 재사용 → 저장된 것만 `beltRefundRate` 환불. 스캔 모드 그리기는 벨트 윗면 위(`ScanDrawHeight`), 포인터 자리 미리보기 `AddScanGhost`(진한 초록 + 흰 테두리 / 빨강). 벨트 폭 = `LogisticsConfig.beltWidth`(1.0m, `ConveyorBelt.Width`).

- **M40-9 (2026-12-07) 끝 칸 직선**: `BeltPlacer.BentEndReason` — 하차 팔레트 · 스캔 작업대 쪽 끝에서 첫 꺾임까지 곧은 길이(`StraightRun`, 길이 0 구간 건너뜀)가 `EndStraight`(1m `임시`) + 반 폭 미만이면 막음. 자유 그리기는 `pathValid` 끔 + 이유 글귀, `TryConnect` · `TryConnectTap`은 두 꺾는 방법 중 통과하는 쪽을 고르고 둘 다 아니면 `out bent` 이유. 지점(합류 · 분리) 쪽 끝은 예외. `TrimStart(line)`은 목록을 받게 바뀜.
  - **주의**: 길이는 벨트 시작점(`TrimStart` 뒤, 존 변이 아니라 1m 칸 가운데 기준이라 존 안쪽 0.5m일 수 있음)에서 잼. 깔린 · 세이브된 벨트는 검사 안 함.

- **M36-2 C (2026-12-07) 벨트 모델**: `ConveyorBelt.BuildPieces` — `LogisticsConfig.BeltPiece`(모델 + yaw 보정) 조각을 깐다. 꺾인 점 = 커브(`Cross(들어옴, 나감).y > 0` 우회전), 직선 = 1m 조각, 구간 남는 길이는 그 구간 조각들 z 배율로 고르게. 첫 칸 = 시작 끝(하차 팔레트 쪽, Start가 지점이면 아님) · 마지막 칸 = 도착 끝, 꺾인 점 · 지점 쪽은 반 칸 비움. `beltLine` 모델이 비면 옛 회색 판(`BeltPiece` 큐브). 겹친 점 · 안 꺾이는 점(꺾임 지정 뒤 일직선)은 모양에서만 빼고 직선 조각으로 깖 — `points`는 그대로. 그리기는 `BeltPlacer.OverlapsSelf`가 온 쪽으로 되돌아가기를 막아 꺾임 칸에서 세 방향만.
- **M50-11 (2026-12-15) 끌어 그리기**: `BeltPlacer.ReadPointer` → `PressAt` · `DragTo`(손가락 · 마우스 공통). 문턱을 넘으면 `TryBeginStroke` — 시작 자리나 그리던 끝이면 그리기(`drawing`, `strokeKeep` = 끌기 전 점 수) + `CameraRig.DragEdgePan`, 아니면 `PanTopDown`. 두 손가락이면 `CancelStroke`.
  - 그리는 동안 `Trace`(앞 프레임 → 지금 자리를 1/4칸 간격으로) → `Follow`가 지나간 칸을 `points`에 바로 넣는다. 그리던 길 위면 `Rewind`(그 뒤를 지움), 막힌 칸은 건너뜀. 끝 존 · 합류에 바로 안 붙으면 `ConnectBack`이 한 칸씩(최대 8) 되감으며 다시 붙여 본다.
  - `TryRoute`(짧게 누르기 · 막힌 곳 돌아가기) = 1m 칸 × 4방향 최단 길(꺾기 벌점 `TurnCost`), 못 가는 칸이면 가장 가까운 칸까지. 가리키는 칸이 같으면 앞 결과(`routeKey`), 시작점이 같으면 막힌 칸 검사(`cellsKey`)를 다시 쓴다. 끝 존 · 합류는 옛 `TryConnect` · `TryConnectTap`이 먼저, 안 되면 `TryRoute`.
  - **주의**: 존은 `ZoneAt`(벨트를 이을 수 있는 존만)으로 찾는다 — `InteractionZone.FindAt`은 겹친 존 중 하나만 줘서 트럭 픽업 존이 하차 팔레트를 가린다. `undoCounts` = 끌기마다 그 전 점 수([선택 취소]).
- **흐르는 삼각형 (2026-12-13)**: `BuildArrows` = 경로를 따라 띠 메시 하나(꺾인 점은 반지름 0.5m 호, uv = 옆 거리 · 경로 거리 · 양 끝까지 거리, m) + `LogisticsConfig.BeltArrowMaterial`(`M_BeltArrow`, `APC/BeltArrow`) 사본. `Place`가 조각의 `*_Arrow` 자식을 지운다(재질을 비우면 옛 멈춘 삼각형 그대로). `FlowArrows` = `Update`에서 상자와 같은 거리만큼 `_Offset`을 올림 — `Halted`(게이트)거나 `Arrived`(맨 앞 상자가 기다림)거나 빈 벨트인데 `IBeltEnd.HasBeltSpace`가 거짓(스캔 작업대 = `BeltRoom` ≤ 0, 지점 = `RoomExcept(null)` ≤ 0)이면 안 올림. 지점 쪽 끝은 지붕 밑 0.3m에서 끝난다. 메시 · 재질 사본은 `OnDestroy`에서 지움.
  - **주의**: 커브는 경로 거리(1m)가 호 길이(0.79m)보다 길어 삼각형이 약 21% 짧고 느리다 — 상자 거리와 맞추려고 그대로 둠.
  - **주의**: 모델 앞(들어오는 쪽)이 +Z가 아니면 `yaw`로 맞춤 — 지금(2026-12-08 모델) 커브 우회전 `Curve_2` 90 · 좌회전 `Curve_1` 180(12-09 모양 180° 보정), 시작 끝 `Line_2` 0 · 도착 끝 `Line_3` 180. 조각 하나 = 오브젝트 하나(긴 벨트면 수십 개).



#### BeltJunction

[Logistics/BeltJunction.cs](../Scripts/Logistics/BeltJunction.cs)

- **역할**: 컨베이어 합류 · 분리 지점 (M40, GDD 7.10a). 벨트 구간의 End이자 Start(`IBeltEnd` · `IBeltStart`). 들어온 상자를 멈추지 않고 나가는 구간 첫 칸에 바로 넘긴다(`ConveyorBelt.PushFromStart`). R9-1: 합류 차례는 상자가 아니라 줄로 판단(`IsTurnOf(from)`) — 상자는 데이터라 GameObject를 거치지 않음.
- **동작**: `Create(point)` = 지점 오브젝트 + `beltJunction` 모델(`ContainerBelt_Middle`, M40-8 — 비면 옛 사각판). `Attach`가 첫 들어오는 줄 마지막 방향으로 지점을 돌림. `Inputs` · `Outputs`(최대 `MaxLines` 3), `IsMerge`(들어옴 2↑) · `IsSplit`(나감 2↑). `CanTakeFromBelt` = 넘길 줄(`PickOutput`)이 있고 합류 차례(`IsTurnOf` — 지점에 닿아 기다리는 줄 중 `lastServed`가 가장 오래된 줄의 맨 앞). `PickOutput` = 합류(나감 1)면 첫 칸이 빈 그 줄, 분리면 끝이 `Wants`하는 줄 중 빈자리(`RoomVia`) 가장 많은 줄(같으면 `nextOutput`부터 = 번갈아), 그 줄 첫 칸이 차 있으면 기다림(M40-4). `RoomVia` = 끝이 작업대면 `SharedStorage.BeltRoom`, 지점이면 `RoomExcept`(그 지점 나가는 줄 빈자리 합 − 다른 들어오는 줄 위 상자) − 구간 위 상자. `Wants` = 지점 뒤 빈자리 합 − 들어오는 줄 위 상자 모두(`RoomExcept(null)`) > 0 이고 나가는 줄 끝 중 하나라도 원함 — 하차 팔레트가 지점 쪽 벨트에 넘치게 올리지 않음(M40-5). `TakeForBelt` = null(지점은 직접 넘김), `ReturnFromBelt` = 들어오는 줄의 Start로 거슬러 되돌림(없으면 없앰).
- **연결**: 설치 화면(`BeltPlacer.MakeJunction`)이 [저장] 때 만든다 (M40-2).
- **철거 (M40-6)**: `ConveyorBelt.CollectRemoval` · `Remove`가 줄 0개 지점은 없애고 들어옴 1 · 나감 1 지점은 `ConveyorBelt.JoinAt`으로 한 벨트로. `ReturnFromBelt` = `Cargo.Home`(처음 하차 팔레트) 먼저, 없으면 들어오는 줄 Start, 그것도 없으면 없앰.
- **주의**: `Create`는 `Spawn.Resolver.Inject`로 `Registry<BeltJunction>`에 Bind한다 — 빠지면 세이브 · 철거(`CollectRemoval`) · 설치 화면이 지점을 못 본다(R3-1부터 빠져 있던 회귀, 2026-12-22 점검에서 고침).
- **세이브 (M40-7)**: `GameSave`가 지점 위치 · 값을 저장하고 벨트는 지점 번호로 가리킴. 합류/분리 종류는 줄 수로 정해져 따로 안 씀. 지점이 여러 번 겹친 망의 빈자리는 어림(`RoomExcept` — 뒤 합류 지점의 다른 줄 상자를 다 뺌).

#### BeltGate
[Logistics/BeltGate.cs](../Scripts/Logistics/BeltGate.cs)
- **역할**: 컨베이어 게이트 (M28-4) — 벨트 한 칸을 플레이어만 지나가게. 플레이어가 게이트 칸(벨트 방향 ±0.5 · 옆 여유 0.6)에 들어오면 그 벨트 `BeltBlock` 충돌체와 `Physics.IgnoreCollision` → 나가면 되돌림. `Occupied`면 벨트 `Halted`(멈춤). 알바 A* 격자는 그대로 막힘.
- **연결**: 벨트 설치 화면 [게이트] 모드(`BeltPlacer.GateClick`, ₩30 `beltGateCost` 바로 냄, 다시 누르면 철거 · 환불), `ConveyorBelt.Gates`. 모양 = 노란 판 + 기둥 2 + 가로대 `임시`.
- **R9-4 (2026-12-22) 고침**: `Create`가 `AddComponent` 뒤 주입을 안 해 `playerMover`가 비어 있었다(R2-5부터 — 게이트가 플레이어를 못 보고 벨트도 안 멈춤). 이제 `Spawn.Resolver.Inject`.

#### SortColorCells

[Logistics/SortColorCells.cs](../Scripts/Logistics/SortColorCells.cs)

- **바뀜 (M54-1, 2026-12-15)**: 분류 작업대 오브젝트(`SortStation` 뿌리)의 색 라인 켜기 — 잠긴 색 라인은 칸 그림(`Image`, 보관함 밖)을 회색 `lockedColor`로, 열리면 원래 색. 아래는 옛 분류 모듈 기록.
- **역할**: 분류 모듈(`Module_Scan` 뿌리)의 색 칸 켜기 (M45-3, 2026-12-10). 레벨이 바뀔 때마다 꺼진 `Sorted` 칸 중 그 색 회사 `UnlockLevel` ≤ 지금 레벨인 칸을 켠다. 끄지는 않는다(레벨은 오르기만 함).

- **연결**: `Module_Scan/Content` = `ScanTable`(분류 테이블 = 대기 칸) + `SortPallet_Brown`(−4, 4) · `_Green`(4, −4) · `_Blue`(−4, −4) · `_Purple`(4, 4, 마지막 모서리) — 모두 모듈 고정 부품(`PlacedObject` 뗌, 색 칸은 꺼진 채 저장). 오브젝트 목록(`ObjectCatalog`)에서 `ScanTable` · `SortPallet*` 삭제.

- **주의**: 옛 세이브에 놓였던 분류 테이블 · 색 칸 오브젝트는 카탈로그에 없어 불러올 때 빠진다(모듈 고정 부품이 대신). 옛 `Scan2` 구역은 배치에서 빠져 불러오지 않음(환불 없음).

#### IScanStation

[Logistics/IScanStation.cs](../Scripts/Logistics/IScanStation.cs)

- **역할**: 알바가 가서 서는 스캔 자리 인터페이스(`StaffScanWanted` · `HasScanRoom(who)` — **바뀜** 2026-12-02 M34-1: 옛 `Scanner`(한 자리 한 사람) 대신 최대 인원 안이면 낄 수 있음) — `StorageZone`(분류 테이블)만 (M45-2: `ShelfZone` 검수 삭제). `StaffWorker.NearestScanStation`이 고른다.

- **주의**: M32-2(2026-12-01)에서 `BeltScanZone`(컨베이어 테이블 · 옛 벨트 스캔 구역)을 지우며 이 인터페이스만 따로 파일로 뺌. 벨트 상자는 미분류로 스캔 작업대까지 간다.



#### StorageZone

[Logistics/StorageZone.cs](../Scripts/Logistics/StorageZone.cs)

- **역할**: 팔레트 둘레 존 (4.2 × 3.8m). **트럭 화물 내려놓기 먼저**(`CanAccept`/`Store`), 내려놓을 것이 없으면 선반에 갈 화물을 집는다(`TakeForShelves`). `ShelfZone`과 같은 구조. `HasCargoFor`(분류 알바가 집기 전에 확인)를 구현한다. **바뀜** (2026-12-01, 사용자): 하차 팔레트(`UnloadSpace`) · 상차 중간 공간(`LoadingSpace`) 존 4 × 4 → 5 × 5(모듈 프리팹 4개), 분류 팔레트 5 × 5 — 모든 팔레트 사방 1m. **바뀜** (2026-12-09): 분류 팔레트(`SortPallet_*` 5종)는 모델 없이 바닥 테두리 `Zone/Line`(월드 Canvas Image, 2 × 2m) · 몸체 2 × 2칸 · 존 4 × 4 · WorkSlot ±1.5 · 충돌체 없음(밟고 지나감). 작업 지점(WorkSlot)도 사방 (2026-12-01) — 스캔 작업대 · 분류 팔레트 · 선반 = 앞 2 + 뒤 · 왼 · 오른, 스캔 작업대 존 5 × 5. 부지 밖 · 닫힌 칸 지점은 `StaffWorker.ChooseStand`가 건너뜀(`SiteGrid.IsWalkable`).

- **같이 스캔** (M34-1, 2026-12-02): 스캔 작업대 = 이끄는 `scanner` + `helpers`(멈춰 선 지 `ScanStartDelay` 지난 사람, 최대 `LogisticsConfig.MaxScanners` 3명까지). 게이지 시간 × `ScannerCount`(2명 = 2배). 이끄는 사람이 떠나면 helper가 이어받아 게이지 유지. 스트레스(`NotifyWork`)는 이끄는 사람만. `StaffWorker.ScanTakersOther`로 같은 작업대에 최대 인원까지 감.

- **스캔 구역 여러 개** (2026-12-02): 이미 스캔 중인 사람은 `CanScanBy(who, needRoom: false)`(미분류만 있으면 됨)로 확인 — 남은 빈자리가 0이 돼도 놓지 않고 게이지를 멈춰 둔다(게이지는 `CanScan`일 때만 참). 옛: 다른 작업대 스캔이 끝나 자리를 다 쓰면 이쪽 게이지가 0으로. 새로 시작할 때는 그대로 자리 필요.

- **쓰레기 출력** (`Trash`, M13-11): `GiveOrigin` = Trash, 적재 수 무시 · 쓰레기 `trashCarryMax`(12)개까지 (`CanCarryMoreTrash`). 반품 팔레트(`Returns`)는 `GiveOrigin` = ReturnPallet.

- **스캔** (스캔 팔레트만, GDD 7.2a): 멈추고 `scanStartDelay` 뒤 한 사람이 스캔(`Scanner` · `ScanProgress`). 시간 = 시작 때 미분류 수 × `scanSecondsPerBox`(1초), 스캔 중 미분류가 늘면 그만큼 늘어 게이지가 줄었다 다시 참 (M20-1). `StaffScanWanted` = `CanScan`(미분류 1개 이상 · 남은 빈자리) — 최소 개수 규칙 없음. 다 차면 `RevealUnsorted`. **바뀜** (M45-2, 2026-12-10): **1개씩** — 게이지 = `scanSecondsPerBox`(1초) ÷ 사람 수, 다 차면 `SortOne()`. 옛 `scanBoxes` · `scanMaxBoxes` · `scanMaxSeconds`(10개 묶음) 삭제.

- **알림** (M13-3, 플레이어만): 팔레트에 상자는 있는데 하나도 못 집으면(그 색 선반이 다 참) '선반 가득'. **고침 (2026-12-12 사용자)**: `FindForShelves`의 `SkipPlanned`(알바가 계획한 상자 건너뛰기)는 알바만, `CanGive`는 플레이어면 `ShelfAllowanceFor` = `ShelfAllowance` + 알바 선반 자리 예약(빼지 않음) — 알바 예약 때문에 플레이어가 빈 선반을 두고 '선반 가득'을 보던 것. 반품 팔레트 · 재포장 입력에서 하나도 못 넣으면 찌그러진 상자면 '가득', 아니면 '넣을 수 없음' (선반에서 꺼낸 상자는 안 셈).



#### Shelf

- **M56-14 (2026-12-16)**: `Setup`(ShelfSlot.Start)이 단계를 먼저 올린 뒤에 돌아도 `CapacityAt(Stage)` — [최종 형태]에서 4단계인데 30이던 것.
- **M56-2 (2026-12-16) 3 × 2m 색 판**: 네 프리팹(`Shelf_Brown · Green · Blue · Purple`)에서 `ArmL` · `ArmR` · `ArmBack` · `Model`(단계 모델 4개) 삭제 → `Plate` 하나(`ShelfModel` 3 × 2 칸 · 간격 0.95 · 5단, `BoxCollider` · `NavMeshObstacle` 3 × 2 × 2m, `NavMeshModifier` 빌드 제외, 자식 `Mesh` = 큐브 3 × 0.2 × 2 · `M_ShelfPlate`(MatCapToon, 텍스처 없음) — `Setup`이 품목 색으로 칠함). `stageModels` 비움 · `stageLevels` 5 · 글자 4.4m, `Zone` 5 × 4(몸체 + 1m 둘레) · `WorkSlot` (0, ±1.5) · (±2, 0), `ShelfSlot.footprintHalf` (1.5, 1), 카탈로그 크기 6 × 4. **주의**: 존이 4.2 × 3.2면 밀려 선 알바가 존 밖이라 못 넣었다. 아래 ㄷ자 줄은 옛 기록.
[Logistics/Shelf.cs](../Scripts/Logistics/Shelf.cs)

- **R9-1 (2026-12-22)**: 상자는 `CargoPile` 하나(`VisibleMax` = 보이는 칸 수, `Scale` = 상자 크기) — 옛 숨은 칸 목록 `Packed`는 삭제. 넘친 칸은 데이터로만 들어가고(날아가 작아지는 연출은 그대로), 꺼낼 때 맨 위 칸 자리에서 나옴. 덮개가 바뀌면 `pile.Cut`.
- **M46-8**: `CapacityAt(stage)` = 기본 용량이 `ShelfCapacity`(30)면 `LogisticsConfig.GetShelfStageCapacity` 30 · 45 · 60 · 90, 칸 수 정한 랙은 옛 공식
- **역할**: **선반 오브젝트 하나의 보관함** (M31-2, 2026-11-30 — 랙 1개 = 선반 1개. 옛 M20-2: 구역 하나에 랙 4개 통합). 바로 아래 자식 선반 모델(`ShelfModel`)에 실제 상자가 올라가고 수량(`3/6`)이 뜬다. 둘레(사방) `ShelfZone`으로 넣고 꺼낸다. `ShelfSlot.footprintHalf` = 몸체 반 크기(3 × 2칸 → 1.5 · 1, M32-3).

- **동작**: `boxScale`(0.8 `임시`, 2026-12-02) — `Store`할 때 상자를 이 배율로 줄이고 꺼낼 때(`Remove`) 1로 되돌린다(남은 상자는 당겨지며 크기 트윈이 끊겨 다시 맞춤). `Setup(item, capacity)`(`BaseCapacity` 기억, 모델마다 아이콘 색), `Stage`(선반마다 강화 단계, 1부터), `CapacityAt(stage)` = 기본 + `shelfStageStepPerModel`(2) × 모델 수 × (단계 − 1) → 선반 6 · 8 · 10 / 보라 랙 4 · 6 · 8, `SetCapacity(value)`, 사라지면(`OnDestroy`) `Warehouse.Unregister`, `ClearCargo()`(올라간 상자 모두 `Release`, 오브젝트 배치에서 빼고 [적용] M31-5), `Store`, `TakeOne`(마지막에 넣은 상자), `HasSpace` · `FreeSpace` · `ModelCount`. `CountReady`(이 색 상자 수) · `TakeReady`(상차용) — M45-2에서 검수(`CountUninspected` · `InspectNext` · `CountMisplaced` · `MisplacedItem` · `TakeMisplaced`) 삭제. 칸 순서 = **모델을 돌아가며 하나씩**(빈 선반에 하나씩 채워짐).

- **2026-12-09 용량 · 넘침**: 선반 오브젝트 `ShelfSlot.capacity` 0 → `LogisticsConfig.shelfCapacity` **100** (보라 포함). `Stored` · `Items` · `DumpAll` = `IOverflowStorage`, 넘침은 `StorageOverflow`. 우겨넣기: 제자리 칸(`ShelfModel.NaturalSlots` = 한 단 × `levels`, 기본 2 · `PalletRack` 4)을 넘는 상자는 `ShelfModel.SlotLocal`이 같은 칸에 정해진 만큼 어긋나게(해시) 겹쳐 두고 `Store`가 `Visual`을 비뚤게 돌림. **바뀜 (2026-12-10)**: 우겨넣기 삭제 — 화면에는 제자리 칸(`naturalSlots` = 모델 `NaturalSlots` 합, 선반 12 · 보라 8)까지만 상자(`pile`)를 두고, 넘는 상자는 `Packed`(품목 — M45-2에서 진짜 품목 · 검수 여부 삭제)로 `packed`에 적고 맨 위 칸으로 날려 줄이며 `Release`(batches 줄임). `Stored` = 화면 + packed. 화면 상자를 꺼내면(`Remove`) packed 하나를 `Unpack`(풀에서 `Cargo.Restore`)해 빈칸을 채움. 꺼내기(`TakeReady` · `TakeOne`) · `CountReady`는 packed도 봄. 고장(`SetBroken`)이면 용량 0 — `StorageRepair` 참고.

- **연결**: 선반 오브젝트 프리팹 `Assets/Prefabs/Objects/Shelf_Brown · Green · Blue · Purple`(뿌리 = ShelfSlot + Shelf, 자식 = 모델 `Shelf_A`(보라는 `PalletRack`) z +0.5 · `Boxes` · `CountLabel` · `Zone` 2.6 × 1.0m z −1.0) — 3 × 3칸, 앞(−z) 1줄이 작업 자리 (`ObjectCatalog` Shelf*의 `prefab`). 보관 모듈 = `Module_Storage`(빈 칸) 하나 — 시작 보관 구역 `Store1`도 같음, 갈색 선반 4개는 새 게임 보관함(`ObjectDefinition.startCount`)에서 직접 놓음 (M33-3, `Module_Storage_Start` 삭제). `Warehouse.SetupShelf`가 품목 · 용량을 넣는다. 옛 `Module_ShelfArea_A~E`는 레이아웃에서 빠짐(파일만 남음).

- **바뀜 (2026-12-11, M47-4 Prop_2 선반)**: 네 프리팹의 옛 조각(`ShelfModel_*` + `ArmPiece_0~6`)을 지우고 `Model`(y 180° — 윗다리가 뒤 +z, 앞 −z 열림) 아래 `Level1~4` = `Prop_2/Shelves_<색>_Level1~4`(갈색 = Red) 중 **지금 단계만 켬**(`stageModels`). 상자 칸 = 양팔 `ArmL` · `ArmR`(x ∓3, z −0.85, 각각 `ShelfModel` 1 × 6줄 간격 0.88 + `BoxCollider` 1.8 × 4 × 7.9 · NavMeshObstacle). 단 수 `stageLevels` 2 · 4 · 6 · 8 → 제자리 칸 24 · 48 · 72 · 96, 글자 높이 `labelHeights` 4.6 · 7.2 · 10.2 · 13.2, `boxScale` 1(상자 원본 크기). `Stage` 세터가 `ApplyStageLook`(모델 · `ShelfModel.Levels` · 글자 · 칸이 늘면 packed로 채움) — 세이브 불러오기 · `RaiseShelfStage` 둘 다 이 길. 넘침 흔들림 · 고장 기울임 = `ShakeTargets`(`shakeRoot` = `Model`). 가운데 통로(작업 자리 4개)는 그대로, 뒤 연결부 판에는 상자를 두지 않음.
- **막힘 고침 (2026-12-12, 사용자 테스트)**: ㄷ자 선반의 양팔을 잇는 뒤쪽(윗다리, 로컬 z 2~4)에 충돌체가 없어 플레이어 · 알바가 뚫고 지나감 → 네 프리팹에 `ArmBack`(로컬 z 3, `BoxCollider` 4.2 × 4 × 2m + `NavMeshObstacle` 같은 크기, `ShelfModel` 없음 — 상자 칸 수 그대로). A* 격자가 그 칸을 막고 가운데 작업 자리는 그대로 걸을 수 있음.
- **플레이어를 가리면 구멍** (2026-12-13, 사용자): `LateUpdate`가 켜진 단계 모델의 경계 상자로 `WallCutout.Covers`를 묻고, 가리는 동안만 모델 · 착지한 상자를 컷아웃 재질로(`cutout`), 벗어나면 되돌린다. 날아오는 상자는 `LandedAt` 뒤부터. 고장 회색은 속성 블록이라 함께 써도 된다.
- **용량 글자** (2026-12-13, 사용자): `LabelPull` 14m 당김(2026-12-14부터 팔레트 `SharedStorage`도 이 값, 옛 `StorageOverflow.LabelPull` 4m 삭제) — 4단계 선반이 앞에 있어도 1단계 글자가 그 위로 나오는 거리. **고친 버그**: 강화 뒤에도 글자가 1단계 높이(4.6m)에 남아 선반 속에 묻힘 → 높이는 `Billboard.SetHeight`로.
- **주의**: 모델은 Shelf **바로 아래 자식**이어야 한다 — 칸 위치를 로컬 TRS로 계산(팝 연출로 크기 0일 때도 맞게). `boxRoot`(`Boxes`)는 Shelf 로컬 **원점**이어야 한다 — 네 프리팹 모두 z −0.5여서 앞줄 상자가 선반 앞면 밖으로 0.27m 튀어나왔음 (2026-12-02 고침).



#### StorageOverflow

[Logistics/StorageOverflow.cs](../Scripts/Logistics/StorageOverflow.cs) (2026-12-09)

- **역할**: 상자 보관 오브젝트의 넘침 (GDD 7.2). `IOverflowStorage`(`Stored` · `Capacity` · `DumpAll`) — `SharedStorage`(모든 팔레트) · `Shelf`가 구현하고 Awake에서 `StorageOverflow.Attach`로 붙인다 (프리팹 수정 없음).
- **동작**: 매 프레임 채움 비율 확인. `OverflowWarnRatio`(0.9) 이상 = 경고(세기는 비율 · 가득 찬 시간에 따라 커짐) — 팔레트 `Sway`: 상자마다 `Cargo.Visual`을 옆으로, 폭 = 높이 비율² × (0.3 + 0.7 × 세기)m, 위일수록 위상이 늦음(CarryStack 휘어짐과 같은 방식). 선반 `Bulge`: 상자 뿌리 + `ShelfModel`들을 떨게 하고 크기를 부풀었다 줄였다(최대 12%, 빨라짐). 가득 찬 채 `OverflowBurstDelay`(20초, 2026-12-12) = `DumpAll` → 팔레트는 한 방향으로 넘어지듯(높이 있던 상자일수록 멀리), 선반은 사방으로 튕기고 `OverflowSmoke`(VFX_WorkDust × 3, 처음 25개 뿜기) · 펀치 스케일. 흩어진 상자는 1.6초 뒤 줄어들며 `Release`. 덜 차면 시간 0.
- **바뀜 (2026-12-13 사용자)**: `TutorialGuide.Guiding`(튜토리얼 단계 또는 열림 안내 `currentUnlock`)이면 `fullFor`를 멈춤 — 터짐 판정 없음, 경고는 그대로, 안내가 끝나면 멈춘 시간부터 이어감.
- **바뀜 (2026-12-12 사용자, 2차)**: 하차 팔레트도 같은 확률 판정 — `ShelfUpdate` → `RollUpdate(limit)`, `limit > capacity`인 것(선반 `Shelf.Limit` · 하차 팔레트 `SharedStorage.Limit`)이 탄다. `SharedStorage.Limit` = Pallet이면 정량 × `ShelfOverfillRatio`, 그 밖 정량 — `HasSpace` · `CanAccept` · `CanTakeBack` · `BeltRoom` · `TruckPickupZone.Room`이 이것으로.
- **바뀜 (2026-12-12, 사용자 테스트)**: 선반은 `ShelfUpdate` — 정량 이하 = 경고만(살짝), 정량 초과 = `ShelfBurstRollInterval`(10초)마다 `Random.value < 넘친 비율`이면 `Burst`, 경고 세기 0.5 + 비율 × 1.5. 한도는 `Shelf.Limit`(정량 × `ShelfOverfillRatio` 1.5) — `HasSpace` · `FreeSpace`가 이것으로 받음. 파레트는 옛 `OverflowBurstDelay` 규칙.
- **주의**: 선반 뿌리(`Shelf` = 프리팹 뿌리)는 배치가 옮기므로 흔들지 않고 자식만. 꺼낸 상자의 Visual 위치 · 회전은 `CargoPile.RemoveAt`이 되돌림. `LabelPull`(4m) = 보관 수량 글자 `Billboard.PullToCamera`. 멈춘 동안(timeScale 0)은 선반 떨림 없음, 타이머도 안 감. 경고가 꺼지면(`OnDisable` 포함) 위치 · 회전 되돌림.
- **바뀜 (2026-12-10)**: 파레트 떨림 → 부드러운 사인(`Sway`, 선반 `Bulge`는 사용자 요청으로 매 프레임 무작위 **부들부들 떨림** 유지 · 부풀기 사인 8rad/s 고정, **속도 고정 · 크기만 `Ramp(세기)` = (세기/2)²로 커짐** — 속도가 세기에 따라 바뀌면 위상이 튀어 덜컥거렸음), `Sway`는 상자 수가 바뀔 때만 높이를 다시 재고 아래 25% 상자는 건너뜀. 터진 상자는 상자마다 트윈 3개 대신 `Fling`의 `DOVirtual.Float` 하나로 포물선 · 회전 · 줄어듦(오브젝트가 지워져도 상자는 풀로 돌아가게 `SetLink` 안 함). 터진 뒤 `Repair.Break()`(고장). 용량 0(고장)이면 검사 안 함. `IOverflowStorage`에 `SetBroken` · `CountLabel` 추가.

#### StorageRepair

- **바뀜 (2026-12-21)**: 고장 목록은 씬 서비스 `Logistics/BrokenStorages`(고장 난 순서, `Count` · `DebugFixAll`) — 옛 정적 `AllBroken`. `StaffWorker.TryRepair` · `DebugMenu`가 읽는다

- **2026-12-16**: `cleanupOnly`(수습 중 색 라인)도 플레이어에게 말풍선 — 돈 · 광고 버튼만(직접 수리 없음), 내면 바로 끝.
[Logistics/StorageRepair.cs](../Scripts/Logistics/StorageRepair.cs) (2026-12-10)

- **역할**: 터진 보관함(팔레트 · 선반)의 고장 · 수리 (GDD 7.2). `StorageOverflow.Attach`가 함께 붙이고 `SharedStorage.Repair` · `Shelf.Repair`로 노출, 존은 `CargoZone.Repair`(StorageZone · ShelfZone이 재정의)로 찾는다.
- **바뀜 (2026-12-12 사용자)**: 알바가 고치는 중에도 플레이어 말풍선이 뜸(`Tick` — 알바만 `repairer == null`일 때 시작). 버튼 3개 [₩ 바로 수리] · [광고 보고 바로 수리](`OnAd` → `AdService.ShowRewarded("storage_repair")` → `Fix(paid)`) · [직접 수리](알바가 고치는 중이면 회색 + "알바가 고치는 중이에요"). `Fix`가 알바 수리를 멈추면 알바는 `IsBroken` false를 보고 다음 일로.
- **동작**: `Break` = `SetBroken(true)`(용량 0) + 선반 모델 5~9° 기울기 · MPB `_BaseColor` 회색 · 글자 "수리 필요" 빨강, `AllBroken` 목록에 넣음. `CargoZone.Tick`이 고장이면 운반 대신 `Tick(who)` — 고치는 사람이 있으면 무시, 알바면 바로 `StartRepair`, 플레이어면 월드 캔버스 말풍선(`[₩비용 바로 수리]` → `Wallet.TrySpend` → `Fix(paid)` 반짝, `[직접 수리 N초]` → `StartRepair`). 수리 중 = `PlayerMover.Frozen` + 든 상자 숨김(`ShowCarried` — `Cargo.Visual` 끔, `StopRepair`에서 켬, 2026-12-11), 0.45초마다 두드림(모델 펀치 · 고치는 사람 끄덕임 · 연기 · "뚝딱"), 존을 벗어나면 멈춤, `RepairSeconds`면 `Fix`(되돌리고 `SetBroken(false)` · 연기 · "수리 완료!"). 공용 `Smoke(pos, scale, burst, emitTime)`.
- **연결**: 수치 `LogisticsConfig.repairCost`(300) · `repairSeconds`(코드 5 · 에셋 60) `임시`. 알바는 `StaffWorker.TryRepair`(판단 때 스캔보다 먼저, 고장 · 고치는 사람 없음 · 다른 알바가 가는 중 아님 · 가장 가까운 것).
- **바뀜 (2026-12-10 범위)**: `Attach(…, body, cleanupOnly)`. 팔레트는 `StorageOverflow.Attach`가 자식 `Box_Interaction`(판)을 찾아 모델로, 보관함의 `StorageZone`을 `body`(말풍선 · 두드림 · 연기 · 펀치 중심)로 넘김 — 하차 · 상차는 `SharedStorage`가 모듈 `Content`에 있어 예전엔 모듈 전체가 들썩였음. 판은 `Crumple` = 메시 사본의 정점을 펄린 노이즈로 꺼뜨리고 한쪽 모서리를 내려앉힘(판 크기 비례) + 2~4° 기울기, `Fix` · `OnDestroy`에서 원본 메시로(사본 Destroy). 판이 없는 분류대 = `cleanupOnly`: 글자 "수습 중..." 주황, `RepairSeconds` 뒤 저절로 `Fix`(말풍선 · 알바 · `AllBroken` 없음).
- **바뀜 (2026-12-12, 사용자)**: 고치는 사람 모션 = `CharacterAnimator.UsePacking`(packing 반복) — `StartRepair`가 켜고 `StopRepair`(완료 `Fix` 포함)가 끈다. 옛 두드릴 때마다 꾸벅(`DOPunchRotation`) 삭제. 실제 수리 시간 = 에셋 `repairSeconds` 60.
- **바뀜 (2026-12-12, 사용자)**: 분류대 `cleanupOnly` 글자 "수습 중..." → **"수습 중 N초"**(남은 초 올림, 주황) — 수리 중 "수리 중 N초"와 같은 `ShowCountdown`(초가 바뀔 때만 글자를 씀).
- **말풍선 자리** (2026-12-13): 선반 가운데 높이 3.6m라 앞쪽 팔에 [직접 수리]가 통째로 가렸음 → 매 프레임 카메라 쪽으로 `Shelf.LabelPull`만큼 당김(화면 자리 · 누르기 그대로).
- **주의**: 고장은 저장 안 함. 배치에서 빼면(Destroy) `OnDisable`이 목록 · 얼림 정리. 찌그러뜨리려면 메시가 읽기 가능해야 함 — `Box_Interaction.fbx` Read/Write 켬(꺼져 있으면 기울임 · 회색만). 말풍선 버튼 위 터치는 `UiHitTest`(EventSystem)가 막아 조이스틱 안 움직임.

#### ShelfModel

[Logistics/ShelfModel.cs](../Scripts/Logistics/ShelfModel.cs)

- **역할**: 보관 구역 선반 모델 하나 (M20-2). 모양 · 상자 칸 배치 · 장애물만 갖는다 (보관함 · 존 · 수량 없음). 정리 (2026-12-01): `ShelfModel_*` 변형에서 꺼진 옛 `Shelf` 메시 2개 · 빈 `Boxes`(boxRoot 없음 = 모델 원점) 제거, 선반 오브젝트 `Shelf_*` 작업 지점은 존 안 앞 2개(±0.7, 선반 쪽 봄)로 — 옛 4개는 3번이 존 밖 · 4번이 랙 안이었음.
- **보라 선반** (M39-2, 2026-12-04): `Shelf_Purple`의 `ShelfModel_Purple/Model` 아래 `Purple_Shelf` 2개는 끄고(프리팹 오버라이드) `Purple_Pallet.fbx`(M_PropUnlit) 하나를 가운데에, 칸 = `boxesPerSide` 1 · `boxRows` 1 · `firstLevelHeight` 0.16(팔레트 윗면) · `levelHeight` 0.7(보라 큰 상자 0.86 × `boxScale` 0.8) → 한 줄로 위로 쌓임. **바뀜** (2026-12-09, 큰 상자 삭제): `boxesPerSide` 2 · `boxRows` 2 · `boxSpacing` 0.5 · `levelHeight` 0.4(일반 상자 0.5 × 0.8) — 팔레트(1.15m) 위 2 × 2 격자.

- **바뀜 (2026-12-11, M47-4)**: `levelHeights`(단마다 높이, 판 간격이 고르지 않은 Prop_2 선반 — 넘는 단은 마지막 + `levelHeight`) · `Levels`(설정 가능, Shelf가 단계마다 넣음). Prop_2 선반은 판이 양팔마다 0.08 다르고 앞뒤로 ±0.04 기울어 있음(상자는 가운데 높이).
- **동작**: `SlotInParent(i)` = i번째 칸을 부모(Shelf) 로컬로. 한 단 = 가로 `boxesPerSide` × 세로 `boxRows`(0이면 정사각형), 다 차면 위 단. `IconRenderer`(구역이 색칠). `Shelf.prefab` = 모델 `Shelf` 1.2배 2개 등 맞대기(2.15 × 1.6m, 3 × 2칸, 첫 단 0.29 · 단 높이 0.59, M14-3), `PalletRack.prefab` = 1 × 1, 단 높이 1.45.

- **연결**: `ShelfArea` 네 모서리(±2.4)에 중첩 프리팹 — `Shelf.prefab`을 고치면 A~C 구역 선반 전부에 반영 (M19-1). `BeltPlacer`는 모델마다 막힘으로 본다(가운데 통로는 비움).

- **M31-6 (2026-11-30) 색별 모델**: `Assets/Prefabs/ShelfModel_Brown · Green · Blue · Purple` = `Shelf_A` 프리팹 변형, 등 맞댄 `Brown_Shelf` 메시 두 장만 그 색 `*_Shelf` 메시로 바꿈(상자 칸 · 단 높이 그대로). 선반 오브젝트 4종(`Objects/Shelf_*`)의 모델 자식. **보라도 이 모델**(옛 `PalletRack`, 상자 4 유지) — 지게차 동작은 M31-8에서 확인.



#### ShelfZone

- **자리 표시 (2026-12-14, 사용자)**: `Start`에서 자식 `FloorMarks`로 존 크기만큼 흰 테두리 — `Awake`가 아닌 까닭: `Shelf.Awake`가 컷아웃용으로 자식 렌더러를 모두 모은다.
- **상호작용 구간 4 × 4m (2026-12-11, 사용자)**: 색 선반 프리팹 4개(`Shelf_Brown · Green · Blue · Purple`) `Zone` 크기 2 → 4 (ㄷ자 안쪽 폭 약 4.2m 안). 작업 자리(`WorkSlot`)는 그대로.
- **M45-6 ㄷ자 선반 (2026-12-10)**: 존 = 선반 원점(ㄷ자 안쪽 정중앙) **2 × 2**, `WorkSlot` 4개(±0.5, ±0.5, +z 뒤 팔을 봄). 임시 모델 = `Shelf_*` 프리팹의 뒤 1자 = 선반 2개(진짜 `ShelfModel` (−1.08, 0, 3) + 복사 `ArmPiece_6` (1.08, 0, 3)), 양옆 팔은 모델 복사(`ArmPiece_0~5`, x ±3 · z −2.1 / 0 / 2.1, 90° — `ShelfModel` · 아이콘 뗌). 조각 충돌체가 붙어 있어 안쪽은 앞 뚫린 곳으로만 드나듦라 보관함 · 용량 · 상자 칸은 1개 그대로. `ShelfSlot.footprintHalf` (4, 4), 카탈로그 크기 8 × 8.

[Logistics/ShelfZone.cs](../Scripts/Logistics/ShelfZone.cs)

- **역할**: 보관 구역 가운데 존 하나 (2.4 × 2.4m, M20-2 — 옛 선반마다 둘레 존 대체). **내려놓기 먼저** — 같은 품목, Origin = Storage, Normal 상태 화물을 받고 Origin을 Shelf로 바꾼다 (재포장 상자면 `Warehouse.NotifyRepackedShelved`). 내려놓을 것이 없으면 `OrderService.GetDemand(품목) > 0`일 때만 1개씩 꺼낸다 (GDD 8.4). `Shelf` 프로퍼티로 붙은 선반을 읽고, `HasCargoFor`(알바 판단용)를 구현한다. **바뀜** (2026-12-01, 사용자): 선반 오브젝트(`Shelf_*`) 존 = 몸체 둘레 5 × 4(존 위치 선반 로컬 z 0.5, 사방에서 넣고 꺼냄) — 옛 앞 2.6 × 1.

- **M31-8 (2026-11-30)**: 받는 것 = 분류대에서 온 상자(Origin = Storage) — D도 보라 분류대 → 지게차(옛: 지게차는 트럭에서 바로 Origin = Truck).
- **지게차** (M11-8): `Warehouse.CanHandle` — D 팔레트 랙은 지게차 알바만 넣고(Origin = **Truck**, 하차 칸 공간 안 거침) 꺼내고, 일반 선반은 지게차가 못 쓴다. **바뀜** (2026-12-09): 지게차는 모든 선반 · 분류 팔레트를 씀 (D는 여전히 지게차만 → 2026-12-10 누구나).

- **알림** (M13-3, 플레이어만): 하나도 못 넣으면 이 색 상자(Origin = Storage)를 들었으면 '가득'(선반 꽉 참), 그 밖의 상자(다른 색 · 트럭 화물 · 반품)면 '넣을 수 없음'. 선반에서 꺼낸 상자(상차로 가는 중)는 안 센다. 글자 원본 = `Shelf.CountLabel`.

- **되돌리기** (M17-1, 2026-11-20): `PartService.OutboundOpen`이 아니면(2파트가 끝나 회차한 뒤) Origin = Shelf인 같은 품목도 받는다 — 플레이어 · 알바(`StaffWorker`가 배달할 곳으로 찾아감) 모두. 2파트 중엔 들고 기다린다.

- **주의**: 정차한 트럭이 없으면 수요가 0이라 집지 않는다. 꺼낸 화물의 Origin은 `Shelf` 그대로 — 상차 시간엔 상차 존만 받는다.

- **분류 건너뛰기** (M45-2, 2026-12-10): 플레이어는 하차 칸에서 집은 분류 전 상자(Origin = `Unscanned`)도 넣는다 — 넣을 때 `Reveal`로 분류됨. 알바는 분류 테이블이 없을 때만(M45-3, 운반 알바). 검수(`IScanStation` · `Update` 게이지 · 오분류 옮기기)는 삭제.



> **M23-1 (2026-11-28)**: `TrashDropZone` · `RepackTable` 스크립트와 반품 · 쓰레기장 모듈 프리팹(`Module_Returns` · `Module_Trash`) 삭제 — 반품 · 쓰레기장이 기획에서 빠짐. `CargoState` Return · Trash, `CargoOrigin` ReturnPallet · Trash, `StorageKind` Returns · Repacked · RepackInput · Trash, `StaffRole.Returns`도 삭제(남은 값의 저장 숫자는 그대로). `Cargo.Repack` · `Warehouse.NotifyRepackedShelved`(프로토타입 목표 집계) · 정산 '반품 처리' 줄 · 반품 알바 직무 열도 없음.



#### ShelfSlot

[Logistics/ShelfSlot.cs](../Scripts/Logistics/ShelfSlot.cs)

- **역할**: **선반 오브젝트 뿌리** (M31-2, 2026-11-30 — 옛 M20-2: 색 보관 구역 모듈 가운데 자리). 켜질 때 `ShelfSlot.All`에 스스로 등록하고, **`Start`에서 같은 오브젝트의 보관함(`Shelf`)을 설정 · 등록한다** → 어느 보관 구역에 놓이든 선반이 생기는 순간 Warehouse가 찾는다. 선반 모델은 중첩 프리팹 (M19-1).

- **동작**: `item`(선반 색 품목, 비우면 설정 안 함), `capacity`(선반 6 · 보라 4, 0 = `LogisticsConfig.shelfCapacity`), `unlockLevel`, `order`, `Occupant`(보관함), `footprintHalf`(바닥 반 길이, 3 × 3칸 = 1.5) → `WorldFootprint`(패드가 피함).

- **연결**: `Warehouse.SetupShelf(slot, shelf)`. 프리팹은 MCP로 만든 것 — `StandardModules.BuildShelfGroup`(옛 구역 선반)은 아직 옛 모양.

- **주의**: 보관함이 없으면 경고만 낸다.



#### Warehouse

[Logistics/Warehouse.cs](../Scripts/Logistics/Warehouse.cs)

- **역할**: 창고 전체의 선반 목록과 재고 집계. 씬에 하나 (`Site/Logistics`). `SetupShelf`의 팝(`FacilityPop`)은 `SetUpdate(true)` — 배치 화면(게임 멈춤)에서 꺼낸 선반이 크기 0에 머물러 모델이 안 보이던 버그 (2026-12-01).

- **선반 단계** (GDD 7.3 · 19b, **M31-2 2026-11-30: 선반마다 따로** — 옛 보관 모듈 단위 · `ShelfModules` · `FirstShelfOf` 삭제): `GetShelfStage(shelf)` = `Shelf.Stage`, `RaiseShelfStage(shelf)` = 단계 +1 → `SetCapacity(CapacityAt(단계))` + 살짝 튀기(`DOPunchScale`) → 6 · 8 · 10. `Unregister(shelf)` = 선반이 사라질 때 목록에서 뺌. **크기 0에서 키우는 `FacilityPop`은 쓰지 않는다** — 팝업으로 멈춘 동안 0에 머물러 그때 들어온 상자가 크기 0으로 붙는다 (`CargoPile.Add`는 `SetParent(root, true)`).

- **지게차 규칙** (M11-8): static `IsLarge(item)`(`GameDatabase.GetCompanyOf().IsLarge`), `CanHandle(who, item)` = 지게차 알바(`Interactor.Forklift`)는 모든 색(2026-12-09, 옛 D만) · 나머지(플레이어 포함)는 D 말고만. `SharedStorage.CanGive` · `PlanForShelves(forklift)` · `StaffWorker.IsRoleZone`(지게차 = 모든 분류 팔레트 · 선반)도 같은 규칙. `LargeRoom(item)` · `DirectLoad(item)`은 옛 D 전용 트럭용 — M31-8 뒤로 부르는 곳은 `TruckPickupZone`(지게차가 D 트럭에서 꺼내기)뿐인데 D 트럭이 안 오므로 쓰이지 않음. **바뀜** (2026-12-10, 사용자): `CanHandle` = 누구나(D도 일반 상자), `PlanForShelves` forklift 인자 · `SharedStorage` 중간 공간 · 분류 칸 · `StaffWorker` 운반의 D 제외 삭제. 지게차 차이는 적재량(`StaffRules.forkliftCarryMultiplier`)뿐.
- **D 물류 열림** (M31-8, 2026-11-30): static `LargeOpen` = 지게차 구역 열림 + `SiteExpansion.Forklifts` ≥ 1 + 보라 분류대(`SharedStorage.HasSorted`) + 보라 선반(`HasShelf`). 열리면 스캔 색 후보에 D가 들어간다(`SharedStorage.CollectScanColors`). **바뀜** (2026-12-10, 사용자): 지게차 구역 · 대수 조건 삭제 — 보라 분류 칸 + 보라 선반만.

- **동작**:

  - `SetupShelf(slot, shelf)`: 선반 보관함에 자리의 품목 · 용량을 넣고 목록에 등록한다 (팝 연출). 선반을 만들지 않는다 (M19-1). 목록 = **선반 오브젝트마다 1개** (M31-2), 같은 색 선반은 여러 개.

  - `NearestShelfWithSpace(item, from)`: 그 색 선반 중 빈자리 있는 가장 가까운 것 (가이드 화살표)

  - `HasShelf(item)`: 그 색 선반이 하나라도 있나 = 보관 구역이 지어졌나 (하차 트럭 후보, M13-1)

- **주의**: 선반을 월드 좌표로 세우면 안 된다 — 해금 모듈은 팝 연출로 크기 0에서 시작해 모듈 중심에 붙는다.

  - `GetShelfFreeSpace(item)`: 그 품목 선반들의 빈자리 합

  - `GetStock(item)`: 선반 + 공용 보관소의 그 품목 수 (교착 방지 가중치용)

  - `CountCarried(item, origin)`: 모든 interactor가 들고 있는 수 (중복 운반 방지, 수요 계산)

  - `GetReservedShelfSpace(item)` · `ReserveShelfSpace(item, n)` · `UnreserveShelfSpace(item, n)`: 분류 알바가 채우러 가는 선반 빈자리 예약 ([GDD 8.4](GDD.md#84-수요-계산)). 공용 보관소가 그만큼 덜 내준다.

  - `RepackedShelved` · `NotifyRepackedShelved()`: 재포장한 반품이 선반에 들어간 수 (`ShelfZone`이 부름). 1이 되면 프로토타입 목표 달성 로그 (완료 표시는 2순위).



#### InboundTruck

[Logistics/InboundTruck.cs](../Scripts/Logistics/InboundTruck.cs)

- **역할**: 입고 트럭 1대. 실은 품목 목록과 남은 수량 표시만 가진다. 움직임은 `InboundBay`가 한다.

- **모델** (M16-4): `Load` 때 `CompanyDefinition.GetTruckModel(트럭 단계)`(색 × Small · Middle · Big)로 모델을 갈아 끼운다 — **바뀜** (M36-2): 갈아 끼우기는 `TruckRig.SetModel`(같은 오브젝트, `rig`)이 한다. 황금 트럭은 `goldModels[단계]`로 바꾸고 금색 칠하기는 안 함(빛 · 반짝임만, 금 모델이 없을 때만 칠함).

- **풀** (2026-11-23): `TruckPool`에서 꺼내 쓴다. `ResetForPool()` = 실은 화물 · `Reserved` · `Company` · 황금(PropertyBlock 지움, 반짝임 오브젝트는 Destroy — 점광원은 2026-12-05 삭제) 지우기. 모델은 다음 `Load`가 바꾼다.

- **동작**: `Load(company, items)`, `TakeCargo()`(뒷문 `cargoExit` 위치에 화물을 만들고 Origin = Truck. `SharedStorage.ReturnsOpen`이면 `returnChance`(10%) 확률로 반품 상자). 하차 알바 예약: `Reserved`(집으러 오는 수), `Available`(= 남은 화물 − 예약), `Reserve(n)` · `Unreserve(n)`. `CountOf(item)` = 남은 그 품목 수 (상차 주문 색 후보).



#### InboundBay

[Logistics/InboundBay.cs](../Scripts/Logistics/InboundBay.cs)
- **M53-7 (2026-12-15)**: 하차 모듈 삭제 → 하차 오브젝트 `Prefabs/Objects/UnloadDock.prefab`(옛 `Module_LotInbound_M`의 `Content`를 뿌리로, 팔레트 가운데 = 원점, 바깥 −x 2m = 벽 줄). 뿌리 = `SharedStorage` + `PlacedObject` id `Unload`, `TruckDock/Parking`에 `WallDoor`. 로컬 좌표만 쓰므로 코드는 그대로 — 트럭은 벽 밖 주차 · 줄(옛 규칙).

- **회차 삭제** (M26-1, 2026-11-29): 옛 '상차 파트 시작에 정차 트럭 회차' 없음 — 트럭은 다 비울 때까지 남는다.

- **역할**: 하차 베이 1곳. 하차 주차장 모듈 안에 있다. [3.4](#34-입고-트럭-한-대)의 주차 · 출발을 코루틴으로 실행한다. 트럭 도착 · 색은 `InboundQueue`가 정한다 (M13-9).

- **칸 앞 줄 · 도로** (2026-11-25): `LineSlot(i, spacing)` · `LineRotation` = 이 칸 대기 줄 자리(주차 방향 그대로, `spawnPoint`에서 바깥쪽 `lineOffset` 12m부터). 받은 트럭은 줄 맨 앞에서 도로를 건너 **후진으로 곧장** 주차(`TruckReverseDuration` 그대로 `임시`), 떠날 때 앞으로 나가 칸 앞 도로(`roadOffset` 4.8m)에서 왼쪽으로 꺾어 `exitDistance` 15m 가서 작아지며 사라진다.

- **황금 트럭** (M13-16): 금은 `TruckPickupZone`이 쏟는다. 이 베이는 트럭이 빌 때까지 기다렸다가 보낸다. 떠난 트럭은 `TruckPool.Release` (2026-11-23).

- **동작**: `InboundQueue.Request(this)` → `Receive(truck)`로 받을 때까지 대기. 꺼지면(`OnDisable`) 기다리는 목록에서 빠진다. `Storage` = 이 칸의 상자 두는 공간 (`Awake`에서 `GetComponentInParent<SharedStorage>()`, M13-2).

- **연결**: `InboundQueue.Instance`, `parkPoint`(주차 위치 · 방향), `spawnPoint`(주차 칸 바깥 끝 — 도로 · 줄을 여기서 잰다). `truckPrefab` 필드는 생성에 안 씀 (`InboundQueue`가 생성) — 기즈모가 `TruckRig.BackZ`를 읽는 데만 씀.
- **기즈모** (2026-12-13): 빨간 선 · 점 = 주차한 트럭 뒷면 끝(`parkPoint` + 앞 × `BackZ` −2.2, 짐칸 문이 멈추는 곳), 주황 상자 = 차체(`Truck_White_Level2` 4.72 × 9.26m `임시`). 끝점을 옮기려면 `parkPoint`를 옮긴다 (줄 · 나가는 길은 `spawnPoint` 기준이라 그대로). 지금 뒷면 = 모듈 로컬 x −6.44 (모듈 끝 −6에서 0.44m 안쪽 벽에 붙음).

- **주의**: 트럭은 **베이 기준 로컬 좌표**로 움직인다 (`parkPoint` · `spawnPoint`는 베이 바로 아래 자식이어야 함). 확장 모듈은 크기 0에서 커지는 중(`FacilityPop`)에 첫 트럭이 나오므로, 월드 좌표를 쓰면 엉뚱한 곳에서 들어온다 (2026-11-12 수정). `OutboundBay`도 같다.



#### InboundQueue

- **M56-12 (2026-12-16)**: 튜토리얼 첫 하차 트럭도 평소 상자 수(1단계 30) — 옛 `TutorialBoxes`(8) 제한 삭제, 황금만 막음.
- **M56-6 (2026-12-16)**: 산 하차 트럭만 온다 — `fleets`(칸 → 트럭마다 다시 올 시각) · `slotOf`(나간 트럭 → 칸 · 자리). 대수(`PlayerUpgrades.UnloadTrucks`)를 칸마다 고르게(1곳 최대 `LogisticsConfig.inboundTrucksPerDock`), 줄은 칸마다 `inboundQueueSize`. `Returned(truck)`(InboundBay가 다 쏟고 부름) → `GetInboundReturn(단계)`초 뒤 다시. `inboundArrivalInterval` 삭제, `FillAtOnce` = 돌아오는 시간 0. 상자 1개 1초(`truckDumpInterval`), 싣고 오는 수 `normalTruckCapacity` 30 · 32 · 36 · 40

[Logistics/InboundQueue.cs](../Scripts/Logistics/InboundQueue.cs)

- **M31-8 (2026-11-30)**: 트럭 = 일반(D 아닌 선반이 하나라도 있을 때) · 황금만. **D 전용 트럭 삭제**(`largeTruckChance` · `ComposeInboundLoad(large)` 안 씀) — D는 일반 트럭 미분류 상자가 스캔에서 D로 정해짐(`Warehouse.LargeOpen`).
- **역할**: 하차 트럭 도착 · 차량 대기열 (GDD 7.1, M13-9). 하차장에 넘기는 것은 `PartService.InboundOpen`일 때만 — 아니면 `Request`가 기다리는 목록에 넣고 `Update`가 열릴 때 줄 맨 앞부터 `Dispatch` (2026-11-19). SiteGrid 오브젝트에 붙는다 (`SiteBuilder.BakeGrid`).

- **동작** (2026-11-25 **바뀜**: 한 줄 → 하차 칸마다 칸 앞 줄): 도착 루프 = 줄 합계가 `InboundQueueSize` 미만이고 선반 있는 입고 색이 있고 받을 칸이 있을 때 트럭 생성 → `InboundArrivalInterval` 대기. 받을 칸(`PickBay`) = 줄이 몫(합계 ÷ 칸 수, 올림)보다 짧은 칸 중 (줄 + 주차 중 1)이 가장 적은 칸 — 비어 기다리는 칸이면 칸 앞에서 바로 넘기고, 아니면 그 칸 줄 끝(`InboundBay.LineSlot`)에 팝. `Request(bay)` = 그 칸 줄 맨 앞을 넘기고 나머지를 당김 (0.6초). **바뀜 (2026-12-10)**: 한 시계 + `PickBay`(동점이면 늘 첫 칸 → 한 하차장에만 옴) 삭제 → 칸마다 `nextArrival` 시각. 매 프레임 칸을 돌며 시각이 지났고 줄이 몫보다 짧으면 `Arrive(칸)`, 다음 = 지금 + 간격 × 0.7 ~ 1.3 `임시`(줄이 차 있으면 시각만 미룸). 처음 시각 = 무작위 0 ~ 간격(첫 트럭은 0), `Cancel`이 지움. 대기 자리 표시(반투명 판 `TruckWaitSlot_칸_n`)는 칸마다 줄이 처음 그 길이가 될 때 만든다 — 재질은 에셋 `markerMaterial`(`Art/Materials/M_TruckWaitSlot`, URP Unlit 반투명).

- **바로 채우기** (2026-11-25, TycoonTest): `FillAtOnce`(TycoonTest가 켬, 이 오브젝트가 사라지면 꺼짐)면 도착 간격 대신 한 프레임에 한 대 — 줄을 바로 채우고 빠지면 바로 보충, `OnShift` 때 줄을 돌려보내지 않는다. TycoonTest 줄 75 = 15칸 × 5대 (2026-12-14, 옛 8칸 40대).

- **풀** (2026-11-23): 트럭은 `TruckPool.Get`으로 꺼내고 회차 · 하차 후 `TruckPool.Release`로 돌려준다(Destroy 안 함). 시작 때 `Prewarm(InboundQueueSize + 하차 칸 수)`(2026-11-25 — 동시에 나오는 최대, 확장으로 는 칸은 도중에 만듦).

- **회차 삭제** (M26-1, 2026-11-29): 옛 '상차 파트 시작에 줄 트럭 돌려보냄' 없음. `SendAway(줄)`은 칸이 사라질 때만.

- **주의**: 실행 코드에서 `Shader.Find`로 재질을 만들지 않는다 — 빌드에서 셰이더가 빠져 null 예외 → 도착 코루틴이 멈춰 **트럭이 안 나오고** 판이 분홍이 됐다 (2026-11-18 빌드 버그).

- **연결**: `truckPrefab`(`InboundTruck.prefab`), `headPosition`(0, 0, −21 = 서쪽 도로 하차 1 옆) · `lineDirection`(+z) · `spacing` 7 · `truckYaw` 180 `임시`, `LogisticsConfig.InboundArrivalInterval` · `InboundQueueSize`.

- **주의**: 대기 자리 표시는 기본 큐브 + URP Unlit 재질을 실행 중 만든다 (에셋이 오면 프리팹으로). 줄 자리는 월드 좌표라 부지 · 배경이 바뀌면 같이 고친다.



#### TruckPickupZone

[Logistics/TruckPickupZone.cs](../Scripts/Logistics/TruckPickupZone.cs)

- **바뀜** (2026-12-02 2차): `DumpBoxes` — 하차 팔레트에 자리가 있으면 바로 쏟는다(1차의 `waitEmpty` 삭제). 방금 쏟은 상자가 먼저 집히던 문제는 `SharedStorage.FindForShelves`가 착지한 상자 먼저 고르는 것으로 막음.
- **역할**: 주차한 트럭 뒷문 앞의 집기 존. `bay.DockedTruck`에서 화물을 꺼낸다. 트럭이 없거나 이동 중이면 아무것도 안 준다. `Bay` 프로퍼티로 베이를 노출한다 (알바가 예약할 트럭을 찾음). `HasCargoFor`(알바 판단용)는 트럭의 `Available > 0`이고 `Room > 0`일 때만 참이다. 둘 다 집는 알바의 자기 트럭 예약(`Interactor.Reserved(this, null)`)을 더해 본다(2026-11-26, `TryGive`의 `Room`도).

- **M24-1 (2026-11-28)**: 일반 · 색 트럭은 정차하면 `DumpBoxes`가 `LogisticsConfig.truckDumpInterval`마다 하차 팔레트에 1개씩 쌓는다(팔레트가 차면 멈춤). `HasCargoFor` · `TryGive`는 D(가구) 트럭 + 지게차 알바만 — 플레이어 · 하차 알바는 트럭에서 꺼내지 않는다. 아래 꺼내기 설명은 옛 내용.

- **지게차** (M11-8): D 트럭은 지게차 알바만 꺼낸다 (`LargeRoom > 0`, `Home` 없음 — 하차 칸 공간 안 거침). 일반 트럭은 지게차가 못 꺼낸다.

- **동작** (M13-2, GDD 7.2): `Room` = 이 칸 공간 용량 − 공간 수 − 이 칸 트럭에서 꺼내 든 수(플레이어 · 알바, `Cargo.Home`) − 트럭 예약. 0이면 플레이어도 알바도 못 꺼낸다 → 공간이 넘치지 않는다. 플레이어가 막히면 트럭 위에 '공간 가득' (`CargoZone.Notice`, 1.5초마다 최대 1번). 꺼낸 화물에 `Home = bay.Storage`를 넣는다.

- **금** (M13-16, GDD 6.4, 2026-11-18 바뀜: 하차 칸 공간 → 이 존): 황금 트럭이면 `Update`에서 0.08초마다 금을 이 존 바닥 `CargoPile`(`GoldenTruckConfig.PileLayout`)에 쏟는다 — 공간 칸 안 차지, 꺼내 들 수 없음. **쏟는 중 · 마지막 덩이 착지 전(`absorbReadyTime`)엔 흡수 안 함** (2026-11-19). 그 뒤 `Interactor.All` 중 반경(`cashPickupRadius` + `AbsorbRadiusBonus`) 안의 누구든 하나씩 흡수(`AbsorbGold`) → 닿으면 `Wallet.AddToPiggy(다발 × ValueMultiplier)` + 머리 위 `+금액`(`CashFlyEffect.PopAmount`, M41-9). 쏟기 · 흡수 값은 `GoldenTruckConfig`.



#### OutboundBay

- **M56-5 (2026-12-16)**: 트럭 대기 시각 목록이 칸마다(옛 색마다 공용). `AssignedTrucks` = 가진 대수를 켜진 칸마다 고르게(앞 칸 +1), 1곳 최대까지. 싣는 수 · 돌아오는 시간 = 이 칸 색 × `LoadStage`

[Logistics/OutboundBay.cs](../Scripts/Logistics/OutboundBay.cs)

- **바뀜 (M53-9)**: 출발하는 순간 `Pay` — 보상을 `Wallet.AddToPiggy`(= 지갑 · 번 돈)에 바로 더하고 `CashFlyEffect.Fly`로 트럭에서 HUD 지갑 아이콘으로 지폐 1~8장(20원당 1장). `cashZone` 필드 · 돈 더미 삭제. `ShippedCount`(출고 수) = 튜토리얼 '첫 돈'.
- **바뀜 (M53-8)**: 상차 = 오른쪽 벽 오브젝트 `LoadDock_*`(`PlacedObject` 있음) — 색 `ColorOf` = 그 카드의 `company`(옛 `Module_Out{n}` 이름은 모듈 없는 테스트용). 트럭 대수는 색마다 공유(static `Fleets`, `ResetStatics`에서 비움) — 같은 색 상차 여러 개가 그 색 트럭을 나눠 씀.
- **주차 자리 (2026-12-13 사용자 '입구와 더 가깝게')**: `Module_LotOutbound(_M)`의 `ParkPoint` x −11.14 → **−8.64**(하차 칸과 같음) — 트럭 뒷면이 모듈 로컬 x −6.44(입구 벽, 모듈 끝 −6)에 붙음. 싣는 존(`LoadZone` −4.32)은 그대로.
- **2026-12-12 (사용자: 트럭 구매 · 강화 분리)**: 이 색 트럭 대수(`PlayerUpgrades.TruckCount`)만큼 `readyAt`(트럭마다 다시 들어올 시각, 나가 있으면 MaxValue). 루프 = `FirstReady`(가장 먼저 돌아온 트럭) + 주문 생성 → 정차 · 상차 · 출발, 떠난 트럭은 `GetOutboundReturn(그 색 단계)` 뒤 다시 대기열, 다음 트럭은 나간 트럭이 빠진 뒤(떠나는 시간 + 0.25초) 바로. 머리 위 `QueueLabel` `대기 n대`(`Update` 10프레임마다 `SyncFleet` · `ShowQueue`, 0이면 숨김).
- **M46-5 (2026-12-11)**: 트럭이 떠난 뒤 다음 트럭까지 = 그 색 · 단계 **돌아오는 시간**(`CompanyDefinition.GetOutboundReturn`, 옛 `OutboundRespawnDelay` 안 씀). 트럭 모델 = 주문 색, 크기 = 단계(1 · 2 작은 · 3 중간 · 4 큰, `OutboundTruck.Assign`)
- **M48-0 (2026-12-11)**: 칸 색 `Company` = 모듈 이름 `Module_Out{n}` → `Database.Companies[n-1]`(Start에서 — 이름은 Instantiate 뒤에 붙음), `CreateForTruck(Company)`로 그 색 트럭만. `HasBayFor(company)` = 그 색(또는 색 없는 테스트 칸)이 있나 — `OrderService.CanCreateForTruck` · `SharedStorage.PickInboundItem`(새 지역 상자 조건)이 씀
- **M46-6**: 싣는 속도 — `OutboundTruck.ReadyToLoad`(받은 뒤 `LogisticsConfig.GetOutboundLoadSeconds(단계)` 지나야 다음), `TruckLoadZone`이 `CargoZone.ReadyToReceive`로 내려놓기를 기다리게 함

- **M26-1 (2026-11-29)**: 옛 하루 끝 회차 삭제 — 파트 · 하루가 바뀌어도 정차한 트럭은 다 실을 때까지 남는다. 새 트럭은 파트 진행 중이면 언제나(튜토리얼만 상차 파트).

- **역할**: 상차 베이 1곳. 상차 주차장 모듈 안에 있다. [3.6](#36-주문-한-건)의 트럭 부분을 코루틴으로 반복한다.

- **동작**: 칸이 비고 `PartService.OutboundOpen`(사무실 전 또는 상차 파트, 2026-11-19)이면 `OrderService.CreateForTruck()`으로 새 주문 → 트럭 생성 · 후진 주차 → `MarkDocked` → 주문이 다 차면 마지막 상자가 들어갈 때까지 기다림 → **출발하는 순간** `Complete` → 돈(줄마다 실은 수 × 색 단가)을 `cashZone`에 쌓음 → 출발 → `OutboundRespawnDelay` 뒤 다음 트럭. 트럭은 `TruckPool.Get` · `Release`(시작 때 `Prewarm(2)` `임시`, 2026-11-23).

- **연결**: `OrderService.Instance`, `truckPrefab`(OutboundTruck), `parkPoint`, `spawnPoint`, `cashZone`. 하차 베이(`InboundBay`)와 구조가 같다. 정적 `All`(켜진 상차 칸). `InboundBay.All`도 같다.



> **M26 (2026-11-29)**: `WorkCheck` 삭제 — 남은 시간 보너스(M17-3)가 없어짐.



#### OutboundTruck

[Logistics/OutboundTruck.cs](../Scripts/Logistics/OutboundTruck.cs)

- **역할**: 출고 트럭 1대. 주문 1건을 맡고 위에 **주문 말풍선**(`OrderBubble`)을 띄운다 (GDD 12.2): 모든 줄 합 `실은 / 필요` + 막대, 색 = 덜 실은 첫 줄 `TapeColor`, 다 실으면 초록.
- **바뀜 (2026-12-11)**: 옛 글자 게이지(`색 이름 실은/필요 ■■□`) 대신 말풍선. 프리팹 `OrderLabel`(TMP)은 자리 · 글꼴만 빌려 주고 꺼진다 — 처음 `Bubble`을 쓸 때 그 자리에 만든다.

#### OrderBubble

[Logistics/OrderBubble.cs](../Scripts/Logistics/OrderBubble.cs)

- **역할**: 상차 트럭 주문 말풍선 (시안 A). 월드 캔버스 · 둥근 그림(9-slice)을 모두 코드로 만든다 — 프리팹 · 텍스처 파일 없음.
- **동작**: `Create(parent, 자리, 글꼴)` → `Set(실은, 필요, 색)` · `Punch()`(실을 때). `Billboard.PullToCamera = 8` — 상차 문 벽에 가리지 않게.
- **주의**: 숫자는 `enableAutoSizing`(30~56) · 줄바꿈 없음, ` / 필요`는 `<size=60%>` — 절대 크기 태그를 쓰면 자동 크기에서 안 줄어든다.

- **모델** (M36-2): `Assign` 때 `TruckRig.SetModel(GameDatabase.GetRandomTruckModel(트럭 단계))` = 회사 트럭 색(갈 · 초 · 파 · 보) 중 무작위 × 단계 (옛 `Prop_old/Truck.fbx` 대신, 뒷면 z −2.2 = 옛 모델 뒷면). 일반 하차 트럭(`InboundTruck.LoadNormal`)도 같은 함수.
- **바뀜 (2026-12-11, M47-5)**: 모델 = 주문 회사 `CompanyDefinition.GetTruckModel(상차 트럭 단계 − 1)` — 회사마다 4칸(1 · 2단계 = `Prop_2/Truck_<색>_Level1 · 2`, 3 · 4단계 = 새 모델이 올 때까지 옛 Prop_1 중간 · 큰). 하차 트럭(`InboundTruck.Load` · `LoadNormal`)은 모두 흰색 `LogisticsConfig.normalTruckModels[0]` = `Truck_White_Level2`. `GameDatabase.GetRandomTruckModel` 삭제.

#### TruckRig

[Logistics/TruckRig.cs](../Scripts/Logistics/TruckRig.cs)

- **역할**: 트럭 모델 갈아 끼우기 · 뒷문 · 바퀴 (M36-2). `InboundTruck` · `OutboundTruck` 프리팹 루트에 붙는다.
- **동작**: `SetModel(prefab)` = `modelRoot`(`Model`) 아래 모델을 켜고 끔(풀 트럭이라 한 번 만든 모델은 유지), 크기 `modelScale` 0.85, 재질 `modelMaterial`(M_Prop · 옛 모델은 옛 팔레트), 뒷면(로컬 −z 끝)을 `backZ` −2.2에 맞춤, 충돌체 삭제 → `Bind`. **바뀜** (2026-12-05, 사용자): 모델 렌더러 `shadowCastingMode` = Off(구운 그림자에 찍히면 떠난 자리에 그림자가 남았다), 모델마다 트럭 로컬 바닥 크기 · 중심을 한 번 재 두고 `SetModel` 때 루트에 타원 블롭 그림자(차체 × 1.1 `임시`). `Bind`는 이름으로 `Left_Door` · `Right_Door` · `Wheel`을 찾아 닫힌 회전을 저장. `SetDoorsOpen(bool)` → 문을 수직축 ±`doorAngle`(95°)로 `doorDuration`(0.5초) 동안 SmoothStep. 바퀴는 `LateUpdate`에서 트럭이 모델 앞쪽으로 움직인 거리 ÷ `wheelRadius`(0.35 × 모델 크기)만큼 로컬 x축으로 굴림.
- **BackZ** (2026-12-13): `backZ` 읽기 전용 — `InboundBay` 기즈모가 뒷면 끝점을 그린다. 새 Prop_2 모델은 피벗이 뒤쪽 가운데지만 정렬은 renderer bounds 기준이라 피벗과 무관.
- **연결**: `InboundBay` · `OutboundBay`: 주차 끝 → `SetDoorsOpen(true)` → `DoorsOpen`(다 열림)까지 기다린 뒤 `DockedTruck` = 트럭(쏟기 · 지게차 하차 · 싣기 시작) → 다 비면(주문 완료) `DockedTruck` = null → `SetDoorsOpen(false)` → `DoorsClosed`까지 기다린 뒤 출발 (사용자 2026-12-02).
- **바뀜 (2026-12-11, M47-5)**: `modelScale` 0.85 → 1(원본 크기). 문 = `Door` 목록(닫힌 위치 · 회전 · 경첩 · 축 · 방향, `MakeDoor`). 세로 문(Prop_1 뒷문)은 옛 그대로(제 피벗, 세로축, 왼 + · 오른 −). **납작한 문 = Prop_2 지붕 뚜껑**: 모델 공간 메시 경계로 판단(높이 < 0.3 × 가로 · 세로 중 큰 값), 경첩 = 바깥 x 모서리, 축 = 트럭 길이축(모델 +z), 안쪽 모서리가 위로 젖혀짐 — Level2는 두 문 이름이 다 `Right_Door` · 피벗이 판 가운데라 이름 · 피벗 대신 모양 · 위치로 정함. 경계는 로컬 TRS를 곱해 계산(풀 트럭 크기 0이어도 됨). Prop_2 트럭은 바퀴가 따로 없어 안 굴림.
- **버그 수정 (2026-12-14)**: 문 진행(`door`)은 `Mathf.Approximately`가 아니라 `!=`로 멈춘다 — 고정 120fps(Δ 1/120)에서 0.9999997에 멈춰 `DoorsOpen`(>= 1)이 영영 false → `DockedTruck`이 안 정해져 하차 트럭이 문만 열고 안 쏟았다(안드로이드). `MoveTowards`는 목표에 딱 닿는다.
- **주의**: 금색 `*_Truck_Door_Wheel` 클립은 부품 이름 번호가 색 트럭과 달라(`Door001` · `Door002`) 쓰지 않고 각도만 참고. 2m 넘게 뛴 프레임(풀 · 줄 자리 순간이동)은 바퀴를 굴리지 않는다. 트럭 크기가 0이어도 `CreateModel`은 잠깐 크기 1로 재고 되돌린다.
- **측정용 모드** (2026-12-04): static `DebugView` (기본 `Normal`, `RenderingProbe`만 바꿈). `NoRig` = 바퀴 안 돌리고 문은 목표 각도로 즉시 · Animator 삭제, `Plain` = 모델 대신 큐브 1개(꺼 둔 템플릿 복제, M_Prop), `Hidden` = 모델 렌더러 `forceRenderingOff`(트럭 번호 글자는 남음). 트럭 fbx는 Generic이지만 Play 중 모델에 Animator가 없다(0개 확인) → 트럭 움직임은 Animator 애니가 아니라 이 코드뿐.

- **동작**: `Assign(order)`, `Receive(cargo)` — 주문에 기록하고 상자는 뒷문(`cargoEntry`)으로 날아 들어가 풀로 돌아간다.

- **풀** (2026-11-23): `TruckPool`에서 꺼내 쓴다. 주문 구독은 `AddTo(this)` 대신 필드로 들고 `Assign` · `ResetForPool` · `OnDestroy`에서 푼다(재사용 때 이전 주문 구독이 남지 않게).



#### TruckPool

[Logistics/TruckPool.cs](../Scripts/Logistics/TruckPool.cs)

- **역할**: 하차 · 상차 트럭 풀 (2026-11-23). 트럭 `Instantiate` 32ms · `Destroy` 56ms 끊김(TMP `Awake` · `OnDestroy`)을 없앤다. `IPooledTruck`(`ResetForPool`)을 구현한 트럭만.

- **동작**: 씬에 두지 않는다 — 처음 쓸 때 `TruckPool` 오브젝트가 지금 씬에 생기고, 씬과 함께 사라진다. 프리팹마다 `ObjectPool`(최대 64 `임시`, 2026-11-25 — 16이면 TycoonTest 줄 30대 회차 때 넘친 만큼 지워졌다). `Get(prefab, parent)` = 부모 아래 로컬 0 · 크기 1로 켬. `Release(truck)` = `DOKill` → `ResetForPool` → 끄고 풀 아래로. `Prewarm(prefab, n)` = n대(최대 64)까지 미리 만듦. 풀에서 꺼내지 않은 트럭을 돌려주면 경고 후 Destroy. 감시: `Created` · `Destroyed`(성능 패널 `Truck Pool: new / destroyed` — 시작 뒤 오르면 풀이 모자라거나 풀을 안 거친 트럭).

- **연결**: `InboundQueue`(생성 · 회차), `InboundBay`(하차 후), `OutboundBay`(생성 · 출발 후).

- **주의**: 같은 트럭 객체가 다시 오므로 트럭을 객체로 기억하는 코드는 비워 줘야 한다 — `TruckPickupZone.dumpingFrom`은 쏟기가 끝나면 null (안 그러면 다음 황금 트럭이 `DumpDelay` 없이 쏟음). 모델 교체(`InboundTruck.SetModel`)는 프리팹별로 한 번 만들어 켜고 끈다 (2026-11-25).



#### TruckLoadZone

[Logistics/TruckLoadZone.cs](../Scripts/Logistics/TruckLoadZone.cs)

- **추가** (2026-12-02, M35-2): `OnNothingDropped` → 하나도 못 실으면 `넣을 수 없음` 아이콘. 받는 상자 = 출처 Shelf · Loading, 정상, 정차 트럭 주문에 남은 품목 — 분류대에서 집은 상자(Storage)는 선반에 먼저.

- **역할**: 출고 트럭 뒷문 앞 상차 존. Origin = Shelf이고 정차한 트럭 주문에 남은 품목만 받는다. 받기만 한다.

- **분류 건너뛰기** (M45-2, 2026-12-10): 플레이어가 하차 칸에서 바로 가져온 분류 전 상자(Origin = `Unscanned`)도 받는다. 알바는 안 됨.

- **D** (M31-8, 2026-11-30): 지게차가 D 선반에서 꺼낸 D(Origin = Shelf)를 바로 받는다(중간 공간은 D를 안 받음). **삭제**: 옛 지게차 예외(트럭에서 바로 꺼낸 D · `CanLoadDirect`) — D 전용 하차 트럭이 없어짐.



#### CashCollector

[Logistics/CashCollector.cs](../Scripts/Logistics/CashCollector.cs)

- **역할**: 현금을 흡수할 수 있는 대상 표시 (플레이어). `CashCollector.All`에 스스로 등록한다. Build Site가 Player에 붙인다.



### 4.5b Staff — 알바



#### ForkliftYard · ForkliftYards

[Staff/ForkliftYards.cs](../Scripts/Staff/ForkliftYards.cs)
- **바뀜 (R3-1, 2026-12-18)**: 정적 목록 · 질의(`Count` · `Open` · `Closing` · `FreeCount` · `TryBoard` · `TryGetSpot` · `ClaimForBoard` · `BoardRects` · `CanBoard`)를 씬 서비스 `ForkliftYards`(일반 클래스, `GameLifetimeScope` Scoped)로 옮김 — 자리 목록은 `Registry<ForkliftYard>`(맞바꾸기 `Swap`), 탄 알바 수는 `Registry<StaffWorker>`. 컴포넌트에는 모델 켜고 끄기(`Update`) · `Close(module)`(정적 그대로)만. 받는 쪽은 `[Inject] ForkliftYards`. 아래 `static all`은 옛 설명
- **M56-8 (2026-12-16)**: `TryGetSpot(board)` — 서 있는 지게차가 없으면 세울 자리(`all[FreeCount]`, 돌아올 지게차가 서는 곳)에서 기다림(옛 첫 자리). 사는 곳 = 전화기 [트럭] 탭 셋째 줄(`UpgradePanel`), 값 = 카탈로그 `priceRate` 1.5
[Staff/ForkliftYard.cs](../Scripts/Staff/ForkliftYard.cs)
- **바뀜 — 오브젝트 (M53-4, 2026-12-15)**: 지게차 구역 모듈 삭제 → 오브젝트 상점 `지게차` 카드 1장 = **주차 자리 1 + 지게차 1대** (`Prefabs/Objects/ForkliftParking.prefab`, 루트 `PlacedObject` id `Forklift` + 이 컴포넌트, 자식 `Spot` 회전 180). 모든 주차 오브젝트를 static `all`로 묶음 — `Count` = 지게차 대수(= 열쇠 수), 목록 앞 `FreeCount`개에 주차 모델을 켬, 탈 때 · 세울 때 목록 자리를 맞바꿈(`SwapToLastShown`). 아래 옛 설명의 `spots` 4개 · 첫 구역만 봄은 없어짐.
- **역할**: 지게차 구역 (M28-5, `Module_ForkliftZone` 1칸 · `Content/ForkliftYard`). 주차 자리 `spots` 4개에 **알바가 안 탄 지게차**(= `SiteExpansion.Forklifts` − 지게차 알바 수)만큼 `forkliftModel`(Prop `Forklift`, M_Prop)을 켠다 (자리마다 처음 한 번 만들고 팝). **바뀜** (M36-2): `forkliftModel` = `Prefabs/Objects/ForkliftModel.prefab` — 새 `Forklift.fbx`가 본체 z≈15 · 포크 −z라 자식을 회전 (0,180,0) · z 14.85로 보정해 가운데에 둠. `CanBoard(ground)` (2026-12-05) = 근처 주차 지게차가 있는지만 봄(`TryBoard`와 같은 `Nearest`, 자리 맞바꾸기 없음 — StaffDragger가 매 프레임 표시용). **바뀜 — 열쇠** (2026-12-10, 사용자): 켜는 수 = `FreeCount`(`Forklifts` − `StaffWorker.CountRiding()` = 아무도 안 탄 지게차). `TryGetSpot(board)` = 탈 자리(켜진 것 중 마지막, 없으면 첫 자리에서 기다림) · 세울 자리(다음에 켜지는 자리). 첫 구역만 봄(`shortcut`).
- **그림자** (M50-6, 2026-12-14): 서 있는 지게차는 그림자 끔(굽기 제외) + 블롭 지름 `ShadowSize` 2.4m(탄 알바 `StaffWorker.ApplyRide`와 같은 값).
- `BoardRects()` (2026-12-14): 서 있는 지게차마다 놓으면 타는 바닥 사각형(판정 원 안) — `StaffDragger` 표시용.
- **탈 지게차 · 치우기 (2026-12-10, 사용자)**: `ClaimForBoard(ground)` = 가장 가까이 서 있는 지게차 자리를 켜진 것 중 마지막과 맞바꿔 돌려줌(탄 뒤 Update가 끔). 같은 지게차로 가던 두 알바 중 늦은 쪽은 남은 가장 가까운 자리로 순간 이동해 탐. 보관함으로 치울 때 `Close(module)` → `closing` — `Open`(치우는 중이 아닌 구역이 있음 = 열쇠를 줄 수 있음) · `Closing`(ModulePanel이 [적용]을 막음).

#### ForkliftWaitBubble

[Staff/ForkliftWaitBubble.cs](../Scripts/Staff/ForkliftWaitBubble.cs)
- **R9-5**: LateUpdate → `Ticker`(ILateUpdate), 방향 = `Billboards.Facing`.

- **역할**: 지게차 대기 말풍선 (2026-12-10, 사용자 — GDD 5.1 `지게차 열쇠`). 열쇠를 받았는데 구역에 서 있는 지게차가 없어 구역 앞에서 기다리는 알바 머리 위 `·` → `··` → `···` 반복 (`DotSeconds` 0.4초 `임시`, 옛 `지게차 대기` 글자).
- **연결**: `StaffWorker`가 처음 기다릴 때 만든다(`UpdateWaitBubble` · `waitingAtYard`). 스캔 말풍선(`ScanIndicator`)과 같은 월드 캔버스 · 스프라이트 · 글꼴 · 높이(`LogisticsConfig`).
- **주의**: 길을 못 찾아 멈춘 경우에도 그 자리에서 뜬다 (알려진 한계).

#### ForkliftLift

[Staff/ForkliftLift.cs](../Scripts/Staff/ForkliftLift.cs)

- **역할**: 지게차 포크 올리기 (M36-2). `StaffWorker` 프리팹 `Forklift`에 붙는다. 위 `CarryStack`에 짐이 있으면 `raised`(포크 `Forkliift_Fork` · `Plastic_Pallet` · `ForkliftAnchor`)를 `height` 0.28m(fbx 클립 포크 높이)만큼 `duration` 0.3초에 올리고, 비면 내린다. 꺼지면(지게차 직무 아님) 내린 채로.
- **주의**: 알바 프리팹의 지게차 모델 `Forklift/Forklift`는 회전 (0,180,0) · z 14.85, 팔레트 · `ForkliftAnchor` z 0.8 (운전석에 알바가 앉게, M36-2).
- **연결**: `SiteExpansion.BuyForklift`(구역을 놓아야, `구역` 탭 '지게차' 줄), `StaffService.IsRoleOpen(Forklift)` = 1대 이상 · `HasFreeForklift`(고용 · 끌어서 배치 막기, `HireBlock.NoForklift`).

#### RestArea

- **M56-9 (2026-12-16)**: `TakeSnack(sofa)` = 고른 소파 자리에서 `vendingRange`(6m) 안 가장 가까운 재고 있는 자판기만(StaffWorker가 자리 위치를 넘김). 테이블(`Prefabs/Objects/RestTable.prefab`, 카탈로그 `Table`) = 자리 2개 `RestSeat`(소파와 같음, 모델은 `Decor_SofaTable` 메시 0.9배 임시). 강화 비용 `EconomyConfig.restStageCosts` 300 · 750 · 1,500(4단계)

[Staff/RestArea.cs](../Scripts/Staff/RestArea.cs)
- **M53-6 (GDD 11.0)**: 쓰레기 = **소파마다** — `DropTrash(sofa, point)` = 다 쉰 알바가 앉았던 소파 자리 앞(`trashForward` 0.9m, 옆으로 조금씩)에 1개, 소파 자식 · `RestSeat` 목록, 최대 `trashPerSofa` 5. `RecoverRate(sofa)` = 기본 × 소파 단계 배율 × `TrashMultiplier`(1개당 −`trashPenalty` 0.1, 최저 `trashFloor` 0.5), 앉기 전엔 기본. 막지 않음(`Usable` 삭제). `Current`(부지 하나) · `DebugFillTrash(n)` = 모든 소파. **삭제**: M49 휴게실 쓰레기 최대 · `TrashLevel` · `LevelIcon` · 정원 · `InsideCount` · 바닥 무작위 자리 · 쓰레기통 단계 최대. 아래 M49 설명은 옛 기록.

- **바뀜 (M53-3, 2026-12-15 — 아래 방 · 정원 설명보다 우선)**: 휴게실 모듈 삭제. 씬 `SiteGrid`에 **하나만** 붙고, 부지 어디든 놓인 `RestSeat.All`을 쓴다. `Join` = 가장 가까운 빈 소파 자리(서서 쉬기 · 정원 삭제, 못 잡으면 false → `StaffWorker.WaitAngry` 소파 앞 대기 · 도망), `TakeSnack(from)` = 가장 가까운 재고 간식, `QueuePosition` = 가까운 소파 자리 앞, `AnyOpen` = 소파가 있음, `Usable` 늘 true. 쓰레기(`DropTrash`)는 M53-6 전까지 안 생김

- **M50-9**: `TrashCapacity` = 이 모듈(`scope`) 쓰레기통 중 가장 높은 단계 값(12 · 20 · 30), 없으면 `noBinTrashCapacity` 12 (옛 인스펙터 `trashCapacity` 50 삭제), 프레임마다 한 번 셈. `TrashYellowAt` = 60%. 넘친 채면 `Usable` false — 치울 때까지 못 씀.
- **역할**: 휴게실 (M27-1, 2026-11-29). `Module_Rest` 안 `Content/RestArea`. **M31-2 3단계 (2026-11-30)**: 자리 · 쓰레기통은 따로 놓는 오브젝트 — 같은 모듈(`SiteModule`) 안의 `RestSeat` · `TrashBinZone`을 그때그때 모은다(옛 직렬화 `seats` · `queuePoint` · `bin` 삭제).
- **바뀜 (2026-12-11 사용자, 휴게실 벽)**: `QueuePosition` 줄 = 자판기 자리에서 방 가운데(`scope`) 쪽, `wanderRadius` 4 → 3. 문 막힌 방은 불러오기 때 `SiteGrid.FixRoomDoors`가 돌리고, 벽 밖 휴게 자리는 `GameSave.KeepRestSeatInRoom`이 프리팹 기본 자리로.

- **동작**: 정적 `AnyOpen`(켜진 휴게실이 있어야 스트레스가 오름) · `Nearest(위치)`(쓸 수 있는 = 쓰레기통이 하나라도 가득이 아닌 것 중 가장 가까운). `TakeSeat(알바)` = 빈 자리(Transform) 중 회복이 빠른 곳(자판기 먼저), 없으면 null. `ReleaseSeat`. static `RecoverRate(자리)` = 자리의 `RestSeat` 회복량(치워졌으면 0). `AddTrash()` = 가득 차지 않은 첫 쓰레기통에 1개. `QueuePosition(번호, 위치)` = 그 위치에서 **가장 가까운 자리 앞**(물건 반대쪽 1.2m)에서 0.7m씩 비켜 섬.
- **바뀜 (2026-12-10, 쓰레기 개편)**: 쓰레기통 대신 **바닥 쓰레기**(`RestTrash` 목록) — `DropTrash(위치)`(`trashModel` = `Prop/Trash.fbx` × `trashScale` 5 — 2026-12-10 사용자 2배), `TrashCount` · `TrashCapacity`(30) · `Usable` = 바닥 쓰레기 < 30. `TakeSeat(알바, vending)` = 자판기 자리만 / 소파 자리만. `VendSeconds`(1.5) · `WanderPoint()`(휴게실 가운데 ± `wanderRadius` 4m). `QueuePosition`은 자판기 자리 기준. `AddTrash` 삭제. 사라지면 바닥 쓰레기도 지움.
- **바뀜 (M44-3 · 4 · 5, 2026-12-10 규칙 1210)**: 쓰레기 = **의자 자리별**(`Dictionary<자리, RestTrash>`) — `DropTrash(자리)`, 쓰레기 있는 자리는 `TakeSeat`가 건너뜀, `TrashCapacity` = 의자(`!Vending`) 자리 수(30 · `trashCapacity` 삭제), `Usable` = 쓰레기 < 자리 수. `TakeSeat(알바)` = 의자 자리만(옛 `vending` 인자 삭제). 새 `TakeSnack(out 회복)` = 재고 있는 간식(`RestSeat.Vending`) 중 무작위 1개 `TakeOne` → 서는 자리, 다 비면 null. `Nearest` = 빈 의자 자리 있는 곳 먼저, 없으면 가장 가까운 곳(앞에서 기다림). static `AnyFreeSeat`. `WanderPoint` · `wanderRadius` 삭제.
- **바뀜 (M49, 2026-12-11)**: 쓰레기 = `List<RestTrash>`, 의자를 막지 않음. `DropTrash()`(인자 없음) = `trashChance`(인스펙터 0~100%, 100 `임시`) 확률로 모듈 바닥 네모(`SiteModule` 크기 − 가장자리 1.5m) 안 무작위 자리. `TrashCapacity` = const 50, `TrashYellowAt` 30, `Level`(Green · Yellow · Red), `Usable` = 50 미만 — 못 쓰면 `HasFreeSeat` · `TakeSeat`가 막음. static `LevelIcon(level)` = `Resources/Breakroom/GreenCheck · YellowCausion · RedCausion`(Multiple이라 `LoadAll` 첫 조각), static `Open`(토스트용). `OnEnable`에서 `RestTrashToast.Ensure`. **바뀜 (2026-12-11 사용자)**: 방 벽이 있는 모듈(`SiteWalls.IsRoom`)이면 무작위 범위를 가운데 ±`RoomInner` 3.4m(벽 안쪽 면 3.95 − 쓰레기 반 크기)로 줄여 벽 안쪽에만.
- **바뀜 (2026-12-11 사용자, 정원)**: 의자 수 대신 **정원** `capacity`(인스펙터 10 `임시`) — `members`(HashSet) · `HasRoom` · static `AnyRoom`(옛 `HasFreeSeat` · `AnyFreeSeat`). `TakeSeat` → `Join(알바, out seat, out spot)`: 빈 의자면 seat, 없으면 seat = null · spot = 방 안 바닥 무작위(`RandomFloorPoint` → `StaffNav.TrySnap`), 정원 · 쓰레기 가득이면 false. `ReleaseSeat`가 정원에서도 뺌. `TrashCapacity`(const) → 인스펙터 `trashCapacity` 50 + 프로퍼티, `TrashYellowAt` = 최대의 60%(올림). `RecoverRate(간식 속도, 소파에 앉음)` = (간식 속도 또는 `standRecoverPerSecond` 3) × 소파면 `sofaMultiplier` 1.2 (2026-12-11 사용자: 소파 20% 빠르게).

- **연결**: `StaffWorker.GoRest`(자리를 Transform `restSeat`로 기억), `RestSeat`, `TrashBinZone`. 오브젝트 프리팹 `Assets/Prefabs/Objects/RestSofa`(자리 2 · 초당 3) · `RestVending`(자리 1 · 초당 6) · `RestSnackBasket`(M44-4, 자판기 복사 · 모델 = `Prop_old/Brown_Open_Box` ×1.667 임시 · id `SnackBasket` ₩100) · `RestTrashBin`(존이 앞 −z) — `Module_Rest`에 하나씩 깔림. **바뀜 (2026-12-10 사용자)**: 간식 바구니 = 테이블(`Table`, `Prop/Sofa_Table`) + 위에 바구니(높이 0.7), 카탈로그 크기 1 × 1 → 3 × 2, 휴게실 가운데(0, 0). 쓰레기는 자리 점(소파 뒤)을 소파 기준 앞뒤로 뒤집은 곳(카메라 쪽)에 — 소파에 가려졌음 (`DropTrash`). **바뀜 (2026-12-13 사용자)**: 벽에 붙이기 — 세 프리팹 모델 뒷면 = 몸체 −z 끝(소파 3 × 1 → −0.5, 간식 3 × 2 → −1, 자판기 → −0.5), 자리 점은 모델 **앞(+z)**으로 옮김(옛: 모델 뒤에 있어 `Module_Rest` 기본 자리가 벽 속 z 4.6이었음). 자판기 모델 = `Prop_3/Vendingmachine` + 새 재질 `M_Prop3`(팔레트 `Prop_3/background_pallet`, `M_Prop2` 사본 — Prop_3은 가져오기 규칙 밖이라 프리팹에서 직접 지정), 카탈로그 1 × 1 → 2 × 1. `Module_Rest` 기본: 소파 (−1.5, 3.5) · 자판기 (2, 3.5), 둘 다 180° → 뒷면이 북쪽 벽. `Module_Office`의 `Decor_Vending` 삭제.

#### RestSeat
- **M53-6**: 소파 앞 쓰레기 목록 — `TrashCount`, `AddTrash` · `RemoveTrash`(RestTrash가 주울 때). 쓰레기는 이 오브젝트 자식이라 옮기면 같이, 보관함으로 치우면 같이 사라짐.

- **M53-3**: 정적 `All`(켜진 소파 · 간식 전부, OnEnable/OnDisable) — `RestArea`가 방 대신 이것을 모은다

[Staff/RestSeat.cs](../Scripts/Staff/RestSeat.cs)

- **M46-8**: `Stage`(1 ~ 3) · `BonusAt(stage)` — `RecoverPerSecond` = 기본 × (1 + `EconomyConfig.restStageBonus` × (단계 − 1)). 단계는 `PlacedObject.Stage`로 보관함 · 세이브에 남음
- **M50-8**: ~~`recoverPerSecond` · `RecoverPerSecond`~~ → 간식 `SnackRelief` = `snackRelief`(10) × (1 + 보너스) = 먹으면 바로 −10 · 12 · 14, 소파 `SofaMultiplier` = 1 + 보너스 = 1.0 · 1.2 · 1.4. `RestArea.RecoverRate(소파 배율)` = `standRecoverPerSecond`(3) × 배율(서서 쉬면 1), 옛 `sofaMultiplier` 1.2 삭제. `StaffWorker`: `TakeSnack(out snackRelief)` → 간식을 꺼낸 순간(`vended`) 바로 빼고, 잡은 자리의 소파(`restSofa`)로 배율
- **역할**: 휴게실 의자 · 자판기 오브젝트의 앉는 자리들(`points`, forward = 앉아서 보는 방향) + 초당 회복(`recoverPerSecond`) (M31-2 3단계, 2026-11-30). 같은 모듈의 `RestArea`가 모아 쓴다. `vending`(2026-12-10) = 자판기(`RestVending` 프리팹에서 켬) — 알바가 먼저 와서 뽑는 곳.
- **바뀜 (2026-12-12 사용자)**: 간식 바구니는 꾸미기 — `RestSnackBasket` 프리팹에서 `RestSeat` · `Seat_Snack` 뺌, `ObjectCatalog` `SnackBasket` kind = Decor · zones = All (id는 세이브 키라 그대로). 간식 = 자판기만.
- **바뀜 (M44-4)**: `vending` = 간식(자판기 · ~~간식 바구니~~) — 재고 `stockMax` 10 `임시`(`Stock` · `TakeOne`), 머리 위 TMP `n/10`(0이면 빨강). 플레이어(`CashCollector.All[0]`)가 첫 자리 점 1.6m `임시` 안이면 무료로 가득 + 펀치. 재고는 저장 안 함(불러오면 가득).

#### RestTrash

- **바뀜 (2026-12-21)**: 손에 든 쓰레기 · 모델별 풀 · `Carried` · `Spawn` · `ClearCarried`는 씬 서비스 `Staff/RestTrashCarry` — 옛 정적. `RestArea`(남기기) · `Interactor` · `TrashBinZone` · `TutorialGuide`가 쓴다. 새 쓰레기는 `AddComponent` 뒤 서비스가 직접 주입(R3-1 때 빠져 주울 때 null 에러가 날 뻔함)

[Staff/RestTrash.cs](../Scripts/Staff/RestTrash.cs) (2026-12-10)
- **M53-6**: `Spawn(parent, …)` = 소파 자식, 크기는 부모 크기를 빼고 맞춤. `Owner`(RestSeat) — 주우면 그 소파 목록에서 빠짐 (옛 `RestArea.Remove`).

- **역할**: 휴게실 쓰레기 1개 (GDD 19b). ~~휴게실 안 무작위 자리~~ → **바뀜 (M44-5)**: 간식을 먹고 다 쉰 알바가 `RestArea.DropTrash(앉았던 자리)`로 남긴다. → **바뀜 (M49)**: 확률로 휴게실 바닥 무작위 자리 (`RestArea.DropTrash()`).
- **동작**: 매 프레임 플레이어(`CashCollector.All[0]`)가 1.2m `임시` 안이면 주움 → `RestArea.Remove` · static `Carried` +1 · 손으로 날아가 사라짐. 플레이어 머리 위 TMP 라벨 "쓰레기 N"(`Billboard`, 처음 주울 때 만듦, 0이면 숨김). `ClearCarried()` = 쓰레기통이 부름. **M44-5**: `MaxCarried` 10 `임시`까지, 플레이어가 상자를 들고 있으면 안 주움. 쓰레기를 들고 있으면 `Interactor.CanPickOrigin`이 상자 집기를 막음(플레이어만).
- **바뀜 (2026-12-11 사용자)**: 주운 쓰레기는 사라지지 않고 **택배처럼 손에 쌓임** — 플레이어 `CarryStack.Anchor` 자식으로 날아가 위로 쌓임(한 칸 = 모델 렌더러 높이, Y 무작위 ±25°, static `Held` 목록). `ClearCarried(target)` = 위에서부터 0.04초 간격으로 쓰레기통 모델로 날아가 작아지며 사라짐(`TrashBinZone`이 부름). 머리 위 `쓰레기 N` 글자(`BuildLabel`) 삭제.
- **바뀜 (2026-12-11 사용자, 배치 이동)**: `Spawn`이 쓰레기를 `RestArea` 자식으로 만든다(전엔 씬 루트) — 휴게실 모듈 배치를 옮기거나 돌리면(`SiteGrid.ApplyArrangement`) 바닥 쓰레기도 같이 가고 팝 연출 때 같이 커진다. 주우면 손(운반 스택)으로, 버리면 루트로 옮겨짐은 그대로.
- **바뀜 (2026-12-12, 최적화 3차 C7)**: 쓰레기통에 버린 쓰레기는 지우지 않고 꺼서 모델별 정적 풀(`Pool`, `Release`)에 둔다 — `Spawn`이 먼저 풀에서 꺼내 다시 씀(전엔 매번 Instantiate · Destroy).
- **주의**: `Carried`는 플레이어 한 명 기준 · 저장 안 함. 콜라이더 · 그림자 없음.



#### TrashBinZone

[Staff/TrashBinZone.cs](../Scripts/Staff/TrashBinZone.cs)
- **M53-6**: 강화 단계(`Stage` · `capacities` · `CapacityAt` · `MaxStage`, M50-9) 삭제 — 통은 용량 무제한, 놓는 것은 선택. `FacilityPanel` 쓰레기통 카드 · `GameSave` · `PlacedObject.Stage` · `ObjectPlacer` 단계 복원도 뺌.

- **M50-9**: `Stage`(1 ~ 3, 사무실 PC [설비]) · `CapacityAt(단계)` = `capacities` 12 · 20 · 30 `임시` · `MaxStage`. 단계는 `PlacedObject.Stage`(자식 쓰레기통도 봄)로 보관함 · 세이브에 남고 `GameSave` · `ObjectPlacer.Edit`가 되돌림.
- **역할**: 휴게실 쓰레기통 둘레 존 (M27-3). 쉬고 나온 알바가 `TryAdd`로 1개씩, `capacity` 6 `임시`가 차면 `Full` → 그 휴게실 못 씀. 플레이어가 존에 멈추면(`Tick`, 알바는 무시) 한 번에 비우고 모델 펀치. 수량 `countLabel`(`3/6`, 가득이면 빨강).
- **바뀜 (2026-12-10)**: `GaugeZone`으로 — 용량 없음, 플레이어가 주운 쓰레기(`RestTrash.Carried`)가 있을 때만 머리 위 게이지(`HeadGaugeBar`)가 차고(`Advance` = 1개당 `secondsPerTrash` 0.3초), 다 차면 `ClearCarried` · 모델 펀치. 글자 = 같은 모듈 `RestArea`의 바닥 쓰레기 `N/30`(못 쓰면 빨강) → M44-5: `쓰레기 N/의자 자리 수`(의자를 놓고 빼면 다시 씀). `capacity` · `TryAdd` · `Full` 삭제. 존은 쓰레기통 앞(−1.4, 2×2)이 아니라 **쓰레기통 둘레**(0,0 · 3×3, `RestTrashBin` 프리팹). **바뀜 (2026-12-11)**: 3.2 → 3 — 3.2면 옆 칸으로 0.1m 나가 `ObjectPlacer.CanPlaceAt`의 작업 자리 판정(몸체는 0.05 줄여 봄)에 걸려 옆에 오브젝트가 있으면 배치가 막혔음.
- **바뀜 (M49-4, 2026-12-11)**: 글자 `쓰레기 N/50` + 글자 왼쪽에 상태 아이콘 — 처음 바뀔 때 `countLabel` 자식 `TrashLevelIcon`(SpriteRenderer, 크기 = 글자 크기 × 0.15 `임시`)을 만들어 빌보드와 같이 돈다. **바뀜 (2026-12-11 사용자)**: 아이콘 부모 = 같은 모듈 방 이름 글자 `Walls/RoomLabel`(OfficeWalls가 만듦, '휴게실') 왼쪽, 크기 = 그 글자 크기 × 0.15. 방 이름 글자가 없으면 `countLabel` 옆. → 방 이름이 매달린 안내판(`RoomSign`)이면 그 `StatusAnchor`(판 오른쪽 바깥)에 0.9m(`SignIconSize` `임시`, 캔버스 배율 0.01로 나눔). → **바뀜 (2026-12-11 사용자)**: 아이콘 코드 삭제 — 문 옆 입간판(`RestStatusStand`)이 띄움. 쓰레기통엔 글자만. → **삭제 (2026-12-11 사용자)**: `쓰레기 n/50` 글자 · `countLabel` · `Update` 삭제, `RestTrashBin` 프리팹 `CountLabel` 오브젝트도 지움.



#### StressGauge

- **R9-5**: LateUpdate → `Ticker`(ILateUpdate), 방향 = `Billboards.Facing`(같으면 안 씀).

- **M50-10**: `StaffWorker.RunawayRemaining`이 0 이상이면 막대 위 빨간 `화남 n초`(TMP `Angry`, 처음 필요할 때 만듦, 초가 바뀔 때만 글자 갱신). 막대가 숨어도 보임. 옛 불만 `!`(M44-6)는 M50-7에서 삭제.

[Staff/StressGauge.cs](../Scripts/Staff/StressGauge.cs)

- **역할**: 알바 머리 위(2.3m) 스트레스 게이지 (M27-2). `StaffWorker.Awake`가 `Attach` — 스프라이트 2장(검은 바탕 · 채움, 흰 텍스처로 만듦), 카메라 방향을 본다. 휴게실이 있고 스트레스 > 0일 때만 보임, 색 초록 → 노랑 → 빨강 (도망 깜빡임은 M44-3에서 삭제). ~~**M44-6**: 불만 단계(`Discontent`)만큼 막대 위 `!`(노랑 · 주황 · 빨강 TMP, 처음 필요할 때 만듦) — 막대가 숨어도 보임.~~ M50-7 삭제. **바뀜** (2026-12-05, 최적화 2차 4.6): `LateUpdate`는 보임이 바뀔 때만 바탕 · 채움을 켜고 끄고(자식 열거 없음), 색이 다를 때만 넣는다.



#### StaffWorker

[Staff/Worker/StaffWorker.cs](../Scripts/Staff/Worker/StaffWorker.cs)

- **R6-1 나눔 (2026-12-21)**: `Staff/Worker/` 폴더. `StaffWorker` = 주입 · 생명주기 · 바깥 API · `Update`(판단 예산 → `state.Tick`) · `Think`(할 일 고르기) · 공용 전환(`Hold` · `Abort` · `ReleaseAll` · `Arrived`). 상태 = `StaffState`(공유 싱글턴, `Phase` · `Tick` · `Released`): `ThinkState`(Idle · Waiting · Parked) · `WorkTripState`(`Go` · `TryScan` · `TryRepair` · `StillValid`) · `WorkState` · `ParkTripState` · `LeaveTripState` · `YardTripState`(지게차 타기 · 세우기 · 대기 말풍선) · `RestTripState` · `RestQueueState`(`WaitAngry`) · `QueueWaitingState` · `RestState`. 부품 = `StaffDuty`(파트별 직무 · 열쇠 · 시급 · 일급 · 밀린 일급, `worker.Duty`) · `StaffStress`(`worker.Stress` — `Value` · `Max` · `Full` · `RunawayRemaining`) · `StaffMover`(A* 이동, 정적 `PathRequests` · `NoPathCount`) · `StaffJob`(대상 · 서는 위치 · 일 종류) + `StaffReservation`(트럭 · 선반 빈자리 · 수요 예약) · `StaffTargeting`(직무별 존 목록 · `Find` · `ChooseStand` · `IsRoleZone`) · `StaffWaitSpot`(대기 위치) · `StaffRestVisit`(휴게 자리) · `StaffThinkBudget`(판단 예산 · `ThinkScale` · `TakeMaxThinksPerFrame` — R9-4부터 정적 클래스가 아니라 Game 스코프 하나, 알바는 `[Inject] thinkBudget`, 디버그는 `DebugServices.Get`). 아래 옛 설명의 메서드 이름은 이 클래스들로 옮겨짐

- **2026-12-11 직무 정리**: `IsRoleZone` · `CouldBeRoleZone` — 하차 = 트럭 옆 · 하차 팔레트(분류 테이블이 없으면 하차 칸 → 선반까지, 그때 `PickBudget`), 운반(`Sort`) = 분류대(`Sorted`) → 선반만, 상차(`Pick`) = `ShelfZone` → 트럭 바로(예약 없음, `ShelfZone.TryGive`가 주문 수요만큼). 옛 운반의 하차 칸 → 선반(M45-3) · 선반 → 중간 공간(M24-3), 상차의 중간 공간 → 트럭 삭제. `StaffDragger`: 선반에 끌어 놓으면 상차.
- **지게차 열쇠 — 바뀜 (M50-1, 2026-12-14)**: 지게차 직무 없음. `keyParts`(파트 비트, 세이브 `keyParts`) · `CanHoldKey`(보관 Sort · 상차 Pick만) · `HasKeyForPart` · `SetKeyForPart` · `HasKey`(지금 직무 + 지금 파트) · `KeyChanged`(다시 판단). `SetRoleForPart`가 하차 · 분류 · 대기로 바뀌면 그 파트 열쇠를 지움. 일 범위는 직무 그대로(옛 Forklift 존 규칙 · 하차 트럭 `LargeRoom` 예약 삭제), 아래 `NeedsYard` · 대기 말풍선이 `Role == Forklift` 대신 `HasKey`. `KeyReturnRole` 삭제. 불러오기: 옛 지게차 직무 → 대기 명단(`RestoreState`). 옛 설명 — (2026-12-10, 사용자 — GDD 18장 98): 지게차 직무 = 그 파트 열쇠, 타고 있는지는 `riding`으로 따로(`Riding` · `CountRiding`). `ApplyRide`가 모습 · 적재량(탔을 때만 × 4) · 상자 자리 · 그림자를 맞춤. `Think` 맨 앞 `NeedsYard`(빈손일 때): 열쇠 있는데 안 탐 → `GoYard`로 구역까지 걸어가 탐(서 있는 지게차가 없으면 `Hold`로 기다림), 탔는데 열쇠 없음 · 쉬러(`WantsRest`) · 퇴근 · 해고 → 배달을 먼저 끝낸 뒤 구역에 세우고 내림. `KeyReturnRole` = 열쇠를 받기 전 직무(HUD에서 거두면 여기로, 저장 안 함 — 모르면 대기실). 옛 '그 자리에 세워 두고 쉬기'(`ParkForklift` · `GoBackToForklift`) 삭제, 꺼지면(`OnDisable`) `riding = false`.
- **파트별 직무 (M37, 2026-12-03)**: `partRoles[3]`(오전 · 오후 · 새벽, null = 그 파트 퇴근). `GetRoleForPart(part)`(파트 0 = 첫 직무) · `SetRoleForPart`(StaffService만) · `InReserve`(셋 다 null) · `Shifts`(칸에서 계산한 비트, 읽기만) · `WorksPart`. `Setup(role)`은 세 칸 모두 그 직무(Idle이면 비움). 지금 직무 `Role`은 `StaffService.ApplyPart`가 파트마다 `Assign`으로 바꾼다. 세이브 `SavePart()`(1 ~ 3, 0 = 대기) · `RestoreState(part, role, key, workedToday, …)` — 1명 1파트라 직무 + 파트 두 칸만 (2026-12-15).
- **2026-12-02 퇴근 멈춤**: 퇴근 · 해고(`OffDuty` · `Fired`)인데 든 화물을 받을 곳이 `StrandedGiveUp`(5초 `임시`) 넘게 없으면(`Stranded`) 화물을 `Release`하고 `Leave` — 옛: `Hold`로 그 자리에서 영영 대기. 출근 · 퇴근이 바뀌면 타이머 초기화.
- **2026-12-02 갇힌 알바**: 퇴근 이동(`Moving` + `leaving`) 중 `pathFailed` · 내비 밖(`!OnNav`) · `LeaveGiveUp`(30초 `임시`, `Leave`에서 `leaveStartedAt`) 넘으면 도착한 것으로 치고 그 자리에서 사라짐 — 옛: 길 없음 → `Hold` → 다시 `Leave` 무한 반복.
- **M31-5 (2026-11-30)**: `Replan()` = 하던 일(예약 · 목표 존)을 풀고 바로 다시 판단(오브젝트 배치 [적용] 뒤). 쉬는 중 · 퇴근 중 · 끄는 중이면 안 함.
- **M31-8 (2026-11-30) 지게차**: 할 곳 = 보라 분류대(`StorageZone` Sorted, D 품목) · D 선반(`ShelfZone`, 상차 수요), 놓을 곳 = D 선반 · 상차 트럭(`TruckLoadZone`). 분류대 예약 = `PlanForShelves(..., large: true)`. 옛 D 트럭(`TruckPickupZone`) → 랙은 할 곳에서 뺌.

- **역할**: 알바 1명. 플레이어와 같은 `Interactor` · `CarryStack`을 쓰고, 이동은 부지 A* 격자(`StaffNav` · `NavCrowd`)로 한다 — 2026-11-26 NavMeshAgent 삭제 ([GDD 11](GDD.md#11-알바생)).

- **M50-12 해고 정산**: `StaffService.Fire(worker)` → bool, `CanFire` = 재화 ≥ 밀린 일급 — 내고 해고.
- **M50-11 밀린 일급**: `UnpaidWage` · `UnpaidDays`(세이브 `unpaid` · `unpaidDays`) · `RollUnpaidRunaway()` = 날 수 ≥ `StaffRules.UnpaidRunawayDays`(2)면 확정, 아니면 `UnpaidRunawayChance`(0.5 `임시`). 부르는 곳 = `StaffService.TickArrivals`(파트 시작 출근 줄) — 세이브 불러오기 · 대기 명단에서 놓기는 안 굴림. 도망 = `Quit`(밀린 일급 사라짐). 옛 `AddUnpaidStress` · `unpaidStressRatio` 삭제. `StressGauge` 주황 `₩ n일`.
- **M50-10 못 쉬면 도망**: ~~`restGaveUp` · `queueUntil` · `restWaitSeconds`(10초 뒤 가득 찬 채 일하러)~~ 삭제. `GoRest` = `RestArea.Nearest`(자리 있음 > 쓸 수 있음(정원만 참) > 쓰레기 가득) → 쓰레기 가득이면 `WaitAngry` = 앞 줄 자리(`QueueAt`)에서 `blockedSince`부터 `StaffRules.RestRunawaySeconds`(30 `임시`) 지나면 `Quit`(도망 = 명단에서 빠짐, 열쇠도 같이). 정원만 찼으면 시간 안 세고 기다림. 쓸 수 있게 되면(사장이 치움) 0 + 바로 쉼, 퇴근 · 출근(`SetOffDuty`) · 쉴 필요가 없어지면 0. `RestBlocked`: 쉬던 중 쓰레기 가득 → 덜 쉬었으면 일하러, 가득이면 `WaitAngry`. `RunawayRemaining`(−1 = 아님) → `StressGauge` 빨간 `화남 n초`.
- **M50-7 스트레스 규칙**: ~~`TickStress`~~ 삭제 → `AddStress` — `TickWork`에서 배달로 든 상자가 0이 되면(한 번 옮기기) `StaffRules.StressPerTrip`(3), 지게차를 타고 있으면 `StressPerForkliftTrip`(5), 분류는 `interactor.Worked`(스캔 자리 `NotifyWork`)를 `OnWorked`가 `scanning` 중에만 세어 `SortsPerStress`(3)개마다 `StressPerSort`(1) `임시`. 휴게실이 없으면 안 오름(옛 그대로). `SetOffDuty(false)`(출근) = 0. 옛 연속 퇴사 `JudgeQuit` · `QuitStreak` · `Discontent`(+ 세이브 `quitStreak` · `quitDay`) 삭제.
- **M27 (2026-11-29) 스트레스 · 휴게**: `Stress` · `StressMax`(스탯 단계 → `StaffRules.GetStressMax` 60 ~ 100, M46-9) · `NeedsRest`. ~~`interactor.Worked` → `AddStress`~~ → **바뀜 (M44-1, 2026-12-10)**: `TickStress` — `StaffRules.stressTickSeconds`(5초)마다 `stressPerTick`(2) `임시`, 해고 · 퇴근 · 대기실(`InReserve`) · 쉬는 중 · 휴게실 없음이면 멈춤. `Think`: 배달을 끝낸 뒤 가득이면 `GoRest` — 자리 잡으면 `goingToRest` → 도착 `Phase.Resting`(`TickRest`, 자리 회복 속도로 줄고 0이면 쓰레기통 +1 → `Abort`), 자리 없으면 `queueing`(줄 자리 → `Waiting`, 판단마다 다시 자리 잡기), 쓸 휴게실 없으면 그 자리에서 기다림. ~~`TickRunaway`(60초 도망)~~ 삭제 (M44-3). `ReleaseAll`이 자리를 푼다. ~~퇴근하면 0~~ → 퇴근해도 그대로 (M44-1).
- **2026-12-10 휴게 · 수리**: `GoRest`는 자판기 자리(`TakeSeat(this, vending: true)`)만 잡음. `TickRest`: 뽑기 `VendSeconds` → 자판기 회복 속도(`recoverRate`) 기억 · 자판기 자리 풀고 빈 소파로(도착하면 `seated`, 자리 방향) 또는 `Wander`(휴게실 안 무작위 점, 도착하면 1~2.5초 뒤 다음 점) → 0이면 `RestArea.DropTrash(휴게실 안 무작위 점, TrySnapWalkable)` → `Abort`. **지게차 세워 두기**: `GoRest`에서 지게차 직무면 `ParkForklift`(지게차 모델만 월드로 떼어 그 자리에 둠 · 상자 자리 머리 위 · riding 끔 · 그림자 1.1) → 맨몸으로 휴게 → 다 쉬면 `Think` 맨 앞에서 `GoBackToForklift`(`returningToForklift`로 걸어감) → 도착 · 길 실패면 `Reboard`(세운 자리로 Warp · 방향 · `SetRole`). `SetRole`이 먼저 다시 붙임. 꺼질 때(퇴근)는 붙일 수 없어(활성 바뀌는 중 `SetParent` 금지) `OnDisable`이 세운 지게차를 숨기기만 하고, 다시 켜진 뒤 `Update` 맨 앞에서 `SetRole`로 붙임. 삭제(해고)면 `OnDestroy`가 세운 지게차도 지움. 끌 때 지게차 알바는 `UseHandling` 안 켬. **바뀜 (M44-3 · 4 · 5, 규칙 1210)**: `GoRest` = `RestArea.Nearest` → `TakeSeat`(의자 자리) → 있으면 `TakeSnack`(간식 자리 · `snackRate`) → 간식 자리(없으면 바로 의자)로 `goingToRest`. 자리 없으면 `queueing` + `queueUntil`(`StaffRules.restWaitSeconds` 10 `임시`) → 지나면 `restGaveUp` · `ReleaseAll` · `Hold` → 가득 찬 채 일함, `Think`는 `restGaveUp`이면 `RestArea.AnyFreeSeat`일 때만 다시 `GoRest`. 지게차는 자리를 잡은 뒤에만 세워 둠. `TickRest`: 간식 `VendSeconds` → 의자로 → 도착해 앉으면 회복(간식 속도, 간식 없으면 의자 `RecoverRate`) → 0이면 간식 먹었을 때만 `DropTrash(restSeat)` → `Abort`. `Wander` · `TickRunaway` · `fullTime` · `RunawayProgress` 삭제. 수리: `Think`가 `TryScan` 앞에 `TryRepair`(고장 · 고치는 사람 없음 · `RepairTaken` 아님 · 가장 가까운 `DropZones`) → `repairing` 작업(집기 · 내려놓기 끔), 고쳐지거나 남이 고치면 `FinishWork`.
- **M27 (2026-11-29) 스트레스 · 휴게**: `Stress` · `StressMax`(스탯, 0이면 100) · `NeedsRest`. ~~`interactor.Worked` → `AddStress`~~ → **바뀜 (M44-1, 2026-12-10)**: `TickStress` — `StaffRules.stressTickSeconds`(5초)마다 `stressPerTick`(2) `임시`, 해고 · 퇴근 · 대기실(`InReserve`) · 쉬는 중 · 휴게실 없음이면 멈춤. `Think`: 배달을 끝낸 뒤 가득이면 `GoRest` — 자리 잡으면 `goingToRest` → 도착 `Phase.Resting`(`TickRest`, 자리 회복 속도로 줄고 0이면 쓰레기통 +1 → `Abort`), 자리 없으면 `queueing`(줄 자리 → `Waiting`, 판단마다 다시 자리 잡기), 쓸 휴게실 없으면 그 자리에서 기다림. ~~`TickRunaway`(60초 도망)~~ 삭제 (M44-3). `ReleaseAll`이 자리를 푼다. ~~퇴근하면 0~~ → 퇴근해도 그대로 (M44-1).
- **2026-12-10 휴게 · 수리**: `GoRest`는 자판기 자리(`TakeSeat(this, vending: true)`)만 잡음. `TickRest`: 뽑기 `VendSeconds` → 자판기 회복 속도(`recoverRate`) 기억 · 자판기 자리 풀고 빈 소파로(도착하면 `seated`, 자리 방향) 또는 `Wander`(휴게실 안 무작위 점, 도착하면 1~2.5초 뒤 다음 점) → 0이면 `RestArea.DropTrash(휴게실 안 무작위 점, TrySnapWalkable)` → `Abort`. **지게차 세워 두기**: `GoRest`에서 지게차 직무면 `ParkForklift`(지게차 모델만 월드로 떼어 그 자리에 둠 · 상자 자리 머리 위 · riding 끔 · 그림자 1.1) → 맨몸으로 휴게 → 다 쉬면 `Think` 맨 앞에서 `GoBackToForklift`(`returningToForklift`로 걸어감) → 도착 · 길 실패면 `Reboard`(세운 자리로 Warp · 방향 · `SetRole`). `SetRole`이 먼저 다시 붙임. 꺼질 때(퇴근)는 붙일 수 없어(활성 바뀌는 중 `SetParent` 금지) `OnDisable`이 세운 지게차를 숨기기만 하고, 다시 켜진 뒤 `Update` 맨 앞에서 `SetRole`로 붙임. 삭제(해고)면 `OnDestroy`가 세운 지게차도 지움. 끌 때 지게차 알바는 `UseHandling` 안 켬. **바뀜 (M44-3 · 4 · 5, 규칙 1210)**: `GoRest` = `RestArea.Nearest` → `TakeSeat`(의자 자리) → 있으면 `TakeSnack`(간식 자리 · `snackRate`) → 간식 자리(없으면 바로 의자)로 `goingToRest`. 자리 없으면 `queueing` + `queueUntil`(`StaffRules.restWaitSeconds` 10 `임시`) → 지나면 `restGaveUp` · `ReleaseAll` · `Hold` → 가득 찬 채 일함, `Think`는 `restGaveUp`이면 `RestArea.AnyFreeSeat`일 때만 다시 `GoRest`. 지게차는 자리를 잡은 뒤에만 세워 둠. `TickRest`: 간식 `VendSeconds` → 의자로 → 도착해 앉으면 회복(간식 속도, 간식 없으면 의자 `RecoverRate`) → 0이면 간식 먹었을 때만 `DropTrash(restSeat)` → `Abort`. `Wander` · `TickRunaway` · `fullTime` · `RunawayProgress` 삭제. **바뀜 (M49-3, 2026-12-11)**: `DropTrash()`(확률 · 바닥 무작위). `RestBlocked()` — 잡은 휴게실이 `!Usable`(쓰레기 50)이면 `restGaveUp` · `ReleaseAll` · `Hold`(기다림 없이 일하러), `goingToRest` 이동 · `Resting` · `GoRest`(고른 휴게실이 가득이면) 세 곳에서 확인. 수리: `Think`가 `TryScan` 앞에 `TryRepair`(고장 · 고치는 사람 없음 · `RepairTaken` 아님 · 가장 가까운 `DropZones`) → `repairing` 작업(집기 · 내려놓기 끔), 고쳐지거나 남이 고치면 `FinishWork`.

- **2026-12-11 사용자 (휴게실 정원)**: `GoRest`는 `RestArea.Join(this, out seat, out spot)` — 정원(10)이 차면 기다림(옛 빈 의자 없을 때). 빈 의자가 없으면 `restSeat` = null · `hasSeat` = false로 방 안 `restSpot`에 서서 쉰다. `TickRest`는 쉬는 상태에 들어선 순간부터(간식 뽑기 · 자리로 걷는 동안도) 회복(간식 속도, 없으면 의자 · 서기 속도) — 0이면 쓰레기 확률 후 `Abort`. `WantsRest` · 배달 뒤 쉬러 감 = `RestArea.AnyRoom`.

- **M25 (2026-11-29)**: 검수(`Inspect` 6) = `TryScan` 흐름으로 검수할 상자가 있는 `ShelfZone`(=`IScanStation`)에 가서 멈춰 섬 — 스캔 알바는 선반을 안 고르고 검수 알바는 선반만, 한 선반에 여럿 가능(`CountSameRoleAt` × 몰림 벌점). 운반은 오분류 상자가 있는 선반도 일감(`CountMisplaced`, 집는 수 ≤ 중간 공간 빈자리 + 오분류 수). `RoleZones` 7칸. **M45-3 (2026-12-10)**: 분류 테이블이 없으면(`SharedStorage.HasSortTable` false) 운반 알바 일감에 하차 칸 → 선반이 들어가고, 하차 알바는 하차 칸에서 집지 않음(트럭 → 하차 칸만). **삭제** (M45-2, 2026-12-10): 검수 직무 · 오분류 옮기기 — `StaffRole` 6은 비워 두고 옛 세이브의 6은 운반으로 읽음(`GameSave.RoleOf`).

- **M24 (2026-11-28)**: 직무 = 하차(팔레트 → 작업대) · 스캔(`Scan` 5, `TryScan`) · 운반(`Sort`: 분류대 → 선반, 선반 → 중간 공간 — 트럭엔 안 실음, 집는 수 ≤ `LoadingRoom`) · 상차(`Pick`: 중간 공간 → 트럭, 예약 없음) · 지게차(D 그대로).

- **M23-1 (2026-11-28)**: 반품 알바 직무(`ReturnsFocus` · 재포장 테이블 예약 `gauge`) 삭제. 직무 = 하차 · 보관 · 상차 · 지게차 (`StaffRole` 값 3은 비워 둠). 아래 설명 중 반품 부분은 옛 내용.

- **지게차 직무** (M11-8): `SetRole(Forklift)` = `Interactor.Forklift` · 자식 `Forklift`(Prop `Forklift` + 포크 `Plastic_Pallet`, M_Prop, 꺼진 채) 켬 · 스택 바닥 `ForkliftAnchor`(팔레트 위) · `CharacterAnimator.UseRiding`. 작업 존 = `TruckPickupZone`(D 트럭) · D 랙 `ShelfZone`, 트럭 예약 수 = `LargeRoom`. 적재 4 고정 (`StaffRules.GetCarry`).

- **판단 분산 · 대기 위치 재시도** (2026-11-25, 알바 100명 프로파일): 판단 타이머는 고용 때 무작위로 시작하고 되감을 때 위상을 지킨다(긴 프레임 한 번에 전원이 같은 프레임에 판단하게 굳던 문제). `Park`가 대기 위치를 못 찾으면 1초(`ParkRetryDelay` `임시`) 동안 다시 찾지 않는다 — 일 찾기(`Find`)는 그대로 0.25초마다. 후보 목록 · 정렬은 정적으로 재사용.

- **알바 최적화** (2026-11-26, 브랜치 `proto-optimize`): ① 예약은 람다 대신 필드(`Reservation` 종류 · `reservedTruck` · `reservedItem` · `reservedCount` · 알바마다 `reservedPlan` Dictionary 재사용) — `StillValid`가 판단마다 풀고 다시 잡아 클로저 · Dictionary가 쌓이던 것. ② 경고 로그 2개(길 없음 · 존 밖)는 `EditorWarning`(`[Conditional("UNITY_EDITOR")]`) — 빌드에선 문자열 · 스택트레이스 없음. ③ `FinishWork` · `Abort`는 다음 판단을 0 ~ 간격 절반 뒤로 흩는다(`ScatterNextThink`, 같은 프레임에 끝난 알바끼리 위상이 묶이던 것). ④ 바닥 붙이기 `TrySnapWalkable`: A*면 격자 칸 하나(장애물을 알바 반경만큼 키워 구웠으므로 소품 검사 포함 — `SamplePosition` · `CheckCapsule` 없음), NavMesh면 `SamplePosition` + `ClearOfProps`(=`IsClear`)를 다른 알바 검사 **뒤에**. ⑤ 대기 위치로 가다 부분 경로로 못 닿았어도 존 근처(`NearAnyZone`)가 아니면 그 자리에서 `Parked`(예전엔 멈췄다 다시 골라 또 걸어감), 존 근처면 `Hold` + 1초 쉬기. ⑥ 측정용 `PathPending` · `Parking` · `TakeMaxThinksPerFrame()`(`PerformanceHUD`). ⑦ (2026-11-26 오후) 판단 예산 `TakeThinkBudget` — 한 프레임에 `StaffRules.maxThinksPerFrame`(15 `임시`)명까지만 판단, 넘으면 다음 프레임(Update 순서가 앞인 알바 우선 — `shortcut`). ⑧ 할 일 없음(대기 중 · 들고 있는데 배달할 곳 없음)이면 다음 판단을 `idleThinkMultiplier`(4 `임시`) × 간격 × 0.75~1.25 뒤로(`IdleBackoff`). ⑨ (2026-11-27) 직무별 존 목록 `RoleZones`(StaffRole 순서) · 배달용 `DropZones`(슬롯 있는 CargoZone) — `InteractionZone.ListVersion`(존 켜기 · 끄기마다 +1)이 바뀔 때만 다시 나눔(`RefreshZoneLists`). 나누기는 종류만 보는 `CouldBeRoleZone`(IsRoleZone을 바꾸면 같이), 지금 상태 조건(반품 focus · 랙 품목)은 `Find`에서 IsRoleZone이 그대로 본다.
- **판단 차례 큐** (2026-12-14): 한 프레임 판단 수가 `maxThinksPerFrame`(15)를 넘으면 `ThinkQueue`에 서고, 다음 프레임 예산은 먼저 선 알바부터 받는다(`TakeThinkBudget`). 옛 방식은 Update 순서가 앞인 알바가 늘 먼저 써서 TycoonTest 100명 · 20FPS 아래에서 뒤쪽 상차 알바가 영영 판단을 못 했다. 상한 안이면 예전과 같다.

- **동작**: 상태 `Phase` = `Idle / Moving / Working / Parked / Waiting`. 집는 곳은 직무로 정한다 (하차 `TruckPickupZone`, 보관(`Sort`) `StorageZone` 중 Pallet · Repacked, 상차(`Pick`) `ShelfZone`, 반품 = Returns · Trash `StorageZone` + 재포장 테이블). **반품 알바**(M13-12, `ReturnsWork`): 막히는 곳부터 — `TrashFull`이면 쓰레기 출력에서 줍기 → 재포장(`TryGauge`: 가장 가까운 `RepackTable.HasWork` 테이블 슬롯으로 가서 `gauge`로 두고, `HasWork`인 동안 서 있음) → 반품 팔레트에서 줍기 → 쓰레기 줍기 (`ReturnsFocus`로 `IsRoleZone`을 좁힘). 적재 = `StaffRules.returnsCarry` 12 (스탯 무관, `SetRole`에서). 내려놓는 곳은 들고 있는 화물을 받는 존(`CargoZone.CanReceiveAny`)이라서, 역할을 바꿔도 화물은 원래 목적지로 간다. 가장 가까운 빈 `WorkSlot`을 출발할 때 예약하고, 도착하면 `Interactor.Target`을 그 존으로 두고 `AllowDrop` · `AllowPick`을 작업에 맞춘다. 옮길 것이 `workIdleTimeout`(0.5초) 동안 없거나 가득 · 빈손이 되면 작업을 끝낸다. 예약은 3역할 공통 ([GDD 8.4](GDD.md#84-수요-계산)): 출발할 때 가져갈 만큼 `Reserve()`로 잡고, 출발할 때 잡은 예약은 **도착 뒤에도 유지**하고 집은 만큼만 줄인다(`ConsumeReservation`). 존은 내줄 때 남의 예약만 빼고 보도록 `Interactor.Reserved(존, 품목)`(=`OwnReservation`)을 더한다 (2026-11-26 — 도착 즉시 풀면 집기 전 0.5초 사이 다른 알바가 가져가 둘 다 헛걸음 · 상차 정지). 남은 것은 `ReleaseAll` → `ReleaseReservation()`. 해제는 `reserved` 종류별 switch (2026-11-26, 예전 `releaseReservation` 람다). 하차 = `InboundTruck.Reserve`, 분류 = `Warehouse.ReserveShelfSpace` + `SharedStorage.ReserveBoxes`(`PlanForShelves` 품목별, 상자를 잡은 더미는 `reservedStorage`), 피킹 = `OrderService.Reserve`.

- **연결**: `Setup(role, stats, costume)`(`StaffService.Spawn`이 부른다), `SetRole`은 `Setup` 안에서만 (직무 변경 삭제 2026-11-18, 적재 = `StaffRules.GetCarry(role, carry)` — 반품 12 · 지게차 = 힘 적재량 × `forkliftCarryMultiplier` 4 `임시`, 2026-12-09), `Fire()`(해고), `Role` · `Stats` · `State` · `Stack` · `Number`(고용 순 번호, `DisplayName` = `알바 N`) · `Fired`. 설정값은 `StaffRules`.

- **주의**:

  - 가는 중 대상이 사라지면 예약을 풀고, `thinkInterval`(0.25초)마다 다시 고른다. 가는 중 확인(`StillValid`)은 예약을 그대로 두고 확인한다(존이 자기 예약을 더함).

  - **알바 상호작용 개편** (2026-11-19): 작업 자리(`WorkSlot`)는 예약하지 않는다 — 존 안에서 멈추면 일한다(플레이어와 같음). 존 고르기 `Find` = 서는 위치 후보까지 거리 + 그 존을 맡은 같은 직무 수 × 벌점, 인원 상한 없음. 벌점 = 집을 때 `workCrowdPenalty`(24m `임시`, M50-7 2026-12-14) · 내려놓을 때 `crowdPenalty`(4m). 집을 때는 거기서 집어 나르는 중인 알바(`pickZone`)도 맡은 것으로 센다. 분류 알바(`NearestScanStation`)도 같은 벌점. 서는 위치 `ChooseStand` = 후보 중 덜 붐비는 곳 → 다 차면 `standSpacing`(0.5m)씩 넓혀 존 안 · 네비메시 위 빈 곳, 가장자리에서 `zoneEdgeMargin`(0.3m) 안. 재포장 테이블만 1명(`RepackTable.TryClaim`). 화물 예약(트럭 · 선반 빈자리 · 주문 수요)은 그대로.

  - 할 일이 없으면 `Park` — **기다리는 알바가 가장 적은 작업 구역**(`QuietestWaitZone`, 같으면 가까운 곳 — 그 직무 구역부터, M50-8 2026-12-14. 대기실 알바는 화면에 없어 해당 없음) 가장자리에서 바깥으로 `waitOffset`(0.6m) 비켜 선 곳(겹치면 변을 따라 `waitSpacing` 0.6m씩 옆으로)에서 `Parked`. 구역 3곳을 봐도 자리가 없으면 생성 지점 근처, 길이 없던 구역은 다음 고르기에서 뺀다. 대기 중엔 아무 존도 막지 않는다.

  - 도착 후 3초 + 대기 시간 동안 존이 잡히지 않으면 경고 로그 `작업 지점 … 밖에 있습니다`.

  - 외형 (GDD 11.1): 프리팹 `Model` 아래 `models` = [0] `uniformT`(물류 유니폼) · [1..] macaron · rabbit · macaron2 · **oceansunfish · takoyaki**(코스튬, 2026-11-26 M22 — Animator `Character`, fbx 아바타 `Create From This Model`, 재질 `M_Char_worker_oceansunfish`(조개 메시 `M`만 `M_Char_worker_oceansunfishM` = 텍스처 `oceansunfishM_P`) · `M_Char_worker_takoyaki`) · **minticecream**(2026-12-09, `CharacterArt.Model`로 추가 — 재질 `M_Char_worker_minticecream` = `worker_minticecream_P.psd`, 아바타 · Read/Write 켬) · **mushroom**(2026-12-10, [7] — 같은 방식, 재질 `M_Char_worker_mushroom` = 민트 재질 복사(APC/Toon) + `worker_mushroom_P.psd`, fbx 애니 Generic · 아바타 · Read/Write 켬) · **puppy**(2026-12-11, [8] — 같은 방식, 재질 `M_Char_worker_puppy` = 버섯 재질 복사(APC/Toon) + `worker_puppy_P.psd`. 꼬리 = `Character.controller` 2번째 레이어 `Tail`(가중치 1, Override, 마스크 `PuppyTail.mask` = `Bip001 Tail` 줄기만) 상태 `wag` = `Ani/puppy_tail.anim`(루프 켬, 0.47초) — 다른 모델엔 그 뼈가 없어 영향 없음. `.bip`은 Unity가 못 읽어 안 씀). 코스튬 fbx는 Read/Write를 켜야 `SkinnedCombine`이 메시를 합친다. `APC/Art/Apply Character Models`의 `Workers` 배열엔 3개뿐이라 그 메뉴로 다시 만들면 macaron2 · oceansunfish · takoyaki · minticecream · mushroom이 빠진다(프리팹은 손으로 관리). macaron2 = macaron 모델 복제 + 재질 `M_Char_worker_macaron2`(텍스처 `macaron2_P`, 2026-11-19) — 텍스처만 다른 코스튬은 이렇게 모델을 복제해 재질만 바꾸고 `models`에 넣는다. 마카롱 두 모델의 Animator = `Character_Macaron.overrideController`(`Character.controller`에서 `idle`만 `idle_macaron`, 루프 켬, 2026-11-19). SBS는 2026-11-18 플레이어 아바타 `player_SBS`로 옮겨 빠짐. `Setup`에서 `costume`이면 코스튬 중 무작위, 아니면 유니폼을 켠다 (`Costume`). 역할 색은 모델이 아니라 발밑 원판 `RoleRing`(`body`)에 칠한다. 퇴사 연출은 `Model`째 뛴다. **바뀜** (2026-12-05, 최적화 2차 D3 · 4.5): 원판은 `DecalBatch.AddRing(body)`로 모든 알바 것을 메시 하나로 그리고 `body` 렌더러는 끈다 — `SetColor`는 `Decal.Color`만 바꾼다(묶음이 없으면 옛 MaterialPropertyBlock). 퇴근 중(`leaving`)엔 판단(`Think`)을 건너뛰고 길만 따라간다.

  - 해고(`Fire`): 바로 `StaffService` 명단에서 빠진다. 배달하러 가는 중 · 내려놓는 중이면 끝내고, 아니면 일을 멈춘다. 손에 화물이 있으면 배달부터 하고, 빈손이 되면 `Leave()` — 생성 지점으로 걸어가 도착하면 `Destroy`.

  - 모듈 재배치(GDD 4.4): `SiteGrid.OnMoved` → `Repath()`. 가던(`Moving`) · 기다리던(`Parked`) · 일하던(`Working`) 작업 지점이 1m 넘게 옮겨갔으면 그 지점으로 다시 간다 (`Working`이면 `Moving`으로). 예약 · 대상 존은 모듈과 같이 옮겨지므로 그대로.

  - 알바비 · 근무 (M26 · 2026-12-01 개편): `PartShare`(이번 파트 비율, 고용 파트는 남은 시간 비율) · `DayShare`(오늘 근무 파트 수) · `partRoles`(`StaffRole?[3]`, 오전·오후·새벽 파트별 직무 또는 `null` 보관함). `GetRoleForPart(part)` / `SetRoleForPart(part, role)` / `ApplyRole(role)`. `SetOffDuty(true)` = 퇴근(생성 지점 복귀 후 비활성), `false` = 켜고 팝 연출 · 다시 판단. 보관함 대기 중(`null`)일 때도 비활성이지만 일급은 동일하게 정산(`CountPartWorked`). `Quit()` = 탈주 · 퇴사. **M44-6 퇴사 판정**: `QuitStreak`(최대치로 파트를 끝낸 연속 일) · `Discontent`(= min(3, 연속)) · `JudgeQuit(날)` = 최대치면 그날 처음일 때만 연속 +1 → 연속 ≥ `StaffRules.quitStreakDays`(4) 확정 또는 확률 연속 × `quitChancePerDay`(0.2), 최대치 아니면 0. 세이브 `StaffSave.quitStreak` · `quitDay`.

  - 후보 및 고용 (2026-12-01 개편): `Candidates`(`StaffCandidate` — 초기/추천 직무 없이 스탯 + `Costume` + `Hired` + `Free`). `TryHire(candidate, out block)` = 막히지 않으면 `StaffRole.Idle`(대기실 = 명부 보관함)로 생성, **화면에 없음**(`HideInReserve` = 퇴근 + 꺼짐, 2026-12-14 사용자) — 직무를 받으면 `ApplyPart` → `SetDuty`가 인사 담당실 생성 지점에서 켠다. `MoveToReserve`는 배달 뒤 걸어 나가 사라짐. 대기 명단은 일급도 없음(M50-3). **파트별 직무 (M37, 2026-12-03)**: `AssignRole(worker, part, role)` = 그 파트 칸만 바꿈(null = 그 파트 퇴근, 잠긴 직무 · 그 파트 빈 지게차 없음이면 false), `Assign(worker, role)` = 지금 파트 칸(끌어서 배치 · 튜토리얼, 사무실 전이면 세 파트, Idle = 보관함), `MoveToReserve` = 세 칸 비움. `ApplyPart(worker, part)` = 보관함 → Idle 출근(인사실 근처) · 그 파트 직무 → 그 직무로 출근(`StaffWorker.Assign`) · 없음 → 퇴근, 파트가 바뀌면 `ApplyDuty`가 모두에게. `SetShift`(디버그) = 그 파트 칸 켜기(지금 직무) · 끄기. `IsInReserve` · `CountReserve` · `CountReserveForPart`(그 파트 칸이 빈 수) · `CountRoleForPart` · `HasFreeForkliftForPart`. 고용(`Spawn`)은 지금 파트 칸에만 직무(Idle이면 보관함).

  - 프리팹에 충돌체가 없고 회피를 끈다 (`StaffWorkerPrefab`, 머리 위 `UnpaidIcon` 꺼진 채). 플레이어 · 알바와 겹쳐 지나간다.



#### StaffSeat

[Staff/StaffSeat.cs](../Scripts/Staff/StaffSeat.cs)

- **역할**: 알바 자리 (R3-3, 2026-12-18) — `role` 직무 자리를 파트마다 `count`개 준다. `Registry<StaffSeat>`에 들고 남.
- **붙은 곳**: 하차 칸 `InboundBay`(하차) · 상차 칸 `OutboundBay`(상차) · 선반 `Shelf`(보관)와 같은 오브젝트, `SortStation` 루트(분류). 프리팹: `Objects/UnloadDock` · `LoadDock_*`(Blue는 Brown 변형이라 물려받음) · `Shelf_*` · `SortStation`, `Modules/Module_Lot*` · `Module_ShelfArea_*`.
- **주의**: 자리를 주는 새 오브젝트는 이 컴포넌트만 붙이면 된다 (`StaffService` 고칠 필요 없음).

#### StaffService

- **바뀜 (R3-3, 2026-12-18)**: `SlotCount(role)` = 켜진 `StaffSeat` 중 그 직무의 `count` 합 (옛: 직무마다 하차 칸 · 분류 작업대 id · `Warehouse.Shelves` · 상차 칸을 따로 셈)

[Staff/StaffService.cs](../Scripts/Staff/StaffService.cs)

- **M54-1 (2026-12-15)**: 분류 알바 자리 = 놓인 분류 작업대 수(`PlacedObject.CountPlaced(SortStationId)`), 옛 `MaxSortSlots` 삭제. 작업대 1개 1명 = `StaffWorker.StaffPerSortStation`.
- **대기 명단 · 뽑기 한도 (M50-4)**: `ApplyPart`는 그 파트 직무가 없으면 퇴근(대기 명단 = 맵에 없음, 옛 대기실 Idle 출근 삭제). `TryHire`가 만든 알바를 바로 꺼서 대기 명단으로. `HireLimit` = `SlotCount` 합 × 3, `HireFull` → `HireBlock.Full`(HireCard `자리 꽉 참` · `알바 자리가 꽉 찼어요`, HirePanel `알바 n/한도`). 옛 세이브가 넘으면 고용만 막음.
- **공고 (M50-5)**: 자동 후보 교체 · `TryManualRefresh` · `CandidateRefreshRemaining` 삭제 → `TryPost()`(가격 `PostCost` = 그날 첫 0, 뒤로 `StaffRules.GetManualRefreshCost(n−1)` ₩20 · 30 …). `PartService.Part`를 구독해 `Day`가 바뀌면 `OnDayChanged` = 횟수 0 + 후보 비움. 세이브 `SavePosts` / `RestorePosts`(`StaffData.posts` · `postDay`).
- **알바 1명 = 칸 1개 = 파트 1개 (M50-3)**: `AssignRole`이 직무를 정하면 다른 파트 칸을 비움. 지금 그 파트에서 일하는 중이 아닌데 오늘 이미 일했고(`WorkedToday` = `DayShare` > 0) 오늘 남은 파트면 `StartsTomorrow` → `ApplyPart`가 퇴근으로 둠, `ResetDay`가 끔. `DayShare` = 출근하거나 파트를 끝내면 1(일급 하루 1번, 대기실 제외). `Assign`은 파트 0이면 오전 칸.
- **모듈별 알바 자리 (M50-2)**: `SlotCount(role)` = 놓인 모듈 수(`PlacedModules`, 보관함 안 셈) — 하차 `In` · 분류 = `Scan`이 있으면 `In` 수(최대 3) · 보관 `Store` · 상차 `Out`, 부지 없는 씬은 무제한. `HasSlot(role, part)`, `AssignRole`이 다른 직무에서 올 때 자리가 없으면 false. `EnforceSlots` = `SiteGrid.OnUnlocked` · `SiteExpansion.OnShopChanged` 때 넘친 직무를 뒤에 뽑은 알바부터 그 파트에서 뺌. `Spawn`(디버그 · 불러오기)은 검사 안 함.
- **M53-5**: `MarkSlotsDirty()` = 오브젝트 [적용](`ObjectPlacer.Apply`) 뒤 다음 프레임 `EnforceSlots` — 넘친 직무에 더해 **열쇠도 `KeyCount`(지게차 주차 수)까지** 뒤에 뽑은 알바부터 거둠.
- **바뀜 (M53-4)**: 보관 `SlotCount` = 놓인 선반 수(`Warehouse.Shelves.Count`, 옛 보관 모듈 수). `KeyCount` = `SiteExpansion.Forklifts` = `ForkliftYard.Count`(놓인 주차 오브젝트 수).
- **바뀜 (M53-7 · 8)**: 하차 = `InboundBay.All` 수, 상차 = `OutboundBay.All` 수(벽 오브젝트).
- **지게차 열쇠 — 바뀜 (M50-1)**: `FreeKeys` = `KeyCount` − `CountKeysForPart`, `KeysOpen`(구역 있음 + 지게차 1대 이상), `ToggleKey` = 지금 파트 열쇠만 켜고 끔(보관 · 상차 · 빈 열쇠일 때 줌, 직무 그대로), `ReturnAllKeys` = 열쇠만 모두 지움(직무 그대로), `GiveKeyAllParts`(디버그), `IsRoleOpen(Forklift)` = 늘 false. 옛 설명 — (2026-12-10, 사용자 — GDD 5.1 `지게차 열쇠`): `KeyCount` = 지게차 대수, `FreeKeys` = 지금 파트에 더 줄 수 있는 열쇠(`KeyCount` − 그 파트 지게차 직무 수). `ToggleKey(worker)` = 있으면 거둬 `KeyReturnRole`(받기 전 직무, 모르면 운반)로 · 없으면 줌(지금 파트만). `ReturnAllKeys` = 지게차 구역을 보관함으로 치울 때 모든 파트 지게차 알바를 대기실로. 고용금 = `StaffRules.GetHireCost(statTotal)` — 옛 지게차 추가금 +300 삭제 (2026-12-11).
- **바뀜** (2026-12-02, M34-2): 고정 직무 없음 — `RefreshCandidates` 후보는 모두 `Unload`(옛 열린 직무 무작위 · `Roles` 배열 삭제). 직무는 명부 또는 `StaffDragger`로 끌어 놓을 때 바뀜.

- **역할**: 알바 명단 · 고용 후보 · 고용 (GDD 11.1). 씬 `Site/Logistics`에 하나 (`Instance`).

- **M23-3 (2026-11-28)**: 자동 교체 간격 `candidateRefreshSeconds` 1800초(실제 30분). `TryManualRefresh()` = `ManualRefreshCost`(= `StaffRules.GetManualRefreshCost(횟수)`, ₩20 + ₩10 × 횟수 `임시`)를 내고 `RefreshCandidates`. 자동 교체 때 횟수 0으로.

- **동작**:

  - 후보: `Candidates`(`StaffCandidate` = **직무 `Role`**(열린 직무 중 같은 확률 무작위, M11-9) + 스탯 + `Costume`(`StaffRules.RollCostume`, 10%) + `Hired` + `Free`(튜토리얼 첫 고용 0원, `OfferFreeCandidate`가 첫 후보 자리에 넣음, M13-17), `StaffRules.candidateCount` 3명). `Start`에서 처음 후보를 뽑고, `Update`의 **후보 교체 타이머**(`CandidateRefreshRemaining`, `StaffRules.CandidateRefreshSeconds` 180 임시)가 0이 될 때마다 `RefreshCandidates()` (2026-11-26, 파트와 분리). 타이머는 `PartService.Part`가 1 이상이 되면 시작(그 전엔 음수), `GameState.Popup`이면 `Time.unscaledDeltaTime`으로 흘러 팝업 중에도 줄고, `Paused`면 멈춤. 고용 탭 [새로고침]도 같은 함수(타이머는 그대로). 바뀌면 `OnCandidatesChanged`.

  - 고용: `GetBlock(candidate)` = `Hired` / `Cash`(최대 알바 제한은 M46-1에서 삭제)(보유 재화 < 고용금) / `None`. `TryHire(candidate, out block)` = 막히지 않으면 **후보 직무로** 생성 → `Wallet.TrySpend(고용금)` → `Hired = true` → `OnCandidatesChanged`. 고용 XP 없음 (2026-11-14).

  - 생성: `Spawn(role, stats, costume)` = 사무실 생성 지점(`StaffSpawnPoint`, PC 존 바로 앞)에 `StaffWorker` 프리팹 + 팝 연출. `Spawn(role)`은 무작위 스탯(디버그 메뉴용, 고용금 · 최대 인원 없음).

  - 명단 변경: `Fire(worker)`(고용금 환불 없음)만 — 직무 변경 삭제 (M11-9). 고용 · 해고마다 `OnWorkersChanged`. 고용금 = `StaffRules.GetHireCost(role, 스탯 합)`(지게차 +300). 알바 번호(`Number`)는 해고해도 다시 쓰지 않는다.

  - 알바비 · 근무 (M26): `GetDayWage(worker)` = `올림(파트 시급 × DayShare)`. `CountPartWorked()`(파트 끝, 근무 중인 알바만 `DayShare += PartShare` + ~~**M44-6** `StaffWorker.JudgeQuit(날)` → 퇴사면 `PartService.ReportStressQuit(이름)` · `Quit`~~ M50-7 삭제) · `ResetDay()`(영수증 뒤). `Part` 구독 `ApplyDuty` → 근무 파트가 아니면 퇴근 · 맞으면 생성 지점에서 출근(`SetDuty`). `SetShift(worker, 파트, on)`(명부 카드 토글, 지금 파트면 바로 반영). 새 알바 = 고용한 파트만(파트 0 · 튜토리얼이면 모두).

  - `Workers`는 고용 순서대로 (시급 지급 순서, GDD 11.7). `IsRoleOpen(role)` = 반품은 `SiteGrid.IsUnlocked("Ret1")`, 지게차는 `IsUnlocked("StoreD")` 뒤에만 (`NextEmptyRole` · 자동 배정 삭제, M11-9). `CountRole(role)`.

  - **출근 나눠 켜기** (2026-12-05, 최적화 2차 4.5): `ApplyDuty`는 꺼져 있던(출근할) 알바를 `arrivals` 줄에 넣고, `Update` 첫머리 `TickArrivals`가 프레임마다 `ArrivalsPerFrame`(2 `임시`)명씩 지금 파트로 `ApplyPart` — 한 프레임에 20명 켜면 에디터 4.8ms(명당 0.24ms)였다. 이미 켜진 알바 · 퇴근은 바로. 줄이 비면 `OnWorkersChanged`.

- **연결**: `StaffSpawnPoint.Current`, `StaffRules`, `PartService`(후보 교체), `HirePanel`(고용 탭), `RosterPanel`(배치 탭), 디버그 메뉴 `Staff` 절.

- **주의**: 네비메시가 없으면 `Spawn`은 null이고 고용도 실패한다 (돈은 나가지 않음).



#### StaffNav

[Staff/StaffNav.cs](../Scripts/Staff/StaffNav.cs)

- **역할**: 알바 길찾기 = 방 단위 A* 하나 (2026-11-25 토글 → **2026-11-26 NavMesh 삭제, A*만**). DEBUG `Path A*` 토글 · `NavGridConfig.staffDefault`는 없앴다. 첫 알바(`StaffWorker.OnEnable`) · 첫 생성(`StaffService.Spawn`)이 `Ensure(siteGrid)`로 만든다 (R2-5: 꺼진 채 붙이고 격자를 넘긴 뒤 켬 — Awake가 격자를 씀).

- **동작**: 부지 격자(`SiteNavGrid`)를 굽고 `NavCrowd`로 A* 알바를 한 Update에서 움직인다. `OnUnlocked` = 그 방만 · `OnMoved` = 전체를 팝 연출(`FacilityPopDuration` + 0.05초) 뒤 다시 굽고, 다시 구운 방을 지나던 알바만 `RefreshPath`. 열린 칸이 격자 범위를 넘으면 새로 굽는다.
- **갇힌 알바 꺼내기** (2026-12-03, 사용자): 재배치로 전체를 다시 구운 뒤(`Finish(true)`) `RescueTrapped` — 출입구(`StaffSpawnPoint`) 칸에서 4방향 채우기(열린 방 · 걸을 수 있는 칸)로 닿는 칸을 구하고, 알바가 선 칸(길찾기처럼 `SnapCells` 안으로 붙임)이 거기 없으면 가장 가까운 닿는 칸으로 `StaffWorker.Rescue`(순간 이동 + `repathPending`).

- **연결**: `StaffWorker` OnEnable에서 `Register` · OnDisable에서 `Release`, `StaffService.Spawn`은 `TrySnap`(가장 가까운 걸을 수 있는 칸, 반경 `snapRadius` 2m)으로 생성 위치를 붙임. 서는 · 대기 위치도 격자 칸(`StaffWorker.TrySnapWalkable`). 설정 `GameDatabase.NavGrid`. 만들 때 팝 연출 뒤 전체를 한 번 더 굽는다(시작 직후 크기 0인 모듈 장애물 보정).

- **main 머지 (2026-11-26)**: 벨트(M20-4, 씬 루트에 생김)의 막는 상자 충돌체도 장애물로 모은다(`SiteNavGrid.Collect`). 벨트 설치 · 철거 때 `ConveyorBelt`가 `NotifyObstacleChanged`를 불러 경로 둘레 타일만 다시 굽고(예전 NavMeshObstacle carving 대신) 그 방을 지나던 알바만 길을 다시 찾는다. 벨트 자리에 선 알바는 `BeltPlacer.PushPeopleOff` → `StaffWorker.Warp`(`NavCrowd.Warp`). `Ensure()`는 **열린 칸이 생긴 뒤에만** 만든다 — Game 씬 시작 연출 중(열린 칸 0)엔 null, 알바는 첫 길찾기 때 늦게 등록한다.

- **주의**: 격자 장애물은 `SiteNavGrid`가 **충돌체**(`OverlapBoxNonAlloc`)에서 모은다 — 소품 충돌체를 없애면 A* 길이 소품을 지나가므로 장애물 입력(`INavObstacleSource`)을 데이터로 바꿔야 한다(미정).



#### StaffSpawnPoint

[Staff/StaffSpawnPoint.cs](../Scripts/Staff/StaffSpawnPoint.cs)

- **역할**: 사무실 모듈 안의 알바 생성 위치 — 계약 PC 책상 건너편 (PC 존 바로 앞, PC 쪽을 바라봄).
- ~~M51-3 사장실 왼쪽 테이블 앞~~ → M52-1(2026-12-15) 롤백: 다시 `Module_HrRoom` 안 (0, −0.48).

- **동작**: 켜질 때 static `Current`에 스스로 등록한다. `StaffService.Spawn`이 쓴다.

- **연결**: `StandardModules`가 사무실 모듈 프리팹에 붙인다.



### 4.6 Contracts — 계약



#### ContractService

[Contracts/ContractService.cs](../Scripts/Contracts/ContractService.cs)

- **역할**: 회사 입고 상태 (GDD 6.3, 계약 삭제 2026-11-13). 씬에 하나 (`Site/Logistics`). 이름은 그대로 둠.

- **동작**: `Start`에서 한 프레임 기다린 뒤 레벨을 구독해, 레벨 ≥ `UnlockLevel`인 회사를 `Contracted`(= 입고 중인 회사)에 넣고 `OnContracted`를 보낸다. `HasAnyContract`. 선반은 세우지 않는다 (구역 모듈의 `ShelfSlot`이 세움, M11-5).

- **연결**: `InboundBay`(트럭), `OrderService`(`OnContracted` → 첫 주문), `PartService`(→ 1파트).

- **주의**: 임시 선반 생성은 M11-5(회사별 선반 모듈)에서 지운다.



#### ContractPC

- **M56-3 (2026-12-16)**: `Desk`에 `Phone` 추가(뒤에 붙임 — 프리팹이 숫자로 저장). 사장실 한 방 = 컴퓨터(`Boss`, 스탯) · 센터 모형 탁자(`Office` = 옛 사무실 컴퓨터 자리, 모델 대신 탁자 상자 6 × 3m) · 주문 전화기(`Phone`, `OrderPhone/PhoneZone`, 협탁 2 × 2m + 전화 상자) · 인사 책상(`Hr`). 모형 탁자 · 전화기 · 지도 모델은 임시 상자(`M_BossTable` · `M_BossTableMini` · `M_BossPhone` · `M_BossMap`).

[Contracts/ContractPC.cs](../Scripts/Contracts/ContractPC.cs) · [Contracts/IDeskScreen.cs](../Scripts/Contracts/IDeskScreen.cs)

- **바뀜 (R5)**: 팝업을 직접 모르고 `IDeskScreen.Open(Desk)`만 부름. `Desk` enum은 `ContractPopup` 안 → `APC.Contracts.Desk`(숫자 그대로)

- **역할**: 사무실 방 컴퓨터 게이지 존 (GDD 4.3, **M30-2 2026-11-30: 방마다 컴퓨터**). `room`(`ContractPopup.Desk`) = `Hr`(인사 담당실 `Module_HrRoom`의 `ClipboardDesk` → `고용 | 명부`) · `Office`(사무실 `Module_Office`의 `ComputerDesk`, `unlockLevel` 1(2026-12-01, 옛 3) → `설비 | 트럭 | 구역 | 벨트`) · `Boss`(사장실 `Module_BossRoom`의 `ComputerDesk` → `스탯`). 다 차면 `ContractPopup.Instance.Open(room)`. 나가면 게이지를 되돌린다. **바뀜**: 옛 bool `deskB`(A · B책상) 삭제.

- **동작**: `unlockLevel`이 2 이상이고 레벨이 모자라면 `CanProgress`가 false이고 **자식(책상 모델 전부)을 숨긴다**. 레벨이 되면 보이게 하고 `FacilityPop`으로 올라온다.

- ~~**M51-1 (2026-12-14)**~~ (M52-1 롤백 — 사장실엔 사장 컴퓨터 · 저금통만): 사장실 `Module_BossRoom/Content`에 `HrDesk`(로컬 x 2.5 = 시작 배치 화면 왼쪽) · `OfficeComputer`(x −3 = 오른쪽)를 사장실 컴퓨터와 뒷벽에 나란히(z 2.08). 저금통은 문 옆 (3, −3). 인사 담당실 · 사무실 모듈은 M51-2에서 삭제.

- **방 구성** (M30-2): 사장실 = 컴퓨터 + 확장 저금통(`PiggyBankView`, 장 확장 발판이 그 앞), 사무실 = 컴퓨터 + 꾸미기(`Decor`), 인사 담당실 = 클립보드 책상 + `StaffSpawnPoint`(새 알바가 여기서 나옴). 세 프리팹은 `Module_Office` 복사본에서 필요 없는 것을 지운 것. **벽** (M36-2 D1, 2026-12-02 확인용): 세 프리팹 자식 `Walls` = 모서리 `Wall_curve_S` 4 · 변 `Wall_S`(1.5m, 길이 맞춰 줄임) · 앞(−z) 가운데 `Wall_door`, M_Prop. **바뀜** (D2): `OfficeWalls` 메뉴로 방마다 다른 벽(OPS = `Wall`, DEV = `Wall_S`, HR = `Wall_L` + 같은 크기 `_curve`), 문 뺀 조각에 `BoxCollider`(막힘), 문 위 방 이름 `RoomLabel`.

- **모델** (2026-12-13 사용자): 세 방 책상(`OfficeComputer` · `BossComputer` · `HrDesk`)의 `Computer` = 새 `Prop_2/Computer_Office`(재질 `M_Prop2`, 모니터 · 키보드 한 덩어리, 책상 가운데 · 의자 쪽을 봄). 화면 판 `Screen`(Quad)을 새 모니터에 맞춤 (인사실은 화면 판 없음 그대로).

- **주의**: 사무실 모듈 프리팹 안에 있으므로 팝업을 직접 참조하지 않고 `Instance`로 찾는다. 클래스 이름은 옛 계약 PC 그대로. `StandardModules`(Rebuild Standard Modules)는 아직 책상 1개만 만든다 — 프리팹은 손으로 고친 것.



### 4.7 Orders — 주문



전체 그림은 [3.6](#36-주문-한-건) 참고.



#### Order

[Orders/Order.cs](../Scripts/Orders/Order.cs)

- **역할**: 주문 1건 = 상차 트럭 1대 (MonoBehaviour 아님). 번호, 색 줄(`OrderLine`: 회사(색) · 품목 · 수량 · 실은 수, 1~2줄), 상태(`OrderState`: Arriving → Docked → Departed).

- **동작**: `TryLoad(item)`(1개 실음, `Changed` 알림), `GetRemaining(item)`, `IsFulfilled`, `LoadedCount`, `GetReward()`(= 줄마다 실린 수 × 그 색 단가의 합, M13-4).

- **주의**: 상태는 `OrderService`만 바꾼다 (`SetState`는 internal).



#### OrderService

[Orders/OrderService.cs](../Scripts/Orders/OrderService.cs)

- **역할**: 상차 트럭 주문 (M13-4, GDD 8.1 · 8.2). 주문서 큐 · 생성 간격은 없다. 씬에 하나 (`Site/Logistics`).
- **M46-5 (2026-12-11)**: 수량 = 고른 색의 `GetOutboundCapacity(TruckStep)`(옛 `OrderRules.RollQuantity` 3~6 안 씀, `pendingQuantity` 삭제). `TruckStep` 0이면 주문 안 만듦. M48-0: `CreateForTruck(only)` = 그 상차 칸 색만(null = 아무 색)
- **바뀜** (M46-11, 2026-12-11): `ShelfFree` 삭제 — `Free`는 늘 `HasShelf`면 수량 전부, 튜토리얼 첫 주문(`TutorialPhase`)은 `TutorialBoxes`(8)개로 줄임(트럭을 사면 바로 옴).
- **바뀜** (2026-12-02): `Free(item, total)` — 튜토리얼 첫 주문만 `ShelfFree`(선반 여유), 그 밖에는 선반 재고와 상관없이 `Warehouse.HasShelf`인 색이면 주문 수량 전부 → 상차 칸이 비면 바로 트럭이 온다.

- **동작**:

  - 생성: `CreateForTruck()` — 상차 칸이 비면 `OutboundBay`가 매 프레임 부른다. **선반에 주문 수량만큼 있을 때만** 주문을 만들고 아니면 null (2026-11-19, GDD 8.1). 합계 = `OrderRules.RollQuantity()`(3~6)를 `pendingQuantity`에 한 번 뽑아 두고 주문이 생길 때까지 그대로. 후보 색 = `ShelfFree(item)` > 0 (선반 · 랙 수 + 상차로 들고 가는 수 − 출발 안 한 주문들의 남은 수). **바뀜 (M45-5, 2026-12-10)**: 1색만 — 그 색만으로 수량을 채울 수 있는 색 중 가중치(옛 두 색 나누기 · `twoColorChance` 삭제), `CanCreateForTruck`도 한 색 최대 여유로 봄. 옛 `CanRequest` · '갈색 기본'은 삭제. 첫 주문(`firstOrderMade` 전)만 합계를 선반 여유 합으로 줄인다 (튜토리얼 7단계).

  - `CanCreateForTruck()` (M17-3): 만들지 않고 '지금 새 트럭이 올 수 있나'만 (선반 여유 합 ≥ `pendingQuantity`, 첫 주문은 > 0) — `WorkCheck.CanLoad`가 쓴다.

  - 진행: `MarkDocked` → `Complete`(빼고 보상 금액 반환, 출고 XP 없음).

  - 수요: `GetDemand(item)` = Docked 주문의 남은 수 − 선반에서 꺼내 들고 있는 수 − 예약 수.

  - 예약: `Reserve` / `Unreserve` — M6 알바가 작업을 고를 때 쓴다.

- **연결**: `OnRemoved` → `PartService`(출발 대수). `OutboundBay`, `ShelfZone`, `StaffWorker`가 읽는다.



#### ~~StockBalancer~~ (2026-12-21 삭제)

- 하차 색 뽑기 · 같은 색 3대 연속 · 하차 적재는 원본 `3144dd22`(2026-11-24 하차 스캔, GDD 6.3 바뀜)부터 부르는 곳이 없던 죽은 코드라 지움. 상차 주문 색은 `OrderService`가 `Rules.WeightedPick`을 바로 부른다

#### PartService

- **M50-11 밀린 일급**: `BuildReceipt` 알바비 = 고용 순서로 `UnpaidWage + GetDayWage`를 전부 낼 수 있으면 내고(부분 없음, 뒤 알바는 받을 수 있음), 못 내면 `SettlementResult.Unpaid`(알바, 금액). `Confirm` = 다 받은 알바 0 · 못 받은 알바 `UnpaidWage` = 금액 · `UnpaidDays` +1. **삭제**: `Fines` · `RunawayFine`(EconomyConfig) · `Tickets`(세이브 `tickets`) · `AddUnpaidStress` 호출.

[Economy/PartService.cs](../Scripts/Economy/PartService.cs)

- **역할**: 시간 흐름(하루 3파트) · 하루 끝 영수증 · 공과금 · 파산 (M26, GDD 19b). 씬에 하나 (`Site/Logistics`).

- **M31-9 (2026-11-30)**: `State`(직렬화 — 끝낸 날 · 파트 · 남은 시간 · 밀린 공과금 · 못 낸 횟수 · 딱지 · 하루 집계 · 직전 순수익 · 파산) · `Capture()` · `Restore(state)`(그 파트를 시작한 뒤 남은 시간을 넣음, 0초면 바로 다음 처리) — `GameSave`가 쓴다.

- **파트** (M26-1): 하루 = 오전(1) → 오후(2) → 새벽(3), 파트마다 `partLengthSeconds`(180초), `Time.deltaTime`이라 팝업 · 일시정지 중엔 멈춤. **모든 파트에 하차 · 상차** — 정적 `InboundOpen` · `OutboundOpen` = 파트 0 · 진행 중(`IsRunning`), 튜토리얼만 하차 1 · 상차 2 파트로 나눔. 정차 트럭은 파트 · 하루가 바뀌어도 남음(옛 교대 회차 · 하루 끝 회차 삭제). 파트가 바뀌면 `OnShift`(교대 배너), `Part`를 `StaffService`가 구독해 근무 교대. `PartName(n)`, `PartsPerDay` 3, `Day` = 끝낸 하루 + 1.

- **하루 끝** (M26-3 · 4 · 5): 새벽이 끝나면(`EndPart`) `BuildReceipt` → `OnSettlementReady`(영수증 팝업, 게임 멈춤) → [확인] `Confirm()`. 계산 (순서 바뀜 2026-11-30): 쓸 돈 = 지갑 → 공과금 먼저 = 밀린 금액 + 이자(`arrearsInterest` 1.5%) + 오늘 공과금(`utilityIntervalDays` 3일마다: 토지 = 열린 칸 × 30 · 전기 = 벨트 칸(길이 ÷ `beltTileLength` 1m 올림) × 5 · 수도 = 지금 알바 × 20), **부분 납부 없음** — 못 내면 전액 `Arrears`, 공과금 날이면 `Misses` +1 → 남은 돈으로 알바비(`StaffService.GetDayWage`, 고용 순서, 못 받으면 `Unpaid` + 1명당 `runawayFine`, M44-2 전엔 탈주) → 벌금(모자라면 `Arrears`에 더함, `Misses`는 안 늚). `Charge` = 공과금 + 벌금, `ChargePaid` = 둘 다 냄. `Confirm` = 미납 알바 `AddUnpaidStress`(최대치 × `StaffRules.unpaidStressRatio` 0.5, **탈주 없음** M44-2) · `StaffService.ResetDay` · `Wallet.SettleDay(남은 돈)` · 다음 날 오전. 딱지 `Tickets`는 연출만.

- ~~**스트레스 도망** (M27-3)~~ — M44-3에서 삭제(`ReportRunaway` · `StressRunaways` · 저장 `dayStressRunaways`).
- ~~**스트레스 퇴사** (M44-6)~~ M50-7에서 삭제(`StressQuits` · `Discontented` · 영수증 줄): `ReportStressQuit(이름)` → 그날 `dayStressQuits`(저장 안 함) → 영수증 `StressQuits` + `Discontented`(불만 단계 있는 알바). `SettlementPopup.StaffText` = `스트레스 퇴사: …` · `불만: 이름 n단계, …`.

- **파산** (M26-6): `Misses`가 `bankruptMisses`(3)이면 밀린 금액만큼 재화 음수 · 알바 모두 `Quit` · 불 꺼짐은 `DayLighting`이 `Bankrupt`를 보고 실내만 한 번에 (2026-11-30 옮김, `SetBankrupt`는 상태만 · 디버그 public). 파산 중엔 공과금 청구 없음. `Wallet.Cash` ≥ 0이 되면(구독) 불 복구. `Bankrupt` · `Arrears`.

- **튜토리얼 파트** (2026-11-20): `BeginTutorialPart()`(파트 0 → 1, `Tutorial`, 시계 안 흐름) · `ShiftTutorial()`(1 → 2 + `OnShift`). 1파트 `EndPart()` = 교대만, 2파트 `EndPart()` = 튜토리얼 영수증(`Day` · 공과금에 안 셈) → [확인] → 1일 오전. `TutorialBoxes` 5(`임시`) → **8**(M46-11 — 튜토리얼 하차 트럭 상자 = 첫 상차 트럭 수), 정적 `TutorialPhase`. M46-11부터 튜토리얼 파트는 안 불림(튜토리얼은 파트 0으로 진행).

- **연결**: `Part` · `Remaining`(HUD 시계), `OnShift`, `CountShipment`(OutboundBay, 영수증 출고 줄), `LastSettlement` · `PiggyFullAmount`, `CurrentPartLength`(고용한 파트 시급 비율). 수치는 `EconomyConfig` '하루 · 고정지출 · 파산'.

- **주의**: 영수증 대기 중(`IsRunning = false`)엔 시간이 흐르지 않는다. 영수증은 `EndPart`에서 계산하고 [확인] 때 그대로 적용한다. 옛 남은 시간 보너스(M17-3) · 파트 정산 · 미지급(밀린 시급) 규칙은 M26에서 삭제.



#### PiggyBankView

- **M28-1 (2026-11-29)**: 저금통 = **장 확장 발판에 넣은 돈**(`SiteExpansion.Pad.Paid`, 가득 = 확장 비용)을 매 프레임 확인해 지폐 층. 옛: 이번 파트 주운 돈.
- **안내 말풍선 (M42-3, 2026-12-08)**: `Start`에서 월드 캔버스 `PiggyHint`(스캔 말풍선 스프라이트 · 글꼴 `LogisticsConfig`, 꼬리 포함)를 만들고, 매 프레임 플레이어(`PlayerMover`, 없으면 30프레임마다 찾음)가 `hintRadius`(3m `임시`) 안 · 확장 발판이 있을 때만 켠다(0.2초 팝, 배율 0.015), 저금통 위 `hintHeight`(**바뀜** 2026-12-08: 3 → 5.5m `임시` — 45° 시점에서 말풍선 아래 끝이 저금통(2.67m) · 금액 글자(3.1m) 위)에서 카메라를 봄. 글자 `hintText` 인스펙터.
- **다음 확장 필요 레벨 (M43-4, 2026-12-08)**: 말풍선이 보일 때 `UpdateHintLevel`이 셋째 줄 "다음 확장 Lv.N"(M46-1부터 지금 레벨 + 1 — 레벨 = 장)을 붙인다 — 레벨 · 달성이 바뀔 때만 글자를 다시 짬, `EarnedReady`면 그 줄만 `levelReadyColor`(초록 `임시`) 리치 텍스트. 말풍선 560×160(3줄). **바뀜**(사용자): 처음 만든 항상 뜨는 `PiggyLevel` 알약은 지움.
  - 벽보다 앞: `DrawOnTop` = Image는 `defaultMaterial`, TMP는 `fontSharedMaterial` 복사본에 `unity_GUIZTestMode` = Always(복사본은 `OnDestroy`에서 지움). 말풍선도 같음.

[Economy/PiggyBankView.cs](../Scripts/Economy/PiggyBankView.cs)

- **역할**: 사무실 투명 저금통 (사무실 모듈 안). `Wallet.Piggy`에 따라 지폐 층이 **3단계**(`piggyStepCount`)로 차오르고 — 가득 기준을 넘어도 돈은 계속 모이고 모양만 멈춤 —, 돈이 들어오면 통이 튄다. 정산 때 비워진다. 위 글자 = 저금통 금액.

- **동작**: `layers`(아래부터 `FillPivot/Layer1~3`, 층마다 `Papper_Money` 30개 → **바뀜** (2026-12-05, 최적화 2차 V4 · D2): 층마다 합친 메시 `Bills` 1개, 프리팹 렌더러 94 → 7 — 에디터에서 한 번 합친 것이라 저금통 모델을 다시 가져오면 다시 합친다)가 있으면 단계만큼 층을 켜고 새 층은 팝 (M14-1). 없으면 옛 방식 — `fill`(피벗 바닥)의 y 크기. 유리통 위에 `Piggy_Bank` 모델(`PiggyTop`).




### 4.7c Offline — 오프라인 수익 (2026-11-23)



#### OfflineRewardService

[Offline/OfflineRewardService.cs](../Scripts/Offline/OfflineRewardService.cs)

- **시험 씬 제외** (2026-12-14, 사용자): 씬에 `GameSave`가 없으면(TycoonTest · GameVertical) 만들지 않는다 — 시험 알바 100명이 Game의 부재중 정산으로 새던 것.

- **역할**: 오프라인 수익 (GDD 9.7). 종료 상태를 저장하고, 돌아오면 `알바 몫 − 월급`을 보유 재화에 바로 넣는다 (`Wallet.Add`).

- **M23-2 (2026-11-28)**: `Enabled = false`(정적) — `Bootstrap`이 서비스를 만들지 않는다. 코드 유지, 다시 쓰려면 새 시간 체계(M26)에 맞게 고쳐야 함.

- **동작**: 씬에 두지 않는다 — `GameLifetimeScope`가 `CreateFor(scene)`로 만들어 등록한다(R2-5, 옛 AfterSceneLoad 자체 생성 삭제). 받는 쪽은 `[Inject]`. `OnApplicationPause(true)` · `OnApplicationQuit` → `SaveSnapshot`(현재 알바 명단으로 하루 수익 · 하루 월급 + 종료 시각 + 모드, PlayerPrefs `APC.Offline.Snapshot` JSON). `Start` · `OnApplicationPause(false)` → `ClaimAsync`(스냅샷의 모드 시계로 지금 시각 → `OfflineFormula` → 스냅샷 삭제 → 지급 → `OnGranted`). 모드는 PlayerPrefs `APC.Offline.Mode`에 기억.

- **연결**: `EconomyConfig` '오프라인 수익'(`offlineMaxHours` 5 · `offlineMinSeconds` 60 · `offlineIncomePerStat` 10 — 2026-12-02부터 안 씀, 임시 이윤율은 `OfflineRewardService.TempProfitRate` 0.5 · `offlineTimeUrl`), `StaffRules.GetWage`, `StaffService.Workers`. `OnGranted`는 복귀 팝업이 구독할 자리 (팝업은 아직 없음, 로그 `[Offline] 정산 …`).

- **주의**: 스냅샷은 지급 **전에** 지워 두 번 받지 않는다. 2번은 서버 시각이 없으면 종료 상태를 저장하지 않고, 복귀 때 못 받으면 스냅샷을 남겨 다음 복귀 때 다시 시도(그사이 다시 종료하면 덮어씀). Windows 빌드는 `runInBackground`라 포커스를 잃어도 Pause가 오지 않는다 — PC에선 종료 → 재실행 경로와 디버그로 테스트. 에디터는 Play 정지 = Quit라 다음 Play에서 정산된다.



#### OfflineFormula

[Rules/OfflineFormula.cs](../Scripts/Rules/OfflineFormula.cs) — 어셈블리 `APC.Rules`(R1-2에서 옮김, 네임스페이스는 `APC.Offline` 그대로)

- **역할**: `OfflineMode`(Local · ServerTime) · `OfflineSnapshot` · `OfflineResult` · 공식. Unity 의존 없음 — 3번(서버 계산)을 만들 때 서버에 그대로 복사한다.

- **동작**: 경과 = MAX(0, 지금 − 종료)(시계를 되돌려도 음수 아님), 인정 = MIN(경과, 상한), 일수 = 인정 ÷ 하루(파트 길이 × 2), 번 돈 = 내림(하루 수익 × 일수), 월급 = 올림(하루 월급 × 일수), 지급 = MAX(0, 번 돈 − 월급). 전부 double · long.



#### OfflineClocks

[Offline/OfflineClocks.cs](../Scripts/Offline/OfflineClocks.cs)

- **역할**: `IOfflineClock` — `DeviceClock`(1번, 기기 시계) · `HttpDateClock`(2번, 임시 서버 시계).

- **동작**: `HttpDateClock`은 `offlineTimeUrl`에 HEAD 요청(5초 제한) → `Date` 헤더 + 응답 시간 절반. 받은 시각을 `realtimeSinceStartup`에 묶어 `TryGetNow`(종료 저장용, 네트워크 없음)를 만든다 — 실행 중 기기 시계를 바꿔도 틀어지지 않음.

- **주의**: 정밀도 ±1초. 뒤끝 `GetServerTime` · Firebase로 바꿀 때 이 클래스만 교체한다.

### 4.7d Server — 서버 연결 (2026-12-04)

게임 코드는 SDK를 직접 부르지 않고 `ServerService.Server`(`IGameServer`)로만 접근한다. 뒤끝(메인) · Firebase(서브) · 자체 서버(나중).

#### ServerService · IGameServer · ISaveDao · ServerConfig · Providers
[Server/](../Scripts/Server/)
- **역할 나눔 (2026-12-10)**: `IGameServer` = 초기화 · 로그인 · 서버 시각 + `Save`(`ISaveDao`). `ISaveDao` = 세이브 읽기 · 쓰기 · 지우기(GameSave JSON 한 덩어리를 주고받음, `SaveLoadResult`도 여기). 뒤끝 Base는 `BackendSaveDao`(칼럼 나눔 · 바뀐 칼럼만)로 분리. `ServerService`는 `Server.Save.*`로 부름. **Firebase도 같은 구조** (2026-12-10, 사용자): `FirebaseServer` = 초기화 · 익명 로그인 · 서버 시각만, 세이브 = `FirebaseSaveDao`(Firestore 문서 `users/{uid}`에 뒤끝과 같은 칼럼 이름 · 바뀐 필드만 `SetAsync(MergeAll)` · 같은 바이트 로그, 옛 문서 `data` 한 칸도 읽음 — 옛 필드는 안 지움). 칼럼 규칙(`Map` · 나누기 `Split` · 합치기 `Merge` · 바뀐 것 `Changed` · `LogSent`)은 공용 `SaveColumns`(Server/) 한 곳 — 칼럼을 더하면 두 서버에 같이 적용. 자가 점검 `APC/Server/세이브 컬럼 자가 점검`(로컬 세이브 나누기 → 합치기 왕복, 뒤끝 = 글자 · Firestore = long).
- **보낸 바이트 로그 (2026-12-10)**: `BackendSaveDao` · `FirebaseSaveDao`가 쓸 때마다 `[Server] 세이브 Update — 컬럼 N개 · 합계B (세이브 전체 B) : 컬럼별 B`. 바이트 = 값을 JSON으로 쓴 UTF-8 크기(HTTP 헤더 빼고). 글자 컬럼이 바뀌면 `[Server] objects 바뀜 @위치 (길이 a→b)` + 서버 · 지금 앞뒤 40자 (`SaveColumns.LogFirstDiff`). 오브젝트 위치는 `GameSave.Round3`(소수 3자리)로 저장 — `InverseTransformPoint` float 오차가 저장마다 바뀌어 objects가 매번 다시 가던 것.
- **동기 / 비동기 (2026-12-10, 사용자)**: `ISaveDao.WriteSaveAsync(json, sync)`. `GameSave.Save(sync: true)` = 백그라운드(`OnApplicationPause`) · 종료(`OnApplicationQuit`)만 — 비동기면 프로세스가 먼저 죽어 안 올라감. 나머지(파트 변경 · 배치 · 디버그 · 접속 때 로컬 올리기)는 뒤끝 `UpdateMyData(…, callback)` 비동기 → 끊김 없음. Insert · Load · Delete는 그대로 동기. Firebase는 원래 비동기라 `sync` 무시.
- **유저 지표 (2026-12-10, 사용자 — 강사님 요청 대시보드)**: 게임 코드는 `Metrics.Log(이벤트, (키, 값)...)`만 부른다(`Server/Metrics.cs`). `IGameServer.Metrics`(`IMetricsSender`)가 받음 — 뒤끝 `BackendMetrics` = `Backend.GameLog.InsertLogV2`(비동기, 콘솔 로그 관리), Firebase `FirebaseMetrics` = `FirebaseAnalytics.LogEvent`(Android · iOS만 실제 전송, 콘솔 반영 몇 시간 ~ 하루 · 바로 보려면 DebugView). 서버는 `ServerConfig.provider`를 따름. 연결 전(`IsOnline` false) 이벤트는 최대 200개 모아 두고 `SetOnline(true)` 때 `Flush`. 에디터에선 `[Metrics] 이름 키=값` 로그. 이벤트 이름은 `MetricEvents`: `session_start`(level · day, `GameSave.Finish`) · `level_up`(level · day, `LevelProgress.ReachLevel`) · `tutorial_step`(step · total, 단계 끝날 때 — step == total = 완료, `TutorialGuide.Run`) · `bankrupt`(day · cash, `PartService` 정산) · `ad_view`(placement, 보상 받았을 때 `AdService`) · `hire`(role · cost, `StaffService.TryHire`) · `place`(kind = object · module · belt · belt_remove · gate · gate_remove · expand — `GameSave.PlacementSaved(save, kind)` 부르는 곳) · `error`(type · message 앞 120자 · where = 부른 곳 스택 한 줄, `App.ErrorReporter` — R10-2, 세션당 20건 · 같은 글 1번). DAU · 신규 · 리텐션은 두 서버 모두 로그인 · 앱 실행으로 따로 집계(이벤트 안 심음).
- **바뀜 (R5, 2026-12-21)**: 정적 창구 → 인스턴스. 루트 컨테이너가 `ServerService.Create()`(로컬 세이브 동기 읽기)로 만들어 `ISaveStore` · `IServerClock`으로 등록, `Metrics`는 `IMetrics` 인스턴스(연결되면 `Connected` 이벤트로 모아 둔 것 보냄), 이벤트 이름 `MetricEvents`는 Rules로. 게임 코드는 이 폴더를 참조할 수 없다(`APC.Services`). `WriteSave` → `Write`, `DeleteSave` → `Delete`, Play 밖 지우기는 정적 `DeleteLocal`
- **동작**: `ServerService`는 씬에 두지 않는다 — 루트 컨테이너가 1개 만들고 `DontDestroyOnLoad`. `ServerConfig`(`Assets/Resources/ServerConfig.asset`, 없으면 뒤끝)에서 고른 구현(`BackendServer` · `FirebaseServer`)의 `InitializeAsync()` 결과를 `IsInitialized`에.
- **지금 쓰는 서버 = Base (2026-12-09)**: `ServerConfig.provider` 0(`BackendServer`) — 게임 정보 개인 테이블 `Save`. **컬럼 나눔 (2026-12-09)**: `version` · `saved_at` + int `level` · `xp` · `carry_step` · `speed_step` · `truck_step` · `cash` · `pad_paid` + JSON 글자 `layout` · `objects` · `belts` · `staff` · `part` · `inventory`. GameSave JSON ↔ 컬럼은 `BackendSaveDao.Map` 한 곳(세이브 필드를 서버에 더하면 한 줄), 바뀐 컬럼만 `UpdateMyData`. 옛 행(`version` 없음)은 `data` 통째로 읽고 다음 저장이 컬럼으로 씀(`data`는 안 지움 — 남은 옛 값). 뒤끝 DB(프리뷰 1.0.1)를 그만 씀: 콘솔 테이블 에디터가 json 컬럼 있는 행을 고치거나 지우지 못함(where에 `"[object Object]"`) · string 컬럼 7개 테이블 생성이 이유 없는 500. `DeleteSaveAsync`는 `rowInDate`를 모르면 먼저 읽어서 찾음(접속 직후 예약 삭제가 Load보다 먼저라 옛 세이브가 되살아나던 것).
- **최종 스키마 컬럼 (2026-12-15)**: 서버는 여전히 **행 하나**(표 4개로 나누지 않음 — 돈 · 배치가 한 번에 저장됨). 컬럼 = DTO 필드를 `SaveColumns`가 리플렉션으로 자동: `user_*` · `region_*`(int · enum = int, string 그대로, 나머지 JSON 글자) + `staff` · `modules`(JSON 글자), 모두 39개. `user_version`이 없으면 세이브 없음으로 본다. 위 옛 컬럼 이름은 안 씀. 점검 메뉴 `APC/Server/세이브 컬럼 자가 점검`. 뒤끝 실제 쓰기 · 다시 읽기 확인(2026-12-15). 저장 시각은 `user_savedAt` — 옛 `saved_at` 등 옛 컬럼은 행에 남아 있어도 더는 안 바뀐다.
- **뒤끝 DB (2026-12-08 ~ 09) 삭제 (2026-12-10)**: `BackendDatabaseServer` · `SaveRow` · `ServerProvider.BackendDatabase`(번호 3, 다시 쓰지 않음) · `ServerConfig.databaseUuid` · 패키지 `com.backnd.database` · `com.backnd.tools` · `backnd` 레지스트리 지움. 옛 코드는 git(`d2a9d02` 이전)에.
- **로컬 우선 (2026-12-09, 2026-12-08 "로컬 먼저 쓰기"를 바꿈)**: 서버가 없어도 게임이 돈다. 원본 = `persistentDataPath/save_local.json` — `Awake`에서 동기로 읽어 `LocalSave`(GameSave.Start가 바로 씀), `WriteSave(json, reconnect)`는 늘 로컬에 동기로 쓰고(임시 파일 → 바꿔 넣기) `IsOnline`이면 서버에 올림. 옛 `save_pending.json`은 로컬 파일이 없을 때 옮김.
  - 연결(`Connect`, 뒤에서): 초기화 → 로그인 → (미뤄 둔 서버 지우기) → 서버 세이브 읽기 → `savedAt` 비교(글자 순서): 서버가 더 새것 → 로컬에 받고 `OnServerSaveNewer`(GameSave가 저장 막고 씬 다시 열기) / 로컬이 더 새것 · 서버 없음 → 올림 / 같음 → 그대로. 어느 단계든 실패 → `IsOffline`(오프라인 표시), 다음 파트 바뀜 저장(`reconnect: true`) 때 다시 시도. 백그라운드 · 종료 저장은 다시 연결 안 함(뒤끝 초기화가 동기라 멈출 수 있음).
  - 올리기 실패도 오프라인으로 돌려 다음 연결 때 `savedAt` 비교로 다시 올린다.
  - `DeleteSave`: `LocalSave = null` · 로컬 파일 지움(바로 다시 여는 씬이 옛 세이브를 안 읽게 먼저) + PlayerPrefs `save_delete_pending` → 연결돼 있으면 서버도 지금, 아니면 다음 연결 때 지움. Play 밖(에디터 메뉴)에서도 됨.

#### OfflineIndicator
[Server/OfflineIndicator.cs](../Scripts/Server/OfflineIndicator.cs)
- **역할**: 오프라인 표시 (2026-12-09, `ServerErrorPopup` 지움 — 게임 멈춤 · 종료 버튼 없음).
- **동작**: 주입받은 `ServerService`의 `IsOffline` · `OfflineChanged`(R5)를 보고 `badge`를 켜고 끈다. 첫 연결 중에는 안 켬(시도가 실패한 뒤에만).
- **연결**: Game 씬 `OfflineCanvas`(옛 `ServerErrorCanvas`, 정렬 2000, 레이캐스터 끔) → `Badge`(왼쪽 아래 24px, 170×48, 반투명 어두운 판 + "오프라인" 26pt, 꺼 둠).
- **주의**: 뒤끝 키 파일 `TheBackendSettings.asset`은 git에 안 올린다(.gitignore) — 키는 따로 받아 넣는다. `FirebaseServer`는 `#if APC_FIREBASE` 안(SDK 넣고 정의 추가해야 동작). 자세한 정리는 나중에.

### 4.8 Site — 부지 모듈



전체 그림은 [3.5](#35-부지-해금)와 TechStack 5.7 참고.



#### MapBoard

[Site/MapBoard.cs](../Scripts/Site/MapBoard.cs)

- **역할**: 사장실 뒷벽 지도 (M56-3, 2026-12-16) — 다음 센터로 가는 입구. 다음 센터 규칙은 기획 미정이라 알림만.
- **동작**: `GaugeZone` — 앞에 서서 게이지가 차면 토스트. `IsOpen` = 최대 레벨 + 누적 번 돈 ≥ `earnedRequired`(₩573,000 `임시`) → '다음 센터는 준비 중이에요', 아니면 'Lv.15에서 ₩573,000을 벌면 열려요'. 잠긴 동안 `board`를 회색(`_BaseColor` 프로퍼티 블록), 열리면 원래 색.
- **연결**: `Module_OfficeSuite` `Content/Map`(판 `Board` 6 × 2m · 존 `MapZone` 2.2 × 1.9m).

#### SiteModule

[Data/SiteModule.cs](../Scripts/Data/SiteModule.cs) — R5에서 Data로 옮김(`APC.Data`, `SiteLayout`이 프리팹으로 가리킴)

- **역할**: 모듈 프리팹의 루트. 크기(칸 수, 회전 0° 기준)와 칸 크기를 가지고, Scene 뷰에 칸 경계를 그린다.
- **R4-1 (2026-12-18)**: 칸 배치 단위(크기 · 종류)만. 공간 질의는 `Area` — Site 밖에서는 배치 화면(`ModulePanel`) · 디버그만 이 클래스를 안다

#### Area · Areas

[Site/Area.cs](../Scripts/Site/Area.cs) · [Site/Areas.cs](../Scripts/Site/Areas.cs)

- **역할**: 공간 하나(`Area`)와 공간 찾기 씬 서비스(`Areas`, R4-1). 놓기 · 세이브 · 벨트 · 알바는 `SiteModule` 대신 이것만 본다. 지금 공간을 만드는 색인은 모듈 칸 — 자유 배치가 오면 `Areas`의 색인만 바꾼다
- **동작**: `Area` = 월드 `Bounds`(m) · `Zone`(`SiteLayout.ModulePlacement.zone`, 빈 바닥은 Empty) · `IsOpenFloor` · `IsRoom` · `InsideWalls`(R4-2) · `TryRoomRect`(방 안쪽, 옛 `ObjectPlacer.RoomRect`) · `Content` · `Owns(c)` · 안의 기능 `Inbound`/`Outbound`/`Yard`/`Floor`/`HasBay`(매번 `GetComponentInChildren(true)` — 칸은 놓는 오브젝트라 캐시 안 함). 위치 · 회전은 그때그때 읽는다. `Areas` = `At(위치)` · `Find(id)`(잠긴 건 null, 꺼진 건 포함) · `Of(놓인 것 / 모듈)` · `Open` · `All`
- **연결**: `GameLifetimeScope`에 함수 등록(`SiteGrid` → `SiteExpansion` → `Areas` 순환 검사를 피함). 쓰는 곳 `ObjectPlacer` · `GameSave` · `StaffNav` · `ConveyorBelt.Touches` · `OutboundBay` · `SharedStorage` · `RoomSign` · `ForkliftYard.Close` · `SiteWalls` · `SiteBackground` · `SiteExpansion` · `ModulePanel`
- **주의**: 새 배치(`SiteLayout`)를 넣으면 `zone`을 꼭 고른다 — 비워 두면 None이라 아무것도 못 놓는다

- **구조**: `Module_이름` (SiteModule) → `Floor`(걷는 바닥, 충돌 있음) + `Content`(존 · 시설을 넣는 곳). 루트 위치 = 차지하는 칸들의 중심.

- **`Kind`** (GDD 4.4): `Fixed`(사무실 · 쓰레기장 · 하차 · 상차) / `Empty`(빈 공간 `Module_Empty`) / `Movable`(보관 `Module_ShelfArea_A~D` · 반품 `Module_Returns`). M12-2 재배치가 쓴다. `StandardModules.Builders`가 정한다.



#### IPlacementSpace · GridPlacementSpace

[Site/IPlacementSpace.cs](../Scripts/Site/IPlacementSpace.cs) · [Site/GridPlacementSpace.cs](../Scripts/Site/GridPlacementSpace.cs)

- **역할**: 바닥 차지 질의 (R4-3) — 열린 바닥 · 걷는 바닥 · 몸체 사각형 · 몸체 겹침 · 벨트 자리를 월드 좌표(m)로. 놓기 · 벨트 · 알바는 칸 집합을 직접 보지 않는다. 자유 배치가 오면 구현만 바꾼다
- **동작**: `GridPlacementSpace` = 열린 바닥은 `SiteGrid` 모듈 칸, 몸체는 `ObjectDefinition.body` 사각형(회전 반영), 벨트 자리는 경로가 지나는 1m 칸(0.25m씩 따라감). 몸체 · 벨트는 등록소를 그때그때 훑는다. 부지 없는 씬에서 `IsWalkable` = true
- **연결**: `GameLifetimeScope` 함수 등록(`IPlacementSpace`). 쓰는 곳 `ObjectPlacer`(`CanPlaceAt` · 고르기 · 그리기) · `BeltPlacer`(`IsOpen` · `OpenRects`) · `StaffWorker.ChooseStand`(`IsWalkable`)

#### SiteGrid

- **M28-2 (2026-11-29)**: `Place(id, 칸, 회전)` = 산 구역을 열린 빈 공간 칸에 짓기(빈 공간 타일 끔 · 팝 · `OnUnlocked`). 배치 화면 [적용]이 부른다.
[Site/SiteGrid.cs](../Scripts/Site/SiteGrid.cs)

- **역할**: 씬의 부지. 붙은 모듈 목록(`Entries`)과 열린 칸 집합을 관리한다.

- **동작**:

  - `Awake`: Build Site가 구운 시작 모듈들의 칸을 연다. 씬 목록에 없는 config 구역(씬을 구운 뒤 늘어난 `Store7~9`)은 빈 항목으로 더한다 (2026-12-12 — 없으면 `Place` · `Unlock`이 실패).

  - `Unlock(id)`: **같이 해금되는 묶음 전체**를 연다 — 묶음 안 어느 id를 넘겨도 같다. 모듈마다 config에서 배치를 찾아 만들고, 칸을 열고, 팝 연출 후 `OnUnlocked`를 보낸다(모듈마다 한 번). 새로 붙은 모듈이 없으면 false.

  - `IsWalkable(위치)` / `IsAreaWalkable(중심, 반지름)`: 열린 칸 안인지 (반지름은 네 모서리로 검사). `SetExtraWalkable(cells)`로 준 칸도 걸을 수 있다 (시작 전 빈 땅 · 입구).

  - 시작 순서(`StartSequence`, M16-5): `Park(id)` = 씬에 놓인 모듈을 꺼서 잠금(`Awake` 전에 불러야 칸이 안 열림) → 나중 `Unlock`은 새로 만들지 않고 그것을 켠다(손으로 고친 회전 등 유지). `OpenCell(cell)` = 모듈 없이 칸만 열고 `OnUnlocked("")`.

  - `IsCellOpen(cell)`: 칸 (열, 행)이 열렸나 (인접 확인용).

  - 빈 공간: `Unlock`이 붙일 모듈의 칸에 있는 `Empty` 모듈을 **끈다** (`SetActive(false)`, instance는 남아 해금된 것으로 침 → 바닥 충돌체가 빠져 네비메시에서도 빠짐). 빈 공간 칸에 놓이는 1칸 모듈은 처음 칸이 차 있으면 `TryFindEmptyCell`(가장 가까운 빈 공간)에 붙는다 — 발판 자리와 같은 규칙.

  - 칸 조회는 **모듈 실제 위치**로 한다 (재배치 뒤 config `row` · `column`과 다름): `WorldToCell`, `CellCenter(cell)`, `ModuleAt(cell)`(켜진 모듈 — 여러 칸 모듈은 차지한 칸 모두, M52-2), `Footprint(module)`(차지한 칸 RectInt, 회전 반영 · 홀수 크기만), `RestoreModule`은 여러 칸 모듈을 세이브 칸 대신 레이아웃 자리로(2026-12-15 버그), `IsEmptyTile(cell)`, `TryFindEmptyCell(preferred)`, `IdOf(module)`. `OpenedCells` = 열린 칸 전부 (`SiteWalls`가 씀).

  - `ApplyArrangement(모듈 → (칸, yaw))`: 자리나 방향이 바뀐 모듈만 옮기고 돌림 + 팝, 하나라도 바뀌면 `OnMoved`. `YawOf(module)` = Y 회전을 0 / 90 / 180 / 270으로 (M20-3).



#### SiteWalls

- **고침 (2026-12-15 사용자 '상 · 하차 벽이 불규칙하게 빔')**: `IsTruckSide`가 빈 바닥 칸 Content 아래 벽 오브젝트의 베이까지 세어, 칸 회전에 따라 칸 가운데 벽이 6m씩 엉뚱하게 비었다 → `IsModuleBay`(`PlacedObject` 안 베이는 뺌). 벽 오브젝트의 틈은 `WallDoor`만.

[Site/SiteWalls.cs](../Scripts/Site/SiteWalls.cs)
- **M53-7**: 변마다 `SegmentAroundDoors` — 같은 벽 줄 · 같은 바깥 방향의 `WallDoor` 폭(6m)만 비움(칸 경계에 걸쳐도 됨). `Update`가 `WallDoor.ConsumeDirty()`면 다시 세움. 옛 하차 · 상차 모듈 트럭 쪽 틈(`IsTruckSide`)은 상차 모듈이 남은 동안 그대로.

#### WallDoor

- **M56-2 (2026-12-16)**: 하차 · 상차 카탈로그 크기 8 × 8 → 8 × 12(벽 따라 6m = 문 폭), 프리팹은 그대로.
- **다시 바뀜 (2026-12-16 사용자, M54 팀원)**: `width` 다시 **6m**(입구 모델 폭 — 4m면 양옆 벽이 입구 기둥과 겹침). 대신 입구끼리 겹쳐 놓지 못하고 사이에 벽 한 칸(`ObjectPlacer.DoorGap` 1m).
- ~~**바뀜 (2026-12-15)**: `width` 6 → 4m(몸체 8칸 폭)~~ — 옛 기록.

[Site/WallDoor.cs](../Scripts/Site/WallDoor.cs) (M53-7)

- **역할**: 외곽 벽에 붙는 오브젝트(하차 · 상차)의 벽 문 — 이 자리(벽 줄 위) 가운데로 `width`(6m) 벽을 비움. 바깥 = 이 트랜스폼 −x.
- **동작**: static `All`, 켜고 끌 때 · `MarkDirty()`(배치 화면 끌기 끝 · 되돌리기) → `Dirty` → SiteWalls가 다음 프레임에 다시 세움.

- **역할**: 부지 바깥 벽 (M14-2). 열린 칸과 안 열린 칸 · 부지 밖 사이 변에만 1m 조각(`wall_s` 앞 · `wall_l` 뒤)을 이어 세우고 꼭짓점에 기둥(`pillar_s` · `pillar_L`). 앞 / 뒤 = 변 바깥 방향이 카메라 쪽이면 앞(낮은 벽). **바뀜** (2026-11-26, M22): **부지 맨 아래(남쪽) 변만 낮은 벽**, 나머지는 모두 높은 벽 — `IsBottomEdge` = 남쪽을 보는 변이고 그 열에 더 아래 **부지 칸**(잠긴 칸 포함, `SiteLayout.Modules`)이 없을 때 — 열린 칸만 보면 아래 칸이 잠겼을 때 중간 벽이 낮아짐 (2026-11-26 수정). **바뀜** (2026-12-01): `IsFrontEdge` — 화면 왼쪽 아래(남, 행 +1) **와 오른쪽 아래(동, 열 +1)** 맨 바깥 변 모두 낮은 벽 (카메라 yaw −45° 기준, 같은 '그 방향에 부지 칸 없음' 판정). 하차 · 상차장 트럭 쪽 변은 비우되, 주차장 모델(가운데 10m)이 못 덮는 **양 끝 조각 1개씩 + 끝 기둥은 높은 벽**(`wall_outside_L`)으로 메운다 (2026-12-01 사용자 — 틈). **바뀜** (2026-12-01, 사용자): 앞(남 · 동) 낮은 벽 · 기둥 높이 × `lowHeightScale` 0.55(wall_s 3.6m → 약 2m, `임시`) — 벽에 붙은 캐릭터 얼굴이 보이게. 위쪽 로컬 축만 줄인다(`ScaleAlong`, fbx는 로컬 z가 위). **바뀜** (2026-12-01, 사용자): 낮은 벽 = 지금 열린 구역의 남 · 동쪽 바깥 벽 전부(`IsFrontSide`, 단계와 상관없음) — 옛 `IsFrontEdge`(더 나가면 잠긴 부지 칸이 없을 때만)는 1단계부터 캐릭터를 가렸다. 창문(`window_outside`, 8m)은 높은 벽에만 — 낮은 벽 쪽 사무실은 `wall_outside_S` 조각. **바뀜** (2026-12-02, 사용자 — 벽 경계 빛 샘): ① 모든 조각 밑면을 바닥 타일 윗면(−0.4) 아래 `FloorTop` −0.42까지 늘림(`SinkBelowFloor`, 윗면 높이 그대로) — 밑면 y 0이 바닥보다 떠서 그 틈으로 건너편 바닥 가장자리가 보였다(밤 = 안 빛이 밖으로, 아침 · 파산 = 바깥 빛이 안으로) ② 창문 몸통 두께 0.6 → 벽 0.7m(× `WallDepth / WindowDepth`) + 중심을 벽 선에(`WindowInset` 1.8mm) — 벽 조각 끝면(팔레트 연두 칸)이 이음매에 세로 줄로 보였다. **바뀜** (2026-12-02 2차): 기둥(`pillar_s` · `pillar_L`)만 가로 · 세로 × `PillarGrow` 1.01 `임시` — 사장실 벽(두께 0.6) 늘림 조각 끝면이 기둥 면과 같은 평면이라 z-fighting.

- **동작**: `Start`와 `SiteGrid.OnUnlocked` · `OnMoved`(하차장 이동 · 회전, M20-3)마다 `Walls` 자식을 지우고 다시 세운다 → 해금되면 칸 사이 벽이 사라지고 새 테두리에 생긴다. 하차 · 상차장 모듈(`InboundBay` · `OutboundBay`)의 주차장 쪽(모듈 로컬 −x) 변은 비운다.

- **연결**: Build Site `AddWalls`가 `SiteGrid` 오브젝트에 붙이고 Prop fbx · `M_Prop` · `M_Wall`을 연결한다.

- **안쪽 면 그라데이션** (2026-11-23): 벽 조각만 `wallMaterial`(`M_Wall` = `APC/Flat` + `_WALL_GRADIENT` · `_WALL_CUTOUT`, 2026-12-05 전엔 `APC/WallCutout`), 기둥 · 창문은 `material`. `Start` · `OnValidate`(인스펙터 수정 즉시, Play 중 포함)에서 `gradientBottom`(**238, 219, 183** — 2026-12-07 사용자: 옛 그라데이션의 벽 가운데 높이 색, 옛 234, 198, 154) · `gradientTop`(242, 235, 204) · `gradientStart`(0m) · `gradientEnd`(6.8m, 2026-11-26 벽 2배)를 전역 `_WallGradientBottom` · `_WallGradientTop` · `_WallGradientStart` · `_WallGradientEnd`로 넘김 → 셰이더가 메시 로컬 +y 면(부지 안쪽)의 albedo를 Start 아래는 아래 색, End 위는 위 색, 사이는 높이에 비례해 섞음 (2026-11-24). 바깥 면 · 위 갈색 띠는 원래 색 — 띠는 높이 대신 **UV u < 0.2(`WALL_FACE_UV_MAX`) = 안쪽 면**으로 가린다 (M22, 2026-11-26: 새 `wall_outside_L/S`는 띠 높이가 3.696 · 1.552m로 달라 옛 `WALL_BAND_BOTTOM` 3.6955m 하나로 못 맞춤).

- **M22 모델 교체** (2026-11-26): `lowWall` = `wall_outside_S`(1.8m → 배율 2로 3.6m), `highWall` = `wall_outside_L`(8m), 기둥 `pillar_S/L`, 창문 `window_outside`(4m 폭) — fbx 가져오기 배율 2(상 · 하차 모듈 `truck_parking1`과 맞춤). `pieceLength` 1 → **2**(칸 10m = 5조각), `windowStarts` {2,6} → **{0,3}**(창문 2개 = 조각 0~1 · 3~4) `임시`.

- **바뀜** (2026-12-11 사용자): ~~외벽 모두 `Wall_L` + 칸 변 끝마다 기둥 `Pillar`, 남 · 동 낮은 벽~~ → **바뀜** (2026-12-11 (5) 사용자): 외벽 모두 **P4 `Wall`**(길이 1 · 두께 0.7 · 높이 2.5, 칸 경계에 가운데) — 필드 `wall`(옛 `highWall`, `FormerlySerializedAs`) · `corner`(P4 `Wall_curve` 1.65 × 1.65), 재질 `wallMaterial` = `M_P4Wall`. **낮은 벽 · 기둥 · 창문 없음** — `lowWall` · `lowPillar` · `highPillar` · `lowHeightScale` · `pieceLength` · `windowPrefab` · `windowStarts` · `IsFrontSide` 삭제. 변 구간마다 직선 조각 **하나를 길이만큼 늘림**(`Segment`, OfficeWalls.Row처럼). 변 끝 옆 칸이 닫혔으면 **볼록 모서리** → 그 끝을 `CornerReach` 1.3m 줄이고 `Wall_curve`(둥근 쪽 바깥, LookRotation(바깥 대각) + 135°)를 모서리마다 하나. 옆 칸이 열렸으면 일직선 · 오목 모서리 — 그대로(오목은 두 직선이 바깥 0.35 × 0.35에서 겹침). 뒤(북 · 서) 변 끝 모서리는 컷아웃 제외(`backCorners`). 트럭 쪽 변은 가운데 `ExitWidth` 6m만 비움. 조각 수: 5 × 5 부지 직선 28 · 모서리 4 → P4 `Wall` · `Wall_curve` fbx Read/Write를 켜(2026-12-11 (7)) `Merge`가 렌더러 2개로 합친다. Build Site `AddWalls`도 같게. 다른 테스트 씬(GameVertical · RenderingTest · TycoonTest)은 옛 `wall_outside_L`이 `wall`로 남고 창문 · 낮은 벽은 빠짐. **바뀜** (2026-12-11 (6) 사용자 — 색): `M_P4Wall` = APC/MatCap + `_WALL_GRADIENT` 끔(P4 벽 면 팔레트 u 0.17이 그라데이션 대상 u &lt; 0.2라 베이지로 덮였음). URP/Lit은 시도했다가 Play 중 어둡고(방향광 꺼짐) 컷아웃(`WallCutout.CutoutCopy`는 MatCap만)이 안 돼 되돌림. 하차 · 상차장 `Exit`도 `M_P4Wall`.

- **바뀜** (2026-12-12 사용자 — 서쪽 벽 윗면이 뚫림): 외벽 컷아웃 제외 = **북 · 서쪽 변**(`cutout = !back`, 전엔 북쪽만). 시점 회전 기준이라 `Quarter`가 바뀌면 다시 정한다.

- **주의**: 색은 `.linear`로 바꿔 넘긴다 — `Shader.SetGlobalColor`는 `Material.SetColor`와 달리 sRGB → 선형 변환을 안 해서, 그냥 넘기면 밝고 흐리게 나온다 (2026-11-24 측정으로 확인). 화면 색은 조명을 받아 바뀐다: 해가 비치는 북쪽 벽은 넣은 색과 거의 같고(파랑만 약 8 낮음), 동쪽 벽처럼 해 반대쪽은 어둡다.

- **여러 칸 방** (M52-2, 2026-12-15): 사무실 3 × 1(`Module_OfficeSuite`) — `IsOuterSide` = 그 변 바깥 칸(`Footprint` 둘레)이 **모두** 닫혀야 바깥 벽(일부만 열리면 방 벽 남김), `LinkTouchingSides`는 변 바깥 칸마다 `ModuleAt`으로 옆 방을 찾음.

- **방 판정** (2026-12-11 사용자): `IsRoom`(public) = `Walls/OfficeWall_side_N`이 있는 모듈 — 휴게실 포함, `ModulePanel.IsRoom`도 이걸 씀(**바뀜**: 옛 판정 = 계약 PC 있는 모듈). 같은 날 넣은 구역 노란 선(`BuildZoneLines`)은 사용자 요청으로 지움.
- **사무실 방 컷아웃** (M41-3, 2026-12-07 사용자): `MarkOfficeWalls`는 Build마다 열린 사무실 방과 그 `OfficeWall_` 조각(렌더러 · 변 비트 `PieceBits` · 모서리면 `CornerCollider_` 곡선 충돌체)을 모으고, `UpdateOfficeWalls`가 `LateUpdate` 맨 앞에서 **매 프레임** 카메라 → 플레이어 몸 점 `OfficeBodySamples` 4개(CharacterController 발 ~ 머리) 선분을 켜진 조각마다 시험 — 곧은 조각 = 렌더러 경계 상자 `IntersectRay`, 모서리 = 그 뒤 `OfficeCurveHit`(보이는 메시 로컬 좌표 그대로 충돌체 공간으로 옮겨 `Collider.Raycast` — 충돌체는 같은 곡선을 높이 3m로 줄인 것이라 보이는 벽 3.46m와 같은 판정). **반 이상(2점) 가려질 때만** 닿은 조각의 변 비트(cap = 그 변, 모서리 = 두 변, 문 = S)를 뚫음, 방 안 · 밖 구분 없음. 이어 `LinkTouchingSides` — 뚫는 변 너머 칸에 다른 사무실 방이 붙어 있으면 그 방의 마주 보는 변도 뚫음(맞닿은 두 겹 = 한 벽, 원래 컷만 보고 한 번 옮김). 비트가 바뀐 방만 `ShowOfficeWalls(…, cut)` → `WallCutout.Force`. **바뀜** (2026-12-07 사용자): 같은 날 오전의 낮은 벽(`OfficeLow_`)과 방별 비교(`OfficeMode`)는 삭제. 첫 컷아웃 판정(칸 테두리 직선 + 끝 1.5m 여유 + 몸 가운데 한 점)은 둥근 모서리 빈 자리 · 방 밖 연장선도 벽으로 쳐(사장실 동남 구석에서 안 가리는 사무실 벽 6조각이 뚫림) 실제 벽 모양 판정으로 바꿈.
- **방 밖 바닥 띠** (M42-6, 2026-12-08 사용자): `ShowOfficeWalls`가 `floor_{변들}` 이름 조각(`OfficeFloor_floor_X`, OfficeWalls `StripFloor`)을 그 변 모두가 바깥 벽일 때만 켜고, `basic_{변들}`(floor_basic)은 그 반대로 켠다 — 방이 바깥 벽까지 이어진 쪽만 사무실 바닥, 나머지 띠는 공장 바닥(걸어 다님).
- **방 안 늘 8 × 8** (2026-12-09 사용자): 변 하나가 바깥 벽이면(마주 보는 변은 아님) `ShowOfficeWalls`가 벽 조각 · `Blocker_` · `CornerCollider_` · `RoomLabel` 전부를 바깥 벽 쪽으로 `OfficeShift`(1m = 바닥 한 줄) 옮긴다 — 방이 바깥 벽(안쪽 면 5.65m)까지 늘어난 만큼 반대 변이 1줄 들어와 타일 8줄 유지(벽 안쪽 면 4.3m · 두께 0.7m). 바깥 벽 쪽으로 켜진 `cap_X_Y`는 끝을 그대로 두고 옮긴 만큼 줄임(`PlaceShifted`). 처음 자리는 `officeBase`에 기억해 컷이 바뀌어 다시 불려도 누적 안 됨. 바닥은 축마다 5구간(띠 W · E / S · N · 가장자리 줄 L · R / D · U · 안쪽 0) `floor_{x}{z}` / `basic_{x}{z}`를 `InRoom`으로 켬 — 안쪽 줄이 비면 공장 바닥. 마주 보는 두 변이 다 바깥 벽이면 그 축은 안 옮김(1칸 폭 부지 없음). 놓기 판정 · 밀어내기 · 알바 길찾기는 켜진 벽을 읽어 그대로 따라옴. 모듈의 `Content`(방 안 오브젝트 부모)도 같은 만큼 옮겨 8 × 8 배치가 그대로 따라감 — 세이브 `ObjectSave.position`은 Content 기준이라 늘 옮기기 전 8 × 8 자리(2026-12-09 사용자). **바뀜 (R4-4, 2026-12-18)**: 세이브는 월드 좌표(`PlacedObjectDto.world`) — 불러올 때 벽을 먼저 다시 세워(옮김 끝) Content 기준으로 되돌린다

- ~~**창문** (2026-11-19)~~: 2026-12-11 (5) 삭제.
- **방 모서리 둥근 바닥** (2026-12-11 (5) 사용자): `OfficeCurveFloor_corner_XY`(OfficeWalls)는 이름에 `corner_`가 있어 `ShowOfficeWalls`가 모서리 `Wall_curve`와 같은 규칙(두 변 모두 바깥 벽 아님)으로 켜고, `OfficeFloor_`로 시작하지 않아 `PlaceShifted`로 방과 같이 옮긴다 — 바깥 벽에 붙은 모서리는 평 타일만.
- **기둥 컷아웃 제외** (2026-12-01): 북 · 서쪽을 보는 변(트럭 쪽 빈 변 포함, `backCorners`)의 끝에 있는 기둥은 모서리까지 `WallCutout.Adopt`를 안 부르고 이름을 `BackPillar`로 바꿔 스캔(`pillar_` 이름)에서도 빠진다 — 플레이어를 가리지 않는데 흐려지던 것. 컷아웃 대상은 남 · 동쪽 변에만 붙은 기둥(남동 모서리 포함).

- **반투명** (2026-11-19, 값은 `WallFadeConfig`): 대상 = 벽 조각 + `WallFadeTarget` 렌더러(하차 · 상차 모듈 `Parking`). `CheckInterval`마다 카메라 → 플레이어 확인 높이(`CheckHeights`) 선이 경계(`HorizontalMargin` · `VerticalMargin` 넓힘, 플레이어 `IgnoreNear` 안은 무시)를 지나면 가림. 알파는 매 프레임 목표(`FadedAlpha` / 1)로 `FadeOut` · `FadeInDuration`에 맞춰 움직이고, 1 미만이 되면 재질을 `FadeMaterial`(`M_PropFade`)로 바꿔 MaterialPropertyBlock `_BaseColor` 알파로 칠함, 1이 되면 원래 재질 · 블록 되돌림. 설정이 없거나 꺼지면 모두 되돌림.

- **벽 합치기** (2026-12-05, 최적화 2차 D1): 반투명(`WallFadeConfig.Enabled`)이 꺼져 있으면 `Build` 끝에 `Merge()` — 조각을 (원래 재질, `renderingLayerMask`)별로 `Walls` 로컬 한 메시 `wall_merged_<재질>`로 합치고 원본 조각은 지운다(68 → 렌더러 9, 모습 같음). 컷아웃 기둥(`WallCutout.IsPillar`, 피벗 하나로 앞뒤 판정)과 읽을 수 없는 메시 · 재질 여러 개 · 2개 미만 묶음은 그대로. `_WALL_GRADIENT` 재질이면 uv1 = (조각 피벗에서 잰 높이, 2 + 원래 노멀 y) — 셰이더가 합친 벽도 조각처럼 그라데이션. 합친 렌더러는 `WallCutout.Adopt`(KeepLayerBit 아니면). 세울 때 잰 조각 경계 상자는 `PieceBounds`(`ObjectPlacer.Walls`가 씀). 벽 · 기둥 · 창문 fbx Read/Write 켬. `LateUpdate`는 반투명이 꺼져 있고 다 제자리면 바로 return(4.6).
- **주의**: 충돌체 없음 (걷는 범위는 `IsWalkable` · 네비메시). 재배치는 열린 칸이 안 바뀌어 다시 세우지 않는다. 합친 뒤 Play 중에 반투명을 켜면 합친 벽은 흐려지지 않는다(다시 세우면 안 합침). 허물어지는 연출은 아직. 반투명 대상은 모두 `M_Prop` 재질 기준(재질이 다른 오브젝트에 붙이면 반투명일 때 `M_PropFade` 모습이 됨).



#### WallFadeTarget

[Site/WallFadeTarget.cs](../Scripts/Site/WallFadeTarget.cs)

- **역할**: 플레이어를 가리면 벽처럼 반투명해질 오브젝트 표시 (2026-11-19). 자식 렌더러 전부가 대상, 스스로 `All`에 등록 → `SiteWalls`가 읽는다.

- **연결**: `Module_LotInbound(_M)` · `Module_LotOutbound(_M)`의 `Content/TruckDock/Parking`에 MCP로 붙임.



#### SiteBackground

- **2026-12-11**: 둘레 · 도로 줄 = `SiteLayout.StageBounds` 기준(위 도로 = 맨 윗줄 − 2, 아래 도로 = 맨 아랫줄 + 2). 옛 `size`(1행부터) 계산 삭제.
- **바뀜 (2026-12-15 사용자)**: 건물 밖 배경(나무 · 꽃 · 가로등 · 바닥)은 합치기 전 재질을 `(NoOutline)` 사본(외곽선 Mask · Hull 끔)으로 — `M_Prop`은 건물 안 소품과 같이 써서 자산은 그대로.
- **M28-1 (2026-11-29)**: 장 확장이 있으면 `Rebuild()`(시작 · 장 확장 · 구역 이동 `OnMoved`) — 지금 장 크기 둘레 `ringDepth` 3칸: 하차 · 상차 구역이 바깥을 보는 칸 = `parking`(같은 회전), 위 · 아래 두 번째 줄 = `road`(`roadTopYaw` 270 · `roadBottomYaw` 90), 나머지 = `grass`. 장이 없으면 옛 `SiteLayout.Background` 표.
- **디바운스 (2026-12-03)**: `OnUnlocked` · `OnMoved` · `SiteExpansion.Expand`는 `RequestRebuild()`(dirty)만 하고 `LateUpdate`에서 프레임당 한 번 `Rebuild()`. `Start`의 첫 배치는 즉시. `[DefaultExecutionOrder(-10)]` — 같은 프레임 `WallCutout.LateUpdate` 스캔보다 먼저 깔아야 새 `tree_*` · `street_lamp`가 컷아웃 재질로 바뀐다. 세이브 불러오기(5장 · 알바 112명, PC 에디터): 불러오기 프레임 11.1초 → 1.8초, 메시 메모리 최고 1,476MB → 192MB (한 프레임에 약 40번 다시 깔던 것).

[Site/SiteBackground.cs](../Scripts/Site/SiteBackground.cs)

- **역할**: 배경 모듈 (M14-7). `SiteLayout.background` 표(프리팹 · 행 · 열 · 회전)대로 부지 밖 칸에 장식을 `Start`에서 놓는다 (`Background` 자식).
- **바뀜 (2026-12-12, 최적화 3차 V1)**: `SimplifyForFar` 바닥 — 윗면이 한 팔레트 칸이 아닌 타일(차선 · 연석 `floor_road2~6`)은 판 1장 대신 `FloorTops.Of` 윗면 삼각형을 묶음에 넣는다. 전엔 이런 타일이 하나라도 있으면 도로 · 주차장 모듈이 통째로 원본(모듈 1개 6,096 · 7,814정점)이었다. 처리한 모듈은 `ModuleFloor.FarByBackground` = true.

- **연결**: Build Site가 `SiteGrid` 오브젝트에 붙인다. 지금 표 30칸 = 주차장 바닥 `Module_BgParking` × 3 — (4,1) 회전 0 · (2,5) 180 · (2,6) 90 (그 칸을 쓰는 하차 · 상차 모듈과 같은 회전) + 도로 `Module_BgRoad` × 17 + 잔디 `Module_BgGrass` × 10 (6 × 4 바깥 한 줄 + 안의 빈 칸 (1,4~6)). 프리팹은 `Prefabs/Modules/Background/`, 모두 `SiteModule` + `ModuleFloor`(인스펙터로 칠함). 행 · 열은 0 · 7까지 쓴다(부지 밖). 장식(2026-11-19): 잔디 `Decor`에 화분 2 · 나무 3(**바뀜** 2026-12-14: `tree_L` · `tree_s` ×2 → `Prop_4` `tree_p4_a/b/c` + `RandomScatter`로 칸마다 랜덤) · `tulip` ×3, 도로 `Decor`에 `street_lamp` — 잔디 칸은 표에서 칸마다 회전이 달라 반복이 덜 보임. 장식에 충돌체 없음.

- **주의**: 하차 · 상차 모듈은 문 · 지붕 · 기둥(`Content/TruckDock/Parking/TruckParking`)만 갖고 바닥은 여기서 깔린다 — 두 모듈이 한 주차 칸을 같이 써도 바닥이 안 겹친다. 충돌체 · 해금 없음.
- **배치 줄이기 (2026-12-01)**: 모듈은 `Background/Chunk_r_c`(3×3칸 묶음) 아래 놓이고, 묶음마다 머티리얼별로 합친 메시(`BgMerged_*`, 나무 · 가로등은 원본 이름)를 만든다(`ModuleFloor.Combine`). `CameraRig.ZoomedOut`이면 합친 메시, 아니면 원본 렌더러를 켠다(가까이선 원본이 컬링에 유리). 장식 fbx는 Read/Write가 켜져 있어야 합쳐진다. 합친 메시는 `WallCutout.Scan`보다 먼저 만들어져야 컷아웃 재질로 바뀐다(같은 Start/Rebuild 프레임).



- **먼 묶음 가볍게** (2026-12-05, 최적화 2차 V2 · V3, `SimplifyForFar`): 묶음을 합치기 전에 ① 모듈 바닥 타일이 전부 윗면 한 팔레트 칸이면 타일마다 윗면 판 1장(4정점)으로 `BgFloorFar_<재질>`을 만들어 멀리서만 켜고(타일 · `FloorArt_*`는 가까이서만), 아니면(도로 · 주차) 그 모듈 바닥은 늘 켠다 ② 꽃(`floor_tulip` · `daisy` · `floor_grass` 메시)은 합치기에서 빼고 가까이서만. 배경 바닥 정점 544,684 → 29,952(모듈 72 중 52). 멀리서 구운 그림자를 구우면 꽃은 다음 굽기까지 그림자 없음.

#### RandomScatter

[Site/RandomScatter.cs](../Scripts/Site/RandomScatter.cs)

- **역할**: 배경 모듈 장식(`targets`)을 칸마다 다르게 흩는다 (2026-12-14, 잔디 모듈 나무 3그루).
- **동작**: `Awake`에서 월드 위치로 시드 → x · z ±`range`(4.5m) 안, 서로 `minGap`(2.2m) 떨어진 자리(12번 시도) · 회전 0~360 · 크기 `scale`(0.85~1.15).
- **주의**: 같은 칸이면 `SiteBackground.Rebuild` 뒤에도 같은 자리. `Awake`가 `MergeChunks`보다 먼저라 줌아웃 합친 메시에도 반영. 다른 장식(튤립 · 꽃)과는 안 피한다.
- **바뀜 (2026-12-15 사용자)**: 잔디 모듈 나무 3그루 삭제(새 나무 에셋 예정) — 지금 이 컴포넌트를 쓰는 프리팹 없음, 새 나무에 다시 붙일 수 있게 스크립트는 남김.

#### RoomFloor
- **역할**: 방(사무실 · 사장실 · 인사 담당실 · 휴게실) 바닥 한 층 (2026-12-11 사용자). 방 프리팹 루트 자식 `RoomFloor`.
- **동작**: `Show(shift)` — 방(벽)이 바깥 벽 쪽으로 옮겨 간 방향(방 로컬, 축마다 −1 · 0 · +1)에 맞는 미리 구운 메시 9개 중 하나로 `MeshFilter.sharedMesh`만 바꾼다. 켜고 끄는 바닥 없음.
- **연결**: `SiteWalls.ShowOfficeWalls`가 부른다. 메시는 `OfficeWalls.BuildRoomFloor`(메뉴 `APC/Setup/Office Walls`)가 굽는다.
- **바뀜 (2026-12-12, 최적화 3차 V1)**: 줌아웃(`CameraRig.ZoomedOut`)이면 지금 방향 메시의 윗면만(`FloorTops.Of`)으로 바꾼다 — 1개 3,300 → 약 700정점. `Show`가 고른 메시는 `near`에 두고 `Apply`가 고른다.

#### FloorTops (2026-12-12)

[Site/FloorTops.cs](../Scripts/Site/FloorTops.cs)

- **역할**: 바닥 타일 메시에서 위를 보는 삼각형만 남긴 사본 (최적화 3차 V1) — 줌아웃 바닥용. 타일이 두께 있는 상자라 이어 깔면 옆면 · 밑면은 안 보이는데 정점의 약 80%.
- **동작**: `Of(mesh, up)` — 면 노멀 · up > 0.99인 삼각형만, UV · 정점 색 그대로, 노멀 = up. (메시, 위 축)마다 한 번 만들어 정적 캐시(Play 시작 때 비움). 못 읽거나 남는 게 없으면 null. 사본은 읽기 가능(SiteBackground가 정점을 읽음).
- **연결**: `SiteBackground.SimplifyForFar`(차선 타일) · `ModuleFloor`(사이트 모듈 멀리용) · `RoomFloor`.
- **주의**: 타일 윗면이 칸을 빈틈 없이 덮는다는 전제(지금 타일 9종 모두 윗면 넓이 = 1칸). 옆면이 보이던 곳(주차장 인도 줄무늬)은 줌아웃에서 안 보인다.
- **추가 (2026-12-12, 최적화 3차 M6)**: `CullHidden(mesh, parts)` — 합친 바닥(읽기 가능, `CombineMeshes` 바로 뒤)에서 밑면 · 같은 묶음 다른 타일 몸통(바닥 ~ 가장 낮은 윗면)에 묻힌 옆면을 빼고, 위치 · 노멀 · 색 · uv0만 남긴다(탄젠트 · uv3 버림, `Clear(false)`로 레이아웃까지). 1m 칸 해시로 이웃 타일을 찾는다. 연석처럼 높이가 다른 이웃 쪽 · 모듈 가장자리 옆면은 남는다. 바닥 재질이 탄젠트 · 외곽선(uv3)을 쓰게 되면 여기도 바꿔야 한다. 불러올 때 1회 약 0.32초(에디터).

#### FloorChecker (2026-12-15)

- **2026-12-16**: `Floor_store` 타일마다 네 변 안쪽에 반 굵기 띠를 모아 `FloorLines` 메시 하나(모듈 아래, 그림자 · 외곽선 없음, 색 = 체크 칸 × 0.72 `임시`) — 칸 구분 선.
[Site/FloorChecker.cs](../Scripts/Site/FloorChecker.cs)

- **역할**: 사무실 밖 모듈 바닥을 체크무늬로 — 4줄마다 3줄은 `Floor_store` / `Floor_store2`(`M_P4_Bright`, 팔레트 명도 ×1.2 · 채도 그대로 — 12-15 채도 ×2에서 바뀜) 번갈아, 1줄은 `Floor_store`만. `Game.unity`의 `Site`에 붙어 있다 (12-15 `Game_duple` 실험 씬을 Game에 합치고 Game_duple 삭제).
- **동작**: Awake에서 `ModuleFloor.BeforeCombine`을 걸고, 모듈마다 합치기 직전 P4 `Floor_store` 타일만 월드 1m 격자(칸 = floor(x), 줄 = floor(z)) 기준으로 바꾼다. 방(FloorArt 꺼짐) · 배경 풀밭 · 도로 · 주차장은 그대로.
- **주의**: 실행 중에만 보인다(에디터 씬 뷰는 원래 타일). `DefaultExecutionOrder(-1000)`로 씬 모듈 Awake보다 먼저 건다.

#### ModuleFloor

[Site/ModuleFloor.cs](../Scripts/Site/ModuleFloor.cs)

- **역할**: 모듈 바닥 타일 데이터 (M14-2): 2m 칸마다 타일 fbx + 회전. 모듈 루트에 붙는다. 실행 중엔 `Awake`에서 `FloorArt` 타일 그림자(Cast Shadows)만 끈다 — 평평해서 안 보이는데 그림자 패스 드로우만 수천 개라서 (2026-11-24).
- **바뀜 (2026-12-15 사용자)**: 바닥 타일 명도 배율 없앰(×1.3 → ×1.1 → 원래로, 사용자). 옛 메모: ×1.1 (12-15 ×1.3 → ×1.1, 1.3은 낮 풀밭이 노랗게 바래 보임) — 합치기 전 `FloorArt` 렌더러 재질을 `Bright(재질)` 사본(`_BaseColor` × `Brightness`, 재질마다 하나)으로 바꾼다. 재질 자산(M_P4 · M_PropFloor)은 소품과 같이 써서 자산은 그대로. `RoomFloor`도 같은 사본. 배경 모듈 바닥도 포함.

- **연결**: 칠하기 · 깔기는 에디터 `ModuleFloorEditor`(인스펙터 팔레트 + 칸 격자) → 자식 `FloorArt`에 저장. 사용법은 TechStack `Add Module Floor`. `Combine(root, prefix, keepApart, made, mergedOut, sourcesOut)`는 `SiteBackground`도 쓴다(2026-12-01). 만든 메시는 `OnDestroy`에서 지운다. **바뀜** (2026-12-05, 최적화 2차 M1): 합친 메시는 `UploadMeshData(true)`로 CPU 사본을 버린다 — 합친 것을 다시 읽거나 합칠 수 없다(`BakedShadows`는 `DrawRenderer`라 괜찮음).
- **바뀜 (2026-12-12, 최적화 3차 V1)**: `Start`에서 원본 타일마다 `FloorTops.Of` 윗면을 재질별로 합친 `FloorFar_*`(꺼진 채, `FloorArt` 자식)를 만들고 `CameraRig.ZoomedOut`에 따라 합친 바닥(`near`) ↔ 멀리용(`far`)을 바꾼다 — 사이트 모듈 1개 2,880 → 576정점. 배경 모듈은 `FarByBackground`(SiteBackground가 켬)라 안 만든다. 못 바꾸는 타일이 하나라도 있거나 `FloorArt`가 꺼진 모듈(방)은 그대로.
- **바뀜 (2026-12-12, 최적화 3차 M6)**: `Combine`이 `prefix == ArtName`(바닥 타일)이면 합친 뒤 `FloorTops.CullHidden` — 합친 바닥 정점 85.7만 → 38.5만, 메시 메모리 108 → 29MB. 배경 장식(`BgMerged`)은 그대로.
- **주의** (2026-12-02, 사용자): 모듈 프리팹 24개(배경 포함) `FloorArt` 로컬 y = `ModuleFloorEditor.ArtY`(**−0.02**) · 가장 많은 타일 윗면 = FloorArt 로컬 0 → 바닥 윗면 −0.02(도로 연석 +0.04). **바뀜**: 옛 −0.1 + 타일 두께 상수 오류(0.6, 실제 0.3)로 윗면이 −0.4라 오브젝트가 떠 보였음. `Rebuild`가 깔고 나서 `LevelMostCommonTop`으로 윗면을 맞춘다(사무실 `Floor`는 0.2m라 바닥면 기준이면 0.1 낮았음). `SiteWalls.FloorTop` · `OfficeWalls.FloorY` = −0.04.

  - 재배치(M12-2, GDD 4.4): `ApplyArrangement(모듈 → 칸)` — 보관 · 반품 · 빈 공간 모듈의 자리 맞바꿈이라 열린 칸은 그대로. 모듈 **통째로** 옮기므로 선반 · 상자 · 작업 지점이 같이 간다. 옮긴 모듈은 팝 연출, `OnMoved`(네비메시 · 알바 · 발판이 구독).

- **주의**: 타일을 Static(정적 배칭)으로 두지 않는다 — 재배치로 모듈이 움직여도 타일이 제자리에 남는다.

- **타일 합치기** (2026-11-26, `CombineTiles`): `Awake`에서 `FloorArt` 타일(서브메시 1개)을 머티리얼별로 한 메시 `FloorArt_<재질>`(FloorArt 자식, 로컬 좌표 — 재배치 · 팝 연출을 따라감)로 합치고 원래 렌더러는 끈다. 읽을 수 없는 메시는 건너뛰므로 바닥 fbx 30개(`Art/Model/Prop/*floor*`)는 **Read/Write 켬**. TycoonTest(모듈 64): 렌더러 4277 → 1536, 배치 1066 → 689(에디터, 같은 화면). 새 바닥 fbx도 Read/Write를 켜야 합쳐진다.

- **주의**: `Unlock`은 레벨 · 인접 조건을 확인하지 않는다. 그 조건은 `SiteUnlocker`가 확인한다 (디버그 메뉴는 조건 없이 연다). 재배치는 1칸 모듈만 가정한다.



#### SiteExpansion

- **바뀜 (M55-1, 2026-12-16)**: 구역 · 지게차 사기 삭제(`Buy` · `BuyForklift` · `CanBuyForklift` · `ForkliftZoneId` · `ForkliftCost` · `ForkliftMax` · `forkliftMax`). 남은 것 = 장 확장, 구역 보관함(`owned` · `Owns` · `Inventory` — [배치]에서 뺀 구역), `startOwned`(빈 배열), `Forklifts` = 놓인 지게차 오브젝트 수. `EconomyConfig.forkliftCost`는 밸런스 CSV 연결이라 남김(값은 오브젝트 카탈로그 `Forklift` 가격을 씀).

- **M53-4 (2026-12-15)**: `Forklifts` = `ForkliftYard.Count`(놓인 지게차 주차 오브젝트), `CanBuyForklift` 늘 false · `BuyForklift` 무시([구역] 탭 지게차 줄은 M54에서 탭과 함께 삭제), `Restore`는 대수를 안 덮음. 씬 `startOwned` = In1 · Out1(Store1 삭제 — 선반은 카탈로그 `ShelfBrown` 시작 1개).
- **2026-12-11**: 위로 넓어지므로 `ShiftEdgeLots`는 오른쪽만(아래 · 남 270 분기 삭제), `OpenCells` 범위 = `StageBounds(마지막 장)` ± 1.
- **M46-3 (2026-12-11)**: `startOwned`(기본 In1 · Store1 · Out1) = 새 게임에 산 것으로 보관함에(세이브를 불러오면 `Restore`가 덮음). 씬 시작 구역은 사장실 하나(아래 가운데).

- **넓어진 칸 보여 주기 (2026-12-08)**: 발판 `Purchased` → `ExpandAndReveal` = `Expand` 앞뒤 열린 칸(`SiteGrid.IsCellOpen`) 차이 → `Reveal` 코루틴: 새 칸마다 바닥 위 사각형(메시 하나, `M_BeltOverlay` 복사본 알파 깜빡임) + `GameManager.OpenPopup` · `CameraRig.Spotlight`(튜토리얼과 같은 방식) → `revealHold`초 또는 탭 → `EndSpotlight` · `ClosePopup` → 빛 0.6초 사라짐. 인스펙터 `새 칸 보여 주기`(색 · 줌 · 이동 · 보여 주는 시간). 불러오기(`Restore`) · 디버그는 `Expand`를 바로 불러 안 보여 줌.
- **M31-5 (2026-11-30)**: `MovePadToPiggy()` — 오브젝트 배치 [적용] 뒤 장 확장 발판을 저금통 앞(`padOffset`을 저금통 회전만큼 돌려)으로 다시 놓는다. **바뀜** (2026-12-02): 발판이 있는 동안 `Update`가 매 프레임 부름(저금통은 캐시) — 사장실 모듈 이동 · 회전 때 저금통이 `OnMoved`보다 늦게 자리 잡아 어긋났음. 처음 놓을 때(`SpawnPad`)도 같은 식 (옛: 회전 안 한 `padOffset`이라 회전 270 방에서 옆으로 감).
- **최적화 2차 4.6 (2026-12-05)**: `Update`는 누적 번 돈 · 장 · 준비 상태가 바뀔 때만 발판 이름 글자를 다시 만든다(전엔 매 프레임 문자열). `MovePadToPiggy`는 그대로 매 프레임.
- **2026-12-15**: 지게차 값 = `EconomyConfig.ForkliftCost`(씬 필드에서 옮김).
- **구역 구매 (M28-2)**: `Catalog`(시작 세트 · 빈 공간이 아닌 배치 = PPT 레벨표 항목) · `Owns` · `Inventory()`(샀지만 안 놓은 것) · `Buy(id)`(레벨 · 한 번 · `TrySpend`) · `NotifyPlaced` · `OnShopChanged`. 산 상태는 이 컴포넌트의 `owned`(저장 없음).
[Site/SiteExpansion.cs](../Scripts/Site/SiteExpansion.cs)

- **역할**: 장 확장 (M28-1, 2026-11-29, 기획 발표 PPT 지역 1). SiteGrid 오브젝트에 붙는다. `SiteLayout.Stages`(1장 3×3 → 4×3 → 4×4 → 5×4 → 5×5, 장마다 누적 금액 · 확장 비용 `임시`).

- **동작**: 사무실 저금통(`PiggyBankView`) 옆(`padOffset`)에 장 확장 발판(`ExpansionPad`, 배치 id 없음) — 누적 번 돈(`LevelProgress.TotalXp`) ≥ `earnedRequired`가 되기 전엔 **잠김**(`FinishGate`, M46-1 — 옛 미리 넣기 · 99% 대기 삭제), 이름에 `누적 ₩a / ₩b`. 다 되면 `Expand()`: 장 +1 → `LevelProgress.ReachLevel(장)`(레벨 = 장) → 그 장의 빈 공간 칸(배치 `stage`) `Unlock` → 넓어진 쪽 옛 가장자리에서 바깥을 보던 하차 · 상차 구역(회전 180 동 · 270 남)을 새 가장자리 빈 칸과 맞바꿈(`ApplyArrangement`) → `SiteBackground.RequestRebuild`(프레임 끝 한 번) → 다음 발판. `Stage`(R3) · `IsMaxStage` · `NextStage` · `Pad` · `EarnedReady`. 디버그 CHEAT `Expand → stage N`.



#### SiteUnlocker

- **M28-1 (2026-11-29)**: 장 확장이 있으면 발판은 **이미 열린 빈 공간 칸에 놓이는 구역만**(잠긴 칸 · 울타리 없음), 빈 공간 배치 자체는 제외(장 확장이 연다). 구역 구매 · HUD 배치(M28-2) 전까지 레벨 발판으로 남김.

[Site/SiteUnlocker.cs](../Scripts/Site/SiteUnlocker.cs)

- **역할**: 해금 발판으로 부지 확장 (SiteGrid 오브젝트, GDD 9.2 · 9.3). 레벨 자동 해금은 없다 (2026-11-14).

- **동작**: 레벨 · 해금(`OnUnlocked`) · 재배치(`OnMoved`)마다 `Refresh`. 열린 칸과 맞닿은 잠긴 대표 배치를 모아 (섬 금지) 아래 둘을 정한다 (M13-8, 같은 레벨 여러 개 동시).

  - ① 울타리: **잠긴 칸이 있는** 배치 중 레벨이 된 것 + 다음 해금 레벨(현재보다 높은 것 중 가장 낮은 레벨) 것 **모두**. 배치마다 칸마다 `ConstructionFence`를 팝으로 놓고, 표지는 배치마다 한 곳. 빈 공간 칸 모듈은 울타리 없음.

  - ② 발판: `unlockLevel`이 된 배치(빈 공간 칸 모듈 포함) **모두**에 `ExpansionPad`(배치 id별 사전). 칸이 모두 열려 있으면(빈 공간 칸 모듈) **그 칸 중앙**, 차 있으면 가장 가까운 빈 공간 중앙 (`SiteGrid.TryFindEmptyCell`). 이미 놓인 빈 공간 발판은 재배치로 칸이 차면 가장 가까운 빈 공간으로 옮긴다 (채운 돈 유지, 빈 공간이 없으면 숨김). 잠긴 칸이면 맞닿은 열린 칸(host)의 경계 안쪽 (위 · 왼 · 오른 · 아래 host 순, 다른 존 · 선반과 겹치지 않는 자리). 안 지은 이전 레벨 발판도 남는다.

- **연결**: `fencePrefab`(`Assets/Prefabs/ConstructionFence.prefab`), `padPrefab`(`Assets/Prefabs/ExpansionPad.prefab`), `SiteLayout`의 `unlockLevel` · `cost`.

- **주의**: 해금된 배치의 발판 · 울타리는 지운다. 빈 공간 칸 발판 둘이 같은 빈 칸을 고르면 겹친다 (재배치로 빈 칸이 모자랄 때만, shortcut).



#### ObjectInventory

[Site/ObjectInventory.cs](../Scripts/Site/ObjectInventory.cs)

- **M56-4 (2026-12-16)**: `PriceOf(definition | id)` = `price × priceRate^(가진 수 − startCount)` 반올림, 같은 `priceGroup`(상차장 4색 = `Load`)은 가진 수 · 무료 수를 합쳐 셈. `priceRate` ≤ 1이면 고정. `CanBuy` · `Buy` · 상점 카드 값 · 열림 안내 돈 조건(`ObjectPrice` · `ShelfPrice` · `LoadPrice`)이 이걸 씀. 카탈로그 새 칸 `priceRate` · `priceGroup`, `Price.csv`에 `priceRate` 열
- **M46-10 (2026-12-11)**: `MaxOf(definition)` = 지금 레벨의 `ObjectDefinition.maxPerLevel`(없으면 `maxCount`), `OwnedForLimit` = 같은 `limitGroup` 합(선반 4색 = `Shelf`). `CanBuy` · 상점 카드 `가진 개수 n/최대`가 이 둘을 씀
- **역할**: 오브젝트 보관함 (M31-3, 2026-11-30, GDD 19b). 산 · 배치에서 뺀 오브젝트를 **종류 + 단계별 개수**로 든다(칸 제한 없음 · 판매 없음). `GameManager.Objects`(MonoBehaviour 아님, `Wallet`처럼). 새 게임은 카탈로그 `startCount`만큼 들고 시작(M56-11: 하차장 · 갈색 상차장 1 · 갈색 선반 4 · 소파 · 자판기 · 쓰레기통 1) — 세이브를 불러오면 `Import`가 덮음.

- **동작**: `Count(id, 단계)` · `CountAll(id)` · `Owned(id)` = 보관함 + 놓인 것(`PlacedObject.CountPlaced`). `CanBuy(id)` → `BuyBlock`(None · Unknown · Locked 해금 레벨 · Max 최대 개수 · NoMoney). `Buy(id)` = 돈 내고 +1(1단계). `Add(id, 단계)` · `Take(id, 단계)`(배치에서 뺌 · 놓음). `Entries()` = 0개 아닌 (정의 · 단계 · 개수). `Changed`(R3). `Export()` · `Import(StoredObjectDto[])`(목록에 없는 id는 버림) — 세이브(M31-9)용.

- **주의**: 게임 중 메모리만 — 지금 게임 세이브 없음. 처음엔 비어 있고, 시작 구역에 깔린 오브젝트는 '놓인 것'.

#### PlacedObject

[Site/PlacedObject.cs](../Scripts/Site/PlacedObject.cs)

- **역할**: 부지에 놓인 오브젝트 표시 (M31-3). `Assets/Prefabs/Objects/*` 23종 뿌리에 붙어 `ObjectCatalog` id를 든다. 켜져 있는 동안 static `All`에 등록, `CountPlaced(id)`. `Stage` = 선반이면 `Shelf.Stage`, 아니면 1.

#### ExpansionPad

- **M28-1**: `FinishGate`(돈을 넣어도 되나, null = 늘) — 거짓이면 발판이 잠김(`CanProgress`, M46-1 — 옛 99.9% 멈춤 삭제). `Retitle(글자)`(`PurchasePad.SetTitle`).

[Site/ExpansionPad.cs](../Scripts/Site/ExpansionPad.cs)

- **역할**: 모듈 해금 발판 (`PurchasePad`, GDD 9.2). 겉모습 = 중첩 프리팹 `Prefabs/UnlockBox_`(바닥에 눕힌 월드 캔버스: `Fill` 아래→위 게이지 = `GaugeRingView.fill`, `Frame`, 돈 아이콘, `CostText` = 남은 금액) + 모듈 이름(`NameLabel`). 바닥판(`floor`) 없음 (M16-6). 캔버스에 `GraphicRaycaster` 없음 · `raycastTarget` 끔 — 화면 터치를 막지 않게.

- **동작**: `Setup(placementId, 이름, 비용)`. 다 내면 `SiteGrid.Unlock(placementId)`(id가 비면 안 함) → `Purchased` 이벤트 → XP +3(`RewardXp` false면 없음) → 사라짐.

- **연결**: `SiteUnlocker` · `StartSequence`가 만든다. 프리팹은 `StandardModules.ExpansionPadPrefab()` (M5에 있다가 v0.3에서 지웠던 것을 M11-3 때 되살림).



#### StartSequence

- **M28-1 (2026-11-29)**: Game 씬에서 **뺌** — 시작 세트(사무실 · 하차 1 · 스캔 · 보관 · 상차 1)가 깔린 채 시작. 컴포넌트가 없으면 `OfficeBuilt` · `TrucksOpen`이 처음부터 true. 스크립트는 남김(시험 씬). 아래는 옛 설명.
- **M45-3 (2026-12-10)**: 단계에서 분류 구역 뺌 — 건물 → 하차 1 → 보관 → 상차 1 → 사무실 (`TruckStep` 3).
- **M29-1 (2026-12-01)**: 정적 `HoldForTutorial`(`OfficeBuilt` · `TrucksOpen` false — 튜토리얼 구간 규칙을 빌려 씀: 첫 트럭만 · 튜토리얼 트럭 상자 5 · 파트 0) · `OpenTrucks` · `ReleaseTutorial`(true + `PartService.BeginFirstPart`). `TutorialGuide`가 부른다. 이제 Game 씬은 사무실 3방만 깔림 — 하차 1 · 스캔 · 보관 1 · 상차 1은 구역 상점 항목(Lv.1 ₩10 `임시`), 그 칸은 `Empty_R1C2 · R2C2 · R2C3 · R3C2`. **바뀜 (2026-12-02)**: 튜토리얼 끔(`TutorialGuide.runOnStart` false) → Game 씬은 다시 4구역을 지은 채(SiteLayout 시작 구역) + `Module_Store1/Content`에 갈 · 초 · 파 선반. `HoldForTutorial`은 안 불림.

[Site/StartSequence.cs](../Scripts/Site/StartSequence.cs)

- **역할**: 시작 — 빈 땅에서 건물 세우기 (GDD 9.6, M16-5). SiteGrid 오브젝트에 붙는다. 없거나 꺼져 있으면 옛 Lv.1 시작.

- **동작**:

  - `Awake`(실행 순서 −950, SiteGrid보다 먼저): 시작 모듈(`isStartArea`)을 모두 `SiteGrid.Park`, 걷기 = 13칸 + 입구 칸(`entranceCell` (0,2)), `Wallet.DirectToCash` 켬, `OfficeBuilt` · `TrucksOpen` = false.

  - `Start`: 플레이어를 입구 칸으로(원래 자리는 기억), 13칸 바깥 둘레에 `ConstructionFence`(안쪽 · 입구 변 조각 · 표지 끔), 13칸에 빈 공간 타일 자리표시 + 입구 칸 보이지 않는 바닥 → 첫 발판.

  - 발판 차례(`ExpansionPad`, XP 없음, 비용 `EconomyConfig.StartBuildCost(i)`): 건물(입구 안쪽) → `In1` → `Scan` → `Store1`(M33-3, 옛 `StoreA1`) → `Out1`(→ `TrucksOpen`) → `Office`(→ 끝).

  - 건물: 울타리 걷고 플레이어 칸부터 가까운 순서로 `buildDuration`(1초) 동안 칸을 연다 — 쓰레기장 · 빈 공간은 `Unlock`, 나머지 넷은 자리표시 그대로 `OpenCell`. 모듈이 붙으면 그 칸 자리표시를 지운다.

  - 끝(`Finish`): `OfficeBuilt` true, 저금통으로 되돌림, `PartService.BeginFirstPart`, `SiteUnlocker.Refresh`(레벨 건설 타일).

  - `Skip()`: 디버그 `Skip start` — 남은 모듈 다 붙이고 플레이어 원래 자리 → `Finish`.

- **연결**: 발판 · 울타리 프리팹은 `SiteUnlocker.PadPrefab` · `FencePrefab`. `OfficeBuilt`를 `SiteUnlocker.Refresh` · `PartService` · `TutorialGuide`가, `TrucksOpen`을 `InboundQueue`가 본다.

- **주의**: 부지 땅(`Ground`)은 y −1.79라 모듈 바닥 충돌체 없이는 떨어진다 — 그래서 자리표시 바닥 · 입구 바닥. 정적 플래그(`OfficeBuilt` 등)는 컴포넌트가 없으면 true.



#### ConstructionFence

[Site/ConstructionFence.cs](../Scripts/Site/ConstructionFence.cs)

- **역할**: 다음 해금 칸을 두르는 공사장 가설 울타리 (칸 1개). `SetLevel(level, showLabel)` → 표지 `잠금해제 : LV N`. 충돌체 없음 (칸 판정으로 막힘).



#### ~~SiteNavMesh~~ (2026-11-26 삭제)

- 알바가 A*만 쓰게 되어 지웠다 (해금마다 부지 전체 네비메시 동기 굽기 약 23ms). Site 루트 `NavMeshSurface`는 길찾기 비교 측정(`NavBenchmark`)이 직접 굽도록 남겼다. 선반의 `NavMeshObstacle` · `NavMeshModifier`도 그대로(게임에선 쓰지 않음).



#### SiteNavGrid

[Site/SiteNavGrid.cs](../Scripts/Site/SiteNavGrid.cs)

- **역할**: 게임 → A* 코어 어댑터 (2026-11-24, 측정용 · 알파 후보). `SiteGrid` 열린 칸 = 방, Site 아래 충돌체 = 장애물(`INavObstacleSource`).

- **동작**: 만들 때 열린 칸 범위로 격자를 잡고 전체 굽기(`BuildMs`). 방 (rx, rz) = (열 − 최소 열, 최대 행 − 행). `Collect` = `OverlapBox`(높이 띠, 트리거 제외) → 위가 수직인 BoxCollider는 회전 상자, 나머지는 경계 상자.

- **주의**: 게임에는 아직 안 붙임(알바는 NavMesh). 격자 범위는 만들 때 열린 칸 기준 — 범위 밖 해금은 다시 만들어야 한다.



### 4.8b Navigation — 방 단위 2층 A* (2026-11-24)

어셈블리 `APC.Navigation` (`Assets/Scripts/Navigation/`). 게임 코드를 모르고 장애물은 `NavBox` 목록으로만 받는다 — 알파로 그대로 옮길 단위. 설계 [docs/superpowers/specs/2026-11-24-astar-nav-benchmark-design.md](../../docs/superpowers/specs/2026-11-24-astar-nav-benchmark-design.md).



#### NavGrid · NavBox · INavObstacleSource

- **역할**: 0.5m 격자(방 = 20 × 20칸, 타일 = 4 × 4칸), 방 열림 표시, 칠하기(`Rasterize` — 키운 상자가 칸 중심을 덮으면 막힘, 바뀐 칸 수 · 테두리 변경 여부), 가까운 칸 붙이기, 시야 검사(꼭짓점을 지나면 양옆 칸도 검사). `NavBox` = XZ 회전 상자.



#### GridAStar · IntMinHeap

- **역할**: 사각형 범위 A* (8방향, 곧은 10 · 대각선 14, 모서리 자르기 금지). 방 안 길 · 한 장 격자 비교용. 버퍼 재사용(호출마다 할당 없음).



#### RoomGates

- **역할**: 방 변마다 이어진 열린 구간의 가운데에 문 한 쌍, 문마다 방 안 다익스트라 지도(거리 · 문 쪽 방향). 노드 = 방 × MaxGatesPerRoom + 문.

- **주의**: `RebuildRoom`은 공유 변 문이 바뀐 이웃도 다시 만들고 **모든 방의 건너편 문 번호를 다시 잇는다** (이웃 문 번호가 바뀌면 두 칸 떨어진 방도 틀어짐 — 2026-11-24 자기 검사로 잡음).



#### RoomPathfinder

- **역할**: 같은 방이면 방 안 A*, 아니면 문 그래프 A* + 문 지도를 따라 칸 길 → 보이는 가장 먼 칸으로 건너뛰는 직선 펴기 → 웨이포인트. `FindPathFlat` = 한 장 격자(비교용). 마커 `Nav.Path`.

- **주의**: 문이 변 가운데 하나라 대각선 길은 한 장 격자보다 길 수 있음 (TycoonTest 1000쌍 평균 1.05 · 최대 1.41배).



#### NavWorld

- **역할**: 격자 + 문 + 길찾기 + 다시 굽기 범위. `RebuildAll` · `RebuildRoom`(그 방 칸만 칠함 — 키운 장애물이 이웃에 걸치면 이웃도 따로) · `RebuildTiles`(걸친 2m 타일만, 테두리가 바뀌면 방별처럼) · `SetRoomOpen`(해금). `ChangedRooms` · `LastMapsBuilt`. 마커 `Nav.Bake`.



#### NavCrowd

- **역할**: 알바 이동 — 모든 알바를 한 `Tick`에서, 웨이포인트를 일정 속도로, 회피 · 가속 없음. `PathTouchesRooms` = 다시 구운 방을 지나는 알바만 다시 길찾기. 마커 `Nav.Move`.



#### NavMarkers · NavSelfTest

- **역할**: Profiler 마커 이름. 자기 검사(테스트 프레임워크 대신) `NavSelfTest.Run()` → "OK 32" — MCP `execute_code`로 실행.



### 4.8c Rules — 순수 계산 (2026-12-18, R1-2)

어셈블리 `APC.Rules` (`Assets/Scripts/Rules/`, `noEngineReferences`). 게임 클래스는 값을 넘겨 부르기만 한다 — 결과는 옮기기 전과 같아야 한다(R0-3 기준선).

#### Ports (R5, 2026-12-21)

[Rules/Ports/](../Scripts/Rules/Ports/)

- **역할**: Services 층이 구현하는 인터페이스 — `ISaveStore`(로컬 세이브 · 서버 올리기 · 지우기 · `ServerSaveNewer`) · `IServerClock`(`IsReady` · 서버 시각) · `IMetrics`(+ `MetricEvents` 이름) · `IAds`(보상형 광고 · 1일 1회 구제).
- **연결**: 구현 `Server/ServerService` · `Server/Metrics` · `Ads/AdService`, 등록 `App/ProjectLifetimeScope`. 받는 곳 `GameSave` · `LevelProgress` · `StaffService` · `PartService` · `GameServerClock` · `GameManager` · `StorageRepair` · UI 팝업 3 · `TutorialGuide`.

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

### 4.9 UI



#### UiBootstrap

[UI/UiBootstrap.cs](../Scripts/UI/UiBootstrap.cs)

- **역할**: HUD 초기화. `HUD Canvas`에 붙는다. 씬에는 HUD 자식 UI를 모두 **꺼진 채** 저장하고(Build Site), 실행하면 이것이 차례대로 켜서 각 UI의 `Awake`가 초기 상태를 잡게 한다. 켜 둔 채 저장된 팝업 딤이 클릭을 가로채는 일을 막는다.

- **동작**: `[DefaultExecutionOrder(-900)]`. `Awake`에서 자식을 모두 끈 뒤 순서대로 다시 켠다. 팝업의 `Instance`는 다른 스크립트의 `Start` 전에 등록된다.

- **주의**: 팝업은 루트가 켜진 뒤 `Awake`에서 자기 `body`를 숨긴다 (4.9 팝업 규칙 그대로).



#### ScreenLayout

[UI/ScreenLayout.cs](../Scripts/UI/ScreenLayout.cs)

- **역할**: 화면 방향 플래그 (static, M21-1 2026-11-26). 세로 = `Screen.height > Screen.width`. 가로 · 세로 판정은 여기 한 곳 — 씬은 `Game` 하나로 양쪽을 쓴다 (GDD 1.2).

- **동작**: `BeforeSceneLoad`에 숨은 오브젝트 `ScreenLayout`(DontDestroyOnLoad, 실행 순서 −1000)을 만들어 매 프레임 가장 먼저 화면 크기를 본다. `IsPortrait`(R3 `ReadOnlyReactiveProperty<bool>`)는 방향이 바뀔 때만 알리고, `Portrait`는 지금 값. Domain Reload를 꺼도 Play마다 새로 만든다.

- **연결**: `OrientationCanvasScaler` · `OrientationRect`가 구독, `ContractPopup`(`LateUpdate`) · `TutorialGuide`(`Update`)는 `Portrait`를 읽어 자기 배치와 다르면 다시 잡는다.

- **주의**: −1000 순서라 구독한 스케일러가 CanvasScaler(0)보다 먼저 기준 해상도를 바꾼다. 캔버스 크기를 읽어 배치하는 UI는 `LateUpdate`에서 (같은 프레임에 CanvasScaler가 크기를 다시 잡은 뒤). 에디터 확인 = Game 뷰를 **Simulator**로 바꾸고 Rotate, 또는 Game 뷰 해상도를 세로로.



#### OrientationCanvasScaler

[UI/OrientationCanvasScaler.cs](../Scripts/UI/OrientationCanvasScaler.cs)

- **역할**: 같은 오브젝트 CanvasScaler의 기준 해상도 · Match를 화면 방향과 비율에 따라 바꾼다. `HUD Canvas`: 가로 1920×1080 / 세로 1080×2340. 기본 `dynamicMatch = true`로 `ComputeMatch(w, h, ref)`를 써서 화면비가 기준보다 좁으면 `0`(너비), 넓거나 같으면 `1`(높이)로 맞춰 어느 기기에서도 기준 해상도 영역이 잘리지 않게 한다 (2026-11-27).

- **동작**: Play 중 = `ScreenLayout.IsPortrait` 구독 + `Update`에서 `Screen.width/height` 변화 감지. 에디터(Play 아님, `[ExecuteAlways]` + `EditorApplication.update`) = Game 뷰 해상도 크기(`Handles.GetMainGameViewSize`)를 따라감 → Game 뷰를 `mobile (1080x2340)`나 `720x1600` 등 임의 비율로 두면 실제 배율로 보며 고친다. 값이 같으면 다시 넣지 않는다.

- **주의**: 씬의 CanvasScaler 값은 이 컴포넌트가 덮어쓰므로 의미 없음(에디터에서 Game 뷰 방향에 따라 바뀐 채 저장될 수 있음). Play 중 인스펙터 값을 바꾸면 바로 반영. `TutorialGuide` 배너 스케일러도 `ComputeMatch`를 공유한다.



#### OrientationRect

[UI/OrientationRect.cs](../Scripts/UI/OrientationRect.cs)

- **역할**: UI 하나의 세로 배치. 씬 RectTransform 값 = 가로(`Awake`에 저장), 인스펙터 = 세로 앵커 · 피벗 · 위치 · 크기 · TMP 최소 글씨(0 = 그대로). 방향이 바뀌면 바꿔 끼운다. 지금 = `BeltPlacer/UI/Hint`(세로 좌우 늘림 −80 · 최소 24).

- **동작**: ⋮ 메뉴 `지금 RectTransform → 세로 값` — 세로 화면에서 맞춘 값을 복사(씬 값은 가로로 되돌려 둘 것).

- **주의**: 처음 켜질 때(`Awake`) 가로 값을 저장하므로 실행 중 코드가 같은 RectTransform을 옮기면 겹친다. `ContractPopup` body 안에는 붙이지 않는다(팝업이 자기 배치를 저장 · 복원).



#### LevelView

[UI/LevelView.cs](../Scripts/UI/LevelView.cs)

- **역할**: HUD 좌상단 `Lv.N`(줄바꿈 없이 자동 크기) + 경험치 아이콘(`Art/Temp/Star`, Build Site, **XP가 오를 때마다 통통 튐** `xpIconPunch`) + 경험치 바 + **누적** `TotalXp/NextLevelXp` (Lv.1 `0/30` → Lv.2 `30/80`). 바는 이번 레벨 안에서 찬 비율로 부드럽게 차고, 레벨이 오르면 패널이 튄다. **M46-1**: 글자 = `₩누적/₩다음 장 조건`, 바 = (누적 − 이번 장 조건) / 두 조건 차, 최대 레벨이면 `MAX` · 바 가득.

#### CapsuleFillBar

[UI/CapsuleFillBar.cs](../Scripts/UI/CapsuleFillBar.cs)

- **역할**: 부모 Filled Image의 `fillAmount`를 폭으로 바꿔 그리는 캡슐 막대 (2026-12-02). Filled는 스프라이트를 늘린 뒤 잘라 끝 반원이 찌그러지므로, 부모는 투명하게 두고 이 Sliced 캡슐의 폭을 바꾼다. 0보다 크면 폭 ≥ 높이.
- **연결**: `LevelHud/XpBack/XpFill/Bar`. `XpFill`(투명, `LevelView`가 `fillAmount`를 트윈) → `source`, 자기 Image → `bar`. 스프라이트 `Resources/HUD_Capsule`(64×32, Sliced 좌우 16) — `XpBack` · `Bar` 모두 PPU 배율 = 32 ÷ 막대 높이(22 → 1.4545)라 끝이 높이를 지름으로 하는 반원.
- **연결 (2)**: 플레이어 머리 위 게이지 `Player/…/HeadGauge/Fill/Bar` — `Fill`(투명, `HeadGaugeBar`가 `fillAmount`)이 `source`. `Back` 지름 18(PPU 배율 32 ÷ 18), `Bar` 지름 = 여백 뺀 높이 12(32 ÷ 12). Game 씬만.
- **주의**: 막대 높이를 바꾸면 PPU 배율도 32 ÷ 새 높이로 맞춘다.

- **M23-4 (2026-11-28)**: 진행 글자 = `₩누적/₩다음 단계`(XP 대신 번 돈).



#### FloatingNotice

[Visuals/FloatingNotice.cs](../Scripts/Visuals/FloatingNotice.cs) — R5에서 Visuals로 옮김(`APC.Visuals`, 월드 글자)

- **역할**: 월드에 잠깐 떠올랐다(0.8m, 1초) 사라지는 빨간 알림 글자 (static). `Show(template, position, text)` — 원본 월드 글자(폰트 · 외곽선 · `Billboard`)를 복제해 쓴다. 재질은 `CarryConfig.noticeMaterial`(`Fonts/TmoneyRoundWindExtraBold SDF Outline Overlay`, TMP Overlay)로 바꿔 **건물 · 지붕에 가리지 않는다** (2026-11-20, 원본과 아틀라스가 같을 때만). 그림(`ShowIcon`)은 그대로 가려질 수 있음.

- **그림**: `ShowIcon(sprite, position, height)` — SpriteRenderer를 만들어 카메라를 보게 두고 같은 연출(떠오르며 투명). '넣을 수 없음' = `CarryConfig.cannotDropIcon`(`Art/Temp/candoit`, 높이 1.2m), `CargoZone.NoticeCannotDrop` (2026-11-18, 옛 글자 대체).

- **연결**: `CargoZone.Notice` · `NoticeCannotDrop`이 부른다 — `TruckPickupZone`('공간 가득'), `ShelfZone`(금지 그림 · '가득'), `StorageZone`('선반 가득', 반품 팔레트 · 재포장 입력 금지 그림 · '가득').



#### PartShiftBanner

[UI/PartShiftBanner.cs](../Scripts/UI/PartShiftBanner.cs)

- **2026-12-02 개편 (회전 다이얼 Concept A · 하이어라키 정적 배치)**: `Assets/Art/Temp/PartDial/*.png` 스프라이트와 프로젝트 파트 아이콘(`PartMorningIcon`, `PartAfternoonIcon`, `PartDawnIcon`)으로 `PartShiftBanner/Banner`(Middle Center, 폭 `880` 좌우 여백 `100`, 기존 `Title` · `Sub` 유지) 위에 `DialStage`(폭 `880`)를 하이어라키에 정적 배치. `PartService.OnShift`(하루 내 전환 및 일일 정산 `Confirm()` 후 `새벽 → 오전`) 시 `SetActive`와 DOTween 무료 API(`DOVirtual.Float` + `DOTween.Sequence`)로 `Anticipation 12°` · `Spring Bounce 40%` · `Duration 0.4s` 2단계 물리 회전 후 배지 팝업(`오전 · AM` / `오후 · PM` / `새벽 · DAWN`)을 재생한다. 우측 상단 상시 시간 HUD([PartDialHud.cs](../Scripts/UI/PartDialHud.cs))는 `HUD Canvas/PartDialHud`(Right Top `(-50, -50)`)에 현재 파트 이미지(`200×200` 비례) + 아래 시간 텍스트(`60pt`)로 표시.

- **역할**: 파트 교대 배너 — 파트 전환(`PartService.OnShift`) 시 게임을 멈추지 않고(CanvasGroup `blocksRaycasts = false`) 화면 상단에 회전 다이얼 패널을 잠깐 띄웠다 사라진다. HUD Canvas `PartShiftBanner`(항상 활성) 아래 `Banner`(평소 비활성). 2026-12-10: 레벨업 배너가 떠 있으면 끝난 뒤 뜸(`waiting`), 떠 있거나 기다리는 동안 `Busy` = true → 레벨업 배너가 그 뒤로 미룸.
- **PartDialHud** (오른쪽 위 시계 패널): 튜토리얼 동안(`PartService.TutorialPhase`)은 파트 0(트럭 뒷문 전)이어도 오전 색 · '튜토리얼' · '하차'로 띄워 둔다 — 시간은 안 셈. 파트 0의 튜토리얼 여부는 파트 변경 없이 바뀔 수 있어 `Update`에서 확인 (2026-12-14 사용자).



#### LevelUpBanner

[UI/LevelUpBanner.cs](../Scripts/UI/LevelUpBanner.cs)

- **역할**: 레벨업 연출 v2 (2026-11-25, GDD 10.2) — 자물쇠 해금 배너. `LEVEL UP! Lv.N` + 해금 내용 칩(`LevelTable.GetUnlockNote`를 `·` · 줄 바꿈으로 나눔, `이름: 내용`은 이름을 라벨 칩으로) + 그 레벨 합류 `새 트럭: 색`(`CompanyDefinition.UnlockLevel`). 해금 순간 플레이어 위 색종이(`LevelUpConfetti`)도 터진다.

- **동작**: 레벨마다 DOTween Sequence 하나 — 팝인 0 → 열쇠 올라와 꽂힘 0.2 · 0.65 → 자물쇠 흔들림 0.8(축 `Lock`) → 열쇠 90° 돌림 1.13(`LevelUpKeyGraphic.Turn`) → 고리 뽑힘 1.28 → 뱃지 펀치 · 플래시 · 고리 2개 · 별(`LevelUpBurst.Time`) · 색종이 1.4 → 글자 1.46 → 칩 1.64부터 70ms 간격 → `holdDuration`(2초 `임시`) 뒤 위로 67px 떠오르며 사라짐. 칩 칸 8개는 미리 만들어 두고 켜고 끄기만, 줄 바꿈 배치 · 배너 높이도 코드가 맞춘다.

- **연결**: 구조는 `SiteBuilder.BuildLevelUpBanner`가 만든다(루트에 **하위 Canvas** — 연출 중 열쇠 · 별 메시 갱신이 HUD 전체를 다시 묶지 않게). `BeltPlacer`가 `Dismiss`.

- **주의**: 게임을 멈추지 않고 입력도 막지 않는다 (CanvasGroup `blocksRaycasts = false`). 여러 레벨이 한꺼번에 오르면 차례로 보여준다. 게임 시간 연출. **바뀜** (2026-12-10, 사용자): 파트 교대 배너와 겹치면 파트 변경 먼저 → 레벨업 — `Update`에서 `PartShiftBanner.Busy`가 false일 때만 다음 레벨 시작(같은 프레임 순서 무관하게 한 프레임 기다림), 연출 중엔 `Showing` true → 그 사이 온 파트 교대는 끝난 뒤 뜸. **바뀜** (2026-12-10, 사용자): 제목 두 줄 `LEVEL UP!` / `Lv.N`(`\n`, 폭 그대로) — `TitleBottom` 168 → 251, 씬 `Title` 높이 72 → 155 · y −132 → −173.5(위 끝 그대로). v1 구조로 저장된 씬(TycoonTest · ShaderTestScene)에서는 경고를 내고 꺼진다 → 그 씬도 쓰려면 Build Site(또는 해당 빌더)로 다시 만든다.



#### UIShape

[UI/UIShape.cs](../Scripts/UI/UIShape.cs)

- **역할**: 스프라이트 없이 정점으로 그리는 UI 도형 — 원 · 고리 · 둥근 사각형(위 모서리만 가능) + 안쪽 테두리. 같은 파일의 정적 `UIMesh`(부채꼴 · 타원 · 고리 · 둥근 사각형 · 볼록 다각형 넓히기 · 굵은 선)를 열쇠 · 고리 · 별 그래픽이 같이 쓴다.

- **주의**: 텍스처가 기본 흰색 하나라 같은 Canvas 안 다른 정점 도형과 한 드로우콜로 묶인다(사이에 글자가 겹치면 나뉨). `UIMesh`는 공용 버퍼를 써서 할당이 없고 메인 스레드 전용.



#### 설정 창 — SettingsPopup · PressButton · FpsNotchSelector · MorphToggle · MorphIcon · SettingsAccountView · UIRaycastArea (2026-12-07)

[UI/Settings/](../Scripts/UI/Settings/)

- **역할**: 설정 창 (시안 `설정샘플UI.html`). 열기 · 닫기 · 시간 정지 · 가로/세로 전환 · 두 화면 값 맞추기까지. 실제 기능(FPS 적용 · 그림자 · 계정 연동 · 게임 종료)은 `SettingsPopup` 이벤트로 넘김 — 기능 담당 팀원 몫. **추가** (2026-12-07, 사용자): 프레임 · 그림자는 디버그 메뉴와 같은 기능에 연결 — `Awake`에서 `onFpsChanged` → `FrameLimit.Set`(PlayerPrefs 저장), `onShadowChanged` → `BlobShadow.SetHidden(!on)`, `Open`마다 `SetFps(Application.targetFrameRate)` · `SetShadow(!BlobShadow.Hidden)`(디버그에서 바꾼 값도 보이게).
- **하이어라키**: ContractPopup과 같은 구조. `HUD Canvas/SettingsPopup`(루트, 씬엔 꺼진 채 저장 → `UiBootstrap`이 켬, 실행 중 항상 켜 둠) → `Body`(가로) · `BodyPortrait`(세로) — 둘 다 꺼진 채 시작, 각자 `Dim`(뒤 터치 막음) · `Popup` → `DropShadow` · `Frame` · `HazardMask/Hazard`(`HUD_HazardStripe` Tiled, 둥근 `Mask`) · `Body` → `Header`(닫기 `CloseButton`) · `Fps` · `Shadow` · `Account` · `Actions`(`ResumeButton` · `QuitButton`). 가로 = 2열(프레임 | 그림자) + 계정 한 줄, 세로 = 1열. 설정 버튼 `HUD Canvas/SettingsButton`(톱니, 프레스) — 가로 = 시계 패널 왼쪽, 세로 = 시계 패널 아래(`OrientationRect`, 돈 패널과 겹쳐서).
- **동작**: `SettingsPopup` — 설정 버튼 · 뒤로가기(Input System `Keyboard.escapeKey` = Android Back · PC Esc)로 열고, X · 게임 재개 · 뒤로가기로 닫는다. 열 때 `GameManager.OpenPopup`(timeScale 0) · 닫을 때 `ClosePopup`. `ScreenLayout.IsPortrait`에 맞는 한 벌만 켜고, 열린 채 회전하면 바꿔 켬. 다른 팝업이 열려 있으면(State = Popup) 뒤로가기로 열지 않음. 한 화면에서 바꾼 프레임 · 그림자는 다른 화면에 이벤트 없이 맞춤. [게임 종료] → 화면마다 있는 `QuitConfirm`(설정 창과 같은 사선 틀 · 헤더 "게임 종료" · 안내 글 · [취소] 서브 · [종료] 빨강 프레스, 한 번 더 Dim, 꺼 둠)을 두 화면 같이 켜고 `Dialog`가 0.85 → 1 OutBack으로 튐. [취소] · 뒤로가기 = 확인창만 닫음, 설정 창을 닫으면 확인창도 닫힘. [종료] = `onQuitConfirmed` → `GameSave.Save()`의 Task(서버 쓰기까지)를 최대 3초 기다림(2026-12-08, 뒤끝 DB가 비동기라) → `Application.Quit()`(에디터는 Play 멈춤). 3초 넘으면 그냥 끄고 로컬 `save_pending.json`이 다음 실행 때 올라감. `PressButton` — 누르면 `Face`가 그림자 쪽으로 내려가고(OutQuad) 떼면 OutBack으로 튀며 올라옴, 터치 영역은 루트 `UIRaycastArea`라 고정. `FpsNotchSelector` — 30 · 60 · 120 칸, 노치가 OutBack(1.6)으로 미끄러지고 고른 글자 밝게 · 위로. `MorphToggle` — 썸 이동 + 아이콘 회전(오른쪽 = 시계 −360°, 왼쪽 = 반시계) + `MorphIcon` X ↔ 체크 모프, OutBack(1.2) 약 5% 지나쳤다 돌아옴(위치 · 회전만, 모양 · 색은 0~1로 자름). `SettingsAccountView.SetLinked` — 상태 글 · 배지 · 버튼 색만 바꿈(Google만).
- **연결**: 기능 쪽은 `SettingsPopup.Instance`의 두 화면 공통 이벤트 `onFpsChanged`(int FPS) · `onShadowChanged`(bool) · `onGoogleClicked` · `onQuitConfirmed`(종료 직전) · `onOpenChanged`(bool)를 구독. 저장값 표시는 `SetFps` · `SetShadow` · `SetLinked`(두 화면 다, 이벤트 없음). `Open()` · `Close()` · `IsOpen`. 만드는 메뉴 = `SettingsPopupBuilder`(4.11).
- **주의**: 트윈은 전부 `SetUpdate(true)`(시간 정지 중에도 움직임). `TutorialCanvas`(정렬 49)가 HUD Canvas보다 위라 튜토리얼 배너가 설정 창 위에 그려질 수 있다. 에디터에선 Game 뷰에 포커스가 없으면 Esc가 안 들어온다(Input System 설정).



#### LevelUpKeyGraphic · LevelUpShackleGraphic · LevelUpBurst

[UI/LevelUpKeyGraphic.cs](../Scripts/UI/LevelUpKeyGraphic.cs) · [UI/LevelUpShackleGraphic.cs](../Scripts/UI/LevelUpShackleGraphic.cs) · [UI/LevelUpBurst.cs](../Scripts/UI/LevelUpBurst.cs)

- **역할**: 레벨업 배너 뱃지 그림. 좌표는 설계 단위(뱃지 지름 100, 아래로 +y) × `unit` 1.5px.

  - 열쇠: 뾰족한 끝 · 왼쪽으로 튀어나온 톱니 2개 · 둥근 손잡이(구멍). **바뀜** (2026-12-10, 사용자): 톱니가 자물쇠 밖으로 보여 어색 → 몸통 50 → 32, 톱니 8~22(자물쇠 몸통 아래 가장자리 = 끝에서 24.3 안쪽), 손잡이 중심 62 → 44 — 꽂히면 톱니는 몸통 안, 연결부만 약 6(9px) 보인 채 돈다. `Turn` 0 → 1에 앞면 폭 cosθ, 옆면 폭 두께 × sinθ(몸통 5.5 · 손잡이 10) — 검은 테두리 → 회색 옆면(왼쪽 밝게) → 앞면 순. 피벗 = 열쇠 끝.

  - 고리: 왼쪽 다리 짧게(50), 오른쪽 다리 길게(72) → 13 뽑혀도 오른쪽은 몸통(46~75) 안. 검은 굵은 선 위 크림색 선.

  - 별: 별 20 + 동그라미 6을 **Graphic 하나 · 메시 하나**로. 값 배열은 처음 한 번 만들고 `Restart`에서 다시 섞기만, `Time` < 0이면 정점 0개(숨김). 오브젝트 생성 · SetActive 없음.



#### GuideArrow

[UI/GuideArrow.cs](../Scripts/UI/GuideArrow.cs)

- **역할**: 가이드 화살표 (플레이어만, GDD 5.3). 들고 있는 화물의 목적지를 가리킨다 — 트럭 화물 → 가장 가까운 빈자리 팔레트(`StorageZone`), 팔레트 화물 → 그 품목 선반, 선반 화물 → 그 품목이 필요한 정차 출고 트럭(`TruckLoadZone`), 쓰레기(Origin Trash) → 쓰레기통 앞 `TrashDropZone` (M13-11). **손이 비면 숨김.**

- **동작**: 0.2초마다 목표를 다시 찾는다. 화면 안 = 목표 위 4m에서 아래를 가리키며 통통, 화면 밖 = 화면 가장자리에서 목표 쪽으로 돌아 길이가 늘었다 줄었다. 삼각형 스프라이트는 코드로 만든 임시.

- **고침 (2026-12-12 사용자)**: 화면 밖 방향 = 카메라 공간 x · y(`InverseTransformPoint`). 옛 코드는 화면 좌표를 카메라 뒤(z < 0)에서 뒤집었는데(원근 전제) 카메라가 직교라 카메라 쪽 먼 목표(화면 아래 방향)에서 화살표가 정반대를 가리켰음.
- **튜토리얼** (M13-17): 손이 비었으면 static `TutorialTarget`(TutorialGuide가 넣는 단계 대상)을 가리킨다.

- **연결**: HUD `GuideArrow/Arrow` (Build Site), Player의 `CarryStack`.



#### TutorialGuide

[UI/TutorialGuide.cs](../Scripts/UI/TutorialGuide.cs)

- **바뀜 (R7-3, 2026-12-22)**: 열림 안내 목록도 표 — `CreateUnlocks` = `GameDatabase.TutorialGuides` 줄마다 `UnlockOf`: `Id` = `guide`, `Key` = `keyBy`(Fixed = 행 키 · PadStage = 저금통 있으면 `안내@장` · Stage = 2장부터 `안내@장` · Level = `안내@레벨`, null이면 `RunUnlocks`가 `Id`로), `Opened` = `opened` 조건 모두, `Owned` = `owned` 조건 하나라도(없으면 null). 조건 = `Condition(TutorialCondition, 인자, 지역)` — 모르는 조건은 오류 로그 + 거짓. `NewRegion` · `MoreInbound` · `AllDone` · `SortBuilt` · 상수(`ForkliftId` 등 · `BeltPrice`) 삭제
- **바뀜 (R7-2, 2026-12-22)**: 열림 안내 단계도 표 — `Unlock`은 `Id` · `Key` · `Opened` · `Owned` · `Region`만, 단계 = `StepsOf(Id, SeenBefore(Id), Region)`(짧은 줄이 없으면 처음 줄). 조각 함수(`TapStep` · `DeskStep` · `BuyPlaceStep` 등) 삭제 → 종류: `BuyPlace`(보관함에 있으면 모형 탁자 [배치], 없으면 사는 탭 — `tab` 빈칸 = `RestObject`면 [쉼]), `NewCell`(사장실 가까운 새 빈 칸 반짝임), 지역 오브젝트 `@load` · `@shelf`, 기준값 끝 조건(`PadPaid` · `Hired` · `Assigned`은 단계 시작 때 잡음)
- **바뀜 (R7-1, 2026-12-22)**: 첫 튜토리얼 단계 = 표 `TutorialStep.csv`의 `T` 줄(`GameDatabase.TutorialSteps`). [UI/TutorialGuide.Steps.cs](../Scripts/UI/TutorialGuide.Steps.cs) `FromRow`가 줄 → `Step` — `TargetOf`(대상 종류 `TutorialTarget`) · `DoneOf`(끝 조건 `TutorialDone`, 기준값은 단계 시작 때) · 시작 때 탭 잠금(`tab`: 빈칸 그대로 · `None` 풂) · `spot`(엑셀 `배치` x|y|w|d → `ExcelRect`) 반짝임 · `place`+`spot`이면 `ObjectPlacer.HintRect` · 글 `Fill`(`{cash}` `{capacity}` `{boxes}`). `CreateSteps` · `PlaceStep` · `TruckStep` 삭제. 단계 순서 · 글을 바꾸려면 CSV만 고친다(새 종류만 코드)
- **바뀜 (R5)**: 끝낸 열림 안내 키 · 안내 중(`Guiding`)은 씬 서비스 `Core/TutorialProgress`(세이브 `GameSave` · 보관소 넘침 `StorageOverflow`가 봄, 옛 정적 `doneGuides` — 이제 씬을 다시 열면 세이브에서만 채워짐). 지표는 `IMetrics`

- **M56-13 (2026-12-16)**: 열림 안내 사서 놓기 = `BuyPlaceStep(문구, id, 사는 탭, 놓임)` — 보관함에 있으면(`InStorage`) 화살표 · `SetTutorialTab` = 모형 탁자 [배치], 없으면 전화기 사는 탭(`Target`에서 바뀔 때만 잠금 갱신). `ObjectTabStep` · `ShelfStep` · E21이 씀, `ObjectStep` 삭제. `CanGet(id)` = 보관함에 있거나 살 돈.
- **M56-12 (2026-12-16)**: 첫 튜토리얼 = `튜토리얼_v2` 18단계, **새 게임마다**(`ReplayFirst` 조건 삭제 — 디버그 버튼은 세이브만 지움). 시작 때 사장을 `PlayerStart`(18, −1)로(`MovePlayer`, CharacterController 끄고). 사장실 놓기 단계 · `BossCell` · `WalkCell` 삭제. `ExcelRect(x, y, w, d)` = 엑셀 `배치` 좌표 → 월드 사각형(6 + x, 6 − y), `UnloadSpot` · `ShelfSpot` · `LoadSpot` · `WalkSpot`. `PlaceStep(문구, id, 자리)` = `ObjectPlacer.HintRect` + [물류] 탭 잠금 + 반짝이는 판(`GlowRect`, 몸체 크기), 놓이면 끝. `TruckStep` = [트럭] 탭, 하차 · 상차 트럭 1대 이상. `ObjectStep`은 열림 안내용(모형 탁자 [배치]).
- **M54-1 (2026-12-15)**: 열림 안내 E14(분류) = 분류 작업대 오브젝트 사서 놓기(`ObjectTabStep`), E15 · E16 = `SortBuilt()`. 모듈 사기 · 놓기 도우미(`BuyModuleStep` · `PlaceModuleStep` 등) 삭제.
- **M51-2 · 5 (2026-12-14)**: 열림 안내 E02(사무실) = 바로 열림, E05(고용) = 고용금만 · 이미 알바가 있으면 해 본 것, 모듈 사기 · 놓기 단계 삭제. ~~`DeskStep` 글 = `사장실 왼쪽(인사) · 가운데(사장) · 오른쪽(사무실) 테이블`~~ → M52-5(2026-12-15): `사무실 · 사장실 · 인사 담당실 컴퓨터` (E02 · E05 컴퓨터 안내만은 그대로).
- **M51-4 (2026-12-14)**: 첫 튜토리얼 끔 — 정적 `ReplayFirst`가 true일 때만(`HoldForTutorial` · `Run`), 새 게임도 세이브 이어 하기처럼 바로 `RunUnlocks`(열림 안내는 그대로). `Run` 시작 때 false로 돌림. 시작 세트(하차 · 보관 · 상차 · 갈색 선반 1)는 보관함, 첫 트럭 ₩0이라 막히지 않음.
- **바뀜 (M53-10)**: 모듈 단계 → 오브젝트 단계. `ObjectStep(문구, id, count)`(놓인 수 ≥ count · 배치 끝) · `ObjectTabStep`(+ [오브젝트] 탭 잠금) · `LoadStep(지역)`. 첫 튜토리얼 = 하차(`Unload`) → 상차(`LoadBrown`) → 선반, 옛 `PlaceStep` 삭제. 열림: E06 소파(`Sofa` 값), E15 · E19 `LoadOf(지역)`(그 색 `mount = Right`) + `ShelfOf`(그 색 `limitGroup Shelf` — 전엔 색만 보아 상차 카드가 걸릴 수 있었음), `RegionReady` = 그 색 상차 놓임 + 선반, E20 `MoreInbound()` 하차 2개째 한 번(옛 In2 · In3 두 번), E21 지게차 오브젝트 한 단계. `ObjectLevel` · `ObjectPrice`. E14 분류만 `BuyModuleStep` · `PlaceModuleStep`(M54까지). `Gains`의 보관 · 휴게실 모듈 셈 삭제.
- **바뀜 (M53-9)**: 돈 더미가 없어져 `CashZone.Hold` · `Cash()` 삭제 — '돈이 나옴' = `OutboundBay.ShippedCount > 0`(`Shipped()`), '돈이 나왔어요' · '걸어가면 주워요' 두 단계 → `돈이 지갑에 들어왔어요! (화면을 누르세요)` 한 단계(문구 `임시`, 기획 오면 M53-10).
- **2026-12-14 (사용자)**: ① 상자 8개 단계 = `ShelvedCount() + Loaded()`(또는 돈이 나옴) — 선반만 세어 먼저 상차하면 멈추던 버그. 다음 '꺼내요' 단계도 이미 상차했으면 넘어감. `CashZone.Hold`는 이 단계 `Begin`부터 ② `Step.PlaceId` = 놓을 오브젝트 → `RunSteps`가 `ObjectPlacer.HintId`에 넣음(`Finish` · `EndUnlock`에서 비움) ③ 돈을 주운 뒤 `Pad()`(돼지 저금통) 강조 단계.
- **2026-12-13 (사용자)**: 강조 값(`flyDuration` · `holdTime` · `zoom` · `spotlightDelay` · `spotlightSkipDistance`)을 씬 컴포넌트에서 `ControlsConfig` `튜토리얼 강조`(`Spotlight*`)로 옮김 — `Spot` 프로퍼티로 읽음. 값은 그대로.
- **2026-12-12 (사용자: 줌인이 너무 잦음)**: `RunSteps`가 강조 전 `NearPlayer` — 대상이 플레이어(`StaffWorker` 없는 `Interactor`)에게서 바닥 기준 `spotlightSkipDistance`(15m `임시`) 안이면 `Spotlight`(멈춤 · 줌인) 건너뜀, 화살표 · 배너만.
- **2026-12-11 (사용자 피드백)**: 첫 돈 = 상차 단계부터 `CashZone.Hold`(못 주움) → `걸어가면 주워요`에서 풂(`Finish`도 풂). 모듈 배치 단계(`PlaceStep` · 열림 안내 `PlaceModuleStep`) = 짧은 문구 + `ModulePanel.SetDragHint`(보관함 → 목표 칸 화살표, 놓은 뒤 [배치 적용]) — 끝 · `Finish` · `EndUnlock`에서 `ClearDragHint`. 컴퓨터가 열린 동안 배너가 커졌다 작아짐(`Update`). `RunSteps` 화살표는 `ObjectPlacer` · `BeltPlacer`가 켜져 있으면 끔(예전엔 `Target`이 null을 줘도 `?? target`으로 사장실 컴퓨터를 계속 가리킴). 선반 문구 = 첫 회사 이름(빨강).
- **역할**: 튜토리얼 (GDD 13, M13-17). 씬 `Site/Logistics`에 하나. 저장이 없어 새 게임마다 처음부터. + 열림 안내(M48, `TutorialGuide.Unlock.cs` partial).

- **2026-12-12 건너뛰기**: `Stop`은 강조(`Spotlight`) 중이면 카메라 · 팝업(게임 멈춤)도 푼다. `SkipGuides` = 지금 레벨 · 장의 열림 안내 키를 모두 끝낸 것으로 (디버그 [최종 형태]가 부름).

- **M48-1 (2026-12-11) 열림 안내 틀**: [UI/TutorialGuide.Unlock.cs](../Scripts/UI/TutorialGuide.Unlock.cs). 첫 튜토리얼 끝(`Run` → `Finish`) · 세이브 이어 하기 · `Disabled`(디버그 — 풀릴 때까지 쉼) 뒤 `RunUnlocks` — 0.5초(실제 시간)마다 `Unlock` 목록을 순서대로(= 같이 열릴 때 순서) 보고 `Opened`(레벨 + 돈) 첫 것을 돌림, `Playing`(팝업 · 강조 없음)일 때만 시작. `Owned`면 해 본 것으로 저장만(옛 세이브). 같은 `Id`를 해 봤으면 `Short`, 다시 열리는 안내는 `Key`(예 `E10@2`). 단계 실행은 `RunSteps(steps, spotlightEach, stepDone)`로 첫 튜토리얼과 공용 — 열림 안내는 첫 단계만 강조(게임 덜 멈춤), 파트 시계는 안 멈춤. 잠금 = 카메라 버튼(`LockCameraButtons`) + `ContractPopup.SetTutorialTab`. 끝 = `EndUnlock`(키 저장 · 잠금 · 배너 · 화살표 풂). 조각: `BuyModuleStep`(사장실 [구역], `Owns`), `PlaceModuleStep`([배치], 레이아웃 자리에서 가장 가까운 빈 칸 반짝임 `TryFindEmptyCell`), `DeskStep`(그 방 컴퓨터를 열면). 저장 = 정적 `doneGuides` ↔ `ExportGuides` · `RestoreGuides`(세이브 `progress.guides`, **서버 컬럼 없음 — 로컬만**). 디버그 `Stop` = 지금 안내만 끝내고 목록은 계속. M48-2 목록 = E10 저금통(키 `E10@장`, 두 번째부터 1단계) · E08 쓰레기(휴게실 바닥 쓰레기 가득 — 쓰레기통 무제한이라) · E02 사무실 · E03 선반 강화(선반이 있을 때) · E04 사장 강화 · E05 인사 담당실 · 고용 · 배치 · E06 휴게실 · E07 휴게 물건 강화. 조각 `TapStep`(누르면 끝, 탭 잠금 풂) · `PaidStep`(저금통 `Paid`가 늘면). M48-3 목록 = E11 넓히기(키 `E11@장`, 2장부터 — 1장에서 열리면 키가 `E11`이 돼 2장이 짧게 나옴) · E12 옮기기(이번 실행 전 Lv.2면 건너뜀) · E13 초록 · E14 분류 · E15 초록 상차 · 선반 · E16 벨트 · E17 트럭 2단계 · E18 꾸미기(E12 ~ 17 뒤). 조각 `ShelfStep`(그 색 선반 사서 놓기) · `NewCellStep`(넓힌 칸 반짝임). M48-4 목록 = E19 `NewRegion(2 · 3)`(키 `E19@지역`) · E20 `MoreInbound(In2 · In3)` · E21 지게차(구역 · 지게차 · 배치) · E22 늘어난 것 알림(키 `E22@레벨`, 맨 끝 = 그 레벨 안내가 다 끝난 뒤, `Gains`). 지역 이름 조사 `Josa`

- **M46-11 (2026-12-11) 다시 쓰기**: `튜토리얼_1` 20단계 (GDD 13). 켬(`runOnStart` true). `Start`에서 `SiteGrid.Park("BossRoom")` — 3단계에서 반짝이는 칸(`ShowGlow`, `BeltOverlayMaterial` 복제 깜빡임)을 누르거나(`Update`가 탭을 모아 `TapGround` = y 0 평면) 그 칸에 서면 `Unlock`. 컴퓨터 단계는 `ContractPopup.SetTutorialTab`(Module → Truck → null)으로 그 탭만, HUD `CameraModeButton` 잠금(`Finish`에서 풂). 놓기 = `Built(In1 · Store1 · Out1)` · `CountPlaced(ShelfBrown)`, 트럭 = `TruckStep` > 0, 닫으면 `OpenTrucks`. 선반 합계 ≥ `PartService.TutorialBoxes`(8), 싣기 = 정차 트럭 `Order.LoadedCount`, 돈 = `CashZone.StoredCash`. 단계 검사는 프레임마다, `Step.Begin` 추가. 튜토리얼 파트(`BeginTutorialPart` · `ShiftTutorial`) · 영수증 · 고용 · 저금통 강조 단계 삭제 — 끝(`Finish`)에서 `ReleaseTutorial` → 1파트. 컴퓨터가 열리면 배너를 화면 아래로(`ApplyBannerLayout(portrait, bottom)`). 아래 M29-1 · 튜토리얼 파트 · 동작 줄은 옛 내용.

- **M29-1 (2026-12-01) 다시 쓰기**: 사무실 3방만 지은 채 시작. Awake에서 `StartSequence.HoldForTutorial`(파트 0 · 트럭 멈춤), 세이브를 이어 하면 Start에서 `ReleaseTutorial`. 단계 18개 — 하차 구역 사기(사무실 PC `구역`) → 놓기(사장실 PC `배치`) → `ZoneStep` 스캔 · 보관 · 상차(사기 전 사무실 PC, 산 뒤 사장실 PC를 가리킴) → 선반 갈 · 초 · 파 사기(`ObjectInventory.Owned`) → 놓기(`CountPlaced` 3종 · 배치 화면 닫힘 → `StartSequence.OpenTrucks`) → 상자 집기(`BeginTutorialPart`) → 작업대 → 스캔 → 선반 5개(`ShiftTutorial`) → **검수**(`Shelf.Count − CountUninspected` > 0) → 상차 → 돈 → 영수증(확인 뒤 `ReleaseTutorial`) → 무료 하차 알바 → 한 명 더 → **끌어 배치**(`StaffDragger.Assigned` 증가). 대상은 0.2초마다 다시 구해 단계 안에서 바뀔 수 있음(`Target() ?? target`). `Finish`도 `ReleaseTutorial`. 옛 시작 발판 · 사무실 발판 · Store2 단계 삭제.

- **튜토리얼 파트** (2026-11-20): 트럭 꺼내기 단계에서 `PartService.BeginTutorialPart()`(시계 없는 1파트), 선반 단계 = 선반 위 상자 합계가 `PartService.TutorialBoxes`(5)가 되면 `ShiftTutorial()`(2파트 + 교대 배너). 돈 줍기 다음 단계 `2파트(상차)가 끝났어요. 정산을 확인하세요`가 `EndPart()` → 튜토리얼 정산 → [확인] 뒤 진짜 1파트면 끝.

- **삭제 (2026-12-14 사용자)**: 닫기 잠금 — 옛 `Step.Cost` · `ContractPopup.SetCloseForMoney`(2026-12-13, 돈이 모자라면 닫기만 풂) · `CheapestCandidate` 모두 뺌. 컴퓨터 X는 늘 눌린다(탭 잠금만 남음). static `Guiding` = 넘침 멈춤용.
- **동작**: 단계 14개(GDD 13 단계 표, M16-6 — 시작 발판 건물 · `In1` · `StoreA1` · `Out1`(`StartPadStep`) → 트럭에서 꺼내기 → 선반 → 상차 → 돈 줍기(현금 존이 비면 끝) → 사무실 발판 → 무료 하차 알바 → 한 명 더 고용(알바 2 또는 팝업 열었다 닫음) → 정산 → B보관 → Ret1)를 처음부터(빈 땅) 0.2초(실제 시간)마다 완료 조건으로 확인. 단계 대상이 생기고 게임이 `Playing`이고 단계 시작 뒤 `spotlightDelay`(1초, 해금 팝 연출이 멈춘 채 작게 남지 않게)가 지나면 한 번 강조: `GameManager.OpenPopup`(멈춤) → `CameraRig.Spotlight` → `holdTime` 1.8초 `임시` 또는 탭(`Pointer.press`) → `EndSpotlight` · `ClosePopup`. 그 뒤로 `GuideArrow.TutorialTarget` = 대상. 고용 단계에서는 `StaffService.OfferFreeCandidate(Unload, 속도 1 · 적재 3)`를 계속 확인해 넣는다.

- **연결**: 배너는 실행 중 만든 오버레이 캔버스(sortingOrder 49, 레이캐스트 안 막음). `ApplyBannerLayout(portrait)`가 화면 방향 플래그(`ScreenLayout.Portrait`, M21-1)로 배치를 고른다 — 가로 1920×1080 높이 기준 · 가운데 너비 1100 · y -110, 세로 1080×2340 너비 기준 · 좌우 여백 20 늘림 · 중심이 화면 위에서 1/5(앵커 y 0.8) `임시`. `Update`에서 방향이 바뀌면 다시 적용(자동회전 대비) — 팝업(`GameState.Popup`)이 열리면 숨김, 강조 중에는 보임. 디버그 메뉴 `SkipStep` · `Stop`, static `Disabled`.

- **주의**: 대상 찾기는 `FindObjectsByType`(단계 시작 뒤 대상이 생길 때까지 0.2초마다).

- **2026-11-27**: 5-1 단계(내려놓기) 대상 = 하차 칸 공간(`StorageKind.Pallet`) — 스캔 팔레트는 5-2에서 강조. `ShowPiggyOnFirstCash` = `Wallet.Piggy`가 처음 0보다 커지면(사무실 뒤 첫 돈) 튜토리얼 중이면 `PiggyBankView`를 한 번 `Spotlight` (강조 중이 아니고 게임 중일 때).



#### CashView

[UI/CashView.cs](../Scripts/UI/CashView.cs)

- **역할**: HUD 왼쪽 위(레벨 패널 오른쪽) 돈 — 아이콘 `Icon` = `Art/Temp/money`(돈 다발, 2026-11-18) + **지갑 한 칸**(`Wallet.Cash`, 크게) + 패널 바로 오른쪽 작은 저금통 아이콘 `PiggyIcon` · `+N`(`Wallet.Piggy`, 달러가 날아가는 곳, M13-5). 각 숫자가 굴러가듯 바뀌고(`DOVirtual.Float`) 오를 때 튄다. 정산 때 저금통이 줄고 보유 재화가 오르는 모습이 그대로 보인다.



#### CashFlyEffect

- **R5**: [Visuals/CashFlyEffect.cs](../Scripts/Visuals/CashFlyEffect.cs)로 옮김(`APC.Visuals`)

- **M53-9**: Game 씬 `target`이 비어 있던 것을 `HUD Canvas/CashHud/Icon`(지갑)으로 연결 — 상차 출고 돈이 여기로 날아감.

[UI/CashFlyEffect.cs](../Scripts/UI/CashFlyEffect.cs)

- **머리 위 +금액** (M41-9, 2026-12-07): `PopAmount(줍는 사람, 금액)` — 상차장 현금(`CashZone`) · 금(`TruckPickupZone`)은 닿는 즉시 `AddToPiggy` 후 이걸 부른다. `amountTemplate`(TMP, 공유 외곽선 재질) 복제를 머리 위(`headHeight`) 화면 자리에 `LateUpdate`로 붙이고 `riseDistance`만큼 떠오르며 끝 40%에 흐려짐. 같은 사람이 `mergeWindow` 안에 또 주우면 새 글자 대신 금액을 더하고 튐. 템플릿은 Build Site HUD가 `SiteBuilder.CashAmountTemplate`로 만듦.
- **역할**: 주운 현금이 HUD 저금통 아이콘(`CashHud/PiggyIcon`)으로 날아가는 연출 (지금은 깨기 연출 `BrokeCashDirector`만 씀). 달러 아이콘(`Art/Temp/Dollor`, Build Site가 Sprite로 가져옴)이 플레이어 화면 위치에서 포물선(2차 베지어)으로 날아가 작아지고, 도착하면 콜백(저금통 +) + 아이콘 튐.

- **동작**: `Instance.Fly(월드 위치, onArrive)`. 아이콘은 풀로 재사용. 값은 `CashFlyConfig` — 시간은 일정하게(Linear) 흐르고 위치는 `moveCurve`, 크기는 `scaleCurve`로 정한다. DOTween(`DOVirtual.Float`) — 파티클 대신 쓴 이유: 움직이는 UI 목표 · 한 장씩 도착 콜백.

- **주의**: HUD Canvas 아래 `CashFly` 전체 층 (레이캐스트 안 막음). 날아가는 중 파트가 끝나면 그 돈은 다음 파트 저금통으로 들어간다.



#### PartClockView

[UI/PartClockView.cs](../Scripts/UI/PartClockView.cs)

- **M26**: `2일 오후 · 02:47`(일차 + 오전 · 오후 · 새벽), 튜토리얼은 `튜토리얼 · 하차/상차`.

- **역할**: HUD 파트 시계(레벨 패널 아래) `2파트 상차 · 02:47` (1 = 하차 · 2 = 상차, 2026-11-19). 계약 전(파트 0)엔 숨고, 10초 남으면 빨갛게. 튜토리얼 파트 중엔 시간 대신 `튜토리얼`.



#### SettlementPopup

- **M50-11**: `StaffText` 못 준 줄 = 알바마다 빨강 `이름 일급 N원 → 다음 날`(옛 `알바비 미납: … 스트레스 급등 · 벌금 · 딱지` 삭제), 공과금 아래 글자에서 벌금 삭제.

[UI/SettlementPopup.cs](../Scripts/UI/SettlementPopup.cs)

- **M26 (2026-11-29)**: 새벽 끝 하루 영수증. 줄 = `오늘 수입`(저금통) · `알바비` · `출고` · `공과금 · 벌금`(옛 시간 보너스 줄 `Paper/Bonus`, `−N` · `미납 N` · `0`) · 순수익. `staffLabel` = `NotesText` — 탈주(이름 · 벌금 · 딱지) · 공과금 내역(토지 · 전기 · 수도) · 파산 / 미납 경고(파산까지 n일) + 팁 · 다음 공과금 n일 뒤 · 약 ₩.

- **역할**: 일일 정산 = 영수증 출력기 (2파트 끝, 게임 멈춤, UI 샘플 `BillScene` 방식 2026-11-20). 스프라이트 = `Resources/Receipt`(배출구 `_1`(9-slice 왼 110 · 오른 40, 몸체와 같은 열) · 몸체 `_2`(9-slice 왼 110 · 아래 60 · 오른 40 · 위 130 — 늘려도 그려진 LED 구간 · 모서리는 그대로, 2026-11-20) · LED `_4` · 도장 `_6` · 아이콘 `_7` `_8` `_9` `_10` `_13`) + LED 번짐 `Resources/LedGlow`(원형 흰 그라디언트 128px, `_5`는 사각으로 번져 안 씀). 출력기 = 배출구 · 몸체(덮개 `_0`은 사용자가 뺌, 위치 · 크기는 사용자가 씬에서 조정), 영수증 마스크 아래 끝 = 배출구 틈. [확인]은 출력기 자식 맨 뒤(맨 위에 그려짐).

- **말림** (2026-11-20, UI 샘플과 같음): 종이 = `ReceiptPaperGraphic`(톱니 · 도트 질감 메시, 루트 = 말린 부분 `Part.Curl`, 첫 자식 `PaperFlat` = 평평한 부분) + `ReceiptCurl`(위 90 구간, 반지름 28, 원근 588, `towardViewer` 끔 = 화면 안쪽으로 넘어감). 글씨 · 아이콘엔 `ReceiptCurlVertex`가 실행 때 붙는다. 각도 = `curlMaxDegrees`(190) × smoothstep(나온 길이 / `curlRampDistance` 560) + 줄마다 펄럭임(`feedFlutterDegrees` 18, 0.6초 감쇠 사인) + 뜯을 때 `tearCurlDegrees` 20. 위 84는 빈 여백(글씨가 접히지 않게).

- **동작**: `Open` → 배경 `dim` 검정 0.7 페이드 + 출력기(`printer`)가 아래에서 OutBack으로 올라옴 → 출력 중(떨림 루프 + LED 주황, 번짐 `ledGlow`(40px)가 1 → 2.2배로 퍼지며 0.85 → 0으로 사라짐 0.7초 반복 = UI 샘플 ping, 글자 `PRINTING`) → `rows`(머리 `APC 물류센터 공식 정산표` · `[일일 물류 정산서]` · `DAY N` → 상차 수익 · 알바 시급 · 출고(트럭 · 상자) · 반품 처리 → 순수익 `NET PROFIT`(도장 칸 포함) → 알바 안내 → 뜯기 안내, 익일 예보 없음) 차례로: 종이(`paper`, 위 끝 기준)가 그 줄 아래 + 18까지 밀려 나옴(0.34초 OutQuint) → 줄 페이드 + 값 0.75 → 1.45 → 1 튐 → 순수익 줄이면 `정산 완료` 쾅(2.4 → 0.92 → 1.06 → 1). 끝나면 LED 초록 + 번짐 1.6배 · 알파 0.35 고정 · `DONE` · [확인] 튀어나옴. 출력 중 배경을 누르면 `sequence.Complete` = 끝까지 건너뛰기. 마지막 줄 뒤 `stubMargin`(40)만큼 더 밀어낸 뒤 `FinishPrinting`에서 `ReceiptTear.ShowPerforation(SlotY())`로 절취선 표시. [확인] → `ReceiptTear.CreateSequence`(절취선 뜯기, 단계마다 `ShakeScreen(stepShake 5)`, 끊길 때 `snapShake` 16 + 출력기 아래로 툭) → 출력기 내려감 · 배경 밝아짐 → `ClosePopup` → `PartService.Confirm()`. 알바 안내 줄(미지급 · 퇴사)은 내용이 있을 때만.

- **시간 보너스 줄** (M17-3, 2026-11-20): 씬 영수증 `Paper/Bonus`(반품 처리 줄 복제, 아이콘 `Receipt_13`, 줄 간격 62 — 아래 줄 · 종이 높이 844 → 906), `rows` 6번째 · `bonusValue` = `+N`(그날 `SettlementResult.TimeBonus`, 0이어도 표시).

- **[확인] 버튼** (M17-2, 2026-11-20): 열 때부터 보임. 출력 중 [확인] · 배경 탭 = `SkipPrinting`(시퀀스 `Complete` → 바로 다 나온 상태, 넘어가지 않음). 출력이 끝나면 `shakeInterval`(1초)마다 `DOPunchRotation`(`shakeDegrees` 12) 반복 + 글자 `확인 (N)`, `autoConfirmSeconds`(5, `임시`, 비시간 `unscaledDeltaTime`) 뒤 자동 `Confirm`. 닫을 때 `ResetConfirmButton`으로 글자 · 회전 복원.

- **어디를 눌러도 [확인]** (2026-11-23): `dim.onClick` · 종이 `ReceiptPaperGraphic.Clicked` · `IPointerClickHandler`(처리기 없는 출력기 이미지 · 글씨 클릭이 올라옴) 모두 `Confirm`. 출력 중이면 건너뛰기만.

- **주의**: 루트는 항상 켜 두고 `body`만 켜고 끈다 (계약 팝업과 같은 구조). `Awake`가 실행 때 바꾸는 것: `ReceiptTear`가 없으면 종이에 붙임, 마스크 `PaperViewport` 폭 600 → `viewportMinWidth` 1600(기운 종이가 옆으로 잘리지 않게), Dim을 사방 `shakePadding` 80 넓힘(화면 흔들림 때 가장자리가 안 보이게).

- **영수증 폭** (2026-11-26, `FitPaperToSlot`, Awake): 배출구 `Lip` 스프라이트의 검은 틈(`slotSpriteRange` px 89 ~ 447)을 9-slice(왼 110 · 오른 40 고정)로 화면 폭에 옮겨, 영수증 폭 = 틈 폭 − 양쪽 `paperSlotGap` 14, 가운데 = 틈 가운데(배출구 가운데보다 약간 왼쪽). 영수증 안 줄은 좌우 stretch라 같이 늘어남. 가로 · 세로 공통.

- **세로 화면** (2026-11-26, `ApplyLayout`, 열 때 · 열린 채 회전하면 `LateUpdate`): 판정 = `ScreenLayout.Portrait`. 가로 = 씬 값. 세로 = 출력기 + 영수증 묶음(출력기 바닥 ~ 마스크 바닥 + 영수증 길이 + `stubMargin`)을 화면 폭 · 높이에 `portraitMargin` 40만 남기고 최대 배율(1080 폭에서 약 1.55배), 묶음 가운데 = 화면 가운데 − 높이 × `portraitDrop` 0.02. 출력기 · `PaperViewport` 둘 다 아래 가운데 기준이라 같은 배율 · 원점으로 옮기고 `printerHome`도 바꾼다. 출력기가 숨는 자리 = `PrinterHidden`(자기 높이만큼 아래, 예전 고정 −700 대신).



#### ReceiptTear

[UI/ReceiptTear.cs](../Scripts/UI/ReceiptTear.cs)

- **역할**: 정산 영수증 절취선 뜯기 (2026-11-23, 기획서 [ReceiptTear_기획.md](ReceiptTear_기획.md), HTML 샘플을 위아래 뒤집어 적용). 종이 루트(`ReceiptCurl`과 같은 오브젝트).

- **동작**: 상태 `Hidden`(출력 중) → `Ready`(절취선 = 배출구 틈 + `stubHeight` 26, 0.15초 나타남) → `Anticipate`(0.12초, 왼쪽 아래 모서리 들림) → `Tear`(0.48초, `tearU` 8단계 계단형, 절취 지점을 축으로 몸통 전체가 시계 방향으로 0 → 12° 회전, 붙은 오른쪽은 절취선 위 `bendHeight` 140 구간에서 묶임) → `Fly`(0.42초, +10° 돌며 위로 1150 InCubic, 58%부터 투명, 주름 펴짐) + 남은 조각은 0.12초 뒤 0.26초 동안 배출구로 내려감. `Deform(p, stub)` = 말림 다음에 거치는 변형.

- **깨짐 방지**: 각도 상한 `남은 오른쪽 × sinθ ≤ maxBendDrop(0.5) × bendHeight`, 주름은 음영 위주(변위 1.5 이하), 뜯기 · 날아가기는 같은 함수. 가드 = 매 프레임 거친 격자(17×12)로 면적 비율(야코비안) 최솟값을 재서 `minJacobian` 0.3 미만이면 변형 세기를 이분 탐색으로 줄임(`guardAmount`, 인스펙터에서 보임). 기본값 최솟값 0.48.

- **연결**: `SettlementPopup`이 `ShowPerforation` · `CreateSequence(slotY, onStep, onSnap)` · `ResetTear`를 부름. `ReceiptCurl.LateUpdate`가 `ConsumeDirty`(가드 계산)를 부르고 값이 바뀌면 모든 그래픽을 다시 그림.

- **주의**: 씬에는 아직 안 붙어 있음 → 실행 때 `SettlementPopup.Awake`가 붙이므로 값 조정은 Play 중에만 남지 않는다 (에디터에서 `Paper`에 붙이면 저장됨).



#### ReceiptCurl · ReceiptCurlVertex · ReceiptPaperGraphic

[UI/ReceiptCurl.cs](../Scripts/UI/ReceiptCurl.cs) · [UI/ReceiptCurlVertex.cs](../Scripts/UI/ReceiptCurlVertex.cs) · [UI/ReceiptPaperGraphic.cs](../Scripts/UI/ReceiptPaperGraphic.cs)

- **역할**: 일일 정산 영수증 윗부분 말림 (UI 샘플 `SettlementReceipt`에서 그대로 가져옴, 네임스페이스만 `APC.UI`, 2026-11-20). `ReceiptCurl` = 종이 루트에 붙는 변형기(굽힘선 위 `curlLength` 구간을 반지름 `curlRadius`로 꺾고 남은 길이는 날개로 뻗음, 원근 · 광원 음영). `ReceiptCurlVertex` = 자식 Graphic(Image는 `ModifyMesh`, TMP는 `TEXT_CHANGED` 뒤 정점)을 같은 함수로 휨, 면이 기울면 글씨가 흐려짐. `ReceiptPaperGraphic` = 톱니 절단면 · 도트 질감 종이를 가로 띠로 잘게 나눈 메시로 그림(뒷면 색 따로).

- **연결**: `SettlementPopup.Update`가 `ReceiptCurl.degrees`를 정한다. `ReceiptCurl.Awake`가 자식 Graphic에 `ReceiptCurlVertex`를 붙인다 (실행 중 자식을 더하면 `RegisterChildren`).

- **절취선 (2026-11-23)**: `ReceiptTear`가 있으면 정점은 말림 → 뜯기 순서로 변형. `ReceiptPaperGraphic`의 `PaperFlat`은 절취선이 보이면 `EmitTornFlat` = 몸통 · 남는 조각 2벌 격자(절취선 줄 정점 중복, 가로 `perforationPitch` 12 간격, 절취선 위 `bendHeight` 구간은 세로 10 간격) + 양옆 V 노치 + 점선(안 뜯긴 곳) + 톱니 단면 · 테두리(뜯긴 곳).

- **주의**: 뒤로 넘어가는 말림이라 그리는 순서 = 루트(말린 부분) → 첫 자식 `PaperFlat`(평평한 부분) → 글씨. 말리는 구간에 글씨를 두지 않는다 (위 84 여백).



#### ObjectShopPanel

[UI/ObjectShopPanel.cs](../Scripts/UI/ObjectShopPanel.cs)
- **역할**: 사무실 컴퓨터 `오브젝트` 탭 = 오브젝트 구매 페이지 (M31-4, 2026-11-30, GDD 19b). 하위 탭 [기능] [꾸미기](`functionTab` · `decorTab`, 고른 쪽 `tabOn` 색) + 스크롤 카드 격자. 필수 오브젝트는 안 보임, 열리는 레벨 · 가격 순.
- **동작**: 카드 = `cardTemplate` 복제 — `Frame`(`ui_rounded_frame`, 상점은 늘 흰색 · 강화 색은 보관함 카드 M31-5) · `Icon`(`ObjectDefinition.icon`, 잠기면 `lockedTint`) · `Name` · `Info`(n×m칸 · 놓을 구역) · `Owned`(`가진 개수 n/최대` 또는 `Lv.N에 열림`) · `Buy`(`₩가격` / `잠김` / `최대`, `ObjectInventory.CanBuy`가 None일 때만 눌림). 사면 `ObjectInventory.Buy` → 카드 튐. 돈 · 레벨 · 보관함이 바뀌면 다시 그림.
- **연결**: 씬 `ObjectPage`(가로 `Body` · 세로 `BodyPortrait`, MCP로 만듦): 하위 탭 = 설비 줄 `Buy` 버튼 복제, `Scroll`(ScrollRect 세로) / `Viewport`(RectMask2D) / `Content`(GridLayoutGroup 칸 가로 250×340 · 세로 275×360, ContentSizeFitter) / `CardTemplate`(바탕 `ui_rounded_square` 크림). 탭 `ObjectTab` = `BeltTab` 복제.
- **M56-12 (2026-12-16)**: `ObjectPlacer.HintRect`가 있으면 놓을 물건(`HintId`) 카드만 보이고, 보관함에 있으면 `무료` → 누르면 `ContractPopup.CloseThen` 뒤 `ObjectPlacer.BeginWith`(닫으면 전화기로). 자리가 바뀌면 `Update`에서 다시 그림. `ContractPopup.CloseThen`은 public.
- **바뀜 (M56-3 보충, 2026-12-16)**: 주문 전화기 탭 `물류` · `쉼` · `꾸미기`가 이 페이지를 같이 쓴다 — `Category`(`SetCategory`), 쉼 = 놓는 구역이 휴게실(`ObjectZone.Rest`, `All` 빼고)인 기능, 물류 = 나머지 기능. [기능 | 꾸미기] 토글은 숨김.
- **주의**: 아이콘은 `ObjectIconBaker`가 카드 크림색 바탕으로 굽는다 — 카드 색을 바꾸면 다시 굽기.

#### PlacementLabels

[UI/PlacementLabels.cs](../Scripts/UI/PlacementLabels.cs)

- **역할**: 오브젝트 배치 화면 동안 시설 용량 글자(`Shelf` · `SharedStorage`의 `CountLabel`)를 숨김 (2026-12-15 사용자). 벨트 화면 이름 표시는 `conveyorBelt` 브랜치.
- **연결**: `ObjectPlacer.Begin/End`가 `Enter()` · `Exit()`. 씬 서비스(2026-12-21, 옛 정적 클래스 + Find) — `Registry<Shelf>` · `Registry<SharedStorage>`를 받아 훑는다.
- **주의**: 숨김은 GameObject 끄기라 줌아웃 숨김(TMP `enabled`)과 겹치지 않는다. 배치 중 새로 생긴 시설 글자는 안 숨겨진다.

#### ObjectPlacer

- **R6-3 나눔 (2026-12-21)**: `UI/Objects/ObjectPlacer.cs`(partial 아님) + 같은 폴더 클래스 9 — `ObjectPointer`(입력) · `ObjectRules`(몸체 · `CanPlaceAt` · 자리 찾기 · 벽 자리, `HasConflict` · `ConflictRect` 인스턴스) · `ObjectWallGeometry`(벽 겹침) · `ObjectWallPusher`(벽 밀어내기 · 따라 옮기기, 예약은 `Schedule`) · `ObjectRoutes`(동선 `Blocked`) · `ObjectEdits`(바뀐 목록 · `TryApply` · `Revert`) · `ObjectEditor`(고르기 · 끌기 · 선택 패널 버튼) · `ObjectOverlay`(바닥 그림, IDisposable) · `ObjectAutoFill`(`DebugFill` · `DebugPlaceAt`). 아래 옛 메모의 `ObjectPlacer.Edit` · `Apply` · `Walls`는 이 클래스들로 옮겨졌다.
- **M56-12 (2026-12-16)**: 첫 튜토리얼 — `HintRect`(정적, 월드 x · z): `HintId` 오브젝트는 몸체 가운데가 이 자리(0.3m 안)일 때만 놓임(`반짝이는 자리에 놓으세요`), 꺼낼 때 그 자리부터 찾고 카메라도 그 자리로, [확인] 뒤 연속 꺼내기 없음. `BeginWith(id, onEnd)` = 배치 화면 + 보관함에서 바로 꺼냄, 닫으면 `onEnd`(전화기 다시 열기).
- **2026-12-16**: `Snap(definition, …)` — `BeltAligned`(하차 팔레트 · 작업대 있는 보관함이 있는 오브젝트)는 짝수 칸 축 중심을 1m 격자에, 둘레 찾기 걸음도 1m(`Step`). 출구와 보관함 가운데 축이 같은 격자에 맞게.
- **2026-12-16 (입구)**: `CanPlaceAt` — 벽에 붙는 오브젝트끼리 입구 모델(`Exit` 렌더러, `DoorRect`) 바닥 사각형이 `DoorGap`(벽 한 칸 1m) 안으로 가까우면 못 놓음 — 입구 사이엔 항상 벽 하나. `WallDoor.width` = 입구 모델 폭 6m(벽이 입구와 안 겹침).
- **M54 동선 (2026-12-15)**: `ReachableZones`가 분류 작업대(`SortColorCells`)도 선반처럼 충돌체만 막음 — 몸체 전체로 막아 '동선을 막을 수 없어요'가 나던 것.
- **M54 (2026-12-15)**: `DebugPlaceAt(id, 자리, 방향)` = [최종 형태]가 정한 자리에 하나 놓기(`CanPlaceAt` + 작업 존 겹침 `ZonesOverlap`, 동선 검사는 뒤 `DebugFill`).
- **바뀜 (2026-12-15 사용자) [확인] 아이콘 · 하나씩**: `applyButton` · 씬 `UI/Apply` 삭제. `SelectPanel` = `Confirm`(HUD_IconCheck, 초록) · `Rotate`(HUD_IconUndo, 파랑) · `Remove`(HUD_IconClose, 빨강) 100 × 100 아이콘. `ConfirmSelected` = `Apply()`(이제 bool) → 고른 것이 보관함에서 꺼낸 새것이면 `NextSpot`(오른쪽 +x로 열린 바닥 끝까지 → `FindSpot`, 벽 오브젝트는 벽을 따라)에 같은 id · 단계를 하나 더 꺼내 고름. `PickCard`는 1개만(옛 연속 배치 줄 삭제), 바뀐 게 있으면 먼저 `Apply`. `Press`: 빈 곳은 바뀐 게 있으면 고른 채 유지, 다른 오브젝트를 잡으면 먼저 `Apply`(실패면 안 잡음). `RemoveSelected` 뒤 바로 `Apply`. `HintTarget` = 바뀐 게 있으면 [확인]. [시점 회전] · [되돌리기] 오른쪽 아래(가로 x −340 · −124, 세로 `OrientationRect` 오른쪽 기준).
- **바뀜 (2026-12-22) 벽 따라가기 검사**: `ObjectWallPusher.FollowWalls`(불러오기 · 확장 뒤)는 `ObjectRules.StillOnWall`(벽에 붙어 있는가)만 본다. 옛: `CanPlaceAt` 전체 — 하차 팔레트에서 몸체 밑으로 나가는 자기 벨트가 '벨트 위'로 걸려, 불러올 때 그 하차가 보관함으로 갔다(원본부터 있던 버그)
- **M53-7 벽에 붙는 오브젝트**: `ObjectDefinition.mount`(Left · Right)면 `SnapToWall` = 그쪽으로 열린 칸을 따라가 바깥 벽에 몸체 바깥 변을 붙임(끌기 · `FindWallSpot` 벽을 따라 60m), `OnWall` = 바깥 변이 열린 칸 끝이고 너머가 안 열린 칸(`CanPlaceAt` "왼쪽 바깥 벽에 붙여 놓으세요"), 회전 없음(`MountYaw` 0 · 180, [돌리기] 막음), 연속 배치 · 벽 겹침 · 벽 밀어내기 · [최종 형태] 채우기 제외, [적용] 동선 검사에서 장애물 아님(옛 모듈처럼 팔레트 위를 걷는다).
- **M53-8 벽 따라가기**: `PushOutOfWalls`가 먼저 `FollowWalls` — 벽에 붙은 오브젝트가 지금 자리에서 `CanPlaceAt` 실패(확장으로 벽이 밀림)면 같은 줄로 `SnapToWall` 해 새 칸 `Content`로 옮기고, 못 붙으면 보관함 + 토스트. 그 뒤 `WallDoor.MarkDirty` · 길찾기 · 알바 재계획.

- **안내 화살표 (2026-12-14, 사용자)**: 정적 `HintId`(튜토리얼이 넣음)가 있으면 카드 → [적용](바뀐 것 있음) → [닫기]를 가리킴(`HintTarget`). 그림 · 움직임은 `ModulePanel.CreateHintArrow` · `TapPoint`를 같이 씀.
- **M45-6 (2026-12-10)**: `CenterOnly`(프리팹에 `Shelf`) = 선반은 구역 정가운데에만(`CanPlaceAt` "선반은 구역 정가운데에만 놓아요"), 끌면 그 구역 정가운데로 붙음(`DragTo`), 보관함에서 꺼내면 화면 가운데에서 가까운 빈 구역 정가운데(`FindSpot`). 8 × 8 몸체라 구역 하나에 1개. 회전만. [적용] 동선 검사(`ReachableZones`)에서 선반은 몸체 대신 모델 조각 충돌체만 막음 — 안쪽 작업 자리에 갈 수 있게.
[UI/ObjectPlacer.cs](../Scripts/UI/ObjectPlacer.cs)
- **역할**: 오브젝트 배치 화면 (M31-5, 2026-11-30, GDD 19b). 사장실 컴퓨터 `배치` 탭(M33-1, 옛 HUD [배치] 팝업)의 [오브젝트 배치](`ContractPopupView.objectsButton`) → 팝업을 닫고 `Begin()`: 게임 멈춤(`OpenPopup`) · 레벨업 배너 치움 · `hideWhileActive`(카메라 · 배치 버튼) 숨김 · 화면 가운데에 가장 가까운 모듈 칸으로 `CameraRig.BeginTopDown(칸, PlacementCameraConfig 각도)`.
- **동작**: 위 [구역](`End` → `ContractPopup.OpenPlacement`) · [되돌리기](`Revert`) · [적용](`Apply`) · [닫기](`End`) — 적용 안 한 변경이 있으면 [구역] · [닫기]는 `DiscardConfirm`(벨트 철거 확인창 복제, [버리기] · [계속 배치]) 뒤 되돌리고 나감. 아래 보관함 카드 줄 = `ObjectInventory.Entries()`마다 `cardTemplate` 복제(Frame 색 = `stageColors` 흰 · 동 · 은 · 금, Icon · Name(2단계↑ `N단계`) · Count `×n`), 보관함이 바뀌면 다시 만듦, 비면 `emptyLabel`. 빈 곳 한 손가락 끌기 = `PanTopDown`, 두 손가락 · 휠 = `ZoomTopDown`(UI 위에서 시작한 포인터는 무시). 적용 · 되돌리기는 3단계.
- **구역 배치 뒤 팝 (M42-2, 2026-12-08)**: `Begin`이 모듈 중 DOTween이 돌고 있는 것(구역 배치 [적용]의 `FacilityPop`)을 `FacilityPop.Play(...).SetUpdate(true)`로 다시 재생 — 팝이 멈춘 시간(팝업 timeScale 0)으로 돌아 이 화면에서 크기 0(빈 구역)으로 보였다.
- **벽 밀어내기 (2026-12-03, [UI/ObjectPlacer.Walls.cs](../Scripts/UI/ObjectPlacer.Walls.cs))**: 놓인 오브젝트 모델(렌더러)이 벽(`SiteWalls.Root` + 모듈 `Walls`의 켜진 메시)과 겹치면 벽 두께 축으로 모듈 가운데 쪽, 벽 안쪽 면을 넘는 첫 0.5m(`ObjectDefinition.Cell`, 2026-12-15 전엔 1m) 격자선에 몸체 바깥 끝을 맞춘다(다른 축은 `Snap`). `SiteGrid.OnMoved` · `OnUnlocked`(세이브 불러오기 끝 `NotifyMoved` 포함) · 배치 화면 `End` 뒤 팝 연출 시간 + 0.1초(unscaled)에 한 번, 배치 화면 중엔 안 함. 옮기면 `StaffNav.NotifyObstacleChanged` · 알바 `Replan` · `Reshadow`, 로그 `벽에 박힌 …를 안쪽으로 옮김`. 모듈 밖으로 나가면 멈춤, 다른 오브젝트와 겹침은 안 봄. 모델 범위(`TryVisualBounds` · `LocalVisual`)에서 글자(TMP) · 그림(`SpriteRenderer`)은 뺌(`IsLabel`, 2026-12-11 — 쓰레기통 머리 위 글자 3.2m가 휴게실 모서리 벽에 닿아 쓰레기통이 가운데 간식 테이블 위로 밀리던 것).
- **벽 겹침 (M43-1 · 2, 2026-12-08)**: `OverlapsWall(정의, 자리, yaw)` = 정의별 모델 로컬 범위(`LocalVisual` — MeshFilter 범위, 높이 0.05 미만 제외, 캐시)를 yaw로 돌려 `WallBounds`(프레임당 1번)와 겹치는지. `CanPlaceAt`이 겹치면 "벽과 겹쳐요" + 벽 범위 빨간 칸. `PushOut`이 끝나도 겹치면 둘레 1~6칸(`WallEscapeSearch`)에서 `CanPlaceAt` 통과하는 가장 가까운 칸으로, 없으면 경고 로그. **바뀜** (2026-12-08 사용자 "모서리가 빡빡"): 벽 목록 = `Wall`(범위 상자 + 곡선 충돌체). 사무실 모서리 `OfficeWall_corner_XY`는 짝 `CornerCollider_corner_XY`(MeshCollider)를 달아, 상자 겹침 뒤 `TouchesCurve`(`Physics.OverlapBoxNonAlloc`, 먼저 `SyncTransforms` — 배치 화면은 시간이 멈춤)로 곡선에 실제로 닿을 때만 겹침. 상자는 1.6m 정사각이라 안쪽 구석까지 막았다.
- **휴게실 방 안쪽만 (2026-12-12, 사용자 테스트)**: 휴게실은 모듈(12m)보다 방이 작아 벽 밖 띠에 놓였음 → `CanPlaceAt`이 구역 `Rest`면 `RoomRect`(네 옆벽 `OfficeWall_side_*` — 켜진 벽은 안쪽 면, 꺼진 벽은 모듈 끝) 안이어야 함, 아니면 "휴게실 벽 안에 놓으세요" + 방 범위 빨간 칸. 사무실 · 사장실은 그대로.
- **시점 회전 (M43-3, 2026-12-08)**: `viewButton` = 씬 `UI/ViewRotate`([되돌리기] 복제, 위쪽, 글자 "시점 회전") → `CameraRig.RotateClockwise`(HUD ↻와 같음). `Begin`은 `BeginTopDown(..., turns: true)`.
- **안 지키는 존** (2026-12-08, 사용자): `Unguarded(zone)` = `PurchasePad` · `ContractPC`(방 컴퓨터, 알바 안 감) — `CanPlaceAt`의 작업 자리 덮음/덮임 · `ZoneRects`(그리기 포함)가 쓴다. 동선 검사(`Counts`)는 컴퓨터를 **센다**(플레이어가 닿아야 함) — `ReachableZones`에서 컴퓨터 작업 자리만 1m 넓혀 본다(작업 자리가 제 책상 몸체 + 반경 안에 다 들어가 늘 못 간다고 나오던 것). [적용] 막힘 문구 "…작업 자리에 갈 수 없어요"(옛 "알바가").
  - 주의: `Module_Office` 안 6개(자판기 · 책장 2 · 쓰레기통 · 소파 · 소파 탁자)는 모델 위치가 단독 프리팹과 달라(모듈 안 = 원점에서 0.3~0.9m 안쪽) 세이브를 불러오면 벽 쪽으로 밀려 박혔다 — 이 처리가 불러온 뒤 안쪽으로 옮긴다
- **편집** ([UI/ObjectPlacer.Edit.cs](../Scripts/UI/ObjectPlacer.Edit.cs), M31-5 2단계): 실제 오브젝트를 바로 움직이고(게임 멈춤), 처음 건드릴 때 원래 부모 · 자리 · 회전을 `edits`에 남긴다(새것 `isNew` · 뺀 것 `removed`, 3단계용). 카드 누르기(`PickCard`) = `ObjectInventory.Take` → 화면 가운데 칸에 프리팹 생성(그 모듈 `Content` 아래, 강화 선반은 다음 프레임 `Stage` · 용량 되살림). 누르기(`Press`) = 차지 칸 안이면 고르고 끌기(`DragTo` = 1m 칸 맞춤 `Snap`, 화면 가장자리 `edgePan`이면 카메라 밀기), 떼면(`EndDrag`) 그 모듈 `Content`로 옮겨 붙임, 빈 곳이면 고르기 풀고 카메라. `SelectPanel`(오브젝트 위 `selectPanelOffset`) [돌리기] = 90° + 다시 칸 맞춤 → 제자리에 못 놓으면 `FindRotateSpot`이 가까운 칸부터 `rotateSearch`(3칸 `임시`) 고리를 훑어 놓을 수 있는 곳으로 옮겨 돌리고(그 모듈 `Content`로 다시 붙임), 없을 때만 안 돌림(M39-1, 2026-12-04) · [빼기] = 보관함 +1(단계 유지), 새것은 지우고 원래 것은 끔(상자는 [적용] 때 삭제) — 필수는 [빼기] 숨김. **못 놓는 배치는 미리 막음** (M31-5 3단계): 끄는 동안만 빨강, 못 놓는 곳에서 떼면 `lastValid`(마지막으로 놓을 수 있던 자리)로, 카드에서 꺼낼 땐 `FindSpot`(화면 가운데부터 고리 모양으로 `spotSearch` 8칸)이 자리를 못 찾으면 안 꺼냄. **바뀜** (2026-12-01, 버그): 겹침 · 경계 · 고르기 = 몸체(`Body` — 원점 가운데 `size` 사각형, M32-3)만, 작업 자리는 칸 수에 안 듦. 대신 몸체가 다른(놓인 오브젝트 포함) 작업 존을 덮거나 내 존(`ZoneRects` — 놓인 것은 자기, 새것은 프리팹의 InteractionZone)을 다른 몸체가 덮으면 못 놓음, 존끼리 겹침은 됨. 격자 = 몸체 칸 + 실제 존 사각형(연하게). **그림자** (2026-12-01 바뀜, 놓을 때 다시 그려져 렉처럼 보임): 고른 오브젝트는 `BakedShadows.Excluded`로 그림자에서 빠짐 — 고르면 바닥 그림자가 바로 지워지고, 고르기를 풀거나 되돌림 · 적용 · 닫기 때 `Reshadow` → `BakeNextFrame`(한 번만 굽기)으로 다시 그림.
- **적용 · 되돌리기** ([UI/ObjectPlacer.Apply.cs](../Scripts/UI/ObjectPlacer.Apply.cs), M31-5 3단계): `Apply` = 필수(`required`)가 모두 놓였는지(M46-3: 보관함에 빠져 있는 것만 — 방을 안 지었으면 컴퓨터도 없음) → 동선(`RouteBlocked`) → 뺀 것 `Shelf.ClearCargo` · `SharedStorage.ClearCargo` 후 지움 · `StaffNav.NotifyObstacleChanged`(전 · 후 자리 둘레 A* 다시 굽기) · 알바 `Replan` · `SiteExpansion.MovePadToPiggy` · 기록 비움. `Revert` = 새것 → 보관함 · 지움, 뺀 것 → 다시 켜고 보관함에서 뺌, 옮긴 것 → 원래 부모 · 자리 · 회전. 동선 = 0.5m 격자에서 열린 모듈 − 오브젝트 몸체(`BodyOf`) − 벨트(`ConveyorBelt.BlockRects`)를 사람 반지름(`beltWalkerRadius`)만큼 키워 막고, 가장 큰 덩어리에 닿는 작업 존 — 시작(`BeginEditing`) 때 닿던 존 · 오브젝트의 존이 하나라도 안 닿으면 막힘(발판 `PurchasePad` 제외). 막히면 그 존 쪽으로 카메라 + 막힌 존 전부 `blockedRects`에 담아 격자에 빨갛게 깜빡(`Blink` · `AddFrame`, 2026-12-02) — 오브젝트를 다시 잡을 때(`Press`가 오브젝트에 맞음) · 적용 · 되돌리기 · 닫기 때 지움(빈 곳 끌기 = 화면 이동은 안 지움). `CanPlaceAt`이 겹침 · 작업 자리 막힘으로 실패하면 걸린 상대 사각형(`conflictRect`)에 빨간 테두리. shortcut: 모듈 고정 소품 · 벽은 막는 것으로 안 셈(벨트 설치 `facilityRects`와 다름). 판정 `CanPlace` = 열린 모듈 안 · 경계 안 · `ObjectZone` 허용(모듈 id 앞글자 → 구역, shortcut) · 다른 `PlacedObject`와 안 겹침 · 벨트 경로 칸(0.25m씩 따라가며) · 오브젝트가 아닌 `InteractionZone`(발판 `PurchasePad` 제외) — 안 되면 이유 문자열. 격자 = 고른 오브젝트 밑 모듈 1m 선 + 몸체 칸(초록 `okColor` / 빨강 `badColor`) + 상호작용 존 사각형(`workAlpha` 연하게), 재질 = 벨트 오버레이 재질 복제. 동선 격자는 칸마다 열린 모듈만 보고, 장애물은 덮는 칸만 지운다(2026-12-03, 10ms → 3ms). **디버그 `DebugFill(ids, counts)`** (id마다 counts개까지, **바뀜 M53-10**: 빈 바닥 칸도 채우고 빈 바닥은 구역 거르기 안 함, 벽 오브젝트는 `TryFill`이 `FindWallSpot`으로 그 줄 벽에) (static, 2026-12-03 DebugMenu [최종 형태]): 막 지은 구역의 팝을 끝내고(`DOKill(true)` — 크기 0 부모 아래 생성 방지) 열린 구역마다 1m 칸 × 4방향을 훑으며 구역이 맞는 id를 돌아가며 `CanPlaceAt` → 생성 → `ReachableZones`로 전에 닿던 존 · 새 존을 못 가게 되면 도로 지움. id마다 `maxCount`까지, 보관함에 있으면 `Take`.
- **연결**: 씬 `HUD Canvas/ObjectPlacer`(MCP로 만듦): `UI` = 버튼 4개(벨트 화면 `Save` 복제, 위 오른쪽) · `Hint` · `Bar`(아래 300, 가로 ScrollRect · `Content` HorizontalLayoutGroup · `CardTemplate` = 상점 카드 복제 200×260 + Button) · `Empty`. 팝업 `PlacementTabs`(가로 = 판 위 오른쪽, 세로 = 집게와 X 사이 128 × 2).
- **바뀜** (2026-12-02, UI): 버튼 4개를 보관함(`Bar`) 바로 위 오른쪽으로(아래 기준 y = 바 높이 + 20). 안내(`Hint`) = **토스트** `UI/Toast`(위 가운데, 캡슐 = `Border` · `Fill`(HUD_Capsule) + `Glow`(HUD_Glow) + `WarnIcon`(HUD_IconWarn) + 글자, 가로 레이아웃 · 크기 맞춤) — `Hint(text, warn)`가 팝 → `toastSeconds`(2.2초) 뒤 사라짐, `warn` = 삼각 아이콘 · 연붉은 판 · 붉은 테두리 · 붉은 글로우(그라데이션). 캡슐 PPU 배율은 띄울 때 높이로 맞춤. 시작 안내 · `[적용]을 누르면 반영돼요` · `되돌렸어요` 삭제. **조작 안내** `UI/ControlsHelp`(검정 45% 판, 안쪽 여백 28 · 32 · 20 · 20): 이동(HUD_IconMove) · 배치(HUD_IconDrag) 두 줄. 가로 · 세로 배치는 `OrientationRect`(씬 값 = 가로): 토스트 = 가운데 기준 가로 +180(위 1/3) · 세로 +300, 조작 안내 = 가로 보관함 위 왼쪽 · 세로 버튼 줄 위 오른쪽 벽. 버튼(가로 · 세로 공통): [되돌리기] 회색 + HUD_IconUndo, [적용] 초록 + HUD_IconCheck, [닫기] 빨강 + HUD_IconClose, 글자 자동 크기(24~38, 줄바꿈 없음). 토스트 문장 사이 ` — `는 줄바꿈으로 바꿔 보여 줌. 보관함 `Bar` 위 변 = `HazardEdge`(HUD_HazardStripe 노랑 · 검정 사선, Tiled, 높이 12).
- **바뀜** (2026-12-03, UI 시안 B): [닫기] = 오른쪽 위, [구역 배치] = [닫기] 왼쪽. 조작 안내 = 왼쪽 위(가로 · 세로 공통). [되돌리기] [적용] = 보관함 위 오른쪽(폭 200 · 300) — 세로는 화면 폭을 1 : 2로 나눔(`OrientationRect`). 배치 화면 동안 `hideWhileActive`로 `CameraButton` · `LevelHud` · `CashHud` · `PartDialHud`를 숨김.


#### FacilityPanel

[UI/FacilityPanel.cs](../Scripts/UI/FacilityPanel.cs)

- **M53-4**: 선반 카드를 모듈로 묶지 않음 — 이름 `{색} 선반 n번`(부지 전체 번호), 휴게 물건은 `휴게 · ` 앞말.
- **2026-12-11**: 색 필터 글자를 `Start`에서 선반 이름 앞말로 바꿔 씀(씬 글자 `갈색` → `빨강`, 씬은 안 고침).
- **M50-9**: [전체] 필터에 `휴게실 · 쓰레기통 n번` 카드(`TrashBinZone`) — 비용 = 휴게 물건과 같음(`restStageCosts` ₩300 · 750), 글 `쓰레기 최대 12 → 20`, `MaxStageOf`로 3단계에서 `최대`. 아이콘은 `GetComponentInParent<PlacedObject>`.
- **M46-8**: [전체] 필터에 휴게 물건(`RestSeat`) 카드도 — 비용 `EconomyConfig.restStageCosts`, 글 `회복 +0% → +20%`. 선반 비용 ₩150 · 450 · 1,200
- **역할**: 사무실 컴퓨터 `설비` 탭 = **선반별 강화** (GDD 7.3 · 19b, **M31-7 2026-11-30: 선반 카드 격자** — 옛 M31-2 줄 목록 · M16-3 모듈 단위). 놓인 선반마다 카드 한 장, 위 색 필터 [전체 · 갈색 · 초록 · 파랑 · 보라](`filterButtons` ↔ `filterIds` 오브젝트 id). 레벨 제한 · XP 없음, 지갑 돈만.

- **동작**: 탭이 켜질 때 · 필터를 바꿀 때 `cardTemplate`(구매 페이지 카드 복제: Frame · Icon · Name · Info · Owned · Buy)을 다시 만든다. Name = `보관 구역 N · 색 M번`(N = SiteGrid 배치 순서 중 선반이 있는 모듈, M = 그 모듈 안 같은 색 순서), Info = `상자 6 → 8` / `상자 12개 (최대)`, Owned = `N단계 · 상자 지금/용량`, Frame 색 = `stageColors`(흰 · 동 · 은 · 금 — ObjectPlacer 보관함 카드와 같게). 사면 `Wallet.TrySpend` → `Warehouse.RaiseShelfStage(shelf)` → 카드 튐. 비용 = `EconomyConfig.shelfStageCosts` **150 · 300 · 600**(4단계, 단계 수 = 길이 + 1). 선반이 없으면 `emptyLabel`.

- **연결**: 씬 `FacilityPage`(가로 · 세로) = `ObjectPage` 복제(하위 탭 → 색 필터 5개, `Empty` = 옛 페이지 `Label` 복제). 옛 `FacilityPage`(줄 템플릿)는 지움.

- **주의**: 씬 `ContractPopup`의 `FacilityPage`에 MCP로 붙였다 — Build Site 빌더에는 없다.



#### UpgradePanel

- **M56-8 (2026-12-16)**: 전화기에서만 셋째 줄 `지게차`(`FillForklift` — `n대 (보관함 m)`, `ObjectInventory.Buy(ForkliftId)` → 보관함, 막힘 `Lv.4 해금` / `최대 대수`). `ObjectShopPanel`은 지게차 카드를 뺌. 전화기 트럭 탭 제목 `트럭 · 지게차 주문`(`ContractPopup`)
- **M56-7 (2026-12-16)**: 전화기(`OpenedDesk == Phone`) = [+1대]만 · 대수, 모형 탁자 = [강화]만 · `s단계 효과 → 다음 효과`(상차 = 갈색 싣는 수 · 돌아옴 · 1개 싣는 초, 하차 = 상자 · 돌아옴). `FillTruck` 하나로 두 줄
- **M56-6**: 둘째 줄 `하차 트럭`
- **M56-5 (2026-12-16)**: 트럭 탭 = `상차 트럭` 한 줄(`n대 · s단계 상차장 m곳 × 최대 k대`, [+1대 ₩] · [강화]). 막힘 글 `최대 대수` / `상차장 더 필요`. 전화기에도 [트럭] 탭이 늘 보임

[UI/UpgradePanel.cs](../Scripts/UI/UpgradePanel.cs)

- **2026-12-12 (사용자: 트럭 구매 · 강화 분리)**: `truckPage`면 `RefreshTrucks` — 상차 칸이 있는 색(`OutboundBay.Company`)마다 한 줄(`MakeTruckRow`: 0번 = 씬 Row0, 그 아래 Row0 복제를 Row0 → Row1 간격만큼, [+1대] 버튼을 왼쪽에 복제해 [강화]). `TrucksChanged` 구독. 옛 `PlayerUpgradeKind.Truck` 한 줄 삭제.
- **M46-7**: 스탯 탭 3번째 줄 **작업 속도** — 씬에 없어 `Awake`에서 Row1* 자식을 Row2*로 복제해 한 줄 아래(가로 · 세로 판 모두)
- **M46-5 (2026-12-11)**: `truckPage` 줄 = 상차 트럭 단계(값 = 갈색 싣는 수). [트럭] 탭은 사무실 PC + **상차 트럭을 사기 전엔 사장실 PC에도**(`ContractPopup.BossTabs`)

- **역할**: A책상 `스탯` 탭 페이지 (GDD 5.1, M11-3). 줄 2개 **적재량 · 이동 속도** (M33-2, 씬 줄 이름 `적재 도구` → `적재량`. M32-1의 한 줄 `FillPlayer`는 삭제). `truckPage`를 켜면 B책상 `트럭` 탭 — 첫 줄만 하차 트럭 단계(값 = 갈색 기준 상자 수), 둘째 줄 숨김 (씬 `TruckPage` = `UpgradePage` 복제, M16-4): `지금 이름 값 → 다음 이름 값` + 버튼(`₩비용` / `Lv.N 해금` / `최대`). 돈 · 레벨이 바뀌거나 탭이 켜지면 다시 그린다.

- **동작**: 버튼 → `PlayerUpgrades.TryBuy`(보유 재화 · XP +3), 성공하면 값 글자가 튐. 열고 닫기 · 게임 멈춤은 `ContractPopup`.

- **주의**: Build Site가 `ContractPopup` 안에 만든다 (`BuildUpgradePage`). 옛 `UpgradePopup`(따로 뜨던 팝업) · `UpgradeDesk`(사무실 책상)는 M11-3에서 삭제 — 스크립트 GUID는 `UpgradePanel`이 이어받음.



#### TapHint

[UI/TapHint.cs](../Scripts/UI/TapHint.cs)

- **역할**: 튜토리얼 손짓 화살표(정적) — `CreateArrow` · `TapPoint`(콕콕 누르는 자리) · `Show(ref 화살표, 부모, 대상)`. `ObjectPlacer`(카드 → [확인] → [닫기]) · `ContractPopup`([배치] 탭)이 쓴다.
- **R6-4 (2026-12-21)**: 옛 `ModulePanel.Hint`에서 누르기만 옮김. 옛 칸 지도 `ModulePanel`(partial 3파일 2,135줄) · `ModuleCell`(372줄)은 삭제 — 모듈이 사장실(고정) 하나뿐이라 옮기기 · 회전 · 보관함 · [적용]을 쓸 길이 없었다(GDD 4.4). 같이 지운 것: `SiteGrid.Place` · `ReturnModuleToEmpty` · `RestoreEmptyTile`, `SiteExpansion.Inventory` · `NotifyPlaced` · `EnsureOwned` · `NotifyShopChanged`, `ForkliftYard.Close` · `ForkliftYards.Closing`(`Open` = 자리 1개 이상), `StaffService.ReturnAllKeys`, `ObjectPlacer` [구역 배치](`zoneButton` · `ToZones`) · `ContractPopup.OpenPlacement`, Game 씬 `ModulePage` 2벌 · `ModuleDiscardConfirm` · `ObjectPlacer/UI/ZoneButton`.

#### ContractPopup

- **R6-4 (2026-12-21)**: 모형 탁자 `배치` 탭(`Tab.Place`, 옛 `Tab.Module` · 필드 `placeTab` ← `moduleTab` `FormerlySerializedAs`)은 페이지가 없다 — 누르면 `CloseThen(objectPlacer.Begin)`. 튜토리얼이 `Tab.Place`로 잠그면 첫 탭(`설비`) 페이지를 보이고 `배치`만 눌림, `ObjectPlacer.HintId`가 아직 안 놓였으면 `UpdatePlaceHint`가 [배치] 탭에 손짓(`TapHint`). 닫기 확인창 · `FlushPending` · `LayoutModules` 삭제, `CloseThen(then)` 인자 하나.
- **바뀜 (M56-3, 2026-12-16)**: 책상마다 탭 — 컴퓨터 `스탯`, 모형 탁자 `설비 | 트럭 | 배치 | 벨트(Lv.3~)`, 전화기 `트럭 | 물류 | 쉼 | 꾸미기`(보충: `Tab.Rest` · `Tab.Decor` = `Wire`에서 `ObjectTab` 복제한 `ContractPopupView.RestTab` · `DecorTab`, 페이지는 `ObjectPage` 같이 씀 → `SelectTab`이 `ObjectShopPanel.SetCategory`), 인사 책상 `공고 | 배치 | 목록`. `BossTabs` 삭제(`ShowView` switch), `OpenPlacement` = 모형 탁자 [배치], [오브젝트 배치] 버튼은 모형 탁자에서만.

- **바뀜 (M55-1, 2026-12-16 사용자)**: 사장실 `구역`(구역 구매) 탭 삭제 — `Tab.Zone` · `ContractPopupView.ZoneTab` · `zoneShopPage` · 제목 `구역 구매` 삭제, `ZoneShopPanel.cs`와 씬 `ZoneShopPage`(Game · RenderingTest · TycoonTest, 가로 · 세로) 삭제. 사장실 탭 = `스탯 | 배치 | 벨트 | 오브젝트 | 트럭(선물 전)`.

- **M50-13 인사 담당실 3탭**: `공고 | 배치 | 목록`(옛 `고용 | 명부`) — `Wire`에서 명부 탭 버튼을 복제해 `ListTab`(`목록`)을 만들고(ZoneTab처럼) 글자를 `공고` · `배치`로. `Tab.List` = 페이지는 RosterPage를 같이 씀(`pages[i] == pages[index]`로 켬, `RosterPanel.SetListMode`). 제목 `알바 공고` · `알바 배치` · `알바 목록`. 지도(모듈 자리 아이콘)는 안 만듦(사용자 2026-12-14).

- **M48-1 (2026-12-11)**: 잠금 탭이 **있는 컴퓨터면 어느 방이든** 그 탭으로 열고 잠금(`LockedHere`, 옛: 사장실만), 그 탭이 없는 컴퓨터는 안 잠금(갇히지 않게). `OpenedDesk` 공개.
- **M46-11 (2026-12-11)**: `Tab` public, 튜토리얼 잠금 `TutorialTab` · `SetTutorialTab(tab)` — 정하면 사장실은 그 탭으로 열리고 다른 탭 `interactable` false(`ApplyTutorialLock`, 닫기 버튼 잠금은 2026-12-14 삭제 — `ShowView` · 열린 채 바꾸면 바로 그 탭). 씬 트럭 탭 `Row0Name` 글자 `하차 트럭` → `상차 트럭`(가로 · 세로).
- **M46-2 (2026-12-11)**: 사는 곳 = 사장실 — 사장실 `스탯 | 구역 | 배치 | (벨트) | 오브젝트`, 사무실 `설비 | 트럭`(강화만). `구역`(`Tab.Zone`, 제목 `구역 구매`, 페이지 `ZoneShopPage`)은 `배치` 탭 버튼을 `Wire`에서 복제한 `ContractPopupView.ZoneTab`(씬엔 없음), `배치`(`Tab.Module`) = 늘 칸 지도. `placementMode` 삭제, [오브젝트 배치]는 사장실에서만.
- **M31-4 (2026-11-30)**: 탭 8번째 `Object`(`objectTab` · `objectPage` = `ObjectShopPanel`, 제목 `오브젝트 구매`) — 사무실 컴퓨터 탭 = `설비 | 트럭 | 구역 | (벨트) | 오브젝트`(최대 5개, 가로 탭 자리 `TabY` 5칸).
- **M30-2 (2026-11-30)**: `Open(Desk)` — 인사 담당실 `고용 | 명부`, 사무실 `설비 | 트럭 | 구역 | 벨트`, 사장실 `스탯`(옛 `Open(deskB)` A · B책상).
- **M33-1 (2026-12-01)**: HUD [배치] 버튼(`PlacementHudButton`) 삭제 → 사장실 컴퓨터 탭 `스탯 | 배치`. 사장실로 열면 `placementMode` = true — `모듈` 탭 자리 글자 `배치`, 페이지 = 칸 지도(`ModulePanel`, [오브젝트 배치] 보임), 그 탭에서만 제목 `구역 배치`. `OpenPlacement()` = `Open(Desk.Boss, Tab.Module)`(오브젝트 배치 [구역 배치]가 부름). 사무실 `구역` 탭은 그대로 구역 구매.
- **M28-2 (2026-11-29)**: `모듈` 탭 자리 = 컴퓨터에선 **구역 구매**(`ZoneShopPage`, 탭 글자 `구역`), HUD [배치]로 열면(`OpenPlacement`, 탭 없음 · 제목 `구역 배치`) 칸 지도(`ModulePanel`). `placementMode`가 `SetViewArrays`의 페이지를 고른다.
[UI/ContractPopup.cs](../Scripts/UI/ContractPopup.cs)

- **역할**: 사무실 책상 팝업 — 두 책상이 같이 쓴다. **A책상 `고용 | 배치 | 스탯`**(스탯 = `upgradeTab` · `UpgradePanel`), **B책상 `설비 | 트럭 | 모듈`** (GDD 4.3, M16-2 2026-11-18). 열려 있는 동안 게임이 멈춘다. 고용 탭(`HirePanel`)은 고용해도 열린 채다.

- **모양** (2026-11-19, UI 샘플 `ClipboardScene` 방식): `Panel` = 나무 판 + 위 가운데 `MetalClip`, 그 안 `PaperStack` = `PaperBack2` · `PaperBack1`(살짝 기움) · `TabsBehind` · `PaperFront`(페이지 6개 · `SheetTitle` · `SheetDesc` · 구분선) · `TabsFront`. 탭은 오른쪽 가장자리 인덱스 탭(왼쪽 12가 종이 밑, 탭마다 색 = 씬에 칠한 색). 둥근 모서리 = `UISprite` Sliced의 `pixelsPerUnitMultiplier`(판 0.15 · 종이 0.22 · 탭 0.5, 작을수록 둥긂). 스탯 · 트럭 페이지는 줄마다 테두리 칸 `RowNBox`. 씬에서 MCP로 만듦 (빌더 코드에 없음).

- **동작**: `Open(deskB)` → `modulePage.Begin()`(지금 배치를 미니맵에) → 그 책상 탭 3개만 켜고 위에서부터 세 자리(`tabY` = 처음 고용 · 배치 · 스탯 자리, `Awake`에 저장)에 놓음 → 고용 / 설비 탭 → `GameManager.OpenPopup`. `SelectTab(Tab, instant)`이 페이지를 켜고 끄고 제목 · 설명을 바꾼다. 선택 탭은 `tabsFront`로 옮겨 앞으로 나오며 1.03배 · 밝게, 나머지는 `tabsBehind`에서 7 들어가 0.97배 · 어둡게(0.84). 탭을 바꾸면 새 페이지가 아래 16에서 떠오르며 페이드(`CanvasGroup`, 없으면 붙임), 앞 종이 셔플(들림 → 흔들림 → OutBack 착지) · 뒤 종이 흔들림, 제목 튐. 이미 선택된 탭을 누르면 탭만 튐. 셔플 동안(0.42초)은 앞 종이 안의 `RectMask2D`(명부 목록 · 모듈 도면)를 스텐실 `Mask`로 바꿔 끼우고 끝나면 되돌린다(`SwapToStencil`, 그래픽 없는 마스크는 보이지 않는 모양 Image를 붙임) — RectMask2D는 회전을 지원하지 않고, 끄기만 하면 스크롤 영역 바깥 내용이 잠깐 보였다 (2026-11-26, 가로 · 세로 공통, 연달아 바꾸면 앞 마스크부터 되살림). 닫기(X) 버튼은 `Awake`에서 `closeButtonScale` 1.875배(1.5 → × 1.25, 배치 기억 전). 설비 · 트럭 페이지는 지금 '준비 중' 글자만 (M16-3 · M16-4, 씬에서 MCP로 만듦 — `FacilityTab` · `TruckTab` = `ModuleTab` 복제). 도장 · 안내 글자 묶음(`stampArea`)은 고용 탭에서만 보인다. `Close` → `modulePage.Apply()`(모듈 재배치 적용) → 닫힘 연출이 끝나면 `ClosePopup`. 트윈은 `SetUpdate(true)`.

- **세로 화면** (2026-11-26 코드 배치 → 2026-11-27 씬 `BodyPortrait`, UI 시안 `office_clipboard_ui_mobile`): 판 · 종이 · 고용 카드 · 도장 받침 · 스탯/트럭/설비 줄 · 명부(카드 398×230, 2열)는 모두 `BodyPortrait` 씬 값 — 바꾸려면 `BodyPortrait`를 켜고 직접 고친 뒤 다시 끈다. 아직 코드([UI/ContractPopup.Portrait.cs](../Scripts/UI/ContractPopup.Portrait.cs)): 아래 가로 인덱스 탭(`PlaceTabs`: 가로 탭을 -90° 돌려 길이 `tabLength` 130, 보이는 탭 수로 종이 더미 폭을 나눠 채움(사이 `tabGap` 12), 세로에서만 Sliced(`Index` 스프라이트 테두리, `tabRound` 1.4), 윗변이 종이 밑으로 `portraitTabTuck` 28(안 고른 탭 +7), 글자 +90° 자동 크기 22~38 — 인스펙터 `세로 인덱스 탭`, Play 중 바꾸면 `OnValidate`로 바로 반영) · 모듈 탭(`LayoutModules` → `ModulePanel.Layout(portrait, …)`, 가로도 같은 함수). 세로에서는 탭을 바꿀 때 `stampArea`(받침 · 도장)도 앞 종이와 같이 셔플된다. 값은 모두 `임시`.

- **화면 한 벌 분리** (2026-11-27, 세로 UI 분리 1단계): 판 · 탭 · 페이지 · 종이 · 도장 참조 26개는 `Body`의 `ContractPopupView`로 옮겼다. ContractPopup은 `landscapeView`(`Body`) · `portraitView`(`BodyPortrait`, 2단계)를 들고 지금 화면 `view`를 거쳐 읽는다(옛 필드 이름 = 속성). `Awake`가 화면마다 `Wire()`(닫기 · 탭 · 벨트 버튼 연결, 탭 색 · 가로 탭 자리는 `ContractPopupView.TabColors` · `TabY` · `TabX`에 기억, `ModulePanel.Build`, 닫기 버튼 배율). `portraitView`가 있으면 `SetLayout`은 코드 배치 대신 `view`만 바꾸고, `Open` · 열린 채 회전(`LateUpdate`)은 `ShowView(tab)` = 그 화면을 켜고 같은 책상 탭 · 같은 탭 페이지를 바로 보인다(이전 화면은 끔). 모듈 탭(`LayoutModules`)과 세로 탭 자리(`PlaceTabs`, 책상마다 탭 3 · 4개)는 아직 코드 — 둘 다 **화면을 켠 뒤** `Canvas.ForceUpdateCanvases` 하고 읽는다(꺼진 화면의 RectTransform 크기는 회전 전 값이라 탭이 1108로 넓어지고 모듈 도면이 삐져나갔음).

- **`BodyPortrait`** (2026-11-27 2단계): `Body` 복제에 그때의 세로 배치 코드를 에디터에서 한 번 적용해 씬 값으로 굽기(`BakePortrait`, 캔버스 1080×2340 기준, 도장 받침 `StampTray`도 씬 오브젝트로). 명부 카드 템플릿 = 세로 카드(398×230, 2열). 씬에서는 꺼 둠.

- **화면 비율** (2026-11-27): 판 `Panel` · `BoardShadow`는 가운데 고정 크기(가로 1500×900 · 세로 1032×1560, 그림자 +20 × +8 · y −14) — `OrientationCanvasScaler` 동적 Match가 기준 해상도(1920×1080 · 1080×2340)를 늘 화면 안에 넣으므로, 남는 곳은 판 바깥 여백이 되고 판 안 모양은 모든 비율에서 같다. **판에 비율 Anchor를 쓰지 않는다** — 넓은 화면에서 판만 늘어나 안쪽 고정 크기 칸과 어긋남(트럭 [구매]가 줄 상자 밖으로 나갔음).

- **가로 도장 받침** (2026-11-27, 씬 값): `Body/.../StampArea/StampTray` = 세로 받침 복제를 오른쪽 세로 칸으로 — 판 왼쪽 아래 기준 (1143, 88) 300×532(카드 아래선과 맞춤, [새로고침] 아래), 위에서부터 제목 `고용 승인 도장`(36, 가운데) · `Hint` `끌어서 카드에 찍기`(26) · 둥근 칸 `Slot` 240 위에 도장 200(중심 1293, 294). 가로에서는 탭을 바꿀 때 받침이 종이와 같이 흔들리지 않는다(`ShufflePaper`가 세로에서만 `stampArea`를 흔듦).

- **주의**: 루트 오브젝트는 항상 켜 두고 자식 `body`만 켜고 끈다 (꺼져 있으면 `Instance`가 등록되지 않음). Build Site(`SiteBuilder.BuildContractPopup`)는 옛 필드 이름(`body` · `hireTab` 등)으로 ContractPopup에 참조를 넣으므로 지금 구조와 안 맞는다. Build Site가 UI를 통째로 다시 만든다 — 빌더 코드에는 설비 · 트럭 탭이 없어서 다시 만들면 빠진다 (shortcut: Build Site 금지 중이라 빌더는 안 고침).



#### ContractPopupView (2026-11-27)

[UI/ContractPopupView.cs](../Scripts/UI/ContractPopupView.cs)

- **역할**: 책상 팝업 화면 한 벌의 참조 묶음 (판 `Panel` · `CanvasGroup` · 닫기 · 탭 8개 · 페이지 8개(`ModulePanel` 포함, 8번째 = `objectTab` · `objectPage` M31-4) · 벨트 [설치] · `StampArea` · 종이 3장 · 탭 층 2개 · 제목 · 설명). 이 오브젝트 = 켜고 끄는 body. 로직은 없음.

- **연결**: `ContractPopup.landscapeView`(`Body`) · `portraitView`(`BodyPortrait`). 모양은 씬에서 각각 잡는다. 실행 중 값 `TabColors` · `TabY` · `TabX`는 ContractPopup이 채운다.



#### StampCard (추상)

[UI/StampCard.cs](../Scripts/UI/StampCard.cs)

- **역할**: 도장을 찍을 수 있는 카드의 바탕 (`HireCard`, `ContractCard`는 2026-11-13 삭제). 회색 필터 + 붉은 도장 자국(25° 기울임) + 사유 글자.

- **동작**: 하위 클래스가 `TryStamp()`(찍혔으면 true)를 구현한다. `SetStamped(bool)`(연출 없이), `PlayStamped()`(자국이 크게 나타났다 쾅 내려앉고 필터가 서서히), `Flash(사유)`(좌우 흔들림 + 사유). 연출 값은 `StampConfig`, 모두 `SetUpdate(true)`.

- **주의**: 사유 글자 · 필터 · 자국은 Build Site(`StampOverlay`)가 **꺼진 채** 만든다. `Awake`에서 끄면 부모 `OnEnable`의 `Bind` 뒤에 다시 꺼지므로 그렇게 하지 않는다. 카드 바탕 Image의 `raycastTarget`은 켜 둔다 (도장이 놓일 곳).



#### HirePanel

[UI/HirePanel.cs](../Scripts/UI/HirePanel.cs)

- **역할**: 계약 PC 팝업의 고용 탭 (GDD 11.1). 위 왼쪽 `알바 n/최대 · 보유 재화`, 위 오른쪽 `다음 교체 mm:ss`(= `StaffService.CandidateRefreshRemaining`, 팝업 중에도 흐름, 1파트 전엔 안내 글자) + [새로고침](무료), 후보 카드 3장, 도장은 팝업에 하나(`Stamp`, 계약 탭과 같이 씀).

- **M50-5**: 버튼 = `StaffService.TryPost`(`공고 올리기` / `다시 공고`, `무료` / `₩가격`), 위 오른쪽 글자 = `오늘 공고 n번`. 아래 M23-3 타이머 · 새로고침은 옛 내용.
- **M23-3 (2026-11-28)**: [새로고침] = `StaffService.TryManualRefresh`, 버튼 글자 `새로고침 ₩가격`, 돈이 모자라면 꺼짐. 타이머 글자 = `CandidateRefreshRemaining`(옛: 파트 남은 시간을 보여 주던 것 수정).

- **동작**: `StaffService.OnCandidatesChanged` · `Wallet.Cash`를 구독해 카드를 다시 그린다. `TryHire(card)`(`HireCard.TryStamp`가 부름) → `StaffService.TryHire` → 성공이면 `card.ShowHired()` 후 true, 실패면 `card.ShowBlocked(block)` 후 false.

- **연결**: `HireCard` × 3, `StaffService`, `PartService`.



#### HireCard

[UI/HireCard.cs](../Scripts/UI/HireCard.cs)

- **역할**: 후보 이력서 1줄 (`StampCard`, 모양 = UI 샘플 `ClipboardScene` 이력서 2026-11-19): 왼쪽 범용 색 둥근 `avatar` + `알`(`avatarLabel`) · 제목 `후보 N`(추천/초기 직무 제거 2026-12-01) · 상태(`statusLabel`), 가운데 이동 속도(`이동 속도 n/10`, `speedBar`) · 정확도(`정확도 n%`, `accuracyBar` 0~100% 비율, 2026-12-01 추가) · 적재량, 오른쪽 고용금 · 시급(`시급 n`, `/ 파트` 제거). 고용되면 `[ 고용 ]` 자국 + 회색 필터.

- **바뀜** (2026-12-02, M34-3): 힘 옆 적재 개수 `(n개)` 작은 글씨 삭제(`valuesOnly` 꺼짐일 때도). 후보 직무 이름은 없음(`StaffRole.Idle` = `대기`).

- **동작**: `Bind(번호, 후보, rules, canAfford)` — 같은 후보가 방금 고용됐으면 찍는 연출을 끊지 않는다. `TryStamp()` → 부모 `HirePanel.TryHire(this)`. 사유: 이미 고용함 / 최대 인원 / 보유 재화 부족.



#### Stamp

[UI/Stamp.cs](../Scripts/UI/Stamp.cs)

- **역할**: 계약 PC 팝업 오른쪽 아래 도장 (계약 · 고용 탭 공용). 평소엔 앞모습(`Art/Temp/Stamp_Front`), 들면 윗모습(`Stamp_Top`). 끌어서 `StampCard`에 놓으면 그 카드의 `TryStamp()`.

- **동작**: 드래그 중엔 `CanvasGroup.blocksRaycasts = false`로 아래 카드가 잡히게 하고, 놓으면 `EventSystem.RaycastAll`로 `StampCard`를 찾는다. 찍혔으면 꾹 누르듯 커졌다 돌아와 카드 위에 잠깐 머문 뒤 제자리로, 못 찍었으면 바로 제자리로 (앞모습으로 바뀜). 제자리(`home`)는 `Awake`의 위치, 계약 팝업 가로 · 세로 배치가 바뀌면 `SetHome`으로 다시 잡는다. 값은 `StampConfig`(누르기 1.25배 · 머무름 0.35초 · 복귀 0.35초 기본), `SetUpdate(true)`.

- **주의**: Screen Space Overlay 캔버스 기준 (월드 좌표 = 화면 좌표). 스프라이트는 Multiple 모드여도 Build Site의 `LoadSprite`가 첫 스프라이트를 쓴다. MCP 스크린샷은 찍는 순간 Game 뷰 해상도를 바꾸므로, 자동 테스트에서 드롭 좌표는 같은 호출 안에서 구한다.



#### ToastQueue

[UI/ToastQueue.cs](../Scripts/UI/ToastQueue.cs)

- **바뀜 (R5)**: 줄 규칙(3개 · 순위로 버리기 · 꺼내기)과 `ToastKind`는 씬 서비스 [Core/Toasts.cs](../Scripts/Core/Toasts.cs) — 게임은 `[Inject] Toasts`의 `Show`를 부르고, 이 화면은 `Attach`(GameLifetimeScope)로 묶여 처음 들어올 때 만들어져 `TryTake`로 꺼낸다. 옛 정적 `Show` · `Current` · `Waiting` 삭제
- **역할**: Toast 줄 (M50-15, 알바 기획서 v1.7 2.11 · 2.12). `Toasts.Show(ToastKind, 글, 대상 위치?, 이름표?)`. 순위 `Runaway 1 · Unpaid 2 · TrashFull 3 · Shift 4 · Info 5`, 1 ~ 3 빨강 · 4 ~ 5 남색.
- **동작**: HUD 바로 아래 한 번에 1개 2.5초(실제 시간), 위에서 0.2초 내려옴. 줄 3개 — 넘치면 순위 낮은 것(같으면 오래된 것) 버림, 꺼낼 땐 순위 높은 것(같으면 먼저 온 것). 탭 = `CameraRig.LookAt(대상)`. 대상이 화면 밖이면 가장자리 화살표(노랑 삼각형) + 안쪽 이름표 5초, 화면에 들어오면 숨김. 값은 모두 `임시` 상수.
- **연결**: 도망(`StaffService.TickArrivals` 일급 밀림 · `StaffWorker.WaitAngry` 못 쉼) · 일급 못 줌(`PartService` 확인 뒤, 파산 아니면) · 쓰레기통 꽉 참(`WaitAngry`, 못 쉬는 알바가 없다가 처음 생길 때) · 고용(`TryHire`) · 배치(`AssignRole` 지금 파트에 놓아 바로 출근) · 열쇠 잘못(`ForkliftKeyHud`).
- **주의**: 처음 `Show` 때 코드로 만든 오버레이 캔버스(정렬 460). 진동 · 소리 · 위로 밀어 닫기는 없음.
- **M50-16 (2026-12-14)**: 글은 메시지 표(`GameDatabase.AlbaMessage`). 교대 Toast = `StaffService.ApplyDuty` — 파트가 1 늘 때만(오전 → 오후 · 오후 → 새벽, 첫 구독 · 새 날은 안 띄움) `msg_shift`(파트 이름 · 퇴근 = 지난 파트 칸 · 출근 = 이번 파트 칸에서 '내일부터' 뺀 수). `HireCard` 자리 꽉 참 · `RosterCard` 내일부터도 표에서.

#### StaffInfoSheet

[UI/StaffInfoSheet.cs](../Scripts/UI/StaffInfoSheet.cs)

- **바뀜 (R5)**: 알바 짧게 탭은 `StaffDragger` → 씬 서비스 [Staff/StaffTaps.cs](../Scripts/Staff/StaffTaps.cs) → 여기 `OnTapped`(막 닫은 알바면 그대로, 아니면 열고 카메라 따라가기). `Attach`는 GameLifetimeScope
- **역할**: 알바 정보 시트, 보기만 (M50-14, GDD 11). 이름 · 직무(색) · 열쇠 · 이동 속도 · 정확도 · 힘 · 일급 · 밀린 일급(₩ · 일) · 스트레스(쉬어야 하면 빨강).
- **동작**: 처음 `Show` 때 오버레이 캔버스(정렬 450)를 코드로 만든다. 화면 아래 가운데 960 × 280 `임시`, 기준 해상도는 화면 방향마다(세로 1080 × 1920 · 가로 1920 × 1080). 게임은 안 멈추고 매 프레임 글 갱신.
- **주의**: 다음 탭(`PointerInput` Began) · 팝업(`IsGameplayInputBlocked`) · 해고 · 퇴근이면 닫힘. 레이캐스트 안 받음 — 탭은 게임으로 간다.

#### RosterPanel

- **M50-13 배치 · 목록**: `SetListMode`(ContractPopup가 탭마다) — 목록 = 파트 · 직무 탭 · 대기 명단 숨김, 첫 직무 칸에 모든 알바 카드(끌기 끔, 그 알바의 파트로 보임) + 제목 `알바 목록 (n)`. 배치 = 직무 탭 · 칸 제목 `n/자리`(`StaffService.SlotCount`), 옛 검수(6) 탭 숨김(M50-1에서 켜지던 버그 고침), 지게차 탭 = **열쇠 칸**(`KeysOpen`일 때만, `n/열쇠 수`) — 그 파트 보관 · 상차 알바, 카드를 누르면 `ToggleKey(알바, 파트)`, 칸 · 탭에 놓으면 열쇠 주기.

- **M50-12**: `AskFire` 확인 글자에 밀린 일급이 있으면 `밀린 일급 N원을 함께 내요`. `StaffService.Fire`가 밀린 일급을 내고 해고(모자라면 false).

[UI/RosterPanel.cs](../Scripts/UI/RosterPanel.cs)

- **역할**: 클립보드 책상 팝업의 `명부` 탭 (2026-12-01 인덱스 개편). 상단 `PartTabs`(오전·오후·새벽) 아래 직무별 인덱스 `RoleIndexBar`(`RosterRoleTab` × 6: 하차·분류·운반·상차·검수·지게차 — M45-2에서 `RoleTab_Inspect` · `Column_Inspect`는 씬에서 꺼 둠)를 두고, 선택된 직무 칸(`PartBox/List`)만 표시한다. 보관함(`Column_Reserve`)은 파트 구분 없이 미배치 알바(`StaffService.IsInReserve`)를 이름 사각형(`RosterReserveChip`)으로 표시하며, 클릭(터치) 시 동일 가로의 스테이터스 팝업(`InspectOverlay` + `InspectCard`)을 연다.

- **동작**: `StaffService.OnWorkersChanged` · `OnEnable`마다 `Refresh` — `StaffService.IsInReserve`인 알바는 `RosterReserveChip`으로 보관함에, `GetRoleForPart(selectedPart) == selectedRole`인 알바는 활성 직무 칸에 `RosterCard`로 배치한다. 드래그 앤 드롭으로 보관함 → 직무 인덱스/직무 칸(`DropWorkerToRole`), 직무 카드 → 다른 직무 인덱스(`DropWorkerToRole`) 또는 보관함(`StaffService.MoveToReserve`) 이동을 지원한다.

- **연결**: `RosterRoleTab` × 6, `RosterColumn` × 7(`Column_Reserve` + 직무 6개), `CardTemplate` / `InspectCard` (세로 `820 × 218`, 가로 `790 × 218`), `ReserveChipTemplate` (`RosterReserveChip`), `InspectOverlay`, 해고 확인 `Confirm`.

- **주의**: 탭이 꺼지면 확인 창과 `InspectOverlay`도 닫힌다.

- **대기실 연결** (M35-1 + UI 개편 머지, 2026-12-02 → **바뀜 M37 2026-12-03**): 보관함 = 어느 파트에도 직무가 없는 알바(화면에 없음 — `StaffWorker.HideInReserve`, 2026-12-14, `StaffRole.Idle`). 파트 탭은 그 파트 직무 칸(`StaffWorker.GetRoleForPart`)으로 보여 주고, 파트 탭에서 직무에 놓으면 `StaffService.AssignRole` = **그 파트 칸만** 바뀜, 보관함에 놓으면 `MoveToReserve` = 세 칸 비움. 칸 고르고 누르기(`SelectCard` → `SelectColumn`)와 끌어 놓기 둘 다 된다.



#### RosterCard

- **M50-13**: 이름 뒤 노랑 `열쇠`(그 파트), 대기 명단 = `대기 명단`(옛 `보관중`), 돈 글자 `일급`(옛 시급).

- **M50-11 · 12**: 이름 뒤 주황 `₩N 밀림`, [해고] = `StaffService.CanFire`(밀린 일급을 낼 재화가 없으면 회색).

[UI/RosterCard.cs](../Scripts/UI/RosterCard.cs)

- ~~**M44-6**: 불만 단계가 있으면 이름 뒤 주황 `불만 n`.~~ M50-7 삭제
- **역할**: 명부 탭 직무 목록 및 보관함 팝업의 알바 스테이터스 카드. 정사각형 `Avatar`(`150×150`), 이름(`36pt`) + 3행 스탯 게이지(`Speed` · `Accuracy` · `Carry`, `30pt`), 우측 상단 코인 아이콘(`money.png`) 포함 시급 패널(`WagePanel`, `32pt`, `wageValueOnly`), 우측 하단 정사각형 `FireButton`(`96×96`, `32pt`). `InspectCard`로 쓸 때는 `SetDraggable(false)`로 드래그를 끈다.



#### RosterRoleTab

- **M50-13**: `Bind(색, 수, 자리, …)` → `이름 (n/자리)`, 이름 = `HireCard.RoleName`(씬 `displayName` 옛 스캔 · 운반은 안 씀), 지게차 = `열쇠`.

[UI/RosterRoleTab.cs](../Scripts/UI/RosterRoleTab.cs)

- **역할**: `PartTabs` 아래 직무별 인덱스 탭 1개. 직무 이름·인원 수(`(잠김)` 포함)를 표시하고, 클릭 시 `RosterPanel.SelectRole`로 직무를 전환하며 드래그 중 호버 하이라이트(`SetDropHover`)와 드롭 대상 역할을 한다.



#### RosterReserveChip

[UI/RosterReserveChip.cs](../Scripts/UI/RosterReserveChip.cs)

- **역할**: 보관함 내 이름만 표시되는 직사각형 칩 (`32pt`). 클릭 시 `RosterPanel.ToggleInspect`로 동일 가로 스테이터스 팝업을 열고, 드래그 시 `RosterRoleTab` 또는 활성 직무 칸으로 배치한다.



#### RosterColumn

- **M50-13**: `SetCount(수, 열림, 자리)` 제목 = `대기 명단` · 직무 이름 · `지게차 열쇠` + `(n/자리)`, `SetTitle`(목록).

[UI/RosterColumn.cs](../Scripts/UI/RosterColumn.cs)

- **역할**: 명부 탭의 직군 칸 (`role`, 제목 · 구분선 · `Content` 2열 격자, 세로 레이아웃으로 높이가 줄 수에 맞춰짐). `SetCount(count, open, target)` — 닫힌 직군은 제목 `(잠김)` · 배경 어둡게, 알바를 고른 동안 옮길 수 있는 칸은 `◀ 여기로`.



#### ForkliftKeyHud

[UI/ForkliftKeyHud.cs](../Scripts/UI/ForkliftKeyHud.cs)

- **바뀜 (M50-1)**: 박스의 열쇠 = `worker.HasKey`, 하차 · 분류 알바 박스는 빨강(`WrongJobColor`) — 누르면 흔들기만(글은 Toast 줄 M50-15 뒤), 열쇠 = 지게차로 같은 일(직무 그대로).
- **역할**: 지게차 열쇠 HUD 패널 (2026-12-10, 사용자 — GDD 18장 98). 씬 `HUD Canvas/ForkliftKeyPanel`(옛 `ForkliftKeyButton`, 카메라 버튼 위, 150 × 150, 위치 · 크기는 씬에서 손으로) — 위 열쇠 그림 `KeyIcon`(샘플 = 레벨업 배너의 정점 열쇠 `LevelUpKeyGraphic`, −30° 기울임), 아래 `지게차(n/m)`(옛 `열쇠(n/m)`, `StaffService.FreeKeys` − 날아가는 수 / `KeyCount`). 누르면 **열쇠 모드** — 일하는 알바(출근 · 대기실 빼고) 머리 위에 정사각형 박스(흰 빈 박스 = 줄 수 있음 · 노랑 + 열쇠 = 열쇠 있음 · 회색 = 남은 열쇠 없음). 빈 박스를 누르면 패널 열쇠가 위로 볼록하게 날아가(`flySeconds` 0.45초, 알바를 따라감) 박스에 안착 → `StaffService.ToggleKey` = 지게차 직무 + 박스 펀치. 열쇠 든 박스를 누르면 바로 거두고 열쇠가 패널로 돌아감. 명부 지게차 칸과 같은 데이터(파트별 직무, `OnWorkersChanged`)라 양쪽 어디서 바꿔도 같이 바뀜.
- **동작**: 씬 `HUD Canvas/ForkliftKeyPanel`(전체 펼침 · `CanvasGroup` · 이 컴포넌트) 아래 **가로 `Landscape` · 세로 `Portrait` 패널**(각각 `Image` · `Button` · 자식 `KeyIcon` · `Label`)을 따로 둠 (2026-12-10 사용자 — 각각 손으로 고치게). `ScreenLayout.Portrait`에 맞는 쪽만 켜고, 글자 · 바탕색 · 날아가는 열쇠 출발점 · 머리 박스 스프라이트는 켜진 쪽(`Current`)을 씀. 숨길 때는 부모 `CanvasGroup`(알파 0 · 입력 막음) — 지게차 0대 · 배치 화면 · GameState가 Playing이 아닐 때, 열쇠 모드도 끝남. 머리 박스 · 날아가는 열쇠는 실행 중 만드는 `ForkliftKeyHeads` 캔버스(순서 1 = HUD 위, 1080 × 1920 · match 0.5), 박스는 풀로 재사용. 날아가는 중인 알바는 `flying`에 넣어 두 번 누르기 · 남은 열쇠 넘기기를 막음.
- **주의**: 가로 · 세로 패널은 `OrientationRect`를 쓰지 않음(오브젝트를 나눔). 박스 크기 · 높이(`boxSize` 72 · `headHeight` 3.2m — 스트레스 막대 위) `임시`. 열쇠 그림은 샘플(정식 아이콘이 오면 `KeyIcon`을 Image로 바꾸고 날아가는 열쇠도 같은 스프라이트로).

#### UIVerticalGradient

[UI/UIVerticalGradient.cs](../Scripts/UI/UIVerticalGradient.cs) (2026-12-11)

- **역할**: `BaseMeshEffect` — Graphic 정점 색을 위 · 아래 두 색으로 바꿈(`SetColors`). Graphic `color`는 무시하고 알파만 곱함. 쓰는 곳: ~~`RestTrashToast` 캡슐 바탕~~ (M53-6 토스트 삭제 — 지금 쓰는 곳 없음).

#### CameraModeButton

[UI/CameraModeButton.cs](../Scripts/UI/CameraModeButton.cs)

- **역할**: HUD 오른쪽 아래 카메라 버튼. 추적 ↔ 자유 전환, 자유 모드에서는 조이스틱을 끄고 버튼이 **'내 캐릭터로'** 가 된다. 글자는 TMP(`label`).
- **주의**: 씬 `HUD Canvas/CameraButton`에서 `OrientationRect`를 뗐다 (2026-12-10, 사용자 — 세로에서 세로 값 x −40이 씬 배치를 덮어써서). 가로 · 세로 모두 씬 RectTransform 값 그대로.



#### RoomSign

[UI/RoomSign.cs](../Scripts/UI/RoomSign.cs) (2026-12-11 사용자, 샘플 '구역 텍스트 표시' 시안 02)

- **역할**: 방(사장실 · 사무실 · 인사 담당실 · 휴게실) 이름 매달린 **3D** 안내판 — 방 모듈 바로 아래 `RoomSign`(상자 메시 + TextMeshPro 3D + 아이콘 SpriteRenderer, `Walls` 밖이라 벽 판정 · 그림자 · 컷아웃에 안 잡힘). 옛 `Walls/RoomLabel` 떠 있는 TMP 글자를 대체. 방 가운데 위, 세워진 판 — `Start`에서 한 번 월드 yaw = 기본 시점 yaw(`Controls.Yaw`) − `FaceOffset` 45°(모듈 회전과 상관없이 기본 시점에서 앞면이 화면 우하단), 시점을 돌려도 판은 안 돎 — 판 뒤쪽에 같은 내용(`Board/Back` = `Front` 180° 복사)이 있어 반대 시점에서도 읽힘. (2026-12-11 사용자: 문 위 → 방 가운데, 빌보드 → 세운 판, 캔버스 → 3D, 시점 따라 돎 → 고정 + 앞뒤 양면)
- **동작**: `board`(피벗 위 가운데)를 ±`swingDegrees` 1.2° · `swingPeriod` 3.6초로 흔듦(방마다 위상 다름). 플레이어(`CashCollector.All[0]`)가 방 안(모듈 로컬 |x|, |z| ≤ `roomHalf`)이면 알파 → `insideAlpha` 0.15, `fadeSeconds` 0.25초 (모두 `임시`). 흐린 동안만 메시 재질을 반투명 복사본(APC/Flat `_SrcBlend` SrcAlpha, ZWrite 켠 채 Transparent 큐)으로 바꾸고 다 돌아오면 공용 재질로. 글자 `TMP_Text.alpha` · 스프라이트 색 알파도 같이.
- **바뀜** (M52-2): 방 안 판정 = 판 자리 기준(모듈 가운데 아님) — 3 × 1 사무실은 판이 방마다 ±12m. `RoomSignBuilder.Build`에 오브젝트 이름 인자(기본 `RoomSign`).
- **연결**: 만드는 곳 = `RoomSignBuilder`. (옛 `StatusAnchor` 휴게실 상태 아이콘 자리는 삭제 — 문 옆 입간판 `RestStatusStand`로, 2026-12-11 사용자)


#### Billboard · Billboards

- **R9-5 (2026-12-22) 한 시스템**: [Visuals/Billboards.cs](../Scripts/Visuals/Billboards.cs) — 씬 서비스(VContainer `IPostLateTickable`, 모든 LateUpdate 뒤 = 카메라 이동 뒤). 카메라 방향을 프레임마다 한 번 읽어 `Facing` · `Forward` · `Right` · `Up`으로 내주고, 켜진 `Billboard`(OnEnable/OnDisable로 들고 남, 주입이 늦으면 주입 때)를 돌린다. 글자는 회전 · 위치가 달라질 때만 transform에 씀. `LabelSpread.Tick`도 여기서 한 번. 코드로 붙일 때는 `Billboard.AddTo(go)`(주입까지 — `OutboundBay` · `RestSeat` · `OrderBubble`). 머리 위 표시(`StressGauge` · `ForkliftWaitBubble`)는 `Ticker` Late + `Billboards.Facing`
- **R5**: [Visuals/Billboard.cs](../Scripts/Visuals/Billboard.cs) · [Visuals/LabelSpread.cs](../Scripts/Visuals/LabelSpread.cs)로 옮김(`APC.Visuals`)

- **바뀜 (2026-12-21)**: 겹침 밀기 목록 · 0.2초 주기는 씬 서비스 `UI/LabelSpread` — 옛 정적 목록. `KeepApart(text, labelSpread)`로 받는다(`Shelf` · `SharedStorage`). `Separate`(순수 계산)는 정적 그대로

[UI/Billboard.cs](../Scripts/UI/Billboard.cs)

- **역할**: 월드 글자(수량 등)가 항상 카메라를 보게 한다 (매 프레임 카메라 회전을 복사).
- **동작**: `PullToCamera`(m, 기본 0) > 0이면 놓인 자리(부모 로컬 기억)에서 카메라 쪽으로 그만큼 당겨 그린다 — 정사영이라 크기 · 화면 위치는 그대로, 앞에 그려질 뿐 (2026-12-09, 보관 수량 글자 = `StorageOverflow.LabelPull`).
- **겹침 밀어내기** (M50-4, 2026-12-14 사용자): `KeepApart(글자)`를 부른 글자끼리(선반 `Shelf` · 팔레트 `SharedStorage`) 화면에서 겹치면 밀어낸다. 0.2초마다 한 번 `Spread`가 카메라 평면의 글자 네모를 모아 `Separate`(적게 겹친 축으로 반씩, 최대 16번)로 풀고, 글자마다 초당 8m로 그 자리까지 옮긴다. 줌아웃으로 꺼진 글자 · 빈 글자는 뺀다. 점검 = 메뉴 `APC/Test/글자 밀어내기 자가 점검`(`LabelSpreadSelfTest`).
- **주의**: 당기는 중엔 기억한 자리로 매 프레임 되돌리므로 `transform`을 직접 옮겨도 소용없다 — 높이는 `SetHeight(y)`로 (2026-12-13).



#### FlatLabelAligner

[UI/FlatLabelAligner.cs](../Scripts/UI/FlatLabelAligner.cs)

- **역할**: 바닥에 눕힌 글자를 카메라 방향으로 돌린다. 모듈이 180° 돌아서 붙어도 글자가 뒤집히지 않는다.

- **주의**: `OnEnable`에서 한 번만 맞춘다 (`[ExecuteAlways]`). 카메라 Yaw를 바꾸면 Build Site를 다시 실행한다.



### 4.9b Visuals — 툰 · 외곽선 · 타일 글로우 (2026-11-19, 툰 · 외곽선은 `shader-develop` 브랜치에서 가져옴)



벽 투과: `shader-develop`에서는 Game 씬 Player의 `WallCutout`(컷아웃)을 쓰고 `WallFadeConfig.enabled`를 꺼 둔다 (2026-11-19). main에는 아직 컷아웃 파일이 없어 반투명 페이드. 테스트 씬 · 원본 재질(uniformT) 변경은 안 가져옴.



#### 셰이더 APC/Flat · APC/ParticleFlat · APC_DayTint.hlsl (2026-12-05)

`Shaders/APC_Flat.shader` · `Shaders/APC_ParticleFlat.shader` · `Shaders/APC_DayTint.hlsl` (최적화 2차 4.1)

- **바뀜** (2026-12-09): 불투명 월드 재질은 `APC/MatCap`으로 옮김 — `APC/Flat`은 캐릭터 · 반투명 재질만 남음.
- **역할**: 게임 Light를 읽지 않는 월드 · 파티클 셰이더. 옛 URP Lit · Unlit · Particles/Unlit · `APC/WallCutout` · fbx 내장 3ds Max 재질을 바꿨다(속성 이름 `_BaseMap` · `_BaseColor` · `_SrcBlend` · `_DstBlend` · `_ZWrite` · `_Cull`이 URP와 같아 셰이더만 바꾸면 값이 옮겨짐). 색 = 텍스처 × 색 → (고정 빛) → 시간대 색(`ApplyDayTint`).
- **키워드** (`APC/Flat`): `_LAMBERT` = 옛 Lit 모습(주변광 SH + `CameraRig`의 가상 빛 N·L, 정반사는 상수 `LIT_SHEEN`), `_WALL_GRADIENT` = 벽 안쪽 면(합친 벽은 uv1), `_VERTEX_COLOR` = 정점 색(`DecalBatch` 원판), `_WALL_CUTOUT` = 컷아웃(`multi_compile`). `DepthOnly` 패스는 PC 렌더러용(SSAO는 툰에만 걸림).
- **연결**: 재질 매핑은 `Editor/FlatMaterialImport`(fbx 내장) · 에디터 빌더들, 전역 값은 `DayLighting` · `CameraRig` · `WallCutout`. `APC/Toon`도 끝에 `ApplyDayTint`, 빛은 `_APC_ShadeDir`.
- **주의**: 반투명은 블렌드 값으로만(변형 없음), 인스턴싱 없음(SRP Batcher). Lab 라이트 베이킹 스냅샷 재질은 옛 셰이더를 가리켜 분홍.

#### 셰이더 APC/BeltArrow (2026-12-13)

`Shaders/APC_BeltArrow.shader`

- **역할**: 벨트 위 흐르는 삼각형. uv(m)로 삼각형 변까지 거리를 계산해 그리고 가장자리 1픽셀만 부드럽게, 양 끝은 `_FadeLength`만큼 흐려짐 → `ApplyDayTint`.
- **연결**: `ConveyorBelt.BuildArrows` · `FlowArrows`(`_Offset`), 재질 `M_BeltArrow`.
- **주의**: `_ArrowHalfWidth`는 띠 반폭(`ConveyorBelt.ArrowStripHalfWidth` 0.22)보다 작게.

#### 셰이더 APC/MatCap (2026-12-09)

`Shaders/APC_MatCap.shader`

- **역할**: 빛 없이 MatCap 텍스처 한 장으로 음영 · 반사. 색 = `_BaseMap` × `_BaseColor` × lerp(1, MatCap × 2, `_MatCapStrength` × 마스크 R) + 림 × 마스크 G → `ApplyDayTint`. MatCap UV = 뷰 공간 노멀 xy × 0.5 + 0.5 (픽셀에서 정규화). 회색(0.5) MatCap이면 원래 색.
- **마스크** = **정점 색 RGB** (오브젝트용, 캐릭터 제외, 2026-12-09 사용자 — 처음엔 텍스처 `_MaskMap`으로 만들었다가 바뀜): **R = 메탈 세기**(MatCap 적용량, 0이면 평면 색), **G = 털**(림 라이트 `(1 − 뷰 노멀 z)^_RimPower × _RimColor`, 더하기), **B = 예약**(셰이더가 안 읽음). 정점 색 없는 메시는 Unity가 흰색을 넣어 메탈 전부(림은 `_RimColor` 기본 검정이라 안 보임) — 에디터 캡처로 확인. `_VERTEX_COLOR`(`M_RoleRing`)는 정점 색이 알베도라 마스크 = 흰색. 옛 fbx 37개(트럭 · 팔레트 · 선반 · 저금통 등)에 3ds Max가 딸려 보낸 (0,0,0,0) · 흰색 정점 색은 가져올 때 지운다(`FlatMaterialImport`, 2026-12-09 사용자) — PaletteShade 사본 4개(`PiggyBankObject_3_Flat` · `Decor_OfficeShelfBox/Docs_0_Flat` · `Decor_WaterPurifier_0_Flat`)도 정점 색을 지웠다.
- **키워드**: `APC/Flat`과 같은 `_WALL_CUTOUT`(`multi_compile`) · `_WALL_GRADIENT`(벽 안쪽 면, 합친 벽 uv1) · `_VERTEX_COLOR`(`M_RoleRing`). `DepthOnly` 패스 · 인스턴싱도 같음. `_LAMBERT`는 없음 — 빛은 MatCap 텍스처가 대신.
- **쓰는 곳** (**바뀜** 2026-12-09, 사용자: 캐릭터 제외 모든 오브젝트): 불투명 월드 재질 36개(`M_Prop` · 바닥 · 도로 · 벽 `M_Wall` · `M_OfficeWall` · `M_WallCutout` · 소품 · 트럭 · `Resources/M_RoleRing` 등)를 `APC/Flat` + `_LAMBERT`에서 옮김. 남은 `APC/Flat`: 캐릭터 `M_Player` · `M_Staff` · `M_StaffFace`, 반투명 `M_PropFade` · `M_PiggyGlass` · `M_FacingIndicator` · `M_TruckWaitSlot`.
- **기본 MatCap** `Art/Textures/MatCap_Default.png` (128², sRGB, 밉 없음, 압축 없음): 옛 `_LAMBERT` 빛(주변광 SH + `_APC_ShadeDir` · `_APC_LightColor` N·L) × 0.48을 Game 씬 정사영 카메라(45°, 315°) 뷰 공간으로 구운 것. 가상 빛이 카메라와 같이 돌아 시점 회전해도 맞음. 전환 전후 Game 뷰 차이 평균 3.4/255(옛 `LIT_SHEEN` 상수만 빠짐). 아트 MatCap이 오면 이 텍스처만 바꾼다.
- **연결**: 에디터 `BuildKit.NewMatCapMaterial()`(새 불투명 재질 = MatCap + 기본 텍스처, `BuildKit.Mat` · `ArtModuleBuilder.PropMaterial`이 씀), `OfficeWalls`는 `M_Prop` 복사. `WallCutout.cutoutMaterial`(`M_WallCutout`)이 MatCap이라 컷아웃 사본은 MatCap 재질만 만든다 — 반투명 `APC/Flat` 재질은 안 뚫림.
- **주의**: 불투명 전용(블렌드 속성 없음). 재질에 `_LAMBERT` 키워드 이름이 남아 있지만 셰이더가 안 읽음. Play 확인(2026-12-09, 저장 막고): 트럭 음영 · 남쪽 부지 벽 컷아웃 구멍 · 밤(`DayLighting.ForcePart = 3`) 실외 어두워짐 · 실내 그대로, 에러 0.

#### 털 — APC/MatCapToon `_FUR` · FurShellBuilder · FurLod (2026-12-14, M50-10)

`Shaders/Toon/APC_MatCapToon.shader` · [Editor/FurShellBuilder.cs](../Scripts/Editor/FurShellBuilder.cs) · [Visuals/FurLod.cs](../Scripts/Visuals/FurLod.cs) · 재질 `Art/Materials/M_SofaFur` · 무늬 `Art/Textures/T_FurMap.png` · 시험 프리팹 `Prefabs/Objects/sofa_rim`

- **역할**: 소파 털. 얇은 털 층 8겹(`Shells` `임시`, 털 5cm에서 16겹과 구분 안 됨 — 10cm 넘게 늘리면 16)을 **메시 하나로 미리 합쳐**(`Vertex_Paint_Sofa_Fur.asset`) 드로를 몇 개만 늘린다. 셰이더는 따로 없이 `APC/MatCapToon`의 **Fur Shells** 체크(`_FUR`, `shader_feature`) — 끈 재질은 변형 · 그림이 그대로(2026-12-15, 사용자: 새로 만들지 말고 MatCapToon에).
- **동작**: 털 자리 = 모델 **정점 색 G**(기존 마스크 규칙, 값 = 털 길이 배율). 층마다 부드러운 노멀(uv3) 쪽으로 밀고 끝은 아래로 처짐 → `T_FurMap`(R 높이, G 밝기)이 층 높이보다 낮은 픽셀은 버림(반투명 아님). 앞 패스 · 깊이 · 깊이노멀 · 스텐실 마스크가 같은 모양으로 버림. 색 = 팔레트 × 뿌리 → 끝 색 뒤로는 MatCapToon 순서 그대로(툰 음영 · 림 · SSAO · 시간대 색). 외곽선은 바깥 층 하나를 털 길이 70% 자리에 검게 — 털 끝이 선 밖으로 나온다.
- **연결**: `sofa_rim` = `Sofa`(원본, `M_Prop2`) + `Fur`(털 층, `FurLod`). `FurLod`는 `CameraRig.ZoomedOut`이면 털만 끔(`LODGroup`은 Mobile · PC의 lodBias가 달라 안 씀). 길이 · 굵기(`Fur Tile`이 작을수록 굵음) · 처짐 · 색은 `M_SofaFur`에서.
- **주의**: 모델을 다시 받으면 fbx를 골라 `APC > Art > Build Fur Shells`. fbx는 `Prop_1` · `Prop_2` 폴더에 있어야 uv3가 구워진다(폴더만 옮겼으면 Reimport). 벽 컷아웃 같이 됨(컴파일만 확인). `_WALL_GRADIENT`와는 같이 못 씀(uv1). 그늘 채도는 `M_SofaFur`만 1.1(소품 2.5면 자주색이 튐). 소파 1개 = PC 드로 +3 ~ 4 · 정점 +13,200 · 삼각형 +8,900(앞 · 깊이노멀 · 마스크 · 외곽선). Mobile은 깊이 프리패스가 없으면 +3(안 잼). 휴게실 · 사무실 소파에는 아직 안 씀.

#### WallCutout

[Visuals/WallCutout.cs](../Scripts/Visuals/WallCutout.cs)

- **밑동 남기기** (M50-5, 2026-12-14 사용자): `baseHeight` 0.4m `임시` → `_WallCutoutShelf.w`. hlsl이 월드 y가 이보다 낮은 픽셀은 안 버린다. 외곽선 헐 패스는 예외(그대로 버림) — 잘린 윗구멍으로 뒷면이 검게 보이지 않게.
- **바뀜 (2026-12-15)**: 잘린 밑동이 속 빈 껍데기로 보이던 것(선반 맨 아래 판 윗면이 0.4m 위라 잘림) → `APC/MatCapToon` 사본은 `_Cull` Off, 셰이더가 **뒷면은 밑동 높이 아래에서만** 그리고 노멀을 뒤집어 단면을 채운다. 새 메시 없음.

- **역할**: 플레이어를 가리는 구조물 · 배경에 원형 구멍 (**바뀜** 2026-12-05: 셰이더 `APC/Flat`의 `_WALL_CUTOUT` 키워드 + `Shaders/WallCutout.hlsl`, 재질 `M_WallCutout` — 옛 `APC/WallCutout`(URP Lit 복사본) 삭제). Game 씬 · ShaderTestScene의 Player에 붙음. `APC/Flat`의 `_WALL_GRADIENT` 키워드(`M_Wall`)는 `SiteWalls` 안쪽 면 그라데이션. `M_Wall`은 컷아웃 키워드가 이미 켜져 있어 이 스크립트가 사본을 만들지 않고 그대로 씀. 렌더링 레이어 비트 6(`KeepLayerBit`)이 켜진 렌더러는 셰이더가 안 뚫고 스캔도 건너뜀 — `SiteWalls`가 북쪽 벽 · 창문 · 뒤(북 · 서) 기둥, 북쪽을 보는 주차장(`WallFadeTarget`)에 켬 (2026-12-02). 셰이더는 대상 뒤쪽(카메라가 보는 쪽, 기본 시점 북 · 서)에 있는 벽을 안 뚫음 — 기둥(비트 7)은 피벗으로 (2026-12-02). **바뀜** (2026-12-06, 사용자): 픽셀 위치(`x < 0 || z > 0`)로 재서 동쪽 벽의 대상보다 북쪽 부분 · 남쪽 벽의 서쪽 부분이 구멍 안인데도 안 뚫렸다 → 세운 면은 그 면이 마주 보는 축으로만(동 · 서 벽 = x, 남 · 북 벽 = z), 윗면은 대상 뒤 사분면일 때만 건너뜀. 방향은 카메라 축 부호(`sign(axis.xz)`)라 시점 회전을 따른다(전엔 월드 고정). 사무실 방 벽은 스캔으로 뚫지 않는다 — 2026-12-06 판 비트(4 · 5) · `AdoptOccluder`는 지웠다. **추가** (M41-3, 2026-12-07): `Force(renderer, hole)` — `SiteWalls`가 사무실 방의 걸린 변만 뚫을 때, 켜면 컷아웃 사본으로 바꾸고 렌더링 레이어 비트 5(`ForceLayerBit`)를 켜며 KEEP(6)을 끔 → 셰이더(`WALL_CUTOUT_FORCE_BIT`)가 뒤쪽 건너뛰기 · 기둥 깊이 판정 없이 구멍. 끄면 비트 5 끄고 KEEP 켬. `OnDisable`에서도 비트 5를 지움.
 **바뀜** (2026-12-12 사용자 — 서 · 북쪽 벽은 캐릭터를 안 가림): FORCE도 뒤쪽 건너뛰기를 따른다(`if (skip) continue;`, 전엔 `skip && !force`). 모서리 조각이 선분에 걸리면 `PieceBits`가 그 모서리의 두 변을 다 뚫고 `LinkTouchingSides`가 붙은 방 변까지 넘겨, 대상 북 · 서쪽 방 벽(예: 인사 담당실 위 사무실 남쪽 벽)이 뚫렸었다. 지금은 대상 남 · 동쪽 면(카메라 축 기준)만 뚫린다.
 **바뀜** (2026-12-12 (2) 사용자 — 컷아웃 다시): ① 검정 = 외곽선 헐 패스(벽 뒷면을 검정으로)가 벽에 붙으면 앞뒤 디더 폭(`depthSoftness`) 안에 걸려 반만 지워져 구멍 안이 검게 보였음 → `WallCutoutClipMode(pos, hull)`, `APC_Outline.hlsl`의 `OutlineCutout`은 hull = true: 기둥 아니면 대상보다 카메라 쪽(`hit < 0`)이면 앞뒤 디더 없이 다 지움 ② 강제 뚫기(FORCE)의 뒤쪽 건너뛰기는 **모서리 조각만**(비트 4 `CornerLayerBit` · hlsl `WALL_CUTOUT_CORNER_BIT`, `Force(renderer, hole, corner)`) — 직선 조각(변 · cap · 문)은 면 축으로 재면 남쪽 변 문틀 옆면(x 면)이 '뒤'로 남아 세로 조각이 떴다 ③ `structurePrefixes`에서 `tree_` 뺌(공장 밖 나무는 안 뚫음 — 4개 씬 값도). MCP Play: 남 · 동 외벽에 붙어도 검정 없음, 서쪽 외벽 위 안 뚫림, 나무 그대로, 사장실 문 앞 · 동쪽 변 세로 조각 · 검정 없음, 북쪽 외벽 구멍 없음.
 **바뀜** (2026-12-07 사용자, M41-7 — 하차장 회전 뒤 안 뚫림): `Adopt`는 이미 스캔이 본 렌더러도 컷아웃 재질로 바꾼다 — 처음 시점에서 Keep이라 건너뛴 주차장을 `SiteWalls.Build`가 회전으로 제외를 풀 때 넘긴다(스캔은 해금 · 이동 · 레벨업 때만 돌아 회전 뒤엔 다시 안 봄).

- **선반 구멍** (2026-12-13, 사용자): `Covers(bounds)` = 경계 상자가 구멍 대상(플레이어 · 켜진 발판) 앞에서 구멍과 겹치나(위에서 내려다보는 벨트 설치 화면은 늘 false), `CutShelf(r, on)` = 재질 사본 + 비트 8 `ShelfLayerBit` / 원래대로 — `Shelf` · `Cargo`가 부른다. 셰이더는 픽셀의 수평 위치를 x · z 축마다 재서 앞이면 뚫는다(벽처럼 면으로 재면 판 · 옆판 · 상자마다 갈려 조각이 남고, 대각선 하나로 재면 톱니). 외곽선 뒷면은 1m 뒤까지 지움(`SHELF_HULL_MARGIN` — 기둥 속 검은 면). 값 `shelfRadius` 3.4 · `shelfSoftness` 1.2 · `shelfDepthSoftness` 0.3 `임시`(전역 `_WallCutoutShelf`).

- **동작**: 매 프레임 구멍 대상 배열 `_WallCutoutCenters`(최대 8 = `MaxTargets` = hlsl `WALL_CUTOUT_MAX`, [0] = 플레이어 발 + `height` · `radius`만 씀 — 트럭 대상 `WallCutoutTarget`은 2026-11-23 삭제) · `_WallCutoutCount`(= 1) · 디더 폭 · `depthBias`를 전역 셰이더 값으로 (2026-11-20 배열로 바뀜). 픽셀마다 대상 수만큼 반복해 가장 많이 버리는 값을 씀. 부지가 바뀔 때만(켜질 때 · `SiteGrid.OnUnlocked` · `OnMoved` · 레벨 변경 = 공사 울타리, 2026-11-20 — 전에는 0.5초마다) 그 프레임 LateUpdate에서 씬 렌더러를 한 번 훑어, 이름이 `structurePrefixes`(wall_ · pillar_ · window_ · parking 등, `tree_`는 2026-12-12 뺌)로 시작하는 렌더러(또는 부모)와 `extraWalls` 아래 렌더러의 URP Lit 재질을 사본 + 컷아웃 셰이더로 바꿈. 지워진 옛 벽 조각은 그때 목록에서 뺌. 끄면 되돌림.

- **바뀜 (2026-11-27)**: ① 구멍 대상 [2..7] = 켜진 해금 발판(`ExpansionPad`, `InteractionZone.Active`에서 매 프레임) 위 `padHeight` 0.3m · `padRadius` 1.6m `임시` — 벽이 발판을 가려 진행이 막히던 것(어떻게 할지는 나중에 정함). ② fbx 내장 재질(M22 `Shader Graphs/PhysicalMaterial3DsMax`, `_BASE_COLOR_MAP` = 팔레트)도 바꾼다 — `M_WallCutout` 사본에 `_BaseMap` · `_BaseColor`만 옮김. 하차 · 상차 주차장 `pillar_L` · `truck_parking1` · `truck_exit`가 안 뚫리던 것. ④ [1] = 플레이어 발(발밑 + `feetHeight` 0.15m, `feetRadius` 0.9m) — 몸 가운데(1m) 기준으론 발 높이의 낮은 면(기둥 밑단 윗면)이 '뒤'로 판정돼 안 지워지던 것. ③ hlsl: 원기둥 축과 거의 나란한 면(정규화 `|facing|` ≤ 0.25)은 평면 교점 대신 픽셀 자신의 앞뒤(`along`)로 판정 — 옆 벽 · 기둥 옆면이 가리지 않는데도 지워지던 것.

- **바뀜 (2026-11-30, 기둥이 한 번에 뚝 사라짐)**: 앞뒤 판정(`hit > -depthBias`)이 딱 끊겨 플레이어 바로 옆 기둥(이미 반지름 안)이 경계를 넘는 순간 통째로 사라졌음 → `depthSoftness`(기본 0.8m, `_WallCutoutParams.w`)만큼 앞뒤 경계도 디더로 이어 줌. 구멍 세기 = 앞뒤 값 × 반지름 값.

- **바뀜 (2026-12-01, 기둥은 통째로 앞뒤 판정)**: 면마다 재면 기둥 안쪽 옆면 · 밑둥 윗면은 '뒤'(기둥 z를 넘어야 지워짐), 높은 기둥 윗면은 '앞'(가리지 않는 북 · 서쪽 기둥이 흐려짐)으로 갈렸음 → 이름이 `pillar_`인 렌더러(또는 부모)는 `Swap` 때 `renderingLayerMask`에 비트 7(`WholeLayerBit` = hlsl `WALL_CUTOUT_WHOLE_BIT`)을 켜고, 셰이더는 그 물체 피벗(바닥 가운데)의 **수평** 앞뒤 하나로 판정 — 피벗이 대상보다 카메라 쪽이면 반지름 안 픽셀 전부(밑둥 포함) 지움 — 원 밖은 남김(사용자 확정, 기둥 통째로 지우지 않음), 0 ~ `depthSoftness`/2 m 사이 디더. 재질을 나누지 않아 SRP Batcher 그대로. 끄면 비트를 되돌림. `Cutout*Fragment`마다 `UNITY_SETUP_INSTANCE_ID` 추가(`UNITY_MATRIX_M` · `unity_RenderingLayer`를 읽음). 이름 있는 rendering layer(0~3)와 겹치지 않게 7번을 씀 — 레이어를 더 늘려 7번을 쓰게 되면 옮길 것.

- **바뀜 (2026-12-01, 툰 디더)**: 디더는 4x4 바이어 고정(노이즈 · `FineDither` · 디버그 `Dither` 토글 삭제). 구멍 세기 `inside`를 3단계(1/3 · 2/3 · 1)로 반올림하고 단계 경계만 `stepBlend`(기본 0.3 `임시`, 단계 한 칸 비율, `_WallCutoutParams.x`) 폭으로 smoothstep — 0이면 딱 끊긴 계단, 1이면 옛 부드러운 디더와 거의 같음. 씬 `softness` 값은 2.65 (가장자리 띠 폭).

- **바뀜 (2026-12-05, 최적화 2차 4.1)**: 재질 바꾸기(`CutoutCopy`) = `APC/Flat` 재질 사본 + `_WALL_CUTOUT` 키워드(색 · 텍스처 · `_LAMBERT` 그대로). 컷아웃 셰이더가 아니거나(TMP 등) 이미 켜진 재질은 그대로 — fbx 내장 재질도 가져올 때 `APC/Flat`이 돼(`FlatMaterialImport`) 2026-11-27 ②의 팔레트 옮기기 분기는 지웠다. `IsPillar`는 public(`SiteWalls.Merge`가 컷아웃 기둥은 안 합침).

- **주의**: `SiteWalls` 반투명(`WallFadeConfig.enabled`)과 같이 켜면 같은 재질을 둘이 바꿔 충돌 — 하나만 켠다. 해금 · 레벨업 신호 없이 구조물을 새로 만드는 코드를 추가하면 그 벽에는 구멍이 안 난다 → 그 코드에서도 신호를 내거나 여기 구독을 더한다.

- **해금 → 사무실 타일 구매 · 직접 배치로 바뀔 때 (예정, 2026-11-20 사용자)**: ① 권장 — 배치 순간 기존 `SiteGrid` 이벤트를 낸다(새 칸 `OnUnlocked`, 옮김 `OnMoved`). `SiteWalls` · `SiteUnlocker`도 같은 이벤트를 구독하므로 WallCutout은 고칠 것 없음. ② 새 이벤트(예: `OnTilePlaced`)를 만들면 `WallCutout.Start`에 `grid.OnTilePlaced.Subscribe(_ => dirty = true).AddTo(this);` 한 줄 추가(+ `SiteWalls` · `SiteUnlocker`에도). 신호는 배치 연출이 끝나 구조물이 **다 생긴 뒤** 낸다 — 벽 찾기는 신호가 온 프레임 끝에 한 번만 돈다. 드래그 미리보기(고스트)는 훑지 않아 구멍이 안 남(의도). 훑는 시간 · 바꾼 렌더러 수를 정적 `LastScanMs` · `MaxScanMs` · `ScanCount` · `TotalScanMs` · `SwappedCount`로 남김 → `PerformanceHUD`가 표시. 예전 0.5초 방식은 실기기 비교(1회 12.7ms, GC의 절반) 뒤 지움.



#### DayLighting (2026-11-30)

[Visuals/DayLighting.cs](../Scripts/Visuals/DayLighting.cs) · 셰이더 쪽 `Shaders/APC_DayTint.hlsl`(`ApplyDayTint`, `APC/Flat` · `APC/Toon` · `APC/ParticleFlat`이 부름)

- **바뀜** (2026-12-05, 최적화 2차 4.1): 색을 곱하는 쪽이 후처리(`Hidden/APC/DayTint` Full Screen Pass + 깊이로 월드 위치 되돌리기, `Settings/M_DayTint`)에서 **물체 셰이더 프래그먼트**로 옮겨졌다 — 전역 값 이름 · 계산은 그대로, 후처리 · 재질 · 렌더러 피처는 삭제. 3D 글자(TMP) · 스트레스 막대 · UI는 색이 안 바뀐다(사용자: 정보는 밝게). 하늘: 방향광을 끄면 절차 스카이박스가 갈색이 돼 Play 중 메인 카메라를 단색 지우기로 바꾸고 `skyColor`(104, 97, 91 `임시`, 옛 스카이박스 아래쪽 색) × 실외 색(선형에서 곱함)을 매 프레임 넣는다 — 최대 줌아웃 모서리에만 보임.

- **역할**: 시간대 조명 — 건물(열린 칸) 밖은 파트(오전 · 오후 · 새벽) 색, 안은 늘 낮. 파산이면 안만 어둡게. 새벽엔 하차 · 상차장 문 밖으로 실내 빛이 샌다 (2026-12-01).

- **동작**: 방향광 · 주변광은 건드리지 않는다. `SiteGrid.OpenedCells`로 칸 마스크(R8, 칸 1개 = 텍셀 1개, 둘레 여백 0, 점 샘플링)를 만들어 전역 `_DayInteriorMask` · `_DayInteriorMaskST`, 해금(`OnUnlocked`) 때 다시. 매 프레임 `_DayExteriorShade` · `_DayInteriorShade`(= 1 − 색) — 실외는 `transitionSeconds`(4초) 동안 `MoveTowards`, 실내 파산(`BankruptLight` 0.3)은 페이드 없이 한 번에. 후처리가 깊이로 월드 위치를 되돌려 마스크 안이면 실내, 밖(하늘 포함)이면 실외를 곱한다.
  - **문 빛** (2026-12-01): 새벽 정도 `night`(실외와 같은 속도로 0 ↔ 1) × 실내 밝기 → `_DoorLightStrength`. 0보다 크면 매 프레임 `InboundBay.All` · `OutboundBay.All`마다 문 자리(베이 칸 가운데에서 `ParkPoint` 바깥 방향으로 반 칸 = 주차장 쪽 칸 경계, 옆 위치는 주차 줄)를 `_DoorLights`(최대 8) · `_DoorLightShape`로. 후처리가 픽셀마다 문 안쪽 가상 광원(문 안 8m · 높이 13m `임시`)에서 그 점까지 선이 문 구멍(셔터 `truck_exit` 크기 = 반폭 2.6 · 높이 5.74m)을 지나는지 보고, 지나면 그 픽셀에 **실내(낮) 색**을 곱한다 — 툰 빛기둥, 경계 1픽셀만 부드럽게, 2단(문 가까이 낮 색 그대로 · 멀리 밤과 반쯤 섞음). 끝(문 위쪽 경계 쪽 35% `임시`)은 제곱 감쇠로 흐리게 사라진다 — 옆 경계만 또렷. 바닥 빛은 문에서 약 6.3m (= 거리 × 문 높이 / (광원 높이 − 문 높이)). 빛을 더하지 않고 곱하는 색만 바꾸므로 모바일(HDR 꺼짐)에서도 그대로.

- **연결**: `PartService.Awake`가 씬에 없으면 붙인다. 디버그 Site 줄 `Auto/AM/PM/Night`(`ForcePart`) · `Bankrupt`.

- **주의**: 전역 값이 0이면 셰이더는 아무것도 안 바꾼다(DayLighting 없는 씬 · 에디터). 위 동작 설명의 "후처리"는 지금은 각 물체 셰이더. 벽은 경계에 걸쳐 있어 바깥 면 = 실외 색, 안쪽 면 = 실내 색. 하차 · 상차장 모듈도 열린 칸이라 실내.



#### BlobShadow (2026-11-26)

[Visuals/BlobShadow.cs](../Scripts/Visuals/BlobShadow.cs) · 셰이더 `Shaders/BlobShadow.shader`(`APC/BlobShadow`) · 재질 `Resources/M_BlobShadow`

- **역할**: 캐릭터 발밑 원형 그림자. 메인 라이트 그림자(Mobile · PC 렌더 에셋 모두 끔)를 대신한다.

- **동작**: 정적 `Attach(대상, 지름)` — 자식 `BlobShadow` 쿼드(내장 Quad, 바닥에 눕힘, 발 위 0.14m — 바닥 타일 윗면 0.117 위)를 만들거나 지름만 바꾼다. 셰이더는 곱하기 합성 + UV 가운데에서 멀수록 옅게(텍스처 없음), SRP Batcher.

- **연결**: `PlayerSetup.Start`(1.1m), `StaffWorker.SetRole`(1.1m, 지게차 2.4m), `PlayerSetup.ToolShadow`(도구 구루마 · 롤테이너 — 플레이어 자식 `ToolShadow`, 도구 발자국 × 1.5 타원, 도구 없으면 끔, 2026-11-27). 겹이름 `Attach(대상, 이름, 가로·세로 지름, 로컬 중심)`. 도구 아래가 아니라 플레이어 자식인 이유: `ToolRenderers`(PlayerMover 벽 거리)에 섞이지 않게.

- **디버그** (2026-11-30): `SetHidden(bool)` — 블롭 · 구운 그림자(`M_BakedShadow`) 렌더러를 모두 끄고 켠다. 새로 붙는 그림자도 `Hidden`을 따른다. DebugMenu Site 줄 `Shadows`. (옛 `Dither` 토글 = `WallCutout.FineDither`는 2026-12-01 삭제 — 바이어 고정) **기본 숨김** (2026-12-01, 사용자: 라이트 베이킹 전까지 그림자 off) — 플레이어 · 알바 블롭도 같이 꺼짐, 켜기 = 디버그 `Shadows on`.

- **바뀜** (2026-12-05, 최적화 2차 D3): `Attach`는 쿼드 대신 렌더러 없는 표시 자식(`BlobShadow`, 눕힌 회전 · 같은 위치 · 크기)을 만들어 `DecalBatch.AddBlob`에 넘긴다 — 모든 블롭이 메시 하나 = 드로 하나. `SetHidden`은 그대로(`DecalBatch`가 `Hidden`을 보고 안 그림).

- **주의**: ~~그림자 하나 = 드로 하나~~(위 바뀜). GPU 인스턴싱(`Graphics.RenderMeshInstanced` · 재질 인스턴싱)으로는 이 프로젝트에서 그려지지 않아 뺐다(원인 미확인). 움직이는 것(플레이어 · 알바 · 도구 · 트럭 — 트럭은 `TruckRig`, 2026-12-05)은 블롭, 정적 물체는 `BakedShadows`. 블롭은 앞으로 켤 계획(사용자 2026-12-05) — 드로 합치기는 최적화 2차 D3.



#### DecalBatch (2026-12-05)

[Visuals/DecalBatch.cs](../Scripts/Visuals/DecalBatch.cs) · 재질 `Resources/M_BlobShadow` · `Resources/M_RoleRing`(`APC/Flat` + `_LAMBERT` · `_VERTEX_COLOR`)

- **역할**: 움직이는 바닥 판 — 블롭 그림자 · 알바 역할 원판 — 을 종류마다 메시 하나로 그린다 (최적화 2차 D3). 전엔 판마다 렌더러였고 원판은 MaterialPropertyBlock이라 SRP Batcher로도 안 묶였다.
- **동작**: static `AddBlob(표시)` · `AddRing(표시)` → `Decal`(`Marker` · `Color`). 처음 부를 때 `DecalBatch` 오브젝트와 `Blobs` · `RoleRings` 자식 렌더러(그림자 끔)를 만든다. `[DefaultExecutionOrder(1000)]` `LateUpdate`에서 켜진 표시마다 판(블롭 = 1 × 1 쿼드, 원판 = 로컬 y 1 · 반지름 0.5 · 20조각 원)을 월드 꼭짓점으로 다시 쓴다. 판 수가 바뀔 때만 삼각형 · UV를 다시 만든다. 원판 색은 정점 색(선형 공간이면 `.linear`로 바꿔 넣음). 지워진 표시는 빼고, 꺼진 표시는 건너뛰며, 블롭은 `BlobShadow.Hidden`이면 안 그린다.
- **연결**: `BlobShadow.Attach`, `StaffWorker.Awake`(`body` 원판).
- **주의**: Play 중이 아니거나 재질이 없으면 null(부르는 쪽이 옛 방식으로). `_VERTEX_COLOR`는 `shader_feature_local`이라 `M_RoleRing` 에셋이 켜 두어야 빌드에 들어간다. 측정(줌아웃, 알바 40명, 같은 프레임): 옛 원판 404 Batches · SetPass 77 → 382 · 51.

#### Footprints (2026-12-14)

[Visuals/Footprints.cs](../Scripts/Visuals/Footprints.cs) · 재질 `Art/VFX/Footprint/M_Footprint`(`APC/ParticleFlat`) · 그림 `T_Footprint.png`

- **역할**: 플레이어 · 걷는 알바의 발자국 (2026-12-14, 사용자). **Game 씬에만** 있는 `Footprints` 오브젝트(ParticleSystem 하나를 모두가 같이 씀 = 드로 1).
- **동작**: `LateUpdate`에서 `StaffWorker.All`과 플레이어가 `stride`(0.7m) 움직일 때마다 왼 · 오른쪽(`side` 0.2m) 번갈아 `Emit` 1개, 방향 = 움직인 방향. 지게차를 탔거나(`Riding`) 끌려가는 중(`Dragged`) · 2.8m 넘게 순간이동이면 안 찍음. **LOD**: 걸음마다 화면 안인지 재서 밖이면 안 찍고, `CameraRig.ZoomedOut`(40m 넘음 — 외곽선 · 용량 글자와 같은 기준)이면 아무도 안 찍음.
- **연결**: 수명 1초 · 크기 0.7 · 색 · 옅어짐(0.3초 뒤부터)은 같은 오브젝트의 ParticleSystem 인스펙터에서.
- **주의**: TycoonTest는 Game 씬을 복사해 만들므로 `TycoonTestBuilder.BuildScene`이 지운다. 걷는 먼지(`VFX_WalkDust`, 캐릭터마다 붙음)는 따로, 그대로.

#### BakedShadows (2026-11-27)

- **거의 수직** (M50-6, 2026-12-14 사용자 — 천장 빛): `Bake`가 씬 빛의 방위(y)만 쓰고 기울기는 `SunTilt` 10° `임시`로 바꿔 찍는다. 물체 셰이딩 방향(`_APC_ShadeDir`)은 그대로.

[Visuals/BakedShadows.cs](../Scripts/Visuals/BakedShadows.cs) · 셰이더 `Shaders/BakedShadow.shader`(`APC/BakedShadow`) · 재질 `Resources/M_BakedShadow`

- **역할**: 구운 그림자. 메인 라이트 그림자를 끈 대신 정적 물체(벽 · 기둥 · 선반 · 소품)의 실제 그림자를 **부지가 바뀔 때만** 한 번 찍어 바닥에 깐다 — 프레임마다 계산하지 않음. **바뀜** (2026-12-01): 기본 꺼짐(`BlobShadow.Hidden` 기본 true) — 꺼진 동안 `LateUpdate`가 굽지 않고 예약만 남겨, 디버그 `Shadows on`으로 켜면 남은 예약이 굽는다(라이트 베이킹 전까지, RAM 아낌). `Excluded`(배치 화면에서 고른 오브젝트)는 굽지 않고, `BakeNextFrame` = 팝 · 2초 재굽기 없이 다음 프레임 한 번만 (ObjectPlacer가 고르기 바뀔 때, **시점 회전**(`CameraRig.Quarter`) 때도 — 2026-12-05, 빛만 돌고 물체는 그대로라 전엔 3번 굽던 것을 1번. MCP Play: 회전 뒤 1번 7ms, 예약 남지 않음).
- **바뀜** (2026-12-02, 사용자): 마스크 R = 벽(`SiteWalls.Root` 아래, 캐스터 재질 사본 `_CasterColor` (1,0,0,0)), A = 그 밖(가산 블렌드로 둘 다 남음). 덮개가 `DayLighting` 칸 마스크(`_DayInteriorMask`)를 읽어 **공장 안에는 벽 그림자를 안 깐다**(바깥은 둠). **파산(공장 불 꺼짐, `_DayInteriorShade` > 0)이면 공장 안 그림자 전부 안 깐다** — 블롭(`APC/BlobShadow`)도 같음. 다시 굽지 않고 셰이더만. MCP Play: 벽 76개 · 공장 안 벽 그림자 528점 → 지움, 물체 그림자 110점 유지, 파산 때 책상 · 소파 · 블롭 그림자 사라짐.

- **동작**: `SiteGrid.Awake`가 붙인다. 시작 · `SiteGrid.OnUnlocked` · `OnMoved` · 레벨 변경(공사 울타리) 때 **바로** 굽고 2초 동안 0.1초마다 다시(팝 연출 · 차례로 튀어나오는 선반을 따라감, 시간 멈춤이어도 `unscaledTime`. 2026-11-27 — 처음엔 2초 뒤 한 번이라 늦게 생겼다) `Bake`: 그림자를 드리우던(`shadowCastingMode` ≠ Off) 켜진 `MeshRenderer` 중 높이 0.15m 이상만 남기고 나머지는 잠깐 `forceRenderingOff` → 방향광 회전의 직교 카메라(꺼진 채, `Camera.Render` 한 번, 그림자 · 후처리 · MSAA 끔, 벽 구멍 끔)가 물체 + 그림자가 닿는 바닥 범위를 0.06m/칸(최대 2048)으로 찍어 알파 = 실루엣 마스크 → 전역 `_BakedShadowMask` · `_BakedShadowVP`. 바닥 높이(0.13m) 판 `BakedShadowOverlay` 하나가 자기 위치를 그 행렬로 투영해 마스크(5점 평균) 만큼 곱하기로 어둡게(색 0.62). `LastBakeMs` 측정용.

- **바뀜** (2026-12-07, M41-4 — 회전 뒤 그림자가 툭 바뀜): 마스크 RT 2장(`masks[2]` · `matrices[2]`)을 번갈아 쓴다. `CameraRig.Turning`(회전 시작, 도착 빛 방향 · 0.3초)에 **바로** 다른 장에 굽고, 덮개 셰이더가 옛 장(`_BakedShadowMaskPrev` · `_BakedShadowVPPrev`)을 `_BakedShadowFade`(1 → 0, 카메라와 같은 InOutCubic) 몫만큼 섞는다. 다 돈 뒤(`Quarter`) 바깥 벽이 다시 지어지면 다음 프레임에 한 번 더 굽고 0.25초 `임시` 섞음 → 회전당 굽기 2번(각 약 8ms, 에디터). 섞는 동안 덮개 판 = 옛 · 새 그림자 범위 합. `_BakedShadowFade`가 0이면 셰이더는 옛 장을 읽지 않는다.
- **바뀜** (2026-12-07, 사용자 — 빛은 건물 · 사무실 한가운데 천장 여러 곳, 벽 그림자는 안쪽으로 지지 않음): 사무실 방 벽(열린 모듈의 `Walls` 아래)도 벽 채널 R로 찍어 건물 안에는 안 깐다(바깥 벽과 같음). 방 안 가구 · 선반 그림자(A)는 그대로.
- **바뀜** (2026-12-08, M42-5 사용자): 하차 · 상차장 주차장(`WallFadeTarget` 아래 = `truck_parking1` · 기둥, 2026-12-11부터 P4 `Exit` · `Wall_S/N` · 기둥)도 벽 채널 R — 주차장 그림자가 공장 안 바닥에 안 깔림.

- **주의**: 그림자는 바닥(판 높이)에만 생기고 물체 옆면 · 윗면에는 없다. 캐릭터(스킨) · 캐릭터에 붙은 것(`CarryStack` 아래 = 도구 · 지게차 · 든 상자, 2026-11-27 — 구운 자리에 그림자가 남던 것, 블롭으로) · 상자 · 트럭(그림자 끔) · 바닥 타일 · 발판은 안 찍힌다. 즉 움직이지 않는 물체만 굽는다. 마스크 RenderTexture 최대 2048² ARGB32(약 16MB). 에디터 TycoonTest: 첫 굽기 489ms(셰이더 준비 포함, 씬 시작 때) · 다시 굽기 3.5ms, Game 씬 2.3~2.5ms. 물체마다 미리 구운 그림자를 프리팹에 넣는 방식은 안 씀 — 모듈이 회전 · 이동하면 그림자 방향이 빛과 어긋나고, 벽은 실행 중에 만들어지며, 옆 물체에 떨어지는 그림자를 담을 수 없다. 부지 신호 없이 물체를 새로 놓는 코드를 추가하면 `Schedule()`을 부른다.



#### PaletteShade (2026-12-02)

[Visuals/PaletteShade.cs](../Scripts/Visuals/PaletteShade.cs) · 재질 `Art/Materials/M_PropUnlit`(URP Unlit + `Color_Pallet`) · 버퍼 `Art/PaletteShade/{프리팹}.asset`

- **역할**: 팔레트 셰이딩 (LightBaking.md 11절). 메시는 원본 fbx 그대로, 회전(0 · 90 · 180 · 270°)마다 UV0만 담은 버퍼를 `additionalVertexStreams`로 붙여 면마다 팔레트 칸(밝기)을 바꾼다. 언릿이라 게임 라이트를 안 받는다.
- **동작**: `Start`에서 한 번, 그리고 `Refresh(root)`(아래 전부)를 부를 때만 월드 y 회전(`Rotation`, 90° 단위)의 버퍼를 붙인다. 매 프레임 보지 않는다.
- **연결**: `Refresh` 호출 = `ObjectPlacer.RotateSelected` · 되돌리기, `SiteGrid` 모듈 옮기기 · 돌리기(`ApplyArrangement` · 기존 모듈 자리 바꿈). `ApcTestTool`이 붙이고 채운다.
- **주의**: 실행 중 오브젝트를 돌리는 코드를 새로 넣으면 `Refresh`를 부른다. 버퍼를 붙인 렌더러는 정적 · 동적 배칭에서 빠진다(SRP 배처는 유지).
- **바뀜 (2026-12-07, M41-5)**: 게임 프리팹에서 전부 뗐다(29개, 재질 `M_Prop`으로 — 인스턴싱용 재질 통일). 지금은 `ApcTestTool` 비교 씬에서만 쓴다(`M_PropUnlit` 에셋은 지웠고 도구가 실행할 때 다시 만든다). `Refresh` 호출은 남아 있지만 붙은 게 없어 아무 일도 안 함. 떼면서 남은 `{프리팹}_{i}_Flat` 메시(40개)는 프리팹이 계속 씀.

#### SkinnedCombine (2026-11-27)

[Visuals/SkinnedCombine.cs](../Scripts/Visuals/SkinnedCombine.cs)

- **역할**: 알바 스킨 메시 합치기 — 드로 줄이기. 알바 1명 = 스킨 메시 6개 × (툰 + 외곽선 2패스 + PC는 깊이 · 노멀) 드로라 100명이면 배치 2000 가까이 됐다.

- **동작**: 정적 `Combine(코스튬 루트)` — `StaffWorker.Setup`이 고른 코스튬에 부른다(CharacterToon이 이미 재질을 바꾼 뒤). 켜진 SkinnedMeshRenderer들의 정점 · 노멀 · 탄젠트 · UV · 색 · 뼈 가중치를 이어 붙이고(정점은 원래 메시 공간, bindpose 그대로 — 스킨 결과는 렌더러 위치와 무관), 뼈 배열은 부품 순서대로 이어 붙인다(중복 허용). 재질별 서브메시 → 새 자식 `CombinedSkin` 렌더러 하나, 원래 부품은 끈다(남겨 둠). 재질 2~4개가 셰이더 · 값 · 켜진 패스가 같고 텍스처만 다르면(유니폼 피부 · 옷 · 머리) `Graphics.CopyTexture`로 2×2 아틀라스(GPU만, 기기 압축 형식 그대로, 밉은 압축 블록 크기까지) + UV를 칸으로 옮겨 **서브메시 1개 · 공유 재질 1개**. 합친 메시 · 아틀라스는 코스튬(메시 · 재질 묶음)마다 한 번 만들어 캐시.

- **주의**: 메시 fbx는 Read/Write 켬(`Art/Model/Worker` 알바 fbx 5개, 꺼져 있으면 합치지 않음). UV가 0~1 밖이면 아틀라스가 깨진다(유니폼 0.014~0.987 확인). 플레이어는 합치지 않음. 결과(TycoonTest 알바 100명): PC 기본 화면 배치 2323 → 1376(합치기만), 줌아웃 추정 알바 1명 스킨 드로 8.2 → 3.2(아틀라스 포함), 유니폼 95명 서브메시 1 · 코스튬 5명은 재질 1~2라 그대로. 아틀라스 텍스처 형식(Android 빌드 설정이면 ASTC)을 이 기기가 못 쓰면(`SystemInfo.IsFormatSupported`, PC 에디터) 아틀라스 없이 합친다 (2026-11-27 — 전에는 `new Texture2D` 실패 NRE로 TycoonTest 알바 뽑기가 첫 명에서 멈춤). 텍스처 크기(밉마다)가 압축 블록(ASTC 6×6 등)으로 나누어떨어지지 않으면 아틀라스를 안 만든다 — 512²는 Android에서 아틀라스 없음(깨짐 방지, 2026-11-27). 합친 뒤 `Animator.Rebind()` — 알바 Animator가 CullUpdateTransforms라 묶을 때 본 렌더러(합치며 끈 것)만 알면 늘 안 보임으로 판단해 뼈가 멈춘다 (2026-11-27).



#### CharacterToon

[Visuals/CharacterToon.cs](../Scripts/Visuals/CharacterToon.cs)

- **역할**: 캐릭터 툰 + 검정 외곽선. 켜지면 자식 `SkinnedMeshRenderer`(꺼진 코스튬 포함)의 URP Lit 재질을 "원래 재질 사본 + `M_Toon`(`APC/Toon`, `Shaders/Toon/APC_Toon.shader`) 셰이더"로 바꾼다. 외곽선은 같은 셰이더의 Outline 3패스라 슬롯을 붙이지 않는다(2026-11-24부터. 전엔 마지막 슬롯에 `M_Outline`을 붙여 마지막 서브메시에만 선이 생겼고, 지금은 서브메시마다 생김). Lit에 없는 값(그림자 · 외곽선)은 `M_Toon`에서 복사, 사본은 `OutlineOuter` 끔. `outline` 체크를 끄면 외곽선 패스도 끔. 끄면 되돌림. 들고 있는 상자(MeshRenderer)는 건드리지 않음. **바뀜** (2026-12-01, 버그): 툰 사본은 `OnDestroy`에서만 지운다 — 합친 스킨(SkinnedCombine, 아틀라스 없을 때)이 사본을 직접 들고 있어, 퇴근(꺼짐) 때 지우면 다음 파트에 코스튬이 재질 없음(보라색)이 됐다.

- **연결**: 씬 `Player` · `StaffWorker` 프리팹 루트 (MCP).

- **주의**: 2026-11-24 Shader Graph → HLSL(같은 화면, 픽셀 차이 0). 그래프처럼 라이트 색 · 그림자 받기 · 안개 · `_BaseMap` 타일링은 안 쓰고 SSAO는 곱한다. 패스 = ForwardToon · ShadowCaster · DepthOnly · DepthNormals · OutlineMask · OutlineHull · OutlineOuter, 인스턴싱 변형 없음(스킨 메시 전용). 스텐실 규칙을 바꾸면 `APC_OutlineStencil.shader`와 함께 고친다(함수는 `Shaders/Outline/APC_Outline.hlsl` 공용). APC_Toon은 그림자색 = 채도(원색, `_ShadowSaturation` 0~3, 기본 1) × 명도(`_ShadowBrightness` 0~1, 기본 0.5) × 색조(`_BaseMap` A채널로 `_ShadowWarmColor`(검정) ↔ `_ShadowCoolColor`(흰색) 섞음, 둘 다 기본 흰색), 밝은 쪽 = 원색으로 따로 만든 뒤 빛 경계로 섞는다. 경계는 `smoothstep(0.5 ± _ShadowSoftness, N·L)`(0.001~0.5, 기본 0.1)로 그라데이션. 이 네 값은 Lit 재질에 없어서 사본을 만들 때 `M_Toon` 값을 복사한다. 사본은 켜질 때 만드므로 Play 중에 M_Toon 값을 바꾸면 컴포넌트를 껐다 켜야 반영된다.



#### ObserveOutline · ObserveOutlinePicker

[Visuals/ObserveOutline.cs](../Scripts/Visuals/ObserveOutline.cs) · [Visuals/ObserveOutlinePicker.cs](../Scripts/Visuals/ObserveOutlinePicker.cs)

- **역할**: 알바를 탭하면 외곽선을 흰색(`M_Outline_Observed`)으로 (한 번에 한 명, 다시 탭 · 빈 곳 탭 = 해제). Picker는 Play 시작 때 스스로 생김(DontDestroyOnLoad), 렌더러 범위로 고름(콜라이더 없음), 드래그 · UI 탭 무시.

- **동작**: 외곽선 슬롯(`APC/OutlineStencil`)은 `M_Outline_Observed`로, 툰 재질(`_StencilGroup` 있음)은 관찰 사본(그룹 255 · 색 · 바깥 테두리를 `M_Outline_Observed` 값으로, `OutlineOuter` 켬)으로 바꾼다. 사본은 해제 때 지움 (2026-11-24).

- **연결**: `ObserveOutline`은 `StaffWorker` 프리팹 루트.



#### OutlinePasses

[Visuals/OutlinePasses.cs](../Scripts/Visuals/OutlinePasses.cs)

- **역할**: 외곽선 셰이더(`APC/OutlineStencil` · `APC/Toon`)의 LightMode 패스 3개(Mask · Hull · Outer)를 카메라마다 넣는다 — 렌더러 에셋 수정 없음. Play 중에만(편집 화면엔 외곽선 없음).
- **바뀜 (2026-12-11, 최적화 3차)**: 게임 카메라가 줌아웃(`CameraRig.ZoomedOut`, 40m 넘음)이면 Mask · Hull을 넣지 않는다 — 일반 외곽선이 모두(캐릭터 포함) 꺼지고 관찰 테두리(Outer)만 남음. 줌아웃 Batches 342 → 186 (Optimization.md 1.2i). R2-5: 줌 값은 `CameraRig`가 `GameZoomedOut`에 넣는다(렌더 콜백이라 주입 못 받음).

- **바뀜 (2026-12-15)**: 저사양 등급(`GraphicsTier.Low`)이면 Mask(안쪽 선)를 넣지 않는다 — 테두리(Hull)만.
- **주의**: 렌더러 에셋에 같은 LightMode Render Objects 피처를 넣으면 두 번 그려진다. 에디터 `OutlineValidator`가 확인.

#### GraphicsTier

[Visuals/GraphicsTier.cs](../Scripts/Visuals/GraphicsTier.cs)

- **역할**: 저사양 등급 (2026-12-15 사용자). 기기 RAM 4GB 이하(`LowMemoryMb` `임시`)면 `Low` — 렌더 배율 0.65(`LowRenderScale`), `OutlinePasses`가 Mask를 뺀다.
- **연결**: `GameManager.Awake`가 `Apply()` 한 번. 결과는 로그 `[GraphicsTier] RAM …MB → 저사양/보통`.
- **주의**: 에디터는 건너뛴다(렌더 에셋 자산 `renderScale`을 고치게 됨). fuffi(2.8GB) = 저사양, 8GB 테스트 기기 = 보통.



#### PropPalette

[Visuals/PropPalette.cs](../Scripts/Visuals/PropPalette.cs)

- **역할**: 모델 색 팔레트 고르기 (M22, 2026-11-26). 새 모델(`Art/Model/Prop`)과 옛 모델(`Art/Model/Prop_old`)은 팔레트 텍스처가 달라, 갈아 끼운 모델에 `M_Prop`(새) 또는 `M_Prop_Old`(옛)를 입힌다. 정적 `Pick(fbx 재질, modern, legacy)` · `Apply(렌더러, modern, legacy)`.

- **동작**: fbx 렌더러 재질이 이미 legacy(`M_Prop_Old`)면 옛 모델로 본다 — fbx는 가져올 때 폴더대로 `M_Prop` · `M_Prop_Old`를 입고 나온다(`FlatMaterialImport` v4).
- **바뀜 (2026-12-07, M41-5)**: 옛 판정(fbx 내장 재질의 `_BASE_COLOR_MAP`이 옛 텍스처인지)은 Prop_old fbx에 내장 재질이 없어져 `재질 == legacy` 비교로 바꿈.
- **바뀜 (2026-12-11, M47-3)**: fbx 재질이 modern과 **같은 셰이더**면(예: `Prop_2` = `M_Prop2`) 갈아 끼우지 않고 그대로 둔다 — 안 그러면 Prop_2 상자 · 트럭이 Prop_1 팔레트로 색이 틀어짐.
- **주의** (2026-12-12): 그래서 `M_Prop`과 `M_Prop2`는 **셰이더를 늘 같이** 바꾼다 — 한쪽만 바꾸면 Prop_2가 `M_Prop`(다른 팔레트)으로 갈아 끼워진다. 지금 둘 다 `APC/MatCapToon`.

- **연결**: `Cargo.ShowModel` · `RepackTable`(열린 상자) · `InboundTruck.SetModel`이 `LogisticsConfig.LegacyPropMaterial`(M_Prop_Old)과 함께 부른다.

- **주의**: shortcut — Prop_old 모델이 모두 새 모델로 바뀌면 클래스 · `legacyPropMaterial` · `M_Prop_Old`를 지운다. 프리팹 · 씬에 놓인 옛 모델 렌더러는 `M_Prop_Old`를 직접 단다.



#### FacingIndicator

[Visuals/FacingIndicator.cs](../Scripts/Visuals/FacingIndicator.cs)

- **역할**: 발밑 원형 링 + 앞쪽 삼각형으로 바라보는 방향 표시 (2026-11-20).

- **동작**: `Start`에서 링(48조각) + 삼각형(+Z) 메시를 만들어 자식 `FacingIndicator`(발 + `height`)로 붙인다 — 캐릭터 회전을 그대로 따름. 그림자 없음. 반지름 · 두께 · 삼각형 크기는 인스펙터.

- **연결**: 씬 `Player` 루트(씬 YAML 직접 추가), 재질 `Art/Materials/M_FacingIndicator`(URP 투명 Unlit, 흰색 알파 0.7). 재질이 비면 표시하지 않음.



### 4.9c BrokeCash — 정산 저금통 깨기 (R&D)



2026-11-20. 같은 연출을 **DOTween 버전**과 **2D 스켈레톤 버전**(다음 작업)으로 따로 만들어 비교한다. 씬 `Assets/Scenes/BrokeCashScene.unity` = DOTween 버전 (메뉴 `APC > Broke Cash > Build DOTween Scene`로 다시 만듦). 2D 직교 카메라 · 스프라이트, Game 씬 · 정산 팝업과는 아직 연결 안 함.

흐름: 사슬에 매달린 유리 저금통이 내려와 출렁 → 쩌적(우측 하단 금이 한 번에) → 0.3초 뒤 깨짐 → 구멍에서 돈 조각이 흘러내려 바닥 더미 → 조각마다 `CashFlyEffect`로 좌측 하단 "정산할 돈"에 날아가 숫자 증가 → 영수증 안내. 0원이면 먼지 · 나방 · 단추 개그.



#### BrokeCashPlan

[BrokeCash/BrokeCashPlan.cs](../Scripts/BrokeCash/BrokeCashPlan.cs)

- **역할**: 한 번의 연출 계획 (순수 계산, 공용). `Create(번 돈, 기준, config, 날아가는 때, seed)` → 비율 · t · 단계(1 동전 · 2 + 지폐 · 3 + 다발) · 조각마다 종류 · 금액 · 출발 시각 · 더미 자리 · 날아가는 시각. 같은 seed면 결과가 같다 (두 버전 비교용).

- **동작**: 금액은 종류 가중치 비례로 나누고 나머지는 마지막 조각 → 합 = 번 돈. 시각은 깨지는 순간 기준. `FillAt(t, 구멍 높이)` = 깨진 뒤 남은 돈 높이.



#### BrokeCashDirector

[BrokeCash/BrokeCashDirector.cs](../Scripts/BrokeCash/BrokeCashDirector.cs)

- **역할**: 연출 진행 (공용). `Play(번 돈, 기준, 모드, seed)` · `Skip()` · `Finished`.

- **동작**: 몸체(`PiggyBody`)에 Prepare → Lower → (crackDelay) Crack + "쩌적!" → (breakDelay) Break + "와장창!" · 유리 조각 12 · 카메라 흔들림 → 조각마다 구멍에서 `DOJump`(+회전) → 착지(납작 + 튐, 아래일수록 앞) → `Fly` 시각에 숨기고 `CashFlyEffect.Fly` → 도착마다 `BrokeCashHud.Add`. 다 도착하면 Finish → 영수증 안내. 배경(벽 · 바닥 사각형)은 Awake에 코드로.

- **주의**: 모든 트윈 `SetUpdate(true)`(정산 중 timeScale 0 대비) + `SetId(this)` — 건너뛰기 · 다시 재생은 `DOTween.Kill(this)` 한 번. 늦게 도착한 비행은 `playId`로 무시. 조각 120개라 Awake에서 `DOTween.SetTweensCapacity(1250, 312)`.



#### PiggyBody · PiggyBodyTween

[BrokeCash/PiggyBody.cs](../Scripts/BrokeCash/PiggyBody.cs) · [BrokeCash/PiggyBodyTween.cs](../Scripts/BrokeCash/PiggyBodyTween.cs)

- **역할**: `PiggyBody`(추상, 공용) = 안에 든 돈(몸통 타원 `SpriteMask` 안 격자 스프라이트, `SetFill`로 높이만큼 보임) · 금(`PiggyCracks`) · `HolePosition` · `HoleFraction`. 움직임 `Lower` · `Crack` · `Break` · `SnapBroken`은 버전마다.

- **PiggyBodyTween**: 오브젝트 = 사슬 고정점(화면 위 밖), 자식 `Body`(유리 이미지 한 장)를 통째로. 내려옴 `DOMoveY`(OutBack 1.6) · 출렁 = `DOLocalRotate` 왕복 Sequence(진폭 × −0.62씩 6번) · 쩌적/깨짐 = `Body.DOPunchPosition`.

- **연결**: 이미지 `Art/Temp/BrokeCash/Piggy_Glass.png`(1024 × 572, 100 px = 1) + 재질 `M_SpriteMultiply`. 몸통 · 구멍 · 고정점 위치는 빌더가 이미지 픽셀 좌표로 잡음(몸통 (520, 305) 반지름 262 × 188, 구멍 (727, 430)).



#### PiggyCracks

[BrokeCash/PiggyCracks.cs](../Scripts/BrokeCash/PiggyCracks.cs)

- **역할**: 우측 하단 금 · 구멍 (공용). 위치 = 금 시작점 = 돈이 나오는 곳. `Prepare(seed)` → 금 11줄(LineRenderer 흰 번짐 + 어두운 선, 대부분 몸통 안쪽으로) · 구멍 테두리 12각을 뽑고 숨김, `Crack(초)` = 한 번에 퍼짐 + 반짝임, `Break` = 구멍 테두리.

- **주의**: 로컬 좌표라 부모(DOTween 이미지 · 스켈레톤 금 뼈)를 따라감.



#### BrokeCashHud · BrokeCashArt · BrokeCashTester

[BrokeCash/BrokeCashHud.cs](../Scripts/BrokeCash/BrokeCashHud.cs) · [BrokeCash/BrokeCashArt.cs](../Scripts/BrokeCash/BrokeCashArt.cs) · [BrokeCash/BrokeCashTester.cs](../Scripts/BrokeCash/BrokeCashTester.cs)

- **BrokeCashHud**: 좌측 하단 "정산할 돈"(아이콘 = `CashFlyEffect` 목표) — `Add`(숫자 + 튐) · `Finish`(큰 튐 + 색) · `ShowEmpty`("…텅") · `ShowReceipt`(아래 가운데 안내).

- **BrokeCashArt**: 동전 · 지폐 · 다발 · 원 · 유리 조각 · 단추 · 사각형 스프라이트를 코드로 그려 캐시 (아트 오면 교체).

- **BrokeCashTester**: IMGUI 오른쪽 위 — 번 돈 예시(0 · 60 · 200 · 450 · 900) · 번 돈/기준 입력 · 날아가는 때(착지하자마자 / 다 쏟아진 뒤) · 다시 재생 · 같은 모양 다시 · 건너뛰기 · 배속(`DOTween.timeScale` 1 · 0.5 · 0.25). 시작하면 450 / 300.



### 4.10 Debugging



#### DebugMenu

- **M56-14 (2026-12-16)**: [최종 형태] = 엑셀 `배치 좌표` Lv.15 자리(`FinalFormLayout.Lv15`, 새 파일 [Debugging/FinalFormLayout.cs](../Scripts/Debugging/FinalFormLayout.cs) — "id,x,y,너비,깊이" 315줄, 월드 = (6 + x + 너비/2, 6 − y − 깊이/2)) — 벽(하차 · 상차) → `PlaceSortStations`(9) → 선반 · 쉼을 `DebugPlaceAt`, 못 놓은 것은 `DebugFill`로 수만. `FinalObjects` = 지게차 4 · 분류 작업대 9만. 옛 '하차 4 · 선반 색마다 2' 수는 삭제.
- **2026-12-16**: [최종 형태] 휴게(소파 · 자판기 · 휴지통)는 `DebugFill(..., fromEnd: true)`로 반대 끝부터 — 지게차와 떨어뜨림.
[Debugging/DebugMenu.cs](../Scripts/Debugging/DebugMenu.cs)

- **M54 (2026-12-15)**: [최종 형태] 오브젝트 순서 = 하차(`DebugFill`) → `PlaceSortStations`(하차 팔레트를 위에서부터: 벽 방향 5m 안에 작업대가 있으면 그 벨트에 합류, 없으면 바깥 9m에 새 작업대 — 열린 바닥 밖 · 존 겹침이면 벽 따라 ±1 ~ 5m. `ObjectPlacer.DebugPlaceAt` + `BeltPlacer.DebugConnect`) → 나머지 `DebugFill`. 분류 작업대 2개 = 팔레트 2개씩(여러 면으로 넣으면 작업대 안이 벨트에 둘러싸임).
- **M51-4 (2026-12-14)**: [튜토리얼 다시 (세이브 지움)] = `TutorialGuide.ReplayFirst` 켜고 `GameSave.DeleteAndRestart`.
- **역할**: 치트 메뉴 (IMGUI). 에디터 · Development 빌드에서 동작하고, `releaseBuild`(기본 켬, 2026-11-20)면 일반 빌드에서도 동작한다 — 출시 전에 끈다. **왼쪽 아래** `DEBUG` 버튼 또는 F1.

- **여는 버튼** (2026-12-14 사용자: 큰 버튼 둘이 보관함을 가림): 왼쪽 아래 구석에 작은 톱니 그림 버튼(52px, `GearIcon` — 그림 파일 없이 코드로 그림) 하나. 누르면 오른쪽에 `[DEBUG]` `[CHEAT]`가 펼쳐지고, 다시 누르면 패널까지 닫힌다. F1은 펼치고 DEBUG를 연다.
- **탭 둘** (2026-11-29): `[CHEAT]` = 진행을 바꾸는 것 — 현금 · 현금 존 · 레벨 · 황금 트럭 · 파트 종료 · 오프라인 지급(+N분 · Claim) · 무료 알바(`+직무` 한 줄 3개, 100명 섞어 생성) · 해금(`Unlock`). `[DEBUG]`(F1) = 진행은 그대로인 도구 — 배속 · 일시정지 · 튜토리얼 넘기기 · 끄기 · 오프라인 모드 · 비교 · 서버 시간 · 종료 저장 · 코스튬 100% · Think x4 · 알바 목록 · 시작 건너뛰기 · 제자리 복귀. 한 번에 한 탭만 (`Tab`). 아래 항목 목록은 탭 나누기 전 순서.
- **Overflow** (2026-12-10, `[CHEAT]` 황금 트럭 아래, `DrawOverflowCheats`): 플레이어에게 가장 가까운 고장 안 난 팔레트 · 선반(`StorageOverflow.DebugNearest`)을 — `Pallet fill` · `Shelf fill` = 가득 채움(경고 → 5초 뒤 무너짐 / 터짐, 그사이 알바가 빼 가면 처음부터), `Pallet topple` · `Shelf burst` = 채우고 바로(`DebugOverfill(true)`). 채우는 상자 = 그 보관함에 원래 오는 것: 하차 · 스캔 작업대 = 미분류(`MarkUnsorted`, 트럭처럼), 분류대 = 제 색, 선반 = 제 품목, 상차 = 있는 상자 색(없으면 첫 품목) — 예전엔 더미 첫 상자 색을 베껴 미분류 더미에 색 없는 '분류된' 상자가 생겨 `PlanForShelves` null 키 에러(2026-12-10 고침). `Fix all broken` = 고장 전부 바로 고침(돈 안 씀, `StorageRepair.DebugFixAll`). 머리에 고장 수.
- **Footprints** (2026-12-15, `[DEBUG]` Pause 아래): 발자국 켜고 끄기(`Footprints.enabled`). `Footprints`가 있는 Game 씬에서만 보임, 저장 안 함(시작하면 켜짐).
- **Rest trash** (2026-12-11, `[DEBUG]` Staff 아래, `DrawRestTrash`): 휴게실이 있을 때만. `Fill 30` · `Fill 50` = 모든 휴게실 바닥 쓰레기를 그 수까지 채움(확률 무시, `RestArea.DebugFillTrash`, 이미 많으면 그대로). 머리에 첫 휴게실 `n/50`.

- **항목**: 상태 · 레벨 · 현금 표시 / 현금 +100 · +1,000 · +10,000 / 레벨업 · XP +10 · **Lv.5**(목표 레벨) / 배속 ×1 · ×2 · ×4 / 일시정지 / **다음 모듈 해금**(해금 레벨이 가장 낮은 잠긴 대표 배치 — 묶인 칸은 같이 열림). **Staff (n)** 절: Auto(빈 역할) / Unload / Sort / Pick / Returns 생성, **스트레스 테스트**(2026-11-25): 직무 버튼 여러 개를 켜고 끄고 `Hire 100 mixed (n roles)` = 고른 직무를 돌아가며 100명 생성(`StaffService.Spawn`, 고용금 · 최대 인원 무시, 기본 하차 · 분류 · 피킹), **Costume 100%** 토글(켜면 생성 · 고용 탭 새 후보가 모두 코스튬, `StaffRules.ForceCostume`, Play마다 꺼짐), **성능 A/B** `Think x4`(판단 간격 4배, `StaffWorker.ThinkScale`, 켜지면 성능 패널 `A/B:` 줄 — 2026-11-26, 함께 넣었던 `Anim off` · `Shadow off` · `Res 1/2`는 실기기에서 효과가 없어 지움), 알바별 `이름 spd cap 상태 들고있는수/최대`(앞 12명만, 나머지는 `... +n` — 100줄이면 OnGUI GC가 측정을 흐림). 튜토리얼 중이면 `Tutorial n → next`(단계 건너뛰기) · `Tutorial off`.

- **최종 형태** (2026-12-03, 배치 · 튜토리얼 2026-12-12): CHEAT 탭 맨 아래 `Final form (all max)` → 코루틴 `FinalForm`: `TutorialGuide.Stop`(사장실도 생김) → 최대 레벨 → `PlayerUpgrades.Restore`(적재 · 속도 · 트럭 최대) → `Expand`를 마지막 장까지 → `SiteExpansion.Catalog` 구역 모두 `Unlock` → `ArrangeFinal`: 벨트 전액 환불, `FinalLayout`(5 × 5 표, `""` = 통로, **바뀜** M52-4: 맨 위 줄 = 3 × 1 사무실(여러 칸 모듈은 안 옮김) · 휴게실 2, 방 회전 0 = 문 아래) 자리로 `SiteGrid.ApplyArrangement`, 플레이어는 사무실 문 앞 → `TutorialGuide.SkipGuides` → **바뀜 (M53-10)**: `FinalObjects` 표 수만큼 `ObjectPlacer.DebugFill(ids, counts)`(하차 4 · 상차 색마다 1 · 선반 색마다 2 · 지게차 4 · 소파 4 · 자판기 · 쓰레기통 `임시`, 모듈 자리표는 사무실 · 분류만) → 알바 `HireFinalCrew`: 기존 알바 모두 `Fire` 후 파트(교대 3)마다 20명(S20 부하로 40→20, 2026-12-03) `Spawn` + `SetShift` — 지게차 알바는 지게차 대수만큼 세 파트 모두 근무(지게차 알바 수 ≤ 대수 규칙이 파트를 안 가림), 나머지는 그 파트만: 하차 4 · 분류 3 · 상차 4(M45-2 검수 2 삭제) · 운반 = 나머지(`CrewPerRole` `임시`) → `SiteGrid.NotifyMoved` → 다음 프레임 모든 선반 `Warehouse.RaiseShelfStage`로 최대 단계. 돈은 그대로. 한 번에 약 12초 멈춤(해금 · 확장마다 벽 · 배경 · 길찾기를 다시 만듦).

- **주의**: IMGUI는 EventSystem에 안 잡히므로 `ContainsScreenPoint`로 `UiHitTest`에 영역을 알려 준다. 새 항목은 진행을 바꾸면 `DrawCheats`, 아니면 `DrawDebug`에 추가한다. 패널은 스크롤 뷰 — 마우스 · 터치 드래그(버튼 위에서도) · 휠로 내린다. 조이스틱 차단 영역은 패널 영역 전체.

- **주의**: IMGUI는 EventSystem에 안 잡히므로 `ContainsScreenPoint`로 `UiHitTest`에 영역을 알려 준다. 새 치트는 `DrawContent`에 추가한다. 패널은 스크롤 뷰 — 마우스 · 터치 드래그(버튼 위에서도) · 휠로 내린다. 조이스틱 차단 영역은 패널 영역 전체.



#### PerformanceHUD

[Debugging/PerformanceHUD.cs](../Scripts/Debugging/PerformanceHUD.cs)

- **역할**: 성능 측정 패널 (2026-11-20, 사용자 제공 코드). 지금은 `TycoonTest.unity`에만 있음 (`TycoonTestBuilder`가 `PerformanceHUD` 캔버스 · 정렬 1000으로 만듦).

- **바뀜 (2026-12-01, 사용자 — 최적화용)**: 줄 = FPS 지금 · 누적(끊김 >33ms 수) / CPU 메인 · 렌더 스레드 · GPU + `Bound:`(가장 긴 쪽 = 병목) / 스크립트 Update · LateUpdate 시간(개발 빌드만) / Batches · SetPass · 삼각형 · 정점 · 화면 해상도 / 메모리 · 관리 힙 · 텍스처 · 메시 · GC KB/s · 수집 수 / 알바 상태 한 줄 · Think · 길 요청 / 벽 컷아웃 스캔 ms · 그림자 굽기 ms. 프로파일러 기록은 패널이 열려 있을 때만 켬(닫으면 비용 0). 빌드에도 들어감(`AndroidBuilds`의 빌드 제외 삭제). Game · GameVertical · TycoonTest 씬에 있음.

- **동작**: 왼쪽 아래 DEBUG 오른쪽 [PERF] 버튼 · F2로 열고 닫음 (처음 열림, `startOpen`). 열려 있을 때만 0.5초마다 FPS · 프레임 시간, CPU 메인 · 렌더 · GPU 시간(`ProfilerRecorder`), 정점 · 삼각형 · 드로우콜 · 배치 · SetPass, Unity 할당 · 예약 · 관리 힙 · 기기 RAM을 글자로. 2026-11-20 추가: 구간 안 가장 긴 프레임(`max`), 벽 찾기 시간(마지막 · 최대) · 바꾼 벽 수(`WallCutout` 정적 값), GC 할당 KB/s · 프레임 최대(`GC Allocated In Frame`). **누적 평균 `[Avg n s]`**: 패널을 연 때부터(닫았다 열면 처음부터) FPS · 프레임 평균 · 최대 · 33ms 넘은 프레임 수(끊김, 20ms는 실기기 평균 근처라 올림) · 벽 찾기 평균 × 횟수 · GC KB/s · 늘어난 GC 횟수. 2026-11-23 추가: `NavMesh Build` 마지막 · 최대 ms · 횟수(`SiteNavMesh`), 누적 `Paths` 초당 길 요청 · 길 없음 수 · 알바 수(`StaffWorker.PathRequests` · `NoPathCount`). 2026-11-26 추가: `Staff:` 상태별 알바 수(Go = 일하러 이동 · Work · Hold(짐 든 수) · ToPark = 대기 위치로 이동 · Parked · Idle), `Think max n/frame`(구간 안 한 프레임 판단 최대, `StaffWorker.TakeMaxThinksPerFrame`이 읽고 0으로). **바뀜 (2026-11-26, 알바 최적화 측정용으로 줄임)**: 남은 것 = 지금 FPS · 프레임(max) · CPU 메인 · GPU · GC KB/s(프레임 max), 누적 평균 FPS · 프레임 · max · 33ms 넘은 수 · GC KB/s · GC 횟수, 메모리(`Mem 할당/예약MB  Heap 관리 힙MB`, 2026-11-26 다시 넣음 — 기기 RAM 판단용), 알바 수 · 상태 분포 · Think max · 길 요청/s · 길 없음. 뺀 것 = 벽 찾기 · NavMesh 굽기 · 트럭 풀 · 정점/삼각형/드로우콜/배치/SetPass · PathPending(NavMesh 삭제). 세로 화면: Awake의 `FitPortrait`가 씬 배치를 무시하고 패널을 왼쪽 가운데(x 12) 456 × 530, 글자 21로 맞춘다(1080 높이 기준 세로 캔버스 폭 약 480). 패널 · 글자는 터치를 막지 않음(`raycastTarget` 끔).

- **주의**: Awake에서 `Application.targetFrameRate = 120`(인스펙터 `targetFPS`). CPU 렌더 · GPU 시간은 Frame Timing Stats가 꺼져 있거나 에디터에서는 N/A일 수 있음. GC 할당은 Development 빌드에서만 값이 있음(일반 빌드 N/A), 에디터 값은 에디터 할당까지 섞여 큼. 패널 380 × 580 → 480 × 880 (글자 줄 늘어서, 씬은 위쪽 왼쪽 모서리 유지 — 씬 패널 위치는 빌더와 다름).

- **바뀜 (2026-11-26)**: GPU 시간은 프로파일러 카운터가 없으면 `FrameTimingManager`로 읽는다(Player Settings `Frame Timing Stats` 켬 — 기기 · 그래픽 API가 지원하지 않으면 N/A). 맨 아래 `A/B: think x4` = DEBUG 판단 간격 토글이 켜짐.



#### TycoonTest

[Debugging/TycoonTest.cs](../Scripts/Debugging/TycoonTest.cs)

- **역할**: 타이쿤 시험 씬 `Scenes/TycoonTest.unity` 전용 (2026-11-20). Game 씬에는 두지 않는다. `Site/Logistics`에 붙음.

- **동작**: Start에 `PartService.AlwaysOpen` 켬 → `targetLevel`(5, 회사 4곳 전부)까지 레벨업 → 지갑에 `startCash`(100,000) → 네비메시가 생기면 직무별 수(인스펙터, 기본 0)만큼 `StaffService.Spawn`을 `spawnInterval`(0.1초) 간격으로 (고용금 · 최대 인원 무시). **바뀜 (2026-11-20)**: 자동 78명 → 기본 0명, 알바는 고용 탭이나 DEBUG Staff 버튼으로 직접 (최적화 시험용). **바뀜 (M50-9, 2026-12-14)**: 빌더가 자동 100명(하차 15 · 스캔 15 · 분류 35 · 상차 35)을 넣고, 시작할 때 상차 트럭을 색마다 최대 대수 · 최대 단계로 준다(트럭은 사야 오므로). `AlwaysOpen`이면 `PartService` 시계가 멈춘다 — 흐르면 180초 뒤 교대 때 1파트 직무만 있는 알바가 모두 퇴근했다.

- **연결**: 씬 · 데이터는 `TycoonTestBuilder`가 만든다.

- **측정 씬 `Scenes/TestOne.unity`** (2026-11-26, TycoonTest 복사): DEBUG 메뉴 · 성능 패널을 빼고 `FpsCounter`만 왼쪽 아래, `TycoonTest` 직무별 수 = 하차 25 · 보관 35 · 상차 30 · 지게차 10 = **알바 100명**(시작 때 0.1초 간격). 빌드 설정에는 넣지 않았다. 빌더로 다시 만들지 않으므로 TycoonTest를 다시 빌드해도 그대로.

- **주의 (2026-11-26 main 머지)**: TycoonTest · TestOne의 `BeltPlacer`에 main M20-5 버튼(`BeltMode` · `ScanMode` · `ScanRemove`)이 없어 Play하자마자 NRE — Game 씬 것을 복사해 연결했다. `TycoonTestBuilder`로 다시 만들면 Game 씬을 복사하므로 문제없다.



#### FpsCounter

[Debugging/FpsCounter.cs](../Scripts/Debugging/FpsCounter.cs)

- **역할**: FPS 한 줄 (2026-11-26, `TestOne` 씬). 0.5초마다 `FPS n  ms` — `TMP_Text.SetText` 서식이라 갱신해도 문자열을 만들지 않는다.

- **주의**: Awake에서 `Application.targetFrameRate = 120`(인스펙터 `targetFPS`) — 없으면 Android 기본 30에 묶여 실제 FPS가 안 보인다. **바뀜 (2026-12-07, M41-1)**: `FrameLimit.Apply(targetFPS)` — DEBUG에서 고른 값이 있으면 그것.

#### FrameLimit

[Debugging/FrameLimit.cs](../Scripts/Debugging/FrameLimit.cs)

- **역할**: 목표 프레임 고르기 (M41-1, 2026-12-07, GDD 14.5). 정적 `Options` {30, 60, 120} · `Set(fps)`(목표 프레임 + PlayerPrefs `APC.FrameLimit` 저장) · `Apply(기본값)`(저장 값 없으면 기본값).
- **연결**: `DebugMenu` DEBUG 탭 Speed 아래 [30fps] [60fps] [120fps](고른 것 `[ ]`) · 설정 창 프레임 칸. `GameManager.Awake` · `PerformanceHUD.Awake` · `FpsCounter.Awake`가 `Apply()`.
- **바뀜 (2026-12-15 사용자)**: 기본값을 `Default` = **30** 하나로 — 전엔 `Apply(기본값)`이라 성능 패널 · FPS 창이 120을 먼저 넣을 수 있었다. 60 · 120은 고를 때만.

#### RenderingProbe

[Debugging/RenderingProbe.cs](../Scripts/Debugging/RenderingProbe.cs)

- **역할**: 렌더링 원인 가르기 (2026-12-04, 브랜치 `rendering-test`). `Scenes/RenderingTest.unity`(Game 씬 복사, Static 실험은 뺌)에만 있다. `mobilePipeline`(= `Mobile_RPAsset`)을 F5 · `startMobile` · 실행 인수 `-rp=mobile`로 바꿔 끼우고(오른쪽 위 IMGUI 한 줄에 지금 에셋) OnDestroy에서 되돌린다. 실행 인수 `-measureView` = 5초 뒤 에디터 측정과 같은 시점(카메라 모드 · 최대 거리 · 초점 (24, 0, −10), `CameraRig` 비공개 값을 리플렉션). 결과 줄은 빌드에선 Player.log, `api=`(그래픽 API)도 남긴다. 결과 줄에 `rp=` · `editorLoop` · `presentSpikesWithEditorLoop>5ms`도 남긴다.
- **동작**: `[DefaultExecutionOrder(-1000)]` Awake에서 `TruckRig.DebugView = truckMode`, OnDestroy에서 `Normal`로 되돌림. 모드는 트럭이 모델을 처음 만들 때 적용 → 모드를 바꾸면 Play를 다시 한다. `measure`(기본 켬)면 Play `settleSeconds`(30초) 뒤 `frames`(600)프레임을 ProfilerRecorder로 재서 콘솔 한 줄 `[RenderingProbe] mode=… batches setPass verts mainMs gpuMs present · presentGpu · targetFps(평균 · 최대 · 10ms 넘은 수)` + static `LastResult`. 마커 = `GfxDeviceD3D12.WaitForLastPresentation`(.WaitForGPU), `WaitForTargetFPS` — D3D12 아니면 n/a.
- **연결**: `TruckRig` (모드 뜻은 그 항목). 계획 `docs/superpowers/plans/2026-12-04-rendering-test.md`.

#### OptimizationProbe (2026-12-05)

[Debugging/OptimizationProbe.cs](../Scripts/Debugging/OptimizationProbe.cs)

- **역할**: 최적화 2차 단계 전 · 후 측정 (설계 5장). 씬에 두지 않고 MCP · 디버그 코드가 붙인다.
- **동작**: `PrepareStandard(workers = 40)` = `GameSave.DebugBlockSave` 켬 · 품질 `Mobile` · 무작위 씨앗 1234 · 알바를 하차 · 분류 · 피킹 · 스캔 차례로 N명까지. `ZoomOutView()` = 자유 모드 · 최대 거리 · 초점 (24, 0, −10)(`CameraRig` 비공개 값 리플렉션). `Run(label, frames = 300)` = Batches · SetPass · 정점 · 메시 메모리 · PlayerLoop 평균/최대 · GC를 재 콘솔 한 줄 `[OptimizationProbe] …` + static `LastResult`, 끝나면 스스로 지움.
- **주의**: 단계 사이 비교는 게임 상태가 흔들려 Batches ±50 — 효과를 정확히 보려면 `Time.timeScale = 0`으로 같은 프레임 A/B. 결과는 Optimization.md 1.2g.



#### NavBenchmark (+ NavBenchmarkEvents · NavBenchAgents · NavBenchRecorder · NavBenchReport)

[Debugging/NavBenchmark.cs](../Scripts/Debugging/NavBenchmark.cs)

- **역할**: NavMesh vs 방 단위 A* 비교 측정 (2026-11-24). 씬에 두지 않고 메뉴가 Play 중에 붙인다.

- **동작**: 0 보정(실제 알바 100명을 0.1초 간격으로 뽑아 초당 길 요청 수 → 측정 알바 길 요청 간격, 끝나면 끔) → 1 기준 · NavMesh 100명 · A* 100명 × 반복(같은 캡슐 · 속도 · 시드) → 2 길 1개(1000쌍 + 자기 검사) → 3 해금(방 닫았다 열기) · 4 레일(6×1m 상자 1 · 10개, A* 타일별 · 방별 · 전체 / NavMesh carving · 전체 굽기, 예열 1회 + 중앙값). `ProfilerRecorder`로 `PlayerLoop` · `AI 메인` · `Nav.*` 등을 모아 `Logs/NavBench/<시각>/result.md` + 첫 반복 Profiler 기록(.raw).

- **주의**: Deep Profile이 켜져 있으면 C#만 약 100배 느려져 비교가 무의미 — 메뉴가 측정 동안 끈다. 한 프레임에 실제 알바 100명을 뽑자 에디터가 GPU 장치 오류로 꺼진 적 있음(그래서 간격). 실제 알바는 지우지 않고 끈다(들고 있던 화물 풀 보호).



### 4.11 Editor — 에디터 도구

- **SaveMenu (R5, 2026-12-21)**: [Editor/SaveMenu.cs](../Scripts/Editor/SaveMenu.cs) — `APC/Save/Delete Save`(옛 `GameSave` 안 `#if UNITY_EDITOR`). Play 중이면 돌고 있는 `ServerService.Delete()`(서버도), 아니면 `ServerService.DeleteLocal()`.



`Assets/Scripts/Editor/`는 빌드에 포함되지 않는다. 씬 · 프리팹 · 데이터를 **코드로 만들어** 같은 결과를 언제든 다시 얻을 수 있게 한다.



#### CsvRowCodeGen (2026-12-09)

- **역할**: 기획 CSV 1 · 2행(이름 · 타입) → 행 클래스 자동 생성 (`AssetPostprocessor`). 값 가져오기는 CSV 패키지 `com.company.csvsystem`의 `CsvTableAsset<T>`가 맡는다. 규칙은 TechStack 5.4.
- **동작**: `Assets/Data/Tables/*.csv` 가져오기 → 패키지 `CSVParser`로 읽음 → `Assets/Scripts/Data/Generated/{이름}Row.cs`(struct, namespace `APC.Data`)를 다시 씀(내용이 같으면 안 씀). 바뀌면 다음 틱 `Refresh` → 컴파일. 타입 별칭(int32 · single · boolean 등) · `T[]` · enum 이름. 이름 · 타입이 C# 이름이 아니면 쓰지 않고 에러.
- **스키마 → DTO (2026-12-15)**: `Assets/Data/Schema/*.csv`(값 줄 없이 이름 · 타입 · `#한글` 3행) → `{이름}Dto.cs`(`sealed class`, 한글은 주석).
- **연결**: `AlbaMessageTable`(`CsvTableAsset<AlbaMessageRow>`), `SaveDto`. 메뉴 `APC/Data/CSV 코드 생성 자가 점검`.
- **주의**: CSV는 UTF-8(엑셀 기본 CSV = CP949면 한글 깨짐). SO 에셋 Source에 CSV를 연결해야 값이 들어감. 옛 이름 `CsvTables`(같은 날 자체 동기화까지 했으나 기존 패키지와 겹쳐 코드 생성만 남김).

#### BalanceSync (2026-12-15)
[Editor/BalanceSync.cs](../Scripts/Editor/BalanceSync.cs)
- **역할**: 밸런스 CSV 4개(`Assets/Data/Balance/{Economy · Level · Upgrade · Price}.csv`) ↔ SO 양방향. 게임은 SO만 읽는다(빌드 · 서버에 CSV 없음, DTO와 무관).
- **동작**: CSV 저장 → `CsvToSo`, SO 저장(Ctrl+S) → `SoToCsv`(`OnPostprocessAllAssets` → 다음 틱 `Flush`). 같이 바뀌면 CSV 우선, 값이 같으면 안 씀. 값 오류(숫자 아님 · `[Min]` · `[Range]` 밖 · UTF-8 아님 · 모르는 줄) → 그 표는 SO에 안 넣고 콘솔 에러, 고칠 때까지 SO → CSV도 막음.
- **연결**: Economy = `EconomyConfig` · `StaffRules` · `GoldenTruckConfig` · `LogisticsConfig`, Level = `SiteLayout.Stages` + `LevelTable`, Upgrade = `PlayerConfig` + `EconomyConfig` 단계 비용 + `CompanyDefinition.outboundCapacity`(`truckLoad{회사 ID}{단계}` = 색별 상차 트럭 싣는 수), Price = `CompanyDefinition` · `SiteLayout` 모듈 · `ObjectCatalog`. 메뉴 `APC/Data/밸런스 CSV 자가 점검`.
- **주의**: CSV로 줄을 더하고 빼는 것은 Upgrade 단계만(`truckStage` · `truckLoad` 제외). `truckStage`의 효과 값은 빈칸 — `PlayerConfig.truckSteps`의 `value`는 게임이 안 읽는다. 모듈 · 오브젝트 · 레벨은 SO에서 더한다. `#` 열은 설명이라 고쳐도 다시 쓰인다.

#### CsvTableEditorWindow (2026-12-10, 패키지 `com.company.csvsystem/Editor`)

- **역할**: CSV를 엑셀처럼 칸으로 보여주고 고친 값을 같은 CSV 파일에 저장하는 에디터 창. CSV가 원본, SO는 보기 전용.
- **동작**: 패키지 `CSVParser.ParseCSV`로 읽음 → 1행 이름 · 2행 타입은 보기만, 데이터 칸은 `DelayedTextField`(타입에 안 맞으면 빨간 칸 · 저장 막음, `CSVParser.TryParseValue`) · `#` 줄은 회색 → 저장 = RFC 4180로 씀(원래 BOM · LF/CRLF · 따옴표 쓰던 파일이면 문자열 칸 감쌈) → `ImportAsset` → `CsvPostprocessor`가 SO 갱신. 행 번호 버튼 = 행 삭제(확인 창), `+ 행 추가`, `다시 읽기`. 안 저장하고 닫으면 저장 묻기(`hasUnsavedChanges`).
- **연결**: 메뉴 `Assets/CSV 표로 편집` · `Tools/CSV/Table Editor` · `Tools/CSV/Table Editor 자가 점검`(쓰기 → 읽기 왕복).
- **열 추가** (2026-12-10, 사용자): `+ 열 추가` → 이름(C# 이름 · 중복 금지) · 타입(기본 타입 고르기 또는 enum 이름 · `T[]`) · 설명 입력 → 맨 끝에 붙임. 설명은 첫 `#` 줄(3행 한글 이름)에, 데이터 칸은 빈칸(= 기본값). 기본 타입이 아니면 "같은 이름 enum이 있어야 컴파일" 안내. `Tables/` CSV면 저장 후 행 클래스가 다시 생성 → 컴파일.
- **저장 형식**: 줄마다 파일에 있던 칸 수(`fileCells`)를 기억해, 그 뒤 빈칸은 쓰지 않는다 — 짧은 `#` 메모 줄에 쉼표가 붙지 않게(처음 버전은 붙였음, `Personality.csv` 4행 고침). 열 추가 때 꽉 찬 줄은 칸 수도 하나 늘림.
- **주의**: 열 지우기 · 이름 · 타입 바꾸기 · 되돌리기(Undo) · 정렬 없음. 목록(`T[]`) · enum 칸은 타입 검사 안 함(그대로 저장 → 임포트 때 오류). 엑셀로 같은 파일을 동시에 열고 고치면 나중에 저장한 쪽이 이김.

#### Editor Colors (2026-12-10, 패키지 `com.banyuhan.editorcolors/Editor`)

- **역할**: Project · Hierarchy 창 꾸미기 + 씬 이동. 기능 ①~⑪은 패키지 `README.md` 표. 게임 코드와 연결 없음(에디터 전용 asmdef `EditorColors.Editor`).
- **동작**: `ProjectDrawer`(`projectWindowItemOnGUI`) = 폴더 아이콘 색 · 가장 가까운 색 폴더의 영역 그라데이션(부모 줄 + 그 아래 모든 줄) · 메모, Alt+클릭 → `FolderPopup`. `HierarchyDrawer`(`hierarchyWindowItemOnGUI`) = 씬 줄 클릭 → `ScenePopup`(최근 3 · Play 시작 체크 · 씬 열기 전 저장 묻기), `---`로 시작하는 이름 = 구분선 띠(Alt+클릭 색) · 그 자식(손자 포함) 줄 = 같은 색 연한 그라데이션 영역(가장 가까운 구분선 우선, `AreaGradient` 공용), 아이콘 클릭 → `IconPopup`, 오른쪽 컴포넌트 미니 아이콘 · 활성 토글(Undo). `PlayStartScene` = `EditorSceneManager.playModeStartScene` 설정 · 씬 열 때 최근 기록. `FavoritesBar` = 0.5초마다 Project 창(`ProjectBrowser`)을 찾아 `rootVisualElement`에 즐겨찾기 버튼 `Toolbar`를 맨 위(툴바 바로 아래, y 21)에 겹쳐 붙임. 버튼 = 한 칸 보기는 선택 · Ping, 두 칸 보기는 internal `ShowFolderContents`(리플렉션)로 폴더 내용 열기, 우클릭 = 해제. 팝업은 모두 `DropWindow` 상속 → 공용 머리줄(제목 + ✕ 닫기). `ScenePopup`은 닫힌 지 0.2초 안이면 다시 열지 않음(열린 채 씬 줄 재클릭 = 닫기). `Features` = 기능 ①~⑪ 켜고 끄기(개인, 기본 켬), `FeaturesPopup`에서 체크. 끈 기능은 그리기 · 클릭 모두 건너뜀, ⑥을 끄면 `playModeStartScene` 해제.
- **연결**: 팀 공유 설정 `EditorColorsSettings`(`ScriptableSingleton`) → `ProjectSettings/EditorColors.asset`. 개인 설정(즐겨찾기 · 최근 씬 · Play 시작 씬 · 기능 선택)은 `PersonalPrefs` = EditorPrefs(프로젝트 경로별). 메뉴 `Assets/Editor Colors/…` · `GameObject/Editor Colors/구분선` · `Tools/Editor Colors/기능 선택…`.
- **주의**: 아이콘은 `GlobalObjectId`로 기억 → 저장 안 한 씬에서는 지정 못 함. 영역 그라데이션은 줄마다 자기 들여쓰기 위치부터 칠함(계단 모양). 아이콘 덮개는 줄 배경색을 흉내 내서 마우스 올림 때 네모가 보일 수 있음. 활성 토글은 시안과 달리 줄 오른쪽 끝(왼쪽은 접기 화살표와 겹침). 즐겨찾기 바는 Project 창 목록 첫 줄을 가린다(IMGUI 창이라 영역을 밀어낼 수 없음, 즐겨찾기가 없으면 숨김). 두 칸 보기 폴더 열기는 Unity 내부 API라 버전이 바뀌면 깨질 수 있다(그때는 한 칸 보기처럼 선택 · Ping). 기존 에셋 `Assets/FolderColor`도 같은 창에 그리므로 같은 폴더에 둘 다 색을 주면 겹친다.

#### SettingsPopupBuilder (2026-12-07)

[Editor/SettingsPopupBuilder.cs](../Scripts/Editor/SettingsPopupBuilder.cs)

- **역할**: 메뉴 `APC/UI/Build Settings Popup` — 열린 씬 `HUD Canvas`에 설정 창(4.9 설정 창)을 가로 `Body` · 세로 `BodyPortrait` 두 벌 하이어라키로, 설정 버튼 `SettingsButton`(시계 패널 옆, 세로 값 `OrientationRect`)을 만들고 씬 저장. 틀(`BuildFrame`) · 헤더(`BuildHeader`)는 설정 창과 게임 종료 확인창(`BuildQuitConfirm`)이 같이 쓴다. 치수 = 시안 px × 배율(가로 2.3 · 세로 2.8), 폰트 TmoneyRoundWind ExtraBold.
- **주의**: 이미 있으면 멈춘다. `APC/UI/Rebuild Settings Popup`은 지우고 다시 만든다 — **손으로 고친 값이 사라짐**.

#### RoomSignBuilder (2026-12-11)

[Editor/RoomSignBuilder.cs](../Scripts/Editor/RoomSignBuilder.cs)

- **역할**: 방 이름 3D 안내판(4.9 RoomSign)을 모듈 바로 아래 `RoomSign`으로 만든다(옛 `RoomSign` · `Walls/RoomLabel`은 지움) — 천장 고정쇠 + 와이어 2줄 + 금색 리벳(구), 판 = 진한 몸통(두께 0.18m) + 왼쪽 방 색 띠 · 크림 앞판(0.04m 튀어나옴) · 아이콘 칸(`Art/Icons/Objects` HrDesk · OfficeComputer · BossComputer · Sofa) · 이름(TMP 3D 4.4) · 영문(2.2) — 판 내용은 `Board/Front`에 묶고 180° 돌린 복사본 `Board/Back`(복사 뒤 자식 위치를 앞면에서 다시 넣음 — TMP 위치가 (0,0)으로 풀리는 일 있음). 루트 yaw = `Controls.Yaw` − 45°(런타임 `RoomSign.Start`가 모듈 회전을 빼고 다시 맞춤). 재질 = 색마다 `Art/Materials/RoomSign/M_RoomSign_{색}.mat`(APC/Flat + `_LAMBERT` — 면마다 밝기가 달라 입체, 시간대 색 받음), 그림자 안 드리움. 방 색: 인사 담당실 #C86D44 · 사무실 #D49B35 · 사장실 #4A3728 · 휴게실 #6F825A. 판 아래끝 = 방 가운데, 벽 윗면(벽 메시 가장 높은 곳) + `Lift` 0.6m, 치수 모두 `임시`.
- **연결**: `OfficeWalls.BuildRoom`이 방을 세울 때 부름. 메뉴 `APC/UI/Build Room Signs` = 네 방 프리팹의 안내판만 다시 만듦(벽 메시 안 건드림, 옛 TMP 글자면 그 자리에서 바꿈).
- **바뀜 (2026-12-11 사용자, 모바일 가독성)**: 안내판 루트 배율 `SignScale` 1.5 `임시` — 판 아래끝(피벗, 벽 윗면 + `Lift`)은 그대로 위로 커짐. 판 폭(월드) 사무실 · 휴게실 4.6m · 사장실 4.6m · 인사 담당실 6.0m.
- **삭제 (M53-6)**: 아래 휴게실 입간판 `BuildRestStand` · `RestStatusStand` 삭제(OfficeWalls 호출도). 옛: **바뀜 (2026-12-11 사용자, 휴게실 입간판)**: `BuildRestStand(walls)` = 합친 문 메시(`Walls/OfficeWall_side_S_door`) 오른쪽(+x 끝 + 0.75m) · 문 바깥(−z, 발이 벽에서 0.25m 띔)에 `RestStatusStand`(몸통 Ink · 머리띠 휴게실 색 · 크림 판 · 상태 아이콘 SpriteRenderer, 판 0.8 × 1.3m 14° `임시`). `OfficeWalls.BuildPrefab`(휴게실, Merge 뒤) · 메뉴 `Build Room Signs`(휴게실)이 부름. 안내판 `StatusAnchor` 만들기는 삭제.

#### FlatMaterialImport (2026-12-05)

[Editor/FlatMaterialImport.cs](../Scripts/Editor/FlatMaterialImport.cs)

- **역할**: `Art/Model/Prop` fbx를 가져올 때 재질을 만들지 않고 `M_Prop` 하나를 입힌다 (AssetPostprocessor). 옛 (최적화 2차 4.1 ~ 2026-12-07): 내장 재질(3ds Max 물리 재질)을 `APC/Flat` + `_LAMBERT`로 바꿈.
- **정점 색 지우기** (2026-12-09, 버전 5): Prop · Prop_old 메시의 정점 색이 (0,0,0,0) · 흰색(255) 두 값뿐이면 지운다(`IsLeftoverColor`) — 3ds Max가 딸려 보낸 값이라 `APC/MatCap` 마스크로 읽히면 메탈 0(평면 색)이 됨. 다른 값이 섞인 진짜 마스크는 남긴다.
- **바뀜 (2026-12-07, M41-5, 버전 3)**: 역할이 "내장 재질을 `M_Prop`으로" 하나로 바뀜 — `OnPreprocessModel`이 Prop fbx 재질 만들기를 끄고(`materialImportMode` None, 메타에도 저장됨), `OnPostprocessModel`이 렌더러 슬롯(서브메시 수만큼)을 전부 `M_Prop`으로 채운다. 그래서 Prop fbx 안에 재질 하위 에셋이 없다(옛 `OnPreprocessMaterialDescription` 셰이더 바꾸기는 지움). `M_Prop`에 가져오기 의존은 걸지 않음(재질을 고칠 때마다 116개 다시 가져오기) — 새 프로젝트에서 기본 재질로 남으면 Prop 폴더 Reimport.
- **바뀜 (2026-12-07, M41-5, 버전 4)**: `Prop_old` fbx(68개)도 같게 — 재질 만들기 끔 + 모든 슬롯 `M_Prop_Old`(폴더 → 재질 표 `Folders`). 그래서 `PropPalette`는 `M_Prop_Old`인지로 옛 모델을 가린다.
- **바뀜 (2026-12-11, 버전 9, 최적화 3차)**: 외곽선 없는 `M_PropFloor` 대상(파일 이름 앞부분 `NoOutlinePrefixes`)에 `tulip` 추가 — 메시는 `floor_tulip`인데 파일이 `tulip.fbx`라 빠져 있던 배경 꽃.
- **바뀜 (2026-12-12, 버전 10)**: 규칙은 그대로, 번호만 올림 — v9가 Prop_2 줄이 있는 것 · 없는 것 두 가지(브랜치 병합)라 Unity가 다시 안 가져와 Prop_2 30개가 기본 Lit · uv3 없이 남은 PC가 있었음. **두 브랜치 규칙을 합치면 번호도 올린다.**
- **주의**: 에디터 빌더(`BuildKit` · `ArtModuleBuilder` · `OfficeWalls`)도 새 재질을 `APC/Flat`으로 만든다.

#### ModelRotationFix (2026-12-07)

[Editor/ModelRotationFix.cs](../Scripts/Editor/ModelRotationFix.cs)

- **역할**: 3ds Max fbx 중 메시가 1개라 축 보정(X −90°)이 **루트**에 붙은 모델을 `ModelImporter.preserveHierarchy = true`로 고친다 → 빈 루트(회전 0) + 자식 메시(270°). 메시 2개 이상 모델(벨트 Line · Curve 등)은 원래 이 구조.
- **동작**: Project 창 우클릭 `APC > 모델 회전 0으로 (선택한 FBX · 폴더)`(폴더는 안의 fbx 모두) · 메뉴 `APC > Art > Fix Model Rotation`(`Art/Model` 전체). 대상 = 루트 회전 ≠ 0 · Preserve Hierarchy 꺼짐. 목록 + 프리팹 · 씬 · 데이터 에셋이 참조하는 것은 `[사용 중]` 표시 → [모두 고치기] / [사용 중 빼고 고치기] / [취소].
- **주의**: 2026-12-07 기준 `Art/Model` 191개 중 146개가 대상(기존 Prop 대부분이 메시 1개) — 기존 모델에 쓰면 렌더러가 자식으로 내려가 루트에 건 오버라이드가 풀리고, 경로로 불러오는 빌더(`SiteBuilder` · `ModuleFloorEditor` · `OfficeWalls` · `ArtModuleBuilder`)는 `[사용 중]`에 안 잡힌다. **새로 받은 모델에만** 쓴다. Bake Axis Conversion은 이 경우 안 맞음(루트 90°로 바뀌고 계속 누움).

#### OfficeWalls (2026-12-02)

[Editor/OfficeWalls.cs](../Scripts/Editor/OfficeWalls.cs)

- **바뀜** (2026-12-02): `FloorY` −0.4 → −0.04(바닥 윗면 −0.02 아래), 늘림 조각 `cap_*` 끝을 바깥 벽 속으로 `CapSink` 0.1m — 끝면이 바깥 벽 안쪽 면과 같은 평면이라 z-fighting.
- **바뀜** (2026-12-08, M42-6 사용자): 방 크기 `RoomSize` 10m(칸 12m에서 사방 1m 안쪽, 처음 11m) — 벽 · 모서리는 반 변 5, `cap_`은 칸 기준 `cellHalf − 0.35 + CapSink`(바깥 벽 안쪽 면 속)까지. 막기 상자는 벽 두께만 — 방 밖 1m 띠 · 붙은 방 사이 2m 틈은 걸어 다님. **방 밖 바닥 띠** `StripFloor`: `FloorArt`에서 방(반 변) 밖 타일 렌더러를 꺼 `ModuleFloor` 합치기에서 빼고, 복사본을 변 · 모서리별 묶음 `floor_{N|S|E|W|NE…}`으로 `Merge`(M_Prop, 그림자 끔) → `OfficeFloor_floor_X`, 처음엔 꺼 둠. 같은 자리에 `Module_Empty`(`BasicFloorModule`) 같은 칸 이름(`_x_z`) 타일(floor_basic8, 회전 그대로) 복사본을 `basic_{변들}`로 합침 → `OfficeFloor_basic_X`(floor_와 반대로 켜짐, 처음엔 켬). 다시 실행해도 같음(꺼진 타일도 복사 원본).
- **역할**: 메뉴 `APC/Setup/Office Walls (벽 비교)` — 사무실 방 프리팹(`Module_BossRoom` OPS · `Module_Office` DEV, `Module_HrRoom` HR은 M51-2에서 삭제)의 `Walls`를 비우고 다시 세운다 (M36-2 D2).

- **동작**: 직선 · 모서리 · 문 fbx를 놓아 경계 상자를 잰 뒤, 바깥 면이 칸 경계(±CellSize/2)에 닿게 모서리 4개(회전 0 = +x+z) → 변마다 직선 조각 하나를 길이만큼 늘임(**바뀜** 2026-12-06 사용자: 1m 조각을 이으면 조각마다 막힌 끝면이 컷아웃 구멍 안에 세로 줄로 보였다 — 바깥 벽 `wall_outside_L`은 끝면이 없음) → 앞(−z) 가운데 `Wall_door`(묶음 `side_S_door` — 이름에 side_S가 있어 그 변과 같이 켜고 꺼지고 뚫림) → 문 위 `RoomLabel`(BuildKit.BillboardLabel). ~~바닥 `RoomFloorLabel`~~ 뺌(2026-12-08 사용자, 세 방 프리팹에서도 지움). 막기 = 변마다 높이 3m `Blocker` 상자 + 모서리 = 합친 곡선 메시 `MeshCollider`(바닥 y −0.4 기준으로 3m까지 늘림). 조각은 변 · 모서리별로 합친 메시(`Art/Model/OfficeWalls`)로 바꾸고 지운다 — 이름 `OfficeWall_{묶음}`, 재질 M_Prop. **바뀜** (2026-12-07): 그날 만든 낮은 세트(`OfficeLow_`)는 M41-3에서 메시 · 코드 모두 삭제 — 방 벽은 `SiteWalls`가 걸린 변만 컷아웃. 열린 씬의 세 방을 회전 270(문 = 동쪽)으로 돌림(씬 저장은 사람이). 변마다 양 끝 늘림 조각 `cap_{변}_{쪽}`(모서리 안쪽 끝 ~ 칸 경계 − 바깥 벽 반두께 0.35)도 만들어 꺼 둔다. 막기 이름 = `Blocker_{묶음}` · `CornerCollider_{묶음}`.
- **그라데이션** (2026-12-07 사용자, M41-8): 벽 재질 = `M_OfficeWall`(`WallMaterial()` — 없으면 M_Prop 복사 + `_WALL_GRADIENT`로 만듦). `Merge`가 합친 메시마다 `AddGradientHeights` — uv1 = ((정점 y − FloorY) × `OuterFaceTop` 7.39 / 벽 높이, 2 + 면 여부) → APC/Flat 합친 벽 형식이라 `SiteWalls` 전역 그라데이션(0 ~ 6.8m)을 바깥 벽과 같은 비율로 씀 `임시`. 면 여부 1 = 옆을 보는 면 중 팔레트 u < 0.1(벽 면 칸 u ≈ 0.05)만, 윗면 · 문틀(u 0.17)은 원래 색. 안 · 밖 양쪽 면. 기존 메시 51개 · 세 프리팹 벽 재질은 같은 함수로 한 번 적용(메뉴 다시 실행 안 함).
- **P4** (2026-12-10 사용자): `Rooms`의 `p4`가 참인 방(2026-12-11부터 세 방 모두 — 사무실 · 인사 담당실도 옛 `Wall_L` 대신)은 `Assets/Prefabs/P4` 벽(`Wall` · `Wall_curve` · `Wall_door`)을 바깥 면 = 반 변 − `P4Inset` 0.35(4.65m, 타일 안쪽)에 세우고, `P4FloorArt`가 `FloorArt` 타일을 `Floor_inside`(방 모서리 칸은 `Floor_inside_curve`, 둥근 쪽 바깥)로 바꾸며, `StripFloor`의 `basic_`은 `Module_Empty` 대신 `Floor_store`. 재질 `M_P4Wall` · `M_P4`(`P4Material` — 원본 복사 + 팔레트 `background_pallet`). 그라데이션 면 = 팔레트 u ≈ `P4FaceU` 0.17(문틀 0.05). 모서리 `Wall_curve`는 옛 모델과 둥근 쪽이 반대라 `cornerYaw` 180°. 방 하나만 다시 구울 땐 `BuildPrefab(경로)`(메뉴는 세 방 모두 + 씬 회전).
- **바뀜** (2026-12-11 (13) 사용자 — 방 바닥 한 층): 옛 구역 바닥(`OfficeFloor_floor_` · `basic_`) · 반쪽 타일 묶음(`OfficeHalfFloor_`) · 방 `FloorArt` 8 × 8을 켜고 끄던 것을 지우고 `BuildRoomFloor`가 벽 옮김 방향 9가지마다 칸 144개를 한 장씩 깐 메시(`P4Room_RoomFloor_{W0E}{S0N}`)를 구워 루트 자식 `RoomFloor`에 둔다. 방 `FloorArt`는 끔(ModuleFloor가 안 합침). 합친 메시 저장은 `SaveMesh`.
- **바뀜** (2026-12-11 (10) 사용자 — 바닥 규칙 4): 늘림 벽 밑 `OfficeHalfFloor_cap_X_Y`(변 줄 Wall_curve 밑 ~ 칸 경계, ShowOfficeWalls가 cap 벽처럼 줄임), 둥근 타일 밑 같은 방향 반쪽 타일. 타일 위치는 `MeshBounds`(메시 상자 × 변환) — `Renderer.bounds`는 막 연 프리팹에서 틀려 사장실 바닥이 떠 있었다. `Merge`는 있던 메시 에셋에 Mesh API로 다시 합침(`CopySerialized`는 GPU 메시가 안 바뀜) + 메뉴 끝 `SaveAssets`.
- **바뀜** (2026-12-11 (9) 사용자 — 벽 밑 바닥 Floor_half): `P4FloorArt`가 벽 밑 줄(방 경계 안 1m) 타일 위에 `Floor_half`(어두운 반 = 바깥) · 모서리 칸 `Floor_half_curve`를 `CurveLift` 띄워 walls 아래에 깔고 위 벽과 같은 이름 꼬리로 합침 → `OfficeHalfFloor_side_X` · `OfficeHalfFloor_corner_XY`(Wall_curve 밑 2칸 + 모서리). 휴게실(`Module_Rest`)도 `Rooms`에 들어감. 아래 (5)의 `OfficeCurveFloor_`(Floor_inside_curve)는 이것으로 바뀜.
- **바뀜** (2026-12-11 (5) 사용자 — `Floor_inside_curve`는 `Wall_curve`를 쓸 때만, 바깥 벽에 붙으면 안 씀): `P4FloorArt`가 `FloorArt`를 모두 `Floor_inside`로 깔고, 방 네 모서리 칸에 `Floor_inside_curve`를 `CurveLift` 0.01m 띄워 `Walls` 아래 `OfficeCurveFloor_corner_XY`(모서리 벽과 같은 꼬리)로 따로 합친다 → `ShowOfficeWalls`가 모서리 벽과 같이 켜고 끄고 같이 옮긴다(옛 '방이 옮겨 가면 둥근 바닥은 제자리' shortcut 해결). 그림자 끔.
- **여러 칸 방** (M52-2, 2026-12-15 사용자): `Rooms`에 `Module_OfficeSuite`(이름 `사장실|사무실|인사 담당실`). 방 반 크기 = 모듈 `Size` × 칸 반 − 1m를 x · z 따로(`BuildRoom` · `BuildRoomFloor`가 `Vector2`), 문은 앞 가운데 하나, 이름 판은 `|`로 나눠 칸마다 `RoomSign_i`. 1칸 P4 방만 `P4Room` 메시를 같이 쓰고 여러 칸은 프리팹 이름(`Module_OfficeSuite_*`). `TurnSceneRooms`는 1칸 방만 돌림.
- **연결**: `SiteWalls.ShowOfficeWalls`가 이름 꼬리(side_X · corner_XY · cap_X_Y)로 켜고 끄고, 머리 `OfficeWall_`인 조각만 뚫음 — 이름 규칙을 바꾸면 둘 다 고칠 것.
- **바닥 구역** (**바뀜** 2026-12-09): `StripFloor`가 방 바닥을 타일 **가운데**(`bounds.center` — 피벗은 모서리라 반 칸 밀렸음) 기준 축마다 5구간(`Zone`: 띠 W · E / S · N, 가장자리 줄 L · R / D · U, 안쪽 0)으로 나눠 안쪽 8 × 8만 `FloorArt`에 두고 나머지 24구역을 `OfficeFloor_floor_{x}{z}` · `OfficeFloor_basic_{x}{z}`로 굽는다(옛 `floor_N` 등 8묶음 대체). 처음엔 띠만 basic. 글자는 대소문자만 다르면 안 됨 — 메시 파일 이름이 Windows에서 겹쳐 서로 덮어써 구역 절반이 빈 메시였다(2026-12-09 처음 구움 → 같은 날 고침, 방 안 빠진 줄 · 바닥 틈). 옛 `Module_*_floor_N` · `basic_N` 등 메시 48개는 아무 데서도 안 쓰지만 아직 지우지 않음.
- **주의**: 이름이 `wall_`로 시작하면 `WallCutout` 스캔이 컷아웃 재질로 바꾼다 — 방 벽에 `wall_`을 쓰지 말 것.

- **주의**: 방별 벽 세트는 `Rooms` 표. 모서리 조각은 축 기준 대칭이라고 가정(안쪽 끝 = 직선 시작).
- **P4 Floors 메뉴** (2026-12-11 (7) 사용자): `BuildP4Floors` — 부지 모듈(배경 · 사무실 방 3곳 빼고) `FloorArt` 타일을 `Floor_store`, `Module_Rest`만 `Floor_inside`로 바꿈(`PlaceTile` + 윗면을 FloorArt 로컬 0에). 이름 · 순서 그대로. `ModuleFloor` 칠하기 데이터는 옛 타일이라 [다시 깔기]하면 되돌아감(코드 `shortcut:`).
- **바뀜** (2026-12-11 (6) 사용자 — 방마다 같은 메시를 따로 구웠음): `p4` 방은 합친 메시 이름을 `P4MeshName`(`P4Room`)으로 같이 써 세 방이 `Art/Model/OfficeWalls/P4Room_*` 69개 한 벌을 공유한다(바꾸기 전 세 방 73묶음이 꼭짓점 · UV까지 같음 확인). `Merge`는 이미 있는 에셋이면 `EditorUtility.CopySerialized`로 내용만 덮어 GUID 유지 — 다시 구워도 다른 방 참조가 안 끊기고 .meta가 안 바뀐다. 옛 방별 `Module_*` 메시 255개(참조 0 확인)는 지움. **주의**: 방 크기 · 모델을 방마다 다르게 하려면 그 방은 `p4`를 끄거나 이름을 따로 줘야 한다(같은 이름이면 마지막 방이 덮음).



#### ObjectIconBaker (2026-11-30)

[Editor/ObjectIconBaker.cs](../Scripts/Editor/ObjectIconBaker.cs)

- **역할**: 메뉴 `APC > Objects > Bake Icons` (M31-4) — `ObjectCatalog` 프리팹마다 `PreviewRenderUtility`로 비스듬히 위(35°, −35°)에서 찍어 `Assets/Art/Icons/Objects/{id}.png`(256, 스프라이트)로 저장하고 목록 `icon`에 넣는다. 수량 글자(TMP)는 빼고 찍는다.

- **주의**: 정적 미리보기가 알파를 남기지 않아 바탕 = 카드 크림색(투명 아님, shortcut). 선반 · 팔레트는 색이 달라도 같은 모양으로 찍힌다(색은 이름으로). 아트 아이콘이 나오면 교체.

#### ApcTestTool (2026-12-02)

[Editor/ApcTestTool.cs](../Scripts/Editor/ApcTestTool.cs)

- **역할**: 메뉴 `APC > APC_Test Tool` — 팔레트 셰이딩 버퍼를 한 번에 만들고 원본과 비교한다.
- **동작**: 대상 = 재질이 전부 `Art/Model/Prop/Color_Pallet.png`를 쓰는 렌더러. 팔레트 PNG에서 칸 안쪽 색 900개를 모으고, 삼각형마다 회전한 면 법선으로 화면 면을 고른다(`Face`: 윗면 · 왼쪽 · 오른쪽, 아랫면은 오른쪽) → 원래 UV 칸마다 면별 칸 3개(`Palette.Tones`: 팔레트 32px 격자에서 원래 칸과 바로 붙은 8칸 중, 세 칸이 서로도 붙고 늘 다르게)로 UV0를 옮긴다(칸 중앙). 꼭짓점을 공유한 삼각형에서 UV가 섞여도 이웃 칸 사이라 중간 색 줄이 안 생긴다. 충돌(꼭짓점을 공유한 면들이 다른 칸을 원함)이 있는 렌더러는 **삼각형마다 꼭짓점을 나눈 사본**(`Flatten` → 버퍼 에셋 안 `{프리팹}_{i}_Flat`)으로 굽고 그 프리팹 `MeshFilter`를 사본으로 바꾼다(2026-12-02 — 저금통이 삼각형 가운데서 색이 바뀌었음). 다시 굽을 때 이미 사본이면 그대로 쓴다. [전체 적용] = 버퍼 + 비교 씬, [게임 프리팹에 적용] = 원본 프리팹 재질 · `PaletteShade`.
- **꼭짓점 합치기** (2026-12-05, 최적화 2차 V1): 삼각형마다 나눈 평면 사본을 구운 뒤 `Weld`가 위치 · 노멀 · 원래 UV · 색 · 회전 4개 팔레트 UV가 모두 같은 꼭짓점을 하나로 합친다(삼각형 순서 그대로, 모습 같음). 지난번에 만든 평면 사본도 다시 나눠 합친다. 팔레트 렌더러 133개 꼭짓점 199,680 → 108,718. 비교 씬 재질은 `APC/Flat`(키워드 없음).
- **주의**: 둥근 모델(`RoundModels` — 나무 3종 · 화분)은 제외, 둥근 오브젝트를 새로 넣으면 목록에 더한다. 버퍼 에셋 대표 객체는 빈 메시(다시 쓰면 대표를 잃음), 같은 이름 하위 에셋을 다시 써서 참조가 유지된다. 비교 씬은 다시 만들 수 있다. 빛 값 `임시`.

#### AndroidBuilds (2026-11-27)

[Editor/AndroidBuilds.cs](../Scripts/Editor/AndroidBuilds.cs)

- **역할**: 메뉴 `APC > Build > Android — Game + Tycoon (APK 2개)` — Game 씬 · TycoonTest 씬을 따로 빌드해 한 기기에 같이 설치할 수 있게. **바뀜** (2026-12-01): 디버그 창 · 성능 패널을 빌드에서 빼던 `StripDebugInBuild` 삭제 — 빌드에도 DEBUG · CHEAT · PERF가 들어간다(DebugMenu `releaseBuild` 켬, 출시 전에 끔).

- **동작**: 메뉴는 바로 끝나고 다음 에디터 틱(`delayCall`)에 빌드. Game = 지금 패키지 ID · 이름 그대로, Tycoon = ID + `.tycoon` · 이름 + ` Tycoon`. 씬은 빌드 설정 목록과 상관없이 하나씩 넘긴다. 끝나면 ID · 이름을 되돌린다. 결과 `Builds/Android/APC_Game.apk` · `APC_Tycoon.apk`(git 제외), 콘솔 `[AndroidBuilds]` 줄. 메뉴 `APC > Build > Android — GameVertical` = GameVertical 씬 하나만 `APC_Vertical.apk`(ID + `.vertical`, 이름 + ` Vertical`) (2026-11-27).

- **Windows 측정 빌드** (2026-12-04): 메뉴 `APC > Build > Windows — RenderingTest (Development)` = RenderingTest 씬 하나만 Windows 64 Development(렌더 카운터가 나오게) → `Builds/Windows/RenderingTest/APC_RenderingTest.exe`. 에디터 탓인지 가르는 용도 — 실행 인수 · F5는 `RenderingProbe` 항목.
- **주의**: 메뉴를 스크립트 컴파일 · 다시 불러오기 도중에 부르면 `delayCall` 예약이 사라져 빌드가 안 돈다(콘솔에 `[AndroidBuilds]` 줄이 안 나옴) → 끝난 뒤 다시 부른다. TycoonTest 씬은 커밋하지 않으므로 먼저 `APC > Test > Build Tycoon 15x15`로 만든다(Game 씬을 복사하므로 Game의 UI가 그대로 들어간다). 활성 대상이 Android가 아니면 처음 한 번 전환 · 재임포트로 오래 걸린다(2026-11-27: Game 515초 · Tycoon 85초, APK 각 약 56MB).

#### PerfCompareBuilds (2026-12-23)

[Editor/PerfCompareBuilds.cs](../Scripts/Editor/PerfCompareBuilds.cs)

- **역할**: 원본(`f887c089`) 대 리팩터링 사본 기기 성능 비교용 Android APK. 메뉴 `APC > Build > Android — 성능 비교 · 릴리즈` · `… · 개발 (GC · 드로우콜 값)`, 명령줄 `-executeMethod APC.EditorTools.PerfCompareBuilds.BatchRelease` · `BatchDevelopment`.
- **동작**: Game 씬 하나. 패키지 ID + `.refactor`(개발 빌드는 + `.dev`), 이름 `APC Refactor`(` Dev`) — 원본 앱 · 서로와 따로 설치되고 세이브도 따로. 서명은 디버그 키(키스토어 암호 없이), App Bundle 끔. 끝나면 ID · 이름 · 서명 설정을 되돌린다. 결과 `Builds/Android/Perf/APC_Refactor_{Release|Dev}.apk`, 콘솔 `[PerfCompareBuilds]`.
- **HUD**: 씬에서 꺼져 있는 `PerformanceHUD`를 같은 파일의 `PerfCompareEnableHud`(`IProcessSceneWithReport`)가 이 빌드의 씬 사본에서만 켠다 (`Building` 플래그, 2026-12-23). `Game.unity` · 다른 빌드는 그대로
- **연결**: 원본 쪽은 `D:\Git\APC_base`(APC_proto의 `f887c089` git worktree)에 같은 파일을 두고 상수 두 줄만 다름(`.base` · `Base`).
- **주의**: 디버그 키 서명이라 스토어 배포 불가. 원본 앱(같은 기본 ID)과 서명이 달라 덮어 설치되지 않는다.



| 메뉴 | 스크립트 | 하는 일 |

|---|---|---|

| `APC > Art > Background Layout` | [BackgroundLayoutWindow](../Scripts/Editor/BackgroundLayoutWindow.cs) | 배경 모듈 배치 격자 창 (2026-11-19). `SiteLayout.background`를 칸 클릭으로 고친다(놓기 · 돌리기 · 지우기, 부지 바깥 칸 수 조절), 씬 미리보기 `[BackgroundPreview]`(DontSave, Play · 창 닫기 때 지움) |

| `APC > Broke Cash > Build DOTween Scene` | [BrokeCashBuilder](../Scripts/Editor/BrokeCashBuilder.cs) | 저금통 깨기 R&D 씬 `BrokeCashScene`을 **비우고 다시 만든다**: 저금통 이미지 import(Sprite · 100 px) · 재질 `M_SpriteMultiply` · `Data/BrokeCashConfig`(없을 때만) → 직교 카메라(크기 3.575) · `Piggy (DOTween)` · HUD(정산할 돈 · 영수증 안내 · `CashFly`) · `BrokeCash Director`(+ Tester · 월드 글자 3개) → 씬 저장 |

| `APC > Setup > Build Site` | [SiteBuilder](../Scripts/Editor/SiteBuilder.cs) | `Site` 오브젝트를 지우고 config대로 다시 만든다: 프리팹 확인 → 빈 모듈 참조 채우기 → Ground(네비메시 제외) · NavMeshSurface · Logistics(Warehouse · ContractService · OrderService · StaffService) → 시작 모듈 인스턴스 + SiteUnlocker → HUD(레벨 · 현금 · 레벨업 배너 + 색종이 · (옛 주문서 큐는 지움) · 계약 PC 팝업(고용 · 배치 · 업그레이드 · 모듈 탭) · 정산 팝업 · 현금 아이콘 층 `CashFly`, 자식은 꺼진 채 저장 + `UiBootstrap`) → 플레이어 위치 + CashCollector → 씬 저장 |

| `APC > Test > Build Tycoon 15x15 (TycoonTest 씬 덮어쓰기)` | [TycoonTestBuilder](../Scripts/Editor/TycoonTestBuilder.cs) | 타이쿤 시험 (2026-11-20). 데이터 복사본 `Assets/Data/Tycoon/*_Tycoon`(GameDatabase · SiteLayout · LogisticsConfig · LevelTable · ControlsConfig — 빌드마다 원본 내용으로 다시 채움, 원본 안 바꿈)에 **15 × 15 배치**(M50-9 2026-12-14, 옛 8 × 8 — 한 변 = `Size`. 1열 하차장 15 · 회전 0, 15열 상차장 15 · 회전 180, 2열 = 사무실 · 인사 담당실 · 사장실 + 스캔 12, 가운데 = 보관 A~D 대각선 섞기 180칸, 하나만 id `StoreD`), 주차 칸 배경, 트럭 간격 2초 · 줄 75, 카메라 최대 거리 225, 장 = 같은 크기 5개(장 수 = 최대 레벨), 넘침 터짐 끔(`overflowBurstDelay` · `shelfBurstRollInterval` 1e9) → `Game.unity`를 `TycoonTest.unity`로 복사 → GameManager 데이터 교체, `StartSequence` · `SiteExpansion` · `TutorialGuide` · `GameSave`(사용자 세이브를 안 건드리게) 제거, 모듈 225개 배치, 대기 줄(부지 아래, 남쪽으로) · 바닥(줄 끝까지) · 플레이어 자리, `TycoonTest` · 성능 패널(`PerformanceHUD`) 추가 → 저장 |
| `APC > Test > 글자 밀어내기 자가 점검` | [LabelSpreadSelfTest](../Scripts/Editor/LabelSpreadSelfTest.cs) | 용량 글자 밀어내기(`Billboard.Separate`) 점검 (M50-4) |

| `APC > 측정 > 상자 부하 (R9)` | [CargoStressMeasure](../Scripts/Editor/CargoStressMeasure.cs) | Play 중에만. `DebugBlockSave` 켜고 프레임 제한 풀고 진열대는 용량 85% · 켜진 보관소는 가득 채움(프레임당 100개) → 10초 쉬고 10초 측정. 프레임 · 스크립트 · GC · Draw Calls 평균/p99와 상자 · Cargo GameObject · MeshRenderer · Transform 수를 콘솔과 `SessionState "APC.CargoStress"`에 (R9, 2026-12-22) |

| `APC > Test > Nav Benchmark (A* vs NavMesh)` | [NavBenchmarkMenu](../Scripts/Editor/NavBenchmarkMenu.cs) | TycoonTest 씬에서 Play를 시작하고 `NavBenchmark`를 붙임 (2026-11-24, 씬 파일 안 고침). Deep Profile이 켜져 있으면 측정 동안 끄고 Play가 끝나면 다시 켬. 약 7분, 콘솔 `[NavBench] 끝` |

| `APC > Module > New Module...` | [ModuleFactory](../Scripts/Editor/ModuleFactory.cs) (`ModuleCreatorWindow`) | 빈 n × m 모듈 틀을 `Assets/Prefabs/Modules/Module_이름.prefab`으로 만든다 |

| `APC > Art > Build Test Module` | [ArtModuleBuilder](../Scripts/Editor/ArtModuleBuilder.cs) | 아트 시험용 빈 모듈 `Assets/Prefabs/Modules/Test/Module_ArtTest.prefab`: 바닥 `floor1_basic.fbx` 10 × 10장(1장 = 1m, 메시 실제 크기를 재서 맞춤) + 공용 재질 `M_Prop`(`Color_Pallet.png`). 바닥 충돌체는 그대로 두고 큐브 렌더러만 끔. 게임 배치(SiteLayout)에는 안 들어감 |

| `APC > Art > Apply Character Models` | [CharacterArt](../Scripts/Editor/CharacterArt.cs) | 캐릭터 모델 적용: 애니 idle · walk · carry · pull 반복 켜기, 모델 아바타 생성, 재질 `M_Char_모델`(`*_P.psd`, 없으면 부위별 `M_Char_모델_body · _head` — 메시 top · bottom = `_body.psd` / 나머지 `_head.psd`. 같은 이름 `.tga`는 색 없는 마스크라 안 씀), 컨트롤러 `Ani/Character.controller`. 씬 Player에 모델 + `CharacterAnimator`(임시 몸통 렌더러는 끔, 스택 높이 1.6) → 씬 저장, 알바 프리팹 다시 만들기(`StaffWorkerPrefab`). **바뀜** (2026-12-02, M36-1): 플레이어 = `player_SBS2`, 기본 알바(`Workers[0]`, `StaffWorker.models[0]`) = `worker_uniformT2`. 옛 `player` · `player_SBS` · `uniformT` 모델 · 텍스처 · 재질 삭제. **StaffWorker를 덮어쓰므로 쓰지 않는다** (코스튬 macaron2 · oceansunfish · takoyaki가 프리팹에만 있음): 모델만 바꿀 땐 `Model` 아래 해당 자식만 갈아 끼운다 |

| `APC > Art > Group Module Children` | [ModuleGrouping](../Scripts/Editor/ModuleGrouping.cs) | 하차 · 상차 · 반품 모듈 프리팹의 `Content` 자식을 기능 묶음(`TruckDock` · `UnloadSpace` · `ReturnShelf` · `RepackOutputArea`) 빈 부모로 모은다 (M14-5, 월드 위치 그대로, 여러 번 실행해도 같음) |

| `APC > Art > Add Module Floor` | [ModuleFloorEditor](../Scripts/Editor/ModuleFloorEditor.cs) | 모든 모듈 프리팹에 `ModuleFloor`를 붙인다. 바닥은 모듈 프리팹 루트 인스펙터에서 칠한다 (TechStack 참고) |
| `APC > Art > Build Fur Shells (고른 모델)` | [FurShellBuilder](../Scripts/Editor/FurShellBuilder.cs) | 고른 fbx의 정점 색 G 면으로 털 층 메시 `{이름}_Fur.asset`을 만든다(덮어씀) |

| `APC > Art > Log Prop Sizes` | [ArtModuleBuilder](../Scripts/Editor/ArtModuleBuilder.cs) | `Art/Model/Prop` fbx마다 실제 크기(m)와 import `globalScale`을 콘솔에 찍는다 (스케일 통일 기준) |

| `APC > Module > Rebuild Standard Modules` | [StandardModules](../Scripts/Editor/StandardModules.cs) | 기본 모듈 12종(빈 공간 `Module_Empty` · 쓰레기장 `Module_Trash` 포함)을 코드 기준으로 **덮어써서** 다시 만든다 (사무실도 덮어씀) |



#### StandardModules

- **역할**: 기본 모듈 프리팹의 내용을 코드로 정의한다. `DefaultAssignments`(SiteLayout id → 기본 모듈 · 회전)와 `Builders`(모듈 이름 → 만드는 함수) 두 표가 핵심이다. 시설 프리팹(`Shelf`, `InboundTruck`, `OutboundTruck`, `CashBundle`, `ConstructionFence`)도 여기서 만든다.

- **하차 · 상차장(`BuildLot`)**: 가장자리용. 주차장은 칸 바깥 −x, 트럭 뒷면이 가장자리(슬라이드 도어 자리)에 닿게 주차. `parkSide`로 주차 칸을 가장자리를 따라 ±2.5m 비킨다 (`_M` 판). 하차장은 안쪽에 팔레트(`SharedStorage` + 둘레 `StorageZone`, 2 × 2 한 층 4개씩 위로 — 필드 기본값), 상차장은 상차 존 옆에 현금 존.

- **M6 추가**: `WorkSlots(zone, offsets)`로 작업 지점을 존마다 둔다 (하차 · 상차 존 2 · 팔레트 4 · 선반 4). 선반 프리팹에 `BoxCollider`(1.6×1.8×1.6) + `NavMeshObstacle`(carve) + `NavMeshModifier`(ignoreFromBuild). 사무실 모듈에 `StaffSpawnPoint`. `StaffWorkerPrefab(overwrite)` = 캡슐 + `StackAnchor`(1.35) + `CarryStack`(2026-11-26 `NavMeshAgent` 뺌 — 이동은 A*) + `Interactor` + `StaffWorker`, 충돌체 없음.

- **반품 구역(`BuildReturns`, `Module_Returns`, M13-12)**: 오른쪽 위 반품 팔레트(`Return_Storage_Rack` 모델, `SharedStorage` Returns 3 × 2 × 2단 = 12) + `ReturnBinZone` 슬롯 2, 가운데 길쭉한 재포장 테이블(`RepackTableArea`: 왼쪽 입력 RepackInput 6 + `RepackInputZone` 슬롯 1 · 가운데 `RepackTable` 슬롯 1 · 오른쪽 쓰레기 출력 Trash 6 + `TrashOutputZone` 슬롯 1), 테이블 맞은편 재포장 상자 팔레트(Repacked 3 × 2 + `RepackOutputZone` 슬롯 2). 프리팹은 MCP로 고쳤다 — `BuildReturns`로 다시 만들면 반품 팔레트 모델이 빠진다. 보관 더미는 `Storage(...)` 헬퍼로 각자 오브젝트에 붙인다.

- **M14-3 모델 주의**: `Shelf` · `PalletRack` · `InboundTruck` · `OutboundTruck` 프리팹과 `Module_Returns` · `Module_Trash` · 하차/상차장 4종 · 사무실 `Decor`의 Prop 모델(`Model` · `Decor` 자식, 재질 `M_Prop`)은 MCP로 프리팹에 직접 넣었다 — 빌더 코드에는 없어서 `overwrite` / `Rebuild`하면 임시 도형으로 돌아간다.

- **사무실 주의**: `Module_Office.prefab`은 사용자가 손으로 위치를 고쳤다 (2026-11-12). `EnsureAll(true)` · Apply 메뉴는 이를 덮어쓰므로, 다른 모듈만 고칠 땐 `Rebuild("Module_…")`로 그 모듈만.

- **6 × 4 트럭 방향** (`DefaultAssignments`): `In1` (4,2) 회전 0 `_M`, `In2` (3,1) 270, `Out1` (2,4) 180 `_M`, `Out2` (3,5) · `Out3` (3,6) 90. (4,1) · (2,5) 바깥 칸에 트럭 두 대가 들어오므로 주차 칸을 서로 먼 쪽으로 비켰다 (모서리가 조금 겹침).

- **동작**: `EnsureAll(overwrite)`, `Rebuild(asset)`(모듈 하나만 다시), `ShelfPrefab(overwrite)` · `PalletRackPrefab(overwrite)`(D 가구 구역, 2 × 2 한 단) · `OutboundTruckPrefab(overwrite)`. 보관 구역 `BuildShelfArea(root, 회사 id, rack)` → `BuildShelfGroup(content, item, rack)` = `ShelfArea`(ShelfSlot · Shelf · 가운데 존 · 수량) + 네 모서리 `Shelf.prefab`(rack이면 그것) 중첩 프리팹 (M20-2). `ShelfPrefab` · `PalletRackPrefab`은 이제 모델(`ShelfModel`)만 만든다. 같은 경로에 덮어쓰므로 GUID와 참조는 유지된다.

- **주의**: 평소에는 **없는 프리팹만** 만든다. 프리팹을 손으로 고쳤다면 Rebuild를 누르지 않는다 (덮어씀). 좌표는 모듈 중심 기준(1칸 = −5 ~ +5)이고, 주차장의 바깥쪽은 −x다. 코드를 바꿨는데 프리팹이 이미 있으면 해당 프리팹만 `Rebuild`/`overwrite: true`로 다시 만든다.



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



### 4.12 Lab — 라이트 베이킹 실험 (2026-12-01, 브랜치 `light-baking-lab`)

원리 · 실험 결과 · 적용 방법은 [LightBaking.md](LightBaking.md). 게임 코드는 이 폴더를 참조하지 않는다.

#### PrefabLightmap

[Lab/LightBaking/Scripts/PrefabLightmap.cs](../Lab/LightBaking/Scripts/PrefabLightmap.cs)

- **역할**: 프리팹에 구워 둔 라이트맵을 실행 중 생성된 인스턴스에 붙인다 (씬 굽기는 미리 놓인 정적 물체만 굽기 때문).
- **동작**: `OnEnable` → 저장된 텍스처를 `LightmapSettings.lightmaps`에 없으면 붙이고(텍스처 → 전역 번호 사전, 씬이 바뀌면 번호를 다시 확인), 렌더러마다 `lightmapIndex` · `lightmapScaleOffset`. `sunBaked`면 렌더링 레이어 비트 0을 빼고 비트 6(`BakedLayerBit`)을 켜 실시간 해에서 뺀다. `Remove()` = 비교용으로 떼기.
- **주의**: 해까지 구운 것은 `bakedYaw`와 다른 회전으로 놓이면 경고(그림자 방향 틀어짐). 텍스처는 한 번 올리면 해제 안 함. 빌드에서 보이려면 Graphics `Lightmap Stripping` = Custom.

#### PrefabLightmapBaker (Editor)

[Lab/LightBaking/Editor/PrefabLightmapBaker.cs](../Lab/LightBaking/Editor/PrefabLightmapBaker.cs) · 메뉴 `APC/Lab/Light Baking/Bake Selected Prefab (…)`

- **역할**: 프리팹 하나를 빈 씬(바닥판 · 해)에서 따로 구워 사본 `Lab/LightBaking/Prefabs/이름_LM.prefab`에 `PrefabLightmap`으로 저장. 원본 프리팹 · fbx는 안 건드림.
- **동작**: `FloorArt` 타일은 머티리얼별로 한 메시로 합치고 평면 UV2, UV2 없는 메시는 실험용 사본 메시(자동 펼침). AO 모드 = 해 Mixed + `IndirectOnly`(간접광 · AO만), 해까지 = 해 Baked + `placementYaw`만큼 해를 거꾸로 돌려 굽기. `Bake(path, sunBaked, resolution, placementYaw)`.

#### LightLabTools (Editor)

[Lab/LightBaking/Editor/LightLabTools.cs](../Lab/LightBaking/Editor/LightLabTools.cs) · 메뉴 `APC/Lab/Light Baking/1~4`

- **역할**: Play 중 부지를 정적 실험 씬으로 옮겨 기본 굽기를 프리셋별로 돌리고 화면 · 라이트맵 · 섀도마스크를 PNG로.
- **동작**: 1 스냅샷(보이는 MeshRenderer, 런타임 메시 · 재질은 `Snap/`에 에셋) → 2 실험 씬(UV2 사본, 납작한 바닥은 평면 UV2, Game 카메라 · 해) → 3 굽기 A~D(`BakeAsync`, 끝나면 `LightLabShots/`) → 4 찍기.
- **주의**: `Snap/` · `Scenes/` · `LS_*` · `LightLabShots/`는 `.gitignore` (약 160MB, 메뉴로 다시 만듦).



---



## 5. 자주 하는 작업



### 5.1 새 운반 존 만들기



예: `ShelfZone` · `StorageZone`(받기 + 주기), `TruckLoadZone`(받기만), `TruckPickupZone`(주기만)이 따라 하기 좋은 예다.



1. `CargoZone`을 상속한다.

2. 받는 존이면 `CanReceive` + `Receive`, 주는 존이면 `TryGive`를 구현한다.

3. **`CargoOrigin` 규칙을 지킨다**: 받을 때 Origin을 확인하고, 내보낼 때 Origin을 바꾼다 ([3.2](#32-화물이-흘러가는-길)).

4. 프리팹에 놓을 때는 `BuildKit.Zone<T>`를 쓰거나, 직접 놓고 `size`와 바닥 `Renderer`를 연결한다. 다른 존과 겹치지 않게 한다.



```csharp

public sealed class ExampleDropZone : CargoZone

{

    [SerializeField] SharedStorage target;

    protected override bool CanReceive(Cargo cargo, Interactor who) => cargo.Origin == CargoOrigin.Shelf;

    protected override void Receive(Cargo cargo, Interactor who) => cargo.Release();

}

```



### 5.2 새 게이지 존 만들기



예: "배치 현황판" (M6-6)



1. `GaugeZone`을 상속하고 `OnCompleted`를 구현한다.

2. 게이지 시간은 `Start`에서 config 값으로 `Duration = ...`.

3. 나갔다 들어오면 다시 해야 하는 존이면 `OnExit`에서 `ResetGauge()`.

4. 바닥 원형 게이지가 필요하면 `BuildKit.GaugeRing`.



`ContractPC`가 그대로 따라 하기 좋은 예다.



### 5.3 새 모듈 추가



TechStack 5.7 "새 모듈 추가 절차"를 따른다. 요약:

New Module 생성 → 프리팹의 `Content`에 내용 → `SiteLayout`에 배치 추가 → Build Site.



모듈 안의 스크립트는 **씬 오브젝트를 직접 참조하지 않는다** — 씬 서비스는 `Instance`로 찾고, 모듈 안 것은 자체 등록 목록을 쓴다 ([2.1](#21-씬에-하나뿐인-서비스--instance), [2.2](#22-스스로-등록하는-목록--all)).



### 5.4 새 설정값 추가



- **기존 테이블에 추가**: 해당 config에 `[SerializeField, Tooltip("...")]` 필드 + 읽기 전용 프로퍼티. 기존 에셋에는 기본값이 들어간다.

- **새 테이블 추가**: ScriptableObject 작성 → `GameDatabase`에 필드 · 프로퍼티 · `Validate` 항목 추가 → 에셋을 `Assets/Data`에 만들어 `GameDatabase`에 연결 (`Run M0 Setup` · `ProjectBootstrap`은 2026-12-07 삭제).



### 5.5 테스트



- Play 후 F1 → 디버그 메뉴로 현금 · 레벨 · 배속 · 주문 추가 · 모듈 해금.

- 한 사이클: 사무실 계약 PC에서 회사 A 계약 → 하차장(4 · 2) 하차 존 → 팔레트 둘레(내려놓고 바로 집기) → 선반(5) 둘레 → (출고 트럭 도착 후) 선반 둘레에서 집기 → 상차장(8 · 6) 상차 존 → 현금 존 지나가기.



---



## 항목 양식



새 스크립트를 추가하면 해당 폴더 절에 아래 형식으로 적는다. 해당 없는 줄은 뺀다.



```markdown

#### 클래스이름

[폴더/파일.cs](../Scripts/폴더/파일.cs)

- **역할**: 한 문장. 무엇을 책임지는가.

- **동작**: 주요 메서드 · 흐름. 다른 사람이 코드를 열기 전에 알아야 할 것.

- **연결**: 무엇을 참조하고, 누가 이것을 쓰는가.

- **주의**: 실수하기 쉬운 점, 지켜야 할 규칙, 아직 임시인 부분(M? 예정).

```



새 폴더(네임스페이스)를 만들면 [1. 한눈에 보기](#1-한눈에-보기) 표에도 추가하고, 흐름이 바뀌면 [3. 주요 흐름](#3-주요-흐름)도 고친다.


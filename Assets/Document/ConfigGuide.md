# 설정 값 바꾸기 안내

> 유니티 에디터를 처음 쓰는 기획자용. 코드를 고치지 않고 **게임 수치 · 연출 시간**을 바꾸는 방법과, 무엇을 바꾸려면 어느 파일인지 정리한다.
> 기준: 2027-01-01 (게임 씬 = `NewGame` 하나). 값의 뜻 · 단위는 CSV 설명 칸과 인스펙터 툴팁이 기준이다. 지금 값 전체는 [ParameterList.md](ParameterList.md).

---

## 1. 기본 사용법

### 1.1 값이 들어 있는 곳

| 곳 | 무엇 | 고치는 법 |
|---|---|---|
| **밸런스 CSV** `Assets/Data/Balance/*.csv` | 상자 단가 · 꾸미기 값 · 강화 · 알바 비용 — 기획이 자주 바꾸는 값 | 엑셀로 열어 고치고 **CSV UTF-8(쉼표로 분리)**로 저장 |
| **설정 파일** `Assets/Data/**/*.asset` | 물류 · 알바 행동 · 카메라 · 연출 · 건물 효과 | 유니티 Inspector에서 고침 |
| **표 CSV** `Assets/Data/Tables/*.csv` | 건물 · 땅 · 가득 찬 배치 · 알바 알림 · 튜토리얼 | 엑셀로 고치고 같은 형식으로 저장 |

- 밸런스 CSV와 설정 파일은 **양쪽이 이어져 있다**(표 CSV는 한쪽 — CSV만 고친다). CSV를 저장하면 설정 파일이 따라 바뀌고, 설정 파일을 `Ctrl + S`하면 CSV가 따라 바뀐다. 어느 쪽을 고쳐도 된다.
- CSV에 잘못된 값(빈칸 · 글자)을 넣으면 콘솔에 빨간 `[밸런스] … 오류` 줄이 뜨고 설정 파일은 그대로 남는다. 메뉴 `APC/Data/밸런스 CSV 자가 점검`으로 한 번에 검사한다.

### 1.2 CSV 읽는 법

- 1행 = 칸 이름, 2행 = 타입(`int` 정수 · `float` 소수 · `string` 글자), 3행 = 한글 설명(`#`로 시작). 값은 4행부터.
- **A열 = ID**. 이름을 바꾸거나 지우면 게임이 그 값을 못 찾는다. 값 칸만 고친다.
- 맨 끝 `#설명` · `#이름` 칸은 메모라 게임이 읽지 않는다.

### 1.3 설정 파일 바꾸는 순서

1. **Project** 창에서 `Assets` → `Data` 폴더를 연다.
2. 바꿀 파일(예: `Full` 안의 `LogisticsConfig_Full`)을 **한 번 클릭**한다. 어느 파일인지는 2장 · 3장에서 찾는다 — 이름이 비슷한 안 쓰는 파일이 있다(6장).
3. **Inspector** 창에서 숫자 칸을 고치고 `Enter`.
4. `Ctrl + S`로 저장 → ▶(Play)로 확인.

> 창이 안 보이면 `Window → General → Project` / `Inspector`.

| 인스펙터에 보이는 것 | 뜻 |
|---|---|
| 굵은 제목 (예: **넘침**) | 항목 묶음 |
| 항목 이름 위에 마우스 | 툴팁 — 단위 · 뜻 |
| 슬라이더 0 ~ 1 | 확률 · 비율 (0.1 = 10%) |
| ▶ 접힌 목록 | `Element 0` = 첫 번째 (= 1단계) |
| 칸에 파일 이름 (예: `Item_A`) | 다른 파일 연결 — **바꾸지 않는다** |

### 1.4 꼭 알아 둘 것

- **Play 중에 바꾼 설정 파일 값은 Play를 멈춰도 남는다.** 실험 값이 마음에 안 들면 직접 되돌린다.
- 시작 돈처럼 "처음 한 번" 쓰는 값은 다시 Play해야 보인다. 지금 게임은 저장하지 않아(GDD 15.1) Play할 때마다 처음부터 시작한다.
- ID · 파일 연결 칸은 바꾸지 않는다.
- 기획 결정이 된 값이면 **GDD도 같이 고친다** (`임시` → `확정`).
- 바꾼 값은 Git에 `.csv` · `.asset` 변경으로 나온다. 커밋 메시지에 "무엇을 왜" 한 줄.

---

## 2. 바꾸고 싶은 것 → 어디

| 바꾸고 싶은 것 | 곳 | 항목 |
|---|---|---|
| 시작 돈 (바닥에 놓인 돈) · 잠긴 구역 값 · 판매 비율 · 알바 한도 | `Castle/CenterConfig` | 시작 · 판매 · 알바 묶음 |
| **건물** 크기 · 범위 · 알바 자리 수 · 값 · 열리는 레벨 · 최대 개수 | `Tables/CenterBuilding.csv` | 한 줄 = 건물 하나 |
| 땅 크기 · 넓히는 값 | `Tables/CenterLevel.csv` | `cells` · `price`. 땅 크기를 고친 뒤에는 `NewGame`을 열고 `APC/Setup/Bake Center Site` → 씬 저장 |
| 가득 찬 배치 ([최종 형태]) | `Tables/CenterLayout.csv` | 한 줄 = 하나. x · y = 가운데(m, 땅 왼쪽 위가 0, 0). 고친 뒤 EditMode `CenterLayoutTests`로 겹침 확인 |
| 상자 단가 | `Balance/Price.csv` | `BoxA ~ BoxD`의 `price` (A 빨강 · B 초록 · C 파랑 · D 노랑) |
| 색이 열리는 때 | `Tables/CenterBuilding.csv` | 그 색 선반 · 상차 게이트 줄의 `level` · `afterArea` |
| 꾸미기 값 | `Balance/Price.csv` | `Decor*`의 `price` · `priceRate` |
| 사장 힘 · 속도 강화 | `Balance/Upgrade.csv` | `carry1 ~ 4` · `speed1 ~ 4` (값 · 비용) |
| 트럭 단계 강화 비용 | `Balance/Upgrade.csv` | `truckStage1 ~ 4` (N단계는 센터 레벨 N에 열림) |
| 상차 트럭 싣는 수 (색 · 단계별) | `Balance/Upgrade.csv` | `truckLoadA1 ~ D4` |
| 선반 단계 비용 | `Balance/Upgrade.csv` | `shelfStage2 ~ 4` |
| 알바 능력치 범위 · 이동 속도 · 고용금 · 일급 | `Balance/Economy.csv` | `staff*` · `hireCostPerStat` · `wagePerStat` |
| 황금 트럭 확률 · 금덩이 값 | `Balance/Economy.csv` | `goldenTruckChance`(지금 0 = 안 나옴) · `goldenValueMultiplier` |
| 하차 트럭 상자 수 (단계별) | `Full/LogisticsConfig_Full` | Normal Truck Capacity (30 · 32 · 36 · 40) |
| 하차 트럭 다시 오는 시간 (단계별) | `Full/LogisticsConfig_Full` | Inbound Return Seconds (50 · 40 · 30 · 20) |
| 하차 트럭 떠나기까지 | `Full/LogisticsConfig_Full` | Inbound Idle Seconds (60) |
| 상차 속도 (상자 1개, 단계별) | `Full/LogisticsConfig_Full` | Outbound Load Seconds (1 · 0.7 · 0.5 · 0.35) |
| 상차 트럭 돌아오는 시간 · 하차 상자 색 비율 | `Companies/Company_A ~ D` | Outbound Return Seconds · Weight |
| 하차 팔레트 · 선반 용량 | `Full/LogisticsConfig_Full` | Shared Storage Capacity (60) · Shelf Stage Capacities (30 · 45 · 65 · 90) |
| 분류기 투입구 · 색 자리 용량 | `Full/LogisticsConfig_Full` | Scan Pallet Capacity (120) · Sort Pallet Capacity (60) |
| **선반이 너무 자주 / 드물게 터짐** | `Full/LogisticsConfig_Full` | Overflow Burst Delay (20초) · Shelf Overfill Ratio (1 = 정량까지만) · Shelf Burst Roll Interval (10초) |
| 수리 비용 · 시간 | `Full/LogisticsConfig_Full` | Repair Cost (300) · Repair Seconds (60) |
| 작업대 · 크레인 · 카페 · 놀이터 효과 · 지쳤을 때 속도 | `Castle/CenterConfig` | 스트레스 · 수리소 묶음 |
| 교육 시간 · 값, 랩핑 개수 · 시간 | `Castle/CenterConfig` | 교육 · 랩핑 묶음 |
| 분류기 속도 · 강화 값 | `Castle/FullMapConfig_Castle` | Sorter Steps (배율) · Sorter Part Prices |
| 기차 칸 수 · 속도 · 정차 시간 | `Castle/FullMapConfig_Castle` | Train Cars · Train Speed · Station Wait |
| 하루 길이 | `EconomyConfig` | Day Length Seconds (540) |
| 알바 스트레스가 쌓이는 양 · 후보 수 · 코스튬 확률 | `StaffRules` | 스트레스 · 고용 · 외형 묶음 |
| 카메라 각도 · 평소 줌 | `ControlsConfig` | Pitch · Yaw · Default Distance |
| 줌 최소 · 최대 · 조이스틱 | `Full/ControlsConfig_Full` | Min / Max Distance · Joystick Radius (이 파일의 각도 · 평소 줌 칸은 안 읽음) |
| 배치 화면 각도 · 처음 보이는 넓이 | `PlacementCameraConfig` | Pitch · Yaw · Start Modules · Move Duration (나머지 칸은 안 읽음) |
| 튜토리얼 줌인 | `Full/ControlsConfig_Full` → 튜토리얼 강조 | Spotlight Fly Duration · Hold Time · Zoom · Delay · Skip Distance |
| 튜토리얼 단계 · 순서 · 글 / 안내가 열리는 조건 | `Tables/TutorialStep.csv` / `Tables/TutorialGuide.csv` | 지금은 비어 있다 — 줄 순서 = 단계 순서 |
| 알바 알림 글 | `Tables/AlbaMessage.csv` | `text` ({0} 같은 표시는 그대로 둔다) |
| 시작 화면 · 다운로드 확인창 켜고 끄기 · 첫날 시작 시각 · 잔디 끝 바깥 색 | `Castle/CenterConfig` | 시작 화면 · 시작 · 화면 묶음 |
| **겉모습 크기** — 건물 · 선반 · 게이트 · 대포 · 사장 · 알바 · 트럭 · 기차 | `Castle/CenterSizeConfig` | 한국어 이름의 배율 슬라이더(1 = 원래 크기). Play 중에 움직이면 바로 보이고 값이 남는다. 부딪히는 크기 · 일하는 자리 · 차지하는 땅은 안 바뀐다 (땅은 `CenterBuilding.csv`) |

## 3. 파일 목록

| 파일 | 내용 |
|---|---|
| `Balance/Economy.csv` | 지폐 다발 · 황금 트럭 · 오프라인 · 사장 기본값 · 알바 능력치 · 비용 (↔ `EconomyConfig` · `StaffRules` · `PlayerConfig` · `Full/GoldenTruckConfig_Full`) |
| `Balance/Price.csv` | 상자 단가 · 꾸미기 값 (↔ `Companies` · `Castle/ObjectCatalog_Castle`) |
| `Balance/Upgrade.csv` | 사장 · 트럭 · 선반 강화 (↔ `PlayerConfig` · `Companies` · `EconomyConfig`) |
| `Tables/Center*.csv` | 건물 · 땅 · 가득 찬 배치 (→ `Castle/CenterBuildingTable` · `CenterLevelTable` · `CenterLayoutTable`, 이 셋은 직접 고치지 않는다) |
| `Castle/CenterConfig` · `Castle/CenterSizeConfig` | 시작 · 판매 · 스트레스 · 수리소 · 교육 · 랩핑 / 겉모습 크기 |
| `Castle/FullMapConfig_Castle` | 분류기 속도 · 값, 기찻길 · 기차 |
| `Castle/ObjectCatalog_Castle` · `Castle/SiteLayout_Castle` | 오브젝트 프리팹 · 그림 · 크기 · 설명 / 땅 칸 (손대지 않음) |
| `Full/LogisticsConfig_Full` | 트럭 · 팔레트 · 선반 · 넘침 · 수리 · 분류기 자리 용량 |
| `Companies/Company_A ~ D` | 색별 하차 비율 · 단가 · 상차 트럭 싣는 수 · 돌아오는 시간 (A 빨강 · B 초록 · C 파랑 · D 노랑) |
| `StaffRules` | 알바 능력치 효과 · 작업 · 스트레스 · 고용 · 직무 색 |
| `EconomyConfig` · `PlayerConfig` | 하루 길이 · 돈 다발 · 선반 단계 비용 / 플레이어 이동 · 운반 · 강화 |
| `ControlsConfig` · `Full/ControlsConfig_Full` · `PlacementCameraConfig` | 게임 카메라 각도 · 평소 줌 / 줌 범위 · 조이스틱 · 튜토리얼 강조 / 배치 화면 카메라 |
| 연출 (`CarryConfig` · `CashFlyConfig` · `Full/GoldenTruckConfig_Full` · `WallFadeConfig`) | 느낌만, 규칙에 영향 없음. `CashFlyConfig`는 사용자가 맞춘 값 |
| `OrderRules` | 아무도 안 읽는다 (옛 주문 수량 — 상차 트럭은 싣는 수만큼 받는다) |
| `BoneSkinSet` | 미리 구운 알바 애니. 손으로 고치지 않는다 — 메뉴 `APC > Art > Bake Worker Animations`가 만든다 |
| `Castle/GameDatabase_Castle` | 게임이 쓰는 위 파일들을 묶는 목차. 바꾸지 않는다 |

> `Assets/Data` 안에는 지금 게임이 안 쓰는 옛 파일도 있다 — [6장](#6-지금-게임이-안-쓰는-설정-파일).

## 4. 씬 물체에 있는 값

설정 파일이 아니라 `NewGame` 씬 물체에 붙은 값. Hierarchy에서 골라 Inspector에서 바꾸고 **씬을 저장**해야 남는다 (Play 중 바꾼 값은 멈추면 되돌아감).

| 물체 · 컴포넌트 | 항목 |
|---|---|
| `FullMap` → `CannonShow` | 대포로 날아오는 연출 (높이 · 속도 · 간격 · 낙하산 확률 · 말). Big Events = 큰 주문 · 대방출, Player Ride = 플레이어 탑승 — 둘 다 꺼 둔다 |
| `Player` → `WallCutout` | Radius (플레이어 주변 벽 구멍) · Base Height (남기는 밑동 0.4m) |
| `GameManager` → `GameSave` | Write Save · Load On Start — 저장 · 불러오기. 지금은 둘 다 꺼짐 (GDD 15.1) |

## 5. 바꾼 값 확인하는 법

- **디버그 메뉴**: Play 중 `F1` 또는 왼쪽 아래 톱니. CHEAT = 돈 · 센터 레벨 · 잠긴 구역 열기 · [최종 형태] · `구간 건너뛰기`(원하는 때의 값을 바로 봄, 놓는 자리 · 주는 돈은 `CenterSkip.cs`의 표) · 알바 생성. DEBUG = 배속 · 일시정지 · 하루 넘기기 · 튜토리얼 다음 단계 · 카메라.
- 트럭 간격 · 하루 길이처럼 오래 걸리는 값은 배속으로 빨리 본다.
- 되돌리기: 저장 전이면 `Ctrl + Z`, 저장 뒤면 Git에서 그 파일 변경을 되돌린다 (GitHub Desktop: 파일 우클릭 → Discard changes).

## 6. 지금 게임이 안 쓰는 설정 파일

2027-01-01에 옛 게임 코드를 지우며 확인했다(RefactorCheckList R16). **고쳐도 게임이 바뀌지 않는다.** 스크립트가 깨지지 않아 남겨 두었고, 지울지는 정해지지 않았다.

| 파일 (`Assets/Data/` 아래) | 지금 쓰는 것 |
|---|---|
| `LogisticsConfig` · `GoldenTruckConfig` | `Full/LogisticsConfig_Full` · `Full/GoldenTruckConfig_Full` |
| `GameDatabase` · `GameDatabase_Capsule` · `Full/GameDatabase_Full` · `Tycoon/GameDatabase_Tycoon` · `Vertical/GameDatabase_Vertical` | `Castle/GameDatabase_Castle` |
| `ObjectCatalog` · `Full/ObjectCatalog_Full` | `Castle/ObjectCatalog_Castle` |
| `SiteLayout` · `SiteLayout_Capsule` · `Full/SiteLayout_Full` · `Tycoon/SiteLayout_Tycoon` · `Vertical/SiteLayout_Vertical` | `Castle/SiteLayout_Castle` |
| `Full/FullMapConfig` | `Castle/FullMapConfig_Castle` |
| `Tycoon/ControlsConfig_Tycoon` · `Vertical/ControlsConfig_Vertical` · `Tycoon/LogisticsConfig_Tycoon` | `ControlsConfig` + `Full/ControlsConfig_Full` · `Full/LogisticsConfig_Full` |
| `Castle/Company_E` · `Company_F` · `Item_E` · `Item_F` | 없음 (뺀 온장 · 냉장 상자) |
| `NavGridConfig` | 없음 — 게임에 연결돼 있지 않아 코드의 기본값으로 길을 찾는다. 값을 바꾸려면 먼저 `GameDatabase_Castle`의 Nav Grid 칸에 넣는다 |

- `LogisticsConfig` · `ObjectCatalog`는 테스트(`CargoMaterialTests` · `RulesTests`)가 읽는다 — 지우려면 테스트도 같이 고친다.
- 쓰는 파일 안에도 아무도 안 읽는 칸이 있다: `PlacementCameraConfig`의 Distance · Min / Max Distance · Zoom Speed · Pan Speed · Field Of View, `Company_*`의 Inbound Truck Capacity 3칸 · Shelf Area Id, `LogisticsConfig_Full`의 Outbound Respawn Delay · Scan Reveal Interval, `EconomyConfig`의 Offline Income Per Stat, `PlayerConfig`의 Run Threshold, `ObjectCatalog_Castle`의 Capacity, `OrderRules` 전부.

## 7. 이 문서에 없는 것

- 오브젝트 크기 · 모델 교체 · 바닥 → 프로그래머와 같이 ([Wiki.md](Wiki.md)).
- 새 항목이 필요하면 프로그래머에게 요청한다. 새 항목에는 툴팁을 꼭 단다 ([TechStack.md](TechStack.md) 규칙).

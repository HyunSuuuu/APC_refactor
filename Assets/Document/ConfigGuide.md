# 설정 값 바꾸기 안내

> 유니티 에디터를 처음 쓰는 기획자용. 코드를 고치지 않고 **게임 수치 · 연출 시간**을 바꾸는 방법과, 무엇을 바꾸려면 어느 파일인지 정리한다.
> 기준: 2026-12-24 (리팩터 구조). 값의 뜻 · 단위는 CSV 설명 칸과 인스펙터 툴팁이 기준이다. 지금 값 전체는 [ParameterList.md](ParameterList.md).

---

## 1. 기본 사용법

### 1.1 값이 들어 있는 곳

| 곳 | 무엇 | 고치는 법 |
|---|---|---|
| **밸런스 CSV** `Assets/Data/Balance/*.csv` | 돈 · 레벨 · 가격 · 강화 — 기획이 가장 자주 바꾸는 값 | 엑셀로 열어 고치고 **CSV UTF-8(쉼표로 분리)**로 저장 |
| **설정 파일** `Assets/Data/*.asset` | 물류 · 알바 행동 · 카메라 · 연출 | 유니티 Inspector에서 고침 |
| **표 CSV** `Assets/Data/Tables/*.csv` | 튜토리얼 단계 · 열림 안내 · 알바 말 | 엑셀로 고치고 같은 형식으로 저장 |

- 밸런스 CSV와 설정 파일은 **양쪽이 이어져 있다**. CSV를 저장하면 설정 파일이 따라 바뀌고, 설정 파일을 `Ctrl + S`하면 CSV가 따라 바뀐다. 어느 쪽을 고쳐도 된다.
- CSV에 잘못된 값(빈칸 · 글자)을 넣으면 콘솔에 빨간 `[밸런스] … 오류` 줄이 뜨고 설정 파일은 그대로 남는다. 메뉴 `APC/Data/밸런스 CSV 자가 점검`으로 한 번에 검사한다.

### 1.2 CSV 읽는 법

- 1행 = 칸 이름, 2행 = 타입(`int` 정수 · `float` 소수 · `string` 글자), 3행 = 한글 설명(`#`로 시작). 값은 4행부터.
- **A열 = ID**. 이름을 바꾸거나 지우면 게임이 그 값을 못 찾는다. 값 칸만 고친다.
- 맨 끝 `#설명` · `#이름` 칸은 메모라 게임이 읽지 않는다.

### 1.3 설정 파일 바꾸는 순서

1. **Project** 창에서 `Assets` → `Data` 폴더를 연다.
2. 바꿀 파일(예: `LogisticsConfig`)을 **한 번 클릭**한다.
3. **Inspector** 창에서 숫자 칸을 고치고 `Enter`.
4. `Ctrl + S`로 저장 → ▶(Play)로 확인.

> 창이 안 보이면 `Window → General → Project` / `Inspector`.

| 인스펙터에 보이는 것 | 뜻 |
|---|---|
| 굵은 제목 (예: **넘침**) | 항목 묶음 |
| 항목 이름 위에 마우스 | 툴팁 — 단위 · 뜻 |
| 슬라이더 0 ~ 1 | 확률 · 비율 (0.1 = 10%) |
| ▶ 접힌 목록 | `Element 0` = 첫 번째 (= 1단계 · Lv.1) |
| 칸에 파일 이름 (예: `Item_A`) | 다른 파일 연결 — **바꾸지 않는다** |

### 1.4 꼭 알아 둘 것

- **Play 중에 바꾼 설정 파일 값은 Play를 멈춰도 남는다.** 실험 값이 마음에 안 들면 직접 되돌린다.
- 시작 돈처럼 "처음 한 번" 쓰는 값은 다시 Play해야 보인다. 세이브가 있으면 세이브 값이 이기므로 DEBUG 메뉴 `튜토리얼 다시 (세이브 지움)`이나 메뉴 `APC/Save/Delete Save`로 새로 시작한다.
- ID · 파일 연결 칸은 바꾸지 않는다.
- 기획 결정이 된 값이면 **GDD도 같이 고친다** (`임시` → `확정`).
- 바꾼 값은 Git에 `.csv` · `.asset` 변경으로 나온다. 커밋 메시지에 "무엇을 왜" 한 줄.

---

## 2. 바꾸고 싶은 것 → 어디

| 바꾸고 싶은 것 | 곳 | 항목 |
|---|---|---|
| 시작 돈 · 공과금 · 파산 | `Balance/Economy.csv` | `startingCash` · `utilityIntervalDays` · `landTaxPerCell` · `electricityPerBeltTile` · `waterPerStaff` · `bankruptMisses` |
| 저금통 가득 기준 | `Balance/Economy.csv` | `piggyFullMin` · `piggyFullRatio` |
| 레벨 조건 · 확장 비용 · 부지 크기 | `Balance/Level.csv` | `earnedRequired` · `cost` · `width` · `height` |
| 상자 단가 · 색이 열리는 레벨 | `Balance/Price.csv` | `BoxA ~ BoxD`의 `price` · `unlockLevel` |
| 오브젝트 값 · 열리는 레벨 · 살수록 오르는 비율 | `Balance/Price.csv` | 그 ID의 `price` · `unlockLevel` · `priceRate` |
| **분류 작업대를 Game에 내기** | `Balance/Price.csv` | `SortStation`의 `unlockLevel` (지금 99 = 숨김, GDD 17 #1) |
| 사장 힘 · 속도 강화 | `Balance/Upgrade.csv` | `carry1 ~ 4` · `speed1 ~ 4` (값 · 비용) |
| 트럭 단계 강화 레벨 · 비용 | `Balance/Upgrade.csv` | `truckStage1 ~ 4` |
| 상차 트럭 싣는 수 (색 · 단계별) | `Balance/Upgrade.csv` | `truckLoadA1 ~ D4` |
| 레벨마다 상차 트럭 최대 · 상차장 1곳당 | `Balance/Upgrade.csv` | `truckMax1 ~ 15` · `truckPerDock1 ~ 15` |
| 선반 · 휴게 물건 단계 비용 | `Balance/Upgrade.csv` | `shelfStage2 ~ 4` · `restStage2 ~ 4` |
| 알바 능력치 범위 · 고용금 · 일급 · 도망 | `Balance/Economy.csv` | `staffStat*` · `hireCostPerStat` · `wagePerStat` · `unpaidRunaway*` |
| 공고 비용 | `Balance/Economy.csv` | `postCostFirst` · `postCostStep` |
| 벨트 · 지점 · 지게차 값 | `Balance/Economy.csv` | `beltCostPerMeter` · `beltJunctionCost` · `forkliftCost` |
| 황금 트럭 확률 | `Balance/Economy.csv` | `goldenTruckChance` |
| 하차 트럭 상자 수 (단계별) | `LogisticsConfig` | Normal Truck Capacity (30 · 32 · 36 · 40) |
| 하차 트럭 다시 오는 시간 (단계별) | `LogisticsConfig` | Inbound Return Seconds (50 · 40 · 30 · 20) |
| 하차 트럭 떠나기까지 | `LogisticsConfig` | Inbound Idle Seconds (60) |
| 상차 속도 (상자 1개, 단계별) | `LogisticsConfig` | Outbound Load Seconds (1 · 0.7 · 0.5 · 0.35) |
| 상차 트럭 돌아오는 시간 · 주문 비율 | `Companies/Company_A ~ D` | Outbound Return Seconds · Weight |
| 팔레트 · 선반 용량 | `LogisticsConfig` | Shared Storage Capacity (60) · Shelf Stage Capacities (30 · 45 · 65 · 90) |
| 분류 보관함 · 색 라인 용량 | `LogisticsConfig` | Scan Pallet Capacity (50) · Sort Pallet Capacity (25) |
| **넘침 · 터짐이 너무 잦음 / 드묾** | `LogisticsConfig` | Overflow Burst Delay (20초) · Shelf Overfill Ratio (1.5) · Shelf Burst Roll Interval (10초) |
| 수리 비용 · 시간 | `LogisticsConfig` | Repair Cost (300) · Repair Seconds (60) |
| 분류 1개 시간 | `LogisticsConfig` | Scan Seconds Per Box (1) |
| 하루 파트 길이 | `EconomyConfig` | Part Length Seconds (180) |
| 알바 스트레스 · 쉼 | `StaffRules` | 스트레스 · 휴게실 묶음 |
| 알바 후보 수 · 새로고침 시간 | `StaffRules` | Candidate Count (3) · Candidate Refresh Seconds (1800) |
| 카메라 각도 · 줌 | `ControlsConfig` | Pitch · Yaw · Default / Min / Max Distance |
| 튜토리얼 줌인 | `ControlsConfig` → 튜토리얼 강조 | Spotlight Fly Duration · Hold Time · Zoom · Delay · Skip Distance |
| 튜토리얼 단계 · 순서 · 문구 | `Tables/TutorialStep.csv` | 줄 순서 = 단계 순서 |
| 열림 안내 조건 | `Tables/TutorialGuide.csv` | 열림 · 가짐 조건 칸 |
| 알바 말풍선 · 알림 문구 | `Tables/AlbaMessage.csv` | — |

**아이디어 시연 씬(`IdeaDemo`)** — `Assets/Data/Idea` 아래. 본 게임에는 영향이 없다.

| 바꾸고 싶은 것 | 곳 | 항목 |
|---|---|---|
| 작업대 시간 · 재료 수 · 칸 크기 · 열리는 레벨 | `Idea/WorkshopConfig` | Recipes |
| 재료가 트럭에 섞이는 양 | `Idea/WorkshopConfig` | Material Share (0.6) · Stock Per Pack (14) |
| 날씨 · 급한 주문 · 갓 만든 보너스 · 벨트 | `Idea/WorkshopConfig` | Weathers · Rush … · Just Made … · Belt … |
| 특성 · 성격 효과 | `Idea/TraitConfig` | Traits · Personalities |
| 교육 시간 · 값 · 확률 · 붙잡기 | `Idea/TraitConfig` | Train Seconds (30) · Train Price (60) · Count Weights · Teacher Chance … |
| 성장 카드 | `Idea/GrowthConfig` | Perks |
| 완성품 단가 · 트럭 싣는 수 | `Idea/Company_Fresh` · `_Warm` · `_Gift` | 본 게임 `Companies`와 같은 항목 |
| 작업대 · 교육장 값 | `Idea/ObjectCatalog_Idea` | 그 ID의 가격 · 열리는 레벨 |
| 시작 배치 · 인원 · 돈 | `IdeaDemo` 씬의 `IdeaDemo` 물체 | Stage · Start Level · Start Cash · Crew (자리는 코드) |

> 메뉴 `APC/Idea/Build All`은 이 값들을 코드의 처음 값으로 되돌린다. 값을 바꾼 뒤에는 쓰지 않는다.

**성 맵(`NewGame`) 냉장고 · 온장고 작업장 · 특성** — `Assets/Data/Castle` 아래. 모두 `임시`.

| 바꿀 것 | 파일 | 칸 |
|---|---|---|
| 큰 냉장고 · 온장고 여는 값 · 그쪽으로 가는 상자 비율 | `Castle/FullMapConfig_Castle` | Cold Price · Green Price · Annex Share |
| 작업대 알바 최대 · 작업대 값과 최대 수(성 단계별) | `Castle/FullMapConfig_Castle` | Web Staff (8) · Web Benches (종류마다 Prices · Most) |
| 작업 시간 · 칸 크기 · 날씨 | `Castle/WorkshopConfig_Castle` | Recipes · Weathers |
| 특성 · 성격 · 교육 | `Castle/TraitConfig_Castle` | `Idea/TraitConfig`와 같은 항목 |
| 성장 카드 | `Castle/GrowthConfig_Castle` | Perks |
| 재미 기능 끄기 | `Castle/FunConfig_Castle` | 맨 위 스위치 9개 (Variety · Career · Teamwork · Policy · Quests · Golden · Thief · Combo · Awards) |
| 재미 기능 값 | `Castle/FunConfig_Castle` | 경력(Experience · Walk Per Rank …) · 팀워크(Teams) · 방침(Policies) · 의뢰(Quest List) · 황금 택배(Boosts · Golden Every) · 너구리(Thief …) · 콤보(Combo …) · 알바왕(Crown …) |
| 냉동 · 온기 상자 값 · 트럭 싣는 수 | `Castle/Company_E` · `Company_F` | Contract Unit Price (40 · 48) · Outbound Capacity |
| 건물 · 역 · 적재함 자리 · 적재함 간격(`ShelfSpot`) | 코드 `Site/CastleStages.cs` | 고친 뒤 `APC/Test/전체 맵 자가 점검`. 위에서 본 모습은 `WebProbe`의 Layout 검사가 찍는다 |
| [최종 형태]가 적재함마다 미리 쌓는 상자 | 코드 `Debugging/FullMapFinalForm.cs`의 `ShelfStock` | 8개 (보이는 칸 12 · 노랑 8) |
| 작업장 바닥 선 굵기 · 둥글기 · 화살촉 · 돌아가는 정도 | 코드 `Workshop/StationRoutes.cs` 위쪽 상수 | 색은 `Prefabs/Castle/Hub_*`의 `lineUv`(팔레트 UV) — `WebModels`의 `Line` |
| 작업장 땅 크기 · 건물 앞 발판 자리 | 코드 `Site/CastleStages.cs`의 `WebLand` · `WebPads` | 고친 뒤 `APC/Test/전체 맵 자가 점검` |

> 메뉴 `APC/Idea/Build Castle Web`은 `*_Castle`의 작업대 · 특성 · 성장 카드 값과 `Company_E` · `F` 단가를 코드의 처음 값으로 되돌린다. `APC/Idea/Build Fun Config`는 `FunConfig_Castle`의 목록(방침 · 팀워크 · 의뢰 · 황금 택배 효과)만 되돌리고 스위치 · 숫자는 그대로 둔다.

## 3. 파일 목록

| 파일 | 내용 |
|---|---|
| `Balance/Economy.csv` | 돈 · 공과금 · 저금통 · 알바 비용 · 벨트 · 트럭 값 (↔ `EconomyConfig` · `StaffRules` · `PlayerConfig` · `LogisticsConfig` · `GoldenTruckConfig`) |
| `Balance/Level.csv` | 레벨 15줄 (↔ `SiteLayout` · `LevelTable`) |
| `Balance/Price.csv` | 상자 단가 · 오브젝트 값 (↔ `Companies` · `ObjectCatalog`) |
| `Balance/Upgrade.csv` | 사장 · 트럭 · 선반 · 휴게 강화 (↔ `PlayerConfig` · `Companies` · `EconomyConfig`) |
| `LogisticsConfig` | 트럭 · 팔레트 · 선반 · 넘침 · 수리 · 벨트 · 분류 |
| `Companies/Company_A ~ D` | 색별 주문 비율 · 상차 트럭 돌아오는 시간 (A 빨강 · B 초록 · C 파랑 · D 노랑) |
| `StaffRules` | 알바 능력치 효과 · 작업 · 스트레스 · 고용 |
| `EconomyConfig` · `PlayerConfig` | 파트 길이 · 현금 더미 / 플레이어 이동 · 운반 |
| `ControlsConfig` · `PlacementCameraConfig` | 조이스틱 · 게임 카메라 / 배치 화면 카메라 |
| `ObjectCatalog` · `SiteLayout` · `LevelTable` | 오브젝트 크기 · 최대 개수 / 시작 배치 · 장 / 레벨업 배너 |
| 연출 (`CarryConfig` · `CashFlyConfig` · `StampConfig` · `GoldenTruckConfig` · `WallFadeConfig` · `BrokeCashConfig`) | 느낌만, 규칙에 영향 없음. `CashFlyConfig` · `StampConfig`는 사용자가 맞춘 값 |
| `OrderRules` | 지금 안 씀 (옛 주문 수량 — 상차 트럭은 싣는 수만큼 받는다) |
| `NavGridConfig` · `NavBenchmarkConfig` | 길찾기 격자 · 측정 (프로그래머용) |
| `GameDatabase` | 위 파일들을 묶는 목차. 바꾸지 않는다 |

> `_Capsule` · `Full/` · `Tycoon/` · `Vertical/`은 **시안 씬용 복사본**이다. 본 게임(`Game` 씬)은 `Assets/Data` 바로 아래 파일을 쓴다.

## 4. 씬 물체에 있는 값

설정 파일이 아니라 `Game` 씬 물체에 붙은 값. Hierarchy에서 골라 Inspector에서 바꾸고 **씬을 저장**해야 남는다 (Play 중 바꾼 값은 멈추면 되돌아감).

| 물체 · 컴포넌트 | 항목 |
|---|---|
| `TutorialGuide` | Run On Start (끄면 튜토리얼 없이 시작) |
| `Player` → `WallCutout` | Radius (플레이어 주변 벽 구멍) · Base Height (남기는 밑동 0.4m) |

## 5. 바꾼 값 확인하는 법

- **DEBUG 메뉴**: Play 중 `F1` 또는 왼쪽 아래 버튼. 돈 · 레벨업 · 배속 · 알바 생성 · 파트 즉시 끝 · 튜토리얼 다음 단계.
- 트럭 간격 · 파트 길이처럼 오래 걸리는 값은 배속으로 빨리 본다.
- 되돌리기: 저장 전이면 `Ctrl + Z`, 저장 뒤면 Git에서 그 파일 변경을 되돌린다 (GitHub Desktop: 파일 우클릭 → Discard changes).

## 6. 이 문서에 없는 것

- 오브젝트 크기 · 모델 교체 · 바닥 → 프로그래머와 같이 ([Wiki.md](Wiki.md)).
- 새 항목이 필요하면 프로그래머에게 요청한다. 새 항목에는 툴팁을 꼭 단다 ([TechStack.md](TechStack.md) 규칙).

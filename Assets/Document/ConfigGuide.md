# 설정(Config) 값 바꾸기 안내

> 유니티 에디터를 처음 쓰는 기획자용. 코드를 고치지 않고 **게임 수치 · 연출 시간**을 바꾸는 방법과, 어느 파일에서 무엇을 바꾸는지 정리한다.
> 기준: 2026-12-12. 항목 뜻 · 단위는 인스펙터 툴팁이 기준이고, 이 문서는 "무엇을 바꾸려면 어디" 지도다.

---

## 1. 기본 사용법

### 1.1 설정 파일이란

- 게임 수치는 `Assets/Data` 폴더의 **설정 파일**(`.asset`, 유니티 용어로 ScriptableObject)에 들어 있다.
- 파일을 고르면 오른쪽 **Inspector(인스펙터)** 창에 항목이 표로 나오고, 숫자를 바로 바꿀 수 있다.
- 코드가 이 값을 읽어서 쓰므로 **프로그래머 없이** 수치를 조정할 수 있다.

### 1.2 값 바꾸는 순서

1. 유니티 아래쪽 **Project** 창에서 `Assets` → `Data` 폴더를 연다.
2. 바꿀 파일(예: `EconomyConfig`)을 **한 번 클릭**한다. (더블클릭 아님)
3. 오른쪽 **Inspector** 창에 항목이 나온다. 숫자 칸을 클릭해 새 값을 입력하고 `Enter`.
4. 메뉴 `File → Save Project` (또는 `Ctrl + S`)로 저장한다.
5. 위쪽 ▶(Play) 버튼으로 실행해 확인한다.

> 창이 안 보이면 메뉴 `Window → General → Project` / `Inspector`로 연다.

### 1.3 인스펙터 읽는 법

| 보이는 것 | 뜻 |
|---|---|
| 굵은 글씨 제목 (예: **파트 · 정산**) | 항목 묶음 (Header) |
| 항목 이름 (예: `Part Length Seconds`) | 코드 이름을 띄어 쓴 것. 이 문서가 쓰는 항목 이름 |
| 이름 위에 마우스를 올리면 뜨는 설명 | 툴팁. 단위 · 의미가 적혀 있다 |
| 슬라이더 (0 ~ 1) | 확률 · 비율. 0.1 = 10% |
| ▶ 접힌 목록 (예: `Levels`) | 클릭해 펼친다. `Element 0` = 첫 번째(= Lv.1) |
| 색 칸 | 클릭하면 색 고르기 창 |
| 칸에 파일 이름 (예: `Item_A`) | 다른 파일 연결. **바꾸지 않는다** |

### 1.4 꼭 알아 둘 것

- **Play 중에 바꾼 값도 그대로 남는다.** 씬의 물체와 달리 설정 파일은 Play를 멈춰도 되돌아가지 않는다. 실험한 값이 마음에 안 들면 직접 원래 값으로 고친다 (바꾸기 전 값을 적어 두거나 Git에서 되돌림 — 5장).
- **어떤 값은 Play 중에 바로 반영되고, 어떤 값은 게임을 다시 시작해야 반영된다.** 시작 돈 · 대기 자리 수처럼 "처음 한 번" 쓰는 값은 다시 Play해야 보인다. 헷갈리면 Play를 멈추고 다시 시작한다.
- **최소값이 있다.** 0이나 음수를 넣으면 자동으로 최소값으로 바뀌는 항목이 있다 (예: 간격 0.05초 이상).
- **ID · 파일 연결 칸은 바꾸지 않는다** (`Id`, `Items`, `Shelf Area Id`, `Module`, `Prefab` 등). 바꾸면 게임이 그 대상을 못 찾는다.
- 바꾼 값은 Git(GitHub Desktop 등)에 `.asset` 파일 변경으로 나온다. 커밋 메시지에 "무엇을 왜" 바꿨는지 한 줄 남긴다.
- 기획 결정이 된 값이면 **GDD에도 같이 고친다** (`임시` → `확정`).

---
## 2. 무엇을 바꾸고 싶을 때 → 어느 파일

파일은 모두 `Assets/Data` 폴더. 항목 이름은 인스펙터에 보이는 이름(코드 이름을 띄어 쓴 것)이다.

### 2.1 자주 묻는 것

| 바꾸고 싶은 것 | 파일 | 항목 |
|---|---|---|
| **수리가 너무 잦음 / 드묾** (보관함이 가득 찬 채 버티는 시간) | `LogisticsConfig` | Overflow Burst Delay (초, 지금 20) |
| 직접 수리 시간 · 돈으로 바로 수리 비용 | `LogisticsConfig` | Repair Seconds (60) · Repair Cost (300) |
| 넘침 경고가 시작되는 비율 | `LogisticsConfig` | Overflow Warn Ratio (0.9 = 90%) |
| 분류 테이블에 보이는 상자 최대 (한 줄 탑 높이) | `LogisticsConfig` | Scan Table Visible Max (30, 넘는 상자는 개수만) |
| **상차 속도** (상자 1개 싣는 시간, 단계별) | `LogisticsConfig` | Outbound Load Seconds — Element 0 = 1단계 ~ 3 = 4단계 (0.8 · 0.6 · 0.4 · 0.2) |
| 상차 트럭 싣는 수 · 돌아오는 시간 (단계별) | `Companies/Company_A~D` | Outbound Capacity · Outbound Return Seconds |
| 상자 단가 | `Companies/Company_A~D` | Contract Unit Price |
| 하차 트럭 도착 간격 · 줄 최대 대수 | `LogisticsConfig` | Inbound Arrival Interval · Inbound Queue Size |
| 하차 트럭 상자 수 | `Companies/Company_A~D` | Inbound Truck Capacity (Stage2 · Stage3) |
| 하차 팔레트 · 분류 테이블 · 색 칸 용량 | `LogisticsConfig` | Shared Storage Capacity · Scan Pallet Capacity · Sort Pallet Capacity |
| 선반 단계별 용량 · 단계 비용 | `LogisticsConfig` / `EconomyConfig` | Shelf Stage Capacities / Shelf Stage Costs |
| 분류(스캔) 1개 시간 · 같이 하는 최대 인원 | `LogisticsConfig` | Scan Seconds Per Box · Max Scanners |
| 장(레벨) 넘어가는 조건 · 확장 비용 · 부지 크기 | `SiteLayout` | Stages → Element N (Earned Required · Cost · Size) |
| 모듈 해금 레벨 · 비용 | `SiteLayout` | Modules → 해당 Id의 Unlock Level · Cost |
| 시작 돈 · 시작 발판 비용 | `EconomyConfig` | Starting Cash · Start Build Costs |
| 파트(하루) 길이 · 공과금 · 파산 | `EconomyConfig` | Part Length Seconds · 하루 · 고정지출 묶음 |
| 플레이어 속도 · 적재 · 작업 속도 업그레이드 | `PlayerConfig` | Speed Steps · Carry Steps · Work Steps |
| 상차 트럭 단계 비용 · 열리는 레벨 | `PlayerConfig` | Truck Steps |
| 알바 고용비 · 알바비 · 스트레스 · 퇴사 | `StaffRules` | Hire Cost Per Stat · Wage Per Stat · 스트레스 묶음 |
| 상차 주문 수량 확률 | `OrderRules` | Quantity Weights |
| 벨트 비용 · 속도 · 열리는 레벨 | `LogisticsConfig` | 컨베이어 벨트 묶음 |
| 카메라 각도 · 줌 | `ControlsConfig` | Pitch · Yaw · **Default Distance**(평소 줌 — Play 중에 슬라이더를 밀면 바로 바뀜, 작을수록 확대. 옛 `Orthographic Size` 칸은 이것으로 합침, 2026-12-14) / Min / Max Distance |
| 튜토리얼 줌인 (게임 멈추고 대상 비추기) | `ControlsConfig` → 튜토리얼 강조 | Spotlight Fly Duration (0.6) · Hold Time (1.8) · Zoom (0.7) · Delay (1) · Skip Distance (15m 안이면 줌인 안 함) |

### 2.2 파일 목록

| 파일 | 내용 | 3장 |
|---|---|---|
| `EconomyConfig` | 돈 · 파트 · 공과금 · 파산 · 오프라인 수익 · 선반/휴게 단계 비용 | 3.1 |
| `SiteLayout` | 모듈 배치 · 해금 레벨 · 비용, 장(레벨) 조건 | 3.2 |
| `Balance/*.csv` | 밸런스 값 표 4개 (Economy · Level · Upgrade · Price) — SO와 양방향, 어느 쪽을 고쳐도 됨 | 3.2 |
| `Companies/Company_A~D` | 색(회사)별 단가 · 트럭 수 · 등장 레벨 | 3.3 |
| `LogisticsConfig` | 트럭 · 보관 · 넘침 · 수리 · 벨트 · 분류 | 3.4 |
| `OrderRules` | 상차 주문 수량 | 3.5 |
| `PlayerConfig` | 플레이어 이동 · 운반 · 업그레이드 | 3.5 |
| `StaffRules` | 알바 스탯 · 작업 · 스트레스 · 고용 · 비용 | 3.6 |
| `ControlsConfig` · `PlacementCameraConfig` | 조이스틱 · 게임 카메라 / 배치 화면 카메라 | 3.7 |
| `ObjectCatalog` | 배치 탭 물건 (크기 · 가격 · 해금 레벨 · 최대 개수) | 3.7 |
| 연출 (`CarryConfig` · `CashFlyConfig` · `BrokeCashConfig` · `StampConfig` · `GoldenTruckConfig` · `WallFadeConfig`) | 느낌만, 규칙 영향 없음 | 3.8 |
| `NavGridConfig` · `NavBenchmarkConfig` | 길찾기 격자 · 성능 측정 (프로그래머용) | 3.9 |
| `GameDatabase` | 위 파일들을 묶는 목차. 바꾸지 않는다 | — |

> `Data/Tycoon` · `Data/Vertical` 폴더의 `_Tycoon` · `_Vertical` 파일은 **다른 테스트 씬용 복사본**이다. 본 게임(`Game` 씬)은 `Assets/Data` 바로 아래 파일을 쓴다.

---

## 3. 파일별 항목

**값과 설명은 인스펙터 툴팁이 기준이다** (항목 이름 위에 마우스). 이 장은 묶음과 주의할 점만 적는다 — 지금 값을 여기 적어 두면 금방 낡는다. `임시` = 아직 조정 중인 값. 기획 근거는 툴팁 속 `GDD x.y` · 작업 번호(`M46-6` 등).

### 3.1 EconomyConfig — 돈 · 파트 · 고정지출

| 묶음 (Header) | 주요 항목 |
|---|---|
| 시작 | Starting Cash, Start Build Costs (건물 · 하차 1 · 스캔 · A보관 · 상차 1 · 사무실 순) |
| 구매 패드 | Pad Fill Duration — 금액과 상관없이 다 들어가는 시간 |
| 업그레이드 | Shelf Stage Costs (선반 2 · 3단계), Rest Stage Costs · Rest Stage Bonus (휴게 물건) |
| 현금 더미 | Cash Per Bundle, Cash Max Visible Bundles 등 |
| 파트 · 정산 | Part Length Seconds, Piggy … (저금통 가득 기준) |
| 하루 · 고정지출 · 파산 | Utility Interval Days, Land Tax Per Cell, Electricity Per Belt Tile, Water Per Staff, Runaway Fine, Arrears Interest, Bankrupt Misses |
| 오프라인 수익 | Offline Max Hours, Offline Min Seconds, Offline Income Per Stat |

> `Player Carry / Speed Upgrade Costs` · `Storage Capacity Upgrade Costs`는 **안 쓴다** (툴팁에 "(안 씀)"). 플레이어 업그레이드는 `PlayerConfig`.

### 3.2 SiteLayout · LevelTable — 모듈 · 장(레벨)

- **레벨 = 장** (M46-1). 장을 넘어가는 조건 · 비용 · 부지 크기는 `SiteLayout` → `Stages`: `Element 0` = 1장. `Earned Required`(누적 번 돈) · `Cost`(사장실 저금통에 넣을 돈) · `Size`(열 × 행).
- `Modules` 한 줄 = 모듈 하나. **`Unlock Level` · `Cost`만** 바꾼다. `Id` · `Module` · `Row` · `Column` · `Rotation`은 배치라 프로그래머와 같이.
- `Unlock With`에 다른 배치 id를 적으면 그 배치와 같이 해금된다.
- 레벨업 배너 해금 메모는 `Assets/Data/Balance/Level.csv`의 `unlockNote` 열 또는 `LevelTable.asset`. 어느 쪽을 고쳐 저장해도 다른 쪽이 따라온다.

### 3.3 Companies/Company_A ~ D — 색(회사)별 값

| 항목 | 뜻 |
|---|---|
| Unlock Level | 이 레벨부터 그 색 트럭이 오고 주문에 들어감 |
| Weight | 트럭 · 주문 색 고르는 비율 (열린 색끼리 나눔) |
| Inbound Truck Capacity (Stage2 · Stage3) | 하차 트럭 1대 상자 수 (단계별) |
| Contract Unit Price | 출고 상자 1개당 돈 |
| Outbound Capacity | 상차 트럭 싣는 수 [0] 1단계 ~ [3] 4단계 |
| Outbound Return Seconds | 상차 트럭 떠난 뒤 돌아오는 시간 [0] ~ [3] |
| Shelf Area Id | 이 색 선반이 생기는 구역 (`SiteLayout` 배치 id) — 바꾸지 않음 |

> `Items/Item_A~D`는 상자 색 (`Tape Color`) · 이름만 쓴다.

### 3.4 LogisticsConfig — 트럭 · 보관 · 넘침 · 수리 · 벨트 · 분류

| 묶음 | 주요 항목 |
|---|---|
| 보관 | Shared Storage Capacity (하차 팔레트), Shelf Stage Capacities (선반 단계별), Truck Dump Interval |
| **넘침** | Overflow Warn Ratio (경고 시작 비율), **Overflow Burst Delay** (가득 찬 채 이 초가 지나면 터짐 → 수리 필요. 클수록 수리가 드묾) |
| **수리** | Repair Cost (돈으로 바로), Repair Seconds (직접 고치는 시간 — 그동안 못 움직이고 packing 모션) |
| 입고 트럭 | Inbound Arrival Interval, Inbound Queue Size, 후진 · 떠나는 시간 |
| 출고 트럭 | 후진 · 떠나는 시간, Outbound Respawn Delay |
| 컨베이어 벨트 | Belt Cells Per Second (속도), Belt Cost Per Meter · Gate · Junction Cost, Belt Unlock Level, Belt Refund Rate |
| 하차 스캔 | Scan Pallet Capacity · Sort Pallet Capacity, **Outbound Load Seconds** (상차 1개 싣는 시간 단계별), Scan Seconds Per Box, Max Scanners, Large Truck Chance |

> 모델 · 재질 · 스프라이트 · 글꼴 칸(Belt Line, Unsorted Box Model, Scan Font 등)은 파일 연결이라 바꾸지 않는다.

### 3.5 OrderRules · PlayerConfig

- **OrderRules** — `Quantity Weights`: 상차 트럭 1대 합계 수량과 가중치 (합계 대비 비율).
- **PlayerConfig**
  - 이동 · 운반 · 상호작용: Move Speed, Turn Speed, Max Carry, Pick Interval, Interaction Delay, Transfer Switch Cooldown, Wall Clearance.
  - 업그레이드 (사무실 책상): `Carry Steps` · `Speed Steps` · `Work Steps`(손작업 배수 — 옮기기 · 분류 · 수리) · `Truck Steps`(상차 트럭 단계). 한 줄 = `Name` · `Value`(효과) · `Unlock Level` · `Cost`.

### 3.6 StaffRules — 알바

> 스탯 범위 · 이동 속도 · 스트레스 최대치 · 정확도 · 지게차 배수는 `Balance/Economy.csv`의 `staff…` · `forkliftCarryMultiplier` 줄, 사장 기본값은 `playerCarry` · `playerMoveSpeed` 줄에서도 고친다. 알바 힘 1 ~ 5의 적재 수는 `Carry By Strength`(이 에셋에서만, M56-10 — 사장 힘과 따로).

| 묶음 | 주요 항목 |
|---|---|
| 스탯 생성 | Stat Min / Max, Accuracy Min, Stress Max Min / Max |
| 스탯 효과 | Base Move Speed(1단계) · Max Move Speed(최대 단계), Pick Interval, Forklift Carry Multiplier |
| 작업 | Interaction Delay, Work Idle Timeout, Think Interval (판단 간격) |
| 서는 위치 · 대기 | **Work Crowd Penalty**(일감 몰림 벌점 24m — 클수록 알바가 먼 일감까지 퍼지고 더 많이 걷는다, 2026-12-14) · Crowd Penalty(내려놓을 곳), Stand Spacing 등 — 알바가 몰리거나 겹쳐 설 때 |
| 스트레스 · 휴게실 | Stress Tick Seconds · Stress Per Tick, Rest Wait Seconds, Unpaid Stress Ratio, Quit Chance Per Day · Quit Streak Days |
| 고용 | Candidate Count, Candidate Refresh Seconds, Manual Refresh Cost (Step) |
| 비용 | Hire Cost Per Stat (고용비 = 스탯 합 × 값), Wage Per Stat (알바비) |
| 외형 · 직무 색 | Costume Chance, 직무별 발밑 원판 색 |

> 코스튬을 보고 싶으면 값을 바꾸지 말고 디버그 메뉴 → `Costume 100%`.

### 3.7 ControlsConfig · PlacementCameraConfig · ObjectCatalog

- **ControlsConfig** — 튜토리얼 강조(줌인 시간 · 비추는 시간 · 확대 · 건너뛰는 거리, 2026-12-13), 조이스틱 반경, 카메라 Pitch · Yaw · Focus Height · Follow Damping, 렌즈(직교 · 시야각), 줌(Default / Min / Max Distance, Label Hide Distance), 자유 이동 복귀 시간. `Yaw`를 바꾸면 바닥 글자 방향이 어긋난다 — 프로그래머에게 알린다.
- **PlacementCameraConfig** — 배치 화면(모듈 · 물건 놓기) 카메라 각도 · 거리 · 줌 · 끌기 감도. **Start Modules**(2) = 오브젝트 배치 화면을 열 때 한눈에 담는 넓이(모듈 칸 수) — 키우면 더 줌아웃해서 시작.
- **ObjectCatalog** — 배치 탭 물건 목록. 크기 · 가격 · 해금 레벨 · 최대 개수 `임시`. `Prefab` 칸은 바꾸지 않는다.

### 3.8 연출 설정

느낌만 다듬는 값이라 게임 규칙에는 영향이 없다. 바꾸고 Play로 확인한다. 각 항목 뜻은 툴팁.

- **CarryConfig** — 상자 들기 비행 · 착지 펀치, 들고 뛸 때 기울기 · 스프링, 많이 쌓을수록 휘어짐(Lean Curve), 출렁, MAX 글자, 알림 글자 재질.
- **CashFlyConfig** — 돈이 HUD 저금통으로 날아감 (시간 · 곡선 · 크기 그래프 · 도착 튐).
- **BrokeCashConfig** — 저금통이 깨질 때 돈 쏟아짐 (금액 → 양, 타이밍, 흘러내림, 동전 · 지폐 · 다발 몫).
- **StampConfig** — 고용 도장 (누르기 · 돌아가기 · 자국 · 못 찍을 때 흔들림).
- **GoldenTruckConfig** — 황금 트럭 (확률 · 금 값, 몸체 색, 반짝임, 쏟기, 흡수). 시험: 디버그 → `Golden truck`.
- **WallFadeConfig** — 카메라와 플레이어 사이 벽 반투명 (켜기 · 투명도 · 시간 · 범위).

> `CashFlyConfig` · `StampConfig`는 손으로 맞춘 값이다. 바꾸기 전에 지금 값을 적어 둔다.

### 3.9 프로그래머용

- **NavGridConfig** — 격자 길찾기 칸 크기 · 장애물 높이 띠.
- **NavBenchmarkConfig** — 길찾기 성능 측정 (에디터 메뉴로만 씀).
- **ServerConfig** (`Assets/Resources`) — 쓸 서버 (뒤끝 · Firebase).

---

## 4. 씬 컴포넌트에 있는 값

설정 파일이 아니라 `Game` 씬 물체에 붙은 값. Hierarchy에서 물체를 골라 Inspector에서 바꾸고, **씬을 저장**해야 남는다 (Play 중 바꾼 값은 멈추면 되돌아감 — 설정 파일과 반대).

| 물체 · 컴포넌트 | 항목 |
|---|---|
| `TutorialGuide` (Site/Logistics) | Run On Start (튜토리얼 켜기). 줌인 값은 `ControlsConfig` 튜토리얼 강조로 옮김 (2026-12-13) |
| `Player` → `WallCutout` | Radius (플레이어 주변 벽 구멍 크기) · Base Height (뚫어도 남기는 밑동 높이 0.4m, 0 = 다 뚫음) |

---

## 5. 바꾼 값 확인하는 법

- **디버그 메뉴**: Play 중 왼쪽 아래 `DEBUG` · `CHEAT` 버튼 또는 `F1`. 돈 · 레벨업 · 배속 · 해금 · 알바 생성 · 파트 즉시 종료 등.
- **배속**: 트럭 간격 · 파트 길이처럼 오래 기다리는 값은 배속 ×4로 빨리 본다.
- **되돌리기**: 바꾸기 직후라면 `Ctrl + Z`. 저장 뒤라면 Git에서 그 `.asset` 파일 변경을 되돌린다 (GitHub Desktop: 파일 우클릭 → Discard changes).

## 6. 이 문서에 없는 것

- 모듈 배치 · 칸 위치, 바닥 타일, 모델 교체 → 프로그래머와 같이 (Wiki · TechStack 참고).
- 새 항목이 필요하면 프로그래머에게 요청한다. 새 항목을 만들 때는 **툴팁을 꼭 단다** (TechStack 규칙).

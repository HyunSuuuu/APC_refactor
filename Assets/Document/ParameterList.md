# 파라미터 목록

> 게임(`NewGame` 씬)의 기획 조정 값과 공식을 한곳에 모았다. 기준: 2027-01-01 데이터(`Assets/Data`).
> **값의 원본은 데이터 파일이다** — 이 문서와 다르면 파일이 맞다. 고치는 법은 [ConfigGuide.md](ConfigGuide.md), 규칙 설명은 [GDD.md](GDD.md).

## 0. 읽는 법

| 형식 | 뜻 | 예 |
|---|---|---|
| **표 값** | 그대로 게임에 들어가는 값 | 시작 돈 1,200 → 바닥에 ₩1,200 |
| **공식 값** | 공식에 들어가 최종값을 바꾸는 값 | 고용금 비율 9 → 고용금 = 능력치 합 × 9 |

- CSV는 파일 안에 설명 칸이 있어 값을 여기 다 적지 않는다. 1장은 무엇이 들었는지와 자주 보는 값만, 2장은 CSV 밖 값을 적는다.
- 겉모습 크기 배율 26개는 `Data/Castle/CenterSizeConfig.asset`에 있다 (1 = 프리팹 그대로, 사장실은 없음).
- `임시` · `확정`은 GDD 표시를 따른다. 거의 다 `임시`다.

---

## 1. CSV

### 1.1 물류센터 표 (`Assets/Data/Tables`)

| 파일 | 줄 | 담긴 값 | GDD |
|---|---|---|---|
| `CenterBuilding.csv` | 28 | 건물마다 크기 · 범위 · 알바 자리 · 열리는 센터 레벨 · 첫 값 · 오르는 비율 · 최대 개수 | 4.3 · 4.7 · 9.2 · 10.3 |
| `CenterLevel.csv` | 4 | 센터 레벨마다 땅 크기 · 넓히는 값 | 4.1 · 9.1 |
| `CenterLayout.csv` | 141 | 가득 찬 센터의 배치 ([최종 형태]) | 4.3 |
| `AlbaMessage.csv` | 7 | 알바 알림 글 | 10.7 |
| `TutorialStep.csv` · `TutorialGuide.csv` | 0 | 튜토리얼 단계 · 안내가 열리는 조건 — 지금은 비어 있다 (CheckList N9) | 12 |

### 1.2 밸런스 CSV (`Assets/Data/Balance`)

| 파일 | 줄 | 담긴 값 | GDD |
|---|---|---|---|
| `Economy.csv` | 17 | 지폐 다발 · 황금 트럭 · 오프라인 수익 · 사장 기본 힘 · 속도 · 알바 능력치 범위 · 고용금 · 일급 | 5.1 · 7.9 · 10.1 · 10.2 |
| `Price.csv` | 21 | 상자 4색 단가, 꾸미기 17종 값 (건물 값은 여기 없다 — `CenterBuilding.csv`) | 4.7 · 6.1 |
| `Upgrade.csv` | 31 | 사장 힘 · 속도 4단계, 트럭 단계 비용, 상차 트럭 싣는 수(색 × 단계), 선반 단계 비용 | 5.2 · 6.1 · 7.4 · 7.5 |

### 1.3 자주 보는 값

| 값 | 지금 | 파일 · ID |
|---|---|---|
| 상자 단가 빨강 · 파랑 · 노랑 · 초록 | ₩10 · 15 · 25 · 40 | `Price` `BoxA` · `BoxC` · `BoxD` · `BoxB` |
| 색이 열리는 때 | 처음 · 잠긴 구역 · 센터 Lv.3 · Lv.4 | `CenterBuilding` 선반 · 상차 게이트 줄의 `level` · `afterArea` |
| 땅 넓히기 | 5 × 5 ₩3,000 · 7 × 7 ₩10,000 · 10 × 10 ₩30,000 | `CenterLevel` `cells` · `price` |
| 알바 자리 (분류기 · 하차 · 상차 · 선반 · 수리소) | 10 · 2 · 2 · 1 · 2 | `CenterBuilding` `seats` |
| 사장 힘 | 4 → 8 · 12 · 16 · 20 (₩300 · 1,500 · 6,000 · 20,000) | `Economy` `playerCarry`, `Upgrade` `carry1 ~ 4` |
| 사장 속도 | 4 → 4.5 · 5 · 5.5 · 6 m/s (같은 비용) | `Economy` `playerMoveSpeed`, `Upgrade` `speed1 ~ 4` |
| 트럭 단계 강화 (상차 · 하차 따로) | 2 · 3 · 4단계 ₩1,200 · 4,500 · 12,000 (센터 Lv.2 · 3 · 4에 열림) | `Upgrade` `truckStage2 ~ 4` |
| 선반 단계 비용 | ₩200 · 700 · 2,000 | `Upgrade` `shelfStage2 ~ 4` |
| 고용금 · 일급 | 능력치 합 × ₩9 · × ₩3 | `Economy` `hireCostPerStat` · `wagePerStat` |

## 2. CSV 밖 값 (설정 파일)

### 2.1 물류 — `Full/LogisticsConfig_Full` (GDD 7)

| 값 | 지금 | 항목 |
|---|---|---|
| 하차 트럭 상자 수 (단계 1 ~ 4) | 30 · 32 · 36 · 40 | `normalTruckCapacity` |
| 하차 트럭 다시 오는 시간 (단계 1 ~ 4) | 50 · 40 · 30 · 20초 | `inboundReturnSeconds` |
| 하차 트럭 출발 (마지막 상자를 꺼낸 뒤) | 60초 | `inboundIdleSeconds` |
| 상차 1개 싣는 시간 (단계 1 ~ 4) | 1 · 0.7 · 0.5 · 0.35초 | `outboundLoadSeconds` |
| 하차 팔레트 용량 | 60 | `sharedStorageCapacity` |
| 선반 용량 (단계 1 ~ 4) | 30 · 45 · 65 · 90 | `shelfStageCapacities` |
| 분류기 투입구 · 색 자리 용량 | 120 · 60 | `scanPalletCapacity` · `sortPalletCapacity` |
| 넘침 경고 (떨림 · 빨강) | 90% | `overflowWarnRatio` |
| 선반에 넣을 수 있는 한도 | 정량의 1배 — GDD 7.6은 1.5배 (GDD 17 #36) | `shelfOverfillRatio` |
| 선반이 가득 찬 채 터지기까지 (한도가 1배일 때) | 20초 | `overflowBurstDelay` |
| 정량을 넘었을 때 터짐 판정 간격 (한도가 1배보다 클 때) | 10초 | `shelfBurstRollInterval` |
| 수리 비용 · 직접 수리 시간 | ₩300 · 60초 | `repairCost` · `repairSeconds` |

### 2.2 색별 — `Companies/Company_A ~ D` (GDD 6 · 7.5)

| 색 (파일) | 하차 비율 | 상차 트럭 싣는 수 (단계 1 ~ 4) | 돌아오는 시간 (초) |
|---|---|---|---|
| 빨강 (A) | 40 | 20 · 30 · 45 · 60 | 30 · 22 · 15 · 10 |
| 파랑 (C) | 30 | 25 · 40 · 55 · 75 | 45 · 33 · 24 · 16 |
| 노랑 (D) | 20 | 30 · 50 · 70 · 90 | 60 · 45 · 32 · 22 |
| 초록 (B) | 10 | 40 · 65 · 90 · 120 | 90 · 65 · 45 · 32 |

싣는 수는 `Upgrade.csv` `truckLoad*`, 단가는 `Price.csv` `Box*`와 이어져 있다(어느 쪽을 고쳐도 됨).

### 2.3 알바 — `StaffRules` (GDD 10)

| 값 | 지금 | 항목 |
|---|---|---|
| 후보 수 | 3명 | `candidateCount` |
| 한 번에 드는 상자 (힘 1 ~ 5) | 4 · 6 · 8 · 10 · 12 | `carryByStrength` |
| 집기 간격 | 0.25초 | `pickInterval` |
| 스트레스 오름 | 운반 1번 +3 · 분류 3개마다 +1 | `stressPerTrip` · `sortsPerStress` · `stressPerSort` |
| 코스튬 확률 | 20% | `costumeChance` |

능력치 범위 · 이동 속도 · 스트레스 최대치 · 고용금 · 일급은 `Economy.csv`와 이어져 있다.

### 2.4 물류센터 — `Castle/CenterConfig` (GDD 4.5 · 7.6 · 7.7 · 10)

| 값 | 지금 | 항목 |
|---|---|---|
| 바닥에 놓인 시작 돈 | ₩1,200 | `startingCash` |
| 첫날 시작 시각 | 06시 | `firstDayHour` |
| 잠긴 구역 여는 값 | ₩400 | `lockedAreaPrice` |
| 판매 비율 | 50% | `sellRate` |
| 알바 한도 | 100명 | `staffMax` |
| 지쳤을 때 속도 | 0.5배 | `tiredPace` |
| 카페 · 놀이터 효과 | 쉴 때 회복 +50% · 쌓이는 속도 −30% | `cafeRecover` · `playgroundRelief` |
| 작업대 · 크레인 효과 | 수리 속도 +50% · +100% | `workbenchRepair` · `craneRepair` |
| 교육 시간 · 값 | 30초 · ₩200 × 지금 단계 | `trainingSeconds` · `trainingPricePerStep` |
| 랩핑 | 상자 4개 → 1개 · 손 2칸 · 2초 · 색마다 10개까지 쌓음 | `wrapBoxes` · `wrapHandSlots` · `wrapSeconds` · `wrapDoneMax` |
| 시작 화면 · 다운로드 확인창 | 켬 · 끔 | `startScreen` · `askDownload` |

### 2.5 분류기 · 기차 — `Castle/FullMapConfig_Castle` (GDD 7.3 · 7.8)

| 값 | 지금 | 항목 |
|---|---|---|
| 분류기 속도 배율 (톱니바퀴 전 · 1 · 2 · 3단계) | 0.3 · 0.7 · 1.7 · 4 | `sorterSteps` |
| 분류기 2 · 3단계 값 | ₩900 · 1,800 (톱니바퀴는 공짜) | `sorterPartPrices` |
| 기차 짐칸 수 · 속도 · 정차 지점에서 기다리는 최대 시간 | 4칸 · 5 m/s · 10초 | `trainCars` · `trainSpeed` · `stationWait` |

### 2.6 시간 · 카메라

| 값 | 지금 | 파일 · 항목 |
|---|---|---|
| 하루 길이 | 540초 | `EconomyConfig` `dayLengthSeconds` |
| 돈 줍는 거리 | 1.5m | `EconomyConfig` `cashPickupRadius` |
| 카메라 각도 · 방향 · 평소 줌 | 35° · −45° · 30 | `ControlsConfig` `pitch` · `yaw` · `defaultDistance` |
| 줌 최소 · 최대 | 5 · 120 (화면 세로 절반 = 이 값의 절반 → 최대 60m, GDD 17 #26) | `Full/ControlsConfig_Full` `minDistance` · `maxDistance` |
| 용량 글자를 숨기는 줌 | 40 | `Full/ControlsConfig_Full` `labelHideDistance` |
| 튜토리얼 줌인 | 인스펙터 | `Full/ControlsConfig_Full` `spotlight*` |
| 배치 화면 각도 · 처음 담는 넓이 | 60° · 2칸 | `PlacementCameraConfig` `pitch` · `startModules` |

## 3. 공식

| 무엇 | 공식 | 값 위치 |
|---|---|---|
| 건물 n번째 값 | 첫 값 × 비율^(n−1), n = 가진 수(보관함 + 놓인 것) + 1. 상차 게이트는 네 색을 합쳐 센다 | `CenterBuilding.csv` `price` · `rate` · `priceGroup` |
| 꾸미기 값 | 값 × 비율^(n−1) — 지금은 모두 비율 1(고정) | `Price.csv` `Decor*` |
| 판매 | 마지막에 산 1개 값 × 0.5, 고장 난 선반은 ₩0 | `CenterConfig` `sellRate` |
| 상차 수입 | 실은 상자 수 × 그 색 단가 | `Price.csv` `Box*` |
| 고용금 · 일급 | 능력치 합 × 9 · 능력치 합 × 3 | `Economy.csv` `hireCostPerStat` · `wagePerStat` |
| 분류기 초당 상자 | 기본 속도 × 배율. 기본 속도 = 하차 트럭 1 · 2 · 3단계에서 3 · 5 · 8(4단계도 8) → 하차 트럭 1단계면 0.9 · 2.1 · 5.1 · 12개 | `Prefabs/Full/Landmark_Main`의 `LandmarkSorter` `perSecond` · `FullMapConfig_Castle` `sorterSteps` |
| 수리 시간 | 60초 ÷ (1 + 작업대 0.5 + 크레인 1) → 둘 다 있으면 24초 | `LogisticsConfig_Full` · `CenterConfig` |
| 선반 터짐 | 한도가 1배면: 가득 찬 채 20초. 1배보다 크면: 정량을 넘은 동안 10초마다 확률 = 넘친 양 ÷ (최대 − 정량) | `LogisticsConfig_Full` |
| 금 1덩이 | 지폐 다발(₩10) × 2 | `Economy.csv` `cashPerBundle` · `goldenValueMultiplier` |
| 황금 트럭 | 하차 트럭마다 이 확률 — 지금 0이라 안 나온다 (GDD 17 #35) | `Economy.csv` `goldenTruckChance` |
| 하차 색 뽑기 | 상차 게이트가 놓인 색끼리 `weight` 비율 (GDD 6.2) | `Companies` `weight` |
| 오프라인 수익 (지금 꺼 둠) | 알바 하루 일급 합 × 이윤율 0.5 × 꺼 둔 일수. 1일 = 540초 · 최대 5시간 · 10분보다 짧으면 없음 | `Economy.csv` `offline*`, 이윤율은 코드(`OfflineRewardService`) |

## 4. 정해지지 않은 값

GDD [17. 확인 필요 사항](GDD.md#17-확인-필요-사항)에 모은다. 값 쪽 주요 항목: 범위 · 자리 수(#9) · 판매 값(#10) · 교육(#12) · 금액 전부(#21) · 최대 줌아웃(#26) · 분류기 자리 수(#31) · 황금 트럭 확률(#35) · 선반 넘침 한도(#36).

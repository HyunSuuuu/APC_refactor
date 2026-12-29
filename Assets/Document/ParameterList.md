# 파라미터 목록

> Game 씬의 기획 조정 값과 공식을 한곳에 모았다. 기준: 2026-12-24 데이터(`Assets/Data`).
> **값의 원본은 데이터 파일이다** — 이 문서와 다르면 파일이 맞다. 고치는 법은 [ConfigGuide.md](ConfigGuide.md), 규칙 설명은 [GDD.md](GDD.md).

## 0. 읽는 법

| 형식 | 뜻 | 예 |
|---|---|---|
| **표 값** | 그대로 게임에 들어가는 값 | 시작 돈 0 → 지갑 ₩0 |
| **공식 값** | 공식에 들어가 최종값을 바꾸는 값 | 고용금 비율 9 → 고용금 = 능력치 합 × 9 |

- 밸런스 CSV 4개(`Balance/*.csv`)는 파일 안에 설명 칸이 있어 값을 여기 다시 적지 않는다. 1장은 무엇이 들었는지만, 2장은 CSV 밖 값을 적는다.
- 새 물류센터(`NewGame`) 값은 `Tables/CenterBuilding.csv` · `Tables/CenterLevel.csv` · `Tables/CenterLayout.csv` · `Data/Castle/CenterConfig.asset`에 있다 (GDD 4.3 · 4.7 · 9 · 10.6 · 7.7). 이 문서의 나머지는 옛 Game 값이다.
- 새 물류센터의 겉모습 크기 배율 26개는 `Data/Castle/CenterSizeConfig.asset`에 있다 (1 = 프리팹 그대로, 사장실은 맵 위의 방이라 없음).
- `임시` · `확정`은 GDD 표시를 따른다. 거의 다 `임시`다.

---

## 1. 밸런스 CSV (`Assets/Data/Balance`)

| 파일 | 줄 | 담긴 값 | GDD |
|---|---|---|---|
| `Economy.csv` | 41 | 시작 돈 · 공과금(토지 · 전기 · 수도 · 이자 · 파산) · 저금통 기준 · 지폐 다발 · 황금 트럭 · 오프라인 · 사장 기본 힘 · 속도 · 알바 능력치 범위 · 고용금 · 일급 · 공고 · 도망 · 쉼 회복 · 지게차 · 트럭 값 · 벨트 값 | 5 · 7 · 8 · 10 |
| `Level.csv` | 15 | 레벨마다 부지 크기 · 필요 누적 번 돈 · 확장 비용 · 레벨업 배너 문구 | 9.2 |
| `Price.csv` | 42 | 상자 4색 단가 · 해금 레벨, 오브젝트 값 · 해금 레벨 · 살수록 오르는 비율 | 4.4 · 6.1 |
| `Upgrade.csv` | 64 | 사장 힘 · 속도 4단계, 트럭 단계 강화, 상차 트럭 싣는 수(색 × 단계), 레벨마다 트럭 최대 · 상차장 1곳당, 선반 · 휴게 단계 비용 | 5.2 · 7.4 · 7.5 · 10.5 |

자주 보는 값 (2026-12-24):

| 값 | 지금 | 파일 · ID |
|---|---|---|
| 상자 단가 빨강 · 파랑 · 노랑 · 초록 | ₩10 · 15 · 25 · 40 | `Price` `BoxA` · `BoxC` · `BoxD` · `BoxB` |
| 색 해금 레벨 | 1 · 1 · 3 · 6 | 같은 줄 `unlockLevel` |
| 분류 작업대 해금 | Lv.99 (Game에서 숨김) | `Price` `SortStation` |
| 사장 힘 | 4 → 8 · 12 · 16 · 20 (₩300 · 1,500 · 6,000 · 20,000) | `Economy` `playerCarry`, `Upgrade` `carry1 ~ 4` |
| 사장 속도 | 4 → 4.5 · 5 · 5.5 · 6 m/s (같은 비용) | `Economy` `playerMoveSpeed`, `Upgrade` `speed1 ~ 4` |
| 트럭 단계 강화 | Lv.1 · 4 · 8 · 12, ₩0 · 1,200 · 4,500 · 12,000 | `Upgrade` `truckStage1 ~ 4` |
| 선반 단계 비용 | ₩200 · 700 · 2,000 | `Upgrade` `shelfStage2 ~ 4` |
| 공과금 | 3일마다: 칸당 ₩30 · 벨트 칸당 ₩5 · 알바당 ₩20 | `Economy` `utility*` · `landTax*` · `electricity*` · `water*` |
| 파산 | 공과금 3번 못 냄 | `Economy` `bankruptMisses` |

## 2. CSV 밖 값 (설정 파일)

### 2.1 물류 — `LogisticsConfig` (GDD 7)

| 값 | 지금 | 항목 |
|---|---|---|
| 하차 트럭 상자 수 (단계 1 ~ 4) | 30 · 32 · 36 · 40 | `normalTruckCapacity` |
| 하차 트럭 다시 오는 시간 (단계 1 ~ 4) | 50 · 40 · 30 · 20초 | `inboundReturnSeconds` |
| 하차 트럭 출발 (마지막 상자를 꺼낸 뒤) | 60초 | `inboundIdleSeconds` |
| 하차장 1곳 트럭 최대 · 줄 | 2 · 3 | `inboundTrucksPerDock` · `inboundQueueSize` |
| 상차 1개 싣는 시간 (단계 1 ~ 4) | 1 · 0.7 · 0.5 · 0.35초 | `outboundLoadSeconds` |
| 하차 팔레트 용량 | 60 | `sharedStorageCapacity` |
| 선반 용량 (단계 1 ~ 4) | 30 · 45 · 65 · 90 | `shelfStageCapacities` |
| 분류 보관함 · 색 라인 용량 | 50 · 25 | `scanPalletCapacity` · `sortPalletCapacity` |
| 분류 1개 시간 | 1초 | `scanSecondsPerBox` |
| 선반 넘침 한도 · 터짐 굴림 간격 | 1.5배 · 10초 | `shelfOverfillRatio` · `shelfBurstRollInterval` |
| 그 밖의 팔레트 터지기까지 (가득 찬 채) | 20초 | `overflowBurstDelay` |
| 넘침 경고 | 90% | `overflowWarnRatio` |
| 수리 비용 · 직접 수리 시간 | ₩300 · 60초 | `repairCost` · `repairSeconds` |
| 벨트 열리는 레벨 · 속도 | Lv.3 · 1칸/초 | `beltUnlockLevel` · `beltCellsPerSecond` |

### 2.2 색별 — `Companies/Company_A ~ D` (GDD 6 · 7.5)

| 색 (파일) | 주문 비율 | 상차 트럭 싣는 수 (단계 1 ~ 4) | 돌아오는 시간 (초) |
|---|---|---|---|
| 빨강 (A) | 40 | 20 · 30 · 45 · 60 | 30 · 22 · 15 · 10 |
| 파랑 (C) | 30 | 25 · 40 · 55 · 75 | 45 · 33 · 24 · 16 |
| 노랑 (D) | 20 | 30 · 50 · 70 · 90 | 60 · 45 · 32 · 22 |
| 초록 (B) | 10 | 40 · 65 · 90 · 120 | 90 · 65 · 45 · 32 |

싣는 수는 `Upgrade.csv` `truckLoad*`와 이어져 있다(어느 쪽을 고쳐도 됨). 단가 · 해금 레벨은 `Price.csv`.

### 2.3 알바 — `StaffRules` (GDD 10)

| 값 | 지금 | 항목 |
|---|---|---|
| 후보 수 · 자동 새로고침 | 3명 · 1,800초 | `candidateCount` · `candidateRefreshSeconds` |
| 집기 간격 | 0.25초 | `pickInterval` |
| 스트레스 오름 | 운반 1번 +3 · 분류 3개마다 +1 · 지게차 1번 +5 | `stressPerTrip` · `sortsPerStress` · `stressPerSort` · `stressPerForkliftTrip` |
| 쉴 곳 없이 버티다 도망 | 30초 | `restRunawaySeconds` |
| 코스튬 확률 | 20% | `costumeChance` |

능력치 범위 · 고용금 · 일급 · 도망 확률은 `Economy.csv`(같은 값이 `StaffRules`에도 보임 — 이어져 있음).

### 2.4 시간 · 카메라

| 값 | 지금 | 파일 · 항목 |
|---|---|---|
| 파트 길이 (하루 = 3파트. 새 물류센터는 파트 없이 하루 540초) | 180초 | `EconomyConfig` `partLengthSeconds` |
| 카메라 각도 · 줌 범위 | 인스펙터 | `ControlsConfig` `pitch` · `yaw` · `minDistance` · `maxDistance` (최대 줌아웃 GDD 17 #26) |
| 튜토리얼 줌인 | 인스펙터 | `ControlsConfig` `spotlight*` |

## 3. 공식

| 무엇 | 공식 | 값 위치 |
|---|---|---|
| 오브젝트 n번째 값 | 가격 × 비율^(n−1), n = 가진 수 − 시작 무료 수 + 1 | `Price.csv` `price` · `priceRate` |
| 트럭 n번째 값 | 첫 1대 무료, 뒤로 ₩100 × 1.04^(n−1) | `Economy.csv` `loadTruck*` · `unloadTruck*` |
| 상차 수입 | 실은 상자 수 × 그 색 단가 | `Price.csv` `Box*` |
| 고용금 · 일급 | 능력치 합 × 9 · 능력치 합 × 3 | `Economy.csv` `hireCostPerStat` · `wagePerStat` |
| 공고 비용 | 하루 첫 공고 무료, 두 번째 ₩20, 뒤로 +₩10씩 | `Economy.csv` `postCost*` |
| 공과금 (3일마다) | 열린 칸 × 30 + 벨트 칸 × 5 + 알바 × 20, 밀리면 하루 1.5% 이자 | `Economy.csv` |
| 저금통 · 돈 더미 모양이 가득 차 보이는 기준 (연출만) | max(₩300, 직전 순수익 × 1.2) | `Economy.csv` `piggyFull*` |
| 쉼 회복 | 휴게 물건 단계마다 +20% | `Economy.csv` `restStageBonus` |
| 지게차 적재 | 알바 힘 적재 × 4 | `Economy.csv` `forkliftCarryMultiplier` |
| 금 1덩이 | 지폐 다발(₩10) × 2 | `Economy.csv` `cashPerBundle` · `goldenValueMultiplier` |
| 하차 색 뽑기 | 열린 색 중 `weight` 비율 (조건: GDD 6.2) | `Companies` `weight` |

## 4. 정해지지 않은 값

GDD [17. 확인 필요 사항](GDD.md#17-확인-필요-사항)에 모은다. 값 쪽 주요 항목: 범위 · 자리 수(#9) · 판매 값(#10) · 교육(#12) · 금액 전부(#21) · 최대 줌아웃(#26). **이 문서의 값은 아직 옛 기획(v0.4) 표 기준**이다 — 새 값은 GDD 4.7 · 6.1 · 7장 · 9.1에 있고, 표를 고치면서(CheckList N0-4) 이 문서도 맞춘다.

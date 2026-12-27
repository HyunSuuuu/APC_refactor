# 파라미터 목록

> Game 씬의 기획 조정 값과 공식을 한곳에 모았다. 기준: 2026-12-24 데이터(`Assets/Data`).
> **값의 원본은 데이터 파일이다** — 이 문서와 다르면 파일이 맞다. 고치는 법은 [ConfigGuide.md](ConfigGuide.md), 규칙 설명은 [GDD.md](GDD.md).

## 0. 읽는 법

| 형식 | 뜻 | 예 |
|---|---|---|
| **표 값** | 그대로 게임에 들어가는 값 | 시작 돈 0 → 지갑 ₩0 |
| **공식 값** | 공식에 들어가 최종값을 바꾸는 값 | 고용금 비율 9 → 고용금 = 능력치 합 × 9 |

- 밸런스 CSV 4개(`Balance/*.csv`)는 파일 안에 설명 칸이 있어 값을 여기 다시 적지 않는다. 1장은 무엇이 들었는지만, 2장은 CSV 밖 값을 적는다.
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
| 파트 길이 (하루 = 3파트) | 180초 | `EconomyConfig` `partLengthSeconds` |
| 카메라 각도 · 줌 범위 | 인스펙터 | `ControlsConfig` `pitch` · `yaw` · `minDistance` · `maxDistance` (최대 줌아웃 GDD 17 #11) |
| 튜토리얼 줌인 | 인스펙터 | `ControlsConfig` `spotlight*` |

### 2.5 아이디어 시연 — `Data/Idea` (`IdeaDemo` 씬만, 모두 `임시`)

| 값 | 지금 | 파일 · 항목 |
|---|---|---|
| 개봉대 · 냉장고 / 온장고 · 조합대 · 선물 포장대 | 4초(상자 1 → 팩 4) · 8초(4개씩, 사람 없음) · 3초(1개) · 5초(1개) | `WorkshopConfig` `recipes` |
| 열리는 레벨 (신선 · 온기 · 선물) | Lv.5 · 9 · 13 | `WorkshopConfig` `recipes` `unlockLevel` |
| 단가 (신선 · 온기 · 선물) | ₩45 · 60 · 140 | `Company_Fresh` · `_Warm` · `_Gift` |
| 급한 주문 | 6개 · 90초, 간격 100초, 보너스 = 단가 × 수 | `WorkshopConfig` `rush*` |
| 갓 만든 보너스 | 30초 안 +20% | `WorkshopConfig` `justMade*` |
| 교육 | 30초 · 교육생 1명 ₩60 · 받을 개수 1 ~ 4개 40 / 30 / 20 / 10% · 교육자 특성 75% | `TraitConfig` |
| 특성 일급 (실버 · 골드 · 플래티넘) | +1 · 3 · 6 | `TraitConfig` |
| 도망 직전 붙잡기 | ₩40, 남은 15초부터, 알바마다 1번 | `TraitConfig` `hold*` |

시연 씬의 특성 · 성격 · 성장 카드 전체 값은 `feature/idea-fresh-traits` 브랜치의 `IdeaReport.html`(`567efc0b`).

### 2.6 성 맵 냉장고 · 온장고 작업장 — `Data/Castle` (`NewGame` 씬만, 모두 `임시`)

| 값 | 지금 | 파일 · 항목 |
|---|---|---|
| 큰 냉장고 · 온장고 열기 | ₩6,000 · ₩12,000 | `FullMapConfig_Castle` `coldPrice` · `greenPrice` |
| 공짜 작업대 | 개봉대 1 · 조합대 1 | `AnnexLandmark` (열 때 종류마다 하나) |
| 개봉대 더 사기 | ₩1,500 · 최대 2 (2단계부터) | `webBenches` 첫째 `prices` · `most` |
| 조합대 더 사기 | ₩600 → 1,000 → 2,200 → 3,000 · 최대 2단계 3, 3단계 5 | `webBenches` 둘째 `prices` · `most` |
| 작업장 땅 | 2단계 20 × 22m · 3단계 24 × 24m | 코드 `CastleStages.WebLand` |
| 적재함 간격 (가로 × 세로) | 1 · 2단계 8 × 4m · 3단계 5 × 4m | 코드 `CastleStages.ShelfSpot` |
| 작업대 알바 최대 (작업장마다) | 8명 | `webStaff` |
| 하차 · 보관 · 상차 알바가 드는 수 | 교육장 상한 + 힘 − 3 (최소 2), 여기에 경력 · 팀워크 · 방침 · 황금 택배가 더함 | 코드 `StaffWorker.ApplyCarry` · `FunConfig_Castle` |
| 작업장 알바가 드는 수 | 교육장 상한(2 + 단계, 최대 5) + 힘 − 1 | 코드 `StaffWorker.ApplyCarry` · `untrainedCarry` · `staffCarry` |
| 그쪽으로 가는 하차 상자 | 열린 작업장마다 20% | `annexShare` |
| 개봉대 · 냉장고 / 온장고 · 조합대 | 4초(상자 1 → 팩 4) · 3초(4개씩, 사람 없음) · 3초(1개) | `WorkshopConfig_Castle` `recipes` |
| 단가 (냉동 · 온기) | ₩40 · 48 | `Company_E` · `Company_F` |
| 날씨 | 더운 날 냉동 · 추운 날 온기 +50% | `WorkshopConfig_Castle` `weathers` |

성 맵의 특성 · 성격 · 성장 카드 전체 값은 [IdeaReport.html](IdeaReport.html) (`TraitConfig_Castle` · `GrowthConfig_Castle`).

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

GDD [17. 확인 필요 사항](GDD.md#17-확인-필요-사항)에 모은다. 값 쪽 주요 항목: 분류 작업대 해금(#1) · 레벨 속도(#6) · 넘침 · 수리(#7) · 최대 줌아웃(#11) · 오프라인 수익(#18).

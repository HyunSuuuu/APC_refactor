# 앙팡물류센터 — 구현 체크리스트

> 기준 문서: [GDD.md](GDD.md) v0.4 · [Wiki.md](Wiki.md) · [TechStack.md](TechStack.md). 코드 구조 작업(R0 ~ R15)은 [RefactorCheckList.md](RefactorCheckList.md).
> 이 문서는 **지금 상태와 남은 일만** 적는다. 지난 작업 이력(M0 ~ M59, 2026-11 ~ 12-23)은 git `551d60e3`의 이 파일과 커밋 기록에 있다.
> 체크 방법: 작업이 끝나면 `- [ ]` → `- [x]` + 들여쓴 메모 1 ~ 3줄. 사람 손 테스트를 안 했으면 결과 줄에 "아직".

## 인수인계 (2026-12-27)

- **성 맵 냉장고 · 온장고 작업장 (브랜치 `feature/idea-castle`, main에 안 합침)** — 이 저장소 폴더에서 브랜치만 바꿔 연다(따로 두던 작업 폴더는 지움). 마음에 들면 main에 합치고, 아니면 main으로 돌아간다: 아이디어 기능을 본 게임이 될 성 맵(`NewGame`)에 맞춰 다시 짰다 — 큰 냉장고 · 온장고를 열면 플레이어가 둘레에 개봉대 · 조합대를 **자유롭게 놓아** 넓혀 간다(2026-12-25 사용자: "거미줄"은 모양이 아니라 늘어나는 방식 — 정해진 갈래 7자리 · 전구 줄은 지움). 작업장 벨트는 지웠다 — 나르고 만드는 것은 모두 알바(2026-12-26 사용자). 바닥 색 판도 지우고 작업대 둘레 사각 선 + 진열대 → 개봉대 → 건물 → 조합대 화살표 선으로 바꿨다(2026-12-27 사용자). 대포는 첫 배치 연출만(알바 퇴근 없음), 특성 · 교육 · 성장 카드. 규칙은 GDD 13.1 · 13.2, 코드는 Wiki 3.8 · 7.17 · 9.2, 그림 · 값 · 검사 결과 · 손 테스트 목록은 [IdeaReport.html](IdeaReport.html)(성 맵 기준). **사람 손 테스트 아직** → I-2.
  - 측정으로 알게 된 것: 작업대보다 **들어오는 상자**(하차 상자의 20% 고정)가 먼저 막혀 작업대를 사도 생산이 그만큼 안 는다. 작업대 수와 비율을 묶을지가 I-3의 첫 질문(GDD 17절 22번 ⑤).
- **성 맵 재미 기능 8가지 (브랜치 `feature/idea-fun` = `feature/idea-castle` + 이 작업, main에 안 합침, 푸시 안 함)**: 2026-12-27 사용자가 자는 동안 "원하는 대로 아이디어를 넣어 봐"로 만든 것 — 알바마다 다름 · 경력, 구역 팀워크, 오늘의 방침, 의뢰 3칸, 황금 택배, 택배 도둑 너구리, 출고 콤보, 오늘의 알바왕 (GDD 13.1). 하나씩 끄려면 `Data/Castle/FunConfig_Castle`의 스위치. **다음**: 사람 손으로 해 보고 GDD 17절 24번(남길 것 · 끌 것) 정하기.
- **성 맵 최종 형태 배치 다시 짜기 (같은 브랜치 `feature/idea-fun`)**: 2026-12-27 사용자 "필요한 곳만 꽉 차 보이게, 쓸모없는 물건은 늘리지 말고". 적재함 24 → 48(가로 간격 8 → 5m), 작업장 땅 30×36 → 24×24m, 건물을 세 줄로 정리 (GDD 13.1 확정, 개수 · 자리는 `임시`). 보고서 [IdeaReport.html](IdeaReport.html)도 이 배치 + 재미 기능 기준으로 새로 씀. **다음**: 손으로 보고 적재함 수 정하기(용량은 많이 남음 — GDD 17절 22번 ⑩).
- **아이디어 시연 (브랜치 `feature/idea-fresh-traits`, main에 안 합침)**: [IdeaProposal.md](IdeaProposal.md)의 중간물류 · 알바 특성을 시연 씬 `Scenes/IdeaDemo`에 전부 만들었다. 본 게임 규칙 · 세이브는 그대로(기능은 `GameDatabase_Idea`가 있는 씬에서만). 시연 씬 기준 옛 보고서는 `feature/idea-fresh-traits` 브랜치의 `IdeaReport.html`(`567efc0b`).

- **지금 상태**: 리팩터 구조(VContainer 주입 · 어셈블리 층 · CSV 표 · 세이브 버전) 위에 원본 `APC_proto`의 기능이 전부 들어왔다(원본 `5560c7a3` = PR #85까지, RefactorCheckList R14 · R15). 저장소 `HyunSuuuu/APC_refactor` main.
- **R15로 바뀐 것**: `NewGame`이 장난감 성 맵이 됐다(GDD 13.1 · 13.2) — 성 3단계 · 하차 서 / 상차 동 · 구역 담당제(`StaffZones`) · 승강장 기차(역 앞 파레트 없음) · 대포 출퇴근(`StaffCommute` — `feature/idea-castle`에서는 첫 배치 연출만) · 부품 끼우기 · 큰 주문 · 대방출. 실시간 그림자(`SunShadows`, 기본 켬) · `APC/SoftTone` 재질은 Game에도 들어간다.
- **자동 확인** (R15 뒤): 컴파일 0 오류 · EditMode 41/41 · 씬 연기 테스트 5/5 · 최종 형태 2/2(Game 오브젝트 333개 · 다시 열어도 같음, NewGame 성 10 × 10: 하차 10 · 상차 9 · 적재함 36 · 역 6 · 알바 80명) · 전체 맵 자가 점검 통과. R15는 원본과 A/B를 아직 안 했다. **사람 손 테스트 아직.**
- **다음 작업**: T-3 손 테스트에 성 맵(원본 `5560c7a3`과 나란히) 포함 → T-1 사람 손 통플레이 → D-1 분류 작업대 결정(노랑 · 초록 상자가 Game에서 안 들어옴) → T-4 기기 성능.
- **문서**: 2026-12-24 GDD · CheckList · ParameterList · ConfigGuide · Optimization · Wiki 3장(흐름)을 지금 상태 기준으로 다시 씀. 끝난 시안 · 실험 · 계획 문서(Capsule · Full · LightBaking · ECS_준비 · ReceiptTear_기획 · WIP · docs/)는 삭제(git `551d60e3`에 있음).

## 1. 진행 현황

| 영역 | 작업 수 | 완료 |
|---|---|---|
| T. 사람 손 테스트 · 수치 | 4 | 0 |
| D. 기획 결정 (GDD 17) | 4 | 0 |
| S. 시안 씬 | 6 | 0 |
| A. 아트 | 2 | 0 |
| C. 코드 구조 (RefactorCheckList) | 4 | 0 |
| I. 아이디어 시연 (브랜치) | 6 | 4 |
| **합계** | **26** | **4** |

## 2. 들어간 기능 (Game 씬)

| GDD | 기능 | 핵심 클래스 |
|---|---|---|
| 3 | 조이스틱 이동 · 카메라(줌 · 회전 · 가림 처리) | `PlayerMover` · `CameraRig` |
| 4.2 | 사장실 오브젝트 6개 · 탭 | `ObjectShopPanel` · `UpgradePanel` |
| 4.3 · 4.4 | 오브젝트 사기 · 보관함 · 놓기(확인 · 돌리기 · 빼기) · 살수록 오르는 값 | `ObjectInventory` · `ObjectPlacer` · `Pricing` |
| 4.5 | 하차장 · 상차장 = 벽 오브젝트, 넓히면 벽 따라 이동 | `ObjectWallPusher` |
| 5 | 플레이어 운반 · 사장 강화 4단계 | `CarryStack` · `PlayerUpgrades` |
| 6 | 색 4가지(빨강 · 파랑 · 노랑 · 초록) · 하차 색 뽑기 | `InboundQueue` · `WeightedPick` |
| 7.1 · 7.2 | 하차 트럭 — 트럭에서 직접 꺼내기 · 60초 출발 · 팔레트 | `InboundTruck` · `InboundBay` |
| 7.4 · 7.5 | 선반 4단계 · 상차 트럭(회사 4곳 · 4단계) · 돈 더미 | `Shelf` · `OutboundTruck` · `OrderService` |
| 7.6 | 넘침 · 터짐 · 고장 · 수리 | `SharedStorage` · `Shelf` |
| 7.7 · 7.8 · 7.9 | 벨트 · 지점 · 지게차 · 황금 트럭 | `ConveyorBelt` · `BeltJunction` · `ForkliftYards` |
| 8 | 하루 3파트 · 영수증 · 공과금 · 파산 | `PartService` · `SettlementPopup` |
| 9 | 레벨 = 장 · 저금통 넓히기(Lv.1 ~ 15) | `LevelProgress` · `SiteGrid` |
| 10 | 알바 고용 · 능력치 · 직무 4개 · AI · 스트레스 · 쉼 · 일급 · 도망 | `StaffService` · `StaffWorker` |
| 11 | HUD · 월드 표시 · Toast · 알바 정보 시트 | `PartDialHud` · `ToastQueue` · `StaffInfoSheet` |
| 12 | 첫 튜토리얼 T01 ~ T20 · 열림 안내 E02 ~ E22 (CSV) | `TutorialGuide` · `TutorialStepTable` |
| 15 | 세이브 v2(로컬 우선 · 서버 올림) · 디버그 메뉴 | `GameSave` · `SaveMigrations` · `DebugMenu` |

**뺀 기능**(다시 넣지 않음): 계약 · 포장 · 반품 · 쓰레기장 · 정전 · 검수 · 모듈 · 시작 순서(빈 땅 건물 세우기) — GDD 16.

## 3. 남은 작업

### T. 사람 손 테스트 · 수치

- [ ] **T-1 Game 통플레이 Lv.1 → 15** — 레벨마다 걸린 시간 · 영수증 금액 · 공과금 · 일급을 적고 `Level.csv` · `Economy.csv` 1차 조정 (GDD 17 #6)
- [ ] **T-2 리팩터 회귀 G3** — 첫 상차 금액이 원본과 같은지 (RefactorCheckList R0-3)
- [ ] **T-3 R14-6 손 테스트** — Game · NewGame · NewGame_Teams · ToyLook_Test를 원본 `73b9edee`와 나란히 (RefactorCheckList R14-6)
- [ ] **T-4 기기 성능 G7** — Android 릴리즈 빌드 FPS · GC · 발열 30분 (RefactorCheckList R9 · R10 완료 확인, R13-1)

### D. 기획 결정 (GDD 17)

- [ ] **D-1 분류 작업대** — Game에서 해금 Lv.99로 숨김 → 노랑(Lv.3) · 초록(Lv.6) 상자가 하차에 안 섞이고 벨트도 끝이 없다. 주는 방식 · 레벨을 정하면 `ObjectCatalog` 해금 레벨만 바꾸면 된다 (GDD 17 #1)
- [ ] **D-2 하차 트럭 60초** — 떠날 때 남은 상자 사라짐 · 팔레트가 차도 시간이 감 (GDD 17 #3)
- [ ] **D-3 열림 안내 문구 11개** — 엑셀 `범위` 탭 대기 (GDD 17 #5)
- [ ] **D-4 오프라인 수익** — 꺼 둠, 다시 켤지 · 서버 계산으로 갈지 (GDD 17 #18)

### S. 시안 씬 (GDD 13)

- [ ] **S-1 캡슐토이 2층 단 · 계단** — 맨 위 띠 높은 단 + 사무실 옆 계단, 플레이어 · 알바 · 카메라 (GDD 13.4)
- [ ] **S-2 캡슐토이 넓히기 · 놓는 벽** — `SiteLayout` 15장을 세로 아래 · 가로 번갈아로, 하차장 = 2층 북쪽 벽
- [ ] **S-3 캡슐토이 알바 직무 다시 잇기** — 하차 = 트럭 → 팔레트 → 볼풀, 분류 = 라인 → 까는 구역, 보관 = 색 팔레트 → 선반
- [ ] **S-4 캡슐토이 시작 배치 · 튜토리얼 · 열림 안내**
- [ ] **S-5 NewGame 통플레이** — 새 게임 Lv.1 → 5, [최종 형태] Lv.15 프레임 (GDD 13.1 · 13.2)
- [ ] **S-6 전체 맵 APK** — NewGame 플레이 확인 · 빌드 (GDD 13.1)

### A. 아트

- [ ] **A-1 털 셰이더** — 소파 털 층(메뉴 `APC/Art/Build Fur Shells`는 있음). 장난감 재질로 바꾼 뒤 사라짐 — 다시 붙일지 · 저사양 기기 확인 (GDD 17 #15)
- [ ] **A-2 Prop_2 모델 확인** — 가로 · 세로 화면 · 프레임 · 알바 동선 · 세이브 불러오기

### C. 코드 구조 (자세히는 RefactorCheckList)

- [ ] **C-1 600줄 넘는 클래스 7개 나누기** — R6 완료 확인
- [ ] **C-2 원격 콘텐츠** — R11 (보류: 서버 담당)
- [ ] **C-3 정리** — R12 안 쓰는 에셋 · `Resources` · 패키지 · 옛 필드 · 디버그 도구 개발 빌드만
- [ ] **C-4 출시 점검** — R13 기기 실측 · 앱 업데이트 세이브 왕복 · 사람 손 Lv.15

### I. 아이디어 시연 (IdeaProposal, 브랜치 `feature/idea-fresh-traits`)

- [x] **I-1 구현 · 자동 검사** — 신선 · 온기 · 선물 라인, 장소 배치, 날씨 · 급한 주문, 성격 5 · 특성 10 · 교육 · 사수 · 붙잡기, 성장 카드 9
  - 핵심 클래스: `WorkshopService` · `Workstation` · `MarketService` · `TraitService` · `StaffTraits` · `GrowthPerks` · `IdeaHud` · `IdeaProbe` (Wiki 3.9 · 7.17)
  - 값 · 배치는 모두 `임시` (`Data/Idea/*`). 모델은 코드로 만든 임시
- [ ] **I-2 사람 손 테스트** — [IdeaReport.html](IdeaReport.html) '직접 테스트할 것' 35개 (성 맵 `NewGame`): 2단계에서 냉장고 열기 → 작업대 끌어 놓기 · 더 사기 · 다시 배치 → 손으로 한 바퀴 → 알바 채우기 → 교육
- [ ] **I-3 기획 결정** — IdeaReport '정해야 할 것' 17가지(첫째: 재미 기능 중 뺄 것, 그다음: 적재함 48개를 그대로 둘지, 작업대를 늘리면 상자도 더 오게 할지) + IdeaProposal 7장 6가지. 채택하면 세이브(특성 등급 · 작업대 배치) · 인사 책상 '배치' 탭 · 정식 모델 · UI가 남는다
- [x] **I-4 성 맵에 맞춰 다시 짜기** (브랜치 `feature/idea-castle`)
  - 핵심 클래스: `StationWeb` · `AnnexLandmark` · `ObjectPlacer.OpenWorkshop` · `ObjectRules`(작업장 땅) · `CastleStages` · `CastleIdea` · `WebBuilder` · `WebProbe`. 값은 `Data/Castle/*_Castle` (모두 `임시`)
  - **바뀜**: 대포 출퇴근 → 첫 배치 연출만, 일당 · 체력 → 보통 일급 (GDD 13.2 확정). 냉동 · 온실 창고와 전용 적재함 12개 → 작업대를 자유롭게 놓는 작업장 (GDD 13.1 확정, 옛: 정해진 갈래 7자리)
  - **바뀜** (2026-12-26): 작업장 벨트 삭제(`StationBelt`, 시연 씬 포함) — 나르는 것은 알바. 작업장 알바는 힘 1단계마다 1개 더 든다(`StaffWorker.ApplyCarry`, 전엔 교육장 상한에 막혀 모두 같은 수)
  - **바뀜** (2026-12-27, GDD 13.1 확정): 작업대 · 건물 밑 색 바닥판 삭제 → 둥근 사각 선 + 이은 선(`StationRoutes` · `StationWeb.DrawLines`), 냉장고 파랑 · 온장고 빨강(땅 테두리도 주황 → 빨강). 배치 화면의 흰 땅 칠을 옅게(선이 비쳐 보이게)
  - 고친 버그: 배치 화면에서 옮긴 물건의 옛 자리가 길을 막은 것으로 나와 [확인]이 거절됨 (`ObjectRoutes`, Game 배치 화면도 같음)
  - 뺀 것: 선물 세트. 성 맵은 세이브가 없어 특성 · 작업대 배치도 저장 안 됨
- [x] **I-5 성 맵 재미 기능 8가지** (브랜치 `feature/idea-fun`)
  - 핵심 클래스: `FunPack`(배율을 냄) · `StaffCareer` · `Teamwork` · `DayPolicy` · `QuestBoard` · `GoldenParcel` · `Boosts` · `ParcelThief` · `ShipCombo` · `StaffAwards` · `ChaseState` · `IdeaHud.Fun` · `FunConfig` · `FunBuilder` (Wiki 7.18). 값은 모두 `임시`
  - **바뀜**: 성 맵 알바 능력치 모두 3 → 한 단계씩 다르게, 하차 · 보관 · 상차도 힘만큼 더 듦, 정확도 = 손 빠르기 (GDD 13.1 `임시`, 확인할 것은 17절 24번)
  - 자동화 기계는 없음 — 효과는 모두 알바의 이동 · 힘 · 손을 거친다. 모델(너구리 · 택배 · 왕관)은 도형으로 만든 임시, 사람 손 테스트 아직
- [x] **I-6 최종 형태 배치 다시 짜기** (브랜치 `feature/idea-fun`)
  - 핵심 클래스: `CastleStages`(자리 표 · `ShelfSpot` · `WebLand` · `Rail` · `Stations`) · `CastleDecor`(테두리) · `FullMapFinalForm.ShelfStock`(치트만 미리 8개) · `WebProbe` Layout(위에서 찍은 사진 + 적재함 재고)
  - **바뀜**: 적재함 24 → 48, 작업장 땅 20×32 · 30×36 → 20×22 · 24×24m, 건물 세 줄 격자 (GDD 13.1 확정, 수치 `임시`). 성 맵 알바는 덜 찬 적재함부터 채운다(`StaffTargeting`, 상자 1개 = 1m `임시`) — 전에는 역 가까운 열만 찼다
  - 하차 통로 · 상차 통로 · 성 둘레 · 맵 위아래 끝은 일부러 비움. 사람 손 테스트 아직

## 4. 테스트 결과

| 무엇 | 결과 | 날짜 |
|---|---|---|
| EditMode (`APC.Tests`) | 41/41 통과 | 2026-12-24 |
| 씬 연기 테스트 (`SceneSmokeTests`, 씬 5개 × 10초) | 5/5 에러 0 | 2026-12-24 |
| 최종 형태 (`FinalFormTests`) | 2/2 · Game 333개 · NewGame 성 10 × 10 알바 80명 (R15 원본 A/B 아직) | 2026-12-24 |
| 전체 맵 자가 점검 (`FullMapSelfTest`) | 통과 | 2026-12-24 |
| 세이브 왕복 | 같음 | 2026-12-24 |
| 아이디어 시연 (브랜치 `feature/idea-fresh-traits`) — EditMode | 총 70 · 통과 62 · 실패 0 · 건너뜀 8(Explicit) | 2026-12-25 |
| 아이디어 시연 — `SceneSmokeTests` 씬 6개 | 6/6 에러 0 | 2026-12-25 |
| 아이디어 시연 — `IdeaProbe` 7종 (Hand 2번 · Auto 5번) | 모두 통과. 신선 상자 분당 평균 9.3 → 작업대 1:2:3 · 알바 6명 19.8 (14.0 ~ 22.8, 이론 60) | 2026-12-25 |
| 성 맵 냉장고 · 온장고 작업장 (브랜치 `feature/idea-castle`) — EditMode | 총 70 · 통과 62 · 실패 0 · 건너뜀 8(Explicit) | 2026-12-26 |
| 성 맵 — `SceneSmokeTests` 씬 5개 · `FinalFormTests` NewGame | 5/5 에러 0 · 1/1. `Game` 씬 2개는 서버 세이브를 덮을 수 있어 사용자 에디터에서는 안 돌림(2026-12-25 배치 실행 때는 통과) — 대신 저장을 막고 30초 Play, 에러 0 | 2026-12-26 |
| 성 맵 — `WebProbe` Floor (바닥 선) | 통과. 작업대 2대 · 7대(냉장고 · 온장고)에서 모든 선이 이어지고 건물 · 작업대를 뚫지 않음, 끄는 동안 따라옴 · 빼면 사라짐, 다시 긋기 약 6ms(작업대가 바뀔 때만). 이어서 Place · Flow도 다시 통과. 사람 손 테스트 아직 | 2026-12-27 |
| 성 맵 — `WebProbe` Place (작업대 배치 화면) | 통과. 끌어 놓기 · 돌리기 · 옮기기 · 빼기, 땅 밖 · 발판 · 건물 위 거절, 3단계에 배치 그대로 | 2026-12-26 |
| 성 맵 — `WebProbe` 8종 (Flow · Grow · Stay · Train · Hud · Hand · Shots · Final) | 모두 통과. 첫 냉동 상자 83초 · 첫 냉동 트럭 출발 270초(기본 트럭), 2일 동안 퇴근 0명, 최종 형태 알바 96명 4분에 냉동 96 · 온기 96개 출고, 1배속 프레임 가운데 17.3ms · 최대 52ms (Hierarchy 창을 가린 에디터) | 2026-12-26 |
| 성 맵 작업 뒤 시연 씬 회귀 — `IdeaProbe` 7종 | 모두 통과 (시연 씬 벨트 삭제 뒤) | 2026-12-26 |
| 성 맵 — `WebProbe` Stats (알바 4명, 분당 냉동 상자) | 힘 1 · 이동 1: 8.0 → 힘 5: 15.0 → 이동 5: 15.0 → 둘 다 5: 21.0. 두 능력이 생산을 바꾼다 | 2026-12-26 |
| 성 맵 재미 기능 (브랜치 `feature/idea-fun`) — EditMode · 전체 맵 자가 점검 | 총 70 · 통과 62 · 실패 0 · 건너뜀 8(Explicit) · 자가 점검 통과 | 2026-12-27 |
| 성 맵 재미 기능 — `WebProbe` Fun (8가지 하나씩) · FunBig (다 키운 성, 알바 96명 · 5분) | 모두 통과, 예외 0. FunBig: 의뢰 12개, 콤보 최고 5(팁 ₩1,233), 구역마다 팀워크 1개, 길 없음 0. 사람 손 테스트 아직 | 2026-12-27 |
| 성 맵 재미 기능 — `WebProbe` FunDay ↔ PlainDay (성 1단계 · 알바 10명 · 하루, 켬 ↔ 끔) | 번 돈 ₩2,469 ↔ ₩1,435, 상자 112 ↔ 106 (앞서 조정 전 두 번은 166 ↔ 120 · 115 ↔ 111) — 상자 수는 뽑힌 트럭에 따라 크게 흔들리고, 번 돈은 매번 켠 쪽이 많다 | 2026-12-27 |
| 성 맵 재미 기능 — `WebProbe` Thief (너구리 16마리씩) | 신입 혼자 1 · [잡아라!]로 신입 셋 10 · 달인 혼자 8마리 잡음 | 2026-12-27 |
| 성 맵 재미 기능을 켠 채 회귀 — `WebProbe` Flow · Grow · Stay · Train · Hud · Hand · Place · Floor · Stats · Final | 모두 통과. Final(알바 96명) 1배속 프레임 가운데 15.8ms · 최대 31.7ms · 50ms 넘음 0번 | 2026-12-27 |
| 성 맵 재미 기능 뒤 시연 씬 회귀 — `IdeaProbe` Hand · Train · Staff · Effects · Auto | 모두 통과, 예외 0 (새 기능은 이 씬에서 꺼져 있음) | 2026-12-27 |
| 성 맵 — `WebProbe` Rate (작업장 알바 8명, 분당 냉동 상자, 2번 평균) | 트럭 안 삼 · 작업대 2: 4.3 → 하차 트럭 최대 · 작업대 2: 9.8 → 작업대 4: 15.8 (들어온 상자 2.5 · 17 · 21) | 2026-12-26 |
| 성 맵 — `CastleFlowProbe` 20분 (새 배치 + 재미 기능, 알바 96명) | **기준 2개 넘음**: 보관 알바 노는 비율 온장고 앞 54% · 아래쪽 적재함 56% (기준 50%, 옛 배치 아래쪽 52%). 출고 81대, 냉동 704 · 온기 672개 (옛 56대 · 512 · 480개), 에러 0, 프레임 평균 17.2ms. 상자 수는 너구리가 안고 간 것을 빼도록 검사를 고친 뒤 두 번 더 돌려 488/488 · 453/453 일치(그 두 번은 PC가 다른 일로 바빠 프레임 27.5 · 49.6ms, 출고 66 · 54대라 물류량은 첫 값을 씀) | 2026-12-27 |
| 성 맵 — `FullMapSelfTest` (배치 겹침 · 적재함 48개) | 새 배치로 통과 | 2026-12-27 |
| 성 맵 새 배치 — `WebProbe` Place · Floor · Final · Grow · Flow · Stay · Train · Hud · Hand · Stats · Fun · FunBig · Layout, EditMode | 모두 통과 (EditMode 총 70 · 통과 62 · 실패 0 · 건너뜀 8). Final 4분 트럭 11 → 14대, 상자 497 → 722개. Layout 90초 뒤 48개 중 32 ~ 37개에 상자가 남음. 1배속 프레임 가운데 16.6ms · 최대 72.4ms. 사람 손 테스트 아직 | 2026-12-27 |
| 사람 손 통플레이 | 아직 | — |
| 기기 성능 (G7) | 아직 | — |

## 5. 작업 방식 · 금지

- **흐름**: 사용자가 할 일을 주면 질문(생길 때) → 구현 → MCP Play 테스트 → 문서(CheckList · Wiki · GDD · TechStack) → 한국어 보고. 작업 하나 끝나면 커밋하고 다음으로. 커밋 · push · main 합치기는 확인 없이 하되, main 합치기는 컴파일 · 테스트 통과 뒤.
- **문서**: 답변 · 문서 전부 한국어. GDD · Wiki는 길어서 통째로 읽지 않는다 — 제목을 Grep해 그 절만 읽고 고친다. 기획 충돌을 물을 때는 옛 · 새가 어느 쪽인지 출처 · 날짜를 밝힌다.
- **수치**: 코드에 숫자를 쓰지 않는다 — `Assets/Data/Balance/*.csv` · 설정 에셋(`LogisticsConfig` · `StaffRules` · `EconomyConfig` …)에서 읽는다. 어디를 고치는지는 [ConfigGuide.md](ConfigGuide.md).
- **구조**: 서비스는 주입(`[Inject]`)으로 받는다. 정적 `Instance` · `FindObjectOfType`를 새로 만들지 않는다. 층을 거꾸로 참조하지 않는다(Wiki 1 · 2장).
- **덮어쓰기 금지**: `APC/Module/Rebuild Standard Modules (덮어쓰기)` · `APC/Art/Apply Character Models` · `APC/Setup/Build Site` · `APC/Test/Build Tycoon 15x15`는 손으로 고친 프리팹 · 씬을 덮는다. 프리팹은 MCP `execute_code`로 `PrefabUtility.LoadPrefabContents` → 수정 → 저장.
- `CashFlyConfig` · `StampConfig` 값은 사용자가 고친 값 — 되돌리지 않는다.
- **커밋 전**: 폰트 `LiberationSans SDF - Fallback.asset` · Unity가 건드린 프리팹 · `ProjectSettings` 잡음은 되돌린다. `Assets/Screenshots`는 내가 만든 파일만 지운다.
- **세이브 주의**: Game 씬 Play · 씬 연기 테스트는 사용자 세이브를 덮는다 — 백업 뒤 돌린다. `DebugBlockSave`는 Play 시작 때 false로 돌아가므로 Play 뒤에 켠다.
- **MCP 테스트 팁**: 서비스는 `APC.Core.DebugServices.Get<T>()`. 컴파일 직후 첫 Play에서 컨테이너가 안 만들어지면(`Spawn.Resolver == null`) Stop 후 다시 Play. 플레이어 이동은 `CharacterController`를 끄고 옮긴 뒤 켬, 플레이어 = `RestrictToTarget`이 false인 `Interactor`. `execute_code`는 C# 6이라 `Object`는 `UnityEngine.Object`로. 시간 측정은 `DOVirtual.DelayedCall` + `Debug.Log` 후 콘솔.

## 6. 환경 준비

1. `git lfs install` → `git lfs pull`, Unity **6000.3.26f1**, 시작 씬 `Assets/Scenes/Game.unity`.
2. Unity MCP: 에디터에서 MCP 서버를 켜고 Claude Code를 다시 시작.
3. DEBUG 메뉴(F1 · 왼쪽 아래): 현금 · 레벨업 · 배속 · `Staff` · `End Part` · 튜토리얼 다음 단계 · 다시.

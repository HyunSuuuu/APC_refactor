# 앙팡물류센터 리팩터링 — 구현 체크리스트

> 기준: 원본 `APC_proto`(main `f887c089`, 2026-12-17) · [GDD.md](GDD.md) · [Wiki.md](Wiki.md) · 구조 리뷰 페이지(2026-12-18, 항목 번호 ①~⑪은 그 페이지 기준)
> 목표: **게임 동작은 그대로**, 코드 구조만 릴리즈용으로 바꾼다. 기획 변경은 이 문서 범위가 아니다.
> 체크 방법: 작업이 끝나면 `- [ ]` → `- [x]` + 들여쓴 메모 1~3줄. 마일스톤의 **완료 확인**을 통과해야 다음으로 넘어간다.

## 인수인계

### 0. 현재 위치 (작업마다 고침)
- **끝난 마일스톤**: R1 · R2 · R3 · R4 · R5 · R6(항목 4/4 — 완료 확인 '600줄 넘는 클래스 없음'은 5개 남아 미룸) · R7(항목 3/3 · 완료 확인 통과 — G1 2026-12-22 사용자) · R8 · R10(항목 2/2 — 완료 확인 G7 기기 아직) · R9(항목 5/5 — 완료 확인 G1 통과 · G7 기기 아직). R0은 3/4(G3 사람 손 · G7 나중) · R14 5/6 · R15 3/4(둘 다 검증 항목만 남음) · R16(항목 5/5 — 사람 손 한 판 아직)
- **R16 NewGame만 남기기** (2026-12-31 사용자): 작은 함정 4개 · 옛 씬 12개 · 옛 게임 코드와 깨진 프리팹을 없앰. **R16-1 ~ R16-5 끝**(main에서 작업, 푸시 안 함 — 태그도 이 컴퓨터에만). 보고서 [옛게임_정리보고서_0102.html](옛게임_정리보고서_0102.html), 그 안의 "정할 것 12가지"는 사용자 답을 기다리는 중. 게임 씬은 `NewGame` 하나 — 원본의 `Game` · `GameVertical` · 시안 씬은 태그 `archive/old-game-2026-12-31`에만 있다
- **R15 원본 따라잡기 2** (2026-12-24): 원본 `5560c7a3`(PR #85 성 맵) — 브랜치 `sync/proto-5560c7a3`, merge `b3ec1547`. R15-1 ~ R15-3 끝(컴파일 0 · EditMode 41/41 · 씬 연기 5/5 · 최종 형태 2/2 · 전체 맵 자가 점검), R15-4(원본 A/B · `CastleFlowProbe` · 사람 손) 아직 → main 합침
- **이전 — R14 원본 따라잡기** (2026-12-24 사용자) — worktree `D:\Git\APC_sync` · 브랜치 `sync/proto-73b9edee`. **R14-1 ~ R14-5 끝** (merge `625e6c3a` → 주입 `f613214f` → 세이브 v2 · 재질 `6c6b36da` → 씬 `9bd4a6be` → 문서): 컴파일 0 오류 · EditMode 41/41 · 씬 연기 테스트 5/5 · 자가 점검 5개 통과, 정적 Instance 0개. R14-6 자동 A/B 통과(최종 형태 Game · NewGame 원본과 같음, Game 세이브 왕복 같음) → main 합침. 남은 것 = 사람 손 테스트(새 게임 튜토리얼 · 전체 맵 씬). main 합치기는 R14-6 뒤(사용자 허용: 컴파일 · 테스트 통과 후). R11은 서버 담당이 아니라 보류. 최종 보고서 `Reports/RefactorReport_2026-12-22.html`
- **다음** (이어서 할 때): R11 보류(서버 담당 · 6절 3번). R6 완료 확인용 600줄 넘는 5개 나누기 — `SharedStorage` 714 · `StaffWorker` 668 · `SettlementPopup` 657 · `TutorialGuide`(나눈 파일 합) 635 · `TrainService` 609. R12 정리는 R16이 일부 함(아래 메모). R14-6 · R15-4의 남은 것은 사람 손 테스트와 원본 A/B인데, 비교할 옛 씬이 없어져 이제 못 한다 — 닫을지 확인 필요(6절 8번). 기능 · 테스트 남은 일은 [CheckList.md](CheckList.md) 3장
- **마지막 커밋**: R16-5 보고서 · 문서 마무리(2027-01-02, 이 줄을 고친 커밋). 원격 main에는 팀원 커밋 12개(`de4e8df8`까지, HUD 자리 · 건물 메뉴 · 크레인)가 새로 있다 — 미리 합쳐 보니 씬 · 코드는 저절로 합쳐지고 표 에셋 4개와 `GDD.md`만 겹친다. 합치기 · 푸시는 사용자 결정. R16의 커밋 = `48572c04`(함정) · `26dde042`(씬) · `9eb4c004` · `f24d6676` · `14e6a3a1` · `0db29453`(코드) · `70567aed`(프리팹 · 씬 조각) · `ec6338d3`(문서) · `a418c1a1`(남은 옛 길)
- 전체 이력은 아래 1절(오래된 것부터)

### 1. 지금 상태
- **2026-12-18 (2)**: R0-1 복사 끝 — `d:\Git\APC_refactor`. 새 원격 저장소는 아직 없음(사용자가 만들면 `origin`으로 연결). 다음 작업 = R0-2
- **2026-12-18 (3)**: R0-2 끝 — 사본 `productName` = `APC_refactor`(세이브 · PlayerPrefs · 뒤끝 게스트 분리). 다음 작업 = R0-3
- **2026-12-18 (4)**: R0-3 일부(G2 개수 · G4 · G5 · G6) · R0-4 끝. R0-3 남음 = G1 · G3(사람 손) · G2 포커스 프레임 · G7(나중). 다음 작업 = R1-1
- **2026-12-18 (5)**: R1-1 끝 — `APC.Tests` EditMode 2개 통과. 다음 작업 = R1-2
- **2026-12-18 (6)**: R1-2 끝 — `APC.Rules`(가격 · 가중치 · 레벨 표 · 오프라인 공식). 다음 작업 = R1-3
- **2026-12-18 (7)**: R1-3 끝 — 테스트 8개 통과, G2 개수 같음. R1 완료 확인 남음 = G1(사람 손). 다음 작업 = R2-1
- **2026-12-18 (8)**: R2-1 끝 — VContainer 1.20.0 · 루트 / Game 스코프. 다음 작업 = R2-2
- **2026-12-18 (9)**: R2-2 끝 — 상태 서비스 4개를 컨테이너가 만듦, `GameManager` 속성은 다리. 다음 작업 = R2-3
- **2026-12-18 (10)**: R2-3 끝 — 씬 서비스 17개 등록(다리 방식, 사용자 결정). 다음 작업 = R2-4
- **2026-12-18 (11)**: R2-4 끝 — `Spawn` 통로 · 씬 전체 주입. 다음 작업 = R2-5
- **2026-12-18 (12)**: R2-5 진행 중 — **범위 = 전부 (사용자)**: `Instance` 586곳(99파일, GameManager 337 포함) + Find 33곳을 주입으로, `Instance` 삭제. 준비 커밋 `15808ad3`: `Spawn`이 Awake 전에 주입(프리팹을 잠깐 끄고 복제) · 씬 서비스는 `Scene<T>` — 이 씬에 있으면 `RegisterInstance`, 없으면 null 등록 · `GameVertical` · `RenderingTest` · `TycoonTest`에 `GameLifetimeScope`(R2-2부터 `GameManager`가 컨테이너를 요구해서 깨져 있었음) · `DebugServices.Get<T>()`(R2-6 일부). 진행 방식: 서비스 하나씩 — 받는 쪽을 `[Inject]` 필드로, static 함수는 인자로, 에디터 · 디버그는 `DebugServices`, 끝나면 그 `Instance` 삭제 → G2 · G5 → 커밋. 도우미 스크립트 `inst.py`(scratchpad, 사용 보고 · 바꾸기). 다음 = 작은 서비스부터(SettingsPopup · CargoPool · CashFlyEffect · GameSave · BeltPlacer · InboundQueue · ContractService …), GameManager는 마지막
- **2026-12-18 (13)**: R2-5 1차 · 2차 끝 — 19개 서비스 `Instance` 삭제(아래 R2-5 메모). 3차: `AdService` 루트 등록 · `ServerService.Instance`(바깥 사용 0) 삭제. 남은 것: `GameManager`(342곳, 마지막), 다리 속성, Find 33곳. 도우미 `scan.py`(scratchpad: 사용처 분류 AUTO · STATIC · PLAIN · EDITOR, `apply`로 AUTO 자동 변환)
- **2026-12-18 (14)**: R2-5 4차 끝 — `GameManager.Instance` 삭제 · 다리 속성 닫음(아래 R2-5 메모). 남은 것: Find 33곳(에디터 · 디버그는 예외 목록), 그다음 R2-6 · R2 완료 확인. MCP 테스트 코드는 `GameManager.Instance` 대신 `FindFirstObjectByType<GameManager>()` · `DebugServices.Get<Wallet/LevelProgress/…>()`
- **2026-12-18 (15)**: **R2-5 끝** — 5차 Find 13곳 주입, 남긴 Find는 예외 목록(R2-5 메모). 다음 = R2-6 MCP 디버그 통로, 그다음 R2 완료 확인(G1 ~ G6 — G1 · G3은 사람 손)
- **2026-12-18 (16)**: **R2-6 끝** — MCP 팁을 `DebugServices.Get<T>()`로 고침(릴리즈에서 빼기는 R13으로). R2 6/6. 다음 = R2 완료 확인: G2 · G4 · G5 · G6은 MCP, **G1 · G3은 사람 손 테스트 필요** → 그다음 R3-1. 완료 확인 MCP 몫(G2 · G4 · G5 · G6) 끝 — R2 메모 아래 결과 줄
- **2026-12-21 (29)**: **R6-4 끝 · R6 4/4 항목** — 칸 지도 `ModulePanel` · `ModuleCell` 삭제, 모형 탁자 `배치` 탭 = 바로 오브젝트 배치(아래 R6-4 메모). R6 완료 확인(600줄 넘는 게임 클래스 없음)은 아직 — 남은 것 SettlementPopup 865 · SiteWalls 789 · ConveyorBelt 763 · ObjectShopPanel 676 · SharedStorage 633 · StaffService 619. 다음 = 이 6개 나누기(R6 완료 확인용) 또는 R7. 씬 Game.unity를 에디터에서 고쳐 저장했다(옛 씬 GameVertical · RenderingTest · TycoonTest · _Recovery는 빌드에 없어 안 고침 — 열면 빠진 스크립트)
- **2026-12-22 (30)**: **R7-1 끝 · R7 1/3** — 첫 튜토리얼 18단계를 `Assets/Data/Tables/TutorialStep.csv` → `TutorialStepTable` SO(GameDatabase `tutorialSteps`)로. 코드는 종류(`TutorialTarget` · `TutorialDone`)만 — `TutorialGuide.Steps.cs`가 줄 → 단계(아래 R7-1 메모). 열림 안내 E02 ~ E22는 아직 코드(R7-2 · R7-3). 다음 = R7-2
- **2026-12-22 (31)**: **R7-2 끝 · R7 2/3** — 열림 안내 E02 ~ E22 단계 57줄도 `TutorialStep.csv`로, 단계 코드(`TapStep` · `DeskStep` · `BuyPlaceStep` 등 9개) 삭제 → 종류 32 + 대상 24(아래 R7-2 메모). 열림 · 가짐 · 저장 키 조건은 아직 코드(`CreateUnlocks`). 다음 = R7-3
- **2026-12-22 (32)**: **R7-3 끝 · R7 3/3** — 열림 안내 목록 21줄을 `Assets/Data/Tables/TutorialGuide.csv` → `TutorialGuideTable`로(저장 키 · 단계 묶음 · 지역 · 열림 AND · 가짐 OR, 조건 종류 `TutorialCondition` 40개). `CreateUnlocks` 손 목록 · `NewRegion` · `MoreInbound` · `BeltPrice` 삭제(아래 R7-3 메모). 완료 확인 MCP 몫(순서 바꿔 다시 가져오기) 통과, G1 아직. 다음 = R7 G1(사람 손) → R8
- **2026-12-22 (33)**: **R8-1 · R8-2 끝 · R8 2/3** — 세이브 버전 1 + 변환 사슬 `SaveMigrations`(Data, `ISaveMigration`), 앱보다 새 세이브는 읽지 않고 저장도 막음 + 알림(아래 메모). 두 항목은 한 코드라 한 커밋. Newtonsoft를 manifest에 직접(옛: MCP 패키지 통해서만 — R13에서 MCP를 빼면 깨질 뻔). 다음 = R8-3
- **2026-12-22 (34)**: **R8-3 끝 · R8 3/3 · R8 완료 확인 통과** — 픽스처 테스트 `SaveMigrationTests` 8개(EditMode 16/16). 테스트가 버그를 잡음: 개발 버전 4 ~ 10이 '미래 버전'으로 분류돼 저장이 영영 막힐 뻔 → `DevFirst` = 4 ~ 10은 TooOld(옛처럼 새로 시작). G5 같음(아래 메모). 다음 = R9
- **2026-12-22 (35)**: **R9-1 · R9-2 1부** — 더미 위 상자 = `CargoInfo` struct, 그리기 = `CargoRenderer`(아래 R9-1 메모). 같은 세션 A/B(측정 메뉴 `APC/측정/상자 부하 (R9)`, 상자 약 2만 1천 개): 25.90 → 22.90ms, Cargo GameObject 9,406 → 907, Transform 88,681 → 48,249, 채우기 48.4 → 16.3초. 벨트 · 분기는 2부. 다음 = R9-1 2부
- **2026-12-22 (36)**: **R9-1 · R9-2 끝 · R9 2/5** — 벨트 위 상자도 데이터(`ConveyorBelt.Slot`) + `CargoRenderer`(`ICargoDrawn` — 더미 · 벨트 공통). 시험: 벨트 6줄 운반(최대 28개, 벨트 아래 `Cargo` GameObject 0) · 철거 되돌림 2/2 · 분기 `SplitAt` 후 10/10 도착, 오류 0, EditMode 16/16. 다음 = R9-3 판단
- **2026-12-22 (37)**: **R9-4 끝 · R9 3/5** — `Core.Ticker`(아래 R9-4 메모). Unity가 부르던 게임 객체 Update · LateUpdate 약 1,800 → Ticker 387 + 281(할 일 없는 존 · 수리는 빠짐). 같은 세션 A/B(상자 부하 메뉴): 14.96 → 14.18ms. `BeltGate` 주입 빠짐(R2-5 회귀) 고침. EditMode 20/20. R9-3은 G7 뒤로 미룸. 다음 = R9-5
- **2026-12-22 (38)**: **R9-5 끝 · R9 4/5** — `Visuals.Billboards` 한 시스템(아래 R9-5 메모). 다음 = R9-3 판단 · R9 완료 확인
- **2026-12-23 (49)**: **버그 — 사본 빌드에서 선반 · 팔레트에 쌓인 상자가 안 보이고 숫자만 오름**(사용자 기기 테스트). 원인: R9-2 `CargoRenderer`가 재질 사본에만 인스턴싱을 켜서, Instancing Variants = Strip Unused인 빌드에 `APC/MatCapToon` 인스턴싱 변형이 없었다(에디터는 정상이라 A/B에서 못 잡음). 수정: 상자 재질 5개 에셋에 GPU Instancing, 꺼진 재질은 에러 로그, `CargoMaterialTests` 추가. EditMode 39/39, 사본 APK 다시 빌드(새 변형 2개 컴파일). 기기 확인은 사용자
- **2026-12-23 (48)**: **성능 비교 APK에 PERF 패널** — 씬의 `PerformanceHUD`가 꺼져 있어(원본도 같음) 빌드에 패널이 없었다. `PerfCompareEnableHud`가 성능 비교 빌드의 씬 사본에서만 켠다. 릴리즈(Development 끔)로 둘 다 다시 빌드 성공 · 로그 `PerformanceHUD 켬` 확인
- **2026-12-23 (47)**: **기기 성능 비교 APK** — `Editor/PerfCompareBuilds`(ID + `.refactor` · 디버그 키). 원본은 `D:\Git\APC_base`(APC_proto `f887c089` worktree, 같은 파일 + `.base`). 릴리즈 둘 다 성공: `APC_Refactor_Release.apk` 66.7MB · `APC_Base_Release.apk` 66.5MB. 측정은 사용자(G7)
- **2026-12-23 (46)**: **보고서 그림 보강** — 1절에 의존 방식 · 어셈블리 층 그림, 4절 원본이 나았던 점 7개마다 그림(따라 읽기 · 주입 빠짐 · Hierarchy · 인스턴싱 묶음 · 개념 수 · 새 컴포넌트 단계 · 줄기 갈라짐). 표의 `GameManager.Instance.Cash`(원본에 없음) → `.Wallet`
- **2026-12-22 (45)**: **보고서 시각화판** — 같은 파일에 차트 6개(코드 지표 · 프레임 · 부하 지수 · 큰 클래스 · 마일스톤 · 점수) · 구조 다이어그램 7쌍(원본 대 지금) · 총합 평가(장기 운영 지금 3.40 · 원본 2.75 / 짧은 시제품 원본 3.40 · 지금 3.15) · 원본이 나았던 점 7개 · G/R 기호 풀이
- **2026-12-22 (44)**: **최종 A/B · G5 왕복 · 보고서 최종판** — [최종 형태] 로그 · 벽 따라 옮김 18줄 · 오브젝트 330 원본과 같음, 평균 프레임 16.9 → 14.73ms(다른 날). G5 왕복 같음(경고 0), EditMode 38/38. 아래 0절 회귀 표 G2 · G5. 여기서 마무리, R11 보류
- **2026-12-22 (43)**: **R10-2 끝 · R10 2/2** — `GameLog`(정보 · 경고 릴리즈에서 빠짐) + `ErrorReporter`(에러 → 지표, 아래 R10-2 메모). R10 완료 확인: G7 기기 아직, 에디터 값만. 다음 = R11(원격 설정 방식 = 6절 3번 답 필요)
- **2026-12-22 (42)**: **R10-1 끝 · R10 1/2** — `Core.NumberText` + TMP `SetText`로 자주 바뀌는 숫자 글자(아래 R10-1 메모). 같이: `CargoRenderer` 프레임 할당 제거(R9 후속 커밋). 다음 = R10-2 로그
- **2026-12-22 (41)**: **사람 손 G1 통과 (사용자)** — 새 게임 → 튜토리얼 끝까지 막힘 없음 · 지점 있는 벨트 저장 → 불러오기 확인. 사용자 요청 고침 2건(구조 변경 아님, 따로 커밋): ① 불러온 뒤 플레이어 = 사장실(`GameSave.SpawnInBossRoom`, GDD 확정) ② 벨트가 몸체 밑으로 나가는 하차가 불러올 때 보관함으로 가던 원본 버그(`ObjectWallPusher.FollowWalls` → `StillOnWall`). 사용자 세이브로 Play: 하차 1 → 2, 플레이어 (24, −3), EditMode 20/20. 다음 = R10
- **2026-12-22 (40)**: **전체 점검 · 회귀 1건 고침** — 자동 점검(스크립트 347개)이 `BeltJunction.Create`의 주입 빠짐을 찾음: 지점이 `Registry<BeltJunction>`에 안 들어가 세이브(벨트가 지점 대신 가까운 보관소로 이어짐) · 철거 · 설치 화면이 지점을 못 봄. R3-1부터, `BeltGate`(R9-4)와 같은 종류. `Spawn.Resolver.Inject` 한 줄 — Play: 등록 0 → 1, 지우면 0. 보고서 `Reports/RefactorReport_2026-12-22.html`
- **2026-12-22 (39)**: **R9 끝 (5/5)** — R9-3 판단 = 안 함(벨트 0.06ms). 완료 확인 표(R9 아래): 평상시 Lv.15 12.52 → 10.73ms, 부하 때 Cargo GameObject 9,352 → 877. G1 · G7 아직. 전체 점검 보고서 만듦. 다음 = R10
- **2026-12-21 (28)**: **R6-3 끝 · R6 3/4** — `ObjectPlacer` partial 4파일 → `UI/Objects/` 클래스 10(아래 R6-3 메모). 다음 = R6-4 `ModulePanel` · `ModuleCell`(둘 다 남기고 이름 · 나누기 정리), 그다음 600줄 넘는 나머지(SettlementPopup 865 · SiteWalls 789 · ConveyorBelt 763 · ObjectShopPanel 676 · SharedStorage 633 · StaffService 631). TutorialGuide는 R7에서. 주의: [최종 형태] 뒤 하차 팔레트가 없어진 벨트 3줄이 남아 저장이 `MissingReferenceException` — 옛부터 있던 것, 테스트는 저장 전에 그 벨트를 지움
- **2026-12-21 (27)**: **R6-2 끝 · R6 2/4** — `BeltPlacer` 1,727 → 343줄 + `UI/Belt/` 7클래스(아래 R6-2 메모). 다음 = R6-3 `ObjectPlacer`, 그다음 R6-4 · 600줄 넘는 나머지. MCP 팁: [최종 형태]는 동기 구간이 길어 `execute_code`가 응답을 못 받는다 — `EditorApplication.delayCall`로 예약하고 로그로 결과 확인(다시 보내면 두 번 돈다)
- **2026-12-21 (26)**: **R6-1 끝 · R6 1/4** — `StaffWorker` 1,790 → 592줄, 상태 객체 12 + 부품 9(아래 R6-1 메모). 다음 = R6-2 `BeltPlacer`, 그다음 R6-3 · R6-4 · 600줄 넘는 나머지(SettlementPopup · SiteWalls · ConveyorBelt · ObjectShopPanel · SharedStorage · StaffService). TutorialGuide는 R7에서
- **2026-12-21 (25)**: **R5 끝 · R5 2/2** — 어셈블리 8개(아래 R5 메모) + 컴포지션 루트 `APC.App`. 역참조는 Rules 포트 4개 · 씬 서비스 3개 · 인터페이스 1개 · 등록 뒤집기로 끊음. 컴파일 오류로 막히는지 · 컴파일 시간 확인 끝. 다음 = R6 큰 클래스 분할
- **2026-12-21 (24)**: **옛 구조 남김 다시 고치기 끝** — 타입 훑기 Find → 등록소 · 정적 상태 목록 3 → 씬 서비스(휴게 쓰레기 주입 빠짐 고침) · 죽은 `StockBalancer` 삭제(R3-1 · R1-2 메모). 다음 = R5 asmdef 층
- **2026-12-21 (23)**: **R4-3 끝 · R4 4/4** — `IPlacementSpace`(구현 `GridPlacementSpace`, 아래 R4-3 메모). R4 완료 확인 끝(0.25m 실험 통과 · 되돌림). 다음 = 옛 구조 남김 다시 고치기 → R5
- **2026-12-21 (22)**: **R4-2 끝** — 놓기 규칙 데이터화(`ObjectDefinition.body` m · `snap` · `walk`, `SiteLayout.insideWalls`, 아래 R4-2 메모). 다음 = R4-3 `IPlacementSpace` (옛 구조 남김 다시 고치기는 R4 뒤로)
- **2026-12-18 (21)**: **R4-1 끝** — `Area`(월드 사각형 · 구역 데이터 · Content · 방 사각형) + `Areas`(위치 · id · 놓인 것으로 찾기). Site 밖에서 `SiteModule`을 아는 곳 = 배치 화면(`ModulePanel`) · 디버그 · 배치 데이터뿐. 다음 = **옛 구조 남김 다시 고치기**(R3-1 남김: 정적 상태 목록 3 · 타입 훑기 Find 7 · `FacilityPanel` 순서, R1-2 `StockBalancer` 주문 수량) → R4-2
- **2026-12-18 (20)**: **R4-4 끝** — 놓인 오브젝트 세이브를 월드 좌표로(옛 세이브 변환, 아래 R4-4 메모). 다음 = R4-1 `Area`
- **2026-12-18 (19)**: **R3-3 끝 · R3 3/3** — `StaffSeat` 기능 컴포넌트(아래 R3-3 메모). R3 완료 확인: G2 · G5 MCP 같음, G1 사람 손 = 아직. `SiteModule`을 묻는 코드는 Site 밖에 아직 15파일(모듈 화면 · 배치 · 세이브 — 목표, R4 이후). 다음 = R4
- **2026-12-18 (18)**: **R3-2 끝** — 모듈 기능 찾기 8곳을 `SiteModule` 속성으로(등록소 아님 — 까닭은 R3-2 메모). 다음 = R3-3 기능 컴포넌트
- **2026-12-18 (17)**: **R3-1 끝** — 정적 `All` 목록 17종 + `Interactor` → `Registry<T>`, 질의 서비스 `ForkliftYards` · `CarriedIndex`(아래 R3-1 메모). R2 완료 확인 MCP 몫 끝(G1 · G3 사람 손 = 아직). 다음 = R3-2 모듈 자식 찾기 제거
- **2026-12-18 (1)**: 계획 작성. 확인 필요 = 아래 6절

### 2. 정해진 것 (다시 묻지 않는다) `확정` (2026-12-18, 사용자)
- **시작 방식**: 원본 프로젝트를 **통째로 복사한 뒤 제자리에서 리팩터링**하고, 마지막에 정리 마일스톤(R12)을 둔다. 빈 프로젝트에서 다시 만들지 않는다 — 씬 · 프리팹의 인스펙터 값과 `.meta` GUID를 그대로 살리려고.
- **Unity 버전**: 6000.3.26f1 유지. 패키지 버전도 R12 전까지 올리지 않는다.
- **의존성 주입**: **VContainer**. 직접 만든 Bootstrap은 쓰지 않는다.
- **원본은 기능 동결**: 리팩터링이 끝날 때까지 `APC_proto`는 버그 수정만(팀원 포함). 원본에서 고친 버그는 새 프로젝트에도 반영한다(R 공통 규칙).
- **범위**: ①~⑪ 전부.
- **기존 세이브**: 출시 전이라 원본 세이브는 읽지 않는다. 새 프로젝트 세이브는 버전 1부터 시작하고, 그 뒤로는 마이그레이션(R8)으로만 바꾼다.
- **문서 위치**: 이 파일은 원본 `Assets/Document/`에 쓰고, R0에서 새 프로젝트로 옮긴다.

### 3. 작업 방식
- 원본 CL 5절 규칙을 그대로 따른다(한국어 · 항목마다 커밋 · MCP Play 테스트 · 문서 갱신 · push는 지시할 때만 · 덮어쓰기 금지 메뉴).
- **동작이 바뀌면 실패**: 항목이 끝날 때마다 [회귀 기준](#4-회귀-기준)의 해당 줄을 다시 확인하고, 결과를 메모에 남긴다. 숫자가 바뀌면 원인을 찾기 전에는 체크하지 않는다.
- **커밋 금지 (R0-2)**: 추적 안 된 것은 `.gitignore`가 막는다(엑셀 · docx · `_Recovery` · `screenshot-*` · `~$`). 이미 추적 중이라 손으로 빼야 하는 것: `ProjectSettings/{ProjectSettings,GraphicsSettings,TimeManager,EditorColors,ExternalDependencyManagerResolverSettings}.asset` · `Assets/Settings/{Mobile_RPAsset,UniversalRenderPipelineGlobalSettings}.asset` · `Assets/Data/AlbaMessageTable.asset` · `Assets/Scripts/Data/Generated/*Dto.cs` · `Assets/Plugins/Android/gradleTemplate.properties` · `Assets/Art/Temp/ui_rounded_frame.png.meta` · `.claude/settings.json` · `.vscode/settings.json` · FolderColor · `PerformanceTestRun*` 삭제. 커밋 전 `git checkout -- "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset"`, 파일은 하나씩 `git add`. 리팩터링으로 꼭 바꿔야 하는 설정 파일은 그 항목 메모에 이유를 적고 넣는다
- **한 항목 = 한 종류의 변경**: 구조를 바꾸는 커밋에 기능 수정 · 밸런스 수정을 섞지 않는다.
- **구조는 실제로 바꾼다 (2026-12-18 사용자)**: 옛 구조를 감싸기만 · 그대로 두는 선택(껍데기 추가 · 다리 유지 · "남김")은 묻지 않고 구조가 달라지는 쪽으로 간다. 예전에 그렇게 남긴 것도 다시 고친다. 게임 동작은 그대로 유지
- **원본 버그 반영**: 원본에 버그 수정 커밋이 생기면 새 프로젝트에 `cherry-pick`(R0-1에서 git 이력을 유지하는 이유). 리팩터링으로 파일이 갈라져 충돌하면 손으로 옮기고 메모에 원본 커밋 해시를 적는다.
- **Unity 에디터 한 개만**: MCP는 한 에디터에만 붙는다. 원본과 새 프로젝트를 동시에 열지 않는다.
- **토큰 절약**: 항목마다 그 항목이 건드리는 파일만 읽는다. 바꾸지 않는 폴더(Art · Shaders · 플러그인)는 읽지 않는다.

### 4. 회귀 기준
R0-3에서 원본으로 값을 재고 여기 적는다. 각 마일스톤 끝에 다시 잰다. **2027-01-01: G1 ~ G6은 옛 `Game`(레벨 15 · 벨트 · 공과금) 기준이라 R16 뒤에는 다시 잴 수 없다 — 기록으로 남긴다.** R16은 `NewGame`의 화면 훑기 · 단추 누르기 · 물류 흐름을 떼기 전후로 비교했다.

| # | 확인 | 원본 값 (R0-3) |
|---|---|---|
| G1 | 새 게임 → 튜토리얼 18단계 끝까지 막힘 없음 | 원본 값 없음. 사본(R9 끝) 통과 — 사용자 2026-12-22 |
| G2 | 디버그 [최종 형태] Lv.15 — 놓인 오브젝트 수 · 알바 수 · 에디터 평균 프레임 | 328개 · 52명(로그) · 선반 265 · MeshRenderer 40,392 · 길 없음 경고 2번 = M56-14와 같음. 프레임(4배속 90초 뒤 1배속 평균): M56-14 10.8ms · 사본 **16.9ms**(캡 끔 · Unity 창 포커스 없음). 사본은 PlayerPrefs가 새것이라 `FrameLimit` 기본 30fps 캡(33ms)이 걸림 — 잴 때 `Application.targetFrameRate = -1`(저장 안 함). 포커스 있는 값은 아직. **최종(2026-12-22, R10 뒤)**: 로그 글자까지 같음 · 벽 따라 옮김 18줄 같음 · 오브젝트 330 · 길 없음 경고 1번 · 평균 **14.73ms**(p99 28.4 · 드로우콜 331, 캡 끔 · 포커스 없음) |
| G3 | 첫 상차 1회 보상 금액 · 레벨 1 → 2 걸리는 상자 수 | 레벨 = 번 돈 누계 `EarnedFor`: Lv2 4,000 · 3 8,000 · 4 17,000 · 5 27,000 · 6 40,500 · 7 57,500 · 8 81,500 · 9 108,500 · 10 145,000 · 11 187,500 · 12 242,500 · 13 306,500 · 14 387,000 · 15 474,500. 첫 상차 금액은 G1 때 잰다 |
| G4 | `PriceOf` 값 표 (하차 · 상차 · 선반 · 지게차 · 상차 트럭, 1 ~ 10번째) | [Fixtures/price_of.csv](../Tests/Fixtures/price_of.csv) — 오브젝트 37종. 상차 트럭은 `PriceOf` 밖(업그레이드 표) |
| G5 | 저장 → 다시 불러오기 → 같은 오브젝트 · 돈 · 레벨 · 알바 · 벨트 | 통과: [최종 형태] + 4배속 90초 뒤 저장 → 씬 다시 열기 → 오브젝트 330(종류별 같음) · 돈 0 · Lv.15 XP 474,500 · 알바 39 · 벨트 6 같음. 세이브 v11 [Fixtures/save_final_form.json](../Tests/Fixtures/save_final_form.json)(uid 지움). 다시 열 때 DOTween "destroyed Transform" 경고 4번. **최종(2026-12-22, R10 뒤)**: 같은 절차(벨트 3줄 지우고 저장 → 씬 다시 불러오기) → 오브젝트 330 · 20종 수 · 돈 0 · Lv.15 XP 474,500 · 알바 52(`StaffService.Workers`) · 벨트 6 · 지점 0 같음, 경고 0, 플레이어 사장실 (24, −3). 주의: 에디터 Play 중 `LoadScene`은 Play 시작 때 씬 값을 쓰므로 `loadOnStart`를 `sceneLoaded`에서 켜야 불러온다 |
| G6 | 오프라인 보상 (1시간 · 8시간) 금액 | G5와 같은 상태, 1.Local: 1시간 = 50,306 − 월급 27,240 − 공과금 9,447 = **13,619** · 8시간(인정 5시간) = 251,533 − 136,200 − 47,234 = **68,099** |
| G7 | 기기 측정 — 대상 기기 · 평균 fps · 1% low · GC/프레임 · 드로우콜 | |

### 5. 진행 순서

```
R0 복사 · 기준선 ─▶ R1 테스트 · 순수 규칙 ─▶ R2 VContainer ─▶ R3 등록소 ─▶ R4 공간 · 기능 분리
                                                                               │
      ┌────────────────────────────────────────────────────────────────────────┘
      ▼
R5 asmdef 층 ─▶ R6 큰 클래스 분할 ─▶ R7 튜토리얼 데이터 ─▶ R8 세이브 마이그레이션
                                                                  │
      ┌───────────────────────────────────────────────────────────┘
      ▼
R9 저사양 (상자 · 틱) ─▶ R10 글자 · 로그 ─▶ R11 원격 콘텐츠 ─▶ R12 정리 ─▶ R13 출시 점검
```

#### 이 순서인 이유
- **테스트가 먼저**(R1): 돈이 걸린 계산을 테스트로 묶어 두어야 뒤의 구조 변경이 값을 바꿨는지 바로 안다.
- **주입이 asmdef보다 먼저**(R2 → R5): 지금은 `Instance` · `Find`로 폴더끼리 서로 잡고 있어, asmdef를 먼저 나누면 순환 참조로 컴파일이 안 된다. 주입으로 의존을 한 방향으로 만든 뒤 나눈다.
- **등록소 · 공간 분리가 클래스 분할보다 먼저**(R3 · R4 → R6): `StaffWorker` 등이 모듈 · 칸에 묻는 코드가 먼저 정리돼야 나눌 경계가 보인다.
- **저사양은 구조가 선 뒤**(R9): 상자 데이터화는 벨트 · 선반 · 운반을 다 건드린다. 주입 · 등록소 위에서 해야 한 번에 끝난다.
- **정리는 마지막**(R12): 중간에 지우면 아직 필요한 에셋을 지울 수 있다.

### 6. 확인 필요
1. 새 프로젝트 폴더 이름 · 위치, 새 GitHub 저장소를 만들지(원본 이력 유지는 `확정` 쪽으로 둠)
2. 번들 ID · 앱 이름 — 원본과 같으면 기기에 설치된 원본 테스트 빌드를 덮어쓴다
3. 원격 설정(R11)을 Firebase Remote Config로 할지 뒤끝 차트로 할지
4. 팀원 참여 범위 (어떤 R을 맡는지)
5. 저사양 기준 기기 모델 · 목표 fps (G7)
6. `Assets/Lab` · `Assets/Skripts/Test.cs`를 아직 쓰는지 (`UI/ModulePanel`은 R6-4에서 삭제, 사용자 2026-12-21)
7. R12 · R13의 회귀 기준을 `NewGame` 것으로 새로 정할지 (4절의 G1 ~ G6은 옛 `Game` 기준이라 다시 못 잼)
8. R14-6 · R15-4(원본과의 A/B · 사람 손)를 닫을지 — 비교할 옛 씬을 R16에서 지움
9. R16에서 나온 나머지 정할 것 — [옛게임_정리보고서_0102.html](옛게임_정리보고서_0102.html)의 "정할 것 12가지"(8번도 그 안에 있음)

---

## 진행 현황

| 마일스톤 | 항목 | 끝남 |
|---|---|---|
| R0 복사 · 기준선 | 4 | 3 |
| R1 테스트 · 순수 규칙 | 3 | 3 |
| R2 VContainer 주입 ① | 6 | 6 |
| R3 등록소 · 기능 컴포넌트 ② | 3 | 3 |
| R4 공간 · 기능 분리 ③ | 4 | 4 |
| R5 asmdef 층 ⑥ | 2 | 2 |
| R6 큰 클래스 분할 ④ | 4 | 4 |
| R7 튜토리얼 데이터 ⑤ | 3 | 3 |
| R8 세이브 마이그레이션 ⑩ | 3 | 3 |
| R9 저사양 ⑦⑧ | 5 | 5 |
| R10 글자 · 로그 ⑨ | 2 | 2 |
| R11 원격 콘텐츠 ⑪ | 2 | 0 |
| R12 정리 | 5 | 0 |
| R13 출시 점검 | 3 | 0 |
| R14 원본 따라잡기 | 6 | 5 |
| R15 원본 따라잡기 2 (PR #85) | 4 | 3 |
| R16 작은 함정 · NewGame만 남기기 | 5 | 5 |
| **합계** | **64** | **51** |

---

## R0. 복사 · 기준선

- [x] **R0-1 프로젝트 복사** — 원본을 `git clone`으로 새 폴더에 받아 이력을 유지한다(원본 버그 수정을 `cherry-pick`하려고). `Library` · `Temp` · `Logs`는 복사하지 않는다. 새 원격 저장소를 연결하고 원본 원격은 `upstream`으로 둔다
  - 로컬 `git clone --no-hardlinks` + `git lfs pull`(11개). `upstream` = GitHub 원본. 무시 파일 중 옮길 것 없음(`.claude/settings.local.json` 뿐)
  - 남음: 새 원격 `origin` — 저장소를 사용자가 만들면 연결
- [x] **R0-2 열기 · 첫 Play** — 6000.3.26f1로 열어 컴파일 에러 0, MCP 연결, 새 게임 Play 확인. 커밋 금지 파일 목록(원본 CL 5절 · 메모)을 새 `.gitignore` · 규칙에 옮긴다
  - 컴파일 에러 0 · MCP 연결 · Play 에러 0. **바뀜**: `productName` `prototype` → `APC_refactor` — 원본과 같은 `LocalLow/DefaultCompany/prototype` 세이브 · PlayerPrefs를 공유해서 분리(번들 ID는 R13). 새 게임 Lv.1 · 현금 0 확인
  - `.gitignore`에 추적 안 된 금지 파일, 3절에 추적 중인 금지 파일 목록. 처음 열 때 `google-services-desktop.json.meta` GUID가 바뀌는데 커밋하지 않는다
- [ ] **R0-3 기준선 기록** — 원본에서 [회귀 기준](#4-회귀-기준) G1 ~ G7을 재서 표에 적는다. 세이브 JSON 1개 · `PriceOf` 표를 `Assets/Tests/Fixtures/`에 저장(R1 · R8 테스트 재료)
  - 진행 중: G2(개수) · G4 · G5 · G6 기록. 남음 = G1 튜토리얼 · G3 첫 상차 금액(사람 손), G2 포커스 있는 프레임, G7 기기(기준 기기는 나중에 · 사용자)
  - 원본 버그(벨트 · 세이브 실패)는 기록만 (2026-12-18 사용자). [최종 형태]를 세이브가 Lv.15인 상태에서 다시 누르면 에디터가 멈춘 것으로 보임(1번, 원인 확인 안 함) — 새 게임에서만 누른다
  - **원본 버그 발견**: [최종 형태] 뒤 저장이 `MissingReferenceException`(`GameSave.CaptureBelts` — 벨트 9줄 중 3줄의 시작 하차 팔레트가 지워짐, z −12/−24/−36). 세이브 통째로 실패. 측정은 그 3줄을 지우고 진행
- [x] **R0-4 문서 · 규칙 옮기기** — GDD · Wiki · TechStack · 이 CL을 새 프로젝트로, `CLAUDE.md`에 "기획 동결 · 동작 동일이 기준" 한 줄. 원본 CL은 마지막 상태로 닫는다(인수인계에 "리팩터링 프로젝트로 이동")
  - 문서는 clone에 이미 있음(GDD · Wiki · TechStack · 원본 CL). 사본 `CLAUDE.md`: 제목 · "기획 동결 · 동작 동일" · 매번 고치는 문서 = 이 CL. 원본 · 사본 `CheckList.md` 맨 위에 (135) "기능 동결 · 리팩터링 프로젝트로 이동"

**완료 확인**: 새 프로젝트가 원본과 같은 G1 ~ G6 값을 낸다.

## R1. 테스트 기반 · 순수 규칙 추출 (⑥ 일부)

- [x] **R1-1 Test Framework** — `com.unity.test-framework` EditMode 어셈블리 `APC.Tests`. CI 없이 에디터 Test Runner로 돌린다
  - `test-framework` 1.6.0을 `manifest.json` 직접 의존으로(이미 깔려 있던 버전). `Assets/Tests/EditMode/APC.Tests.asmdef` + `FixtureTests` 2개(기준선 파일 읽기) 통과. 게임 코드 안 바뀜 — Play 생략
- [x] **R1-2 순수 규칙 추출** — Unity를 쓰지 않는 계산만 `APC.Rules` asmdef로 옮긴다: `PriceOf` 공식, 오프라인 보상(`OfflineFormula`), 주문 수량 · 가중치(`StockBalancer`), 레벨 · XP 표 읽기. 원본 클래스는 이 함수를 부르기만 한다
  - `Assets/Scripts/Rules/APC.Rules.asmdef`(엔진 참조 없음): `Pricing.NextPrice` · `WeightedPick.Pick` · `LevelTable.EarnedFor` 새로, `OfflineFormula.cs`는 파일째 옮김(GUID · 네임스페이스 그대로). `ObjectInventory.PriceOf` · `StockBalancer.PickByWeight` · `LevelProgress.EarnedFor`는 부르기만
  - 확인: 옛 `Mathf` 식과 9만 3,808경우 같음(처음엔 float 자르기 빠져 5,392경우 1 차이 → 고침). Play: 가격 = price_of.csv p1, 색 4,000번 40/30/20/10% 비율, 오프라인 G6 13,619, 에러 0. 주문 수량(`StockBalancer`의 연속 3대 제한 · 적재)은 상태 · `CompanyDefinition`에 묶여 그대로 둠
  - **다시 고침 (2026-12-21)**: 확인해 보니 `StockBalancer`의 연속 3대 제한 · 하차 적재는 원본 `3144dd22`(2026-11-24)부터 부르는 곳 없는 죽은 코드 → `StockBalancer` 삭제, `OrderService`가 `Rules.WeightedPick` 직접. EditMode 8/8 통과
- [x] **R1-3 첫 테스트** — G3 · G4 · G6 값을 테스트로. 세이브 JSON 왕복(직렬화 → 역직렬화 같은 값) 1개
  - `Tests/EditMode/RulesTests.cs` 6개: G4 실제 `ObjectCatalog` × `Pricing` = price_of.csv(37종 × 10) · 무료/고정값 · G3 `SiteLayout.asset` 레벨 표 15개 · G6 오프라인 공식(상한 · 되돌린 시계 · 최소 0 · 내림/올림) · `WeightedPick` 경계 · 세이브 JSON 왕복(v11 · 알바 39)
  - 게임 형은 Assembly-CSharp라 이름 + 리플렉션으로 읽음(R5에서 직접 참조로). G6 원본 금액은 그때 알바 상태라 다시 못 만들어 손계산 값으로 공식만 확인

**완료 확인**: 테스트 전부 통과, G1 · G2 변화 없음.
- 결과 (2026-12-18): EditMode 8/8 통과 · G2 [최종 형태] 328개 · 52명 · 에러 0 = 같음. G1 아직(사람 손)

## R2. VContainer 주입 (①)

> 대상: `static Instance` 23개, `Find*ObjectByType` 56곳, `Instantiate` 46곳.

- [x] **R2-1 설치 · 스코프** — VContainer(Unity 6 지원 버전) 설치. `ProjectLifetimeScope`(씬과 무관: 설정 SO · `ServerService` · 광고 · 지표) + `GameLifetimeScope`(Game 씬). TechStack 2절에 패키지 추가
  - `ProjectLifetimeScope`(`GameDatabase` 등록, 프리팹 ← `Assets/Settings/VContainerSettings.asset`, Preloaded) · `GameLifetimeScope`(`Game.unity` 맨 위, `GameManager` 등록). **바뀜**: `ProjectSettings.asset` preloaded 1줄 · `Game.unity`(스코프 오브젝트 + Unity 다시 저장으로 `vendingRange: 6`(코드 기본값) · 빈 프리팹 항목 정리)
  - Play: 부모 연결 · `GameDatabase`/`GameManager` 꺼냄 · 씬 다시 열어도 루트 1개 · 에러 0. VContainer가 새 `*LifetimeScope.cs`를 템플릿으로 덮어써서 `DisableScriptModifier` 켬
- [x] **R2-2 상태 서비스** — `Wallet` · `LevelProgress` · `PlayerUpgrades` · `ObjectInventory`를 `GameManager` 속성에서 컨테이너 등록으로. 받는 쪽은 `[Inject] void Construct(...)`. `GameManager`는 팝업 · 시간 상태만 남긴다
  - `GameLifetimeScope`가 4개를 `Lifetime.Scoped` 팩토리로 만들고(설정은 루트 `GameDatabase`) 씬이 닫힐 때 Dispose. `GameManager.Construct([Inject])`가 받아 속성에 둠 — `Earned → AddXp` 구독은 `Awake` 그대로, Dispose 4줄 삭제
  - **범위 조정**: 받는 쪽 140곳(약 50파일, 정적 도우미 · 런타임 생성 포함)은 지금 바꾸지 않고 `GameManager` 속성을 다리로 둠 → 각 클래스가 주입받게 되는 R2-3 ~ R2-5에서 옮기고, 다리 삭제는 R2 완료 확인에 넣는다. Play: 컨테이너 = `GameManager` 같은 객체 · 번 돈 → XP · 씬 다시 열면 옛 객체 Dispose · G2 328 · 52 · G5 같음 · 에러 0
- [x] **R2-3 씬 서비스** — `SiteGrid` · `Warehouse` · `OrderService` · `ContractService` · `StaffService` · `InboundQueue` · `TruckPool` · `CargoPool` 등 `Instance`를 하나씩 없앤다. 한 커밋에 서비스 2 ~ 4개, 커밋마다 G1 · G5
  - **방식 바뀜 (2026-12-18 사용자)**: "다리 먼저" — R2-3은 등록만, `Instance`는 다리로 두고 R2-4(생성) 뒤 R2-5에서 받는 쪽을 주입으로 바꾸며 지운다(런타임 생성 · static 함수가 R2-4 전에는 주입을 못 받아서)
  - `GameLifetimeScope`에 `RegisterComponentInHierarchy` 17개(`GameSave` 포함, 꺼진 UI 4개도 찾음). 등록만이라 한 커밋. Play: 17/17 컨테이너 = `Instance` 같은 객체 · G2 328 · 52 · G5 같음 · 에러 0. `OfflineRewardService` · `StartSequence`(스스로 생김)는 R2-4
- [x] **R2-4 런타임 생성** — 풀 · 배치 · 알바 생성을 `IObjectResolver.Instantiate` 또는 팩토리로. 풀은 만들 때 한 번만 주입
  - `Core/Spawn.cs`: `Object.Instantiate` 그대로 만든 뒤 컨테이너가 있으면 `InjectGameObject`(Unity 순서 유지 — Awake 뒤 주입, VContainer `Instantiate`는 프리팹을 잠깐 끄는 방식이라 안 씀). 게임 코드 43곳 교체(메시 복사 1곳 제외), `OfflineRewardService` 생성은 `Spawn.Inject`. 풀(`CargoPool` · `TruckPool` · `CashFlyEffect`)은 만들 때만 주입
  - `GameLifetimeScope` 빌드 콜백: `Spawn.Resolver` + 씬 루트 전부 주입. Play: G2 328 · 52 · G5 같음 · 에러 0. `ServerService`(DontDestroyOnLoad 자체 생성)는 루트 스코프 이동과 함께 R2-5
- [x] **R2-5 Find 제거** — 남은 `Find*ObjectByType`을 주입으로(예: 플레이어를 각자 찾던 `BeltGate` · `SiteWalls`). 에디터 · 디버그 도구는 예외로 두고 목록을 메모
  - **1차 (작은 서비스 9개)**: `SettingsPopup` · `CargoPool` · `CashFlyEffect` · `GameSave` · `BeltPlacer` · `InboundQueue` · `ContractService` · `StartSequence` · `OfflineRewardService`의 `Instance` 삭제. 받는 쪽 `[Inject]` 필드, `OutboundBay.Pay` · `TutorialGuide.BeltPlacing` static 해제, `GameSave.PlacementSaved(save, kind)` 인자로, `StorageOverflow.Attach`(AddComponent)는 `Spawn.Resolver?.Inject`, 디버그 메뉴는 `DebugServices`
  - **2차 (10개)**: `SiteGrid` · `PartService` · `StaffService` · `SiteExpansion` · `ContractPopup` · `Warehouse` · `CameraRig` · `OrderService` · `ObjectPlacer` · `TutorialGuide`의 `Instance` 삭제. 인스턴스 코드 약 280곳은 `scan.py apply`로 `[Inject]` 필드, `TutorialGuide` · `ObjectPlacer` · `ModulePanel` · `DebugMenu`의 private static 도우미는 인스턴스로. 정적 API는 서비스를 인자로: `PartService.InboundOpen(parts)` · `OutboundOpen` · `TutorialPhase` · `EstimateUtilityPerCycle(grid, staff)`, `Warehouse.LargeOpen(w)`, `SharedStorage.PickInboundItem(w)`, `StartSequence.ReleaseTutorial(parts)`, `LevelProgress.LevelUpNow(expansion)` · 지표 day는 생성자 `Func<int>`. `StaffService.SlotCount` · `HireLimit` · `CameraRig.HideWhenZoomedOut` · `TutorialGuide.Guiding`은 인스턴스로. `OutlinePasses`(렌더 콜백)는 `CameraRig`가 `GameZoomedOut` 값을 넣는다. `AddComponent`로 생기는 `StaffNav`(Awake에서 씀 → 꺼진 채 붙이고 격자 넘김) · `StaffDragger` · `StaffInfoSheet` · `ToastQueue` · `BakedShadows` · `DayLighting`은 만든 곳에서 주입
  - **3차**: `AdService`는 `ProjectLifetimeScope`가 만들어 등록(`AdService.Create`, 옛 지연 생성 · BeforeSceneLoad 생성 삭제 — 루트가 뜨는 첫 씬 스코프 Awake 때 생김), 받는 쪽 4파일 `[Inject]`, `AdMobProvider(owner)` 생성자로 메인 스레드 전달. `ServerService`는 `Instance`만 삭제, 정적 창구(`Server` · `IsOnline` · `LocalSave` · 이벤트)는 그대로 — 루트로 옮기려면 정적 `Metrics`(10여 곳)까지 바꿔야 해서 **확인 필요**. 자기만 쓰는 private 지연 싱글톤(`TruckPool` · `StaffDragger` · `ToastQueue` · `StaffInfoSheet` · `DecalBatch` · `ObserveOutlinePicker` · `StaffNav.Shared`)은 그대로. Play: G2 · G5 같음 · 재로드 뒤 광고 서비스 1개 · 에러 0
  - **4차 (`GameManager`)**: `GameManager.Instance` · `ResetStatics` · 두 개 검사 삭제, 다리 속성(`Wallet` · `Level` · `Upgrades` · `Objects`)은 private로 닫고 쓰던 9파일(`DebugMenu` · `GameSave` · `UpgradePanel` · `ObjectShopPanel` · `HirePanel` · `StaffService` · `TruckPickupZone` · `OutboundTruck` · `OutboundBay`)은 `[Inject]`로. 꺼질 때 `timeScale = 1`은 그대로(켜졌던 것만). `AdService`는 씬을 모르므로 `ShowStarted` · `ShowEnded` 이벤트 → `GameManager`가 받아 `OpenPopup` · `ClosePopup`(옛: 광고가 `GameManager.Instance` 호출). `ObserveOutlinePicker`(DontDestroyOnLoad)는 만들 때 · `sceneLoaded`마다 다시 주입. 정적 도우미는 인자로: `ConveyorBelt.BlockRects(path, width, …)`, `CargoPile`(일반 클래스 — 주입 못 받음)은 생성자 `Func<CarryConfig>`. Play: G2 328 · 52 · D 열림 · G5 같음 · 재로드 뒤 4배속 40초 에러 0 · 광고 서비스 1개 · 씬 오브젝트 `[Inject]` 필드 6303개 중 등록된 타입인데 null 0
  - **5차 (Find)**: 씬에 하나뿐인 것을 찾던 13곳 → 주입. `GameLifetimeScope`에 `PlayerMover` · `LevelUpBanner` · `SiteWalls` · `DayLighting`(없으면 null — `PartService`가 붙임) 등록, 받는 쪽 `BeltGate` · `SiteWalls` ×2 · `StartSequence` · `PiggyBankView` · `DebugMenu` ×2(플레이어), `BeltPlacer` · `ObjectPlacer`(레벨업 배너), `ObjectPlacer.Walls` · `BakedShadows`(벽). **남긴 Find (예외 목록)**: ① 타입 목록 질의 → R3-1 `Registry<T>`로: `StorageOverflow` · `BeltPlacer`(Interactor · ShelfModel) · `FacilityPanel`(RestSeat) · `GuideArrow`(StorageZone · TruckLoadZone) · `PlacementLabels` · `TutorialGuide`(Shelf · CameraModeButton · `T`) · `SiteExpansion`(PiggyBankView — 놓는 오브젝트라 옮겨지고 바뀜) ② 엔진 객체 훑기: `BakedShadows`(MeshRenderer · Light) · `BlobShadow` · `WallCutout` · `BeltPlacer`(Collider) · `CameraRig`(PaletteShade) ③ 등록 자체: `GameLifetimeScope.Scene<T>` ④ 편집 화면(주입 전): `CameraRig.PreviewInEditor` · `ModulePanel.SiteRect` ⑤ 에디터 · 디버그: `Editor/*` · `DebugMenu`(Footprints · Shelf) · `NavBenchmark` · `OptimizationProbe` · `RenderingProbe` · `MockAdProvider`. Play: G2 328 · 52 · G5 같음 · 4배속 30초 에러 0
  - **바뀜 (4차에서 찾음)**: 부모 · 자식 클래스에 같은 이름 `[Inject]` 필드가 있으면 VContainer 예외(`Duplicate injection found for field`) → 부모 것을 `protected`로 하고 자식 것 삭제(`CargoZone` ← `ShelfZone` · `StorageZone` · `TruckPickupZone`). 광고 재생 중 멈춤은 에디터에서 못 봄(실기기 확인 필요)
  - **바뀜**: 씬 서비스 등록 `RegisterInstance` → `Register<T>(_ => found)` — 서로 `[Inject]`로 가리키면 VContainer 순환 검사 예외로 컨테이너가 안 만들어졌다(첫 Play가 우연히 지나가 재로드에서 발견). Play: G2 328 · 52 · D 열림 · 하차 6 · 상차 10 정차 · G5 같음 · 재로드 뒤 4배속 30초 · 에러 0
  - **바뀜**: `OfflineRewardService`는 `GameLifetimeScope`가 만든다(`CreateFor`, 옛 AfterSceneLoad · sceneLoaded 생성 삭제, `GameManager` · `GameSave` 있는 씬만). 같은 씬 두 개 경고(`CargoPool` · `ContractService`)는 삭제 — 등록은 처음 찾은 것. Play: G2 328 · 52 · 하차 6칸 · 상차 10칸 정차 · G5 같음 · 오프라인 서비스 1개 · 에러 0
- [x] **R2-6 MCP 디버그 통로** — 에디터 · 개발 빌드에서만 컨테이너 조회(`DebugServices.Get<T>()`), 원본 CL의 MCP 테스트 팁을 이 방식으로 고쳐 적는다. 릴리즈 빌드에서는 빠짐
  - `Core/DebugServices.Get<T>()` = `Spawn.Resolver.TryResolve` (없으면 null). 쓰는 곳 `DebugMenu` · `OptimizationProbe` · `RenderingProbe` · `TycoonTest`. 팁 고침: `CheckList.md`(옛 CL) MCP 테스트 팁 · `TechStack` 4.4(꺼내기 예) · 5장(컴파일 직후 Play). **바뀜**: 릴리즈 빌드에서 빼지 않음 — 디버그 메뉴가 일반 빌드에서도 켜질 수 있어(`DebugMenu.releaseBuild`) 같이 컴파일돼야 한다 → R13 출시 정리에서 함께. 이번 R2-5 테스트 전부(G2 · G5 스냅숏)가 이 통로로 돌았다

**완료 확인**: `Instance`는 `GameManager`(필요하면)와 디버그 통로만, `GameManager`의 상태 서비스 다리 속성(`Wallet` · `Level` · `Upgrades` · `Objects`) 삭제(R2-2 범위 조정), G1 ~ G6 같음.
- 결과 (2026-12-18): `static Instance`는 게임 코드에 0(남은 건 자기만 쓰는 private 지연 싱글톤 `TruckPool` 등 — R2-5 3차 메모), 다리 속성 닫음. G2 328 · 52 · D 열림 같음 · G4 EditMode 8/8 통과 · G5 같음 · G6(픽스처 세이브 `save_final_form.json`): 1시간 순액 13,618(1.Local) · 13,619(2.ServerTime), 8시간 68,100 — 기준과 ±1(반올림). 수익 · 공과금 항목은 기준보다 366씩 적음 = 기준을 잰 상태에 저장 안 되는 끊긴 벨트 3줄이 있어 전기료가 더 붙었던 것(공과금은 수익으로 상쇄돼 순액 같음). **G1 · G3(사람 손 테스트)는 아직**

## R3. 등록소 · 기능 컴포넌트 (②)

- [x] **R3-1 `Registry<T>`** — 기능이 `OnEnable`에 등록 · `OnDisable`에 빠지는 목록 하나로 통일. static `All` · `Active` 목록 18개 파일을 이것으로(컨테이너에 등록해 주입)
  - `Core/Registry.cs`: `Registry<T>`(읽기 전용 목록, `GameLifetimeScope`에 열린 제네릭 `Register(typeof(Registry<>), Scoped)` — 씬이 닫히면 같이 사라져 `ResetStatics` 필요 없음) + `Registration<T>`(컴포넌트 쪽: 주입이 먼저면 `OnEnable`에, `AddComponent`처럼 늦으면 주입 때 들어감 → 옛 정적 목록과 순서 같음). 정적 질의 함수는 목록을 인자로(`ConveyorBelt.CountOnBelts(belts, …)` · `CanTakeBelt` · `HasBeltInto` · `CollectRemoval(belts, junctions, …)`, 컨테이너 없으면 빈 목록), `PlacedObject.CountPlaced` → 확장 `placedObjects.CountPlaced(id)`(`PlacedObjects`), 일반 클래스 `PlayerUpgrades` · `ObjectInventory`는 생성자로
  - **1차 (9종)**: `PlacedObject` · `ShelfSlot` · `WallDoor`(`Dirty` 플래그는 정적 그대로) · `WallFadeTarget` · `ObserveOutline` · `CashCollector` · `BeltJunction` · `InboundBay` · `ConveyorBelt`. `Warehouse.CountCarried` · `SharedStorage.ScanAllowance` · `BeltPlacer.ExitUsed`는 인스턴스로, `PartService.EstimateUtilityPerCycle`은 벨트 목록 인자 추가. Play: G2 328 · 52 · 작업대 9 · G5 같음 · 4배속 30초 에러 0 · 목록 개수 = 켜진 컴포넌트 수(9종 전부)
  - **2차 (7종)**: `OutboundBay`(`HasBayFor(bays, …)`) · `SharedStorage`(`HasSortTable(all)` · `HasSorted(all, …)` · `PickInboundItem(storages, bays, …)`, 내부 도우미는 인스턴스로, `PlacementLabels.Enter(storages)`) · `InteractionZone`(`FindAt(all, …)` · `AnyOverlap(all, …)`, 사각형 캐시는 목록이 바뀌면 다시) · `RestSeat` · `RestArea`(`AnyOpen(areas, seats)` · `Nearest` · `Current(areas)`) · `StaffWorker`(`CountRiding(all)`, 존 목록 캐시 `RefreshZoneLists(all)`) · `ForkliftYard` → 질의를 새 씬 서비스 `ForkliftYards`로(순서 맞바꾸기 = `Registry.Swap`). Play: G2 328 · 52 · G5 같음 · 4배속 40초 에러 0 · 목록 개수 = 켜진 컴포넌트 수(7종). **남음(3차)**: `Interactor.All` + 정적 집계 `CarriedIndex`, 상태 목록(`StorageRepair.BrokenList` · `RestTrash.Held` · `Billboard`)은 '켜진 목록'이 아니라 그대로 둘지 확인
  - **3차**: `Interactor` 목록 + `CarriedIndex` 정적 클래스 → 씬 서비스(`[Inject] CarriedIndex`: `Warehouse` · `SharedStorage` · `TruckPickupZone`, `HeldByPlayer`는 목록을 안 써 정적 그대로). `TruckPickupZone` · `TutorialGuide` · `BeltPlacer.PushPeopleOff`(옛 Find)도 `Registry<Interactor>`. Play: G2 328 · 52 · G5 같음(죽은 벨트 3줄 지운 뒤) · 4배속 40초 에러 0 · 목록 21 = 켜진 21
  - **남김**: 상태 목록(`StorageRepair` 고장 목록 · `RestTrash.Held` · `Billboard`)은 '켜진 목록'이 아니라 정적 그대로. 타입 훑기 Find(`StorageOverflow` · `GuideArrow` · `PlacementLabels` · `TutorialGuide` Shelf · CameraModeButton · `BeltPlacer` ShelfModel · `SiteExpansion` PiggyBankView)는 드문 UI 경로라 그대로, `FacilityPanel` RestSeat는 `InstanceID` 순서가 화면 번호라 그대로
  - **다시 고침 1 (2026-12-21, 남김 취소 — 사용자 규칙)**: 타입 훑기 Find → 등록소. `Shelf` · `ShelfModel` · `RestTrash` · `CameraModeButton` · `PiggyBankView` · `StorageOverflow`에 `Registration`, `GuideArrow`(존 2종) · `TutorialGuide.Find<T>`(존 = `Registry<InteractionZone>`, 나머지 = `Registry<T>`) · `SiteExpansion` 저금통 · `BeltPlacer` 선반 모델 · `StorageOverflow.DebugNearest` · `FacilityPanel` 휴게(`Registry<RestSeat>`를 InstanceID로 정렬 = 옛 화면 번호). `PlacementLabels` 정적 클래스 → 씬 서비스. Play: 등록소 수 = Find 수(선반 265 · 모델 265 · 넘침 316 · 버튼 1 · 저금통 1) · G2 같음 · 4배속 40초 에러 0. 휴게 쓰레기는 테스트 중 안 생겨 수 비교 못 함. 남은 Find = 에디터 미리보기 · 꺼진 것 포함 훑기(`PaletteShade`) · 렌더러/충돌체 전체 훑기(그림자 굽기 · 벨트 시설 자리)
  - **다시 고침 2 (2026-12-21)**: 정적 상태 목록 → 씬 서비스. `StorageRepair` 고장 목록 → `BrokenStorages` · `RestTrash` 손 · 풀 · `Carried` → `RestTrashCarry` · `Billboard` 밀기 목록 → `LabelSpread`. **고침**: 새 휴게 쓰레기가 `AddComponent`라 주입이 빠져 있었음(R3-1 `cashCollectors` 추가 뒤 주울 때 null 에러 날 상태) → 서비스가 주입. Play: G2 같음 · 밀기 목록 316 = 넘침 316 · 고장 1 → 고침 0 · 쓰레기 줍기 1 → 버리기 0 → 풀에서 다시 씀 · 4배속 35초 에러 0
  - 테스트 주의: 세이브는 Play 중 `GameSave.Delete()`로 지운다 — 파일만 지우면 서버(뒤끝 게스트) 세이브가 다시 내려와, 이미 최종 형태인 세이브 위에 [최종 형태]를 또 돌려 에디터가 몇 분 멈췄다
- [x] **R3-2 모듈 자식 찾기 제거** — `module.GetComponentInChildren<InboundBay / ForkliftYard / RoomFloor …>` 8곳을 등록소 질의로
  - **바뀜**: 등록소 질의 대신 `SiteModule` 속성(`Inbound` · `Outbound` · `Yard` · `Floor` · `HasBay`)으로 한곳에 모음 — 등록소는 켜진 것만 담는데 잠긴(Park) · 꺼진 모듈도 묻고(옛 `GetComponentInChildren(true)`), 하차 · 상차 칸 · 지게차 구역은 놓는 오브젝트라 런타임에 붙고 빠져 캐시도 못 함. 8곳: `SiteBackground` · `SiteExpansion` · `SiteWalls` ×2 · `ForkliftYard.Close(SiteModule)` · `ModulePanel` ×3
  - Play: G2 328 · 52 · 주차장 모듈 16 = 옛 방식 16 · 4배속 30초 에러 0
- [x] **R3-3 기능 컴포넌트** — 모듈 · 칸 수로 세던 규칙을 기능이 직접 갖게: 알바 자리(`StaffSeat { role, count }`), 종류별 최대 개수, 휴게 효과. `StaffService`는 "자리를 가진 것"만 센다
  - `Staff/StaffSeat { role, count }` + `Registry<StaffSeat>`, `StaffService.SlotCount` = 켜진 자리 합 (사용자 선택: 만들기). 프리팹 16개에 붙임(하차 · 상차 칸 · 선반 · 분류 작업대 + 옛 모듈 `Module_Lot*` · `Module_ShelfArea_*`), `LoadDock_Blue`는 Brown 변형이라 물려받음. 저장 때 빠진 옛 필드(`cashZone`)도 같이 지워짐
  - **남김**: 종류별 최대 개수는 이미 데이터(`ObjectCatalog.maxCount` · `maxPerLevel`, M46-10), 휴게 효과는 R4 이후로. 다른 프리팹이 SaveAssets로 다시 써진 것(옛 필드 정리)은 되돌림
  - Play: 자리 하차/분류/보관/상차 = 6/9/265/10 = 옛 식 · 뽑기 한도 870 · G2 328 · 52 · G5 같음 · 4배속 35초 에러 0

**완료 확인**: `SiteModule`을 묻는 코드가 Site 폴더 밖에 없다(목표), G1 · G2 · G5 같음.

## R4. 공간 · 기능 분리 (③) + 월드 좌표 원칙

> 원칙 `확정` 후보: **진짜 데이터는 월드 좌표 · 크기(m)**, 그리드는 거기서 뽑은 검색용 색인. 나중에 자유 배치가 와도 색인만 바꾸면 되게.

- [x] **R4-1 `Area`** — `SiteModule`(27개 파일 · `ModuleKind` 43곳)의 공간 역할(바닥 · 벽 · 확장 · 사장실)을 `Area`로. 남은 모듈 이름을 정리(`ExpansionPad` · `SiteGrid` 옛 주석 포함)
  - `Site/Area`(월드 `Bounds` m · `Zone` · `IsOpenFloor` · `IsRoom` · `TryRoomRect` · `Content` · `Owns` · `Inbound`/`Outbound`/`Yard`/`Floor`/`HasBay`) + 씬 서비스 `Site/Areas`(`At(위치)` · `Find(id)` · `Of(놓인 것)` · `Open` · `All`, 함수 등록 — 순환 검사 피함). **바뀜**: 구역 종류가 데이터(`SiteLayout.ModulePlacement.zone`, 옛: id 앞글자 shortcut) · 놓기 판정 도우미(`ModuleAt` · `ModuleRect` · `ZoneOf` · `RoomRect` …)를 `ObjectPlacer`에서 `Area`로 · `GameSave` · `StaffNav`의 `FindModule` 복사본 삭제 · `SiteModule`은 칸 크기 · 종류만(R3-2 속성은 `Area`로)
  - 옮긴 곳: `ObjectPlacer` 4파일 · `GameSave` · `StaffNav` · `ConveyorBelt.Touches(Area)` · `OutboundBay` · `SharedStorage` · `RoomSign` · `ForkliftYard.Close(Area)` · Site 안(`SiteWalls` · `SiteBackground` · `SiteExpansion`) · `ModulePanel`. 남은 `SiteModule`: `ModulePanel`(배치 화면) · `DebugMenu` · `SiteLayout` 데이터 · 에디터 도구. 이름 정리(`ExpansionPad` 등)는 안 함
  - Play: G2 328 · 9 · 52 같음 · 열린 공간 98 구역 = 옛 규칙 0 차이 · 주차장 16 = 옛 16 · 세이브 → 다시 열기 330 = 330 · 4배속 35초 에러 0
- [x] **R4-2 놓기 규칙 데이터화** — `ObjectDefinition`에 허용 구역 · 벽 붙기(왼쪽 · 오른쪽) · 몸체 크기(m). 코드 분기(하차는 왼쪽 벽 등)를 이 값 읽기로
  - 허용 구역(`zones`) · 벽 붙기(`mount`)는 이미 데이터. **바뀜**: 몸체 `size`(0.5m 칸 수) → `body`(m, 칸 수는 `Cells` 색인) · 프리팹 훑기(`BeltAligned`) → `snap`(m) · `Shelf`/`SortColorCells`/벽 오브젝트 고르기 → `walk`(`BodyWalk`) · "구역 = Rest면 방 벽 안" → `SiteLayout.insideWalls`(`Area.InsideWalls`). 값은 옛 규칙 그대로 에셋에 채움(37종: snap 1 = Unload · SortStation, Colliders = 선반 4 · SortStation, Over = 하차 · 상차 5)
  - Play: G2 328 · 9 · 52 같음 · 세이브 → 다시 열기 330 = 330 · 4배속 35초 에러 0
- [x] **R4-3 `IPlacementSpace`** — 겹침 · 놓기 검사를 인터페이스 하나로(구현 = 지금 0.5m 칸). `ObjectPlacer` · `BeltGate` · `ConveyorBelt` · `StaffWorker`가 칸 집합을 직접 묻지 않게
  - `Site/IPlacementSpace`(`IsOpen` · `IsWalkable` · `OpenRects` · `Body` · `BodyOf` · `BodyOverlapping` · `OverlapsBelt`, 월드 m) + 구현 `Site/GridPlacementSpace`(모듈 칸 · body 사각형 · 1m 벨트 칸), 함수 등록. **바뀜**: `ObjectPlacer`의 몸체 · 겹침 · 벨트 칸 코드를 옮김, `BeltPlacer`의 열린 칸 복사본(`HashSet<Vector2Int>`) 삭제 → `IsOpen` · `OpenRects`, `StaffWorker` 서는 자리 검사 → `IsWalkable`. `BeltGate` · `ConveyorBelt`는 칸 집합을 묻지 않아 그대로. 알바 A* 격자(`NavGrid`)는 길찾기 층이라 범위 밖
  - Play: G2 328 · 9 · 52 같음 · 열린 바닥 100칸 · 세이브 → 다시 열기 330 = 330 · 4배속 35초 에러 0. 벨트 놓기 화면(`BeltPlacer`)은 손으로 안 눌러 봄
- [x] **R4-4 좌표 점검** — 세이브 · 배치 · 튜토리얼 `HintRect`가 월드 좌표만 쓰는지 확인, 칸 번호를 저장하는 곳이 있으면 바꿈
  - 점검: 벨트 · 합류 지점 · 튜토리얼 `HintRect` = 월드. 모듈 자리 = 칸 번호(`ModuleDto.col · row`, 서버 스키마 생성 파일 — 그대로), 놓인 오브젝트 = 모듈 Content 기준 → **월드로 바꿈 (사용자 선택: 지금 바꾸기)**
  - `PlacedObjectDto.world`(새 세이브 true) — 옛 세이브는 Content 기준으로 읽음. `modules`는 JSON 글자 칼럼 하나라 서버 스키마 안 바뀜. 불러올 때 오브젝트 전에 `NotifyMoved()` 한 번 더(방 바깥 벽 1m 옮김이 끝나야 월드 → Content 변환이 맞음)
  - Play: 저장 → 불러오기 오브젝트 330개 월드 자리 · 회전 같음(옮겨진 방 1개 포함) · 4배속 30초 에러 0. **옛 세이브 읽기는 코드 그대로라 따로 안 돌림**

**완료 확인**: 칸 크기 값을 0.5 → 0.25m로 바꿔도 컴파일 · Play가 되는지 실험(되돌림), G1 · G2 · G5 같음.
- 결과 (2026-12-21): `ObjectDefinition.Cell` 0.25m — 컴파일 OK, [최종 형태] 오브젝트 328 · 분류 작업대 9 · 알바 52 · 에러 0, 벨트 9줄 → 8줄(격자가 촘촘해져 자리가 달라짐 — 예상한 차이) → 0.5로 되돌림. G2 · G5(R4-1 ~ 3마다 MCP) 같음. **G1(사람 손)은 아직**

## R5. asmdef 층 (⑥)

- [x] **R5-1 층 나누기** — `APC.Rules`(R1) · `APC.Data` · `APC.Game` · `APC.UI` · `APC.Services` · `APC.Debug` · `APC.Editor` + 기존 `APC.Navigation`. 의존은 UI → Game → Rules → Data 한 방향, Services는 Rules의 인터페이스 구현
  - asmdef: `Data/APC.Data` · `Core/APC.Game`(+ asmref: Site · Logistics · Staff · Orders · Economy · Contracts · Interaction · Characters · Cameras · Controls · Visuals · Offline) · `UI/APC.UI` · `Server/APC.Services`(+ asmref Ads) · `Debugging/APC.Debug` · `Editor/APC.Editor`(에디터 전용) · **`App/APC.App`(새 층: `ProjectLifetimeScope` · `GameLifetimeScope` — 모든 층을 아는 컴포지션 루트)** · `DOTween.Modules`(UI 모듈 확장 메서드용, Assembly-CSharp에서 꺼냄). Rules · Data는 서로 모름, Game → Rules · Data · Navigation
  - **바뀜**: 층 사이에서 쓰던 `internal` 3개 public(`StaffNav.NotifyObstacleChanged` · `ConveyorBelt.Width` · `StaffWorker.Warp`), `Spawn.Resolver` setter → `Bind` · `Unbind`, 테스트가 Data 형을 직접 참조(옛: Assembly-CSharp 리플렉션, R1-3 shortcut 닫음). UnityEvent에 남은 옛 어셈블리 이름(`CameraRig` 4곳)은 대상 객체로 찾아져 그대로
- [x] **R5-2 순환 끊기** — 남은 역참조는 이벤트(R3)나 인터페이스로. 끊은 곳을 메모(Wiki 1장 표 갱신)
  - Data: `CargoGridLayout` · `SiteModule`을 Data로(네임스페이스 `APC.Data`). Services: Rules 포트 `ISaveStore` · `IServerClock` · `IMetrics`(+ `MetricEvents`) · `IAds` — `ServerService` · `Metrics`는 정적 → 인스턴스(루트 등록, 옛 BeforeSceneLoad 자기 생성), `GameSave.Delete`·`PlacementSaved` 인스턴스로, 에디터 메뉴 `APC/Save/Delete Save`는 `Editor/SaveMenu`로
  - Game → UI: `Billboard` · `LabelSpread` · `FloatingNotice` · `CashFlyEffect` → Visuals(월드 표시) · Toast 줄 규칙 → `Core/Toasts`(화면 `ToastQueue`는 꺼내 보여 주기만) · 끝낸 안내 목록 · 안내 중 → `Core/TutorialProgress` · 알바 탭 → `Staff/StaffTaps`(시트 열기 · 카메라는 `StaffInfoSheet`) · `ContractPC` → `Contracts/IDeskScreen`(`Desk` enum도 여기) · 직무 이름 → `StaffRules.RoleName`. Game → Debug: `FrameLimit` → Core, `UiHitTest`는 Debug가 화면 영역을 등록(`AddArea`)
  - **바뀜(작은 동작 차이)**: 끝낸 열림 안내 목록이 씬 서비스라 [세이브 지우고 다시 시작]에서 비워짐(옛: 정적이라 남음). Toast · 정보 시트 화면은 `GameLifetimeScope`가 묶음(만드는 때는 그대로 처음 쓸 때). 세이브 없는 시험 씬은 `place` 지표 안 보냄

**완료 확인**: 층을 거꾸로 참조하면 컴파일 에러, 스크립트 1개 수정 시 컴파일 시간(전 · 후) 메모.
- 결과 (2026-12-21): Data → Game · Game → UI · Game → Services 탐침 파일 = CS0234 컴파일 에러. 컴파일(UI 스크립트 1개 수정, Tundra 빌드 · 도메인 리로드): 전 2.67 ~ 4.05s · 5.1s → 후 UI 1.74s(UI만 다시 컴파일) · Game 1.77s(Game + UI) · 5.3s. 리로드가 대부분이라 체감 차이는 작음. Play: G2 328 · 9 · 9줄 · 52 같음 · 세이브 → 다시 열기 330 · 벨트 6 · 선반 265 같음 · 끝낸 안내 21 복원 · Toast 화면 · 정보 시트 · 지표 로그 확인 · 4배속 35초 에러 0 · EditMode 8/8. **G1(사람 손)은 아직**

## R6. 큰 클래스 분할 (④)

- [x] **R6-1 `StaffWorker`(1,773줄)** — State 패턴: `Phase`(대기 · 이동 · 작업 · 주차 · 대기열 · 쉼)마다 상태 클래스, `StaffWorker`는 상태 전환 · 공용 부품(`Interactor` · `CarryStack` · 길찾기)만
  - `Staff/Worker/` 12파일. `StaffWorker` 592줄 = 판단(`Think`) · 전환 · 공용 동작. 상태 객체 `StaffState`(공유 싱글턴) 12개 — 옛 `Phase + 플래그(parking · toYard · goingToRest · queueing)` switch를 대신, `Released`로 옛 'ReleaseAll이 플래그만 끔' 그대로. 부품 = `StaffDuty`(근무 칸 · 열쇠 · 일급) · `StaffStress` · `StaffMover`(A*) · `StaffJob` + `StaffReservation` · `StaffTargeting` · `StaffWaitSpot` · `StaffRestVisit` · `StaffThinkBudget`
  - **바뀜**: 바깥 API `worker.GetRoleForPart` 등 → `worker.Duty.*`, `worker.Stress`(float) → `worker.Stress.Value` · `.Max` · `.Full` · `.RunawayRemaining`, `StaffWorker.CanHoldKey` → `StaffDuty`, 길 · 판단 측정값 → `StaffMover` · `StaffThinkBudget`. 옛 `IsRoleZone` · `CouldBeRoleZone`(같은 코드 둘) 하나로. `leaving` · `Dropping`이 Abort/ReleaseAll로 안 꺼지는 옛 규칙은 그대로 둠
  - 테스트: G2 328 · 9 · 9줄 · 52, 세이브 왕복(벨트 6 · 선반 265 · 알바 52 + 근무 칸 · 열쇠) 같음, 4배속 35초 에러 0, EditMode 8/8. 길 요청 · 길 없음 옛 876 · 508 ↔ 새 1080 · 697(같은 절차, 끝에 켜진 알바 1명 — 같은 양상, 난수 차)
- [x] **R6-2 `BeltPlacer`(1,730줄)** — 입력 · 미리보기 · 경로 검사 · 적용으로
  - `UI/Belt/` 8파일. `BeltPlacer` 343줄 = 열기 · 닫기 · 모드 · 버튼 · 철거 확인 창 · `DebugConnect`. 입력 `BeltPointer`, 부지 판정 `BeltSiteMap`(시설 사각형 · 존 · 출구 · 붙는 자리 `TryTap`), 그리던 줄 `BeltDraft`(점 · 끌어 그리기 · 판정, 안내 `BeltHint`), 길 찾기 `BeltRouter`, 바닥 그림 `BeltPreview`(열 때 만들고 닫을 때 Dispose), 설치 · 게이트 · 철거 `BeltBuilder`, 공용 값 · 선 계산 `BeltGeometry`
  - **바뀜**: 옛 `PointFree` = 부지 판정(`BeltSiteMap.PointFree(점, 예외 존 둘)`) + 그리던 줄 예외(`BeltDraft`가 붙는 칸을 얹음)로 나눔. 출구 검사는 그리던 줄 없이 부지만 봄(옛도 시작 전에만 불려 결과 같음). 씬 직렬화 필드 이름 · 바깥 API(`Begin` · `IsActive` · `DebugConnect`) 그대로
  - 테스트: G2 328 · 9 · 9줄 · 52, 세이브 왕복 벨트 6줄 꺾임 점까지 같음 · 선반 265, 4배속 35초 에러 0, EditMode 8/8. 끌어 그리기 고정 시험(출구 6개 × 앞 6m · 옆 4m · 되감기 · 취소 / 작업대로 L자 끌어 놓기 + 누르기 · 선택 취소) 옛 코드와 결과 글자까지 같음. 막힌 출구에서 끌기는 옛 · 새 모두 한 번에 약 1분(옛 그대로)
- [x] **R6-3 `ObjectPlacer`(partial 4파일)** — 입력 · 검사(R4-3 사용) · 적용 · 벽 처리로, partial이 아니라 클래스로
  - `UI/Objects/` 10파일, 가장 큰 것 `ObjectPlacer` 442줄 = 열기 · 닫기 · 카드 · 안내 · 화살표 · `BeginWith` · `Debug*`. 입력 `ObjectPointer`, 자리 판정 `ObjectRules`(몸체 · `CanPlaceAt` · 자리 찾기 · 벽 자리), 벽 겹침 `ObjectWallGeometry`, 벽 밀어내기 `ObjectWallPusher`, 동선 `ObjectRoutes`, 바뀐 목록 · 적용 · 되돌리기 `ObjectEdits`, 고르기 · 끌기 · 패널 버튼 `ObjectEditor`, 바닥 그림 `ObjectOverlay`(열 때 만들고 닫을 때 Dispose), [최종 형태] 채우기 `ObjectAutoFill`
  - **바뀜**: partial 삭제(4파일 → 클래스 10). `HasConflict` · `ConflictRect`가 정적 → `ObjectRules` 인스턴스, 벽 캐시도 인스턴스. 옛 `Apply` = `ObjectEdits.TryApply`(월드 · 저장) + 부르는 쪽 `Select(null)` · 안내로 나눔(옛은 `Select(null)`이 조금 앞 — 결과 같음). 씬 직렬화 필드 이름 · 바깥 API 그대로
  - 테스트: 초반 배치 고정 시험(선반 4 + 하차 꺼내기 · 회전 · 끌기 · 확인 연속 · 철거, 기존 6개 끌기 · 회전 · 확인/되돌리기) 옛 코드와 결과 글자까지 같음. [최종 형태] G2 328 · 9 · 9줄 · 52, 오브젝트 330개 자리 · 방향 옛과 같음, 벽 따라 옮김 로그 18줄 같음. 세이브 왕복 벨트 6줄 · 오브젝트 330 같음, 4배속 35초 에러 0, EditMode 8/8
- [x] **R6-4 모듈 잔재 UI** — `ModulePanel` · `ModuleCell`(6절 6번 답에 따라) 삭제 또는 이름 · 역할 정리
  - **삭제**(사용자 2026-12-21): 칸 지도 `ModulePanel`(partial 3파일 2,135줄) · `ModuleCell`(372줄). 모듈이 사장실(고정) 하나뿐이고 보관함도 늘 비어 옮기기 · 회전 · 보관함 · [적용]을 쓸 길이 없었다. 손짓 화살표는 `UI/TapHint`(정적)로
  - **바뀜** (GDD 4.4 · 4.3 확정): 모형 탁자 `배치` 탭(`Tab.Place`) = 누르면 창을 닫고 오브젝트 배치 화면(옛: 칸 지도 페이지 안 [오브젝트 배치] 버튼). 튜토리얼 잠금이면 `설비` 페이지를 보이고 `배치`만 눌림 + [배치] 탭 손짓. 오브젝트 배치 화면 [구역 배치] 버튼 삭제. 튜토리얼 E12 글자 `[적용]` → `[확인]`. 같이 지운 죽은 코드: `SiteGrid.Place` · `ReturnModuleToEmpty`, `SiteExpansion.Inventory` 외 3, `ForkliftYard.Close` · `ForkliftYards.Closing`, `StaffService.ReturnAllKeys`. Game 씬에서 `ModulePage` 2벌 · 확인창 · `ZoneButton` 삭제(오브젝트 139개, 빠진 스크립트 0)
  - 테스트: 모형 탁자 열기 = `PlaceTab · TruckTab · FacilityTab`(Lv.15 + `BeltTab`), [배치] 누르기 → 창 닫힘 · 배치 화면 열림. `Tab.Place` 잠금 → `설비`·`트럭` 못 누름 · 손짓이 [배치] 탭 위(9px). 컴퓨터 · 전화기 탭 그대로. G2 328 · 9 · 9줄 · 52, 4배속 35초 에러 0, EditMode 8/8. 사람 손 테스트 아직

**완료 확인**: 600줄 넘는 게임 클래스 없음(Editor · Debug 제외), G1 · G2 같음.

## R7. 튜토리얼 · 열림 안내 데이터화 (⑤)

- [x] **R7-1 단계 데이터** — 단계 = 한 줄(조건 · 강조 대상 · 글 · 완료 조건). `com.company.csvsystem`으로 CSV → SO, `튜토리얼_v2.xlsx`와 같은 순서
  - `TutorialStep.csv`(id · guide · brief · message · tab · target · targetArg · done · doneArg · place · spot · noSpotlight · `#memo`) → `TutorialStepTable`(가져올 때 검사: id 겹침 · spot 4개 · PlacedCount 인자), 묶음 = `guide`(첫 튜토리얼 `T`), `brief` = 해 본 뒤 짧은 단계. 엑셀 원본이 저장소에 없어 CSV가 원본
  - **바뀜**: `TutorialGuide.CreateSteps` · `PlaceStep` · `TruckStep` · 자리 상수 삭제 → `StepsOf(guide, brief, region)` · `FromRow`(단계 시작 = 탭 잠금 · `spot` 반짝임(없으면 끔) · `place`+`spot`이면 `HintRect` · 글 `{cash}` `{capacity}` `{boxes}`). UI 어셈블리는 CSV 패키지를 모르므로 `GameDatabase.TutorialSteps(guide, brief)`로 읽음
  - 테스트: Play 새 게임에서 18단계를 차례로 넘기며 글 · 탭 잠금 · HintId · HintRect · 반짝임 위치 · 크기 · 화살표 대상이 옛 코드 값과 같음(오류 0), EditMode 8/8
- [x] **R7-2 조건 · 행동 종류** — 코드는 종류만(예: 돈 ≥ N, 오브젝트 놓음, 존에 섬, UI 열림 · 강조, 카메라 이동). `TutorialGuide` · `.Unlock`(1,248줄)의 단계별 코드를 이 종류로
  - 열림 안내 단계 = `TutorialStep.csv`의 그 안내 줄(`guide` = E10 …, `brief` = 해 본 뒤 짧은 단계 E10 · E11 · E19). `Unlock.Steps` · `Short` → `Region`(지역 안내 E13 · E15 · E19) + `StepsOf(Id, SeenBefore, Region)`
  - **바뀜**: `TapStep` · `PaidStep` · `DeskStep` · `NewCellStep` · `ObjectTabStep` · `BuyPlaceStep` · `LoadStep` · `ShelfStep` 삭제 → `TutorialGuide.Steps.cs` 종류(`BuyPlace` 탭 빈칸 = 쉼 오브젝트면 [쉼], `@load` · `@shelf` = 지역 색 상차 · 선반, 글 `{region}` `{이/가}` `{을/를}` `{gains}`). 3파일 1,275 → 1,091줄
  - 테스트: 안내 20개 × 처음 · 짧은 단계 수 · 배치 오브젝트가 옛 코드와 같음, Play로 튜토리얼 → E02 · E20 · E04 · E05가 표대로(탭 잠금 · 화살표 · 배치 안내), E11 새 칸 반짝임 · E15 초록 사서 놓기 · E06 보관함 → [배치] 확인, 오류 0, EditMode 8/8
- [x] **R7-3 열림 안내 E02 ~ E22** — 같은 데이터 형식으로. 문구 표(GDD 18장 106 미정분)는 빈칸으로 둔다
  - `TutorialGuide.csv`(key · guide · keyBy · region · opened · owned · `#memo`) → `TutorialGuideTable`(가져올 때 조건 종류 검사). 조건 = `종류:인자`(예 `CashHire:12` · `Placed:Unload:2` · `Done:E12`), 종류 `TutorialCondition` · 읽기 `TutorialConditions.TryParse`(Data). 저장 키 `TutorialKey`(Fixed · PadStage · Stage · Level)
  - **바뀜**: `Unlock` = 표 줄에서(`UnlockOf` · `Conditions` · `Condition`). 벨트 안내 돈 ₩200은 CSV `CashAtLeast:200` `임시`. 문구는 빈칸으로 두지 않고 지금 글 그대로(빈칸이면 배너가 빈 글 = 동작이 바뀜) — 기획 문구가 오면 `TutorialStep.csv`만 고침
  - 테스트: 기준선 비교(R7-2 코드 stash) — 레벨 1 ~ 25 열한 가지 + 진행 키 · 시작 장 · 돈 0 여섯 가지 상태에서 21개 안내의 저장 키 · 열림 · 가짐이 옛 코드와 같음. Play 튜토리얼 → E02 · E04 · E05 · E20 차례 · 키 저장, EditMode 8/8. 선반 · 알바 · 분류 작업대가 있어야 참이 되는 조건(E03 · E06 · E07 · E15 ~ E17)은 거짓 쪽만 비교됨

**완료 확인**: 엑셀 단계 순서만 바꿔 다시 굽기 → 코드 수정 없이 반영, G1 같음.
- 결과 (2026-12-22): 순서 바꿔 다시 가져오기 통과 — `TutorialStep.csv`에서 T11 · T12 줄만 바꿔 가져오니 `TutorialSteps("T")` 순서가 바뀜(코드 수정 없음, 확인 뒤 되돌림). **G1(사람 손) 아직**

## R8. 세이브 마이그레이션 (⑩)

- [x] **R8-1 버전 1 고정** — 새 `SaveDto` 버전 = 1. 버전이 다르면 버리던 `GameSave` 로직(원본 `GameSave.cs:386`)을 마이그레이션 호출로
  - `SaveMigrations.Current = 1`, `GameSave.Version` 상수 삭제. `GameSave.Read` = `SaveMigrations.Migrate` → Current · Migrated는 읽고, TooOld는 옛처럼 백업 + 새로 시작. 개발 마지막 버전 11 = `PreRelease` → 1(모양 같음, 숫자만). 4 ~ 10은 길이 없어 새로 시작(옛과 같음)
  - 서버 세이브(Firebase · 뒤끝)도 로컬 JSON으로 받은 뒤 같은 `Read`를 지나므로 같은 경로
- [x] **R8-2 변환 사슬** — `ISaveMigration { from, to, Apply(json) }`을 차례로 적용. 미래 버전(앱보다 새 세이브)은 읽지 않고 알림
  - `ISaveMigration { From, To, Apply(JObject) }` — `user.version`에서 `From`이 맞는 단계를 차례로, 버전 숫자는 사슬이 고침. 결과 `SaveVersionCheck`(Current · Migrated · Future · TooOld). shortcut: 출시 버전이 11에 닿으면 `PreRelease`와 겹침 — R8-3 테스트가 막음
  - **바뀜**: Future = 읽지 않고 `futureSave`로 저장을 막음(새 게임으로 덮어쓰지 않음) + Toast `임시`(GDD 19 `확정`). 테스트: v11 픽스처를 로컬 세이브로 → 불러옴(Lv.15) · `CaptureUser.version` = 1, 버전 99 → 안 읽음 · `Save()`를 직접 불러도 · Play를 끝내도 파일 md5 같음. EditMode 8/8. 테스트 파일은 지움
- [x] **R8-3 픽스처 테스트** — 버전마다 세이브 파일 1개를 `Fixtures`에 넣고 "옛 파일 → 최신 → 값 비교" 테스트. 서버 세이브(Firebase · 뒤끝)도 같은 경로
  - `Assets/Tests/EditMode/SaveMigrationTests.cs`: v11(`save_final_form.json`) → Migrated · v1(`save_v1.json`, v11을 변환해 만듦) → Current, 둘 다 Lv.15 · XP 474,500 · 날 · 파트 · 안내 21 · 트럭 [50, 18] · 지게차 4 · 알바 39 · 모듈 98 · 오브젝트 330 · 벨트 6. 미래 버전(99)은 손대지 않음, 개발 4 · 10 · 버전 없음 = TooOld, `Current < DevFirst` 가드. 테스트 asmdef에 `Newtonsoft.Json.dll`
  - **바뀜**: `SaveMigrations.DevFirst` = 4 — 4 ~ 10은 앱보다 새 버전이 아니라 너무 옛것(테스트가 잡은 버그). shortcut: 출시 버전이 4에 닿기 전에 개발 버전 처리를 지움

**완료 확인**: 가짜 v1 → v2 변환(필드 이름 바꾸기)으로 실험 후 되돌림, G5 같음.
- 결과 (2026-12-22): 통과 — 가짜 v1 → v2(`user.padPaid` → `piggyPaid`)는 진짜 `Current`를 건드리지 않는 사슬 주입 테스트 `FakeV1ToV2_RenamesField`로 남김(되돌릴 것 없음). G5: v11 픽스처 불러오기 → v1로 저장(savedAt은 그대로 — 서버에 안 올라가게) → 다시 불러오기 = 오브젝트 330(종류별 같음) · 알바 39 · 벨트 6 · 돈 0 · Lv.15 · XP 474,500 같음, 오류 0. 테스트 세이브는 지움

## R9. 저사양 — 상자 · 틱 (⑦⑧)

- [x] **R9-1 상자 데이터** — 벨트 · 팔레트 · 선반 위 상자는 `struct` 배열(위치 · 종류 · 상태), 들고 있는 상자 · 연출 중인 상자만 `Cargo` GameObject. 바꾸는 경계를 Wiki에
  - 1부 끝(더미): `CargoInfo`(종류 · 상태 · 출처 · 미분류 · 집 · 내린 시각 · 꺼낸 곳) + `CargoPile` = `Entry[]`. 날아오는 중 · 꺼낸 상자 · 분류대 위 상자만 `Cargo`(Body), 착지하면 데이터로 돌아가고 풀에 반납. 꺼낼 때 풀에서 다시 만들어 `Become`. 진열대 숨은 칸(옛 `Packed`)도 같은 더미. `IBeltEnd.Wants` · `SharedStorage.CanAccept` 등은 `in CargoInfo`
  - **바뀜**(눈으로만): 분류대 위 상자는 재배치 때 튀지 않음 · 분류 펀치는 근사 · 진열대 숨은 상자는 맨 위 칸 자리
  - 2부 끝(벨트): `ConveyorBelt.Slot`(`CargoInfo` · 거리 · 내려앉는 시각 · Body). GameObject는 Start → 첫 칸 점프 중만, 끝에서 더미로 갈 때 · 철거 때 `Spawn`. `IBeltEnd.CanTakeFromBelt` · `ReceiveFromBelt(from, in CargoInfo)`, 지점 합류 차례는 줄로(`IsTurnOf(from)`). 손에 든 상자(`CarryStack`)는 GameObject 그대로(항목 정의대로). 경계는 Wiki `CargoPile` · `ConveyorBelt`
- [x] **R9-2 인스턴싱 렌더** — 종류별 `Graphics.RenderMeshInstanced`(색은 MaterialPropertyBlock 대신 인스턴스 데이터). 금 상자 · 모델 교체 포함
  - 더미 끝: `CargoRenderer`(VContainer `ILateTickable`) — 생김새는 풀 `Cargo` 하나를 (종류, 상태)마다 한 번 읽음(메시 · 서브메시 · 머티리얼 사본 `enableInstancing` · MPB는 묶음당 1개). 더미마다 묶음별 행렬 캐시, 버전 · 애니메이션 · `hasChanged`일 때만 다시 계산, 벽 컷은 `WallCutout.CutoutOf`. 할당 0B(정지 · 313더미 전체 재구성 모두), 1.34ms(약 2만 개)
  - Draw Calls 298 → 398(인스턴스 묶음 × 그림자 · 컷). 벨트: 꺾인 곳 방향대로 상자마다 TRS(`VisitWorld`), 멈춘 벨트는 다시 안 잼. 금 상자 · 모델 교체는 Look 캐시가 (품목, 상태)로 처리
- [x] **R9-3 벨트 이동 Job** — 벨트 위 상자 이동을 Burst Job으로(필요하면). 먼저 R9-1 · 2만으로 G7을 재고 판단
  - **판단 = 안 함** (2026-12-22): 벨트 위 상자가 데이터가 된 뒤 벨트 이동 몫 `Tick.ConveyorBelt` 평균 0.06ms · p99 0.50ms(Lv.15 벨트 6줄, 상자 2만 개 부하 중). Job 준비 비용이 더 큼. G7(기기)에서 벨트가 눈에 띄면 다시 본다
- [x] **R9-4 틱 매니저** — `Update` 51 · `LateUpdate` 26 중 게임 객체를 VContainer `ITickable` 또는 매니저 하나로. 알바 판단은 프레임마다 1/N명씩
  - `Core.Ticker`(VContainer `IPostTickable` · `IPostLateTickable`) + `IUpdate` · `ILateUpdate` + `TickSlot`. 옮김 = 게임 객체 21종(Wiki `Ticker` 목록). 조건부: `StorageRepair` = 고장 동안만, `InteractionZone` = 사람이 있는 동안만(`AlwaysUpdates` = 스캔 팔레트 · 금 존). 싱글턴 · UI는 그대로, 머리 위 표시는 R9-5
  - 알바 판단: 옛 방식(알바마다 `ThinkInterval` + 프레임당 `MaxThinksPerFrame` + 차례 큐)이 이미 프레임마다 일부만 판단하므로 간격 뜻은 유지(1/N로 바꾸면 반응 간격이 알바 수에 따라 달라져 동작이 바뀜). `StaffThinkBudget` 정적 → Game 스코프 하나
  - **바뀜**: Ticker는 모든 Update · LateUpdate 뒤(옛 Update끼리 순서는 정해져 있지 않았음). 고침: `BeltGate.Create` 주입(R2-5부터 게이트가 안 됐음). 테스트 `TickerTests` 4개, Lv.15 Play 오류 0 · 선반 0 → 20 · 수리 들고남 · 게이트 멈춤
- [x] **R9-5 빌보드 · 머리 위 UI** — `StressGauge` · `ForkliftWaitBubble` · `Billboard`를 한 시스템(또는 셰이더 빌보드)으로
  - `Visuals.Billboards`(씬 서비스, PostLateTick): 카메라 방향 한 번 → `Billboard` 337개를 돌림, 달라질 때만 transform에 씀, `LabelSpread.Tick` 한 번. `StressGauge` · `ForkliftWaitBubble`은 `Ticker` Late + `Billboards.Facing`. 코드로 붙이는 글자는 `Billboard.AddTo`(주입)
  - 셰이더 빌보드는 안 함: TMP 재질을 바꿔야 하고 글자 밀어내기(위치)는 어차피 CPU. **바뀜**: 글자가 카메라 이동 뒤에 돌아 한 프레임 늦던 것이 없어짐(옛 LateUpdate끼리 순서는 정해져 있지 않았음). 테스트: 337개 모두 등록 · 카메라를 봄, 게이지 7/7, 오류 0, EditMode 20/20

**완료 확인**: 상자 1만 개 측정(원본 CL 미결) · G2 · G7 전후 비교표, 기능 G1 · G5 같음.
- 결과 (2026-12-22, 같은 세션에서 R8 끝 `6b76683c` 코드로 되돌려 비교, 에디터 · 캡 끔 · 포커스 없음):

  | | R8 끝 | R9 끝 |
  |---|---|---|
  | G2 평상시 Lv.15 프레임 (10초 평균 · p99) | 12.52ms · 22.78 | **10.73ms** · 20.01 |
  | G2 Draw Calls · GC/프레임 | 254 · 15.7KB | 254 · 16.4KB |
  | 상자 약 2만 1천 개 부하 프레임 (상자 부하 메뉴) | 14.69ms | 14.39ms |
  | 부하 중 Cargo GameObject · MeshRenderer · Transform | 9,352 · 11,946 · 90,382 | **877** · 3,494 · 48,099 |
  | 부하 중 스크립트 (Behaviour · Late · Ticker · Billboards · CargoRenderer) | 5.49ms | 4.85ms |
  | 부하 중 Draw Calls · GC/프레임 | 295 · 17.9KB | 408 · 21.6KB |

  상자 1만 개 넘게(2만 1천) 통과. 에디터 프레임은 평상시 −14%, 상자 부하에선 −2%(에디터 렌더 · 대기가 대부분). Draw Calls · GC는 부하 때 늘어남 — 인스턴스 묶음 × 패스, G7에서 볼 것. G5: 세이브는 상자 내용을 저장하지 않아 R9가 닿지 않음 + `SaveMigrationTests` 통과. G1 · G7 = 아직(사람 손 · 기기). 앞의 R9-1 메모 25.90 → 22.90ms는 에디터가 느려진 세션 값(같은 세션 아님)이라 이 표가 기준

## R10. 글자 · 로그 (⑨)

- [x] **R10-1 숫자 표시** — 자주 바뀌는 숫자(돈 · 게이지 · 타이머)를 TMP `SetText("{0}", n)`로, R3 반응형 값이 바뀔 때만 갱신
  - 쉼표 숫자 · 시계는 새 `Core.NumberText`(`SetGrouped` · `SetClock`, 문자 버퍼 → `SetCharArray`, 테스트 `NumberTextTests` 18개), 쉼표 없는 수는 TMP `SetText("{0}/{1}", a, b)`. 바꾼 곳: 돈 HUD(`CashView` 굴리는 동안 같은 숫자면 안 고침) · 레벨 `₩a/₩b` · 시계 2곳(`PartClockView` · `PartDialHud` — `Remaining`은 매 프레임 바뀌는데 초 · 파트가 같으면 안 고침) · 선반 · 보관소 · 트럭 · 휴게 자리 개수 · 돈 팝업 · 발판 · 저금통 · 정산 카운트다운 · 주문 말풍선(색 형식 미리 만듦)
  - **바뀜**: `CargoRenderer` 묶음 배열 할당 제거(R9 후속, 0.45KB/프레임). 사용자 세이브 Lv.3 1배속 에디터: GC 14.68 → 13.77KB/프레임 · 할당 283 → 258회(대부분 에디터 몫), Play 루프 안 게임 할당 약 1.4 → 0.9KB. 남은 것: IMGUI 디버그 HUD 0.36 · Canvas 0.18 · `StorageZone` 0.15 · DOTween 0.09. 글자 모양 같음(`11,277` · `₩9,380/₩17,000` · `01:14` · `0/30`), EditMode 38/38
- [x] **R10-2 로그** — `Debug.Log` 172곳을 `[Conditional("APC_LOG")]` 래퍼로, 릴리즈 빌드 심볼에서 뺀다. 에러 로그는 지표(`Metrics`)로도 보냄
  - `APC.GameLog.Info` · `Warn`(APC.Data, `Conditional` = `UNITY_EDITOR` · `DEVELOPMENT_BUILD` · `APC_LOG` — 플레이어 설정 심볼을 안 고쳐도 개발 빌드엔 남음). 바꾼 곳 = 런타임 `Debug.Log` 36 · `LogWarning` 56(35파일). 남김: 에러 `LogError` 17 · `LogException` 5(릴리즈에도), 에디터 도구 63(`APC.Editor`). 172 → 지금 177은 R9까지 늘어난 것
  - 에러 → 지표: `App.ErrorReporter`(루트 엔트리 포인트, `Application.logMessageReceived`) → `MetricEvents.Error`(type · message 120자 · where 부른 곳). 세션당 20건 · 같은 글 1번. Play: `[Metrics] error type=Error message=… where=MCPDynamicCode:Execute ()`, 정보 로그는 에디터에 그대로. 릴리즈 빌드에서 빠지는지는 빌드로 확인 안 함(R12 빌드 크기 비교 때). EditMode 38/38

**완료 확인**: 개발 빌드 GC/프레임 전후 비교(G7).
- 결과 (2026-12-22): 기기(G7) 아직. 에디터(사용자 세이브 Lv.3 1배속): GC 14.68 → 13.77KB/프레임 · 할당 283 → 258회, Play 루프 안 게임 할당 약 1.4 → 0.9KB(R10-1 메모). 로그를 빼는 효과는 에디터에서 안 보임(`UNITY_EDITOR`라 남음) — 기기 릴리즈 빌드에서 잰다

## R11. 원격 콘텐츠 (⑪)

- [ ] **R11-1 원격 밸런스** — CSV 표 값을 원격 설정(6절 3번 답)으로 덮어쓰기. 받지 못하면 빌드에 든 값. 덮어쓸 수 있는 표 목록을 TechStack에
- [ ] **R11-2 Addressables** — 큰 모델 · 시즌 콘텐츠 · `Resources` 큰 파일을 그룹으로. 처음엔 로컬 그룹만, 원격 서버는 출시 계획이 정해지면

**완료 확인**: 원격 값 1개 바꿔 재시작 → 반영, 오프라인 시작 → 기본값.

## R12. 정리 (복사 찌꺼기)

- [ ] **R12-1 에셋** — 안 쓰는 에셋 찾기(의존 검사) → `Art/Temp` · `_Recovery` · `Lab` · `Skripts` · 옛 모듈 프리팹 · `PerformanceTestRun` 리소스 등. 지우기 전 목록을 사용자에게 확인
  - R16에서 먼저 한 것: 옛 복구 씬 2개 · `Lab`의 씬 4개 · 스크립트가 없어진 옛 모듈 프리팹 등 42개. 안 쓰지만 안 깨져서 남긴 옛 설정 파일은 [ConfigGuide](ConfigGuide.md) 6장에 목록, 옛 모델 · 소리 · 재질은 그대로(사용자)
- [ ] **R12-2 `Resources`** — 참조와 상관없이 빌드에 들어가므로 꼭 필요한 것만 남기고 나머지는 Addressables(R11-2) 또는 직접 참조로
- [ ] **R12-3 패키지 · 설정** — 쓰지 않는 패키지 제거 후보: `com.unity.ai.navigation`(NavMesh 2026-11-26 삭제), `com.unity.multiplayer.center`. 플레이어 설정 · 품질 등급 점검
  - AI Navigation을 빼려면 먼저: asmdef 5개(App · Game · Debug · Editor · UI)의 참조, `NewGame.unity`(Surface · Modifier) · `PalletRack.prefab` · `Shelf.prefab`(Modifier)에 남은 컴포넌트 — 쓰는 코드는 없다
- [ ] **R12-4 프리팹 · 씬** — Missing Script, 직렬화만 남은 옛 필드, 쓰지 않는 컴포넌트 제거. 모듈을 다시 굽는 에디터 메뉴(`SiteBuilder` 표준 모듈 등) 삭제 또는 새 구조로
  - R16에서 먼저 한 것: `NewGame`의 없는 스크립트 0개 · 깨진 프리팹 삭제 · 모듈을 굽던 `SiteBuilder` 등 에디터 메뉴 삭제. 남은 것: 아무도 안 읽는 설정 칸(ConfigGuide 6장)
- [ ] **R12-5 디버그 도구** — `DebugMenu` · 성능 HUD · 벤치는 `APC.Debug` asmdef에서 개발 빌드만 포함

**완료 확인**: 릴리즈 빌드 크기 전후 비교, G1 ~ G7 같음.

## R13. 출시 점검

- [ ] **R13-1 저사양 기기 실측** — 6절 5번 기기에서 30분 플레이, G7 기록(발열 · 메모리 포함)
- [ ] **R13-2 세이브 왕복** — 설치 → 플레이 → 앱 업데이트(버전 +1 빌드) → 진행 유지, 서버 세이브 포함
- [ ] **R13-3 사람 손 테스트** — 사용자 · 팀원이 처음부터 센터 레벨 4까지. 원본과 다른 점 목록

**완료 확인**: R13 세 항목 통과 = 리팩터링 끝, 원본 저장소는 보관(archive).

## R14. 원본 따라잡기 (2026-12-24 사용자)

원본(APC_proto) `origin/main`을 사본에 **git merge**로 들인다 — 두 저장소는 `f887c089`에서 갈라진 같은 이력이라 merge 커밋이 동기화 지점이 되고, 다음 따라잡기는 다시 `git merge`(새 것만). 범위 = 전부(발표용 시안 · 전체 맵 프로토타입 · TA 시안 포함, 사용자). 원본 쪽 코드는 사본 규칙(VContainer 주입 · asmdef · 싱글턴 없음)으로 옮겨 심는다. 검증은 끝에 한 번(사용자).

| 따라잡은 원본 | 원본 날짜 | 사본 merge 커밋 | 비고 |
|---|---|---|---|
| `73b9edee` (기준점 `f887c089` 뒤 55커밋) | 2026-12-23 | `625e6c3a` (R14-1) → main `009b7e22` | `_Recovery/0.unity`(Unity 복구 파일)는 안 들임 |
| `5560c7a3` (PR #85 `ReportBuild`, 성 맵) | 2026-12-24 | `b3ec1547` (R15, 브랜치 `sync/proto-5560c7a3`) | 아래 R15 |

- [x] **R14-1 충돌 풀기** — 양쪽이 바꾼 46개(스크립트 36 · 문서 4 · 에셋 6). 사본에서 옮긴 · 나눈 파일(StaffWorker · BeltPlacer · ModulePanel · ObjectPlacer.*)은 원본 변경을 새 위치에 다시 넣음
  - 복사가 아니라 구조에 맞게: M58 직무(분류 알바 = 팔레트 → 작업대)는 `StaffTargeting.IsRoleZone`(종류) + `Wants`(작업대 유무)로, 하차 튜토리얼은 `TutorialStep.csv` T10~T13 + `TutorialDone` 4개로, 북 · 남 벽 · 레일 · 역 규칙은 `ObjectRules`로, 명찰 카드는 `Duty` · `Stress` API로. **바뀜**: `VfxPool` = 정적 MonoBehaviour → 씬 범위 주입 서비스(`ITickable`), `LandmarkSorter` = `Registry` + Ticker
  - 안 옮김: `ModulePanel`용 `ZoneSwapBlock` · `ZoneLabel`(R6-4에서 칸 지도 삭제) · `_Recovery/0.unity` · `GameVertical`(원본에서 삭제 → 빌드 메뉴도 뺌). Wiki는 R14-5에서 새로 씀
- [x] **R14-2 새 시스템 주입** — 원본 새 스크립트 63개(ClawMachine · Rail · Site/FullMap · TeamShow · CannonShow · VfxPool 등)의 싱글턴(`FullMap` · `TrainService` · `RailTrack` · `CapsuleMap` …)과 없어진 싱글턴 사용(`SiteGrid.Instance` · `GameManager.Instance` 등 약 250곳)을 주입으로. 새 폴더 asmref
  - 씬별 스코프 `FullMapLifetimeScope`(NewGame) · `TeamShowLifetimeScope`(NewGame_Teams) · `CapsuleLifetimeScope`(ToyLook_Test), Game은 `Prototypes.RegisterNone`(null) — 게임 코드는 `[Inject] FullMap`이 null인지로 가름. **바뀜**: 정적 `X.Instance` 분기 → 주입 null 검사 · 만들 때 값(LevelProgress 최대 레벨, ObjectInventory 상하차 수)
  - 게임 층 → UI 포트 `Site.IObjectPlacing` · `Rail.IRailDrawing` · `TutorialProgress.SkipAll`. `Rail.RailNetwork`(옛 RailStation 정적 목적지 · 운송 중 수), `RailTrack.Obstacles/Block`(옛 ObjectPlacer.RailBlock). 층 정리: `CargoBranch` → Data, `StorageGauge` · `UIShape` → Visuals, `VfxPool` 인스턴스(APC.Vfx)
- [x] **R14-3 컴파일 · 테스트** — 0 에러 · EditMode 전부 통과
  - batchmode 컴파일 0 오류 · EditMode 41/41 · 자가 점검 5개(VFX 풀 · 전체 맵 · 레일 · 글자 밀어내기 · 세이브 컬럼) 통과
  - 세이브 `SaveMigrations.Current` 2(원본 M58 개발 12 → 2, v1 · 개발 4 ~ 11 새로 시작 — 원본 결정 그대로). 상자 변형 재질 · 캡슐 재질 8개 GPU 인스턴싱, G4 기준값 = 원본 73b9edee 선반 값
- [x] **R14-4 씬** — `Game.unity` 자동 병합 확인. 원본 Game 씬 사본인 `NewGame` · `NewGame_Teams` · `Lab/ToyLook/ToyLook_Test`는 사본 Game 씬에서 다시 만들고 원본 차이를 옮김
  - **바뀜**: 다시 만들지 않고 원본 씬을 고침 — `moduleTab` → `placeTab`, 지운 ModulePage · 구역 버튼 삭제, 씬 뿌리에 `FullMapLifetimeScope` / `TeamShowLifetimeScope` / `CapsuleLifetimeScope`. 씬 GameManager의 DB(`GameDatabase_Full` 등)를 스코프가 등록(`GameLifetimeScope`), 시험 DB 3개에 튜토리얼 표 연결
  - `ObjectCatalog_Full` 옛 `size`(0.5m 칸) → `body`(m) · `snap` · `walk`(R4-2 규칙). `IObjectPlacing.PlaceAt(.., out why)` — 시작 세트 실패 이유를 로그에. TycoonTest: 원본에서 지운 RestTrashToast 프리팹 인스턴스 삭제 · 선택 패널에 [확인] 버튼 추가(원본도 없어 NRE)
  - 새 테스트 `SceneSmokeTests`(Explicit, Category `SceneSmoke`) — 씬 5개를 10초씩 Play, 에러 로그 0. 주의: Game 씬은 사용자 세이브를 덮으므로 백업 뒤 돌릴 것
- [x] **R14-5 문서** — CheckList · GDD · TechStack · Wiki 병합(원본 내용 + 사본 구조)
  - **바뀜**: Wiki를 어셈블리 층 기준으로 새로 씀(2026-12-24 사용자) — 1장 층 · 폴더 · 씬, **2장 주입**(컨테이너 2층 · 등록 종류 · 받는 법 · Registry/Ticker · 포트 · 프로토타입 씬 · 남은 정적), 3장 흐름(+ 3.0 씬 켜지는 순서 · 3.8 전체 맵), 4 ~ 12장 층별 항목(스크립트 422개 전부 · 빠졌던 107개 새로), 13장 테스트, 14장 자주 하는 작업(+ 씬 서비스 · 프로토타입 기능). 항목은 지금 코드만 — 변경 이력 · 날짜는 뺌. 4,125 → 2,902줄
  - TechStack 5.2b: 씬별 스코프 · 씬 DB 덮기, 2절 테스트 줄에 `SceneSmokeTests`. CheckList · GDD는 R14-1 병합 그대로(원본 쪽이 최신)
- [ ] **R14-6 검증** — 원본 `73b9edee` worktree와 A/B(최종 형태 · 세이브 왕복 · 새 씬), 사람 손 테스트. 끝나면 `main`에 합침
  - 자동 A/B 통과 (2026-12-24): 원본 worktree `D:\Git\APC_ab`(73b9edee)에서 임시 구동기로, 사본은 `FinalFormTests`(Explicit)로 — 둘 다 세이브 · PlayerPrefs를 비우고. Game = `328개 놓음(엑셀 자리 324) · 작업대 9(벨트 9) · 선반 265 4단계 · 지게차 4 · 알바 52` 글자까지 같음, NewGame = `하차 5 · 상차 5 · 적재함 8 · 알바 70 · 못 놓음 0` 같음. Game 저장 → 다시 열기 = 오브젝트 333(20종 수) · Lv.15 같음. 씬 연기 5/5 · EditMode 41/41
  - 찾아 고친 것: `RailNetwork` 생성자 주입이 `Warehouse.rail`과 순환(앞서 Game 씬을 돈 뒤에만 스코프 빌드 예외) → 함수 등록. `ObjectCatalog_Full` 하차 `snap` 1 → 0.5(전체 맵 하차는 팔레트가 없어 원본도 0.5m 정렬 — 하차 1개 못 놓던 차이)
  - 사람 손 테스트 아직. main 합침(사용자 허용: 컴파일 · 테스트 통과 뒤)

**완료 확인**: R14-6 통과, 표에 merge 커밋 기록.

### R15. 원본 따라잡기 2 — PR #85 성 맵 (2026-12-24)

원본 main `5560c7a3`(PR #85: 장난감 성 맵 · 승강장 기차 · 대포 출퇴근 · 부품 · 큰 주문 · 대방출 · 실시간 그림자 · SoftTone)을 R14처럼 `git merge`로 들이고 사본 구조로 다시 짰다.

- [x] **R15-1 충돌 풀기 · 구조 옮김** — 원본 새 스크립트 23개 · 지운 3개(`RailRouting` · `CannonCrew` · `BakedShadows`)
  - 원본 정적 상태 → 씬 서비스: `CastleWorks`(구역 건물 단계 · 부품, 옛 `ZoneBuilding` · `MachinePart` 정적), `CastleArranger`(옛 정적 `CastleStages.Arrange` · `LayRail` · `CastleDecor.Frames` — `CastleStages`는 자료만), `StaffZones`(정적 클래스 → 인스턴스). `FullMapLifetimeScope` 함수 등록, Game · 다른 시안은 `Prototypes.RegisterNoCastle` null
  - 알바 출퇴근 필드 → `StaffCommute`(`worker.Commute`). `BigOrder` · `MassLaunch` · `SorterMotion` · `SunShadows`는 Ticker, `SpeechBubble`은 `Showing` 인스턴스, `OrderService.BigQuantity` 인스턴스. **바뀜**: 게임 층 `CannonShow` · `MachinePart`가 `UI.GuideArrow`를 부르던 것 → `CastleWorks.Pointing`을 UI가 읽음. 옛 `Staff/StaffWorker.cs` · `UI/ObjectPlacer.Apply/Edit/Walls.cs`(원본 쪽 옛 위치) 삭제
  - 데이터: `ObjectCatalog_Castle` `size` → `body`(× 0.5 m) · `snap` 0.5 · `walk`(Shelf = 1 · 상하차 = 2). `GameDatabase_Castle`에 튜토리얼 표 2개. `NewGame.unity`는 원본 씬에서 ModulePage ×2 · 구역 버튼 · 모듈 버리기 확인창 지우고 `moduleTab` → `placeTab` · 뿌리에 `FullMapLifetimeScope`
- [x] **R15-2 컴파일 · 테스트** — batchmode 컴파일 0 오류 · 0 경고, EditMode 41/41, 씬 연기 5/5, `FinalFormTests` 2/2(Game 333개 · 다시 열어도 같음, NewGame 성 10 × 10: 하차 10 · 상차 9 · 적재함 36 · 역 6 · 알바 80명), `FullMapSelfTest` 통과
- [x] **R15-3 문서** — GDD 13.1 · 13.2(성 맵 · 대포 출퇴근) · 14.1 · 14.2(SoftTone · 실시간 그림자) · 17 #13 · #20 · #22, CheckList 인수인계 · 테스트 결과, TechStack 5.2b, Wiki 1.3 · 2.6 · 3.8 · 새 항목(CastleWorks · CastleArranger · StaffZones · StaffCommute · BigOrder · MassLaunch · SorterMotion · SunShadows · HeadcountPanel · 성 에디터 도구 등)
- [ ] **R15-4 검증** — 원본 `5560c7a3`과 A/B(성 최종 형태 — 원본 문서는 70명, 사본 80명 확인 필요) · `CastleFlowProbe` 물류 측정 · 사람 손 테스트

## R16. 작은 함정 4개 · NewGame만 남기기 (2026-12-31 사용자)

[코드 구조 점검 보고서](코드구조_점검보고서_1231.html)에서 찾은 작은 함정 4개를 고치고, `NewGame` 말고 모든 씬과 그 씬만 쓰던 코드(벨트 · 지게차 · 하루 3파트 · 공과금 · 파산 · 레벨 15 · 조별 출동 · 인형 뽑기)를 없앤다. **NewGame의 동작은 그대로** — 떼기 전후를 같은 방법으로 재서 비교한다.

- **정해진 것 (사용자 2026-12-31)**: 코드는 전부 뗀다(파일 곳곳의 '옛 게임이면' 갈래와 씬에 남은 옛 부품까지) · **남길 것** = 저장 틀(세이브 버전 변환 · 서버 저장) · 튜토리얼 틀(배너 · 강조 · 화살표 · 단계 표) · 오프라인 수익(부재중 보상 · 월급 봉투 창, NewGame에서는 꺼 둠) · 에셋은 스크립트가 없어져 깨지는 프리팹 · 설정만 지우고 모델 · 소리 · 재질은 둔다
- **지우기 전 상태** = 태그 `archive/old-game-2026-12-31`

- [x] **R16-1 작은 함정 4개** — EditMode 89/89 (새 검사 1개 포함)
  - ① 직무를 더하면 칸이 모자라 터지던 배열 `StaffTargeting.RoleZones` → 직무 enum에서 크기를 센다 ② CSV를 다시 읽을 때마다 표 에셋이 바뀌던 것 → 읽은 시각 삭제 · 줄바꿈을 맞춘 해시(`CsvImportedAsset`) ③ 씬 병합 도구 연결 → `.gitattributes` + 메뉴 `APC/Setup/Scene Merge Tool`(`SceneMergeSetup`, 컴퓨터마다 한 번) ④ 새 건물의 미니맵 그림을 빠뜨리면 알려 주는 검사 `CenterConfigTests.MiniMap_HasIconForEveryBuilding`
- [x] **R16-2 씬 · 빌드 메뉴** — 씬 12개(+ git 밖의 복구 씬 2개) 삭제, 빌드 목록 = `NewGame` 하나. 컴파일 오류 0 · EditMode 89/89 · 씬 연기 테스트 1/1
  - 지운 씬: `Game` · `NewGame_Teams` · `RenderingTest` · `TycoonTest` · `Worker` · `Lab`의 4개 · DOTween 예제 3개. `_Recovery`의 옛 Game 복구 파일 2개는 휴지통으로
  - 그 씬만 쓰던 것도 삭제: `TycoonTest`(+ 만드는 메뉴) · 길찾기 비교 측정 `NavBenchmark` 묶음 · 알바 모아 보기 `WorkerShowcase` · 재질 톤 비교 씬 만들기 · `OldGameSaveTests`. **바뀜**: 빌드 메뉴 = `Android — NewGame (APK)` · `NewGame GLES3` · `Windows — NewGame (세로 창)`, 성능 비교 빌드도 늘 `NewGame`(`-newgame`은 있어도 없어도 같음), `SceneSmokeTests`는 `NewGame`만(세이브를 건드리지 않음)
- [x] **R16-3 옛 기능 코드** — 시안 · 벨트 · 지게차 · 3파트 · 공과금 · 파산 · 레벨 15와 '옛 게임이면' 갈래. 컴파일 오류 0 · EditMode 88/88 · 화면 27단계 · 단추 165걸음 에러 0 · 자가 점검 6개 통과
  - 다섯 번에 나눔: 늘 참 · 늘 거짓이 된 갈래 접기 411곳(`9eb4c004`) → 시안 · 옛 에디터 도구 스크립트 57개(`f24d6676`) → 벨트 · 지게차 · 3파트 · 공과금 · 레벨 15 · 책상 창 옛 탭(`14e6a3a1`) → 냉동/온실 · 옛 배치 화면 · 주석(`0db29453`) → 아래의 남은 옛 길(`a418c1a1`). 스크립트 510 → 383개, 코드 77,283 → 50,514줄, 선언 11,838 → 9,182개
  - **바뀜**: 이름 `PartService` → `DayService` · `PartDialHud` → `DayHud`, 하루 길이 칸 파트 180초 × 3 → 하루 540초(값 같음), 밸런스 CSV가 옛 설정 대신 `NewGame`의 설정을 가리킴(표 4 → 3개), 세이브 칸 User 28 → 17 · Region 9 → 8 · Staff 16 → 13 — **저장을 켤 때 `SaveMigrations.Current`를 3으로 올린다**
  - 한 번 더 훑어 `NewGame`에서 한 번도 실행되지 않던 길을 마저 뗌: 팔레트가 터지고 수리하던 규칙(지금은 선반만) · 칸에 놓던 방과 트럭 쪽 벽 · 구역마다 놓을 수 있는 물건 규칙 · 옛 팔레트 랙의 용량 공식(선반 용량은 이제 `LogisticsConfig.shelfStageCapacities` 한 곳) · `RoomFloor`. 사장실 프리팹 12,342 → 1,781줄. 벽 · 배경 · 바닥 · 물건 45종의 놓기 판정 · 방 벽 구멍 · 선반 터짐과 수리를 떼기 전과 비교해 같음(1cm 반올림뿐), EditMode 87/87
  - **남긴 것**: 사장실의 안 보이는 12 × 12m 판(`RoomFloor`)과 센터 확장 건물의 안 보이는 동전 더미(`HiddenCoins`) — 놓기 판정이 꺼진 모델까지 재므로 빼면 벽에 더 붙일 수 있게 된다(사장실 사방 약 1.35m, 센터 확장 건물 양옆 약 0.6m · 0.9m). 뺄지 확인 필요(GDD 17 #20)
  - 고침: [구간 건너뛰기] 6 ~ 12에서 파랑 선반 하나와 분류기가 안 놓이던 것 — 앞 구간 선반이 커지는 연출 중에 다음 것을 놓아 겹침으로 봤다(`CenterSkip.Busy`)
- [x] **R16-4 씬 · 프리팹 · 설정 에셋** — `NewGame`에 남은 옛 부품, 스크립트가 없어져 깨지는 프리팹 · 설정 파일. 없는 스크립트 0 · 새로 끊긴 참조 0 · EditMode 88/88
  - 프리팹 42개 삭제(186 → 144개), `NewGame`의 물건 2,002 → 1,177개(R16-3에서 뺀 것 포함, 씬 파일 6.5 → 3.9MB). 설정은 `StampConfig` · 옛 레벨 표 3개만 지움 — 안 깨지는 옛 설정은 남김(ConfigGuide 6장 목록)
- [x] **R16-5 문서 · 보고서** — GDD · Wiki · TechStack · ParameterList · ConfigGuide, HTML 보고서
  - 문서 8개를 지금 코드에 맞춤(`ec6338d3`). 보고서 [옛게임_정리보고서_0102.html](옛게임_정리보고서_0102.html) — 줄어든 양 · 지운 것과 남긴 것 · 지우기 전과 비교 · 정할 것 12가지 · 팀원에게 알릴 것 5가지. 화면 폭 6개(390 ~ 1920)에서 넘침 0

**완료 확인**: 떼기 전(`b5c8b1e8`)과 화면 27단계 · 단추 165걸음 · 물류 흐름 측정 · 테스트가 같다. → **통과**(2027-01-01, 꾸미기 탭의 물건 차례만 다름). `FinalFormTests`는 떼기 전부터 있던 배치 겹침으로 실패(GDD 17 #39). 사람 손 한 판 · 휴대폰은 아직.

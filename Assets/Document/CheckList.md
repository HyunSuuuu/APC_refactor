# 앙팡물류센터 — 구현 체크리스트

> 기준 문서: [GDD.md](GDD.md) v0.4 · [Wiki.md](Wiki.md) · [TechStack.md](TechStack.md). 코드 구조 작업(R0 ~ R15)은 [RefactorCheckList.md](RefactorCheckList.md).
> 이 문서는 **지금 상태와 남은 일만** 적는다. 지난 작업 이력(M0 ~ M59, 2026-11 ~ 12-23)은 git `551d60e3`의 이 파일과 커밋 기록에 있다.
> 체크 방법: 작업이 끝나면 `- [ ]` → `- [x]` + 들여쓴 메모 1 ~ 3줄. 사람 손 테스트를 안 했으면 결과 줄에 "아직".

## 인수인계 (2026-12-29)

- **지금 상태**: 리팩터 구조(VContainer 주입 · 어셈블리 층 · CSV 표 · 세이브 버전) 위에 원본 `APC_proto`의 기능이 전부 들어왔다(원본 `5560c7a3` = PR #85까지, RefactorCheckList R14 · R15). 저장소 `HyunSuuuu/APC_refactor` main.
- **R15로 바뀐 것**: `NewGame`이 장난감 성 맵이 됐다(GDD 13.1 · 13.2) — 성 3단계 · 하차 서 / 상차 동 · 구역 담당제(`StaffZones`) · 승강장 기차(역 앞 파레트 없음) · 대포 출퇴근(`StaffCommute`) · 부품 끼우기 · 큰 주문 · 대방출. 실시간 그림자(`SunShadows`, 기본 켬) · `APC/SoftTone` 재질은 Game에도 들어간다.
- **자동 확인** (R15 뒤): 컴파일 0 오류 · EditMode 41/41 · 씬 연기 테스트 5/5 · 최종 형태 2/2(Game 오브젝트 333개 · 다시 열어도 같음, NewGame 성 10 × 10: 하차 10 · 상차 9 · 적재함 36 · 역 6 · 알바 80명) · 전체 맵 자가 점검 통과. R15는 원본과 A/B를 아직 안 했다. **사람 손 테스트 아직.**
- **새 알바 모델 3종 (2026-12-27, `feat/add-new-model`)**: 마카롱(`macaron_T_pose`) · 꿀벌 · 고양이를 `StaffWorker.models`(11 → 14종, 코스튬)에 연결 — 재질 `M_Char_macaron` · `macaronS` · `honeybee` · `cat`(APC/Toon). 모아 보기 씬 `Scenes/Worker.unity`(`WorkerShowcase`): 서성거림 · 드래그 · 휠 · O 외곽선 · 상자 들기 버튼. MCP Play(Worker 씬): 에러 0, 새 3종 `SkinnedCombine` 됨. **Game 씬에서 고용해 보기 · 사람 손 테스트는 아직.** 꿀벌 날개는 앞면만 있어 뒤에서 안 보인다(모델 수정 필요).
- **가림 처리 (2026-12-28 사용자)**: 구멍(컷아웃) 대상을 플레이어를 가리는 모든 오브젝트로 넓히고 선반 · 나무 · 쌓인 상자 · 상하차 출구 · 간판 · 기차 · 방(사무실 · 휴게실) 안 오브젝트는 뺌 (GDD 3.3 확정). 핵심 `WallCutout.Occluders.cs`, 동물 트럭용으로 `APC/Toon`에도 구멍. MCP Play(NewGame): 성 · 대포 · 분류장 · 상차장 구멍, 선반 · 나무 · 출구 · 사무실 책상 · 간판 그대로, 대포 타면 꺼짐. EditMode 41/41 · 씬 연기 2/2(NewGame · Teams). **벨트 화면 · Game 씬 · 사람 손 테스트 · 기기 빌드 아직.**
- **SoftTone 그늘 Hue Shift (2026-12-28 사용자, `feat/softTone-shader-edit`)**: `APC/SoftTone`의 `ShadeColor` · `_HueShift` 0.04, 1 넘는 색 누르기 (GDD 14.1 확정). **바뀜**: 진한 색 소품의 그늘이 밝고 진해짐, 흰색 · 회색은 그대로. 컴파일 0 오류(D3D · Vulkan · GLES3) · EditMode 통과 41 · 건너뜀 7(실패 0) · MCP Play(NewGame) 낮 · 밤색 화면 비교, 에러 0. **기기 성능 · 사람 손 확인 아직.**
- **SoftTone 최적화 (2026-12-28 사용자, 같은 브랜치)**: 키워드 `_HUE_OFF` · `_EDGE_OFF` · `_RIM`으로 안 쓰는 계산을 빼고, 명암 · 바닥 그라데이션 · 빛 정규화를 정점으로 옮김. 배경 꽃 · 풀은 그림자 끔(`SiteBackground`). **바뀜**: 모서리 데이터 없는 메시(대포 · 도로)에 uv1을 잘못 읽어 생기던 밝은 줄이 사라짐. 픽셀 비용 0.377 → 0.307ms(모서리 끔 0.259), 소품 비교 화면 차이 최대 2/255. **기기 성능 아직.**
- **알바 흩어져 걷기 (2026-12-29 사용자, 같은 브랜치)**: 같은 출발 · 도착이라도 줄 · 속도(±8%) · 발 박자가 알바마다 다르다 (GDD 대기 · 길찾기 절). 핵심 `NavLanes` · `CharacterAnimator.Stride`. 20명을 한 점에서 동시에 보내 같은 자리(0.1m 안)에 겹친 쌍 100% → 0%, 0.3m 안 100% → 8.4%, 전원 도착. 휴대폰 · 사람 손 확인은 아직.
- **알바 이동 최적화 비교 (2026-12-28 사용자, `feat/worker-move-optimization`, 이슈 #9)**: 측정 도구 `StaffMoveBench`로 휴대폰(NAV X1) Before를 쟀다 — 100명 걷기에서 이동 몫 약 2ms, 길찾기는 약 0.01ms (Optimization 2.1). 게임 동작은 그대로. 나머지 약 1.4ms의 원인은 에디터에서 찾음 — 알바마다 붙은 걷기 먼지 파티클 100개 · 꺼진 코스튬까지 움직이는 비용(위치 수집). **둘 다 고침**: 프리팹 먼지 뺌(`Footprints` 공용만) · 안 입은 모델은 옷장(`StaffWorker.Wear`) — PC 에디터 100명 걷기 약 −0.2 ~ −0.4ms, 체감 개선이 아니라 정리 (Optimization 2.2). **바뀜**: 40m 넘게 줌아웃하면 · `Footprints`가 없는 씬(TycoonTest)에서는 알바 먼지가 없다. 휴대폰 33ms의 내역도 쟀다(Optimization 2.3). **범위 (2026-12-29 사용자)**: 이 브랜치는 알바 이동만 — 이득이 작아도 구현 방법과 수치를 남기는 것이 목적. 고정비 작업(`NavMeshObstacle` 제거 등)은 git stash로 빼 둠. **Flow 두 방식 구현 · 비교 끝**: `FlowField` · `NavCrowd.SetFlow` · `StaffNav.Mode`(기본 A*) — 따라가기는 10배 싸지만 까는 비용(3.3ms)이 커서 지금 A*보다 느림 (Optimization 2.4). **본 베이킹 시제품 구현**(유니폼 1종 · idle · walk): `BoneSkin` · `BoneSkin.hlsl`, 디버그 메뉴 `Anim:`(기본 끔) — 모양은 Animator와 거의 같음. PC 에디터 유니폼 100명 걷기 5.61 → 4.90ms(줌아웃) · 6.47 → 5.56ms(가까이), 드로 212 → 98 — 세 방식 중 유일하게 이득 (Optimization 2.5). 남은 것: 본 베이킹을 나머지 상태 · 모델로 넓힐지 결정 · 휴대폰 After · 진 방식 코드를 지울지 결정 · 사람 손 테스트. 계획 = `docs/superpowers/plans/2026-12-28-worker-move-optimization.md`. EditMode 45/45(새 `FlowFieldTests` 4개 포함). 씬 연기 5/5 · 최종 형태 2/2. **남은 버그(이동과 무관)**: `NewGame`에서 레벨이 최대로 맞춰지기 전에 [최종 형태]를 부르면 에디터가 멈춤 — `LevelProgress.LevelUpNow`가 땅 단계가 끝난 뒤(3)에는 레벨을 못 올려 `while (!IsMax)`가 끝나지 않는다. 2026-12-29 시험 중 한 번.
- **본 베이킹 툴 (2026-12-29 사용자, 같은 브랜치)**: 알바 14종 × 동작 11개를 메뉴 `APC > Art > Bake Worker Animations`로 미리 구워 `Data/BoneSkinSet.asset`에 두고, 알바 · 역원 · 조 대원은 게임 중 Animator를 안 쓴다(플레이어 제외, 사용자). 핵심 `BoneSkin` · `BoneSkinSet` · `BoneSkinBaker`. 휴대폰 NewGame 100명(코스튬 · 운반 섞음, 릴리즈) **49.1 → 37.2ms** (Optimization 2.7). **모델 · 애니를 바꾸면 다시 굽는다.** EditMode 통과 55 · 실패 0, 씬 연기 5/5 · 최종 형태 2/2. 사람 손 확인은 아직.
- **매니저 Flow (2026-12-29)**: 휴대폰에서도 이득 없음, 체감되려면 걷는 알바 약 2,600명 `추정` (Optimization 2.6). 코드를 지울지는 사용자 결정. **측정은 NewGame에서** (사용자).
- **휴대폰 NewGame 버그 고침 (2026-12-29)**: 빌드에서 빠지던 충돌체를 `Assets/link.xml`로 남기고, 꺼진 창고행 자리의 `SharedStorage.Stored`를 0으로 (Optimization 3장). 휴대폰 최종 형태 · 알바 100명에서 예외 초당 약 6번 → 0. EditMode 통과 56 · 실패 0, 씬 연기 · 최종 형태 7/7. 사람 손 확인은 아직.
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
| **합계** | **20** | **0** |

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

## 4. 테스트 결과

| 무엇 | 결과 | 날짜 |
|---|---|---|
| EditMode (`APC.Tests`) | 51/51 통과 | 2026-12-29 |
| 씬 연기 테스트 (`SceneSmokeTests`, 씬 5개 × 10초) | 5/5 에러 0 | 2026-12-29 |
| 최종 형태 (`FinalFormTests`) | 2/2 · Game 333개 · NewGame 성 10 × 10 알바 80명 (R15 원본 A/B 아직) | 2026-12-29 |
| 전체 맵 자가 점검 (`FullMapSelfTest`) | 통과 | 2026-12-24 |
| 세이브 왕복 | 같음 | 2026-12-24 |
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

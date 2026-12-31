# 앙팡물류센터 — 기술 스택

> 프로토타입 구현 기준. 게임 규칙은 [GDD.md](GDD.md) 참고.

## 1. 환경

| 항목 | 내용 |
|---|---|
| 엔진 | Unity **6000.3.26f1** |
| 렌더 파이프라인 | URP 17.3.0 — 모바일은 `Assets/Settings/Mobile_RPAsset` |
| 타깃 | Android / iOS, **세로 고정** (2026-12-29) |
| 테스트 빌드 | **Windows x64** (Mono), 버전 `0.1.0`, 창 모드 1280 × 720 · 크기 조절 · 백그라운드 실행, 빌드 씬 = `Game.unity`만 (2026-11-17). `DebugMenu`는 Development Build에서만 보인다 |
| 입력 처리 | Input System 전용 (`Active Input Handling = Input System Package`) |
| IDE | VS Code (`com.unity.ide.visualstudio`로 csproj 생성) |

## 2. 패키지

| 패키지 | 버전 | 설치 방식 | 용도 |
|---|---|---|---|
| DOTween **Pro** (+ DemiLib) | - | `Assets/Plugins/Demigiant` (에셋 스토어) | 오브젝트·UI 연출, 인스펙터 연출(`DOTweenAnimation`), 경로 편집(`DOTweenPath`) |
| R3 | 1.3.1 | 코어: NuGetForUnity (`Assets/packages.config`) / Unity 확장: Git UPM | 상태 바인딩, 게임 이벤트 |
| NuGetForUnity | 4.5.0 | Git UPM | R3 코어 DLL 설치·복원 |
| MCP for Unity (UnityMCP) | 10.3.0 | Git UPM | AI(Claude Code)의 에디터 조작 — **개발 전용** |
| Universal RP | 17.3.0 | Unity 레지스트리 | 렌더링 |
| Input System | 1.20.0 | Unity 레지스트리 | 조이스틱, 드래그, 핀치 |
| Newtonsoft Json (`com.unity.nuget.newtonsoft-json`) | 3.2.2 | Unity 레지스트리 (2026-12-22 R8에 manifest 직접 — 옛: MCP 패키지 의존으로만 들어옴) | 세이브 변환 사슬 `SaveMigrations`(JObject) · 서버 세이브 컬럼 `SaveColumns` |
| uGUI (TextMeshPro 포함) | 2.0.0 | Unity 레지스트리 | HUD, 팝업 |
| AI Navigation | 2.0.14 | Unity 레지스트리 | `NavMeshSurface` 런타임 재굽기, 알바 경로 탐색 |
| Visual Studio Editor | 2.0.26 | Unity 레지스트리 | VS Code 연동 |
| 2D Sprite | 1.0.0 | Unity 레지스트리 | Sprite Editor — `Art/Temp` UI 그림 자르기(Multiple, 2026-11-18). 에디터 전용 |
| Test Framework (`com.unity.test-framework`, 2026-12-18 R1-1) | 1.6.0 | Unity 레지스트리 (직접 의존으로 올림 — 전에는 다른 패키지 의존) | EditMode 테스트 `APC.Tests` (`Assets/Tests/EditMode`), 에디터 Test Runner · MCP `run_tests` · 배치 모드(`-runTests -testPlatform EditMode`)로 실행. 에디터 전용. `SceneSmokeTests`(R14)는 `[Explicit]` · Category `SceneSmoke` — 씬 5개를 10초씩 Play해 에러 로그 0인지 보며, `Game` 씬은 사용자 세이브를 덮으므로 세이브 폴더 · PlayerPrefs 백업 뒤 돌린다 |
| VContainer (`jp.hadashikick.vcontainer`, 2026-12-18 R2-1) | 1.20.0 | Git UPM (태그 고정) | 의존성 주입 — 루트 `ProjectLifetimeScope`(프리팹, `VContainerSettings`가 띄움) · 씬 `GameLifetimeScope`. 규칙 5.2b |
| Spine (`com.esotericsoftware.spine.spine-csharp` · `spine-unity`, 2026-12-29) | 4.3 | Git UPM (`#4.3`) | 타이틀 캐릭터(`SkeletonGraphic`). 프로젝트가 Linear라 **straight alpha**로만 쓴다 — 아틀라스를 `Premultiply alpha` 끄고 내보내고, UI 재질은 `SkeletonGraphicDefault-Straight`. 경고 창의 `Switch to Gamma`는 게임 전체 색을 바꾸니 누르지 않는다. 출시하려면 Spine 에디터 라이선스 필요 |
| 뒤끝 SDK (TheBackend) | - | `Assets/TheBackend` (`Plugins/Backend.dll`, 키는 `Resources/TheBackendSettings.asset`) | 서버 — 초기화 · 게스트 로그인 · 서버 시각 (`BackendServer`) |
| Firebase Unity SDK (`app` · `auth` · `firestore` · **`analytics`** 2026-12-10) | 13.16.0 | `Packages/Firebase/*.tgz` (Git LFS, `file:` UPM) · 컴파일 심볼 `APC_FIREBASE` | 서브 서버 — 익명 로그인 · 세이브(`FirebaseSaveDao`) · 유저 지표(`FirebaseMetrics`, Android · iOS만 전송) |
| Editor Colors (`com.banyuhan.editorcolors`, 2026-12-10) | 1.0.0 | `Packages/` 로컬 (`file:` UPM) | 에디터 전용 — 폴더 색 · 영역 그라데이션 · 메모 · 즐겨찾기 바(Project 창 위), Hierarchy 아이콘 · 구분선 · 활성 토글 · 컴포넌트 아이콘, 씬 전환 · 최근 씬 · Play 시작 씬. 기능 켜고 끄기 `Tools/Editor Colors/기능 선택…`. 팀 설정 `ProjectSettings/EditorColors.asset` |
| ~~뒤끝 데이터베이스 (`com.backnd.database` · `com.backnd.tools`)~~ | — | — | **2026-12-10 삭제** (패키지 · scoped registry `backnd` · `BackendDatabaseServer`). 2026-12-08 ~ 09 세이브용으로 시도했지만 프리뷰라 콘솔 버그(json 컬럼 행 편집 · 테이블 생성 500) — 세이브는 Base 게임 정보 `Save` 테이블 |

Git UPM 패키지는 모두 **태그로 버전을 고정**했다 (`Packages/manifest.json`). 업데이트할 때는 태그를 바꾼다.

### 2.1 함께 넣은 설정

| 설정 | 위치 | 이유 |
|---|---|---|
| `NuGet.config`, `packages.config` | `Assets/` | R3 코어와 의존 DLL 6개를 `Assets/Packages/`에 복원 |
| `.mcp.json` | 프로젝트 루트 | Claude Code에 UnityMCP 서버 등록 (`http://localhost:8080/mcp`). 연결 방법은 [4.4](#44-unitymcp--개발-보조) |
| 모바일 최적화 (2026-11-27) | `Mobile_RPAsset` · `QualitySettings` Mobile · `TimeManager` · `GameManager` | HDR · Terrain Holes · LOD Cross Fade 끔(포스트 · LOD 그룹 · 지형 없음), 추가 광원 물체당 4 → 1(황금 트럭 점광원뿐) → **끔**(2026-12-05 최적화 2차 4.1 — 점광원 삭제, `Additional Lights` Disabled, Mobile · PC 둘 다), 이방성 끔, Fixed Timestep 0.02 → 1/30(Rigidbody · 트리거 없음), 빌드 프레임 **30 고정**. 그래픽 API는 Vulkan → GLES3 순서 유지, A/B는 `APC > Build > Android — Tycoon GLES3`. 텍스처 오버라이드는 안 함(빌드에 들어가는 1024 넘는 것은 UI 그림 4장뿐) |

## 3. 처음 열 때 확인할 것

1. 프로젝트를 열면 Package Manager가 Git 패키지를 받는다 (**Git for Windows가 PATH에 있어야 한다**). 없으면 R3.Unity가 빠져 `.AddTo(this)`에서 CS1620이 대량으로 난다 (2026-11-11 실제 발생, Git 설치로 해결).
2. NuGetForUnity가 `packages.config`를 읽어 R3 DLL을 자동 복원한다. 복원 전에는 R3 관련 컴파일 에러가 잠깐 뜰 수 있다 → 복원 후 재컴파일되면 사라짐. 복원이 안 되면 `NuGet > Restore Packages`를 실행한다.
   - **안전 모드(Safe Mode) 주의:** 첫 실행 때 이 에러 때문에 안전 모드를 띄우라는 창이 나오면 **Ignore**를 고른다. 안전 모드에서는 NuGetForUnity가 실행되지 않아 복원도 되지 않는다. 그러면 에러가 풀리지 않아 안전 모드를 계속 빠져나오지 못한다.
   - 이미 안전 모드에 들어갔다면, 같은 버전의 `Assets/Packages/`를 다른 프로젝트(예: BPCP)에서 `.meta` 파일까지 통째로 복사한다. 그 뒤 `Ctrl+R`로 다시 불러오고 안전 모드를 종료한다.
3. `Tools > Demigiant > DOTween Utility Panel`에서 아래를 1회 실행한다.
   - **Setup DOTween**: 모듈 활성화. **TextMeshPro** 모듈을 반드시 체크한다 (Pro의 `DOTweenTextMeshPro` — HUD 숫자·MAX 텍스트 연출).
   - **Create ASMDEF** (선택): 우리 코드를 asmdef로 나눠 DOTween 모듈·Pro 스크립트를 참조해야 할 때만 실행한다. **2026-12-21 R5**: 모듈만 필요해 `DOTween.Modules.asmdef`를 손으로 만듦(5.4) — Pro 스크립트를 우리 코드가 부르게 되면 그때 이 버튼으로 다시 만든다. 기본 `Assembly-CSharp`에서 쓰면 필요 없다. 만들 때는 수동으로 만들지 말고 이 버튼을 쓴다 (Pro용 asmdef가 빠지지 않게).
4. UnityMCP: `Window > MCP for Unity`에서 서버를 시작한다 (HTTP `localhost:8080/mcp`). Claude Code의 `UnityMCP` 서버가 여기에 연결된다.

## 4. 도구별 사용처

### 4.1 DOTween — 연출

| 사용처 | GDD | 연출 |
|---|---|---|
| 자동 집기 / 내려놓기 | 5.3 | `DOJump`로 상자가 포물선을 그리며 스택에 안착, 스택 흔들림 |
| 시설 팝 · 부지 확장 | 9.2, 9.3 | `DOPunchScale`, 바닥·벽 모듈이 순서대로 이어 붙는 `Sequence` |
| 현금 흡수 | 7.6 | 현금 → 플레이어로 이동하며 축소 |
| 트럭 진입 · 출발 | 7.1, 8.3 | 주차장 모듈 안의 나타나는 위치 → 주차 위치로 `DOMove` 후진, 나갈 때 반대로 + 크기 연출. 도로 경로 없음 (모듈 독립성) |
| UI | 12 | 주문 카드 슬라이드·재정렬, 게이지 링, 재화 카운트업, 팝업 열기/닫기, MAX 바운스 |
| 텍스트 | 12 | **`DOTweenTextMeshPro`(Pro)** — 재화·XP 숫자 카운트업, 레벨업·MAX 텍스트 펀치 |

**Pro 기능 사용 기준**

| 기능 | 쓰는 곳 | 쓰지 않는 곳 |
|---|---|---|
| `DOTweenAnimation` (인스펙터 연출) | 고정된 UI 연출 — 팝업 열기/닫기, 버튼 반응, 배지 깜빡임. 기획·아트가 코드 수정 없이 조정 | 풀링 오브젝트(상자·현금), 대상·값이 런타임에 정해지는 연출 → 코드 트윈 |
| `DOTweenPath` | 지금은 쓰지 않음 (트럭 도로 경로를 없앰). 씬에 고정된 곡선 경로가 다시 필요할 때 | 알바 이동 (네비메시), 모듈 안 이동 (직선 `DOMove`로 충분) |
| 에디터 미리보기 (`DOTweenPreviewManager`) | 플레이 모드 없이 연출 확인 | - |

- `DOTweenPro Examples` 폴더는 예제 씬이다. 빌드에 들어가지 않지만 필요 없으면 삭제해도 된다.

### 4.2 R3 — 상태 바인딩 · 이벤트

| 사용처 | GDD |
|---|---|
| 재화 · XP · 레벨 · 하루 시계 `ReactiveProperty` → HUD | 12.1 |
| 선반 재고 → 외형 3단계 + 수량 표시 | 7.3 |
| 알바 스탯 → 파생값(적재, 속도, 작업 배율), 미지급 상태 → 빨간 ₩ 아이콘 | 11.2, 11.7 |
| 게임 이벤트: 주문 완료 → XP·현금, 레벨업 → 해금, 구매 → 저장 | 8.5, 10.2 |
| 튜토리얼 단계 완료 조건 | 13 |
| 자동 저장 묶기 (`Debounce`) | 14.1 |

### 4.3 순서형 흐름 — 코루틴 / Awaitable (별도 패키지 없음)

| 사용처 | GDD | 방식 |
|---|---|---|
| 트럭: 진입 → 정차 → 하차 완료 대기 → 출발 | 7.1, 7.6 | 상태 머신 (알바 AI와 같은 방식) |
| 파트 마감: 시급 정산 → 정산 팝업 [확인] → 다음 파트 · 고용 후보 교체 | 11.7 | 코루틴 (`WaitUntil(팝업 닫힘)`) |
| 레벨업: 축하 연출 → 팝업 → 확장 칸 해금 · 업그레이드 패드 등장 | 10.2 | DOTween `Sequence` + `OnComplete` |
| 튜토리얼 단계 진행 | 13 | 단계 매니저 + R3 조건 감지 |
| 시설 생성 → 네비메시 재굽기 | 11.5 | `NavMeshSurface.UpdateNavMesh` + 코루틴 또는 `Awaitable.FromAsyncOperation` |
| 저장 / 불러오기 파일 입출력 | 14.1 | 동기 처리로 시작 (데이터가 작음), 끊김이 보이면 `Awaitable.BackgroundThreadAsync` |

### 4.4 UnityMCP — 개발 보조

- GDD의 수치표(레벨, 비용, 회사·품목, 확장 칸)를 ScriptableObject 데이터로 생성·입력
- 임시 프리미티브 프리팹 생성, 부지 그리드(GDD 4.1) 배치
- 콘솔 에러 확인, 플레이 모드 실행 확인
- 빌드에는 영향 없음 (에디터 전용 패키지)
- **Windows 측정 빌드** (2026-12-04): 메뉴 `APC > Build > Windows — RenderingTest (Development)` — RenderingTest 씬만 Development 빌드 → `Builds/Windows/RenderingTest/`. 에디터 렌더 수치(PC 렌더 에셋 + 에디터 GPU 몫)와 비교용. 실행 인수 `-measureView` · `-rp=mobile`, F5 = 렌더 에셋 PC ↔ Mobile.
- **상자 부하 측정** (2026-12-22, 리팩터링 R9): 메뉴 `APC > 측정 > 상자 부하 (R9)` — Play 중에 진열대 85% · 보관소 가득 채운 뒤 10초 측정. 결과 = 콘솔 + `SessionState "APC.CargoStress"`(MCP로 읽음). 세이브는 `DebugBlockSave`로 막음. 같은 세션에서 전후를 비교한다(에디터 소음이 회차마다 1 ~ 3ms 흔들림)
- **성능 비교 빌드** (2026-12-23): 메뉴 `APC > Build > Android — 성능 비교 · 릴리즈` / `· 개발` — Game 씬, ID + `.refactor`(+ `.dev`), 디버그 키 서명 → `Builds/Android/Perf/`. 원본 비교 APK는 `D:\Git\APC_base`(f887c089 worktree)에서 같은 메뉴(`.base`)
- **Windows 발표 빌드** (2026-12-23): 메뉴 `APC > Build > Windows — NewGame + NewGame_Teams (세로 창)` — 540 × 960 창, 일반(Release) 빌드 2개 → `Builds/Windows/NewGame/` · `NewGame_Teams/`.
- **Android 빌드** (2026-11-27): 메뉴 `APC > Build > Android — Game + Tycoon (APK 2개)` — Game · TycoonTest를 패키지 ID를 달리해(`.tycoon`) 따로 빌드, 같이 설치 가능. 결과 `Builds/Android/`. TycoonTest는 먼저 `APC > Test > Build Tycoon 15x15`
- **Claude Code 연결**: 프로젝트 루트 `.mcp.json`에 서버 `UnityMCP`(`http://localhost:8080/mcp`)가 등록돼 있다. Unity에서 `Window > MCP for Unity` 서버를 먼저 켠 뒤 Claude Code를 (재)시작하고, 프로젝트 MCP 서버 사용을 승인한다. 포트가 바뀌면 `.mcp.json`의 url을 고친다.
- **MCP로 서비스 꺼내기** (2026-12-18 리팩터링 R2-6): `static Instance`가 없다 — `APC.Core.DebugServices.Get<T>()`(Game 스코프 컨테이너에서 꺼냄, Play 중 · 등록된 형만, 아니면 null). 예: `DebugServices.Get<APC.Core.Wallet>().Add(1000)`, `DebugServices.Get<APC.Site.SiteGrid>()`. 등록 목록 = `GameLifetimeScope`(Wiki). `GameManager`도 등록돼 있다. 먼저 `APC.Core.Spawn.Resolver != null`로 컨테이너가 있는지 본다(없으면 Stop → Play). private 필드 · 메서드는 리플렉션. 게임 코드는 쓰지 않는다(주입으로 받음). 디버그 메뉴가 일반 빌드에서도 켜질 수 있어(`DebugMenu.releaseBuild`) 릴리즈에서도 컴파일된다 — 빼는 건 R13 출시 정리

## 5. 사용 규칙

### 5.1 역할 분담

| 상황 | 사용 |
|---|---|
| 값이 바뀌면 다른 곳이 반응해야 함 (HUD, 외형, 저장) | **R3** |
| 순서가 있고 끝이 있는 흐름 (연출 → 대기 → 다음 단계) | **코루틴 / Awaitable** (또는 DOTween `Sequence` 콜백) |
| 매 프레임 판단하는 로직 (알바 상태 머신, 플레이어 이동, 존 감지 타이머) | **일반 `Update` + 상태 머신** — Rx/async로 짜지 않는다 |
| 눈에 보이는 움직임 | **DOTween** |

### 5.2 수명 관리

- R3 구독은 `.AddTo(this)`로 오브젝트 수명에 묶는다.
- 코루틴은 실행한 오브젝트가 꺼지면 함께 멈춘다. `Awaitable`을 쓸 때는 `destroyCancellationToken`을 넘겨서 오브젝트가 사라지면 취소되게 한다.
- 풀링하는 오브젝트(상자, 현금)의 트윈은 반환할 때 `Kill()`, 일반 오브젝트는 `SetLink(gameObject)`.
- **로그** (2026-12-22, 리팩터링 R10-2): 게임 코드는 `Debug.Log` · `LogWarning` 대신 `GameLog.Info` · `Warn`(에디터 · 개발 빌드 · 심볼 `APC_LOG`에서만, 릴리즈는 호출째 빠짐). 에러는 `Debug.LogError` · `LogException` — `App.ErrorReporter`가 지표 `error`로도 보냄. 인자에 부수 효과를 넣지 않는다. 에디터 도구는 `Debug.Log` 그대로
- **자주 바뀌는 숫자 글자** (2026-12-22, 리팩터링 R10-1): `$""` · `ToString("N0")`를 매번 만들지 않는다 — 쉼표 숫자 · 시계는 `Core.NumberText`(`SetGrouped` · `SetClock`), 쉼표 없는 수는 TMP `SetText("{0}/{1}", a, b)`. 매 프레임 바뀌는 값(`PartService.Remaining` 등)을 구독하면 보이는 값(초 · 정수)이 바뀔 때만 고친다
- **게임 객체 틱은 `Ticker`** (2026-12-22, 리팩터링 R9-4): 여러 개 생기는 게임 객체(존 · 선반 · 알바 · 벨트 …)는 `Update` · `LateUpdate` 대신 `Core.IUpdate` · `ILateUpdate` + `TickSlot`(Wiki `Ticker`). 할 일이 없는 동안은 `tick.Stop`으로 빠진다(고장 · 사람 있음 같은 조건). 싱글턴 · UI는 Unity `Update` 그대로. Ticker는 모든 MonoBehaviour Update 뒤에 돈다 — 같은 프레임 순서가 필요하면 `DefaultExecutionOrder`가 아니라 이 점을 본다
- **카메라를 보는 것은 `Billboards`** (R9-5): 월드 글자는 `Billboard`(코드로 붙이면 `Billboard.AddTo`), 머리 위 표시는 `Billboards.Facing`을 쓴다. 각자 `Camera.main`을 찾지 않는다

### 5.2b 의존성 주입 (VContainer, 2026-12-18 R2-1)

- 컨테이너 2층: 루트 `ProjectLifetimeScope`(`Assets/Prefabs/ProjectLifetimeScope.prefab`, `DontDestroyOnLoad` — 씬을 다시 열어도 하나) → `Game.unity`의 `GameLifetimeScope`(맨 위 오브젝트). 루트는 `Assets/Settings/VContainerSettings.asset`(Preloaded Assets에 등록)이 띄운다.
- 씬마다 맨 위 오브젝트에 스코프 하나 (R14): `Game` · `TycoonTest` = `GameLifetimeScope`, `NewGame` = `FullMapLifetimeScope`, `NewGame_Teams` = `TeamShowLifetimeScope`, `ToyLook_Test` = `CapsuleLifetimeScope`. 프로토타입 스코프는 `GameLifetimeScope`를 물려받아 `ConfigurePrototypes`만 바꾼다 — Game 씬은 `App/Prototypes.RegisterNone`으로 프로토타입 기능을 모두 null 등록, 게임 코드는 `[Inject]`가 null이면 그 기능 없이. 새 프로토타입 기능은 `Prototypes`(null)와 그 씬 스코프(진짜) 두 곳에 적는다. 성 맵 서비스(`CastleWorks` · `CenterArranger` · `StaffZones`, R15)는 `Prototypes.RegisterNoCastle`이 null, `FullMapLifetimeScope`가 진짜를 등록한다 — 씬 컴포넌트가 아닌 일반 서비스는 함수 등록(`Register(r => new X(r.Resolve<…>()…))`)으로 넣어 VContainer 순환 검사를 피한다.
- 씬 설정 (R14): 씬 `GameManager.Database`가 있으면 스코프가 그것을 등록해 루트 기본 `GameDatabase`를 덮는다 — 전체 맵(`NewGame`) = `GameDatabase_Castle`(R15, 옛 `GameDatabase_Full`), 캡슐 · 타이쿤도 자기 DB. 새 테이블은 DB 다섯 개(Game · Castle · Full · Capsule · Tycoon) 모두에 연결한다(빠지면 `GameManager.Validate` 실패 → GameManager가 꺼짐).
- 씬과 무관한 것(설정 SO · 서버 · 광고 · 지표)은 루트에, 씬 서비스는 Game 스코프에 등록한다. 두 스코프 스크립트는 `Scripts/App`(어셈블리 `APC.App`, R5) — 서버 · 지표 · 광고는 Rules 포트(`ISaveStore` · `IServerClock` · `IMetrics` · `IAds`)로만 등록. `static Instance`는 없다 (R2 · R14에서 모두 등록으로 바꿈) — 새 씬 서비스는 `GameLifetimeScope`에 `Scene<T>` 한 줄.
- `VContainerSettings.DisableScriptModifier = true` — 켜 두면 VContainer가 새로 만든 `*LifetimeScope.cs` 파일을 자기 템플릿으로 덮어쓴다(2026-12-18 실제로 덮임).
- `LifetimeScope` 실행 순서 −5000 → `GameManager`(−1000)보다 먼저 컨테이너가 만들어진다.
- 상태 서비스(`Wallet` · `LevelProgress` · `PlayerUpgrades` · `ObjectInventory`)는 Game 스코프가 `Lifetime.Scoped`로 만들고 씬이 닫힐 때 Dispose한다(R2-2). 받는 쪽은 `[Inject]`로 받는다(`GameManager`의 다리 속성은 R2-5에서 닫음). 씬 서비스도 등록돼 있다(R2-3).
- **런타임 생성은 `Core.Spawn.Instantiate`** (R2-4) — `Object.Instantiate`와 인자 · 결과가 같고 만든 뒤 계층 전체에 주입. 메시 · 재질 복사는 `Object.Instantiate` 그대로. 코드로 만든 오브젝트는 `Spawn.Inject(go)`.
- 주입 순서: 씬 오브젝트는 컨테이너 빌드 때(스코프 Awake, −5000) 전부 주입 → Awake부터 쓸 수 있다. `Spawn`은 프리팹을 잠깐 끄고 복제해 Awake 전에 주입(R2-5 준비). 켜진 씬 오브젝트 복제 · `AddComponent`는 Awake 뒤 주입 — Awake가 주입값을 쓰면 꺼진 채 붙이고 값을 넘긴 뒤 켠다(`StaffNav.Ensure`), 아니면 `Spawn.Resolver?.Inject(c)` · `Spawn.Inject(go)`. `[Inject]` 메서드는 참조 저장만 한다(구독 · 생성 금지).
- 씬 서비스 등록은 함수 등록 `Register<T>(_ => found, Scoped)` (R2-5) — `RegisterInstance`는 서로 `[Inject]` 필드로 가리키는 씬 서비스(`GameSave` ↔ `SiteExpansion` 등)를 VContainer 순환 검사가 예외로 막는다. 주입은 빌드 콜백이 따로 한다.
- `static Instance` 대신 (R2-5): 인스턴스 코드는 `[Inject]` 필드(이름 = 타입 이름 소문자 시작), static 함수는 서비스를 인자로(`PartService.OutboundOpen(parts)` — null일 때 옛 동작 그대로), 렌더 콜백처럼 주입을 못 받는 static은 서비스가 값을 밀어 넣는다(`OutlinePasses.GameZoomedOut`), 디버그 · 에디터는 `DebugServices.Get<T>()`.
- 주입 주의 (R2-5): 부모 · 자식 클래스에 같은 이름 `[Inject]` 필드를 두지 않는다(VContainer `Duplicate injection` 예외 — 부모 것을 `protected`로). `MonoBehaviour`가 아닌 일반 클래스(`CargoPile` 등)는 주입되지 않는다 — 만드는 쪽이 인자로 넘긴다. 루트 서비스(`AdService`)는 씬 것을 받지 않고 이벤트를 낸다.

### 5.3 일시정지

GDD상 팝업이 열리면 게임이 멈추고 하루 타이머도 멈춘다.

| 대상 | 처리 |
|---|---|
| 게임 일시정지 | `Time.timeScale = 0` (게임 매니저 상태와 함께 변경) |
| UI 트윈 | `SetUpdate(true)` — 일시정지 중에도 재생 |
| UI 쪽 코루틴 대기 | `WaitForSecondsRealtime` — 일시정지 중에도 진행 |
| 하루 타이머 (10분) | `Time.deltaTime` 누적 — 일시정지·앱 종료 시 자동으로 멈춤. `WaitForSecondsRealtime(600)` 같은 실시간 대기는 쓰지 않는다 |

### 5.4 데이터

- 밸런스 수치는 모두 ScriptableObject로 뺀다 (GDD `임시` 값 = 조정 대상).
- **설정 필드에는 툴팁을 단다** (2026-12-12): `[SerializeField, Tooltip("뜻 · 단위 · 근거(GDD x.y · 작업 ID) · `임시`")]`. 안 쓰는 필드는 툴팁에 "(안 씀 …)". 기획자 안내 [ConfigGuide.md](ConfigGuide.md)는 "무엇 → 어느 파일" 지도만 두고 값 · 뜻은 툴팁이 기준 — 새 설정 파일 · 자주 바꾸는 항목이 생기면 ConfigGuide 2장 표에 한 줄.
- 테이블: 회사·품목, 레벨·해금, 비용, 주문 생성 규칙, 확장 칸, 알바 스탯 생성 규칙, 플레이어, 조작·카메라.
- **기획 CSV 표** (2026-12-09): CSV 패키지 `com.company.csvsystem`(Packages/, 1.1.0) + 행 클래스 자동 생성 `CsvRowCodeGen`. CSV 형식: 1행 필드 이름 · 2행 타입 · 3행부터 데이터, **A열 = 행 ID(중복 금지)**, A열이 `#`로 시작하는 줄 = 설명 줄(3행 한글 이름), 열 이름이 `#`면 메모. 타입 `int` · `long` · `float` · `double` · `bool` · `string`, `T[]` = 목록(칸 `a|b`), 그 밖의 이름 = enum. ① `Assets/Data/Tables/{이름}.csv`를 넣으면 `Assets/Scripts/Data/Generated/{이름}Row.cs` 자동 생성(직접 고치지 않음, 커밋함) — 2행 타입을 바꾸면 클래스가 바뀌어 맞지 않는 코드는 컴파일 에러. ② SO는 `CsvTableAsset<{이름}Row>`를 상속, 에셋 인스펙터 Source에 CSV 연결 → 패키지가 CSV 저장 · 에디터 로드 · Play 직전에 다시 가져옴(오류면 이전 값 유지, `ImportErrors`). Source가 없으면 에셋 값 그대로(Tycoon 복사본). 빌드엔 SO(+ 연결된 CSV TextAsset)만, 런타임 파싱 없음. 메뉴 `Tools/CSV/Reimport All` · `APC/Data/CSV 코드 생성 자가 점검`. 연결된 표: `AlbaMessageTable` · `TutorialStepTable` · `TutorialGuideTable`(R7) · `CenterBuildingTable` · `CenterLevelTable`(N0-4). 패키지 수정(2026-12-09): `#` 설명 줄 건너뜀, 2행의 모르는 타입(목록 · enum)은 오류 대신 글자 그대로 두고 필드 타입으로 변환. `Resources/Data`(런타임 `DatabaseManager`용)는 안 써서 지움. 세이브 스키마 · 밸런스 CSV는 아래 두 줄. **CSV 표 편집 창** (2026-12-10, 패키지 `CsvTableEditorWindow`): Project 창 CSV 오른쪽 클릭 `CSV 표로 편집` 또는 `Tools/CSV/Table Editor` — 칸 편집 · 행 추가 · 삭제 · 열 추가(이름 · 타입 검사, 맨 끝) → 같은 CSV에 저장(BOM · 줄바꿈 · 문자열 따옴표 스타일 유지) → 자동 재임포트로 SO 갱신. 1 · 2행은 보기만. 원본은 CSV, SO 인스펙터는 보기 전용 `확정`. 자가 점검 `Tools/CSV/Table Editor 자가 점검`
- **세이브 스키마 CSV** (2026-12-15): `Assets/Data/Schema/{User · Region · Staff · Module}.csv` = 세이브 칼럼의 원본(3행: 이름 · 타입 · `#한글`, 값 줄 없음). 저장하면 `Scripts/Data/Generated/{이름}Dto.cs`가 다시 만들어지고 서버 컬럼도 따라온다. 새 칼럼의 값 채우기 · 되살리기는 `GameSave`에 손으로. 이름 · 타입을 바꾸거나 빼면 `SaveMigrations.Current`를 올리고 그 변환(`ISaveMigration`)과 픽스처 테스트를 더한다 (R8 — 옛: 버전을 올리고 옛 세이브는 새로 시작).
- **밸런스 CSV** (2026-12-15): `Assets/Data/Balance/{Economy · Level · Upgrade · Price}.csv` ↔ SO 양방향(`BalanceSync`). CSV를 저장하거나 SO를 Ctrl+S 하면 반대쪽이 따라온다. 엑셀에선 **CSV UTF-8(쉼표로 분리)**로 저장. 잘못된 값은 콘솔 에러 + SO 그대로. 메뉴 `APC/Data/밸런스 CSV 자가 점검`.
- 진입점은 `Assets/Data/GameDatabase.asset` 하나. 새 테이블은 여기에 연결한다. (예외: 측정용 `NavGridConfig` · `NavBenchmarkConfig`는 메뉴가 에셋 경로로 읽음, 2026-11-24)
- **어셈블리 층 (2026-12-21 R5, 옛: `APC.Navigation` 하나 + Assembly-CSharp)**: `APC.Rules` · `APC.Data` · `APC.Navigation` ← `APC.Game`(Core asmdef + 게임 폴더마다 `APC.Game.asmref`) ← `APC.UI` · `APC.Debug` ← `APC.App`(컴포지션 루트). `APC.Services`(Server + Ads asmref)는 Rules · Data만 보고 Rules 포트를 구현, `APC.Editor`는 에디터 전용으로 전부 참조. 표 · 끊은 곳은 Wiki 1장.
  - 규칙: 아래 층은 위 층을 참조하지 않는다(거꾸로 쓰면 CS0234). Game이 UI · 서버를 불러야 하면 Game 쪽에 씬 서비스 · 이벤트(`Toasts` · `StaffTaps`)나 인터페이스(`IDeskScreen`, Rules 포트)를 두고 위 층이 구현 · 구독한다. 묶는 코드는 `App/GameLifetimeScope`에만.
  - 새 게임 폴더를 만들면 `APC.Game.asmref`를 넣는다(없으면 Assembly-CSharp로 떨어져 게임 코드를 못 부름). 층을 넘는 멤버는 `internal`이 아니라 `public`.
  - `DOTween.Modules.asmdef`(`Plugins/Demigiant/DOTween/Modules`, 참조 UnityEngine.UI)는 손으로 만듦 — UI 확장(`DOFade` · `DOAnchorPos` …)만 쓰고 Pro 스크립트는 우리 코드가 안 불러 Assembly-CSharp에 둠. 테스트 `APC.Tests`는 Rules · Data를 직접 참조. 길찾기 `APC.Navigation`은 여전히 게임 코드를 모르고 `NavSelfTest.Run()` 자기 검사.
- Player Settings **Frame Timing Stats 켬** (2026-11-26): 성능 패널이 기기 GPU 시간을 `FrameTimingManager`로 읽는다. 기기 측정 APK는 Development 빌드(GC 할당 수치가 그때만 나옴).
- 성능 측정은 **Deep Profile을 끄고** 한다 (켜면 C# 코드만 약 100배 느려짐). 메뉴 `APC > Test > Nav Benchmark`는 알아서 끄고 되돌린다.
- **자주 도는 코드의 GC 규칙** (2026-11-26, 알바 판단 · 매 프레임): ① 목록은 `IReadOnlyList<T>`가 아니라 `List<T>` 그대로 내준다(읽기만, 주석으로 표시) — 인터페이스로 `foreach`하면 열거자가 박싱돼 40B씩 쌓인다. 남의 `IReadOnlyList`는 인덱스로 돈다. ② 바깥 변수를 잡는 람다를 판단마다 만들지 않는다(필드에 값을 두고 switch). ③ 결과용 `Dictionary` · `List`는 호출자가 넘겨 재사용(`Clear` 후 채움). ④ 반복될 수 있는 경고 로그는 `[Conditional("UNITY_EDITOR")]` 함수로 감싼다 — 빌드는 Stack Trace가 `ScriptOnly`라 한 줄마다 스택 수집 + logcat. ⑤ `Dictionary` 키 튜플에 enum을 그대로 넣지 않는다 — 해시할 때마다 박싱되므로 `(int)`로 (2026-12-22). 게임 로그는 모두 `GameLog.Info` · `Warn` — 개발 빌드에는 남고 릴리즈에서 빠진다 (R10-2)

### 5.5 입력

- 터치와 마우스는 `PointerInput`으로만 읽는다. 지금 닿은 손가락이 있으면 터치, 없으면 마우스 왼쪽 버튼을 손가락 1개로 본다. 터치스크린 장치 유무로 고르지 않는다 (PC에 터치 · 펜 장치가 잡혀 있으면 마우스가 무시되는 버그가 났었다).
- Input System의 `TouchSimulation`은 쓰지 않는다. 에디터 개인 설정(Input Debugger)에 따라 플레이 시작 시 강제로 꺼지기 때문이다.
- UI 위 터치 판정은 `UiHitTest` (uGUI 레이캐스트 + 디버그 메뉴 영역).
- **UI는 씬 하이어라키에 (2026-12-28 사용자)**: 모든 UI는 씬에 만들어 두고 `SetActive`로 켜고 끈다. 코드에서 `new GameObject`로 만들지 않는다. `HUD Canvas` 바로 아래 자식은 `UiBootstrap`이 모두 켜므로 숨길 것은 그 안쪽에 둔다.

### 5.5b 화면 방향 (2026-11-26, M21-1)

- Player 설정 = 세로 고정(`Portrait`, 2026-12-29 사용자, 옛: 자동 회전). 새 UI는 세로만 만들고 확인한다. 아래 가로 배치 코드(`OrientationRect` · `Body` 등)는 옛것이 남아 있는 것이다.
- 씬은 `Game` 하나. 가로 · 세로 판정은 `ScreenLayout.IsPortrait`(높이 > 너비)만 쓴다 — UI마다 `Screen.width/height`를 따로 비교하지 않는다.
- 씬에 놓는 UI 값은 **가로 기준**. 세로 배치는 단순하면 `OrientationRect`(인스펙터), 복잡하면 스크립트에서 `IsPortrait` 구독(예: `ContractPopup.Portrait.cs`). 캔버스 기준 해상도는 `OrientationCanvasScaler`.
- 에디터 확인: Game 뷰 왼쪽 위 `Game` → `Simulator`, 기기 고른 뒤 Play → `Rotate`. 또는 Game 뷰 해상도를 세로(1080×2340) ↔ 가로(2340×1080)로.
- `GameVertical.unity`는 옛 세로 시험 씬 — 빌드 미포함, 쓰지 않음(남겨 둠).
- 설정 창(2026-12-07)은 ContractPopup처럼 가로 · 세로를 **따로 배치한 두 벌**(`Body` · `BodyPortrait`)을 `ScreenLayout`에 맞춰 SetActive로 바꾸는 방식 — 런타임에 코드로 배치하지 않는다. 메뉴 `APC/UI/Build Settings Popup` (`Rebuild`는 덮어씀).
- 휴게실 쓰레기 토스트(2026-12-11)도 같은 방식 — 프리팹 `Assets/Prefabs/UI/RestTrashToast.prefab`의 `Landscape` · `Portrait`를 SetActive로. 메뉴 `APC/UI/Build Rest Trash Toast` (다시 돌리면 덮어씀).
- 방 이름 3D 안내판(2026-12-11): 메뉴 `APC/UI/Build Room Signs` — 세 방(1칸 사장실은 2026-12-29에 뺌) 프리팹의 `RoomSign`(모듈 바로 아래)만 다시 만듦, 재질 `Art/Materials/RoomSign/`(벽 메시 안 건드림). `APC/Setup/Office Walls`로 방을 다시 세워도 같은 안내판이 생김. 휴게실은 문 옆 상태 입간판(`RestStatusStand`)도 같이 다시 만듦.
- 모바일 뒤로가기 = Input System `Keyboard.current.escapeKey` (Android Back이 Escape로 들어옴). 지금 쓰는 곳: `SettingsPopup`(열기 · 닫기, `NewGame`은 종료 확인).

### 5.6 폰트 (TextMeshPro)

| 용도 | 폰트 에셋 |
|---|---|
| 기본 (본문 — 이력서, 정산 내역, 설명) — **TMP 기본 폰트** | `Fonts/SUITE-Medium SDF` |
| 숫자 · 제목 (HUD 현금·레벨, MAX, 팝업 제목) | `Fonts/TmoneyRoundWindExtraBold SDF` |
| 보조 | `Fonts/TmoneyRoundWindRegular SDF` |
| `NewGame` UI 전체 · 말풍선 프리팹 (2026-12-29) | `Fonts/Cafe24Ssurround TMP SDF` — 정적 아틀라스 2048²(45pt, 1,043자). 없는 글자는 대체 글꼴 `Cafe24Ssurround TMP SDF Dynamic`이 그린다. 테두리 있는 제목은 재질 `Cafe24Ssurround TMP SDF Outline`. `Cafe24Ssurround-v2.0 SDF`는 UI Toolkit용이라 TMP에 못 넣는다 |

- 세 에셋 모두 정적 아틀라스라 → **Git LFS로 관리**한다 (`.gitattributes`).
- **아틀라스 2048²** (2026-12-05, 최적화 2차 M3): 쓰는 두 개(`SUITE-Medium` · `TmoneyRoundWindExtraBold`)는 4096²(각 16MB) → 2048²(각 8MB). 글자 = ASCII + **KS X 1001 한글 2,350자**(cp949 B0A1~C8FE) + 프로젝트(.cs · 프리팹 · 씬 · 에셋)에서 쓰는 그 밖 한글 · 기호. `SUITE-Medium`은 81pt로는 704자만 들어가 **표본 크기 36pt**. `TmoneyRoundWindRegular`는 쓰는 곳이 없어 4096 그대로. KS X 1001 밖 한글을 새로 쓰면(예: 똠 · 펲) 아틀라스에 없어 Fallback으로 간다 → 다시 굽는다.
- 다시 굽는 법(아틀라스 창 대신 코드, `execute_code`): SerializedObject로 `m_SourceFontFile`(otf) · `m_AtlasWidth/Height` 지정 → `atlasPopulationMode = Dynamic` → `ClearFontAssetData(true)` → `TryAddCharacters(글자)` → `Static` → 원본 폰트 참조를 다시 비움. 표본 크기를 바꾸려면 `FontEngine.LoadFontFace(otf, 크기)` 뒤 `faceInfo = FontEngine.GetFaceInfo()`. 그 폰트를 쓰는 재질(`... SDF Material` · `Outline` · `Outline Overlay` · `M_TruckLabelOverlay`)의 `_TextureWidth/_TextureHeight`도 맞춘다.
- 정적 아틀라스에 없는 기호(`·`, `→` 등)는 TMP 전역 대체 폰트 `LiberationSans SDF - Fallback`(동적)에서 가져온다 (`TMP Settings`).
- **Cafe24 다시 굽기** (2026-12-29): 화면 문구에 새 글자가 많이 생기면 메뉴 `APC > Art > Bake UI Font (Cafe24)`. 게임에 나오는 글자를 모아 굽고 외곽선 재질까지 맞춘다. 안 구워도 글자는 보인다(처음 나올 때 그린다).
- **UI 아틀라스** (2026-12-29): Sprite Packer = Sprite Atlas V2. `Art/UI/Atlas_UI`(창 조각 · HUD 73개) · `Art/Icons/Objects/Atlas_ObjectIcons`(오브젝트 아이콘 48개). 새 UI 그림은 `Atlas_UI`에 넣는다. 큰 창 바탕(`Window_*` · `Panel_White_36`) · 기차 칸 · 타일로 까는 `Rail`은 넣지 않는다(한 장을 넘김 · 타일이 깨짐).
- 월드 글자에 외곽선이 필요하면 `tmp.outlineWidth`를 코드로 바꾸지 말고 외곽선 재질 에셋(`Fonts/... Outline.mat`)을 `fontSharedMaterial`로 쓴다. 코드로 바꾸면 재질 복사본이 생겨 프리팹에 저장되지 않는다.
- 처음 받을 때 `git lfs install`이 필요하다.

### 5.7 부지 모듈

부지는 **n × m 칸 모듈 프리팹을 config대로 붙여** 만든다 (GDD 4.1).

| 구성 | 역할 |
|---|---|
| `SiteModule` (모듈 프리팹 루트) | 크기(칸), 칸 경계 기즈모. 안에 바닥 · 존 · 시설을 담는다. 루트 = 차지하는 칸들의 중심 |
| `SiteLayout` (config, `Assets/Data`) | 배치 목록: id, 모듈 프리팹, 행 · 열(왼쪽 위 칸), 회전(0/90/180/270), 시작 여부, **해금 레벨 · 비용**, **같이 해금(`unlockWith`)** |
| `SiteGrid` (씬) | 붙은 모듈 목록 + 열린 칸 집합. `Unlock(id)` = 모듈을 팝 연출로 붙이고 칸을 엶, `OnUnlocked` 이벤트, `IsAreaWalkable` = 열린 칸 안인지 |
| `SiteUnlocker` (SiteGrid 오브젝트) | 다음 해금 1곳에 공사장 울타리(`ConstructionFence`, `잠금해제 : LV N`). 레벨이 되면 울타리 옆에 **해금 발판**(`ExpansionPad`, `SiteLayout.cost`)이 나오고 돈을 다 채우면 해금 (레벨 자동 해금은 2026-11-14 삭제) |
| 하차 · 상차장 모듈 (`Module_Lot*`) | 가장자리용. 주차장은 칸 **바깥 −x**, 회전으로 방향을 정한다 (0 = 서, 90 = 북, 180 = 동, 270 = 남). `_M`은 주차 칸을 반대로 비킨 판 |
| `StaffNav` (첫 알바가 만듦) | 알바 길찾기 = 방 단위 A* 격자. 열린 칸 · 충돌체 장애물로 굽고 해금은 그 방만 · 재배치는 전체를 다시 굽는다 (2026-11-26 `SiteNavMesh` 삭제) |
| `Build Site` (메뉴 `APC > Setup`) | config대로 시작 모듈을 **프리팹 인스턴스로** 씬에 굽는다. 잠긴 칸에는 아무것도 두지 않는다. HUD 자식 UI는 꺼진 채 저장하고 `UiBootstrap`이 켠다 |
| `New Module` (메뉴 `APC > Module`) | 빈 n × m 모듈 틀(바닥 + `Content`)을 `Assets/Prefabs/Modules`에 만든다 |
| `Rebuild Standard Modules` | 기본 모듈 프리팹을 코드 기준으로 다시 만든다 (덮어쓰기 — 프리팹에서 고친 내용은 사라짐) |
| `Apply Character Models` (메뉴 `APC > Art`) | 플레이어 · 알바 모델(`Art/Model/Worker`, Generic 리그 `Bip001`) + 공용 Animator Controller `Ani/Character.controller`(idle · walk · carry · pull). 재질은 모델별 `M_Char_*`(URP Lit + `*_P.psd`, fbx 기본 재질은 텍스처 없음). 알바 프리팹은 모델이 자동으로 들어간다 |
| `Bake Worker Animations` (메뉴 `APC > Art`, 2026-12-29) | 본 베이킹: 알바 모델 14종 × 동작 11개를 `Data/BoneSkinSet.asset`에 미리 굽는다. **알바 모델(`Art/Model/Worker`) · 애니(`Ani`)를 바꾸면 다시 실행** — 게임 중 알바는 Animator를 쓰지 않는다 |
| `Fix Model Rotation` (메뉴 `APC > Art` = `Art/Model` 전체, Project 우클릭 `APC > 모델 회전 0으로` = 선택한 fbx · 폴더, 2026-12-07) | 메시 1개 fbx의 루트 회전(3ds Max 축 보정 X −90°)을 `Preserve Hierarchy`로 자식에 내린다. 목록 · `[사용 중]` 확인 뒤 적용. **새로 받은 모델에만** (기존 Prop 대부분이 대상이라 프리팹 · 빌더가 깨질 수 있음) |
| `Build Test Module` · `Log Prop Sizes` (메뉴 `APC > Art`) | Prop fbx 모델로 모듈 겉모습을 만드는 시험 도구. 바닥 타일 1장 = 1m, 모듈 1칸 = 10m (타일 10 × 10). fbx마다 import 스케일이 달라 **메시 실제 크기를 재서** 맞춘다. 공용 재질 `Assets/Art/Materials/M_Prop.mat`(`Color_Pallet.png`). fbx 기본 재질은 3ds Max 셰이더 그래프(`PhysicalMaterial3DsMax`)라 텍스처가 없다 → `M_Prop`으로 바꿔 씌운다. import `globalScale`은 모두 1 (`floor1_basic`만 10이던 것을 1로 고침, 2026-11-14) — 바닥 타일 1장 = 1 × 0.3 × 1m. **바뀜** (2026-11-16, M14-2): 바닥 · 도로 · 횡단보도 타일(`floor*` · `*road*` · `*crosswalk*`)은 Scale Factor **2**(2m, 모듈 1칸 = 5 × 5장) — `ModuleFloorEditor`가 팔레트를 읽을 때 맞춘다 |
| `Group Module Children` (메뉴 `APC > Art`, M14-5) | 하차 · 상차 · 반품 모듈 `Content` 자식을 기능 묶음 빈 부모(`TruckDock` · `UnloadSpace` · `ReturnShelf` · `RepackOutputArea`)로 모은다. 규칙은 `ModuleGrouping.Rules`. 이미 묶였으면 그대로 |
| `Background Layout` (메뉴 `APC > Art`, 2026-11-19) | 배경 모듈(`SiteLayout.background`) 배치 창. 팔레트 = `Prefabs/Modules/Background`의 프리팹(상자 안 세로 목록 · 스크롤, [팔레트 높이]로 조절 — 많아져도 창이 안 커짐), 칸 격자 왼클릭 = 놓기(같은 프리팹이면 90° 돌리기) · 오른클릭 = 지우기, 회색 = 부지 6 × 4(못 놓음), [부지 바깥 칸 수] 1~10. [씬 미리보기]를 켜면 편집 중 씬에 배경이 깔린다(저장 안 됨, Play · 창 닫기 때 지움 — 실제 배경은 실행 때 `SiteBackground`). 바뀐 값은 SiteLayout 에셋에 저장(Undo 됨) |
| `Add Module Floor` (메뉴 `APC > Art`, M14-2) | 모든 모듈 프리팹 루트에 `ModuleFloor`를 붙인다. 바닥은 **모듈 프리팹을 열고 루트를 골라 인스펙터에서 칠한다**: 팔레트(바닥 타일 fbx) 고르고 칸 격자 왼쪽 클릭 · 끌기 = 칠하기, 오른쪽 클릭 = 90° 회전, [붓으로 전체 채우기] · [같은 종류 무작위 섞기](이름 끝 숫자만 다른 타일) · [다시 깔기]. 타일은 `FloorArt` 아래 `M_Prop` 재질로 깔리고 **가장 많은 타일 윗면 = 지면 −0.02**(`ArtY`, 연석 · 횡단보도는 차이만큼 솟음 — **바뀜** 2026-12-02: 옛 바닥면 −0.6 기준은 실제 두께 0.3과 달라 윗면이 −0.4였음), 회색 `Floor` 렌더러는 꺼진다(충돌체 그대로) |
| `Build Fur Shells` (메뉴 `APC > Art`, M50-10) | 프로젝트 창에서 fbx를 고르고 실행 → 정점 색 G를 칠한 면에 털 층 메시 `{이름}_Fur.asset`(8겹, `FurShellBuilder.Shells`)을 만든다. 모델을 바꾸면 다시 실행. 재질은 `APC/MatCapToon` + **Fur Shells** 체크(`M_SofaFur`) |
| `P4 Floors` (메뉴 `APC > Setup`, 2026-12-11) | 부지 모듈 프리팹 `FloorArt` 타일을 P4 `Floor_store`로 바꾼다(재질 `M_P4`, 윗면 = FloorArt 로컬 0). 배경 · 벽 있는 방 4곳(사무실 3곳 · 휴게실, `Office Walls` 메뉴가 Floor_inside로 깜)은 뺌. 모듈에서 `ModuleFloor` [다시 깔기]를 하면 옛 타일로 돌아가니 이 메뉴를 다시 돌린다. P4 `Floor_store` · `Floor_inside` · `Wall` · `Wall_curve` fbx는 Read/Write 켬 — 런타임 합치기(`ModuleFloor.Combine` · `SiteWalls.Merge`)가 읽을 수 있게 |
| `Bake Icons` (메뉴 `APC > Objects`, M31-4, 2026-11-30) | `ObjectCatalog` 오브젝트 프리팹을 비스듬히 위에서 찍어 `Assets/Art/Icons/Objects/{id}.png`(256 스프라이트, 바탕 = 상점 카드 크림색)로 굽고 목록 `icon`에 넣는다. 오브젝트를 더하거나 모양을 바꾸면 다시 실행. 새 물류센터 건물은 `Bake Center Icons`(→ `Objects/Center/`) |
| `APC_Test Tool` (메뉴 `APC > APC_Test Tool`, 2026-12-02) | 팔레트 셰이딩 창. 빛 방향 · 밝은 면 / 어두운 면 배율을 정하고 [전체 적용] = `ObjectCatalog` 오브젝트마다 회전 4개 UV0 버퍼(`Art/PaletteShade/{프리팹}.asset`) + 비교 씬 `Lab/PaletteShade/PaletteShade_Compare.unity`(원본 게임 조명 · 0 · 90 · 180 · 270°), 결과 표(꼭짓점 · 충돌 · KB). [게임 프리팹에 적용] = 렌더러 재질 `M_PropUnlit` + `PaletteShade`. 라이트맵 · 새 텍스처 없음. **2026-12-07부터 [게임 프리팹에 적용]은 쓰지 않는다**(소품 재질 `M_Prop` 통일 · 인스턴싱, M41-5) — `M_PropUnlit`은 지웠고 도구가 실행할 때 다시 만듦 |
| `Delete Save` (메뉴 `APC > Save`, M31-9, 2026-11-30) | 게임 세이브 파일(`persistentDataPath/save.json`)을 지운다. 에디터 Play도 세이브를 이어 하므로 처음 상태로 시험할 때 쓴다 (Play 중엔 디버그 패널 `세이브 지우고 다시 시작`) |

**새 모듈 추가 절차**
1. `APC > Module > New Module...` → 이름 · 크기 입력 → 생성
2. 프리팹을 열어 `Content` 아래에 존 · 시설을 넣는다 (좌표 = 모듈 중심 기준, 1칸 = −5 ~ +5)
3. `Assets/Data/SiteLayout`의 배치 목록에 추가: 모듈 · 행 · 열 · 회전 · 해금 레벨 · 비용
4. `APC > Setup > Build Site`

**ㄱ자처럼 직사각형이 아닌 구역 만들기 (같이 해금)**
1. 대표 모듈(예: E2 선반 구역 B)은 평소처럼 배치한다 — 이 배치의 레벨 · 비용 · 패드가 묶음 전체에 쓰인다.
2. 나머지 칸에 빈 타일 `Module_Empty`(1칸, 바닥만)나 다른 모듈을 배치하고 `unlockWith`에 대표 id(`E2`)를 적는다. 묶인 칸에 또 묶어도 된다(사슬).
3. Build Site. 해금하면(`SiteGrid.Unlock` — 묶음 안 어느 id를 넘겨도 같음) 묶음 전체가 한꺼번에 팝 연출로 열린다.
- 더 큰 빈 타일이 필요하면 `New Module`로 n × m 빈 모듈을 만들면 된다 (만들자마자 바닥만 있는 상태).

**규칙**
- 모듈은 **혼자 동작**해야 한다. 씬 오브젝트를 직접 참조하지 않는다 → 씬의 서비스는 `Instance`로 찾고(예: `ContractPopup.Instance`), 모듈 안의 것은 스스로 등록한다(예: `ShelfSlot.All`).
- 모듈 내용은 씬이 아니라 **프리팹**에서 고친다. 씬의 모듈은 프리팹 인스턴스라 자동으로 반영된다.
- 같은 모듈을 여러 칸에 재사용한다 (예: 하차 주차장 = R1C0 · E1, 상차 주차장 = 하차 주차장 모양을 180° 돌린 것).
- 회전해서 붙는 모듈의 바닥 글자는 `FlatLabelAligner`가 카메라 쪽으로 돌려 놓는다.
- 이동 제한은 물리 벽이 아니라 **칸 판정**(`SiteGrid.IsAreaWalkable`)으로 한다. 플레이어는 `PlayerMover`가 이동 전에 확인하고, 알바는 A* 격자가 닫힌 방 칸을 막아 같은 효과를 낸다 (`StaffNav`, 2026-11-26 네비메시 대신).
- 모듈 바닥(`Floor`)만 충돌체를 가진다. 네비메시가 바닥 충돌체로 구워지므로, 걸을 수 있는 면을 새로 만들면 충돌체를 남기고(`BuildKit.Cube(..., keepCollider: true)`), 장식에는 충돌체를 두지 않는다.
- 선반 등 시설은 `BoxCollider` + `NavMeshObstacle`(carve)로 알바 경로에서 피한다. 바닥에 구워지지 않게 `NavMeshModifier`(ignoreFromBuild)를 붙인다. 플레이어도 선반 충돌체에 막힌다. 트럭은 장애물로 두지 않는다 (주차 칸이 부지 밖).
- 알바 프리팹(`StaffWorker`)은 충돌체 · NavMeshAgent가 없다. A* 이동(`NavCrowd`)은 회피가 없다 (플레이어 · 알바끼리 겹쳐 지나감).

### 5.7b 셰이더 · 렌더링

- **`NewAssets` 정리 (2026-12-18)**: 쓰는 것만 남겨 `Art/Model/ClawMachine` · `Truck_Capybara` · `Truck_Shark` · `Capsule`로 옮기고 폴더를 없앴다. 뽑기 기계 fbx는 상위 폴더의 `Materials`를 이름으로 찾아 재질을 붙이므로 `Meshes`와 `Materials`를 떼어 놓지 않는다.
- **모델 폴더 (M22, 2026-11-26)**: 새 모델 = `Art/Model/Prop`(팔레트 `color_pallet.png`, 재질 `M_Prop` · `M_PropFade` · `M_Wall` · `M_WallCutout`), 아직 새 모델이 없는 옛 모델 = `Art/Model/Prop_old`(팔레트 `Color_Pallet.png`, 재질 `M_Prop_Old`). 새 모델로 바뀐 옛 파일은 지운다. 새 fbx 크기는 **가져오기 Scale Factor**로 맞춘다(바닥 · 벽 · 기둥 · 창문 2, `Box_Interaction` 3) — 프리팹 배율은 손대지 않는다. 모델을 바꿀 땐 참조 GUID를 글자로 바꾸고(fbx 안 루트 ID는 같음), 메시 이름이 바뀐 것만 ID를 따로 맞춘다.
  - **색상표(팔레트) 교체 예정** (2026-12-07 사용자 알림, 시기 미정): 소품 색은 재질이 아니라 **팔레트 그림 1장 + 모델 UV**로 정해진다(재질은 폴더당 하나, M41-5). 교체할 때 —
    ① 칸 배치(32px 칸 32 × 32)가 같으면 `Prop/color_pallet.png`를 **같은 파일 이름으로 덮어쓰기**(GUID 유지) → `M_Prop` · `M_PropFade` · `M_Wall` · `M_WallCutout`이 저절로 따라옴, fbx 다시 가져오기 · 프리팹 수정 없음.
    ② 칸 배치가 바뀌면 모델 UV가 옛 칸을 가리켜 색이 틀어짐 → 새 팔레트에 맞춰 다시 내보낸 fbx가 함께 와야 한다. 칸 크기를 읽는 코드도 고침: `Site/SiteBackground`(`Cells = 32`) · `Editor/ApcTestTool`(`CellPx = 32`).
    ③ 옛 모델(`Prop_old`)까지 한 팔레트로 합쳐지면 `M_Prop_Old` · `PropPalette` · `LogisticsConfig.legacyPropMaterial`을 지우고 `FlatMaterialImport`의 Prop_old 줄을 `M_Prop`으로 → 소품 재질 1개.
    새 그림을 덮어쓸 때 텍스처 가져오기 설정(필터 · 압축 · 밉맵)이 옛 그림과 같은지 본다.
- 추가 렌더 패스는 렌더러 에셋(Render Objects 피처) 대신 코드로 넣는다 — `Visuals/OutlinePasses`처럼 `beginCameraRendering`에서 `EnqueuePass`. 같은 LightMode를 피처로도 넣으면 두 번 그려진다. **렌더러 피처는 0개**(2026-12-05, 최적화 2차 4.1) — 옛 화면 전체 후처리 `DayTint`(Full Screen Pass, 깊이 복사)는 지웠다. 깊이 · 색 텍스처를 요구하는 것을 Mobile 렌더러에 넣지 않는다.
- **빛 없는 월드 셰이더 (2026-12-05, 최적화 2차 4.1)**: 월드 재질은 `APC/Flat`(`Shaders/APC_Flat.shader`), 파티클은 `APC/ParticleFlat`, 캐릭터는 `APC/Toon`. 셋 다 게임 Light를 읽지 않고 끝에 시간대 · 파산 색(`Shaders/APC_DayTint.hlsl`의 `ApplyDayTint`, 값은 `DayLighting`)을 곱한다. 새 재질에 URP Lit · Unlit · Particles를 쓰지 않는다. P4 벽 재질 `M_P4Wall`(외벽 · 사무실 방 벽 · 문 · 하차 · 상차장 `Exit`)은 APC/MatCap에 **`_WALL_GRADIENT`를 끈다** (2026-12-11 사용자) — 그라데이션은 팔레트 u &lt; 0.2 면을 베이지로 덮는데 P4 벽 면 u가 0.17이라 P4 색이 사라졌다. URP/Lit은 Play 중 방향광이 꺼져(`CameraRig`) 어둡고 컷아웃도 안 돼 되돌림.
  - 캡슐은 Shader Graph 두 개(`Shaders/Capsule/CapsuleClear` · `Matte` + 서브 그래프 `WindowReflection`, 2026-12-18 사용자) — Unlit 타깃, 시간대 색은 Custom Function 노드로 `ApplyDayTint`를 부른다. 변형이 약 400개씩(손으로 쓴 `APC/Flat`은 12)이라 그래프를 더 늘릴 땐 빌드 크기를 확인한다. 굴절(Scene Color)은 Opaque Texture가 꺼져 있어 쓰지 않는다.
  - 벨트 삼각형은 `APC/BeltArrow`(`M_BeltArrow`, 2026-12-13) — 텍스처 · `_Time` 스크롤 대신 `ConveyorBelt`가 벨트마다 재질 사본의 `_Offset`을 올린다(벨트마다 따로 멈추고, 상자와 속도가 같게). 색 · 간격 · 크기는 재질 에셋에서 바꾼다. 큐 `Transparent-30`(그림자 판보다 먼저).
  - **오브젝트 컷아웃** (2026-12-28, 옛 선반 컷아웃): 벽이 아닌 오브젝트는 `WallCutout.Occluders.cs`가 플레이어를 가릴 때만 `CutShelf`로 재질 사본을 켜고 끈다(늘 켜면 큰 면이 픽셀 버리기로 그려짐). 렌더링 레이어 비트 8 = 이 방식. 선반은 뺌 — 뺄 것은 `Excluded`에. 구멍이 되는 셰이더: `APC/SoftTone` · `ToyTone` · `PropTone` · `MatCap` · `MatCapToon` · `Matte` · `Flat` · `Toon`. 새 셰이더를 쓰는 오브젝트는 `_WALL_CUTOUT`을 넣고 `CutoutCopy` 목록에 더해야 뚫린다.
  - **직교 카메라 near = −50** (`CameraRig.OrthographicNear`, 2026-12-13): 0.3이면 줌인 · 화면 아래쪽에서 높은 선반이 잘려 속이 보인다. 다른 것보다 앞에 보여야 하는 월드 물건은 카메라 쪽으로 당기면 된다(화면 자리 · 크기 그대로) — 용량 글자 14m(`Shelf.LabelPull`), 끄는 알바 30m. 당긴 자리가 near(카메라 뒤 50m)를 넘지 않게.
  - `APC/Flat` 키워드: `_LAMBERT`(옛 Lit 모습 — 주변광 + `CameraRig`가 넣는 가상 빛 `_APC_ShadeDir` · `_APC_LightColor`), `_WALL_GRADIENT`(M_Wall), `_VERTEX_COLOR`(`DecalBatch` 원판), `_WALL_CUTOUT`(`WallCutout.CutoutCopy`가 실행 중 켬 → `multi_compile`). 나머지 셋은 `shader_feature_local`이라 **에셋 재질 하나가 켜 둬야 빌드에 들어간다**. 반투명은 `_SrcBlend` · `_DstBlend` · `_ZWrite` 값으로만.
  - 씬 방향광은 지우지 않고 **바닥 그림자에만 쓴다**(2026-12-24, 옛: Play 중 끔). 셰이딩은 `CameraRig`가 시작 때 읽은 색 · 방향을 전역으로 넣고, Play 중 방향광 자체는 그림자 방향(`SunShadows.Rotation`)으로 돌린다. 하늘은 `DayLighting`이 카메라를 단색 지우기로 바꾼다(절차 스카이박스는 빛을 읽어 갈색이 됨).
  - `Art/Model/Prop` fbx는 가져올 때 `Editor/FlatMaterialImport`가 **재질을 만들지 않고**(Material Creation Mode None) 모든 슬롯에 `M_Prop`을 입힌다 — 새 fbx도 자동. `Art/Model/Prop_old` fbx도 같게 모든 슬롯 `M_Prop_Old`(2026-12-07). **바뀜** (2026-12-11, M47-1): 폴더 `Prop` → `Prop_1`(사용자 이름 바꿈, 에디터 도구 경로도 `Prop_1`), 새 `Art/Model/Prop_2`(수정본 상자 · 선반 · 트럭 30개) fbx는 모든 슬롯 `M_Prop2`(`M_Prop` 복사 + 팔레트 `Prop_2/Color_P.png`) — 셰이더 `APC/MatCapToon` + 외곽선도 `M_Prop`과 같게(2026-12-12), `M_Prop` 값 · 셰이더를 바꾸면 `M_Prop2`도 같이 (셰이더가 다르면 `PropPalette.Pick`이 `M_Prop`으로 갈아 끼워 색이 틀어짐) · 애니메이션 가져오기 끔. Prop · Prop_old 폴더에 재질 에셋을 따로 만들지 않는다. 에디터 빌더(`BuildKit` · `ArtModuleBuilder` · `OfficeWalls` · `ApcTestTool`)도 `APC/Flat`으로 만든다.
  - **소품 재질은 `M_Prop` · `M_Prop_Old` 두 개만** (2026-12-07, M41-5) — 프리팹에서 fbx 내장 재질 · `M_PropUnlit`을 쓰지 않고, `PaletteShade`(렌더러별 정점 버퍼)를 게임 프리팹에 붙이지 않는다(인스턴싱이 안 묶임). 예외: 사무실 방 벽은 `M_OfficeWall`(M_Prop 복사본 + `_WALL_GRADIENT`, 2026-12-07 M41-8) — 바깥 벽과 같은 그라데이션.
  - **GPU Resident Drawer 켬** (2026-12-07, M41-5): 렌더러는 Forward+여야 하고, 그래픽 설정 BRG 변형 `Keep All`. 새 월드 셰이더는 `APC/Flat`처럼 `#pragma multi_compile_instancing` + `#include_with_pragmas ".../DOTS.hlsl"` + `UNITY_VERTEX_INPUT_INSTANCE_ID` · `UNITY_SETUP_INSTANCE_ID`(픽셀에서 `UNITY_MATRIX_M`을 읽으면 픽셀에도)를 넣는다. 묶이려면 `MaterialPropertyBlock`을 쓰지 않는다.
  - **더미 상자는 직접 인스턴싱** (2026-12-22, 리팩터링 R9-2): 진열대 · 보관소 · 금 더미에 앉은 상자와 벨트 위 상자는 GameObject가 아니라 `CargoRenderer`가 `Graphics.RenderMeshInstanced`로 그린다(GPU Resident Drawer를 거치지 않음). 상자 모델 재질(`M_Prop` · `M_Prop_Old` · `M_Prop2` · `M_Cardboard` · `M_Tape`)은 **에셋에서 Enable GPU Instancing을 켠다**(2026-12-23 — 런타임 사본만 켜면 Strip Unused로 빌드에 변형이 없어 기기에서 안 보였다, `CargoMaterialTests`), 컷은 `WallCutout.CutoutOf` + `ShelfLayer`. 상자 모델에 새 렌더러 · 재질을 넣으면 `CargoRenderer.LookOf`가 읽는 것(켜진 `MeshRenderer`, MPB, 그림자 · 레이어)만 반영된다 — 스킨 메시 · 파티클은 더미에서 안 보임
  - **GLES3 검은 물체와는 무관** (2026-12-15): Vulkan 없는 기기(fuffi 17 pro)에서 벽 · 기둥이 검게 그려지는 문제를 GRD 끈 빌드로 시험 → 그대로라 다시 켬(S20 Vulkan은 정상). logcat 결과: 기기 = NAV X1(MT6763), **Mali-G71 MP2 · 드라이버 r20p0, 실제로는 Vulkan으로 돎**. GLES3 전용 빌드(`Proto_AP_1.0.8_GLES.apk`, 첫 실행 ANR 한 번)에서도 그대로 → 그래픽 API 무관, 이 GPU에서 셰이더 계산이 튐. 검은 것 = 화면 밖까지 뻗은 거대 삼각형(정점 NaN · 무한대 의심)이고 컷아웃 구멍이 뚫림 → 외곽선 끈 시험 빌드(`Proto_AP_1.0.8_noOutline.apk`)에서 사라짐 → **외곽선 헐 확정**. 고침: `APC_Outline.hlsl` `OutlineDir`(길이 1e-8 ~ 1e8 밖 · NaN이면 0) — 헐 노멀 정규화를 이것 한 번으로, `SafeNormalize`(FLT_MIN 바닥이 옛 Mali에서 0 벡터에 NaN 의심) · `Transform…Normal` 기본 정규화 안 씀. uv3 부드러운 노멀은 길이² 0.25 ~ 4일 때만. 에디터 외곽선 그대로. fuffi(`Proto_AP_1.0.8_outlineFix.apk`, Vulkan) 입고 쪽 같은 자리에서 검은 삼각형 사라짐 · 외곽선 정상 (2026-12-15). 다른 옛 GPU 기기는 안 봄
  - **규칙**: 정점 셰이더에서 0이 될 수 있는 벡터는 `SafeNormalize` 대신 길이 검사 후 정규화 (`OutlineDir`처럼)
- **동적 배칭 켬** (2026-12-15, `Mobile_RPAsset`): SRP Batcher가 못 묶는 작은 메시(TMP 글자 — 개수 글자 · 방 표지판)를 같은 재질끼리 한 드로로. 따라가기 Batches 198 → 184. 재질 사본(`(Instance)`)이 생긴 글자는 안 묶인다.
- **메시 LOD** (2026-12-15): 트럭(`Truck_*`) · 선반(`Shelves_*`) fbx Import `Generate Mesh LODs` 켬, 최대 LOD 3(4단계, 예: 선반 1,266 → 640 → 320 → 191 삼각형). 정점 버퍼는 공유라 정점 수 통계는 그대로, 삼각형만 준다. 새 큰 모델도 같은 설정.
- **저사양 등급** (2026-12-15): `Visuals/GraphicsTier` — RAM 4GB 이하 기기는 실행 때 렌더 배율 0.65 · 외곽선 Mask 끔. RAM이 넉넉해도 실제 프레임이 24fps 아래로 20초 이어지면 그때 내린다(2026-12-18, `임시`). 렌더 에셋 값을 실행 중 바꾸는 코드는 에디터에서 돌리지 않는다(자산이 저장됨).
- **스크립트를 고친 뒤엔 컴파일을 끝내고 Play** (2026-12-05): Play 중에 컴파일되면 도메인 리로드로 정적 값이 비어(컨테이너 `Spawn.Resolver` null) NRE가 쏟아진다. 컴파일 직후 바로 Play해도 같은 증상이 가끔 난다 → Stop 후 다시 Play. MCP는 `refresh_unity` 컴파일 → Play.
- 캐릭터 · 구조물 셰이더 교체는 Play 중 재질 사본으로 한다 (`CharacterToon` · `WallCutout`). 실행 코드에서 `Shader.Find`를 쓰지 않고 재질 참조로 셰이더를 빌드에 넣는다.
- **정해진 몇 색으로 칠하기** (2026-12-18): 품목 색처럼 색 수가 정해진 것은 `MaterialPropertyBlock` 대신 `Visuals/TintedMaterials.Apply`(색마다 공유 재질 하나). 매 프레임 바뀌는 색에는 쓰지 않는다(재질이 계속 늘어남).
- **아트 납품 검사** (2026-12-18): 새 모델 · 텍스처를 받으면 폴더를 고르고 `APC/Art/Check Delivery`. 기준 `임시`: 삼각형 2,000(트럭 · 캐릭터 3,500) · 텍스처 원본 1024px 이하, 2의 거듭제곱 · 이름은 영문으로 시작해 영문 · 숫자 · `_` · 재질은 `APC/` 셰이더(캐릭터 fbx는 실행 중 바뀌므로 안 봄).
- **장난감 재질 톤 비교** (2026-12-21, 브랜치 `TA`): `APC/Lab/Build ToyLook Compare` → `Lab/ToyLook/ToyLook_Compare.unity`(Soft · Mid · Vivid 세 열). 톤 값은 `Art/Materials/Toy/`의 `M_Toy_Soft` · `M_Toy_Vivid`에서 고친다(변형 재질이 따라감).
- **소품 재질 = `APC/SoftTone`** (2026-12-23 사용자, 언릿 · 부드러운 명암, 옛 3톤 `APC/PropTone`): 새 소품 재질은 이 셰이더로 만든다. 메뉴 `APC/Art/Apply SoftTone`이 정해진 뿌리 재질과 자식을 바꾼다. 퍼즐 바닥(스펀지)만 `APC/ToyTone` = PropTone + `ToySurface.hlsl`, 무늬 색은 **선형 값**으로 적는다. 새 월드 셰이더는 `DepthOnly`와 `DepthNormals` 패스를 **둘 다** 넣는다 — PC 렌더러는 SSAO 때문에 깊이를 `DepthNormals`로 만들어, 없으면 손그림 외곽선이 안 나온다. 셰이더 이름은 `WallCutout`의 목록에도 넣는다.
- **장난감 표면** (2026-12-24 사용자, `APC/SoftTone`의 `Toy Surface`): 재질에서 켜고 `Kind`(나무 · 플라스틱 · 스펀지 · 골판지) · `Pattern Size`(m) · `Gloss`를 고른다. 텍스처 없이 셰이더가 그리고, 끈 재질에는 비용이 없다(키워드 `_TOY_SURFACE`). 나무는 흰색 · 회색 팔레트 칸만 나무 색으로 바꾸고 진한 색은 칠한 나무로 남긴다. 한 메시 안에서는 종류를 나눌 수 없다 — 다르게 입힐 부분은 모델에서 메시를 나눈다. 재질: `M_Toy_Wood`(선반), `M_Landmark_Wood` · `_Plastic` · `_Cardboard`(`M_Prop5` 자식), `M_Train_Red_Wood` · `M_Train_Yellow_Wood` · `M_Train_Car_Wood`(기차 전용). `M_Rail_Tie`는 `M_Toy_Wood`의 자식이라 나뭇결이 같이 나온다. `Sponge`는 퍼즐 바닥과 같은 엮은 무늬(`ToySponge`)다.
- **`APC/SoftTone` 그늘 = Hue Shift** (2026-12-28 사용자, 옛: 곱하기): 명암 · AO · 바닥 색의 곱을 `shade` 하나로 모아 `ShadeColor`가 한 번에 입힌다. 진한 색은 색상을 `_ShadowColor` 쪽으로 최대 `_HueShift`(0.04 `임시`, 1 = 한 바퀴)만큼 돌리고 명도는 `shade`의 가장 큰 채널만큼만 낮춘다. 채도가 낮으면 옛 곱하기와 섞는다. `_ShadowColor`를 회색으로 두면 색상이 없어 빨강 쪽으로 돈다 — 색이 있는 값을 쓴다. 1을 넘는 색은 가장 큰 채널로 나눠 색상을 지킨다.
- **`APC/SoftTone` 색상 돌리기** (2026-12-30 사용자): 재질에서 `Hue Turn`을 켜고 `_HueTurn`(0 ~ 360도)을 넣으면 텍스처 색의 색상이 돈다. 채도는 `_HueTurnSaturation`(1 = 그대로)을, 밝기는 `_BaseColor`를 곱한다. 그늘용 `_HueShift`와 다른 값이다. 실행 중에 사본만 켜면 빌드에 변형이 없다 — 재질 에셋에서 켠다. 지금은 분류기 별(`Material #46 1`)만.
- **`APC/SoftTone` 변형** (2026-12-28 사용자): 안 쓰는 계산은 세기 0이 아니라 재질 체크로 뺀다 — `Hue Shift Off`(회색 · 윗면만 보이는 바닥, 팔레트 재질은 켜 둠) · `Edge Off`(uv2 모서리 데이터가 없는 메시만 쓰는 재질) · `Rim Light`(쓰는 재질만 켬). `Edge Off` 재질을 모서리 데이터가 있는 메시에 입히면 밝은 선이 안 나온다. 코드로 켤 때는 값과 `EnableKeyword`를 같이 넣고, 나중에 색을 칠하는 재질(`TintedMaterials` · 프로퍼티 블록)에는 `Hue Shift Off`를 쓰지 않는다.
- **`APC/SoftTone` 값** (2026-12-23): 세기는 재질마다 `_EdgeStrength` 0.5(uv2 모서리 거리로 밝은 선) · `_AoStrength` 0.9(정점 색 A = AO, 1 = 트임) `임시`, 림은 재질에서 `Rim Light`를 켠 것만(공 0.25 · `M_Landmark_Plastic` 0.18, 2026-12-28). 정점 색 A는 AO 전용 — 다른 뜻으로 쓰지 않는다. 데이터가 없는 메시(코드로 만든 벽 등)는 두 효과가 없을 뿐이다. `_RampEnd`를 0.6 아래로 내리면 상자의 보이는 세 면이 한 색이 된다. AO는 `AoBake`가 fbx를 가져올 때 굽는다(규칙을 바꾸면 `FlatMaterialImport` 버전을 올림).
- **물체별 질감 소품 = 셰이더 그래프 5종, `Shaders/Props/`** (2026-12-31 사용자, 시험): `APC/APCClay`(매끈, 잔털 결 `Grain Strength` 기본 0) · `APCMetal`(하늘 · 바닥 두 색 반사 + 반짝임, 환경맵 없음) · `APCWood`(`APC/SoftTone`과 같은 나무 결 — 회색 · 흰색은 나무 색, 진한 색은 칠한 나무) · `APCFur`(보송한 털) · `APCPlush`(봉제 인형: 솜털 + 천 결 + 봉제선 · 실땀). 그늘 · AO · 모서리 · 시간대 색 · 벽 구멍은 다섯이 같고, 그 함수는 `PropCommon.hlsl` 하나라 식은 한 번만 고친다. 그래프 연결과 기본값은 다섯에 따로 있다. 새 종류는 이름을 `APC/APC…`로 지으면 `WallCutout`이 알아서 뚫는다. **털**(`PropFur.hlsl` `FurStrand`): 가닥이 노멀 쪽으로 서고 `Droop`만큼 처진다. 셸 메시 없이 픽셀에서 원뿔을 풀어 그리므로 모델을 따로 굽지 않는다. `Fringe`는 윤곽을 털 모양으로 깎고(모델 밖으로 나오지는 않고 안쪽으로 깎인다), `Bleed`는 텍스처 무늬 경계를 가닥 모양으로 가른다. 그래프의 Alpha 연결을 끊으면 외곽선 · SSAO가 깎기 전 윤곽에 남는다. 길이가 굵기의 6배를 넘으면 가닥이 빠지기 시작한다. 길이 · 굵기는 미터: 게임 기본 화면은 1m가 약 30픽셀(PC 게임 뷰) ~ 64픽셀(1080 × 1920)이라 굵기 0.03m 아래는 뭉개져 매끈해진다. **봉제선**(`PropPlush.hlsl`): 물체 경계 상자 가운데를 지나는 평면이 겉면과 만나는 줄이다. `Seam Direction`(물체 축: 1,0,0 = 좌우로 가름 · 0,0,1 = 앞뒤로 가름)과 `Seam Offset`으로 옮긴다. 한 재질에 한 줄. 데이터는 `APC/SoftTone`과 같다(정점 색 A = AO, uv2 = 모서리 거리). 정점 색이 (0,0,0,0)인 메시는 `Baked AO Strength`를, uv2가 모서리 거리가 아닌 메시(Unity 기본 도형)는 `Edge Width`를 0으로 둔다. 그늘은 따뜻한 갈색 — 청보라 그늘(GDD 14.1)은 `APC/SoftTone`이 맡는다. 시험 재질은 `M_Clay_Sofa` · `M_Clay_Rest`. 재질의 셰이더를 이것으로 바꾸면 그때의 기본값이 재질에 저장되므로, 나중에 그래프 기본값을 바꿔도 따라오지 않는다. 비용이 약 2 ~ 4배라 바닥 · 벽에는 쓰지 않는다. Fur · Plush는 앞면만 그린다(`Render Face` Both면 깎인 틈으로 뒷면이 비친다). 모델 밖으로 실제로 튀어나온 털은 `APC/MatCapToon`의 `_FUR`.
- **캐릭터 텍스처 알파 = 그늘 마스크** (2026-12-31 사용자): 0 = 따뜻한 그늘(얼굴 · 피부는 늘 0), 1 = 차가운 그늘. PSD의 **첫 알파 칸**에 넣거나, 같은 이름의 압축 안 한 32비트 TGA를 `Art/Model/Worker`에 함께 둔다(`CharacterShadeMask`가 가져올 때 옮김. TGA를 나중에 넣었으면 PSD를 Reimport). 값은 재질의 `_ShadowWarmColor` · `_ShadowCoolColor` · `_WarmShadeStrength`(알파 0의 그늘 세기), 가장자리 잔털 빛은 `_FuzzStrength`(기본 0 = 매끈) `임시`.
- **새 물류센터 임시 모형** (2026-12-28): 메뉴 `APC/Art/Build Center Props`가 `Prefabs/Center/`의 모형과 `ObjectCatalog_Castle`의 줄을 만든다. 실제 모델이 오면 `CenterPropBuilder.Props`에서 그 줄을 지운다(젠가 · 크레인 · 작업대는 지움) — 남은 줄은 누를 때마다 다시 덮는다.
- **실제 모델 끼우기** (2026-12-29): 기존 프리팹의 뿌리 · 스크립트 · 존은 두고 `Art` 아래에 `Prefabs/P6/` 프리팹을 중첩한다. P6 프리팹을 고치면 따라온다. 모델을 바꾼 뒤 `APC/Objects/Bake Center Icons` · `APC/UI/Bake MiniMap Icons`를 다시 굽는다.
- **장난감 성 맵** (2026-12-23 사용자): 성 모델은 메뉴 `APC/Art/Build Castle`이 코드로 만든다(`Art/Castle/` · `Landmark_Castle.prefab`). 시작 세트(`CenterMap.Start`)나 `CenterLevel.csv`를 고치면 `NewGame`을 열고 `APC/Setup/Bake Center Site` → 씬 저장 → `APC/Test/전체 맵 자가 점검`. 성 크기는 `CastleBuilder.Sizes`(단계별 배율) — 바꾸면 같은 파일의 충돌체 `bodies`도 맞춘다. 전체 맵 두 씬은 손그림 외곽선이 없는 렌더러(`*_Renderer_Light`)를 쓴다.
- **기차역 건물** (2026-12-28 사용자 그림 2 — 지금 게임은 `P6/Train Station`을 쓰고 이 프리팹은 쓰는 곳이 없다): 메뉴 `APC/Art/Build Station`이 코드로 만든다(`Art/Station/` · `Prefabs/Full/Station_Building.prefab`, 메시 1 · 재질 1, 정점 19,912 · 삼각형 19,538). 크기는 `CastleBuilder.StationSize`(6 × 4m, 높이 3.7m) `임시`. 프리팹이 있으면 메시 · 재질만 바뀌므로 크기를 바꾸면 충돌체는 프리팹에서 맞춘다. 재질 `M_Station`은 소품 중 예외로 `APC/Toon`(`M_Toon`의 변형, 사용자 요청) — `M_Toon` 값을 바꾸면 따라간다. 그늘 채도 `_ShadowSaturation`만 1.3 `임시`로 따로 둔다(2.5면 원색 그늘이 형광색).
- **퍼즐 바닥** (2026-12-22 사용자): 원본 `Art/Model/Floor/Floor_test.fbx`(2m = 1m 퍼즐 4개)를 `Scale` 8배로 키워 퍼즐 1개 = 8m. 모델이나 `Scale`을 바꾸면 메뉴 `APC/Art/Build Puzzle Floor`로 다시 굽는다 → `PuzzleFloor_Near0 ~ 15`(12m 구역, 정점 약 500) · `PuzzleFloor_Far`(정점 4) · `PuzzleFloor_Pieces.png`(한 벌의 몇 번째 조각인지), 재질 `_ToyScale` = 퍼즐 크기. 번호 0 ~ 15 = 구역 자리(x % 4 + z % 4 × 4) — 퍼즐 한 벌(16m)이 구역(12m)과 안 맞아 잘라 둔 것. 퍼즐 경계는 월드 x · z = 6m + 8m × n(`Shift` 12m, 2026-12-23) — 바꾸면 셰이더 `puzzleUV`의 18도 같이. 구운 직후 첫 Play는 바닥이 한 색으로 보일 수 있다(다시 Play하면 정상). `Scale`을 바꾸면 `Phases`(구역 몇 칸마다 되풀이되나)도 맞추고, 메시 수가 달라지면 `FloorChecker.puzzle`에 다시 넣는다. 색은 `M_Toy_Sponge`의 Piece A · B · C에서 바꾸고, 셰이더가 조각의 월드 자리로 셋 중 하나를 뽑는다(늘 같은 배치). 정점 색 RGBA = 한 벌의 조각 번호 비중(홈은 0.8, 모두 0이면 번호 텍스처를 읽음). 홈과 모든 윗면 높이는 0으로 맞추고(모델의 두 메시 윗면이 0.8mm 다르다) 받침 판은 1mm 아래 — 더 깊으면 손그림 외곽선이 이음매를 검은 점으로 그린다.
- **옛 소품 재질 = 중간 톤** (2026-12-21, 브랜치 `TA`): 옛 `APC/MatCapToon` 재질은 전부 `APC/Matte` + 위 두 재질의 Material Variant(공 · `M_Tape` = Vivid, 나머지 = Soft). 새로 생긴 MatCapToon 재질은 `APC/Lab/Apply ToyLook Mid To All MatCapToon`으로 바꾼다. CapsuleMatte에는 털(`_FUR`) · 벽 그라데이션(`_WALL_GRADIENT`) · 외곽선 패스가 없다.
- **툰 그늘 경계** (2026-12-21): `APC/Matte`의 `_ShadeStart`(시작) ~ `_ShadeSoftness`(끝). 두 값이 가까울수록 또렷하다. 시작 0 · 끝 1 = 옛 부드러운 그늘. 그늘 진하기는 `_ShadeTint` · `_ShadeColor`.
- **uv2 주의** (2026-12-21): `APC/Matte`는 uv2를 내부 구분선 값으로 읽는다. uv1만 있고 uv2가 없는 메시는 Unity가 uv1로 채워 면 전체가 구분선 색이 된다. 벽 그라데이션 uv1(y = 2 · 3)은 `CreaseLine.hlsl`이 걸러 낸다 — 그 밖의 uv1을 직접 굽는 메시는 uv1을 빼거나 uv2를 채운다.
- **손그림 외곽선** (2026-12-21): `Shaders/SketchOutline.shader` + `Art/Materials/Toy/M_SketchOutline`(색 · 폭, 값 `임시`, 끊김 없음). `Mobile_Renderer` · `PC_Renderer`의 Full Screen Pass 피처 `SketchOutline`(투명 그리기 전, Depth 요구)이 화면 전체에 1드로로 그린다 — 캐릭터 · 뽑기 기계에도 나오고 두 씬 모두 적용. 끄기 = 피처 체크 해제. 정사영 카메라에서만. 옛 `OutlinePasses`(물체마다 그리는 검은 외곽선)와 따로다. Mobile은 이 피처 때문에 깊이 텍스처를 새로 만든다 — 실기기 측정 전.
- **외곽선 켜고 끄기** (2026-12-18): `OutlinePasses.Enabled` 한 곳(기본 끔 `임시`, 실행 중에는 디버그 메뉴 Site). 새 외곽선 재질은 관찰 전용 `OutlineOuter` 패스를 꺼 둔다(`SetShaderPassEnabled`) — 켜 두면 외곽선을 꺼도 검은 테두리가 남는다.
- **내부 구분선** (2026-12-18): 재질의 `_CreaseColor`(제 색에 곱함) · `_CreaseWidth`(0 = 끔)로 조절 — 소품은 `M_Toy_Soft` · `M_Toy_Vivid` 두 개만 고치면 된다(2026-12-21 밝은 선 → 옅은 보랏빛 선, 상자와 같은 값). 손그림 끊김은 `Shaders/CreaseLine.hlsl`의 `APC_CREASE_BREAK_SCALE`(간격 3) · `APC_CREASE_BREAK_AMOUNT`(정도 0.37) `임시`, 모든 재질 공통. 선 자리는 `Prop_1 · Prop_2 · Prop_old` fbx를 가져올 때 uv2에 굽는다 — 정점 수가 약 1.5배. 다른 용도로 uv2를 쓰지 않는다. 바닥 · 벽(`M_PropFloor` · P4), 기본 큐브, 캐릭터에는 없다.
- **투명한 것을 많이 놓을 때** (2026-12-18): 투명 렌더러는 GPU Resident Drawer가 묶지 않아 하나 = 1드로. 캡슐 뚜껑처럼 `Graphics.RenderMeshInstanced`로 모아 그린다(재질 GPU Instancing 켬).
- 외곽선 스텐실 그룹: 일반 1~126(16의 배수 피함), 관찰 255. 새 외곽선 재질(`APC/OutlineStencil` · `APC/Toon`)을 만들면 `APC/Art/Validate Outline Materials`를 실행한다 (관찰 그룹만 `OutlineOuter` 켬).
- 캐릭터 툰은 손으로 쓴 HLSL `APC/Toon`(2026-11-24, Shader Graph에서 옮김 — 변형 17,492 → 9). 외곽선 3패스가 같은 셰이더에 있어 외곽선 슬롯을 따로 붙이지 않는다. 툰 그래프를 다시 만들지 않는다. 월드 높이 자르기 `_ClipY`(2026-12-10, 기본 100000 = 끔)는 MPB로만 넣는다 — 정점을 그 높이로 누르는 방식이라 본체 · 외곽선 · 그림자 패스가 모두 `APC_OUTLINE_WS` 매크로를 거친다(`APC_Outline.hlsl`의 기본은 그대로, `APC/OutlineStencil`은 안 씀). 실행 중 찌그러뜨리는 모델 fbx(`Box_Interaction`)도 Read/Write를 켠다. 안쪽 선은 그룹을 나눠 켜지 않고 **카메라 거리로** 켠다(2026-12-10): 렌더러 원점이 `_InnerLineDistance`(M_Toon에서 사본으로 복사, 기본 25m)보다 가까우면 OutlineMask를 안 그려 안쪽 선이 생기고, 멀면 실루엣만 — 값은 M_Toon에서 조정한다. 관찰(255)은 거리와 상관없이 마스크를 그린다(바깥 테두리가 몸 위에 안 번지게).
- **이펙트 (2026-12-17)**: 한 번 터지는 파티클은 `Instantiate` · `Destroy` 대신 `APC.Vfx.VfxPool.Play(프리팹, 위치)`로 부른다(풀, 화면 밖이면 안 터짐 · 줌아웃이면 `showZoomedOut` 큰 것만). Looping 프리팹은 `emitTime`을 꼭 준다. 많은 사람에게 붙는 이펙트는 사람마다 파티클을 붙이지 않고 `Footprints`처럼 공용 파티클 하나에 `Emit`(드로가 사람 수만큼 늘지 않게).
- 렌더러: Mobile · PC 모두 Forward+ (Deferred 아님) — Mobile은 2026-12-07 GPU Resident Drawer 때문에 Forward에서 바꿈.
- 그림자 (**바뀜** 2026-12-24 사용자, 옛: 구운 그림자 + 블롭): **방향광 실시간 그림자**. 두 RPAsset `Main Light > Cast Shadows` 켬 · 2048 · 캐스케이드 1 · 바이어스 0, 네 렌더러 `Transparent Receive Shadows` 켬. 물체는 언릿이라 그림자를 받지 않고, 바닥 판(`APC/FloorShadow`, `Visuals/SunShadows`) 하나가 받는다. 그림자 거리는 `SunShadows`가 화면 크기에 맞춘다. **새 월드 셰이더는 `ShadowCaster` 패스를 넣는다**(`Shaders/ShadowCaster.hlsl`) — 없으면 그림자가 안 생긴다. 새 소품은 `Cast Shadows`를 켜 두면 되고, 벽(`SiteWalls` · 방 `Walls` · `WallFadeTarget`)은 코드가 끈다. 새 캐릭터 · 탈것은 `BlobShadow.Attach`도 붙인다 — 저사양 등급(`GraphicsTier.Low`)은 실시간 그림자 대신 블롭만 보인다. 블롭 · 알바 역할 원판은 `Visuals/DecalBatch`가 종류마다 메시 하나로 그린다. 파산(불 꺼짐)이면 공장 안 그림자는 안 그린다.
- 모듈 바닥 타일은 실행 중 `ModuleFloor.CombineTiles`가 머티리얼별 한 메시로 합친다 (2026-11-26, 배치 줄이기). **바닥 타일 fbx는 Import 설정 Read/Write를 켠다** — 꺼져 있으면 기기에서 합치지 못하고 타일마다 따로 그린다. 부지 벽 · 기둥 · 창문 fbx도 켠다(`SiteWalls.Merge`, 2026-12-05). 컷아웃에 뚫리는 건물 fbx도 켠다(`CutoutCap`이 잘린 면을 만듦, 2026-12-30). 실행 중 합친 메시는 `UploadMeshData(true)`로 CPU 사본을 버린다(다시 읽지 않는 것만). 모듈은 재배치로 움직이므로 에디터 Static · 정적 배칭은 쓰지 않는다.
- 전역 셰이더 색(`Shader.SetGlobalColor`)은 `color.linear`로 넘긴다 (Linear 색 공간). `Material.SetColor`와 달리 sRGB → 선형 변환을 안 해 색이 밝고 흐려진다 (`SiteWalls.ApplyGradient`, 2026-11-24).

### 5.8 문서

- 스크립트를 추가 · 삭제하거나 역할이 바뀌면 **같은 커밋에서** [Wiki.md](Wiki.md)의 해당 항목(역할 · 동작 · 연결 · 주의)을 고친다.

## 6. 검토 중

| 항목 | 메모 |
|---|---|
| Cinemachine | 쿼터뷰 추적 + 부지 경계 제한(`CinemachineConfiner`)을 직접 구현하지 않아도 됨. 자유 이동 모드와 카메라 전환 구조 필요 |
| UniTask | 프로토타입에서 제외. 본 개발에서 비동기 흐름(서버 통신, 에셋 로딩, `WhenAll`)이 많아지면 재검토 |
| ObservableCollections.R3 | 주문 큐처럼 목록 변화를 UI에 바인딩할 때 |
| `Assets/Packages/` 커밋 여부 | NuGet 복원 결과물. 오프라인·CI 안정성을 위해 커밋 권장 |
| 라이트 베이킹 (2026-12-01) | 부지가 실행 중 조립돼 씬 굽기 불가 → 프리팹마다 굽고 실행 중 등록(`Lab/LightBaking`, 실험). 적용하면 Graphics `Lightmap Stripping` Automatic → Custom, 쓰는 fbx `Generate Lightmap UVs` 켜기, Android 라이트맵 인코딩 Normal → Low(dLDR) 검토. |

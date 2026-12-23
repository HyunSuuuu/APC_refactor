# APC_proto 최적화 정리 (알파 적용용)

> 작성 2026-11-27. 출처: main 브랜치 다른 작업자 커밋(1.6절) + `proto-optimize` 브랜치 perf 커밋 19개 + Claude Code 세션 6개(저사양 기기 성능 최적화 · GUI 부하 및 GC 할당 분석 · 모바일 빌드 최적화 목록 · CPU 사용량 분석 · Script 성능 프로파일링 · 프로파일러 창 성능 영향).
> 알파 프로젝트로 옮길 때 **1장 체크리스트**를 위에서부터 적용하고, 2장 함정을 같이 본다.
> 표시: ✅ 커밋됨 · 🟡 작업 폴더에만 있음(2026-11-27, 아직 커밋 안 됨)

## 0. 측정 기준

- 저사양 테스트 기기: RAM 8GB · MTK · 720×1612. Vulkan 드라이버가 GPU 시간을 주지 않음(N/A).
- 처음 측정: Game 씬 평균 22fps · 드로 2000 · GC 30KB/s.
- 알바 100명 (A* APK): 0명 30fps(33ms, 여유 없음) · 줌아웃 15fps · 화면에 알바가 많으면 CPU +17ms.
- 알바 200명 최대 줌아웃: CPU 407ms. **Think x4 → 195ms**, 시간 멈춤(판단 0) 131ms. Anim off · Shadow off · Res 1/2는 효과 거의 없음.
- 결론: 병목은 **① 알바 판단(Think) CPU ② 드로 수(CPU가 그리기 명령을 만드는 비용)**. GPU(픽셀) · 애니 · GC는 주원인이 아님.

---

## 1. 알파에 바로 적용할 체크리스트

### 1.1 프로젝트 설정 · 빌드 (몇 분이면 끝남)

| # | 할 일 | 어디 | 효과 · 이유 | 상태 |
|---|---|---|---|---|
| S1 | **프레임 30 고정** | `GameManager.Awake`: `if (Application.targetFrameRate <= 0) Application.targetFrameRate = 30;` | 20~50fps로 흔들리는 기기에서 60 목표면 끊김이 더 보임. 발열 · 배터리 감소. 성능 패널이 빌드에서 빠지면 아무도 값을 안 정해 Android 기본값이 됨 | 🟡 |
| S2 | HDR 끄기 | `Mobile_RPAsset` | 포스트 처리 안 씀 → 화면 버퍼 대역폭 감소 | 🟡 |
| S3 | Terrain Holes · LOD Cross Fade 끄기 | `Mobile_RPAsset` | 셰이더 변형 · 빌드 크기 감소 (지형 · LOD 그룹 없음) | 🟡 |
| S4 | 추가 광원 물체당 4 → 1 | `Mobile_RPAsset` | 점광원은 황금 트럭뿐 | 🟡 |
| S5 | 이방성 필터링 끄기 | `QualitySettings` Mobile | 탑다운이라 차이 작음 | 🟡 |
| S6 | Fixed Timestep 0.02 → 1/30 | `TimeManager` | Rigidbody · 트리거 · `FixedUpdate` 없음. 느린 프레임 뒤 물리가 몰려 도는 것 줄임 | 🟡 |
| S7 | **메인 라이트 그림자 끄기** | Mobile · PC 렌더 에셋 | 그림자 캐스터 385 → 0. 대신 블롭 그림자(1.2) + 구운 그림자(1.2) | ✅ `ac41f81` |
| S8 | Frame Timing Stats 켜기 | Player Settings | 기기 GPU 시간을 `FrameTimingManager`로 읽음 | ✅ `619c817` |
| S9 | ~~빌드에서 디버그 창 · 성능 패널 빼기~~ **바뀜: 빌드에 넣는다** (2026-12-01 `StripDebugInBuild` 삭제, 2026-12-05 사용자 확정 — 실기기 측정 · 치트용) | `DebugMenu.releaseBuild` 켬 | 비용: `DebugMenu.OnGUI`(IMGUI) 평균 2.3ms · 최대 10ms(닫혀 있어도 버튼 2개는 매 프레임), 패널은 열렸을 때만 기록 | 빌드에 포함 |
| S10 | 그래픽 API A/B | 메뉴 `APC > Build > Android — Tycoon GLES3` | MTK 저사양은 GLES3가 빠를 수 있음. 기본은 Vulkan → GLES3 유지. **아직 기기 비교 안 함** | 🟡 |
| — | 하지 않음 | 텍스처 Android 오버라이드(1024 넘는 것은 UI 4장뿐), Managed Stripping 올리기(리플렉션 깨질 위험) | | |

### 1.2 렌더링 (드로 · SetPass 줄이기)

| # | 할 일 | 핵심 클래스 | 효과 | 상태 |
|---|---|---|---|---|
| R1 | **툰 셰이더를 Shader Graph → 손으로 쓴 HLSL**, 외곽선 3패스(Mask · Hull · Outer)를 같은 셰이더에 | `APC_Toon.shader`, `APC_Outline.hlsl` | 셰이더 변형 17,492 → 9, 알바 60명 SetPass 약 170 → 145. 픽셀 차이 0 | ✅ `cc1e122` |
| R2 | 바닥 타일 그림자 끄기 | `ModuleFloor.Awake` (`shadowCastingMode = Off`, 받기는 유지) | 그림자 그리는 렌더러 약 2900 → 387 | ✅ `7995efa` |
| R3 | **바닥 타일을 머티리얼별 한 메시로** | `ModuleFloor.CombineTiles` (Awake, FloorArt 자식으로) | 배치 1066 → 689, 렌더러 4277 → 1536 | ✅ `14f8c9f` |
| R4 | 캐릭터 블롭 그림자 | `Visuals/BlobShadow` + `APC/BlobShadow` 곱하기 셰이더 (지름 1.1m · 지게차 2.4m · 도구 타원) | 실시간 그림자 대체. 그림자마다 드로 1(인스턴싱 안 됨) | ✅ `ac41f81` `768b0f8` |
| R5 | **정적 물체 그림자를 부지가 바뀔 때만 굽기** | `Visuals/BakedShadows` (방향광 직교 카메라로 한 번 찍어 마스크 → 바닥 판 하나가 투영). 시작 · 해금 · 모듈 이동 · 레벨업 때 다음 프레임 · 팝 끝 · 2초 뒤 3번, 후보 캐시 + `CommandBuffer.DrawRenderer`(2026-11-30, 전엔 2초 동안 0.1초마다 + 카메라 Render → 해금 끊김) | 프레임마다 그림자 계산 0. 캐릭터(`CarryStack`) 아래 · 해금 타일(`ExpansionPad`)은 제외 | ✅ `590a02f` `b066373` `768b0f8` · 해금 타일 제외 🟡 |
| R6 | **알바 스킨 메시 합치기 + 텍스처 아틀라스** | `Visuals/SkinnedCombine` (고용 때 스킨 6개 → 1개, 텍스처만 다른 재질은 GPU 복사 2×2 아틀라스, 코스튬별 캐시) | 알바 100명 배치 2323 → 1376, 알바 1명 드로 8.2 → 3.2 | ✅ `4aefcb5` · 수정 🟡 |
| R7 | 알바 스킨 `Update When Offscreen` 끄기 | 알바 프리팹 | 화면 밖 알바 뼈 경계 계산 제거 | ✅ `619c817` |
| R8 | 툰 재질에 외곽선 슬롯을 따로 붙이지 않음 | `CharacterToon` (외곽선 패스가 같은 셰이더 안) | 서브메시마다 재질 하나 덜 그림 | ✅ `cc1e122` |
| R9 | 외곽선 · 관찰 외곽선 패스를 **코드로 주입** | `Visuals/OutlinePasses` (`beginCameraRendering` → `EnqueuePass` Mask · Hull · Outer), Mobile 렌더러 피처는 비움 | 렌더러 에셋 피처와 겹쳐 두 번 그리는 일 없음 | ✅ `1ea07d5` |
| R10 | 벽 컷아웃은 **전역 셰이더 값** 하나로 | `WallCutout` — `Shader.SetGlobalVectorArray(_WallCutoutCenters, 최대 8)`, 대상 0개면 count 0 | 재질 인스턴스 · PropertyBlock 없이 모든 벽이 같은 재질 공유 → SRP Batcher 유지 | ✅ `0cc2b77` `c57f9b9` |
| R11 | 벽 그라데이션도 전역 값 + 셰이더 키워드 | `SiteWalls` → 전역 색 · 높이, `_WALL_GRADIENT` 키워드(벽 조각 `M_Wall`만) | 벽마다 재질 복사 없음 | ✅ `e80fb1d` |

#### 1.2b 렌더 파이프라인 기본값 (지금 `Mobile_RPAsset` · `Mobile_Renderer`, 알파에 그대로 복사)

| 설정 | 값 | 이유 |
|---|---|---|
| SRP Batcher | **켬** | 같은 셰이더 변형끼리 묶어 SetPass 줄임 (초기 커밋부터) |
| Dynamic Batching | 끔 | SRP Batcher와 같이 쓰면 CPU만 더 씀 |
| Render Scale | **0.8** | 720p급 기기라 더 낮춰도 이득 작음 (세션 판단, `Res 1/2` A/B도 효과 없음) |
| MSAA | 끔 | 외곽선 셰이더로 계단이 덜 보임 |
| HDR | 끔 🟡 | 포스트 처리 없음 |
| Depth Texture · Opaque Texture | 끔 — **단 `DayTint` 피처가 깊이 · 화면 색을 요구해 실제로는 복사가 돈다** (2026-12-05 확인) | 최적화 2차 4.1 때 DayTint 제거로 없앰 |
| 메인 라이트 그림자 · 추가 광원 그림자 · 소프트 그림자 | 모두 끔 | 블롭 · 구운 그림자로 대체 |
| 추가 광원 | 물체당 1 🟡 | 황금 트럭 점광원뿐 |
| Terrain Holes · LOD Cross Fade | 끔 🟡 | 셰이더 변형 감소 |
| 렌더러 피처 (Mobile) | **목표: 없음** — 지금은 `DayTint` Full Screen Pass 1개 (2026-12-05 확인, 2차 4.1에서 셰이더로 옮기고 뺀다) | SSAO는 PC 렌더러에만 켜져 있음 — 모바일에 넣지 않는다 |
| Native Render Pass | 켬 | 타일 기반 모바일 GPU 대역폭 절약 |
| 렌더링 경로 | **Forward+** (Mobile · PC) — Mobile은 2026-12-07 Forward에서 바꿈 | GPU Resident Drawer 조건 |
| GPU Resident Drawer | **켬** (Instanced Drawing, 2026-12-07 M41-5) · BRG 변형 `KeepAll` | 같은 메시 · 같은 재질을 자동 인스턴싱. `APC/Flat`이 DOTS 인스턴싱 지원. `MaterialPropertyBlock` 렌더러 · TMP · 합친 메시는 효과 없음, GLES3 기기는 자동으로 꺼짐. 최종 형태 같은 프레임 배치 319 → 262 · SetPass 54 → 51 (에디터 PC 에셋). **기기 측정 아직** — 저사양 폰에서 손해면 끈다 |
| Prop 재질 | `M_Prop`(새 팔레트) · `M_Prop_Old`(옛 팔레트) 2개 (2026-12-07 M41-5) | fbx 내장 · `M_PropUnlit` · `PaletteShade` 버퍼 없앰 — 인스턴싱 · SRP Batcher가 재질 하나로 묶음 |

#### 1.2d 트럭 A/B — 애니(rig)는 원인 아님 (2026-12-04, 브랜치 `rendering-test`)

RenderingTest 씬(Game 복사 + 모듈 · 선반 Static), 에디터 D3D12, Lv.1 세이브(매번 복원), 게임 속도 ×1, 카메라 = 카메라 모드 · 최대 거리 60 · 초점 (24, 0, −10)(하차 · 상차 칸), Play 30초 뒤 600프레임. `RenderingProbe`(ProfilerRecorder, Profiler 창 없이). 30fps 고정이라 메인 33.3ms는 대기 포함.

| 트럭 모드 | 보이는 트럭 | Batches | SetPass | 정점 | 메인 최대 ms | GPU 평균 ms | `D3D12.WaitForLastPresentation` 최대 ms · 10ms 넘은 프레임 |
|---|---|---|---|---|---|---|---|
| Normal (지금) | 3 | 492 | 76 | 223만 | 74.4 | 9.8 | 54.1 · 2 |
| NoRig (문 · 바퀴 정지, Animator 없음) | 3 | 492 | 76 | 223만 | 50.5 | 10.7 | 30.2 · 1 |
| Plain (큐브 1개) | 3 | 475 | 76 | 220만 | 45.8 | 10.7 | 31.0 · 2 |
| Hidden (트럭 안 그림) | 3* | 471 | 76 | 221만 | 45.0 | 10.7 | 25.8 · 1 |

\* 번호 글자만 보임. 판정: 트럭 몫 = Batches 약 20 · 정점 약 3만(4%). 스파이크는 모드와 상관없이 600프레임 중 1~2번이고, Present 대기가 전부 그 안의 `WaitForGPU`(값 같음) → **GPU를 기다리는 것**, 트럭 · 애니 문제 아님. 트럭 Animator는 원래 0개.
**주의**: 사용자가 본 화면(Batches 1,200 · 정점 100만 · 스파이크 많음)과 세이브 · 카메라가 다르다 → 같은 세이브로 다시 재야 결론이 확정된다. 정점 220만은 최대 줌아웃의 배경 · 도로 몫으로 추정(Task 3에서 확인).

#### 1.2e Batches 1,000+의 정체 = 사무실 바닥 타일 (2026-12-04, 브랜치 `rendering-test`)

같은 조건(Lv.1 세이브 · 최대 줌아웃 · 초점 (24, 0, −10)), `UnityStats`. 화면 안 렌더러를 모듈별로 세니 **사무실 · 사장실 · 인사실의 `FloorArt/Floor_*` 타일 432개**(각 144)가 화면 드로 691개 중 63%.
원인: 이 방들 타일 `Art/Model/Prop/Floor.fbx`만 **Read/Write 꺼짐**(바닥 fbx 28개 중 1개) → `ModuleFloor.Combine`이 "읽을 수 없는 메시는 그대로" 규칙으로 건너뜀 → 타일마다 1드로(PC 렌더러는 Depth-Normal 프리패스까지 2드로).

| 씬 · 설정 | Batches | SetPass | 정점 | 화면 드로(렌더러 × 재질) |
|---|---|---|---|---|
| Game (Static 없음, 지금 main) | 1,364 | 69 | 222만 | 691 |
| RenderingTest (모듈 · 선반 Static) | 506 | 78 | 227만 | 691 |
| **Game + `Floor.fbx` Read/Write 켬** | **501** | 62 | 218만 | **252** |
| 위 + Mobile 렌더 에셋(기기와 같음) | 285 | 47 | 113만 | 252 |

- Static이 1,364 → 506으로 줄인 것은 정적 배칭이 이 타일들을 이어 그렸기 때문 — 같은 효과를 Read/Write 한 줄로 얻고 Parking 버그(정적 배칭이 위치를 굳힘)는 없다 → **Static은 쓰지 않는다**(2절 그대로). `Floor.fbx` Read/Write 켬 ✅(이 브랜치).
- **에디터는 PC 렌더 에셋으로 그린다** (빌드 대상 Windows → 품질 `PC`): SSAO · Depth-Normal 프리패스 · 화면 복사(CopyColor) · DayTint가 돈다. 기기(Android = 품질 `Mobile`)에는 SSAO · 프리패스가 없다. GPU 모듈에서 Opaque · Shadow는 멀쩡하고 **Other만 튀던 것 = 이 SSAO · 복사 패스**로 추정. 3절 측정 규칙 참고.

#### 1.2f Present 스파이크 = 에디터 PC 렌더 에셋의 GPU 대기 (2026-12-04, 브랜치 `rendering-test`)

RenderingTest(Static 뺌, `Floor.fbx` Read/Write 켬), 같은 세이브 · 최대 줌아웃 · Game 뷰 996 × 915, `RenderingProbe` 600프레임.

| 실행 | 렌더 에셋 | Profiler 창 | Batches | 정점 | GPU 평균 ms | Present 10ms 넘은 프레임 |
|---|---|---|---|---|---|---|
| A | PC (에디터 기본) | 닫음 | 523 | 225만 | **29.7** | 0 |
| C | PC | 열고 기록 | 523 | 225만 | 29.6 | 0 |
| B | **Mobile** (기기와 같음) | 닫음 | **289** | **113만** | **10.0** | 2 |

- 게임 자체 CPU(`PlayerLoop`, Profiler 기록 600프레임) **평균 2.3ms · 최대 4.8ms** — 메인 33ms는 30fps 고정 대기 + 에디터.
- PC 렌더 에셋(SSAO · Depth-Normal 프리패스 · CopyColor)이 GPU를 **약 3배**(29.7 vs 10.0ms) 써서 30fps 예산 33ms에 닿는다 → GPU가 밀리는 프레임에 `WaitForLastPresentation.WaitForGPU`로 튄다. GPU 모듈 "Other" = 이 패스들. **기기(Mobile)에는 없는 비용**.
- 스파이크 자체는 통제한 실행에서 600프레임 중 0~2번 — 사용자 화면처럼 잦게 재현되지 않음(Profiler 창을 열어도 0). 남은 차이 후보: 세이브(모듈 · 알바 수) · 카메라 · Game 뷰 크기(SSAO는 픽셀 수에 비례).
- ProfilerRecorder 주의: 같은 설정에서도 실행마다 대기가 `EditorLoop` 쪽 또는 `WaitForLastPresentation` 쪽에 잡혀 한쪽이 0으로 나온다 → 대기 마커는 GPU ms와 같이 본다.
- **Static 쓰지 않음 확정 (사용자 2026-12-04)**: 모듈 바닥 · 안 오브젝트가 모두 회전 · 재배치되므로 움직이지 않는 물체가 없다. RenderingTest에서도 뺐다.
- **빌드로 확인 — 에디터 문제 확정** (사용자 요청으로 Windows Development 빌드, `APC > Build > Windows — RenderingTest (Development)`, 실행 인수 `-measureView` · `-rp=mobile`, 창 996 × 915, 같은 세이브):

| | 렌더 에셋 | Batches | 정점 | GPU 평균 ms | 메인 최대 ms | 30fps 대기(`WaitForTargetFPS`) 평균 | Present 대기 |
|---|---|---|---|---|---|---|---|
| 에디터 A | PC | 523 | 225만 | 29.7 | 48.1 | — | 있음(실행마다 다름) |
| **빌드** | PC | 513 | 210만 | **7.7** | 45.2 | 29.2ms | **한 번도 없음** |
| **빌드** | Mobile | 293 | 112만 | **7.0** | 35.0 | 29.1ms | 한 번도 없음 |

같은 화면 · 같은 드로인데 GPU 29.7 → 7.7ms — 차이는 에디터(Game · Scene 뷰 · 창 그리기)가 같은 GPU를 쓰는 몫. 빌드는 프레임마다 약 29ms를 30fps 고정으로 쉬고 GPU를 기다리지 않는다 → **`WaitForLastPresentation` 스파이크는 에디터에서만**. 기기(Android) 확인은 다음 APK 때.

#### 1.2g 최적화 2차 — 빛 없는 셰이더 · 정점 · 메모리 · 드로 · 교대 (2026-12-05, 브랜치 `optimize`, 커밋 안 함)

설계 [docs/superpowers/specs/2026-12-04-optimization-design.md](../../docs/superpowers/specs/2026-12-04-optimization-design.md) 6장 1~10번. 측정 = 에디터 · 사용자 세이브(저장 막음) · 품질 `Mobile` · 알바 40명 · `OptimizationProbe`(300프레임). GC는 에디터 할당 포함이라 비교 안 함. **기기 측정 아직**.

| 단계 | 시점 | Batches | SetPass | 정점 | 메시 MB | PlayerLoop 평균 / 최대 ms |
|---|---|---|---|---|---|---|
| 전 (PC 품질 + 렌더 에셋만 Mobile) | 따라가기 | 331 | 59 | 232,918 | 131.5 | 2.91 / 6.6 |
| 전 (같음) | 최대 줌아웃 | 498 | 81 | 977,589 | 173.7 | 3.28 / 25.3 |
| M1 (여기부터 품질 `Mobile`) | 따라가기 | 343 | 63 | 243,940 | 151.2 | 3.09 / 8.8 |
| M1 | 최대 줌아웃 | 297 | 51 | 703,767 | 151.3 | 2.41 / 6.5 |
| V1 · V2 · V3 · V4 | 최대 줌아웃 | 513 | 76 | 358,172 | 98.5 | 3.11 / 20.3 |
| 4.1 빛 없는 셰이더 | 최대 줌아웃 | 402 | 67 | 387,285 | 96.8 | 2.85 / 6.4 |
| D1 벽 합치기 | 최대 줌아웃 | 353 | 67 | 384,876 | 97.2 | 3.12 / — |

- 단계 사이 Batches는 게임 상태(트럭 · 상자 · 알바 자리)로 ±50 흔들린다 → 단계 효과는 아래 같은 프레임 A/B로 본다.
- **M1** 합친 메시 CPU 사본 버리기: `ModuleFloor.Combine` · 배경 판에 `UploadMeshData(true)`. 기기 메모리 효과는 기기에서 잰다(에디터 메시 MB는 CPU 사본을 같이 셈).
- **V1** 팔레트 메시 꼭짓점 공유(`ApcTestTool.Weld`): 팔레트 렌더러 133개, 꼭짓점 199,680 → 108,718, 모서리마다 해시 같음(모습 그대로). 29종 다시 구움.
- **V2 · V3** 배경 먼 묶음: 바닥 타일 → 타일당 윗면 판 1장, 꽃은 묶음에서 뺌 → 배경 FloorArt 정점 544,684 → 판 29,952(메시 16개, 모듈 72 중 52개 — 나머지 도로 · 주차는 윗면이 여러 칸이라 그대로). **M2(배경 원본 지우기)는 안 함** — 가까이선 타일 경사 · 꽃이 필요.
- **V4 · D2** 저금통: 층마다 지폐 30장 → `Bills` 1개, 프리팹 렌더러 94 → 7 (한 번만 한 작업 — 모델을 다시 가져오면 다시 합쳐야 함).
- **4.1** 월드 재질 전부 `APC/Flat`(+ `_LAMBERT` 고정 빛) · 파티클 `APC/ParticleFlat` · 툰 가상 빛. 시간대 색은 셰이더 안(`APC_DayTint.hlsl`), Mobile 렌더러 피처 0 · 깊이 · 색 복사 없음, 방향광은 Play 중 끔, 추가 광원 끔, 황금 트럭 점광원 삭제. 스크린샷 비교(옛 화면 대비 픽셀 평균 차): 낮 2.87 · 밤 2.02 · 밤 줌아웃 3.35(하늘 단색). GPU 효과는 에디터에선 못 잼(빌드 · 기기).
- **D1** 부지 벽: 조각 68 → 렌더러 9(재질별 합친 것 4 + 컷아웃 기둥 5), 모습 같음.
- **D3** 알바 역할 원판 · 블롭 그림자 → 종류마다 메시 하나(`DecalBatch`). 시간 멈춘 같은 프레임 A/B(줌아웃, 40명): 원판 없음 388 / 51 → 옛 원기둥 40개 404 / 77 → 묶음 382 / 51 (Batches / SetPass). 블롭은 켜면 44 → 1드로.
- **4.5** 출근 나눠 켜기: 한 프레임에 20명 켜기 4.80ms(에디터, 명당 0.24) → 프레임마다 2명(약 0.5ms) × 10프레임. 퇴근 중엔 판단 안 함.
- **M3** TMP 글꼴 4096² × 2(32MB) → 2048² × 2(16MB): KS X 1001 한글 2,350 + 프로젝트에서 쓰는 한글 · 기호. `SUITE-Medium` 표본 크기 81 → 36pt.
- SetPass 67(줌아웃)이 아직 높다 — 원인(TMP 인스턴스 · 툰 외곽선 패스 · 알바 재질 사본) 안 가림.

#### 1.2h 에디터 20fps 아래 — 원인 조사 (2026-12-08, M42-7, 브랜치 `1208branch`, 고친 것 없음)
- 측정: 에디터 Play(GTX 1660 · D3D12 · Quality `PC` = `PC_RPAsset` SSAO · Game 뷰 756×915 + Scene 뷰 열림, targetFrameRate 60). 프로파일러 20초 1,195프레임 + 프레임 시간 기록 158초.
- 결과: 50ms(20fps) 넘는 프레임은 **MCP로 코드를 실행한 순간 2번(115ms · 1,265ms)뿐**, 그 밖엔 재현 안 됨. 최대 34.7ms. 게임 스크립트 ≤ 0.1ms, PlayerLoop 평균 2.1ms · 최대 3.9ms. GC 할당 평균 62KB/프레임(최대 262KB, 증분 GC, `GC.Collect` 없음).
- 튀는 프레임의 모습: 렌더 스레드 `RenderLoop`(GPU 대기) + 메인 `EditorLoop` · `Gfx.WaitForGfxCommandsFromMainThread` — 1.2f와 같은 **에디터 GPU 대기**. D3D12 `CreateCommittedResourceWithTag`도 보임(첫 그리기 때 PSO · 자원 만들기 끊김).
- 원인 후보(효과 큰 순): ① 에디터가 `PC_RPAsset`(SSAO · 깊이 프리패스)로 그림 — 폰 빌드는 `Mobile_RPAsset`이라 기기와 무관 ② Play 중 Scene 뷰도 같이 그림(창 2개 GPU) ③ 에디터 D3D12의 셰이더 · 자원 첫 생성 끊김 ④ 컴파일 · 에셋 가져오기 · MCP 같은 에디터 작업(주기적이면 자동 새로고침 · 외부 도구 확인).
- 해 볼 것(사용자 결정, 적용 안 함): 에디터 Quality를 `Mobile`로 / Play 중 Scene 뷰 닫기 / Player Settings 에디터 그래픽 API를 D3D11로. 기기 성능 판단은 에디터가 아니라 기기 측정(0절)으로.

#### 1.2i 최적화 3차 — 외곽선 · CPU · 줌아웃 바닥 (2026-12-11 ~ 12, 브랜치 `optimize`, 커밋 `ef21843` · `d35537b` · `c564f44` · `06a6c1b`(V1), M6은 커밋 아직)
- 계획 [docs/superpowers/plans/2026-12-11-optimization-3.md](../../docs/superpowers/plans/2026-12-11-optimization-3.md). main에서 소품 · 벽 재질 37개가 `APC/MatCapToon` + 외곽선 Mask · Hull로 바뀌어 **바닥 뺀 물체가 3패스**.
- 측정 조건: 에디터 Play, 빌드 대상이 Windows라 품질 `Mobile`이 목록에 없음(Standalone 제외) → Play 중 `QualitySettings.renderPipeline = Mobile_RPAsset`, 30fps, 사용자 세이브(알바 51명) · 저장 막음, `OptimizationProbe`.

| 측정 | 시점 | Batches | SetPass | 정점 |
|---|---|---|---|---|
| 전, 게임 진행 | 따라가기 / 줌아웃 | 198 / 342 | 60 / 100 | 187,417 / 529,492 |
| 전, 시간 멈춤 같은 프레임 | 줌아웃 기본 → 외곽선 패스 뺌 | 388 → 214 | 107 → 81 | 590,619 → 277,714 |
| 전, 시간 멈춤 같은 프레임 | 따라가기 기본 → 외곽선 패스 뺌 | 224 → 121 | 64 → 46 | 218,408 → 101,997 |
| **후**, 게임 진행 | 따라가기 / 줌아웃 | 200 / **186** | 61 / **81** | 170,920 / **246,502** |

- 외곽선 렌더러(따라가기 화면 안 225개 · 정점 11.9만): 선반 73개 · 5.9만, 나무 1.4만, 상자 96개 · 0.7만. 씬 전체로는 배경 잔디 모듈 396개 · 24.9만(튤립 198 · 나무 · 가로등).
- 고친 것: ① `OutlinePasses` — 게임 카메라가 줌아웃(`CameraRig.ZoomedOut`, `labelHideDistance` 40m)이면 Mask · Hull을 넣지 않음, 관찰 테두리(Outer)는 남김 ② `FlatMaterialImport` v9 `tulip` → `M_PropFloor`(파일 이름이 `floor`로 시작 안 해 빠져 있었음) + `Module_BgGrass` 튤립 덮어쓰기 3개 ③ `M_Cash` · `M_Coins` · `M_CashBand` · `M_Tape` 외곽선 끔.
- 기각: 존 바닥 `MaterialPropertyBlock` 가설 — 이 씬 `InteractionZone.floor` 0개, 블록 있는 렌더러 6개뿐.
- 따라가기 외곽선 비용(Batches 약 100)은 선반 · 상자 몫이라 그대로 — 더 줄이려면 Mask를 Forward 패스에 합치기(가까이 안쪽 선 포기) 또는 선반 정점 줄이기.
- 측정 함정: `PerformanceHUD`를 처음 켜면 Awake에서 목표 프레임을 120으로 바꾼다(저장값 없을 때). 에디터 PlayerPrefs `APC.FrameLimit` = 120.

- **CPU C1 · C2 (2026-12-12)**: ① `ConveyorBelt` — 상자마다 `DOTween.IsTweening`(활성 트윈 전체 훑기) 대신 `Cargo.BeltLandTime < Time.time`, `FeedAll` 목록 정적 재사용. 측정 세이브는 벨트 0개라 수치 없음. ② `SiteWalls.UpdateOfficeWalls` — 계산 배열 필드 재사용 · `FindIndex` 람다 → for · 카메라 · 발 위치가 그대로면 건너뜀: 방 5 · 조각 85, 1회 35µs → 서 있을 때 0.8µs (움직이는 중은 그대로 35µs — 줄이려면 방 단위 경계 상자 먼저 보기).
- **CPU C3 · C4 · C5 (2026-12-12)**: ③ `CarryStack` 기울기가 멈추면 상자마다 `Visual` 쓰기 건너뜀(`settled`, 넣고 빼면 풀림) — Play 21초 스택 36개 중 22개 건너뜀 ④ `ForkliftKeyHud` 글자는 값이 바뀔 때만(매 프레임 문자열 할당 없앰) ⑤ `RestTrash` 거리 검사 먼저 · `RestStatusStand` 못 찾으면 30프레임마다.
- **CPU C6 · C7 · C8 (2026-12-12)**: ⑥ `SmoothNormals.Bake` 람다 · 결과 List 없앰(정점 19,760개 1회 5.3ms, 가져오기 · 외벽 합칠 때만) ⑦ `RestTrash` 모델별 풀 — 쓰레기통에 버리면 꺼서 넣고 다시 씀(전엔 Instantiate · Destroy) ⑧ `SiteExpansion.MovePadToPiggy` 자리가 같으면 안 씀(매 프레임 Update에서 불림).
- **줌아웃 정점 연구 (2026-12-12, 측정만)**: 지금 세이브 · Mobile · 최대 줌아웃 · 시간 멈춤 = 메인 카메라 Batches 351 · 정점 49만(외곽선은 이미 꺼짐). 바닥 45%(약 21.8만) · 선반 17% · 캐릭터 13% · 나무 7%. 바닥 타일 옆면이 대부분이라 윗면만 남기면 화면 안 바닥 18.6만 → 3.4만. 도로 · 주차장은 차선 타일 때문에 2차 V2 판 묶음에서 빠져 있었음. 작업 후보 V1~V4 = 계획 문서 3장 V.
- **V1 줌아웃 바닥 윗면만 (2026-12-12)**: `FloorTops` 새로 · `SiteBackground` 차선 타일 받기 · `ModuleFloor` 사이트 모듈 멀리용 `FloorFar_*` · `RoomFloor` 윗면 메시. 같은 조건(최대 줌아웃 · 시간 멈춤) 정점 49.4만 → 36.4만(−26%) · Batches 352 → 337 · 바닥 21.8만 → 7.9만 · 메시 메모리 151.4 → 154.6MB. 남은 바닥 대부분은 배경 묶음 6.4만(도로 차선 삼각형) — 더 줄이려면 같은 UV 판 합치기.
- **M6 합친 바닥 다듬기 (2026-12-12)**: `FloorTops.CullHidden` — `ModuleFloor.Combine`이 바닥 타일(`FloorArt`)을 합친 바로 뒤, 밑면 · 옆 타일 몸통에 묻힌 옆면을 빼고 탄젠트 · uv3를 버림(바닥 재질 `M_PropFloor` · `M_P4`는 노멀맵 · 외곽선 없음, `mesh.Clear(false)`로 레이아웃까지 비워야 정점당 64 → 36바이트). 연석 · 모듈 가장자리 옆면은 남음. 결과: 합친 바닥 정점 85.7만 → 38.5만 · 삼각형 58.6만 → 26.5만, **메시 메모리 154 → 76MB**(바닥 108 → 29.4MB). 따라가기 주차장 시점 화면 안 바닥 9.3만 → 4.0만 정점(프레임 약 24.8만 → 19.5만). 원래 타일과 같은 프레임 픽셀 비교 = 차이 13픽셀(0.001%). 비용: 불러올 때 1회 약 0.32초(에디터, 117묶음) — 기기에선 더 걸릴 수 있음. 줌아웃은 멀리용 바닥이라 영향 없음.

- **4차 측정 (2026-12-15, 브랜치 `1215work`, 측정만)**: 에디터 Play · 품질 Mobile · 알바 25 · `OptimizationProbe` 200프레임. 따라가기 Batches 195 · SetPass 58 · 정점 28.3만(화면 안 렌더러 117, 외곽선 49개 · 6.8만 정점 × 3패스) / 최대 줌아웃 274 · 87 · **170만**(V1 뒤 36.4만에서 늘어남). 원인 = 배경 나무 교체(`aa177a52`): `BgMerged_M_Tree_P4` 14묶음 98.8만 정점(Prop_4 나무 3종 4,327 · 5,614 · 4,799 정점 × 약 200그루), `M_Tree_P4`는 외곽선 Mask · Hull 켜짐. 스크립트 CPU 약 0.6ms(PC), 게임 스크립트 GC 약 1KB/프레임. 빌드 기본 목표 30fps(`GameManager`).

- **5차 — 캡슐 색 · 컷아웃 (2026-12-18, 브랜치 `TA`)**: 에디터 Play · `Mobile_RPAsset` · NewGame 사장실에 캡슐 120개(4색) · 시간 멈춤. 색 블록 → 공유 재질: SetPass 92 → 83 · Batches 322 → 323. 캡슐을 부분만 꺼 보면 아래쪽 120개 ≈ 19, **투명 뚜껑 120개 ≈ 139 Batches** — 다음 후보는 뚜껑(투명이라 자동으로 안 묶임). 컷아웃(`WallCutout.hlsl`): 구멍 원기둥 밖 픽셀은 판정 전에 끝내고 앞 패스는 이미 있는 월드 좌표를 씀 — 선반이 뚫린 게임 화면에서 옛 · 새 픽셀 차이 0. GPU 시간은 기기에서 아직.

- **6차 — 캡슐 뚜껑 · 외곽선 (2026-12-18, 브랜치 `TA`)**: 에디터 Play · `Mobile_RPAsset` · NewGame 사장실, 시간 멈춤, 뚜껑 240개(시험용 복제라 캡슐 하나에 둘). 뚜껑 따로 → `InstancedLid`: Batches 359 → 121 · SetPass 69 → 58. 외곽선 켬 → 끔: Batches 196 → 121 · 삼각형 16.5만 → 12.9만. 대신 내부 구분선 때문에 소품 정점이 약 1.5배. GPU 시간은 기기에서 아직.

- **7차 — 전체 맵 (2026-12-22, M59-10, 브랜치 `TA`)**: 에디터 Play · `Mobile_RPAsset` · NewGame [최종 형태](10 × 10 · 적재함 85 · 기차 4대). `Game`에는 GC · 매 프레임 계산만 적용되고 그리기 순서 · 외곽선 끄기는 `FullMap`이 있을 때만.

| 무엇 | 전 | 후 |
|---|---|---|
| 줌아웃, 시간 멈춘 같은 화면 (알바 70): Batches / SetPass | 408 / 110 | **356 / 61** — 적재함 바닥 표시(`FloorMarks`)와 알바 먼지가 거리순으로 번갈아 그려지던 것 → 표시를 `sortingOrder −1` |
| 줌아웃, 움직이는 중 (알바 70, 잰 때가 달라 참고만) | 632 / 166 · 6.91ms | 572 / 81 · 6.06ms |
| `TrainService.Update` GC | 3,252B/프레임 | 116B (상자를 실을 때만) |
| `RailStation.Update` GC | 1,041B/프레임 | 554B (상자를 옮길 때만, 150프레임 중 12) |
| `Shelf.LateUpdate` | 0.39ms | 0.24ms (카메라 축을 프레임에 한 번만 읽음) |
| `Billboard.LateUpdate` (줌아웃) | 0.30ms | 상위 12개 밖 (숨긴 글자는 건너뜀) |

  - 알바 100명: 줌아웃 624 / 94 · 6.92ms · GPU 1.81ms, 따라가기 131 / 36 · 7.36ms.
  - **바뀜 (2026-12-22 사용자)**: 줌아웃에서도 손그림 외곽선을 그린다(저사양만 끔). 역원 · 감시원 47명을 더한 117명: 줌아웃 591 / 77 · 8.70ms · GPU 1.16ms, 따라가기 131 / 37 · 8.72ms. 외곽선 켬 · 끔 차이는 줌아웃 에디터 CPU 약 0.1ms · SetPass 4. 기기 GPU 비용은 아직.
  - **바뀜 (2026-12-22 사용자, 퍼즐 바닥)**: 구역 바닥 정점 2,880 → 가까이 26,650 / 멀리 4. 바닥 켬 · 끔 정점: 거리 6 = 27.2만 / 6.1만, 거리 20 = 9.3만 / 9.8만, 거리 39 = 28.0만 / 26.2만(처음엔 줌아웃에서만 판으로 바꿔 거리 39가 130만이었음 → 1픽셀 1cm부터 판). PlayerLoop 차이는 오차 안(8.9 ~ 9.8ms). 이 표는 퍼즐 1m 때 값. 그 뒤 퍼즐을 8m로 키워 구역 약 500정점(다시 재지 않음). 퍼즐 4m 때(구역 약 1,700정점, 화면 전체 정점 · PlayerLoop): 거리 6 = 7.5만 · 8.33ms, 20 = 15.0만 · 8.55ms, 39 = 29.7만 · 8.57ms, 줌아웃 = 104.7만 · 10.28ms(최대 70ms, 알바 위치가 달라 바로 비교는 안 됨). 이때 GC 약 250KB/프레임(바닥을 꺼도 같음). 프로파일러 메인 스레드에 잡힌 약 45KB는 대부분 콘솔 경고 로그의 스택 기록이고 나머지는 아직 모름.
  - 손그림 외곽선 켬 · 끔은 에디터 GPU로는 차이가 재지지 않는다(약 1ms, 오차 안) → 기기에서 비교(M59-11).
  - 남은 큰 몫: 알바 스킨 70명 = 약 82 Batches, 적재함 모델 = 정점 54만 중 19만. 남은 GC 약 2KB/프레임(알바 100명)은 상자를 옮길 때 DOTween 연출.

### 1.2c 렌더링 — 아직 안 한 것 (효과 큰 순)

1. ~~알바 링 · 블롭 그림자 · 먼지 합치기~~ 링 · 블롭은 2차 D3(`DecalBatch`)로 끝 (2026-12-05). 먼지 파티클은 아직 — 측정 뒤 결정.
2. 움직이지 않는 모듈 소품 · 배경을 `CombineTiles` 방식으로 합치기 (94~394 드로)
   - **배경 정적 배칭은 효과 없음 (2026-11-30 측정, Game 씬 최대 줌아웃)**: 배경(`SiteBackground` 아래) 켜진 렌더러 363 · 재질 4 · 정점 약 65만(바닥 62 · 잔디 125 · 장식 176, 장식은 메시 Read/Write 꺼짐). 화면 126드로 중 배경 19. Play 중 `StaticBatchingUtility.Combine` → Read/Write 켜진 187개만 합쳐짐, **드로 126 그대로**(SRP Batcher 켜짐), 메모리 +27MB, 합치기 17ms. 배경 전체를 재질별 한 메시로 합치면 19 → 약 4드로지만 화면 밖 컬링이 사라져 정점 65만을 매 프레임 그림 → 하지 않음. 배경은 이미 화면에 보이는 것만 그려져 몫이 작다
3. 선반 칸 메시 2개 + 아이콘 + TMP 글자 → 메시 합치기, 글자를 텍스처로 (선반 141~174, 상자 79~109 + 상자 글자 46~74)
4. `MaterialPropertyBlock` → 색별 공유 재질 (1.6 주의 참고, SRP Batcher 복구) — `Cargo` · `Shelf` 아이콘은 끝(2026-12-18, `TintedMaterials`), 나머지는 아직
5. ~~fbx 내장 재질을 `M_Prop`으로 통일~~ 2차 4.1에서 가져올 때 `APC/Flat`으로 바꿈(`FlatMaterialImport`, 2026-12-05)
6. 줌아웃 때: 외곽선 패스 끄기, 상자 · 선반 글자 숨기기(선반 · 보관함 용량 글자는 2026-11-30 완료 — `CameraRig.HideWhenZoomedOut`, 글자 1개 = 1드로), 도로 나무 · 가로등 · 주차 트럭 거리 컬링
7. 정점 많은 모델 LOD / 저폴리 (트럭 5417 · 튤립 1110 · 선반 988)
8. 작은 설정: Light Layers 켜져 있음 → 안 쓰면 끄기, 반사 프로브 블렌딩 · 박스 투영 켜져 있음 → 씬에 프로브가 없으니 끄기 (둘 다 셰이더 변형 감소, 기기 확인 전)
9. UI: `GuideArrow`를 별도 Canvas로 (매 프레임 움직여 HUD 전체를 다시 그림), 월드 빌보드 수가 많으면 묶기

### 1.3 CPU — 스크립트

| # | 할 일 | 핵심 클래스 | 효과 | 상태 |
|---|---|---|---|---|
| C1 | **알바 이동을 NavMesh → 방 단위 A*만** | `StaffNav`, `RoomPathfinder`, `NavCrowd`, `SiteNavGrid` (콜라이더는 격자 구울 때만 읽음, 장애물 0.5m 키움) | 길찾기 0.36 → 0.07ms/프레임, `pathPending` 대기 없음(저사양에서 짐 든 채 멈춤 해결). 서는 · 대기 위치도 격자 칸(`SamplePosition` · `CheckCapsule` 없음) | ✅ `619c817` |
| C2 | **판단 위상 흩기** | `StaffWorker` — 고용 때 무작위 시작, 되감을 때 `Mathf.Repeat`, `FinishWork`·`Abort`는 0 대신 무작위(`ScatterNextThink`) | 전원이 같은 프레임에 판단하는 스파이크 제거 | ✅ `cacaf0e` `619c817` |
| C3 | **프레임당 판단 수 상한 · 대기 판단 늦추기** | `StaffRules.maxThinksPerFrame` 15(임시), `idleThinkMultiplier` 4(임시) | 느린 프레임 → 판단 몰림 → 더 느려짐 악순환 차단 (200명 때 한 프레임 146번 몰림) | ✅ `eb6745e` |
| C4 | **손에 든 화물 집계 캐시** | `Logistics/CarriedIndex` (`CarryStack.Version` · 프레임 기준) | `CountCarried`·`ScanAllowance` 등이 매번 전원 스택을 돌던 것 → 한 번. 존 확인 1회 0.25 → 0.04ms | ✅ `eb6745e` |
| C5 | **직무별 존 목록** | `StaffWorker.RoleZones` · `DropZones`, `InteractionZone.ListVersion` 바뀔 때만 다시 나눔 | 일감 확인 0.072 → 0.039ms/알바 | ✅ `341132c` |
| C6 | 존 찾기 프레임 캐시 | `InteractionZone.FindAt` — 사람마다 `InverseTransformPoint` 대신 프레임마다 존 사각형 한 번 | `Interactor.Update` 5.1 → 0.3ms | ✅ `cacaf0e` |
| C7 | 대기 자리 찾기 실패 뒤 쉬기 | `StaffWorker.Park` — 실패 뒤 1초(임시), 싼 알바 거리 검사 먼저, 후보 List · 정렬 클로저 재사용 | 붐빌 때 후보 81 × (존 193 + 알바 100 + 물리) 반복 제거 | ✅ `cacaf0e` |
| C8 | 빈 상차 칸 폴링 | `OrderService.CreateForTruck` — Dictionary · List 재사용, 한 색으로 모자라면 할당 전에 null. **`noOrderFrame`(같은 프레임 실패 캐시)은 코드에 없음** (2026-12-05 확인 — 문서에만 적혀 있었다, 빈 칸 수만큼 같은 계산을 반복) | 1.1 → 0.06ms, GC 8.4 → 약 1KB/프레임 | ✅ `cacaf0e` (캐시는 안 함) |
| C9 | **이벤트 때만 도는 스캔** | `WallCutout` — 0.5초마다 씬 렌더러 전체 스캔 → 시작 · 해금(`OnUnlocked`) · 이동(`OnMoved`) · 레벨 변경 때 한 번 | 스캔 1회 12.7ms 제거, FPS 48.2 → 52.7 | ✅ `f2c2801` |
| C10 | UI 글자는 바뀔 때만 | `HirePanel` 타이머 | | ✅ `cacaf0e` |
| C11 | 영수증 UI | `ReceiptCurl`·`ReceiptTear` — 상태 바뀔 때만 상수 계산, 날아가기는 정점 대신 루트 이동 + CanvasRenderer 알파, 절취선 페이드 제거, 가드 표 미리 채우기 | 매 프레임 종이 격자 다시 만들기 제거 (다른 작업자 커밋) | ✅ `e2167ec` |

알바 100명 종합 (cacaf0e, 에디터): 평균 45.3 → 13.1ms · 최대 346 → 31ms · 33ms 넘는 프레임 11% → 0 · `StaffWorker.Update` 32.4 → 1.5ms · GC 94KB → 0.4~3.7KB/프레임.

### 1.4 GC 규칙 (자주 도는 코드, TechStack 5.4)

1. 목록은 `IReadOnlyList<T>` 대신 **`List<T>` 그대로** 내준다(읽기만, 주석). 인터페이스로 `foreach`하면 열거자 박싱 약 40B. 남의 `IReadOnlyList`는 **인덱스 for**.
   - 고친 곳: `CargoPile.Items`, `SharedStorage.All/Items`, `GameDatabase.Companies`, `InteractionZone.Active · Slots`, `Interactor.All`, `CarryStack.Items`, `CompanyDefinition.Items`
2. 바깥 변수를 잡는 **람다를 판단마다 만들지 않는다** → 필드 + switch (예: 예약 `StaffWorker.Reservation`). 캡처 없는 람다는 캐시돼 괜찮음.
3. 결과용 `Dictionary` · `List`는 **호출자가 넘겨 재사용**(`Clear` 후 채움). 예: `PlanForShelves(max, plan)`.
4. 반복될 수 있는 경고 로그는 **`[Conditional("UNITY_EDITOR")]`** 함수로 감싼다(빌드 Stack Trace가 ScriptOnly라 한 줄마다 스택 수집 + logcat).

5. `Dictionary` 키 **튜플에 enum을 넣지 않는다** — 해시할 때마다 박싱된다. `(int)`로 바꿔 넣는다 (`RailStation.Routes · Transit`, `CarriedIndex.ByItem`, 2026-12-22).

### 1.5 풀링 · 생성 비용

| # | 할 일 | 효과 | 상태 |
|---|---|---|---|
| P1 | **트럭 풀** `Logistics/TruckPool` + `IPooledTruck.ResetForPool`, 시작 때 Prewarm(줄 합계 + 하차 칸 수), MaxSize 64 | Instantiate 32ms · Destroy 56ms 끊김 제거. destroyed 0 | ✅ `c38f919` `68c2830` |
| P2 | 트럭 모델은 프리팹별 한 번 만들고 켜고 끔 (`InboundTruck.SetModel`) | 운행마다 모델 Destroy · Instantiate 제거 | ✅ `68c2830` |
| P3 | 풀 감시 숫자 `TruckPool.Created · Destroyed`를 패널에 | 누수 바로 보임 | ✅ `68c2830` |

### 1.6 main 브랜치에서 나온 것 (다른 작업자 · main 전용 커밋)

`proto-optimize`의 perf 커밋은 PR #18(`ff57bd5`)로 main에 모두 들어가 있다. 아래는 그 밖에 main에만 있거나 기능 커밋 속에 섞여 들어간 최적화다.

| # | 할 일 | 어디 | 효과 · 이유 | 커밋 |
|---|---|---|---|---|
| M1 | **화물 오브젝트 풀** | `Logistics/CargoPool` (`ObjectPool<Cargo>`), `Cargo`는 풀에서만 만들고 돌려줌. 화물 모델은 프리팹별 한 번 만들어 다시 씀(`Cargo.models`) | 상자 대량 생성 · 삭제 끊김 없음 | kim000420 `6750357` 등 |
| M2 | UI 연출 풀 | `UI/CashFlyEffect` — 꺼진 아이콘 원본을 풀에서 복제 | 돈 날아가기 연출마다 Instantiate 안 함 | kim000420 `febbd3e` |
| M3 | **하위 Canvas로 다시 묶기 막기** | `UI/LevelUpBanner` 루트에 하위 Canvas (`SiteBuilder`가 만듦) | 연출 중 매 프레임 바뀌는 열쇠 · 파티클 메시가 HUD 전체를 다시 묶지 않음 | SBS `4144476` |
| M4 | UI 도형을 흰 기본 텍스처 하나로 | `UIShape` · `LevelUpBurst` 등 | 같은 Canvas 안에서 한 드로우콜로 묶임 | SBS `4144476` |
| M5 | 파티클 값 미리 담기 | `LevelUpBurst.Restart` — 방향 · 거리 · 회전 · 지연 · 크기 · 색 배열을 다시 섞기만 | 재생마다 할당 0 | SBS `4144476` |
| M6 | **TMP 정점 캐시** | `ReceiptCurlVertex` — 메시 생성 직후(TEXT_CHANGED) 원래 정점을 캐시 → 매 프레임 캐시 → 변형 → `UpdateVertexData`만 | 글자를 매 프레임 다시 조판하지 않음 | SBS `e2167ec` |
| M7 | 거친 격자 | `ReceiptPaperGraphic` — 절취선 줄만 촘촘하게, 나머지 줄은 `coarseCols` | 종이 정점 수 감소 | SBS `e2167ec` |
| M8 | **`sharedMaterial(s)`만 쓰기** | 툰 · 외곽선 교체(`91bd6b2`), 벨트 · 트럭 · 사무실 등 전반 | `renderer.material(s)`는 인스턴스를 만들어 SetPass · 메모리가 늘어남 | kim000420 |
| M9 | 재질은 에셋으로 참조 | 트럭 대기 자리 재질 (`Shader.Find` 대신) | 빌드에서 셰이더가 빠져 null · 분홍이 됨 (성능보다 빌드 안정) | kim000420 `2c284c6` |
| M10 | 트럭 · 화물 연출 끝나면 원래 크기로 돌려 풀에 | `TruckPickupZone` | 풀 재사용 때 크기 누적 방지 | kim000420 `b54637c` |
| M11 | **ASTC 블록 확인 후 아틀라스** | `SkinnedCombine.TryAtlas` — 텍스처 크기(밉마다)가 블록으로 나누어떨어질 때만 | 실기기 ASTC 6×6 + 512² 유니폼에서 `CopyTexture`가 깨져 스킨이 깨지던 것 | charse `455e119` (main 전용) |
| M12 | Animator 부모까지 찾아 `Rebind` | `SkinnedCombine.Combine` 끝 | 1.2 R6의 애니 멈춤 수정 — main 쪽이 부모 Animator까지 본다 | charse `455e119` (main 전용) |
| M13 | 그림자 끈 뒤 URP 자동 값 | 렌더 에셋 `m_PrefilteringModeMainLightShadows` 3 → 0 | 그림자 꺼진 설정에 맞춰 셰이더 변형 정리 | charse `455e119` (main 전용) |

**주의 — 반대로 남은 것**: `MaterialPropertyBlock`을 ~~`Cargo` · `Shelf` 아이콘(`e7f011b`)~~(2026-12-18 공유 재질로) · `StaffWorker` · `SiteWalls` · `InboundTruck` 황금 트럭(`b54637c`, 매 프레임) · 벨트(`8683575`)에서 쓴다. SRP Batcher 호환을 깨서 드로가 하나씩 나간다 → 알파에서는 재질 변형(색별 공유 재질)이나 인스턴싱 프로퍼티로 바꾸는 것을 검토 (4장 3번과 같이).

---

## 2. 옮길 때 함정 (실제로 터진 것)

- **fbx Read/Write**: 바닥 타일 fbx(30개) · 알바 fbx(5개)는 Import 설정 Read/Write를 켜야 기기에서 합치기가 된다. 꺼져 있으면 조용히 따로 그림. **실제로 빠졌던 것**: 사무실 바닥 `Floor.fbx` → 타일 432개가 따로 그려져 Batches 1,364 (2026-12-04, 1.2e). 새 바닥 fbx를 넣으면 Read/Write부터 확인. 2026-12-05 추가로 켬: `worker_uniformT2.fbx`(꺼져 있어 기본 알바가 스킨 합치기에서 빠져 부품 4~5개씩 그림), 부지 벽 `wall_outside_S` · `wall_outside_L` · `window_outside` · `pillar_S` · `pillar_L`(2차 D1 벽 합치기). 합친 메시는 `UploadMeshData(true)`로 CPU 사본을 버리므로 **합친 결과를 다시 합칠 수 없다**.
- **`shader_feature_local` 변형은 에셋 재질이 써야 빌드에 들어간다**: 실행 중 `EnableKeyword`만 하는 변형은 빠진다 → `APC/Flat`의 `_VERTEX_COLOR`는 `Resources/M_RoleRing.mat`이 켜 두고, 컷아웃(`_WALL_CUTOUT`)은 `multi_compile`. 새 재질을 코드로 만든 직후 셰이더가 다시 가져와지면 키워드가 저장 안 될 수 있다(M_RoleRing이 흰색으로 나왔던 것) — 재질 인스펙터로 키워드 확인.
- **정적 배칭 · Static 쓰지 않음**: 모듈은 재배치로 움직이므로 런타임 합치기(`CombineTiles`)만 쓴다. 2026-12-04 다시 확인: 켜면 Batches는 줄지만 모듈 이동 때 `Parking`이 안 따라온다(정적 배칭이 위치를 굳힘). 바닥 · 안 오브젝트도 회전되므로 대상 없음 (사용자 결정).
- **스킨 합친 뒤 `Animator.Rebind()`** 필수: Animator가 꺼진 원래 부품으로 보임을 판단해 애니가 멈춘다(🟡).
- **아틀라스 전에 `SystemInfo.IsFormatSupported`**: 에디터 플랫폼이 Android면 텍스처가 ASTC라 PC GPU에서 아틀라스 생성이 예외 → 알바 초기화가 끊겨 "유령 알바"로 추정(🟡).
- **블롭 그림자는 GPU 인스턴싱 안 됨**(SRP Batcher로 하나씩).
- **추가 렌더 패스는 코드로** (`OutlinePasses`의 `beginCameraRendering` → `EnqueuePass`). 렌더러 피처로도 넣으면 두 번 그림.
- **빌드 뒤 `LiberationSans SDF - Fallback.asset` 되돌리기**(빌드가 매번 바꿈).
- **팔레트 충돌체**: 플레이어만 막고 A* 격자에서는 뺀다(`SiteNavGrid`, `StorageZone` 아래 무시) — 넣으면 알바 작업 자리가 막힘(🟡).
- 알바 · 지게차는 같은 0.5m 여유 격자를 써서 지게차 차체가 벽에 묻힐 수 있음(미해결, 지게차용 큰 격자 필요).

## 3. 측정 규칙

- **Deep Profile 끄고** 잰다(스크립트 약 100배 느려짐, 기록 4GB+로 Unity 멈춤 경험). `APC > Test > Nav Benchmark`는 자동으로 끄고 되돌림.
- 성능 패널(F2) · 디버그 메뉴는 **닫고** 잰다 — 측정 도구가 수치를 깎는다.
- 에디터 280ms 스파이크는 `EditorLoop`(Inspector · 콘솔 등) → 게임 문제 아님. 그 다음 프레임 물리 14회 몰림도 이것의 후유증.
- Rendering이 튀는 것은 대부분 `WaitForGPU` = GPU 대기. Profiler GPU Usage 모듈로 패스별 확인. `GfxDeviceD3D12.WaitForLastPresentation`도 전부 그 안의 `WaitForGPU`였다 (2026-12-04, 1.2d).
- **에디터 렌더 수치는 PC 렌더 에셋 기준** (빌드 대상 Windows → 품질 `PC`: SSAO · Depth-Normal 프리패스 · CopyColor). 기기 기준으로 보려면 Play 중 `QualitySettings.renderPipeline = Mobile_RPAsset`(같은 화면 Batches 501 → 285, 정점 절반) 또는 빌드 대상을 Android로. GPU 모듈 "Other"는 이 패스들이 대부분.
- 기기 측정 APK는 **Development 빌드**(GC 수치가 그때만 나옴). 정확한 원인은 adb로 Profiler 붙여 캡처.
- 30 고정 뒤에는 FPS 대신 **CPU ms/프레임**으로 여유를 본다(33ms 아래면 여유).
- 원인 가르기는 A/B 토글(알바 애니 · 그림자 · 해상도 ½ · 판단 ×4)을 한 번에 하나씩 → 이번엔 `Think x4`만 효과.

## 4. 아직 안 한 것 (알파에서 다음 후보, 효과 큰 순)

1. **새 APK 실기기 재측정** — `CarriedIndex` · 판단 상한 · 직무별 목록 · 스킨 합치기 · 설정 A2~A9 모두 기기에서 아직 안 잼. 기준: 200명 줌아웃 CPU 407ms.
2. **판단 0인데 남는 131ms** 내역 확정(기기 Profiler 캡처, 줌아웃 · 시간 멈춤).
3. 드로: 알바 링 · 블롭 그림자 · 먼지(각 55~69 드로) 합치기(`RenderMeshInstanced`가 안 그려진 원인부터), 모듈 소품 · 배경 메시 합치기(94~394), 선반 · 상자 TMP 글자를 텍스처로 / 줌아웃 때 숨기기, fbx 내장 재질을 `M_Prop`으로 통일, 줌아웃 때 외곽선 끄기.
4. 정점 많은 모델 LOD / 저폴리 (트럭 5417 · 튤립 1110 · 선반 988).
5. **카메라 최대 줌아웃 제한** — 가장 싸고 확실(줌아웃 CPU 38 → 146ms). 기획 결정 필요. **주의 (2026-11-30)**: 사용자 요청으로 최대 거리 40 → 60으로 오히려 늘림 — 60m에서 실기기 FPS 확인 필요.
6. A* 장애물을 충돌체 대신 데이터로(`INavObstacleSource`), ChooseStand 후보 미리 굽기 · 슬롯 인원 카운터.
7. 메모리: ~~TMP 폰트 아틀라스 4096² → 2048~~ 쓰는 두 개는 2048²로 끝(2차 M3, 2026-12-05, 1.2g). 오디오 압축 · Load Type 확인.
8. 작은 것 (2차 4.6에서 `SiteWalls.LateUpdate` 꺼져 있고 다 숨었으면 바로 return · `StressGauge` · `SiteExpansion` 글자는 끝, Animator Culling은 이미 프리팹에 됨): `PlayerMover.CarryReach` 짐 바뀔 때만, `ConveyorBelt`의 `DOTween.IsTweening` → bool, `GuideArrow` 별도 Canvas, Animator Culling = Cull Update Transforms, `Physics.simulationMode = Script`(BeltPlacer 겹침 검사 확인 뒤), 남은 GC 90~130KB/s(떠오르는 글자 TMP `AddComponent`).

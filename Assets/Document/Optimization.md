# 최적화 정리

> 기준: 2026-12-24 리팩터 구조(APC_refactor main). 지금 들어간 최적화 · 측정값 · 함정 · 다음 후보를 적는다.
> 원본 프로토타입에서 옮긴 기록(2026-11-27 ~ 12-22)은 git `551d60e3`의 이 파일. 리팩터 단계별 측정은 [RefactorCheckList.md](RefactorCheckList.md) R9 · R10.

## 0. 측정 기준 · 도구

- **저사양 기기**: RAM 8GB · MTK · 720 × 1612. Vulkan 드라이버가 GPU 시간을 주지 않는다(N/A). 저사양 판정은 RAM 4GB 이하(GDD 17 #12).
- **기준 장면 (G2)**: DEBUG [최종 형태] Lv.15 — 오브젝트 328개 · 알바 52명.
- **도구**

| 도구 | 어디 | 무엇 |
|---|---|---|
| 성능 패널 | `PerformanceHUD` (F2) | FPS · CPU ms · GC · 드로 |
| 알바 이동 비교 | DEBUG `Bench 100 workers`, 기기는 실행 인자 `-staffbench` (`StaffMoveBench`) | 최종 형태 · 알바 100명에서 지금 / 이동 막음 / 애니 끔 / 알바 안 그림을 번갈아 잼. 결과 `persistentDataPath/StaffBench/*.csv` |
| 상자 부하 | 메뉴 `APC/측정/상자 부하 (R9)` | 상자 약 2만 개를 채워 프레임 · 오브젝트 수 |
| 길찾기 벤치 | 메뉴 `APC/Test/Nav Benchmark (A* vs NavMesh)` | 알바 수별 길찾기 ms |
| 기기 빌드 | 메뉴 `APC/Build/Android — 성능 비교 · 개발` / `· 릴리즈` | 개발 = GC · 드로 값 나옴, 릴리즈 = 실제 프레임 |
| 그래픽 API A/B | 메뉴 `APC/Build/Android — Tycoon GLES3` | Vulkan과 GLES3 비교 (기기 비교 아직) |
| 목표 프레임 | DEBUG `[30] [60] [120]` (`FrameLimit`, 기본 30, PlayerPrefs) | |

## 1. 지금 들어간 것

### 1.1 설정 · 빌드

- 목표 프레임 기본 30 (`FrameLimit`). 흔들리는 60보다 고른 30이 덜 끊기고 발열이 적다.
- 메인 라이트 실시간 그림자 끔(기본) — 설정에서 켤 수 있고 매번 꺼진 채 시작(GDD 17 #13). 대신 블롭 그림자 · 구운 색.
- Frame Timing Stats 켬(기기 GPU 시간). 디버그 메뉴 · 성능 패널은 릴리즈 빌드에도 들어감(`DebugMenu.releaseBuild`, 기기 측정 · 치트용 사용자 결정).
- 로그: `GameLog`(정보 · 경고는 `APC_LOG` 심볼이 없으면 빌드에서 빠짐), 에러는 `ErrorReporter`가 지표로 보냄 (R10-2).

### 1.2 렌더링

| 무엇 | 어디 | 효과 |
|---|---|---|
| **더미 · 벨트 위 상자 = 데이터 + 인스턴싱 그리기** | `CargoInfo` struct · `CargoRenderer`(`Graphics.RenderMeshInstanced`) | 부하 때 상자 GameObject 9,352 → 877, Transform 90,382 → 48,099 (R9) |
| 상자 · 캡슐 재질 GPU 인스턴싱 | 상자 변형 재질 · 캡슐 재질 8개 `enableInstancing` | 인스턴싱 묶음이 깨지지 않게 (R14) |
| 역할 원판 · 블롭 그림자 묶기 | `DecalBatch` | 알바마다 1드로 → 층마다 묶음 |
| 색별 공유 재질 | `TintedMaterials` | `MaterialPropertyBlock` 대신 → SRP Batcher 유지 |
| 머리 위 UI 한 시스템 | `Visuals.Billboards` | 스트레스 게이지 · 지게차 말풍선 · 빌보드를 한 번에 (R9-5) |
| 스킨 합치기 | `SkinnedCombine` | 알바 부품을 메시 1개로 (ASTC 블록이 맞을 때만 아틀라스) |
| 외곽선 패스는 코드로 | `OutlinePasses` (`beginCameraRendering` → `EnqueuePass`) | 렌더러 피처와 겹쳐 두 번 그리지 않게 |
| 줌아웃 때 글자 숨김 | `CameraRig.HideWhenZoomedOut` | 선반 · 보관함 용량 글자 1개 = 1드로 |
| 벽 구멍은 이벤트 때만 | `WallCutout` (시작 · 넓히기 · 옮기기 · 레벨) | 0.5초마다 하던 렌더러 전체 스캔 12.7ms 제거 |
| 벽 밖 오브젝트 구멍은 나눠서 | `WallCutout.Occluders` (2026-12-28): 렌더러 모으기 = 프레임마다 한 덩어리, 가림 확인 = 0.1초마다, 겹칠 때만 재질 사본 | NewGame 시작 배치(후보 90개) 에디터 1회 0.08ms. 기기 · 최종 형태는 안 잼 |
| SoftTone 재질별 변형 | `APC/SoftTone` 키워드 `_HUE_OFF`(회색 · 바닥) · `_EDGE_OFF`(모서리 데이터 없는 메시) · `_RIM`(공 · 플라스틱만), 명암 · 바닥 그라데이션은 정점에서 (2026-12-28) | 픽셀 비용 2장 표 |
| 배경 꽃 · 풀 그림자 끔 | `SiteBackground.SimplifyForFar` (2026-12-28) | 그림자 물체 삼각형 397,648 → 54,648. 렌더 1회는 빨라지지 않음 (2장) |
| 하위 Canvas | `LevelUpBanner` 등 매 프레임 움직이는 UI | HUD 전체를 다시 묶지 않음 |
| `sharedMaterial(s)`만 | 툰 · 외곽선 · 벨트 · 트럭 | `material(s)` 인스턴스 → SetPass · 메모리 증가 막음 |

### 1.3 CPU

| 무엇 | 어디 | 효과 |
|---|---|---|
| **틱 매니저** | `Core.Ticker` (`IUpdate` · `ILateUpdate`) | Unity가 부르던 Update · LateUpdate 약 1,800 → 387 + 281, 할 일 없는 존 · 수리는 빠짐 (R9-4) |
| 알바 길찾기 = 격자 A* | `StaffNav` · `RoomPathfinder` · `SiteNavGrid` | NavMesh 삭제, 길찾기 0.36 → 0.07ms/프레임 |
| 알바 판단 흩기 · 상한 | `StaffWorker`, `StaffRules.maxThinksPerFrame` 15 · `idleThinkMultiplier` 4 | 판단이 한 프레임에 몰리는 스파이크 · 악순환 차단 (200명 줌아웃 407 → 195ms) |
| 든 화물 집계 캐시 | `CarriedIndex` | 전원 스택을 매번 돌던 것 → 프레임에 한 번 |
| 숫자 글자는 바뀔 때만 | `Core.NumberText` + TMP `SetText("{0}", n)` | 문자열 할당 없음 (R10-1) |
| 벨트 이동 Job | **안 함** — 벨트 몫 평균 0.06ms라 Job 준비 비용이 더 큼 (R9-3 판단) | |

### 1.4 풀링

- 트럭 풀 `TruckPool`(시작 때 미리 만듦 · 최대 64) — Instantiate 32ms · Destroy 56ms 끊김 제거. 트럭 모델은 프리팹별 한 번 만들고 켜고 끔.
- 상자 풀 `CargoPool` — 들고 있는 · 연출 중인 상자만 GameObject.
- VFX 풀 `VfxPool` (메뉴 `APC/VFX/VFX 풀 자가 점검`), 돈 날아가기 `CashFlyEffect`.

### 1.5 GC 규칙 (자주 도는 코드, TechStack 5.4)

1. 목록은 `IReadOnlyList<T>` 대신 `List<T>` 그대로 내준다(읽기만). 남의 `IReadOnlyList`는 인덱스 `for`. 인터페이스 `foreach`는 열거자 박싱.
2. 바깥 변수를 잡는 람다를 판단마다 만들지 않는다 → 필드 + switch.
3. 결과용 `Dictionary` · `List`는 호출자가 넘겨 재사용(`Clear` 후 채움).
4. `Dictionary` 키 튜플에 enum을 넣지 않는다 — `(int)`로.
5. 자주 찍힐 수 있는 로그는 `GameLog`로 (빌드에서 빠짐).

## 2. 측정값

에디터 · 같은 세션 A/B (R9, 2026-12-22):

| | 리팩터 전 (R8 끝) | 지금 (R9 끝) |
|---|---|---|
| G2 평상시 Lv.15 프레임 (10초 평균 · p99) | 12.52ms · 22.78 | **10.73ms** · 20.01 |
| G2 Draw Calls · GC/프레임 | 254 · 15.7KB | 254 · 16.4KB |
| 상자 2만 1천 개 부하 프레임 | 14.69ms | 14.39ms |
| 부하 중 스크립트 합 | 5.49ms | 4.85ms |
| 부하 중 Draw Calls · GC/프레임 | 295 · 17.9KB | 408 · 21.6KB |

- 부하 때 Draw Calls · GC가 는 것은 인스턴스 묶음 × 패스 수 때문 — 기기에서 다시 볼 것.
- GC (R10-1, 사용자 세이브 Lv.3 1배속): 14.68 → 13.77KB/프레임, Play 루프 안 게임 할당 약 1.4 → 0.9KB (나머지는 에디터 몫).
- `APC/SoftTone` Hue Shift (2026-12-28, 에디터 GTX 1660, 2048² 화면 한 겹): 기본 0.26 → 0.37ms, 장난감 표면 0.71 → 0.81ms. 그늘 색의 색상은 정점에서 구한다(픽셀에서 구하면 0.40ms).
- `APC/SoftTone` 변형 (2026-12-28, 같은 조건 · 한 겹 ms): 최적화 전 0.377 → 기본 0.307 · `_EDGE_OFF` 0.259 · `_HUE_OFF` 0.194 · 둘 다 0.149 · `_RIM` 0.350 / 장난감 표면 0.809 → 0.757 · `_EDGE_OFF` 0.721. Hue Shift 전 곱하기 셰이더는 0.261.
- 배경 꽃 · 풀 400개 그림자 끔 (2026-12-28, NewGame · Mobile 에셋 · 1080×1920 · GTX 1660, 켬/끔 번갈아 각 60회 중앙값): 렌더 1회 5.07 → 5.46ms — PC에서는 이득 없음(같은 조건끼리도 0.46ms까지 흔들려 오차 범위). 그림자 전체를 켬 → 끔으로 바꿔도 4.75 → 4.56ms라 PC에서는 그림자 비용이 작다. 기기에서도 이득이 없으면 되돌린다.
- 패스 확인 (2026-12-28, NewGame 메인 카메라): Mobile 에셋 = 깊이 프리패스 · DepthNormals · SSAO 없음. PC 에셋(에디터) = SSAO 때문에 DepthNormals 프리패스 + CopyColor가 돈다. Android는 PC 등급을 안 쓴다.
- **기기(G7) 측정은 아직** — CheckList T-4. 알바 이동만 아래에서 쟀다.

### 2.1 알바 100명 이동 Before (2026-12-28)

기기 NAV X1(Android 10 · MT6763 · RAM 2.9GB · 720×1612 · Vulkan · 저사양 등급), 최종 형태 Lv.15. 메인 스레드 ms.

개발 빌드, 방식마다 8초 × 3회 평균 (`StaffMoveBench`):

| 장면 · 화면 | 지금 | 이동 막음 | 애니 끔 | 알바 안 그림 |
|---|---|---|---|---|
| 100명 걷기 · 가까이 | 32.98 | 31.09 (−1.89) | 32.17 (−0.81) | 32.18 (−0.80) |
| 100명 걷기 · 최대 줌아웃 | 34.38 | 32.38 (−2.00) | 33.59 (−0.79) | 33.38 (−1.00) |
| 할 일 없음 · 가까이 | 31.32 | — | — | 30.11 (−1.21) |
| 할 일 없음 · 최대 줌아웃 | 31.27 | — | — | 29.86 (−1.41) |

- **이동에 드는 몫 = 약 2ms** (걷기의 지금 − 이동 막음). 그중 길찾기 `Nav.Path` 약 0.01ms, 몸 옮기기 `Nav.Move` 약 0.5ms. 나머지 약 1.4ms는 원인 확인 전.
- 바쁨 장면은 회차마다 3 ~ 6ms 흔들려 방식 비교에 쓰지 않는다. 이동을 막으면 상자 일도 줄어 차이가 부풀려진다. 이때 약 86%가 서 있었다.
- 걷기 장면의 `가까이`는 알바가 흩어져 화면에 거의 안 잡힌다 — 그리는 비용은 최대 줌아웃 값으로 본다.

릴리즈 빌드, 100명 걷기 · 방식마다 **3초 × 1회 (시간이 없어 짧게 잰 참고값, 판정에는 쓰지 않는다)**:

| 화면 | 지금 | 이동 막음 | 애니 끔 | 알바 안 그림 |
|---|---|---|---|---|
| 가까이 | 30.57 | 27.81 (−2.75) | 28.17 (−2.40) | 28.50 (−2.07) |
| 최대 줌아웃 | 30.89 | 28.46 (−2.43) | 29.76 (−1.13) | 29.26 (−1.63) |

- 가까이 "지금"은 장면을 바꾼 직후 첫 측정이라 높게 나왔을 수 있다. 8초 × 3회 릴리즈 측정은 아직.

## 3. 함정 (실제로 터진 것)

- **인스턴싱은 재질 사본에도 켜야 한다**: R9 `CargoRenderer`가 재질 사본에만 인스턴싱을 켜 빌드에서 선반 · 팔레트 상자가 안 보이고 숫자만 올랐다(2026-12-23 고침). 새 상자 · 캡슐 재질은 에셋에서 `enableInstancing`을 켠다.
- **fbx Read/Write**: 바닥 타일 · 알바 fbx는 Read/Write를 켜야 기기에서 합치기가 된다. 꺼져 있으면 조용히 따로 그림.
- **`shader_feature_local` 변형은 에셋 재질이 써야 빌드에 들어간다**: 실행 중 `EnableKeyword`만 하는 변형은 빠진다 (`APC/Flat`의 `_VERTEX_COLOR`는 `M_RoleRing`이 켜 둠).
- **정적 배칭 · Static 쓰지 않음**: 오브젝트를 옮길 수 있어서 런타임 합치기만.
- **스킨 합친 뒤 `Animator.Rebind()`** (부모 Animator까지) — 안 하면 애니가 멈춘다.
- **아틀라스 전에 `SystemInfo.IsFormatSupported` · ASTC 블록 확인** — 에디터 플랫폼이 Android면 PC GPU에서 예외 → 알바 초기화가 끊김.
- **블롭 그림자는 GPU 인스턴싱 안 됨**(SRP Batcher로 하나씩).
- 빌드 뒤 `LiberationSans SDF - Fallback.asset` 되돌리기(빌드가 매번 바꿈).
- 팔레트 충돌체는 플레이어만 막고 A* 격자에서는 뺀다 — 넣으면 알바 작업 자리가 막힘.

- **셰이더를 고친 직후 첫 Play 화면은 믿지 않는다**: 에디터가 변형을 비동기로 컴파일하는 동안 GPU Resident Drawer 물체가 통째로 안 보인다(2026-12-28). 다시 Play해서 본다.

## 4. 측정 규칙

- **모든 최적화는 Before/After를 수치로 남긴다** (2026-12-28 사용자): 고치기 전에 먼저 재고, 조건(기기 · 해상도 · 씬)과 함께 2장에 적는다. 효과가 없어도 적고, 못 쟀으면 "측정 안 함".
- **Deep Profile 끄고** 잰다(스크립트 약 100배 느려짐). `Nav Benchmark`는 자동으로 끄고 되돌림.
- 성능 패널 · 디버그 메뉴는 닫고 잰다.
- 에디터 280ms 스파이크는 `EditorLoop`(Inspector · 콘솔) → 게임 문제 아님.
- Rendering이 튀는 것은 대부분 `WaitForGPU`. Profiler GPU Usage로 패스별 확인.
- **에디터 렌더 수치는 PC 렌더 에셋 기준**(SSAO · Depth-Normal · CopyColor). 기기 기준으로 보려면 Play 중 `QualitySettings.renderPipeline`을 Mobile 에셋으로.
- 30fps 고정 뒤에는 FPS 대신 **CPU ms/프레임**으로 여유를 본다(33ms 아래면 여유).
- A/B는 같은 세션에서 코드만 되돌려 잰다(다른 날 수치는 비교하지 않음). 토글은 한 번에 하나씩.

## 5. 다음 후보 (효과 큰 순)

1. **기기 재측정 (G7)** — 리팩터 뒤 실기기 FPS · 1% low · GC · 드로 · 발열 30분. 기준: 200명 줌아웃 CPU 195ms(원본).
2. **카메라 최대 줌아웃** — 가장 싸고 확실(줌아웃 CPU 38 → 146ms). 지금 60m, 기획 결정 필요(GDD 17 #11).
3. 드로: 오브젝트 소품 · 배경 메시 합치기, 선반 · 상자 TMP 글자를 텍스처로, 먼지 파티클 묶기.
4. 정점 많은 모델 LOD / 저폴리 (트럭 5,417 · 튤립 1,110 · 선반 988).
5. 그래픽 API Vulkan vs GLES3 기기 비교.
6. 남은 `MaterialPropertyBlock` (`StaffWorker` · `SiteWalls` · 황금 트럭) → 공유 재질.
7. A* 장애물을 충돌체 대신 데이터로, 지게차용 큰 격자(지게차가 벽에 묻힘 — GDD 17 #17).
8. 메모리: 오디오 압축 · Load Type, `Resources` 정리(RefactorCheckList R12-2).

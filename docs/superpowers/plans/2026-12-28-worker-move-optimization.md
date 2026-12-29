# 알바 이동 최적화 비교 계획

> **실행하는 에이전트에게:** superpowers:executing-plans로 작업 순서대로 진행한다. 단계는 체크박스로 표시한다.

**목표:** 알바 100명에서 이동 방식 3가지를 같은 조건으로 재고, 가장 좋은 것만 남긴다.

**방법:** 먼저 측정 도구와 기준값을 만들고, 각 안으로 줄일 수 있는 최대치를 확인한다. 그다음 시제품을 디버그 토글로 넣어 같은 세션에서 비교한다. 진 안의 코드는 지운다.

**브랜치:** `feat/worker-move-optimization` · **이슈:** [HyunSuuuu/APC_refactor#9](https://github.com/HyunSuuuu/APC_refactor/issues/9)

## 이어서 하기 (2026-12-29 멈춘 자리)

**끝난 것:** 1 ~ 6번의 시제품과 PC 측정, 알바 흩어져 걷기(`NavLanes`). 수치는 `Optimization.md` 2.1 ~ 2.5.
**멈춘 곳:** 7번 휴대폰 After. 릴리즈 APK는 2026-12-29에 만들었지만(빌드한 PC의 `Builds/Android/Perf/APC_Refactor_Release.apk`, 약 69MB, git에는 없음) 휴대폰에 설치하지 않았고 새로 잰 값도 없다.

**다음 순서**
1. **그 PC에서 이어 가면 빌드는 건너뛰고 2번부터** (앱 ID는 이미 측정용 릴리즈 ID). 다른 PC면 Unity를 Android로 전환하고 릴리즈 빌드(`APC/Build/Android — 성능 비교 · 릴리즈`). 결과 `Builds/Android/Perf/APC_Refactor_Release.apk`
   - 2026-12-29 빌드는 성공했지만 7시간 24분 걸렸다 — "Building Gradle Symbols"에서 오래 머물렀다 (원인 모름).
   - "Unsupported Input Handling on Android" 창이 뜨면 Ignore (입력 설정이 Both라서 나는 경고, 그동안 빌드가 멈춰 있다).
   - Unity 창이 뒤에 있으면 `EditorApplication.delayCall`이 안 돌 수 있다. 메뉴도 이것을 쓰므로 창을 앞에 둔다.
   - 빌드가 중간에 끊기면 `ProjectSettings.asset`에 임시 값(앱 ID `….refactor…` · 이름 `APC Refactor` · `androidUseCustomKeystore: 0`)이 남는다. 커밋하지 말고 되돌린다.
2. `adb install -r`. 휴대폰(NAV X1)의 측정용 앱은 `com.UnityTechnologies.com.unity.template.urpblank.refactor.dev.refactor`(릴리즈) · `….refactor.dev.refactor.dev`(개발)이고, 12-28에 쓴 PC의 디버그 키로 서명됐다.
   - 지금 `PerfCompareBuilds`가 만드는 ID는 `….refactor`다. 같은 ID의 앱이 이미 있는데 **다른 키로 서명됐고 세이브가 들어 있다**. 지우지 말고, 측정용 ID로 빌드하거나 새 ID를 쓴다.
   - 다른 PC에서 빌드하면 키가 달라 측정용 앱도 덮어쓰기가 거부된다.
3. 실행: `adb shell am start -n 앱ID/com.unity3d.player.UnityPlayerGameActivity -e unity -staffbench=2`로 짧게 확인한 뒤 `-staffbench=8:walk`(걷기만, 약 7분). `:walk`는 컴파일만 했고 아직 돌려 보지 않았다.
4. 결과: `/sdcard/Android/data/앱ID/files/StaffBench/시각.csv`. **같은 빌드 안에서** `boneSkin` · `animOff` · `moveOff` · `managerFlow`를 `base`와 비교한다. 12-28 Before는 코스튬 절반 · 한 줄 걷기라 직접 비교하지 않는다.
   - 12-28 릴리즈에서는 `gpuMs`가 NA였다. 본 베이킹의 GPU 부담은 `frameMs` · `renderMs`로 짐작한다.
5. 구간별 원인이 필요하면 개발 빌드로 한 번 더. 그다음 사용자가 고른다: 본 베이킹을 나머지 상태 · 모델 14종으로 넓힐지, 진 Flow 코드를 지울지.

**알아둘 것**
- 본 베이킹은 기본 꺼짐. DEBUG `Anim:` 버튼으로 켠다. Flow는 `Move:` 버튼.
- `FinalFormTests`(Game)는 세이브의 파트가 테스트 중에 바뀌면 "알바 16 → 0"으로 실패한다 (오전 알바 퇴근). 다시 돌려 확인한다.
- `NewGame`에서 레벨을 올리는 디버그 치트(`while (!level.IsMax) level.LevelUpNow(…)`)를 시작 직후 부르면 에디터가 멈춘다. 이 브랜치의 변경이 아니며 아직 안 고쳤다.
- `NavMeshObstacle` 제거는 이 브랜치와 별개라 넣지 않았다. 브랜치 `perf/remove-navmesh-obstacle`에 있다 (이 브랜치 위에 커밋 하나).

**요구 사항 (사용자, 2026-12-28)**
1. 본 베이킹(텍스처), Animator 없이 본 회전만
2. 특별한 목적 없는 이동은 Flow를 깔아서
3. 매니저 급만 A*, 나머지는 매니저가 깐 Flow를 따라
- 기준: 알바 100명 고용 성능을 재서 가장 좋은 것

## 코드에서 확인한 것

- **길찾기는 이미 싸다.** 기록상 0.07ms/프레임(`Optimization.md` 1.3). `RoomGates`가 방 · 문마다 거리 지도를 미리 구워 두어, 지금 A*도 방 사이는 그 지도를 따라간다. 2 · 3안의 이득은 `Nav.Path` 시간보다 클 수 없다.
- **옛 기기 기록에서 큰 몫은 알바 판단과 드로 수였다** (200명 줌아웃, 애니 끄기는 효과 거의 없음). 1안은 Animator 비용보다 스킨 인스턴싱으로 드로를 줄이는 쪽이 관건이다.
- `Nav Benchmark` 메뉴는 캡슐로 길찾기만 재므로 애니 · 드로 비교에 쓸 수 없다. 실제 알바로 재는 도구가 필요하다.
- 애니 상태 전환은 `CharacterAnimator` 한 곳, 길 요청은 `StaffNav.SetPath` 한 곳을 지난다. 시제품은 이 두 곳에 끼운다.

## 지킬 것

- Unity 6000.3.26f1 · URP 17.3.0. 새 패키지는 넣지 않는다.
- 측정 규칙은 `Optimization.md` 4장: Deep Profile · 성능 패널 끔, 같은 세션 A/B, 한 번에 하나씩.
- 토글 기본값은 항상 지금 방식. 세이브는 건드리지 않는다.
- 작업 폴더에 있던 미커밋 변경 23개(프리팹 등)는 이 작업의 커밋에 섞지 않는다.

## 작업 목록

### 1. 알바 100명 측정 도구 (에디터 · 휴대폰 공용)

최종 판정이 휴대폰이라 에디터 메뉴가 아니라 **게임 안에서 도는 도구**로 만든다.

**파일:** 새 `Assets/Scripts/Debugging/StaffMoveBench.cs`, 고침 `DebugMenu.cs`(시작 버튼)

- [x] 시작 방법 두 가지: 디버그 메뉴 버튼, 앱 실행 인자 `-staffbench`(adb로 자동 실행)
- [x] 장면 고정: 최종 형태 Lv.15, 세이브 막음(`DebugBlockSave`), 1배속, 프레임 제한 끔, 난수 시드 고정
- [x] 알바를 정확히 100명으로 맞춤: `StaffService.Spawn`으로 0.1초마다 한 명, 직무는 고정 순서
- [x] 측정 장면 3개: **할 일 없음** · **바쁨** · **100명 모두 걷기**(이동 부하를 바로 봄). 화면은 가까이 · 최대 줌아웃
- [x] 방식마다 2초 안정 → 8초 측정, 차례를 바꿔 3번. 방식 = 지금 · 이동 막음 · 애니 끔 · 알바 안 그림
- [x] 기록(모든 빌드): 메인 스레드 · 렌더 스레드 ms 평균 · p99(`FrameTimingManager`), 알바 상태별 수(작업 이동 · 대기 이동 · 서 있음 · 작업 중), 길 요청 횟수, 판단 횟수
- [x] 기록(에디터 · 개발 빌드만): 아래 구간별 ms, Draw Calls, GC/프레임. 없는 값은 0이 아니라 "없음"

| 구간 | 마커 | 지금 있나 |
|---|---|---|
| 할 일 고르기 | `Staff.Think` | 새로 |
| 대기 위치 고르기 | `Staff.WaitSpot` | 새로 |
| 서는 자리 고르기 | `Staff.ChooseStand` | 새로 |
| 길찾기 | `Nav.Path` | 있음 |
| 몸 옮기기 | `Nav.Move` | 있음 |
| 애니메이션 · 스키닝 | Unity 내부 마커 | 있음 |

- [x] 결과: `persistentDataPath/StaffBench/<시각>.csv`와 로그 `[StaffBench]` 한 줄 요약. 앱을 켠 채 끝내고 adb로 꺼내 옴
- [ ] 확인: 같은 설정으로 두 번 재서 메인 스레드 평균 차이가 5% 안인지. 넘으면 측정 시간을 늘린다

### 2. 기준값과 최대 이득 → 진행 여부 결정

- [ ] 지금 방식을 에디터에서 재고, 7번의 순서로 휴대폰에서도 잼
- [x] 1안의 최대 이득: Animator를 끈 상태, 알바 렌더러까지 끈 상태를 각각 측정
- [x] 2 · 3안의 최대 이득: `Nav.Path` 값
- [x] 4 · 5번에 더한 항목의 최대 이득: `Staff.WaitSpot` · `Staff.Think` · `Staff.ChooseStand` · `Nav.Move` 값
- [x] 이동 몫 중 이름 없던 약 1.4ms의 원인 (에디터, Optimization 2.1): 걷기 먼지 파티클 · 꺼진 코스튬까지 든 큰 계층. 휴대폰 확인은 아직
- [x] 먼지 · 안 입은 코스튬 정리 (Optimization 2.2, 에디터 약 −0.2 ~ −0.4ms, 정리 수준). 휴대폰 After는 아직
- [x] **멈춤 지점:** 이득이 작아도 모두 구현하고 방법 · 수치를 남긴다 (2026-12-29 사용자)

### 3. Flow 공용 부품 (2 · 3안)

**파일:** 새 `Assets/Scripts/Navigation/FlowField.cs`, 고침 `NavCrowd.cs`, 새 `Assets/Tests/EditMode/FlowFieldTests.cs`

**인터페이스**
- `FlowField(NavGrid grid)`
- `bool Build(int goalCell)`: 목표에서 거꾸로 퍼뜨려 칸마다 거리와 다음 칸을 채움. 목표가 막혔으면 false
- `int Next(int cell)`: 다음 칸. 목표이거나 닿지 못하면 -1
- `float Distance(int cell)`: 남은 거리(m). 닿지 못하면 `float.PositiveInfinity`
- `bool NavCrowd.SetFlow(int agent, FlowField flow, NavGrid grid, Vector3 to, int snapCells)`: Flow를 따라가다가 자기 자리 `to`가 `grid.LineOfSight`로 보이면 곧장 감

- [x] 테스트 먼저: 벽을 돌아가 목표에 닿음 · 벽 모서리를 대각선으로 자르지 않음(`GridAStar`와 같은 규칙) · 막힌 섬은 `Next` = -1 · 닫힌 방을 지나지 않음
- [x] `NavCrowd` 테스트: Flow로 출발한 알바가 `to`에 정확히 서고 `RemainingDistance`가 0이 됨
- [x] 구현 뒤 EditMode 45/45 통과
- [x] 씬 연기 5/5 · 최종 형태 2/2 통과 (2026-12-29). 한 번 에디터가 멈춘 것은 이동 코드와 무관한 디버그 치트의 무한 반복 (CheckList 인수인계)

### 4. 2안: 목적 없는 알바

**목적 없음의 정의 (2026-12-28 사용자):** 할 일을 찾지 못해 서 있거나 서성거리는 것. 대기 위치로 가는 이동도 포함. 코드에서는 `Waiting` · `ParkTrip` · `Parked` 상태다. 지금 코드에 서성거리는 동작은 없고 그 자리에 서 있는다.

**파일:** 고침 `StaffNav.cs` · `StaffMover.cs` · `StaffTripStates.cs` · `StaffWaitSpot.cs` · `DebugMenu.cs`

- [x] 토글 `StaffNav.MoveMode { AStar, IdleFlow, ManagerFlow }`, 기본 `AStar`. 디버그 메뉴에 버튼
- [x] **이동:** `ParkTripState`만 대기 구역(`StaffWaitSpot.Zone`)별 Flow를 씀. 휴게 · 퇴근 · 지게차는 목적이 있으므로 그대로
- [x] Flow는 구역별로 한 번 만들어 재사용. 격자를 다시 구우면(`Finish` · `NotifyObstacleChanged`) 버리고, 따라가던 알바는 `RefreshPath`
- [x] Flow로 닿지 못하면 A*로 되돌아감. 캡슐 맵 2층도 A*
- [x] **만들지 않음** (휴대폰 `Staff.WaitSpot` 0.000ms, 2.4) — 대기 위치 고르기 (별도 토글): 지금은 알바마다 후보 수십 곳을 다른 알바 전원과 비교한다. 구역마다 대기 자리 목록을 한 번 만들고 빈자리를 나눠 주는 방식으로 바꿈
- [x] (위와 같이 만들지 않음) 정확성: 자리 겹침 없음 · 존을 막지 않음 · 알바가 사라지면 자리 반납
- [ ] Play 확인: 해금 · 재배치 · 벨트 설치 중에 멈추거나 벽을 뚫는 알바가 없는지
- [x] 1번 도구의 한가함 장면으로 측정

### 5. 3안: 목적지가 있는 이동

**매니저 = 최적화용 숨은 역할 (2026-12-28 사용자 확정).** 직무 · 화면 · 고용 · 세이브에 나타나지 않는다.

**파일:** 고침 `StaffNav.cs` · `StaffMover.cs` · `StaffTripStates.cs` · `StaffWorkStates.cs`

- [x] **매니저 Flow:** 같은 구역으로 가는 알바 중 첫 번째가 매니저. 매니저는 A*로 가고 그 구역의 Flow를 깐다. 나머지는 Flow를 따르다가 각자 서는 자리로 감
- [x] 매니저가 일을 바꾸거나 해고 · 휴식에 들어가도 Flow는 남고, 다음 알바가 매니저가 됨
- [x] 따라갈 Flow가 없거나 닿지 못하면 A*
- [x] **만들지 않음** (걷기에서 `Tick.StaffWorker` 전체가 0.18ms) — **이동 중 계산 줄이기 (별도 토글, 2번에서 몫이 보일 때만):**
  - 도착 판정: 매 프레임 남은 길 전체를 더하는 대신, 마지막 구간에 들어섰을 때만 거리를 잼
  - 목표 재확인: 지금은 가는 내내 0.25초마다 확인. 멀 때는 드물게, 가까워지면 지금대로. 헛걸음 수가 늘지 않는지 같이 셈
- [ ] 4번과 같은 Play 확인 + 짐을 든 채 멈추는 알바가 없는지, 바쁨 장면으로 측정

### 6. 1안: 본 베이킹

**파일:** 새 `Assets/Scripts/Visuals/BoneSkin.cs` · `Assets/Shaders/BoneSkin.hlsl`, 고침 `CharacterAnimator.cs` · `SkinnedCombine.cs` · `APC_Toon.shader`와 알바에 그려지는 외곽선 셰이더

- [x] **모델 1종 · idle과 walk만** 먼저: 클립을 30fps로 샘플링해 본마다 회전 + 위치를 텍스처에 저장
  - 회전만 저장하면 셰이더가 부모 본을 차례로 계산해야 하고 엉덩이 높낮이도 사라진다. 그래서 모델 기준 회전에 위치를 함께 굽는다 → 모델에 축마다 다른 크기가 있어 3 × 4 행렬로 구움 (2026-12-29)
- [x] `MeshRenderer` + GPU 인스턴싱으로 그리고, 알바마다 클립 번호 · 시간 · 이전 클립(0.12초 섞기)만 넘김
- [x] 색 · 외곽선 · 그림자 · 깊이 패스가 모두 같은 본 계산을 쓰는지 확인
- [x] **멈춤 지점:** 이 모델로 100명을 재서 이득이 없으면 여기서 끝냄 → 이득 있음: PC 에디터 −0.7 ~ −0.9ms (−13 ~ −14%), Optimization 2.5
- [ ] 이득이 있으면 11개 상태 · 꼬리 레이어(`wag`) · 모델 14종으로 넓힘
- [ ] 확인: 손에 든 상자 위치, 지게차 지붕 자르기(`_ClipY`), 관찰 외곽선, 정보 시트 초상화, 끌기 · 대포 비행. 플레이어는 Animator 그대로
- [ ] GLES3 · Vulkan 기기에서 모습 확인 후 측정

### 7. 휴대폰 최종 비교와 정리

**기기:** 사용자가 말한 Fuji 휴대폰. 2026-12-28에 adb로 잡힌 기기는 1대이고 이름은 `NAV X1`(Android 10 · MT6763 · RAM 약 2.9GB · 720 × 1612). RAM 4GB 이하라 게임이 저사양 설정(렌더 배율 0.65)으로 돈다. **사용자 확인: 이 기기가 맞음 (2026-12-28).**

- [x] 빌드: 이미 있는 `PerfCompareBuilds`. 개발 빌드 = 구간별 원인, **릴리즈 빌드 = 최종 판정**. 앱 ID가 따로라 다른 앱 · 세이브를 덮지 않음
- [x] 설치 → `-staffbench`로 실행 → 결과 CSV 꺼내기까지 adb로 진행
- [ ] 조건: 배터리 50% 이상, 화면 밝기 고정, 시작 온도를 기록하고 방식마다 비슷할 때 시작
- [ ] 표 하나로: 기준 · 1안 · 2안 · 3안 · 이긴 것끼리 합친 것, 바쁨 · 한가함, 두 화면
- [ ] 고르는 기준: **휴대폰 릴리즈 빌드, 최대 줌아웃의 메인 스레드 평균**. 차이가 5% 안이면 p99, 그래도 비슷하면 코드가 적은 쪽
- [ ] 사용자가 고르면 진 안의 코드 · 토글을 지움. 전부 이득이 없으면 지금 방식 유지
- [ ] EditMode 전체 · 씬 연기 테스트 통과
- [ ] 문서: `Optimization.md` 1 · 2장(기기 정보 포함), `Wiki.md` 새 스크립트, `CheckList.md` 인수인계

## 놓치기 쉬운 상황

- 알바가 걷는 중에 재배치되어 Flow가 낡음 → 새 길로 이어 감 (4번)
- 여러 알바가 한 Flow를 따라가 한 점에 겹침 → 마지막은 각자 자리로 갈라짐 (3번 테스트)
- 격자 다시 굽기가 잦을 때 Flow를 만드느라 프레임이 튐 → p99로 확인 (4 · 5번)
- 화면 밖에 있다가 들어온 알바의 자세가 어긋남 → 시간은 화면 밖에서도 흐름 (6번)
- 정량을 넘긴 사용자 세이브의 알바 수 → 측정은 항상 정확히 100명 (1번)

## 정한 것 (2026-12-28 사용자)

- 매니저는 실제 직무가 아니라 최적화용 숨은 역할
- 최종 판정은 연결된 Fuji 휴대폰에서. 빌드 · 설치 · 실행까지 진행
- 목적 없는 이동 = 일을 찾지 못해 서 있거나 서성거림 + 대기 위치로 가는 이동

## 확인할 것

- Flow 두 방식은 A*보다 느림 (Optimization 2.4, PC). 코드를 지울지, 휴대폰 비교까지 남길지

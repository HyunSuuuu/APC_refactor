# 앙팡물류센터 — 구현 체크리스트

> 기준 문서: [GDD.md](GDD.md) v0.4 · [Wiki.md](Wiki.md) · [TechStack.md](TechStack.md). 코드 구조 작업(R0 ~ R15)은 [RefactorCheckList.md](RefactorCheckList.md).
> 이 문서는 **지금 상태와 남은 일만** 적는다. 지난 작업 이력(M0 ~ M59, 2026-11 ~ 12-23)은 git `551d60e3`의 이 파일과 커밋 기록에 있다.
> 체크 방법: 작업이 끝나면 `- [ ]` → `- [x]` + 들여쓴 메모 1 ~ 3줄. 사람 손 테스트를 안 했으면 결과 줄에 "아직".

## 인수인계 (2026-12-28)

- **지금 상태**: 리팩터 구조(VContainer 주입 · 어셈블리 층 · CSV 표 · 세이브 버전) 위에 원본 `APC_proto`의 기능이 전부 들어왔다(원본 `5560c7a3` = PR #85까지, RefactorCheckList R14 · R15). 저장소 `HyunSuuuu/APC_refactor` main.
- **R15로 바뀐 것**: `NewGame`이 장난감 성 맵이 됐다(GDD 13.1 · 13.2) — 성 3단계 · 하차 서 / 상차 동 · 구역 담당제(`StaffZones`) · 승강장 기차(역 앞 파레트 없음) · 대포 출퇴근(`StaffCommute`) · 부품 끼우기 · 큰 주문 · 대방출. 실시간 그림자(`SunShadows`, 기본 켬) · `APC/SoftTone` 재질은 Game에도 들어간다.
- **자동 확인** (R15 뒤): 컴파일 0 오류 · EditMode 41/41 · 씬 연기 테스트 5/5 · 최종 형태 2/2(Game 오브젝트 333개 · 다시 열어도 같음, NewGame 성 10 × 10: 하차 10 · 상차 9 · 적재함 36 · 역 6 · 알바 80명) · 전체 맵 자가 점검 통과. R15는 원본과 A/B를 아직 안 했다. **사람 손 테스트 아직.**
- **새 알바 모델 3종 (2026-12-27, `feat/add-new-model`)**: 마카롱(`macaron_T_pose`) · 꿀벌 · 고양이를 `StaffWorker.models`(11 → 14종, 코스튬)에 연결 — 재질 `M_Char_macaron` · `macaronS` · `honeybee` · `cat`(APC/Toon). 모아 보기 씬 `Scenes/Worker.unity`(`WorkerShowcase`): 서성거림 · 드래그 · 휠 · O 외곽선 · 상자 들기 버튼. MCP Play(Worker 씬): 에러 0, 새 3종 `SkinnedCombine` 됨. **Game 씬에서 고용해 보기 · 사람 손 테스트는 아직.** 꿀벌 날개는 앞면만 있어 뒤에서 안 보인다(모델 수정 필요).
- **가림 처리 (2026-12-28 사용자)**: 구멍(컷아웃) 대상을 플레이어를 가리는 모든 오브젝트로 넓히고 선반 · 나무 · 쌓인 상자 · 상하차 출구 · 간판 · 기차 · 방(사무실 · 휴게실) 안 오브젝트는 뺌 (GDD 3.3 확정). 핵심 `WallCutout.Occluders.cs`, 동물 트럭용으로 `APC/Toon`에도 구멍. MCP Play(NewGame): 성 · 대포 · 분류장 · 상차장 구멍, 선반 · 나무 · 출구 · 사무실 책상 · 간판 그대로, 대포 타면 꺼짐. EditMode 41/41 · 씬 연기 2/2(NewGame · Teams). **벨트 화면 · Game 씬 · 사람 손 테스트 · 기기 빌드 아직.**
- **SoftTone 그늘 Hue Shift (2026-12-28 사용자, `feat/softTone-shader-edit`)**: `APC/SoftTone`의 `ShadeColor` · `_HueShift` 0.04, 1 넘는 색 누르기 (GDD 14.1 확정). **바뀜**: 진한 색 소품의 그늘이 밝고 진해짐, 흰색 · 회색은 그대로. 컴파일 0 오류(D3D · Vulkan · GLES3) · EditMode 통과 41 · 건너뜀 7(실패 0) · MCP Play(NewGame) 낮 · 밤색 화면 비교, 에러 0. **기기 성능 · 사람 손 확인 아직.**
- **SoftTone 최적화 (2026-12-28 사용자, 같은 브랜치)**: 키워드 `_HUE_OFF` · `_EDGE_OFF` · `_RIM`으로 안 쓰는 계산을 빼고, 명암 · 바닥 그라데이션 · 빛 정규화를 정점으로 옮김. 배경 꽃 · 풀은 그림자 끔(`SiteBackground`). **바뀜**: 모서리 데이터 없는 메시(대포 · 도로)에 uv1을 잘못 읽어 생기던 밝은 줄이 사라짐. 픽셀 비용 0.377 → 0.307ms(모서리 끔 0.259), 소품 비교 화면 차이 최대 2/255. **기기 성능 아직.**
- **기준 씬 = `NewGame` (2026-12-28 사용자)**: 앞으로 작업은 `Scenes/NewGame.unity` 기준.
- **주요 건물 원형 메뉴 (2026-12-29, UI 문서 13, GDD 13.1 확정)**: `HudTop/BuildingMenu`(`BuildingMenu`). 건물을 누르면 정보(설명 팝업 34) · 업그레이드(확인창 → 그 건물 발판 값을 한 번에) · 닫기. **바뀜**: 설명 팝업 `ObjectInfo`를 `HudTop` 바로 아래로 옮겨 같이 쓰고, 랜드마크 8종의 설명 · 그림을 `ObjectCatalog_Castle`에 채움. 자동 Play(1080 × 1920 · 1920 × 1080): 성 땅 넓히기 · 휴식 공간 강화, 돈 없음, 다시 누르기 · X · 뒤로가기로 닫힘, 구매 페이지 설명 팝업 그대로. EditMode 테스트 · **사람 손 테스트 아직.**
- **잠긴 구역 개방 팝업 (2026-12-28, UI 문서 12, GDD 13.1 확정)**: `HudTop/LockedArea`(`LockedAreaPopup`) · `PurchasePad.PayAll` · `SpaceOpenings`. 발판이나 회색 건물을 누르면 말풍선 → [돈 넣기] → 다 넣으면 알림창 3. **바뀜**: 잠긴 구역 발판의 돈 그림이 자물쇠로, 발판에 서서 다 넣어도 알림창. 자동 Play(1080 × 1920 · 1920 × 1080): 성 땅 · 기차역 · 냉동 창고 개방, 일부만 넣기, 빈 곳 · 뒤로가기 · 다른 창에 닫힘. EditMode 테스트 · **사람 손 테스트 아직.** 발견(이 작업 전부터 있던 것): 기차역을 열면 `StaffZones.BacklogOf`가 NullReferenceException을 되풀이한다. 원인은 한 번도 안 켜진 분류 줄의 `SharedStorage.Stored`(`pile` null)로 추정, 안 고침.
- **알바 끌어다 놓기 표시 (2026-12-28, UI 문서 11, GDD 10 확정)**: `StaffDragger` · `NewGame/StaffDragUI`. **바뀜**: 놓을 수 있는 구역만 초록(옛 노랑), 손가락이 올라간 구역은 더 진하게, 자리가 꽉 찬 구역은 표시 없음(옛 빨강 "자리 없음"), 알바는 손가락보다 90px 위 · 110%. 자동 Play(1080 × 1920): 하차 · 상차 구역, 빈 바닥, 꽉 찬 직무, 창이 뜨면 취소, 오류 0. EditMode 테스트 · **사람 손 테스트 아직.** 남음: 수리소 · 랩핑 · 교육장은 알바를 놓는 기능이 없어 표시도 없다.
- **메뉴 (2026-12-28, UI 문서 20, GDD 11.1 확정)**: `HudTop/Menu`(`MenuView`) — 메뉴 버튼이 X로 바뀌고 둥근 버튼 6개가 펼쳐진다. **바뀜**: 메뉴 버튼이 설정 창을 바로 열지 않고 메뉴의 [설정]이 연다, [게임 종료]가 여기로. 메뉴로 자동 Play(1080 × 1920 · 1920 × 1080): 버튼 6개 · X · 뒤로가기 · 다른 창이 뜨면 접힘, 오류 0. EditMode 테스트 · **사람 손 테스트 아직.** 남음: 미션(28) · 도감(26) · 공지(29) · 버그 리포트(31)는 준비 중 안내만, 아이콘은 임시 그림.
- **설정 창 (2026-12-28, UI 문서 6, GDD 15.3)**: `NewGame`의 설정 창을 문서 6 모양 한 벌(`SettingsUI` — `SettingsPopup` + `SettingsRows`)로 바꿈. 값은 `GameOptions` · `FrameLimit`(기기에 저장). **바뀜**: 그림자 토글 · Google 연동 칸 · 120fps · [게임 종료]가 이 창에서 빠짐, 닫힌 채 뒤로가기 = 종료 확인창. 메뉴로 자동 Play(584 × 886 · 1080 × 1920 · 1920 × 1080): 7줄 · 다시 열기 · 절전 · 뒤로가기, 오류 0. EditMode 테스트 · **사람 손 테스트 아직.** 남음: 소리 · 알림 · 진동은 쓰는 기능이 없어 저장만, 언어는 한국어뿐, 타이틀에서 열기(문서 5).
- **공용 확인창 · 알림창 (2026-12-28, UI 문서 2 · 3, GDD 10.7 확정)**: `NewGame` 루트에 `DialogUI`(프리팹 `Resources/DialogUI`)를 두 창이 꺼진 채 놓고, 업그레이드(능력 · 선반) · 해고 · 배치 저장/버리기 · 게임 종료가 모두 이것을 쓴다. **바뀜**: 화면마다 있던 확인창 · 알림창 12개를 `NewGame`에서 지움, 게임 종료 버튼 글자 [취소] · [종료] → [아니오] · [네]. 메뉴로 자동 Play(584 × 886 세로): `NewGame` 전체와 `NewGame_Teams`(종료 · 옛 명단 해고) 오류 0. EditMode 테스트 · 가로 화면 · **사람 손 테스트 아직.** 남음: Game · 시험 씬에 안 쓰는 옛 창이 꺼진 채 남아 있음, 보상 여러 개를 나란히 놓는 그림 칸.
- **플레이어 업그레이드 페이지 · 창 (2026-12-28, UI 문서 40 · 41, GDD 13.1 확정)**: 사장실 컴퓨터 → `HudTop/PlayerUpgrade`(`PlayerUpgradePage`). **바뀜**: 컴퓨터가 옛 클립보드 창 대신 이 페이지를 열고, 설비 · 트럭 탭은 제목 줄 [설비 · 트럭]으로. MCP 없이 Unity 메뉴로 자동 Play(584 × 886 세로): 돈 부족 · [아니오] · 이동 속도 · 힘 1 → 5단계 · 최대 · 설비 창 · 닫기, 오류 0. EditMode 테스트 · 가로 화면 · **사람 손 테스트 아직.** 남음: 정확도(효과 미정, `준비 중`).
- **알바 페이지 (2026-12-28, UI 문서 37 · 38 · 39 · 42, GDD 13.1 확정)**: 인사 책상 → `HudTop/Staff`(`StaffPage`) 고용 · 관리 · 능력치 · 해고 확인. **바뀜**: 고용한 알바는 미분류로 맵에 서 있고 끌어다 놓은 곳의 직무가 된다. 옛 '알바 수' 화면은 관리 창 [인원수 조절]로. MCP Play(1080 × 1920, 가로는 37 · 42만): 고용 · 새로고침 · 돈 부족 · 미분류 출근 · 직무 받기(끌기 끝 처리만 코드로 부름) · 해고 · 인원수. EditMode 41/41(실행 안 하는 7개 제외). 미분류 알바 저장 후 불러오기 · **사람 손 테스트 아직.**
- **고른 오브젝트의 버튼 · 업그레이드 팝업 (2026-12-28, UI 문서 36 · 43, GDD 4.3 · 13.1 확정)**: 배치 페이지에 취소 · 업그레이드 · 판매를 더하고 `ObjectUpgradePopup`을 만듦. **바뀜**: 판매 = 첫 개 값의 50%(옛 '판매 · 환불 없음'). MCP Play(1080 × 1920, 1920 × 1080): 취소 · 판매 후 저장/버리기 · 1 → 4단계. EditMode 41/41. **사람 손 테스트 아직.** 남음: 단계별 그림(지금은 같은 그림 두 장).
- **오브젝트 배치 페이지 (2026-12-28, UI 문서 35, GDD 13.1 확정)**: 센터 모형 탁자 → `HudTop/ObjectPlace`. 기존 `ObjectPlacer`에 탭 · [배치 저장] · 빈 칸 표시를 붙였다. **바뀜**: 설비 · 트럭 탭은 컴퓨터로, 성 맵 카탈로그 `walk`를 고쳐 저장이 늘 막히던 것 해결. MCP Play(1080 × 1920, 1920 × 1080): 꺼내기 · 회전 · 보관 · 옮기기 · 저장 · 버리기, 3단계 땅에서도 저장. EditMode 41/41. **사람 손 테스트 아직.**
- **사장실 동안 파트 교대 · 정산 창 막기 (2026-12-28, GDD 13.1 확정)**: 창 없이 바로 정산하고 시간을 이어 간다. 닫으면 `SettlementButton`이 5초 뜨고 누르면 지난 정산을 다시 본다. MCP Play(1080 × 1920): 배너 · 정산 안 뜸, 시간 흐름, 버튼 5.0초 · 크기 0.7 ~ 1.3, 다시 보기 뒤 날짜 그대로, 사장실 밖 정산은 예전대로. 게임 오류 0, EditMode 41/41. **사람 손 테스트 아직.**
- **오브젝트 구매 페이지 · 설명 팝업 (2026-12-28, UI 문서 33 · 34, GDD 13.1 확정)**: `NewGame` 주문 전화기가 클립보드 대신 `HudTop/ObjectShop`(`ObjectBuyPage` · `ObjectInfoPopup`)을 연다. 트럭 구매는 하위 건물 탭으로 옮김. MCP Play(1080 × 1920): 탭 3개 · 선반 3개 합계 구매 · 트럭 최대까지 구매 · 돈 부족 · 안내 메시지, 1920 × 1080은 구매 페이지만 확인. 게임 오류 0, EditMode 41/41. **남음**: 산 물건 놓기(UI 문서 35), 상하차장 · 트럭 정식 아이콘. **사람 손 테스트 아직.**
- **공용 안내 메시지 (2026-12-28, UI 문서 4, GDD 10.7 확정)**: `NewGame`에 `NoticeUI`(`Resources/NoticeUI` 프리팹)를 꺼진 채 놓고 HUD Toast(`ToastQueue`) · 배치 화면 안내 · 사장실 준비 중 알림을 모두 이 패널로 바꿈. MCP Play(1080 × 1920): 도망 알림 + 가장자리 화살표 · 유료 상점 · 배치 불가 두 줄 · 2초 뒤 꺼짐 확인, 오류 0, EditMode 41/41. **사람 손 테스트 아직.**
- **튜토리얼 말풍선 · 강조 링 · 화살표 (2026-12-28, `Faet/UI`)**: 프리팹 `Prefabs/UI/TutorialUI` + `TutorialPointer`를 만들어 `NewGame`에 꺼진 채 놓음. **게임에는 아직 연결 안 함** (옛 배너 · `TapHint` 그대로). MCP Play(NewGame, 1080 × 2340)에서 켜 봄: 에러 0. 말풍선이 HUD 레벨 · 돈 칸을 일부 가림. **사람 손 테스트 아직.**
- **NewGame HUD 새 배치 (2026-12-28, `Faet/UI`)**: `HudTop` 캔버스에 재화 2칸(유료 = 0 고정) · 날짜(12월 25일부터) · 메뉴 · 미니맵 접기 · 조이스틱 아래 640 (GDD 11.1 확정). MCP Play(NewGame, 1080 × 1920 · 1080 × 2340): 자리 · 크기 일치, 조이스틱 영역 안팎 · 미니맵 접기 · 메뉴 누름 확인, EditMode 41/41. **남음**: 메뉴 창(UI 문서 20), 가이드 화살표가 날짜 칸을 가림. **가로 화면 · 사람 손 테스트 아직.**
- **미니맵 씬 배치 · 확대 (2026-12-28)**: 지도 버튼 · 기본 · 확대 지도를 `HudTop/MiniMap`에 놓고 `MiniMapView`가 `SetActive`로 바꾼다(코드로 만들던 것 없앰). MCP Play(NewGame 1단계 · 최종 형태): 여섯 전환 · 창이 뜨면 숨김 확인, 오류 0, EditMode 41/41. **앞으로 모든 UI는 씬 하이어라키에 만들어 두고 `SetActive`로 관리 (사용자).** 사람 손 테스트 아직.
- **미니맵 굽기 (2026-12-28)**: 바탕은 바뀔 때만 `RenderTexture` 한 장에 굽고(`MiniMap`), 움직이는 표시만 옮긴다(`MiniMapMarks`). 확대 버튼 180 × 65 한 줄. MCP Play: 가만히 있으면 안 굽고 · 배치 이동 · 카메라 회전 · 텍스처 소실에 한 번씩 다시 구움, EditMode 41/41. 거의 찬 곳 빨간 점 · 기기 성능 · 사람 손 테스트 아직.
- **사장실만 남김 · 사장실 화면 (2026-12-28)**: `NewGame`의 사무실 · 인사 담당실을 없애고(`CastleStages` · `SiteLayout_Castle`), 사장실에 들어가면 전체 화면 UI(`BossRoomView`)가 뜬다(GDD 13.1 확정). MCP Play(1080 × 1920 · 1080 × 2340, 1 · 2 · 3단계): 들어가기 · 창 4개 · 준비 중 알림 · 나오기 · 시간 흐름 확인, 오류 0, EditMode 41/41, 전체 맵 자가 점검 통과. 문으로 걸어 들어가기는 순간이동으로만 확인. **사람 손 테스트 아직.** **남음**: 새 소식 조건, 지도 · 유료 상점 화면, 가로 화면. 물건 모델 6개는 Blender 스크립트로 만들어 넣음(각 900버텍스 이하, `APC/SoftTone`) — 방 안에 놓고 낮은 시점으로 보여 준다(시안 C). Play 1080 × 1920 · 1080 × 2340에서 배치 · 버튼 자리 · 시점 회전 뒤 명암 확인, EditMode 41/41.
- **기차역 건물 프리팹 (2026-12-28, `Faet/UI`)**: 사용자 그림 2(노란 판자집 · 줄무늬 차양 · 앞 선로)로 `Prefabs/Full/Station_Building`(6 × 4m `임시`)을 바꿈, 재질 `APC/Toon` — `APC/Art/Build Station`. `Landmark_Train`이 이 프리팹을 1.5배로 써서 겉모습도 바뀜. 편집기 렌더(네 방향 · 잠긴 회색)만 확인, 게임 화면 · 사람 확인 아직.
- **저금통 깨기 연출 R&D 삭제 (2026-12-28 사용자)**: 게임에 연결 안 된 `BrokeCash` 코드 · 설정 · 빌더 메뉴 · 그림 · 곱하기 셰이더(`APC/SpriteMultiply`)를 지움. 저금통 · 현금 줍기는 그대로. 컴파일 · NewGame Play 오류 0.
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
| 4.2 | 사장실 오브젝트 6개 · 탭 | `ObjectShopPanel` · `UpgradePanel` · `PlayerUpgradePage`(NewGame) |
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
| EditMode (`APC.Tests`) | 41/41 통과 | 2026-12-24 |
| 씬 연기 테스트 (`SceneSmokeTests`, 씬 5개 × 10초) | 5/5 에러 0 | 2026-12-24 |
| 최종 형태 (`FinalFormTests`) | 2/2 · Game 333개 · NewGame 성 10 × 10 알바 80명 (R15 원본 A/B 아직) | 2026-12-24 |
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

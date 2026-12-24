# 캡슐토이 시험 체크리스트

> 인수인계 (2026-12-18): NewGame 씬에서 핵심 루프가 처음부터 끝까지 돈다 (에디터 Play, 에러 0). 사람 손 테스트는 아직.
> 다음 작업: 사람 손으로 플레이해 보고 높이 · 속도 수치 조정 → 컨펌 후 본 프로토타입에 넣기.

## 진행 현황
| 구역 | 완료 / 전체 |
|---|---|
| 맵 · 층 | 3 / 4 |
| 볼풀 | 3 / 3 |
| 최종 형태 · 루프 | 3 / 3 |
| 셰이더 | 4 / 4 |
| **합계** | **13 / 14** |

## 맵 · 층
- [x] 부지 3×5 (2층 6칸 · 1층 9칸)
  - `SiteLayout_Capsule` R0 · R4 행 추가, stage 1 시작 칸
- [x] 2층 높이 8m · 랜드마크 8m
  - `Site/Upper` y 8, Slab 콜라이더 · 메움(Slab_FillW/E)
- [ ] 사장실 floor_inside, 바깥 floor_store (2층 윗면 남음 — 지금 단색 `M_UpperFloor`)
  - `Module_BossRoom` RoomFloor 켬
- [x] 엘리베이터 (플레이어 · 알바)
  - `CapsuleMap`, `StaffNav` 층별 격자 + 탈 때 Ride. 플레이어 위 · 아래 둘 다 확인

## 볼풀
- [x] 파인 구덩이 + 유리 테두리 · 비스듬한 유리 뚜껑
- [x] 알바 캡슐 2개씩
  - `StaffWorker.ApplyRide` 하차만 `StaffCapsuleCarry`
- [x] 계산된 자리에 쌓기
  - `SharedStorage.ballPit` → `BallPitSlot`

## 최종 형태 · 루프
- [x] 튜토리얼 건너뛰고 최종 형태로 시작
  - `CapsuleFinalForm` (ReachLevel 최대 · 트럭 최대 · ReleaseTutorial)
- [x] 2층 하차 트럭 · 알바, 1층 상차 트럭 · 선반 · 알바
- [x] 핵심 루프 동작
  - 테스트: 56초에 하차 → 볼풀 → 미끄럼틀 → 까기 → 분류 → 선반 → 상차까지 짐이 흐름, 에러 0

## 셰이더
- [x] 상 · 하차 트럭 색
  - `M_Truck_Capybara` · `M_Truck_Shark` (Baked Lit + ColorMap_Texture)
- [x] 랜드마크 색
  - 인형뽑기 · M_Ball* · M_BallPool · M_SlideRail → Baked Lit
- [x] 투명 캡슐 셰이더 (Shader Graph)
  - `APC/CapsuleClear` · `M_CapsuleClear`: 뿌연 우윳빛 막 + 안쪽 벽 + 번진 반사 2개 + 이음매 줄 (사용자 가차 캡슐 사진). **바뀜**: 맑은 유리 느낌 → 뿌연 플라스틱. 속 안개는 시험 뒤 뺌. 불투명도 = 재질 `Opacity` 하나, 0.68 · 반사 번짐 0.063 (GDD 6 확정), 시험 씬 `Lab/Capsule/CapsuleShader_Test`. 게임 캡슐 위쪽에 입힘(`Prefabs/CapsuleCargo`)
- [x] 매트 플라스틱 셰이더 (Shader Graph)
  - `APC/CapsuleMatte` · `M_CapsuleMatte`: 빛 안 읽음, 반사점 없음, 부드러운 명암 + 채도 1.6배, 안쪽 벽도 그림
  - 시안 3종 `M_CapsuleMatte_SoftTouch` · `_Silicone` · `_Clay`: 초광폭 하이라이트 · 산란 흉내 · 벨벳 · 아래쪽 AO · 색 전이, 비교 씬 `Lab/Capsule/CapsuleMatte_Test`. **바뀜**: 사용자 요청으로 셋을 `M_CapsuleMatte` 하나에 합침(시안 재질은 삭제, 그늘 번짐 1). 품목 상자 시험 재질 `M_BoxMatte`를 같은 씬에 원래 상자와 나란히 놓음, 캡슐 · 상자 모두 파스텔(붉은 기 도는 흰색 0.2 섞기 · 채도 1.2, 사용자)
  - **게임 적용** (2026-12-18, 사용자): 캡슐 = 위 투명 · 아래 매트(품목 색), 품목 상자 4색 = `M_BoxMatte` · `_Yellow`. 선반 구멍(`_WALL_CUTOUT`)도 그래프에 넣어 원래 셰이더와 나란히 비교 확인
  - 테스트: 에디터 촬영으로 두 셰이더 확인(시간대 색은 첫 판에서), 셰이더 오류 0. Play · 실기기는 아직

## 마일스톤 테스트
- 에디터 Play 자동 확인: 통과 (2026-12-18). 사람 손 테스트: 아직.

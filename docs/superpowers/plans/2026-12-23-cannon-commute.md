# 대포 출퇴근 1단계 구현 계획

**목표:** 고용 알바가 맵 가운데 대포로 출퇴근하고, 출근마다 일당을 받는다.
**설계:** `docs/superpowers/specs/2026-12-23-cannon-commute-design.md`
**구조:** `StaffWorker`의 퇴근(`OffDuty`)을 그대로 쓰고, 날기는 `StaffFlight`, 순서 · 일당 · 교대는 `CannonShow`가 맡는다. 모습만 있던 `CannonCrew`는 지운다. 이 세션에서 직접 구현한다. 커밋은 사용자가 말할 때.

## 작업
- [x] **1. 알바** `StaffWorker`: `Flying` · `ShiftOwed`(첫 출근은 거짓 — 고용금에 포함) · `ReturnAt`, `BeginShift(trips)` · `Land(at)` · `Vanish()`. 다 내려놓을 때 체력 −1, 0이면 `SetOffDuty(true)`. `Leave()`는 대포로 걷는다(60초).
- [x] **2. 고용** `StaffService`: 대포가 있으면 `Spawn`은 숨겨 두고, `ApplyPart`는 직무만 바꾸고 출근은 시키지 않으며, `GetDayWage`는 0.
- [x] **3. 대포** `CannonShow`: 새 게임 시작 때 `Begin`, `CastleStages.Arrange`마다 `Follow`. `ReturnAt`이 이른 알바부터 일당을 내고 쏜다. 퇴근과 번갈아.
- [x] **4. 타기** `CannonRide`: 상자를 들면 단추 없음 · `Board` 무시.
- [x] **5. 씬 값** `NewGame`의 `CannonShow`: `cannonOffset` (−4.2, 0, 4.2), `workCount` 8 ~ 12.
- [x] **6. 확인**: 메뉴 `APC/Test/전체 맵 자가 점검`에 대포 자리 · 퇴근 방향을 더함. 정원 · 일당 · 돈 0 · 상자 보존은 Play에서 잰다. 문서.

## 특히 볼 것
1. 돈 0 → 출근 안 함, 돈이 생기면 옴 (일당은 한 번만).
2. 나는 중에 해고 · 땅 확장 · 파트 바뀜 → 알바가 공중에 남지 않음.
3. 상자를 든 채 퇴근 → 배달 뒤 퇴근.
4. 성 1단계처럼 아직 없는 구역으로는 플레이어를 쏘지 않음.
5. 70명일 때 대포 앞이 막히지 않음.

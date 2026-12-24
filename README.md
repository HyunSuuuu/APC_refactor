# 택배왔숑
택배 물류 센터 게임입니다


## **브랜치**
```
main : 배포용
develop : 내부 빌드 테스트(항상 run 가능한 상태 유지)


프로그래밍 인원들은 이슈에 따라 브랜치 네이밍해서 생성
```

## **이슈 / PR 제목**

```
[Type] Content
```

| **Type** | **설명** |
| --- | --- |
| `Feat` | 새로운 기능 |
| `Fix` | 버그 수정 |
| `Docs` | 문서 작업 |
| `Style` | 코드 스타일 변경 |
| `Refactor` | 리팩토링 |
| `Test` | 테스트 관련 |
| `Chore` | 기타 작업 |
| `Art` | 원화 및 모델링 추가 |
| `Sound` | SFX, BGM 추가 |

**예시**

```
[Feat] 플레이어 이동 속도 조절 기능 추가
[Fix] 메테리얼 적용 오류 수정
[Docs] README 컨벤션 항목 추가
[Art] 컨베이어 벨트 모델링 추가
[Sound] 레벨업 SFX 추가
```

# 브랜치 네이밍 컨벤션
```
<type>/<content>
```
```
예시:

`feature/move`

`fix/move`
```

# **커밋 컨벤션**

Conventional Commits 규칙을 따릅니다.

```
<type>: <subject>
```

- **type**: 영어로 작성
- **subject**: 한글로 작성 (50자 이내)

| **Type** | **설명** |
| --- | --- |
| `feat` | 새로운 기능 추가 |
| `fix` | 버그 수정 |
| `docs` | 문서 변경 |
| `style` | 코드 포맷, 공백 정리 (기능 변화 없음) |
| `refactor` | 리팩토링 (기능 추가 및 버그 수정 없음) |
| `test` | 테스트 추가 또는 수정 |
| `chore` | 빌드 설정, 패키지 관리 등 기타 변경 |
| `perf` | 성능 개선 |
| `art` | 원화 및 모델링 추가 |
| `sound`  | sfx 및 bgm 추가 |

**예시**

```
feat: 이동 속도 조절 기능 추가
fix: 체력바 표시 오류 수정
docs: README 컨벤션 항목 추가
art : 메인 화면 이미지 추가
sound : 이벤트 sfx 추가
```


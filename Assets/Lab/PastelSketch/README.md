# 파스텔 손그림 셰이더 (PastelSketch) — 2026-12-29 시안

밝은 장난감 색감은 그대로 두고, 모든 물체를 같은 파스텔 · 색연필 느낌으로 묶는 새 셰이더 묶음이다.
지난번 손그림 파스텔 셰이더(`APC/Matte` 그래프 · `CreaseLine` · `SketchOutline`)와 `APC/SoftTone`의 Hue Shift를 참고해 새로 만들었다.

**먼저 볼 것**: `Assets/Scenes/ShaderCompare.unity`를 열고 Play. `NewGame`을 그대로 복사해 파스텔만 입힌 비교 씬이다(7절). 왼쪽 원본 | 오른쪽 파스텔 사진은 `Preview/ShaderCompare_○○.jpg`.

> 기존 셰이더 · 재질 · 프리팹 · `NewGame`은 고치지 않았다. 게임 코드는 `WallCutout.cs`의 벽 구멍 판정에 `APC/Pastel/` 이름을 더한 것 하나뿐이다.

## 1. 폴더

| 자리 | 내용 |
|---|---|
| `PastelTheme.cs` | 비교 씬 `ShaderCompare`에서 실행 중에 생기는 물체까지 파스텔로 바꾸는 스크립트 (7절) |
| `PastelSketch_Town.unity` | 물체 모아 보기 씬: 성 · 랜드마크 · 트럭 · 기차 · 선반 · 상자 · 나무 · 꽃 · 알바를 한 화면에. 게임 프리팹의 모양만 가져온 것이라 게임 스크립트는 없다 |
| `Shaders/Pastel○○.shadergraph` | 물체 종류마다 하나씩 9개 (아래 2절) |
| `Shaders/PastelNodes.hlsl` | 그래프 안 Custom Function 노드의 내용. 노드 하나 = 함수 하나 |
| `Shaders/PastelCastShadow.hlsl` | 바닥 그래프만 쓰는 그림자 읽기 노드 |
| `Materials/<종류>/MP_원래이름.mat` | 기존 재질마다 만든 파스텔 재질 81개 (팔레트 텍스처 · 색은 원본에서 복사) |
| `Textures/T_PastelSketch.png` | 무늬 한 장. R 종이 결 · G 색연필 빗금 · B 구름 · A 별 |
| `Preview/ShaderCompare_○○.jpg` | `NewGame` · `ShaderCompare` 같은 자리 비교 (구간 14 완성) |
| `Preview/○○_1_before.jpg` · `_2_after.jpg` | Town 씬에서 찍은 기존 재질 / 파스텔 비교. 바닥 그늘 · 나무 색을 고치기 전 사진이라 지금과 조금 다르다 |

## 2. 셰이더 9종 (메뉴 이름 `APC/Pastel/…`)

공통 노드에 물체 특징 노드를 하나씩 더 붙였다. 그래프를 열면 번호 순서 그룹으로 나뉘어 있다.

| 셰이더 | 쓰는 물체 | 더한 노드 | 움직임 |
|---|---|---|---|
| `PastelProp` | 소품 · 책상 (기본) | 없음 (공통만) | 없음 |
| `PastelCastle` | 성 · 별관 | `PastelSparkle` 위로 갈수록 분홍 하늘빛, 별 | 별이 가끔 반짝 · 무늬가 1초 5번 살짝 떨림 |
| `PastelFoliage` | 나무 · 튤립 | `PastelSway` 정점 바람 · `PastelLeaf` 끝이 햇빛색 · 크레용 결 | 잔바람 + 가끔 센 바람이 물결처럼 |
| `PastelFloor` | 잔디 · 길 · 광장 | `PastelCastShadow` 그림자 받기 · `PastelCloudUV` · `PastelCloudShadow` | 구름 그늘이 천천히 흐름 |
| `PastelPuzzle` | 전체 맵 퍼즐 바닥 | `PastelPuzzle` 조각 색 섞기 · 홈(기존 `APC/ToyTone`과 같은 규칙) + 바닥 노드 전부 | 구름 그늘이 천천히 흐름 |
| `PastelWood` | 선반 · 기차 화물칸 · 침목 | `PastelWood` 색연필 나뭇결, 흰 칸은 나무색 | 없음 |
| `PastelCardboard` | 종이 상자 · 테이프 | `PastelCardboard` 옆면 골 · 크라프트 얼룩 | 없음 |
| `PastelPlastic` | 트럭 · 지게차 · 자판기 · 저금통 | `PastelGloss` 손으로 찍은 하이라이트 | 빛줄기가 약 7초마다 훑고 지나감 |
| `PastelCharacter` | 알바 | `PastelBlush` 가장자리 볼터치 | 없음 (캐릭터 애니메이션과 겹치지 않게) |

공통 노드 순서: `PastelSketchUV`(무늬 자리) → `PastelBase`(팔레트) → 물체 노드 → `PastelShade`(그림자) → `PastelLine`(모서리 색연필 선) → `PastelFinish` → `ApplyDayTint`(기존 밤낮 색). 소품 · 성 · 나무 · 상자 · 플라스틱 5종은 마지막에 `CapsuleCutout`(기존 벽 구멍 노드)이 붙는다.

## 3. 색은 곱하지 않고 Hue Shift

- **팔레트**: `Palette Color`를 곱하지 않는다. 물체 색의 색상만 그쪽으로 `Palette Shift`만큼 돌린다. 모든 재질이 같은 색으로 조금씩 돌아 통일감이 생긴다.
- **그림자**: 명암 · AO · 바닥 그늘 · 드리운 그림자 · 구름을 값 하나로 모은 뒤, 색상을 `Shadow Color`(라벤더) 쪽으로 돌린다. 밝기는 숫자 하나(`Shadow Value`)로만 낮춰 검거나 탁해지지 않는다. 밝은 면은 반대로 따뜻한 노랑(`Lit Color`) 쪽으로 조금 돈다.
- **바닥 · 풀**의 그늘은 라벤더 대신 하늘색(`0.36, 0.60, 0.95`) 쪽으로 돈다 — 초록이 라벤더로 돌면 중간에 갈색으로 탁해져서다.
- **흰색 · 회색**은 돌릴 색상이 없어, 그늘에서만 옅은 라벤더를 입힌다.
- 그늘 경계와 그늘 속에 색연필 빗금(`Hatch Strength`)이 들어간다.

## 4. 자주 만질 값 (재질 인스펙터)

| 값 | 뜻 |
|---|---|
| `Pastel Lift` · `Chroma` | 파스텔 정도. Lift를 올리면 밝고 옅게, Chroma를 올리면 진하게 |
| `Palette Color` · `Palette Shift` | 전체를 묶는 색 · 정도 |
| `Shadow Color` · `Shadow Hue Shift` · `Shadow Value` | 그늘 색상 · 도는 정도 · 밝기 |
| `Hatch` · `Paper` · `Line Width` | 빗금 · 종이 결 · 모서리 선 (0 = 끔) |
| `Sway` · `Cloud` · `Sweep` · `Sparkle` · `Sketch Boil` | 움직임 (세기 0 = 멈춤) |

값은 모두 `임시`다.

## 5. 최적화

- 물체마다 그래프를 나눠 필요한 계산만 들어간다. 손그림 무늬는 절차 노이즈 대신 텍스처 한 장(512, Android ASTC 5×5).
- HSV 변환 · 거듭제곱 없이 벡터 계산으로 색상을 돌린다. 그림자는 바닥만 받는다. 투명 · 픽셀 버리기 없음.
- 픽셀 비용 (에디터 RTX 3060, 2048² 한 겹, ms. 바닥은 그림자 읽기를 뺀 값):

| 기존 SoftTone | 기존 SoftTone + 장난감 표면 | Floor | Foliage | Prop | Character | Puzzle | Plastic | Cardboard | Castle | Wood |
|---|---|---|---|---|---|---|---|---|---|---|
| 0.222 | 0.472 | 0.266 | 0.318 | 0.333 | 0.340 | 0.360 | 0.383 | 0.397 | 0.416 | 0.478 |

**기본 SoftTone보다는 1.2 ~ 2.2배 무겁고**, 장난감 표면을 켠 SoftTone과는 같거나 가볍다. **휴대폰에서는 아직 안 쟀다.**
셰이더 그래프라 변형 수도 하나에 611개(벽 구멍이 있는 5종 1,215 · 바닥 2종 1,767)로 SoftTone(57)보다 많다 — 게임에 넣기로 하면 빌드 크기를 확인하고, 필요하면 같은 노드 함수를 써서 손으로 쓴 셰이더로 옮긴다.

## 6. 확인한 것 · 안 한 것

- 확인: 9종 컴파일 오류 0 (D3D · Android Vulkan · GLES3), 씬 Play 오류 0, 움직임 확인.
- 확인: `ShaderCompare`를 시작 화면 · 구간 14(완성)로 Play — 에러 0(DOTween 용량 안내는 `NewGame`에도 뜬다), 트럭 · 알바 · 상자 · 색칠한 재질 · 벽 구멍 사본까지 모두 `APC/Pastel`. EditMode 테스트 87개 중 80 통과 · 실패 0(7개는 수동 실행 전용).
- 안 함: 휴대폰 성능 · 빌드 · 사람 손 확인. 나머지 구간(2 ~ 13) · 황금 트럭 · 파산(불 꺼짐) 화면.
- 투명한 것(저금통 유리 · 하차 유리통 · 캡슐 뚜껑) · 방 간판 · 연기 · 글자는 기존 재질 그대로다.

## 7. 비교 씬 `ShaderCompare`

- **어떻게 입혔나**: 씬에 놓인 물체는 `MP_○○` 재질로 바꿔 저장했다. 실행 중에 생기는 것은 맨 위 오브젝트 `PastelTheme`가 맡는다 — Play 동안만 게임 재질 72개를 메모리에서 짝이 되는 `MP_○○`과 같게 만들고, Play가 끝나면 되돌린다. 재질 파일은 바뀌지 않는다(Play 중에 저장해도).
- **색을 만지려면**: `Materials/`의 `MP_○○`을 고친다. 씬에 놓인 물체는 바로 바뀌고, 실행 중에 생기는 것은 다음 Play부터 바뀐다.
- **나무 · 꽃**은 소품과 재질을 같이 써서, `PastelTheme`의 Plants 목록에 있는 프리팹만 바람에 흔들리는 재질로 갈아 끼운다. 새 나무를 넣으면 여기에 더한다.
- **그림자**: 바닥 셰이더가 직접 받으므로 기존 판(`APC/FloorShadow`)은 이 씬에서 그리지 않는다.
- **원본과 다른 점**: 알바가 본 베이킹이 아니라 Animator로 움직인다 — 파스텔 캐릭터 셰이더에 `_BONE_SKIN` 정점 계산이 없어 `PastelTheme`가 이 씬에서만 끈다(보이는 동작은 같고 CPU만 더 쓴다). 게임에 넣으려면 셰이더에 넣어야 한다. 관찰 외곽선(`ObserveOutline`)은 파스텔 캐릭터에 안 보인다(외곽선 패스가 없다). 파산으로 불이 꺼져도 공장 안 그림자가 남는다.
- **그리는 시간** (본 베이킹이 들어오기 전 측정, 에디터 RTX 3060, 구간 14, 1080 × 1920 한 장, ms. CPU 포함 · 2 ~ 3회): 가까이 `NewGame` 6.3 ~ 8.3 · `ShaderCompare` 7.4 ~ 7.7, 멀리 4.7 ~ 5.1 · 5.1 ~ 5.7. 가까이는 측정 흔들림 안, 멀리는 조금 느리다. 배치 81 ~ 96 · 83 ~ 86.
- `NewGame`이 바뀌면 이 씬에는 저절로 반영되지 않는다 — 다시 복사해야 한다.

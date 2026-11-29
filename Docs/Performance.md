# 성능 최적화

모바일(URP, `Mobile_RPAsset`) 기준으로 적용한 것과 그 이유.

## 이미 있던 것
| 항목 | 값 | 자리 |
|---|---|---|
| 목표 프레임 | 60 (모바일) | `Core/MobilePerformance.cs` |
| 카메라 거리 | far = 안개 끝 + 50 m, near ≥ 0.5 | `Core/MobilePerformance.cs` |
| 성능 설정 | 저사양: 해상도 80%·안티에일리어싱/그림자 끔·30프레임 / 보통: 에셋 값 그대로 / 고사양: 해상도 100%·MSAA 4x·그림자 1.6배 | `Core/GraphicsQuality.cs` (URP 에셋 복제본만 고침) |
| 시야 거리 설정 | 가까이 0.7 · 보통 1 · 멀리 1.5 · 아주 멀리 2 배 (안개 거리와 far에 함께 곱함) | `Core/GameOptions.cs` |

설정은 일시정지 메뉴와 둥지 화면 오른쪽 위 톱니 버튼에서 연다 (설정 → 조작 / 그래픽, `UI/SettingsMenu.cs`).
| 렌더 배율 | 0.8 | `Mobile_RPAsset` |
| MSAA | 2x | `Mobile_RPAsset` |
| 그림자 | 거리 50 m, 캐스케이드 1, 1024, 소프트 끔 | `Mobile_RPAsset` |
| SRP Batcher | 켬 | `Mobile_RPAsset` |

## 새로 넣은 것

### 1. 색칠을 공유 머티리얼로 (`Core/TintCache.cs`)
- 먹이·적·종족 주민·전쟁 깃발은 같은 머티리얼에 색만 바꿔 칠한다.
- 예전에는 `MaterialPropertyBlock`으로 칠했는데, 이렇게 하면 렌더러가 **SRP Batcher를 못 타고** 하나씩 느린 경로로 그려진다.
- 이제 (원본 머티리얼, 색)마다 머티리얼을 한 번 만들어 같이 쓴다. 같은 색 렌더러는 같은 머티리얼을 쓴다.
- 색은 채널마다 64단계로 맞춘다. 활 시위 끝처럼 매 프레임 바뀌는 색도 머티리얼 수가 일정 수를 넘지 않는다.
- 쓰는 곳: `Prey`, `PreySpawner`(희귀 반짝이), `HostileSpawner.SetColor`, `TribeWorld.Tint`, `WarMap.Paint`.
- 드래곤 한 마리만 쓰는 것(`DragonLook`, `DragonWounds`, `CarryVisual`, 스킬 효과)은 개수가 적어 그대로 둔다.
- 먹이의 희귀 반짝이와 종족 띠는 그림자를 끈다(몸통 그림자에 묻힌다).

### 2. 지형 정적 배칭 (`Core/WorldBatcher.cs`)
- 씬 빌더가 만든 지형(`World` 아래)은 정적 표시가 없어 상자 하나하나가 따로 그려졌다.
  - 렌더러 수: 비행 360, 둥지 127, 전쟁 237.
- 씬을 불러오고 두 프레임 뒤 `StaticBatchingUtility.Combine`으로 같은 머티리얼끼리 묶는다.
  - 절벽 벽 손질, 연못 둘레 장애물 치우기가 끝난 뒤에 묶으려고 기다린다.
- 스크립트·Rigidbody·Animator·파티클이 붙은 오브젝트와 그 아래 전부는 **묶지 않는다** (농장 우리의 동물, 둥지 드래곤 등). 묶으면 그 자리에 굳는다.
- 묶은 뒤에도 켜고 끄기와 머티리얼 바꾸기는 된다. **움직이기만 안 된다.** `World` 아래에 움직일 것을 새로 두려면 스크립트를 붙이거나 `World` 밖에 둔다.

### 3. HDR 끔 (`Mobile_RPAsset`)
- 씬에 후처리 Volume이 없고 카메라 후처리도 꺼져 있어 HDR이 쓰이지 않았다.
- 끄면 모바일에서 색 버퍼 대역폭과 메모리가 줄어든다. 블룸을 넣게 되면 다시 켠다.

### 4. HUD 숫자 갱신 간격 (`UI/FlightHUD.cs`)
- 고도·속도·체공·먹이 글자를 매 프레임 새 문자열로 만들고 있었다. 글자 메시와 HUD 캔버스를 매번 다시 짓고, 문자열 할당이 쌓여 GC로 끊김이 생긴다.
- 0.1초(`StatsInterval`)마다 한 번만 다시 쓴다. 게이지(스태미나·체력)는 그대로 매 프레임 움직인다.

### 5. 스킬 구체 판정 (`Skills/DragonSkills.cs`)
- `Physics.RaycastAll`은 부를 때마다 배열을 새로 만든다 → `RaycastNonAlloc`과 다시 쓰는 버퍼(16칸).

### 6. 꼬리·날개 휘기 (`Flight/DragonSoftBody.cs`, `Flight/SpringChain.cs`)
- 꼬리(뼈 5개)와 양 날개(뼈 4개씩)의 몸 메시를 실행 중에 SkinnedMeshRenderer 복제본으로 바꾼다. 원래 메시는 `forceRenderingOff`로 그리지 않아 두 번 그리지 않는다.
- 상자처럼 꼭짓점이 적은 메시는 길이 방향으로 잘게 나눈다 (마디 절반 길이까지). 늘어나는 꼭짓점은 부위당 수백 개 수준.
- 메시가 바뀌었는지는 0.25초에 한 번만 확인한다 (단계가 바뀔 때만 다시 만든다).
- 사슬 계산은 1/60초 단위로 나눠 돌린다 (한 프레임 최대 8번).

## 확인
- 테스트: `Tests/EditMode/PerformanceTests.cs`.
  - 색 키 맞추기
  - 색 수 상한
  - 같은 색 머티리얼 공유
  - 스크립트 달린 오브젝트를 배칭에서 빼는지
- Unity에서 확인할 것:
  - Frame Debugger에서 `SRP Batch` 묶음 수와 드로우콜 수
  - Profiler에서 `Canvas.SendWillRenderCanvases`와 GC Alloc

## 다음에 해 볼 만한 것
- 먼 동물 AI를 몇 프레임에 한 번만 돌리기 (지금은 수가 적어 효과가 작다).
- 오클루전 컬링 굽기 (절벽·산 뒤 가림). 지형이 런타임에 바뀌는 부분이 있어 확인이 필요하다.
- 나무·바위 LOD.

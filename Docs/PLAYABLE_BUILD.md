# 포녀 실종사건 · 플레이 가능한 개발 버전 01

Unity 6 / URP, Windows, 한국어. 2026-10-24.

Windows 빌드 확인: 성공, 빌드 오류 0개. 진행 검증 43항목과 정적 동선 검증 17항목 통과. 이는 아래에 명시한 개발 버전 범위의 검증이며 완성판 품질 보증은 아니다.

작업 환경 선호: Unity 편집기 제어는 Unity MCP를 사용한다. 사용자 화면 클릭·키보드 입력으로 Unity를 직접 조작하지 않는다. Blender 제작은 Blender MCP를 사용한다.

## 실행

- Unity에서 `Assets/Scenes/Game/Adventure.unity`를 열고 Play를 누른다.
- 독립 실행 빌드가 생성된 경우 `Builds/Windows/HORORA.exe`를 실행한다. 배포 시 같은 폴더의 데이터와 DLL도 함께 필요하다.
- 타이틀의 **새 게임**으로 시작한다. **이어하기**는 최근 자동 저장을 불러온다.

| 입력 | 동작 |
|---|---|
| WASD / 마우스 | 이동 / 숄더 카메라 |
| Shift / Space | 달리기 / 회피 |
| E | 가까운 문·도구·메모·장치 사용 |
| 좌클릭 / 우클릭 | 공격 / 방어 |
| Q | 게이지 100일 때 깨살권법 |
| F / R | 손전등 / 잔량 15% 이하에서 전지 2개 교체 |
| Tab / Esc | 기록 / 메뉴 |

## 이번 구현 범위

네 층을 순서대로 진행해 포녀를 구출하고 보스 세 단계를 거쳐 엔딩에 도달하는 짧은 프로토타입이다. 일반·정예 적 5개체와 보스, 전력 분배·숫자 암호·녹음 순서·두드리기 확인, 아이템 조사, 배터리, 체크포인트, 사망 재시작, 한국어 UI가 연결되어 있다.

건전지는 장착 2개와 예비 18개로 시작한다. 조사 UI와 메뉴는 게임을 멈춘다. 전력 0에서도 약한 비상광과 근접 공격으로 진행할 수 있다. 배터리 아이템은 중복 지급되지 않는다. 퍼즐·전투 완료 및 층 이동 시 자동 저장한다.

### 진행 메모 / 스포일러

1. 입구 널빤지에 E. 왼쪽 관리실 메모를 읽고, 끝쪽 오른편 전기실에서 **로비 ON / 환풍기 OFF / 계단 ON**. 복도 끝에서 다음 층.
2. 휴게실 사진을 조사한다. 유실물실 보관함 암호는 **1047**. 복도 끝에서 다음 층.
3. 녹음 세 개를 수집하고 방송실에서 **A → B → C**. 출구 앞 정예를 쓰러뜨린 뒤 다음 층.
4. **402호의 두 번 대답**으로 포녀를 확인한다. 좌측 빠루 → 우측 절단기 → 중앙 방송 장치 순으로 E. 각 단계에서 노출된 보스를 근접 공격한다. 배터리가 없어도 완료 가능하다.

## Blender 제작 원본

2026-12-12에 플레이어를 분홍색 트윈테일 버전으로 교체했다. [Hyper3D Rodin 원본](https://hyper3d.ai/workspace/rodin/ac44f930-0c78-48c9-b7df-e16f0725db77)을 Blender에서 보정하고 리깅과 동작을 제작해 FBX로 가져왔다. 기존 호로라 원본 FBX/UV/텍스처는 보존했다.

| 파일 | 내용 |
|---|---|
| `ArtSource/Rodin/Horora_Twins.glb` | Hyper3D가 생성한 리깅 전 원본 |
| `ArtSource/Rodin/Horora_Twins.blend` | 현재 캐릭터. Rodin_Game 씬에 트윈테일 2개 메시와 머리카락 본 10개, 손전등 그립, 60fps 동작 포함 |
| `ArtSource/Horora_Character_V2.blend` | 이전 긴 머리 캐릭터 |
| `ArtSource/Horora_Rig.blend` | 이전 캐릭터 제작 원본 보관 |
| `ArtSource/Environment_Kit.blend` | 건물 모듈, 가구, 도구, 아이템, 적 기본 모델 |
| `ArtSource/Arena_Ponye0.blend` | 보스 공간과 임시 포녀 모델 |
| `ArtSource/Surface_Details.blend` | 절차적 표면 텍스처와 한국어 메시 안내판 |
| `ArtSource/Enemy_Animations.blend` | 당직자·보스 리깅과 대기·이동·공격 동작 |

호로라 클립은 **Idle, Walk, Run, Punch, Heavy, Dodge, Interact, Hit**다. 각 트윈테일은 Head와 해당 방향 머리카락 본 5개만 따라간다. 흔들림은 동작에 구워 넣었다. 눈과 입은 정면 디자인을 얼굴 곡면에 투영해 보정했다.

Blender 제작 순서는 V2 작업 파일에서 `Tools/rodin_review.py` → `Tools/rodin_twins.py` → `Tools/rodin_motion.py`이다. Unity의 **Horora > Character**에서 **Prepare Rodin Twins**로 프리팹을 만들고 **Review Rodin Twins**로 검수한다. **Apply Rodin Twins**는 저장된 Adventure 씬의 플레이어 모델을 교체하고 씬을 저장한다. 검수 결과는 `Logs/rodin-check.txt`와 `Logs/rodin-unity.png`에 기록한다.

V2는 `Tools/character_v2_structure.py` → `character_v2_motion.py` 순서로 Blender MCP에서 제작한다. `character_v2_render.py`는 검수 렌더, `validate_character_v2.py`는 웨이트·루프 검증이다. Unity MCP에서 **Horora > Character > Apply V2 Character Only**를 실행하면 현재 Adventure 씬의 캐릭터만 교체한다. 긴 머리와 몸통을 분리하고 손목 위치·손가락 그립을 추가했으며, 손전등 메시와 광원 출발점을 손에 연결했다. 대기·걷기·뛰기 전환은 보간하고 실제 이동 속도에 재생 속도를 맞춘다.

제작 스크립트는 `Tools/build_character.py`, `refine_weights.py`, `refine_character.py`, `build_environment.py`, `build_arena.py`, `build_surface_details.py`, `animate_enemies.py`에 있다. Blender 작업 씬을 생성하는 제작 스크립트이므로 기존 수작업 수정본 위에서 무작정 다시 실행하지 않는다. `build_character` → `refine_weights` 순서로 캐릭터의 초기 제작과 웨이트 보정을 재현한다. `refine_weights`는 마지막에 `refine_character`를 실행한다.

Unity의 **Horora > Game > Build Playable Adventure**는 게임 씬을 재생성한다. 이 메뉴는 수작업 씬 수정을 덮어쓰므로 수정한 씬은 먼저 별도 저장한다. 캐릭터 전시 씬 `Assets/Scenes/Horora.unity`는 별도로 보존되어 있다.

## 검증

- `Logs/Game/validation.txt`: Play 모드에서 퍼즐 실패/성공 조건, 단서 선행 조건, 게이트, 중복 획득, 보스 단계, 엔딩, 저장 복구를 검증한 결과.
- `Logs/Game/traversal.txt`: 적을 제외한 정적 지형에서 CharacterController로 모든 필수 조사 지점까지 이동하고 거리/시야를 검사한 결과. 전투 조작 테스트를 대신하지 않는다.
- `Logs/Game/windows-build.txt`: Windows 빌드 결과.
- `Logs/character-rig-preview.png`: Blender 대기 자세 검수 이미지.
- `Logs/character-v2-validation.json`: 7개 머리 덩어리의 외부 본 영향 0개 및 Idle/Walk/Run 루프 접합 검증.
- `Logs/character-v2-unity-contact.png`: Unity에서 대기·걷기·뛰기를 앞뒤로 렌더한 검수 이미지.
- `Logs/character-v2-unity-validation.txt`: Unity 수입 후 웨이트 소유권과 8개 클립 72개 자세의 머리 길이·손전등 방향 검증.

검증 메뉴는 개발용이다. 실제 게임에 테스트용 자동 이동이나 퍼즐 자동 해결 버튼은 없다.

## 아직 완성판과 다른 부분

- **30~60분 분량의 완성판이 아니다.** 현재는 핵심 진행 연결을 확인하는 짧은 개발 버전이다. 실제 첫 플레이 시간과 성능 목표는 별도 사용자 테스트가 필요하다.
- 1~3층은 같은 건물 모듈을 재사용한다. 층간 이동은 출구 상호작용으로 전환하며 실제 계단 탐색은 아직 없다.
- 포녀·적·보스는 Blender에서 만든 임시 조형이다. 콘셉트 보드 수준의 캐릭터 아트와 폐건물 디테일은 후속 제작 범위다.
- 모방 음성은 텍스트와 임시 효과음으로 표현한다. 성우 음성, 반복 복도 연출, 고정 점프스케어 전체는 아직 구현하지 않았다.
- 전투는 단일 기본 공격과 강공격이다. 기획서의 3타 연계와 보스 마무리 전용 컷신은 남아 있다.
- 호로라는 표정이 고정돼 있다. 소매와 팔의 경계, 빠른 동작에서의 옷과 머리카락 겹침은 추가 검수가 필요하다.
- 그래픽/접근성 설정과 패드 지원, 다중 저장 슬롯은 아직 없다.

다음 제작 우선순위는 캐릭터 변형 품질 → 1층 환경/공포 연출 → 전투 타격감 → 층별 고유 콘텐츠다.

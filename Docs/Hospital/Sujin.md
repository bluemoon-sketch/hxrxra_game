# 김수진 귀신

[목 회전 미리보기](SujinTurn.mp4) · [6초 동작 미리보기](Sujin.mp4) · [Rodin 원본](https://hyper3d.ai/workspace/rodin/3329e7e9-d528-4923-af9e-6cf4407b9aba) · [Rodin 리깅](https://hyper3d.ai/workspace/rodin/6b8d8c47-d519-4803-a617-2b90c8acb60a)

사원증 초상화에서 짧은 갈색 단발, 흰 간호모, 청록색 깃을 가져와 Rodin Gen-2.5로 제작한 연출 전용 캐릭터다. 화장실에서 `WashroomSujin` 프리팹으로 등장한다. 목 회전 영상은 배경과 화면 간섭 효과를 뺀 모델 확인용이다.

## Unity에서 사용하기

- `Assets/Scenes/Game/SujinStudy.unity`를 재생하면 한 자리에서 떠 있다 고개를 꺾는 6초 동작이 반복된다.
- `Assets/Game/Art/Hospital/Sujin/SujinApparition.prefab`을 원하는 연출 위치에 놓는다. 루트의 로컬 +Z가 얼굴 방향이다. 오브젝트를 활성화하면 `Animation` 컴포넌트가 `Sujin_Hover`를 자동 재생한다.
- 프리팹은 전투 AI, 공격, 피격, 물리 충돌이 없다. 머티리얼의 `_Visibility`를 0에서 1로 조절하면 모습을 드러낸다. 한 개체만 조절할 때는 `MaterialPropertyBlock`을 사용한다.
- FBX는 Unity 명칭의 본 59개와 최대 4개 가중치를 쓴다. 현재 프리팹은 원래 본의 키프레임을 유지하는 Legacy 방식이다. 리타기팅용 원본은 `ArtSource/Rodin/Sujin/SujinRig.fbx`에 있다.
- 화장실에서는 부유 동작의 첫 자세를 고정하고 목 위쪽의 `Head`만 돌린다. 얼굴과 단발, 모자는 이 본에 고정하고 목과 옷깃은 분리했다. `Horora → Hospital → Check Sujin neck turn` 메뉴에서 191도까지 회전하며 머리 형태와 몸의 고정 상태를 검사한다.
- 얼굴과 단발, 간호모는 목 위 회전축을 기준으로 기존 크기의 85%로 줄였다. 본과 애니메이션의 스케일은 유지한다.
- `Apparition.shader`는 원본 좌표를 기준으로 눈과 입 주변의 얼룩, 간호복 앞뒷면과 모자에 밴 때와 핏자국을 그린다. FBX의 UV2와 UV3에 이 좌표와 목 안쪽 표면 구분값이 있으므로 재수출할 때 유지한다.

## 다시 제작하기

`ArtSource/SujinGhost.blend`에는 편집 가능한 부유 동작과 Rodin의 기본 대기 동작이 들어 있다. Blender 5.3에서 `Tools/sujin_ghost.py`를 실행하면 로컬 Rodin 파일로부터 Blender 원본과 게임 FBX를 다시 생성한다. 기존 편집 내용이 덮어써지므로 수동 수정본은 따로 보관한다. Unity의 Horora → Hospital → Bake Sujin apparition 메뉴에서 머티리얼과 프리팹을 다시 연결할 수 있다.

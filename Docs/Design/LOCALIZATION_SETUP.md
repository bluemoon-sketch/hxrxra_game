# 명숙 종합병원 번역 작업 안내

[전체 계획](LOCALIZATION.md) 1단계의 적용 범위는 메뉴 73개와 퀵 세이브 알림 1개다. 아래 용어집은 후속 번역의 한국어 기준이다. 이름의 해외 표기는 최종 감수 전까지 확정하지 않는다.

## 문구 추가

1. [번역표 폴더](../../Assets/Game/Resources/Localization)에 화면별 UTF-8 JSON을 둔다. [Hud.json](../../Assets/Game/Resources/Localization/Hud.json)처럼 최상위 `entries` 배열에 한 문장씩 넣는다. ID는 `hud.quicksaving`처럼 사용처와 의미로 정한다. 원문을 다듬어도 ID를 유지한다.
2. 화면에 출력할 때 `GameText.Get("hud.quicksaving", "퀵 세이브중...")`으로 읽는다. 변수가 있는 문장은 `GameText.Format(id, count)`를 쓴다. 번역에서는 `{0}`, `{1}`의 위치를 바꿀 수 있다. 문장 일부나 조사를 코드로 이어 붙이지 않는다.
3. 번역이 비어 있으면 해당 행의 한국어를 표시한다. 행 전체가 없으면 호출부의 대체 문구를 사용하며, 대체 문구도 없으면 ID를 표시한다. 개발 빌드에서 누락은 언어와 ID별로 한 번 기록된다. 기존 메뉴만 `GameText.Menu`로 한국어 원문과 `menu.*` ID를 연결한다. 원문을 고치면 기존 호출부도 함께 확인한다.
4. 선택은 `HospitalSettings.SelectLanguage`를 거친다. 저장하는 값은 아래의 언어 태그다. 화면을 만들 때 `GameFonts.Current`를 쓰고 언어가 바뀌면 `GameText.Changed`에서 캐시한 글과 높이를 다시 계산한다. [MenuLanguage.cs](../../Assets/Game/Scripts/MenuLanguage.cs)가 기존 IMGUI 스타일과 공유 글꼴을 쓰는 비활성 Canvas까지 갱신한다. 새 스타일을 캐시하면 이 갱신 목록에 포함한다. 화면을 닫아도 공유 글꼴은 파괴하지 않는다.

| 설정 태그 | JSON 열 | 기본 글꼴 |
|---|---|---|
| ko, en, fr, it, de, es-ES | ko, en, fr, it, de, esES | Pretendard Medium |
| ja | ja | Noto Sans CJK JP Medium |
| zh-Hans | zhHans | Noto Sans CJK SC Medium |
| zh-Hant | zhHant | Noto Sans CJK TC Medium |

언어 목록은 각 언어의 자국어 이름을 해당 글꼴로 표시한다. 타이틀의 한국어 로고는 별도 연출을 유지한다. [Noto Sans CJK 원본](https://github.com/notofonts/noto-cjk/tree/f8d157532fbfaeda587e826d4cd5b21a49186f7c/Sans)의 세 파일은 합계 약 47.3 MiB다. [배포 라이선스](../../Assets/StreamingAssets/NotoSansCJK-LICENSE.txt)를 함께 유지한다.

## 검수

프로젝트 루트에서 Python과 fontTools로 아래 명령을 실행한다.

```powershell
python -X utf8 Tools/validate_localization.py
```

중복 ID·기존 메뉴 원문 충돌·빈 번역·변수와 서식 태그 차이·코드에 직접 쓴 미등록 키·글꼴 누락을 검사한다. 한국어 대체 표시도 각 글꼴에서 검사한다. 동적으로 조합한 키, 단어의 의미, 문장 잘림, 원화 속 한글은 별도로 검수한다.

실제 플레이 검수에서는 설정 변경 후 재시작, 이전 저장 불러오기, 호로라와 포녀의 초상화 유지, 방 출입과 지도 마커, 기록 재열람을 확인한다. 번역을 갱신해도 현재 대사 순번과 표정, 획득 상태는 유지한다.

## 한국어 기준 용어집

### 인물과 장소

| 원문 | 사용처와 구분 |
|---|---|
| 호로라 / 포녀 | 주인공 / 통화 상대. 화자 판정과 초상화 선택에는 기존 화자 값을 유지하고 이름표에만 번역을 적용한다. |
| 김수진 / 김수현 | 간호사 유령 / 실종 전단지의 인물. 두 이름을 구분한다. |
| 박정호 | 사원증, 수기, 편지에서 동일 인물로 표기한다. |
| 강현석 / 서종현 | 외과 과장 / 이메일 사본의 작성자 |
| 서형철 / 이승민 | 방 순서가 적힌 수기 / 편지 초안의 작성자 |
| 명숙 종합병원 | 타이틀, 원내 표지판, 전단지, 지도에 같은 병원명 사용 |

[1층 지도](../../Assets/Game/Scripts/HospitalMap.cs)의 방 순서는 원무과 · 접수실, 남자 화장실, 여자 화장실, 제1진료실, 응급실, 관리실, 약국, 조제실, 제2진료실, 주사실, 처치실, 간호사 대기실, 비상발전기실, 린넨 창고, 전기실, 창고다. 특히 약국과 조제실, 비상발전기실과 전기실을 구별한다.

[2층 배치 원본](../../Assets/Game/Art/Hospital/Ward2.json)의 방 순서는 소아청소년과, 내과, 신경과, 흉부외과, CT실, 초음파실, 채혈실, 정형외과, 제1내시경실, 제2내시경실, 중앙수술실, 내시경 회복실, 탈의실, 폐기능검사실, 여자 화장실, 남자 화장실, 처치실, 특수촬영실이다. 원본의 `room.name`과 저장 파일의 `location`은 번역으로 덮어쓰지 않는다. 정형외과 등 이름으로 찾는 방의 판정을 보존한다.

### 약품과 문양

| [조제실 식별자](../../Assets/Game/Scripts/DispensaryLab.cs) | 한국어 | 병에 쓰인 영문 |
|---|---|---|
| Citrate | 구연산 | Citric Acid |
| Glycerin | 글리세린 | Glycerin |
| Water | 증류수 | Distilled Water |
| Glucose | 포도당 | Glucose |
| Starch | 전분 | Starch |
| Edta | 에데트산이나트륨 | Disodium EDTA |

[약국 조사 상품](../../Assets/Game/Scripts/PharmacyShop.cs)은 쪽지와 포장에 같은 이름을 쓴다. 상품의 단서 문자는 [약국 퍼즐 검수 절차](LOCALIZATION.md#최우선-검증-사례--약국과-전기실-금고)를 따른다.

| 상품 ID | 한국어 | 상품 ID | 한국어 |
|---|---|---|---|
| RxDencol | 덴콜 A | RxGold | 광양 상방탕 |
| RxBear | 베어제 | RxMaid | 메이드 카솔 분말 |
| Rx12 | T-레놀 500 | RxTeeth | 이가튼 |
| Rx17 | I 쿨파스 | RxPremium | R나민 골드 프리미엄 |
| RxGalaxy | 갤럭스M | RxVita | 명숙 비타 L |

[지도 문양](../../Assets/Game/Scripts/MapNumberMatch.cs)의 기준 명칭은 초승달, 육각별, 눈, 오메가(Ω), 십자가, 모래시계다. 오메가는 대문자 Ω를 병기한다. 번역 시 선택지·정답·번호·순서와 약국 쪽지의 □ △ ☆ ○를 유지한다.

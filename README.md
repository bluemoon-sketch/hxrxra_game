# hxrxra_game

# 포녀 실종사건 · 명숙 종합병원

Unity 6000.6.2f1 URP 프로젝트. Git LFS 설치 후 `git lfs pull`로 모델, 텍스처, 음원과 원본을 받는다. Unity Hub에서 저장소 루트를 열고 `Assets/Scenes/Game/Haewol.unity`를 재생한다.

- [조작과 장면 구성](Docs/MYEONGSUK.md)
- [공간과 동작 검토](Docs/MYEONGSUK_VIEW.html)
- [리소스 제작 기록](Docs/HospitalAssets.md)

Unity 편집기 모듈은 `LocalPackages/MCPForUnity`에 동봉했다. [라이선스](LocalPackages/LICENSE)와 [개발 환경](Tools/MCP_SETUP.md)을 참고한다. Blender 제작 스크립트 기본 루트는 `C:/Repos/hxrxra_game`이다.

## Unity API 사용 규칙

- 게임 코드와 에디터 도구 모두 현재 프로젝트의 Unity 버전에서 `[Obsolete]`로 표시된 API를 사용하지 않는다.
- 오브젝트는 연결된 참조를 우선 사용한다. 활성 인스턴스 중 어느 하나를 사용해도 될 때는 `FindAnyObjectByType<T>()`를 쓴다. `FindFirstObjectByType<T>()`와 `FindObjectOfType<T>()`는 사용하지 않는다.
- 특정 인스턴스가 필요하면 인스펙터에서 직접 연결하거나 명시적인 조건으로 선택한다. 검색 결과의 순서에 의존하지 않는다.
- 변경 후 런타임과 에디터 스크립트를 모두 컴파일한다. `CS0618` 또는 `CS0612`가 발생하면 경고를 숨기지 말고 호출부를 수정한다.

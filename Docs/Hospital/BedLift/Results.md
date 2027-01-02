# 명숙종합병원 승강기 객실

Unity 6000.6.2f1에서 검증한 독립 프리팹은 `Assets/Game/Prefabs/BedLift.prefab`이다. 기존 병원 씬과 엘리베이터 외장은 유지한다. 이동과 중간 이벤트의 시점, 플레이어 입력은 연결하지 않았다.

## 연출 연결

- 원점은 닫힌 문 가운데 바닥이다. 객실 중앙은 (0, 1.30, −1.30) m다. +X는 조작반 쪽, +Z는 복도 쪽이다. 문짝 수납을 위해 전체 폭 3.64 m를 확보한다.
- 루트의 `BedLiftCabin`에서 `SetDoorOpening(0…1)`을 호출하면 좌우 문짝이 각각 910 mm 움직인다. `SetHatchOpening(0…1)`은 뒤쪽 힌지를 기준으로 77°까지 아래로 열린다. 개구부는 560 × 560 mm다. 문과 점검구의 충돌체는 각 부품을 따라간다.
- `SetFrontLight(bool)`, `SetRearLight(bool)`, `SetAlarm(bool)`은 등기구를 남기고 광원과 발광만 변경한다. `SetDisplay(string)`과 `HighlightThirdFloor(bool)`로 문 위 표시와 3층 버튼을 바꾼다. 기본 표시는 2 ↑이다. 카드 판독부, 배우와 카메라의 기준점은 각각 reader, actorAnchor, cameraAnchor다.
- 조작반, 문틀과의 간섭을 줄이려고 손잡이는 2.40 m, 완충대는 2.44 m로 맞췄다. 별도 핏자국과 바퀴 자국 데칼은 추가하지 않았다. 비상등은 한 재질로 유지하며 렌즈와 철망의 발광을 따로 제어하지 않는다.

## 검증

격리 프로젝트에서 저장한 프리팹을 다시 인스턴스화했다. 12개 메시를 18곳에 사용하며 총 103,623 삼각형이다. 여섯 방향 중앙 충돌 거리는 각각 1.30 m였다. 출입구 가로 −89~89 cm를 1 cm 간격으로 검사해 닫히면 모두 막히고 열리면 모두 통과함을 확인했다. 점검구를 연 뒤 수직 광선도 통과했다. 검증용 실내는 독립된 공간으로 문밖 복도는 표시하지 않는다.

로컬 Unity 캡처는 이 문서와 같은 폴더의 LiftFront.png, LiftAlarm.png, LiftOpen.png, LiftDetail.png, LiftRear.png, LiftRoof.png, LiftHatch.png에 있다. 원본 GLB, Tripo 미리보기, 요청 및 응답 기록, 조립 스크립트와 BedLift.blend는 로컬 `ArtSource/Tripo/BedLift/`에 보관한다. Blender에서 1~95 프레임을 재생하면 문을 여닫는다. 숫자 표시는 Unity에서 붙는다. 프로젝트의 Git 제외 규칙에 따라 원본 및 캡처는 로컬에만 남는다.

## Tripo Studio 실행 결과

HD H3.1 12건, GLB 내보내기 12건 성공. 재생성 없음. [공개 요금표](https://www.tripo3d.ai/product-doc/studio/getting-started/pricing-credits) 기준 모델당 기본 15크레딧으로 합계 180크레딧이다. 텍스처 등 추가 비용과 실제 차감액은 Studio 연결 도구에서 확인할 수 없었다. GLB 내보내기의 별도 크레딧은 공개 단가표에 명시되지 않았다.

| 부품 | 기본 크레딧 | 생성 작업 ID | GLB 내보내기 작업 ID |
|---|---:|---|---|
| Console | 15 | 01a2d5d9-99e6-7162-abbd-3f8f05ac6ee8 | 01a2d5da-a766-74a8-938d-4628389421fd |
| Wall | 15 | 01a2d5db-1ca3-71d2-9011-f26432eee365 | 01a2d5dc-9fb0-7d15-9ff4-d7b9fdc15edb |
| Portal | 15 | 01a2d5dc-add5-7126-a98e-c1e6df917bc4 | 01a2d5de-266d-78a1-8c3f-87f1c208ef8c |
| Door | 15 | 01a2d5de-3404-794d-b307-d3a37e0158f5 | 01a2d5df-91c5-7774-8336-ecca1f5fe023 |
| Floor | 15 | 01a2d5df-9bde-7038-8eb1-90d3e982bbe4 | 01a2d5e1-2390-7b4b-8996-88fa612d9878 |
| Ceiling | 15 | 01a2d5e1-2f06-7d66-8cb5-e4b6e8fec35a | 01a2d5e2-7757-7739-b0d5-acbe0c8407e9 |
| Hatch | 15 | 01a2d5e2-82ed-7187-9214-9035a20a4fc5 | 01a2d5e4-341b-7132-993a-962ccd0c232a |
| Lamp | 15 | 01a2d5e4-4065-7a38-8d59-acd0ba1d270b | 01a2d5e5-6070-7acb-858f-447d9ca8b9be |
| Emergency | 15 | 01a2d5e5-6bdb-7f00-b8a9-be3ff8c6afc0 | 01a2d5e7-03c0-7bbb-be3e-562167560887 |
| Indicator | 15 | 01a2d5e7-0f9f-740d-a579-9bd01e2ca949 | 01a2d5e8-4ae0-7cd3-874b-f167fb9a1e7e |
| Rail | 15 | 01a2d5e8-5839-749a-ac86-ce91d54a6fe1 | 01a2d5e9-9bc1-7251-a44a-8dc364643f4e |
| Bumper | 15 | 01a2d5e9-a672-71d1-bc4e-74ee2e351c5a | 01a2d5eb-8a2c-74b2-8627-c27c20c89e3c |

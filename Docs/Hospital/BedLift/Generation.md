# 명숙종합병원 환자 운반용 승강기 · Tripo Studio 실행안

내부 2.60 × 2.60 × 2.60 m. 네 벽과 천장, 바닥을 맞추고 문이 닫힌 상태로 상승 이벤트를 진행한다. 출입구 1.80 × 2.30 m. 복도 외장은 유지한다.

[Tripo Studio 공개 단가](https://www.tripo3d.ai/product-doc/studio/getting-started/pricing-credits) 기준 HD H3.1 모델당 15크레딧, 총 기본 180크레딧. 2K 텍스처·PBR 추가 요금과 내보내기 권한은 계정 조건에 따르며 Studio 연결 도구는 잔액, 실제 청구액과 환급 여부를 확인하지 못한다. 추가 재생성은 포함하지 않는다.

기존 프로젝트의 Tripo Studio 방식으로 아래 작업을 순서대로 실행한다. 각 생성에는 HD H3.1 (hd, v3.1-20260211), 자동 면 수, texture=true, pbr=true, texture_quality=standard, delight=true 적용. 각 성공 건은 tripo_get_model_task 및 tripo_get_model_asset으로 상태와 미리보기를 확인하고 GLB 내보내기 후 tripo_get_model_export로 수신한다. 모델 원본과 작업 기록은 ArtSource/Tripo/BedLift/에 보관한다. Blender에서 동일 부품을 복제하고 조립한다.

1. tripo_text_to_model · 조작반 / Console · 기본 15 + 텍스처 비용

    One tall brushed stainless lift control panel with exactly three unlabeled round mechanical pushbuttons in one vertical column, a black card reader beneath, small corner screws. Height 78 cm, width 20 cm. Unlit, no digits. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

2. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Console · Console.glb · 공개 단가표에 별도 크레딧 미기재

3. tripo_text_to_model · 내벽 패널 × 3 / Wall · 기본 15 + 텍스처 비용

    One flat square elevator interior wall module 2.60 m wide and 2.60 m high. Four vertical panels with seams every 0.65 m. Aged cream enamel above, muted sage green below 1.1 m, dark narrow baseboard. Plain face, no handrail, fixtures or windows. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

4. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Wall · Wall.glb · 공개 단가표에 별도 크레딧 미기재

5. tripo_text_to_model · 문틀과 문턱 / Portal · 기본 15 + 텍스처 비용

    One square elevator interior entrance wall assembly, width 2.60 m, height 2.60 m, thin steel side posts and lintel framing a large EMPTY centered rectangular opening 1.80 m wide by 2.30 m tall. Satin stainless trim, cream enamel above aged sage green lower panels, shallow sill with two grooves. No door leaves, no display. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

6. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Portal · Portal.glb · 공개 단가표에 별도 크레딧 미기재

7. tripo_text_to_model · 미닫이 문짝 × 2 / Door · 기본 15 + 텍스처 비용

    One single rectangular elevator door leaf, 0.90 m wide and 2.30 m high, 40 mm deep. Brushed satin steel, crisp folded edges and worn scuffed lower 20 cm. No center line, frame, handle or window. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

8. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Door · Door.glb · 공개 단가표에 별도 크레딧 미기재

9. tripo_text_to_model · 바닥판 / Floor · 기본 15 + 텍스처 비용

    One thin square hospital elevator floor plate, 2.6 m by 2.6 m, finely speckled gray vinyl with fine square seams and a narrow steel perimeter. Light scuffs, no blood or wheel tracks. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

10. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Floor · Floor.glb · 공개 단가표에 별도 크레딧 미기재

11. tripo_text_to_model · 천장판 / Ceiling · 기본 15 + 텍스처 비용

    One square cream enamel elevator ceiling panel seen from below, 2.60 m wide by 2.60 m deep, narrow metal edge trim, worn corners, plain flat uninterrupted face without vents, lamps or holes. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

12. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Ceiling · Ceiling.glb · 공개 단가표에 별도 크레딧 미기재

13. tripo_text_to_model · 천장 점검구 / Hatch · 기본 15 + 텍스처 비용

    One square steel service hatch lid 60 cm wide with a recessed slotted fastener, cream enamel, two aligned hinges along one edge, thin lip. Lid alone. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

14. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Hatch · Hatch.glb · 공개 단가표에 별도 크레딧 미기재

15. tripo_text_to_model · 형광등 × 2 / Lamp · 기본 15 + 텍스처 비용

    Single 1.54 m long and 25 cm wide flush mounted rectangular hospital ceiling lamp seen from the diffuser side. Ribbed ivory acrylic diffuser under thin worn steel bezel. Unlit. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

16. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Lamp · Lamp.glb · 공개 단가표에 별도 크레딧 미기재

17. tripo_text_to_model · 비상등 / Emergency · 기본 15 + 텍스처 비용

    One vintage wall-mounted red emergency light with an unlit ribbed dark red glass lens, protective metal wire cage and oval mounting base. Height 26 cm. No signage. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

18. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Emergency · Emergency.glb · 공개 단가표에 별도 크레딧 미기재

19. tripo_text_to_model · 층 표시기 / Indicator · 기본 15 + 텍스처 비용

    One horizontal rectangular elevator indicator with blank smoked black lens in a thin steel housing. Width to height ratio 6.1 to 1, no characters, no arrows, no light. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

20. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Indicator · Indicator.glb · 공개 단가표에 별도 크레딧 미기재

21. tripo_text_to_model · 손잡이 × 2 / Rail · 기본 15 + 텍스처 비용

    One straight satin steel handrail, length 2.5 m, 36 mm diameter, two short bent standoffs with round wall mounts. No wall. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

22. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Rail · Rail.glb · 공개 단가표에 별도 크레딧 미기재

23. tripo_text_to_model · 완충대 × 2 / Bumper · 기본 15 + 텍스처 비용

    One long charcoal rubber horizontal hospital stretcher bumper strip 2.50 m long by 18.5 cm tall, shallow bullnose edges and recessed round rivets, abraded face. No wall. Single isolated asset, 1990s Korean general hospital, restrained age and grime, believable PBR game prop, real thickness, plain neutral background, soft even studio light, three-quarter product view, no lettering, no other objects, no people, no baked shadows.

24. tripo_export_model · source_model_id는 직전 결과, format=glb, name=Bumper · Bumper.glb · 공개 단가표에 별도 크레딧 미기재


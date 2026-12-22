# 명숙 종합병원 제작 리소스

## 런타임 로딩 경로

`Assets/Game/Resources`에는 코드가 이름으로 불러오는 에셋을 둔다. 프리팹과 재질에서만 참조하는 파일은 `Assets/Game/Art`에 두고 이동할 때 기존 `.meta`를 함께 옮겨 GUID를 유지한다. 이 파일들도 참조를 통해 빌드에 포함된다.

| 구성 | Resources에서 불러오는 항목 | Art에서 참조하는 항목 |
|---|---|---|
| 병원 소품 | `WardClutter/Models`의 모델과 `WardClutter`의 재질 | `WardClutter/Textures`의 재질용 이미지 |
| 회상 | `Flashback/Room`의 모델·재질과 `Flashback/Phone`의 휴대폰 | `Flashback/Room`의 표면 이미지와 `Flashback/Phone/Shell.png` |
| 계단 환자 | `LandingPatients`의 프리팹과 `LinenTowelsRig` | `LandingPatients`의 환자 메시·재질·텍스처 |
| 조제실·열쇠 | `Dispensary/PlankA`, `Dispensary/PlankB`, `ExamKey/Clean`, `ExamKey/Rusted`, `ExamKey/Blank` | `Dispensary`의 판자와 `ExamKey`의 열쇠 원본 및 재질 |
| 퓨즈함 | `FuseCase`의 모델과 재질 | `FuseCase`의 표면·노멀 이미지 |

`Tools/ward_clutter.py`와 `Tools/exam_key.py`는 이 경로에 맞춰 출력한다. 소품의 모델과 재질은 이름을 조합해 로드하므로 직접 쓴 문자열이 검색되지 않아도 이동 전에 호출부를 확인한다.

`ScopeDoor.png`와 `ScopeReader.png`는 FBX가 같은 폴더에서 찾는 텍스처이므로 `Resources/WardClutter/Models`에 유지한다. 재질의 참조가 정상이어도 FBX의 참조가 사라질 수 있다. 추가 이동 시 Unity의 `AssetDatabase.GetDependencies`로 모델과 재질 양쪽의 참조를 비교한다.

## 이미지젠

Unity에서 사용하는 파일은 `Assets/Game/Art/Hospital`에 있다. 원본 표정 시트에서 눈썹과 눈, 입은 셰이더로 분리해 표시한다.

### HidePrompt.png

One tiny, restrained in-game interaction HUD prompt as a transparent RGBA sprite. Landscape very wide canvas, aspect ratio 3:1. The only visible content across the center in a tight single horizontal row is exactly: a keyboard E key followed by the Korean word 숨기. On the left one small charcoal black square keycap with very slightly rounded corners, thin ivory white outline and a centered white uppercase E. Directly to the right, a small space, then ONLY the Korean text “숨기” in crisp white medium-weight modern Korean Gothic sans serif, glyphs height 72% the height of the keycap, vertically centered with E. Small sharp subtle charcoal shadow to keep white Hangul legible against a flashlight. Clean and simple flat monochrome graphic. No background, no plate behind the text, no HUD frame, no glow, no gradient, no extra icons, no quotes, no other letters or elements. Fill most of canvas width leaving a small clear margin.

### Toolbelt.png

A transparent game inventory icon atlas, very wide horizontal 3:1 image, one row of THREE equal square cells with generous clear margins. Each isolated tool is diagonally oriented lower left to upper right within its own cell, complete and centered. Left third: black compact metal flashlight with silver glass lens (off). Middle third: classic well worn red painted steel crowbar with a curved steel claw. Right third: long industrial bolt cutters with two ochre yellow rubber handles and black steel jaws. Hand-painted grounded survival horror game art, muted weathered colors, precise chunky readable silhouettes, bright fine cool silver rim lighting on dark edges to pop against a black game scene. Transparent background. No shadows, labels, numbers, frames, people or dividers, only the three icons evenly spaced at x=1/6, 1/2 and 5/6.

### Paused.png

An actual full bleed pixel-perfect game pause screen BACKGROUND ART asset in 16:9 landscape, an elegant minimal diegetic hospital information terminal aesthetic for a rainy Korean survival horror title. No words no letters no numbers no typography. Edge to edge matte midnight blue graphite glass. A restrained, delicate ivory line-art architectural elevation of an abandoned 4 story 1990s Korean hospital façade and trees in night rain only along the bottom right 30%, dust and delicate silver rain lines at far right, tiny muted coral medical cross near top left. Very thin cool grey rule with a single small visible dusty rose ECG pulse peak in the middle runs horizontally across the upper 14 percent. Remaining area, particularly left half and center 70% near solid ink black subtle fine noise with quiet negative space to overlay dynamic live Korean menu labels later. Premium utilitarian medical system, straight precise hairlines. No buttons, no boxes, no menus, no HUD, no bloom, no badges, no outlines around screen, no people. Restrained polished professional graphic design.

### ActionPlate.png

Single game UI button skin, ultra wide 5:1 landscape. Full bleed, fill entire image with a single finely worn dark slate blue black rectangular flat key tile from an analog hospital directory control terminal, subtle fine matte grain. The plate extends right up to all four image boundaries. One very thin inset straight desaturated blue grey rectangular hairline frame running 2 percent from all four edges, thin pale ivory vertical accent on far left edge. Empty dark space inside occupying 97 percent, absolutely no text no numbers no icons no logos no branding, no shadow or drop shadow, no gradients. Restrained minimalist precision utilitarian system UI game art, straight-on orthographic texture.

### Enamel.png

A high detail tileable environment art material texture for an old run-down Korean general hospital corridor. Wide landscape 2:1 asset filling the entire canvas. Orthographic straight-on true albedo scan of one uninterrupted aged seafoam desaturated hospital green enamel paint wall surface, faded to pale dirty green grey. Water damage and small patches of peeling green paint reveal dull ochre plaster, scuffs from gurneys, grime towards the bottom edge, sparse dark fine streaks. Worn but understated. Even flat light, no shadows no perspective. Entire picture only wall texture flat to borders. Seamless horizontally. Absolutely no text, lines, trim, tiles, objects, panels, floor, furniture, railings or other details. Realistic worn paint microdetail for a grounded survival horror video game.

### Strike.png

A single square transparent game VFX sprite for a sharp impact in a supernatural animated action game. One luminous irregular broken shockwave ring made of quick ivory dry-brush wind slivers, white hot four point center spark, fine needle thin radiating shards around it, restrained pale gold sparks. Mostly transparent, especially between the narrow fragmented ring and the center. Dramatic Japanese cel animation hand-drawn energy, very fast and crisp calligraphic tapered marks. All isolated within the middle 85 percent of a fully transparent canvas. No background, no character or weapon, no text, no UI. Use white and ivory only so the sprite is tintable.

### Weather.png

A single square professional PBR albedo texture atlas, four tileable aged off-white dirty hospital plaster wall textures in exact 2x2 equal square quadrants. Completely flat diffuse scan, no geometry, no light sources no text no trim no frame no gutters no gaps. Very consistent pearl ivory paint with hints of grey green from 1990s Korean hospital abandoned in damp weather. Each quadrant looks like a 3.5 meter tall painted plaster surface. Each has its own subtle realistic imperfection arrangement. Top left water runoff stains clustered only in the upper left, top right scattered worn through chipped flaking paint over old yellow plaster, bottom left slight grey mildew with thin capillary hairline cracks, bottom right mostly clean aged plaster with soft streaks of hand scuffs. Restrained photoreal, fine grain micropitting, all outside edges of each quadrant are light ivory and seamless. No seams, no labels, no objects, no floor or ceiling.

### LabSheet.png

조제실 문서 바탕은 `Assets/Game/Resources/Dispensary/LabSheet.png`에 있다. 본문은 게임에서 한글로 표시한다.

Vertical 3:4 edge-to-edge flat scan of a single blank archival medical research stationery sheet. Full bleed ivory warm paper, subtle fine fibers, softly aged edges, muted teal medical cross small in upper left and thin teal header rule at 6 percent from top. Nearly invisible pale jade watermark center, very faint faded red circular seal bottom right. Vintage Korean hospital horror game stationery, beautifully restrained and authentic. Absolutely no lettering, no writing, no lines in body. Keep central 84% empty and light for overlaid text. No desk, no perspective, no outside margins.

### MarqueeFace.png

정문 간판의 유백색 인쇄면은 `Assets/Game/Art/Hospital/MarqueeFace.png`에 있다. 기존 Rodin Marquee의 금속 테두리는 원본 재질을 유지한다.

Retouch this existing 3:1 panoramic game texture. ONLY remove the lighting effects. Completely remove the upper-left bright white fluorescent lamp reflection line, bottom-left pale stripe, mint green light cast across the left side, and red glow on the right. Replace these areas seamlessly with the same dull aged ivory paint, grime, rain droplets and rust as in the center. The sign is an unpowered, matte, weather-beaten painted metal sign. Completely neutral diffuse surface color, de-lit albedo, NO luminous areas, no baked lights or glows anywhere, no light gradients. Keep the exact same layout, original crop, framing, size and proportions of the dark green medical cross and exact six Korean characters "명숙 종합병원", scratches, cracks, rust streaks, darkness of corroded metal frame, and all lettering. No additional text or scene. Flat texture edge to edge.

### DoorText.png

정문 유리의 전사 인쇄 원본은 `Assets/Game/Art/Hospital/DoorText.png`에 있다. 위쪽 PUSH는 외부, 아래쪽 PULL은 로비를 향한다. `Tools/hospital_exterior.py`는 기존 유리의 양면에 이 도안을 맞춘다.

Create a production-ready transparent decal atlas for a pair of vintage hospital glass doors. Two and ONLY two English words in uppercase, stacked, on a transparent alpha background. The top half contains only "PUSH". The bottom half contains only "PULL". Each word horizontally centered at 50% width and vertically centered within its own half at 25% and 75% canvas height. Uniform cap height, identical character style. Both words should be very large and cover 84% of canvas width. Square canvas. Refined 1970s East Asian modernist wayfinding lettering, bold slightly extended geometric sans-serif uppercase with distinctive rounded-square P and U bowls, subtle soft corners, clean H and L terminals, confidently spaced, uniform heavy strokes. Flat faded antique ivory vinyl ink, a little yellowed with age, restrained mottling and tiny patches of naturally abraded and flaked-off ink, gentle scratches, unobtrusive signs of weathering on the strokes. Ensure letters remain beautifully readable from far away. Only the isolated letters should be visible. No background at all between letters, no backing plate, no outline, no shadow, no dimensional effects, no borders or stripes or symbols or arrows. No quotation marks or other text. Orthographic, straight on, flat, unlit, matte.

## Rodin

원본은 `ArtSource/Rodin`에 보관한다. 남성 표지 모델은 BluePlate를 MenPlate로 내보낸다. 남녀 표지의 측면 마감과 여성 표지의 정면 도안은 `Tools/hospital_refit.py`에서 수정한다. 같은 파일의 `bake_clinic_doors()`는 ClinicLeaf 원본에서 관찰창과 보호판 비율이 다른 B~E형 문짝을 내보낸다.

창구의 탁상 명패와 번호판은 `Tools/hospital.py`에서 각 층의 Plate 메시와 `CounterSigns.png`에 합친다. 한글과 숫자는 Letter 메시로 분리한다.

1층의 세 복도는 병원 비품으로 막혀 있다. 원무과 동쪽에는 병상과 린넨 카트, 서쪽에는 이동식 가림막과 휠체어, 관리실 앞에는 넘어진 서류 선반과 서류장이 있다. 각 구간의 통행은 `Ward1.json`과 씬의 바닥부터 천장까지 이어진 충돌체로 제한한다.

|모델|생성 ID|
|---|---|
|CashierStand|39da60f3-9e91-4f72-b4ca-31007b318ded|
|CashierNumber|5b200e82-2f58-44b7-9113-838e61a2652c|
|FallenRecords|891be867-63c5-4e98-aa41-3fb961194d32|
|FoldingScreen|50ceb410-e0d2-44de-893c-f701eb6e4973|
|WardTorch|10504124-23c0-4092-9749-27b1dc493874|
|TwinLight|bb0fcfd4-7ee6-4f8c-b182-bbed03fe5928|
|ServicePipe|51dadb07-068a-49bd-b5ad-2ad41a45eb03|
|IntakeHeader|d5c2a844-6545-43b7-a29c-59fe96cc4ae4|
|HideLocker|632c1184-56f5-4695-96c4-4c44cec8f810|
|WardBed|df1cfc8b-0bca-42f6-8deb-8eddd5166364|
|Drape|52c0ce2b-63c5-4529-89cf-690c1812f1b8|
|IVStand|bb4976bd-00a1-4374-a4dc-66360ffb7fad|
|DoctorDesk|7932912b-0259-4760-ab1c-d51adc041a30|
|DoctorPC|275d9fb2-894f-4c5e-89e8-c59f7e00b95e|
|BreakTable|cc40c33d-a46b-41e1-a539-b8e7236581e8|
|VisitorSeat|536568b9-067e-40dd-921e-e2be89647245|
|Roster|04586f7d-72bd-4800-aa9d-9ec9be0c8b4d|
|Distribution|e5e797f7-f331-4082-9daf-6eb5f08c762f|
|SupplyRack|1760c93d-3fb6-4c3f-895d-87c398ac6068|
|LabUnit|fa88a18b-01e6-42b2-8d96-e8d4a1c5bfa0|
|StepsDoor|460836d4-1fd2-4de8-9beb-d9c3ffb14b32|
|ExitCase|66f8c6c3-d1f1-482d-af43-eba8fc1295b6|
|FusePanel|855e5607-5ede-4538-a487-e6cfec1f7890|
|FuseBase|18e381c0-d5a1-44f0-8669-031dcc2913d6|
|Cartridge|3c506fc8-4a42-449d-8639-d141d4dfe3ff|
|Generator|cdcb9392-61e3-4a1f-adf5-cb158f4b48aa|
|SupplyCrate|72154dc9-ffcd-4b4f-ad7c-f58c73e51e87|
|LinenCart|a232006f-4858-4be2-9a8c-a587dc2e7daf|
|Remnant01|1761c1a9-2bd6-480c-85a0-c39f491405fa|
|Remnant02|ecf7c8d3-ed32-47ee-9709-4507e244a4a1|
|Remnant03|987f78ad-718f-4fee-84e5-4086c1a293c0|
|Remnant04|44f9a225-d3e6-4ca8-aae8-58823f69e15a|
|Remnant05|47e19776-d2d0-4814-bc68-33ab20200c0c|
|Remnant06|f3994f15-74d3-4f37-9230-c558d737b67d|
|Remnant07|3e881f55-2c60-4282-862e-ee8cdfe9c683|
|Remnant08|4b8f740f-e190-43d2-91cf-fe06e46c082f|
|Remnant09|6feb646c-9c75-4b72-ba3c-b36335c12bab|
|Remnant10|07256ef3-9773-4f54-bfd0-0b8ada20eb60|
|Remnant11|9692c345-c472-4769-8c00-5044671669c5|
|Remnant12|50fc2d20-b4c7-4c8a-8c1f-e8a950e016e0|
|Remnant13|933fcb54-6bae-4789-9733-24cb8444d05b|
|Remnant14|533d3fec-67aa-4fb0-8617-9db2a4011873|
|Remnant15|f1bc7d41-e8a3-4eb3-b05a-e0bbd2aa46c2|
|Remnant16|77135689-3274-483e-a76c-3e2c5bae0f63|
|Remnant17|ebf3cb4d-edd0-4fc9-9a2c-b8c777b5101f|
|Remnant18|89128098-3f10-44e4-b4dc-65c241240499|
|Remnant19|cdd93123-b550-4987-806a-5b490be85dd2|
|Remnant20|dc372fa1-b62d-461a-8fcd-6fb30bb504df|
|PryIron|c922733d-66cc-469d-b59f-2f7b1338536a|
|Shears|60f5f1c4-70be-4280-816c-55bf9842bd17|
|MenPlate|b7689a56-2417-4626-bde0-62b4fb1df977|
|WomenPlate|b347317c-a4ef-4ad4-afbe-45b12ea6b3c6|
|BluePlate|bc34acfd-76bc-4fb2-b32b-264a02f477f1|
|Marquee|78e9ddbc-b096-49e6-a199-87198ecc64d2|
|PortalLeaf|b03844a9-9148-4fe5-959d-8f4002fd316b|
|ClinicLeaf|edf933db-4635-41b6-aecb-43bcfe2f1624|
|ScreenPanel|4314eb9d-e6f8-4cbf-b9dd-f9bca05646ec|
|TallUrinal|ef624354-f352-4dbe-9a4a-341bda565551|
|LabPapers|6cbd621b-6903-4c8f-a7a0-83ef030fc311|
|LabBasin|3c7c61c4-6f73-40fc-8ca0-536f7d19b543|
|[Keycaps](https://hyper3d.ai/workspace/rodin/9bc6226c-0ebb-4fba-98de-70bf58e39e18)|9bc6226c-0ebb-4fba-98de-70bf58e39e18|
|[Mouse](https://hyper3d.ai/workspace/rodin/6c1a258c-c58c-4b3c-8993-edbb21be8687)|6c1a258c-c58c-4b3c-8993-edbb21be8687|
|[StudioMic](https://hyper3d.ai/workspace/rodin/39e9e313-830d-433d-9abf-b9d33f97bb36)|39e9e313-830d-433d-9abf-b9d33f97bb36|
|[Opal](https://hyper3d.ai/workspace/rodin/e6c47239-9a9a-4984-b8fb-b20f89cdb766)|e6c47239-9a9a-4984-b8fb-b20f89cdb766|
|[ReceptionDial](https://hyper3d.ai/workspace/rodin/98cc083e-7e68-474b-a018-56049fc25995)|98cc083e-7e68-474b-a018-56049fc25995|
|[Mackerel](https://hyper3d.ai/workspace/rodin/b84996f5-5a9f-4fdd-86e1-efb63214bd73)|b84996f5-5a9f-4fdd-86e1-efb63214bd73|
|[CatTree](https://hyper3d.ai/workspace/rodin/989dc102-2f1e-4f77-a9b4-34b82371b75f)|989dc102-2f1e-4f77-a9b4-34b82371b75f|
|[Litter](https://hyper3d.ai/workspace/rodin/55507561-c20e-407a-98ae-474096d076df)|55507561-c20e-407a-98ae-474096d076df|
|[Kibble](https://hyper3d.ai/workspace/rodin/bf29f275-1a55-41e6-b352-187107b69ba9)|bf29f275-1a55-41e6-b352-187107b69ba9|
|[WaterDish](https://hyper3d.ai/workspace/rodin/766ec82f-98f9-4e68-a834-6862e34341cc)|766ec82f-98f9-4e68-a834-6862e34341cc|

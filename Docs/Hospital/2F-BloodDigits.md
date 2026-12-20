# 2층 문 안쪽 혈흔과 특수촬영실 해독표

중앙수술실 비밀번호는 `924817`이다. 아래 표의 첫 여섯 행은 입력 순서다. 특수촬영실의 쪽지에 적힌 순서로 각 방에서 복도로 통하는 문을 확인한다. 혈흔 문양은 방 안에서 볼 때 오른쪽 문짝의 안쪽 면에 붙어 있다. 문을 여닫는 동안에도 문짝과 함께 움직이며, 문을 닫으면 정면에서 가장 잘 보인다.

| 숫자 | 문양 | 위치 |
|---|---|---|
| 9 | 눈, 위아래 속눈썹 각 세 개 | 내시경 회복실 |
| 2 | 오메가 Ω | 제2 내시경실 |
| 4 | 십자가 | 신경과 |
| 8 | 모래시계 | 흉부외과 |
| 1 | 육망성 | 초음파실 |
| 7 | 초승달 | 특수촬영실 |
| 3 | 무한대 ∞ | 해독표에만 표시 |
| 5 | 불꽃 | 해독표에만 표시 |
| 6 | 빗방울 | 해독표에만 표시 |

## 특수촬영실

두 모니터 위 벽면에 해독표가 있다. 왼쪽 위부터 오른쪽 아래까지 1~9를 세 줄로 배열한다. 각 숫자 오른쪽에 해당 문양을 그린다. 손전등이 닿는 부분만 하늘색으로 빛나고 빛이 비껴가면 즉시 사라진다. 다른 조명에는 반응하지 않는다. 문짝의 혈흔은 이 효과와 별개다.

- `Assets/Game/Art/BloodDigits/Blood{숫자}.prefab` 여섯 개는 기존 참조를 유지한다. 방을 불러올 때 `HospitalDoor.MountMark`가 각 문양을 문짝 안쪽으로 옮긴다. 붓결 사이로 문 표면이 비치며 피가 겹친 곳은 검붉게 보인다.
- `Assets/Game/Resources/Fluoroscopy.prefab`의 `Luminol`은 `Materials/BloodNumbers.png`의 숫자와 `Blood1.png`부터 `Blood9.png`까지의 투명도를 사용한다. 혈흔 머티리얼의 색을 바꿔도 형광색은 그대로다.
- `LuminolReveal.cs`는 플레이어의 손전등 상태와 위치를 전달한다. `Luminol.shader`는 해당 광원의 픽셀별 감쇠와 그림자를 적용한다.

## 제작 기록

내장 image_gen의 투명 배경 편집 모드로 승인된 촛불 시안의 붓결과 색을 참고했다. 아래는 문양별 제작 지시와 공통 질감 지시다.

```text
Completely replace the candle in the reference with ONE DIFFERENT SYMBOL for the same set of horror game wall decals. The reference is ONLY for the exact brush medium, weight, palette, technique, and sense of gesture. No candle or flame or wick in the result. New subject:

Blood1.png
An upright SIX-POINTED STAR hexagram using only two superimposed hollow equilateral triangles, one facing straight up and one facing straight down. All six straight lines cross clearly, creating a clean empty hexagonal space in the center and SIX empty triangular points. No circle, no extra marks, no pentagram. A few thin gravity runs under bottom corners.

Blood2.png
The Greek capital letter OMEGA, exactly Ω, as one large hand-brushed glyph. A broad round arch curving inward at the bottom and ending in two short horizontal outward-pointing feet on the same baseline, with a VERY CLEAR open gap between the two feet in the middle. Empty center. Two or three narrow gravity runs under the feet.

Blood3.png
The infinity symbol ∞ horizontal figure of eight with graceful curved loops side by side, one crossing at center. Wider than tall. No numbers, no decorations.

Blood4.png
A single upright LATIN CROSS made of just two bold intersecting brush marks, a long vertical and one shorter horizontal crossing the vertical a third of the way from the top, longer tail below. Ratty split ends. Tiny droplets clustered at the intersection and thin trails below.

Blood5.png
A stylized wild FIRE FLAME pictogram, with three dramatically pointed tongues of flame, one tall central tongue and two smaller curling tongues sweeping upward on each side. Distinctive zigzag waving outline and a smaller flame tongue cutout inside the base. Just fire with a rounded base, nothing beneath it.

Blood6.png
A single very simple hollow RAINDROP pictogram. One pointed top and a symmetrical smooth round bottom. Just one enclosing teardrop stroke with the center completely empty. No reflections, no swirls, no other shapes. No long drips on this one.

Blood7.png
A clean outlined CRESCENT MOON opening towards the right, two tapered horns on the right. Just two curved brushstrokes making the outer and inner curves, meeting at both tips. Leave the crescent body hollow and transparent between the brush marks with a wide gap between curves. No stars, no face, no decorations. A few thin gravity runs from the lower curve.

Blood8.png
A simple HOURGLASS outline made of two roughly horizontal parallel brush strokes for the top and bottom and a big diagonal X joining their ends. Two hollow triangles meeting at their tips. No side bars, no sand, no extra decorations. A few thin gravity runs from the bottom bar.

Blood9.png
An EYE with exactly SIX single, distinct eyelash brushstrokes. A simple horizontal almond eye with a hollow circular iris and one small red pupil. EXACTLY THREE distinct long tapering strokes touching the upper eyelid and pointing upwards like  \ | /  and EXACTLY THREE distinct, separate, equally obvious lashes touching the lower eyelid pointing downwards like  / | \ . Space them clearly at left, center, right of each eyelid. No other lashes. Make both sets countable. Keep any skinny gravity drips tiny and on the far corners so they cannot be mistaken for additional lashes.

Imitate the same hand with a rough dry flat paintbrush loaded with matte blood. Confident, slightly crooked strokes about 5–7% of canvas width. Very important: visible ragged long clear slits THROUGH THE MIDDLE of thick lines, groups of bristles separating along stroke direction then merging, irregular thin dry gaps showing through to transparency. Vary pigment strength from a very dark oxblood #490c12 where the brush pressed or crossed to muted blood red #722124 and translucent faded red where the bristles ran dry. Never bright primary scarlet. Keep solid cores for readability. A few small asymmetric sprays of blood flecks near the edges, and sparse thin uneven strictly vertical blood trickles ending in tiny beads. Flat pigment only, no raised texture or glossy highlights, no white, no shadows, no wall or paper. True transparent PNG including all inside spaces. One glyph centered on a square canvas, occupying about 90 percent of the canvas on its longest side with ALL marks and drip tips intact and clear margins. No other symbols, words, numbers or captions.

BloodNumbers.png
Make a square transparent tile sheet with EXACTLY NINE distinct handwritten Arabic numeral glyphs, arranged in an invisible perfectly even 3 by 3 grid. Use the reference only for dry brush stroke quality, no candle. The entire sheet contains ONLY the following digits in this order:
1     2     3
4     5     6
7     8     9
Each number alone in the center of its own equal square tile. Three rows, three columns. Clear generous transparent gutters on every side of every digit so that slicing the sheet into nine equal squares will cleanly separate all nine glyphs. Center columns at x=16.67%, 50%, 83.33% and rows at y=16.67%, 50%, 83.33%. Each digit stands about 22% of the total canvas height. Single-color dense dark red strokes on transparent background. Plain, quickly hand-painted with a flat brush on a rough wall, subtle bristle tips and a few thin dry streaks. Clear simple bold numerals with open 4, simple 1, readable 6 and 9. No blood drips or dots on the numerals. No other marks, absolutely no lines, no borders, no grid lines, no symbols, no shadows, no paper. True transparent PNG with alpha.
```

# 촛불 문양 · 붓 사이의 틈과 농담

내장 image_gen 편집 모드로 CandleBristle.png에 농도 차이와 투명한 틈을 더했다. 테스트 사본의 초음파실에서만 확인했다.

- CandleDryStroke.png가 새 투명 텍스처다. 기존 재질을 복제하고 C# SetColor로 Base Color를 (0.80, 0.83, 0.90, 0.93)으로 설정했다.
- DryStrokeCompare.png 왼쪽은 붓결만 넣은 시안, 오른쪽은 농담과 틈을 더한 시안이다.
- DryStrokeAfter.png는 문 앞, DryStrokeDetail.png는 가까이서 본 화면이다.

## 편집 프롬프트

Edit image 1, a single candle painted in blood, to achieve the BROKEN INTERIOR of the dry brush strokes in reference 2. Image 3 supplies the blood color. Output ONE candle only. The two important changes must be clearly visible even when reduced in size:
1) CUT TRANSPARENT STREAKS THROUGH THE MIDDLE OF THE THICK RED LINES THEMSELVES. The previous version already has ragged edges but its solid filled lines are too uniform. Split the broad red brushstrokes internally into bundles of separated bristle marks, exactly like the open spaces inside the horizontal brushstroke in reference 2. Make very visible long irregular clear slits almost a third of the local stroke width inside the left sweep of the flame, its right arc, the oval rim and the lower sides. Let the line break apart into two or three parallel streaks in places before merging. Patches where the dry bristles skipped the wall altogether. Aim to have about one quarter of the paint missing from within the contours in torn slivers following the brush direction, varying the sizes, leaving the empty space 100% TRANSPARENT, not white. These should be bold long voids rather than fine noise.
2) Add clearly visible changes in pigment strength along each line. Pigment pooled into very deep oxblood #490c12 at intersections and turns, medium #722124 as the main wine-red pigment like the droplet reference, fading into much more translucent thin red veils where the brush runs out or skips. Clearly different dark patches and pale patches along the very same curve. Still single hue. Asymmetric and spontaneous, keep the distinct spatter clusters near the rough forked wick, the lovely skinny blood drips and different lengths. Maintain distance readability by preserving a dark core along key sections. Keep same centered composition, size, approximate weight and taper. Flat matte BRUSH print only. No gloss, no white, no chunky texture, no bevel, no background, no wall or paper, no other symbols, no signage or lettering. True transparent PNG with transparent gaps through the strokes, square canvas, complete mark fully visible.

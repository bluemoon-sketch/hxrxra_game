#ifndef HORORA_ACTOR_TOON_INCLUDED
#define HORORA_ACTOR_TOON_INCLUDED

// Match the two independently skinned neck surfaces in both room palettes.
half3 HororaNeck(half cool) {
    return lerp(half3(.948,.557,.551),half3(.715,.397,.446),cool);
}

half3 FittedHeadColor(half3 albedo, float3 rest, half cool) {
    // Lift the baked maroon shadows in the ears, retaining the inner folds.
    float h=rest.y-1.432;
    float3 p=float3(abs(rest.x)-.102-.38*h,h,rest.z-.009)/float3(.029,.040,.023);
    half ear=1-smoothstep(.52,1.06,dot(p,p));
    ear*=(1-smoothstep(.52,.83,albedo.r))*(1-smoothstep(.09,.16,albedo.b-albedo.g));
    half tone=saturate(albedo.g*2+albedo.r*.65);
    albedo=lerp(albedo,lerp(half3(.50,.115,.14),half3(1,.59,.55),tone),ear*.9);
    // Stop below the jaw and inside both long cheek locks.
    float neck=(1-smoothstep(1.329,1.347,rest.y))*(1-smoothstep(.036,.043,length(rest.xz)));
    float side=(1-smoothstep(.013,.021,abs(rest.z-.003)))*(1-smoothstep(.032,.037,abs(rest.x)));
    neck=max(neck,side*(1-smoothstep(1.348,1.364,rest.y)));
    return lerp(albedo,HororaNeck(cool),neck);
}

// A portrait key stays above camera left even in rooms without a sun.
half3 PortraitKey() {
    return TransformViewToWorldDir(half3(-.55, .61, .57), true);
}

TEXTURE2D(_FaceMap); SAMPLER(sampler_FaceMap);
TEXTURE2D(_ActorLUT); SAMPLER(sampler_ActorLUT);

// The LUT's adjacent warm/cool rows blend in hardware. Level zero also
// permits sampling from the clustered light loop with nonuniform branches.
#define ROW_FACE 0
#define ROW_HAIR 1
#define ROW_CLOTH 2
#define ROW_SKIN 3
#define ROW_WARD 4
#define ROW_PATIENT 5
#define ROW_GHOST 6
#define ROW_HAND 7
half4 LightRamp(half row, half light, half cool) {
    float2 uv = float2((saturate(light)*255+.5)/256, (row*2+.5+saturate(cool))/16);
    return SAMPLE_TEXTURE2D_LOD(_ActorLUT,sampler_ActorLUT,uv,0);
}

half4 ReadPortrait(float2 face) {
    return SAMPLE_TEXTURE2D(_FaceMap,sampler_FaceMap,face*float2(.5,-.5)+.5);
}

// RG encode the angle where each cheek leaves shadow. The B channel
// keeps the eyes legible through the main shadow transition.
half FaceLight(half4 map, half side, half direct) {
    half cutoff=lerp(map.g,map.r,saturate(.5+.75*side));
    half light=smoothstep(cutoff-.065,cutoff+.065,direct);
    return lerp(.19+.71*light,.94,map.b*.86);
}

// Ink inside the silhouette, using mesh normals only. A normal map must
// never draw a line around individual pores or threads.
half3 InkContour(half3 color, float facing, half weight) {
    float pixel = clamp(fwidth(facing), .015, .38);
    float width = min(.31, .10 + .76 * pixel);
    float feather = .026 + .4 * pixel;
    float ink = 1 - smoothstep(width - feather, width + feather, abs(facing));
    return lerp(color, color * half3(.145,.075,.18), ink * weight);
}

half3 CostumeGradient(float height) {
    half3 lower = lerp(half3(.68,.70,.85), half3(.95,.96,1), smoothstep(.02,.97,height));
    return lerp(lower, half3(1.06,1.01,.99), smoothstep(.97,1.58,height));
}

// Lift the cool hospital tint while keeping the bright flashback palette.
half3 PortraitExposure(half3 tint) {
    half night = 1 - smoothstep(.17, .68, tint.g);
    return tint * lerp(half3(1,1,1), half3(2.32,1.91,1.59), night);
}

half3 PortraitFace(half3 base, float3 world, half3 normalWS, half3 viewWS, float2 face, half cool) {
    // Recover the head's horizontal axis from the front projection, even
    // when the head turns independently of the body or is seen in a mirror.
    float2 dx=ddx(face),dy=ddy(face);
    float3 right=ddx(world)*dy.y-ddy(world)*dx.y;
    float detUV=dx.x*dy.y-dx.y*dy.x;
    right*=sign(detUV)*rsqrt(max(dot(right,right),1e-20));
    #if defined(_PORTRAIT) && !defined(_PONYEO)
        // Under the jaw the projected UVs collapse to a line. Fade to the
        // average cheek threshold before rounding noise can flip the light.
        float area=length(cross(ddx(world),ddy(world)));
        right*=smoothstep(.5,2.0,abs(detUV)/max(area,1e-16));
    #endif
    half3 key=PortraitKey();
    half4 map=ReadPortrait(face);
    #if defined(_PORTRAIT) && !defined(_PONYEO)
        // Horora's forehead and cheeks already have painted blush and shadow.
        // Interpolate the two colours directly so the LUT doesn't turn the
        // soft edge of the face map into two abrupt bands.
        half cutoff=lerp(map.g,map.r,saturate(.5+.75*dot(key,right)));
        half direct=.53+.14*dot(normalWS,key);
        half shadow=1-smoothstep(cutoff-.17,cutoff+.17,direct);
        shadow *= (1-.94*map.b)*lerp(.52,.64,cool);
        half3 shade=lerp(LightRamp(ROW_FACE,.94,cool).rgb,LightRamp(ROW_FACE,.19,cool).rgb,shadow);
        // Follow the painted cheek strokes just below the lower eyelids.
        // Tint the albedo so the fine lines and the beauty mark stay visible.
        half2 cheek=half2(abs(face.x)-.58,face.y-.36);
        cheek.y+=.12*cheek.x;
        cheek/=half2(.49,.245);
        half blush=saturate(1-dot(cheek,cheek));
        base*=1+blush*blush*half3(.04,-.23,-.10);
    #else
        half light=FaceLight(map,dot(key,right),.49+.18*dot(normalWS,key));
        half3 shade=LightRamp(ROW_FACE,light,cool).rgb;
    #endif
    half3 skin=base*shade*half3(1.13,1.04,1.015);
    skin+=base*map.b*half3(.15,.12,.14);
    #if defined(HORORA_SOFT_CHEEKS) && defined(_PORTRAIT) && !defined(_PONYEO)
        // At grazing angles the nose bridge and cheek also face sideways.
        // Retain their painted shading without drawing contours inside the face.
        return skin;
    #else
        return InkContour(skin,dot(normalWS,viewWS),.64*(1-map.b));
    #endif
}

#endif

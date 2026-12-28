Shader "Horora/Character" {
    Properties {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _FaceMap("Face light thresholds", 2D) = "black" {}
        [NoScaleOffset] _Silk("Lock pigment, glint and roll (UV5)", 2D) = "gray" {}
        [NoScaleOffset] _RosePaint("Hand-painted hair (UV3)", 2D) = "black" {}
        [NoScaleOffset] _StrandMap("Hair and ear detail (UV2)", 2D) = "black" {}
        [NoScaleOffset] _PortraitDetail("Eyes and fringe shadow", 2D) = "black" {}
        [NoScaleOffset] _ActorLUT("Actor lighting", 2D) = "white" {}
        [Toggle(_PONYEO)] _Ponyeo("Ponyeo", Float) = 0
        [Toggle(_PORTRAIT)] _Portrait("Painted face", Float) = 0
        [Toggle(_TAILOR)] _Tailor("Tailor atlas", Float) = 0
        [Toggle(_GARMENT)] _Garment("Standalone garment", Float) = 0
        _FabricTint("Fabric tint", Color) = (1,1,1,1)
        [NoScaleOffset] _Embroidery("Back embroidery (UV2)", 2D) = "black" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "UniversalMaterialType"="Unlit" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        ZWrite On

        HLSLINCLUDE
        #pragma shader_feature_local_fragment _PONYEO
        #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitInput.hlsl"
        #include "HororaFade.hlsl"
        #define HORORA_SOFT_CHEEKS 1
        #include "../ActorToon.hlsl"

        void ClipPlayer(float4 positionCS) {
            #ifndef _PONYEO
                ClipHorora(positionCS);
            #endif
        }
        ENDHLSL

        Pass {
            Name "CharacterToon"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CharacterVertex
            #pragma fragment CharacterForward
            #pragma shader_feature_local_fragment _ _PORTRAIT _TAILOR _GARMENT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Silk);
            SAMPLER(sampler_Silk);
            TEXTURE2D(_RosePaint);
            TEXTURE2D(_StrandMap);
            SAMPLER(sampler_StrandMap);
            half4 _FabricTint;
            TEXTURE2D(_Embroidery);
            SAMPLER(sampler_Embroidery);
            TEXTURE2D(_PortraitDetail);
            SAMPLER(sampler_PortraitDetail);
            float4 _PortraitDetail_TexelSize;
            float _HideFringeShadow;
            struct CharacterData {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half paint : TEXCOORD3;
                half fog : TEXCOORD4;
                half3 detail : TEXCOORD5;
                float2 strandUV : TEXCOORD6;
                float4 roseUV : TEXCOORD7;
                float2 flow : TEXCOORD8;
            };
            CharacterData CharacterVertex(float3 p:POSITION, float3 normal:NORMAL, float2 uv:TEXCOORD0, float2 strandUV:TEXCOORD1, float2 roseUV:TEXCOORD2, float2 edge:TEXCOORD3, float2 flow:TEXCOORD4, half4 paint:COLOR) {
                CharacterData o;
                o.world = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.paint = 1 - paint.a;
                o.detail = paint.rgb;
                o.strandUV = strandUV;
                // UV4.x carries strand roll or chin depth. UV4.y fades between hair roots (+) and jaw (-).
                o.roseUV = float4(roseUV,edge);
                o.flow = flow;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half CollarStrip(float2 uv, float2 center, float2 extent) {
                float2 d = abs(uv - center) / extent;
                return 1 - smoothstep(.75,1,max(d.x,d.y));
            }

            half3 Costume(half3 base, float3 n, float3 view, half paint, float height, half cool, float atlasV, half strand) {
                half3 key = PortraitKey();
                half light = .5 + .5*dot(n,key);
                // The long locks share an atlas with the uniform. Use their
                // hue and the height above the rig to exclude the skirt.
                #ifdef _PONYEO
                    half hair = smoothstep(1.18,1.39,height) * (1 - smoothstep(.025,.13,base.r));
                    half3 sheen = half3(.17,.19,.39);
                #else
                    half pink = smoothstep(.04,.21,base.r - base.g) * smoothstep(.01,.12,base.b - base.g);
                    half hair = max(paint, pink * smoothstep(.54,.82,height));
                    half3 sheen = half3(1,.57,.58);
                #endif
                half skin = smoothstep(.025,.19,base.r - base.b) * smoothstep(.16,.46,base.g) * (1-hair);
                half4 shade = lerp(LightRamp(ROW_CLOTH,light,cool), LightRamp(ROW_SKIN,light,cool), skin);
                shade = lerp(shade,LightRamp(ROW_HAIR,light,cool),hair);
                half ink = .93;
                #if defined(_PORTRAIT) && !defined(_PONYEO)
                    // Paint already carries the highlight and taper. Soften the
                    // terminator as the tips roll under toward the forehead.
                    shade.rgb = lerp(shade.rgb,LightRamp(ROW_HAIR,.78,cool).rgb,.64);
                    shade.a *= .38;
                    // Let the painted contour take over at the thin rolled ends.
                    ink *= smoothstep(.904,.94,atlasV);
                #elif defined(_TAILOR)
                    // temple_locks stores bind height in rows (mm - 680).
                    // Flyaways share the hair vertex mask but use palette row 550.
                    float row = atlasV * 1024;
                    half temple = step(616,row) * saturate(paint * 3);
                    ink *= lerp(1, .48 * smoothstep(752,895,row), temple);
                    half3 lit = LightRamp(ROW_HAIR,.78,cool).rgb;
                    half3 dark = LightRamp(ROW_HAIR,.28,cool).rgb;
                    half3 lockShade = lerp(dark,lit,.39+.61*smoothstep(.32,.63,light));
                    lockShade *= lerp(half3(.86,.75,.80),1,smoothstep(.02,.36,dot(n,view)));
                    shade.rgb = lerp(shade.rgb,lockShade,temple);
                    shade.a *= 1-.45*temple;
                #elif !defined(_PONYEO) && !defined(_GARMENT)
                    // The ponytail atlas already contains the ribbon highlight.
                    // Interpolate across the toon ramp to avoid wedges on curved locks.
                    if (paint > .005h) {
                        half3 dark = LightRamp(ROW_HAIR,.26h,cool).rgb;
                        half3 lit = LightRamp(ROW_HAIR,.80h,cool).rgb;
                        half wrap = smoothstep(.18h,.88h,light);
                        shade = half4(lerp(dark,lit,.29h+.71h*wrap),0);
                        ink = .10h;
                    }
                #endif
                half3 color = base * shade.rgb;
                // A broad ribbon on hair and a smaller, subdued cloth highlight.
                half3 h = SafeNormalize(view + key);
                half spec = saturate(dot(n,h));
                half ribbon = smoothstep(.938,.958,spec) * (.52 + .48*smoothstep(.978,.99,spec));
                color += sheen * ribbon * hair * .41 * shade.a;
                color += (.04 + .21*base) * smoothstep(.979,.994,spec) * (1-hair) * shade.a;
                // Painted strand edges already carry their own outline and taper.
                ink *= 1 - .88h * strand;
                return InkContour(color, dot(n,view), ink) * CostumeGradient(height);
            }

            #if defined(_TAILOR)
            float4x4 _GripSpace;
            float4 _TapJoint;

            // The thumb and palm overlap in MobileGrip. Shade a single curved
            // pad across the join, in the same millimetres as rodin_mobile_grip.
            half3 GripSkin(half3 palm, float3 world, half cool) {
                if (_GripSpace._m33 < .5) return palm;
                float3 p = mul(_GripSpace,float4(world,1)).xyz*1000;
                float t = clamp(p.y+63,0,62);
                float center = -56 + t*t*(.0051 + .000044*t);
                float side = (p.x-center) / lerp(11,9,smoothstep(0,45,t));
                float grip = (1-smoothstep(1.1,1.85,abs(side))) * smoothstep(-89,-67,p.y)
                          * (1-smoothstep(-1,9,p.y)) * smoothstep(-39,-26,p.z) * (1-smoothstep(2,10,p.z));
                half3 tone = SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,float2(.809,50.0/1024),0).rgb;
                // The tapping thumb, palm and index are separate surfaces. Use one
                // rounded light gradient at their junction and retain fingertip shading.
                if (_TapJoint.w > 0) {
                    float3 pad = p - _TapJoint.xyz;
                    half blend = (1-smoothstep(35,53,length(pad))) * smoothstep(.1,.85,_TapJoint.w);
                    half padLight = .83h - .29h * smoothstep(4,20,abs(pad.y-2));
                    float webLine = pad.y - .25 * pad.x - 7;
                    padLight -= .18h * exp2(-.087 * webLine * webLine) * (1-smoothstep(-18,5,pad.x));
                    palm = lerp(palm,tone*LightRamp(ROW_HAND,padLight,cool).rgb,blend);
                }
                // Share the back-of-hand gradient across the four knuckles.
                // Fade back to the individual finger normals past the webs.
                float across = dot(p.xy,float2(.74,-.67));
                float joint = dot(p.xy,float2(.67,.74))+48+.25*across;
                half web = (1-smoothstep(9,26,abs(joint))) * smoothstep(5,13,p.z)
                         * (1-smoothstep(31,41,abs(across-10)));
                half backLight = .57+.26*smoothstep(9,26,p.z)-.06*smoothstep(12,30,abs(across-10));
                palm=lerp(palm,tone*LightRamp(ROW_HAND,backLight,cool).rgb,web);
                float light = .89-.54*smoothstep(.19,1.08,abs(side+.19));
                light -= .24*smoothstep(.44,1.15,side)*smoothstep(-82,-45,p.y);
                light = lerp(.63,light,smoothstep(-81,-54,p.y));
                half3 thumb = tone * LightRamp(ROW_HAND,light,cool).rgb;
                float fold = (side-.89+.00072*(p.y+53)*(p.y+53));
                half crease = exp2(-36*fold*fold-.007*(p.y+51)*(p.y+51));
                thumb *= 1-crease*half3(.17,.27,.23);
                // A short, translucent nail follows the distal joint.
                float2 q=p.xy+float2(37.8,14.18);
                float2 nail=float2(dot(q,float2(.76,-.65)),dot(q,float2(.65,.76)))/float2(5.1,7.1);
                float d=length(nail*nail);
                float front=1-smoothstep(-17.9,-14.5,p.z);
                half3 pink=tone*lerp(half3(.96,.67,.75),half3(1.09,.96,.97),smoothstep(-.84,.8,nail.y));
                pink+=half3(.09,.11,.12)*smoothstep(.56,.77,nail.y);
                pink+=half3(.16,.16,.14)*(1-smoothstep(.05,.24,length((nail-float2(-.48,.31))*float2(1,.68))));
                thumb=lerp(thumb,pink,front*(1-smoothstep(.89,1.03,d)));
                return lerp(palm,thumb,grip);
            }
            #endif

            // Vertex RGB carries material masks and local shading on the hair and clothing.
            half3 FinishDetails(half3 color, half3 data, float2 uv, float3 view, float3 n, half cool, float height) {
                half3 field = 1 - data;
                half light = .5 + .5 * dot(n, PortraitKey());
                #if !defined(_PORTRAIT) && !defined(_TAILOR)
                // Tail vertices reserve R=.02 to .055, below the clothing mask.
                if (data.r > .014 && data.r < .062 && data.b > .99) {
                    half taper = saturate((data.r-.02)/.035);
                    float2 distanceToStroke = abs(data.g - float2(.522,.421));
                    float aa = clamp(.5*fwidth(data.g),.002,.035);
                    half2 strokes = 1-smoothstep(-aa,aa,distanceToStroke-float2(.013,.006)*taper);
                    return color * (1 - dot(strokes,half2(.32,.19))*taper);
                }
                // The loafers and stocking cuffs share the body material. G stores the
                // leather value, B marks seam or penny strap, UV follows each strip.
                if (data.r < .01) {
                    half3 shade = LightRamp(ROW_CLOTH,.42+.35*light,cool).rgb * CostumeGradient(height);
                    if (data.g > .9) {
                        half3 sock = half3(.921,.829,.851) * shade * (.77 + .27*saturate(dot(view,n)) + .09*light);
                        return lerp(sock,color,data.b);
                    }
                    half value = data.g * (.9 + .26 * light);
                    half spec = saturate(dot(n, SafeNormalize(view + PortraitKey())));
                    value += .145 * smoothstep(.938,.997,spec) * smoothstep(.22,.38,data.g);
                    if (data.b > .9) {
                        float2 p = abs(uv) - float2(.73,.78);
                        float d = length(max(p,0)) + min(0,max(p.x,p.y)) - .13;
                        float aa = clamp(.6*fwidth(d),.035,.5);
                        value += .105 * (1-smoothstep(.04,.09+aa,abs(d-.09)));
                        value *= .44+.56*smoothstep(-aa,aa,d);
                    } else {
                        half stitch = 1-smoothstep(.24,.38,abs(frac(uv.x)-.5));
                        value += .66*stitch*data.b*saturate(1-2*fwidth(uv.x));
                    }
                    return SRGBToLinear(value*half3(1,.605,.639)) * shade;
                }
                // Continuous bind-space distance across triangles and across UV seams.
                float hem = 112 * field.r - 32;
                float aa = clamp(.5 * fwidth(hem), .45, 5);
                float tape = abs(data.g - .5) * 216;
                float edge = clamp(.5 * fwidth(tape), .45, 4);
                if (field.r > 0) {
                    half stripe = (1 - smoothstep(3.7-edge,3.7+edge,tape)) * field.b;
                    half3 navy = half3(.011,.014,.039);
                    half3 cloth = lerp(navy, half3(.62,.65,.75), stripe);
                    half seam = 1 - smoothstep(.25, .8+aa, abs(hem-7));
                    cloth *= .81 + .19*smoothstep(0,4,hem) - .21*seam + .10*(1-smoothstep(0,2,abs(hem-5)));
                    cloth *= LightRamp(ROW_CLOTH,light,cool).rgb * CostumeGradient(height);
                    return lerp(color, cloth, smoothstep(-aa,aa,hem));
                }
                #endif
                // One hair ramp across scalp, bangs and temple locks.
                if (field.b > 0) {
                    half t = saturate((field.g / max(.001h,field.b) - .23h) / .52h);
                    half3 rose = lerp(half3(.75,.269,.361),half3(.987,.581,.637),t);
                    half3 shade = LightRamp(ROW_HAIR, .56+.26*light, cool).rgb;
                    color = lerp(color, SRGBToLinear(rose) * shade * CostumeGradient(height),.93h*field.b);
                }
                return color;
            }

            #if defined(_PORTRAIT) && !defined(_PONYEO)
            // Horora's head-locked cast, in face atlas texels from the centreline.
            // The portrait patch ends at row 148. Continue its shadow up the forehead
            // with the projected edges of the inner lock, swept bang and temple.
            half FringeShadow(float2 uv, half painted) {
                float u = (uv.x - .5) * 992;
                float x = abs(u);
                float y = (1 - uv.y) * 1586 - 4.1;
                float blur = 8 + min(fwidth(x),4.0);
                float bend = max(y-148,0.0);
                float taper = max(y-158,0.0);
                float inner = 39 - .0034 * bend * bend;
                float sweep = 54.2 - .0039 * (y-184) * (y-184);
                float outer = 71.5 - .008 * taper * taper;
                float temple = 71 + .45 * (y-154);
                half root = 1 - smoothstep(0,blur+1,x-inner);
                half shadow = lerp(root,painted,smoothstep(143,171,y)) * (1-smoothstep(31,47,x));

                // Overlapping silhouettes cast once. Fade the side shadows above the lashes.
                float tip = 204.6 - .015 * (u-17) * (u-17);
                half centre = (1-smoothstep(-13,6,y-tip)) * (1-smoothstep(14,25,x));
                half swept = 1 - smoothstep(0,blur+1.5,max(sweep-x,x-outer));
                half side = 1 - smoothstep(1,blur+5,temple-x);
                shadow = max(shadow,centre * .68h);
                shadow = max(shadow,swept * (1-smoothstep(173,193,y)));
                shadow = max(shadow,side * (1-smoothstep(183,204,y)));
                return shadow * (1-.55h*smoothstep(155,204,y)) * smoothstep(96,118,y) * (1-smoothstep(98,109,x));
            }
            #endif

            // UV5 runs around each lock and along its centreline in bind pose.
            // Rows 1..5 identify fringe, cheek, long temple, tail and curl respectively.
            // R is pigment, G picks out fine glints, B gives a soft turned edge.
            half3 CombHair(float2 flow, float3 world, float3 n, float3 view, half cool, half root) {
                float2 st = float2(flow.x, frac(flow.y));
                float3 dx = ddx(world), dy = ddy(world);
                float2 ux = ddx(st), uy = ddy(st);
                half3 color = half3(1,1,1);
                UNITY_BRANCH if (flow.y >= 1) {
                    half3 brush = SAMPLE_TEXTURE2D_GRAD(_Silk, sampler_Silk, st, ux, uy).rgb;
                    // Surface tangent at fixed U, independent of mirrored locks.
                    float3 axis = SafeNormalize((dy*ux.x - dx*uy.x)*1e6);
                    half facing = saturate(abs(dot(n, view)));
                    half3 key = PortraitKey();
                    half3 h = SafeNormalize(view + key);
                    half rake = dot(axis,h);
                    half sheen = exp2(-20*rake*rake) * smoothstep(-.35h,.88h,dot(n,key));
                    half detail = saturate(1 - root) * smoothstep(.01h,.19h,st.y)
                                * (1 - smoothstep(.89h,.995h,st.y));
                    half tail = step(4,flow.y);
                    half stroke = (brush.r-.50h) + (brush.b-.5h)*.83h;
                    half gloss = (brush.g-.27h) * (.43h+sheen);
                    half ink = 1 - smoothstep(.015h,.44h,facing);
                    half turn = 1 - smoothstep(.04h,.84h,facing);
                    half rim = ink * smoothstep(.06h,.85h,dot(n,key));
                    half3 density = half3(.39h,.73h,.56h) * stroke
                                  + half3(.13h,.20h,.16h) * gloss;
                    half3 rose = half3(.18h,.29h,.23h) * ink + half3(.11h,.19h,.13h) * turn;
                    half3 light = half3(.04h,.15h,.12h) * (sheen*(.57h+brush.g) + .77h*rim);
                    half intensity = lerp(.61h,1.04h,max(cool,tail));
                    // A single broad light band across the upper turn of each ponytail.
                    half band = 1 - smoothstep(.02h,.095h,abs(st.y-.193h+.017h*(brush.g-.4h)));
                    half upper = tail * (1 - step(5,flow.y)) * band;
                    color = 1 + upper*(half3(.018h,.112h,.09h)*(.45h+brush.g));
                    color *= 1 - half3(.085h,.077h,.052h) * (1-cool) * (1-root);
                    color *= 1 + (density*intensity + light)*detail - rose*(1-root)*(.69h+.31h*tail);
                }
                return color;
            }

            half4 CharacterForward(CharacterData i, FRONT_FACE_TYPE garmentFace : FRONT_FACE_SEMANTIC) : SV_Target {
                ClipPlayer(i.positionCS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 n = normalize(i.normal);
                // The portrait has authored outward normals. Flipping them at a
                // grazing angle draws a moving highlight across the cheek.
                #if !defined(_PORTRAIT) || defined(_PONYEO)
                    n *= dot(n,view)<0 ? -1 : 1;
                #endif
                half3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half cool = 1-smoothstep(.14,.67,_BaseColor.g);
                #ifdef _GARMENT
                bool cape = i.strandUV.y > 6;
                // Independent garment UVs have no hair, hand or skin atlas regions.
                base *= _FabricTint.rgb;
                // Forest puff sleeves include baked shadows from the original
                // closed cape. Restore the linen colour when the arm lifts.
                if(abs(i.strandUV.y-1.75) < .001)
                    base = lerp(base,max(base,half3(.49h,.425h,.397h)),saturate(i.strandUV.x))
                         * (1-saturate(i.strandUV.x-1));
                // Antique brass on the detective belt. UV0 is the casting's
                // front elevation in mm, UV2.x is the polish on each bevel.
                bool buckle = abs(i.strandUV.y-1.53125) < .001;
                if(buckle) {
                    float2 p = i.uv;
                    half polish = saturate(i.strandUV.x);
                    half3 reflected = reflect(-view,n);
                    half sky = smoothstep(-.24h,.54h,reflected.y);
                    half glint = pow(saturate(dot(n,normalize(view+PortraitKey()))),34);
                    half sweep = 1-smoothstep(.04,.38,abs(reflected.y-.31+.013*p.x));
                    half facet = .92h+.13h*sin(.26*p.x+.13*p.y)+.12h*sin(.46*p.y-.19*p.x);
                    half3 bronze = lerp(half3(.35,.135,.044),half3(.79,.46,.175),polish);
                    base = bronze*i.strandUV.x*facet*(.66h+.57h*sky)
                         + half3(.99,.78,.44)*(glint+.59h*sweep)*polish*polish;
                }
                // Turned brass on the detective cuffs and cape fastening.
                if(abs(i.strandUV.y-1.5625) < .001 && i.strandUV.x > 0) {
                    half spec = pow(saturate(dot(n,normalize(view+PortraitKey()))),28);
                    base = half3(.71h,.405h,.135h)*i.strandUV.x+half3(.46h,.36h,.21h)*spec;
                }
                bool waistBelt = abs(i.strandUV.y-1.71875)<.001;
                if(waistBelt || abs(i.strandUV.y-1.6875)<.001) {
                    float edgeDist = abs(abs(i.uv.y-976.5)-13.0);
                    half stitch = (1-smoothstep(.24,.55,edgeDist))*smoothstep(.2,.42,abs(frac(i.uv.x/3)-.5));
                    stitch *= 1-smoothstep(.75,1.9,fwidth(i.uv.y));
                    // Pick up the mottling of the dyed leather rather than
                    // repeating fine parallel lines across the belt.
                    float2 grainUV = .5-abs(frac(i.uv*float2(.012,.016))-.5);
                    half grain = SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,
                        float2(.566,.527)+grainUV*float2(.052,.092),0).r;
                    half fade = 1-smoothstep(.38,1.75,fwidth(i.uv.x));
                    half worn = 1+clamp(grain-.354h,-.14h,.14h)*fade;
                    base=half3(.225h,.107h,.078h)*i.strandUV.x*(worn+.46h*stitch);
                    if(waistBelt) {
                        // Contact shadows on the leather under the frame,
                        // pin and keeper. Only the main belt uses this UV range.
                        float2 p = float2(-1.19*i.uv.x,i.uv.y-976.5);
                        float2 edge = abs(p+float2(0,1))-float2(21,16);
                        float corner = length(max(edge,0))+min(max(edge.x,edge.y),0);
                        half shadow = 1-smoothstep(1.4,6.4,abs(corner-5));
                        half pin = (1-smoothstep(.45,3.5,abs(p.y+1.25)))*smoothstep(-5,1,p.x)*(1-smoothstep(25,30,p.x));
                        half loopShade = 1-smoothstep(6,10,abs(p.x+40));
                        base *= (1-.61*shadow)*(1-.53*pin)*(1-.5*loopShade);
                        float2 hole = p - float2(p.x>20 ? 48 : -2,0);
                        if(p.x>20) hole.x -= 12*clamp(round(hole.x/12),-1,1);
                        float radius = p.x>20 ? 1.44 : 2.72;
                        float dist = length(hole)-radius;
                        float aa = clamp(fwidth(dist)*.5,.12,1.4);
                        base *= max(.12,1+(.33-.16*clamp(hole.y,-2,2))*(1-smoothstep(.64-aa,.64+aa,dist))
                                 -1.15*(1-smoothstep(-aa,aa,dist)));
                    }
                }
                // Raincoat toggles. Local coordinates are in millimetres.
                if(abs(i.strandUV.y-1.125) < .001) {
                    half grain = sin(3.4*i.uv.y+sin(.21*i.uv.x+.44*i.uv.y)+.04*i.uv.x);
                    grain *= 1-smoothstep(.4,1.2,fwidth(i.uv.y));
                    base = half3(.63h,.354h,.187h)*i.strandUV.x*(1+.035h*grain);
                }
                if(abs(i.strandUV.y-1.25) < .001) {
                    float seam = abs(i.uv.y-13.5);
                    half stitch = 1-abs(2*frac(i.uv.x*.5)-1);
                    half thread = (1-smoothstep(.3,.72,seam))*smoothstep(.25,.52,stitch);
                    thread *= 1-smoothstep(1.1,3.,fwidth(i.uv.y));
                    base = lerp(half3(.32h,.136h,.079h),half3(.73h,.425h,.229h),thread)*i.strandUV.x;
                }
                if(abs(i.strandUV.y-1.375) < .001)
                    base = half3(.282h,.105h,.046h)*i.strandUV.x;
                // UV2.y identifies the raincoat tape, enamel pull and silver slide.
                if(abs(i.strandUV.y-1.8125) < .001)
                    base = lerp(base,half3(.023h,.014h,.043h),saturate(i.strandUV.x));
                if(abs(i.strandUV.y-1.875) < .001)
                    base = half3(.71h,.059h,.147h)*i.strandUV.x;
                if(abs(i.strandUV.y-1.9375) < .001) {
                    half glint = pow(saturate(dot(n,normalize(view+PortraitKey()))),24);
                    base = half3(.52h,.48h,.46h)*i.strandUV.x+.63h*glint;
                }
                if(!cape && i.strandUV.y >= 2) {
                    half web = abs(i.strandUV.x-.5h);
                    half trim = smoothstep(.32h,.39h,web)-smoothstep(.39h,.46h,web);
                    base *= .72h + .50h*trim + .23h*(1-2*web);
                }
                if(i.strandUV.y <= -4) {
                    // Ivory collar, turned edge, stitching and pearl stud.
                    float u = i.strandUV.x, v = -4-i.strandUV.y;
                    float seam = min(abs(v-.15),abs(v-.91));
                    float join = abs(u+.006);
                    float edge = 1-smoothstep(.0001,.0011,join);
                    half detail = .99h-.14h*(1-smoothstep(0,.035,seam))-.14h*edge;
                    detail += .075h*smoothstep(.95,1,v)-.10h*(1-smoothstep(.02,.17,v));
                    float2 stud = float2((u-.001)/.005,(v-.49)*6);
                    half gloss = 1-smoothstep(.03,.47,length(stud-float2(-.24,.30)));
                    base = half3(.88h,.76h,.71h)*detail;
                    base *= .78h+.22h*smoothstep(.9,1.42,length(stud+float2(0,.18)));
                    base = lerp(base,half3(.87h,.71h,.62h)*(.94h+.21h*stud.y)+gloss*.33h,1-smoothstep(.8,1,length(stud)));
                }
                // Woven valley and highlight follow the flared pleat in bind space.
                else if(i.strandUV.y < -1) {
                    half k = abs(i.strandUV.x);
                    half groove = exp2(-1.9h*k*k);
                    half ridge = exp2(-3.2h*(k-1.24h)*(k-1.24h));
                    base *= 1 + (.15h*ridge-.48h*groove)*saturate(-1-i.strandUV.y);
                }
                // Decode after the raincoat tags. Continuous embroidery UVs
                // otherwise cross those tag values in thin horizontal bands.
                if(cape)i.strandUV.y -= 8;
                // Mirror the oak sprig across the back seam, excluding the gold piping.
                float2 sprig = float2(abs(i.strandUV.x)-.13, i.strandUV.y);
                if (cape && dot(i.normal,view)>0 && sprig.x > .03 && sprig.x < min(.95,.661+.392*sprig.y) &&
                    sprig.y < .94 && sprig.y > max(.095,.365-.46*sprig.x)) {
                    half3 thread = SAMPLE_TEXTURE2D_LOD(_Embroidery,sampler_Embroidery,sprig,0).rgb;
                    base = lerp(base,thread*.84h,smoothstep(.08h,.30h,thread.r-thread.b));
                }
                half3 shade = LightRamp(ROW_CLOTH,.60h+.34h*dot(n,PortraitKey()),cool).rgb;
                // On a lifted shoulder, grazing normals inside a gathered
                // fold would ink the whole fold as if it were a silhouette.
                half inkStrength = buckle ? .24h : .69h;
                // The recessed scan behind a toggle should read as flat tape.
                if(abs(i.strandUV.y-1.8125) < .001 && i.strandUV.x > 1) {
                    half flatTape = saturate(i.strandUV.x-1);
                    inkStrength *= 1-flatTape;
                    shade = lerp(shade,LightRamp(ROW_CLOTH,.72h,cool).rgb,flatTape);
                }
                if(abs(i.strandUV.y-1.625) < .001) {
                    half shoulder = saturate(i.strandUV.x);
                    inkStrength = lerp(inkStrength,.16h,shoulder);
                    // Blend the toon ramp on close folds so adjacent normals
                    // do not produce disconnected, nearly black patches.
                    shade = lerp(shade,LightRamp(ROW_CLOTH,.64h,cool).rgb,.82h*shoulder);
                    base = lerp(base,max(base,half3(.034h,.046h,.038h)),shoulder);
                }
                // The reverse face is a plain lining, without the gold embroidery.
                if(cape) {
                    half fold = abs(i.strandUV.y-1.625)<.001 ? saturate(i.strandUV.x-1) : 0;
                    half lining = IS_FRONT_VFACE(garmentFace,fold,1.0h);
                    base=lerp(base,half3(.022h,.034h,.030h),lining);
                    shade=lerp(shade,LightRamp(ROW_CLOTH,.56h,cool).rgb,lining);
                    inkStrength*=1-lining;
                }
                half3 color = InkContour(base * shade,dot(n,view),inkStrength) * CostumeGradient(i.world.y-GetObjectToWorldMatrix()._m13);
                #else
                #if !defined(_PONYEO) && !defined(_PORTRAIT) && !defined(_TAILOR)
                    // Tail meshes have vertex paint but no UV2. Unity supplies UV0 there,
                    // which would otherwise select different hair tiles along each tail.
                    half twinTail = step(.005h, i.paint);
                    i.strandUV *= 1 - twinTail;
                #endif
                half strand = 0;
                #ifndef _PONYEO
                    // The first six UV2 tiles contain locks, followed by ears and scalp.
                    strand = i.strandUV.x > 0 && (i.strandUV.y < .5 || i.strandUV.x < .5) ? 1 : 0;
                #endif
                #ifdef _PORTRAIT
                    #ifdef _PONYEO
                        float2 face = (float2(i.uv.x,1-i.uv.y)*float2(994,1582)-float2(497,164))/92;
                    #else
                        float2 face = (float2(i.uv.x,1-i.uv.y)*float2(992,1586)-float2(495.5,214))/92;
                        // Detail patch spans 192 x 96 texels of the original portrait atlas.
                        float2 patchUV = (i.uv - float2(400.0/992,1-244.0/1586)) * float2(992.0/192,1586.0/96);
                        // Keep the stray paint just below the outer lash out of the skin sample.
                        float2 portraitUV = patchUV;
                        portraitUV.x += .032 * (1 - smoothstep(.02,.035,patchUV.x))
                                              * smoothstep(.04,.13,patchUV.y) * (1 - smoothstep(.215,.253,patchUV.y));
                        half4 portrait = SAMPLE_TEXTURE2D(_PortraitDetail,sampler_PortraitDetail,portraitUV);
                        half2 margin = smoothstep(0,.035,min(patchUV,1-patchUV));
                        half patchWeight = margin.x * margin.y * step(64.0,_PortraitDetail_TexelSize.z);
                        base = lerp(base,portrait.rgb,patchWeight);
                    #endif
                    half3 color = PortraitFace(base,i.world,n,view,face,cool);
                    #ifndef _PONYEO
                        half jaw = smoothstep(.42,.68,face.y) * (1 - smoothstep(.91,1.06,length(face)));
                        half3 fill = base * LightRamp(ROW_FACE,.94,cool).rgb * half3(1.13h,1.04h,1.015h);
                        color = lerp(color, max(color,fill), jaw * .33h);
                        half cast = FringeShadow(i.uv, portrait.a * patchWeight) * (1 - _HideFringeShadow);
                        color *= 1 - half3(.18h,.51h,.43h) * cast * lerp(1.0h,.57h,cool);
                        // The fringe shares the face atlas, but its separate UV island
                        // must use the same light ramp as the locks at the temples.
                        if (i.uv.x < .33 && i.uv.y > .78)
                            color = Costume(base,n,view,1,i.world.y-GetObjectToWorldMatrix()._m13,cool,i.uv.y,strand);
                    #endif
                #else
                    half3 color = Costume(base,n,view,i.detail.r < .01 ? 0 : i.paint,i.world.y-GetObjectToWorldMatrix()._m13,cool,i.uv.y,strand);
                    #if defined(_TAILOR)
                        // Skin_L uses one palette strip for the fingers, palm and forearm.
                        // Suppress interior ink where the grip folds the thumb into the palm.
                        half hand = 1 - smoothstep(.002,.009,abs(i.uv.y - 50.0/1024));
                        half facing = saturate(dot(n,view));
                        half light = saturate(.35 + .41*facing + .20*dot(n,PortraitKey()));
                        half3 palm = base * LightRamp(ROW_HAND,light,cool).rgb;
                        color = lerp(color, GripSkin(palm,i.world,cool), hand);
                    #endif
                #endif
                #ifndef _PONYEO
                float height = i.world.y-GetObjectToWorldMatrix()._m13;
                color = FinishDetails(color,i.detail,i.uv,view,n,cool,height);
                // UV2 follows the lock cross sections. The third tile in the upper row is skin.
                if (i.strandUV.x > 0) {
                    half4 stroke = SAMPLE_TEXTURE2D_BIAS(_StrandMap,sampler_StrandMap,i.strandUV,-.55);
                    half ear = (i.strandUV.y > .5 && i.strandUV.x > .5 && i.strandUV.x < .75) ? 1 : 0;
                    half3 shade = lerp(LightRamp(ROW_HAIR,.78,cool).rgb,LightRamp(ROW_SKIN,.69,cool).rgb,ear);
                    // Rose ink at grazing angles. The centre sheets share a painted edge.
                    half facing = saturate(dot(n,view));
                    half edge = 1 - smoothstep(.025h,.315h,facing);
                    half centralLock = i.strandUV.x < .25 && i.strandUV.y < .5 ? 1 : 0;
                    half rim = edge * lerp(1.0h,.45h,centralLock) * strand;
                    shade *= 1 - half3(.12h,.255h,.204h) * rim;
                    // Feather contact shadow across the painted locks, leaving
                    // the roots, fine tips and upper atlas row untouched.
                    half roll = 1 - smoothstep(.05h,.68h,facing);
                    half span = abs(frac(i.strandUV.x * 4) * 2 - 1);
                    half seam = smoothstep(.49h,.979h,span) * (1 - .5h*centralLock);
                    half band = smoothstep(.018,.099,i.strandUV.y) * (1 - smoothstep(.27,.44,i.strandUV.y));
                    half overlap = strand * band * max(.88h * seam, roll * lerp(.85h,.95h,centralLock));
                    shade *= 1 - half3(.238h,.514h,.426h) * overlap * lerp(1,.65h,cool);
                    #ifdef _PORTRAIT
                        // The narrow side locks pick up reflected pink below the main gloss.
                        half sides = band * step(.25, i.strandUV.x) * strand;
                        half glint = smoothstep(.225h,.54h,stroke.g);
                        half tint = sides * (1 - .72h*cool);
                        stroke.gb *= 1 - half2(.235h,.126h) * (glint*tint);
                        stroke.r += (1 - stroke.r) * .105h * tint;
                    #endif
                    color = lerp(color,stroke.rgb * shade * CostumeGradient(height),stroke.a * step(.01,stroke.r));
                    // UV2 row zero runs from the brow tips to the roots (1437-1622 mm).
                    // Tint only the ends, preserving opaque depth and the existing fade pass.
                    #if defined(_PORTRAIT)
                        half tip = strand * (1 - smoothstep(.047h,.122h,i.strandUV.y));
                        half3 warmTip = half3(1.0h,.57h,.52h) * shade * CostumeGradient(height);
                        color = lerp(color,warmTip,tip * stroke.a * lerp(.11h,.085h,cool));
                    #endif
                    // Follow painted highlights. Keep the night tint and the ear and scalp tiles intact.
                    half gloss = smoothstep(.395h,.725h,stroke.g);
                    half3 lift = lerp(half3(1.132h,1.178h,1.211h),half3(1.30h,1.365h,1.416h),gloss);
                    color *= lerp(half3(1,1,1),lift,strand * stroke.a * (1-.83h*cool));
                }
                // Balance Horora's painted pink separately from the room and the uniform.
                // Keep most of the blue ambient tint under the hospital exposure.
                half warmth = lerp(1.0h,.26h,cool);
                half pink = smoothstep(.045h,.19h,base.r - base.g) * smoothstep(.008h,.055h,base.b - base.g);
                half crown = step(.75, i.strandUV.x) * step(.5, i.strandUV.y);
                half hairMask = max(strand, pink * smoothstep(.88h,1.16h,height));
                #if defined(_PORTRAIT)
                    hairMask = max(hairMask, step(.78h,i.uv.y) * (1 - step(.33h,i.uv.x)));
                    half skinMask = (1 - hairMask) * smoothstep(.05h,.38h,base.r);
                    color *= 1 + half3(.87h,.46h,.35h) * (skinMask * warmth);
                #endif
                #ifndef _PORTRAIT
                    #ifdef _TAILOR
                        // The two loose arcs above the ties have paint but no strand tile.
                        half rear = step(.005h, i.paint) * (1 - step(.001, i.strandUV.x));
                    #else
                        half nape = pink * step(.84, i.uv.x) * step(.32,i.uv.y) * step(i.uv.y,.5);
                        half rear = max(crown,max(twinTail,nape));
                    #endif
                    hairMask = max(hairMask,rear);
                #endif
                half shine = smoothstep(.225h,.54h,color.g);
                half3 roseGain = lerp(half3(.83h,.15h,.22h),half3(1.24h,.46h,.44h),shine);
                color *= 1 + roseGain * (hairMask * warmth);
                #ifndef _PORTRAIT
                    if (rear > 0) {
                        // Match rose midtones to the bangs. Preserve painted grooves and
                        // let the lightest texels approach pale pink together.
                        half dark = 1 - smoothstep(.025h,.26h,color.g);
                        half gloss = smoothstep(.235h,.525h,color.g);
                        half3 rose = color * half3(1.111h,1.25h,1.272h);
                        rose += color.r * half3(.142h,.087h,.107h) * dark;
                        rose = lerp(rose,half3(1.27h,.565h,.70h),.57h*gloss);
                        color = lerp(color,rose,rear * lerp(1.0h,.34h,cool));
                        #ifndef _TAILOR
                            // The crown projection ends beneath the fringe. Feather
                            // the sky fill before it meets the separate bang atlas.
                            half crownFade = 1 - smoothstep(.812h,.894h,i.strandUV.y);
                            half sky = smoothstep(-.19h,.96h,n.y);
                            half top = sky * (crown*crownFade + .74h*twinTail);
                            // Tint cool midtones and soften the pale painted streaks
                            // without lifting the underside of either ponytail.
                            half3 blush = color * half3(1.43h,1.14h,1.06h);
                            blush.gb = lerp(blush.gb,blush.r * half2(.237h,.40h),.47h);
                            color = lerp(color,blush,top * lerp(.13h,1.0h,cool));
                        #endif
                    }
                #endif
                // The crown tile spans both the portrait and body materials.
                // Share one pigment across the join and the overlapping fringe
                // roots, retaining the painted light and dark strands in red.
                half crownWeight = max(crown,strand * smoothstep(.29h,.455h,i.strandUV.y)) * (1 - i.detail.b);
                crownWeight = max(crownWeight,crown * smoothstep(.736h,.836h,i.strandUV.y));
                half2 rootTint = lerp(half2(.25h,.324h),half2(.267h,.399h),cool);
                half value = lerp(color.r,lerp(1.34h,1.045h,cool),.28h);
                color = lerp(color,value * half3(1,rootTint),crownWeight * .96h);
                #if !defined(_TAILOR) && !defined(_PORTRAIT)
                    // Project the adjoining atlas strips onto the neck's U axis.
                    // The two sides are unwrapped in different directions, and
                    // the left shoulder turns onto a third island at the collar.
                    float2 uv = i.uv;
                    float2 border = min(uv - float2(.352,.874),float2(.486,.997) - uv);
                    half island = smoothstep(0,.014,min(border.x,border.y));
                    half left = CollarStrip(uv, float2(.792,.594), float2(.051,.021));
                    half right = CollarStrip(uv, float2(.48,.4), float2(.038,.032));
                    half shoulder = CollarStrip(uv, float2(.301,.69), float2(.018,.014));
                    float neckU = lerp(uv.x, .4 - (uv.x-.80) - .63*(uv.y-.59), left);
                    neckU = lerp(neckU, .386 + .16*(uv.x-.47) - .66*(uv.y-.397), right);
                    neckU = lerp(neckU, .43 + .5*(uv.x-.295) + .85*(uv.y-.687), shoulder);
                    half strips = max(shoulder,max(left,right));
                    island = max(island,strips);
                    half neck = island * smoothstep(.09h,.205h,base.r-base.b) * (1-hairMask);
                    // Keep the toon terminator off the tiny facets under the collar.
                    half3 fill = base * LightRamp(ROW_SKIN,.73,cool).rgb * CostumeGradient(height);
                    color = lerp(color,fill,.82h * neck);
                    half chest = 1 - smoothstep(.40,.456,neckU);
                    half3 bounce = lerp(half3(.135h,.058h,.052h),half3(.297h,.160h,.143h),chest);
                    color += (color * half3(.54h,.215h,.19h) + bounce) * (neck * warmth);
                #endif
                #ifndef _TAILOR
                    // The underside of the jaw, neck and nape meet across three
                    // atlas islands. Share a soft shadow under the hair and chin.
                    #ifdef _PORTRAIT
                        half jawEdge = smoothstep(.76h,1.02h,length(face));
                        half underChin = jawEdge * smoothstep(.16h,.36h,face.y)
                                       * (1 - smoothstep(.29h,.65h,base.g));
                        half join = underChin * (1 - smoothstep(1.34,1.4,max(abs(face.x),face.y)));
                    #else
                        float2 bounds = min(uv - float2(.36,.858),float2(.508,.995) - uv);
                        half neckUV = smoothstep(0,.009,min(bounds.x,bounds.y));
                        half highNeck = max(smoothstep(.425,.453,uv.x),1 - smoothstep(.89,.919,uv.y));
                        neckUV = max(neckUV,strips);
                        highNeck = lerp(highNeck,smoothstep(.425,.453,neckU),strips);
                        float2 roots = (uv - float2(.946,.433)) * float2(47,64);
                        half atRoots = 1 - smoothstep(.59,1.0,dot(roots,roots));
                        // A sliver below the right ear folds onto the ear island.
                        float2 earBase = (uv - float2(.071,.034)) * float2(85,68);
                        half underEar = 1 - smoothstep(.42,1.0,dot(earBase,earBase));
                        // Feather through the painted hairline, not the polygon
                        // boundary where the scalp stops using the second UV set.
                        half join = max(max(neckUV * highNeck,atRoots),underEar) * smoothstep(.095h,.224h,base.g);
                    #endif
                    #if defined(_PORTRAIT)
                        // At the tip, UV longitude fans out from one point. Shade
                        // the underside by bind depth instead of that singularity.
                        if (i.roseUV.z > 1.5 && i.roseUV.x <= .001) {
                            half baseFit = smoothstep(.735h,.93h,face.y);
                            half jawFit = max(baseFit,saturate(-i.roseUV.w));
                            half depth = saturate(i.roseUV.z - 2);
                            half3 litChin = LightRamp(ROW_FACE,.94h,cool).rgb * half3(.92h,.508h,.445h);
                            litChin *= 1 + half3(.87h,.46h,.35h) * warmth;
                            color = lerp(color,litChin,jawFit * lerp(.68h,1.0h,baseFit));
                            join = lerp(join,depth,jawFit);
                        }
                    #endif
                    join *= smoothstep(.18h,.48h,base.r) * (1 - hairMask);
                    half3 shadowSkin = lerp(half3(.68h,.27h,.23h),half3(.48h,.165h,.165h),cool);
                    shadowSkin *= .95h + .16h * dot(n,PortraitKey());
                    color = lerp(color,shadowSkin,.98h * join);
                #endif
                #endif
                #if defined(_PORTRAIT) && !defined(_PONYEO)
                    // The two brow strips share row 380 of the face atlas.
                    // Keep the arch clear in the forehead gap and soften the ends over the bangs.
                    float brow = (i.uv.x * 992 - 13) / 53;
                    if (abs((1 - i.uv.y) * 1586 - 380) < .25 && brow >= -.001 && brow <= 1.001) {
                        half arch = smoothstep(.12h,.326h,brow) * (1 - smoothstep(.428h,.63h,brow));
                        half edge = 1 - smoothstep(.13h,.53h,abs(brow-.5));
                        half3 ink = lerp(half3(.923h,.279h,.34h),half3(.405h,.073h,.086h),arch);
                        ink *= 1 - .13h * edge;
                        color = ink * LightRamp(ROW_HAIR,.78,cool).rgb * lerp(1.0h,.86h,cool);
                    }
                #endif
                #endif
                #if !defined(_PONYEO) && !defined(_GARMENT)
                    // Fixed UVs follow the modeled locks. Keep the existing
                    // painted back and let the night lighting tint the hair.
                    // Fitted bangs use the negative UV4 range for a smooth cross-section shade.
                    if (i.roseUV.z < -.5 && i.roseUV.x > .001) {
                        half4 tuft = SAMPLE_TEXTURE2D(_RosePaint,sampler_StrandMap,i.roseUV.xy);
                        half roll = saturate(-1-i.roseUV.z);
                        half grazing = saturate(abs(dot(n,view)));
                        half keyLight = dot(n,PortraitKey());
                        half rim = 1-smoothstep(.02h,.84h,grazing);
                        half3 lightTint = lerp(half3(2.45h,1.15h,1.18h),half3(1.35h,1.01h,1.08h),cool);
                        half3 tint = tuft.rgb*lightTint*(1-half3(.21h,.40h,.31h)*roll);
                        color = lerp(color,tint,smoothstep(.08h,.74h,tuft.a)*lerp(.99h,.82h,cool));
                        // Restrict rose ink to the turned edges, tapering into the painted gloss.
                        half strength = 1 - smoothstep(.78h,.92h,i.roseUV.y);
                        half edgeShade = 1 - smoothstep(.035h,.52h,grazing);
                        half gloss = smoothstep(.19h,.54h,tuft.g) * cool;
                        half softKey = smoothstep(-.72h,.91h,keyLight);
                        half3 light = half3(.17h,.24h,.20h) * (softKey-.50h)
                                    + half3(.22h,.25h,.19h) * gloss;
                        half3 shade = half3(.21h,.38h,.31h) * (.54h*edgeShade+.65h*rim);
                        color *= 1 + (light - shade)*strength;
                    } else if (i.roseUV.x > .001 && i.roseUV.z > 0 && hairMask > .5h) {
                        half4 pigment = SAMPLE_TEXTURE2D(_RosePaint,sampler_StrandMap,i.roseUV.xy);
                        half light = smoothstep(-.06h,.55h,dot(n,view));
                        half3 day = pigment.rgb * half3(2.94h,1.54h,1.516h);
                        day *= lerp(half3(1,1,1),half3(1.06h,1.136h,1.128h),step(.60,i.roseUV.x));
                        half3 night = pigment.rgb * half3(1.56h,1.26h,1.28h);
                        color = lerp(color,lerp(day,night,cool),smoothstep(.025h,.15h,pigment.r) * pigment.a * lerp(.88h,.49h,cool) * light * i.roseUV.z);
                    }
                #endif
                #if !defined(_PONYEO) && !defined(_GARMENT)
                    // UV4.y is shared by the scalp and fitted locks in bind space.
                    half partBlend = smoothstep(.005h,.99h,i.roseUV.w) * max(crown,step(i.roseUV.z,-.5h));
                    // UV4.x continues the turned edge of each lock into the
                    // same combed pattern on the scalp, independently of UV4.y.
                    half ridge = i.roseUV.z < -.5h ? -1-i.roseUV.z : -i.roseUV.z/.48h;
                    half relief = (.39h-saturate(ridge)) * .29h;
                    half3 rootColor = lerp(half3(1.58h,.336h,.443h),half3(1.035h,.239h,.359h),cool);
                    rootColor *= 1 + half3(.72h,1.85h,1.32h)*relief;
                    color = lerp(color,rootColor,.94h*partBlend);
                    #if !defined(_PORTRAIT) && !defined(_TAILOR)
                        // The ponytails and scalp use different painted atlases. Share
                        // the rose undertone in cool light, retaining the curl highlights.
                        half lift = 1 - smoothstep(.055h,.39h,color.g);
                        half roseValue = color.r + .135h * lift;
                        half3 lockColor = half3(roseValue,lerp(color.g,roseValue*.234h,.55h*lift),lerp(color.b,roseValue*.369h,.51h*lift));
                        color = lerp(color,lockColor,twinTail * cool);
                        half keyLight = smoothstep(-.62h,.81h,dot(n,PortraitKey()));
                        half gloss = smoothstep(.28h,.57h,base.g) * cool;
                        color *= 1 + (half3(.22h,.31h,.25h)*(keyLight-.55h)
                                   + half3(.12h,.18h,.145h)*gloss) * twinTail;
                    #endif
                    color *= CombHair(i.flow,i.world,n,view,cool,partBlend);
                #endif
                color *= PortraitExposure(_BaseColor.rgb);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    half ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).directAmbientOcclusion;
                    #if !defined(_PONYEO) && !defined(_GARMENT)
                        // Intersecting lock roots share a single painted shadow.
                        ao = lerp(ao,1.0h,partBlend);
                        #if !defined(_PORTRAIT) && !defined(_TAILOR)
                            ao = lerp(ao,1.0h,.55h*twinTail);
                        #endif
                    #endif
                    color *= ao;
                #endif
                half fog = InitializeInputDataFog(float4(i.world,1), i.fog);
                return half4(MixFog(color,fog),1);
            }
            ENDHLSL
        }
        Pass {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment CharacterDepth
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            half CharacterDepth(Varyings input) : SV_Target {
                ClipPlayer(input.positionCS);
                return DepthOnlyFragment(input);
            }
            ENDHLSL
        }
        Pass {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment CharacterNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitDepthNormalsPass.hlsl"
            void CharacterNormals(Varyings input, out half4 normal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
                #endif
            ) {
                ClipPlayer(input.positionCS);
                #ifdef _WRITE_RENDERING_LAYERS
                    DepthNormalsFragment(input, normal, layers);
                #else
                    DepthNormalsFragment(input, normal);
                #endif
            }
            ENDHLSL
        }
        // The bedroom enables casting on the rig. Camera fading must not perforate its shadow.
        Pass {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}

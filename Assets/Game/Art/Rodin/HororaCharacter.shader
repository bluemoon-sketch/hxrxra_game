Shader "Horora/Character" {
    Properties {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _FaceMap("Face light thresholds", 2D) = "black" {}
        [NoScaleOffset] _StrandMap("Hair and ear detail (UV2)", 2D) = "black" {}
        [NoScaleOffset] _ActorLUT("Actor lighting", 2D) = "white" {}
        [Toggle(_PONYEO)] _Ponyeo("Ponyeo", Float) = 0
        [Toggle(_PORTRAIT)] _Portrait("Painted face", Float) = 0
        [Toggle(_TAILOR)] _Tailor("Tailor atlas", Float) = 0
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
            #pragma shader_feature_local_fragment _ _PORTRAIT _TAILOR
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_StrandMap);
            SAMPLER(sampler_StrandMap);
            struct CharacterData {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half paint : TEXCOORD3;
                half fog : TEXCOORD4;
                half3 detail : TEXCOORD5;
                float2 strandUV : TEXCOORD6;
            };
            CharacterData CharacterVertex(float3 p:POSITION, float3 normal:NORMAL, float2 uv:TEXCOORD0, float2 strandUV:TEXCOORD1, half4 paint:COLOR) {
                CharacterData o;
                o.world = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.paint = 1 - paint.a;
                o.detail = paint.rgb;
                o.strandUV = strandUV;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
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

            half4 CharacterForward(CharacterData i) : SV_Target {
                ClipPlayer(i.positionCS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 n = normalize(i.normal);
                n *= dot(n,view)<0 ? -1 : 1;
                half3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half cool = 1-smoothstep(.14,.67,_BaseColor.g);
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
                    #endif
                    half3 color = PortraitFace(base,i.world,n,view,face,cool);
                    #ifndef _PONYEO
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
                    // Keep the rim soft as the lock turns away from the eye.
                    half graze = saturate(dot(n,view));
                    half contour = .44h * (1-smoothstep(.04,.46,graze)) + .17h * (1-smoothstep(.02,.22,graze));
                    shade *= 1 - strand * contour;
                    color = lerp(color,stroke.rgb * shade * CostumeGradient(height),stroke.a * step(.01,stroke.r));
                }
                #endif
                color *= PortraitExposure(_BaseColor.rgb);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    color *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).directAmbientOcclusion;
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

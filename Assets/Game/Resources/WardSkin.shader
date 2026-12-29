Shader "Hidden/Horora/WardSkin" {
    Properties {
        [MainTexture] _BaseMap("Skin",2D)="white"{}
        [MainColor] _BaseColor("Tint", Color)=(1,1,1,1)
        [NoScaleOffset] _FaceMap("Face light thresholds",2D)="black"{}
        [NoScaleOffset] _ActorLUT("Actor lighting",2D)="white"{}
        [Normal] _BumpMap("Normal Map", 2D)="bump"{}
        _BumpScale("Normal Strength", Float)=1
        _DetailMask("Detail Mask", 2D)="white"{}
        _DetailAlbedoMap("Detail Albedo", 2D)="linearGrey"{}
        [Normal] _DetailNormalMap("Detail Normal", 2D)="bump"{}
        _DetailNormalMapScale("Detail Normal Strength", Float)=1
        _EmissionMap("Emission",2D)="white"{}
        _EmissionColor("Emission",Color)=(0,0,0,1)
        _Smoothness("Smoothness", Float)=.185
        _Metallic("Metallic", Float)=0
        _Cull("Cull", Float)=0
        [HideInInspector] _WardFade("Retreat fade", Range(0,1))=0
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Cull [_Cull]
        HLSLINCLUDE
        #include "WardClip.hlsl"
        #include "OxygenBurn.hlsl"
        #include "Suhyeon/Serum.hlsl"
        ENDHLSL
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma shader_feature_local _ _MATRON_FABRIC _PETAL_HAIR _PETAL_COTTON _CRAWLER_DETAIL _WARD_PATIENT _SURGEON_DETAIL
            #pragma vertex SkinVertex
            #pragma fragment SkinFragment
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local _ _DETAIL_MULX2
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #define _EMISSION 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "../Art/ActorToon.hlsl"
            #include "SpiderEyes.hlsl"
            #if defined(_CRAWLER_DETAIL)
                #include "CrawlerFace.hlsl"
            #endif
            float4 _WardHit;
            float4 _DrainPulse;
            float _SurgeonEyeGain;
            float _PetalEyes;
            float4x4 _PetalHead;

            half4 WardRamp(half3 n, half3 direction, half4 face, half cool) {
                half light=.5+.5*dot(n,direction);
                half4 ramp=LightRamp(ROW_WARD,light,cool);
                if(face.a>.003) {
                    half side=-TransformWorldToViewDir(direction).x;
                    half key=FaceLight(face,side,.14+.55*light);
                    half4 portrait=LightRamp(ROW_PATIENT,.73*key+.27*light,cool);
                    ramp=lerp(ramp,portrait,face.a*.82);
                }
                return ramp;
            }

            half3 WardLight(Light lamp, InputData data, SurfaceData skin, half4 face) {
                #ifdef _LIGHT_LAYERS
                    if(!IsMatchingLightLayer(lamp.layerMask,GetMeshRenderingLayer()))return 0;
                #endif
                half attenuation=lamp.distanceAttenuation*lamp.shadowAttenuation;
                half cool=saturate(.65+(lamp.color.b-lamp.color.r)/max(.01,lamp.color.b+lamp.color.r));
                half4 ramp=WardRamp(data.normalWS,lamp.direction,face,cool);
                half3 h=SafeNormalize(data.viewDirectionWS+lamp.direction);
                half gloss=saturate(skin.smoothness);
                #if defined(_PETAL_HAIR)
                    // Reflect a narrow band across the fibres; break up the band
                    // with a second, warmer and more diffuse reflection.
                    float3 strand=data.tangentToWorld[0];
                    float d=dot(strand,h);
                    float shift=(gloss-.34)*.26;
                    float key=d-.025+shift;
                    float bounce=d+.175+.5*shift;
                    half visible=saturate(dot(data.normalWS,lamp.direction)*1.15+.08);
                    half3 sheen=half3(.94,.94,1)*exp2(-49*key*key)+half3(.35,.29,.27)*exp2(-27*bounce*bounce);
                    return (skin.albedo*ramp.rgb+visible*sheen*(.0019+.086*gloss*gloss))*lamp.color*attenuation;
                #else
                half spec=smoothstep(.936+.049*gloss,.968+.028*gloss,dot(data.normalWS,h));
                #if defined(_WARD_PATIENT)
                    // A diffuse, low sheen on hair instead of the hard plastic ramp.
                    spec=.13*pow(saturate(dot(data.normalWS,h)),26);
                #endif
                #if defined(_MATRON_FABRIC) || defined(_SURGEON_DETAIL)
                    // Soft highlights on gauze and skin, narrow ones on rubber.
                    spec=lerp(.12*pow(saturate(dot(data.normalWS,h)),32),pow(saturate(dot(data.normalWS,h)),55),smoothstep(.06,.29,gloss));
                #endif
                #if defined(_PETAL_COTTON)
                    spec*=lerp(.05,1,smoothstep(.04,.11,gloss));
                #endif
                half3 shine=lerp(half3(.79,.91,1),skin.albedo,skin.metallic);
                half3 lit=skin.albedo*ramp.rgb+shine*spec*ramp.a*(.032+.31*gloss*gloss);
                return lit*lamp.color*attenuation;
                #endif
            }

            half3 WardLighting(InputData inputData, SurfaceData skin, half4 face) {
                half4 mask=CalculateShadowMask(inputData);
                AmbientOcclusionFactor ao=CreateAmbientOcclusionFactor(inputData,skin);
                Light main=GetMainLight(inputData,mask,ao);
                MixRealtimeAndBakedGI(main,inputData.normalWS,inputData.bakedGI);
                half3 light=WardLight(main,inputData,skin,face);
                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_CLUSTER_LIGHT_LOOP
                        [loop] for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);++lightIndex){
                            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                            light+=WardLight(GetAdditionalLight(lightIndex,inputData,mask,ao),inputData,skin,face);
                        }
                    #endif
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        light+=WardLight(GetAdditionalLight(lightIndex,inputData,mask,ao),inputData,skin,face);
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    light+=inputData.vertexLighting*skin.albedo;
                #endif
                // Local fill falls away down the corridor. Keep torch shadows and
                // authored emission independent from the portrait light.
                float depth=-TransformWorldToView(inputData.positionWS).z;
                half3 fill=WardRamp(inputData.normalWS,PortraitKey(),face,1).rgb;
                fill*=half3(.12,.145,.20)*(1-smoothstep(3,12,depth));
                half3 ambient=(inputData.bakedGI+fill)*skin.albedo*ao.indirectAmbientOcclusion;
                // Compress the brightest part of the flashlight cone without
                // desaturating fabric or limiting hit and burn effects.
                half peak=max(light.r,max(light.g,light.b));
                return ambient+light/(1+.78*max(0,peak-.5))+skin.emission;
            }

            #if defined(_MATRON_FABRIC) || defined(_PETAL_HAIR) || defined(_PETAL_COTTON) || defined(_CRAWLER_DETAIL) || defined(_WARD_PATIENT) || defined(_SURGEON_DETAIL)
            #include "WardFabric.hlsl"
            #ifdef _WARD_PATIENT
                #include "WardPatientDetail.hlsl"
            #elif defined(_SURGEON_DETAIL)
                #include "SurgeonDetail.hlsl"
            #endif
            Varyings SkinVertex(Attributes input, float3 scan:TEXCOORD3, out float3 bind:TEXCOORD11) {
                bind=scan;
                return LitPassVertex(input);
            }
            half4 SkinFragment(Varyings i, float3 bind:TEXCOORD11):SV_Target {
            #else
            Varyings SkinVertex(Attributes input) { return LitPassVertex(input); }
            half4 SkinFragment(Varyings i):SV_Target {
            #endif
                WardClip(i.positionWS);
                float peel=1;
                [branch] if(_Serum.w>0)peel=SerumEdge(i.positionWS);
                float edge=1;
                if(_BurnAge>0)edge=BurnMask(TransformWorldToObject(i.positionWS));
                SurfaceData skin;
                InitializeStandardLitSurfaceData(i.uv,skin);
                #if defined(_MATRON_FABRIC)
                    MatronFabric(bind,skin);
                #elif defined(_CRAWLER_DETAIL)
                    CrawlerSurface(bind,skin);
                #elif defined(_WARD_PATIENT)
                    WardPatientSurface(bind,skin);
                #elif defined(_SURGEON_DETAIL)
                    SurgeonSurface(bind,i.uv,skin.albedo,skin.smoothness,skin.metallic);
                    if(i.uv.x>1) skin.normalTS=half3(0,0,1);
                #elif defined(_PETAL_HAIR)
                    float3 hairFlow=PetalHair(bind,i.positionWS,skin);
                #elif defined(_PETAL_COTTON)
                    PetalCotton(bind,skin);
                #endif
                InputData data;
                InitializeInputData(i,skin.normalTS,data);
                #if defined(_PETAL_HAIR)
                    data.tangentToWorld[0]=hairFlow;
                #endif
                float3 meshNormal=normalize(i.normalWS);
                float facing=dot(meshNormal,data.viewDirectionWS);
                // Keep a little surface relief without breaking up the shadow planes.
                data.normalWS=normalize(lerp(meshNormal,data.normalWS,.28))*(facing<0?-1:1);
                InitializeBakedGIData(i,data);
                half4 face=SAMPLE_TEXTURE2D(_FaceMap,sampler_FaceMap,i.uv);
                half3 lit=WardLighting(data,skin,face);
                [branch] if(_SpiderEyes>0) lit=SpiderEyes(lit,skin.albedo,i.positionWS,data.viewDirectionWS);
                #if defined(_CRAWLER_DETAIL)
                    lit=CrawlerFeatures(lit,bind,facing);
                #elif defined(_WARD_PATIENT)
                    lit=WardPatientFace(lit,bind,facing);
                #elif defined(_SURGEON_DETAIL)
                    [branch] if(i.uv.x>=11 && i.uv.x<14)
                        lit=SurgeonSteel(lit,bind,i.uv,data.normalWS,data.viewDirectionWS);
                    lit+=SurgeonEyes(bind)*(1+_SurgeonEyeGain);
                #endif
                lit*=CostumeGradient(i.positionWS.y-GetObjectToWorldMatrix()._m13);
                #if defined(_CRAWLER_DETAIL)
                    half contour=bind.x>1.5?.35:.91;
                #elif defined(_PETAL_HAIR)
                    const half contour=.48;
                #elif defined(_PETAL_COTTON)
                    half contour=bind.y==0?.91:.52;
                #else
                    const half contour=.91;
                #endif
                half4 color=half4(MixFog(InkContour(lit,facing,contour),data.fogCoord),1);
                if(_PetalEyes!=0){
                    float3 h=mul(_PetalHead,float4(i.positionWS,1)).xyz;
                    float2 d=float2(abs(h.x)-.0345,h.y-.100);
                    float front=smoothstep(.047,.069,h.z);
                    if(_PetalEyes>0){
                        float2 p=d/float2(.009,.006);
                        float core=exp2(-dot(p,p));
                        float halo=exp2(-dot(p,p)*.18);
                        color.rgb+=front*_PetalEyes*(half3(5.1,.32,.18)*core+half3(1.65,.002,.002)*halo);
                    }else{
                        // Follow the lid line across the eye / face material boundary.
                        float2 lid=float2(d.x-.001,d.y-.09*d.x)/float2(.0188,.0075);
                        float edge=lid.y + .12*lid.x*lid.x;
                        float opening=abs(edge)+.82*lid.x*lid.x;
                        color.rgb*=1-smoothstep(.045,.060,h.z)*(1-smoothstep(.87,1.18,opening));
                        // The folded lining shares the face material. Suppress specular
                        // highlights only on the dark interior as the jaw opens.
                        if(abs(h.x)<.033 && h.y<.052 && h.y>-.01 && h.z>.035)
                            color.rgb*=smoothstep(.033,.075,skin.albedo.r);
                    }
                }
                if(_DrainPulse.w>0){
                    float3 diff=i.positionWS-_DrainPulse.xyz;
                    float flow=_DrainPulse.w*(1-smoothstep(.002,.016,dot(diff,diff)));
                    color.rgb=lerp(color.rgb,color.rgb*half3(.65,.06,.035)+half3(.067,.001,.001),flow);
                }
                float remaining=_WardHit.w-_Time.y;
                if(remaining>0){
                    float heat=saturate(remaining*7.4);
                    float3 offset=i.positionWS-_WardHit.xyz;
                    float spot=exp2(-9.0*dot(offset,offset));
                    color.rgb+=.55*heat*heat*(half3(.91,.047,.015)*spot
                        +half3(1,.55,.22)*spot*spot*heat);
                }
                if(_BurnAge>0){
                    // Scorch, brittle charcoal and finally a thin, uneven incandescent rim.
                    float3 p=TransformWorldToObject(i.positionWS);
                    float fleck=BurnNoise(p*74);
                    float heat=1-smoothstep(0,.034+.032*fleck,edge);
                    float soot=1-smoothstep(.042,.165,edge);
                    color.rgb*=lerp(1,.08+.12*fleck,soot);
                    color.rgb+=soot*half3(.018,.009,.006)*fleck;
                    color.rgb+=heat*(.18+fleck)*lerp(half3(.48,.042,.004),half3(2.8,.82,.12),heat*heat);
                }
                [branch] if(_Serum.w>0)color.rgb=SerumSkin(i.positionWS-_Serum.xyz,peel,facing,color.rgb);
                return color;
            }
            ENDHLSL
        }
        Pass {
            Tags {"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SkinNormalsVertex
            #pragma fragment SkinNormals
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local _ _DETAIL_MULX2
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            // Keep the SSAO prepass aligned with partitions, retreats and burn-away.
            Varyings SkinNormalsVertex(Attributes input, out float3 world:TEXCOORD6) {
                world=TransformObjectToWorld(input.positionOS.xyz);
                return DepthNormalsVertex(input);
            }
            half4 SkinNormals(Varyings input, float3 world:TEXCOORD6):SV_Target {
                WardClip(world);
                [branch] if(_Serum.w>0)SerumEdge(world);
                if(_BurnAge>0)BurnMask(TransformWorldToObject(world));
                half4 normal;
                DepthNormalsFragment(input,normal);
                return normal;
            }
            ENDHLSL
        }
        Pass {
            Tags {"LightMode"="ShadowCaster"}
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Mask
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            struct ShadowData {float4 cs:SV_POSITION; float3 ws:TEXCOORD0;};
            ShadowData Cast(Attributes a) {
                ShadowData v;
                v.cs=GetShadowPositionHClip(a);
                v.ws=TransformObjectToWorld(a.positionOS.xyz);
                return v;
            }
            half4 Mask(ShadowData i):SV_Target {WardClip(i.ws);if(_Serum.w>0)SerumEdge(i.ws);if(_BurnAge>0)BurnMask(TransformWorldToObject(i.ws));return 0;}
            ENDHLSL
        }
        Pass {
            Tags {"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct DepthData {float4 cs:SV_POSITION; float3 ws:TEXCOORD0;};
            DepthData DepthVert(float3 p:POSITION) {
                DepthData v;
                v.ws=TransformObjectToWorld(p);
                v.cs=TransformWorldToHClip(v.ws);
                return v;
            }
            float DepthFrag(DepthData i):SV_Target {WardClip(i.ws);if(_Serum.w>0)SerumEdge(i.ws);if(_BurnAge>0)BurnMask(TransformWorldToObject(i.ws));return i.cs.z;}
            ENDHLSL
        }
    }
}

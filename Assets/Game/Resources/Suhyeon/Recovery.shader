Shader "Hidden/Horora/Suhyeon" {
    Properties {
        [MainTexture] _BaseMap("Base",2D)="white"{}
        _Ink("Portrait",2D)="white"{}
        _ClosedPortrait("Closed eyes",2D)="white"{}
        _EyesOpen("Eyelids",Range(0,1))=0
        [NoScaleOffset] _ActorLUT("Actor lighting",2D)="white"{}
        _RampRow("Actor light row",Float)=-1
        _Afterglow("Serum glow",Float)=0
        _Plunger("Syringe stroke",Range(0,1))=0
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Art/ActorToon.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Ink); SAMPLER(sampler_Ink);
            TEXTURE2D(_ClosedPortrait); SAMPLER(sampler_ClosedPortrait);
            CBUFFER_START(UnityPerMaterial)
                half _RampRow;
                half _EyesOpen;
                half _Afterglow;
                half _Plunger;
            CBUFFER_END
            struct Input {
                float3 pos:POSITION;
                float3 norm:NORMAL;
                float2 uv:TEXCOORD0;
                float2 ink:TEXCOORD1;
                float4 color:COLOR;
            };
            struct Output {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float4 uv:TEXCOORD2;
                half3 paint:TEXCOORD3;
            };
            Output Vert(Input i){
                Output o;
                // Compress only the exposed shaft, retaining the thumb rest and fixed needle.
                if(_RampRow<0)i.pos.z+=.333*_Plunger*saturate((-.56-i.pos.z)/.36);
                o.world=TransformObjectToWorld(i.pos);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.norm);
                o.uv=float4(i.uv,i.ink);
                o.paint=i.color.rgb;
                return o;
            }
            half4 Frag(Output i):SV_Target{
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb;
                half3 albedo=base;
                if(_RampRow==ROW_FACE){
                    half3 ink=SAMPLE_TEXTURE2D(_Ink,sampler_Ink,i.uv.zw).rgb;
                    // Slide the lid over the iris. Keep the pupil and sclera fixed during a blink.
                    float2 q=abs(i.uv.zw-float2(.50,.56));
                    float mask=(1-smoothstep(.042,.062,q.y))*(1-smoothstep(.207,.231,q.x));
                    float edge=saturate(abs(q.x-.116)/.078);
                    float lift=.034*_EyesOpen*(1-.86*edge*edge);
                    float2 lidUV=i.uv.zw-float2(0,lift);
                    half3 lid=SAMPLE_TEXTURE2D(_ClosedPortrait,sampler_ClosedPortrait,lidUV).rgb;
                    float cover=smoothstep(.528,.537,lidUV.y-.009*edge*edge);
                    cover=lerp(1,cover,smoothstep(.01,.22,_EyesOpen));
                    ink=lerp(ink,lid,mask*cover*(1-smoothstep(.74,1,_EyesOpen)));
                    albedo=lerp(base,ink,i.paint.r);
                }
                half3 normal=normalize(i.n);
                half facing=dot(normal,GetWorldSpaceNormalizeViewDir(i.world));
                half key=dot(normal,PortraitKey());
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                half3 radiance=0;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                    float wrap=smoothstep(-.48,.34,dot(normal,lamp.direction));
                    radiance+=lamp.color*lamp.distanceAttenuation*lamp.shadowAttenuation*lerp(.37,1,wrap);
                LIGHT_LOOP_END
                half3 light=half3(.038,.042,.056)+radiance/(.54+radiance);
                if(_RampRow>=0){
                    half cool=1-smoothstep(.08,.52,light.r-light.b);
                    half direct=.60+.34*key;
                    half3 shade=LightRamp(_RampRow,direct,cool).rgb;
                    if(_RampRow==ROW_CLOTH){
                        // Bind height keeps the same shading as the wearer sits up.
                        // R = baked fold occlusion, G = ribbing, B = cord tips.
                        float height=i.uv.w;
                        half sleeve=smoothstep(.15,.195,i.uv.z);
                        half fold=saturate(i.paint.r);
                        half ribs=saturate(i.paint.g);
                        half tip=saturate(i.paint.b);
                        half3 fabric=lerp(albedo,half3(.29,.26,.24),tip);
                        fabric*=1-.42*fold-.145*ribs;
                        // Keep dark denim readable outside the flashlight cone.
                        half denim=smoothstep(.14,.22,height)*(1-smoothstep(.04,.12,base.b));
                        fabric+=half3(.014,.017,.026)*denim;
                        // Soften only the narrow light bands that break up on a bent arm.
                        half3 softShade=(LightRamp(ROW_CLOTH,direct-.048,cool).rgb+
                                         LightRamp(ROW_CLOTH,direct+.048,cool).rgb)*.5;
                        shade=lerp(shade,softShade,.40+.20*sleeve);
                        shade=lerp(shade,LightRamp(ROW_CLOTH,.68,cool).rgb,.25+.22*fold);
                        albedo=InkContour(fabric*shade,facing,.46-.24*fold)*CostumeGradient(height);
                        albedo+=tip*.21*pow(saturate(key),12);
                    }else{
                        // Retain the portrait's painted shadows and the highlights in the hair.
                        half amount=_RampRow==ROW_FACE ? .22 : .48;
                        albedo*=lerp(1,shade,amount);
                    }
                }
                if(_RampRow<0){
                    half edge=pow(1-saturate(abs(facing)),3);
                    half stripe=pow(saturate(1-abs(facing-.84)),22);
                    half polished=smoothstep(.015,.13,albedo.g);
                    albedo+=polished*half3(.78,.93,1)*(.4*edge+.36*stripe);
                }
                half rim=1-saturate(facing);
                half3 glow=half3(1,.61,.29)*_Afterglow*(rim*rim+.18+_Afterglow*.72);
                return half4(albedo*light+glow,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}

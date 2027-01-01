Shader "Hidden/Horora/Suhyeon" {
    Properties {
        [MainTexture] _BaseMap("Base",2D)="white"{}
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
                // UV2 stores bind-space face coordinates, so the lids follow head motion.
                if(_RampRow==ROW_FACE && _EyesOpen<1){
                    float2 p=float2(abs(i.uv.z-.5)-.043,i.uv.w-.464);
                    float x=p.x/.026;
                    float mask=1-smoothstep(.94,1.35,length(float2(x,p.y/.014)));
                    float lid=p.y+.006-.004*x*x-.019*_EyesOpen*(1-.75*x*x);
                    float cover=lerp(1,smoothstep(-.002,.001,lid),smoothstep(0,.33,_EyesOpen));
                    float lash=(1-smoothstep(.0006,.0019,abs(lid)))*(1-smoothstep(.82,1,abs(x)));
                    half3 skin=lerp(half3(1,.70,.62),half3(.92,.54,.46),saturate(abs(x)*.65+.23));
                    albedo=lerp(base,lerp(skin,half3(.047,.013,.009),lash),
                        mask*max(lash,cover)*(1-smoothstep(.77,1,_EyesOpen)));
                }
                if(_RampRow==ROW_HAIR && i.paint.r<.95)albedo=i.paint;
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
                        // UV2.y is the normalized height of the gown in bind pose.
                        half3 softShade=(LightRamp(ROW_CLOTH,direct-.048,cool).rgb+
                                         LightRamp(ROW_CLOTH,direct+.048,cool).rgb)*.5;
                        albedo=InkContour(albedo*lerp(shade,softShade,.5),facing,.28)*CostumeGradient(i.uv.w);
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

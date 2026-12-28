Shader "Hidden/Horora/Suhyeon" {
    Properties {
        [MainTexture] _BaseMap("Base",2D)="white"{}
        _Ink("Portrait",2D)="white"{}
        _Face("Ink weight",Float)=0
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Ink); SAMPLER(sampler_Ink);
            CBUFFER_START(UnityPerMaterial)
                half _Face;
            CBUFFER_END
            struct Input {float3 pos:POSITION;float3 norm:NORMAL;float2 uv:TEXCOORD0;float2 ink:TEXCOORD1;float4 color:COLOR;};
            struct Output {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float4 uv:TEXCOORD2;float weight:TEXCOORD3;};
            Output Vert(Input i){
                Output o;
                o.world=TransformObjectToWorld(i.pos);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.norm);
                o.uv=float4(i.uv,i.ink);
                o.weight=i.color.r*_Face;
                return o;
            }
            half4 Frag(Output i):SV_Target{
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb;
                half3 ink=SAMPLE_TEXTURE2D(_Ink,sampler_Ink,i.uv.zw).rgb;
                half3 albedo=lerp(base,ink,i.weight);
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                half3 radiance=0;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                    float wrap=smoothstep(-.48,.34,dot(normalize(i.n),lamp.direction));
                    radiance+=lamp.color*lamp.distanceAttenuation*lamp.shadowAttenuation*lerp(.37,1,wrap);
                LIGHT_LOOP_END
                half3 light=half3(.038,.042,.056)+radiance/(.54+radiance);
                return half4(albedo*light,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}

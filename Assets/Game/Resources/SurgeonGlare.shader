Shader "Hospital/SurgeonGlare" {
    Properties {
        _BaseMap("Surgeon",2D)="white"{}
        _Reveal("Reveal",Range(0,1))=1
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Reveal;
            CBUFFER_END
            struct V {float4 clip:SV_POSITION;float3 bind:TEXCOORD0;float2 uv:TEXCOORD1;};
            V vert(float3 p:POSITION,float2 uv:TEXCOORD0,float3 bind:TEXCOORD3){
                V o;
                float3 w=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(w);
                o.bind=bind;
                o.uv=uv;
                return o;
            }
            #include "WardFabric.hlsl"
            #include "SurgeonDetail.hlsl"
            half4 frag(V i):SV_Target{
                half3 face=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half gloss=0, metal=0;
                SurgeonSurface(i.bind,i.uv,face,gloss,metal);
                return half4((face*half3(.18,.117,.1)+SurgeonEyes(i.bind))*_Reveal,1);
            }
            ENDHLSL
        }
    }
}

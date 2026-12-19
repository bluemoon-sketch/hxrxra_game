Shader "Horora/Spider Throat" {
    Properties {
        _MainTex ("Fangs",2D)="black" {}
        _Open ("Opening",Range(0,1))=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Open;
            CBUFFER_END
            struct Varyings {
                float4 pos:SV_POSITION;
                float3 throat:TEXCOORD0;
            };
            Varyings Vert(float3 p:POSITION,float3 throat:TEXCOORD2){
                Varyings o;
                o.pos=TransformObjectToHClip(p);
                o.throat=throat;
                return o;
            }
            half4 Frag(Varyings i):SV_Target{
                float2 p=i.throat.xy/lerp(float2(.055,.64),float2(1,1),_Open);
                float edge=length(p);
                float mask=smoothstep(.05,.65,i.throat.z)*(1-smoothstep(.83,1.12,edge))*smoothstep(.01,.26,_Open);
                clip(mask-.002);
                float2 uv=saturate(.5+p*float2(.41,.46));
                half3 lining=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                return half4(lining*half3(.69,.67,.65),mask);
            }
            ENDHLSL
        }
    }
}

Shader "Horora/DressingMirror" {
    Properties {
        [PerRendererData] _Reflection("Room",2D)="black"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Reflection);
            SAMPLER(sampler_Reflection);
            struct Output {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Output vert(float4 pos:POSITION,float2 uv:TEXCOORD0){
                Output o;
                o.position=TransformObjectToHClip(pos.xyz);
                o.uv=uv;
                return o;
            }
            half4 frag(Output i):SV_Target {
                half3 room=SAMPLE_TEXTURE2D(_Reflection,sampler_Reflection,i.uv).rgb;
                return half4(room*half3(.936,.957,.97)+half3(.006,.007,.009),1);
            }
            ENDHLSL
        }
    }
}

Shader "Horora/DressingMirror" {
    Properties {
        [PerRendererData] _Reflection("Room",2D)="black"{}
        [PerRendererData] _VerticalUV("Mirror height",Vector)=(1,0,0,0)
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
            float4 _VerticalUV;
            struct Output {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Output vert(float4 pos:POSITION,float2 uv:TEXCOORD0){
                Output o;
                o.position=TransformObjectToHClip(pos.xyz);
                o.uv=uv;
                o.uv.y=uv.y*_VerticalUV.x+_VerticalUV.y;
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

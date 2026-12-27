Shader "Hospital/WardTrace" {
    Properties {
        [PerRendererData] _MainTex ("Decal sheet", 2D) = "white" {}
        _Crop ("UV scale and offset", Vector) = (1,1,0,0)
        _Opacity ("Opacity", Range(0,1)) = 1
        _RedGain ("Red transmission", Float) = 1
    }
    SubShader {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        // Modulate the lit surface so a mark cannot glow in the dark.
        Blend DstColor Zero
        ColorMask RGB
        Cull Off
        ZWrite Off
        Offset -1, -1
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Crop;
                half _Opacity;
                half _RedGain;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0) {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target {
                half4 mark = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv * _Crop.xy + _Crop.zw);
                float2 edge = min(i.uv, 1 - i.uv);
                half fade = smoothstep(0, .085, min(edge.x, edge.y));
                // Retain the plaster grain and the red in the dried ink.
                half3 pigment = saturate(mark.rgb * 1.85h * half3(_RedGain,1,1));
                return half4(lerp(1.0h, pigment, mark.a * _Opacity * fade), 1);
            }
            ENDHLSL
        }
    }
}

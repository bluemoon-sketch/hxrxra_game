Shader "Ponyeo/PatientBand" {
    Properties {
        _Print ("Wristband", 2D) = "white" {}
        // Keep each patient's projection origin when Unity reloads the material.
        [HideInInspector] _Ankle ("Ankle position", Vector) = (0,0,0,0)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+2" }
        Pass {
            ZWrite Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Print);
            SAMPLER(sampler_Print);
            CBUFFER_START(UnityPerMaterial)
                float4 _Ankle;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 pos : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION) {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.pos = world - _Ankle.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target {
                float y = i.pos.y * 20 + i.pos.x * .6;
                clip(float2(.5 - abs(y), .11 - abs(i.pos.x)));
                float u = abs(i.pos.x) < .09 && i.pos.z < -.04 ? .5 + i.pos.x * 5.7 : .13;
                half3 ink = SAMPLE_TEXTURE2D(_Print, sampler_Print, float2(u, y+.5)).rgb;
                return half4(ink * (.28 + .49 * saturate(-i.pos.z * 8)), 1);
            }
            ENDHLSL
        }
    }
}

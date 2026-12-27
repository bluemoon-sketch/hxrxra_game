Shader "Hospital/Treatment Display"
{
    Properties
    {
        [MainTexture] _MainTex ("Screen", 2D) = "black" {}
        [ToggleUI] _Idle ("Pulse standby light", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+2" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Idle;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 panel : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                // The monitor, keyboard and tower share the DoctorPC mesh.
                // Project only onto its recessed LCD, in the FBX's local axes.
                float3 p = positionOS * 100.0;
                o.panel.xy = (p.xz - float2(-0.072, 0.2565)) / float2(0.510, 0.309) + 0.5;
                o.panel.z = p.y + 0.03735;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.panel.xy;
                clip(0.001 - abs(i.panel.z));
                clip(min(uv, 1.0 - uv));
                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float2 led = (uv - float2(0.036, 0.0385)) * float2(1.64, 1);
                float pulse = 0.5 + 0.5 * sin(_Time.y * 2.4);
                col += half3(0.04, 0.62, 0.46) * (_Idle * pulse * exp2(-3500.0 * dot(led, led)));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}

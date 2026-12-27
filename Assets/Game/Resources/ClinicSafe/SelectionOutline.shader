Shader "Hidden/Horora/ClinicSelection"
{
    Properties {
        _MainTex ("Selection", 2D) = "black" {}
        _MarkTex ("Door inscription", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        // The note is a single plane. Draw its silhouette just like the multi-part key.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment Fill
            float4x4 _ObjectToClip;
            float4x4 _ObjectToDesk;
            float4 Project(float4 vertex : POSITION) : SV_POSITION
            {
                float4 pos = mul(_ObjectToClip, vertex);
                float4 desk = mul(_ObjectToDesk, vertex);
                if (desk.w > 0)
                {
                    // The tower sits on a lower shelf beside the monitors.
                    // Clip at the two support heights without moving the screen silhouette.
                    float baseHeight = desk.x > .65 ? .665 : .78;
                    pos.z = pos.w - (desk.y - baseHeight) * .1;
                }
                return pos;
            }
            half4 Fill() : SV_Target { return 1; }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Outline
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half4 Outline(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = abs(_MainTex_TexelSize.xy) * (_MainTex_TexelSize.w / 720.0);
                half inside = tex2D(_MainTex, uv).r;
                half edge = 0, glow = 0;
                [unroll] for (int n = 0; n < 8; n++)
                {
                    float angle = n * (UNITY_PI / 4.0);
                    float2 d = float2(cos(angle), sin(angle)) * px;
                    edge = max(edge, tex2D(_MainTex, uv + d * 2.1).r);
                    glow += tex2D(_MainTex, uv + d * 4.8).r;
                }
                // Keep the writing and the enamel on the key untouched.
                return half4(1, .86, .54, (1 - inside) * saturate(edge + glow * .065));
            }
            ENDHLSL
        }

        // Erase the finished stroke and glow, without creating a rim around Horora.
        Pass
        {
            ColorMask A
            HLSLPROGRAM
            #pragma vertex PlayerVertex
            #pragma fragment ClearStroke
            #include "UnityCG.cginc"
            float4x4 _WorldToClip;
            float4 PlayerVertex(float4 vertex : POSITION) : SV_POSITION
            {
                return mul(_WorldToClip, mul(unity_ObjectToWorld, vertex));
            }
            half4 ClearStroke() : SV_Target { return 0; }
            ENDHLSL
        }

        // Only the painted strokes of the transparent door decal belong in the mask.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex MarkVertex
            #pragma fragment MarkAlpha
            float4x4 _ObjectToClip;
            sampler2D _MarkTex;
            struct MarkUV { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            MarkUV MarkVertex(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                MarkUV o;
                o.pos = mul(_ObjectToClip, vertex);
                o.uv = uv;
                return o;
            }
            half MarkAlpha(MarkUV i) : SV_Target
            {
                return smoothstep(.15, .48, tex2D(_MarkTex, i.uv).a);
            }
            ENDHLSL
        }

        // The sample atlas carries its own mask. Match the world selection rim at tube scale.
        Pass
        {
            Name "SampleOutline"
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment SampleOutline
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half4 SampleOutline(v2f_img i) : SV_Target
            {
                float2 px = abs(_MainTex_TexelSize.xy);
                half edge = 0, glow = 0;
                [unroll] for (int n = 0; n < 8; n++)
                {
                    float angle = n * (UNITY_PI / 4.0);
                    float2 d = float2(cos(angle), sin(angle)) * px;
                    edge = max(edge, tex2D(_MainTex, i.uv + d * 4).a);
                    glow += tex2D(_MainTex, i.uv + d * 8).a;
                }
                return half4(1, .86, .54, saturate(edge + glow * .065));
            }
            ENDHLSL
        }
    }
}

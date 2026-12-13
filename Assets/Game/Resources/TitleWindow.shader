Shader "Horora/Title Window" {
    Properties {
        _BaseMap ("Facade", 2D) = "white" {}
        _Light ("Room light", Range(0,1)) = 0
    }
    SubShader {
        Tags { "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Light;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 room : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };
            Varyings Vert(float4 p : POSITION,float2 uv : TEXCOORD0) {
                Varyings o;
                float3 world=TransformObjectToWorld(p.xyz);
                o.pos=TransformWorldToHClip(world);
                o.room=world-float3(-1.14,10.02,0);
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target {
                float2 d=abs(i.room.xy);
                clip(min(min(1.14-d.x,1.13-d.y),.4-i.room.z));
                // Only the recessed glass transmits the light. Let a little spill onto the reveal.
                float pane=smoothstep(.235,.289,i.room.z);
                float rim=saturate(1-max(d.x/1.14,d.y/1.12));
                float falloff=saturate(1-.39*d.x*d.x-.34*d.y*d.y);
                float dirt=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).g;
                float shade=.55+.45*smoothstep(-.68,.7,i.room.y);
                float light=pane*falloff*shade*(.79+1.4*dirt)+.12*rim;
                return half4(half3(.52,.67,.48)*light*_Light,0);
            }
            ENDHLSL
        }
    }
}

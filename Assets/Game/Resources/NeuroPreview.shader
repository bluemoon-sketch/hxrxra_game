Shader "Horora/NeuroPreview" {
    Properties { _Focus("Focus", Range(0,1)) = 0 }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest LEqual
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Focus;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; };
            Varyings vert(float3 pos:POSITION, float3 normal:NORMAL) {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 frag(Varyings i):SV_Target {
                half3 n=normalize(i.normal);
                half edge=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world))),2);
                half lit=saturate(dot(n,half3(.35,.86,-.36))*.5+.5);
                half ripple=.5+.5*sin(13*i.world.y-_Time.y*3);
                half3 tint=lerp(half3(.27,.53,.53),half3(.95,.75,.42),_Focus);
                return half4(tint*(.3+.65*lit+edge+.12*ripple),.23+.2*_Focus+.39*edge+.06*ripple);
            }
            ENDHLSL
        }
    }
}

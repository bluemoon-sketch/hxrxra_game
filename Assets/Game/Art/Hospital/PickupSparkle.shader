Shader "Horora/Pickup Sparkle" {
    Properties {
        [HDR] _Color("Glow", Color) = (4.0,2.8,1.3,1)
        _Speed("Pulse rate", Range(.1,3)) = .72
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Blend One One
        Cull Off ZWrite Off ZTest LEqual
        Pass {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Speed;
            CBUFFER_END
            struct Varyings {float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0;};
            Varyings vert(float3 position:POSITION,float2 uv:TEXCOORD0){
                Varyings o;
                float3 center=TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                float width=length(TransformObjectToWorldDir(float3(1,0,0),false));
                center.xy+=position.xy*width;
                o.positionCS=mul(UNITY_MATRIX_P,float4(center,1));
                o.uv=uv*2-1;
                return o;
            }
            half glint(float2 p,float t,float angle){
                float pulse=.5+.5*cos(6.283185*t);
                float s,c;
                sincos(angle+.35*sin(t*6.283185),s,c);
                p=abs(mul(float2x2(c,-s,s,c),p)) / (.44+.56*pulse);
                float2 rays=exp2(-float2(4.8,52)*p.x-float2(52,4.8)*p.y);
                float halo=exp2(-dot(p,p)*17);
                return (rays.x+rays.y+.31*halo)*(.16+.84*pulse*pulse);
            }
            half4 frag(Varyings i):SV_Target{
                float t=_Time.y*_Speed;
                float2 p=i.uv;
                p.y-=.06*sin(t*6.283185);
                half a=glint(p,t,0);
                a+=.7*glint((p-float2(.45,.32))*2.4,t+.37,.20);
                a+=.55*glint((p+float2(.43,.14))*3,t+.67,-.18);
                a*=1-smoothstep(.70,.99,length(p));
                return half4(_Color.rgb*a,0);
            }
            ENDHLSL
        }
    }
}

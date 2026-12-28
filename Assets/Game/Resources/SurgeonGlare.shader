Shader "Hospital/SurgeonGlare" {
    Properties {
        _BaseMap("Surgeon",2D)="white"{}
        _Reveal("Reveal",Range(0,1))=1
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _WorldToHead;
                float _Reveal;
            CBUFFER_END
            struct V {float4 clip:SV_POSITION;float3 head:TEXCOORD0;float2 uv:TEXCOORD1;};
            V vert(float3 p:POSITION,float2 uv:TEXCOORD0){
                V o;
                float3 w=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(w);
                o.head=mul(_WorldToHead,float4(w,1)).xyz;
                o.uv=uv;
                return o;
            }
            half3 ember(float3 p){
                // The surgeon's face is tilted in bind pose. Keep the light inside the sockets.
                float2 q=float2(p.x+.36*p.y,p.y-.36*p.x);
                float r=length(q*float2(82,146));
                float iris=1-smoothstep(.49,1.07,r);
                float glint=1-smoothstep(.08,.38,length(q*112+float2(.13,-.19)));
                float spill=exp(-length(q)*70);
                return (half3(1.9,.038,.009)*iris+half3(.86,.014,.006)*spill+
                    half3(1,.55,.34)*glint)*(1-smoothstep(.024,.062,abs(p.z)));
            }
            half4 frag(V i):SV_Target{
                half3 face=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float3 p=i.head;
                half3 eyes=ember(p-float3(.010,-.002,.175))+.86*ember(p-float3(-.096,-.051,.145));
                return half4((face*half3(.18,.117,.1)+eyes)*_Reveal,1);
            }
            ENDHLSL
        }
    }
}

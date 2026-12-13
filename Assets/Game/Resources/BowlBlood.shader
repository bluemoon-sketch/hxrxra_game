Shader "Horora/Bowl Blood" {
    Properties {
        _Surge ("Agitation", Range(0,1)) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Surge;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                half3 vertexLight : TEXCOORD3;
                float fog : TEXCOORD4;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL){
                Varyings o;
                o.local=p;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.vertexLight=VertexLighting(o.world,o.normal);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float2 p=i.local.xz;
                float clock=_Time.y;
                float2 bowl=p/float2(.21,.259);
                float edge=smoothstep(.69,1.02,length(bowl));
                // Fine ripples continue after the large waves have subsided.
                float2 flow=p+float2(.013,.009)*sin(p.yx*31+clock*.63);
                float2 ripple=sin(flow*71+flow.yx*32-clock*1.9)
                             +.46*sin(flow.yx*135-flow*41+clock*2.3);
                float2 slope=(.021+.025*_Surge)*ripple-.096*edge*bowl;
                float3 n=normalize(i.normal+TransformObjectToWorldDir(float3(slope.x,0,slope.y),false));
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float swirl=sin(37*flow.x+18*flow.y+.7*sin(flow.y*59-clock*.41)+clock*.36);
                float depth=saturate(.54+.18*swirl+.13*ripple.y-.52*edge);
                SurfaceData s=(SurfaceData)0;
                s.albedo=lerp(half3(.041,.0007,.0022),half3(.179,.003,.006),depth);
                s.smoothness=.765+.035*depth;
                s.occlusion=1-.46*edge;
                s.alpha=1;
                InputData d=(InputData)0;
                d.positionWS=i.world;
                d.normalWS=n;
                d.viewDirectionWS=v;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                d.bakedGI=SampleSH(n);
                d.vertexLighting=i.vertexLight;
                d.shadowMask=1;
                half3 c=UniversalFragmentPBR(d,s).rgb;
                // Keep the flashlight's specular peak below the pickup sparkle.
                c/=1+3.8*c.g;
                // The pale inner wall catches the light at the curved meniscus.
                float glint=pow(1-saturate(dot(v,n)),3);
                c+=half3(1,.76,.68)*glint*min(c.r*2,.16);
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
    }
}

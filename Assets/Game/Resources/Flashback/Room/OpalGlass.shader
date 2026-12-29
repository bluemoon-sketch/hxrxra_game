Shader "Horora/OpalGlass" {
    Properties {
        [MainTexture] _BaseMap ("Opal", 2D) = "white" {}
        [MainColor][HDR] _BaseColor ("Warmth", Color) = (1.15,.886,.7,1)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };
            Varyings vert(float4 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0){
                Varyings o;
                o.world=TransformObjectToWorld(position.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.uv=uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target {
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half facing=saturate(dot(n,v));
                half rim=1-facing;
                half3 milk=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // Shorter light paths at grazing angles and a shaded seat at the collar.
                half seat=smoothstep(-.89h,-.54h,n.y);
                half3 glow=_BaseColor.rgb*lerp(half3(1,1,1),milk,.32h);
                glow*=lerp(half3(.79h,.52h,.36h),half3(1,.99h,.95h),facing);
                glow*=lerp(.72h,1.0h,seat);
                half3 ray=reflect(-v,n);
                half soft=pow(saturate(dot(ray,normalize(half3(.54h,.77h,-.36h)))),12);
                half sheen=soft*.20h+rim*rim*rim*.18h;
                return half4(glow+sheen*half3(.83h,.95h,1),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
    }
}

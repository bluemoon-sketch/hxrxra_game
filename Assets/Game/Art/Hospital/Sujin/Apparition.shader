Shader "Horora/Sujin Apparition" {
    Properties {
        [MainTexture] _BaseMap ("Rodin Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Surface", 2D) = "bump" {}
        _Visibility ("Visibility", Range(0,1)) = 1
        _Glow ("Cold rim", Range(0,2)) = .37
        _FloorY ("Floor elevation", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
              float _Visibility, _Glow, _FloorY;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 uv : TEXCOORD4;
                float4 tangent : TEXCOORD5;
                float fog : TEXCOORD2;
                float height : TEXCOORD3;
            };
            Varyings Vert(float4 p : POSITION, float3 normal : NORMAL, float4 tangent : TANGENT, float2 uv : TEXCOORD0) {
                Varyings o;
                o.world=TransformObjectToWorld(p.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.uv=uv;
                o.tangent=float4(TransformObjectToWorldDir(tangent.xyz),tangent.w*GetOddNegativeScale());
                o.fog=ComputeFogFactor(o.pos.z);
                // The skinned renderer follows the hips. Fade relative to the floor.
                o.height=o.world.y-_FloorY;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target {
                float hash=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                float w=smoothstep(.03,.30,i.height);
                clip(_Visibility*lerp(.12,1.01,w)-hash-.0001);
                float3 n=normalize(i.normal);
                float3 t=normalize(i.tangent.xyz);
                half3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),.65);
                n=normalize(n*detail.z+t*detail.x+cross(n,t)*i.tangent.w*detail.y);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                n*=dot(n,v)<0?-1:1;
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float key=saturate(.55+.46*dot(n,normalize(float3(.6,.84,.52))));
                float rim=pow(1-saturate(dot(n,v)),3.2);
                float luminous=smoothstep(.84,.98,c.g);
                float grain=1+.011*sin(dot(i.world,float3(525,1300,80)))+.008*sin(i.world.y*1133);
                half3 tint=c*half3(.77,.94,1.06)*(.28+.84*key)*grain;
                tint+=half3(.32,.79,.88)*rim*_Glow*(.14+sqrt(c.g))*(1-w);
                tint+=half3(.28,.78,1)*luminous*.3;
                tint+=half3(.01,.043,.056)*(1-w);
                return half4(MixFog(tint,i.fog),1);
            }
            ENDHLSL
        }
    }
}

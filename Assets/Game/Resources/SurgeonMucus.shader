Shader "Ponyeo/SurgeonMucus" {
    Properties {
        [Normal] _BumpMap("Folds", 2D)="bump"{}
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            struct V {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 pos:TEXCOORD1;
                float3 normal:TEXCOORD2;
                float3 tangent:TEXCOORD3;
            };
            V vert(float3 p:POSITION,float3 n:NORMAL,float4 t:TANGENT,float2 uv:TEXCOORD0){
                V o;
                o.pos=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.pos);
                o.uv=uv;
                o.normal=TransformObjectToWorldNormal(n,false);
                o.tangent=TransformObjectToWorldDir(t.xyz,false);
                return o;
            }
            half4 frag(V i):SV_Target{
                if(i.uv.y>1.5){
                    // A thin clear core, a bright curved edge and a soft second reflection.
                    float x=i.uv.x*2-1;
                    float u=i.uv.y-2;
                    float band=x+.39+.23*sin(9*u);
                    float g=exp2(-15*band*band)*(.62+.35*sin(18*u))+.29*exp2(-26*(x-.74)*(x-.74));
                    return half4(half3(.24,.12,.108)+half3(.63,.73,.81)*g,
                        (.37+.48*g)*(1-smoothstep(.72,1,abs(x))));
                }
                float3 n=normalize(i.normal);
                float3 v=GetWorldSpaceNormalizeViewDir(i.pos);
                float2 flow=i.uv-float2(0,_Time.y*.053);
                float2 folds=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,flow)).xy;
                float3 t=normalize(i.tangent);
                n=normalize(n+.78*(folds.x*t+folds.y*cross(n,t)));
                // The surgical fill travels with the camera, just above the lens.
                float3 h=normalize(v+float3(0,.28,0));
                float gleam=pow(saturate(dot(n,h)),210);
                float edge=pow(1-saturate(dot(n,v)),3);
                float wet=saturate(-.15+4*folds.y+smoothstep(.8,.89,i.uv.y)*.38);
                float a=(gleam*.42+edge*.16)*wet*(1-smoothstep(.91,.98,i.uv.y));
                return half4(.72,.83,1,a);
            }
            ENDHLSL
        }
    }
}

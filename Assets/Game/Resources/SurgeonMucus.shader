Shader "Ponyeo/SurgeonMucus" {
    Properties {
        [Normal] _BumpMap("Folds", 2D)="bump"{}
        _Flow("Flow time and extension",Vector)=(0,0,0,0)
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Flow;
            CBUFFER_END
            // Angular harmonics close the seam. Slow, uneven rivulets swell at the folds.
            float film(float2 uv){
                float a=uv.x*6.2831853;
                float s=uv.y;
                float travel=s-.044*_Flow.x;
                float track=4*a+.64*sin(17*s+a)+.38*sin(35*s-2*a)+.25*sin(13*travel);
                float pool=sin(38*travel+2*a+.74*sin(65*s-a));
                float strand=smoothstep(.46,.99,cos(track)+.32*pool);
                float bead=smoothstep(.91,1.95,cos(7*a+1.44*sin(23*s+a))+sin(55*travel-2*a+1.4*sin(19*s+a)));
                return (strand*(.55+.23*pool)+bead)*smoothstep(.035,.14,s)*(1-smoothstep(.73,.81,s));
            }
            struct V {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 pos:TEXCOORD1;
                float3 normal:TEXCOORD2;
                float3 tangent:TEXCOORD3;
            };
            V vert(float3 p:POSITION,float3 n:NORMAL,float4 t:TANGENT,float2 uv:TEXCOORD0){
                V o;
                o.normal=TransformObjectToWorldNormal(n,false);
                o.pos=TransformObjectToWorld(p);
                // Taper the coating into the silhouette so it stays attached on sharp bends.
                float facing=dot(o.normal,GetWorldSpaceNormalizeViewDir(o.pos));
                float depth=uv.y<.81?film(uv)*.0018*_Flow.y:0;
                o.pos+=o.normal*(depth*smoothstep(.08,.5,facing));
                o.clip=TransformWorldToHClip(o.pos);
                o.uv=uv;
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
                float2 flow=i.uv-float2(0,_Flow.x*.053);
                float2 folds=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,flow)).xy;
                float3 t=normalize(i.tangent);
                n=normalize(n+.78*(folds.x*t+folds.y*cross(n,t)));
                // The surgical fill travels with the camera, just above the lens.
                float3 h=normalize(v+float3(0,.28,0));
                float gleam=pow(saturate(dot(n,h)),210);
                float edge=pow(1-saturate(dot(n,v)),3);
                float wet=saturate(-.15+4*folds.y+smoothstep(.8,.89,i.uv.y)*.38);
                float a=(gleam*.42+edge*.16)*wet*(1-smoothstep(.91,.98,i.uv.y));
                if(i.uv.y>=.81)return half4(.72,.83,1,a);
                float d=film(i.uv);
                float2 grad=float2(ddx(d),ddy(d));
                float3 dx=ddx(i.pos),dy=ddy(i.pos);
                float3 rx=cross(dy,n),ry=cross(n,dx);
                float det=dot(dx,rx);
                float3 slope=sign(det)*(grad.x*rx+grad.y*ry)/max(abs(det),1e-9);
                float3 gel=normalize(n-slope*(.0026*_Flow.y));
                float coverage=smoothstep(.025,.38,d)*smoothstep(.02,.36,dot(i.normal,v));
                float shine=pow(saturate(dot(gel,h)),64);
                float rim=pow(1-saturate(dot(gel,v)),3);
                float shineMask=coverage*(.59*shine+.23*rim+.09*max(0,gel.y));
                float opacity=.25*coverage;
                float3 col=lerp(float3(.068,.009,.015),float3(.91,.89,.92),
                    saturate((shineMask+a)/max(opacity+shineMask+a,.001)));
                return half4(col,saturate(opacity+shineMask+a));
            }
            ENDHLSL
        }
    }
}

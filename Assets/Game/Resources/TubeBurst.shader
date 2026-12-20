Shader "Hidden/Horora/TubeBurst" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+24" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float3 _Source;
            float _Age;
            struct Varyings {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                nointerpolation float3 tint:TEXCOORD1;
                nointerpolation uint kind:TEXCOORD2;
            };
            float hash(float x){
                x=frac(x*.1031);
                x*=x+33.33;
                return frac(x*(x+x));
            }
            Varyings Vert(uint id:SV_VertexID){
                Varyings o;
                uint q=id/6,k=id%6;
                float2 uv=float2(k==1||k==2||k==4,k==2||k==4||k==5)*2-1;
                float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
                float seed=q+abs(_Source.x)*7;
                float a=hash(seed),b=hash(seed+17),c=hash(seed+103),d=hash(seed+202);
                float3 p=_Source+float3(1.14*(a-.5),0,(q%2==0?.065:-.065));
                float t=max(0,_Age-.045*d);
                if(q<2){
                    p.x=_Source.x+(q==0?.27:-.27);
                    p+=(right*uv.x+up*uv.y)*(.46+2*t);
                    o.tint=float3(2.8,3.9,5.2)*(1-smoothstep(.018,.13,t));
                    o.kind=0;
                }else if(q<38){
                    float3 velocity=float3(7*(b-.5),-1-4*c,6*(d-.5));
                    p+=velocity*t;
                    p.y-=4.905*t*t;
                    float2 trail=float2(dot(velocity,right),dot(velocity,up));
                    float2 axis=trail/max(.01,length(trail));
                    p+=(right*axis.y-up*axis.x)*uv.x*.009+(right*axis.x+up*axis.y)*uv.y*(.03+.09*a);
                    o.tint=lerp(float3(3,1.1,.3),float3(1.7,2.3,3),b)*(1-smoothstep(.04,.13+.23*d,t));
                    o.kind=1;
                }else{
                    // Thin tumbling slivers fall under gravity and bounce once on the tiles.
                    float v=.12+1.75*b;
                    float land=(sqrt(v*v+19.62*(p.y-.035))-v)/9.81;
                    float after=max(0,t-land);
                    p.xz+=float2(c-.5,d-.5)*2.45*(t-.62*after);
                    p.y=t<land?p.y-v*t-4.905*t*t:.035+max(0,after*(.4+.96*c-4.905*after));
                    float angle=a*6.28+(b-.5)*34*t;
                    float2 axis=float2(cos(angle),sin(angle));
                    float glint=abs(sin(24*t+13*d));
                    p+=(right*axis.y-up*axis.x)*uv.x*(.005+.012*glint)
                       +(right*axis.x+up*axis.y)*uv.y*(.012+.039*c);
                    o.tint=float3(.62,.83,1)*(.12+.95*pow(glint,8))*(1-smoothstep(.04,.18+.1*b,after));
                    o.kind=2;
                }
                o.pos=TransformWorldToHClip(p);
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float2 uv=i.uv;
                float alpha=i.kind==0?pow(saturate(1-length(uv)),3):
                    i.kind==1?saturate(1-abs(uv.x))*(1-uv.y*uv.y):
                    saturate(7*(.86-abs(uv.x)-abs(uv.y)*.68));
                return half4(i.tint*alpha,0);
            }
            ENDHLSL
        }
    }
}

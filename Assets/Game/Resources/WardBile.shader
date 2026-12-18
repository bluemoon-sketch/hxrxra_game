Shader "Hidden/Horora/WardBile" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+12" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Globs[19],_Velocity[19];
            struct Output {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float2 data:TEXCOORD1;
            };
            float rnd(float x){return frac(sin(x*34.53+7.41)*1946.93);}
            Output Vert(uint id:SV_VertexID){
                uint q=id/6,k=id%6,i=q/9,j=q%9;
                float2 uv=float2(k==1||k==2||k==4,k==2||k==4||k==5)*2-1;
                float4 b=_Globs[i],v=_Velocity[i];
                float3 right=UNITY_MATRIX_V[0].xyz, up=UNITY_MATRIX_V[1].xyz;
                float a=rnd(q)*6.283,bias=rnd(q+23);
                float3 radial=right*cos(a)+up*sin(a);
                float r=b.w*(j==0?1.1:.08+.28*bias);
                float3 p=b.xyz;
                if(v.w>0){
                    p+=(radial*(.5+1.52*bias)+v.xyz*1.15+float3(0,1.05,0))*v.w;
                    p.y-=6*v.w*v.w;
                    r*=1-saturate(v.w/.34);
                }else if(j>0){
                    p+=radial*b.w*(.72+.87*bias)-v.xyz*(.009+.014*rnd(q+15));
                }
                Output o;
                o.pos=TransformWorldToHClip(p+(right*uv.x+up*uv.y)*r);
                o.uv=uv;
                o.data=float2(bias,j==0?0:1);
                return o;
            }
            half4 Frag(Output i):SV_Target{
                float2 uv=i.uv;
                float d=dot(uv,uv)+.082*sin(uv.x*12+uv.y*4)*sin(uv.y*13+i.data.x*12);
                clip(1-d);
                float3 normal=float3(uv,sqrt(saturate(1-d)));
                float sheen=pow(saturate(dot(normal,float3(-.4,.6,.69))),32);
                float wet=pow(1-normal.z,2);
                float3 bile=lerp(float3(.034,.042,.005),float3(.32,.36,.046),saturate(.39+.4*uv.y+.2*i.data.x));
                bile+=float3(.83,.84,.34)*(sheen+wet*.27+i.data.y*.12);
                float alpha=(1-smoothstep(.58,1,d))*smoothstep(.12,.43,rcp(i.pos.w));
                return half4(bile*alpha,alpha);
            }
            ENDHLSL
        }
    }
}

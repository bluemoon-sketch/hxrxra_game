Shader "Hidden/Horora/OxygenAsh" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OxygenBurn.hlsl"
            #include "WardClip.hlsl"
            StructuredBuffer<float3> _Seeds;
            float4x4 _Body;
            struct Vary {float4 cs:SV_POSITION;float2 uv:TEXCOORD0;float3 ws:TEXCOORD1;float4 data:TEXCOORD2;};
            Vary Vert(uint id:SV_VertexID){
                Vary o=(Vary)0;
                uint i=id/6;
                float3 p=_Seeds[i];
                float r=BurnHash(p*19+i*.0123);
                float s=BurnHash(p.yzx*17+i*.17);
                float t=(_BurnAge-BurnTime(p))*5;
                float age=t/(.48+.96*s);
                if(age<0||age>=1){o.cs=float4(-2,-2,0,1);return o;}
                float3 pos=mul(_Body,float4(p,1)).xyz;
                float a=6.283*r;
                pos.y+=.012+t*(.31+.88*r)-.16*t*t;
                pos.xz+=t*(float2(.13,.035)+.23*float2(sin(a+2*t),cos(a-t)))+
                    .033*float2(sin(a+t*8)-sin(a),cos(a+t*5)-cos(a));
                uint v=id%6;
                float2 uv=float2(v==1||v==2||v==4?1:-1,v==2||v==4||v==5?1:-1);
                float turn=a+t*(3+7*s);
                float2 size=(.005+.014*s)*float2(.55+.45*abs(sin(10*t+a)),1)*(1-.45*age);
                float2 offset=mul(float2x2(cos(turn),-sin(turn),sin(turn),cos(turn)),size*uv);
                o.uv=uv;
                o.ws=pos+UNITY_MATRIX_I_V._m00_m10_m20*offset.x+UNITY_MATRIX_I_V._m01_m11_m21*offset.y;
                o.cs=TransformWorldToHClip(o.ws);
                o.data=float4(age,r,s,t);
                return o;
            }
            half4 Frag(Vary i):SV_Target{
                WardClip(i.ws);
                float age=i.data.x,r=i.data.y,s=i.data.z;
                float heat=(1-smoothstep(.02,.33+.2*r,i.data.w))*(.18+1.6*r);
                float2 q=abs(i.uv);
                float flake=max(q.x+.32*q.y,q.y+.18*sin(4*i.uv.x+7*s));
                float alpha=(1-smoothstep(.65,1,flake))*(1-smoothstep(.55,1,age))*(1-smoothstep(.90,1,_BurnAge));
                float3 rgb=lerp(float3(.027,.022,.019),float3(.32,.30,.27),s*s);
                rgb+=heat*float3(1.45,.36,.054);
                return half4(rgb*alpha,alpha);
            }
            ENDHLSL
        }
    }
}

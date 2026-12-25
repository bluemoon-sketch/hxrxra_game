Shader "Horora/Exposure" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Charge, _Flash;
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varying Vert(float3 pos:POSITION,float2 uv:TEXCOORD0){
                Varying o;
                float3 center=TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                center.xy+=pos.xy*(.98+.6*_Flash);
                o.pos=mul(UNITY_MATRIX_P,float4(center,1));
                o.uv=uv*2-1;
                return o;
            }
            half4 Frag(Varying i):SV_Target{
                float2 p=i.uv;
                float r=length(p), a=atan2(p.y,p.x+.00001);
                float c=_Charge;
                float phase=frac(r*1.45+_Time.y*(.65+c)+.31*sin(a*7));
                float spokes=pow(saturate(.5+.5*cos(17*a+sin(8*a+_Time.y*2))),14);
                float streak=exp2(-abs(p.y)*140-r*4)+.4*exp2(-abs(p.x)*160-r*7);
                float gather=spokes*phase*phase*smoothstep(.02,.13,r)*(1-smoothstep(.24,.87,r));
                float halo=exp2(-r*(10-5*c));
                float core=exp2(-r*r*lerp(1800,150,c*c));
                float3 red=float3(1,.018,.006)*c*(core*3+halo*1.15+streak+1.05*gather);
                float3 white=(core*c*c*c*.65+_Flash*(halo*7+streak*4+core*5))*float3(1,.91,.83);
                return half4((red+white)*(1-smoothstep(.86,1,r)),0);
            }
            ENDHLSL
        }
    }
}

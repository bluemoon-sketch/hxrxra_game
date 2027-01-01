Shader "Hidden/Horora/SurgeonMark" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+18" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float3 _Tile;
            float4 _Pulse; // world radius, progress, stage, opacity
            struct V { float4 clipPos:SV_POSITION; float3 p:TEXCOORD0; };
            V Vert(uint id:SV_VertexID){
                uint i=id%6;
                float2 uv=float2(i==1||i==2||i==4,i==2||i==4||i==5)*2-1;
                V o;
                // A brief falloff around the view during acquisition, without changing scene lights.
                if(id>=6){
                    o.clipPos=float4(uv,UNITY_NEAR_CLIP_VALUE,1);
                    o.p=float3(uv,1);
                }else{
                    float2 offset=uv*(_Pulse.x+.24);
                    o.clipPos=TransformWorldToHClip(_Tile+float3(offset.x,0,offset.y));
                    o.p=float3(offset,0);
                }
                return o;
            }
            half4 Frag(V i):SV_Target{
                float r=length(i.p.xy),t=_Pulse.y,mode=_Pulse.z;
                if(i.p.z>.5)return half4(.002,.004,.011,(.08+.3*smoothstep(.3,1.4,r))*saturate(t*6));
                float a=atan2(i.p.y,i.p.x);
                float edge=_Pulse.x-r;
                float aa=clamp(fwidth(r),.008,.044);
                float rim=1-smoothstep(.012,.024+aa,abs(edge));
                float glow=exp2(-abs(edge)*12);
                float inside=smoothstep(-aa,aa,edge);
                if(mode<.5){
                    // A broken lime circle and contracting impact ring.
                    float dash=smoothstep(-.3,.16,cos(15*a-4*t));
                    float pulse=exp2(-abs(edge-_Pulse.x*t)*30);
                    float hot=rim*(.43+.5*dash)+pulse*.63;
                    return half4(lerp(float3(.18,.59,.03),float3(.86,1.28,.15),hot),saturate(.1*inside+.18*glow+.7*hot));
                }
                if(mode<1.5){
                    float ripple=sin(a*7+2*t)*.043+cos(a*13-t)*.03;
                    float slick=saturate(.52+.34*sin(15*r+3*a-4*t)+.12*sin(28*r+7*a+t));
                    float splash=exp2(-abs(edge+ripple)*18)*saturate(1-t*1.55);
                    float3 tint=lerp(float3(.045,.104,.004),float3(.32,.62,.023),slick*.53+glow*.57);
                    return half4(tint+splash*float3(.54,1,.12),saturate(inside*(.23+.19*slick)+.34*rim+splash)*_Pulse.w);
                }
                if(mode<2.5){
                    float iris=exp2(-abs(edge-_Pulse.x*(1-saturate(t)))*32);
                    float lens=smoothstep(.45,.88,cos(6*a-t*4))*exp2(-abs(edge-.15)*18);
                    float3 cold=float3(.63,.89,1.13),hot=float3(1.55,.044,.018);
                    float3 tint=t<1?cold:hot;
                    float focus=iris*.67+rim+.78*lens;
                    return half4(tint*(.62+.66*focus),saturate(.18*inside+.26*glow+focus*.68));
                }
                float seam=edge+.029*sin(a*23)+.022*cos(a*41);
                float crest=exp2(-abs(seam)*23);
                float wake=inside*exp2(-abs(seam)*5);
                return half4(float3(1.23,.25,.052)+crest*float3(.54,.72,.39),
                    saturate(crest+.4*wake)*saturate((1.04-t)*9));
            }
            ENDHLSL
        }
    }
}

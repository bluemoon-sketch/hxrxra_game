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
            #include "ThreatField.hlsl"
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
                    float accent=smoothstep(.36,.62,cos(3*a+2*t));
                    return ThreatField(edge,r-_Pulse.x*t,accent,t,aa,float3(.066,.24,.008),
                        float3(.32,.94,.026),float3(1.14,1.55,.36));
                }
                if(mode<1.5){
                    float ripple=sin(a*7+2*t)*.043+cos(a*13-t)*.03;
                    float slick=saturate(.52+.34*sin(15*r+3*a-4*t)+.12*sin(28*r+7*a+t));
                    float splash=exp2(-abs(edge+ripple)*18)*saturate(1-t*1.55);
                    float3 tint=lerp(float3(.045,.104,.004),float3(.32,.62,.023),slick*.53+glow*.57);
                    return half4(tint+splash*float3(.54,1,.12),saturate(inside*(.23+.19*slick)+.34*rim+splash)*_Pulse.w);
                }
                if(mode<2.5){
                    // Four shutter blades close in as the lamp locks. Red sweeps
                    // out to the damage radius during the actual descent.
                    float lock=smoothstep(.94,1.02,t);
                    float fall=saturate(t-1);
                    float facet=cos(a*4+3.14*(1-saturate(t)));
                    float lens=smoothstep(.10,.23,facet);
                    float front=r-_Pulse.x*(t<1?1-t:fall);
                    half4 mark=ThreatField(edge,front,lens,t*.5,aa,
                        lerp(float3(.032,.12,.19),float3(.59,.009,.012),lock),
                        lerp(float3(.24,.81,1.19),float3(1.48,.058,.01),lock),
                        lerp(float3(.86,1.28,1.7),float3(2,.72,.29),lock));
                    float blade=threatLine(edge-.18-.08*(1-facet),.012,aa)*lens;
                    float pointer=smoothstep(.986,1,facet)*smoothstep(.52,.84,r);
                    float focus=max(blade,pointer)*inside;
                    mark.rgb+=focus*lerp(float3(.55,.88,1),float3(1.34,.36,.14),lock);
                    mark.a=saturate(mark.a+.57*focus);
                    return mark;
                }
                float crest=exp2(-abs(edge)*30);
                float wake=inside*exp2(-abs(edge)*4);
                float echo=threatLine(edge-.14-.16*t,.012,aa)*smoothstep(.04,.57,cos(5*a+2*t));
                return half4(float3(1.24,.08,.017)+crest*float3(.82,.93,.55),
                    saturate(crest+.46*wake+.52*echo)*saturate((1.04-t)*9));
            }
            ENDHLSL
        }
    }
}

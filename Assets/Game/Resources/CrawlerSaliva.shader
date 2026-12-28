Shader "Hidden/Horora/CrawlerSaliva" {
    Properties {
        _Fluid("Linear tint and opacity",Vector)=(.0014,.0016,.0028,1)
        _Glint("Linear reflection",Vector)=(.028,.039,.055,0)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+9" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _StartRadius[16],_EndRadius[16];
            CBUFFER_START(UnityPerMaterial)
                float4 _Fluid, _Glint;
            CBUFFER_END
            struct Output {float4 position:SV_POSITION;float2 uv:TEXCOORD0;float wet:TEXCOORD1;float bead:TEXCOORD2;};
            Output Vert(uint id:SV_VertexID){
                uint q=id/6,k=id%6;
                float4 a=_StartRadius[q],b=_EndRadius[q];
                float2 uv=float2(k==1||k==2||k==4,k==2||k==4||k==5);
                Output o;
                o.uv=uv*2-1;
                o.wet=a.w<0?b.w:0;
                o.bead=b.w<0?a.w/-b.w:0;
                float3 p;
                if(a.w<0)p=a.xyz+float3(o.uv.x,0,o.uv.y*.81)*(-a.w);
                else{
                    float3 side=SafeNormalize(cross(b.xyz-a.xyz,_WorldSpaceCameraPos-a.xyz));
                    if(b.w<0)a.w=b.w=-b.w;
                    float4 pt=lerp(a,b,uv.y);
                    p=pt.xyz+side*pt.w*o.uv.x;
                }
                o.position=TransformWorldToHClip(p);
                return o;
            }
            half4 Frag(Output i):SV_Target{
                float3 dark=_Fluid.rgb;
                if(i.wet>0){
                    float2 v=i.uv;
                    float d=length(v)+.067*sin(10*v.x+3*v.y)*sin(7*v.y-v.x);
                    float glint=exp2(-360*(d-.84)*(d-.84))*saturate(-v.y);
                    return half4(dark+_Glint.r*glint,(1-smoothstep(.89,1,d))*i.wet*.89*_Fluid.a);
                }
                float x=i.uv.x;
                if(i.bead>0){
                    float t=i.uv.y*.5+.5;
                    float width=lerp(i.bead,1,smoothstep(0,.69,t));
                    width*=sqrt(saturate(1-pow(max(t-.69,0)/.31,2)));
                    x/=max(width,.001);
                }
                float gleam=exp2(-48*(x+.53)*(x+.53))+.16*pow(saturate(abs(x)),4);
                return half4(dark+_Glint.rgb*gleam,(1-smoothstep(.82,1,abs(x)))*_Fluid.a);
            }
            ENDHLSL
        }
    }
}

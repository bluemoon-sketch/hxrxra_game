Shader "Horora/Silver" {
 Properties {
    _Reflection("Reflection", 2D)="black"{}
    _Bounds("Window",Vector)=(0,0,1,1)
    _Window("Reflection crop",Vector)=(0,0,1,1)
    _BaseMap("Tarnish",2D)="white"{}
    _BloodX("Marked pane",Float)=0
 }
 SubShader {
    Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
    Pass {
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Reflection); SAMPLER(sampler_Reflection);
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _Bounds;
        float4 _Window;
        float _BloodX;
        CBUFFER_END
        struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
        Varyings vert(float4 p:POSITION){
            Varyings o;
            float3 world=TransformObjectToWorld(p.xyz);
            o.position=TransformWorldToHClip(world);
            o.world=world;
            o.uv=(world.xy-_Bounds.xy)/_Bounds.zw;
            return o;
        }
        float stroke(float2 p,float2 a,float2 b,float r,float t){
            float2 ab=b-a;
            float u=saturate(dot(p-a,ab)/dot(ab,ab));
            return length(p-a-u*ab)-lerp(r,t,u);
        }
        float drip(float2 p,float2 start,float len,float w){
            float2 q=p-start;
            q.x+=.68*sin(q.y*.147);
            float d=stroke(q,0,float2(0,len),w,.8);
            return min(d,length(float2(q.x,(q.y-len)*.58))-1.56);
        }
        float fingerMark(float2 p){
            // Four continuous finger strokes with a thicker start and a dragged tip.
            float d=stroke(p,float2(9,13),float2(95,5),10,7);
            d=min(d,stroke(p,float2(95,5),float2(39,136),7,5));
            d=min(d,stroke(p,float2(117,50),float2(158,10),8,7));
            d=min(d,stroke(p,float2(158,10),float2(148,142),7,5));
            float2 q=p-float2(229,37);
            float top=abs(length(q*float2(.86,1))-32)-7;
            float2 b=p-float2(226,104);
            float bottom=abs(length(b*float2(.81,1))-36)-7.7;
            d=min(d,max(top,-q.x-7));
            d=min(d,max(bottom,-b.x-7));
            d=min(d,stroke(p,float2(200,15),float2(223,5),8.6,7));
            d=min(d,stroke(p,float2(196,129),float2(221,140),5,7.7));
            d=min(d,stroke(p,float2(216,70),float2(232,68),6,7));
            d=min(d,stroke(p,float2(295,43),float2(341,2),10,7));
            d=min(d,stroke(p,float2(341,2),float2(333,133),7,6));
            d=min(d,drip(p,float2(12,13),38,3));
            d=min(d,drip(p,float2(41,133),62,2.8));
            d=min(d,drip(p,float2(152,128),38,2.1));
            d=min(d,drip(p,float2(219,138),79,3.3));
            d=min(d,drip(p,float2(228,140),32,1.7));
            d=min(d,drip(p,float2(330,129),49,2.6));
            return d;
        }
        half4 frag(Varyings i):SV_Target{
            float2 edge=float2(abs(abs(i.uv.x-.5)-.291)*4.76,abs(i.uv.y-.5)*2);
            half dirt=1-SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*float2(2,1)).g;
            half stain=saturate(dirt*(.18+1.26*smoothstep(.8,1,max(edge.x,edge.y))));
            half3 rgb=SAMPLE_TEXTURE2D(_Reflection,sampler_Reflection,(i.world.xy-_Window.xy)/_Window.zw).rgb;
            rgb=lerp(rgb*half3(.88,.95,.96),half3(.12,.145,.14),stain);
            if(_BloodX<0 && i.world.z<1 && abs(i.world.x-_BloodX)<.45){
                // Across this south wall, screen right points toward negative world X.
                float2 p=float2(_BloodX-i.world.x,1.945-i.world.y)*475+float2(175,0);
                p+=float2(sin(p.y*.17)+.41*sin(p.y*.57),sin(p.x*.23)+.48*sin(p.x*.51));
                float grain=frac(52.982*frac(dot(floor(p*1.4),float2(.06711,.00584))));
                float d=fingerMark(p)+grain*.94;
                float aa=clamp(fwidth(d)*.53,.45,2.5);
                float wet=1-smoothstep(-aa,aa,d);
                float glint=(1-smoothstep(.2,1.25,abs(d+2)))*saturate(-ddy(d)*2);
                half3 ink=lerp(half3(.19,.002,.004),half3(.79,.013,.012),saturate(.85+.066*d+.18*grain));
                ink+=glint*half3(.4,.17,.12);
                rgb=lerp(rgb,ink,wet*.98);
            }
            return half4(rgb,1);
        }
        ENDHLSL
    }
 }
}

Shader "Hidden/Horora/WardenWarning" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float3 _Origin, _Forward;
            float4 _Zone; // radius, half width, length, lane
            float _Progress, _ImpactTime, _Contact, _SwipeCos;
            TEXTURE2D(_Clearance);
            SAMPLER(sampler_Clearance);
            struct Varyings { float4 pos:SV_POSITION; float2 local:TEXCOORD0; float2 delta:TEXCOORD1; };
            Varyings Vert(uint id:SV_VertexID){
                float2 corner=float2(id==1||id==2||id==4,id==2||id==4||id==5);
                Varyings v;
                v.local=lerp((corner*2-1)*_Zone.x,float2((corner.x*2-1)*_Zone.y,corner.y*_Zone.z),_Zone.w);
                v.delta=v.local.x*float2(_Forward.z,-_Forward.x)+v.local.y*_Forward.xz;
                v.pos=TransformWorldToHClip(_Origin+float3(v.delta.x,0,v.delta.y));
                return v;
            }
            float hash(float n){
                n=frac(n*.1031);
                n*=n+33.33;
                return frac(n*(n+n));
            }
            float jag(float x){
                return lerp(hash(floor(x)),hash(floor(x)+1),frac(x))-.5;
            }
            half4 Fracture(float2 p,float edge){
                p.y-=_Contact;
                float r=length(p);
                float sector=(atan2(p.y,p.x)/6.2831853+.5)*11;
                float id=floor(sector);
                float seed=hash(id+12);
                float front=_ImpactTime*17+.16;
                float extent=1.2+seed*3.65;
                float reach=min(front,extent);
                float x=(frac(sector)-.32-.36*hash(id+21))*r*.571;
                float k=id*19.76;
                x+=min(.64,r*.27)*(.76*jag(r*2.6+k)+.28*jag(r*7.4+k)+.087*jag(r*23+k));
                float fork=r-(.29+hash(id+4)*1.35);
                float branch=x+sign(seed-.5)*((.27+hash(k)*.42)*fork+.126*jag(8*fork));
                float width=(.006+.034*saturate(1-r/extent))*(.9+.64*jag(k+5*r));
                float d=abs(x)-width;
                if(fork>0&&fork<.4+seed*.72)d=min(d,abs(branch)-width*.45);
                float a=clamp(.55*fwidth(r),.004,.014);
                float split=1-smoothstep(-a,a,d);
                float lip=1-smoothstep(.003,.012+a,d);
                float visible=saturate((reach-r)*5)*saturate(edge*4);
                float dust=saturate(1-abs(r-front+.25)*1.7)*saturate(1-r/5);
                float fade=1-smoothstep(1.75,2.95,_ImpactTime);
                float3 rock=lerp(float3(.076,.062,.045),float3(.001,.001,.002),split);
                return half4(rock,fade*max(visible*lip*(.42+.58*split),dust*.46));
            }
            half4 Frag(Varyings i):SV_Target {
                float2 p=i.local;
                float r=length(p);
                float angle=frac(atan2(i.delta.y,i.delta.x)/6.2831853+1);
                float limit=SAMPLE_TEXTURE2D_LOD(_Clearance,sampler_Clearance,float2(angle,.5),0).r;
                float edge=lerp(_Zone.x-r,min(_Zone.y-abs(p.x),min(p.y,_Zone.z-p.y)),_Zone.w);
                edge=min(edge,limit-r);
                if(_SwipeCos>0)edge=min(edge,p.y-_SwipeCos*r);
                clip(edge);
                if(_ImpactTime>=0)return Fracture(p,edge);
                float d=lerp(r/_Zone.x,p.y/_Zone.z,_Zone.w);
                float rim=1-smoothstep(.027,.056,edge);
                float wave=1-smoothstep(.003,.026,abs(d-_Progress));
                float pulse=.5+.5*cos(27*_Progress*_Progress);
                float mark=1-smoothstep(.021,.052,abs(frac(p.y+abs(p.x)*.63)-.49));
                mark*=1-smoothstep(.38,.64,abs(p.x));
                float ticks=step(.83,frac(angle*48))*step(edge,.15);
                float lines=lerp(ticks,mark,_Zone.w);
                float glow=saturate(rim+.72*wave+.55*lines);
                float hot=smoothstep(.76,1,_Progress);
                float3 tint=lerp(float3(.62,.012,.017),float3(1,.055,.006),hot);
                tint=lerp(tint,float3(1,.24+.38*hot,.045),glow);
                float alpha=.23+.12*pulse+.13*step(d,_Progress)+.13*hot+.65*glow;
                return half4(tint,saturate(alpha));
            }
            ENDHLSL
        }
    }
}

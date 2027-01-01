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
            float _Progress, _ImpactTime, _Contact, _SwipeCos, _Travel;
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
                float fade=1-smoothstep(1.75,2.95,_ImpactTime);
                float3 rock=lerp(float3(.076,.062,.045),float3(.001,.001,.002),split);
                // A narrow pressure front opens the cracks. Heat drains out behind it.
                float ripple=jag(sector*4)*.13+jag(sector*15)*.047;
                float behind=front-r+ripple;
                float ring=1-smoothstep(.018,.086+a,abs(behind));
                float wake=exp(-abs(behind-.12)*4.6);
                float shock=(ring+.6*wake)*saturate(1-r/5.6)*saturate(edge*6);
                float heat=visible*exp(-max(0,front-r)*.29);
                float ember=heat*(split+.54*exp(-max(0,d)*16));
                float flash=exp(-r*1.75-_ImpactTime*16);
                float3 fire=float3(1.7,.16,.018)*ember+float3(2.6,1.1,.34)*(shock+flash);
                float opacity=max(visible*lip*(.42+.58*split),saturate(ember+shock+flash));
                return half4(rock+fire,fade*opacity);
            }
            half4 Rush(float2 p,float edge){
                float t=max(0,_ImpactTime);
                float behind=_Travel-p.y;
                float x=abs(p.x);
                float groove=abs(x-.62-.065*jag(p.y*6)-.022*jag(p.y*24));
                float rake=min(groove,abs(groove-.105)*1.7);
                float scorched=1-smoothstep(.006,.046,rake);
                float drag=saturate(behind*6)*saturate(edge*6);
                float hot=exp(-max(0,behind)*.79-t*8);
                float flare=hot*(scorched+exp(-rake*12));
                float skid=drag*(1-smoothstep(.25,.85,t));
                float3 tint=float3(.012,.005,.003)+float3(1.6,.22,.028)*flare;
                float opacity=skid*saturate(scorched*.83+flare);
                if(_ImpactTime>=0){
                    float r=length(float2(x,behind*1.35));
                    float wave=abs(r-.15-t*10+.04*jag(11*x));
                    float shock=exp(-wave*12)*saturate(1-t*4)*saturate(edge*6);
                    tint+=float3(2.1,.73,.17)*shock;
                    opacity=max(opacity,saturate(shock*2));
                }
                return half4(tint,opacity);
            }
            half4 Frag(Varyings i):SV_Target {
                float2 p=i.local;
                float r=length(p);
                float angle=frac(atan2(i.delta.y,i.delta.x)/6.2831853+1);
                // Depth hides the floor under props. Only the impact respects the clearance map.
                float edge=lerp(_Zone.x-r,min(_Zone.y-abs(p.x),min(p.y,_Zone.z-p.y)),_Zone.w);
                if(_SwipeCos>-.999)edge=min(edge,p.y-_SwipeCos*r);
                clip(edge);
                if(_ImpactTime>=0){
                    float limit=SAMPLE_TEXTURE2D_LOD(_Clearance,sampler_Clearance,float2(angle,.5),0).r;
                    edge=min(edge,limit-r);
                    clip(edge);
                    if(_Zone.w>0)return Rush(p,edge);
                    return Fracture(p,edge);
                }
                float d=lerp(r/_Zone.x,p.y/_Zone.z,_Zone.w);
                // Leave the tile visible. Concentrate the warning on the boundary
                // and the moving front, using metre widths for every attack shape.
                float front=(d-_Progress)*lerp(_Zone.x,_Zone.z,_Zone.w);
                float aa=clamp(.65*fwidth(r),.006,.035);
                float rim=1-smoothstep(.018,.034+aa,edge);
                float wave=1-smoothstep(.006,.027+aa,abs(front));
                float falloff=exp2(-edge*10);
                float wake=exp2(-abs(front+.024)*10);
                float pulse=.5+.5*cos(27*_Progress*_Progress);
                float mark=1-smoothstep(.012,.028+aa,abs(frac(p.y+abs(p.x)*.63)-.49));
                mark*=1-smoothstep(.38,.64,abs(p.x));
                float ticks=(1-smoothstep(.045,.079,abs(frac(angle*48)-.5)))*(1-smoothstep(.10,.14,edge));
                float lines=lerp(ticks,mark,_Zone.w);
                float hot=smoothstep(.76,1,_Progress);
                float glow=max(rim,max(.82*wave,.62*lines));
                float3 tint=lerp(float3(.42,.021,.018),float3(.64,.047,.018),hot);
                tint=lerp(tint,float3(1,.24+.25*hot,.072),glow);
                float fill=.077+.024*pulse+.041*(1-smoothstep(-.13,.02,front))+.034*hot;
                float alpha=fill+.14*falloff+.095*wake+.57*glow;
                if(_Zone.w>0&&_Travel>0){
                    half4 skid=Rush(p,edge);
                    tint=lerp(tint,skid.rgb,skid.a);
                    alpha=max(alpha,skid.a);
                }
                return half4(tint,saturate(alpha));
            }
            ENDHLSL
        }
    }
}

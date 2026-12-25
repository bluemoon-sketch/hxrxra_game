Shader "Ponyeo/CTGlass" {
    Properties { _BaseMap("Glass",2D)="white"{} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Front, _Side;
            CBUFFER_END
            struct Varyings {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float2 uv:TEXCOORD1;
            };
            Varyings vert(float3 pos:POSITION,float2 uv:TEXCOORD0) {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=uv;
                return o;
            }
            float hash(float2 p) {
                float3 q=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            // Cell edges are used only for chipped glass and loose fragments.
            float2 fractures(float2 p) {
                float2 base=floor(p), d=frac(p);
                float a=8,b=8,id=0;
                [unroll] for(int y=-1;y<=1;y++) [unroll] for(int x=-1;x<=1;x++) {
                    float2 o=float2(x,y);
                    float2 seed=base+o;
                    float2 delta=o+.12+.76*float2(hash(seed),hash(seed+9.78))-d;
                    float r=dot(delta,delta);
                    if(r<a){b=a;a=r;id=hash(seed+30.1);}
                    else b=min(r,b);
                }
                return float2(sqrt(b)-sqrt(a),id);
            }
            float kink(float t,float seed) {
                float2 a=float2(floor(t),seed);
                return lerp(hash(a),hash(a+float2(1,0)),frac(t))-.5;
            }
            // Keep the primary fissures fixed between strikes. Each follows its
            // own angular path, bounded to prevent neighbouring rays crossing.
            float fault(float index,float r,float salt) {
                float key=index-20*floor(index/20)+salt;
                float bend=kink(r*6,key)+.28*kink(r*21,key+23)+.073*kink(r*68,key+54);
                return index+.5+clamp(.63*(hash(float2(key,3))-.5)+.34*bend/(1+1.35*r),-.44,.44);
            }
            half4 frag(Varyings i):SV_Target {
                bool side=i.world.x < -12.54;
                float3 state=side?_Side.xyz:_Front.xyz;
                float hits=state.x, age=max(0,_Time.y-state.z);
                float2 p=float2((side?i.world.z:i.world.x)-state.y,i.world.y-1.63);
                float dirt=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).r;
                half3 tint=half3(.024,.047,.062)*(.76+.45*dirt);
                if(hits<.5)return half4(tint,.175);
                if(hits>=24 && age>.55)discard;

                float glow=exp(-age*15);
                float aa=max(.00048,length(fwidth(p))*.58);
                half3 ice=half3(.74,.88,.97);
                if(hits>=24){
                    // A flash along every fracture, then the fragments drop out of the frame.
                    float fall=max(0,age-.07);
                    float2 q=p+float2(0,fall*fall*5.6);
                    float2 shards=fractures(float2(q.x*11+q.y*5,q.y*6)+float2(3.1,1.8));
                    clip(.11+.34*shards.y-age);
                    float edge=1-smoothstep(.01,.046,shards.x);
                    return half4(ice*(.16+.42*shards.y+edge+glow),saturate(.13+edge*.67+glow*.61)*(1-smoothstep(.18,.47,age)));
                }

                float progress=hits/23;
                float r=max(.0001,length(p));
                float salt=side?39:7;
                float angle=atan2(p.y,p.x+.00001)*3.18309886+10;
                float index=floor(angle);
                float ray=fault(index,r,salt);
                float seed=hash(float2(index,salt));
                float gap=(angle-ray)*r*.314159;
                float growth=.14+1.52*progress;
                float reach=growth*(.19+.92*seed);
                float taper=1-smoothstep(.75*reach,reach,r);
                float width=(.00045+.0012*progress)*(.65+seed)/(1+1.6*r);
                float mainCrack=1-smoothstep(0,width+aa,abs(gap));
                float lip=1-smoothstep(0,width+aa,abs(gap+width+aa*.65));

                // A shorter fork peels off one side of the main fracture.
                float start=.055+.38*hash(float2(index,salt+7));
                float along=r-start;
                float slope=seed>.5?.15:-.18;
                float forkGap=gap-along*(slope+.085*kink(along*15,index));
                float fork=(1-smoothstep(0,aa+.00065,abs(forkGap)))*step(0,along)
                          *(1-smoothstep(.065,.19+.34*seed,along));

                // Short, broken chords across adjacent faults. The spacing
                // opens up away from the crushed centre of the strike.
                float left=index-step(angle,ray);
                float lo=angle>ray?ray:fault(left,r,salt);
                float hi=angle>ray?fault(left+1,r,salt):ray;
                float u=saturate((angle-lo)/(hi-lo));
                left-=20*floor(left/20);
                float band=log2(r)*2.65+hash(float2(left,salt+9));
                float2 cell=float2(left+salt,floor(band));
                float facet=hash(cell);
                float chord=.5+(u-.5)*(.95*hash(cell+8)-.48)+.32*(facet-.5)
                            -.26*u*(1-u)+.075*kink(u*5,facet);
                float arcGap=abs(frac(band)-chord)*r*.262;
                // A bridge cannot grow beyond the shorter of its two rays.
                float right=left>=19?0:left+1;
                float shorter=min(hash(float2(left,salt)),hash(float2(right,salt)));
                float extent=min(growth*(.19+.92*shorter),(.045+.72*progress)*(.22+.78*hash(float2(left,salt+5))));
                float arc=(1-smoothstep(0,aa+.00095,arcGap))*(1-smoothstep(.68*extent,extent,r))
                         *smoothstep(.08,.44,facet);

                float core=1-smoothstep(.009,.031+.059*progress,r);
                float chips=0;
                if(core>0){
                    float2 grit=fractures(p*float2(109,157)+salt);
                    chips=core*(.22+.46*grit.y+.32*(1-smoothstep(0,.35,grit.x)));
                }
                float sheen=(.66+.44*kink(r*23,index)+.24*seed)/(1+.34*r);
                float split=max(max(mainCrack,.65*fork)*taper*sheen,max(arc*.78,chips));
                float shadow=lip*taper*(1-mainCrack);
                return half4(lerp(tint*(1-shadow),ice*(.82+.5*glow),split),
                             saturate(.175+.7*split+.45*shadow+.04*glow));
            }
            ENDHLSL
        }
    }
}

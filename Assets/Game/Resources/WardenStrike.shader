Shader "Hidden/Horora/WardenStrike" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+21" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float3 _Origin, _Forward;
            float3 _PalmR, _PalmL;
            float _MistRemaining;
            float _Clock, _Contact, _Lane, _Arc, _Hand, _Segments, _Ribbons;
            float4 _Path[32];
            TEXTURE2D(_Clearance);
            SAMPLER(sampler_Clearance);
            struct Varyings {
                float4 pos:SV_POSITION;
                float3 delta:TEXCOORD0;
                float2 uv:TEXCOORD1;
                float3 fx:TEXCOORD2; // intensity, seed, layer
            };
            float hash(float n){
                n=frac(n*.1031);
                n*=n+33.33;
                return frac(n*(n+n));
            }
            float noise(float2 p){
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float n=dot(floor(p),float2(1,57));
                return lerp(lerp(hash(n),hash(n+1),f.x),lerp(hash(n+57),hash(n+58),f.x),f.y);
            }

            Varyings Vert(uint id:SV_VertexID){
                uint q=id/6, k=id%6;
                float2 corner=float2(k==1||k==2||k==4,k==2||k==4||k==5);
                float2 uv=corner*2-1;
                float3 up=float3(0,1,0), right=cross(up,_Forward);
                float3 world,fx;
                if(_MistRemaining>0){
                    // Anchor the source in the room. Only the inner end follows the hand.
                    uint wisp=q/6;
                    float side=wisp%2==0?1:-1;
                    float phase=(_Clock-.31)*(1.13+.27*hash(wisp+3.9))+(wisp/2+.38*hash(wisp+17.5))/6.0;
                    float seed=wisp+floor(phase)*13;
                    float a=hash(seed+9.7), b=hash(seed+37.2), c=hash(seed+71.3);
                    float3 source=_Origin+right*side*(2.15+.91*b)+up*(.26+2.44*a)+_Forward*(.2+1.92*c);
                    float3 palm=side>0?_PalmR:_PalmL;
                    float tail=(q%6+corner.x)/6.0;
                    float span=.31+.14*c;
                    float u=saturate(frac(phase)*(1+span)-tail*span);
                    float approach=u*(.38+.62*u);
                    approach=lerp(1,approach,smoothstep(0,.15,_MistRemaining));
                    float3 bend=up*(.55-1.32*b)+_Forward*(a-.35)*1.24;
                    float3 center=lerp(source,palm,approach)+bend*approach*(1-approach);
                    float3 tangent=palm-source+bend*(1-2*approach);
                    float3 across=cross(_WorldSpaceCameraPos-center,tangent);
                    across*=rsqrt(max(.0001,dot(across,across)));
                    float width=(.15+.13*a)*(1-.62*approach)*(.65+.55*tail);
                    world=center+across*uv.y*width;
                    uv.x=tail;
                    float gain=smoothstep(.31,.61,_Clock)*smoothstep(0,.13,_MistRemaining);
                    gain*=smoothstep(0,.19,u)*(1-smoothstep(.88,1,u));
                    fx=float3(gain,b,3);
                }else if(q<(uint)_Ribbons){
                    // Three tapered filaments along each animated hand, newest samples first.
                    uint segments=max(1u,(uint)_Segments);
                    uint strand=q/segments;
                    uint sampleIndex=q%segments+(uint)corner.x;
                    float4 tip=_Path[2*sampleIndex+strand/3+(uint)_Hand];
                    float offset=(float)(strand%3)-1;
                    float age=saturate((_Clock-tip.w)/.155);
                    float power=(1-age)*(1-.36*abs(offset));
                    if(_Arc>0)power*=1-smoothstep(.115,.245,_Clock);
                    float3 axis=_Arc>0?up:(_Lane>0?normalize(up+right*.55):right);
                    float spread=offset*(.078+.055*age)+uv.y*.112*power;
                    world=tip.xyz+axis*spread;
                    uv.x=age;
                    fx=float3(power,offset,0);
                }else{
                    uint index=q-(uint)_Ribbons;
                    float a=hash(index+5.12), b=hash(index+37.24), c=hash(index+78.51);
                    float side=index%2==0?1:-1;
                    bool wake=_Clock<0;
                    bool dust=index<(wake?10:24);
                    float angle=index*2.39996+a*.35;
                    float3 dir=right*cos(angle)+_Forward*sin(angle);
                    float3 center=_Origin+_Forward*_Contact;
                    float t=max(0,_Clock-.046*a);
                    float life=saturate(t/(dust?.51+.33*c:.26+.35*b));
                    float3 velocity;
                    float gain=1-smoothstep(.09,1,life);
                    if(wake){
                        life=frac(_Clock*3.2+c);
                        gain=(1-life)*smoothstep(0,.28,_Contact);
                        center+=right*side*(.42+.45*a+.44*life)-_Forward*life*min(_Contact,2.9);
                        center.y+=(dust?.12:.15+b*1.16)+.37*life;
                        velocity=-_Forward+right*side*.18;
                    }else{
                        center+=right*side*lerp(.54,.43,_Lane);
                        if(_Lane>0){
                            // Throw sparks out to the sides and back along the skid.
                            dir=normalize(right*side*(.45+b)-_Forward*(.16+a));
                            if(!dust)center.y+=c*c*1.02;
                        }
                        velocity=dir*(2+6*a)+up*(1.4+b*4.3);
                        if(dust){
                            center+=dir*(.13+(.78+1.44*b)*(1-exp(-6*t)))+up*(.08+t*(.35+a));
                        }else{
                            center+=velocity*t+up*(.12-6*t*t);
                            gain*=smoothstep(-.012,.009,_Clock-.046*a);
                            velocity.y-=12*t;
                        }
                    }
                    float3 eye=normalize(_WorldSpaceCameraPos-center);
                    if(dust){
                        float radius=(.26+.44*a)*(.44+life*1.15)*(wake?.69:1);
                        world=center+radius*(uv.x*UNITY_MATRIX_V[0].xyz+uv.y*UNITY_MATRIX_V[1].xyz);
                        fx=float3(gain,a,1);
                    }else{
                        float3 across=cross(eye,velocity);
                        across*=rsqrt(max(.00001,dot(across,across)));
                        float size=(.45+.8*c)*gain;
                        world=center+size*(uv.x*(wake?.48:.031)*velocity+uv.y*.033*across);
                        fx=float3(gain,b,2);
                    }
                }
                Varyings v;
                v.pos=TransformWorldToHClip(world);
                v.delta=world-_Origin;
                v.uv=uv;
                v.fx=fx;
                return v;
            }
            half4 Frag(Varyings i):SV_Target {
                // Use the same radial occlusion as the warning, including at open doors.
                float angle=frac(atan2(i.delta.z,i.delta.x)/6.2831853+1);
                float limit=SAMPLE_TEXTURE2D_LOD(_Clearance,sampler_Clearance,float2(angle,.5),0).r;
                float visibility=saturate((limit-length(i.delta.xz))*8)*smoothstep(-.04,.06,i.delta.y);
                float gain=i.fx.x*visibility*smoothstep(.27,.94,distance(_WorldSpaceCameraPos,i.delta+_Origin));
                float2 uv=i.uv;
                if(i.fx.z>2.5){
                    float2 p=uv*float2(2.2,2.6)+i.fx.y*47;
                    p.y+=1.3*noise(p*.76+_Clock*.52);
                    float density=.55*noise(p)+.31*noise(p*2.4)+.14*noise(p*5.7);
                    float edge=1-smoothstep(.04,.98,abs(uv.y));
                    float plume=smoothstep(0,.23,uv.x)*(1-smoothstep(.26,1,uv.x));
                    float alpha=.19*gain*edge*plume*smoothstep(.24,.79,density);
                    // Premultiplied grey-white mist, with no additive core or light.
                    return half4(float3(.45,.47,.48)*alpha,alpha);
                }
                if(i.fx.z>.5&&i.fx.z<1.5){
                    float2 p=uv*2.4+i.fx.y*35-float2(0,_Clock*1.4);
                    float billow=noise(p)*.62+noise(p*2.2)*.26+noise(p*5)*.12;
                    float alpha=gain*smoothstep(.04,.75,billow-dot(uv,uv)*.62)*.65;
                    alpha*=1-smoothstep(.55,1,dot(uv,uv));
                    float heat=_Clock<0?.08:exp(-_Clock*8);
                    float3 ash=lerp(float3(.047,.033,.029),float3(.37,.29,.22),billow);
                    return half4((ash+float3(1.5,.21,.025)*heat)*alpha,alpha);
                }
                float transverse=abs(uv.y);
                float core=1-smoothstep(.035,.19,transverse);
                float halo=pow(saturate(1-transverse),2);
                float3 ember=float3(1,.053,.009);
                if(i.fx.z>1.5){
                    gain*=1-abs(uv.x);
                    return half4(gain*(float3(3,1.28,.42)*core+ember*halo),0);
                }
                gain*=smoothstep(0,.055,uv.x);
                float3 hot=lerp(float3(2.4,.96,.31),ember,saturate(uv.x*1.65));
                return half4(gain*(hot*core+ember*halo*.68),0);
            }
            ENDHLSL
        }
    }
}

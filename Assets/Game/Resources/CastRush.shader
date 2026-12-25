Shader "Hidden/Horora/CastRush" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Marks[48], _Timing; // time, burst age, seed, ceiling height above floor (zero for floor bursts)
            float3 _Origin, _Forward;
            struct Varyings {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                nointerpolation float3 data:TEXCOORD1;
            };
            float hash(float x){
                x=frac(x*.1031);
                x*=x+33.33;
                return frac(x*(x+x));
            }
            float noise(float2 p){
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float k=dot(floor(p),float2(1,137));
                return lerp(lerp(hash(k),hash(k+1),f.x),lerp(hash(k+137),hash(k+138),f.x),f.y);
            }
            Varyings Vert(uint id:SV_VertexID){
                Varyings o;
                uint q=id/6,k=id%6;
                float2 uv=2*float2(k==1||k==2||k==4,k==2||k==4||k==5)-1;
                float3 side=cross(float3(0,1,0),_Forward);
                float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
                float3 world;
                if(q<240){
                    // The first 48 quads cast soft contact shadows under the tumbling shards.
                    bool shadow=q<48;
                    uint piece=shadow?q:(q-48)/4;
                    float seed=piece+frac(_Timing.z)*87.5;
                    float a=hash(seed+1),b=hash(seed+11.4),c=hash(seed+52.3);
                    float h=hash(seed+76.2),speed=hash(seed+32.7);
                    float age=_Timing.y-.036*h;
                    float t=max(0,age);
                    // Carry a handful of large fragments up with the punch, surrounded by smaller grit.
                    bool high=piece%3==0;
                    float radius=high?.038+.046*a:.014+.057*a*a;
                    float launch=high?7.45+2.05*b:2.05+5.42*b;
                    float flight=launch/9.5;
                    float bounce=clamp(t-flight,0,flight*.29);
                    float air=min(t,flight);
                    float height=air*(launch-9.5*air)+bounce*(launch*.29-9.5*bounce);
                    // Shards are kicked forward along the scrape before air resistance slows them.
                    float3 travel=_Forward*(.46+2.48*speed)+side*(c-.44)*4.7;
                    if(high)travel*=.64;
                    float3 p=_Origin+side*(a-.5)*.29+_Forward*(h-.12)*.48
                        +travel*(air+.62*bounce+.15*(1-exp(-13*air)));
                    float fade=step(0,age)*(1-smoothstep(1.29*flight,1.29*flight+.095,t));
                    if(_Timing.w>0){
                        // A loosening rim sheds chips before the main slab gives way.
                        age=_Timing.y-(piece%3==0?.51+.19*h:.04+.44*h);
                        t=max(0,age);
                        float angle=piece*2.4;
                        float3 radial=float3(cos(angle),0,sin(angle));
                        float initial=.14+.72*speed;
                        flight=(sqrt(initial*initial+19.62*_Timing.w)-initial)/9.81;
                        air=min(t,flight);
                        bounce=clamp(t-flight,0,.16+.13*b);
                        height=max(0,_Timing.w-air*(initial+4.905*air))+4.905*bounce*(.16+.13*b-bounce);
                        p=_Origin+radial*(.22+.53*c+(.13+.51*b)*(air+.6*bounce));
                        p.y-=_Timing.w;
                        radius=.012+.045*a*a;
                        fade=step(0,age)*(1-smoothstep(flight+.29,flight+.44,t));
                    }
                    if(shadow){
                        world=p+(side*uv.x+_Forward*uv.y)*radius*1.32;
                        o.data=float3(3,fade*.58/(1+8*height),0);
                    }else{
                        // Two chipped tile faces and three narrow, darker broken edges.
                        uint face=(q-48)%4;
                        float spin=(air+bounce)*(14+19*h);
                        float yaw=6.283*c+spin*.51;
                        float tilt=(spin+4.2*a)*smoothstep(0,.055,height);
                        float3 x=side*cos(yaw)+_Forward*sin(yaw);
                        float3 z=cross(x,float3(0,1,0));
                        float3 y=float3(0,1,0)*cos(tilt)+z*sin(tilt);
                        z=cross(x,y);
                        float3 v[3];
                        v[0]=-x-z*.59;
                        v[1]=x*(.55+.57*c)-z*.34;
                        v[2]=x*(h-.55)+z*(.47+.61*speed);
                        float3 offset;
                        float top;
                        if(face==0){
                            offset=v[k%3];
                            top=k<3?1:-1;
                            uv=float2(k%3==1,k%3==2);
                        }else{
                            offset=v[uv.x<0?face-1:face%3];
                            top=uv.y;
                        }
                        world=p+radius*(offset+.21*top*y);
                        world.y+=height+radius*.21;
                        float light=face==0?.19+.81*saturate(y.y*top):.12+.12*face;
                        o.data=float3(0,fade,light*(.31+.69*hash(seed+8.1)));
                    }
                }else if(_Timing.w>0){
                    // Slow expanding dust hangs near the ceiling; grit falls through it.
                    float a=hash(q),b=hash(q+61.34),c=hash(q+14.83);
                    bool grit=q%3!=0;
                    float age=_Timing.y-.04-.66*hash(q+82.7);
                    float t=max(0,age);
                    float angle=q*2.4;
                    float3 radial=float3(cos(angle),0,sin(angle));
                    float3 p=_Origin+radial*(.19+.61*a+(.14+.38*c)*t);
                    float fall=grit?t*(.28+.96*b+4.905*t):t*(.23+.65*b+.29*t);
                    p.y-=fall;
                    float size=grit?.005+.012*b:(.065+.13*c)*(1+1.34*t);
                    float opacity=smoothstep(0,.05,age)*(grit?1-smoothstep(_Timing.w-.10,_Timing.w,fall)
                        :.56*(1-smoothstep(.29,1.08,t)));
                    world=p+size*(right*uv.x+up*uv.y*(grit?.65:.84));
                    o.data=float3(grit?2:1,opacity,c);
                }else{
                    float a=hash(q),b=hash(q+61.34),c=hash(q+14.83);
                    bool chip=q%4==0;
                    bool foot=false;
                    float age;
                    float3 p;
                    if(q<264){
                        age=_Timing.y-.065*b;
                        p=_Origin+(_Forward*(.42+1.65*b)+side*(a-.47)*2.75)*(.042+age);
                        p.y+=max(0,age*(.39+1.36*c-1.54*age));
                    }else{
                        float4 mark=_Marks[(q-264)/8];
                        foot=mark.w<0;
                        age=_Timing.x-(foot?-1-mark.w:mark.w);
                        if(foot){
                            float spread=1-exp(-age*8);
                            p=mark.xyz+side*(2*c-1)*(.05+.31*spread)-_Forward*spread*(.06+.39*a);
                            p.y+=max(0,age*((chip?2.9:1.08)*b+.49-(chip?7:1.05)*age));
                        }else{
                            p=mark.xyz+side*((2*c-1)*(.078+age*.69))-_Forward*age*(.36+a);
                            p.y+=max(0,age*((chip?2.5:.92)*b+.24-(chip?6:.62)*age));
                        }
                    }
                    float t=saturate(age/(chip?.24+.21*a:.33+.22*a));
                    float size=chip?(.012+.021*b)*(1-t):(.096+.136*c)*(.57+1.27*t);
                    if(foot&&!chip)size*=1.22;
                    world=p+size*(right*uv.x+up*uv.y*(chip?.63:.85));
                    o.data=float3(chip?2:1,smoothstep(0,.044,age)*(1-t*t),a);
                }
                o.pos=TransformWorldToHClip(world);
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float2 uv=i.uv;
                float fade=i.data.y;
                clip(fade-.001);
                float n=noise(uv*5.2+i.data.z*15)*.62+noise(uv*13.7)*.38;
                if(i.data.x==0){
                    float3 tile=lerp(float3(.006,.006,.007),float3(.37,.374,.385),i.data.z*(.56+.83*n));
                    return half4(tile*fade,fade);
                }
                if(i.data.x==3)return half4(0,0,0,fade*(1-smoothstep(0,1,dot(uv,uv))));
                float d=dot(uv,uv)+.82*(n-.45);
                float alpha=1-smoothstep(.07,.94,d);
                alpha*=i.data.x==2?.85:.34*(.45+.66*n);
                float value=(i.data.x==2?.54:1)*(.1+.49*i.data.z+.31*n);
                alpha*=fade*smoothstep(.12,.52,i.pos.w);
                float3 rgb=lerp(float3(.021,.016,.013),float3(.31,.27,.197),value);
                return half4(rgb*alpha,alpha);
            }
            ENDHLSL
        }
    }
}

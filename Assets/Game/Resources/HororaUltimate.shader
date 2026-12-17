Shader "Hidden/Horora/Ultimate" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+23" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float3 _Origin, _Forward, _Tip, _Impact;
            float4 _Clock; // seconds, age of last hit, energy, finisher
            float _Tool;
            struct Varyings {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float2 light:TEXCOORD1;
            };
            float hash(float n){
                n=frac(n*.1031);
                n*=n+33.33;
                return frac(n*(n+n));
            }

            Varyings Vert(uint id:SV_VertexID){
                Varyings o;
                uint q=id/6, k=id%6;
                float2 corner=float2(k==1||k==2||k==4,k==2||k==4||k==5);
                float2 uv=corner*2-1;
                float3 right=UNITY_MATRIX_V[0].xyz, up=UNITY_MATRIX_V[1].xyz;
                float3 side=cross(float3(0,1,0),_Forward);
                float t=_Clock.x, age=_Clock.y, power=_Clock.z, last=_Clock.w;
                float life=saturate(age/(.32+.43*last));
                float burst=(1-life)*(1-life);
                float3 world;
                float strength, core;
                if(q<192){
                    float band=q/48;
                    float u=(q%48+corner.x)/48;
                    float a=u*TWO_PI;
                    float3 around=side*cos(a)+_Forward*sin(a);
                    core=.8;
                    if(_Tool>1.5&&last>.5){
                        // A round compression front and its softer inner echo.
                        // Two lower ripples run along the floor from the same point.
                        float delay=band*.061;
                        float p=saturate((age-delay)/(.59+.055*band));
                        float expansion=1-(1-p)*(1-p);
                        float width=band==0?.26:band==1?.12:band==2?.19:.07;
                        float radius=.23+expansion*(band<2?1.82-.39*band:3.18-.18*band);
                        float offset=uv.y*width*(.7+.6*expansion);
                        if(band<2){
                            float3 axis=right*cos(a)+up*sin(a);
                            world=_Impact+axis*(radius+offset);
                        }else{
                            world=float3(_Impact.x,_Origin.y+.064,_Impact.z)+around*(radius+offset);
                        }
                        strength=step(delay,age)*(1-p)*(band==0?2.2:band==1?.83:1.65);
                        core=band==0?1:.55;
                    }else if(band==3){
                        // Ripples settle into the ground plane on each beat.
                        float radius=(.4+sqrt(life)*(1.12+last*1.47));
                        world=_Origin+around*(radius+uv.y*.09)+float3(0,.049,0);
                        if(_Tool>1.5)world+=_Forward*1.37;
                        strength=burst*(.48+.4*last)*(.68+.32*sin(a*7+t*9));
                    }else if(_Tool<.5){
                        // A cone of breaking pressure rings along the punch axis.
                        float p=saturate((age-.039*band)/(.26+.25*last));
                        float radius=.12+(.7+last*.75)*sqrt(p)+band*.05;
                        float arc=a*(.78-.16*band)+band*2.4+t*3;
                        float3 axis=side*cos(arc)+float3(0,sin(arc),0);
                        world=_Impact+axis*(radius+uv.y*(.135-.034*band))+_Forward*(p*.62-.15*band);
                        strength=sin(u*PI)*(1-p)*step(.039*band,age)*1.65;
                    }else if(_Tool<1.5){
                        // Three tapered wind blades, low and wide at the base.
                        float phase=t*(6.2+1.4*t)+band*2.094;
                        float arc=phase-5.25*u;
                        float radius=1.15+.27*band+.17*cos(phase+u*3)+.35*u;
                        float edge=sin(u*PI);
                        world=_Origin+(side*sin(-arc)+_Forward*cos(arc))*radius;
                        float rise=smoothstep(4.25,4.64,t-.13*u);
                        world.y+=.29+.38*band+.4*u+.18*sin(arc*2+band)+uv.y*(.025+.19*edge)
                                 +1.13*rise-.21*smoothstep(3.61,4.24,t);
                        strength=power*edge*(.47+.48*u)*smoothstep(.12,.64,t);
                    }else{
                        // Converging orbits trail the cutter tip as it rises.
                        float charge=smoothstep(.3,3.63,t);
                        float arc=a*.86+band*2.094+t*(2+charge*5);
                        float radius=(.39+.10*band)*(1-.42*charge)+uv.y*.059;
                        float3 vertical=up*cos(band*1.05)+_Forward*sin(band*1.05);
                        world=_Tip+radius*(right*cos(arc)+vertical*sin(arc));
                        strength=power*sin(u*PI)*(.56+.52*charge);
                    }
                    uv.x=0;
                }else if(q==192){
                    float glow=power*(_Tool>1.5?.38+.7*smoothstep(.6,3.65,t):.42);
                    world=_Tip+(right*uv.x+up*uv.y)*(.22+.23*glow);
                    strength=glow;
                    core=1;
                }else{
                    float i=q-193;
                    float x=hash(i+.56),y=hash(i+34.9),z=hash(i+12);
                    float angle=i*2.39996;
                    float3 dir=right*cos(angle)+up*sin(angle);
                    float3 across=up*cos(angle)-right*sin(angle);
                    core=z;
                    if(i<37||last>.5){
                        float p=saturate(age/(.18+.19*y+.37*last));
                        float spread=(1-exp(-6*p))*(.22+x*(.93+1.14*last));
                        float streak=(_Tool>1.5?.026:.044+.31*z);
                        world=_Impact+dir*(spread+uv.x*(1-p)*streak)+across*uv.y*(.012+.034*y);
                        world+=_Forward*((y-.5)*spread);
                        world.y-=(.38+.68*last)*p*p;
                        strength=(1-p)*(1-p)*(1.25+last);
                    }else if(_Tool>1.5){
                        float p=frac(t*(.81+.68*x)+y);
                        float arc=angle+2*p;
                        float3 inward=normalize(side*cos(arc)+_Forward*sin(arc)+float3(0,z*2-1.36,0));
                        world=_Tip+inward*((1-p)*(1.7+.83*z)+.24*uv.x)+up*uv.y*.034;
                        strength=power*sin(p*PI)*(.35+.65*smoothstep(.5,3.6,t));
                    }else if(_Tool>.5){
                        float p=frac(t*(.56+x)+y);
                        float arc=angle-(6+3*z)*t;
                        float3 d=side*sin(arc)+_Forward*cos(arc);
                        float3 tangent=side*cos(arc)-_Forward*sin(arc);
                        world=_Origin+d*(.68+z*1.25)+tangent*uv.x*(.11+.34*x);
                        world.y+=p*2.14+uv.y*.031;
                        strength=power*sin(PI*p)*.69;
                    }else{
                        float p=frac(t*(1.4+1.8*x)+y);
                        world=_Tip+dir*(.048+.25*z*p)+up*uv.y*.032-_Forward*(.54*p+.1*uv.x);
                        strength=power*(1-p)*.9;
                    }
                }
                o.pos=TransformWorldToHClip(world);
                o.uv=uv;
                o.light=float2(strength*smoothstep(.23,.78,distance(world,_WorldSpaceCameraPos)),core);
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float3 hue=_Tool<.5?float3(.055,.53,1):_Tool<1.5?float3(1,.32,.024):float3(1,.036,.205);
                float radial=saturate(1-dot(i.uv,i.uv));
                float hot=pow(radial,32)*i.light.y;
                float3 rgb=hue*radial*radial*.62+(hue+.6)*hot;
                return half4(rgb*i.light.x,0);
            }
            ENDHLSL
        }
    }
}

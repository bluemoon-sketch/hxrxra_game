Shader "Hidden/Horora/HororaStrike" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+24" "RenderType"="Transparent" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Path[40];
            float _Samples;
            float _Hostile;
            float4 _Stroke; // time, end of swing (-1 for impact), strength, unarmed
            float4 _Hit;    // world point and variation angle
            float3 _Normal;
            struct Varyings {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float2 data:TEXCOORD1;
                nointerpolation float layer:TEXCOORD2;
            };
            float hash(float x){
                x=frac(x*.1031);
                x*=x+33.33;
                return frac(x*(x+x));
            }

            Varyings Vert(uint id:SV_VertexID){
                Varyings o;
                uint q=id/6,k=id%6;
                float2 corner=float2(k==1||k==2||k==4,k==2||k==4||k==5);
                float2 uv=corner*2-1;
                float3 right=UNITY_MATRIX_V[0].xyz, up=UNITY_MATRIX_V[1].xyz;
                float time=_Stroke.x, weight=_Stroke.z;
                float3 world;
                if(_Stroke.y>0){
                    // Three subdivisions of a quadratic B-spline per pose. Clamp the ends
                    // so the bright lip still touches the live tip during a fast reversal.
                    uint segment=q/2;
                    int n=2*(int)(segment/3);
                    int prev=max(0,n-2), next=min(2*((int)_Samples-1),n+2);
                    float u=(segment%3+corner.x)/3;
                    float a=.5*(1-u)*(1-u), c=.5*u*u, b=1-a-c;
                    float4 tip=a*_Path[prev]+b*_Path[n]+c*_Path[next];
                    float3 span=a*_Path[prev+1].xyz+b*_Path[n+1].xyz+c*_Path[next+1].xyz;
                    float age=saturate((time-tip.w)/lerp(.117,.145,weight));
                    float width=(1-age*age)*(1+.21*weight);
                    // Anchor v=0 on a shared vertex row, independent of the quad diagonal.
                    float v=corner.y*(q%2==0?-.27:1);
                    if(_Stroke.w>0){
                        // A punch travels almost straight towards the camera vanishing point.
                        // Use the view's vertical axis to keep the pressure streak visible.
                        span=-up*(.18+.095*weight);
                        v=corner.y*(q%2==0?-.55:.72);
                    }
                    world=tip.xyz+v*span*width;
                    uv=float2(age,v);
                    o.data=float2(1-smoothstep(_Stroke.y-.015,_Stroke.y+.135,time),0);
                    o.layer=0;
                }else if(q==0){
                    float size=(.23+.48*sqrt(saturate(time/.16)))*weight;
                    world=_Hit.xyz+(right*uv.x+up*uv.y)*size;
                    o.layer=1;
                    o.data=0;
                }else{
                    bool fleck=q>24;
                    float seed=q+_Hit.w;
                    float a=hash(seed),b=hash(seed+13.7),c=hash(seed+49.3);
                    float angle=q*2.39996+_Hit.w+.47*a;
                    float3 radial=right*cos(angle)+up*sin(angle);
                    float3 across=up*cos(angle)-right*sin(angle);
                    float t=max(0,time-.024*c);
                    float life=saturate(t/(fleck?.24+.18*b:.14+.17*b));
                    float power=(1-life)*weight;
                    float travel=(1-exp(-t*(fleck?6:10)))*weight;
                    float3 center=_Hit.xyz+travel*(radial*(.26+.78*a)+_Normal*(.04+.24*b));
                    center.y-=(fleck?5.1:2.9)*t*t;
                    float lengthScale=fleck?.014+.067*c:.061+.235*c;
                    float widthScale=fleck?.008+.024*a:.012+.022*b;
                    if(_Hostile>1.5){
                        // Loose clods and airborne powder instead of radial spark streaks.
                        center=_Hit.xyz+travel*(radial*(.14+.55*a)+_Normal*(.05+.37*b));
                        center.y+=t*(.47-4.4*t);
                        lengthScale=fleck?.017+.038*c:.043+.12*b;
                        widthScale=fleck?.012+.021*b:.046+.06*c;
                        radial=right;
                        across=up;
                    }
                    world=center+power*(uv.x*lengthScale*radial+uv.y*widthScale*across);
                    o.data=float2((1-life)*(fleck?smoothstep(0,.035,t):1),a);
                    o.layer=fleck?3:2;
                }
                o.pos=TransformWorldToHClip(world);
                o.uv=uv;
                return o;
            }

            // Premultiplied ink and grit. Crawler claws use a sharper bone-colored edge.
            half4 Grime(Varyings i){
                float2 uv=i.uv;
                float fade=smoothstep(.18,.75,i.pos.w)*smoothstep(.09,.32,rcp(i.pos.w));
                float3 dirt=float3(.019,.015,.012),dust=float3(.24,.227,.189);
                float alpha,shade;
                if(i.layer==0){
                    float age=uv.x,v=uv.y;
                    float grain=.5+.27*sin(76*v+8*age)+.23*sin(143*v-11*age);
                    float fray=abs(v+.037*sin(11*age));
                    float brush=smoothstep(-.27,-.04,v)*(1-smoothstep(.05,.96,fray));
                    if(_Hostile>2.5){
                        float edge=1-smoothstep(.012,.14,fray);
                        float ink=saturate(.83*brush+.38*edge);
                        alpha=ink*(.72+.28*grain)*(1-age*age)*i.data.x;
                        dust=float3(.59,.53,.42);
                        shade=.24+.32*grain+.43*edge;
                    }else{
                        alpha=brush*(.36+.62*grain)*(1-age)*i.data.x;
                        shade=.12+.72*grain;
                    }
                }else if(i.layer==1){
                    float r=length(uv),a=atan2(uv.y,uv.x)+_Hit.w;
                    float fringe=.51+.11*sin(7*a)+.08*sin(13*a+6*r)+.05*sin(21*a);
                    float t=saturate(_Stroke.x/.23);
                    alpha=(1-smoothstep(.04,fringe,r))*(1-t)*.69;
                    shade=.12+.32*r;
                }else{
                    float rough=.17*sin(9*uv.x+i.data.y*19)*sin(7*uv.y);
                    float dist=dot(uv,uv);
                    alpha=i.data.x*(1-smoothstep(.15,.93,dist+rough));
                    if(i.layer==2)alpha*=.34;
                    shade=i.layer==2?.28+.58*i.data.y:.17*i.data.y;
                }
                if(_Hostile>2.5 && i.layer>0){
                    dirt=float3(.075,.005,.004);
                    dust=float3(.38,.049,.023);
                    if(i.layer==3)shade=.19+.78*i.data.y;
                }
                alpha*=fade;
                return half4(lerp(dirt,dust,shade)*alpha,alpha);
            }

            half4 Frag(Varyings i):SV_Target {
                if(_Hostile>1.5)return Grime(i);
                float2 uv=i.uv;
                float time=_Stroke.x;
                float3 hue=lerp(float3(1,.24,.036),float3(.073,.6,1),_Stroke.w);
                float3 white=lerp(float3(1,.84,.5),float3(.72,.99,1),_Stroke.w);
                if(_Hostile>0){
                    hue=float3(.55,.012,.004);
                    white=float3(.97,.22,.07);
                }
                float nearFade=smoothstep(.15,.58,rcp(i.pos.w));
                if(i.layer==0){
                    float age=uv.x, v=uv.y;
                    float power=(1-age)*i.data.x*nearFade;
                    float edge=exp2(-abs(v)*10)*smoothstep(-.27,-.09,v);
                    float lineWidth=max(.024,fwidth(v)*.66);
                    float core=1-smoothstep(.002,lineWidth*1.6,abs(v));
                    float split=abs(v-.12-.115*age);
                    float thread=1-smoothstep(0,lineWidth,split);
                    float fringe=sin(117*v+5*age)*.12+sin(64*v-8*age)*.15;
                    float veil=step(0,v)*pow(saturate(1-v),2)*(.72+fringe);
                    float3 glow=white*(2.05*core+.66*thread)+hue*(edge+veil*.63);
                    return half4(glow*power*(.76+.4*_Stroke.z),power*veil*.35);
                }
                if(i.layer==1){
                    float r=length(uv);
                    float t=saturate(time/.19);
                    float angle=atan2(uv.y,uv.x)+_Hit.w;
                    float spokes=pow(abs(cos(3*angle)),24)+.65*pow(abs(sin(5*angle)),36);
                    float bloom=exp2(-r*8.5);
                    float rays=spokes*pow(saturate(1-r),3);
                    float rim=abs(r-.21-.68*t-.025*sin(7*angle));
                    float shock=exp2(-rim*35)*(.52+.48*cos(3*angle+t*4));
                    float3 light=white*(bloom*4+rays*3)+hue*(shock*1.45+bloom*2);
                    return half4(light*nearFade*(1-t)*(1-t)*(1-smoothstep(.87,1,r)),0);
                }
                float fade=nearFade*i.data.x;
                if(i.layer==2){
                    float d=abs(uv.y)+abs(uv.x)*.83;
                    float core=1-smoothstep(.035,.23,abs(uv.y)+abs(uv.x)*.25);
                    return half4((white*core*2.5+hue*saturate(1-d))*fade*saturate(1-abs(uv.x)),0);
                }
                float ink=1-smoothstep(.39,.98,dot(uv,uv)+.19*sin(uv.x*8)*uv.y);
                float alpha=fade*ink;
                float3 red=lerp(float3(.062,.001,.005),float3(.69,.018,.009),i.data.y);
                return half4(red*alpha,alpha);
            }
            ENDHLSL
        }
    }
}

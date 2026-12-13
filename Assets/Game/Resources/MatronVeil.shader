Shader "Hidden/Horora/MatronVeil" {
    Properties {
        [HideInInspector] _SrcBlend ("Source", Float)=1
        [HideInInspector] _DstBlend ("Destination", Float)=10
        [HideInInspector] _Uniform ("Uniform", Float)=0
    }
    SubShader {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WardClip.hlsl"
            StructuredBuffer<float3> _BindPoints;
            float _Glow, _Uniform;

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float3 bind : TEXCOORD0;
                float3 world : TEXCOORD1;
            };
            Varyings Vert(float3 positionOS : POSITION, uint vertexId : SV_VertexID){
                Varyings o;
                float3 world=TransformObjectToWorld(positionOS);
                o.world=world;
                o.positionCS=TransformWorldToHClip(world);
                o.bind=_BindPoints[vertexId]-float3(0,0,.07);
                return o;
            }
            float hash(float2 p){
                float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p){
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            // Optical density in linear colour. The thinned edges dry red-brown,
            // while the thicker centres approach the front's nearly black patches.
            half4 fabric(float red,float dark,float coverage){
                float r=saturate(red*coverage);
                float k=saturate(dark*coverage);
                float3 dried=lerp(float3(1.85,3.64,3.57),float3(3.85,5.42,5.02),smoothstep(.54,1.05,r));
                float3 depth=max(dried*r,float3(4.58,4.89,4.73)*k);
                return half4(exp2(-depth),1);
            }
            float blot(float2 p,float2 centre,float2 radius,float slope){
                float2 q=p-centre;
                q.x+=q.y*slope;
                float rim=(noise(p*37)-.5)*.51+(noise(p*107)-.5)*.23;
                float d=length(q/radius)+rim;
                return (1-smoothstep(.58,1.09,d))*.77+(1-smoothstep(.47,1.51,d))*.23;
            }
            float specks(float2 p,float frequency,float density){
                float2 u=p*frequency;
                float2 id=floor(u);
                float2 d=frac(u)-.24-float2(hash(id),hash(id+18))*.52;
                d.x+=.33*d.y;
                float r=.055+.152*pow(hash(id+41),2);
                float rim=(noise(u*8)-.5)*.135;
                return step(1-density,hash(id+6))*(1-smoothstep(r*.54,r+.034,length(d*float2(1.08,.76))+rim));
            }
            float stream(float2 p,float x,float top,float bottom,float width){
                float t=saturate((top-p.y)/(top-bottom));
                float bend=.007*sin(19*p.y+32*x)+.003*sin(53*p.y);
                float r=width*(1-.78*t)+.003*noise(p*85)+.003*smoothstep(.94,1.,t);
                float d=length(float2(p.x-x-bend,p.y-clamp(p.y,bottom,top)));
                return 1-smoothstep(r*.77,r+.0015,d);
            }
            half4 back(float3 b){
                float2 p=b.xy;
                float mask=smoothstep(.046,.106,-b.z)*(1-smoothstep(.19,.252,abs(b.x)))
                    *(1-smoothstep(.51,.555,b.y));
                // Break up the wet edge along the weave, leaving islands of clean cloth.
                float grain=noise(p*164);
                float2 q=p+.039*(float2(noise(p*53),noise(p*62+8))-.5)
                    +.012*(float2(grain,noise(p*173+5))-.5);
                float shoulder=blot(q,float2(-.116,.416),float2(.027,.047),.35)
                    +.84*blot(q,float2(-.137,.394),float2(.024,.021),-.5)
                    +.74*blot(q,float2(-.096,.379),float2(.014,.025),-.31);
                float collar=blot(q,float2(-.083,.488),float2(.017,.039),-.82)
                    +.8*blot(q,float2(-.135,.463),float2(.049,.009),-.24);
                float fleck=blot(q,float2(.128,.39),float2(.021,.025),-.28)
                    +.66*blot(q,float2(.11,.361),float2(.009,.012),-.42);
                float stain=max(shoulder,max(collar*.85,fleck*.93));
                float red=smoothstep(.09,1.04,stain)*(.63+.21*grain);
                red+=.29*blot(lerp(p,q,.4),float2(-.109,.412),float2(.052,.072),-.08);
                red+=.23*blot(lerp(p,q,.4),float2(.119,.378),float2(.036,.048),.18);
                red+=.17*blot(lerp(p,q,.3),float2(-.063,.347),float2(.015,.022),.4);
                red+=.29*blot(lerp(p,q,.5),float2(.061,.478),float2(.014,.023),.4);
                float spray=smoothstep(.25,.42,p.y)*smoothstep(.022,.1,abs(p.x));
                red+=spray*(.65*specks(q,35,.26)+.45*specks(p,64,.14));
                // Unequal trails like the dark runs beneath the front collar.
                float2 drip=p+float2(.0027*(grain-.5),0);
                float dark=(.73+.22*grain)*smoothstep(.28,.92,stain);
                float run=stream(drip,-.125,.399,.082,.005);
                float2 shortRun=drip+float2(.006*sin(p.y*41),0);
                run+=.86*stream(shortRun,-.097,.388,.198,.0028)*smoothstep(.196,.249,p.y);
                run+=.82*stream(drip,.132,.39,.252,.002)*smoothstep(.25,.29,p.y);
                dark+=run*(.53+.27*grain+.21*noise(p*28));
                dark+=.32*stream(p,-.125,.407,.117,.009)*smoothstep(.115,.36,p.y);
                red+=.32*stream(shortRun,-.097,.382,.227,.006)*smoothstep(.22,.32,p.y);

                // Rubbed blood across the shoulder blades. Broken parallel fibres
                // keep the swipe translucent, with a darker deposit at one end.
                float2 cloth=lerp(p,q,.42);
                float patches=noise(cloth*21);
                float mottling=.49*patches+.32*noise(p*67)+.19*grain;
                float2 wipe=float2(p.x,p.y-.29-.44*p.x+.67*p.x*p.x);
                wipe.y+=.028*(patches-.5)+.11*(q.y-p.y);
                float fibres=noise(wipe*float2(32,193)+grain*.57);
                float smear=1-smoothstep(.32,1.15,length(wipe/float2(.158,.076))+.73*(mottling-.5));
                float drag=smear*smoothstep(.32,.74,.31*fibres+.69*mottling);
                red+=drag*(.23+.38*fibres);
                float pool=blot(q,float2(.069,.315),float2(.024,.019),-.38);
                red+=.43*pool+.36*blot(cloth,float2(.057,.311),float2(.049,.026),-.92);
                dark+=.72*smoothstep(.32,.94,pool);
                red+=.62*stream(drip,.068,.31,.172,.003)*smoothstep(.17,.24,p.y);

                // Group the fine spray near the collar and the lower, rubbed-out stain.
                float scatter=saturate(smear+.84*blot(cloth,float2(-.047,.423),float2(.09,.055),.55)
                    +.71*blot(cloth,float2(-.041,.16),float2(.102,.043),-.47));
                red+=scatter*(.82*specks(p+2.4,21,.41)+.76*specks(cloth+.85,54,.42));
                dark+=scatter*.76*specks(p+5.7,31,.18);
                float crust=blot(q,float2(-.071,.152),float2(.017,.025),.53);
                dark+=.62*crust;
                red+=.39*blot(cloth,float2(-.071,.148),float2(.029,.032),.54);
                red+=.53*stream(drip,-.068,.154,.093,.002);

                // Old dirt has soaked into the folds and dried along the waistband.
                float hem=1-smoothstep(.006,.077,abs(cloth.y-.096-.26*abs(p.x)));
                float worn=saturate(.23+hem*.69+smear*.49+.58*smoothstep(.084,.18,abs(p.x))
                    +.57*smoothstep(.405,.51,p.y));
                float dirt=worn*(.13+.88*smoothstep(.35,.77,mottling))*smoothstep(.042,.097,p.y);
                half4 tint=fabric(red,dark,mask);
                tint.rgb*=exp2(-float3(.93,1.23,1.46)*dirt*mask);
                return tint;
            }
            half4 skirt(float3 b){
                float2 p=b.xy;
                float mask=smoothstep(.045,.126,-b.z)*(1-smoothstep(.225,.295,abs(p.x)))
                    *smoothstep(.29,.48,p.y)*(1-smoothstep(1.07,1.14,p.y));
                float red=.81*blot(p,float2(-.131,.669),float2(.052,.093),.61);
                red+=.45*blot(p,float2(-.07,.615),float2(.027,.068),.25);
                red+=.83*blot(p,float2(.117,.884),float2(.039,.05),-.25);
                red+=.54*blot(p,float2(-.063,1.056),float2(.055,.039),.68);
                red+=.47*stream(p,-.086,.677,.471,.003);
                red+=.55*stream(p,.115,.897,.754,.004);
                float band=1-smoothstep(.03,.19,abs(p.y-.954+.48*p.x));
                red+=specks(p+1.5,17,.29)*(.26+.49*band)+specks(p+.4,41,.17)*band*.45;
                red+=.79*blot(p,float2(-.148,.961),float2(.024,.031),.32);
                red+=.54*stream(p,-.148,.96,.815,.003);
                float dark=.98*blot(p,float2(.083,.833),float2(.046,.062),-.37);
                dark+=.88*stream(p,.089,.823,.48,.007);
                dark+=.78*stream(p,.056,.797,.689,.004);
                dark+=.84*blot(p,float2(-.10,.604),float2(.039,.069),.6);
                dark+=.65*blot(p,float2(-.013,.872),float2(.021,.023),.63);
                dark+=.57*specks(p+1.7,14,.17);
                return fabric(red,dark,mask);
            }
            half4 Frag(Varyings i):SV_Target{
                WardClip(i.world);
                float3 h=i.bind-float3(0,1.68,0), b=i.bind-float3(0,1.12,0);
                if(_Uniform>.5){
                    if(i.bind.z>-.045 || i.bind.y<.29 || i.bind.y>1.69 || abs(i.bind.x)>.295)discard;
                    if(i.bind.y<1.14)return skirt(i.bind);
                    return back(b);
                }
                if(h.z>.1 && abs(h.y-.12)<.075){
                    float2 p=h.xy-(h.x>0?float2(.043,.157):float2(-.045,.154));
                    float core=exp2(-dot(p/float2(.010,.007),p/float2(.010,.007)));
                    float halo=exp2(-dot(p/float2(.023,.014),p/float2(.023,.014)));
                    float spill=exp2(-dot(p,p)*780);
                    float3 glow=float3(5.1,.32,.18)*core+float3(1.65,.002,.002)*halo+float3(.19,0,0)*spill;
                    return half4(glow*_Glow*smoothstep(.101,.14,h.z),.61*halo);
                }
                discard;
                return 0;
            }
            ENDHLSL
        }
    }
}

Shader "Horora/MountainNight" {
 Properties {
    _BaseMap("Rodin albedo",2D)="white"{}
    _DialPrint("Instrument print",2D)="black"{}
    _Cockpit("Steering controls and vents",2D)="black"{}
    _Kmh("Speed",Float)=0
    _Surface("Surface",Float)=0
    _Car("Car position",Vector)=(0,0,0,0)
    _Mist("Horizon",Color)=(.19,.26,.35,1)
 }
 SubShader {
    Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
    Pass {
        Tags {"LightMode"="UniversalForwardOnly"}
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DialPrint); SAMPLER(sampler_DialPrint);
        TEXTURE2D(_Cockpit); SAMPLER(sampler_Cockpit);
        CBUFFER_START(UnityPerMaterial)
        float4 _Car, _Mist;
        float _Surface, _Kmh;
        CBUFFER_END
        struct V {float4 cs:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float2 panel:TEXCOORD3;float2 border:TEXCOORD4;};
        V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float2 panel:TEXCOORD1,float2 border:TEXCOORD2){
            V o; o.pos=TransformObjectToWorld(p.xyz);
            o.n=TransformObjectToWorldNormal(n);o.uv=uv;o.panel=panel;o.border=border;
            // Give the road and the trees the same bend in the distance.
            if(_Surface<2.5){
                float d=min(100,abs(o.pos.z-_Car.z));
                float curve=.0019*sin(_Car.w*.012+.56);
                o.pos.x+=d*d*curve;
                o.n.z-=o.n.x*2*d*curve*sign(o.pos.z-_Car.z);
            }
            o.cs=TransformWorldToHClip(o.pos);return o;
        }
        float roundBox(float2 pos,float2 size,float r){
            float2 q=abs(pos)-size+r;
            return min(max(q.x,q.y),0)+length(max(q,0))-r;
        }
        float3 hexScreen(float2 pos,float pitch,float light){
            float2 cell=pos/pitch;
            float2 spacing=float2(1,1.73205);
            float2 a=(frac(cell/spacing+.5)-.5)*spacing;
            float2 b=(frac(cell/spacing)-.5)*spacing;
            float2 q=dot(a,a)<dot(b,b)?a:b;
            float r=max(abs(q.x),dot(abs(q),float2(.5,.866025)));
            float filterWidth=clamp(fwidth(r)*.6,.03,.23);
            float rib=smoothstep(.409-filterWidth,.409+filterWidth,r);
            float fade=saturate(length(fwidth(cell))-.45);
            return float3(.001,.002,.003)+float3(.043,.055,.069)*lerp(rib*(.8+.83*q.y+.42*light),.26,fade);
        }
        // Five swept, split spokes and a polished lip over the dark brake rotor.
        float3 alloyWheel(float2 axle,float r,float travel,float light){
            float a=atan2(axle.y,axle.x);
            float phase=a+travel/.355;
            float w=clamp(.65*fwidth(r),.00085,.008);
            float shine=.66+.25*cos(2*a-.95)+.15*light;
            float3 metal=float3(.57,.67,.8)*shine;
            float3 carbon=float3(.006,.009,.013);
            float3 rotor=lerp(carbon,float3(.044,.052,.064),smoothstep(.113,.124,r)*(1-smoothstep(.194,.203,r)));
            rotor+=.019*(1-smoothstep(.001,.004+w,abs(r-.159)));
            float vents=abs(frac(phase*3.8197+step(.16,r)*.5)-.5)*.043;
            float holes=length(float2(vents,min(abs(r-.146),abs(r-.177))));
            rotor*=.4+.6*smoothstep(.002,.005+w,holes);
            rotor*=.75+.22*cos(2*a-.31)+.1*light;
            float sector=(frac(phase*.7957747+.5)-.5)*1.256637;
            float fork=smoothstep(.075,.231,r);
            float offset=abs(sector+.095*fork);
            float dist=abs(offset-.298*fork)*r;
            float width=lerp(.022,.009,fork);
            float blur=w+r*.041;
            float spoke=1-smoothstep(width-blur,width+blur,dist);
            float bevel=1-smoothstep(.001,.004+w,abs(dist-width*.70));
            float3 finish=metal*(.43+.55*bevel+.12*cos(phase*5)+.07*sin(phase*10));
            float3 shade=lerp(rotor,finish,spoke);
            float cap=1-smoothstep(.066-w,.066+w,r);
            float bolt=length(float2(r*cos(sector)-.046,r*sin(sector)));
            float3 hub=metal*(.26+.52*(1-smoothstep(.004,.008,bolt))-.22*(1-smoothstep(.009,.012,bolt)));
            hub=lerp(hub,carbon,1-smoothstep(.028,.032,r));
            hub+=metal*.82*(1-smoothstep(.001,.004+w,abs(r-.032)));
            shade=lerp(shade,hub,cap);
            float lip=1-smoothstep(.002,.006+w,abs(r-.253));
            float bead=1-smoothstep(.001,.004+w,abs(r-.233));
            shade=lerp(shade,metal*.13,smoothstep(.231-w,.231+w,r));
            shade=lerp(shade,carbon,smoothstep(.259-w,.259+w,r));
            return shade+metal*(lip*.9+bead*.47);
        }
        half4 frag(V i):SV_Target{
            float3 p=i.pos-_Car.xyz;
            float3 v=GetWorldSpaceNormalizeViewDir(i.pos);
            float3 n=normalize(i.n);
            if(dot(n,v)<0)n=-n;
            float3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
            float3 reflected=reflect(-v,n);
            float moon=saturate(dot(n,normalize(float3(-.63,.87,.36))));
            float rim=pow(saturate(1-dot(n,v)),3);
            float light=.58+.24*sin(_Car.w*.57)+.18*cos(_Car.w*.98);
            float3 c;
            if(_Surface<2.5){
                float forward=max(0,p.z-1.8);
                float beam=smoothstep(1.6,3,p.z)*exp2(-forward*.073);
                float across=abs(p.x)/(.96+forward*.24);
                beam*=exp(-1.3*across*across)*saturate(2.8-p.y);
                c=base*(float3(.065,.105,.175)*(.5+moon)+float3(1.5,1.65,1.8)*beam);
                if(_Surface<.5){
                    // Luminous edge paint and the pool of light reflected by wet asphalt.
                    float x=abs(p.x+1.86-p.z*p.z*.0019*sin(_Car.w*.012+.56));
                    float lines=1-smoothstep(.052,.072,abs(x-.115));
                    lines*=step(p.y,.08);
                    c=lerp(c,float3(.36,.205,.026)*(.16+1.14*beam),lines);
                    float band=exp(-abs(abs(p.x)-.65)*2.2);
                    float shadow=length(float2(p.x/1.31,p.z/2.85));
                    c*=lerp(.09,1,smoothstep(.64,1.1,shadow));
                    float grain=frac(52.982*frac(dot(floor(i.pos.xz*30),float2(.06711,.00584))));
                    c+=float3(.043,.065,.092)*pow(saturate(n.y),8)*rim*(.25+.54*base.r);
                    c+=band*(float3(.17,.24,.31)*beam*exp2(-forward*.08)+float3(.085,.0015,.0007)*smoothstep(1.9,2.6,-p.z)*exp2(min(0,p.z+2.6)*.65));
                    c*=lerp(.78,1.12,grain)*lerp(.08,1,smoothstep(.72,1.15,shadow));
                }
                if(_Surface>.5 && _Surface<1.5){
                    float roadside=exp2(-abs(p.z)*.041)*saturate(1.15-p.y*.14);
                    c+=base*(float3(.054,.079,.101)+float3(.23,.30,.36)*roadside)*(.5+.7*moon);
                }
                float dist=distance(i.pos,_WorldSpaceCameraPos);
                float haze=1-exp2(-pow(dist*(_Surface>1.5?.011:.02),1.66));
                c=lerp(c,_Mist.rgb,haze);
            }else if(_Surface<3.5){
                // UV2 stores the Blender material index and the signed distance to its inset edge.
                p=i.pos-GetObjectToWorldMatrix()._m03_m13_m23;
                float finish=round(i.panel.x);
                float side=abs(p.x);
                float depth=-i.panel.y;
                float aa=clamp(fwidth(depth)*.65,.0007,.006);
                if(finish==1)base=float3(.87,.89,.92);
                if(finish==6)base=float3(.011,.014,.021);
                if(finish==23)base=lerp(float3(.011,.014,.021),float3(.86,.9,.96),smoothstep(.047,.66,base.r));
                if(finish==7){
                    // Preserve the silver door graphic without letting the white paint bleed into the black panels at lower mip levels.
                    float vinyl=smoothstep(.79,.835,side)*(1-smoothstep(.805,.862,abs(p.z)))*smoothstep(.327,.391,p.y)*(1-smoothstep(.705,.754,p.y));
                    base=lerp(float3(.014,.017,.023),base,vinyl);
                    base.r=min(base.r,base.g*1.06);
                }
                // Filter the two-tone break across both sides of the Blender paint seam.
                if((finish==1 || finish==7 || finish==6) && abs(i.border.x)<.03 && p.y<1.027){
                    float w=clamp(fwidth(i.border.x)*.80,.0007,.007);
                    float coat=smoothstep(-w,w,i.border.x);
                    base=lerp(float3(.014,.017,.023),float3(.87,.89,.92),coat);
                }
                float sky=smoothstep(-.07,.46,reflected.y);
                float trees=.5+.5*sin(6*reflected.x+reflected.z*9+_Car.w*.24);
                float3 reflection=float3(.49,.67,.95)*(.018+.054*trees)*sky;
                reflection+=float3(.36,.54,.84)*(.1+.11*light)*exp(-abs(reflected.y-.14)*18);
                float3 gloss=reflection*(.25+rim*.78)+float3(.14,.21,.32)*rim*.44;
                gloss*=1-.47*smoothstep(1.54,1.8,p.z)*(1-smoothstep(.49,.64,p.y));
                float3 ambient=float3(.93,.98,1.05)*(.31+.42*moon+.15*light);
                c=base*ambient+gloss;
                if(finish==3 || finish==12 || finish==13 || finish==18){
                    float3 glazing=reflection;
                    if(finish==12){
                        float band=smoothstep(.9,1.32,p.y);
                        glazing=lerp(float3(.014,.022,.034),float3(.076,.11,.16),band)*(.84+.14*trees);
                    }
                    if(finish==13 || finish==18){
                        float band=smoothstep(.97,1.3,p.y+.055*p.z);
                        glazing=lerp(float3(.004,.009,.015),float3(.065,.089,.135),band)*(.7+.30*trees);
                        if(finish==18)glazing*=.6;
                    }
                    c=float3(.004,.009,.019)+glazing*(.74+rim)+float3(.058,.092,.15)*rim;
                    if(finish==3){
                        float wire=abs(frac((p.z-.33*p.x*p.x)*16)-.5);
                        c+=.012*(1-smoothstep(.015,.11,wire));
                    }
                }
                if(finish==14){
                    float edgeLight=1-smoothstep(.001,.008,abs(depth-.006));
                    c=float3(.69,.81,.97)*(.052+1.12*edgeLight+.12*trees)+reflection;
                }
                if(finish==2 || finish==15)c=float3(.003,.004,.007)+reflection*.12;
                if((finish==7 || finish==2 || finish==4 || finish==5) && depth>-.014 && p.z< -1.64 && p.y>.7){
                    float guide=1-smoothstep(.008-aa,.008+aa,abs(depth-.026));
                    float ribs=.5+.5*cos((side-.265*p.z)*162);
                    float3 lens=float3(.147,.002,.008)*(.78+.38*ribs)+float3(.024,.011,.013)*smoothstep(.80,.91,p.y);
                    lens+=float3(2.9,.042,.018)*guide+float3(.29,.004,.001)*exp(-abs(depth-.026)*60);
                    float3 seal=float3(.008,.004,.009)+reflection*.07;
                    float3 edge=lerp(seal,lens,smoothstep(.008-aa,.008+aa,depth));
                    c=lerp(float3(.018,.021,.026)*ambient+gloss,edge,smoothstep(-aa,aa,depth));
                }
                // The rear insert has a graphite lip and a recessed, fine stainless mesh.
                if(p.z< -1.97 && p.y<.537 && side<.64 && p.y>.328){
                    float3 back=float3(.003,.004,.006);
                    float3 edge=float3(.075,.092,.114)*(.42+moon*.34+light*.31);
                    float3 surround=lerp(back,edge,smoothstep(-.009,-.004,depth));
                    if(depth>-.012){
                        float3 screen=hexScreen(p.xy,.029,light)*.86;
                        float3 panel=lerp(surround,screen,smoothstep(.001,.013,depth));
                        c=lerp(c,panel,smoothstep(-.014,-.01,depth));
                    }
                }
                if(p.z< -2.10 && p.y>.52 && p.y<.672 && side<.237){
                    float d=roundBox(float2(p.x,p.y-.592),float2(.198,.055),.012);
                    float3 plate=lerp(float3(.025,.032,.041),float3(.129,.144,.164),1-smoothstep(.001,.005,abs(d+.006)));
                    if(finish==22)plate=lerp(plate,float3(.85,.91,1),smoothstep(.04,.78,base.r));
                    plate+=.18*(1-smoothstep(.003,.007,length(float2(side-.168,p.y-.592))));
                    c=lerp(c,plate,1-smoothstep(-.003,.001,d));
                }
                // The red strip sits inside a dark gasket, with a controlled edge even in long shots.
                if(p.z< -1.71 && side>.54 && p.y>.40 && p.y<.65){
                    float d=-i.border.y;
                    float w=clamp(.68*fwidth(d),.0009,.007);
                    float3 surround=float3(.014,.018,.026)*ambient+gloss*.36;
                    float3 gasket=float3(.003,.004,.006)+reflection*.07;
                    float3 marker=float3(.23,.002,.006)+float3(1.04,.018,.008)*smoothstep(.006,.015,d);
                    float3 unit=lerp(gasket,marker,smoothstep(.003-w,.003+w,d));
                    unit=lerp(surround,unit,smoothstep(-.005-w,-.005+w,d));
                    c=lerp(c,unit,smoothstep(-.049,-.014,d));
                }
                // Intake masks follow the actual inset faces. Fade the close-up detail at distance.
                if(finish==8 || finish==9){
                    float3 inset=float3(.001,.002,.003);
                    if(finish==8){
                        inset=hexScreen(p.xy,.041,light);
                    }else{
                        float vane=frac((p.y-.347)/.041+.5);
                        inset+=float3(.08,.097,.124)*(1-smoothstep(.01,.155,abs(vane-.46)));
                    }
                    float3 lip=float3(.025,.031,.043)*(.51+.35*moon)+reflection*.14;
                    c=lerp(lip,inset,smoothstep(.005,.022,depth));
                }
                if(finish==10 || finish==16 || finish==17){
                    float2 optics=float2(length((float2(side,p.y)-float2(.699,.679))*float2(.84,1)),
                                         length((float2(side,p.y)-float2(.578,.643))*float2(.88,1)));
                    float radius=min(optics.x/.032,optics.y/.023);
                    float guide=(1-smoothstep(.004-aa,.006+aa,abs(depth-.015)))*smoothstep(-.004,.004,.658+.265*(side-.634)-p.y);
                    float ring=1-smoothstep(.025,.128,abs(radius-.96));
                    float lens=1-smoothstep(.12,.82,radius);
                    c=float3(.006,.011,.021)+reflection*.34+float3(.10,.14,.2)*exp(-radius*radius);
                    c+=float3(.73,.90,1.1)*(guide*1.34+ring*.68+lens*2.85);
                }
                // Trim materials share the same cool reflections as the window surrounds.
                if(finish==34){
                    float glint=1-smoothstep(.001,.008,abs(depth-.011));
                    c=float3(.70,.83,1)*(.13+.95*glint+.18*trees)+reflection;
                }
                if(finish>=24 && finish<=27){
                    float2 tip=float2((side-.505)/.071,(p.y-.26)/.054);
                    float angle=atan2(tip.y,tip.x);
                    float shine=.5+.5*cos(2*angle+.72);
                    float3 steel=float3(.71,.81,.95);
                    float r=length(tip);
                    if(finish==24)c=steel*(.03+.19*pow(shine,4)+.06*saturate(tip.y))*(.42+.58*smoothstep(-.07,-.002,-depth));
                    if(finish==25)c=steel*(.29+.56*shine+.15*light+.22*exp(-abs(r-.962)*60));
                    if(finish==26)c=steel*(.025+.14*shine)*smoothstep(-.033,.013,-depth);
                    if(finish==27)c=float3(.001,.0015,.002)+.016*steel*shine*smoothstep(-.088,-.023,-depth);
                }
                if(finish==28 || finish==29){
                    float h=(p.y-.824+.045*(p.z+.502))/.018;
                    float band=exp(-abs(h-.43)*3.9);
                    float shine=.096+.4*smoothstep(-.06,.32,h)+.78*band+.12*exp(-abs(h+.74)*5);
                    float3 chrome=float3(.76,.86,1)*shine*(.85+.22*trees);
                    chrome*=.43+.57*smoothstep(.001,.006,depth);
                    float3 socket=lerp(float3(.009,.014,.021)+reflection*.19,chrome,smoothstep(-aa,aa,depth));
                    float3 paint=lerp(float3(.014,.017,.023),float3(.87,.89,.92),smoothstep(-.001,.001,i.border.x));
                    c=lerp(paint*ambient+gloss,socket,smoothstep(-.0055,-.003,depth));
                }
                if(finish==30 || finish==31){
                    float3 steel=float3(.8,.88,1)*(.32+.5*moon+.23*light);
                    float emblemY=p.z>0 ? .855+.90*(1.971-p.z) : p.y;
                    float bar=roundBox(float2(side-.02,emblemY-.857),float2(.006,.027),.002);
                    float center=roundBox(float2(p.x,emblemY-.857),float2(.022,.005),.002);
                    float d=min(bar,center);
                    float silver=max(1-smoothstep(-.001,.001,d),1-smoothstep(.008,.010,depth));
                    float3 chrome=steel*(.79+.55*exp(-abs(emblemY-.866)*59)+.25*trees);
                    c=lerp(float3(.004,.008,.015)+reflection*.14,chrome,silver*smoothstep(-.0005,.002,depth));
                }
                if(side>.797 && p.z>.105 && p.z<.39 && p.y>.87 && p.y<1.09){
                    float foot=roundBox(float2(p.z-.267,p.y-.947),float2(.085,.041),.035);
                    float stem=min(foot,max(.938-p.y,.844-side));
                    float3 shell=float3(.008,.011,.016)+reflection*.43+float3(.044,.061,.08)*rim;
                    float shape=roundBox(float2(side-.942,p.y-.995-.18*(side-.942)),float2(.075,.044),.023);
                    float plane=.207-.33*(side-.94)+.107*(p.y-.99);
                    float glass=max(shape,p.z-plane);
                    float3 silver=float3(.035,.063,.095)+reflection*.44+float3(.11,.15,.19)*smoothstep(.935,1.07,p.y);
                    shell=lerp(shell,silver,1-smoothstep(-.002,.001,glass));
                    if(finish==32 || finish==35)c=float3(.87,.89,.92)*ambient+gloss;
                    c=lerp(c,shell,1-smoothstep(-.002,.001,stem));
                }
                // Signed distance to the door cut is in the second border channel on the door panels only.
                if((finish==33 || finish==1 || finish==7 || finish==6) && side>.729 && abs(p.z)<.84 && p.y<1.01){
                    float gap=abs(i.border.y);
                    float w=clamp(fwidth(i.border.y)*.63,.00085,.006);
                    float groove=1-smoothstep(.004-w,.004+w,gap);
                    float roll=1-smoothstep(.001,.003+w,abs(i.border.y-.0065));
                    c=lerp(c+float3(.063,.077,.095)*roll,float3(.001,.0016,.0026),groove);
                }
                float2 axle=float2(p.y-.355,p.z-(p.z>0?1.195:-1.249));
                float wheel=length(axle);
                if(side>.881 && wheel<.348){
                    float3 tyre=float3(.006,.009,.014)+reflection*.14;
                    tyre+=.014*exp(-abs(wheel-.291)*220)+.011*exp(-abs(wheel-.32)*225);
                    float3 face=tyre;
                    if(wheel<.269)face=alloyWheel(axle,wheel,_Car.w,light);
                    c=lerp(c,face,1-smoothstep(.333,.348,wheel));
                }
            }else{
                // Project the print onto the tilted Rodin dial faces in millimetres.
                float3 q=i.pos-GetObjectToWorldMatrix()._m03_m13_m23;
                // Correct the perspective across the moulded lips between adjoining dials.
                float3 eye=q+(_WorldSpaceCameraPos-i.pos);
                float cameraPlane=eye.z-.55*eye.y;
                float projection=cameraPlane/min(-.01,cameraPlane-(q.z-.55*q.y));
                float2 face=lerp(eye.xy,q.xy,projection)*float2(1000,1110);
                float2 uv=face/float2(360,180)+.5;
                float ink=saturate((SAMPLE_TEXTURE2D(_DialPrint,sampler_DialPrint,uv).r-.054)*1.07);
                float w=clamp(.62*length(fwidth(face)),.18,1.7);
                float3 ice=float3(.69,.84,1);
                float3 red=float3(1,.021,.053);
                c=base*float3(.43,.56,.73)*(.54+.32*moon+.54*light);
                c+=float3(.12,.22,.32)*rim*(.2+.25*light);
                c+=float3(.83,.018,.045)*smoothstep(.035,.21,base.r-base.g);
                // Upper row of Cockpit is fixed to the tilted wheel, lower row to the fascia.
                float3 mm=q*1000;
                float2 steering=float2(mm.x+32,dot(mm.yz+float2(77,258),float2(.92866,.37092)));
                float depth=dot(mm.yz+float2(77,258),float2(.37092,-.92866));
                float insert=0;
                if(abs(depth)<70 && abs(steering.x)<193 && abs(steering.y)<110){
                    float2 at=steering*float2(1,-.9)+float2(256,49);
                    insert=(1-smoothstep(170,190,abs(steering.x)))*(1-smoothstep(92,103,-steering.y))*(1-smoothstep(46,60,steering.y));
                    float3 controls=SAMPLE_TEXTURE2D(_Cockpit,sampler_Cockpit,at/float2(512,-256)+float2(0,1)).rgb;
                    c=lerp(min(c,ice*.019),controls*(.74+.25*light+.12*moon)+ice*(.006*rim+.008*moon),insert);
                }
                // Flush speaker grille on the reprofiled upper dash.
                if(mm.y>88 && mm.z>75 && mm.z<340){
                    float2 speaker=mm.xz-float2(353,219);
                    float edge=roundBox(speaker,float2(105,88),19);
                    float grille=hexScreen(speaker,4,light).r;
                    float3 satin=ice*(.014+.28*grille+.014*exp(-abs(edge+3)*.66));
                    c=lerp(c,ice*(.072+.012*light),1-smoothstep(18,70,edge));
                    c=lerp(c,satin,1-smoothstep(-.8,.8,edge));
                }
                // Align print across the recessed vanes, accounting for camera parallax.
                float2 forward=float2(.415,-.91);
                float2 up=float2(.91,.415);
                float2 board=float2(mm.x,dot(mm.yz,up));
                float bd=dot(mm.yz,forward);
                if(bd<108 && bd>-60 && board.x> -351 && board.x<540){
                    float surround=smoothstep(26,56,bd)*(1-smoothstep(-42,-21,board.y));
                    c=lerp(c,ice*(.006+.012*moon+.007*rim),surround);
                    bool left=board.x<0;
                    float2 origin=left?float2(-274,-57):float2(356,-176);
                    float2 viewer=float2(eye.x,dot(eye.yz,up))*1000;
                    float vz=dot(eye.yz,forward)*1000;
                    float2 slot=lerp(viewer,board,(vz-(left?68:57))/(vz-bd))-origin;
                    float2 edge=abs(slot)-(left?float2(69,48):float2(158,40));
                    float cover=1-smoothstep(0,5,max(edge.x,edge.y));
                    float2 at=slot*float2(1,-1)+float2(left?76:336,200);
                    float3 grille=SAMPLE_TEXTURE2D(_Cockpit,sampler_Cockpit,at/float2(512,-256)+float2(0,1)).rgb;
                    c=lerp(c,grille*(.69+.25*light+.13*moon),cover);
                    // Suppress the old painted rocker along the right bezel of the display.
                    float bezelMask=1-smoothstep(0,6,roundBox(board-float2(503,-27),float2(19,74),5));
                    c=lerp(c,float3(.002,.003,.005),bezelMask);
                    if(board.x>192 && board.y> -121 && bd<49){
                        float2 fascia=lerp(viewer,board,(vz-18)/(vz-bd));
                        float2 glass=fascia-float2(345,-23);
                        float bezel=roundBox(glass,float2(131,79),6);
                        float sheen=saturate(.45+glass.y*.005-glass.x*.001);
                        float3 panel=float3(.002,.004,.008)+ice*(.016*sheen*sheen+.023*exp(-abs(bezel)*.76));
                        c=lerp(c,panel,1-smoothstep(2,7,bezel));
                        float2 buttons=fascia-float2(492,-29);
                        float2 strip=float2(474,73)+buttons*float2(1.4,-1);
                        float3 keys=SAMPLE_TEXTURE2D(_Cockpit,sampler_Cockpit,strip/float2(512,-256)+float2(0,1)).rgb;
                        c=lerp(c,keys,1-smoothstep(0,2,roundBox(buttons,float2(14,64),4)));
                    }
                }
                // Dash UV2 holds the grip mask and depth around the leather cross-section.
                if(i.panel.x>0){
                    float2 hub=steering*.001;
                    float angle=atan2(hub.x,hub.y);
                    float marker=abs(angle)*223;
                    float aa=clamp(fwidth(marker)*.6,.12,1.4);
                    float3 leather=float3(.004,.006,.01)+ice*(.022*rim+.016*moon+.013*light*moon);
                    float glint=pow(saturate(dot(n,normalize(float3(-.35,.58,-.79)))),16);
                    leather+=ice*glint*(.013+.011*light);
                    // Recessed inner seam with short red stitches, softened in the wide shot.
                    float seam=length(hub)*1000-206.5;
                    float pitch=frac(angle*24.83+.5)-.5;
                    float stitch=1-smoothstep(.21,.41,abs(pitch));
                    float inside=smoothstep(.15,.46,i.panel.y);
                    leather*=1-.48*inside*exp(-abs(seam)*1.4);
                    leather+=red*.135*inside*stitch*(1-smoothstep(.46-aa,.46+aa,abs(seam)));
                    float stripe=1-smoothstep(5.8-aa,5.8+aa,marker);
                    float3 band=lerp(leather,red*(.32+.41*moon)+ice*.032*glint,stripe);
                    band*=1-.44*exp(-abs(marker-6.2)*1.9);
                    c=lerp(c,band,i.panel.x*(1-insert));
                }
                if(abs(q.z-.6*q.y)<.047 && abs(face.x)<182 && abs(face.y+7)<87){
                    float2 center=face+float2(0,6);
                    float r=length(center);
                    float2 local=float2(abs(face.x)-105,face.y+14);
                    float radius=length(local);
                    float3 carbon=float3(.002,.004,.008);
                    float3 trim=ice*(.04+.31*pow(abs(.46*local.x+.89*local.y)/max(radius,1),4));
                    float3 dial=carbon+ice*.005*saturate(.6+face.y*.01);
                    if(radius<54){
                        bool tach=face.x<0;
                        float a=atan2(-local.x,local.y);
                        float t=(a+2.56)/3.448;
                        float grad=t*(tach?8:4);
                        float major=abs(frac(grad+.5)-.5)*(.431*radius);
                        float minor=abs(frac(grad*5+.5)-.5)*(.0862*radius);
                        float3 luminous=lerp(ice,red,tach?smoothstep(.818,.828,t):smoothstep(.832,.844,t));
                        float arc=step(-.007,t)*step(t,1.007);
                        float marks=max(1-smoothstep(.85-w,.85+w,major),
                            (1-smoothstep(.42-w,.42+w,minor))*smoothstep(40-w,40+w,radius)*.68);
                        marks*=smoothstep(36.4-w,36.4+w,radius)*(1-smoothstep(44-w,44+w,radius));
                        float ring=1-smoothstep(.48-w,.48+w,abs(radius-45.6));
                        float3 surface=carbon+ice*(.003+.012*exp(-abs(radius-43)*.11));
                        surface+=luminous*arc*(marks+.57*ring+.035*exp(-abs(radius-45)*.24));
                        surface+=ink*lerp(ice*.65,luminous,smoothstep(23,25,radius));
                        // The rev counter rises with the same speed as the digital display.
                        float value=tach?(_Kmh*.0323/8):.32;
                        float theta=-2.56+3.448*value;
                        float2 dir=float2(sin(theta),cos(theta));
                        float reach=dot(float2(-local.x,local.y),dir);
                        float needleDist=abs(dot(local,dir.yx));
                        float width=1.15-.021*reach;
                        float needle=1-smoothstep(-w,w,max(needleDist-width,abs(reach-16)-26));
                        surface=lerp(surface,red*1.5,needle*(1-ink));
                        surface+=red*(.16*exp(-needleDist*.48)*step(0,reach)*step(reach,42));
                                                float edge=exp(-abs(radius-49.2)*.9);
                        surface=lerp(surface,trim*(.29+edge)+ice*.05*edge,smoothstep(47.5,48.5,radius));
                        surface=lerp(surface,trim,1-smoothstep(5,6,radius));
                        surface=lerp(surface,carbon+ice*.014,1-smoothstep(3.4,4.2,radius));
                        dial=lerp(dial,surface,1-smoothstep(52,54,radius));
                    }
                    if(r<66){
                        float a=atan2(center.x,center.y);
                        float t=(a+2.39)/4.78;
                        float marks=abs(frac(t*60+.5)-.5);
                        float major=abs(frac(t*12+.5)-.5);
                        float fill=1-smoothstep(_Kmh/240-.002,_Kmh/240+.002,t);
                        float arc=step(-.002,t)*step(t,1.002);
                        float ticks=(1-smoothstep(.28,.39,marks))*smoothstep(47,48,r)*(1-smoothstep(52,53,r));
                        float border=1-smoothstep(.6-w,.6+w,abs(r-54.4));
                        float3 tint=lerp(float3(.46,.75,1),red,smoothstep(.66,.85,t));
                        float3 surface=carbon+ice*(.002+.013*exp(-abs(r-52)*.15));
                        surface+=tint*arc*((.14+.79*fill)*ticks+border*.45);
                        surface+=ice*arc*(1-smoothstep(.016,.044,major))*smoothstep(44,45,r)*(1-smoothstep(47,48,r));
                        surface+=ink*(face.y<0?red:ice*.74);
                        surface+=ice*.25*exp(-abs(r-60)*1.2)*(.55+.45*sin(a*3));
                        dial=lerp(dial,surface,1-smoothstep(62,66,r));
                    }
                    float extent=min(radius-62,r-75);
                    c=lerp(c,dial,1-smoothstep(2,10,extent));
                }

            }
            return half4(c,1);
        }
        ENDHLSL
    }
 }
}

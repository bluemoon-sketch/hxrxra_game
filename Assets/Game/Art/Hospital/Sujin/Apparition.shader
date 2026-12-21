Shader "Horora/Sujin Apparition" {
    Properties {
        [MainTexture] _BaseMap ("Rodin Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Surface", 2D) = "bump" {}
        [NoScaleOffset] _Expressions ("Shared face", 2D) = "white" {}
        [NoScaleOffset] _GrinMap ("Smile / lunge", 2D) = "white" {}
        [NoScaleOffset] _FaceMap ("Face light thresholds",2D)="black"{}
        [NoScaleOffset] _ActorLUT ("Actor lighting",2D)="white"{}
        _Smile ("Smile", Range(0,1)) = 0
        _Scream ("Lunge", Range(0,1)) = 0
        _Visibility ("Visibility", Range(0,1)) = 1
        _Glow ("Spectral haze", Range(0,2)) = .37
        _FloorY ("Floor elevation", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../../ActorToon.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Expressions); SAMPLER(sampler_Expressions);
            TEXTURE2D(_GrinMap); SAMPLER(sampler_GrinMap);
            CBUFFER_START(UnityPerMaterial)
              float _Visibility, _Glow, _FloorY, _Scream, _Smile;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 uv : TEXCOORD4;
                float4 tangent : TEXCOORD5;
                float fog : TEXCOORD2;
                float height : TEXCOORD3;
                float4 portrait : TEXCOORD6;
            };
            Varyings Vert(float4 p : POSITION, float3 normal : NORMAL, float4 tangent : TANGENT,
                          float2 uv : TEXCOORD0, float2 face : TEXCOORD1, float2 depth : TEXCOORD2) {
                Varyings o;
                o.portrait=float4(face,depth)*float4(1000,1000,1000,1);
                o.world=TransformObjectToWorld(p.xyz);
                // Let the chin follow the opening lips without moving the neck seam.
                float3 q=o.portrait.xyz;
                float jaw=step(1.5,depth.y)*smoothstep(12,78,q.z)*(1-smoothstep(46,89,abs(q.x-9)));
                jaw*=1-smoothstep(-52,21,q.y);
                o.world.y-=jaw*lerp(.012*_Smile,.038,_Scream);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.uv=uv;
                o.tangent=float4(TransformObjectToWorldDir(tangent.xyz),tangent.w*GetOddNegativeScale());
                o.fog=ComputeFogFactor(o.pos.z);
                // The skinned renderer follows the hips. Fade relative to the floor.
                o.height=o.world.y-_FloorY;
                return o;
            }
            float Fleck(float2 p) {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float Stain(float2 p) {
                float2 u=frac(p);
                u=u*u*(3-2*u);
                p=floor(p);
                return lerp(lerp(Fleck(p),Fleck(p+float2(1,0)),u.x),
                            lerp(Fleck(p+float2(0,1)),Fleck(p+1),u.x),u.y);
            }
            // Bind-space mottling follows the skin through the neck turn and the reach.
            half3 SkinTone(float3 bind, float pixel, bool head) {
                float2 p=bind.xy+float2(.38,-.24)*bind.z;
                float wash=Stain(p*.018);
                float2 q=bind.xy+float2(-.52,.33)*bind.z;
                float2 crossgrain=float2(.8*q.x-.6*q.y,.6*q.x+.8*q.y);
                float patches=Stain(crossgrain*.048+wash*1.7);
                float detail=1-smoothstep(1,4,pixel);
                float grit=lerp(.5,Stain(p*.21+patches*1.7),detail);
                float specks=lerp(.5,Stain(crossgrain*.67+wash),detail);
                float dirt=.44*wash+.32*patches+.18*grit+.06*specks;
                float bruising=smoothstep(.34,.78,dirt);
                float soot=smoothstep(.59,.82,dirt+.22*(specks-.5));
                float flecks=smoothstep(.77,.95,specks);
                float edges=head ? smoothstep(32,93,abs(bind.x-9)) : 0;
                half3 ash=lerp(half3(.51,.50,.48),half3(.235,.19,.21),bruising);
                return ash*(1-.68*soot-.25*flecks)*(1-.29*edges);
            }

            // Rest coordinates in millimetres keep both portraits registered through the neck turn.
            half3 Expression(half3 lit, half3 base, float3 bind, float3 normal, half3 faceShade) {
                float2 p=bind.xy-float2(9,0);
                float face=smoothstep(36,94,bind.z)*(1-smoothstep(60,94,abs(p.x)));
                face*=smoothstep(-63,-42,p.y)*(1-smoothstep(115,148,p.y));

                // The bangs cross the projection above the sockets.
                float fringe=bind.z+.003*p.x*p.x-.18*(p.y-120);
                float hair=smoothstep(-.003,.003,base.r-base.g);
                if(p.x<0)hair=max(smoothstep(138,142,fringe),hair*smoothstep(43,57,-p.x));
                face*=1-hair*smoothstep(91,101,p.y);
                // Both eyes stay registered to the same skin. The atlas coordinates
                // below are pixels from the top left, with the eyes 291 px apart.
                float2 portrait=float2(512,454)+float2(3.23*p.x,(84-p.y)*3.27-.05*p.x);
                // Move the two lip lines together during the smile, avoiding a double mouth.
                float2 lip=portrait-float2(512,746);
                float lips=(1-smoothstep(112,186,abs(lip.x)))*(1-smoothstep(43,92,abs(lip.y+12)));
                float lift=lips*(12+.10*lip.x+.0015*lip.x*lip.x);
                float smile=_Scream>.5?0:_Smile;
                float2 uvFace=float2(portrait.x,1024-portrait.y-lift*smile)/1024;
                half3 skin=SAMPLE_TEXTURE2D(_Expressions,sampler_Expressions,uvFace).rgb;

                // The mouth atlas has a 512x256 smile above a 512x512 open jaw.
                // Blend only the lips and creases so the cheek markings stay still.
                if(_Scream>.5) {
                    float2 q=float2(p.x*3.68,(-p.y-13)*4.6);
                    float edge=length(float2(q.x/218,(q.y+2)/159));
                    float mask=(1-smoothstep(.80,1.08,edge))*smoothstep(-49,-38,p.y);
                    float2 uv=clamp((float2(256,256)+float2(q.x,-q.y))/float2(512,768),.005,float2(.995,.66));
                    half3 bite=SAMPLE_TEXTURE2D(_GrinMap,sampler_GrinMap,uv).rgb;
                    bite*=lerp(half3(1,.90,.84),half3(.85,.56,.54),smoothstep(96,195,q.x));
                    skin=lerp(skin,bite,mask);
                } else if(_Smile>0) {
                    float2 q=lip-float2(0,lift*(1-smile));
                    // Follow the crooked lip line, keeping the corners pinned as the jaw drops.
                    float span=1-smoothstep(40,136,abs(q.x));
                    float gap=span*(7+25*smile*smile);
                    float lipY=q.y+12+.10*q.x+.0015*q.x*q.x-.24*gap;
                    q.y-=.24*gap+clamp(lipY/max(1,gap),-1,1)*(gap-7*span);
                    float2 uv=clamp((float2(256,640)+float2(q.x,-q.y))/float2(512,768),float2(.005,.674),.995);
                    half3 grin=SAMPLE_TEXTURE2D(_GrinMap,sampler_GrinMap,uv).rgb;
                    // Reveal the rush teeth between the moving lips. Keep the upper row
                    // anchored to the top lip so the teeth never stretch with the opening.
                    float row=clamp(lipY+gap,0,2*gap);
                    float jawY=423+row*1.85+smoothstep(.56,1,row/max(1,2*gap))*(202-3.7*gap);
                    float2 teethUV=float2(256+1.14*q.x,768-jawY)/float2(512,768);
                    half3 teeth=SAMPLE_TEXTURE2D(_GrinMap,sampler_GrinMap,teethUV).rgb;
                    float enamel=smoothstep(-1,2,gap-abs(lipY))*smoothstep(0,.18,span);
                    grin=lerp(grin,teeth*1.45,enamel);
                    skin=lerp(skin,grin,lips*smoothstep(0,.55,smile));
                }
                float key=saturate(.55+.46*dot(normalize(normal),normalize(float3(.6,.84,.52))));
                skin*=.86+.31*key;
                return lerp(lit,skin*faceShade,face);
            }

            // A tapered vessel with a soft fringe under the skin. Integrate thin
            // tips over the pixel footprint so they fade instead of flickering.
            float Vessel(float2 p, float2 a, float2 b, float width, float pixel) {
                float2 axis=b-a;
                float t=saturate(dot(p-a,axis)/dot(axis,axis));
                float d=length(p-a-axis*t);
                float r=width*lerp(1,.12,t);
                float core=1-smoothstep(0,r*1.6+pixel*.65,d);
                float haze=1-smoothstep(0,r*4+pixel,d);
                return (.77*core+.23*haze)*saturate(2*r/pixel);
            }
            float Veins(float3 bind, bool head, float pixel) {
                float2 p=bind.xy;
                float side=sign(p.x-6);
                float2 bend=float2(Stain(p*.068),Stain(p*.057+17))-.5;
                float2 fine=float2(Stain(p*.22+6),Stain(p*.24))-.5;
                float strength=0;
                if(head) {
                    // Fan out from the temples, under the eyes and along the jaw.
                    p.x=abs(p.x-9);
                    p.y+=side*(9-.08*p.x);
                    p+=bend*6+fine*2;
                    strength=Vessel(p,float2(83,86),float2(55,30),1.32,pixel);
                    strength=max(strength,Vessel(p,float2(71,62),float2(77,37),.84,pixel));
                    strength=max(strength,Vessel(p,float2(63,46),float2(39,34),.89,pixel));
                    strength=max(strength,Vessel(p,float2(53,41),float2(47,27),.59,pixel));
                    strength=max(strength,Vessel(p,float2(36,63),float2(22,36),1.2,pixel));
                    strength=max(strength,Vessel(p,float2(30,51),float2(40,43),.77,pixel));
                    strength=max(strength,Vessel(p,float2(45,54),float2(34,21),1.06,pixel));
                    strength=max(strength,Vessel(p,float2(40,39),float2(25,28),.72,pixel));
                    strength=max(strength,Vessel(p,float2(69,28),float2(45,-25),1.35,pixel));
                    strength=max(strength,Vessel(p,float2(61,12),float2(27,-51),1.46,pixel));
                    strength=max(strength,Vessel(p,float2(46,-16),float2(48,-39),.81,pixel));
                    strength=max(strength,Vessel(p,float2(37,-32),float2(18,-40),.68,pixel));
                    strength=max(strength,Vessel(p,float2(36,101),float2(9,146),.99,pixel));
                    strength=max(strength,Vessel(p,float2(26,118),float2(5,126),.72,pixel));
                    if(side>0) {
                        strength=max(strength,Vessel(p,float2(20,127),float2(27,153),.85,pixel));
                        strength=max(strength,Vessel(p,float2(27,57),float2(11,81),.91,pixel));
                    } else {
                        strength=max(strength,Vessel(p,float2(60,9),float2(67,-16),1.08,pixel));
                        strength=max(strength,Vessel(p,float2(44,-20),float2(34,-30),.78,pixel));
                    }
                    strength*=smoothstep(19,64,bind.z);
                } else if(bind.y>-250) {
                    // Separate networks follow the two sides of the neck. Vary their
                    // apparent depth independently of the bends to lose the ink outline.
                    float depth=Stain(p*.034+31);
                    p+=float2(Stain(p*.028),Stain(p*.036+8))*12-6;
                    p+=bend*6.4+fine*2.6;
                    strength=Vessel(p,float2(-36,-53),float2(-23,-121),.94,pixel);
                    strength=max(strength,Vessel(p,float2(-30,-86),float2(-9,-113),.55,pixel));
                    strength=max(strength,Vessel(p,float2(-20,-99),float2(-17,-117),.36,pixel));
                    strength=max(strength,Vessel(p,float2(-27,-100),float2(-42,-135),.61,pixel));
                    strength=max(strength,Vessel(p,float2(-34,-116),float2(-31,-142),.38,pixel));
                    strength=max(strength,Vessel(p,float2(-25,-111),float2(-10,-161),.66,pixel));
                    strength=max(strength,Vessel(p,float2(-18,-133),float2(-27,-150),.42,pixel));
                    strength=max(strength,Vessel(p,float2(-21,-124),float2(-1,-139),.37,pixel));
                    strength=max(strength,Vessel(p,float2(-37,-143),float2(2,-166),.75,pixel));
                    strength=max(strength,Vessel(p,float2(-15,-156),float2(-5,-190),.5,pixel));
                    strength=max(strength,Vessel(p,float2(-10,-173),float2(4,-181),.31,pixel));
                    strength=max(strength,Vessel(p,float2(54,-68),float2(25,-109),.72,pixel));
                    strength=max(strength,Vessel(p,float2(40,-88),float2(43,-117),.52,pixel));
                    strength=max(strength,Vessel(p,float2(33,-98),float2(23,-148),.83,pixel));
                    strength=max(strength,Vessel(p,float2(29,-116),float2(8,-131),.48,pixel));
                    strength=max(strength,Vessel(p,float2(18,-124),float2(13,-142),.34,pixel));
                    strength=max(strength,Vessel(p,float2(27,-127),float2(37,-144),.44,pixel));
                    strength=max(strength,Vessel(p,float2(56,-114),float2(23,-168),.57,pixel));
                    strength=max(strength,Vessel(p,float2(38,-145),float2(17,-154),.42,pixel));
                    strength=max(strength,Vessel(p,float2(45,-166),float2(6,-188),.74,pixel));
                    strength=max(strength,Vessel(p,float2(27,-176),float2(16,-204),.46,pixel));
                    strength=max(strength,Vessel(p,float2(19,-181),float2(1,-174),.36,pixel));
                    strength*=.19+.58*depth+.26*bend.x+.12*fine.y;
                } else {
                    // Fainter branches above the blackened fingertips.
                    p.x=abs(p.x);
                    p.y+=side*11;
                    p+=bend*9+fine*2.4;
                    strength=Vessel(p,float2(482,-603),float2(386,-456),1.76,pixel);
                    strength=max(strength,Vessel(p,float2(454,-560),float2(456,-510),1.14,pixel));
                    strength=max(strength,Vessel(p,float2(428,-520),float2(376,-492),1.25,pixel));
                    strength*=.69;
                }
                return strength*(.79+.32*fine.x+.26*bend.y);
            }
            half3 ChalkSkin(half3 lit, half3 base, float paint, float veins, float neckInset, half3 tone) {
                // Use the original cool albedo to separate skin from hair, trim and dark fingers.
                float skin=smoothstep(.005,.027,base.b-base.r)*smoothstep(.007,.038,base.r);
                skin*=smoothstep(.44,.63,base.r/max(base.g,.001));
                float value=1-exp2(-3.2*Luminance(lit));
                // Softer blue edges and an inky core, retaining the original skin lighting.
                half3 pale=tone*value*exp2(-half3(4.2,3.52,2.54)*veins);
                return lerp(lit,pale,max(neckInset,skin*(1-saturate(paint*1.35))));
            }
            float Spatter(float2 p) {
                float2 cell=floor(p);
                float seed=Fleck(cell);
                float2 offset=float2(Fleck(cell+9),Fleck(cell-31));
                float d=length(frac(p)-.16-.68*offset);
                return smoothstep(.53,.92,seed)*(1-smoothstep(.055,.16,d));
            }
            float Trail(float2 p, float distanceDown, float width) {
                float t=-p.y/distanceDown;
                float edge=width*lerp(1,.28,saturate(t));
                float coverage=1-smoothstep(edge*.5,edge+1,abs(p.x));
                return coverage*smoothstep(-.1,.08,t)*(1-smoothstep(.94,1,t));
            }
            // Bind-space millimetres keep the dirt in the cloth through the walk and lunge.
            half3 SoiledUniform(half3 lit, float4 bind) {
                float back=1-smoothstep(-45,45,bind.z);
                float2 p=float2(bind.x-7,bind.y+1600);
                float2 sampleAt=p+bind.z*float2(.32,.15);
                float soak=Stain(sampleAt*.012);
                float mottling=Stain(sampleAt*.038);
                float fibre=Stain(sampleAt*.19);
                float grit=Fleck(floor(sampleAt*.82));
                float dye=.42*soak+.29*mottling+.19*fibre+.10*grit;
                float fray=(mottling-.5)*34+(fibre-.5)*19+(grit-.5)*9;
                // Dried splash at the shoulder, with separate runoff below the collar.
                float2 shoulder=p-lerp(float2(-94,1390),float2(68,1432),back);
                float2 hip=p-lerp(float2(125,925),float2(-127,842),back);
                float slope=lerp(.57,-.64,back);
                float d=length(float2(shoulder.x*.68,shoulder.y-slope*shoulder.x));
                d=min(d,length(shoulder+float2(43,22))*.86);
                float smear=length(float2(hip.x-.37*hip.y,hip.y*.47));
                float cuff=length(float2(abs(p.x)-251,p.y-1320-42*sign(p.x)));
                float hem=1-smoothstep(550,708,p.y+86*(soak-.5)+fray);
                float spread=min(d,min(smear,cuff*1.2));
                float damp=1-smoothstep(12,138,spread+fray);
                float waist=1-smoothstep(0,98,abs(p.y-1090+fray));
                float wear=saturate(.22+.56*hem+.31*damp+.29*waist+1.15*(dye-.37));
                half3 fabric=lit*lerp(half3(1,.97,.88),half3(.23,.16,.11),wear);
                float flow=Stain(float2(sampleAt.x*.084,p.y*.009));
                float2 run=shoulder+float2(5*(mottling-.5)+2*(fibre-.5),0);
                float drips=Trail(run,213,4.2)+Trail(run+float2(19,10*slope),124,2.6)
                    +Trail(run-float2(33,33*slope),174,2.8)+Trail(hip+float2(fray*.14,24),225,4);
                float spots=Spatter(sampleAt*.041)+Spatter(sampleAt*.108+17);
                float splash=1-smoothstep(9,57,spread+fray*1.12+38*(.5-soak));
                float streaks=smoothstep(.57,.82,flow+.26*(fibre-.5));
                // A lighter, rubbed transfer across the opposite shoulder and skirt.
                float2 scuff=p-lerp(float2(63,1185),float2(-68,1304),back);
                float2 skirt=p-lerp(float2(-101,810),float2(97,903),back);
                float rub=min(length(float2(scuff.x+.62*scuff.y,scuff.y*.52)),
                              length(float2(skirt.x-.45*skirt.y,skirt.y*.38)));
                float drag=(1-smoothstep(16,112,rub+fray))*(.32+.54*streaks+.47*mottling);
                // Broken diagonal smears across the belt, lower skirt and other shoulder.
                float2 mark=p-lerp(float2(-71,1024),float2(78,1090),back);
                float2 lower=p-lerp(float2(29,739),float2(-64,704),back);
                float2 seam=p-lerp(float2(149,1440),float2(-148,1432),back);
                float wipe=min(length(float2(mark.x*.53,mark.y+.36*mark.x)),
                               length(float2(lower.x*.63,lower.y-.68*lower.x)));
                wipe=min(wipe,length(float2(seam.x*.66,seam.y-.46*seam.x)));
                float rubbed=(1-smoothstep(4,68,wipe+fray))*(.12+.73*flow+.32*fibre);
                float blot=saturate(splash*.94+hem*.59+streaks*(damp*.62+.43*hem)+1.27*(dye-.51)+drag+rubbed);
                float pigment=saturate(blot+drips*(.45+fibre)+spots*(.51+1.5*damp+drag+rubbed));
                float crust=saturate(.79*pigment+1.45*(dye-.55)+.45*(fibre-.5));
                half3 rust=lerp(half3(.39,.108,.064),half3(.026,.006,.008),crust);
                return lerp(fabric,lit*rust,smoothstep(.03,.94,pigment));
            }
            half3 SoiledCap(half3 lit, float3 bind) {
                // Unfold the sloped crown into the band so stains travel over the brim.
                float2 p=float2(bind.x,bind.y+.34*bind.z);
                float broad=Stain(p*.024);
                float fine=Stain(p*.105);
                float grain=Stain(p*.47);
                float uneven=.47*broad+.33*fine+.20*grain;
                float2 front=bind.xy-float2(66,248);
                float2 back=bind.xz-float2(-65,-133);
                float edge=min(length(float2(front.x-.57*front.y,front.y*.78)),
                               length(float2(back.x+.45*back.y,back.y*.66)));
                float patch=1-smoothstep(9,62,edge+34*(uneven-.5)+12*(grain-.5));
                float spray=Spatter(p*.075)+Spatter(p*.17+4);
                float bleed=Trail(front+float2(3*fine,2),53,2.8)+Trail(front+float2(16+2*fine,6),37,1.5);
                float dirt=saturate(.39+1.28*(uneven-.48)+.21*patch);
                half3 fabric=lit*lerp(half3(.98,.94,.84),half3(.23,.15,.10),dirt);
                float ink=saturate(patch*(.36+.77*fine)+spray*(.59+patch)+bleed+1.6*(uneven-.61));
                half3 stain=lerp(half3(.33,.084,.05),half3(.037,.008,.009),saturate(ink+.6*(grain-.65)));
                return lerp(fabric,lit*stain,smoothstep(.01,.96,ink));
            }
            half4 Frag(Varyings i) : SV_Target {
                float hash=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                float w=smoothstep(.03,.30,i.height);
                clip(_Visibility*lerp(.12,1.01,w)-hash-.0001);
                float3 surface=normalize(i.normal);
                float3 n=surface;
                float3 t=normalize(i.tangent.xyz);
                half3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),.65);
                n=normalize(n*detail.z+t*detail.x+cross(n,t)*i.tangent.w*detail.y);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                n*=dot(n,v)<0?-1:1;
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float3 smoothN=normalize(lerp(surface, n * (dot(n,surface)<0?-1:1), .22));
                smoothN*=dot(smoothN,v)<0?-1:1;
                half key=.5+.5*dot(smoothN,PortraitKey());
                float luminous=smoothstep(.84,.98,c.g);
                float grain=1+.011*sin(dot(i.world,float3(525,1300,80)))+.008*sin(i.world.y*1133);
                half3 tint=c*LightRamp(ROW_GHOST,key,.92).rgb*grain;
                tint+=half3(.28,.78,1)*luminous*.3;
                tint+=half3(.02,.085,.11)*_Glow*(1-w);
                float4 bind=i.portrait;
                float2 faceUV=float2(bind.x-9,84-bind.y)/92;
                half4 faceLight=ReadPortrait(faceUV);
                float pixel=max(.25,.5*length(fwidth(bind.xyz)));
                // Separate cotton from the blue skin and the teal trim.
                if(bind.w<.5 && bind.y>-1070 && bind.y<-67 && abs(bind.x)<353) {
                    float cloth=smoothstep(-.045,.015,c.r-c.b)*smoothstep(.025,.17,c.r);
                    tint=lerp(tint,SoiledUniform(tint,bind),cloth);
                }
                if(bind.w>1.5 && bind.y>80+.68*max(0,bind.z)){
                    float cap=smoothstep(.085,.28,min(c.r,c.g))*smoothstep(-.055,.015,c.r-c.b);
                    tint=lerp(tint,SoiledCap(tint,bind.xyz),cap);
                }
                float paint=0;
                bool head=bind.w>1.5 && bind.y<100+.57*max(0,bind.z);
                float neckWidth=clamp((bind.y+236)*.53+4,0,64);
                bool neck=bind.y<-48 && abs(bind.x-6)<neckWidth;
                bool limbs=bind.y<-870 || (abs(bind.x-7)>177 && bind.y<-220);
                if(neck && !head)
                    paint=1-smoothstep(.51,.66,c.r/max(c.g,.001));
                if(head || neck || limbs) {
                    float veins=0;
                    if(head || neck || (abs(bind.x)>340 && bind.y>-670 && bind.y<-420))
                        veins=Veins(bind.xyz,head,pixel);
                    // In the shadow of the bob, blue neck texels resemble teal fabric.
                    // The throat sits behind the raised collar in the original mesh.
                    float inset=0;
                    if(neck && !head) {
                        inset=smoothstep(80,89,-bind.y-bind.z)*(1-smoothstep(59,64,abs(bind.x-6)));
                        inset*=smoothstep(-138,-120,bind.y)*smoothstep(-41,-26,bind.z);
                    }
                    half3 tone=SkinTone(bind.xyz,pixel,head);
                    if(head) {
                        // Fade the portrait pigment around the cheekbone toward the ear.
                        // Use the original skin mask so hair and uniform stay untouched.
                        float cheek=smoothstep(20,55,abs(bind.x-9))*smoothstep(-19,57,bind.z);
                        cheek*=smoothstep(-64,-26,bind.y)*(1-smoothstep(76,125,bind.y));
                        half3 pigment=lerp(half3(.62,.48,.50),half3(.38,.31,.34),smoothstep(0,60,bind.x));
                        // Reuse a patch below the eye for fine relief on the turned profile.
                        float2 uvSide=float2(371+105*smoothstep(-28,82,bind.x)+bind.z*.92,392+bind.y*.85);
                        half3 flake=SAMPLE_TEXTURE2D_LOD(_Expressions,sampler_Expressions,uvSide/1024,log2(max(1,pixel))).rgb;
                        pigment*=clamp(.58+3.4*Luminance(flake),.62,1.36);
                        tone*=lerp(half3(1,1,1),pigment,cheek);
                        veins*=1-.62*cheek;
                    }
                    tint=ChalkSkin(tint,c,paint,veins,inset,tone);
                    if(head && bind.z>36 && abs(bind.x-9)<94 && bind.y>-65 && bind.y<148) {
                        // Keep the portrait's painted veins and bruises. The shared face ramp
                        // has a sharp pink shadow band that cuts across the forehead and jaw.
                        half cutoff=lerp(faceLight.g,faceLight.r,.0875);
                        half shadow=1-smoothstep(cutoff-.18,cutoff+.18,.38+.24*key);
                        shadow*=1-.86*faceLight.b;
                        half3 shade=LightRamp(ROW_FACE,.94,1).rgb*lerp(1,.68,shadow);
                        tint=Expression(tint,c,bind.xyz,i.normal,shade);
                    }
                }
                float joint=bind.w-2*step(1.5,bind.w);
                float throat=(1-smoothstep(42,70,abs(bind.x-5)))*(1-smoothstep(0,48,abs(bind.y+62)));
                throat*=1-smoothstep(44,71,abs(bind.z+23));
                tint*=1-.6*throat;
                tint=lerp(tint,half3(.074,.069,.068)*(.5+.6*key),saturate(joint));
                tint=InkContour(tint,dot(surface,v),.82)*CostumeGradient(i.height);
                return half4(MixFog(tint,i.fog),1);
            }
            ENDHLSL
        }
    }
}

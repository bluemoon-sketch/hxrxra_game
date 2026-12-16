Shader "Horora/Sujin Apparition" {
    Properties {
        [MainTexture] _BaseMap ("Rodin Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Surface", 2D) = "bump" {}
        _Visibility ("Visibility", Range(0,1)) = 1
        _Glow ("Cold rim", Range(0,2)) = .37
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
              float _Visibility, _Glow, _FloorY;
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
            // Millimetres in the original Rodin portrait, fixed to the skin through the snap.
            half3 Haunt(half3 lit, half3 base, float4 bind, out float paint) {
                float2 p=bind.xy-float2(9,0);
                float side=sign(p.x);
                float x=abs(p.x), y=p.y;
                float coarse=Stain(p*.085);
                float fine=Stain(p*.38);
                float grit=Fleck(floor(p*1.5));
                float blot=.54*coarse+.31*fine+.15*grit;
                float wobble=(blot-.5)*9;
                float2 eye=float2(x-45,y-84-side*1.5);
                float orbit=length(eye*float2(.80,1.1))+wobble;
                float bruise=1-smoothstep(17,44,orbit);
                float face=smoothstep(54,83,bind.z)*(1-smoothstep(77,91,x))*(1-smoothstep(115,148,y));
                half3 skin=lit*lerp(half3(.58,.54,.56),half3(1.09,1.02,.96),blot);
                skin*=lerp(half3(1,1,1),half3(.44,.19,.26),bruise);
                // Soot-black sockets with a small, wet, opal centre.
                float glint=length(eye*float2(.82,1.05));
                float hollow=1-smoothstep(14,26,orbit);
                skin=lerp(skin,half3(.001,.001,.002),hollow*.94);
                skin+=half3(.76,.93,.94)*((1-smoothstep(1.25,3.2,glint))+.14*(1-smoothstep(2,7,glint)));
                float tracks=Stain(float2((x+.12*(y-60)+wobble*.52)*.41,y*.035+side*5));
                float run=(1-smoothstep(7,23,abs(x-51)))*smoothstep(13,56,y+wobble)*(1-smoothstep(56,77,y));
                float tears=run*smoothstep(.26,.71,tracks+.26*blot);
                skin*=1-tears*half3(.78,.95,.94);
                // Dark, uneven gums, aged enamel and broken trails from the lip.
                float mouth=length(float2(x*.41,y-(-4+.0067*x*x)))+wobble*.6;
                float stain=1-smoothstep(17,32,mouth);
                float enamel=smoothstep(.32,.78,base.r)*(1-smoothstep(11,16,y))*(1-smoothstep(15,22,mouth));
                float drip=smoothstep(.53,.78,Stain(float2((p.x+wobble*.28)*.21,y*.015))+.23*fine)
                    *smoothstep(-67,-20,y+wobble)*(1-smoothstep(-18,-6,y))*(1-smoothstep(17,36,x));
                float blood=saturate(stain*(1.25-.68*blot)+drip*.94);
                skin=lerp(skin,skin*half3(.28,.036,.045)+half3(.026,.001,.002)*blot,blood);
                skin=lerp(skin,lit*half3(.74,.60,.44)*(.35+blot),enamel);
                paint=face*max(max(bruise,tears),max(blood,smoothstep(0,.35,enamel)));
                return lerp(lit,skin,face);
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
            half3 ChalkSkin(half3 lit, half3 base, float paint, float veins, float neckInset) {
                // Use the original cool albedo to separate skin from hair, trim and dark fingers.
                float skin=smoothstep(.005,.027,base.b-base.r)*smoothstep(.007,.038,base.r);
                skin*=smoothstep(.44,.63,base.r/max(base.g,.001));
                // The soft shoulder keeps highlights white without flattening the sculpt.
                float value=1-exp2(-5.9*Luminance(lit));
                // Softer blue edges and an inky core, retaining the original skin lighting.
                half3 pale=value*exp2(-half3(4.2,3.52,2.54)*veins);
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
                float3 n=normalize(i.normal);
                float3 t=normalize(i.tangent.xyz);
                half3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),.65);
                n=normalize(n*detail.z+t*detail.x+cross(n,t)*i.tangent.w*detail.y);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                n*=dot(n,v)<0?-1:1;
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float key=saturate(.55+.46*dot(n,normalize(float3(.6,.84,.52))));
                float rim=pow(1-saturate(dot(n,v)),3.2);
                float luminous=smoothstep(.84,.98,c.g);
                float grain=1+.011*sin(dot(i.world,float3(525,1300,80)))+.008*sin(i.world.y*1133);
                half3 tint=c*half3(.77,.94,1.06)*(.28+.84*key)*grain;
                tint+=half3(.32,.79,.88)*rim*_Glow*(.14+sqrt(c.g))*(1-w);
                tint+=half3(.28,.78,1)*luminous*.3;
                tint+=half3(.01,.043,.056)*(1-w);
                float4 bind=i.portrait;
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
                if(bind.y>-92 && bind.y<150 && bind.z>54 && abs(bind.x-9)<92)
                    tint=Haunt(tint,c,bind,paint);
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
                    tint=ChalkSkin(tint,c,paint,veins,inset);
                }
                float joint=bind.w-2*step(1.5,bind.w);
                float throat=(1-smoothstep(42,70,abs(bind.x-5)))*(1-smoothstep(0,48,abs(bind.y+62)));
                throat*=1-smoothstep(44,71,abs(bind.z+23));
                tint*=1-.6*throat;
                tint=lerp(tint,half3(.19,.19,.19)*(.5+.6*key),saturate(joint));
                return half4(MixFog(tint,i.fog),1);
            }
            ENDHLSL
        }
    }
}

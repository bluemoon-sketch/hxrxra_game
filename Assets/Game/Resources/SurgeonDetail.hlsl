// Both the wall reveal and the lit actor use the same undeformed mesh coordinates.
half3 SurgeonEye(float3 d) {
    float2 q=float2(d.x+.42*d.y,d.y-.42*d.x);
    float r=length(q*float2(80,134));
    float core=1-smoothstep(.34,1.02,r);
    float glint=1-smoothstep(.07,.31,length(q*110+float2(.16,-.18)));
    float spill=exp2(-length(q)*110);
    return (half3(2.15,.018,.004)*core+half3(.72,.009,.003)*spill+
            half3(1,.38,.15)*glint)*(1-smoothstep(.018,.041,abs(d.z)));
}

half3 SurgeonEyes(float3 p) {
    return SurgeonEye(p-float3(-.164,2.186,.652))+SurgeonEye(p-float3(-.270,2.137,.618));
}

float surgeonGrain(float2 uv) {
    float3 q=frac(uv.xyx*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}

float surgeonNoise(float2 p) {
    float2 f=frac(p), a=floor(p);
    f=f*f*(3-2*f);
    return lerp(lerp(surgeonGrain(a),surgeonGrain(a+float2(1,0)),f.x),
                lerp(surgeonGrain(a+float2(0,1)),surgeonGrain(a+1),f.x),f.y);
}

// Concave silver, a dark sight hole, a retaining ring and three slotted screws.
half3 SurgeonReflector(float2 q,float dirt,float grain,float brushed) {
    float r=length(q);
    float2 dir=q/max(.001,r);
    float light=dot(dir,float2(.54,.84));
    float stripe=q.y+.36*q.x+.24*r*r;
    float reflection=smoothstep(-.16,.38,stripe)*.28+.09*light*light;
    reflection+=.52*exp2(-55*abs(stripe-.46))+.21*exp2(-30*abs(stripe-.61));
    reflection+=.23*exp2(-19*abs(stripe+.59));
    float edge=abs(r-.845);
    float band=.056+.38*saturate(-light)+.22*pow(abs(light),14);
    float steel=lerp(.056+reflection,band,smoothstep(.816,.843,r));
    steel*=1-.81*exp2(-120*abs(r-.806));
    steel+=.44*exp2(-136*edge)+.27*exp2(-103*abs(r-.955));
    steel*=1-.8*smoothstep(.948,1.035,r);
    steel=lerp(.025+.5*saturate(light),steel,smoothstep(.149,.169,r));
    steel*=.024+.976*smoothstep(.105,.125,r);
    steel+=.18*exp2(-118*abs(r-.158));
    float2 bolt=float2(abs(q.x),q.y)-float2(.77,-.445);
    if(q.y>.4) bolt=q-float2(0,.889);
    float dist=length(bolt);
    float slot=1-smoothstep(.004,.013,abs(dot(bolt,float2(.8,-.6))));
    steel=lerp((.36-4*bolt.y)*(1-.9*slot),steel,smoothstep(.032,.043,dist));
    steel*=1-.85*exp2(-190*abs(dist-.046));
    steel*=.98+.062*brushed+.15*grain;
    return half3(.79,.9,.96)*steel*lerp(half3(1,1,1),half3(.47,.28,.19),dirt);
}

float surgeonVolume(float3 p) {
    float2 stepUV=float2(23,57);
    float2 a=p.xy+stepUV*floor(p.z);
    float f=frac(p.z);
    return lerp(surgeonNoise(a),surgeonNoise(a+stepUV),f*f*(3-2*f));
}

// Cuff planes measured on the four forearms in bind space. Keep the rolled edge
// independent of the blurry colour boundary baked into the original scan.
void SurgeonForearm(float3 p,inout half3 albedo,inout half gloss,inout half metal) {
    bool upper=p.y>1.52;
    float3 cuff,axis;
    if(p.x<0) {
        cuff=upper?float3(-.655,1.753,.516):float3(-.543,1.164,.356);
        axis=upper?float3(-.223,.517,.827):float3(-.143,-.820,.554);
    } else {
        cuff=upper?float3(.736,1.987,.385):float3(.680,1.370,.345);
        axis=upper?float3(.023,.863,.504):float3(.503,-.783,.367);
    }
    float3 d=p-cuff;
    float h=dot(d,axis);
    float radius=length(d-axis*h);
    float mask=(1-smoothstep(.085,.145,radius))*smoothstep(-.266,-.157,h);
    if(mask<=0)return;
    float2 uv=float2(d.x+.57*d.z-.44*d.y,h+.32*d.x);
    float patch=surgeonVolume(d*32);
    float mottling=surgeonVolume(d*97+.6*patch);
    float pores=surgeonVolume(d*385);
    float freckles=smoothstep(.72,.97,pores+.1*(patch-.5));
    float vessel=abs(surgeonVolume(d*20+.30*mottling)-.52);
    float capillary=(1-smoothstep(.004,.043,vessel))*smoothstep(.46,.74,patch);
    float rim=h+.009+.0028*sin(74*uv.x+6*d.z)+.0015*(mottling-.5);
    float fold=rim+.009*sin(41*uv.x+13*h)+.003*patch;
    float creases=sin(240*fold+1.2*patch)*exp2(-19*abs(rim-.031));
    float band=exp2(-245*abs(rim-.004))-.78*exp2(-265*abs(rim-.009));
    float rubber=.90+.17*(pores-.5)+.16*mottling+.16*creases+.88*band;
    rubber+=.08*sin(126*fold+2*patch)*smoothstep(.072,.14,h);
    half3 latex=half3(.014,.015,.020)*rubber;
    float bruise=smoothstep(.26,.83,patch*.6+.4*mottling);
    half3 skin=lerp(half3(.172,.15,.169),half3(.1,.074,.089),bruise);
    skin=lerp(skin,clamp(albedo,half3(.08,.06,.07),half3(.24,.21,.23)),.45*smoothstep(.028,.108,-rim));
    skin*=1+.15*(pores-.5)-.20*freckles;
    skin*=lerp(half3(1,1,1),half3(.80,.71,.79),capillary);
    skin*=1-.53*exp2(-132*abs(rim));
    float glove=smoothstep(-.0007,.0007,rim);
    albedo=lerp(albedo,lerp(skin,latex,glove),mask);
    gloss=lerp(gloss,lerp(.059,.27+.08*band,glove),mask);
    metal*=1-mask;
}

void SurgeonSurface(float3 p,float2 scanUV,inout half3 albedo,inout half gloss,inout half metal) {
    float2 uv=p.xy+p.z*float2(.48,-.62);
    float pixel=max(length(ddx(uv)),length(ddy(uv)));
    float grain=(surgeonNoise(uv*760)-.5)*(1-smoothstep(.0006,.0025,pixel));
    float grime=surgeonNoise(uv*29)*.53+surgeonNoise(uv*97)*.32+grain*.24;
    float dirt=smoothstep(.51,.79,grime);
    float fabric=.08*weave(uv.x*487+uv.y*82)+.095*weave(uv.y*565-uv.x*101);
    // The Blender trim keeps a continuous width and distance coordinate outside
    // the scan's texture square. Thread pitch follows each curved piece.
    float width=abs(frac(scanUV.x)-.5)*2.5;
    float thread=weave(scanUV.y*178);
    float fold=weave(p.y*137);
    float stitch=exp2(-25*abs(width-.699))*smoothstep(-.56,-.09,thread);
    float edge=exp2(-18*abs(width-.9));
    [branch] if(scanUV.x>1) {
        float region=floor(scanUV.x);
        gloss=.2;
        metal=0;
        if(region==16) {
            float section=(frac(scanUV.x)-.5)*2.5;
            float inside=smoothstep(.06,.87,section);
            float dye=.57+.60*surgeonVolume(p*38)+.30*surgeonVolume(p*153);
            float seam=exp2(-65*abs(section+.43))*smoothstep(-.42,.04,thread);
            float crease=exp2(-22*abs(section+.31));
            albedo=half3(.023,.040,.037)*(dye+.62*fabric+.24*grain-.35*crease)*(1-.88*inside)
                  +half3(.051,.060,.048)*seam;
            albedo*=lerp(half3(1,1,1),half3(.54,.38,.31),dirt);
            gloss=.058;
        } else if(region==15) {
            albedo=half3(.019,.033,.032)*(.86+fabric+.35*grain+.29*grime-.28*edge)
                  +half3(.064,.072,.054)*stitch;
            gloss=.065;
        } else if(region>=9) {
            // The glove is continuous across the finger joints, but the instruments
            // are rigid. Keep the scraped finish and grind lines on the metal only.
            if(region<11) {
                float wrinkle=sin(scanUV.y*440+8*grime);
                float latex=.81+.17*grain+.32*grime+.38*width+.045*wrinkle;
                albedo=half3(.013,.014,.018)*latex;
                gloss=.32+.09*width;
            } else if(region==14) {
                albedo=half3(.056,.022,.014)*(.76+.3*grain+.3*grime);
                gloss=.29;
            } else {
                float polish=region==13?.26:(region==12?.98:.78);
                dirt*=.22;
                float scratch=.79+.24*grain+.26*grime+.27*smoothstep(.71,.98,width);
                albedo=half3(.37,.395,.41)*scratch*polish;
                gloss=.46+.29*polish;metal=.86;
            }
        } else if(region==2) {
            float hide=1+.49*grain+.4*(grime-.42)+.5*edge-.53*smoothstep(.93,1,width);
            albedo=half3(.051,.023,.015)*hide+half3(.097,.063,.036)*stitch;
            albedo*=1-.42*exp2(-44*abs(width-.764));
        } else if(region==3 || region==7) {
            float wear=saturate(.065+grime*.29+grain*.16+.24*exp2(-9*abs(width-.70)));
            albedo=half3(.78,.76,.67)*wear*lerp(1,.16,step(7,region));
            gloss=.61;metal=.84;
        } else if(region==8) {
            albedo=half3(.022,.007,.005)*(.54+grime+grain*.5+.13*fold)*(.29+width*width);
            gloss=.04;
        } else if(region==5) {
            float dried=saturate(.43+grime-.25+grain*.22);
            albedo=lerp(half3(.19,.139,.097),half3(.053,.016,.01),dried)*(1+fabric+.4*grain);
            gloss=.064;
        } else {
            albedo=half3(.162,.131,.114)*(1+fabric+.41*grain-.45*stitch);
            gloss=.083;
        }
        albedo*=lerp(half3(1,1,1),half3(.34,.15,.083),dirt);
        return;
    }

    float3 disc=p-float3(-.283,2.243,.737);
    float depth=dot(disc,float3(-.204,-.125,.971));
    float2 q=float2(dot(disc,float3(.979,0,.206)),dot(disc,float3(-.026,.992,.122)))/.067;
    float radius=length(q);
    float brushed=weave(radius*103);
    [branch] if(radius<1.08 && depth>-.026) {
        albedo=SurgeonReflector(q,dirt,grain,brushed);
        if(depth<-.017+.027*radius*radius) albedo*=.16;
        gloss=.67;metal=.91;
        return;
    }

    float3 head=p-float3(-.217,2.164,.635);
    float2 face=float2(head.x+.43*head.y,head.y-.43*head.x);
    float front=smoothstep(.464,.563,p.z)*(1-smoothstep(.148,.19,abs(face.x)));
    float green=smoothstep(.001,.022,albedo.g-albedo.r)*(1-front*(1-smoothstep(.08,.116,face.y)));
    float limb=smoothstep(.385,.49,abs(p.x));
    float tool=limb*smoothstep(.056,.102,albedo.r)*
        max(smoothstep(.704,.786,p.z),(1-smoothstep(1.0,1.10,p.y))*step(0,p.x));
    float glove=limb*(1-smoothstep(.036,.079,albedo.r));
    // The underside of the scrub sleeve is as dark as the scanned rubber.
    // Limit the rubber finish to the hands and forearms.
    float sleeve=smoothstep(1.31,1.40,p.y)*(1-smoothstep(.13,.21,p.z))
                 *(1-smoothstep(1.61,1.72,p.y))*smoothstep(.31,.4,-p.x);
    glove*=1-sleeve;
    float apron=(1-limb)*smoothstep(.12,.255,p.z)*(1-smoothstep(1.90,1.99,p.y))*(1-green);
    float cloth=max(green,apron);
    albedo*=lerp(half3(1,1,1),half3(.62,1.08,.97),green);
    albedo*=lerp(half3(1,1,1),half3(.92,.82,.69),apron);
    albedo*=1+fabric*cloth+.27*grain+.23*(grime-.42);
    albedo*=lerp(half3(1,1,1),half3(.46,.26,.17),dirt*(.51+.36*cloth));
    albedo=lerp(albedo,half3(.013,.014,.016)*(.65+albedo.r*14+.27*grain),glove);
    float tarnish=.69+.18*grain+.09*weave(uv.y*500)+.26*sin(uv.y*62);
    albedo=lerp(albedo,albedo*half3(.69,.87,1.02)*tarnish,tool);
    gloss=.078+.31*glove+.48*tool;
    metal=.82*tool;

    if(abs(p.x)>.427 && p.y>.78)
        SurgeonForearm(p,albedo,gloss,metal);
    if(sleeve>0) {
        float dye=.65+.46*surgeonVolume(p*35)+.22*surgeonVolume(p*211);
        albedo=lerp(albedo,half3(.019,.033,.031)*dye,.70*sleeve);
    }
    if(abs(p.x)>.27 && p.y>1.36 && green>.01) {
        float2 twill=float2(p.x+.63*p.y-.38*p.z,p.z+.74*p.y-.18*p.x);
        float nap=surgeonNoise(twill*197);
        float worn=smoothstep(.50,.83,grime+.19*nap);
        float stitchGrain=.07*weave(202*twill.x)+.06*weave(218*twill.y);
        albedo*=lerp(half3(1,1,1),half3(.65,.48,.37),worn*green);
        albedo*=1+green*(stitchGrain+.27*(nap-.5));
        gloss=lerp(gloss,.068,green);
    }

    float eye=length(float2((abs(face.x)-.063)*.77,face.y));
    float socket=(1-smoothstep(.014,.053,eye))*front;
    albedo*=1-.87*socket;
    float gauze=front*(1-smoothstep(-.033,-.012,face.y))*smoothstep(1.84,1.966,p.y);
    float seam=face.y+.034+.22*abs(face.x)+.004*sin(face.x*53);
    float pleat=weave(seam*68)*.078+.27*exp2(-397*abs(seam+.004))-.38*exp2(-520*abs(seam));
    float stitchLine=exp2(-820*abs(seam+.009))*smoothstep(-.43,.12,weave(face.x*147));
    albedo*=lerp(half3(1,1,1),half3(.78,.77,.68)*(1+pleat+fabric+.31*grain-.46*stitchLine),gauze);
    float fray=surgeonNoise(uv*270);
    float split=abs(face.x-.011+.15*(face.y+.106))-.018;
    float stain=1-smoothstep(.005,.04,abs(split)+.017*(.5-fray));
    stain*=smoothstep(.054,.125,-face.y)*gauze;
    albedo*=lerp(half3(1,1,1),half3(.53,.19,.13),stain*(.51+.47*fray));
    float band=front*smoothstep(.036,.071,face.y)*(1-smoothstep(.091,.11,face.y))*(1-green);
    albedo*=lerp(half3(1,1,1),half3(.57,.37,.28)*(1+.29*grain),band);
    gloss=lerp(gloss,.25,band);
}
// Broad overhead reflections on the flat blades, sharp streaks across bevels.
// Modulate by the incident ward light so the steel goes dark with the room.
half3 SurgeonSteel(half3 lit,float3 p,float2 uv,float3 normalWS,float3 viewWS) {
    float3 ray=reflect(-viewWS,normalWS);
    float crossBlade=(frac(uv.x)-.5)*2.5;
    float edge=abs(crossBlade);
    float finish=uv.x>=13?.37:(uv.x>=12?1.24:1);
    float2 metalUV=float2(crossBlade*.016,uv.y);
    float brush=surgeonNoise(metalUV*float2(1240,26))-.5;
    float cut=surgeonNoise(metalUV*float2(178,910))-.5;
    float wear=surgeonNoise((p.xy+p.z*float2(.34,.64))*43);
    float angle=dot(ray,float3(.29,.80,.52))+.14*crossBlade+1.65*uv.y;
    float band=abs(frac(angle+.28)-.5);
    float footprint=min(.20,fwidth(angle));
    float reflection=.13+.53*smoothstep(.23,.48,band)+.21*saturate(ray.y+.25);
    reflection+=1.46*(1-smoothstep(.028,.074+footprint*.5,band));
    reflection+=2.5*exp2(-55*abs(band-.066))+.86*exp2(-47*abs(band-.152));
    reflection+=1.12*smoothstep(.80,.98,edge)+.81*pow(1-saturate(dot(normalWS,viewWS)),4);
    reflection*=1+.37*brush+.12*cut;
    float stain=smoothstep(.78,.98,wear+.15*cut);
    half3 tint=lerp(half3(.84,.82,.79),half3(.78,.92,1.1),saturate(.52+.8*ray.y));
    tint=lerp(tint,half3(.44,.24,.14),stain*.72);
    float light=dot(lit,half3(.26,.58,.16));
    float exposure=light/(1+1.62*light);
    return lit*.13+exposure*tint*reflection*finish*1.76;
}

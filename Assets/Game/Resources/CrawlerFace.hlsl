// Layered stains stay in bind space like the mottling along the wrists.
float CrawlerFleck(float2 p){
    float2 i=floor(p),f=frac(p);
    float4 k=dot(i,float2(1,137))+float4(0,1,137,138);
    k=frac(k*.1031);
    k*=k+33.33;
    k=frac(k*(k+k));
    f=f*f*(3-2*f);
    return lerp(lerp(k.x,k.y,f.x),lerp(k.z,k.w,f.x),f.y);
}
// CrawlerFaceBake stores bind-space metres on the scan and separate
// crown coordinates on the teeth and claws. All follow the skinned pose.
void CrawlerSurface(float3 p,inout SurfaceData skin){
    if(p.x>1.5){
        if(p.x>8){
            skin.albedo=half3(.078,.025,.038);
            skin.normalTS=half3(0,0,1);
            skin.smoothness=.35;
            return;
        }
        bool nail=p.x>4.5;
        float u=p.x-(nail?6:3);
        float t=p.y;
        float grain=sin(33*u+4*t+p.z)*sin(17*u+2*t);
        if(!nail)grain*=.12;
        float root=smoothstep(.18,.58,t+.06*grain-.16*u*u);
        float groove=exp2(-1200*pow(abs(u-.35*sin(p.z)-.08*t),2))*smoothstep(.46,.9,t);
        half3 ivory=nail?half3(.28,.16,.095):half3(.39,.31,.22);
        half3 base=nail?half3(.054,.029,.025):half3(.125,.060,.063);
        skin.albedo=lerp(base,ivory,root)*(.98+.095*grain-.4*u*u-.43*groove);
        skin.normalTS=half3(0,0,1);
        skin.smoothness=nail?.34:.48;
        skin.metallic=0;
        skin.emission=0;
        skin.occlusion=1;
    }else if(abs(p.x)>.24&&p.z>.22&&p.y<.21){
        float fingers=1-smoothstep(.10,.20,p.y);
        float folds=p.y+.002*sin(p.x*155+p.z*67)+.001*sin(p.z*260);
        float joint=min(abs(folds-.054),abs(folds-.108));
        float crease=1-smoothstep(.0004,.0018,abs(joint-.003));
        skin.albedo*=lerp(half3(1,1,1),half3(.89,.74,.71),fingers);
        skin.albedo*=1-fingers*(.24*crease+.18*(1-smoothstep(.003,.015,joint)));
        skin.smoothness+=.11*fingers;
    }
}
half3 CrawlerFeatures(half3 lit,float3 p,float facing){
    if(p.x>1.5){
        if(p.x>8){
            float crest=exp2(-49*(p.y-.49)*(p.y-.49));
            float ripple=sin(52*p.x+16*p.y)*sin(179*p.x-23*p.y);
            half3 gum=half3(.031,.009,.017)*(.54+.3*abs(facing)-.25*p.z+.12*ripple);
            float pockets=CrawlerFleck(float2(p.x*66,p.y*9));
            float occlusion=1-.74*smoothstep(.20,.37,abs(p.x-9));
            return (gum*.42+half3(.008,.003,.005)*crest+.43*lit)*(.46+.72*pockets)*occlusion;
        }
        float u=p.x-(p.x>4.5?6:3);
        float bounce=smoothstep(.14,.68,p.y-.14*u*u)*(.68+.32*saturate(facing));
        float shine=exp2(-67*(u-.24)*(u-.24))*bounce;
        float stains=CrawlerFleck(float2(u*4+p.z,p.y*15))-.5;
        bounce*=.91+.09*stains-.27*u*u;
        half3 fill=half3(.094,.077,.053)*(bounce+.36*shine);
        if(p.x>4.5)return lit*half3(.88,.75,.65)*(.78+.11*stains+.08*sin(108*u+3*p.y))+.22*fill;
        // Match the raised collar in CrawlerFaceBake. The gum comes down
        // between adjacent crowns and recedes over the centre of each tooth.
        bool lower=p.z>20;
        float seed=lower?p.z-32:p.z;
        float margin=(lower?.55:.405)+.12*u*u+.02*sin(seed+2*u);
        float neck=p.y-margin;
        float bevel=exp2(-280*(neck+.043)*(neck+.043));
        half3 tissue=half3(.026,.007,.013)*(.66+.27*abs(facing)-.32*u*u)
                     +half3(.010,.004,.006)*bevel+.095*lit;
        // The arches turn away from the light near the corners. Keep only a
        // small indirect bounce so the teeth inherit the cold ward lighting.
        // The primary row uses index * 4.3 +/- 1.8, with +3 on the lower jaw.
        float toothIndex=round((seed-(lower?3:0))/4.3);
        float archShade=1-.58*smoothstep(1,3,toothIndex);
        half3 enamel=lit*half3(.82,.83,.85)+.26*fill;
        enamel*=lerp(half3(.38,.28,.27),half3(1,1,1),smoothstep(-.02,.18,neck));
        float scale=CrawlerFleck(float2(3*u+seed,p.y*21));
        float rot=smoothstep(.36,.94,scale*.36+.13*stains+.45-1.06*neck);
        enamel*=lerp(half3(.97,.99,1),half3(.41,.29,.26),rot);
        enamel*=.52+.55*abs(facing)+.11*scale;
        enamel+=half3(.008,.009,.012)*pow(abs(facing),12)*smoothstep(.07,.23,neck);
        return archShade*lerp(tissue,enamel,smoothstep(-.042,.088,neck+.041*(scale-.5)));
    }
    if(p.z<.40||p.y<.17||p.y>.455)return lit;
    float x=abs(p.x-.005);
    if(x>.086)return lit;

    float2 uv=p.xy+p.z*float2(.49,.25);
    float broad=CrawlerFleck(uv*58);
    float dots=CrawlerFleck(uv*183);
    float fine=CrawlerFleck(uv*477);
    float stain=smoothstep(.41,.74,.47*broad+.32*dots+.21*fine);
    stain=max(stain,.9*smoothstep(.55,.81,.72*CrawlerFleck(uv*33)+.18*dots+.1*fine));
    float skin=smoothstep(.412,.463,p.z)*(1-smoothstep(.066,.086,x))*(1-smoothstep(.412,.451,p.y));
    lit*=lerp(half3(1,1,1),half3(.12,.14,.18),skin*stain);
    lit*=1-.36*skin*smoothstep(.68,.88,fine*.6+dots*.4);
    // The overhanging brows mask the top of each eye.
    float2 eye=float2(x-.047,p.y-.359);
    float2 lid=eye/float2(.019,.0084);
    float h=lid.y-.82*lid.x+.22*lid.x*lid.x;
    float d=max(h*1.45,-h*.86)+lid.x*lid.x+.28*(dots-.5)+.22*(fine-.5);
    float recess=smoothstep(.431,.454,p.z)*(1-smoothstep(.472,.484,p.z));
    if(d<2.65&&recess>0){
        // Fade from the shadowed socket into a solid black eye.
        lit*=1-.91*recess*(1-smoothstep(.9,2.65,d));
        lit*=1-recess*(1-smoothstep(.71,1.10,d));
    }
    // Darken the nostril recesses. Preserve the skin across the bridge.
    float2 nostril=float2((x-.013)/.007,(p.y-.319)/.006);
    lit*=1-.86*(1-smoothstep(.58,1.52,length(nostril)))*smoothstep(.475,.493,p.z);
    // The scan has black pixels baked into the mouth. Give the gums a
    // cool reflected fill, with a softer moist ridge over the tongue.
    if(p.y<.32&&x<.064){
        float arch=p.y+.010*pow(x/.04,2);
        float roof=1-smoothstep(.442,.473,p.z);
        float inside=(1-smoothstep(.032,.044,x))*smoothstep(.215,.228,p.y)
            *(1-smoothstep(.278+.025*roof,.296+.02*roof,arch))*(1-smoothstep(.474,.485,p.z));
        float gum=smoothstep(.010,.027,abs(p.y-.252))*smoothstep(.425,.47,p.z);
        float tongue=(1-smoothstep(.236,.251,p.y))*(1-smoothstep(.017,.032,x));
        float ridge=exp2(-2e5*(p.y-.236)*(p.y-.236));
        half3 tissue=lerp(half3(.003,.001,.003),half3(.011,.003,.008),gum);
        tissue+=tongue*(half3(.020,.007,.012)+half3(.012,.008,.012)*ridge);
        tissue*=.69+.31*abs(facing);
        float furrow=exp2(-150000*x*x);
        tissue*=1-.28*tongue*furrow+.083*sin(p.x*915+sin(p.y*650))*sin(p.y*522);
        float ridgeMask=smoothstep(.275,.294,p.y)*roof;
        float folds=521*p.z+8100*x*x+.48*sin(411*p.x)+.19*sin(604*p.z);
        tissue+=ridgeMask*half3(.013,.005,.004)*(.5+.5*cos(folds));
        float throat=1-smoothstep(.409,.457,p.z+.54*x);
        tissue*=1-.72*throat;
        tissue+=gum*half3(.049,.025,.018)*pow(saturate(facing),16);
        lit=lerp(lit,tissue+.045*lit,inside);
        // Fade out the old painted teeth and the dark corners of the scan.
        // A continuous raised lip wraps around the mouth, outside the gums.
        float2 q=float2(x/.042,(p.y-.25)/.038);
        float curve=pow(pow(q.x,3.0)+pow(abs(q.y),2.55),.37);
        float fissure=CrawlerFleck(float2(p.x*275+1.9*broad+.27*fine,p.y*72+.18*dots));
        float split=abs(fissure-.42)*3.6;
        float rough=curve+.10*(dots-.5)+.15*(broad-.5)+.06*(fine-.5);
        float outer=(1-smoothstep(.94,1.25,rough))*smoothstep(.20,.215,p.y);
        float inner=smoothstep(.73,.92,curve);
        float front=smoothstep(.437,.467,p.z+.013*q.x*q.x);
        float crease=sin(1480*p.x+3*sin(369*p.y)+4*dots);
        float ridgeLight=exp2(-210*(rough-.982)*(rough-.982));
        half3 vermilion=lerp(half3(.004,.002,.005),half3(.018,.006,.013),ridgeLight);
        vermilion*=.46+.33*fine+.19*abs(facing)+.18*crease;
        vermilion*=.54+.46*smoothstep(.08,.53,split);
        vermilion+=half3(.014,.012,.018)*ridgeLight*smoothstep(.32,.88,dots);
        half3 rim=lerp(half3(.012,.004,.010)*(.52+.5*dots),vermilion,inner);
        float fade=smoothstep(.79,1.18,rough);
        half3 bruising=lit*half3(.70,.48,.68)*(.34+.57*dots+.32*fine);
        lit=lerp(lit,lerp(rim+.048*lit,bruising,fade),front*outer*smoothstep(.52,.76,curve));
        float cracks=(1-smoothstep(.0,.24,split))*smoothstep(.81,.99,rough)*(1-smoothstep(1,1.42,rough));
        lit*=1-.56*cracks*front*smoothstep(.28,.66,broad);
        lit*=1-.55*smoothstep(.44,.8,.49*broad+.32*dots+.19*fine)*front*smoothstep(.8,1.07,curve);
        float corners=smoothstep(.026,.041,x)*(1-smoothstep(.042,.057,x));
        lit*=1-.91*corners*exp2(-3200*(p.y-.255)*(p.y-.255));
    }
    float3 lip=(p-float3(-.021,.209,.481))/float3(.009,.006,.007);
    lit=lerp(lit,half3(.0018,.002,.0034),1-smoothstep(.54,1.18,length(lip)));
    return lit;
}

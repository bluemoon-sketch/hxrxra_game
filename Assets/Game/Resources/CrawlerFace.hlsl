// CrawlerFaceBake stores bind-space metres on the scan and separate
// crown coordinates on the teeth and claws. All follow the skinned pose.
void CrawlerSurface(float3 p,inout SurfaceData skin){
    if(p.x>1.5){
        bool nail=p.x>4.5;
        float u=p.x-(nail?6:3);
        float t=p.y;
        float grain=sin(33*u+4*t+p.z)*sin(17*u+2*t);
        float root=smoothstep(.18,.58,t+.06*grain-.16*u*u);
        float groove=exp2(-1200*pow(abs(u-.35*sin(p.z)-.08*t),2))*smoothstep(.46,.9,t);
        half3 ivory=nail?half3(.28,.16,.095):half3(.59,.43,.25);
        half3 base=nail?half3(.054,.029,.025):half3(.23,.085,.05);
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
        float u=p.x-(p.x>4.5?6:3);
        float bounce=smoothstep(.14,.68,p.y-.14*u*u)*(.68+.32*saturate(facing));
        float shine=exp2(-67*(u-.24)*(u-.24))*bounce;
        float stains=sin(u*37+p.y*5)*sin(u*22+p.z);
        bounce*=.91+.09*stains-.27*u*u;
        if(p.x>4.5)lit*=.78+.11*stains+.08*sin(108*u+3*p.y);
        return lit*half3(.88,.75,.65)+(p.x>4.5?.22:1)*half3(.094,.077,.053)*(bounce+.36*shine);
    }
    if(p.z<.40||p.y<.19||p.y>.40)return lit;
    float x=abs(p.x-.005);
    if(x>.086)return lit;

    // Both eyes sit behind the projecting brow. Feather the lid into the black sockets.
    float2 eye=float2(x-.047,p.y-.359);
    eye.y-=eye.x*.16;
    float2 lid=eye/float2(.0185,.0086);
    float d=abs(lid.y+.12*lid.x*lid.x)+lid.x*lid.x;
    float recess=smoothstep(.431,.454,p.z)*(1-smoothstep(.472,.484,p.z));
    if(d<2.3&&recess>0){
        float2 iris=(eye+float2(.002,-.0004))/.0082;
        float r=length(iris);
        float rays=sin(atan2(iris.y,iris.x+.0001)*24+r*6);
        half3 bone=half3(.19,.18,.158);
        half3 ring=half3(.091,.104,.075)*(.87+.14*rays);
        half3 ball=lerp(ring, bone, smoothstep(.98,1.15,r));
        ball*=.09+.91*smoothstep(.38,.51,r);
        ball*=1-.72*exp2(-120*(r-.92)*(r-.92));
        ball*=saturate(1-.63*d-.27*lid.y);
        float2 glint=iris-float2(p.x>0?.29:-.29,.31);
        ball+=half3(.56,.62,.71)*exp2(-49*dot(glint,glint));
        lit=lerp(lit,lit*.26,recess*(1-smoothstep(1,2.3,d)));
        lit=lerp(lit,ball*(.32+saturate(lit.r*5)),recess*(1-smoothstep(.68,1.07,d)));
    }
    // Darken the nostril recesses. Preserve the skin across the bridge.
    float2 nostril=float2((x-.013)/.007,(p.y-.319)/.006);
    lit*=1-.86*(1-smoothstep(.58,1.52,length(nostril)))*smoothstep(.475,.493,p.z);
    // The scan has black pixels baked into the mouth. Give the gums a
    // cool reflected fill, with a softer moist ridge over the tongue.
    if(p.y<.32&&x<.05){
        float arch=p.y+.010*pow(x/.04,2);
        float roof=1-smoothstep(.442,.473,p.z);
        float inside=(1-smoothstep(.032,.044,x))*smoothstep(.215,.228,p.y)
            *(1-smoothstep(.278+.025*roof,.296+.02*roof,arch))*(1-smoothstep(.474,.485,p.z));
        float gum=smoothstep(.010,.027,abs(p.y-.252))*smoothstep(.425,.47,p.z);
        float tongue=(1-smoothstep(.236,.251,p.y))*(1-smoothstep(.017,.032,x));
        float ridge=exp2(-2e5*(p.y-.236)*(p.y-.236));
        half3 tissue=lerp(half3(.039,.009,.014),half3(.087,.024,.029),gum);
        tissue+=tongue*(half3(.061,.015,.020)+half3(.035,.020,.023)*ridge);
        tissue*=.69+.31*abs(facing);
        float furrow=exp2(-150000*x*x);
        tissue*=1-.28*tongue*furrow+.083*sin(p.x*915+sin(p.y*650))*sin(p.y*522);
        float ridgeMask=smoothstep(.275,.294,p.y)*roof;
        float folds=521*p.z+8100*x*x+.48*sin(411*p.x)+.19*sin(604*p.z);
        tissue+=ridgeMask*half3(.013,.005,.004)*(.5+.5*cos(folds));
        float throat=1-smoothstep(.409,.457,p.z+.54*x);
        tissue*=1-.72*throat;
        tissue+=gum*half3(.049,.025,.018)*pow(saturate(facing),16);
        lit=lerp(lit,tissue+.16*lit,inside);
        float rim=(1-smoothstep(.026,.039,x))*smoothstep(.476,.487,p.z)
            *smoothstep(.275,.285,arch)*(1-smoothstep(.289,.301,arch));
        lit=lerp(lit,lit*.23+half3(.053,.019,.025),rim);
    }
    float3 lip=(p-float3(-.021,.209,.481))/float3(.009,.006,.007);
    lit=lerp(lit,half3(.0018,.002,.0034),1-smoothstep(.54,1.18,length(lip)));
    return lit;
}
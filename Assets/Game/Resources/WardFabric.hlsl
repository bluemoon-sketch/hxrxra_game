// TEXCOORD3 contains the scan positions before skinning, in metres.
// Keep fibres, creases and hems fixed to the animated surface across UV seams.
float threadHash(float n) {
    n=frac(n*.1031);
    n*=n+33.33;
    return frac(n*(n+n));
}
float threadNoise(float v) {
    float t=frac(v), n=floor(v);
    return lerp(threadHash(n),threadHash(n+1),t*t*(3-2*t));
}
float weave(float v) {
    float fade=1-smoothstep(.22,.65,fwidth(v));
    return cos(6.2831853*frac(v))*fade;
}

#ifdef _MATRON_FABRIC
void MatronFabric(float3 p, inout SurfaceData skin) {
    float3 a=float3(abs(p.x),p.yz);
    if(a.x>.242 && a.y>.72 && a.y<1.451) {
        // Mirror both arms along their rest axes. Repaint the baked highlights
        // under the same rubber finish so the flashlight can move across them.
        float3 elbow=float3(.355,1.25,.029);
        float3 axis=normalize(float3(.161,-.221,.106));
        float along=dot(a-elbow,axis);
        float sleeve=dot(a-elbow,normalize(float3(-.151,.29,.021)));
        float glove=smoothstep(.058,.061,along)*smoothstep(.313,.355,a.x);
        float d=length(a-elbow-axis*along);
        float rim=along-.06+.0016*sin(153*p.z);
        float fold=along+.006*sin(p.z*64+3)+.003*sin(p.x*57);
        float crinkle=threadNoise(fold*187)-.5;
        float stretch=1-smoothstep(.012,.055,abs(along-.28));
        float edge=exp2(-180*abs(rim-.006))-.85*exp2(-245*abs(rim-.014));
        half3 rubber=half3(.009,.008,.009)*(1+.77*edge+.40*crinkle*stretch);
        rubber*=.82+.24*saturate(skin.albedo.r*21);
        float forearm=smoothstep(.292,.325,a.x)*(1-smoothstep(.069,.103,sleeve));
        float inside=smoothstep(.068,.132,sleeve)*(1-smoothstep(.137,.17,sleeve));
        float radial=length(a-elbow-normalize(float3(-.151,.29,.021))*sleeve);
        float lining=inside*(1-smoothstep(.056,.082,radial));
        half3 flesh=half3(.265,.159,.135)*(.87+.21*saturate(skin.albedo.r*2.4)+.03*crinkle);
        float skinArea=forearm*(1-smoothstep(.11,.15,d));
        skin.albedo=lerp(skin.albedo,flesh,.82*skinArea);
        skin.albedo*=1-.82*lining;
        skin.albedo=lerp(skin.albedo,rubber,glove);
        skin.smoothness=lerp(skin.smoothness,.028,saturate(inside+skinArea));
        skin.smoothness=lerp(skin.smoothness,.46+.14*edge+.09*crinkle*stretch,glove);
    }
    if(p.y<1.63 || abs(p.x)>.15)return;
    // The cap and the neck meet the wrap at an angle.
    float h=p.y-.38*(p.z-.12);
    float cloth=smoothstep(1.663,1.695,p.y)*(1-smoothstep(1.876,1.898,h));
    cloth*=smoothstep(.023,.135,skin.albedo.r);
    float arc=atan2(p.x,p.z-.109)*.111;
    float row=p.y+.034*sin(12*arc+1.2)+.0015*sin(61*arc+h*52);
    float pitch=row*29+.22*sin(h*57+arc*3);
    float across=frac(pitch);
    float warped=arc+.003*sin(38*h+arc*9)+.0013*threadNoise(row*93);
    float warp=weave(warped*466);
    float weft=weave(row*503+threadNoise(arc*137)*.28);
    float slub=threadNoise(warped*178)+threadNoise(row*350)-1;
    float seam=smoothstep(.72,.97,across)*(1-smoothstep(.976,1,across));
    float lift=1-smoothstep(.01,.16,across);
    float fold=1-.23*seam+.105*lift;
    float grain=1+.16*warp+.16*weft-.087*warp*weft+.29*slub;
    float age=threadNoise(row*84+threadNoise(arc*35)*.72);
    half3 dye=lerp(half3(.51,.414,.326),half3(.78,.723,.606),age);
    skin.albedo*=lerp(1,dye*grain*fold,cloth);
    skin.smoothness=lerp(skin.smoothness,.018,cloth);
}
#endif

#ifdef _PETAL_HAIR
// Hair follows the head in bind space. Periodic angular coordinates keep
// individual fibres continuous around the back of the part.
float PetalFibre(float turn, float count, float pixel) {
    float x=turn*count;
    float cell=floor(x), u=frac(x);
    float a=threadHash(cell+count*.27);
    float b=threadHash((cell+1>=count?0:cell+1)+count*.27);
    return (lerp(a,b,u*u*(3-2*u))-.5)*(1-smoothstep(.40,1.32,pixel*count));
}
float3 PetalHair(float3 p,float3 world,inout SurfaceData skin) {
    float h=p.y-1.056;
    float2 r=p.xz+float2(.001,.013);
    float a=atan2(r.x,r.y);
    float part=a+.063*sin(3*a+17*h)+.021*sin(7*a-28*h)+.006*sin(14*a+53*h);
    float turn=frac(.5+part*.15915494);
    float2 grad=float2(ddx(turn),ddy(turn));
    grad-=round(grad);
    float pixel=length(grad);
    float lock=PetalFibre(turn,57,pixel);
    float group=PetalFibre(frac(turn+.0015*sin(28*h-5*a)),139,pixel);
    float fine=PetalFibre(frac(turn+.0008*sin(45*h+6*a)),346,pixel);
    float silk=PetalFibre(frac(turn+.00049*cos(78*h-11*a)),740,pixel);
    float lines=.54*lock+.55*group+.62*fine+.74*silk;
    float value=dot(skin.albedo,half3(.32,.51,.17));
    float pigment=.59+.82*value/(value+.068);
    skin.albedo=half3(.017,.0155,.017)*pigment*exp2(1.45*lines);
    skin.smoothness=saturate(.38+.34*lines+.11*group);
    // A constant comb coordinate traces a strand on the animated mesh.
    float3 along=ddx(world)*grad.y-ddy(world)*grad.x;
    float3 rest=ddx(p)*grad.y-ddy(p)*grad.x;
    return SafeNormalize(along*1e6)*(rest.y>0?-1:1);
}
#endif

#ifdef _PETAL_COTTON
// Bind coordinates in Pajamas are zero on skin and shoes. A negative Y
// marks the trousers, including the part that overlaps the shirt.
float CottonOval(float2 p,float2 radius) {
    return (length(p/radius)-1)*min(radius.x,radius.y);
}
half3 DuckPrint(float2 p,float aa,half3 cloth) {
    float body=CottonOval(p-float2(-2,-5),float2(14.5,9.7));
    float head=length(p-float2(6.2,6.5))-8.7;
    float tail=CottonOval(float2(p.x+.66*p.y+14,p.y+1),float2(3.4,5.4));
    float wing=CottonOval(float2(p.x+4,p.y-.18*p.x+5),float2(8,4.7));
    float bill=CottonOval(p-float2(15,5.5),float2(4.8,2.35));
    float eye=length(p-float2(9.8,8.8))-1.13;
    float shape=min(min(head,tail),body);
    half3 ink=lerp(half3(.47,.262,.065),half3(.89,.638,.173),1-smoothstep(-1.55-aa,-1.55+aa,shape));
    ink=lerp(ink,half3(.52,.298,.077),.7*(1-smoothstep(.2,.75+aa,abs(wing))));
    ink=lerp(ink,half3(.97,.745,.282),1-smoothstep(-1-aa,-1+aa,wing));
    ink=lerp(ink,half3(.73,.29,.078),1-smoothstep(-aa,aa,bill));
    ink=lerp(ink,half3(.093,.056,.024),1-smoothstep(-aa,aa,eye));
    return lerp(cloth,cloth*ink,.94*(1-smoothstep(-aa,aa,min(shape,bill))));
}
float CottonMottle(float2 pos) {
    float2 i=floor(pos), f=frac(pos);
    f=f*f*(3-2*f);
    float seed=i.x+i.y*37;
    return lerp(lerp(threadHash(seed),threadHash(seed+1),f.x),
        lerp(threadHash(seed+37),threadHash(seed+38),f.x),f.y);
}
void PetalCotton(float3 bind,inout SurfaceData skin) {
    if(bind.y==0)return;
    bool pants=bind.y<0;
    float3 p=float3(bind.x,abs(bind.y),bind.z)*1000;
    float x=abs(p.x), y=p.y;
    float2 arm=float2(x-224,y-615);
    float along=dot(arm,float2(-.46,.888));
    float across=dot(arm,float2(.888,.46));
    bool sleeve=!pants && x>116 && across>-54;
    float height=sleeve?along:y;
    float lateral=pants?x-70:sleeve?across:p.x*.77;
    float depth=p.z+(pants?12:sleeve?-4:0);
    float turn=atan2(lateral,depth)*.15915494;
    float row=(height-(pants?155:sleeve?65:585))*.00952;
    float stripes=pants?4:sleeve?3:6;
    float offset=pants||sleeve?frac(floor(row+.5)*.5+.5):.50+.082*sin(floor(row+.5)*3.95);
    float2 print=float2(turn*stripes+offset,row);
    float2 mark=(frac(print+.5)-.5)*float2(109,112);
    mark.y+=mark.x*.09*sin(3*floor(print.x+.5)+row);
    mark.x*=sleeve||pants?1:-1;
    float aa=clamp(fwidth(height)*.68,.54,3.7);
    float2 grain=float2(turn*stripes*96,height);
    float warp=weave(grain.x*.395+.14*sin(height*.087));
    float weft=weave(height*.44+.13*cos(grain.x*.12));
    float fleck=threadNoise(grain.x*.49+threadNoise(height*.14))-.5;
    float nap=1+.081*warp+.073*weft-.048*warp*weft+.118*fleck;
    float age=threadNoise(y*.02+threadNoise((p.x+p.z)*.018)*1.2);
    float edge=pants?y-100:sleeve?along-24:y-537;
    float seam=abs(edge);
    float hem=1-.21*exp2(-seam*.81)+.12*exp2(-abs(edge+2.2)*.62);
    float stitch=smoothstep(.19,.48,abs(frac((turn*stripes)*18)-.5));
    hem*=1-.36*exp2(-abs(edge+4.2)*1.25)*lerp(.24,1,stitch);
    half3 src=skin.albedo;
    float yellow=smoothstep(.155,.39,(src.r-src.b)/max(.065,src.r));
    float trim=smoothstep(.004,.034,src.g-src.r);
    float start=pants?110:sleeve?34:552;
    float finish=pants?515:sleeve?241:840;
    float canvas=smoothstep(start-10,start,height)*(1-smoothstep(finish,finish+14,height));
    if(!pants&&!sleeve&&p.z>0)canvas*=smoothstep(18,27,x);
    float2 dyeCoord=float2(p.x+.26*p.z,height+.38*p.z);
    float dye=CottonMottle(dyeCoord*.029)*.47+CottonMottle(dyeCoord*.092)*.34+CottonMottle(dyeCoord*.34)*.19;
    float wear=1-smoothstep(.11,.51,dye+.047*smoothstep(0,42,abs(edge)));
    float dirt=1-smoothstep(.16,.335,dye);
    half3 cotton=half3(.546,.481,.382)*(.80+.19*age+.16*dye);
    float lining=(!pants&&!sleeve)?smoothstep(883,899,y)*(1-smoothstep(47,60,length(float2(x,p.z+6)))):0;
    float preserve=(!pants&&!sleeve&&p.z>0)?(1-smoothstep(8,13,x)):0;
    float raw=smoothstep(0,10,edge)*(1-smoothstep(860,873,y));
    float replace=lerp(.69,1,yellow)*raw*(1-preserve*.98);
    half3 fabric=lerp(src*half3(.91,.853,.74),cotton,max(replace,yellow*raw*(1-preserve*.99)));
    fabric=lerp(fabric,DuckPrint(mark,aa,fabric),canvas*.83);
    fabric*=nap*hem;
    // Follow the curved set-in sleeve seam without carrying it into the armpit.
    float armhole=x-111-.082*(y-817)+.0018*depth*depth;
    float seamMask=smoothstep(746,820,y)*(1-smoothstep(884,894,y));
    float dashes=smoothstep(-.6,.05,cos((p.z-y*.65)*1.24));
    fabric*=1+seamMask*(.068*exp2(-abs(armhole-2))-.23*exp2(-abs(armhole))
        -.25*dashes*exp2(-abs(armhole+3.8)*1.12));
    float crease=sin(height*.117+sin(lateral*.081)*1.9+depth*.065);
    float gathering=exp2(-abs(edge)*.036)+.7*exp2(-abs(height-(pants?292:148))*.03);
    fabric*=1-.103*gathering*(crease+.55*sin(height*.31-lateral*.034));
    float cuff=sleeve?1-smoothstep(1.3,3.3,abs(along-24)):0;
    fabric=lerp(fabric,half3(.108,.161,.121)*nap,cuff*.83);
    float buttonShadow=smoothstep(9,14,x)*(1-smoothstep(14,21,x));
    if(!pants&&!sleeve&&p.z>0&&y<873)fabric*=1-.21*buttonShadow;
    fabric*=lerp(half3(1,1,1),half3(.46,.68,.61),trim);
    fabric*=lerp(half3(1,1,1),half3(.62,.54,.435),saturate(wear+.25*dirt)*(1-.74*preserve));
    skin.albedo=lerp(fabric,src,lining);
    skin.smoothness=.033;
}
#endif

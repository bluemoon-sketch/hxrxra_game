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
// Curl the comb lines around the crown and follow the bob under the jaw.
// Attenuate the thinner strands when they become smaller than a pixel.
float HairStrands(float x,float pitch,float sampleWidth) {
    return (threadNoise(x*pitch)-.5)*(1-smoothstep(.33,1.2,sampleWidth*pitch));
}
void PetalHair(float3 p,inout SurfaceData skin) {
    float height=p.y-1.056;
    float angle=atan2(p.x,p.z+.003);
    float arc=angle*.105;
    float t=arc+.0027*sin(34*arc+17*height)+.0011*sin(77*arc-32*height)
        +.00057*sin(149*arc+89*height);
    float width=fwidth(t);
    float locks=HairStrands(t,136,width);
    float fine=HairStrands(t+.00032*sin(63*height),720,width);
    float threads=HairStrands(t-.0002*cos(height*97),1530,width);
    float shine=saturate(1-abs(height-.046+locks*.024+.011*sin(31*arc))*25);
    float silk=max(.12,1+.54*locks+1.21*fine+1.51*threads);
    float value=dot(skin.albedo,half3(.32,.51,.17));
    half3 base=lerp(half3(.003,.0022,.0026),half3(.075,.069,.071),value/(value+.058));
    skin.albedo=base*silk*(.78+.57*shine);
    skin.smoothness=saturate(.04+.08*locks+.12*fine);
}
#endif

#ifndef HORORA_SPIDER_EYES
#define HORORA_SPIDER_EYES

float _SpiderEyes;
float4x4 _SpiderFace;

// The eye centres define a common horizontal axis. Limit the projection in
// depth as well as in the image plane to exclude hair and the back of the head.
half3 SpiderEyes(half3 baseColor, half3 albedo, float3 world, float3 viewDir){
    float3 f=mul(_SpiderFace,float4(world,1)).xyz;
    bool left=f.x>12;
    float3 q=f-(left?float3(50.5,76.2,-7):float3(-23,82,5.8));
    float s=left?1:-1;
    [branch] if(any(abs(q)>float3(39,35,28)))return baseColor;
    // Intersect the view ray with the same lid plane on both sides of
    // the nose. The scan has a particularly steep ridge over the right eye.
    const float3 right=float3(.9822,-.0775,-.1710);
    const float3 up=float3(.119,.961,.249);
    const float3 normal=cross(right,up);
    float depth=dot(q,normal);
    float3 v=normalize(mul((float3x3)_SpiderFace,viewDir));
    float3 hit=q-v*clamp(depth,-5,5)/max(.56,dot(v,normal));
    float2 plane=float2(dot(hit,right),dot(hit,up));
    float2 p=float2(plane.x*s,plane.y);
    float x=p.x/17.6;
    float y=p.y-.62*x+.39*x*x;
    float dome=1-.75*x*x-.25*x*x*x*x;
    float upper=8.65*dome*(1+.13*x);
    float lower=-7.45*dome*(1-.19*x);
    float lid=max(y-upper,lower-y);
    float aa=clamp(fwidth(lid)*.6,.23,2.2);
    float mask=(1-smoothstep(6,14,abs(depth)))*(1-smoothstep(26,34,length(q.xy)));
    float socket=exp2(-dot(p/float2(21,14),p/float2(21,14)));
    float fold=abs(y-12.8+5.6*x*x-1.8*x);
    float bag=abs(y+11.3-3.7*x*x-.3*x);
    float crease=exp2(-1.2*fold)+.81*exp2(-1.1*bag)+.48*exp2(-.8*abs(bag-4.2));
    half3 flesh=baseColor*lerp(1,half3(.145,.061,.091),saturate(socket*1.27));
    flesh*=1-.75*crease*saturate(1.42-x*x*.86);
    flesh=lerp(flesh,half3(.018,.004,.005),.74*exp2(-1.08*abs(lid-.86)));
    float2 g=plane-float2(-1.1*s,.49);
    float r=length(g);
    float a=atan2(g.y,g.x+.00001);
    float w=clamp(fwidth(r)*.57,.16,1.6);
    float fibres=sin(47*a+sin(13*a)+.6*r)*sin(19*a-.31*r);
    float lines=sin(34*a+.6*r+1.4*sin(3*a));
    // Branching capillaries run in from the corners and taper near the limbus.
    float t=abs(p.x);
    float seed=s*2.1+sign(p.x)*.86;
    float meander=sin(t*1.34+seed)*.39+.17*sin(t*3.1-seed);
    float trunk=p.y-.14*(t-11)-sin(seed)*1.8-meander;
    float fork=trunk-.57*(11.7-t)+meander*1.52;
    float branch=trunk+.82*(13.4-t)+.45*sin(t*2+seed);
    float second=p.y+sin(seed+.88)*4.4+.21*(t-10)+meander*.66;
    float2 vessel=abs(float2(trunk,second));
    float2 split=abs(float2(fork,branch));
    float width=clamp(fwidth(p.y)*.56,.18,1.4);
    float vein=max(exp2(-vessel.x/(.17+width*.46)),
        .72*exp2(-vessel.y/(.12+width*.4)));
    vein=max(vein,.84*exp2(-min(split.x,split.y)/(.13+width*.39))*(1-smoothstep(11.5,14,t)));
    vein*=smoothstep(5.7,10,r)*saturate(.6/width);
    float redness=saturate(.1+.7*smoothstep(6,18,r)+.22*smoothstep(-6,0,lid)+.07*lines);
    half3 eye=lerp(half3(.69,.635,.52),half3(.45,.109,.095),redness);
    eye=lerp(eye,half3(.29,.013,.01),saturate(vein*1.45));
    float ring=1-smoothstep(4.15,5.9,r);
    half3 iris=lerp(half3(.017,.013,.011),half3(.152,.17,.126),ring);
    iris*=.65+.31*fibres+.17*lines;
    iris+=half3(.083,.062,.023)*exp2(-2*abs(r-3.4));
    iris*=.016+.984*smoothstep(2.62-w,2.62+w,r);
    eye=lerp(iris,eye,smoothstep(5.7-w,6.15+w,r));
    // Slightly red tear ducts, and the shadow of the upper eyelid.
    eye=lerp(eye,half3(.22,.061,.051),smoothstep(.69,1,-x)*.91);
    float shadow=smoothstep(-1.1,5.25,-lid)*(.4+.6*smoothstep(1,10,upper-y));
    eye*=.064+.936*shadow;
    // Recover the local light without projecting the scan's old eyelid
    // and dirt over the sclera a second time.
    float lum=dot(baseColor,half3(.27,.6,.13))/max(.018,dot(albedo,half3(.27,.6,.13)));
    float light=saturate(.56*lum+.085*smoothstep(.0,.04,lum));
    float2 spec=g-float2(1.34,1.53)-v.xy*2.55;
    float d2=dot(spec,spec);
    eye+=half3(.86,.94,1)*(.93*exp2(-d2/max(.54,w*w))+.09*exp2(-d2*.12));
    eye+=.16*exp2(-3*abs(y-lower-1))*saturate(dome);
    half3 color=lerp(eye*light,flesh,smoothstep(-aa,aa,lid));
    return lerp(baseColor,color,mask);
}
#endif

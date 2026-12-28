// Bind-space axes follow the slant of the skull. The two eye sockets are
// asymmetric in both elevation and depth. Keep the hanging fringe separate.
static const float3 patientAcross=float3(-.97988,0,-.19960);
static const float3 patientUp=float3(-.12279,.78840,.60279);
static const float3 patientOut=float3(-.15737,-.61517,.77253);
float PatientHair(float3 p){
    float3 q=p-float3(.080,1.799,.621);
    float side=abs(dot(q,patientAcross));
    float high=dot(q,patientUp);
    float depth=dot(q,patientOut);
    float fringe=smoothstep(.018,.028,depth+.12*side-.23*max(high,0));
    float temple=smoothstep(.084,.110,side)*smoothstep(-.051,-.015,depth);
    temple=max(temple,smoothstep(.077,.095,side)*(1-smoothstep(-.10,-.067,high)));
    float crown=smoothstep(.088,.128,high);
    float scalp=max(crown,max(temple,fringe*smoothstep(-.107,-.04,high)));
    return scalp*smoothstep(.28,.48,p.z)*smoothstep(1.608,1.693,p.y);
}
// WardPatientBake supplies undeformed scan coordinates so the folds and
// facial detail stay attached during the run, grab and stretcher poses.
void WardPatientSurface(float3 p,inout SurfaceData skin){
    if(p.x>2){
        skin.albedo=half3(.003,.0027,.0025)*(.92+.4*p.z);
        skin.emission=half3(.00045,.00042,.0004)*(.85+.45*p.z);
        skin.normalTS=half3(0,0,1);
        skin.smoothness=.065;
        return;
    }
    float x=abs(p.x);
    if(p.y>.67&&p.y<1.96&&x<.36&&p.z<.42){
        float fabric=smoothstep(.14,.4,skin.albedo.b)*(1-smoothstep(.25,.34,x));
        float warp=sin(35*p.y+8*p.z)+.43*sin(65*p.x+59*p.y);
        float weft=weave(p.y*410+warp)*weave((p.x+p.z*.53)*400+warp);
        float wear=threadNoise(27*p.x+warp)*threadNoise(47*p.y+warp);
        half3 cotton=half3(.93,.865,.79)*(.95+.058*weft-.20*wear);
        skin.albedo*=lerp(half3(1,1,1),cotton,fabric);
        skin.emission*=1-.21*fabric;
        skin.smoothness=lerp(skin.smoothness,.055,fabric);
    }
    if(x>.34&&p.y<1.1){
        float creases=p.y+.004*sin(130*p.z)+.002*sin(123*p.x);
        float joint=min(abs(creases-.618),abs(creases-.716));
        float lines=1-smoothstep(.0005,.0022,abs(joint-.004));
        float tip=1-smoothstep(.46,.68,p.y);
        skin.albedo*=1-.24*lines-.17*(1-smoothstep(0,.021,joint));
        skin.albedo+=half3(.026,.015,.012)*tip;
        skin.smoothness=.095+.1*tip;
    }
    if(p.y>1.60&&p.z>.28){
        float hair=PatientHair(p);
        float3 q=p-float3(.08,1.799,.621);
        float xh=dot(q,patientAcross),yh=dot(q,patientUp);
        float flow=xh*(1+.9*yh)+.0018*sin(42*yh+53*xh)+.34*dot(q,patientOut);
        // Modulate the original black locks, keeping the cheek and the recessed
        // areas between locks free of strand texture.
        float fringeMask=1-smoothstep(.008,.034,skin.albedo.b);
        hair*=max(fringeMask,max(smoothstep(.094,.113,abs(xh)),smoothstep(.076,.118,yh)));
        float clump=threadNoise(flow*165);
        float strand=threadNoise(flow*647+.55*clump);
        half3 fibre=half3(.0024,.0021,.0020)*(.3+.95*strand+.94*clump);
        skin.albedo=lerp(skin.albedo,fibre+min(skin.albedo,.019)*.11,hair);
        skin.emission=lerp(skin.emission,half3(.0005,.00046,.00041)*(.45+strand+.46*clump),hair);
        skin.smoothness=lerp(.067,.105,hair);
    }
}

float PatientMottle(float2 p){
    float row=p.x+137*floor(p.y);
    float t=frac(p.y);
    return lerp(threadNoise(row),threadNoise(row+137),t*t*(3-2*t));
}

half3 WardPatientFace(half3 lit,float3 p,float facing){
    if(p.y<1.61||p.z<.45||abs(p.x)>.26)return lit;
    float3 right=float3(.928,-.34,-.11);
    float3 up=float3(.33,.66,.68);
    float hair=PatientHair(p);
    float3 d=p-float3(.08,1.799,.621);
    float2 plane=float2(dot(d,patientAcross),dot(d,patientUp));
    float depth=dot(d,patientOut);
    float face=(1-smoothstep(.09,.132,abs(plane.x)))*(1-smoothstep(.048,.096,plane.y))
               *smoothstep(-.083,-.042,depth)*(1-smoothstep(.019,.033,depth))*(1-hair);
    float grain=sin(1121*p.x+sin(423*p.y))*sin(1530*p.z+sin(324*p.x));
    lit+=half3(.019,.016,.021)*face*(.54+.46*abs(facing)+.08*grain);
    // Suppress the misplaced pale patches in the original scan, above the sockets.
    float2 brow=(plane-float2(-.051,-.004))/float2(.038,.025);
    float2 other=(plane-float2(.045,.032))/float2(.04,.025);
    float faded=(1-smoothstep(.45,1.22,min(length(brow),length(other))))*face;
    lit=lerp(lit,min(lit,half3(.028,.023,.032)),faded);
    // Charcoal mottling follows the skin, leaving the fringe and eye glow intact.
    float complexion=face*smoothstep(.45,.49,p.z)*smoothstep(1.61,1.65,p.y);
    if(complexion>0){
        float2 uv=plane+depth*float2(.29,-.18);
        float patches=PatientMottle(uv*43);
        float pores=PatientMottle(uv*279);
        float flecks=PatientMottle(uv*117+.64*pores);
        float soot=smoothstep(.30,.77,.52*patches+.29*flecks+.19*pores);
        half luma=dot(lit,half3(.213,.715,.072));
        half3 ash=lerp(lit,luma.xxx,.44)*half3(.65,.60,.55);
        lit=lerp(lit,ash*(1-.60*soot),complexion);
    }
    bool deep=p.x>.091;
    float3 offset=p-(deep?float3(.1455,1.7971,.5756):float3(.035,1.8071,.6289));
    // Project both sockets onto the same tilted eye line before shaping the lids.
    float2 base=float2(dot(offset,patientAcross),dot(offset,patientUp)-(deep?.003:0));
    // The outer corner wraps further back on the recessed socket.
    if(deep)base.x+=.0046*smoothstep(.003,.021,-base.x);
    float2 eye=float2(dot(base,float2(.895,.446)),dot(base,float2(-.446,.895)));
    eye.x*=deep?-1:1;
    float2 e=eye/float2(.0193,.0092);
    float h=e.y-.44*e.x+.10*e.x*e.x;
    float lid=e.x*e.x+sqrt(h*h+.006);
    float socket=1-smoothstep(.7,3.4,lid);
    float inLid=(1-smoothstep(deep?.026:.010,deep?.040:.023,abs(dot(offset,patientOut))))*(1-hair);
    if(socket*inLid>0){
        float edge=1-smoothstep(.62,1.05,lid);
        half3 amber=lerp(half3(1.8,.66,.012),half3(4.1,2.8,.27),1-smoothstep(.04,.85,lid));
        half3 hollow=half3(.008,.004,.002)+.075*lit;
        lit=lerp(lit,hollow,socket*inLid);
        lit=lerp(lit,amber,inLid*edge);
        lit+=half3(.58,.21,.009)*exp2(-1.72*lid)*inLid*socket;
    }
    // Follow the slant and depth of the mouth used by PatientScream.
    float3 mouth=p-float3(.057,1.705,.539);
    float u=dot(mouth,right)/.049;
    float y=dot(mouth,up);
    if(abs(u)<1.26&&abs(y)<.027&&abs(dot(mouth,float3(-.18,-.67,.72)))<.034){
        float a=abs(u);
        float folds=threadNoise(u*19+sin(y*380)*.31);
        float flakes=threadNoise(u*43+grain*.25);
        float taper=1-smoothstep(.28,.94,a);
        float seam=y-.0028*u*u+.0019*sin(u*5)+.0021*exp2(-57*u*u)+.0006*(folds-.5);
        float gap=(.0058+.0016*sin(6*u)+.0014*folds)*taper;
        float distance=abs(seam)-gap;
        float bow=exp2(-75*(a-.24)*(a-.24));
        float thickness=lerp(.0023,.009,taper)*(seam>0?.73+.30*bow:1);
        float lip=1-smoothstep(thickness*.52,thickness*1.37+.0012,distance);
        float edge=(1-smoothstep(.87,1.15,a))*(1-smoothstep(.014,.022,abs(seam)));
        float roll=exp2(-12*pow(abs(distance/thickness-.55),2));
        half3 bruise=lit*half3(.81,.62,.76)+half3(.004,.0005,.001);
        half3 flesh=half3(.016,.005,.010)+lit*.22;
        flesh*=.39+.47*folds+.27*flakes+.10*grain;
        flesh+=half3(.019,.010,.012)*roll*(seam<0?.96:.46)*flakes;
        half3 lips=lerp(bruise,flesh,lip);
        float cavity=1-smoothstep(-.0006,.0011,distance);
        float index=u*4.6+.14*sin(7*u)+.06+14*seam;
        float tooth=frac(index)-.5;
        float tip=(.58+.68*threadHash(floor(index))-.94*tooth*tooth+.035*grain)*gap;
        float enamel=(1-smoothstep(.23,.49,abs(tooth)))*smoothstep(-.0007,.0008,seam-gap+tip);
        enamel*=.21+.80*smoothstep(.0,.0038,gap-seam)*(.73+.27*flakes);
        half3 inside=half3(.0018,.0004,.0009)+half3(.092,.081,.070)*enamel*taper;
        lit=lerp(lit,lerp(lips,inside,cavity),edge*(1-hair));
    }
    return lit;
}

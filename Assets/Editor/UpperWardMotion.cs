using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    static float Rise(float t,float a,float b) => SmoothStep(0,1,InverseLerp(a,b,t));
    static float Beat(float t,float start,float peak,float hold,float end)
        => Rise(t,start,peak)*(1-Rise(t,hold,end));

    // Lock the wrist to a short contact arc. The rest of the gesture stays FK.
    void Contact(string arm,Vector3 target,float weight)
    {
        if(weight<=0) return;
        var a=bone[arm];
        var b=bone[arm+"Mid"];
        var before=a.rotation;
        var forearm=b.rotation;
        Reach(arm,target,V(arm.EndsWith("R")?1:-1,-.6f,-.15f),false);
        var after=b.rotation;
        a.rotation=Quaternion.Slerp(before,a.rotation,weight);
        b.rotation=Quaternion.Slerp(forearm,after,weight);
    }

    void Pose(string move,float u)
    {
        bool walk=move=="Walk", idle=move=="Idle";
        float phase=2*PI*u, wave=Sin(phase), breath=idle?wave:0;
        int id=(int)kind;
        float lift=0, pin=0, slash=0;
        var hip=bone["Hip"];
        if(idle || walk)
        {
            float sw=walk?Cos(phase):.38f*wave;
            float sway=new[]{.034f,.026f,.03f,.049f,.062f,.022f}[id];
            hip.position+=V(sw*sway,walk?-.036f+.023f*Cos(phase*2):.008f*wave,0);
            Rotate("Hip",0,walk?6*wave:0,sw*2);
            Rotate("Chest",walk?2.4f*Sin(phase*2):3*wave,walk?-12*wave:2*wave,sw*-4);
            Rotate("Head",-2*sw,5*Sin(phase*2),sw*4);
            foreach(int s in Sides)
            {
                string a="Arm"+Side(s);
                float arc=walk ? 13*s*wave : 3*Sin(phase+s);
                if((kind==Kind.IVPatient && s==1) || (kind==Kind.Internist && s==-1)) arc*=.15f;
                if(kind==Kind.CastPatient && s==-1) arc*=.38f;
                Rotate(a,arc,0,s*breath*2);
                Rotate(a+"Mid",-.32f*arc,2*breath);
                Rotate(a+"Tip",5*Sin(phase*2+s),0,3*sw);
                if(Chief)
                {
                    Rotate("Aux"+Side(s),-.87f*arc,s*sw*6,-3*sw);
                    Rotate("Aux"+Side(s)+"Mid",sw*6,s*breath*9);
                }
            }
            switch(kind)
            {
                case Kind.Internist:
                    Rotate("Neck",4*wave,8*sw,9*wave);
                    Rotate("Head",0,-6*wave,13*Beat(u,.45f,.51f,.57f,.84f));break;
                case Kind.Surgeon:
                    Rotate("Head",6*BeatNod(u),-7*sw,6*breath);break;
                case Kind.SpiderPatient:
                    Rotate("Chest",3*wave,4*sw,-6*wave);break;
                case Kind.OxygenPatient:
                    Rotate("Chest",5*breath+5*BeatNod(u));
                    Rotate("Head",-5*breath);break;
                case Kind.CastPatient:
                    Rotate("Chest",0,3*sw,-4*sw);
                    Rotate("Head",3*sw,0,-7*sw);break;
                case Kind.IVPatient:
                    if(walk){
                        float swayStep=Sin(phase-.47f);
                        float limp=Pow(Max(0,Sin(phase+.75f)),2);
                        hip.position+=V(-.052f*swayStep,-.023f-.042f*limp,.022f*Sin(phase*2));
                        Rotate("Hip",5*limp,6*wave,6*swayStep);
                        Rotate("Chest",9+6*Sin(2*phase-.5f),-12*swayStep,-10*swayStep+5*limp);
                        Rotate("Neck",5*Cos(phase*2),6*Cos(phase),-8*wave);
                        Rotate("Head",7*Sin(phase*2-.9f),-4*wave,11*limp);
                        Rotate("ArmL",12*Cos(phase),0,-7-5*wave);
                        Rotate("ArmLMid",-15+12*Sin(phase-.9f),0,6*wave);
                        Rotate("ArmLTip",13*Sin(phase-1.2f));
                        Rotate("ArmR",-9+9*Cos(phase),7*wave,-9-5*wave);
                        Rotate("ArmRMid",9*Sin(phase-.65f),0,12*Sin(phase-.4f));
                        Rotate("ArmRTip",6*Sin(phase-1.1f),0,-15*Cos(phase));
                    }
                    Rotate("Head",0,7*wave,-8*BeatNod(u));
                    Rotate("ArmR",0,0,3*wave);break;
            }
        }
        else if(move.StartsWith("Hit"))
        {
            bool strong=move=="HitHeavy";
            int sign=move=="HitRight"?-1:1;
            float shock=Beat(u,0,.2f,.25f,.83f);
            float lag=Beat(u,.08f,.31f,.34f,1);
            float recoil=Beat(u,.35f,.67f,.69f,1);
            float strength=Chief?.71f:Spider?.84f:1;
            float bend=(strong?25:11)*shock*strength;
            float side=strong?0:sign*shock*strength;
            hip.position+=V(.064f*side,-(strong?.1f:.04f)*shock,-.09f*shock);
            Rotate("Hip",0,6*side,-3*side);
            Rotate("Chest",-bend+recoil*(strong?16:5),24*side,-13*side);
            Rotate("Neck",-5*lag,6*side,kind==Kind.Internist?14*lag:0);
            Rotate("Head",-13*lag+7*recoil,sign*lag*(strong?5:18),-7*side);
            foreach(int s in Sides)
            {
                var arm="Arm"+Side(s);
                Rotate(arm,-12*lag,5*side,s*(strong?21:11)*lag);
                Rotate(arm+"Mid",-11*shock,9*lag);
                if(Chief) Rotate("Aux"+Side(s),16*lag,-8*side,12*s*lag);
            }
            // Let the distinctive silhouette trail the body on recovery.
            switch(kind)
            {
                case Kind.Surgeon:
                    Rotate("ArmRMid",18*recoil,0,-10*lag);
                    Rotate("AuxRTip",28*lag-22*recoil);break;
                case Kind.Internist:
                    Rotate("Neck",13*recoil,-17*side,-19*recoil);
                    Rotate("ArmL",10*lag,-5*side,11*lag);break;
                case Kind.SpiderPatient:
                    pin=lag*(strong?.41f:.19f);
                    Rotate("ArmR",-20*lag);
                    Rotate("ArmL",-24*recoil);break;
                case Kind.OxygenPatient:
                    Rotate("Chest",15*recoil);
                    Rotate("Head",22*recoil,-8*side);break;
                case Kind.CastPatient:
                    Rotate("ArmL",-11*recoil,-22*side,13*lag);
                    Rotate("Chest",0,0,7*lag);break;
                case Kind.IVPatient:
                    float buckle=Beat(u,.09f,.41f,.48f,.97f);
                    hip.position+=V(-.038f*side,-(strong?.122f:.081f)*buckle,.066f*buckle);
                    Rotate("Hip",8*buckle,-9*side,7*side);
                    Rotate("Chest",23*buckle-7*shock,-14*sign*lag,-7*sign*lag);
                    Rotate("Neck",12*recoil-7*lag,8*sign*lag,12*sign*recoil);
                    Rotate("Head",10*recoil,8*sign*recoil,10*sign*lag);
                    Rotate("ArmR",23*lag-25*buckle,-12*side,-17*lag);
                    Rotate("ArmRMid",-27*lag+21*recoil,0,26*recoil);
                    Rotate("ArmRTip",23*recoil,10*side,-9*lag);
                    Rotate("ArmL",31*lag-28*recoil,0,-17*buckle);
                    Rotate("ArmLMid",-30*buckle,18*side);break;
            }
        }
        else
        {
            // Wind-up, brief contact, then a longer release. The head leads the hands.
            float w=Beat(u,0,.3f,.34f,.51f);
            float h=Beat(u,.32f,.49f,.54f,.94f);
            float drag=Beat(u,.41f,.58f,.65f,1);
            float lockOn=Beat(u,.26f,.48f,.56f,.87f);
            void Body(float pitch,float turn,float roll,float depth,float down)
            {
                hip.position+=V(0,-down,depth);
                Rotate("Chest",pitch,turn,roll);
                Rotate("Head",-pitch*.39f,-turn*.43f,-roll*.4f);
            }
            switch(move)
            {
                case "AttackHeavySaw":
                    Body(-20*w+37*h,34*w-27*h,11*w-14*h,.16f*h-.08f*w,.11f*h+.05f*w);
                    Rotate("AuxR",-128*w-67*h,12*w-22*h,28*w);
                    Rotate("AuxRMid",-26*w+21*drag);
                    Rotate("AuxRTip",-43*w+35*drag);
                    Rotate("AuxL",20*w+36*h,13*w,-32*h);
                    Rotate("ArmL",-28*w+38*h,13*h,-27*w);
                    Rotate("ArmR",-20*w+31*drag);
                    Contact("AuxR",V(.12f,.96f,1.27f),lockOn);break;
                case "AttackHeavyCross":
                    Body(-17*w+23*h,9*w-17*h,0,.16f*h,.08f*w+.11f*h);
                    foreach(int s in Sides)
                    {
                        var a="Arm"+Side(s);
                        float cut=s==1?h:Beat(u,.39f,.56f,.61f,.97f);
                        Rotate(a,-24*w+19*cut,-s*84*cut,s*(25*w-11*cut));
                        Rotate(a+"Mid",24*w+63*cut,s*8*w);
                        Rotate(a+"Tip",34*cut);
                        Rotate("Aux"+Side(s),18*w-40*drag,0,s*28*w);
                        Contact(a,V(-s*.17f,1.39f+s*.105f,1.18f),cut);
                    }
                    break;
                case "AttackScalpel":
                    Body(-6*w+14*h,22*w-28*h,-6*h,.12f*h,.05f*h);
                    Rotate("ArmR",-25*w+18*h,-65*h+17*w,18*w);
                    Rotate("ArmRMid",34*h-13*w);
                    Rotate("ArmRTip",24*drag,-16*drag);
                    Rotate("AuxR",24*drag);
                    Contact("ArmR",V(.34f-.55f*drag,1.52f,1.23f),lockOn);break;
                case "AttackForceps":
                    Body(-10*w+19*h,-19*w+24*h,8*h,.17f*h,.062f*h);
                    Rotate("ArmL",-21*w+7*h,55*h-13*w,-11*w);
                    Rotate("ArmLMid",44*h);
                    Rotate("ArmLTip",31*drag,14*drag);
                    Contact("ArmL",V(-.12f,1.35f,1.34f),lockOn);break;
                case "AttackGrab":
                    float extend=Beat(u,.22f,.41f,.73f,.98f);
                    float clamp=Beat(u,.37f,.47f,.71f,.84f);
                    float pull=Beat(u,.45f,.65f,.71f,.94f);
                    Body(-12*w+22*extend-39*pull,0,0,.19f*extend-.29f*pull,.11f*extend-.09f*pull);
                    foreach(int s in Sides)
                    {
                        string a="Aux"+Side(s);
                        Rotate(a,-92*extend+26*pull,-s*30*clamp,s*(37*w-13*clamp));
                        Rotate(a+"Mid",-24*pull,-s*19*clamp);
                        Rotate(a+"Tip",10*pull,-s*21*clamp);
                        Rotate("Arm"+Side(s),-25*w+24*pull,-s*26*pull);
                        Contact(a,V(s*(.59f-.34f*clamp),1.26f+.56f*pull,1.18f-.57f*pull),extend);
                    }
                    Rotate("Head",22*pull);break;
                case "AttackStethoscope":
                    Body(-9*w+20*h,17*w-22*h,-7*h,.14f*h,.055f*h);
                    Rotate("ArmR",18*w-48*h,-19*h,12*w);
                    Rotate("ArmRMid",-12*w+49*h);
                    Rotate("ArmRTip",19*drag);
                    Contact("ArmR",V(.04f,1.25f,1.095f),lockOn);break;
                case "AttackNeck":
                    Body(-19*w+38*h,-21*h,6*w-11*h,.22f*h,.064f*h);
                    Rotate("Neck",-14*w+19*h,27*w-42*h,-12*h);
                    Rotate("Head",21*drag-19*w,39*h,18*drag);
                    Rotate("ArmR",21*h);break;
                case "AttackBackhand":
                    Body(9*h,28*w-57*h,12*w-6*h,.1f*h,.055f*h);
                    Rotate("ArmR",-21*w-28*h,-44*w+21*h,21*h);
                    Rotate("ArmRMid",44*h,-16*drag);
                    Rotate("ArmRTip",0,43*drag);break;
                case "AttackPounce":
                    lift=Beat(u,.25f,.42f,.44f,.6f);
                    float land=Beat(u,.47f,.61f,.66f,1);
                    Body(-21*w+28*land,0,0,.43f*lift+.28f*land,.21f*w-.39f*lift+.18f*land);
                    Rotate("ArmL",-74*lift-36*land);
                    Rotate("ArmR",-74*lift-36*land);break;
                case "AttackScythe":
                    slash=h;
                    Body(-11*w+16*h,-33*w+41*h,15*w-15*h,.09f*h,.05f*h);
                    Rotate("ArmR",-86*h,-26*h,39*w);
                    Rotate("ArmL",26*drag);break;
                case "AttackPin":
                    pin=Beat(u,.03f,.32f,.37f,.54f);
                    Body(-17*pin+26*h,0,0,.21f*h,.22f*h-.026f*pin);
                    foreach(int s in Sides) Rotate("Arm"+Side(s),-85*pin-39*h,0,s*29*pin);
                    Rotate("Head",19*drag);break;
                case "AttackHose":
                    Body(-21*w+12*h,10*w-7*h,6*w,-.085f*w+.19f*h,.07f*w+.054f*h);
                    Rotate("Neck",-13*w+9*h,-8*w);
                    Rotate("Head",12*w-22*h,3*h,-7*w);
                    foreach(int s in Sides){
                        Rotate("Arm"+Side(s),-24*w+42*h,s*11*w,s*(13*w+21*h));
                        Rotate("Arm"+Side(s)+"Mid",-20*w+9*drag);
                    }
                    break;
                case "AttackLatch":
                    float load=Beat(u,0,.16f,.19f,.29f);
                    float flight=Clamp01((u-.2f)/.23f);
                    float arc=4*flight*(1-flight);
                    float clampOn=Beat(u,.31f,.46f,.73f,.85f);
                    float jerk=Sin((u-.43f)*PI*13)*clampOn;
                    float crouch=Beat(u,.77f,.87f,.89f,1);
                    lift=.48f*arc+.24f*clampOn;
                    hip.position+=V(.036f*jerk,lift-.23f*load-.13f*crouch,.08f*arc+.045f*clampOn);
                    Rotate("Chest",21*load-14*arc+7*clampOn+6*jerk+16*crouch,7*jerk,-8*jerk);
                    Rotate("Head",-24*load+15*arc+12*jerk,9*jerk,8*clampOn);
                    foreach(int s in Sides){
                        var a="Arm"+Side(s);
                        Rotate(a,34*load-62*arc,s*14*clampOn,s*(54*arc+32*crouch));
                        Rotate(a+"Mid",-16*load-23*arc);
                        Contact(a,V(s*(.29f+.35f*arc),1.38f+.36f*arc+.06f*jerk,1.06f),
                            Beat(u,.21f,.37f,.73f,.93f));
                    }
                    break;
                case "AttackTwin":
                    float wind=Beat(u,0,.26f,.32f,.51f);
                    float follow=Beat(u,.32f,.59f,.68f,1);
                    Body(-9*wind+16*follow,-23*wind+25*follow,6*wind-9*follow,.11f*follow,.08f*follow);
                    foreach(int s in Sides){
                        var a="Arm"+Side(s);
                        float delay=s==1?0:.088f;
                        float cut=Rise(u,.255f+delay,.61f+delay);
                        float angle=Lerp(81,-37,cut)*Deg2Rad;
                        float sweep=Beat(u,.04f,.27f,.64f+delay,1);
                        Contact(a,V(s*1.16f*Sin(angle),1.28f+s*.19f+.17f*wind-.22f*cut,
                            .33f+1.03f*Cos(angle)),sweep);
                        Rotate(a+"Tip",-22*sweep,0,-s*20*follow);
                    }
                    break;
                case "AttackHammer":
                    float seconds=u*3.6f;
                    float raised=Beat(seconds,0,.83f,2.76f,3.055f);
                    float charge=Beat(seconds,1.82f,2,2.72f,2.96f);
                    float smash=Beat(seconds,2.76f,3.055f,3.17f,3.6f);
                    float pound=Sin((seconds-2)*PI*8)*charge;
                    Body(-13*raised+21*charge+35*smash,10*raised+9*smash,
                        7*raised-7*smash+3*pound,.11f*smash,.09f*raised+.12f*smash+.037f*pound);
                    Rotate("ArmL",-130*raised-68*smash-12*charge,15*smash,-24*raised);
                    Rotate("ArmLMid",-15*raised+19*smash-5*Sin(phase*6)*raised);
                    Rotate("ArmR",22*smash+27*pound,0,36*raised);
                    Rotate("Head",11*raised,-9*charge,6*pound);
                    break;
                case "AttackSweep":
                    Body(-6*w+13*h,-37*w+48*h,-12*w,.09f*h,.044f*h);
                    Rotate("ArmL",-47*w-83*h,-26*w+28*h,-38*w);
                    Rotate("ArmR",17*drag);break;
                case "AttackRetch":
                    float cramp=Beat(u,.01f,.23f,.58f,.94f);
                    float heave=Beat(u,.08f,.17f,.18f,.27f)+Beat(u,.26f,.33f,.35f,.45f);
                    float spit=Beat(u,.46f,.56f,.64f,.82f);
                    float shiver=Sin(u*PI*32)*cramp;
                    hip.position+=V(-.045f*cramp,-.14f*cramp-.045f*heave,.10f*spit);
                    Rotate("Hip",10*cramp,0,4*heave);
                    Rotate("Chest",31*cramp+15*heave-16*spit,-12*cramp+12*spit,6*cramp+2*shiver);
                    Rotate("Neck",13*cramp+9*heave-30*spit,7*cramp,5*shiver);
                    Rotate("Head",10*heave-18*spit+7*cramp,4*cramp+3*shiver,11*heave);
                    Rotate("ArmR",-44*cramp+16*spit,0,-38*cramp);
                    Rotate("ArmRMid",23*cramp+11*heave,0,13*cramp);
                    Rotate("ArmRTip",-17*cramp,7*shiver,22*cramp);
                    Rotate("ArmL",-12*cramp,0,-15*cramp);
                    Rotate("ArmLMid",-77*cramp,-23*cramp,49*cramp);
                    Rotate("ArmLTip",20*cramp,8*shiver);
                    break;
                case "AttackIV":
                    Body(-17*w+24*h,-19*w+24*h,8*w-8*h,.13f*h,.075f*h);
                    Rotate("ArmR",-14*w+79*h);Rotate("ArmRMid",21*drag);
                    Rotate("ArmRTip",24*drag); Rotate("ArmL",26*h);break;
                case "AttackClaw":
                    Body(-9*w+14*h,17*w-27*h,7*h,.11f*h,.042f*h);
                    Rotate("ArmL",-31*w-78*h,29*h,-21*w);
                    Rotate("ArmLMid",-19*h);Rotate("ArmLTip",35*drag);break;
                default: throw new System.ArgumentException(move);
            }
        }
        if(kind==Kind.OxygenPatient)
        {
            // Let the hose hang under gravity instead of swinging rigidly with the face.
            float compression=Clamp01((1.22f-bone["Hose"].position.y)*2.6f);
            bone["Hose"].rotation=Quaternion.Euler(-12-16*compression+3*wave,0,3*Sin(phase*2));
            var end=bone["HoseEnd"];
            float fold=Acos(Clamp((end.position.y-.015f)/.644f,0,1))*Rad2Deg;
            end.rotation=Quaternion.Euler(-Max(11+4*wave,fold+3),0,-4*wave);
            if(move=="AttackHose")
            {
                float draw=Beat(u,.06f,.28f,.33f,.48f);
                float thrust=Beat(u,.32f,.48f,.56f,.86f);
                bone["Hose"].rotation=Quaternion.Euler(-12-38*draw-77*thrust,22*draw,4*wave);
                end.rotation=Quaternion.Euler(-12-64*Beat(u,.22f,.49f,.57f,.81f),-6*draw,6*wave);
            }
            if(move=="AttackLatch"){
                float curl=Beat(u,.15f,.37f,.76f,.99f);
                bone["Hose"].rotation*=Quaternion.Euler(0,0,44*curl);
                end.rotation*=Quaternion.Euler(0,0,-34*curl);
            }
        }
        if(kind==Kind.IVPatient)
        {
            float swing=walk?13*Sin(phase-.87f):move.StartsWith("Hit")?22*Sin(phase*1.45f)*Sin(PI*u):
                move=="AttackRetch"?16*Sin(phase*3)*Sin(PI*u):0;
            bone["Bag"].rotation=Quaternion.Euler((move=="AttackIV"?-44*Beat(u,.35f,.56f,.6f,.92f):0)+5*wave+swing,0,4*wave+.55f*swing);
        }
        if(kind==Kind.CastPatient)
        {
            // The plaster extends almost to the floor. Cant the shoulder outward
            // just enough to clear the leading rim of the cast during the stride.
            var shoulder=bone["ArmL"];
            var palm=bone["ArmLTip"];
            var heel=palm.position+palm.TransformDirection(V(.015f,-.112f,.04f));
            var offset=heel-shoulder.position;
            float planar=V(offset.x,0,offset.z).magnitude;
            float clear=.028f+.14f*planar/Max(.01f,offset.magnitude);
            if(heel.y<clear)
            {
                float target=Acos(Clamp((shoulder.position.y-clear)/offset.magnitude,0,1));
                float angle=Atan2(planar,-offset.y);
                var axis=Vector3.Cross(offset,Vector3.up);
                shoulder.rotation=Quaternion.AngleAxis((target-angle)*Rad2Deg,axis)*shoulder.rotation;
            }
        }
        if(move=="AttackHammer"&&u*3.6f>=2&&u*3.6f<=2.75f)
            Feet(true,Repeat((u*3.6f-2)*2.666667f,1),0,0,0);
        else Feet(walk,u,lift,pin,slash);
    }

    static float BeatNod(float u) => Beat(u,.22f,.28f,.3f,.44f)-.6f*Beat(u,.41f,.48f,.49f,.61f);

    void Feet(bool walk,float u,float lift,float pin,float slash)
    {
        foreach(int s in Sides)
        for(int pair=0;pair<(Spider?4:1);pair++)
        {
            string leg="Leg"+Side(s)+pair;
            var foot=bind[leg+"Tip"];
            float stride=new[]{.46f,.31f,.42f,.29f,.34f,.32f}[(int)kind];
            if(walk)
            {
                float t=Repeat(u+(s>0?.5f:0)+pair*.5f,1);
                float swing=Max(0,2*t-1);
                foot.z+=stride*(t<=.5f ? .5f-2*t : -.5f+Rise(swing,0,1));
                foot.y+=(Spider?.16f:.102f)*Pow(Sin(PI*swing),2);
                foot.x+=s*.035f*Sin(PI*swing);
                if(kind==Kind.IVPatient)
                    foot+=V(s*.026f,s<0?-.06f:.034f,.013f)*Pow(Sin(PI*swing),2);
            }
            if(Spider)
            {
                foot+=V(-s*.11f,.39f,.54f)*lift;
                if(pair==0) foot+=V(s*.24f,.87f,.18f)*pin;
                if(pair==0 && s==1) foot+=V(-1.02f,.42f,.46f)*slash;
            }
            else if(kind==Kind.OxygenPatient && lift>0)
                foot+=V(s*.34f,1.38f,-.44f+s*.24f)*lift;
            var basePoint=bind[leg];
            var restAxis=bind[leg+"Tip"]-basePoint;
            var pole=Vector3.ProjectOnPlane(bind[leg+"Mid"]-basePoint,restAxis);
            // The hind tibiae are longer than the femurs. Spread the feet as
            // the body drops so the knees can fold without driving a toe below ground.
            if(Spider)
            {
                var delta=foot-bone[leg].position;
                float min=Abs(bone[leg+"Mid"].localPosition.magnitude-bone[leg+"Tip"].localPosition.magnitude)+.012f;
                if(delta.sqrMagnitude<min*min)
                {
                    var horizontal=V(delta.x,0,delta.z);
                    foot+=horizontal.normalized*(Sqrt(min*min-delta.y*delta.y)-horizontal.magnitude);
                }
            }
            if(kind==Kind.IVPatient)pole=V(s*.31f,0,1);
            Reach(leg,foot,pole.normalized,true);
        }
    }
}

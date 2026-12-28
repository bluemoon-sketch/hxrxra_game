using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    static float Rise(float t,float a,float b) => SmoothStep(0,1,InverseLerp(a,b,t));
    static float Beat(float t,float start,float peak,float hold,float end)
        => Rise(t,start,peak)*(1-Rise(t,hold,end));

    // Lock the wrist to a short contact arc. The rest of the gesture stays FK.
    void Contact(string arm,Vector3 target,float weight,Vector3? pole=null)
    {
        if(weight<=0) return;
        var a=bone[arm];
        var b=bone[arm+"Mid"];
        var before=a.rotation;
        var forearm=b.rotation;
        Reach(arm,target,pole??V(arm.EndsWith("R")?1:-1,-.6f,-.15f),false);
        var after=b.rotation;
        a.rotation=Quaternion.Slerp(before,a.rotation,weight);
        b.rotation=Quaternion.Slerp(forearm,after,weight);
    }

    void Pose(string move,float u)
    {
        if(Chief && (move=="Walk"||move=="Run")){SurgeonGait(u,move=="Run");return;}
        if(move=="Launch"&&kind==Kind.OxygenPatient){OxygenLaunch(u);return;}
        if(move=="Run"&&kind==Kind.OxygenPatient){OxygenSprint(u);return;}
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
                if(Spider && walk) continue;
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
                    Rotate("Chest",3*wave,4*sw,-6*wave);
                    if(walk) SpiderWalkArms(phase);
                    break;
                case Kind.OxygenPatient:
                    if(walk)
                    {
                        // Lower the pelvis at contact and transfer weight over the supporting foot.
                        float load=Cos(2*phase-.36f);
                        hip.position=bind["Hip"]+V(-.044f*wave,-.047f-.024f*load,.011f*Sin(2*phase));
                        hip.rotation=Quaternion.Euler(3+2*load,8*sw,-4*wave);
                        bone["Chest"].localRotation=Quaternion.Euler(3+3*load,-15*sw,7*wave);
                        Rotate("Neck",-3*load,3*sw,-3*wave);
                        Rotate("Head",3*Sin(phase*2-.8f),-3*sw,2*wave);
                        foreach(int side in Sides)
                        {
                            string arm="Arm"+Side(side);
                            bone[arm].localRotation=Quaternion.Euler(-side*19*Cos(phase-.28f),0,side*3);
                            bone[arm+"Mid"].localRotation=Quaternion.Euler(-7+side*7*Cos(phase-.64f),0,0);
                        }
                        break;
                    }
                    Rotate("Chest",5*breath+5*BeatNod(u));
                    Rotate("Head",-5*breath);break;
                case Kind.CastPatient:
                    if(walk){
                        // The cast drags the left shoulder down as the left foot takes the weight.
                        float load=Max(0,wave);
                        hip.position=bind["Hip"]+V(-.052f*wave,-.058f-.026f*Cos(phase*2-.25f)-.018f*load,0);
                        hip.rotation=Quaternion.Euler(3,8*sw,-4*wave);
                        bone["Chest"].localRotation=Quaternion.Euler(3+5*load,-13*sw,6*wave);
                        bone["ArmR"].localRotation=Quaternion.Euler(-20*Cos(phase-.25f),0,4);
                        bone["ArmL"].localRotation=Quaternion.Euler(6*Cos(phase-.8f),0,-3);
                        Rotate("Head",5*load,3*sw,-7*wave);
                        break;
                    }
                    Rotate("Chest",0,3*sw,-4*sw);
                    Rotate("Head",3*sw,0,-7*sw);break;
                case Kind.IVPatient:
                    if(walk){
                        float swayStep=Sin(phase-.47f);
                        float limp=Pow(Max(0,Sin(phase+.75f)),2);
                        hip.position=bind["Hip"]+V(-.032f*wave,-.061f-.025f*Cos(phase*2)-.030f*limp,.012f*Sin(phase*2));
                        hip.rotation=Quaternion.Euler(5*limp,7*sw,4*swayStep);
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
                case "AttackWeb":
                case "Ascend":
                case "Descend":
                case "AttackBite":
                    SpiderPose(move,u,ref lift,ref pin);
                    break;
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
                    foreach(int s in Sides){
                        string arm="Arm"+Side(s);
                        float rake=Beat(u,.33f,.52f,.57f,.86f);
                        Rotate(arm,-85*pin-39*h,0,s*29*pin);
                        Contact(arm,V(s*(.52f-.43f*rake),1.06f-.23f*drag,1.26f),rake);
                        Rotate(arm+"Tip",38*drag,0,-s*28*h);
                    }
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
                    // Plant, rake diagonally down with the right, then uncoil into a left backslash.
                    float wind=Beat(u,0,.25f,.285f,.44f);
                    float dip=Beat(u,.275f,.435f,.465f,.625f);
                    float follow=Beat(u,.47f,.65f,.69f,.96f);
                    float recoil=Beat(u,.68f,.79f,.805f,1);
                    float twist=31*wind-29*dip+34*follow-6*recoil;
                    hip.position+=V(.075f*wind-.092f*dip+.066f*follow,
                        -.09f*wind-.18f*dip-.048f*follow-.084f*recoil,
                        -.052f*wind+.17f*dip+.135f*follow+.05f*recoil);
                    Rotate("Hip",0,.19f*twist);
                    Rotate("Chest",-13*wind+26*dip+4*follow+12*recoil,.81f*twist,11*wind-13*dip+10*follow);
                    Rotate("Head",8*wind-22*dip-8*recoil,-.71f*twist,-6*wind+9*dip-15*follow);
                    foreach(int s in Sides){
                        var a="Arm"+Side(s);
                        bool right=s>0;
                        float cut=right?Rise(u,.265f,.517f):Rise(u,.418f,.73f);
                        float sweep=right?Beat(u,0,.245f,.49f,.82f):Beat(u,.16f,.43f,.7f,1);
                        float angle=Lerp(78,-37,cut)*Deg2Rad;
                        float height=right?Lerp(1.82f,.69f,cut):Lerp(.98f,1.6f,cut);
                        // Pull the elbow back while the hand opens to the side. A purely
                        // lateral pole lines up with the wrist during the left wind-up.
                        var goal=V(s*1.13f*Sin(angle),height,.31f+1.12f*Cos(angle));
                        var origin=bone[a].position;
                        var reach=goal-origin;
                        float limit=bone[a+"Mid"].localPosition.magnitude+bone[a+"Tip"].localPosition.magnitude;
                        // Ease into extension instead of locking the elbow at full reach.
                        float excess=Max(0,reach.magnitude/limit-.72f);
                        if(excess>0)goal=origin+reach.normalized*limit*(.72f+.26f*(1-Exp(-excess/.26f)));
                        Contact(a,goal,sweep,V(.62f*s,-.86f,-.85f));
                        float snap=right?Beat(u,.342f,.418f,.444f,.56f):Beat(u,.525f,.606f,.64f,.77f);
                        Rotate(a+"Tip",14*sweep-35*snap,-s*14*snap,s*(12*sweep-26*cut*sweep));
                    }
                    break;
                case "AttackHammer":
                    CastDrive(u*3.6f);
                    break;
                case "AttackSweep":
                    Body(-6*w+13*h,-37*w+48*h,-12*w,.09f*h,.044f*h);
                    Rotate("ArmL",-47*w-83*h,-26*w+28*h,-38*w);
                    Rotate("ArmR",17*drag);break;
                case "AttackRetch":
                    float cramp=Beat(u,.01f,.23f,.84f,.995f);
                    float heave=Beat(u,.08f,.17f,.18f,.27f)+Beat(u,.26f,.33f,.35f,.45f);
                    float spit=Beat(u,.46f,.56f,.85f,.97f);
                    float surge=Beat(u,.54f,.61f,.63f,.71f)+Beat(u,.71f,.77f,.80f,.89f);
                    float shiver=Sin(u*PI*32)*cramp;
                    hip.position+=V(-.045f*cramp,-.14f*cramp-.045f*heave-.023f*surge,.10f*spit);
                    Rotate("Hip",10*cramp,0,4*heave);
                    Rotate("Chest",31*cramp+15*heave-10*spit+4*surge,-12*cramp+12*spit,6*cramp+2*shiver);
                    Rotate("Neck",13*cramp+9*heave-25*spit-2*surge,7*cramp,5*shiver);
                    Rotate("Head",10*heave-9*spit+7*cramp,4*cramp+3*shiver,11*heave);
                    Rotate("ArmR",-44*cramp+16*spit,0,-38*cramp);
                    Rotate("ArmRMid",23*cramp+11*heave,0,13*cramp);
                    Rotate("ArmRTip",-17*cramp,7*shiver,22*cramp);
                    Rotate("ArmL",-12*cramp,0,-15*cramp);
                    Rotate("ArmLMid",-77*cramp,-23*cramp,49*cramp);
                    Rotate("ArmLTip",20*cramp,8*shiver);
                    break;
                case "AttackIV":
                    float shove=Beat(u,.29f,.46f,.54f,.93f);
                    Body(-18*w+43*shove,-19*w+23*shove,9*w-5*shove,.555f*shove-.075f*w,.095f*w+.213f*shove);
                    Rotate("ArmR",-23*w-48*shove,0,-19*shove);
                    Rotate("ArmLMid",-97*w);
                    Rotate("ArmL",-8*w,0,-24*w);
                    Contact("ArmL",V(.035f,1.11f,1.58f),shove);
                    Rotate("ArmLTip",-16*shove);
                    lift=Beat(u,.19f,.41f,.57f,.96f);
                    Rotate("Head",-12*shove);
                    break;
                case "AttackClaw":
                    Body(-9*w+14*h,17*w-27*h,7*h,.11f*h,.042f*h);
                    Rotate("ArmL",-31*w-78*h,29*h,-21*w);
                    Rotate("ArmLMid",-19*h);Rotate("ArmLTip",35*drag);break;
                default: throw new System.ArgumentException(move);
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
            if(move=="AttackHammer")clear+=.047f*Beat(u*3.6f,.12f,.48f,.72f,1.26f)
                +.01f*Beat(u*3.6f,2.60f,2.66f,2.70f,2.76f);
            if(walk)
            {
                // Keep the loaded arm outside the stride. When it passes vertical,
                // the projected forearm alone can't define a stable swing direction.
                float azimuth=(39-19*Cos(phase-.72f))*Deg2Rad;
                float down=Clamp(shoulder.position.y-.112f-.018f*Cos(phase),0,offset.magnitude);
                float radius=Sqrt(Max(0,offset.sqrMagnitude-down*down));
                var target=V(-Cos(azimuth)*radius,-down,Sin(azimuth)*radius);
                shoulder.rotation=Quaternion.FromToRotation(offset,target)*shoulder.rotation;
            }
            else if(heel.y<clear)
            {
                float target=Acos(Clamp((shoulder.position.y-clear)/offset.magnitude,0,1));
                float angle=Atan2(planar,-offset.y);
                var axis=Vector3.Cross(offset,Vector3.up);
                shoulder.rotation=Quaternion.AngleAxis((target-angle)*Rad2Deg,axis)*shoulder.rotation;
            }
        }
        if(move=="AttackHammer")DriveFeet(u*3.6f);
        else Feet(walk,u,lift,pin,slash);
    }

    // Reach opposite the leading foreleg. Fold the elbow first, then let the wrist
    // drop as the arm extends, keeping both claws inside the front pair of legs.
    void SpiderWalkArms(float phase)
    {
        foreach(int s in Sides)
        {
            string arm="Arm"+Side(s);
            float t=phase+(s>0?PI:0);
            float reach=Sin(t-.96f);
            float fold=Sin(t+.21f);
            float trail=Sin(t-1.52f);
            float flare=12+5*Sin(t+.66f);
            bone[arm].localRotation=Quaternion.Euler(-4-14*reach,0,s*flare);
            bone[arm+"Mid"].localRotation=Quaternion.Euler(-32-19*fold,s*5,-s*(8+5*fold));
            bone[arm+"Tip"].localRotation=Quaternion.Euler(25+16*trail+8*fold,s*(9-8*trail),-s*7);
        }
    }

    void SpiderPose(string move,float u,ref float lift,ref float pin){
        var hip=bone["Hip"];
        if(move=="AttackWeb"){
            // The actor pivots rear-first. Brace on the front legs, then kick the spinnerets three times.
            float arch=Beat(u,0,.22f,.79f,1);
            float kick=0;
            for(int i=0;i<3;i++){
                float shot=.28f+.22f*i;
                kick+=Beat(u,shot-.06f,shot+.025f,shot+.04f,shot+.14f);
            }
            hip.position+=V(0,.14f*arch+.048f*kick,.085f*kick);
            Rotate("Hip",29*arch+7*kick);
            Rotate("Chest",-12*arch+9*kick);
            Rotate("Neck",16*arch,-32*arch);
            foreach(int s in Sides){
                Rotate("Arm"+Side(s),-48*arch+9*kick,0,s*23*arch);
                Rotate("Arm"+Side(s)+"Mid",18*arch);
            }
        }else if(move=="AttackBite"){
            float hold=Beat(u,0,.22f,.78f,1);
            float bite=Beat(u,.19f,.31f,.39f,.5f)+Beat(u,.5f,.6f,.68f,.85f);
            // Lead with the open throat and keep the face tilted back over the shoulders.
            hip.position+=V(0,.022f*hold-.092f*bite,.16f*hold+.14f*bite);
            Rotate("Chest",8*hold+19*bite,3*hold*Sin(17*u));
            Rotate("Neck",-23*hold-9*bite);
            Rotate("Head",-16*hold+5*bite,6*bite,-8*bite);
            pin=.83f*hold;
            foreach(int s in Sides){
                string arm="Arm"+Side(s);
                Rotate(arm,-54*hold,0,s*38*Beat(u,0,.12f,.16f,.32f));
                Contact(arm,V(.18f*s,1.15f-.08f*bite,1.26f),hold);
                Rotate(arm+"Tip",32*hold,0,-38*s*hold);
            }
        }else{
            bool up=move=="Ascend";
            float pull=up?Beat(u,.18f,.4f,.85f,1):Beat(u,0,.1f,.5f,.77f);
            float brace=up?Beat(u,0,.15f,.21f,.35f):Beat(u,.56f,.74f,.79f,1);
            lift=.78f*pull;
            hip.position+=V(0,.19f*pull-.14f*brace,0);
            Rotate("Hip",14*brace-9*pull,0,6*pull*Sin(11*u));
            Rotate("Chest",-23*pull+14*brace);
            Rotate("Head",-28*pull+15*brace);
            foreach(int s in Sides){
                float reach=pull*(.5f+.5f*s*Sin(19*u));
                Rotate("Arm"+Side(s),-109*pull-32*reach-13*brace,0,s*(15*pull+26*brace));
                Rotate("Arm"+Side(s)+"Mid",-37*pull+22*reach);
            }
        }
    }
    static float BeatNod(float u) => Beat(u,.22f,.28f,.3f,.44f)-.6f*Beat(u,.41f,.48f,.49f,.61f);

    // Linear stance followed by a bent-knee recovery. The two pairs of
    // arms counter-swing in opposition to keep the tools apart.
    void SurgeonGait(float u,bool run)
    {
        float phase=2*PI*u,drive=Cos(phase),lean=Sin(phase);
        float step=run?Ponyeo.WardMonster.SurgeonRunStep:Ponyeo.WardMonster.SurgeonWalkStep;
        float stance=run?Ponyeo.WardMonster.SurgeonRunStance:1;
        float load=Cos(phase*2-(run?1.45f:.35f));
        var hips=bone["Hip"];
        hips.position=bind["Hip"]+V(-(run?.032f:.046f)*lean,run?-.105f-.041f*load:-.058f-.023f*load,0);
        hips.rotation=Quaternion.Euler(run?5:0,(run?10:6)*drive,-3*lean);
        Rotate("Chest",run?5+3*load:2*load,-(run?20:12)*drive,5*lean);
        Rotate("Head",run?-8-3*load:3*load,6*drive,-4*lean);
        foreach(int side in Sides){
            string leg="Leg"+Side(side)+"0";
            float t=Repeat(2*u+(side>0?1:0),2);
            float swing=InverseLerp(stance,2,t);
            float lift=Sin(PI*swing);
            var foot=bind[leg+"Tip"];
            foot.x=side*((run?.22f:.26f)+.036f*lift);
            foot.z=step*(stance*.5f-t+2*Rise(swing,0,1));
            float roll=(run?29:13)*Sin(2*PI*swing)*lift;
            SprintFoot(leg,foot,side,.22f,(run?.196f:.118f)*lift*lift,roll);
            float arc=side*drive*(run?21:12);
            Rotate("Arm"+Side(side),arc,0,side*3*lean);
            Rotate("Arm"+Side(side)+"Mid",-.42f*arc);
            Rotate("Aux"+Side(side),-arc,side*4*lean,side*(run?8:3));
            Rotate("Aux"+Side(side)+"Mid",(run?-18:-6)+.42f*arc);
        }
    }

    void SprintFoot(string leg,Vector3 foot,int side,float spread,float lift,float roll)
    {
        // Roll around the toe or heel, keeping the sole clear of the floor.
        float angle=Abs(roll)*Deg2Rad;
        float clearance=(roll>0?.244f:.08f)*Sin(angle)-.075f*(1-Cos(angle));
        foot.y+=Max(lift,clearance);
        Reach(leg,foot,V(side*spread,0,1),true);
        Rotate(leg+"Tip",roll);
    }

    // Absorb the drop, plant the rear foot and drive the opposite arm into stride.
    void OxygenLaunch(float u)
    {
        if(u>=1){OxygenSprint(0);return;}
        float sink=Rise(u,0,.35f), push=Rise(u,.43f,1);
        float load=sink-.83f*push;
        var hips=bone["Hip"];
        hips.position=bind["Hip"]+V(-.02f*push,-.055f-.235f*load,-.115f*sink+.155f*push);
        hips.rotation=Quaternion.Euler(6+10*load,12*push,4*load);
        Rotate("Chest",6+9*load,-28*push,-6*load);
        Rotate("Neck",-8-12*sink,9*push,-3);
        Rotate("Head",-5*push,8*push,-4*load);
        foreach(int side in Sides)
        {
            string leg="Leg"+Side(side)+"0",arm="Arm"+Side(side);
            var foot=bind[leg+"Tip"];
            foot.x=side*.2f;
            foot.z=-side*(.21f+.15f*push);
            SprintFoot(leg,foot,side,.4f,0,side>0?28*push:0);
            Rotate(arm,16+15*load-23*push-side*51*push,side*10,side*(20+15*load-12*push));
            Rotate(arm+"Mid",-12-17*sink-side*16*push,side*6,side*5);
            Rotate(arm+"Tip",13+16*load,-side*6);
        }
    }

    // Short ground contact followed by a flight interval and a heel recovery.
    void OxygenSprint(float u)
    {
        const float stance=Ponyeo.WardMonster.OxygenStance;
        const float step=Ponyeo.WardMonster.OxygenStride;
        float phase=2*PI*u, drive=Cos(phase-.32f), load=Cos(2*phase-1.9f);
        var hips=bone["Hip"];
        hips.position=bind["Hip"]+V(-.043f*Sin(phase+.45f),-.088f-.052f*load,.028f);
        hips.rotation=Quaternion.Euler(7+3*load,12*drive,-6*Sin(phase));
        Rotate("Chest",7+4*load,-28*drive,9*Sin(phase+.3f));
        Rotate("Neck",-10-4*load,9*drive,-4);
        Rotate("Head",-7+3*Sin(2*phase),6*drive,-4*Sin(phase));
        foreach(int side in Sides)
        {
            string leg="Leg"+Side(side)+"0", arm="Arm"+Side(side);
            float t=Repeat(2*u+(side>0?1:0),2);
            float swing=InverseLerp(stance,2,t);
            float lift=Sin(PI*swing);
            var foot=bind[leg+"Tip"];
            foot.z=.035f+step*(stance*.5f-t+2*Rise(swing,0,1));
            foot.x=side*(.17f+.04f*lift);
            float roll=42*Beat(t,.54f,.92f,1.06f,1.58f)-13*Beat(t,1.44f,1.7f,1.83f,2);
            SprintFoot(leg,foot,side,.18f,lift*lift*(.33f+.18f*Cos(PI*swing)),roll);
            // The long arms rake ahead on opposite beats. Keep the mask facing forward.
            float reach=side*Cos(phase-.23f);
            Rotate(arm,-7-52*reach,side*9,side*(9+8*Sin(phase)));
            Rotate(arm+"Mid",-28-16*reach,side*6,side*5);
            Rotate(arm+"Tip",16+14*Sin(phase*2-.7f),-side*6);
        }
    }

    void Feet(bool walk,float u,float lift,float pin,float slash)
    {
        float stepLength=kind switch {
            Kind.CastPatient=>Ponyeo.WardMonster.CastStepLength,
            Kind.IVPatient=>Ponyeo.WardMonster.IVStepLength,
            Kind.OxygenPatient=>Ponyeo.WardMonster.OxygenStepLength,
            _=>0
        };
        bool patientWalk=walk&&stepLength>0;
        foreach(int s in Sides)
        for(int pair=0;pair<(Spider?4:1);pair++)
        {
            string leg="Leg"+Side(s)+pair;
            var foot=bind[leg+"Tip"];
            float swingPhase=0;
            if(patientWalk)
            {
                float t=Repeat(2*u+(s>0?1:0),2);
                swingPhase=Max(0,t-1);
                // Linear stance, then return with matching velocity at toe-off and landing.
                var (width,center,height)=kind switch {
                    Kind.CastPatient=>(.218f,-.018f,s<0?.093f:.136f),
                    Kind.IVPatient=>(.094f,0f,s<0?.058f:.123f),
                    _=>(.185f,.014f,s<0?.133f:.105f)
                };
                foot.x=s*(width+.034f*Sin(PI*swingPhase));
                foot.z=center+stepLength*(.5f-t+2*Rise(swingPhase,0,1));
                foot.y+=height*Pow(Sin(PI*swingPhase),2);
            }
            else if(walk)
            {
                float stride=Chief?.46f:Spider?.42f:.31f;
                float t=Repeat(u+(s>0?.5f:0)+pair*.5f,1);
                float swing=Max(0,2*t-1);
                foot.z+=stride*(t<=.5f ? .5f-2*t : -.5f+Rise(swing,0,1));
                foot.y+=(Spider?.16f:.102f)*Pow(Sin(PI*swing),2);
                foot.x+=s*.035f*Sin(PI*swing);
            }
            if(Spider)
            {
                foot+=V(-s*.11f,.39f,.54f)*lift;
                if(pair==0) foot+=V(s*.24f,.87f,.18f)*pin;
                if(pair==0 && s==1) foot+=V(-1.02f,.42f,.46f)*slash;
            }
            else if(kind==Kind.OxygenPatient && lift>0)
                foot+=V(s*.34f,1.38f,-.44f+s*.24f)*lift;
            else if(kind==Kind.IVPatient&&lift>0)
                foot+=V(s*.095f*lift,.09f*Sin(PI*lift),(s<0?.78f:.19f)*lift);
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
            else if(patientWalk)pole=V(s*(kind==Kind.CastPatient?.24f:.14f),0,1);
            Reach(leg,foot,pole.normalized,true);
            if(patientWalk)
            {
                float roll=kind==Kind.IVPatient&&s<0?6:14;
                bone[leg+"Tip"].rotation=Quaternion.Euler(roll*Sin(2*PI*swingPhase)*Sin(PI*swingPhase),0,0);
            }
        }
    }
}

using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Poses the duplicate only. The encounter owns translation, facing and ceiling roll.
    internal sealed class CrawlerMotion {
        internal const float RetreatCycle=.33f;
        readonly Transform root,hip,chest,head;
        readonly Chain[] arms=new Chain[2],legs=new Chain[2];
        readonly Vector3 bindHip;
        readonly Transform[] bones;
        readonly Quaternion[] outgoing;
        string last;
        float previous;
        Vector3 oldHip;

        // The crawler's rear toes are weighted to the shin, not the Foot marker.
        // Solve to the middle of the actual toe fan and roll the shin about it.
        readonly struct Chain {
            readonly Transform upper,lower,end;
            readonly Vector3 a,b,pole;
            readonly float l,r;
            readonly bool hand;
            readonly int side;
            public Chain(Transform joint,bool isHand,int sign){
                upper=joint;lower=upper.GetChild(0);end=lower.GetChild(0);
                hand=isHand;side=sign;
                a=lower.localPosition;
                b=hand?end.localPosition:new Vector3(sign*.127f,-.352f,-.141f);
                l=a.magnitude;r=b.magnitude;
                pole=hand?new Vector3(sign,.47f,-.33f):new Vector3(sign,.24f,.83f);
            }
            public void Place(Transform root,Vector3 target,Quaternion claw){
                var origin=root.InverseTransformPoint(upper.position);
                var aim=target-origin;
                Solve(root,aim,claw);
                if(hand)return;
                // The three tips of the rear claw roll across the ground as the shin pitches.
                for(int i=0;i<3;i++){
                    var shin=Quaternion.Inverse(root.rotation)*lower.rotation;
                    float height=(shin*new Vector3(-side*.018f,-.003f,-.106f)).y;
                    height=Min(height,(shin*new Vector3(side*.018f,-.002f,.126f)).y);
                    height=Min(height,(shin*new Vector3(side*.061f,0,.204f)).y);
                    aim.y=target.y-origin.y-height;
                    Solve(root,aim,claw);
                }
            }
            void Solve(Transform root,Vector3 dir,Quaternion claw){
                float d=Clamp(dir.magnitude,Abs(l-r)+.001f,l+r-.001f);
                dir.Normalize();
                float along=(d*d+l*l-r*r)/(2*d);
                var bend=Vector3.ProjectOnPlane(pole,dir).normalized;
                var elbow=dir*along+bend*Sqrt(Max(0,l*l-along*along));
                upper.rotation=root.rotation*Quaternion.FromToRotation(a,elbow);
                lower.rotation=root.rotation*Quaternion.FromToRotation(b,d*dir-elbow);
                if(hand)end.rotation=root.rotation*claw;
                else end.localRotation=Quaternion.identity;
            }
        }

        internal CrawlerMotion(Transform root){
            this.root=root;
            hip=root.Find("Hip");chest=hip.Find("Chest");head=chest.Find("Head");
            bindHip=hip.localPosition;
            bones=hip.GetComponentsInChildren<Transform>(true);
            outgoing=new Quaternion[bones.Length];
            for(int i=0;i<2;i++){
                string suffix=i==0?"L":"R";
                arms[i]=new Chain(chest.Find("Shoulder"+suffix),true,2*i-1);
                legs[i]=new Chain(hip.Find("Thigh"+suffix),false,2*i-1);
            }
            var clips=root.GetComponent<Animation>();
            if(clips){clips.Stop();clips.enabled=false;}
        }

        // Anchor a contact in the room until the limb is ready to step back.
        // Opposite hand and foot travel together on the diagonal.
        Vector3 GuardContact(Vector3 home,float time,float offset,float height){
            const float stance=.39f;
            float beat=Repeat((time-.22f)/RetreatCycle+offset,1);
            float anchor=time+(.5f*stance-beat)*RetreatCycle;
            HospitalTour.AmbushRetreat(HospitalTour.GuardStart+time,out _,out var here);
            Vector3 At(float seconds){
                HospitalTour.AmbushRetreat(Min(HospitalTour.GuardHit,HospitalTour.GuardStart+seconds),out var hero,out var hunter);
                var facing=Quaternion.LookRotation(hero-hunter);
                return root.InverseTransformVector(hunter-here+facing*home);
            }
            float swing=InverseLerp(stance,1,beat);
            var goal=Vector3.Lerp(At(anchor),At(anchor+RetreatCycle),SmoothStep(0,1,swing));
            var gap=Vector3.ClampMagnitude(goal-home,.31f);
            return home+gap+Vector3.up*(height*Sin(PI*swing));
        }

        internal void Sample(string action,float seconds,float turn=0,float pivot=0){
            float t=Max(0,seconds);
            if(last!=action||t<previous){
                oldHip=hip.localPosition;
                for(int i=0;i<bones.Length;i++)outgoing[i]=bones[i].localRotation;
            }
            float blend=last==null?1:SmoothStep(0,1,t/(action is "Land" or "Rebound"?.045f:.082f));
            last=action;previous=t;
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float Pulse(float a,float b,float c)=>E(a,b)*(1-E(b,c));
            bool rush=action=="Rush",ceiling=action=="Ceiling";
            bool reverse=action=="Backpedal";
            bool moving=rush||ceiling||reverse||action=="Run";
            float cycle=reverse?-t/RetreatCycle:t/(rush?.27f:ceiling?.40f:.34f);
            bool guard=action=="GuardRetreat";
            if(guard)cycle=(t-.22f)/RetreatCycle;
            float phase=2*PI*cycle, wave=Sin(phase),doubleBeat=Cos(phase*2-1.86f);
            float breath=Sin(4.5f*t);
            float load=0,extension=0,tuck=0,hang=0,brace=0,clamp=0,punch=0,swipe=0,back=0;
            float tilt=0,twist=0,bank=0,nod=0,look=0,roll=0;
            float x=0,y=.007f*breath,z=0;
            int lead=1;
            switch(action){
                case "Backpedal":case "Run":case "Rush":case "Ceiling":
                    x=.032f*wave;y=-.039f-.029f*doubleBeat;z=.029f*Sin(2*phase);
                    tilt=-8+3*doubleBeat;twist=12*Cos(phase-.24f);bank=-7*wave;
                    nod=-7-4*doubleBeat;look=-twist*.79f;roll=wave*4;
                    if(reverse){tilt-=7;nod-=11;roll+=11*wave;}
                    if(ceiling){y+=.035f;tilt-=6;nod-=16;}
                    if(rush){z+=.036f;nod-=5;}
                    break;
                case "GuardRetreat":
                    // Show the near claw, check the pursuer once, then recoil from the bar.
                    brace=E(.04f,.24f)*(1-E(.87f,1.16f));
                    punch=Pulse(.46f,.60f,.78f);
                    tuck=E(.94f,1.16f);
                    float scuttle=E(.16f,.33f)*(1-E(.97f,1.17f));
                    x=.052f*brace+.036f*wave*scuttle;
                    y=-.037f*brace-.023f*doubleBeat*scuttle+.031f*punch;
                    z=-.061f*brace+.118f*punch-.04f*tuck;
                    tilt=-4-10*brace+7*punch+9*tuck;
                    twist=13*brace-24*punch+6*wave*scuttle;
                    bank=-8*brace+6*wave*scuttle+6*punch;
                    look=-twist;nod=-5-9*brace+7*punch;roll=-bank*.74f;
                    break;
                case "Windup":
                    load=E(0,.32f);back=load;
                    x=.013f*Sin(39*t)*load;
                    tilt=-6*load;twist=9*load;nod=-11*load+3*Sin(55*t)*load;roll=-14*load;
                    break;
                case "Rebound":
                    float shock=Pulse(0,.085f,.36f);
                    back=shock;load=Pulse(.13f,.32f,.52f);
                    tilt=-22*shock;twist=-18*shock;bank=12*shock;
                    nod=-24*Pulse(.03f,.12f,.34f);roll=21*shock;brace=shock;
                    break;
                case "Slash":
                    // Right, left. A new strike every .5 s, with the other arm bearing weight.
                    lead=Repeat(t,1)<.5f?1:-1;
                    float u=Repeat(t,.5f);
                    float draw=SmoothStep(0,1,u/.13f);
                    float cut=SmoothStep(0,1,(u-.13f)/.17f);
                    swipe=draw*(1-SmoothStep(0,1,(u-.30f)/.20f));
                    punch=SmoothStep(0,1,(u-.095f)/.14f)*(1-SmoothStep(0,1,(u-.235f)/.19f));
                    twist=lead*(22*swipe-44*cut*swipe);bank=lead*11*swipe;
                    tilt=-5*swipe;x=-lead*.065f*swipe;z=.136f*punch;
                    nod=-9*swipe;look=-twist*.65f;
                    break;
                case "Pounce":case "Jump":case "Escape":
                    bool escape=action=="Escape",vertical=action=="Jump";
                    float launch=escape?.19f:vertical?.13f:.10f;
                    load=Pulse(0,launch,launch+.13f);
                    extension=E(launch,launch+.15f);
                    tuck=E(launch+.08f,launch+.27f);
                    hang=vertical?0:E(.36f,.59f);
                    tilt=(-26-13*(vertical?1:0))*extension+21*hang;
                    twist=(escape?-11:7)*extension;bank=escape?9*extension:0;
                    nod=-14*extension+15*hang;roll=-twist;
                    y=.052f*extension;z=.068f*extension;
                    break;
                case "Drop":
                    tuck=1-E(.07f,.32f);brace=E(0,.18f);
                    tilt=-16*tuck;bank=8*tuck;nod=12*tuck-6;roll=-13*tuck;
                    break;
                case "Land":
                    load=Pulse(0,.09f,.38f);brace=1-E(.08f,.36f);
                    z=.05f*load;bank=-6*load;tilt=-4*load;
                    nod=12*load-16*Pulse(.115f,.23f,.38f);
                    break;
                case "Grab":case "Hold":
                    bool hold=action=="Hold";
                    extension=hold?1:E(.045f,.235f);
                    clamp=hold?1:E(.225f,.36f);
                    float wrench=hold?Pow(Max(0,Cos(4*PI*t)),4):0;
                    float strain=clamp*(Sin(2*PI*t+.41f)+.32f*Sin(31*t));
                    if(hold){
                        z=.085f*wrench-.049f*Sin(t*4*PI);
                        x=.058f*strain;
                    }
                    tilt=-27*extension-8*clamp+13*wrench;
                    bank=strain*5;twist=7*strain;
                    y=.008f*extension;z+=.107f*extension-.075f*clamp;
                    nod=-12*extension+15*clamp+strain*9+13*wrench;roll=14*strain;
                    break;
                case "Pain":
                    float hit=Pulse(0,.115f,.47f),heave=Pulse(.35f,.66f,1.02f);
                    load=E(.18f,.4f)*(1-E(1.06f,1.4f));
                    brace=load;back=hit;
                    float shake=Sin(48*t)*load;
                    x=.09f*(heave-hit);y=-.04f*load;
                    tilt=-28*hit-18*heave;twist=-22*hit+20*heave;
                    bank=21*hit-17*load;nod=-26*hit+6*load-13*heave+4*shake;
                    roll=-27*hit+33*load+6*shake;look=26*heave;
                    break;
                case "Feint":
                    // Coil, throw both claws up, then pull back into the window jump.
                    load=Pulse(0,.105f,.23f);
                    extension=Pulse(.105f,.265f,.54f);
                    tuck=Pulse(.29f,.47f,.63f);
                    y=.076f*extension;
                    z=.071f*extension-.048f*tuck;
                    tilt=13*load-36*extension+9*tuck;
                    twist=11*load-13*extension+18*tuck;
                    bank=-9*extension;nod=-22*extension+9*load;roll=-19*extension;
                    break;
                case "Dodge":
                    float duck=Pulse(.02f,.16f,.42f);
                    load=duck;back=duck;brace=duck;
                    bank=-23*duck;twist=25*duck;nod=-8*duck;roll=31*duck;
                    x=-.135f*duck;z=-.06f*duck;
                    break;
                case "Stun":
                    float limp=E(0,.16f)*(1-E(1.17f,1.5f));
                    float spasm=Pulse(.38f,.42f,.57f)+Pulse(.84f,.89f,1.04f);
                    load=limp;brace=limp;
                    tilt=-14*limp-7*spasm;bank=-24*limp;twist=15*limp;
                    x=-.094f*limp;y=-.068f*limp;
                    roll=56*limp-12*spasm;nod=8*limp-14*spasm;look=9*limp;
                    break;
                default:
                    tilt=-2-2*breath;bank=2.8f*Sin(t*3.1f);
                    look=9*Sin(2.55f*t);roll=6*Sin(3.4f*t)+7*Pow(Max(0,Sin(4.8f*t)),12);
                    nod=-3+2*Sin(6*t);
                    break;
            }
            twist+=11*turn;
            look+=16*turn;
            bank-=5*turn;
            hip.localPosition=bindHip+new Vector3(x,y-.112f*load,z-.089f*back);
            hip.localRotation=Quaternion.Euler(.35f*tilt,.36f*twist,.42f*bank);
            chest.localRotation=Quaternion.Euler(.65f*tilt,.64f*twist,.58f*bank);
            head.localRotation=Quaternion.Euler(nod,look,roll);

            // The face hangs below the sternum. Keep the brow and hair off the contact plane.
            float floor=root.InverseTransformPoint(head.TransformPoint(.026f,-.508f,.034f)).y;
            floor=Min(floor,root.InverseTransformPoint(head.TransformPoint(.029f,-.498f,-.013f)).y);
            floor=Min(floor,root.InverseTransformPoint(head.TransformPoint(-.028f,-.479f,.017f)).y);
            if(floor<.005f)hip.localPosition+=Vector3.up*(.005f-floor);

            for(int i=0;i<2;i++){
                int s=2*i-1;
                var hand=new Vector3(s*(.422f+.068f*brace),.202f,.365f+.08f*brace);
                var toe=new Vector3(s*.437f,.009f,-.401f);
                var claw=Quaternion.identity;
                if(guard){
                    float travel=E(.18f,.30f)*(1-E(1.02f,1.18f));
                    // Draw the outside heel under the hip to clear the desk on the sidestep.
                    if(s<0){
                        float narrow=E(.49f,.75f)*(1-E(1.02f,1.18f));
                        toe+=new Vector3(.19f,0,.082f)*narrow;
                    }
                    toe=Vector3.Lerp(toe,GuardContact(toe,t,i*.5f+.5f,.135f),travel);
                    hand=Vector3.Lerp(hand,GuardContact(hand,t,i*.5f,.13f),travel);
                    if(s<0){
                        var raised=new Vector3(-.31f+.18f*punch,.68f+.052f*wave+.19f*punch,.41f+.30f*punch);
                        hand=Vector3.Lerp(hand,raised,brace);
                        claw=Quaternion.Euler(-54*brace-19*punch,26*brace-36*punch,-19*brace);
                    }
                }else if(moving){
                    float beat=Repeat(cycle+i*.5f,1);
                    float stride=reverse?.61f:rush?1.49f:ceiling?1.06f:1.24f;
                    float stance=rush?.305f:.38f;
                    float swing=InverseLerp(stance,1,beat);
                    float lift=Sin(PI*swing);
                    // Shorten the inside stride and reach across with the outside claw.
                    // In place, drive the front and rear contacts around opposite
                    // arcs rather than running a full forward stride into a wall.
                    stride*=Lerp(1-.31f*s*turn,-s*turn*.52f,pivot);
                    float lateral=pivot*turn*(.5f*stance-beat+SmoothStep(0,1,swing));
                    hand.x+=.62f*lateral;
                    hand.x+=.11f*turn*lift;
                    hand.z+=stride*(.5f*stance-beat+SmoothStep(0,1,swing));
                    hand.x+=s*.079f*lift;
                    hand.y+=.193f*lift;
                    claw=Quaternion.Euler(25*lift*Cos(PI*swing),s*13*lift,-s*9*lift);
                    float hind=Repeat(beat+.46f,1);
                    float kick=InverseLerp(stance,1,hind);
                    toe.z+=.88f*stride*(.5f*stance-hind+SmoothStep(0,1,kick));
                    toe.x+=s*.043f*Sin(PI*kick)-.63f*pivot*turn*(.5f*stance-hind+SmoothStep(0,1,kick));
                    toe.y+=.145f*Sin(PI*kick);
                }else if(action=="Slash"&&s==lead){
                    float across=SmoothStep(0,1,(Repeat(t,.5f)-.13f)/.17f);
                    hand.x+=s*swipe*Lerp(.24f,-.65f,across);
                    hand.y+=swipe*Lerp(.46f,.21f,across);
                    hand.z+=.56f*punch-.058f*swipe;
                    claw=Quaternion.Euler(-32*punch,-s*54*across*swipe,-s*22*swipe);
                }else if(action=="Feint"){
                    float rake=Pulse(.11f,.25f+.022f*i,.5f);
                    hand+=new Vector3(-s*.19f*rake,(1.145f+.047f*s)*rake,.285f*rake-.1f*load);
                    toe.z+=.14f*tuck;
                    claw=Quaternion.Euler(-69*rake,-s*24*rake,-s*34*rake);
                }else if(action is "Grab" or "Hold"){
                    toe.x-=s*.062f*extension;toe.z+=.075f*extension;
                    hand+=new Vector3(-s*(.07f*extension+.155f*clamp),.604f*extension-.094f*clamp+s*.01f*bank,
                        .526f*extension-.21f*clamp);
                    claw=Quaternion.Euler(-57*extension,-s*41*clamp,-s*30*extension);
                }else if(action is "Pounce" or "Escape" or "Jump"){
                    hand+=new Vector3(s*(.096f*extension-.184f*hang),.80f*extension-.55f*hang,
                        .435f*extension+.038f*hang);
                    toe+=new Vector3(-s*.12f*tuck,.27f*tuck,-.22f*extension+.18f*tuck);
                    claw=Quaternion.Euler(-67*extension+45*hang,-s*18*extension,0);
                }else if(action=="Drop"){
                    hand.y+=.19f*tuck;toe.y+=.31f*tuck;
                    hand.x+=s*.11f*tuck;claw=Quaternion.Euler(-21*tuck,0,0);
                }else if(action=="Stun"){
                    hand.x+=s*.125f*load;
                    hand.z+=s*.15f*load;
                    toe.x+=s*.069f*load;
                }else if(action=="Windup"){
                    hand.z-=.109f*load;
                    hand.x+=s*.062f*load;
                }else if(action=="Rebound"){
                    hand.y+=.28f*back;
                    claw=Quaternion.Euler(-39*back,s*20*back,0);
                }
                arms[i].Place(root,hand,claw);
                legs[i].Place(root,toe,Quaternion.identity);
            }
            if(blend<1){
                hip.localPosition=Vector3.Lerp(oldHip,hip.localPosition,blend);
                for(int i=0;i<bones.Length;i++)
                    bones[i].localRotation=Quaternion.Slerp(outgoing[i],bones[i].localRotation,blend);
            }
        }
    }
}

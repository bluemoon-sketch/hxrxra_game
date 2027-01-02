using System.Linq;
using UnityEngine;

namespace Ponyeo {
    // Local-space blocking for the recoil, seated landing, brace and rise.
    // Sample over Idle each LateUpdate, leaving the controller upright on the tiles.
    internal sealed class HororaTumble {
        readonly Transform root,hips,spine,chest,head;
        readonly Limb leftLeg,rightLeg,leftArm,rightArm;
        readonly bool thrown,holdingTool,sujin;
        readonly HororaPlayer hero;

        internal readonly struct Limb {
            readonly Transform top,joint,end;
            public void LimitBend(float degrees){
                var upper=joint.position-top.position;
                var lower=end.position-joint.position;
                float angle=Vector3.Angle(upper,lower);
                if(angle<=degrees)return;
                var rotation=end.rotation;
                joint.rotation=Quaternion.AngleAxis(degrees-angle,Vector3.Cross(upper,lower))*joint.rotation;
                end.rotation=rotation;
            }
            public void Roll(Transform root,float angle)=>end.rotation=Quaternion.AngleAxis(angle,root.right)*end.rotation;
            public Vector3 KneeDirection(Transform root)=>root.InverseTransformDirection(joint.position-top.position).normalized;
            public Vector3 FootPosition(Transform root)=>root.InverseTransformPoint(end.position);
            public Limb(Transform a,Transform b,Transform c){top=a;joint=b;end=c;}
            public void Reach(Transform root,Vector3 goal,Vector3 pole,float weight,bool plantFoot=false){
                var a=top.position;
                var aim=root.TransformPoint(goal)-a;
                float l=Vector3.Distance(a,joint.position),r=Vector3.Distance(joint.position,end.position);
                float dist=Mathf.Clamp(aim.magnitude,Mathf.Abs(l-r)+.001f,l+r-.001f);
                var axis=aim.normalized;
                var bend=Vector3.ProjectOnPlane(root.TransformDirection(pole),axis).normalized;
                float along=(l*l+dist*dist-r*r)/(2*dist);
                var middle=a+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,l*l-along*along));
                var rest=end.rotation;
                var from=top.rotation;
                var fold=joint.localRotation;
                top.rotation=Quaternion.FromToRotation(joint.position-a,middle-a)*from;
                joint.rotation=Quaternion.FromToRotation(end.position-middle,a+axis*dist-middle)*joint.rotation;
                top.rotation=Quaternion.Slerp(from,top.rotation,weight);
                joint.localRotation=Quaternion.Slerp(fold,joint.localRotation,weight);
                if(plantFoot)end.rotation=rest;
            }
        }
        // Start on the surgeon's wrist, spring away, then catch the landing on a
        // staggered stance. Targets are in the player's facing frame throughout.
        internal void BreakSurgeonGrip(float t){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float coil=E(0,.19f)*(1-E(.19f,.36f));
            float kick=E(.17f,.34f)*(1-E(.38f,.62f));
            float fly=E(.28f,.45f)*(1-E(.45f,.79f));
            float brace=E(.55f,.84f)*(1-E(.95f,1.39f));
            float turn=E(.24f,.7f)*(1-E(.89f,1.35f));
            float weight=E(.02f,.23f)*(1-E(1.06f,1.43f));
            float height=.51f*(1-E(.37f,.79f))+.095f*fly-.055f*coil;
            hips.position+=root.TransformDirection(-.078f*brace,-.554f*brace+.095f*fly-.055f*coil,-.073f*brace);
            hips.rotation=Quaternion.AngleAxis(22*turn-14*coil,root.up)*hips.rotation;
            spine.rotation=Quaternion.AngleAxis(26*coil-21*kick+78*brace,root.right)
                *Quaternion.AngleAxis(-16*turn+32*brace,root.forward)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(-34*brace-11*coil+12*fly,root.right)*head.rotation;

            var knee=new Vector3(-.16f,.09f+height+.37f*coil+.44f*kick+.16f*fly,.14f+.21f*coil+.51f*kick);
            var trailing=new Vector3(.19f,.09f+height+.13f*coil+.26f*fly,-.19f-.14f*fly);
            leftLeg.Reach(root,knee,new Vector3(-.44f,.4f,1),weight,true);
            rightLeg.Reach(root,trailing,new Vector3(.58f,.3f,1),weight,true);
            var reach=new Vector3(-.28f,1.37f+height,.47f);
            var hand=Vector3.Lerp(reach,new Vector3(-.51f,1.1f,.12f),E(.33f,.59f));
            var plant=root.InverseTransformPoint(hero.leftShoulder.position);
            plant.y=.04f;
            plant.z+=.06f;
            hand=Vector3.Lerp(hand,plant,E(.55f,.83f));
            hand=Vector3.Lerp(hand,new Vector3(-.26f,1.03f,.24f),E(.94f,1.34f));
            float free=E(.18f,.34f)*(1-E(1.09f,1.43f));
            leftArm.Reach(root,hand,new Vector3(-1,-.22f,-.31f),free);
            PlantHand(E(.68f,.83f)*(1-E(.94f,1.12f)),true);
            rightArm.Reach(root,new Vector3(.24f+.36f*turn,1.36f+height-.29f*turn,.46f-.66f*turn),
                new Vector3(1,-.5f,-.41f),free);
        }

        public HororaTumble(HororaPlayer player,bool thrown=false,bool holdingTool=false,bool sujin=false){
            this.sujin=sujin;
            this.thrown=thrown;
            hero=player;
            this.holdingTool=holdingTool;
            root=player.transform;
            var rig=player.visual.GetComponentsInChildren<Transform>();
            Transform Bone(string name)=>rig.First(b=>b.name==name);
            hips=Bone("Hips");spine=Bone("Spine");chest=Bone("Chest");head=Bone("Head");
            Limb Leg(string s)=>new(Bone("Thigh."+s),Bone("Shin."+s),Bone("Foot."+s));
            Limb Arm(string s)=>new(Bone("UpperArm."+s),Bone("Forearm."+s),Bone("Hand."+s));
            leftLeg=Leg("L");rightLeg=Leg("R");leftArm=Arm("L");rightArm=Arm("R");
        }

        // The capsule owns the travel. Counter-swing the feet in the air, then
        // take the weight on the trailing leg as the knockback decelerates.
        internal void CatchPush(float t,Vector3 away){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float kick=E(0,.19f)*(1-E(.24f,.68f));
            float land=E(.4f,.75f)*(1-E(.75f,1));
            var axis=Vector3.Cross(root.up,away);
            var travel=root.InverseTransformDirection(away);
            var l=leftLeg.FootPosition(root);
            var r=rightLeg.FootPosition(root);
            hips.position+=away*(.062f*kick-.039f*land)-root.up*(.05f*kick+.112f*land);
            spine.rotation=Quaternion.AngleAxis(21*kick-19*land,axis)*spine.rotation;
            chest.rotation=Quaternion.AngleAxis(-10*kick+8*land,root.up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(12*E(.12f,.33f)*(1-E(.34f,.73f))-10*land,axis)*head.rotation;
            leftLeg.Reach(root,l+travel*(.19f*land-.16f*kick)+Vector3.up*.12f*kick,
                new Vector3(-.31f,0,1),1,true);
            rightLeg.Reach(root,r+travel*(.12f*kick-.1f*land)+Vector3.up*.06f*kick,
                new Vector3(.37f,0,1),1,true);
        }

        // Layer a wince onto locomotion without interrupting a swing or moving the player.
        internal void FlashFlinch(float time){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
            float recoil=E(0,.11f)*(1-E(.11f,.31f));
            float curl=E(.14f,.38f)*(1-E(.46f,.92f));
            spine.rotation=Quaternion.AngleAxis(19*curl-10*recoil,root.right)
                *Quaternion.AngleAxis(8*curl-4*recoil,root.forward)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(15*curl-8*recoil,root.right)
                *Quaternion.AngleAxis(19*curl+12*recoil,root.up)*head.rotation;
        }

        // A catch step carries the weight to one foot while the other stays on its
        // previous tile. The torso follows the landing a little later than the foot.
        internal sealed class Recovery {
            readonly HororaTumble rig;
            readonly Vector3 origin,travel;
            readonly Quaternion facing;
            readonly (float time,float distance,float lateral,float twist,float dip)[] steps;
            readonly bool rightFirst;
            readonly Vector3 leftStart,rightStart;
            Vector3 left,right;
            float weight,roll,dip,guard,twist;
            int next;

            public Recovery(HororaTumble rig,Vector3 from,Vector3 to,Quaternion facing,bool rightFirst,
                params (float,float,float,float,float)[] steps){
                this.rig=rig;
                origin=from;
                travel=to-from;
                this.facing=facing;
                this.rightFirst=rightFirst;
                this.steps=steps;
                // The first foot may still be raised from the knee strike.
                leftStart=new Vector3(-.115f,.09f,.025f);
                rightStart=new Vector3(.115f,.09f,-.02f);
            }

            public void Move(float time,float cover,AudioSource cues){
                float Smooth(float u)=>Mathf.SmoothStep(0,1,u);
                var side=facing*Vector3.right;
                var position=origin;
                float last=0;
                guard=cover;
                left=origin+facing*leftStart;
                right=origin+facing*rightStart;
                roll=dip=twist=0;
                weight=Smooth(time/.12f);
                for(int i=0;i<steps.Length;i++){
                    var beat=steps[i];
                    bool onRight=(i%2==0)==rightFirst;
                    float phase=Mathf.Clamp01((time-last)/(beat.time-last));
                    float land=Smooth(phase*1.25f);
                    float shift=Smooth(phase);
                    var target=origin+travel*beat.distance+side*beat.lateral;
                    var lift=Vector3.up*((i==0?.105f:.071f)*4*land*(1-land));
                    if(onRight)right=Vector3.Lerp(right,target+facing*rightStart,land)+lift;
                    else left=Vector3.Lerp(left,target+facing*leftStart,land)+lift;
                    position=Vector3.Lerp(position,target,shift);
                    twist=Mathf.Lerp(twist,beat.twist,shift);
                    roll=Mathf.Lerp(roll,(onRight?-1:1)*beat.dip,shift);
                    dip=Mathf.Lerp(dip,beat.dip,land);
                    if(i==next&&phase>=.8f){
                        if(beat.dip>.20f)cues.PlayOneShot(Resources.Load<AudioClip>("WardAudio/Steps/HororaStep"+(i%6)),.25f+.31f*beat.dip);
                        next++;
                    }
                    if(phase<1)break;
                    last=beat.time;
                }
                rig.root.SetPositionAndRotation(position,facing*Quaternion.Euler(0,twist*.44f,0));
            }

            public void Apply(){
                var root=rig.root;
                rig.hips.position+=root.TransformDirection(-.048f*roll,-.15f*dip,-.04f*dip);
                rig.leftLeg.Reach(root,root.InverseTransformPoint(left),new Vector3(-.32f,0,1),weight,true);
                rig.rightLeg.Reach(root,root.InverseTransformPoint(right),new Vector3(.32f,0,1),weight,true);
                rig.spine.rotation=Quaternion.AngleAxis(18*roll,root.forward)*
                    Quaternion.AngleAxis(twist,root.up)*Quaternion.AngleAxis(27*dip-15*guard,root.right)*rig.spine.rotation;
                rig.head.rotation=Quaternion.AngleAxis(-.86f*twist,root.up)*
                    Quaternion.AngleAxis(-14*dip,root.right)*rig.head.rotation;
                float catchLeft=Mathf.Clamp01(-roll),catchRight=Mathf.Clamp01(roll);
                rig.leftArm.Reach(root,new Vector3(-.2f-.41f*catchLeft,1.28f-.47f*catchLeft,.28f-.35f*catchLeft),
                    new Vector3(-1,-1,0),Mathf.Max(guard,catchLeft));
                rig.rightArm.Reach(root,new Vector3(.16f+.48f*catchRight,1.32f-.38f*catchRight,.26f-.43f*catchRight),
                    new Vector3(1,-1,0),Mathf.Max(guard,catchRight));
            }
        }

        internal void WallStartle(float flinch,float listen,float brace){
            var l=leftLeg.FootPosition(root);
            var r=rightLeg.FootPosition(root);
            float weight=Mathf.Max(flinch,brace);
            hips.position+=root.TransformDirection(.04f*flinch-.09f*brace,-.08f*weight,-.06f*weight);
            leftLeg.Reach(root,l,new Vector3(-.45f,0,1),weight,true);
            rightLeg.Reach(root,r,new Vector3(.35f,0,1),weight,true);
            spine.rotation=Quaternion.AngleAxis(-13*flinch+17*brace,root.right)*
                Quaternion.AngleAxis(10*flinch-32*brace,root.up)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(21*listen-9*flinch+15*brace,root.up)*
                Quaternion.AngleAxis(12*flinch-10*listen-15*brace,root.right)*head.rotation;
            rightArm.Reach(root,new Vector3(.15f,1.18f+.18f*brace,.24f),new Vector3(1,-1,0),weight);
            leftArm.Reach(root,new Vector3(-.38f,.92f,.09f-.29f*brace),new Vector3(-1,-1,0),weight);
        }

        internal void SlamDoors(float weight,float angle,float gap){
            float wide=.82f-.55f*Mathf.Cos(angle);
            float forward=gap+.55f*Mathf.Sin(angle)-.06f;
            spine.rotation=Quaternion.AngleAxis(weight*16,root.right)*spine.rotation;
            leftArm.Reach(root,new Vector3(-wide,1.12f,forward),new Vector3(-1,-1,0),weight);
            rightArm.Reach(root,new Vector3(wide,1.08f,forward),new Vector3(1,-1,0),weight);
        }

        internal void GrabFloorKey(Vector3 key,float reach,float toolReach=0){
            var l=leftLeg.FootPosition(root);
            var r=rightLeg.FootPosition(root);
            var leftPole=new Vector3(hero.InTrackSuit?-.30f:-.46f,0,1);
            var rightPole=new Vector3(hero.InTrackSuit?-.18f:.54f,0,1);
            float solve=reach;
            float deep=0;
            if(hero.InMidnightTrack){
                // Blend knee directions, then solve the full chain to the planted soles.
                // Blending joint rotations after IK pulls both feet through the floor.
                float height=root.InverseTransformPoint(hips.position).y-.205f*reach;
                deep=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.45f,height));
                leftPole=Vector3.Lerp(leftLeg.KneeDirection(root),new Vector3(-.30f-.70f*deep,0,1),reach);
                rightPole=Vector3.Lerp(rightLeg.KneeDirection(root),new Vector3(-.18f+.1f*deep,0,1),reach);
                solve=1;
            }
            hips.position+=root.TransformDirection(.055f*reach,-.205f*reach,.048f*reach);
            if(hero.InMidnightTrack)RollPelvis(-(1+11.5f*deep)*reach);
            spine.rotation=Quaternion.AngleAxis((55-12*deep)*reach,root.right)*spine.rotation;
            if(hero.InTrackSuit)spine.rotation=Quaternion.AngleAxis(-(12+15*deep)*reach,root.forward)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(-17*reach,root.right)*head.rotation;
            var wrist=key+Vector3.up*.047f;
            if(toolReach>0){
                // Move the torso within reach before planting the feet. The tool stays in the hand.
                var palm=hero.rightPalm;
                var elbow=palm.parent;
                var origin=elbow.parent;
                float span=Vector3.Distance(origin.position,elbow.position)+Vector3.Distance(elbow.position,palm.position);
                var delta=key-origin.position;
                float lean=Mathf.Clamp(delta.magnitude-span-toolReach+.012f,0,.29f);
                hips.position+=delta.normalized*lean*Mathf.SmoothStep(0,1,reach);
                wrist=Vector3.MoveTowards(key,origin.position,toolReach);
            }
            leftLeg.Reach(root,l,leftPole,solve,true);
            rightLeg.Reach(root,r,rightPole,solve,true);
            var target=root.InverseTransformPoint(wrist);
            // Arc around the hem, then settle onto the same pickup point.
            float arc=hero.InLayeredSleeves?Mathf.Sin(Mathf.PI*reach):0;
            target+=new Vector3(.36f,.02f,.14f)*arc;
            rightArm.Reach(root,target,new Vector3(1,.3f,hero.InLayeredSleeves?.48f:-1),reach);
            if(hero.InGhostPunk){
                var shoulder=hero.rightPalm.parent.parent;
                shoulder.rotation=Quaternion.AngleAxis(6*arc,root.forward)*shoulder.rotation;
            }
            var support=hero.InLayeredSleeves?new Vector3(-.39f-.115f*deep,.51f+.105f*deep,.34f):new Vector3(-.31f,.40f,.26f);
            leftArm.Reach(root,support,new Vector3(-1,.25f,-1),reach);
        }

        internal void EvadeReach(float duck,float guard){
            var l=leftLeg.FootPosition(root);
            var r=rightLeg.FootPosition(root);
            hips.position+=root.TransformDirection(-.08f*duck,-.185f*duck,-.06f*duck);
            leftLeg.Reach(root,l,new Vector3(-.28f,0,1),duck,true);
            rightLeg.Reach(root,r,new Vector3(.28f,0,1),duck,true);
            spine.rotation=Quaternion.AngleAxis(-16*guard+39*duck,root.right)*
                Quaternion.AngleAxis(27*duck,root.forward)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(-14*duck-6*guard,root.right)*head.rotation;
            leftArm.Reach(root,new Vector3(-.26f,1.31f-.22f*duck,.22f),new Vector3(-1,-1,0),guard);
            rightArm.Reach(root,new Vector3(.12f,1.40f-.23f*duck,.23f),new Vector3(.92f,-.7f,.51f),guard);
        }

        // Brace on both feet, then drive the open right palm forward at chest height.
        internal void PushDoctor(float time,float distance){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
            float ready=E(0,.13f)*(1-E(.35f,.61f));
            float thrust=E(.10f,.20f)*(1-E(.28f,.54f));
            float brace=ready-thrust;
            var l=leftLeg.FootPosition(root);
            var r=rightLeg.FootPosition(root);
            float reach=Mathf.InverseLerp(.76f,1.20f,distance);
            hips.position+=root.TransformDirection(0,-.064f*brace-(.025f+.036f*reach)*thrust,
                -.055f*brace+(.062f+.20f*reach)*thrust);
            spine.rotation=Quaternion.AngleAxis((15+15*reach)*thrust-6*brace,root.right)*
                Quaternion.AngleAxis(18*brace-22*thrust,root.up)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(-12*thrust,root.right)*head.rotation;
            leftLeg.Reach(root,l,new Vector3(-.3f,0,1),ready,true);
            rightLeg.Reach(root,r,new Vector3(.3f,0,1),ready,true);

            var wrist=hero.rightPalm;
            var palm=new Vector3(.21f-.14f*thrust,1.14f+.15f*thrust,Mathf.Lerp(.18f,distance-.15f,thrust));
            rightArm.Reach(root,palm,new Vector3(.82f,-1,-.42f),ready);
            var axis=(hero.knuckle.position+hero.pinky.position)*.5f-wrist.position;
            var normal=Vector3.Cross(axis,hero.knuckle.position-hero.pinky.position);
            var turn=Quaternion.LookRotation(root.forward,root.up)*Quaternion.Inverse(Quaternion.LookRotation(normal,axis));
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,turn,ready)*wrist.rotation;
            foreach(var joint in hero.gripJoints)
                joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.identity,ready);
            hero.tour.EaseRightWrist();
        }

        // Pull the body back against the attack, brace both arms, chamber and kick.
        internal void RepelSpider(float t,float press,float push,float kick,float gaze){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float weight=E(.45f,.84f)*(1-E(2.13f,2.64f));
            float knee=E(1.44f,1.77f)*(1-E(2.06f,2.37f));
            float fight=press*Mathf.Sin(31*t);
            hips.position+=root.TransformDirection(-.085f*knee,-.072f*press+.015f*fight,-.105f*press+.074f*kick);
            spine.rotation=Quaternion.AngleAxis(-19*press+13*push-28*kick+2*fight,root.right)*
                Quaternion.AngleAxis(-18*knee+6*fight,root.up)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(18*press-20*push-37*gaze,root.right)*head.rotation;
            leftLeg.Reach(root,new Vector3(-.14f,.085f,-.11f),new Vector3(-.34f,0,1),weight,true);
            // Leave room to chamber the knee without folding the thigh into the waist.
            hero.SupportTrackThighs(weight);
            bool openKick=hero.InGhostPunk||hero.InMidnightTrack;
            var chamber=openKick?new Vector3(.115f,.41f,.36f):new Vector3(.09f,.57f,.19f);
            var load=Vector3.Lerp(new Vector3(.14f,.086f,.18f),chamber,knee);
            var boot=Vector3.Lerp(load,new Vector3(.04f,1.15f,.80f),kick);
            if(openKick)boot.z+=kick*(1-kick)*(.22f+.74f*kick);
            rightLeg.Reach(root,boot,
                new Vector3(.1f,1,.7f),weight,true);
            float z=.24f+.19f*push-.42f*kick;
            leftArm.Reach(root,new Vector3(-.19f-.22f*kick,1.35f+.022f*fight,z),new Vector3(-1,-.6f,0),weight);
            // Lift the guard on recoil. Let the elbow travel back so the
            // forearm stays in line with the hand instead of pointing at the side camera.
            var guard=new Vector3(.17f+.175f*kick,1.29f+.116f*kick-.025f*fight,z+.045f+.16f*kick);
            rightArm.Reach(root,guard,new Vector3(1,-.55f,-.85f*kick),weight);
        }

        // Keep the controller grounded while the Warden lifts the rig by both shoulders.
        public void Hoist(float height,float amount,float time){
            hips.position+=Vector3.up*height;
            spine.rotation=Quaternion.AngleAxis(-14*amount,root.right)*spine.rotation;
            head.rotation=Quaternion.AngleAxis((23+6*Mathf.Sin(19*time))*amount,root.right)*head.rotation;
            float kick=.19f*Mathf.Sin(time*14)*amount;
            leftLeg.Reach(root,new Vector3(-.16f,height+.21f+kick,-.22f+kick),new Vector3(-.23f,0,1),amount);
            rightLeg.Reach(root,new Vector3(.14f,height+.24f-kick,-.19f-kick),new Vector3(.24f,0,1),amount);
            leftArm.Reach(root,new Vector3(-.31f,height+1.33f,.31f),Vector3.left,amount);
            rightArm.Reach(root,new Vector3(.33f,height+1.29f,.35f),Vector3.right,amount);
        }
        internal void PushGrip(Vector3 grip,float amount,float time,float push,float effort){
            var local=root.InverseTransformPoint(grip);
            float shove=.068f*Mathf.Sin(time*18)+.10f*effort+.31f*push;
            var force=local+Vector3.forward*shove;
            leftArm.Reach(root,force+new Vector3(-.115f-(hero.InLayeredSleeves?.13f*Mathf.Sin(amount*Mathf.PI):0),.068f,0),new Vector3(-1,-.4f,0),amount);
            rightArm.Reach(root,force+new Vector3(.054f,.017f,.04f),new Vector3(1,-.7f,0),amount);
            spine.rotation=Quaternion.AngleAxis((8*Mathf.Sin(11*time)-16*push)*amount,root.forward)*spine.rotation;
        }
        // Hold the soles on the tiles while she folds down over her right hand.
        public void BendForChip(float bend,float gaze){
            // The long raincoat needs room above both knees. Share the bend
            // with the hips and let the heels rise as the shins fold back.
            if(hero.RainPickupBend>0||hero.InLayeredSleeves){
                float roll=61*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,1,bend));
                float angle=roll*Mathf.Deg2Rad;
                // Height change about the toe of the boot, in metres.
                float heel=.086f*Mathf.Cos(angle)+.162f*Mathf.Sin(angle)-.086f;
                var ankleL=Vector3.Lerp(leftLeg.FootPosition(root),new Vector3(-.139f,.086f,hero.InLayeredSleeves?-.222f:-.185f),bend);
                var ankleR=Vector3.Lerp(rightLeg.FootPosition(root),new Vector3(.118f,.086f,-.215f),bend);
                ankleL.y+=heel;
                ankleR.y+=heel;
                hips.position=Vector3.Lerp(hips.position,root.TransformPoint(hero.InLayeredSleeves?new Vector3(-.024f,.304f,-.103f):new Vector3(.015f,.304f,-.066f)),bend);
                // Keep the folded calves behind the open shorts as she reaches.
                // Share the extra distance between the hips and the rolling feet.
                if(hero.InPearSunday){
                    float low=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.29f,.98f,bend));
                    hips.position+=root.TransformVector(new Vector3(0,.066f,.093f)*low);
                    ankleL.z-=.139f*low;
                    ankleR.z-=.139f*low;
                }
                float hipPitch=(hero.InLayeredSleeves?17:36)*bend;
                hips.rotation=Quaternion.AngleAxis(hipPitch,root.right)*hips.rotation;
                spine.rotation=Quaternion.AngleAxis((hero.InLayeredSleeves?38:19)*bend,root.right)*spine.rotation;
                chest.rotation=Quaternion.AngleAxis(13*bend,root.right)*chest.rotation;
                head.rotation=Quaternion.AngleAxis(24*gaze-20*bend,root.right)*head.rotation;
                leftLeg.Reach(root,ankleL,new Vector3(-.14f,0,1),1,true);
                // Tuck the right knee inside the wide cuff as the hand reaches the chip.
                float tuck=hero.InTrackSuit?.265f*bend:0;
                rightLeg.Reach(root,ankleR,new Vector3(.04f-tuck,0,1),1,true);
                leftLeg.Roll(root,roll-hipPitch);
                rightLeg.Roll(root,roll-hipPitch);
                // Carry the flashlight forward while bending so the forearm
                // does not fold back into the short sleeve.
                leftArm.Reach(root,new Vector3(-.355f,.37f,.39f),new Vector3(-.76f,-.4f,-.3f),bend);
                if(hero.InGhostPunk)leftArm.LimitBend(129);
                return;
            }
            var left=Vector3.Lerp(leftLeg.FootPosition(root),new Vector3(-.14f,.086f,.08f),bend);
            var right=Vector3.Lerp(rightLeg.FootPosition(root),new Vector3(.14f,.086f,-.065f),bend);
            hips.position=Vector3.Lerp(hips.position,root.TransformPoint(.015f,.31f,-.09f),bend);
            spine.rotation=Quaternion.AngleAxis(73*bend,root.right)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(24*gaze-25*bend,root.right)*head.rotation;
            leftLeg.Reach(root,left,new Vector3(-.55f,.2f,1),1,true);
            rightLeg.Reach(root,right,new Vector3(.54f,.2f,1),1,true);
            leftArm.Reach(root,new Vector3(-.32f,.51f,.41f),new Vector3(-.76f,-.4f,-.3f),bend);
        }
        // Webbing traps the waist. Keep both soles planted as the head recoils,
        // the shoulders twist against the grip and the knees give on the second bite.
        internal void WebStruggle(float t,float side){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float Pulse(float a,float b,float c,float d)=>E(a,b)*(1-E(c,d));
            const float first=WardMonster.FirstClamp,second=WardMonster.SecondClamp;
            float hold=Pulse(0,.26f,1.99f,2.38f);
            if(hold<=0)return;
            float brace=Pulse(.03f,.44f,.53f,first);
            float jerk=Pulse(first-.035f,first+.073f,first+.105f,first+.34f);
            float pull=Pulse(.84f,1.07f,1.17f,1.42f);
            float snap=Pulse(second-.04f,second+.065f,second+.12f,second+.38f);
            float fold=Pulse(1.58f,1.87f,1.96f,2.36f);
            float shake=(Mathf.Sin(38*t)+.45f*Mathf.Sin(57*t))*(jerk+pull*.58f+snap+.52f*fold);
            float twist=side*(11*brace-17*jerk+19*pull-15*snap+8*fold+2*shake);
            var l=leftLeg.FootPosition(root);
            var r=rightLeg.FootPosition(root);
            float sag=.024f*hold+.041f*jerk+.027f*pull+.072f*snap+.109f*fold;
            hips.position+=root.TransformDirection(twist*.0016f,-sag,-.048f*brace-.031f*pull-.042f*fold);
            hips.rotation=Quaternion.AngleAxis(-.34f*twist,root.up)*hips.rotation;
            leftLeg.Reach(root,l,new Vector3(-.33f,0,1),1,true);
            rightLeg.Reach(root,r,new Vector3(.4f,0,1),1,true);

            float arch=-10*brace-15*jerk+9*pull-17*snap+22*fold+1.8f*shake;
            spine.rotation=Quaternion.AngleAxis(twist,root.up)*Quaternion.AngleAxis(arch,root.right)
                *Quaternion.AngleAxis(-twist*.41f,root.forward)*spine.rotation;
            float chin=9*brace-29*jerk+16*pull-32*snap+24*fold+3*shake;
            head.rotation=Quaternion.AngleAxis(chin,root.right)
                *Quaternion.AngleAxis(side*(18*hold+17*jerk-29*pull+21*snap),root.up)
                *Quaternion.AngleAxis(side*(9*pull-13*jerk+15*snap),root.forward)*head.rotation;

            // Short opposing tugs, elbows still caught inside the spider's arms.
            float tug=brace+.8f*pull+.3f*shake;
            rightArm.Reach(root,new Vector3(.18f,1.02f+.15f*tug-sag,.29f+.105f*tug-.06f*fold),
                new Vector3(.46f,-1,-.48f),hold);
            leftArm.Reach(root,new Vector3(hero.InLayeredSleeves?-.363f:-.22f,.75f+.11f*(jerk+snap)-sag,.14f+.074f*pull),
                new Vector3(-.47f,-.44f,-1),hold*.82f);
        }

        // Brace the monster's chest, glance down at the splash and drive the knee up.
        internal void SpiderBrace(float t){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float hold=E(1.15f,1.66f)*(1-E(5.94f,6.56f));
            float look=E(2.98f,3.36f)*(1-E(4.32f,4.77f));
            float strain=E(4.6f,5.47f)*(1-E(5.6f,5.84f));
            float shove=E(5.51f,5.83f)*(1-E(6,6.44f));
            float kick=E(5.36f,5.77f)*(1-E(5.85f,6.23f));
            hero.SupportBraceKick(kick,t);
            float tilt=E(0,.58f)*(1-E(1.15f,1.49f));
            head.rotation=Quaternion.AngleAxis(-28*tilt,root.right)*head.rotation;
            if(t<1.15f||t>=7.61f)return;
            float tremor=.009f*Mathf.Sin(t*39)*strain;
            float fall=E(1.27f,1.72f)*(1-E(5.98f,6.93f));
            Pose(Mathf.Lerp(Mathf.Min(1.12f,t-1.15f),3.12f,E(6.02f,7.61f)),fall*.54f);
            spine.rotation=Quaternion.AngleAxis(19*shove-5*strain,root.right)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(53*look,root.up)*Quaternion.AngleAxis(23*look-14*hold,root.right)*head.rotation;
            var palms=new Vector3(.154f,.77f+tremor+.11f*shove,.16f-.047f*strain+.29f*shove);
            rightArm.Reach(root,palms, new Vector3(.7f,-1,-.42f),hold);
            leftArm.Reach(root,new Vector3(-.159f,palms.y+.042f,palms.z+.026f),new Vector3(-.7f,-1,-.42f),hold);
            if(hero.InLayeredSleeves)
                rightLeg.Reach(root,new Vector3(.14f,.086f+.35f*kick,.43f+.03f*kick),new Vector3(.10f,1,.86f),hold,true);
            else rightLeg.Reach(root,new Vector3(.14f,.086f+.39f*kick,.32f-.25f*kick),new Vector3(.19f,1,.86f),hold,true);
        }
        // Extend the fingers for support, then let the palm roll off as the torso rises.
        void PlantHand(float weight,bool left=false){
            if(weight<=0)return;
            var wrist=left?hero.leftPalm:hero.rightPalm;
            var index=left?hero.leftIndex:hero.knuckle;
            var little=left?hero.leftLittle:hero.pinky;
            var across=index.position-little.position;
            var along=(index.position+little.position)*.5f-wrist.position;
            var basis=Quaternion.LookRotation(along,across);
            // The arm can reach full extension before the wrist reaches the tile.
            // Tilt the 13 cm hand down to compensate, keeping the thumb slightly raised.
            float drop=Mathf.Clamp((wrist.position.y-root.position.y-.015f)/.13f,0,.56f);
            var forward=left?root.TransformDirection(-.44f,0,.9f):root.TransformDirection(.82f,0,-.57f);
            var target=Quaternion.LookRotation(forward*Mathf.Sqrt(1-drop*drop)-root.up*drop,Vector3.Cross(forward,root.up)*(left?-1:1)+root.up*.23f);
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,target*Quaternion.Inverse(basis),weight)*wrist.rotation;
            foreach(var joint in left?hero.leftFingers:hero.gripJoints)
                joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.identity,weight);
            if(!left)hero.tour.EaseRightWrist();
        }

        // Change the lap angle before the two leg solves. The feet keep
        // their original orientation when Reach pins them to the floor.
        void RollPelvis(float roll){
            var upper=spine.rotation;
            hips.rotation=Quaternion.AngleAxis(-roll,root.right)*hips.rotation;
            spine.rotation=upper;
            leftLeg.Roll(root,roll);
            rightLeg.Roll(root,roll);
        }

        public void Pose(float time,float recline=0){
            float Ease(float start,float finish)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,finish,time));
            float weight=Ease(0,.14f)*(1-Ease(2.57f,3.06f));
            if(weight<=0)return;
            float fall=Mathf.Pow(Mathf.Clamp01(time/.45f),1.75f);
            float impact=Ease(.42f,.53f)*(1-Ease(.53f,.78f));
            float sit=Ease(.72f,1.33f);
            float tuck=Ease(1.4f,1.99f);
            float rise=Ease(1.93f,2.84f);
            float recoil=Ease(0,.22f)*(1-sit);
            float flight=thrown?Mathf.Clamp01(time/.45f):0;
            float lift=1.24f*flight*(1-flight);
            var seat=Vector3.Lerp(new Vector3(0,.865f,0),new Vector3(.03f,.145f,-.38f),fall);
            seat.y+=lift;
            seat+=new Vector3(0,.027f,-.03f)*impact;
            seat=Vector3.Lerp(seat,new Vector3(.08f,.275f,-.16f),tuck);
            seat=Vector3.Lerp(seat,new Vector3(0,.865f,0),rise);
            // Let the hips slide forward as the shoulders settle onto the floor.
            seat+=new Vector3(0,-.025f,.29f)*recline;
            hips.position=Vector3.Lerp(hips.position,root.TransformPoint(seat),weight);
            float lean=-37*recoil-13*impact-14*sit+54*tuck-40*rise-32*lift;
            // Leave the high knees room under the coat or loose sweatshirt.
            lean-=hero.OutfitLeanRelief*Ease(1.47f,1.87f)*(1-Ease(2.12f,2.62f));
            // Leave room for the knee beside the wide sleeve before standing up.
            float step=hero.InMidnightTrack?Ease(2.14f,2.59f):0;
            float cuff=hero.InMidnightTrack?tuck*(1-step):0;
            lean-=10*cuff;
            lean=Mathf.Lerp(lean,-76f+1.3f*Mathf.Sin(4*Time.time),recline);
            if(thrown)spine.rotation=Quaternion.AngleAxis(42*lift+11*impact,root.forward)*spine.rotation;
            spine.rotation=Quaternion.AngleAxis(lean,root.right)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(-Mathf.Lerp(.68f,.25f,recline)*lean+16*impact,root.right)*head.rotation;

            // Let one heel skid, then draw both feet underneath her before pushing off.
            float slide=Ease(.14f,.5f)*(1-tuck);
            // Leave room for the closed raincoat across the lap. Keep the
            // heels staggered and draw them back under the hips on the rise.
            bool plaid=hero.FoldAtHip;
            float covered=hero.InRaincoat&&!thrown?(1-rise)*(1-recline):0;
            float skid=0,settle=0;
            if(hero.InMidnightTrack){
                hero.SupportTrackThighs(weight);
                // Roll under the spine so the hip and thigh share the fold.
                float seated=Ease(.20f,.48f)*(1-Ease(2.08f,2.63f));
                float roll=seated*(29-13*tuck+23*recline);
                // A slam can begin while the feet are still lifted.
                RollPelvis(Mathf.Max(roll,52*recline*weight));
                covered=seated;
                // Open the knees during the landing, then return both heels for the rise.
                settle=seated*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,recline))*(1-tuck);
                skid=.16f*seated*recline+.04f*settle;
            }
            else if(plaid){
                // Roll the pelvis under the seated torso while the chest and
                // gaze follow the original recoil. Keep both boots on the tiles.
                RollPelvis(Ease(.21f,.47f)*(1-Ease(2.12f,2.62f))*(25+14*tuck+15*recline));
                covered=1-rise+.31f*slide;
            }
            leftLeg.Reach(root,new Vector3(-.15f,.086f+.088f*impact+1.58f*lift,.1f+.21f*slide+lift+covered*(.14f-.08f*slide)+skid),new Vector3(-.32f+.25f*covered,.5f,1),weight,true);
            // Keep the jogger cuff in front of the seat during the tuck.
            // Step the heel back once there is room under the rising hips.
            var heel=new Vector3(.15f,.086f+lift,-.08f+.17f*slide+.82f*lift+covered*(.25f-.023f*slide));
            heel+=new Vector3(.035f*cuff,.16f*step*(1-step),.21f*cuff);
            if(hero.InMidnightTrack)heel.z+=covered*(.07f*recline-.145f*tuck)+.20f*settle;
            rightLeg.Reach(root,heel,new Vector3(.43f-.29f*covered,.5f,1),weight,true);
            var brace=holdingTool?new Vector3(.36f,.09f,-.59f):new Vector3(.30f,.038f,-.58f);
            var hand=Vector3.Lerp(new Vector3(.42f,1.4f,.19f),brace,Ease(.12f,.49f));
            hand=Vector3.Lerp(hand,new Vector3(.32f,.19f,.13f),Ease(1.46f,1.99f));
            hand=Vector3.Lerp(hand,new Vector3(.22f,.88f,.075f),rise);
            if(hero.InLayeredSleeves){
                // Keep the palm behind the hip until the knee has cleared the hem.
                hand=Vector3.Lerp(hand,seat+new Vector3(.43f,-.16f,-.19f),Ease(1.32f,1.79f)*(1-Ease(2.18f,2.86f)));
                if(hero.InAutumnWalk)hand.x+=.14f*Ease(1.3f,1.77f)*(1-Ease(2.18f,2.8f));
                hand.x+=.13f*Ease(2.14f,2.39f)*(1-Ease(2.72f,3.04f));
            }
            hand+=new Vector3(.65f,1.86f,.3f)*lift;
            hand=Vector3.Lerp(hand,new Vector3(.48f,.063f,-.39f),recline);
            rightArm.Reach(root,hand,new Vector3(.56f,-.32f,-1),weight);
            if(!holdingTool)PlantHand(Ease(.22f,.44f)*(1-Ease(1.55f,1.93f)));
            else {
                // Keep the shaft outside the knee and nearly level until the hand lifts clear.
                var axis=hero.knuckle.position-hero.pinky.position;
                var alongFloor=root.TransformDirection(.12f,.065f,1);
                float hold=Ease(.16f,.43f)*(1-Ease(2.26f,2.94f));
                var wrist=hero.rightPalm;
                wrist.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,alongFloor),hold)*wrist.rotation;
            }
            var left=seat+new Vector3(-.22f,.62f-.28f*sit+.08f*rise,.24f);
            if((sujin||hero.InLayeredSleeves)&&hero.TorchEquipped){
                // Startle, then recover the light at chest level. Keep the wrist
                // relative to the shoulder as the torso rocks back and stands.
                float flinch=Ease(.01f,.18f)*(1-Ease(.22f,.56f));
                float dip=Ease(.4f,.55f)*(1-Ease(.55f,.93f));
                var shoulder=root.InverseTransformPoint(hero.leftShoulder.position);
                left=shoulder+new Vector3(-.15f-.089f*tuck,.055f+.145f*flinch-.055f*dip+.07f*tuck,.26f+.022f*tuck);
                if(hero.InTrackSuit)left+=new Vector3(-.082f,.045f,0)*tuck;
                leftArm.Reach(root,left,new Vector3(-.5f-1.05f*tuck,-1,.21f),weight);
                var palm=hero.leftPalm;
                var grip=(hero.leftIndex.position+hero.leftLittle.position)*.5f-palm.position;
                var barrel=hero.torchAim.position-hero.torchLens.position;
                var aim=root.TransformDirection(.17f,.04f-.22f*flinch-.16f*dip,1);
                var target=Quaternion.LookRotation(aim,root.up)*Quaternion.Inverse(Quaternion.LookRotation(barrel,grip));
                palm.rotation=Quaternion.Slerp(Quaternion.identity,target,weight)*palm.rotation;
            }else{
                // Keep the unoccupied sleeve beside the knee while pushing up.
                if(hero.InLayeredSleeves)
                    left+=(hero.InTrackSuit?new Vector3(-.205f,.04f,-.135f):Vector3.left*.14f)*(tuck*(1-rise));
                leftArm.Reach(root,Vector3.Lerp(left,new Vector3(-.51f,.13f,-.25f),recline),new Vector3(-.6f,-1,-.1f),weight);
                if(hero.InLayeredSleeves)leftArm.LimitBend(123);
            }
        }
    }
}

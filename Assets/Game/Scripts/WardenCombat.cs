using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        enum Pattern { None, Circle, Lane, Swipe, Grab, Feint, Exhausted }
        Pattern pattern,lastPattern,lastHeavy;
        bool SweepingArm=>pattern is Pattern.Swipe or Pattern.Grab;
        const float Windup=3f,Exhaustion=3f,Radius=4f,HalfWidth=1.6f,LaneLength=5f;
        const float SlamRelease=2.68f,ChargeLaunch=2.49f;
        const float FirstSwipe=.5f,SecondSwipe=1.06f,SwipeEnd=1.36f,SwipeReach=2.35f;
        const float FeintLoad=.42f,FeintTurn=.87f,FeintEnd=1.44f,Retreat=1.9f;
        static readonly float SwipeCos=Mathf.Cos(75*Mathf.Deg2Rad);
        bool lastChargeWasFeint;
        bool wardenConnected;
        Vector3 strikeOrigin,strikeForward;
        Material warning;
        Texture2D clearance;
        float[] ranges;
        const int SamplesAround=512;
        public bool WindingSweep=>pattern==Pattern.Circle;
        public bool WindingCharge=>pattern==Pattern.Lane;
        public float WardenHealth=>1-receivedHits/(float)WardenEscapeHits;

        bool TryPattern(bool seen,Vector3 delta,float distance,float dt){
            if(!Pursuing||!seen||!Clear(tour.player.transform.position,.73f))return false;
            var previous=lastPattern is Pattern.Swipe or Pattern.Grab?lastHeavy:lastPattern;
            bool circle=previous is Pattern.Lane or Pattern.Feint||lastPattern==Pattern.None&&distance<=Radius;
            bool feint=!circle&&WardenHealth<=.5f&&!lastChargeWasFeint;
            if(distance>(circle?Radius:feint?LaneLength-Retreat:LaneLength))return false;
            Turn(delta,dt);
            if(cooldown>0||Vector3.Dot(transform.forward,delta.normalized)<.94f){
                Play("Idle");return true;
            }
            strikeOrigin=transform.position;
            strikeForward=delta.normalized;
            transform.rotation=Quaternion.LookRotation(strikeForward);
            attackTime=0;
            // Don't play a backwards run in place when backed right up against a wall.
            if(feint&&Physics.SphereCast(strikeOrigin+Vector3.up*.8f,body.radius,-strikeForward,out _, .6f,1,QueryTriggerInteraction.Ignore))
                feint=false;
            pattern=circle?Pattern.Circle:feint?Pattern.Feint:Pattern.Lane;
            wardenConnected=false;
            path.Reset();
            BindUpperBody();
            Play("Idle",.08f);
            if(!feint)SampleFloor();
            return true;
        }

        // Only a heavy attack can start a follow-up. Lock the arc before the swing.
        bool TryCloseAttack(){
            var target=tour.player.transform.position;
            var delta=Flat(target-transform.position);
            if(!Pursuing||tour.BlockMonsters||tour.Hidden||delta.sqrMagnitude>SwipeReach*SwipeReach||!Clear(target,.73f))return false;
            lastHeavy=lastPattern;
            pattern=Random.value<.5f?Pattern.Swipe:Pattern.Grab;
            wardenConnected=false;
            attackTime=0;
            strikeOrigin=transform.position;
            strikeForward=delta.sqrMagnitude>.001f?delta.normalized:transform.forward;
            SampleFloor();
            Vocalize(true);
            return true;
        }

        // Clearance limits damage and impact effects.
        // The warning itself draws the full shape underneath furniture.
        void SampleFloor(float radiusOverride=0){
            // Unity can restore a non-null, empty array after a script reload.
            if(ranges?.Length!=SamplesAround)ranges=new float[SamplesAround];
            bool arc=SweepingArm;
            float radius=radiusOverride>0?radiusOverride:arc?SwipeReach:Radius;
            bool lane=pattern is Pattern.Lane or Pattern.Feint;
            float reach=(lane?Mathf.Sqrt(HalfWidth*HalfWidth+LaneLength*LaneLength):radius)+.01f;
            for(int i=0;i<SamplesAround;i++){
                float a=(i+.5f)*Mathf.PI*2/SamplesAround;
                var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                ranges[i]=Physics.Raycast(strikeOrigin+Vector3.up*.73f,direction,out var h,reach,1,QueryTriggerInteraction.Ignore)
                    ?h.distance:reach;
            }
            if(!warning){
                warning=new Material(Resources.Load<Shader>("WardenWarning"));
                clearance=new Texture2D(SamplesAround,1,TextureFormat.RFloat,false,true){filterMode=FilterMode.Point};
                warning.SetTexture("_Clearance",clearance);
            }
            clearance.SetPixelData(ranges,0);
            clearance.Apply(false);
            var floor=strikeOrigin;
            floor.y=tour.floors[tour.level].transform.position.y+.048f;
            warning.SetVector("_Origin",floor);
            warning.SetVector("_Forward",strikeForward);
            warning.SetVector("_Zone",new Vector4(radius,HalfWidth,LaneLength,lane?1:0));
            warning.SetFloat("_SwipeCos",arc?SwipeCos:-1);
            warning.SetFloat("_ImpactTime",-1);
            warning.SetFloat("_Travel",0);
            PrepareStrikeFX(floor,lane);
        }

        bool InsideWarning(Vector3 position,float radiusOverride=0){
            var offset=Flat(position-strikeOrigin);
            float along=Vector3.Dot(offset,strikeForward);
            float across=Vector3.Dot(offset,Vector3.Cross(Vector3.up,strikeForward));
            if(SweepingArm?offset.sqrMagnitude>SwipeReach*SwipeReach||along<SwipeCos*offset.magnitude:
                radiusOverride>0?offset.sqrMagnitude>radiusOverride*radiusOverride:
                WindingSweep?offset.sqrMagnitude>Radius*Radius:
                along<0||along>LaneLength||Mathf.Abs(across)>HalfWidth)return false;
            float angle=Mathf.Repeat(Mathf.Atan2(offset.z,offset.x)/(2*Mathf.PI),1);
            return offset.magnitude<=ranges[(int)(angle*SamplesAround)%SamplesAround];
        }

        void AdvancePattern(float dt){
            float before=attackTime;
            attackTime+=dt;
            if(SweepingArm){
                Turn(strikeForward,dt*1.7f);
                if(pattern==Pattern.Grab){
                    if(before<FirstSwipe-.14f&&attackTime>=FirstSwipe-.14f)
                        tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HeavyAirB"),.8f);
                    if(before<FirstSwipe&&attackTime>=FirstSwipe&&!tour.player.Dodging&&InsideWarning(tour.player.transform.position)){
                        wardenConnected=true;
                        if(tour.InSequence)tour.player.WardDamage(contactSound,25f);
                        else tour.StartCoroutine(tour.WardenThrow(this,WardenThrowKind.Grab));
                    }else if(attackTime>=.9f)CatchBreath();
                    return;
                }
                SwipeAt(FirstSwipe,before,"Foley/HeavyAirA");
                SwipeAt(SecondSwipe,before,"Foley/HeavyAirB");
                if(attackTime>=SwipeEnd)CatchBreath();
                return;
            }
            bool feint=pattern==Pattern.Feint;
            if(feint){
                if(attackTime<FeintLoad)return;
                if(before<FeintLoad)Vocalize(true);
                if(before<FeintTurn){
                    Play(ducking?"DuckWalk":"Run",.055f);
                    clips[Motion].speed=-1.8f;
                    float back=Mathf.InverseLerp(FeintLoad,FeintTurn,attackTime);
                    float step=Retreat*back+Vector3.Dot(transform.position-strikeOrigin,strikeForward);
                    if(step>0)body.Move(-strikeForward*step-Vector3.up*(dt*2));
                    if(attackTime<FeintTurn)return;
                    // Re-aim only at the reversal, from the actual wall-limited endpoint.
                    strikeOrigin=transform.position;
                    var target=Flat(tour.player.transform.position-strikeOrigin);
                    if(target.sqrMagnitude>.001f)strikeForward=target.normalized;
                    transform.rotation=Quaternion.LookRotation(strikeForward);
                    SampleFloor();
                }
            }
            float end=feint?FeintEnd:Windup;
            float launch=feint?FeintTurn:ChargeLaunch;
            if(before<2.12f&&attackTime>=2.12f)Vocalize(true);
            if((feint||WindingCharge)&&attackTime>=launch){
                Play(ducking?"DuckWalk":"Run",.06f);
                float u=Mathf.InverseLerp(launch,end,attackTime);
                clips[Motion].speed=1.55f+1.8f*u;
                float advance=u*(.45f+.55f*u)*LaneLength;
                float left=advance-Vector3.Dot(transform.position-strikeOrigin,strikeForward);
                // Stop against the first obstacle. The attack lane itself never tracks a dodge.
                if(left>0)body.Move(strikeForward*left-Vector3.up*(dt*2));
            }
            if(attackTime+.00001f<end)return;
            bool hit=!tour.player.Dodging&&InsideWarning(tour.player.transform.position);
            wardenConnected=hit;
            var direction=WindingSweep?Flat(tour.player.transform.position-strikeOrigin).normalized:strikeForward;
            if(WindingSweep)StartFracture();
            else lastChargeWasFeint=feint;
            CatchBreath();
            tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/WallHitA"),.83f);
            if(hit){
                if(tour.InSequence)tour.player.WardDamage(contactSound,100f/3,.82f);
                else tour.StartCoroutine(tour.WardenKnockback(direction,contactSound));
            }
        }

        void SwipeAt(float at,float before,string sound){
            if(before<at-.14f&&attackTime>=at-.14f)tour.cues.PlayOneShot(Resources.Load<AudioClip>(sound),.76f);
            if(before>=at||attackTime<at||!InsideWarning(tour.player.transform.position))return;
            if(!tour.player.Dodging)wardenConnected=true;
            tour.player.WardDamage(contactSound,100f/6);
            if(at==SecondSwipe)tour.player.BossPush(this,1.85f,.46f);
            else tour.player.WardRecoil(strikeOrigin,.17f);
        }

        void CatchBreath(){
            recoveryTake=(recoveryTake+1)%3;
            lastPattern=pattern;
            pattern=Pattern.Exhausted;
            attackTime=0;
            Play("Idle",.14f);
        }

        void PosePattern(){
            bool tired=pattern==Pattern.Exhausted;
            if(pattern==Pattern.Feint){
                if(Time.deltaTime>0)PoseFeint(attackTime);
                if(attackTime<FeintTurn)return;
            }else if(SweepingArm){
                if(Time.deltaTime>0)PoseArmSweep(attackTime,pattern==Pattern.Grab);
                DrawClaws();
                if(attackTime>=(pattern==Pattern.Grab?FirstSwipe:SecondSwipe))return;
            }else if(tired){
                if(Time.deltaTime>0)PoseExhausted(attackTime);
                if(lastPattern is Pattern.Swipe or Pattern.Grab)return;
                if(lastPattern==Pattern.Circle)DrawFragments(attackTime);
                warning.SetFloat("_ImpactTime",attackTime);
            }else if(Time.deltaTime>0)PoseWardenStrike(WindingSweep,attackTime,gather:true);
            if(!SweepingArm)DrawHeavyFX(tired);
            if(tired&&lastPattern!=Pattern.Circle&&attackTime>=BurstDuration)return;
            var draw=new RenderParams(warning){
                worldBounds=new Bounds(strikeOrigin,Vector3.one*13),
                camera=tour.player.view,
                receiveShadows=false
            };
            float progress=pattern switch{
                Pattern.Feint=>Mathf.InverseLerp(FeintTurn,FeintEnd,attackTime),
                Pattern.Swipe=>attackTime<FirstSwipe?attackTime/FirstSwipe:Mathf.InverseLerp(FirstSwipe,SecondSwipe,attackTime),
                Pattern.Grab=>Mathf.Clamp01(attackTime/FirstSwipe),
                _=>Mathf.Clamp01(attackTime/Windup)
            };
            warning.SetFloat("_Progress",progress);
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6);
        }

        // Continue from contact on the first frame after the warning disappears.
        void PoseExhausted(float elapsed){
            bool close=lastPattern is Pattern.Swipe or Pattern.Grab;
            PoseWardenStrike(lastPattern==Pattern.Circle,Windup+(close?Mathf.Lerp(.61f,Exhaustion,elapsed/Exhaustion):elapsed));
        }
        void WardenBalance(float elapsed,bool slam){
            bool close=lastPattern is Pattern.Swipe or Pattern.Grab;
            float E(float a,float b)=>BiteRamp(elapsed,a,b);
            float lead=recoveryTake==1?-1:1;
            float release=1-E(2.31f,Exhaustion);
            // Catch the unspent momentum on one foot. Never move the controller
            // or the attack origin after a miss.
            if(!slam&&wardenThighs!=null){
                var thigh=wardenThighs[lead>0?0:1];
                var knee=thigh.GetChild(0);
                var foot=knee.GetChild(0);
                float step=E(.08f,.48f),reset=E(1.76f,2.33f);
                float force=wardenConnected?.42f:close?.79f:1;
                var goal=transform.InverseTransformPoint(foot.position)+force*new Vector3(
                    lead*.18f*(step-reset),.17f*Mathf.Sin(Mathf.PI*(step-reset)),.36f*(step-reset));
                new HororaTumble.Limb(thigh,knee,foot).Reach(transform,goal,
                    new Vector3(lead*.18f,0,1),E(.02f,.18f)*(1-E(2.23f,2.45f)),true);
            }
            float delay=recoveryTake==2?.16f:0;
            float lift=E((slam?.71f:.39f)+delay,1.31f+delay)*release;
            float brace=E(.06f,.42f)*(1-E(.43f,1.33f))*(wardenConnected?.58f:1);
            float stare=LookBackYaw();
            float tilt=lead*(slam?5:11)*brace;
            float stand=E(1.29f+delay,2.45f)*release;
            chestJoint.localRotation*=Quaternion.Euler(8*brace-18*stand,
                stare*.29f*stand+(close?tilt:0),tilt);
            headJoint.localRotation*=Quaternion.Euler(-29*lift+14*stand,stare*(lift-.29f*stand),-tilt*.66f);
        }

        void PoseWardenStrike(bool circle,float t,bool gather=false){
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float weight=Ease(0,gather?.54f:.67f)*(1-Ease(Windup+Exhaustion-.58f,Windup+Exhaustion));
            float rest=Ease(Windup+(circle?.17f:0),Windup+.61f);
            float breath=Mathf.Sin((t-Windup-.34f)*7.6f);
            float drop,back,pitch,nod,roll,handPitch,plant=1;
            float handYaw=0;
            Vector3 hand;
            if(circle){
                // Sink, lift both arms, then drive the shoulders down just ahead of the hands.
                float lift=Ease(.8f,2.24f),swing=Ease(2.59f,2.97f),strike=Ease(SlamRelease,Windup);
                float rebound=Ease(Windup,Windup+.09f)*(1-Ease(Windup+.09f,Windup+.24f));
                float arch=lift*(1-swing);
                drop=.53f-(ducking?.03f:.27f)*arch+.1f*swing-.045f*rebound;
                back=.21f-.1f*arch;
                pitch=54-(ducking?1:39)*arch+21*swing-5*rebound;
                nod=-38+27*arch+5*swing;
                roll=0;
                var raised=new Vector3(.68f,ducking?1.88f:2.66f,1.04f);
                hand=Vector3.Lerp(new Vector3(.89f,.94f,.84f),raised,lift);
                // At -70 degrees the Warden's fingertips are 34 cm below the wrist.
                hand=Vector3.Lerp(hand,new Vector3(.61f,.34f,1.01f),strike);
                hand.z+=.46f*Mathf.Sin(strike*Mathf.PI);
                handPitch=Mathf.Lerp(-24-(ducking?71:88)*lift,-70,strike);
            }else{
                // Coil back against planted feet, then release the legs to the running clip.
                float brace=Ease(.81f,2.38f),launch=Ease(2.4f,2.65f);
                plant=1-launch;
                drop=.53f+.18f*brace;
                back=.21f+.19f*brace;
                pitch=53+15*brace-14*launch;
                nod=-42-13*brace+12*launch;
                roll=-6*brace+10*launch;
                hand=Vector3.Lerp(new Vector3(.75f,.82f,.76f),new Vector3(.75f,.75f,-.16f),brace);
                hand=Vector3.Lerp(hand,new Vector3(.54f,1.19f,1.35f),launch);
                handPitch=-21+32*brace-88*launch;
            }
            // Open the ribs, scoop both claws in, then drive out of the crouch.
            // The short feint shares the release pose but skips this full intake.
            float release=circle?SlamRelease:ChargeLaunch;
            if(gather&&t<release){
                float fold=Ease(.48f,1.24f);
                float bow=Ease(.42f,1.13f);
                float drive=Ease(1.26f,circle?2.27f:2.19f);
                float unfold=Ease(1.18f,2.12f);
                drop=Mathf.Lerp(Mathf.Lerp(ducking?.49f:.33f,.64f,bow),drop,unfold);
                back=Mathf.Lerp(.13f+.16f*bow,back,unfold);
                pitch=Mathf.Lerp(Mathf.Lerp(ducking?53:31,66,bow),pitch,unfold);
                nod=Mathf.Lerp(Mathf.Lerp(ducking?-43:-28,-29,bow),nod,Ease(1.06f,1.94f));
                roll*=unfold;
                var scoop=Vector3.Lerp(new Vector3(1.36f,1.23f,.96f),new Vector3(.39f,.95f,1.10f),fold);
                scoop.y-=.23f*Mathf.Sin(fold*Mathf.PI);
                hand=Vector3.Lerp(scoop,hand,drive);
                float arc=Mathf.Sin(drive*Mathf.PI);
                if(circle)hand.z+=.36f*arc;
                else hand.x+=.45f*arc;
                handPitch=Mathf.Lerp(-23-46*fold,handPitch,drive);
                handYaw=-29*fold*(1-drive);
                // A final tightening under the roar just before the swing or first step.
                float tense=Ease(2.12f,release-.14f)*(1-Ease(release-.14f,release));
                float strain=tense*Mathf.Sin(t*33);
                hand.x-=.09f*tense;
                hand.y+=(circle?.11f:-.07f)*tense+.014f*strain;
                pitch-=4*tense+strain;
                nod+=2*tense;
            }
            // Two heavy breaths. The heads hang a beat behind the rising shoulders.
            float lag=Mathf.Sin((t-Windup-.45f)*7.6f);
            WardenStance(Mathf.Lerp(drop,.51f-.037f*breath,rest),
                Mathf.Lerp(back,.2f,rest),Mathf.Lerp(plant,1,rest)*weight);
            chestJoint.localRotation=Quaternion.Slerp(chestJoint.localRotation,
                Quaternion.Euler(Mathf.Lerp(pitch,56-5*breath,rest),0,Mathf.Lerp(roll,3+2*lag,rest)),weight);
            headJoint.localRotation=Quaternion.Slerp(headJoint.localRotation,
                Quaternion.Euler(Mathf.Lerp(nod,-13-8*lag,rest),0,-6*rest),weight);
            if(pattern==Pattern.Exhausted)WardenBalance(attackTime,circle);
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                float peel=rest;
                if(circle&&pattern==Pattern.Exhausted){
                    float delay=(i==(recoveryTake==1?0:1)?.14f:.43f)+(wardenConnected?0:.09f)+(recoveryTake==2?.12f:0);
                    peel=Ease(Windup+delay,Windup+delay+.63f);
                }
                var wrist=Vector3.Lerp(hand,new Vector3(.72f,.75f+.045f*(lag+sign),.65f+.08f*sign),peel);
                if(circle)wrist.y+=.145f*Mathf.Sin(peel*Mathf.PI);
                var target=transform.TransformPoint(sign*wrist.x,wrist.y,wrist.z);
                // Grip targets the palm 11 cm beyond the wrist.
                Grip(i,target+(target-shoulders[i].position).normalized*.11f,weight);
                wrists[i].rotation=Quaternion.Slerp(wrists[i].rotation,
                    transform.rotation*Quaternion.Euler(Mathf.Lerp(handPitch,-18+6*lag,peel),sign*handYaw,0),weight);
            }
        }

        void PoseArmSweep(float t,bool grab){
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float first=Ease(FirstSwipe-.14f,FirstSwipe+.14f);
            float second=grab?0:Ease(SecondSwipe-.14f,SecondSwipe+.14f);
            float reset=Ease(FirstSwipe+.14f,SecondSwipe-.14f);
            float settle=grab?Ease(FirstSwipe+.14f,.9f):Ease(SecondSwipe+.14f,SwipeEnd);
            if(settle>0)PoseWardenStrike(false,Windup+.61f);
            float weight=Ease(0,FirstSwipe-.18f)*(1-settle);
            float drive=Mathf.Sin(Mathf.PI*(first+second));
            float yaw=28-105*first+49*reset+105*second;
            // Drive off alternate knees. The shoulders lead the claws through centre.
            WardenStance(.47f+.09f*Mathf.Abs(drive),.21f-.14f*Mathf.Abs(drive),weight);
            var torso=Quaternion.Euler(49+10*Mathf.Abs(drive),yaw,-6*drive);
            chestJoint.localRotation=Quaternion.Slerp(chestJoint.localRotation,torso,weight);
            var stare=Quaternion.Euler(16+4*Mathf.Abs(drive),yaw*.38f,-5*drive);
            headJoint.localRotation=Quaternion.Slerp(headJoint.localRotation,Quaternion.Inverse(torso)*stare,weight);
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                float at=i==0?FirstSwipe:SecondSwipe;
                float arc=i==0?first:second;
                float gather=grab&&i==1?0:Ease(at-.38f,at-.14f);
                float fold=Ease(at+.14f,i==0?at+.37f:SwipeEnd);
                float reach=gather*(1-fold);
                float angle=sign*Mathf.Lerp(75,-75,arc);
                // 1.70 m to the wrist plus 65 cm of fingers. Tuck the other arm below the arc.
                var sweep=Quaternion.Euler(0,angle,0)*new Vector3(0,1.30f-.30f*arc,1.70f);
                var guard=transform.InverseTransformPoint(shoulders[i].position)+new Vector3(sign*.15f,-.64f,.21f);
                var wrist=Vector3.Lerp(guard,sweep,reach);
                wrist.z+=.5f*Mathf.Sin(fold*Mathf.PI);
                var target=transform.TransformPoint(wrist);
                Grip(i,target+(target-shoulders[i].position).normalized*.11f,weight);
                var fingers=Quaternion.Euler(Mathf.Lerp(-18,grab?-27:-75,reach),angle*reach,0);
                wrists[i].rotation=Quaternion.Slerp(wrists[i].rotation,transform.rotation*fingers,weight);
            }
        }

        void PoseFeint(float t){
            // Load as for a charge. Spring back with the arms out, then compress again
            // just before the planted foot sends him forward into the real rush.
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            if(t<FeintLoad){
                PoseWardenStrike(false,2.4f*t/FeintLoad);
                return;
            }
            if(t>=FeintTurn){
                PoseWardenStrike(false,Mathf.Lerp(2.4f,Windup,Mathf.InverseLerp(FeintTurn,FeintEnd,t)));
                return;
            }
            float recoil=Ease(FeintLoad,FeintLoad+.13f)*(1-Ease(FeintTurn-.16f,FeintTurn));
            WardenStance(.71f,.4f,1-recoil);
            chestJoint.localRotation=Quaternion.Euler(68-(ducking?16:42)*recoil,-11*recoil,-6+12*recoil);
            headJoint.localRotation=Quaternion.Euler(-55+(ducking?16:40)*recoil,10*recoil,-5*recoil);
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                var wrist=Vector3.Lerp(new Vector3(sign*.75f,.75f,-.16f),
                    new Vector3(sign*.83f,1.35f+sign*.09f,1.02f),recoil);
                var target=transform.TransformPoint(wrist);
                Grip(i,target+(target-shoulders[i].position).normalized*.11f,1);
                wrists[i].rotation=transform.rotation*Quaternion.Euler(11-74*recoil,sign*11*recoil,0);
            }
        }

        Transform[] wardenThighs;
        void WardenStance(float drop,float back,float weight){
            if(weight<=0)return;
            var hip=chestJoint.parent;
            wardenThighs??=new[]{hip.Find("ThighR"),hip.Find("ThighL")};
            hip.localPosition=Vector3.Lerp(hip.localPosition,new Vector3(0,1.47f-drop,.05f-back),weight);
            // Same sagittal knee solve as WardRig.Legs. Keep both soles flat as the hips sink.
            foreach(var thigh in wardenThighs){
                var knee=thigh.GetChild(0);
                var foot=knee.GetChild(0);
                var a=new Vector2(-knee.localPosition.y,knee.localPosition.z);
                var b=new Vector2(-foot.localPosition.y,foot.localPosition.z);
                var end=a+b+new Vector2(-drop,back);
                float angle=Mathf.Atan2(end.y,end.x);
                float Bend(Vector2 bone,Vector2 other,float sign){
                    float cosine=(bone.sqrMagnitude+end.sqrMagnitude-other.sqrMagnitude)/(2*bone.magnitude*end.magnitude);
                    return (Mathf.Atan2(bone.y,bone.x)-angle-sign*Mathf.Acos(Mathf.Clamp(cosine,-1,1)))*Mathf.Rad2Deg;
                }
                float upper=Bend(a,b,1),lower=Bend(b,a,-1);
                thigh.localRotation=Quaternion.Slerp(thigh.localRotation,Quaternion.Euler(upper,0,0),weight);
                knee.localRotation=Quaternion.Slerp(knee.localRotation,Quaternion.Euler(lower-upper,0,0),weight);
                foot.localRotation=Quaternion.Slerp(foot.localRotation,Quaternion.Euler(-lower,0,0),weight);
            }
        }

        struct TileChip {
            public Vector3 origin,travel,spin,scale;
            public float delay,flight,yaw,thickness;
        }
        TileChip[] chips;
        Matrix4x4[] chipMatrices;
        Mesh fragment;
        Material fragmentMaterial;
        void StartFracture(float reach=1.5f){
            // Centre the split between the two fists. Shorten the reach at a wall.
            var floor=(Vector3)warning.GetVector("_Origin");
            if(Physics.Raycast(floor+Vector3.up*.12f,strikeForward,out var wall,reach,1,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(0,wall.distance-.1f);
            warning.SetFloat("_Contact",reach);
            if(!fragment)fragment=Resources.Load<GameObject>("PatientEscape/Splinter").GetComponentInChildren<MeshFilter>().sharedMesh;
            fragmentMaterial=new Material(Resources.Load<Shader>("WardenTile")){enableInstancing=true};
            const int chipCount=108;
            if(chips?.Length!=chipCount)chips=new TileChip[chipCount];
            if(chipMatrices?.Length!=chips.Length)chipMatrices=new Matrix4x4[chips.Length];
            var rng=new System.Random(Time.frameCount);
            float Pick(float low,float high)=>Mathf.Lerp(low,high,(float)rng.NextDouble());
            var size=fragment.bounds.size;
            var right=Vector3.Cross(Vector3.up,strikeForward);
            var center=floor+strikeForward*reach;
            for(int i=0;i<chips.Length;i++){
                // Two fans from the palms, then a lower skirt ejected by the travelling fracture.
                bool slab=i<14,grit=i>=46;
                float side=i%2==0?1:-1;
                float angle=side*(slab?Pick(38,132):Pick(-24,172));
                var dir=Quaternion.AngleAxis(angle,Vector3.up)*strikeForward;
                float width=slab?Pick(.18f,.33f):grit?Pick(.024f,.075f):Pick(.075f,.17f);
                float thickness=width*(slab?Pick(.14f,.23f):Pick(.23f,.57f));
                var offset=right*(side*Pick(.36f,.68f))+dir*(grit?Pick(.08f,1.27f):Pick(.04f,.42f));
                if(Physics.Linecast(center,center+offset,1,QueryTriggerInteraction.Ignore))offset=Vector3.zero;
                var start=center+offset;
                float distance=slab?Pick(1.28f,2.46f):Pick(.72f,3.05f);
                if(Physics.Raycast(start,dir,out var obstacle,distance+width,1,QueryTriggerInteraction.Ignore))
                    distance=Mathf.Max(0,obstacle.distance-width);
                float spin=slab?Pick(265,570):Pick(540,1140);
                chips[i]=new TileChip{
                    origin=start,travel=dir*distance,delay=Mathf.Max(0,(offset.magnitude-.35f)/17)+Pick(0,.023f),
                    flight=slab?Pick(.77f,1.05f):grit?Pick(.28f,.67f):Pick(.51f,1.16f),
                    yaw=Pick(0,360),spin=new Vector3(side*spin,Pick(-230,230),Pick(-.65f,.65f)*spin),
                    thickness=thickness,scale=new Vector3(width/size.x,thickness/size.y,width*Pick(.5f,1.12f)/size.z)
                };
            }
        }
        void DrawFragments(float time){
            if(time>2.35f)return;
            // A brief warm reflection keeps the broken edges legible beyond the flashlight.
            var center=strikeOrigin+strikeForward*warning.GetFloat("_Contact");
            fragmentMaterial.SetVector("_BreakPoint",new Vector4(center.x,center.y,center.z,Mathf.Exp(-time*4)));
            int count=0;
            foreach(var chip in chips){
                float u=(time-chip.delay)/chip.flight;
                if(u<0||u>=1.9f)continue;
                // Ballistic arcs with diminishing rebounds. Lose horizontal speed at each landing.
                float lift=u<1?u*(1-u):u<1.34f?(u-1)*(1.34f-u):Mathf.Max(0,(u-1.34f)*(1.46f-u));
                float travel=.83f*Mathf.Min(u,1)+.14f*Mathf.Clamp01((u-1)/.34f)+.03f*Mathf.Clamp01((u-1.34f)/.12f);
                float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.46f,u));
                float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.55f,1.9f,u));
                var flat=Quaternion.Euler(0,chip.yaw,0);
                var turn=Quaternion.Slerp(flat*Quaternion.Euler(chip.spin*travel),flat,settle);
                var at=chip.origin+chip.travel*travel+Vector3.up*(4.905f*chip.flight*chip.flight*lift+chip.thickness*.5f*fade-.04f);
                chipMatrices[count++]=Matrix4x4.TRS(at,turn,chip.scale*fade);
            }
            if(count==0)return;
            var draw=new RenderParams(fragmentMaterial){camera=tour.player.view};
            if(SystemInfo.supportsInstancing)Graphics.RenderMeshInstanced(draw,fragment,0,chipMatrices,count);
            else for(int i=0;i<count;i++)Graphics.RenderMesh(draw,fragment,0,chipMatrices[i]);
        }

        void StopPattern(){
            pattern=Pattern.None;
            StopStrikeFX();
            if(fragmentMaterial){Destroy(fragmentMaterial);fragmentMaterial=null;}
            if(warning){Destroy(warning);warning=null;}
            if(clearance){Destroy(clearance);clearance=null;}
        }
    }

    public partial class HororaPlayer {
        internal void PrepareWardenHit(){
            gravity=-2;
            StopLocomotion();
            PrepareForBite();
        }
        internal void WardenBlow(AudioClip impact){
            PrepareWardenHit();
            WardDamage(impact,100f/3,.82f);
        }
    }

    public sealed partial class HospitalTour {
        bool wardenKnockback;
        [System.NonSerialized] GUIStyle bossName;
        float trailingHealth=1;
        WardMonster displayedBoss;
        void DrawBossHealth(){
            if(Event.current.type!=EventType.Repaint)return;
            WardMonster boss=thoracicHunter;
            if(boss){if(InSequence||boss.HP==0)return;}
            else if(level==1&&upperActors!=null){
                foreach(var m in upperActors){
                    if(!m.UpperBoss||!m.isActiveAndEnabled||!m.Pursuing)continue;
                    var pos=player.transform.position;
                    if(!boss||(m.transform.position-pos).sqrMagnitude<(boss.transform.position-pos).sqrMagnitude)boss=m;
                }
            }else if(WardenBattle&&electricalWarden&&electricalWarden.isActiveAndEnabled&&electricalWarden.Pursuing)
                boss=electricalWarden;
            if(!boss)return;
            string label=boss==thoracicHunter?"크롤러":boss.upperKind switch {
                UpperKind.Surgeon=>"수술전문의",UpperKind.Internist=>"내과의사",UpperKind.Spider=>ArrivalDialogue.SpiderWoman,_=>"워든"
            };
            bool segmented=boss.Upper||boss==thoracicHunter;
            float divisions=segmented?boss.BossDivisions:WardMonster.WardenEscapeHits;
            float health=segmented?(float)boss.HP/boss.maxHP:boss.WardenHealth;
            if(displayedBoss!=boss){displayedBoss=boss;trailingHealth=health;}
            trailingHealth=Mathf.MoveTowards(Mathf.Max(health,trailingHealth),health,Time.deltaTime*.075f);
            float y=uiBounds.yMin+43;
            bossName??=new GUIStyle(style){fontSize=22,fontStyle=FontStyle.Bold};
            GUI.contentColor=Color.black;
            HospitalHud.Label(new Rect(321,y-31,640,33),label,bossName);
            GUI.contentColor=new Color32(249,227,194,255);
            HospitalHud.Label(new Rect(320,y-33,640,33),label,bossName);
            GUI.contentColor=Color.white;
            var brass=new Color32(173,138,99,255);
            SafeRect(new Rect(312,y-4,656,21),new Color(0,0,0,.82f));
            SafeRect(new Rect(317,y-1,646,15),brass);
            SafeRect(new Rect(318,y,644,13),new Color32(35,15,17,255));
            SafeRect(new Rect(320,y+2,640*trailingHealth,9),new Color32(247,171,96,255));
            SafeRect(new Rect(320,y+2,640*health,9),new Color32(161,22,32,255));
            SafeRect(new Rect(320,y+2,640*health,3),new Color32(219,56,52,255));
            for(int i=1;i<divisions;i++){
                bool major=i%5==0;
                float x=320+640f*i/divisions;
                SafeRect(new Rect(x,y+2,major?2:1,major?9:4),new Color(0,0,0,major?.78f:.58f));
            }
            for(int i=-1;i<=1;i+=2){
                SafeRect(new Rect(640+i*324-2,y-3,4,19),brass);
                SafeRect(new Rect(640+i*336-9,y+6,18,1),brass);
            }
        }

        internal IEnumerator WardenKnockback(Vector3 away,AudioClip impact){
            InSequence=wardenKnockback=true;
            player.WardenBlow(impact);
            if(away.sqrMagnitude<.01f)away=-player.transform.forward;
            var travel=player.ThrowPath(away);
            var face=Quaternion.LookRotation(-away);
            var original=player.transform.rotation;
            var view=player.view.transform;
            tumble=new HororaTumble(player,true);
            float moved=0;
            bool landed=false;
            try{
                for(float t=0;t<2.13f;t+=Time.deltaTime){
                    float u=Mathf.Clamp01(t/.55f);
                    float progress=u*(1.35f-.35f*u);
                    if(moved<1||t<.91f)player.SlideAfterThrow(travel*(progress-moved));
                    moved=progress;
                    player.transform.rotation=Quaternion.Slerp(original,face,Phase(t,0,.17f));
                    tumbleTime=t<.48f?t:.48f+(t-.48f)*1.61f;
                    if(!landed&&t>=.44f){
                        landed=true;
                        cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.88f);
                    }
                    var focus=player.transform.position+Vector3.up*(1.12f-.56f*Phase(t,0,.45f)*(1-Phase(t,1.08f,2.05f)));
                    var offset=face*new Vector3(.76f,.91f,-2.38f);
                    float dist=offset.magnitude;
                    if(Physics.SphereCast(focus,.15f,offset.normalized,out var hit,dist,1,QueryTriggerInteraction.Ignore))
                        dist=Mathf.Max(.14f,hit.distance-.04f);
                    view.position=focus+offset.normalized*dist;
                    view.LookAt(focus+Vector3.up*.23f-away*.67f);
                    view.Rotate(0,0,Mathf.Sin(63*t)*9*Mathf.Exp(-5*t));
                    player.flashlight.enabled=player.lightOn;
                    player.flashlight.transform.SetPositionAndRotation(view.position,view.rotation);
                    yield return null;
                }
            }finally{
                tumble=null;
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                player.yaw=face.eulerAngles.y;
                InSequence=wardenKnockback=false;
                player.PlaceCamera(1);
            }
        }
    }
}

using System.Collections;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // A local stage at each threshold. X points at the uninterrupted side wall,
    // Z points into the lounge. The desk leaves less depth at the west entrance.
    sealed class LoungeStage {
        public const float Tap=10.2f,Crash=13.45f,Squeak=22.14f,Yelp=22.67f,Alert=23.68f;
        public const float Lunge=24.82f,Block=25.42f,Dodge=25.97f,Counter=26.48f;
        public const float First=26.65f,Second=26.97f,Third=27.34f,Realize=28.12f,Escape=30.76f,End=33.1f;
        public float time=-1;
        public readonly Vector3 origin,forward,side,start,stop,wall;
        public readonly float mirror,depth;
        public readonly Quaternion facing;
        public Transform bottle,toy,foot,shin,thigh,kickingFoot;
        public AudioClip squeak;
        public Texture2D yelp;
        public static Vector3 Squash(float amount)=>new(1+.21f*amount,1-.68f*amount,1+.14f*amount);
        public Light key;
        public LoungeStage(Transform door,Vector3 inward,bool west,bool north){
            origin=door.position;
            origin.y=.014f;
            forward=inward;
            facing=Quaternion.LookRotation(inward);
            mirror=north?-1:1;
            side=Vector3.Cross(Vector3.up,inward)*mirror;
            depth=west?1.9f:2.11f;
            start=At(-.21f,0,west?2.52f:3.56f);
            stop=At(-.33f,0,depth);
            wall=At((west?2.51f:north?2.1f:1.78f)-.46f,0,depth);
        }
        public Vector3 At(float x,float y,float z)=>origin+Offset(x,y,z);
        public Vector3 Offset(float x,float y,float z)=>side*x+Vector3.up*y+forward*z;
        public float Ease(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,time));
        public float Pulse(float a,float b,float c,float d)=>Ease(a,b)*(1-Ease(c,d));
        public float Jolt(float at){
            float u=Max(0,time-at);
            return Sin(53*u)*Exp(-u*8);
        }
        public float Bite=>Pulse(25.14f,Block,Dodge,26.42f);
        public float Impact=>Jolt(First)-Jolt(Second)+1.35f*Jolt(Third);
        public Vector3 Hero=>At(-.31f+.3f*Ease(20.95f,22.2f),0,
            1.21f-.79f*Ease(6.86f,9.59f)+.27f*Ease(20.98f,22.36f)-.14f*Ease(22.7f,23.2f)
            -.53f*Ease(Dodge,Counter)-.44f*Ease(27.64f,28.46f)-1.12f*Ease(30.42f,End));
        public Vector3 ToySpot=>At(.1f*mirror,.002f,.92f);
        public void Props(){
            float t=Max(0,time-Tap);
            float u=Clamp01(t/1.61f);
            float roll=1-(1-u)*(1-u);
            var a=stop+Offset(.329f,0,-.17f);
            var b=wall+Offset(.245f,0,-.26f);
            // Successively shorter free flights, with each landing voiced in BottleRoll.
            float Hop(float from,float to)=>4.905f*Max(0,(t-from)*(to-t));
            float hop=Hop(0,.236f)+Hop(.236f,.402f)+Hop(.402f,.514f)+Hop(.514f,.586f);
            var centre=Vector3.Lerp(a,b,roll)+Vector3.up*(.047f+hop)
                +forward*(.034f*Sin(roll*PI));
            var axis=Quaternion.AngleAxis(7*Sin(roll*PI*3),Vector3.up)*forward;
            var spin=Quaternion.AngleAxis(mirror*Rad2Deg*Vector3.Distance(a,b)*roll/.049f,axis);
            var tilt=Quaternion.AngleAxis(6*Exp(-t*2)*Sin(t*26),side);
            var rotation=tilt*spin*facing*Quaternion.Euler(90,0,0);
            bottle.SetPositionAndRotation(centre-rotation*Vector3.up*.095f,rotation);
            float squash=Pulse(22.035f,22.17f,22.55f,22.86f);
            float rebound=Jolt(22.86f);
            toy.localScale=Squash(squash)+Vector3.up*(.14f*rebound);
            toy.position=ToySpot+side*(.092f*Ease(22.55f,22.85f));
        }
    }

    public sealed partial class WardMonster {
        LoungeStage stage;
        bool inLoungeScene=>stage!=null;
        internal void HearSqueak(Vector3 spot){
            if(Biting||Stunned)return;
            // Furniture in the lounge does not block sound. Outside, use normal hearing.
            var p=transform.position;
            if(Abs(p.x)<4.7f&&p.z>25.04f&&p.z<30)AlertMatron(spot);
            else HearImpact(spot+Vector3.up*.15f);
        }
        internal void TakeMark(LoungeStage scene){
            stage=scene;
            ResetHunt();
            Pursuing=false;
            recover=idle=0;
            body.enabled=false;
            BindUpperBody();
            string leg=scene.mirror>0?"L":"R";
            scene.kickingFoot=transform.Find($"Hip/Thigh{leg}/Knee{leg}/Foot{leg}");
            throat.Stop();
            QuietRoar();
            transform.SetPositionAndRotation(scene.start,scene.facing);
            Play("Idle",0,true);
        }
        internal void PerformLounge(){
            var s=stage;
            float t=s.time;
            var walk=Vector3.Lerp(s.start,s.stop,s.Ease(6.19f,10.17f));
            float drive=s.Ease(12.95f,LoungeStage.Crash);
            float slam=s.Pulse(13.4f,13.46f,13.52f,14.18f);
            var at=Vector3.Lerp(walk,s.wall,drive)+s.side*(.035f*slam-.17f*s.Ease(13.51f,14.2f));
            // Stay planted through all three impacts. The retreat creates the gap for the chase.
            at=Vector3.Lerp(at,s.At(0,0,1.44f-.24f*s.Ease(LoungeStage.Dodge,LoungeStage.Counter)),
                s.Ease(LoungeStage.Lunge,25.34f));
            float yaw=180*s.Ease(4.97f,6.39f)-90*s.Ease(11.74f,12.68f);
            var turn=Quaternion.AngleAxis(yaw*s.mirror,Vector3.up)*s.facing;
            var target=tour.player.transform.position-at;
            target.y=0;
            transform.SetPositionAndRotation(at,Quaternion.Slerp(turn,Quaternion.LookRotation(target),s.Ease(23.74f,24.45f)));
            if(t>=LoungeStage.Lunge&&t<25.28f){
                Play("Run",.06f);
                clips["Run"].speed=1.35f;
            }else if(t>=LoungeStage.Dodge&&t<LoungeStage.Counter){
                Play("Walk",.09f);
                clips["Walk"].speed=.52f;
            }else if(t>=12.95f&&t<LoungeStage.Crash){
                Play("Run",.046f);
                clips["Run"].speed=1.73f;
            }else if(t>=6.19f&&t<10.18f){
                Play("Walk",.18f);
                clips["Walk"].speed=Clamp(Vector3.Distance(s.start,s.stop)/3.53f,.31f,.65f);
            }else Play("Idle",.09f);
        }
        void PoseLounge(){
            var s=stage;
            float t=s.time;
            float turn=s.Pulse(4.27f,5.04f,5.11f,6.26f);
            float hear=s.Pulse(11.48f,11.76f,11.91f,12.57f);
            float wind=s.Pulse(12.09f,12.91f,12.95f,13.22f);
            float dash=s.Pulse(12.91f,13.16f,13.46f,13.62f);
            float stun=s.Pulse(13.43f,13.55f,21.97f,23.57f);
            float brace=s.Pulse(13.19f,13.34f,22.04f,23.65f);
            float snap=s.Pulse(23.23f,23.66f,23.73f,24.41f);
            float cry=s.Pulse(5.5f,6.11f,6.23f,7.36f)+s.Pulse(23.66f,24.22f,24.61f,25.42f);
            float flinch=s.Jolt(LoungeStage.Crash);
            float bite=s.Bite;
            float stalk=s.Ease(26.17f,26.56f);
            // Catch the side of the bottle with the shoe, then plant the foot for the turn.
            float tap=s.Pulse(9.84f,10.23f,10.33f,10.82f);
            if(tap>0&&s.kickingFoot){
                var foot=s.kickingFoot;
                var knee=foot.parent;
                var hip=knee.parent;
                var aim=foot.position-hip.position;
                var target=aim+s.side*(tap*.085f)+Vector3.up*(.043f*Sin(PI*tap));
                hip.rotation=Quaternion.FromToRotation(aim,target)*hip.rotation;
            }
            float lean=Sin(t*2.85f);
            chestJoint.localRotation*=Quaternion.Euler(9+3*lean+29*wind+8*dash+11*stun-17*cry-12*flinch+31*bite+7*stalk,
                s.mirror*(26*turn-14*hear+19*snap),7-12*stun);
            headJoint.localRotation*=Quaternion.Euler(-4+20*wind+6*cry+21*stun-28*flinch-18*bite-13*stalk,
                s.mirror*(74*turn-60*hear+71*snap),13+19*turn-17*hear+6*lean-28*s.Ease(27.6f,28.24f));
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                var hand=transform.TransformPoint(sign*.26f,1.19f+sign*.23f+.09f*lean,.54f+.14f*sign);
                hand=Vector3.Lerp(hand,transform.TransformPoint(sign*.41f,1.16f,-.21f),wind);
                hand=Vector3.Lerp(hand,transform.TransformPoint(sign*.21f,1.39f,.72f),dash);
                hand=Vector3.Lerp(hand,s.wall+s.Offset(.31f,i==0?1.59f:1.35f,-.37f*sign*s.mirror),brace);
                hand=Vector3.Lerp(hand,transform.TransformPoint(sign*.31f,1.14f+.13f*sign,.74f),bite);
                hand=Vector3.Lerp(hand,transform.TransformPoint(sign*.29f,.79f+.06f*lean,.34f),stalk);
                Grip(i,hand,.92f+.08f*brace);
                if(brace>0){
                    // Roll the elbow out of the wall while keeping the palm planted.
                    var shoulder=shoulders[i];
                    var wrist=wrists[i];
                    var axis=(wrist.position-shoulder.position).normalized;
                    var elbow=Vector3.ProjectOnPlane(elbows[i].position-shoulder.position,axis);
                    var pole=transform.right*(.48f*sign)-s.side-Vector3.up*.81f;
                    float roll=Vector3.SignedAngle(elbow,Vector3.ProjectOnPlane(pole,axis),axis);
                    shoulder.rotation=Quaternion.AngleAxis(roll*brace,axis)*shoulder.rotation;
                    var fingers=Quaternion.FromToRotation(-wrist.up,Vector3.up+s.side*.27f);
                    wrist.rotation=Quaternion.Slerp(Quaternion.identity,fingers,brace)*wrist.rotation;
                }
            }
            if(veil)veil.SetFloat("_Glow",.68f+2.24f*Max(Max(cry,dash),bite)+.6f*(hear+snap)+1.1f*stalk);
        }
        internal void ResumeLounge(bool completed){
            stage=null;
            if(!completed){transform.SetPositionAndRotation(home,homeFacing);EndHunt();}
            else AlertMatron(tour.player.transform.position);
            body.enabled=true;
            path.Reset();
            listen=0;
            rushTimer=RushInterval;
            Play("Idle",.1f);
        }
    }

    public sealed partial class HospitalTour {
        public bool LoungeSeen {get;private set;}
        HospitalDoor loungeSouth,loungeNorth,loungeWest;
        WardMonster matron;
        LoungeStage lounge;
        // Each entrance uses its own floor toy for the cutscene and ordinary play.
        sealed class Squeaker {
            public readonly Transform model;
            public readonly AudioSource sound;
            bool pressed;
            float squeeze;

            public Squeaker(Transform parent,string name,Vector3 spot,float yaw){
                model=WardProp.Place(parent,name,spot,yaw,1,false,Vector3.one);
                sound=model.gameObject.AddGameAudio();
                sound.playOnAwake=false;
                sound.clip=Resources.Load<AudioClip>("Foley/"+name);
                sound.spatialBlend=.64f;
                sound.minDistance=2.5f;
                sound.dopplerLevel=0;
                sound.volume=.57f;
            }

            public bool Step(Vector3 from,Vector3 to,bool grounded){
                // Sweep the sole between frames so a sprint cannot skip a toy.
                var offset=model.position-from;
                var travel=to-from;
                offset.y=travel.y=0;
                float t=Clamp01(Vector3.Dot(offset,travel)/Max(.000001f,travel.sqrMagnitude));
                bool contact=grounded&&(offset-travel*t).sqrMagnitude<=.21f*.21f;
                bool trigger=!pressed&&contact;
                pressed=contact||(pressed&&grounded&&(offset-travel).sqrMagnitude<.31f*.31f);
                if(trigger)sound.Play();
                if(pressed||squeeze>0){
                    squeeze=MoveTowards(squeeze,pressed?1:0,Time.deltaTime*(pressed?14:5));
                    model.localScale=LoungeStage.Squash(squeeze);
                }
                return trigger;
            }
        }

        Squeaker[] loungeToys;
        Vector3 lastLoungeStep;
        void PrepareLoungeToys(){
            var floor=floors[0].transform;
            Squeaker Entrance(string name,LoungeStage stage)=>new(floor,name,stage.ToySpot,stage.facing.eulerAngles.y+32*stage.mirror);
            loungeToys=new[]{
                Entrance("SqueakyDuck",new LoungeStage(loungeSouth.transform,Vector3.forward,false,false)),
                Entrance("SqueakyPig",new LoungeStage(loungeNorth.transform,Vector3.back,false,true)),
                Entrance("SqueakyFrog",new LoungeStage(loungeWest.transform,Vector3.right,true,false)),
                new Squeaker(floor,"SqueakyWhale",new Vector3(.66f,.016f,27.62f),128),
                new Squeaker(floor,"SqueakyPig",new Vector3(-2.38f,.016f,25.96f),147),
                new Squeaker(floor,"SqueakyDuck",new Vector3(-1.93f,.016f,28.78f),137),
                // Stagger the crossing and leave a walking lane in front of the lockers.
                new Squeaker(floor,"SqueakyBunny",new Vector3(2.74f,.016f,27.41f),153),
                new Squeaker(floor,"SqueakyTurtle",new Vector3(-.39f,.016f,25.85f),67),
                new Squeaker(floor,"SqueakyBunny",new Vector3(-2.67f,.016f,27.81f),-74),
                new Squeaker(floor,"SqueakyTurtle",new Vector3(1.41f,.016f,28.65f),171)
            };
        }

        void CheckLoungeToys(){
            var here=player.transform.position;
            if(!LoungeSeen||!Entered||level!=0||BlockInput||Hidden||Time.deltaTime<=0){
                lastLoungeStep=Vector3.zero;
                return;
            }
            var from=lastLoungeStep;
            lastLoungeStep=here;
            bool grounded=!player.Stepping&&Abs(here.y)<.12f;
            if(!grounded||(from-here).sqrMagnitude>1f)from=here;
            if(!grounded)lastLoungeStep=Vector3.zero;
            foreach(var toy in loungeToys)
                if(toy.Step(from,here,grounded)&&matron&&matron.isActiveAndEnabled)
                    matron.HearSqueak(toy.model.position);
        }
        bool BeginLounge(HospitalDoor door,float side){
            if(!Entered||LoungeSeen||level!=0||!matron||!matron.isActiveAndEnabled)return false;
            bool north=door==loungeNorth,west=door==loungeWest;
            if(!north&&!west&&door!=loungeSouth)return false;
            var inward=north?Vector3.back:west?Vector3.right:Vector3.forward;
            if(Vector3.Dot(inward,door.transform.forward)*side>=0)return false;
            lounge=new LoungeStage(door.transform,inward,west,north);
            var toy=loungeToys[north?1:west?2:0];
            lounge.toy=toy.model;
            lounge.squeak=toy.sound.clip;
            matron.TakeMark(lounge);
            return true;
        }
        void PoseLoungePlayer(){
            var s=lounge;
            if(s.time<0)return;
            float cover=s.Pulse(2.48f,2.93f,14.9f,16.27f);
            float startle=s.Pulse(22.51f,22.78f,23.02f,23.72f);
            var body=player.transform;
            float glance=s.Pulse(1.27f,1.63f,2.97f,4.1f);
            float watch=s.Pulse(10.5f,11.9f,19.84f,21.36f);
            chest.rotation=Quaternion.AngleAxis(-7*cover-19*startle,body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(s.mirror*(-17*glance+19*watch),Vector3.up)
                *Quaternion.AngleAxis(5*cover-19*startle+31*s.Pulse(22.12f,22.46f,22.52f,22.75f),body.right)*head.rotation;
            if(cover>0){
                var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
                var palm=Quaternion.LookRotation(body.TransformDirection(-1,.28f,0),body.up);
                var mouth=head.position+body.TransformDirection(.079f,-.006f,.153f);
                var goal=Vector3.Lerp(hand.position,mouth,cover)+body.forward*(.21f*Sin(PI*cover));
                PoseRightArm(goal,Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,cover),
                    body.TransformDirection(.56f,-1,-.2f));
            }
            if(startle>0){
                arm.rotation=Quaternion.AngleAxis(-67*startle,body.right)*arm.rotation;
                elbow.rotation=Quaternion.AngleAxis(-45*startle,body.right)*elbow.rotation;
            }
            float lift=s.Pulse(21.12f,21.74f,21.81f,22.16f);
            float step=s.Pulse(21.1f,22.03f,22.55f,23.12f);
            if(step>0){
                var ankle=s.ToySpot+body.TransformDirection(0,.128f+.196f*lift,-.085f);
                // The north approach crosses the planted shin. Arc outward until footfall.
                var goal=Vector3.Lerp(s.foot.position,ankle,step);
                float arc=player.InMidnightTrack&&s.mirror<0?4*step*(1-step):0;
                goal+=body.right*(.063f*arc);
                SolveArm(s.thigh,s.shin,s.foot,goal,s.foot.rotation,body.forward+body.right*(.17f*arc));
            }
            if(s.time>=LoungeStage.Lunge)PoseLoungeBar(s);
        }

        void PoseLoungeBar(LoungeStage s){
            var body=player.transform;
            var bar=player.crowbar;
            float brace=s.Pulse(24.91f,25.32f,LoungeStage.Dodge,26.37f);
            float recoil=s.Jolt(LoungeStage.Block);
            chest.rotation=Quaternion.AngleAxis(-11*brace-7*recoil-16*s.Pulse(25.98f,26.13f,26.2f,26.5f),body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(6*brace-12*s.Ease(27.62f,28.42f),body.right)*head.rotation;
            // Pose the existing prop independently of the player's selected inventory slot.
            var grip=player.FitToolToHand(1);
            if(brace>0){
                var axis=body.TransformDirection(-1,.34f,.17f);
                var turn=Quaternion.LookRotation(-body.forward,axis)*Quaternion.Inverse(bar.rotation);
                var target=body.TransformPoint(.21f,1.43f,.334f-.029f*recoil);
                PoseRightArm(Vector3.Lerp(hand.position,target+turn*(hand.position-grip),brace),
                    Quaternion.Slerp(hand.rotation,turn*hand.rotation,brace),body.TransformDirection(.6f,-1,-.2f));
                AlignRightWrist(0,brace);
                player.FitToolToHand(1);
            }
            // Keep the original windups, then steer the hook onto the same unmoving actor.
            var spark=player.flash;
            spark.enabled=false;
            void Contact(float hit,float height){
                float weight=s.Pulse(hit-.092f,hit-.014f,hit+.016f,hit+.096f);
                if(weight<=0)return;
                var target=matron.transform.TransformPoint(0,height,.18f);
                var delta=Quaternion.FromToRotation(bar.TransformPoint(.014f,.649f,0)-arm.position,target-arm.position);
                arm.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*arm.rotation;
                player.FitToolToHand(1);
                if(s.time<hit)return;
                float u=Clamp01((s.time-hit)/.096f);
                var cam=player.view.transform;
                spark.transform.SetPositionAndRotation(Vector3.MoveTowards(target,cam.position,.14f),cam.rotation);
                spark.transform.localScale=Vector3.one*(.28f+.36f*u);
                spark.color=new Color(1,.81f,.57f,(1-u)*(1-u));
                spark.enabled=true;
            }
            Contact(LoungeStage.First,1.14f);
            Contact(LoungeStage.Second,1.36f);
            Contact(LoungeStage.Third,1.51f);
            bool Swing(float hit)=>s.time>=hit-.115f&&s.time<hit+.092f;
            player.streak.transform.position=bar.TransformPoint(.014f,.649f,0);
            player.streak.emitting=Swing(LoungeStage.First)||Swing(LoungeStage.Second)||Swing(LoungeStage.Third);
        }

        void LoungeMotion(LoungeStage s,Vector3 entry){
            float t=s.time;
            if(t>=LoungeStage.Counter&&t<27.63f){
                // Sample the authored combo at its contact frames without invoking gameplay damage.
                bool first=t<26.8f,last=t>=27.12f;
                string arc=first?"ArcIn":last?"ArcDown":"ArcOut";
                float hit=first?LoungeStage.First:last?LoungeStage.Third:LoungeStage.Second;
                var state=player.animationPlayer[arc];
                float duration=last?.45f:.405f;
                if(!state.enabled)player.Timed(arc,duration,.045f);
                state.normalizedTime=Clamp01((last?.49f:.42f)+(t-hit)/duration);
                return;
            }
            bool retreat=t is >=6.86f and <9.59f or >=LoungeStage.Dodge and <LoungeStage.Counter
                or >=27.64f and <28.46f or >=30.42f;
            string motion=t<2.05f||retreat?"Walk":"Idle";
            if(player.animationPlayer.IsPlaying(motion))return;
            player.Animate(motion,.12f);
            if(motion!="Walk")return;
            var walk=player.animationPlayer["Walk"];
            walk.normalizedTime=retreat?1:0;
            walk.speed=!retreat?Clamp(Vector3.Distance(entry,s.Hero)/2.21f,.47f,1.06f)
                :t is >=LoungeStage.Dodge and <LoungeStage.Counter?-1.15f:-.39f;
        }

        static readonly (float at,string clip,float gain)[] loungeSounds={
            // Finish the breath on the matron before cutting to Horora at 2.35 s.
            (1.65f,"Foley/LoungeGasp",.88f),
            (5.65f,"WardAudio/MatronRoarB",.50f),
            (LoungeStage.Tap,"Foley/BottleRoll",.97f),
            (12.18f,"WardAudio/MatronRush",.56f),
            (LoungeStage.Crash,"Foley/WallHitB",1f),
            (13.51f,"PatientEscape/Landing",.62f),
            (LoungeStage.Squeak,null,.67f),
            (LoungeStage.Alert,"WardAudio/MatronRoarA",.60f),
            (LoungeStage.Block-.87f,"WardAudio/MatronAttackA",.54f),
            (25.11f,"Foley/BarAirB",.32f),
            (LoungeStage.Block,"Foley/ClangA",.84f),
            (LoungeStage.First-.148f,"Foley/BarAirA",.34f),
            (LoungeStage.First,"Foley/BarHitA",.72f),
            (LoungeStage.Second-.148f,"Foley/BarAirB",.34f),
            (LoungeStage.Second,"Foley/BarHitB",.72f),
            (LoungeStage.Third-.19f,"Foley/HeavyAirA",.42f),
            (LoungeStage.Third,"Foley/HeavyHitA",.86f),
            (27.77f,"WardAudio/MatronRattle",.42f)
        };

        IEnumerator LoungeEncounter(){
            var s=lounge;
            var view=player.view;
            float wide=view.fieldOfView;
            var body=player.transform;
            var entry=body.position;
            var motor=player.GetComponent<CharacterController>();
            bool controlled=motor.enabled;
            var walk=player.animationPlayer["Walk"];
            float trailTime=player.streak.time;
            player.streak.time=.072f;
            var clips=loungeSounds.Select(x=>x.clip==null?s.squeak:Resources.Load<AudioClip>(x.clip)).ToArray();
            var parent=floors[0].transform;
            s.foot=player.visual.GetComponentsInChildren<Transform>().First(b=>b.name=="Foot.R");
            s.shin=s.foot.parent;s.thigh=s.shin.parent;
            s.bottle=WardProp.Place(parent,"AmberJar",Vector3.zero,0,1,false,Vector3.one);
            s.key=new GameObject("Lounge light").AddComponent<Light>();
            s.key.color=new Color(1,.91f,.79f);
            s.key.type=LightType.Spot;
            // The unlit player materials use a separate tint from the room's physical lights.
            var skins=player.visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            var previous=skins.Select(r=>{var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);return block;}).ToArray();
            var lit=new MaterialPropertyBlock();
            const float heroBrightness=.78f;
            var heroTint=new Color(.55f*heroBrightness,.56f*heroBrightness,.63f*heroBrightness);
            foreach(var skin in skins){
                skin.GetPropertyBlock(lit);
                lit.SetColor("_BaseColor",heroTint);
                skin.SetPropertyBlock(lit);
            }
            var caption=opening.CreateExclamation();
            s.yelp=Resources.Load<Texture2D>("HororaKyararak");
            player.SetPlayerVisible(true);
            player.flashlight.enabled=false;
            motor.enabled=false;
            int cue=0;
            int lineCue=0;
            try{
                for(float t=0;t<LoungeStage.End;t+=Time.deltaTime){
                    s.time=t;
                    while(cue<clips.Length&&t>=loungeSounds[cue].at){
                        float gain=loungeSounds[cue].gain;
                        if(loungeSounds[cue].clip is "WardAudio/MatronRoarA" or "WardAudio/MatronRoarB" or "WardAudio/MatronRush")
                            gain*=matron.MatronRoarGain();
                        if(clips[cue])cues.PlayOneShot(clips[cue],gain);
                        cue++;
                    }
                    if(lineCue==0&&t>=14.65f){opening.Begin(player,ArrivalDialogue.Scene.Matron);lineCue++;}
                    if(lineCue==1&&t>=17.43f){opening.Next();lineCue++;}
                    if(lineCue==2&&t>=20.99f){opening.Next();lineCue++;}
                    if(t>=LoungeStage.Lunge&&!player.crowbar.gameObject.activeSelf)player.crowbar.gameObject.SetActive(true);
                    if(lineCue==3&&t>=LoungeStage.Realize){opening.Begin(player,ArrivalDialogue.Scene.MatronEscape);lineCue++;}
                    if(lineCue==4&&t>=LoungeStage.Escape){opening.Next();lineCue++;}
                    // Dialogue consumes its closing frame. Clear it before returning control.
                    if(lineCue==5&&t>=LoungeStage.End-.15f){opening.Next();lineCue++;}
                    caption.text=t is >=2.45f and <3.31f?GameText.Get("line.lounge.gasp"):t is >=22.15f and <LoungeStage.Yelp?GameText.Get("line.lounge.squeal"):"";
                    if(t>=LoungeStage.Yelp){
                        yelpScale=s.Pulse(LoungeStage.Yelp,LoungeStage.Yelp+.08f,23.44f,23.58f)
                            *(1+.15f*Sin(PI*s.Ease(LoungeStage.Yelp,LoungeStage.Yelp+.2f)));
                    }
                    float advance=s.Ease(0,2.13f);
                    body.position=Vector3.Lerp(entry,s.Hero,advance);
                    float look=-12*s.Pulse(1.29f,1.75f,10.47f,11.83f)+27*s.Pulse(10.91f,12.22f,20.27f,21.5f)
                        +33*s.Pulse(22.99f,23.95f,LoungeStage.Lunge,LoungeStage.Block);
                    body.rotation=Quaternion.AngleAxis(look*s.mirror,Vector3.up)*s.facing;
                    LoungeMotion(s,entry);
                    s.Props();
                    matron.PerformLounge();
                    LoungeCamera(s);
                    yield return null;
                }
                LoungeSeen=true;
                if(ReadControls){progress.lounge=1;MarkProgressChanged();}
            }finally{
                if(opening.Active&&opening.TimedByLounge)
                    while(opening.Active)opening.Next();
                player.streak.emitting=false;
                player.streak.Clear();
                player.streak.time=trailTime;
                player.flash.enabled=false;
                player.ShowEquipment(true);
                player.FitToolToHand();
                yelpScale=0;
                Destroy(caption.canvas.gameObject);
                Destroy(s.key.gameObject);
                for(int i=0;i<skins.Length;i++)if(skins[i])skins[i].SetPropertyBlock(previous[i]);
                s.toy.localScale=Vector3.one;
                if(!LoungeSeen){s.toy.position=s.ToySpot;Destroy(s.bottle.gameObject);}
                matron.ResumeLounge(LoungeSeen);
                lounge=null;
                walk.speed=1;
                motor.enabled=controlled;
                player.yaw=body.eulerAngles.y;player.pitch=6;
                player.SetPlayerVisible(true);
                view.fieldOfView=wide;
                player.flashlight.enabled=player.lightOn;
                Physics.SyncTransforms();
                player.PlaceCamera(1);
            }
            if(ReadControls)OpenSurvivalGuide();
        }

        void LoungeCamera(LoungeStage s){
            float t=s.time;
            var view=player.view;
            var cam=view.transform;
            var hero=player.transform.position;
            var monster=matron.transform.position;
            var face=hero+Vector3.up*1.473f;
            var eyes=monster+Vector3.up*1.74f;
            Vector3 at,aim;
            float lens;
            bool followMatron=true;
            if(t<2.35f){
                float enter=s.Ease(0,2.3f);
                at=hero+s.Offset(.52f+.29f*enter,1.64f,-1.28f+.51f*enter);
                aim=Vector3.Lerp(s.At(.12f,1.32f,2.2f),eyes-Vector3.up*.32f,s.Ease(.74f,1.67f));
                lens=56-14*enter;
            }else if(t<4.19f){
                float gasp=s.Ease(2.35f,2.93f);
                at=face+s.Offset(.1f,.086f,.99f-.23f*gasp);
                aim=face+Vector3.up*.021f;
                lens=39-6*gasp;
            }else if(t<6.56f){
                float turn=s.Ease(4.18f,6.14f);
                at=eyes+s.Offset(.74f-.34f*turn,.04f,-1.25f+.14f*turn);
                aim=eyes-Vector3.up*.08f;
                lens=45-9*turn;
            }else if(t<9.63f){
                float away=s.Ease(6.56f,9.63f);
                at=s.At(1.41f,1.4f-.27f*away,1.81f-.31f*away);
                aim=Vector3.Lerp(hero,monster,.48f)+Vector3.up*1.27f;
                lens=57;
            }else if(t<11.46f){
                followMatron=false;
                var jar=s.bottle.position+s.bottle.up*.095f;
                float pan=s.Ease(10.08f,11.98f);
                at=jar+s.Offset(.23f-.48f*pan,.19f+.12f*pan,-.65f-.26f*pan);
                aim=jar+s.Offset(-.07f,.044f,0);
                lens=35+8*pan;
            }else if(t<12.47f){
                at=eyes+s.Offset(.84f,-.08f,-.95f);
                aim=eyes+s.Offset(.095f,-.12f,0);
                lens=43-10*s.Ease(11.47f,11.87f);
            }else if(t<14.65f){
                float follow=s.Ease(13.04f,13.6f);
                float kick=s.Jolt(LoungeStage.Crash);
                at=s.At(.16f+.58f*follow,1.24f+.1f*kick,.53f+.51f*follow);
                aim=Vector3.Lerp(monster,s.wall,.29f*(1-follow))+Vector3.up*(1.32f+.04f*kick);
                lens=61+6*s.Pulse(12.58f,13.1f,13.62f,14.54f)-6*follow;
            }else if(t<21.21f){
                followMatron=false;
                float creep=s.Ease(14.65f,21.2f);
                at=face+s.Offset(.85f-.22f*creep,.068f,1.12f-.21f*creep);
                aim=face+s.Offset(.13f,-.079f,0);
                lens=37;
            }else if(t<LoungeStage.Yelp){
                followMatron=false;
                at=s.ToySpot+s.Offset(.45f,.245f,.51f);
                aim=s.ToySpot+Vector3.up*.094f;
                lens=41-6*s.Ease(21.31f,22.17f);
            }else if(t<23.64f){
                followMatron=false;
                float jolt=s.Jolt(22.68f);
                at=face+s.Offset(.3f,.096f+jolt*.05f,.91f+.16f*s.Ease(LoungeStage.Yelp,23.35f));
                aim=face;
                lens=39;
            }else if(t<LoungeStage.Lunge){
                float snap=s.Ease(23.64f,24.25f);
                at=eyes+s.Offset(-1.02f+.33f*snap,-.14f,-.84f);
                aim=eyes-Vector3.up*.09f;
                lens=48-14*snap+9*s.Ease(24.69f,25.36f);
            }else if(t<LoungeStage.Dodge){
                float rush=s.Ease(LoungeStage.Lunge,LoungeStage.Block);
                float shock=s.Jolt(LoungeStage.Block);
                at=s.At(-1.32f+.65f*rush,1.45f+.045f*shock,1.62f-.62f*rush);
                aim=Vector3.Lerp(face,eyes,.43f)-Vector3.up*.055f;
                lens=55+4*rush+4*shock;
            }else if(t<27.64f){
                float back=s.Ease(LoungeStage.Dodge,LoungeStage.Counter);
                at=s.At(-.67f,1.46f+.035f*s.Impact,1.02f-.41f*back);
                aim=Vector3.Lerp(hero,monster,.48f)+Vector3.up*1.41f;
                lens=83-3*s.Ease(LoungeStage.Counter,LoungeStage.Third);
            }else if(t<LoungeStage.Realize){
                at=eyes+s.Offset(-.46f,-.29f,-.97f);
                aim=eyes+Vector3.up*.06f;
                lens=42-7*s.Ease(27.64f,LoungeStage.Realize);
            }else if(t<LoungeStage.Escape){
                at=face+s.Offset(-.42f,.03f,.98f-.17f*s.Ease(LoungeStage.Realize,LoungeStage.Escape));
                aim=face-Vector3.up*.085f;
                lens=40;
            }else{
                float pull=s.Ease(LoungeStage.Escape,LoungeStage.End);
                at=hero+s.Offset(-.47f,1.55f+.19f*pull,-.95f-.55f*pull);
                aim=eyes-Vector3.up*.62f;
                lens=54+7*pull;
            }
            at.y+=.006f*Sin(2.7f*t);
            float roll=4*s.Jolt(LoungeStage.Crash)+5*s.Jolt(LoungeStage.Block)+2.8f*s.Impact;
            cam.SetPositionAndRotation(at,Quaternion.LookRotation(aim-at)*Quaternion.Euler(0,0,roll));
            view.fieldOfView=lens;
            var key=s.key;
            // Keep the light on Horora's side of the room through the turn and approach.
            if(followMatron&&t<LoungeStage.Lunge){
                if(key.type!=LightType.Spot)key.type=LightType.Spot;
                var source=hero+s.Offset(.04f,1.31f,.16f);
                var direction=monster+Vector3.up*1.29f-source;
                float distance=direction.magnitude;
                key.transform.SetPositionAndRotation(source,Quaternion.LookRotation(direction));
                key.spotAngle=2*Atan2(1.31f,distance)*Rad2Deg;
                key.innerSpotAngle=2*Atan2(.53f,distance)*Rad2Deg;
                key.range=distance+2.4f;
                key.intensity=1.42f*distance*distance;
                return;
            }
            if(key.type==LightType.Spot){
                key.type=LightType.Point;
                key.range=5.4f;
            }
            key.transform.position=at+s.Offset(-.12f,.24f,.02f);
            key.intensity=Clamp((aim-at).sqrMagnitude*.91f,.55f,7f);
        }
    }
}

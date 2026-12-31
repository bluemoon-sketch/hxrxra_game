using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class WardMonster {
        readonly Dictionary<string,AudioClip> crawlSounds=new();
        int scratchBeat=-1,stepSide;
        float previousSlash=-1;
        float gripBreak,armEffort;
        internal void CrawlCue(string key,float level){
            if(crawlSounds.TryGetValue(key,out var clip))tour.cues.PlayOneShot(clip,level);
        }

        // A scripted contact uses the combat particles without taking HP while input is locked.
        internal void AmbushContact(Vector3 point){
            splatterPoint=point;
            splatterAt=Time.time;
            if(contactSound)tour.cues.PlayOneShot(contactSound,.64f);
        }

        void PrepareClaws(){
            foreach(var sound in Resources.LoadAll<AudioClip>("WardAudio/Crawl2"))crawlSounds[sound.name]=sound;
            BindUpperBody();
            patientInk=new Material(Resources.Load<Shader>("HororaStrike"));
            patientProps=new MaterialPropertyBlock();
            strokes=new PatientParticles[4];
            swipes=new Swipe[3];
            for(int i=0;i<4;i++){
                strokes[i]=new PatientParticles(transform,patientInk,i==3?49:120);
                if(i<3)swipes[i]=new Swipe();
            }
        }

        // Follow the three longest talons through the sweep, including a missed attack.
        void TraceClaws(){
            if(strokes==null)return;
            foreach(var stroke in strokes)stroke.Hide();
            if(crawlAction=="Slash"){
                int beat=FloorToInt(crawlTime*2);
                float phase=crawlTime-.5f*beat;
                if(beat!=scratchBeat||crawlTime<previousSlash){
                    foreach(var path in swipes)path.count=0;
                    scratchBeat=beat;
                }
                if(phase>=.14f&&previousSlash<.5f*beat+.14f)
                    CrawlCue(beat%2==0?"ClawA":"ClawB",.54f);
                previousSlash=crawlTime;
                var wrist=wrists[beat%2];
                int sign=beat%2==0?1:-1;
                for(int i=0;i<3;i++){
                    var track=swipes[i];
                    var tip=wrist.TransformPoint(sign*(.05f+.061f*i),-.16f,.115f-i*i*.012f);
                    var across=(wrist.up*.28f+transform.up*.72f).normalized;
                    tip+=across*(1-i)*.082f;
                    if(phase>=.096f&&phase<=.338f&&Time.deltaTime>0)
                        track.Push(tip,-across*(.048f+.015f*(i==1?1:0)));
                    if(track.count<2||Time.time-track.path[0].w>.15f)continue;
                    patientProps.SetVectorArray("_Path",track.path);
                    patientProps.SetFloat("_Samples",track.count);
                    patientProps.SetVector("_Stroke",new Vector4(Time.time,track.path[0].w+.02f,.93f,0));
                    patientProps.SetFloat("_Hostile",3);
                    strokes[i].Draw(track.count*6,tip,patientProps);
                    patientProps.Clear();
                }
            }else{scratchBeat=-1;previousSlash=-1;}
            float age=Time.time-splatterAt;
            if(age>=.43f)return;
            patientProps.SetFloat("_Hostile",3);
            patientProps.SetVector("_Stroke",new Vector4(age,-1,.57f,0));
            patientProps.SetVector("_Hit",new Vector4(splatterPoint.x,splatterPoint.y,splatterPoint.z,splatterAt));
            patientProps.SetVector("_Normal",-transform.forward);
            strokes[3].Draw(49,splatterPoint,patientProps);
            patientProps.Clear();
        }

        CrawlClinch clinch;
        internal void StartClinch(){
            clinch=new CrawlClinch(tour.player);
            gripBreak=armEffort=0;
            var dir=Flat(tour.player.transform.position-transform.position);
            if(dir.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(dir);
        }
        internal void GripFrame(float effort,float escape){
            armEffort=effort;gripBreak=escape;
            var delta=Flat(tour.player.transform.position-transform.position);
            body.Move(Vector3.ClampMagnitude(delta-transform.forward*(.78f+.47f*escape),3.8f*Time.deltaTime));
        }
        void PoseClinch(){
            if(clinch==null)return;
            float weight=SmoothStep(0,1,crawlTime/.17f)*(1-gripBreak);
            clinch.Brace(crawlTime,weight,armEffort);
            for(int i=0;i<2;i++){
                int s=i==0?1:-1;
                var p=clinch.Waist+transform.right*(s*.18f)+Vector3.up*(.094f+.062f*s*Sin(2*PI*crawlTime));
                var hand=wrists[i];
                var claw=transform.rotation*Quaternion.Euler(-68,-s*36,11*s);
                var chain=new HororaTumble.Limb(shoulders[i],elbows[i],hand);
                var goal=p-claw*new Vector3(.06f*s,-.156f,.093f);
                chain.Reach(transform,transform.InverseTransformPoint(goal),new Vector3(s,-.24f,-.46f),weight);
                hand.rotation=Quaternion.Slerp(hand.rotation,claw,weight);
                clinch.Pry(i,hand.position,weight,armEffort);
            }
        }

        sealed class CrawlClinch {
            readonly Transform root,pelvis,spine,head;
            readonly HororaTumble.Limb[] hands=new HororaTumble.Limb[2],legs=new HororaTumble.Limb[2];
            internal Vector3 Waist=>pelvis.position;
            internal CrawlClinch(HororaPlayer p){
                root=p.transform;
                var bones=p.visual.GetComponentsInChildren<Transform>();
                Transform Bone(string n)=>System.Array.Find(bones,b=>b.name==n);
                pelvis=Bone("Hips");spine=Bone("Spine");head=Bone("Head");
                for(int i=0;i<2;i++){
                    string s=i==0?".L":".R";
                    hands[i]=new HororaTumble.Limb(Bone("UpperArm"+s),Bone("Forearm"+s),Bone("Hand"+s));
                    legs[i]=new HororaTumble.Limb(Bone("Thigh"+s),Bone("Shin"+s),Bone("Foot"+s));
                }
            }
            internal void Brace(float t,float weight,float effort){
                float yank=Pow(Max(0,Cos(4*PI*t)),4);
                float twist=Sin(2*PI*t+.42f)+effort*.85f;
                float shake=Sin(37*t)*yank;
                var a=legs[0].FootPosition(root);var b=legs[1].FootPosition(root);
                pelvis.position+=root.TransformDirection(.047f*twist,-.079f-.07f*yank,.044f*Sin(4*PI*t))*weight;
                spine.rotation=root.rotation*Quaternion.Euler((19-34*yank+3*shake)*weight,21*twist*weight,-9*weight*twist)
                    *Quaternion.Inverse(root.rotation)*spine.rotation;
                head.rotation=Quaternion.AngleAxis((22-30*yank)*weight,root.right)*
                    Quaternion.AngleAxis(-13*twist*weight,root.up)*head.rotation;
                legs[0].Reach(root,a+new Vector3(-.08f,0,.11f)*weight,new Vector3(-.3f,0,1),weight,true);
                legs[1].Reach(root,b+new Vector3(.08f,.11f*yank,-.14f)*weight,new Vector3(.3f,0,1),weight,true);
            }
            internal void Pry(int i,Vector3 wrist,float weight,float effort){
                int s=i==0?-1:1;
                var goal=root.InverseTransformPoint(wrist)+new Vector3(.02f*s,.07f+.082f*Max(0,effort*s),.015f);
                hands[i].Reach(root,goal,new Vector3(s,-.44f,-.4f),weight);
            }
        }
    }

    public sealed partial class HospitalTour {
        float tauntTime=-1,guardWeight,windowChaseTime=-1;
        WindowStance windowStance;

        // Preserve both shoe contacts when she winds up, ducks, or brakes at the window.
        sealed class WindowStance {
            readonly Transform root,hips,spine;
            readonly HororaTumble.Limb left,right;
            public WindowStance(HororaPlayer hero){
                root=hero.transform;
                var bones=hero.visual.GetComponentsInChildren<Transform>();
                Transform Bone(string key)=>System.Array.Find(bones,b=>b.name==key);
                hips=Bone("Hips");spine=Bone("Spine");
                HororaTumble.Limb Leg(string s)=>new(Bone("Thigh"+s),Bone("Shin"+s),Bone("Foot"+s));
                left=Leg(".L");right=Leg(".R");
            }
            public void Shift(float side,float dip,float forward,float squat=0){
                var a=left.FootPosition(root);
                var b=right.FootPosition(root);
                hips.position+=root.TransformDirection(side,-dip,forward);
                // Let the pelvis hinge under the chest when ducking. Keep both
                // soles planted and steer the knees over the corresponding toes.
                if(squat>0){
                    var upper=spine.rotation;
                    hips.rotation=Quaternion.AngleAxis(-12*squat,root.right)*hips.rotation;
                    spine.rotation=Quaternion.AngleAxis(16*squat,root.right)*upper;
                }
                float spread=.22f-.06f*squat;
                left.Reach(root,a,new Vector3(-spread,0,1),1,true);
                right.Reach(root,b,new Vector3(spread,0,1),1,true);
                if(squat>0){
                    left.Roll(root,12*squat);
                    right.Roll(root,12*squat);
                }
            }
        }

        void DirectBar(Vector3 direction,float weight){
            var grip=player.FitToolToHand(1);
            var shaft=player.crowbar.TransformPoint(.014f,.649f,0)-grip;
            var axis=player.transform.TransformDirection(direction).normalized;
            var turn=Quaternion.FromToRotation(shaft,axis);
            // Roll the grip about the shaft so the knuckles follow the forearm.
            var palm=Vector3.ProjectOnPlane(turn*(grip-hand.position),axis);
            var fore=Vector3.ProjectOnPlane(hand.position-elbow.position,axis);
            float roll=Clamp(Vector3.SignedAngle(palm,fore,axis),-55,55);
            hand.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.AngleAxis(roll,axis)*turn,weight)*hand.rotation;
            AlignRightWrist(.21f,weight);
            player.FitToolToHand(1);
        }

        void ShieldFromCrawler(float weight){
            var root=player.transform;
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,windowChaseTime));
            float peek=E(.11f,.41f),listen=E(.35f,.59f),notice=E(.76f,1.01f);
            float flinch=E(.91f,1.06f)*(1-E(1.06f,1.22f));
            float coil=E(1.11f,1.27f)*(1-E(1.27f,1.42f));
            windowStance.Shift(.046f*peek*weight,(.045f-.032f*peek+.01f*listen)*weight+.078f*coil,-.032f*weight-.04f*coil);
            chest.rotation=Quaternion.AngleAxis((-12+18*peek-13*flinch)*weight,root.right)*
                Quaternion.AngleAxis((-24+22*peek-16*notice)*weight,root.up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis((29-26*peek+8*listen-26*notice)*weight,root.right)*
                Quaternion.AngleAxis((-16+20*peek-18*notice)*weight,root.up)*
                Quaternion.AngleAxis((6-24*peek+20*notice)*weight,root.forward)*head.rotation;
            var wrist=root.TransformPoint(-.063f+.19f*peek,1.51f-.178f*peek-.13f*notice,.245f+.11f*peek);
            PoseRightArm(Vector3.Lerp(hand.position,wrist,weight),hand.rotation,root.TransformDirection(1,-.4f,.5f));
            var left=new HororaTumble.Limb(player.leftShoulder,player.leftElbow,player.leftPalm);
            left.Reach(root,new Vector3((player.InLayeredSleeves?-.067f:.074f)-.24f*listen,1.4f-.105f*listen-.1f*notice,player.InLayeredSleeves?.384f:.302f),new Vector3(-1,-.47f,.47f),weight,true);
            DirectBar(new Vector3(-.75f-.08f*peek,.63f-.49f*peek,.16f+.23f*peek),weight);
        }

        float ambushGuard,ambushRecoil,ambushTwist,ambushBrace;
        void PoseAmbush(){
            var root=player.transform;
            float w=ambushGuard,hit=ambushRecoil,turn=ambushTwist,brace=ambushBrace*w;
            // Keep the bar low until the last blow. Her free arm comes up first.
            windowStance.Shift(.044f*turn,.044f*w+.052f*hit+.068f*brace,-.028f*w-.04f*hit+.065f*brace);
            chest.rotation=Quaternion.AngleAxis(-10*w-12*hit+26*brace,root.right)*
                Quaternion.AngleAxis(-12*w+27*turn+30*brace,root.up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(13*w+9*hit-19*brace,root.right)*
                Quaternion.AngleAxis(8*w-16*turn-19*brace,root.up)*Quaternion.AngleAxis(-11*turn,root.forward)*head.rotation;
            var left=new HororaTumble.Limb(player.leftShoulder,player.leftElbow,player.leftPalm);
            left.Reach(root,new Vector3(-.08f+.14f*turn,1.22f+.15f*hit-.24f*brace,.33f-.12f*hit+.1f*brace),
                new Vector3(-1,-.55f,.24f),w,true);
            var wrist=root.TransformPoint(.32f+.04f*hit,.82f-.018f*hit+.27f*brace,-.07f-.045f*hit+.28f*brace);
            PoseRightArm(Vector3.Lerp(hand.position,wrist,w),hand.rotation,root.TransformDirection(.84f,-.62f,-.76f));
            float angle=(-110-10*hit+156*ambushBrace)*Deg2Rad;
            DirectBar(new Vector3(.24f,Sin(angle),Cos(angle)),w);
        }

        void PoseWindowTaunt(){
            if(ambushGuard>0)PoseAmbush();
            if(guardWeight>0)ShieldFromCrawler(guardWeight);
            var root=player.transform;
            if(windowChaseTime>=0){
                float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,windowChaseTime));
                float start=E(1.12f,1.32f)*(1-E(1.32f,1.61f));
                float run=E(1.31f,1.52f)*(1-E(1.93f,2.2f));
                float brake=E(2.18f,2.32f)*(1-E(2.32f,2.59f));
                float lean=19*start+8*run+14*brake;
                if(brake>0)windowStance.Shift(0,.075f*brake,.042f*brake);
                chest.rotation=Quaternion.AngleAxis(lean,root.right)*chest.rotation;
                head.rotation=Quaternion.AngleAxis(-lean*.82f,root.right)*
                    Quaternion.AngleAxis(-31*E(1.12f,1.32f)*(1-E(1.58f,1.92f)),root.up)*head.rotation;
                player.FitToolToHand(1);
                return;
            }
            if(tauntTime<0)return;
            float t=tauntTime;
            float Beat(float a,float peak,float end,float lag=0){
                float s=t-lag;
                return SmoothStep(0,1,InverseLerp(a,peak,s))*(1-SmoothStep(0,1,InverseLerp(peak,end,s)));
            }
            // A big protest, a short impatient flick, then a long wind-up and a frustrated flop.
            float Raise(float lag)=>Beat(.04f,.35f,.57f,lag)+.61f*Beat(.55f,.71f,.9f,lag)+
                1.09f*Beat(1.03f,1.46f,1.72f,lag)+.17f*Beat(1.7f,1.85f,2.08f,lag);
            float Down(float lag)=>Beat(.32f,.54f,.72f,lag)+.52f*Beat(.73f,.91f,1.1f,lag)+
                1.18f*Beat(1.47f,1.72f,2.13f,lag);
            float ready=Beat(0,.105f,.33f)+Beat(.84f,1.07f,1.43f);
            float body=Raise(-.055f),dip=Down(-.025f),lift=Raise(.015f),swing=Down(.025f);
            float finish=SmoothStep(0,1,InverseLerp(1.87f,2.25f,t));
            float side=.051f*body-.043f*dip;
            windowStance.Shift(side,.048f*ready+.074f*dip+.012f*body,.047f*dip-.03f*body);
            chest.rotation=Quaternion.AngleAxis((5+14*dip-12*body+7*ready)*(1-finish),root.right)*
                Quaternion.AngleAxis(15*body-17*dip,root.up)*Quaternion.AngleAxis(-side*95,root.forward)*chest.rotation;
            head.rotation=Quaternion.AngleAxis((-8+9*Down(.08f)-6*Raise(.07f))*(1-finish),root.right)*
                Quaternion.AngleAxis(8*Beat(.02f,.31f,.79f)-13*Beat(.76f,1.46f,1.9f)+6*Beat(1.85f,2.02f,2.25f),root.forward)*head.rotation;
            var wrist=root.TransformPoint(.275f+.095f*lift-.147f*swing,
                1.145f+.323f*lift-.092f*swing-.056f*ready-.15f*finish,.36f+.028f*lift+.041f*swing-.064f*ready);
            float weight=SmoothStep(0,1,t/.18f)*(1-finish);
            PoseRightArm(Vector3.Lerp(hand.position,wrist,weight),hand.rotation,root.TransformDirection(.85f,-.42f,-.52f));
            float angle=(52+49*Raise(.081f)-25*Down(.085f))*Deg2Rad;
            DirectBar(new Vector3(.12f*lift-.24f*swing,Sin(angle),Cos(angle)),weight);
        }
    }
}

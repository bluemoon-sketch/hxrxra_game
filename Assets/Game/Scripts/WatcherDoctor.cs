using UnityEngine;
using System.Collections;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        internal bool watcherAwake;
        bool watcherStrike;
        WatcherDoctor internist;
        SkinnedMeshRenderer watcherSkin;
        internal Transform WatcherKeypad=>scopePadOne;
        internal bool UsingWatcherKeypad=>scopeView==ScopeView.Pin&&pinDoor==scopeOne;
        HororaTumble pushPose;
        float pushTime,pushReach;

        internal void PlaceWatcher(GameObject model,Transform parent){
            var actor=Instantiate(model,parent,false);
            actor.name="Recovery - Internist";
            actor.layer=10;
            actor.transform.SetLocalPositionAndRotation(new Vector3(2.87f,.015f,23.18f),Quaternion.Euler(0,-44,0));
            actor.AddComponent<WardPartitions>();
            HospitalDoor DoorAt(float x,float z)=>System.Array.Find(doors,d=>d&&d.transform.parent==floors[1].transform&&
                (d.transform.localPosition-new Vector3(x,.026f,z)).sqrMagnitude<.0025f);
            internist=actor.AddComponent<WatcherDoctor>();
            watcherSkin=actor.GetComponent<SkinnedMeshRenderer>();
            internist.Bind(this,DoorAt(0,18.5f),scopeTwo,scopeHall,
                neuroDoor,thoracicDoor,DoorAt(-8.5f,24),DoorAt(-8.5f,17.9f),scopeOne,scopeExit,dressingNorth);
        }

#if !HORORA_DEMO
        // First opening from room 2. OpenDoor owns the input lock through the last line.
        IEnumerator MeetWatcher(){
            var body=player.transform;
            var cam=player.view;
            var beam=player.flashlight;
            float lens=cam.fieldOfView;
            float cone=beam.spotAngle,core=beam.innerSpotAngle,power=beam.intensity,reach=beam.range;
            // At arm's length, soften the hotspot without washing out the room behind him.
            void CloseLight(float weight){
                internist.torchSpread=weight;
                beam.spotAngle=Mathf.Lerp(cone,156,weight);
                beam.innerSpotAngle=Mathf.Lerp(core,110,weight);
                beam.intensity=Mathf.Lerp(power,2.1f,weight);
                beam.range=Mathf.Lerp(reach,2.25f,weight);
            }
            var doctor=internist.transform;
            var face=internist.Portrait;
            float floor=body.position.y;
            Vector3 At(float x,float z)=>new Vector3(x,floor,z);
            float Ease(float t)=>Mathf.SmoothStep(0,1,t);
            void Shot(Vector3 eye,Vector3 point,float fov,float roll=0){
                cam.fieldOfView=fov;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(point-eye)*Quaternion.AngleAxis(roll,Vector3.forward));
            }
            void LightFace(){
                var source=player.torchLens.position;
                beam.transform.SetPositionAndRotation(source,Quaternion.LookRotation(face.Center-source));
            }
            IEnumerator Lines(ArrivalDialogue.Scene scene){
                opening.Begin(player,scene);
                while(opening.BlocksInput)yield return null;
            }
            var stand=At(2.50f,25.20f);
            var target=At(2.46f,24.28f);
            var aim=Quaternion.LookRotation(Vector3.ProjectOnPlane(doctor.position-target,Vector3.up));
            var challenge=target-aim*Vector3.forward*.22f;
            var start=body.position;
            var entry=new Vector3(2.49f,1.63f,24.58f);
            player.SetCrouch(false);
            player.Animate("Idle",.06f);
            player.SetPlayerVisible(true);
            beam.enabled=true;
            sujinYelp=Resources.Load<Texture2D>("HororaArarak");
            try{
                cues.PlayOneShot(Resources.Load<AudioClip>("Foley/NeuroFigureSting"),.57f);
                for(float t=0;t<.63f;t+=Time.deltaTime){
                    float focus=Ease(t/.085f);
                    float kick=Mathf.Exp(-15*Mathf.Max(0,t-.08f))*focus;
                    var close=face.Center+face.Forward*(.60f-.07f*Ease(t/.61f));
                    var eye=Vector3.Lerp(entry,close,focus);
                    var rotation=Quaternion.LookRotation(face.Center-eye);
                    cam.transform.SetPositionAndRotation(eye,rotation*Quaternion.Euler(kick*Mathf.Sin(t*82),0,-3*focus+2*kick));
                    cam.fieldOfView=Mathf.Lerp(lens,40,focus)-3*kick;
                    body.position=Vector3.Lerp(start,stand,Ease(t/.50f));
                    LightFace();
                    yield return null;
                }
                body.position=stand;
                player.yaw=180;player.pitch=3;
                player.Flinch();
                for(float t=0;t<1.02f;t+=Time.deltaTime){
                    flinch=Ease(t/.12f)*(1-Ease((t-.27f)/.47f));
                    yelpScale=Ease(t/.09f)*(1+.15f*(1-Ease((t-.09f)/.14f)))*(1-Ease((t-.83f)/.18f));
                    Shot(new Vector3(2.23f,1.48f,24.08f+.11f*flinch),stand+Vector3.up*1.45f,47,3*flinch);
                    LightFace();
                    yield return null;
                }
                flinch=yelpScale=0;
                player.Animate("Idle",.12f);
                yield return Lines(ArrivalDialogue.Scene.WatcherStartled);

                // Only a step through the open leaves separates the boast and the first hit.
                player.UpdateGait(1.64f,false);
                for(float t=0;t<.44f;t+=Time.deltaTime){
                    float u=t/.44f;
                    body.position=Vector3.Lerp(stand,challenge,u);
                    body.rotation=Quaternion.Slerp(Quaternion.Euler(0,180,0),aim,Ease(u));
                    Shot(new Vector3(2.82f,1.64f,body.position.z+1.38f),
                        Vector3.Lerp(body.position+Vector3.up*1.36f,face.Center,.48f),55);
                    CloseLight(Ease(u));
                    yield return null;
                }
                body.SetPositionAndRotation(challenge,aim);
                player.yaw=aim.eulerAngles.y;
                player.Animate("Idle",.10f);
                CloseLight(1);
                yield return Lines(ArrivalDialogue.Scene.WatcherChallenge);

                CloseLight(0);
                cam.fieldOfView=lens;
                player.SetPlayerVisible(true);
                yield return player.StrikeWatcher(target);
                player.Animate("Idle",.09f);
                var sideEye=new Vector3(1.14f,1.57f,22.46f);
                var twoShot=new Vector3(2.64f,1.41f,23.85f);
                Shot(sideEye,twoShot,46);
                CloseLight(1);
                yield return Lines(ArrivalDialogue.Scene.WatcherStone);

                // Slip between the open leaf and the doctor, then follow the aisle to the hall.
                var beside=At(1.77f,23.19f);
                var exit=At(.42f,19.96f);
                var around=Quaternion.LookRotation(beside-target);
                var away=Quaternion.LookRotation(exit-beside);
                const float pass=.78f,walk=2.80f;
                // Split by distance so the two legs still follow the original path around the bed.
                float halfway=pass+(walk-pass)*.5f*(1-Vector3.Distance(target,beside)/Vector3.Distance(beside,exit));
                var pause=Vector3.Lerp(beside,exit,(halfway-pass)/(walk-pass));
                void FollowAisle(){
                    var follow=body.position+new Vector3(.20f,1.63f,1.19f);
                    Shot(follow,body.position+new Vector3(-.55f,1.30f,-1.28f),55);
                }
                IEnumerator FirstGlance(){
                    body.SetPositionAndRotation(pause,away);
                    player.Animate("Idle",.09f);
                    FollowAisle();
                    yield return internist.FirstSteps(pause);
                    var glance=Quaternion.LookRotation(Vector3.ProjectOnPlane(doctor.position-pause,Vector3.up));
                    var reactionEye=pause+new Vector3(.18f,1.49f,1.06f);
                    for(float t=0;t<.32f;t+=Time.deltaTime){
                        body.rotation=Quaternion.Slerp(away,glance,Ease(t/.32f));
                        player.yaw=body.eulerAngles.y;
                        beam.transform.SetPositionAndRotation(player.torchLens.position,body.rotation);
                        if(t>.16f)Shot(reactionEye,pause+Vector3.up*1.4f,51);
                        yield return null;
                    }
                    body.rotation=glance;
                    player.yaw=glance.eulerAngles.y;
                    player.Flinch();
                    for(float t=0;t<.64f;t+=Time.deltaTime){
                        flinch=.7f*Ease(t/.10f)*(1-Ease((t-.18f)/.42f));
                        Shot(reactionEye,pause+Vector3.up*1.4f,51-3*flinch,1.5f*flinch);
                        LightFace();
                        yield return null;
                    }
                    flinch=0;
                    player.Animate("Idle",.1f);
                    // Keep both figures in frame. Save the face close-up for the second turn.
                    var shoulder=pause+glance*new Vector3(1.32f,1.54f,-1.33f);
                    Shot(shoulder,Vector3.Lerp(pause+Vector3.up*1.38f,face.Center,.53f),47);
                    CloseLight(.72f);
                    yield return Lines(ArrivalDialogue.Scene.WatcherGlance);
                    for(float t=0;t<.48f;t+=Time.deltaTime){
                        float u=Ease(t/.48f);
                        body.rotation=Quaternion.Slerp(glance,away,u);
                        player.yaw=body.eulerAngles.y;
                        CloseLight(.72f*(1-u));
                        if(t>.25f)FollowAisle();
                        yield return null;
                    }
                    CloseLight(0);
                    body.rotation=away;
                    player.UpdateGait(1.72f,false);
                }
                Coroutine rush=null;
                bool glanced=false;
                player.UpdateGait(1.72f,false);
                for(float t=0;t<walk;t+=Time.deltaTime){
                    if(!glanced&&t>=halfway){
                        glanced=true;
                        yield return FirstGlance();
                    }
                    if(rush==null&&t>=walk-.42f)rush=StartCoroutine(internist.RushBehind(exit));
                    float turn=Ease(t/.28f);
                    body.position=t<pass?Vector3.Lerp(target,beside,t/pass):
                        Vector3.Lerp(beside,exit,(t-pass)/(walk-pass));
                    body.rotation=Quaternion.Slerp(Quaternion.Slerp(aim,around,turn),away,Ease((t-pass+.19f)/.38f));
                    player.yaw=body.eulerAngles.y;
                    if(t<1.20f){
                        Shot(sideEye-Vector3.forward*(.99f*t),Vector3.Lerp(twoShot,
                            body.position+Vector3.up*1.31f,Ease(t/1.1f)),46+8*turn);
                    }else FollowAisle();
                    if(internist.torchSpread>0)CloseLight(1-turn);
                    beam.transform.SetPositionAndRotation(player.torchLens.position,body.rotation);
                    yield return null;
                }
                body.SetPositionAndRotation(exit,away);
                player.Animate("Idle",.09f);
                yield return rush;
                var back=Quaternion.LookRotation(Vector3.ProjectOnPlane(doctor.position-exit,Vector3.up));
                var fromEye=cam.transform.position;
                var fromView=cam.transform.rotation;
                for(float t=0;t<.76f;t+=Time.deltaTime){
                    float turn=Ease(t/.24f);
                    float roll=Ease(t/.09f)*(1-Ease((t-.18f)/.46f));
                    body.rotation=Quaternion.Slerp(away,back,turn);
                    float snap=Ease((t-.1f)/.16f);
                    player.yaw=body.eulerAngles.y;
                    player.pitch=Mathf.Lerp(3,0,turn);
                    var eye=t<.19f?fromEye:face.Center+face.Forward*(.91f-.16f*snap);
                    var view=t<.19f?fromView*Quaternion.Euler(0,-29*snap,0):Quaternion.LookRotation(face.Center-eye);
                    cam.transform.SetPositionAndRotation(eye,view*Quaternion.Euler(0,0,4*roll));
                    cam.fieldOfView=55-14*snap+6*Ease((t-.32f)/.44f);
                    beam.transform.SetPositionAndRotation(player.torchLens.position,Quaternion.Slerp(
                        away,Quaternion.LookRotation(face.Center-player.torchLens.position),turn));
                    yield return null;
                }
                // Let the doctor fill the frame before cutting to Horora's reaction.
                player.Flinch();
                for(float t=0;t<.72f;t+=Time.deltaTime){
                    flinch=Ease(t/.11f)*(1-Ease((t-.23f)/.45f));
                    Shot(new Vector3(.53f,1.49f,21.17f-.10f*flinch),exit+Vector3.up*1.43f,44,2*flinch);
                    LightFace();
                    yield return null;
                }
                flinch=0;
                player.Animate("Idle",.09f);
                cam.fieldOfView=lens;
                player.yaw=back.eulerAngles.y-18;
                player.PlaceCamera(1);
                yield return new WaitForSeconds(2f);
                yield return Lines(ArrivalDialogue.Scene.WatcherBravado);
                yield return SweatReaction(1.5f,sideOffset:.16f);
                yield return Lines(ArrivalDialogue.Scene.WatcherDoubt);
                watcherAwake=true;
                resumeFrame=Time.frameCount;
            }finally{
                flinch=yelpScale=0;
                sujinYelp=null;
                CloseLight(0);
                cam.fieldOfView=lens;
                beam.enabled=player.lightOn;
                player.PlaceCamera(1);
            }
        }
#endif

        IEnumerator PushWatcher(){
            var body=player.transform;
            var delta=Vector3.ProjectOnPlane(internist.transform.position-body.position,Vector3.up);
            var facing=Quaternion.LookRotation(delta);
            var dir=internist.PushDirection(delta.normalized);
            var start=body.rotation;
            pushReach=delta.magnitude;
            pushPose=new HororaTumble(player);
            InSequence=true;
            player.SetCrouch(false);
            player.Animate("Idle",.07f);
            player.ShowEquipment(false);
            const float distance=1.5f;
            float moved=0;
            bool contact=false,blocked=false;
            try{
                for(pushTime=0;pushTime<.62f;pushTime+=Time.deltaTime){
                    body.rotation=Quaternion.Slerp(start,facing,Mathf.SmoothStep(0,1,pushTime/.16f));
                    if(pushTime>=.22f){
                        if(!contact){
                            contact=true;
                            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/PunchHitA"),.38f);
                        }
                        if(!blocked&&moved<distance){
                            float u=Mathf.Clamp01((pushTime-.22f)/.31f);
                            float requested=distance*(1-(1-u)*(1-u))-moved;
                            float step=internist.PushStep(dir,requested);
                            moved+=step;
                            blocked=step<requested;
                        }
                    }
                    player.PlaceCamera(Time.deltaTime);
                    yield return null;
                }
            }finally{
                pushPose=null;
                player.ShowEquipment(true);
                InSequence=false;
                resumeFrame=Time.frameCount;
            }
        }

        internal void WatcherCaught(WatcherDoctor watcher){
            StartCoroutine(WatcherAttack(watcher));
        }
        IEnumerator WatcherAttack(WatcherDoctor watcher){
            watcherStrike=InSequence=true;
            player.PrepareForBite();
            player.SetPlayerVisible(false);
            var cam=player.view;
            var beam=player.flashlight;
            float lens=cam.fieldOfView,clip=cam.nearClipPlane;
            var color=beam.color;
            float light=beam.intensity,cone=beam.spotAngle,inner=beam.innerSpotAngle;
            var anchor=watcher.transform.position;
            var delta=anchor-player.transform.position;
            delta.y=0;
            var toward=Quaternion.LookRotation(delta);
            player.transform.rotation=toward;
            player.yaw=toward.eulerAngles.y;
            player.pitch=4;
            watcher.transform.rotation=Quaternion.LookRotation(-delta);
            // Keep the portrait clear of partitions and swinging door leaves.
            watcher.transform.position=anchor+Vector3.up*60;
            cam.nearClipPlane=.008f;
            beam.spotAngle=108;
            beam.innerSpotAngle=68;
            beam.enabled=true;
            bool struck=false,returned=false;
            try{
                for(float t=0;t<1.46f;t+=Time.deltaTime){
                    if(!struck&&t>=WatcherFace.Contact){
                        // Always render the contact pose, even if a long frame crossed it.
                        t=WatcherFace.Contact;
                        struck=true;
                        player.WardDamage(null,25);
                        // Start inside the spray's lead-in so the first beads hit with the jaw.
                        bloodAt=Time.time-.075f;
                        player.Struggle();
                    }
                    if(t<1.02f){
                        watcher.FrameBite(cam,beam,t);
                    }else{
                        if(!returned){
                            returned=true;
                            beam.spotAngle=cone;
                            beam.innerSpotAngle=inner;
                            watcher.transform.position=anchor;
                            watcher.ReleaseFace();
                            player.SetPlayerVisible(true);
                        }
                        float back=Mathf.Clamp01((t-1.02f)/.44f);
                        cam.nearClipPlane=clip;
                        cam.fieldOfView=lens+11*(1-back)*(1-back);
                        beam.color=color;
                        beam.intensity=light*(.3f+.7f*back);
                        beam.enabled=player.lightOn;
                        player.PlaceCamera(Time.deltaTime);
                    }
                    yield return null;
                }
            }finally{
                watcher.transform.position=anchor;
                watcher.ReleaseFace();
                cam.fieldOfView=lens;
                cam.nearClipPlane=clip;
                beam.spotAngle=cone;
                beam.innerSpotAngle=inner;
                beam.color=color;
                beam.intensity=light;
                beam.enabled=player.lightOn;
                player.SetPlayerVisible(true);
                player.ShowEquipment(true);
                player.PlaceCamera(1);
                watcherStrike=InSequence=false;
            }
        }
    }

    // Resolve gaze after the player camera has moved.
    [DefaultExecutionOrder(600)]
    internal sealed class WatcherDoctor : MonoBehaviour, IStrikeTarget {
        HospitalTour tour;
        HospitalDoor[] gates;
        HospitalDoor waitingDoor;
        float openAt;
        WardPath path;
        Animation clips;
        Vector3 chestRest;
        Transform head,chest,leftHand,rightHand,hip,neck,rightThigh,leftThigh;
        WatcherFace face;
        AudioSource steps,sting;
        readonly AudioClip[] shoes=new AudioClip[3];
        float stride,unseen,cooldown;
        int shoe;
        bool attacking;
        internal void Bind(HospitalTour owner,params HospitalDoor[] route){
            tour=owner;
            gates=route;
            body=gameObject.AddComponent<CapsuleCollider>();
            body.radius=Radius;
            body.height=1.98f;
            body.center=Vector3.up*1.02f;
            playerBody=owner.player.GetComponent<CharacterController>();
            keypad=owner.WatcherKeypad;
            path=new WardPath(Radius,2.04f,p=>CanStand(p)&&!NearKeypad(p,KeypadLimit),CrossesKeypad);
            clips=GetComponent<Animation>();
            hip=transform.Find("Hip");
            rightThigh=hip.Find("LegR0");
            leftThigh=hip.Find("LegL0");
            head=transform.Find("Hip/Chest/Neck/Head");
            chest=transform.Find("Hip/Chest");
            neck=chest.Find("Neck");
            chestRest=chest.localPosition;
            PrintNameTag();
            leftHand=chest.Find("ArmL/ArmLMid/ArmLTip");
            rightHand=chest.Find("ArmR/ArmRMid/ArmRTip");
            BindContacts();
            clips.playAutomatically=false;
            clips.Stop();
            clips.cullingType=AnimationCullingType.AlwaysAnimate;
            steps=gameObject.AddGameAudio();
            steps.spatialBlend=1;
            steps.rolloffMode=AudioRolloffMode.Linear;
            steps.minDistance=1.6f;
            steps.maxDistance=15;
            steps.dopplerLevel=0;
            for(int i=0;i<3;i++)shoes[i]=Resources.Load<AudioClip>("Foley/WatcherStep"+(char)('A'+i));
            sting=gameObject.AddGameAudio();
            sting.playOnAwake=false;
            sting.volume=.50f;
            sting.clip=Resources.Load<AudioClip>("Foley/WatcherAttack");
        }
        // Only the upright body navigates the ward. These contacts follow the
        // sampled pose on the monster layer, without widening doorway sweeps.
        void BindContacts(){
            void Segment(Transform bone,Vector3 start,Vector3 end,float radius){
                var part=new GameObject("Contact - "+bone.name){layer=gameObject.layer};
                part.transform.SetParent(bone,false);
                part.transform.SetLocalPositionAndRotation((start+end)*.5f,
                    Quaternion.FromToRotation(Vector3.up,end-start));
                var capsule=part.AddComponent<CapsuleCollider>();
                capsule.radius=radius;
                capsule.height=(end-start).magnitude+2*radius;
            }
            var elbow=rightHand.parent;
            Segment(elbow.parent,Vector3.zero,elbow.localPosition,.105f);
            Segment(elbow,Vector3.zero,rightHand.localPosition,.093f);
            // The chestpiece and the hanging return tube sit ahead of the wrist.
            Segment(rightHand,new Vector3(.035f,.07f,.058f),new Vector3(-.1f,-.18f,.075f),.12f);
            Segment(chest,new Vector3(.26f,.065f,.414f),new Vector3(.37f,-.31f,.533f),.092f);
            Segment(neck,Vector3.zero,head.localPosition,.11f);
            Segment(head,Vector3.zero,new Vector3(.102f,-.025f,.09f),.158f);
        }
        void PrintNameTag(){
            // The blank tag is sculpted into the coat, just below the two pens.
            var tag=new GameObject("Internist name",typeof(RectTransform),typeof(Canvas));
            var panel=(RectTransform)tag.transform;
            panel.SetParent(chest,false);
            tag.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            panel.localPosition=new Vector3(-.08065f,.10798f,.25203f);
            panel.localRotation=Quaternion.LookRotation(new Vector3(.188f,.43f,-1),new Vector3(.16f,1,.46f));
            panel.localScale=Vector3.one*.0003f;
            panel.sizeDelta=new Vector2(390,160);
            var ink=tag.AddComponent<UnityEngine.UI.Text>();
            ink.font=GameFonts.Current;
            ink.fontSize=116;
            ink.fontStyle=FontStyle.Bold;
            ink.alignment=TextAnchor.MiddleCenter;
            ink.color=new Color32(8,10,11,255);
            ink.raycastTarget=false;
            LocalizedNameTag.Attach(ink,"서형철");
        }

        void OnEnable(){
            if(!clips)return;
            path.Reset();
            unseen=0;
            waitingDoor=null;
            walking=false;
            Stance();
        }
        void OnDestroy()=>face?.Dispose();
        void Pose(string clip,float phase){
            // The clip keys chest rotation only. Clear the last passage offset.
            chest.localPosition=chestRest;
            var state=clips[clip];
            // Sample once. Automatic legacy playback would overwrite the held bones.
            state.enabled=true;
            state.weight=1;
            state.speed=0;
            state.normalizedTime=phase;
            clips.Sample();
            state.enabled=false;
        }

        // Each zone except West has one entrance, stored at gates[zone-1].
        // The larger zone number identifies the door on either side of each branch.
        const int Outside=-1,West=0,Recovery=1,Scope=2,East=3,Neurology=4,Thoracic=5,Ultrasound=6,Fluoroscopy=7;
        const int FirstScope=8,CTHall=9,Dressing=10;
        const float ImagingThreshold=-8.5f;

        Rect dressingRoom,orthopedics,doctorExclusion;
        bool reachedOrthopedics;
        internal void PursueToOrthopedics(Rect dressing,Rect destination){
            dressingRoom=dressing;
            orthopedics=destination;
            // Keep the whole capsule outside even if pushed toward the open door.
            doctorExclusion=Rect.MinMaxRect(destination.xMin-Radius,destination.yMin-Radius,
                destination.xMax+Radius,destination.yMax+Radius);
        }

        static int NextZone(int from,int to){
            if(from==CTHall)return FirstScope;
            if(from==FirstScope)return to==CTHall?CTHall:Recovery;
            if(to==FirstScope||to==CTHall){
                if(from==Recovery)return FirstScope;
                to=Recovery;
            }
            if(from==Ultrasound||from==Fluoroscopy||from==Dressing)return West;
            if(to==Ultrasound||to==Fluoroscopy||to==Dressing){
                if(from==West)return to;
                to=West;
            }
            if(from>East)return East;
            if(from==East&&to>East)return to;
            return from+(from<to?1:-1);
        }

        int Zone(Vector3 p){
            float x=p.x,z=p.z;
            if(dressingRoom.Contains(new Vector2(x,z)))return Dressing;
            if(tour.ScopeReturnChase){
                if(x>=-5&&x<0&&z>=24.5f&&z<31.8f)return FirstScope;
                if(x>=-8.5f&&x< -5&&z>=25.45f&&z<31.8f)return CTHall;
            }
            if(x>=4.5f&&x<=16&&z>=35.5f&&z<=42)return x<10.5f?Neurology:Thoracic;
            if(x>=-5&&x<=5&&z>=18.5f&&z<24.5f)return Recovery;
            if(x>=0&&x<=5&&z>=24.5f&&z<31.8f)return Scope;
            if((x>=5&&x<=8.5f&&z>=25.1f&&z<31.8f)||
               (x>=4.5f&&x<=16&&z>=31.8f&&z<35.5f))return East;
            if(x>=-16&&x<ImagingThreshold&&z>=16.5f&&z<26)
                return z<22?Fluoroscopy:Ultrasound;
            if((x>=ImagingThreshold&&x< -5&&z>=16.5f&&z<25.45f)||
               (x>=-8&&x<=1.95f&&z>=15&&z<18.5f))return West;
            return Outside;
        }

        // Keep the entire navigation capsule in the corridor, including during a shove.
        bool CanStand(Vector3 p)=>Zone(p)!=Outside&&!doctorExclusion.Contains(new Vector2(p.x,p.z));

        bool Visible(Camera cam){
            bool Seen(Vector3 p){
                Vector3 v=cam.WorldToViewportPoint(p);
                return v.z>cam.nearClipPlane&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1&&
                    !Physics.Linecast(cam.transform.position,p,1,QueryTriggerInteraction.Ignore);
            }
            var root=transform.position;
            // The shoulder camera can see behind Horora's back. Her own gaze cannot.
            var forward=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up);
            if(Vector3.Dot(root-tour.player.transform.position,forward)<-.12f)return false;
            // Keep the lateral samples inside the torso, clear of swinging limbs.
            var sternum=(chest.position+neck.position)*.5f;
            return Seen(head.position)||(face!=null&&Seen(face.Center))||
                Seen(neck.position)||Seen(sternum)||Seen(chest.position)||
                Seen(Vector3.Lerp(sternum,leftHand.parent.parent.position,.65f))||
                Seen(Vector3.Lerp(sternum,rightHand.parent.parent.position,.65f));
        }

        bool FreezeIfSeen(Camera cam){
            if(!Visible(cam))return false;
            bool wasWalking=walking;
            Hold();
            // At a door edge, changing stance can hide the last visible part of the torso.
            // Freeze the exact pose that was seen so the pose can't restart pursuit.
            if(wasWalking&&!Visible(cam))SampleWalk(walkWeight);
            return true;
        }

        void StopWalking(){
            if(!walking)return;
            walking=false;
            stance=(stance+1)%4;
            Stance();
        }

        void Hold(){
            StopWalking();
            waitingDoor=null;
            unseen=0;
            path.Reset();
            if(steps.isPlaying)steps.Stop();
        }

        const float Radius=.32f, DoorDelay=.35f, DoorClearance=3f, Ramp=1f/1.35f;
        const float RunMultiplier=2f, CycleLength=1.52f;
        float walkWeight;
        int stance;
        bool walking;
        CharacterController playerBody;

        static float PursuitSpeed(float elapsed,float runningSpeed)=>
            RunMultiplier*runningSpeed*Mathf.Clamp01(elapsed/Ramp);

        // Time only the uninterrupted wait at this closed door, not its swing.
        bool ReadyToOpen(HospitalDoor door,float now){
            // Measure from the nearest point across the full doorway, even for double doors.
            var frame=door.transform;
            var delta=tour.player.transform.position-frame.position;
            delta.y=0;
            delta-=frame.right*Mathf.Clamp(Vector3.Dot(delta,frame.right),-door.span*.5f,door.span*.5f);
            // Only 3.5 m separate the last two doors. Allow pursuit once Horora
            // has cleared the swinging leaf, before she enters Orthopedics.
            float clearance=DoorClearance;
            if(orthopedics.width>0&&door==gates[East-1]&&Zone(tour.player.transform.position)==East)
                clearance=door.span/door.hinges.Length+playerBody.radius+playerBody.skinWidth+.15f;
            if(door==tour.PlayerDoor||door.Open||door.OpeningByMonster||door.Sealed||!door.isActiveAndEnabled||
                delta.sqrMagnitude<clearance*clearance||
                (door!=gates[Scope-1]&&!tour.CanMonsterOpen(door))){
                waitingDoor=null;
                return false;
            }
            if(waitingDoor!=door){
                waitingDoor=door;
                openAt=now+DoorDelay;
            }
            if(now<openAt)return false;
            waitingDoor=null;
            return true;
        }

        // The long neck and listening hand reach well outside the navigation capsule.
        // Measure clearance to the finite leaf (including its free edge) or door jamb.
        readonly Collider[] panels=new Collider[32];
        float DoorTuck(){
            var pivot=transform.position+Vector3.up*1.48f;
            int count=Physics.OverlapSphereNonAlloc(pivot,1.38f,panels,1,QueryTriggerInteraction.Ignore);
            float tuck=0;
            for(int i=0;i<count;i++){
                if(panels[i] is not BoxCollider box||box.size.y<1.15f)continue;
                var panel=box.transform;
                if(panel.name!="Collision"&&!(panel.parent&&panel.parent.TryGetComponent<HospitalDoor>(out _)))continue;
                var toPanel=box.ClosestPoint(pivot)-pivot;
                toPanel.y=0;
                float distance=toPanel.magnitude;
                if(distance<.001f)return 1;
                var normal=transform.InverseTransformDirection(toPanel/distance);
                float extent=Mathf.Max(.50f*normal.x+.40f*normal.z+.24f,
                                       .65f*normal.x+.64f*normal.z+.16f);
                if(extent<=-.02f)continue;
                float blend=Mathf.InverseLerp(Mathf.Max(.67f,extent+.27f),.44f,distance);
                tuck=Mathf.Max(tuck,Mathf.SmoothStep(0,1,blend)*Mathf.InverseLerp(-.02f,.17f,extent));
            }
            return tuck;
        }

        float tucked;
        bool sampledWalk;
        void FitPassage(bool gait){
            sampledWalk=gait;
            tucked=DoorTuck();
            if(tucked<=0)return;
            // Pivot above the pelvis, keeping the feet planted and the facial tilt intact.
            var basis=transform.rotation;
            var gaze=head.rotation;
            var pivot=hip.position;
            // Pull back before rolling sideways, so the base of the neck
            // also clears a panel approaching from the opposite side.
            var tilt=Quaternion.Euler(-18*tucked,-17*tucked,14*tucked*tucked);
            var lean=basis*tilt*Quaternion.Inverse(basis);
            chest.SetPositionAndRotation(pivot+lean*(chest.position-pivot),lean*chest.rotation);
            var turn=Quaternion.FromToRotation(head.position-neck.position,basis*new Vector3(.12f,.31f,-.026f));
            neck.rotation=Quaternion.Slerp(Quaternion.identity,turn,tucked)*neck.rotation;
            head.rotation=Quaternion.AngleAxis(-13*tucked,transform.up)*gaze;
            var elbow=rightHand.parent;
            var shoulder=elbow.parent;
            // The bind pose already bends the elbow. Keep the upper sleeve close
            // to its bind axis and let the stethoscope hang vertically as the chest rolls.
            shoulder.localRotation=Quaternion.Slerp(shoulder.localRotation,Quaternion.Euler(6,-12,-14),tucked);
            elbow.localRotation=Quaternion.Slerp(elbow.localRotation,Quaternion.Euler(13,-4,2),tucked);
            rightHand.rotation=Quaternion.Slerp(rightHand.rotation,basis,tucked);
        }

        // A swinging leaf or player shove can reach a previously frozen pose.
        void GuardPose(){
            if(DoorTuck()<=tucked+.001f)return;
            if(sampledWalk)SampleWalk(walkWeight);
            else Stance();
        }

        // Plant both shoes for the usual full-body stop.
        void Stance(){
            Pose("Walk",.08f);
            hip.localPosition=new Vector3(0,1.016f,0);
            hip.localRotation=Quaternion.identity;
            Plant(rightThigh,new Vector3(.125f,.114f,.284f));
            Plant(leftThigh,new Vector3(-.104f,.12f,-.11f));
            (float tilt,float turn,float lift,float bend)=stance switch{
                1=>(-15f,10f,6f,8f),
                2=>(9f,-12f,-5f,9f),
                3=>(-3f,5f,12f,-23f),
                _=>(2f,2f,0f,0f)
            };
            neck.localRotation*=Quaternion.Euler(tilt*.3f,turn,tilt);
            head.localRotation*=Quaternion.Euler(-tilt*.55f,-turn*.6f,tilt*.42f);
            rightHand.parent.parent.localRotation*=Quaternion.Euler(-lift,0,lift*.44f);
            rightHand.parent.localRotation*=Quaternion.Euler(bend,turn*.45f,0);
            rightHand.localRotation*=Quaternion.Euler(-bend*.4f,0,-tilt);
            leftHand.localRotation*=Quaternion.Euler(tilt,0,turn);
            FitPassage(false);
        }

        // The scan was rigged mid-stride. Its right shin points forward in bind
        // space, so derive the actual bone axes and bend both knees toward +Z.
        void Plant(Transform thigh,Vector3 ankle){
            var knee=thigh.GetChild(0);
            var foot=knee.GetChild(0);
            var delta=ankle-transform.InverseTransformPoint(thigh.position);
            float d=delta.magnitude;
            float upper=knee.localPosition.sqrMagnitude,lower=foot.localPosition.sqrMagnitude;
            float along=(upper-lower+d*d)/(2*d);
            var pole=Vector3.ProjectOnPlane(Vector3.forward,delta).normalized;
            var bend=delta*(along/d)+pole*Mathf.Sqrt(Mathf.Max(0,upper-along*along));
            thigh.rotation=transform.rotation*Quaternion.FromToRotation(knee.localPosition,bend);
            knee.rotation=transform.rotation*Quaternion.FromToRotation(foot.localPosition,delta-bend);
            foot.rotation=transform.rotation;
        }

        void Walk(float moving){
            walking=true;
            walkWeight=moving;
            SampleWalk(moving);
        }

        float corner;
        void FollowCorner(Vector3 dest,Vector3 heading,float dt){
            float yaw=Vector3.SignedAngle(transform.forward,heading,Vector3.up);
            float rate=Mathf.Clamp(yaw/38f,-1,1);
            corner=Mathf.Lerp(walking?corner:0,rate,1-Mathf.Exp(-dt*17));
            transform.SetPositionAndRotation(dest,Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),565*dt));
        }

        void SampleWalk(float moving){
            Pose("Walk",Mathf.Repeat(stride+.08f,1));
            float beat=stride*Mathf.PI*2;
            hip.localPosition=new Vector3(.017f*Mathf.Sin(beat),.97f-.034f*Mathf.Cos(2*beat),0);
            // Linear support phase cancels root travel. Lift only the returning shoe.
            void Step(Transform thigh,float phase,float x,float height){
                float t=phase*2;
                float lift=t<1?0:Mathf.Sin((t-1)*Mathf.PI);
                float progress=t<1?1-t:Mathf.SmoothStep(0,1,t-1);
                float stride=(1-.27f*Mathf.Sign(x)*corner)*CycleLength;
                Plant(thigh,new Vector3(x+.055f*corner*lift,height+.105f*lift*lift,(progress-.5f)*stride*.5f));
            }
            Step(rightThigh,stride,.116f,.114f);
            Step(leftThigh,Mathf.Repeat(stride+.5f,1),-.102f,.12f);
            float follow=Mathf.Sqrt(moving);
            float lag=Mathf.Sin(beat-.8f)*moving;
            float sway=Mathf.Sin(beat-.52f)*follow;
            float dip=(Mathf.Cos(2*beat-.76f)-.35f)*follow;
            float catchUp=Mathf.Sin(beat-1.25f)*follow;
            chest.localRotation*=Quaternion.Euler(0,8*corner,-4*corner);
            neck.localRotation*=Quaternion.Euler(-5*sway,7.5f*sway+12*corner,-4.8f*dip+3.4f*sway);
            head.localRotation*=Quaternion.Euler(3.5f*dip,-5*catchUp,-4*catchUp+3*dip);
            leftHand.localRotation*=Quaternion.Euler(0,0,3*lag);
            rightHand.parent.localRotation*=Quaternion.Euler(-4*lag,0,0);
            rightHand.localRotation*=Quaternion.Euler(9*lag,0,-5*lag);
            FitPassage(true);
        }

        CapsuleCollider body;
        readonly Collider[] contacts=new Collider[12];

        // Scope I's reader is mounted above the floor. Measure on the XZ plane
        // and keep the entire body capsule outside the two-metre input area.
        const float KeypadRange=2f, KeypadLimit=KeypadRange+Radius+.015f;
        Transform keypad;
        bool NearKeypad(Vector3 point,float range){
            if(!keypad||tour.ScopeReturnChase)return false;
            var delta=point-keypad.position;
            return delta.x*delta.x+delta.z*delta.z<=range*range;
        }

        bool ProtectingKeypad(Vector3 playerPosition)=>
            tour.UsingWatcherKeypad||NearKeypad(playerPosition,KeypadRange);

        bool CrossesKeypad(Vector3 from,Vector3 to){
            if(!keypad||tour.ScopeReturnChase)return false;
            var step=to-from;
            var offset=keypad.position-from;
            step.y=offset.y=0;
            float along=Vector3.Dot(step,offset);
            if(along<=0)return false; // Also allow a step back out after a reposition.
            var nearest=offset-step*Mathf.Min(1f,along/step.sqrMagnitude);
            return nearest.sqrMagnitude<=KeypadLimit*KeypadLimit;
        }

        internal bool CanPush(){
            if(!isActiveAndEnabled||reachedOrthopedics||attacking||tour.WatcherHeld||tour.player.TurningBack||tour.player.hp<=0)return false;
            var p=tour.player;
            var start=p.transform.position;
            var delta=transform.position-start;
            delta.y=0;
            // Only the doctor is confined to his route. Horora can shove across a threshold.
            if(delta.sqrMagnitude>1.20f*1.20f||delta.sqrMagnitude<.001f||Zone(transform.position)==Outside)return false;
            var dir=delta.normalized;
            if(Vector3.Dot(dir,Quaternion.Euler(0,p.yaw,0)*Vector3.forward)<.78f||!Visible(p.view))return false;
            // Reject reaching through low carts as well as closed doors.
            var center=start+delta*.5f+Vector3.up*.78f;
            var extents=new Vector3(.14f,.70f,delta.magnitude*.5f);
            return !Physics.CheckBox(center,extents,Quaternion.LookRotation(dir),1,QueryTriggerInteraction.Ignore)
                &&PushRoom(transform.position,PushDirection(dir),.04f)>.02f;
        }

        // A glancing shove into an open leaf can leave no room for even the first step.
        // Keep Horora facing the doctor, but let him slide along the leaf if clear.
        internal Vector3 PushDirection(Vector3 dir){
            var here=transform.position;
            var center=here+body.center;
            var half=Vector3.up*(body.height*.5f-body.radius);
            const float probe=.45f;
            if(!Physics.CapsuleCast(center-half,center+half,Radius,dir,out var hit,probe,1,QueryTriggerInteraction.Ignore))
                return dir;
            var door=hit.collider.GetComponentInParent<HospitalDoor>();
            if(!door||!door.Open)return dir;
            var slide=Vector3.ProjectOnPlane(dir,hit.normal);
            slide.y=0;
            slide.Normalize();
            if(Vector3.Dot(dir,slide)<.8f)return dir;
            return PushRoom(here,slide,probe)>hit.distance?slide:dir;
        }

        readonly RaycastHit[] pushHits=new RaycastHit[16];
        float PushRoom(Vector3 here,Vector3 dir,float requested){
            const float margin=.045f;
            float room=Clearance(here,dir,requested,margin);
            if(room<=0)return 0;
            // The doctor's own arm, head and stethoscope are on the patient layer too.
            var half=Vector3.up*(body.height*.5f-body.radius);
            var bottom=here+body.center-half;
            var top=here+body.center+half;
            int count=Physics.OverlapCapsuleNonAlloc(bottom,top,Radius,contacts,1<<10,QueryTriggerInteraction.Ignore);
            if(count==contacts.Length)return 0;
            for(int i=0;i<count;i++)
                if(!contacts[i].transform.IsChildOf(transform))return 0;
            count=Physics.CapsuleCastNonAlloc(bottom,top,Radius,dir,pushHits,room+margin,1<<10,QueryTriggerInteraction.Ignore);
            if(count==pushHits.Length)return 0;
            for(int i=0;i<count;i++)
                if(!pushHits[i].collider.transform.IsChildOf(transform))
                    room=Mathf.Clamp(pushHits[i].distance-margin,0,room);
            return room;
        }

        internal float PushStep(Vector3 dir,float distance){
            if(distance<=0)return 0;
            var here=transform.position;
            float allowed=PushRoom(here,dir,distance);
            transform.position=here+dir*allowed;
            GuardPose();
            return allowed;
        }

        // Check the whole step even when WardPath returns a cached waypoint.
        // CapsuleCast alone misses obstacles already touching the start capsule.
        float Clearance(Vector3 origin,Vector3 dir,float max,float margin=.015f){
            var half=Vector3.up*(body.height*.5f-body.radius);
            var bottom=origin+body.center-half;
            var top=origin+body.center+half;
            if(Physics.CapsuleCast(bottom,top,Radius,dir,out var hit,max+margin,1,QueryTriggerInteraction.Ignore))
                max=Mathf.Clamp(hit.distance-margin,0,max);
            var offset=dir*max;
            if(max<=0||!CanStand(origin+offset)||CrossesKeypad(origin,origin+offset))return 0;
            int count=Physics.OverlapCapsuleNonAlloc(bottom,top,Radius,contacts,1,QueryTriggerInteraction.Ignore);
            if(count==0)
                return Physics.CheckCapsule(bottom+offset,top+offset,Radius,1,QueryTriggerInteraction.Ignore)?0:max;
            if(count==contacts.Length)return 0;
            for(int i=0;i<count;i++){
                // A swinging door may start inside the body. Only allow separation.
                var other=contacts[i];
                if(!Physics.ComputePenetration(body,origin,transform.rotation,other,other.transform.position,
                    other.transform.rotation,out var outward,out _)||Vector3.Dot(dir,outward)<=0)return 0;
            }
            return max;
        }

        // WardPath sweeps with 15 mm of padding. If an opening leaf ends inside
        // that padding, the sweep can miss it while the real body cannot pass.
        // Step out of the padding, then replan from the clear side of the leaf.
        Vector3 ChaseStep(Vector3 here,Vector3 dir,float requested){
            float allowed=Clearance(here,dir,requested);
            if(allowed<requested)path.Reset();
            if(allowed>.00001f)return dir*allowed;

            var half=Vector3.up*(body.height*.5f-body.radius);
            var center=here+body.center;
            int count=Physics.OverlapCapsuleNonAlloc(center-half,center+half,Radius+.016f,
                contacts,1,QueryTriggerInteraction.Ignore);
            Vector3 correction=Vector3.zero;
            for(int i=0;i<count;i++){
                var obstacle=contacts[i];
                var outward=center-obstacle.ClosestPoint(center);
                outward.y=0;
                float distance=outward.magnitude;
                if(distance>.0001f&&distance<Radius+.016f&&Vector3.Dot(outward,dir)<0)
                    correction+=outward*((Radius+.02f-distance)/distance);
            }
            if(correction.sqrMagnitude<.000001f)return Vector3.zero;
            var away=correction.normalized;
            return away*Clearance(here,away,Mathf.Min(requested,correction.magnitude));
        }

        // Register weapon contact without changing the doctor's pose, motion or timers.
        public void Hit(int damage,Vector3 point,int hitUnits=1){}

        internal float torchSpread;
        void LateUpdate(){
            if(attacking||rushing||!tour)return;
            var p=tour.player;
            // SupportTorch has now posed the arm. Aim the actual barrel, then read its glass.
            if(torchSpread>0){
                var forward=p.transform.forward;
                var direction=Vector3.Slerp(forward,forward+Vector3.up*.21f,torchSpread).normalized;
                var barrel=p.torchAim.position-p.torchLens.position;
                p.leftPalm.rotation=Quaternion.FromToRotation(barrel,direction)*p.leftPalm.rotation;
                p.flashlight.transform.SetPositionAndRotation(p.torchLens.position,Quaternion.LookRotation(direction));
            }
            var pos=p.transform.position;
            if(tour.level==1&&orthopedics.Contains(new Vector2(pos.x,pos.z)))reachedOrthopedics=true;
            if(reachedOrthopedics){
                // The chase ends on entry. Don't pop out of view if she's looking back.
                Hold();
                if(!Visible(p.view))gameObject.SetActive(false);
                return;
            }
            int to=Zone(pos);
            if(tour.level!=1||!tour.Entered||tour.WatcherHeld||tour.BlockMonsters||tour.Hidden||Time.deltaTime<=0||p.hp<=0||to==Outside){
                Hold();return;
            }
            if(to==Recovery)tour.watcherAwake=true;
            if(!tour.watcherAwake)return;
            if(tour.WaitAtFilmDoor){Hold();return;}
            face??=new WatcherFace(transform);
            cooldown=Mathf.Max(0,cooldown-Time.deltaTime);
            GuardPose();
            if(ProtectingKeypad(pos)){Hold();return;}
            if(FreezeIfSeen(p.view))return;
            float previousSpeed=PursuitSpeed(unseen,p.runSpeed);
            unseen+=Time.deltaTime;
            var here=transform.position;
            pos.y=here.y;
            float distance=Vector3.Distance(here,pos);
            const float reach=1.17f;
            float speed=PursuitSpeed(unseen,p.runSpeed);
            float travel=(speed+previousSpeed)*.5f*Time.deltaTime;
            bool clear=distance<=reach+travel&&
                !Physics.Linecast(here+Vector3.up*1.32f,pos+Vector3.up*1.18f,1,QueryTriggerInteraction.Ignore);
            if(clear&&cooldown<=0&&distance<reach&&distance>.001f&&!p.Dodging&&!tour.InSequence){
                Hold();
                attacking=true;
                sting.Play();
                tour.WatcherCaught(this);
                return;
            }
            // Transform-driven pursuit must also stop short when a dodge or the
            // attack cooldown prevents a lunge. Keep the old clearance through walls.
            float separation=clear?reach-.045f:Radius+playerBody.radius+playerBody.skinWidth+.065f;
            int from=Zone(here);
            if(distance<=separation||from==Outside){waitingDoor=null;return;}
            // The first closed door may be across the hall from the current room.
            // Approach from the preceding zone, even if both rooms share a wall.
            for(int i=from;i!=to;i=NextZone(i,to)){
                var door=gates[Mathf.Max(i,NextZone(i,to))-1];
                if(!door){Hold();return;}
                if(door.Open)continue;
                var frame=door.transform;
                float side=Zone(frame.position+frame.forward*.71f)==i?1:-1;
                pos=frame.position+frame.forward*(side*.71f);
                pos.y=here.y;
                if((here-pos).sqrMagnitude<.62f*.62f){
                    StopWalking();
                    if(ReadyToOpen(door,Time.time))tour.PushDoor(door,side,steps,.58f);
                    path.Reset();
                    return;
                }
                break;
            }
            waitingDoor=null;
            var next=path.Next(here,pos);
            next.y=here.y;
            var delta=next-here;
            if(delta.sqrMagnitude<.0001f)return;
            var dir=delta.normalized;
            float requested=Mathf.Min(Mathf.Min(travel,distance-separation),delta.magnitude);
            var offset=ChaseStep(here,dir,requested);
            var dest=here+offset;
            if(dest==here)return;
            FollowCorner(dest,delta,Time.deltaTime);
            if(dest==next)path.Reset();
            float before=stride;
            stride=Mathf.Repeat(stride+offset.magnitude/CycleLength,1);
            Walk(Mathf.Clamp01(speed/(p.runSpeed*RunMultiplier)));
            if((before<.5f)!=(stride<.5f)||before==0){
                shoe=(shoe+1+Random.Range(0,2))%3;
                steps.pitch=Random.Range(.94f,1.05f);
                if(shoes[shoe])steps.PlayOneShot(shoes[shoe],.52f);
            }
        }
        internal void ApproachBrace(Vector3 point,float phase){
            transform.position=point;
            corner=0;
            stride=phase*.52f;
            SampleWalk(.65f);
        }
        internal void StageAtDoor(Vector3 point){
            Hold();
            corner=0;
            transform.SetPositionAndRotation(point,Quaternion.LookRotation(Vector3.left));
            Stance();
        }
        internal WatcherFace Portrait=>face??=new WatcherFace(transform);

        bool rushing;
        internal IEnumerator RecedingSteps(){
            // The sound fades away while the doctor stays behind the barricade.
            rushing=true;
            const int count=7;
            const float interval=.46f;
            int next=0;
            try{
                Stance();
                for(float t=0;t<count*interval;t+=Time.deltaTime){
                    if(next<count&&t>=next*interval){
                        steps.pitch=next%2==0?.94f:1.01f;
                        steps.PlayOneShot(shoes[next%shoes.Length],.57f*Mathf.Pow(.74f,next));
                        next++;
                    }
                    yield return null;
                }
            }finally{
                steps.pitch=1;
                rushing=false;
            }
        }

        internal IEnumerator FirstSteps(Vector3 toward){
            rushing=true;
            try{
                var start=transform.position;
                var end=start+new Vector3(-.43f,0,-.02f);
                var initial=transform.rotation;
                var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(toward-end,Vector3.up));
                steps.pitch=1.02f;
                steps.PlayOneShot(shoes[0],.46f);
                bool second=false;
                for(float t=0;t<.55f;t+=Time.deltaTime){
                    float u=Mathf.SmoothStep(0,1,t/.39f);
                    transform.SetPositionAndRotation(Vector3.Lerp(start,end,u),Quaternion.Slerp(initial,facing,u));
                    if(!second&&t>=.23f){
                        second=true;
                        steps.pitch=.97f;
                        steps.PlayOneShot(shoes[1],.56f);
                    }
                    yield return null;
                }
                transform.SetPositionAndRotation(end,facing);
                Stance();
            }finally{
                steps.pitch=1;
                rushing=false;
            }
        }
        internal IEnumerator RushBehind(Vector3 exit){
            rushing=true;
            var start=transform.position;
            var corner=new Vector3(1.81f,start.y,23.16f);
            var end=new Vector3(1.53f,start.y,21.94f);
            var facing=Quaternion.LookRotation(exit-end);
            facing=Quaternion.Euler(0,facing.eulerAngles.y-18,0);
            int foot=0;
            const float footInterval=.19f;
            for(float t=0;t<.66f;t+=Time.deltaTime){
                float u=Mathf.Clamp01(t/(3*footInterval));
                transform.position=u<.45f?Vector3.Lerp(start,corner,u/.45f):
                    Vector3.Lerp(corner,end,(u-.45f)/.55f);
                transform.rotation=Quaternion.Slerp(Quaternion.LookRotation(Vector3.left),facing,Mathf.SmoothStep(0,1,(u-.24f)/.39f));
                stride=u*1.5f;
                Walk(1);
                if(foot<3&&t>=foot*footInterval){
                    steps.pitch=.96f-.035f*foot;
                    steps.PlayOneShot(shoes[foot],.72f+.09f*foot);
                    foot++;
                }
                yield return null;
            }
            transform.SetPositionAndRotation(end,facing);
            StopWalking();
            path.Reset();
            steps.pitch=1;
            rushing=false;
        }

        internal void FrameBite(Camera cam,Light beam,float t){
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float hit=t-WatcherFace.Contact;
            float kick=hit<0?0:Mathf.Exp(-hit*13);
            float drive=Ease(.15f,WatcherFace.Contact);
            float recoil=Ease(.365f,.54f);
            float release=Ease(.56f,1.02f);

            // Hold the listening hand still. Only the neck and jaw strike.
            Pose("Walk",.08f);
            neck.localRotation*=Quaternion.Euler(-9*Ease(0,.14f)+21*drive-16*recoil,0,0);
            head.localRotation*=Quaternion.Euler(-10*drive+7*recoil,0,0);
            face.Sample(t);

            // Start on the eyes, then follow the opening jaw all the way to the lens.
            float lockOn=Ease(.13f,.31f)-Ease(.38f,.61f);
            var focus=Vector3.Lerp(face.Center,face.Mouth,lockOn);
            float distance=.31f+.055f*Ease(0,.14f)-.309f*drive+.173f*recoil+.195f*release;
            float roll=-8+11*drive-9*recoil+kick*9*Mathf.Sin(hit*54);
            var aim=Quaternion.LookRotation(-face.Forward,face.Up)*Quaternion.Euler(
                -5*lockOn+kick*5*Mathf.Sin(hit*78),kick*3*Mathf.Sin(hit*63),roll);
            var eye=focus-aim*Vector3.forward*distance;
            cam.fieldOfView=54+4*drive+7*kick;
            cam.transform.SetPositionAndRotation(eye,aim);
            beam.transform.SetPositionAndRotation(eye+aim*new Vector3(-.025f,-.025f,-.10f),aim);
            beam.intensity=(distance+.10f)*(distance+.10f)*(2.3f+kick*2.6f);
            beam.color=Color.Lerp(new Color(.83f,.94f,1),new Color(1,.68f,.51f),kick);
        }
        internal void ReleaseFace(){
            if(!attacking)return;
            face?.Sample(-1);
            Stance();
            cooldown=3.4f;
            attacking=false;
        }
    }
}


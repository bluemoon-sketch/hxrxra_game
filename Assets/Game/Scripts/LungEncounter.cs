using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string bloodDrawKeyName="채혈실 열쇠";
        const int lungTaps=10;
        Transform lungBooth,lungHinge,lungPanel,lungPatient,bloodDrawDrop;
        Quaternion boothRest;
        AudioSource boothRattle;
        float boothRattleTime=float.NegativeInfinity;
        [System.NonSerialized] FluoroSpider[] lungSpiders;
        bool LungFightStarted=>lungSpiders is {Length:>0};
        bool lungBound;
        internal bool LungBound=>lungBound&&!ending;
        int lungClicks;
        float lungPull;
        internal Vector3? LungTorchAim {get;private set;}
        // Tools/hospital.py outpatient_ceiling, underside of the pulmonary breach.
        static readonly Vector3 lungOpening=new(-12.25f,3.66f,13.25f);
        // The cocoon's pivot is at its feet. Drop face first away from the booth.
        static readonly Vector3 lungRest=new(-14.82f,.185f,14.79f);
        static readonly Quaternion lungFlat=Quaternion.Euler(0,153,0)*Quaternion.Euler(90,0,0);

        void PrepareLungBooth(){
            var room=pulmonary.transform;
            lungBooth=room.Find("Lung volumes and diffusion/LungBooth");
            boothRest=lungBooth.rotation;
            boothRattle=lungBooth.gameObject.AddGameAudio();
            boothRattle.playOnAwake=false;
            boothRattle.clip=Resources.Load<AudioClip>("Foley/LungCabinetRattle");
            boothRattle.volume=.38f;
            boothRattle.spatialBlend=.8f;
            boothRattle.minDistance=2.5f;
            var closed=lungBooth.Find("Model");
            // The moving part is cut from the original booth, including its handle.
            var model=Instantiate(Resources.Load<GameObject>("LungBoothOpen"),lungBooth,false);
            foreach(var part in model.GetComponentsInChildren<MeshRenderer>())
                part.sharedMaterial=closed.GetComponent<MeshRenderer>().sharedMaterial;
            closed.gameObject.SetActive(false);
            lungPanel=model.transform.Find("Panel");
            lungHinge=new GameObject("Booth hinge").transform;
            lungHinge.SetParent(lungBooth,false);
            lungHinge.localPosition=new(.475f,0,.416f);
            lungPanel.SetParent(lungHinge,true);
            // Clear the fall and retreat path between the booth and the breathing apparatus.
            room.Find("Spirometry/SonoStool").position=new(-11.43f,0,15.35f);
            lungPatient=Instantiate(Resources.Load<GameObject>("LungCocoon"),room,false).transform;
            lungPatient.SetPositionAndRotation(lungRest,lungFlat);
            lungPatient.gameObject.SetActive(false);
            if(progress.lungCleared)SwingBooth(1);
            bloodDrawDrop=new GameObject(bloodDrawKeyName).transform;
            bloodDrawDrop.SetParent(room,false);
            var key=LabelledKey(bloodDrawDrop,"BloodDrawKey");
            bloodDrawDrop.localScale*=.205f/key.bounds.size.magnitude;
            bloodDrawDrop.rotation=Quaternion.Euler(90,0,0)*Quaternion.Euler(0,180,0);
            var b=key.bounds;
            bloodDrawDrop.position+=new Vector3(-14.04f-b.center.x,.012f-b.min.y,13.05f-b.center.z);
            PickupSparkle(bloodDrawDrop,key.bounds.center+Vector3.up*.05f).transform.localScale*=.55f;
            bloodDrawDrop.gameObject.SetActive(progress.lungCleared&&!releasedDoors.Contains(DoorId.BloodDraw));
        }
        void SwingBooth(float u)=>lungHinge.localRotation=Quaternion.Euler(0,96*u,0);

        bool InsideLungRoom(){
            var p=player.transform.position;
            return p.x< -8.31f&&p.z>10.1f&&p.z<16.4f;
        }

        float RattleBooth(float t){
            static float Pulse(float time)=>time<0?0:Sin(41*time)*Exp(-8*time);
            float kick=Pulse(t-.05f)+.87f*Pulse(t-.56f)+1.33f*Pulse(t-.99f);
            lungBooth.rotation=boothRest*Quaternion.Euler(.86f*kick,.52f*kick,1.5f*kick);
            SwingBooth(.045f*Abs(kick));
            return kick;
        }

        void ResetBoothRattle(){
            boothRattle.Stop();
            boothRattleTime=float.NegativeInfinity;
            lungBooth.rotation=boothRest;
            SwingBooth(0);
        }

        // Only the first burst owns the camera and dialogue. Leave E available during repeats.
        void UpdateBoothRattle(){
            if(!boothRattle||!boothRattle.enabled||!progress.lungHeard||progress.lungCleared)return;
            if(level!=1||ending||InSequence||player.hp<=0||!InsideLungRoom()){
                if(!float.IsNegativeInfinity(boothRattleTime))ResetBoothRattle();
                return;
            }
            if(InputPaused)return;
            if(float.IsNegativeInfinity(boothRattleTime))boothRattleTime=-Random.Range(3f,6f);
            float before=boothRattleTime;
            boothRattleTime+=Time.deltaTime;
            if(boothRattleTime<0)return;
            if(before<0)boothRattle.Play();
            if(boothRattleTime>=Max(1.65f,boothRattle.clip.length))ResetBoothRattle();
            else RattleBooth(boothRattleTime);
        }

        void CheckLungRoom(){
            if(!lungBooth||progress.lungCleared||player.hp<=0||player.Busy||EatingCheese||Hidden)return;
            if(LungFightStarted){
                foreach(var spider in lungSpiders)if(spider&&!spider.Dead)return;
                lungSpiders=null;
                progress.lungCleared=true;
                bloodDrawDrop.gameObject.SetActive(true);
                MarkProgressChanged();
                return;
            }
            if(!progress.lungHeard&&InsideLungRoom())
                StartCoroutine(LungScene(false));
        }

        void FindLungBooth(){
            if(level!=1||!lungPanel||!progress.lungHeard||progress.lungCleared||LungFightStarted)return;
            var p=lungBooth.InverseTransformPoint(player.transform.position);
            if(p.z>.48f&&p.z<2.12f&&Abs(p.x)<.94f)
                Offer(FocusKind.LungBooth,lungPanel);
        }

        IEnumerator LungScene(bool openPanel){
            InSequence=true;
            var beam=player.flashlight;
            var cam=player.view;
            float lens=cam.fieldOfView,power=beam.intensity,angle=beam.spotAngle;
            bool lit=player.lightOn;
            try{
                player.PrepareForBite();
                player.lightOn=beam.enabled=true;
                beam.intensity=4.6f;
                beam.spotAngle=94;
                if(openPanel){
                    ResetBoothRattle();
                    boothRattle.enabled=false;
                    yield return ReleasePatient();
                    yield return LungAmbush();
                }else yield return HearBooth();
            }finally{
                lungBound=false;
                recovery=null;
                lungBrace=lungKnee=lungPush=yelpScale=0;
                sujinYelp=null;
                if(player&&cam&&!ending){
                    cam.fieldOfView=lens;
                    player.lightOn=beam.enabled=lit;
                    beam.intensity=power;
                    beam.spotAngle=angle;
                    player.ShowEquipment(true);
                    player.SetPlayerVisible(true);
                    player.Animate("Idle",.09f);
                    player.PlaceCamera(1);
                    InSequence=false;
                    resumeFrame=Time.frameCount;
                }
            }
        }

        IEnumerator HearBooth(){
            var aim=lungBooth.TransformPoint(0,1.02f,.43f);
            var eye=lungBooth.TransformPoint(-.46f,1.48f,3.06f);
            player.SetPlayerVisible(false);
            FilmShot(eye,aim,48);
            FilmSound("Foley/LungCabinetRattle",.50f);
            bool spoke=false;
            float returnAt=float.PositiveInfinity;
            for(float t=0;t<returnAt;t+=Time.deltaTime){
                if(!spoke&&t>=.5f){
                    spoke=true;
                    opening.Begin(player,ArrivalDialogue.Scene.LungKnocks);
                    player.SetPlayerVisible(false);
                }
                if(spoke&&!opening.BlocksInput&&float.IsInfinity(returnAt))returnAt=t+.5f;
                float kick=RattleBooth(t);
                FilmShot(eye,aim,48-5*Soft(t/1.35f),.37f*kick);
                yield return null;
            }
            ResetBoothRattle();
            progress.lungHeard=true;
            MarkProgressChanged();
        }

        IEnumerator ReleasePatient(){
            var body=player.transform;
            var start=body.position;
            var original=body.rotation;
            var facing=Quaternion.LookRotation(-lungBooth.forward);
            var handle=lungBooth.TransformPoint(-.40f,1.09f,.52f);
            var stand=lungBooth.TransformPoint(-.22f,.025f,1.24f);
            var back=new Vector3(-13.54f,.025f,12.19f);
            var doorEye=lungBooth.TransformPoint(-.23f,1.49f,2.39f);
            player.SetPlayerVisible(false);
            player.UpdateGait(1.5f,false);
            yield return Shot(.37f,u=>{
                body.SetPositionAndRotation(Vector3.Lerp(start,stand,Soft(u)),Quaternion.Slerp(original,facing,Soft(u)));
                FilmShot(doorEye,handle,47-6*u);
            });
            lungPatient.SetPositionAndRotation(lungBooth.TransformPoint(0,.20f,.19f),lungBooth.rotation);
            lungPatient.gameObject.SetActive(true);
            FilmSound("Foley/WallHitA",.38f);
            yield return Shot(.45f,u=>{
                SwingBooth(1-Pow(1-u,3)+.064f*Sin(PI*u));
                var at=lungBooth.TransformPoint(0,.2f+.15f*u,.19f+.45f*u*u);
                lungPatient.SetPositionAndRotation(at,lungBooth.rotation*Quaternion.Euler(12*u,0,-11*u));
                FilmShot(doorEye,Vector3.Lerp(handle,at+Vector3.up*1.44f,Soft(2*u)),41+10*Sin(PI*u),.71f*(1-u));
            });
            var from=lungPatient.position;
            var turn=lungPatient.rotation;
            var brace=lungBooth.TransformPoint(-.18f,.025f,1.49f);
            var lean=lungBooth.rotation*Quaternion.Euler(25,0,-2);
            var planted=lungBooth.TransformPoint(-.11f,.08f,.62f);
            var side=lungBooth.TransformPoint(-2.02f,1.33f,1.36f);
            var bones=player.visual.GetComponentsInChildren<Transform>();
            Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
            lungLeg=new HororaTumble.Limb(Bone("Thigh.R"),Bone("Shin.R"),Bone("Foot.R"));
            player.SetPlayerVisible(true);
            player.Animate("Idle",.05f);
            sujinYelp=Resources.Load<Texture2D>("HororaArarak");
            const float kick=.77f,rebound=kick+.25f,impact=rebound+.60f,settle=impact+.84f;
            bool strike=false,slam=false;
            yield return Shot(settle,u=>{
                float t=u*settle;
                float catchWeight=Soft(t/.23f);
                float shove=1-Pow(1-Clamp01((t-kick)/.25f),2);
                float fall=Clamp01((t-rebound)/(impact-rebound));
                float bounce=Sin(PI*Clamp01((t-impact)/.19f));
                float jolt=Sin(PI*Clamp01((t-kick)/.16f));
                lungBrace=catchWeight*(1-Soft((t-kick-.16f)/.34f));
                lungKnee=Soft((t-.51f)/.29f)*(1-Soft((t-kick-.08f)/.28f));
                lungPush=shove*(1-Soft((t-rebound)/.38f));
                yelpScale=Soft((t-.13f)/.07f)*(1+.18f*Sin(PI*Soft((t-.13f)/.23f)))*(1-Soft((t-.88f)/.17f));
                if(!strike&&t>=kick){
                    strike=true;
                    FilmSound("Foley/KickHitA",.56f);
                }
                if(!slam&&t>=impact){
                    slam=true;
                    FilmSound("Foley/HeavyHitA",.54f);
                }

                // The feet catch on the sill. The knee knocks the torso back into the
                // booth before the cocoon tips over the lip onto the tiles.
                var feet=Vector3.Lerp(from,planted,catchWeight);
                feet=Vector3.Lerp(feet,lungRest,Soft(fall))+Vector3.up*(.05f*bounce);
                var rotation=Quaternion.Slerp(turn,lean,catchWeight);
                rotation=Quaternion.Slerp(rotation,lungBooth.rotation*Quaternion.Euler(4,0,4),shove);
                rotation=Quaternion.Slerp(rotation,lungFlat,fall*fall)*Quaternion.Euler(-3*bounce,0,0);
                lungPatient.SetPositionAndRotation(feet,rotation);

                if(t<kick)body.position=Vector3.Lerp(stand,brace,catchWeight);
                else{
                    // The kicking foot lands first. A short skid, two hurried catches,
                    // then a much slower correction as the patient's weight hits the floor.
                    recovery??=new HororaTumble.Recovery(new HororaTumble(player),brace,back,facing,true,
                        (.35f,.16f,.085f,15,.45f),(.54f,.38f,-.075f,-11,.72f),
                        (.77f,.63f,.16f,24,.96f),(1.06f,.81f,.11f,8,.28f),
                        (1.39f,.98f,-.05f,-13,.48f),(1.63f,1,0,0,0));
                    recovery.Move(t-kick,.44f*Soft((t-rebound)/.17f)*(1-Soft((t-impact)/.33f)),cues);
                }
                var mid=Vector3.Lerp(feet+rotation*Vector3.up*1.03f,body.position+Vector3.up*1.02f,.52f);
                // Cut on the kick instead of flying the lens through the spirometer.
                if(t<rebound)FilmShot(side,mid,56+9*shove,1.6f*jolt);
                else{
                    float follow=Soft((t-rebound)/1.08f);
                    var eye=Vector3.Lerp(new Vector3(-12.08f,1.72f,13.06f),new(-11.74f,1.76f,12.49f),follow);
                    var look=Vector3.Lerp(mid,body.position+Vector3.up*.84f,.22f+.65f*follow);
                    FilmShot(eye,look,65+5*fall,.95f*bounce);
                }
            });
            recovery=null;
            player.Animate("Idle",.09f);
            player.yaw=facing.eulerAngles.y;
            player.pitch=23;
            opening.Begin(player,ArrivalDialogue.Scene.LungFlirt);
            while(opening.BlocksInput)yield return null;
            yield return LungDrips(back);
        }

        float lungBrace,lungKnee,lungPush;
        HororaTumble.Limb lungLeg;
        void PoseLungRecoil(){
            var body=player.transform;
            chest.rotation=Quaternion.AngleAxis(-18*lungBrace+12*lungPush,body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(23*lungBrace,body.right)*head.rotation;
            // Brace the shoulder with the free hand and fold the right heel under the knee.
            var fingers=(index.position+little.position)*.5f-hand.position;
            var palm=Quaternion.LookRotation(Vector3.Cross(fingers,index.position-little.position),fingers);
            var press=body.rotation*Quaternion.Euler(16+12*lungPush,-12,0);
            var turn=press*Quaternion.Inverse(palm)*hand.rotation;
            var wrist=body.TransformPoint(.21f,1.16f,.24f+.24f*lungPush);
            PoseRightArm(Vector3.Lerp(hand.position,wrist,lungBrace),Quaternion.Slerp(hand.rotation,turn,lungBrace),
                body.TransformDirection(.56f,-1,-.25f));
            AlignRightWrist(0,lungBrace);
            if(lungKnee>0){
                lungLeg.Reach(body,new Vector3(.12f,.63f,.064f),Vector3.forward,lungKnee);
                lungLeg.Roll(body,24*lungKnee);
            }
        }

        IEnumerator LungDrips(Vector3 back){
            var drops=new SpiderAcid[3];
            var contact=back+player.transform.forward*.57f;
            var eye=contact+new Vector3(.72f,.61f,-.29f);
            var hiss=Resources.Load<AudioClip>("WardAudio/SpiderAcid");
            const float delay=1.2f,fall=.72f,duration=delay+fall+1.24f;
            opening.Begin(player,ArrivalDialogue.Scene.LungDrips);
            try{
                for(int i=0;i<drops.Length;i++)drops[i]=new SpiderAcid(pulmonary.transform);
                int impacts=0;
                yield return Shot(duration,u=>{
                    float t=duration*u;
                    for(int i=0;i<drops.Length;i++){
                        var tile=contact+new Vector3(.125f*i,0,i==1?.17f:-.05f*i);
                        float elapsed=t-delay-(i==0?0:i==1?.48f:.66f);
                        if(elapsed<0)continue;
                        drops[i].Drip(tile+Vector3.up*3.32f,tile,elapsed,fall);
                        if(elapsed>=fall&&impacts==i){
                            cues.PlayOneShot(hiss,i==0?.67f:.31f);
                            impacts++;
                        }
                    }
                    if(t<delay){
                        FilmShot(back+player.transform.TransformDirection(.98f,1.44f,1.23f),back+Vector3.up*1.18f,48);
                        return;
                    }
                    float tilt=Soft((t-delay-.31f)/.45f);
                    var target=contact+Vector3.up*Lerp(1.36f,.03f,tilt)+Vector3.right*.11f*tilt;
                    FilmShot(eye+Vector3.up*.85f*(1-tilt),target,65-12*tilt);
                });
            }finally{
                foreach(var drop in drops)drop?.Dispose();
                opening.Next();
            }
        }

        // Four tapered, inward-facing anger strokes in the plane of the shot.
        void DrawLungAnger(SilkLayer ink,float t){
            var cam=player.view.transform;
            float pop=Soft(t/.14f)*(1-Soft((t-2)/.22f))*(1+.14f*Sin(t*12));
            var center=head.position+cam.up*.32f-cam.right*.22f-cam.forward*.08f;
            for(int i=0;i<4;i++){
                var axes=cam.rotation*Quaternion.Euler(0,0,90*i-12+4*Sin(t*9));
                Vector3 Point(float u)=>center+axes*new Vector3(.18f+u*u,.18f+(1-u)*(1-u),0)*(.092f*pop);
                for(int j=0;j<10;j++){
                    float u=j*.1f;
                    ink.Line(Point(u),Point(u+.1f),(.011f+.015f*Sin(PI*(u+.05f)))*pop,new Color(1,.015f,.006f));
                }
            }
        }

        IEnumerator LungAmbush(){
            var room=pulmonary.transform;
            var body=player.transform;
            var target=body.position+Vector3.up*.94f;
            var origin=lungOpening;
            var startTurn=body.rotation;
            var beam=player.flashlight;
            float power=beam.intensity,outer=beam.spotAngle,inner=beam.innerSpotAngle;
            var retreatEye=new Vector3(-13.24f,1.68f,10.24f);
            var silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            var threads=new GameObject("Pulmonary silk").transform;
            threads.SetParent(room,false);
            var strand=new SilkLayer(threads,silk,"Ambush");
            var wrap=new SilkLayer(threads,silk,"Binding");
            try{
                using(var rig=new FilmSpider(room)){
                    filmRig=rig;
                    FilmMotion(rig.motion,"Idle",1.94f);
                    var face=Quaternion.LookRotation(Vector3.ProjectOnPlane(target-origin,Vector3.up));
                    var eye=new Vector3(-13.47f,1.49f,10.38f);
                    var towardHole=Quaternion.LookRotation(Vector3.ProjectOnPlane(origin-target,Vector3.up));
                    var overhead=new GameObject("Ceiling hiss");
                    overhead.transform.SetParent(threads,false);
                    overhead.transform.position=origin;
                    var source=overhead.AddGameAudio();
                    source.spatialBlend=1;
                    source.minDistance=3.5f;
                    source.dopplerLevel=0;
                    source.PlayOneShot(Resources.Load<AudioClip>("WardAudio/SpiderAlert"),.54f);
                    // A small amount of light reflected off the chipped plaster reaches the bar.
                    var bounce=overhead.AddComponent<Light>();
                    bounce.type=LightType.Point;
                    bounce.range=3.85f;
                    bounce.color=beam.color;
                    bounce.shadows=LightShadows.None;
                    overhead.transform.position=origin+new Vector3(-.72f,-.52f,-.84f);
                    const float warnAt=1.65f,chargeAt=warnAt+2.25f,spitAt=chargeAt+.52f,
                        hitAt=spitAt+.26f,boundAt=hitAt+.36f,fleeAt=boundAt+.88f,goneAt=fleeAt+.84f;
                    bool spit=false,hit=false,warned=false;
                    yield return Shot(goneAt,u=>{
                        float t=u*goneAt;
                        float lookUp=Soft(t/.5f);
                        float leave=Clamp01((t-fleeAt)/(goneAt-fleeAt));
                        float inside=1-Soft((t-.42f)/.81f)+Soft(leave);
                        body.rotation=Quaternion.Slerp(startTurn,towardHole,lookUp);
                        player.yaw=body.eulerAngles.y;
                        float rush=Clamp01((t-spitAt)/(hitAt-spitAt));
                        float jerk=Sin(PI*Clamp01((t-spitAt+.16f)/.32f));
                        filmLookUp=lookUp*(1-.72f*Soft((t-hitAt)/.24f)+.72f*Soft((t-fleeAt+.44f)/.42f));
                        // Keep the legs in the shaft until they clear the broken plaster.
                        var center=origin+Vector3.up*(Lerp(-.62f,1.49f,inside)-.13f*jerk);
                        // Move behind the near lip only once the thorax is fully inside.
                        float tuck=Soft((inside-.70f)/.30f);
                        center+=new Vector3(-.32f,0,-1.42f)*tuck;
                        bounce.intensity=lookUp*Lerp(1.55f,.28f,inside);
                        var aimLight=origin-Vector3.up*(.91f*(1-inside));
                        LungTorchAim=Vector3.Lerp(body.position+body.forward*1.7f+Vector3.up,
                            aimLight+new Vector3(-.26f,0,-.28f-1.04f*tuck),lookUp);
                        var turn=face*Quaternion.Euler(0,0,176+6*Sin(8*t));
                        rig.root.SetPositionAndRotation(center-turn*Vector3.up*.85f,turn);
                        rig.gaze=target;
                        rig.stare=1;
                        rig.roll=21*Sin(t*6);
                        rig.gape=rig.snap=Soft((t-chargeAt)/.36f)*(1-Soft((t-hitAt)/.34f));
                        strand.Begin();
                        if(t>=warnAt&&t<chargeAt){
                            if(!warned){
                                warned=true;
                                opening.Begin(player,ArrivalDialogue.Scene.LungThreat);
                                windowStance=new WindowStance(player);
                                player.crowbar.gameObject.SetActive(true);
                            }
                            tauntTime=t-warnAt;
                            FilmShot(body.TransformPoint(1.06f,1.25f,.98f),body.TransformPoint(0,1.35f,.18f),61);
                            DrawLungAnger(strand,tauntTime);
                            strand.Submit();
                            return;
                        }
                        if(tauntTime>=0){
                            tauntTime=-1;
                            windowStance=null;
                            player.crowbar.gameObject.SetActive(false);
                            opening.Next();
                        }
                        if(t>=spitAt&&t<boundAt){
                            if(!spit){spit=true;FilmSound("WardAudio/SpiderSilkRush",.54f);}
                            var mouth=rig.head.position;
                            for(int j=0;j<13;j++){
                                float a=2.4f*j;
                                var offset=new Vector3(.24f*Cos(a),.33f*Sin(a),.14f*Sin(2*a));
                                strand.Thread(mouth,Vector3.Lerp(mouth,target+offset,rush),.012f*j,
                                    j==0?.023f:.005f,new Color(.81f,.9f,.93f,1-Soft((t-hitAt)/.32f)),12);
                            }
                        }
                        if(t>=hitAt){
                            if(!hit){
                                hit=true;
                                player.Timed("Hit",.5f,.04f);
                                FilmSound("WardAudio/SpiderClamp",.38f);
                            }
                            SpiderNest.DrawWrap(wrap,body,t-hitAt,0);
                        }
                        strand.Submit();
                        float track=Soft((t-spitAt)/.55f);
                        var look=Vector3.Lerp(body.position+Vector3.up*1.25f,Vector3.Lerp(aimLight,origin,.42f),lookUp);
                        var at=Vector3.Lerp(eye,new(-11.48f,1.58f,10.92f),track);
                        float follow=Soft((t-fleeAt+.43f)/.55f);
                        var aim=Vector3.Lerp(look,target+Vector3.up*.24f,track);
                        FilmShot(Vector3.Lerp(at,retreatEye,follow),Vector3.Lerp(aim,origin,follow),
                            Lerp(72,52,lookUp)+14*track+8*Sin(PI*track)-14*follow,jerk*.67f);
                    });
                    bounce.enabled=false;
                    filmRig=null;
                }
                player.Animate("Idle",.13f);
                LungTorchAim=null;
                beam.spotAngle=outer;
                beam.innerSpotAngle=inner;
                beam.intensity=power;
                yield return Shot(.5f,u=>{
                    SpiderNest.DrawWrap(wrap,body,1,0);
                    FilmShot(Vector3.Lerp(retreatEye,lungFightEye,Soft(u)),
                        Vector3.Lerp(origin,lungFightAim,Soft(u)),Lerp(52,68,Soft(u)));
                });
                player.yaw=startTurn.eulerAngles.y;
                StartCoroutine(BurstLungSpiders());
                yield return BreakLungSilk(wrap);
            }finally{
                if(tauntTime>=0){
                    tauntTime=-1;
                    windowStance=null;
                    opening.Next();
                }
                filmLookUp=0;
                filmRig=null;
                LungTorchAim=null;
                beam.innerSpotAngle=inner;
                strand.Dispose();
                wrap.Dispose();
                Destroy(threads.gameObject);
                Destroy(silk);
            }
        }

        static readonly Vector3 lungFightEye=new(-11.72f,2.18f,11.72f);
        static readonly Vector3 lungFightAim=new(-13.93f,.77f,13.04f);

        // Independent of the escape input. Even a fast escape must leave all
        // five attackers scheduled and keep the room reward locked.
        IEnumerator BurstLungSpiders(){
            const int count=5;
            lungSpiders=new FluoroSpider[count];
            var landings=new Vector3[count];
            var model=Resources.Load<GameObject>("Spiderling");
            var chest=lungRest+lungFlat*Vector3.up*.98f+Vector3.up*.16f;
            // Scatter within a short hop of the cocoon. No player-relative landing slots.
            float spin=Random.Range(0,2*PI);
            for(int i=0;i<count;i++){
                float a=spin+2.4f*i+Random.Range(-.22f,.22f);
                var dir=new Vector3(Cos(a),0,Sin(a));
                float distance=Random.Range(.51f,1.04f);
                var start=new Vector3(chest.x,.025f,chest.z);
                if(Physics.CapsuleCast(start+Vector3.up*.28f,start+Vector3.up*.50f,FluoroSpider.LungRadius,
                    dir,out var hit,distance,1,QueryTriggerInteraction.Ignore))distance=Max(.03f,hit.distance-.04f);
                landings[i]=start+dir*distance;
                var go=Instantiate(model,pulmonary.transform,false);
                go.transform.position=chest;
                lungSpiders[i]=go.AddComponent<FluoroSpider>();
                lungSpiders[i].Bind(this,i,true);
                go.SetActive(false);
            }
            var scale=lungPatient.localScale;
            yield return Shot(.8f,u=>{
                float swell=Soft((u-.59f)/.41f);
                lungPatient.localScale=Vector3.Scale(scale,new(1+.17f*swell,1,1+.42f*swell));
                lungPatient.position=lungRest+Vector3.up*swell*(.084f+.026f*Sin(u*53));
            });
            lungPatient.gameObject.SetActive(false);
            FilmSound("WardAudio/SpiderHatch",.65f);
            FilmSound("WardAudio/SpiderImpact",.48f);
            var silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            var anchor=new GameObject("Torn cocoon");
            anchor.transform.SetParent(pulmonary.transform,false);
            var strand=new SilkLayer(anchor.transform,silk,"Shreds");
            try{
                int airborneStart=0;
                yield return Shot(.92f,u=>{
                    float t=u*.92f;
                    strand.Begin();
                    for(int j=0;j<86;j++){
                        float a=j*2.4f;
                        float fade=Clamp01(1-t/(.37f+.045f*(j%9)));
                        if(fade<=0)continue;
                        var v=new Vector3(Cos(a)*(1+j%4),1.4f+.48f*(j%7),Sin(a)*(1+j%4));
                        var p=chest+v*t-Vector3.up*(6*t*t);
                        if(p.y<.035f)continue;
                        bool blood=j%3!=0;
                        var color=blood?new Color(.48f,.005f,.01f,fade):new Color(.93f,.87f,.75f,fade);
                        strand.Thread(p,p-(v-Vector3.up*12*t)*((blood?.035f:.14f)*fade),
                            blood?0:.082f*fade,blood?.019f:.007f,color,4);
                    }
                    strand.Submit();
                    // Flight time increases with index. Let landed spiders run their own AI.
                    for(int i=airborneStart;i<count;i++){
                        var spider=lungSpiders[i];
                        if(!spider)continue;
                        float flight=.42f+.059f*i;
                        float age=t-.024f*i;
                        if(age<0)continue;
                        float f=Clamp01(age/flight);
                        if(!spider.gameObject.activeSelf)spider.gameObject.SetActive(true);
                        var spot=landings[i];
                        var p=Vector3.Lerp(chest,spot,f)+Vector3.up*(6.8f*age*Max(0,flight-age));
                        var leap=Quaternion.LookRotation(Vector3.ProjectOnPlane(spot-chest,Vector3.up));
                        spider.transform.SetPositionAndRotation(p,leap*Quaternion.Euler(-38*Sin(2*PI*f),0,16*Sin(PI*f+i)*(1-f)));
                        spider.Lower(Time.deltaTime,f);
                        if(f<1)continue;
                        airborneStart=i+1;
                        if(i%2==0)FilmSound("WardAudio/SpiderLand",.23f);
                        spider.Land(lungSpiders);
                    }
                });
            }finally{
                strand.Dispose();
                Destroy(anchor);
                Destroy(silk);
            }
        }

        IEnumerator BreakLungSilk(SilkLayer wrap){
            var body=player.transform;
            var face=body.rotation;
            lungClicks=0;
            lungPull=0;
            lungBound=true;
            float time=0;
            while(player.hp>0&&lungClicks<lungTaps){
                time+=Time.deltaTime;
                lungPull=MoveTowards(lungPull,0,6*Time.deltaTime);
                if(ReadControls&&lungClicks<lungTaps&&Mouse.current?.leftButton.wasPressedThisFrame==true){
                    lungClicks++;
                    lungPull=1;
                    player.Timed("Hit",.28f,.045f);
                }
                float pull=(lungClicks%2==0?1:-1)*lungPull;
                body.rotation=face*Quaternion.Euler(5*lungPull,12*pull,6*pull+2*Sin(15*time));
                SpiderNest.DrawWrap(wrap,body,1,.4f*lungClicks/lungTaps+lungPull*.42f);
                FilmShot(lungFightEye,lungFightAim,68,.58f*lungPull+.93f*Clamp01(1-Abs(time-.84f)/.15f));
                yield return null;
            }
            body.rotation=face;
            lungBound=false;
            if(player.hp<=0)yield break;
            FilmSound("WardAudio/SpiderCrack",.47f);
            yield return Shot(.15f,u=>SpiderNest.DrawWrap(wrap,body,1,2*u));
        }
    }

    public partial class HororaPlayer {
        // Called after SupportTorch, so the lens and the spot agree even in a reverse shot.
        void AimLungTorch(Vector3 focus){
            var barrel=torchAim.position-torchLens.position;
            var tilt=Quaternion.FromToRotation(barrel,focus-torchLens.position);
            leftElbow.rotation=Quaternion.Slerp(Quaternion.identity,tilt,.72f)*leftElbow.rotation;
            barrel=torchAim.position-torchLens.position;
            leftPalm.rotation=Quaternion.FromToRotation(barrel,focus-torchLens.position)*leftPalm.rotation;
            var ray=focus-torchLens.position;
            flashlight.transform.SetPositionAndRotation(torchLens.position,Quaternion.LookRotation(ray));
            flashlight.spotAngle=62;
            flashlight.innerSpotAngle=24;
            flashlight.intensity=10.5f;
        }
    }
}

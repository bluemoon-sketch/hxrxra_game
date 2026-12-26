using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string bloodDrawKeyName="채혈실 열쇠";
        const int lungTaps=10;
        Transform lungBooth,lungHinge,lungPanel,lungPatient,bloodDrawDrop;
        FluoroSpider[] lungSpiders;
        bool lungBound;
        internal bool LungBound=>lungBound&&!ending;
        int lungClicks;
        float lungPull;
        // The cocoon's pivot is at its feet. Drop face first away from the booth.
        static readonly Vector3 lungRest=new(-14.82f,.185f,14.79f);
        static readonly Quaternion lungFlat=Quaternion.Euler(0,153,0)*Quaternion.Euler(90,0,0);

        void PrepareLungBooth(){
            var room=pulmonary.transform;
            lungBooth=room.Find("Lung volumes and diffusion/LungBooth");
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
            lungPatient.gameObject.SetActive(progress.lungCleared);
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

        void CheckLungRoom(){
            if(!lungBooth||progress.lungCleared||player.hp<=0||player.Busy||EatingCheese||Hidden)return;
            if(lungSpiders!=null){
                foreach(var spider in lungSpiders)if(spider&&!spider.Dead)return;
                lungSpiders=null;
                progress.lungCleared=true;
                bloodDrawDrop.gameObject.SetActive(true);
                MarkProgressChanged();
                opening.Begin(player,ArrivalDialogue.Scene.LungVictory);
                return;
            }
            var p=player.transform.position;
            if(!progress.lungHeard&&p.x< -8.31f&&p.z>10.1f&&p.z<16.4f)
                StartCoroutine(LungScene(false));
        }

        void FindLungBooth(){
            if(level!=1||!lungPanel||!progress.lungHeard||progress.lungCleared||lungSpiders!=null)return;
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
                    yield return ReleasePatient();
                    yield return LungAmbush();
                }else yield return HearBooth();
            }finally{
                lungBound=false;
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
            var rest=lungBooth.rotation;
            var aim=lungBooth.TransformPoint(0,1.02f,.43f);
            var eye=lungBooth.TransformPoint(-.46f,1.48f,3.06f);
            player.SetPlayerVisible(false);
            FilmShot(eye,aim,48);
            FilmSound("Foley/LungCabinetRattle",.50f);
            float Pulse(float t)=>t<0?0:Sin(41*t)*Exp(-8*t);
            bool spoke=false;
            float returnAt=float.PositiveInfinity;
            for(float t=0;t<returnAt;t+=Time.deltaTime){
                if(!spoke&&t>=.5f){
                    spoke=true;
                    opening.Begin(player,ArrivalDialogue.Scene.LungKnocks);
                    player.SetPlayerVisible(false);
                }
                if(spoke&&!opening.BlocksInput&&float.IsInfinity(returnAt))returnAt=t+.5f;
                float kick=Pulse(t-.05f)+.87f*Pulse(t-.56f)+1.33f*Pulse(t-.99f);
                lungBooth.rotation=rest*Quaternion.Euler(.86f*kick,.52f*kick,1.5f*kick);
                SwingBooth(.045f*Abs(kick));
                FilmShot(eye,aim,48-5*Soft(t/1.35f),.37f*kick);
                yield return null;
            }
            lungBooth.rotation=rest;
            SwingBooth(0);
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
            const float kick=.77f,rebound=kick+.25f,impact=rebound+.60f,settle=impact+.46f;
            bool strike=false,step=false,slam=false;
            yield return Shot(settle,u=>{
                float t=u*settle;
                float catchWeight=Soft(t/.23f);
                float shove=1-Pow(1-Clamp01((t-kick)/.25f),2);
                float fall=Clamp01((t-rebound)/(impact-rebound));
                float bounce=Sin(PI*Clamp01((t-impact)/.19f));
                float jolt=Sin(PI*Clamp01((t-kick)/.16f));
                lungBrace=catchWeight*(1-Soft((t-impact)/.43f));
                lungKnee=Soft((t-.51f)/.29f)*(1-Soft((t-kick-.08f)/.28f));
                lungPush=shove*(1-Soft((t-rebound)/.38f));
                yelpScale=Soft((t-.13f)/.07f)*(1+.18f*Sin(PI*Soft((t-.13f)/.23f)))*(1-Soft((t-.88f)/.17f));
                if(!strike&&t>=kick){
                    strike=true;
                    FilmSound("Foley/KickHitA",.56f);
                }
                if(!step&&t>=kick+.27f){
                    step=true;
                    player.UpdateGait(1.78f,false,true);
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

                var position=Vector3.Lerp(stand,brace,catchWeight);
                float stagger=.18f*Soft((t-kick)/.36f)+.48f*Soft((t-kick-.25f)/.52f)+.34f*Soft((t-kick-.63f)/.58f);
                body.position=Vector3.Lerp(position,back,stagger);
                var mid=Vector3.Lerp(feet+rotation*Vector3.up*1.03f,body.position+Vector3.up*1.02f,.52f);
                var eye=Vector3.Lerp(side,new(-11.74f,2.06f,12.49f),Soft((t-kick)/1.26f));
                // Clear the spirometry monitor on the way out to the wide shot.
                eye.y+=.82f*Sin(PI*Soft((t-kick)/1.03f));
                var look=Vector3.Lerp(mid,back+Vector3.up*.96f,Soft((t-impact)/.46f));
                FilmShot(eye,look,56+9*shove+5*fall,1.6f*jolt+.95f*bounce);
            });
            player.Animate("Idle",.09f);
            player.yaw=facing.eulerAngles.y;
            player.pitch=23;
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
            // The first drop detaches half a second after Horora catches her footing.
            const float delay=.5f,fall=.72f,duration=delay+fall+1.49f;
            try{
                for(int i=0;i<drops.Length;i++)drops[i]=new SpiderAcid(pulmonary.transform);
                int impacts=0;
                yield return Shot(duration,u=>{
                    float t=duration*u;
                    for(int i=0;i<drops.Length;i++){
                        var tile=contact+new Vector3(.125f*i,0,i==1?.17f:-.05f*i);
                        float elapsed=t-delay-.29f*i;
                        if(elapsed<0)continue;
                        drops[i].Drip(tile+Vector3.up*3.32f,tile,elapsed,fall);
                        if(elapsed>=fall&&impacts==i){
                            cues.PlayOneShot(hiss,i==0?.67f:.31f);
                            impacts++;
                        }
                    }
                    if(t<delay){
                        FilmShot(new(-11.74f,2.06f,12.49f),back+Vector3.up*.96f,70);
                        return;
                    }
                    float tilt=Soft((t-delay-.35f)/.45f);
                    var target=contact+Vector3.up*Lerp(1.58f,.10f,tilt)+Vector3.right*.11f*tilt;
                    FilmShot(eye+Vector3.up*.85f*(1-tilt),target,65-12*tilt);
                });
            }finally{
                foreach(var drop in drops)drop?.Dispose();
            }
        }

        IEnumerator LungAmbush(){
            var room=pulmonary.transform;
            var body=player.transform;
            var target=body.position+Vector3.up*.94f;
            var origin=new Vector3(-14.55f,3.65f,14.32f);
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
                    var eye=new Vector3(-12.02f,1.15f,11.75f);
                    var overhead=new GameObject("Ceiling hiss");
                    overhead.transform.SetParent(threads,false);
                    overhead.transform.position=origin;
                    var source=overhead.AddGameAudio();
                    source.spatialBlend=1;
                    source.minDistance=3.5f;
                    source.dopplerLevel=0;
                    source.PlayOneShot(Resources.Load<AudioClip>("WardAudio/SpiderAlert"),.54f);
                    const float spitAt=.82f,hitAt=spitAt+.26f,boundAt=hitAt+.36f,goneAt=boundAt+.5f;
                    bool spit=false,hit=false;
                    yield return Shot(goneAt,u=>{
                        float t=u*goneAt;
                        float lookUp=Soft((t-.055f)/.34f);
                        float up=Soft((t-boundAt)/.5f);
                        float rush=Clamp01((t-spitAt)/(hitAt-spitAt));
                        float jerk=Sin(PI*Clamp01((t-.66f)/.32f));
                        filmLookUp=lookUp*(1-Soft((t-hitAt)/.24f));
                        var center=origin+Vector3.up*(-.63f+2.25f*up-.13f*jerk);
                        var turn=face*Quaternion.Euler(0,0,176+6*Sin(8*t));
                        rig.root.SetPositionAndRotation(center-turn*Vector3.up*.85f,turn);
                        rig.gaze=target;
                        rig.stare=1;
                        rig.roll=21*Sin(t*6);
                        rig.gape=rig.snap=Soft((t-.4f)/.36f)*(1-Soft((t-hitAt)/.34f));
                        strand.Begin();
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
                        var look=Vector3.Lerp(body.position+Vector3.up*1.25f,origin-Vector3.up*.87f,lookUp);
                        var at=Vector3.Lerp(new(-11.74f,2.06f,12.49f),eye,lookUp);
                        at=Vector3.Lerp(at,new(-11.76f,1.60f,12.08f),track);
                        FilmShot(at,Vector3.Lerp(look,target+Vector3.up*.59f,track),
                            Lerp(73,44,lookUp)+24*track+9*Sin(PI*track),jerk*.67f);
                    });
                    filmRig=null;
                }
                player.Animate("Idle",.13f);
                StartCoroutine(DropLungSpiders());
                yield return BreakLungSilk(wrap);
            }finally{
                filmLookUp=0;
                filmRig=null;
                strand.Dispose();
                wrap.Dispose();
                Destroy(threads.gameObject);
                Destroy(silk);
            }
        }

        // Independent of the escape input. Even a fast escape must leave all
        // five attackers scheduled and keep the room reward locked.
        IEnumerator DropLungSpiders(){
            var spots=new Vector3[]{
                new(-14.78f,.025f,13.08f),new(-13.63f,.025f,13.85f),new(-12.20f,.025f,12.19f),
                new(-14.80f,.025f,12.09f),new(-13.14f,.025f,11.35f)
            };
            lungSpiders=new FluoroSpider[spots.Length];
            var model=Resources.Load<GameObject>("Spiderling");
            var body=player.transform;
            for(int i=0;i<spots.Length;i++){
                var go=Instantiate(model,pulmonary.transform,false);
                go.transform.SetPositionAndRotation(spots[i]+Vector3.up*3.89f,Quaternion.LookRotation(body.position-spots[i]));
                lungSpiders[i]=go.AddComponent<FluoroSpider>();
                lungSpiders[i].Bind(this,i,true);
                go.SetActive(false);
            }
            yield return new WaitForSeconds(1);
            var silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            var anchor=new GameObject("Spiderling descent");
            anchor.transform.SetParent(pulmonary.transform,false);
            var strand=new SilkLayer(anchor.transform,silk,"Drop");
            try{
                for(int i=0;i<spots.Length&&player.hp>0;i++){
                    var spider=lungSpiders[i];
                    spider.gameObject.SetActive(true);
                    FilmSound("WardAudio/SpiderDrop",.30f);
                    var spot=spots[i];
                    yield return Shot(.46f,u=>{
                        spider.transform.position=spot+Vector3.up*(3.89f*(1-u*u));
                        spider.Lower(Time.deltaTime,u);
                        strand.Begin();
                        if(u<1)strand.Thread(spot+Vector3.up*3.62f,spider.transform.position,0,.005f,Color.white);
                        strand.Submit();
                    });
                    FilmSound("WardAudio/SpiderLand",.23f);
                    spider.Engage(lungSpiders[(i+1)%spots.Length]);
                }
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
                var eye=Vector3.Lerp(new(-11.76f,1.60f,12.08f),new(-11.34f,2.38f,11.42f),Soft(time/1.25f));
                FilmShot(eye,body.position+Vector3.up*(.82f+.72f*(1-Soft(time/1.1f))),68,.58f*lungPull);
                yield return null;
            }
            body.rotation=face;
            lungBound=false;
            if(player.hp<=0)yield break;
            FilmSound("WardAudio/SpiderCrack",.47f);
            yield return Shot(.15f,u=>SpiderNest.DrawWrap(wrap,body,1,2*u));
        }
    }
}

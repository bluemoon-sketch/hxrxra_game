using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum FilmStage { Fresh, Sheltered, Broken }
        const string filmKey=checkpoint+".filmDoor";
        FilmStage filmProgress;
        HospitalDoor filmDoor;
        Transform brace;
        BreachedDoor filmDebris;
        FluoroSpider filmLeft,filmRight,filmPatient;
        float braceReach;
        Vector3 braceGrip;
        bool broodLanded;
        internal bool WaitAtFilmDoor=>filmDoor&&filmDoor.Braced;
        bool FilmFight=>WaitAtFilmDoor&&records.Contains(RecordId.RoomOrder);
        static readonly Vector3 filmSill=new(-8.5f,.02f,17.9f);
        static readonly Vector3 braceFoot=new(-9.68f,.036f,16.75f);
        static readonly Vector3 braceRest=new(-9.49f,1.333f,16.68f);
        static readonly Vector3 wedgeFoot=new(-9.25f,.05f,17.78f);
        static readonly Vector3 wedgeTop=new(-8.57f,1.17f,17.78f);
        static float EaseFilm(float u)=>SmoothStep(0,1,u);
        void PrepareFilmRoom(Transform room){
            filmDoor=ClinicDoor(-8.5f,17.9f);
            brace=Instantiate(Resources.Load<GameObject>("Dispensary/PlankA"),room,false).transform;
            brace.name="Fluoroscopy - door brace";
            var wood=brace.GetComponentInChildren<MeshRenderer>();
            var size=wood.bounds.size;
            brace.localScale=new Vector3((wedgeTop-wedgeFoot).magnitude/size.x,.092f/size.y,.088f/size.z);
            SetBrace(braceFoot,braceRest);
            if(filmProgress==FilmStage.Broken)BreakFilmDoor();
        }
        void SetBrace(Vector3 foot,Vector3 end){
            var dir=(end-foot).normalized;
            brace.SetPositionAndRotation((foot+end)*.5f,Quaternion.LookRotation(Vector3.Cross(dir,Vector3.forward),Vector3.forward));
            braceGrip=Vector3.Lerp(foot,end,.78f)-Vector3.right*.07f;
        }
        void BraceHand(){
            var goal=Vector3.Lerp(hand.position,braceGrip,braceReach);
            var axis=(index.position+little.position)*.5f-hand.position;
            var normal=Vector3.Cross(axis,index.position-little.position);
            var turn=Quaternion.LookRotation(player.transform.forward,Vector3.up)*
                Quaternion.Inverse(Quaternion.LookRotation(normal,axis))*hand.rotation;
            PoseRightArm(goal,Quaternion.Slerp(hand.rotation,turn,braceReach),player.transform.right-Vector3.up);
            EaseRightWrist();
        }
        void FilmProgress(FilmStage next){
            filmProgress=next;
            if(!ReadControls)return;
            PlayerPrefs.SetInt(filmKey,(int)next);
            if(next==FilmStage.Broken)PlayerPrefs.SetInt(roomMarksKey,knownRoomMarks);
            PlayerPrefs.Save();
        }
        void CheckFilmRoom(){
            if(!filmDoor||!internist||filmProgress==FilmStage.Broken||player.hp<=0||
                Hidden||BlockInput||Time.deltaTime<=0)return;
            var p=player.transform.position;
            if(p.x>=-8.78f||p.x<=-16||p.z<=16.5f||p.z>=22)return;
            if(!WaitAtFilmDoor){
                if(!filmDoor.Open||filmDoor.OpeningByMonster||player.Busy||EatingCheese)return;
                StartCoroutine(FilmScene(BraceFilmDoor()));
            }else if(FilmFight&&!player.Busy&&!EatingCheese){
                if(!broodLanded)StartCoroutine(FilmScene(SpiderDrop(false)));
                else if(!filmLeft&&!filmRight&&!filmPatient)StartCoroutine(FilmScene(SpiderDrop(true)));
                else if(filmPatient&&filmPatient.ReadyToFlee)StartCoroutine(FilmScene(SmashFilmDoor()));
            }
        }
        IEnumerator FilmScene(IEnumerator action){
            InSequence=true;
            var cam=player.view;
            float lens=cam.fieldOfView;
            var beam=player.flashlight;
            var power=beam.intensity;
            var angle=beam.spotAngle;
            bool lit=player.lightOn;
            try{
                player.PrepareForBite();
                player.SetCrouch(false);
                player.SetPlayerVisible(true);
                player.lightOn=beam.enabled=true;
                RoomLighting(DarkRoom.Fluoroscopy);
                beam.spotAngle=96;
                beam.intensity=4.7f;
                yield return action;
            }finally{
                pushPose=null;
                braceReach=0;
                if(player&&cam){
                    cam.fieldOfView=lens;
                    player.lightOn=beam.enabled=lit;
                    beam.intensity=power;
                    beam.spotAngle=angle;
                    player.ShowEquipment(true);
                    player.SetPlayerVisible(true);
                    player.Animate("Idle",.09f);
                    player.PlaceCamera(1);
                    RoomLighting(DarkRoom.Fluoroscopy);
                }
                InSequence=false;
                resumeFrame=Time.frameCount;
            }
        }
        void FilmShot(Vector3 eye,Vector3 look,float fov,float jolt=0){
            var aim=Quaternion.LookRotation(look-eye);
            var cam=player.view;
            cam.fieldOfView=fov;
            cam.transform.SetPositionAndRotation(eye,aim*Quaternion.Euler(
                jolt*Sin(Time.time*81),jolt*Cos(Time.time*111),jolt*Sin(Time.time*53)));
            player.flashlight.transform.SetPositionAndRotation(eye,aim);
        }
        void FilmSound(string key,float gain)=>cues.PlayOneShot(Resources.Load<AudioClip>(key),gain);
        IEnumerator BraceFilmDoor(){
            var body=player.transform;
            var doctor=internist.transform;
            var start=body.position;
            var turn=body.rotation;
            var stand=filmSill-Vector3.right*.63f;
            stand.y=start.y;
            var meeting=filmSill+Vector3.right*.45f;
            var outside=filmSill+Vector3.right*1.65f;
            var forward=Quaternion.LookRotation(Vector3.right);
            var side=filmDoor.Side;
            watcherAwake=true;
            if(filmProgress==FilmStage.Fresh){
                var approach=meeting+Vector3.right*.79f;
                internist.StageAtDoor(approach);
                player.Animate("Walk",.07f);
                FilmSound("Foley/WatcherStepA",.46f);
                yield return Shot(.43f,u=>{
                    body.SetPositionAndRotation(Vector3.Lerp(start,stand,EaseFilm(u)),Quaternion.Slerp(turn,forward,EaseFilm(u)));
                    internist.ApproachBrace(Vector3.Lerp(approach,meeting,u),u);
                    FilmShot(new(-10.17f,1.53f,18.48f),meeting+Vector3.up*1.4f,58-9*u);
                });
                player.Animate("Idle",.04f);
                internist.StageAtDoor(meeting);
                pushReach=1.08f;
                pushPose=new HororaTumble(player);
                bool hit=false;
                yield return Shot(.63f,u=>{
                    pushTime=u*.63f;
                    float shove=Clamp01((pushTime-.21f)/.32f);
                    if(!hit&&pushTime>=.21f){hit=true;FilmSound("Foley/PunchHitA",.43f);}
                    doctor.position=Vector3.Lerp(meeting,outside,1-Pow(1-shove,2));
                    doctor.rotation=Quaternion.LookRotation(Vector3.left)*Quaternion.Euler(-13*Sin(shove*PI),0,3*Sin(shove*PI));
                    FilmShot(new(-9.35f,1.39f,17.17f),new(-8.48f,1.28f,17.9f),68,1.55f*Sin(PI*shove));
                });
                pushPose=null;
                internist.StageAtDoor(outside);
                player.Animate("Interact",.06f);
                var back=stand-Vector3.right*.68f;
                yield return Shot(.44f,u=>{
                    body.position=Vector3.Lerp(stand,back,EaseFilm(u));
                    filmDoor.Swing(1-u,side);
                    FilmShot(new(-10.48f,1.46f,18.85f),new(-8.56f,1.15f,17.75f),54);
                });
                FilmSound("Foley/PharmacySlam",.36f);
                player.Animate("Walk",.07f);
                var pickup=new Vector3(-9.86f,start.y,17.19f);
                var bend=Quaternion.LookRotation(new Vector3(.29f,0,-.52f));
                yield return Shot(.49f,u=>{
                    body.SetPositionAndRotation(Vector3.Lerp(back,pickup,u),Quaternion.Slerp(forward,bend,EaseFilm(u)));
                    braceReach=EaseFilm((u-.41f)/.59f);
                    FilmShot(new(-8.87f,1.23f,18.53f),Vector3.Lerp(new(-9.46f,1.18f,17.42f),braceGrip,u),52);
                });
                player.Animate("Interact",.06f);
                FilmSound("Foley/PryPlankA",.16f);
                var set=new Vector3(-9.17f,start.y,18.05f);
                yield return Shot(.88f,u=>{
                    float v=EaseFilm(u);
                    body.SetPositionAndRotation(Vector3.Lerp(pickup,set,v),Quaternion.Slerp(bend,forward,v));
                    var lift=Vector3.up*(.17f*Sin(PI*u));
                    var foot=Vector3.Lerp(braceFoot,wedgeFoot,v)+lift;
                    var top=Vector3.Lerp(braceRest,wedgeTop,v)+lift;
                    SetBrace(foot,foot+(top-foot).normalized*(wedgeTop-wedgeFoot).magnitude);
                    FilmShot(new(-10.07f,1.32f,16.86f),Vector3.Lerp(new(-9.53f,.98f,16.98f),wedgeTop,v),59-14*v);
                });
                FilmSound("Foley/WallHitB",.29f);
                player.Animate("Idle",.08f);
                yield return Shot(.38f,u=>{
                    braceReach=1-EaseFilm(u);
                    body.position=Vector3.Lerp(set,back+Vector3.forward*.36f,EaseFilm(u));
                    FilmShot(new(-10.07f,1.32f,16.86f),wedgeTop,45+10*u);
                });
                FilmSound("Foley/PharmacyKnocks",.48f);
                yield return Shot(2.13f,u=>{
                    float t=2.13f*u;
                    float Pulse(float onset)=>t<onset?0:Exp(-16*(t-onset))*Sin(80*(t-onset));
                    float kick=Pulse(.04f)+Pulse(.32f)+Pulse(.91f)+Pulse(1.19f);
                    filmDoor.Swing(.102f*Abs(kick),1);
                    SetBrace(wedgeFoot,wedgeTop-Vector3.right*.02f*kick);
                    FilmShot(new(-10.21f,1.26f,17.41f),new(-8.54f,1.07f,17.87f),54-5*u,.73f*kick);
                });
            }else{
                body.SetPositionAndRotation(stand-Vector3.right*.65f,forward);
                internist.StageAtDoor(outside);
            }
            filmDoor.Swing(0,1);
            filmDoor.Braced=true;
            SetBrace(wedgeFoot,wedgeTop);
            FilmProgress(FilmStage.Sheltered);
            player.yaw=90;
            player.pitch=8;
        }

        IEnumerator SpiderDrop(bool adult){
            var web=new GameObject("Droplines").transform;
            web.SetParent(fluoroscopy.transform,false);
            var thread=new Material(Resources.Load<Shader>("SpiderSilk"));
            var strands=new SilkLayer(web,thread,"Silk");
            var model=adult?Resources.Load<UpperWardRoster>("UpperWardRoster").spider:Resources.Load<GameObject>("Spiderling");
            Vector3 first=new(-12.02f,.025f,18.15f),second=new(-10.02f,.025f,19.25f);
            var body=player.transform;
            if(adult){
                first=new Vector3(-10.71f,.026f,18.52f);
                if((first-body.position).sqrMagnitude<1.9f)first=new Vector3(-12.45f,.026f,18.35f);
                second=first;
            }
            var center=(first+second)*.5f;
            var eye=new Vector3(-14.22f,1.23f,19.04f);
            var start=body.rotation;
            var face=Quaternion.LookRotation(Vector3.ProjectOnPlane(center-body.position,Vector3.up));
            var cam=player.view;
            var prior=cam.transform.position;
            var aim=cam.transform.rotation;
            var high=center+Vector3.up*3.29f;
            var top=eye+Vector3.up*.35f;
            var upView=Quaternion.LookRotation(high-top);
            try{
                player.flashlight.intensity=8.5f;
                FilmSound(adult?"WardAudio/SpiderRoar":"WardAudio/SpiderPrime",.39f);
                player.SetPlayerVisible(false);
                yield return Shot(.54f,u=>{
                    body.rotation=Quaternion.Slerp(start,face,EaseFilm(u));
                    var at=Vector3.Lerp(prior,top,EaseFilm(u));
                    var turn=Quaternion.Slerp(aim,upView,EaseFilm(u));
                    FilmShot(at,at+turn*Vector3.forward,Lerp(60,48,EaseFilm(u)));
                });
                FluoroSpider Spawn(int index,Vector3 point){
                    var go=Instantiate(model,fluoroscopy.transform,false);
                    go.name=adult?"Film room - patient":"Film room - spider "+index;
                    go.transform.position=point+Vector3.up*3.48f;
                    go.transform.rotation=Quaternion.LookRotation((body.position-point).normalized);
                    var spider=go.AddComponent<FluoroSpider>();
                    spider.Bind(this,adult,index);
                    return spider;
                }
                var a=Spawn(0,first);
                var b=adult?null:Spawn(1,second);
                if(adult)filmPatient=a;
                else{filmLeft=a;filmRight=b;}
                FilmSound("WardAudio/SpiderDrop",.44f);
                float impact=-1;
                bool left=false,right=false;
                yield return Shot(adult?1.91f:2.42f,u=>{
                    float t=u*(adult?1.91f:2.42f);
                    strands.Begin();
                    void Fall(FluoroSpider actor,Vector3 floor,float delay,ref bool landed){
                        float v=Clamp01((t-delay)/(adult?1.18f:1.54f));
                        float down=SmoothStep(0,.34f,v/.32f)+.66f*Pow(Clamp01((v-.32f)/.68f),2);
                        float h=(adult?3.48f:3.32f)*(1-down);
                        var swing=new Vector3(0,0,Sin(t*5+delay*7)*.126f*(1-v));
                        actor.transform.position=floor+Vector3.up*h+swing;
                        actor.Lower(Time.deltaTime,v);
                        var anchor=floor+Vector3.up*3.624f;
                        var attach=actor.transform.position+Vector3.up*(adult?1.22f:.41f);
                        float alpha=1-EaseFilm((v-.9f)/.1f);
                        for(int j=-1;j<=1;j++)
                            strands.Line(anchor+Vector3.right*(j*.061f),attach+Vector3.right*(j*.016f),
                                j==0?.008f:.003f,new Color(.82f,.88f,.93f,alpha));
                        if(!landed&&v>=1){
                            landed=true;
                            impact=t;
                            FilmSound("WardAudio/SpiderLand",adult?.49f:.32f);
                        }
                    }
                    Fall(a,first,0,ref left);
                    if(b)Fall(b,second,.32f,ref right);
                    strands.Submit();
                    var track=b?(a.transform.position+b.transform.position)*.5f:a.transform.position;
                    track.y=Min(3.19f,track.y+(adult?.91f:.39f));
                    float kick=impact<0?0:Exp(-13*(t-impact));
                    FilmShot(Vector3.Lerp(top,eye,EaseFilm(u)),track,48+11*Sin(PI*u)-6*kick,1.27f*kick);
                });
                a.Engage(b);
                if(b)b.Engage(a);
                broodLanded=true;
                player.yaw=face.eulerAngles.y;
                player.pitch=adult?6:14;
            }finally{
                strands.Dispose();
                Destroy(thread);
                Destroy(web.gameObject);
            }
        }

        void BreakFilmDoor(){
            filmDoor.Braced=false;
            filmDebris??=new BreachedDoor(filmDoor);
            filmDebris.SetBroken(true);
            SetBrace(new(-7.88f,.051f,16.93f),new(-6.67f,.051f,17.42f));
        }
        IEnumerator SmashFilmDoor(){
            var actor=filmPatient.transform;
            var origin=actor.position;
            var heading=actor.rotation;
            var start=new Vector3(-11.42f,.026f,17.92f);
            var run=filmSill-start;
            var face=Quaternion.LookRotation(run);
            player.SetPlayerVisible(false);
            filmPatient.Play("HitHeavy",.56f);
            FilmSound("WardAudio/SpiderAlert",.41f);
            yield return Shot(.57f,u=>{
                actor.rotation=Quaternion.Slerp(heading,face,EaseFilm((u-.16f)/.84f));
                var eye=origin+new Vector3(1.92f,1.24f,.69f);
                if(Physics.Linecast(origin+Vector3.up,eye,out var wall,1,QueryTriggerInteraction.Ignore))
                    eye=wall.point+wall.normal*.14f;
                FilmShot(eye,origin+Vector3.up,58+6*u);
            });
            // Cut to the clear run between the gown rack and the screen.
            actor.SetPositionAndRotation(start,face);
            filmPatient.Play("Walk",.38f);
            internist.StageAtDoor(new Vector3(-7.33f,.02f,18.95f));
            FilmSound("WardAudio/SpiderAttackA",.39f);
            yield return Shot(.59f,u=>{
                actor.position=start+run*(.82f*u*u);
                FilmShot(new(-11.92f,1.39f,19.09f),new(-8.65f,1.14f,17.9f),55-9*u);
            });
            // This close-up is the last view of the crescent before the marked leaf falls.
            knownRoomMarks|=1<<7;
            BreakFilmDoor();
            FilmSound("Foley/WardenDoorBreak",.46f);
            var impact=actor.position;
            yield return Shot(1.41f,u=>{
                float t=1.41f*u;
                filmDebris.Pose(t);
                var point=filmSill+Vector3.right*1.65f;
                actor.position=Vector3.Lerp(impact,point,t/.42f)+Vector3.forward*(Max(0,t-.42f)*5);
                actor.rotation=Quaternion.Slerp(face,Quaternion.identity,EaseFilm((t-.23f)/.29f));
                float v=Clamp01(t/.58f);
                var mid=Vector3.Lerp((wedgeFoot+wedgeTop)*.5f,new(-7.30f,.051f,17.165f),v)+Vector3.up*(Sin(PI*v)*.68f);
                var axis=Quaternion.AngleAxis(360*v,Vector3.forward)*Vector3.Slerp((wedgeTop-wedgeFoot).normalized,
                    new Vector3(.926f,0,.375f),v)*((wedgeTop-wedgeFoot).magnitude*.5f);
                SetBrace(mid-axis,mid+axis);
                FilmShot(Vector3.Lerp(new(-11.92f,1.39f,19.09f),new(-9.93f,1.46f,17.75f),EaseFilm(u)),
                    filmSill+Vector3.up*1.21f,55-11*u,2.8f*Exp(-9*t));
            });
            Destroy(actor.gameObject);
            internist.StageAtDoor(new Vector3(-7.28f,.02f,17.68f));
            FilmSound("Foley/WatcherStepC",.39f);
            yield return Shot(1.35f,u=>{
                FilmShot(new(-9.93f,1.46f,17.75f),internist.Portrait.Center,44-20*EaseFilm(u));
            });
            FilmProgress(FilmStage.Broken);
            var look=Quaternion.LookRotation(Vector3.ProjectOnPlane(filmSill-player.transform.position,Vector3.up));
            player.transform.rotation=look;
            player.yaw=look.eulerAngles.y;
            player.pitch=3;
        }
    }
}

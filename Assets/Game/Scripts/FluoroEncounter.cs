using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum FilmStage { Fresh, Sheltered, Broken }
        FilmStage filmProgress;
        HospitalDoor filmDoor;
        Transform filmMoon,brace;
        BreachedDoor filmDebris;
        FluoroSpider filmLeft,filmRight;
        float braceReach;
        Vector3 braceGrip;
        WindowStance braceStance;
        Quaternion[] openFingers;
        static readonly Vector3 filmStand=new(-9.81f,.025f,18.26f);
        static readonly Vector3 escapeDoctor=new(-7.88f,.02f,17.49f);
        bool broodLanded;
        float filmLookUp;
        internal bool WaitAtFilmDoor=>filmDoor&&filmDoor.Braced;
        bool FilmFight=>filmDoor&&filmDoor.Braced&&records.Contains(RecordId.RoomOrder);
        static readonly Vector3 filmSill=new(-8.5f,.02f,17.9f);
        static readonly Vector3 braceFoot=new(-9.68f,.036f,16.75f);
        static readonly Vector3 braceRest=new(-9.49f,1.333f,16.68f);
        static readonly Vector3 wedgeFoot=new(-9.25f,.05f,17.78f);
        static readonly Vector3 wedgeTop=new(-8.57f,1.17f,17.78f);
        static float EaseFilm(float u)=>SmoothStep(0,1,u);
        void PrepareFilmRoom(Transform room){
            filmDoor=ClinicDoor(-8.5f,17.9f);
            filmMoon=roomMarks.Find(entry=>entry.glyph==7).mark;
            brace=Instantiate(Resources.Load<GameObject>("Dispensary/PlankA"),room,false).transform;
            brace.name="Fluoroscopy - door brace";
            var wood=brace.GetComponentInChildren<MeshRenderer>();
            var size=wood.bounds.size;
            brace.localScale=new Vector3((wedgeTop-wedgeFoot).magnitude/size.x,.055f/size.y,.063f/size.z);
            SetBrace(braceFoot,braceRest);
            if(filmProgress==FilmStage.Broken)BreakFilmDoor();
        }
        void SetBrace(Vector3 foot,Vector3 end){
            var dir=(end-foot).normalized;
            brace.SetPositionAndRotation((foot+end)*.5f,Quaternion.LookRotation(Vector3.Cross(dir,Vector3.forward),Vector3.forward));
            braceGrip=Vector3.Lerp(foot,end,.80f);
        }
        void BraceHand(){
            // Match the palm to the wood, with the thumb on the opposite edge.
            float reach=EaseFilm(braceReach/.84f);
            float curl=EaseFilm((braceReach-.71f)/.29f);
            braceStance.Shift(0,.115f*reach,.10f*reach);
            var fingers=player.gripJoints;
            var open=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var grip=Quaternion.LookRotation(Quaternion.AngleAxis(13,brace.right)*brace.forward,brace.right);
            var goal=braceGrip-grip*new Vector3(-.036f,0,.063f);
            var turn=grip*Quaternion.Inverse(open)*hand.rotation;
            PoseRightArm(Vector3.Lerp(hand.position,goal,reach),Quaternion.Slerp(hand.rotation,turn,reach),
                new Vector3(-.8f,-1,-.45f));
            EaseRightWrist();
            for(int i=0;i<fingers.Length;i++){
                float bend=i>=8?.92f:i%2==0?.56f:.89f;
                fingers[i].localRotation=Quaternion.Slerp(openFingers[i],player.closedGrip[i],bend*curl);
            }
        }
        void FinishFilmFight(){
            filmProgress=FilmStage.Broken;
            if(!ReadControls)return;
            progress.filmDoor=(int)filmProgress;
            progress.roomMarks=knownRoomMarks;
            MarkProgressChanged();
        }
        // Stage him outside for the breach. Once control returns he can follow inside.
        void GuardFilmExit()=>internist.StageAtDoor(escapeDoctor);
        void CheckFilmRoom(){
            if(!filmDoor||!internist||filmProgress==FilmStage.Broken||player.hp<=0||
                Hidden||BlockInput||Time.deltaTime<=0)return;
            var p=player.transform.position;
            if(p.x>=-8.78f||p.x<=-16||p.z<=16.5f||p.z>=22)return;
            if(!filmDoor.Braced){
                if(!filmDoor.Open||filmDoor.OpeningByMonster||player.Busy||EatingCheese)return;
                StartCoroutine(FilmScene(BraceFilmDoor()));
            }else if(FilmFight&&!player.Busy&&!EatingCheese){
                if(!broodLanded)StartCoroutine(FilmScene(SpiderDrop(false)));
                else if(!filmLeft&&!filmRight)StartCoroutine(FilmScene(SpiderDrop(true)));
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
                braceStance=null;
                openFingers=null;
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
        void SecureFilmDoor(){
            filmDoor.Swing(0,1);
            filmDoor.Braced=true;
            SetBrace(wedgeFoot,wedgeTop);
            internist.StageAtDoor(filmSill+Vector3.right*1.65f);
        }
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
                braceStance=new WindowStance(player);
                openFingers=System.Array.ConvertAll(player.gripJoints,b=>b.localRotation);
                var pickup=new Vector3(-9.74f,start.y,17.04f);
                var bend=Quaternion.LookRotation(new Vector3(.29f,0,-.52f));
                yield return Shot(.49f,u=>{
                    body.SetPositionAndRotation(Vector3.Lerp(back,pickup,u),Quaternion.Slerp(forward,bend,EaseFilm(u)));
                    braceReach=EaseFilm((u-.41f)/.59f);
                    FilmShot(new(-8.87f,1.23f,18.53f),Vector3.Lerp(new(-9.46f,1.18f,17.42f),braceGrip,u),52);
                });
                player.Animate("Interact",.06f);
                yield return Shot(.13f,u=>FilmShot(new(-10.07f,1.32f,16.86f),braceGrip,59));
                FilmSound("Foley/PryPlankA",.16f);
                var set=new Vector3(-9.09f,start.y,17.99f);
                yield return Shot(.88f,u=>{
                    float v=EaseFilm(u);
                    body.SetPositionAndRotation(Vector3.Lerp(pickup,set,v),Quaternion.Slerp(bend,forward,v));
                    var lift=Vector3.up*(.17f*Sin(PI*u));
                    var foot=Vector3.Lerp(braceFoot,wedgeFoot,v)+lift;
                    var top=Vector3.Lerp(braceRest,wedgeTop,v)+lift;
                    SetBrace(foot,foot+(top-foot).normalized*(wedgeTop-wedgeFoot).magnitude);
                    FilmShot(new(-10.07f,1.32f,16.86f),Vector3.Lerp(new(-9.53f,.98f,16.98f),wedgeTop,v),59-14*v);
                });
                SecureFilmDoor();
                filmProgress=FilmStage.Sheltered;
                SaveEntry(Checkpoint.Film);
                FilmSound("Foley/WallHitB",.29f);
                player.Animate("Idle",.08f);
                yield return Shot(.38f,u=>{
                    braceReach=1-EaseFilm(u);
                    body.position=Vector3.Lerp(set,filmStand,EaseFilm((u-.22f)/.78f));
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
                SecureFilmDoor();
            }
            filmDoor.Swing(0,1);
            SetBrace(wedgeFoot,wedgeTop);
            player.yaw=90;
            player.pitch=8;
        }

        IEnumerator FilmCeilingChips(Vector3 origin,Quaternion face){
            var hero=player.transform;
            var start=hero.rotation;
            var eye=new Vector3((hero.position.x+origin.x)*.5f,1.22f,16.86f);
            var look=(hero.position+origin)*.5f;
            var mesh=Resources.Load<GameObject>("PatientEscape/Splinter").GetComponentInChildren<MeshFilter>().sharedMesh;
            var tile=new Material(Resources.Load<Shader>("WardenTile")){enableInstancing=true};
            var rubble=new GameObject("Ceiling fragments");
            rubble.transform.SetParent(fluoroscopy.transform,true);
            var size=mesh.bounds.size;
            var chips=new Transform[36];
            float flight=Sqrt((origin.y-.04f)/4.905f);
            const float notice=.96f;
            void Fall(float t){
                float turn=EaseFilm((t-.24f)/.57f);
                hero.rotation=Quaternion.Slerp(start,face,turn);
                filmLookUp=EaseFilm((t-.65f)/.46f);
                FilmShot(eye,look,80-9*turn);
                for(int i=0;i<chips.Length;i++){
                    // Two loose showers, then a short bounce on the tile.
                    float age=t-(i<12?.05f:.32f)-.024f*(i%12);
                    if(age<=0)continue;
                    var chip=chips[i];
                    if(age>=1.29f){chip.gameObject.SetActive(false);continue;}
                    if(!chip.gameObject.activeSelf)chip.gameObject.SetActive(true);
                    float angle=i*2.4f;
                    var dir=new Vector3(Cos(angle),0,Sin(angle));
                    float width=.026f+.012f*(i%7);
                    var scale=new Vector3(width/size.x,width*.4f/size.y,width*.73f/size.z);
                    float bounce=age-flight;
                    float h=bounce<0?origin.y-4.905f*age*age:.04f+4.905f*Max(0,bounce*(.23f-bounce));
                    var point=origin+dir*(.045f*(i%8)+Min(age,flight)*.36f);
                    point.y=h;
                    var spin=Quaternion.Euler(530*age,i*47,age*(330+i*13));
                    chip.localScale=scale*(1-EaseFilm((age-1.1f)/.19f));
                    chip.SetPositionAndRotation(point-spin*Vector3.Scale(mesh.bounds.center,chip.localScale),spin);
                }
            }
            try{
                for(int i=0;i<chips.Length;i++){
                    var chip=new GameObject("Chip");
                    chip.SetActive(false);
                    chip.transform.SetParent(rubble.transform,false);
                    chip.AddComponent<MeshFilter>().sharedMesh=mesh;
                    chip.AddComponent<MeshRenderer>().sharedMaterial=tile;
                    chips[i]=chip.transform;
                }
                FilmSound("Foley/CastTileBreak",.22f);
                yield return Shot(notice,u=>Fall(u*notice));
                yield return ChildReaction(null,.91f,u=>Fall(notice+u*.91f));
            }finally{
                filmLookUp=0;
                Destroy(rubble);
                Destroy(tile);
            }
        }

        IEnumerator SpiderDrop(bool adult){
            var web=new GameObject("Droplines").transform;
            web.SetParent(fluoroscopy.transform,false);
            var thread=new Material(Resources.Load<Shader>("SpiderSilk"));
            var strands=new SilkLayer(web,thread,"Silk");
            var model=Resources.Load<GameObject>("Spiderling");
            Vector3 first=new(-12.02f,.025f,18.15f),second=new(-10.02f,.025f,19.25f);
            var body=player.transform;

            var center=(first+second)*.5f;
            var eye=new Vector3(-14.22f,1.23f,19.04f);
            var facing=Vector3.ProjectOnPlane(center-body.position,Vector3.up);
            var face=facing.sqrMagnitude>.001f?Quaternion.LookRotation(facing):body.rotation;
            var cam=player.view;
            var high=center+Vector3.up*3.29f;
            var top=eye+Vector3.up*.35f;
            var upView=Quaternion.LookRotation(high-top);
            try{
                if(adult){
                    yield return FilmAmbush(strands);
                    yield break;
                }
                player.flashlight.intensity=8.5f;
                yield return FilmCeilingChips(new(-12.45f,3.58f,18.79f),face);
                var prior=cam.transform.position;
                var aim=cam.transform.rotation;
                float lens=cam.fieldOfView;
                FilmSound("WardAudio/SpiderPrime",.39f);
                player.SetPlayerVisible(false);
                yield return Shot(.54f,u=>{
                    var at=Vector3.Lerp(prior,top,EaseFilm(u));
                    var turn=Quaternion.Slerp(aim,upView,EaseFilm(u));
                    FilmShot(at,at+turn*Vector3.forward,Lerp(lens,48,EaseFilm(u)));
                });
                FluoroSpider Spawn(int index,Vector3 point){
                    var go=Instantiate(model,fluoroscopy.transform,false);
                    go.name="Film room - spider "+index;
                    go.transform.position=point+Vector3.up*3.48f;
                    var toward=Vector3.ProjectOnPlane(body.position-point,Vector3.up);
                    go.transform.rotation=toward.sqrMagnitude<.001f?Quaternion.LookRotation(Vector3.left):Quaternion.LookRotation(toward);
                    var spider=go.AddComponent<FluoroSpider>();
                    spider.Bind(this,index);
                    return spider;
                }
                filmLeft=Spawn(0,first);
                filmRight=Spawn(1,second);
                FilmSound("WardAudio/SpiderDrop",.44f);
                float impact=-1;
                bool left=false,right=false;
                yield return Shot(2.42f,u=>{
                    float t=u*2.42f;
                    strands.Begin();
                    void Fall(FluoroSpider actor,Vector3 floor,float delay,ref bool landed){
                        float v=Clamp01((t-delay)/1.54f);
                        float down=SmoothStep(0,.34f,v/.32f)+.66f*Pow(Clamp01((v-.32f)/.68f),2);
                        float h=3.32f*(1-down);
                        var swing=new Vector3(0,0,Sin(t*5+delay*7)*.126f*(1-v));
                        actor.transform.position=floor+Vector3.up*h+swing;
                        actor.Lower(Time.deltaTime,v);
                        var anchor=floor+Vector3.up*3.624f;
                        var attach=actor.transform.position+Vector3.up*.41f;
                        float alpha=1-EaseFilm((v-.9f)/.1f);
                        for(int j=-1;j<=1;j++)
                            strands.Line(anchor+Vector3.right*(j*.061f),attach+Vector3.right*(j*.016f),
                                j==0?.008f:.003f,new Color(.82f,.88f,.93f,alpha));
                        if(!landed&&v>=1){
                            landed=true;
                            impact=t;
                            FilmSound("WardAudio/SpiderLand",.32f);
                        }
                    }
                    Fall(filmLeft,first,0,ref left);
                    Fall(filmRight,second,.32f,ref right);
                    strands.Submit();
                    var track=(filmLeft.transform.position+filmRight.transform.position)*.5f;
                    track.y=Min(3.19f,track.y+.39f);
                    float kick=impact<0?0:Exp(-13*(t-impact));
                    FilmShot(Vector3.Lerp(top,eye,EaseFilm(u)),track,48+11*Sin(PI*u)-6*kick,1.27f*kick);
                });
                filmLeft.Engage(filmRight);
                filmRight.Engage(filmLeft);
                broodLanded=true;
                player.yaw=face.eulerAngles.y;
                player.pitch=14;
            }finally{
                strands.Dispose();
                Destroy(thread);
                Destroy(web.gameObject);
            }
        }

        void BreakFilmDoor(){
            filmDoor.Braced=false;
            filmDebris??=new BreachedDoor(filmDoor);
            filmDebris.CarryMark(filmMoon);
            filmDebris.SetBroken(true);
            SetBrace(new(-7.88f,.051f,16.93f),new(-6.67f,.051f,17.42f));
        }
        IEnumerator SmashFilmDoor(Animation patient){
            var actor=patient.transform;
            var origin=actor.position;
            var run=filmSill-origin;
            var face=actor.rotation;
            FilmMotion(patient,"Walk",.33f);
            GuardFilmExit();
            FilmSound("WardAudio/SpiderAttackA",.39f);
            yield return Shot(.64f,u=>{
                actor.position=origin+run*(.84f*u*u)+Vector3.up*(.09f*Sin(PI*Clamp01(u/.32f)));
                var track=Vector3.Lerp(actor.position,filmSill,EaseFilm(u)) + Vector3.up;
                FilmShot(Vector3.Lerp(new(-13.38f,1.42f,20.17f),new(-11.92f,1.39f,19.09f),EaseFilm(u)),track,61-8*u);
            });
            BreakFilmDoor();
            FilmSound("Foley/WardenDoorBreak",.46f);
            var impact=actor.position;
            yield return Shot(1.41f,u=>{
                float t=1.41f*u;
                filmDebris.Pose(t);
                var point=filmSill+new Vector3(1.97f,0,.46f);
                actor.position=Vector3.Lerp(impact,point,t/.42f)+Vector3.forward*(Max(0,t-.42f)*5);
                actor.rotation=Quaternion.Slerp(face,Quaternion.identity,EaseFilm((t-.23f)/.29f));
                float v=Clamp01(t/.58f);
                var mid=Vector3.Lerp((wedgeFoot+wedgeTop)*.5f,new(-7.30f,.051f,17.165f),v)+Vector3.up*(Sin(PI*v)*.68f);
                var axis=Quaternion.AngleAxis(360*v,Vector3.forward)*Vector3.Slerp((wedgeTop-wedgeFoot).normalized,
                    new Vector3(.926f,0,.375f),v)*((wedgeTop-wedgeFoot).magnitude*.5f);
                SetBrace(mid-axis,mid+axis);
                FilmShot(Vector3.Lerp(new(-11.92f,1.39f,19.09f),new(-10.88f,1.46f,18.19f),EaseFilm(u)),
                    filmSill+Vector3.up*1.21f,55+4*u,2.8f*Exp(-9*t));
            });
            patient.gameObject.SetActive(false);

            FinishFilmFight();
            var look=Quaternion.LookRotation(Vector3.ProjectOnPlane(filmSill-player.transform.position,Vector3.up));
            player.transform.rotation=look;
            player.yaw=look.eulerAngles.y;
            player.pitch=3;
        }
    }
}

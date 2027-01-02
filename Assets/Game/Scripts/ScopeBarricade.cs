using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly Vector3 drawersAtDoor=new(-2.94f,0,24.89f);
        static readonly Vector3 scopesAtDoor=new(-1.865f,0,24.88f);
        static readonly Vector3 scopeClearStand=new(-2.5f,.025f,25.64f);
        static readonly Vector3 dressingStand=new(-2.49f,.015f,12.99f);
        static readonly Vector3 hamperAtDoor=new(-1.64f,0,14.49f);
        static readonly Vector3 lockersAtDoor=new(-2.91f,0,14.56f);
        Transform scopeDrawers,scopeCabinet;
        Pose drawersHome,cabinetHome;
        internal bool ScopeReturnChase {get;private set;}
        bool waitingAtScope;
        internal bool WatcherHeld=>waitingAtScope||scopeOne&&scopeOne.Braced||dressingNorth&&dressingNorth.Braced;
        BarricadePose barricade;
        HospitalDoor dressingNorth;
        enum BarricadeAction { BlockScope, ClearScope, BlockDressing, ClearDressing, BlockOrtho }
        bool crossingIntoScope,crossingIntoDressing;

        void PrepareBarricade(){
            if(scopeDrawers)return;
            var prep=endoscopy.transform.Find("Scope Room I - Prep");
            scopeDrawers=prep.Find("SupplyStation");
            scopeCabinet=endoscopy.transform.Find("Scope Room I - Video endoscopy/ScopeCabinet");
            drawersHome=new Pose(scopeDrawers.position,scopeDrawers.rotation);
            cabinetHome=new Pose(scopeCabinet.position,scopeCabinet.rotation);
            // These are separate props in the furnished room. Preserve their world poses.
            foreach(string item in new[]{"ScopeKit","SharpsBin","AmberJar"})
                prep.Find(item).SetParent(scopeDrawers,true);
        }

        void SealScopeRoom(){
            PrepareBarricade();
            scopeOne.Swing(0,-1);
            scopeOne.Braced=true;
            knownLocks.Add(DoorId.ScopeOne);
            scopeDrawers.SetPositionAndRotation(drawersAtDoor,Quaternion.Euler(0,90,0));
            scopeCabinet.SetPositionAndRotation(scopesAtDoor,Quaternion.identity);
            Physics.SyncTransforms();
        }

        Transform dressingLockers,dressingHamper;
        Pose lockersHome,hamperHome;
        void PrepareDressingBarricade(){
            var changing=southSuite.transform.Find("Changing");
            dressingLockers=changing.Find("GownLockers");
            dressingHamper=changing.Find("LinenHamper");
            lockersHome=new Pose(dressingLockers.position,dressingLockers.rotation);
            hamperHome=new Pose(dressingHamper.position,dressingHamper.rotation);
        }

        void StageDressingWatcher(){
            internist.StageAtDoor(dressingNorth.transform.position+new Vector3(.21f,-.01f,.79f));
            internist.transform.rotation=Quaternion.LookRotation(Vector3.back);
        }

        void ResumeDressingChase(){
            watcherAwake=ScopeReturnChase=true;
            internist.PursueToOrthopedics(ClinicBoundsAt(new Vector2(dressingStand.x,dressingStand.z)),Orthopedics(out _));
        }

        float DressingExitSide=>-Sign(dressingNorth.transform.forward.z);

        void SealDressingRoom(){
            dressingNorth.Swing(0,1);
            dressingNorth.Braced=true;
            StageDressingWatcher();
            var facing=Quaternion.Euler(0,180,0);
            dressingHamper.SetPositionAndRotation(hamperAtDoor,facing);
            dressingLockers.SetPositionAndRotation(lockersAtDoor,facing);
            Physics.SyncTransforms();
        }

        void FindDressingBarricade(){
            if(level!=1||!treatmentDoor.Braced||!dressingNorth.Braced)return;
            var p=player.transform.position;
            if(p.z>=dressingNorth.transform.position.z||p.x< -4.5f)return;
            var bounds=dressingLockers.GetComponent<Collider>().bounds;
            bounds.Encapsulate(dressingHamper.GetComponent<Collider>().bounds);
            if(bounds.SqrDistance(p)<=1.65f*1.65f)
                Offer(FocusKind.DressingBarricade,dressingLockers,area:bounds);
        }

        void FindScopeBarricade(){
            if(level!=1||!progress.dressingRouteShown||!scopeOne.Braced)return;
            var p=player.transform.position;
            if(p.z<25||p.z>26.8f||Abs(p.x+2.5f)>1.85f)return;
            var bounds=scopeDrawers.GetComponent<Collider>().bounds;
            bounds.Encapsulate(scopeCabinet.GetComponent<Collider>().bounds);
            if(bounds.SqrDistance(p)<=1.65f*1.65f)
                Offer(FocusKind.ScopeBarricade,scopeCabinet,area:bounds);
        }

        void FinishScopeClear(){
            PrepareBarricade();
            scopeCabinet.SetPositionAndRotation(cabinetHome.position,cabinetHome.rotation);
            scopeDrawers.SetPositionAndRotation(drawersHome.position,drawersHome.rotation);
            scopeOne.Braced=false;
            scopeOne.Swing(0,1);
            knownLocks.Remove(DoorId.ScopeOne);
            releasedDoors.Add(DoorId.ScopeOne);
            waitingAtScope=true;
            Physics.SyncTransforms();
        }

        bool CrossedEntrance(HospitalDoor door,int inward,ref bool crossing){
            if(!door||!door.Open||door.OpeningByMonster){
                crossing=false;
                return false;
            }
            var p=player.transform.position-door.transform.position;
            float depth=inward*p.z;
            if(depth<0)crossing=Abs(p.x)<door.span*.5f+.45f&&depth>-2f;
            if(depth>1.9f||Abs(p.x)>1.5f)crossing=false;
            if(!crossing||depth<.24f||Abs(p.x)>door.span*.5f||player.hp<=0||
                player.Busy||BlockInput||Hidden)return false;
            crossing=false;
            return true;
        }

        void CheckBarricade(){
            if(!treatmentDoor.Braced&&CrossedEntrance(dressingNorth,-1,ref crossingIntoDressing))
                StartCoroutine(MoveBarricade(BarricadeAction.BlockDressing));
            else if(!waitingAtScope&&!ScopeReturnChase&&scopeOne&&scopeOne.Side<0&&
                CrossedEntrance(scopeOne,1,ref crossingIntoScope))
                StartCoroutine(MoveBarricade(BarricadeAction.BlockScope));
        }

        sealed class BarricadePose {
            readonly HororaPlayer hero;
            readonly Transform root,hips,spine,head;
            readonly HororaTumble.Limb leftLeg,rightLeg;
            readonly Quaternion[] leftRest;
            static Quaternion[] FingerPose(Transform[] joints)=>System.Array.ConvertAll(joints,j=>j.localRotation);
            public Transform unit;
            public HospitalDoor door;
            public bool tall;
            public float weight,drive,look,nod;
            public float gripDepth=.218f;
            public int leaf,armSide;

            public BarricadePose(HororaPlayer actor){
                hero=actor;
                leftRest=FingerPose(hero.leftFingers);
                root=hero.transform;
                var bones=actor.visual.GetComponentsInChildren<Transform>();
                Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
                hips=Bone("Hips");
                spine=Bone("Spine");
                head=Bone("Head");
                leftLeg=new(Bone("Thigh.L"),Bone("Shin.L"),Bone("Foot.L"));
                rightLeg=new(Bone("Thigh.R"),Bone("Shin.R"),Bone("Foot.R"));
            }

            public void Apply(){
                hero.PoseFreeArm();
                // The equipped crowbar can leave the right fingers curled on entry.
                foreach(var joint in hero.gripJoints)joint.localRotation=Quaternion.identity;
                for(int i=0;i<leftRest.Length;i++)hero.leftFingers[i].localRotation=leftRest[i];
                if(!door&&!unit){
                    spine.rotation=Quaternion.AngleAxis(look*.32f,root.up)*spine.rotation;
                    head.rotation=Quaternion.AngleAxis(look*.68f,root.up)*Quaternion.AngleAxis(nod,root.right)*head.rotation;
                    return;
                }
                if(weight<=0)return;
                var a=leftLeg.FootPosition(root);
                var b=rightLeg.FootPosition(root);
                float bend=door?14*drive:(tall?-4:17)+drive*(tall?21:14);
                float downward=door?.04f*drive:(tall?.063f:.17f);
                hips.position+=root.TransformDirection(0,-downward,door?.08f*drive:-.025f+.064f*drive)*weight;
                spine.rotation=Quaternion.AngleAxis(bend*weight,root.right)*spine.rotation;
                head.rotation=Quaternion.AngleAxis((door?-5:tall?4-14*drive:8-19*drive)*weight,root.right)*head.rotation;
                if(door){
                    float reach=armSide*weight;
                    spine.rotation=Quaternion.AngleAxis(reach*(27-49*drive),root.up)*spine.rotation;
                    head.rotation=Quaternion.AngleAxis(11*reach,root.up)*head.rotation;
                }
                leftLeg.Reach(root,a,new(-.31f,0,1),weight,true);
                rightLeg.Reach(root,b,new(.31f,0,1),weight,true);
                Palm(-1,hero.leftShoulder,hero.leftElbow,hero.leftPalm,hero.leftIndex,hero.leftLittle);
                Palm(1,hero.rightPalm.parent.parent,hero.rightPalm.parent,hero.rightPalm,hero.knuckle,hero.pinky);
            }

            void Palm(int side,Transform arm,Transform elbow,Transform wrist,Transform index,Transform little){
                if(door&&side!=armSide)return;
                var axis=(index.position+little.position)*.5f-wrist.position;
                var normal=Vector3.Cross(axis,index.position-little.position)*side;
                var fingers=Vector3.up;
                var facing=root.forward;
                Vector3 contact;
                if(door){
                    var hinge=door.hinges[leaf];
                    contact=hinge.TransformPoint((leaf==0?1:-1)*(door.span*.5f-.009f),1.19f,-door.Side*.035f);
                    facing=door.Side*hinge.forward;
                }else{
                    float grip=tall?1.307f:.89f;
                    contact=unit.position+root.right*(side*(tall?.208f:.223f))+Vector3.up*grip-root.forward*(tall?gripDepth:.25f);
                    fingers=Vector3.Slerp(root.forward,Vector3.up,drive);
                    facing=Vector3.Slerp(Vector3.down,root.forward,drive);
                    if(!tall)contact+=root.forward*(.058f*(1-drive));
                    contact.y-=(tall?.022f:.097f)*drive;
                }
                var rotation=Quaternion.LookRotation(facing,fingers)*Quaternion.Inverse(Quaternion.LookRotation(normal,axis))*wrist.rotation;
                var goal=contact-facing*.024f-fingers*axis.magnitude;
                SolveArm(arm,elbow,wrist,Vector3.Lerp(wrist.position,goal,weight),
                    Quaternion.Slerp(wrist.rotation,rotation,weight),root.TransformDirection(side*.62f,-1,-.32f));
                if(side<0)hero.AlignLeftWrist(true);
                else hero.tour.AlignRightWrist(0,weight);

                // Hook the fingertips over the rail on the pull and flatten
                // the palms as her weight shifts forward. Never compound the curl.
                var joints=side<0?hero.leftFingers:hero.gripJoints;
                float gripAngle=door?0:weight*(1-drive)*(tall?1:.16f);
                for(int i=0;i<8;i++){
                    var joint=joints[i];
                    float curl=gripAngle*(i%2==0?31:48);
                    joint.rotation=Quaternion.AngleAxis(curl,root.right)*joint.rotation;
                }
            }
        }

        IEnumerator ShoveOrthoWatcher(HospitalDoor door){
            var body=player.transform;
            var start=body.position;
            var turn=body.rotation;
            var sill=door.transform.position;
            sill.y=start.y;
            var stand=sill+Vector3.right*.63f;
            var meeting=sill-Vector3.right*.45f;
            var approach=meeting-Vector3.right*.86f;
            var outside=sill-Vector3.right*1.65f;
            var facing=Quaternion.LookRotation(Vector3.right);
            var doctor=internist.transform;
            // Keep the watcher staged until both leaves have shut, including checkpoint entry.
            internist.enabled=false;
            internist.gameObject.SetActive(true);
            internist.StageAtDoor(approach);
            doctor.rotation=facing;
            player.Animate("Walk",.07f);
            FilmSound("Foley/WatcherStepA",.46f);
            var eye=sill+new Vector3(2.02f,1.52f,1.15f);
            var aim=sill+Vector3.up*1.28f;
            yield return Shot(.48f,u=>{
                body.SetPositionAndRotation(Vector3.Lerp(start,stand,Soft(u)),Quaternion.Slerp(turn,Quaternion.LookRotation(Vector3.left),Soft(u)));
                internist.ApproachBrace(Vector3.Lerp(approach,meeting,u),u);
                FilmShot(eye,aim,58-6*u);
            });
            player.Animate("Idle",.04f);
            internist.StageAtDoor(meeting);
            pushReach=Vector3.Distance(stand,meeting);
            pushPose=new HororaTumble(player);
            bool hit=false;
            yield return Shot(.63f,u=>{
                pushTime=u*.63f;
                float shove=Clamp01((pushTime-.21f)/.32f);
                if(!hit&&pushTime>=.21f){hit=true;FilmSound("Foley/PunchHitA",.43f);}
                float recoil=Sin(PI*shove);
                doctor.SetPositionAndRotation(Vector3.Lerp(meeting,outside,1-Pow(1-shove,2)),
                    facing*Quaternion.Euler(-13*recoil,0,3*recoil));
                FilmShot(eye,aim,52,1.55f*recoil);
            });
            pushPose=null;
        }

        IEnumerator MoveBarricade(BarricadeAction action){
            bool dressing=action==BarricadeAction.BlockDressing;
            bool ortho=action==BarricadeAction.BlockOrtho;
            bool watcherEnabled=ortho&&internist&&internist.enabled;
            bool wasInSequence=InSequence;
            if(action is BarricadeAction.BlockScope or BarricadeAction.ClearScope)PrepareBarricade();
            InSequence=true;
            if(selectionOutline)ReleaseSelectionOutline();
            var body=player.transform;
            var beam=player.flashlight;
            float lens=player.view.fieldOfView,power=beam.intensity,angle=beam.spotAngle;
            bool torch=player.TorchEquipped,lit=player.lightOn;
            try{
                if(action==BarricadeAction.ClearDressing){
                    opening.Begin(player,ArrivalDialogue.Scene.ClearDressing);
                    while(opening.BlocksInput)yield return null;
                }
                player.PrepareForBite();
                player.SetRoomTorch(false);
                beam.enabled=true;
                beam.intensity=5.2f;
                beam.spotAngle=96;
                if(ortho&&internist)yield return ShoveOrthoWatcher(OrthoEntry);
                barricade=new BarricadePose(player);
                if(action==BarricadeAction.ClearDressing){
                    yield return ReturnDressingProp(dressingLockers,lockersHome,true);
                    yield return ReturnDressingProp(dressingHamper,hamperHome,false);
                    barricade=null;
                    dressingNorth.Braced=false;
                    crossingIntoDressing=false;
                    Physics.SyncTransforms();
                    player.Teleport(dressingStand);
                    player.pitch=6;
                    player.SetRoomTorch(true);
                    yield return Shot(.52f,u=>FilmShot(new(-3.68f,1.65f,11.39f+.22f*u),new(-2.48f,1.15f,14.85f),46));
                    opening.Begin(player,ArrivalDialogue.Scene.LeaveDressing);
                    while(opening.BlocksInput)yield return null;
                    yield return RevealDressingWatcher();
                    ResumeDressingChase();
                    SaveEntry(Checkpoint.DressingCleared);
                    yield break;
                }
                if(action==BarricadeAction.ClearScope){
                    player.Animate("Idle",.08f);
                    yield return BarricadeCuts(scopeCabinet,cabinetHome.position,true,action);
                    yield return BarricadeCuts(scopeDrawers,drawersHome.position,false,action);
                    FinishScopeClear();
                    body.SetPositionAndRotation(scopeClearStand,Quaternion.Euler(0,180,0));
                    player.yaw=180;
                    player.pitch=6;
                    yield return Shot(.54f,u=>FilmShot(new(-3.36f,1.74f,27.92f-.18f*u),new(-2.48f,1.12f,24.56f),46));
                    SaveEntry(Checkpoint.ScopeCleared);
                    yield break;
                }
                var start=body.position;
                var turn=body.rotation;
                var door=ortho?OrthoEntry:dressing?dressingNorth:scopeOne;
                var inward=ortho?Vector3.right:dressing?Vector3.back:Vector3.forward;
                var right=Vector3.Cross(Vector3.up,inward);
                var facing=Quaternion.LookRotation(-inward);
                var sill=door.transform.position+inward*1.05f;
                sill.y=start.y;
                void Frame(float offset,float kick=0){
                    var point=door.transform.position+inward*.60f;
                    point.y=1.18f;
                    FilmShot(point+inward*2.68f+right*offset+Vector3.up*.46f,point,46,kick);
                }
                player.UpdateGait(1.6f,false);
                yield return Shot(.62f,u=>{
                    var entry=Vector3.Lerp(start,sill,Soft(u*1.25f));
                    entry-=right*(.39f*Soft((u-.36f)/.64f));
                    body.SetPositionAndRotation(entry,Quaternion.Slerp(turn,facing,Soft((u-.15f)/.76f)));
                    Frame(-.95f+.37f*u);
                });
                // Each arm catches one leaf. Retreat from its arc and let momentum
                // carry it the rest of the way to the jamb.
                barricade.door=door;
                float swingSide=door.Side;
                for(int i=0;i<2;i++){
                    barricade.leaf=swingSide>0?1-i:i;
                    player.Animate("Idle",.10f);
                    int side=i==0?1:-1;
                    barricade.armSide=side;
                    if(i==1)doorAudio.Interior(cues,door,true);
                    yield return Shot(.68f,u=>{
                        float swing=Clamp01((u-.30f)/.61f);
                        door.SwingLeaf(barricade.leaf,1-swing,swingSide);
                        barricade.weight=Soft(u/.28f)*(1-Soft((swing-.42f)/.44f));
                        barricade.drive=Sin(PI*Soft(swing));
                        body.position=sill-right*(side*(.39f-.16f*Soft(swing)))+inward*(.19f*Soft(swing));
                        Frame(-.58f+.58f*(i+u),.56f*Max(0,1-Abs(u-.9f)*7));
                    });
                    if(i==0){
                        FilmSound("Foley/WallHitB",.26f);
                        var from=body.position;
                        player.UpdateGait(1.48f,false);
                        yield return Shot(.37f,u=>{
                            body.position=Vector3.Lerp(from,sill+right*.39f,Soft(u));
                            Frame(0);
                        });
                    }
                }
                door.Swing(0,swingSide);
                barricade.door=null;
                if(ortho){
                    if(internist)internist.gameObject.SetActive(false);
                    yield return PushOrthoCabinet(door);
                    yield break;
                }
                if(dressing){
                    door.Braced=true;
                    yield return BarricadeCuts(dressingHamper,hamperAtDoor,false,action);
                    yield return BarricadeCuts(dressingLockers,lockersAtDoor,true,action);
                    SealDressingRoom();
                    var end=body.position;
                    player.UpdateGait(1.32f,false,true);
                    yield return Shot(.65f,u=>{
                        body.position=Vector3.Lerp(end,dressingStand,Soft(u));
                        FilmShot(new(-3.87f,1.67f,11.32f),new(-2.36f,1.08f,14.15f),49);
                    });
                    player.yaw=0;
                    player.pitch=6;
                    player.Animate("Idle",.12f);
                    yield return KnockOnBarricade(door);
                    yield return internist.RecedingSteps();
                    SaveEntry(Checkpoint.DressingBlocked);
                    yield break;
                }
                yield return SpotScopeFurniture();
                yield return BarricadeCuts(scopeDrawers,drawersAtDoor,false);
                yield return BarricadeCuts(scopeCabinet,scopesAtDoor,true);
                SealScopeRoom();
                var finish=body.position;
                player.UpdateGait(1.32f,false,true);
                yield return Shot(.62f,u=>{
                    body.position=Vector3.Lerp(finish,new(-1.53f,start.y,26.24f),Soft(u));
                    Reveal(u);
                });
                player.Animate("Idle",.12f);
                yield return Shot(.42f,u=>Reveal(1+u*.68f));
                void Reveal(float u)=>FilmShot(new(-3.30f-.08f*u,1.78f,28.02f+.12f*u),new(-2.5f,1.05f,25.11f),48);
                yield return KnockOnBarricade(scopeOne);
                yield return AfterBarricade();
            }finally{
                if(ortho){
                    pushPose=null;
                    if(internist){
                        internist.gameObject.SetActive(false);
                        internist.enabled=watcherEnabled;
                    }
                }
                barricade=null;
                if(player){
                    player.view.fieldOfView=lens;
                    player.SetRoomTorch(torch);
                    beam.enabled=player.lightOn=lit;
                    beam.intensity=power;
                    beam.spotAngle=angle;
                    player.ShowEquipment(true);
                    player.Animate("Idle",.10f);
                    player.PlaceCamera(1);
                }
                InSequence=wasInSequence;
                resumeFrame=Time.frameCount;
            }
        }

        IEnumerator RevealDressingWatcher(){
            var body=player.transform;
            var beam=player.flashlight;
            var sill=dressingNorth.transform.position;
            var approach=new Vector3(sill.x,dressingStand.y,sill.z-.56f);
            StageDressingWatcher();
            var face=internist.Portrait;
            var shoulder=approach+new Vector3(.5f,1.58f,-1.04f);
            player.UpdateGait(1.75f,false);
            yield return Shot(.83f,u=>{
                body.position=Vector3.Lerp(dressingStand,approach,u);
                FilmShot(shoulder-Vector3.forward*(1-u)*1.55f,sill+Vector3.up*1.32f,49);
            });
            player.Animate("Interact",.08f);
            doorAudio.Interior(cues,dressingNorth,false);
            yield return Shot(.51f,u=>{
                dressingNorth.Swing(Clamp01((u-.38f)/.62f),DressingExitSide);
                FilmShot(shoulder+Vector3.forward*.24f*u,sill+Vector3.up*1.32f,49-4*u);
            });
            Physics.SyncTransforms();

            // Cut through the open leaves to the live face, then catch Horora stumbling back.
            FilmSound("Foley/NeuroFigureSting",.57f);
            yield return Shot(.65f,u=>{
                float snap=Soft(u/.16f);
                float kick=snap*Exp(-9*Max(0,u-.16f));
                var eye=face.Center+face.Forward*(.79f-.24f*snap+.06f*u);
                beam.intensity=.56f;
                FilmShot(eye,face.Center,47-7*snap+3*u,2.3f*kick);
            });
            beam.intensity=4.2f;
            player.Flinch();
            try{
                yield return Shot(.86f,u=>{
                    flinch=Soft(u/.13f)*(1-Soft((u-.26f)/.62f));
                    if(u>.22f)player.UpdateGait(1.7f,false,true);
                    float back=.28f*Soft(u/.31f)+.45f*Soft((u-.21f)/.43f)+.27f*Soft((u-.59f)/.41f);
                    body.position=Vector3.Lerp(approach,dressingStand,back);
                    var eye=shoulder+new Vector3(.31f,.09f,-.52f-1.22f*back);
                    FilmShot(eye,Vector3.Lerp(body.position+Vector3.up*1.39f,face.Center,.62f),52,1.4f*flinch);
                });
            }finally{flinch=0;}
            player.Animate("Idle",.10f);
            opening.Begin(player,ArrivalDialogue.Scene.DressingStartle);
            while(opening.BlocksInput)yield return null;
        }

        IEnumerator ReturnDressingProp(Transform unit,Pose home,bool tall){
            var pose=barricade;
            pose.unit=unit;
            pose.tall=tall;
            var start=unit.position;
            var body=player.transform;
            float distance=tall?.65f:.70f;
            var grip=Vector3.up*(tall?1.21f:.89f);
            var eye=start+new Vector3(tall?1.64f:-1.61f,1.52f,-1.99f);
            player.Animate("Walk",.10f);
            yield return Shot(tall?.92f:.76f,u=>{
                if(u<.24f)pose.weight=Soft(u/.24f);
                else if(pose.weight<1){
                    pose.weight=1;
                    FilmSound(tall?"Foley/ScopeCabinetBrace":"Foley/ScopeDrawerBrace",.54f);
                    player.animationPlayer["Walk"].speed=-1.1f;
                }
                var pull=Soft((u-.24f)/.76f);
                unit.position=start-Vector3.forward*(.55f*pull);
                body.SetPositionAndRotation(unit.position+new Vector3(0,.015f,-distance),Quaternion.identity);
                pose.drive=.22f*Sin(PI*pull);
                FilmShot(eye,unit.position+grip-Vector3.forward*.30f,48);
            });
            // Cut on the movement, then show the last push into the original floor space.
            var forward=-(home.rotation*Vector3.forward);
            var facing=Quaternion.LookRotation(forward);
            var camera=home.position+(tall?new Vector3(-1.93f,1.58f,-1.59f):new Vector3(1.72f,1.51f,1.48f));
            player.Animate("Walk",.08f);
            yield return Shot(.74f,u=>{
                var push=Soft(u/.76f);
                unit.SetPositionAndRotation(home.position-forward*(.48f*(1-push)),home.rotation);
                body.SetPositionAndRotation(unit.position-forward*distance+Vector3.up*.015f,facing);
                pose.drive=.55f+.45f*push;
                pose.weight=1-Soft((u-.79f)/.21f);
                FilmShot(camera,unit.position+grip-forward*.34f,51);
            });
            pose.unit=null;
            pose.drive=pose.weight=0;
        }

        IEnumerator SpotScopeFurniture(){
            var body=player.transform;
            var pose=barricade;
            var start=body.position;
            player.UpdateGait(1.04f,false);
            yield return Shot(.52f,u=>{
                body.SetPositionAndRotation(start+new Vector3(-.21f,0,.46f)*Soft(u),Quaternion.Euler(0,180-79*Soft(u),0));
                pose.look=-29*Sin(PI*u);
                FilmShot(new(-3.74f,1.55f,27.62f),body.position+Vector3.up*1.14f,44);
            });
            player.Animate("Idle",.10f);
            // Her eyes lead the shoulders across the room, then settle on the cabinet.
            void Frame(float t){
                float glance=Soft(t/.39f);
                float find=Soft((t-.56f)/.51f);
                float settle=Soft((t-1.08f)/.22f);
                float pop=Sin(PI*Soft((t-1.14f)/.33f));
                pose.look=29*glance-74*find+13*settle;
                pose.nod=5*glance-3*find+6*settle-12*pop;
                body.rotation=Quaternion.Euler(0,101+12*Soft((t-.13f)/.32f)-36*Soft((t-.7f)/.56f),0);
                FilmShot(new(-.97f-.13f*find,1.49f,25.37f),body.position+Vector3.up*1.46f,39-2*find);
            }
            yield return Shot(1.14f,u=>Frame(u*1.14f));
            var overlay=new GameObject("Horora idea",typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(transform,false);
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder=opening.canvas.sortingOrder;
            try{
                var bulb=new GameObject("Idea",typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
                bulb.transform.SetParent(overlay.transform,false);
                bulb.raycastTarget=false;
                bulb.texture=Resources.Load<Texture2D>("HororaIdea");
                var rect=bulb.rectTransform;
                var view=player.view;
                FilmSound("Foley/ScopeIdea",.46f);
                yield return Shot(.84f,u=>{
                    Frame(1.14f+.84f*u);
                    float appear=Soft(u/.18f);
                    float size=1.16f*appear-.16f*Soft((u-.18f)/.15f);
                    var point=head.position+view.transform.up*(.36f+.045f*appear)+view.transform.right*.10f;
                    rect.anchorMin=rect.anchorMax=view.WorldToViewportPoint(point);
                    rect.anchoredPosition=Vector2.zero;
                    rect.sizeDelta=Vector2.one*(view.pixelHeight*.167f*size);
                    rect.localRotation=Quaternion.Euler(0,0,17-26*appear+5*Soft((u-.18f)/.20f));
                    bulb.color=new Color(1,1,1,1-Soft((u-.82f)/.18f));
                });
            }finally{
                pose.look=pose.nod=0;
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
            }
        }

        IEnumerator KnockOnBarricade(HospitalDoor door){
            bool dressing=door==dressingNorth;
            var unit=dressing?southSuite.transform.Find("Changing/GownLockers"):scopeCabinet;
            var inward=dressing?Vector3.back:Vector3.forward;
            var doctor=internist.transform;
            var previous=new Pose(doctor.position,doctor.rotation);
            var hand=doctor.Find("Hip/Chest/ArmR/ArmRMid/ArmRTip");
            var elbow=hand.parent;
            var shoulder=elbow.parent;
            var left=door.hinges[0];
            var right=door.hinges[1];
            var leftRest=left.localPosition;
            var rightRest=right.localPosition;
            var stand=door.transform.position-inward*.79f-Vector3.Cross(Vector3.up,inward)*.21f;
            stand.y=previous.position.y;
            // Keep the reader's exclusion zone intact for normal navigation.
            internist.StageAtDoor(stand);
            doctor.rotation=Quaternion.LookRotation(inward);
            var torso=shoulder.parent;
            var rest=torso.localRotation;
            var upper=shoulder.localRotation;
            var fore=elbow.localRotation;
            var wrist=hand.localRotation;
            void Swing(float strike){
                torso.localRotation=rest;
                torso.rotation=Quaternion.AngleAxis(10*strike-2,doctor.right)*torso.rotation;
                shoulder.localRotation=upper;
                elbow.localRotation=fore;
                hand.localRotation=wrist;
                var target=stand+doctor.right*.48f+inward*(.25f+.33f*strike);
                target.y=1.73f-.31f*strike;
                SolveArm(shoulder,elbow,hand,target,hand.rotation,doctor.TransformDirection(.90f,-1,-.34f));
            }
            void Outside(float u){
                FilmShot(new(-1.06f,1.69f,23.36f+.42f*u),new(-2.52f,1.63f,24.02f),51);
            }
            // Damped displacement from each recorded impact, in seconds since contact.
            float Pulse(float t)=>t<=0?0:Sin(49*t)*Exp(-12*t);
            float Hit(float t)=>Soft((t+.15f)/.15f)*(1-Soft((t-.048f)/.25f));
            try{
                yield return Shot(.46f,u=>{
                    Swing(.42f*(1-Soft(u/.80f))+Hit((u-1)*.46f-.10f));
                    if(!dressing)Outside(u);
                });
                FilmSound("Foley/ScopeDoctorPounds",dressing?.47f:.53f);
                float duration=dressing?3.28f:1.86f;
                bool secondBurst=false;
                yield return Shot(duration,u=>{
                    float t=u*duration;
                    if(dressing&&t>=1.89f){
                        if(!secondBurst)FilmSound("Foley/ScopeDoctorPounds",.39f);
                        secondBurst=true;
                        t-=1.89f;
                    }
                    float a=t-.10f,b=t-.53f,c=t-1.01f;
                    Swing(Hit(a)+Hit(b)+Hit(c));
                    float kick=Pulse(a)+.88f*Pulse(b)+1.36f*Pulse(c);
                    float rock=Pulse(a-.024f)+.88f*Pulse(b-.024f)+1.36f*Pulse(c-.024f);
                    left.localPosition=leftRest+inward*(.016f*kick);
                    right.localPosition=rightRest+inward*(.023f*kick);
                    barricade.nod=-6*Abs(rock);
                    if(dressing){
                        unit.SetPositionAndRotation(lockersAtDoor+inward*(.013f*rock),Quaternion.Euler(-.85f*rock,180,0));
                        FilmShot(new(-3.87f,1.67f,11.32f),new(-2.36f,1.08f,14.15f),49,.35f*kick);
                        return;
                    }
                    // Rock about the feet so the tray and jars ride the counter.
                    scopeDrawers.SetPositionAndRotation(drawersAtDoor+new Vector3(-.007f*rock,0,.015f*rock),
                        Quaternion.Euler(.85f*rock,0,0)*Quaternion.Euler(0,90,0));
                    unit.SetPositionAndRotation(scopesAtDoor+new Vector3(.007f*kick,0,.011f*kick),
                        Quaternion.Euler(1.06f*rock,-.45f*kick,0));
                    if(t<.12f)Outside(1);
                    else FilmShot(new(-3.26f,1.59f,27.64f),new(-2.12f,1.21f,24.94f),43,.37f*kick);
                });
            }finally{
                barricade.nod=0;
                left.localPosition=leftRest;
                right.localPosition=rightRest;
                if(dressing)SealDressingRoom();
                else{
                    internist.StageAtDoor(previous.position);
                    doctor.rotation=previous.rotation;
                    SealScopeRoom();
                }
            }
        }

        IEnumerator AfterBarricade(){
            var body=player.transform;
            opening.Begin(player,ArrivalDialogue.Scene.ScopeBarricade);
            float wonder=0;
            while(opening.BlocksInput){
                if(opening.Line>0)wonder=Min(1,wonder+Time.deltaTime/.68f);
                barricade.look=31*Soft(wonder);
                barricade.nod=6*Sin(wonder*PI);
                body.rotation=Quaternion.Euler(0,180+27*Soft(wonder),0);
                FilmShot(new(-3.27f,1.52f,25.26f),body.position+new Vector3(-.29f,1.16f,0),36);
                yield return null;
            }
            player.yaw=body.eulerAngles.y;
            player.pitch=8;
        }

        static float Soft(float t)=>SmoothStep(0,1,t);

        // Skip the haul. Match the hand placement across the cut and let the
        // scrape run continuously from first contact to the hit on the door.
        IEnumerator BarricadeCuts(Transform unit,Vector3 end,bool tall,BarricadeAction action=BarricadeAction.BlockScope){
            bool clearing=action==BarricadeAction.ClearScope;
            bool dressing=action==BarricadeAction.BlockDressing;
            var body=player.transform;
            var pose=barricade;
            pose.unit=unit;
            pose.tall=tall;
            pose.drive=0;
            var start=unit.position;
            var approach=clearing?Vector3.back:dressing&&!tall?Vector3.back:Vector3.right;
            var grip=start+Vector3.up*(tall?1.31f:.89f)-approach*.23f;
            float floor=body.position.y;
            float stand=tall?.648f:.69f;
            body.SetPositionAndRotation(start-approach*stand+Vector3.up*floor,Quaternion.LookRotation(approach));
            float reach=tall?.32f:.36f;
            yield return Shot(reach,u=>{
                pose.weight=Soft(u);
                var eye=grip+(tall?new Vector3(-.69f,.13f,-1.02f):new Vector3(-.68f,.36f,-1.12f));
                if(clearing)eye=grip+new Vector3(tall?-1.13f:1.13f,.33f,.83f);
                if(dressing)eye=grip+(tall?new Vector3(-1.02f,.25f,-.94f):new Vector3(1.23f,.49f,.92f));
                FilmShot(eye+approach*(.06f*u),grip-approach*.14f,tall?32:36);
            });
            FilmSound(tall?"Foley/ScopeCabinetBrace":"Foley/ScopeDrawerBrace",tall?.52f:.55f);
            float impact=tall?.70f:.56f;
            float cut=tall?.29f:.21f;
            float tail=tall?.35f:.26f;
            var facing=Quaternion.Euler(0,180,0);
            var rotation=tall?Quaternion.identity:Quaternion.Euler(0,90,0);
            yield return Shot(impact+tail,u=>{
                float t=u*(impact+tail);
                if(clearing){
                    // Pull away from the door, then cut to the last push against the east wall.
                    if(t<cut){
                        var pull=Vector3.forward*(.32f*Soft(t/cut));
                        unit.position=start+pull;
                        body.position=unit.position+new Vector3(0,floor,stand);
                        FilmShot(new(-3.46f,1.73f,27.38f),unit.position+Vector3.up*1.09f,43);
                        return;
                    }
                    float move=Soft(InverseLerp(cut,impact,t));
                    pose.drive=.82f+.18f*move;
                    pose.weight=1-Soft(InverseLerp(impact,impact+tail,t));
                    unit.SetPositionAndRotation(end-Vector3.right*(.38f*(1-move)),tall?cabinetHome.rotation:drawersHome.rotation);
                    body.SetPositionAndRotation(unit.position+new Vector3(-stand,floor,0),Quaternion.Euler(0,90,0));
                    FilmShot(end+new Vector3(-2.18f,1.61f,-1.55f),unit.position+new Vector3(-.35f,tall?1.21f:.95f,0),44);
                    return;
                }
                if(t<cut)return;
                // Show only the final few centimetres. The shoes stay put while
                // the shoulders follow through and the elbows absorb the stop.
                float push=InverseLerp(cut,impact,t);
                float settle=InverseLerp(impact,impact+tail,t);
                float recoil=Sin(PI*settle)*(1-settle);
                float gap=(tall?.17f:.14f)*(1-push*push)+.014f*recoil;
                if(dressing){
                    unit.SetPositionAndRotation(end-Vector3.forward*gap,Quaternion.Euler(0,180,0));
                    body.SetPositionAndRotation(end+new Vector3(0,floor,-stand-.04f),Quaternion.identity);
                    pose.drive=.74f+.26f*push-.11f*recoil;
                    pose.weight=1-Soft((settle-.30f)/.70f);
                    FilmShot(end+new Vector3(tall?1.35f:-1.36f,1.53f,-1.89f),
                        end+new Vector3(0,tall?1.26f:.91f,-.29f),43,.55f*recoil);
                    return;
                }
                unit.SetPositionAndRotation(end+Vector3.forward*gap,rotation);
                body.SetPositionAndRotation(end+new Vector3(0,floor,stand+.04f),facing);
                pose.drive=.74f+.26f*push-.11f*recoil;
                pose.weight=1-Soft((settle-.30f)/.70f);
                var eye=tall?new Vector3(-3.53f,1.52f,26.15f):new Vector3(-1.36f,1.32f,25.74f);
                var aim=end+new Vector3(0,tall?1.27f:.85f,.24f+.11f*(1-push));
                FilmShot(eye,aim,tall?38:37,.67f*(1-settle)*Sin(PI*Clamp01(settle*2.4f)));
            });
            pose.unit=null;
        }
    }
}

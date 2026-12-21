using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Linq;
namespace Ponyeo {
    public sealed partial class HospitalTour : MonoBehaviour {
        public HororaPlayer player;
        public GameObject[] floors;
        public GameObject grounds, blocker, moon;
        public Transform[] rain, leaves;
        public Light canopy;
        public AudioSource weather, cues;
        public int level;
        bool inSequence;
        public bool InSequence {
            get=>inSequence;
            private set {
                // Stop input-driven motion only on entry. The sequence may then direct a walk.
                if(value&&!inSequence){
                    if(EatingCheese)StopEatingCheese();
                    player.StopLocomotion();
                }
                inSequence=value;
            }
        }
        public ArrivalDialogue opening;
#if UNITY_EDITOR
        float? volumeBeforeReview;
        public bool reviewing {
            get=>volumeBeforeReview.HasValue;
            set {
                if(value==reviewing)return;
                if(value){
                    volumeBeforeReview=AudioListener.volume;
                    AudioListener.volume=volumeBeforeReview.Value*.1f;
                }else{
                    AudioListener.volume=volumeBeforeReview.Value;
                    volumeBeforeReview=null;
                }
            }
        }
        public bool ReadControls=>!reviewing;
#else
        public bool ReadControls=>true;
#endif
        public bool BlockInput=>Time.frameCount==resumeFrame||InSequence||paused||(opening&&opening.BlocksInput);
        bool paused,open,inside;
        float wet=1;
        float rainGain=1;
        bool openingDoor;
        AudioClip entrance;
        public const float ReturnLine=-20.35f;
        public void TurnNotice(){opening.Begin(player,ArrivalDialogue.Scene.TurnBack);}
        [System.NonSerialized] GUIStyle style;
        Font uiFont;
        Rect uiBounds;
        public AudioClip wind,swish,blow;
        DoorAudio doorAudio;
        void OnEnable(){
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=RenderRoomOutline;
            entrance=Resources.Load<AudioClip>("Foley/Entrance");
            doorAudio??=new DoorAudio();
        }
        void Start(){
            LoadOptions();LoadKeys();StartAmbience();
            player.pitch=-7;SetAtmosphere(false);
            var rig=player.visual.GetComponentsInChildren<Transform>();
            Transform Bone(string n)=>rig.First(x=>x.name==n+".R");
            arm=Bone("UpperArm");elbow=Bone("Forearm");hand=Bone("Hand");
            index=Bone("Index1");little=Bone("Little1");
            CacheRightArmRest();
            head=rig.First(x=>x.name=="Head");chest=rig.First(x=>x.name=="Chest");
            if(!phoneRing.clip)phoneRing.clip=Resources.Load<AudioClip>("WardAudio/PhoneRing");
            UpdatePhoneCord();
            PrepareEntranceBoards();
            PrepareFirstFloor();
            PrepareClinicPassages();
            PrepareLinenCheese();
            PrepareLoungeToys();
            PreparePatientEscape();
            PrepareClinicSafe();
            PrepareStaffBadge();
            PrepareInjectionRoom();
            PrepareRustyExamKey();
            PrepareDispensaryLab();
            PrepareWardClutter();
            PrepareGuardOffice();
            PrepareElectricalRoom();
            PrepareStairwell();
            PreparePharmacy();
            PreparePharmacyNote();
            StartEntry();
        }
        void Resume(bool pause){
            Time.timeScale=pause?0f:1f;
            PauseMusic(wardenMusic,pause);
            PauseMusic(bedroomMusic,pause);
            if(!ending)PauseMusic(chaseMusic,pause);
            paused=pause;
            bool showCursor=pause||(onTitle&&!startRequested);
            Cursor.lockState=showCursor?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=showCursor;
        }
        void OnDestroy(){
            FlushProgress();
#if UNITY_EDITOR
            reviewing=false;
#endif
            if(symbolsPhoto)Destroy(symbolsPhoto);
            if(ghostMaterial)Destroy(ghostMaterial);
            if(bloodNote)Destroy(bloodNote.sprite);
            ReleaseSujinFx();
            if(titleFont)Destroy(titleFont);
            if(uiFont)Destroy(uiFont);
            if(pulseInk)Destroy(pulseInk);
            if(lowHealthInk)Destroy(lowHealthInk);
            if(cheeseMaterial)Destroy(cheeseMaterial);
            if(biteInk)Destroy(biteInk);
            if(boardTimber)Destroy(boardTimber);
            if(litFluorescent)Destroy(litFluorescent);
            filmDebris?.Release();
            wreck?.Release();
            storageWreck?.Release();
            patientActor?.Release();
            ReleaseSelectionOutline();
            ReleaseStaffBadge();
            ReleaseInjectionRoom();
            ReleaseTray();
            if(trayLight)Destroy(trayLight);
            if(chipPrint)Destroy(chipPrint);
            if(pawnPrint)Destroy(pawnPrint);
            if(knightPrint)Destroy(knightPrint);
            if(pawnIcon)Destroy(pawnIcon);
            if(acquisitionFade)Destroy(acquisitionFade);
            if(chipMesh)Destroy(chipMesh);
            if(padClick)Destroy(padClick);
            foreach(var material in safeMaterials.Values)Destroy(material);
            ReleaseOptions();
            if(paused)Time.timeScale=1;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        public void SetAtmosphere(bool dark){
            inside=dark;Brightness();
            RenderSettings.reflectionIntensity=dark?.015f:.14f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=dark?new Color(.005f,.009f,.014f):new Color(.008f,.013f,.028f);
            RenderSettings.fogDensity=dark?.043f:.026f;
            player.view.backgroundColor=RenderSettings.fogColor;
            player.view.clearFlags=CameraClearFlags.Skybox;
            moon.SetActive(!dark);
            var props=new MaterialPropertyBlock();
            props.SetColor("_BaseColor",dark?new Color(.34f,.39f,.48f):new Color(.45f,.49f,.62f));
            foreach(var r in player.visual.GetComponentsInChildren<Renderer>())r.SetPropertyBlock(props);
        }
        public void SetDoor(float fraction){
            leaves[1].localRotation=Quaternion.Euler(0,78*fraction,0);
            blocker.SetActive(fraction<.82f);
        }
        public void SetLevel(int dest,bool descending){
            EnterLevel(dest,descending);
            SaveEntry(level*2+(descending?1:0));
        }
        void EnterLevel(int dest,bool descending,bool beforeWardDoor=false,bool atNeurology=false,bool atScopeTwo=false,bool atScopeExit=false,bool atFilm=false){
            arrivalFrom=-1;
            ActivateLevel(dest);
            bool northLanding=descending||dest!=0;
            var entry=northLanding?new Vector3(1,.03f,39.35f):new Vector3(0,.03f,2.34f);
            if(atFilm){
                entry=filmStand;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(atScopeTwo||atScopeExit){
                var door=atScopeExit?scopeExit:scopeHall;
                entry=door.transform.position+Vector3.left*(atScopeExit?1.15f:1.06f)+Vector3.up*.01f;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(atNeurology){
                // Resume on the corridor side, facing into the room, clear of the puzzle trigger.
                var face=barricades[neuroDoor].face;
                entry=PryStand(face);
                neuroDoor.Swing(1,-1);
                northLanding=false;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(beforeWardDoor){
                var door=stairDoors[dest];
                door.Swing(0,1);
                entry=new Vector3(door.transform.position.x,.03f,door.transform.position.z+1.1f);
            }
            player.Teleport(entry);
            if(northLanding){
                player.yaw=atFilm?90:atScopeTwo||atScopeExit?270:180;
                player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            }
            SetAtmosphere(true);Physics.SyncTransforms();
        }
        public bool PatientGimmickCleared {get;private set;}
        // Connect only the success event of the patient encounter.
        public void CompletePatientGimmick(){
            if(PatientGimmickCleared)return;
            SetPatientGimmick(true);
            SaveEntry(afterEmergencyCheckpoint);
        }
        void SetPatientGimmick(bool cleared){
            PatientGimmickCleared=cleared;
            wreck?.SetBroken(cleared);
            if(patientActor!=null)patientActor.root.gameObject.SetActive(!cleared);
            foreach(var monster in floors[0].GetComponentsInChildren<WardMonster>(true)){
                if(monster.voice==WardVoice.WardPatient&&!monster.showcase)
                    monster.gameObject.SetActive(cleared);
            }
        }
        Transform arm,elbow,hand,index,little;
        float reach;
        public bool Entered=>open;
        public float ContactError{get;private set;}
        public float Reach=>reach;
        Vector3 Handle=>lockerPivot?lockerPivot.TransformPoint(.70f,1.05f,-.056f):leaves[1].TransformPoint(-1.242f,1.195f,-.088f);
        IEnumerator Establish(){
            InSequence=true;
            player.SetPlayerVisible(true);
            player.Animate("Idle",0);
            player.flashlight.enabled=false;
            // End on the actual shoulder camera so the handoff doesn't change framing.
            player.PlaceCamera(0);
            var cam=player.view.transform;
            var end=cam.position;
            var rotation=cam.rotation;
            var start=new Vector3(.82f,1.62f,-18.5f);
            var startRotation=Quaternion.Euler(-18,0,0);
            cam.SetPositionAndRotation(start,startRotation);
            yield return WaitForStart();
            if(loadFromTitle){Restart(EntryMode.Load);yield break;}
            for(float t=0;t<2.65f;t+=Time.deltaTime){
                float k=Mathf.SmoothStep(0,1,t/2.65f);
                cam.SetPositionAndRotation(Vector3.Lerp(start,end,k),Quaternion.Slerp(startRotation,rotation,k));
                yield return null;
            }
            player.flashlight.enabled=player.lightOn;InSequence=false;
        }
        // Match the animated arm to the rotating bar, using the actual imported finger bases.
        void LateUpdate(){
            FlushProgress();
            UpdateChaseMusic();
            TrackPulseHealth();
            if(level==1&&corridorPatients!=null){
                PoseCorridor();
                if(gripped)return;
            }
            if(intruder&&intruder.gameObject.activeSelf){PoseNeuroSpider();return;}
            if(spiderIntro!=null){spiderIntro.Pose();return;}
            if(lounge!=null){PoseLoungePlayer();return;}
            if(onTitle){PoseTitleIdle();return;}
            if(inspectingItem)RenderItemView();
            if(InFlashback){
                if(bedroom&&bedroom.gameObject.activeSelf)PoseInRoom();
                if(!roomSelection&&selectionOutline)ReleaseSelectionOutline();
                return;
            }
            CheckLoungeToys();
            PoseHospitalInteraction();
            // The cutscene owns the rig. Fit the held item after the flinch or fall moves the wrist.
            if((sujinActive||crawlerScene)&&player.Tool!=0)player.FitToolToHand();
            if(crawlerScene){player.DrawBedImpact();PoseWindowTaunt();}
        }
        void PoseHospitalInteraction(){
            if(barricade!=null){barricade.Apply();return;}
            if(filmRig!=null){PoseFilmFight();return;}
            if(braceReach>0){BraceHand();return;}
            if(pushPose!=null){pushPose.PushDoctor(pushTime,pushReach);return;}
            if(holdingMobile){PoseMobile();return;}
            if(throwingWarden){PoseWardenThrow();return;}
            if(pawnReach>0||pawnBend>0){PosePawnPickup();return;}
            if(tumble!=null){tumble.Pose(tumbleTime);return;}
            if(parkReach>0){PoseParkPickup();return;}
            if(prying){PosePry();return;}
            if(selectionOutline&&!InspectingSafe&&!ViewingBoard&&(BlockInput||neuroPick!=null||!focus.mesh))
                ReleaseSelectionOutline();
            if(flinch>0){PoseFlinch();return;}
            if(mapReach>0){PoseMapPickup();return;}
            if(Ringing||grasp>0)PosePhone();
            if(reach<=0)return;
            var axis=((index.position+little.position)*.5f-hand.position).normalized;
            var face=Vector3.Cross(axis,index.position-little.position).normalized;
            var normal=lockerPivot?lockerPivot.forward:leaves[1].forward;
            var palm=Quaternion.LookRotation(normal,Vector3.up);
            var final=palm*Quaternion.Inverse(Quaternion.LookRotation(face,axis))*hand.rotation;
            var turn=Quaternion.Slerp(hand.rotation,final,reach);
            var goal=Vector3.Lerp(hand.position,Handle-normal*.046f-Vector3.up*.054f,reach);
            PoseRightArm(goal,turn,new Vector3(.57f,-1,-.22f));
            ContactError=Vector3.Distance(hand.position+normal*.046f+Vector3.up*.054f,Handle);
        }
        void PoseRightArm(Vector3 goal,Quaternion turn,Vector3 pole)=>SolveArm(arm,elbow,hand,goal,turn,pole);
        static void SolveArm(Transform arm,Transform elbow,Transform hand,Vector3 goal,Quaternion turn,Vector3 pole){
            var origin=arm.position;
            float a=Vector3.Distance(origin,elbow.position),b=Vector3.Distance(elbow.position,hand.position);
            float d=Mathf.Clamp((goal-origin).magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            var forward=(goal-origin).normalized;
            float along=(d*d+a*a-b*b)/(2*d);
            var bend=Vector3.ProjectOnPlane(pole,forward).normalized;
            var joint=origin+forward*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            arm.rotation=Quaternion.FromToRotation(elbow.position-origin,joint-origin)*arm.rotation;
            elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,goal-elbow.position)*elbow.rotation;
            hand.rotation=turn;
        }
        bool NearEntrance(){
            var p=player.transform.position;
            return !open&&level==0&&Mathf.Abs(p.z+.71f)<=DoorReach&&Mathf.Abs(p.x)<1.43f&&player.view.transform.forward.z>.24f;
        }
        public bool AtEntrance()=>NearEntrance()&&!player.Crouched&&!player.Busy&&!InSequence;
        public IEnumerator Enter(){
            if(open||InSequence)yield break;
            InSequence=true;player.ShowEquipment(false);player.Animate("Idle");
            // Editor checks that exercise just the hospital entrance have no movement input.
            if(ReadControls)yield return Flashback();
            opening.Begin(player);
            while(opening.Active)yield return null;
            var cam=player.view.transform;
            var start=player.transform.position;
            Vector3 stop=new Vector3(.014f,.013f,-1.199f);
            var duration=Mathf.Max(.18f,Vector3.Distance(start,stop)/1.12f);
            player.Animate("Walk",.12f);
            player.animationPlayer["Walk"].speed=1;
            for(float time=0;time<duration;time+=Time.deltaTime){
                float k=time/duration;
                player.transform.position=Vector3.Lerp(start,stop,k);
                var walk=Quaternion.LookRotation(Vector3.ProjectOnPlane(stop-start,Vector3.up).normalized+Vector3.forward*.001f);
                player.transform.rotation=Quaternion.Slerp(walk,Quaternion.identity,Mathf.SmoothStep(0,1,(k-.58f)/.42f));
                cam.position=Vector3.Lerp(new Vector3(1.41f,1.53f,-4.51f),new Vector3(1.26f,1.43f,-2.17f),k);
                cam.LookAt(Vector3.Lerp(player.transform.position+Vector3.up*1.18f,Handle,k*.66f));
                yield return null;
            }
            player.transform.SetPositionAndRotation(stop,Quaternion.identity);
            player.Animate("Interact",.12f);
            bool click=false,pushing=false;
            openingDoor=true;
            var entry=stop;
            float Ease(float t)=>Mathf.SmoothStep(0,1,t);
            for(float t=0;t<2.02f;t+=Time.deltaTime){
                // The latch and hinge share one recording, starting at hand contact.
                if(t>=.42f&&!click){cues.PlayOneShot(entrance,.60f);click=true;}
                if(t>.66f&&!pushing){pushing=true;player.Animate("Walk",.18f);}
                float progress=Ease((t-.64f)/1.37f);
                SetDoor(progress);reach=Ease(t/.42f)*(1-Ease((t-1.23f)/.26f));
                var follow=Handle-new Vector3(.185f,1.182f,.401f);
                entry=Vector3.Lerp(follow,new Vector3(.69f,.013f,.31f),Ease((t-1.24f)/.72f));
                player.transform.position=entry;
                canopy.enabled=!(t>.83f&&t<1.11f||t>1.33f&&t<1.43f);
                cam.position=Vector3.Lerp(new Vector3(1.26f,1.43f,-2.17f),new Vector3(1.09f,1.65f,-1.84f),progress);
                cam.LookAt(Vector3.Lerp(Handle,entry+new Vector3(0,1.29f,1.56f),Ease((t-1.1f)/.88f)));
                yield return null;
            }
            openingDoor=false;reach=0;SetDoor(1);canopy.enabled=true;
            for(float t=0;t<1.71f;t+=Time.deltaTime){
                float k=t/1.71f;
                var pos=Vector3.Lerp(entry,new Vector3(.50f,.013f,2.23f),k);
                player.transform.position=pos;
                cam.position=pos+new Vector3(.4f,1.64f,-2.14f);
                cam.LookAt(pos+new Vector3(.20f,1.25f,2.6f));
                if(!inside&&pos.z>.35f){
                    SetAtmosphere(true);
                    StartRinging();
                }
                yield return null;
            }
            player.Teleport(new Vector3(.50f,.013f,2.23f));
            player.ShowEquipment(false);
            yield return ReceptionCall();
            FinishReceptionCall(true);
        }
        enum WashroomVisit { None, WomenOnly, MenVisited }
        WashroomVisit washroomVisit;
        bool CheckWashrooms(){
            if(!Entered||washroomVisit==WashroomVisit.MenVisited||BlockInput)return false;
            // All four floors share the west washrooms. Count entry only once the
            // player's center is a capsule radius beyond the wall at x = -8.
            var pos=floors[level].transform.InverseTransformPoint(player.transform.position);
            if(pos.x> -8.26f||pos.x< -16||pos.z<=0||pos.z>=10)return false;
            bool mens=pos.z<5;
            if(mens?player.Busy:washroomVisit==WashroomVisit.WomenOnly)return false;
            bool menFirst=washroomVisit==WashroomVisit.None;
            washroomVisit=mens?WashroomVisit.MenVisited:WashroomVisit.WomenOnly;
            progress.washrooms=(int)washroomVisit;
            MarkProgressChanged();
            if(!mens)return false;
            opening.Begin(player,menFirst?ArrivalDialogue.Scene.MensRoomFirst:ArrivalDialogue.Scene.MensRoomAfterWomens);
            return true;
        }
        bool ending,clearedDemo,returningFromEnding;
        float endingStarted;
        void ShowEnding(bool clear){
            if(ending)return;
            ending=true;
            if(mainsHum)mainsHum.Stop();
            StopWardenMusic();
            clearedDemo=clear;
            endingStarted=Time.unscaledTime;
            InSequence=true;
            Resume(true);
        }
        void ReturnFromEnding(){
            if(returningFromEnding)return;
            returningFromEnding=true;
            Restart(!clearedDemo&&saveStore.HasSave?EntryMode.Load:EntryMode.NewGame);
        }
        void Update(){
            if(sketch!=null)return;
            if(level==1)UpdateUpperLights(lightsSinceEntry+=Time.deltaTime);
            var k=Keyboard.current;
#if !HORORA_DEMO
            if(Entered&&!onTitle&&!ending&&!InFlashback&&!BlockInput){
                UpdateStairs();
                if(!InSequence)CheckGrip();
                if(level==1&&!InSequence)CheckBarricade();
                if(level==1&&!InSequence)CheckFilmRoom();
            }
#endif
            if(guidePage!=0){UpdateSurvivalGuide(k);return;}
            if(EatingCheese&&!paused)UpdateCheese();
            if(player.hp<=0&&Entered&&!onTitle&&!ending&&!watcherStrike)ShowEnding(false);
            if(ending){
                UpdateEndingInput(k,clearedDemo,Time.unscaledTime-endingStarted);
                return;
            }
            if(oxygenSequence||gripped)return;
            float z=player.transform.position.z,x=player.transform.position.x;
            if(!InFlashback)AmbienceFrame(Time.deltaTime);
            // Keep the rain around the active floor as the trees and terrain move down.
            float rainHeight=Mathf.Repeat(11-Time.time*9.8f,11);
            for(int i=0;i<rain.Length;i++){
                var pos=rain[i].position;
                pos.y=rainHeight-(i%2)*11;
                rain[i].position=pos;
            }
            if(k==null)return;
            if(onTitle){
#if !HORORA_DEMO
                if(page==0&&!startRequested&&ReadControls&&HandleCheats(k))return;
#endif
                TitleInput(k);return;
            }
            if(scopeView!=ScopeView.None&&!InventoryOpen){
                if(scopeView==ScopeView.Pin)UpdateScopePin(k);
                return;
            }
            if(powerPadOpen){UpdatePowerPad(k);return;}
            if(inspectingItem){UpdateItemView(k);return;}
            if(openSheet.HasValue){
                if(k.escapeKey.wasPressedThisFrame)CloseSheet();
                else if(openSheet==RecordId.TrialReport)ScrollReadingPage(k,trialReport);
                else if(openSheet is RecordId.ParkJournal or RecordId.RoomOrder)ScrollReadingPage(k);
                return;
            }
            if(labView!=LabView.None){UpdateLabView(k);return;}
            if(scopeView==ScopeView.Pin){HandleInventory(k);return;}
            if(BrowsingLoot&&ReadControls&&!opening.BlocksInput&&HandleInventory(k))return;
            if(ViewingBoard){
                if(opening.BlocksInput)opening.Frame(ReadControls);
                else UpdateBoard(k);
                return;
            }
#if !HORORA_DEMO
            if(ReadControls&&HandleCheats(k))return;
#endif
            if(InFlashback){
                if(opening.BlocksInput)opening.Frame(ReadControls);
                else if(exploring&&ReadControls){
                    if((InventoryOpen||!paused)&&HandleInventory(k))return;
                    HandleMenu(k);
                }
                return;
            }
            if(opening&&opening.BlocksInput){opening.Frame(ReadControls);return;}
            if(!ReadControls)return;
            if(neuroPick!=null){NeuroChoiceInput(k);return;}
            if(!InSequence&&!Hidden&&HandleInventory(k))return;
            if((!InSequence||Hidden)&&HandleMenu(k))return;
            if(InSequence)return;
            if(!BlockInput&&ResumeCrawlerEncounter())return;
            if(!BlockInput&&Down(Key.C))EatCheese();
            if(level==0&&inside!=(z>.35f))SetAtmosphere(z>.35f);
            CheckHallBlocks();
            CheckStorageEntry();
            CheckGeneratorEntry();
            CheckScopeCrossings();
            ScanInteractions();
        }
        float quickSaveUntil;
        Texture2D quickSaveIcon;
        [System.NonSerialized] GUIStyle quickSaveLabel;
        void DrawQuickSave(){
            float remaining=quickSaveUntil-Time.unscaledTime;
            if(remaining<=0||Event.current.type!=EventType.Repaint)return;
            if(!quickSaveIcon)quickSaveIcon=Resources.Load<Texture2D>("HororaQuickSave");
            quickSaveLabel??=new GUIStyle(style){
                font=Resources.Load<Font>("Pretendard-Medium"),fontSize=18,
                alignment=TextAnchor.MiddleLeft,padding=new RectOffset(),wordWrap=false
            };
            const string message="퀵 세이브중...";
            float alpha=Mathf.Clamp01(remaining/.3f);
            float right=uiBounds.xMax-24,y=uiBounds.yMin+42;
            var label=new Rect(right-135,y-18,108,36);
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTexture(new Rect(label.x-56,y-20,46,40),quickSaveIcon,ScaleMode.ScaleToFit);
            OptionText(new Rect(label.x+1,label.y+1,label.width,label.height),message,quickSaveLabel,new Color(0,0,0,.9f*alpha));
            OptionText(label,message,quickSaveLabel,new Color(1,1,1,alpha));
            // Clockwise dotted trail, independent of the character icon.
            for(int i=0;i<10;i++){
                float angle=(Time.unscaledTime*1.2f-i*.1f)*2*Mathf.PI;
                float size=4-i*.18f;
                var dot=new Rect(right-10+8*Mathf.Cos(angle)-size/2,y+8*Mathf.Sin(angle)-size/2,size,size);
                var tint=new Color(1,.58f,.67f,alpha*(1-i*.09f));
                GUI.DrawTexture(dot,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,size/2);
            }
        }
        void OnGUI(){
            if(sketch!=null){DrawFloorMap();return;}
            if(printingPhoto){DrawPrint();return;}
            if(gripped&&!ending){
                DrawGripBubble();
                if(showGripGauge)GripGauge.Draw((float)gripClicks/gripTaps,gripPull);
                return;
            }
            if(!paused&&!onTitle&&!oxygenSequence)DrawBiteBlood();
            if(!ending&&!cheatsOpen&&whisper>0){DrawWhisper();return;}
            if(!ending&&!cheatsOpen&&yelpScale>0){DrawYelp();return;}
            if(InSequence&&WaitAtFilmDoor&&Time.unscaledTime<quickSaveUntil&&!paused){
                float saveScale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
                if(saveScale>0){
                    var prior=GUI.matrix;
                    GUI.matrix=Matrix4x4.Scale(new Vector3(saveScale,saveScale,1));
                    uiBounds=new Rect(0,0,Screen.width/saveScale,Screen.height/saveScale);
                    DrawQuickSave();
                    GUI.matrix=prior;
                }
            }
            if(scopeView==ScopeView.None&&!ending&&!InFlashback&&!onTitle&&!cheatsOpen&&((InSequence&&!Hidden&&!InspectingSafe&&!wardenKnockback)||opening&&opening.Active))return;
            if(style==null){
                if(!uiFont)uiFont=Font.CreateDynamicFontFromOSFont("Malgun Gothic",20);
                style=new GUIStyle(GUI.skin.label){font=uiFont,fontSize=18,alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white},hover={textColor=Color.white}};
            }
            // Keep the 1280 x 720 layout centered without stretching text on wider screens.
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            if(scale<=0)return;
            var offset=new Vector3((Screen.width-1280*scale)*.5f,(Screen.height-720*scale)*.5f,0);
            uiBounds=new Rect(-offset.x/scale,-offset.y/scale,Screen.width/scale,Screen.height/scale);
            GUI.matrix=Matrix4x4.TRS(offset,Quaternion.identity,new Vector3(scale,scale,1));
            GUI.color=GUI.contentColor=Color.white;
            if(ending){DrawEnding(clearedDemo,Time.unscaledTime-endingStarted);return;}
            if(guidePage!=0){DrawSurvivalGuide();return;}
            if(InFlashback&&!paused){DrawFlashback();return;}
            if(onTitle){
                if(page==0&&!cheatsOpen)DrawTitle();else Menu();
                return;
            }
            if(scopeView!=ScopeView.None&&!InventoryOpen){DrawScopeTerminal();return;}
            if(powerPadOpen){DrawPowerPad();return;}
            if(inspectingItem){DrawItemView();return;}
            if(openSheet.HasValue){
                SafeRect(uiBounds,new Color(.006f,.009f,.008f,.86f));
                if(openSheet==RecordId.TrialReport)DrawReadingPage(trialReport);
                else if(openSheet is RecordId.ParkJournal or RecordId.RoomOrder)DrawReadingPage();
                else if(openSheet==RecordId.SurgeonNotice)DrawSurgeonNotice();
                else if(openSheet==RecordId.GuardPhoto)GUI.DrawTexture(new Rect(160,44,960,640),rosterArt,ScaleMode.ScaleToFit);
                else GUI.DrawTexture(new Rect(350,12,580,696),SheetArt(openSheet.Value),ScaleMode.ScaleToFit);
                DrawSafeExit();
                return;
            }
            if(labView!=LabView.None){DrawLabView();return;}
            if(InventoryOpen){DrawInventory();return;}
            if(ViewingBoard){
                DrawSelectionOutline();
                DrawSafeExit();
                DrawAcquisition();
                if(hoveredPaper)KeyPrompt(PromptAction.Inspect,uiBounds.yMax-38f);
                return;
            }
            if(mapOpen){DrawFloorMap();return;}
            if(Hidden&&!paused){DrawSlit();return;}
            if(paused){Menu();return;}
            if(InspectingSafe){DrawSafe();return;}
            DrawPulse();
            DrawPatientHealth();
            DrawBossHealth();
            if(wardenKnockback)return;
            DrawCheeseBubble();
            player.DrawToolbelt(style,uiBounds);
            DrawQuickSave();
            if(Time.time<readerNoticeUntil)GUI.Label(new Rect(390,58,500,36),"아무 효과가 없었다.",style);
            else DrawAcquisition();
            if(neuroPick!=null){
                if(preview>=0)KeyPrompt(PromptAction.Place);
                DrawActionButton("취소",escape:true);
            }
            else DrawWorldFocus();
        }
    }
}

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
        bool InputPaused=>Time.frameCount==resumeFrame||paused||(opening&&opening.BlocksInput);
        public bool BlockInput=>InSequence||InputPaused;
        // These animations own the player camera, not the simulation. A forced locker
        // extraction and the scripted sequences after a door swing still own both.
        internal bool MonsterSequence=>FlowerGame||InSequence&&!movingDoor&&pushPose==null&&(!Sheltering||LockerHunter);
        internal bool BlockMonsters=>MonsterSequence||InputPaused;
        bool paused,open,inside;
        float wet=1;
        float rainGain=1;
        bool openingDoor;
        AudioClip entrance;
        public const float ReturnLine=-20.35f;
        public void TurnNotice(){opening.Begin(player,ArrivalDialogue.Scene.TurnBack);}
        readonly HospitalSceneAssets sceneAssets=new();
        readonly HospitalHud hud=new();
        readonly HospitalPulse health=new();
        GUIStyle style=>hud.Style;
        Rect uiBounds=>hud.Bounds;
        public AudioClip wind,swish,blow;
        DoorAudio doorAudio;
        void OnEnable(){
            RemoveBreachLights();
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=RenderRoomOutline;
            entrance=Resources.Load<AudioClip>("Foley/Entrance");
            doorAudio??=new DoorAudio();
        }
        void Start(){
            UpdateWallClocks();
            settings=new HospitalSettings(values,Brightness);
            settings.Load();
            RefreshGameTitle();
            GameText.Changed+=RefreshLanguage;
            LoadKeys();StartAmbience();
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
            PrepareElevators();
            PrepareRoomSigns();
            PreparePharmacy();
            PreparePharmacyNote();
            StartEntry();
        }
        bool suppressMouseSprint;
        void Resume(bool pause){
            if(paused&&!pause&&Mouse.current?.rightButton.isPressed==true)suppressMouseSprint=true;
            Time.timeScale=pause?0f:1f;
            PauseMusic(battleMusic,pause);
            PauseMusic(scopeVoice,pause);
            PauseMusic(boothRattle,pause);
            if(counter)PauseMusic(counter.voice,pause);
            PauseMusic(bedroomMusic,pause);
            if(!ending)PauseMusic(chaseMusic,pause);
            paused=pause;
            bool showCursor=pause||(onTitle&&!startRequested);
            Cursor.lockState=showCursor?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=showCursor;
        }
        void OnDestroy(){
            ReleaseSuhyeonMaterials();
            ReleaseSymbolFrame();
            FlushProgress();
#if UNITY_EDITOR
            reviewing=false;
#endif
            ReleaseSujinFx();
            filmDebris?.Release();
            wreck?.Release();
            storageWreck?.Release();
            patientActor?.Release();
            ReleaseSelectionOutline();
            ReleaseStaffBadge();
            ReleaseTrialDisplay();
            ReleaseInjectionRoom();
            ReleaseTray();
            GameText.Changed-=RefreshLanguage;
            localizedPrint.Clear();
            sceneAssets.Release();
            settings?.Release();
            if(paused)Time.timeScale=1;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
#if !HORORA_DEMO
        void ChangeOutfit(){
            // Register the new renderers with the room lighting and outline
            // cache once, even when the first change happens inside the flat.
            if(player.OutfitBody){player.ToggleOutfit();return;}
            outlineOccluders=null;
            room?.RestoreCharacter();
            try{player.ToggleOutfit();}
            finally{room?.LightCharacter(player.visual);}
        }
#endif
        public void SetAtmosphere(bool dark){
            inside=dark;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            player.view.clearFlags=CameraClearFlags.Skybox;
            moon.SetActive(!dark);
            BlendAtmosphere(dark?1:0,player.visual.GetComponentsInChildren<Renderer>(),new MaterialPropertyBlock());
        }
        void BlendAtmosphere(float indoorBlend,Renderer[] skins,MaterialPropertyBlock props){
            ApplyBrightness(indoorBlend);
            RenderSettings.reflectionIntensity=Mathf.Lerp(.14f,.015f,indoorBlend);
            RenderSettings.fogColor=Color.Lerp(new Color(.008f,.013f,.028f),new Color(.005f,.009f,.014f),indoorBlend);
            RenderSettings.fogDensity=Mathf.Lerp(.026f,.043f,indoorBlend);
            player.view.backgroundColor=RenderSettings.fogColor;
            props.SetColor("_BaseColor",Color.Lerp(new Color(.45f,.49f,.62f),new Color(.34f,.39f,.48f),indoorBlend));
            foreach(var r in skins)r.SetPropertyBlock(props);
        }
        public void SetDoor(float fraction){
            leaves[1].localRotation=Quaternion.Euler(0,78*fraction,0);
            blocker.SetActive(fraction<.82f);
        }
        public bool PatientGimmickCleared {get;private set;}
        // Connect only the success event of the patient encounter.
        public void CompletePatientGimmick(){
            if(PatientGimmickCleared)return;
            SetPatientGimmick(true);
            SaveEntry(Checkpoint.AfterEmergency);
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
            FlushProgress(force:false);
            UpdateChaseMusic();
            player.TickPoison(BlockMonsters?0:Time.deltaTime);
            health.Track(player.hp);
            SuhyeonIdle();
            if(level==1&&corridorPatients!=null){
                PoseCorridor();
                if(gripped)return;
            }
            if(intruder&&intruder.gameObject.activeSelf){PoseNeuroSpider();return;}
            if(silkScene!=null){silkScene();return;}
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
            if((sujinActive||crawlerScene||(tumble!=null&&!wardenKnockback))&&player.Tool!=0)player.FitToolToHand();
            if(crawlerScene){player.DrawBedImpact();PoseWindowTaunt();}
        }
        internal bool PosesHair=>HoldingMobile || AtTrialDesk || (trialComputerScene && barricade!=null);

        void PoseHospitalInteraction(){
            if(surgeonHold!=null){PoseSurgeonHold();return;}
            if(trialSeat!=null){
                // Legacy Animation can restore Idle even at timeScale zero.
                // Start from that same frame so desk IK never accumulates.
                if(paused)player.animationPlayer.Sample();
                trialSeat.Apply();
                player.DrapeTails();
                return;
            }
            if(!player.TorchEquipped&&InSequence&&trialComputerScene)player.PoseFreeArm();
            if(recovery!=null){
                recovery.Apply();
                if(lungBrace>0)PoseLungRecoil();
                return;
            }
            if(surgeonDodge!=null){
                if(paused)return;
                if(doorPull>0)surgeonDodge.SlamDoors(doorPull,doorAngle,doorGap);
                else if(keyReach>0)surgeonDodge.GrabFloorKey(orthoDrop.position,keyReach);
                else if(startle+listen+braceWall>0)surgeonDodge.WallStartle(startle,listen,braceWall);
                else surgeonDodge.EvadeReach(dodgeArm,shieldFace);
                return;
            }
            if(lungBrace>0){PoseLungRecoil();return;}
            if(barricade!=null){
                barricade.Apply();
                if(trialComputerScene)player.DrapeTails();
                return;
            }
            if(filmLookUp>0){
                head.rotation=Quaternion.AngleAxis(-31*filmLookUp,player.transform.right)*head.rotation;
            }
            if(filmRig!=null){
                PoseFilmFight();
                if(tauntTime>=0)PoseWindowTaunt();
                return;
            }
            if(filmLookUp>0)return;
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
                cam.position=Vector3.Lerp(new Vector3(1.26f,1.43f,-2.17f),new Vector3(1.09f,1.65f,-1.84f),progress);
                cam.LookAt(Vector3.Lerp(Handle,entry+new Vector3(0,1.29f,1.56f),Ease((t-1.1f)/.88f)));
                yield return null;
            }
            openingDoor=false;reach=0;SetDoor(1);
            // Keep the canopy steady. Let the exposure follow the walk through the doorway.
            var moonlight=moon.GetComponent<Light>();
            float outsidePower=moonlight.intensity;
            var skins=player.visual.GetComponentsInChildren<Renderer>();
            var tint=new MaterialPropertyBlock();
            var doorView=cam.rotation;
            try{
                for(float t=0;t<1.71f;t+=Time.deltaTime){
                    var pos=Vector3.Lerp(entry,new Vector3(.50f,.013f,2.23f),t/1.71f);
                    player.transform.position=pos;
                    // Ease inside the open glass leaf before panning towards reception.
                    cam.position=pos+new Vector3(Mathf.Lerp(.4f,.12f,Ease(t/1.32f)),1.64f,-2.14f);
                    var look=Quaternion.LookRotation(pos+new Vector3(.20f,1.25f,2.6f)-cam.position);
                    cam.rotation=Quaternion.Slerp(doorView,look,Ease(t/.42f));
                    if(!inside&&pos.z>.35f){
                        inside=true;
                        StartRinging();
                    }
                    float blend=Ease(t/1.71f);
                    moonlight.intensity=outsidePower*(1-blend);
                    BlendAtmosphere(blend,skins,tint);
                    yield return null;
                }
            }finally{
                moon.SetActive(!inside);
                moonlight.intensity=outsidePower;
                BlendAtmosphere(inside?1:0,skins,tint);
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
            StopBattleMusic();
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
        int wallClockSecond=-1;
        void UpdateWallClocks(){
            // Share the same local second across floors, even during pauses and long loads.
            var now=System.DateTime.Now;
            int seconds=(now.Hour%12)*3600+now.Minute*60+now.Second;
            if(seconds==wallClockSecond)return;
            wallClockSecond=seconds;
            Shader.SetGlobalVector("_HospitalClockTurns",
                new Vector4(seconds/43200f,seconds%3600/3600f,now.Second/60f,0));
        }

        void Update(){
            UpdateWallClocks();
            if(suppressMouseSprint&&(Mouse.current?.rightButton.isPressed!=true||Mouse.current.rightButton.wasPressedThisFrame))
                suppressMouseSprint=false;
            if(sketch!=null||matching!=null)return;
            if(level==1)UpdateUpperLights(lightsSinceEntry+=Time.deltaTime);
            var k=Keyboard.current;
#if !HORORA_DEMO
            UpdateBoothRattle();
            if(Entered&&!onTitle&&!ending&&!InFlashback&&!BlockInput&&!FlowerGame){
                UpdateStairs();
                if(!InSequence)CheckGrip();
                if(level==1&&!InSequence)CheckBarricade();
                if(level==1&&!InSequence)CheckFilmRoom();
                if(level==1&&!InSequence)CheckLungRoom();
                if(level==1&&!InSequence)CheckChildSearch();
                if(level==1&&!InSequence)CheckFlowerHall();
            }
#endif
            if(forcedClinicMap){if(ReadControls)HandleMapInput(k);return;}
            if(guidePage!=0){UpdateSurvivalGuide(k);return;}
            if(EatingCheese&&!paused)UpdateCheese();
            if(player.hp<=0&&Entered&&!onTitle&&!ending&&!watcherStrike&&!surgeonSeizing)ShowEnding(false);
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
            if(trialComputerOpen){UpdateTrialComputer(k);return;}
            if(viewingSamples){UpdateBloodSamples(k);return;}
            if(inspectingItem){UpdateItemView(k);return;}
            if(openSheet.HasValue){UpdateOpenSheet(k);return;}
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
#if !HORORA_DEMO
                    if(!paused&&!InventoryOpen&&Time.frameCount!=resumeFrame&&Down(Key.T))ChangeOutfit();
#endif
                    HandleMenu(k);
                }
                return;
            }
            if(opening&&opening.BlocksInput){opening.Frame(ReadControls);return;}
            if(!ReadControls)return;
            if(neuroPick!=null){NeuroChoiceInput(k);return;}
            if(!BlockInput&&CheckDressingRoute())return;
            if(!InSequence&&!Hidden&&HandleInventory(k))return;
            if((!InSequence||Hidden)&&HandleMenu(k))return;
            if(InSequence)return;
            if(!BlockInput&&Down(Key.C))EatCheese();
            if(FlowerGame)return;
#if !HORORA_DEMO
            if(!BlockInput&&!InventoryOpen&&Down(Key.T))ChangeOutfit();
#endif
            if(!BlockInput&&ResumeCrawlerEncounter())return;
            if(level==0&&inside!=(z>.35f))SetAtmosphere(z>.35f);
            CheckHallBlocks();
            CheckStorageEntry();
            CheckGeneratorEntry();
            CheckTreatmentEntry();
            CheckOrthopedicsEntry();
            if(CheckOrthoPlan())return;
            CheckScopeCrossings();
            ScanInteractions();
        }
        void OnGUI(){
            // Back is handled in Update. Don't let the same click press a newly exposed IMGUI control.
            var e=Event.current;
            if(e.button!=0&&e.type is EventType.MouseDown or EventType.MouseDrag or EventType.MouseUp){
                if(e.button==1&&e.type==EventType.MouseDown)GUIUtility.hotControl=0;
                return;
            }
            if(readingFarewell&&!paused&&!onTitle&&GameText.Language!=0){
                if(hud.Begin())DrawSketchCaption("다음에 또 놀아.");
                return;
            }
            if(DrawSceneOverlay())return;
            if(!hud.Begin())return;
            if(DrawCurrentScreen())return;
            DrawGameplayHud();
        }

        // Cutscene effects are drawn in screen coordinates before the scaled UI.
        bool DrawSceneOverlay(){
            if(orthoMap||silkChoices is {Length:>0}){
                if(hud.Begin()){
                    if(orthoMap)DrawFloorMap();
                    else DrawChoiceList(silkPanel,silkChoices,silkIndex);
                }
                return true;
            }
            if(trialComputerScene&&inspectingItem)return false;
            if(lungBound&&!ending){
                GripGauge.Draw((float)lungClicks/lungTaps,lungPull);
                return true;
            }
            if(showDressingKey){
                if(hud.Begin())SafeText(new Rect(370,590,540,46),dressingKeyName,26,Color.white);
                return true;
            }
            if(matching!=null){if(hud.Begin())DrawFloorMap();return true;}
            if(sketch!=null){DrawFloorMap();return true;}
            if(printingPhoto){DrawPrint();return true;}
            if(gripped&&!ending){
                DrawGripBubble();
                if(showGripGauge)GripGauge.Draw((float)gripClicks/gripTaps,gripPull);
                return true;
            }
            if(!paused&&!onTitle&&!oxygenSequence)DrawBiteBlood();
            if(!paused&&!ending&&surgeonHold is {show:true} rhythm){
                SurgeonRhythmUI.Draw(rhythm.progress,rhythm.keys,rhythm.hits,rhythm.failed,rhythm.flash);
                return true;
            }
            if(!ending&&!cheatsOpen&&whisper>0){DrawWhisper();return true;}
            if(!ending&&!cheatsOpen&&yelpScale>0){DrawYelp();return true;}
            if(InSequence&&WaitAtFilmDoor&&!paused)hud.DrawSequenceSave();
            // These sequences still accept the torch key while the rest of the HUD is hidden.
            if((figureBlackout||waitingForNeuroTorch)&&!paused&&!ending&&!onTitle&&!cheatsOpen){
                if(hud.Begin())DrawTorchTip();
                return true;
            }
            return scopeView==ScopeView.None&&!ending&&!InFlashback&&!onTitle&&!cheatsOpen&&
                ((InSequence&&!Hidden&&!InspectingSafe&&!wardenKnockback)||opening&&opening.Active);
        }

        bool DrawCurrentScreen(){
            if(ending){DrawEnding(clearedDemo,Time.unscaledTime-endingStarted);return true;}
            if(guidePage!=0){DrawSurvivalGuide();return true;}
            if(InFlashback&&!paused){DrawFlashback();return true;}
            if(onTitle){
                if(page==0&&!cheatsOpen)DrawTitle();else Menu();
                return true;
            }
            if(scopeView!=ScopeView.None&&!InventoryOpen){DrawScopeTerminal();return true;}
            if(powerPadOpen){DrawPowerPad();return true;}
            if(trialComputerOpen){DrawTrialComputer();return true;}
            if(viewingSamples){DrawBloodSamples();return true;}
            if(inspectingItem){DrawItemView();return true;}
            if(openSheet.HasValue){DrawOpenSheet();return true;}
            if(labView!=LabView.None){DrawLabView();return true;}
            if(InventoryOpen){DrawInventory();return true;}
            if(ViewingBoard){DrawBoardOverlay();return true;}
            if(mapOpen){DrawFloorMap();return true;}
            if(Hidden&&!paused){DrawSlit();return true;}
            if(paused){Menu();return true;}
            if(InspectingSafe){DrawSafe();return true;}
            return false;
        }

        int torchTipFrame=-2;
        float torchTipStart;
        internal void DrawTorchTip(){
            if(Event.current.type!=EventType.Repaint||player.lightOn||!player.TorchEquipped||player.hp<=0||
               !ReadControls||Keyboard.current==null||InputPaused)return;
            if(Time.frameCount>torchTipFrame+1)torchTipStart=Time.unscaledTime;
            torchTipFrame=Time.frameCount;
            float enter=Mathf.SmoothStep(0,1,(Time.unscaledTime-torchTipStart)/.2f);
            float right=uiBounds.xMax-32+12*(1-enter),y=uiBounds.center.y+54;
            var font=actionLabel??=InteractionLabel(24);
            actionText.text=Binding(Key.F);
            float width=Mathf.Max(38,Mathf.Ceil(font.CalcSize(actionText).x)+12);
            string key=actionText.text;
            actionText.text=GameText.Get("hud.turnOnFlashlight");
            float labelWidth=Mathf.Ceil(font.CalcSize(actionText).x);
            var label=new Rect(right-labelWidth,y-20,labelWidth,40);
            DrawKeycap(new Rect(label.x-width-12,y-19,width,38),key,21);
            GUI.contentColor=Color.black;
            GUI.Label(new Rect(label.x+1,label.y+2,label.width,label.height),actionText,font);
            GUI.contentColor=Color.white;
            GUI.Label(label,actionText,font);
        }

        void DrawGameplayHud(){
            health.DrawPulse(player,hud,sceneAssets);
            health.DrawPatientHealth(player,uiBounds,CurrentWardActors,filmLeft,filmRight,lungSpiders);
            DrawBossHealth();
            if(wardenKnockback)return;
            DrawCheeseBubble();
            player.DrawToolbelt(style,uiBounds);
            hud.DrawQuickSave();
            if(Time.time<readerNoticeUntil)HospitalHud.Label(new Rect(390,58,500,36),"아무 효과가 없었다.",style);
            else DrawAcquisition();
            if(neuroPick!=null){
                if(preview>=0)KeyPrompt(PromptAction.Place);
                DrawActionButton("취소",escape:true);
            }
            else DrawWorldFocus();
        }
    }
}

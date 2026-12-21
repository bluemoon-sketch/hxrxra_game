using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using System.Linq;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string options="Myeongsuk.settings.";
#if HORORA_DEMO
        // The full game can save upstairs. Keep the two sets of checkpoints independent.
        const string legacyCheckpoint="Myeongsuk.demo.entry";
#else
        const string legacyCheckpoint="Myeongsuk.entry";
#endif
        // Keep the original indices stable for existing preferences.
        const int displayMode=6,firstAudio=7;
        const string brightnessKey=options+"brightness";
        static readonly FullScreenMode[] displayModes={FullScreenMode.Windowed,FullScreenMode.ExclusiveFullScreen,FullScreenMode.FullScreenWindow};
        static readonly string[] names={"해상도","그래픽 품질","프레임 제한","화면 밝기","마우스 감도","수직 동기화",
            "화면 모드","전체 음량","BGM","효과음","환경음"};
        readonly int[] values={0,1,0,90,12,0,1,100,30,40,30};
        readonly int[] count={1,4,2,101,19,2,3,101,101,101,101};
        bool VSync=>values[5]!=0;
        Vector2Int[] sizes;
        ColorAdjustments exposure;
        UniversalRenderPipelineAsset pipeline;
        RenderPipelineAsset previous;
        int oldVsync,oldLimit;
        public float Sensitivity=>.2f+.1f*values[4];
        void LoadOptions(){
            oldVsync=QualitySettings.vSyncCount;oldLimit=Application.targetFrameRate;
            previous=QualitySettings.renderPipeline;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp){
                pipeline=Instantiate(urp);
                QualitySettings.renderPipeline=pipeline;
            }
            var profile=FindAnyObjectByType<Volume>().profile;
            if(!profile.TryGet(out exposure))exposure=profile.Add<ColorAdjustments>();
            // A fixed highlight rolloff. No metering or adaptation as props enter the frame.
            if(!profile.TryGet(out Tonemapping tone))tone=profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            if(profile.TryGet(out Bloom bloom))bloom.intensity.Override(.075f);
            var current=new Vector2Int(Screen.width,Screen.height);
            sizes=Screen.resolutions.Where(r=>r.width>=1024&&r.height>=576).Select(r=>new Vector2Int(r.width,r.height))
                .Append(current).Distinct().OrderBy(s=>s.x).ThenBy(s=>s.y).ToArray();
            count[0]=sizes.Length;
            var selected=new Vector2Int(PlayerPrefs.GetInt(options+"width",1600),PlayerPrefs.GetInt(options+"height",1024));
            values[0]=System.Array.IndexOf(sizes,selected);
            if(values[0]<0)values[0]=System.Array.IndexOf(sizes,current);
            // Preserve the old exposure range and move its neutral point from 50 to 90.
            int legacy=Mathf.Clamp(PlayerPrefs.GetInt(options+"3",10),0,20);
            values[3]=legacy<=10?legacy*9:80+legacy;
            for(int i=1;i<values.Length;i++){
                string key=i==3?brightnessKey:options+i;
                values[i]=Mathf.Clamp(PlayerPrefs.GetInt(key,values[i]),0,count[i]-1);
                if(i>=firstAudio)HospitalAudio.SetVolume((SoundBus)(i-firstAudio),values[i]);
            }
            ApplyOptions(sizes[values[0]]!=current||displayModes[values[displayMode]]!=Screen.fullScreenMode);
        }
        void ReleaseOptions(){
            if(pipeline){QualitySettings.renderPipeline=previous;Destroy(pipeline);}
            QualitySettings.vSyncCount=oldVsync;Application.targetFrameRate=oldLimit;
        }
        void Brightness(){
            float adjustment=(values[3]-90)/(values[3]<=90?90f:10f);
            // Lift shadow detail without overexposing the flashlight's hot spot.
            if(exposure)exposure.postExposure.Override((inside?-.86f:0)+adjustment*(adjustment>0?.65f:1.5f));
            var dim=inside?new Color(.069f,.089f,.115f):new Color(.018f,.023f,.037f);
            if(lockerPivot)dim=Color.Lerp(dim,new Color(.139f,.173f,.226f),shelterFill);
            RenderSettings.ambientLight=Color.Lerp(dim,new Color(.16f,.193f,.24f),adjustment)*(InDarkRoom?.004f:1f);
        }
        void SetOption(int i,int value){
            if(i==2&&VSync)return;
            value=i is 3 or 4||i>=firstAudio?Mathf.Clamp(value,0,count[i]-1):(value+count[i])%count[i];
            if(values[i]==value)return;
            values[i]=value;
            if(i==0){
                PlayerPrefs.SetInt(options+"width",sizes[values[0]].x);
                PlayerPrefs.SetInt(options+"height",sizes[values[0]].y);
            }else PlayerPrefs.SetInt(i==3?brightnessKey:options+i,values[i]);
            // Apply slider input live and flush preferences once on exit.
            if(i>=firstAudio)HospitalAudio.SetVolume((SoundBus)(i-firstAudio),value);
            else if(i==3)Brightness();
            else if(i!=4)ApplyOptions(i==0||i==displayMode);
        }
        void ApplyOptions(bool resize){
            var size=sizes[values[0]];
            if(resize)Screen.SetResolution(size.x,size.y,displayModes[values[displayMode]]);
            QualitySettings.vSyncCount=VSync?1:0;
            Application.targetFrameRate=VSync?-1:values[2]==0?60:30;
            if(pipeline){
                pipeline.renderScale=new[]{1.18f,1,.85f,.7f}[values[1]];
                pipeline.shadowDistance=new[]{30f,22f,16f,11f}[values[1]];
            }
            Brightness();
        }
        // 0..7 encode the four floors and their two entry directions.
        const int afterCallCheckpoint=8,afterEmergencyCheckpoint=9,afterExamKeyCheckpoint=10,guardKeyCheckpoint=11,pharmacyNoteCheckpoint=12,storageCheckpoint=13,generatorCheckpoint=14;
        const int upstairsGateCheckpoint=15,knightLandingCheckpoint=16,neurologyCheckpoint=17,scopeTwoCheckpoint=18,scopeExitCheckpoint=19,filmCheckpoint=20;
        // Older saves only have a checkpoint. Use its arrival area and leave the time unknown.
        static string LegacySaveLocation(int id)=>id switch{
            afterCallCheckpoint=>"1F "+LobbyName(0),
            afterEmergencyCheckpoint=>"1F "+roomNames[0,3],
            afterExamKeyCheckpoint=>"1F "+roomNames[0,7],
            guardKeyCheckpoint=>"1F "+roomNames[0,5],
            pharmacyNoteCheckpoint=>"1F "+roomNames[0,6],
            storageCheckpoint=>"1F "+roomNames[0,15],
            generatorCheckpoint=>"1F "+roomNames[0,12],
            upstairsGateCheckpoint=>"1F 계단",
            neurologyCheckpoint=>"2F 신경과 입구",
            scopeTwoCheckpoint=>"2F 제2내시경실",
            filmCheckpoint=>"2F 특수촬영실",
            scopeExitCheckpoint=>"2F 제1내시경실 앞 복도",
            2 or 3 or knightLandingCheckpoint=>"2F 계단",
            >=0 and <=7=>$"{id/2+1}F "+((id&1)==0?LobbyName(id/2):"계단"),
            _=>"???"
        };
        enum EntryMode { NewGame, Load, AfterCall, AfterEmergency, AfterExamKey, AfterGuardKeys, AfterPharmacyNote, EnterStorage, AfterWarden, EnterGenerator, UpstairsGate, Outpatient, AfterNeurologyBoards, EnterScopeTwo, ExitScopeOne, BraceFilm }
        enum StorageRoute { BeforePharmacy, VisitedPharmacy, EnteredStorage }
        StorageRoute storageRoute;
        bool enteredGenerator;

        void CheckGeneratorEntry(){
            if(enteredGenerator||level!=0||!Entered||!generatorDoor.Open)return;
            var p=floors[0].transform.InverseTransformPoint(player.transform.position);
            if(p.z<mapRooms[12].yMin+.25f||!mapRooms[12].Contains(new Vector2(p.x,p.z)))return;
            enteredGenerator=true;
            SaveEntry(generatorCheckpoint);
        }

        void CheckStorageEntry(){
            if(level!=0||!Entered||storageRoute==StorageRoute.EnteredStorage)return;
            var local=floors[0].transform.InverseTransformPoint(player.transform.position);
            var point=new Vector2(local.x,local.z);
            if(storageRoute==StorageRoute.BeforePharmacy){
                // The lobby scare can fire well before the player actually enters the pharmacy.
                if(!mapRooms[6].Contains(point)||point.y>mapRooms[6].yMax-.25f)return;
                storageRoute=StorageRoute.VisitedPharmacy;
                progress.storageRoute=(int)storageRoute;
                MarkProgressChanged();
            }else if(mapRooms[15].Contains(point)&&point.y>=mapRooms[15].yMin+.25f){
                SaveEntry(storageCheckpoint);
            }
        }

        static EntryMode nextEntry;
        HospitalSaveStore saveStore;
        HospitalSave progress=new();
        bool progressDirty;

        // Several discoveries can belong to one interaction. Flush them together, without
        // moving the respawn point or snapshotting unrelated live inventory changes.
        void MarkProgressChanged(){
            if(ReadControls&&progress.checkpoint>=0)progressDirty=true;
        }
        void FlushProgress(){
            if(!progressDirty||!ReadControls)return;
            progressDirty=false;
            saveStore.Commit(progress);
        }
        void OnApplicationPause(bool pausedBySystem){
            if(pausedBySystem)FlushProgress();
        }
        void OnApplicationQuit()=>FlushProgress();
        void SaveKnownLocks(){
            if(!ReadControls)return;
            progress.knownLocks=knownLocks.ToArray();
            MarkProgressChanged();
        }
        void SaveReleasedDoors(){
            if(!ReadControls)return;
            progress.releasedDoors=releasedDoors.ToArray();
            SaveKnownLocks();
        }
        void SaveTerminalHistory(){
            progress.inspectedTerminals=inspectedTerminals.ToArray();
            progress.hasTerminalHistory=true;
        }

        void SaveEntry(int id){
            if(!ReadControls)return;
            if(!symbolsPhoto){
                progress.photo=null;
                progress.pendingPhoto=null;
            }
            if(id is scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint)SaveScopeDoors();
            if(id==storageCheckpoint)storageRoute=StorageRoute.EnteredStorage;
            progress.map=HasMap?1:0;
            progress.staffBadge=HasStaffBadge?1:0;
            progress.parkBadge=HasParkBadge?1:0;
            SaveCheese();
            progress.rustyExamKey=HasRustyExamKey?1:0;
            progress.lab=lab.Save;
            SaveRecords();
            progress.pharmacy=PharmacyBroken?1:0;
            progress.storageRoute=(int)storageRoute;
            progress.clinicPeek=peekFinished?1:0;
            progress.clinicCross=clinicCross?1:0;
            progress.knownLocks=knownLocks.ToArray();
            progress.releasedDoors=releasedDoors.ToArray();
            SaveTerminalHistory();
            progress.knownHallBlocks=knownHallBlocks;
            progress.roomMarks=knownRoomMarks;
            progress.washrooms=(int)washroomVisit;
            progress.sujin=pawnLocation;
            progress.badgeBeforeSujin=badgeBeforeSujin?1:0;
            progress.mirror=markedPane;
            progress.clinicSafe=(int)safeState;
            progress.trialSafe=(int)trialState;
            SaveFuses();
            progress.bowlFilled=BowlFilled?1:0;
            progress.bloodChip=(int)chipState;
            progress.knight=hasKnight?1:0;
            progress.corridorGrip=escapedGrip?1:0;
            progress.landingBeds=bedsSeen?1:0;
            progress.patientGimmick=PatientGimmickCleared?1:0;
            progress.wardenGone=wardenGone?1:0;
            progress.neurology=neuroSave;
            progress.neuroSpider=neuroSeen?1:0;
            progress.thoracic=(int)crawlerLoot;
            progress.burstTubes=burstTubes;
            progress.filmDoor=(int)filmProgress;
            progress.watcher=watcherAwake&&id!=scopeTwoCheckpoint?1:0;
            progress.defeatedUpper=defeatedUpper;
            progress.patients=new HospitalSave.Patient[patientKinds.Length];
            for(int i=0;i<patientKinds.Length;i++){
                var kind=patientKinds[i];
                var spot=patientSpots[(int)kind];
                progress.patients[i]=new HospitalSave.Patient{
                    kind=kind,remaining=PatientRemaining(kind),placed=spot.HasValue,spot=spot.GetValueOrDefault()
                };
            }
            progress.lounge=LoungeSeen?1:0;
            var local=floors[level].transform.InverseTransformPoint(player.transform.position);
            progress.location=id is storageCheckpoint or generatorCheckpoint or neurologyCheckpoint or scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint?LegacySaveLocation(id):MapLocation(level,local);
            progress.savedAt=System.DateTime.Now.ToString("yy/MM/dd HH:mm",System.Globalization.CultureInfo.InvariantCulture);
            progress.checkpoint=id;
            progressDirty=false;
            if(!saveStore.Commit(progress))return;
            quickSaveUntil=Time.unscaledTime+2f;
        }
        void Restart(EntryMode mode){
            FlushProgress();
            nextEntry=mode;
            Resume(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        void StartEntry(){
            var mode=nextEntry;
            nextEntry=EntryMode.NewGame;
            saveStore=new HospitalSaveStore(HospitalSaveStore.Folder);
            var previousSave=saveStore.Open(legacyCheckpoint,startingCheese,patientKinds,ReadControls);
            if(mode==EntryMode.Load&&previousSave==null)mode=EntryMode.NewGame;
            // Title and new games must not mutate the previous slot before a real checkpoint.
            progress=mode==EntryMode.Load?previousSave:new HospitalSave();
            if(mode==EntryMode.NewGame)Time.timeScale=1;
            else Resume(false);
            // Only the cheat seeds progress. Loading the checkpoint keeps subsequent discoveries.
            bool exitSkip=mode==EntryMode.ExitScopeOne;
            bool filmSkip=mode==EntryMode.BraceFilm;
            bool reachedFilm=filmSkip||exitSkip;
            bool scopeTwoSkip=reachedFilm||mode==EntryMode.EnterScopeTwo;
            bool afterPry=scopeTwoSkip||mode==EntryMode.AfterNeurologyBoards;
            bool secondFloorSkip=afterPry||mode==EntryMode.Outpatient;
            bool firstFloorComplete=secondFloorSkip||mode==EntryMode.UpstairsGate;
            bool generatorSkip=firstFloorComplete||mode==EntryMode.EnterGenerator;
            bool pharmacySkip=generatorSkip||mode is EntryMode.AfterPharmacyNote or EntryMode.EnterStorage or EntryMode.AfterWarden;
            bool guardSkip=mode==EntryMode.AfterGuardKeys||pharmacySkip;
            bool examSkip=mode==EntryMode.AfterExamKey||guardSkip;
            int Progress(int value,int afterEmergency=0)=>mode switch{
                EntryMode.Load=>value,
                EntryMode.AfterEmergency=>afterEmergency,
                _ when examSkip=>afterEmergency,
                _=>0
            };
            int id=mode switch{
                EntryMode.BraceFilm=>filmCheckpoint,
                EntryMode.ExitScopeOne=>scopeExitCheckpoint,
                EntryMode.EnterScopeTwo=>scopeTwoCheckpoint,
                EntryMode.AfterNeurologyBoards=>neurologyCheckpoint,
                EntryMode.Outpatient=>knightLandingCheckpoint,
                EntryMode.UpstairsGate=>upstairsGateCheckpoint,
                EntryMode.EnterGenerator=>generatorCheckpoint,
                EntryMode.EnterStorage or EntryMode.AfterWarden=>storageCheckpoint,
                EntryMode.AfterPharmacyNote=>pharmacyNoteCheckpoint,
                EntryMode.AfterGuardKeys=>guardKeyCheckpoint,
                EntryMode.AfterExamKey=>afterExamKeyCheckpoint,
                _=>Progress(progress.checkpoint,afterEmergencyCheckpoint)
            };
            RestoreBurstTubes(Progress(progress.burstTubes));
            watcherAwake=reachedFilm||id!=scopeTwoCheckpoint&&Progress(progress.watcher)==1;
            if(reachedFilm)
                RestoreCheese(startingCheese+linenSpots.Length*cheesePerLoad+ultrasoundSpots.Length*ultrasoundPerLoad,
                    (1<<linenSpots.Length)-1,(1<<ultrasoundSpots.Length)-1);
            else if(firstFloorComplete)
                RestoreCheese(startingCheese+linenSpots.Length*cheesePerLoad,(1<<linenSpots.Length)-1);
            else
                RestoreCheese(mode==EntryMode.Load?progress.cheese:startingCheese,Progress(progress.linenCheese),Progress(progress.ultrasoundCheese));
            if(mode==EntryMode.Load)
                foreach(var patient in progress.patients){
                    if(System.Array.IndexOf(patientKinds,patient.kind)<0)continue;
                    int index=(int)patient.kind;
                    patientWakeAt[index]=Time.time+Mathf.Clamp(patient.remaining,0,WardMonster.PatientRespawnSeconds(patient.kind));
                    if(patient.placed)patientSpots[index]=patient.spot;
                }
            // The reception checkpoint predates the escape, even in saves with a stale flag.
            SetPatientGimmick(id!=afterCallCheckpoint&&Progress(progress.patientGimmick,1)==1);
            LoungeSeen=guardSkip||Progress(progress.lounge)==1;
            HasMap=Progress(progress.map,1)==1;
            SetStaffBadge(Progress(progress.staffBadge,1)==1);
            bool rusty=Progress(progress.rustyExamKey)==1;
            lab=examSkip?LabProgress.KeyRestored:LabProgress.Restore(Progress(progress.lab),rusty);
            RestoreRecords(mode==EntryMode.Load);
            filmProgress=exitSkip?FilmStage.Broken:filmSkip?FilmStage.Sheltered:(FilmStage)Progress(progress.filmDoor);
            RestoreGallery(mode==EntryMode.Load,exitSkip);
            if(mode==EntryMode.AfterEmergency||examSkip)records.Add(RecordId.Letter);
            if(examSkip){
                records.Add(RecordId.Reagents);
                records.Add(RecordId.Study);
            }
            if(guardSkip)records.Add(RecordId.Appeal);
            if(firstFloorComplete){
                records.Add(RecordId.DutyLog);
                records.Add(RecordId.GuardPhoto);
            }
            if(pharmacySkip)records.Add(RecordId.PharmacyNote);
            if(firstFloorComplete)records.Add(RecordId.MedicineMemo);
            if(generatorSkip)records.Add(RecordId.TrialReport);
            if(scopeTwoSkip){
                records.Add(RecordId.SurgeonNotice);
                records.Add(RecordId.TrialRecruitment);
                records.Add(RecordId.VisitingNotice);
                records.Add(RecordId.MissingSuhyeon);
                records.Add(RecordId.ParkJournal);
                if(exitSkip)records.Add(RecordId.RoomOrder);
            }
            storageRoute=(StorageRoute)Progress(progress.storageRoute);
            enteredGenerator=id is generatorCheckpoint or upstairsGateCheckpoint or knightLandingCheckpoint or neurologyCheckpoint or scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint;
            if(id==storageCheckpoint||enteredGenerator)storageRoute=StorageRoute.EnteredStorage;
            else if(storageRoute==StorageRoute.BeforePharmacy&&records.Contains(RecordId.PharmacyNote))
                storageRoute=StorageRoute.VisitedPharmacy;
            pharmacyNote.gameObject.SetActive(!records.Contains(RecordId.PharmacyNote));
            RestoreInjectionRoom(guardSkip||Progress(progress.parkBadge)==1);
            SetRustyExamKey(rusty);
            knownLocks.Clear();
            releasedDoors.Clear();
            inspectedTerminals.Clear();
            if(mode==EntryMode.Load){
                knownLocks.UnionWith(progress.knownLocks);
                releasedDoors.UnionWith(progress.releasedDoors);
            }else if(mode==EntryMode.AfterEmergency||examSkip)knownLocks.Add(DoorId.Reception);
            crawlerLoot=(CrawlerLoot)Progress(progress.thoracic);
            RestoreWarden(generatorSkip||mode==EntryMode.AfterWarden||Progress(progress.wardenGone)==1);
            neuroSave=Progress(progress.neurology);
            neuroSeen=Progress(progress.neuroSpider)!=0;
            if(afterPry||neuroSave!=0)releasedDoors.Add(DoorId.NeurologyBoards); // Saves from before the barricade.
            defeatedUpper=Progress(progress.defeatedUpper)&PermanentUpper;
            if(scopeTwoSkip){
                neuroSave=-1;
                neuroSeen=true;
                defeatedUpper|=OxygenBit;
                crawlerLoot=CrawlerLoot.Escaped|CrawlerLoot.Ring;
                releasedDoors.UnionWith(new[]{DoorId.ThoracicBoards,DoorId.Pediatrics,DoorId.Endoscopy2Hall});
            }
            if(reachedFilm)releasedDoors.Add(DoorId.ScopeTwo);
            if(exitSkip)releasedDoors.Add(DoorId.ScopeOne);
            if(neuroSave>=0)defeatedUpper&=~OxygenBit;
            if(enteredGenerator)releasedDoors.Add(DoorId.Generator);
            if(firstFloorComplete)releasedDoors.UnionWith(new[]{DoorId.TreatmentWest,DoorId.TreatmentSouth,DoorId.Upstairs});
            if(id is >=1 and <=7)releasedDoors.Add(DoorId.Upstairs);
            if(wardenGone)releasedDoors.Add(DoorId.StorageLink);
            if(examSkip)releasedDoors.Add(DoorId.DispensaryBoards);
            if(guardSkip)releasedDoors.UnionWith(guardDoors);
            if(lab.Complete)releasedDoors.UnionWith(examKeyDoors);
            knownLocks.ExceptWith(releasedDoors);
            // Before terminal history existed, either a lock attempt or an unlock counted.
            if(mode==EntryMode.Load){
                if(progress.hasTerminalHistory)inspectedTerminals.UnionWith(progress.inspectedTerminals);
                else foreach(var idToCheck in new[]{DoorId.Upstairs,DoorId.StorageLink})
                    if(knownLocks.Contains(idToCheck)||releasedDoors.Contains(idToCheck))inspectedTerminals.Add(idToCheck);
            }
            if(reachedFilm)inspectedTerminals.UnionWith(new[]{DoorId.Upstairs,DoorId.StorageLink,DoorId.ScopeOne,DoorId.ScopeTwo});
            RestoreGuardKeys();
            dutySheet.gameObject.SetActive(!records.Contains(RecordId.DutyLog));
            RestoreBoards();
            foreach(var pair in chains)pair.Value.loop.gameObject.SetActive(Chained(pair.Key));
            clinicCross=Progress(progress.clinicCross)==1;
            // Only the three original obstructions are known at the emergency skip.
            knownHallBlocks=firstFloorComplete?firstFloorBlockMask:Progress(progress.knownHallBlocks,0b111);
            knownRoomMarks=Progress(progress.roomMarks);
            washroomVisit=(WashroomVisit)Progress(progress.washrooms,(int)WashroomVisit.MenVisited);
            RestorePawn(examSkip?pawnInBag:Progress(progress.sujin));
            // Direct upstairs starts and legacy upstairs saves have already passed the landing.
            hasKnight=id is knightLandingCheckpoint or neurologyCheckpoint or scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint||
                (mode==EntryMode.Load&&progress.knight==1);
            if(hasKnight){
                knightArt=Resources.Load<Texture2D>("KnightChip");
                if(!chipMesh)chipMesh=MakeChip();
            }
            escapedGrip=afterPry||Progress(progress.corridorGrip)==1;
            bedsSeen=escapedGrip||Progress(progress.landingBeds)==1;
            badgeBeforeSujin=HasStaffBadge&&pawnLocation!=0&&Progress(progress.badgeBeforeSujin)==1;
            SetMarkedPane(Progress(progress.mirror,1));
            RestoreTrialSafe(generatorSkip?TrialState.FuseTaken:(TrialState)Progress(progress.trialSafe));
            RestoreFuses(mode==EntryMode.Load,firstFloorComplete);
            RestoreSafe((SafeState)Progress(progress.clinicSafe,(int)SafeState.DoorUnlocked));
            chipState=(ChipState)Progress(progress.bloodChip,(int)ChipState.Identified);
            SetBowlFilled(Progress(progress.bowlFilled,1)==1);
            SetPharmacyBroken(Progress(progress.pharmacy,1)==1);
            peekFinished=PatientGimmickCleared||Progress(progress.clinicPeek)==1;
            RefreshMapPickup();
            if(mode==EntryMode.NewGame){StartCoroutine(Establish());return;}
            if(mode==EntryMode.AfterCall||id==afterCallCheckpoint){
                FinishReceptionCall(mode==EntryMode.AfterCall);
                return;
            }
            if(id is afterEmergencyCheckpoint or afterExamKeyCheckpoint or guardKeyCheckpoint or pharmacyNoteCheckpoint or storageCheckpoint or generatorCheckpoint or upstairsGateCheckpoint){
                // The patient breaks the corridor exit. The clinic connecting door stays open.
                if(PatientGimmickCleared)emergencyLink.Swing(1,-1);
                if(enteredGenerator)generatorDoor.Swing(1,-1);
                if(id==upstairsGateCheckpoint){
                    var gate=stairGate.transform;
                    EnterFirstFloor(gate.TransformPoint(0,.03f,-1.1f),gate.eulerAngles.y,5);
                }else if(id==generatorCheckpoint){
                    EnterFirstFloor(generatorDoor.transform.TransformPoint(0,0,1.21f),-12,7);
                }else if(id==storageCheckpoint){
                    // Stand clear of the fallen door and look back at the breach.
                    if(wardenGone)EnterFirstFloor(storageDoor.transform.TransformPoint(-.72f,0,3.6f),164,12);
                    else EnterFirstFloor(storageDoor.transform.TransformPoint(0,0,1.25f),-26,8);
                }else if(id==pharmacyNoteCheckpoint){
                    EnterFirstFloor(new Vector3(10.12f,.025f,2.58f),90,17);
                }else if(id==guardKeyCheckpoint){
                    EnterFirstFloor(new Vector3(-11.85f,.025f,28.65f),0,10);
                }else if(id==afterExamKeyCheckpoint){
                    dispensaryEntrance.Swing(1,1);
                    var bench=labProps[basin].parent;
                    EnterFirstFloor(bench.TransformPoint(.13f,.025f,-1.24f),bench.eulerAngles.y,12);
                }else{
                    var door=emergencyLink.transform;
                    EnterFirstFloor(door.position-door.forward*.95f,door.eulerAngles.y,5);
                }
                if(mode!=EntryMode.Load)SaveEntry(id);
                return;
            }
            open=true;SealEntrance();
            if(id is scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint){
                enteredScopeTwo=true;
                exitedScopeOne=id==scopeExitCheckpoint;
                bool atFilm=id==filmCheckpoint;
                EnterLevel(1,false,atScopeTwo:!exitedScopeOne&&!atFilm,atScopeExit:exitedScopeOne,atFilm:atFilm);
                if(reachedFilm){
                    if(exitSkip)foreach(var entry in roomMarks)knownRoomMarks|=entry.bit;
                    knownHallBlocks|=(1<<northRecords)|(1<<westScreen)|(1<<southBed)|(1<<orthoBlock)|(1<<lungBlock);
                }
                RestoreScopeDoors(scopeTwoSkip,atFilm);
                if(atFilm&&filmProgress==FilmStage.Sheltered)SecureFilmDoor();
                if(atFilm&&filmProgress==FilmStage.Broken)GuardFilmExit();
                Physics.SyncTransforms();
            }else if(id==neurologyCheckpoint)EnterLevel(1,false,atNeurology:true);
            else if(id==knightLandingCheckpoint)EnterLevel(1,false,beforeWardDoor:true);
            else{
                id=Mathf.Clamp(id,0,7);
                EnterLevel(id/2,(id&1)==1);
            }
            if(secondFloorSkip)SaveEntry(id);
            RefreshMapPickup();
        }
        static void Quit(){
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
    }
}

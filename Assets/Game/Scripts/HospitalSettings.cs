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
        const string checkpoint="Myeongsuk.demo.entry";
#else
        const string checkpoint="Myeongsuk.entry";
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
        const string locationKey=checkpoint+".location",saveTimeKey=checkpoint+".savedAt";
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
        const string patientKey=checkpoint+".patientGimmick";
        const string washroomKey=checkpoint+".washrooms";
        const string mirrorKey=checkpoint+".mirror7131";
        enum EntryMode { NewGame, Load, AfterCall, AfterEmergency, AfterExamKey, AfterGuardKeys, AfterPharmacyNote, EnterStorage, AfterWarden, EnterGenerator, UpstairsGate, Outpatient, AfterNeurologyBoards, EnterScopeTwo, ExitScopeOne, BraceFilm }
        const string storageRouteKey=checkpoint+".storageRoute";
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
                PlayerPrefs.SetInt(storageRouteKey,(int)storageRoute);
                PlayerPrefs.Save();
            }else if(mapRooms[15].Contains(point)&&point.y>=mapRooms[15].yMin+.25f){
                SaveEntry(storageCheckpoint);
            }
        }

        static EntryMode nextEntry;
        void SaveEntry(int id){
            if(!ReadControls)return;
            if(!symbolsPhoto)PlayerPrefs.DeleteKey(symbolsKey);
            if(id is scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint)SaveScopeDoors();
            if(id==storageCheckpoint)storageRoute=StorageRoute.EnteredStorage;
            PlayerPrefs.SetInt(mapKey,HasMap?1:0);
            PlayerPrefs.SetInt(badgeKey,HasStaffBadge?1:0);
            PlayerPrefs.SetInt(parkBadgeKey,HasParkBadge?1:0);
            SaveCheese();
            PlayerPrefs.SetInt(examKeySave,HasRustyExamKey?1:0);
            PlayerPrefs.SetInt(labSave,lab.Save);
            SaveRecords();
            PlayerPrefs.SetInt(pharmacyKey,PharmacyBroken?1:0);
            PlayerPrefs.SetInt(storageRouteKey,(int)storageRoute);
            PlayerPrefs.SetInt(peekKey,peekFinished?1:0);
            PlayerPrefs.SetInt(clinicCrossKey,clinicCross?1:0);
            PlayerPrefs.SetInt(knownLocksKey,(int)knownLocks);
            PlayerPrefs.SetInt(releasedKey,(int)releasedDoors);
            PlayerPrefs.SetInt(inspectedTerminalsKey,(int)inspectedTerminals);
            PlayerPrefs.SetInt(hallKey,knownHallBlocks);
            PlayerPrefs.SetInt(roomMarksKey,knownRoomMarks);
            PlayerPrefs.SetInt(washroomKey,(int)washroomVisit);
            PlayerPrefs.SetInt(sujinKey,pawnLocation);
            PlayerPrefs.SetInt(badgeFirstKey,badgeBeforeSujin?1:0);
            PlayerPrefs.SetInt(mirrorKey,markedPane);
            PlayerPrefs.SetInt(safeSave,(int)safeState);
            PlayerPrefs.SetInt(trialSave,(int)trialState);
            SaveFuses();
            PlayerPrefs.SetInt(bowlSave,BowlFilled?1:0);
            PlayerPrefs.SetInt(chipKey,(int)chipState);
            PlayerPrefs.SetInt(knightKey,hasKnight?1:0);
            PlayerPrefs.SetInt(gripKey,escapedGrip?1:0);
            PlayerPrefs.SetInt(bedsSeenKey,bedsSeen?1:0);
            PlayerPrefs.SetInt(patientKey,PatientGimmickCleared?1:0);
            PlayerPrefs.SetInt(wardenKey,wardenGone?1:0);
            PlayerPrefs.SetInt(neuroKey,neuroSave);
            PlayerPrefs.SetInt(neuroSeenKey,neuroSeen?1:0);
            PlayerPrefs.SetInt(crawlerSave,(int)crawlerLoot);
            PlayerPrefs.SetInt(tubeSave,burstTubes);
            PlayerPrefs.SetInt(filmKey,(int)filmProgress);
            PlayerPrefs.SetInt(watcherKey,watcherAwake&&id!=scopeTwoCheckpoint?1:0);
            PlayerPrefs.SetInt(checkpoint+".defeatedUpper",defeatedUpper);
            foreach(var kind in patientKinds){
                PlayerPrefs.SetFloat(checkpoint+".patientRemaining."+(int)kind,PatientRemaining(kind));
                PlayerPrefs.SetString(checkpoint+".patientSpot."+(int)kind,
                    patientSpots[(int)kind] is Vector4 spot?JsonUtility.ToJson(spot):"");
            }
            PlayerPrefs.SetInt(loungeKey,LoungeSeen?1:0);
            var local=floors[level].transform.InverseTransformPoint(player.transform.position);
            PlayerPrefs.SetString(locationKey,id is storageCheckpoint or generatorCheckpoint or neurologyCheckpoint or scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint?LegacySaveLocation(id):MapLocation(level,local));
            PlayerPrefs.SetString(saveTimeKey,System.DateTime.Now.ToString("yy/MM/dd HH:mm",System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.SetInt(checkpoint,id);PlayerPrefs.Save();
            quickSaveUntil=Time.unscaledTime+2f;
        }
        void Restart(EntryMode mode){
            nextEntry=mode;
            Resume(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        void StartEntry(){
            var mode=nextEntry;
            nextEntry=EntryMode.NewGame;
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
            int Progress(string key,int afterEmergency=0)=>mode switch{
                EntryMode.Load=>PlayerPrefs.GetInt(key,0),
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
                _=>Progress(checkpoint,afterEmergencyCheckpoint)
            };
            RestoreBurstTubes(Progress(tubeSave));
            watcherAwake=reachedFilm||id!=scopeTwoCheckpoint&&Progress(watcherKey)==1;
            if(reachedFilm)
                RestoreCheese(startingCheese+linenSpots.Length*cheesePerLoad+ultrasoundSpots.Length*ultrasoundPerLoad,
                    (1<<linenSpots.Length)-1,(1<<ultrasoundSpots.Length)-1);
            else if(firstFloorComplete)
                RestoreCheese(startingCheese+linenSpots.Length*cheesePerLoad,(1<<linenSpots.Length)-1);
            else
                RestoreCheese(mode==EntryMode.Load?PlayerPrefs.GetInt(cheeseKey,startingCheese):startingCheese,Progress(linenCheeseKey),Progress(ultrasoundCheeseKey));
            // The reception checkpoint predates the escape, even in saves with a stale flag.
            if(mode==EntryMode.Load)
                foreach(var kind in patientKinds){
                    patientWakeAt[(int)kind]=Time.time+Mathf.Clamp(PlayerPrefs.GetFloat(
                        checkpoint+".patientRemaining."+(int)kind,0),0,WardMonster.PatientRespawnSeconds(kind));
                    var spot=PlayerPrefs.GetString(checkpoint+".patientSpot."+(int)kind,"");
                    if(spot.Length>0)patientSpots[(int)kind]=JsonUtility.FromJson<Vector4>(spot);
                }
            SetPatientGimmick(id!=afterCallCheckpoint&&Progress(patientKey,1)==1);
            LoungeSeen=guardSkip||Progress(loungeKey)==1;
            HasMap=Progress(mapKey,1)==1;
            SetStaffBadge(Progress(badgeKey,1)==1);
            bool rusty=Progress(examKeySave)==1;
            lab=examSkip?LabProgress.KeyRestored:LabProgress.Restore(Progress(labSave),rusty);
            RestoreRecords(mode==EntryMode.Load);
            filmProgress=exitSkip?FilmStage.Broken:filmSkip?FilmStage.Sheltered:(FilmStage)Progress(filmKey);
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
            storageRoute=(StorageRoute)Progress(storageRouteKey);
            enteredGenerator=id is generatorCheckpoint or upstairsGateCheckpoint or knightLandingCheckpoint or neurologyCheckpoint or scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint;
            if(id==storageCheckpoint||enteredGenerator)storageRoute=StorageRoute.EnteredStorage;
            else if(storageRoute==StorageRoute.BeforePharmacy&&records.Contains(RecordId.PharmacyNote))
                storageRoute=StorageRoute.VisitedPharmacy;
            pharmacyNote.gameObject.SetActive(!records.Contains(RecordId.PharmacyNote));
            RestoreInjectionRoom(guardSkip||Progress(parkBadgeKey)==1);
            SetRustyExamKey(rusty);
            knownLocks=(DoorLock)Progress(knownLocksKey,(int)DoorLock.Reception);
            releasedDoors=(DoorLock)Progress(releasedKey);
            crawlerLoot=(CrawlerLoot)Progress(crawlerSave);
            RestoreWarden(generatorSkip||mode==EntryMode.AfterWarden||Progress(wardenKey)==1);
            neuroSave=Progress(neuroKey);
            neuroSeen=Progress(neuroSeenKey)!=0;
            if(afterPry||neuroSave!=0)releasedDoors|=DoorLock.NeurologyBoards; // Saves from before the barricade.
            defeatedUpper=Progress(checkpoint+".defeatedUpper")&PermanentUpper;
            if(scopeTwoSkip){
                neuroSave=-1;
                neuroSeen=true;
                defeatedUpper|=OxygenBit;
                crawlerLoot=CrawlerLoot.Escaped|CrawlerLoot.Ring;
                releasedDoors|=DoorLock.ThoracicBoards|DoorLock.Pediatrics|scopeLocks;
            }
            if(reachedFilm)releasedDoors|=DoorLock.ScopeTwo;
            if(exitSkip)releasedDoors|=DoorLock.ScopeOne;
            if(neuroSave>=0)defeatedUpper&=~OxygenBit;
            if(enteredGenerator)releasedDoors|=DoorLock.Generator;
            if(firstFloorComplete)releasedDoors|=DoorLock.TreatmentWest|DoorLock.TreatmentSouth|DoorLock.Upstairs;
            if(id is >=1 and <=7)releasedDoors|=DoorLock.Upstairs;
            if(wardenGone)releasedDoors|=DoorLock.StorageLink;
            if(examSkip)releasedDoors|=DoorLock.DispensaryBoards;
            if(guardSkip)releasedDoors|=guardDoors;
            if(lab.Complete)releasedDoors|=examKeyDoors;
            knownLocks&=~releasedDoors;
            // Older checkpoints only tracked door attempts and unlocks.
            inspectedTerminals=mode==EntryMode.Load
                ?(DoorLock)PlayerPrefs.GetInt(inspectedTerminalsKey,(int)((knownLocks|releasedDoors)&(DoorLock.Upstairs|DoorLock.StorageLink)))
                :DoorLock.None;
            if(reachedFilm)inspectedTerminals|=DoorLock.Upstairs|DoorLock.StorageLink|DoorLock.ScopeOne|DoorLock.ScopeTwo;
            RestoreGuardKeys();
            dutySheet.gameObject.SetActive(!records.Contains(RecordId.DutyLog));
            RestoreBoards();
            foreach(var pair in chains)pair.Value.gameObject.SetActive(Chained(pair.Key));
            clinicCross=Progress(clinicCrossKey)==1;
            // Only the three original obstructions are known at the emergency skip.
            knownHallBlocks=firstFloorComplete?firstFloorBlockMask:Progress(hallKey,0b111);
            knownRoomMarks=Progress(roomMarksKey);
            washroomVisit=(WashroomVisit)Progress(washroomKey,(int)WashroomVisit.MenVisited);
            RestorePawn(examSkip?pawnInBag:Progress(sujinKey));
            // Direct upstairs starts and legacy upstairs saves have already passed the landing.
            hasKnight=id is knightLandingCheckpoint or neurologyCheckpoint or scopeTwoCheckpoint or filmCheckpoint or scopeExitCheckpoint||
                (mode==EntryMode.Load&&PlayerPrefs.GetInt(knightKey,id is >=2 and <=7?1:0)==1);
            if(hasKnight){
                knightArt=Resources.Load<Texture2D>("KnightChip");
                if(!chipMesh)chipMesh=MakeChip();
            }
            escapedGrip=afterPry||Progress(gripKey)==1;
            bedsSeen=escapedGrip||Progress(bedsSeenKey)==1;
            badgeBeforeSujin=HasStaffBadge&&pawnLocation!=0&&Progress(badgeFirstKey)==1;
            SetMarkedPane(Progress(mirrorKey,1));
            RestoreTrialSafe(generatorSkip?TrialState.FuseTaken:(TrialState)Progress(trialSave));
            RestoreFuses(mode==EntryMode.Load,firstFloorComplete);
            RestoreSafe((SafeState)Progress(safeSave,(int)SafeState.DoorUnlocked));
            chipState=(ChipState)Progress(chipKey,(int)ChipState.Identified);
            SetBowlFilled(Progress(bowlSave,1)==1);
            SetPharmacyBroken(Progress(pharmacyKey,1)==1);
            peekFinished=PatientGimmickCleared||Progress(peekKey)==1;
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
                    foreach(var entry in roomMarks)
                        if(exitSkip||entry.bit!=(1<<7))knownRoomMarks|=entry.bit;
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

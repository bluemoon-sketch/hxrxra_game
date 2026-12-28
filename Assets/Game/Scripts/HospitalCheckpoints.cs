using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static EntryMode nextEntry;
        readonly HospitalSession session=new();
        HospitalSave progress=>session.Data;
        HospitalSaveStore saveStore=>session.Store;

        // Older saves only have a checkpoint. Use its arrival area and leave the time unknown.
        static string LegacySaveLocation(int id)=>id switch{
            Checkpoint.AfterCall=>"1F "+LobbyName(0),
            Checkpoint.AfterEmergency=>"1F "+roomNames[0,3],
            Checkpoint.AfterExamKey=>"1F "+roomNames[0,7],
            Checkpoint.GuardKey=>"1F "+roomNames[0,5],
            Checkpoint.PharmacyNote=>"1F "+roomNames[0,6],
            Checkpoint.Storage=>"1F "+roomNames[0,15],
            Checkpoint.Generator=>"1F "+roomNames[0,12],
            Checkpoint.UpstairsGate=>"1F 계단",
            Checkpoint.Neurology=>"2F 신경과 입구",
            Checkpoint.ScopeTwo=>"2F 제2내시경실",
            Checkpoint.Film=>"2F 특수촬영실",
            Checkpoint.ScopeExit=>"2F 제1내시경실 앞 복도",
            Checkpoint.ScopeCleared=>"2F 제1내시경실",
            Checkpoint.DressingBlocked or Checkpoint.DressingCleared=>"2F 탈의실",
            Checkpoint.BloodDrawKey=>"2F 폐기능검사실",
            Checkpoint.Treatment=>"2F 처치실",
            Checkpoint.Orthopedics=>"2F 정형외과",
            Checkpoint.FiguresMedicine=>"2F 내과",
            Checkpoint.FiguresPediatrics or Checkpoint.Flowers=>"2F 소아청소년과",
            2 or 3 or Checkpoint.KnightLanding=>"2F 계단",
            >=0 and <=7=>$"{id/2+1}F "+((id&1)==0?LobbyName(id/2):"계단"),
            _=>"???"
        };

        enum StorageRoute { BeforePharmacy, VisitedPharmacy, EnteredStorage }
        StorageRoute storageRoute;
        bool enteredGenerator;

        void CheckTreatmentEntry(){
            if(level!=1||!Entered||progress.treatmentEntered||!treatmentDoor.Open)return;
            // Wait until the player has stepped through the west doorway.
            var offset=player.transform.position-treatmentDoor.transform.position;
            if(offset.x<.25f||offset.x>1.6f||Mathf.Abs(offset.z)>treatmentDoor.span*.5f)return;
            progress.treatmentEntered=true;
            SaveEntry(Checkpoint.Treatment);
        }

        void CheckOrthopedicsEntry(){
            if(level!=1||!Entered||progress.checkpoint==Checkpoint.Orthopedics||progress.orthopedicsEntry!=DoorId.None||!HasOrthoKey)return;
            var pos=player.transform.position;
            bool Inside(HospitalDoor door){
                var offset=pos-door.transform.position;
                return door.Open&&offset.x>=0&&offset.x<=1.6f&&Mathf.Abs(offset.z)<=door.span*.5f;
            }
            if(Inside(orthoNorth))progress.orthopedicsEntry=DoorId.OrthoNorth;
            else if(Inside(orthoSouth))progress.orthopedicsEntry=DoorId.OrthoSouth;
            else return;
            SaveEntry(Checkpoint.Orthopedics);
        }

        void CheckGeneratorEntry(){
            if(enteredGenerator||level!=0||!Entered||!generatorDoor.Open)return;
            var p=floors[0].transform.InverseTransformPoint(player.transform.position);
            if(p.z<mapRooms[12].yMin+.25f||!mapRooms[12].Contains(new Vector2(p.x,p.z)))return;
            enteredGenerator=true;
            SaveEntry(Checkpoint.Generator);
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
                SaveEntry(Checkpoint.Storage);
            }
        }

        void MarkProgressChanged(){
            if(ReadControls)session.MarkChanged();
        }
        void FlushProgress(bool force=true){
            if(ReadControls)session.Flush(Time.unscaledTime,force);
        }
        void OnApplicationPause(bool pausedBySystem){
            if(pausedBySystem)FlushProgress();
        }
        void OnApplicationQuit()=>FlushProgress();

        void SaveEntry(int id){
            if(!ReadControls)return;
            if(!symbolsPhoto){
                progress.photo=null;
                progress.pendingPhoto=null;
            }
            if(Checkpoint.HasScopeRoute(id))SaveScopeDoors();
            if(id==Checkpoint.Storage)storageRoute=StorageRoute.EnteredStorage;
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
            progress.pediatricScare=(int)pediatricScare;
            progress.filmDoor=(int)filmProgress;
            progress.watcher=watcherAwake&&id!=Checkpoint.ScopeTwo?1:0;
            progress.defeatedUpper=defeatedUpper;
            SavePatients();
            progress.lounge=LoungeSeen?1:0;
            var local=floors[level].transform.InverseTransformPoint(player.transform.position);
            bool namedRoom=id is Checkpoint.Storage or Checkpoint.Generator or Checkpoint.Neurology||Checkpoint.HasScopeRoute(id);
            progress.location=namedRoom?LegacySaveLocation(id):MapLocation(level,local);
            progress.locationId=GameText.LocationId(progress.location);
            progress.savedAt=System.DateTime.Now.ToString("yy/MM/dd HH:mm",System.Globalization.CultureInfo.InvariantCulture);
            progress.checkpoint=id;
            session.MarkChanged();
            FlushProgress();
            if(!session.Pending)hud.ShowQuickSave();
        }

        void Restart(EntryMode mode){
            FlushProgress();
            nextEntry=mode;
            Resume(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void StartEntry(){
            var entry=session.Open(nextEntry,startingCheese,patientKinds,ReadControls);
            nextEntry=EntryMode.NewGame;
            if(entry.Mode==EntryMode.NewGame)Time.timeScale=1;
            else Resume(false);

            // Restore both floors before placing the player. Backtracking must see
            // the same state, even when the checkpoint is upstairs.
            RestoreBurstTubes(entry.FiguresCleared?MedicineTube|PediatricTube|PediatricRoomTube:entry.Value(progress.burstTubes));
            pediatricScare=entry.AfterFlowers?PediatricStage.Won:entry.FiguresCleared?PediatricStage.Escaped:(PediatricStage)entry.Value(progress.pediatricScare);
            if(entry.FiguresCleared){
                progress.ponyeoWallet=true;
                progress.childDrawing=true;
                progress.mannequinClueRead=entry.AfterFlowers;
                progress.mannequinPair=progress.mannequinOdd=-1;
                progress.secondFloorMapOpened=true;
            }
            watcherAwake=entry.ReachedFilm||entry.Id!=Checkpoint.ScopeTwo&&entry.Value(progress.watcher)==1;
            RestoreCheese(entry);
            if(entry.Load)RestorePatients();
            RestoreItems(entry);
            RestoreDoorHistory(entry);
            RestoreWarden(entry.Generator||entry.Mode==EntryMode.AfterWarden||entry.Value(progress.wardenGone)==1);
            RestoreUpperEncounters(entry);
            ApplyDoorProgress(entry);
            RestoreMap(entry);
            RestorePuzzles(entry);
            RefreshMapPickup();

            if(entry.Mode==EntryMode.NewGame){StartCoroutine(Establish());return;}
            if(entry.Id==Checkpoint.AfterCall){FinishReceptionCall(!entry.Load);return;}
            if(Checkpoint.IsFirstFloorRoom(entry.Id)){
                ResumeFirstFloor(entry.Id);
                if(!entry.Load)SaveEntry(entry.Id);
                return;
            }
            ResumeLandingOrClinic(entry);
            if(entry.SecondFloor)SaveEntry(entry.Id);
            RefreshMapPickup();
        }

        void RestoreItems(HospitalEntry entry){
            // The reception checkpoint predates the escape, even in saves with a stale flag.
            SetPatientGimmick(entry.Id!=Checkpoint.AfterCall&&entry.Value(progress.patientGimmick,1)==1);
            LoungeSeen=entry.Guard||entry.Value(progress.lounge)==1;
            HasMap=entry.Value(progress.map,1)==1;
            SetStaffBadge(entry.Value(progress.staffBadge,1)==1);
            bool rusty=entry.Value(progress.rustyExamKey)==1;
            lab=entry.Exam?LabProgress.KeyRestored:LabProgress.Restore(entry.Value(progress.lab),rusty);
            RestoreRecords(entry.Load);
            filmProgress=entry.ExitScope?FilmStage.Broken:entry.BraceFilm?FilmStage.Sheltered:(FilmStage)entry.Value(progress.filmDoor);
            RestoreGallery(entry.Load,entry.ExitScope);
            if(!entry.Load)SeedRecords(entry);
            storageRoute=(StorageRoute)entry.Value(progress.storageRoute);
            enteredGenerator=Checkpoint.HasEnteredGenerator(entry.Id);
            if(entry.Id==Checkpoint.Storage||enteredGenerator)storageRoute=StorageRoute.EnteredStorage;
            else if(storageRoute==StorageRoute.BeforePharmacy&&records.Contains(RecordId.PharmacyNote))
                storageRoute=StorageRoute.VisitedPharmacy;
            pharmacyNote.gameObject.SetActive(!records.Contains(RecordId.PharmacyNote));
            RestoreInjectionRoom(entry.Guard||entry.Value(progress.parkBadge)==1);
            SetRustyExamKey(rusty);
        }

        void RestorePuzzles(HospitalEntry entry){
            RestorePawn(entry.Exam?pawnInBag:entry.Value(progress.sujin));
            // Direct upstairs starts and legacy upstairs saves have already passed the landing.
            hasKnight=Checkpoint.HasKnight(entry.Id)||
                (entry.Load&&progress.knight==1);
            if(hasKnight){
                knightArt=Resources.Load<Texture2D>("KnightChip");
                if(!chipMesh)chipMesh=MakeChip();
            }
            escapedGrip=entry.AfterPry||entry.Value(progress.corridorGrip)==1;
            bedsSeen=escapedGrip||entry.Value(progress.landingBeds)==1;
            badgeBeforeSujin=HasStaffBadge&&pawnLocation!=0&&entry.Value(progress.badgeBeforeSujin)==1;
            SetMarkedPane(entry.Value(progress.mirror,1));
            RestoreTrialSafe(entry.Generator?TrialState.FuseTaken:(TrialState)entry.Value(progress.trialSafe));
            RestoreFuses(entry.Load,entry.FirstFloorComplete);
            RestoreSafe((SafeState)entry.Value(progress.clinicSafe,(int)SafeState.DoorUnlocked));
            chipState=(ChipState)entry.Value(progress.bloodChip,(int)ChipState.Identified);
            SetBowlFilled(entry.Value(progress.bowlFilled,1)==1);
            SetPharmacyBroken(entry.Value(progress.pharmacy,1)==1);
            peekFinished=PatientGimmickCleared||entry.Value(progress.clinicPeek)==1;
        }
    }
}

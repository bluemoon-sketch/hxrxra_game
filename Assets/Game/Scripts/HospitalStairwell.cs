using UnityEngine;
using System.Linq;
using System.Collections;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const float StoreyHeight=4f;
        Transform stairwell,windowGardens,eastBank;
        Vector3 bankScale;
        readonly HospitalDoor[] stairDoors=new HospitalDoor[4];
        readonly GameObject[] stairSeals=new GameObject[4];
        int arrivalFrom=-1;
        float stairRetreatAt=float.PositiveInfinity;
        internal bool BeyondFirstFloor=>level==0&&Time.time>=stairRetreatAt;
        GameObject operatingTheatre;
        GameObject ctRoom;
        GameObject ultrasound;
        GameObject pediatrics;
        PediatricMusicBox musicBox;
        GameObject internalMedicine;
        GameObject neurology;
        GameObject thoracic;
        GameObject endoscopy;
        GameObject fluoroscopy;
        GameObject pulmonary;
        GameObject southSuite;
        GameObject hallWaiting;
        WardMonster[] upperActors;
        int defeatedUpper;
        // Older checkpoints also marked repeatable patients as permanently defeated.
        const int PermanentUpper=(1<<(int)UpperKind.Surgeon)|(1<<(int)UpperKind.Internist)|(1<<(int)UpperKind.Spider)|
            OxygenBit|ScopePatientBit|(1<<(int)UpperKind.IV);
        internal void MarkDefeated(UpperKind kind){
            int bit=1<<(int)kind;
            defeatedUpper|=bit;
            if(kind==UpperKind.IV&&ReadControls){
                progress.defeatedUpper|=bit;
                MarkProgressChanged();
            }
        }

        // One patrol per kind. None is the first-floor patient, still gated by the escape event.
        static readonly UpperKind[] patientKinds={UpperKind.None,UpperKind.Oxygen,UpperKind.Cast};
        readonly float[] patientWakeAt=new float[(int)UpperKind.IV+1];
        readonly Vector4?[] patientSpots=new Vector4?[(int)UpperKind.IV+1];
        internal void StartPatientRecovery(UpperKind kind,Transform actor){
            var p=actor.position;
            patientSpots[(int)kind]=new Vector4(p.x,p.y,p.z,actor.eulerAngles.y);
            patientWakeAt[(int)kind]=Time.time+WardMonster.PatientRespawnSeconds(kind);
        }
        internal void RestorePatientSpot(UpperKind kind,Transform actor){
            if(patientSpots[(int)kind] is Vector4 spot)
                actor.SetPositionAndRotation(new Vector3(spot.x,spot.y,spot.z),Quaternion.Euler(0,spot.w,0));
        }
        internal void FinishPatientRecovery(UpperKind kind)=>patientSpots[(int)kind]=null;
        internal float PatientRemaining(UpperKind kind)=>Mathf.Max(0,patientWakeAt[(int)kind]-Time.time);

        HospitalDoor ClinicDoor(float x,float z)=>doors.Single(d=>d.transform.parent==floors[1].transform&&
            (d.transform.localPosition-new Vector3(x,.026f,z)).sqrMagnitude<.0025f);

        HospitalDoor[] ivHallDoors;
        HospitalDoor treatmentDoor,orthoNorth,orthoSouth;
        bool BlockedByIV(HospitalDoor door){
            if(level!=1||door.Open||(defeatedUpper&(1<<(int)UpperKind.IV))!=0)return false;
            // The checkpoint is inside the dressing room. Always allow exiting
            // a room into the hall, including after loading an earlier save.
            if(ivHallDoors==null||System.Array.IndexOf(ivHallDoors,door)<0)return false;
            float x=player.transform.position.x;
            return x>=-8f&&x<=-4.5f;
        }

        void PrepareStairwell(){
            LightSecondFloor();
            // Keep each entrance independently discoverable on the 2F map.
            clinicLocks.Add(ClinicDoor(-8.5f,28.5f),DoorId.CT);
            medicineDoor=ClinicDoor(-5.5f,35.5f);
            ChainDoor(medicineDoor,DoorId.MedicineChain);
            ChainDoor(ClinicDoor(-11.6f,35.5f),DoorId.PediatricChain,DoorId.Pediatrics);
            orthoNorth=ClinicDoor(8.5f,27.7f);
            orthoSouth=ClinicDoor(8.5f,22.2f);
            clinicLocks.Add(orthoNorth,DoorId.OrthoNorth);
            clinicLocks.Add(orthoSouth,DoorId.OrthoSouth);
            scopeHall=ClinicDoor(5,27.7f);
            scopeExit=ClinicDoor(-5,27.7f);
            clinicLocks.Add(scopeHall,DoorId.Endoscopy2Hall);
            dressingNorth=ClinicDoor(-2.5f,15);
            clinicLocks.Add(dressingNorth,DoorId.DressingNorth);
            var bloodDraw=ClinicDoor(-4.5f,7.65f);
            treatmentDoor=ClinicDoor(-4.5f,2.95f);
            clinicLocks.Add(bloodDraw,DoorId.BloodDraw);
            clinicLocks.Add(treatmentDoor,DoorId.Treatment2F);
            ivHallDoors=new[]{
                ClinicDoor(-4.5f,12.02f),bloodDraw,treatmentDoor,
                ClinicDoor(-8,11.55f),ClinicDoor(-8,6.65f),ClinicDoor(-8,1.65f)
            };
            PrepareScopeAccess(ClinicDoor(-2.5f,24.5f),ClinicDoor(2.5f,24.5f));
            theatreDoor=ClinicDoor(10.5f,15);
            clinicLocks.Add(theatreDoor,DoorId.Theatre);
            theatrePad=WardProp.Place(theatreDoor.transform,"PowerPad",
                new Vector3(-theatreDoor.span*.5f-.36f,1.22f,.13f),0,1,false,Vector3.one);
            PrepareBoards(ClinicDoor(7,35.5f),DoorId.NeurologyBoards,true);
            thoracicDoor=ClinicDoor(12.7f,35.5f);
            PrepareBoards(thoracicDoor,DoorId.ThoracicBoards,true);
            stairwell=Instantiate(Resources.Load<GameObject>("Stairwell"),transform,false).transform;
            for(int i=0;i<floors.Length;i++){
                var floor=floors[i].transform;
                stairSeals[i]=stairwell.Find("Seal "+(i+1)).gameObject;
                stairSeals[i].SetActive(i!=level);
                stairDoors[i]=doors.FirstOrDefault(d=>d.stair!=0&&d.transform.parent==floor&&d.transform.localPosition.z>41);
                if(i<2)continue;
                // The original Haewol scene still has southern portals on 3F/4F.
                // Rebuilt floors already have only the north doorway.
                int south=System.Array.FindIndex(doors,d=>d.stair!=0&&d.transform.parent==floor&&d.transform.localPosition.z<1);
                if(south<0)continue;
                doors[south].gameObject.SetActive(false);
                var header=floor.Cast<Transform>().First(t=>t.name=="IntakeHeader"&&t.localPosition.z<1);
                var walls=floor.Find("Collision").GetComponents<BoxCollider>();
                foreach(var box in walls){
                    if(box.center==new Vector3(0,3.08f,0)){
                        box.center=new Vector3(0,1.85f,0);
                        box.size=new Vector3(3.12f,3.7f,.18f);
                    }
                    if(box.center==new Vector3(1,1.3f,42))box.enabled=false;
                }
                if(stairDoors[i]){
                    header.gameObject.SetActive(false);
                    stairDoors[i].stair=-1;
                }else{
                    header.SetLocalPositionAndRotation(new Vector3(1,2.566f,41.86f),Quaternion.identity);
                    doors[south]=stairDoors[i]=Instantiate(stairDoors[1],floor,false);
                }
            }
        }

        void SavePatients(){
            progress.patients=new HospitalSave.Patient[patientKinds.Length];
            for(int i=0;i<patientKinds.Length;i++){
                var kind=patientKinds[i];
                var spot=patientSpots[(int)kind];
                progress.patients[i]=new HospitalSave.Patient{
                    kind=kind,remaining=PatientRemaining(kind),placed=spot.HasValue,spot=spot.GetValueOrDefault()
                };
            }
        }

        void RestorePatients(){
            foreach(var patient in progress.patients){
                if(System.Array.IndexOf(patientKinds,patient.kind)<0)continue;
                int index=(int)patient.kind;
                patientWakeAt[index]=Time.time+Mathf.Clamp(patient.remaining,0,WardMonster.PatientRespawnSeconds(patient.kind));
                if(patient.placed)patientSpots[index]=patient.spot;
            }
        }

        void RestoreUpperEncounters(HospitalEntry entry){
            crawlerLoot=(CrawlerLoot)entry.Value(progress.thoracic);
            neuroSave=entry.Value(progress.neurology);
            neuroSeen=entry.Value(progress.neuroSpider)!=0;
            if(entry.AfterPry||neuroSave!=0)releasedDoors.Add(DoorId.NeurologyBoards); // Saves from before the barricade.
            defeatedUpper=entry.Value(progress.defeatedUpper)&PermanentUpper;
            if(entry.ScopeTwo){
                neuroSave=-1;
                neuroSeen=true;
                progress.secondFloorMap=true;
                defeatedUpper|=OxygenBit;
                crawlerLoot=CrawlerLoot.Escaped|CrawlerLoot.Ring;
                releasedDoors.UnionWith(new[]{DoorId.ThoracicBoards,DoorId.Pediatrics,DoorId.Endoscopy2Hall});
            }
            if(entry.ReachedFilm){
                releasedDoors.Add(DoorId.ScopeTwo);
                progress.emptySyringe=true;
            }
            if(entry.ExitScope)releasedDoors.Add(DoorId.ScopeOne);
            if(entry.ClearedScope){
                progress.ctFrontHits=24;
                progress.dressingKeySeen=progress.dressingRouteShown=true;
                releasedDoors.UnionWith(new[]{DoorId.CT,DoorId.DressingNorth});
            }
            if(entry.HasBloodDrawKey){
                defeatedUpper|=1<<(int)UpperKind.IV;
                progress.lungHeard=progress.lungCleared=true;
                releasedDoors.Add(DoorId.BloodDraw);
            }
            if(entry.EnteredTreatment){
                progress.treatmentEntered=progress.bloodSafeOpen=progress.ponyeoBloodSample=true;
                releasedDoors.Add(DoorId.Treatment2F);
            }
            if(entry.ClearedDressing){
                progress.ponyeoRecordRead=progress.trialNumberMatched=true;
                releasedDoors.UnionWith(new[]{DoorId.OrthoNorth,DoorId.OrthoSouth});
            }
            if(entry.Mode==EntryMode.EnterOrthopedics)progress.orthopedicsEntry=DoorId.None;
            if(entry.FiguresCleared){
                releasedDoors.UnionWith(new[]{DoorId.MedicineChain,DoorId.PediatricChain});
                defeatedUpper|=ScopePatientBit;
            }
            if(neuroSave>=0)defeatedUpper&=~OxygenBit;
        }

        public void SetLevel(int dest,bool descending){
            EnterLevel(dest,descending);
            SaveEntry(level*2+(descending?1:0));
        }
        void EnterLevel(int dest,bool descending,int checkpoint=-1){
            arrivalFrom=-1;
            ActivateLevel(dest);
            bool northLanding=descending||dest!=0;
            var entry=northLanding?new Vector3(1,.03f,39.35f):new Vector3(0,.03f,2.34f);
            if(Checkpoint.ReachedDressing(checkpoint)){
                if(checkpoint is Checkpoint.DressingCleared or Checkpoint.Orthopedics){
                    dressingNorth.Swing(1,DressingExitSide);
                    if(checkpoint==Checkpoint.Orthopedics)internist.gameObject.SetActive(false);
                    else{
                        StageDressingWatcher();
                        ResumeDressingChase();
                    }
                }
                else SealDressingRoom();
                if(checkpoint==Checkpoint.Orthopedics){
                    var door=progress.orthopedicsEntry==DoorId.OrthoSouth?orthoSouth:orthoNorth;
                    if(progress.orthopedicsEntry!=DoorId.None)door.Swing(1,-Mathf.Sign(door.transform.forward.x));
                    entry=door.transform.position+Vector3.right*1.05f;
                }else if(checkpoint==Checkpoint.Treatment){
                    bool escaped=progress.trialNumberMatched&&HasOrthoKey;
                    if(!escaped)treatmentDoor.Swing(1,-Mathf.Sign(treatmentDoor.transform.forward.x));
                    entry=escaped?treatmentStand:treatmentDoor.transform.position+Vector3.right*1.05f;
                }else entry=checkpoint==Checkpoint.BloodDrawKey?new Vector3(-13.54f,.025f,12.19f):dressingStand;
                northLanding=false;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint==Checkpoint.ScopeCleared){
                entry=scopeClearStand;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint is Checkpoint.FiguresMedicine or Checkpoint.FiguresPediatrics){
                float x=checkpoint==Checkpoint.FiguresMedicine?-5.5f:-11.6f;
                entry=new Vector3(x,.015f,37.5f);
                ClinicDoor(x,35.5f).Swing(1,1);
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint==Checkpoint.Flowers){
                entry=flowerReturn;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint==Checkpoint.Film){
                entry=filmStand;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint is Checkpoint.ScopeTwo or Checkpoint.ScopeExit){
                bool atScopeExit=checkpoint==Checkpoint.ScopeExit;
                var door=atScopeExit?scopeExit:scopeHall;
                entry=door.transform.position+Vector3.left*(atScopeExit?1.15f:1.06f)+Vector3.up*.01f;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint==Checkpoint.Neurology){
                // Resume on the corridor side, facing into the room, clear of the puzzle trigger.
                var face=barricades[neuroDoor].face;
                entry=PryStand(face);
                neuroDoor.Swing(1,-1);
                northLanding=false;
                if(player.Tool!=1)player.ToggleEquipment(1);
            }else if(checkpoint==Checkpoint.KnightLanding){
                var door=stairDoors[dest];
                door.Swing(0,1);
                entry=new Vector3(door.transform.position.x,.03f,door.transform.position.z+1.1f);
            }
            player.Teleport(entry);
            if(checkpoint is Checkpoint.BloodDrawKey or Checkpoint.Treatment or Checkpoint.Orthopedics){
                player.yaw=checkpoint==Checkpoint.BloodDrawKey?96:90;
                player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            }
            if(checkpoint is Checkpoint.DressingBlocked or Checkpoint.DressingCleared)player.pitch=6;
            if(checkpoint==Checkpoint.Flowers)player.pitch=flowerReturnPitch;
            if(northLanding){
                player.yaw=checkpoint switch{Checkpoint.Film=>90,Checkpoint.ScopeTwo or Checkpoint.ScopeExit=>270,_=>180};
                player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            }
            SetAtmosphere(true);Physics.SyncTransforms();
        }

        void ResumeLandingOrClinic(HospitalEntry entry){
            int id=entry.Id;
            open=true;SealEntrance();
            if(Checkpoint.HasScopeRoute(id)){
                enteredScopeTwo=true;
                ScopeReturnChase=Checkpoint.ReachedDressing(id);
                exitedScopeOne=ScopeReturnChase||id is Checkpoint.ScopeExit or Checkpoint.Flowers or Checkpoint.FiguresMedicine or Checkpoint.FiguresPediatrics or Checkpoint.ScopeCleared;
                bool atFilm=id==Checkpoint.Film;
                EnterLevel(1,false,id);
                if(entry.ReachedFilm){
                    if(entry.ExitScope)foreach(var mark in roomMarks)knownRoomMarks|=mark.bit;
                    knownHallBlocks|=(1<<northRecords)|(1<<westScreen)|(1<<southBed)|(1<<orthoBlock)|(1<<lungBlock);
                }
                RestoreScopeDoors(entry.ScopeTwo,id);
                if(id==Checkpoint.Flowers)ClinicDoor(-11.6f,35.5f).Swing(0,1);
                if(atFilm&&filmProgress==FilmStage.Sheltered)SecureFilmDoor();
                if(atFilm&&filmProgress==FilmStage.Broken)GuardFilmExit();
                Physics.SyncTransforms();
            }else if(id is Checkpoint.Neurology or Checkpoint.KnightLanding)EnterLevel(1,false,id);
            else{
                id=Mathf.Clamp(id,0,7);
                EnterLevel(id/2,(id&1)==1);
            }
        }

        // Both floors occupy the same coordinates. Keep all rooms under the inactive
        // floor until the stair crossing, including their colliders and AI.
        IEnumerator clinicBuild;
        bool clinicPrepared;

#if !HORORA_DEMO
        System.Collections.Generic.IEnumerable<ResourceRequest> ClinicRequests(){
            foreach(var path in new[]{
                "OperatingTheatre","CTRoom","CTTechnician","Ultrasound","Pediatrics","InternalMedicine",
                "Neurology","Thoracic","ThoracicSash","Endoscopy","Fluoroscopy","Pulmonary","SouthSuite",
                "HallWaiting","LungBoothOpen","LungCocoon","PonyeoWallet/Bifold","Suhyeon/GlassSyringe",
                "LandingPatients/Clutch","LandingPatients/Jaw","LandingPatients/Suture","LandingPatients/Ribs",
                "LandingPatients/ScopeHunter","Spiderling","SpiderEggs"
            })yield return Resources.LoadAsync<GameObject>(path);
            foreach(var name in new[]{"KangNotice","KangProfile","TrialRecruitment","VisitingNotice","MissingSuhyeon","BloodReport"})
                yield return Resources.LoadAsync<Texture2D>("WardClutter/"+name);
            yield return Resources.LoadAsync<Mesh>("LandingPatients/LinenTowelsRig");
            yield return Resources.LoadAsync<Material>("WardClutter/LinenTowels");
            yield return Resources.LoadAsync<UpperWardRoster>("UpperWardRoster");
        }

        IEnumerator WarmClinic(){
            // RestoreFuses also runs when loading directly into a later checkpoint.
            yield return null;
            if(clinicPrepared||level!=0||floors==null||floors.Length<2||!floors[1]||floors[1].activeSelf)yield break;
            // Limit outstanding loads so an immediate crossing has little queued work.
            var pending=new System.Collections.Generic.Queue<ResourceRequest>(3);
            foreach(var request in ClinicRequests()){
                pending.Enqueue(request);
                if(pending.Count<3)continue;
                var first=pending.Dequeue();
                if(!first.isDone)yield return first;
                if(clinicPrepared)yield break;
            }
            foreach(var request in pending){
                if(!request.isDone)yield return request;
                if(clinicPrepared)yield break;
            }
            while(!clinicPrepared){
                BuildClinicStep();
                yield return null;
            }
        }
#endif

        void BuildClinicStep(){
            clinicBuild??=BuildClinic();
            if(clinicBuild.MoveNext())return;
            clinicBuild=null;
            clinicPrepared=true;
        }

        IEnumerator BuildClinic(){
            if(!operatingTheatre)
                operatingTheatre=Instantiate(Resources.Load<GameObject>("OperatingTheatre"),floors[1].transform,false);
            yield return null;
            if(!ctRoom){
                ctRoom=Instantiate(Resources.Load<GameObject>("CTRoom"),floors[1].transform,false);
                boothGlass=ctRoom.AddComponent<CTGlass>();
                boothGlass.Bind(progress);
                yield return null;
                PlaceDressingKey();
                var technician=Instantiate(Resources.Load<GameObject>("CTTechnician"),ctRoom.transform,false);
                technician.AddComponent<CTTechnician>().Bind(this);
            }
            yield return null;
            if(!ultrasound){
                ultrasound=Instantiate(Resources.Load<GameObject>("Ultrasound"),floors[1].transform,false);
                yield return null;
                PrepareUltrasoundCheese();
            }
            yield return null;
            if(!pediatrics){
                pediatrics=Instantiate(Resources.Load<GameObject>("Pediatrics"),floors[1].transform,false);
                musicBox=pediatrics.GetComponentInChildren<PediatricMusicBox>(true);
            }
            yield return null;
            if(!internalMedicine){
                internalMedicine=Instantiate(Resources.Load<GameObject>("InternalMedicine"),floors[1].transform,false);
                leeDraft=PrepareClinicNote(internalMedicine.transform.Find("Examination supplies/LabPapers"),RecordId.LeeDraft);
                if(records.Contains(RecordId.LeeDraft)&&!progress.childDrawing)HangChildDrawing();
            }
            yield return null;
            if(!neurology){
                neurology=Instantiate(Resources.Load<GameObject>("Neurology"),floors[1].transform,false);
                neurology.AddComponent<NeurologyRoom>().Bind(this);
            }
            yield return null;
            if(!thoracic){
                var floor=floors[1].transform;
                thoracic=Instantiate(Resources.Load<GameObject>("Thoracic"),floor,false);
                // Only the east window in thoracic surgery has both casements missing.
                var window=floor.Cast<Transform>().Single(t=>t.name=="Sash"&&t.localPosition.x>15&&t.localPosition.z>35.5f);
                window.GetComponentInChildren<MeshFilter>(true).sharedMesh=
                    Resources.Load<GameObject>("ThoracicSash").GetComponentInChildren<MeshFilter>(true).sharedMesh;
                yield return null;
                PrepareThoracicItems(window);
            }
            yield return null;
            if(!endoscopy){
                endoscopy=Instantiate(Resources.Load<GameObject>("Endoscopy"),floors[1].transform,false);
                if(!progress.ponyeoWallet)PlaceWallet();
                yield return null;
                PlaceRecoverySyringe();
            }
            yield return null;
            if(!fluoroscopy){
                fluoroscopy=Instantiate(Resources.Load<GameObject>("Fluoroscopy"),floors[1].transform,false);
                // Label centres and free space around them on the 1127 x 1396 plan.
                MountRoomMark(ClinicDoor(0,18.5f),endoscopy,9,new(564,687),new(0,-42));
                MountRoomMark(scopeHall,endoscopy,2,new(630,511),new(0,-62));
                MountRoomMark(ClinicDoor(7,35.5f),neurology,4,new(763,229),new(0,-46));
                MountRoomMark(thoracicDoor,thoracic,8,new(914,229),new(0,-46));
                MountRoomMark(ClinicDoor(-8.5f,24),ultrasound,1,new(238,622),new(-74,0));
                MountRoomMark(ClinicDoor(-8.5f,17.9f),fluoroscopy,7,new(238,748),new(0,-38));
                fluoroscopy.transform.Find("Luminol").gameObject.AddComponent<LuminolReveal>().Bind(this);
            }
            yield return null;
            if(!pulmonary){
                pulmonary=Instantiate(Resources.Load<GameObject>("Pulmonary"),floors[1].transform,false);
                yield return null;
                PrepareLungBooth();
            }
            yield return null;
            if(!southSuite){
                southSuite=Instantiate(Resources.Load<GameObject>("SouthSuite"),floors[1].transform,false);
                PrepareDressingBarricade();
                PrepareBloodSamples();
                yield return null;
                PrepareBloodSafe();
                yield return null;
                PrepareStallPuzzle();
                yield return null;
                PrepareTrialComputer();
                bool sealedExit=progress.trialNumberMatched&&HasOrthoKey;
                PrepareTreatmentProps(sealedExit);
                if(sealedExit)SealTreatmentDoor(true);
            }
            yield return null;
            if(!hallWaiting){
                hallWaiting=Instantiate(Resources.Load<GameObject>("HallWaiting"),floors[1].transform,false);
                mannequins=hallWaiting.transform.Find("Pediatrics and internal medicine/Mannequin Barrier").GetComponent<BoxCollider>();
                if(progress.childDrawing)ClearMannequinPassage();
                yield return null;
                PrepareClinicBoard();
            }
            yield return null;
            // A script reload can restore an uninitialized array as empty.
            if(upperActors==null||upperActors.Length==0){
                var roster=Resources.Load<UpperWardRoster>("UpperWardRoster");
                var placement=roster.Place(this,actors=>upperActors=actors);
                while(placement.MoveNext())yield return null;
            }
            yield return null;
            if(corridorPatients==null)PrepareCorridor();
        }

        void ActivateClinic(){
            // A direct load or a fast crossing finishes the same iterator. Never
            // repeat side effects such as posting notices or adding shelters.
            while(!clinicPrepared)BuildClinicStep();
            foreach(var actor in upperActors)
                if((defeatedUpper&(1<<(int)actor.upperKind))!=0){
                    actor.gameObject.SetActive(false);
                    if(actor.nest)actor.nest.gameObject.SetActive(false);
                }
        }

        void ActivateLevel(int dest){
            if(dest==1)ActivateClinic();
            // Debug floor changes can bypass both sealed doors. Re-arm on return.
            if(level==1&&dest!=1&&upperActors!=null)
                foreach(var actor in upperActors)
                    if(actor.nest)actor.gameObject.SetActive(false);
            stairRetreatAt=float.PositiveInfinity;
            level=dest;
            // The floors share world coordinates, including the injection-room window.
            Shader.SetGlobalFloat(fracture,dest==0&&HasParkBadge?1:0);
            for(int i=0;i<floors.Length;i++){
                floors[i].SetActive(i==dest);
                stairSeals[i].SetActive(i!=dest);
            }
            grounds.SetActive(dest==0);
            // The gardens and the first landing share the same ground datum.
            var offset=Vector3.down*(dest*StoreyHeight);
            stairwell.localPosition=offset;
            if(windowGardens)windowGardens.position=offset;
            // The elevated view would otherwise expose the end of the soil at z=38.94.
            if(eastBank)eastBank.localScale=Vector3.Scale(bankScale,new Vector3(dest==0?1:1.75f,1,1));
            if(dest==1){
                lightsSinceEntry=0;
                UpdateUpperLights(0);
                ResumePediatricMusic();
            }
        }

        const string knightName="나이트 문양의 칩";
        bool hasKnight;
        Texture2D knightArt;
        GameObject knightGlow;

        void TakeKnight(){
            if(hasKnight)return;
            hasKnight=true;
            // This arrival is already saved. Crossing the ward door must not replace it.
            arrivalFrom=-1;
            SaveEntry(Checkpoint.KnightLanding);
            PlayItemPickup(ItemView.Knight);
            opening.Begin(player,ArrivalDialogue.Scene.KnightPickup);
        }

        IEnumerator FindKnight(){
            InSequence=true;
            var body=player.transform;
            var view=player.view;
            var cam=view.transform;
            var beam=player.flashlight;
            float wide=view.fieldOfView,brightness=beam.intensity;
            var start=body.position;
            var initial=body.rotation;
            var eye=cam.position;
            var angle=cam.rotation;
            var stand=new Vector3(-.37f,.02f,44.74f);
            // The broken slab on the third step slopes up towards the blocked flight.
            var drop=new Vector3(-.37f,.793f,45.88f);
            var facing=Quaternion.Euler(0,-20,0);
            var pickup=drop-facing*new Vector3(.16f,0,.415f);
            pickup.y=.36f;
            knightArt=Resources.Load<Texture2D>("KnightChip");
            var chip=PlaceChip(floors[1].transform,drop,ItemView.Knight,knightArt);
            chip.transform.rotation=Quaternion.FromToRotation(Vector3.up,new Vector3(-.25f,1,-1.44f))*Quaternion.Euler(-90,180,0);
            knightGlow.SetActive(false);
            void Shot(Vector3 lens,Vector3 aim,float fov,float light){
                cam.SetPositionAndRotation(lens,Quaternion.LookRotation(aim-lens));
                view.fieldOfView=fov;
                beam.transform.SetPositionAndRotation(lens,cam.rotation);
                beam.intensity=light;
            }
            try{
                if(player.Crouched||player.Busy){
                    player.Teleport(start);
                    body.rotation=initial;
                }
                player.SetPlayerVisible(true);
                beam.enabled=true;
                player.Animate("Walk",.12f);
                // Round the end of the handrail before turning back up the next flight.
                var corner=new Vector3(1.97f,.02f,43.68f);
                float walk=Mathf.Max(.3f,Vector3.Distance(start,corner)/1.65f);
                for(float t=0;t<walk;t+=Time.deltaTime){
                    var pos=Vector3.Lerp(start,corner,t/walk);
                    pos.y=.02f+Mathf.Min(0,(44.8f-pos.z)*.5f);
                    body.SetPositionAndRotation(pos,Quaternion.Slerp(initial,Quaternion.Euler(0,190,0),Phase(t,0,.3f)));
                    var lens=eye+pos-start;
                    var rot=Quaternion.Slerp(angle,Quaternion.Euler(7,188,0),Phase(t,0,.54f));
                    Shot(lens,lens+rot*Vector3.forward,wide,brightness);
                    yield return null;
                }
                for(float t=0;t<1.95f;t+=Time.deltaTime){
                    float u=Mathf.Clamp01(t/1.8f);
                    var a=Vector3.Lerp(corner,new Vector3(-.37f,.02f,43.23f),u);
                    var b=Vector3.Lerp(new Vector3(-.37f,.02f,43.23f),stand,u);
                    body.SetPositionAndRotation(Vector3.Lerp(a,b,u),Quaternion.LookRotation(b-a));
                    Shot(new Vector3(1.56f-.72f*u,1.52f,42.39f),Vector3.Lerp(new Vector3(.62f,1.17f,44.45f),new Vector3(-.28f,1.53f,46.6f),u),57-9*u,brightness);
                    yield return null;
                }
                player.Animate("Idle",.16f);
                opening.Begin(player,ArrivalDialogue.Scene.StairCollapse);
                while(opening.BlocksInput){
                    if(opening.Line==2&&!knightGlow.activeSelf)knightGlow.SetActive(true);
                    yield return null;
                }
                knightGlow.SetActive(false);
                for(float t=0;t<1.1f;t+=Time.deltaTime){
                    float focus=Phase(t,0,1.1f);
                    Shot(drop+new Vector3(.18f,.34f,-.52f)*(1-.35f*focus),drop,40-7*focus,.51f-.28f*focus);
                    yield return null;
                }
                player.ShowEquipment(false);
                player.Animate("Walk",.1f);
                liftedChip=chip.transform;
                knightRestRotation=liftedChip.rotation;
                var surface=liftedChip.forward;
                for(float t=0;t<2.54f;t+=Time.deltaTime){
                    float step=Phase(t,0,.62f);
                    body.SetPositionAndRotation(Vector3.Lerp(stand,pickup,step),Quaternion.Slerp(Quaternion.identity,facing,step));
                    if(t>=.44f&&tumble==null){
                        player.Animate("Idle",.14f);
                        tumble=new HororaTumble(player,holdingTool:false);
                    }
                    // Ease the rim clear of the sloping slab as the fingers close.
                    pawnRest=drop+surface*(.028f*Phase(t,1.23f,1.42f));
                    ReachForChip(t,knightGlow,.68f);
                    var aim=Vector3.Lerp(body.position+Vector3.up*.97f,drop+Vector3.up*.17f,pawnBend);
                    Shot(new Vector3(.72f,1.58f,45.84f),aim+Vector3.up*(pawnLift*.22f),56-9*pawnBend,brightness*.23f);
                    yield return null;
                }
            }finally{
                pawnReach=pawnBend=pawnLift=0;
                knightRestRotation=null;
                liftedChip=null;
                tumble=null;
                Destroy(chip);
                player.Teleport(pickup);
                player.yaw=facing.eulerAngles.y;
                player.pitch=12;
                body.rotation=facing;
                player.ShowEquipment(true);
                beam.intensity=brightness;
                beam.enabled=player.lightOn;
                view.fieldOfView=wide;
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
            Resume(true);
            BeginItemView(ItemView.Knight);
        }

        // All ward meshes share y=0. Rebase on the far landing, out of sight
        // of both doors. Keep the controller velocity, pose and camera orbit.
        void UpdateStairs(){
            var p=player.transform.position;
            if(level==0){
                // Start on crossing, not on scanning the badge. Doubling back cancels the grace period.
                if(p.z<=stairGate.transform.position.z)stairRetreatAt=float.PositiveInfinity;
                else if(stairGate.Open&&float.IsPositiveInfinity(stairRetreatAt))stairRetreatAt=Time.time+2f;
            }
            if(arrivalFrom>=0&&p.z<42&&Mathf.Abs(p.y)<.5f){
                if(arrivalFrom!=level)SaveEntry(level*2+1);
                arrivalFrom=-1;
            }
            if(level==1&&arrivalFrom==0&&!hasKnight&&player.hp>0&&p.z<=46.2f&&p.z>=42&&p.y>=-.82f){
                StartCoroutine(FindKnight());
                return;
            }
            if(p.z<48.8f)return;
            int step=p.y>1&&p.x>1.18f?1:p.y< -1&&p.x<.82f?-1:0;
            if(step==0||level+step<0||level+step>=floors.Length)return;
            if(arrivalFrom<0)arrivalFrom=level;
            var door=stairDoors[level];
            if(door.Open){
                door.Swing(0,door.Side);
                doorAudio.BehindOnStairs(cues,door);
            }
            ActivateLevel(level+step);
            player.ShiftStorey(-step*StoreyHeight);
            Physics.SyncTransforms();
        }
    }

    public partial class HororaPlayer {
        internal void ShiftStorey(float height){
            var offset=Vector3.up*height;
            motor.enabled=false;
            transform.position+=offset;
            motor.enabled=true;
            previousTarget+=offset;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using System.Linq;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string options="Myeongsuk.settings.",checkpoint="Myeongsuk.entry";
        readonly string[] names={"해상도","그래픽","FPS","감마 (밝기)","마우스 감도"};
        readonly int[] values={0,1,0,10,8};
        readonly int[] count={1,4,2,21,19};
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
            var selected=new Vector2Int(PlayerPrefs.GetInt(options+"width",current.x),PlayerPrefs.GetInt(options+"height",current.y));
            values[0]=System.Array.IndexOf(sizes,selected);
            if(values[0]<0)values[0]=System.Array.IndexOf(sizes,current);
            for(int i=1;i<values.Length;i++)values[i]=Mathf.Clamp(PlayerPrefs.GetInt(options+i,values[i]),0,count[i]-1);
            ApplyOptions(sizes[values[0]]!=current);
        }
        void ReleaseOptions(){
            if(pipeline){QualitySettings.renderPipeline=previous;Destroy(pipeline);}
            QualitySettings.vSyncCount=oldVsync;Application.targetFrameRate=oldLimit;
        }
        void Brightness(){
            float adjustment=(values[3]-10)*.1f;
            // Lift shadow detail without overexposing the flashlight's hot spot.
            if(exposure)exposure.postExposure.Override((inside?-.86f:0)+adjustment*(adjustment>0?.65f:1.5f));
            var dim=inside?new Color(.069f,.089f,.115f):new Color(.018f,.023f,.037f);
            if(lockerPivot)dim=Color.Lerp(dim,new Color(.139f,.173f,.226f),shelterFill);
            RenderSettings.ambientLight=Color.Lerp(dim,new Color(.16f,.193f,.24f),adjustment);
        }
        string Setting(int i)=>i switch{
            0=>sizes[values[0]].x+" × "+sizes[values[0]].y,
            1=>new[]{"최상","상","중","하"}[values[1]],
            2=>values[2]==0?"60":"30",
            3=>(values[3]*5).ToString(),
            _=>Sensitivity.ToString("0.0")
        };
        void Change(int i,int dir){
            values[i]=i<3?(values[i]+dir+count[i])%count[i]:Mathf.Clamp(values[i]+dir,0,count[i]-1);
            if(i==0){
                PlayerPrefs.SetInt(options+"width",sizes[values[0]].x);
                PlayerPrefs.SetInt(options+"height",sizes[values[0]].y);
            }else PlayerPrefs.SetInt(options+i,values[i]);
            PlayerPrefs.Save();ApplyOptions(i==0);
        }
        void ApplyOptions(bool resize){
            var size=sizes[values[0]];
            if(resize)Screen.SetResolution(size.x,size.y,Screen.fullScreenMode);
            QualitySettings.vSyncCount=0;Application.targetFrameRate=values[2]==0?60:30;
            if(pipeline){
                pipeline.renderScale=new[]{1.18f,1,.85f,.7f}[values[1]];
                pipeline.shadowDistance=new[]{30f,22f,16f,11f}[values[1]];
            }
            Brightness();
        }
        // 0..7 encode the four floors and their two entry directions.
        const int afterCallCheckpoint=8,afterEmergencyCheckpoint=9,afterExamKeyCheckpoint=10;
        const string patientKey=checkpoint+".patientGimmick";
        const string washroomKey=checkpoint+".washrooms";
        const string mirrorKey=checkpoint+".mirror7131";
        enum EntryMode { NewGame, Load, AfterCall, AfterEmergency, AfterExamKey }
        static EntryMode nextEntry;
        float quickSaveUntil;
        void SaveEntry(int id){
            if(!ReadControls)return;
            PlayerPrefs.SetInt(mapKey,HasMap?1:0);
            PlayerPrefs.SetInt(badgeKey,HasStaffBadge?1:0);
            PlayerPrefs.SetInt(cheeseKey,cheeseCount);
            PlayerPrefs.SetInt(examKeySave,HasRustyExamKey?1:0);
            PlayerPrefs.SetInt(labSave,lab.Save);
            SaveRecords();
            PlayerPrefs.SetInt(pharmacyKey,PharmacyBroken?1:0);
            PlayerPrefs.SetInt(clinicCrossKey,clinicCross?1:0);
            PlayerPrefs.SetInt(knownLocksKey,(int)knownLocks);
            PlayerPrefs.SetInt(releasedKey,(int)releasedDoors);
            PlayerPrefs.SetInt(hallKey,knownHallBlocks);
            PlayerPrefs.SetInt(washroomKey,(int)washroomVisit);
            PlayerPrefs.SetInt(sujinKey,pawnLocation);
            PlayerPrefs.SetInt(mirrorKey,markedPane);
            PlayerPrefs.SetInt(safeSave,(int)safeState);
            PlayerPrefs.SetInt(bowlSave,BowlFilled?1:0);
            PlayerPrefs.SetInt(chipKey,(int)chipState);
            PlayerPrefs.SetInt(patientKey,PatientGimmickCleared?1:0);
            PlayerPrefs.SetInt(checkpoint,id);PlayerPrefs.Save();
            if(id is afterCallCheckpoint or afterEmergencyCheckpoint or afterExamKeyCheckpoint)quickSaveUntil=Time.time+2f;
        }
        void Restart(EntryMode mode){
            nextEntry=mode;
            Resume(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        void StartEntry(){
            var mode=nextEntry;
            nextEntry=EntryMode.NewGame;
            // Only the cheat seeds progress. Loading the checkpoint keeps subsequent discoveries.
            bool examSkip=mode==EntryMode.AfterExamKey;
            int Progress(string key,int afterEmergency=0)=>mode switch{
                EntryMode.Load=>PlayerPrefs.GetInt(key,0),
                EntryMode.AfterEmergency or EntryMode.AfterExamKey=>afterEmergency,
                _=>0
            };
            int id=examSkip?afterExamKeyCheckpoint:Progress(checkpoint,afterEmergencyCheckpoint);
            cheeseCount=mode==EntryMode.Load?Mathf.Clamp(PlayerPrefs.GetInt(cheeseKey,startingCheese),0,startingCheese):startingCheese;
            // The reception checkpoint predates the escape, even in saves with a stale flag.
            SetPatientGimmick(id!=afterCallCheckpoint&&Progress(patientKey,1)==1);
            HasMap=Progress(mapKey,1)==1;
            SetStaffBadge(Progress(badgeKey,1)==1);
            bool rusty=Progress(examKeySave)==1;
            lab=examSkip?LabProgress.KeyRestored:LabProgress.Restore(Progress(labSave),rusty);
            RestoreRecords(mode==EntryMode.Load);
            if(mode==EntryMode.AfterEmergency||examSkip)records.Add(RecordId.Letter);
            if(examSkip){
                records.Add(RecordId.Reagents);
                records.Add(RecordId.Study);
            }
            SetRustyExamKey(rusty);
            knownLocks=(DoorLock)Progress(knownLocksKey,(int)DoorLock.Reception);
            releasedDoors=(DoorLock)Progress(releasedKey);
            if(examSkip)releasedDoors|=DoorLock.DispensaryBoards;
            if(lab.Complete)releasedDoors|=examKeyDoors;
            knownLocks&=~releasedDoors;
            RestoreDispensaryBoards();
            clinicCross=Progress(clinicCrossKey)==1;
            // Only the three original obstructions are known at the emergency skip.
            knownHallBlocks=Progress(hallKey,0b111);
            washroomVisit=(WashroomVisit)Progress(washroomKey,(int)WashroomVisit.MenVisited);
            RestorePawn(examSkip?pawnInBag:Progress(sujinKey));
            SetMarkedPane(Progress(mirrorKey,1));
            RestoreSafe((SafeState)Progress(safeSave,(int)SafeState.DoorUnlocked));
            chipState=(ChipState)Progress(chipKey,(int)ChipState.Identified);
            SetBowlFilled(Progress(bowlSave,1)==1);
            SetPharmacyBroken(Progress(pharmacyKey,1)==1);
            RefreshMapPickup();
            if(mode==EntryMode.NewGame){StartCoroutine(Establish());return;}
            if(mode==EntryMode.AfterCall||id==afterCallCheckpoint){
                FinishReceptionCall(mode==EntryMode.AfterCall);
                return;
            }
            if(id is afterEmergencyCheckpoint or afterExamKeyCheckpoint){
                // The patient breaks the corridor exit. The clinic connecting door stays open.
                emergencyLink.Swing(1,-1);
                if(id==afterExamKeyCheckpoint){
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
            id=Mathf.Clamp(id,0,7);
            open=true;SealEntrance();SetLevel(id/2,(id&1)==1);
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

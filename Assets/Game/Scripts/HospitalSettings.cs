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
        const int afterCallCheckpoint=8;
        const string patientKey=checkpoint+".patientGimmick";
        const string washroomKey=checkpoint+".washrooms";
        const string mirrorKey=checkpoint+".mirror7131";
        enum EntryMode { NewGame, Load, AfterCall }
        static EntryMode nextEntry;
        float quickSaveUntil;
        void SaveEntry(int id){
            if(!ReadControls)return;
            PlayerPrefs.SetInt(mapKey,HasMap?1:0);
            PlayerPrefs.SetInt(badgeKey,HasStaffBadge?1:0);
            PlayerPrefs.SetInt(pharmacyKey,PharmacyBroken?1:0);
            PlayerPrefs.SetInt(clinicCrossKey,clinicCross?1:0);
            PlayerPrefs.SetInt(knownLocksKey,(int)knownLocks);
            PlayerPrefs.SetInt(hallKey,knownHallBlocks);
            PlayerPrefs.SetInt(washroomKey,(int)washroomVisit);
            PlayerPrefs.SetInt(mirrorKey,markedPane);
            PlayerPrefs.SetInt(safeSave,(int)safeState);
            PlayerPrefs.SetInt(bowlSave,BowlFilled?1:0);
            PlayerPrefs.SetInt(chipKey,(int)chipState);
            PlayerPrefs.SetInt(patientKey,PatientGimmickCleared?1:0);
            PlayerPrefs.SetInt(checkpoint,id);PlayerPrefs.Save();
            if(id==afterCallCheckpoint)quickSaveUntil=Time.time+2f;
        }
        void Restart(EntryMode mode){
            nextEntry=mode;
            Resume(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        void StartEntry(){
            var mode=nextEntry;
            nextEntry=EntryMode.NewGame;
            int id=PlayerPrefs.GetInt(checkpoint);
            // The quicksave can still be at reception after collecting the key and escaping.
            SetPatientGimmick(mode==EntryMode.Load&&PlayerPrefs.GetInt(patientKey,0)==1);
            HasMap=mode==EntryMode.Load&&PlayerPrefs.GetInt(mapKey,0)==1;
            SetStaffBadge(mode==EntryMode.Load&&PlayerPrefs.GetInt(badgeKey,0)==1);
            knownLocks=mode==EntryMode.Load?(DoorLock)PlayerPrefs.GetInt(knownLocksKey,0):DoorLock.None;
            clinicCross=mode==EntryMode.Load&&PlayerPrefs.GetInt(clinicCrossKey,0)==1;
            knownHallBlocks=mode==EntryMode.Load?PlayerPrefs.GetInt(hallKey,0):0;
            washroomVisit=mode==EntryMode.Load?(WashroomVisit)PlayerPrefs.GetInt(washroomKey,0):WashroomVisit.None;
            SetMarkedPane(mode==EntryMode.Load?PlayerPrefs.GetInt(mirrorKey,0):0);
            RestoreSafe(mode==EntryMode.Load?(SafeState)PlayerPrefs.GetInt(safeSave,0):SafeState.Locked);
            chipState=mode==EntryMode.Load?(ChipState)PlayerPrefs.GetInt(chipKey,0):ChipState.Missing;
            SetBowlFilled(mode==EntryMode.Load&&PlayerPrefs.GetInt(bowlSave,0)==1);
            SetPharmacyBroken(mode==EntryMode.Load&&PlayerPrefs.GetInt(pharmacyKey,0)==1);
            RefreshMapPickup();
            if(mode==EntryMode.NewGame){StartCoroutine(Establish());return;}
            if(mode==EntryMode.AfterCall||id==afterCallCheckpoint){
                FinishReceptionCall(mode==EntryMode.AfterCall);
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

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Linq;

namespace Ponyeo {
    internal sealed class HospitalSettings {
        const string options="Myeongsuk.settings.";
        // Keep the original indices stable for existing preferences.
        internal const int DisplayMode=6,FirstAudio=7;
        const string brightnessKey=options+"brightness";
        const string languageKey=options+"language";
        internal int Language=>GameText.Language;
        internal void SelectLanguage(int index){
            if(index<0||index>=GameText.Choices.Length)return;
            GameText.Select(GameText.Choices[index].tag);
            PlayerPrefs.SetString(languageKey,GameText.Tag);
            PlayerPrefs.Save();
        }
        static readonly FullScreenMode[] displayModes={FullScreenMode.Windowed,FullScreenMode.ExclusiveFullScreen,FullScreenMode.FullScreenWindow};
        internal static readonly string[] Names={"해상도","그래픽 품질","프레임 제한","화면 밝기","마우스 감도","수직 동기화",
            "화면 모드","전체 음량","BGM","효과음","환경음"};
        internal static int[] Defaults()=>new int[]{0,1,0,90,12,0,1,100,30,40,30};
        readonly int[] values;
        readonly System.Action refreshBrightness;
        readonly int[] count={1,4,2,101,19,2,3,101,101,101,101};
        internal int Maximum(int i)=>count[i]-1;
        internal bool VSync=>values[5]!=0;
        internal Vector2Int[] Sizes {get;private set;}
        Volume volume;
        VolumeProfile ownedProfile;
        ColorAdjustments exposure;
        UniversalRenderPipelineAsset pipeline;
        RenderPipelineAsset previous;
        int oldVsync,oldLimit;
        internal HospitalSettings(int[] values,System.Action refreshBrightness){
            this.values=values;
            this.refreshBrightness=refreshBrightness;
        }

        internal void Load(){
            GameText.Select(PlayerPrefs.GetString(languageKey,"ko"));
            oldVsync=QualitySettings.vSyncCount;oldLimit=Application.targetFrameRate;
            previous=QualitySettings.renderPipeline;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp){
                pipeline=Object.Instantiate(urp);
                QualitySettings.renderPipeline=pipeline;
            }
            volume=Object.FindAnyObjectByType<Volume>();
            // Only the first access creates a private copy. Never destroy a shared
            // profile or a runtime instance supplied by another component.
            if(!volume.HasInstantiatedProfile())ownedProfile=volume.profile;
            var profile=volume.profile;
            if(!profile.TryGet(out exposure))exposure=profile.Add<ColorAdjustments>();
            // A fixed highlight rolloff. No metering or adaptation as props enter the frame.
            if(!profile.TryGet(out Tonemapping tone))tone=profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            if(profile.TryGet(out Bloom bloom))bloom.intensity.Override(.075f);
            var current=new Vector2Int(Screen.width,Screen.height);
            Sizes=Screen.resolutions.Where(r=>r.width>=1024&&r.height>=576).Select(r=>new Vector2Int(r.width,r.height))
                .Append(current).Distinct().OrderBy(s=>s.x).ThenBy(s=>s.y).ToArray();
            count[0]=Sizes.Length;
            var selected=new Vector2Int(PlayerPrefs.GetInt(options+"width",1600),PlayerPrefs.GetInt(options+"height",1024));
            values[0]=System.Array.IndexOf(Sizes,selected);
            if(values[0]<0)values[0]=System.Array.IndexOf(Sizes,current);
            // Preserve the old exposure range and move its neutral point from 50 to 90.
            int legacy=Mathf.Clamp(PlayerPrefs.GetInt(options+"3",10),0,20);
            values[3]=legacy<=10?legacy*9:80+legacy;
            for(int i=1;i<values.Length;i++){
                string key=i==3?brightnessKey:options+i;
                values[i]=Mathf.Clamp(PlayerPrefs.GetInt(key,values[i]),0,count[i]-1);
                if(i>=FirstAudio)HospitalAudio.SetVolume((SoundBus)(i-FirstAudio),values[i]);
            }
            ApplyOptions(Sizes[values[0]]!=current||displayModes[values[DisplayMode]]!=Screen.fullScreenMode);
        }
        internal void Release(){
            if(ownedProfile){
                if(volume&&volume.HasInstantiatedProfile()&&volume.profile==ownedProfile)volume.profile=null;
                foreach(var component in ownedProfile.components)
                    if(component)Object.Destroy(component);
                Object.Destroy(ownedProfile);
            }
            if(pipeline){QualitySettings.renderPipeline=previous;Object.Destroy(pipeline);}
            QualitySettings.vSyncCount=oldVsync;Application.targetFrameRate=oldLimit;
        }
        internal void ApplyLighting(float indoorBlend,bool inDarkRoom,float shelterFill){
            float adjustment=(values[3]-90)/(values[3]<=90?90f:10f);
            // Lift shadow detail without overexposing the flashlight's hot spot.
            if(exposure)exposure.postExposure.Override(-.86f*indoorBlend+adjustment*(adjustment>0?.65f:1.5f));
            var dim=Color.Lerp(new Color(.018f,.023f,.037f),new Color(.069f,.089f,.115f),indoorBlend);
            if(shelterFill>0)dim=Color.Lerp(dim,new Color(.139f,.173f,.226f),shelterFill);
            RenderSettings.ambientLight=Color.Lerp(dim,new Color(.16f,.193f,.24f),adjustment)*(inDarkRoom?.004f:1f);
        }
        internal void SetOption(int i,int value){
            if(i==2&&VSync)return;
            value=i is 3 or 4||i>=FirstAudio?Mathf.Clamp(value,0,count[i]-1):(value+count[i])%count[i];
            if(values[i]==value)return;
            values[i]=value;
            if(i==0){
                PlayerPrefs.SetInt(options+"width",Sizes[values[0]].x);
                PlayerPrefs.SetInt(options+"height",Sizes[values[0]].y);
            }else PlayerPrefs.SetInt(i==3?brightnessKey:options+i,values[i]);
            // Apply slider input live and flush preferences once on exit.
            if(i>=FirstAudio)HospitalAudio.SetVolume((SoundBus)(i-FirstAudio),value);
            else if(i==3)refreshBrightness();
            else if(i!=4)ApplyOptions(i==0||i==DisplayMode);
        }
        void ApplyOptions(bool resize){
            var size=Sizes[values[0]];
            if(resize)Screen.SetResolution(size.x,size.y,displayModes[values[DisplayMode]]);
            QualitySettings.vSyncCount=VSync?1:0;
            Application.targetFrameRate=VSync?-1:values[2]==0?60:30;
            if(pipeline){
                pipeline.renderScale=new[]{1.18f,1,.85f,.7f}[values[1]];
                pipeline.shadowDistance=new[]{30f,22f,16f,11f}[values[1]];
            }
            refreshBrightness();
        }
    }
}

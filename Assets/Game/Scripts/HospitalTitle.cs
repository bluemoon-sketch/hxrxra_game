using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly string[] titleEntries={"게임 시작","불러오기","설정","게임 종료"};

        string gameTitle,gameSubtitle;
        void RefreshGameTitle(){
            var lines=GameText.Get("game.title").Split('\n');
            gameTitle=lines[0];
            gameSubtitle=lines.Length>1?lines[1]:"";
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // Localize the caption without changing the product name used for saves and settings.
            var caption=GameText.Tag switch{
                "ko"=>gameTitle+" - "+gameSubtitle,
                "ja"=>gameTitle+" ― "+gameSubtitle+" ―",
                "zh-Hans" or "zh-Hant"=>gameTitle+"："+gameSubtitle,
                _=>gameTitle+" – "+gameSubtitle
            };
            SetPlayerCaption(caption);
#endif
            if(GameText.Tag=="ko")gameTitle=string.Join(" ",gameTitle.ToCharArray());
            titleType=subtitleType=null;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern System.IntPtr FindWindowEx(System.IntPtr parent,System.IntPtr after,string windowClass,string name);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(System.IntPtr window,out uint processId);
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool SetWindowText(System.IntPtr window,string text);
        static void SetPlayerCaption(string caption){
            // A second copy or the editor may also have a Unity window open.
            using var playerProcess=System.Diagnostics.Process.GetCurrentProcess();
            var window=System.IntPtr.Zero;
            while((window=FindWindowEx(System.IntPtr.Zero,window,"UnityWndClass",null))!=System.IntPtr.Zero){
                GetWindowThreadProcessId(window,out uint owner);
                if(owner!=playerProcess.Id)continue;
                SetWindowText(window,caption);
                break;
            }
        }
#endif
        Font titleFont;
        Font DisplayFont=>GameText.Language==0&&titleFont?titleFont:GameFonts.Current;
        void EnsureTitleFont(){
            if(titleFont)return;
            var logo=Font.CreateDynamicFontFromOSFont(new[]{"Batang","Noto Serif KR","Malgun Gothic"},82);
            if(logo)sceneAssets.Own(logo);
            titleFont=logo&&logo.HasCharacter('명')?logo:GameFonts.For("ko");
        }
        [System.NonSerialized] GUIStyle titleType,subtitleType,titleOption;
        Font latinTitleFont;
        void EnsureTitleStyles(){
            if(titleType!=null)return;
            var font=DisplayFont;
            bool latin=GameText.Tag is "en" or "fr" or "it" or "de" or "es-ES";
            if(latin){
                if(!latinTitleFont)latinTitleFont=sceneAssets.Own(Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman"},82));
                if(latinTitleFont)font=latinTitleFont;
            }
            titleType=new GUIStyle(style){font=font,fontSize=latin?72:82,wordWrap=false};
            subtitleType=new GUIStyle(titleType){fontSize=31};
        }
        bool onTitle,startRequested,loadFromTitle;
        const float titleMusicGain=.47f;
        AudioSource titleMusic;
        float titleAge,titleOpacity;
        int titleChoice;
        Vector2? lastTitleMouse;

        // All changes are local to the title wait. The opening pan uses the original night lighting.
        Light titleMoon;
        const float firstWindow=10,secondWindow=firstWindow+25,windowDuration=3;
        const float windowPeak=.13f;
        float moonRest,nextStrike,flashAge,thunderAt;
        AudioClip[] titleThunder;
        int nextRoll;
        Color fogRest;
        Renderer titleFacade;
        Material[] facadeRest;
        Material windowGlow;
        GameObject windowFigure;

        void BeginTitleWeather(){
            titleMoon=moon.GetComponent<Light>();
            moonRest=titleMoon.intensity;
            fogRest=RenderSettings.fogColor;
            nextStrike=Random.Range(4.5f,7.5f);
            flashAge=1;
            thunderAt=float.PositiveInfinity;
            titleThunder=new[]{
                Resources.Load<AudioClip>("WardAudio/TitleThunder1"),
                Resources.Load<AudioClip>("WardAudio/TitleThunder2")
            };
            nextRoll=Random.Range(0,titleThunder.Length);
        }

        void TitleWeather(float now,float dt){
            if(now>=nextStrike){
                flashAge=0;
                thunderAt=now+Random.Range(.4f,.85f);
                nextStrike=now+Random.Range(11f,20f);
                // Leave both glimpses clear of lightning and its delayed thunder.
                float reveal=nextStrike<firstWindow+windowDuration+1?firstWindow:secondWindow;
                if(nextStrike>reveal-2&&nextStrike<reveal+windowDuration+1)
                    nextStrike=reveal+windowDuration+1.5f;
            }
            if(flashAge<.7f){
                // One quick rise and a longer, soft decay in the clouds.
                float glow=Mathf.SmoothStep(0,1,flashAge/.075f)*Mathf.Exp(-6.6f*Mathf.Max(0,flashAge-.075f));
                flashAge+=dt;
                if(flashAge>=.7f)glow=0;
                titleMoon.intensity=moonRest+.47f*glow;
                RenderSettings.fogColor=Color.Lerp(fogRest,new Color(.23f,.31f,.42f),glow);
            }
            if(now>=thunderAt){
                thunderAt=float.PositiveInfinity;
                // Layer the roll over the rain, following its outdoor gain without restarting the loop.
                var roll=titleThunder[nextRoll];
                nextRoll=(nextRoll+1)%titleThunder.Length;
                if(roll)weather.PlayOneShot(roll,.86f);
            }
            float time=now-(now<secondWindow?firstWindow:secondWindow);
            if(time>=0&&time<windowDuration){
                if(!windowGlow)LightTitleWindow();
                float fade=Mathf.SmoothStep(0,1,time/.55f)*Mathf.SmoothStep(0,1,(windowDuration-time)/.38f);
                // Brief, uneven dips in the fluorescent tube, never a full blackout.
                float Dip(float center,float width)=>Mathf.SmoothStep(1,0,Mathf.Abs(time-center)/width);
                float power=1-.14f*Dip(.36f,.11f)-.09f*Dip(.62f,.08f)-.12f*Dip(2.15f,.16f);
                windowGlow.SetFloat("_Light",windowPeak*fade*power);
            }else if(windowGlow)ClearTitleWindow();
        }

        void LightTitleWindow(){
            titleFacade=grounds.transform.Find("Sanatorium").GetComponentInChildren<Renderer>();
            facadeRest=titleFacade.sharedMaterials;
            windowGlow=new Material(Resources.Load<Shader>("TitleWindow"));
            windowGlow.SetTexture("_BaseMap",facadeRest[0].GetTexture("_BaseMap"));
            titleFacade.sharedMaterials=new[]{facadeRest[0],windowGlow};

            // The front windows are recesses in the facade. Keep the figure between glass and sill.
            windowFigure=Instantiate(Resources.Load<GameObject>("WashroomSujin"),grounds.transform,false);
            var pose=windowFigure.GetComponent<Animation>();
            pose.Stop();
            pose.clip.SampleAnimation(windowFigure,0);
            pose.enabled=false;
            var actor=windowFigure.transform;
            actor.localPosition=new Vector3(-1.14f,8.36f,.092f);
            actor.localRotation=Quaternion.Euler(0,180,0);
            actor.localScale=new Vector3(1.06f,1.1f,.34f);
            var skin=windowFigure.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial=facadeRest[0];
            var ink=new MaterialPropertyBlock();
            ink.SetColor("_BaseColor",Color.black);
            skin.SetPropertyBlock(ink);
            skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void ClearTitleWindow(){
            if(titleFacade)titleFacade.sharedMaterials=facadeRest;
            if(windowFigure)windowFigure.SetActive(false);
            Destroy(windowFigure);
            Destroy(windowGlow);
            titleFacade=null;
            windowFigure=null;
            windowGlow=null;
            facadeRest=null;
        }

        void EndTitleWeather(){
            thunderAt=float.PositiveInfinity;
            if(titleMoon){
                titleMoon.intensity=moonRest;
                RenderSettings.fogColor=fogRest;
                titleMoon=null;
            }
            if(windowGlow)ClearTitleWindow();
        }
        void StartTitleMusic(){
            titleMusic=MusicLoop(gameObject,"WardAudio/TitleMusic",titleMusicGain);
        }
        void StopTitleMusic()=>StopMusic(ref titleMusic);
        void OnDisable(){
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=RenderRoomOutline;
            StopTitleMusic();
            StopBattleMusic();
            StopMusic(ref bedroomMusic);
            StopMusic(ref chaseMusic);
            chaseActive=false;
            if(onTitle)EndTitleWeather();
        }
        IEnumerator WaitForStart(){
            onTitle=true;
            BeginTitleWeather();
            if(ReadControls&&!startRequested)StartTitleMusic();
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            EnsureTitleFont();
            // The camera and the courtyard stay live. Only the opening camera move waits.
            while(ReadControls&&!startRequested){
                titleAge+=Time.deltaTime;
                titleOpacity=Mathf.SmoothStep(0,1,titleAge/.9f);
                TitleWeather(titleAge,Time.deltaTime);
                AdvanceTitleIdle();
                yield return null;
            }
            EndTitleWeather();
            startRequested=true;
            Resume(false);
            while(titleOpacity>0||hopPhase!=0){
                titleAge+=Time.deltaTime;
                titleOpacity=Mathf.MoveTowards(titleOpacity,0,Time.deltaTime*4);
                if(titleMusic)titleMusic.volume=titleMusicGain*titleOpacity;
                if(hopPhase!=0)AdvanceTitleIdle();
                yield return null;
            }
            StopTitleMusic();
            onTitle=false;
        }

        void TitleInput(Keyboard k){
            if(startRequested)return;
            if(page!=0){
                if(BackPressed(k))Back();
                else MenuPageKeys(k);
                return;
            }
            int n=titleEntries.Length;
            if(k.upArrowKey.wasPressedThisFrame)titleChoice=(titleChoice+n-1)%n;
            if(k.downArrowKey.wasPressedThisFrame)titleChoice=(titleChoice+1)%n;
            if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)ChooseTitle(titleChoice);
        }
        void ChooseTitle(int choice){
            titleChoice=choice;
            switch(choice){
                case 0:
                    if(saveStore.HasSave)OpenMenuPage(NewGamePrompt);
                    else startRequested=true;
                    break;
                case 1:OpenMenuPage(LoadPrompt);break;
                case 2:OpenMenuPage(3);break;
                case 3:OpenMenuPage(QuitPrompt);break;
            }
        }

        void DrawTitle(){
            EnsureTitleStyles();
            titleOption??=new GUIStyle(style){fontSize=23};
            void Lettering(Rect rect,string text,GUIStyle type,Color color){
                MenuLabel(new Rect(rect.x+1,rect.y+2,rect.width,rect.height),text,type,new Color(0,0,0,.85f*titleOpacity));
                color.a*=titleOpacity;
                MenuLabel(rect,text,type,color);
            }
            var ivory=new Color(1,.96f,.86f);
            // Anchor to the camera frame so lamps and the hospital sign stay unobscured.
            float headerY=uiBounds.y+uiBounds.height*.145f;
            Lettering(new Rect(100,headerY-66,1080,132),gameTitle,titleType,ivory);
            Lettering(new Rect(180,headerY+48,920,56),gameSubtitle,subtitleType,new Color(1,.66f,.54f));
#if HORORA_DEMO
            if(page==0&&!startRequested)DrawChannels();
#endif
            var mouse=Event.current.mousePosition;
            bool moved=lastTitleMouse.HasValue&&lastTitleMouse.Value!=mouse;
            if(Event.current.type==EventType.Repaint)lastTitleMouse=mouse;
            for(int i=0;i<titleEntries.Length;i++){
                float half=settings.Language==0?116:164;
                var button=new Rect(640-half,uiBounds.y+uiBounds.height*.33f-24+i*49,half*2,48);
                if(page==0&&moved&&button.Contains(mouse))titleChoice=i;
                bool selected=i==titleChoice;
                Lettering(button,titleEntries[i],titleOption,selected?ivory:new Color(.8f,.84f,.87f));
                if(selected){
                    GUI.color=new Color(.92f,.85f,.70f,.8f*titleOpacity);
                    GUI.DrawTexture(new Rect(button.x+19,button.center.y,31,1),Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(button.xMax-50,button.center.y,31,1),Texture2D.whiteTexture);
                }
                if(page==0&&!startRequested&&GUI.Button(button,GUIContent.none,GUIStyle.none))ChooseTitle(i);
            }
            GUI.color=Color.white;
        }

        // Layer a shoulder roll and a glance at the upper windows on the breathing loop.
        // The imported animation writes the bones afresh before each LateUpdate.
        const float idleCycle=26;
        void PoseTitleIdle(){
            float t=titleAge%idleCycle;
            if(t>=4&&t<6.6f){
                float u=(t-4)/2.6f;
                float weight=Mathf.Sin(Mathf.PI*u)*titleOpacity;
                float angle=4*Mathf.PI*u;
                float lift=(1-Mathf.Cos(angle))*.5f*weight;
                float swing=Mathf.Sin(angle)*weight;
                chest.rotation=Quaternion.Euler(-5*lift,-9*swing,7*lift)*chest.rotation;
                arm.rotation=Quaternion.Euler(34*swing,0,32*lift)*arm.rotation;
                elbow.rotation=Quaternion.AngleAxis(-38*lift,Vector3.right)*elbow.rotation;
                head.rotation=Quaternion.Euler(6*lift,6*swing,-12*lift)*head.rotation;
            }else if(t>=12&&t<15.6f){
                float look=Mathf.SmoothStep(0,1,(t-12)/1.1f)*Mathf.SmoothStep(0,1,(15.6f-t)/1.2f)*titleOpacity;
                chest.rotation=Quaternion.Euler(-5*look,-10*look,0)*chest.rotation;
                head.rotation=Quaternion.Euler(-12*look,-24*look,5*look)*head.rotation;
            }
        }

        // Two short hops, with planted anticipation and landing. Only the visual moves.
        const float windup=.18f,airTime=.31f,settle=.22f;
        int hopPhase;
        Vector3 groundedVisual;
        void AdvanceTitleIdle(){
            const float hop=windup+airTime+settle;
            float t=titleAge%idleCycle-20;
            if(t<0||t>=2*hop||startRequested&&t%hop<windup&&hopPhase==3){
                if(hopPhase!=0){
                    player.visual.localPosition=groundedVisual;
                    player.Animate("Idle",.12f);
                    hopPhase=0;
                }
                return;
            }
            float local=t%hop;
            int phase=local<windup?1:local<windup+airTime?2:3;
            if(phase!=hopPhase){
                if(hopPhase==0)groundedVisual=player.visual.localPosition;
                if(phase==1)player.Timed("Load",windup,.055f);
                else if(phase==2)player.Timed("Jump",airTime,.045f);
                else player.Timed("Land",settle,.045f);
                hopPhase=phase;
            }
            float air=Mathf.Clamp(local-windup,0,airTime);
            player.visual.localPosition=groundedVisual+Vector3.up*(4.905f*air*(airTime-air));
        }
    }
}

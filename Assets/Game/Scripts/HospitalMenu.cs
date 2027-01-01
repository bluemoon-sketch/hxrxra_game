using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public Texture2D pauseArt,actionPlate;
        static readonly Key[] defaults={Key.W,Key.S,Key.A,Key.D,Key.LeftShift,Key.LeftCtrl,Key.Space,Key.E,Key.F,Key.Q,Key.Digit1,Key.Digit2,Key.Digit3,Key.M,Key.I,Key.C,
#if !HORORA_DEMO
            Key.R,
            Key.T,
#endif
        };
        static readonly string[] commands={"앞으로","뒤로","왼쪽","오른쪽","달리기","앉기","회피 / 전진","상호작용","손전등 전원","깨살 권법","손전등 전원 (보조)","깨살 1호 장착 / 해제","깨살 3호 장착 / 해제","지도 열기 / 닫기","인벤토리 열기 / 닫기","치즈 먹기",
#if !HORORA_DEMO
            "궁극기",
            "복장 변경",
#endif
        };
        readonly Key[] keys=(Key[])defaults.Clone();
        int page,waiting=-1,resumeFrame=-1;
#if HORORA_DEMO
        const string prefix="Myeongsuk.demo.controls.";
        const bool cheatsOpen=false;
        static bool ReservedKey(Key key)=>key is Key.Tab or Key.F1 or Key.F2 or Key.R or Key.T;
#else
        static bool ReservedKey(Key key)=>key is Key.Tab or Key.F1 or Key.F2;
        int cheatFloor;
        bool cheatsOpen=>cheatFloor!=0;
        float cheatScroll;
        static readonly (EntryMode mode,string title)[] firstFloorCheats={
            (EntryMode.AfterCall,"원무과  ·  통화 직후"),
            (EntryMode.AfterEmergency,"응급실  ·  연출 직후"),
            (EntryMode.AfterExamKey,"제2 진료실 열쇠 획득 직후"),
            (EntryMode.AfterGuardKeys,"관리실 열쇠 3개 획득 직후"),
            (EntryMode.AfterPharmacyNote,"약국 쪽지 획득 직후"),
            (EntryMode.EnterStorage,"창고 진입 직후"),
            (EntryMode.AfterWarden,"워든 처치 후"),
            (EntryMode.EnterGenerator,"비상발전기실 진입 직후"),
            (EntryMode.UpstairsGate,"1층 완료  ·  2층 계단 입구")
        };
        static readonly (EntryMode mode,string title)[] secondFloorCheats={
            (EntryMode.Outpatient,"2층 외래  ·  계단 앞"),
            (EntryMode.AfterNeurologyBoards,"신경과  ·  빠루로 문 개방 직후"),
            (EntryMode.EnterScopeTwo,"제2내시경실  ·  진입 직후"),
            (EntryMode.BraceFilm,"특수촬영실  ·  각목 설치 직후"),
            (EntryMode.ExitScopeOne,"제1내시경실  ·  복도로 나온 직후"),
            (EntryMode.AfterFigures,"희생양을 찾아!  ·  점프스케어 직후"),
            (EntryMode.AfterFlowers,"소아청소년과  ·  무궁화 놀이 직후"),
            (EntryMode.ClearScope,"제1내시경실  ·  장애물 제거 직후"),
            (EntryMode.BlockDressing,"탈의실  ·  문을 막은 직후"),
            (EntryMode.AfterBloodDrawKey,"폐기능검사실  ·  채혈실 열쇠 획득 직후"),
            (EntryMode.EnterTreatment,"처치실  ·  진입 직후"),
            (EntryMode.ClearDressing,"탈의실  ·  장애물 제거 직후"),
            (EntryMode.EnterOrthopedics,"정형외과  ·  진입 직후")
        };
        const string prefix="Myeongsuk.controls.";
#endif
        void LoadKeys(){
            for(int i=0;i<keys.Length;i++){
                var value=(Key)PlayerPrefs.GetInt(prefix+i,(int)defaults[i]);
                if(value!=Key.None&&value!=Key.Escape&&Enum.IsDefined(typeof(Key),value))keys[i]=value;
            }
            // Keep older bindings when a newly added action's default key is already in use.
            for(int i=0;i<keys.Length;i++)
                if(ReservedKey(keys[i])||Array.IndexOf(keys,keys[i],0,i)>=0)
                    keys[i]=Array.Find(defaults,key=>Array.IndexOf(keys,key)<0);
        }
        void SaveKeys(){
            for(int i=0;i<keys.Length;i++)PlayerPrefs.SetInt(prefix+i,(int)keys[i]);
            PlayerPrefs.Save();
        }
        static readonly System.Collections.Generic.Dictionary<Key,string> keyLabels=new();
        static string KeyLabel(Key k){
            if(keyLabels.TryGetValue(k,out var label))return label;
            return keyLabels[k]=k switch{
                Key.LeftShift=>"Shift",Key.LeftCtrl=>"Ctrl",Key.RightShift=>"R Shift",Key.RightCtrl=>"R Ctrl",
                Key.LeftAlt=>"Alt",Key.RightAlt=>"R Alt",_=>k.ToString().Replace("Digit","").Replace("Arrow","")
            };
        }
        public string Binding(Key action)=>KeyLabel(keys[Array.IndexOf(defaults,action)]);
        public bool Held(Key action){
            if(action==Key.LeftShift&&!suppressMouseSprint&&Mouse.current?.rightButton.isPressed==true)return true;
            var k=Keyboard.current;var bound=keys[Array.IndexOf(defaults,action)];
            if(k[bound].isPressed)return true;
            Key alt=action switch{Key.W=>Key.UpArrow,Key.A=>Key.LeftArrow,Key.S=>Key.DownArrow,Key.D=>Key.RightArrow,Key.LeftShift=>Key.RightShift,Key.LeftCtrl=>Key.RightCtrl,_=>Key.None};
            return alt!=Key.None&&Array.IndexOf(keys,alt)<0&&k[alt].isPressed;
        }
        public bool Down(Key action)=>Keyboard.current[keys[Array.IndexOf(defaults,action)]].wasPressedThisFrame;
        static bool BackPressed(Keyboard k)=>k.escapeKey.wasPressedThisFrame||Mouse.current?.rightButton.wasPressedThisFrame==true;
        void Back(){
            if(page==3&&picker!=noPicker){picker=noPicker;return;}
            if(page==3)LeaveSettings();
            if(waiting>=0)waiting=-1;
            else if(page==2)page=1;
            else if(page==1&&controlsFromSettings){
                controlsFromSettings=false;
                page=3;
            }
            else if(page!=0)page=0;
            else {Resume(false);resumeFrame=Time.frameCount;}
        }
#if !HORORA_DEMO
        bool HandleCheats(Keyboard k){
            if(paused&&!cheatsOpen)return false;
            int requested=k.altKey.isPressed?0:k.f1Key.wasPressedThisFrame?1:k.f2Key.wasPressedThisFrame?2:0;
            if(requested==0&&!(cheatsOpen&&BackPressed(k)))return cheatsOpen;
            bool wasOpen=cheatsOpen;
            cheatFloor=requested==cheatFloor?0:requested;
            cheatScroll=0;
            if(wasOpen&&cheatsOpen)return true;
            // Keep the dialogue active so its coroutine waits while the menu is up.
            if(opening&&opening.canvas)opening.canvas.enabled=!cheatsOpen;
            if(patientSound){
                if(cheatsOpen)patientSound.Pause();else patientSound.UnPause();
            }
            if(pharmacySound){
                if(cheatsOpen)pharmacySound.Pause();else pharmacySound.UnPause();
            }
            if(sobs){
                if(cheatsOpen)sobs.Pause();else sobs.UnPause();
            }
            if(bowlSound){
                if(cheatsOpen)bowlSound.Pause();else bowlSound.UnPause();
            }
            if(prySound){
                if(cheatsOpen)prySound.Pause();else prySound.UnPause();
            }
            if(Ringing){
                if(cheatsOpen)phoneRing.Pause();else phoneRing.UnPause();
            }
            if(onTitle)PauseMusic(titleMusic,cheatsOpen);
            if(InFlashback)PauseMusic(mobileAudio,cheatsOpen);
            Resume(cheatsOpen);
            if(!cheatsOpen)resumeFrame=Time.frameCount;
            return true;
        }
#endif
        bool HandleMenu(Keyboard k){
            if(mapOpen){
                if(HandleMapInput(k)){
                    mapOpen=false;Resume(false);resumeFrame=Time.frameCount;
                }
                return true;
            }
            if(!paused&&CanViewMap&&Down(Key.M)){
                OpenFloorMap();
                return true;
            }
            // Right click is sprint during gameplay. Only ESC can open the pause menu.
            if(paused?BackPressed(k):k.escapeKey.wasPressedThisFrame){
                if(!paused){
                    pauseChoice=0;
                    pausePointer=null;
                    Resume(true);
                }else Back();
                return true;
            }
            if(!paused)return false;
            if(page==0)PauseKeys(k);
            else MenuPageKeys(k);
            return true;
        }
        void MenuPageKeys(Keyboard k){
            if(MenuPromptOpen){MenuPromptKeys(k);return;}
            if(page==3){SettingKeys(k);return;}
            if(page==2&&waiting>=0){
                foreach(var key in k.allKeys){
                    if(!key.wasPressedThisFrame||key.keyCode==Key.None||ReservedKey(key.keyCode))continue;
                    var other=Array.IndexOf(keys,key.keyCode);
                    if(other>=0)keys[other]=keys[waiting];
                    keys[waiting]=key.keyCode;SaveKeys();waiting=-1;break;
                }
            }
        }
        [NonSerialized] GUIStyle title,caption,menuText,hospitalName,floorStamp;
        [NonSerialized] Texture2D hospitalMark,hospitalFloorTape,hospitalHeaderStroke,menuBrush;
        static readonly Color rose=new(1,.671f,.657f);
        void DrawMenuBrush(Rect area){
            if(!menuBrush)menuBrush=Resources.Load<Texture2D>("InventoryTabBrush");
            GUI.color=rose;
            GUI.DrawTexture(area,menuBrush);
            GUI.color=Color.white;
        }
        void DrawMenuTape(Rect area){
            if(!hospitalFloorTape)hospitalFloorTape=Resources.Load<Texture2D>("HospitalFloorTape");
            GUI.DrawTexture(area,hospitalFloorTape);
        }
        void DrawHospitalBackdrop(){
            // The original artwork includes its own cross and rule. Keep them outside
            // the crop so the header follows the menu grid at every aspect ratio.
            float ratio=uiBounds.width*pauseArt.height/(uiBounds.height*pauseArt.width);
            float h=Mathf.Min(.84f,1/ratio),w=h*ratio;
            GUI.DrawTextureWithTexCoords(uiBounds,pauseArt,new Rect((1-w)*.5f,0,w,h));
        }

        void DrawHospitalHeader(){
            if(InventoryOpen)DrawInventoryBackdrop();
            else DrawHospitalBackdrop();
            hospitalName??=new GUIStyle(caption){
                font=GameFonts.Current,fontSize=22,fontStyle=FontStyle.Bold,
                padding=new RectOffset(),wordWrap=false
            };
            if(!hospitalMark)hospitalMark=Resources.Load<Texture2D>("HospitalMark");
            GUI.DrawTexture(new Rect(83,26,46,46),hospitalMark);
            menuMeasure.text=GameText.T("명숙 종합병원");
            var nameRect=new Rect(140,29,Mathf.Ceil(hospitalName.CalcSize(menuMeasure).x)+2,40);
            OptionText(nameRect,menuMeasure.text,hospitalName,new Color(.91f,.94f,.95f));
            if(!onTitle&&!cheatsOpen){
                floorStamp??=new GUIStyle(hospitalName){fontSize=18,alignment=TextAnchor.MiddleCenter};
                var saved=GUI.matrix;
                const float badgeGap=20,badgeHalfWidth=24;
                var badgeCenter=new Vector3(nameRect.xMax+badgeGap+badgeHalfWidth,nameRect.center.y,0);
                GUI.matrix=saved*Matrix4x4.TRS(badgeCenter,Quaternion.Euler(0,0,-4),Vector3.one);
                DrawMenuTape(new Rect(-badgeHalfWidth,-13,badgeHalfWidth*2,26));
                OptionText(new Rect(-badgeHalfWidth,-14,badgeHalfWidth*2,28),(level+1)+"F",floorStamp,new Color(.14f,.09f,.1f));
                GUI.matrix=saved;
            }
            if(!hospitalHeaderStroke)hospitalHeaderStroke=Resources.Load<Texture2D>("HospitalHeaderStroke");
            SafeRect(new Rect(87,86,1106,1),silverRule);
            GUI.DrawTexture(new Rect(85,82.5f,425,8),hospitalHeaderStroke);
        }
        void DrawMenuBackground(string heading){
            title??=new GUIStyle(style){fontSize=37,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
            caption??=new GUIStyle(style){fontSize=16,alignment=TextAnchor.MiddleLeft};
            menuText??=new GUIStyle(style){fontSize=19,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(21,16,0,0)};
            DrawHospitalHeader();
            MenuLabel(new Rect(86,109,520,52),heading,title,Color.white);
        }
        void Menu(){
            if(MenuPromptOpen&&!cheatsOpen){
                if(onTitle)DrawTitle();
                else{
                    DrawMenuBackground("일시정지");
                    DrawPause();
                }
                DrawMenuPrompt();
                return;
            }
#if !HORORA_DEMO
            if(cheatsOpen){
                DrawMenuBackground(GameText.Format("debug.floor",cheatFloor));
                DrawCheats();
                return;
            }
#endif
            DrawMenuBackground(new[]{"일시정지","조작 방법","키 설정","설정"}[page]);
            if(page==0){DrawPause();return;}
            if(page==3){DrawSettings();return;}
            DrawControls(page==2);
        }
#if !HORORA_DEMO
        void DrawCheats(){
            var cheatEntries=cheatFloor==1?firstFloorCheats:secondFloorCheats;
            void Label(float x,float y,string text,GUIStyle font,Color color){
                GUI.color=color;HospitalHud.Label(new Rect(x,y,1120,52),text,font);GUI.color=Color.white;
            }
            bool Action(Rect r,string label,string val="",bool selected=false){
                bool over=r.Contains(Event.current.mousePosition);
                GUI.color=over||selected?rose:new Color(.84f,.91f,.98f,.90f);
                GUI.DrawTexture(r,actionPlate);GUI.color=Color.white;
                HospitalHud.Label(GameText.Language==0||val==""?r:new Rect(r.x,r.y,r.width-70,r.height),label,menuText);
                if(val!=""){
                    GUI.color=selected?rose:new Color(.82f,.88f,.91f);
                    HospitalHud.Label(new Rect(r.xMax-153,r.y,144,r.height),val,style);GUI.color=Color.white;
                }
                return GUI.Button(r,GUIContent.none,GUIStyle.none);
            }
            const float step=69,row=55;
            var list=new Rect(87,202,440,5*step+row);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel){
                cheatScroll+=e.delta.y*step/3;
                e.Use();
            }
            cheatScroll=DrawPageScroll(new Rect(list.xMax+6,list.y,30,list.height),cheatScroll,(cheatEntries.Length-1)*step+row);
            GUI.BeginGroup(list);
            for(int i=0;i<cheatEntries.Length;i++){
                var entry=cheatEntries[i];
                if(Action(new Rect(0,i*step-cheatScroll,list.width,row),$"{i+1:00}     {GameText.T(entry.title)}",$"{cheatFloor}F"))Restart(entry.mode);
            }
            GUI.EndGroup();
            Label(87,608,"선택한 지점으로 이동하고 기존 저장 기록을 덮어씁니다.",caption,Color.white);
            Label(87,648,"ESC     게임으로 돌아가기",caption,rose);
        }
#endif
    }
}

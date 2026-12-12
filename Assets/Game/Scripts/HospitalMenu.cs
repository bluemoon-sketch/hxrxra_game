using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public Texture2D pauseArt,actionPlate;
        static readonly Key[] defaults={Key.W,Key.S,Key.A,Key.D,Key.LeftShift,Key.LeftCtrl,Key.Space,Key.E,Key.F,Key.Q,Key.Digit1,Key.Digit2,Key.Digit3,Key.M,Key.I};
        static readonly string[] commands={"앞으로","뒤로","왼쪽","오른쪽","달리기","앉기","점프","상호작용","손전등 전원","깨살 권법","손전등 장착 / 해제","빠루 장착 / 해제","절단기 장착 / 해제","지도 열기 / 닫기","인벤토리 열기 / 닫기"};
        const int controlRows=8,controlColumnWidth=505;
        readonly Key[] keys=(Key[])defaults.Clone();
        int page,waiting=-1,resumeFrame=-1;
        bool cheatsOpen;
        const string prefix="Myeongsuk.controls.";
        void LoadKeys(){
            for(int i=0;i<keys.Length;i++){
                var value=(Key)PlayerPrefs.GetInt(prefix+i,(int)defaults[i]);
                if(value!=Key.None&&value!=Key.Escape&&Enum.IsDefined(typeof(Key),value))keys[i]=value;
            }
            // Keep older bindings when a newly added action's default key is already in use.
            for(int i=0;i<keys.Length;i++)
                if(keys[i]==Key.Tab||Array.IndexOf(keys,keys[i],0,i)>=0)
                    keys[i]=Array.Find(defaults,key=>Array.IndexOf(keys,key)<0);
        }
        void SaveKeys(){
            for(int i=0;i<keys.Length;i++)PlayerPrefs.SetInt(prefix+i,(int)keys[i]);
            PlayerPrefs.Save();
        }
        static string KeyLabel(Key k)=>k switch{
            Key.LeftShift=>"Shift",Key.LeftCtrl=>"Ctrl",Key.RightShift=>"R Shift",Key.RightCtrl=>"R Ctrl",
            Key.LeftAlt=>"Alt",Key.RightAlt=>"R Alt",_=>k.ToString().Replace("Digit","").Replace("Arrow","")
        };
        public string Binding(Key action)=>KeyLabel(keys[Array.IndexOf(defaults,action)]);
        public bool Held(Key action){
            var k=Keyboard.current;var bound=keys[Array.IndexOf(defaults,action)];
            if(k[bound].isPressed)return true;
            Key alt=action switch{Key.W=>Key.UpArrow,Key.A=>Key.LeftArrow,Key.S=>Key.DownArrow,Key.D=>Key.RightArrow,Key.LeftShift=>Key.RightShift,Key.LeftCtrl=>Key.RightCtrl,_=>Key.None};
            return alt!=Key.None&&Array.IndexOf(keys,alt)<0&&k[alt].isPressed;
        }
        public bool Down(Key action)=>Keyboard.current[keys[Array.IndexOf(defaults,action)]].wasPressedThisFrame;
        void Back(){
            if(waiting>=0)waiting=-1;
            else if(page==2)page=1;
            else if(page!=0)page=0;
            else {Resume(false);resumeFrame=Time.frameCount;}
        }
        bool HandleCheats(Keyboard k){
            if(paused&&!cheatsOpen)return false;
            bool toggle=k.tabKey.wasPressedThisFrame&&!k.altKey.isPressed;
            if(!toggle&&!(cheatsOpen&&k.escapeKey.wasPressedThisFrame))return cheatsOpen;
            cheatsOpen=!cheatsOpen;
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
            Resume(cheatsOpen);
            if(!cheatsOpen)resumeFrame=Time.frameCount;
            return true;
        }
        bool HandleMenu(Keyboard k){
            if(mapOpen){
                if(k.escapeKey.wasPressedThisFrame||Down(Key.M)){
                    mapOpen=false;Resume(false);resumeFrame=Time.frameCount;
                }
                return true;
            }
            if(!paused&&HasMap&&Down(Key.M)){
                mapOpen=true;Resume(true);return true;
            }
            if(k.escapeKey.wasPressedThisFrame){
                if(!paused)Resume(true);else Back();
                return true;
            }
            if(!paused)return false;
            if(waiting>=0){
                foreach(var key in k.allKeys){
                    if(!key.wasPressedThisFrame||key.keyCode==Key.None||key.keyCode==Key.Tab)continue;
                    var other=Array.IndexOf(keys,key.keyCode);
                    if(other>=0)keys[other]=keys[waiting];
                    keys[waiting]=key.keyCode;SaveKeys();waiting=-1;break;
                }
            }
            return true;
        }
        [NonSerialized] GUIStyle title,caption,menuText;
        static readonly Color rose=new(1,.671f,.657f);
        void DrawMenuBackground(string heading){
            title??=new GUIStyle(style){fontSize=37,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
            caption??=new GUIStyle(style){fontSize=16,alignment=TextAnchor.MiddleLeft};
            menuText??=new GUIStyle(style){fontSize=19,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(21,16,0,0)};
            GUI.DrawTexture(uiBounds,pauseArt,ScaleMode.ScaleAndCrop);
            GUI.color=new Color(.72f,.79f,.81f);
            GUI.Label(new Rect(86,32,520,52),"명숙 종합병원     /     "+(level+1)+"F",caption);
            GUI.color=Color.white;
            GUI.Label(new Rect(86,109,520,52),heading,title);
        }
        void Menu(){
            DrawMenuBackground(cheatsOpen?"치트  /  단계 이동":
                new[]{"일시정지","조작 방법","키 설정","설정","포녀 실종사건","게임 종료","불러오기"}[page]);
            void Label(float x,float y,string text,GUIStyle font,Color color){
                GUI.color=color;GUI.Label(new Rect(x,y,1120,52),text,font);GUI.color=Color.white;
            }
            bool Action(Rect r,string label,string val="",bool selected=false){
                bool over=r.Contains(Event.current.mousePosition);
                GUI.color=over||selected?rose:new Color(.84f,.91f,.98f,.90f);
                GUI.DrawTexture(r,actionPlate);GUI.color=Color.white;
                GUI.Label(r,label,menuText);
                if(val!=""){
                    GUI.color=selected?rose:new Color(.82f,.88f,.91f);
                    GUI.Label(new Rect(r.xMax-153,r.y,144,r.height),val,style);GUI.color=Color.white;
                }
                return GUI.Button(r,GUIContent.none,GUIStyle.none);
            }
            if(cheatsOpen){
                if(Action(new Rect(87,202,440,55),"01     원무과  ·  통화 직후","1F"))Restart(EntryMode.AfterCall);
                if(Action(new Rect(87,271,440,55),"02     응급실  ·  연출 직후","1F"))Restart(EntryMode.AfterEmergency);
                if(Action(new Rect(87,340,440,55),"03     제2 진료실 열쇠 획득 직후","1F"))Restart(EntryMode.AfterExamKey);
                Label(87,408,"선택한 지점으로 이동하고 기존 저장 기록을 덮어씁니다.",caption,Color.white);
                Label(87,590,"TAB  /  ESC     게임으로 돌아가기",caption,rose);
                return;
            }
            if(page==0){
                string[] entries={"불러오기","설정","조작 방법","타이틀","게임 종료"};
                for(int i=0;i<5;i++)if(Action(new Rect(87,202+i*69,322,55),entries[i]))page=new[]{6,3,1,4,5}[i];
                Label(87,590,"ESC     게임으로 돌아가기",caption,rose);
                return;
            }
            if(page==3){
                for(int i=0;i<5;i++){
                    float y=199+i*68;
                    Label(87,y,names[i],menuText,Color.white);
                    if(Action(new Rect(410,y,66,49),"−"))Change(i,-1);
                    Label(535,y,Setting(i),caption,rose);
                    if(Action(new Rect(721,y,66,49),"+"))Change(i,1);
                }
                if(Action(new Rect(87,631,243,48),"뒤로","ESC"))Back();
                return;
            }
            if(page>=4){
                bool saved=PlayerPrefs.HasKey(checkpoint);
                if(page==4){
                    if(Action(new Rect(87,218,310,54),"새 게임"))Restart(EntryMode.NewGame);
                    if(Action(new Rect(87,289,310,54),"불러오기"))page=6;
                }else if(page==5){
                    Label(87,215,"게임을 종료하시겠습니까?",menuText,Color.white);
                    if(Action(new Rect(87,303,310,54),"종료"))Quit();
                }else if(saved){
                    int id=PlayerPrefs.GetInt(checkpoint);
                    var (location,slot,floor)=id switch{
                        afterCallCheckpoint=>("통화를 마친 원무과 03번 창구 앞에서 다시 시작합니다.","퀵 세이브  ·  통화 직후","1F"),
                        afterEmergencyCheckpoint=>("응급실 연출이 끝난 문 앞에서 다시 시작합니다.","퀵 세이브  ·  응급실 연출 직후","1F"),
                        afterExamKeyCheckpoint=>("제2 진료실 열쇠를 얻은 조제실에서 다시 시작합니다.","퀵 세이브  ·  제2 진료실 열쇠 획득","1F"),
                        _=>("마지막으로 진입한 층에서 다시 시작합니다.","자동 저장",(id/2+1)+"F")
                    };
                    Label(87,213,location,caption,Color.white);
                    if(Action(new Rect(87,299,410,54),slot,floor))Restart(EntryMode.Load);
                }else Label(87,215,"아직 자동 저장된 기록이 없습니다.",caption,Color.white);
                if(Action(new Rect(87,631,243,48),"뒤로","ESC"))Back();
                return;
            }
            if(page==1){
                for(int i=0;i<commands.Length;i++){
                    int col=i/controlRows,row=i%controlRows;
                    Label(87+col*controlColumnWidth,185+row*44,commands[i],caption,Color.white);
                    string val=KeyLabel(keys[i]);
                    if(i==9)val+="   /   좌클릭";
                    if(i<4){var arrow=new[]{Key.UpArrow,Key.DownArrow,Key.LeftArrow,Key.RightArrow}[i];
                        if(Array.IndexOf(keys,arrow)<0)val+="   /   "+"↑↓←→"[i];}
                    Label(392+col*controlColumnWidth,185+row*44,val,caption,rose);
                }
                if(Action(new Rect(87,631,243,48),"뒤로","ESC"))Back();
                if(Action(new Rect(346,631,243,48),"키 설정"))page=2;
            }else{
                for(int i=0;i<commands.Length;i++){
                    if(Action(new Rect(87+i/controlRows*controlColumnWidth,183+i%controlRows*47,484,42),commands[i],waiting==i?"입력 대기":KeyLabel(keys[i]),waiting==i))waiting=i;
                }
                Label(87,559,waiting<0?"바꿀 항목을 선택하세요. 이미 사용 중인 키를 누르면 두 키가 바뀝니다.":"새 키를 누르세요. TAB은 치트 창 전용입니다. ESC로 취소합니다.",caption,rose);
                if(Action(new Rect(87,631,243,48),"뒤로","ESC"))Back();
                if(Action(new Rect(346,631,243,48),"기본값 복원")){
                    Array.Copy(defaults,keys,keys.Length);SaveKeys();waiting=-1;
                }
            }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static void Quit(){
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        const int TitlePrompt=4,QuitPrompt=5,LoadPrompt=6,NewGamePrompt=7,GuideMenu=8;
        bool MenuPromptOpen=>page is TitlePrompt or QuitPrompt or LoadPrompt or NewGamePrompt;
        const int BookIcon=-1;
        static readonly (string label,int page,int icon)[] allPauseEntries={
            ("불러오기",LoadPrompt,0),("설정",3,1),("조작 방법",1,2),
            ("생존 가이드",GuideMenu,BookIcon),("타이틀",TitlePrompt,3),("게임 종료",QuitPrompt,4)
        };
        static readonly (string label,int page,int icon)[] initialPauseEntries=Array.FindAll(allPauseEntries,e=>e.page!=GuideMenu);
        (string label,int page,int icon)[] PauseEntries=>LoungeSeen?allPauseEntries:initialPauseEntries;
        // Source bounds in PauseGlyphs, measured from the upper left.
        static readonly Rect[] pauseGlyphs={
            new(95,113,382,354),new(583,106,370,361),new(1049,180,397,273),
            new(93,585,386,346),new(602,567,330,377),new(1084,590,341,348)
        };
        Texture2D pauseIcons,guideIcon;
        [NonSerialized] Texture2D promptPaper,promptRing;
        [NonSerialized] GUIStyle promptQuestion,promptSelection;
        static readonly Color promptInk=new Color32(23,41,40,255);
        static readonly Color promptMuted=new Color32(64,82,76,255);
        static readonly Color promptRule=new Color32(49,69,61,112);
        [NonSerialized] GUIStyle pauseLabel,controlLabel,controlHeading,controlKey;
        int pauseChoice;
        Vector2? pausePointer;
        bool confirmSelected;
        Vector2? promptPointer;
        string saveLocation,saveTime;

        void PreparePauseArt(){
            PrepareMenuArt();
            if(!pauseIcons)pauseIcons=Resources.Load<Texture2D>("PauseGlyphs");
            pauseLabel??=new GUIStyle(optionLabel){fontSize=24};
            controlLabel??=new GUIStyle(optionLabel){fontSize=19};
            controlHeading??=new GUIStyle(optionLabel){fontSize=17,fontStyle=FontStyle.Bold};
            controlKey??=new GUIStyle(optionChoice){fontSize=17};
        }
        void PauseIcon(int index,float x,float y,float size,Color tint){
            if(index==BookIcon){
                if(!guideIcon)guideIcon=Resources.Load<Texture2D>("SurvivalGuide/Book");
                GUI.color=tint;
                GUI.DrawTexture(new Rect(x-size/2,y-size/2,size,size),guideIcon);
                GUI.color=Color.white;
                return;
            }
            var r=pauseGlyphs[index];
            float s=size/Mathf.Max(r.width,r.height);
            var dest=new Rect(0,0,r.width*s,r.height*s){center=new Vector2(x,y)};
            GUI.color=tint;
            GUI.DrawTextureWithTexCoords(dest,pauseIcons,new Rect(r.x/1536,1-r.yMax/1024,r.width/1536,r.height/1024));
            GUI.color=Color.white;
        }
        void PauseKeys(Keyboard k){
            int n=PauseEntries.Length;
            if(k.upArrowKey.wasPressedThisFrame)pauseChoice=(pauseChoice+n-1)%n;
            if(k.downArrowKey.wasPressedThisFrame)pauseChoice=(pauseChoice+1)%n;
            if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)ChoosePause(pauseChoice);
        }
        void ChoosePause(int i){
            pauseChoice=i;
            int destination=PauseEntries[i].page;
            if(destination==GuideMenu)OpenSurvivalGuide(fromPause:true);
            else OpenMenuPage(destination);
        }
        void DrawPause(){
            PreparePauseArt();
            const float width=450;
            var mouse=Event.current.mousePosition;
            var pauseEntries=PauseEntries;
            var list=new Rect(optionsX,optionsY,width,pauseEntries.Length*rowStep);
            if(page==0&&list.Contains(mouse)&&(Event.current.type==EventType.MouseDown||pausePointer.HasValue&&pausePointer.Value!=mouse))
                pauseChoice=Mathf.FloorToInt((mouse.y-list.y)/rowStep);
            pausePointer=mouse;
            for(int i=0;i<pauseEntries.Length;i++){
                var row=new Rect(list.x,list.y+i*rowStep+3,width,rowStep-6);
                bool active=pauseChoice==i;
                if(active)DrawMenuFocus(row);
                else if(i>0&&pauseChoice!=i-1)SafeRect(new Rect(row.x,row.y-3,width,1),silverRule);
                PauseIcon(pauseEntries[i].icon,row.x+38,row.center.y,31,active?Color.white:quietText);
                MenuLabel(new Rect(row.x+76,row.y,270,row.height),pauseEntries[i].label,pauseLabel,
                    active?Color.white:new Color(.84f,.89f,.92f));
                if(active)OptionIcon(7,row.xMax-31,row.center.y,17,rose);
                if(page==0&&GUI.Button(row,GUIContent.none,GUIStyle.none))ChoosePause(i);
            }
            DrawMenuBack("게임으로 돌아가기");
        }

        void OpenMenuPage(int destination){
            page=destination;
            if(!MenuPromptOpen)return;
            if(page==LoadPrompt&&saveStore.HasSave){
                int id=saveStore.Checkpoint;
                saveLocation=id==Checkpoint.ScopeTwo||string.IsNullOrEmpty(saveStore.Location)?LegacySaveLocation(id):saveStore.Location;
                saveLocation=GameText.Location(saveLocation==saveStore.Location?saveStore.LocationId:null,saveLocation);
                saveTime=string.IsNullOrEmpty(saveStore.SavedAt)?"기록 없음":saveStore.SavedAt;
            }
            confirmSelected=false;
            promptPointer=null;
        }
        void MenuPromptKeys(Keyboard k){
            if(k.leftArrowKey.wasPressedThisFrame)confirmSelected=false;
            if(k.rightArrowKey.wasPressedThisFrame)confirmSelected=true;
            if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)
                FinishMenuPrompt(confirmSelected);
        }
        void FinishMenuPrompt(bool confirm){
            if(!confirm){Back();return;}
            switch(page){
                case NewGamePrompt:
                    page=0;
                    startRequested=true;
                    break;
                case TitlePrompt:Restart(EntryMode.NewGame);break;
                case QuitPrompt:Quit();break;
                case LoadPrompt when saveStore.HasSave:
                    if(onTitle){
                        // Let the title and its music fade together before reloading the scene.
                        page=0;
                        loadFromTitle=true;
                        startRequested=true;
                    }else Restart(EntryMode.Load);
                    break;
                default:Back();break;
            }
        }
        void DrawQuickSaveSlot(Rect slot){
            SafeRect(slot,new Color(.11f,.21f,.18f,.06f));
            SafeRect(new Rect(slot.x+86,slot.y+9,1,slot.height-18),promptRule);
            MenuLabel(new Rect(slot.x,slot.y,86,slot.height),"1회차",optionValue,promptInk);
            void Row(float y,string label,string value){
                MenuLabel(new Rect(slot.x+104,y,50,30),label,controlHeading,promptMuted);
                MenuLabel(new Rect(slot.x+160,y,slot.width-166,30),value,controlLabel,promptInk);
            }
            Row(slot.y+4,"위치",saveLocation);
            Row(slot.y+34,"시간",saveTime);
        }
        void DrawMenuPrompt(){
            PreparePauseArt();
            bool canConfirm=page!=LoadPrompt||saveStore.HasSave;
            var (heading,question)=page switch{
                NewGamePrompt=>("퀵 세이브가 존재합니다.","처음부터 시작할까요?"),
                TitlePrompt=>("타이틀","타이틀 화면으로 돌아가시겠습니까?"),
                QuitPrompt=>("게임 종료","게임을 종료하시겠습니까?"),
                _=>((canConfirm&&!onTitle)?"저장하지 않은 진행 내용이 사라집니다.":"불러오기",
                    canConfirm?"저장된 데이터를 불러올까요?":"저장된 데이터가 없습니다.")
            };
            SafeRect(uiBounds,new Color(.016f,.009f,.024f,.76f));
            if(!promptPaper)promptPaper=Resources.Load<Texture2D>("MenuPromptPaper");
            if(!promptRing)promptRing=Resources.Load<Texture2D>("MenuPromptRing");
            promptQuestion??=new GUIStyle(optionValue){fontSize=22};
            promptSelection??=new GUIStyle(optionChoice){fontStyle=FontStyle.Bold};
            float extra=page==LoadPrompt&&canConfirm?86:0;
            var saved=GUI.matrix;
            GUIUtility.RotateAroundPivot(-.65f,new Vector2(640,360));
            GUI.BeginGroup(new Rect(392,245-extra/2,496,230+extra));
            // Stretch only the blank section between the printed rules of the 496 x 230 folder.
            void PaperStrip(float sourceY,float height,float y,float stretch=0){
                GUI.DrawTextureWithTexCoords(new Rect(0,y,496,height+stretch),
                    promptPaper,new Rect(0,1-(sourceY+height)/230,1,height/230));
            }
            PaperStrip(0,90,0);
            PaperStrip(89,72,89,extra);
            PaperStrip(160,70,160+extra);
            MenuLabel(new Rect(41,43,371,34),heading,controlHeading,promptMuted);
            if(extra>0)DrawQuickSaveSlot(new Rect(41,99,414,68));
            MenuLabel(new Rect(41,101+extra,414,44),question,promptQuestion,promptInk);

            float top=164+extra;
            if(canConfirm)SafeRect(new Rect(248,top,1,46),promptRule);
            var cancel=new Rect(41,top,207,46);
            var ok=new Rect(canConfirm?248:41,top,canConfirm?207:414,46);
            var mouse=Event.current.mousePosition;
            if(promptPointer.HasValue&&promptPointer.Value!=mouse){
                if(canConfirm&&cancel.Contains(mouse))confirmSelected=false;
                if(ok.Contains(mouse))confirmSelected=true;
            }
            promptPointer=mouse;
            bool Choice(Rect r,string text,bool selected){
                if(selected)GUI.DrawTexture(new Rect(r.center.x-45,r.center.y-25,90,50),promptRing);
                MenuLabel(r,text,selected?promptSelection:optionChoice,selected?new Color32(159,48,46,255):promptInk);
                return GUI.Button(r,GUIContent.none,GUIStyle.none);
            }
            bool cancelled=canConfirm&&Choice(cancel,"취소",!confirmSelected);
            bool accepted=Choice(ok,"확인",!canConfirm||confirmSelected);
            GUI.EndGroup();
            GUI.matrix=saved;
            if(cancelled||accepted)FinishMenuPrompt(accepted&&canConfirm);
        }

        static readonly Key[] moveArrows={Key.UpArrow,Key.DownArrow,Key.LeftArrow,Key.RightArrow};
        float DrawControlKey(float right,float y,string label){
            float width=label.Length==1?34:controlKey.CalcSize(new GUIContent(label)).x+20;
            var rect=new Rect(right-width,y-16,width,32);
            if(label=="E")DrawInteractionKey(new Rect(rect.center.x-16,y-16,32,32),false);
            else{
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.68f,.74f,.78f),0,5);
                GUI.DrawTexture(new Rect(rect.x+1.5f,rect.y+1.5f,width-3,29),Texture2D.whiteTexture,
                    ScaleMode.StretchToFill,true,0,new Color(.075f,.09f,.106f),0,4);
                MenuLabel(rect,label,controlKey,Color.white);
            }
            return rect.xMin;
        }
        void DrawControls(bool edit){
            PreparePauseArt();
            const int rows=9;
            const float width=463,stride=528,step=43;
            var mouse=Event.current.mousePosition;
            for(int col=0;col<2;col++){
                float x=optionsX+col*stride;
                MenuLabel(new Rect(x,174,width,32),col==0?"이동 및 상호작용":"전투 및 장비",controlHeading,rose);
                SafeRect(new Rect(x,212,width,1),silverRule);
                SafeRect(new Rect(x,211,42,3),rose);
            }
            for(int i=0;i<commands.Length;i++){
                var row=new Rect(optionsX+i/rows*stride,214+i%rows*step,width,step);
                float y=row.center.y;
                bool active=edit&&(waiting==i||waiting<0&&row.Contains(mouse));
                if(active)DrawMenuFocus(new Rect(row.x,row.y+1,width,step-2));
                else if(i%rows!=0)SafeRect(new Rect(row.x,row.y,width,1),new Color(.66f,.75f,.8f,.14f));
                var command=defaults[i]==Key.S&&settings.Language!=0?"후진":InFlashback&&defaults[i]==Key.Digit1?"손전등 장착 / 해제":commands[i];
                MenuLabel(new Rect(row.x+13,row.y,245,step),command,controlLabel,active?rose:Color.white);
                float right=row.xMax-12;
                if(waiting==i)MenuLabel(new Rect(right-100,row.y,110,step),"입력 대기",optionChoice,rose);
                else{
                    string other=null;
                    if(defaults[i]==Key.I)other="Tab";
                    if(!edit&&i==9)other=TranslateMenu("좌클릭");
                    if(!edit&&i<4&&Array.IndexOf(keys,moveArrows[i])<0)other="↑↓←→"[i].ToString();
                    if(other!=null){
                        right=DrawControlKey(right,y,other);
                        MenuLabel(new Rect(right-25,row.y,25,step),"/",controlKey,quietText);
                        right-=25;
                    }
                    DrawControlKey(right,y,KeyLabel(keys[i]));
                }
                if(edit&&GUI.Button(row,GUIContent.none,GUIStyle.none))waiting=i;
            }
            DrawMenuBack(waiting>=0?"취소":"뒤로");
            float escLeft=DrawControlKey(optionsX+stride+width-12,654,"ESC");
            MenuLabel(new Rect(escLeft-242,638,233,32),"메뉴 열기 / 닫기",controlLabel,Color.white);
            var action=new Rect(316,628,214,52);
            var tint=action.Contains(mouse)?rose:Color.white;
            PauseIcon(edit?5:2,action.x+18,action.center.y,29,tint);
            MenuLabel(new Rect(action.x+46,action.y,140,action.height),edit?"기본값 복원":"키 설정",optionLabel,tint);
            if(!edit)OptionIcon(7,action.x+187,action.center.y,15,tint);
            if(GUI.Button(action,GUIContent.none,GUIStyle.none)){
                if(!edit)page=2;
                else{
                    Array.Copy(defaults,keys,keys.Length);
                    SaveKeys();
                    waiting=-1;
                }
            }
        }
    }
}

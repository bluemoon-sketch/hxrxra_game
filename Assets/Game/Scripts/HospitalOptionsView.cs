using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const int displayMode=HospitalSettings.DisplayMode,firstAudio=HospitalSettings.FirstAudio;
        readonly int[] values=HospitalSettings.Defaults();
        HospitalSettings settings;
        public float Sensitivity=>.2f+.1f*values[4];
        void Brightness()=>ApplyBrightness(inside?1:0);
        void ApplyBrightness(float indoorBlend)=>settings?.ApplyLighting(indoorBlend,InDarkRoom,lockerPivot?shelterFill:0);

        Texture2D optionIcons,optionFocus;
        [System.NonSerialized] GUIStyle optionLabel,optionValue,optionChoice,optionThumb;
        int optionRow;
        Vector2? optionMouse;
        const float optionsX=87,optionsY=177,rowStep=70;
        const float settingsStep=52.5f,rowWidth=664,controlX=336,controlWidth=394;
        const float soundX=790,soundWidth=403,soundStep=105;
        const int effectsOption=firstAudio+(int)SoundBus.Effects;
        AudioSource effectPreview;
        AudioClip previewSwing;
        readonly System.Random previewRandom=new();
        const int languageOption=-1,noPicker=-2,controlsOption=-3;
        static readonly int[] optionOrder={languageOption,0,displayMode,1,2,3,4,5,7,8,9,10,controlsOption};
        bool controlsFromSettings;
        static readonly string[] modeChoices={"창 모드","풀스크린","풀스크린 윈도우"};
        int picker=noPicker,pickerChoice;
        float pickerScroll;
        const float pickerStep=41;
        int PickerCount=>picker==languageOption?GameText.Choices.Length:settings.Sizes.Length;
        int VisibleChoices=>Mathf.Min(picker==languageOption?9:8,PickerCount);
        static readonly Color quietText=new(.68f,.75f,.8f);
        static readonly Color silverRule=new(.65f,.75f,.8f,.25f);
        static readonly string[] qualityChoices={"최상","상","중","하"};
        static readonly string[] frameChoices={"60 FPS","30 FPS"};
        static readonly string[] syncChoices={"꺼짐","켜짐"};

        // Pixel bounds in the 1254px atlas, excluding the clear gutters.
        static readonly Rect[] glyphs={
            new(73,96,306,276), new(470,80,311,302), new(848,97,331,250),
            new(68,462,322,327), new(516,424,217,373), new(876,487,279,275),
            new(119,887,197,268), new(532,887,197,268), new(872,875,288,288)
        };
        void OptionIcon(int index,float x,float y,float size,Color tint){
            var r=glyphs[index];
            float scale=size/Mathf.Max(r.width,r.height);
            var dest=new Rect(0,0,r.width*scale,r.height*scale){center=new Vector2(x,y)};
            GUI.color=tint;
            GUI.DrawTextureWithTexCoords(dest,optionIcons,new Rect(r.x/1254,1-r.yMax/1254,r.width/1254,r.height/1254));
            GUI.color=Color.white;
        }
        void PreviewEffect(){
            if(!previewSwing)previewSwing=Resources.Load<AudioClip>("Foley/BarAirA");
            bool pickup=previewRandom.Next(2)==0;
            var clip=pickup?ItemPickupClip:previewSwing;
            if(!clip)return;
            if(!effectPreview){
                effectPreview=gameObject.AddGameAudio(SoundBus.Effects);
                effectPreview.playOnAwake=false;
                effectPreview.spatialBlend=0;
            }
            effectPreview.Stop();
            effectPreview.clip=clip;
            effectPreview.volume=pickup?itemPickupGain:StrikeAudio.SwingGain;
            effectPreview.Play();
        }
        void DrawEffectPreview(Rect area,bool focus){
            var button=new Rect(area.xMax-207,area.y+10,116,36);
            bool hover=GUI.enabled&&button.Contains(Event.current.mousePosition);
            Color tint=hover?Color.white:focus?rose:quietText;
            SafeRect(button,new Color(1,.5f,.48f,hover?.22f:.09f));
            SafeRect(new Rect(button.x,button.yMax-1,button.width,1),hover?rose:silverRule);
            OptionIcon(7,button.x+17,button.center.y,12,tint);
            MenuLabel(new Rect(button.x+24,button.y,button.width-28,button.height),"미리듣기",optionChoice,tint);
            if(GUI.Button(button,GUIContent.none,GUIStyle.none))PreviewEffect();
        }
        void LeaveSettings(){
            if(effectPreview)effectPreview.Stop();
            PlayerPrefs.Save();
            picker=noPicker;
            optionRow=0;
            optionMouse=null;
        }
        void SettingKeys(Keyboard k){
            int move=k.downArrowKey.wasPressedThisFrame?1:k.upArrowKey.wasPressedThisFrame?-1:0;
            bool enter=k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame;
            if(picker!=noPicker){
                if(move!=0)HighlightChoice(pickerChoice+move);
                if(enter)ChooseOption(pickerChoice);
                return;
            }
            if(move!=0){
                do optionRow=(optionRow+move+optionOrder.Length)%optionOrder.Length;
                while(optionOrder[optionRow]==2&&settings.VSync);
            }
            if(optionOrder[optionRow]==controlsOption){
                if(enter)OpenSettingsControls();
                return;
            }
            if(optionOrder[optionRow]<=0){
                if(enter)OpenPicker(optionRow);
                return;
            }
            if(enter&&optionOrder[optionRow]==effectsOption){PreviewEffect();return;}
            int step=k.rightArrowKey.wasPressedThisFrame?1:k.leftArrowKey.wasPressedThisFrame?-1:0;
            if(step!=0)StepSetting(optionOrder[optionRow],step);
        }
        void StepSetting(int i,int step){
            // The saved quality and FPS indices go from highest to lowest.
            settings.SetOption(i,values[i]+(i is 1 or 2?-step:step));
        }
        static void OptionText(Rect area,string text,GUIStyle type,Color color)=>
            HospitalHud.OptionText(area,text,type,color);
        void PrepareMenuArt(){
            if(!optionIcons)optionIcons=Resources.Load<Texture2D>("SettingsGlyphs");
            if(!optionFocus)optionFocus=Resources.Load<Texture2D>("SettingsFocus");
            if(optionLabel==null){
                var font=GameFonts.Current;
                optionLabel=new GUIStyle(style){font=font,fontSize=21,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(),wordWrap=false};
                optionChoice=new GUIStyle(optionLabel){fontSize=18,alignment=TextAnchor.MiddleCenter};
                optionValue=new GUIStyle(optionChoice){fontSize=20,fontStyle=FontStyle.Bold};
                optionThumb=new GUIStyle{fixedWidth=20,fixedHeight=38};
            }
        }
        void DrawMenuFocus(Rect row){
            GUI.DrawTextureWithTexCoords(row,optionFocus,new Rect(30f/1315,563f/1196,1255f/1315,70f/1196));
        }
        void DrawMenuBack(string label="뒤로"){
            var back=new Rect(optionsX,628,88+optionLabel.CalcSize(new GUIContent(TranslateMenu(label))).x,52);
            DrawEscapeKey(new Rect(back.x,back.y+8,60,36));
            MenuLabel(new Rect(back.x+75,back.y,back.width-75,back.height),label,optionLabel,
                !MenuPromptOpen&&back.Contains(Event.current.mousePosition)?rose:Color.white);
            if(!MenuPromptOpen&&GUI.Button(back,GUIContent.none,GUIStyle.none))Back();
        }
        void OpenSettingsControls(){
            if(effectPreview)effectPreview.Stop();
            controlsFromSettings=true;
            optionMouse=null;
            OpenMenuPage(1);
        }
        void DrawControlsLink(int row,bool moved){
            const string label="조작 방법";
            menuMeasure.text=TranslateMenu(label);
            float width=Mathf.Ceil(optionLabel.CalcSize(menuMeasure).x)+88;
            var link=new Rect(soundX+soundWidth-width,628,width,52);
            var e=Event.current;
            if(GUI.enabled&&GUIUtility.hotControl==0&&link.Contains(e.mousePosition)&&(moved||e.type==EventType.MouseDown))
                optionRow=row;
            bool focus=optionRow==row;
            var tint=focus?rose:Color.white;
            if(focus)DrawMenuFocus(link);
            PauseIcon(2,link.x+24,link.center.y,29,tint);
            MenuLabel(new Rect(link.x+49,link.y,link.width-82,link.height),label,optionLabel,tint);
            OptionIcon(7,link.xMax-15,link.center.y,15,rose);
            if(GUI.Button(link,GUIContent.none,GUIStyle.none))OpenSettingsControls();
        }
        void DrawSettings(){
            PreparePauseArt();
            var e=Event.current;
            var mouse=e.mousePosition;
            bool moved=e.type==EventType.Repaint&&optionMouse.HasValue&&optionMouse.Value!=mouse;
            if(e.type==EventType.Repaint)optionMouse=mouse;
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&picker==noPicker;
            MenuLabel(new Rect(soundX+12,109,soundWidth-24,52),"사운드",title,Color.white);
            for(int row=0;row<optionOrder.Length;row++){
                int i=optionOrder[row];
                if(i==controlsOption){DrawControlsLink(row,moved);continue;}
                bool sound=i>=firstAudio,locked=i==2&&settings.VSync;
                var area=sound?new Rect(soundX,optionsY+(i-firstAudio)*soundStep,soundWidth,soundStep):
                    new Rect(optionsX,optionsY+row*settingsStep,rowWidth,settingsStep);
                if(GUI.enabled&&picker==noPicker&&area.Contains(mouse)&&GUIUtility.hotControl==0){
                    if(e.type==EventType.MouseDown||moved)optionRow=row;
                    if(i<=0&&e.type==EventType.MouseDown&&e.button==0){
                        OpenPicker(row);
                        e.Use();
                    }
                    if(e.type==EventType.ScrollWheel&&e.delta.y!=0){
                        optionRow=row;
                        if(i>0)StepSetting(i,e.delta.y<0?1:-1);
                        e.Use();
                    }
                }
                bool focus=optionRow==row;
                if(sound)SafeRect(area,new Color(.015f,.032f,.047f,.65f));
                if(focus)DrawMenuFocus(new Rect(area.x,area.y+2,area.width,area.height-4));
                else if(row!=0&&i!=firstAudio&&optionRow!=row-1)SafeRect(new Rect(area.x,area.y,area.width,1),silverRule);
                if(sound){
                    MenuLabel(new Rect(area.x+23,area.y+6,i==effectsOption?168:220,44),HospitalSettings.Names[i],optionLabel,Color.white);
                    if(i==effectsOption)DrawEffectPreview(area,focus);
                    OptionText(new Rect(area.xMax-87,area.y+6,78,44),values[i].ToString(),optionValue,rose);
                    OptionSlider(i,area.y+70,area.x+25,area.width-50);
                    continue;
                }
                float cy=area.center.y;
                if(i==languageOption)OptionText(new Rect(103,cy-20,40,40),"Aa",optionValue,focus?Color.white:quietText);
                else OptionIcon(i==displayMode?0:i,123,cy,28,locked?Color.gray:focus?Color.white:quietText);
                MenuLabel(new Rect(154,cy-25,178,50),i==languageOption?"언어":HospitalSettings.Names[i],optionLabel,locked?Color.gray:Color.white);
                if(locked)MenuLabel(new Rect(controlX,cy-24,controlWidth,48),"화면 주사율",optionChoice,quietText);
                else if(i<=0)DrawPicker(row,cy);
                else if(i is 3 or 4)OptionSlider(i,cy,controlX+14,controlWidth-102);
                else OptionSegments(i,cy,i switch{1=>qualityChoices,2=>frameChoices,displayMode=>modeChoices,_=>syncChoices});
            }
            DrawMenuBack();
            GUI.enabled=enabled;
            if(picker!=noPicker)DrawChoices(mouse,moved);
        }
        string ResolutionLabel(int i)=>$"{settings.Sizes[i].x} × {settings.Sizes[i].y}";
        int SelectedChoice(int option)=>option==languageOption?settings.Language:values[0];
        void HighlightChoice(int index){
            pickerChoice=Mathf.Clamp(index,0,PickerCount-1);
            pickerScroll=Mathf.Clamp(pickerScroll,(pickerChoice+1-VisibleChoices)*pickerStep,pickerChoice*pickerStep);
        }
        void OpenPicker(int row){
            optionRow=row;
            picker=optionOrder[row];
            pickerScroll=0;
            HighlightChoice(SelectedChoice(picker));
        }
        void ChooseOption(int index){
            if(picker==languageOption)settings.SelectLanguage(index);
            else settings.SetOption(0,index);
            picker=noPicker;
            optionMouse=null;
        }
        void PickerText(Rect rect,int option,int index,GUIStyle font,Color tint){
            if(option==languageOption)MenuLabel(rect,GameText.Choices[index].name,font,tint,index);
            else OptionText(rect,ResolutionLabel(index),font,tint);
        }
        void DrawPicker(int row,float y){
            int option=optionOrder[row];
            bool open=picker==option;
            var field=new Rect(controlX+3,y-21,controlWidth-6,42);
            SafeRect(field,new Color(.38f,.52f,.59f,.12f));
            SafeRect(new Rect(field.x,field.yMax-1,field.width,1),open?rose:silverRule);
            PickerText(field,option,SelectedChoice(option),optionValue,rose);
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(field.xMax-24,field.center.y,0),
                Quaternion.Euler(0,0,open?-90:90),Vector3.one);
            OptionIcon(7,0,0,16,Color.white);
            GUI.matrix=matrix;
        }
        void DrawChoices(Vector2 mouse,bool moved){
            var e=Event.current;
            var rect=new Rect(controlX+3,optionsY+(optionRow+1)*settingsStep-4,controlWidth-6,VisibleChoices*pickerStep);
            if(e.type==EventType.ScrollWheel){
                pickerScroll=Mathf.Clamp(pickerScroll+e.delta.y*pickerStep/3,0,(PickerCount-VisibleChoices)*pickerStep);
                e.Use();
            }
            // Hit-test in the same menu space as the field, before clipping the scrollable list.
            float height=PickerCount*pickerStep;
            float width=rect.width-(height>rect.height?30:0);
            bool click=GUI.enabled&&e.type==EventType.MouseDown&&e.button==0;
            if(click&&!rect.Contains(mouse)){
                picker=noPicker;
                e.Use();
                return;
            }
            if((click||moved)&&GUIUtility.hotControl==0&&rect.Contains(mouse)&&mouse.x<rect.x+width){
                pickerChoice=Mathf.Clamp(Mathf.FloorToInt((mouse.y-rect.y+pickerScroll)/pickerStep),0,PickerCount-1);
                if(click){
                    ChooseOption(pickerChoice);
                    e.Use();
                    return;
                }
            }
            SafeRect(rect,new Color(.038f,.065f,.086f,1));
            SafeRect(new Rect(rect.x,rect.y,rect.width,1),rose);
            if(height>rect.height)pickerScroll=DrawPageScroll(new Rect(rect.xMax-29,rect.y,28,rect.height),pickerScroll,height);
            int current=SelectedChoice(picker);
            GUI.BeginGroup(rect);
            for(int j=0;j<PickerCount;j++){
                var r=new Rect(0,j*pickerStep-pickerScroll,width,pickerStep);
                if(j==pickerChoice)DrawMenuFocus(r);
                if(j==current)SafeRect(new Rect(0,r.y+8,3,r.height-16),rose);
                PickerText(r,picker,j,optionChoice,j==current?rose:j==pickerChoice?Color.white:quietText);
            }
            GUI.EndGroup();
        }
        void OptionSegments(int i,float y,string[] labels){
            float span=controlWidth/labels.Length;
            for(int j=0;j<labels.Length;j++){
                int index=i is 1 or 2?labels.Length-1-j:j;
                var segment=new Rect(controlX+j*span+3,y-20,span-6,40);
                if(i==displayMode){
                    segment.x=controlX+3+(j==0?0:j==1?99:219);
                    segment.width=j==0?93:j==1?114:controlWidth-225;
                }
                bool chosen=values[i]==index,over=segment.Contains(Event.current.mousePosition);
                if(chosen||over)SafeRect(segment,chosen?new Color(1,.5f,.48f,.13f):new Color(.6f,.75f,.8f,.10f));
                SafeRect(new Rect(segment.x,y+19,segment.width,chosen?2:1),chosen?rose:silverRule);
                MenuLabel(segment,labels[index],optionChoice,chosen?rose:over?Color.white:quietText);
                if(GUI.Button(segment,GUIContent.none,GUIStyle.none))settings.SetOption(i,index);
            }
        }
        void OptionSlider(int i,float y,float start,float length){
            int max=settings.Maximum(i);
            var hit=new Rect(start-10,y-19,length+20,38);
            float value=GUI.HorizontalSlider(hit,values[i],0,max,GUIStyle.none,optionThumb);
            settings.SetOption(i,Mathf.RoundToInt(value));
            float fill=length*values[i]/max;
            SafeRect(new Rect(start,y-1,length,2),new Color(.29f,.35f,.39f));
            SafeRect(new Rect(start,y-1,fill,2),rose);
            OptionIcon(8,start+fill,y,19,hit.Contains(Event.current.mousePosition)?Color.white:rose);
            if(i>=firstAudio)return;
            string text=i==3?values[i].ToString():Sensitivity.ToString("0.0");
            OptionText(new Rect(start+length+18,y-24,70,48),text,optionValue,rose);
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Texture2D optionIcons,optionFocus;
        [System.NonSerialized] GUIStyle optionLabel,optionValue,optionChoice,optionThumb;
        int optionRow;
        Vector2? optionMouse;
        const float optionsX=87,optionsY=177,rowStep=70,rowWidth=721;
        const float controlX=391,controlWidth=389;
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
        void LeaveSettings(){
            PlayerPrefs.Save();
            optionRow=0;
            optionMouse=null;
        }
        void SettingKeys(Keyboard k){
            int move=k.downArrowKey.wasPressedThisFrame?1:k.upArrowKey.wasPressedThisFrame?-1:0;
            if(move!=0){
                optionRow=(optionRow+move+names.Length)%names.Length;
                if(optionRow==2&&VSync)optionRow+=move;
            }
            int step=k.rightArrowKey.wasPressedThisFrame?1:k.leftArrowKey.wasPressedThisFrame?-1:0;
            if(step!=0)StepSetting(optionRow,step);
        }
        void StepSetting(int i,int step){
            // The saved quality and FPS indices go from highest to lowest.
            SetOption(i,values[i]+(i is 1 or 2?-step:step));
        }
        static void OptionText(Rect area,string text,GUIStyle type,Color color){
            GUI.color=color;
            GUI.Label(area,text,type);
            GUI.color=Color.white;
        }
        void PrepareMenuArt(){
            if(!optionIcons)optionIcons=Resources.Load<Texture2D>("SettingsGlyphs");
            if(!optionFocus)optionFocus=Resources.Load<Texture2D>("SettingsFocus");
            if(optionLabel==null){
                var font=Resources.Load<Font>("Pretendard-Medium");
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
            var back=new Rect(optionsX,628,88+optionLabel.CalcSize(new GUIContent(label)).x,52);
            DrawEscapeKey(new Rect(back.x,back.y+8,60,36));
            OptionText(new Rect(back.x+75,back.y,back.width-75,back.height),label,optionLabel,
                !MenuPromptOpen&&back.Contains(Event.current.mousePosition)?rose:Color.white);
            if(!MenuPromptOpen&&GUI.Button(back,GUIContent.none,GUIStyle.none))Back();
        }
        void DrawSettings(){
            PrepareMenuArt();
            var e=Event.current;
            var mouse=e.mousePosition;
            int hover=Mathf.FloorToInt((mouse.y-optionsY)/rowStep);
            if(mouse.x<optionsX||mouse.x>optionsX+rowWidth||hover<0||hover>=names.Length)hover=-1;
            if(hover>=0&&GUIUtility.hotControl==0&&(e.type==EventType.MouseDown||optionMouse.HasValue&&optionMouse.Value!=mouse))
                optionRow=hover;
            optionMouse=mouse;
            if(hover>=0&&e.type==EventType.ScrollWheel&&e.delta.y!=0){
                optionRow=hover;
                StepSetting(hover,e.delta.y<0?1:-1);
                e.Use();
            }
            for(int i=0;i<names.Length;i++){
                float cy=optionsY+(i+.5f)*rowStep;
                bool focus=optionRow==i,locked=i==2&&VSync;
                if(focus)DrawMenuFocus(new Rect(optionsX,cy-32,rowWidth,64));
                else if(i!=0&&optionRow!=i-1)SafeRect(new Rect(optionsX,cy-rowStep/2,rowWidth,1),silverRule);
                OptionIcon(i,125,cy,30,locked?Color.gray:focus?Color.white:quietText);
                OptionText(new Rect(160,cy-27,224,54),names[i],optionLabel,locked?Color.gray:Color.white);
                if(locked)OptionText(new Rect(controlX,cy-24,controlWidth,48),"화면 주사율",optionChoice,quietText);
                else if(i==0)ResolutionPicker(cy);
                else if(i is 3 or 4)OptionSlider(i,cy);
                else OptionSegments(i,cy,i==1?qualityChoices:i==2?frameChoices:syncChoices);
            }
            DrawMenuBack();
        }
        void ResolutionPicker(float y){
            var size=sizes[values[0]];
            OptionText(new Rect(controlX,y-24,controlWidth,48),$"{size.x} × {size.y}",optionValue,rose);
            for(int sign=-1;sign<=1;sign+=2){
                var arrow=new Rect(sign<0?controlX:controlX+controlWidth-54,y-25,54,50);
                bool over=arrow.Contains(Event.current.mousePosition);
                OptionIcon(sign<0?6:7,arrow.center.x,y,19,count[0]==1?Color.gray:over?rose:Color.white);
                if(GUI.Button(arrow,GUIContent.none,GUIStyle.none))StepSetting(0,sign);
            }
        }
        void OptionSegments(int i,float y,string[] labels){
            float span=controlWidth/labels.Length;
            for(int j=0;j<labels.Length;j++){
                int index=i==5?j:labels.Length-1-j;
                var segment=new Rect(controlX+j*span+3,y-20,span-6,40);
                bool chosen=values[i]==index,over=segment.Contains(Event.current.mousePosition);
                if(chosen||over)SafeRect(segment,chosen?new Color(1,.5f,.48f,.13f):new Color(.6f,.75f,.8f,.10f));
                SafeRect(new Rect(segment.x,y+19,segment.width,chosen?2:1),chosen?rose:silverRule);
                OptionText(segment,labels[index],optionChoice,chosen?rose:over?Color.white:quietText);
                if(GUI.Button(segment,GUIContent.none,GUIStyle.none))SetOption(i,index);
            }
        }
        void OptionSlider(int i,float y){
            const float start=controlX+14, length=controlWidth-102;
            int max=count[i]-1;
            var hit=new Rect(start-10,y-19,length+20,38);
            float value=GUI.HorizontalSlider(hit,values[i],0,max,GUIStyle.none,optionThumb);
            SetOption(i,Mathf.RoundToInt(value));
            float fill=length*values[i]/max;
            SafeRect(new Rect(start,y-1,length,2),new Color(.29f,.35f,.39f));
            SafeRect(new Rect(start,y-1,fill,2),rose);
            OptionIcon(8,start+fill,y,19,hit.Contains(Event.current.mousePosition)?Color.white:rose);
            string text=i==3?(values[i]*5).ToString():Sensitivity.ToString("0.0");
            OptionText(new Rect(start+length+18,y-24,70,48),text,optionValue,rose);
        }
    }
}

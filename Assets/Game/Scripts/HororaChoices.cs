using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        [System.NonSerialized] GUIStyle choiceLabel;
        static readonly Color choiceRed=new Color32(160,38,41,255);

        void ChoiceLabel(Rect area,string text,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft,bool bold=false){
            choiceLabel??=new GUIStyle(style){
                font=GameFonts.Current,padding=new RectOffset(),wordWrap=false
            };
            choiceLabel.fontSize=size;
            choiceLabel.alignment=anchor;
            choiceLabel.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            HospitalHud.OptionText(area,text,choiceLabel,color);
        }

        void DrawChoicePaper(Rect area){
            if(!promptPaper)promptPaper=Resources.Load<Texture2D>("MenuPromptPaper");
            if(!promptRing)promptRing=Resources.Load<Texture2D>("MenuPromptRing");
            GUI.DrawTextureWithTexCoords(area,promptPaper,new Rect(.06f,.31f,.88f,.28f));
        }

        void DrawChoiceNumber(Rect area,int digit,int size,bool selected){
            if(selected){
                var ring=new Rect(0,0,area.width-16,area.height-20){center=area.center};
                GUI.DrawTexture(ring,promptRing);
            }
            ChoiceLabel(area,digit.ToString(),size,selected?choiceRed:promptInk,TextAnchor.MiddleCenter,true);
        }

        void DrawChoiceHint(float center,float top,bool vertical){
            ChoiceLabel(new Rect(center-125,top,100,36),vertical?"↑   ↓":"←   →",19,Color.white,TextAnchor.MiddleCenter);
            DrawInteractionKey(new Rect(center+1,top+1,34,34),true);
            ChoiceLabel(new Rect(center+44,top,112,36),"선택",18,Color.white);
        }

        const int choiceSize=23;
        const float choiceInset=94,choiceMargin=20;
        static Rect ChoiceListPanel(string[] labels){
            // Size for the bold selection once, so changing focus never shifts the hit targets.
            var font=new GUIStyle{font=GameFonts.Current,fontSize=choiceSize,fontStyle=FontStyle.Bold};
            float width=480;
            foreach(var label in labels){
                float textWidth=font.CalcSize(new GUIContent(GameText.T(label))).x;
                width=Mathf.Max(width,Mathf.Ceil(textWidth)+choiceInset+choiceMargin+6);
            }
            width=Mathf.Min(width,760);
            return new Rect(640-width*.5f,76,width,labels.Length*66);
        }

        static Rect ChoiceListRow(Rect panel,int count,int i){
            float height=panel.height/count;
            return new Rect(panel.x,panel.y+i*height,panel.width,height);
        }

        void DrawChoiceList(Rect panel,string[] labels,int selected,int discarded=0){
            DrawChoicePaper(panel);
            for(int i=0;i<labels.Length;i++){
                var row=ChoiceListRow(panel,labels.Length,i);
                if(i>0)SafeRect(new Rect(row.x+20,row.y,row.width-40,1),promptRule);
                bool disabled=(discarded&(1<<i))!=0;
                bool active=!disabled&&i==selected;
                DrawChoiceNumber(new Rect(row.x+6,row.y,80,row.height),i+1,24,active);
                var label=new Rect(row.x+choiceInset,row.y,row.width-choiceInset-choiceMargin,row.height);
                ChoiceLabel(label,labels[i],choiceSize,disabled?new Color32(118,108,99,255):
                    active?choiceRed:promptInk,TextAnchor.MiddleLeft,active);
                if(disabled){
                    float width=choiceLabel.CalcSize(new GUIContent(GameText.T(labels[i]))).x;
                    SafeRect(new Rect(label.x-4,label.center.y-1,Mathf.Min(width,label.width)+8,2),choiceRed);
                }
            }
            DrawChoiceHint(panel.center.x,panel.yMax+18,true);
        }
    }
}

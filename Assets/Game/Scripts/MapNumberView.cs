using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        [System.NonSerialized] GUIStyle matchLabel;
        Texture2D mapPhone;

        void DrawMapPhone(float lift){
            if(!mapPhone)mapPhone=Resources.Load<Texture2D>("MapPhone");
            // Keep the reference photo in the clear area above the dialogue.
            float width=Mathf.Min(496,uiBounds.xMax-840-48);
            float unit=width/1683f;
            float x=(840+uiBounds.xMax-width)*.5f;
            float y=Mathf.SmoothStep(uiBounds.yMax,uiBounds.center.y-105-460*unit,lift);
            GUI.DrawTexture(new Rect(x,y,width,935*unit),mapPhone);
            // Display bounds in the original illustration. Preserve the entire saved photo.
            GUI.DrawTexture(new Rect(x+179*unit,y+100*unit,1328*unit,721*unit),
                symbolsPhoto,ScaleMode.ScaleToFit);
        }

        float MatchLeft=>(uiBounds.xMin+440)*.5f-150;
        Rect NumberChoice(int index)=>new(MatchLeft+index*100,160,100,76);

        void MapLabel(Rect area,string text,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft,bool bold=false){
            matchLabel??=new GUIStyle(style){
                font=Resources.Load<Font>("Pretendard-Medium"),padding=new RectOffset(),wordWrap=false
            };
            matchLabel.fontSize=size;
            matchLabel.alignment=anchor;
            matchLabel.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            HospitalHud.OptionText(area,text,matchLabel,color);
        }

        void DrawNumberMatch(Rect close){
            var state=matching;
            state.close=close;
            if(state.stage==MatchStage.Leaving)return;
            var q=numberQuestions[state.question];
            bool intro=state.stage is MatchStage.Found or MatchStage.Compare;
            bool correct=state.stage==MatchStage.Correct;
            bool wrong=state.stage==MatchStage.Retry;
            string line=state.stage switch{
                MatchStage.Found=>"문양 6개를 다 그린 것 같아.",
                MatchStage.Compare=>"그럼 이제 문양이 어떤 숫자인지\n매칭시켜 보자.",
                MatchStage.Retry=>retryLines[state.retry],
                MatchStage.Correct=>q.answer,
                _=>q.question
            };
            int face=wrong?ArrivalDialogue.Worried:correct?ArrivalDialogue.Smile:ArrivalDialogue.Curious;
            opening.DrawMapCaption(this,line,face,intro);
            if(intro)return;
            float left=MatchLeft;
            MapLabel(new Rect(left,112,300,36),$"{state.question+1:00}  /  {numberQuestions.Length:00}",18,Color.white,TextAnchor.MiddleCenter);

            // A strip from the same paper as the confirmation prompt, with a pen circle for focus.
            if(!promptPaper)promptPaper=Resources.Load<Texture2D>("MenuPromptPaper");
            if(!promptRing)promptRing=Resources.Load<Texture2D>("MenuPromptRing");
            GUI.DrawTextureWithTexCoords(new Rect(left,NumberChoice(0).y,300,76),promptPaper,new Rect(.06f,.31f,.88f,.28f));
            for(int i=0;i<3;i++){
                var area=NumberChoice(i);
                if(i!=0)SafeRect(new Rect(area.x,area.y+14,1,48),promptRule);
                bool selected=i==state.selected;
                if(selected)GUI.DrawTexture(new Rect(area.x+8,area.y+10,84,56),promptRing);
                MapLabel(area,q.choices[i].ToString(),32,selected?new Color32(160,38,41,255):promptInk,TextAnchor.MiddleCenter,true);
            }
            if(state.stage==MatchStage.Choose){
                MapLabel(new Rect(left+25,249,100,36),"←   →",19,Color.white,TextAnchor.MiddleCenter);
                DrawInteractionKey(new Rect(left+151,250,34,34),true);
                MapLabel(new Rect(left+194,249,72,36),"선택",18,Color.white);
            }
        }
    }
}

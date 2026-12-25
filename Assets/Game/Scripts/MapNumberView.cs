using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        GUIStyle matchLabel;
        Texture2D worriedFace,mapPhone;

        void DrawMapPhone(float lift){
            if(!mapPhone)mapPhone=Resources.Load<Texture2D>("MapPhone");
            // The plan ends at x=919 in the centered 1280 x 720 HUD.
            float width=Mathf.Min(496,uiBounds.xMax-920-40);
            float unit=width/1683f;
            float x=(920+uiBounds.xMax-width)*.5f;
            float y=Mathf.SmoothStep(uiBounds.yMax,uiBounds.center.y-460*unit,lift);
            GUI.DrawTexture(new Rect(x,y,width,935*unit),mapPhone);
            // Display bounds in the original illustration. Preserve the entire saved photo.
            GUI.DrawTexture(new Rect(x+179*unit,y+100*unit,1328*unit,721*unit),
                symbolsPhoto,ScaleMode.ScaleToFit);
        }

        float MatchLeft=>Mathf.Max(uiBounds.xMin+24,uiBounds.xMin*.5f+29);
        Rect NumberChoice(int index)=>new(MatchLeft+index*100,237,100,76);

        enum MapFace { Curious, Smile, Serious, Worried }

        void MapLabel(Rect area,string text,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft,bool bold=false){
            matchLabel??=new GUIStyle(style){
                font=Resources.Load<Font>("Pretendard-Medium"),padding=new RectOffset(),wordWrap=false
            };
            matchLabel.fontSize=size;
            matchLabel.alignment=anchor;
            matchLabel.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            HospitalHud.OptionText(area,text,matchLabel,color);
        }

        void DrawMapSpeaker(string line,MapFace face,int question=0){
            float left=MatchLeft;
            float portraitSize=Mathf.Min(345,350-uiBounds.xMin);
            var portrait=new Rect(left+150-portraitSize*.5f,uiBounds.yMax-portraitSize,portraitSize,portraitSize);
            if(face==MapFace.Worried){
                if(!worriedFace)worriedFace=Resources.Load<Texture2D>("HororaWorried");
                GUI.DrawTexture(portrait,worriedFace);
            }else{
                var uv=new Rect(face==MapFace.Smile?.502f:.002f,face==MapFace.Curious?.506f:.006f,.496f,.492f);
                GUI.DrawTextureWithTexCoords(portrait,opening.sheet,uv);
            }
            MapLabel(new Rect(left,74,162,38),"호로라",25,rose,bold:true);
            if(question>0)MapLabel(new Rect(left+175,75,124,36),$"{question:00}  /  {numberQuestions.Length:00}",18,Color.white,TextAnchor.MiddleRight);
            SafeRect(new Rect(left,120,300,1),new Color(1,1,1,.32f));
            DrawMenuBrush(new Rect(left-2,115,90,11));
            if(ShowingMapIntro)MapLabel(new Rect(left,136,312,128),line,21,Color.white,TextAnchor.UpperLeft);
            else MapLabel(new Rect(left,136,312,72),line,21,Color.white);
            if(question==0)DrawInteractionKey(new Rect(left+255,ShowingMapIntro?270:234,38,38),true);
        }

        void DrawNumberMatch(Rect close){
            var state=matching;
            state.close=close;
            if(state.lift>0)DrawMapPhone(state.lift);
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
            var face=wrong?MapFace.Worried:correct?MapFace.Smile:MapFace.Curious;
            DrawMapSpeaker(line,face,intro?0:state.question+1);
            if(intro)return;
            float left=MatchLeft;

            // A strip from the same paper as the confirmation prompt, with a pen circle for focus.
            if(!promptPaper)promptPaper=Resources.Load<Texture2D>("MenuPromptPaper");
            if(!promptRing)promptRing=Resources.Load<Texture2D>("MenuPromptRing");
            GUI.DrawTextureWithTexCoords(new Rect(left,237,300,76),promptPaper,new Rect(.06f,.31f,.88f,.28f));
            for(int i=0;i<3;i++){
                var area=NumberChoice(i);
                if(i!=0)SafeRect(new Rect(area.x,area.y+14,1,48),promptRule);
                bool selected=i==state.selected;
                if(selected)GUI.DrawTexture(new Rect(area.x+8,area.y+10,84,56),promptRing);
                MapLabel(area,q.choices[i].ToString(),32,selected?new Color32(160,38,41,255):promptInk,TextAnchor.MiddleCenter,true);
            }
            if(state.stage==MatchStage.Choose){
                MapLabel(new Rect(left+25,326,100,36),"←   →",19,Color.white,TextAnchor.MiddleCenter);
                DrawInteractionKey(new Rect(left+151,327,34,34),true);
                MapLabel(new Rect(left+194,326,72,36),"선택",18,Color.white);
            }
        }
    }
}

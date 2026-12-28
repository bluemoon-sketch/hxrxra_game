using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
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

        void DrawNumberMatch(){
            var state=matching;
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
            ChoiceLabel(new Rect(left,112,300,36),$"{state.question+1:00}  /  {numberQuestions.Length:00}",18,Color.white,TextAnchor.MiddleCenter);

            DrawChoicePaper(new Rect(left,NumberChoice(0).y,300,76));
            for(int i=0;i<3;i++){
                var area=NumberChoice(i);
                if(i!=0)SafeRect(new Rect(area.x,area.y+14,1,48),promptRule);
                DrawChoiceNumber(area,q.choices[i]-'0',32,i==state.selected);
            }
            if(state.stage==MatchStage.Choose)DrawChoiceHint(left+150,249,false);
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Follow the map from the crescent, independently of the order in the doctor's note.
        static readonly (int glyph,string question,string choices,string answer)[] numberQuestions={
            (7,"우선 초승달 모양은...","137","7이었어."),
            (1,"육각별 모양은...","146","1이었어."),
            (9,"눈 모양은...","359","9였어."),
            (2,"오메가(Ω) 모양은...","128","2였어."),
            (4,"십자가 모양은...","458","4였어."),
            (8,"마지막으로 모래시계 모양은...","689","8이었어.")
        };
        static readonly string[] retryLines={
            "아마 정답이 아닌 것 같아.","다시 골라보자.","눈이 침침해서 잘못 봤나 봐!"
        };

        enum MatchStage { Found, Compare, Choose, Retry, Correct, Leaving }
        sealed class NumberMatch {
            public MatchStage stage;
            public int question,selected,retry=-1;
            public float lift;
            public Rect close;
            public MapInk.Sketch number;
            public Vector2? pointer;
        }
        NumberMatch matching;
        int NextNumberQuestion(){
            for(int i=0;i<numberQuestions.Length;i++)
                if((progress.numberedMarks&(1<<numberQuestions[i].glyph))==0)return i;
            return numberQuestions.Length;
        }
        bool CanMatchNumbers {
            get{
                if(level!=1||!ReadControls||!symbolsPhoto||matching!=null)return false;
                if(exitedScopeOne||releasedDoors.Contains(DoorId.ScopeOne))return false;
                foreach(var q in numberQuestions)
                    if((knownRoomMarks&(1<<q.glyph))==0)return false;
                return NextNumberQuestion()<numberQuestions.Length;
            }
        }

        // Use the same paused clock for the sixth sketch and the matching sequence.
        // Opening M or the inventory map also resumes incomplete saves.
        IEnumerator MatchRoomNumbers(){
            var state=matching=new NumberMatch{question=NextNumberQuestion()};
            var oldLock=Cursor.lockState;
            bool visible=Cursor.visible,nested=InSequence;
            float speed=Time.timeScale;
            InSequence=true;
            Time.timeScale=0;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            try{
                var pen=Resources.Load<AudioClip>("Foley/MapPen");
                float elapsed=0;
                if(progress.numberedMarks!=0)state.stage=MatchStage.Choose;
                while(true){
                    // Never consume the same M or E that opened the map.
                    yield return null;
                    float dt=Time.unscaledDeltaTime;
                    elapsed+=dt;
                    var k=Keyboard.current;
                    var mouse=Mouse.current;
                    bool click=mouse!=null&&mouse.leftButton.wasPressedThisFrame;
                    bool accept=k!=null&&(Down(Key.E)||k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame);
                    bool close=k!=null&&(BackPressed(k)||Down(Key.M));
                    if(mouse!=null){
                        var pos=mouse.position.ReadValue();
                        var point=new Vector2(uiBounds.xMin+pos.x*uiBounds.width/Screen.width,
                            uiBounds.yMax-pos.y*uiBounds.height/Screen.height);
                        if(click&&state.close.Contains(point))close=true;
                        if(state.stage==MatchStage.Choose&&(click||point!=state.pointer)){
                            for(int i=0;i<3;i++)if(NumberChoice(i).Contains(point)){
                                state.selected=i;
                                if(click)accept=true;
                            }
                        }
                        state.pointer=point;
                    }
                    if(close)yield break;
                    if(state.stage is MatchStage.Found or MatchStage.Compare){
                        if(elapsed<.18f||!(accept||click))continue;
                        elapsed=0;
                        state.stage=state.stage==MatchStage.Found?MatchStage.Compare:MatchStage.Choose;
                        continue;
                    }
                    if(state.stage==MatchStage.Leaving){
                        state.lift=Mathf.MoveTowards(state.lift,0,dt/.45f);
                        if(state.lift<=0)yield break;
                        continue;
                    }
                    state.lift=Mathf.MoveTowards(state.lift,1,dt/.42f);
                    if(state.lift<1)continue;
                    if(state.stage==MatchStage.Retry){
                        if(elapsed>=1.32f||(elapsed>.25f&&(accept||click)))state.stage=MatchStage.Choose;
                        continue;
                    }
                    if(state.stage==MatchStage.Correct){
                        state.number.Advance(elapsed/.5f);
                        if(elapsed<1.2f)continue;
                        Destroy(state.number.texture);
                        state.number=null;
                        state.selected=0;
                        state.question=NextNumberQuestion();
                        state.stage=state.question==numberQuestions.Length?MatchStage.Leaving:MatchStage.Choose;
                        continue;
                    }
                    var q=numberQuestions[state.question];
                    if(k!=null){
                        if(k.leftArrowKey.wasPressedThisFrame||k.aKey.wasPressedThisFrame)state.selected=(state.selected+2)%3;
                        if(k.rightArrowKey.wasPressedThisFrame||k.dKey.wasPressedThisFrame)state.selected=(state.selected+1)%3;
                        for(int i=0;i<3;i++){
                            int digit=q.choices[i]-'1';
                            if(!k[Key.Digit1+digit].wasPressedThisFrame&&!k[Key.Numpad1+digit].wasPressedThisFrame)continue;
                            state.selected=i;
                            accept=true;
                        }
                    }
                    if(!accept)continue;
                    elapsed=0;
                    if(q.choices[state.selected]-'0'!=q.glyph){
                        state.retry=state.retry<0?Random.Range(0,retryLines.Length):
                            (state.retry+Random.Range(1,retryLines.Length))%retryLines.Length;
                        state.stage=MatchStage.Retry;
                        continue;
                    }
                    state.stage=MatchStage.Correct;
                    state.number=new MapInk.Sketch(q.glyph,true);
                    if(pen)cues.PlayOneShot(pen,.28f);
                    progress.numberedMarks|=1<<q.glyph;
                    MarkProgressChanged();
                }
            }finally{
                if(state.number!=null)Destroy(state.number.texture);
                matching=null;
                Cursor.lockState=oldLock;
                Cursor.visible=visible;
                InSequence=nested;
                Time.timeScale=speed;
                resumeFrame=Time.frameCount;
            }
        }
    }
}

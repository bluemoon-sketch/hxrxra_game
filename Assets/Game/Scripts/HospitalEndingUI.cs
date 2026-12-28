using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        [System.NonSerialized] GUIStyle endingHeading,endingName,endingThanks;
        Texture2D gameOverIcon;
        static readonly Vector2[] endingTrace={
            new(-232,0),new(-40,0),new(-33,-5),new(-26,0),new(-15,0),
            new(-9,6),new(-2,-30),new(6,18),new(13,0),new(21,0),
            new(32,-8),new(42,0),new(232,0)
        };

        // Allow a fresh press only once the return action is visible.
        static float EndingActionTime(bool clear)=>clear?1.35f:1.15f;
        void UpdateEndingInput(Keyboard k,bool clear,float elapsed){
            if(returningFromEnding||elapsed<EndingActionTime(clear))return;
            bool advance=k!=null&&(Down(Key.E)||k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame);
#if HORORA_DEMO
            if(goodbyeLine>0)advance|=Mouse.current?.leftButton.wasPressedThisFrame==true||k?.spaceKey.wasPressedThisFrame==true;
#endif
            if(advance)AdvanceEnding(clear);
        }

        void AdvanceEnding(bool clear){
#if HORORA_DEMO
            if(clear&&goodbyeLine<goodbye.Length){
                goodbyeLine++;
                return;
            }
#endif
            ReturnFromEnding();
        }

        void DrawEnding(bool clear,float elapsed){
            float ready=EndingActionTime(clear);
            float t=elapsed/ready;
            if(Event.current.type==EventType.Repaint){
                // A loaded game can skip the opening title entirely.
                EnsureTitleFont();
                endingHeading??=new GUIStyle(style){font=DisplayFont,fontSize=82,wordWrap=false};
                endingName??=new GUIStyle(style){font=DisplayFont,fontSize=21,wordWrap=false};
                float cover=Mathf.SmoothStep(0,1,t*2.2f);
                SafeRect(uiBounds,new Color(.016f,.023f,.031f,cover));
                if(pauseArt){
                    // Keep the rain and the facade, cropping out the pause menu's printed header.
                    float ratio=uiBounds.width*pauseArt.height/(uiBounds.height*pauseArt.width);
                    float h=Mathf.Min(.84f,1/ratio),w=h*ratio;
                    GUI.color=clear?new Color(.86f,.94f,1,.75f*cover):new Color(1,.43f,.38f,.63f*cover);
                    GUI.DrawTextureWithTexCoords(uiBounds,pauseArt,new Rect((1-w)*.5f,0,w,h));
                    GUI.color=Color.white;
                }

#if HORORA_DEMO
                var prior=GUI.matrix;
                if(goodbyeLine>0){
                    // Leave the lower third for the same portrait and prompt used in play.
                    GUI.matrix=prior*Matrix4x4.TRS(new Vector3(640,0,0),Quaternion.identity,new Vector3(.79f,.79f,1))
                        *Matrix4x4.Translate(new Vector3(-640,0,0));
                }
#endif
                float reveal=Mathf.SmoothStep(0,1,(t-.15f)/.57f);
                float y=320+(clear?12:-7)*(1-reveal);
                var ink=clear?new Color(1,.96f,.86f,reveal):new Color(1,.60f,.56f,reveal);
                var accent=clear?new Color(.93f,.83f,.63f,reveal):new Color(.94f,.32f,.30f,reveal);
                OptionText(new Rect(340,y-105,600,40),gameTitle,endingName,new Color(.8f,.83f,.85f,.9f*reveal));
                string heading=clear?GameText.Get("demo.clear","DEMO CLEAR"):"GAME OVER";
                OptionText(new Rect(341,y-57,600,120),heading,endingHeading,new Color(0,0,0,.85f*reveal));
                OptionText(new Rect(340,y-60,600,120),heading,endingHeading,ink);
                DrawEndingTrace(t,clear,accent);
                DrawEndingEmblem(clear,accent);
                if(clear){
                    endingThanks??=new GUIStyle(endingName){fontSize=24};
                    float fade=Mathf.SmoothStep(0,1,(t-.54f)/.4f);
                    OptionText(new Rect(340,458,600,52),"플레이 해주셔서 감사합니다",endingThanks,
                        new Color(1,.94f,.83f,fade));
#if HORORA_DEMO
                    DrawCredit(fade);
#endif
                }
#if HORORA_DEMO
                GUI.matrix=prior;
                if(goodbyeLine>0){
                    var line=goodbye[goodbyeLine-1];
                    opening.DrawMapShade(uiBounds);
                    opening.DrawMapCaption(this,GameText.Get(line.id),line.face,true);
                }
#endif
            }
#if HORORA_DEMO
            if(goodbyeLine>0)return;
#endif
            if(elapsed>=ready&&DrawActionButton(clear?"타이틀로 복귀":"퀵 세이브로 복귀"))AdvanceEnding(clear);
        }

        void DrawEndingEmblem(bool clear,Color accent){
            if(!clear&&!gameOverIcon)gameOverIcon=Resources.Load<Texture2D>("HororaGameOver");
            var icon=clear?hud.SaveIcon:gameOverIcon;
            if(!icon)return;
            var ring=new Rect(584,77,112,112);
            GUI.DrawTexture(ring,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                new Color(accent.r,accent.g,accent.b,.55f*accent.a),1,56);
            GUI.color=new Color(1,1,1,accent.a);
            GUI.DrawTexture(new Rect(597,98,86,70),icon,ScaleMode.ScaleToFit);
            GUI.color=Color.white;
            var matrix=GUI.matrix;
            for(int side=-1;side<=1;side+=2){
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(640+side*74,133,0),Quaternion.Euler(0,0,45),Vector3.one);
                SafeRect(new Rect(-3,-3,6,6),accent);
            }
            GUI.matrix=matrix;
        }

        static void DrawEndingTrace(float t,bool clear,Color ink){
            // A final beat settles into a flat line on death. Keep breathing after the ascent.
            float beat=Mathf.Pow(Mathf.Max(0,Mathf.Cos((t-.60f)*Mathf.PI*2)),8);
            float amplitude=clear?.84f+.16f*beat:Mathf.SmoothStep(1,0,(t-.63f)/.35f);
            float sweep=Mathf.SmoothStep(0,1,(t-.29f)/.55f);
            if(sweep<=0)return;
            amplitude*=Mathf.Min(1,sweep*3);
            float limit=Mathf.Lerp(42,232,sweep);
            var matrix=GUI.matrix;
            int last=endingTrace.Length-1;
            int step=amplitude==0?last:1;
            for(int i=step;i<=last;i+=step){
                Vector2 a=endingTrace[i-step],b=endingTrace[i];
                a.x=Mathf.Max(-limit,a.x);
                b.x=Mathf.Min(limit,b.x);
                a.y*=amplitude;
                b.y*=amplitude;
                Vector2 d=b-a;
                float angle=Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(640+a.x,416+a.y,0),
                    Quaternion.Euler(0,0,angle),Vector3.one);
                float strength=(i==1||i==last)?.4f:.76f+.24f*beat;
                float alpha=ink.a*Mathf.Lerp(.58f,strength,amplitude);
                SafeRect(new Rect(0,-2.5f,d.magnitude,5),new Color(ink.r,ink.g,ink.b,.12f*alpha));
                SafeRect(new Rect(-.3f,-.8f,d.magnitude+.6f,1.6f),new Color(ink.r,ink.g,ink.b,alpha));
            }
            GUI.matrix=matrix;
        }
    }
}

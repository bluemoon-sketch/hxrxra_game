using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Zero means the guide is closed.
        int guidePage;
        bool guideFromPause,guideCanExit;
        int guideChangedFrame;
        [System.NonSerialized] GUIStyle guideHeading,guideBody;
        static string GuideMark(string phrase)=>$"<color=#FFD17A>{phrase}</color>";
        readonly Texture2D[] guideShots=new Texture2D[6];
        static readonly (string shot,string heading,string[] lines,Key action,Rect crop)[] guideTips={
            ("Sense","괴물의 감각",new[]{
                $"괴물들은 {GuideMark("소리")}를 감지하거나,",
                $"{GuideMark("시각")}에 의존하는 등",
                "각자의 방식으로 인식합니다"
            },Key.None,new(.04f,.03f,.95f,.95f)),
            ("Chase","추격과 공격",new[]{"괴물은 호로라를 발견하면","뒤쫓아와 공격합니다."},Key.None,new(.08f,.02f,.91f,.91f)),
            ("Door","문 닫기",new[]{
                $"추격 경로상의 {GuideMark("문을 닫으면")}",
                "괴물의 추격을 늦출 수 있습니다."
            },Key.E,new(.11f,.12f,.81f,.81f)),
            ("Hide","캐비닛에 숨기",new[]{
                $"괴물의 {GuideMark("감지 범위")}를 벗어나서,",
                $"혹은 {GuideMark("출입문")}을 모두 닫은 방에서",
                $"{GuideMark("캐비닛에 숨으면")} 추격이 멈춥니다."
            },Key.E,new(.08f,.04f,.92f,.92f)),
            ("Strike","깨살 권법",new[]{
                $"일부 괴물은 {GuideMark("깨살 권법")}으로",
                "잠시 동안 기절시킬 수 있습니다.",
                $"{GuideMark("깨살 1호")}, {GuideMark("깨살 3호")} 등을 착용하면",
                "더욱 강력해집니다."
            },Key.Q,new(.16f,.05f,.78f,.78f)),
            ("Cheese","체력 회복",new[]{
                "체력이 떨어졌을 때는",
                $"{GuideMark("치즈")}를 먹어 체력을 회복하세요."
            },Key.C,new(.14f,.07f,.83f,.83f))
        };

        void OpenSurvivalGuide(bool fromPause=false){
            guideFromPause=fromPause;
            guideCanExit=fromPause;
            if(!fromPause)Resume(true);
            guidePage=1;
            guideChangedFrame=Time.frameCount;
            for(int i=0;i<guideTips.Length;i++)
                guideShots[i]=Resources.Load<Texture2D>("SurvivalGuide/"+guideTips[i].shot);
        }
        void ChangeGuidePage(int step){
            if(Time.frameCount==guideChangedFrame)return;
            guidePage=Mathf.Clamp(guidePage+step,1,2);
            if(guidePage==2)guideCanExit=true;
            guideChangedFrame=Time.frameCount;
        }
        void CloseSurvivalGuide(){
            if(!guideCanExit||Time.frameCount==guideChangedFrame)return;
            guidePage=0;
            System.Array.Clear(guideShots,0,guideShots.Length);
            if(guideFromPause){
                guideFromPause=false;
                pausePointer=null;
                return;
            }
            Resume(false);
            resumeFrame=Time.frameCount;
        }
        void UpdateSurvivalGuide(Keyboard k){
            if(k==null)return;
            if(BackPressed(k))CloseSurvivalGuide();
            else if(k.leftArrowKey.wasPressedThisFrame)ChangeGuidePage(-1);
            else if(k.rightArrowKey.wasPressedThisFrame)ChangeGuidePage(1);
        }

        void DrawSurvivalGuide(){
            DrawMenuBackground("생존 가이드");
            PreparePauseArt();
            guideHeading??=new GUIStyle(optionLabel){fontSize=25,fontStyle=FontStyle.Bold};
            guideBody??=new GUIStyle(controlLabel){richText=true};
            if(!inventorySlots)inventorySlots=Resources.Load<Texture2D>("InventorySlots");

            // Use the pulse frame from the right half of the inventory atlas.
            const float width=354,inset=14f/887f;
            var frameUV=new Rect(.5f+inset*.5f,inset,.5f-inset,1-2*inset);
            for(int col=0;col<3;col++){
                int index=(guidePage-1)*3+col;
                var tip=guideTips[index];
                float x=86+377*col;
                SafeRect(new Rect(x+3,183,width,424),new Color(0,0,0,.45f));
                GUI.color=new Color(.84f,.88f,.94f);
                GUI.DrawTextureWithTexCoords(new Rect(x,178,width,424),inventorySlots,frameUV);
                GUI.color=Color.white;
                var photo=new Rect(x+9,188,width-18,189);
                SafeRect(new Rect(photo.x-1,photo.y-1,photo.width+2,photo.height+2),silverRule);
                if(guideShots[index])GUI.DrawTextureWithTexCoords(photo,guideShots[index],tip.crop);
                bool local=GameText.Language!=0;
                guideHeading.wordWrap=local;
                float keys=local?(tip.action==Key.Q?130:tip.action==Key.None?0:66):0;
                OptionText(new Rect(x+21,386,width-42-keys,48),
                    local?GameText.Get($"book.guide.{index*2:00}"):tip.heading,guideHeading,rose);
                if(tip.action==Key.Q)DrawGuideMouse(x+width-21,410);
                else if(tip.action!=Key.None)DrawControlKey(x+width-21,410,Binding(tip.action));
                SafeRect(new Rect(x+21,440,width-42,1),silverRule);
                SafeRect(new Rect(x+21,439,36,3),rose);
                guideBody.wordWrap=local;
                if(local){
                    OptionText(new Rect(x+21,451,width-42,134),GameText.Get($"book.guide.{index*2+1:00}"),guideBody,Color.white);
                    continue;
                }
                int row=0;
                foreach(var line in tip.lines)
                    OptionText(new Rect(x+21,451+row++*29,width-42,29),line,guideBody,Color.white);
            }
            DrawGuideNavigation();
        }
        void DrawGuideNavigation(){
            var mouse=Event.current.mousePosition;
            bool local=GameText.Language!=0;
            if(guideCanExit){
                var exit=local?new Rect(983,24,211,50):new Rect(1073,24,121,50);
                DrawEscapeKey(new Rect(exit.x,31,60,36));
                OptionText(new Rect(exit.x+75,24,local?136:50,50),"종료",optionLabel,exit.Contains(mouse)?rose:Color.white);
                if(GUI.Button(exit,GUIContent.none,GUIStyle.none)){CloseSurvivalGuide();return;}
            }

            // The two page numbers double as mouse targets.
            SafeRect(new Rect(613,651,54,1),silverRule);
            for(int i=1;i<=2;i++){
                float x=i==1?585:695;
                bool active=i==guidePage;
                var pageRect=new Rect(x-24,627,48,48);
                OptionText(pageRect,i==1?"01":"02",optionValue,active?rose:pageRect.Contains(mouse)?Color.white:quietText);
                if(active)SafeRect(new Rect(x-16,671,32,2),rose);
                if(GUI.Button(pageRect,GUIContent.none,GUIStyle.none))ChangeGuidePage(i-guidePage);
            }
            void Arrow(bool next){
                var button=local?new Rect(next?751:329,625,200,52):new Rect(next?751:419,625,110,52);
                bool enabled=next?guidePage==1:guidePage==2;
                float right=next?button.xMax-3:button.x+40;
                DrawControlKey(right,651,next?"→":"←");
                if(!enabled)SafeRect(new Rect(right-34,635,34,32),new Color(.025f,.04f,.055f,.55f));
                var tint=enabled?(button.Contains(mouse)?rose:Color.white):new Color(.65f,.7f,.74f);
                OptionText(new Rect(button.x+(next?15:56),625,local?140:50,52),next?"다음":"이전",optionLabel,tint);
                if(enabled&&GUI.Button(button,GUIContent.none,GUIStyle.none))ChangeGuidePage(next?1:-1);
            }
            Arrow(false);
            Arrow(true);
        }
        void DrawGuideMouse(float right,float y){
            // Independent left and right buttons, with only the primary button lit.
            bool local=GameText.Language!=0;
            float x=right-(local?119:91);
            GUI.DrawTexture(new Rect(x,y-17,24,34),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,quietText,2,11);
            GUI.DrawTexture(new Rect(x+3,y-14,8,12),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                rose,Vector4.zero,new Vector4(8,0,0,0));
            SafeRect(new Rect(x+11,y-16,2,16),quietText);
            SafeRect(new Rect(x+1,y-1,22,2),quietText);
            OptionText(new Rect(x+34,y-16,local?85:64,32),"좌클릭",controlLabel,Color.white);
        }
    }
}

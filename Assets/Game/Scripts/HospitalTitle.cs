using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly string[] titleEntries={"게임 시작","불러오기","설정","게임 종료"};
        static readonly string[] titleLetters={"명","숙","종","합","병","원"};
        Font titleFont;
        [System.NonSerialized] GUIStyle titleType,titleOption;
        bool onTitle,startRequested;
        float titleAge,titleOpacity;
        int titleChoice;
        Vector2? lastTitleMouse;

        IEnumerator WaitForStart(){
            onTitle=true;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            titleFont=Font.CreateDynamicFontFromOSFont(new[]{"Batang","Noto Serif KR","Malgun Gothic"},82);
            // The camera and the courtyard stay live. Only the opening camera move waits.
            while(ReadControls&&!startRequested){
                titleAge+=Time.deltaTime;
                titleOpacity=Mathf.SmoothStep(0,1,titleAge/.9f);
                AdvanceTitleIdle();
                yield return null;
            }
            startRequested=true;
            Resume(false);
            while(titleOpacity>0||hopPhase!=0){
                titleAge+=Time.deltaTime;
                titleOpacity=Mathf.MoveTowards(titleOpacity,0,Time.deltaTime*4);
                if(hopPhase!=0)AdvanceTitleIdle();
                yield return null;
            }
            onTitle=false;
        }

        void TitleInput(Keyboard k){
            if(startRequested)return;
            if(page!=0){
                if(k.escapeKey.wasPressedThisFrame)Back();
                else if(MenuPromptOpen)MenuPromptKeys(k);
                else if(page==3)SettingKeys(k);
                return;
            }
            int n=titleEntries.Length;
            if(k.upArrowKey.wasPressedThisFrame)titleChoice=(titleChoice+n-1)%n;
            if(k.downArrowKey.wasPressedThisFrame)titleChoice=(titleChoice+1)%n;
            if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)ChooseTitle(titleChoice);
        }
        void ChooseTitle(int choice){
            titleChoice=choice;
            switch(choice){
                case 0:startRequested=true;break;
                case 1:OpenMenuPage(LoadPrompt);break;
                case 2:OpenMenuPage(3);break;
                case 3:OpenMenuPage(QuitPrompt);break;
            }
        }

        void DrawTitle(){
            titleType??=new GUIStyle(style){font=titleFont,fontSize=82};
            titleOption??=new GUIStyle(style){fontSize=23};
            void Lettering(Rect rect,string text,GUIStyle type,Color color){
                GUI.color=new Color(0,0,0,.85f*titleOpacity);
                GUI.Label(new Rect(rect.x+1,rect.y+2,rect.width,rect.height),text,type);
                color.a*=titleOpacity;
                GUI.color=color;
                GUI.Label(rect,text,type);
            }
            var ivory=new Color(1,.96f,.86f);
            // Anchor to the camera frame so lamps and the hospital sign stay unobscured.
            float headerY=uiBounds.y+uiBounds.height*.18f;
            for(int i=0;i<titleLetters.Length;i++){
                float x=640+(i-2.5f)*99+(i<2?-20:20);
                Lettering(new Rect(x-55,headerY-62,110,124),titleLetters[i],titleType,ivory);
            }
            var mouse=Event.current.mousePosition;
            bool moved=lastTitleMouse.HasValue&&lastTitleMouse.Value!=mouse;
            if(Event.current.type==EventType.Repaint)lastTitleMouse=mouse;
            for(int i=0;i<titleEntries.Length;i++){
                var button=new Rect(524,uiBounds.y+uiBounds.height*.33f-24+i*49,232,48);
                if(page==0&&moved&&button.Contains(mouse))titleChoice=i;
                bool selected=i==titleChoice;
                Lettering(button,titleEntries[i],titleOption,selected?ivory:new Color(.8f,.84f,.87f));
                if(selected){
                    GUI.color=new Color(.92f,.85f,.70f,.8f*titleOpacity);
                    GUI.DrawTexture(new Rect(543,button.center.y,31,1),Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(706,button.center.y,31,1),Texture2D.whiteTexture);
                }
                if(page==0&&!startRequested&&GUI.Button(button,GUIContent.none,GUIStyle.none))ChooseTitle(i);
            }
            GUI.color=Color.white;
        }

        // Layer a shoulder roll and a glance at the upper windows on the breathing loop.
        // The imported animation writes the bones afresh before each LateUpdate.
        const float idleCycle=26;
        void PoseTitleIdle(){
            float t=titleAge%idleCycle;
            if(t>=4&&t<6.6f){
                float u=(t-4)/2.6f;
                float weight=Mathf.Sin(Mathf.PI*u)*titleOpacity;
                float angle=4*Mathf.PI*u;
                float lift=(1-Mathf.Cos(angle))*.5f*weight;
                float swing=Mathf.Sin(angle)*weight;
                chest.rotation=Quaternion.Euler(-5*lift,-9*swing,7*lift)*chest.rotation;
                arm.rotation=Quaternion.Euler(34*swing,0,32*lift)*arm.rotation;
                elbow.rotation=Quaternion.AngleAxis(-38*lift,Vector3.right)*elbow.rotation;
                head.rotation=Quaternion.Euler(6*lift,6*swing,-12*lift)*head.rotation;
            }else if(t>=12&&t<15.6f){
                float look=Mathf.SmoothStep(0,1,(t-12)/1.1f)*Mathf.SmoothStep(0,1,(15.6f-t)/1.2f)*titleOpacity;
                chest.rotation=Quaternion.Euler(-5*look,-10*look,0)*chest.rotation;
                head.rotation=Quaternion.Euler(-12*look,-24*look,5*look)*head.rotation;
            }
        }

        // Two short hops, with planted anticipation and landing. Only the visual moves.
        const float windup=.18f,airTime=.31f,settle=.22f;
        int hopPhase;
        Vector3 groundedVisual;
        void AdvanceTitleIdle(){
            const float hop=windup+airTime+settle;
            float t=titleAge%idleCycle-20;
            if(t<0||t>=2*hop||startRequested&&t%hop<windup&&hopPhase==3){
                if(hopPhase!=0){
                    player.visual.localPosition=groundedVisual;
                    player.Animate("Idle",.12f);
                    hopPhase=0;
                }
                return;
            }
            float local=t%hop;
            int phase=local<windup?1:local<windup+airTime?2:3;
            if(phase!=hopPhase){
                if(hopPhase==0)groundedVisual=player.visual.localPosition;
                if(phase==1)player.Timed("Load",windup,.055f);
                else if(phase==2)player.Timed("Jump",airTime,.045f);
                else player.Timed("Land",settle,.045f);
                hopPhase=phase;
            }
            float air=Mathf.Clamp(local-windup,0,airTime);
            player.visual.localPosition=groundedVisual+Vector3.up*(4.905f*air*(airTime-air));
        }
    }
}

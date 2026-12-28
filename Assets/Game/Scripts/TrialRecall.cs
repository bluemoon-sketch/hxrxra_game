using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum RecallStage { None, Choice, JournalAsk, WalletAsk, Journal, Wallet, Retry, Forget, Report, Anger }
        RecallStage recallStage;
        float recallAt;
        int recallIndex,discardedChoices;
        const float reportCaptionAt=.8f+.5f+.7f; // focus delay, zoom, reading pause
        Rect recallPanel;
        string[] recallChoices;
        TrialSeatPose trialSeat;
        bool trialComputerScene;
        RenderTexture trialChartTexture;
        MaterialPropertyBlock priorDisplay;
        const string recallId="<color=#FFD26C><b>ES-"+ponyeoTrialNumber+"</b></color>";
        bool ReadingPonyeo=>selectedSubject>=0&&trialSubjects[selectedSubject].photo==walletPhoto;
        bool ShowingTrialReport=>recallStage is RecallStage.Report or RecallStage.Anger;
        float RecallElapsed=>Time.unscaledTime-recallAt;

        void SetRecall(RecallStage stage){
            recallStage=stage;
            recallAt=Time.unscaledTime;
        }

        // Reuse the chart itself on the physical monitor during the cut back to the desk.
        void MirrorTrialChart(){
            var previous=RenderTexture.active;
            var matrix=GUI.matrix;
            int w=(int)trialScreen.width,h=(int)trialScreen.height;
            trialChartTexture=RenderTexture.GetTemporary(w,h,0);
            RenderTexture.active=trialChartTexture;
            GL.PushMatrix();
            try{
                GL.LoadPixelMatrix(0,w,h,0);
                GUI.matrix=Matrix4x4.Translate(-trialScreen.position);
                DrawTrialChart(Vector2.zero);
            }finally{
                GL.PopMatrix();
                GUI.matrix=matrix;
                RenderTexture.active=previous;
            }
            var display=trialMonitor.GetComponent<Renderer>();
            if(display.HasPropertyBlock()){
                priorDisplay=new MaterialPropertyBlock();
                display.GetPropertyBlock(priorDisplay);
            }
            var props=new MaterialPropertyBlock();
            display.GetPropertyBlock(props);
            props.SetTexture("_MainTex",trialChartTexture);
            display.SetPropertyBlock(props);
        }
        void ReleaseTrialDisplay(){
            if(!trialChartTexture)return;
            if(trialMonitor)trialMonitor.GetComponent<Renderer>().SetPropertyBlock(priorDisplay);
            priorDisplay=null;
            RenderTexture.ReleaseTemporary(trialChartTexture);
            trialChartTexture=null;
        }

        IEnumerator TrialDiscovery(){
            InSequence=true;
            opening.Begin(player,ArrivalDialogue.Scene.TrialPlot);
            while(opening.BlocksInput)yield return null;
            var seat=trialMonitor.parent.parent.Find("OfficeSeat/Seat");
            yield return SitAtTerminal(seat);
            progress.trialNumberMatched=true;
            MarkProgressChanged();
            FlushProgress();
            resumeFrame=Time.frameCount;
            InSequence=false;
        }

        IEnumerator SitAtTerminal(Transform seat){
            var body=player.transform;
            var motor=player.GetComponent<CharacterController>();
            bool torch=player.TorchEquipped,light=player.lightOn;
            float intensity=player.flashlight.intensity,fov=player.view.fieldOfView;
            try{
                trialComputerScene=true;
                motor.enabled=false;
                body.SetPositionAndRotation(seat.position-Vector3.up*.498f,seat.rotation);
                player.SetRoomTorch(false);
                player.ShowEquipment(false);
                player.Animate("Idle",0);
                player.flashlight.enabled=true;
                player.flashlight.intensity=intensity*.28f;
                trialSeat=new TrialSeatPose(player,seat);
                yield return Shot(1.45f,u=>{
                    trialSeat.sit=Mathf.SmoothStep(0,1,u/.48f);
                    float push=Mathf.SmoothStep(0,1,u);
                    var eye=seat.position-seat.right*Mathf.Lerp(.8f,.57f,push)+
                        Vector3.up*.85f-seat.forward*Mathf.Lerp(.88f,.44f,push);
                    var aim=seat.position+Vector3.up*.65f+seat.forward*Mathf.Lerp(.25f,.52f,push);
                    FilmShot(eye,aim,46-8*push);
                });
                InSequence=false;
                trialComputerOpen=true;
                Resume(true);
                recallChoices=new[]{
                    RecordName(RecordId.RoomOrder),RecordName(RecordId.BloodReport),
                    "포녀의 지갑","기억이 안 난다"
                };
                recallPanel=ChoiceListPanel(recallChoices);
                recallIndex=discardedChoices=0;
                SetRecall(RecallStage.Choice);
                while(trialComputerOpen)yield return null;
                yield return TreatmentBreach();
            }finally{
                trialComputerScene=false;
                trialSeat=null;
                surgeonDodge=null;
                recovery=null;
                startle=listen=braceWall=dodgeArm=shieldFace=0;
                ReleaseTrialDisplay();
                player.Teleport(new Vector3(-2.35f,.02f,2.83f));
                player.yaw=96;
                player.pitch=17;
                body.rotation=Quaternion.Euler(0,player.yaw,0);
                player.SetRoomTorch(torch);
                player.flashlight.enabled=player.lightOn=light;
                player.flashlight.intensity=intensity;
                player.ShowEquipment(true);
                player.view.fieldOfView=fov;
                player.animationPlayer.Sample();
                player.PlaceCamera(1);
            }
        }

        sealed class TrialSeatPose {
            readonly Transform root,seat,hips,spine,head;
            readonly HororaTumble.Limb leftLeg,rightLeg,leftArm,rightArm;
            public float sit;
            public TrialSeatPose(HororaPlayer hero,Transform chair){
                root=hero.transform;
                seat=chair;
                var rig=hero.visual.GetComponentsInChildren<Transform>();
                Transform Bone(string name)=>System.Array.Find(rig,b=>b.name==name);
                hips=Bone("Hips");
                spine=Bone("Spine");
                head=Bone("Head");
                HororaTumble.Limb Leg(string s)=>new(Bone("Thigh."+s),Bone("Shin."+s),Bone("Foot."+s));
                HororaTumble.Limb Arm(string s)=>new(Bone("UpperArm."+s),Bone("Forearm."+s),Bone("Hand."+s));
                leftLeg=Leg("L");rightLeg=Leg("R");
                leftArm=Arm("L");rightArm=Arm("R");
            }
            public void Apply(){
                hips.position=Vector3.Lerp(hips.position+root.forward*(.18f*Mathf.Sin(sit*Mathf.PI)),seat.position+Vector3.up*.10f,sit);
                spine.rotation=Quaternion.AngleAxis(12+5*sit,root.right)*spine.rotation;
                head.rotation=Quaternion.AngleAxis(-5,root.right)*head.rotation;
                float brace=Mathf.SmoothStep(0,1,2*sit);
                leftLeg.Reach(root,new Vector3(-.12f,.10f,.32f),new Vector3(-.17f,0,1),brace,true);
                rightLeg.Reach(root,new Vector3(.12f,.10f,.36f),new Vector3(.17f,0,1),brace,true);
                leftArm.Reach(root,new Vector3(-.14f,.815f,.43f),new Vector3(-.32f,-1,-.22f),brace);
                rightArm.Reach(root,new Vector3(.19f,.815f,.43f),new Vector3(.32f,-1,-.22f),brace);
            }
        }

        bool Discarded(int i)=>(discardedChoices&(1<<i))!=0;
        void StepRecall(int direction){
            int count=recallChoices.Length;
            do recallIndex=(recallIndex+direction+count)%count;
            while(Discarded(recallIndex));
        }

        void ChooseTrialRecall(int i){
            if(Discarded(i))return;
            recallIndex=i;
            cues.PlayOneShot(padClick,.15f);
            SetRecall(i switch{
                0=>RecallStage.JournalAsk,1=>RecallStage.Report,
                2=>RecallStage.WalletAsk,_=>RecallStage.Forget
            });
        }

        void UpdateTrialRecall(Keyboard k){
            // The recall scene owns both viewers. Never trigger their pickup/flashback exits.
            if(recallStage==RecallStage.Journal){
                if(BackPressed(k)){openSheet=null;SetRecall(RecallStage.Retry);}
                else UpdateOpenSheet(k);
                return;
            }
            if(recallStage==RecallStage.Wallet){
                if(BackPressed(k)){inspectingItem=false;ReleaseBadgeImage();SetRecall(RecallStage.Retry);}
                else UpdateItemView(k);
                return;
            }
            if(RecallElapsed<.18f||BackPressed(k))return;
            bool click=Mouse.current?.leftButton.wasPressedThisFrame==true;
            bool enter=Down(Key.E)||k.eKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame;
            if(recallStage==RecallStage.Choice){
                var mouse=PadPointer();
                int count=recallChoices.Length;
                for(int i=0;i<count;i++){
                    if(Discarded(i))continue;
                    bool over=ChoiceListRow(recallPanel,count,i).Contains(mouse);
                    if(click&&over||k[numberKeys[i+1]].wasPressedThisFrame||
                       k[Key.Numpad1+i].wasPressedThisFrame){ChooseTrialRecall(i);return;}
                    if(over&&Mouse.current?.delta.ReadValue().sqrMagnitude>0)recallIndex=i;
                }
                if(k.downArrowKey.wasPressedThisFrame)StepRecall(1);
                if(k.upArrowKey.wasPressedThisFrame)StepRecall(-1);
                if(enter)ChooseTrialRecall(recallIndex);
                return;
            }
            if(!click&&!enter)return;
            switch(recallStage){
                case RecallStage.JournalAsk:
                    openSheet=RecordId.RoomOrder;
                    pageScroll=0;
                    SetRecall(RecallStage.Journal);
                    break;
                case RecallStage.WalletAsk:
                    BeginItemView(ItemView.Wallet);
                    OpenWallet();
                    SetRecall(RecallStage.Wallet);
                    break;
                case RecallStage.Retry:
                case RecallStage.Forget:
                    discardedChoices|=1<<recallIndex;
                    StepRecall(1);
                    SetRecall(RecallStage.Choice);
                    break;
                case RecallStage.Report:
                    if(RecallElapsed>=reportCaptionAt+.25f)SetRecall(RecallStage.Anger);
                    break;
                case RecallStage.Anger:
                    SetRecall(RecallStage.None);
                    trialComputerOpen=false;
                    InSequence=true;
                    Resume(false);
                    break;
            }
        }

        void DrawTrialRecall(){
            bool choosing=recallStage==RecallStage.Choice;
            if(choosing)SafeRect(uiBounds,new Color(.006f,.012f,.019f,.82f));
            string line=recallStage switch{
                RecallStage.JournalAsk=>"서형철의 수기를 다시 살펴볼까?",
                RecallStage.WalletAsk=>"지갑을 다시 살펴볼까?",
                RecallStage.Retry=>"아무 것도 못찾겠어. 다시 생각해보자",
                RecallStage.Forget=>"다시 기억해보자.",
                _=>"잠깐... "+recallId+"... 어디서 봤더라...?"
            };
            ShadeTrialCaption();
            opening.DrawMapCaption(this,line,ArrivalDialogue.Curious,!choosing);
            if(choosing)DrawChoiceList(recallPanel,recallChoices,recallIndex,discardedChoices);
        }

        void ShadeTrialCaption(){
            // Suppress document text underneath the name and dialogue.
            opening.DrawMapShade(uiBounds);
            opening.DrawMapShade(uiBounds);
        }

        void DrawTrialReport(){
            bool angry=recallStage==RecallStage.Anger;
            float t=angry?reportCaptionAt:RecallElapsed;
            float zoom=Mathf.SmoothStep(0,1,(t-.8f)/.5f);
            float scale=Mathf.Lerp(.64f,1.14f,zoom);
            SafeRect(uiBounds,new Color(.006f,.009f,.008f,.92f));
            var prior=GUI.matrix;
            var pos=new Vector3(640-400*scale,Mathf.Lerp(18,-244,zoom),0);
            GUI.matrix=prior*Matrix4x4.TRS(pos,Quaternion.identity,new Vector3(scale,scale,1));
            DrawClinicNote(RecordId.BloodReport,0,Mathf.SmoothStep(0,1,(t-.8f)/.32f));
            GUI.matrix=prior;
            GUI.color=Color.white;
            if(t<reportCaptionAt)return;
            ShadeTrialCaption();
            opening.DrawMapCaption(this,angry?"포녀로 뭔가 실험을 하려는 거야, 이 악당들!!":
                "이 문서에서 이야기한 "+recallId+"은\n포녀 이야기였어!",
                angry?ArrivalDialogue.Angry:ArrivalDialogue.Worried,true);
        }
    }
}

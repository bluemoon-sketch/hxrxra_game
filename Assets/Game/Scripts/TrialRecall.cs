using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum RecallStage { None, Choice, JournalAsk, WalletAsk, Journal, Wallet, Retry, Forget, Report, Anger }
        RecallStage recallStage;
        float recallAt;
        int recallIndex,discardedChoices;
        const float reportFocusAt=2.5f,reportZoomDuration=.5f;
        const float reportCaptionAt=reportFocusAt+reportZoomDuration+.7f;
        Rect recallPanel;
        string[] recallChoices;
        TrialSeatPose trialSeat;
        internal bool AtTrialDesk=>trialSeat!=null;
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
                trialSeat=new TrialSeatPose(this,seat);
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
            readonly HospitalTour tour;
            readonly Transform root,seat,hips,spine,head;
            readonly HororaTumble.Limb leftLeg,rightLeg,leftArm,rightArm;
            public float sit;
            public TrialSeatPose(HospitalTour owner,Transform chair){
                tour=owner;
                var hero=tour.player;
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
                PoseHands(sit);
            }

            void PoseHands(float reach){
                var hero=tour.player;
                hero.PoseFreeArm();
                if(reach<=0)return;
                // Clear the front lip of the desk before settling on the keyboard and mouse.
                float arc=4*reach*(1-reach);
                float open=Mathf.SmoothStep(0,1,reach/.68f);
                var left=hero.leftPalm;
                var right=tour.hand;
                var leftStart=left.rotation;
                var rightStart=right.rotation;
                Vector3 Approach(Transform wrist,Vector3 target){
                    var start=root.InverseTransformPoint(wrist.position);
                    return Vector3.Lerp(start,target,reach)+new Vector3(0,.185f,-.058f)*arc;
                }
                var keys=Approach(left,new Vector3(-.105f,.8355f,.437f));
                var mouse=Approach(right,new Vector3(.274f,.8295f,.447f));
                var blend=Mathf.SmoothStep(0,1,reach/.24f);
                var pole=Vector3.Lerp(Vector3.back,new Vector3(.45f,-1,-.22f),open);
                leftArm.Reach(root,keys,new Vector3(-pole.x,pole.y,pole.z),blend);
                rightArm.Reach(root,mouse,pole,blend);

                // The relaxed left hand is a morph. Its finger bones still describe
                // the torch grip, so use the same palm frame as PoseFreeArm.
                var along=root.TransformDirection(.16f,.127f,1).normalized;
                var thumb=Vector3.Cross(root.up,along).normalized;
                var frame=Quaternion.LookRotation(hero.torchAim.position-hero.torchLens.position,
                                                  hero.torchLens.position-left.position);
                var palm=Quaternion.LookRotation(thumb,.060f*along+.027f*Vector3.Cross(along,thumb));
                left.rotation=Quaternion.Slerp(leftStart,palm*Quaternion.Inverse(frame)*left.rotation,open);
                hero.AlignLeftWrist(true);

                var fingers=Quaternion.LookRotation((tour.index.position+tour.little.position)*.5f-right.position,
                                                     tour.index.position-tour.little.position);
                var rest=Quaternion.LookRotation(root.TransformDirection(.09f,.09f,1),-root.right);
                right.rotation=Quaternion.Slerp(rightStart,rest*Quaternion.Inverse(fingers)*right.rotation,open);
                tour.AlignRightWrist(0,open);
                // Relax the four fingers over the buttons, leaving the thumb alongside.
                for(int i=0;i<8;i++){
                    var joint=hero.gripJoints[i];
                    joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.identity,.6f*open);
                }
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
                _=>GameText.Format("ward.recall.id",recallId)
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
            float focusTime=t-reportFocusAt;
            float zoom=Mathf.SmoothStep(0,1,focusTime/reportZoomDuration);
            float scale=Mathf.Lerp(.64f,1.14f,zoom);
            SafeRect(uiBounds,new Color(.006f,.009f,.008f,.92f));
            var prior=GUI.matrix;
            var pos=new Vector3(640-400*scale,Mathf.Lerp(18,-244,zoom),0);
            GUI.matrix=prior*Matrix4x4.TRS(pos,Quaternion.identity,new Vector3(scale,scale,1));
            DrawClinicNote(RecordId.BloodReport,0,Mathf.SmoothStep(0,1,focusTime/.32f));
            GUI.matrix=prior;
            GUI.color=Color.white;
            if(t<reportCaptionAt)return;
            ShadeTrialCaption();
            opening.DrawMapCaption(this,angry?"포녀로 뭔가 실험을 하려는 거야, 이 악당들!!":
                GameText.Format("ward.recall.report",recallId),
                angry?ArrivalDialogue.Angry:ArrivalDialogue.Worried,true);
        }
    }
}

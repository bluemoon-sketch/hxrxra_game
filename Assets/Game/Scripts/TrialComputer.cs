using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string ponyeoTrialNumber="928417";
        Transform trialMonitor;
        GameObject trialMonitorGlint;
        bool trialComputerOpen;
        string trialDigits="";
        float rejectedUntil,trialKeyUntil;
        char trialKey;
        int selectedSubject=-1;
        enum ReviewStage {
            Chart, Familiar, Recalling, Flyer, Recognition, Interference, SignalReaction, NameFound,
            OpenRecord, Antibody, OnlySubject, Transfer, HoldRecord
        }
        ReviewStage reviewStage;
        float reviewAt,interferenceAt;
        bool ponyeoListed;
        int reviewedSubjects;
        float ReviewElapsed=>Time.unscaledTime-reviewAt;
        static int PonyeoIndex=>trialSubjects.Length-1;
        int VisibleSubjects=>ponyeoListed?trialSubjects.Length:PonyeoIndex;
        bool Reviewed(int index)=>(reviewedSubjects&(1<<index))!=0;
        void SetReview(ReviewStage stage){
            reviewStage=stage;
            reviewAt=Time.unscaledTime;
        }
        Texture2D trialPortraits,trialIdentity,trialSuhyeon,trialMemo,trialCampus;

        // The clinical photo is in color. Only the printed missing-person flyer is grayscale.
        const int suhyeonPhoto=4,walletPhoto=5;
        // Horora reads the chart verbatim. Only the dialogue uses fixed line breaks.
        const string antibodyFinding="혈청에서 VX-254443 유래 이식 조직의\n분비물을 중화하는 항체가 확인됨.";
        const string onlySubject="현재까지 동일 항체가 확인된 대상자는\n본인 1명에 한함.";
        const string transferOrder="대상자를 본원으로 강제 이송하여\n정기 채혈과 실험을 재개할 필요가 있음.";
        static readonly (string name,string number,string personal,string intake,string status,
            string observation,string followUp,int photo)[] trialSubjects={
            ("강태식","TS-381064","남  /  46세","시설 관리직","추적 관찰",
             "좌측 청력 소실 판정 후에도 인접 병실의 대화 내용을 정확히 진술함.",
             "양측 외이도를 차폐한 상태에서 동일 반응 확인. 환기 설비 가동 시 반응 소실.",0),
            ("윤지안","TS-406821","여  /  32세","번역가","관찰 종료",
             "수면 중 동일한 문양을 반복해서 기록함. 기상 후 작성 사실을 기억하지 못함.",
             "퇴원 시 회수한 기록지 31매를 의무기록실에 별도 보관함.",1),
            ("김수현","TS-512093","여  /  24세","대학원생","격리 중",
             "이식 후 절지동물의 형질이 발현됨. 등 부위에 관절이 있는 부속지가 형성됨. 벽면과 천장을 따라 이동하는 모습이 관찰됨.",
             "구강에서 분비된 섬유로 의료진 2명을 결박함. 현장에서 바닥 타일의 부식 흔적 확인.",suhyeonPhoto),
            ("한도윤","TS-637152","남  /  27세","대학원생","추적 관찰",
             "야간 동공 반응 소실. 조명을 모두 끈 상태에서만 시력표의 문자를 판독함.",
             "검사 종료 후에도 빈 시력표를 보며 한 줄씩 이름을 호명함.",2),
            ("오미경","TS-715836","여  /  59세","의류 수선업","전동 완료",
             "우측 손가락의 자발 운동이 중단되었으나 인접 병상의 환자가 손을 움직일 때 같은 동작을 보임.",
             "두 대상자를 서로 다른 병동으로 전동한 이후에도 동조 현상이 지속됨.",3),
            ("포녀","ES-"+ponyeoTrialNumber,"여  /  22세","대학생","채혈 대상",
             antibodyFinding,transferOrder,walletPhoto)
        };

        void PrepareTrialComputer(){
            var pc=southSuite.transform.Find("Treatment/Workstation/DoctorPC");
            trialMonitor=pc.Find("Display");
            var screen=pc.Find("Screen");
            var spot=screen.position-pc.forward*.06f;
            trialMonitorGlint=PickupSparkle(pc,spot,!progress.trialNumberMatched);
            trialMonitorGlint.transform.localScale*=.76f;

            // The same paper hangs from the lower bezel in the room and in the close-up.
            var note=new GameObject("ES memo",typeof(RectTransform),typeof(Canvas),typeof(RawImage));
            note.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var paper=(RectTransform)note.transform;
            paper.SetParent(pc,false);
            paper.localPosition=screen.localPosition+new Vector3(.157f,-.178f,-.006f);
            paper.localScale=Vector3.one*.0005f;
            paper.sizeDelta=new Vector2(232,116);
            var memo=note.GetComponent<RawImage>();
            memo.texture=WardArt(ref trialMemo,"TrialMemo");
            memo.raycastTarget=false;
            if(progress.trialNumberMatched){
                damagedStation=new TreatmentDamage(this);
                damagedStation.Restore(HasOrthoKey);
                orthoDrop.gameObject.SetActive(!HasOrthoKey);
            }
        }

        void FindTrialComputer(){
            if(level!=1||!trialMonitor||progress.trialNumberMatched)return;
            var from=player.transform.position+Vector3.up*1.32f;
            var to=trialMonitor.GetComponent<Renderer>().bounds.center;
            if((to-from).sqrMagnitude>2.05f*2.05f)return;
            if(Physics.Linecast(from,to,out var hit,1,QueryTriggerInteraction.Ignore)&&
               !hit.transform.IsChildOf(trialMonitor.parent))return;
            Offer(FocusKind.TrialComputer,trialMonitor);
        }

        void OpenTrialComputer(){
            if(progress.trialNumberMatched||trialComputerOpen||InSequence)return;
            player.StopLocomotion();
            trialMonitorGlint.SetActive(false);
            trialComputerOpen=true;
            trialDigits="";
            rejectedUntil=trialKeyUntil=0;
            selectedSubject=-1;
            reviewedSubjects=0;
            ponyeoListed=false;
            interferenceAt=float.PositiveInfinity;
            SetReview(ReviewStage.Chart);
            Resume(true);
        }

        void CloseTrialComputer(){
            trialComputerOpen=false;
            resumeFrame=Time.frameCount;
            Resume(false);
            if(selectedSubject<0){
                trialMonitorGlint.SetActive(true);
                return;
            }
            StartCoroutine(TrialDiscovery());
        }

        static Rect TrialRow(int index)=>new(80,153+index*76,285,76);
        static Rect TrialDigit(int index)=>new(792+index%3*104,274+index/3*65,94,55);
        static readonly Rect trialCancel=new(1102,43,78,36);

        // The PC pauses the world. Only count time spent actually looking at a chart.
        bool UpdateReview(Keyboard k,bool click){
            if(selectedSubject<0)return false;
            bool advance=ReviewElapsed>.18f&&(click||k.eKey.wasPressedThisFrame||
                k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame);
            switch(reviewStage){
                case ReviewStage.Familiar:
                    if(advance)SetReview(ReviewStage.Recalling);
                    return true;
                case ReviewStage.Recalling:
                    if(ReviewElapsed>=.7f)SetReview(ReviewStage.Flyer);
                    return true;
                case ReviewStage.Recognition:
                    if(advance)SetReview(ReviewStage.Chart);
                    return true;
                case ReviewStage.Flyer:
                    if(ReviewElapsed>=1.2f)SetReview(ReviewStage.Recognition);
                    return true;
                case ReviewStage.Interference:
                    if(ReviewElapsed>=secondSignalDrop)ponyeoListed=true;
                    if(ReviewElapsed>=interferenceDuration+nameSettleDuration)SetReview(ReviewStage.SignalReaction);
                    return true;
                case ReviewStage.SignalReaction:
                    if(advance)SetReview(ReviewStage.NameFound);
                    return true;
                case ReviewStage.NameFound:
                    if(advance)SetReview(ReviewStage.Chart);
                    return true;
                case ReviewStage.OpenRecord:
                    if(ReviewElapsed>=3f)SetReview(ReviewStage.Antibody);
                    return true;
                case ReviewStage.Antibody:
                    if(advance)SetReview(ReviewStage.OnlySubject);
                    return true;
                case ReviewStage.OnlySubject:
                    if(advance)SetReview(ReviewStage.Transfer);
                    return true;
                case ReviewStage.Transfer:
                    if(advance)SetReview(ReviewStage.HoldRecord);
                    return true;
                case ReviewStage.HoldRecord:
                    if(ReviewElapsed>=2f)CloseTrialComputer();
                    return true;
            }
            if(ponyeoListed)return false;
            if(!Reviewed(selectedSubject)&&ReviewElapsed>=.55f){
                reviewedSubjects|=1<<selectedSubject;
                if(trialSubjects[selectedSubject].photo==suhyeonPhoto){
                    SetReview(ReviewStage.Familiar);
                    return true;
                }
            }
            // Once the last chart is read, revisiting another row must not restart the wait.
            if(reviewedSubjects==(1<<PonyeoIndex)-1&&float.IsPositiveInfinity(interferenceAt))
                interferenceAt=reviewAt+2.5f;
            if(Time.unscaledTime>=interferenceAt){
                SetReview(ReviewStage.Interference);
                PlayTrialInterference();
                return true;
            }
            return false;
        }

        void UpdateTrialComputer(Keyboard k){
            if(recallStage!=RecallStage.None){UpdateTrialRecall(k);return;}
            bool click=Mouse.current?.leftButton.wasPressedThisFrame==true;
            if(UpdateReview(k,click))return;
            var cursor=PadPointer();
            if(selectedSubject<0){
                if(click&&trialCancel.Contains(cursor)){CloseTrialComputer();return;}
                char ch=ReadPadKey(k,TrialDigit);
                if(ch!=' ')PressTrialDigit(ch);
                return;
            }
            if(!click)return;
            for(int i=0;i<VisibleSubjects;i++){
                if(!TrialRow(i).Contains(cursor))continue;
                SelectTrialSubject(i);
                return;
            }
        }

        void PressTrialDigit(char ch){
            cues.PlayOneShot(padClick,.18f);
            trialKey=ch;
            trialKeyUntil=Time.unscaledTime+.11f;
            rejectedUntil=0;
            if(ch=='C')trialDigits="";
            else if(ch=='←'){
                if(trialDigits.Length>0)trialDigits=trialDigits[..^1];
            }else trialDigits+=ch;
            if(trialDigits.Length<ponyeoTrialNumber.Length)return;
            if(trialDigits==ponyeoTrialNumber)SelectTrialSubject(0);
            else{
                rejectedUntil=Time.unscaledTime+1.5f;
                cues.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerReject"),.16f);
            }
            trialDigits="";
        }

        void SelectTrialSubject(int index){
            if(selectedSubject==index||index>=VisibleSubjects)return;
            SetReview(ReviewStage.Chart);
            selectedSubject=index;
            cues.PlayOneShot(padClick,.13f);
            if(!ReadingPonyeo||Reviewed(index))return;
            reviewedSubjects|=1<<index;
            SetReview(ReviewStage.OpenRecord);
            if(progress.ponyeoRecordRead)return;
            progress.ponyeoRecordRead=true;
            MarkProgressChanged();
            FlushProgress();
        }
    }
}

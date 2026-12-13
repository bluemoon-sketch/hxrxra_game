using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed class ArrivalDialogue : MonoBehaviour {
        public Texture2D sheet;
        public Canvas canvas;
        public int Line {get;private set;}
        public bool Active => canvas&&canvas.gameObject.activeSelf;
        public bool BlocksInput => Active||Time.frameCount==finished;
        static readonly string[] lines={
            "으음, 명숙 종합병원...\n이 곳이 포녀가 이야기한 그 병원이 맞지?",
            "분위기는 굿이네.\n촬영 도구라도 사서 챙겨올 걸 그랬나?",
            "누가 알아? 이 호로라가 폐가 탐험 브이로그에\n재능이 있을지.",
            "아냐, 안돼. 지금은 그럴 생각할때가 아냐.\n포녀를 구해야만 해.",
            "준비는 됐고... 그럼 가보자!"
        };
        static readonly int[] faces={0,3,1,2,3};
        public enum Scene { Entrance, TurnBack, Ring, Call, MapPickup, BrokenHandle, LockedDoor, MensRoomFirst, MensRoomAfterWomens, Barricade, ClinicBlocked, ClinicRetry, StaffBadge, PatientReaction, InspectBoards, PryBoards, RustyExamKey, LabNotes, LabRetry, Sujin, MobileCall, GetReady, PackBar, DisplayOnly, PackCutters, PackCheese, PackTorch, PetMochi, Broadcast, PawnPickup, BadgeAfterSujin, PawnAfterBadge, WindowCrawler, ParkBadge }
        public Scene Current {get;private set;}
        const string Hero="호로라";
        // The first four expressions share a sheet. Additional portraits use a full texture.
        // Contempt는 남자 화장실 악취처럼 강한 혐오감이나 경멸을 드러내는 대사에만 사용한다.
        const int Contempt=4,Angry=5,Worried=6,Shy=7;
        const int CallerCalm=8,CallerSmile=9,CallerWorried=10,CallerSurprised=11;
        static readonly (string speaker,string text,int face)[] mobileCall={
            (Hero,"여보세요? 포녀야?",0),
            ("포녀","으...으응, 나야.... 포녀.",CallerWorried),
            (Hero,"무슨 일이야, 목소리가 왜그래? 어디 아파?",2),
            ("포녀","그런거 같아. 머리가.... 윽.",CallerWorried),
            (Hero,"잠깐, 너 괜찮은 거야? 혹시 119 불러줄까?",Worried),
            ("포녀","놀라지 말고 들어... 지금 이미 난 병원이야.",CallerCalm),
            ("포녀","지금 나, 납치됐어.",CallerWorried),
            (Hero,"나, 납치!!? 병원에 납치? 무슨 말이야, 그게!",2),
            ("포녀","그렇게 된 것 같아. 주변에 수술대가 보이고...\n약품이 든 선반이 보여.",CallerCalm),
            ("포녀","그리고 나 갇혀있어. 문이 열리지 않아.",CallerSurprised),
            (Hero,"어디야, 거기! 당장 갈게.",Angry),
            ("포녀","\"명숙 종합병원\". 여기서 찾은 서류에\n그렇게 적혀 있어.",CallerCalm),
            (Hero,"당장 출발할테니깐 숨어 있어.",Worried),
            ("포녀","조심해 여기, 폐병원 같아.",CallerWorried),
            ("포녀","모든 비품이나 장치가 낡아있고,\n바깥에도 사람의 발길이 닿은 흔적이 없어.",CallerCalm),
            ("포녀","창밖에도 나무랑 수풀만 보이고\n자동차 불빛 하나도 안보여.",CallerWorried),
            (Hero,"폐병원?! 무슨 일이 일어나고 있는거야, 대체...",2),
            (Hero,"나만 믿고 기다려. 몸 조심하고.",3)
        };
        static readonly (string speaker,string text,int face)[] getReady={
            (Hero,"내 소중한 친구, 포녀를?! 감히 누가...",Angry),
            (Hero,"딱 기다려, 내가 구해줄테니깐.",Angry),
            (Hero,"위험할 지도 모르니 준비물부터 챙겨볼까...",0)
        };
        static readonly (string speaker,string text,int face)[] packBar={
            (Hero,"이건 깨살 1호, 빠루야.",3),
            (Hero,"뜯거나 휘두르거나 박살내는 용도야.",0),
            (Hero,"빠루 다루는 능력은 공포겜 스트리머의\n기본 소양이거든.",1)
        };
        static readonly (string speaker,string text,int face)[] displayOnly={
            (Hero,"이건 깨살 2호, 정글도야.",3),
            (Hero,"폐가 탐험이랑은 어울리지 않아.",0),
            (Hero,"언젠가 필요한 날이 올지도?",1)
        };
        static readonly (string speaker,string text,int face)[] packCutters={
            (Hero,"이건 깨살 3호, 절단기야.",3),
            (Hero,"자물쇠든 쇠사슬이든 잘라 버리는 용도.",0),
            (Hero,"놀랍게도 공격 용으로 쓸 수도 있어.",1)
        };
        static readonly (string speaker,string text,int face)[] packTorch={
            (Hero,"손전등을 안 챙겨가서 벌 받는 자들을\n얼마나 봐온건지 감도 오지않아.",0),
            (Hero,"물론 공포 게임에서 말이야.",1)
        };
        static readonly (string speaker,string text,int face)[] broadcast={
            (Hero,"평소라면 방송으로 생활비를 벌어야겠지만...\n지금은 아냐.",0),
            (Hero,"친구 구출이 먼저라구!",3)
        };
        static readonly (string speaker,string text,int face)[] ring={
            (Hero,"마치 약속한 듯이 전화가 울리네?",0),
            (Hero,"익숙한 공겜 클리셰잖아... 창의력을 발휘해 줘.",1),
            (Hero,"...받아볼까?",0)
        };
        static readonly (string speaker,string text,int face)[] call={
            (Hero,"...여보세요?",0),
            ("???","호로라, 나야, 포녀.",2),
            (Hero,"포녀...? 너 어디야?",2),
            ("포녀","모르겠어, 좁은 방이고, 갇힌 것 같아.",CallerWorried),
            ("포녀","어두워서 아무것도 안보여.\n그리고, 주변에 이상한 소리가 들려...",CallerSurprised),
            (Hero,"괜찮은 거지?",2),
            ("포녀","응, 아마도...?",CallerWorried),
            ("포녀","저기, 나 구하러 와준거지? 고마워,\n이대로 평생 갇히는 줄 알았어...",CallerSmile),
            (Hero,"조금만 기다려, 내가 곧 갈게!",3)
        };
        static readonly (string speaker,string text,int face)[] barricade={
            (Hero,"쒯... 입구가 막혔잖아?",Angry),
            (Hero,"이 뭔 공포게임 같은 일이...",0),
            (Hero,"포녀, 제발 무사해줘!",2)
        };
        static readonly (string speaker,string text,int face)[] mapPickup={
            (Hero,"와 갓겜, 지도가 있어!",3),
            (Hero,"길치에게 지도 없는 탐험을 시키는 개발자가 있다?\n바하로 깨살이지.",1)
        };
        static readonly (string speaker,string text,int face)[] parkBadge={
            (Hero,"그... 편지에 있었던 박정호 맞지?",2),
            (Hero,"자금난 운운했던?",0),
            (Hero,"뭔가 밖의 그 괴물이랑 얼굴이 좀 닮았잖아...",Worried),
            (Hero,"찝찝하지만 일단 챙겨둬.",1)
        };
        static readonly (string speaker,string text,int face)[] staffBadge={
            (Hero,"김수진이라... 예쁜 간호사 언니네.",3),
            (Hero,"피가 묻어있어.",2),
            (Hero,"무슨 일이 있었던 걸까...",Worried)
        };
        static readonly (string speaker,string text,int face)[] badgeAfterSujin={
            staffBadge[0],
            (Hero,"잠깐... 아까 화장실에서 봤던 귀신 이름표가 분명?",0),
            (Hero,"세상에나. 이 언니 귀신이었던거야?",2),
            staffBadge[2]
        };
        static readonly (string speaker,string text,int face)[] labNotes={
            (Hero,"오우, 공포게임에서 봤던 내용이야.",3),
            (Hero,"녹을 제거할 수 있는 용액을 조제할 수 있겠어!",1),
            (Hero,"일일이 기억할 수 없을것 같으니깐 챙겨두자...",0)
        };
        static readonly (string speaker,string text,int face)[] labRetry={
            (Hero,"어음... 잘못된 것 같아",0),
            (Hero,"다시 해볼까?",2)
        };
        static readonly (string speaker,string text,int face)[] rustyExamKey={
            (Hero,"열쇠에 2라고 적혀 있어.",0),
            (Hero,"아마 이 진료실의 문들을 여는 열쇠인가봐",1),
            (Hero,"그런데, 녹이 슬어서 이대로 사용했다간...\n부러지고 말거야.",2),
            (Hero,"뭔가, 좋은 방법이 없을까?",2)
        };
        static readonly (string speaker,string text,int face)[] sujin={
            (Hero,"저기... 누구세요?",2),
            (Hero,"길을 좀 묻고싶은데, 괜찮으신가요...?",0)
        };
        static readonly (string speaker,string text,int face)[] pawnPickup={
            (Hero,"와씨, 간 떨어질 뻔 했네... 귀, 귀신이었지, 방금?",2),
            (Hero,"으음... 지금이라도 폰으로 촬영해?",0),
            (Hero,"이 정도면 내 숙명의 라이벌 '비스트 미스트'\n제치는 것도 가능하겠는데...",3),
            (Hero,"라고 할 뻔. 정신 차리고 포녀부터 구하러 가자.",1)
        };
        static readonly (string speaker,string text,int face)[] pawnAfterBadge={
            pawnPickup[0],
            (Hero,"귀신 이름표가 김수진이었지, 방금...?",0),
            (Hero,"혹시 아까 주운 사원증의 간호사 언니?",2),
            (Hero,"뭔가 있네, 이 병원. 뭔가 있어...",Worried)
        };
        static readonly (string speaker,string text,int face)[] mensRoomFirst={
            (Hero,"아니, 습관처럼 남자 화장실 들어온거 아니냐구요?",2),
            (Hero,"그냥 가까운데부터 온거 거든요?",Angry),
            (Hero,"그런데 나, 누구한테 말하고 있는거지?",0)
        };
        static readonly (string speaker,string text,int face)[] lockedDoor={
            (Hero,"어딘가 열쇠가 있을까?",0),
            (Hero,"잠겨 있네.",1),
            (Hero,"열리지 않아.",2),
            (Hero,"쒯... 잠겼어.",2),
            (Hero,"왜 안열리지?",0)
        };
        static readonly string[] mochiLines={
            "우리 모찌 넘 귀여웡~",
            "모찌야, 집 잘지켜야 해. 알겠지?",
            "후헤헤 모찌 뱃짤 만지고 싶어",
            "모찌야 야옹 해봐"
        };
        int lastLockedLine=-1,lastMochiLine=-1;
        static int PickLine(int count,int previous){
            int pick=Random.Range(0,count-(previous>=0?1:0));
            return previous>=0&&pick>=previous?pick+1:pick;
        }
        public Text speaker;
        static readonly Color Rose=new Color(1,.58f,.68f);
        static readonly Color Sky=new Color(.56f,.86f,1);
        static readonly Color RoseRule=new Color(.88f,.73f,.82f,.52f);
        static readonly Color Muted=new Color(.71f,.76f,.83f);
        Font font;
        RectTransform basePanel;
        [SerializeField] Text dialogue,prompt;
        [SerializeField] RawImage portrait;
        Material sheetMaterial;
        [SerializeField] CanvasGroup group;
        float began;
        int finished=-1;
        HororaPlayer hero;
        SkinnedMeshRenderer faceBody;
        Material originalFace,dialogueFace;
        Vector4 startMood,targetMood,currentMood;
        float moodStart;

        // Brow tilt, lid lift, mouth opening, lip curvature. Listening reactions
        // belong to Horora even when Ponyeo's portrait is on the dialogue panel.
        Vector4 Reaction(bool speaking,int cell){
            var worried=new Vector4(.84f,-.12f,.05f,.91f);
            var startled=new Vector4(.36f,1,.66f,.22f);
            var determined=new Vector4(-.87f,-.29f,.01f,.58f);
            if(Current==Scene.MobileCall){
                return Line switch{
                    0=>new Vector4(.04f,0,.18f,-.2f),
                    1 or 3 or 5 or 8 or 13 or 14 or 15=>worried,
                    2 or 4=>new Vector4(.87f,.13f,.35f,.66f),
                    6 or 16=>startled,
                    7=>new Vector4(.45f,1,.95f,.21f),
                    9=>new Vector4(.75f,.48f,.24f,.68f),
                    10=>new Vector4(-1,-.33f,.89f,.59f),
                    11 or 17=>determined,
                    12=>new Vector4(-.51f,.07f,.39f,.48f),
                    _=>worried
                };
            }
            if(Current==Scene.Call){
                if(Line==1)return startled;
                if(Line==8)return determined;
                if(Line==2||Line==5)return new Vector4(.87f,.13f,.35f,.66f);
            }
            if(Current==Scene.GetReady&&Line==1)return determined;
            if(Current==Scene.Broadcast&&Line==1)return determined;
            if(!speaking)return cell==CallerSmile?determined:worried;
            return cell switch{
                Angry=>new Vector4(-1,-.33f,.84f,.57f),
                Contempt=>new Vector4(-.68f,-.79f,.08f,.93f),
                Worried=>worried,
                Shy=>new Vector4(.63f,-.37f,.04f,-.4f),
                2 when Current is Scene.PatientReaction or Scene.PawnPickup or Scene.PawnAfterBadge or Scene.BadgeAfterSujin=>startled,
                2=>new Vector4(.76f,.12f,.24f,.67f),
                3=>new Vector4(.12f,-.1f,.42f,-1),
                1=>determined,
                _=>new Vector4(.22f,0,.06f,.15f)
            };
        }
        void SetReaction(Vector4 mood){
            if(!faceBody){
                foreach(var skin in hero.visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if(skin.name=="Twins_Body"){faceBody=skin;break;}
            }
            if(!faceBody)return;
            if(!originalFace){
                var slots=faceBody.sharedMaterials;
                if(slots.Length<2||!slots[1])return;
                if(!dialogueFace){
                    var shader=Resources.Load<Shader>("DialogueFace");
                    if(!shader||!shader.isSupported)return;
                    dialogueFace=new Material(shader);
                }
                originalFace=slots[1];
                dialogueFace.mainTexture=originalFace.mainTexture;
                slots[1]=dialogueFace;
                faceBody.sharedMaterials=slots;
                currentMood=mood;
            }
            startMood=currentMood;
            targetMood=mood;
            moodStart=Time.unscaledTime;
            PoseFace();
        }
        void PoseFace(){
            if(!originalFace)return;
            float elapsed=Time.unscaledTime-moodStart;
            currentMood=Vector4.Lerp(startMood,targetMood,Mathf.SmoothStep(0,1,elapsed/.14f));
            // Hold the initial gasp, then let the jaw settle while waiting for input.
            if(targetMood.z>.5f){
                float settle=Mathf.SmoothStep(0,1,(elapsed-.45f)/.7f);
                currentMood.z=Mathf.Lerp(currentMood.z,targetMood.y>0?.28f:.08f,settle);
            }
            dialogueFace.SetVector("_Mood",currentMood);
            dialogueFace.SetVector("_BrowAxis",hero.transform.up+hero.transform.forward*.38f);
        }
        void RestoreFace(){
            if(faceBody&&originalFace){
                var slots=faceBody.sharedMaterials;
                if(slots.Length>1&&slots[1]==dialogueFace){slots[1]=originalFace;faceBody.sharedMaterials=slots;}
            }
            originalFace=null;
        }

        public void Begin(HororaPlayer player,Scene scene=Scene.Entrance){
            player.StopLocomotion();
            Current=scene;
            if(scene==Scene.LockedDoor)lastLockedLine=PickLine(lockedDoor.Length,lastLockedLine);
            if(scene==Scene.PetMochi)lastMochiLine=PickLine(mochiLines.Length,lastMochiLine);
            hero=player;began=Time.unscaledTime;
            // Dialogue freezes the gameplay camera, including any previous wall fade.
            hero.SetPlayerVisible(true);
            if(scene is Scene.Entrance or Scene.TurnBack)hero.flashlight.enabled=false;
            if(!font)font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Noto Sans CJK KR","Apple SD Gothic Neo","Arial"},36);
            foreach(var caption in canvas.GetComponentsInChildren<Text>(true))caption.font=font;
            Line=0;canvas.gameObject.SetActive(true);
            Display();Frame(false);
        }
#if UNITY_EDITOR
        T Widget<T>(string label,RectTransform parent,float x,float y,float w,float h) where T:Graphic{
            var o=new GameObject(label,typeof(RectTransform));
            var rect=(RectTransform)o.transform;
            rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;
            rect.sizeDelta=new Vector2(w,h);rect.anchoredPosition=new Vector2(x,y);
            var item=o.AddComponent<T>();item.raycastTarget=false;return item;
        }
        Image Bar(float x,float y,float w,float h,Color color,float angle=0){
            var bar=Widget<Image>("Rule",basePanel,x,y,w,h);bar.color=color;
            bar.rectTransform.localRotation=Quaternion.Euler(0,0,angle);return bar;
        }
        Text Label(string value,float x,float y,float w,float h,int size,Color color,bool bold=false){
            var field=Widget<Text>("Caption",basePanel,x,y,w,h);
            field.font=font;field.fontSize=size;field.color=color;field.text=value;
            field.alignment=TextAnchor.MiddleLeft;field.lineSpacing=1.21f;
            field.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            field.horizontalOverflow=HorizontalWrapMode.Overflow;field.verticalOverflow=VerticalWrapMode.Overflow;
            return field;
        }
        public void BakePanel(Texture2D shade){
            var root=new GameObject("Arrival",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
            root.transform.SetParent(transform,false);group=root.GetComponent<CanvasGroup>();
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=15;
            var scaler=root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var scrim=Widget<RawImage>("Night",root.GetComponent<RectTransform>(),0,0,0,540);
            scrim.rectTransform.anchorMax=Vector2.right;
            scrim.texture=shade;
            basePanel=new GameObject("Dialogue",typeof(RectTransform)).GetComponent<RectTransform>();
            basePanel.SetParent(root.transform,false);
            basePanel.anchorMin=basePanel.anchorMax=new Vector2(.5f,0);basePanel.pivot=new Vector2(.5f,0);
            basePanel.sizeDelta=new Vector2(1600,540);basePanel.anchoredPosition=Vector2.zero;
            portrait=Widget<RawImage>("Horora",basePanel,58,0,478,478);portrait.texture=sheet;
            speaker=Label(Hero,554,224,175,65,36,Rose,true);
            Bar(556,217,85,2,Rose);
            Bar(641,217,16,2,Rose,32);Bar(655,225,16,2,Rose,-68);
            Bar(661,210,28,2,Rose,67);Bar(672,236,22,2,Rose,-63);
            Bar(682,217,807,1,RoseRule);
            dialogue=Label("",553,81,965,120,34,Color.white);
            prompt=Label("",1250,35,240,42,19,Muted);prompt.alignment=TextAnchor.MiddleRight;
            Bar(1504,57,10,2,Rose,-40);Bar(1512,51,10,2,Rose,40);
            root.SetActive(false);
        }
#endif
        int Count=>Current switch{
            Scene.MobileCall=>mobileCall.Length,
            Scene.GetReady=>getReady.Length,
            Scene.PackBar=>packBar.Length,
            Scene.DisplayOnly=>displayOnly.Length,
            Scene.PackCutters=>packCutters.Length,
            Scene.PackTorch=>packTorch.Length,
            Scene.Broadcast=>broadcast.Length,
            Scene.PackCheese or Scene.PetMochi=>1,
            Scene.Sujin=>sujin.Length,
            Scene.PawnPickup=>pawnPickup.Length,
            Scene.PawnAfterBadge=>pawnAfterBadge.Length,
            Scene.BadgeAfterSujin=>badgeAfterSujin.Length,
            Scene.StaffBadge=>staffBadge.Length,
            Scene.WindowCrawler=>1,
            Scene.ParkBadge=>parkBadge.Length,
            Scene.RustyExamKey=>rustyExamKey.Length,
            Scene.LabNotes=>labNotes.Length,
            Scene.LabRetry=>labRetry.Length,
            Scene.InspectBoards or Scene.PryBoards=>1,
            Scene.ClinicBlocked or Scene.ClinicRetry or Scene.PatientReaction=>1,
            Scene.TurnBack or Scene.BrokenHandle or Scene.LockedDoor=>1,Scene.Ring=>ring.Length,Scene.Call=>call.Length,
            Scene.Barricade=>barricade.Length,Scene.MapPickup=>mapPickup.Length,Scene.MensRoomFirst=>mensRoomFirst.Length,
            Scene.MensRoomAfterWomens=>1,_=>lines.Length
        };
        void SetSpeakerColors(bool horora){
            var accent=horora?Rose:Sky;
            speaker.color=accent;
            // Read the live panel on each line. Unity can restore a cached array as empty on reload.
            var panel=speaker.transform.parent;
            var divider=horora?RoseRule:new Color(Sky.r,Sky.g,Sky.b,RoseRule.a);
            for(int i=0;i<panel.childCount;i++){
                var child=panel.GetChild(i);
                if(!child.TryGetComponent<Image>(out var rule)||rule.name!="Rule")continue;
                rule.color=rule.color.a<1f?divider:accent;
            }
        }
        void Display(){
            var (name,text,cell)=Current switch{
                Scene.MobileCall=>mobileCall[Line],
                Scene.GetReady=>getReady[Line],
                Scene.PackBar=>packBar[Line],
                Scene.DisplayOnly=>displayOnly[Line],
                Scene.PackCutters=>packCutters[Line],
                Scene.PackTorch=>packTorch[Line],
                Scene.Broadcast=>broadcast[Line],
                Scene.PackCheese=>(Hero,"치즈 없인 살아갈 수 없는 몸이라구. 잔뜩 챙기자!",3),
                Scene.PetMochi=>(Hero,mochiLines[lastMochiLine],3),
                Scene.Sujin=>sujin[Line],
                Scene.PawnPickup=>pawnPickup[Line],
                Scene.PawnAfterBadge=>pawnAfterBadge[Line],
                Scene.BadgeAfterSujin=>badgeAfterSujin[Line],
                Scene.Ring=>ring[Line],
                Scene.Call=>call[Line],
                Scene.Barricade=>barricade[Line],
                Scene.MapPickup=>mapPickup[Line],
                Scene.StaffBadge=>staffBadge[Line],
                Scene.WindowCrawler=>(Hero,"아까 그자식아냐!",Angry),
                Scene.ParkBadge=>parkBadge[Line],
                Scene.RustyExamKey=>rustyExamKey[Line],
                Scene.LabNotes=>labNotes[Line],
                Scene.LabRetry=>labRetry[Line],
                Scene.InspectBoards=>(Hero,"드디어 빠루의 위대함을 보여줄 때야.",1),
                Scene.PryBoards=>(Hero,"빠루로 빠루게!!",3),
                Scene.MensRoomFirst=>mensRoomFirst[Line],
                Scene.MensRoomAfterWomens=>(Hero,"으, 냄새... 남자들이란",Contempt),
                Scene.BrokenHandle=>(Hero,"손잡이가 완전히 망가졌나봐, 열리지 않아",2),
                Scene.ClinicBlocked=>(Hero,"끙... 뭔가 막고있는 것 같아.",2),
                Scene.ClinicRetry=>(Hero,"막혀 있어서 열리지 않아.",2),
                Scene.PatientReaction=>(Hero,"뭐야, 저 사람... 미쳤나봐...!!",2),
                Scene.LockedDoor=>lockedDoor[lastLockedLine],
                Scene.TurnBack=>(Hero,"지금은 돌아갈 때가 아니야",2),
                _=>(Hero,lines[Line],faces[Line])
            };
            speaker.text=name;
            SetReaction(Reaction(name==Hero,cell));
            SetSpeakerColors(name==Hero);
            portrait.enabled=name==Hero||name=="포녀";
            var expression=cell switch{
                CallerCalm=>Resources.Load<Texture2D>("Flashback/PonyeoCall"),
                CallerSmile=>Resources.Load<Texture2D>("Flashback/PonyeoSmile"),
                CallerWorried=>Resources.Load<Texture2D>("Flashback/PonyeoWorried"),
                CallerSurprised=>Resources.Load<Texture2D>("Flashback/PonyeoSurprised"),
                Contempt=>Resources.Load<Texture2D>("HororaFrown"),
                Angry=>Resources.Load<Texture2D>("HororaAngry"),
                Worried=>Resources.Load<Texture2D>("HororaWorried"),
                Shy=>Resources.Load<Texture2D>("HororaShy"),
                _=>null
            };
            // The portrait shader samples four cells. Standalone portraits use the regular UI shader.
            if(!sheetMaterial)sheetMaterial=portrait.material;
            portrait.material=expression?null:sheetMaterial;
            portrait.texture=expression?expression:sheet;
            portrait.uvRect=expression?new Rect(0,0,1,1):new Rect(cell%2*.5f+.002f,cell<2?.506f:.006f,.496f,.492f);
            dialogue.text=text;
            prompt.text="E";
        }
        public void Next(){
            if(!Active)return;
            if(++Line<Count){Display();return;}
            finished=Time.frameCount;canvas.gameObject.SetActive(false);
            // The camera stays on Horora as she hangs up, then GetReady follows.
            if(Current!=Scene.MobileCall)RestoreFace();
            if(Current==Scene.TurnBack)hero.flashlight.enabled=hero.lightOn;
        }
        public void Frame(bool input=true){
            if(!Active)return;
            PoseFace();
            float time=Time.unscaledTime-began;
            group.alpha=Mathf.SmoothStep(0,1,time/.36f);
            if(Current==Scene.Entrance){
                var stand=hero.transform.position;
                var eye=stand+new Vector3(.44f,1.44f,Mathf.Lerp(-3.05f,-2.7f,Mathf.SmoothStep(0,1,time/18)));
                hero.view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(stand.x*.65f,1.47f,-.7f)-eye));
            }
            var k=Keyboard.current;var m=Mouse.current;
            if(!input||time<=.36f)return;
            bool advance=k!=null&&(k.eKey.wasPressedThisFrame||hero.tour.Down(Key.E)||
                k.spaceKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame);
            if(advance||m!=null&&m.leftButton.wasPressedThisFrame)Next();
        }
        void OnDestroy(){
            RestoreFace();
            if(dialogueFace)Destroy(dialogueFace);
            if(font)Destroy(font);
        }
    }
}

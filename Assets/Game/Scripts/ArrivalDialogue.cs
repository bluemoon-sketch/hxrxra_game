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
            "으음, 명숙 종합병원...\n이곳이 포녀가 이야기한 그 병원이 맞지?",
            "분위기는 굿이네.\n촬영 도구라도 사서 챙겨올 걸 그랬나?",
            "누가 알아? 이 호로라가 폐가 탐험 브이로그에\n재능이 있을지.",
            "아냐, 안 돼. 지금은 그런 생각 할 때가 아냐.\n포녀를 구해야만 해.",
            "준비는 됐고... 그럼 가보자!"
        };
        static readonly int[] faces={Curious,Smile,Smile,Serious,Serious};
        public enum Scene { Entrance, TurnBack, Ring, Call, MapPickup, BrokenHandle, LockedDoor, MensRoomFirst, MensRoomAfterWomens, Barricade, ClinicBlocked, ClinicRetry, StaffBadge, PatientReaction, InspectBoards, PryBoards, RustyExamKey, LabNotes, LabRetry, Sujin, MobileCall, GetReady, PackBar, DisplayOnly, PackCutters, PackCheese, PackTorch, PetMochi, Broadcast, PawnPickup, BadgeAfterSujin, PawnAfterBadge, WindowCrawler, ParkBadge, Matron, WindowFall, ReaderOffline, FuseTrip, WardenEscape, CallContinued, GuardSchedule, ReaderBeforeGuardKeys, LinenCheese, MatronEscape, InspectFuseLock, CutFuseLock, BothFuses,
            DutyLog, PharmacyShapes, PharmacyAfterBadge, PharmacyAfterKeypad, SpiderPush, SpiderChallenge, PowerRestored, StairCollapse, KnightPickup, TrialRecruitment, MissingSuhyeon, NeuroDark, NeuroUnease, NeuroLeave, NeuroLocked, NeuroHint, NeuroSpider, OxygenDefeated, CrawlerEscaped, ScopeReset, Luminol, WatcherChallenge, WatcherStone, WatcherBravado, WatcherStartled, WatcherDoubt, InspectChain, FilmChallenge, Crescent, MarkDoors, ScopeBarricade,
            MusicBox, ChildEscaped, FlowerGame, Mannequins, LeeDraft, MedicineFigures, LandingBeds, Elevator, WatcherGlance, RoomOrder,
            FlowerFarewell, WalletMemory, WalletFound, TraitorHint, TraitorRooms, ScapegoatHint, ScapegoatRooms, LeaveCT,
            LungKnocks, LungVictory, ClearIVHall, LungFlirt, LungDrips, LungThreat, BloodSample, TrialPlot,
            TrialVow, TrialBang, TreatmentSealed, FigureTorchHint, FigureTorchReminder, PlanRoute,
            ClearDressing, LeaveDressing, DressingStartle,
            OrthoArrival, OrthoHurry, SilkProtest, SuhyeonFlyer, SuhyeonCry, SuhyeonRage, SuhyeonResolve, SilkDuel, LandingReply, SuhyeonTalk,
            BrokenTheatrePad }
        // 한 감정으로 이어지는 독백은 표정을 한 번만 정한다.
        static (string speaker,string text,int face)[] HororaLines(int face,params string[] texts)
            =>System.Array.ConvertAll(texts,text=>(Hero,text,face));

        static readonly (string speaker,string text,int face)[] roomOrder=HororaLines(Serious,
            "서형철...? 저기 복도에 있는 미친 의사잖아...!",
            "실험체라니 무슨 소릴까...",
            "내시경실 출입문 비번에 대한 힌트가 적혀 있는 것 같아.");
        static readonly (string speaker,string text,int face)[] filmChallenge=HororaLines(Angry,
            "야, 너! 신경과에서 놀래켰던 벌레괴물녀잖아!\n줄여서 벌괴녀!",
            "머리 딱 대, 아주 매콤할 거야!");
        static readonly (string speaker,string text,int face)[] watcherStone=HororaLines(Curious,
            "아라라... 돌덩이를 때린 것 같아.",
            "그냥 무시하고 가면 되는 걸까? 움직이지도 않잖아.");
        static readonly (string speaker,string text,int face)[] watcherGlance=HororaLines(Worried,
            ".......",
            "기분 탓인가? 움직인 것 같은데...");
        static readonly (string speaker,string text,int face)[] watcherBravado=HororaLines(Smile,
            "에이, 우는 천사잖아. 질릴 만큼 본 패턴.",
            "하나도 안 무섭다구!");
        static readonly (string speaker,string text,int face)[] neuroDark=HororaLines(Serious,
            "손전등이 왜 꺼진거람?",
            "일단 손전등을 다시 켜자.");
        static readonly (string speaker,string text,int face)[] neuroLocked=HororaLines(Serious,
            "아니, 안 열리잖아.\n역시 이런 전개구나.",
            "그래서, 내가 뭘 해야 할까?");
        static readonly (string speaker,string text,int face)[] neuroHint=HororaLines(Serious,
            "원래대로 돌려놓으라구?\n그러고 보니 방 안 물건들 위치가 달라진 것 같기도...",
            "저기, 이 물건들, 원래 위치 기억나...?",
            "혹시 손전등을 다시 껐다 켜면 어떻게 될까?");
        static readonly (string speaker,string text,int face)[] scopeReset=HororaLines(Serious,
            "그냥 부숴 버릴까...",
            "아냐아냐, 비밀번호를 찾아보자.");
        static readonly (string speaker,string text,int face)[] missingSuhyeon=HororaLines(Worried,
            "실종자라니... 역시 이 병원, 뭔가 있어.",
            "포녀가 걱정돼. 제발 무사해 줘...");
        static readonly (string speaker,string text,int face)[] leeDraft={
            (Hero,"변이...? 게다가 미성년자도 있어?",Worried),
            (Hero,"그리고, 또 남궁후 이사장이라는 사람이야.",Worried),
            (Hero,"이 사람들, 병원에서 무슨 짓을 벌인 거야, 대체!",Angry)
        };
        static readonly (string speaker,string text,int face)[] trialRecruitment={
            (Hero,"임상시험 사례비를 480만 원이나?",Curious),
            (Hero,"너무 수상하잖아.",Serious),
            (Hero,"아까 불법 임상시험 글을 읽어서 그런가?",Serious)
        };
        static readonly (string speaker,string text,int face)[] landingBeds=HororaLines(Worried,
            "저기요, 선생님들...?\n무섭습니다?",
            "다들 고정되신 거죠?\n못 움직이시는 거 맞죠?",
            "지나갑니다...?\n혹시 지도 갖고 계신 분?");
        static readonly (string speaker,string text,int face)[] landingReply=HororaLines(Angry,
            "겠냐에요.",
            "없으면 없지 왜 화를 내구 난리야!",
            "직접 찾을 수밖에 없겠네.");
        static readonly (string speaker,string text,int face)[] stairCollapse={
            (Hero,"막혔네... 한 번에 보내주는 꼴을 못 봤어.",Serious),
            (Hero,"일단 2층부터 돌아봐야 할까나?",Serious),
            (Hero,"잠깐...",Curious)
        };
        static readonly (string speaker,string text,int face)[] dutyLog={
            (Hero,"맨날 굳이 비번을 왜 바꾸는 거야, 갑자기...",Serious),
            (Hero,"요즘 공포겜은 항상 비번을 바꿔가지구...\n투덜투덜...",Serious)
        };
        static readonly (string speaker,string text,int face)[] pharmacyShapes={
            (Hero,"도형들이야. 이게 무슨 의미일까...??",Curious),
            (Hero,"필요할지 모르니 챙겨둘게.",Curious)
        };
        static readonly (string speaker,string text,int face)[] pharmacyAfterBadge={
            pharmacyShapes[0],
            (Hero,"지금 여기서 얻을 수 있는 건\n이 단서가 전부인 것 같아.",Curious),
            (Hero,"이제 전기실에 가보자.",Serious)
        };
        static readonly (string speaker,string text,int face)[] pharmacyAfterKeypad={
            (Hero,"전기실 입구에서 봤던 도형들이야.\n이게 입력 순서인 것 같은데.",Curious),
            (Hero,"역시 나... 조금 천재일지도?",Smile)
        };
        static readonly (string speaker,string text,int face)[] linenCheese=HororaLines(Smile,
            "아니, 이런 곳에 왜 치즈가...?",
            "세상에 나쁜 치즈는 없다! 라는 프로그램도 있잖아?\n챙겨, 챙겨.");
        static readonly (string speaker,string text,int face)[] luminolLines=HororaLines(Curious,
            "뭔가 암호 같은 게 적혀 있어.",
            "일단 사진 찍어두자. 찰칵~!");
        static readonly (string speaker,string text,int face)[] markDoors=HororaLines(Serious,
            "그러고 보니, 지나왔던 방들의 문에도\n문양이 그려져 있었던 것 같아.",
            "지도에 표시해두자!");
        static readonly (string speaker,string text,int face)[] guardSchedule={
            (Hero,"불안하게 퓨즈 이야기가 있네.",Serious),
            (Hero,"나중에 또 오기 귀찮으니 찍어두자.",Serious)
        };
        static readonly (string speaker,string text,int face)[] wardenEscape={
            (Hero,"와나 깜짝이야... 무섭습니다.",Worried),
            (Hero,"문 앞에서 기다리고 있는 건 반칙이라구.",Worried),
            (Hero,"일단 괴물이 튀었으니깐\n전원 스위치를 가동해볼까...",Serious)
        };
        static readonly (string speaker,string text,int face)[] readerBeforeGuardKeys={
            (Hero,"어라? 삑 소리조차 안 나네?",Curious),
            (Hero,"이런 건 보통 관리실에 연락하면 되는데...",Curious),
            (Hero,"...네, 호로라가 직접\n관리실 방문하러 가보겠습니다.",Serious)
        };
        static readonly (string speaker,string text,int face)[] readerOffline={
            (Hero,"사원증으로 통과하는 문 같아.\n그런데 전기가 들어오지 않나 봐.",Serious),
            (Hero,"지도에 전기실이 있었던 것 같은데.",Serious)
        };
        static readonly (string speaker,string text,int face)[] bothFuses=HororaLines(Smile,
            "드디어 두 번째 퓨즈 획득!",
            "이제 전기실 퓨즈 박스에 이 퓨즈들을 꽂으면\n비상계단 문을 열 수 있을 거야, 응!");
        static readonly (string speaker,string text,int face)[] fuseTrip={
            (Hero,"또야... 퓨즈가 필요해.",Serious),
            (Hero,"줄여서 또즈.",Serious)
        };
        static readonly (string speaker,string text,int face)[] loungeThoughts={
            (Hero,"저 괴물, 앞을 보지 못하나 봐.",Worried),
            (Hero,"다른 공포 게임에서 했던 것처럼 몰래 움직인다면...",Worried)
        };
        static readonly (string speaker,string text,int face)[] loungeEscape=HororaLines(Worried,
            "이 괴물, 전혀 공격이 통하지 않아!",
            "일단 도망쳐서 숨어야겠어.");
        public Scene Current {get;private set;}
        internal bool TimedByLounge=>Current is Scene.Matron or Scene.MatronEscape;
        bool Timed=>TimedByLounge||Current is Scene.SpiderPush or Scene.SpiderChallenge or Scene.PryBoards
            or Scene.LungDrips or Scene.LungThreat;
        const string Hero="호로라";
        internal const string SpiderWoman="거미 형체의 여성";
        // All eight expressions share Horora's fixed portrait.
        // Keep the same face across a thought. Change it when Horora's reaction shifts.
        internal const int Curious=0,Serious=2,Smile=3,Worried=6;
        // Contempt는 남자 화장실 악취처럼 강한 혐오감이나 경멸을 드러내는 대사에만 사용한다.
        internal const int Laugh=1;
        const int Contempt=4,Shy=7;
        internal const int Angry=5;
        const int CallerCalm=8,CallerSmile=9,CallerWorried=10,CallerSurprised=11,SpiderPain=12;
        static readonly (string speaker,string text,int face) operatingTable=
            ("포녀","그렇게 된 것 같아. 주변에 수술대가 보이고...\n약품이 든 선반이 보여.",CallerCalm);
        static readonly (string speaker,string text,int face)[] walletFound={
            (Hero,"포녀가 여기에 있었나 봐.",Serious),
            (Hero,"여긴 2층인데... 여기 있다가 3층으로 끌려간 걸까...?",Worried),
            (Hero,"일단 챙겨 가자.",Serious)
        };
        static readonly (string speaker,string text,int face)[] mobileCall={
            (Hero,"여보세요? 포녀야?",Curious),
            ("포녀","으...으응, 나야.... 포녀.",CallerWorried),
            (Hero,"무슨 일이야, 목소리가 왜 그래? 어디 아파?",Serious),
            ("포녀","그런 거 같아. 머리가... 윽.",CallerWorried),
            (Hero,"잠깐, 너 괜찮은 거야? 혹시 119 불러줄까?",Serious),
            ("포녀","놀라지 말고 들어... 지금 이미 난 병원이야.",CallerCalm),
            ("포녀","지금 나, 납치됐어.",CallerWorried),
            (Hero,"나, 납치!!? 병원에 납치? 무슨 말이야, 그게!",Worried),
            operatingTable,
            ("포녀","그리고 나 갇혀 있어. 문이 열리지 않아.",CallerSurprised),
            (Hero,"어디야, 거기! 당장 갈게.",Worried),
            ("포녀","\"명숙 종합병원\". 여기서 찾은 서류에\n그렇게 적혀 있어.",CallerCalm),
            (Hero,"당장 출발할 테니깐 숨어 있어.",Worried),
            ("포녀","네가 있어서 다행이야... 고마워, 호로라.",CallerSmile),
            ("포녀","그런데, 조심해. 여기 폐병원 같아.",CallerWorried),
            ("포녀","비품이며 장비며 전부 낡아 있고,\n바깥에도 사람이 다녀간 흔적이 없어.",CallerCalm),
            ("포녀","창밖에도 나무랑 수풀만 보이고\n불빛조차 하나도 안 보여.",CallerWorried),
            (Hero,"폐병원이라구? 포녀, 너 도대체 무슨 일에 엮인 거야...",Worried),
            (Hero,"너무 걱정하지 말고, 나만 믿고 기다려.\n곧 갈 테니깐!",Smile)
        };
        static readonly (string speaker,string text,int face)[] getReady={
            (Hero,"내 소중한 친구, 포녀를?! 감히 누가...",Angry),
            (Hero,"딱 기다려, 내가 구해줄테니깐.",Angry),
            (Hero,"그나저나 폐병원이라니.\n준비물부터 챙겨야겠어.",Serious)
        };
        static readonly (string speaker,string text,int face)[] packBar={
            (Hero,"이건 깨살 1호, 빠루야.",Smile),
            (Hero,"뜯거나 휘두르거나 박살내는 용도야.",Smile),
            (Hero,"빠루 다루는 능력은 공포겜 스트리머의\n기본 소양이거든.",Smile)
        };
        static readonly (string speaker,string text,int face)[] displayOnly={
            (Hero,"이건 깨살 2호, 정글도야.",Curious),
            (Hero,"폐가 탐험이랑은 어울리지 않아.",Curious),
            (Hero,"언젠가 필요한 날이 올지도?",Curious)
        };
        static readonly (string speaker,string text,int face)[] packCutters={
            (Hero,"이건 깨살 3호, 절단기야.",Smile),
            (Hero,"자물쇠든 쇠사슬이든 잘라 버리는 용도.",Smile),
            (Hero,"놀랍게도 공격 용으로 쓸 수도 있어.",Smile)
        };
        static readonly (string speaker,string text,int face)[] packTorch={
            (Hero,"손전등을 안 챙겨 가서 벌받는 사람을\n얼마나 많이 봤는지 몰라.",Smile),
            (Hero,"물론 공포 게임에서 말이야.",Smile)
        };
        static readonly (string speaker,string text,int face)[] broadcast={
            (Hero,"평소라면 방송으로 생활비를 벌어야겠지만...\n지금은 아냐.",Serious),
            (Hero,"친구 구출이 먼저라구!",Serious)
        };
        static readonly (string speaker,string text,int face)[] ring={
            (Hero,"마치 약속한 듯이 전화가 울리네?",Curious),
            (Hero,"뭐야, 익숙한 공겜 클리셰잖아? 좀 더 창의력을 발휘해 보라구.",Curious),
            (Hero,"...받아볼까?",Curious)
        };
        static readonly (string speaker,string text,int face)[] call={
            (Hero,"...여보세요?",Curious),
            ("???","호로라, 나야, 포녀.",2),
            (Hero,"너 포녀 맞아...? 지금 전화 어떻게 한 거야?",Serious),
            ("포녀","창밖에서 뭔가 엄청난 속도로\n로라카 같은 게 달려오는 걸 봤어.",CallerSurprised)
        };
        static readonly (string speaker,string text,int face)[] callContinued={
            ("포녀","그리고 병원으로 다가오는 네가 보였구.",CallerCalm),
            ("포녀","여기 내선 전화기가 있어서,\n어떻게든 되라는 심정으로 원무과에 걸었지...",CallerCalm),
            ("포녀","다행히 받았네.",CallerSmile),
            (Hero,"역시 내 친구야, 똑똑해.",Smile),
            ("포녀","칭찬할 때가 아냐... 나 완전히 감금됐다구.",CallerWorried),
            ("포녀","여기 창밖에서 본 높이로 봐선 3층인 것 같아.\n뛰어내릴 수도 없어.",CallerWorried),
            (Hero,"괜찮은 거지, 포녀...?",Worried),
            ("포녀","응, 아직은. 다친 데도 없어.",CallerCalm),
            (Hero,"다행이야. 곧 구하러 갈게.\n3층이라구 했지? 조금만 기다려.",Smile),
            ("포녀","고마워, 구해주러 와서.\n이대로 못 빠져나갈 줄...",CallerSmile),
            ("포녀","잠깐... 밖에서 무슨 소리가...! 끊을게!",CallerSurprised)
        };
        static readonly (string speaker,string text,int face)[] barricade={
            (Hero,"쒯... 입구가 막혔잖아?",Angry),
            (Hero,"이 뭔 공포 게임 같은 일이...",Angry),
            (Hero,"포녀, 제발 무사해 줘!",Worried)
        };
        static readonly (string speaker,string text,int face)[] mapPickup={
            (Hero,"와 갓겜, 지도가 있어!",Smile),
            (Hero,"길치에게 지도 없는 탐험을 시키는 개발자가 있다?\n바하로 깨살이지.",Smile),
            (Hero,"포녀는 3층이니깐, 일단 2층 입구가 목적지겠네.",Curious)
        };
        static readonly (string speaker,string text,int face)[] windowFall={
            (Hero,"난나나... 머리야!",Angry),
            (Hero,"도대체 왜 그러시는 거예요!",Angry),
            (Hero,"그런데 잠깐... 뒤에 뭔가가?",Curious)
        };
        static readonly (string speaker,string text,int face)[] parkBadge={
            (Hero,"그... 편지에 있었던 박정호 맞지?",Serious),
            (Hero,"자금난 운운했던?",Serious),
            (Hero,"뭔가 밖의 그 괴물이랑 얼굴이 좀 닮았잖아...",Worried),
            (Hero,"찝찝하지만 일단 챙겨둬.",Worried)
        };
        static readonly (string speaker,string text,int face)[] staffBadge={
            (Hero,"김수진이라... 예쁜 간호사 언니네.",Smile),
            (Hero,"피가 묻어있어.",Worried),
            (Hero,"무슨 일이 있었던 걸까...",Worried)
        };
        static readonly (string speaker,string text,int face)[] badgeAfterSujin={
            staffBadge[0],
            (Hero,"잠깐... 아까 화장실에서 봤던 귀신 이름표가 분명?",Worried),
            (Hero,"세상에나. 이 언니 귀신이었던 거야?",Worried),
            staffBadge[2]
        };
        static readonly (string speaker,string text,int face)[] labNotes={
            (Hero,"오우, 공포 게임에서 봤던 내용이야.",Smile),
            (Hero,"녹을 제거할 수 있는 용액을 조제할 수 있겠어!",Smile),
            (Hero,"일일이 기억할 수 없을 것 같으니깐 챙겨두자...",Smile)
        };
        static readonly (string speaker,string text,int face)[] labRetry={
            (Hero,"어음... 뭔가 잘못된 것 같아.",Serious),
            (Hero,"다시 해볼까?",Serious)
        };
        static readonly (string speaker,string text,int face)[] rustyExamKey={
            (Hero,"열쇠에 2라고 적혀 있어.",Curious),
            (Hero,"아마 이 진료실 문들을 여는 열쇠인가 봐.",Curious),
            (Hero,"그런데 녹이 슬어서 이대로 사용했다간...\n부러지고 말 거야.",Serious),
            (Hero,"뭔가, 좋은 방법이 없을까?",Serious)
        };
        static readonly (string speaker,string text,int face)[] sujin={
            (Hero,"저기... 누구세요?",Serious),
            (Hero,"길을 좀 묻고 싶은데, 괜찮으신가요...?",Serious)
        };
        static readonly (string speaker,string text,int face)[] pawnPickup={
            (Hero,"와씨, 간 떨어질 뻔했네... 귀, 귀신이었지, 방금?",Worried),
            (Hero,"으음... 지금이라도 폰으로 촬영해?",Smile),
            (Hero,"이 정도면 내 숙명의 라이벌 '비스트 미스트'\n제치는 것도 가능하겠는데...",Smile),
            (Hero,"라고 할 뻔. 정신 차리고 포녀부터 구하러 가자.",Serious)
        };
        static readonly (string speaker,string text,int face)[] pawnAfterBadge={
            pawnPickup[0],
            (Hero,"귀신 이름표가 김수진이었는데...",Serious),
            (Hero,"혹시 아까 주운 사원증의 간호사 언니?",Serious),
            (Hero,"뭔가 있네, 이 병원. 뭔가 있어...",Serious)
        };
        static readonly (string speaker,string text,int face)[] mensRoomFirst={
            (Hero,"아니, 습관처럼 남자 화장실에 들어온 거 아니냐구요?",Shy),
            (Hero,"그냥 가까운 데부터 온 거거든요?",Shy),
            (Hero,"그런데 나, 누구한테 말하고 있는 거지?",Curious)
        };
        static readonly (string speaker,string text,int face)[] lockedDoor={
            (Hero,"어딘가 열쇠가 있을까?",Serious),
            (Hero,"잠겨 있네.",Serious),
            (Hero,"열리지 않아.",Serious),
            (Hero,"쒯... 잠겼어.",Serious),
            (Hero,"왜 안 열리지?",Serious)
        };
        static readonly string[] mochiLines={
            "우리 모찌 넘 귀여웡~",
            "모찌야, 집 잘 지켜야 해. 알겠지?",
            "후헤헤 모찌 뱃짤 만지고 싶어",
            "모찌야 야옹 해봐"
        };
        static readonly string[] pryLines={"빠루로 빠루게!","하아압!","쏴앗!"};
        static readonly (string speaker,string text,int face)[] chainLines={
            (Hero,"절단기로 해결할 수 있을 것 같아.",Serious),
            (Hero,"절단기로 절단을 내볼까?",Smile),
            (Hero,"절단기가 나설 차례야!",Smile)
        };
        static readonly string[] suhyeonReplies={
            "고마워요, 응원할게요!",
            "여기서 기다릴게요.\n꼭 무사히 돌아오셔야 해요.",
            "가족들은 잘 지낼까..."
        };
        int lastSuhyeonReply=-1;
        int lastLockedLine=-1,lastMochiLine=-1,lastPryLine=-1,lastChainLine=-1;
        static int PickLine(int count,int previous){
            int pick=Random.Range(0,count-(previous>=0?1:0));
            return previous>=0&&pick>=previous?pick+1:pick;
        }
        public Text speaker;
        static readonly Color Rose=new Color(1,.58f,.68f);
        static readonly Color Sky=new Color(.56f,.86f,1);
        static readonly Color RoseRule=new Color(.88f,.73f,.82f,.52f);
        static readonly Color Muted=new Color(.71f,.76f,.83f);
        RectTransform basePanel;
        [SerializeField] Text dialogue,prompt;
        RawImage advanceKey;
        [SerializeField] RawImage portrait;
        Material sheetMaterial;
        [SerializeField] CanvasGroup group;
        float began;
        int finished=-1;
        int introducedToolLanguages;
        HororaPlayer hero;
        internal Text CreateExclamation(){
            var root=new GameObject("Lounge voice",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            root.transform.SetParent(transform,false);
            var overlay=root.GetComponent<Canvas>();
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder=16;
            var scale=root.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1600,900);
            var caption=new GameObject("Caption",typeof(RectTransform),typeof(Text),typeof(Shadow)).GetComponent<Text>();
            caption.transform.SetParent(root.transform,false);
            caption.rectTransform.anchorMin=caption.rectTransform.anchorMax=new Vector2(.5f,.14f);
            caption.rectTransform.sizeDelta=new Vector2(670,100);
            caption.rectTransform.anchoredPosition=Vector2.zero;
            caption.alignment=TextAnchor.MiddleCenter;
            caption.font=speaker.font;
            caption.fontSize=44;
            caption.fontStyle=FontStyle.Bold;
            caption.raycastTarget=false;
            caption.GetComponent<Shadow>().effectDistance=new Vector2(3,-3);
            return caption;
        }
        public void Begin(HororaPlayer player,Scene scene=Scene.Entrance){
            player.StopLocomotion();
            Current=scene;
            if(scene==Scene.PryBoards)lastPryLine=PickLine(pryLines.Length,lastPryLine);
            if(scene==Scene.InspectChain)lastChainLine=PickLine(chainLines.Length,lastChainLine);
            if(scene==Scene.LockedDoor)lastLockedLine=PickLine(lockedDoor.Length,lastLockedLine);
            if(scene==Scene.SuhyeonTalk)lastSuhyeonReply=(lastSuhyeonReply+1)%suhyeonReplies.Length;
            if(scene==Scene.PetMochi)lastMochiLine=PickLine(mochiLines.Length,lastMochiLine);
            hero=player;began=Time.unscaledTime;
            // Dialogue freezes the gameplay camera, including any previous wall fade.
            // The quiz blackout must keep the player layer hidden behind the dialogue.
            if(scene is not (Scene.FigureTorchHint or Scene.FigureTorchReminder))hero.SetPlayerVisible(true);
            if(scene is Scene.Entrance or Scene.TurnBack)hero.flashlight.enabled=false;
            foreach(var caption in canvas.GetComponentsInChildren<Text>(true))caption.font=DialogueFont;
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
            field.font=DialogueFont;field.fontSize=size;field.color=color;field.text=value;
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
            speaker=Label(Hero,554,224,935,65,36,Rose,true);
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
            Scene.LandingBeds=>landingBeds.Length,
            Scene.LandingReply=>landingReply.Length,
            Scene.StairCollapse=>stairCollapse.Length,
            Scene.KnightPickup or Scene.WalletMemory=>1,
            Scene.WalletFound=>walletFound.Length,
            Scene.DutyLog=>dutyLog.Length,
            Scene.TrialRecruitment=>trialRecruitment.Length,
            Scene.LeeDraft=>leeDraft.Length,
            Scene.MissingSuhyeon=>missingSuhyeon.Length,
            Scene.WatcherStartled or Scene.WatcherChallenge or Scene.WatcherDoubt=>1,
            Scene.ScopeBarricade or Scene.MusicBox or Scene.Elevator or Scene.FlowerFarewell=>2,
            Scene.ChildEscaped or Scene.FlowerGame or Scene.Mannequins or Scene.LeaveCT or Scene.LungKnocks or Scene.ClearIVHall=>1,
            Scene.LungVictory=>1,
            Scene.BloodSample or Scene.TrialPlot or Scene.TrialVow or Scene.PlanRoute=>2,
            Scene.TrialBang=>1,
            Scene.TreatmentSealed=>4,
            Scene.FigureTorchHint=>3,
            Scene.FigureTorchReminder=>1,
            Scene.ClearDressing or Scene.LeaveDressing or Scene.DressingStartle=>1,
            Scene.OrthoArrival or Scene.SilkProtest or Scene.SuhyeonTalk=>1,
            Scene.OrthoHurry or Scene.SuhyeonFlyer or Scene.SuhyeonCry or Scene.SuhyeonRage or Scene.SuhyeonResolve=>2,
            Scene.SilkDuel=>3,
            Scene.MedicineFigures or Scene.TraitorHint or Scene.TraitorRooms or Scene.ScapegoatHint or Scene.ScapegoatRooms=>1,
            Scene.WatcherStone=>watcherStone.Length,
            Scene.WatcherGlance=>watcherGlance.Length,
            Scene.RoomOrder=>roomOrder.Length,
            Scene.FilmChallenge=>filmChallenge.Length,
            Scene.WatcherBravado=>watcherBravado.Length,
            Scene.NeuroDark=>neuroDark.Length,
            Scene.NeuroLocked=>neuroLocked.Length,
            Scene.NeuroHint=>neuroHint.Length,
            Scene.ScopeReset=>scopeReset.Length,
            Scene.NeuroUnease or Scene.NeuroLeave or Scene.NeuroSpider or Scene.OxygenDefeated or Scene.CrawlerEscaped=>1,
            Scene.PharmacyShapes=>pharmacyShapes.Length,
            Scene.PharmacyAfterBadge=>pharmacyAfterBadge.Length,
            Scene.PharmacyAfterKeypad=>pharmacyAfterKeypad.Length,
            Scene.LinenCheese=>linenCheese.Length,
            Scene.Crescent=>1,
            Scene.MarkDoors=>markDoors.Length,
            Scene.Luminol=>luminolLines.Length,
            Scene.GuardSchedule=>guardSchedule.Length,
            Scene.Matron=>loungeThoughts.Length,
            Scene.MatronEscape=>loungeEscape.Length,
            Scene.ReaderBeforeGuardKeys=>readerBeforeGuardKeys.Length,
            Scene.ReaderOffline=>readerOffline.Length,
            Scene.FuseTrip=>fuseTrip.Length,
            Scene.InspectFuseLock or Scene.CutFuseLock or Scene.PowerRestored=>1,
            Scene.BothFuses=>bothFuses.Length,
            Scene.WardenEscape=>wardenEscape.Length,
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
            Scene.WindowCrawler or Scene.SpiderPush or Scene.SpiderChallenge
                or Scene.LungFlirt or Scene.LungDrips or Scene.LungThreat=>1,
            Scene.WindowFall=>windowFall.Length,
            Scene.ParkBadge=>parkBadge.Length,
            Scene.RustyExamKey=>rustyExamKey.Length,
            Scene.LabNotes=>labNotes.Length,
            Scene.LabRetry=>labRetry.Length,
            Scene.InspectBoards or Scene.PryBoards or Scene.InspectChain=>1,
            Scene.ClinicBlocked or Scene.ClinicRetry or Scene.PatientReaction=>1,
            Scene.TurnBack or Scene.BrokenHandle or Scene.BrokenTheatrePad or Scene.LockedDoor=>1,Scene.Ring=>ring.Length,Scene.Call=>call.Length,
            Scene.CallContinued=>callContinued.Length,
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
                Scene.OrthoArrival=>(Hero,"어디 까지 쫓아오는 거야, 이 의사 양반은!",Angry),
                Scene.OrthoHurry when Line==0=>(Hero,"미친 사이코들이 언제 포녀를 상대로 무슨 짓을 할지 몰라.",Worried),
                Scene.OrthoHurry=>(Hero,"일분일초가 급하니... 더 이상 시간 낭비하면 안 되겠네.\n빨리 가자!",Serious),
                Scene.SilkProtest=>(Hero,"당신, 정말!! 끝까지 이럴 거야?",Angry),
                Scene.SuhyeonTalk=>("김수현",suhyeonReplies[lastSuhyeonReply],Curious),
                Scene.SuhyeonFlyer when Line==0=>(Hero,"벌괴녀, 당신! 실종자 전단에서 봤어.",Serious),
                Scene.SuhyeonFlyer=>(Hero,"김수현이지? 가족이 애타게 찾고 있는 것 같던데!",Worried),
                Scene.SuhyeonCry when Line==0=>(SpiderWoman,"오, 오빠....",SpiderPain),
                Scene.SuhyeonCry=>(SpiderWoman,"아파! 괴로워, 고통스러워... 으아아아악!",SpiderPain),
                Scene.SuhyeonRage when Line==0=>(SpiderWoman,"크르르르... 당신들도 이 고통을 느껴 봐야 해.",SpiderPain),
                Scene.SuhyeonRage=>(SpiderWoman,"감히 내 몸으로 실험을 하다니, 절대 용서할 수 없어!",SpiderPain),
                Scene.SuhyeonResolve when Line==0=>(Hero,"안 되겠어, 완전히 이성을 잃은 것 같아.",Serious),
                Scene.SuhyeonResolve=>(Hero,"이빨 꽉 물어, 정신이 번쩍 들게 해 줄 테니!",Angry),
                Scene.SilkDuel when Line==0=>(Hero,"그으래, 오늘 아주 그냥 끝장을 보자 이거지?",Contempt),
                Scene.SilkDuel when Line==1=>(Hero,"지금까지 날 방해한 대가를 톡톡히 치러 보라구.",Angry),
                Scene.SilkDuel=>(Hero,"간다, 깨살 1호!",Angry),
                Scene.LandingBeds=>landingBeds[Line],
                Scene.LandingReply=>landingReply[Line],
                Scene.Elevator=>Line==0?(Hero,"3층까지 바하로 올라가서 구출한다!",Smile)
                    :(Hero,"라는 엔딩은 역시 없겠죠?",Worried),
                Scene.StairCollapse=>stairCollapse[Line],
                Scene.KnightPickup=>(Hero,"이건 대체 어디 쓰는 걸까...",Curious),
                Scene.DutyLog=>dutyLog[Line],
                Scene.TrialRecruitment=>trialRecruitment[Line],
                Scene.LeeDraft=>leeDraft[Line],
                Scene.MissingSuhyeon=>missingSuhyeon[Line],
                Scene.RoomOrder=>roomOrder[Line],
                Scene.FilmChallenge=>filmChallenge[Line],
                Scene.WatcherStartled=>(Hero,"깜짝 놀랐잖아요, 개야!",Angry),
                Scene.ClearDressing=>(Hero,"좋아, 이 물건들 치우고 다시 정형외과로 직진이야.",Serious),
                Scene.LeaveDressing=>(Hero,"자, 그럼 가보자!",Smile),
                Scene.DressingStartle=>(Hero,"아 지인짜...\n아저씨, 아무리 봐도 적응 안된다구!!",Angry),
                Scene.WatcherChallenge=>(Hero,"오늘도 한 명 더 올라갑니다, 주님! 하이얍~!",Angry),
                Scene.ScopeBarricade=>Line==0?(Hero,"어휴, 이제 완벽해!",Smile):(Hero,"어디 보자, 내가 어디서 왔더라...",Curious),
                Scene.MusicBox=>Line==0?(Hero,"오르골 소리가 너무 소름 끼쳐...!",Worried):(Hero,"당장 꺼버리자.",Serious),
                Scene.MedicineFigures=>(Hero,"잠깐, 여기에 이런 것들이 있었던가?",Curious),
                Scene.TraitorHint=>(Hero,"마네킹 하나만 자세가 다른가 봐.\n그 마네킹을 찾아야 해.",Curious),
                Scene.TraitorRooms=>(Hero,"소아청소년과와 내과에서, 자세가 다른 마네킹을 찾아야 해.",Serious),
                Scene.ScapegoatHint=>(Hero,"한 마네킹만 자세가 같다는 뜻이 아닐까?",Curious),
                Scene.ScapegoatRooms=>(Hero,"양쪽 방에서 똑같은 모양의 마네킹을 찾아야 해!",Serious),
                Scene.FigureTorchHint when Line==0=>(Hero,"손전등이 갑자기 꺼졌어. F를 눌러 다시 불을 켜자!",Worried),
                Scene.FigureTorchHint when Line==1=>(Hero,"그런데 왜 F냐고? 대부분 공포게임이 F더라구...?",Curious),
                Scene.FigureTorchHint=>(Hero,"Fire의 F인걸까? 잘 모르겠어, 사실.",Shy),
                Scene.FigureTorchReminder=>(Hero,"아무것도 안 보여. 손전등 불을 켜야 해.",Worried),
                Scene.ClearIVHall=>(Hero,"일단 저 괴물부터 처치해야 해!",Serious),
                Scene.LungKnocks=>(Hero,"저기 안에 누가 갇혀 있는 것 같은데?",Worried),
                Scene.LungFlirt=>(Hero,"어딜 감히 무허가 플러팅 시도를 하는거예요!",Angry),
                Scene.LungDrips=>(Hero,"아무리 내가 섹시청순해도 그렇지... 응?",Curious),
                Scene.LungThreat=>(Hero,"너, 거기서 안내려 와?!",Angry),
                Scene.BloodSample when Line==0=>(Hero,"포녀...의 혈액 샘플....??",Curious),
                Scene.BloodSample=>(Hero,"뭐, 뭐야, 이게? 포녀, 무슨 짓을 당한거야?!",Worried),
                Scene.TrialPlot when Line==0=>(Hero,"이 병원 뭐야, 도대체?",Worried),
                Scene.TrialPlot=>(Hero,"아예 그냥 포녀를 납치하려는 계획을\n대놓고 써놨잖아!",Angry),
                Scene.TrialVow when Line==0=>(Hero,"내가 그렇게 둘 줄알구?",Angry),
                Scene.TrialVow=>(Hero,"조금만 기다려, 포녀.\n내가 다 부서놓고서라도 구해줄테니깐!",Serious),
                Scene.TrialBang=>(Hero,"잠깐, 아직 안부섰는데...?",Curious),
                Scene.TreatmentSealed when Line==0=>(Hero,"방금 뭐였지...? 뭔가 손이 엄청 컸어!",Worried),
                Scene.TreatmentSealed when Line==1=>(Hero,"진짜 조질 뻔 했네...",Worried),
                Scene.TreatmentSealed when Line==2=>(Hero,"어쨌든 살았죠?",Smile),
                Scene.TreatmentSealed=>(Hero,"그리고... 음, 우리 목표 기억하지?\n엘리베이터를 타려면 정형외과에 가야 해.\n마침 열쇠를 얻었으니 서두르자!",Smile),
                Scene.LungVictory=>(Hero,"벌괴녀 너는 지인짜....!!\n만나기만 해봐. 아주 그냥 주겨!",Angry),
                Scene.LeaveCT=>(Hero,"일단 열쇠를 얻었으니 사진사 아저씨는 촬영하게 두고,\n빠져나가자!",Smile),
                Scene.PlanRoute when Line==0=>(Hero,"잠깐, 여기쯤에서 계획을 한 번 세워 보고 싶어.",Curious),
                Scene.PlanRoute=>(Hero,"잠시 지도를 꺼낼게.",Serious),
                Scene.Mannequins=>(Hero,"웬 마네킹들이... 여기 병원이잖아.\n불안불안한데...",Worried),
                Scene.ChildEscaped=>(Hero,"우서?? 너 잡히면 한번 봐!",Angry),
                Scene.FlowerGame=>(Hero,"아라... 저 자세는?!",Curious),
                Scene.WalletMemory=>operatingTable,
                Scene.WalletFound=>walletFound[Line],
                Scene.FlowerFarewell=>Line==0?(Hero,"아냐... 언니가 널 또 보면 꿀밤이 마려울 것 같거든?",Angry):(Hero,"사양할게.",Serious),
                Scene.WatcherStone=>watcherStone[Line],
                Scene.WatcherGlance=>watcherGlance[Line],
                Scene.WatcherBravado=>watcherBravado[Line],
                Scene.WatcherDoubt=>(Hero,"바라보면서 가면 안 쫓아오는 거... 맞지?",Worried),
                Scene.NeuroDark=>neuroDark[Line],
                Scene.NeuroUnease=>(Hero,"음... 잠깐, 뭔가 위화감이 느껴지는데...",Serious),
                Scene.CrawlerEscaped=>(Hero,"비겁하게 도망가는 거야, 개야?",Angry),
                Scene.ScopeReset=>scopeReset[Line],
                Scene.OxygenDefeated=>(Hero,"호로라한테 까불어? 쯧, 별것도 아닌 게.",Contempt),
                Scene.NeuroSpider=>(Hero,"아씨... 깜짝이야, 대체 뭐냐구!!",Angry),
                Scene.NeuroLeave=>(Hero,"아오, 깜짝이야! 불길해, 여기서 나가야겠어.",Worried),
                Scene.NeuroLocked=>neuroLocked[Line],
                Scene.NeuroHint=>neuroHint[Line],
                Scene.PharmacyShapes=>pharmacyShapes[Line],
                Scene.PharmacyAfterBadge=>pharmacyAfterBadge[Line],
                Scene.PharmacyAfterKeypad=>pharmacyAfterKeypad[Line],
                Scene.LinenCheese=>linenCheese[Line],
                Scene.Crescent=>(Hero,"잠깐, 7번, 초승달! 익숙하다, 너?",Curious),
                Scene.MarkDoors=>markDoors[Line],
                Scene.Luminol=>luminolLines[Line],
                Scene.GuardSchedule=>guardSchedule[Line],
                Scene.Matron=>loungeThoughts[Line],
                Scene.MatronEscape=>loungeEscape[Line],
                Scene.ReaderBeforeGuardKeys=>readerBeforeGuardKeys[Line],
                Scene.ReaderOffline=>readerOffline[Line],
                Scene.FuseTrip=>fuseTrip[Line],
                Scene.InspectFuseLock=>(Hero,"드디어 깨살 3호, 절단기가 활약할 때야!",Smile),
                Scene.CutFuseLock=>(Hero,"절단기로 절단내버려!",Laugh),
                Scene.BothFuses=>bothFuses[Line],
                Scene.PowerRestored=>(Hero,"드디어 전기가 들어왔어.\n2층으로 가보자...!",Smile),
                Scene.WardenEscape=>wardenEscape[Line],
                Scene.MobileCall=>mobileCall[Line],
                Scene.GetReady=>getReady[Line],
                Scene.PackBar=>packBar[Line],
                Scene.DisplayOnly=>displayOnly[Line],
                Scene.PackCutters=>packCutters[Line],
                Scene.PackTorch=>packTorch[Line],
                Scene.Broadcast=>broadcast[Line],
                Scene.PackCheese=>(Hero,"치즈 없인 살아갈 수 없는 몸이라구. 잔뜩 챙기자!",Smile),
                Scene.PetMochi=>(Hero,mochiLines[lastMochiLine],Smile),
                Scene.Sujin=>sujin[Line],
                Scene.PawnPickup=>pawnPickup[Line],
                Scene.PawnAfterBadge=>pawnAfterBadge[Line],
                Scene.BadgeAfterSujin=>badgeAfterSujin[Line],
                Scene.Ring=>ring[Line],
                Scene.Call=>call[Line],
                Scene.CallContinued=>callContinued[Line],
                Scene.Barricade=>barricade[Line],
                Scene.MapPickup=>mapPickup[Line],
                Scene.StaffBadge=>staffBadge[Line],
                Scene.WindowCrawler=>(Hero,"아까 그 자식 아냐!",Angry),
                Scene.WindowFall=>windowFall[Line],
                Scene.ParkBadge=>parkBadge[Line],
                Scene.RustyExamKey=>rustyExamKey[Line],
                Scene.LabNotes=>labNotes[Line],
                Scene.LabRetry=>labRetry[Line],
                Scene.InspectBoards=>(Hero,"드디어 빠루의 위대함을 보여줄 때야.",Laugh),
                Scene.PryBoards=>(Hero,pryLines[lastPryLine],lastPryLine==0?Smile:Angry),
                Scene.InspectChain=>chainLines[lastChainLine],
                Scene.MensRoomFirst=>mensRoomFirst[Line],
                Scene.MensRoomAfterWomens=>(Hero,"으, 냄새... 남자들이란.",Contempt),
                Scene.BrokenHandle=>(Hero,"손잡이가 완전히 망가졌나 봐. 열리지 않아.",Serious),
                Scene.BrokenTheatrePad=>(Hero,"완전히 고장나서 작동하지 않아.",Serious),
                Scene.ClinicBlocked=>(Hero,"끙... 뭔가 막고 있는 것 같아.",Serious),
                Scene.ClinicRetry=>(Hero,"막혀 있어서 열리지 않아.",Serious),
                Scene.PatientReaction=>(Hero,"뭐야, 저 사람... 미쳤나 봐...!!",Serious),
                Scene.LockedDoor=>lockedDoor[lastLockedLine],
                Scene.SpiderPush=>(Hero,"으, 드러워! 제발 저리... 가라구!!",Contempt),
                Scene.SpiderChallenge=>(Hero,"오늘이 제삿날인 줄 알아, 벌레괴물!",Angry),
                Scene.TurnBack=>(Hero,"지금은 돌아갈 때가 아니야.",Serious),
                _=>(Hero,lines[Line],faces[Line])
            };
            // Keep the raw speaker and expression for portrait logic.
            string key=Current switch{
                Scene.MissingSuhyeon=>Line==0?"line.flyer.missing":"line.flyer.friend",
                Scene.GuardSchedule=>Line==0?"line.guard.fuses":"line.guard.photo",
                Scene.Matron=>Line==0?"line.lounge.blind":"line.lounge.sneak",
                Scene.MatronEscape=>Line==0?"line.lounge.attack":"line.lounge.run",
                Scene.SpiderPush=>"line.spider.push",
                Scene.SpiderChallenge=>"line.spider.challenge",
                Scene.PryBoards=>lastPryLine switch{0=>"line.pry.pun",1=>"line.pry.heave",_=>"line.pry.swish"},
                _=>null
            };
            bool translated=GameText.Language!=0;
            if(translated)text=key!=null?GameText.Get(key,text):GameText.T(text);
            // The bedroom tools can be inspected in any order, including the display-only machete.
            int languageBit=1<<GameText.Language;
            if(translated&&Line==0&&(introducedToolLanguages&languageBit)==0&&
                Current is Scene.PackBar or Scene.DisplayOnly or Scene.PackCutters){
                text=text.Replace(GameText.Get("term.kkaesal.short"),GameText.Get("term.kkaesal.intro"));
                introducedToolLanguages|=languageBit;
            }
            speaker.text=GameText.T(name);
            dialogue.horizontalOverflow=translated?HorizontalWrapMode.Wrap:HorizontalWrapMode.Overflow;
            dialogue.resizeTextForBestFit=translated;
            if(translated){dialogue.resizeTextMinSize=23;dialogue.resizeTextMaxSize=dialogue.fontSize;}
            SetSpeakerColors(name==Hero);
            portrait.enabled=name==Hero||name=="포녀"||cell==SpiderPain;
            var expression=cell switch{
                SpiderPain=>Resources.Load<Texture2D>("SuhyeonPain"),
                CallerCalm=>Resources.Load<Texture2D>("Flashback/PonyeoCall"),
                CallerSmile=>Resources.Load<Texture2D>("Flashback/PonyeoSmile"),
                CallerWorried=>Resources.Load<Texture2D>("Flashback/PonyeoWorried"),
                CallerSurprised=>Resources.Load<Texture2D>("Flashback/PonyeoSurprised"),
                _=>null
            };
            // Only other speakers use the regular UI shader.
            if(!sheetMaterial)sheetMaterial=portrait.material;
            if(!expression&&!heroMaterial)heroMaterial=new Material(sheetMaterial);
            portrait.material=expression?null:heroMaterial;
            portrait.texture=expression?expression:sheet;
            portrait.uvRect=expression?new Rect(0,0,1,1):SheetUV(cell,heroMaterial);
            dialogue.text=text;
            if(!advanceKey){
                // Reuse the baked caption's right edge and the interaction HUD's E key.
                prompt.text="";
                advanceKey=new GameObject("Advance key",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                advanceKey.raycastTarget=false;
                advanceKey.texture=hero.tour.hidePrompt;
                advanceKey.uvRect=HospitalTour.InteractionKeyUV;
                var rect=advanceKey.rectTransform;
                rect.SetParent(prompt.rectTransform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,.5f);
                rect.sizeDelta=new Vector2(38,38);
                rect.anchoredPosition=Vector2.down;
            }
            advanceKey.enabled=!Timed;
        }
        static Font DialogueFont=>GameFonts.Current;
        // The upper row selects the master and the three packed faces. The
        // lower row uses the same master with a separately loaded expression.
        [System.NonSerialized] Texture2D[] extraFaces;
        Rect SheetUV(int cell,Material target){
            if(cell<Curious||cell>Shy)cell=Curious;
            if(cell>=Contempt){
                extraFaces??=new Texture2D[4];
                ref var face=ref extraFaces[cell-Contempt];
                if(!face)face=Resources.Load<Texture2D>(cell switch{
                    Contempt=>"HororaFrown",Angry=>"HororaAngry",
                    Worried=>"HororaWorried",_=>"HororaShy"
                });
                if(face)target.SetTexture("_Expression",face);
                else cell=Curious;
            }
            return new Rect((cell%4+.004f)*.25f,cell<4?.502f:.002f,.248f,.496f);
        }

        // The paused map owns input and paints in OnGUI. Read the same baked panel
        // without activating its canvas or advancing the gameplay dialogue.
        RawImage mapShade;
        // Hot reload can turn uninitialized caches into an empty array and a black, fontless style.
        [System.NonSerialized] Image[] mapRules;
        Material heroMaterial,mapSheetMaterial;
        [System.NonSerialized] GUIStyle mapCaption;
        internal void DrawMapShade(Rect bounds){
            if(!mapShade)mapShade=canvas.transform.Find("Night").GetComponent<RawImage>();
            float height=mapShade.rectTransform.sizeDelta.y*.8f;
            GUI.DrawTexture(new Rect(bounds.xMin,bounds.yMax-height,bounds.width,height),mapShade.texture);
        }

        internal void DrawMapCaption(HospitalTour tour,string line,int face,bool advance){
            var prior=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            float unit=Mathf.Min(Screen.width/1600f,Screen.height/900f);
            float left=(Screen.width-1600*unit)*.5f;
            Rect Area(RectTransform item){
                var pos=item.anchoredPosition;
                var size=item.sizeDelta;
                return new Rect(left+pos.x*unit,Screen.height-(pos.y+size.y)*unit,size.x*unit,size.y*unit);
            }
            try{
                var area=Area(portrait.rectTransform);
                if(!mapSheetMaterial){
                    if(!sheetMaterial)sheetMaterial=portrait.material;
                    mapSheetMaterial=new Material(sheetMaterial);
                    mapSheetMaterial.SetFloat("_MapGUI",1);
                }
                Graphics.DrawTexture(area,sheet,SheetUV(face,mapSheetMaterial),0,0,0,0,Color.white,mapSheetMaterial);
                mapRules??=speaker.transform.parent.GetComponentsInChildren<Image>(true);
                foreach(var rule in mapRules){
                    if(rule.name!="Rule")continue;
                    var t=rule.rectTransform;
                    var bar=Area(t);
                    bar.height=Mathf.Max(1,bar.height);
                    // The two short strokes beside the advance key are hidden during choices.
                    if(!advance&&t.anchoredPosition.y<prompt.rectTransform.anchoredPosition.y+prompt.rectTransform.sizeDelta.y)continue;
                    GUIUtility.RotateAroundPivot(-t.localEulerAngles.z,new Vector2(bar.x,bar.yMax));
                    HospitalHud.Fill(bar,rule.color.a<1?RoseRule:Rose);
                    GUI.matrix=Matrix4x4.identity;
                }
                mapCaption??=new GUIStyle(GUI.skin.label){
                    font=DialogueFont,alignment=TextAnchor.MiddleLeft,wordWrap=false,richText=true,
                    padding=new RectOffset(),normal={textColor=Color.white},hover={textColor=Color.white}
                };
                mapCaption.font=DialogueFont;
                void Label(Text field,string value,Color color){
                    mapCaption.fontStyle=field.fontStyle;
                    mapCaption.fontSize=Mathf.RoundToInt(field.fontSize*unit);
                    var area=Area(field.rectTransform);
                    mapCaption.wordWrap=GameText.Language!=0&&field==dialogue;
                    HospitalHud.OptionText(area,value,mapCaption,color);
                }
                Label(speaker,GameText.Get("actor.horora"),Rose);
                Label(dialogue,line,Color.white);
                if(advance){
                    var hint=Area(prompt.rectTransform);
                    tour.DrawInteractionKey(new Rect(hint.xMax-38*unit,hint.center.y-18*unit,38*unit,38*unit),true);
                }
            }finally{GUI.matrix=prior;}
        }

        public void Next(){
            if(!Active)return;
            if(++Line<Count){Display();return;}
            Finish();
        }
        internal void Finish(){
            finished=Time.frameCount;canvas.gameObject.SetActive(false);
            if(Current==Scene.TurnBack)hero.flashlight.enabled=hero.lightOn;
        }
        public void Frame(bool input=true){
            if(!Active)return;
            float time=Time.unscaledTime-began;
            group.alpha=Timed?1:Mathf.SmoothStep(0,1,time/.36f);
            if(Current==Scene.Entrance){
                var stand=hero.transform.position;
                var eye=stand+new Vector3(.44f,1.44f,Mathf.Lerp(-3.05f,-2.7f,Mathf.SmoothStep(0,1,time/18)));
                hero.view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(stand.x*.65f,1.47f,-.7f)-eye));
            }
            var k=Keyboard.current;var m=Mouse.current;
            if(!input||time<=.36f||Timed)return;
            bool advance=k!=null&&(k.eKey.wasPressedThisFrame||hero.tour.Down(Key.E)||
                k.spaceKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame);
            if(advance||m!=null&&m.leftButton.wasPressedThisFrame)Next();
        }
        void OnDestroy(){
            if(heroMaterial)Destroy(heroMaterial);
            if(mapSheetMaterial)Destroy(mapSheetMaterial);
        }
    }
}

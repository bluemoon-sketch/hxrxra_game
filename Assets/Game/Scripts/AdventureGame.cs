using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public class AdventureGame : MonoBehaviour {
        public static AdventureGame Instance {get;private set;}
        public HororaPlayer player;
        public GameObject[] floors;
        public Transform[] spawns;
        public AdventureInteractable[] interactables;
        public AdventureEnemy[] enemies;
        public AudioSource audioSource;
        public int Floor {get;private set;}
        public bool Paused => panel!="";
        public bool BossExposed => bossExposeUntil>Time.time && bossPhase<3;
        public string CurrentPanel => panel;
        public int BossPhase => bossPhase;
        HashSet<string> flags=new HashSet<string>();
        string panel="title", toast="", documentTitle, documentText, code="", tapeOrder="";
        float toastUntil,hurtUntil,bossExposeUntil,bossAttackAt,bossNextExpose,bossWindupUntil,playSeconds;
        int bossPhase;
        bool[] switches=new bool[3];
        AdventureInteractable selected,opened;
        GUIStyle label,small,title,heading,button;Font font;
        readonly string[] floorNames={"01 / 불이 꺼진 회관","02 / 남겨진 물건","03 / 시간이 틀린 복도","04 / 두 번의 대답"};
        public bool Has(string id)=>flags.Contains(id);
        public void Mark(string id)=>flags.Add(id);
        void Awake(){Instance=this;}
        void Start(){
            font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Arial"},22);
            SetFloor(0);SetPanel("title");
        }
        void OnDestroy(){if(Instance==this){Instance=null;Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
        public void SetPanel(string name){panel=name;Time.timeScale=name==""?1:0;Cursor.lockState=name==""?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=name!="";}
        public void StartNew(){
            flags.Clear();bossPhase=0;playSeconds=0;player.hp=100;player.rage=0;player.charge=180;player.batteries=18;SetFloor(0);Save();
            documentTitle="마지막 메시지";
            documentText="포녀가 사라진 지 3일째.\n\n‘호로라, 혹시 여기 오게 되면 4층에는 절대 올라오지 마.’\n\n호로라는 빠루, 절단기, 손전등과 건전지 20개를 챙겼다.\n\n“4층에 있다고? 알았어.”\n\n기억할 것: 밖에서 정한 신호는 세 번 두드리면 두 번 답하기.\n\nWASD 이동 · 마우스 시점 · Shift 달리기 · E 조사\nF 손전등 · R 전지 교체 · 좌클릭 공격 · 우클릭 방어\nSpace 회피 · Q 깨살권법 · Tab 기록 · Esc 메뉴";
            SetPanel("document");
        }
        public void Continue(){var s=AdventureRules.Read();if(s==null){Toast("저장된 진행이 없습니다.");return;}flags=new HashSet<string>(s.flags);player.hp=s.hp;player.rage=s.rage;player.charge=s.charge;player.batteries=s.batteries;bossPhase=0;bossExposeUntil=0;SetFloor(s.floor);SetPanel(Has("ENDING")?"ending":"");Toast("체크포인트에서 다시 시작합니다.");}
        public void Save(){
            try{AdventureRules.Write(new AdventureSave{floor=Floor,batteries=player.batteries,charge=player.charge,hp=Mathf.Max(1,player.hp),rage=player.rage,flags=flags.ToList()});}catch(Exception e){Debug.LogWarning("Save failed: "+e.Message);Toast("저장 실패: 저장 폴더를 확인해 주세요.");}
        }
        public void SetFloor(int value){
            Floor=Mathf.Clamp(value,0,3);for(int i=0;i<floors.Length;i++)floors[i].SetActive(i==Floor);
            player.Teleport(spawns[Floor].position);
            foreach(var it in interactables)if(it)it.Refresh(this);
            foreach(var e in enemies)if(e)e.ResetEnemy(this);
            bossAttackAt=Time.time+3;bossNextExpose=0;bossWindupUntil=0;
            RenderSettings.fogColor=Floor==3?new Color(.055f,.023f,.027f):new Color(.025f,.045f,.055f);
        }
        void Update(){
            var k=Keyboard.current;if(k==null)return;
            if(k.escapeKey.wasPressedThisFrame){if(panel=="")SetPanel("pause");else if(panel!="title"&&panel!="death"&&panel!="ending")SetPanel("");}
            if(k.tabKey.wasPressedThisFrame && (panel==""||panel=="journal"))SetPanel(panel==""?"journal":"");
            if(Paused)return;
            playSeconds+=Time.deltaTime;selected=null;float best=2.3f;
            foreach(var it in interactables){
                if(!it||!it.gameObject.activeInHierarchy||it.floor!=Floor)continue;
                float d=Vector3.Distance(player.transform.position+Vector3.up*.8f,it.Focus);
                if(d<best && !Physics.Linecast(player.transform.position+Vector3.up*1.4f,it.Focus,1<<0,QueryTriggerInteraction.Ignore)){best=d;selected=it;}
            }
            if(k.eKey.wasPressedThisFrame && selected)Use(selected);
            if(Floor==0 && Has("P01") && !Has("S01") && player.transform.position.z>12){Mark("S01");Toast("빈 관리실에서 내 목소리가 들린다.\n“아. 맞긴 맞네.”",5);Sound(70,1.2f,.22f);Save();}
        }
        public string Objective(){
            if(Floor==0)return !Has("CLUE01")?"관리실에서 포녀의 흔적을 찾기":!Has("P01")?"전기실의 전력을 로비와 계단에 배분하기":"끝 복도의 출구로 2층 이동";
            if(Floor==1)return !Has("P02")?"사진의 표식 순서로 유실물 보관함 열기":"계단 열쇠를 가지고 3층 이동";
            if(Floor==2)return !Has("P03")?"녹음 A·B·C를 찾고 사건 순서 복원하기":!Has("E05")?"긴 팔의 당직자를 제압하기":"포녀의 신호를 기억하고 4층으로";
            return !Has("P04")?"두 방을 두드려 진짜 포녀 확인하기":bossPhase>=3?"포녀와 함께 탈출":"결박 장치를 해제하고 주인에게 반격하기";
        }
        public void Use(AdventureInteractable it){
            opened=it;player.Animate("Interact");
            if(it.kind=="note"){
                Mark(it.id);documentTitle=it.title;documentText=it.text;SetPanel("document");Save();return;
            }
            if(it.kind=="battery"){if(!Has(it.id)){player.batteries+=2;Mark(it.id);it.Refresh(this);Toast("건전지 2개 획득");Sound(700,.1f,.1f);Save();}return;}
            if(it.kind=="barrier"){Mark(it.id);it.Refresh(this);Sound(130,.25f,.25f);Toast("빠루로 통로를 열었다.");Save();return;}
            if(it.kind=="exit"){
                bool ready=Floor==0?Has("P01"):Floor==1?Has("P02"):Has("P03")&&Has("E05");
                if(!ready){Toast("아직 이 층에서 해결할 일이 있다.\n"+Objective());return;}
                player.hp=100;SetFloor(Floor+1);Save();Toast(floorNames[Floor],4);return;
            }
            if(it.kind=="power"){if(Has("P01")){Toast("계단에 전력이 공급되고 있다.");return;}SetPanel("power");return;}
            if(it.kind=="code"){if(Has("P02")){Toast("계단 열쇠와 포녀의 휴대폰을 챙겼다.");return;}code="";SetPanel("code");return;}
            if(it.kind=="tapes"){
                if(Has("P03")){Toast("복도는 더 이상 반복되지 않는다.");return;}
                if(!(Has("TAPE_A")&&Has("TAPE_B")&&Has("TAPE_C"))){Toast("녹음 A, B, C가 모두 필요하다.");return;}
                tapeOrder="";SetPanel("tapes");return;
            }
            if(it.kind=="knockFake"){Mark("KNOCK_FAKE");documentTitle="401호 / 세 번의 대답";documentText="똑. 똑. 똑.\n\n같은 간격. 같은 소리.\n방 안에서 내가 두드린 소리가 그대로 돌아왔다.\n\n“호로라, 문 열어.”\n\n…이건 포녀가 아니다.";SetPanel("document");Sound(60,.6f,.18f);return;}
            if(it.kind=="knockReal"){
                if(!Has("P04")){Mark("P04");player.rage=100;documentTitle="402호 / 두 번의 대답";documentText="똑. 똑.\n\n포녀: “진짜 너구나. 날짜는 다 거짓말이야. 저 방송실의 주인이 널 기다렸어.”\n\n호로라: “그래서 우리 포녀를 납치했다고?”\n\n주인: “너를 이곳으로 불러들이기 위해서였다.”\n\n호로라: “아, 그럼 맞아야겠네.”\n\n포녀가 조정실에서 돕는다. 좌측 빠루 장치 → 우측 절단기 장치 → 중앙 방송 장치 순서로 해제하고, 노출된 주인을 공격하자.";SetPanel("document");Save();}
                else Toast("포녀: “내가 장치를 볼게. 넌 저 녀석을 맡아!”");return;
            }
            if(it.kind.StartsWith("boss")){
                int phase=int.Parse(it.kind.Substring(4));
                if(!Has("P04")){Toast("먼저 포녀를 찾아야 한다.");return;}
                if(phase!=bossPhase){Toast("지금 해제할 장치: "+new[]{"좌측 빠루","우측 절단기","중앙 방송"}[Mathf.Min(2,bossPhase)]);return;}
                bossExposeUntil=Time.time+10;bossNextExpose=Time.time+22;Toast("결박 해제! 주인이 쓰러졌다. 가까이 가서 공격!");Sound(180,.35f,.2f);return;
            }
        }
        void Solve(string id,string message){Mark(id);SetPanel("");Toast(message,5);Sound(500,.3f,.12f);Save();}
        public bool SubmitPower(bool a,bool b,bool c){if(!AdventureRules.PowerSolved(a,b,c)){Toast("로비 + 계단에 공급하고 1000W를 넘지 않아야 한다.");return false;}Solve("P01","계단 잠금이 풀렸다. 2층으로 가자.");return true;}
        public bool SubmitCode(string value){if(value!="1047"){Toast("열리지 않는다. 휴게실의 사진과 표식 안내를 확인하자.");return false;}Solve("P02","열쇠와 휴대폰을 찾았다. 같은 숨소리까지 반복된다…");return true;}
        public bool SubmitTapes(string value){if(!(Has("TAPE_A")&&Has("TAPE_B")&&Has("TAPE_C"))||!AdventureRules.TapeSolved(value)){Toast("녹음을 모으고 정전 → 잠금 → 단절 순서로 재생하자.");return false;}Solve("P03","반복이 끊겼다. 출구를 지키는 당직자를 제압하자.");return true;}
        public void Strike(bool heavy){
            bool hit=false;
            foreach(var e in enemies){
                if(!e||!e.gameObject.activeInHierarchy||e.Dead||e.floor!=Floor)continue;
                Vector3 delta=e.transform.position-player.transform.position;delta.y=0;
                if(delta.magnitude<(e.boss?3.5f:2.1f) && Vector3.Dot(player.transform.forward,delta.normalized)>.25f && !Physics.Linecast(player.transform.position+Vector3.up,e.transform.position+Vector3.up,1<<0,QueryTriggerInteraction.Ignore)){
                    if(e.Receive(heavy?55:20)){hit=true;if(!heavy)player.rage=Mathf.Min(100,player.rage+20);}
                }
            }
            Sound(hit?110:240,.12f,hit?.3f:.07f);if(hit)Toast(heavy?"깨 살 권 법 !":"명중",.5f);
        }
        public void UpdateBoss(AdventureEnemy boss){
            if(!Has("P04")||bossPhase>=3)return;
            if(bossNextExpose>0 && Time.time>bossNextExpose){bossExposeUntil=Time.time+10;bossNextExpose=Time.time+22;Toast("포녀: “지금이야! 다시 드러났어!”");}
            if(BossExposed){bossWindupUntil=0;boss.Animate("Idle");return;}
            if(bossWindupUntil>0){if(Time.time>=bossWindupUntil){bossWindupUntil=0;Sound(45,.45f,.22f);if(Vector3.Distance(player.transform.position,boss.transform.position)<4.3f)player.Damage(20,boss.transform.position);}return;}
            if(Time.time>bossAttackAt){bossAttackAt=Time.time+4;bossWindupUntil=Time.time+1;boss.Animate("Attack");Toast("주인이 팔을 든다! 거리를 벌려!");}
            else boss.Animate("Idle");
        }
        public void BossPhaseComplete(AdventureEnemy boss){
            bossPhase++;bossExposeUntil=0;bossNextExpose=0;
            if(bossPhase>=3){Mark("ENDING");Mark(boss.id);boss.gameObject.SetActive(false);Save();SetPanel("ending");}
            else{boss.NewBossPhase();Toast("결박 하나가 무너졌다. 다음 장치로!");}
        }
        public void Die(){SetPanel("death");}
        public void Hurt(){hurtUntil=Time.unscaledTime+.3f;Sound(90,.16f,.15f);}
        public void Toast(string message,float seconds=3){toast=message;toastUntil=Time.unscaledTime+seconds;}
        public void Sound(float hz,float seconds,float volume){
            if(!audioSource)return;int rate=22050;float[] samples=new float[(int)(rate*seconds)];
            for(int i=0;i<samples.Length;i++){float t=(float)i/rate; samples[i]=Mathf.Sin(t*hz*Mathf.PI*2)*Mathf.Exp(-t*8)*(1f-(float)i/samples.Length);}
            var clip=AudioClip.Create("Cue",samples.Length,1,rate,false);clip.SetData(samples,0);audioSource.PlayOneShot(clip,volume);Destroy(clip,seconds+1);
        }
        void Styles(){
            if(label!=null)return;
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=22,wordWrap=true,normal={textColor=new Color(.88f,.91f,.9f)}};
            small=new GUIStyle(label){fontSize=16};heading=new GUIStyle(label){fontSize=29,fontStyle=FontStyle.Bold};title=new GUIStyle(label){fontSize=68,fontStyle=FontStyle.Bold};
            button=new GUIStyle(GUI.skin.button){font=font,fontSize=21,padding=new RectOffset(12,12,12,12)};
        }
        void Box(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        bool Button(float x,float y,float w,string s)=>GUI.Button(new Rect(x,y,w,48),s,button);
        void Text(float x,float y,float w,float h,string s,GUIStyle style=null)=>GUI.Label(new Rect(x,y,w,h),s,style??label);
        void OnGUI(){
            Styles();GUI.color=Color.white;GUI.contentColor=Color.white;GUI.backgroundColor=Color.white;
            foreach(var style in new[]{label,small,title,heading})style.normal.textColor=new Color(.88f,.91f,.9f);
            GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1280f,Screen.height/720f,1));
            if(panel=="title"){
                Box(new Rect(0,0,660,720),new Color(.015f,.025f,.03f,.94f));Text(68,65,520,35,"HORORA / A COMIC HORROR ADVENTURE",small);
                Text(64,150,550,190,"포녀\n실종사건",title);Text(70,374,520,70,"올라오지 말라는 말은,\n거기 있다는 뜻이니까.");
                if(Button(70,500,240,"새 게임"))StartNew();if(Button(330,500,240,"이어하기"))Continue();
                Text(70,620,520,60,"PLAYABLE PROTOTYPE 01\nBlender 제작 리소스 · 한국어 · 키보드 / 마우스",small);
            } else {
                Box(new Rect(25,22,650,82),new Color(.015f,.025f,.03f,.86f));Text(45,31,610,25,floorNames[Floor],small);Text(45,59,610,40,Objective());
                Text(30,620,430,28,$"체력 {player.hp:0}   깨살 {player.rage:0}%   [Q]",small);
                Box(new Rect(30,652,230,5),new Color(.2f,.2f,.2f));Box(new Rect(30,652,230*player.hp/100,5),new Color(.8f,.25f,.3f));
                Text(30,670,780,30,"WASD 이동  ·  E 조사  ·  좌클릭 공격  ·  우클릭 방어  ·  Space 회피  ·  Tab 기록",small);
                Text(930,625,325,70,$"전력 {player.charge/180*100:0}% / 예비 {player.batteries}개\n[F] 손전등   [R] 교체",small);
                if(panel==""){
                    Text(633,351,20,25,"·");
                    if(selected){Box(new Rect(370,550,540,50),new Color(.015f,.025f,.03f,.9f));Text(390,560,510,40,"[E] "+selected.title);}
                }
                if(panel!="")DrawPanel();
            }
            if(Time.unscaledTime<toastUntil){Box(new Rect(340,113,600,70),new Color(.02f,.055f,.06f,.95f));Text(360,124,560,55,toast,small);}
            if(Time.unscaledTime<hurtUntil)Box(new Rect(0,0,1280,720),new Color(.6f,0,0,.18f));
        }
        void DrawPanel(){
            Box(new Rect(0,0,1280,720),new Color(0,0,0,.65f));Box(new Rect(220,135,840,480),new Color(.035f,.055f,.06f,.99f));
            if(panel=="document"){
                Text(260,163,750,45,documentTitle,heading);Text(260,220,750,310,documentText);if(Button(800,548,210,"닫기 / 계속"))SetPanel("");
            } else if(panel=="power"){
                Text(260,160,750,45,"P01 / 전력 배분",heading);Text(260,220,750,70,"허용량 1000W. 로비 안내등과 계단 잠금장치에 전력이 필요하다. 환풍기는 꺼도 된다.");
                string[] names={"로비 300W","환풍기 500W","계단 700W"};
                for(int i=0;i<3;i++)if(Button(260+i*245,325,220,names[i]+(switches[i]?" ON":" OFF")))switches[i]=!switches[i];
                int watts=(switches[0]?300:0)+(switches[1]?500:0)+(switches[2]?700:0);Text(260,400,600,40,$"현재 {watts} / 1000 W");
                if(Button(760,530,250,"전력 공급"))SubmitPower(switches[0],switches[1],switches[2]);
            } else if(panel=="code"){
                Text(260,160,750,45,"P02 / 유실물 보관함",heading);Text(260,220,750,45,"사진 속 순서: 삼각형 → 별 → 달 → 토끼");Text(260,280,750,55,"암호: "+code.PadRight(4,'_'),heading);
                for(int i=0;i<10;i++)if(Button(260+i*74,365,65,i.ToString())&&code.Length<4)code+=i;
                if(Button(260,450,190,"지우기"))code="";
                if(Button(760,530,250,"열기"))SubmitCode(code);
            } else if(panel=="tapes"){
                Text(260,160,750,45,"P03 / 사건 순서 복원",heading);Text(260,220,750,100,"날짜는 믿지 말 것.\nA: 불이 꺼졌다. 문은 열려 있었다.\nB: 불이 꺼진 뒤 문이 잠겼다. C: 갇힌 뒤 전화가 끊겼다.");
                Text(260,345,750,40,"재생 순서: "+tapeOrder,heading);
                for(int i=0;i<3;i++){string t=((char)('A'+i)).ToString();if(Button(260+i*160,410,140,t)&&tapeOrder.Length<3&&!tapeOrder.Contains(t))tapeOrder+=t;}
                if(Button(260,530,190,"초기화"))tapeOrder="";
                if(Button(760,530,250,"재생"))SubmitTapes(tapeOrder);
            } else if(panel=="journal"){
                Text(260,160,750,45,"포녀의 흔적 / 기록",heading);
                string entries=string.Join("\n",interactables.Where(i=>i&&i.kind=="note"&&Has(i.id)).Select(i=>"• "+i.title+" — "+i.text.Replace("\n"," ")).Take(9));
                Text(260,220,750,295,"현재 목표: "+Objective()+"\n\n개인 신호: 세 번 두드리면 두 번 답하기.\n"+entries,small);
                if(Button(760,540,250,"돌아가기"))SetPanel("");
            } else if(panel=="pause"){
                Text(260,175,750,55,"잠깐 숨 고르기",heading);Text(260,250,750,75,"진행은 퍼즐 완료와 층 이동 시 자동 저장됩니다.\n현재 프로토타입은 네 층을 연결한 짧은 개발 버전입니다.");
                if(Button(260,370,220,"계속하기"))SetPanel("");if(Button(510,370,220,"체크포인트 재시작"))Continue();
                if(Button(760,370,250,"타이틀로"))SetPanel("title");
            } else if(panel=="death"){
                Text(260,200,750,65,"아직 포녀를 못 찾았어.",heading);Text(260,310,750,80,"최근 체크포인트에서 다시 시작합니다.\n저장 이후 소모한 전지는 함께 복구됩니다.");if(Button(760,530,250,"다시 일어나기"))Continue();
            } else if(panel=="ending"){
                Text(260,175,750,55,"그리고, 포녀",heading);Text(260,260,750,220,"건물의 방송이 멈췄다.\n두 사람은 함께 계단을 내려왔다.\n\n포녀: “그 많은 건전지는 왜 가져왔어?”\n호로라: “오래 찾을 생각이었지.”\n\n포녀를 찾았습니다.");
                Text(260,530,450,50,$"개발 버전 완주 · 플레이 {playSeconds/60:0.0}분",small);if(Button(800,530,210,"타이틀로"))SetPanel("title");
            }
        }
    }
}

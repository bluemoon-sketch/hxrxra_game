using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        [System.Flags] enum CrawlerLoot { None=0, Escaped=1, Ring=2 }
        const string ringName="이니셜이 새겨진 다이아 링",scopeKeyName="내시경실 열쇠";
        CrawlerLoot crawlerLoot;
        Transform ringDrop,scopeDrop;
        WardMonster thoracicHunter;
        HospitalDoor thoracicDoor;
        bool crawlerScene;
        static readonly Vector3 launchSpot=new(13.6f,.012f,37.66f);

        void RememberLoot(CrawlerLoot bit){
            crawlerLoot|=bit;
            if(!ReadControls)return;
            progress.thoracic=(int)crawlerLoot;
            MarkProgressChanged();
        }
        void PrepareCrawlerRewards(){
            var room=floors[1].transform;
            scopeDrop=new GameObject(scopeKeyName).transform;
            scopeDrop.SetParent(room,false);
            LabelledKey(scopeDrop,"ScopeKey");
            scopeDrop.localRotation=Quaternion.Euler(0,180,0);
            ringDrop=WardProp.Place(room,"Keepsake",Vector3.zero,0,1,false,Vector3.zero);
            void Lay(Transform prop,float x,float z,float size){
                var art=prop.GetComponentInChildren<MeshRenderer>();
                art.gameObject.layer=11;
                prop.localScale*=size/art.bounds.size.magnitude;
                var bounds=art.bounds;
                if(bounds.size.y>bounds.size.z)prop.Rotate(90,0,0,Space.World);
                prop.Rotate(Vector3.up,prop==scopeDrop?32:-24,Space.World);
                bounds=art.bounds;
                prop.position+=new Vector3(x-bounds.center.x,.012f-bounds.min.y,z-bounds.center.z);
                var sparkle=PickupSparkle(prop,art.bounds.center+Vector3.up*.052f);
                sparkle.transform.localScale*=.57f;
            }
            Lay(scopeDrop,launchSpot.x-.34f,launchSpot.z,.204f);
            Lay(ringDrop,launchSpot.x+.21f,launchSpot.z+.08f,.116f);
            ctDrop=WardProp.Place(room,"EndoscopyKey",Vector3.zero,0,1,false,Vector3.zero);
            ctDrop.name=ctKeyName;
            Lay(ctDrop,-12.13f,36.16f,.204f);
            ctDrop.gameObject.SetActive(pediatricScare==PediatricStage.Won&&!releasedDoors.Contains(DoorId.CT));
            if(pediatricScare==PediatricStage.Won)HangFarewell();
            ShowCrawlerRewards();
        }
        void ShowCrawlerRewards(){
            bool escaped=(crawlerLoot&CrawlerLoot.Escaped)!=0;
            scopeDrop.gameObject.SetActive(escaped&&!releasedDoors.Contains(DoorId.Endoscopy2Hall));
            ringDrop.gameObject.SetActive(escaped&&(crawlerLoot&CrawlerLoot.Ring)==0);
        }
        void FindCrawlerRewards(){
            void OfferDrop(Transform drop,ItemView view){
                if(!drop.gameObject.activeSelf)return;
                var (mesh,renderer)=FocusModel(drop,FocusKind.CrawlerReward);
                var bounds=renderer.bounds;
                var from=player.transform.position+Vector3.up*.82f;
                if((from-bounds.center).sqrMagnitude>3.6f||Physics.Linecast(from,bounds.center,1,QueryTriggerInteraction.Ignore))return;
                bounds.Expand(.13f);
                Offer(FocusKind.CrawlerReward,drop,(int)view,bounds,mesh);
            }
            OfferDrop(ctDrop,ItemView.CTKey);
            if(bloodDrawDrop)OfferDrop(bloodDrawDrop,ItemView.BloodDrawKey);
            if(orthoDrop)OfferDrop(orthoDrop,ItemView.OrthoKey);
            if((crawlerLoot&CrawlerLoot.Escaped)==0)return;
            OfferDrop(scopeDrop,ItemView.EndoscopyKey);
            OfferDrop(ringDrop,ItemView.DiamondRing);
        }

        // The key is saved on pickup. A reload before escape must still allow the fight.
        bool ResumeCrawlerEncounter(){
            if(level!=1||!Entered||!thoracic||thoracicHunter||player.Busy||EatingCheese||
               !releasedDoors.Contains(DoorId.Pediatrics)||(crawlerLoot&CrawlerLoot.Escaped)!=0)return false;
            if((player.transform.position-new Vector3(14.58f,0,37.68f)).sqrMagnitude>2.56f)return false;
            BeginCrawlerEncounter();
            return true;
        }
        void BeginCrawlerEncounter(){
            if(thoracicHunter||(crawlerLoot&CrawlerLoot.Escaped)!=0)return;
            thoracicHunter=Instantiate(crawler,floors[1].transform);
            thoracicHunter.tour=this;
            thoracicHunter.gameObject.SetActive(true);
            thoracicHunter.InitCrawler();
            StartBattleMusic();
            StartCoroutine(CrawlerAmbush(thoracicHunter));
        }
        static Quaternion CrawlFacing(Vector3 direction)=>Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,Vector3.up));
        Vector3 OutsideWindow=>pediatricKey.parent.position+new Vector3(1.42f,.13f,-.54f);

        void CrawlCamera(Vector3 eye,Vector3 focus,float lens,float kick=0){
            var shake=Quaternion.Euler(2.2f*Sin(79*Time.time)*kick,0,3.4f*Cos(62*Time.time)*kick);
            player.view.fieldOfView=lens;
            FrameNeuroShot(eye,Quaternion.LookRotation(focus-eye)*shake);
            player.flashlight.intensity=Clamp((focus-eye).sqrMagnitude*2.9f,2.8f,26f);
        }
        void FinishCrawlerShot(float lens,float power){
            player.view.fieldOfView=lens;
            player.flashlight.intensity=power;
            player.flashlight.enabled=player.lightOn;
            player.ShowEquipment(true);
            player.Animate("Idle",.12f);
            player.PlaceCamera(1);
            crawlerScene=InSequence=false;
            resumeFrame=Time.frameCount;
        }

        // The guard starts as the third swipe ends, .21s before Horora gives chase.
        const float chaseStart=1.04f;
        internal const float GuardStart=chaseStart-.21f,GuardHit=2.01f;
        static readonly Vector3 ambushSlide=new(12.64f,.014f,37.19f),ambushAttacker=new(13.38f,.014f,37.34f);

        // The monster circles the visitor chair backwards. Sample the same path
        // at each footfall so planted claws stay still as the bearing changes.
        internal static void AmbushRetreat(float t,out Vector3 hero,out Vector3 hunter){
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            hunter=Vector3.Lerp(ambushAttacker,new Vector3(13.86f,.014f,37.89f),E(1.05f,1.46f));
            hunter=Vector3.Lerp(hunter,new Vector3(13.35f,.014f,39.12f),E(1.39f,1.97f));
            hero=Vector3.Lerp(ambushSlide,new Vector3(13.1f,.014f,37.64f),E(1.18f,1.72f));
            hero=Vector3.Lerp(hero,new Vector3(13.15f,.014f,38.11f),E(1.73f,GuardHit));
            hunter=Vector3.Lerp(hunter,new Vector3(12.76f,.014f,39.67f),E(1.98f,2.39f));
        }

        IEnumerator CrawlerAmbush(WardMonster hunter){
            InSequence=crawlerScene=true;
            var hero=player.transform;
            var start=hero.position;
            var turn=hero.rotation;
            var lens=player.view.fieldOfView;
            var power=player.flashlight.intensity;
            player.PrepareForBite();
            player.flashlight.enabled=true;
            if(player.Tool!=1)player.ToggleEquipment(1);
            player.ShowEquipment(true);
            var outside=OutsideWindow;
            Vector3 impact=new(14.41f,.014f,37.57f),slide=ambushSlide;
            Vector3 clash=new(13.24f,.014f,38.19f),heroEnd=new(13.14f,.014f,37.33f),monsterEnd=new(13.41f,.014f,39.87f);
            var thump=Resources.Load<AudioClip>("WardAudio/CrawlerImpact");
            bool open=thoracicDoor.Open;
            var side=thoracicDoor.Side;
            ambushBubble=Resources.Load<Texture2D>("HororaNani");
            windowStance=new WindowStance(player);
            hunter.CrawlCue("Pounce",.66f);
            const float rake=.94f,firstHit=rake+.25f,lastHit=firstHit+1f,counter=lastHit+.46f;
            var attacker=ambushAttacker;
            var sideEye=new Vector3(13.28f,1.19f,35.91f);
            int hits=0,beat=0;
            try{
                float elapsed=0;
                for(;elapsed<counter;elapsed+=Time.deltaTime){
                    float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,elapsed));
                    if(open&&elapsed<.8f)thoracicDoor.Swing(1-E(.2f,.64f),side);
                    if(elapsed>=.64f)thoracicDoor.CrawlerSealed=true;
                    float leap=Clamp01((elapsed-.1f)/.53f);
                    float skid=E(.55f,rake);
                    var p=Vector3.Lerp(start,impact,E(0,.48f));
                    p=Vector3.Lerp(p,slide+Vector3.right*.49f,skid);
                    var m=Vector3.Lerp(outside,impact+new Vector3(.43f,.32f,0),leap);
                    m.y+=.53f*Sin(PI*leap);
                    m=Vector3.Lerp(m,attacker+Vector3.right*.87f,E(.62f,rake));
                    yelpScale=E(.22f,.31f)*(1+.19f*Sin(PI*E(.22f,.45f)))*(1-E(1.05f,1.19f));
                    if(beat==0&&elapsed>=.55f){player.Struggle();cues.PlayOneShot(thump,.85f);beat++;}

                    // Slash alternates hands every half second. Each sweep drives her back a step.
                    float kick=Exp(-14*Abs(elapsed-.57f));
                    ambushGuard=E(.22f,.48f);
                    ambushRecoil=ambushTwist=0;
                    ambushBrace=E(lastHit+.14f,counter-.04f);
                    for(int i=0;i<3;i++){
                        float hit=firstHit+.5f*i;
                        float strength=i==2?1:.72f;
                        float recoil=strength*E(hit,hit+.08f)*(1-E(hit+.08f,hit+.34f));
                        p.x-=(i==2?.21f:.14f)*E(hit,hit+.22f);
                        m.x-=.29f*E(hit-.24f,hit+.12f);
                        ambushRecoil+=recoil;
                        ambushTwist+=i==1?-recoil:recoil;
                        if(elapsed<hit)continue;
                        kick+=strength*Exp(-16*(elapsed-hit));
                        if(hits>i)continue;
                        hits++;
                        player.Timed("Hit",i==2?.54f:.43f,.035f);
                        hunter.AmbushContact(p+Vector3.up*.66f+(m-p).normalized*.15f);
                    }
                    hero.SetPositionAndRotation(p,Quaternion.Slerp(turn,CrawlFacing(m-p),E(0,.38f)));
                    if(elapsed<.63f)hunter.CrawlerShot("Pounce",elapsed,m,CrawlFacing(p-m));
                    else if(elapsed<rake)hunter.CrawlerShot("Land",elapsed-.63f,m,CrawlFacing(p-m));
                    else if(elapsed<rake+1.5f)hunter.CrawlerShot("Slash",elapsed-rake,m,CrawlFacing(p-m));
                    else hunter.CrawlerShot("GuardRetreat",elapsed-rake-1.5f,m,CrawlFacing(p-m));
                    var focus=(m+p)*.5f+Vector3.up*(1.14f-.26f*E(.86f,1.3f));
                    var eye=Vector3.Lerp(new Vector3(14.27f,1.52f,35.93f),sideEye,E(0,counter));
                    CrawlCamera(eye,focus,66+5*skid-4*kick,kick);
                    yield return null;
                }
                yelpScale=ambushTwist=ambushRecoil=0;
                // Resume the original pursuit and two crowbar swings at the end of the skid.
                for(float t=chaseStart+(elapsed-counter);t<4.12f;t+=Time.deltaTime){
                    float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
                    AmbushRetreat(t,out var p,out var m);
                    m=Vector3.Lerp(m,clash+Vector3.forward*.36f,E(2.44f,2.85f));
                    p=Vector3.Lerp(p,clash-Vector3.forward*.34f,E(2.38f,2.82f));
                    p=Vector3.Lerp(p,heroEnd,E(2.85f,3.4f));
                    m=Vector3.Lerp(m,monsterEnd,E(2.85f,3.36f));
                    m.y+=.21f*Sin(PI*E(2.85f,3.36f));
                    var face=CrawlFacing(m-p);
                    hero.SetPositionAndRotation(p,Quaternion.Slerp(turn,face,E(0,.38f)));
                    var facing=CrawlFacing(p-m);
                    (string action,float at)=t switch{
                        <GuardHit=>("GuardRetreat",GuardStart),
                        <2.41f=>("Rebound",GuardHit),<2.85f=>("Rush",2.41f),<3.42f=>("Rebound",2.85f),_=>("Idle",3.42f)
                    };
                    hunter.CrawlerShot(action,t-at,m,facing);
                    if(beat==1){player.Animate("Run",.08f);beat++;}
                    if(beat==2&&t>=1.68f){player.Timed("ArcDown",.67f,.05f);player.BeginBedStrike();beat++;}
                    if(beat==3){
                        player.SwingBedStrike(GuardHit-t);
                        if(t>=GuardHit){player.BedImpact(m+Vector3.up*.63f,face*Vector3.back);beat++;}
                    }
                    if(beat==4&&t>=2.51f){hunter.CrawlCue("Rush",.49f);player.Timed("ArcDown",.68f,.055f);player.BeginBedStrike();beat++;}
                    if(beat==5){
                        player.SwingBedStrike(2.85f-t);
                        if(t>=2.85f){hunter.CrawlCue("Crash",.51f);player.BedImpact(clash+Vector3.up*.77f,Vector3.back);player.Struggle();beat++;}
                    }
                    if(beat==6&&t>=3.41f){player.Animate("Idle",.18f);beat++;}
                    float kick=.72f*Exp(-14*Abs(t-GuardHit))+1.45f*Exp(-13*Abs(t-2.85f));
                    ambushGuard=1-E(1.04f,1.22f);
                    float wide=1-E(1.04f,1.42f);
                    var focus=(m+p)*.5f+Vector3.up*(.79f+.09f*wide);
                    var eye=Vector3.Lerp(sideEye,new Vector3(15.41f,1.92f,37.8f),E(1.08f,2.71f));
                    eye=Vector3.Lerp(eye,new Vector3(14.31f,2.26f,35.92f),E(2.85f,4.1f));
                    CrawlCamera(eye,focus,61+10*wide+10*E(2.84f,3.15f)-6*kick,kick);
                    yield return null;
                }
                thoracicDoor.Swing(0,side);
                thoracicDoor.CrawlerSealed=true;
                player.Teleport(heroEnd);
                hero.rotation=CrawlFacing(monsterEnd-heroEnd);
                player.yaw=hero.eulerAngles.y-14;
                player.pitch=25;
                hunter.StartCrawlFight();
            }finally{
                ambushGuard=ambushRecoil=ambushTwist=ambushBrace=yelpScale=0;
                windowStance=null;
                FinishCrawlerShot(lens,power);
            }
        }

        internal IEnumerator CrawlerGrab(WardMonster hunter,AudioClip impact){
            InSequence=oxygenSequence=true;
            struggleTaps=lastTap=0;
            pressedAt=-10;
            player.PrepareForBite();
            var from=player.transform.rotation;
            hunter.StartClinch();
            var forward=hunter.transform.forward;
            var face=CrawlFacing(-forward);
            var focus=player.transform.position-forward*.34f+Vector3.up*.97f;
            var side=Vector3.Cross(Vector3.up,forward).normalized;
            float Room(Vector3 dir)=>Physics.SphereCast(focus,.15f,dir,out var hit,2.1f,1,QueryTriggerInteraction.Ignore)?Max(.1f,hit.distance-.06f):2.1f;
            if(Room(side)<Room(-side))side=-side;
            float room=Room(side);
            var power=player.flashlight.intensity;
            var lens=player.view.fieldOfView;
            player.flashlight.enabled=true;
            EnsureBiteInk();
            var prompt=new DrainPrompt(player.view,biteInk,hidePrompt,Binding(UnityEngine.InputSystem.Key.A),Binding(UnityEngine.InputSystem.Key.D));
            bloodAt=Time.time;
            try{
                float next=.5f;
                for(float t=0;!ending&&player.hp>0;t+=Time.deltaTime){
                    player.transform.rotation=Quaternion.Slerp(from,face,Clamp01(t/.14f));
                    ReadEscape();
                    if(struggleTaps>=EscapeTaps||t>=DrainLimit)break;
                    float effort=lastTap*Exp(-9*(Time.time-pressedAt));
                    hunter.GripFrame(effort,0);
                    while(t>=next){
                        next+=.5f;
                        player.WardDamage(impact,5,.52f);
                        hunter.CrawlCue("Wrench",.52f);
                        bloodAt=Time.time;
                    }
                    biteInk.SetFloat("_Age",Time.time-bloodAt);
                    biteInk.SetFloat("_Aspect",player.view.aspect);
                    biteInk.SetFloat("_Seed",Repeat(bloodAt,1));
                    float tug=Exp(-13*(Time.time-bloodAt));
                    var look=focus+Vector3.up*(.017f*Sin(17*t)-.052f*tug);
                    var eye=look+side*Min(room,1.79f+.12f*Cos(4*t)-.14f*tug)+Vector3.up*.19f+
                        forward*(.14f*Sin(3*t)+.065f*effort);
                    CrawlCamera(eye,look,59-4*tug,1.08f*tug+.45f*Abs(effort));
                    prompt.Update(head.position,hunter.transform.position+Vector3.up,t,lastTap,Time.time-pressedAt);
                    yield return null;
                }
                if(!ending&&player.hp>0){
                    prompt.HideKeys();
                    player.Timed("Hit",.38f,.04f);
                    for(float r=0;r<.32f;r+=Time.deltaTime){
                        float free=SmoothStep(0,1,r/.26f);
                        hunter.GripFrame(0,free);
                        CrawlCamera(focus+side*room+Vector3.up*.19f,focus,59+7*free,Exp(-15*r));
                        yield return null;
                    }
                }
            }finally{
                prompt.Dispose();
                oxygenSequence=false;
                hunter.ReleaseCrawlerGrip();
                if(!ending&&player.hp>0)FinishCrawlerShot(lens,power);
            }
        }

        internal IEnumerator CrawlerExit(WardMonster hunter){
            StopBattleMusic();
            InSequence=crawlerScene=true;
            var power=player.flashlight.intensity;
            var lens=player.view.fieldOfView;
            var hero=player.transform;
            player.PrepareForBite();
            if(player.Tool!=1)player.ToggleEquipment(1);
            player.flashlight.enabled=true;
            var outside=OutsideWindow;
            var at=hunter.transform.position;
            var facing=hunter.transform.rotation;
            var look=at+Vector3.up*.64f;
            var toward=Vector3.ProjectOnPlane(hero.position-at,Vector3.up).normalized;
            if(toward.sqrMagnitude<.01f)toward=hunter.transform.forward;
            var axis=toward;
            float best=0;
            // The last hit can land against a wall or between the desk and chair.
            for(int i=0;i<8;i++){
                var dir=Quaternion.AngleAxis((i%2==0?1:-1)*(22.5f+45*(i/2)),Vector3.up)*toward+Vector3.up*.25f;
                float room=Physics.SphereCast(look,.12f,dir,out var hit,1.85f,1,QueryTriggerInteraction.Ignore)?hit.distance:1.85f;
                if(room>best){best=room;axis=dir.normalized;}
                if(best>=1.84f)break;
            }
            try{
                player.SetPlayerVisible(false);
                hunter.CrawlCue("Pain",.68f);
                for(float t=0;t<1.38f;t+=Time.deltaTime){
                    var turn=Quaternion.Slerp(facing,CrawlFacing(toward),SmoothStep(0,1,t/.42f));
                    hunter.CrawlerShot("Pain",t,at,turn);
                    CrawlCamera(look+axis*Max(.32f,best-.18f*t),look,59,Exp(-9*t));
                    yield return null;
                }

                // Cut on the raised crowbar to the open aisle beside the window.
                var p=new Vector3(13.35f,.014f,39.96f);
                var victim=new Vector3(13.34f,.012f,38.81f);
                var dodge=new Vector3(12.86f,.012f,38.33f);
                var firstStep=new Vector3(13.35f,.014f,39.58f);
                var follow=new Vector3(13.15f,.014f,39.12f);
                var chase=new Vector3(13.22f,.014f,39.36f);
                var bluff=new Vector3(13.41f,.012f,37.95f);
                windowStance=new WindowStance(player);
                player.SetPlayerVisible(true);
                player.ShowEquipment(true);
                player.Timed("ArcDown",.66f,.05f);
                player.BeginBedStrike();
                var sweep=Resources.Load<AudioClip>("Foley/BarAirB");
                const float retreat=.5f,feint=retreat+.54f;
                int beat=0;
                for(float t=0;t<feint+.62f;t+=Time.deltaTime){
                    float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
                    // The return swing crosses at 42%. Telegraph a third blow, then interrupt it.
                    if(beat==0){
                        player.SwingBedStrike(.32f-t);
                        if(t>=.46f){player.Timed("ArcIn",.57f,.065f);beat++;}
                    }
                    if(beat==1&&t>=.55f){cues.PlayOneShot(sweep,.38f);beat++;}
                    if(beat==2&&t>=.96f){player.Timed("ArcDown",1.04f,.085f);beat++;}
                    if(beat==3&&t>=feint+.07f){hunter.CrawlCue("Rush",.55f);beat++;}
                    if(beat==4&&t>=feint+.19f){player.Timed("Hit",.79f,.06f);beat++;}
                    var pose=Vector3.Lerp(p,firstStep,E(.055f,.37f));
                    pose=Vector3.Lerp(pose,follow,E(.47f,.84f));
                    pose=Vector3.Lerp(pose,chase,E(feint+.16f,feint+.36f));
                    float back=InverseLerp(retreat,feint,t);
                    float snap=E(feint+.095f,feint+.26f)*(1-E(feint+.31f,feint+.58f));
                    var m=Vector3.Lerp(Vector3.Lerp(victim,dodge,E(.12f,.46f)),launchSpot,back);
                    m=Vector3.Lerp(m,bluff,snap);
                    hero.SetPositionAndRotation(pose,CrawlFacing(Vector3.Lerp(victim,m,E(.32f,.64f))-pose));
                    guardWeight=E(feint+.13f,feint+.29f);
                    facing=CrawlFacing(pose-m);
                    if(t<retreat)hunter.CrawlerShot("Dodge",Max(0,t-.11f),m,facing);
                    else if(t<feint)hunter.CrawlerShot("Backpedal",t-retreat,m,facing);
                    else hunter.CrawlerShot("Feint",t-feint,m,facing);
                    var eye=Vector3.Lerp(new Vector3(11.52f,1.43f,39.16f),new Vector3(11.45f,1.22f,38.42f),E(.33f,1.12f));
                    var target=Vector3.Lerp(pose,m,.51f)+Vector3.up*(.82f+.14f*snap);
                    CrawlCamera(eye,target,65-7*snap,.56f*Exp(-22*Abs(t-feint-.26f)));
                    yield return null;
                }

                var aim=CrawlFacing(outside-launchSpot);
                var alarmed=hero.rotation;
                var corner=new Vector3(12.24f,1.68f,36.12f);
                var stop=new Vector3(14.745f,.014f,37.68f);
                var bend=new Vector3(13.38f,.014f,37.72f);
                bool running=false,arrived=false,going=false;
                const float reveal=.64f,depart=1.32f,halt=2.28f;
                player.Animate("Idle",.16f);
                float distance=Vector3.Distance(chase,bend)+Vector3.Distance(bend,stop);
                for(float clock=0;clock<2.78f;clock+=Time.deltaTime){
                    // Let the audience catch the sideways glance before cutting back to the leap.
                    float t=clock<.81f?clock*reveal/.81f:clock-.17f;
                    float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
                    windowChaseTime=t;
                    float flight=Max(0,t-reveal);
                    if(t>=reveal&&!going){going=true;hunter.CrawlCue("Escape",.64f);}
                    float leap=Clamp01((flight-.19f)/.59f);
                    var m=Vector3.Lerp(launchSpot,outside,leap);
                    m.y+=.58f*Sin(PI*leap);
                    float beyond=Max(0,flight-.78f);
                    m+=Vector3.right*(4*beyond)-Vector3.up*(2*beyond+4.9f*beyond*beyond);
                    hunter.CrawlerShot(t<reveal?"Idle":"Escape",t<reveal?t:flight,m,Quaternion.Slerp(facing,aim,E(.48f,.83f)));
                    guardWeight=1-E(1.04f,1.42f);
                    if(!running&&t>=depart-.04f){running=true;player.Animate("Run",.075f);}
                    if(!arrived&&t>=halt-.075f){arrived=true;player.Animate("Idle",.14f);}
                    // Short gathering step, full sprint, then take up the momentum at the sill.
                    const float ramp=.105f;
                    float elapsed=Clamp(t-depart,0,halt-depart);
                    float remaining=halt-depart-elapsed;
                    float speed=distance/(halt-depart-ramp);
                    if(running&&!arrived)player.UpdateGait(speed*Clamp(Min(elapsed,remaining)/ramp,.57f,1),true);
                    float run=(elapsed<ramp?elapsed*elapsed/(2*ramp):remaining<ramp?
                        halt-depart-ramp-remaining*remaining/(2*ramp):elapsed-.5f*ramp)/(halt-depart-ramp);
                    var pos=Vector3.Lerp(chase,bend,run*2)+Vector3.Lerp(Vector3.zero,stop-bend,run*2-1);
                    // Round the corner without cutting across the visitor chair.
                    if(run>.38f&&run<.62f){
                        float k=InverseLerp(.38f,.62f,run);
                        pos=Vector3.Lerp(Vector3.Lerp(chase,bend,.76f+.24f*k),Vector3.Lerp(bend,stop,.24f*k),k);
                    }
                    var glance=Quaternion.Slerp(alarmed,CrawlFacing(bend-chase),E(.46f,1.26f));
                    hero.SetPositionAndRotation(pos,Quaternion.Slerp(glance,CrawlFacing(stop-bend),E(1.61f,1.97f)));
                    if(t<reveal){
                        var eye=chase+new Vector3(-.54f+.19f*E(0,.58f),1.46f,-1.04f);
                        CrawlCamera(eye,chase+new Vector3(.01f,1.37f,-.06f),43);
                    }else{
                        var action=Vector3.Lerp(launchSpot,outside,.55f*leap)+Vector3.up*.82f;
                        var focus=Vector3.Lerp(action,pos+Vector3.up*.96f,E(1.2f,1.91f));
                        CrawlCamera(Vector3.Lerp(corner,new Vector3(13.02f,1.46f,36.17f),E(1.21f,2.48f)),focus,65);
                    }
                    yield return null;
                }
                windowChaseTime=-1;
                hunter.gameObject.SetActive(false);
                RememberLoot(CrawlerLoot.Escaped);
                ShowCrawlerRewards();
                opening.Begin(player,ArrivalDialogue.Scene.CrawlerEscaped);
                for(float t=0;t<2.26f||opening.BlocksInput;t+=Time.deltaTime){
                    tauntTime=t;
                    var eye=new Vector3(15.57f,1.54f,35.98f+.08f*SmoothStep(0,1,t/1.8f));
                    CrawlCamera(eye,stop+new Vector3(.16f,1.36f,0),58);
                    yield return null;
                }
                tauntTime=-1;
                var turnBack=CrawlFacing(launchSpot-stop);
                var from=hero.rotation;
                for(float t=0;t<.78f;t+=Time.deltaTime){
                    var k=SmoothStep(0,1,t/.55f);
                    hero.rotation=Quaternion.Slerp(from,turnBack,k);
                    var eye=Vector3.Lerp(new Vector3(15.57f,1.54f,36.06f),new Vector3(15.39f,1.72f,36.12f),k);
                    CrawlCamera(eye,Vector3.Lerp(stop+new Vector3(.16f,1.36f,0),launchSpot+Vector3.up*.24f,k),58+4*k);
                    yield return null;
                }
                player.yaw=hero.eulerAngles.y;
                player.pitch=29;
            }finally{
                guardWeight=0;
                windowStance=null;
                windowChaseTime=tauntTime=-1;
                player.SetPlayerVisible(true);
                thoracicDoor.CrawlerSealed=false;
                Destroy(hunter.gameObject);
                thoracicHunter=null;
                FinishCrawlerShot(lens,power);
            }
        }
    }
}

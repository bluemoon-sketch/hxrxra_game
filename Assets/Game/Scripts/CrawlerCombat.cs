using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class WardMonster {
        enum Crawl { Scene, Chase, Windup, Rush, Scratch, Leap, Ceiling, Mark, Drop, Land, Latch, Hold, Recover, Dazed }
        Crawl crawl;
        CrawlerMotion crawlMotion;
        string crawlAction;
        float crawlTime,rearCooldown,nextScrape,fractureTime=-1;
        int crawlPattern,clawHits;
        Vector3 crawlTakeoff,landing;
        // The impact stays fixed on the warning. Leave space for both controllers after the hit.
        Vector3 LandingSpot(){
            var hero=Flat(tour.player.transform.position);
            var offset=strikeOrigin-hero;
            var axis=offset.sqrMagnitude>.01f?offset.normalized:-strikeForward;
            for(int ring=0;ring<=3;ring++){
                for(int i=0;i<(ring==0?1:16);i++){
                    var p=strikeOrigin+Quaternion.AngleAxis(22.5f*(i%2==0?i/2:-(i+1)/2),Vector3.up)*axis*(ring*.39f);
                    if((p-hero).sqrMagnitude<.67f*.67f)continue;
                    if(!Physics.CheckCapsule(p+Vector3.up*.36f,p+Vector3.up*.63f,.34f,1,QueryTriggerInteraction.Ignore))return p;
                }
            }
            return crawlTakeoff;
        }
        const float CeilingY=3.64f,DropRadius=2.12f,MarkTime=.91f,DropTime=.23f;
        const int CrawlPower=30;

        internal void InitCrawler(){
            maxHP=HP=40;
            body.enabled=false;
            body.radius=.32f;
            body.height=.92f;
            body.center=Vector3.up*.46f;
            path=new WardPath(body.radius,body.height);
            crawlMotion=new CrawlerMotion(transform);
            PrepareClaws();
            RenderPipelineManager.beginCameraRendering+=DrawCrawlerFloor;
            CrawlState(Crawl.Scene,"Pounce");
        }

        void CrawlState(Crawl state,string motion){
            crawl=state;
            crawlAction=motion;
            crawlTime=0;
            switch(state){
                case Crawl.Windup:CrawlCue("Windup",.62f);break;
                case Crawl.Rush:CrawlCue("Rush",.64f);break;
                case Crawl.Leap:CrawlCue("Jump",.63f);break;
                case Crawl.Land:CrawlCue("Land",.64f);break;
                case Crawl.Hold:CrawlCue("Grip",.63f);break;
                case Crawl.Recover when motion=="Rebound":CrawlCue("Crash",.56f);break;
            }
            if(state==Crawl.Chase)path.Reset();
        }
        internal void CrawlerShot(string motion,float time,Vector3 at,Quaternion facing){
            body.enabled=false;
            crawl=Crawl.Scene;
            crawlAction=motion;
            crawlTime=time;
            transform.SetPositionAndRotation(at,facing);
        }
        internal void StartCrawlFight(){
            body.enabled=true;
            Pursuing=true;
            CrawlState(Crawl.Chase,"Run");
        }
        internal void ReleaseCrawlerGrip(){
            clinch=null;
            CrawlState(Crawl.Recover,"Rebound");
        }

        void HitCrawler(int units){
            if(HP<=0||!body.enabled||crawl is Crawl.Scene or Crawl.Hold)return;
            var relative=Flat(tour.player.transform.position-transform.position);
            bool rear=rearCooldown<=0&&Vector3.Dot(transform.forward,relative.normalized)<-.5f;
            HP=Max(0,HP-units*(rear?2:1));
            if(HP==0){
                Pursuing=false;
                body.enabled=false;
                tour.StartCoroutine(tour.CrawlerExit(this));
            }else if(rear){
                rearCooldown=10;
                CrawlState(Crawl.Dazed,"Stun");
                Vocalize(false);
            }
        }

        bool ClawReach(Vector3 delta,float reach,float cosine){
            if(delta.sqrMagnitude>reach*reach||Vector3.Dot(delta.normalized,transform.forward)<cosine)return false;
            var start=transform.position+Vector3.up*.63f;
            return !Physics.Linecast(start,start+delta,1,QueryTriggerInteraction.Ignore);
        }

        void TickCrawler(){
            float dt=Time.deltaTime;
            if(dt<=0||HP<=0||crawl==Crawl.Scene)return;
            if(crawl==Crawl.Hold){crawlTime+=dt;return;}
            if(tour.BlockMonsters||tour.player.hp<=0)return;
            rearCooldown=Max(0,rearCooldown-dt);
            if(fractureTime>=0&&(fractureTime+=dt)>2.35f){
                StopPattern();
                fractureTime=-1;
            }
            var player=tour.player;
            var delta=Flat(player.transform.position-transform.position);
            float t=crawlTime+=dt;
            switch(crawl){
                case Crawl.Chase:
                    var aim=Flat(path.Next(transform.position,player.transform.position)-transform.position);
                    Turn(aim,dt*1.6f);
                    var next=crawlPattern%4;
                    bool ready=next==2||ClawReach(delta,next==0?3.7f:next==1?1.95f:1.53f,.62f);
                    if((t>.38f&&ready)||t>2.4f){
                        // If furniture prevents contact, use the ceiling to get back into reach.
                        if(!ready)next=2;
                        else crawlPattern++;
                        if(next==2||next==3)Vocalize(true);
                        switch(next){
                            case 0:CrawlState(Crawl.Windup,"Windup");break;
                            case 1:clawHits=0;CrawlState(Crawl.Scratch,"Slash");break;
                            case 2:
                                crawlTakeoff=transform.position;
                                body.enabled=false;
                                CrawlState(Crawl.Leap,"Jump");
                                break;
                            case 3:CrawlState(Crawl.Latch,"Grab");break;
                        }
                    }else if(aim.sqrMagnitude>.001f&&(!ready||delta.magnitude>(next==0?2.15f:.91f)))
                        body.Move(Vector3.ClampMagnitude(aim,4.45f*dt));
                    break;
                case Crawl.Windup:
                    if(t<.27f)Turn(delta,dt);
                    if(t>=.72f)CrawlState(Crawl.Rush,"Rush");
                    break;
                case Crawl.Rush:
                    var collision=body.Move(transform.forward*(9.7f*dt));
                    if(ClawReach(Flat(player.transform.position-transform.position),1.09f,-.1f)){
                        player.WardDamage(contactSound,20);
                        player.WardRecoil(transform.position);
                        CrawlState(Crawl.Recover,"Rebound");
                    }else if(t>.53f||(collision&CollisionFlags.Sides)!=0)CrawlState(Crawl.Recover,"Rebound");
                    break;
                case Crawl.Scratch:
                    if(delta.sqrMagnitude>.001f)
                        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),58*dt);
                    body.Move(transform.forward*(.87f*dt));
                    while(clawHits<20&&t>=.25f+.5f*clawHits){
                        clawHits++;
                        if(!player.Dodging&&ClawReach(Flat(player.transform.position-transform.position),1.64f,.22f)){
                            player.WardDamage(contactSound,5,.37f);
                            splatterPoint=player.transform.position+Vector3.up*.53f-transform.forward*.17f;
                            splatterAt=Time.time;
                        }
                    }
                    if(t>=10)CrawlState(Crawl.Recover,"Idle");
                    break;
                case Crawl.Leap:
                    float rise=Clamp01((t-.13f)/.44f);
                    transform.position=Vector3.Lerp(crawlTakeoff,new Vector3(crawlTakeoff.x,CeilingY,crawlTakeoff.z),1-(1-rise)*(1-rise));
                    transform.rotation=Quaternion.Euler(0,transform.eulerAngles.y,0)*Quaternion.AngleAxis(180*SmoothStep(0,1,rise),Vector3.forward);
                    if(rise>=1)CrawlState(Crawl.Ceiling,"Ceiling");
                    break;
                case Crawl.Ceiling:
                    if(delta.sqrMagnitude>.0001f)
                        transform.rotation=Quaternion.LookRotation(delta,Vector3.down);
                    transform.position+=Vector3.ClampMagnitude(delta,dt*5.9f);
                    if(t>.32f&&Flat(player.transform.position-transform.position).sqrMagnitude<.0001f){
                        strikeOrigin=Flat(transform.position);
                        strikeForward=Flat(transform.forward).normalized;
                        StopPattern();
                        fractureTime=-1;
                        SampleFloor(DropRadius);
                        Vocalize(true);
                        CrawlState(Crawl.Mark,"Idle");
                    }
                    break;
                case Crawl.Mark:
                    if(t>=MarkTime){
                        landing=LandingSpot();
                        CrawlState(Crawl.Drop,"Drop");
                    }
                    break;
                case Crawl.Drop:
                    float fall=Clamp01(t/DropTime);
                    transform.position=Vector3.Lerp(strikeOrigin,landing,fall*fall)+Vector3.up*Lerp(CeilingY,.016f,fall*fall);
                    transform.rotation=Quaternion.LookRotation(strikeForward)*Quaternion.AngleAxis(180*(1-SmoothStep(0,1,fall)),Vector3.forward);
                    if(fall>=1){
                        StartFracture(0);
                        fractureTime=0;
                        if(InsideWarning(player.transform.position,DropRadius)){
                            player.WardDamage(contactSound,CrawlPower);
                            player.WardRecoil(transform.position,.48f);
                        }
                        body.enabled=true;
                        body.Move(Vector3.zero);
                        CrawlState(Crawl.Land,"Land");
                    }
                    break;
                case Crawl.Latch:
                    if(t<.22f)Turn(delta,dt);
                    if(t>.24f&&t<.45f)body.Move(transform.forward*(3.2f*dt));
                    if(t>=.39f){
                        if(!tour.InSequence&&!player.Dodging&&ClawReach(Flat(player.transform.position-transform.position),1.33f,.33f)&&!tour.EatingCheese){
                            CrawlState(Crawl.Hold,"Hold");
                            tour.StartCoroutine(tour.CrawlerGrab(this,contactSound));
                        }else CrawlState(Crawl.Recover,"Idle");
                    }
                    break;
                case Crawl.Dazed:
                case Crawl.Land:
                case Crawl.Recover:
                    if(t>=(crawl==Crawl.Dazed?1.5f:crawl==Crawl.Land?1.16f:.84f))
                        CrawlState(Crawl.Chase,"Run");
                    break;
            }
        }

        void PoseCrawler(){
            turnGait.Sample(transform,crawl==Crawl.Chase,false,42);
            crawlMotion.Sample(crawlAction,crawlTime,turnGait.lead,turnGait.plant);
            if(crawl==Crawl.Hold)PoseClinch();
            TraceClaws();
            bool guarding=crawlAction=="GuardRetreat"&&crawlTime is >=.22f and <1.13f;
            if(Time.deltaTime>0&&Time.time>=nextScrape&&(guarding||crawlAction is "Run" or "Rush" or "Ceiling" or "Backpedal")){
                bool overhead=crawlAction=="Ceiling";
                string key=stepSide++%2==0?"StepA":"StepB";
                CrawlCue(key,overhead?.25f:.31f);
                nextScrape=Time.time+(overhead?.20f:crawlAction=="Rush"?.135f:(guarding||crawlAction=="Backpedal")?CrawlerMotion.RetreatCycle*.5f:.17f);
            }
        }
        void DrawCrawlerFloor(ScriptableRenderContext context,Camera camera){
            if(!warning||crawl==Crawl.Scene||camera!=tour.player.view)return;
            if(fractureTime>=0){
                DrawFragments(fractureTime);
                if(fractureTime<BurstDuration)DrawStrikeFX(fractureTime,TrailHands.None,88);
                warning.SetFloat("_ImpactTime",fractureTime);
            }
            warning.SetFloat("_Progress",crawl==Crawl.Mark?Clamp01(crawlTime/MarkTime):1);
            var draw=new RenderParams(warning){camera=tour.player.view,worldBounds=new Bounds(strikeOrigin,Vector3.one*7),receiveShadows=false};
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6);
        }
    }
}

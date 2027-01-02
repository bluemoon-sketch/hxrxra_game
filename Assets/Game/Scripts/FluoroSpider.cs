using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // A short, room-local fight. Do not advance the orthopedics nest or its save bits.
    internal sealed class FluoroSpider : MonoBehaviour, IStrikeTarget {
        HospitalTour tour;
        SpiderNest.Hatchling young;
        CapsuleCollider target;
        AudioSource voice;
        WardPath path;
        FluoroSpider sibling;
        FluoroSpider[] brood;
        internal const float LungRadius=.235f;
        float flank;
        bool lung;
        AudioClip foot,nip,call;
        int hits;
        float wait,windup,clock,step,flinch;
        bool struck;
        Quaternion biteFacing;
        internal int MaxHits=>lung?9:5;
        internal int Remaining=>MaxHits-hits;
        internal bool Dead=>Remaining<=0;
        internal void Bind(HospitalTour owner,int index,bool lungRoom=false){
            tour=owner;
            lung=lungRoom;
            gameObject.layer=10;
            var skin=GetComponent<SkinnedMeshRenderer>();
            skin.updateWhenOffscreen=true;
            transform.localScale=Vector3.one*BodyScale;
            young=new SpiderNest.Hatchling{root=transform,bones=skin.bones,stride=index*1.93f};
            float radius=lung?LungRadius:.32f,height=lung?.76f:.98f;
            path=new WardPath(radius,height);
            target=gameObject.AddComponent<CapsuleCollider>();
            // The models are scaled differently. Keep combat volumes in metres.
            target.radius=radius/transform.lossyScale.x;
            target.height=height/transform.lossyScale.y;
            target.center=Vector3.up*(target.height*.5f);
            target.enabled=false;
            voice=gameObject.AddGameAudio();
            voice.spatialBlend=.83f;
            voice.dopplerLevel=0;
            voice.minDistance=2.4f;
            AudioClip Sound(string key)=>Resources.Load<AudioClip>("WardAudio/Spider"+key);
            foot=Sound("Scuttle"+(index%2));
            nip=Sound("Nip"+(index%2));
            call=Sound("Chirp"+(index%2));
            wait=lung?.14f+.24f*index:.34f+.31f*index;
            flank=index==0?0:(index%2==0?1:-1)*(index<3?.57f:1);
        }
        float BodyScale=>lung?1.43f:2.22f;
        internal void Land(FluoroSpider[] group){
            brood=group;
            target.enabled=true;
        }
        internal void Lower(float dt,float progress)=>young.Crawl(dt,.54f*(1-progress));
        internal void Engage(FluoroSpider other){
            sibling=other;
            target.enabled=true;
        }
        public void Hit(int damage,Vector3 point,int hitUnits=1){
            if(!target.enabled||Dead||tour.BlockMonsters)return;
            // Count distinct swings, including a cutter strike, exactly once.
            hits++;
            if(Dead){
                target.enabled=false;
                voice.PlayOneShot(call,.39f);
                Destroy(gameObject,.41f);
                return;
            }
            flinch=.16f;
        }
        void Update(){
            float dt=Time.deltaTime;
            if(Dead){
                clock+=dt;
                var pos=transform.position;
                pos.y=MoveTowards(pos.y,.025f,dt*2.5f);
                transform.position=pos;
                young.Crawl(0,SmoothStep(0,1,clock/.14f));
                float size=BodyScale*(1-SmoothStep(0,1,(clock-.14f)/.25f));
                transform.localScale=new Vector3(size,size*(1-.77f*SmoothStep(0,1,clock/.15f)),size);
                return;
            }
            bool snared=lung&&tour.LungBound;
            if(!target.enabled||(tour.BlockMonsters&&!snared)||dt<=0||tour.player.hp<=0)return;
            var hero=tour.player;
            var here=transform.position;
            var end=hero.transform.position;
            end.y=here.y;
            var delta=end-here;
            float range=lung?.82f:.92f;
            const float height=.42f;
            bool close=delta.sqrMagnitude<range*range&&!Physics.Linecast(here+Vector3.up*height,
                end+Vector3.up*height,1,QueryTriggerInteraction.Ignore);
            wait-=dt;
            step-=dt;
            flinch-=dt;
            if(windup>0){
                // Finish facing the original target before the hit, even on a reversal.
                transform.rotation=Quaternion.RotateTowards(transform.rotation,biteFacing,1080*dt);
                windup-=dt;
                float phase=Clamp01(1-windup/.75f);
                if(!struck&&(lung?phase>=.56f:windup<=.2f)){
                    struck=true;
                    if(close&&Vector3.Dot(transform.forward,delta.normalized)>.31f){
                        if(snared)hero.WardDamage(nip,1,.34f);
                        else hero.BileContact(lung?1:5,nip);
                    }
                }
                if(lung)young.Bite(phase);
                else{
                    float lift=Sin(PI*Clamp01(1-windup/.43f));
                    young.Crawl(dt,lift);
                    transform.position=new Vector3(here.x,.025f+.20f*lift,here.z);
                }
                if(windup<=0)wait=1.02f;
                return;
            }
            if(close&&wait<=0){
                biteFacing=delta.sqrMagnitude>.001f?Quaternion.LookRotation(delta):transform.rotation;
                transform.rotation=Quaternion.RotateTowards(transform.rotation,biteFacing,1080*dt);
                windup=lung?.75f:.43f;
                struck=false;
                voice.PlayOneShot(call,.28f);
                return;
            }
            young.Crawl(dt,Max(0,flinch)*4);
            if(flinch>0)return;
            if(brood!=null){
                CirclePlayer(here,end,close,dt);
                return;
            }
            if(close)return;
            Vector3 next=path.Next(here,end);
            next.y=here.y;
            var dir=(next-here).normalized;
            if(dir.sqrMagnitude<.01f)return;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),640*dt);
            var advance=Vector3.MoveTowards(here,next,1.82f*dt)-here;
            if(sibling&&!sibling.Dead){
                var away=Vector3.ProjectOnPlane(here-sibling.transform.position,Vector3.up);
                if(away.sqrMagnitude<1.1f){
                    var tangent=Vector3.Cross(Vector3.up,away.normalized);
                    if(Vector3.Dot(tangent,dir)<0)tangent=-tangent;
                    var spread=(away.normalized+tangent)*.5f;
                    var side=Vector3.Lerp(advance,spread*advance.magnitude,InverseLerp(1.05f,.68f,away.magnitude));
                    if(!Physics.CheckCapsule(here+side+Vector3.up*.33f,here+side+Vector3.up*.65f,
                        .32f,1,QueryTriggerInteraction.Ignore))advance=side;
                }
            }
            transform.position=here+advance;
            if(step<=0){
                step=.31f;
                voice.PlayOneShot(foot,.21f);
            }
        }

        void CirclePlayer(Vector3 here,Vector3 end,bool close,float dt){
            var delta=end-here;
            var inward=delta.normalized;
            var side=Vector3.Cross(Vector3.up,inward);
            var steer=Vector3.zero;
            foreach(var other in brood){
                if(!other||other==this||!other.target.enabled)continue;
                var away=here-other.transform.position;
                away.y=0;
                float gap=away.magnitude;
                float spacing=lung&&other.lung?.78f:1.05f;
                if(gap<spacing)steer+=away.normalized*(1-gap/spacing)*1.9f;
            }
            // Fan out on the ground. Once in reach, sidestep only between bites.
            var approach=close?inward*Clamp((delta.magnitude-.68f)*5,-.8f,.8f):
                Vector3.ProjectOnPlane(path.Next(here,end)-here,Vector3.up).normalized;
            float circle=close?.62f*Clamp01(wait*2):.93f*InverseLerp(2.1f,.9f,delta.magnitude);
            // When a neighbour is directly behind, slip around it rather than backing
            // into the same chair. The sign is just a tie-breaker for head-on meetings.
            if(close&&steer.sqrMagnitude>.18f){
                float turn=Vector3.Dot(side,steer);
                if(Abs(turn)<.1f)turn=flank;
                steer=side*Sign(turn)*1.24f;
            }
            var velocity=Vector3.ClampMagnitude(approach+side*(flank*circle)+steer,1);
            var facing=close?inward:velocity;
            if(facing.sqrMagnitude>.001f)
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(facing),620*dt);
            bool Clear(Vector3 p)=>!Physics.CheckCapsule(p+Vector3.up*(lung?.28f:.35f),p+Vector3.up*(lung?.50f:.65f),
                lung?LungRadius:.32f,1,QueryTriggerInteraction.Ignore);
            float speed=close?1.12f:1.82f;
            var next=here+velocity*(dt*speed);
            if(!Clear(next)){
                // Slide around a cabinet or chair instead of pinning the whole brood behind it.
                next=here+(close?inward:approach)*(dt*speed);
                if(!Clear(next)){
                    next=here-side*(Sign(Vector3.Dot(velocity,side))*dt*speed);
                    if(!Clear(next))return;
                }
            }
            if((next-here).sqrMagnitude<.000001f)return;
            transform.position=next;
            if(step<=0){
                step=.31f;
                voice.PlayOneShot(foot,.21f);
            }
        }
    }
}

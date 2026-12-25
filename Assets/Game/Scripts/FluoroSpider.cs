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
        bool lung;
        AudioClip foot,nip,call;
        int hits;
        float wait,windup,clock,step,flinch;
        bool struck;
        internal const int MaxHits=5;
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
            const float radius=.32f,height=.98f;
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
            wait=.34f+.31f*index;
        }
        float BodyScale=>lung?1.62f:2.22f;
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
            const float range=.92f;
            const float height=.42f;
            bool close=delta.sqrMagnitude<range*range&&!Physics.Linecast(here+Vector3.up*height,
                end+Vector3.up*height,1,QueryTriggerInteraction.Ignore);
            wait-=dt;
            step-=dt;
            flinch-=dt;
            if(windup>0){
                windup-=dt;
                if(windup<=.2f&&!struck){
                    struck=true;
                    if(close&&Vector3.Dot(transform.forward,delta.normalized)>.31f){
                        if(snared)hero.WardDamage(nip,1,.34f);
                        else hero.BileContact(lung?1:5,nip);
                    }
                }
                float lift=Sin(PI*Clamp01(1-windup/.43f));
                young.Crawl(dt,lift);
                transform.position=new Vector3(here.x,.025f+.20f*lift,here.z);
                if(windup<=0)wait=1.02f;
                return;
            }
            if(close&&wait<=0){
                transform.rotation=Quaternion.LookRotation(delta.sqrMagnitude>.001f?delta:transform.forward);
                windup=.43f;
                struck=false;
                voice.PlayOneShot(call,.28f);
                return;
            }
            young.Crawl(dt,Max(0,flinch)*4);
            if(flinch>0||close)return;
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
    }
}

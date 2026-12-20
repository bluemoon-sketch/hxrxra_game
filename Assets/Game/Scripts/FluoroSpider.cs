using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // A short, room-local fight. Do not advance the orthopedics nest or its save bits.
    internal sealed class FluoroSpider : MonoBehaviour, IStrikeTarget {
        HospitalTour tour;
        SpiderNest.Hatchling young;
        Animation clips;
        CapsuleCollider target;
        AudioSource voice;
        WardPath path;
        FluoroSpider sibling;
        AudioClip foot,nip,call;
        int hits,attacks;
        float wait,windup,contact,clock,step,flinch;
        bool struck;
        bool Adult=>clips;
        internal bool ReadyToFlee=>Adult&&hits>=4&&attacks>=2&&windup<=0;
        internal bool Dead=>!Adult&&hits>=5;
        internal void Bind(HospitalTour owner,bool adult,int index){
            tour=owner;
            gameObject.layer=10;
            var skin=GetComponent<SkinnedMeshRenderer>();
            skin.updateWhenOffscreen=true;
            transform.localScale=Vector3.one*(adult?.85f:2.22f);
            if(adult){
                clips=GetComponent<Animation>();
                clips.cullingType=AnimationCullingType.AlwaysAnimate;
                Play("Descend",1.52f);
            }else young=new SpiderNest.Hatchling{root=transform,bones=skin.bones,stride=index*1.93f};
            float radius=adult?.36f:.32f;
            float height=adult?1.55f:.98f;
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
            foot=Sound("Scuttle"+index);
            nip=Sound(adult?"Impact":"Nip"+index);
            call=Sound(adult?"Rake":"Chirp"+index);
            wait=.34f+.31f*index;
        }
        internal void Play(string clip,float duration){
            if(!clips)return;
            var state=clips[clip];
            state.speed=state.length/duration;
            state.time=0;
            state.wrapMode=clip=="Walk"||clip=="Idle"?WrapMode.Loop:WrapMode.ClampForever;
            clips.CrossFade(clip,.065f);
        }
        internal void Lower(float dt,float progress){
            young?.Crawl(dt,.54f*(1-progress));
        }
        internal void Engage(FluoroSpider other){
            sibling=other;
            target.enabled=true;
            Play("Idle",1.6f);
        }
        public void Hit(int damage,Vector3 point,int hitUnits=1){
            if(!target.enabled||Dead||ReadyToFlee||tour.BlockInput)return;
            // Count distinct swings, including a cutter strike, exactly once.
            hits++;
            if(Dead){
                target.enabled=false;
                voice.PlayOneShot(call,.39f);
                Destroy(gameObject,.41f);
                return;
            }
            flinch=.16f;
            if(Adult&&windup<=0){
                Play("HitHeavy",.23f);
                step=0;
            }
        }
        void Update(){
            float dt=Time.deltaTime;
            if(Dead){
                clock+=dt;
                var pos=transform.position;
                pos.y=MoveTowards(pos.y,.025f,dt*2.5f);
                transform.position=pos;
                young.Crawl(0,SmoothStep(0,1,clock/.14f));
                float size=2.22f*(1-SmoothStep(0,1,(clock-.14f)/.25f));
                transform.localScale=new Vector3(size,size*(1-.77f*SmoothStep(0,1,clock/.15f)),size);
                return;
            }
            if(!target.enabled||ReadyToFlee||tour.BlockInput||dt<=0||tour.player.hp<=0)return;
            var hero=tour.player;
            var here=transform.position;
            var end=hero.transform.position;
            end.y=here.y;
            var delta=end-here;
            float range=Adult?1.5f:.92f;
            float height=Adult?1.05f:.42f;
            bool close=delta.sqrMagnitude<range*range&&!Physics.Linecast(here+Vector3.up*height,
                end+Vector3.up*height,1,QueryTriggerInteraction.Ignore);
            wait-=dt;
            step-=dt;
            flinch-=dt;
            if(windup>0){
                windup-=dt;
                if(windup<=contact&&!struck){
                    struck=true;
                    if(close&&Vector3.Dot(transform.forward,delta.normalized)>.31f)
                        hero.BileContact(Adult?12:5,nip);
                }
                if(!Adult){
                    float lift=Sin(PI*Clamp01(1-windup/.43f));
                    young.Crawl(dt,lift);
                    transform.position=new Vector3(here.x,.025f+.20f*lift,here.z);
                }
                if(windup<=0){
                    attacks++;
                    wait=Adult?.63f:1.02f;
                    Play("Idle",1.6f);
                }
                return;
            }
            if(close&&wait<=0){
                transform.rotation=Quaternion.LookRotation(delta.sqrMagnitude>.001f?delta:transform.forward);
                windup=Adult?1.06f:.43f;
                contact=Adult?(attacks%2==0?.57f:.45f):.2f;
                struck=false;
                Play(attacks%2==0?"AttackScythe":"AttackPounce",windup);
                voice.PlayOneShot(call,Adult?.36f:.28f);
                return;
            }
            if(!Adult)young.Crawl(dt,Max(0,flinch)*4);
            if(flinch>0)return;
            if(close){
                if(Adult&&!clips.IsPlaying("Idle"))Play("Idle",1.6f);
                return;
            }
            Vector3 next=path.Next(here,end);
            next.y=here.y;
            var dir=(next-here).normalized;
            if(dir.sqrMagnitude<.01f)return;
            if(Adult&&!clips.IsPlaying("Walk"))Play("Walk",.65f);
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),640*dt);
            var advance=Vector3.MoveTowards(here,next,(Adult?2.24f:1.82f)*dt)-here;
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
                step=Adult?.37f:.31f;
                voice.PlayOneShot(foot,Adult?.28f:.21f);
            }
        }
    }
}

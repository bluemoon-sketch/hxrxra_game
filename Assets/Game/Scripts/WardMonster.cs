using UnityEngine;

namespace Ponyeo {
    [RequireComponent(typeof(Animation),typeof(CharacterController))]
    public sealed class WardMonster : MonoBehaviour, IStrikeTarget {
        public HospitalTour tour;
        public bool showcase;
        public string Motion {get;private set;}
        public bool Pursuing {get;private set;}
        static readonly string[] Samples={"HitLeft","HitRight","HitHeavy","Attack"};
        static readonly Vector3[] Route={
            new(-3.85f,0,7.62f),new(3.92f,0,7.62f),new(2.08f,0,7.25f),
            new(1.91f,0,5.55f),new(-1.95f,0,5.55f),new(-2.13f,0,7.36f)
        };
        Animation clips;
        CharacterController body;
        readonly WardPath path=new();
        Vector3 lastSeen;
        int waypoint,sample;
        bool left,attacking,contact;
        float recover,search,cooldown,idle,preview,attackTime;
        void Awake(){
            body=GetComponent<CharacterController>();clips=GetComponent<Animation>();
            clips.cullingType=AnimationCullingType.AlwaysAnimate;
        }
        void OnEnable(){
            Pursuing=attacking=contact=false;
            recover=search=cooldown=idle=0;preview=.7f;sample=0;
            path.Reset();Play("Idle",0,true);
        }
        void Play(string motion,float fade=.12f,bool restart=false){
            if(!restart&&motion==Motion)return;
            Motion=motion;
            clips[motion].time=0;
            clips.CrossFade(motion,fade);
        }
        public void Hit(int damage,Vector3 point){
            if(damage<=0||!isActiveAndEnabled||tour&&tour.BlockInput)return;
            bool heavy=damage>=38;
            if(!heavy)left=!left;
            string clip=heavy?"HitHeavy":left?"HitLeft":"HitRight";
            attacking=false;
            recover=clips[clip].length;
            cooldown=recover+.24f;
            Play(clip,.034f,true);
            if(tour)Track(tour.player.transform.position);
        }
        void Track(Vector3 p){
            lastSeen=p;search=2.1f;Pursuing=true;idle=0;
        }
        static Vector3 Flat(Vector3 p)=>new(p.x,0,p.z);
        bool Clear(Vector3 target,float height){
            return !Physics.Linecast(transform.position+Vector3.up*height,target+Vector3.up*height,1,QueryTriggerInteraction.Ignore);
        }
        void Update(){
            float dt=Time.deltaTime;
            if(dt<=0)return;
            if(showcase){
                preview-=dt;
                if(preview<=0){
                    string next=Samples[sample++%Samples.Length];
                    Play(next,.04f,true);preview=next=="Attack"?2.05f:1.17f;
                }
                return;
            }
            if(tour&&(tour.InSequence||tour.Hidden)){
                Pursuing=attacking=false;recover=0;path.Reset();Play("Idle");return;
            }
            if(tour&&tour.BlockInput)return;
            cooldown-=dt;
            if(recover>0){
                recover-=dt;
                if(recover>0)return;
                Play("Idle",.08f);
            }
            if(!tour)return;
            var p=tour.player;
            Vector3 target=p.transform.position;
            var delta=Flat(target-transform.position);
            float distance=delta.magnitude;
            float facing=Vector3.Dot(transform.forward,delta.normalized);
            bool visible=tour.Entered&&target.z>.35f&&distance<(Pursuing?11:7.6f)
                &&(Pursuing||distance<2.1f||facing>.26f)&&Clear(target,p.Crouched?.72f:1.02f);
            if(visible)Track(target);
            else if(Pursuing&&(search-=dt)<=0){
                Pursuing=false;path.Reset();
                for(int i=0;i<Route.Length;i++)
                    if(Flat(Route[i]-transform.position).sqrMagnitude<Flat(Route[waypoint]-transform.position).sqrMagnitude)waypoint=i;
            }
            if(attacking){
                attackTime+=dt;
                if(!contact&&attackTime>=clips["Attack"].length*.505f){
                    contact=true;
                    if(visible&&distance<=1.62f&&facing>.59f&&Clear(target,.73f))
                        p.WardImpact(transform.position);
                    else tour.Swing(false);
                }
                if(attackTime>=clips["Attack"].length){
                    attacking=false;cooldown=.61f;Play("Idle");
                }
                return;
            }
            if(visible&&distance<=1.28f&&Clear(target,.73f)){
                Turn(delta,dt);
                if(cooldown<=0&&facing>.89f){
                    attacking=true;contact=false;attackTime=0;Play("Attack",.085f,true);
                }else Play("Idle");
                return;
            }
            if(idle>0){idle-=dt;Play("Idle");return;}
            Vector3 goal=Pursuing?lastSeen:Route[waypoint];
            if(Flat(goal-transform.position).magnitude<.19f){
                if(!Pursuing){waypoint=(waypoint+1)%Route.Length;idle=.58f;}
                Play("Idle");return;
            }
            Vector3 step=Flat(path.Next(transform.position,goal)-transform.position);
            Turn(step,dt);
            float speed=Pursuing?2.58f:.92f;
            float alignment=Mathf.Clamp01(Vector3.Dot(transform.forward,step.normalized));
            var start=transform.position;
            body.Move(Vector3.ClampMagnitude(step,speed*alignment*dt)+Vector3.down*(2*dt));
            float rate=Flat(transform.position-start).magnitude/(speed*dt);
            if(rate<.12f)Play("Idle");
            else{
                Play(Pursuing?"Run":"Walk");
                clips[Motion].speed=Mathf.Clamp(rate,.33f,1.1f);
            }
        }
        void Turn(Vector3 dir,float dt){
            if(dir.sqrMagnitude>.0001f)
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),(Pursuing?395:148)*dt);
        }
    }
}

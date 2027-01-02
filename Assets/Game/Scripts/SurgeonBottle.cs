using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        const float BottleMinRange=6f,SurgeonFarRange=7f;
        bool rushNextAtRange;
        const float BottleCooldown=10f;
        float nextBottle;
        bool BottleReady=>Time.time>=nextBottle;
        bool throwingBottle;
        Vector3 vialTarget,vialLead;
        int volleySize,thrown;
        SurgeonBottle.Dose dose;
        float FirstThrow=>throwingBottle?.43f:.32f;
        float ThrowGap=>throwingBottle?.28f:.18f;
        float LastThrow=>FirstThrow+(volleySize-1)*ThrowGap;
        Transform vial,vialWrist;
        HororaTumble.Limb vialArm;

        AudioClip SurgeonVoice(){
            if(throwingBottle)return null;
            string cue=Shoving?"Grab":Pivoting||spotlight?"HeavySaw":Offbeat?"HeavyCross":RushingSurgeon?"Rush":Hunting?"Hunt":surgeonChain==counterCuts?"Counter":
                strike.clip?.Replace("Attack","");
            return Resources.Load<AudioClip>("WardAudio/Surgeon"+cue);
        }

        bool SurgeonPathBlocked(Vector3 d){
            if(d.sqrMagnitude<1.55f*1.55f||d.sqrMagnitude>=PursuitSight*PursuitSight)return false;
            float radius=body.radius-body.skinWidth;
            var from=transform.position+Vector3.up*(radius+body.stepOffset);
            var to=transform.position+Vector3.up*(body.height-radius);
            return Physics.CapsuleCast(from,to,radius,d.normalized,d.magnitude,1,QueryTriggerInteraction.Ignore);
        }

        bool TryBottle(Vector3 d,bool overCover=false){
            float distance=d.magnitude;
            bool far=distance>SurgeonFarRange;
            if(!BottleReady||cooldown>0||distance>=PursuitSight||tour.player.hp<=0||
               Vector3.Dot(transform.forward,d.normalized)<.94f)return false;
            if(!overCover&&((far&&rushNextAtRange)||distance<BottleMinRange||
               !Clear(tour.player.transform.position,.73f)))return false;

            transform.rotation=Quaternion.LookRotation(d);
            attackTime=0;
            contact=false;
            surgeonChain=null;
            attacking=throwingBottle=true;
            BeginVolley(SecondPhase?2:1);
            Play("Idle",.08f,true);
            return true;
        }

        void BeginVolley(int count){
            volleySize=count;
            thrown=0;
            dose=new SurgeonBottle.Dose();
            vialTarget=tour.player.transform.position;
            vialLead=Vector3.ClampMagnitude(Flat(tour.player.GetComponent<CharacterController>().velocity)*.58f,2.35f);
            if(vialLead.sqrMagnitude<.36f)vialLead=transform.right*1.8f;
            var arm=hip.Find("Chest/AuxL");
            var elbow=arm.Find("AuxLMid");
            vialWrist=elbow.Find("AuxLTip");
            vialArm=new HororaTumble.Limb(arm,elbow,vialWrist);
        }

        Vector3 AimVial(int index){
            // A running fan leaves the far side open. A stationary pair cuts off the escape line.
            Vector3 p=vialTarget;
            if(throwingBottle){
                if(index==1)p+=vialLead;
            }else{
                float side=Vector3.Dot(vialLead,transform.right)<0?-1:1;
                p+=transform.right*((index-1)*1.95f*side);
                if(index==1)p+=transform.forward*1.15f;
            }
            return TheatrePoint(p,.24f);
        }
        void AdvanceBottle(float dt){
            attackTime+=dt;
            if(attackTime<LastThrow+.33f||thrown<volleySize)return;
            bool follow=volleySize==2;
            CancelBottle();
            attacking=false;
            cooldown=follow?.38f:.57f;
            StartReturn(ReturnMove.Vial,false);
        }
        void CancelBottle(){
            volleySize=thrown=0;
            throwingBottle=false;
            if(vial)Destroy(vial.gameObject);
            vial=null;
        }
        void PoseBottle(){
            if(volleySize==0)return;
            if(!attacking||HP<=0||tour.MonsterSequence){CancelBottle();return;}
            if(tour.BlockMonsters||Time.deltaTime<=0)return;

            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,attackTime));
            float release=Ease(FirstThrow-.16f,FirstThrow+.03f);
            float sweep=volleySize>1?Ease(FirstThrow-.035f,LastThrow+.04f):.45f;
            float flick=Mathf.Sin(Mathf.Clamp(attackTime-FirstThrow,0,LastThrow-FirstThrow)*Mathf.PI/ThrowGap);
            float w=Ease(0,.13f)*(1-Ease(LastThrow+.06f,LastThrow+.32f));
            var wind=Vector3.Lerp(new Vector3(-.28f,1.32f,.42f),new Vector3(-.83f,2.13f,.11f),Ease(.08f,FirstThrow-.13f));
            var wrist=new Vector3(-.88f+sweep*.98f,1.72f+.17f*flick,1.08f-.14f*Mathf.Abs(flick));
            vialArm.Reach(transform,Vector3.Lerp(wind,wrist,release),new Vector3(-1,.15f,-.25f),w);
            vialWrist.rotation=Quaternion.Slerp(vialWrist.rotation,transform.rotation*Quaternion.Euler(-86+18*flick,0,32-60*sweep),w);
            while(thrown<volleySize){
                float fire=FirstThrow+thrown*ThrowGap;
                if(attackTime<fire-(thrown==0?.25f:.11f))break;
                if(!vial)vial=WardProp.Place(tour.floors[tour.level].transform,"AmberJar",Vector3.zero,0,1.36f,false,Vector3.one);
                vial.rotation=transform.rotation*Quaternion.Euler(66*release-29-25*flick,0,28-45*sweep);
                vial.position=vialWrist.TransformPoint(.063f,-.165f,.093f)-vial.up*.129f;
                if(attackTime<fire)break;
                SurgeonBottle.Launch(tour,vial,AimVial(thrown),dose);
                vial=null;
                if(thrown++==0){
                    nextBottle=Time.time+BottleCooldown;
                    if(throwingBottle)rushNextAtRange=true;
                }
                if(!SurgeonFoley(throat,"SurgeonThrow",.58f))
                    SurgeonFoley(throat,thrown%2==1?"CutterAirA":"CutterAirB",.58f);
                if(thrown==volleySize&&throwingBottle)SurgeonCue("Laugh");
            }
        }
    }

    public partial class HororaPlayer {
        // All bottle Updates report contact before the single LateUpdate on the tour.
        bool gasContact;
        double poisonRemaining,poisonProgress;
        internal float PoisonStrength=>Mathf.SmoothStep(0,1,(float)poisonRemaining/1.5f);
        internal float PoisonPulse {get;private set;}
        internal void ExposeToGas()=>gasContact=true;
        internal void TickPoison(float dt){
            bool exposed=gasContact;
            gasContact=false;
            if(hp>0){
                if(dt<=0)return;
                if(exposed)poisonRemaining=10;
                if(poisonRemaining<=0)return;
                // Refresh the duration only. Keep progress through changes of speed.
                double elapsed=System.Math.Min(dt,poisonRemaining);
                if(!exposed)poisonRemaining-=elapsed;
                poisonProgress+=elapsed*(exposed?2:1);
                int ticks=(int)(poisonProgress+1e-6);
                PoisonPulse=Mathf.Max(0,PoisonPulse-4*dt);
                if(ticks>0){
                    poisonProgress-=ticks;
                    PoisonPulse=1;
                    // HP is on a 100-point scale. A dodge prevents new exposure only.
                    hp=Mathf.Max(0,hp-ticks);
                    if(hp<.001f)hp=0;
                }
                if(hp>0&&poisonRemaining>1e-6)return;
            }
            poisonRemaining=poisonProgress=0;
            PoisonPulse=0;
        }
    }

    public sealed class SurgeonBottle : MonoBehaviour {
        const float Radius=1.72f,Duration=5.5f;
        internal sealed class Dose { internal bool cancelled; }
        Dose dose;
        SurgeonMark marker;
        HospitalTour tour;
        Transform bottle;
        Vector3 start,goal;
        float age,flight;
        bool broken;
        Material vapour;
        SurgicalStroke spray;
        ParticleSystem ps;
        static Vector3 Arc(Vector3 from,Vector3 to,float u)=>
            Vector3.Lerp(from,to,u)+Vector3.up*(3.15f*u*(1-u));

        // Predict the release near the extended hand. The moving bottle still
        // checks the actual flight in case the player shuts a door mid-throw.
        internal static bool CanLob(Vector3 origin,Vector3 target){
            var dir=Vector3.ProjectOnPlane(target-origin,Vector3.up).normalized;
            var hand=origin+Vector3.up*1.72f;
            var start=hand+dir*.92f-Vector3.Cross(Vector3.up,dir)*.28f;
            var goal=target+Vector3.up*.08f;
            var last=hand;
            for(int i=0;i<=12;i++){
                var point=Arc(start,goal,i/12f);
                var step=point-last;
                if(Physics.SphereCast(last,.069f,step.normalized,out _,step.magnitude,1,QueryTriggerInteraction.Ignore))return false;
                last=point;
            }
            return true;
        }
        internal static void Launch(HospitalTour tour,Transform vial,Vector3 target,Dose dose){
            var root=new GameObject("Volatile medicine");
            root.transform.SetParent(vial.parent,false);
            var b=root.AddComponent<SurgeonBottle>();
            b.tour=tour;b.bottle=vial;
            root.transform.position=b.start=vial.position+vial.up*.129f;
            b.spray=new SurgicalStroke(root.transform,5);
            vial.SetParent(root.transform,true);
            b.goal=target+Vector3.up*.08f;
            b.dose=dose;
            b.marker=new SurgeonMark(root.transform);
            b.flight=Mathf.Clamp(Vector3.Distance(b.start,b.goal)*.083f,.44f,.93f);
            b.marker.Draw(target,Radius,0,SurgeonMark.Lob);
        }

        void Update(){
            if(dose.cancelled){Destroy(gameObject);return;}
            float dt=Time.deltaTime;
            if(dt<=0||tour.BlockMonsters){
                if(ps&&ps.isPlaying)ps.Pause();
                return;
            }
            if(ps&&ps.isPaused)ps.Play();
            age+=dt;
            if(!broken){
                float u=Mathf.Clamp01(age/flight);
                var dest=Arc(start,goal,u);
                var step=dest-transform.position;
                bool hit=Physics.SphereCast(transform.position,.069f,step.normalized,out var info,step.magnitude,1,QueryTriggerInteraction.Ignore);
                transform.position=hit?info.point+info.normal*.085f:dest;
                transform.Rotate(620*dt,0,155*dt);
                spray.Trail(transform.position,Vector3.down*.155f,true,.72f,.48f);
                marker.Draw(goal-Vector3.up*.08f,Radius,u,SurgeonMark.Lob);
                if(hit||u>=1)Break();
                return;
            }
            if(age>=Duration){Destroy(gameObject);return;}
            spray.DrawBurst();
            float size=Mathf.SmoothStep(.38f,Radius,age/.67f);
            vapour.SetFloat("_Radius",size);
            vapour.SetFloat("_Fade",Mathf.Clamp01((Duration-age)/.7f));
            marker.Draw(transform.position-Vector3.up*.08f,size,age,SurgeonMark.Spill,Mathf.Clamp01((Duration-age)/.7f));
            var p=tour.player;
            var d=p.transform.position-transform.position;
            if(Mathf.Abs(d.y)>1.4f||d.x*d.x+d.z*d.z>size*size||tour.Hidden||p.hp<=0||p.Dodging||
               Physics.Linecast(transform.position+Vector3.up*.58f,p.transform.position+Vector3.up*.74f,1,QueryTriggerInteraction.Ignore))return;
            p.ExposeToGas();
        }

        void Break(){
            broken=true;age=0;
            Destroy(bottle.gameObject);
            transform.rotation=Quaternion.identity;
            spray.Burst(transform.position,Vector3.up,1.22f);
            marker.Draw(transform.position-Vector3.up*.08f,.38f,0,SurgeonMark.Spill);
            var sound=Resources.Load<AudioClip>("WardAudio/SurgeonBreak");
            if(sound)tour.cues.PlayOneShot(sound,.76f);
            vapour=new Material(Resources.Load<Shader>("SurgeonFumes"));
            vapour.SetVector("_Center",transform.position);
            vapour.SetFloat("_Radius",.38f);vapour.SetFloat("_Fade",1);
            ps=gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.startLifetime=new ParticleSystem.MinMaxCurve(1.15f,1.86f);
            main.startSize=new ParticleSystem.MinMaxCurve(.94f,1.74f);
            main.startSpeed=0;
            main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
            var shape=ps.shape;shape.enabled=false;
            var emission=ps.emission;emission.enabled=false;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapour;
            ps.Play();
            Emit(32);
        }
        void Emit(int count){
            for(int i=0;i<count;i++){
                var d=Random.insideUnitCircle;
                var dir=new Vector3(d.x,0,d.y);
                ps.Emit(new ParticleSystem.EmitParams{
                    position=dir*Mathf.SmoothStep(.18f,1.24f,age/.67f)+Vector3.up*.09f,
                    velocity=dir*(age<.3f?.86f:.18f)+Vector3.up*Random.Range(.26f,.8f)
                },1);
            }
        }
        float emitted;
        void LateUpdate(){
            if(!broken||tour.BlockMonsters)return;
            emitted+=Time.deltaTime*28;
            if(emitted>=1){Emit((int)emitted);emitted%=1;}
        }
        void OnDisable(){if(gameObject.activeSelf&&!gameObject.activeInHierarchy)Destroy(gameObject);}
        void OnDestroy(){marker?.Release();spray?.Release();if(vapour)Destroy(vapour);}
    }
}

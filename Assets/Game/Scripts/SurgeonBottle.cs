using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        const float BottleMinRange=6f;
        float nextBottle;
        bool throwingBottle;
        Vector3 vialTarget;
        Transform vial,vialWrist;
        HororaTumble.Limb vialArm;

        AudioClip SurgeonVoice(){
            if(throwingBottle)return null;
            string cue=RushingSurgeon?"Rush":Hunting?"Hunt":surgeonChain==counterCuts?"Counter":
                strike.clip?.Replace("Attack","");
            return Resources.Load<AudioClip>("WardAudio/Surgeon"+cue);
        }

        bool TryBottle(Vector3 d){
            float distance=d.magnitude;
            if(cooldown>0||Time.time<nextBottle||distance<BottleMinRange||distance>=PursuitSight||
                Vector3.Dot(transform.forward,d.normalized)<.94f||!Clear(tour.player.transform.position,.73f))return false;
            // Commit to the distant spot even if the player rushes in during wind-up.
            vialTarget=tour.player.transform.position;
            transform.rotation=Quaternion.LookRotation(d);
            nextBottle=Time.time+9;
            attackTime=0;
            contact=false;
            surgeonChain=null;
            attacking=throwingBottle=true;
            var arm=hip.Find("Chest/AuxL");
            var elbow=arm.Find("AuxLMid");
            vialWrist=elbow.Find("AuxLTip");
            vialArm=new HororaTumble.Limb(arm,elbow,vialWrist);
            Play("Idle",.08f,true);
            return true;
        }
        void AdvanceBottle(float dt){
            attackTime+=dt;
            if(attackTime<1.27f)return;
            CancelBottle();
            attacking=false;
            cooldown=.93f;
        }
        void CancelBottle(){
            throwingBottle=false;
            if(vial)Destroy(vial.gameObject);
            vial=null;
        }
        void PoseBottle(){
            if(!throwingBottle)return;
            if(!attacking||HP<=0||tour.MonsterSequence){CancelBottle();return;}
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,attackTime));
            float load=Ease(.27f,.63f),release=Ease(.64f,.87f);
            float w=Ease(0,.23f)*(1-Ease(.94f,1.26f));
            var target=Vector3.Lerp(new Vector3(-.25f,1.37f,.48f),new Vector3(-.81f,2.14f,.18f),load);
            target=Vector3.Lerp(target,new Vector3(-.17f,1.69f,1.14f),release);
            vialArm.Reach(transform,target,new Vector3(-1,.15f,-.25f),w);
            vialWrist.rotation=Quaternion.Slerp(vialWrist.rotation,transform.rotation*Quaternion.Euler(-86,0,0),w);
            if(attackTime<.18f||contact)return;
            if(!vial)vial=WardProp.Place(tour.floors[tour.level].transform,"AmberJar",Vector3.zero,0,1.36f,false,Vector3.one);
            vial.rotation=transform.rotation*Quaternion.Euler(53*release-27*load,0,12);
            vial.position=vialWrist.TransformPoint(.063f,-.165f,.093f)-vial.up*.129f;
            if(attackTime<.81f)return;
            SurgeonBottle.Launch(tour,vial,vialTarget);
            vial=null;contact=true;
            SurgeonCue("Laugh");
        }
    }

    public sealed class SurgeonBottle : MonoBehaviour {
        const float Radius=1.72f,Duration=5.5f;
        HospitalTour tour;
        Transform bottle;
        Vector3 start,goal;
        float age,flight,nextTick;
        bool broken;
        Material vapour;
        ParticleSystem ps;
        internal static void Launch(HospitalTour tour,Transform vial,Vector3 target){
            var root=new GameObject("Volatile medicine");
            root.transform.SetParent(vial.parent,false);
            var b=root.AddComponent<SurgeonBottle>();
            b.tour=tour;b.bottle=vial;
            root.transform.position=b.start=vial.position+vial.up*.129f;
            vial.SetParent(root.transform,true);
            b.goal=target+Vector3.up*.08f;
            b.flight=Mathf.Clamp(Vector3.Distance(b.start,b.goal)*.135f,.59f,1.45f);
        }

        void Update(){
            float dt=Time.deltaTime;
            if(dt<=0||tour.BlockMonsters){
                if(ps&&ps.isPlaying)ps.Pause();
                return;
            }
            if(ps&&ps.isPaused)ps.Play();
            age+=dt;
            if(!broken){
                float u=Mathf.Clamp01(age/flight);
                var dest=Vector3.Lerp(start,goal,u)+Vector3.up*(3.15f*u*(1-u));
                var step=dest-transform.position;
                bool hit=Physics.SphereCast(transform.position,.069f,step.normalized,out var info,step.magnitude,1,QueryTriggerInteraction.Ignore);
                transform.position=hit?info.point+info.normal*.085f:dest;
                transform.Rotate(620*dt,0,155*dt);
                if(hit||u>=1)Break();
                return;
            }
            if(age>=Duration){Destroy(gameObject);return;}
            float size=Mathf.SmoothStep(.38f,Radius,age/.67f);
            vapour.SetFloat("_Radius",size);
            vapour.SetFloat("_Fade",Mathf.Clamp01((Duration-age)/.7f));
            if(age<nextTick)return;
            var p=tour.player;
            var d=p.transform.position-transform.position;
            if(Mathf.Abs(d.y)>1.4f||d.x*d.x+d.z*d.z>size*size||tour.Hidden||p.hp<=0||p.Dodging||
               Physics.Linecast(transform.position+Vector3.up*.58f,p.transform.position+Vector3.up*.74f,1,QueryTriggerInteraction.Ignore))return;
            nextTick=age+.5f;
            p.WardDamage(null,3,cameraKick:false);
        }

        void Break(){
            broken=true;age=0;
            Destroy(bottle.gameObject);
            transform.rotation=Quaternion.identity;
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
        void OnDestroy(){if(vapour)Destroy(vapour);}
    }
}

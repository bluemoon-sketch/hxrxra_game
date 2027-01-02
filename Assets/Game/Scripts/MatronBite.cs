using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        const float PushDuration=.42f;
        const float GripDistance=.64f,ApproachTime=.45f;
        int matronHits;
        float pushTime,biteTime;
        Vector3 pushDir;
        Transform otherShoulder;
        public bool Biting {get;private set;}

        void StartPush(Vector3 source){
            pushDir=Flat(transform.position-source).normalized;
            if(pushDir==Vector3.zero)pushDir=-transform.forward;
            pushTime=PushDuration;
            restUntil=Mathf.Max(restUntil,Time.time+PushDuration+2f);
            path.Reset();
        }
        void PushBack(float dt){
            float start=pushTime/PushDuration;
            pushTime=Mathf.Max(0,pushTime-dt);
            float end=pushTime/PushDuration;
            body.Move(pushDir*(1.45f*(start*start-end*end))+Vector3.down*(2*dt));
        }

        internal float BeginBite(Transform rightShoulder){
            BindUpperBody();
            otherShoulder=rightShoulder;
            Biting=true;
            biteTime=listen=0;
            path.Reset();
            var delta=Flat(tour.player.transform.position-transform.position);
            if(delta.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(delta);
            if(delta.magnitude>.78f){
                Play("Run",.07f);
                clips["Run"].speed=MatronRunSpeed/RunSpeed;
            }else Play("Idle",.07f);
            Vocalize(true);
            // Give the slower approach enough time to reach the shoulders at maximum range.
            return Mathf.Max(0,(delta.magnitude-GripDistance)/MatronRunSpeed-ApproachTime);
        }

        internal bool HoldPlayer(float time){
            biteTime=time;
            var target=tour.player.transform.position;
            var delta=Flat(target-transform.position);
            if(!Clear(target,.73f))return false;
            if(time<ApproachTime&&delta.magnitude>GripDistance+.01f){
                body.Move(delta.normalized*Mathf.Min(delta.magnitude-GripDistance,Time.deltaTime*MatronRunSpeed));
            }else Play("Idle",.09f);
            return time<ApproachTime||delta.magnitude<.89f;
        }
        internal void PoseThrow(float time)=>biteTime=1.28f+time;
        internal void BiteContact()=>tour.player.WardDamage(contactSound);
        internal void ReleasePlayer(bool threw){
            Biting=false;
            Play("Idle",.1f);
            if(threw){
                restUntil=Time.time+5f;
                rushTimer=RushInterval;
            }
            path.Reset();
        }

        // Clamp both shoulders, tear sideways twice, wind back and shove with both arms.
        void PoseBite(){
            float Ease(float start,float duration)=>Mathf.SmoothStep(0,1,(biteTime-start)/duration);
            float hold=Ease(0,.24f)*(1-Ease(1.27f,.13f));
            float snap=Ease(.37f,.16f)*(1-Ease(.95f,.24f));
            float tug=Ease(.6f,.1f)*(1-Ease(.71f,.11f))-.82f*Ease(.81f,.08f)*(1-Ease(.9f,.12f));
            float load=Ease(.95f,.21f)*(1-Ease(1.16f,.13f));
            float thrust=Ease(1.16f,.14f)*(1-Ease(1.47f,.55f));
            chestJoint.localRotation*=Quaternion.Euler(18*hold+36*snap-8*tug-24*load+26*thrust,
                -12*snap+17*tug-19*load+10*thrust,4*hold+9*tug);
            headJoint.localRotation*=Quaternion.Euler(-21*hold+16*snap+11*load-14*thrust,-13*snap,14*snap-28*tug);
            for(int i=0;i<2;i++){
                var shoulder=i==0?tour.player.leftShoulder:otherShoulder;
                var push=shoulders[i].position+transform.forward*.7f+Vector3.up*.08f;
                Grip(i,Vector3.Lerp(shoulder.position,push,thrust),Mathf.Max(hold,thrust));
            }
        }
    }

    public partial class HororaPlayer {
        internal void PrepareForBite(){
            ResetCombo();
            hitPending=false;
            attackUntil=0;
            SetCrouch(false);
            SetPlayerVisible(true);
            ShowEquipment(false);
            flashlight.enabled=false;
            Animate(Crouched?"Crouch":"Idle",.09f);
        }
        internal void Struggle()=>Timed("Hit",.68f,.035f);

        // Leave room for the upper body to land, even when the grab started beside a wall.
        internal Vector3 ThrowPath(Vector3 forward){
            Vector3 best=Vector3.zero;
            float r=motor.radius+.045f;
            foreach(float angle in new[]{0f,38f,-38f,73f,-73f,93f,-93f}){
                var dir=Quaternion.AngleAxis(angle,Vector3.up)*forward;
                var from=transform.position;
                float length=2.65f;
                if(Physics.CapsuleCast(from+Vector3.up*(r+.06f),from+Vector3.up*1.49f,r,dir,out var hit,
                    length+.65f,1,QueryTriggerInteraction.Ignore))length=Mathf.Max(0,hit.distance-.65f);
                if(length>best.magnitude)best=dir*length;
                if(length>=2.25f)break;
            }
            return best;
        }
        internal void SlideAfterThrow(Vector3 step){
            motor.Move(step+Vector3.down*(Time.deltaTime*2));
            gravity=-2;
        }
    }

    public sealed partial class HospitalTour {
        Material biteInk;
        void EnsureBiteInk(){
            if(!biteInk)biteInk=sceneAssets.Own(new Material(Resources.Load<Shader>("MatronBlood")));
        }
        float bloodAt=float.NegativeInfinity;
        public bool BloodOnScreen=>Time.time-bloodAt<3.45f;

        void DrawBiteBlood(){
            if(!BloodOnScreen||Event.current.type!=EventType.Repaint)return;
            EnsureBiteInk();
            biteInk.SetFloat("_Age",Time.time-bloodAt);
            biteInk.SetFloat("_Aspect",(float)Screen.width/Mathf.Max(1,Screen.height));
            biteInk.SetFloat("_Seed",Mathf.Repeat(bloodAt,1));
            Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,biteInk);
        }

        // Pick a side with sight lines to the entire arc, including the seated landing.
        static Vector3 ThrowCamera(Vector3 start,Vector3 travel,Quaternion facing,Vector3 previousSide){
            Vector3 best=previousSide;
            float bestScore=float.NegativeInfinity;
            for(int i=0;i<12;i++){
                var side=facing*Quaternion.Euler(0,i*30,0)*Vector3.right;
                float room=2.35f;
                for(int j=0;j<=4;j++){
                    float u=j*.25f;
                    var focus=start+travel*Mathf.Min(1,u*1.3f)+Vector3.up*(j==4?1.05f:1.05f-.54f*u);
                    var dir=(side+Vector3.up*.41f).normalized;
                    if(Physics.SphereCast(focus,.19f,dir,out var hit,room,1,QueryTriggerInteraction.Ignore))
                        room=hit.distance;
                }
                float score=room-.66f*Mathf.Abs(Vector3.Dot(side,facing*Vector3.forward))+.12f*Vector3.Dot(side,previousSide);
                if(score>bestScore){bestScore=score;best=side;}
            }
            return best;
        }

        internal IEnumerator MatronBite(WardMonster hunter){
            InSequence=true;
            player.PrepareForBite();
            float approachDelay=hunter.BeginBite(arm);
            var victim=player.transform;
            var from=victim.rotation;
            var face=Quaternion.LookRotation(-hunter.transform.forward);
            var side=hunter.transform.right;
            var view=player.view.transform;
            var fill=new GameObject("Matron close-up").AddComponent<Light>();
            fill.color=new Color(.65f,.78f,1f);
            fill.range=3.75f;
            fill.intensity=4.2f;
            var focus=victim.position+Vector3.up*1.45f-hunter.transform.forward*.27f;
            float Room(Vector3 dir)=>Physics.SphereCast(focus,.15f,dir,out var hit,1.55f,1,QueryTriggerInteraction.Ignore)
                ?Mathf.Max(.12f,hit.distance-.04f):1.55f;
            // Choose the open side once so a wall cannot flip the camera mid-bite.
            if(Room(side)<Room(-side))side=-side;
            var offset=(side+Vector3.up*.18f+hunter.transform.forward*.28f).normalized;
            float room=Room(offset);
            bool contact=false;
            try{
                for(float t=-approachDelay;t<1.28f;t+=Time.deltaTime){
                    if(!hunter||!hunter.isActiveAndEnabled||!hunter.HoldPlayer(t))break;
                    victim.rotation=Quaternion.Slerp(from,face,Mathf.SmoothStep(0,1,t/.3f));
                    if(!contact&&t>=.53f){
                        bloodAt=Time.time;
                        contact=true;
                        hunter.BiteContact();
                        player.Struggle();
                    }
                    float snap=Mathf.SmoothStep(0,1,(t-.35f)/.18f)*(1-Mathf.SmoothStep(0,1,(t-.93f)/.29f));
                    float shake=contact?.057f*Mathf.Sin((t-.53f)*86)*Mathf.Clamp01(1-(t-.53f)/.53f):0;
                    view.position=focus+offset*(room*(1-.22f*snap));
                    view.LookAt(focus+Vector3.up*(.07f-.10f*snap+shake));
                    fill.transform.position=view.position+Vector3.up*.35f;
                    yield return null;
                }
                if(!contact||!hunter||!hunter.isActiveAndEnabled)yield break;
                yield return ThrowAfterBite(hunter,fill,side,face,hunter.PoseThrow,false);
            }finally{
                Destroy(fill.gameObject);
                if(hunter)hunter.ReleasePlayer(contact);
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                InSequence=false;
                player.Animate("Idle",.1f);
                player.PlaceCamera(1);
            }
        }

        IEnumerator ThrowAfterBite(WardMonster hunter,Light fill,Vector3 side,Quaternion face,
            System.Action<float> onFrame,bool holdingTool){
            try{
                var victim=player.transform;
                var view=player.view.transform;
                var path=player.ThrowPath(hunter.nest?face*Vector3.back:hunter.transform.forward);
                var thrownFacing=path.sqrMagnitude>.001f?Quaternion.LookRotation(-path):face;
                var throwSide=ThrowCamera(victim.position,path,thrownFacing,side);
                player.Animate("Idle",.06f);
                tumble=new HororaTumble(player,true,holdingTool);
                float previous=0;
                bool landed=false;
                for(float t=0;t<2.18f;t+=Time.deltaTime){
                    if(!hunter||!hunter.isActiveAndEnabled)break;
                    onFrame(t);
                    float travel=Mathf.Clamp01(t/.59f);
                    float fraction=travel*(1.32f-.32f*travel);
                    if(previous<1)player.SlideAfterThrow(path*(fraction-previous));
                    previous=fraction;
                    victim.rotation=Quaternion.Slerp(face,thrownFacing,Mathf.SmoothStep(0,1,t/.22f));
                    tumbleTime=t<.48f?t:.48f+(t-.48f)*1.56f;
                    if(!landed&&t>=.44f){
                        landed=true;
                        cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.87f);
                    }
                    float jolt=landed?Mathf.Sin((t-.44f)*74)*Mathf.Exp(-10*(t-.44f)):0;
                    float low=Mathf.SmoothStep(0,1,t/.47f)*(1-Mathf.SmoothStep(0,1,(t-1.23f)/.8f));
                    var focus=victim.position+Vector3.up*(1.05f-.59f*low);
                    var armVector=(throwSide+Vector3.up*.41f).normalized*(2.34f-.24f*low);
                    float distance=armVector.magnitude;
                    if(Physics.SphereCast(focus,.15f,armVector.normalized,out var wall,distance,1,QueryTriggerInteraction.Ignore))
                        distance=Mathf.Max(.16f,wall.distance-.04f);
                    view.position=focus+armVector.normalized*distance;
                    view.LookAt(focus+Vector3.up*(.088f*jolt));
                    view.Rotate(0,0,7*low+5*jolt);
                    fill.transform.position=Vector3.Lerp(view.position,focus,.25f)+Vector3.up*.4f;
                    yield return null;
                }
            }finally{
                tumble=null;
            }
        }
    }
}

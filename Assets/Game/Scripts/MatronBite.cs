using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        const float PushDuration=.42f;
        const float GripDistance=.64f,ApproachTime=.45f;
        int matronHits;
        float closeTime,pushTime,biteTime,windup;
        Vector3 pushDir;
        Transform otherShoulder;
        public bool Biting {get;private set;}

        void StartPush(Vector3 source){
            pushDir=Flat(transform.position-source).normalized;
            if(pushDir==Vector3.zero)pushDir=-transform.forward;
            pushTime=PushDuration;
            closeTime=0;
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
            biteTime=closeTime=0;
            path.Reset();
            var delta=Flat(tour.player.transform.position-transform.position);
            transform.rotation=Quaternion.LookRotation(delta);
            if(delta.magnitude>.78f){
                Play("Run",.07f);
                clips["Run"].speed=MatronPace;
            }else Play("Idle",.07f);
            Vocalize(true);
            // Give the slower approach enough time to reach the shoulders at maximum range.
            return Mathf.Max(0,(delta.magnitude-GripDistance)/(RunSpeed*MatronPace)-ApproachTime);
        }

        internal bool HoldPlayer(float time){
            biteTime=time;
            var target=tour.player.transform.position;
            var delta=Flat(target-transform.position);
            if(!Clear(target,.73f))return false;
            if(time<ApproachTime&&delta.magnitude>GripDistance+.01f){
                body.Move(delta.normalized*Mathf.Min(delta.magnitude-GripDistance,Time.deltaTime*RunSpeed*MatronPace));
            }else Play("Idle",.09f);
            return time<ApproachTime||delta.magnitude<.89f;
        }
        internal void BiteContact()=>tour.player.WardDamage(contactSound);
        internal void ReleasePlayer(){
            Biting=false;
            Play("Idle",.1f);
            Track(tour.player.transform.position);
        }

        void PoseWarning(){
            BindUpperBody();
            windup=Mathf.SmoothStep(0,1,(closeTime-3.2f)/1.8f);
            LeanIn(windup);
        }
        void LeanIn(float weight){
            chestJoint.localRotation*=Quaternion.Euler(10*weight,0,0);
            headJoint.localRotation*=Quaternion.Euler(-14*weight,0,23*weight);
            for(int i=0;i<2;i++){
                var target=shoulders[i].position+transform.forward*.52f-Vector3.up*.14f;
                Grip(i,target,(i==0?.78f:.54f)*weight);
            }
        }
        // Layer the grip and two short pulls over the animated step and breathing.
        void PoseBite(){
            float Ease(float start,float duration)=>Mathf.SmoothStep(0,1,(biteTime-start)/duration);
            if(windup>0&&biteTime<.36f)LeanIn(windup*(1-Ease(.04f,.32f)));
            float hold=Ease(.04f,.32f)*(1-Ease(1.17f,.31f));
            float snap=Ease(.46f,.19f)*(1-Ease(1.02f,.33f));
            float tug=Ease(.77f,.13f)*(1-Ease(.91f,.14f));
            chestJoint.localRotation*=Quaternion.Euler(18*hold+34*snap-9*tug,-12*snap+8*tug,4*hold);
            headJoint.localRotation*=Quaternion.Euler(-21*hold+16*snap,-13*snap,14*snap-24*tug);
            Grip(0,tour.player.leftShoulder.position,hold);
            Grip(1,otherShoulder.position,hold);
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
        internal void Struggle()=>Timed("Hit",.75f,.045f);
    }

    public sealed partial class HospitalTour {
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
            fill.range=3;
            fill.intensity=.87f;
            var focus=victim.position+Vector3.up*1.45f-hunter.transform.forward*.27f;
            float Room(Vector3 dir)=>Physics.SphereCast(focus,.15f,dir,out var hit,1.55f,1,QueryTriggerInteraction.Ignore)
                ?Mathf.Max(.12f,hit.distance-.04f):1.55f;
            // Choose the open side once so a wall cannot flip the camera mid-bite.
            if(Room(side)<Room(-side))side=-side;
            var offset=(side+Vector3.up*.18f+hunter.transform.forward*.28f).normalized;
            float room=Room(offset);
            bool contact=false;
            try{
                for(float t=-approachDelay;t<1.5f;t+=Time.deltaTime){
                    if(!hunter||!hunter.isActiveAndEnabled||!hunter.HoldPlayer(t))break;
                    victim.rotation=Quaternion.Slerp(from,face,Mathf.SmoothStep(0,1,t/.3f));
                    if(!contact&&t>=.65f){
                        contact=true;
                        hunter.BiteContact();
                        player.Struggle();
                    }
                    float snap=Mathf.SmoothStep(0,1,(t-.45f)/.22f)*(1-Mathf.SmoothStep(0,1,(t-.97f)/.45f));
                    float shake=contact?.032f*Mathf.Sin((t-.65f)*86)*Mathf.Clamp01(1-(t-.65f)/.37f):0;
                    view.position=focus+offset*(room*(1-.22f*snap));
                    view.LookAt(focus+Vector3.up*(.07f-.10f*snap+shake));
                    fill.transform.position=view.position+Vector3.up*.35f;
                    yield return null;
                }
            }finally{
                Destroy(fill.gameObject);
                if(hunter)hunter.ReleasePlayer();
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                InSequence=false;
                if(contact&&hunter)player.WardRecoil(hunter.transform.position);
                else player.Animate("Idle",.1f);
                player.PlaceCamera(1);
            }
        }
    }
}

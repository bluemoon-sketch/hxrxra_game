using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const int ScopePatientBit=1<<(int)UpperKind.Scope;
        WardMonster scopeHunter;
        bool scopeReleased,scopeAwake;
        float scopeRise=-1;

        void UpdateScopePatient(bool canStart){
            if(scopeAwake)return;
            if(!scopeReleased){
                scopeReleased=true;
                scopeVoice.Stop();
                if((defeatedUpper&ScopePatientBit)!=0){
                    corridorPatients.ClearScopeBed();
                    scopeAwake=true;
                    return;
                }
                corridorPatients.ReleaseScopePatient(scopeHunter);
            }
            if(scopeRise<0){
                var p=player.transform.position;
                // Both entrances count, but neither opening a door nor looking in does.
                if(!canStart||p.x<=.12f||p.x>=4.8f||p.z<=24.7f||p.z>=31.68f)return;
                scopeRise=0;
                scopeVoice.clip=scopeBiteB;
                scopeVoice.Play();
            }
            if(BlockMonsters||player.hp<=0)return;
            scopeRise+=Time.deltaTime;
            corridorPatients.RiseFromScopeBed(scopeHunter,scopeRise);
            if(scopeRise<.86f)return;
            scopeAwake=true;
            corridorPatients.ClearScopeBed();
            scopeHunter.gameObject.SetActive(true);
            scopeHunter.BeginScopePursuit();
        }
    }

    internal sealed partial class CorridorPatients {
        Transform[] standingBones,bedBones;
        Vector3 standingHip;
        internal void ClearScopeBed()=>scopePatient.bed.gameObject.SetActive(false);
        internal void ReleaseScopePatient(WardMonster hunter){
            var p=scopePatient;
            foreach(Transform child in p.bed)
                if(child!=p.root)child.gameObject.SetActive(false);
            if(biteShape>=0)scopeSkin.SetBlendShapeWeight(biteShape,0);
            PoseScopeRest(p);
            PoseScopeIdle(p,0,0,0);
            // Sample the actual first combat pose for a seamless handoff between rigs.
            var anim=hunter.GetComponent<Animation>();
            anim.clip.SampleAnimation(hunter.gameObject,0);
            standingBones=hunter.GetComponent<SkinnedMeshRenderer>().bones;
            bedBones=scopeSkin.bones;
            standingHip=hunter.transform.Find("Hip").position;
        }

        internal void RiseFromScopeBed(WardMonster hunter,float t){
            var p=scopePatient;
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float up=E(.055f,.32f),turn=E(.21f,.59f),drop=E(.48f,.76f);
            float load=E(.58f,.73f)-E(.73f,.86f);
            float reach=E(.08f,.34f)-E(.39f,.74f);
            float face=E(0,.16f);
            var start=p.bed.TransformPoint(0,.142f,.026f);
            var landing=hunter.transform.position;
            var edge=Vector3.Lerp(start,landing,.52f);
            edge.y=start.y;
            p.root.position=Vector3.Lerp(Vector3.Lerp(start,edge,turn),landing+Vector3.up*.8f,drop)
                +Vector3.up*(.09f*Sin(PI*turn)-.075f*load);
            p.hip.rotation=Quaternion.Euler(-90*(1-up),90+90*turn,0);
            p.chest.localRotation=Quaternion.Euler(Backrest+29*reach+23*load,20*(up-turn),6*reach);
            p.head.localRotation=Quaternion.Euler(9-23*face-15*reach,34*(1-turn),4-13*reach);
            p.left.Fold(-11-108*reach,-13-19*reach,-6-23*reach,16);
            p.right.Fold(-5-54*reach,-8-36*reach,5+37*reach,12);
            // Swing the feet over the free end of the bench, then absorb the landing.
            void Leg(Limb leg,float delay){
                float fold=E(.35f+delay,.57f+delay);
                leg.Fold(-90*up-9*reach+69*drop-18*load,14+75*fold-51*drop+28*load,0,-11);
            }
            Leg(p.legL,0);Leg(p.legR,.045f);
            if(t<.7f)return;
            float blend=E(.7f,.86f);
            p.root.position=Vector3.Lerp(p.root.position,standingHip,blend);
            for(int i=0;i<bedBones.Length;i++){
                var bone=bedBones[i];
                if(bone==p.hip)bone.rotation=Quaternion.Slerp(bone.rotation,standingBones[i].rotation,blend);
                else bone.localRotation=Quaternion.Slerp(bone.localRotation,standingBones[i].localRotation,blend);
            }
        }
    }

    public sealed partial class WardMonster {
        internal void BeginScopePursuit(){
            Track(tour.player.transform.position);
        }

        void AdvanceClaws(float before,float phase,float dt,Vector3 delta){
            // Only steer during the two wind-ups. A sidestep can evade either cut.
            if(phase<.19f||phase>.4f&&phase<.55f)Turn(delta,dt);
            if(phase>.075f&&phase<.79f){
                float travel=Min(4.25f*dt,Max(0,Vector3.Dot(transform.forward,delta)-.81f));
                body.Move(transform.forward*travel-Vector3.up*(2*dt));
            }
            if(before<.5f&&phase>=.5f)contact=false;
            float offset=phase>=.5f?.34f:0;
            if(!contact&&before<=strike.end+offset&&phase>=strike.start+offset)TryUpperContact();
        }
    }
}

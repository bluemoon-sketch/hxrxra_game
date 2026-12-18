using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // The shelter coroutine owns the door, camera and one witness until contact.
        internal WardMonster LockerHunter {get;private set;}

        WardMonster LockerWitness(Transform unit){
            WardMonster nearest=null;
            float best=float.PositiveInfinity;
            int room=RoomMask(unit.position);
            foreach(var m in floors[level].GetComponentsInChildren<WardMonster>()){
                bool sameRoom=room==RoomMask(m.transform.position);
                if(!Sheltering)m.CheckShelterCover(sameRoom);
                float d=(m.transform.position-player.transform.position).sqrMagnitude;
                if(d>=best||!m.NoticedLockerEntry(this,sameRoom))continue;
                best=d;nearest=m;
            }
            return nearest;
        }

        IEnumerator InspectLocker(WardMonster hunter,Transform unit){
            LockerHunter=hunter;
            var mark=unit.TransformPoint(.10f,.018f,-.99f);
            hunter.Investigate(mark);
            // A blocked aisle must never trap a player or pull them through a wall.
            for(float elapsed=0;elapsed<6.5f;elapsed+=Time.deltaTime){
                if(!hunter||!hunter.isActiveAndEnabled||hunter.Stunned)break;
                if(Time.deltaTime>0&&hunter.AtLocker(mark,unit.forward)){
                    yield return new WaitForSeconds(.32f);
                    if(hunter&&hunter.isActiveAndEnabled&&!hunter.Stunned)yield break;
                    break;
                }
                yield return null;
            }
            if(hunter)hunter.AbandonLocker();
            LockerHunter=null;
        }

        IEnumerator PullFromLocker(Transform unit,Vector3 inside,Vector3 front){
            var hunter=LockerHunter;
            var view=player.view.transform;
            var start=hunter.transform.position;
            var retreat=hunter.StepBackPoint(unit,front);
            float Ease(float v)=>Mathf.SmoothStep(0,1,v);
            void Swing(float open)=>lockerPivot.localRotation=Quaternion.Euler(0,103*Ease(open),0);

            // Look through the widening gap first, then cut to the open side of the locker.
            var spill=new GameObject("Locker spill").AddComponent<Light>();
            spill.transform.SetParent(unit,false);
            spill.transform.localPosition=new Vector3(.48f,1.88f,-.35f);
            spill.color=new Color(.63f,.78f,1);
            spill.range=3.1f;
            doorAudio.OpenLocker(cues,exiting:true);
            for(float t=0;t<.59f;t+=Time.deltaTime){
                Swing((t-.16f)/.4f);
                spill.intensity=.38f*Ease(t/.21f);
                hunter.ReachFor(Handle, Ease(t/.17f)*(1-Ease((t-.38f)/.19f)));
                // Retreat behind the door before it swings out so long hair cannot cross the camera.
                view.position=unit.TransformPoint(.03f,1.68f,.11f);
                view.LookAt(hunter.transform.position+Vector3.up*1.66f);
                yield return null;
            }
            Swing(1);
            spill.transform.localPosition=new Vector3(1.12f,2.13f,-1.48f);
            spill.intensity=.74f;
            var centre=unit.TransformPoint(.1f,1.25f,-1.11f);
            var offset=unit.TransformDirection(new Vector3(1.65f,.29f,-1.43f));
            if(Physics.SphereCast(centre,.16f,offset.normalized,out var hit,offset.magnitude,1,QueryTriggerInteraction.Ignore))
                offset=offset.normalized*Mathf.Max(.25f,hit.distance-.04f);
            view.position=centre+offset;
            player.SetPlayerVisible(true);
            player.TimedShelter(false);
            for(float t=0;t<.91f;t+=Time.deltaTime){
                // Reach into the cabinet, then step back and pull by the shoulder.
                float pull=Ease((t-.19f)/.59f);
                var pulled=Vector3.Lerp(inside,front,pull);
                player.transform.position=pulled;
                hunter.BackOut(Vector3.Lerp(start,retreat,pull),pulled,pull);
                hunter.ReachFor(player.leftShoulder.position-unit.forward*.05f,
                    Ease(t/.18f)*(1-Ease((t-.65f)/.21f)));
                view.LookAt(centre+unit.forward*(.39f-.71f*pull)+Vector3.up*.065f);
                yield return null;
            }
            hunter.ReachFor(Vector3.zero,0);
            player.transform.position=front;
            player.Animate("Idle",.08f);
            doorAudio.CloseLocker(cues);
            // The matron needs both hands free for the bite once the door shuts.
            float duration=hunter.voice==WardVoice.Matron?.43f:hunter.BeginLockerStrike(front);
            for(float t=0;t<duration;t+=Time.deltaTime){
                Swing(1-t/.43f);
                spill.intensity=.74f*(1-Ease(t/duration));
                shelterFill=1-Ease(t/duration);Brightness();
                yield return null;
            }
            Swing(0);
            Destroy(spill.gameObject);
        }
    }

    public sealed partial class WardMonster {
        Vector3 lockerGrip;
        float lockerReach;

        internal bool NoticedLockerEntry(HospitalTour scene,bool sameRoom){
            if(tour!=scene||!isActiveAndEnabled||showcase||Stunned||!body.enabled)return false;
            if(coveredEntry)return false;
            if(voice==WardVoice.Matron){
                // CheckShelterCover already excluded distant or blocked pursuers.
                if(Pursuing)return true;
                // The cabinet opening is audible throughout the room, even behind shelves.
                if(!sameRoom&&!HeardRun())return false;
                AlertMatron(scene.player.transform.position);
                return true;
            }
            if(voice!=WardVoice.WardPatient||!Upper&&!scene.PatientGimmickCleared)return false;
            if(Upper&&ReturningToPatrol)return false;
            return Pursuing||(recover<=0&&InSight(scene.player.transform.position,1.02f,true));
        }

        internal void Investigate(Vector3 mark){
            ClearDoors();
            if(voice==WardVoice.Matron)CancelRush();
            path.Reset();
            attacking=contact=false;
            Track(mark);
        }
        internal void AbandonLocker(){
            // A blocked approach cancels the grab, not the pursuit.
            attacking=false;
            lockerReach=0;
            path.Reset();
        }
        internal bool AtLocker(Vector3 mark,Vector3 forward){
            if(voice==WardVoice.Matron&&Resting)return false;
            // Aim for the clear space in front of the cabinet, stopping earlier
            // for the patient's forward-leaning head when a chair narrows the aisle.
            float reach=voice==WardVoice.WardPatient?.30f:.09f;
            if(Flat(mark-transform.position).magnitude>reach){
                MoveToward(mark,Time.deltaTime);
                return false;
            }
            Turn(forward,Time.deltaTime);Play("Idle");
            return Vector3.Dot(forward,transform.forward)>.995f&&Clear(mark+forward*.52f,1.05f);
        }

        internal Vector3 StepBackPoint(Transform unit,Vector3 front){
            // Prefer straight back. Beside a bed there may only be room at an angle.
            var from=transform.position;
            foreach(float yaw in new[]{0f,33f,-33f,62f,-62f,88f,-88f}){
                var dest=front-Quaternion.AngleAxis(yaw,Vector3.up)*unit.forward*.96f;
                var step=Flat(dest-from);
                float r=body.radius+.01f;
                if(!Physics.CapsuleCast(from+Vector3.up*(r+.045f),from+Vector3.up*(body.height-r),
                    r,step.normalized,step.magnitude,1,QueryTriggerInteraction.Ignore))return dest;
            }
            return front-unit.forward*.78f;
        }
        internal void BackOut(Vector3 target,Vector3 pulled,float pull){
            var step=Flat(target-transform.position);
            body.Move(step);
            Turn(Flat(pulled-transform.position),Time.deltaTime);
            if(pull>0&&pull<1){
                Play("Walk",.07f);
                clips["Walk"].speed=-Mathf.Clamp(step.magnitude/Mathf.Max(.001f,Time.deltaTime),.4f,2.1f);
            }else if(Motion=="Walk"){
                clips["Walk"].speed=1;
                Play("Idle",.07f);
            }
        }
        internal void ReachFor(Vector3 target,float amount){
            lockerGrip=target;lockerReach=amount;
            BindUpperBody();
        }

        // Solve against the animated handle, then the moving shoulder after the door opens.
        void PoseLockerGrab(){
            float k=lockerReach;
            chestJoint.localRotation*=Quaternion.Euler((voice==WardVoice.Matron?23:5)*k,-12*k,0);
            Grip(0,lockerGrip,k);
        }
        void Grip(int side,Vector3 target,float k){
            var grabArm=shoulders[side];
            var grabElbow=elbows[side];
            var grabWrist=wrists[side];
            float a=grabElbow.localPosition.magnitude,b=grabWrist.localPosition.magnitude;
            var delta=target-grabArm.position;
            var dir=delta.normalized;
            float d=Mathf.Clamp(delta.magnitude-.11f,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(d*d+a*a-b*b)/(2*d);
            var bend=Vector3.ProjectOnPlane(transform.right*(side==0?1:-1)-Vector3.up*.62f,dir).normalized;
            var upper=dir*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var joint=grabArm.position+upper;
            var wrist=grabArm.position+dir*d;
            grabArm.rotation=Quaternion.Slerp(grabArm.rotation,
                Quaternion.FromToRotation(grabElbow.position-grabArm.position,upper)*grabArm.rotation,k);
            grabElbow.rotation=Quaternion.Slerp(grabElbow.rotation,
                Quaternion.FromToRotation(grabWrist.position-grabElbow.position,wrist-joint)*grabElbow.rotation,k);
            grabWrist.rotation=Quaternion.Slerp(grabWrist.rotation,
                Quaternion.FromToRotation(-grabWrist.up,dir)*grabWrist.rotation,k);
        }
        internal float BeginLockerStrike(Vector3 target){
            clips["Walk"].speed=1;
            transform.rotation=Quaternion.LookRotation(Flat(target-transform.position));
            if(Upper){
                StartUpperStrike(Moves[0],0);
                return clips[Motion].length*strike.start;
            }
            Play("Attack",.08f,true);
            return StrikeTime;
        }
        internal void FinishLockerStrike(){
            // Hand off at the actual contact frame. The normal attack then plays its recovery once.
            var target=tour.player.transform.position;
            Track(target);
            if(Upper){
                path.Reset();
                attackTime=clips[strike.clip].length*strike.start;
                TryUpperContact();
                return;
            }
            attacking=contact=true;
            attackTime=StrikeTime;
            path.Reset();
            if(Flat(target-transform.position).magnitude<=Reach&&Clear(target,.73f))
                tour.player.WardImpact(transform.position,contactSound);
        }
    }
}

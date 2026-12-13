using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        bool wardenEscaping;
        Vector3 retreatDir;
        Material retreatSkin;

        internal void WaitInside(HospitalDoor door){
            var frame=door.transform;
            body.enabled=false;
            var at=frame.position-frame.forward*1.04f;
            transform.SetPositionAndRotation(at,frame.rotation);
            body.height=2.26f;
            body.center=Vector3.up*1.13f;
            ducking=true;
            body.enabled=true;
            path.Reset();
            Play("Idle",0,true);
        }

        internal void BeginWardenThrow(){
            wardenEscaping=true;
            ClearDoors();
            Pursuing=attacking=contact=false;
            recover=idle=0;
            path.Reset();
            BindUpperBody();
            retreatSkin=GetComponent<SkinnedMeshRenderer>().sharedMaterial;
            Play("HitHeavy",.04f,true);
        }

        internal void CloseForThrow(Vector3 victim,float t){
            var delta=Flat(victim-transform.position);
            Turn(delta,Time.deltaTime*3);
            if(t<.15f)return;
            float step=Mathf.Min(3.9f*Time.deltaTime,delta.magnitude-1.02f);
            if(step>0){
                body.Move(delta.normalized*step+Vector3.down*(Time.deltaTime*2));
                Play(ducking?"DuckWalk":"Run",.08f);
                clips[Motion].speed=ducking?2.5f:1.45f;
            }else Play("Idle",.1f);
        }

        internal void PoseWardenGrip(Transform left,Transform right,float t){
            float Ease(float from,float to)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));
            float grab=Ease(.36f,.67f)*(1-Ease(1.43f,1.74f));
            float lift=Ease(.66f,1.12f);
            float thrust=Ease(1.25f,1.44f);
            float pitch=ducking?9-23*lift+26*thrust:31-35*lift+40*thrust;
            chestJoint.localRotation*=Quaternion.Euler(grab*pitch,grab*(-14*lift+22*thrust),0);
            headJoint.localRotation*=Quaternion.Euler(grab*(9-12*thrust),0,-6*grab);
            for(int i=0;i<2;i++){
                var target=i==0?left.position:right.position;
                var push=shoulders[i].position+transform.forward*1.28f-Vector3.up*.28f;
                Grip(i,Vector3.Lerp(target,push,Ease(1.38f,1.57f)),grab);
            }
        }

        internal void LaunchVictim(){
            throat.PlayOneShot(contactSound,.9f);
            retreatDir=FindRetreat(-transform.forward);
        }

        // Choose open floor away from the player. Re-evaluate at corners instead of running into a wall.
        Vector3 FindRetreat(Vector3 away){
            float best=float.NegativeInfinity;
            var choice=away;
            for(int i=0;i<16;i++){
                var dir=Quaternion.Euler(0,i*22.5f,0)*away;
                float score=ClearLane(dir,4.6f)+Vector3.Dot(dir,away)*1.65f;
                if(score>best){best=score;choice=dir;}
            }
            return choice;
        }

        internal void Flee(float time){
            if(time<.33f)return;
            DoorClearance();
            if(ClearLane(retreatDir,.65f)<.3f)
                retreatDir=FindRetreat(Flat(transform.position-tour.player.transform.position).normalized);
            Turn(retreatDir,Time.deltaTime*3.5f);
            float speed=Mathf.Max(0,Vector3.Dot(transform.forward,retreatDir))*3.85f;
            if(speed>.1f){
                Play(ducking?"DuckWalk":"Run",.095f);
                clips[Motion].speed=ducking?2.65f:1.49f;
                body.Move((transform.forward*speed-Vector3.up*2)*Time.deltaTime);
            }
            retreatSkin.SetFloat("_WardFade",Mathf.SmoothStep(0,1,(time-1.44f)/.66f));
        }

        internal void FinishEscape(bool escaped){
            wardenEscaping=false;
            if(escaped)gameObject.SetActive(false);
            if(retreatSkin)retreatSkin.SetFloat("_WardFade",0);
        }
    }

    public sealed partial class HospitalTour {
        const string wardenKey=checkpoint+".wardenGone";
        bool wardenGone,wardenStaged;
        WardMonster electricalWarden,throwingWarden;
        float wardenTime;
        const float ReleaseTime=1.43f;

        void RestoreWarden(bool gone){
            wardenGone=gone;
            electricalWarden=floors[0].GetComponentsInChildren<WardMonster>(true)
                .FirstOrDefault(m=>m.voice==WardVoice.Warden&&!m.showcase);
            if(gone&&electricalWarden)electricalWarden.gameObject.SetActive(false);
        }
        void StageWarden(){
            if(wardenGone||wardenStaged||!electricalWarden||!electricalWarden.isActiveAndEnabled)return;
            wardenStaged=true;
            if(!electricalWarden.Pursuing)electricalWarden.WaitInside(storageLink);
        }

        // Solve the hands after posing the victim so contact follows the moving shoulders.
        void PoseWardenThrow(){
            float flight=wardenTime-ReleaseTime;
            float hoist=Phase(wardenTime,.65f,1.12f);
            float height=hoist*(.62f-.08f*Phase(wardenTime,1.12f,1.28f)+.09f*Phase(wardenTime,1.28f,ReleaseTime));
            if(flight>=0){
                tumble.Pose(flight<.48f?flight:.48f+(flight-.48f)*1.52f);
                height*=1-Phase(flight,0,.45f);
            }
            if(flight<.45f)tumble.Hoist(height,hoist*(1-Phase(flight,0,.19f)),wardenTime);
            if(flight<.33f)throwingWarden.PoseWardenGrip(player.leftShoulder,arm,wardenTime);
        }

        internal IEnumerator WardenEscape(WardMonster guard){
            InSequence=true;
            player.PrepareForBite();
            guard.BeginWardenThrow();
            var victim=player.transform;
            var initial=victim.rotation;
            var enemy=guard.transform;
            var away=Vector3.ProjectOnPlane(victim.position-enemy.position,Vector3.up).normalized;
            if(away.sqrMagnitude<.01f)away=enemy.forward;
            var face=Quaternion.LookRotation(-away);
            var travel=player.ThrowPath(away);
            var landing=travel.sqrMagnitude>.001f?Quaternion.LookRotation(-travel):face;
            var side=ThrowCamera(victim.position,travel,landing,enemy.right);
            var view=player.view.transform;
            var fill=new GameObject("Warden throw light").AddComponent<Light>();
            fill.color=new Color(.64f,.76f,1);
            fill.range=4.8f;
            fill.intensity=5.3f;
            throwingWarden=guard;
            tumble=new HororaTumble(player,true);
            float moved=0;
            bool launched=false,landed=false;
            try{
                for(wardenTime=0;wardenTime<ReleaseTime+2.24f;wardenTime+=Time.deltaTime){
                    if(!guard||!guard.isActiveAndEnabled)yield break;
                    float flight=wardenTime-ReleaseTime;
                    if(flight<0){
                        guard.CloseForThrow(victim.position,wardenTime);
                        victim.rotation=Quaternion.Slerp(initial,face,Phase(wardenTime,.06f,.5f));
                    }else{
                        if(!launched){launched=true;guard.LaunchVictim();}
                        float u=Mathf.Clamp01(flight/.56f);
                        float progress=u*(1.27f-.27f*u);
                        if(moved<1)player.SlideAfterThrow(travel*(progress-moved));
                        moved=progress;
                        victim.rotation=Quaternion.Slerp(face,landing,Phase(flight,0,.23f));
                        if(!landed&&flight>=.44f){
                            landed=true;
                            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.95f);
                        }
                        guard.Flee(flight);
                    }
                    // Cut from the side of the lift to the floor, looking past Horora at the retreat.
                    float low=Phase(flight,0,.46f)*(1-Phase(flight,1.27f,2.16f));
                    float up=Phase(wardenTime,.65f,1.12f)*(1-Phase(flight,0,.45f));
                    var focus=victim.position+Vector3.up*(1.31f+.37f*up-.78f*low)-away*(.4f*(1-Phase(flight,0,.4f)));
                    var armDir=flight<.44f?side*2.56f+away*.63f+Vector3.up*.21f:
                        away*1.78f+side*.89f+Vector3.up*(.33f+.43f*low);
                    float room=armDir.magnitude;
                    if(Physics.SphereCast(focus,.15f,armDir.normalized,out var hit,room,1,QueryTriggerInteraction.Ignore))
                        room=Mathf.Max(.16f,hit.distance-.045f);
                    float shake=landed?.12f*Mathf.Sin(73*(flight-.44f))*Mathf.Exp(-9*(flight-.44f)):0;
                    view.position=focus+armDir.normalized*room;
                    view.LookAt(Vector3.Lerp(focus,enemy.position+Vector3.up*1.31f,landed?.36f:0)+Vector3.up*shake);
                    view.Rotate(0,0,5*low+47*shake);
                    fill.transform.position=Vector3.Lerp(view.position,focus,.28f)+Vector3.up*.42f;
                    yield return null;
                }
                wardenGone=true;
                if(ReadControls){PlayerPrefs.SetInt(wardenKey,1);PlayerPrefs.Save();}
            }finally{
                throwingWarden=null;
                tumble=null;
                if(guard)guard.FinishEscape(wardenGone);
                Destroy(fill.gameObject);
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                player.Animate("Idle",.09f);
                player.yaw=face.eulerAngles.y;
                player.PlaceCamera(1);
                InSequence=false;
            }
            opening.Begin(player,ArrivalDialogue.Scene.WardenEscape);
        }
    }
}

using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        bool wardenEscaping;
        Material retreatSkin;

        internal void WaitInside(HospitalDoor door){
            var frame=door.transform;
            // Keep the crouch visible. OnEnable restores the controller when the door opens.
            enabled=false;
            body.enabled=false;
            var at=frame.position-frame.forward*1.04f;
            transform.SetPositionAndRotation(at,frame.rotation);
            body.height=2.26f;
            body.center=Vector3.up*1.13f;
            ducking=true;
            path.Reset();
            Play("Idle",0,true);
        }

        internal void BeginWardenThrow(bool first){
            StopPattern();
            wardenEscaping=true;
            ClearDoors();
            Pursuing=attacking=contact=false;
            recover=idle=0;
            path.Reset();
            BindUpperBody();
            retreatSkin=GetComponent<SkinnedMeshRenderer>().sharedMaterial;
            Play(first?"Idle":"HitHeavy",.04f,true);
        }

        internal void CloseForThrow(Vector3 victim,float t){
            var delta=Flat(victim-transform.position);
            Turn(delta,Time.deltaTime*3);
            if(t<.15f)return;
            // His three heads project well past the shoulders when ducking under a lintel.
            float stride=3.9f*Time.deltaTime;
            float step=Mathf.Clamp(delta.magnitude-(ducking?1.38f:1.14f),-stride,stride);
            if(Mathf.Abs(step)>.01f&&t<.58f){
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
            float pitch=ducking?-11-15*lift+22*thrust:31-35*lift+40*thrust;
            chestJoint.localRotation*=Quaternion.Euler(grab*pitch,grab*(-14*lift+22*thrust),0);
            headJoint.localRotation*=Quaternion.Euler(grab*(9-12*thrust),0,-6*grab);
            for(int i=0;i<2;i++){
                var target=(i==0?left.position:right.position)+transform.right*(i==0?.13f:-.13f)-transform.forward*.08f;
                var push=shoulders[i].position+transform.forward*1.28f-Vector3.up*.28f;
                Grip(i,Vector3.Lerp(target,push,Ease(1.38f,1.57f)),grab);
            }
        }

        internal void LaunchVictim()=>tour.cues.PlayOneShot(contactSound,.72f);
        internal void WardenCry()=>Vocalize(true);

        internal void RunToDoor(Vector3 goal,bool duck){
            DoorClearance();
            if(duck&&!ducking){
                ducking=true;
                body.height=2.26f;
                body.center=Vector3.up*1.13f;
            }
            var step=Flat(path.Next(transform.position,goal)-transform.position);
            Turn(step,Time.deltaTime*3.9f);
            float speed=Mathf.Max(0,Vector3.Dot(transform.forward,step.normalized))*4.65f;
            Play(ducking?"DuckWalk":"Run",.095f);
            clips[Motion].speed=ducking?2.65f:1.65f;
            body.Move(Vector3.ClampMagnitude(step,speed*Time.deltaTime)-Vector3.up*(2*Time.deltaTime));
        }
        internal void FadeWarden(float u)=>retreatSkin.SetFloat("_WardFade",Mathf.SmoothStep(0,1,u));
        internal void StartBattle(){
            wardenEscaping=false;
            Track(tour.player.transform.position);
            Play("Idle",.14f);
            cooldown=.55f;
        }

        internal void FinishEscape(bool escaped){
            wardenEscaping=false;
            if(escaped)gameObject.SetActive(false);
            if(retreatSkin)retreatSkin.SetFloat("_WardFade",0);
        }
    }

    public sealed partial class HospitalTour {
        const string wardenKey=checkpoint+".wardenGone";
        bool wardenGone,wardenStaged,openingThrow;
        BreachedDoor storageWreck;
        public bool WardenBattle=>wardenStaged&&!wardenGone;
        bool SealedForWarden(HospitalDoor door)=>WardenBattle&&(door==storageDoor||door==storageLink||door==electricalDoor);
        WardMonster electricalWarden,throwingWarden;
        internal bool InWardenThrow=>throwingWarden;
        float wardenTime,wardenRise;
        const float ReleaseTime=1.43f;

        void RestoreWarden(bool gone){
            wardenGone=gone;
            electricalWarden=floors[0].GetComponentsInChildren<WardMonster>(true)
                .FirstOrDefault(m=>m.voice==WardVoice.Warden&&!m.showcase);
            if(!electricalWarden)return;
            if(!gone){
                electricalWarden.WaitInside(storageLink);
                return;
            }
            electricalWarden.gameObject.SetActive(false);
            storageWreck=new BreachedDoor(storageDoor);
            storageWreck.SetBroken(true);
            storageWreck.PoseStorage(3,true);
            storageLink.Swing(1,1);
        }
        bool StageWarden(){
            if(wardenGone||wardenStaged||!electricalWarden||!electricalWarden.gameObject.activeInHierarchy)return false;
            wardenStaged=true;
            storageWreck=new BreachedDoor(storageDoor);
            electricalWarden.enabled=true;
            return true;
        }

        // Solve the hands after posing the victim so contact follows the moving shoulders.
        void PoseWardenThrow(){
            player.SupportTorch();
            float flight=wardenTime-ReleaseTime;
            if(openingThrow&&flight>0)flight-=.264f*Phase(flight,0,.704f);
            float hoist=Phase(wardenTime,.65f,1.12f);
            float height=hoist*(.62f-.08f*Phase(wardenTime,1.12f,1.28f)+.09f*Phase(wardenTime,1.28f,ReleaseTime));
            if(flight>=0){
                if(openingThrow)tumble.Pose(flight<.48f?flight:.48f+(flight-.48f)*1.52f);
                else{
                    float down=Phase(flight,.46f,.81f)*(1-Phase(wardenRise,.04f,.6f));
                    tumble.Pose(Mathf.Min(flight,.8f)+wardenRise,down);
                }
                height*=1-Phase(flight,0,.45f);
            }
            if(flight<.45f)tumble.Hoist(height,hoist*(1-Phase(flight,0,.19f)),wardenTime);
            if(flight<.33f)throwingWarden.PoseWardenGrip(player.leftShoulder,arm,wardenTime);
            // Aim the existing light from the held lens. After the fall the beam
            // settles on the doorway instead of following the cinematic camera.
            var beam=player.flashlight;
            beam.enabled=player.TorchEquipped&&player.lightOn;
            if(!beam.enabled)return;
            var focus=throwingWarden.transform.position+Vector3.up*(1.96f-.58f*Phase(flight,0,.5f));
            if(!openingThrow)focus=Vector3.Lerp(focus,storageDoor.transform.TransformPoint(0,.82f,0),Phase(flight,.14f,.88f));
            var direction=focus-player.leftPalm.position;
            if(direction.sqrMagnitude<.04f)direction=player.transform.forward;
            var barrel=player.torchAim.position-player.torchLens.position;
            player.leftPalm.rotation=Quaternion.FromToRotation(barrel,direction)*player.leftPalm.rotation;
            beam.transform.SetPositionAndRotation(player.torchLens.position,Quaternion.LookRotation(direction));
        }

        IEnumerator BreakStorageExit(WardMonster guard,Transform view){
            var frame=storageDoor.transform;
            var actor=guard.transform;
            var controller=guard.GetComponent<CharacterController>();
            var victim=player.GetComponent<CharacterController>();
            var mark=frame.TransformPoint(0,0,.94f);
            var through=frame.TransformPoint(0,0,-2.25f);
            var cameraMark=frame.TransformPoint(-1.86f,1.43f,3.34f);
            void Frame(float t){
                var focus=Vector3.Lerp(actor.position+Vector3.up*1.32f,frame.TransformPoint(0,1.09f,0),.43f);
                var offset=cameraMark-focus;
                float distance=offset.magnitude;
                if(Physics.SphereCast(focus,.13f,offset.normalized,out var wall,distance,1,QueryTriggerInteraction.Ignore))
                    distance=Mathf.Max(.16f,wall.distance-.04f);
                view.position=focus+offset.normalized*distance;
                view.LookAt(focus+Vector3.up*(t>0?.18f*Mathf.Sin(t*67)*Mathf.Exp(-6*t):0));
            }
            Physics.IgnoreCollision(controller,victim,true);
            try{
                for(float t=0;t<3.2f;t+=Time.deltaTime){
                    if(Vector3.ProjectOnPlane(actor.position-mark,Vector3.up).magnitude<.24f)break;
                    guard.RunToDoor(mark,frame.InverseTransformPoint(actor.position).z<2.35f);
                    Frame(0);
                    yield return null;
                }
                guard.WardenCry();
                storageWreck.SetBroken(true);
                cues.PlayOneShot(Resources.Load<AudioClip>("PatientEscape/Splinters"),1);
                cues.PlayOneShot(Resources.Load<AudioClip>("Foley/WallHitA"),1);
                for(float t=0;t<1.56f;t+=Time.deltaTime){
                    storageWreck.PoseStorage(t,true);
                    storageLink.Swing(Phase(t,.22f,1.46f),1);
                    if(frame.InverseTransformPoint(actor.position).z> -1.92f)guard.RunToDoor(through,true);
                    guard.FadeWarden((t-.79f)/.62f);
                    Frame(t);
                    yield return null;
                }
                storageWreck.PoseStorage(3,true);
                storageLink.Swing(1,1);
            }finally{
                Physics.IgnoreCollision(controller,victim,false);
            }
        }

        internal IEnumerator WardenThrow(WardMonster guard,bool first){
            InSequence=true;
            openingThrow=first;
            wardenRise=0;
            player.PrepareForBite();
            player.flashlight.enabled=player.TorchEquipped&&player.lightOn;
            guard.BeginWardenThrow(first);
            var victim=player.transform;
            var initial=victim.rotation;
            var enemy=guard.transform;
            var away=Vector3.ProjectOnPlane(victim.position-enemy.position,Vector3.up).normalized;
            if(away.sqrMagnitude<.01f)away=enemy.forward;
            var face=Quaternion.LookRotation(-away);
            var exit=storageDoor.transform;
            var travel=first?Vector3.ProjectOnPlane(exit.TransformPoint(0,0,.41f)-victim.position,Vector3.up):player.ThrowPath(away);
            var throwStart=victim.position;
            bool shut=first&&storageDoor.Open;
            float swingSide=storageDoor.Side;
            var landing=travel.sqrMagnitude>.001f?Quaternion.LookRotation(-travel):face;
            var side=ThrowCamera(victim.position,travel,landing,enemy.right);
            var view=player.view.transform;
            throwingWarden=guard;
            tumble=new HororaTumble(player,true);
            float moved=0;
            bool cried=false,launched=false,landed=false;
            try{
                for(wardenTime=0;wardenTime<ReleaseTime+(first?2.59f:1.17f);wardenTime+=Time.deltaTime){
                    if(!guard||!guard.isActiveAndEnabled)yield break;
                    float elapsed=wardenTime-ReleaseTime;
                    float flight=first?elapsed-.264f*Phase(elapsed,0,.704f):elapsed;
                    if(!cried&&wardenTime>=.47f){cried=true;guard.WardenCry();}
                    if(flight<0){
                        if(shut)storageDoor.Swing(1-Phase(wardenTime,0,.65f),swingSide);
                        guard.CloseForThrow(victim.position,wardenTime);
                        victim.rotation=Quaternion.Slerp(initial,face,Phase(wardenTime,.06f,.5f));
                    }else{
                        if(!launched){launched=true;guard.LaunchVictim();}
                        float u=Mathf.Clamp01(first?elapsed/.704f:flight/.56f);
                        float progress=u*(1.27f-.27f*u);
                        if(first){
                            var point=throwStart+travel*progress+exit.forward*(.69f*Phase(elapsed,.704f,1.12f));
                            player.SlideAfterThrow(Vector3.ProjectOnPlane(point-victim.position,Vector3.up));
                        }else if(moved<1)player.SlideAfterThrow(travel*(progress-moved));
                        moved=progress;
                        victim.rotation=Quaternion.Slerp(face,landing,Phase(flight,0,.23f));
                        if(!landed&&flight>=.44f){
                            landed=true;
                            if(first){
                                storageWreck.Jam();
                                cues.PlayOneShot(Resources.Load<AudioClip>("PatientEscape/Splinters"),.95f);
                                cues.PlayOneShot(Resources.Load<AudioClip>("Foley/WallHitB"),1);
                            }
                            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.95f);
                        }
                        if(first){
                            if(landed)storageWreck.PoseStorage(elapsed-.704f,false);
                            var entry=storageLink.transform;
                            if(elapsed>.32f&&entry.InverseTransformPoint(enemy.position).z<1.43f)
                                guard.RunToDoor(entry.TransformPoint(0,0,1.54f),true);
                            else if(elapsed>1.06f)guard.RoarAtDoor();
                            storageLink.Swing(1-Phase(elapsed,1.27f,2.42f),1);
                        }
                    }
                    // Cut from the side of the lift to the floor, looking past Horora at the retreat.
                    float low=Phase(flight,0,.46f)*(1-Phase(flight,1.27f,2.16f));
                    float up=Phase(wardenTime,.65f,1.12f)*(1-Phase(flight,0,.45f));
                    var focus=victim.position+Vector3.up*(1.31f+.37f*up-.78f*low)-away*(.4f*(1-Phase(flight,0,.4f)));
                    var armDir=flight<.44f?side*2.56f+away*.63f+Vector3.up*.21f:
                        away*1.78f+side*.89f+Vector3.up*(.33f+.43f*low);
                    if(first&&elapsed>=0){
                        focus=Vector3.Lerp(focus,exit.TransformPoint(0,1.03f,.38f),Phase(elapsed,.25f,.73f));
                        armDir=Vector3.Lerp(armDir,exit.TransformDirection(-1.02f,.32f,2.86f),Phase(elapsed,0,.54f));
                    }
                    float room=armDir.magnitude;
                    if(Physics.SphereCast(focus,.15f,armDir.normalized,out var hit,room,1,QueryTriggerInteraction.Ignore))
                        room=Mathf.Max(.16f,hit.distance-.045f);
                    float shake=landed?.12f*Mathf.Sin(73*(flight-.44f))*Mathf.Exp(-9*(flight-.44f)):0;
                    view.position=focus+armDir.normalized*room;
                    view.LookAt(Vector3.Lerp(focus,enemy.position+Vector3.up*1.31f,!first&&landed?.36f:0)+Vector3.up*shake);
                    view.Rotate(0,0,5*low+47*shake);
                    yield return null;
                }
                if(first){
                    storageLink.Swing(0,1);
                    guard.StartBattle();
                }else{
                    yield return BreakStorageExit(guard,view);
                    wardenGone=true;
                    guard.FinishEscape(true);
                    // Only now cut back to Horora, still down. Resume the same tumble
                    // through the seated brace and rise before returning control.
                    for(float t=0;t<1.82f;t+=Time.deltaTime){
                        wardenRise=Mathf.Min(2.26f,Mathf.Max(0,t-.16f)*1.4f);
                        var focus=victim.position+Vector3.up*(.39f+.73f*Phase(wardenRise,.66f,2.13f));
                        var offset=side*2.27f+Vector3.up*1.02f+landing*Vector3.forward*.46f;
                        float room=offset.magnitude;
                        if(Physics.SphereCast(focus,.14f,offset.normalized,out var wall,room,1,QueryTriggerInteraction.Ignore))
                            room=Mathf.Max(.16f,wall.distance-.04f);
                        view.position=focus+offset.normalized*room;
                        view.LookAt(focus);
                        yield return null;
                    }
                    wardenRise=2.26f;
                }
            }finally{
                throwingWarden=null;
                tumble=null;
                if(guard&&!wardenGone)guard.FinishEscape(false);
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                player.Animate("Idle",.09f);
                player.yaw=first?Quaternion.LookRotation(Vector3.ProjectOnPlane(enemy.position-victim.position,Vector3.up)).eulerAngles.y:face.eulerAngles.y;
                if(first)victim.rotation=Quaternion.Euler(0,player.yaw,0);
                player.PlaceCamera(1);
                InSequence=false;
            }
            if(!first){
                // Commit the breach before dialogue, then show the notice once the HUD returns.
                SaveEntry(storageCheckpoint);
                opening.Begin(player,ArrivalDialogue.Scene.WardenEscape);
                while(opening.BlocksInput)yield return null;
                if(ReadControls)quickSaveUntil=Time.unscaledTime+2f;
            }
        }
    }
}

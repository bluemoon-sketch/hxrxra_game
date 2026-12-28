using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class WardMonster {
        bool halfGrabUsed,forceGrab,holdingHorora;
        internal const float SlamDamage=20;

        void BeginSurgeonHold(bool forced){
            halfGrabUsed|=forced;
            forceGrab=false;
            holdingHorora=true;
            strideTravel=0;
            attacking=false;
            CancelBottle();
            surgeonChain=null;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
            StopPounding();
            Play("Idle",.18f,true);
            if(forced)SurgeonCue("Grab",contactSound);
            tour.StartCoroutine(tour.SurgeonSeize(this,forced,contactSound));
        }
        internal void FinishSurgeonHold(bool escaped){
            holdingHorora=false;
            if(!isActiveAndEnabled||HP<=0)return;
            recover=escaped?1.15f:.41f;
            cooldown=recover+.62f;
            nextCounter=Time.time+cooldown;
            Play(escaped?"HitHeavy":"Idle",.09f,true);
        }
        internal void SurgeonCue(string name,AudioClip fallback=null){
            var clip=Resources.Load<AudioClip>("WardAudio/Surgeon"+name);
            fading=false;
            throat.volume=.7f;
            if(clip||fallback)throat.PlayOneShot(clip?clip:fallback,.95f);
        }
        internal void PullClose(Vector3 target){
            var d=Flat(target-transform.position);
            Turn(d,.15f);
            var before=transform.position;
            if(d.magnitude>1.16f)MoveInTheatre(d.normalized*Mathf.Min(d.magnitude-1.16f,Time.deltaTime*5));
            Stride(Flat(transform.position-before).magnitude,Time.deltaTime);
        }
        internal void SettleHoldFeet(){
            if(surgeonStride!=null)surgeonStride.enabled=false;
        }
    }

    public sealed partial class HospitalTour {
        SurgeonHold surgeonHold;
        bool surgeonSeizing;
        sealed class SurgeonHold {
            internal const float Emerge=1.05f,Flare=1.96f,Contact=2.65f,Prompt=3f,Ready=.32f;
            internal readonly Transform enemy,face,hand,shoulder,pelvis;
            internal readonly HororaTumble.Limb arm,leftLeg,rightLeg;
            internal readonly Transform scissors;
            internal readonly Vector3 leftTile,rightTile;
            internal readonly HororaTumble rig;
            internal readonly bool special;
            internal readonly string keys;
            internal float time,progress,flash,release=-1,slam,bite,gape,push,drop,drain,shock;
            internal int hits;
            internal bool failed,show;
            internal SurgeonSucker sucker;
            internal SurgeonHold(WardMonster monster,HororaPlayer p,bool forced){
                enemy=monster.transform;
                pelvis=enemy.Find("Hip");
                HororaTumble.Limb Plant(string name,out Vector3 tile){
                    var top=pelvis.Find(name);
                    var knee=top.Find(name+"Mid");
                    var foot=knee.Find(name+"Tip");
                    tile=enemy.InverseTransformPoint(foot.position);
                    return new HororaTumble.Limb(top,knee,foot);
                }
                leftLeg=Plant("LegL0",out leftTile);
                rightLeg=Plant("LegR0",out rightTile);
                scissors=pelvis.Find("Chest/ArmL");
                face=enemy.Find("Hip/Chest/Neck/Head");
                var upper=enemy.Find("Hip/Chest/AuxL");
                var elbow=upper.Find("AuxLMid");
                hand=elbow.Find("AuxLTip");
                arm=new HororaTumble.Limb(upper,elbow,hand);
                shoulder=p.visual.GetComponentsInChildren<Transform>().First(b=>b.name=="UpperArm.R");
                rig=new HororaTumble(p,true);
                special=forced;
                if(!forced)return;
                var a="ADWSA".ToCharArray();
                for(int i=3;i>0;i--){
                    int j=Random.Range(0,i+1);
                    (a[i],a[j])=(a[j],a[i]);
                }
                a[4]=a[Random.Range(0,3)];
                keys=new string(a);
                sucker=new SurgeonSucker(face);
            }
            internal void Beat(char input){
                if(failed||hits==5)return;
                float error=progress-(.14f+.18f*hits);
                if(input=='\0'&&error<=.053f)return;
                failed=Mathf.Abs(error)>.053f||input!=keys[hits];
                if(!failed)hits++;
                flash=1;
            }
        }

        char SurgeonKey(){
            var k=Keyboard.current;
            if(!ReadControls||k==null||Time.deltaTime<=0)return '\0';
            char result='\0';
            void Check(bool down,char key){
                if(down)result=result=='\0'?key:'!';
            }
            Check(k.aKey.wasPressedThisFrame||k.leftArrowKey.wasPressedThisFrame,'A');
            Check(k.dKey.wasPressedThisFrame||k.rightArrowKey.wasPressedThisFrame,'D');
            Check(k.wKey.wasPressedThisFrame||k.upArrowKey.wasPressedThisFrame,'W');
            Check(k.sKey.wasPressedThisFrame||k.downArrowKey.wasPressedThisFrame,'S');
            return result;
        }

        // Apply after animation. Keep the controller on the tiles for wall checks and launch.
        void PoseSurgeonHold(){
            var h=surgeonHold;
            if(!h.enemy)return;
            float t=h.time;
            float amount=Mathf.SmoothStep(0,1,t/.28f)*(1-h.drop);
            float height=Mathf.SmoothStep(0,.51f,t/.55f)*(1-h.drop);
            float impact=h.slam;
            float effort=(1+.46f*h.flash+.75f*h.push)*amount;
            float flail=t*1.11f+.05f*Mathf.Sin(t*9);
            h.rig.Hoist(height,amount,flail);
            var victim=player.transform;
            chest.rotation=Quaternion.AngleAxis((12*Mathf.Sin(13*t)-7*h.bite-12*h.drain-9*h.shock+24*h.push)*effort,victim.right)
                *Quaternion.AngleAxis(14*Mathf.Sin(9*t)*effort,Vector3.up)*chest.rotation;
            h.scissors.rotation=Quaternion.AngleAxis(-44*amount,h.enemy.right)*h.scissors.rotation;
            if(impact>0){
                h.rig.Pose(.53f*impact,impact);
                // Bring the shoulder down over the victim, retaining a bend in the elbow.
                h.pelvis.position+=(-Vector3.up*.34f+h.enemy.forward*.19f)*impact;
                h.pelvis.rotation=Quaternion.AngleAxis(46*impact,h.enemy.right)*h.pelvis.rotation;
                h.leftLeg.Reach(h.enemy,h.leftTile,new Vector3(-.52f,0,1),1,true);
                h.rightLeg.Reach(h.enemy,h.rightTile,new Vector3(.52f,0,1),1,true);
            }
            if(h.push>0){
                var spine=h.pelvis.Find("Chest");
                spine.rotation=Quaternion.AngleAxis(-23*h.push*amount,h.enemy.right)*spine.rotation;
            }
            var armPoint=h.shoulder.position-h.enemy.forward*.142f-h.enemy.right*.086f+Vector3.up*.022f;
            h.arm.Reach(h.enemy,h.enemy.InverseTransformPoint(armPoint),new Vector3(-1,-.55f,-.12f),amount);
            var palm=Quaternion.LookRotation(h.enemy.right,h.enemy.forward-Vector3.up*(.12f+.85f*impact));
            var rest=Quaternion.LookRotation(new Vector3(.93f,.04f,.26f),new Vector3(-.12f,-.95f,.30f));
            h.hand.rotation=Quaternion.Slerp(h.hand.rotation,palm*Quaternion.Inverse(rest),amount);
            h.rig.PushGrip(h.hand.position,amount*(1-impact),t,h.push,h.flash);
            h.face.rotation=Quaternion.AngleAxis(-9*h.push+4*h.bite+3*h.drain-6*h.gape+2*Mathf.Sin(t*5),h.enemy.right)*h.face.rotation;
            if(h.sucker!=null){
                var neck=Vector3.Lerp(chest.position,head.position,.82f)-h.enemy.forward*.081f+h.enemy.right*.07f;
                float extension=Mathf.SmoothStep(0,1,Mathf.InverseLerp(SurgeonHold.Emerge,SurgeonHold.Flare,t));
                h.sucker.Pose(neck,player.view.transform.position,t,extension,h.gape,h.bite,Mathf.Max(h.push,h.drop));
            }
        }

        internal IEnumerator SurgeonSeize(WardMonster doctor,bool special,AudioClip sound){
            InSequence=surgeonSeizing=true;
            player.PrepareForBite();
            bool torch=player.TorchEquipped,lit=player.lightOn;
            player.SetRoomTorch(false);
            var victim=player.transform;
            var enemy=doctor.transform;
            var view=player.view.transform;
            var start=victim.rotation;
            var light=new GameObject("Surgical fill").AddComponent<Light>();
            light.color=new Color(.76f,.84f,1);light.range=3.5f;light.intensity=3.6f;
            bool escaped=false;
            bool Active()=>doctor&&doctor.isActiveAndEnabled&&doctor.HP>0&&!ending;
            float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float Room(Vector3 point,Vector3 dir,float max)=>Physics.SphereCast(point,.13f,dir,out var hit,max,1,QueryTriggerInteraction.Ignore)?
                Mathf.Max(.16f,hit.distance-.05f):max;
            SurgeonHold h=null;
            try{
                h=surgeonHold=new SurgeonHold(doctor,player,special);
                var ahead=Vector3.ProjectOnPlane(victim.position-enemy.position,Vector3.up).normalized;
                if(ahead.sqrMagnitude<.1f)ahead=enemy.forward;
                var side=Vector3.Cross(ahead,Vector3.up);
                var focus=victim.position+Vector3.up*1.54f-ahead*.2f;
                if(Room(focus,-side,2)>Room(focus,side,2)+.2f)side=-side;
                void CameraAt(Vector3 center,float range,float shake,float tilt){
                    var axis=(side+ahead*.20f+Vector3.up*.16f).normalized;
                    view.position=center+axis*Room(center,axis,range);
                    view.LookAt(center+Vector3.up*shake);
                    view.Rotate(0,0,tilt);
                    light.transform.position=Vector3.Lerp(view.position,center,.33f)+Vector3.up*.38f;
                }
                var facing=Quaternion.LookRotation(-ahead);
                bool bitten=false;
                int slams=0;
                for(;Active();h.time+=Time.deltaTime){
                    float t=h.time;
                    float dt=Time.deltaTime;
                    h.flash=Mathf.Max(0,h.flash-dt*3.6f);
                    if(t<.52f){
                        doctor.PullClose(victim.position);
                        victim.rotation=Quaternion.Slerp(start,facing,Ease(t,0,.23f));
                        var desired=enemy.position+ahead*1.11f-enemy.right*.09f;
                        player.SlideAfterThrow(Vector3.ClampMagnitude(Vector3.ProjectOnPlane(desired-victim.position,Vector3.up),dt*3.7f));
                    }else if(t-dt<.52f)doctor.SettleHoldFeet();
                    if(special){
                        // Show the struggling victim and the open sucker before it latches.
                        // Contact alone deals no damage. Stay attached through all five beats.
                        float latch=SurgeonHold.Contact;
                        h.gape=Ease(t,SurgeonHold.Flare,2.21f)*(1-Ease(t,latch-.21f,latch));
                        h.bite=Ease(t,latch-.24f,latch);
                        h.shock=Ease(t,latch-.06f,latch)*(1-Ease(t,latch,latch+.22f));
                        if(t>=SurgeonHold.Prompt&&h.release<0){
                            h.show=true;
                            float rhythmTime=t-SurgeonHold.Prompt-SurgeonHold.Ready;
                            h.progress=Mathf.Clamp01(rhythmTime/3f);
                            if(rhythmTime>=0)h.Beat(SurgeonKey());
                            if(h.failed||h.hits==5){escaped=!h.failed;h.release=t;}
                        }
                        if(h.release>=0){
                            float end=t-h.release;
                            h.show=end<.29f;
                            if(escaped){
                                h.push=Ease(end,.05f,.31f);
                                h.bite=1-Ease(end,.055f,.21f);
                                h.drop=Ease(end,.24f,.56f);
                                if(end>=.29f)break;
                            }else{
                                h.drain=Ease(end,0,.23f)*(1-Ease(end,.53f,.76f));
                                h.bite=1-Ease(end,.53f,.76f);
                                h.shock=h.drain;
                                if(end>=.23f&&!bitten){
                                    bitten=true;
                                    doctor.SurgeonBurst(Vector3.Lerp(chest.position,head.position,.82f)-ahead*.08f,.31f);
                                    EnsureBiteInk();bloodAt=Time.time;
                                    player.WardDamage(Resources.Load<AudioClip>("WardAudio/SurgeonDrain")??sound,30);
                                    player.Struggle();
                                }
                                if(end>=.79f)break;
                            }
                        }
                    }else{
                        // A second lift separates the two impacts before the throw.
                        float cycle=t<1.30f?t:t-.81f;
                        h.slam=Ease(cycle,.57f,.85f)*(1-Ease(cycle,.94f,1.29f));
                        if(slams<2&&t>=.85f+slams*.81f){
                            ++slams;h.flash=1;
                            doctor.SurgeonSlamFX(victim.position);
                            player.WardDamage(sound,WardMonster.SlamDamage/3);
                        }
                        if(t>=2.10f)break;
                    }
                    float low=h.slam;
                    var aim=Vector3.Lerp(h.face.position,head.position,.55f)-Vector3.up*.06f;
                    aim=Vector3.Lerp(aim,victim.position+Vector3.up*.67f,low);
                    float wide=special?1-Ease(t,.94f,SurgeonHold.Flare):1-Ease(t,.39f,.92f);
                    aim-=Vector3.up*(.42f*wide+(special?0:.28f));
                    CameraAt(aim,(special?1.41f:2.53f)+.34f*low+1.24f*wide,
                        .046f*h.flash*Mathf.Sin(76*t)+.034f*h.shock*Mathf.Sin(82*t),3*h.flash-5*low);
                    yield return null;
                }
                if(!Active())yield break;
                h.show=false;
                var path=player.ThrowPath(ahead);
                if(escaped)path=Vector3.ClampMagnitude(path,.94f);
                float previous=0;
                bool landed=false;
                player.Animate("Idle",.08f);
                for(float r=0;r<(escaped?.66f:2.22f)&&Active();r+=Time.deltaTime){
                    h.time+=Time.deltaTime;
                    h.drop=escaped?Ease(r+.05f,0,.31f):Ease(r,0,.19f);
                    float f=Mathf.Clamp01(r/(escaped?.36f:.58f));
                    float travel=f*(1.37f-.37f*f);
                    player.SlideAfterThrow(path*(travel-previous));previous=travel;
                    if(!escaped&&r>=.18f){
                        surgeonHold=null;
                        tumble=h.rig;
                        tumbleTime=r<.48f?r:.48f+(r-.48f)*1.54f;
                        if(!landed&&r>=.46f){
                            landed=true;
                            doctor.SurgeonSlamFX(victim.position);
                            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.88f);
                            if(!special)player.WardDamage(sound,WardMonster.SlamDamage/3);
                        }
                    }
                    float fall=escaped?0:Ease(r,0,.49f)*(1-Ease(r,1.37f,2.08f));
                    var aim=victim.position+Vector3.up*(1.51f-.59f*fall-.44f*Ease(r,0,.38f));
                    CameraAt(aim,Mathf.Lerp(1.5f,2.62f,Ease(r,0,.37f)),0,5*fall);
                    if(player.hp<=0&&landed&&r>.71f)break;
                    yield return null;
                }
            }finally{
                h?.sucker?.Dispose();
                surgeonHold=null;tumble=null;
                Destroy(light.gameObject);
                if(doctor)doctor.FinishSurgeonHold(escaped);
                player.SetRoomTorch(torch);
                player.lightOn=lit;
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                surgeonSeizing=false;
                InSequence=false;
                player.Animate("Idle",.1f);
                player.PlaceCamera(1);
            }
        }
    }
}

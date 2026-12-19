using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string gripKey=checkpoint+".corridorGrip";
        const int gripTaps=GripGauge.RequiredClicks;
        Transform grabBed;
        CorridorPatients corridorPatients;
        bool escapedGrip,gripped,showGripGauge;
        int gripClicks;
        float gripTime,gripPull,gripReach,gripPose;
        AudioClip gripGrab,gripLoop,gripTug,gripRelease;

        void PrepareCorridor(){
            var beds=CorridorBeds.Place(floors[1].transform);
            grabBed=beds[0];
            corridorPatients=new CorridorPatients(beds,upperActors);
            // The oxygen patient is lying in bed for this encounter.
            foreach(var actor in upperActors)
                if(actor.upperKind==UpperKind.Oxygen)actor.gameObject.SetActive(false);
            gripGrab=Resources.Load<AudioClip>("Grip/Grab");
            gripLoop=Resources.Load<AudioClip>("Grip/Struggle");
            gripTug=Resources.Load<AudioClip>("Grip/Pull");
            gripRelease=Resources.Load<AudioClip>("Grip/Release");
        }

        void CheckGrip(){
            if(escapedGrip||!grabBed||player.hp<=0||level!=1)return;
            // Cover the entire gap between the two rails, even when sprinting or jumping.
            var local=grabBed.InverseTransformPoint(player.transform.position);
            if(local.x< -1.74f||local.x>-.48f||Mathf.Abs(local.z-.42f)>.57f)return;
            StartCoroutine(CorridorGrab());
        }

        void PoseCorridor(){
            if(!gripped){
                corridorPatients.Sample(0,0,Vector3.zero);
                return;
            }
            var body=player.transform;
            float strain=Mathf.Sin(gripTime*9.2f),shudder=Mathf.Sin(gripTime*31);
            float recoil=gripPull*gripPose;
            chest.rotation=Quaternion.AngleAxis(gripPose*(-13+5*strain)-13*recoil,body.right)
                *Quaternion.AngleAxis(gripPose*(-16+3*shudder)+12*recoil,body.up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis((23+4*strain)*gripPose,body.right)
                *Quaternion.AngleAxis(-13*gripPose,body.up)*head.rotation;

            // Drive both rigs from the actual wrist after the shoulder has twisted.
            var wrist=grabBed.TransformPoint(-.81f-.105f*gripPull+.022f*strain,.34f+.048f*strain+.061f*gripPull,.38f+.031f*shudder);
            var fingers=.5f*(index.position+little.position)-hand.position;
            var aim=Quaternion.FromToRotation(fingers,grabBed.TransformDirection(.8f,.42f,.14f))*hand.rotation;
            PoseRightArm(Vector3.Lerp(hand.position,wrist,gripPose),Quaternion.Slerp(hand.rotation,aim,gripPose),
                body.TransformDirection(.95f,-.56f,-.63f));
            AlignRightWrist(.35f,gripPose);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                finger.localRotation=Quaternion.Slerp(finger.localRotation,player.closedGrip[i],(.32f+.48f*gripPull)*gripPose);
            }
            corridorPatients.Sample(gripReach,gripPull,Vector3.Lerp(hand.position,elbow.position,.13f));
        }

        IEnumerator CorridorGrab(){
            InSequence=gripped=true;
            var body=player.transform;
            var view=player.view;
            var cam=view.transform;
            var beam=player.flashlight;
            float wide=view.fieldOfView,brightness=beam.intensity;
            var start=body.position;
            var rotation=body.rotation;
            var stand=grabBed.TransformPoint(-1.14f,0,.55f);
            stand.y=.02f;
            var facing=Quaternion.LookRotation(grabBed.right-grabBed.forward*.55f);
            var loop=grabBed.gameObject.AddGameAudio();
            loop.clip=gripLoop;
            loop.loop=true;
            loop.volume=.82f;
            float freedAt=-1;
            bool recoiling=false;
            gripClicks=0;
            gripTime=gripPull=0;
            try{
                player.Teleport(start);
                body.rotation=rotation;
                player.ShowEquipment(false);
                beam.enabled=true;
                if(gripGrab)cues.PlayOneShot(gripGrab,1);
                while(!ending&&player.hp>0){
                    float t=gripTime;
                    if(!showGripGauge&&freedAt<0&&t>=.4f){
                        showGripGauge=true;
                        player.Struggle();
                        recoiling=true;
                        if(loop.clip)loop.Play();
                    }
                    if(recoiling&&t>=1.06f){
                        player.Animate("Idle",.14f);
                        recoiling=false;
                    }
                    gripPull=Mathf.MoveTowards(gripPull,0,Time.deltaTime*5.4f);
                    if(showGripGauge&&freedAt<0&&ReadControls&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame){
                        gripPull=1;
                        gripClicks++;
                        if(gripTug)cues.PlayOneShot(gripTug,.44f);
                        if(gripClicks==gripTaps){
                            freedAt=t;
                            loop.Stop();
                            if(gripRelease)cues.PlayOneShot(gripRelease,1);
                        }
                    }
                    float release=freedAt<0?0:t-freedAt;
                    if(release>=.92f)break;
                    if(release>.16f)showGripGauge=false;
                    gripReach=Phase(t,.035f,.4f)*(1-Phase(release,.08f,.63f));
                    gripPose=Phase(t,.12f,.44f)*(1-Phase(release,.05f,.55f));
                    float shock=Phase(t,.35f,.42f)*(1-Phase(t,.42f,.74f));
                    float retreat=Phase(release,.08f,.52f);
                    var offset=grabBed.right*(.09f*shock-.065f*gripPull-.11f*retreat);
                    body.SetPositionAndRotation(Vector3.Lerp(start,stand,Phase(t,0,.36f))+offset,
                        Quaternion.Slerp(rotation,facing,Phase(t,0,.45f)));

                    float focus=Phase(t,.05f,.53f)*(1-Phase(release,.13f,.86f));
                    var target=Vector3.Lerp(stand+Vector3.up*1.22f,corridorPatients.Face,.45f);
                    var lens=grabBed.TransformPoint(-1.19f,1.24f,-1.38f+.45f*focus);
                    float shake=(shock+.23f*gripPull)*Mathf.Sin(t*73);
                    lens.y+=.035f*shake;
                    cam.SetPositionAndRotation(lens,Quaternion.LookRotation(target-lens)*Quaternion.Euler(0,0,2.3f*shake));
                    view.fieldOfView=54-14*focus;
                    beam.transform.SetPositionAndRotation(lens,cam.rotation);
                    beam.intensity=brightness*.52f;
                    yield return null;
                    gripTime+=Time.deltaTime;
                }
                if(freedAt>=0&&!ending&&player.hp>0){
                    escapedGrip=true;
                    if(ReadControls){PlayerPrefs.SetInt(gripKey,1);PlayerPrefs.Save();}
                }
            }finally{
                loop.Stop();
                Destroy(loop);
                gripped=showGripGauge=false;
                gripReach=gripPose=gripPull=0;
                view.fieldOfView=wide;
                beam.intensity=brightness;
                beam.enabled=player.lightOn;
                player.ShowEquipment(true);
                if(!ending&&player.hp>0){
                    player.Teleport(stand);
                    player.yaw=Quaternion.LookRotation(-grabBed.forward).eulerAngles.y;
                    player.pitch=9;
                    body.rotation=Quaternion.Euler(0,player.yaw,0);
                    player.PlaceCamera(1);
                }
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }
    }
}

using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        AudioSource sobs;
        Texture2D sujinYelp;
        HororaTumble tumble;
        float tumbleTime;

        static readonly Vector3 sujinSpot=new(-13.72f,.02f,6.53f);
        static readonly Vector3 sujinStand=new(-11.07f,.013f,7.72f);
        bool CheckSujin(bool use){
            nearPawn=false;
            if(!Entered||BlockInput)return false;
            var floor=floors[level].transform;
            var pos=floor.InverseTransformPoint(player.transform.position);
            bool inside=pos.x< -8.26f&&pos.x> -16&&pos.z>5&&pos.z<10;
            if(!inside||pawnLocation!=0){
                if(sobs){Destroy(sobs.gameObject);sobs=null;}
                return inside&&TryPawn(pos,use);
            }
            if(!sobs){
                var ghost=Instantiate(Resources.Load<GameObject>("WashroomSujin"),floor,false);
                ghost.transform.localPosition=sujinSpot;
                ghost.transform.localRotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(sujinSpot-sujinStand,Vector3.up));
                sobs=ghost.AddComponent<AudioSource>();
                sobs.playOnAwake=false;
                sobs.clip=Resources.Load<AudioClip>("Foley/SujinSobs");
                sobs.loop=true;
                sobs.minDistance=3;
                sobs.spatialBlend=.58f;
                if(sobs.clip)sobs.Play();
            }
            // Past the end of the privacy partition, regardless of camera direction.
            if(pos.x> -10.38f||player.Busy)return false;
            StartCoroutine(SujinEncounter());
            return true;
        }

        IEnumerator SujinEncounter(){
            InSequence=true;
            var view=player.view;
            var cam=view.transform;
            var actor=sobs.transform;
            var body=player.transform;
            var beam=player.flashlight;
            float wide=view.fieldOfView,brightness=beam.intensity;
            var start=body.position;
            var startRotation=body.rotation;
            var floor=floors[level].transform;
            var stand=floor.TransformPoint(sujinStand);
            var spot=actor.position;
            var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(spot-stand,Vector3.up));
            var toPlayer=facing*Vector3.back;
            Vector3 Point(float x,float y,float z)=>floor.TransformPoint(x,y,z);
            float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            void Shot(Vector3 eye,Vector3 look,float fov,float tilt=0){
                cam.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye)*Quaternion.Euler(0,0,tilt));
                view.fieldOfView=fov;
            }
            void Sound(string clip){
                var audio=Resources.Load<AudioClip>("Foley/"+clip);
                if(audio)cues.PlayOneShot(audio);
            }
            try{
                player.SetCrouch(false);
                player.ShowEquipment(false);
                player.SetPlayerVisible(true);
                var eye=Point(-10.32f,1.51f,7.11f);
                var focus=Point(-13.72f,1.27f,7.33f);
                var stride=Vector3.ProjectOnPlane(stand-start,Vector3.up);
                var walk=stride.sqrMagnitude>.001f?Quaternion.LookRotation(stride):facing;
                float duration=Mathf.Clamp(Vector3.Distance(stand,start)/1.47f,.48f,1.65f);
                player.UpdateGait(Vector3.Distance(stand,start)/duration,false);
                for(float t=0;t<duration;t+=Time.deltaTime){
                    float u=t/duration;
                    body.position=Vector3.Lerp(start,stand,u);
                    body.rotation=Quaternion.Slerp(Quaternion.Slerp(startRotation,walk,Ease(u,0,.3f)),facing,Ease(u,.52f,1));
                    Shot(eye,focus,65-11*Ease(u,0,1));
                    beam.transform.SetPositionAndRotation(body.position+Vector3.up*1.21f,facing);
                    yield return null;
                }
                player.Teleport(stand);
                player.yaw=facing.eulerAngles.y;
                body.rotation=facing;
                player.Animate("Idle",.12f);
                opening.Begin(player,ArrivalDialogue.Scene.Sujin);
                for(float t=0;opening.Active;t+=Time.deltaTime){
                    float push=Ease(t,0,5);
                    Shot(eye+Vector3.left*(.06f*push),focus,54-3*push);
                    yield return null;
                }

                // Freeze the hover so the shoulders stay still through the first head turn.
                var anim=actor.GetComponent<Animation>();
                anim.Stop();
                anim.clip.SampleAnimation(actor.gameObject,0);
                beam.intensity=brightness*.33f;
                var bones=actor.GetComponentsInChildren<Transform>();
                Transform Bone(string name)=>bones.First(b=>b.name==name);
                var neck=Bone("Neck");
                var skull=Bone("Head");
                var neckRest=neck.localRotation;
                var headRest=skull.localRotation;
                var left=Bone("LeftEye");
                var right=Bone("RightEye");
                var shoulders=new[]{Bone("LeftUpperArm"),Bone("RightUpperArm")};
                var wrists=new[]{Bone("LeftHand"),Bone("RightHand")};
                var rest=shoulders.Select(b=>b.localRotation).ToArray();
                Vector3 Eyes()=>(left.position+right.position)*.5f;
                void Twist(float angle,float tilt){
                    neck.localRotation=neckRest;
                    skull.localRotation=headRest;
                    neck.rotation=Quaternion.AngleAxis(angle*.26f,Vector3.up)*neck.rotation;
                    skull.rotation=Quaternion.AngleAxis(tilt,toPlayer)*Quaternion.AngleAxis(angle*.74f,Vector3.up)*skull.rotation;
                }
                player.SetPlayerVisible(false);
                bool snapped=false;
                for(float t=0;t<2.07f;t+=Time.deltaTime){
                    float push=Ease(t,0,1.89f);
                    sobs.volume=1-Ease(t,0,.36f);
                    if(!snapped&&t>=1.05f){snapped=true;Sound("SujinNeck");}
                    float turn=61*Ease(t,.34f,.96f)+130*Ease(t,1.05f,1.26f)-6*Ease(t,1.26f,1.48f);
                    Twist(turn,14*Ease(t,1.36f,1.93f));
                    Shot(spot+toPlayer*(1.7f-.54f*push)+Vector3.up*1.58f,
                        skull.position+Vector3.up*Mathf.Lerp(-.11f,.055f,push),39-9*push,-3*push);
                    yield return null;
                }
                sobs.Stop();
                sujinYelp=Resources.Load<Texture2D>("HororaArarak");
                player.SetPlayerVisible(true);
                for(float t=0;t<.84f;t+=Time.deltaTime){
                    flinch=Ease(t,0,.115f)*(1-.62f*Ease(t,.26f,.84f));
                    yelpScale=Ease(t,0,.08f)*(1+.15f*Mathf.Sin(Mathf.PI*Ease(t,0,.2f)))*(1-Ease(t,.70f,.84f));
                    Shot(Point(-10.27f,1.38f,6.98f),Point(-12.52f,1.29f,7.64f),62+4*flinch);
                    yield return null;
                }

                yelpScale=flinch=0;
                player.SetPlayerVisible(false);
                var lens=spot+toPlayer*1.94f+Vector3.up*1.54f;
                // Let the torso catch up to the head, keeping her gaze on Horora.
                for(float t=0;t<.93f;t+=Time.deltaTime){
                    float turn=45*Ease(t,.04f,.35f)+135*Ease(t,.33f,.70f);
                    actor.rotation=Quaternion.AngleAxis(turn,Vector3.up)*facing;
                    Twist(185-turn,14-11*Ease(t,.43f,.83f));
                    Shot(lens,spot+Vector3.up*1.36f,46+5*Ease(t,.16f,.77f));
                    yield return null;
                }
                actor.rotation=Quaternion.LookRotation(toPlayer);
                Sound("SujinScream");
                for(float t=0;t<.67f;t+=Time.deltaTime){
                    float rush=Ease(t,0,.34f),hit=Ease(t,.20f,.35f);
                    Twist(5,-6+9*(1-rush));
                    actor.position=spot+toPlayer*(1.51f*rush)+Vector3.up*(.086f*Mathf.Sin(rush*Mathf.PI)-.185f*rush);
                    for(int i=0;i<2;i++){
                        var upper=shoulders[i];
                        upper.localRotation=rest[i];
                        var reach=toPlayer+Vector3.up*.23f+actor.right*(i==0?-.28f:.28f);
                        var lift=Quaternion.FromToRotation(wrists[i].position-upper.position,reach);
                        upper.rotation=Quaternion.Slerp(Quaternion.identity,lift,Ease(t,0,.28f))*upper.rotation;
                    }
                    float shake=(.15f+.85f*hit)*Mathf.Exp(-6*Mathf.Max(0,t-.43f));
                    var offset=new Vector3(Mathf.Sin(78*t),Mathf.Sin(101*t),Mathf.Cos(51*t))*(.021f*shake);
                    Shot(lens+offset,Vector3.Lerp(spot+Vector3.up*1.36f,Eyes()-Vector3.up*.026f,rush),
                        51+10*rush,shake*6*Mathf.Sin(73*t));
                    yield return null;
                }
                actor.gameObject.SetActive(false);
                player.SetPlayerVisible(true);
                tumble=new HororaTumble(player);
                bool landed=false;
                for(float t=0;t<3.17f;t+=Time.deltaTime){
                    tumbleTime=t;
                    if(!landed&&t>=.44f){landed=true;Sound("HororaTumble");}
                    float jolt=Mathf.Exp(-10*Mathf.Max(0,t-.44f))*Mathf.Sin(61*Mathf.Max(0,t-.44f));
                    float low=Ease(t,.02f,.55f)*(1-Ease(t,1.86f,2.99f));
                    var at=stand+Vector3.up*(.86f-.45f*low)+toPlayer*(.29f*low);
                    Shot(Point(-10.51f,1.61f-.26f*low+.044f*jolt,9.68f),at,54-8*low,4*low+3*jolt);
                    beam.intensity=brightness*(.7f-.46f*low);
                    beam.transform.position=cam.position;
                    beam.transform.LookAt(at);
                    yield return null;
                }
                tumble=null;
                SavePawn(level+1);
                var drop=pawnDrop.transform.position;
                beam.intensity=brightness*.31f;
                for(float t=0;t<.88f;t+=Time.deltaTime){
                    Shot(drop+new Vector3(.41f,.39f+.18f*t,-.17f),drop,38+7*t);
                    beam.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    yield return null;
                }
            }finally{
                tumble=null;
                sujinYelp=null;
                yelpScale=flinch=0;
                if(sobs)Destroy(sobs.gameObject);
                sobs=null;
                player.Teleport(stand);
                player.yaw=-146;
                player.pitch=49;
                body.rotation=facing;
                player.ShowEquipment(true);
                beam.intensity=brightness;
                beam.enabled=player.lightOn;
                view.fieldOfView=wide;
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }
    }
}

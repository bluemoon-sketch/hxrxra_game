using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Zero means unseen. Other values identify one of two panes on a specific floor.
        int markedPane;
        void SetMarkedPane(int id){
            markedPane=id;
            for(int i=0;i<floors.Length;i++){
                var mirror=floors[i].GetComponent<WashroomMirror>();
                if(mirror)mirror.bloodX=id>0&&(id-1)/2==i?WashroomMirror.PaneX((id-1)%2):0;
            }
        }

        bool CheckMensMirror(){
            if(markedPane!=0||!Entered||BlockInput||player.Busy)return false;
            // Men's wash aisle, from the waste bin to the urinals. The stall doors are at z=2.643.
            var pos=floors[level].transform.InverseTransformPoint(player.transform.position);
            if(pos.x< -15.55f||pos.x> -11.95f||pos.z<.76f||pos.z>2.64f)return false;
            int pane=pos.x< -14.28f?0:1;
            StartCoroutine(MirrorEncounter(floors[level].GetComponent<WashroomMirror>(),pane));
            return true;
        }

        IEnumerator MirrorEncounter(WashroomMirror mirror,int pane){
            var view=player.view;
            var cam=view.transform;
            var body=player.transform;
            var motor=player.GetComponent<CharacterController>();
            var beam=player.flashlight;
            var origin=body.position;
            var rotation=body.rotation;
            var startEye=cam.position;
            var startLook=cam.rotation;
            float wide=view.fieldOfView,brightness=beam.intensity;
            var clear=view.clearFlags;
            var background=view.backgroundColor;
            var mask=view.cullingMask;
            var facing=Quaternion.Euler(0,180,0);
            var stand=new Vector3(WashroomMirror.PaneX(pane),origin.y,1.32f);
            var sound=gameObject.AddGameAudio();
            sound.playOnAwake=false;
            sound.spatialBlend=0;
            var focus=Resources.Load<AudioClip>("MirrorAudio/Focus");
            var laugh=Resources.Load<AudioClip>("MirrorAudio/Grin");
            var cut=Resources.Load<AudioClip>("MirrorAudio/Cut");
            var reveal=Resources.Load<AudioClip>("MirrorAudio/Reveal");
            void Play(AudioClip clip){if(clip)sound.PlayOneShot(clip);}
            float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            if(!player.TorchEquipped)player.Equip(0);
            player.SetCrouch(false);
            player.lightOn=beam.enabled=true;
            player.ShowEquipment(false);
            InSequence=true;
            try{
                var skin=player.visual.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name=="Twins_Body");
                mirror.PrepareFace(head,skin);
                Play(focus);
                float distance=Vector3.Distance(origin,stand);
                float walk=Mathf.Clamp(distance/1.55f,.36f,1.28f);
                var approach=distance>.65f?Quaternion.LookRotation(stand-origin):facing;
                player.UpdateGait(distance/walk,false);
                bool settled=false,laughing=false;
                for(float t=0;t<4.8f;t+=Time.deltaTime){
                    if(!settled){
                        float step=Ease(t,0,walk);
                        motor.Move(Vector3.Lerp(origin,stand,step)-body.position);
                        var travel=Quaternion.Slerp(rotation,approach,Ease(t,0,.3f));
                        body.rotation=Quaternion.Slerp(travel,facing,Ease(t,walk*.48f,walk));
                        if(t>=walk){
                            settled=true;
                            player.UpdateGait(0,false);
                        }
                    }
                    float push=Ease(t,.12f,1.55f);
                    float creep=Ease(t,1.45f,4.8f);
                    // Wait until the camera has turned away from the stalls to crop the reflection.
                    mirror.closeUp=t>1.08f;
                    mirror.grin=Ease(t,1.4f,3.05f);
                    mirror.tears=Ease(t,2.86f,4.64f);
                    if(!laughing&&t>=1.4f){Play(laugh);laughing=true;}
                    var eye=new Vector3(stand.x,1.46f,1.035f-.095f*creep);
                    cam.position=Vector3.Lerp(startEye,eye,push);
                    var look=Quaternion.LookRotation(new Vector3(stand.x,1.435f,-.6f)-cam.position);
                    cam.rotation=Quaternion.Slerp(startLook,look,Ease(t,0,.94f));
                    view.fieldOfView=Mathf.Lerp(wide,22,push)-8.5f*creep;
                    player.MirrorFade(Ease(t,.23f,.72f));
                    beam.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    beam.intensity=brightness*(1-.55f*creep);
                    yield return null;
                }

                sound.Stop();
                Play(cut);
                player.lightOn=beam.enabled=false;
                view.clearFlags=CameraClearFlags.SolidColor;
                view.backgroundColor=Color.black;
                view.cullingMask=0;
                mirror.EndCloseUp();
                yield return new WaitForSeconds(1.3f);

                // Restore the live reflection before the first illuminated frame.
                SetMarkedPane(1+level*2+pane);
                PlayerPrefs.SetInt(mirrorKey,markedPane);
                PlayerPrefs.Save();
                view.clearFlags=clear;
                view.backgroundColor=background;
                view.cullingMask=mask;
                player.yaw=180;player.pitch=-2;
                player.PlaceCamera(1);
                var endEye=cam.position;
                var endLook=cam.rotation;
                var endFade=player.CameraFade;
                // Let the recorded tail fade after the camera returns to gameplay.
                if(reveal)cues.PlayOneShot(reveal);
                player.lightOn=beam.enabled=true;
                for(float t=0;t<3.12f;t+=Time.deltaTime){
                    float back=Ease(t,1.98f,3.12f);
                    var eye=new Vector3(stand.x,1.58f,1.18f+.20f*Ease(t,0,2));
                    var look=Quaternion.LookRotation(new Vector3(stand.x,1.68f,WashroomMirror.Surface)-eye);
                    cam.position=Vector3.Lerp(eye,endEye,back);
                    cam.rotation=Quaternion.Slerp(look,endLook,back);
                    view.fieldOfView=Mathf.Lerp(56,wide,back);
                    player.MirrorFade(Mathf.Lerp(1,endFade,Ease(t,2.46f,3.12f)));
                    beam.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    beam.intensity=brightness*(1+.45f*Mathf.Exp(-9*t));
                    yield return null;
                }
            }finally{
                mirror.EndCloseUp();
                Destroy(sound);
                view.clearFlags=clear;
                view.backgroundColor=background;
                view.cullingMask=mask;
                view.fieldOfView=wide;
                beam.intensity=brightness;
                player.lightOn=beam.enabled=true;
                player.ShowEquipment(true);
                player.PlaceCamera(1);
                InSequence=false;
            }
        }
    }

    public partial class HororaPlayer {
        internal void MirrorFade(float value){
            // The dither follows only the gameplay camera, leaving the reflection intact.
            if(value>=1)view.cullingMask&=~PlayerMask;
            else view.cullingMask|=PlayerMask;
            SetCameraFade(value);
        }
    }
}

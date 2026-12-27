using System.Collections;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        BedPatient patientActor;
        BreachedDoor wreck;
        Texture2D patientWhisper;
        float whisper;
        AudioSource patientSound;
        static readonly (float time,string name,string fallback,float gain)[] escapeSounds={
            (.33f,"Moan","WardAudio/WardPatientIdleB",.87f),
            (3.21f,"Breath","WardAudio/WardPatientIdleC",.62f),
            (4.98f,"SitUp","WardAudio/WardPatientImpact",.58f),
            (5.10f,"Scream","WardAudio/WardPatientAttackA",.9f),
            (5.10f,"Sting","WardAudio/WardPatientImpact",.72f),
            (6.01f,"Joints","WardAudio/WardPatientIdleA",.73f),
            (6.01f,"JointCracks","WardAudio/WardPatientImpact",.98f),
            (6.01f,"JointStrain","WardAudio/WardPatientIdleB",.79f),
            (8.38f,"Gasp","WardAudio/WardPatientAttackA",.71f),
            (9.52f,"Rail","Doors/LockerCloseA",.68f),
            (10.39f,"Landing","Foley/WallHitA",.74f),
            (10.86f,"Rush","WardAudio/WardPatientAttackB",.78f),
            (BedPatient.Impact,"Breach","Doors/FireCloseA",1f),
            (12.33f,"Splinters","Doors/LockerCloseB",.68f),
            (12.66f,"Retreat","WardAudio/WardPatientIdleB",.52f)
        };

        void PreparePatientEscape(){
            var floor=floors[0].transform;
            var patient=floor.GetComponentsInChildren<WardMonster>(true)
                .FirstOrDefault(m=>!m.showcase&&m.voice==WardVoice.WardPatient);
            var bed=floor.Cast<Transform>().Where(b=>b.name=="WardBed"&&b.localPosition.z>17&&b.localPosition.z<24&&b.localPosition.x< -8)
                .OrderBy(b=>Abs(b.localPosition.x-emergencyLink.transform.localPosition.x)).FirstOrDefault();
            var exit=doors.FirstOrDefault(d=>d&&d.transform.parent==floor&&
                Abs(d.transform.localPosition.x+8)<.35f&&d.transform.localPosition.z>17&&d.transform.localPosition.z<24);
            if(!patient||!bed||!exit){
                Debug.LogWarning("Emergency encounter needs a patient, a bed and a corridor door.",this);
                return;
            }
            patientActor=new BedPatient(patient,bed,exit.transform);
            wreck=new BreachedDoor(exit);
            patientWhisper=Resources.Load<Texture2D>("PatientEscape/Someone");
        }
        void DrawWhisper(){
            if(Event.current.type!=EventType.Repaint||!patientWhisper)return;
            var p=player.view.WorldToScreenPoint(head.position+Vector3.up*.27f);
            if(p.z<=0)return;
            float w=225*Min(Screen.height/720f,Screen.width/1280f)*Lerp(.94f,1,whisper);
            float h=w*patientWhisper.height/patientWhisper.width;
            // The tip is 89% across the artwork and points down and right toward Horora.
            var tint=GUI.color;
            GUI.color=new Color(1,1,1,whisper);
            GUI.DrawTexture(new Rect(Clamp(p.x-w*.98f,6,Screen.width-w-6),Max(6,Screen.height-p.y-h-12*w/225),w,h),localizedPrint.Read(patientWhisper));
            GUI.color=tint;
        }

        IEnumerator PatientEscape(){
            var view=player.view;
            var cam=view.transform;
            var lamp=player.flashlight;
            var eye=cam.position;
            var look=cam.rotation;
            float wide=view.fieldOfView,beam=lamp.intensity;
            player.UpdateGait(0,false);player.Animate("Idle",.12f);
            bool torchOn=lamp.enabled&&player.lightOn;
            patientSound=gameObject.AddGameAudio();
            patientSound.playOnAwake=false;
            var clips=escapeSounds.Select(s=>Resources.Load<AudioClip>("PatientEscape/"+s.name)??Resources.Load<AudioClip>(s.fallback)).ToArray();
            int cue=0;
            bool smashed=false;
            try{
                for(float t=0;t<15.6f;t+=Time.deltaTime){
                    float Ease(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
                    float Kick(float start,float strength){
                        float u=Max(0,t-start);
                        return strength*Exp(-u*8)*Sin(u*52);
                    }
                    while(cue<clips.Length&&t>=escapeSounds[cue].time){
                        if(clips[cue])patientSound.PlayOneShot(clips[cue],escapeSounds[cue].gain);
                        cue++;
                    }
                    if(t>=BedPatient.Impact){
                        if(!smashed){wreck.SetBroken(true);smashed=true;}
                        wreck.Pose(t-BedPatient.Impact);
                    }
                    patientActor.Pose(t,cam);
                    whisper=Ease(.6f,.88f)*(1-Ease(2.48f,2.9f));
                    float recoil=Kick(10.42f,.065f)+Kick(BedPatient.Impact,.22f);
                    float back=Ease(14.45f,15.58f);
                    Vector3 position,focus;
                    float lens;
                    if(t<3.05f){
                        float push=Ease(0,3.1f);
                        position=eye+look*new Vector3(.07f,.09f,.31f)*push;
                        focus=new Vector3(-10.6f,1.02f,21.1f);
                        lens=Lerp(wide,48,push);
                    }else if(t<8.34f){
                        // Hold on the breathing figure, then recoil as the spine snaps upright.
                        float push=Ease(3,5.04f),rise=Ease(4.98f,5.34f),drift=Ease(5.44f,8.45f);
                        position=new Vector3(-9.37f-.28f*push-.72f*drift,1.69f-.39f*push+.14f*rise,19.27f+.31f*push-.45f*rise+.43f*drift);
                        focus=new Vector3(-10.65f,1.01f+.4f*rise+.16f*drift,21.15f-.25f*rise);
                        lens=44-9*push+11*rise-15*drift;
                        // Crash in on the scream, settling back into the existing joint sequence.
                        float punch=Ease(5.08f,5.28f)*(1-Ease(5.57f,6.02f));
                        var face=patientActor.Face;
                        position=Vector3.Lerp(position,face+new Vector3(.085f,-.015f,-.87f),punch);
                        focus=Vector3.Lerp(focus,face,punch);
                        lens=Lerp(lens,31,punch);
                    }else if(t<9.5f){
                        position=new Vector3(-10.61f,1.54f,19.57f+.085f*Ease(8.34f,9.5f));
                        focus=new Vector3(-10.65f,1.63f,20.76f);
                        lens=34;
                    }else{
                        float pursuit=Ease(9.57f,12.3f);
                        position=Vector3.Lerp(new Vector3(-10.47f,1.32f,18.3f),new Vector3(-9.96f,1.39f,19.65f),pursuit);
                        focus=Vector3.Lerp(new Vector3(-10.37f,1.2f,21),new Vector3(-7.99f,1.17f,22.1f),pursuit);
                        lens=55+6*Ease(11.91f,12.11f)-13*Ease(12.4f,14.8f);
                    }
                    position+=new Vector3(recoil*.48f,.009f*Sin(t*2.6f)+recoil,-Abs(recoil));
                    var aim=Quaternion.LookRotation(focus-position)*Quaternion.Euler(0,0,recoil*17);
                    if(t>=5.1f&&t<5.85f){
                        float u=t-5.1f;
                        float shake=Ease(5.1f,5.17f)*(1-Ease(5.23f,5.85f));
                        position+=aim*new Vector3(.021f*Sin(63*u),.027f*Sin(49*u),.022f*Sin(37*u))*shake;
                        aim*=Quaternion.Euler(1.5f*Sin(54*u)*shake,1.2f*Sin(41*u)*shake,2.2f*Sin(36*u)*shake);
                    }
                    if(t<3.05f)aim=Quaternion.Slerp(look,aim,.55f*Ease(0,1.25f));
                    if(t>=3.05f&&t<14.45f)player.MirrorFade(1);
                    else if(t>=14.45f)player.MirrorFade(1-Ease(15.17f,15.52f));
                    cam.SetPositionAndRotation(Vector3.Lerp(position,eye,back),Quaternion.Slerp(aim,look,back));
                    view.fieldOfView=Lerp(lens,wide,back);
                    float flicker=t is >9.47f and <9.56f or >10.17f and <10.29f or >12.035f and <12.11f or >12.22f and <12.28f?.055f:1;
                    lamp.enabled=torchOn;
                    lamp.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    // Match the throw from the threshold. Pushing in must never flood the bed with light.
                    float distanceSq=(focus-position).sqrMagnitude;
                    float power=t<3.05f?beam:Min(beam*.45f,distanceSq*.36f);
                    lamp.intensity=Lerp(power,beam,back)*flicker;
                    yield return null;
                }
                opening.Begin(player,ArrivalDialogue.Scene.PatientReaction);
                while(opening.BlocksInput)yield return null;
                CompletePatientGimmick();
            }finally{
                if(!PatientGimmickCleared&&smashed)wreck.SetBroken(false);
                whisper=0;Destroy(patientSound);patientSound=null;
                view.fieldOfView=wide;lamp.intensity=beam;lamp.enabled=torchOn;
                player.SetPlayerVisible(true);player.PlaceCamera(1);
            }
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    internal sealed partial class CorridorPatients {
        // Sample() restores the lying pose before this offset, including on paused frames.
        internal void Convulse(int bed,float t,float weight){
            if(t<=0||t>=1.22f)return;
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float Pulse(float a,float b,float c,float d)=>weight*E(a,b)*(1-E(c,d));
            float shock=Pulse(.035f,.21f,.26f,.61f);
            float recoil=Pulse(.28f,.45f,.5f,.75f);
            float after=Pulse(.54f,.66f,.73f,1.21f);
            float shake=Sin(39*t+bed)*(.6f*shock+.86f*recoil+.36f*after);
            void Bend(Transform joint,float x,float y=0,float z=0)=>joint.localRotation*=Quaternion.Euler(x,y,z);
            void Kick(Limb leg,float amount){
                amount*=.21f;
                Bend(leg.top,-amount);
                Bend(leg.mid,amount*1.87f);
                Bend(leg.end,-amount*.8f);
            }
            switch(bed){
                case 0: // Twist toward the aisle and clutch at the rail.
                    Bend(grab.chest,17*shock+9*after,15*shock-8*recoil,5*shake);
                    Bend(grab.head,-23*shock+19*recoil,24*after+6*shake,-15*recoil);
                    Bend(grab.right.top,-14*shock-7*after,0,13*recoil);
                    Bend(grab.right.mid,-34*shock-21*after);
                    Bend(grab.right.end,28*recoil,0,-13*shake);
                    Kick(grab.legR,17*recoil);
                    break;
                case 1: // Two laboured gulps under the mask.
                    float gasp=shock+.76f*after;
                    Bend(oxygen.chest,14*gasp,5*shake);
                    Bend(oxygen.neck,-14*gasp+11*recoil,16*recoil);
                    Bend(oxygen.head,18*recoil+11*after,-24*gasp);
                    Bend(oxygen.right.end,-24*gasp);
                    Bend(oxygen.left.end,-18*recoil);
                    Kick(oxygen.legL,11*after);
                    break;
                case 2: // The arms drop a beat after the jaw jerks up.
                    Bend(jaw.chest,8*shock+9*recoil,-13*recoil,4*shake);
                    Bend(jaw.left.top,-19*shock-9*recoil,0,4*after);
                    Bend(jaw.left.end,-12*recoil);
                    Bend(jaw.right.end,-29*after);
                    Bend(jaw.head,23*recoil,21*shock+6*shake);
                    Kick(jaw.legR,21*shock+11*after);
                    break;
                case 3: // Twist against the sheets and pull the chin inward.
                    Bend(suture.chest,13*shock+6*after,-9*recoil);
                    Bend(suture.head,-20*shock+13*recoil,23*shock-24*recoil+7*shake,-14*after);
                    Bend(suture.right.top,12*recoil+6*after,0,-8*shock);
                    Bend(suture.left.end,-37*shock-16*after);
                    Kick(suture.legL,14*recoil);
                    break;
                case 4: // Arch the ribs, then scrape at the sheet.
                    Bend(ribs.chest,9*shock,-9*shock+3*shake);
                    Bend(ribs.head,16*shock-11*after,-28*recoil+4*shake);
                    Bend(ribs.left.top,-21*shock,11*recoil);
                    Bend(ribs.left.end,21*after-13*recoil);
                    Kick(ribs.legL,16*recoil+9*after);
                    break;
            }
            if(bed!=0)RestArms();
        }

        // Sample resets the whole rig each frame. Keep the wrists and ankles at the bed.
        internal void AnswerMapQuestion(Vector3 target,float t){
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float Tug(float at)=>E(at-.14f,at)*(1-E(at,at+.28f));
            float first=Tug(.43f),second=Tug(.82f),last=.65f*Tug(1.14f);
            float pull=first+second+last;
            float turn=E(.06f,.36f)*(1-E(1.45f,1.85f));
            float shake=Sin(t*35)*pull;
            var p=oxygen;
            var drape=p.tube[0].rotation;
            p.root.localPosition+=new Vector3(.023f*(second-first),.034f*pull,0);
            p.chest.localRotation*=Quaternion.Euler(21*pull,7*turn+3*shake,7*(first-second)+2*shake);
            p.legL.Fold(1-8*first-5*last,9+16*first+10*last,5,-9);
            p.legR.Fold(-3-9*second,13+18*second,1,-12);
            RestArms();
            p.left.end.localRotation*=Quaternion.Euler(-26*pull,0,8*shake);
            p.right.end.localRotation*=Quaternion.Euler(-21*pull,0,-8*shake);

            // The rig is hunched in bind pose. The eyes face about 30 degrees
            // above the hose socket, which sits under the chin.
            var face=Vector3.Slerp(p.tube[0].position-p.head.position,p.head.forward,.55f);
            var aim=Quaternion.FromToRotation(face,target-p.head.position);
            var delta=Quaternion.Slerp(Quaternion.identity,Quaternion.RotateTowards(Quaternion.identity,aim,82),turn);
            var gaze=delta*p.head.rotation;
            p.neck.rotation=Quaternion.Slerp(Quaternion.identity,delta,.38f)*p.neck.rotation;
            p.head.rotation=gaze*Quaternion.Euler(2*shake,0,3*shake);
            // Let the hose follow the mask, keeping its weight on the blanket.
            p.tube[0].rotation=drape;
        }
    }

    public sealed partial class HospitalTour {
        bool bedsSeen,showingBeds;
        int restless=-1;
        float restDelay;
        float mapReplyTime=-1;
        readonly AudioSource[] bedVoices=new AudioSource[5];
        readonly AudioClip[][] bedClips=new AudioClip[5][];
        readonly List<int> quietBeds=new List<int>(5);

        void PrepareBedVoices(Transform[] beds){
            for(int i=0;i<bedVoices.Length;i++){
                var s=bedVoices[i]=beds[i].gameObject.AddGameAudio();
                string path="Grip/Bed"+i;
                bedClips[i]=new[]{
                    Resources.Load<AudioClip>(path),
                    Resources.Load<AudioClip>(path+"B"),
                    Resources.Load<AudioClip>(path+"C")
                };
                s.playOnAwake=false;
                s.spatialBlend=1;
                s.rolloffMode=AudioRolloffMode.Linear;
                s.minDistance=1.5f;s.maxDistance=8.5f;
                s.dopplerLevel=0;
            }
        }

        // Give every patient a turn before reshuffling. The grab can end midway through a round.
        int NextBedVoice(int first){
            quietBeds.RemoveAll(index=>index<first);
            if(quietBeds.Count==0){
                for(int i=first;i<bedVoices.Length;i++)quietBeds.Add(i);
            }
            int previous=quietBeds.IndexOf(restless);
            int pick=Random.Range(0,quietBeds.Count-(previous>=0?1:0));
            if(previous>=0&&pick>=previous)pick++;
            int next=quietBeds[pick];
            quietBeds.RemoveAt(pick);
            return next;
        }

        readonly float[] bedPhases=new float[5];
        void RestlessBeds(){
            if(mapReplyTime>=0){
                corridorPatients.AnswerMapQuestion(head.position,mapReplyTime);
                return;
            }
            if(!showingBeds&&(!bedsSeen||BlockInput||ending||onTitle))return;
            corridorPatients.WatchAisle(head.position,Time.deltaTime);
            int first=oxygenReleased?2:escapedGrip?1:0;
            for(int i=first;i<bedPhases.Length;i++){
                bedPhases[i]+=Time.deltaTime;
                if(bedPhases[i]>=1.22f)
                    bedPhases[i]=-Random.Range(.4f,1.6f);
                corridorPatients.Convulse(i,bedPhases[i],.68f);
            }
            restDelay-=Time.deltaTime;
            if(restDelay>0)return;
            restless=NextBedVoice(first);
            restDelay=showingBeds?Random.Range(1.55f,2.05f):Random.Range(1.65f,3.35f);
            var voice=bedVoices[restless];
            var takes=bedClips[restless];
            int take=Random.Range(0,takes.Length);
            if(takes[take]==voice.clip)take=(take+Random.Range(1,takes.Length))%takes.Length;
            voice.clip=takes[take]?takes[take]:takes[0];
            if(!voice.clip)return;
            voice.volume=Random.Range(.69f,.79f);
            voice.pitch=Random.Range(.92f,1.07f);
            voice.Play();
        }

        // Glide along the aisle, looking down one row on the way in and the other on return.
        IEnumerator ShowLandingBeds(){
            InSequence=showingBeds=true;
            var view=player.view;
            var cam=view.transform;
            var beam=player.flashlight;
            float fov=view.fieldOfView,brightness=beam.intensity;
            bool lit=beam.enabled;
            // Finish this frame's normal camera movement without resetting the shoulder or boom.
            player.PlaceCamera(Time.deltaTime);
            var origin=cam.position;
            var rotation=cam.rotation;
            float initialFade=player.CameraFade;
            var torchOrigin=player.torchLens?player.torchLens.position:player.transform.TransformPoint(-.23f,1.35f,.4f);
            // Gameplay projects from the camera. Converge on its lit surface as the source
            // moves to the hand, keeping the target safely in front of both origins.
            var forward=cam.forward;
            float distance=Physics.Raycast(origin,forward,out var hit,beam.range,1,QueryTriggerInteraction.Ignore)
                ?Max(hit.distance,Vector3.Dot(torchOrigin-origin,forward)+.6f):6f;
            var focus=origin+forward*distance;
            var floor=floors[1].transform;
            for(int i=0;i<bedPhases.Length;i++)bedPhases[i]=Random.Range(-1.5f,1.18f);
            quietBeds.Clear();
            restDelay=Random.Range(.3f,.75f);
            const float duration=6.4f/.65f;
            try{
                beam.enabled=true;
                for(float t=0;t<duration;t+=Time.deltaTime){
                    if(ending||level!=1||player.hp<=0)yield break;
                    float u=t/duration;
                    float arc=Sin(PI*u);
                    float blend=Phase(u,0,.175f)*(1-Phase(u,.825f,1));
                    float turn=Phase(u,.315f,.55f);
                    float yaw=180+83*Phase(u,0,.19f)-165*turn+82*Phase(u,.81f,1);
                    float pitch=34+5*arc;
                    float z=41.72f-6.85f*arc*arc;
                    var lens=floor.TransformPoint(1.02f-.16f*Sin(2*PI*u),2.34f+.19f*arc,z);
                    var sweep=Quaternion.Euler(pitch,yaw,0);
                    cam.SetPositionAndRotation(Vector3.Lerp(origin,lens,blend),Quaternion.Slerp(rotation,sweep,blend));
                    view.fieldOfView=Lerp(fov,57,blend);
                    float handoff=Phase(u,0,.1f)*(1-Phase(u,.90f,1));
                    player.FadeForBedSweep(Lerp(initialFade,1,handoff));
                    // Both endpoints stay fixed as the camera travels along the beds.
                    var source=Vector3.Lerp(origin,torchOrigin,handoff);
                    var toFocus=focus-source;
                    var ray=sweep*Vector3.forward;
                    var aim=lens+ray*((lens.y-floor.position.y-1f)/-ray.y);
                    var toBed=aim-source;
                    beam.transform.SetPositionAndRotation(source,
                        Quaternion.Slerp(Quaternion.LookRotation(toFocus),Quaternion.LookRotation(toBed),blend));
                    float focusPower=lit?toFocus.sqrMagnitude/(distance*distance):0;
                    beam.intensity=brightness*Lerp(focusPower,Clamp(toBed.sqrMagnitude*.095f,.56f,2.5f),blend);
                    yield return null;
                }
                bedsSeen=true;
                if(ReadControls){progress.landingBeds=1;MarkProgressChanged();}
            }finally{
                showingBeds=false;
                view.fieldOfView=fov;
                beam.enabled=lit;beam.intensity=brightness;
                player.SetPlayerVisible(true);
                if(!ending&&player.hp>0)player.PlaceCamera(0);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
            if(progress.secondFloorMap)yield break;
            opening.Begin(player,ArrivalDialogue.Scene.LandingBeds);
            while(opening.Active)yield return null;
            if(ending||level!=1||player.hp<=0||oxygenReleased)yield break;

            // Cut to the masked patient, then push in slightly as he answers.
            InSequence=true;
            var bed=corridorPatients.OxygenBed;
            var target=corridorPatients.MaskPosition-bed.forward*.21f+Vector3.up*.04f;
            var eye=bed.TransformPoint(-1.29f,1.07f,1.34f);
            var look=Quaternion.LookRotation(target-eye);
            var voice=bedVoices[1];
            bool snarled=false;
            try{
                player.SetPlayerVisible(false);
                cam.SetPositionAndRotation(eye,look);
                beam.transform.SetPositionAndRotation(eye,look);
                beam.enabled=true;
                beam.intensity=brightness*.56f;
                for(mapReplyTime=0;mapReplyTime<1.85f;mapReplyTime+=Time.deltaTime){
                    if(ending||level!=1||player.hp<=0)yield break;
                    view.fieldOfView=Lerp(51,43,Phase(mapReplyTime,0,.65f));
                    if(!snarled&&mapReplyTime>=.27f){
                        snarled=true;
                        voice.Stop();
                        voice.volume=.93f;
                        voice.pitch=.94f;
                        voice.clip=gripSnarl?gripSnarl:bedClips[1][0];
                        if(voice.clip)voice.Play();
                    }
                    yield return null;
                }
            }finally{
                mapReplyTime=-1;
                if(snarled)voice.Stop();
                restDelay=1.5f;
                view.fieldOfView=fov;
                beam.enabled=lit;beam.intensity=brightness;
                player.SetPlayerVisible(true);
                if(!ending&&player.hp>0)player.PlaceCamera(0);
                InSequence=false;
            }
            opening.Begin(player,ArrivalDialogue.Scene.LandingReply);
        }
    }

    public partial class HororaPlayer {
        internal void FadeForBedSweep(float amount){
            if(amount>=1){
                if(!hidden)SetPlayerVisible(false);
            }else{
                if(hidden)SetPlayerVisible(true);
                SetCameraFade(amount);
            }
        }
    }
}

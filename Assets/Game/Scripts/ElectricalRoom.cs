using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Transform badgeReader,readerFace;
        HospitalDoor stairGate;
        bool nearReader,usingReader,nearPowerSwitch;
        float readerNoticeUntil;

        void PrepareElectricalRoom(){
            PreparePowerCodeNote();
            var floor=floors[0].transform;
            stairGate=doors.Single(d=>d.stair>0&&d.transform.parent==floor);
            FitMotorDoor(stairGate);
            // The solid side of the terminal faces the hall, with a separate laminated RFID face.
            badgeReader=WardProp.Place(stairGate.transform,"PowerPad",new Vector3(-1.54f,1.16f,-.127f),0,1,false,Vector3.one);
            badgeReader.localScale=new Vector3(1.55f,1.08f,1.52f);
            readerFace=PlaceSheet(stairGate.transform,"Staff reader",Resources.Load<Texture2D>("Doors/Reader"),0);
            readerFace.localRotation=Quaternion.identity;
            readerFace.localPosition=badgeReader.localPosition+new Vector3(0,.201f,-.044f);
            readerFace.localScale=new Vector3(2.86f,2.86f,4);
            PreparePowerSwitch();
            PrepareTrialSafe();
        }

        bool TryElectrical(bool use){
            if(level!=0||!Entered||BlockInput||player.Busy)return false;
            if(TryGeneratorFuse(use))return true;
            bool Facing(Transform target,float reach){
                var delta=target.position-player.transform.position;
                delta.y=0;
                return delta.z>0&&delta.sqrMagnitude<=reach*reach&&
                    Vector3.Dot(player.view.transform.forward,delta.normalized)>.24f;
            }
            if(DoorLocked(stairGate)&&Facing(badgeReader,1.58f)){
                nearReader=!use;
                if(use){
                    player.StopLocomotion();
                    readerNoticeUntil=0;
                    CollectInventory();
                    usingReader=InventoryOpen=true;
                    Resume(true);
                }
                return true;
            }
            if(!Facing(powerLever,1.55f)||player.transform.position.x>7.68f)return false;
            nearPowerSwitch=!use;
            var view=player.view.transform;
            var seam=powerLever.position+Vector3.up*.19f;
            // At arm's length the seam can fall below the lowest reachable camera angle.
            aimingFuses=fuseCount>0&&!FusesFull&&player.pitch<38f&&Vector3.Dot(seam-view.position,view.up)<0;
            if(!use)return true;
            if(aimingFuses)StartCoroutine(InspectCloseup(powerLever.position+Vector3.up*.53f,
                new Vector3(-.06f,.04f,-1.04f),InsertFuses()));
            else StartCoroutine(UseBreaker());
            return true;
        }

        void UseReader(ItemView kind){
            if(kind!=ItemView.ParkBadge){
                readerNoticeUntil=Time.time+2f;
                return;
            }
            if(!mainOn&&(knownLocks&DoorLock.Upstairs)==0){
                knownLocks|=DoorLock.Upstairs;
                if(ReadControls){PlayerPrefs.SetInt(knownLocksKey,(int)knownLocks);PlayerPrefs.Save();}
            }
            RememberTerminal(DoorLock.Upstairs);
            StartCoroutine(ReadDoctorBadge());
        }

        IEnumerator ReadDoctorBadge(){
            var offlineReaction=(releasedDoors&guardDoors)==guardDoors
                ?ArrivalDialogue.Scene.ReaderOffline
                :ArrivalDialogue.Scene.ReaderBeforeGuardKeys;
            yield return InspectCloseup(readerFace.position,new Vector3(.16f,.045f,-.51f),
                TapParkBadge(),mainOn?null:offlineReaction);
#if HORORA_DEMO
            if(mainOn)yield return FinishDemo();
#else
            if(mainOn){
                ReleaseDoor(DoorLock.Upstairs);
                if(!stairGate.Open)yield return OpenDoor(stairGate);
            }
#endif
        }

        IEnumerator TapParkBadge(){
            var card=new GameObject("Reader badge").transform;
            card.SetParent(readerFace.parent,false);
            // Keep the close-up card at 70% of the reader face, leaving the indicator visible.
            card.localScale=Vector3.one*(readerFace.localScale.x*.7f);
            var model=Instantiate(badgeModel.gameObject,card,false);
            model.GetComponent<MeshRenderer>().sharedMaterial=parkPrint;
            model.layer=11;
            for(float t=0;t<1.18f;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,Mathf.Min(t/.4f,(1.18f-t)/.32f));
                card.position=readerFace.position+Vector3.Lerp(new Vector3(.19f,-.40f,-.22f),new Vector3(.022f,-.033f,-.011f),u);
                card.rotation=Quaternion.Euler(12*(1-u),-18*(1-u),Mathf.Lerp(-25,-9,u));
                if(mainOn&&t<.4f&&t+Time.deltaTime>=.4f)cues.PlayOneShot(padClick,.58f);
                yield return null;
            }
            Destroy(card.gameObject);
        }

#if HORORA_DEMO
        // Keep the last playable checkpoint on 1F. This door goes straight to the
        // demo ending, so neither its opening nor the ascent calls SetLevel.
        IEnumerator FinishDemo(){
            InSequence=true;
            PlayerDoor=stairGate;
            var gate=stairGate.transform;
            var body=player.transform;
            var cam=player.view;
            var lamp=player.flashlight;
            player.ShowEquipment(false);
            player.SetPlayerVisible(true);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=Color.black;
            cam.fieldOfView=52;
            var start=gate.InverseTransformPoint(body.position);
            var landing=new Vector3(0,start.y,.12f);
            var walk=landing-start;
            float approach=Mathf.Max(.85f,walk.magnitude/1.32f);
            var facing=body.rotation;
            var stride=gate.rotation*Quaternion.LookRotation(walk);
            const float slide=1.1f,lead=.45f;
            doorAudio.Interior(cues,stairGate,false);
            for(float t=0;t<approach+lead;t+=Time.deltaTime){
                stairGate.Swing(t/slide,-1);
                float u=Mathf.Clamp01((t-lead)/approach);
                var pose=Quaternion.Slerp(facing,stride,Phase(t,.12f,.58f));
                body.SetPositionAndRotation(gate.TransformPoint(Vector3.Lerp(start,landing,u)),
                    Quaternion.Slerp(pose,gate.rotation,Phase(u,.55f,1)));
                if(t>=lead)player.UpdateGait(walk.magnitude/approach,false);
                cam.transform.position=gate.TransformPoint(.86f,1.61f,-3.95f+.94f*u);
                cam.transform.LookAt(gate.TransformPoint(-.41f*(1-u),1.28f,0));
                lamp.enabled=player.lightOn;
                lamp.transform.SetPositionAndRotation(body.position+Vector3.up*1.26f,body.rotation);
                yield return null;
            }
            stairGate.Swing(1,-1);
            // The rebuilt stairwell has a flat landing and the up flight is on the left.
            var foot=stairwell.TransformPoint(-.2f,body.position.y,44.8f);
            var threshold=body.position;
            float crossing=Vector3.Distance(threshold,foot)/1.32f;
            for(float t=0;t<crossing;t+=Time.deltaTime){
                float u=t/crossing;
                var at=Vector3.Lerp(threshold,foot,u);
                at.x=Mathf.SmoothStep(threshold.x,foot.x,u);
                var direction=foot-threshold;
                direction.x*=6*u*(1-u);
                body.SetPositionAndRotation(at,Quaternion.LookRotation(direction));
                cam.transform.position=gate.TransformPoint(.86f-.8f*u,1.61f+.18f*u,-3.01f+2.52f*u);
                cam.transform.LookAt(at+Vector3.up*1.28f);
                lamp.transform.SetPositionAndRotation(at+Vector3.up*1.26f,body.rotation);
                yield return null;
            }
            // Reverse to a close shot from the stairs. Lift on alternating footfalls.
            cam.fieldOfView=40;
            float beat=player.animationPlayer["Walk"].length*.5f;
            player.UpdateGait(1.125f,false);
            for(float t=0;t<beat*5;t+=Time.deltaTime){
                float steps=t/beat;
                float rise=Mathf.Floor(steps)+Mathf.SmoothStep(0,1,Mathf.Repeat(steps,1));
                var at=foot+gate.TransformVector(0,rise/6f,steps/3f);
                body.SetPositionAndRotation(at,gate.rotation);
                cam.transform.position=foot+gate.TransformVector(.37f,2.25f+.11f*steps,1.90f+.20f*steps);
                cam.transform.LookAt(at+Vector3.up*1.22f);
                lamp.transform.SetPositionAndRotation(at+Vector3.up*1.26f,gate.rotation*Quaternion.Euler(-15,0,0));
                yield return null;
            }
            PlayerDoor=null;
            ShowEnding(true);
        }
#endif

        IEnumerator InspectCloseup(Vector3 target,Vector3 offset,IEnumerator action,ArrivalDialogue.Scene? reaction=null){
            InSequence=true;
            var cam=player.view;
            var lamp=player.flashlight;
            float fov=cam.fieldOfView,beam=lamp.intensity,cone=lamp.spotAngle,inner=lamp.innerSpotAngle;
            player.SetPlayerVisible(false);
            player.ShowEquipment(false);
            var eye=target+offset;
            var rot=Quaternion.LookRotation(-offset);
            try{
                cam.transform.SetPositionAndRotation(eye,rot);
                cam.fieldOfView=55;
                lamp.transform.SetPositionAndRotation(eye,rot);
                lamp.spotAngle=76;lamp.innerSpotAngle=47;lamp.intensity=offset.sqrMagnitude*1.7f;lamp.enabled=true;
                yield return action;
                if(!reaction.HasValue)yield break;
                opening.Begin(player,reaction.Value);
                player.SetPlayerVisible(false);
                while(opening.BlocksInput)yield return null;
            }finally{
                cam.fieldOfView=fov;
                lamp.intensity=beam;lamp.spotAngle=cone;lamp.innerSpotAngle=inner;lamp.enabled=player.lightOn;
                player.SetPlayerVisible(true);player.ShowEquipment(true);player.PlaceCamera(1);
                resumeFrame=Time.frameCount;InSequence=false;
            }
        }

        IEnumerator UseBreaker(){
            bool wasOn=mainOn;
            yield return InspectCloseup(powerLever.position+Vector3.up*.37f,
                new Vector3(-.22f,.02f,-1.43f),TripBreaker(),FusesFull?null:ArrivalDialogue.Scene.FuseTrip);
            if(!wasOn&&mainOn)opening.Begin(player,ArrivalDialogue.Scene.PowerRestored);
        }

        IEnumerator TripBreaker(){
            try{
                yield return new WaitForSeconds(.26f);
                if(mainOn)yield break;
                for(float t=0;t<.33f;t+=Time.deltaTime){
                    SetPowerLever(Mathf.SmoothStep(0,1,t/.33f));
                    yield return null;
                }
                SetPowerLever(1);
                cues.PlayOneShot(Resources.Load<AudioClip>("WardAudio/Relay"),.52f);
                if(FusesFull){
                    mainOn=true;
                    if(ReadControls){SaveFuses();PlayerPrefs.Save();}
                    yield return LightFirstFloor(true);
                    yield break;
                }
                yield return new WaitForSeconds(.47f);
                for(float t=0;t<.32f;t+=Time.deltaTime){
                    float x=t/.14f;
                    SetPowerLever(x<1?1-x*x:.14f*Mathf.Abs(Mathf.Sin((x-1)*5))*Mathf.Exp(-2*(x-1)));
                    yield return null;
                }
                SetPowerLever(0);
                cues.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerReject"),.24f);
                yield return new WaitForSeconds(.36f);
            }finally{
                SetPowerLever(mainOn?1:0);
            }
        }
    }
}

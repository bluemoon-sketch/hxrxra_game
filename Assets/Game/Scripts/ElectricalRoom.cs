using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Transform badgeReader,readerFace;
        bool nearReader,usingReader,nearPowerSwitch;
        float readerNoticeUntil;

        void PrepareElectricalRoom(){
            var floor=floors[0].transform;
            var stairGate=doors.Single(d=>d.stair>0&&d.transform.parent==floor);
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
            bool Facing(Transform target,float reach){
                var delta=target.position-player.transform.position;
                delta.y=0;
                return delta.z>0&&delta.sqrMagnitude<=reach*reach&&
                    Vector3.Dot(player.view.transform.forward,delta.normalized)>.24f;
            }
            if(Facing(badgeReader,1.58f)){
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
            aimingFuses=fuseCount>0&&!FusesFull&&Vector3.Dot(seam-view.position,view.up)<0;
            if(!use)return true;
            if(aimingFuses)StartCoroutine(ElectricalCloseup(powerLever.position+Vector3.up*.53f,
                new Vector3(-.06f,.04f,-1.04f),InsertFuses()));
            else StartCoroutine(ElectricalCloseup(powerLever.position+Vector3.up*.37f,
                new Vector3(-.22f,.02f,-1.43f),TripBreaker(),FusesFull?null:ArrivalDialogue.Scene.FuseTrip));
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
            StartCoroutine(ElectricalCloseup(readerFace.position,new Vector3(.16f,.045f,-.51f),
                TapParkBadge(),mainOn?null:ArrivalDialogue.Scene.ReaderOffline));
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
                yield return null;
            }
            Destroy(card.gameObject);
            if(mainOn)ReleaseDoor(DoorLock.Upstairs);
        }

        IEnumerator ElectricalCloseup(Vector3 target,Vector3 offset,IEnumerator action,ArrivalDialogue.Scene? reaction=null){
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
                }
                yield return new WaitForSeconds(.47f);
                if(mainOn)yield break;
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

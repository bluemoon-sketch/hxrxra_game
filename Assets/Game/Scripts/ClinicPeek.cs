using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string peekKey=checkpoint+".clinicPeek";
        const float peekDistance=8.1f, retreatDistance=2.65f;
        bool peekFinished;
        Transform peekRoot,peekChest,peekHead,peekLeft,peekRight;
        float peekStarted;
        AudioClip peekSting;

        bool CheckClinicPeek(Vector3 position){
            if(level!=0||!Entered||!PharmacyBroken||peekFinished||BlockInput)return false;
            var delta=position-clinicEntrance.transform.position;
            delta.y=0;
            if(!peekRoot){
                // Approach from the lobby, outside the washrooms and the reception counter.
                if(PatientGimmickCleared||!clinicEntrance.Open||player.Busy||player.TurningBack||
                    delta.x<.1f||delta.z>0||delta.z< -7.55f||delta.x>5.9f||
                    delta.sqrMagnitude>peekDistance*peekDistance||delta.sqrMagnitude<=retreatDistance*retreatDistance)return false;
                PreparePeek();
                peekStarted=Time.time;
            }
            // The lean is part of normal exploration. Only the retreat takes the camera.
            PosePeek(Phase(Time.time-peekStarted,.12f,.94f));
            if(delta.sqrMagnitude>retreatDistance*retreatDistance)return false;
            peekFinished=true;
            PlayerPrefs.SetInt(peekKey,1);
            PlayerPrefs.Save();
            StartCoroutine(WithdrawWarden());
            return true;
        }

        // A visual double leaves both the Warden's patrol and the sleeping patient intact.
        void PreparePeek(){
            var source=floors[0].GetComponentsInChildren<WardMonster>(true)
                .Single(m=>m.voice==WardVoice.Warden&&!m.showcase);
            var skin=source.GetComponent<SkinnedMeshRenderer>();
            peekRoot=new GameObject("Clinic watcher").transform;
            peekRoot.SetParent(floors[0].transform,false);
            peekRoot.gameObject.layer=source.gameObject.layer;
            var hip=Instantiate(skin.rootBone,peekRoot,false);
            hip.name=skin.rootBone.name;
            var bones=hip.GetComponentsInChildren<Transform>().ToDictionary(b=>b.name);
            var actor=peekRoot.gameObject.AddComponent<SkinnedMeshRenderer>();
            actor.sharedMesh=skin.sharedMesh;
            actor.sharedMaterials=skin.sharedMaterials;
            actor.bones=skin.bones.Select(b=>bones[b.name]).ToArray();
            actor.rootBone=hip;
            actor.updateWhenOffscreen=true;
            source.GetComponent<Animation>().GetClip("Crouch").SampleAnimation(peekRoot.gameObject,0);
            peekChest=bones["Chest"];
            peekHead=bones["Head"];
            peekLeft=bones["ShoulderL"];
            peekRight=bones["ShoulderR"];
            bones["ElbowL"].localRotation=bones["ElbowR"].localRotation=Quaternion.Euler(-18,0,0);
            peekSting=Resources.Load<AudioClip>("Foley/ClinicRetreat");
        }

        void PosePeek(float amount){
            var jamb=clinicEntrance.hinges[1].position;
            float breath=Mathf.Sin(Time.time*2.1f);
            peekRoot.SetPositionAndRotation(jamb+new Vector3(-1.60f+.55f*amount,0,.39f+.13f*amount),
                Quaternion.Euler(0,90,0));
            peekChest.localRotation=Quaternion.Euler(27+24*amount+.8f*breath,0,22*amount);
            // Let the arms hang back inside the room as the shoulders lean through the gap.
            peekLeft.rotation=peekRoot.rotation*Quaternion.Euler(32,0,36);
            peekRight.rotation=peekRoot.rotation*Quaternion.Euler(26,0,-36);
            var gaze=player.transform.position-peekHead.position;
            float yaw=Mathf.Clamp(Mathf.Atan2(gaze.x,gaze.z)*Mathf.Rad2Deg,105,150);
            peekHead.rotation=Quaternion.Euler(8+2*breath,Mathf.Lerp(96,yaw,amount),-24*amount);
        }

        IEnumerator WithdrawWarden(){
            InSequence=true;
            var view=player.view;
            var cam=view.transform;
            float wide=view.fieldOfView;
            try{
                var door=clinicEntrance.transform.position;
                cam.position=door+new Vector3(1.48f,1.57f,-1.82f);
                cam.LookAt(door+new Vector3(-.18f,1.72f,-.32f));
                float lean=Phase(Time.time-peekStarted,.12f,.94f);
                for(float t=0;t<.42f;t+=Time.deltaTime){
                    view.fieldOfView=Mathf.Lerp(49,43,Phase(t,0,.42f));
                    PosePeek(Mathf.Lerp(lean,1,Phase(t,0,.25f)));
                    yield return null;
                }
                cues.PlayOneShot(peekSting,.48f);
                for(float t=0;t<.19f;t+=Time.deltaTime){
                    PosePeek(1-Phase(t,0,.19f));
                    yield return null;
                }
                peekRoot.gameObject.SetActive(false);
                yield return new WaitForSeconds(.18f);
            }finally{
                if(peekRoot)Destroy(peekRoot.gameObject);
                view.fieldOfView=wide;
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }

    }
}

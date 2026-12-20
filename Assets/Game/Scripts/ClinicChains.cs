using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const DoorLock chainLocks=DoorLock.MedicineChain|DoorLock.PediatricChain;
        readonly Dictionary<HospitalDoor,Transform> chains=new();

        bool Chained(HospitalDoor door)=>door&&clinicLocks.TryGetValue(door,out var locks)&&(locks&chainLocks&~releasedDoors)!=0;

        void ChainDoor(HospitalDoor door,DoorLock locks){
            clinicLocks.Add(door,locks);
            var loop=new GameObject("Handle chain").transform;
            loop.SetParent(door.transform,false);
            loop.localPosition=new Vector3(0,1.19f,-.074f);
            chains.Add(door,loop);
            var links=Instantiate(Resources.Load<GameObject>("FuseCase/ClinicChain"),loop,false);
            links.GetComponentInChildren<MeshRenderer>().sharedMaterial=Resources.Load<Material>("FuseCase/Steel");

            var lockRoot=new GameObject("Shackle").transform;
            lockRoot.SetParent(loop,false);
            lockRoot.localPosition=new Vector3(0,-.068f,-.012f);
            lockRoot.localScale=Vector3.one*.72f;
            var padlock=Instantiate(Resources.Load<GameObject>("FuseCase/FuseLock"),lockRoot,false);
            padlock.GetComponentInChildren<MeshRenderer>().sharedMaterial=Resources.Load<Material>("FuseCase/FuseLock");
        }

        IEnumerator InspectChain(HospitalDoor door){
            canOpen=false;
            var loop=chains[door];
            var chain=clinicLocks[door]&chainLocks;
            RememberLock(chain);
            var lockRoot=loop.Find("Shackle");
            var target=lockRoot.position+Vector3.down*.027f;
            var offset=new Vector3(.092f,.056f,-.455f);
            if(player.Tool!=2){
                doorAudio.Locked(cues,door);
                yield return InspectCloseup(target,offset,Rattle(),ArrivalDialogue.Scene.InspectChain);
                yield break;
            }
            // The original cutters are parented to the inactive 1F fuse cabinet.
            var tool=Instantiate(caseTool,door.transform,false);
            var jaws=tool.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var brass=lockRoot.GetComponentInChildren<MeshFilter>();
            try{
                yield return InspectCloseup(target,offset,SnipLock(lockRoot,brass,tool,jaws,loop,chain));
            }finally{
                Destroy(tool.gameObject);
                outlinedRoot=null;
            }

            IEnumerator Rattle(){
                var start=loop.localPosition;
                for(float t=0;t<.75f;t+=Time.deltaTime){
                    loop.localPosition=start+Vector3.up*(.007f*Mathf.Sin(56*t)*Mathf.Exp(-6*t));
                    yield return null;
                }
                loop.localPosition=start;
            }
        }
    }
}

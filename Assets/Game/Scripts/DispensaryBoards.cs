using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        HospitalDoor dispensaryEntrance;
        readonly Dictionary<HospitalDoor,(DoorId key,Transform face,Transform[] planks)> barricades=new();
        bool prying;
        Vector3 pryHook;
        Quaternion pryAngle;
        float pryReach,pryPull;
        AudioSource prySound;

        bool Boarded(HospitalDoor door)=>door&&barricades.TryGetValue(door,out var boards)&&!releasedDoors.Contains(boards.key);

        void PrepareBoards(HospitalDoor door,DoorId key,bool reverse){
            // Keep the planks, grip and camera in the same aisle-facing frame.
            var face=new GameObject("Pry side").transform;
            face.SetParent(door.transform,false);
            if(reverse)face.localRotation=Quaternion.Euler(0,180,0);
            var planks=new Transform[2];
            barricades.Add(door,(key,face,planks));
            var metal=new MaterialPropertyBlock();
            metal.SetColor("_BaseColor",new Color(.23f,.16f,.13f));
            metal.SetTexture("_BaseMap",Texture2D.whiteTexture);
            metal.SetFloat("_Smoothness",.48f);
            metal.SetFloat("_Metallic",.46f);
            for(int i=0;i<planks.Length;i++){
                var prefab=Resources.Load<GameObject>(i==0?"Dispensary/PlankA":"Dispensary/PlankB");
                planks[i]=Instantiate(prefab,face,false).transform;
                var wood=planks[i].GetComponentInChildren<MeshRenderer>();
                for(int side=-1;side<=1;side+=2){
                    var nail=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    nail.name="Nail head";
                    nail.layer=wood.gameObject.layer;
                    Destroy(nail.GetComponent<Collider>());
                    nail.transform.SetParent(planks[i],false);
                    nail.transform.localPosition=new Vector3(side*.94f,side*(i==0?.018f:-.023f),.019f);
                    nail.transform.localRotation=Quaternion.Euler(87,side*6,0);
                    nail.transform.localScale=new Vector3(.032f,.011f,.032f);
                    var cap=nail.GetComponent<MeshRenderer>();
                    cap.sharedMaterial=wood.sharedMaterial;
                    cap.SetPropertyBlock(metal);
                }
            }
        }

        // The closed leaves supply collision. The boards remain as walkable debris after removal.
        void RestoreBoards(){
            foreach(var pair in barricades){
                pair.Key.Swing(0,1);
                var planks=pair.Value.planks;
                float fall=Boarded(pair.Key)?0:1;
                for(int i=0;i<planks.Length;i++)PlacePlank(planks[i],i,0,fall,0);
            }
        }

        static void PlacePlank(Transform board,int i,float pull,float fall,float bounce){
            bool upper=i==0;
            float height=upper?1.47f:.94f;
            float slant=upper?6:-5;
            // Swing about the far nail until it breaks, then roll flat under gravity.
            var twist=Quaternion.Euler(0,4*pull,0);
            var pinned=new Vector3(0,height,.152f)+Vector3.right-twist*Vector3.right;
            var floor=new Vector3(upper?.11f:-.09f,.016f,upper?.49f:.20f);
            var position=Vector3.Lerp(pinned,floor,fall);
            if(upper)position.z+=.092f*Mathf.Sin(fall*Mathf.PI);
            position.y=Mathf.Lerp(height,floor.y,fall*fall)+bounce;
            board.localPosition=position;
            board.localRotation=Quaternion.Slerp(twist*Quaternion.Euler(0,0,slant),
                Quaternion.Euler(-90,upper?2:-1,0),fall);
        }

        // Solve the wrist from the hook contact, using the same grip as free movement.
        void PosePry(){
            var body=player.transform;
            chest.rotation=Quaternion.AngleAxis(12*pryReach-15*pryPull,body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(9*pryReach,body.right)*head.rotation;
            player.FitToolToHand();
            if(pryReach<=0)return;
            var bar=player.crowbar;
            var turn=pryAngle*Quaternion.Inverse(bar.rotation);
            var goal=pryHook+turn*(hand.position-bar.TransformPoint(-.054f,.64f,0));
            PoseRightArm(Vector3.Lerp(hand.position,goal,pryReach),
                Quaternion.Slerp(hand.rotation,turn*hand.rotation,pryReach),body.TransformDirection(player.InLayeredSleeves?.37f:-.38f,-1,-.26f));
            // Relax the wrist in transit and hold the hook on its mark at full reach.
            AlignRightWrist(.54f*Mathf.Sin(pryReach*Mathf.PI),pryReach);
            player.FitToolToHand();
        }

        static Vector3 PryStand(Transform face)=>face.TransformPoint(-.22f,0,.765f);

        IEnumerator PryBoards(HospitalDoor target){
            var (key,door,planks)=barricades[target];
            if(door.InverseTransformPoint(player.transform.position).z<=0){
                yield return TryHandle(ArrivalDialogue.Scene.InspectBoards);
                yield break;
            }
            InSequence=true;
            canOpen=false;
            player.UpdateGait(0,false);
            if(player.Tool!=1)player.ToggleEquipment(1);
            var view=player.view;
            var cam=view.transform;
            var body=player.transform;
            var lamp=player.flashlight;
            float wide=view.fieldOfView,beam=lamp.intensity;
            var start=body.position;
            var initial=body.rotation;
            var stand=PryStand(door);
            stand.y=start.y;
            var facing=Quaternion.LookRotation(-door.forward);
            var eye=cam.position;
            var look=cam.rotation;
            player.SetCrouch(false);
            player.SetPlayerVisible(true);
            prying=true;
            prySound=door.gameObject.AddGameAudio();
            prySound.playOnAwake=false;
            // Each take starts on tool contact, snaps at .54 s, then lands after its own fall.
            var upper=Resources.Load<AudioClip>("Foley/PryPlankA");
            var lower=Resources.Load<AudioClip>("Foley/PryPlankB");
            float walk=Mathf.Max(.38f,Vector3.Distance(start,stand)/1.8f);
            player.UpdateGait(Vector3.Distance(start,stand)/walk,false,stand.z>start.z);
            for(float t=0;t<walk;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,t/walk);
                body.SetPositionAndRotation(Vector3.Lerp(start,stand,u),Quaternion.Slerp(initial,facing,u));
                yield return null;
            }
            body.SetPositionAndRotation(stand,facing);
            player.Animate("Idle",.08f);
            player.yaw=facing.eulerAngles.y;
            player.pitch=6;
            opening.Begin(player,ArrivalDialogue.Scene.PryBoards);
            for(int i=0;i<planks.Length;i++){
                const float snap=.94f;
                float fallTime=i==0?.55f:.44f;
                float hit=snap+fallTime;
                bool tapped=false;
                for(float t=0;t<hit+.31f;t+=Time.deltaTime){
                    float Ease(float from,float duration)=>Mathf.SmoothStep(0,1,(t-from)/duration);
                    float set=Ease(.02f,.39f);
                    float load=Ease(.44f,.29f)*.3f+Ease(.76f,.18f)*.7f;
                    float release=Ease(snap,.16f);
                    float fall=Mathf.Clamp01((t-snap)/fallTime);
                    float bounce=Mathf.Max(0,1-Mathf.Abs(t-hit-.085f)/.085f);
                    PlacePlank(planks[i],i,load,fall,.043f*bounce*(2-bounce));
                    pryReach=set*(1-Ease(snap+.12f,.46f));
                    pryPull=load*(1-Ease(snap+.12f,.27f));
                    // Pull back from the lower lip only after the board snaps free.
                    if(t<=snap)pryHook=planks[i].TransformPoint(-.78f,-.077f,-.014f);
                    else pryHook=door.TransformPoint(-.78f,i==0?1.312f:.93f,.262f+.128f*release);
                    var axis=Quaternion.AngleAxis((i==0?13:-21)-13*load+8*release,door.right)*-door.forward;
                    float roll=(i==0?15f:4f)+14*load-11*release;
                    pryAngle=Quaternion.LookRotation(door.right,axis)*Quaternion.AngleAxis(roll,Vector3.up);
                    if(!tapped&&t>=.4f){tapped=true;prySound.PlayOneShot(i==0?upper:lower,.74f);}

                    float step=Mathf.Max(0,t-snap);
                    float kick=.032f*Mathf.Exp(-13*step)*Mathf.Sin(62*step);
                    float down=i==0?0:Ease(0,.43f);
                    float push=i==0?Ease(0,.36f):1;
                    var focus=door.TransformPoint(-.53f,1.30f-.31f*down-.21f*fall*fall+kick,.24f);
                    var angle=door.TransformPoint(-1.76f,1.57f+.21f*down,1.53f+.16f*release);
                    cam.position=Vector3.Lerp(eye,angle,push);
                    cam.rotation=Quaternion.Slerp(look,Quaternion.LookRotation(focus-angle),push);
                    view.fieldOfView=Mathf.Lerp(wide,41-4*load+7*fall,push);
                    lamp.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    lamp.intensity=Mathf.Lerp(beam,beam*.54f,push);
                    yield return null;
                }
                if(i==0&&opening.Current==ArrivalDialogue.Scene.PryBoards)opening.Next();
            }
            prying=false;
            pryReach=pryPull=0;
            Destroy(prySound);prySound=null;
            view.fieldOfView=wide;
            lamp.intensity=beam;
            player.PlaceCamera(1);
            yield return OpenDoor(target);
            ReleaseDoor(key,key==DoorId.NeurologyBoards?Checkpoint.Neurology:(int?)null);
        }
    }
}

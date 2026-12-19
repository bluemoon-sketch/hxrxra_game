using UnityEngine;
using System.Linq;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const float StoreyHeight=4f;
        Transform stairwell;
        readonly HospitalDoor[] stairDoors=new HospitalDoor[4];
        readonly GameObject[] stairSeals=new GameObject[4];
        int arrivalFrom=-1;
        GameObject operatingTheatre;
        GameObject ctRoom;
        GameObject ultrasound;
        GameObject pediatrics;
        GameObject internalMedicine;
        WardMonster[] upperActors;
        int defeatedUpper;
        // Older checkpoints also marked repeatable patients as permanently defeated.
        const int PermanentUpper=(1<<(int)UpperKind.Surgeon)|(1<<(int)UpperKind.Internist)|(1<<(int)UpperKind.Spider);
        internal void MarkDefeated(UpperKind kind)=>defeatedUpper|=1<<(int)kind;

        // One patrol per kind. None is the first-floor patient, still gated by the escape event.
        static readonly UpperKind[] patientKinds={UpperKind.None,UpperKind.Oxygen,UpperKind.Cast,UpperKind.IV};
        readonly float[] patientWakeAt=new float[(int)UpperKind.IV+1];
        readonly Vector4?[] patientSpots=new Vector4?[(int)UpperKind.IV+1];
        internal void StartPatientRecovery(UpperKind kind,Transform actor){
            var p=actor.position;
            patientSpots[(int)kind]=new Vector4(p.x,p.y,p.z,actor.eulerAngles.y);
            patientWakeAt[(int)kind]=Time.time+WardMonster.PatientRespawnSeconds;
        }
        internal void RestorePatientSpot(UpperKind kind,Transform actor){
            if(patientSpots[(int)kind] is Vector4 spot)
                actor.SetPositionAndRotation(new Vector3(spot.x,spot.y,spot.z),Quaternion.Euler(0,spot.w,0));
        }
        internal void FinishPatientRecovery(UpperKind kind)=>patientSpots[(int)kind]=null;
        internal float PatientRemaining(UpperKind kind)=>Mathf.Max(0,patientWakeAt[(int)kind]-Time.time);

        void PrepareStairwell(){
            stairwell=Instantiate(Resources.Load<GameObject>("Stairwell"),transform,false).transform;
            for(int i=0;i<floors.Length;i++){
                var floor=floors[i].transform;
                stairSeals[i]=stairwell.Find("Seal "+(i+1)).gameObject;
                stairSeals[i].SetActive(i!=level);
                stairDoors[i]=doors.FirstOrDefault(d=>d.stair!=0&&d.transform.parent==floor&&d.transform.localPosition.z>41);
                if(i<2)continue;
                // The original Haewol scene still has southern portals on 3F/4F.
                // Rebuilt floors already have only the north doorway.
                int south=System.Array.FindIndex(doors,d=>d.stair!=0&&d.transform.parent==floor&&d.transform.localPosition.z<1);
                if(south<0)continue;
                doors[south].gameObject.SetActive(false);
                var header=floor.Cast<Transform>().First(t=>t.name=="IntakeHeader"&&t.localPosition.z<1);
                var walls=floor.Find("Collision").GetComponents<BoxCollider>();
                foreach(var box in walls){
                    if(box.center==new Vector3(0,3.08f,0)){
                        box.center=new Vector3(0,1.85f,0);
                        box.size=new Vector3(3.12f,3.7f,.18f);
                    }
                    if(box.center==new Vector3(1,1.3f,42))box.enabled=false;
                }
                if(stairDoors[i]){
                    header.gameObject.SetActive(false);
                    stairDoors[i].stair=-1;
                }else{
                    header.SetLocalPositionAndRotation(new Vector3(1,2.566f,41.86f),Quaternion.identity);
                    doors[south]=stairDoors[i]=Instantiate(stairDoors[1],floor,false);
                }
            }
        }

        void ActivateLevel(int dest){
            if(dest==1&&!operatingTheatre)
                operatingTheatre=Instantiate(Resources.Load<GameObject>("OperatingTheatre"),floors[1].transform,false);
            if(dest==1&&!ctRoom)
                ctRoom=Instantiate(Resources.Load<GameObject>("CTRoom"),floors[1].transform,false);
            if(dest==1&&!ultrasound)
                ultrasound=Instantiate(Resources.Load<GameObject>("Ultrasound"),floors[1].transform,false);
            if(dest==1&&!pediatrics)
                pediatrics=Instantiate(Resources.Load<GameObject>("Pediatrics"),floors[1].transform,false);
            if(dest==1&&!internalMedicine)
                internalMedicine=Instantiate(Resources.Load<GameObject>("InternalMedicine"),floors[1].transform,false);
            if(dest==1&&upperActors==null)
                upperActors=Resources.Load<UpperWardRoster>("UpperWardRoster").Place(this);
            if(dest==1)
                foreach(var actor in upperActors)
                    if((defeatedUpper&(1<<(int)actor.upperKind))!=0){
                        actor.gameObject.SetActive(false);
                        if(actor.nest)actor.nest.gameObject.SetActive(false);
                    }
            // Debug floor changes can bypass both sealed doors. Re-arm on return.
            if(level==1&&dest!=1&&upperActors!=null)
                foreach(var actor in upperActors)
                    if(actor.nest)actor.gameObject.SetActive(false);
            level=dest;
            // The floors share world coordinates, including the injection-room window.
            Shader.SetGlobalFloat(fracture,dest==0&&HasParkBadge?1:0);
            for(int i=0;i<floors.Length;i++){
                floors[i].SetActive(i==dest);
                stairSeals[i].SetActive(i!=dest);
            }
            grounds.SetActive(dest==0);
            stairwell.localPosition=Vector3.down*(dest*StoreyHeight);
        }

        // All ward meshes share y=0. Rebase on the far landing, out of sight
        // of both doors. Keep the controller velocity, pose and camera orbit.
        void UpdateStairs(){
            var p=player.transform.position;
            if(arrivalFrom>=0&&p.z<42&&Mathf.Abs(p.y)<.5f){
                if(arrivalFrom!=level)SaveEntry(level*2+1);
                arrivalFrom=-1;
            }
            if(p.z<48.8f)return;
            int step=p.y>1&&p.x>1.18f?1:p.y< -1&&p.x<.82f?-1:0;
            if(step==0||level+step<0||level+step>=floors.Length)return;
            if(arrivalFrom<0)arrivalFrom=level;
            var door=stairDoors[level];
            if(door.Open){
                door.Swing(0,door.Side);
                doorAudio.BehindOnStairs(cues,door);
            }
            ActivateLevel(level+step);
            player.ShiftStorey(-step*StoreyHeight);
            Physics.SyncTransforms();
        }
    }

    public partial class HororaPlayer {
        internal void ShiftStorey(float height){
            var offset=Vector3.up*height;
            motor.enabled=false;
            transform.position+=offset;
            motor.enabled=true;
            previousTarget+=offset;
        }
    }
}


using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Offsets from each doorway, in the same order looking into either room.
        // The centre aisle, door swings and furniture in both rooms stay clear.
        static readonly (float x,float z,string model,float yaw,float otherYaw,float tilt)[] figureSpots={
            (-1.45f, .62f,"Folded",     62,194, 14),
            (-1.05f,1.98f,"Signal",    163, 41,-12),
            (-1.52f,3.07f,"Reach",      77,218, 18),
            (-1.83f,4.52f,"Listener",  203, 93,-22),
            ( 1.40f,1.47f,"Hollow",    318,182, 12),
            (  .57f,2.38f,"Shattered", 166,283,-15),
            ( -.06f,3.53f,"Severed",   287,151, 22),
            (  .01f,5.06f,"Listener",  138,260,-17)
        };

        sealed class MedicineFigure {
            public Transform body,head;
            public CapsuleCollider collider;
        }

        MedicineFigure[] medicineFigures;

        void CheckChildSearch(){
            if(pediatricScare!=PediatricStage.Escaped||releasedDoors.Contains(DoorId.CT))return;
            // Keep completed saves from the former three-round game.
            if(progress.mannequinPair<0||progress.mannequinRounds>=3)return;
            if(medicineFigures!=null)return;
            var p=player.transform.position;
            bool first=progress.mannequinPair==0;
            if(first){
                if(p.z<=35.5f||p.z>=42||p.x<=-9||p.x>=-2.5f)return;
                progress.mannequinPair=Random.Range(1,figureSpots.Length+1);
                MarkProgressChanged();
            }

            // Cycle the other seven arm poses, skipping the one matching pair.
            int match=progress.mannequinPair-1;
            int count=figureSpots.Length;
            medicineFigures=new MedicineFigure[count*2];
            for(int i=0;i<count;i++){
                int other=(i+count-1)%count;
                if(other==match)other=(other+count-1)%count;
                medicineFigures[i]=PlaceFigure(internalMedicine.transform,-5.5f,i,i);
                medicineFigures[count+i]=PlaceFigure(pediatrics.transform,-11.6f,i,i==match?i:other);
            }
            if(first)StartCoroutine(NoticeMedicineFigures());
        }

        IEnumerator NoticeMedicineFigures(){
            while(player.Busy||EatingCheese||BlockInput)yield return null;
            opening.Begin(player,ArrivalDialogue.Scene.MedicineFigures);
        }

        MedicineFigure PlaceFigure(Transform room,float doorX,int spotIndex,int modelIndex){
            var spot=figureSpots[spotIndex];
            var anchor=new GameObject("Clinic mannequin "+(spotIndex+1)).transform;
            anchor.SetParent(room,false);
            anchor.localPosition=new Vector3(doorX+spot.x,0,35.5f+spot.z);
            var body=Instantiate(mannequins.transform.Find(figureSpots[modelIndex].model),anchor,true);
            var head=body.Find("Head");
            bool different=spotIndex!=modelIndex;
            float yaw=different?spot.otherYaw:spot.yaw;
            body.localPosition=Vector3.zero;
            body.localRotation=Quaternion.Euler(-90,yaw,0);
            head.rotation=Quaternion.Euler(different?-23:12,yaw+(different?-22:18),different?-2*spot.tilt:spot.tilt);
            body.gameObject.SetActive(true);
            var capsule=anchor.gameObject.AddComponent<CapsuleCollider>();
            capsule.radius=.225f;
            capsule.height=1.72f;
            capsule.center=Vector3.up*.86f;
            return new MedicineFigure{body=body,head=head,collider=capsule};
        }

        void FindMedicineFigures(){
            if(level!=1||medicineFigures==null)return;
            var from=player.transform.position+Vector3.up*1.29f;
            if(from.z<=35.5f||from.z>=42||from.x<=-16||from.x>=-2.5f)return;
            int first=from.x< -9?figureSpots.Length:0;
            for(int i=first;i<first+figureSpots.Length;i++){
                var f=medicineFigures[i];
                var area=f.collider.bounds;
                if(area.SqrDistance(from)>1.4f*1.4f)continue;
                var aim=area.center+Vector3.up*.36f;
                if(Physics.Linecast(from,aim,out var hit,1,QueryTriggerInteraction.Ignore)&&hit.collider!=f.collider)continue;
                Offer(FocusKind.MedicineFigure,f.body,i,area);
            }
        }

        IEnumerator InspectMedicineFigure(int index){
            focus=default;
            showAim=false;
            if(index%figureSpots.Length==progress.mannequinPair-1){
                progress.mannequinPair=-1;
                MarkProgressChanged();
                foreach(var f in medicineFigures)Destroy(f.collider.gameObject);
                medicineFigures=null;
                FilmSound("Foley/ChildLaughC",.58f);
                yield break;
            }
            InSequence=true;
            try{
                yield return FigureStrike(medicineFigures[index]);
            }finally{
                InSequence=false;
            }
        }

        IEnumerator FigureStrike(MedicineFigure f){
            var origin=f.body.position;
            var rotation=f.body.rotation;
            var face=f.head.rotation;
            var delta=Vector3.ProjectOnPlane(player.transform.position-origin,Vector3.up);
            var axis=Vector3.Cross(Vector3.up,delta.normalized);
            var cam=player.view;
            var lamp=player.flashlight;
            var lens=cam.fieldOfView;
            var power=lamp.intensity;
            var motor=player.GetComponent<CharacterController>();
            player.SetPlayerVisible(false);
            // Cut to Horora's eyes. A shoulder camera hides the blow behind her hair.
            void StrikeView(float jolt){
                var eye=player.transform.position+Vector3.up*1.48f;
                var target=f.head.position+Vector3.up*.075f;
                FilmShot(eye,target,56,jolt);
                lamp.transform.position-=Vector3.up*.07f;
                lamp.intensity=2.1f*Mathf.Max(.075f,(eye-target).sqrMagnitude);
            }
            try{
                var turn=Quaternion.LookRotation(delta);
                yield return Shot(.18f,u=>{
                    f.head.rotation=Quaternion.Slerp(face,turn,Mathf.Min(1,u*2.7f));
                    StrikeView(0);
                });
                // Pivot from the planted feet, leaving a gap between the head and the lens.
                var tilt=Quaternion.AngleAxis(Mathf.Clamp((delta.magnitude-.36f)*39,5,51),axis);
                yield return Shot(.15f,u=>{
                    f.body.rotation=Quaternion.Slerp(rotation,tilt*rotation,u*u);
                    f.head.rotation=turn*Quaternion.Euler(-8*u,0,17*u);
                    StrikeView(0);
                });
                player.WardDamage(Resources.Load<AudioClip>("WardAudio/WardPatientImpact"));
                player.WardRecoil(origin);
                float offset=0;
                yield return Shot(.23f,u=>{
                    float distance=.32f*(1-(1-u)*(1-u));
                    motor.Move(delta.normalized*(distance-offset));
                    offset=distance;
                    StrikeView(5*(1-u));
                });
            }finally{
                f.body.rotation=rotation;
                f.head.rotation=face;
                cam.fieldOfView=lens;
                lamp.intensity=power;
                player.SetPlayerVisible(true);
                player.PlaceCamera(1);
            }
        }
    }
}

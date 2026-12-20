using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string neuroKey=checkpoint+".neurology";
        int neuroSave;
        sealed class Place {
            public readonly Transform root;
            public readonly MeshFilter mesh;
            public readonly Renderer renderer;
            public readonly Vector3[] spots;
            public readonly Quaternion[] turns;
            public readonly Vector3 localCenter;
            public readonly int home;
            public readonly bool displaced;
            public int current;
            public Place(Transform obj,int correct,int initial,Vector3 a,Vector3 b,float yawA=0,float yawB=0){
                root=obj;
                mesh=root.GetComponentInChildren<MeshFilter>();
                renderer=mesh.GetComponent<Renderer>();
                localCenter=root.InverseTransformPoint(renderer.bounds.center);
                home=correct;
                displaced=initial!=correct;
                current=initial;
                spots=new Vector3[3];
                turns=new Quaternion[3];
                spots[home]=obj.position;
                turns[home]=obj.rotation;
                spots[(home+1)%3]=a;
                turns[(home+1)%3]=Quaternion.Euler(0,yawA,0)*obj.rotation;
                spots[(home+2)%3]=b;
                turns[(home+2)%3]=Quaternion.Euler(0,yawB,0)*obj.rotation;
            }
            public void Show(int index)=>root.SetPositionAndRotation(spots[index],turns[index]);
        }
        Place[] places;
        Place neuroTarget,neuroPick;
        int preview;
        readonly Transform[] ghosts=new Transform[3];
        Material ghostMaterial;
        MaterialPropertyBlock ghostTint;

        void PreparePlaces(Transform room){
            var parts=room.GetComponentsInChildren<Transform>(true);
            Transform Find(string name)=>parts.First(o=>o.name==name);
            places=new[]{
                new Place(Find("Anatomy"),1,2,
                    new Vector3(5.79f,0,36.29f),new Vector3(9.90f,0,37.57f),67,-35),
                new Place(Find("SpinalModel"),2,0,
                    new Vector3(8.24f,0,37.16f),new Vector3(5.14f,0,37.27f)),
                new Place(Find("GuardClock"),0,1,
                    new Vector3(8.85f,2.19f,41.85f),new Vector3(6.54f,2.19f,41.85f)),
                new Place(Find("Waste"),2,0,
                    new Vector3(7.98f,0,40.53f),new Vector3(9.83f,0,39.95f)),
                new Place(Find("SonoStool"),1,0,
                    new Vector3(6.21f,0,37.09f),new Vector3(9.05f,0,40.24f)),
                new Place(Find("VisitorSeat"),0,0,
                    new Vector3(8.30f,0,39.59f),new Vector3(9.09f,0,37.33f),0,90),
                new Place(Find("FilmBox"),1,1,
                    new Vector3(4.65f,1.52f,38.58f),new Vector3(4.65f,1.52f,40.51f),-90,-90),
                new Place(Find("BrainChart"),2,2,
                    new Vector3(10.38f,1.98f,36.62f),new Vector3(10.38f,1.98f,40.55f))
            };
            if(neuroSave>0){
                int code=neuroSave-1;
                foreach(var p in places){p.current=code%3;code/=3;}
            }
        }
        void SaveNeuroLayout(){
            // Zero is a fresh room, -1 is cleared. The eight base-3 digits only store the playable layout.
            int code=0;
            for(int i=places.Length-1;i>=0;i--)code=3*code+places[i].current;
            neuroSave=neuroPhase==NeuroPhase.Clear?-1:code+1;
            if(!ReadControls)return;
            PlayerPrefs.SetInt(neuroKey,neuroSave);
            PlayerPrefs.Save();
        }
        void ApplyPlaces(bool original){
            originalView=original;
            if(bloodNote)bloodNote.gameObject.SetActive(!original);
            foreach(var p in places)p.Show(original?p.home:p.current);
            Physics.SyncTransforms();
            // Leave the aisle clear if a new chair would materialise around the player.
            foreach(var p in places){
                if(p.root.position.y>.1f)continue;
                var point=player.transform.position+Vector3.up*.35f;
                if(p.renderer.bounds.SqrDistance(point)>.29f*.29f)continue;
                var yaw=player.yaw;
                var pitch=player.pitch;
                var facing=player.transform.rotation;
                player.Teleport(new Vector3(7.17f,.02f,38.26f));
                player.yaw=yaw;player.pitch=pitch;
                player.transform.rotation=facing;
                player.PlaceCamera(1);
                break;
            }
        }
        bool SelectNeuroItem(bool use){
            neuroTarget=null;
            if(neuroPhase!=NeuroPhase.Puzzle||level!=1||originalView||!player.lightOn||BlockInput)return false;
            float best=.17f;
            var cam=player.view;
            foreach(var item in places){
                var bounds=item.renderer.bounds;
                var spot=bounds.center;
                if(bounds.SqrDistance(player.transform.position+Vector3.up*1.15f)>4.45f*4.45f)continue;
                var v=cam.WorldToViewportPoint(spot);
                if(v.z<.05f)continue;
                float score=new Vector2((v.x-.5f)*cam.aspect,v.y-.5f).magnitude;
                if(score>=best)continue;
                if(Physics.Linecast(cam.transform.position,spot,out var hit,1,QueryTriggerInteraction.Ignore)
                   &&!hit.transform.IsChildOf(item.root)&&!hit.transform.IsChildOf(player.transform))continue;
                best=score;
                neuroTarget=item;
            }
            if(neuroTarget==null)return false;
            if(use&&!player.Jumping)BeginChoice(neuroTarget);
            return true;
        }
        void BeginChoice(Place item){
            neuroTarget=null;
            neuroPick=item;
            preview=-1;
            ghostTint??=new MaterialPropertyBlock();
            if(!ghostMaterial)ghostMaterial=new Material(Resources.Load<Shader>("NeuroPreview"));
            // Use the same imported model at all three locations. Only the committed prop is solid.
            for(int i=0;i<ghosts.Length;i++){
                var copy=Instantiate(item.root,item.spots[i],item.turns[i],item.root.parent);
                copy.gameObject.SetActive(false);
                foreach(var c in copy.GetComponentsInChildren<Collider>(true))c.enabled=false;
                foreach(var r in copy.GetComponentsInChildren<Renderer>(true)){
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.sharedMaterials=Enumerable.Repeat(ghostMaterial,r.sharedMaterials.Length).ToArray();
                }
                ghosts[i]=copy;
            }
            item.root.gameObject.SetActive(false);
        }

        void EndChoice(bool commit){
            bool changed=commit&&preview>=0&&preview!=neuroPick.current;
            if(changed)neuroPick.current=preview;
            foreach(var ghost in ghosts){
                ghost.gameObject.SetActive(false);
                Destroy(ghost.gameObject);
            }
            neuroPick.root.gameObject.SetActive(true);
            neuroPick=null;
            preview=-1;
            ApplyPlaces(false);
            resumeFrame=Time.frameCount;
            if(!changed)return;
            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/StatueTurn"),.28f);
            if(places.All(p=>p.current==p.home))StartCoroutine(OpenNeuroDoor());
            else SaveNeuroLayout();
        }

        void NeuroChoiceInput(Keyboard k){
            if(BlockInput)return;
            if(!player.lightOn||k.escapeKey.wasPressedThisFrame||Mouse.current?.rightButton.wasPressedThisFrame==true){
                EndChoice(false);
                return;
            }
            var beam=player.flashlight;
            var eye=beam.transform.position;
            var body=player.transform.position;
            float best=.95f;
            int selected=-1;
            for(int i=0;i<ghosts.Length;i++){
                var ghost=ghosts[i];
                var target=ghost.TransformPoint(neuroPick.localCenter);
                var delta=target-body;
                delta.y=0;
                float aim=Vector3.Dot(beam.transform.forward,(target-eye).normalized);
                bool visible=delta.sqrMagnitude<3.5f*3.5f&&aim>Mathf.Cos(beam.spotAngle*.5f*Mathf.Deg2Rad);
                if(visible&&Physics.Linecast(eye,target,out var hit,1,QueryTriggerInteraction.Ignore)&&
                    !hit.transform.IsChildOf(player.transform))visible=false;
                ghost.gameObject.SetActive(visible);
                if(!visible||aim<=best||delta.sqrMagnitude>(ghost.position.y>.1f?3.15f*3.15f:2.35f*2.35f))continue;
                if(ghost.position.y<.1f&&delta.sqrMagnitude<.56f*.56f)continue;
                selected=i;
                best=aim;
            }
            if(preview!=selected){
                preview=selected;
                for(int i=0;i<ghosts.Length;i++){
                    ghostTint.SetFloat("_Focus",preview==i?1:0);
                    foreach(var r in ghosts[i].GetComponentsInChildren<Renderer>(true))r.SetPropertyBlock(ghostTint);
                }
            }
            if(preview>=0&&Down(Key.E)&&!player.Busy&&!player.Jumping)EndChoice(true);
        }
    }
}

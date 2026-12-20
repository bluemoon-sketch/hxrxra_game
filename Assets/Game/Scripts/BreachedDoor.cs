using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Deterministic debris keeps the threshold clear after a checkpoint reload.
    sealed class BreachedDoor {
        readonly HospitalDoor door;
        readonly Transform wreck,left,right;
        readonly Transform[] chips=new Transform[32];
        readonly Material paint,timber;
        readonly float half;
        public BreachedDoor(HospitalDoor target){
            door=target;
            half=door.span*.5f;
            wreck=new GameObject("Door debris").transform;
            wreck.SetParent(door.transform,false);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            paint=new Material(shader);
            paint.SetTexture("_BaseMap",Resources.Load<Texture2D>("PatientEscape/ChippedPaint"));
            paint.SetFloat("_Smoothness",.26f);
            timber=new Material(shader);
            timber.SetColor("_BaseColor",new Color(.48f,.31f,.18f));
            timber.SetFloat("_Smoothness",.12f);
            // Keep FBX unit and axis conversion on the mesh, animate a separate metre-scale pivot.
            Transform Part(GameObject asset,Material material){
                var pivot=new GameObject(asset.name).transform;
                pivot.SetParent(wreck,false);
                var mesh=Object.Instantiate(asset,pivot,false);
                mesh.GetComponentInChildren<MeshRenderer>().sharedMaterial=material;
                return pivot;
            }
            var slab=Resources.Load<GameObject>("PatientEscape/BreachedLeaf");
            Transform Leaf(float sign){
                var leaf=Part(slab,paint);
                leaf.GetChild(0).localPosition=Vector3.up*1.185f;
                leaf.localScale=new Vector3(half*sign,1,1);
                return leaf;
            }
            left=Leaf(1);right=Leaf(-1);
            var chip=Resources.Load<GameObject>("PatientEscape/Splinter");
            for(int i=0;i<chips.Length;i++){
                var splinter=Part(chip,timber);
                splinter.localScale=new Vector3(.015f+.012f*(i%4),.07f+.045f*(i%6),.014f+.007f*(i%3));
                chips[i]=splinter;
            }
            wreck.gameObject.SetActive(false);
        }
        public void CarryMark(Transform mark){
            // Cancel the mirrored leaf scale so the crescent stays the same size and handedness.
            var scale=mark.localScale;
            mark.SetParent(right,false);
            mark.localScale=new Vector3(scale.x/right.localScale.x,scale.y,scale.z);
            mark.SetLocalPositionAndRotation(new Vector3(.37f,1.18f,-.085f),Quaternion.identity);
        }
        public void Release(){
            if(paint)Object.Destroy(paint);
            if(timber)Object.Destroy(timber);
        }
        public void SetBroken(bool broken){
            door.heldOpen=broken;
            door.Swing(broken?1:0,1);
            foreach(var hinge in door.hinges)hinge.gameObject.SetActive(!broken);
            wreck.gameObject.SetActive(broken);
            if(broken)Pose(3);
        }
        // The first impact tears out one hinge but leaves the entrance physically closed.
        public void Jam(){
            door.Swing(0,1);
            foreach(var hinge in door.hinges)
                foreach(var mesh in hinge.GetComponentsInChildren<Renderer>())mesh.enabled=false;
            wreck.gameObject.SetActive(true);
            PoseStorage(0,false);
        }
        public void PoseStorage(float time,bool through){
            Pose(time);
            float t=Max(0,time);
            float jolt=Sin(22*t)*Exp(-4*t);
            float bent=through?1:SmoothStep(0,1,t/.21f);
            float fling=through?1-Pow(1-Clamp01(t/.43f),3):0;
            float fall=through?Pow(Clamp01(t/.61f),1.6f):0;
            float bounce=through?Max(0,t-.61f):0;
            float kick=Abs(Sin(19*bounce))*Exp(-7*bounce);
            left.localPosition=new Vector3(-half,.015f+.15f*fling,-.09f*bent);
            left.localRotation=Quaternion.Euler(-6*bent+5*jolt+5*fling,12*bent+9*jolt+93*fling,-4*bent+4*fling);
            right.localPosition=new Vector3(half-.12f*bent+fling*.43f,.015f+.08f*kick,-.14f*bent-.53f*fling);
            right.localRotation=Quaternion.Euler(-22*bent-13*jolt-68*fall+9*kick,-24*bent-9*jolt-9*fling,
                13*bent*(1-fall));
        }
        public void Pose(float time){
            float t=Max(0,time);
            float fling=1-Pow(1-Clamp01(t/.32f),3);
            float loose=Max(0,t-.32f);
            float rock=Sin(loose*17)*Exp(-loose*3.2f);
            left.localPosition=new Vector3(-half,.015f,0);
            left.localRotation=Quaternion.Euler(4*fling,-58*fling-17*rock,5*fling);
            float fall=Clamp01((t-.09f)/.67f);
            float settle=Max(0,t-.76f);
            float bounce=Abs(Sin(settle*17))*Exp(-settle*7);
            right.localPosition=new Vector3(half-.06f*fall,.012f+.055f*fall+.15f*bounce,.21f*fling);
            // First the hinges give, then the top of the panel pitches out into the hall.
            right.localRotation=Quaternion.Euler(90*fall*fall-8*bounce,46*fling-47*fall,0);
            for(int i=0;i<chips.Length;i++){
                float h=.43f+.23f*(i%7),v=.18f+.41f*(i%6);
                float flight=(v+Sqrt(v*v+19.62f*h))/9.81f;
                float u=Min(t,flight);
                float angle=i*2.4f;
                float z=i%4==0?-1.1f:1.3f+.52f*(i%5);
                float lift=Max(.004f,h+v*u-4.905f*u*u);
                float skid=1-Exp(-Max(0,t-flight)*8);
                chips[i].localPosition=new Vector3(Sin(angle)*(.21f+u*.93f),lift,z*(u+.06f*skid));
                chips[i].localRotation=Quaternion.Euler(Lerp(i*67+u*573,90,skid),i*72+u*241,(1-skid)*(i*31+u*432));
            }
        }
    }
}

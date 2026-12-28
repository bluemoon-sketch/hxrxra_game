using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // The two carts belong to the 2F floor, including their original box colliders.
        Transform hallHamper,hallCart;
        Transform TreatmentProp(int index)=>index==0?hallHamper:hallCart;

        void PrepareTreatmentProps(bool blocked){
            var suite=southSuite.transform;
            Transform Copy(string source){
                string name="Hall "+source;
                var prop=suite.Find(name);
                if(prop)return prop;
                prop=Instantiate(suite.Find("Treatment/"+source),suite,false);
                prop.name=name;
                return prop;
            }
            hallHamper=Copy("LinenHamper");
            hallCart=Copy("WoundCart");
            for(int i=0;i<2;i++)MoveTreatmentProp(i,blocked?1:0);
        }

        // Pull clear of the restroom wall, cut across the aisle, then drive
        // straight into the corresponding door leaf. All points are floor local.
        void MoveTreatmentProp(int index,float u){
            if(u>=1){
                BraceTreatmentProp(index,0);
                return;
            }
            bool hamper=index==0;
            var start=new Vector3(-7.55f,0,hamper?3.76f:4.82f);
            var pulled=start+new Vector3(.82f,0,-.19f);
            var end=TreatmentPropStop(index);
            var aligned=end-Vector3.right*.95f;
            float pull=SmoothStep(0,1,u/.32f);
            float turn=SmoothStep(0,1,InverseLerp(.32f,.54f,u));
            float push=InverseLerp(.54f,1,u);
            var pos=Vector3.Lerp(Vector3.Lerp(start,pulled,pull),aligned,turn);
            pos=Vector3.Lerp(pos,end,push*(.56f+.44f*push));
            float yaw=Lerp(hamper?-2:4,5,pull)+Sin(PI*turn)*18;
            yaw=Lerp(yaw,hamper?2:-3,push);
            TreatmentProp(index).SetLocalPositionAndRotation(pos,Quaternion.Euler(0,90+yaw,0));
        }

        Vector3 TreatmentPropStop(int index){
            var sill=treatmentDoor.transform.localPosition;
            return new Vector3(sill.x-(index==0?.45f:.40f),0,sill.z+(index==0?-.45f:.44f));
        }

        void BraceTreatmentProp(int index,float impact){
            float rock=impact*(index==0?.72f:1);
            var pos=TreatmentPropStop(index)+new Vector3(-.039f,.005f,0)*rock;
            var yaw=90+(index==0?2:-3)*(1+.47f*rock);
            TreatmentProp(index).SetLocalPositionAndRotation(pos,Quaternion.Euler(-1.21f*rock,yaw,0));
        }

        void RattleTreatmentProps(float impact){
            for(int i=0;i<2;i++)BraceTreatmentProp(i,impact);
        }
    }
}

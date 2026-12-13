using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Bedroom local stance (-.95, .012, -1.19), yaw -134 degrees.
        // CatTree (-1.58, 0, -1.51), Mackerel yaw 62. Crown is about 1.308 m high.
        SkinnedMeshRenderer mochiCoat;
        Transform mochiPivot;

        // Offsets at the crown sampled from the cat's original blend shapes, in mm.
        // Follow the live animation without baking the skinned mesh every frame.
        Vector3 MochiCrownOffset(){
            var mesh=mochiCoat.sharedMesh;
            float Weight(string name){
                int slot=mesh.GetBlendShapeIndex(name);
                return slot<0?0:mochiCoat.GetBlendShapeWeight(slot)*.01f;
            }
            return .001f*(new Vector3(38,-3,-7)*Weight("Look")
                        +new Vector3(-6,-65,38)*Weight("Wash")
                        +new Vector3(0,-9,10)*Weight("Lick")
                        +new Vector3(12,-70,59)*Weight("Stretch")
                        +new Vector3(3,18,-20)*Weight("Rise"));
        }

        partial void PoseMochi(float seconds){
            float reach=Mathf.SmoothStep(0,1,2*Mathf.Min(seconds,6-seconds));
            if(reach<=0||!bedroom||!hand)return;
            if(!mochiCoat){
                mochiPivot=bedroom.Find("Mackerel");
                if(!mochiPivot)return;
                mochiCoat=mochiPivot.GetComponentInChildren<SkinnedMeshRenderer>();
                if(!mochiCoat)return;
            }
            var body=player.transform;
            float phase=Mathf.Clamp(seconds-.5f,0,5)*Mathf.PI*1.6f;
            float stroke=.5f-.5f*Mathf.Cos(phase);
            float lift=Mathf.Max(0,-Mathf.Sin(phase));
            var crown=Vector3.Lerp(new Vector3(.009f,.210f,.183f),new Vector3(.031f,.213f,.134f),stroke);
            var touch=mochiPivot.TransformPoint(crown+MochiCrownOffset());
            chest.rotation=Quaternion.AngleAxis((14+2*stroke)*reach,body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(13*reach,body.up)*Quaternion.AngleAxis(5*reach,body.right)*head.rotation;
            // Index on the thumb side, palm down. Let the pads trail up on the return.
            float open=1-(1-reach)*(1-reach);
            var fingers=player.gripJoints;
            if(fingers!=null){
                for(int i=0;i<Mathf.Min(8,fingers.Length);i++){
                    var joint=fingers[i];
                    joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.identity,open*(.93f-.03f*(i/2)));
                }
            }
            var along=body.TransformDirection(.13f,-.05f+.12f*stroke+.04f*lift,1).normalized;
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var turn=Quaternion.LookRotation(along,-body.right)*Quaternion.Inverse(basis)*hand.rotation;
            var wrist=touch-along*.098f+body.up*(.012f+.007f*lift*lift);
            var arc=Mathf.Sin(reach*Mathf.PI);
            var target=Vector3.Lerp(hand.position,wrist,reach)+arc*body.TransformDirection(.065f,.21f,.03f);
            PoseRightArm(target,Quaternion.Slerp(hand.rotation,turn,open),body.TransformDirection(.95f,-.32f,-.18f));
            AlignRightWrist(0,reach);
        }
    }
}

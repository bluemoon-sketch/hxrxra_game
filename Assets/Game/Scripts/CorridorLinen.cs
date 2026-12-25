using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    internal sealed partial class CorridorPatients {
        // The folded Rodin ward towels retain their original surface and UVs.
        // Fit their transverse bones to the dressed, recumbent body only once.
        void FitLinen(){
            var textile=Resources.Load<Mesh>("LandingPatients/LinenTowelsRig");
            var material=Resources.Load<Material>("WardClutter/LinenTowels");
            var cotton=new MaterialPropertyBlock();
            cotton.SetColor("_BaseColor",new Color(.42f,.43f,.365f));
            var sample=new Mesh();
            try{
                foreach(var patient in new[]{grab,oxygen,jaw,suture,ribs,scopePatient}){
                    var skin=patient.root.GetComponent<SkinnedMeshRenderer>();
                    skin.BakeMesh(sample,false);
                    var points=sample.vertices;
                    var toBed=patient.bed.worldToLocalMatrix*patient.root.localToWorldMatrix;
                    for(int i=0;i<points.Length;i++)points[i]=toBed.MultiplyPoint3x4(points[i]);
                    // Leave the grabbing arm outside both bindings.
                    if(patient==grab)Fit(-.402f,.126f);
                    else Fit(.025f,.158f);
                    Fit(patient==grab?-.69f:-.615f,.123f);

                    void Fit(float z,float width){
                        float span=patient==scopePatient ? .76f : 1.005f;
                        float halfWidth=Min(.45f,span*.5f);
                        int count=textile.bindposeCount;
                        var rail=new GameObject("Ward linen").transform;
                        rail.SetParent(patient.bed,false);
                        rail.localPosition=Vector3.forward*z;
                        var top=new float[count];
                        top[0]=top[count-1]=-.141f;
                        foreach(var p in points){
                            if(Abs(p.z-z)>width*.48f||Abs(p.x)>halfWidth)continue;
                            int k=RoundToInt((p.x/span+.5f)*(count-1));
                            top[k]=Max(top[k],p.y+.009f);
                        }
                        // A taut strip bridges hollows and pulls down at the bed edges.
                        for(int i=0;i<count-2;i++)
                            for(int j=i+2;j<count;j++)
                                for(int k=i+1;k<j;k++)
                                    top[k]=Max(top[k],Lerp(top[i],top[j],(k-i)/(float)(j-i)));
                        var links=new Transform[count];
                        for(int k=0;k<count;k++){
                            var bone=links[k]=new GameObject("Fold").transform;
                            bone.SetParent(rail,false);
                            // Turn the loose hem back under the mattress outside the rail.
                            float x=span*(k/(float)(count-1)-.5f);
                            if(k==0||k==count-1)x*=.805f;
                            bone.localPosition=new Vector3(x,top[k],0);
                            int a=Max(0,k-1),b=Min(count-1,k+1);
                            float rise=(top[b]-top[a])*(count-1)/(b-a);
                            float across=k==0||k==count-1?-.41f:span;
                            bone.localRotation=Quaternion.FromToRotation(Vector3.right,new Vector3(across,rise,0));
                            bone.localScale=new Vector3(Sqrt(span*span+rise*rise),1,width/.15f);
                        }
                        var cloth=rail.gameObject.AddComponent<SkinnedMeshRenderer>();
                        cloth.sharedMesh=textile;
                        cloth.sharedMaterial=material;
                        cloth.SetPropertyBlock(cotton);
                        cloth.rootBone=rail;
                        cloth.bones=links;
                        cloth.quality=SkinQuality.Bone2;
                        cloth.localBounds=new Bounds(Vector3.up*.2f,new Vector3(1.2f,1,width*1.3f));
                    }
                }
            }finally{Object.Destroy(sample);}
        }
    }
}

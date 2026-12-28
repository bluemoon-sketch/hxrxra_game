using UnityEngine;

namespace Ponyeo {
    // A rippling muscular tube, a rolled lip and an inward-facing ring of teeth.
    internal sealed class SurgeonSucker {
        const int Segments=36,Sides=36,Rings=Segments+7;
        readonly Vector3[] vertices=new Vector3[Rings*Sides];
        readonly GameObject root;
        readonly Mesh mesh;
        readonly Material flesh,teeth;
        public SurgeonSucker(Transform parent){
            root=new GameObject("Suction proboscis");
            root.transform.SetParent(parent,false);
            mesh=new Mesh{name="Surgeon sucker"};
            mesh.MarkDynamic();
            mesh.vertices=vertices;
            mesh.subMeshCount=2;
            var tris=new int[(Rings-1)*Sides*6];
            for(int i=0;i<tris.Length/6;i++){
                int j=i%Sides==Sides-1?i-Sides+1:i+1;
                int a=i*6;
                tris[a]=i;tris[a+1]=j;tris[a+2]=i+Sides;
                tris[a+3]=j;tris[a+4]=j+Sides;tris[a+5]=i+Sides;
            }
            mesh.SetTriangles(tris[..((Rings-3)*Sides*6)],0);
            mesh.SetTriangles(tris[((Rings-3)*Sides*6)..],1);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            flesh=new Material(shader){color=new Color(.247f,.034f,.052f)};
            flesh.SetFloat("_Smoothness",.84f);
            teeth=new Material(shader){color=new Color(.62f,.45f,.33f)};
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials=new[]{flesh,teeth};
            root.SetActive(false);
        }
        public void Pose(Vector3 mouth,Vector3 target,Vector3 side,float t,float bite,float drop){
            float open=Mathf.SmoothStep(0,1,(t-.36f)/.46f)*(1-drop);
            root.SetActive(open>.01f);
            if(!root.activeSelf)return;
            Vector3 axis=(target-mouth).normalized;
            var tip=Vector3.Lerp(mouth,target,open*(.56f+.45f*bite+.022f*Mathf.Sin(8*t)))+
                (side*.054f+Vector3.up*.046f*Mathf.Sin(12*t))*open*(1-bite);
            Vector3 Point(float u)=>Vector3.Lerp(mouth-axis*.055f,tip,u)+
                (side*(-.025f+.033f*Mathf.Cos(8*u-9*t))+Vector3.up*(.066f*Mathf.Sin(7*u-6*t)-.013f))*
                (open*Mathf.Sin(Mathf.PI*u)*(1-.67f*bite));
            for(int i=0;i<Rings;i++){
                float u=Mathf.Min(1,i/(float)Segments);
                var center=Point(u);
                var tangent=(Point(u+.01f)-Point(u-.01f)).normalized;
                var a=Vector3.Cross(tangent,side).normalized;
                var b=Vector3.Cross(tangent,a);
                float r=.029f+.0031f*Mathf.Sin(i*2.22f-t*8)+.0045f*Mathf.Cos(14*u-t*6);
                int ring=i-Segments;
                for(int j=0;j<Sides;j++){
                    float q=2*Mathf.PI*j/Sides;
                    float radius=ring switch{1=>.058f,2=>.069f,3=>.063f,4=>.046f,5=>j%3==1?.032f:.043f,6=>.029f,_=>r};
                    float depth=ring switch{1=>.014f,2=>.03f,3=>.048f,4=>.051f,5=>j%3==1?.066f:.04f,6=>.004f,_=>0};
                    var v=center+open*(tangent*depth+(a*Mathf.Cos(q)+b*Mathf.Sin(q))*radius);
                    vertices[i*Sides+j]=root.transform.InverseTransformPoint(v);
                }
            }
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
        }
        public void Dispose(){
            Object.Destroy(root);Object.Destroy(mesh);Object.Destroy(flesh);Object.Destroy(teeth);
        }
    }
}

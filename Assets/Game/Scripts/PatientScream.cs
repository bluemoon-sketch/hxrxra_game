using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // WardPatient has a single rigid skull. Fit an inner mouth to the lip seam
    // on the cutscene double, with the lower arch following the jaw.
    sealed class PatientScream {
        readonly GameObject mouth;
        readonly Mesh mesh;
        readonly Material material;
        readonly Texture2D palette;
        public PatientScream(Transform head){
            mouth=new GameObject("Scream");
            mouth.transform.SetParent(head,false);
            mouth.layer=head.root.gameObject.layer;
            mesh=new Mesh{name="Patient jaw"};
            var vertices=new List<Vector3>();
            var delta=new List<Vector3>();
            var faces=new List<int>();
            var uv=new List<Vector2>();
            palette=new Texture2D(6,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            palette.SetPixels(new[]{new Color(.007f,.003f,.005f),new Color(.09f,.021f,.019f),
                new Color(.16f,.052f,.036f),new Color(.11f,.071f,.066f),
                new Color(.16f,.12f,.089f),new Color(.56f,.49f,.39f)});
            palette.Apply(false,true);
            // Coordinates in millimetres along the slanted mouth, under the nose.
            void Point(float x,float y,float depth,float swatch){
                var side=new Vector3(-.93f,.34f,.11f);
                var up=new Vector3(.33f,.66f,.68f);
                var normal=new Vector3(-.18f,-.67f,.72f);
                var rest=new Vector3(57,-135,271)+side*x+normal*(depth+.17f*x-.004f*x*x);
                vertices.Add(.001f*rest);
                delta.Add(.001f*up*(y-14));
                uv.Add(new Vector2((swatch+.5f)/6,.5f));
            }
            void Join(int a,int b){
                faces.Add(a);faces.Add(b);faces.Add(a+1);
                faces.Add(a+1);faces.Add(b);faces.Add(b+1);
            }
            // Join the upper and lower lips with a recessed throat.
            for(int i=0;i<=44;i++){
                float u=(i-22)/22f,x=u*42;
                float h=Sqrt(1-u*u),top=37*h-2*Cos(9*u),bottom=-36*h+2*Sin(5*u);
                int n=vertices.Count;
                Point(x,top+6,-3,3);Point(x,top+2,6,2);Point(x,top-3,5,1);
                Point(x,top*.58f,2,0);Point(x,bottom*.52f,2,0);
                Point(x,bottom+3,5,1);Point(x,bottom,6,2);Point(x,bottom-5,-4,3);
                if(i>0)for(int j=0;j<7;j++)Join(n-8+j,n+j);
            }
            foreach(int sign in new[]{1,-1}){
                for(int i=0;i<8;i++){
                    float x=(i-3.5f)*8.9f;
                    float baseY=sign*34*Sqrt(1-x*x/1764);
                    float tip=baseY-sign*(9+2*Sin(i*9.3f+sign)+(i==1||i==6?3:0));
                    int n=vertices.Count;
                    for(int k=-1;k<=1;k++){
                        float d=6.5f-2*Abs(k);
                        Point(x+4.4f*k,baseY,d,4);
                        Point(x+3.5f*k,tip+k*sign,d+1,5-.3f*Abs(k)-.012f*Abs(x)-(sign<0?.22f:0));
                        if(k>=0)Join(n+2*k,n+2*k+2);
                    }
                }
            }
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            restShape=vertices.ToArray();
            opening=delta.ToArray();
            pose=new Vector3[vertices.Count];
            mesh.normals=System.Array.ConvertAll(restShape,v=>new Vector3(-.18f,-.67f,.72f).normalized);
            material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap",palette);
            material.SetFloat("_Cull",0);
            material.SetFloat("_Smoothness",.08f);
            mouth.AddComponent<MeshFilter>().sharedMesh=mesh;
            var jaw=mouth.AddComponent<MeshRenderer>();
            jaw.sharedMaterial=material;
            jaw.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mouth.SetActive(false);
        }
        readonly Vector3[] restShape,opening,pose;
        public void Pose(float amount){
            if(mouth.activeSelf!=(amount>.05f))mouth.SetActive(amount>.05f);
            if(amount<=.05f)return;
            for(int i=0;i<pose.Length;i++)pose[i]=restShape[i]+opening[i]*amount;
            mesh.vertices=pose;
        }
        public void Release(){
            Object.Destroy(mesh);Object.Destroy(palette);Object.Destroy(material);
        }
    }
}

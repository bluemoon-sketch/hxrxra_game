using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    // The shader expands six consecutive vertex IDs per billboard or ribbon segment.
    // Keep these with the actor so the camera can render them through the normal transparent pass.
    sealed class PatientParticles {
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly int[] indices;
        int active;
        public PatientParticles(Transform parent,Material material,int capacity){
            var go=new GameObject("Patient FX");
            go.transform.SetParent(parent,false);
            int n=capacity*6;
            indices=new int[n];
            for(int i=0;i<n;i++)indices[i]=i;
            mesh=new Mesh{name="Patient FX",vertices=new Vector3[n]};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.sharedMaterial=material;
            renderer.enabled=false;
        }
        public void Draw(int quads,Vector3 center,MaterialPropertyBlock props=null){
            if(active!=quads){
                mesh.SetIndices(indices,0,quads*6,MeshTopology.Triangles,0,false);
                active=quads;
            }
            renderer.transform.position=center;
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*14);
            renderer.SetPropertyBlock(props);
            renderer.enabled=true;
        }
        public void Hide()=>renderer.enabled=false;
        public void Release(){
            if(renderer)Object.Destroy(renderer.gameObject);
            Object.Destroy(mesh);
        }
    }
}

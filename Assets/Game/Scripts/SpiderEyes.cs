using UnityEngine;

namespace Ponyeo {
    // The scanned face is tilted even in bind pose. Project in its own
    // millimetre coordinates so seams, neck motion and actor scale don't move the pupils.
    [DisallowMultipleComponent, DefaultExecutionOrder(10000)]
    public sealed class SpiderEyes : MonoBehaviour {
        static readonly int Face = Shader.PropertyToID("_SpiderFace");
        static readonly int Enabled = Shader.PropertyToID("_SpiderEyes");
        static readonly int Orbit = Shader.PropertyToID("_SpiderOrbit");
        Texture2D orbit;
        SkinnedMeshRenderer skin;
        Transform head;
        Matrix4x4 headToFace;
        MaterialPropertyBlock props;

        void Awake(){
            skin=GetComponent<SkinnedMeshRenderer>();
            var bones=skin.bones;
            int index=System.Array.FindIndex(bones,b=>b&&b.name=="Head");
            if(index<0){enabled=false;return;}
            orbit=Resources.Load<Texture2D>("SpiderOrbit");
            if(!orbit){enabled=false;return;}
            head=bones[index];
            var origin=new Vector3(-.035794f,1.448694f,.603166f);
            var face=Matrix4x4.TRS(origin,NeuroSpiderScare.faceFrame,Vector3.one*.001f);
            headToFace=face.inverse*skin.sharedMesh.bindposes[index].inverse;
            props=new MaterialPropertyBlock();
        }

        void LateUpdate(){
            skin.GetPropertyBlock(props);
            props.SetTexture(Orbit,orbit);
            props.SetFloat(Enabled,1);
            props.SetMatrix(Face,headToFace*head.worldToLocalMatrix);
            skin.SetPropertyBlock(props);
        }

        void OnDisable(){
            if(!skin||props==null)return;
            skin.GetPropertyBlock(props);
            props.SetFloat(Enabled,0);
            skin.SetPropertyBlock(props);
        }
    }
}

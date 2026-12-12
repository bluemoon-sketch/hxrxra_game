using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ponyeo {
    // Both sinks share a coplanar pane. Render only the pair in the occupied room.
    [DefaultExecutionOrder(300)]
    public sealed class WashroomMirror : MonoBehaviour {
        public Camera source;
        public Renderer panes;
        public Camera reflection;
        RenderTexture target;
        MaterialPropertyBlock properties;
        readonly Plane[] planes=new Plane[6];
        readonly UniversalRenderPipeline.SingleCameraRequest request=new();
        const float Left=-15.432f,Right=-13.128f,Bottom=1.165f,Top=2.197f;
        void LateUpdate(){
            if(!source||!panes||!source.enabled)return;
            Vector3 eye=source.transform.position;
            float surface=eye.z>=5?5.288f:.288f;
            float distance=eye.z-surface;
            if(eye.x> -9||eye.x< -16||distance<.06f||distance>4.82f)return;
            GeometryUtility.CalculateFrustumPlanes(source,planes);
            var bounds=new Bounds(new Vector3((Left+Right)*.5f,(Bottom+Top)*.5f,surface),new Vector3(Right-Left,Top-Bottom,.02f));
            if(!GeometryUtility.TestPlanesAABB(planes,bounds))return;
            if(!target){
                target=new RenderTexture(1024,464,24,RenderTextureFormat.ARGB32){wrapMode=TextureWrapMode.Clamp};
                request.destination=target;
                properties=new MaterialPropertyBlock();
                properties.SetTexture("_Reflection",target);
                properties.SetVector("_Bounds",new Vector4(Left,Bottom,Right-Left,Top-Bottom));
                panes.SetPropertyBlock(properties);
            }
            // Window projection from the reflected eye. The mirror itself is the near plane.
            reflection.transform.SetPositionAndRotation(new Vector3(eye.x,eye.y,surface-distance),Quaternion.identity);
            reflection.clearFlags=CameraClearFlags.SolidColor;
            reflection.backgroundColor=source.backgroundColor;
            reflection.cullingMask=(source.cullingMask|(1<<9))&~(1<<12);
            reflection.useOcclusionCulling=false;
            reflection.nearClipPlane=distance;reflection.farClipPlane=distance+12;
            reflection.projectionMatrix=Matrix4x4.Frustum(Left-eye.x,Right-eye.x,Bottom-eye.y,Top-eye.y,distance,distance+12);
            RenderPipeline.SubmitRenderRequest(reflection,request);
        }
        void OnDisable(){
            if(panes)panes.SetPropertyBlock(null);
            if(target){target.Release();Destroy(target);}
        }
    }
}

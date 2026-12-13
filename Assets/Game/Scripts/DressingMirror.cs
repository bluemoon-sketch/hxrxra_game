using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ponyeo {
    [DefaultExecutionOrder(310)]
    public sealed class DressingMirror : MonoBehaviour {
        // The glass is at local z=0 and its UVs span the outer frame, from the reflected eye.
        const float Width=.55f, Height=1.75f;
        readonly Plane[] planes=new Plane[6];
        readonly UniversalRenderPipeline.SingleCameraRequest request=new();
        Camera source, reflected;
        Renderer panel;
        RenderTexture image;

        public void Bind(Camera view,Renderer surface){
            source=view;
            panel=surface;
        }

        void LateUpdate(){
            if(!source||!source.enabled||source.cullingMask==0||!panel||!panel.enabled)return;
            Vector3 local=transform.InverseTransformPoint(source.transform.position);
            float distance=-local.z;
            if(distance<.03f)return;
            GeometryUtility.CalculateFrustumPlanes(source,planes);
            if(!GeometryUtility.TestPlanesAABB(planes,panel.bounds))return;

            if(!reflected){
                var eye=new GameObject("Dressing mirror reflection");
                eye.transform.SetParent(transform,false);
                reflected=eye.AddComponent<Camera>();
                reflected.enabled=false;
                reflected.useOcclusionCulling=false;
                reflected.clearFlags=CameraClearFlags.SolidColor;
                reflected.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            }
            if(!image){
                image=new RenderTexture(384,1216,24,RenderTextureFormat.ARGB32){
                    name="Bedroom reflection",wrapMode=TextureWrapMode.Clamp
                };
                request.destination=image;
                var block=new MaterialPropertyBlock();
                block.SetTexture("_Reflection",image);
                panel.SetPropertyBlock(block,1);
            }
            // Look outward from behind the glass. Clipping at the pane excludes the wall behind it.
            reflected.transform.localPosition=new Vector3(local.x,local.y,distance);
            reflected.transform.localRotation=Quaternion.Euler(0,180,0);
            reflected.backgroundColor=source.backgroundColor;
            reflected.cullingMask=(source.cullingMask|(1<<9))&~(1<<12);
            float near=distance+.002f;
            float k=near/distance;
            reflected.nearClipPlane=near;
            reflected.farClipPlane=distance+8;
            reflected.projectionMatrix=Matrix4x4.Frustum(
                (local.x-Width*.5f)*k,(local.x+Width*.5f)*k,
                -local.y*k,(Height-local.y)*k,near,reflected.farClipPlane);
            RenderPipeline.SubmitRenderRequest(reflected,request);
        }

        void OnDisable(){
            if(panel)panel.SetPropertyBlock(null,1);
            request.destination=null;
            if(image){
                image.Release();
                if(Application.isPlaying)Destroy(image);
                else DestroyImmediate(image);
                image=null;
            }
        }
    }
}

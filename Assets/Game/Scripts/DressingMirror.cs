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
        MaterialPropertyBlock properties;
        public bool CloseUp {get;set;}

        public void Bind(Camera view,Renderer surface){
            source=view;
            panel=surface;
        }

        void LateUpdate(){
            if(!source||!source.enabled||!panel||!panel.enabled||!panel.gameObject.activeInHierarchy||
                (source.cullingMask&(1<<panel.gameObject.layer))==0)return;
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
                FlashbackRoom.SetBedroomRenderer(reflected,true);
                reflected.useOcclusionCulling=false;
                reflected.clearFlags=CameraClearFlags.SolidColor;
                var data=reflected.GetUniversalAdditionalCameraData();
                data.renderPostProcessing=false;
                // The mirror samples the finished reflection, never an opaque-pass copy.
                data.requiresColorTexture=false;
            }
            // In the portrait shot only the upper part of the glass is on screen.
            // Spend the texture resolution on that portion instead of the whole mirror.
            float bottom=CloseUp?.97f:0;
            float span=CloseUp?.55f:Height;
            int width=CloseUp?1024:384;
            if(!image||image.width!=width){
                if(image){image.Release();Destroy(image);}
                image=new RenderTexture(width,CloseUp?1024:1216,24,RenderTextureFormat.ARGB32){
                    name="Bedroom reflection",wrapMode=TextureWrapMode.Clamp
                };
                request.destination=image;
                properties??=new MaterialPropertyBlock();
                properties.SetTexture("_Reflection",image);
                properties.SetVector("_VerticalUV",new Vector4(Height/span,-bottom/span,0,0));
                panel.SetPropertyBlock(properties,1);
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
                (bottom-local.y)*k,(bottom+span-local.y)*k,near,reflected.farClipPlane);
            RenderPipeline.SubmitRenderRequest(reflected,request);
        }

        void OnDisable(){
            if(panel)panel.SetPropertyBlock(null,1);
            properties?.Clear();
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

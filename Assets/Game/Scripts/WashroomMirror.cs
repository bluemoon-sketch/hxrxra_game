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
        internal const float Surface=.288f;
        internal static float PaneX(int pane)=>pane==0?-14.95f:-13.61f;

        // The two vanity walls share the same trim. The wall collider ends at .09 m,
        // but the dispensers and light above the glass project as far as .366 m.
        // Clip the camera arm only, leaving the player and mirror reflection unchanged.
        internal static float CameraLimit(Vector3 origin,Vector3 direction,float distance,float radius){
            if(origin.x-distance-radius>Right+.16f||origin.z-distance-radius>5.37f)return distance;
            var fixtures=new Bounds();
            fixtures.SetMinMax(new Vector3(Left-.02f,.85f,.09f),new Vector3(Right+.16f,Top+.11f,Surface+.08f));
            fixtures.Expand(2*radius);
            var ray=new Ray(origin,direction);
            for(int i=0;i<2;i++){
                if(fixtures.IntersectRay(ray,out float hit)&&hit>=0)distance=Mathf.Min(distance,hit);
                fixtures.center+=Vector3.forward*5;
            }
            return distance;
        }
        internal float bloodX,grin,tears;
        internal bool closeUp;
        Transform head;
        Renderer body;
        Material[] normal,haunted;
        Material face;
        Quaternion rest;
        bool tilted;

        internal void PrepareFace(Transform skull,Renderer skin){
            head=skull;
            body=skin;
            normal=skin.sharedMaterials;
            haunted=skin.sharedMaterials;
            face=new Material(Resources.Load<Shader>("MirrorGrin"));
            if(normal.Length>0 && normal[0].shader.name=="Horora/Head"){
                face.mainTexture=normal[0].mainTexture;
                face.SetFloat("_Fitted",1);
                haunted[0]=face;
                return;
            }
            face.mainTexture=normal[1].mainTexture;
            face.SetTexture("_FaceMap",normal[1].GetTexture("_FaceMap"));
            face.SetTexture("_ActorLUT",normal[1].GetTexture("_ActorLUT"));
            haunted[1]=face;
        }
        internal void EndCloseUp(){
            RestoreHead();
            grin=tears=0;
            closeUp=false;
            if(face)Destroy(face);
            face=null;
        }
        void RestoreHead(){
            if(tilted&&head)head.localRotation=rest;
            tilted=false;
        }
        void Update()=>RestoreHead();
        void RenderPane(){
            if(!face||grin<=0){
                RenderPipeline.SubmitRenderRequest(reflection,request);
                return;
            }
            // Skinning runs after LateUpdate. Hold the pose for this frame only,
            // while the source camera is in first person, then restore before animation.
            rest=head.localRotation;
            tilted=true;
            try{
                face.SetFloat("_Grin",grin);
                face.SetFloat("_Tears",tears);
                body.sharedMaterials=haunted;
                head.rotation=Quaternion.Euler(3*grin,0,8*grin+4*tears)*head.rotation;
                // Use metres in head space, independent of the imported rig scale.
                face.SetMatrix("_WorldToHead",Matrix4x4.TRS(head.position,head.rotation,Vector3.one).inverse);
                RenderPipeline.SubmitRenderRequest(reflection,request);
            }finally{
                body.sharedMaterials=normal;
            }
        }
        void LateUpdate(){
            if(!source||!panes||!source.enabled||!panes.enabled||!panes.gameObject.activeInHierarchy||
                (source.cullingMask&(1<<panes.gameObject.layer))==0)return;
            Vector3 eye=source.transform.position;
            float surface=eye.z>=5?5+Surface:Surface;
            float distance=eye.z-surface;
            if(eye.x> -9||eye.x< -16||distance<.06f||distance>4.82f)return;
            GeometryUtility.CalculateFrustumPlanes(source,planes);
            var bounds=new Bounds(new Vector3((Left+Right)*.5f,(Bottom+Top)*.5f,surface),new Vector3(Right-Left,Top-Bottom,.02f));
            if(!GeometryUtility.TestPlanesAABB(planes,bounds))return;
            int width=closeUp?1792:1024;
            if(!target||target.width!=width){
                // Preserve depth and SSAO. The reflection shaders don't sample camera opaque color.
                reflection.GetUniversalAdditionalCameraData().requiresColorTexture=false;
                if(target){target.Release();Destroy(target);}
                target=new RenderTexture(width,closeUp?1008:464,24,RenderTextureFormat.ARGB32){wrapMode=TextureWrapMode.Clamp};
                request.destination=target;
                properties??=new MaterialPropertyBlock();
                properties.SetTexture("_Reflection",target);
                properties.SetVector("_Bounds",new Vector4(Left,Bottom,Right-Left,Top-Bottom));
            }
            // During the push-in spend the render pixels on the part of the glass on screen.
            float l=Left,r=Right,b=Bottom,t=Top;
            if(closeUp){
                for(int i=0;i<4;i++){
                    var ray=source.ViewportPointToRay(new Vector3(i%2,i/2,0));
                    if(ray.direction.z>=-.05f){l=Left;r=Right;b=Bottom;t=Top;break;}
                    var p=ray.GetPoint((surface-ray.origin.z)/ray.direction.z);
                    l=i==0?p.x:Mathf.Min(l,p.x);r=i==0?p.x:Mathf.Max(r,p.x);
                    b=i==0?p.y:Mathf.Min(b,p.y);t=i==0?p.y:Mathf.Max(t,p.y);
                }
            }
            properties.SetVector("_Window",new Vector4(l,b,r-l,t-b));
            properties.SetFloat("_BloodX",surface==Surface?bloodX:0);
            panes.SetPropertyBlock(properties);
            // Window projection from the reflected eye. The mirror itself is the near plane.
            reflection.transform.SetPositionAndRotation(new Vector3(eye.x,eye.y,surface-distance),Quaternion.identity);
            reflection.clearFlags=CameraClearFlags.SolidColor;
            reflection.backgroundColor=source.backgroundColor;
            reflection.cullingMask=(source.cullingMask|(1<<9))&~(1<<12);
            reflection.useOcclusionCulling=false;
            reflection.nearClipPlane=distance;reflection.farClipPlane=distance+12;
            reflection.projectionMatrix=Matrix4x4.Frustum(l-eye.x,r-eye.x,b-eye.y,t-eye.y,distance,distance+12);
            RenderPane();
        }
        void OnDisable(){
            EndCloseUp();
            if(panes)panes.SetPropertyBlock(null);
            properties?.Clear();
            request.destination=null;
            if(target){target.Release();Destroy(target);target=null;}
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Ponyeo {
    // Apply to the live player image before the HUD, never mirrors or item previews.
    internal class PlayerViewPass : ScriptableRenderPass {
        protected readonly Camera view;
        internal readonly Material fx;
        internal bool active;
        readonly int pass;

        internal PlayerViewPass(Camera camera,string resource,int pass=0){
            view=camera;
            this.pass=pass;
            var shader=Resources.Load<Shader>(resource);
            if(!shader||!shader.isSupported)return;
            fx=new Material(shader);
            renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture=true;
            RenderPipelineManager.beginCameraRendering+=Enqueue;
        }
        void Enqueue(ScriptableRenderContext context,Camera camera){
            if(active&&camera==view&&fx)camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame){
            var buffers=frame.Get<UniversalResourceData>();
            if(buffers.isActiveTargetBackBuffer)return;
            var src=buffers.activeColorTexture;
            var desc=graph.GetTextureDesc(src);
            desc.name=fx.name;
            desc.clearBuffer=false;
            var dst=graph.CreateTexture(desc);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src,dst,fx,pass),passName:desc.name);
            buffers.cameraColor=dst;
        }
        public void Release(){
            RenderPipelineManager.beginCameraRendering-=Enqueue;
            if(fx)Object.Destroy(fx);
        }
    }
}

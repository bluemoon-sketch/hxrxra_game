using UnityEngine;

namespace Ponyeo {
    // The face atlas carries the original fringe's shadow even when the fringe is hidden.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class HororaParts : MonoBehaviour {
        public SkinnedMeshRenderer face;
        public SkinnedMeshRenderer scalpFill;
        public SkinnedMeshRenderer bangs;
        public Transform twinTails;
        public SkinnedMeshRenderer outfit;
        public Mesh originalBangs;
        static readonly int HideShadow=Shader.PropertyToID("_HideFringeShadow");
        MaterialPropertyBlock properties;

        void OnEnable()=>RefreshParts();
        void LateUpdate()=>RefreshParts();

        public void RefreshParts() {
            // Only draw the two closures when the original roots are not installed.
            if(scalpFill) {
                bool covered=twinTails && twinTails.gameObject.activeInHierarchy;
                if(scalpFill.forceRenderingOff!=covered)scalpFill.forceRenderingOff=covered;
            }
            if(!face)return;
            bool visible=bangs && bangs.enabled && bangs.gameObject.activeInHierarchy &&
                         bangs.sharedMesh && bangs.sharedMesh==originalBangs;
            if(visible && properties==null)return;
            properties??=new MaterialPropertyBlock();
            face.GetPropertyBlock(properties);
            float hide=visible?0:1;
            if(properties.GetFloat(HideShadow)!=hide) {
                properties.SetFloat(HideShadow,hide);
                face.SetPropertyBlock(properties);
            }
            if(visible)properties=null;
        }
    }
}

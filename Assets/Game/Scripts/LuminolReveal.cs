using UnityEngine;

namespace Ponyeo {
    [DefaultExecutionOrder(340)]
    internal sealed class LuminolReveal : MonoBehaviour {
        static readonly int Torch=Shader.PropertyToID("_Torch");
        HospitalTour tour;
        Renderer ink;
        MaterialPropertyBlock props;

        internal void Bind(HospitalTour owner){
            tour=owner;
            ink=GetComponent<Renderer>();
            props=new MaterialPropertyBlock();
        }

        void LateUpdate(){
            var player=tour?tour.player:null;
            var lamp=player?player.flashlight:null;
            bool lit=lamp&&player.lightOn&&lamp.isActiveAndEnabled&&lamp.intensity>0
                &&tour.level==1&&!tour.InFlashback;
            ink.enabled=lit;
            if(!lit)return;
            var pos=lamp.transform.position;
            props.SetVector(Torch,new Vector4(pos.x,pos.y,pos.z,Mathf.Min(1,lamp.intensity)));
            ink.SetPropertyBlock(props);
        }

        void OnDisable(){
            if(ink)ink.enabled=false;
        }
    }
}

using UnityEngine;
namespace Ponyeo {
    public sealed class FailingLamp:MonoBehaviour {
        public Renderer lens;
        public Light pool,halo;
        public int circuit;
        float power,spill,next;
        Color color;
        MaterialPropertyBlock props;
        static readonly float[][] intervals={new[]{4.12f,7.45f,5.36f,8.3f,4.65f},new[]{6.78f,4.25f,8.16f,5.4f}};
        int pulse;
        void Awake(){
            power=pool.intensity;spill=halo.intensity;
            color=lens.sharedMaterial.GetColor("_BaseColor");
            props=new MaterialPropertyBlock();
            next=Time.time+1.5f+circuit*2.1f;
        }
        public void Level(float value){
            pool.intensity=power*value;halo.intensity=spill*value;
            props.SetColor("_BaseColor",Color.Lerp(new Color(.065f,.065f,.056f),color,value));
            lens.SetPropertyBlock(props);
        }
        void Update(){
            float t=Time.time-next;
            if(t<0)return;
            if(t>.82f){
                Level(1);
                var times=intervals[circuit];
                next=Time.time+times[pulse];
                pulse=(pulse+1)%times.Length;
                return;
            }
            Level(t<.12f?.015f:t<.23f?.63f:t<.45f?0:t<.6f?.86f:t<.69f&&circuit==0?.12f:.95f);
        }
        void OnDisable(){if(props!=null)Level(1);}
    }
}

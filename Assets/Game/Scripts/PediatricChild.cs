using UnityEngine;

namespace Ponyeo {
    // The same animated girl appears in both rooms. Keep the mask in head space
    // so it follows her even at the extreme angle of the look-back pose.
    internal sealed class PediatricChild : MonoBehaviour {
        internal Animation clips;
        internal AudioSource voice;
        internal Transform head;
        internal float eyes {
            get=>glow;
            set {glow=value;if(value==0)skin.SetPropertyBlock(null);}
        }
        float glow;
        MaterialPropertyBlock mask;
        SkinnedMeshRenderer skin;
        AudioClip[] steps;
        float nextFoot;
        int foot;

        internal static PediatricChild Spawn(Transform floor,Vector3 point,Quaternion facing){
            var model=Instantiate(Resources.Load<GameObject>("PediatricChild"),point,facing,floor);
            return model.AddComponent<PediatricChild>();
        }
        void Awake(){
            mask=new MaterialPropertyBlock();
            skin=GetComponent<SkinnedMeshRenderer>();
            head=System.Array.Find(skin.bones,b=>b.name=="Head");
            clips=GetComponent<Animation>();
            clips.cullingType=AnimationCullingType.AlwaysAnimate;
            voice=gameObject.AddGameAudio();
            voice.spatialBlend=.88f;
            voice.minDistance=3.5f;
            voice.maxDistance=15;
            voice.rolloffMode=AudioRolloffMode.Linear;
            voice.dopplerLevel=0;
            steps=new AudioClip[3];
            for(int i=0;i<steps.Length;i++)steps[i]=Resources.Load<AudioClip>("WardAudio/Steps/HororaStep"+i);
        }
        internal void Act(string clip,float speed=1,float fade=.055f){
            var state=clips[clip];
            state.time=0;
            state.speed=speed;
            clips.CrossFade(clip,fade);
        }
        internal void RunTo(Vector3 next){
            var dir=next-transform.position;
            if(dir.sqrMagnitude<.000001f)return;
            transform.SetPositionAndRotation(next,Quaternion.LookRotation(dir));
            if(Time.time<nextFoot)return;
            voice.PlayOneShot(steps[foot++%steps.Length],.36f);
            nextFoot=Time.time+.135f;
        }
        void LateUpdate(){
            if(eyes==0)return;
            mask.SetFloat("_PetalEyes",eyes);
            mask.SetMatrix("_PetalHead",head.worldToLocalMatrix);
            skin.SetPropertyBlock(mask);
        }
    }
}

using UnityEngine;

namespace Ponyeo {
    // The drum stays on the desk. Only the platform, horses and canopy turn.
    internal sealed class PediatricMusicBox : MonoBehaviour {
        [SerializeField] Transform carousel;
        [SerializeField] AudioClip melody;

        Renderer drum,top;
        AudioSource source;
        Quaternion startRotation;
        bool playing,paused;

        internal Bounds Area {
            get {
                var area=drum.bounds;
                area.Encapsulate(top.bounds);
                return area;
            }
        }

        void Awake(){
            drum=GetComponent<Renderer>();
            top=carousel.GetComponent<Renderer>();
            source=gameObject.AddGameAudio();
            source.playOnAwake=false;
            source.clip=melody;
            source.spatialBlend=1;
            source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=1.5f;
            source.maxDistance=8;
            source.volume=.62f;
        }

        internal void Toggle(){
            if(playing){
                Stop();
                return;
            }
            startRotation=carousel.localRotation;
            source.Play();
            playing=true;
        }

        void Update(){
            if(!playing)return;
            if(Time.timeScale==0){
                if(!paused)source.Pause();
                paused=true;
                return;
            }
            if(paused){
                source.UnPause();
                paused=false;
            }
            if(!source.isPlaying){
                playing=false;
                return;
            }

            // Follow the audio clock. Let the last notes ring as the spring winds down.
            float t=source.time;
            const float slowDown=1.6f;
            float tail=Mathf.Max(0,t-(melody.length-slowDown));
            float degrees=54f*(t-tail*tail/(2*slowDown));
            carousel.localRotation=startRotation*Quaternion.AngleAxis(degrees,Vector3.up);
        }

        void Stop(){
            if(source)source.Stop();
            playing=paused=false;
        }

        void OnDisable()=>Stop();
    }
}

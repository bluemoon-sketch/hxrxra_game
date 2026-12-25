using UnityEngine;

namespace Ponyeo {
    // The drum stays on the desk. Only the platform, horses and canopy turn.
    internal sealed class PediatricMusicBox : MonoBehaviour {
        [SerializeField] Transform carousel;
        [SerializeField] AudioClip melody;

        Renderer drum,top;
        AudioSource source;
        Quaternion startRotation;
        const float normalVolume=.38f;
        bool playing,paused,muffled;
        internal bool Winding=>playing&&source.loop&&source.clip!=melody;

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
        }

        internal void Toggle(){
            if(playing){
                Stop();
                return;
            }
            StartTune(melody,false);
        }

        internal void PlayFromHall(){
            if(!playing)StartTune(melody,true,18f);
        }
        internal void WindUp()=>StartTune(Resources.Load<AudioClip>("Foley/PediatricWarp"),true);
        internal void Jam(){
            muffled=true;
            source.PlayOneShot(Resources.Load<AudioClip>("Foley/PediatricCatch"),1.2f);
        }

        void StartTune(AudioClip clip,bool loop,float range=8f){
            startRotation=carousel.localRotation;
            paused=muffled=false;
            source.volume=normalVolume;
            source.maxDistance=range;
            source.clip=clip;
            source.loop=loop;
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
            if(muffled)source.volume=Mathf.MoveTowards(source.volume,.065f,Time.deltaTime*1.5f);
            // Follow the audio clock. Let the last notes ring as the spring winds down.
            playing=source.isPlaying;
            float t=playing?source.time:source.clip.length;
            if(source.loop&&source.clip==melody){
                // Keep the carousel aligned when the corridor tune repeats.
                float turns=Mathf.Round(melody.length*54f/360f);
                Turn(360f*turns*t/melody.length);
                return;
            }
            if(source.loop){
                // One complete number of turns per loop. A dragging spring catches twice.
                float angle=1440*t/source.clip.length;
                angle-=11*Mathf.SmoothStep(0,1,(t-1.48f)/.7f)+19*Mathf.SmoothStep(0,1,(t-4.74f)/1.1f);
                angle+=30*Mathf.SmoothStep(0,1,(t-6f)/10f);
                Turn(angle);
                return;
            }
            const float slowDown=1.6f;
            float tail=Mathf.Max(0,t-(melody.length-slowDown));
            float degrees=54f*(t-tail*tail/(2*slowDown));
            Turn(degrees);
        }

        // The ponies face counterclockwise when viewed from above.
        void Turn(float degrees)=>carousel.localRotation=startRotation*Quaternion.AngleAxis(degrees,Vector3.down);

        internal void Stop(){
            if(source)source.Stop();
            playing=paused=false;
        }

        void OnDisable()=>Stop();
    }
}

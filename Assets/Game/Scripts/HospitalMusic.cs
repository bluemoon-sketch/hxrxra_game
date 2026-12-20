using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const float bedroomGain=titleMusicGain*.55f;
        const float chaseGain=titleMusicGain*.8f;
        const float chaseFadeSeconds=4.5f;
        AudioSource bedroomMusic,chaseMusic;
        [System.NonSerialized] WardMonster[] firstFloorActors;
        bool chaseActive;
        float chaseFrom,chaseElapsed;

        static AudioSource MusicLoop(GameObject owner,string resource,float gain){
            var clip=Resources.Load<AudioClip>(resource);
            if(!clip)return null;
            var source=owner.AddGameAudio(SoundBus.BGM);
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.loop=true;
            source.volume=gain;
            source.clip=clip;
            source.Play();
            return source;
        }
        static void PauseMusic(AudioSource source,bool pause){
            if(!source)return;
            if(pause)source.Pause();else source.UnPause();
        }
        static void StopMusic(ref AudioSource source){
            if(!source)return;
            source.Stop();
            Destroy(source);
            source=null;
        }

        bool WardPursuit(){
            if(level>1||level==1&&upperActors==null||!Entered||onTitle||InFlashback||ending||WardenBattle)return false;
            if(thoracicHunter)return true;
            // Include actors activated later by the emergency room and lounge events.
            firstFloorActors??=floors[0].GetComponentsInChildren<WardMonster>(true);
            foreach(var actor in level==1?upperActors:firstFloorActors)
                if(actor&&actor.isActiveAndEnabled&&!actor.showcase&&actor.voice!=WardVoice.Warden
                    &&!actor.Stunned&&(actor.Pursuing||actor.SearchingForPlayer))return true;
            return false;
        }
        void UpdateChaseMusic(){
            if(paused&&!ending)return;
            bool wanted=WardPursuit();
            if(wanted!=chaseActive){
                chaseActive=wanted;
                if(wanted&&!chaseMusic)chaseMusic=MusicLoop(gameObject,"WardAudio/FirstFloorChase",0);
                if(!chaseMusic)return;
                // Reverse from the current level without restarting the track.
                chaseFrom=chaseMusic.volume;
                chaseElapsed=0;
            }
            if(!chaseMusic||chaseElapsed>=chaseFadeSeconds)return;
            chaseElapsed+=ending?Time.unscaledDeltaTime:Time.deltaTime;
            chaseMusic.volume=Mathf.SmoothStep(chaseFrom,wanted?chaseGain:0,chaseElapsed/chaseFadeSeconds);
            if(!wanted&&chaseElapsed>=chaseFadeSeconds)StopMusic(ref chaseMusic);
        }
    }
}

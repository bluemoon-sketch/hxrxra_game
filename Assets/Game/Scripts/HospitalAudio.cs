using UnityEngine;
using UnityEngine.Audio;

namespace Ponyeo {
    internal enum SoundBus { Master, BGM, Effects, Ambience }

    internal static class HospitalAudio {
        internal const int BgmLevel=35,EffectsLevel=80,AmbienceLevel=70;
        static AudioMixer mixer;
        static readonly AudioMixerGroup[] groups=new AudioMixerGroup[4];
        static AudioMixer Mixer=>mixer?mixer:mixer=Resources.Load<AudioMixer>("HospitalAudio");

        // Mix after the authored source volumes, spatial attenuation and scripted fades.
        internal static float VolumeDb(SoundBus bus,int value){
            if(value<=0)return -80f;
            int reference=bus switch{
                SoundBus.BGM=>BgmLevel,
                SoundBus.Effects=>EffectsLevel,
                SoundBus.Ambience=>AmbienceLevel,
                _=>100
            };
            // These reference levels preserve the original mix independently of the slider defaults.
            float gain=value/(float)reference;
            if(value>reference){
                float maximum=bus==SoundBus.BGM?1.5f:1.25f;
                gain=Mathf.Lerp(1f,maximum,Mathf.InverseLerp(reference,100,value));
            }
            if(bus==SoundBus.Effects)gain*=2f;
            return 20f*Mathf.Log10(gain);
        }
        internal static void SetVolume(SoundBus bus,int value){
            Mixer.SetFloat(bus.ToString(),VolumeDb(bus,value));
        }
        internal static void Route(this AudioSource source,SoundBus bus){
            int i=(int)bus;
            if(!groups[i])groups[i]=Mixer.FindMatchingGroups(bus.ToString())[0];
            source.outputAudioMixerGroup=groups[i];
        }
        internal static AudioSource AddGameAudio(this GameObject owner,SoundBus bus=SoundBus.Effects){
            var source=owner.AddComponent<AudioSource>();
            source.Route(bus);
            return source;
        }
    }
}

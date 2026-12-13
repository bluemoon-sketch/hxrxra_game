using UnityEngine;
using UnityEngine.Audio;

namespace Ponyeo {
    internal enum SoundBus { Master, BGM, Effects, Ambience }

    internal static class HospitalAudio {
        static AudioMixer mixer;
        static readonly AudioMixerGroup[] groups=new AudioMixerGroup[4];
        static AudioMixer Mixer=>mixer?mixer:mixer=Resources.Load<AudioMixer>("HospitalAudio");

        // Mix after the authored source volumes, spatial attenuation and scripted fades.
        internal static void SetVolume(SoundBus bus,int value){
            float reference=bus==SoundBus.Effects?80f:100f;
            float db=value<=0?-80f:20f*Mathf.Log10(value/reference);
            Mixer.SetFloat(bus.ToString(),db);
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

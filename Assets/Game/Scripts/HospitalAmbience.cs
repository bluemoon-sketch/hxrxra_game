using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public bool Indoors=>inside;
        AudioSource roomTone,detail;
        AudioClip[] distant;
        AudioClip thunder;
        float nextDetail,roomGain;
        int lastDetail=-1,ambientFloor=-1;
        bool wasInside;

        AudioSource AmbienceSource(){
            var source=gameObject.AddGameAudio(SoundBus.Ambience);
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.priority=180;
            return source;
        }

        void StartAmbience(){
            AudioClip Clip(string name)=>Resources.Load<AudioClip>("WardAudio/"+name);
            if(!player.view.TryGetComponent<HospitalLimiter>(out _))
                player.view.gameObject.AddComponent<HospitalLimiter>();
            weather.Route(SoundBus.Ambience);
            cues.Route(SoundBus.Effects);
            phoneRing.Route(SoundBus.Effects);
            weather.clip=Clip("Courtyard");
            weather.volume=.58f;
            weather.loop=true;
            weather.Play();
            roomTone=AmbienceSource();
            roomTone.clip=Clip("NightWard");
            roomTone.volume=0;
            roomTone.loop=true;
            roomTone.Play();
            detail=AmbienceSource();
            thunder=Clip("Thunder");
            distant=new[]{Clip("Relay"),Clip("Pipe"),Clip("Drain"),Clip("Trolley"),Clip("StairDoor"),Clip("CallBell")};
        }

        void AmbienceFrame(float dt){
            if(!roomTone)StartAmbience();
            wet=Mathf.MoveTowards(wet,inside?(level==0?.11f:0):1,dt*.65f);
            float gain=openingDoor?.39f:player.Combo>0?.64f:1f;
            rainGain=Mathf.MoveTowards(rainGain,gain,dt*(gain<rainGain?3.6f:.48f));
            weather.volume=.58f*wet*rainGain;
            roomGain=Mathf.MoveTowards(roomGain,inside?1:0,dt*.69f);
            roomTone.volume=.27f*roomGain*(Hidden?.58f:1f)*Mathf.Lerp(.65f,1,rainGain);
            if(ambientFloor!=level||inside!=wasInside){
                ambientFloor=level;
                wasInside=inside;
                nextDetail=Random.Range(4.5f,8.5f);
                roomTone.pitch=1f-.027f*level;
            }
            float volume=detail.clip==thunder?.32f*wet:.17f*roomGain;
            detail.volume=volume*rainGain*(Hidden?.55f:1f);
            if(BlockInput||player.Combo>0||detail.isPlaying)return;
            nextDetail-=dt;
            if(nextDetail>0)return;
            if(inside){
                // Pick from every cue except the last one, without a retry loop.
                int n=distant.Length;
                lastDetail=lastDetail<0?Random.Range(0,n):(lastDetail+Random.Range(1,n))%n;
                detail.clip=distant[lastDetail];
            }else detail.clip=thunder;
            detail.volume=inside?.17f:.32f;
            detail.panStereo=Random.Range(-.76f,.76f);
            detail.pitch=Random.Range(.91f,1.06f);
            detail.Play();
            nextDetail=inside?Random.Range(7,17):Random.Range(17,32);
        }
    }
}

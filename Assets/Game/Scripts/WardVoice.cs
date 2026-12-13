using UnityEngine;

namespace Ponyeo {
    public enum WardVoice { WardPatient, Crawler, Matron, Warden }

    public sealed partial class WardMonster {
        public WardVoice voice;
        AudioSource throat;
        AudioClip[] moans,attacks;
        AudioClip contactSound;
        AudioClip rattle,rushCry;
        AudioSource alertVoice;
        AudioClip roar,answer;
        AudioSource pounding;
        float nextRoar;
        int lastMoan=-1,nextAttack;
        float nextMoan;
        bool fading,voicePaused;

        void PrepareVoice(){
            if(!throat){
                throat=gameObject.AddComponent<AudioSource>();
                throat.playOnAwake=false;
                throat.spatialBlend=1;
                throat.dopplerLevel=0;
                throat.rolloffMode=AudioRolloffMode.Linear;
                throat.minDistance=showcase?9f:3.8f;
                throat.maxDistance=17;
                throat.spread=38;
            }
            // A Unity script reload can restore a missing array as an empty one.
            if(moans?.Length!=3||attacks?.Length!=2||!contactSound){
                AudioClip Clip(string suffix)=>Resources.Load<AudioClip>("WardAudio/"+voice+suffix);
                moans=new[]{Clip("IdleA"),Clip("IdleB"),Clip("IdleC")};
                attacks=new[]{Clip("AttackA"),Clip("AttackB")};
                contactSound=Clip("Impact");
            }
            nextMoan=Random.Range(.2f,.55f);
            if(voice==WardVoice.Matron&&!showcase){
                rattle=Resources.Load<AudioClip>("WardAudio/MatronRattle");
                rushCry=Resources.Load<AudioClip>("WardAudio/MatronRush");
                contactSound=Resources.Load<AudioClip>("WardAudio/MatronBite");
                if(!alertVoice){
                    roar=Resources.Load<AudioClip>("WardAudio/MatronRoarA");
                    answer=Resources.Load<AudioClip>("WardAudio/MatronRoarB");
                    alertVoice=gameObject.AddComponent<AudioSource>();
                    alertVoice.playOnAwake=false;
                    alertVoice.spatialBlend=.72f;
                    alertVoice.rolloffMode=AudioRolloffMode.Linear;
                    alertVoice.minDistance=5;
                    alertVoice.maxDistance=19;
                    alertVoice.dopplerLevel=0;
                }
            }
            voicePaused=fading=false;
        }
        void Roar(bool first){
            if(!alertVoice)return;
            if(throat.clip==rattle||lastMoan>=0&&throat.clip==moans[lastMoan])throat.Stop();
            alertVoice.clip=first?roar:answer;
            alertVoice.volume=first?1f:.89f;
            alertVoice.pitch=first?1f:Random.Range(.89f,1.03f);
            alertVoice.Play();
            nextRoar=alertVoice.clip.length/alertVoice.pitch+Random.Range(1.65f,2.65f);
        }
        void QuietRoar(){
            if(alertVoice)alertVoice.Stop();
            nextRoar=2.7f;
        }
        void MatronCry(bool rush){
            if(rush)QuietRoar();
            fading=false;
            throat.clip=rush?rushCry:rattle;
            throat.pitch=rush?1:Random.Range(.83f,1.08f);
            throat.volume=rush?.94f:.53f;
            throat.Play();
            nextMoan=Random.Range(4.2f,7.3f);
        }
        void OnDisable(){
            ClearDoors();
            if(throat)throat.Stop();
            if(alertVoice)alertVoice.Stop();
        }
        void Vocalize(bool attack){
            fading=false;
            if(attack){
                // The recorded sweep peaks at 50.5% of this species' attack animation.
                throat.clip=attacks[nextAttack];
                nextAttack=1-nextAttack;
                throat.pitch=1;
                throat.volume=.54f;
            }else{
                lastMoan=lastMoan<0?Random.Range(0,3):(lastMoan+Random.Range(1,3))%3;
                throat.clip=moans[lastMoan];
                throat.pitch=Random.Range(.965f,1.035f);
                throat.volume=tour&&!tour.Entered?.22f:.43f;
            }
            throat.Play();
            nextMoan=Random.Range(6.2f,11.5f);
        }
        void VoiceMotion(string motion){
            // The four gallery animations run together. Give each a turn at the microphone.
            if(showcase){
                int cycle=sample/Samples.Length;
                if(cycle%4!=(int)voice)return;
                if(motion=="Idle")Vocalize(false);
                if(motion=="Attack")Vocalize(true);
                return;
            }
            if(motion=="Attack")Vocalize(true);
            else if(motion=="Fall"||motion.StartsWith("Hit")||
                    ((Motion=="Attack"||Motion=="DuckAttack")&&!contact))fading=true;
        }
        void VoiceFrame(float dt){
            if(dt<=0){
                if(!voicePaused){throat.Pause();if(alertVoice)alertVoice.Pause();if(pounding)pounding.Pause();voicePaused=true;}
                return;
            }
            if(voicePaused){throat.UnPause();if(alertVoice)alertVoice.UnPause();if(pounding)pounding.UnPause();voicePaused=false;}
            if(alertVoice&&Pursuing){
                nextRoar-=dt;
                if(nextRoar<=0&&!Biting&&!WindingUp&&!Charging&&!Resting&&doorTime<0&&tour&&!tour.BlockInput)
                    Roar(false);
            }else if(alertVoice&&alertVoice.isPlaying){
                alertVoice.volume=Mathf.MoveTowards(alertVoice.volume,0,dt*4.8f);
                if(alertVoice.volume<=0)alertVoice.Stop();
            }
            if(showcase)return;
            if(fading){
                throat.volume=Mathf.MoveTowards(throat.volume,0,dt*12);
                if(throat.volume<=0){throat.Stop();fading=false;}
            }
            if(Stunned||Pursuing||attacking||!tour||!tour.Indoors)return;
            if(tour.BlockInput&&!tour.Hidden&&(tour.Entered||tour.opening&&tour.opening.Active))return;
            if(Motion is not ("Idle" or "Walk" or "Crouch" or "DuckWalk"))return;
            nextMoan-=dt;
            if(nextMoan<=0&&!throat.isPlaying){
                if(voice==WardVoice.Matron&&Random.value<.65f)MatronCry(false);
                else Vocalize(false);
            }
        }
    }
}

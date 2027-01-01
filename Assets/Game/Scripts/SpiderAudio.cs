using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        AudioClip spiderRake, spiderPrime, spiderClamp, spiderLift, spiderDrop, spiderDeath;
        AudioClip spiderBite, spiderBitePull, spiderLand;
        void PrepareSpiderSounds(){
            AudioClip Get(string name)=>Resources.Load<AudioClip>("WardAudio/Spider"+name);
            spiderRake=Get("Rake");
            spiderPrime=Get("Prime");
            spiderClamp=Get("Clamp");
            spiderLift=Get("Lift");
            spiderDrop=Get("Drop");
            spiderDeath=Get("Death");
            spiderBite=Get("Bite");
            spiderBitePull=Get("BitePull");
            spiderLand=Get("Land");
            spiderClicks=new[]{Get("Nip0"),Get("Nip1"),Get("Nip2")};
            silkRush=Get("SilkRush");
        }

        // The two sweeps and the leap have different wind-ups. Keep pitch fixed
        // so the crest in each recording meets its own contact frame.
        void SpiderMotionVoice(string motion){
            AudioClip cue=motion switch {
                "AttackScythe"=>attacks[0],
                "AttackPounce"=>attacks[1],
                "AttackPin"=>spiderRake,
                "AttackWeb"=>spiderPrime,
                "AttackBite"=>spiderClamp,
                "Ascend"=>spiderLift,
                "Descend"=>spiderDrop,
                "HitHeavy" when HP<=0=>spiderDeath,
                _=>null
            };
            if(!cue){
                if(motion.StartsWith("Hit"))fading=true;
                return;
            }
            fading=false;
            throat.clip=cue;
            throat.pitch=1;
            throat.volume=motion switch {
                "AttackWeb"=>.42f, "AttackBite"=>.47f, "Descend"=>.54f, _=>.61f
            };
            if(tour&&!tour.SoundPathOpen(transform.position))throat.volume*=.12f;
            throat.Play();
            nextMoan=7;
        }
    }

    internal sealed partial class SpiderNest {
        AudioClip crack, hatch, spit, alert;
        float nextAlert;
        readonly AudioClip[] chirps=new AudioClip[3], feet=new AudioClip[3], nips=new AudioClip[3];
        readonly AudioSource[] skitters=new AudioSource[6];
        readonly float[] nextFeet=new float[6];
        float nextNip;
        int nip;

        void PrepareNestSounds(){
            AudioClip Get(string name)=>Resources.Load<AudioClip>("WardAudio/Spider"+name);
            crack=Get("Crack");
            hatch=Get("Hatch");
            spit=Get("Spit");
            alert=Get("Alert");
            for(int i=0;i<3;i++){
                chirps[i]=Get("Chirp"+i);
                feet[i]=Get("Scuttle"+i);
                nips[i]=Get("Nip"+i);
            }
            sound=new GameObject("Silk and egg sacs").AddGameAudio();
            sound.transform.SetParent(transform,false);
            sound.playOnAwake=false;
            sound.spatialBlend=.84f;
            sound.rolloffMode=AudioRolloffMode.Linear;
            sound.minDistance=4.5f;
            sound.maxDistance=18;
            sound.dopplerLevel=0;
            sound.clip=Resources.Load<AudioClip>("WardAudio/Silk");
        }
        internal void AlertSound(Vector3 pos){
            if(Time.time<nextAlert||!tour.SoundPathOpen(pos))return;
            nextAlert=Time.time+5;
            sound.transform.position=pos+Vector3.up;
            sound.pitch=1;
            sound.PlayOneShot(alert,.48f);
        }
        internal void LandingSound(Vector3 pos,AudioClip impact){
            sound.transform.position=pos;
            sound.pitch=1;
            sound.PlayOneShot(impact,tour.SoundPathOpen(pos)?.54f:.07f);
        }
        internal void EggSound(bool opening){
            // One shared low transient at the closest sac. Six identical cracks
            // on the same frame would sum coherently at the listener.
            var pos=tour.player.transform.position;
            var closest=eggs[0];
            foreach(var egg in eggs)
                if((egg.position-pos).sqrMagnitude<(closest.position-pos).sqrMagnitude)closest=egg;
            sound.transform.position=closest.position+Vector3.up*.34f;
            sound.Stop();
            sound.pitch=1;
            sound.PlayOneShot(opening?hatch:crack,(opening?.46f:.32f)*(tour.SoundPathOpen(closest.position)?1:.12f));
            nextNip=0;
        }
        void Emerge(int i,Transform root){
            var src=skitters[i];
            if(!src){
                skitters[i]=src=root.gameObject.AddGameAudio();
                src.playOnAwake=false;
                src.spatialBlend=1;
                src.rolloffMode=AudioRolloffMode.Linear;
                src.dopplerLevel=0;
                src.minDistance=2.6f;
                src.maxDistance=14;
            }
            src.pitch=.886f+i*.048f;
            src.volume=tour.SoundPathOpen(root.position)?1:.12f;
            src.PlayOneShot(chirps[i%3],.175f);
            nextFeet[i]=.21f+.049f*i;
        }
        void Scuttle(int i,float age){
            if(age<nextFeet[i]||age>4.83f)return;
            var src=skitters[i];
            src.volume=tour.SoundPathOpen(src.transform.position)?1:.12f;
            src.PlayOneShot(feet[(i+(int)(age*5))%3],.128f);
            nextFeet[i]=age+.36f+.029f*i;
        }
        AudioClip Nip(float age){
            // Keep every damage event, but separate the short tooth clicks.
            if(age<nextNip)return null;
            nextNip=age+.094f;
            return nips[nip++%3];
        }
        internal void PauseNestSounds(bool pause){
            void Set(AudioSource src){
                if(!src||!src.isActiveAndEnabled)return;
                if(pause)src.Pause();else src.UnPause();
            }
            Set(sound);
            foreach(var src in skitters)Set(src);
        }
    }
}

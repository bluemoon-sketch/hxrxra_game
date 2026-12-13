using UnityEngine;

namespace Ponyeo {
    // Each layer alternates independently, so misses don't advance the impact variation.
    internal sealed class StrikeAudio {
        internal const float SwingGain=.34f;
        sealed class Pair {
            readonly AudioClip a,b;
            bool second;
            public Pair(string name){
                a=Resources.Load<AudioClip>("Foley/"+name+"A");
                b=Resources.Load<AudioClip>("Foley/"+name+"B");
            }
            public void Play(AudioSource source,float volume){
                if(!source)return;
                source.PlayOneShot(second?b:a,volume);
                second=!second;
            }
        }

        sealed class Stroke {
            public readonly Pair air,hit;
            public readonly float lead;
            public Stroke(string name,float lead){
                air=new Pair(name+"Air");
                hit=new Pair(name+"Hit");
                this.lead=lead;
            }
        }

        // Lead times line up each recording's fastest pass just before contact.
        readonly Stroke punch=new("Punch",.116f),kick=new("Kick",.166f);
        readonly Stroke bar=new("Bar",.148f),cutter=new("Cutter",.148f),slam=new("Heavy",.19f);
        readonly Pair wall=new("WallHit"),clang=new("Clang");
        Stroke current;
        bool pending,heavy,metal;

        public void Begin(int tool,bool strong){
            heavy=strong;
            metal=tool!=0;
            current=metal?(strong?slam:tool==1?bar:cutter):(strong?kick:punch);
            pending=true;
        }

        public void Swing(AudioSource source,float remaining){
            if(!pending||remaining>current.lead)return;
            pending=false;
            current.air.Play(source,heavy?.42f:SwingGain);
        }

        public void Impact(AudioSource source,bool body){
            var sound=body?current.hit:metal?clang:wall;
            sound.Play(source,heavy?.76f:.66f);
        }
    }
}

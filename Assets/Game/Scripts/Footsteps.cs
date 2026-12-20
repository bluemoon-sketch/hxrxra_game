using UnityEngine;

namespace Ponyeo {
    // Each gait has two contacts per animation cycle. Follow the clip, including
    // speed changes, and require real movement so a blocked actor stays quiet.
    [System.Serializable]
    internal sealed class Footsteps {
        AudioSource source;
        AudioClip[] samples;
        Vector3 previous;
        bool walking,paused;
        int halfCycle,previousSample=-1;
        float nextContact;
        static readonly System.Random variation=new();

        internal void Prepare(GameObject actor,string bank,bool spatial){
            if(!source){
                source=actor.AddGameAudio();
                source.playOnAwake=false;
                source.spatialBlend=spatial?1:0;
                source.dopplerLevel=0;
                source.rolloffMode=AudioRolloffMode.Linear;
                source.minDistance=3;
                source.maxDistance=16;
                source.spread=20;
            }
            if(samples==null||samples.Length!=6||!samples[0]){
                samples=new AudioClip[6];
                for(int i=0;i<samples.Length;i++)
                    samples[i]=Resources.Load<AudioClip>("WardAudio/Steps/"+bank+"Step"+i);
            }
            previous=actor.transform.position;
            walking=paused=false;
            nextContact=0;
        }
        internal void Stop(){
            if(source)source.Stop();
        }
        internal bool Contact(Vector3 position,Animation animation,string gait,bool halfCycleStance=false){
            var travel=position-previous;
            previous=position;
            travel.y=0;
            float dt=Time.deltaTime;
            if(paused!=(dt<=0)){
                paused=!paused;
                if(paused)source.Pause();else source.UnPause();
            }
            if(paused)return false;
            if(gait is not ("Walk" or "Run" or "Sneak" or "DuckWalk")||!animation||
               !animation.IsPlaying(gait)||travel.sqrMagnitude<.0064f*dt*dt||travel.sqrMagnitude>1.44f){
                walking=false;
                return false;
            }
            var clip=animation[gait];
            // In reverse the contact is at the other end of the stance.
            float offset=clip.speed<0&&!halfCycleStance?(gait=="Run"?.35f:.6f):0;
            int half=Mathf.FloorToInt((clip.normalizedTime-offset)*2);
            bool hit=!walking||half!=halfCycle;
            walking=true;
            halfCycle=half;
            return hit&&Time.time>=nextContact;
        }
        internal void Play(float gain,float pitch){
            int index=variation.Next(previousSample<0?samples.Length:samples.Length-1);
            if(previousSample>=0&&index>=previousSample)index++;
            previousSample=index;
            source.pitch=pitch*(.972f+.056f*(float)variation.NextDouble());
            source.PlayOneShot(samples[index],gain);
            nextContact=Time.time+.095f;
        }
    }
    public partial class HororaPlayer {
        Footsteps footfalls=new();
        void PlayerSteps(){
            if(tour.InBedroom||!footfalls.Contact(transform.position,animationPlayer,Stepping?null:locomotion))return;
            bool sneak=locomotion=="Sneak",run=locomotion=="Run";
            float gain=run ? .32f*.70f : (sneak ? .075f : .22f)*.30f;
            footfalls.Play(tour.InFlashback?gain*.64f:gain,sneak?.92f:run?1.04f:1);
        }
    }
    public sealed partial class WardMonster {
        Footsteps footfalls=new();
        void MonsterSteps(){
            if(showcase||!tour||!tour.player||!footfalls.Contact(transform.position,clips,Motion,Upper&&RegularPatient))return;
            var target=tour.player.transform.position;
            if((target-transform.position).sqrMagnitude>19*19)return;
            float gain=voice switch{
                WardVoice.Crawler=>.31f,
                WardVoice.Matron=>.4f,
                WardVoice.Warden=>.58f,
                _=>.35f
            };
            if(!Clear(target,.8f))gain*=tour.SoundPathOpen(transform.position)?.59f:.17f;
            bool run=Motion=="Run";
            footfalls.Play(run?gain:gain*.76f,run?1.025f:.97f);
        }
    }
}

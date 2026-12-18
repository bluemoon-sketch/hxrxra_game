using UnityEngine;

namespace Ponyeo {
    // Each sample is left in world space so the wake stays on the floor as the actor accelerates.
    sealed class CastRush {
        // CastRush.shader uses five quads per flying chip (one shadow) plus 24 dust puffs.
        const int Count=48, Burst=48*5+24;
        readonly Vector4[] marks=new Vector4[Count];
        readonly Transform root;
        readonly Material material;
        readonly PatientParticles particles;
        readonly Transform leftFoot,rightFoot;
        readonly AudioClip scrape,fracture;
        readonly AudioSource sound;
        Vector3 impact;
        int count,stance;
        bool paused,dragging;
        float last,lastScrape,brokenAt;
        public CastRush(Transform root){
            this.root=root;
            material=new Material(Resources.Load<Shader>("CastRush"));
            particles=new PatientParticles(root,material,Burst+Count*8);
            leftFoot=root.Find("Hip/LegL0/LegL0Mid/LegL0Tip");
            rightFoot=root.Find("Hip/LegR0/LegR0Mid/LegR0Tip");
            scrape=Resources.Load<AudioClip>("Foley/CastScrape");
            fracture=Resources.Load<AudioClip>("Foley/CastTileBreak");
            var emitter=new GameObject("Cast floor contact");
            emitter.transform.SetParent(root,false);
            sound=emitter.AddGameAudio();
            sound.playOnAwake=false;
            sound.spatialBlend=1;
            sound.dopplerLevel=0;
            sound.rolloffMode=AudioRolloffMode.Linear;
            sound.minDistance=2.6f;
            sound.maxDistance=12;
        }
        public void Reset(){
            last=lastScrape=-10;
            brokenAt=-10;
            count=0;
            stance=-1;
            sound.Stop();
            dragging=paused=false;
            particles.Hide();
        }
        void Mark(Vector3 p,bool foot){
            if(count>=Count)return;
            // Negative timestamps distinguish the wider boot puffs in CastRush.shader.
            marks[count++]=new Vector4(p.x,root.position.y+.025f,p.z,foot?-1-Time.time:Time.time);
            last=Time.time;
            if(!foot)lastScrape=last;
        }
        public void Draw(Transform wrist,float t,float start,float end,bool moving){
            if(paused!=(Time.deltaTime<=0)){
                paused=!paused;
                if(paused)sound.Pause();else sound.UnPause();
            }
            if(paused)return;
            float now=Time.time;
            if(moving){
                // DriveFeet plants the right and left foot alternately at 0.15 clip-second intervals.
                // The shorter runs skip whole pairs, so never emit the skipped steps.
                int step=Mathf.FloorToInt((t-start+.0001f)/.15f);
                if(step!=stance){
                    stance=step;
                    var ankle=step%2==0?rightFoot:leftFoot;
                    Mark(ankle.position+root.forward*.055f,true);
                    Mark(ankle.position-root.forward*.048f,true);
                }
            }
            bool scrapeFloor=moving&&t<end-.08f&&wrist.position.y<root.position.y+.32f;
            if(scrapeFloor){
                sound.transform.position=wrist.position;
                sound.volume=.21f*Mathf.Lerp(.35f,1,Mathf.Clamp01((end-.08f-t)/.06f));
                if(!dragging){
                    sound.clip=scrape;
                    sound.Play();
                }
                if(now-lastScrape>=.022f)Mark(wrist.position,false);
            }else if(dragging){
                sound.Stop();
            }
            dragging=scrapeFloor;
            // Pin the burst to the last floor contact, even as the fist and actor move on.
            if(t>=end-.08f&&brokenAt<0){
                brokenAt=now;
                impact=wrist.position;
                impact.y=root.position.y+.006f;
                sound.transform.position=impact;
                sound.clip=fracture;
                sound.volume=.43f;
                sound.Play();
                material.SetVector("_Origin",impact);
                material.SetVector("_Forward",root.forward);
            }
            if(brokenAt>=0&&now-brokenAt<1.46f)sound.transform.position=impact;
            if(now-brokenAt>1.46f&&now-last>.64f){particles.Hide();return;}
            material.SetVectorArray("_Marks",marks);
            if(brokenAt<0)material.SetVector("_Forward",root.forward);
            material.SetVector("_Timing",new Vector4(now,brokenAt<0?-1:now-brokenAt,brokenAt,0));
            particles.Draw(Burst+count*8,root.position);
        }
        public void Release(){
            if(sound){
                sound.Stop();
                Object.Destroy(sound.gameObject);
            }
            particles.Release();
            Object.Destroy(material);
        }
    }
}

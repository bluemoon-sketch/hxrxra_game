using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class WardMonster {
        AudioClip[] spiderClicks;
        AudioClip silkRush;

        void SpiderLanding(){
            if(spiderLand)throat.PlayOneShot(spiderLand,.68f);
        }

        // Only called after damage was accepted.
        void SpiderImpact(float side,bool heavy,bool rapid){
            var player=tour.player;
            var point=player.transform.position+Vector3.up*(player.Crouched?.68f:1.04f);
            var eye=player.view?(player.view.transform.position-point).normalized:-transform.forward;
            point+=eye*.245f+transform.right*(side*.105f);
            nest.ClawImpact(point,eye,side,heavy);
            var click=spiderClicks[rapid?spiderBeat%3:2];
            if(click)tour.cues.PlayOneShot(click,heavy?.56f:rapid?.35f:.28f);
            if(heavy&&spiderClamp)tour.cues.PlayOneShot(spiderClamp,.35f);
            if(!tour.InSequence)player.SpiderKick(side,heavy,rapid);
        }
    }

    public partial class HororaPlayer {
        Transform clawChest,clawHead;
        float clawTime=-10,clawDirection,clawDuration,clawWeight;
        internal void SpiderKick(float side,bool heavy,bool rapid){
            KickHitCamera(heavy?34:rapid?19:22,side);
            if(!visual||ultimate||hp<=0)return;
            if(!clawChest){
                var bones=visual.GetComponentsInChildren<Transform>();
                clawChest=System.Array.Find(bones,b=>b.name=="Chest");
                clawHead=System.Array.Find(bones,b=>b.name=="Head");
            }
            clawTime=Time.time;
            clawDirection=side;
            clawDuration=heavy?.34f:rapid?.19f:.24f;
            clawWeight=heavy?1:rapid?.57f:.72f;
        }
        // Let the ribs take the impact before the head follows. Never move the player capsule.
        internal void PoseClawRecoil(){
            float age=Time.time-clawTime;
            if(age>=clawDuration||!clawChest||!clawHead||tour.InSequence||ultimate||hp<=0||hitDuration<=0)return;
            float u=age/clawDuration;
            float Ease(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,u));
            float snap=clawWeight*Ease(-.07f,.17f)*(1-Ease(.17f,.66f));
            float settle=clawWeight*Ease(.29f,.63f)*(1-Ease(.63f,1));
            float follow=clawWeight*Ease(.045f,.29f)*(1-Ease(.29f,.89f));
            clawChest.rotation=Quaternion.AngleAxis(10*settle-15*snap,transform.right)
                *Quaternion.AngleAxis(clawDirection*(17*snap-8*settle),transform.up)
                *Quaternion.AngleAxis(clawDirection*9*snap,transform.forward)*clawChest.rotation;
            clawHead.rotation=Quaternion.AngleAxis(9*snap-14*follow+6*settle,transform.right)
                *Quaternion.AngleAxis(clawDirection*(16*follow-9*snap),transform.up)*clawHead.rotation;
        }
    }

    internal sealed partial class SpiderNest {
        SilkLayer slash;
        readonly WardMonster.Swipe[] claws={new(),new()};
        float cutStart=-10;
        Vector3 wound,cutAxis,cutAcross;
        bool finisher;

        // Sample each attacking tip independently. Time-based decay prevents a
        // six-hit combo from leaving a solid sheet between alternating legs.
        internal void Swipe(int mask,Vector3 left,Vector3 right,float strength=1,float airborne=0,Vector3 abdomen=default,Vector3 forward=default){
            if(airborne<=0&&mask==0&&claws[0].count==0&&claws[1].count==0){slash?.Hide();return;}
            slash??=new SilkLayer(transform,silk,"Claw silk");
            slash.Begin();
            if(airborne>0){
                // Silk pulled off the abdomen during flight snaps back at touchdown.
                var side=Vector3.Cross(Vector3.up,forward);
                for(int i=-1;i<=1;i++){
                    var start=abdomen+side*(i*.21f);
                    var end=start-(forward*(1.32f-.34f*i)+Vector3.up*(.38f+.16f*i)-side*(i*.26f))*airborne;
                    slash.Thread(start,end,.09f*airborne,.012f*airborne,Pearl(.91f*airborne),6);
                    slash.Thread(start,end+side*.088f,.16f*airborne,.005f*airborne,Pearl(.68f*airborne),6);
                }
            }
            for(int k=0;k<2;k++){
                var track=claws[k];
                if((mask&(1<<k))!=0&&Time.deltaTime>0){
                    var tip=k==0?left:right;
                    if(track.count>0&&Time.time-track.path[0].w>.12f)track.count=0;
                    track.Push(tip,new Vector3(strength,0,0));
                }
                if(track.count==0)continue;
                var path=track.path;
                if(Time.time-path[0].w>=.12f){track.count=0;continue;}
                for(int i=2;i<track.count*2;i+=2){
                    float fade=1-(Time.time-path[i-2].w)/.12f;
                    if(fade<=0)break;
                    Vector3 a=path[i-2],b=path[i];
                    if((a-b).sqrMagnitude>2.25f)break;
                    float width=fade*path[i-1].x;
                    slash.Line(a,b,.062f*width,new Color(.18f,.58f,.83f,.44f*fade));
                    slash.Line(a,b,.016f*width,new Color(1.35f,1.9f,2,.96f*fade));
                    var fringe=Vector3.up*(.051f*width);
                    slash.Line(a+fringe,b+fringe,.006f*width,Pearl(.86f*fade));
                    slash.Line(a-fringe,b-fringe,.004f*width,Pearl(.67f*fade));
                }
            }
            slash.Submit();
        }

        internal void ClawImpact(Vector3 point,Vector3 eye,float side,bool heavy){
            cutStart=Time.time;
            wound=point;
            finisher=heavy;
            var right=Vector3.Cross(Vector3.up,eye).normalized;
            cutAxis=(right*side+Vector3.up*.78f).normalized;
            cutAcross=Vector3.Cross(eye,cutAxis).normalized;
            Burst(point,heavy?1.48f:.92f,true);
        }
        void ClearSpiderStrikes(){
            cutStart=-10;
            foreach(var claw in claws)claw.count=0;
            slash?.Hide();
            System.Array.Clear(shreds,0,shreds.Length);
            spray?.Hide();
        }

        void DrawSpiderStrikes(){
            float cut=(Time.time-cutStart)/(finisher?.21f:.145f);
            if(cut<1){
                float size=finisher?1.55f:1.08f;
                float fade=(1-cut)*(1-cut);
                var streak=cutAxis*(size*(.35f+cut*.24f));
                var hot=new Color(2.4f,1.5f,1.16f,1-cut);
                var glow=new Color(1.48f,.055f,.035f,.88f*fade);
                var cross=cutAcross*(size*.15f*fade);
                spray.Line(wound-cross,wound+cross,.15f*size*fade,glow);
                if(finisher){
                    float flash=Clamp01(1-cut*2.5f);
                    var snap=cutAcross*(.34f+.41f*cut);
                    spray.Taper(wound,wound+snap,.073f*flash,0,hot);
                    spray.Taper(wound,wound-snap*.72f,.055f*flash,0,hot);
                }
                for(int sign=-1;sign<=1;sign+=2){
                    var tip=wound+sign*streak+cutAcross*(.065f*size);
                    var mid=Vector3.Lerp(wound,tip,.48f)-cutAcross*(.042f*size);
                    spray.Taper(wound,mid,size*.112f*fade,size*.052f*fade,glow);
                    spray.Taper(mid,tip,size*.052f*fade,0,glow);
                    spray.Taper(wound,mid,size*.042f*fade,size*.016f*fade,hot);
                    spray.Taper(mid,tip,size*.016f*fade,0,hot);
                }
                // Broken, uneven filaments scatter in the camera-facing plane.
                for(int i=0;i<(finisher?15:9);i++){
                    float angle=i*2.4f;
                    var dir=cutAxis*Cos(angle)+cutAcross*(.72f*Sin(angle));
                    float length=size*(.33f+.15f*Sin(37*i+1))*(.53f+1.36f*cut);
                    var end=wound+dir*length;
                    spray.Taper(Vector3.Lerp(wound,end,.1f+.85f*cut),end,.022f*size*(1-cut),0,
                        i%3==0?hot:new Color(1.4f,.13f,.065f,1-cut));
                }
            }
        }
    }
}

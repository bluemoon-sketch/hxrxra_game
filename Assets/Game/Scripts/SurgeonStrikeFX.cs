using UnityEngine;

namespace Ponyeo {
    // A short world-space history. Stop sampling during recovery so the next
    // wind-up cannot draw a line back through the actor.
    sealed class SurgicalStroke {
        readonly WardMonster.Swipe path=new();
        readonly Material ink;
        readonly MaterialPropertyBlock props=new();
        readonly PatientParticles particles;
        readonly int burstQuads;
        float hitTime=-10;
        Vector3 origin;
        bool sampling;
        public SurgicalStroke(Transform parent,int style){
            ink=new Material(Resources.Load<Shader>("HororaStrike"));
            ink.SetFloat("_Surgical",style);
            ink.SetFloat("_Hostile",1);
            burstQuads=style==7?1:49;
            // Six ribbon quads and two flying fragments per pose, plus the tip glint.
            particles=new PatientParticles(parent,ink,20*8+1);
        }
        public void Trail(Vector3 tip,Vector3 span,bool live,float weight,float glint=0){
            if(live&&!sampling)path.count=0;
            sampling=live;
            if(live&&Time.deltaTime>0)path.Push(tip,span);
            int n=path.count>=2&&Time.time-path.path[0].w<.21f?path.count:0;
            if(n==0&&glint<=0){particles.Hide();return;}
            if(n>0)props.SetVectorArray("_Path",path.path);
            props.SetVector("_Gleam",new Vector4(tip.x,tip.y,tip.z,glint));
            props.SetFloat("_Samples",n);
            props.SetVector("_Stroke",new Vector4(Time.time,path.path[0].w+.025f,weight,0));
            particles.Draw(n*6+1+2*Mathf.Max(0,n-1),tip,props);
        }
        public void Burst(Vector3 point,Vector3 normal,float size,float side=1){
            origin=point;
            hitTime=Time.time;
            props.SetVector("_Hit",new Vector4(point.x,point.y,point.z,hitTime));
            props.SetVector("_Normal",normal);
            props.SetFloat("_CutSide",side);
            props.SetVector("_Stroke",new Vector4(0,-1,size,0));
            DrawBurst();
        }
        public void DrawBurst(){
            float age=Time.time-hitTime;
            if(age>=.43f){particles.Hide();return;}
            var timing=props.GetVector("_Stroke");
            timing.x=age;
            props.SetVector("_Stroke",timing);
            particles.Draw(burstQuads,origin,props);
        }
        public void Release(){particles.Release();Object.Destroy(ink);}
    }

    public sealed partial class WardMonster {
        SurgicalStroke sawSkid,scalpelFX,forcepsFX,sawFX,grabFX,cutHit,previousHit,slamRing;
        Transform sawHand,grabHand;
        PatientParticles tileBurst;
        Material tileDust;
        float tileTime=-10,stepTime=-10;
        Vector4[] rushMarks;
        int stepCount;

        void CutImpactFX(Vector3 target,float side,bool heavy,bool last){
            // The camera looks over Horora's shoulder. Place the flash on the visible
            // edge of her silhouette, and let the last cut's fragments finish falling.
            var player=tour.player;
            var point=target+Vector3.up*((player.Crouched?.71f:1.1f)+(heavy?.10f:0));
            var toward=player.view?(player.view.transform.position-point).normalized:-transform.forward;
            point+=toward*.22f+transform.right*(side*.16f);
            (previousHit,cutHit)=(cutHit,previousHit);
            cutHit??=new SurgicalStroke(transform,6);
            float size=(heavy?.83f:.64f)+(last?.19f:0);
            cutHit.Burst(point,toward,size,side);
        }

        void SurgeonHitFX(Vector3 target){
            SurgeonBurst(target+Vector3.up*(tour.player.Crouched?.72f:1.13f)-transform.forward*.18f,
                Motion is "AttackHeavySaw" or "AttackSawReturn"?.83f:.59f);
        }
        internal void SurgeonBurst(Vector3 point,float size){
            cutHit??=new SurgicalStroke(transform,6);
            cutHit.Burst(point,-transform.forward,size);
        }
        void EnsureTileFX(){
            if(!tileDust){
                rushMarks??=new Vector4[12];
                tileDust=new Material(Resources.Load<Shader>("CastRush"));
                tileBurst=new PatientParticles(transform,tileDust,264+8*rushMarks.Length);
            }
        }
        internal void SurgeonSlamFX(Vector3 tile){
            EnsureTileFX();
            slamRing??=new SurgicalStroke(transform,7);
            slamRing.Burst(tile+Vector3.up*.032f,Vector3.up,1.35f);
            stepCount=0;
            tileTime=Time.time;
            tileDust.SetVector("_Origin",tile);
            tileDust.SetVector("_Forward",transform.forward);
            tileDust.SetVector("_Timing",new Vector4(0,0,tileTime,0));
            tileBurst.Draw(264,tile);
        }
        void ReleaseSurgeonFX(){
            scalpelFX?.Release();forcepsFX?.Release();sawFX?.Release();grabFX?.Release();cutHit?.Release();
            previousHit?.Release();previousHit=null;
            scalpelFX=forcepsFX=sawFX=grabFX=cutHit=null;
            sawSkid?.Release();sawSkid=null;
            slamRing?.Release();slamRing=null;
            tileBurst?.Release();tileBurst=null;
            if(tileDust)Destroy(tileDust);
            tileDust=null;tileTime=stepTime=-10;stepCount=0;
        }
        static readonly Vector3 SawBladeTip=new(.162f,-.68f,.078f);
        void DrawSurgeonFX(){
            previousHit?.DrawBurst();
            cutHit?.DrawBurst();
            sawSkid?.DrawBurst();
            slamRing?.DrawBurst();
            float now=Time.time;
            if(attacking&&RushingSurgeon&&attackTime>ChargeWindup&&cutIndex<chargeCuts.Length&&now-stepTime>.09f){
                EnsureTileFX();
                if(now-stepTime>.6f)stepCount=0;
                if(stepCount<rushMarks.Length){
                    var p=transform.position+transform.right*(stepCount%2==0?.16f:-.16f);
                    rushMarks[stepCount++]=new Vector4(p.x,p.y+.026f,p.z,-1-now);
                    stepTime=now;
                    tileDust.SetVectorArray("_Marks",rushMarks);
                    tileDust.SetVector("_Forward",strikeForward);
                    tileBurst.Draw(264+8*stepCount,p);
                }
            }
            if(tileDust){
                float age=now-tileTime;
                if(age<1.46f||now-stepTime<.6f)tileDust.SetVector("_Timing",new Vector4(now,age<1.46f?age:-1,tileTime,0));
                else tileBurst.Hide();
            }
            bool swing=attacking&&!throwingBottle&&HP>0;
            if(scalpelFX==null){
                if(!swing)return;
                BindUpperBody();
                sawHand=chestJoint.Find("AuxR/AuxRMid/AuxRTip");
                grabHand=chestJoint.Find("AuxL/AuxLMid/AuxLTip");
                scalpelFX=new SurgicalStroke(transform,1);
                forcepsFX=new SurgicalStroke(transform,2);
                sawFX=new SurgicalStroke(transform,3);
                grabFX=new SurgicalStroke(transform,4);
            }
            // Combo clips are retimed by AdvanceSurgeonCombo, including the return stroke.
            float u=swing?clips[Motion].normalizedTime:0;
            bool cross=Motion=="AttackHeavyCross";
            // Local blade ends from the wrist frames in Tools/surgeon_hands.py.
            void Stroke(SurgicalStroke fx,Transform hand,Vector3 end,float width,bool active,float start,float finish){
                var axis=hand.TransformVector(end);
                float flash=active?Mathf.Clamp01(1-Mathf.Abs(u-start)/.072f):0;
                fx.Trail(hand.position+axis,-axis.normalized*width,active&&u>start&&u<finish,width+.28f,flash);
            }
            Stroke(scalpelFX,wrists[0],new Vector3(-.309f,.246f,.071f),.22f,Motion=="AttackScalpel"||cross,.31f,.61f);
            Stroke(forcepsFX,wrists[1],new Vector3(.023f,.586f,.109f),.31f,Motion=="AttackForceps"||cross,cross?.37f:.31f,.64f);
            // Quick chains blend from the previous tool with the saw still hanging low.
            // Skip that lift so the afterimage starts at the crest of the downswing.
            float sawStart=surgeonChain!=null&&!Hunting?.388f:.305f;
            var blade=SawBladeTip;
            if(spotlight){
                float t=attackTime-Touchdown;
                var axis=sawHand.TransformVector(blade);
                sawFX.Trail(sawHand.position+axis,-axis.normalized*.64f,t>-.21f&&t<.055f,1.1f,
                    Mathf.Clamp01(1-Mathf.Abs(t+.17f)/.06f));
            }else if(ChoreographedSaw){
                float t=attackTime-CutAt(Hunting&&attackTime<CutAt(3)+.24f?3:surgeonChain.Length-1);
                var axis=sawHand.TransformVector(blade);
                sawFX.Trail(sawHand.position+axis,-axis.normalized*.61f,t>-.15f&&t<.17f,1.03f,
                    Mathf.Clamp01(1-Mathf.Abs(t+.15f)/.087f));
            }else Stroke(sawFX,sawHand,blade,.58f,Motion is "AttackHeavySaw" or "AttackSawReturn",sawStart,.69f);
            if(surgeonChain==staggerCuts&&swing){
                float t=attackTime-1.35f;
                grabFX.Trail(grabHand.position+grabHand.forward*.09f,Vector3.down*.21f,t>-.21f&&t<.1f,.59f);
            }else Stroke(grabFX,grabHand,new Vector3(-.02f,-.16f,.12f),.24f,Motion=="AttackGrab",.25f,.46f);
        }
    }
}

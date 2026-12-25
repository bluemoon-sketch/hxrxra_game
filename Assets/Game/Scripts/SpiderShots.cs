using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    internal sealed partial class SpiderNest {
        struct Shot {
            public Vector3 start,dir,tip;
            public float range,distance;
            public bool flying;
        }
        struct Shred {
            public Vector3 pos,velocity;
            public float age,life;
            public bool blood;
        }
        readonly Shot[] shots=new Shot[3];
        readonly Shred[] shreds=new Shred[320];
        int cursor;
        SilkLayer spray;
        AudioSource sound;
        internal bool InFlight=>shots[0].flying||shots[1].flying||shots[2].flying;
        internal void Burst(Vector3 pos,float size,bool blood=false){
            for(int i=0;i<36;i++){
                float a=Range(0,PI*2);
                var v=new Vector3(Cos(a),Range(-.38f,1.34f),Sin(a))*Range(.32f,2.4f)*size;
                shreds[cursor++%shreds.Length]=new Shred{pos=pos,velocity=v,life=Range(.21f,.67f),blood=blood};
            }
        }
        void LateUpdate(){
            if(spray==null)return;
            spray.Begin();
            for(int i=0;i<shreds.Length;i++){
                ref var s=ref shreds[i];
                if(s.age>=s.life)continue;
                float dt=Time.deltaTime;
                s.age+=dt;
                s.velocity.y-=dt*(s.blood?8:3.6f);
                s.pos+=s.velocity*dt;
                if(s.pos.y<.03f){s.pos.y=.03f;s.velocity*=.5f;}
                float f=Clamp01(1-s.age/s.life);
                var tip=s.pos-s.velocity*(s.blood?.031f:.078f)*f;
                spray.Line(s.pos,tip,s.blood?.013f:.004f,s.blood?new Color(.29f,.008f,.013f,f):Pearl(f));
            }
            spray.Submit();
        }
        // The same leading claw positions that animate through the contact window
        // shed thin silk streamers. Damage stays on the three authored attacks.
        readonly Vector3[,] clawPath=new Vector3[2,7];
        int trailSamples;
        SilkLayer slash;
        internal void Swipe(bool visible,Vector3 a,Vector3 b){
            if(!visible&&trailSamples==0)return;
            slash??=new SilkLayer(transform,silk,"Claw silk");
            slash.Begin();
            trailSamples=visible?Min(trailSamples+1,7):0;
            for(int side=0;side<2;side++){
                for(int j=trailSamples-1;j>0;j--)clawPath[side,j]=clawPath[side,j-1];
                clawPath[side,0]=side==0?a:b;
                for(int j=1;j<trailSamples;j++){
                    float fade=1-j/7f;
                    var p=clawPath[side,j-1];
                    var q=clawPath[side,j];
                    if((q-p).sqrMagnitude>1)continue;
                    for(int n=0;n<4;n++){
                        float y=n*.026f;
                        slash.Thread(p+Vector3.up*y,q+Vector3.up*(y-.011f),.004f,.008f*fade,Pearl(fade*.78f),2);
                    }
                }
            }
            slash.Submit();
        }

        internal void Shoot(int index,Vector3 pos,Vector3 dir){
            shots[index]=new Shot{start=pos,dir=dir,tip=pos,range=12,flying=true};
            Burst(pos,.39f);
            sound.transform.position=pos;
            sound.pitch=.94f+index*.067f;
            sound.PlayOneShot(sound.clip,.19f);
            sound.PlayOneShot(spit,.38f);
        }
        internal void StopShots(){
            System.Array.Clear(shots,0,shots.Length);
            active.Begin();active.Submit();
        }
        internal bool AdvanceShots(float dt,bool wrapped){
            bool caught=false;
            active.Begin();
            var player=tour.player;
            for(int i=0;i<3;i++){
                ref var shot=ref shots[i];
                if(!shot.flying)continue;
                var dir=shot.dir;
                var old=shot.tip;
                float step=Min(shot.range-shot.distance,dt*8.2f);
                bool wall=Physics.SphereCast(old,.075f,dir,out var hit,step,1,QueryTriggerInteraction.Ignore);
                if(wall)step=hit.distance;
                var p=player.transform.position;
                var near=old+dir*Clamp(Vector3.Dot(p+Vector3.up*.91f-old,dir),0,step);
                var body=p+Vector3.up*Clamp(near.y-p.y,.24f,player.Crouched?.92f:1.45f);
                bool touch=(near-body).sqrMagnitude<.42f*.42f&&!tour.Hidden&&(wrapped||!tour.BlockMonsters)&&player.hp>0
                    &&!Physics.Linecast(near,body,1,QueryTriggerInteraction.Ignore);
                shot.distance+=step;
                shot.tip=touch?near:old+dir*step;
                if(touch||wall||shot.distance>=shot.range){
                    caught|=touch;
                    shot.flying=false;
                    Burst(shot.tip,touch?.95f:.62f);
                    if(wall&&!touch)Splat(hit.point,hit.normal);
                    continue;
                }
                var right=Vector3.Cross(Vector3.up,dir).normalized;
                var up=Vector3.Cross(dir,right);
                var tip=shot.tip;
                float length=Min(2.25f,shot.distance);
                for(int stripe=0;stripe<8;stripe++){
                    Vector3 prev=tip;
                    for(int k=1;k<=14;k++){
                        float f=k/14f;
                        float a=stripe*2.4f+shot.distance*4-11*f;
                        var next=tip-dir*(length*f)+(right*Cos(a)+up*Sin(a))*(.017f+.074f*f)*Sin(f*PI);
                        active.Line(prev,next,.012f*(1-.69f*f),Pearl(.93f*(1-f)));
                        prev=next;
                    }
                }
                float size=.25f*Clamp01(shot.distance*1.7f);
                for(int ring=1;ring<=4;ring++){
                    Vector3 last=default;
                    for(int j=0;j<=22;j++){
                        float angle=j*PI/11+shot.distance*2;
                        var rim=tip+(right*Cos(angle)+up*Sin(angle))*(size*ring*.25f*(1+.17f*Sin(7*angle)+.073f*Cos(3*angle)));
                        rim-=dir*(ring*.029f);
                        if(j>0)active.Line(last,rim,.008f,Pearl(.9f));
                        if(ring==4&&j%2==0){
                            active.Line(tip,rim,.01f,Pearl(.9f));
                            active.Thread(rim,tip-dir*(.29f+.21f*Sin(j)),.034f,.004f,Pearl(.77f),3);
                        }
                        last=rim;
                    }
                }
            }
            active.Submit();
            return caught;
        }
        readonly SilkLayer[] splats=new SilkLayer[6];
        int nextSplat;
        void Splat(Vector3 point,Vector3 normal){
            var index=nextSplat++%splats.Length;
            var layer=splats[index]??=new SilkLayer(transform,silk,"Impact filaments",1);
            layer.Begin();
            var right=Vector3.Cross(normal,Abs(normal.y)>.95f?Vector3.right:Vector3.up).normalized;
            var up=Vector3.Cross(normal,right);
            var center=point+normal*.022f;
            Vector3 prev=default;
            for(int i=0;i<=17;i++){
                float a=i*2*PI/17;
                var end=center+(right*Cos(a)+up*Sin(a))*Range(.18f,.51f);
                layer.Line(center,end,.006f,Pearl(.88f));
                if(i>0)for(int j=1;j<6;j++){
                    var p=Vector3.Lerp(center,prev,j*.15f);
                    var q=Vector3.Lerp(center,end,j*.15f);
                    var mid=Vector3.Lerp(center,(p+q)*.5f,.9f);
                    layer.Line(p,mid,.003f,Pearl(.72f));layer.Line(mid,q,.003f,Pearl(.72f));
                }
                prev=end;
            }
            layer.Submit();
        }
    }
}

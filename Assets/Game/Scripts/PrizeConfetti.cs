using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Both poppers share one canvas mesh. Their clock follows the reward shot.
    internal sealed class PrizeConfetti : MaskableGraphic {
        static readonly Color32[] foil={
            new(255,186,38,255),new(255,224,100,255),new(240,60,111,255),
            new(44,218,210,255),new(102,159,255,255),new(187,110,255,255),
            new(255,103,63,255),new(255,234,165,255)
        };
        struct Piece {
            public Vector2 velocity;
            public float delay,drag,spin,phase,size;
            public Color tint;
        }
        readonly Piece[] pieces=new Piece[264];
        float time;
        protected override void Awake(){
            base.Awake();
            raycastTarget=false;
            var rng=new System.Random();
            float Roll()=>(float)rng.NextDouble();
            for(int i=0;i<pieces.Length;i++){
                float sign=i%2==0?1:-1;
                pieces[i]=new Piece{
                    velocity=new Vector2(sign*(.14f+Roll()*2.3f),1.7f+Roll()*2.78f),
                    delay=(sign<0?.095f:0)+Roll()*.068f,drag=2.6f+Roll(),
                    spin=(Roll()-.5f)*16,phase=Roll()*2*PI,size=.005f+.008f*Roll(),
                    tint=foil[rng.Next(foil.Length)]
                };
            }
        }

        internal void Sample(float t){
            time=t;
            SetVerticesDirty();
        }

        static void Strip(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color near,Color far){
            int i=mesh.currentVertCount;
            mesh.AddVert(a,near,Vector2.zero);
            mesh.AddVert(b,near,Vector2.zero);
            mesh.AddVert(c,far,Vector2.zero);
            mesh.AddVert(d,far,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }

        static void Glint(VertexHelper mesh,Vector2 pos,float r,Color tint){
            var x=Vector2.right*r;
            var y=Vector2.up*r;
            Strip(mesh,pos-x,pos+y*.16f,pos+x,pos-y*.16f,tint,tint);
            Strip(mesh,pos-y*1.3f,pos+x*.13f,pos+y*1.3f,pos-x*.13f,tint,tint);
        }

        protected override void OnPopulateMesh(VertexHelper mesh){
            mesh.Clear();
            var rect=rectTransform.rect;
            float h=rect.height,w=rect.width;
            for(int i=0;i<pieces.Length;i++){
                var p=pieces[i];
                float t=time-p.delay;
                if(t<=0)continue;
                float sign=Sign(p.velocity.x);
                var origin=rect.center-new Vector2(sign*w*.436f,h*.28f);
                float fade=Clamp01((2.1f-time)*4);
                float flight=(1-Exp(-p.drag*t))/p.drag;
                float flutter=p.phase+11*t;
                var pos=origin+new Vector2(w*(p.velocity.x*flight+.021f*t*Sin(flutter*.65f)),
                    h*(p.velocity.y*flight-.335f*t*t+.019f*t*Cos(flutter)));
                float s=h*p.size;
                float turn=p.phase+t*p.spin;
                var dir=new Vector2(Cos(turn),Sin(turn));
                var normal=new Vector2(-dir.y,dir.x);
                var tint=p.tint;
                tint.a=fade;
                if(i<20){
                    // Paper streamers unwind in a spiral, then drift down with the foil.
                    var axis=Vector2.Lerp(new Vector2(sign*.56f,.82f),Vector2.up,Clamp01(t*1.6f));
                    var side=new Vector2(-axis.y,axis.x);
                    var prev=pos;
                    float len=h*Min(.16f,t*.76f);
                    for(int j=1;j<=24;j++){
                        float k=j/24f;
                        float angle=k*16+flutter;
                        var next=pos+axis*(len*k)+side*(s*(Sin(angle)-Sin(flutter)));
                        var edge=side*(s*.23f);
                        Color band=Color.Lerp(tint*.52f,tint,Cos(angle)*.5f+.5f);
                        band.a=fade;
                        Strip(mesh,prev-edge,prev+edge,next+edge,next-edge,band,tint);
                        prev=next;
                    }
                }else{
                    float shine=Abs(Cos(flutter));
                    var span=dir*(s*(.8f+.44f*Sin(p.phase)));
                    var edge=normal*(s*(.06f+.4f*shine));
                    Color dark=tint*(.45f+.48f*shine);
                    dark.a=fade;
                    Color light=Color.Lerp(tint,Color.white,Pow(shine,12)*.85f);
                    light.a=fade;
                    Strip(mesh,pos-span-edge,pos-span+edge,pos+span+edge,pos+span-edge,dark,light);
                    if(i%5==0&&shine>.93f)Glint(mesh,pos,s*1.6f*(shine-.93f)/.07f,light);
                }
                if(i<46&&t<.26f){
                    var ray=new Vector2(sign*Cos(p.phase),Sin(p.phase));
                    var end=origin+ray*(h*t*1.12f);
                    var edge=new Vector2(-ray.y,ray.x)*h*.003f;
                    var start=end-ray*(h*.11f*Sin(PI*t/.26f));
                    Strip(mesh,start-edge,start+edge,end+edge,end-edge,
                        new Color(1,.63f,.13f,0),new Color(1,.92f,.59f,1-t/.26f));
                }
            }
        }
    }
}

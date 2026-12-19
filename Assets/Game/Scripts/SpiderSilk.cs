using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Batch all filaments in a layer into one transparent draw. Each ribbon expands
    // towards the eye in SpiderSilk so distant strands do not turn into dotted lines.
    sealed class SilkLayer {
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly List<Vector3> points=new(),axes=new();
        readonly List<Vector2> uv=new();
        readonly List<Color> colors=new();
        readonly List<int> indices=new();
        internal SilkLayer(Transform parent,Material silk,string label,float dust=0){
            var go=new GameObject(label);
            go.transform.SetParent(parent,false);
            mesh=new Mesh{name=label,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial=silk;
            if(dust>0){
                var props=new MaterialPropertyBlock();
                props.SetFloat("_Dust",dust);
                renderer.SetPropertyBlock(props);
            }
        }
        internal void Begin(){
            points.Clear();axes.Clear();uv.Clear();colors.Clear();indices.Clear();
        }
        internal void Line(Vector3 a,Vector3 b,float radius,Color tint){
            var dir=b-a;
            if(dir.sqrMagnitude<.0000001f||tint.a<=0)return;
            int k=points.Count;
            for(int i=0;i<4;i++){
                points.Add(i<2?a:b);axes.Add(dir);
                uv.Add(new Vector2((i&1)==0?-1:1,radius));
                colors.Add(tint);
            }
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            indices.Add(k+2);indices.Add(k+1);indices.Add(k+3);
        }
        internal void Thread(Vector3 a,Vector3 b,float droop,float width,Color color,int steps=5){
            Vector3 prev=a;
            for(int i=1;i<=steps;i++){
                float t=(float)i/steps;
                var next=Vector3.Lerp(a,b,t)-Vector3.up*(droop*4*t*(1-t));
                Line(prev,next,width,color);
                prev=next;
            }
        }
        internal void Submit(){
            renderer.enabled=points.Count>0;
            if(!renderer.enabled)return;
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetNormals(axes);mesh.SetUVs(0,uv);
            mesh.SetColors(colors);mesh.SetTriangles(indices,0);
        }
        internal void Hide()=>renderer.enabled=false;
        internal void Dispose()=>Object.Destroy(mesh);
    }

    internal sealed partial class SpiderNest : MonoBehaviour {
        Material silk;
        SilkLayer room,active,binding;
        readonly System.Random random=new(7351);
        float Range(float a,float b)=>Lerp(a,b,(float)random.NextDouble());
        static Color Pearl(float opacity)=>new(.66f,.76f,.75f,opacity);
        // Join two uneven lengths of silk with slack, interrupted stitching. The
        // endpoints sit on the wall, lintel, or ceiling rather than floating tips.
        readonly System.Random weave=new(211);
        float Pick(float low,float high)=>Lerp(low,high,(float)weave.NextDouble());
        void Lace(Vector3 root,Vector3 u,Vector3 v,int rows,bool torn=false){
            var outer=root+u;
            var lower=root+v;
            float belly=Pick(.08f,.26f);
            Vector3 Arc(float t)=>Vector3.Lerp(outer,lower,t)-Vector3.up*(4*belly*t*(1-t));
            room.Thread(outer,lower,belly,.0027f,Pearl(.61f),16);
            int n=weave.Next(6,12);
            var prev=new Vector3[rows+1];
            float skew=Pick(.14f,.76f);
            for(int i=0;i<=n;i++){
                float t=i==0?0:i==n?1:(i+Pick(-.32f,.32f))/n;
                var edge=Arc(t);
                var pivot=Vector3.Lerp(root,root+v*.16f,t)+u*(skew*.22f*(1-t));
                Vector3 last=pivot;
                float sag=Pick(.012f,.054f);
                for(int j=1;j<=rows;j++){
                    float f=j==rows?1:(j+Pick(-.26f,.26f))/rows;
                    var p=Vector3.Lerp(pivot,edge,f)-Vector3.up*(4*sag*f*(1-f));
                    if(i>0&&i<n)room.Line(last,p,.002f,Pearl(.52f));
                    if(i>0&&j<rows&&weave.NextDouble()>(torn?.48:.14))
                        room.Thread(prev[j],p,Pick(.005f,.037f),Pick(.0012f,.0022f),Pearl(Pick(.32f,.62f)),4);
                    prev[j]=last=p;
                }
                if(torn&&i%3==1)room.Thread(edge,edge+Vector3.down*Pick(.08f,.32f)+u*.035f,.026f,.0014f,Pearl(.45f));
            }
        }
        void Drape(Vector3 a,Vector3 b,float fall){
            float depth=fall*Pick(.25f,.48f);
            room.Thread(a,b,fall,.0027f,Pearl(.63f),22);
            room.Thread(a,b,depth,.002f,Pearl(.51f),22);
            Vector3 Point(float t,float d)=>Vector3.Lerp(a,b,t)-Vector3.up*(4*d*t*(1-t));
            for(int j=0;j<18;j++){
                float f=Pick(.02f,.98f);
                room.Thread(Point(f,depth),Point(Clamp01(f+Pick(-.18f,.18f)),fall),Pick(.01f,.083f),.0016f,Pearl(Pick(.3f,.58f)));
            }
        }
        void Decorate(Vector3[] doors){
            silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            room=new SilkLayer(transform,silk,"Ortho corner webs",1);
            active=new SilkLayer(transform,silk,"Spinneret trails");
            binding=new SilkLayer(transform,silk,"Snare");
            const float ceil=3.637f;
            for(int i=0;i<4;i++){
                var x=(i&1)==0?Vector3.right:Vector3.left;
                var z=i<2?Vector3.forward:Vector3.back;
                var top=Corner(i)+(x+z)*.14f+Vector3.up*ceil;
                Lace(top,x*Pick(1.1f,2.45f),Vector3.down*Pick(.83f,2.37f),7+i,i%2==0);
                Lace(top,z*Pick(.68f,1.9f),x*Pick(1.5f,2.8f),5+i,true);
                if(i!=2)Lace(top,z*Pick(.86f,1.65f),Vector3.down*Pick(.72f,1.31f),6);
                for(int j=0;j<3;j++)
                    Drape(top+x*Pick(.3f,1.95f),top+z*Pick(.2f,1.73f)-Vector3.up*Pick(.15f,1.22f),Pick(.12f,.54f));
            }
            for(int i=0;i<doors.Length;i++)FrameDoor(doors[i],ceil,i);
            var lip=Center+Vector3.up*(ceil-Center.y);
            Lace(lip+new Vector3(-1.55f,0,-1.49f),Vector3.forward*1.84f,Vector3.right*1.15f,6,true);
            Drape(lip+new Vector3(.56f,0,1.63f),lip+new Vector3(1.64f,0,-.4f),.45f);
            Drape(lip+new Vector3(-1.48f,0,.52f),lip+new Vector3(-.3f,0,1.68f),.28f);
        }
        void FinishSilk(){
            room.Submit();
            room.Begin();
        }
        void AnchorEgg(Vector3 p,float scale){
            var wall=Vector3.zero;
            float nearest=100;
            foreach(var v in new[]{Vector3.left*(p.x-area.xMin),Vector3.right*(area.xMax-p.x),
                        Vector3.forward*(area.yMax-p.z),Vector3.back*(p.z-area.yMin)}){
                if(v.magnitude>=nearest)continue;
                nearest=v.magnitude;wall=v;
            }
            var side=Vector3.Cross(Vector3.up,wall.normalized);
            for(int k=0;k<29;k++){
                var a=p+side*Range(-.21f,.21f)*scale+Vector3.up*Range(.07f,.48f)*scale;
                var b=p+wall-wall.normalized*.12f+side*Range(-.65f,.65f)+Vector3.up*Range(.12f,1.29f);
                room.Thread(a,b,Range(.026f,.11f),Range(.0015f,.0043f),Pearl(Range(.39f,.72f)));
                float angle=k*2.39996f;
                var axis=new Vector3(Sin(angle),0,Cos(angle));
                room.Thread(p+axis*.21f*scale+Vector3.up*.13f,p+axis*Range(.39f,.86f),.02f,.0025f,Pearl(.57f));
            }
        }
        void FrameDoor(Vector3 door,float ceil,int index){
            var outside=(door-Center).x<0?Vector3.left:Vector3.right;
            var side=Vector3.Cross(Vector3.up,outside)*(index==0?1:-1);
            var peak=door+Vector3.up*ceil+outside*.15f;
            var a=peak+side*1.04f;
            var b=peak-side*1.04f;
            Lace(a,side*Pick(.92f,1.52f),Vector3.down*(index==0?1.71f:.93f),index==0?9:6,index!=0);
            Lace(a,outside*Pick(.55f,1.1f),Vector3.down*Pick(.66f,1.26f),6,true);
            if(index==0){
                Drape(b-side*.83f,b+side*.72f-Vector3.up*.52f,.38f);
                Drape(a-side*.12f,peak-Vector3.up*.44f,.23f);
            }else{
                Lace(b,-side*.86f,Vector3.down*1.18f,6,true);
                Drape(peak+side*.63f,b-side*.34f,.54f);
                Lace(b-Vector3.up*(ceil-.035f),-side*.71f,Vector3.up*.54f,5);
            }
        }
        internal void Wrap(Transform victim,float age,float loosen){
            binding.Begin();
            float progress=Clamp01(age/.36f);
            for(int band=0;band<27;band++){
                Vector3 prev=default;
                float seed=band*2.39996f;
                for(int j=0;j<=26*progress;j++){
                    float f=j/26f;
                    float a=seed+2*PI*f;
                    float y=.29f+.92f*(band/26f)+.13f*Sin(a+seed*2)+.04f*Sin(5*a+seed);
                    float radius=.252f+.026f*Cos(seed)+.043f*Sin(4*y)+.026f*Sin(a*3+seed)+loosen*.095f;
                    var p=victim.TransformPoint(radius*Sin(a),y,.83f*radius*Cos(a));
                    if(j>0)binding.Line(prev,p,band%5==0?.015f:.006f,Pearl(.77f-loosen*.34f));
                    if(j%5==1)binding.Thread(p,victim.TransformPoint(.23f*Sin(a+.85f),Max(.18f,y-.31f),.22f*Cos(a+.85f)),.033f,.003f,Pearl(.69f),3);
                    prev=p;
                }
            }
            binding.Submit();
        }
        internal void ReleaseWrap(){
            binding.Begin();binding.Submit();
            Burst(tour.player.transform.position+Vector3.up,.76f);
        }
        internal void Tether(Vector3 from,float travel,float strength){
            active.Begin();
            var end=Vector3.Lerp(from,AboveHole+Vector3.up*.61f,travel);
            if(from.y<AboveHole.y+.61f)for(int i=0;i<9;i++){
                Vector3 prev=from;
                for(int j=1;j<=20;j++){
                    float f=j/20f,a=i*2.4f+f*5+Time.time*2;
                    float r=Sin(PI*f)*(.009f+.005f*i);
                    var next=Vector3.Lerp(from,end,f)+new Vector3(r*Sin(a),0,r*Cos(a));
                    active.Line(prev,next,i<2?.012f:.004f,Pearl(strength*.88f));
                    prev=next;
                }
            }
            active.Submit();
        }
    }
}

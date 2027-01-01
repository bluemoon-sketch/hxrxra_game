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
        internal void Line(Vector3 a,Vector3 b,float radius,Color tint)=>Taper(a,b,radius,radius,tint);
        internal void Taper(Vector3 a,Vector3 b,float radius,float endRadius,Color tint){
            var dir=b-a;
            if(dir.sqrMagnitude<.0000001f||tint.a<=0)return;
            int k=points.Count;
            for(int i=0;i<4;i++){
                points.Add(i<2?a:b);axes.Add(dir);
                uv.Add(new Vector2((i&1)==0?-1:1,i<2?radius:endRadius));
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
        System.Collections.IEnumerator Decorate(Vector3[] doors){
            silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            room=new SilkLayer(transform,silk,"Ortho corner webs",1);
            active=new SilkLayer(transform,silk,"Spinneret trails");
            binding=new SilkLayer(transform,silk,"Snare");
            const float ceil=3.66f;
            for(int i=0;i<4;i++){
                var x=(i&1)==0?Vector3.right:Vector3.left;
                var z=i<2?Vector3.forward:Vector3.back;
                var top=Corner(i)+(x+z)*.09f+Vector3.up*ceil;
                Lace(top,x*Pick(1.1f,2.45f)+z*.83f,Vector3.down*Pick(.83f,2.37f),7+i,i%2==0);
                Lace(top,z*Pick(.68f,1.9f),x*Pick(1.5f,2.8f),5+i,true);
                if(i!=2)Lace(top,z*Pick(.86f,1.65f)+x*.68f,Vector3.down*Pick(.72f,1.31f),6);
                for(int j=0;j<3;j++)
                    Drape(top+x*Pick(.3f,1.95f),top+z*Pick(.2f,1.73f)-Vector3.up*Pick(.15f,1.22f),Pick(.12f,.54f));
            }
            yield return null;
            var lip=Center+Vector3.up*(ceil-Center.y);
            Lace(lip+new Vector3(-1.72f,0,-1.64f),Vector3.forward*1.62f,Vector3.right*1.15f,6,true);
            Drape(lip+new Vector3(.56f,0,1.63f),lip+new Vector3(1.72f,0,-.4f),.45f);
            Drape(lip+new Vector3(-1.62f,0,.52f),lip+new Vector3(-.3f,0,1.76f),.28f);
            // Keep the established door pattern independent of the extra strands.
            foreach(var door in doors)FrameDoor(door,ceil);
            var hall=new Vector3(area.xMin,0,area.center.y);
            Sling(hall+new Vector3(-1.33f,3.29f,-.42f),hall+new Vector3(-.09f,2.3f,.28f),
                hall+new Vector3(-.37f,ceil,1.23f),.21f,.34f);
            yield return null;
            Canopy(doors,lip);
        }
        void Canopy(Vector3[] doors,Vector3 lip){
            // Gather the silk around the chipped rim. Keep the central shaft
            // open for the descent and leave low strands against the perimeter.
            for(int i=0;i<4;i++){
                float sx=(i&1)==0?-1:1,sz=i<2?-1:1;
                Vector3 Roof(float x,float z)=>lip+new Vector3(sx*x,0,sz*z);
                var knot=Roof(Pick(1.84f,2.46f),Pick(4.56f,5.38f));
                var endWall=Roof(Pick(.74f,2.68f),area.height*.5f-.09f)-Vector3.up*Pick(1.11f,1.86f);
                var sideWall=Roof(area.width*.5f-.09f,Pick(4.99f,5.94f))-Vector3.up*Pick(1.11f,2.04f);
                var rim=Roof(Pick(1.46f,1.88f),Pick(1.67f,2.04f));
                Sling(knot,endWall,sideWall,Pick(.16f,.43f),Pick(.21f,.48f));
                if(i==0||i==3)Fringe(endWall,Roof(-.38f,5.63f),.34f);
                else Fringe(sideWall,Roof(1.46f,4.32f),.45f);
                Drape(sideWall,Roof(2.89f,3.63f),.51f);
                Sling(rim,knot,Roof(3.44f,Pick(1.43f,2.68f)),Pick(.33f,.71f),Pick(.34f,.64f));
                Fringe(rim,Roof(Pick(-.24f,.74f),1.76f),Pick(.23f,.5f));
                Drape(rim,Roof(1.73f,Pick(-.69f,.36f)),Pick(.34f,.57f));
            }
            // Exposed rebar tips in the ceiling breach, relative to its underside.
            var west=lip+new Vector3(-1.29f,-.29f,-.73f);
            var east=lip+new Vector3(1.26f,-.30f,-.34f);
            var northBar=lip+new Vector3(.57f,-.34f,1.19f);
            Sling(west,lip+new Vector3(-1.78f,0,.97f),lip+new Vector3(-2.93f,0,-.5f),.21f,.48f);
            Fringe(northBar,lip+new Vector3(-1.3f,0,1.67f),.26f);
            Drape(east,northBar,.23f);
            Sling(east,lip+new Vector3(1.83f,0,1.53f),lip+new Vector3(3.66f,-1.49f,.14f),.48f,.32f);
            // Two separate lengths spanning from the window heads to the
            // ceiling break, and shorter folds on the room side of each door.
            foreach(var door in doors){
                bool north=door.z>Center.z;
                float sz=north?1:-1;
                var window=new Vector3(area.xMax-.21f,2.61f,north?27.5f:21.5f);
                var rim=lip+new Vector3(1.74f,0,sz*.64f);
                var sash=window-Vector3.forward*(sz*1.18f);
                Sling(sash,rim,window+new Vector3(-1.58f,lip.y-window.y,sz*.77f),.24f,.38f);
                Fringe(window+Vector3.forward*(sz*1.18f),rim,.41f);
                var inner=door+new Vector3(.135f,2.48f,north?-.92f:.85f);
                var outer=door+new Vector3(.135f,2.48f,north?.92f:-.85f);
                Sling(inner,lip+new Vector3(-1.78f,0,sz*.63f),door+new Vector3(1.38f,lip.y,sz*.49f),.23f,.16f);
                Fringe(outer,door+new Vector3(1.84f,lip.y,sz*1.82f),.36f);
            }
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
            var normal=wall.normalized;
            var side=Vector3.Cross(Vector3.up,normal);
            var basePoint=p+wall-normal*.095f;
            // Gather loose silk into uneven fans. Keep the same number of Range
            // samples per strand so later eggs retain their size and rotation.
            Vector3 prevA=default,prevB=default,anchor=default;
            float prevSag=0,angle=0;
            for(int k=0;k<29;k++){
                if(k%10==0){
                    float offset=k/10-1;
                    anchor=basePoint+side*(offset*.54f+Pick(-.12f,.12f))
                        +Vector3.up*(k==10?Pick(.87f,1.19f):Pick(.28f,.78f));
                    angle=offset*1.72f+Pick(-.42f,.42f);
                }
                var a=p+(side*Range(-.18f,.18f)+Vector3.up*Range(.09f,.31f))*scale;
                var b=anchor+side*Range(-.14f,.14f)+Vector3.up*Range(-.12f,.14f);
                float sag=Min(Range(.09f,.24f),.4f*(a.y+b.y));
                room.Thread(a,b,sag,Range(.0015f,.0033f),Pearl(Range(.39f,.72f)),9);
                if(k%10!=0)for(int i=0;i<3;i++){
                    float t=Pick(.37f,.92f);
                    room.Thread(Drop(prevA,prevB,t,prevSag),Drop(a,b,t+Pick(-.1f,.07f),sag),
                        Pick(.008f,.035f),.0016f,Pearl(.52f),3);
                }
                prevA=a;prevB=b;prevSag=sag;
                float theta=angle+Pick(-.31f,.31f);
                var axis=side*Sin(theta)-normal*Cos(theta);
                float rise=Pick(.09f,.24f)*scale;
                room.Thread(p+axis*.16f*scale+Vector3.up*rise,p+axis*Range(.43f,.79f)-Vector3.up*.012f,
                    rise*.25f,.0021f,Pearl(.51f));
            }
        }
        void FrameDoor(Vector3 door,float ceil){
            bool north=door.z>Center.z;
            var along=north?Vector3.forward:Vector3.back;
            // Positive offsets face away from the other entrance. Attach only to
            // the fixed trim, ceiling and pipe runs, never the swinging leaves.
            Vector3 At(float z,float y,float depth)=>door+along*z+Vector3.up*y+Vector3.left*depth;
            Vector3 Pipe(float z)=>At(z,3.29f,1.33f);
            Vector3 Top(float z,float depth)=>At(z,ceil,depth);
            var inner=At(north?-.92f:-.85f,2.47f,.135f);
            var outer=At(north?.92f:.85f,2.48f,.135f);
            var corner=At(.86f,3.08f,.17f);
            var near=Pipe(north?1.68f:1.26f);
            var far=Pipe(north?-.82f:-1.46f);
            var crown=Top(-.76f,.13f);
            var lip=Top(1.14f,.28f);

            // Loose folds from the lintel to the pipe. Each side gathers at a
            // different height, leaving the centre of the sign and doorway clear.
            SpunCord(lip,crown,.31f);
            Drape(Top(.32f,.16f),lip,.23f);
            Sling(inner,far,crown,.13f,.26f);
            Sling(far,Top(-2.34f,.58f),At(-1.35f,north?1.93f:1.68f,.09f),.22f,.24f);
            Drape(Pipe(-1.96f),inner,.24f);
            Fringe(corner,near,.19f);
            Sling(near,outer,lip,north?.18f:.26f,.22f);
            Sling(near,At(north?1.56f:1.91f,north?1.87f:1.61f,.09f),
                Top(north?2.36f:2.12f,.68f),.19f,north?.36f:.26f);
            if(north){
                Lace(lip,Vector3.left*1.57f,along*1.56f,7,true);
                Fringe(Top(-.32f,.18f),near,.41f);
            }else{
                Drape(Top(2.57f,.16f),near,.52f);
                Fringe(corner,Pipe(2.21f),.39f);
            }
            var across=At(north?-.64f:.08f,3.29f,2.17f);
            Fringe(Pipe(-1.62f),across,north?.33f:.46f);
            Drape(across,near,north?.51f:.29f);
            Drape(Pipe(.48f),Top(-.57f,.19f),.41f);
            Fringe(Pipe(.48f),At(1.83f,3.29f,2.17f),.34f);
        }
        static Vector3 Drop(Vector3 from,Vector3 to,float t,float sag)=>
            Vector3.Lerp(from,to,t)-Vector3.up*(4*sag*t*(1-t));
        // Two slack support cords share a knot. Fine strands bridge them,
        // dipping further as they spread apart, with gaps and torn tails.
        void Sling(Vector3 knot,Vector3 a,Vector3 b,float sagA,float sagB){
            const int rows=9;
            float belly=Pick(.34f,.52f);
            room.Thread(a,b,belly,.0033f,Pearl(.78f),22);
            Vector3 end=a;
            float sag=sagA;
            for(int j=0;j<=rows;j++){
                var before=end;
                float previous=sag;
                float u=j==0?0:j==rows?1:(j+Pick(-.39f,.39f))/rows;
                end=Drop(a,b,u,belly);
                bool edge=j==0||j==rows;
                sag=Lerp(sagA,sagB,u)+(edge?0:Pick(-.08f,.11f));
                room.Thread(knot,end,sag,edge?.0046f:Pick(.0016f,.003f),Pearl(edge?.94f:.69f),18);
                if(j==0)continue;
                // Stitch adjacent strands in irregular runs instead of a square net.
                float split=Pick(.32f,.86f);
                for(int i=0;i<13;i++){
                    float t=Pick(.17f,.99f);
                    if(Abs(t-split)<.09f)continue;
                    var p=Drop(knot,before,t,previous);
                    var q=Drop(knot,end,Clamp01(t+Pick(-.16f,.1f)),sag);
                    room.Thread(p,q,Pick(.009f,.06f),Pick(.0015f,.0026f),Pearl(Pick(.5f,.81f)),4);
                }
                if(j%3!=1)continue;
                var loose=Drop(knot,before,split,previous);
                var tip=loose+Vector3.down*Pick(.1f,.32f)+Vector3.forward*Pick(-.08f,.08f);
                room.Thread(loose,tip,.01f,.002f,Pearl(.68f),3);
                room.Thread(Drop(knot,before,split-.11f,previous),Vector3.Lerp(loose,tip,.63f),.036f,.0017f,Pearl(.59f));
            }
            for(int i=0;i<4;i++){
                room.Thread(knot,a,sagA*Pick(.68f,1.45f),Pick(.0016f,.0032f),Pearl(.72f),18);
                room.Thread(knot,b,sagB*Pick(.72f,1.39f),Pick(.0015f,.0029f),Pearl(.68f),18);
            }
        }

        void Fringe(Vector3 a,Vector3 b,float sag){
            SpunCord(a,b,sag);
            Vector3 Edge(float t)=>Vector3.Lerp(a,b,t)-Vector3.up*(4*sag*t*(1-t));
            for(int i=0;i<12;i++){
                float t=(i+Pick(.05f,.88f))/12;
                var p=Edge(t);
                var end=p+Vector3.down*Pick(.06f,.31f)+Vector3.forward*Pick(-.08f,.08f);
                room.Thread(p,end,.017f,.0026f,Pearl(.81f),3);
                if(i%4==0)continue;
                for(int j=0;j<4;j++)
                    room.Thread(Edge(Clamp01(t+Pick(-.15f,.15f))),Vector3.Lerp(p,end,Pick(.34f,1)),
                        Pick(.01f,.044f),Pick(.0016f,.0028f),Pearl(Pick(.48f,.86f)),4);
            }
        }
        void SpunCord(Vector3 a,Vector3 b,float sag){
            room.Thread(a,b,sag,.0054f,Pearl(.96f),16);
            for(int i=0;i<6;i++)
                room.Thread(a,b,sag*Pick(.63f,1.54f),Pick(.0014f,.0031f),Pearl(Pick(.54f,.86f)),12);
        }
        internal void Wrap(Transform victim,float age,float loosen){
            DrawWrap(binding,victim,age,loosen);
        }
        internal static void DrawWrap(SilkLayer binding,Transform victim,float age,float loosen){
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

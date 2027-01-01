using UnityEngine;

namespace Ponyeo {
    internal sealed class SurgeonSucker {
        const int Segments=60,Sides=48,Stride=Sides+1,Lip=Segments+6,Rings=Lip+8;
        const int Threads=5,Steps=22,Surface=Rings*Stride,FangStart=Surface+Threads*2*(Steps+1);
        const int Fangs=44,Facets=12,Sections=9,Count=FangStart+Fangs*Sections*Facets;
        // Centre and outward normal of the torn gauze at rest height 2.02 m.
        static readonly Vector3 Exit=new(.031f,-.17f,.111f);
        static readonly Vector3 Outward=new Vector3(.22f,-.66f,1).normalized;
        static readonly int Flow=Shader.PropertyToID("_Flow");
        readonly Vector3[] vertices=new Vector3[Count];
        readonly Vector3[] normals=new Vector3[Count];
        readonly Vector4[] tangents=new Vector4[Count];
        readonly Vector2[] circle=new Vector2[Sides];
        readonly GameObject root;
        readonly Mesh mesh;
        readonly Material flesh,maw,slime;
        readonly float[] nextDrip={2.03f,2.25f,2.45f};
        readonly Vector3[] previous=new Vector3[3];
        SurgeonDrops drops;

        public SurgeonSucker(Transform head){
            root=new GameObject("Suction proboscis");
            root.transform.SetParent(head,false);
            root.transform.localPosition=Exit;
            mesh=new Mesh{name="Surgeon sucker"};
            mesh.MarkDynamic();
            mesh.vertices=vertices;
            var uv=new Vector2[vertices.Length];
            for(int j=0;j<Sides;j++){
                float q=2*Mathf.PI*j/Sides;
                circle[j]=new Vector2(Mathf.Cos(q),Mathf.Sin(q));
            }
            for(int i=0;i<Rings;i++){
                float v=i<=Segments?.8f*i/Segments:.8f+.018f*(i-Segments);
                for(int j=0;j<=Sides;j++)uv[i*Stride+j]=new Vector2(j/(float)Sides,v);
            }
            mesh.subMeshCount=3;
            var inside=new int[((Rings-Lip-1)*Sides+Fangs*(Sections-1)*Facets)*6];
            var skin=new int[Lip*Sides*6];
            var innerUV=new Vector2[Count];
            for(int i=0;i<Rings-1;i++){
                var tris=i<Lip?skin:inside;
                for(int j=0;j<Sides;j++){
                    int k=i*Stride+j;
                    Quad(tris,((i<Lip?i:i-Lip)*Sides+j)*6,k,k+1,Stride);
                }
            }
            // Project the cavity onto a disc. Its centre never samples a pinched UV seam.
            for(int i=Lip;i<Rings;i++)
                for(int j=0;j<=Sides;j++)
                    innerUV[i*Stride+j]=circle[j%Sides]*((Rings-1-i)/(float)(Rings-1-Lip));
            int offset=(Rings-Lip-1)*Sides*6;
            for(int n=0;n<Fangs;n++){
                for(int i=0;i<Sections;i++){
                    int row=FangStart+(n*Sections+i)*Facets;
                    for(int j=0;j<Facets;j++){
                        innerUV[row+j]=new Vector2(n,2+i/(float)(Sections-1));
                        if(i==Sections-1)continue;
                        Quad(inside,offset,row+j,row+(j+1)%Facets,Facets);
                        offset+=6;
                    }
                }
            }
            mesh.uv2=innerUV;
            mesh.SetTriangles(skin,0);
            mesh.SetTriangles(inside,1);
            // Reuse the skin for the wet film, then append the free strands.
            var wet=new int[skin.Length+Threads*Steps*6];
            skin.CopyTo(wet,0);
            for(int n=0;n<Threads;n++){
                for(int i=0;i<=Steps;i++){
                    int k=Surface+2*(n*(Steps+1)+i);
                    uv[k]=new Vector2(0,2+i/(float)Steps);
                    uv[k+1]=new Vector2(1,uv[k].y);
                    if(i==Steps)continue;
                    int a=skin.Length+6*(n*Steps+i);
                    wet[a]=k;wet[a+1]=k+1;wet[a+2]=k+2;
                    wet[a+3]=k+1;wet[a+4]=k+3;wet[a+5]=k+2;
                }
            }
            mesh.uv=uv;
            mesh.SetTriangles(wet,2);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            flesh=new Material(shader);
            flesh.SetTexture("_BaseMap",Resources.Load<Texture2D>("SurgeonSucker"));
            flesh.SetTexture("_BumpMap",Resources.Load<Texture2D>("SurgeonSucker_N"));
            flesh.EnableKeyword("_NORMALMAP");
            flesh.SetFloat("_Smoothness",.23f);
            flesh.SetFloat("_SpecularHighlights",0);
            flesh.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            flesh.SetFloat("_EnvironmentReflections",0);
            flesh.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            flesh.SetFloat("_BumpScale",1.35f);
            maw=new Material(Resources.Load<Shader>("SurgeonMaw"));
            maw.SetTexture("_BaseMap",flesh.GetTexture("_BaseMap"));
            slime=new Material(Resources.Load<Shader>("SurgeonMucus"));
            slime.SetTexture("_BumpMap",flesh.GetTexture("_BumpMap"));
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials=new[]{flesh,maw,slime};
            root.SetActive(false);
        }

        static void Quad(int[] tris,int i,int a,int b,int step){
            tris[i]=a;tris[i+1]=b;tris[i+2]=a+step;
            tris[i+3]=b;tris[i+4]=b+step;tris[i+5]=a+step;
        }

        public void Pose(Vector3 target,Vector3 camera,float t,float extension,float gape,float bite,float drop,float drainTime){
            float open=extension*(1-drop);
            root.SetActive(open>.01f);
            if(!root.activeSelf)return;
            // A bolus travels from the attached lip (u=1) back to the mask.
            float feed=Mathf.Clamp01(drainTime*9)*bite;
            flesh.SetColor("_BaseColor",Color.Lerp(Color.white,new Color(1.35f,.45f,.49f),feed));
            slime.SetVector(Flow,new Vector4(t,open,0,0));
            Vector3 reach=root.transform.InverseTransformPoint(target);
            var eye=root.transform.InverseTransformPoint(camera);
            var down=root.transform.InverseTransformDirection(Vector3.down);
            var poised=reach*(.56f+.022f*Mathf.Sin(8*t))+
                Vector3.right*.054f+Vector3.up*.046f*Mathf.Sin(12*t);
            poised=Vector3.Lerp(poised,reach*.49f-down*.095f,gape);
            // Seat the flared lip on the neck rather than burying it in the victim.
            var tip=Vector3.Lerp(poised,reach-reach.normalized*.061f,bite);
            // Only the free length bends. The root starts behind the lining and
            // emerges along the mask normal even while the victim struggles.
            var start=-.032f*Outward;
            var bend=.14f*Outward;
            // Curl the distal section toward the visible side before snapping shut.
            var direction=Vector3.Slerp(tip.normalized,(eye-tip).normalized,.68f*gape);
            var end=tip-direction*.115f;
            Vector3 Point(float u){
                float v=1-u;
                var curve=v*v*v*start+3*v*v*u*bend+3*v*u*u*end+u*u*u*tip;
                var wave=new Vector3(.028f*Mathf.Cos(8*u-9*t),.047f*Mathf.Sin(7*u-6*t)-.013f,0);
                return curve+wave*(Mathf.Sin(Mathf.PI*u)*Mathf.SmoothStep(0,1,u*3)*(1-.67f*bite)*(1-gape));
            }
            var a=Vector3.Cross(Outward,Vector3.right).normalized;
            for(int i=0;i<Rings;i++){
                float u=Mathf.Min(1,i/(float)Segments)*open;
                var center=Point(u);
                var tangent=(Point(u+.003f)-Point(u-.003f)).normalized;
                // Parallel transport keeps the texture from spinning near tight bends.
                a=Vector3.ProjectOnPlane(a,tangent).normalized;
                var b=Vector3.Cross(tangent,a);
                float flare=Mathf.SmoothStep(0,1,u*5);
                float r=.028f+.0015f*Mathf.Sin(u*91-t*8)+.004f*Mathf.Cos(17*u-t*6);
                if(feed>0){
                    float wave=Mathf.Repeat(u+drainTime/.39f+.5f,1)-.5f;
                    r+=feed*(.019f*Mathf.Exp(-wave*wave*46)-.003f);
                }
                int ring=i-Segments;
                for(int j=0;j<Sides;j++){
                    var c=circle[j];
                    float radius=ring switch{
                        1=>.039f+.012f*gape,2=>.053f+.032f*gape,3=>.062f+.048f*gape,
                        4=>.060f+.051f*gape,5=>.051f+.045f*gape,6=>.043f+.04f*gape,
                        7=>.039f+.040f*gape,8=>.035f+.036f*gape,9=>.03f+.03f*gape,
                        10=>.024f+.023f*gape,11=>.018f+.014f*gape,12=>.01f+.007f*gape,13=>0,
                        _=>Mathf.Lerp(.018f,r,flare)
                    };
                    float depth=ring switch{
                        1=>.009f,2=>.017f,3=>.029f,4=>.041f,5=>.047f,6=>.044f,
                        7=>.038f,8=>.028f,9=>.019f,10=>.012f,11=>.008f,12=>.005f,13=>.003f,_=>0
                    };
                    if(ring>=3&&ring<=7){
                        float gum=Mathf.Cos(j*Mathf.PI*.5f);
                        depth-=gum*.0028f;
                        radius+=gum*.0022f;
                    }
                    radius*=1+.035f*Mathf.Sin(6*Mathf.PI*j/Sides+11*u)+.019f*Mathf.Cos(22*Mathf.PI*j/Sides-9*u);
                    var radial=a*c.x*(1.39f-.39f*flare)+b*c.y;
                    vertices[i*Stride+j]=center+open*(tangent*depth+radial*radius);
                }
                vertices[i*Stride+Sides]=vertices[i*Stride];
                // Stagger the hooks at each depth so their tips show between the larger ones.
                int tier=(i-Lip) switch {0=>0,3=>1,5=>2,6=>3,_=>-1};
                if(tier>=0){
                    int count=tier==3?8:12;
                    for(int n=0;n<count;n++){
                        int j=n*(Sides/count)+(tier%2==0?2:0);
                        var c=circle[j];
                        PoseFang(tier*12+n,vertices[i*Stride+j],a*c.x+b*c.y,tangent,open,gape);
                    }
                }
            }
            // Anchor to the actual moving lip, including its roll and radial expansion.
            int lip=Lip*Stride;
            Strand(0,vertices[lip+5],vertices[lip+18],down,eye,open,.019f-.013f*gape);
            Strand(1,vertices[lip+30],vertices[lip+46],down,eye,open,.03f-.019f*gape);
            Vector3 Underside(int segment){
                int row=segment*Stride;
                int low=row;
                for(int j=1;j<Sides;j++)
                    if(Vector3.Dot(vertices[row+j]-vertices[low],down)>0)low=row+j;
                return vertices[low]-down*.002f;
            }
            for(int i=0;i<nextDrip.Length;i++){
                var p=Underside(i==2?Segments+3:19+19*i);
                float period=i==0?.73f:i==1?.89f:.62f;
                float phase=Mathf.Clamp01(1-(nextDrip[i]-t)/period);
                var lag=Outward*(.012f*Mathf.Sin(8*t+i)+.033f*bite);
                float threadLength=.054f+.015f*i;
                var anchor=root.transform.TransformPoint(p);
                if(t>=nextDrip[i]&&open>.92f&&drop==0){
                    if(!drops)drops=new GameObject("Surgeon mucus drops").AddComponent<SurgeonDrops>();
                    var motion=(anchor-previous[i])/Mathf.Max(.001f,Time.deltaTime);
                    var beadOffset=down*(.014f+threadLength)-lag;
                    drops.Emit(root.transform.TransformPoint(p+beadOffset*(.88f*open)),motion);
                    nextDrip[i]=t+period;
                    phase=0;
                }
                previous[i]=anchor;
                // The thin thread recoils after its bead separates.
                float recoil=1-Mathf.SmoothStep(0,1,phase/.14f);
                float stretch=phase*phase+.63f*recoil;
                var thread=down*(.014f+threadLength*stretch)-lag*(phase+.7f*recoil);
                Strand(i+2,p,p+thread*open,down,eye,open,0,phase);
            }
            // Share the shading frame across the duplicated UV seam.
            for(int i=0;i<=Lip;i++){
                int row=i*Stride;
                for(int j=0;j<Sides;j++){
                    int k=row+j;
                    var around=(vertices[row+(j+1)%Sides]-vertices[row+(j+Sides-1)%Sides]).normalized;
                    var along=vertices[k+Stride]-vertices[i==0?k:k-Stride];
                    normals[k]=Vector3.Cross(around,along).normalized;
                    tangents[k]=new Vector4(around.x,around.y,around.z,1);
                }
                normals[row+Sides]=normals[row];
                tangents[row+Sides]=tangents[row];
            }
            mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;
            mesh.RecalculateBounds();
        }
        void PoseFang(int n,Vector3 gum,Vector3 radial,Vector3 axis,float open,float gape){
            // Each hook starts buried in the gum, then curves inward.
            float size=(n/12) switch {0=>1f,1=>.63f,2=>.41f,_=>.215f};
            float scale=open*size*(.96f+.16f*Mathf.Sin(n*2.07f));
            float length=scale*(.016f+.025f*gape);
            float height=scale*(.021f+.013f*gape);
            float width=scale*(.008f+.005f*gape);
            var side=Vector3.Cross(axis,radial);
            float lean=Mathf.Sin(n*13.98f)*width*.69f;
            var rootPoint=gum+scale*(radial*.004f-axis*.01f);
            for(int i=0;i<Sections;i++){
                float u=i/(float)(Sections-1);
                float radius=width*(1-u*u)*(1-.27f*u);
                var mid=rootPoint+axis*(height*u*(1.75f-.75f*u))-radial*(length*u*(.4f+.6f*u))+side*(lean*u);
                var dir=(axis*(height*(1.75f-1.5f*u))-radial*(length*(.4f+1.2f*u))+side*lean).normalized;
                var across=Vector3.Cross(dir,side).normalized;
                for(int j=0;j<Facets;j++){
                    var c=circle[j*Sides/Facets];
                    int k=FangStart+(n*Sections+i)*Facets+j;
                    vertices[k]=mid+(side*c.x+across*(.77f*c.y))*radius;
                    normals[k]=(side*c.x+across*(1.3f*c.y)+dir*(.14f+.45f*u)).normalized;
                }
            }
        }
        void Strand(int n,Vector3 from,Vector3 to,Vector3 down,Vector3 eye,float open,float sag,float phase=1){
            var side=Vector3.Cross(to-from,eye-from).normalized;
            for(int i=0;i<=Steps;i++){
                float u=i/(float)Steps;
                float bow=4*u*(1-u);
                var p=Vector3.Lerp(from,to,u)+open*bow*(down*sag+side*(n%2==0?.002f:-.003f));
                float width=.002f+.006f*Mathf.Pow(1-u,6);
                if(sag>0)width+=.006f*Mathf.Pow(u,6);
                else {
                    float bead=(u-.88f)/.12f;
                    float growth=Mathf.SmoothStep(0,1,phase);
                    width=(width*(1-.42f*growth*u)+.006f*growth*Mathf.Sqrt(Mathf.Clamp01(1-bead*bead)))*(i==Steps?0:1);
                }
                int k=Surface+2*(n*(Steps+1)+i);
                vertices[k]=p-side*(open*width);
                vertices[k+1]=p+side*(open*width);
            }
        }
        public void Dispose(){
            Object.Destroy(root);Object.Destroy(mesh);Object.Destroy(flesh);Object.Destroy(maw);
            Object.Destroy(slime);
        }
    }
}

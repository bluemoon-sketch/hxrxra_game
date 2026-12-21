using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Split the original SpiderPatient lip crease on the cinematic copy only.
    // The corners stay welded. The two rims keep their original skin UVs.
    static class FilmSpiderMouth {
        static readonly int[] lip={24065,24077,24170,24171,24172,24175,24176,24178};
        const int Rows=8;
        internal static Mesh Build(Mesh source,int head){
            int n=source.vertexCount;
            if((n!=57380 && n!=59069)||head<0)return null;
            int columns=lip.Length;
            int inside=n+columns-2;
            int size=inside+columns*(Rows+1);
            T[] Expand<T>(T[] data){
                System.Array.Resize(ref data,size);
                for(int j=1;j<columns-1;j++)data[n+j-1]=data[lip[j]];
                return data;
            }
            var v=Expand(source.vertices);
            // The seam indices belong to this scan. Keep the rest pose on a reimport with different topology.
            float span=Vector3.Distance(v[lip[0]],v[lip[^1]]);
            if(span<.05f||span>.06f)return null;
            var uv=Expand(source.uv);
            var normal=Expand(source.normals);
            var tangent=Expand(source.tangents);
            var weights=Expand(source.boneWeights);
            foreach(int point in lip)if(weights[point].boneIndex0!=head)return null;
            var triangles=source.triangles;
            var offset=new Vector3[size];
            var dn=new Vector3[size];

            var origin=(v[lip[0]]+v[lip[^1]])*.5f;
            var right=(v[lip[^1]]-v[lip[0]]).normalized;
            var forward=Vector3.Cross(right,NeuroSpiderScare.faceFrame*new Vector3(0,1,.16f)).normalized;
            var frame=Quaternion.LookRotation(forward,Vector3.Cross(forward,right));
            var inverse=Quaternion.Inverse(frame);
            // Reassign the faces on the chin side of the crease to the lower rim.
            static bool UnderLip(int index)=>index is 24174 or 24179 or 24180 or 24181 or 24183 or 24186 or 24192 or 24194;
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(!UnderLip(a)&&!UnderLip(b)&&!UnderLip(c))continue;
                for(int k=i;k<i+3;k++){
                    int j=System.Array.IndexOf(lip,triangles[k]);
                    if(j>0&&j<columns-1)triangles[k]=n+j-1;
                }
            }

            // Rotate the chin about a hinge behind the cheeks. Ease into the
            // unmoving upper face at the nose, and tuck the corners inward.
            var pivot=new Vector3(0,.017f,-.072f);
            var jaw=Quaternion.AngleAxis(39,Vector3.right);
            for(int i=0;i<inside;i++){
                if(weights[i].boneIndex0!=head)continue;
                var p=inverse*(v[i]-origin);
                float x=Abs(p.x);
                if(p.y>.032f||p.y<-.095f||x>.094f||p.z<-.080f)continue;
                float width=SmoothStep(1,0,InverseLerp(.022f,.084f,x));
                float depth=SmoothStep(0,1,InverseLerp(-.072f,-.005f,p.z));
                float mask=width*depth*SmoothStep(0,1,InverseLerp(-.095f,-.052f,p.y));
                float corner=SmoothStep(0,1,InverseLerp(.011f,.036f,x));
                float lower=SmoothStep(1,0,InverseLerp(-.003f-.019f*corner,.005f+.024f*corner,p.y));
                int j=System.Array.IndexOf(lip,i);
                if(j>0&&j<columns-1)lower=.02f+.14f*corner;
                if(i>=n)lower=1-.18f*corner;
                float lift=SmoothStep(1,0,InverseLerp(.010f,.029f,p.y))*(1-lower)*(1-corner);
                var bend=(pivot+jaw*(p-pivot)-p)*lower;
                // Draw the corners inward slightly as the jaw opens.
                float purse=SmoothStep(0,1,InverseLerp(.020f,.028f,x))*SmoothStep(1,0,Abs(p.y)/.022f);
                bend.x-=Sign(p.x)*.0024f*purse;
                offset[i]=frame*(bend+Vector3.up*(.005f*lift))*mask;
                dn[i]=Quaternion.AngleAxis(39*lower*mask,right)*normal[i]-normal[i];
            }

            // A recessed strip joins the two rims. Its closed shape collapses
            // exactly on the crease, so the rest pose has no second mouth.
            var lining=new int[Rows*(columns-1)*6];
            int index=0;
            for(int j=0;j<columns;j++){
                int top=lip[j],bottom=j==0||j==columns-1?top:n+j-1;
                float x=Vector3.Dot(v[top]-origin,right)/span+.5f;
                for(int k=0;k<=Rows;k++){
                    int i=inside+k*columns+j;
                    float t=(float)k/Rows;
                    v[i]=v[top];
                    weights[i]=weights[top];
                    normal[i]=forward;
                    tangent[i]=tangent[top];
                    uv[i]=new Vector2(x,t);
                    offset[i]=Vector3.Lerp(offset[top],offset[bottom],t)
                        -forward*(.012f*Sin(PI*t)*Sin(PI*x));
                    if(j==0||k==0)continue;
                    lining[index++]=i-columns-1; lining[index++]=i-columns; lining[index++]=i;
                    lining[index++]=i-columns-1; lining[index++]=i; lining[index++]=i-1;
                }
            }
            // Paint the face and recessed mouth from a common open-pose UV chart.
            // Both rims have identical coordinates on the skin and on the lining.
            var chart=new Vector4[size];
            var face=new bool[size];
            var portrait=new System.Collections.Generic.List<int>(lining.Length+4096);
            for(int i=0;i<size;i++){
                var rest=inverse*(v[i]-origin)*1000;
                var p=rest+inverse*offset[i]*1000;
                chart[i]=new Vector4(p.x,p.y,rest.z,rest.y);
                // Round the lower corners as the jaw swings forward. Leave the seam
                // and the teeth alone, and carry the same chart over the soft tissue.
                if(i<inside&&weights[i].boneIndex0==head){
                    float chin=SmoothStep(0,1,InverseLerp(-28,-41,rest.y))
                        *SmoothStep(0,1,InverseLerp(-15,5,rest.z))
                        *SmoothStep(1,0,InverseLerp(19,39,Abs(rest.x)));
                    float lift=Clamp((rest.x*rest.x-85)*.015f,-1.5f,5f);
                    offset[i]+=frame*Vector3.up*(lift*chin*.001f);
                }
                // Include the whole bob and the collar. All limits are outside the shader falloff.
                face[i]=Abs(rest.x)<245&&rest.y>-310&&rest.y<236&&rest.z>-340&&rest.z<60;
            }
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(!face[a]||!face[b]||!face[c])continue;
                portrait.Add(a);portrait.Add(b);portrait.Add(c);
            }
            portrait.AddRange(lining);
            var mesh=new Mesh{name="Film patient • jaw",vertices=v,normals=normal,tangents=tangent,
                uv=uv,bindposes=source.bindposes,boneWeights=weights,subMeshCount=2};
            mesh.SetTriangles(triangles,0);
            mesh.SetUVs(1,chart);
            mesh.SetTriangles(portrait,1);
            mesh.AddBlendShapeFrame("Roar",100,offset,dn,null);
            return mesh;
        }
    }
}

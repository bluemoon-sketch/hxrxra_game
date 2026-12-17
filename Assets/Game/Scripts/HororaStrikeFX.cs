using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public partial class HororaPlayer {
        // Each pair is the moving tip (with a timestamp) and its inward span.
        const int SlashSamples=20;
        readonly Vector4[] slashPath=new Vector4[SlashSamples*2];
        int slashCount;
        Material strikeInk;
        MaterialPropertyBlock strikeProps;
        struct ContactBurst {
            public Vector3 point,normal;
            public float start,weight,angle;
            public bool body,unarmed;
        }
        readonly List<ContactBurst> bursts=new(4);

        void DrawSwing(Vector3 tip,Vector3 grip,float t){
            float lead=heavy?.175f:.13f;
            float end=heavy?.13f:.105f;
            if(t< -lead||t>end+.145f)return;
            if(t<=end){
                if(slashCount<2||slashPath[0].w-slashPath[2].w>=.009f){
                    slashCount=Mathf.Min(SlashSamples,slashCount+1);
                    System.Array.Copy(slashPath,0,slashPath,2,2*(slashCount-1));
                }
                slashPath[0]=new Vector4(tip.x,tip.y,tip.z,t);
                slashPath[1]=Bar?(grip-tip)*.74f:Vector3.zero;
            }
            if(slashCount<2)return;
            strikeProps??=new MaterialPropertyBlock();
            strikeProps.SetVectorArray("_Path",slashPath);
            strikeProps.SetFloat("_Samples",slashCount);
            strikeProps.SetVector("_Stroke",new Vector4(t,end,heavy?1:0,Bar?0:1));
            // Three curve steps with a strip on either side of the bright edge.
            SubmitStrike(transform.position,slashCount*3*2);
        }

        void StrikeBurst(Vector3 point,Vector3 normal,bool body){
            // The charged cutter already emits its own circular shock front.
            if(ultimate&&UsingCutters)return;
            bursts.Add(new ContactBurst{
                point=point+normal*(body?.092f:.035f),normal=normal,start=Time.time,
                weight=(heavy?1.24f:Bar?1:.79f)*(body?1:.62f),
                angle=Impacts*2.39996f+bursts.Count,body=body,unarmed=!Bar
            });
        }

        void DrawStrikeBursts(){
            for(int i=bursts.Count-1;i>=0;i--){
                var b=bursts[i];
                float t=Time.time-b.start;
                if(t>=.43f){bursts.RemoveAt(i);continue;}
                strikeProps??=new MaterialPropertyBlock();
                strikeProps.SetVector("_Stroke",new Vector4(t,-1,b.weight,b.unarmed?1:0));
                strikeProps.SetVector("_Hit",new Vector4(b.point.x,b.point.y,b.point.z,b.angle));
                strikeProps.SetVector("_Normal",b.normal);
                // Centre flare, sparks, then a spray of dark flecks only for monster hits.
                SubmitStrike(b.point,b.body?45:17);
            }
        }

        void SubmitStrike(Vector3 center,int quads){
            if(!strikeInk)strikeInk=new Material(Resources.Load<Shader>("HororaStrike"));
            var draw=new RenderParams(strikeInk){
                camera=view,layer=gameObject.layer,worldBounds=new Bounds(center,Vector3.one*5),
                matProps=strikeProps,receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,quads*6);
            strikeProps.Clear();
        }

        void ClearStrikeFX(){
            slashCount=0;
            bursts.Clear();
        }

        void ReleaseStrikeFX(){
            ClearStrikeFX();
            if(strikeInk)Destroy(strikeInk);
        }
    }
}

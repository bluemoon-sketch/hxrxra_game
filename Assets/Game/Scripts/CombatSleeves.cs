using System;
using System.IO;
using UnityEngine;

namespace Ponyeo {
    // Sparse sleeve corrections sampled in the chest frame. They do not write
    // to the skeleton, so hand IK and the weapon grip remain authoritative.
    sealed class CombatSleeves {
        readonly SkinnedMeshRenderer skin;
        readonly Vector3[] upper, fore;
        readonly int[] shapes;
        readonly int split;
        const int Neighbors=3;
        readonly int[] nearest=new int[Neighbors+1], active=new int[Neighbors*2];
        readonly float[] distance=new float[Neighbors+1];
        int count;

        public CombatSleeves(SkinnedMeshRenderer skin,string folder) {
            this.skin=skin;
            var data=Resources.Load<TextAsset>(folder+"/CombatSleeves");
            if(!data) throw new InvalidDataException(folder+" sleeve poses missing");
            using var reader=new BinaryReader(new MemoryStream(data.bytes));
            split=reader.ReadInt32();
            int right=reader.ReadInt32();
            if(split<=Neighbors||right<=Neighbors||reader.BaseStream.Length!=8+24*(split+right))
                throw new InvalidDataException(folder+" invalid sleeve poses");
            if(folder=="PearSunday" && skin.sharedMesh.blendShapeCount!=12+split+right)
                throw new InvalidDataException(folder+" unexpected shape count");
            shapes=new int[split+right];
            upper=new Vector3[shapes.Length];
            fore=new Vector3[shapes.Length];
            Vector3 Read()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int i=0;i<shapes.Length;i++){
                upper[i]=Read();
                fore[i]=Read();
                shapes[i]=skin.sharedMesh.GetBlendShapeIndex("CombatFold"+i.ToString("000"));
                if(shapes[i]<0) throw new InvalidDataException(folder+" missing sleeve shape "+i);
            }
        }

        public void Apply(bool equipped,Vector3 left,Vector3 leftFore,Vector3 right,Vector3 rightFore) {
            for(int i=0;i<count;i++) skin.SetBlendShapeWeight(active[i],0);
            count=0;
            if(!equipped)return;
            Fit(0,split,left,leftFore*.4f);
            Fit(split,shapes.Length,right,rightFore*.4f);
        }

        void Fit(int start,int end,Vector3 arm,Vector3 wrist) {
            for(int i=0;i<=Neighbors;i++)distance[i]=float.PositiveInfinity;
            for(int i=start;i<end;i++){
                float d=(arm-upper[i]).sqrMagnitude+(wrist-fore[i]).sqrMagnitude;
                if(d>=distance[Neighbors])continue;
                int slot=Neighbors;
                while(slot>0&&d<distance[slot-1]){
                    distance[slot]=distance[slot-1];
                    nearest[slot]=nearest[slot-1];
                    slot--;
                }
                distance[slot]=d;
                nearest[slot]=i;
            }
            // Compact support prevents a distant pose from pulling on the cuff.
            float fade=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.15f,.45f,Mathf.Sqrt(distance[0])));
            if(fade<=0)return;
            float radius=Mathf.Max(.00001f,Mathf.Sqrt(distance[Neighbors]));
            float total=0;
            for(int i=0;i<Neighbors;i++){
                float d=Mathf.Sqrt(distance[i]);
                float w=1-d/radius;
                d=Mathf.Max(.00005f,d);
                distance[i]=w*w/(d*Mathf.Sqrt(d));
                total+=distance[i];
            }
            if(total<=0)return;
            for(int i=0;i<Neighbors;i++){
                int id=shapes[nearest[i]];
                skin.SetBlendShapeWeight(id,100*fade*distance[i]/total);
                active[count++]=id;
            }
        }
    }
}


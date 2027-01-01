using System;
using System.IO;
using UnityEngine;

namespace Ponyeo {
    // Sparse, pose-space corrections for the inside of the Midnight Track trousers.
    // Keys use relative joint axes, so root motion, facing and clip speed are immaterial.
    sealed class TrackPleats {
        const int Neighbours = 4;
        const int Dimensions = 36;
        readonly SkinnedMeshRenderer skin;
        readonly Transform[] joints = new Transform[5];
        readonly Matrix4x4[] bind = new Matrix4x4[5], frame = new Matrix4x4[5];
        readonly int[] folds, shapes;
        readonly float[] samples, pose = new float[Dimensions];
        readonly int[] nearest = new int[Neighbours+1], active = new int[Neighbours];
        readonly float[] distances = new float[Neighbours+1];
        int count;

        public TrackPleats(SkinnedMeshRenderer track) {
            skin = track;
            var mesh = track.sharedMesh;
            var bones = track.bones;
            var rest = mesh.bindposes;
            string[] names = { "Hips", "Thigh.L", "Shin.L", "Thigh.R", "Shin.R" };
            for (int i=0; i<names.Length; i++) {
                int index = Array.FindIndex(bones, b => b && b.name == names[i]);
                if (index<0) throw new InvalidOperationException("Missing tracksuit bone "+names[i]);
                joints[i] = bones[index];
                bind[i] = rest[index]*Matrix4x4.Scale(new Vector3(-.01f,.01f,.01f));
            }
            string[] baseFolds = { "KneeL","KneeR","HipL","HipR","KickR","SeatR",
                                   "DrapeL","DrapeR","LapL","LapR","StrideL","StrideR" };
            folds = Array.ConvertAll(baseFolds, mesh.GetBlendShapeIndex);
            var data = Resources.Load<TextAsset>("MidnightTrack/Pleats");
            using var reader = new BinaryReader(new MemoryStream(data.bytes));
            if (reader.ReadInt32()!=Dimensions || Array.Exists(folds, i=>i<0))
                throw new InvalidDataException("Midnight Track fold data mismatch");
            shapes = new int[reader.ReadInt32()];
            samples = new float[shapes.Length*Dimensions];
            for (int i=0; i<shapes.Length; i++) {
                int id = reader.ReadInt32();
                shapes[i] = id<0 ? -1 : mesh.GetBlendShapeIndex("Pleat"+id.ToString("000"));
                if (id>=0 && shapes[i]<0) throw new InvalidDataException("Missing tracksuit correction "+id);
                for (int j=0; j<Dimensions; j++) samples[i*Dimensions+j] = reader.ReadSingle();
            }
        }

        public void Apply(bool bracing) {
            for (int i=0; i<count; i++) skin.SetBlendShapeWeight(active[i],0);
            count = 0;
            if (bracing) return; // This sequence has a dedicated lining and silhouette.
            for (int i=0; i<joints.Length; i++) frame[i] = joints[i].localToWorldMatrix*bind[i];
            for (int i=1; i<frame.Length; i++) {
                var relative = frame[(i&1)==1 ? 0 : i-1].inverse*frame[i];
                for (int j=0; j<6; j++) pose[(i-1)*6+j] = relative[4+j+j/3];
            }
            for (int i=0; i<folds.Length; i++) pose[24+i] = skin.GetBlendShapeWeight(folds[i])*.0045f;

            // The fifth key sets the support radius. A departing neighbour reaches
            // zero weight before its slot changes, including during cross-fades.
            for (int i=0; i<=Neighbours; i++) distances[i] = float.PositiveInfinity;
            for (int i=0; i<shapes.Length; i++) {
                float d = 0;
                // Partial squared distances can only grow. Stop once this
                // pose cannot enter the five closest keys.
                int offset=i*Dimensions;
                for (int j=0; j<Dimensions; j+=3) {
                    float x=pose[j]-samples[offset+j];
                    float y=pose[j+1]-samples[offset+j+1];
                    float z=pose[j+2]-samples[offset+j+2];
                    d+=x*x;
                    d+=y*y;
                    d+=z*z;
                    if (d>=distances[Neighbours]) break;
                }
                if (d>=distances[Neighbours]) continue;
                int slot=Neighbours;
                while (slot>0 && d<distances[slot-1]) {
                    distances[slot]=distances[slot-1];
                    nearest[slot]=nearest[slot-1];
                    slot--;
                }
                distances[slot]=d;
                nearest[slot]=i;
            }
            float total=0;
            for (int i=0; i<Neighbours; i++) {
                float t=1-distances[i]/Mathf.Max(1e-8f,distances[Neighbours]);
                distances[i]=t*t/(distances[i]+.00003f);
                total+=distances[i];
            }
            for (int i=0; i<Neighbours && total>0; i++) {
                int shape=shapes[nearest[i]];
                if (shape<0 || distances[i]<=0) continue;
                skin.SetBlendShapeWeight(shape,100*distances[i]/total);
                active[count++]=shape;
            }
        }
    }
}

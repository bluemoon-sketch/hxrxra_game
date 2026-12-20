using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo
{
    // The internist has a permanent tilt in bind space. Camera anchors use
    // the sculpt's anatomical axes, not the axes of the neck animation.
    internal sealed class WatcherFace : IDisposable
    {
        static readonly Vector3 Axis = new(.337011f, -.061922f, .939462f);
        static readonly Vector3 Crown = new(.611904f, .77276f, -.168572f);
        readonly Transform actor, head;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh original;
        readonly Material[] originalMaterials;
        readonly Matrix4x4 bind;
        Mesh portrait;
        Material detail;
        float gape;

        Matrix4x4 Pose => head ? head.localToWorldMatrix * bind : actor.localToWorldMatrix;
        internal Vector3 Forward => Pose.MultiplyVector(Axis).normalized;
        internal Vector3 Up => Pose.MultiplyVector(Crown).normalized;
        internal Vector3 Center => Pose.MultiplyPoint3x4(new Vector3(.4994f,1.8276f,.439f)
            - Crown * (.012f + .047f * gape) + Axis * (.006f + .011f * gape));
        internal float Height => Pose.MultiplyVector(Crown).magnitude * (.302f + .103f * gape);

        internal WatcherFace(Transform actor)
        {
            this.actor = actor;
            skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
            original = skin ? skin.sharedMesh : null;
            if (!original) return;
            var bones = skin.bones;
            int index = Array.FindIndex(bones, b => b && b.name == "Head");
            if (index < 0) return;
            head = bones[index];
            bind = original.bindposes[index];
            var data = Resources.Load<TextAsset>("WatcherFace");
            var shader = Resources.Load<Shader>("WatcherDetail");
            if (!data || !shader || !original.isReadable) return;
            using var stream = new BinaryReader(new MemoryStream(data.bytes));
            if (stream.ReadInt32() != 0x31434657 || stream.ReadInt32() != original.vertexCount)
            {
                Debug.LogWarning("WatcherFace needs rebaking for this internist mesh.", actor);
                return;
            }
            originalMaterials = skin.sharedMaterials;
            portrait = ReadSculpt(stream, index);
            detail = new Material(shader) { name = "Internist • enamel & metal" };
            skin.sharedMesh = portrait;
            skin.sharedMaterials = new[] { originalMaterials[0], detail };
        }

        static Vector3[] Vectors(BinaryReader input, int count)
        {
            var result = new Vector3[count];
            for (int i=0; i<count; i++)
                result[i] = new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            return result;
        }

        static int[] Indices(BinaryReader input)
        {
            var indices = new int[input.ReadInt32()];
            for (int i=0; i<indices.Length; i++) indices[i] = input.ReadInt32();
            return indices;
        }

        // Blender exports three absolute poses in the original skin's bind
        // space. Only new dental, facial and instrument details are rigid.
        Mesh ReadSculpt(BinaryReader input, int bone)
        {
            int count = input.ReadInt32();
            var mesh = new Mesh { name = "Internist • portrait",
                indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var basis = Vectors(input, count);
            mesh.vertices = basis;
            var uv = original.uv;
            var weights = original.boneWeights;
            var colors = new Color32[count];
            Array.Resize(ref uv, count);
            Array.Resize(ref weights, count);
            for (int i=original.vertexCount; i<count; i++)
            {
                colors[i] = new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),input.ReadByte());
                weights[i] = new BoneWeight { boneIndex0=bone, weight0=1 };
            }
            mesh.colors32 = colors;
            mesh.uv = uv;
            mesh.bindposes = original.bindposes;
            mesh.boneWeights = weights;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(Indices(input),0);
            mesh.SetTriangles(Indices(input),1);
            mesh.RecalculateNormals();
            var rest = mesh.normals;
            var sourceNormals = original.normals;
            var sourceVertices = original.vertices;
            for (int i=0; i<sourceVertices.Length; i++)
                if (sourceVertices[i] == basis[i]) rest[i] = sourceNormals[i];
            var tangents = original.tangents;
            Array.Resize(ref tangents, count);
            foreach (string name in new[] { "Unhinge", "Rictus" })
            {
                var pose = Vectors(input, count);
                mesh.vertices = pose;
                mesh.RecalculateNormals();
                var normals = mesh.normals;
                for (int i=0; i<count; i++)
                {
                    pose[i] -= basis[i];
                    normals[i] = pose[i].sqrMagnitude > 1e-12f ? normals[i]-rest[i] : Vector3.zero;
                }
                mesh.AddBlendShapeFrame(name, 100, pose, normals, null);
            }
            mesh.vertices = basis;
            mesh.normals = rest;
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
            return mesh;
        }

        internal void Sample(float seconds)
        {
            if (!portrait || !skin) return;
            float t = seconds;
            float Ease(float a, float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float active = t < 0 ? 0 : 1 - Ease(.9f,1.41f);
            gape = active * (.47f + .27f*Ease(0,.09f) - .12f*Ease(.09f,.21f)
                + .38f*Ease(.21f,.33f) - .18f*Ease(.38f,.54f) + .15f*Ease(.54f,.69f));
            float snarl = active * (.4f + .6f*Ease(.16f,.33f) - .42f*Ease(.35f,.49f)
                + .17f*Mathf.Sin((t-.33f)*47)*Ease(.34f,.48f));
            skin.SetBlendShapeWeight(0,gape*100);
            skin.SetBlendShapeWeight(1,snarl*100);
        }

        public void Dispose()
        {
            if (skin && portrait && skin.sharedMesh == portrait)
            {
                Sample(-1);
                skin.sharedMesh = original;
                skin.sharedMaterials = originalMaterials;
            }
            if (portrait) UnityEngine.Object.Destroy(portrait);
            if (detail) UnityEngine.Object.Destroy(detail);
            portrait = null;
            detail = null;
        }
    }
}

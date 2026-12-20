using System;
using UnityEngine;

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
        // Midpoint between the portrait's upper and lower lip loops, in bind space.
        internal Vector3 Mouth => Pose.MultiplyPoint3x4(new Vector3(.4994f,1.8276f,.439f)
            - Crown * (.10f + .033f * gape) + Axis * (.0035f - .004f * gape));
        internal const float Contact = .33f;

        internal WatcherFace(Transform actor)
        {
            this.actor = actor;
            skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
            original = skin ? skin.sharedMesh : null;
            if (!original || original.vertexCount != 33278) return;
            var bones = skin.bones;
            int index = Array.FindIndex(bones, b => b && b.name == "Head");
            if (index < 0) return;
            head = bones[index];
            bind = original.bindposes[index];
            var sculpt = Resources.Load<Mesh>("WatcherPortrait");
            var shader = Resources.Load<Shader>("WatcherDetail");
            if (!sculpt || !shader || sculpt.bindposes.Length != bones.Length ||
                sculpt.blendShapeCount != 2)
            {
                Debug.LogWarning("Missing or incompatible internist portrait.", actor);
                return;
            }
            originalMaterials = skin.sharedMaterials;
            portrait = sculpt;
            detail = new Material(shader) { name = "Internist • enamel & metal" };
            detail.SetTexture("_BaseMap", originalMaterials[0].GetTexture("_BaseMap"));
            skin.sharedMesh = portrait;
            skin.sharedMaterials = new[] { originalMaterials[0], detail };
        }

        internal void Sample(float seconds)
        {
            if (!portrait || !skin || skin.sharedMesh != portrait) return;
            float t = seconds;
            float Ease(float a, float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            // Bare the teeth, drive the open jaw into the lens, then bite down.
            gape = Ease(.012f,.19f) - Ease(Contact+.018f,Contact+.112f);
            float snarl = t < 0 ? 0 : (.32f + .68f*Ease(.06f,.29f)) * (1-Ease(.45f,.96f));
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
            if (detail)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(detail);
                else UnityEngine.Object.DestroyImmediate(detail);
            }
            portrait = null;
            detail = null;
        }
    }
}

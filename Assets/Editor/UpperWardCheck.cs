using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    // Also visible while scrubbing the Animation window in Prefab Mode.
    [DrawGizmo(GizmoType.Selected | GizmoType.InSelectionHierarchy)]
    static void ShowRig(Animation animation, GizmoType mode)
    {
        var root=animation.transform;
        if(!animation.clip || !AssetDatabase.GetAssetPath(animation.clip).StartsWith(Base+"/")) return;
        var color=Gizmos.color;
        foreach(var joint in root.GetComponentsInChildren<Transform>())
        {
            if(joint==root) continue;
            Gizmos.color=joint.name.StartsWith("Leg") ? new Color(.52f,.85f,.82f) : new Color(1,.72f,.43f);
            Gizmos.DrawWireSphere(joint.position,joint.name=="Head"?.102f:.026f);
            if(joint.parent!=root) Gizmos.DrawLine(joint.position,joint.parent.position);
            if(joint.name=="Head") Gizmos.DrawRay(joint.position,joint.forward*.19f);
        }
        Gizmos.color=color;
    }

    public static void Batch()
    {
        Generate();
        Verify();
    }

    [MenuItem("Horora/Hospital/Verify 2F monster motions")]
    public static void Verify()
    {
        int count=0, attacks=0;
        foreach(Kind k in Enum.GetValues(typeof(Kind)))
        {
            string folder=Base+"/"+k;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+".prefab");
            var go=UnityEngine.Object.Instantiate(prefab);
            var sample=new Mesh();
            try
            {
                var skin=go.GetComponent<SkinnedMeshRenderer>();
                if(!skin || !skin.sharedMesh || !skin.sharedMaterial || !skin.sharedMaterial.GetTexture("_BaseMap")
                    || !skin.sharedMaterial.GetTexture("_BumpMap") || skin.bones.Any(t=>!t)
                    || skin.sharedMesh.bindposes.Length!=skin.bones.Length || skin.sharedMesh.boneWeights.Length!=skin.sharedMesh.vertexCount)
                    throw new Exception("Incomplete skin "+k);
                foreach(var w in skin.sharedMesh.boneWeights)
                {
                    float sum=w.weight0+w.weight1+w.weight2+w.weight3;
                    if(!float.IsFinite(sum)||Abs(sum-1)>.001f || w.weight3<0 ||
                        Max(Max(w.boneIndex0,w.boneIndex1),Max(w.boneIndex2,w.boneIndex3))>=skin.bones.Length)
                        throw new Exception("Invalid skin weights "+k);
                }
                var animation=go.GetComponent<Animation>();
                var files=AnimationUtility.GetAnimationClips(go);
                bool patient=k is Kind.OxygenPatient or Kind.CastPatient or Kind.IVPatient;
                if(files.Length!=Moves[(int)k].Length+(k==Kind.OxygenPatient?9:patient?7:k==Kind.Surgeon?6:5)||animation.clip.name!="Idle")
                    throw new Exception("Clip count or default "+k);
                var rig=go.GetComponentsInChildren<Transform>().Skip(1).ToArray();
                var feet=rig.Where(t=>t.name.StartsWith("Leg")&&t.name.EndsWith("Tip")).ToArray();
                if(feet.Length!=(k==Kind.SpiderPatient?8:2)) throw new Exception("Leg count "+k);
                var reference=rig.Select(t=>t.position).ToArray();
                foreach(var clip in files)
                {
                    bool loop=clip.name is "Walk" or "Run" or "Idle";
                    if(!clip.legacy || (clip.wrapMode==WrapMode.Loop)!=loop ||
                        AnimationUtility.GetCurveBindings(clip).Any(b=>go.transform.Find(b.path)==null))
                        throw new Exception("Invalid binding "+k+" "+clip.name);
                    int frames=RoundToInt(clip.length*30);
                    clip.SampleAnimation(go,0);
                    var first=rig.Select(t=>t.localRotation).ToArray();
                    var hip=rig[0].position;
                    var last=(Quaternion[]) first.Clone();
                    float amplitude=0, jump=0, low=100, delta=0, minHeight=100;
                    for(int i=1;i<=frames;i++)
                    {
                        clip.SampleAnimation(go,i/30f);
                        skin.BakeMesh(sample);
                        sample.RecalculateBounds();
                        var bounds=sample.bounds;
                        if(!float.IsFinite(bounds.size.sqrMagnitude+ bounds.center.sqrMagnitude)
                           || bounds.size.sqrMagnitude>35 || sample.vertexCount!=skin.sharedMesh.vertexCount)
                            throw new Exception("Invalid baked mesh "+k+" "+clip.name);
                        minHeight=Min(minHeight,bounds.min.y);
                        for(int j=0;j<rig.Length;j++)
                        {
                            var q=rig[j].localRotation;
                            float angle=Quaternion.Angle(last[j],q);
                            if(!float.IsFinite(angle+rig[j].position.sqrMagnitude))
                                throw new Exception("NaN "+k+" "+clip.name);
                            jump=Max(angle,jump);
                            amplitude=Max(amplitude,Quaternion.Angle(first[j],q));
                            last[j]=q;
                            if(rig[j].name.StartsWith("Leg") && rig[j].name.EndsWith("Tip"))
                            {
                                low=Min(low,rig[j].position.y-reference[j].y);
                                if(clip.name=="Idle") delta=Max(delta,Vector3.Distance(rig[j].position,reference[j]));
                            }
                        }
                    }
                    bool recovery=clip.name is "Fall" or "GetUp";
                    if(recovery||clip.name=="Launch"){
                        // Check the seam into the next motion for non-looping sequences.
                        string next=clip.name switch { "Launch"=>"Run", "Fall"=>"GetUp", _=>"Fall" };
                        var other=files.Single(c=>c.name==next);
                        other.SampleAnimation(go,0);
                        first=rig.Select(t=>t.localRotation).ToArray();
                        hip=rig[0].position;
                        clip.SampleAnimation(go,clip.length);
                    }
                    if(amplitude<1 || rig.Where((t,i)=>Quaternion.Angle(t.localRotation,first[i])>.1f).Any()
                        || Vector3.Distance(hip,rig[0].position)>.0001f)
                        throw new Exception("Empty or discontinuous motion "+k+" "+clip.name);
                    if(jump>50 || (recovery?minHeight:low)<-.015f || delta>.02f)
                        throw new Exception($"Unexpected pose in {k} {clip.name}, step {jump}, foot {low}, drift {delta}");
                    Debug.Log($"2F {k} {clip.name} angle={amplitude:F1} step={jump:F1} low={low:F3} slide={delta:F3} bottom={minHeight:F3}");
                    count++;
                    if(clip.name.StartsWith("Attack")) attacks++;
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); UnityEngine.Object.DestroyImmediate(go); }
        }
        if(count!=62||attacks!=21) throw new Exception("Missing motion");
        Debug.Log($"2F verified {count} clips including {attacks} attacks.");
    }
}

using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

public sealed partial class UpperWardRig
{
    [Serializable] class Take
    {
        public string id;
        public List<int> coords=new();
    }
    [Serializable] class Actor
    {
        public string name;
        public string[] bones;
        public int[] parents;
        public List<Take> moves=new();
    }
    [MenuItem("Horora/Hospital/Export 2F motion preview")]
    public static void Capture()
    {
        Verify();
        using var output = new StringWriter();
        output.Write("const poses=[");
        foreach(Kind k in Enum.GetValues(typeof(Kind)))
        {
            var go=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Base+"/"+k+".prefab"));
            try
            {
                var rig=go.GetComponentsInChildren<Transform>().Skip(1).ToArray();
                var actor=new Actor{name=k.ToString(),bones=rig.Select(t=>t.name).ToArray(),
                    parents=rig.Select(t=>Array.IndexOf(rig,t.parent)).ToArray()};
                foreach(var clip in AnimationUtility.GetAnimationClips(go))
                {
                    var take=new Take{id=clip.name};
                    actor.moves.Add(take);
                    for(int i=0;i<=Mathf.RoundToInt(clip.length*30);i++)
                    {
                        clip.SampleAnimation(go,i/30f);
                        foreach(var joint in rig)
                        {
                            var p=joint.position;
                            var f=joint.forward;
                            var up=joint.up;
                            foreach(var vec in new[]{p,f,up})
                                for(int c=0;c<3;c++) take.coords.Add(Mathf.RoundToInt(vec[c]*1000));
                        }
                    }
                }
                output.WriteLine(JsonUtility.ToJson(actor)+",");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }

        }
        output.WriteLine("];");
        File.WriteAllText("Docs/Hospital/2F-Monsters/UpperPoses.js", output.ToString());
    }
}

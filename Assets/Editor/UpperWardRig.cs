using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    enum Kind { Surgeon, Internist, SpiderPatient, OxygenPatient, CastPatient, IVPatient }
    const string Base = "Assets/Game/Art/Hospital/Monsters/UpperWard";
    readonly Kind kind;
    readonly GameObject root;
    readonly List<Transform> joints = new();
    readonly Dictionary<string,Vector3> bind = new();
    readonly Dictionary<string,Transform> bone = new();
    readonly List<AnimationClip> clips = new();
    Ponyeo.OxygenHose hose;
    string Folder => Base + "/" + kind;
    bool Spider => kind == Kind.SpiderPatient;
    bool Chief => kind == Kind.Surgeon;
    static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
    static string Side(int i) => i > 0 ? "R" : "L";
    static readonly int[] Sides = {-1,1};

    void Joint(string name,string parent,Vector3 position)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent == null ? root.transform : bone[parent],false);
        t.position = bind[name] = position;
        joints.Add(bone[name] = t);
    }

    UpperWardRig(Kind species)
    {
        kind = species;
        root = new GameObject(kind.ToString());
        Skeleton();
    }

    // Solve in model space, preserving link lengths and the authored plane of flexion.
    void Reach(string chain,Vector3 goal,Vector3 pole,bool flat)
    {
        var a = bone[chain];
        var b = bone[chain+"Mid"];
        var c = bone[chain+"Tip"];
        float upper = b.localPosition.magnitude, lower = c.localPosition.magnitude;
        var delta = goal-a.position;
        float d = Clamp(delta.magnitude, Abs(upper-lower)+.0001f, upper+lower-.0001f);
        float x = (d*d+upper*upper-lower*lower)/(2*d);
        var forward = delta.normalized;
        var bend = Vector3.ProjectOnPlane(pole,forward).normalized;
        var link = forward*x+bend*Sqrt(Max(0,upper*upper-x*x));
        a.rotation = Quaternion.FromToRotation(b.localPosition,link);
        b.rotation = Quaternion.FromToRotation(c.localPosition,forward*d-link);
        if(flat) c.rotation = Quaternion.identity;
    }

    void Rotate(string name,float x,float y=0,float z=0)
        => bone[name].localRotation *= Quaternion.Euler(x,y,z);

    void Reset()
    {
        bone["Hip"].position = bind["Hip"];
        foreach(var joint in joints) joint.localRotation = Quaternion.identity;
        if(hose!=null)
            for(int i=1;i<Ponyeo.OxygenHose.Count;i++)
                bone[Ponyeo.OxygenHose.Name(i)].localPosition=Ponyeo.OxygenHose.Bind(i)-Ponyeo.OxygenHose.Bind(i-1);
    }

    static T Save<T>(T value, string path) where T:UnityEngine.Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old) { AssetDatabase.CreateAsset(value,path); return value; }
        EditorUtility.CopySerialized(value,old);
        EditorUtility.SetDirty(old);
        UnityEngine.Object.DestroyImmediate(value);
        return old;
    }

    void BakeClip(string name,float duration,Action<string,float> pose=null,string output=null)
    {
        bool loop = name is "Walk" or "Run" or "Idle";
        int steps = RoundToInt(duration*30);
        var clip = new AnimationClip { name=name, frameRate=30, legacy=true,
            wrapMode=loop ? WrapMode.Loop : WrapMode.Once };
        var rotations = new Quaternion[joints.Count,steps+1];
        var offsets = new Vector3[steps+1];
        var extension=name=="AttackHose"?new Vector3[joints.Count,steps+1]:null;
        for(int frame=0; frame<=steps; ++frame)
        {
            Reset();
            float phase=frame==steps && loop ? 0 : (float)frame/steps;
            if(pose==null)Pose(name,phase);
            else pose(name,phase);
            hose?.Pose(name,phase,0,true);
            offsets[frame] = joints[0].localPosition;
            for(int k=0;k<joints.Count;++k)
            {
                var q = joints[k].localRotation;
                if(frame>0 && Quaternion.Dot(q,rotations[k,frame-1])<0)
                    q = new Quaternion(-q.x,-q.y,-q.z,-q.w);
                rotations[k,frame] = q;
                if(extension!=null)extension[k,frame]=joints[k].localPosition;
            }
        }
        Reset();
        void Curve(int k,string property,Func<int,float> value)
        {
            var keys = new List<Keyframe>();
            for(int i=0;i<=steps;i++)
            {
                float prev = value(i>0 ? i-1 : loop ? steps-1 : 0);
                float next = value(i<steps ? i+1 : loop ? 1 : steps);
                float slope = (next-prev)*15;
                keys.Add(new Keyframe(i/30f,value(i),slope,slope));
            }
            var curve = new AnimationCurve(keys.ToArray());
            clip.SetCurve(AnimationUtility.CalculateTransformPath(joints[k],root.transform),
                typeof(Transform),property,curve);
        }
        for(int c=0;c<3;c++) Curve(0,"localPosition."+"xyz"[c],f=>offsets[f][c]);
        if(extension!=null)
            for(int k=joints.IndexOf(bone["Hose"])+1;k<joints.Count;k++)
                for(int c=0;c<3;c++) Curve(k,"localPosition."+"xyz"[c],f=>extension[k,f][c]);
        for(int k=0;k<joints.Count;k++)
            for(int c=0;c<4;c++) Curve(k,"localRotation."+"xyzw"[c],f=>rotations[k,f][c]);
        clip.EnsureQuaternionContinuity();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip,settings);
        clips.Add(Save(clip,(output??Folder)+"/"+name+".anim"));
    }

    static readonly (string,float)[][] Moves = {
        new[]{("AttackHeavySaw",2.4f),("AttackHeavyCross",2.1f),("AttackScalpel",.87f),
              ("AttackForceps",1.03f),("AttackGrab",2.53f)},
        new[]{("AttackStethoscope",1.23f),("AttackNeck",1.57f),("AttackBackhand",1.07f)},
        new[]{("AttackPounce",1.57f),("AttackScythe",1.23f),("AttackPin",1.8f),
              ("AttackWeb",2.6f),("Ascend",1.7f),("Descend",1.6f),("AttackBite",2.4f)},
        new[]{("AttackHose",1.43f),("AttackLatch",2.33f),("AttackTwin",1.37f)},
        new[]{("AttackHammer",3.6f),("AttackSweep",1.87f)},
        new[]{("AttackIV",1.2f),("AttackClaw",.83f),("AttackRetch",2.7f)}
    };

    void Build()
    {
        try
        {
            if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Base,root.name);
            int id=(int)kind;
            BakeClip("Idle",new[]{3.4f,3.8f,2.6f,2.8f,3.2f,3.6f}[id]);
            BakeClip("Walk",new[]{1.47f,1.3f,.87f,1.1f,1.43f,1.23f}[id]);
            if(Chief)BakeClip("Run",.8f);
            if(kind==Kind.OxygenPatient){
                BakeClip("Launch",10f/30);
                BakeClip("Run",16f/30);
            }
            BakeClip("HitLeft",Chief?.6f:.43f);
            BakeClip("HitRight",Chief?.67f:.5f);
            BakeClip("HitHeavy",Chief?.97f:.77f);
            foreach(var move in Moves[id]) BakeClip(move.Item1,move.Item2);

            BindModel();
            if(Spider)root.AddComponent<Ponyeo.SpiderEyes>();
            if(kind is Kind.OxygenPatient or Kind.CastPatient or Kind.IVPatient)
                PatientRecoveryClips.Append(root,Folder,clips);
            var anim = root.AddComponent<Animation>();
            AnimationUtility.SetAnimationClips(anim,clips.ToArray());
            anim.clip = clips[0];
            anim.playAutomatically = true;
            if(!PrefabUtility.SaveAsPrefabAsset(root,Folder+".prefab"))
                throw new InvalidOperationException(Folder);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [MenuItem("Horora/Hospital/Bake cast patient")]
    public static void BakeCast()
    {
        new UpperWardRig(Kind.CastPatient).Build();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Horora/Hospital/Bake spider patient")]
    public static void BakeSpider()
    {
        new UpperWardRig(Kind.SpiderPatient).Build();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Horora/Hospital/Bake oxygen patient")]
    public static void BakeOxygen()
    {
        new UpperWardRig(Kind.OxygenPatient).Build();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Horora/Hospital/Bake IV patient")]
    public static void BakeIV()
    {
        new UpperWardRig(Kind.IVPatient).Build();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Horora/Hospital/Bake 2F monster motions")]
    public static void Generate()
    {
        if(!AssetDatabase.IsValidFolder(Base))
            AssetDatabase.CreateFolder("Assets/Game/Art/Hospital/Monsters","UpperWard");
        foreach(Kind k in Enum.GetValues(typeof(Kind))) new UpperWardRig(k).Build();
        AssetDatabase.SaveAssets();
    }
}

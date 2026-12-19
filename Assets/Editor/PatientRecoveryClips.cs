using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

// Both ward rigs face +Z with identity bind rotations. Solve in model space so
// the arms can catch the torso while the pelvis and spine turn independently.
public sealed class PatientRecoveryClips {
    readonly GameObject root;
    readonly SkinnedMeshRenderer skin;
    readonly Dictionary<string,Transform> bones;
    readonly Transform hip;
    readonly Vector3 rest;
    readonly bool ward,cast,iv;
    readonly Ponyeo.OxygenHose hose;
    readonly Mesh sample=new Mesh();
    readonly Dictionary<Transform,Vector3> offsets;

    PatientRecoveryClips(GameObject go){
        root=go;
        skin=go.GetComponent<SkinnedMeshRenderer>();
        hip=go.transform.Find("Hip");
        bones=hip.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
        offsets=bones.Values.ToDictionary(t=>t,t=>t.localPosition);
        rest=hip.localPosition;
        ward=go.name=="WardPatient";
        cast=go.name=="CastPatient";
        iv=go.name=="IVPatient";
        if(go.name=="OxygenPatient")hose=new Ponyeo.OxygenHose(go.transform,bones["Hose"]);
    }

    static float Ease(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
    void Pose(float t,bool rising){
        float Ramp(float a,float b)=>Ease(a,b,t);
        float Pulse(float a,float b,float c)=>Ramp(a,b)-Ramp(b,c);
        // Knees hit first. The hands briefly take the weight before the elbows give.
        // Getting up uses a separate beat: twitch, failed push, plant a foot, heave.
        float recoil=rising?0:Pulse(0,.105f,.32f);
        float kneel=rising?1-Ramp(.62f,.91f):Ramp(.11f,.42f);
        float fold=rising?1-Ramp(.34f,.68f):Ramp(.36f,.72f);
        float land=rising?1-Ramp(.24f,.50f):Ramp(.56f,.78f);
        float catchBody=rising?Pulse(.13f,.4f,.77f):Pulse(.22f,.48f,.75f);
        float bounce=rising?Pulse(.06f,.17f,.27f):Pulse(.78f,.84f,.98f);
        float heave=rising?Pulse(.55f,.735f,.94f):Pulse(.40f,.48f,.62f);
        float lurch=rising?Pulse(.76f,.89f,1):0;
        float nod=rising?Pulse(.05f,.14f,.23f)+Pulse(.32f,.46f,.7f):Pulse(.17f,.33f,.53f);
        float side=cast||ward?1:-1;
        float tilt=side*(12*recoil-9*catchBody+6*land+14*heave-7*lurch);
        float flat=iv?83:ward?67:cast?55:34;
        float spine=-19*recoil+9*kneel+(flat-9)*fold-9*bounce+12*heave-5*lurch;
        hip.localPosition=rest+new Vector3(side*(.048f*land+.085f*heave-.045f*recoil),0,
            -.063f*recoil+.19f*kneel-.19f*fold-.12f*heave);
        void Turn(string name,float pitch,float yaw=0,float roll=0)=>
            bones[name].rotation=Quaternion.Euler(pitch,yaw,roll);
        Turn("Hip",13*kneel+68*fold-4*recoil,-tilt*.45f,tilt*.38f);
        Turn("Chest",spine,tilt,tilt*.85f);
        if(!ward)bones["Neck"].localRotation=Quaternion.Euler(-4*land-6*bounce,0,-tilt*.35f);
        bones["Head"].localRotation=Quaternion.Euler(-22*recoil+nod*(rising?-21:21)+8*heave-8*land,
            side*(55*land+13*recoil-20*bounce),-tilt+side*(7*nod-9*land));

        for(int sign=-1;sign<=1;sign+=2){
            string s=sign>0?"R":"L";
            bool lead=sign==side;
            float lag=lead?0:.065f;
            float bend=rising?1-Ramp(.68f-lag,.94f-lag):Ramp(.09f+lag,.39f+lag);
            float tuck=rising?1-Ramp(.37f+lag,.65f+lag):Ramp(.42f+lag,.78f+lag);
            // Bring the knee underneath the chest before straightening the shin.
            float plant=rising?Pulse(.41f,.62f,.92f)*(lead?1:.12f):Pulse(.1f,.27f,.45f)*.57f;
            float step=rising?Pulse(.54f,.71f,.9f)*(lead?1:.12f):plant;
            string thigh=ward?"Thigh"+s:"Leg"+s+"0";
            string knee=ward?"Knee"+s:thigh+"Mid";
            string foot=ward?"Foot"+s:thigh+"Tip";
            float Angle(string child){
                var v=bones[child].localPosition;
                return Atan2(-v.z,-v.y)*Rad2Deg;
            }
            Turn(thigh,(-18-Angle(knee))*bend+93*tuck-53*plant,sign*8*bend,sign*(10*bend+5*plant));
            Turn(knee,(106-Angle(foot))*bend-6*tuck-72*step,sign*5*bend,sign*4*bend);
            Turn(foot,122*bend+9*tuck-104*step,sign*12*bend,sign*6*tuck);

            float reach=rising?1-Ramp(.60f+lag,.88f+lag):Ramp(.18f+lag,.50f+lag);
            float drop=rising?1-Ramp(.23f+lag,.57f+lag):Ramp(.48f+lag,.76f+lag);
            if(iv&&sign>0){
                // Keep the line taut as the raised wrist follows the shoulder.
                float trail=rising?1-Ramp(.38f,.87f):Ramp(.39f,.86f);
                Turn("ArmR",99*trail-15*recoil,12*trail,-22*kneel);
                Turn("ArmRMid",93*trail-16*bounce,-5*trail,9*kneel);
                Turn("ArmRTip",94*trail,0,9*kneel);
                Turn("Bag",84*trail+15*catchBody-17*bounce,0,-18*kneel);
                continue;
            }
            bool heavy=cast&&sign<0;
            string shoulder=ward?"Shoulder"+s:"Arm"+s;
            string elbow=ward?"Elbow"+s:shoulder+"Mid";
            string wrist=ward?"Wrist"+s:shoulder+"Tip";
            float brace=heavy?48:iv?5:cast?8:ward?15:28;
            float swing=heavy?79:iv?42:ward?49:69;
            float spread=heavy?14:lead?35:23;
            Turn(shoulder,(-Angle(elbow)+brace)*reach+(83-brace)*drop-18*recoil,
                -sign*8*drop,sign*(spread*reach+13*recoil-6*bounce));
            Turn(elbow,(-Angle(wrist)-swing)*reach-(91-swing)*drop-18*recoil,
                -sign*(heavy?21:10)*drop,sign*(12*reach-18*drop));
            Turn(wrist,-(heavy?62:55)*reach-(heavy?25:34)*drop+9*bounce,0,sign*9*reach);
        }
        // Ground the actual skinned silhouette (including the cast and hands).
        // Unroll the tube again after moving the hips so it cannot prop up the body.
        if(hose!=null){
            for(int i=1;i<Ponyeo.OxygenHose.Count;i++){
                var link=bones[Ponyeo.OxygenHose.Name(i)];
                link.parent.rotation=Quaternion.FromToRotation(link.localPosition,Vector3.forward);
            }
        }
        skin.BakeMesh(sample);
        sample.RecalculateBounds();
        hip.localPosition+=Vector3.up*(.004f-sample.bounds.min.y);
        hose?.Pose("Fall",0,0,true);
    }

    AnimationClip Clip(string folder,bool rising,int frames){
        var clip=new AnimationClip{name=rising?"GetUp":"Fall",frameRate=30,legacy=true,wrapMode=WrapMode.ClampForever};
        var joints=bones.Values.ToArray();
        var offsets=new Vector3[frames+1];
        var rotations=new Quaternion[joints.Length,frames+1];
        for(int i=0;i<=frames;i++){
            Pose((float)i/frames,rising);
            offsets[i]=hip.localPosition;
            for(int j=0;j<joints.Length;j++){
                var q=joints[j].localRotation;
                if(i>0&&Quaternion.Dot(q,rotations[j,i-1])<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                rotations[j,i]=q;
            }
        }
        void Curve(Transform joint,string property,System.Func<int,float> value){
            var keys=new Keyframe[frames+1];
            for(int i=0;i<=frames;i++){
                float slope=(value(Min(frames,i+1))-value(Max(0,i-1)))*15;
                keys[i]=new Keyframe(i/30f,value(i),slope,slope);
            }
            clip.SetCurve(AnimationUtility.CalculateTransformPath(joint,root.transform),typeof(Transform),property,new AnimationCurve(keys));
        }
        for(int c=0;c<3;c++)Curve(hip,"localPosition."+"xyz"[c],i=>offsets[i][c]);
        for(int j=0;j<joints.Length;j++)
            for(int c=0;c<4;c++)Curve(joints[j],"localRotation."+"xyzw"[c],i=>rotations[j,i][c]);
        clip.EnsureQuaternionContinuity();
        var settings=AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime=false;
        AnimationUtility.SetAnimationClipSettings(clip,settings);
        string path=folder+"/"+clip.name+".anim";
        var old=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if(!old){AssetDatabase.CreateAsset(clip,path);return clip;}
        EditorUtility.CopySerialized(clip,old);
        EditorUtility.SetDirty(old);
        Object.DestroyImmediate(clip);
        return old;
    }

    public static void Append(GameObject go,string folder,List<AnimationClip> clips){
        var rig=new PatientRecoveryClips(go);
        try{
            clips.Add(rig.Clip(folder,false,rig.cast?65:rig.iv?68:rig.ward?59:55));
            clips.Add(rig.Clip(folder,true,rig.cast?99:rig.iv?94:rig.ward?86:80));
        }finally{
            foreach(var t in rig.bones.Values){
                t.localPosition=rig.offsets[t];
                t.localRotation=Quaternion.identity;
            }
            Object.DestroyImmediate(rig.sample);
        }
    }

    [MenuItem("Horora/Hospital/Bake patient recovery motions")]
    public static void Bake(){
        const string path="Assets/Game/Art/Hospital/Monsters/";
        foreach(var kind in new[]{"WardPatient","UpperWard/OxygenPatient","UpperWard/CastPatient","UpperWard/IVPatient"}){
            var file=path+kind+".prefab";
            var go=PrefabUtility.LoadPrefabContents(file);
            try{
                var anim=go.GetComponent<Animation>();
                var clips=AnimationUtility.GetAnimationClips(go).Where(c=>c.name!="Fall"&&c.name!="GetUp").ToList();
                Append(go,path+kind,clips);
                AnimationUtility.SetAnimationClips(anim,clips.ToArray());
                PrefabUtility.SaveAsPrefabAsset(go,file);
            }finally{PrefabUtility.UnloadPrefabContents(go);}
        }
        AssetDatabase.SaveAssets();
    }
}

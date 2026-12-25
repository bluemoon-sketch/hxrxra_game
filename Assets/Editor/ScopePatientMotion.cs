using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    // The stitched patient's bind pose and limb lengths differ from the roaming patients.
    UpperWardRig(GameObject sutured)
    {
        root=sutured;
        foreach(var t in root.transform.Find("Hip").GetComponentsInChildren<Transform>()){
            bind[t.name]=t.position;
            joints.Add(bone[t.name]=t);
        }
    }

    [MenuItem("Horora/Hospital/Bake Scope II patient")]
    public static void BakeScopePatient()
    {
        const string path="Assets/Game/Resources/LandingPatients/";
        const string output=Base+"/ScopeHunter";
        if(!AssetDatabase.IsValidFolder(output))AssetDatabase.CreateFolder(Base,"ScopeHunter");
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+"Suture.prefab"));
        try{
            model.name="ScopeHunter";
            var rig=new UpperWardRig(model);
            void Add(string name,int frames)=>rig.BakeClip(name,frames/30f,rig.ScopePose,output);
            Add("Idle",57);Add("Walk",24);
            Add("HitLeft",11);Add("HitRight",11);Add("HitHeavy",17);
            Add("AttackClaws",42);
            var anim=model.AddComponent<Animation>();
            AnimationUtility.SetAnimationClips(anim,rig.clips.ToArray());
            anim.clip=rig.clips[0];
            if(!PrefabUtility.SaveAsPrefabAsset(model,path+"ScopeHunter.prefab"))
                throw new System.InvalidOperationException("Scope patient bake failed");
            AssetDatabase.SaveAssets();
        }finally{Object.DestroyImmediate(model);}
    }

    void ScopePose(string move,float u)
    {
        bool rush=move=="AttackClaws",walk=move=="Walk";
        float phase=2*PI*u;
        float step=walk?1:rush?Beat(u,0,.16f,.73f,.96f):0;
        float gait=phase*(rush?2:1);
        float breath=Sin(phase)*(move=="Idle"?1:0);
        float hit=move.StartsWith("Hit")?Beat(u,0,.21f,.33f,1):0;
        float sideHit=hit*(move=="HitLeft"?1:-1);
        float recoil=hit*(move=="HitHeavy"?1.5f:1);
        float prep=rush?Beat(u,0,.09f,.11f,.26f):0;
        float cutR=rush?Beat(u,.18f,.34f,.4f,.58f):0;
        float cutL=rush?Beat(u,.52f,.68f,.75f,.96f):0;
        float twist=28*(cutL-cutR)+19*prep+22*sideHit;
        float sway=step*Sin(gait);
        bone["Hip"].position+=V(.035f*sway,-.056f-.07f*prep-.055f*recoil+
            .009f*breath-.041f*step*Cos(2*gait),-.04f*recoil);
        Rotate("Hip",0,twist*.23f-9*sway,3*sway);
        Rotate("Chest",18+4*breath+12*step+10*prep-32*recoil,twist+9*sway,13*sideHit-5*sway);
        Rotate("Neck",-9-5*step,-.45f*twist);
        Rotate("Head",-11-4*breath-14*step-16*hit,-.55f*twist+4*breath,10+19*sideHit-16*cutR);

        foreach(int s in Sides){
            string arm="Arm"+Side(s),leg="Leg"+Side(s)+"0";
            float cycle=gait+(s>0?PI:0);
            float foot=step*Sin(cycle);
            float lift=step*Max(0,Cos(cycle));
            Reach(leg,V(.142f*s,.108f+.17f*lift,.045f*s+.306f*foot),V(.19f*s,0,1),true);
            Rotate(leg+"Tip",22*lift);
            // Draw each hand outside its shoulder, rake past the centreline and fold it back.
            float start=s>0?.31f:.65f;
            float draw=rush?Beat(u,start-.28f,start-.13f,start-.105f,start):0;
            float slash=rush?Beat(u,start-.105f,start,start+.014f,start+.146f):0;
            float follow=rush?Beat(u,start,start+.11f,start+.145f,start+.285f):0;
            var wrist=V(s*(.32f+.07f*step),.89f+.036f*breath+.15f*step,
                .34f-.17f*foot-.35f*hit);
            wrist=Vector3.Lerp(wrist,V(s*.59f,1.55f,.19f),draw);
            wrist=Vector3.Lerp(wrist,V(s*.06f,1.28f,.97f),slash);
            wrist=Vector3.Lerp(wrist,V(-s*.28f,.96f,.5f),follow);
            Reach(arm,wrist,V(s,.15f+.45f*draw,-.55f),false);
            Rotate(arm+"Tip",18-43*slash,-s*18*follow,s*(12-23*slash));
        }
    }
}

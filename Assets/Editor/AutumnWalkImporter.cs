using System;
using UnityEditor;
using UnityEngine;

// The parka shares a skinned mesh with the knit and pleats. Only the parka
// should follow the upper body through a lateral stride.
sealed class AutumnWalkImporter : AssetPostprocessor {
    void OnPostprocessModel(GameObject model){
        if(assetPath!="Assets/Game/Resources/AutumnWalk/AutumnWalk.fbx")return;
        var skin=model.transform.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
        var mesh=skin.sharedMesh;
        var bones=skin.bones;
        var poses=mesh.bindposes;
        int hip=Array.FindIndex(bones,b=>b.name=="Hips");
        int spine=Array.FindIndex(bones,b=>b.name=="Spine");
        int waist=bones.Length;
        Array.Resize(ref bones,waist+2);
        Array.Resize(ref poses,waist+2);
        void CopyJoint(int source,int dst,string name){
            var joint=new GameObject(name).transform;
            joint.SetParent(bones[source],false);
            bones[dst]=joint;
            poses[dst]=poses[source];
        }
        CopyJoint(hip,waist,"ParkaWaist");
        CopyJoint(spine,waist+1,"ParkaBack");

        // Keep the original bind pose and all four weights at the seams.
        int Remap(int bone)=>bone==hip?waist:bone==spine?waist+1:bone;
        var weights=mesh.boneWeights;
        foreach(int i in mesh.GetTriangles(1)){
            ref var w=ref weights[i];
            w.boneIndex0=Remap(w.boneIndex0);
            w.boneIndex1=Remap(w.boneIndex1);
            w.boneIndex2=Remap(w.boneIndex2);
            w.boneIndex3=Remap(w.boneIndex3);
        }
        skin.bones=bones;
        mesh.bindposes=poses;
        mesh.boneWeights=weights;
    }
}

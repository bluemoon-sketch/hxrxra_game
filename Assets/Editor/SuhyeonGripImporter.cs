using System;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

// The patient's hand has a wrist bone but no finger joints. Build a corrective
// shape in wrist space so the fingers follow the same arm animation as the palm.
sealed class SuhyeonGripImporter : AssetPostprocessor {
    void OnPostprocessModel(GameObject model){
        if(assetPath!="Assets/Game/Resources/Suhyeon/Patient.fbx")return;
        var hand=Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(true),s=>s.name=="Skin08.R");
        if(!hand)return;
        int wrist=Array.FindIndex(hand.bones,b=>b.name=="Wrist.R");
        if(wrist<0)return;
        var mesh=hand.sharedMesh;
        var bind=mesh.bindposes[wrist];
        // X runs from wrist to fingertips, Y towards the thumb, Z into the grasp.
        var basis=Quaternion.LookRotation(new Vector3(-.35f,-.04f,-.94f),new Vector3(.91f,.23f,-.35f));
        var local=Matrix4x4.Rotate(Quaternion.Inverse(basis))*bind;
        var inverse=local.inverse;
        var delta=mesh.vertices;
        var normals=mesh.normals;
        for(int i=0;i<delta.Length;i++){
            var v=local.MultiplyPoint3x4(delta[i]);
            // Leave the wrist seam and thumb pad intact. Round the knuckles
            // progressively around the far side of the forearm.
            float thumb=SmoothStep(0,1,InverseLerp(.022f,.035f,v.y));
            float start=.067f+.12f*v.y;
            float length=Max(0,v.x-start);
            float radius=Lerp(.037f,.064f,thumb);
            float angle=length/radius;
            float s=Sin(angle),c=Cos(angle);
            var bend=new Vector3((radius-v.z)*s-length,0,(radius-v.z)*(1-c));
            delta[i]=inverse.MultiplyVector(bend);
            var normal=local.MultiplyVector(normals[i]);
            normals[i]=inverse.MultiplyVector(new Vector3(c*normal.x-s*normal.z,normal.y,s*normal.x+c*normal.z))-normals[i];
        }
        mesh.AddBlendShapeFrame("ForearmGrip",100,delta,normals,null);
    }
}

using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ponyeo;
public static class WardGalleryCheck {
    public static void Capture(){
        EditorSceneManager.OpenScene("Assets/Scenes/Game/WardStudies.unity");
        var root=GameObject.Find("Ward studies").transform;
        var cam=Camera.main;
        var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>();
        if(skins.Length!=4)throw new System.Exception("Expected four monster prefabs");
        var meshes=skins.Select(r=>{
            var go=new GameObject("Preview");
            go.transform.SetParent(r.transform,false);
            go.AddComponent<MeshRenderer>().sharedMaterial=r.sharedMaterial;
            var mesh=go.AddComponent<MeshFilter>().sharedMesh=new Mesh();
            r.enabled=false;
            return mesh;
        }).ToArray();
        string[] motion={"HitLeft","HitRight","HitHeavy","Attack"};
        float[,] peak=new float[4,4];
        Directory.CreateDirectory("Logs/Hospital/Reel");
        for(int f=0;f<180;f++){
            int start=Mathf.Min(f/36,3)*36;
            for(int i=0;i<skins.Length;i++){
                var a=skins[i].GetComponent<Animation>();
                var c=a.GetClip(motion[start/36]);
                c.SampleAnimation(a.gameObject,Mathf.Clamp((f-start-4)/30f,0,c.length));
                skins[i].BakeMesh(meshes[i]);
                peak[i,start/36]=Mathf.Max(peak[i,start/36],Quaternion.Angle(a.transform.Find("Hip/Chest").localRotation,Quaternion.identity));
            }
            HaewolBuilder.Capture(cam,"Reel/"+f.ToString("D4"),1280,720);
        }
        for(int i=0;i<4;i++)for(int j=0;j<4;j++){
            if(peak[i,j]<5)throw new System.Exception(skins[i].name+" motion absent "+motion[j]);
            Debug.Log("PASS "+skins[i].name+" "+motion[j]+" peak chest angle "+peak[i,j]);
        }
        WardReview.Batch();
    }
}

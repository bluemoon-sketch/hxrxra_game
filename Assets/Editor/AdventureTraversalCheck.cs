using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ponyeo;

public static class AdventureTraversalCheck {
    static readonly List<string> report=new List<string>();
    [MenuItem("Horora/Game/Check Physical Traversal")]
    public static void Check(){
        if(!EditorApplication.isPlaying)throw new Exception("Play mode required");
        var g=AdventureGame.Instance;report.Clear();g.StartNew();g.SetPanel("");g.player.enabled=false;
        foreach(var e in g.enemies)e.enabled=false;
        g.Use(g.interactables.First(i=>i.id=="GATE01"));
        try{
            for(int floor=0;floor<4;floor++){
                g.SetFloor(floor);Physics.SyncTransforms();
                // Static traversal after combat: living enemies intentionally block the corridor.
                foreach(var enemy in g.enemies)enemy.GetComponent<CharacterController>().enabled=false;
                var origin=g.floors[floor].transform.position;
                foreach(var it in g.interactables.Where(i=>i.floor==floor&&i.kind!="barrier"&&i.kind!="battery")){
                    g.player.Teleport(origin+new Vector3(0,.05f,1));Physics.SyncTransforms();
                    Vector3 local=it.transform.position-origin;
                    var stop=origin+new Vector3(local.x==0?0:local.x-Mathf.Sign(local.x)*1.2f,0,Mathf.Min(local.z,17.2f));
                    if(floor<3){Walk(g,origin+new Vector3(0,0,Mathf.Round(local.z/3)*3));Walk(g,stop);}else Walk(g,stop);
                    float distance=Vector3.Distance(g.player.transform.position+Vector3.up*.8f,it.Focus);
                    bool occluded=Physics.Linecast(g.player.transform.position+Vector3.up*1.4f,it.Focus,1<<0,QueryTriggerInteraction.Ignore);
                    report.Add((distance<2.3f&&!occluded?"PASS ":"FAIL ")+it.id+" reach distance="+distance.ToString("F2")+" occluded="+occluded+" player="+g.player.transform.position);
                }
            }
        }finally{
            foreach(var e in g.enemies)e.enabled=true;
            g.player.enabled=true;g.StartNew();g.SetPanel("title");File.WriteAllLines("Logs/Game/traversal.txt",report);
        }
        Debug.Log(string.Join("\n",report));
    }
    static void Walk(AdventureGame g,Vector3 target){
        var controller=g.player.GetComponent<CharacterController>();
        for(int i=0;i<600;i++){
            var delta=target-g.player.transform.position;delta.y=0;if(delta.magnitude<.05f)break;
            controller.Move(delta.normalized*.04f+Vector3.down*.03f);Physics.SyncTransforms();
        }
    }
    [MenuItem("Horora/Game/Stable Gameplay Preview")]
    public static void Preview(){
        var g=AdventureGame.Instance;g.StartNew();g.SetPanel("");g.Use(g.interactables.First(i=>i.id=="GATE01"));
        g.player.Teleport(new Vector3(0,.02f,4));g.player.yaw=0;g.player.pitch=10;g.player.Animate("Idle");
        g.player.enabled=false;g.player.view.transform.SetPositionAndRotation(new Vector3(.45f,1.9f,1.6f),Quaternion.Euler(10,0,0));
        g.player.flashlight.transform.SetPositionAndRotation(g.player.view.transform.position,g.player.view.transform.rotation);
        foreach(var e in g.enemies)e.enabled=false;
        File.WriteAllText("Logs/Game/preview-state.txt",string.Join("\n",g.interactables.Select(i=>i.id+" active="+i.gameObject.activeInHierarchy+" hide="+i.hideOnComplete+" marked="+g.Has(i.id)))+"\n"+string.Join("\n",g.player.GetComponentsInChildren<Renderer>().Select(r=>r.name+" "+r.bounds)));
    }
}

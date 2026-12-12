using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Ponyeo;
using System.Collections;
using System.IO;
using System.Collections.Generic;

[InitializeOnLoad]
public static class WardReview {
    const string Key="WardReview.batch";
    const string Log="Logs/Hospital/ward-check.txt";
    static WardReview(){
        EditorApplication.playModeStateChanged+=OnState;
    }
    [MenuItem("Horora/Hospital/Monster Play Check")]
    public static void CheckPlay(){
        var t=Object.FindAnyObjectByType<HospitalTour>();
        if(!Application.isPlaying||!t||t.Entered||t.reviewing)
            throw new System.InvalidOperationException("Start a fresh Haewol play session first.");
        t.StartCoroutine(Run(t));
    }
    public static void Batch(){
        if(!Application.isBatchMode)throw new System.InvalidOperationException("Run WardReview.Batch with -batchmode.");
        EditorSceneManager.OpenScene(HaewolBuilder.Path);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void OnState(PlayModeStateChange state){
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){
            var tour=Object.FindAnyObjectByType<HospitalTour>();
            tour.StartCoroutine(Run(tour));
        }
        if(state==PlayModeStateChange.EnteredEditMode){
            SessionState.EraseBool(Key);
            EditorApplication.Exit(File.ReadAllText(Log).Contains("FAIL")?1:0);
        }
    }
    static IEnumerator Run(HospitalTour t){
        var oldRate=Time.captureFramerate;
        var background=Application.runInBackground;
        Application.runInBackground=true;t.reviewing=true;
        try{
            yield return Exercise(t);
        }finally{
            t.reviewing=false;Time.captureFramerate=oldRate;Application.runInBackground=background;
            if(Application.isBatchMode)EditorApplication.ExitPlaymode();
        }
    }
    static IEnumerator Exercise(HospitalTour t){
        Directory.CreateDirectory("Logs/Hospital");
        Time.captureFramerate=30;
        if(Keyboard.current==null)InputSystem.AddDevice<Keyboard>();
        if(Mouse.current==null)InputSystem.AddDevice<Mouse>();
        File.WriteAllText(Log,"");
        void Check(string label,bool ok)=>File.AppendAllText(Log,(ok?"PASS ":"FAIL ")+label+"\n");
        var m=Object.FindAnyObjectByType<WardMonster>();
        var p=t.player;
        var motions=new HashSet<string>();
        yield return null;
        while(t.InSequence)yield return null;
        yield return new WaitForSeconds(.12f);
        Check("Patient walks before entry, with no chase",m.tour==t&&m.Motion=="Walk"&&!m.Pursuing);
        p.Teleport(new Vector3(0,.026f,-2.28f));
        yield return new WaitForSeconds(.4f);
        t.StartCoroutine(t.Enter());
        yield return new WaitForSeconds(.42f);
        for(int i=0;i<5;i++)t.opening.Next();
        while(t.InSequence){
            if(t.opening.Active)t.opening.Next();
            yield return null;
        }
        Check("No chase in dialogue or entry",!m.Pursuing);
        bool record=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordWard")>=0||SessionState.GetBool("WardReview.record",false);
        if(record)Directory.CreateDirectory("Logs/Hospital/Encounter");
        int frame=0;
        void Capture(){
            if(record)HaewolBuilder.Capture(p.view,"Encounter/"+(frame++).ToString("D4"),1280,720);
        }
        bool hit=false;
        for(int i=0;i<390;i++){
            yield return null;
            motions.Add(m.Motion);
            if(i%15==0)File.AppendAllText(Log,$"{i} {m.Motion} {m.transform.position} {p.transform.position}\n");
            if(i<67||i>=195)Capture();
            if(p.animationPlayer.IsPlaying("Hit")){hit=true;break;}
        }
        Check("Sight, chase and melee",motions.Contains("Run")&&motions.Contains("Attack")&&hit);
        for(int i=0;i<16;i++){yield return null;Capture();}
        void Face(){
            var delta=m.transform.position-p.transform.position;
            p.yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            p.transform.rotation=Quaternion.Euler(0,p.yaw,0);
        }
        Face();p.Equip(1);p.Attack(false);
        motions.Clear();
        for(int i=0;i<57;i++){
            if(i==5||i==17)p.Attack(false);
            yield return null;
            motions.Add(m.Motion);
            Capture();
        }
        Check("Three consecutive contacts "+string.Join(",",motions)+" impacts "+p.Impacts,
            motions.Contains("HitLeft")&&motions.Contains("HitRight")&&motions.Contains("HitHeavy"));
        Face();p.Equip(1);p.Attack(false);
        yield return new WaitForSeconds(.16f);p.Attack(false);
        yield return new WaitForSeconds(.22f);
        Check("Punch interrupts",m.Motion=="HitLeft"||m.Motion=="HitRight");
        yield return new WaitForSeconds(.49f);
        Check("Kick stagger",m.Motion=="HitHeavy");
        for(int i=0;i<80&&m.Motion!="Attack";i++)yield return null;
        Check("Readies second attack",m.Motion=="Attack");
        p.Teleport(new Vector3(0,.02f,.72f));
        yield return new WaitForSeconds(.65f);
        Check("Out of reach swing misses",!p.animationPlayer.IsPlaying("Hit"));
        p.Teleport(new Vector3(0,.02f,12.6f));
        yield return new WaitForSeconds(3);
        Check("Loses target behind counter",!m.Pursuing);
        Check("Damage persists after chase",m.HP>0&&m.HP<m.maxHP);
        m.Hit(m.HP,m.transform.position);
        var grounded=m.transform.position;
        Check("Knockdown interrupts pursuit",m.Stunned&&m.HP==0&&!m.Pursuing&&m.Motion=="Fall");
        yield return new WaitForSeconds(m.GetComponent<Animation>()["Fall"].length+.2f);
        m.Hit(20,m.transform.position);
        Check("Prone, not blocking",m.Motion=="Fall"&&!m.GetComponent<CharacterController>().enabled);
        yield return new WaitForSeconds(m.stunSeconds);
        Check("Gets up in place",m.Motion=="GetUp"&&Vector3.Distance(m.transform.position,grounded)<.01f);
        yield return new WaitForSeconds(m.GetComponent<Animation>()["GetUp"].length);
        Check("Returns to patrol",!m.Stunned&&m.HP==m.maxHP&&m.GetComponent<CharacterController>().enabled);
        t.SetLevel(1,false);yield return null;
        Check("Not on second floor",!m.gameObject.activeInHierarchy);
        t.SetLevel(0,true);yield return null;
        Check("Starts patrolling again",m.gameObject.activeInHierarchy&&!m.Pursuing);
        File.AppendAllText(Log,"Completed\n");
    }
}

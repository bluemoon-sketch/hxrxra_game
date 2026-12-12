using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ponyeo;

public static class AdventureValidation {
    static readonly List<string> results=new List<string>();
    static void Check(bool condition,string message){results.Add((condition?"PASS ":"FAIL ")+message);if(!condition)throw new Exception(message);}
    [MenuItem("Horora/Game/Validate Complete Route")]
    public static void Validate(){
        if(!EditorApplication.isPlaying)throw new Exception("Run in Play mode.");
        var g=AdventureGame.Instance;results.Clear();
        string previous=File.Exists(AdventureRules.SavePath)?File.ReadAllText(AdventureRules.SavePath):null;
        try{
            g.StartNew();g.SetPanel("");
            Check(g.player.batteries==18&&g.player.charge==180,"20 initial cells = 2 installed + 18 reserve");
            Check(!AdventureRules.CanReplace(28,18)&&AdventureRules.CanReplace(27,2)&&!AdventureRules.CanReplace(0,1),"Reload threshold and inventory guard");
            var duplicate=g.interactables.GroupBy(i=>i.id).Any(x=>x.Count()>1);Check(!duplicate,"Unique interactable IDs");
            foreach(var n in new[]{"Idle","Walk","Run","Punch","Heavy","Dodge","Interact","Hit"})Check(g.player.animationPlayer[n]!=null,"Blender animation "+n);
            var skins=g.player.visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            var twinTails=skins.Count(s=>s.name.StartsWith("Tail_"));
            Check(skins.SelectMany(s=>s.bones).Where(b=>b&&b.name.StartsWith("Hair_")).Distinct().Count()==(twinTails==2?10:21),"Complete hair chains on player rig");
            var exit=g.interactables.First(i=>i.id=="EXIT0");g.Use(exit);Check(g.Floor==0,"Unsolved floor exit remains locked");
            for(int m=0;m<8;m++){bool actual=AdventureRules.PowerSolved((m&1)>0,(m&2)>0,(m&4)>0);Check(actual==(m==5),"P01 switch combination "+m);}
            Check(!g.SubmitPower(true,true,true)&&!g.Has("P01"),"Overload cannot complete puzzle");
            g.Use(g.interactables.First(i=>i.id=="CLUE01"));Check(g.Paused&&Time.timeScale==0,"Document pauses gameplay");g.SetPanel("");
            var bat=g.interactables.First(i=>i.id=="BAT0");g.Use(bat);g.Use(bat);Check(g.player.batteries==20,"Pickup is idempotent");
            g.SubmitPower(true,false,true);g.Use(exit);Check(g.Floor==1,"P01 unlocks floor 2");
            Check(!g.SubmitCode("1111"),"Incorrect code rejected");g.SubmitCode("1047");g.Use(g.interactables.First(i=>i.id=="EXIT1"));Check(g.Floor==2,"P02 unlocks floor 3");
            Check(!g.SubmitTapes("ABC"),"Tape puzzle requires actual recordings");
            foreach(string id in new[]{"TAPE_A","TAPE_B","TAPE_C"}){g.Use(g.interactables.First(i=>i.id==id));g.SetPanel("");}
            Check(!g.SubmitTapes("CBA"),"Incorrect causal order rejected");g.SubmitTapes("ABC");
            g.Use(g.interactables.First(i=>i.id=="EXIT2"));Check(g.Floor==2,"Elite must be defeated before floor 4");
            var elite=g.enemies.First(e=>e.id=="E05");elite.Receive(150);g.Use(g.interactables.First(i=>i.id=="EXIT2"));Check(g.Floor==3,"Elite defeat unlocks reunion floor");
            g.Use(g.interactables.First(i=>i.id=="DOOR401"));Check(!g.Has("P04"),"Mimic response is not rescue");g.SetPanel("");
            g.Use(g.interactables.First(i=>i.id=="DOOR402"));g.SetPanel("");Check(g.Has("P04"),"Private knock identifies Ponye0");
            g.player.charge=0;g.player.batteries=0;var boss=g.enemies.First(e=>e.boss);
            Check(!boss.Receive(100),"Boss invulnerable while bound");
            for(int phase=0;phase<3;phase++){
                g.Use(g.interactables.First(i=>i.id=="DEVICE"+phase));Check(g.BossExposed,"Phase "+phase+" exposed without battery");
                boss.Receive(100);Check(g.BossPhase==phase+1,"Phase "+phase+" completed");
            }
            Check(g.Has("ENDING")&&g.CurrentPanel=="ending","Complete route reaches rescue ending");
            var loaded=AdventureRules.Read();Check(loaded!=null&&loaded.flags.Contains("ENDING")&&loaded.batteries==0,"Atomic save round trip preserves ending and resources");
            g.Continue();Check(g.CurrentPanel=="ending","Continue restores completed game");
        }catch(Exception e){results.Add("EXCEPTION "+e);Debug.LogException(e);}
        finally{
            g.StartNew();g.SetPanel("title");
            if(previous!=null)File.WriteAllText(AdventureRules.SavePath,previous);else if(File.Exists(AdventureRules.SavePath))File.Delete(AdventureRules.SavePath);
            Directory.CreateDirectory("Logs/Game");File.WriteAllLines("Logs/Game/validation.txt",results);
        }
        Debug.Log(string.Join("\n",results));
    }
    [MenuItem("Horora/Game/Start Preview Walk")]
    public static void StartPreview(){var g=AdventureGame.Instance;g.StartNew();g.SetPanel("");g.player.Teleport(new Vector3(0,.05f,4));}
    [MenuItem("Horora/Game/Build Windows Player")]
    public static void BuildWindows(){
        Directory.CreateDirectory("Builds/Windows");
        PlayerSettings.productName="HORORA - The Missing Ponye0";PlayerSettings.companyName="HororaFanGame";PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/Game/Adventure.unity"},locationPathName="Builds/Windows/HORORA.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        File.WriteAllText("Logs/Game/windows-build.txt",report.summary.result+" / errors="+report.summary.totalErrors+" / bytes="+report.summary.totalSize);
        if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new Exception("Windows build failed.");
    }
}

using UnityEditor;
using UnityEditor.Build.Reporting;
using System.IO;
public static class WardBuild {
    public static void Windows()=>Build("Builds/HaewolMonsters",false);

    [MenuItem("Horora/Build/Windows Demo")]
    public static void DemoWindows()=>Build("Builds/DemoWindows",true);

    static void Build(string folder,bool demo){
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory("Logs/Hospital");
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{HaewolBuilder.Path},locationPathName=Path.Combine(folder,"Horora.exe"),
            extraScriptingDefines=demo?new[]{"HORORA_DEMO"}:System.Array.Empty<string>(),
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        File.WriteAllText("Logs/Hospital/ward-build.txt",result.summary.result+" / errors="+result.summary.totalErrors+" bytes="+result.summary.totalSize);
        if(result.summary.result!=BuildResult.Succeeded)throw new System.Exception("Build failed");
    }
}

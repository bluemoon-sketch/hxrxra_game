using UnityEditor;
using UnityEditor.Build.Reporting;
using System.IO;
public static class WardBuild {
    public static void Windows(){
        Directory.CreateDirectory("Builds/HaewolMonsters");
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{HaewolBuilder.Path},locationPathName="Builds/HaewolMonsters/Horora.exe",
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        File.WriteAllText("Logs/Hospital/ward-build.txt",result.summary.result+" / errors="+result.summary.totalErrors+" bytes="+result.summary.totalSize);
        if(result.summary.result!=BuildResult.Succeeded)throw new System.Exception("Build failed");
    }
}

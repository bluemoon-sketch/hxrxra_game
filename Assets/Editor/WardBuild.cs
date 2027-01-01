using System;
using System.IO;
using System.Linq;
using Unity.Content;
using Unity.IO.Archive;
using UnityEditor;
using UnityEditor.Build.Content;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WardBuild {
    public static void Windows()=>Build("Builds/HaewolMonsters",false);

    [MenuItem("Horora/Build/Windows Demo")]
    public static void DemoWindows()=>Build("Builds/DemoWindows",true);

    internal static void Build(string folder,bool demo,string log="Logs/Hospital/ward-build.txt"){
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(log));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{HaewolBuilder.Path},locationPathName=Path.Combine(folder,"Horora.exe"),
            extraScriptingDefines=demo?new[]{"HORORA_DEMO"}:Array.Empty<string>(),
            target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        var summary=report.summary;
        if(summary.result!=BuildResult.Succeeded){
            File.WriteAllText(log,summary.result+" / errors="+summary.totalErrors);
            throw new Exception("Build failed");
        }
        long saved=PackPlayerData(Path.Combine(folder,"Horora_Data"));
        File.WriteAllText(log,DateTime.Now+" "+summary.result+" / errors="+summary.totalErrors+
            " bytes="+(summary.totalSize-(ulong)saved)+" saved="+saved);
    }

    // Compress the serialized meshes and scene. Leave .resS and .resource streams
    // directly accessible: packing textures too increased title allocations by ~300 MiB.
    static long PackPlayerData(string data){
        var names=new[]{"globalgamemanagers","globalgamemanagers.assets","level0","resources.assets","sharedassets0.assets"};
        var files=names.Select(name=>new ResourceFile{
            fileName=Path.GetFullPath(Path.Combine(data,name)),fileAlias=name,serializedFile=true
        }).ToArray();
        long before=files.Sum(f=>new FileInfo(f.fileName).Length);
        string target=Path.GetFullPath(Path.Combine(data,"data.unity3d"));
        string temp=target+"."+Guid.NewGuid().ToString("N");
        try{
            ContentBuildInterface.ArchiveAndCompress(files,temp,BuildCompression.LZ4Runtime);
            long saved=before-new FileInfo(temp).Length;
            var archive=ArchiveFileInterface.MountAsync(ContentNamespace.Default,temp,"HororaBuild/");
            archive.JobHandle.Complete();
            if(archive.Status!=ArchiveStatus.Complete)throw new IOException("Cannot read player archive");
            try{
                var entries=archive.GetFileInfo();
                foreach(var file in files){
                    long size=new FileInfo(file.fileName).Length;
                    if(!entries.Any(e=>e.Filename==file.fileAlias&&(long)e.FileSize==size))
                        throw new IOException("Archive entry mismatch: "+file.fileAlias);
                }
            }finally{
                archive.Unmount().Complete();
            }
            // Only remove the five generated copies after a verified archive is in place.
            if(File.Exists(target))File.Replace(temp,target,null);
            else File.Move(temp,target);
            foreach(var file in files)File.Delete(file.fileName);
            return saved;
        }finally{
            if(File.Exists(temp))File.Delete(temp);
        }
    }
}

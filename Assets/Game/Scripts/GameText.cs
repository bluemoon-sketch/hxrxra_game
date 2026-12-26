using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Ponyeo {
    // Lookup is independent of the menu, scene and save slot. Persist tags, never indices.
    internal static class GameText {
        internal static readonly (string tag,string name)[] Choices={
            ("ko","한국어"),("en","English"),("fr","Français"),("it","Italiano"),
            ("de","Deutsch"),("es-ES","Español (España)"),("ja","日本語"),
            ("zh-Hans","简体中文"),("zh-Hant","繁體中文")
        };
        internal static int Language {get;private set;}
        internal static string Tag=>Choices[Language].tag;
        internal static event Action Changed;

        [Serializable] sealed class Table { public Entry[] entries=Array.Empty<Entry>(); }
        [Serializable] sealed class Entry {
            public string id="",ko="",en="",fr="",it="",de="",esES="",ja="",zhHans="",zhHant="";
            internal string Value(string tag)=>tag switch{
                "en"=>en,"fr"=>fr,"it"=>it,"de"=>de,"es-ES"=>esES,
                "ja"=>ja,"zh-Hans"=>zhHans,"zh-Hant"=>zhHant,_=>ko
            };
        }
        static readonly Dictionary<string,Entry> entries=new(StringComparer.Ordinal);
        static readonly Dictionary<string,string> menuIds=new(StringComparer.Ordinal);
        static readonly Dictionary<string,string> sourceIds=new(StringComparer.Ordinal);
        static readonly HashSet<string> warned=new();
        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            Changed=null;
            Language=0;
            entries.Clear();
            menuIds.Clear();
            sourceIds.Clear();
            warned.Clear();
            loaded=false;
        }

        static void Load(){
            if(loaded)return;
            foreach(var file in Resources.LoadAll<TextAsset>("Localization")){
                Table table;
                try{table=JsonUtility.FromJson<Table>(file.text);}
                catch(ArgumentException e){
                    Debug.LogError($"Localization/{file.name}: {e.Message}");
                    continue;
                }
                if(table?.entries==null||table.entries.Length==0){
                    Debug.LogError($"Empty localization table: {file.name}");
                    continue;
                }
                foreach(var row in table.entries){
                    if(row==null||string.IsNullOrWhiteSpace(row.id)||string.IsNullOrWhiteSpace(row.ko)){
                        Debug.LogError($"Missing localization ID or Korean source in {file.name}");
                        continue;
                    }
                    if(!entries.TryAdd(row.id,row)){
                        Debug.LogError($"Duplicate localization ID: {row.id}");
                        continue;
                    }
                    sourceIds.TryAdd(row.ko,row.id);
                    if(row.id.StartsWith("menu.",StringComparison.Ordinal)&&!menuIds.TryAdd(row.ko,row.id))
                        Debug.LogError($"Ambiguous menu label: {row.ko}");
                }
            }
            loaded=true;
        }

        internal static void Select(string tag){
            Load();
            int index=Array.FindIndex(Choices,x=>x.tag==tag);
            if(index<0)index=0;
            if(index==Language)return;
            Language=index;
            Changed?.Invoke();
        }

        static void Warn(string id){
            if(Debug.isDebugBuild&&warned.Add(Tag+"/"+id))Debug.LogWarning($"Missing translation: {Tag}/{id}");
        }

        internal static string Get(string id,string fallback=null){
            Load();
            if(!entries.TryGetValue(id,out var entry)){
                Warn(id);
                return fallback??id;
            }
            string value=entry.Value(Tag);
            if(!string.IsNullOrWhiteSpace(value))return value;
            Warn(id);
            return entry.ko;
        }

        internal static string Format(string id,params object[] args)=>
            string.Format(CultureInfo.GetCultureInfo(Tag),Get(id),args);

        // Resolve legacy literals only at the presentation boundary. Keep gameplay names intact.
        internal static string T(string source){
            if(Language==0||string.IsNullOrEmpty(source))return source;
            Load();
            return sourceIds.TryGetValue(source,out var id)?Inline(id,source):source;
        }

        // Maps insert hard line breaks for narrow rooms. Other screens wrap independently.
        static string Inline(string id,string fallback){
            string value=Get(id,fallback);
            return id.StartsWith("map.ward.",StringComparison.Ordinal)?value.Replace("-\n","").Replace('\n',' '):value;
        }

        internal static string LocationId(string source){
            Load();
            if(string.IsNullOrEmpty(source))return "";
            bool floor=source.Length>3&&source[1]=='F'&&source[2]==' ';
            return sourceIds.TryGetValue(floor?source.Substring(3):source,out var id)
                ?(floor?source.Substring(0,3):"")+id:"";
        }

        internal static string Location(string id,string original){
            if(Language==0)return original;
            if(string.IsNullOrEmpty(original))return original;
            if(string.IsNullOrEmpty(id))id=LocationId(original);
            if(string.IsNullOrEmpty(id))return T(original);
            return id.Length>3&&id[1]=='F'&&id[2]==' '
                ?id.Substring(0,3)+Inline(id.Substring(3),original.Length>3?original.Substring(3):original):Inline(id,original);
        }

        internal static string Menu(string source){
            Load();
            return source!=null&&menuIds.TryGetValue(source,out var id)?Get(id):T(source);
        }
    }
}

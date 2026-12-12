using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ponyeo {
    [Serializable] public class AdventureSave {
        public int version=1, floor, batteries=18;
        public float charge=180, hp=100, rage;
        public List<string> flags=new List<string>();
    }
    public static class AdventureRules {
        public static bool PowerSolved(bool a,bool b,bool c) => a && !b && c;
        public static bool TapeSolved(string order) => order=="ABC";
        public static bool CanReplace(float charge,int reserve) => charge<=27 && reserve>=2;
        public static string SavePath => Path.Combine(Application.persistentDataPath,"ponyeo-save.json");
        public static void Write(AdventureSave state) {
            var temp=SavePath+".tmp"; File.WriteAllText(temp,JsonUtility.ToJson(state,true));
            if(File.Exists(SavePath)) File.Replace(temp,SavePath,SavePath+".bak");
            else File.Move(temp,SavePath);
        }
        public static AdventureSave Read() {
            try { var s=JsonUtility.FromJson<AdventureSave>(File.ReadAllText(SavePath));
                if(s==null || s.version!=1 || s.floor<0 || s.floor>3) return null;
                s.batteries=Mathf.Clamp(s.batteries,0,28);s.charge=Mathf.Clamp(s.charge,0,180);s.hp=Mathf.Clamp(s.hp,1,100);s.flags=s.flags??new List<string>();return s;
            } catch { return null; }
        }
    }
}

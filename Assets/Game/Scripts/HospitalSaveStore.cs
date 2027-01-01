using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Ponyeo {
    // One instance per scene. The menu describes the last successful commit even
    // while a new run is waiting for its first checkpoint.
    internal sealed class HospitalSaveStore {
        const int Version=1;
        readonly string folder,primary,backup,photos;
        bool primaryValid,readOnly;
        string primaryPhoto,backupPhoto;
        internal int Checkpoint {get;private set;}=-1;
        internal bool HasSave=>Checkpoint>=0;
        internal string LocationId {get;private set;}
        internal string Location {get;private set;}
        internal string SavedAt {get;private set;}

        internal HospitalSaveStore(string folder){
            this.folder=folder;
            primary=Path.Combine(folder,"save.json");
            backup=Path.Combine(folder,"save.backup.json");
            photos=Path.Combine(folder,"Photos");
        }
        internal static string Folder {
            get {
                var root=Application.persistentDataPath;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                // Keep existing saves and their gallery photos together after the title change.
                if(Path.GetFileName(root)=="HORORA - The Missing Poneyo"){
                    var oldRoot=Path.Combine(Path.GetDirectoryName(root),"HORORA - The Missing Ponye0");
                    if(!HasSlot(root)&&HasSlot(oldRoot))root=oldRoot;
                }
                static bool HasSlot(string path){
                    var folder=SlotFolder(path);
                    return File.Exists(Path.Combine(folder,"save.json"))||File.Exists(Path.Combine(folder,"save.backup.json"));
                }
#endif
                return SlotFolder(root);
            }
        }

        static string SlotFolder(string root){
#if UNITY_EDITOR
            // Editor and standalone PlayerPrefs have always been independent.
            root=Path.Combine(root,"Editor");
#endif
#if HORORA_DEMO
            return Path.Combine(root,"DemoSave");
#else
            return Path.Combine(root,"Save");
#endif
        }

        void Describe(HospitalSave data){
            Checkpoint=data.checkpoint;
            Location=data.location;
            LocationId=data.locationId;
            SavedAt=data.savedAt;
        }

        internal HospitalSave Open(string legacyPrefix,int startingCheese,UpperKind[] kinds,bool migrate){
            var data=Read(primary);
            primaryValid=data!=null;
            primaryPhoto=data?.photo;
            var previous=Read(backup);
            backupPhoto=previous?.photo;
            if(data==null&&previous!=null){
                Debug.LogWarning("Loading hospital save from backup.");
                data=previous;
            }
            if(data==null&&!readOnly){
                data=HospitalSave.ReadLegacy(legacyPrefix,startingCheese,kinds);
                if(data!=null&&migrate)Commit(data);
            }
            if(data!=null)Describe(data);
            return data;
        }

        HospitalSave Read(string path){
            try{
                var data=new HospitalSave();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path),data);
                if(data.version>Version){
                    readOnly=true;
                    Debug.LogWarning("Hospital save uses a newer version. Writes disabled.");
                    return null;
                }
                if(data.version!=Version||data.checkpoint<0||data.checkpoint>Ponyeo.Checkpoint.Last||
                    data.knownLocks==null||data.releasedDoors==null||data.inspectedTerminals==null||
                    data.patients==null||(!string.IsNullOrEmpty(data.photo)&&!Guid.TryParseExact(data.photo,"N",out _)))
                    throw new InvalidDataException("Invalid hospital save fields.");
                return data;
            }catch(FileNotFoundException){return null;}
            catch(DirectoryNotFoundException){return null;}
            catch(Exception e) when(e is ArgumentException or InvalidDataException){
                Debug.LogWarning($"Could not read {path}: {e.Message}");
                return null;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
                // A file locked by another process may be perfectly valid. Never replace it
                // with a stale legacy import or a backup in this session.
                readOnly=true;
                Debug.LogWarning($"Cannot access {path}. Writes disabled: {e.Message}");
                return null;
            }
        }

        string PhotoPath(string id)=>Path.Combine(photos,id+".jpg");
        internal byte[] ReadPhoto(HospitalSave data){
            if(data.pendingPhoto!=null)return data.pendingPhoto;
            if(string.IsNullOrEmpty(data.photo))return null;
            try{return File.ReadAllBytes(PhotoPath(data.photo));}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){
                Debug.LogWarning("Cannot load gallery photo: "+e.Message);
                return null;
            }
        }

        static void WriteFile(string path,byte[] bytes,int count){
            using var stream=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None);
            stream.Write(bytes,0,count);
            stream.Flush(true);
        }

        Task writer;
        HospitalSave snapshot;
        byte[] jsonBuffer;
        internal bool Writing=>writer!=null;
        internal bool WriteCompleted=>writer.IsCompleted;

        // The session drains the previous write before preparing another snapshot.
        internal bool Commit(HospitalSave data,bool background=false){
            if(Writing||readOnly||data.checkpoint<0||data.checkpoint>Ponyeo.Checkpoint.Last)return false;
            var copy=data.Snapshot();
            copy.version=Version;
            if(copy.pendingPhoto!=null)copy.photo=Guid.NewGuid().ToString("N");
            try{
                var json=JsonUtility.ToJson(copy,true);
                var jpg=copy.pendingPhoto;
                var id=copy.photo;
                if(background){
                    snapshot=copy;
                    writer=Task.Run(()=>WriteSnapshot(json,jpg,id));
                    return true;
                }
                WriteSnapshot(json,jpg,id);
            }catch(Exception e) when(SaveError(e)){return Failed(copy,e);}
            return Published(data,copy);
        }

        void WriteSnapshot(string json,byte[] jpg,string id){
            Directory.CreateDirectory(folder);
            // Use a fresh name so an interrupted write cannot alter either saved photo.
            if(jpg!=null){
                Directory.CreateDirectory(photos);
                WriteFile(PhotoPath(id),jpg,jpg.Length);
            }
            // Only one writer is active per store. A shorter save must not include the old tail.
            var utf8=System.Text.Encoding.UTF8;
            int size=utf8.GetByteCount(json);
            if(jsonBuffer==null||jsonBuffer.Length<size)jsonBuffer=new byte[Math.Max(4096,size)];
            int count=utf8.GetBytes(json,0,json.Length,jsonBuffer,0);
            var temp=primary+".tmp";
            WriteFile(temp,jsonBuffer,count);
            // Keep the healthy backup during recovery.
            if(File.Exists(primary))File.Replace(temp,primary,primaryValid?backup:Path.Combine(folder,"save.damaged.json"));
            else File.Move(temp,primary);
        }

        internal bool FinishCommit(HospitalSave data){
            var copy=snapshot;
            try{writer.GetAwaiter().GetResult();}
            catch(Exception e) when(SaveError(e)){return Failed(copy,e);}
            finally{writer=null;snapshot=null;}
            return Published(data,copy);
        }

        static bool SaveError(Exception e)=>e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
        bool Failed(HospitalSave copy,Exception error){
            if(copy.pendingPhoto!=null)RemovePhoto(copy.photo);
            Debug.LogWarning("Hospital save failed: "+error.Message);
            return false;
        }

        bool Published(HospitalSave data,HospitalSave copy){
            string retired=backupPhoto;
            if(primaryValid)backupPhoto=primaryPhoto;
            primaryValid=true;
            primaryPhoto=copy.photo;
            data.version=copy.version;
            if(copy.pendingPhoto!=null&&data.pendingPhoto==copy.pendingPhoto){
                data.photo=copy.photo;
                data.pendingPhoto=null;
            }
            Describe(copy);
            if(!string.IsNullOrEmpty(retired)&&retired!=primaryPhoto&&retired!=backupPhoto)RemovePhoto(retired);
            return true;
        }

        void RemovePhoto(string id){
            try{File.Delete(PhotoPath(id));}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){
                Debug.LogWarning("Could not retire gallery photo: "+e.Message);
            }
        }
    }
}

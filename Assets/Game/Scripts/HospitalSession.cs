namespace Ponyeo {
    // One run owns its working copy. The store still describes the last successful
    // save while a new game waits for its first checkpoint.
    internal sealed class HospitalSession {
#if HORORA_DEMO
        // The full game can save upstairs. Keep the two sets of checkpoints independent.
        internal const string legacyCheckpoint="Myeongsuk.demo.entry";
#else
        internal const string legacyCheckpoint="Myeongsuk.entry";
#endif
        internal HospitalSaveStore Store {get;private set;}
        internal HospitalSave Data {get;private set;}=new();
        internal bool Pending {get;private set;}
        float retryAt;

        internal HospitalEntry Open(EntryMode requested,int startingCheese,UpperKind[] kinds,bool allowMigration){
            Store=new HospitalSaveStore(HospitalSaveStore.Folder);
            var previous=Store.Open(legacyCheckpoint,startingCheese,kinds,allowMigration);
            if(requested==EntryMode.Load){
                if(previous!=null)Data=previous;
                else requested=EntryMode.NewGame;
            }
            return new HospitalEntry(requested,Data.checkpoint);
        }

        // Coalesce discoveries without snapshotting unrelated live inventory changes.
        internal void MarkChanged(){
            if(Data.checkpoint>=0)Pending=true;
        }

        internal void Flush(float now,bool force){
            if(!Pending||(!force&&now<retryAt))return;
            Pending=!Store.Commit(Data);
            retryAt=Pending?now+5f:0;
        }
    }
}

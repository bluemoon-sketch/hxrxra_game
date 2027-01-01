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
        bool dirty;
        internal bool Pending=>dirty||Store.Writing;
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
            if(Data.checkpoint>=0)dirty=true;
        }

        internal void Flush(float now,bool force){
            if(Store==null)return;
            if(Store.Writing){
                if(!force&&!Store.WriteCompleted)return;
                if(!Store.FinishCommit(Data)){
                    dirty=true;
                    retryAt=now+5f;
                }
            }
            if(!dirty||(!force&&now<retryAt))return;
            // Checkpoints, pause, restart and shutdown must see a completed save.
            dirty=!Store.Commit(Data,background:!force);
            retryAt=dirty?now+5f:0;
        }
    }
}

namespace Ponyeo {
    // Stable IDs shared by legacy PlayerPrefs and version 1 JSON. Never renumber.
    internal static class Checkpoint {
        // 0..7 encode floor and travel direction, including the unbuilt upper floors.
        internal const int AfterCall=8,AfterEmergency=9,AfterExamKey=10,GuardKey=11,PharmacyNote=12;
        internal const int Storage=13,Generator=14,UpstairsGate=15,KnightLanding=16,Neurology=17;
        internal const int ScopeTwo=18,ScopeExit=19,Film=20,Flowers=21,FiguresMedicine=22,FiguresPediatrics=23;
        internal const int ScopeCleared=24,DressingBlocked=25,BloodDrawKey=26,Treatment=27,DressingCleared=28,Orthopedics=29,Last=Orthopedics;

        internal static bool ReachedDressing(int id)=>id is DressingBlocked or BloodDrawKey or Treatment or DressingCleared or Orthopedics;
        internal static bool HasScopeRoute(int id)=>id is ScopeTwo or Film or ScopeExit or Flowers or FiguresMedicine or FiguresPediatrics or ScopeCleared||ReachedDressing(id);
        internal static bool IsFirstFloorRoom(int id)=>id is AfterEmergency or AfterExamKey or GuardKey
            or PharmacyNote or Storage or Generator or UpstairsGate;
        internal static bool HasKnight(int id)=>id is KnightLanding or Neurology||HasScopeRoute(id);
        internal static bool HasEnteredGenerator(int id)=>id is Generator or UpstairsGate||HasKnight(id);
    }

    internal enum EntryMode {
        NewGame, Load, AfterCall, AfterEmergency, AfterExamKey, AfterGuardKeys, AfterPharmacyNote,
        EnterStorage, AfterWarden, EnterGenerator, UpstairsGate, Outpatient, AfterNeurologyBoards,
        EnterScopeTwo, ExitScopeOne, BraceFilm, AfterFlowers, AfterFigures, ClearScope, BlockDressing, AfterBloodDrawKey, EnterTreatment, ClearDressing, EnterOrthopedics
    }

    // A preset seeds earlier discoveries. Loading that same checkpoint must keep
    // the player's actual discoveries, including changes made after arriving.
    internal readonly struct HospitalEntry {
        internal readonly EntryMode Mode;
        internal readonly int Id;
        internal bool Load=>Mode==EntryMode.Load;
        internal bool ClearedDressing=>Mode is EntryMode.ClearDressing or EntryMode.EnterOrthopedics;
        internal bool EnteredTreatment=>Mode==EntryMode.EnterTreatment||ClearedDressing;
        internal bool HasBloodDrawKey=>Mode==EntryMode.AfterBloodDrawKey||EnteredTreatment;
        internal bool ClearedScope=>HasBloodDrawKey||Mode is EntryMode.ClearScope or EntryMode.BlockDressing;
        internal bool AfterFlowers=>Mode==EntryMode.AfterFlowers||ClearedScope;
        internal bool FiguresCleared=>AfterFlowers||Mode==EntryMode.AfterFigures;
        internal bool ExitScope=>FiguresCleared||Mode==EntryMode.ExitScopeOne;
        internal bool BraceFilm=>Mode==EntryMode.BraceFilm;
        internal bool ReachedFilm=>BraceFilm||ExitScope;
        internal bool ScopeTwo=>ReachedFilm||Mode==EntryMode.EnterScopeTwo;
        internal bool AfterPry=>ScopeTwo||Mode==EntryMode.AfterNeurologyBoards;
        internal bool SecondFloor=>AfterPry||Mode==EntryMode.Outpatient;
        internal bool FirstFloorComplete=>SecondFloor||Mode==EntryMode.UpstairsGate;
        internal bool Generator=>FirstFloorComplete||Mode==EntryMode.EnterGenerator;
        internal bool Pharmacy=>Generator||Mode is EntryMode.AfterPharmacyNote or EntryMode.EnterStorage or EntryMode.AfterWarden;
        internal bool Guard=>Mode==EntryMode.AfterGuardKeys||Pharmacy;
        internal bool Exam=>Mode==EntryMode.AfterExamKey||Guard;
        internal bool Emergency=>Mode==EntryMode.AfterEmergency||Exam;

        internal HospitalEntry(EntryMode mode,int savedId){
            Mode=mode;
            Id=mode switch{
                EntryMode.NewGame=>0,
                EntryMode.Load=>savedId,
                EntryMode.AfterCall=>Checkpoint.AfterCall,
                EntryMode.AfterEmergency=>Checkpoint.AfterEmergency,
                EntryMode.AfterExamKey=>Checkpoint.AfterExamKey,
                EntryMode.AfterGuardKeys=>Checkpoint.GuardKey,
                EntryMode.AfterPharmacyNote=>Checkpoint.PharmacyNote,
                EntryMode.EnterStorage or EntryMode.AfterWarden=>Checkpoint.Storage,
                EntryMode.EnterGenerator=>Checkpoint.Generator,
                EntryMode.UpstairsGate=>Checkpoint.UpstairsGate,
                EntryMode.Outpatient=>Checkpoint.KnightLanding,
                EntryMode.AfterNeurologyBoards=>Checkpoint.Neurology,
                EntryMode.EnterScopeTwo=>Checkpoint.ScopeTwo,
                EntryMode.ExitScopeOne=>Checkpoint.ScopeExit,
                EntryMode.BraceFilm=>Checkpoint.Film,
                EntryMode.AfterFlowers=>Checkpoint.Flowers,
                EntryMode.AfterFigures=>Checkpoint.FiguresPediatrics,
                EntryMode.ClearScope=>Checkpoint.ScopeCleared,
                EntryMode.BlockDressing=>Checkpoint.DressingBlocked,
                EntryMode.AfterBloodDrawKey=>Checkpoint.BloodDrawKey,
                EntryMode.EnterTreatment=>Checkpoint.Treatment,
                EntryMode.ClearDressing=>Checkpoint.DressingCleared,
                EntryMode.EnterOrthopedics=>Checkpoint.Orthopedics,
                _=>throw new System.ArgumentOutOfRangeException(nameof(mode))
            };
        }

        internal int Value(int saved,int afterEmergency=0)=>Load?saved:Emergency?afterEmergency:0;
    }
}

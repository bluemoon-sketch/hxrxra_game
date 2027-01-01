using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    // Permanent save IDs, independent of scene order. Never renumber or reuse an ID.
    // For the original doors only, ID = legacy bit index + 1. ID 18 is retired.
    internal enum DoorId {
        None=0, Emergency=1, Reception=2, TreatmentWest=3, TreatmentSouth=4,
        ExamWest=5, ExamNorth=6, Dispensary=7, DispensaryBoards=8, InjectionWest=9,
        Generator=10, Electrical=11, StorageLink=12, Storage=13, Upstairs=14,
        OrthoNorth=15, OrthoSouth=16, Endoscopy2Hall=17,
        NeurologyBoards=19, ThoracicBoards=20, Pediatrics=21, DressingNorth=22,
        ScopeOne=23, ScopeTwo=24, Theatre=25, CT=26, MedicineChain=27, PediatricChain=28,
        BloodDraw=29, Treatment2F=30
    }

    // A checkpoint plus only the discoveries that persist across retries.
    // Live state (including cheese consumption) is not serialized implicitly.
    [Serializable]
    internal sealed class HospitalSave {
        public int version;
        public int checkpoint=-1;
        public string location,locationId,savedAt;
        public int map,staffBadge,parkBadge,cheese,linenCheese,ultrasoundCheese,rustyExamKey,lab;
        public string records;
        public int pharmacy,storageRoute,clinicPeek,clinicCross,knownHallBlocks,roomMarks,washrooms;
        public int numberedMarks; // Same glyph bits as roomMarks. Older saves start with no answers.
        public int sujin,badgeBeforeSujin,mirror,clinicSafe,trialSafe;
        public int fuseCase,generatorFuse,fuses,installedFuses,main;
        public int bowlFilled,bloodChip,knight,corridorGrip,landingBeds,patientGimmick,wardenGone;
        public int neurology,neuroSpider,thoracic,burstTubes,filmDoor,watcher,defeatedUpper,lounge,recoveryDoors;
        public int pediatricScare,mannequinRounds;
        public int mannequinPair; // 0 before entry, 1-8 matching slot, -1 solved.
        public int mannequinOdd; // 0 unassigned, 1-16 across both rooms, -1 after the traitor.
        public int mannequinMistakes;
        public bool dressingKeySeen;
        public bool lungHeard,lungCleared;
        public bool dressingRouteShown;
        public int ctFrontHits,ctSideHits;
        public float ctFrontImpact,ctSideImpact;
        public bool mannequinClueRead;
        public bool figureTorchHintSeen;
        public bool ponyeoWallet;
        public bool emptySyringe;
        public bool ponyeoBloodSample;
        public bool bloodSafeOpen;
        public bool treatmentEntered;
        public DoorId orthopedicsEntry;
        public bool ponyeoRecordRead;
        public bool trialNumberMatched;
        public bool childDrawing,secondFloorMap,secondFloorMapOpened;
        public DoorId[] knownLocks,releasedDoors,inspectedTerminals;
        public bool hasTerminalHistory;
        public Patient[] patients;
        public string photo;
        [NonSerialized] public byte[] pendingPhoto;

        // Serialize arrays on the calling thread. Only the immutable JPG is shared with the writer.
        internal HospitalSave Snapshot()=>(HospitalSave)MemberwiseClone();

        [Serializable]
        internal struct Patient {
            public UpperKind kind;
            public float remaining;
            public bool placed;
            public Vector4 spot;
        }

        internal static DoorId[] DecodeDoors(int mask){
            var ids=new List<DoorId>();
            for(int bit=0;bit<=27;bit++)
                if(bit!=17&&(mask&(1<<bit))!=0)ids.Add((DoorId)(bit+1));
            return ids.ToArray();
        }

        // Read the old slot as a whole. Missing keys must retain the old load defaults.
        internal static HospitalSave ReadLegacy(string prefix,int startingCheese,UpperKind[] kinds){
            if(!PlayerPrefs.HasKey(prefix))return null;
            int id=PlayerPrefs.GetInt(prefix);
            int Int(string suffix,int fallback=0)=>PlayerPrefs.GetInt(prefix+"."+suffix,fallback);
            string Text(string suffix)=>PlayerPrefs.GetString(prefix+"."+suffix,"");
            var data=new HospitalSave{
                checkpoint=id,location=Text("location"),locationId=Text("locationId"),savedAt=Text("savedAt"),
                map=Int("map"),staffBadge=Int("staffBadge221"),parkBadge=Int("park117"),
                cheese=Int("cheese",startingCheese),linenCheese=Int("cheese.linen"),ultrasoundCheese=Int("cheese.ultrasound"),
                rustyExamKey=Int("rustyExamKey"),lab=Int("dispensaryLab"),records=Text("records"),
                pharmacy=Int("pharmacy"),storageRoute=Int("storageRoute"),clinicPeek=Int("clinicPeek"),
                clinicCross=Int("clinicCross"),knownHallBlocks=Int("knownHallBlocks"),roomMarks=Int("roomMarks"),
                washrooms=Int("washrooms"),sujin=Int("sujin"),badgeBeforeSujin=Int("badgeBeforeSujin"),
                mirror=Int("mirror7131"),clinicSafe=Int("clinicSafe"),trialSafe=Int("trialSafe"),
                fuseCase=Int("fuseCase"),generatorFuse=Int("generatorFuse"),fuses=Int("fuses",-1),
                installedFuses=Int("installedFuses"),main=Int("main"),bowlFilled=Int("bowlFilled"),
                bloodChip=Int("bloodChip"),knight=Int("knight",id is >=2 and <=7?1:0),
                corridorGrip=Int("corridorGrip"),landingBeds=Int("landingBeds"),patientGimmick=Int("patientGimmick"),
                wardenGone=Int("wardenGone"),neurology=Int("neurology"),neuroSpider=Int("neuroSpider"),
                thoracic=Int("thoracic"),burstTubes=Int("burstTubes"),filmDoor=Int("filmDoor"),
                watcher=Int("watcher"),defeatedUpper=Int("defeatedUpper"),lounge=Int("lounge"),
                recoveryDoors=Int("recoveryDoors"),knownLocks=DecodeDoors(Int("knownLocks")),
                releasedDoors=DecodeDoors(Int("releasedDoors")),inspectedTerminals=DecodeDoors(Int("inspectedTerminals")),
                hasTerminalHistory=PlayerPrefs.HasKey(prefix+".inspectedTerminals"),
                patients=new Patient[kinds.Length]
            };
            for(int i=0;i<kinds.Length;i++){
                var kind=kinds[i];
                var p=new Patient{kind=kind,remaining=PlayerPrefs.GetFloat(prefix+".patientRemaining."+(int)kind)};
                var spot=Text("patientSpot."+(int)kind);
                if(spot.Length>0){
                    try{p.spot=JsonUtility.FromJson<Vector4>(spot);p.placed=true;}
                    catch(ArgumentException){Debug.LogWarning("Ignoring invalid legacy patient position.");}
                }
                data.patients[i]=p;
            }
            var photo=Text("luminolPhoto");
            if(photo.Length>0){
                try{data.pendingPhoto=Convert.FromBase64String(photo);}
                catch(FormatException){Debug.LogWarning("Ignoring invalid legacy gallery photo.");}
            }
            return data;
        }
    }
}

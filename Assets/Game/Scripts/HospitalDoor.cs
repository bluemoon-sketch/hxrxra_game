using UnityEngine;
using System.Linq;
using UnityEngine.InputSystem;
using System.Collections;

namespace Ponyeo {
    public sealed class HospitalDoor : MonoBehaviour {
        public Transform[] hinges;
        MeshFilter focusLeaf;
        internal MeshFilter FocusLeaf {
            get {
                // Some doors replace their original panels during room setup.
                if(!focusLeaf||!focusLeaf.gameObject.activeInHierarchy)
                    focusLeaf=hinges[0].GetComponentInChildren<MeshFilter>();
                return focusLeaf;
            }
        }
        public float span;
        public int stair;
        public bool stall;
        internal int StallNumber {get;set;}
        public bool heldOpen;
        internal bool Sliding {get;set;}
        void OnEnable(){if(heldOpen)Swing(1,1);}
        internal bool SilkSealed {get;set;}
        internal bool CrawlerSealed {get;set;}
        internal bool Braced {get;set;}
        internal bool Sealed=>SilkSealed||CrawlerSealed||Braced;
        public float Side{get;private set;}
        public bool Open {get;private set;}
        internal bool OpeningByMonster {get;private set;}
        internal float SwingDuration=>Sliding?1.29f:.46f;
        internal IEnumerator PushOpen(float side,float duration){
            if(Sealed)yield break;
            OpeningByMonster=true;
            for(float t=0;t<duration;t+=Time.deltaTime){
                if(Sealed){OpeningByMonster=false;yield break;}
                Swing(t/duration,side);
                yield return null;
            }
            Swing(1,side);
            OpeningByMonster=false;
        }
        void OnDisable(){
            if(!OpeningByMonster)return;
            Swing(1,Side);
            OpeningByMonster=false;
        }
        internal void MountMark(Transform mark){
            // The quad faces local -Z. Keep it on the right leaf as seen from inside.
            float side=Mathf.Sign(transform.InverseTransformPoint(mark.position).z);
            mark.SetParent(hinges[side>0?0:1],false);
            mark.SetLocalPositionAndRotation(new Vector3(side*span*.22f,1.18f,side*.031f),
                Quaternion.Euler(0,side>0?180:0,0));
            mark.localScale*=.73f;
        }

        public void Swing(float t,float side){
            if(Sealed&&t>=1)return;
            if(heldOpen){t=1;side=1;}
            Side=side;
            if(Sliding){
                float travel=(1+Mathf.SmoothStep(0,1,t))*span*.5f;
                for(int i=0;i<hinges.Length;i++)hinges[i].localPosition=Vector3.right*(i==0?-travel:travel);
                Open=t>=1;
                return;
            }
            for(int i=0;i<hinges.Length;i++)SwingLeaf(i,t,side);
            Open=t>=1;
        }
        internal void SwingLeaf(int i,float t,float side){
            float angle=side*89f*Mathf.SmoothStep(0,1,t);
            hinges[i].localRotation=Quaternion.Euler(0,i==0?angle:-angle,0);
        }
        internal bool BlocksThreshold(Vector3 from,Vector3 to){
            if(Open||heldOpen||!isActiveAndEnabled)return false;
            var a=transform.InverseTransformPoint(from);
            var b=transform.InverseTransformPoint(to);
            if(a.z*b.z>0||Mathf.Approximately(a.z,b.z))return false;
            // Cover the seam between double leaves and the gaps at the jambs.
            float x=Mathf.Lerp(a.x,b.x,a.z/(a.z-b.z));
            return Mathf.Abs(x)<=span*.5f+.06f;
        }
        public float Distance(Vector3 point){
            if(heldOpen)return float.PositiveInfinity;
            var p=transform.InverseTransformPoint(point);
            if(Mathf.Abs(p.x)>span*.5f+.22f||Mathf.Abs(p.y)>.55f)return float.PositiveInfinity;
            return Mathf.Abs(p.z);
        }
    }

    public sealed partial class HospitalTour {
        public HospitalDoor[] doors;
        bool canOpen,canClose,knownLock;
        readonly System.Collections.Generic.Dictionary<HospitalDoor,DoorId> clinicLocks=new();
        HospitalDoor treatmentWest,treatmentSouth,examWest,examNorth,injectionWest;
        HospitalDoor generatorDoor,electricalDoor,storageLink,storageDoor;
        internal HospitalDoor PlayerDoor {get;private set;}
        bool movingDoor;
        readonly System.Collections.Generic.HashSet<DoorId> knownLocks=new(),releasedDoors=new(),inspectedTerminals=new();
        void SaveKnownLocks(){
            if(!ReadControls)return;
            progress.knownLocks=knownLocks.ToArray();
            MarkProgressChanged();
        }
        void SaveReleasedDoors(){
            if(!ReadControls)return;
            progress.releasedDoors=releasedDoors.ToArray();
            SaveKnownLocks();
        }
        void SaveTerminalHistory(){
            progress.inspectedTerminals=inspectedTerminals.ToArray();
            progress.hasTerminalHistory=true;
        }

        void RestoreDoorHistory(HospitalEntry entry){
            knownLocks.Clear();
            releasedDoors.Clear();
            inspectedTerminals.Clear();
            if(entry.Load){
                knownLocks.UnionWith(progress.knownLocks);
                releasedDoors.UnionWith(progress.releasedDoors);
                // Older saves could unlock the damaged theatre reader with the endoscopy PIN.
                releasedDoors.Remove(DoorId.Theatre);
            }else if(entry.Emergency)knownLocks.Add(DoorId.Reception);
        }

        void ApplyDoorProgress(HospitalEntry entry){
            if(enteredGenerator)releasedDoors.Add(DoorId.Generator);
            if(entry.FirstFloorComplete)releasedDoors.UnionWith(new[]{DoorId.TreatmentWest,DoorId.TreatmentSouth,DoorId.Upstairs});
            if(entry.Id is >=1 and <=7)releasedDoors.Add(DoorId.Upstairs);
            if(wardenGone)releasedDoors.Add(DoorId.StorageLink);
            if(entry.Exam)releasedDoors.Add(DoorId.DispensaryBoards);
            if(entry.Guard)releasedDoors.UnionWith(guardDoors);
            if(lab.Complete)releasedDoors.UnionWith(examKeyDoors);
            knownLocks.ExceptWith(releasedDoors);
            // Before terminal history existed, either a lock attempt or an unlock counted.
            if(entry.Load){
                if(progress.hasTerminalHistory)inspectedTerminals.UnionWith(progress.inspectedTerminals);
                else foreach(var idToCheck in new[]{DoorId.Upstairs,DoorId.StorageLink})
                    if(knownLocks.Contains(idToCheck)||releasedDoors.Contains(idToCheck))inspectedTerminals.Add(idToCheck);
            }
            if(entry.ReachedFilm)inspectedTerminals.UnionWith(new[]{DoorId.Upstairs,DoorId.StorageLink,DoorId.ScopeOne,DoorId.ScopeTwo});
            RestoreGuardKeys();
            dutySheet.gameObject.SetActive(!records.Contains(RecordId.DutyLog));
            RestoreBoards();
            foreach(var pair in chains)pair.Value.loop.gameObject.SetActive(Chained(pair.Key));
        }

        DoorId LockFor(HospitalDoor door){
            if(Chained(door))return chains[door].id;
            if(clinicLocks.TryGetValue(door,out var clinicLock))return clinicLock;
            if(door.stair>0 && door.transform.parent==floors[0].transform)return DoorId.Upstairs;
            if(door==emergencyLink)return DoorId.Emergency;
            if(door==receptionExit)return DoorId.Reception;
            if(door==treatmentWest)return DoorId.TreatmentWest;
            if(door==treatmentSouth)return DoorId.TreatmentSouth;
            if(door==examWest)return DoorId.ExamWest;
            if(door==examNorth)return DoorId.ExamNorth;
            if(door==injectionWest)return DoorId.InjectionWest;
            if(door==dispensaryLink)return DoorId.Dispensary;
            if(door==generatorDoor)return DoorId.Generator;
            if(door==electricalDoor)return DoorId.Electrical;
            if(door==storageDoor)return DoorId.Storage;
            if(door==storageLink)return DoorId.StorageLink;
            return DoorId.None;
        }
        DoorId RemainingLock(HospitalDoor door){
            var id=LockFor(door);
            return releasedDoors.Contains(id)?DoorId.None:id;
        }
        void RememberLock(DoorId key){
            if(key==DoorId.None||!knownLocks.Add(key))return;
            SaveKnownLocks();
        }
        void Unlock(DoorId key){
            if(key==DoorId.None)return;
            releasedDoors.Add(key);
            knownLocks.Remove(key);
        }
        void ReleaseDoor(DoorId key,int? saveAt=null){
            Unlock(key);
            if(saveAt.HasValue){SaveEntry(saveAt.Value);return;}
            SaveReleasedDoors();
        }
        [System.NonSerialized] GUIStyle keyText,actionLabel,cancelLabel;
        readonly GUIContent actionText=new();
        readonly GUIContent promptText=new();
        GUIStyle InteractionLabel(int size)=>new GUIStyle(style){
            fontSize=size,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
            wordWrap=false,clipping=TextClipping.Overflow,
            normal={textColor=Color.white},hover={textColor=Color.white}
        };
        // Fractional HUD scales can round a measured label down by a pixel.
        // Leave room on both sides without shifting the key or changing the gap.
        Rect InteractionTextRect(GUIStyle font,GUIContent text,Vector2 center,float gap,bool escape=false){
            var size=font.CalcSize(text);
            float width=Mathf.Ceil(size.x);
            float keyWidth=escape?60:40;
            float left=center.x-(keyWidth+gap+width)*.5f;
            if(escape)DrawEscapeKey(new Rect(left,center.y-18,keyWidth,36));
            else DrawInteractionKey(new Rect(left,center.y-20,keyWidth,40),true);
            float height=Mathf.Max(40,Mathf.Ceil(size.y)+4);
            return new Rect(left+keyWidth+gap-4,center.y-height*.5f,width+8,height);
        }
        internal static readonly Rect InteractionKeyUV=new Rect(.303f,.243f,.158f,.457f);
        internal void DrawInteractionKey(Rect rect,bool useBinding){
            string key=useBinding?Binding(Key.E):"E";
            if(key=="E"){
                GUI.DrawTextureWithTexCoords(rect,hidePrompt,InteractionKeyUV);
                return;
            }
            GUI.DrawTexture(rect,actionPlate);
            GUI.Label(rect,key,style);
        }
        bool DrawActionButton(string label,bool escape=false){
            var button=escape?new Rect(1000,615,240,38):new Rect(512,614,256,64);
            GUI.color=Color.white;
            var font=escape?(cancelLabel??=InteractionLabel(17)):(actionLabel??=InteractionLabel(24));
            actionText.text=GameText.T(label);
            var textRect=InteractionTextRect(font,actionText,button.center,escape?10:20,escape);
            GUI.Label(textRect,actionText,font);
            // Placement cancellation is handled by NeuroChoiceInput, without a mouse hit area.
            return !escape&&GUI.Button(button,GUIContent.none,GUIStyle.none);
        }
        // Interaction prompts take only the action. Never reveal the target before inspection.
        enum PromptAction { Inspect, Hide, Exit, Open, Close, Locked, Blocked, Pickup, Pet, Broadcast, Pose, Dress, UseItem, UseFuse, Use, Move, Place, Push, Record, Choose, LookUnder }
        void KeyPrompt(PromptAction action,float centerY=546f){
            string label=action switch{
                PromptAction.Push=>"밀기",
                PromptAction.Record=>"기록",
                PromptAction.Move=>"이동한다",
                PromptAction.Place=>"배치한다",
                PromptAction.Inspect=>"조사",
                PromptAction.LookUnder=>"밑을 본다",
                PromptAction.Choose=>"선택",
                PromptAction.UseItem=>"아이템 사용",
                PromptAction.UseFuse=>"퓨즈 사용",
                PromptAction.Use=>"사용",
                PromptAction.Pickup=>"줍기",
                PromptAction.Pet=>"쓰다듬기",
                PromptAction.Broadcast=>"방송하기",
                PromptAction.Pose=>"포즈잡기",
                PromptAction.Dress=>"갈아입기",
                PromptAction.Hide=>"숨기",
                PromptAction.Exit=>"나가기",
                PromptAction.Open=>"열기",
                PromptAction.Locked=>"열기(잠김)",
                PromptAction.Blocked=>"열기(X)",
                PromptAction.Close=>"닫기",
                _=>throw new System.ArgumentOutOfRangeException(nameof(action))
            };
            keyText??=InteractionLabel(26);
            promptText.text=GameText.T(label);
            var textRect=InteractionTextRect(keyText,promptText,new Vector2(640,centerY),10);
            var shadow=textRect;
            shadow.position+=new Vector2(1,2);
            GUI.contentColor=Color.black;GUI.Label(shadow,promptText,keyText);
            GUI.contentColor=Color.white;GUI.Label(textRect,promptText,keyText);
        }
        // Keep the prompt at the threshold. Only make room for the moving panel on use.
        IEnumerator StepClear(Vector3 away,float distance){
            var motor=player.GetComponent<CharacterController>();
            var body=player.transform;
            var start=body.position;
            var initial=body.rotation;
            var facing=Quaternion.LookRotation(-away);
            float duration=Mathf.Max(.14f,distance/1.65f);
            player.UpdateGait(distance/duration,false,true);
            for(float t=0;t<duration;){
                t+=Time.deltaTime;
                body.rotation=Quaternion.Slerp(initial,facing,Mathf.SmoothStep(0,1,t/.2f));
                float step=distance*Mathf.SmoothStep(0,1,t/duration)-Vector3.Dot(body.position-start,away);
                motor.Move(away*step);
                player.PlaceCamera(Time.deltaTime);
                yield return null;
            }
        }
        bool HasClearance(Vector3 origin,Vector3 away,float needed){
            if(Vector3.Dot(player.transform.position-origin,away)>=needed-.025f)return true;
            // A wall or prop stopped the backstep. Leave the door where it was.
            player.Animate("Idle",.1f);InSequence=false;
            return false;
        }
        const float DoorReach=1.35f;
        HospitalDoor lastDoor;
        public void CheckDoors(bool use){
            focus=default;
            FindDoors(use);
        }
        void FindDoors(bool use){
            canOpen=canClose=knownLock=false;
            var previous=lastDoor;
            lastDoor=null;
            if(BlockInput)return;
            if(AtEntrance()){
                StartCoroutine(Enter());
                return;
            }
            var pos=player.transform.position;
            if(level==0&&PharmacyBroken&&clinicCross&&clinicEntrance.Distance(pos)<=DoorReach)
                MarkClinicBlocked(false);
            if(!focus.root&&level==0&&Entered&&CheckPharmacy(pos))return;
            var view=Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
            HospitalDoor selected=null;
            foreach(var door in doors){
                if(door.Sealed||SealedForWarden(door))continue;
                if(door.OpeningByMonster||(door==pharmacy&&!PharmacyBroken)||!door.gameObject.activeInHierarchy)continue;
                float d=door.Distance(pos);
                // A small release margin avoids flicker at the edge of reach.
                if(d>DoorReach+(door==previous ? .12f : 0))continue;
                var center=door.transform.position;
                var delta=center-pos;
                var right=door.transform.right;
                var closest=delta-right*Mathf.Clamp(Vector3.Dot(delta,right),-door.span*.5f,door.span*.5f);
                if(Vector3.Dot(view,closest)<-.08f)continue;
                if(Physics.Linecast(pos+Vector3.up,center+Vector3.up,out var hit,1,QueryTriggerInteraction.Ignore)&&!hit.transform.IsChildOf(door.transform))continue;
                float height=door.stall?1.84f:2.37f;
                var size=right*door.span;
                var zone=new Bounds(center+Vector3.up*(height*.5f),new Vector3(Mathf.Abs(size.x)+.08f,height,Mathf.Abs(size.z)+.08f));
                Offer(FocusKind.Door,door.transform,area:zone,mesh:door.FocusLeaf);
                if(focus.root==door.transform)selected=door;
            }
            if(focus.kind!=FocusKind.Door||player.Busy)return;
            lastDoor=selected;
            // The whole doorway targets the picture once. Its lock state never changes.
            if(selected==medicineDoor&&drawingFrame&&drawingFrame.gameObject.activeInHierarchy&&!Chained(selected)){
                focus.kind=FocusKind.Sheet;
                focus.root=drawingFrame;
                focus.mesh=drawingFrame.GetComponentInChildren<MeshFilter>();
                focus.index=(int)RecordId.ChildDrawing;
                if(use)UseFocus();
                return;
            }
            HandleDoor(lastDoor,use);
        }
        void HandleDoor(HospitalDoor choice,bool use){
            var pos=player.transform.position;
            canOpen=true;
            if(choice.StallNumber>0){
                if(use)StartCoroutine(InspectStall(choice));
                return;
            }
            if(BlockedByIV(choice)){
                if(use)opening.Begin(player,ArrivalDialogue.Scene.ClearIVHall);
                return;
            }
            if(NeuroLocked(choice)){
                knownLock=true;
                if(use)doorAudio.Locked(cues,choice);
                return;
            }
            if(Chained(choice)){
                if(use)StartCoroutine(InspectChain(choice));
                return;
            }
            if(Boarded(choice)){
                if(use)StartCoroutine(PryBoards(choice));
                return;
            }
            if(choice==clinicEntrance&&!PharmacyBroken){
                if(!use)return;
                var reaction=clinicCross?ArrivalDialogue.Scene.ClinicRetry:ArrivalDialogue.Scene.ClinicBlocked;
                MarkClinicBlocked(true);
                StartCoroutine(TryHandle(reaction));
                return;
            }
            if(choice==pharmacy){
                if(use)StartCoroutine(TryHandle(ArrivalDialogue.Scene.BrokenHandle));
                return;
            }
            var key=RemainingLock(choice);
            // Leaving room 2 never grants entry from recovery. An open door may always close.
            if(choice==scopeTwo&&(choice.Open||choice.transform.InverseTransformPoint(pos).z>0))
                key=DoorId.None;
            if(NeedsClinicReader(choice)){
                if(use)AccessClinicReader(choice);
                return;
            }
            // Local +Z is the emergency-side corridor at reception and the inside at treatment.
            if((key is DoorId.Reception or DoorId.TreatmentWest or DoorId.TreatmentSouth)
                &&choice.transform.InverseTransformPoint(pos).z>0){
                if(use)ReleaseDoor(key);
                key=DoorId.None;
            }
            if(key==DoorId.Emergency&&safeState>=SafeState.CarryingKey){
                if(use&&safeState==SafeState.CarryingKey)AdvanceSafe(SafeState.DoorUnlocked);
                key=DoorId.None;
            }
            if(key!=DoorId.None){
                knownLock=knownLocks.Contains(key);
                if(!use)return;
                RememberLock(key);
                if(key==DoorId.StorageLink && choice.transform.InverseTransformPoint(pos).z>0){
                    OpenPowerPad();
                    return;
                }
                doorAudio.Locked(cues,choice);
                StartCoroutine(TryHandle(ArrivalDialogue.Scene.LockedDoor));
                return;
            }
            canClose=choice.Open;
            if(use&&choice==OrthoExit&&!canClose&&pos.x>=choice.transform.position.x&&TrySilkAmbush())return;
            if(use)StartCoroutine(OpenDoor(choice));
        }
        IEnumerator TryHandle(ArrivalDialogue.Scene reaction){
            InSequence=true;
            canOpen=false;
            player.ShowEquipment(false);
            player.Animate("Interact",.06f);
            yield return new WaitForSeconds(.30f);
            opening.Begin(player,reaction);
            player.Animate("Idle",.15f);
            while(opening.BlocksInput)yield return null;
            player.ShowEquipment(true);
            InSequence=false;
        }
        internal bool DoorLocked(HospitalDoor door)=>door.StallNumber>0||FlowerGame||NeuroLocked(door)||door.Sealed||SealedForWarden(door)||door==pharmacy||Boarded(door)
            ||(door==clinicEntrance&&!PharmacyBroken)
            ||(door==emergencyLink?safeState!=SafeState.DoorUnlocked:RemainingLock(door)!=DoorId.None);
        internal bool CanMonsterOpen(HospitalDoor door)=>door&&door!=PlayerDoor&&door.isActiveAndEnabled&&!door.Open
            &&!(door==scopeOne&&waitingAtScope)
            &&door.stair==0&&!door.heldOpen&&!DoorLocked(door)
            &&(door!=emergencyLink||PatientGimmickCleared)
            &&(door!=secondStall||BowlFilled);
        internal void PushDoor(HospitalDoor door,float side,AudioSource source,float duration){
            doorAudio.Interior(source,door,false);
            door.StartCoroutine(door.PushOpen(side,duration));
        }
        IEnumerator OpenDoor(HospitalDoor door){
            PlayerDoor=door;movingDoor=true;InSequence=true;canOpen=false;
            var body=player.transform;
            float z=door.transform.InverseTransformPoint(body.position).z;
            bool closing=door.Open;
            float side=closing&&z==0?door.Side:Mathf.Sign(z);
            if(closing){
                float needed=.40f+(door.Sliding||side==door.Side?0:door.span/door.hinges.Length);
                if(Mathf.Abs(z)<needed){
                    var away=side*door.transform.forward;
                    yield return StepClear(away,needed-Mathf.Abs(z));
                    if(!HasClearance(door.transform.position,away,needed)){PlayerDoor=null;movingDoor=false;yield break;}
                }
            }
            float swingSide=closing?door.Side:side;
            bool firstVisit=!closing&&BeginLounge(door,side);
            var face=Quaternion.LookRotation(-side*door.transform.forward);
            var initial=body.rotation;
            player.ShowEquipment(false);
            float speed=closing?1f:1.3f;
            player.Animate("Interact",.07f/speed);
            var interact=player.animationPlayer["Interact"];
            float priorSpeed=interact.speed;
            interact.speed*=speed;
            doorAudio.Interior(cues,door,closing);
            float travelTime=door.Sliding?1.08f:.65f;
#if !HORORA_DEMO
            bool revealWatcher=!closing&&door==scopeTwo&&side>0&&!watcherAwake&&internist;
            bool returnWatcher=!closing&&door==scopeOne&&waitingAtScope&&internist;
            if(returnWatcher){
                internist.StageAtDoor(new Vector3(-2.66f,.015f,23.60f));
                internist.transform.rotation=Quaternion.identity;
                Physics.SyncTransforms();
            }
            if(revealWatcher)travelTime=.25f;
#endif
            for(float t=0;t<.214f+travelTime;t+=Time.deltaTime*speed){
                float u=Mathf.SmoothStep(0,1,t/.26f);
                body.rotation=Quaternion.Slerp(initial,face,u);
                float progress=Mathf.Clamp01((t-.21f)/travelTime);
                door.Swing(closing?1-progress:progress,swingSide);
                player.PlaceCamera(Time.deltaTime);
                yield return null;
            }
            if(!closing&&door==storageLink)door.heldOpen=true;
            door.Swing(closing?0:1,swingSide);
            interact.speed=priorSpeed;
            movingDoor=false;
            PlayerDoor=null;
            if(player.hp<=0){InSequence=false;yield break;}
            if(!closing&&door==storageLink&&z>0&&StageWarden())
                yield return WardenThrow(electricalWarden,WardenThrowKind.Entry);
            if(firstVisit)yield return LoungeEncounter();
#if !HORORA_DEMO
            if(revealWatcher)
                yield return MeetWatcher();
            if(returnWatcher){
                waitingAtScope=false;
                watcherAwake=ScopeReturnChase=true;
            }
#endif
            // Only a completed player close can put a door on the pursuit route.
            if(closing&&CanMonsterOpen(door)){
                foreach(var actor in floors[level].GetComponentsInChildren<WardMonster>())
                    if(actor.Pursuing)actor.DoorClosed(door,side);
            }
            if(!closing&&door==emergencyLink&&!PatientGimmickCleared&&patientActor!=null)
                yield return PatientEscape();
            if(!closing&&door==secondStall&&!BowlFilled)yield return FillSecondStall();
            player.ShowEquipment(true);player.Animate("Idle",.1f);
            InSequence=false;
        }
    }
}

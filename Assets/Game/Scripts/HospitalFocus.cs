using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum FocusKind { None, Board, Neuro, Chip, Pawn, Map, Badge, GuardKey, PediatricKey, CrawlerReward, ExamKey, Lab, Medicine,
            Cheese, Sheet, Schedule, Reader, GeneratorFuse, Switch, Safe, Locker, Door, Push, MusicBox, RoomMark, Mannequins, MedicineFigure, Elevator, Wallet, ScopeBarricade, LungBooth, BloodSamples, TrialComputer, DressingBarricade, Suhyeon, Syringe }

        struct Focus {
            public FocusKind kind;
            public Transform root;
            public Component mesh; // MeshFilter for props, SkinnedMeshRenderer for the doctor.
            public int index;
            public float score;
        }
        Focus focus;
        Transform previousFocus;
        bool showAim;
        readonly System.Collections.Generic.Dictionary<Transform,(MeshFilter mesh,Renderer renderer)> focusModels=new();

        // Cache component references only. Moving props and hinged panels need live world bounds.
        (MeshFilter mesh,Renderer renderer) FocusModel(Transform root,FocusKind kind){
            if(focusModels.TryGetValue(root,out var model)&&model.mesh&&model.renderer&&
                model.mesh.gameObject.activeInHierarchy)return model;
            var mesh=kind switch{
                FocusKind.Safe=>root.Find("Housing").GetComponent<MeshFilter>(),
                FocusKind.ExamKey=>rustyKeyModel.GetComponent<MeshFilter>(),
                FocusKind.Locker=>LockerHinge(root).GetComponentInChildren<MeshFilter>(),
                FocusKind.RoomMark=>root.GetComponent<MeshFilter>(),
                _=>null
            };
            if(!mesh)mesh=root.GetComponentInChildren<MeshFilter>();
            if(!mesh)return default;
            return focusModels[root]=(mesh,mesh.GetComponent<Renderer>());
        }

        static bool IsPickup(FocusKind kind)=>kind is FocusKind.Chip or FocusKind.Pawn or FocusKind.Map or
            FocusKind.Badge or FocusKind.Wallet or FocusKind.GuardKey or FocusKind.PediatricKey or FocusKind.CrawlerReward or
            FocusKind.ExamKey or FocusKind.Lab or FocusKind.Medicine or FocusKind.Cheese or FocusKind.Sheet or FocusKind.BloodSamples or FocusKind.Syringe;

        // Eligibility (reach, line of sight, puzzle state) stays with each object.
        // Only camera-space distance decides between eligible targets.
        void Offer(FocusKind kind,Transform root,int index=0,Bounds? area=null,MeshFilter mesh=null){
            if(!root||!root.gameObject.activeInHierarchy)return;
            Bounds bounds;
            if(mesh&&area.HasValue)bounds=area.Value;
            else{
                var model=FocusModel(root,kind);
                mesh=model.mesh;
                if(!mesh)return;
                bounds=area??model.renderer.bounds;
            }
            var cam=player.view;
            var ray=new Ray(cam.transform.position,cam.transform.forward);
            var delta=bounds.center-ray.origin;
            float depth=Vector3.Dot(delta,ray.direction);
            if(depth<=cam.nearClipPlane)return;
            float height=2*depth*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad);
            var axis=ray.GetPoint(depth);
            float center=Vector3.Distance(axis,bounds.center)/height;
            bool hit=bounds.IntersectRay(ray);
            var gap=hit?Vector3.zero:(bounds.ClosestPoint(axis)-axis)/height;
            float miss=gap.magnitude;
            bool large=kind is FocusKind.Door or FocusKind.Locker;
            float limit=large ? .21f : kind==FocusKind.RoomMark ? .065f : kind==FocusKind.Board ? .10f : .145f;
            float aimDistance=miss;
            if(miss>limit&&IsPickup(kind)){
                // Relax vertical aim only. Keep the original miss for ranking nearby items.
                var up=cam.transform.up;
                float above=Vector3.Dot(gap,up);
                if(above>0&&bounds.min.y>head.position.y+.18f)
                    aimDistance=(gap-up*(above*(1-limit/.30f))).magnitude;
                else if(above<0&&ray.direction.y<-.35f){
                    // At the pitch limit the reticle still lands well beyond the player's feet.
                    var offset=bounds.center-player.transform.position;
                    if(Mathf.Abs(offset.y)<.25f&&offset.sqrMagnitude<=1.15f*1.15f&&
                       Vector3.Dot(delta,up)>=-.5f*height)
                        aimDistance=(gap-up*above).magnitude;
                }
            }
            if(aimDistance>limit+.06f)return;
            showAim=true;
            if(aimDistance>limit)return;
            // Reserve precedence for direct hits. Keep the last selection on near ties.
            float score=(hit?0:1)+miss+center*(hit ? .12f : .035f);
            if(root==previousFocus)score-=hit ? .0008f : .006f;
            if(focus.root&&score>=focus.score)return;
            focus=new Focus{kind=kind,root=root,index=index,mesh=mesh,score=score};
        }

        BoxCollider mannequins;
        enum MannequinReaction { None, Inspected, Passed }
        MannequinReaction mannequinReaction;
        bool approachingPair;
        void ClearMannequinPassage(){
            // Walking from internal medicine toward pediatrics, the left wall is at -Z.
            foreach(Transform figure in mannequins.transform)
                figure.gameObject.SetActive(figure.name is "Severed" or "Signal");

            // Keep collision only around the two figures. The outstretched arm is gone too.
            foreach(var box in mannequins.GetComponents<BoxCollider>())
                if(box!=mannequins)box.enabled=false;
            mannequins.center=new Vector3(.04f,.97f,-1.33f);
            mannequins.size=new Vector3(.8f,1.96f,1.02f);
        }

        void CheckMannequinPass(){
            if(level!=1||!progress.childDrawing||mannequinReaction==MannequinReaction.Passed||!mannequins)return;
            // Cross the row from internal medicine toward pediatrics, even without inspecting it.
            var pos=player.transform.position;
            if(pos.z<31.8f||pos.z>=35.5f){approachingPair=false;return;}
            var row=mannequins.bounds;
            if(pos.x>=row.max.x)approachingPair=true;
            if(approachingPair&&pos.x<row.min.x)StartCoroutine(WatchMannequins(MannequinReaction.Passed));
        }

        System.Collections.IEnumerator WatchMannequins(MannequinReaction reaction){
            mannequinReaction=reaction;
            while(opening.Active)yield return null;

            var planes=new Plane[6];
            var parts=mannequins.GetComponentsInChildren<MeshRenderer>();
            var heads=new System.Collections.Generic.List<Transform>();
            foreach(Transform figure in mannequins.transform)
                if(figure.gameObject.activeInHierarchy)heads.Add(figure.Find("Head"));

            // Check the gameplay camera, not Renderer.isVisible (which includes editor cameras).
            bool turned=false;
            while(mannequinReaction==reaction&&mannequins&&level==1&&mannequins.gameObject.activeInHierarchy){
                GeometryUtility.CalculateFrustumPlanes(player.view,planes);
                bool visible=false;
                foreach(var part in parts){
                    if(!part.gameObject.activeInHierarchy||!GeometryUtility.TestPlanesAABB(planes,part.bounds))continue;
                    visible=true;
                    break;
                }
                if(!visible){
                    // Keep aiming while hidden, then freeze the pose on the first look back.
                    var eyes=player.transform.position+Vector3.up*1.5f;
                    foreach(var head in heads)head.LookAt(eyes-Vector3.up*.12f);
                    turned=true;
                }else if(turned)yield break;
                yield return null;
            }
        }

        void FindMannequins(){
            if(level!=1||!Entered||progress.childDrawing||!mannequins||!mannequins.enabled||!mannequins.gameObject.activeInHierarchy)return;
            // Use the full row, including the figures at either end.
            var from=player.transform.position+Vector3.up*1.35f;
            var area=mannequins.bounds;
            var near=area.ClosestPoint(from);
            if((near-from).sqrMagnitude>1.65f*1.65f||Vector3.Dot(player.view.transform.forward,near-from)<=0)return;
            if(Physics.Linecast(from,near,out var hit,1,QueryTriggerInteraction.Ignore)&&hit.transform!=mannequins.transform)return;
            Offer(FocusKind.Mannequins,mannequins.transform,area:area);
        }

        void FindMusicBox(){
            if(level!=1||!Entered||!musicBox||!musicBox.isActiveAndEnabled||pediatricScare<PediatricStage.Escaped)return;
            var from=player.transform.position+Vector3.up*1.4f;
            if((musicBox.transform.position-from).sqrMagnitude>1.7f*1.7f)return;
            var area=musicBox.Area;
            if(!Physics.Linecast(from,area.center,1,QueryTriggerInteraction.Ignore))
                Offer(FocusKind.MusicBox,musicBox.transform,area:area);
        }

        void ScanInteractions(){
            previousFocus=focus.root;
            focus=default;
            showAim=false;
            canOpen=canClose=false;
            nearLocker=null;
            CheckMannequinPass();
            if(CheckClinicPeek(player.transform.position)||CheckInjectionRoom(player.transform.position)||
               CheckWashrooms()||CheckSujin()||CheckMensMirror())return;
            if(BlockInput||player.Busy||EatingCheese)return;
            if(SelectNeuroItem(false))Offer(FocusKind.Neuro,neuroTarget.root,area:neuroTarget.renderer.bounds,mesh:neuroTarget.mesh);
            FindClinicBoard();
            if(TryBloodChip(false))Offer(FocusKind.Chip,floatingChip.transform);
            if(TryMapPickup(false))Offer(FocusKind.Map,MapTarget);
            FindWallet();
            FindRecoverySyringe();
            FindDressingKey();
            FindLungBooth();
            FindBloodSamples();
            FindTrialComputer();
            FindScopeBarricade();
            FindDressingBarricade();
            if(TryStaffBadge(false))Offer(FocusKind.Badge,deskBadge.transform);
            FindGuardKeys();
            FindThoracicItems();
            FindMannequins();
            FindMedicineFigures();
            FindElevator();
            FindMusicBox();
            FindClinicNote(orderNote,RecordId.RoomOrder);
            FindClinicNote(leeDraft,RecordId.LeeDraft);
            if(TryRustyExamKey(false))Offer(FocusKind.ExamKey,cartKey.transform);
            FindLabItems();
            FindMedicines();
            FindCheese();
            FindSheet(RecordId.PharmacyNote,pharmacyNote);
            FindSheet(RecordId.DutyLog,dutySheet);
            if(HasParkBadge)FindSheet(RecordId.Appeal,appealSheet);
            if(TryGuardSchedule(false))Offer(FocusKind.Schedule,roster);
            FindElectrical();
            FindClinicReaders();
            if(level==0&&Entered){
                FindVault(vault);
                FindVault(trialVault);
            }else if(level==1&&bloodVault&&!BloodEmptied)FindVault(bloodVault);
            if(TryLocker(false))Offer(FocusKind.Locker,nearLocker);
            FindDoors(false);
            if(BlockInput){focus=default;showAim=false;return;}
            FindRoomMark();
            FindSuhyeon();
            if(level==1&&watcherAwake&&internist&&internist.CanPush()){
                focus=new Focus{kind=FocusKind.Push,root=internist.transform,mesh=watcherSkin};
                showAim=true;
                canOpen=canClose=false;
            }
            if(focus.kind!=FocusKind.Locker)nearLocker=null;
            if(focus.kind==FocusKind.Door&&!canOpen)focus=default;
            if(!focus.root||Keyboard.current==null||!Down(Key.E))return;
            UseFocus();
        }

        void UseFocus(){
            switch(focus.kind){
                case FocusKind.ScopeBarricade: StartCoroutine(MoveBarricade(BarricadeAction.ClearScope));break;
                case FocusKind.DressingBarricade: StartCoroutine(MoveBarricade(BarricadeAction.ClearDressing));break;
                case FocusKind.LungBooth: StartCoroutine(LungScene(true));break;
                case FocusKind.BloodSamples: InspectBloodSamples();break;
                case FocusKind.TrialComputer: OpenTrialComputer();break;
                case FocusKind.Push: StartCoroutine(PushWatcher());break;
                case FocusKind.Suhyeon when focus.root==recoveredSuhyeon:
                    opening.Begin(player,ArrivalDialogue.Scene.SuhyeonTalk);
                    break;
                case FocusKind.Suhyeon: StartCoroutine(DecideSuhyeon());break;
                case FocusKind.RoomMark: StartCoroutine(SketchRoomMark(focus.index));break;
                case FocusKind.Board: OpenBoard();break;
                case FocusKind.Neuro: BeginChoice(neuroTarget);break;
                case FocusKind.Chip: TryBloodChip(true);break;
                case FocusKind.Pawn: InspectPawnPickup();break;
                case FocusKind.Map: TryMapPickup(true);break;
                case FocusKind.Badge: TryStaffBadge(true);break;
                case FocusKind.Syringe:
                    syringeDrop.gameObject.SetActive(false);
                    Resume(true);
                    BeginItemView(ItemView.Syringe);
                    break;
                case FocusKind.Wallet:
                    walletDrop.gameObject.SetActive(false);
                    Resume(true);
                    BeginItemView(ItemView.Wallet);
                    break;
                case FocusKind.GuardKey: TakeGuardKey(focus.index);break;
                case FocusKind.CrawlerReward:
                    if((ItemView)focus.index==ItemView.OrthoKey){
                        StartCoroutine(EscapeTreatment());
                        break;
                    }
                    focus.root.gameObject.SetActive(false);
                    Resume(true);
                    BeginItemView((ItemView)focus.index);
                    break;
                case FocusKind.PediatricKey:
                    pediatricKey.gameObject.SetActive(false);
                    Resume(true);
                    BeginItemView(ItemView.PediatricKey);
                    break;
                case FocusKind.ExamKey: TryRustyExamKey(true);break;
                case FocusKind.Lab: OpenLabItem(focus.index);break;
                case FocusKind.Medicine:
                    Resume(true);
                    BeginItemView(ItemView.Medicine,focus.mesh.GetComponent<MeshRenderer>());
                    break;
                case FocusKind.Cheese: TakeCheese();break;
                case FocusKind.Sheet:
                    player.StopLocomotion();
                    pageScroll=0;
                    openSheet=(RecordId)focus.index;
                    Resume(true);
                    break;
                case FocusKind.Schedule: TryGuardSchedule(true);break;
                case FocusKind.MusicBox: musicBox.Toggle();break;
                case FocusKind.Elevator: StartCoroutine(InspectElevator());break;
                case FocusKind.MedicineFigure: StartCoroutine(InspectMedicineFigure(focus.index));break;
                case FocusKind.Mannequins:
                    opening.Begin(player,ArrivalDialogue.Scene.Mannequins);
                    if(mannequinReaction==MannequinReaction.None)StartCoroutine(WatchMannequins(MannequinReaction.Inspected));
                    break;
                case FocusKind.Reader:
                    if(focus.root==scopePadOne)AccessClinicReader(scopeOne);
                    else if(focus.root==scopePadTwo)AccessClinicReader(scopeTwo);
                    else if(focus.root==theatrePad)AccessClinicReader(theatreDoor);
                    else OpenReaderInventory();
                    break;
                case FocusKind.GeneratorFuse: TryGeneratorFuse(true);break;
                case FocusKind.Switch: UsePowerSwitch();break;
                case FocusKind.Safe: StartCoroutine(InspectVault(focus.root));break;
                case FocusKind.Locker: StartCoroutine(Shelter(nearLocker));break;
                case FocusKind.Door: HandleDoor(lastDoor,true);break;
            }
        }

        PromptAction FocusPrompt()=>focus.kind switch{
            FocusKind.Push=>PromptAction.Push,
            FocusKind.MedicineFigure=>PromptAction.Choose,
            FocusKind.RoomMark=>PromptAction.Record,
            FocusKind.Neuro=>PromptAction.Move,
            FocusKind.Reader when focus.root==theatrePad||focus.root==scopePadOne&&!ReaderNeedsCard(scopeOne)=>PromptAction.Inspect,
            FocusKind.Reader=>PromptAction.UseItem,
            FocusKind.Door when lastDoor.StallNumber>0=>lastDoor.StallNumber%2==0?PromptAction.LookUnder:PromptAction.Inspect,
            FocusKind.Door when Chained(lastDoor)=>player.Tool==2?PromptAction.Use:PromptAction.Inspect,
            FocusKind.Door when NeedsClinicReader(lastDoor)=>ReaderNeedsCard(lastDoor)?PromptAction.UseItem:PromptAction.Inspect,
            FocusKind.GeneratorFuse when CanCutFuseLock=>PromptAction.Use,
            FocusKind.Switch when aimingFuses=>PromptAction.UseFuse,
            FocusKind.Pawn or FocusKind.Cheese=>PromptAction.Pickup,
            FocusKind.Locker=>PromptAction.Hide,
            FocusKind.LungBooth=>PromptAction.Open,
            FocusKind.Door when !Boarded(lastDoor)=>knownLock?PromptAction.Locked:canClose?PromptAction.Close:
                lastDoor==clinicEntrance&&clinicCross?PromptAction.Blocked:PromptAction.Open,
            _=>PromptAction.Inspect
        };

        readonly System.Collections.Generic.List<MeshFilter> focusParts=new();
        Transform outlinedRoot;
        void UpdateFocusOutline(){
            if(outlinedRoot!=focus.root){
                outlinedRoot=focus.root;
                focusParts.Clear();
                if(focus.kind==FocusKind.Door){
                    if(Chained(lastDoor))chains[lastDoor].loop.GetComponentsInChildren(false,focusParts);
                    else foreach(var hinge in lastDoor.hinges)
                        focusParts.Add(hinge.GetComponentInChildren<MeshFilter>());
                }else if(focus.kind==FocusKind.DressingBarricade){
                    focusParts.Add(dressingLockers.GetComponentInChildren<MeshFilter>());
                    focusParts.Add(dressingHamper.GetComponentInChildren<MeshFilter>());
                }else if(focus.kind==FocusKind.ScopeBarricade){
                    focusParts.Add(scopeCabinet.GetComponentInChildren<MeshFilter>());
                    focusParts.Add(scopeDrawers.GetComponentInChildren<MeshFilter>());
                }else if(focus.kind is FocusKind.MusicBox or FocusKind.Mannequins or FocusKind.MedicineFigure){
                    focus.root.GetComponentsInChildren(false,focusParts);
                }else if(focus.kind==FocusKind.Cheese){
                    for(int i=0;i<CheesePerPickup;i++)
                        focusParts.Add(focus.root.GetChild(i).GetComponentInChildren<MeshFilter>());
                }else if(focus.kind==FocusKind.Safe&&focus.mesh is MeshFilter safe){
                    focusParts.Add(safe);
                    focusParts.Add(focus.root.Find("Hinge/Door").GetComponent<MeshFilter>());
                }
            }
            var stencil=focus.kind==FocusKind.RoomMark?FocusModel(focus.root,focus.kind).renderer.sharedMaterial.mainTexture:null;
            UpdateSelectionOutline(focus.mesh,parts:focusParts.Count>0?focusParts:null,stencil:stencil);
        }

        void DrawWorldFocus(){
            if(BlockInput||player.Busy||EatingCheese||!showAim)return;
            if(focus.root){
                DrawSelectionOutline();
                KeyPrompt(FocusPrompt());
            }
            DrawAimDot();
        }
        void DrawAimDot(){
            var center=uiBounds.center;
            void Dot(float diameter,Color tint){
                var rect=new Rect(0,0,diameter,diameter){center=center};
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,diameter*.5f);
            }
            Dot(6,new Color(0,0,0,.65f));
            Dot(4,Color.white);
        }
    }
}

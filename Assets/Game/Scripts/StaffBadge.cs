using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        bool badgeBeforeSujin;
        public bool HasStaffBadge {get;private set;}
        bool inspectingItem;
        ItemView rotatingItem;
        GameObject deskBadge;
        MeshFilter badgeModel;
        Mesh inspectionMesh;
        Matrix4x4 inspectionPose;
        Material badgePrint,badgeViewer;
        Texture2D badgeArt,rotateIcon,ringInscription;
        RenderTexture badgeImage;
        Vector2 badgeAngles;
        bool badgeDirty;

        void PrepareStaffBadge(){
            badgeArt=Resources.Load<Texture2D>("StaffBadge/Artwork");
            rotateIcon=Resources.Load<Texture2D>("StaffBadge/Rotate");
            badgeModel=Resources.Load<GameObject>("StaffBadge/Card").GetComponentInChildren<MeshFilter>();
            badgeViewer=new Material(Resources.Load<Shader>("StaffBadge/Inspect")){mainTexture=badgeArt};
            badgePrint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            badgePrint.SetTexture("_BaseMap",localizedPrint.Read(badgeArt));
            badgePrint.SetFloat("_Smoothness",.28f);

            // Looking south from the staff side, the right-hand desk is the western one.
            var anchor=new GameObject("Staff ID 221").transform;
            anchor.SetParent(floors[0].transform,false);
            anchor.localPosition=new Vector3(-2.40f,.792f,10.29f);
            anchor.localRotation=Quaternion.Euler(90,168,0);
            deskBadge=anchor.gameObject;
            var card=Instantiate(badgeModel.gameObject,anchor,false);
            card.GetComponent<MeshRenderer>().sharedMaterial=badgePrint;
            card.layer=11;
            PickupSparkle(anchor,anchor.position);
        }
        void SetStaffBadge(bool owned){
            HasStaffBadge=owned;
            deskBadge.SetActive(!owned);
        }
        bool TryStaffBadge(bool use){
            if(!Entered||level!=0||HasStaffBadge||BlockInput||player.Busy||!deskBadge.activeInHierarchy)return false;
            var from=player.transform.position+Vector3.up*1.23f;
            var to=deskBadge.transform.position+Vector3.up*.04f;
            var delta=to-from;
            if(delta.sqrMagnitude>1.26f*1.26f||Vector3.Dot(player.view.transform.forward,delta.normalized)<.32f||
               Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))return false;
            if(use){
                deskBadge.SetActive(false);
                Resume(true);
                BeginItemView(ItemView.Badge);
            }
            return true;
        }
        void BeginItemView(ItemView kind,MeshRenderer medicine=null){
            if(!InventoryOpen)player.StopLocomotion();
            rotatingItem=kind;
            inspectingItem=true;
            badgeViewer.SetTexture("_Finish",kind==ItemView.Fuse
                ?fuseMesh.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_MetallicGlossMap")
                :Texture2D.blackTexture);
            int key=System.Array.FindIndex(guardKeys,k=>k.view==kind);
            if(kind==ItemView.Wallet){
                PrepareWalletView();
            }else if(medicine||key>=0||kind is ItemView.BloodSample or ItemView.Syringe or ItemView.DiamondRing or ItemView.EndoscopyKey or ItemView.CTKey or ItemView.DressingKey or ItemView.BloodDrawKey or ItemView.TreatmentKey or ItemView.OrthoKey or ItemView.PediatricKey or ItemView.Torch or ItemView.Crowbar or ItemView.Cutters or ItemView.EmergencyKey or ItemView.GeneratorKey or ItemView.Fuse or ItemView.RustyExamKey or ItemView.CleanExamKey or ItemView.Cheese){
                // Read the imported mesh even when unequipped. Ignore the player's hand pose.
                var part=medicine?medicine:key>=0?hangingKeys[key]:kind switch{
                    ItemView.Cheese=>Resources.Load<GameObject>("Cheese/Wedge").GetComponentInChildren<MeshRenderer>(),
                    ItemView.Syringe=>Resources.Load<GameObject>("Suhyeon/GlassSyringe").GetComponentInChildren<MeshRenderer>(),
                    ItemView.BloodSample=>Resources.Load<GameObject>("WardClutter/PonyeoSample").GetComponentInChildren<MeshRenderer>(),
                    ItemView.DiamondRing=>ringDrop.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.EndoscopyKey=>scopeDrop.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.DressingKey=>dressingDrop.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.TreatmentKey=>treatmentKeyMesh.GetComponent<MeshRenderer>(),
                    ItemView.OrthoKey=>orthoDrop.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.BloodDrawKey=>bloodDrawDrop.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.CTKey=>ctDrop.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.PediatricKey=>pediatricKey.GetComponentInChildren<MeshRenderer>(true),
                    ItemView.EmergencyKey=>keyMesh.GetComponent<MeshRenderer>(),
                    ItemView.GeneratorKey=>generatorKeyMesh.GetComponent<MeshRenderer>(),
                    ItemView.Fuse=>fuseMesh.GetComponent<MeshRenderer>(),
                    ItemView.RustyExamKey=>rustyKeyModel,
                    ItemView.CleanExamKey=>Resources.Load<GameObject>("ExamKey/Clean").GetComponentInChildren<MeshRenderer>(),
                    ItemView.Torch=>player.torchParts[0],
                    ItemView.Crowbar=>player.crowbar.GetComponentInChildren<MeshRenderer>(true),
                    _=>player.cutters.GetComponentInChildren<MeshRenderer>(true)
                };
                inspectionMesh=part.GetComponent<MeshFilter>().sharedMesh;
                badgeViewer.mainTexture=kind switch{
                    ItemView.BloodSample=>SampleArt,
                    ItemView.Syringe=>Resources.Load<Texture2D>("Suhyeon/SyringePrint"),
                    ItemView.Cheese=>Resources.Load<Texture2D>("Cheese/Gold"),
                    _=>part.sharedMaterial.GetTexture("_BaseMap")
                };
                if(kind==ItemView.Medicine){
                    inspectedPack=badgeViewer.mainTexture as Texture2D;
                    if(inspectedPack)badgeViewer.mainTexture=localizedPrint.Read(inspectedPack);
                }
                var pose=kind switch{
                    ItemView.Cheese=>Quaternion.Euler(0,0,-9)*Quaternion.Euler(-35,0,0)*Quaternion.Euler(0,208,0),
                    ItemView.Syringe=>Quaternion.AngleAxis(32,Vector3.forward)*Quaternion.Euler(0,90,0)*Quaternion.Inverse(part.transform.localRotation),
                    ItemView.BloodSample=>Quaternion.Euler(-5,0,0)*Quaternion.AngleAxis(180,Vector3.up),
                    ItemView.DiamondRing=>Quaternion.Euler(-31,-26,12),
                    ItemView.PharmacyKey or ItemView.StorageKey or ItemView.InjectionKey or
                    ItemView.EmergencyKey or ItemView.GeneratorKey or ItemView.EndoscopyKey or ItemView.CTKey or ItemView.DressingKey or ItemView.BloodDrawKey or ItemView.TreatmentKey or
                    ItemView.OrthoKey or ItemView.RustyExamKey or ItemView.CleanExamKey=>Quaternion.AngleAxis(180,Vector3.up)*Quaternion.AngleAxis(-24,Vector3.forward),
                    ItemView.Fuse=>Quaternion.AngleAxis(-24,Vector3.forward),
                    ItemView.PediatricKey=>Quaternion.Euler(0,180,0),
                    ItemView.Medicine=>Quaternion.identity,
                    ItemView.Torch=>Quaternion.AngleAxis(130,Vector3.forward)*Quaternion.AngleAxis(-24,Vector3.right),
                    _=>Quaternion.AngleAxis(-34,Vector3.forward)*Quaternion.AngleAxis(kind==ItemView.Crowbar?18:-13,Vector3.up)
                };
                // A bounding sphere keeps the entire model in frame at every drag angle.
                var bounds=inspectionMesh.bounds;
                inspectionPose=Matrix4x4.Rotate(pose*part.transform.localRotation)*
                    Matrix4x4.Scale(Vector3.one*(.069f/bounds.extents.magnitude))*Matrix4x4.Translate(-bounds.center);
            }else{
                bool chip=IsChip(kind);
                inspectionMesh=chip?chipMesh:badgeModel.sharedMesh;
                badgeViewer.mainTexture=kind switch{
                    ItemView.ParkBadge=>localizedPrint.Read(parkArt),
                    ItemView.Pawn=>pawnArt,
                    ItemView.Knight=>knightArt,
                    ItemView.Chip=>chipArt,
                    _=>localizedPrint.Read(badgeArt)
                };
                inspectionPose=chip?Matrix4x4.Scale(Vector3.one*1.82f):badgeModel.transform.localToWorldMatrix;
                if(ShowChipSymbol(kind))inspectionPose=Matrix4x4.Rotate(Quaternion.Euler(0,180,0))*inspectionPose;
            }
            badgeAngles=Vector2.zero;
            badgeDirty=true;
        }
        void CloseItemView(){
            inspectingItem=false;
            ReleaseBadgeImage();
            resumeFrame=Time.frameCount;
            if(InventoryOpen)return;
            Resume(false);
            int key=System.Array.FindIndex(guardKeys,k=>k.view==rotatingItem);
            if(key>=0){
                ReleaseDoor(guardKeys[key].door,Checkpoint.GuardKey);
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.Wallet){
                progress.ponyeoWallet=true;
                MarkProgressChanged();
                FlushProgress();
                StartCoroutine(RecallWallet());
            }else if(rotatingItem==ItemView.BloodSample){
                progress.ponyeoBloodSample=true;
                rackGlint.SetActive(false);
                MarkProgressChanged();
                FlushProgress();
                PlayItemPickup(rotatingItem);
                opening.Begin(player,ArrivalDialogue.Scene.BloodSample);
            }else if(rotatingItem==ItemView.Syringe){
                progress.emptySyringe=true;
                MarkProgressChanged();
                FlushProgress();
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.PediatricKey){
                ReleaseDoor(DoorId.Pediatrics);
                PlayItemPickup(rotatingItem);
                BeginCrawlerEncounter();
            }else if(rotatingItem==ItemView.DressingKey){
                ReleaseDoor(DoorId.DressingNorth);
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.OrthoKey){
                Unlock(DoorId.OrthoNorth);
                Unlock(DoorId.OrthoSouth);
                SaveReleasedDoors();
                FlushProgress();
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.BloodDrawKey){
                ReleaseDoor(DoorId.BloodDraw,Checkpoint.BloodDrawKey);
                PlayItemPickup(rotatingItem);
                opening.Begin(player,ArrivalDialogue.Scene.LungVictory);
            }else if(rotatingItem==ItemView.CTKey){
                ReleaseDoor(DoorId.CT);
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.EndoscopyKey){
                ReleaseDoor(DoorId.Endoscopy2Hall);
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.DiamondRing){
                RememberLoot(CrawlerLoot.Ring);
                PlayItemPickup(rotatingItem);
            }else if(rotatingItem==ItemView.Fuse){
                TakeGeneratorFuse();
            }else if(rotatingItem==ItemView.Chip){
                FinishBloodChipPickup();
            }else if(rotatingItem==ItemView.Knight){
                TakeKnight();
            }else if(rotatingItem==ItemView.Pawn){
                TakePawn();
            }else if(rotatingItem==ItemView.RustyExamKey){
                SetRustyExamKey(true);
                PlayItemPickup(rotatingItem);
                if(ReadControls){progress.rustyExamKey=1;MarkProgressChanged();}
                opening.Begin(player,ArrivalDialogue.Scene.RustyExamKey);
            }else if(rotatingItem==ItemView.Badge){
                SetStaffBadge(true);
                PlayItemPickup(rotatingItem);
                if(ReadControls){progress.staffBadge=1;MarkProgressChanged();}
                opening.Begin(player,pawnLocation!=0?ArrivalDialogue.Scene.BadgeAfterSujin:ArrivalDialogue.Scene.StaffBadge);
            }
        }
        void UpdateItemView(Keyboard keyboard){
            if(InventoryOpen&&InventoryPressed(keyboard)){
                CloseItemView();
                CloseInventory();
                return;
            }
            if(BackPressed(keyboard)){CloseItemView();return;}
            if(rotatingItem==ItemView.Wallet){
                if(walletOpen==0&&Down(Key.E))OpenWallet();
                if(walletOpen>0&&walletOpen<1){
                    AnimateWallet();
                    return;
                }
            }
            if(rotatingItem==ItemView.Cheese&&InventoryOpen&&(keyboard.eKey.wasPressedThisFrame||Down(Key.E)||Down(Key.C))){
                EatCheese();
                return;
            }
            var mouse=Mouse.current;
            if(mouse==null||!mouse.leftButton.isPressed)return;
            var delta=mouse.delta.ReadValue();
            if(delta.sqrMagnitude==0)return;
            // Half a turn per 40% of the viewport height, even while the game is paused.
            badgeAngles+=delta*(450f/Mathf.Max(Screen.height,1));
            badgeAngles.x%=360f;
            badgeAngles.y=Mathf.Clamp(badgeAngles.y,-78,78);
            badgeDirty=true;
        }
        void RenderItemView(){
            int size=Mathf.Clamp(Screen.height,rotatingItem==ItemView.Wallet?1024:512,1280);
            if(badgeImage&&(badgeImage.width!=size||!badgeImage.IsCreated()))ReleaseBadgeImage();
            if(!badgeDirty&&badgeImage)return;
            if(!badgeImage){
                badgeImage=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
                badgeImage.filterMode=FilterMode.Bilinear;
            }
            var turn=Quaternion.AngleAxis(badgeAngles.y,Vector3.right)*Quaternion.AngleAxis(-badgeAngles.x,Vector3.up);
            var model=Matrix4x4.Rotate(turn)*inspectionPose;
            if(rotatingItem==ItemView.Wallet)model=FitWallet(model);
            var view=Matrix4x4.TRS(Vector3.back,Quaternion.identity,new Vector3(1,1,-1));
            var projection=GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-.075f,.075f,-.075f,.075f,.01f,2),true);
            // Rebind after an editor reload while the inspection window is open.
            bool jewelry=rotatingItem==ItemView.DiamondRing;
            if(jewelry&&!ringInscription)ringInscription=Resources.Load<Texture2D>("WardClutter/Inscription");
            badgeViewer.SetFloat("_Jewelry",jewelry?1:0);
            badgeViewer.SetFloat("_Specimen",rotatingItem==ItemView.BloodSample?1:0);
            badgeViewer.SetFloat("_Syringe",rotatingItem==ItemView.Syringe?1:0);
            badgeViewer.SetTexture("_Inscription",jewelry?ringInscription:Texture2D.blackTexture);
            badgeViewer.SetMatrix("_ObjectToClip",projection*view*model);
            badgeViewer.SetMatrix("_Orientation",model);
            using var cmd=new CommandBuffer{name="Item inspection"};
            cmd.SetRenderTarget(badgeImage);
            cmd.ClearRenderTarget(true,true,Color.clear);
            cmd.DrawMesh(inspectionMesh,Matrix4x4.identity,badgeViewer,0,0);
            if(rotatingItem==ItemView.Wallet)DrawWalletCards(cmd,projection*view,model);
            Graphics.ExecuteCommandBuffer(cmd);
            // A glancing edge isn't enough. The marked face must turn toward the viewer.
            if(rotatingItem==ItemView.Chip&&(turn*Vector3.forward).z<-.6f)IdentifyChip();
            badgeDirty=false;
        }
        void DrawItemView(){
            if(!badgeImage)return;
            if(Event.current.type==EventType.Repaint)DrawItemPreview();
            if(rotatingItem==ItemView.Wallet&&walletOpen==0&&DrawActionButton("열기"))OpenWallet();
            if(!InventoryOpen||rotatingItem!=ItemView.Cheese)return;
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&CanEatCheese;
            if(DrawActionButton("먹기"))EatCheese();
            GUI.enabled=enabled;
        }
        void DrawItemPreview(){
            if(InventoryOpen){
                DrawMenuBackground("인벤토리");
                DrawInventoryInfo();
                GUI.DrawTexture(new Rect(126,106,534,534),badgeImage);
            }else{
                GUI.color=new Color(.006f,.013f,.022f,.85f);
                GUI.DrawTexture(uiBounds,Texture2D.whiteTexture);
                GUI.color=Color.white;
                if(rotatingItem==ItemView.Wallet)DrawWalletPreview();
                else GUI.DrawTexture(new Rect(336,56,608,608),badgeImage);
                if(rotatingItem==ItemView.BloodSample)SafeText(new Rect(370,30,540,46),"포녀의 혈액샘플",26,Color.white);
                if(rotatingItem==ItemView.Syringe)SafeText(new Rect(370,30,540,46),"빈 주사기",26,Color.white);
                if(rotatingItem==ItemView.DiamondRing)SafeText(new Rect(370,30,540,46),ringName,26,Color.white);
                if(rotatingItem==ItemView.EndoscopyKey)SafeText(new Rect(370,30,540,46),scopeKeyName,26,Color.white);
                if(rotatingItem==ItemView.DressingKey)SafeText(new Rect(370,30,540,46),dressingKeyName,26,Color.white);
                if(rotatingItem==ItemView.TreatmentKey)SafeText(new Rect(370,30,540,46),"처치실 열쇠",26,Color.white);
                if(rotatingItem==ItemView.OrthoKey)SafeText(new Rect(370,30,540,46),orthoKeyName,26,Color.white);
                if(rotatingItem==ItemView.BloodDrawKey)SafeText(new Rect(370,30,540,46),bloodDrawKeyName,26,Color.white);
                if(rotatingItem==ItemView.CTKey)SafeText(new Rect(370,30,540,46),ctKeyName,26,Color.white);
                if(rotatingItem==ItemView.PediatricKey)SafeText(new Rect(370,30,540,46),pediatricKeyName,26,Color.white);
                foreach(var key in guardKeys)
                    if(key.view==rotatingItem)SafeText(new Rect(370,30,540,46),key.label,26,Color.white);
            }
            DrawSafeExit();
            float center=InventoryOpen?393:rotatingItem==ItemView.Wallet&&walletOpen==0?1060:640;
            GUI.DrawTexture(new Rect(center-82,633,50,50),rotateIcon,ScaleMode.ScaleToFit);
            SafeText(new Rect(center-30,634,112,48),"돌려보기",23,Color.white);
        }
        void ReleaseBadgeImage(){
            if(badgeImage)RenderTexture.ReleaseTemporary(badgeImage);
            badgeImage=null;
        }
        void ReleaseStaffBadge(){
            ReleaseBadgeImage();
            if(badgeViewer)Destroy(badgeViewer);
            if(badgePrint)Destroy(badgePrint);
        }
    }
}

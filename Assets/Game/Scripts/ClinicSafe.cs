using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // One key, one lock. Opening the safe and taking the key are separate checkpoints.
        enum SafeState { Locked, Open, CarryingKey, DoorUnlocked }
        enum SafeView { None, Moving, Keypad, Contents, Letter }
        enum SafeTarget { None, Key, Note, Fuse }
        const float insideDepth=.675f,insideFov=34;
        SafeState safeState;
        SafeView safeView;
        SafeTarget safeTarget;
        Transform vault,safeHinge;
        GameObject emergencyKey,safeGlint;
        MeshFilter keyMesh,noteMesh;
        Material selectionInk;
        Material SelectionInk=>selectionInk?selectionInk:
            (selectionInk=sceneAssets.Own(new Material(Resources.Load<Shader>("ClinicSafe/SelectionOutline"))));
        RenderTexture selectionOutline;
        Component outlinedMesh;
        Matrix4x4 outlinedProjection;
        Texture2D letter;
        readonly Dictionary<string,Material> safeMaterials=new();
        string pin="";
        float wrongUntil;
        AudioClip padClick;
        Vector2 safeAim;
        bool InspectingSafe=>safeView!=SafeView.None;

        Material VaultMaterial(string slot){
            if(safeMaterials.TryGetValue(slot,out var existing))return existing;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=slot};
            var (color,metal,sheen)=slot switch{
                "EmergencyKey" or "GeneratorKeyBase"=>(Color.white,.18f,.42f),
                "Steel"=>(new Color(.77f,.8f,.79f),.62f,.48f),
                "Inner"=>(new Color(.23f,.31f,.30f),.18f,.32f),
                "Trim"=>(new Color(.33f,.4f,.38f),.25f,.47f),
                "Felt"=>(new Color(.14f,.16f,.16f),0f,.04f),
                "Enamel"=>(Color.white,.12f,.26f),
                _=>(Color.white,0f,.08f)
            };
            mat.SetColor("_BaseColor",color);
            mat.SetFloat("_Metallic",metal);
            mat.SetFloat("_Smoothness",sheen);
            if(slot is "Enamel" or "EmergencyKey" or "GeneratorKeyBase")mat.SetTexture("_BaseMap",Resources.Load<Texture2D>("ClinicSafe/"+slot));
            if(slot=="Letter")mat.SetTexture("_BaseMap",letter);
            safeMaterials.Add(slot,sceneAssets.Own(mat));
            return mat;
        }
        Transform CreateVault(Transform parent,string name,out Transform hinge){
            var body=Instantiate(Resources.Load<GameObject>("ClinicSafe/Vault"),parent,false).transform;
            body.name=name;
            foreach(var r in body.GetComponentsInChildren<MeshRenderer>()){
                var slots=r.sharedMaterials;
                for(int i=0;i<slots.Length;i++)slots[i]=VaultMaterial(slots[i].name);
                r.sharedMaterials=slots;
            }
            var box=body.gameObject.AddComponent<BoxCollider>();
            box.center=new Vector3(0,.215f,0);box.size=new Vector3(.52f,.43f,.42f);
            hinge=new GameObject("Hinge").transform;
            hinge.SetParent(body,false);
            hinge.localPosition=new Vector3(.256f,.215f,-.15f);
            body.Find("Door").SetParent(hinge,true);
            return body;
        }
        void PrepareClinicSafe(){
            letter=Resources.Load<Texture2D>("ClinicSafe/Letter");
            vault=CreateVault(floors[0].transform,"ClinicSafe",out safeHinge);
            vault.localPosition=new Vector3(-11.25f,.792f,14.27f);
            vault.localRotation=Quaternion.Euler(0,-90,0);
            // Older loaded floor layouts can still have the desk phone inside the safe.
            var box=vault.GetComponent<BoxCollider>();
            var interior=new Bounds(box.center,box.size);
            foreach(Transform item in vault.parent){
                if(item.name!="Telephone"||!interior.Contains(vault.InverseTransformPoint(item.position)))continue;
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
            emergencyKey=vault.Find("Key").gameObject;
            keyMesh=emergencyKey.GetComponent<MeshFilter>();
            // Both safes use the same pin. The keyhole sits 63 mm above the model origin.
            keyMesh.sharedMesh=Resources.Load<GameObject>("ExamKey/Blank").GetComponent<MeshFilter>().sharedMesh;
            emergencyKey.transform.localScale*=1.45f;
            emergencyKey.transform.localPosition=new Vector3(-.112f,.312f-.063f*1.45f,.055f);
            noteMesh=vault.Find("Note").GetComponent<MeshFilter>();
            safeGlint=PickupSparkle(vault,vault.TransformPoint(-.14f,.135f,-.222f));
            // Short, softly tapered key tone, shared by mouse and keyboard input.
            var samples=new float[2400];
            for(int i=0;i<samples.Length;i++){
                float t=i/(float)samples.Length;
                samples[i]=Mathf.Sin(2*Mathf.PI*48*t)*Mathf.Sin(Mathf.PI*t)*(1-t);
            }
            padClick=sceneAssets.Own(AudioClip.Create("Clinic keypad",samples.Length,1,48000,false));
            padClick.SetData(samples,0);
        }
        Transform bloodVault,bloodHinge,bloodPanel;
        GameObject bloodGlint;
        MeshFilter treatmentKeyMesh,bloodPaper;
        bool BloodEmptied=>releasedDoors.Contains(DoorId.Treatment2F)&&records.Contains(RecordId.BloodReport);
        void PrepareBloodSafe(){
            var room=southSuite.transform.Find("Blood draw");
            bloodVault=CreateVault(room,"Blood draw safe",out bloodHinge);
            // Former second tube rack, inset slightly from the cabinet seam.
            bloodVault.localPosition=new Vector3(-1.094f,.885f,9.465f);
            bloodVault.localScale=Vector3.one*.8f;
            treatmentKeyMesh=bloodVault.Find("Key").GetComponent<MeshFilter>();
            treatmentKeyMesh.sharedMesh=keyMesh.sharedMesh;
            treatmentKeyMesh.transform.localScale=keyMesh.transform.localScale;
            treatmentKeyMesh.transform.localPosition=keyMesh.transform.localPosition;
            treatmentKeyMesh.GetComponent<MeshRenderer>().sharedMaterial=Resources.Load<Material>("WardClutter/TreatmentKey");
            treatmentKeyMesh.gameObject.SetActive(!releasedDoors.Contains(DoorId.Treatment2F));
            bloodPaper=bloodVault.Find("Note").GetComponent<MeshFilter>();
            var print=new MaterialPropertyBlock();
            print.SetTexture("_BaseMap",Resources.Load<Texture2D>("WardClutter/BloodReport"));
            bloodPaper.GetComponent<MeshRenderer>().SetPropertyBlock(print);
            bloodPaper.gameObject.SetActive(!records.Contains(RecordId.BloodReport));
            bloodPanel=MountSafePanel(bloodHinge,powerTerminal,.125f,.136f);
            bloodHinge.localRotation=Quaternion.Euler(0,progress.bloodSafeOpen?-106:0,0);
            bloodGlint=PickupSparkle(bloodVault,bloodVault.TransformPoint(-.14f,.135f,-.222f),!BloodEmptied);
        }
        void TakeBloodItem(){
            if(safeTarget==SafeTarget.Key){
                ReleaseDoor(DoorId.Treatment2F);
                treatmentKeyMesh.gameObject.SetActive(false);
                PlayItemPickup(ItemView.TreatmentKey);
            }else if(safeTarget==SafeTarget.Note){
                RegisterRecord(RecordId.BloodReport);
                bloodPaper.gameObject.SetActive(false);
                PlayPickupSound();
                pageScroll=0;
                Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                safeView=SafeView.Letter;
            }else return;
            safeTarget=SafeTarget.None;
            FlushProgress();
        }
        void SwingSafe(float amount)=>safeHinge.localRotation=Quaternion.Euler(0,-106*amount,0);
        void RestoreSafe(SafeState state){
            safeState=state;
            SwingSafe(state==SafeState.Locked?0:1);
            emergencyKey.SetActive(state<SafeState.CarryingKey);
            safeGlint.SetActive(state<SafeState.CarryingKey);
        }
        void AdvanceSafe(SafeState state){
            safeState=state;
            if(state==SafeState.DoorUnlocked)knownLocks.Remove(DoorId.Emergency);
            if(!ReadControls)return;
            progress.clinicSafe=(int)state;
            SaveKnownLocks();
        }
        void FindVault(Transform target){
            var from=player.transform.position+Vector3.up*1.24f;
            var to=target.TransformPoint(0,.24f,0);
            if((to-from).sqrMagnitude>1.85f*1.85f)return;
            if(Physics.Linecast(from,to,out var hit,1,QueryTriggerInteraction.Ignore)&&!hit.transform.IsChildOf(target))return;
            Offer(FocusKind.Safe,target);
        }

        void VaultCamera(float depth,float fov,Vector2 aim){
            var cam=player.view;
            var target=inspectedVault;
            var pos=target.TransformPoint(0,.215f,-depth);
            var rot=Quaternion.LookRotation(target.TransformPoint(aim.x,.215f+aim.y,.05f)-pos);
            cam.transform.SetPositionAndRotation(pos,rot);
            cam.fieldOfView=fov;
            var lamp=player.flashlight;
            lamp.transform.SetPositionAndRotation(pos,rot);
            lamp.enabled=true;
            float distance=depth*target.lossyScale.x;
            lamp.intensity=distance*distance*1.7f;
        }
        Transform inspectedVault;
        bool inTrialSafe=>inspectedVault&&inspectedVault==trialVault;
        bool inBloodSafe=>inspectedVault&&inspectedVault==bloodVault;
        bool VaultLocked=>inBloodSafe?!progress.bloodSafeOpen:inTrialSafe?trialState==TrialState.Locked:safeState==SafeState.Locked;
        Texture2D alphaTerminal;
        Transform numberPanel,letterPanel;
        int safePressed=-1;
        float safePressUntil;

        // Fit the existing rounded, bevelled print mesh over the old keypad. Both
        // doors use their own hinge, so a restored open safe keeps its panel.
        Transform MountSafePanel(Transform hinge,Texture2D art,float x,float width){
            var panel=PlaceSheet(hinge,"Safe keypad",art,0);
            panel.localRotation=Quaternion.identity;
            panel.localPosition=new Vector3(x-.256f,-.011f,-.040f);
            float height=width*art.height/art.width;
            panel.localScale=new Vector3(width/.084f,height/.126f,10);
            return panel;
        }
        void FocusSafePanel(float u){
            var cam=player.view;
            var panel=inBloodSafe?bloodPanel:inTrialSafe?letterPanel:numberPanel;
            var target=inspectedVault;
            float scale=target.lossyScale.x;
            var screen=inTrialSafe?TrialPanel:TerminalRect(0,0,1024,1536);
            // Match the physical face to the 1280x720 input coordinates, including letterboxing.
            float visibleHeight=panel.localScale.y*.126f*Mathf.Max(720,1280/cam.aspect)/screen.height;
            float distance=visibleHeight/(2*Mathf.Tan(39*.5f*Mathf.Deg2Rad));
            var eye=panel.position-panel.forward*(distance+.012f);
            eye+=panel.right*((640-screen.center.x)*panel.localScale.x*.084f/screen.width);
            eye=panel.position+(eye-panel.position)*scale;
            var pos=Vector3.Lerp(target.TransformPoint(0,.215f,-.84f),eye,u);
            cam.transform.SetPositionAndRotation(pos,target.rotation);
            player.flashlight.transform.SetPositionAndRotation(pos,target.rotation);
            player.flashlight.intensity=Mathf.Lerp(.84f*.84f,distance*distance,u)*1.7f*scale*scale;
        }
        IEnumerator InspectVault(Transform target){
            inspectedVault=target;
            bool takingLastFuse=inTrialSafe&&generatorFuseTaken&&!TrialFuseTaken;
            var glint=inBloodSafe?bloodGlint:inTrialSafe?trialGlint:safeGlint;
            var hinge=inBloodSafe?bloodHinge:inTrialSafe?trialHinge:safeHinge;
            InSequence=true;safeView=SafeView.Moving;glint.SetActive(false);
            player.UpdateGait(0,false);player.ShowEquipment(false);player.SetPlayerVisible(false);
            var cam=player.view;
            var lamp=player.flashlight;
            float fov=cam.fieldOfView,beam=lamp.intensity,cone=lamp.spotAngle,inner=lamp.innerSpotAngle;
            lamp.spotAngle=80;lamp.innerSpotAngle=50;
            pin="";wrongUntil=0;safeAim=Vector2.zero;
            safeTarget=SafeTarget.None;
            try{
                for(float t=0;t<.32f;t+=Time.deltaTime){
                    float u=Mathf.SmoothStep(0,1,t/.32f);
                    VaultCamera(Mathf.Lerp(1.13f,.84f,u),Mathf.Lerp(48,39,u),Vector2.zero);
                    yield return null;
                }
                VaultCamera(.84f,39,Vector2.zero);
                if(inTrialSafe)RegisterRecord(RecordId.MedicineMemo);
                if(VaultLocked){
                    for(float t=0;t<.26f;t+=Time.deltaTime){
                        FocusSafePanel(Mathf.SmoothStep(0,1,t/.26f));
                        yield return null;
                    }
                    FocusSafePanel(1);
                    safePressed=-1;
                    safeView=SafeView.Keypad;
                    while(VaultLocked){
                        yield return null;
                        if(paused||Time.frameCount==resumeFrame||Keyboard.current==null)continue;
                        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                        if(BackPressed(Keyboard.current))yield break;
                        var keyboard=Keyboard.current;
                        PressSafeKey(inTrialSafe?ReadTrialKey(keyboard):ReadPadKey(keyboard,PowerButton));
                    }
                    Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
                    yield return new WaitForSeconds(.22f);
                    safeView=SafeView.Moving;
                    for(float t=0;t<.24f;t+=Time.deltaTime){
                        FocusSafePanel(Mathf.SmoothStep(1,0,t/.24f));
                        yield return null;
                    }
                    VaultCamera(.84f,39,Vector2.zero);
                    cues.PlayOneShot(Resources.Load<AudioClip>("Doors/LockerOpen"),.68f);
                    for(float t=0;t<.78f;t+=Time.deltaTime){
                        hinge.localRotation=Quaternion.Euler(0,-106*Mathf.SmoothStep(0,1,t/.78f),0);
                        yield return null;
                    }
                    hinge.localRotation=Quaternion.Euler(0,-106,0);
                }
                for(float t=0;t<.26f;t+=Time.deltaTime){
                    float u=Mathf.SmoothStep(0,1,t/.26f);
                    VaultCamera(Mathf.Lerp(.84f,insideDepth,u),Mathf.Lerp(39,insideFov,u),Vector2.zero);
                    yield return null;
                }
                safeView=SafeView.Contents;
                VaultCamera(insideDepth,insideFov,safeAim);
                while(true){
                    yield return null;
                    if(paused||Time.frameCount==resumeFrame||Keyboard.current==null)continue;
                    bool back=BackPressed(Keyboard.current);
                    bool use=Keyboard.current.eKey.wasPressedThisFrame||Down(Key.E);
                    if(safeView==SafeView.Letter){
                        if(back||use){
                            safeView=SafeView.Contents;
                            Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
                        }else if(inBloodSafe)ScrollReadingPage(Keyboard.current);
                        else if(GameText.Language!=0)ScrollText(Keyboard.current,readingLimit);
                        else if(inTrialSafe)ScrollReadingPage(Keyboard.current,trialReport);
                        continue;
                    }
                    if(back){
                        if(inBloodSafe)yield break;
                        if(inTrialSafe)CollectTrialReport();
                        else RegisterRecord(RecordId.Letter);
                        if(takingLastFuse&&TrialFuseTaken)opening.Begin(player,ArrivalDialogue.Scene.BothFuses);
                        yield break;
                    }
                    AimInsideSafe();
                    if(!use)continue;
                    if(inBloodSafe)TakeBloodItem();
                    else if(inTrialSafe)TakeTrialItem();
                    else if(safeTarget==SafeTarget.Note){
                        pageScroll=0;safeView=SafeView.Letter;
                        RegisterRecord(RecordId.Letter);
                    }
                    else if(safeTarget==SafeTarget.Key){
                        AdvanceSafe(SafeState.CarryingKey);
                        PlayItemPickup(ItemView.EmergencyKey);
                        emergencyKey.SetActive(false);
                        safeTarget=SafeTarget.None;
                    }
                }
            }finally{
                safeView=SafeView.None;
                safeTarget=SafeTarget.None;
                ReleaseSelectionOutline();
                glint.SetActive(inBloodSafe?!BloodEmptied:inTrialSafe?!TrialEmptied:safeState<SafeState.CarryingKey);
                inspectedVault=null;
                Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
                cam.fieldOfView=fov;
                lamp.intensity=beam;lamp.spotAngle=cone;lamp.innerSpotAngle=inner;lamp.enabled=player.lightOn;
                player.SetPlayerVisible(true);player.ShowEquipment(true);player.PlaceCamera(1);
                resumeFrame=Time.frameCount;InSequence=false;
            }
        }
        void AimInsideSafe(){
            var axes=new Vector2((Held(Key.D)?1:0)-(Held(Key.A)?1:0),(Held(Key.W)?1:0)-(Held(Key.S)?1:0));
            safeAim+=axes*(Time.deltaTime*.32f);
            if(Mouse.current!=null)safeAim+=Mouse.current.delta.ReadValue()*(.00064f*Sensitivity);
            safeAim.x=Mathf.Clamp(safeAim.x,-.195f,.195f);
            safeAim.y=Mathf.Clamp(safeAim.y,-.14f,.14f);
            VaultCamera(insideDepth,insideFov,safeAim);
            // Head, blade and teeth of the shared key, clear of the adjacent fuse.
            bool onKey=new Rect(-.161f,.032f,.098f,.086f).Contains(safeAim)||
                new Rect(-.128f,-.106f,.032f,.146f).Contains(safeAim)||
                new Rect(-.145f,-.094f,.034f,.044f).Contains(safeAim);
            bool keyPresent=inBloodSafe?treatmentKeyMesh.gameObject.activeSelf:inTrialSafe?generatorKeyMesh.gameObject.activeSelf:emergencyKey.activeSelf;
            bool notePresent=inBloodSafe?bloodPaper.gameObject.activeSelf:!inTrialSafe||trialPaper.gameObject.activeSelf;
            safeTarget=keyPresent&&onKey?SafeTarget.Key:
                inTrialSafe&&fuseMesh.gameObject.activeInHierarchy&&new Rect(-.082f,-.152f,.059f,.211f).Contains(safeAim)?SafeTarget.Fuse:
                notePresent&&new Rect(-.019f,-.169f,.196f,.248f).Contains(safeAim)?SafeTarget.Note:SafeTarget.None;
        }

        void ReleaseSelectionOutline(){
            if(selectionOutline)RenderTexture.ReleaseTemporary(selectionOutline);
            selectionOutline=null;
            outlinedMesh=null;
        }
        MeshFilter SafeSelection=>safeView!=SafeView.Contents?null:safeTarget switch{
            SafeTarget.Key=>inBloodSafe?treatmentKeyMesh:inTrialSafe?generatorKeyMesh:keyMesh,
            SafeTarget.Note=>inBloodSafe?bloodPaper:inTrialSafe?trialPaper:noteMesh,
            SafeTarget.Fuse=>fuseMesh,
            _=>null
        };
        [System.NonSerialized] SkinnedMeshRenderer[] outlineOccluders;
        // Use the finished player pose from the gameplay camera, never the dressing mirror pass.
        void RenderRoomOutline(ScriptableRenderContext context,Camera camera){
            if(!InFlashback||!exploring||paused||room==null||!roomSelection||camera!=player.view)return;
            UpdateSelectionOutline(roomSelection,roomSelection==room.Computer?room.ComputerMask:default);
        }
        void DrawSelectionOutline(){
            if(Event.current.type!=EventType.Repaint)return;
            if(InFlashback){
                if(!roomSelection||outlinedMesh!=roomSelection)return;
            }else if(InspectingSafe)UpdateSelectionOutline(SafeSelection);
            else if(ViewingBoard)UpdateSelectionOutline(hoveredPaper);
            else UpdateFocusOutline();
            if(selectionOutline&&outlinedMesh)GUI.DrawTexture(uiBounds,selectionOutline);
        }
        // The safe and bedroom share one silhouette, keyed by the actual selected object.
        MaterialPropertyBlock outlinePart;
        void UpdateSelectionOutline(Component target,Matrix4x4 computerMask=default,List<MeshFilter> parts=null,Texture stencil=null){
            var skin=target as SkinnedMeshRenderer;
            var filter=target as MeshFilter;
            var mesh=skin?skin.sharedMesh:filter?filter.sharedMesh:null;
            if(!mesh||!target.gameObject.activeInHierarchy){
                ReleaseSelectionOutline();
                return;
            }
            var cam=player.view;
            // A skinned mesh can be rendered relative to its moving root bone.
            var projection=GL.GetGPUProjectionMatrix(cam.projectionMatrix,true)*
                cam.worldToCameraMatrix*(skin&&skin.rootBone?skin.rootBone:target.transform).localToWorldMatrix;
            // Bound the cost on high-resolution displays. Reuse the silhouette while the view is still.
            int h=Mathf.Min(1080,Screen.height);
            int w=Mathf.RoundToInt(h*cam.aspect);
            if(w<1||h<1){ReleaseSelectionOutline();return;}
            if(selectionOutline&&(selectionOutline.width!=w||selectionOutline.height!=h||!selectionOutline.IsCreated()))ReleaseSelectionOutline();
            bool maskPlayer=!ViewingBoard&&!InspectingSafe&&player.visual;
            if(!maskPlayer&&!skin&&parts==null&&selectionOutline&&outlinedMesh==target&&outlinedProjection==projection)return;
            var outlineInk=SelectionInk;
            if(!selectionOutline)selectionOutline=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            selectionOutline.filterMode=FilterMode.Bilinear;
            var mask=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear,4);
            mask.wrapMode=TextureWrapMode.Clamp;
            mask.filterMode=FilterMode.Bilinear;
            using(var cmd=new CommandBuffer{name="Item selection outline"}){
                outlineInk.SetMatrix("_ObjectToClip",projection);
                outlineInk.SetMatrix("_ObjectToDesk",computerMask);
                cmd.SetRenderTarget(mask);
                cmd.ClearRenderTarget(false,true,Color.clear);
                if(stencil){
                    outlineInk.SetTexture("_MarkTex",stencil);
                    cmd.DrawMesh(mesh,Matrix4x4.identity,outlineInk,0,3);
                }else if(parts!=null){
                    outlinePart??=new MaterialPropertyBlock();
                    var vp=GL.GetGPUProjectionMatrix(cam.projectionMatrix,true)*cam.worldToCameraMatrix;
                    foreach(var part in parts){
                        if(!part||!part.gameObject.activeInHierarchy||!part.sharedMesh)continue;
                        outlinePart.SetMatrix("_ObjectToClip",vp*part.transform.localToWorldMatrix);
                        for(int i=0;i<part.sharedMesh.subMeshCount;i++)
                            cmd.DrawMesh(part.sharedMesh,Matrix4x4.identity,outlineInk,i,0,outlinePart);
                    }
                }else for(int i=0;i<mesh.subMeshCount;i++){
                    // Draw the current animated silhouette, including Mochi's blend shapes.
                    if(skin)cmd.DrawRenderer(skin,outlineInk,i,0);
                    else cmd.DrawMesh(mesh,Matrix4x4.identity,outlineInk,i,0);
                }
                cmd.Blit(mask,selectionOutline,outlineInk,1);
                if(maskPlayer){
                    if(outlineOccluders==null||outlineOccluders.Length==0||!outlineOccluders[0])
                        outlineOccluders=player.visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    outlineInk.SetMatrix("_WorldToClip",GL.GetGPUProjectionMatrix(cam.projectionMatrix,true)*cam.worldToCameraMatrix);
                    cmd.SetRenderTarget(selectionOutline);
                    foreach(var piece in outlineOccluders){
                        if(!piece||!piece.enabled||piece.forceRenderingOff||!piece.gameObject.activeInHierarchy||!piece.sharedMesh||
                           (cam.cullingMask&(1<<piece.gameObject.layer))==0)continue;
                        for(int i=0;i<piece.sharedMesh.subMeshCount;i++)cmd.DrawRenderer(piece,outlineInk,i,2);
                    }
                }
                Graphics.ExecuteCommandBuffer(cmd);
            }
            RenderTexture.ReleaseTemporary(mask);
            outlinedProjection=projection;
            outlinedMesh=target;
        }

        const string padKeys="123456789C0←";
        static readonly Key[] numberKeys={Key.Digit0,Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6,Key.Digit7,Key.Digit8,Key.Digit9};
        static Vector2 PadPointer(){
            if(Mouse.current==null)return Vector2.zero;
            var p=Mouse.current.position.ReadValue();
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            return new Vector2(640,360)+new Vector2(p.x-Screen.width*.5f,Screen.height*.5f-p.y)/scale;
        }
        static char ReadPadKey(Keyboard k,System.Func<int,Rect> rect){
            char button=' ';
            if(k.backspaceKey.wasPressedThisFrame)button='←';
            if(k.deleteKey.wasPressedThisFrame)button='C';
            for(int i=0;i<10;i++)
                if(k[numberKeys[i]].wasPressedThisFrame||k[Key.Numpad0+i].wasPressedThisFrame)button=(char)('0'+i);
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)
                for(int i=0;i<padKeys.Length;i++)if(rect(i).Contains(PadPointer()))button=padKeys[i];
            return button;
        }
        void PressSafeKey(char button){
            if(button==' ')return;
            safePressed=(inTrialSafe?trialKeys:padKeys).IndexOf(button);
            safePressUntil=Time.unscaledTime+.115f;
            cues.PlayOneShot(padClick,.20f);
            wrongUntil=0;
            if(button=='\u007f'||(!inTrialSafe&&button=='C')){pin="";return;}
            if(button=='←'){if(pin.Length>0)pin=pin[..^1];return;}
            pin+=button;
            string code=inBloodSafe?BloodCode:inTrialSafe?trialCode:"7131";
            if(pin.Length!=code.Length)return;
            if(pin!=code){
                pin="";wrongUntil=Time.time+1.2f;
                cues.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerReject"),.18f);
            }else if(inBloodSafe){
                progress.bloodSafeOpen=true;
                MarkProgressChanged();
                FlushProgress();
            }else if(inTrialSafe)AdvanceTrialSafe(TrialState.Open);
            else AdvanceSafe(SafeState.Open);
        }
        static void SafeRect(Rect rect,Color tint)=>HospitalHud.Fill(rect,tint);
        void SafeText(Rect rect,string message,int size,Color ink){
            int old=style.fontSize;style.fontSize=size;
            GUI.color=ink;HospitalHud.Label(rect,message,style);GUI.color=Color.white;
            style.fontSize=old;
        }
        void DrawEscapeKey(Rect key)=>DrawKeycap(key,"ESC");
        void DrawKeycap(Rect key,string label,int fontSize=19,float opacity=1){
            // A hollow rim keeps the white backing from flashing through during a fade.
            GUI.DrawTexture(key,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,1,1,opacity),opacity<1?2:0,6);
            GUI.DrawTexture(new Rect(key.x+2,key.y+2,key.width-4,key.height-4),Texture2D.whiteTexture,
                ScaleMode.StretchToFill,true,0,new Color(.08f,.09f,.1f,opacity),0,4);
            SafeText(key,label,fontSize,Color.white);
        }
        Rect DrawSafeExit(string alternate=null,string label="나가기"){
            if(label=="나가기")label=GameText.Get("ui.exit");
            else if(label=="닫기")label=GameText.Get("ui.close");
            float extra=0;
            if(alternate!=null){
                int old=style.fontSize;style.fontSize=19;
                extra=Mathf.Max(36,Mathf.Ceil(style.CalcSize(new GUIContent(alternate)).x)+14)+26;
                style.fontSize=old;
            }
            float more=GameText.Language==0?0:40;
            var panel=new Rect(uiBounds.xMax-190-extra-more,uiBounds.yMin+22,166+extra+more,54);
            GUI.DrawTexture(panel,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.018f,.024f,.03f,.88f),0,8);
            var key=new Rect(panel.x+10+extra,panel.y+9,60,36);
            if(alternate!=null){
                DrawKeycap(new Rect(panel.x+10,key.y,extra-26,36),alternate);
                SafeText(new Rect(key.x-26,key.y,26,36),"/",19,Color.white);
            }
            DrawEscapeKey(key);
            SafeText(new Rect(key.xMax+4,panel.y,84+more,54),label,23,Color.white);
            if(scopeView==ScopeView.Pin&&InventoryOpen&&GUI.Button(panel,GUIContent.none,GUIStyle.none)){
                if(openSheet.HasValue)CloseSheet();
                else if(labView==LabView.Sheet)CloseLabView();
                else if(recordLetterOpen)recordLetterOpen=false;
                else CloseInventory();
            }
            return panel;
        }
        void DrawLetter(){
            SafeRect(uiBounds,new Color(.006f,.009f,.008f,.86f));
            if(inBloodSafe){DrawReadingPage();DrawSafeExit();return;}
            if(DrawTranslatedRecord(inTrialSafe?RecordId.TrialReport:RecordId.Letter)){DrawSafeExit();return;}
            if(inTrialSafe)DrawReadingPage(trialReport);
            else GUI.DrawTexture(new Rect(350,20,580,680),letter,ScaleMode.ScaleToFit);
            DrawSafeExit();
        }
        void DrawSafe(){
            if(safeView==SafeView.Moving)return;
            if(safeView==SafeView.Letter){DrawLetter();return;}
            if(safeView==SafeView.Keypad){
                SafeRect(uiBounds,new Color(.006f,.01f,.014f,.64f));
                DrawSafeExit();
                if(inTrialSafe)DrawTrialPad();
                else DrawNumberPad(pin,Time.time<wrongUntil,safePressed,safePressUntil);
                return;
            }
            DrawSelectionOutline();
            DrawSafeExit();
            bool focus=safeTarget!=SafeTarget.None;
            DrawAimDot();
            DrawAcquisition();
            if(focus)KeyPrompt(PromptAction.Inspect);
        }
    }
}

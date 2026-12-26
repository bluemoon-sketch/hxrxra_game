using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum TrialState { Locked, Open, FuseTaken }
        TrialState trialState;
        Transform trialVault,trialHinge,spareFuse;
        MeshFilter generatorKeyMesh,trialPaper,fuseMesh;
        Texture2D trialReport,medicineMemo;
        GameObject trialGlint;
        bool TrialFuseTaken=>trialState==TrialState.FuseTaken;
        bool TrialEmptied=>TrialFuseTaken&&releasedDoors.Contains(DoorId.Generator)&&records.Contains(RecordId.TrialReport);

        void PrepareTrialSafe(){
            // Reuse the clinic hardware, with its own door, contents and save state.
            trialVault=Instantiate(vault,vault.parent,false);
            trialVault.name="Electrical safe";
            trialVault.localPosition=new Vector3(4.82f,1.112f,36.18f);
            trialHinge=trialVault.Find("Hinge");
            // Mount after cloning: each door gets exactly one matching face.
            powerTerminal=Resources.Load<Texture2D>("Doors/PowerTerminal");
            alphaTerminal=Resources.Load<Texture2D>("ClinicSafe/AlphaTerminal");
            numberPanel=MountSafePanel(safeHinge,powerTerminal,.125f,.136f);
            letterPanel=MountSafePanel(trialHinge,alphaTerminal,.077f,.252f);
            // The slip stays on the right wall of the housing as the door swings out.
            medicineMemo=Resources.Load<Texture2D>("ClinicSafe/MedicineMemo");
            var memo=PlaceSheet(trialVault,"Medicine memo",localizedPrint.Read(medicineMemo),0);
            memoPrint=memo.GetComponentInChildren<MeshRenderer>(true);
            memo.localPosition=new Vector3(.261f,.237f,.016f);
            memo.localRotation=Quaternion.Euler(0,-90,-3);
            memo.localScale=new Vector3(2,2,.17f);
            trialGlint=trialVault.Find(safeGlint.name).gameObject;
            generatorKeyMesh=trialVault.Find("Key").GetComponent<MeshFilter>();
            generatorKeyMesh.GetComponent<MeshRenderer>().sharedMaterial=VaultMaterial("GeneratorKeyBase");
            trialPaper=trialVault.Find("Note").GetComponent<MeshFilter>();
            trialReport=Resources.Load<Texture2D>("Doors/TrialReport");
            var print=new MaterialPropertyBlock();
            print.SetTexture("_BaseMap",trialReport);
            trialPaper.GetComponent<MeshRenderer>().SetPropertyBlock(print);
            spareFuse=Instantiate(floors[0].transform.Find("Cartridge"),trialVault,false);
            spareFuse.localPosition=new Vector3(-.052f,.056f,-.016f);
            fuseMesh=spareFuse.GetComponentInChildren<MeshFilter>();
        }

        void RestoreTrialSafe(TrialState state){
            trialState=state;
            trialHinge.localRotation=Quaternion.Euler(0,state==TrialState.Locked?0:-106,0);
            generatorKeyMesh.gameObject.SetActive(!releasedDoors.Contains(DoorId.Generator));
            spareFuse.gameObject.SetActive(!TrialFuseTaken);
            trialPaper.gameObject.SetActive(!records.Contains(RecordId.TrialReport));
            trialGlint.SetActive(!TrialEmptied);
        }
        void AdvanceTrialSafe(TrialState state){
            if(state==TrialState.FuseTaken&&!TrialFuseTaken)fuseCount++;
            trialState=state;
            if(!ReadControls)return;
            progress.trialSafe=(int)state;
            SaveFuses();
            MarkProgressChanged();
        }
        void CollectTrialReport(){
            RegisterRecord(RecordId.TrialReport);
            trialPaper.gameObject.SetActive(false);
        }
        void TakeTrialItem(){
            switch(safeTarget){
                case SafeTarget.Key:
                    ReleaseDoor(DoorId.Generator);
                    generatorKeyMesh.gameObject.SetActive(false);
                    PlayItemPickup(ItemView.GeneratorKey);
                    break;
                case SafeTarget.Fuse:
                    AdvanceTrialSafe(TrialState.FuseTaken);
                    spareFuse.gameObject.SetActive(false);
                    PlayItemPickup(ItemView.Fuse);
                    break;
                case SafeTarget.Note:
                    CollectTrialReport();
                    PlayPickupSound();
                    pageScroll=0;
                    Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                    safeView=SafeView.Letter;
                    break;
                default:return;
            }
            safeTarget=SafeTarget.None;
        }

        const string trialCode="TRIAL",trialKeys="QWERTYUIOPASDFGHJKLZXCVBNM←";
        // Keycap bounds measured on the 1683 x 935 plate. The last row has wider keys.
        const float memoWidth=248,memoGap=40;
        static readonly Rect TrialPanel=new(640-1683*.25f-(memoWidth+memoGap)*.5f,360-935*.25f,1683*.5f,935*.5f);
        static Rect TrialButton(int i){
            var panel=TrialPanel;
            Rect Keycap(float x,float y,float w,float h)=>new(panel.x+x*.5f,panel.y+y*.5f,w*.5f,h*.5f);
            if(i<10)return Keycap(79+i*154.5f,370,141,137);
            if(i<19)return Keycap(147+(i-10)*156.5f,525,143,135);
            if(i<26)return Keycap(111+(i-19)*170,678,156,140);
            return Keycap(1306,678,264,140);
        }
        static char ReadTrialKey(Keyboard k){
            if(k.deleteKey.wasPressedThisFrame)return '\u007f';
            if(k.backspaceKey.wasPressedThisFrame)return '←';
            for(int i=0;i<26;i++)if(k[Key.A+i].wasPressedThisFrame)return (char)('A'+i);
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame){
                var cursor=PadPointer();
                for(int i=0;i<trialKeys.Length;i++)if(TrialButton(i).Contains(cursor))return trialKeys[i];
            }
            return ' ';
        }
        [System.NonSerialized] GUIStyle trialDisplay;
        void DrawTrialPad(){
            var panel=TrialPanel;
            DrawPadMemo(localizedPrint.Read(medicineMemo),panel.xMax+memoGap,panel.center.y,3);
            GUI.DrawTexture(panel,alphaTerminal);
            var lcd=new Rect(panel.x+43,panel.y+51,panel.width-86,102);
            if(Time.time<wrongUntil)SafeText(lcd,GameText.Get("safe.invalid"),24,new Color(1,.43f,.32f));
            else{
                trialDisplay??=new GUIStyle(style){font=GameFonts.Current,
                    fontSize=46,fontStyle=FontStyle.Bold,padding=new RectOffset(),wordWrap=false};
                var green=new Color(.56f,1,.76f);
                var prefix=new Rect(lcd.center.x-236,lcd.y+4,108,86);
                OptionText(prefix,"M-",trialDisplay,new Color(.43f,.78f,.6f));
                for(int i=0;i<trialCode.Length;i++){
                    var cell=new Rect(lcd.center.x-126+i*72,prefix.y,54,prefix.height);
                    if(i<pin.Length)OptionText(cell,pin[i].ToString(),trialDisplay,green);
                    var line=new Rect(cell.x,cell.yMax-7,cell.width,3);
                    SafeRect(line,i==pin.Length?green:new Color(.31f,.62f,.47f,.65f));
                }
            }
            DrawTerminalKeys(panel,alphaTerminal,trialKeys.Length,TrialButton,safePressed,safePressUntil);
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string trialSave=checkpoint+".trialSafe";
        enum TrialState { Locked, Open, FuseTaken }
        TrialState trialState;
        Transform trialVault,trialHinge,spareFuse;
        MeshFilter generatorKeyMesh,trialPaper,fuseMesh;
        Texture2D trialReport,medicineMemo;
        GameObject trialGlint;
        bool TrialFuseTaken=>trialState==TrialState.FuseTaken;
        bool TrialEmptied=>TrialFuseTaken&&(releasedDoors&DoorLock.Generator)!=0&&records.Contains(RecordId.TrialReport);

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
            var memo=PlaceSheet(trialVault,"Medicine memo",medicineMemo,0);
            memo.localPosition=new Vector3(.261f,.237f,.016f);
            memo.localRotation=Quaternion.Euler(0,-90,-3);
            memo.localScale=new Vector3(2,2,.17f);
            trialGlint=trialVault.Find(safeGlint.name).gameObject;
            generatorKeyMesh=trialVault.Find("Key").GetComponent<MeshFilter>();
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
            generatorKeyMesh.gameObject.SetActive((releasedDoors&DoorLock.Generator)==0);
            spareFuse.gameObject.SetActive(!TrialFuseTaken);
            trialPaper.gameObject.SetActive(!records.Contains(RecordId.TrialReport));
            trialGlint.SetActive(!TrialEmptied);
        }
        void AdvanceTrialSafe(TrialState state){
            if(state==TrialState.FuseTaken&&!TrialFuseTaken)fuseCount++;
            trialState=state;
            if(!ReadControls)return;
            PlayerPrefs.SetInt(trialSave,(int)state);
            SaveFuses();
            PlayerPrefs.Save();
        }
        void TakeTrialItem(){
            switch(safeTarget){
                case SafeTarget.Key:
                    ReleaseDoor(DoorLock.Generator);
                    generatorKeyMesh.gameObject.SetActive(false);
                    safeNotice="비상발전기실 열쇠를 획득했다.";
                    break;
                case SafeTarget.Fuse:
                    AdvanceTrialSafe(TrialState.FuseTaken);
                    spareFuse.gameObject.SetActive(false);
                    safeNotice="퓨즈를 획득했다.";
                    break;
                case SafeTarget.Note:
                    RegisterRecord(RecordId.TrialReport);
                    trialPaper.gameObject.SetActive(false);
                    pageScroll=0;
                    Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                    safeView=SafeView.Letter;
                    break;
                default:return;
            }
            safeTarget=SafeTarget.None;
            PlayItemPickup();
            keyNoticeUntil=safeView==SafeView.Letter?0:Time.time+2;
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
            var note=new Rect(panel.xMax+memoGap,panel.center.y-memoWidth*.75f,memoWidth,memoWidth*1.5f);
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(3,note.center);
            SafeRect(new Rect(note.x+4,note.y+7,note.width,note.height),new Color(0,0,0,.45f));
            GUI.DrawTexture(note,medicineMemo);
            GUI.matrix=matrix;
            GUI.DrawTexture(panel,alphaTerminal);
            var lcd=new Rect(panel.x+43,panel.y+51,panel.width-86,102);
            if(Time.time<wrongUntil)SafeText(lcd,"비밀번호 오류",24,new Color(1,.43f,.32f));
            else{
                trialDisplay??=new GUIStyle(style){font=Resources.Load<Font>("Pretendard-Medium"),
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

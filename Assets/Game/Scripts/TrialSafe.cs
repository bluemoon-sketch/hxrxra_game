using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string trialSave=checkpoint+".trialSafe";
        enum TrialState { Locked, Open, FuseTaken }
        TrialState trialState;
        Transform trialVault,trialHinge,spareFuse;
        MeshFilter generatorKeyMesh,trialPaper,fuseMesh;
        Texture2D trialReport;
        GameObject trialGlint;
        bool HasSpareFuse=>trialState==TrialState.FuseTaken;
        bool TrialEmptied=>HasSpareFuse&&(releasedDoors&DoorLock.Generator)!=0&&records.Contains(RecordId.TrialReport);

        void PrepareTrialSafe(){
            // Reuse the clinic hardware, with its own door, contents and save state.
            trialVault=Instantiate(vault,vault.parent,false);
            trialVault.name="Electrical safe";
            trialVault.localPosition=new Vector3(4.82f,1.112f,36.18f);
            trialHinge=trialVault.Find("Hinge");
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
            spareFuse.gameObject.SetActive(!HasSpareFuse);
            trialPaper.gameObject.SetActive(!records.Contains(RecordId.TrialReport));
            trialGlint.SetActive(!TrialEmptied);
        }
        void AdvanceTrialSafe(TrialState state){
            trialState=state;
            if(!ReadControls)return;
            PlayerPrefs.SetInt(trialSave,(int)state);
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
                    safeView=SafeView.Letter;
                    break;
                default:return;
            }
            safeTarget=SafeTarget.None;
            PlayItemPickup();
            keyNoticeUntil=safeView==SafeView.Letter?0:Time.time+2;
        }

        const string trialCode="TRIAL",trialKeys="QWERTYUIOPASDFGHJKLZXCVBNM";
        static Rect TrialButton(int i){
            int row=i<10?0:i<19?1:2;
            int col=i-(row==0?0:row==1?10:19);
            return new Rect(520+col*57+(row==1?28:0),347+row*61,i==26?165:52,54);
        }
        void ReadTrialCode(Keyboard k){
            char button=' ';
            if(k.backspaceKey.wasPressedThisFrame)button='←';
            if(k.deleteKey.wasPressedThisFrame){pin="";wrongUntil=0;return;}
            for(int i=0;i<26;i++)if(k[Key.A+i].wasPressedThisFrame)button=(char)('A'+i);
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame){
                var cursor=PadPointer();
                for(int i=0;i<=26;i++)if(TrialButton(i).Contains(cursor))button=i==26?'←':trialKeys[i];
            }
            if(button==' ')return;
            cues.PlayOneShot(padClick,.2f);
            wrongUntil=0;
            if(button=='←'){if(pin.Length>0)pin=pin[..^1];return;}
            pin+=button;
            if(pin.Length<trialCode.Length)return;
            if(pin==trialCode)AdvanceTrialSafe(TrialState.Open);
            else{
                pin="";wrongUntil=Time.time+1.2f;
                cues.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerReject"),.18f);
            }
        }
        void DrawTrialPad(){
            var ink=new Color(.065f,.092f,.096f);
            var metal=new Color(.43f,.46f,.42f);
            var light=new Color(.76f,.91f,.84f);
            SafeRect(new Rect(491,194,624,362),metal);
            SafeRect(new Rect(494,197,618,356),ink);
            SafeRect(new Rect(520,221,565,97),new Color(.018f,.04f,.037f));
            if(Time.time<wrongUntil)SafeText(new Rect(520,221,565,97),"비밀번호 오류",24,new Color(1,.46f,.3f));
            else{
                SafeText(new Rect(572,230,110,76),"M_",38,new Color(.45f,.66f,.59f));
                for(int i=0;i<trialCode.Length;i++){
                    var cell=new Rect(692+66*i,230,55,76);
                    if(i<pin.Length)SafeText(cell,pin[i].ToString(),40,light);
                    SafeRect(new Rect(cell.x,cell.yMax-7,55,3),i==pin.Length?light:metal);
                }
            }
            var cursor=PadPointer();
            for(int i=0;i<=26;i++){
                var key=TrialButton(i);
                SafeRect(key,Color.black);
                key.height-=4;
                SafeRect(key,key.Contains(cursor)?metal:new Color(.19f,.24f,.24f));
                SafeText(key,i==26?"←":trialKeys[i].ToString(),24,i==26?new Color(1,.74f,.47f):Color.white);
            }
        }
    }
}

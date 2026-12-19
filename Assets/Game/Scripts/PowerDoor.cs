using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string powerCode = "4351";
        bool powerPadOpen;
        string powerDigits;
        float powerErrorUntil,powerPressUntil;
        int powerPressed=-1;
        Texture2D powerTerminal,powerCodeNote;

        static void FitMotorDoor(HospitalDoor door) {
            door.Sliding=true;
            float width=door.span*.5f;
            for(int i=0;i<door.hinges.Length;i++){
                var panel=door.hinges[i];
                panel.GetChild(0).gameObject.SetActive(false);
                panel.localRotation=Quaternion.identity;
                var collider=panel.GetComponent<BoxCollider>();
                float sign=i==0?1:-1;
                collider.center=new Vector3(sign*width*.5f,1.185f,0);
                collider.size=new Vector3(width,2.37f,.133f);
                var leaf=WardProp.Place(panel,"PowerSlider",Vector3.right*(sign*width*.5f),0,1,false,Vector3.one);
                leaf.localScale=new Vector3((width+.008f)/.784f,1,1);
            }
            door.Swing(0,1);
        }
        void PreparePowerDoor() {
            FitMotorDoor(storageLink);
            // Local +Z faces the storage room. Keep the pad on the fixed jamb.
            WardProp.Place(storageLink.transform,"PowerPad",new Vector3(1.01f,1.32f,.13f),0,1,false,Vector3.one);
        }

        // The print mesh is available after PrepareStaffBadge. Face the storage side (+Z).
        void PreparePowerCodeNote(){
            powerCodeNote=Resources.Load<Texture2D>("Doors/PowerCodeNote");
            var note=PlaceSheet(storageLink.transform,"Power code note",powerCodeNote,0);
            note.localPosition=new Vector3(1.255f,1.51f,.092f);
            note.localRotation=Quaternion.Euler(0,180,3);
            note.localScale=new Vector3(2.4f,2.4f,.17f);
        }

        void OpenPowerPad(){
            RememberTerminal(DoorLock.StorageLink);
            if(!powerTerminal)powerTerminal=Resources.Load<Texture2D>("Doors/PowerTerminal");
            canOpen=false;
            powerPadOpen=true;
            powerDigits="";
            powerErrorUntil=0;
            powerPressed=-1;
            player.StopLocomotion();
            Resume(true);
        }

        void ClosePowerPad(){
            powerPadOpen=false;
            resumeFrame=Time.frameCount;
            Resume(false);
        }

        // The LCD, hit boxes and feedback all use the original 1024 x 1536 artwork.
        static Rect TerminalRect(float x,float y,float w,float h){
            const float scale=.375f;
            return new Rect(640+(x-512)*scale,360+(y-768)*scale,w*scale,h*scale);
        }
        static Rect PowerButton(int i)=>TerminalRect(123+266*(i%3),517+224*(i/3),244,202);

        void UpdatePowerPad(Keyboard k){
            if(k.escapeKey.wasPressedThisFrame){ClosePowerPad();return;}
            char key=ReadPadKey(k,PowerButton);
            if(key==' ')return;
            PressPowerKey(key);
        }

        void PressPowerKey(char key){
            powerPressed=padKeys.IndexOf(key);
            powerPressUntil=Time.unscaledTime+.115f;
            cues.PlayOneShot(padClick,.22f);
            powerErrorUntil=0;
            if(key=='C'){powerDigits="";return;}
            if(key=='←'){
                if(powerDigits.Length>0)powerDigits=powerDigits[..^1];
                return;
            }
            powerDigits+=key;
            if(powerDigits.Length<4)return;
            if(powerDigits!=powerCode){
                powerDigits="";
                powerErrorUntil=Time.unscaledTime+1.2f;
                cues.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerReject"),.18f);
                return;
            }
            ReleaseDoor(DoorLock.StorageLink);
            ClosePowerPad();
            StartCoroutine(OpenDoor(storageLink));
        }

        // Clockwise from the top, followed by the middle segment.
        static readonly byte[] powerGlyphs={0x3f,0x06,0x5b,0x4f,0x66,0x6d,0x7d,0x07,0x7f,0x6f};
        static readonly Rect[] powerSegments={
            new(-11,-25,22,4),new(10,-22,4,21),new(10,1,4,21),
            new(-11,21,22,4),new(-14,1,4,21),new(-14,-22,4,21),new(-11,-2,22,4)
        };
        void DrawNumberDisplay(string digits,bool error){
            var lcd=TerminalRect(108,157,808,260);
            if(error){
                SafeText(lcd,"비밀번호 오류",22,new Color(1,.43f,.32f));
                return;
            }
            for(int i=0;i<4;i++){
                bool entered=i<digits.Length;
                int mask=entered?powerGlyphs[digits[i]-'0']:0x40;
                var center=lcd.center+Vector2.right*((i-1.5f)*62);
                for(int j=0;j<powerSegments.Length;j++){
                    var r=powerSegments[j];
                    r.position+=center;
                    bool lit=(mask&(1<<j))!=0;
                    if(lit){
                        var glow=new Rect(r.x-3,r.y-3,r.width+6,r.height+6);
                        GUI.DrawTexture(glow,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                            new Color(.22f,1,.65f,entered?.1f:.05f),0,5);
                    }
                    GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                        new Color(.56f,1,.76f,!lit?.048f:entered?1:.65f),0,1.5f);
                }
            }
        }
        void DrawPowerPad(){
            SafeRect(uiBounds,new Color(.006f,.01f,.014f,.77f));
            DrawSafeExit();
            var panel=TerminalRect(0,0,1024,1536);
            DrawPadMemo(powerCodeNote,panel.xMin-memoGap-memoWidth,panel.center.y,-3);
            DrawNumberPad(powerDigits,Time.unscaledTime<powerErrorUntil,powerPressed,powerPressUntil);
        }
        static void DrawPadMemo(Texture2D art,float left,float centerY,float tilt){
            var note=new Rect(left,centerY-memoWidth*.75f,memoWidth,memoWidth*1.5f);
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(tilt,note.center);
            SafeRect(new Rect(note.x+4,note.y+7,note.width,note.height),new Color(0,0,0,.45f));
            GUI.DrawTexture(note,art);
            GUI.matrix=matrix;
        }
        void DrawNumberPad(string digits,bool error,int pressed,float pressUntil){
            var panel=TerminalRect(0,0,1024,1536);
            GUI.DrawTexture(panel,powerTerminal);
            DrawNumberDisplay(digits,error);
            DrawTerminalKeys(panel,powerTerminal,padKeys.Length,PowerButton,pressed,pressUntil);
        }
        static void DrawTerminalKeys(Rect panel,Texture2D art,int count,System.Func<int,Rect> keyRect,int pressed,float pressUntil){
            var pointer=PadPointer();
            for(int i=0;i<count;i++){
                var b=keyRect(i);
                float radius=b.height*.18f;
                if(i==pressed&&Time.unscaledTime<pressUntil){
                    var uv=new Rect((b.x-panel.x)/panel.width,(panel.yMax-b.yMax)/panel.height,
                                    b.width/panel.width,b.height/panel.height);
                    GUI.DrawTexture(b,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.06f,.05f,.04f),0,radius);
                    b.yMin+=4;
                    GUI.color=new Color(.82f,.82f,.82f);
                    GUI.DrawTextureWithTexCoords(b,art,uv);
                    GUI.color=Color.white;
                }else if(b.Contains(pointer)){
                    GUI.DrawTexture(b,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.9f,.68f,.14f),0,radius);
                    GUI.DrawTexture(b,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.94f,.76f,.94f),2,radius);
                }
            }
        }
    }
}

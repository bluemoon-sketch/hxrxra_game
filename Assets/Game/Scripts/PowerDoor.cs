using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string powerCode = "4826";
        bool powerPadOpen;
        string powerDigits;
        float powerErrorUntil;

        void PreparePowerDoor() {
            storageLink.Sliding=true;
            for(int i=0;i<storageLink.hinges.Length;i++){
                var panel=storageLink.hinges[i];
                panel.GetChild(0).gameObject.SetActive(false);
                panel.localRotation=Quaternion.identity;
                var collider=panel.GetComponent<BoxCollider>();
                float sign=i==0?1:-1;
                collider.center=new Vector3(sign*storageLink.span*.25f,1.185f,0);
                collider.size=new Vector3(storageLink.span*.5f,2.37f,.133f);
                WardProp.Place(panel,"PowerSlider",Vector3.right*(sign*storageLink.span*.25f),0,1,false,Vector3.one);
            }
            storageLink.Swing(0,1);
            // Local +Z faces the storage room. Keep the pad on the fixed jamb.
            WardProp.Place(storageLink.transform,"PowerPad",new Vector3(1.01f,1.32f,.13f),0,1,false,Vector3.one);
        }

        void OpenPowerPad(){
            canOpen=false;
            powerPadOpen=true;
            powerDigits="";
            powerErrorUntil=0;
            player.StopLocomotion();
            Resume(true);
        }

        void ClosePowerPad(){
            powerPadOpen=false;
            resumeFrame=Time.frameCount;
            Resume(false);
        }

        static Rect PowerButton(int i)=>new(504+93*(i%3),255+76*(i/3),85,68);

        void UpdatePowerPad(Keyboard k){
            if(k.escapeKey.wasPressedThisFrame){ClosePowerPad();return;}
            char key=ReadPadKey(k,PowerButton);
            if(key==' ')return;
            PressPowerKey(key);
        }

        void PressPowerKey(char key){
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

        void DrawPowerPad(){
            SafeRect(uiBounds,new Color(.006f,.01f,.014f,.77f));
            DrawSafeExit();
            var amber=new Color(.98f,.72f,.38f);
            SafeRect(new Rect(467,90,346,505),new Color(.055f,.065f,.066f));
            SafeRect(new Rect(471,94,338,497),new Color(.19f,.215f,.214f));
            SafeText(new Rect(504,106,272,39),"전기실   /   출입 제어",20,new Color(.88f,.86f,.76f));
            var lcd=new Rect(504,157,272,73);
            SafeRect(lcd,new Color(.036f,.07f,.062f));
            bool wrong=Time.unscaledTime<powerErrorUntil;
            SafeText(lcd,wrong?"비밀번호 오류":string.Join("   ",powerDigits.PadRight(4,'_').ToCharArray()),
                     wrong?21:32,wrong?new Color(1,.4f,.27f):new Color(.68f,.96f,.77f));
            var pointer=PadPointer();
            for(int i=0;i<padKeys.Length;i++){
                var b=PowerButton(i);
                SafeRect(b,new Color(.05f,.05f,.04f));
                b.height-=5;
                SafeRect(b,b.Contains(pointer)?new Color(.46f,.49f,.45f):new Color(.28f,.3f,.3f));
                SafeText(b,padKeys[i].ToString(),26,i==9||i==11?amber:Color.white);
            }
        }
    }
}

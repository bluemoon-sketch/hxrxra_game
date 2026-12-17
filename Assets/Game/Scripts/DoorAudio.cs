using UnityEngine;

namespace Ponyeo {
    internal sealed class DoorAudio {
        sealed class Takes {
            readonly AudioClip[] clips;
            int next;
            public Takes(string name,int count=2){
                clips=new AudioClip[count];
                for(int i=0;i<count;i++)
                    clips[i]=Resources.Load<AudioClip>("Doors/"+name+(char)('A'+i));
            }
            public void Play(AudioSource source,float gain){
                source.PlayOneShot(clips[next],gain);
                next=(next+1)%clips.Length;
            }
        }

        // Each take contains the entire gesture, including the latch at the end of a close.
        readonly Takes clinicOpen=new("ClinicOpen",3),clinicClose=new("ClinicClose",3);
        readonly Takes clinicLocked=new("ClinicLocked");
        readonly Takes stallOpen=new("StallOpen"),stallClose=new("StallClose");
        readonly Takes fireOpen=new("FireOpen"),fireClose=new("FireClose");
        readonly Takes lockerClose=new("LockerClose");
        readonly AudioClip lockerOpen=Resources.Load<AudioClip>("Doors/LockerOpen");
        readonly AudioClip lockerExit=Resources.Load<AudioClip>("Doors/LockerExit");

        public void Locked(AudioSource source,HospitalDoor door){
            if(!door.Sliding&&door.stair==0&&!door.stall)clinicLocked.Play(source,.50f);
        }
        public void Interior(AudioSource source,HospitalDoor door,bool closing){
            if(door.Sliding)source.PlayOneShot(Resources.Load<AudioClip>(closing?"Doors/PowerClose":"Doors/PowerOpen"),.73f);
            else if(door.stair!=0)(closing?fireClose:fireOpen).Play(source,.60f);
            else if(door.stall)(closing?stallClose:stallOpen).Play(source,.51f);
            else (closing?clinicClose:clinicOpen).Play(source,.62f);
        }
        public void BehindOnStairs(AudioSource source,HospitalDoor door){
            if(door.Sliding)source.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerClose"),.25f);
            else fireClose.Play(source,.27f);
        }
        public void OpenLocker(AudioSource source,bool exiting)=>
            source.PlayOneShot(exiting?lockerExit:lockerOpen,.52f);
        public void CloseLocker(AudioSource source)=>lockerClose.Play(source,.52f);
    }
}

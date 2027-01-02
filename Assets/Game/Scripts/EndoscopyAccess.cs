using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // The theatre and endoscopy share the administrator PIN, not their unlock state.
        const string clinicCode="924817";
        HospitalDoor scopeOne,scopeTwo,scopeHall,scopeExit,readerDoor,theatreDoor,pinDoor;
        Transform scopePadOne,scopePadTwo,theatrePad;
        enum ScopeView { None, Reset, Pin, Granted }
        ScopeView scopeView;
        Texture2D scopeTerminal;
        string scopeEntry="";
        float scopeErrorUntil,scopePressUntil;
        int scopePressed=-1;

        bool enteredScopeTwo,exitedScopeOne;
        HospitalDoor approachingScope;

        void CheckScopeCrossings(){
            if(exitedScopeOne)return;
            // Both milestones cross the threshold westward. Opening the door alone never saves.
            var pos=player.transform.position;
            var door=pos.x<0?scopeExit:scopeHall;
            var p=pos-door.transform.position;
            if(level!=1||!Entered||(enteredScopeTwo&&door==scopeHall)||!door.Open||
               Mathf.Abs(p.z)>door.span*.5f||Mathf.Abs(p.x)>1.6f){
                approachingScope=null;
                return;
            }
            if(p.x>0)approachingScope=door;
            if(approachingScope!=door||p.x>-.22f)return;
            approachingScope=null;
            exitedScopeOne=door==scopeExit;
            enteredScopeTwo=true;
            SaveEntry(exitedScopeOne?Checkpoint.ScopeExit:Checkpoint.ScopeTwo);
        }

        // Save order is stable. The first four doors form the original Scope II route.
        HospitalDoor[] ScopeRoute()=>new[]{stairDoors[1],neuroDoor,thoracicDoor,scopeHall,scopeTwo,ClinicDoor(0,18.5f),
            ClinicDoor(-8.5f,24),ClinicDoor(-8.5f,17.9f),scopeOne,scopeExit};
        void SaveScopeDoors(){
            var route=ScopeRoute();
            int state=0;
            for(int i=0;i<route.Length;i++)
                if(route[i].Open)state|=(route[i].Side>0?1:2)<<(2*i);
            progress.recoveryDoors=state;
        }
        void RestoreScopeDoors(bool skip,int checkpoint){
            bool atFilm=checkpoint==Checkpoint.Film;
            bool inDressing=Checkpoint.ReachedDressing(checkpoint);
            var route=ScopeRoute();
            int state=progress.recoveryDoors;
            for(int i=0;i<route.Length;i++){
                // Past the chase, restore the actual door swing without rearming the ambush.
                if(exitedScopeOne&&!inDressing&&route[i]==scopeOne){
                    if(checkpoint==Checkpoint.ScopeCleared)FinishScopeClear();
                    else SealScopeRoom();
                    continue;
                }
                int swing=(state>>(2*i))&3;
                bool atRespawn=!atFilm&&!inDressing&&route[i]==(exitedScopeOne?scopeExit:scopeHall);
                bool opened=skip?(exitedScopeOne||i<4||(atFilm&&i<7)):swing!=0;
                bool fromSouth=skip?route[i]==scopeOne:swing==2;
                if(opened||atRespawn)route[i].Swing(1,fromSouth?-1:1);
            }
        }

        void RefreshScopeReaders(){
            if(!scopePadOne&&!scopePadTwo)return;
            var print=localizedPrint.Read(Resources.Load<Texture2D>("WardClutter/Models/ScopeReader"));
            void Apply(Transform pad){
                if(!pad||!print)return;
                var display=pad.GetComponentInChildren<MeshRenderer>(true);
                if(!display)return;
                var block=new MaterialPropertyBlock();
                display.GetPropertyBlock(block);
                block.SetTexture("_BaseMap",print);
                display.SetPropertyBlock(block);
            }
            Apply(scopePadOne);
            Apply(scopePadTwo);
        }

        void PrepareScopeAccess(HospitalDoor first,HospitalDoor second){
            scopeOne=first;
            scopeTwo=second;
            clinicLocks.Add(first,DoorId.ScopeOne);
            clinicLocks.Add(second,DoorId.ScopeTwo);
            scopePadOne=Fit(first,1.245f);
            scopePadTwo=Fit(second,-1.245f);
            RefreshScopeReaders();
            Transform Fit(HospitalDoor door,float x){
                for(int i=0;i<door.hinges.Length;i++){
                    var hinge=door.hinges[i];
                    hinge.GetChild(0).gameObject.SetActive(false);
                    var box=hinge.GetComponent<BoxCollider>();
                    var leaf=WardProp.Place(hinge,"ScopeDoor",new Vector3(box.center.x,0,0),180,1,false,Vector3.one);
                    leaf.localScale=new Vector3((i==0?1:-1)*(box.size.x-.003f)/.886f,1,1);
                }
                return WardProp.Place(door.transform,"ScopeReader",new Vector3(x,1.12f,-.156f),180,1,false,Vector3.one);
            }
        }

        bool NeedsClinicReader(HospitalDoor door){
            if(!door||door.Open||(door!=theatreDoor&&door!=scopeOne&&door!=scopeTwo))return false;
            if(releasedDoors.Contains(LockFor(door)))return false;
            float side=door.transform.InverseTransformPoint(player.transform.position).z;
            return door==theatreDoor?side>0:side<0;
        }
        bool ReaderNeedsCard(HospitalDoor door)=>door==scopeTwo||
            (door==scopeOne&&!inspectedTerminals.Contains(DoorId.ScopeOne));

        void FindClinicReaders(){
            if(level!=1)return;
            Check(scopeOne,scopePadOne);
            Check(scopeTwo,scopePadTwo);
            Check(theatreDoor,theatrePad);
            void Check(HospitalDoor door,Transform pad){
                if(!NeedsClinicReader(door))return;
                var d=pad.position-player.transform.position;
                d.y=0;
                if(d.sqrMagnitude<=1.85f*1.85f)Offer(FocusKind.Reader,pad);
            }
        }
        void AccessClinicReader(HospitalDoor door){
            canOpen=false;
            if(door==theatreDoor){
                opening.Begin(player,ArrivalDialogue.Scene.BrokenTheatrePad);
                return;
            }
            if(ReaderNeedsCard(door))OpenReaderInventory(door);
            else OpenScopePin(door);
        }
        IEnumerator ScanScope(HospitalDoor door){
            var pad=door==scopeOne?scopePadOne:scopePadTwo;
            var target=pad.position+new Vector3(0,.265f,-.052f);
            yield return InspectCloseup(target,Vector3.back*.63f,TapParkBadge(target-Vector3.up*.18f));
            RememberTerminal(LockFor(door));
            if(door==scopeTwo){
                yield return GrantScope(door);
                yield break;
            }
            InSequence=true;
            scopeView=ScopeView.Reset;
            yield return new WaitForSeconds(2.55f);
            scopeView=ScopeView.None;
            opening.Begin(player,ArrivalDialogue.Scene.ScopeReset);
            while(opening.BlocksInput)yield return null;
            InSequence=false;
            OpenScopePin(door);
        }
        void OpenScopePin(HospitalDoor door){
            pinDoor=door;
            player.StopLocomotion();
            scopeView=ScopeView.Pin;
            scopeEntry="";
            scopeErrorUntil=scopePressUntil=0;
            scopePressed=-1;
            Resume(true);
        }
        IEnumerator GrantScope(HospitalDoor door){
            InSequence=true;
            scopeView=ScopeView.Granted;
            cues.PlayOneShot(padClick,.45f);
            yield return new WaitForSeconds(.68f);
            scopeView=ScopeView.None;
            ReleaseDoor(LockFor(door));
            yield return OpenDoor(door);
        }
        InventoryTab tabBeforePin;
        void BrowsePinRecords(){
            tabBeforePin=inventoryTab;
            inventoryTab=InventoryTab.Records;
            CollectInventory();
            InventoryOpen=true;
        }

        void UpdateScopePin(Keyboard k){
            if(BackPressed(k)){PressClinicKey('\u001b');return;}
            char key=ReadPadKey(k,ScopeButton);
            if(key!=' '){PressClinicKey(key);return;}
            if(k.rKey.wasPressedThisFrame)BrowsePinRecords();
        }

        void DrawPinRecords(Rect rect){
            bool hover=rect.Contains(Event.current.mousePosition);
            var fill=hover?new Color(.06f,.21f,.20f):new Color(.018f,.024f,.03f,.88f);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,fill,0,8);
            DrawKeycap(new Rect(rect.x+10,rect.y+9,36,36),"R");
            SafeText(new Rect(rect.x+46,rect.y,110,54),"기록",23,hover?new Color(.61f,1,.81f):Color.white);
            if(GUI.Button(rect,GUIContent.none,GUIStyle.none))BrowsePinRecords();
        }
        void DrawPinMap(Rect panel,Rect shortcut){
            if(!HasSecondFloorMap||Event.current.type!=EventType.Repaint)return;
            float bottom=uiBounds.yMax-24;
            float width=shortcut.xMax-panel.xMax-24;
            float height=bottom-shortcut.yMax-24;
            // DrawMapNotes rotates the barricades in screen pixels, like DrawFloorMap.
            float unit=Screen.width/uiBounds.width;
            float scale=Mathf.Min(width/1127f,height/1396f)*unit;
            var corner=(new Vector2(shortcut.xMax,bottom)-uiBounds.position)*unit;
            var area=new Rect(corner.x-1127*scale,corner.y-1396*scale,1127*scale,1396*scale);
            var previous=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            GUI.DrawTexture(area,SecondFloorPlan);
            // No player arrow here, so keep the handwritten marks in their original positions.
            DrawMapNotes(area.position,scale,Vector2.zero);
            GUI.matrix=previous;
        }
        void PressClinicKey(char key){
            if(key=='\u001b'){
                pinDoor=null;
                scopeView=ScopeView.None;
                resumeFrame=Time.frameCount;
                Resume(false);
                return;
            }
            if(key==' ')return;
            scopePressed=padKeys.IndexOf(key);
            scopePressUntil=Time.unscaledTime+.12f;
            cues.PlayOneShot(padClick,.22f);
            scopeErrorUntil=0;
            if(key=='C'){scopeEntry="";return;}
            if(key=='←'){
                if(scopeEntry.Length>0)scopeEntry=scopeEntry[..^1];
                return;
            }
            scopeEntry+=key;
            if(scopeEntry.Length<clinicCode.Length)return;
            if(scopeEntry!=clinicCode){
                scopeEntry="";
                scopeErrorUntil=Time.unscaledTime+1.25f;
                cues.PlayOneShot(Resources.Load<AudioClip>("Doors/PowerReject"),.18f);
                return;
            }
            Resume(false);
            StartCoroutine(GrantScope(pinDoor));
            pinDoor=null;
        }

        // Blender's orthographic render is 480 x 800 logical pixels.
        static Rect ScopeRect(float x,float y,float w,float h)=>new(640+(x-240)*.84f,360+(y-400)*.84f,w*.84f,h*.84f);
        static Rect ScopeButton(int i)=>ScopeRect(108+93*(i%3),331+59*(i/3),67,49);
        void DrawScopeTerminal(){
            if(!scopeTerminal)scopeTerminal=Resources.Load<Texture2D>("Doors/ScopeTerminal");
            SafeRect(uiBounds,new Color(.003f,.009f,.011f,.84f));
            var panel=ScopeRect(0,0,480,800);
            GUI.DrawTexture(panel,scopeTerminal);
            var ink=new Color(.61f,1,.81f);
            var dim=new Color(.32f,.72f,.61f);
            var amber=new Color(1,.72f,.38f);
            var red=new Color(1,.42f,.35f);
            SafeRect(ScopeRect(100,101,282,181),new Color(.018f,.085f,.082f));
            for(int y=102;y<280;y+=4)SafeRect(ScopeRect(100,y,282,1),new Color(.32f,.85f,.7f,.05f));
            void Line(float y,string message,int size,Color color)=>SafeText(ScopeRect(99,y,284,36),message,size,color);
            Line(111,"MSH   /   ACCESS CONTROL",12,dim);
            SafeRect(ScopeRect(119,151,242,1),dim);
            if(scopeView==ScopeView.Reset){
                Line(157,"사원증 확인 완료",16,ink);
                Line(196,"출입 권한이 초기화되었습니다.",15,amber);
                Line(230,"관리자 비밀번호를 입력하십시오.",14,ink);
            }else if(scopeView==ScopeView.Granted){
                Line(171,"출입 승인",24,ink);
                Line(224,"잠금이 해제되었습니다.",15,dim);
            }else{
                bool error=Time.unscaledTime<scopeErrorUntil;
                Line(157,error?"비밀번호가 일치하지 않습니다.":"관리자 비밀번호",error?15:17,error?red:ink);
                for(int i=0;i<clinicCode.Length;i++){
                    float x=122+40*i;
                    bool next=i==scopeEntry.Length;
                    SafeRect(ScopeRect(x,206,35,49),new Color(.04f,.16f,.15f));
                    SafeRect(ScopeRect(x,254,35,2),error?red:next?ink:dim);
                    if(i<scopeEntry.Length)SafeText(ScopeRect(x,206,35,46),scopeEntry[i].ToString(),22,ink);
                }
                DrawTerminalKeys(panel,scopeTerminal,padKeys.Length,ScopeButton,scopePressed,scopePressUntil);
                var shortcut=DrawSafeExit();
                shortcut.y+=68;
                DrawPinRecords(shortcut);
                DrawPinMap(panel,shortcut);
            }
        }
    }
}


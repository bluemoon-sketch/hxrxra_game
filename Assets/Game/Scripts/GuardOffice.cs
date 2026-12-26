using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly DoorId[] guardDoors={DoorId.Dispensary,DoorId.Storage,DoorId.InjectionWest};
        bool AllGuardKeys=>releasedDoors.IsSupersetOf(guardDoors);
        static readonly (string model, string label, ItemView view, DoorId door)[] guardKeys = {
            ("GuardPharmacy", "약국 열쇠", ItemView.PharmacyKey, DoorId.Dispensary),
            ("GuardStorage", "창고 열쇠", ItemView.StorageKey, DoorId.Storage),
            ("GuardInjection", "주사실 열쇠", ItemView.InjectionKey, DoorId.InjectionWest)
        };
        readonly MeshRenderer[] hangingKeys = new MeshRenderer[guardKeys.Length];
        Transform dutySheet;
        Texture2D dutyArt;
        Transform roster;
        Texture2D rosterArt;
        GameObject rosterSparkle;

        static MeshRenderer LabelledKey(Transform parent,string material){
            var key=Instantiate(Resources.Load<GameObject>("ExamKey/Blank"),parent,false);
            key.layer=11;
            var part=key.GetComponent<MeshRenderer>();
            part.sharedMaterial=Resources.Load<Material>("WardClutter/"+material);
            return part;
        }

        void PrepareGuardOffice() {
            var floor = floors[0].transform;
            Transform seat = null, locker = null;
            foreach (Transform item in floor) {
                var p = item.localPosition;
                if (p.x <= -16 || p.x >= -8 || p.z <= 24 || p.z >= 30) continue;
                if (item.name is "DoctorDesk" or "DoctorPC" or "Telephone") item.gameObject.SetActive(false);
                if (item.name == "OfficeSeat") seat = item;
                if (item.name == "HideLocker") locker = item;
            }
            // Furniture colliders in the original kit are attached to a common root.
            foreach (var box in floor.Find("Collision").GetComponents<BoxCollider>()) {
                var p = box.center;
                if (Mathf.Abs(p.x + 11.69f) < .1f && p.z > 27.7f && p.z < 28.9f) box.enabled = false;
            }
            var second = Instantiate(locker, floor, false);
            second.name = "Guard locker";
            second.localPosition += Vector3.left * .96f;
            var shell = second.gameObject.AddComponent<BoxCollider>();
            shell.size = new Vector3(.912f,2.08f,.774f);
            shell.center = Vector3.up * 1.038f;
            System.Array.Resize(ref lockers, lockers.Length + 1);
            lockers[^1] = second;

            var office = new GameObject("Guard office").transform;
            office.SetParent(floor, false);
            Transform Put(string id, float x, float y, float z, float yaw=0, bool solid=false, float scale=1) =>
                WardProp.Place(office,id,new Vector3(x,y,z),yaw,scale,solid,new Vector3(.98f,1,.97f));
            void Chair(float x, float z, float yaw) {
                var chair = Instantiate(seat,office,false);
                chair.name = "Guard chair";
                chair.localPosition = new Vector3(x,0,z);
                chair.localRotation = Quaternion.Euler(0,yaw,0);
                var box = chair.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0,.39f,.035f);
                box.size = new Vector3(.5f,.78f,.5f);
            }
            // Watch station on the south wall, clear of the original document rack.
            Put("GuardCCTV",-11.91f,.98f,24.57f,solid:true);
            Put("GuardDesk",-11.91f,.002f,25.43f,solid:true);
            Put("GuardSwitcher",-11.72f,.766f,25.62f,3);
            Put("GuardRadio",-11.28f,.766f,25.39f,17);
            Put("GuardTape",-12.51f,.766f,25.47f,-12);
            Put("GuardTape",-12.31f,.766f,25.19f,8);
            Put("EnamelCup",-11.13f,.766f,25.76f,40);
            Chair(-11.9f,26.41f,-19);
            Put("GuardFiles",-10.59f,.002f,24.59f,solid:true);
            Put("ChartSorter",-10.58f,.79f,24.69f,4);
            Put("GuardClock",-11.91f,2.53f,24.126f);
            var board = Put("GuardRoster",-9.36f,1.32f,24.18f);
            // Share the front of the card mesh and the same artwork as the phone photo.
            var mount = new GameObject("Schedule mount").transform;
            roster = mount;
            mount.SetParent(board,false);
            mount.localPosition = new Vector3(0,.615f,.052f);
            mount.localScale = new Vector3(1.065f/.084f,1.056f/.126f,.12f);
            var schedule = Instantiate(badgeModel.gameObject,mount,false);
            schedule.layer = 11;
            schedule.name = "Night watch schedule";
            var sheet = schedule.GetComponent<MeshRenderer>();
            schedule.transform.localRotation = Quaternion.Euler(0,180,0)*schedule.transform.localRotation;
            var print = new MaterialPropertyBlock();
            rosterArt=Resources.Load<Texture2D>("WardClutter/GuardSchedule");
            rosterPrint=sheet;
            print.SetTexture("_BaseMap",localizedPrint.Read(rosterArt));
            print.SetFloat("_Smoothness",.04f);
            print.SetVector("_BaseMap_ST",new Vector4(2,1,0,0));
            sheet.sharedMaterial = badgePrint;
            sheet.SetPropertyBlock(print);
            board.localScale = new Vector3(1.42f,1,1);
            rosterSparkle=PickupSparkle(board,roster.position+new Vector3(-.49f,-.14f,.06f));
            // Window-side records desk. Keep a clear lane between the two doors.
            Put("GuardDesk",-15.17f,.002f,26.54f,90,true);
            Put("GuardLog",-15.38f,.766f,26.49f,83);
            dutyArt=Resources.Load<Texture2D>("WardClutter/DutyLog");
            dutySheet=new GameObject("Duty log").transform;
            dutySheet.SetParent(office,false);
            dutySheet.localPosition=new Vector3(-14.96f,.772f,26.62f);
            PlaceSheet(dutySheet,"Paper",dutyArt,276);
            PickupSparkle(dutySheet,dutySheet.position);
            Put("GuardFan",-15.35f,.766f,27.18f,115);
            Put("StampPad",-14.94f,.766f,26.90f,68);
            Put("CashLedger",-15.22f,.766f,25.93f,80);
            Chair(-14.18f,26.68f,104);
            seat.gameObject.SetActive(false);
            Put("SmallSack",-15.43f,.002f,27.92f,11,true);
            Put("GuardKeys",-11.85f,1.48f,29.868f,180);
            Put("GuardHooks",-11.85f,1.21f,29.835f,180);
            for (int i=0;i<guardKeys.Length;i++) {
                var hook = new GameObject(guardKeys[i].model).transform;
                hook.SetParent(office,false);
                hook.localPosition = new Vector3(-11.85f+(i-1)*.248f,1.222f,29.82f);
                hook.localRotation = Quaternion.Euler(0,180,0);
                hangingKeys[i]=LabelledKey(hook,guardKeys[i].model);
                var spark = PickupSparkle(hook,hook.position+Vector3.back*.025f);
                spark.transform.localScale *= .4f;
                var glow=spark.GetComponentInChildren<Light>(true);
                if(glow)glow.enabled=false;
            }
        }

        void RestoreGuardKeys() {
            rosterSparkle.SetActive(!records.Contains(RecordId.GuardPhoto));
            for (int i=0;i<guardKeys.Length;i++)
                hangingKeys[i].transform.parent.gameObject.SetActive(!releasedDoors.Contains(guardKeys[i].door));
        }

        bool TryGuardSchedule(bool use){
            if(!Entered||level!=0||BlockInput||player.Busy||player.TurningBack||!rosterSparkle.activeInHierarchy)return false;
            var from=player.transform.position+Vector3.up*1.4f;
            var delta=roster.position-from;
            if(delta.z>=0||Mathf.Abs(delta.x)>1.08f||delta.sqrMagnitude>1.9f*1.9f||
               player.view.transform.forward.z>-.36f||Physics.Linecast(from,roster.position,1,QueryTriggerInteraction.Ignore))return false;
            if(use)StartCoroutine(InspectGuardSchedule());
            return true;
        }

        IEnumerator InspectGuardSchedule(){
            rosterSparkle.SetActive(false);
            // Keep the notice above the dialogue bar and to the right of the portrait.
            var focus=roster.position+new Vector3(.32f,-.36f,0);
            yield return InspectCloseup(focus,Vector3.forward*1.88f,PhotographSchedule(player.view.fieldOfView));
        }

        IEnumerator PhotographSchedule(float lens){
            opening.Begin(player,ArrivalDialogue.Scene.GuardSchedule);
            player.SetPlayerVisible(false);
            while(opening.BlocksInput)yield return null;

            var body=player.transform;
            var start=body.position;
            var facing=body.rotation;
            var torch=player.torchLens.Find("WardTorch");
            var gripPosition=torch.localPosition;
            var gripRotation=torch.localRotation;
            var gripScale=torch.localScale;
            var lamp=player.flashlight;
            var view=player.view;
            try{
                // Stage the shot in the clear space in front of the board, even from point blank.
                var stand=roster.position+Vector3.forward*1.54f;
                stand.y=start.y;
                body.SetPositionAndRotation(stand,Quaternion.LookRotation(Vector3.back));
                player.Animate("Idle",0);
                // Keep the torch on the waistband while the left hand holds the phone.
                torch.SetParent(body,true);
                torch.SetLocalPositionAndRotation(new Vector3(-.114f,1.02f,.049f),Quaternion.Euler(0,0,162));
                lamp.enabled=true;
                lamp.transform.position=roster.position+new Vector3(.54f,-.18f,1.18f);
                lamp.transform.LookAt(roster.position);
                lamp.intensity=2.3f;
                player.SetPlayerVisible(true);
                mobile=FlashbackPhone.Create(floors[0].transform,localizedPrint.Read(rosterArt));
                SetMobileGrip(true);
                view.fieldOfView=53;
                view.transform.position=body.TransformPoint(-.39f,1.49f,-.34f);
                view.transform.LookAt(Vector3.Lerp(body.TransformPoint(0,1.31f,.36f),roster.position,.27f));
                yield return Shot(.62f,u=>mobileLift=Mathf.SmoothStep(0,1,u));
                yield return null;
                PhoneCloseup(1);
                touchPoint=mobile.transform.InverseTransformPoint(mobile.ShutterPoint);
                yield return Shot(.34f,u=>screenTouch=Mathf.SmoothStep(0,1,u));
                RegisterRecord(RecordId.GuardPhoto);
                // Return from the staged pose while the flash covers the camera cut.
                body.SetPositionAndRotation(start,facing);
                yield return FinishPhotograph(localizedPrint.Read(rosterArt),lens);
            }finally{
                screenTouch=mobileLift=0;
                SetMobileGrip(false);
                if(mobile)Destroy(mobile.gameObject);
                mobile=null;
                torch.SetParent(player.torchLens,false);
                torch.SetLocalPositionAndRotation(gripPosition,gripRotation);
                torch.localScale=gripScale;
                body.SetPositionAndRotation(start,facing);
                player.UpdateGait(0,false);
                rosterSparkle.SetActive(!records.Contains(RecordId.GuardPhoto));
            }
        }

        void FindGuardKeys(){
            if(!Entered||level!=0||AllGuardKeys)return;
            var from=player.transform.position+Vector3.up*1.25f;
            for(int i=0;i<hangingKeys.Length;i++){
                var model=hangingKeys[i];
                if(!model.gameObject.activeInHierarchy)continue;
                var to=model.bounds.center;
                var delta=to-from;
                if(delta.sqrMagnitude>1.48f*1.48f||delta.z<=0)continue;
                if(Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))continue;
                Offer(FocusKind.GuardKey,model.transform,i);
            }
        }
        void TakeGuardKey(int selected){
            hangingKeys[selected].transform.parent.gameObject.SetActive(false);
            Resume(true);
            BeginItemView(guardKeys[selected].view);
        }
    }
}

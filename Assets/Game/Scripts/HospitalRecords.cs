using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Save stable IDs in discovery order, independently of puzzle completion.
        enum RecordId { Letter, Reagents, Study, Appeal, DutyLog, PharmacyNote, TrialReport, GuardPhoto, MedicineMemo, SurgeonNotice, TrialRecruitment, VisitingNotice, MissingSuhyeon }
        Transform clinicBoard;
        readonly List<(RecordId id,MeshFilter paper,GameObject glow)> clinicNotices=new();
        MeshFilter selectedNotice;
        Texture2D surgeonNotice,surgeonProfile;
        Texture2D trialRecruitment,visitingNotice,missingSuhyeon;
        Texture2D SurgeonProfile=>surgeonProfile??=Resources.Load<Texture2D>("WardClutter/KangProfile");
        Transform pharmacyNote;
        Texture2D pharmacyNoteArt;
        RecordId? openSheet;
        bool nearSheet;
        const string recordsKey=checkpoint+".records";
        const string inspectedTerminalsKey=checkpoint+".inspectedTerminals";
        DoorLock inspectedTerminals;
        readonly List<RecordId> records=new();
        bool recordLetterOpen;
        int selectedRecord;
        float recordScroll;
        const int visibleRecords=7;
        const float recordHeight=58;
        [System.NonSerialized] GUIStyle recordLabel;

        void SaveRecords()=>PlayerPrefs.SetString(recordsKey,string.Join(",",records));

        // Trying a locked door alone doesn't reveal what its reader or keypad shows.
        void RememberTerminal(DoorLock terminal){
            if((inspectedTerminals&terminal)!=0)return;
            inspectedTerminals|=terminal;
            if(!ReadControls)return;
            PlayerPrefs.SetInt(inspectedTerminalsKey,(int)inspectedTerminals);
            PlayerPrefs.Save();
        }

        ArrivalDialogue.Scene? SheetReaction(RecordId id){
            bool tagged=(inspectedTerminals&DoorLock.Upstairs)!=0;
            return id switch{
                RecordId.DutyLog=>ArrivalDialogue.Scene.DutyLog,
                RecordId.TrialRecruitment=>ArrivalDialogue.Scene.TrialRecruitment,
                RecordId.MissingSuhyeon=>ArrivalDialogue.Scene.MissingSuhyeon,
                RecordId.PharmacyNote when (inspectedTerminals&DoorLock.StorageLink)!=0=>ArrivalDialogue.Scene.PharmacyAfterKeypad,
                RecordId.PharmacyNote=>tagged?ArrivalDialogue.Scene.PharmacyAfterBadge:ArrivalDialogue.Scene.PharmacyShapes,
                _=>null
            };
        }

        void RegisterRecord(RecordId id){
            if(records.Contains(id))return;
            records.Add(id);
            foreach(var notice in clinicNotices)
                if(notice.id==id)notice.glow.SetActive(false);
            if(!ReadControls)return;
            if(id==RecordId.PharmacyNote){
                SaveEntry(pharmacyNoteCheckpoint);
                return;
            }
            SaveRecords();
            PlayerPrefs.Save();
        }

        void RestoreRecords(bool load){
            openSheet=null;
            nearSheet=false;
            records.Clear();

            if(!load)return;
            foreach(string token in PlayerPrefs.GetString(recordsKey,"").Split(',')){
                if(System.Enum.TryParse(token,out RecordId id)&&System.Enum.IsDefined(typeof(RecordId),id)&&!records.Contains(id))
                    records.Add(id);
            }

            // Older saves only tracked the sheets that were read to the end.
            if(lab.Marked(0)&&!records.Contains(RecordId.Reagents))records.Add(RecordId.Reagents);
            if(lab.Marked(1)&&!records.Contains(RecordId.Study))records.Add(RecordId.Study);
        }

        static string RecordName(RecordId id)=>id switch{
            RecordId.TrialRecruitment=>"임상시험 참여자 모집",
            RecordId.VisitingNotice=>"보호자 면회 제한 안내",
            RecordId.MissingSuhyeon=>"김수현 실종 전단지",
            RecordId.Letter=>"박정호의 편지",
            RecordId.Reagents=>labTitles[0],
            RecordId.Study=>labTitles[1],
            RecordId.Appeal=>"서종현의 이메일 사본",
            RecordId.DutyLog=>"당직 일지",
            RecordId.GuardPhoto=>"경비실 당직표 사진",
            RecordId.MedicineMemo=>"약 이름이 적힌 쪽지",
            RecordId.PharmacyNote=>"약국 쪽지",
            RecordId.TrialReport=>"무단 임상시험 신고서",
            RecordId.SurgeonNotice=>"강현석 과장 부임 안내",
            _=>throw new System.ArgumentOutOfRangeException(nameof(id))
        };

        Transform PlaceSheet(Transform parent,string name,Texture2D art,float yaw){
            var sheet=new GameObject(name).transform;
            sheet.SetParent(parent,false);
            sheet.localRotation=Quaternion.Euler(90,yaw,0);
            // Use the front half of the existing card atlas, scaled to A4 outside the FBX axes.
            sheet.localScale=new Vector3(2.5f,2.357f,.17f);
            var paper=Instantiate(badgeModel.gameObject,sheet,false);
            paper.layer=11;
            var print=new MaterialPropertyBlock();
            print.SetTexture("_BaseMap",art);
            print.SetVector("_BaseMap_ST",new Vector4(2,1,0,0));
            print.SetFloat("_Smoothness",.07f);
            var renderer=paper.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=badgePrint;
            renderer.SetPropertyBlock(print);
            return sheet;
        }

        void PreparePharmacyNote(){
            pharmacyNoteArt=Resources.Load<Texture2D>("WardClutter/PharmacyNote");
            pharmacyNote=new GameObject("Pharmacy note").transform;
            pharmacyNote.SetParent(floors[0].transform,false);
            pharmacyNote.localPosition=new Vector3(11.2f,1.041f,2.58f);
            var sheet=PlaceSheet(pharmacyNote,"Paper",pharmacyNoteArt,90);
            // A 21 x 10.5 cm slip facing the customer side of the counter.
            sheet.localScale=new Vector3(2.5f,.105f/.126f,.17f);
            PickupSparkle(pharmacyNote,pharmacyNote.position);
        }

        void PrepareClinicBoard(){
            clinicBoard=hallWaiting.transform.Find("Neurology and chest clinic/WardNotices");
            if(!clinicBoard)return;
            // WardNotices pivots at its bottom rail. Local +X points left from the aisle.
            void Post(RecordId id,float x,float y,float width,float tilt,Texture2D art=null){
                art??=SheetArt(id);
                var sheet=PlaceSheet(clinicBoard,art.name,art,0);
                sheet.localPosition=new Vector3(x,y,.044f);
                sheet.localRotation=Quaternion.Euler(0,180,tilt);
                sheet.localScale=new Vector3(width/.084f,width*art.height/art.width/.126f,.17f);
                var paper=sheet.GetComponentInChildren<MeshFilter>();
                var glow=PickupSparkle(clinicBoard,sheet.position+clinicBoard.forward*.024f,!records.Contains(id));
                // Dim both parts of the pickup effect without editing its shared material.
                const float strength=.3f;
                var sparkle=glow.GetComponent<MeshRenderer>();
                var tint=new MaterialPropertyBlock();
                tint.SetVector("_Color",(Vector4)sparkle.sharedMaterial.GetColor("_Color")*strength);
                sparkle.SetPropertyBlock(tint);
                var light=glow.GetComponentInChildren<Light>(true);
                light.intensity*=strength;
                light.transform.position=glow.transform.position+clinicBoard.forward*.1f;
                clinicNotices.Add((id,paper,glow));
            }
            Post(RecordId.SurgeonNotice,.423f,.39f,.278f,1.4f);
            Post(RecordId.SurgeonNotice,.125f,.39f,.278f,-1,SurgeonProfile);
            Post(RecordId.TrialRecruitment,-.177f,.531f,.212f,-1.5f);
            Post(RecordId.VisitingNotice,-.438f,.525f,.21f,2);
            Post(RecordId.MissingSuhyeon,-.295f,.20f,.219f,-4);
        }

        bool TryClinicNotice(bool use){
            selectedNotice=null;
            if(level!=1||!clinicBoard||!Entered||BlockInput||player.Busy)return false;
            var delta=clinicBoard.position-player.transform.position;
            if(delta.z<=0||Mathf.Abs(delta.x)>1.3f||delta.x*delta.x+delta.z*delta.z>1.95f*1.95f)return false;
            // Compare the crosshair to the sheets, not to the offset third-person character.
            var cam=player.view.transform;
            float best=.65f;
            RecordId selected=default;
            foreach(var (id,paper,_) in clinicNotices){
                var ray=paper.transform.parent.position-cam.position;
                if(Vector3.Dot(ray,cam.forward)<=0)continue;
                float miss=Vector3.Cross(ray,cam.forward).sqrMagnitude;
                if(miss>=best)continue;
                best=miss;
                selected=id;
                selectedNotice=paper;
            }
            if(!selectedNotice)return false;
            if(use){
                selectedNotice=null;
                player.StopLocomotion();
                openSheet=selected;
                Resume(true);
            }
            return true;
        }

        void DrawSurgeonNotice(){
            GUI.DrawTexture(new Rect(128,22,478,676),SheetArt(RecordId.SurgeonNotice),ScaleMode.ScaleToFit);
            GUI.DrawTexture(new Rect(618,22,478,676),SurgeonProfile,ScaleMode.ScaleToFit);
        }

        Texture2D SheetArt(RecordId id)=>id switch{
            RecordId.SurgeonNotice=>surgeonNotice??=Resources.Load<Texture2D>("WardClutter/KangNotice"),
            RecordId.TrialRecruitment=>trialRecruitment??=Resources.Load<Texture2D>("WardClutter/TrialRecruitment"),
            RecordId.VisitingNotice=>visitingNotice??=Resources.Load<Texture2D>("WardClutter/VisitingNotice"),
            RecordId.MissingSuhyeon=>missingSuhyeon??=Resources.Load<Texture2D>("WardClutter/MissingSuhyeon"),
            RecordId.DutyLog=>dutyArt,
            RecordId.GuardPhoto=>rosterArt,
            RecordId.MedicineMemo=>medicineMemo,
            RecordId.PharmacyNote=>pharmacyNoteArt,
            RecordId.TrialReport=>trialReport,
            RecordId.Appeal=>appealArt,
            _=>null
        };
        bool TrySheet(RecordId id,Transform sheet,bool use){
            if(!Entered||level!=0||!sheet.gameObject.activeInHierarchy||BlockInput||player.Busy)return false;
            var delta=sheet.position-player.transform.position;
            delta.y=0;
            if(delta.sqrMagnitude>1.4f*1.4f||Vector3.Dot(player.view.transform.forward,delta.normalized)<.15f)return false;
            nearSheet=!use;
            if(use){
                player.StopLocomotion();
                openSheet=id;
                Resume(true);
            }
            return true;
        }
        void CloseSheet(){
            var id=openSheet.Value;
            openSheet=null;
            resumeFrame=Time.frameCount;
            if(InventoryOpen)return;
            if(id==RecordId.GuardPhoto){
                Resume(false);
                return;
            }
            var reaction=records.Contains(id)?null:SheetReaction(id);
            RegisterRecord(id);
            if(id is RecordId.DutyLog or RecordId.PharmacyNote){
                var sheet=id==RecordId.DutyLog?dutySheet:pharmacyNote;
                sheet.gameObject.SetActive(false);
                PlayItemPickup();
            }else if(id==RecordId.Appeal){
                appealSheet.gameObject.SetActive(false);
                appealGlow.SetActive(false);
            }
            Resume(false);
            if(reaction.HasValue)opening.Begin(player,reaction.Value);
        }

        void OpenRecord(){
            if(records.Count==0)return;
            var id=records[selectedRecord];
            if(id==RecordId.Letter)recordLetterOpen=true;
            else if(SheetArt(id)){
                pageScroll=0;
                openSheet=id;
            }
            else ReadLabSheet(id==RecordId.Reagents?0:1);
        }

        void HandleRecords(Keyboard k){
            if(k.leftArrowKey.wasPressedThisFrame){SelectInventoryTab(InventoryTab.Items);return;}
            if(k.rightArrowKey.wasPressedThisFrame){SelectInventoryTab(InventoryTab.Keys);return;}
            if(records.Count==0)return;
            int index=selectedRecord;
            if(k.upArrowKey.wasPressedThisFrame)index--;
            if(k.downArrowKey.wasPressedThisFrame)index++;
            if(k.pageUpKey.wasPressedThisFrame)index-=visibleRecords;
            if(k.pageDownKey.wasPressedThisFrame)index+=visibleRecords;
            if(k.homeKey.wasPressedThisFrame)index=0;
            if(k.endKey.wasPressedThisFrame)index=records.Count-1;
            if(index!=selectedRecord){
                selectedRecord=Mathf.Clamp(index,0,records.Count-1);
                recordScroll=Mathf.Clamp(recordScroll,(selectedRecord+1-visibleRecords)*recordHeight,selectedRecord*recordHeight);
            }
            if(k.eKey.wasPressedThisFrame||Down(Key.E))OpenRecord();
        }

        void DrawInventoryTabs(){
            void Tab(InventoryTab tab,string label){
                const float width=86;
                float x=86+(int)tab*122;
                var rect=new Rect(x,103,width,58);
                bool active=inventoryTab==tab;
                GUI.color=active?Color.white:rect.Contains(Event.current.mousePosition)?rose:new Color(.59f,.66f,.69f);
                GUI.Label(rect,label,title);
                GUI.color=Color.white;
                if(active)SafeRect(new Rect(x+3,162,width-6,3),rose);
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))SelectInventoryTab(tab);
            }
            Tab(InventoryTab.Items,"물품");
            Tab(InventoryTab.Records,"기록");
            Tab(InventoryTab.Keys,"열쇠");
        }

        void DrawRecords(){
            if(records.Count==0){
                SafeText(new Rect(86,182,570,recordHeight),"기록 없음",21,new Color(.69f,.76f,.81f));
                return;
            }
            var list=new Rect(87,184,580,visibleRecords*recordHeight);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel){
                recordScroll+=e.delta.y*recordHeight/3;
                e.Use();
            }
            recordScroll=DrawPageScroll(new Rect(list.xMax+6,list.y,30,list.height),recordScroll,records.Count*recordHeight);
            recordLabel??=new GUIStyle(menuText){fontSize=23,wordWrap=false,clipping=TextClipping.Clip};
            // Snap to whole titles so both the text and its click area stay fully visible.
            int first=Mathf.RoundToInt(recordScroll/recordHeight);
            for(int i=first;i<records.Count&&i<first+visibleRecords;i++){
                var row=new Rect(list.x,list.y+(i-first)*recordHeight,list.width,recordHeight-2);
                bool active=selectedRecord==i;
                bool hover=row.Contains(e.mousePosition);
                if(active||hover){
                    GUI.color=active?new Color(1,.78f,.75f):new Color(.84f,.91f,.98f,.68f);
                    GUI.DrawTexture(row,actionPlate);
                    GUI.color=Color.white;
                }
                if(active)SafeRect(new Rect(row.x,row.y,4,row.height),rose);
                else SafeRect(new Rect(row.x,row.yMax,list.width,1),new Color(.69f,.76f,.81f,.22f));
                GUI.color=active?rose:Color.white;
                GUI.Label(row,RecordName(records[i]),recordLabel);
                GUI.color=Color.white;
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))selectedRecord=i;
            }

            var preview=new Rect(773,125,348,348*pageHeight/800);
            if(GUI.Button(preview,GUIContent.none,GUIStyle.none)||DrawActionButton("상세보기"))OpenRecord();
            if(e.type!=EventType.Repaint)return;
            var id=records[selectedRecord];
            if(id==RecordId.Letter)GUI.DrawTexture(preview,letter,ScaleMode.ScaleToFit);
            else if(SheetArt(id) is Texture2D art)GUI.DrawTexture(preview,art,ScaleMode.ScaleToFit);
            else{
                var previous=GUI.matrix;
                GUI.matrix=previous*Matrix4x4.TRS(preview.position,Quaternion.identity,Vector3.one*(preview.width/800));
                DrawLabPage(id==RecordId.Reagents?0:1,0);
                GUI.matrix=previous;
            }
        }
    }
}

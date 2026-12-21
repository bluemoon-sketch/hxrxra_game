using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Save stable IDs in discovery order, independently of puzzle completion.
        enum RecordId { Letter, Reagents, Study, Appeal, DutyLog, PharmacyNote, TrialReport, GuardPhoto, MedicineMemo, SurgeonNotice, TrialRecruitment, VisitingNotice, MissingSuhyeon, ParkJournal, RoomOrder }
        Transform clinicBoard;
        readonly List<(RecordId id,MeshFilter paper,GameObject glow)> clinicNotices=new();
        Texture2D surgeonNotice,surgeonProfile;
        Texture2D trialRecruitment,visitingNotice,missingSuhyeon;
        Texture2D SurgeonProfile=>surgeonProfile??=Resources.Load<Texture2D>("WardClutter/KangProfile");
        Transform pharmacyNote;
        Texture2D pharmacyNoteArt;
        RecordId? openSheet;
        readonly List<RecordId> records=new();
        bool recordLetterOpen;
        int selectedRecord;
        float recordScroll;
        const int visibleRecords=7;
        const float recordHeight=58;
        [System.NonSerialized] GUIStyle recordLabel;

        void SaveRecords()=>progress.records=string.Join(",",records);

        // Trying a locked door alone doesn't reveal what its reader or keypad shows.
        void RememberTerminal(DoorId terminal){
            if(terminal==DoorId.None||!inspectedTerminals.Add(terminal)||!ReadControls)return;
            SaveTerminalHistory();
            MarkProgressChanged();
        }

        ArrivalDialogue.Scene? SheetReaction(RecordId id){
            bool tagged=inspectedTerminals.Contains(DoorId.Upstairs);
            return id switch{
                RecordId.DutyLog=>ArrivalDialogue.Scene.DutyLog,
                RecordId.TrialRecruitment=>ArrivalDialogue.Scene.TrialRecruitment,
                RecordId.MissingSuhyeon=>ArrivalDialogue.Scene.MissingSuhyeon,
                RecordId.PharmacyNote when inspectedTerminals.Contains(DoorId.StorageLink)=>ArrivalDialogue.Scene.PharmacyAfterKeypad,
                RecordId.PharmacyNote=>tagged?ArrivalDialogue.Scene.PharmacyAfterBadge:ArrivalDialogue.Scene.PharmacyShapes,
                _=>null
            };
        }

        void RegisterRecord(RecordId id){
            if(records.Contains(id))return;
            records.Add(id);
            NotifyAcquisition(RecordName(id),null,default,record:id);
            foreach(var notice in clinicNotices)
                if(notice.id==id)notice.glow.SetActive(false);
            if(!ReadControls)return;
            if(id==RecordId.PharmacyNote){
                SaveEntry(Checkpoint.PharmacyNote);
                return;
            }
            SaveRecords();
            MarkProgressChanged();
        }

        void SeedRecords(HospitalEntry entry){
            if(entry.Emergency)records.Add(RecordId.Letter);
            if(entry.Exam){
                records.Add(RecordId.Reagents);
                records.Add(RecordId.Study);
            }
            if(entry.Guard)records.Add(RecordId.Appeal);
            if(entry.FirstFloorComplete){
                records.Add(RecordId.DutyLog);
                records.Add(RecordId.GuardPhoto);
            }
            if(entry.Pharmacy)records.Add(RecordId.PharmacyNote);
            if(entry.FirstFloorComplete)records.Add(RecordId.MedicineMemo);
            if(entry.Generator)records.Add(RecordId.TrialReport);
            if(entry.ScopeTwo){
                records.Add(RecordId.SurgeonNotice);
                records.Add(RecordId.TrialRecruitment);
                records.Add(RecordId.VisitingNotice);
                records.Add(RecordId.MissingSuhyeon);
                records.Add(RecordId.ParkJournal);
                if(entry.ExitScope)records.Add(RecordId.RoomOrder);
            }
        }

        void RestoreRecords(bool load){
            openSheet=null;
            records.Clear();

            if(!load)return;
            foreach(string token in (progress.records??"").Split(',')){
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
            RecordId.ParkJournal=>"박정호의 수기",
            RecordId.RoomOrder=>"서형철의 수기",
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

        internal bool ViewingBoard {get;private set;}
        float boardFov,boardIntensity,boardSpot,boardInner,boardStart;
        Vector3 boardOrigin;
        Quaternion boardRotation;
        bool boardLamp;
        MeshFilter hoveredPaper;

        void FindClinicBoard(){
            if(level!=1||!clinicBoard||!Entered)return;
            var delta=clinicBoard.position-player.transform.position;
            if(delta.z<=0||Mathf.Abs(delta.x)>1.3f||delta.x*delta.x+delta.z*delta.z>1.95f*1.95f)return;
            Offer(FocusKind.Board,clinicBoard,area:new Bounds(clinicBoard.TransformPoint(0,.38f,0),new Vector3(1.21f,.76f,.09f)));
        }

        void OpenBoard(){
            player.StopLocomotion();
            Resume(true);
            ViewingBoard=true;
            boardStart=Time.unscaledTime;
            var cam=player.view;
            boardOrigin=cam.transform.position;
            boardRotation=cam.transform.rotation;
            boardFov=cam.fieldOfView;
            var lamp=player.flashlight;
            boardLamp=lamp.enabled;
            boardIntensity=lamp.intensity;
            boardSpot=lamp.spotAngle;
            boardInner=lamp.innerSpotAngle;
            player.SetPlayerVisible(false);
            hoveredPaper=null;
            ReleaseSelectionOutline();
        }

        void CloseBoard(){
            ViewingBoard=false;
            hoveredPaper=null;
            ReleaseSelectionOutline();
            var lamp=player.flashlight;
            lamp.enabled=boardLamp;
            lamp.intensity=boardIntensity;
            lamp.spotAngle=boardSpot;
            lamp.innerSpotAngle=boardInner;
            player.view.fieldOfView=boardFov;
            player.SetPlayerVisible(true);
            player.PlaceCamera(0);
            Resume(false);
            resumeFrame=Time.frameCount;
        }

        MeshFilter PaperAt(Ray ray,out RecordId id){
            id=default;
            // The badge mesh is mounted on an independently scaled and tilted sheet.
            foreach(var notice in clinicNotices){
                var sheet=notice.paper.transform.parent;
                if(!new Plane(sheet.forward,sheet.position).Raycast(ray,out float d))continue;
                var p=sheet.InverseTransformPoint(ray.GetPoint(d));
                if(Mathf.Abs(p.x)>.042f||Mathf.Abs(p.y)>.063f)continue;
                id=notice.id;
                return notice.paper;
            }
            return null;
        }

        void UpdateBoard(Keyboard k){
            if(k.escapeKey.wasPressedThisFrame){CloseBoard();return;}
            float u=Mathf.SmoothStep(0,1,(Time.unscaledTime-boardStart)/.23f);
            var cam=player.view;
            var lamp=player.flashlight;
            var center=clinicBoard.TransformPoint(0,.38f,.044f);
            var rotation=Quaternion.LookRotation(-clinicBoard.forward,clinicBoard.up);
            float height=Mathf.Max(.95f,1.47f/cam.aspect);
            var eye=center+clinicBoard.forward*1.08f;
            cam.fieldOfView=Mathf.Lerp(boardFov,2*Mathf.Rad2Deg*Mathf.Atan(height/2.16f),u);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(boardOrigin,eye,u),Quaternion.Slerp(boardRotation,rotation,u));
            lamp.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
            lamp.enabled=true;
            lamp.intensity=Mathf.Lerp(boardLamp?boardIntensity:0,1.1f,u);
            lamp.spotAngle=Mathf.Lerp(boardSpot,94,u);
            lamp.innerSpotAngle=Mathf.Lerp(boardInner,60,u);
            hoveredPaper=null;
            var mouse=Mouse.current;
            if(u<1||mouse==null)return;
            hoveredPaper=PaperAt(cam.ScreenPointToRay(mouse.position.ReadValue()),out var id);
            if(hoveredPaper&&Down(Key.E)){
                openSheet=id;
                hoveredPaper=null;
            }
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
        Transform orderNote;
        internal void PrepareOrderNote(Transform room){
            PrepareFilmRoom(room);
            orderNote=room.Find("Film review/LabPapers");
            orderNote.gameObject.SetActive(!records.Contains(RecordId.RoomOrder));
            var glow=PickupSparkle(orderNote,orderNote.position,true);
            glow.transform.localScale*=.64f;
            glow.transform.localPosition=Vector3.up*.055f;
        }

        void FindOrderNote(){
            if(level!=1||!orderNote||!orderNote.gameObject.activeInHierarchy)return;
            var from=player.transform.position+Vector3.up*1.36f;
            var to=orderNote.position+Vector3.up*.04f;
            if((to-from).sqrMagnitude<1.55f*1.55f&&!Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))
                Offer(FocusKind.Sheet,orderNote,(int)RecordId.RoomOrder);
        }

        static readonly string[] orderRooms={"내시경 회복실","제2내시경실","신경과","흉부외과","초음파실","특수촬영실"};
        static readonly string[] orderLines={
            "요즘 자꾸 의식을 잃습니다.",
            "요즘은 내 이름조차 기억나지 않습니다.",
            "난 언제부터 이곳의 희생양이 된 것일까요.",
            "",
            "내시경실 출입문을 잠근 건 저입니다.",
            "관리자 권한도 내 손으로 초기화했습니다.",
            "",
            "이 병원에서 벌어진 일이 세상에 알려져선 안 됐습니다.",
            "하지만 그보다 더 두려운 건 실험체들입니다.",
            "단 한 놈이라도 밖으로 빠져나가면",
            "그때부터는 누구도 막을 수 없을 겁니다.",
            "놈들을 가두려면 병원 전체가 수용소가 돼야 했습니다.",
            "",
            "이 글을 읽는 당신에게 부탁합니다.",
            "부디 내가 끝내지 못한 일을 마저 해 주길 바랍니다.",
            "실험체 <b>VX-254443</b>을 없애야만 이 악몽이 끝납니다.",
            "",
            "잊을까 봐 나만 알아볼 수 있는 문양을 새겨 놓았습니다.",
            "더 깊이 들어가려면 아래 순서대로 방을 찾으십시오."
        };
        GUIStyle orderInk;
        void DrawOrderNote(float scroll){
            orderInk??=new GUIStyle(style){
                alignment=TextAnchor.MiddleLeft,wordWrap=false,richText=true,padding=new RectOffset()
            };
            GUI.DrawTexture(new Rect(0,-scroll,800,pageHeight),labPaper);
            void Line(float x,float y,string text,int size,Color color){
                orderInk.fontSize=size;
                GUI.color=color;
                GUI.Label(new Rect(x,y-scroll,800-x-46,36),text,orderInk);
            }
            var ink=new Color(.075f,.14f,.23f);
            var green=new Color(.07f,.24f,.22f);
            Line(86,21,"<b>명숙 종합병원</b>",19,green);
            Line(484,21,"<b>작성자</b>",19,green);
            Line(564,21,"내과 전문의  서형철",19,ink);
            float top=104;
            foreach(var line in orderLines){
                if(line.Length==0){top+=20;continue;}
                Line(62,top,line,23,ink);
                top+=36;
            }
            top+=18;
            for(int i=0;i<orderRooms.Length;i++){
                Line(82,top,$"{i+1}.",21,ink);
                Line(126,top,$"<b>{orderRooms[i]}</b>",25,ink);
                top+=40;
            }
            GUI.color=Color.white;
        }

        RecordId RecordAt(int row)=>records[records.Count-1-row];

        void FindSheet(RecordId id,Transform sheet){
            if(!Entered||level!=0||!sheet||!sheet.gameObject.activeInHierarchy)return;
            var delta=sheet.position-player.transform.position;
            delta.y=0;
            if(delta.sqrMagnitude>1.4f*1.4f)return;
            Offer(FocusKind.Sheet,sheet,(int)id);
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
            if(id==RecordId.RoomOrder){
                orderNote.gameObject.SetActive(false);
                PlayPickupSound();
            }else if(id==RecordId.ParkJournal){
                journalGlow.SetActive(false);
            }else if(id is RecordId.DutyLog or RecordId.PharmacyNote){
                var sheet=id==RecordId.DutyLog?dutySheet:pharmacyNote;
                sheet.gameObject.SetActive(false);
                PlayPickupSound();
            }else if(id==RecordId.Appeal){
                appealSheet.gameObject.SetActive(false);
                appealGlow.SetActive(false);
            }
            if(!ViewingBoard)Resume(false);
            if(reaction.HasValue){
                opening.Begin(player,reaction.Value);
                if(ViewingBoard)player.SetPlayerVisible(false);
            }
        }

        void OpenRecord(){
            if(records.Count==0)return;
            var id=RecordAt(selectedRecord);
            if(id==RecordId.Letter)recordLetterOpen=true;
            else if((id is RecordId.ParkJournal or RecordId.RoomOrder)||SheetArt(id)){
                pageScroll=0;
                openSheet=id;
            }
            else ReadLabSheet(id==RecordId.Reagents?0:1);
        }

        void HandleRecords(Keyboard k){
            if(k.leftArrowKey.wasPressedThisFrame&&scopeView!=ScopeView.Pin){SelectInventoryTab(InventoryTab.Items);return;}
            if(k.rightArrowKey.wasPressedThisFrame){SelectInventoryTab(scopeView==ScopeView.Pin?InventoryTab.Gallery:InventoryTab.Keys);return;}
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
            float x=86;
            void Tab(InventoryTab tab,string label){
                float width=tab==InventoryTab.Gallery?130:86;
                var rect=new Rect(x,103,width,58);
                x+=122;
                bool active=inventoryTab==tab;
                GUI.color=active?Color.white:rect.Contains(Event.current.mousePosition)?rose:new Color(.59f,.66f,.69f);
                GUI.Label(rect,label,title);
                GUI.color=Color.white;
                if(active)SafeRect(new Rect(rect.x+3,rect.yMax+1,rect.width-6,3),rose);
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))SelectInventoryTab(tab);
            }
            if(scopeView!=ScopeView.Pin)Tab(InventoryTab.Items,"물품");
            Tab(InventoryTab.Records,"기록");
            if(scopeView!=ScopeView.Pin)Tab(InventoryTab.Keys,"열쇠");
            Tab(InventoryTab.Gallery,"갤러리");
        }

        void UpdateOpenSheet(Keyboard k){
            if(k.escapeKey.wasPressedThisFrame)CloseSheet();
            else if(openSheet==RecordId.TrialReport)ScrollReadingPage(k,trialReport);
            else if(openSheet is RecordId.ParkJournal or RecordId.RoomOrder)ScrollReadingPage(k);
        }

        void DrawOpenSheet(){
            SafeRect(uiBounds,new Color(.006f,.009f,.008f,.86f));
            if(openSheet==RecordId.TrialReport)DrawReadingPage(trialReport);
            else if(openSheet is RecordId.ParkJournal or RecordId.RoomOrder)DrawReadingPage();
            else if(openSheet==RecordId.SurgeonNotice)DrawSurgeonNotice();
            else if(openSheet==RecordId.GuardPhoto)GUI.DrawTexture(new Rect(160,44,960,640),rosterArt,ScaleMode.ScaleToFit);
            else GUI.DrawTexture(new Rect(350,12,580,696),SheetArt(openSheet.Value),ScaleMode.ScaleToFit);
            DrawSafeExit();
        }

        void DrawBoardOverlay(){
            DrawSelectionOutline();
            DrawSafeExit();
            DrawAcquisition();
            if(hoveredPaper)KeyPrompt(PromptAction.Inspect,uiBounds.yMax-38f);
        }

        void DrawRecords(){
            if(records.Count==0){
                DrawEmptyInventory("기록 없음");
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
                GUI.Label(row,RecordName(RecordAt(i)),recordLabel);
                GUI.color=Color.white;
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))selectedRecord=i;
            }

            var preview=new Rect(773,125,348,348*pageHeight/800);
            if(GUI.Button(preview,GUIContent.none,GUIStyle.none)||DrawActionButton("상세보기"))OpenRecord();
            if(e.type!=EventType.Repaint)return;
            DrawRecordPreview(RecordAt(selectedRecord),preview);
        }

        void DrawRecordPreview(RecordId id,Rect preview){
            if(id==RecordId.Letter)GUI.DrawTexture(preview,letter,ScaleMode.ScaleToFit);
            else if(SheetArt(id) is Texture2D art)GUI.DrawTexture(preview,art,ScaleMode.ScaleToFit);
            else{
                var previous=GUI.matrix;
                GUI.matrix=previous*Matrix4x4.TRS(preview.position,Quaternion.identity,Vector3.one*(preview.width/800));
                if(id==RecordId.RoomOrder)DrawOrderNote(0);
                else if(id==RecordId.ParkJournal)DrawParkJournal(0);
                else DrawLabPage(id==RecordId.Reagents?0:1,0);
                GUI.matrix=previous;
            }
        }
    }
}

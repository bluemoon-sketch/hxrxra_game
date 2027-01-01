using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Save stable IDs in discovery order, independently of puzzle completion.
        enum RecordId { Letter, Reagents, Study, Appeal, DutyLog, PharmacyNote, TrialReport, GuardPhoto, MedicineMemo, SurgeonNotice, TrialRecruitment, VisitingNotice, MissingSuhyeon, ParkJournal, RoomOrder, LeeDraft, ChildDrawing, FigureBook, BloodReport }
        Transform clinicBoard;
        readonly List<(RecordId id,MeshFilter paper,GameObject glow)> clinicNotices=new();
        Texture2D surgeonNotice,surgeonProfile;
        Texture2D trialRecruitment,visitingNotice,missingSuhyeon;
        // After a Unity script reload a missing texture can still have a managed wrapper.
        static Texture2D WardArt(ref Texture2D art,string name){
            if(!art)art=Resources.Load<Texture2D>("WardClutter/"+name);
            return art;
        }
        Texture2D SurgeonProfile=>WardArt(ref surgeonProfile,"KangProfile");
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
                RecordId.RoomOrder=>ArrivalDialogue.Scene.RoomOrder,
                RecordId.LeeDraft=>ArrivalDialogue.Scene.LeeDraft,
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
                if(entry.FiguresCleared)records.Add(RecordId.LeeDraft);
            }
            if(entry.EnteredTreatment)records.Add(RecordId.BloodReport);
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

        static string RecordName(RecordId id)=>GameText.T(id switch{
            RecordId.TrialRecruitment=>"임상시험 참여자 모집",
            RecordId.VisitingNotice=>"보호자 면회 제한 안내",
            RecordId.MissingSuhyeon=>GameText.Get("record.flyer.name"),
            RecordId.ParkJournal=>"박정호의 수기",
            RecordId.RoomOrder=>"서형철의 수기",
            RecordId.LeeDraft=>"이승민의 편지 초안",
            RecordId.BloodReport=>"이식 경과 보고서",
            RecordId.Letter=>"박정호의 편지",
            RecordId.Reagents=>labTitles[0],
            RecordId.Study=>labTitles[1],
            RecordId.Appeal=>"서종현의 이메일 사본",
            RecordId.DutyLog=>"당직 일지",
            RecordId.GuardPhoto=>GameText.Get("record.guard.name"),
            RecordId.MedicineMemo=>GameText.Get("record.memo.name"),
            RecordId.PharmacyNote=>"약국 쪽지",
            RecordId.TrialReport=>"무단 임상시험 신고서",
            RecordId.SurgeonNotice=>"강현석 과장 부임 안내",
            _=>throw new System.ArgumentOutOfRangeException(nameof(id))
        });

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
            void Post(RecordId id,float x,float y,float width,float tilt,bool profile=false){
                var art=profile?SurgeonProfile:SheetArt(id);
                if(!art){
                    Debug.LogWarning($"Missing 2F notice artwork for {id}",this);
                    return;
                }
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
            Post(RecordId.SurgeonNotice,.125f,.39f,.278f,-1,profile:true);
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
            if(BackPressed(k)){CloseBoard();return;}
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
                pageScroll=0;
                openSheet=id;
                hoveredPaper=null;
            }
        }

        void DrawSurgeonNotice(){
            GUI.DrawTexture(new Rect(128,22,478,676),SheetArt(RecordId.SurgeonNotice),ScaleMode.ScaleToFit);
            GUI.DrawTexture(new Rect(618,22,478,676),SurgeonProfile,ScaleMode.ScaleToFit);
        }

        Texture2D SheetArt(RecordId id)=>id switch{
            RecordId.SurgeonNotice=>WardArt(ref surgeonNotice,"KangNotice"),
            RecordId.TrialRecruitment=>WardArt(ref trialRecruitment,"TrialRecruitment"),
            RecordId.VisitingNotice=>WardArt(ref visitingNotice,"VisitingNotice"),
            RecordId.MissingSuhyeon=>WardArt(ref missingSuhyeon,"MissingSuhyeon"),
            RecordId.DutyLog=>dutyArt,
            RecordId.GuardPhoto=>rosterArt,
            RecordId.MedicineMemo=>GameText.Language==0?localizedPrint.Read(medicineMemo):medicineMemo,
            RecordId.PharmacyNote=>pharmacyNoteArt,
            RecordId.TrialReport=>trialReport,
            RecordId.Appeal=>appealArt,
            _=>null
        };
        Transform orderNote,leeDraft;
        internal void PrepareOrderNote(Transform room){
            PrepareFilmRoom(room);
            orderNote=PrepareClinicNote(room.Find("Film review/LabPapers"),RecordId.RoomOrder);
        }

        Transform PrepareClinicNote(Transform paper,RecordId id){
            paper.gameObject.SetActive(!records.Contains(id));
            var glow=PickupSparkle(paper,paper.position,true);
            glow.transform.localScale*=.64f;
            glow.transform.localPosition=Vector3.up*.055f;
            return paper;
        }

        void FindClinicNote(Transform paper,RecordId id){
            if(level!=1||!paper||!paper.gameObject.activeInHierarchy)return;
            var from=player.transform.position+Vector3.up*1.36f;
            var to=paper.position+Vector3.up*.04f;
            if((to-from).sqrMagnitude<1.55f*1.55f&&!Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))
                Offer(FocusKind.Sheet,paper,(int)id);
        }

        static readonly string[] leeDraftLines={
            "<b>외과 강현석 과장님께</b>",
            "",
            "남궁후 이사장님의 지시에 따라 이번 임상시험에서",
            "유의미한 변이가 확인된 대상자 명단을 전달드립니다.",
            "",
            "해당 부위의 조직 적출을 부탁드립니다.",
            "수술 일정이 정해지면 제게 알려 주십시오.",
            "이사장님께는 제가 보고드리겠습니다.",
            "",
            "추신 : 명단에는 미성년 대상자도 몇 명 포함되어 있습니다.",
            "이 아이들만이라도 수술을 보류할 수 없겠습니까?"
        };

        static readonly string[] orderRooms={"내시경 회복실","제2내시경실","신경과","흉부외과","초음파실","특수촬영실"};
        static readonly string[] orderLines={
            "요즘 자꾸 의식을 잃습니다.",
            "요즘은 내 이름조차 기억나지 않습니다.",
            "난 언제부터 이곳의 희생양이 된 것일까요.",
            "",
            "3·4층 병동의 흉악한 괴물들이 더 이상 접근하지 못하도록",
            "엘리베이터와 계단 출입구를 폐쇄하고,",
            "관리자 권한은 전부 초기화했습니다.",
            "",
            "이 순간에도 내 몸은 점점 변형되고 있습니다.",
            "이성을 완전히 잃기까지 시간이 얼마 남지 않았을 테지요.",
            "그 전에 병원 입구를 폐쇄해야만 합니다.",
            "",
            "실험체 <b>VX-254443</b>을 없애야만 모든 것이 끝납니다.",
            "하지만 나에게는 그럴 시간도, 그럴 용기도 부족했습니다.",
            "",
            "이 병원에서 벌어지는 일들이 절대 은폐되어선 안 됩니다.",
            "반드시 외부에 알려져야만 합니다.",
            "하지만 그보다 더 두려운 건 실험체들입니다.",
            "단 한 놈이라도 빠져나간다면",
            "그때부터는 피해가 걷잡을 수 없이 확산될 것입니다.",
            "놈들을 가두려면 병원 전체가 수용소가 되어야만 합니다.",
            "",
            "이 글을 읽는 당신이 실험체들을 뚫고",
            "암호를 해독해 더 깊이 들어갈 수 있다면,",
            "실험체 <b>VX-254443</b>을 제거하고",
            "이 악몽을 끝낼지도 모르겠군요.",
            "아니, 반드시 그러길 바랍니다.",
            "",
            "관리자 권한에 대한 힌트를",
            "각 방에 문양으로 새겨 놓았습니다.",
            "아래 순서대로 조사하십시오."
        };
        const float orderTop=104,orderListGap=18,orderRoomStep=40;
        static float OrderLineStep(string line)=>line.Length==0?20:36;
        static readonly float orderPageHeight=MeasureOrderPage();
        static float MeasureOrderPage(){
            float height=orderTop+orderListGap+orderRooms.Length*orderRoomStep+62;
            foreach(var line in orderLines)height+=OrderLineStep(line);
            return height;
        }
        [System.NonSerialized] GUIStyle orderInk;
        Texture2D leeDraftDoodle;
        // The recall zoom and highlight use the same paper coordinates as the inventory.
        void DrawTranslatedBloodReport(float scroll,float highlight){
            var ink=new Color(.075f,.14f,.23f);
            var green=new Color(.07f,.24f,.22f);
            void Print(float x,float y,float w,float h,string text,int size,bool heading=false){
                orderInk.fontSize=size;
                orderInk.wordWrap=h>36;
                orderInk.alignment=orderInk.wordWrap?TextAnchor.UpperLeft:TextAnchor.MiddleLeft;
                HospitalHud.OptionText(new Rect(x,y-scroll,w,h),heading?"<b>"+text+"</b>":text,orderInk,heading?green:ink);
            }
            void Heading(int y,string text)=>Print(62,y,676,36,text,22,true);
            void Body(int y,int height,string text)=>Print(62,y,676,height,text,20);
            Print(86,21,380,36,GameText.Get("ward.report.department"),18,true);
            Print(484,21,254,36,GameText.T("내과 전문의  이승민"),17);
            Print(62,96,676,42,RecordName(RecordId.BloodReport),29,true);
            Print(62,154,374,36,GameText.Get("ward.report.ref"),19);
            Print(466,154,272,36,GameText.Get("ward.report.date"),19);
            SafeRect(new Rect(62,204-scroll,676,1),new Color(.07f,.24f,.22f,.45f));
            Heading(224,GameText.Get("ward.report.course"));
            Body(266,106,GameText.Get("ward.report.graft"));
            Heading(390,GameText.Get("ward.report.analysis"));
            const string subject="<b>ES-"+ponyeoTrialNumber+"</b>";
            if(highlight>0){
                orderInk.fontSize=20;
                float width=orderInk.CalcSize(new GUIContent(subject)).x;
                SafeRect(new Rect(58,431-scroll,(width+8)*highlight,27),new Color(1,.78f,.16f,.78f));
            }
            Body(432,65,GameText.Format("ward.report.serum",subject));
            Body(500,51,GameText.Get("ward.report.survival"));
            Heading(556,GameText.Get("ward.report.followup"));
            Body(598,85,GameText.Get("ward.report.relapse"));
            Heading(688,GameText.Get("ward.report.plan"));
            Body(730,66,GameText.Get("ward.report.supply"));
            Body(798,60,GameText.Format("ward.report.source",subject));
            orderInk.wordWrap=false;
            orderInk.alignment=TextAnchor.MiddleLeft;
        }

        void DrawClinicNote(RecordId id,float scroll,float highlight=0){
            orderInk??=new GUIStyle(style){
                alignment=TextAnchor.MiddleLeft,wordWrap=false,richText=true,padding=new RectOffset()
            };
            orderInk.font=GameFonts.Current;
            if(id==RecordId.BloodReport&&GameText.Language!=0){
                GUI.DrawTexture(new Rect(0,-scroll,800,pageHeight),labPaper);
                DrawTranslatedBloodReport(scroll,highlight);
                return;
            }
            bool draft=id==RecordId.LeeDraft;
            // Extend only the paper between the hospital header and the round seal.
            if(id!=RecordId.RoomOrder)GUI.DrawTexture(new Rect(0,-scroll,800,pageHeight),labPaper);
            else{
                const float header=90,footer=166;
                const float headUV=header/pageHeight,footUV=footer/pageHeight;
                GUI.DrawTextureWithTexCoords(new Rect(0,-scroll,800,header),labPaper,new Rect(0,1-headUV,1,headUV));
                GUI.DrawTextureWithTexCoords(new Rect(0,header-scroll,800,orderPageHeight-header-footer),
                    labPaper,new Rect(0,footUV,1,1-headUV-footUV));
                GUI.DrawTextureWithTexCoords(new Rect(0,orderPageHeight-footer-scroll,800,footer),labPaper,new Rect(0,0,1,footUV));
            }
            void Line(float x,float y,string text,int size,Color color){
                orderInk.fontSize=size;
                GUI.color=color;
                HospitalHud.Label(new Rect(x,y-scroll,800-x-46,36),text,orderInk);
            }
            var ink=new Color(.075f,.14f,.23f);
            var green=new Color(.07f,.24f,.22f);
            Line(86,21,id==RecordId.BloodReport?"<b>명숙 종합병원 내과</b>":"<b>명숙 종합병원</b>",19,green);
            Line(484,21,"<b>작성자</b>",19,green);
            Line(564,21,id==RecordId.RoomOrder?"내과 전문의  서형철":"내과 전문의  이승민",19,ink);
            if(id==RecordId.BloodReport){
                const string printedSubjectId="<color=#000000><b>ES-"+ponyeoTrialNumber+"</b></color>";
                Line(62,96,"<b>이식 경과 보고서</b>",31,green);
                Line(62,154,"<b>관리번호</b>    VX-254443",19,ink);
                Line(466,154,"<b>작성일</b>    2027년 5월 12일",19,ink);
                GUI.color=Color.white;
                SafeRect(new Rect(62,204-scroll,676,1),new Color(.07f,.24f,.22f,.45f));
                Line(62,224,"<b>1. 이식 후 경과</b>",22,green);
                Line(62,266,"이식 조직의 생착 상태는 양호함.",21,ink);
                Line(62,300,"일부 환자에서 이식 조직의 손상 소견 없이",21,ink);
                Line(62,334,"다발성 장기 기능 저하가 관찰됨.",21,ink);
                Line(62,390,"<b>2. 혈액 검체 분석 결과</b>",22,green);
                if(highlight>0){
                    GUI.color=Color.white;
                    orderInk.fontSize=21;
                    float width=orderInk.CalcSize(new GUIContent(printedSubjectId)).x;
                    SafeRect(new Rect(58,437-scroll,(width+8)*highlight,27),new Color(1,.78f,.16f,.78f));
                }
                Line(62,432,printedSubjectId+"<color=#13243B>의 혈청에서 VX-254443 유래 이식 조직의</color>",21,Color.white);
                Line(62,466,"분비물에 대한 중화항체가 확인됨.",21,ink);
                Line(62,500,"보고일 기준 해당 항체 투여군의 생존율은 80% 이상임.",21,ink);
                Line(62,556,"<b>3. 추적 관찰 결과</b>",22,green);
                Line(62,598,"항체 투여 6개월 후 혈중 항체 농도 감소에 따라 증상이 재발함.",21,ink);
                Line(62,632,"재투여 후 동일한 호전 양상이 관찰됨.",21,ink);
                Line(62,688,"<b>4. 소견 및 조치</b>",22,green);
                Line(62,730,"이식 조직이 잔존하는 동안 환자의 생명 유지를 위해 해당 항체의",21,ink);
                Line(62,764,"지속적인 공급이 필요할 것으로 판단됨.",21,ink);
                Line(62,798,"<color=#13243B>현재까지 확인된 항체 공급원은 </color>"+printedSubjectId+"<color=#13243B> 1인에 한함.</color>",21,Color.white);
                GUI.color=Color.white;
                return;
            }
            float top=orderTop;
            foreach(var line in draft?leeDraftLines:orderLines){
                if(line.Length!=0)Line(62,top,line,23,ink);
                top+=draft?(line.Length==0?27:40):OrderLineStep(line);
            }
            if(draft){
                GUI.color=Color.white;
                if(!leeDraftDoodle)leeDraftDoodle=Resources.Load<Texture2D>("WardClutter/LeeDraftDoodle");
                GUI.DrawTexture(new Rect(58,top+34-scroll,684,456),leeDraftDoodle,ScaleMode.ScaleToFit);
                return;
            }
            top+=orderListGap;
            for(int i=0;i<orderRooms.Length;i++){
                Line(82,top,$"{i+1}.",21,ink);
                Line(126,top,$"<b>{orderRooms[i]}</b>",25,ink);
                top+=orderRoomStep;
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
            if(id==RecordId.FigureBook){
                Resume(false);
                ReadFigureBook();
                return;
            }
            // The framed picture uses the sheet viewer but belongs only in the gallery.
            if(id==RecordId.ChildDrawing){
                Resume(false);
                CollectChildDrawing();
                return;
            }
            if(id==RecordId.GuardPhoto){
                Resume(false);
                return;
            }
            var reaction=records.Contains(id)?null:SheetReaction(id);
            RegisterRecord(id);
            if(id is RecordId.RoomOrder or RecordId.LeeDraft){
                (id==RecordId.LeeDraft?leeDraft:orderNote).gameObject.SetActive(false);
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
                if(id==RecordId.LeeDraft)StartCoroutine(RevealChildDrawing());
                if(ViewingBoard)player.SetPlayerVisible(false);
            }
        }

        void OpenRecord(){
            if(records.Count==0)return;
            var id=RecordAt(selectedRecord);
            if(id==RecordId.Letter){pageScroll=0;recordLetterOpen=true;}
            else if((id is RecordId.ParkJournal or RecordId.RoomOrder or RecordId.LeeDraft or RecordId.BloodReport)||SheetArt(id)){
                pageScroll=0;
                openSheet=id;
            }
            else ReadLabSheet(id==RecordId.Reagents?0:1);
        }

        void HandleRecords(Keyboard k){
            if(k.leftArrowKey.wasPressedThisFrame&&scopeView!=ScopeView.Pin){SelectInventoryTab(InventoryTab.Items);return;}
            if(k.rightArrowKey.wasPressedThisFrame&&scopeView!=ScopeView.Pin){SelectInventoryTab(InventoryTab.Keys);return;}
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

        [System.NonSerialized] Texture2D inventoryTabIcons;
        [System.NonSerialized] GUIStyle inventoryTabLabel;
        void DrawInventoryTabs(){
            if(!inventoryTabIcons)inventoryTabIcons=Resources.Load<Texture2D>("InventoryTabIcons");
            const float iconSize=32,labelScale=.85f;
            inventoryTabLabel??=new GUIStyle(title){fontSize=Mathf.RoundToInt(title.fontSize*labelScale)};
            float labelOffset=inventoryTabIcons?iconSize+9:0;
            float x=86;
            void Tab(InventoryTab tab,string label){
                float width=tab==InventoryTab.Gallery?130:86;
                if(GameText.Language!=0)width=Mathf.Max(width,inventoryTabLabel.CalcSize(new GUIContent(label)).x+8);
                var rect=new Rect(x,103,width+labelOffset,58);
                x=rect.xMax+40;
                bool active=inventoryTab==tab;
                Color tint=active||rect.Contains(Event.current.mousePosition)?rose:new Color(.59f,.66f,.69f);
                if(inventoryTabIcons){
                    // Four equal cells in InventoryTab order.
                    GUI.color=tint;
                    var icon=new Rect(rect.x,rect.center.y-iconSize*.5f,iconSize,iconSize);
                    GUI.DrawTextureWithTexCoords(icon,inventoryTabIcons,new Rect((int)tab*.25f,0,.25f,1));
                }
                GUI.color=active?Color.white:tint;
                HospitalHud.Label(new Rect(rect.x+labelOffset,rect.y,width,rect.height),label,inventoryTabLabel);
                GUI.color=Color.white;
                if(active)DrawMenuBrush(new Rect(rect.x-3,rect.yMax-3.5f,labelOffset+width*labelScale+6,12));
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))SelectInventoryTab(tab);
            }
            if(scopeView!=ScopeView.Pin)Tab(InventoryTab.Items,GameText.Get("ui.items"));
            Tab(InventoryTab.Records,GameText.Get("ui.records"));
            if(scopeView==ScopeView.Pin)return;
            Tab(InventoryTab.Keys,GameText.Get("ui.keys"));
            Tab(InventoryTab.Gallery,GameText.Get("ui.gallery"));
        }

        void UpdateOpenSheet(Keyboard k){
            if(BackPressed(k))CloseSheet();
            else if(openSheet==RecordId.MissingSuhyeon)ScrollText(k,GameText.Language==0?FlyerHeight-FlyerWindow:flyerScrollLimit);
            else if(HasReading(openSheet.Value))ScrollText(k,readingLimit);
            else if(openSheet==RecordId.TrialReport)ScrollReadingPage(k,trialReport);
            else if(openSheet is RecordId.ParkJournal or RecordId.RoomOrder or RecordId.LeeDraft or RecordId.BloodReport)ScrollReadingPage(k);
        }

        void DrawOpenSheet(){
            SafeRect(uiBounds,new Color(.006f,.009f,.008f,.86f));
            if(DrawTranslatedRecord(openSheet.Value)){DrawSafeExit();return;}
            if(GameText.Language!=0&&openSheet is RecordId.GuardPhoto or RecordId.MedicineMemo){
                var original=SheetArt(openSheet.Value);
                bool wide=openSheet==RecordId.GuardPhoto;
                GUI.DrawTexture(wide?new Rect(30,93,443,565):new Rect(132,40,448,640),wide?original:localizedPrint.OriginalMemo(original),ScaleMode.ScaleToFit);
                GUI.DrawTexture(wide?new Rect(496,93,754,565):new Rect(612,40,448,640),localizedPrint.Read(original),ScaleMode.ScaleToFit);
            }
            else if(GameText.Language!=0&&openSheet==RecordId.MissingSuhyeon)
                GUI.DrawTexture(new Rect(64,35,470,650),SheetArt(openSheet.Value),ScaleMode.ScaleToFit);
            else if(openSheet==RecordId.TrialReport)DrawReadingPage(trialReport);
            else if(openSheet is RecordId.ParkJournal or RecordId.RoomOrder or RecordId.LeeDraft or RecordId.BloodReport)DrawReadingPage();
            else if(openSheet==RecordId.SurgeonNotice)DrawSurgeonNotice();
            else if(openSheet==RecordId.ChildDrawing)GUI.DrawTexture(new Rect(160,40,960,640),ChildDrawing,ScaleMode.ScaleToFit);
            else if(openSheet==RecordId.FigureBook){
                GUI.DrawTexture(GameText.Language==0?new Rect(148,32,984,656):new Rect(205,32,870,580),figurePage,ScaleMode.ScaleToFit);
                DrawSketchCaption(figurePage.name switch{
                    "TraitorSketch"=>"배신자를 찾아!","ScapegoatSketch"=>"희생양을 찾아!",_=>"나를 찾아 봐!"
                });
            }
            else if(openSheet==RecordId.GuardPhoto)GUI.DrawTexture(new Rect(160,44,960,640),rosterArt,ScaleMode.ScaleToFit);
            else GUI.DrawTexture(new Rect(350,12,580,696),SheetArt(openSheet.Value),ScaleMode.ScaleToFit);
            var exit=DrawSafeExit();
            if(openSheet==RecordId.MissingSuhyeon){
                if(GameText.Language==0)DrawMissingFlyerText(exit);
                else DrawTranslatedFlyer();
            }
        }

        static readonly string[] flyerLines={
            "김수현 (여, 24세)", "",
            "10월 8일 오전 11시경", "본원에서 검사를 받기 위해", "방문한 이후 연락이", "두절되었습니다.", "",
            "마지막으로 확인된 장소는", "2층 채혈실 앞입니다.", "",
            "회색 후드티와 검은색 바지를", "입고 있었으며 왼쪽 손목에", "작은 화상 자국이 있습니다.", "",
            "사소한 정보라도 좋습니다.", "목격하신 분은 꼭", "연락 부탁드립니다.", "",
            "원내 무단 게시물 금지.", "즉시 철거 바랍니다."
        };
        float flyerScrollLimit;
        static readonly string[] translatedFlyer={
            "record.flyer.person","record.flyer.visit","record.flyer.last",
            "record.flyer.appearance","record.flyer.plea","record.flyer.warning"
        };
        readonly float[] paragraphHeights=new float[translatedFlyer.Length];
        readonly GUIContent flyerMeasure=new();
        void DrawTranslatedFlyer(){
            flyerText??=new GUIStyle(style){font=GameFonts.Current,fontSize=21,padding=new RectOffset()};
            flyerHeading??=new GUIStyle(flyerText){fontStyle=FontStyle.Bold};
            flyerText.wordWrap=flyerHeading.wordWrap=true;
            flyerText.alignment=flyerHeading.alignment=TextAnchor.UpperLeft;
            flyerHeading.fontSize=29;
            var view=new Rect(584,161,588,498);
            OptionText(new Rect(view.x,85,view.width,66),GameText.Get("record.flyer.title"),flyerHeading,Color.white);
            SafeRect(new Rect(view.x,138,view.width,1),silverRule);
            flyerHeading.fontSize=24;
            float total=0;
            for(int i=0;i<translatedFlyer.Length;i++){
                flyerMeasure.text=GameText.Get(translatedFlyer[i]);
                paragraphHeights[i]=Mathf.Ceil((i==0?flyerHeading:flyerText).CalcHeight(flyerMeasure,view.width))+4;
                total+=paragraphHeights[i]+(i==0?0:16);
            }
            flyerScrollLimit=Mathf.Max(0,total-view.height);
            if(Event.current.type==EventType.ScrollWheel&&flyerScrollLimit>0){
                pageScroll+=Event.current.delta.y*FlyerLine;
                Event.current.Use();
            }
            pageScroll=DrawPageScroll(new Rect(view.xMax+12,view.y,27,view.height),pageScroll,total);
            GUI.BeginGroup(view);
            float y=-pageScroll;
            for(int i=0;i<translatedFlyer.Length;i++){
                bool warning=i==translatedFlyer.Length-1;
                if(warning)SafeRect(new Rect(0,y-9,view.width,1),silverRule);
                OptionText(new Rect(0,y,view.width,paragraphHeights[i]),GameText.Get(translatedFlyer[i]),
                    i==0?flyerHeading:flyerText,warning?rose:Color.white);
                y+=paragraphHeights[i]+16;
            }
            GUI.EndGroup();
        }
        const float FlyerWindow=420,FlyerLine=32,FlyerGap=18;
        static float FlyerHeight{
            get{
                float height=0;
                foreach(var line in flyerLines)height+=line.Length==0?FlyerGap:FlyerLine;
                return height;
            }
        }
        [System.NonSerialized] GUIStyle flyerHeading,flyerText;
        void DrawMissingFlyerText(Rect exit){
            flyerText??=new GUIStyle(style){
                font=GameFonts.Current,fontSize=21,padding=new RectOffset(),
                alignment=TextAnchor.MiddleLeft,wordWrap=false
            };
            flyerHeading??=new GUIStyle(flyerText){fontSize=25,fontStyle=FontStyle.Bold};
            // The centered A4 sheet ends at x = 886 in the 1280-wide reference layout.
            float left=Mathf.Max(916,exit.xMax-388);
            var view=new Rect(left,exit.yMax+100,exit.xMax-left-30,FlyerWindow);
            OptionText(new Rect(left,view.y-74,view.width,40),"제 동생을 찾습니다.",flyerHeading,Color.white);
            SafeRect(new Rect(left,view.y-20,exit.xMax-left,1),new Color(1,1,1,.55f));
            var e=Event.current;
            if(e.type==EventType.ScrollWheel){
                pageScroll+=e.delta.y*FlyerLine;
                e.Use();
            }
            var track=new Rect(exit.xMax-24,view.y,24,view.height);
            pageScroll=PageSlider(track,pageScroll,FlyerHeight,out var handle);
            float x=track.center.x;
            SafeRect(new Rect(x-1,track.y,2,track.height),silverRule);
            SafeRect(new Rect(x-3,handle.y,6,handle.height),track.Contains(e.mousePosition)?Color.white:rose);
            for(int i=-1;i<=1;i++)SafeRect(new Rect(x-3,handle.center.y+i*4,6,1),new Color(.2f,.1f,.12f));
            GUI.BeginGroup(view);
            float y=-pageScroll;
            for(int i=0;i<flyerLines.Length;i++){
                if(flyerLines[i].Length==0){y+=FlyerGap;continue;}
                var color=i>=flyerLines.Length-2?rose:Color.white;
                OptionText(new Rect(0,y,view.width,FlyerLine),flyerLines[i],i==0?flyerHeading:flyerText,color);
                y+=FlyerLine;
            }
            GUI.EndGroup();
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
                HospitalHud.Label(row,RecordName(RecordAt(i)),recordLabel);
                GUI.color=Color.white;
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))selectedRecord=i;
            }

            // Keep the preview and its hit area below even the longest localized tab row.
            var preview=new Rect(773,list.y,348,348*pageHeight/800);
            if(GUI.Button(preview,GUIContent.none,GUIStyle.none)||DrawActionButton(GameText.Get("ui.details")))OpenRecord();
            if(e.type!=EventType.Repaint)return;
            DrawRecordPreview(RecordAt(selectedRecord),preview);
        }

        void DrawRecordPreview(RecordId id,Rect preview){
            if(id==RecordId.Letter)GUI.DrawTexture(preview,letter,ScaleMode.ScaleToFit);
            else if(SheetArt(id) is Texture2D art)GUI.DrawTexture(preview,localizedPrint.Read(art),ScaleMode.ScaleToFit);
            else if(HasReading(id)){
                GUI.DrawTexture(preview,labPaper,ScaleMode.ScaleToFit);
                SafeText(new Rect(preview.x+preview.width*.17f,preview.y,preview.width*.66f,preview.height),
                    RecordName(id),Mathf.Max(1,(int)(preview.width*.07f)),new Color(.07f,.19f,.21f));
            }
            else{
                var previous=GUI.matrix;
                float scale=preview.width/800;
                if(id==RecordId.RoomOrder){
                    scale=Mathf.Min(scale,preview.height/orderPageHeight);
                    preview.x=preview.center.x-400*scale;
                }
                GUI.matrix=previous*Matrix4x4.TRS(preview.position,Quaternion.identity,Vector3.one*scale);
                if(id is RecordId.RoomOrder or RecordId.LeeDraft or RecordId.BloodReport)DrawClinicNote(id,0);
                else if(id==RecordId.ParkJournal)DrawParkJournal(0);
                else DrawLabPage(id==RecordId.Reagents?0:1,0);
                GUI.matrix=previous;
            }
        }
    }
}

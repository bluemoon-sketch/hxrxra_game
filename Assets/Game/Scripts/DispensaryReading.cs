using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly string[] labTitles={"조제실 약품 일람","철제 기구의 산화철 제거 연구"};
        // Indexed by Reagent. The names on the bottles and in the register must agree.
        static readonly (string name,string english,string description)[] reagents={
            ("구연산","Citric Acid","감귤류에서 볼 수 있는 유기산이다. 물에 녹으면 산성을 띠며, 금속 표면의 적갈색 산화물이 용액으로 녹아 나오는 데 도움을 준다."),
            ("글리세린","Glycerin","무색의 끈끈한 액체다. 공기 중의 수분을 끌어당기는 성질이 있어 제제의 수분을 유지하는 데 쓰인다."),
            ("증류수","Distilled Water","물을 증발시킨 뒤 수증기를 식혀 얻는다. 녹아 있던 무기염이 적어 여러 물질을 녹여 관찰할 때 바탕이 되는 용매다."),
            ("포도당","Glucose","물에 잘 녹는 흰색 결정성 분말이다. 단당류의 하나로, 세포에서 에너지를 얻는 데 쓰인다."),
            ("전분","Starch","식물이 양분을 저장하는 형태의 다당류다. 찬물에는 잘 녹지 않는다. 가루약을 정제로 만들 때 부형제로 쓰인다."),
            ("에데트산이나트륨","Disodium EDTA","금속 이온을 여러 지점에서 감싸 안정한 화합물을 만드는 킬레이트제다. 용액 속의 철 이온을 붙잡는 데 쓰인다.")
        };
        static readonly (Reagent id,string role)[] study={
            (Reagent.Water,"다른 두 약품을 녹이는 데 쓴다."),
            (Reagent.Citrate,"철제 기구 표면에 붙은 녹을 녹인다."),
            (Reagent.Edta,"녹에서 나온 철 이온을 붙잡는다.")
        };
        static readonly string studyMixture=string.Join("  +  ",System.Array.ConvertAll(study,entry=>reagents[(int)entry.id].name));

        enum LabView { None, Sheet, Bottle, Mix, Insert }
        LabView labView;
        float pageScroll;
        const float pageHeight=1060,windowHeight=648;
        Texture2D labScrollArt,worktop;
        RenderTexture trayImage;
        Material trayLight;
        [System.NonSerialized] GUIStyle sheetText,scrollHandle;

        void ReadLabSheet(int page){
            if(!InventoryOpen&&!lab.Filed&&!HasRustyExamKey)return;
            labSlot=page;
            pageScroll=0;
            labView=LabView.Sheet;
        }
        void UpdateLabView(Keyboard k){
            if(BackPressed(k)){CloseLabView();return;}
            if(labView==LabView.Sheet){
                if(GameText.Language!=0)ScrollText(k,readingLimit);
                else ScrollReadingPage(k);
                return;
            }
            if(Down(Key.E)||k.enterKey.wasPressedThisFrame)ConfirmLabView();
        }

        void CloseLabView(){
            ReleaseTray();
            bool file=labView==LabView.Sheet&&!lab.Marked(labSlot);
            labView=LabView.None;
            resumeFrame=Time.frameCount;
            if(InventoryOpen)return;
            Resume(false);
            if(!file)return;
            lab.Select(labSlot,HasRustyExamKey);
            RegisterRecord(labSlot==0?RecordId.Reagents:RecordId.Study);
            SaveLab();
            if(lab.Filed)opening.Begin(player,ArrivalDialogue.Scene.LabNotes);
        }

        void ConfirmLabView(){
            switch(labView){
                case LabView.Bottle:
                    lab.Select(labSlot,HasRustyExamKey);
                    SaveLab();
                    CloseLabView();
                    break;
                case LabView.Mix:
                    if(lab.Correct){ReleaseTray();labView=LabView.Insert;break;}
                    lab.Select(basin,HasRustyExamKey);
                    SaveLab();
                    CloseLabView();
                    opening.Begin(player,ArrivalDialogue.Scene.LabRetry);
                    break;
                case LabView.Insert:
                    CloseLabView();
                    StartCoroutine(DipExamKey());
                    break;
            }
        }

        void ReleaseTray(){
            if(trayImage)RenderTexture.ReleaseTemporary(trayImage);
            trayImage=null;
        }
        // One still per interaction. Selected bottles may be inactive on the shelf.
        void RenderTray(){
            if(trayImage&&trayImage.IsCreated())return;
            ReleaseTray();
            if(!worktop)worktop=Resources.Load<Texture2D>("Dispensary/Worktop");
            if(!trayLight)trayLight=sceneAssets.Own(new Material(Resources.Load<Shader>("Dispensary/Tray")));
            trayImage=RenderTexture.GetTemporary(1920,750,24,RenderTextureFormat.ARGB32);
            trayImage.filterMode=FilterMode.Bilinear;
            var proj=GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0,1280,-36,464,.01f,2000),true);
            var view=Matrix4x4.TRS(new Vector3(0,0,-900),Quaternion.identity,new Vector3(1,1,-1));
            using var cmd=new CommandBuffer{name="Dispensary worktop"};
            cmd.SetRenderTarget(trayImage);
            cmd.ClearRenderTarget(true,true,Color.clear);
            var props=new MaterialPropertyBlock();
            void Place(int slot,float x,float scale,float tilt){
                var pivot=labProps[slot];
                var part=pivot.GetComponentInChildren<MeshFilter>(true);
                var local=pivot.worldToLocalMatrix*part.transform.localToWorldMatrix;
                var facing=Matrix4x4.Rotate(Quaternion.Euler(-tilt,0,0))*local;
                float radius=local.MultiplyVector(part.sharedMesh.bounds.extents).magnitude;
                var model=Matrix4x4.TRS(new Vector3(x,0,0),Quaternion.identity,Vector3.one*scale)*facing;
                var mat=part.GetComponent<MeshRenderer>().sharedMaterial;
                props.SetTexture("_MainTex",mat.GetTexture("_BaseMap"));
                props.SetMatrix("_ObjectToClip",proj*view*model);
                props.SetMatrix("_Orientation",facing);
                props.SetMatrix("_ToScreen",proj*view);
                props.SetVector("_Foot",new Vector4(x,0,scale*radius*(slot==basin?.63f:.46f),slot==basin?.3f:.15f));
                cmd.DrawProcedural(Matrix4x4.identity,trayLight,0,MeshTopology.Triangles,6,1,props);
                cmd.DrawMesh(part.sharedMesh,Matrix4x4.identity,trayLight,0,1,props);
            }
            if(labView==LabView.Insert)Place(basin,640,1080,19);
            else if(labView==LabView.Bottle)Place(labSlot,640,1540,8);
            else {
                int column=0;
                for(int i=0;i<reagents.Length;i++)
                    if(lab.Has((Reagent)i))Place(firstBottle+i,TrayCenter(column++),1330,8);
            }
            Graphics.ExecuteCommandBuffer(cmd);
        }
        static float TrayCenter(int index)=>640+(index-1)*296;
        void DrugLabel(float x,int id){
            var drug=reagents[id];
            SafeText(new Rect(x-146,495,292,46),drug.name,26,Color.white);
            if(GameText.Tag!="en")SafeText(new Rect(x-146,538,292,29),drug.english,16,new Color(.7f,.82f,.8f));
        }

        void DrawLabView(){
            if(labView==LabView.Sheet){
                SafeRect(uiBounds,new Color(.006f,.011f,.014f,.81f));
                DrawSafeExit();
                if(!DrawTranslatedRecord(labSlot==0?RecordId.Reagents:RecordId.Study))DrawReadingPage();
                return;
            }
            RenderTray();
            GUI.DrawTexture(uiBounds,worktop,ScaleMode.ScaleAndCrop);
            GUI.DrawTexture(new Rect(0,0,1280,500),trayImage);
            DrawSafeExit();
            string action;
            if(labView==LabView.Bottle){
                DrugLabel(640,labSlot-firstBottle);
                action="챙기기";
            }else if(labView==LabView.Mix){
                int column=0;
                for(int i=0;i<reagents.Length;i++)if(lab.Has((Reagent)i))DrugLabel(TrayCenter(column++),i);
                action="조제하기";
            }else{
                GUI.DrawTexture(new Rect(538,112,204,204),RustyKeyIcon);
                action="열쇠 넣기";
            }
            if(DrawActionButton(action))ConfirmLabView();
        }

        float DrawPageScroll(Rect hit,float offset,float contentHeight){
            if(contentHeight<=hit.height)return 0;
            if(!labScrollArt)labScrollArt=Resources.Load<Texture2D>("Dispensary/LabScroll");
            offset=PageSlider(hit,offset,contentHeight,out var handle);
            GUI.DrawTextureWithTexCoords(new Rect(hit.center.x-7,hit.y,14,hit.height),labScrollArt,
                new Rect(297f/1024,83f/1536,58f/1024,1370f/1536));
            GUI.DrawTextureWithTexCoords(new Rect(hit.center.x-6,handle.y,12,handle.height),labScrollArt,
                new Rect(669f/1024,83f/1536,58f/1024,1370f/1536));
            return offset;
        }
        float PageSlider(Rect hit,float offset,float contentHeight,out Rect handle){
            float limit=contentHeight-hit.height;
            float handleHeight=Mathf.Max(32,hit.height*hit.height/contentHeight);
            scrollHandle??=new GUIStyle();
            scrollHandle.fixedHeight=handleHeight;
            offset=GUI.VerticalSlider(hit,Mathf.Clamp(offset,0,limit),0,limit,GUIStyle.none,scrollHandle);
            float y=hit.y+(hit.height-handleHeight)*offset/limit;
            handle=new Rect(hit.x,y,hit.width,handleHeight);
            return offset;
        }

        float ReadingHeight(Texture2D sheet)=>sheet?800f*sheet.height/sheet.width:
            openSheet==RecordId.RoomOrder?orderPageHeight:pageHeight;
        void ScrollReadingPage(Keyboard k,Texture2D sheet=null)=>
            ScrollText(k,Mathf.Max(0,ReadingHeight(sheet)-windowHeight));
        void ScrollText(Keyboard k,float limit){
            float step=(k.downArrowKey.isPressed?1:0)-(k.upArrowKey.isPressed?1:0);
            pageScroll+=step*Time.unscaledDeltaTime*440;
            if(k.pageDownKey.wasPressedThisFrame)pageScroll+=440;
            if(k.pageUpKey.wasPressedThisFrame)pageScroll-=440;
            if(k.endKey.wasPressedThisFrame)pageScroll=limit;
            if(k.homeKey.wasPressedThisFrame)pageScroll=0;
            pageScroll=Mathf.Clamp(pageScroll,0,limit);
        }
        void DrawReadingPage(Texture2D sheet=null){
            float height=ReadingHeight(sheet);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel){
                pageScroll+=e.delta.y*29;
                e.Use();
            }
            pageScroll=DrawPageScroll(new Rect(1050,36,30,windowHeight),pageScroll,height);
            GUI.BeginGroup(new Rect(240,36,800,windowHeight));
            if(sheet)GUI.DrawTexture(new Rect(0,-pageScroll,800,height),sheet);
            else if(inBloodSafe&&safeView==SafeView.Letter)DrawClinicNote(RecordId.BloodReport,pageScroll);
            else if(openSheet is RecordId.RoomOrder or RecordId.LeeDraft or RecordId.BloodReport)DrawClinicNote(openSheet.Value,pageScroll);
            else if(openSheet==RecordId.ParkJournal)DrawParkJournal(pageScroll);
            else DrawLabPage(labSlot,pageScroll);
            GUI.EndGroup();
        }

        void DrawLabPage(int page,float labScroll){
            sheetText??=new GUIStyle(style){alignment=TextAnchor.UpperLeft,wordWrap=true,padding=new RectOffset()};
            var ink=new Color(.13f,.14f,.12f);
            var green=new Color(.07f,.28f,.25f);
            var red=new Color(.69f,.075f,.055f);
            void Print(float x,float y,string text,int size,bool bold=false,Color? color=null){
                sheetText.fontSize=size;
                sheetText.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
                GUI.color=color??(bold?green:ink);
                GUI.Label(new Rect(x,y,800-x-55,102),text,sheetText);
                GUI.color=Color.white;
            }
            GUI.DrawTexture(new Rect(0,-labScroll,800,pageHeight),labPaper);
            Print(86,24-labScroll,"명숙 종합병원     약제과",18,true);
            Print(549,24-labScroll,page==0?"01    약품 관리 대장":"02    연구 보고서",18,true);
            Print(55,98-labScroll,labTitles[page],31,true);
            if(page==0){
                for(int i=0;i<reagents.Length;i++){
                    float y=172+i*136-labScroll;
                    var drug=reagents[i];
                    Print(55,y,$"{i+1:D2}    {drug.name}  ({drug.english})",22,true);
                    Print(55,y+39,drug.description,20);
                }
            }else{
                Print(55,166-labScroll,"01    결론",22,true);
                Print(55,220-labScroll,studyMixture,28,true,red);
                Print(55,285-labScroll,"이 세 가지를 섞은 용액에 철제 기구를 담그면\n표면을 문지르지 않고도 녹을 제거할 수 있다.",21);
                SafeRect(new Rect(55,387-labScroll,690,1),new Color(.07f,.28f,.25f,.42f));

                Print(55,436-labScroll,"02    세 가지 약품의 역할",22,true);
                for(int i=0;i<study.Length;i++){
                    float y=493+i*53-labScroll;
                    Print(55,y,reagents[(int)study[i].id].name,20,true,red);
                    Print(258,y,study[i].role,20);
                }
                SafeRect(new Rect(55,675-labScroll,690,1),new Color(.07f,.28f,.25f,.42f));
                Print(55,727-labScroll,"03    실험 결과",22,true);
                Print(55,785-labScroll,"물에만 담근 기구에는 녹이 대부분 남았다.\n세 가지 약품을 섞은 용액에 담그자 녹이 옅어지고\n손잡이에 새긴 관리 번호가 다시 보였다.",20);
                Print(55,907-labScroll,"다만 부식으로 깎여 나간 금속은 복원되지 않았다.",20);
            }
        }
    }
}

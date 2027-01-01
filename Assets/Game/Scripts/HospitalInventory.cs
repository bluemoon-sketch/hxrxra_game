using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public bool InventoryOpen {get;private set;}
        Texture2D inventorySlots;
        RenderTexture pawnIcon;
        const int inventoryColumns=6,itemsPerPage=inventoryColumns*4;
        enum InventoryTab { Items, Records, Keys, Gallery }
        InventoryTab inventoryTab;
        enum ItemView { EmergencyKey, Badge, Map, Chip, Torch, Crowbar, Cutters, RustyExamKey, CleanExamKey, Pawn, Cheese, ParkBadge, PharmacyKey, StorageKey, InjectionKey, Medicine, GeneratorKey, Fuse, Knight, PediatricKey, EndoscopyKey, DiamondRing, CTKey, Wallet, DressingKey, BloodDrawKey, BloodSample, TreatmentKey, OrthoKey, Syringe }
        const int startingCheese=20,cheeseHealing=50;
        int cheeseCount=startingCheese;
        Texture2D cheeseIcon;
        internal int CheeseCount=>cheeseCount;
        internal Texture2D CheeseIcon=>cheeseIcon?cheeseIcon:cheeseIcon=Resources.Load<Texture2D>("Cheese/Icon");
        Texture2D rustyKeyIcon;
        Texture2D RustyKeyIcon=>rustyKeyIcon?rustyKeyIcon:rustyKeyIcon=Resources.Load<Texture2D>("ExamKey/InventoryKey");
        readonly List<(string name,Texture2D icon,Rect uv,ItemView view)> inventory=new();
        int selectedItem;
        bool inventoryMapOpen;
        Vector2 inventoryPointer;
        [System.NonSerialized] GUIStyle itemTitle,itemBody;

        AudioClip itemPickup;
        AudioClip ItemPickupClip=>itemPickup?itemPickup:itemPickup=Resources.Load<AudioClip>("Foley/ItemPickup");
        const float itemPickupGain=.53f;
        void PlayPickupSound(){
            if(cues&&ItemPickupClip)cues.PlayOneShot(ItemPickupClip,itemPickupGain);
        }

        const string emergencyKeyName="응급실 열쇠",generatorKeyName="비상발전기실 열쇠";
        const string rustyKeyName="두껍게 녹슨 열쇠",cleanKeyName="제2 진료실 열쇠";
        const string badgeName="피가 묻은 사원증",parkBadgeName="박정호의 사원증";
        const string torchName="손전등",crowbarName="깨살 1호",cuttersName="깨살 3호";
        readonly Queue<(GUIContent name,GUIContent suffix,Texture2D icon,Rect uv,bool pawn,RecordId? record,int amount,string unit)> acquisitions=new();
        readonly GUIContent localizedPickup=new();
        float acquisitionElapsed;
        int acquisitionFrame=-1;
        Texture2D acquisitionFade;
        [System.NonSerialized] GUIStyle pickupName,pickupText,pickupHint;

        void PlayItemPickup(ItemView view,int amount=0){
            var item=InventoryItem(view);
            PlayPickupSound();
            string unit=view==ItemView.Cheese?"알":"개";
            NotifyAcquisition(item.name,item.icon,item.uv,view==ItemView.Pawn,amount:amount,unit:unit);
        }

        void NotifyAcquisition(string itemName,Texture2D icon,Rect uv,bool pawn=false,RecordId? record=null,int amount=0,string unit=null){
            char last=amount>0?unit[0]:itemName[itemName.Length-1];
            bool finalConsonant=last>='가'&&last<='힣'&&(last-'가')%28!=0;
            acquisitions.Enqueue((new GUIContent(itemName),new GUIContent(finalConsonant?"을 획득했다.":"를 획득했다."),icon,uv,pawn,record,amount,unit));
        }

        void PrepareAcquisition(){
            if(!acquisitionFade){
                const int width=256;
                acquisitionFade=sceneAssets.Own(new Texture2D(width,1,TextureFormat.RGBA32,false){
                    name="Pickup fade",wrapMode=TextureWrapMode.Clamp
                });
                for(int i=0;i<width;i++){
                    float edge=Mathf.Min(i,width-1-i)/(width-1f);
                    acquisitionFade.SetPixel(i,0,new Color(1,1,1,Mathf.Min(1,edge/.19f)*Mathf.Lerp(.92f,1,edge*2)));
                }
                acquisitionFade.Apply(false,true);
            }
            if(pickupText!=null)return;
            pickupText=new GUIStyle(style){
                font=GameFonts.Current,fontSize=19,
                padding=new RectOffset(),wordWrap=false,alignment=TextAnchor.MiddleCenter
            };
            pickupName=new GUIStyle(pickupText){fontSize=21,fontStyle=FontStyle.Bold};
            pickupHint=new GUIStyle(pickupText){fontSize=15};
        }

        // Count only visible time. Dialogue and close-ups can follow a pickup immediately.
        void DrawAcquisition(){
            if(acquisitions.Count==0||Event.current.type!=EventType.Repaint)return;
            PrepareAcquisition();
            const float duration=3f,enter=.24f,exit=.25f;
            // Only accumulate consecutive visible frames, even while the game is paused.
            if(acquisitionFrame==Time.frameCount-1)acquisitionElapsed+=Mathf.Min(Time.unscaledDeltaTime,.1f);
            acquisitionFrame=Time.frameCount;
            if(acquisitionElapsed>=duration){
                acquisitions.Dequeue();
                acquisitionElapsed=0;
                acquisitionFrame=-1;
                return;
            }

            float t=acquisitionElapsed;
            float arrive=Mathf.Clamp01(t/enter);
            float leave=Mathf.Clamp01((t-duration+exit)/exit);
            float alpha=Mathf.SmoothStep(0,1,arrive)*Mathf.SmoothStep(1,0,leave);
            float offset=-14*Mathf.Pow(1-arrive,3)-10*leave*leave;
            float hintAlpha=Mathf.SmoothStep(0,1,(t-.05f)/(enter-.05f))*Mathf.SmoothStep(1,0,leave*1.22f);
            if(alpha<=0)return;
            GUI.color=GUI.contentColor=Color.white;
            var notice=acquisitions.Peek();
            if(notice.record.HasValue)notice.name.text=RecordName(notice.record.Value);
            if(GameText.Language!=0){
                localizedPickup.text=GameText.Format("ui.acquired",GameText.T(notice.name.text)+(notice.amount>0?$" × {notice.amount}":""));
                notice.name=localizedPickup;
                notice.suffix=GUIContent.none;
            }else if(notice.amount>0){
                localizedPickup.text=$"{notice.name.text} {notice.amount}{notice.unit}";
                notice.name=localizedPickup;
            }
            float textWidth=Mathf.Min(1020,Mathf.Ceil(pickupName.CalcSize(notice.name).x));
            const float iconSize=46,gap=12;
            float suffixWidth=Mathf.Ceil(pickupText.CalcSize(notice.suffix).x);
            float content=iconSize+gap*2+textWidth+suffixWidth;
            float width=Mathf.Max(480,content/.62f);
            float top=(displayedBoss&&displayedBoss.HP>0?72:48)+offset;
            var bar=new Rect(640-width*.5f,top,width,64);
            GUI.color=new Color(.025f,.042f,.062f,.96f*alpha);
            GUI.DrawTexture(bar,acquisitionFade);
            GUI.color=new Color(.85f,.89f,.92f,.25f*alpha);
            GUI.DrawTexture(new Rect(bar.x,top,width,1),acquisitionFade);
            float lineWidth=width*Mathf.SmoothStep(.35f,1,t/.32f);
            GUI.color=new Color(rose.r,rose.g,rose.b,.78f*alpha);
            GUI.DrawTexture(new Rect(bar.center.x-lineWidth*.5f,bar.yMax-1,lineWidth,1),acquisitionFade);
            GUI.color=GUI.contentColor=new Color(1,1,1,alpha);

            float x=640-content*.5f;
            var center=new Vector2(x+iconSize*.5f,bar.center.y);
            if(notice.record is RecordId id){
                float paperWidth=SheetArt(id)?iconSize:iconSize*800/pageHeight;
                var paper=new Rect(0,0,paperWidth,iconSize){center=center};
                DrawRecordPreview(id,paper);
            }else DrawPickupIcon(notice.icon,notice.uv,notice.pawn,center,iconSize);
            x+=iconSize+gap;
            SafeRect(new Rect(x,bar.center.y-10,1,20),new Color(.78f,.84f,.9f,.36f*alpha));
            x+=gap;
            OptionText(new Rect(x,top,textWidth,bar.height),notice.name.text,pickupName,rose);
            OptionText(new Rect(x+textWidth,top,suffixWidth,bar.height),notice.suffix.text,pickupText,Color.white);

            string inventoryText=GameText.Get("ui.inventory");
            float labelWidth=GameText.Language==0?65:Mathf.Ceil(pickupHint.CalcSize(new GUIContent(inventoryText)).x)+6;
            var key=new Rect(640-(55+labelWidth)*.5f,bar.yMax+15,45,28);
            GUI.contentColor=new Color(1,1,1,hintAlpha);
            DrawKeycap(key,"TAB",15,hintAlpha);
            var hint=new Rect(key.xMax+10,key.y,labelWidth,key.height);
            OptionText(new Rect(hint.x+1,hint.y+2,hint.width,hint.height),inventoryText,pickupHint,Color.black);
            OptionText(hint,inventoryText,pickupHint,Color.white);

            GUI.contentColor=Color.white;
        }

        void SelectInventoryTab(InventoryTab tab){
            if(inventoryTab==tab)return;
            inventoryTab=tab;
            CollectInventory();
        }

        void CollectInventory(){
            inventory.Clear();
            if(usingReader||inventoryTab==InventoryTab.Keys)CollectKeys();
            if(usingReader||inventoryTab==InventoryTab.Items)CollectItems();
            selectedItem=selectedRecord=0;
            recordScroll=0;
            photoOpen=inventoryMapOpen=false;
            inventoryPointer=Vector2.negativeInfinity;
        }

        // Pickups and inventory slots use the same names, atlas regions and key variants.
        (string name,Texture2D icon,Rect uv,ItemView view) InventoryItem(ItemView view){
            var full=new Rect(0,0,1,1);
            var badgeFront=new Rect(.003f,.003f,.494f,.994f);
            if(view is ItemView.PharmacyKey or ItemView.StorageKey or ItemView.InjectionKey){
                var key=System.Array.Find(guardKeys,k=>k.view==view);
                return (key.label,Resources.Load<Texture2D>("WardClutter/"+key.model+"Icon"),full,view);
            }
            return view switch{
                ItemView.PediatricKey=>(pediatricKeyName,Resources.Load<Texture2D>("WardClutter/PediatricKeyIcon"),full,view),
                ItemView.EndoscopyKey=>(scopeKeyName,Resources.Load<Texture2D>("WardClutter/ScopeKeyIcon"),full,view),
                ItemView.DressingKey=>(dressingKeyName,Resources.Load<Texture2D>("WardClutter/DressingKeyIcon"),full,view),
                ItemView.TreatmentKey=>("처치실 열쇠",Resources.Load<Texture2D>("WardClutter/TreatmentKeyIcon"),full,view),
                ItemView.OrthoKey=>(orthoKeyName,Resources.Load<Texture2D>("WardClutter/OrthoKeyIcon"),full,view),
                ItemView.BloodDrawKey=>(bloodDrawKeyName,Resources.Load<Texture2D>("WardClutter/BloodDrawKeyIcon"),full,view),
                ItemView.Syringe=>("빈 주사기",Resources.Load<Texture2D>("Suhyeon/SyringeIcon"),full,view),
                ItemView.BloodSample=>("포녀의 혈액샘플",SampleArt,GoodSampleUV,view),
                ItemView.CTKey=>(ctKeyName,Resources.Load<Texture2D>("WardClutter/EndoscopyKeyIcon"),full,view),
                ItemView.RustyExamKey=>(rustyKeyName,RustyKeyIcon,full,view),
                ItemView.CleanExamKey=>(cleanKeyName,Resources.Load<Texture2D>("ExamKey/InventoryClean"),full,view),
                ItemView.EmergencyKey=>(emergencyKeyName,Resources.Load<Texture2D>("ClinicSafe/InventoryKey"),full,view),
                ItemView.GeneratorKey=>(generatorKeyName,Resources.Load<Texture2D>("ClinicSafe/GeneratorKeyIcon"),full,view),
                ItemView.Chip=>(ChipName,chipArt,ChipFace(view),view),
                ItemView.Pawn=>(pawnName,pawnArt,ChipFace(view),view),
                ItemView.Wallet=>(walletName,Resources.Load<Texture2D>("PonyeoWallet/Icon"),full,view),
                ItemView.DiamondRing=>(ringName,Resources.Load<Texture2D>("WardClutter/KeepsakeIcon"),full,view),
                ItemView.Knight=>(knightName,knightArt,ChipFace(view),view),
                ItemView.Badge=>(badgeName,localizedPrint.Read(badgeArt),badgeFront,view),
                ItemView.ParkBadge=>(parkBadgeName,localizedPrint.Read(parkArt),badgeFront,view),
                ItemView.Fuse=>("퓨즈",Resources.Load<Texture2D>("Doors/FuseIcon"),full,view),
                ItemView.Map=>(level==1?GameText.Get("map.ward.item"):firstFloorMapName,CurrentPlan,full,view),
                ItemView.Torch=>(torchName,player.toolbelt,new Rect(0,0,1f/3,1),view),
                ItemView.Crowbar=>(crowbarName,player.toolbelt,new Rect(1f/3,0,1f/3,1),view),
                ItemView.Cutters=>(cuttersName,player.toolbelt,new Rect(2f/3,0,1f/3,1),view),
                ItemView.Cheese=>("치즈",CheeseIcon,full,view),
                _=>throw new System.ArgumentOutOfRangeException(nameof(view))
            };
        }

        void CollectKeys(){
            foreach(var key in guardKeys)
                if(releasedDoors.Contains(key.door))inventory.Add(InventoryItem(key.view));
            if(releasedDoors.Contains(DoorId.Pediatrics))inventory.Add(InventoryItem(ItemView.PediatricKey));
            if(releasedDoors.Contains(DoorId.Endoscopy2Hall))inventory.Add(InventoryItem(ItemView.EndoscopyKey));
            if(releasedDoors.Contains(DoorId.CT))inventory.Add(InventoryItem(ItemView.CTKey));
            if(releasedDoors.Contains(DoorId.DressingNorth))inventory.Add(InventoryItem(ItemView.DressingKey));
            if(releasedDoors.Contains(DoorId.Treatment2F))inventory.Add(InventoryItem(ItemView.TreatmentKey));
            if(HasOrthoKey)inventory.Add(InventoryItem(ItemView.OrthoKey));
            if(releasedDoors.Contains(DoorId.BloodDraw))inventory.Add(InventoryItem(ItemView.BloodDrawKey));
            if(HasRustyExamKey)inventory.Add(InventoryItem(ItemView.RustyExamKey));
            if(lab.Complete)inventory.Add(InventoryItem(ItemView.CleanExamKey));
            if(safeState>=SafeState.CarryingKey)inventory.Add(InventoryItem(ItemView.EmergencyKey));
            if(releasedDoors.Contains(DoorId.Generator))inventory.Add(InventoryItem(ItemView.GeneratorKey));
        }

        void CollectItems(){
            if(chipState!=ChipState.Missing)inventory.Add(InventoryItem(ItemView.Chip));
            if(pawnLocation==pawnInBag)inventory.Add(InventoryItem(ItemView.Pawn));
            if((crawlerLoot&CrawlerLoot.Ring)!=0)inventory.Add(InventoryItem(ItemView.DiamondRing));
            if(progress.ponyeoWallet)inventory.Add(InventoryItem(ItemView.Wallet));
            if(progress.emptySyringe)inventory.Add(InventoryItem(ItemView.Syringe));
            if(progress.ponyeoBloodSample)inventory.Add(InventoryItem(ItemView.BloodSample));
            if(hasKnight)inventory.Add(InventoryItem(ItemView.Knight));
            if(HasStaffBadge)inventory.Add(InventoryItem(ItemView.Badge));
            if(HasParkBadge)inventory.Add(InventoryItem(ItemView.ParkBadge));
            if(fuseCount>0)inventory.Add(InventoryItem(ItemView.Fuse));
            if(CanViewMap)inventory.Add(InventoryItem(ItemView.Map));
            if(HasSlot(0))inventory.Add(InventoryItem(ItemView.Torch));
            if(HasSlot(1))inventory.Add(InventoryItem(ItemView.Crowbar));
            if(HasSlot(2))inventory.Add(InventoryItem(ItemView.Cutters));
            if(cheeseCount>0)inventory.Add(InventoryItem(ItemView.Cheese));
        }

        void OpenItem(int index){
            selectedItem=index;
            var kind=inventory[index].view;
            if(usingReader){
                CloseInventory();
                UseReader(kind);
                return;
            }
            if(kind==ItemView.Map)OpenFloorMap();
            else BeginItemView(kind);
        }

        void ChangeInventoryPage(int direction){
            int page=selectedItem/itemsPerPage+direction;
            if(page>=0&&page*itemsPerPage<inventory.Count)selectedItem=page*itemsPerPage;
        }

        void CloseInventory(){
            usingReader=InventoryOpen=inventoryMapOpen=recordLetterOpen=photoOpen=false;
            inventory.Clear();
            // The PIN screen still owns the pause, cursor and partially entered digits.
            if(scopeView==ScopeView.Pin)inventoryTab=tabBeforePin;
            else Resume(ViewingBoard);
            resumeFrame=Time.frameCount;
        }
        bool BrowsingLoot=>ViewingBoard||safeView==SafeView.Contents;
        bool InventoryPressed(Keyboard k)=>Down(Key.I)||(k.tabKey.wasPressedThisFrame&&!k.altKey.isPressed);
        bool HandleInventory(Keyboard k){
            bool toggle=InventoryPressed(k);
            if(!InventoryOpen){
                if((BlockInput&&!exploring&&!BrowsingLoot)||!toggle)return false;
                CollectInventory();
                InventoryOpen=true;
                Resume(true);
                return true;
            }
            if(Time.frameCount==resumeFrame)return true;
            bool back=BackPressed(k);
            if(photoOpen&&back){photoOpen=false;return true;}
            if(recordLetterOpen){
                if(back||k.eKey.wasPressedThisFrame||Down(Key.E)){
                    recordLetterOpen=false;
                    return true;
                }
                if(GameText.Language!=0)ScrollText(k,readingLimit);
                if(!toggle)return true;
            }
            if(inventoryMapOpen){
                if(HandleMapInput(k))inventoryMapOpen=false;
                else if(toggle&&!MapEventActive)CloseInventory();
                return true;
            }
            if(back||toggle){
                CloseInventory();
                return true;
            }
            if(!usingReader){
                if(inventoryTab==InventoryTab.Gallery){HandleGallery(k);return true;}
                if(inventoryTab==InventoryTab.Keys&&k.rightArrowKey.wasPressedThisFrame&&selectedItem>=inventory.Count-1){
                    SelectInventoryTab(InventoryTab.Gallery);
                    return true;
                }
                if(inventoryTab==InventoryTab.Records){HandleRecords(k);return true;}
                if((inventoryTab==InventoryTab.Items&&k.rightArrowKey.wasPressedThisFrame&&selectedItem>=inventory.Count-1)||
                   (inventoryTab==InventoryTab.Keys&&k.leftArrowKey.wasPressedThisFrame&&selectedItem==0)){
                    SelectInventoryTab(InventoryTab.Records);
                    return true;
                }
            }
            if(inventory.Count==0)return true;
            if(k.leftArrowKey.wasPressedThisFrame)selectedItem=Mathf.Max(0,selectedItem-1);
            if(k.rightArrowKey.wasPressedThisFrame)selectedItem=Mathf.Min(inventory.Count-1,selectedItem+1);
            if(k.upArrowKey.wasPressedThisFrame&&selectedItem>=inventoryColumns)selectedItem-=inventoryColumns;
            if(k.downArrowKey.wasPressedThisFrame&&selectedItem+inventoryColumns<inventory.Count)selectedItem+=inventoryColumns;
            if(k.pageUpKey.wasPressedThisFrame)ChangeInventoryPage(-1);
            if(k.pageDownKey.wasPressedThisFrame)ChangeInventoryPage(1);
            if(k.eKey.wasPressedThisFrame||Down(Key.E))OpenItem(selectedItem);
            return true;
        }

        void DrawItemIcon(int index,Vector2 center,bool selected){
            var item=inventory[index];
            if(!item.icon)return;
            bool chip=IsChip(item.view);
            float size=selected&&!chip?76:70;
            DrawPickupIcon(item.icon,item.uv,item.view==ItemView.Pawn,center,size);
            if(item.view is ItemView.Cheese or ItemView.Fuse){
                string quantity=(item.view==ItemView.Fuse?fuseCount:cheeseCount).ToString();
                var count=new Rect(center.x+7,center.y+18,38,24);
                SafeText(new Rect(count.x+1,count.y+1,count.width,count.height),quantity,18,Color.black);
                SafeText(count,quantity,18,Color.white);
            }
        }

        void DrawPickupIcon(Texture2D art,Rect uv,bool pawn,Vector2 center,float size){
            if(!art)return;
            float aspect=art.width*uv.width/(art.height*uv.height);
            var icon=new Rect(0,0,size*Mathf.Min(1,aspect),size/Mathf.Max(1,aspect)){center=center};
            if(!pawn){
                GUI.DrawTextureWithTexCoords(icon,art,uv);
                return;
            }
            // The pawn atlas has opaque corners. Isolate its face for IMGUI's circular clip.
            if(!pawnIcon)pawnIcon=sceneAssets.Own(new RenderTexture(256,256,0){name="Pawn icon",useMipMap=true});
            if(!pawnIcon.IsCreated()){
                var previous=RenderTexture.active;
                Graphics.Blit(art,pawnIcon,uv.size,uv.position);
                RenderTexture.active=previous;
            }
            GUI.DrawTexture(icon,pawnIcon,ScaleMode.StretchToFill,true,0,GUI.color,0,size*.5f);
        }

        void DrawInventoryInfo(){
            var item=inventory[selectedItem];
            string description=item.view switch{
                ItemView.EndoscopyKey=>"제2 내시경실 문을 여는 열쇠야.",
                ItemView.DressingKey=>"CT 조작실에 있던 탈의실 열쇠야.",
                ItemView.TreatmentKey=>"채혈실 금고에 있던 처치실 열쇠야.",
                ItemView.OrthoKey=>"처치실 책상이 넘어지면서 떨어진 정형외과 열쇠야.",
                ItemView.BloodDrawKey=>"폐기능검사실에서 주운 채혈실 열쇠야.",
                ItemView.CTKey=>"소아청소년과 문 앞에 놓여 있던 CT실 열쇠야.",
                ItemView.Wallet=>"내 절친 포녀의 지갑이야.\n얼른 구출해서 돌려주자.",
                ItemView.Syringe=>"내시경 회복실 책상 위에서 챙긴 빈 주사기야.",
                ItemView.BloodSample=>"혈액 샘플에 포녀의 이름이 적혀있어.",
                ItemView.DiamondRing=>"금색 반지 안쪽에 뭔가 새겨져 있어.",
                ItemView.PediatricKey=>"곰인형 키링이 달린 소아청소년과 열쇠야.",
                ItemView.PharmacyKey=>"조제실과 약국 사이의 문에 맞는 열쇠야.",
                ItemView.StorageKey=>"직원 통로 끝에 있는 창고 열쇠야.",
                ItemView.InjectionKey=>"주사실 옆문을 여는 열쇠야.",
                ItemView.GeneratorKey=>"비상발전기실 문을 여는 열쇠야.",
                ItemView.Fuse=>"전기실 배전반에 맞는 퓨즈야.",
                ItemView.Cheese=>"내 삶의 원동력, 인생의 동반자! 치즈야.\n가장 좋아하는 음식 중 하나라구.",
                ItemView.CleanExamKey=>"두꺼운 녹이 벗겨진 열쇠야.\n숫자 2가 선명하게 보여.",
                ItemView.RustyExamKey=>"\"2\" 라고 적힌걸 보니, 제2 진료실의 열쇠 같다.\n녹이 많이 슬어서 그냥 사용했다간\n부러질 것 같아.",
                ItemView.Map when level==1&&GameText.Language!=0=>GameText.Get("map.ward.description"),
                ItemView.Map when GameText.Language!=0=>GameText.Format("map.floor.description",level+1),
                ItemView.Map=>$"{level+1}층의 약도야.\n특이사항이 있으면 직접 마커로 표시할게.",
                ItemView.Chip when chipState==ChipState.Identified=>"체스 게임의 룩 문양이 그려져 있어.\n사실 체스 잘 몰라, 헤헷.",
                ItemView.Chip=>"피가 묻어있어.\n어디에 쓰는걸까?",
                ItemView.Knight=>"체스의 나이트 문양이 새겨진 칩이야.\n계단 잔해에서 주웠어.",
                ItemView.Pawn=>"체스의 폰 말이 그려진 칩이야.\n어디에 쓰는걸까?",
                ItemView.Badge=>"김수진 간호사의 사원증이야.\n모퉁이에 피가 묻은 흔적이 있어.",
                ItemView.ParkBadge=>"흉부외과 과장 박정호의 사원증이야.\n이것도 피가 묻어 있어.",
                ItemView.EmergencyKey=>"잠긴 응급실 문을 여는 열쇠야.\n공포 게임에선 왜 금고 안에\n열쇠 같은 게 들어있었을까?\n깊게 생각하면 지는 거야.",
                ItemView.Torch=>"공포 스트리머의 필수 소양이야.\n건전지는 무한에 가깝게 챙겨왔어.",
                ItemView.Crowbar=>"나의 최애템, 만능 빠루야.\n잠긴 문을 열기도 하고, 판자도 뜯을 수 있고,\n무기로도 쓸 수 있어.",
                ItemView.Cutters=>"무엇이든 자를 수 있는 절단기.\n챙겨두지 않으면 아쉬운 일이 꼭 생긴다니깐.",
                _=>null
            };
            itemTitle??=new GUIStyle(style){fontSize=31,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
            itemBody??=new GUIStyle(style){fontSize=21,alignment=TextAnchor.UpperLeft,wordWrap=true};
            const float left=748,width=462;
            HospitalHud.Label(new Rect(left,252,width,54),item.name,itemTitle);
            if(item.view is ItemView.Cheese or ItemView.Fuse)
                SafeText(new Rect(left+width-72,252,72,54),$"× {(item.view==ItemView.Fuse?fuseCount:cheeseCount)}",23,Color.white);
            SafeRect(new Rect(left+3,321,width-6,1),new Color(1,1,1,.55f));
            if(description==null)return;
            var body=new Rect(left,348,width,170);
            GUI.color=new Color(0,0,0,.85f);
            HospitalHud.Label(new Rect(body.x+1,body.y+2,width,body.height),description,itemBody);
            GUI.color=new Color(.92f,.94f,.95f);
            HospitalHud.Label(body,description,itemBody);
            GUI.color=Color.white;
        }

        void DrawEmptyInventory(string message){
            SafeText(new Rect(86,182,1108,456),message,23,new Color(.69f,.76f,.81f));
        }

        Texture2D hospitalSnapshot,friendsSnapshot,citySnapshot,forestSnapshot;
        Material printInk;
        void DrawInventoryBackdrop(){
            if(Event.current.type!=EventType.Repaint)return;
            // Use the unprinted left side of the menu art as the desk.
            GUI.DrawTextureWithTexCoords(uiBounds,pauseArt,new Rect(0,0,.39f,.82f));
            if(!hospitalSnapshot)hospitalSnapshot=Resources.Load<Texture2D>("InventoryPhotoHospital");
            if(!friendsSnapshot)friendsSnapshot=Resources.Load<Texture2D>("InventoryPhotoFriends");
            if(!citySnapshot)citySnapshot=Resources.Load<Texture2D>("InventoryPhotoCity");
            if(!forestSnapshot)forestSnapshot=Resources.Load<Texture2D>("InventoryPhotoForest");
            if(!printInk)printInk=sceneAssets.Own(new Material(Resources.Load<Shader>("InventoryPrint")));
            float right=uiBounds.xMax,bottom=uiBounds.yMax;
            DrawSnapshot(forestSnapshot,right-88,bottom-95,241,-4,2.6f);
            DrawSnapshot(hospitalSnapshot,right-195,bottom-188,221,11,1.7f);
            DrawSnapshot(citySnapshot,right-400,bottom-158,215,-6,.82f);
            DrawSnapshot(friendsSnapshot,right-332,bottom-76,247,6,1,taped:true);
            if(!usingReader&&inventoryTab==InventoryTab.Records&&records.Count>0)
                SafeRect(uiBounds,new Color(.03f,.04f,.06f,.59f));
        }

        void DrawSnapshot(Texture2D photo,float x,float y,float width,float angle,float exposure,bool taped=false){
            var saved=GUI.matrix;
            GUI.matrix=saved*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,angle),Vector3.one);
            const float border=5;
            float height=(width-2*border)*photo.height/photo.width;
            var paper=new Rect(-width/2,-height/2-9,width,height+18);
            SafeRect(new Rect(paper.x+3,paper.y+4,width,paper.height),new Color(0,0,0,.5f));
            SafeRect(paper,new Color(.19f,.216f,.234f));
            var print=new Rect(paper.x+border,paper.y+border,width-2*border,height);
            printInk.SetFloat("_Exposure",exposure);
            Graphics.DrawTexture(print,photo,printInk);
            if(taped){
                GUI.matrix*=Matrix4x4.TRS(new Vector3(44,paper.y,0),Quaternion.Euler(0,0,-13),Vector3.one);
                GUI.color=new Color(.21f,.34f,.36f,.7f);
                DrawMenuTape(new Rect(-42,-8,84,16));
            }
            GUI.color=Color.white;
            GUI.matrix=saved;
        }

        void DrawInventory(){
            if(photoOpen&&!usingReader){DrawPhoto();return;}
            if(inventoryMapOpen){DrawFloorMap();return;}
            if(recordLetterOpen){DrawLetter();return;}
            DrawMenuBackground(usingReader?"아이템 사용":"");
            DrawSafeExit();
            if(!usingReader){
                DrawInventoryTabs();
                if(inventoryTab==InventoryTab.Gallery){DrawGallery();return;}
                if(inventoryTab==InventoryTab.Records){DrawRecords();return;}
                if(inventory.Count==0){
                    DrawEmptyInventory(inventoryTab==InventoryTab.Keys?"열쇠 없음":"물품 없음");
                    return;
                }
            }
            if(!inventorySlots)inventorySlots=Resources.Load<Texture2D>("InventorySlots");
            var e=Event.current;
            if(inventory.Count>itemsPerPage){
                if(e.type==EventType.ScrollWheel&&e.delta.y!=0){
                    ChangeInventoryPage(e.delta.y>0?1:-1);
                    e.Use();
                }
                if(GUI.Button(new Rect(1014,108,44,48),"‹",style))ChangeInventoryPage(-1);
                if(GUI.Button(new Rect(1149,108,44,48),"›",style))ChangeInventoryPage(1);
                HospitalHud.Label(new Rect(1058,108,91,48),$"{1+selectedItem/itemsPerPage} / {1+(inventory.Count-1)/itemsPerPage}",style);
            }
            int first=selectedItem/itemsPerPage*itemsPerPage;
            bool moved=e.mousePosition!=inventoryPointer;
            inventoryPointer=e.mousePosition;
            for(int i=0;i<itemsPerPage;i++){
                int index=first+i;
                var slot=new Rect(87+i%inventoryColumns*104,182+i/inventoryColumns*104,92,92);
                bool occupied=index<inventory.Count;
                if(occupied&&moved&&slot.Contains(e.mousePosition))selectedItem=index;
                bool selected=occupied&&index==selectedItem;
                // Keep the fine highlight legible when the 887px artwork is scaled down.
                if(selected)SafeRect(new Rect(slot.x-1,slot.y-1,slot.width+2,slot.height+2),rose);
                const float inset=14f/887f;
                var uv=new Rect((selected?.5f:0)+inset*.5f,inset,.5f-inset,1-2*inset);
                GUI.color=occupied?Color.white:new Color(.74f,.82f,.86f,.4f);
                GUI.DrawTextureWithTexCoords(slot,inventorySlots,uv);
                GUI.color=Color.white;
                if(!occupied)continue;
                DrawItemIcon(index,slot.center,selected);
                if(GUI.Button(slot,GUIContent.none,GUIStyle.none)){OpenItem(index);return;}
            }
            if(inventory.Count==0)return;
            DrawInventoryInfo();
            if(DrawActionButton(usingReader?"사용":"상세보기"))OpenItem(selectedItem);
        }
    }
}

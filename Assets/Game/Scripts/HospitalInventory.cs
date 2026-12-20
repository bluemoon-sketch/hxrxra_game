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
        enum ItemView { EmergencyKey, Badge, Map, Chip, Torch, Crowbar, Cutters, RustyExamKey, CleanExamKey, Pawn, Cheese, ParkBadge, PharmacyKey, StorageKey, InjectionKey, Medicine, GeneratorKey, Fuse, Knight, PediatricKey, EndoscopyKey, DiamondRing }
        const string cheeseKey=checkpoint+".cheese";
        const int startingCheese=20,cheeseHealing=50;
        int cheeseCount=startingCheese;
        Texture2D cheeseIcon;
        internal int CheeseCount=>cheeseCount;
        internal Texture2D CheeseIcon=>cheeseIcon?cheeseIcon:cheeseIcon=Resources.Load<Texture2D>("Cheese/Icon");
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
        readonly Queue<string> acquisitions=new();
        float acquisitionElapsed;

        void PlayItemPickup(string itemName){
            PlayPickupSound();
            NotifyAcquisition(itemName);
        }

        void NotifyAcquisition(string itemName){
            char last=itemName[itemName.Length-1];
            bool finalConsonant=last>='가'&&last<='힣'&&(last-'가')%28!=0;
            acquisitions.Enqueue(itemName+(finalConsonant?"을":"를")+" 획득했다.");
        }

        // Count only visible time. Dialogue and close-ups can follow a pickup immediately.
        void DrawAcquisition(){
            if(acquisitions.Count==0||Event.current.type!=EventType.Repaint)return;
            GUI.color=GUI.contentColor=Color.white;
            string message=acquisitions.Peek();
            int old=style.fontSize;
            style.fontSize=19;
            float width=Mathf.Max(380,Mathf.Ceil(style.CalcSize(new GUIContent(message)).x)+40);
            style.fontSize=old;
            float top=displayedBoss&&displayedBoss.HP>0?72:48;
            var bar=new Rect(640-width*.5f,top,width,42);
            SafeRect(bar,new Color(.02f,.026f,.027f,.9f));
            SafeText(bar,message,19,new Color(.96f,.94f,.85f));

            var key=new Rect(563,bar.yMax+10,60,36);
            DrawKeycap(key,"TAB");
            var label=new Rect(key.xMax+6,key.y,88,key.height);
            SafeText(new Rect(label.x+1,label.y+2,label.width,label.height),"인벤토리",19,Color.black);
            SafeText(label,"인벤토리",19,Color.white);

            acquisitionElapsed+=Time.unscaledDeltaTime;
            if(acquisitionElapsed>=2f){
                acquisitions.Dequeue();
                acquisitionElapsed=0;
            }
        }

        void SelectInventoryTab(InventoryTab tab){
            if(inventoryTab==tab)return;
            inventoryTab=tab;
            CollectInventory();
        }

        void CollectInventory(){
            inventory.Clear();
            var full=new Rect(0,0,1,1);
            if(usingReader||inventoryTab==InventoryTab.Keys)CollectKeys(full);
            if(usingReader||inventoryTab==InventoryTab.Items)CollectItems(full);
            selectedItem=selectedRecord=0;
            recordScroll=0;
            photoOpen=inventoryMapOpen=false;
            inventoryPointer=Vector2.negativeInfinity;
        }

        void CollectKeys(Rect full){
            foreach(var key in guardKeys)
                if((releasedDoors&key.door)!=0)
                    inventory.Add((key.label,Resources.Load<Texture2D>("WardClutter/"+key.model+"Icon"),full,key.view));
            if((releasedDoors&DoorLock.Pediatrics)!=0)
                inventory.Add((pediatricKeyName,Resources.Load<Texture2D>("WardClutter/PediatricKeyIcon"),full,ItemView.PediatricKey));
            if((releasedDoors&scopeLocks)==scopeLocks)
                inventory.Add((scopeKeyName,Resources.Load<Texture2D>("WardClutter/EndoscopyKeyIcon"),full,ItemView.EndoscopyKey));
            if(HasRustyExamKey)
                inventory.Add((rustyKeyName,Resources.Load<Texture2D>("ExamKey/InventoryKey"),full,ItemView.RustyExamKey));
            if(lab.Complete)
                inventory.Add((cleanKeyName,Resources.Load<Texture2D>("ExamKey/InventoryClean"),full,ItemView.CleanExamKey));
            if(safeState>=SafeState.CarryingKey)
                inventory.Add((emergencyKeyName,Resources.Load<Texture2D>("ClinicSafe/InventoryKey"),full,ItemView.EmergencyKey));
            if((releasedDoors&DoorLock.Generator)!=0)
                inventory.Add((generatorKeyName,Resources.Load<Texture2D>("ClinicSafe/GeneratorKeyIcon"),full,ItemView.GeneratorKey));
        }

        void CollectItems(Rect full){
            if(chipState!=ChipState.Missing)inventory.Add((ChipName,chipArt,ChipFace(ItemView.Chip),ItemView.Chip));
            if(pawnLocation==pawnInBag)inventory.Add((pawnName,pawnArt,ChipFace(ItemView.Pawn),ItemView.Pawn));
            if((crawlerLoot&CrawlerLoot.Ring)!=0)
                inventory.Add((ringName,Resources.Load<Texture2D>("WardClutter/KeepsakeIcon"),full,ItemView.DiamondRing));
            if(hasKnight)inventory.Add((knightName,knightArt,ChipFace(ItemView.Knight),ItemView.Knight));
            // The badge print atlas contains both sides. Show only the front in the grid.
            if(HasStaffBadge)inventory.Add((badgeName,badgeArt,new Rect(.003f,.003f,.494f,.994f),ItemView.Badge));
            if(HasParkBadge)inventory.Add((parkBadgeName,parkArt,new Rect(.003f,.003f,.494f,.994f),ItemView.ParkBadge));
            if(fuseCount>0)inventory.Add(("퓨즈",Resources.Load<Texture2D>("Doors/FuseIcon"),full,ItemView.Fuse));
            if(HasMap){
                if(!floorPlan)floorPlan=Resources.Load<Texture2D>("HospitalPlan");
                inventory.Add((firstFloorMapName,floorPlan,full,ItemView.Map));
            }
            var belt=player.toolbelt;
            if(HasSlot(0))inventory.Add((torchName,belt,new Rect(0,0,1f/3,1),ItemView.Torch));
            if(HasSlot(1))inventory.Add((crowbarName,belt,new Rect(1f/3,0,1f/3,1),ItemView.Crowbar));
            if(HasSlot(2))inventory.Add((cuttersName,belt,new Rect(2f/3,0,1f/3,1),ItemView.Cutters));
            if(cheeseCount>0)inventory.Add(("치즈",CheeseIcon,full,ItemView.Cheese));
        }

        void OpenItem(int index){
            selectedItem=index;
            var kind=inventory[index].view;
            if(usingReader){
                CloseInventory();
                UseReader(kind);
                return;
            }
            if(kind==ItemView.Map)inventoryMapOpen=true;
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
            bool back=k.escapeKey.wasPressedThisFrame;
            if(photoOpen&&back){photoOpen=false;return true;}
            if(recordLetterOpen){
                if(back||k.eKey.wasPressedThisFrame||Down(Key.E)){
                    recordLetterOpen=false;
                    return true;
                }
                if(!toggle)return true;
            }
            if(inventoryMapOpen&&(back||Down(Key.M))){
                inventoryMapOpen=false;
                return true;
            }
            if(back||toggle){
                CloseInventory();
                return true;
            }
            if(inventoryMapOpen)return true;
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
            float aspect=item.icon.width*item.uv.width/(item.icon.height*item.uv.height);
            var icon=new Rect(0,0,size*Mathf.Min(1,aspect),size/Mathf.Max(1,aspect)){center=center};
            if(item.view!=ItemView.Pawn){
                GUI.DrawTextureWithTexCoords(icon,item.icon,item.uv);
                if(item.view is ItemView.Cheese or ItemView.Fuse){
                    string quantity=(item.view==ItemView.Fuse?fuseCount:cheeseCount).ToString();
                    var count=new Rect(center.x+7,center.y+18,38,24);
                    SafeText(new Rect(count.x+1,count.y+1,count.width,count.height),quantity,18,Color.black);
                    SafeText(count,quantity,18,Color.white);
                }
                return;
            }
            // The pawn atlas has opaque corners. Isolate its face for IMGUI's circular clip.
            if(!pawnIcon)pawnIcon=new RenderTexture(256,256,0){name="Pawn icon",useMipMap=true};
            if(!pawnIcon.IsCreated()){
                var previous=RenderTexture.active;
                Graphics.Blit(item.icon,pawnIcon,item.uv.size,item.uv.position);
                RenderTexture.active=previous;
            }
            GUI.DrawTexture(icon,pawnIcon,ScaleMode.StretchToFill,true,0,Color.white,0,size*.5f);
        }

        void DrawInventoryInfo(){
            var item=inventory[selectedItem];
            string description=item.view switch{
                ItemView.EndoscopyKey=>"제2 내시경실 문을 여는 열쇠야.",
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
                ItemView.Map=>"1층의 약도야.\n특이사항이 있으면 직접 마커로 표시할게.",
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
            GUI.Label(new Rect(left,252,width,54),item.name,itemTitle);
            if(item.view is ItemView.Cheese or ItemView.Fuse)
                SafeText(new Rect(left+width-72,252,72,54),$"× {(item.view==ItemView.Fuse?fuseCount:cheeseCount)}",23,Color.white);
            SafeRect(new Rect(left+3,321,width-6,1),new Color(.69f,.76f,.81f,.38f));
            SafeRect(new Rect(left+3,320,52,3),rose);
            if(description==null)return;
            var body=new Rect(left,348,width,170);
            GUI.color=new Color(0,0,0,.85f);
            GUI.Label(new Rect(body.x+1,body.y+2,width,body.height),description,itemBody);
            GUI.color=new Color(.92f,.94f,.95f);
            GUI.Label(body,description,itemBody);
            GUI.color=Color.white;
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
                    SafeText(new Rect(86,182,570,recordHeight),inventoryTab==InventoryTab.Keys?"열쇠 없음":"물품 없음",21,new Color(.69f,.76f,.81f));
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
                GUI.Label(new Rect(1058,108,91,48),$"{1+selectedItem/itemsPerPage} / {1+(inventory.Count-1)/itemsPerPage}",style);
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

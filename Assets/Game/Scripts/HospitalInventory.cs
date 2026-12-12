using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public bool InventoryOpen {get;private set;}
        const int inventoryColumns=8,itemsPerPage=inventoryColumns*3;
        enum ItemView { Image, Badge, Map, Chip }
        readonly List<(string name,Texture2D icon,Rect uv,ItemView view)> inventory=new();
        int selectedItem;
        bool itemDetail;
        Vector2 inventoryPointer;
        [System.NonSerialized] GUIStyle detailLabel;

        void CollectInventory(){
            inventory.Clear();
            var full=new Rect(0,0,1,1);
            if(chipState!=ChipState.Missing)inventory.Add((ChipName,chipArt,new Rect(0,0,.5f,1),ItemView.Chip));
            // The badge print atlas contains both sides. Show only the front in the grid.
            if(HasStaffBadge)inventory.Add(("김수진 사원증",badgeArt,new Rect(.003f,.003f,.494f,.994f),ItemView.Badge));
            if(HasMap){
                if(!floorPlan)floorPlan=Resources.Load<Texture2D>("HospitalPlan");
                inventory.Add(("병원 지도",floorPlan,full,ItemView.Map));
            }
            if(safeState==SafeState.CarryingKey)
                inventory.Add(("응급실 열쇠",Resources.Load<Texture2D>("ClinicSafe/InventoryKey"),full,ItemView.Image));
            var belt=player.toolbelt;
            inventory.Add(("손전등",belt,new Rect(0,0,1f/3,1),ItemView.Image));
            inventory.Add(("빠루",belt,new Rect(1f/3,0,1f/3,1),ItemView.Image));
            inventory.Add(("절단기",belt,new Rect(2f/3,0,1f/3,1),ItemView.Image));
            selectedItem=0;
            itemDetail=false;
            inventoryPointer=Vector2.negativeInfinity;
        }

        void OpenItem(int index){
            selectedItem=index;
            if(inventory[index].view is ItemView.Badge or ItemView.Chip)BeginItemView(inventory[index].view);
            else itemDetail=true;
        }

        void ChangeInventoryPage(int direction){
            int page=selectedItem/itemsPerPage+direction;
            if(page>=0&&page*itemsPerPage<inventory.Count)selectedItem=page*itemsPerPage;
        }

        bool HandleInventory(Keyboard k){
            if(!InventoryOpen){
                if(BlockInput||!Down(Key.I))return false;
                CollectInventory();
                InventoryOpen=true;
                Resume(true);
                return true;
            }
            if(Time.frameCount==resumeFrame)return true;
            bool back=k.escapeKey.wasPressedThisFrame;
            if(itemDetail&&(back||(inventory[selectedItem].view==ItemView.Map&&Down(Key.M)))){
                itemDetail=false;
                return true;
            }
            if(back||Down(Key.I)){
                InventoryOpen=false;
                itemDetail=false;
                inventory.Clear();
                Resume(false);
                resumeFrame=Time.frameCount;
                return true;
            }
            if(itemDetail)return true;
            if(k.leftArrowKey.wasPressedThisFrame)selectedItem=Mathf.Max(0,selectedItem-1);
            if(k.rightArrowKey.wasPressedThisFrame)selectedItem=Mathf.Min(inventory.Count-1,selectedItem+1);
            if(k.upArrowKey.wasPressedThisFrame&&selectedItem>=inventoryColumns)selectedItem-=inventoryColumns;
            if(k.downArrowKey.wasPressedThisFrame&&selectedItem+inventoryColumns<inventory.Count)selectedItem+=inventoryColumns;
            if(k.pageUpKey.wasPressedThisFrame)ChangeInventoryPage(-1);
            if(k.pageDownKey.wasPressedThisFrame)ChangeInventoryPage(1);
            if(k.eKey.wasPressedThisFrame||Down(Key.E))OpenItem(selectedItem);
            return true;
        }

        void DrawItemIcon(int index,Vector2 center,float size){
            var item=inventory[index];
            if(!item.icon)return;
            float aspect=item.icon.width*item.uv.width/(item.icon.height*item.uv.height);
            var icon=new Rect(0,0,size*Mathf.Min(1,aspect),size/Mathf.Max(1,aspect)){center=center};
            GUI.DrawTextureWithTexCoords(icon,item.icon,item.uv);
        }

        void DrawInventory(){
            if(itemDetail){
                if(inventory[selectedItem].view==ItemView.Map){DrawFloorMap();return;}
                DrawMenuBackground(inventory[selectedItem].name);
                DrawSafeExit();
                DrawItemIcon(selectedItem,new Vector2(640,389),510);
                return;
            }
            DrawMenuBackground("인벤토리");
            DrawSafeExit();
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
                var slot=new Rect(87+i%inventoryColumns*140,182+i/inventoryColumns*140,126,126);
                if(index>=inventory.Count){
                    GUI.color=new Color(.64f,.72f,.78f,.37f);
                    GUI.DrawTexture(slot,actionPlate);
                    GUI.color=Color.white;
                    continue;
                }
                if(moved&&slot.Contains(e.mousePosition))selectedItem=index;
                bool selected=index==selectedItem;
                if(selected){
                    GUI.color=rose;
                    GUI.DrawTexture(new Rect(slot.x-2,slot.y-2,130,130),Texture2D.whiteTexture);
                }
                GUI.color=selected?new Color(1,.78f,.75f):new Color(.88f,.94f,1);
                GUI.DrawTexture(slot,actionPlate);
                GUI.color=Color.white;
                DrawItemIcon(index,slot.center,selected?100:94);
                if(GUI.Button(slot,GUIContent.none,GUIStyle.none)){OpenItem(index);return;}
            }
            var action=new Rect(512,614,256,64);
            SafeText(new Rect(354,110,572,46),inventory[selectedItem].name,23,Color.white);
            GUI.color=action.Contains(e.mousePosition)?rose:new Color(.84f,.91f,.98f,.90f);
            GUI.DrawTexture(action,actionPlate);
            GUI.color=Color.white;
            detailLabel??=new GUIStyle(style){fontSize=24,fontStyle=FontStyle.Bold};
            GUI.DrawTextureWithTexCoords(new Rect(560,626,40,40),hidePrompt,new Rect(.303f,.243f,.158f,.457f));
            GUI.Label(new Rect(612,614,112,64),"상세보기",detailLabel);
            if(GUI.Button(action,GUIContent.none,GUIStyle.none))OpenItem(selectedItem);
        }
    }
}

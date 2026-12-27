using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        readonly List<(string source, Text label)> roomSigns=new();

        string RoomSignSource(int floor,Transform header){
            var p=header.localPosition;
            if(p.z>41.5f)return "비상계단";
            if(floor==1&&p.x>15f)return "승강기";
            if(floor!=1){
                // Three panels over reception. The two small ones are just numbers.
                if(Mathf.Abs(p.z-8.808f)<.02f)
                    return Mathf.Abs(p.x)<.1f?roomNames[floor==0?0:floor-1,0]:null;
                if(Mathf.Abs(p.z-15.89f)<.02f)return "직원 출입구";
            }
            // The header faces the hallway. Sample inside the doorway so every
            // entrance to the same room uses the exact title from the map.
            var inside=p+header.localRotation*Vector3.forward*.45f;
            var point=new Vector2(inside.x,inside.z);
            if(floor==1){
                int i=ClinicRoomIndex(point);
                return i<clinics.rooms.Length?clinics.rooms[i].name:null;
            }
            for(int i=0;i<mapRooms.Length;i++)
                if(mapRooms[i].Contains(point))return roomNames[floor==0?0:floor-1,i];
            return null;
        }

        void PrepareRoomSigns(){
            for(int floor=0;floor<floors.Length;floor++){
                var parent=floors[floor].transform;
                foreach(Transform header in parent){
                    if(header.name!="IntakeHeader"||!header.gameObject.activeSelf)continue;
                    var source=RoomSignSource(floor,header);
                    if(source==null)continue;
                    // Original text is baked into the entire ward. Cover just the
                    // title area, leaving the cast frame, floor and hospital line.
                    bool wide=header.localScale.x>2;
                    var canvas=new GameObject("Local title",typeof(RectTransform),typeof(Canvas),typeof(Image)).GetComponent<Canvas>();
                    canvas.renderMode=RenderMode.WorldSpace;
                    var panel=(RectTransform)canvas.transform;
                    panel.SetParent(header,false);
                    panel.localRotation=Quaternion.identity;
                    panel.localPosition=wide?new Vector3(0,.318f,-.026f):new Vector3(.135f,.289f,-.026f);
                    panel.localScale=Vector3.one*.001f;
                    panel.sizeDelta=new Vector2(wide?1510:1010,215);
                    var backing=canvas.GetComponent<Image>();
                    backing.raycastTarget=false;
                    backing.color=new Color32(16,31,29,255);
                    var text=new GameObject("Room",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                    text.rectTransform.SetParent(panel,false);
                    text.rectTransform.sizeDelta=panel.sizeDelta-new Vector2(36,8);
                    text.alignment=TextAnchor.MiddleCenter;
                    text.raycastTarget=false;
                    text.supportRichText=false;
                    text.resizeTextForBestFit=true;
                    text.resizeTextMinSize=36;
                    text.resizeTextMaxSize=text.fontSize=156;
                    text.color=new Color32(168,156,118,255);
                    roomSigns.Add((source,text));
                }
            }
            RefreshRoomSigns();
        }

        void RefreshRoomSigns(){
            bool translated=GameText.Language!=0;
            foreach(var (source,label) in roomSigns){
                label.transform.parent.gameObject.SetActive(translated);
                if(!translated)continue;
                label.font=GameFonts.Current;
                label.text=GameText.T(source).Replace("-\n","").Replace('\n',' ');
            }
        }
    }
}

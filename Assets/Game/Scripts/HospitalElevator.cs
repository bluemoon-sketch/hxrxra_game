using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Text liftSign;
        BoxCollider elevator;
        Text liftUp;
        Light liftLamp;

        void PrepareElevators(){
            var lobby=floors[0].transform;
            var ward=floors[1].transform;
            // The original Haewol scene has two placeholder steel panels here.
            var panels=ward.Find("Elevator 02F");
            if(panels)panels.gameObject.SetActive(false);

            const float hall=16.75f;
            var location=new Vector3(15.78f,0,hall);
            WardProp.Place(lobby,"LobbyLift",location,90,1,true,Vector3.one);
            var lift=WardProp.Place(ward,"HospitalLift",location,90,1,true,Vector3.one);
            elevator=lift.GetComponent<BoxCollider>();

            var debris=WardProp.Place(lobby,"LiftRubble",new Vector3(15.22f,0,hall),90,1,false,Vector3.one);
            var barrier=debris.gameObject.AddComponent<BoxCollider>();
            barrier.center=new Vector3(0,.68f,.06f);
            barrier.size=new Vector3(2.53f,1.36f,1.02f);

            // Only 2F has lettering baked into the ward. Reuse its sign housing on 1F.
            var header=ward.Cast<Transform>().First(x=>x.name=="IntakeHeader"&&
                x.localPosition.x>15&&Mathf.Abs(x.localPosition.z-hall)<.03f);
            Instantiate(header,lobby,false);
            var font=GameFonts.Current;
            RectTransform Display(Transform floor,Vector3 at){
                var canvas=new GameObject("Lift signage",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode=RenderMode.WorldSpace;
                var rect=(RectTransform)canvas.transform;
                rect.SetParent(floor,false);
                rect.SetLocalPositionAndRotation(at,Quaternion.Euler(0,90,0));
                rect.localScale=Vector3.one*.001f;
                rect.sizeDelta=new Vector2(1800,530);
                return rect;
            }
            Text Label(RectTransform panel,string value,int x,int y,int size,Color color){
                var text=new GameObject(value,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                text.rectTransform.SetParent(panel,false);
                text.rectTransform.sizeDelta=panel.sizeDelta;
                text.rectTransform.anchoredPosition=new Vector2(x,y);
                text.font=font;
                text.fontSize=size;
                text.alignment=TextAnchor.MiddleCenter;
                text.color=color;
                text.raycastTarget=false;
                text.text=GameText.T(value);
                return text;
            }
            // Match the lettering on the inset face of the 2F sign.
            var sign=Display(lobby,header.localPosition+new Vector3(-.021f,.264f,0));
            var ink=new Color32(76,65,44,255);
            Label(sign,"1F",-616,22,143,ink);
            Label(sign,"|",-430,0,250,ink);
            liftSign=Label(sign,"승강기",135,22,195,ink);
            liftSign.rectTransform.sizeDelta=new Vector2(985,225);
            liftSign.resizeTextForBestFit=true;
            liftSign.resizeTextMinSize=54;
            liftSign.resizeTextMaxSize=195;
            Label(sign,"MYEONGSUK  /  GENERAL HOSPITAL",135,-126,45,ink);
            var indicator=Display(ward,location+new Vector3(-.060f,2.409f,0));
            Label(indicator,"2",0,0,83,new Color32(255,107,52,255));

            // Backlight the two engraved arrows on the right-hand call plate.
            var buttons=Display(ward,location+new Vector3(-.076f,1.117f,-1.04f));
            var standby=new Color32(191,167,121,255);
            liftUp=Label(buttons,"▲",0,57,33,standby);
            liftUp.alignByGeometry=true;
            Label(buttons,"▼",0,-57,33,standby).alignByGeometry=true;
            liftLamp=new GameObject("Up call light",typeof(Light)).GetComponent<Light>();
            liftLamp.transform.SetParent(lift,false);
            liftLamp.transform.localPosition=new Vector3(1.04f,1.174f,-.125f);
            liftLamp.type=LightType.Point;
            liftLamp.range=.21f;
            liftLamp.color=new Color(1f,.36f,.07f);
            liftLamp.intensity=.01f;
            liftLamp.enabled=false;
        }

        IEnumerator InspectElevator(){
            var standby=liftUp.color;
            liftUp.color=new Color32(255,110,26,255);
            liftLamp.enabled=true;
            opening.Begin(player,ArrivalDialogue.Scene.Elevator);
            while(opening.Active)yield return null;
            liftLamp.enabled=false;
            liftUp.color=standby;
        }

        void FindElevator(){
            if(level!=1||!Entered||player.transform.forward.x<.25f)return;
            var from=player.transform.position+Vector3.up*1.3f;
            var area=elevator.bounds;
            var near=area.ClosestPoint(from);
            if((near-from).sqrMagnitude>1.7f*1.7f)return;
            if(Physics.Linecast(from,near,out var hit,1,QueryTriggerInteraction.Ignore)&&hit.collider!=elevator)return;
            Offer(FocusKind.Elevator,elevator.transform,area:area);
        }
    }
}

using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const float eatDuration=.5f, biteAt=.45f;
        float eatStarted;
        const float cheeseBubbleDuration=1.1f;
        float cheeseBubbleUntil;
        Texture2D cheeseBubble;
        Transform cheeseWedge;
        Material cheeseMaterial;
        Vector3 wedgeCenter;
        float wedgeScale;
        internal bool EatingCheese {get;private set;}
        bool CanEatCheese=>!EatingCheese&&cheeseCount>0&&player.hp>0&&player.hp<100
            &&!player.Busy&&!player.TurningBack&&!InSequence;

        void EatCheese(){
            if(!CanEatCheese)return;
            cheeseBubbleUntil=0;
            if(InventoryOpen){
                CloseItemView();
                CloseInventory();
            }
            if(!cheeseWedge){
                var source=Resources.Load<GameObject>("Cheese/Wedge").GetComponentInChildren<MeshRenderer>();
                var model=Instantiate(source,player.transform,false);
                model.gameObject.layer=player.rightPalm.gameObject.layer;
                cheeseMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var gold=Resources.Load<Texture2D>("Cheese/Gold");
                cheeseMaterial.SetTexture("_BaseMap",gold);
                cheeseMaterial.SetFloat("_Smoothness",.26f);
                cheeseMaterial.EnableKeyword("_EMISSION");
                cheeseMaterial.SetTexture("_EmissionMap",gold);
                cheeseMaterial.SetColor("_EmissionColor",new Color(.105f,.09f,.065f));
                model.sharedMaterial=cheeseMaterial;
                var bounds=model.GetComponent<MeshFilter>().sharedMesh.bounds;
                wedgeCenter=bounds.center;
                wedgeScale=.092f/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
                cheeseWedge=model.transform;
            }
            player.ShowEquipment(false);
            eatStarted=Time.time;
            EatingCheese=true;
        }

        void StopEatingCheese(){
            EatingCheese=false;
            cheeseWedge.gameObject.SetActive(false);
            player.ShowEquipment(true);
        }

        void UpdateCheese(){
            if(player.hp<=0||player.TurningBack||opening&&opening.BlocksInput){
                StopEatingCheese();
                return;
            }
            if(Time.time-eatStarted<eatDuration)return;
            StopEatingCheese();
            if(cheeseCount<=0||player.hp>=100)return;
            player.hp=Mathf.Min(100,player.hp+cheeseHealing);
            cheeseCount--;
            cheeseBubbleUntil=Time.time+cheeseBubbleDuration;
            if(ReadControls){
                PlayerPrefs.SetInt(cheeseKey,cheeseCount);
                PlayerPrefs.Save();
            }
        }

        void DrawCheeseBubble(){
            float remaining=cheeseBubbleUntil-Time.time;
            if(remaining<=0||Event.current.type!=EventType.Repaint||!head||player.hp<=0||InSequence)return;
            var view=player.view;
            var anchor=view.WorldToViewportPoint(head.position+view.transform.right*.22f+view.transform.up*.1f);
            if(anchor.z<=view.nearClipPlane)return;
            if(!cheeseBubble)cheeseBubble=Resources.Load<Texture2D>("Cheese/GoodBubble");
            if(!cheeseBubble)return;

            // Pop from the speech tail and drift up as it fades.
            float age=cheeseBubbleDuration-remaining;
            float pop=Mathf.SmoothStep(.55f,1.09f,age/.13f)-.09f*Mathf.SmoothStep(0,1,(age-.13f)/.1f);
            float width=134*pop,height=width*cheeseBubble.height/cheeseBubble.width;
            float x=uiBounds.x+anchor.x*uiBounds.width-width*.08f;
            float y=uiBounds.yMax-anchor.y*uiBounds.height-height-16*age;
            x=Mathf.Clamp(x,uiBounds.x+10,uiBounds.xMax-width-10);
            y=Mathf.Clamp(y,uiBounds.y+10,uiBounds.yMax-height-10);
            GUI.color=new Color(1,1,1,Mathf.SmoothStep(0,1,remaining/.22f));
            GUI.DrawTexture(new Rect(x,y,width,height),cheeseBubble);
            GUI.color=Color.white;
        }

        // Overlay the bite on the current gait without disturbing the left-hand torch.
        internal void PoseCheese(){
            float t=Mathf.Clamp01((Time.time-eatStarted)/eatDuration);
            float lift=Mathf.SmoothStep(0,1,t/biteAt)*(1-Mathf.SmoothStep(0,1,(t-.69f)/.31f));
            float bite=Mathf.SmoothStep(0,1,(t-.5f)/.17f);
            var body=player.transform;
            head.rotation=Quaternion.AngleAxis((10+5*bite)*lift,body.right)*head.rotation;
            var fingers=(index.position+little.position)*.5f-hand.position;
            var basis=Quaternion.LookRotation(fingers,index.position-little.position);
            var palm=body.rotation*Quaternion.LookRotation(new Vector3(-.66f,.69f,-.29f),new Vector3(-.4f,.3f,1f));
            var mouth=head.position+body.TransformDirection(.01f,-.008f,.139f-.015f*bite);
            var wrist=mouth+palm*new Vector3(.026f,0,-.085f);
            var arc=body.TransformDirection(.095f,0,.15f)*Mathf.Sin(lift*Mathf.PI);
            PoseRightArm(Vector3.Lerp(hand.position,wrist,lift)+arc,
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,lift),
                body.TransformDirection(.79f,-1,.14f));
            AlignRightWrist(0,lift);
            float grip=Mathf.SmoothStep(0,1,lift*3);
            for(int i=0;i<player.gripJoints.Length;i++){
                var joint=player.gripJoints[i];
                joint.localRotation=Quaternion.Slerp(joint.localRotation,player.closedGrip[i],grip*(i<2?.7f:.48f));
            }
            float size=wedgeScale*grip*(1-bite);
            cheeseWedge.gameObject.SetActive(size>0);
            if(size<=0)return;
            var hold=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var turn=hold*Quaternion.Euler(78,0,20);
            cheeseWedge.localScale=Vector3.one*size;
            cheeseWedge.SetPositionAndRotation(hand.position+hold*new Vector3(-.026f,0,.085f)-turn*(wedgeCenter*size),turn);
        }
    }
}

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

        const string linenCheeseKey=cheeseKey+".linen";
        const int cheesePerLoad=3;
        // Locations are save bits. Keep the four loose loads, table and shelf slots in order.
        static readonly Vector3[] linenSpots={
            new(-3.85f,.988f,38.48f),new(-6.38f,.644f,37.02f),
            new(-6.37f,.407f,39.79f),new(-2.65f,.75f,35.18f),
            new(-4.90f,.853f,41.29f),
            new(-6.48f,.901f,41.32f),new(-7.385f,1.296f,40.38f),
            new(-7.505f,.956f,38.12f),new(-2.335f,1.30f,36.38f)
        };
        readonly Transform[] linenCheese=new Transform[linenSpots.Length];
        int collectedLinen;
        bool nearLinenCheese;
        float linenNoticeUntil;

        Material CheeseFinish(){
            if(!cheeseMaterial){
                cheeseMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var gold=Resources.Load<Texture2D>("Cheese/Gold");
                cheeseMaterial.SetTexture("_BaseMap",gold);
                cheeseMaterial.SetFloat("_Smoothness",.26f);
                cheeseMaterial.EnableKeyword("_EMISSION");
                cheeseMaterial.SetTexture("_EmissionMap",gold);
                cheeseMaterial.SetColor("_EmissionColor",new Color(.105f,.09f,.065f));
            }
            return cheeseMaterial;
        }

        void PrepareLinenCheese(){
            var room=floors[0].transform.Find("Linen room");
            var source=Resources.Load<GameObject>("Cheese/Wedge").GetComponentInChildren<MeshRenderer>();
            var bounds=source.GetComponent<MeshFilter>().sharedMesh.bounds;
            float scale=.109f/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            for(int i=0;i<linenSpots.Length;i++){
                var stash=linenCheese[i]=new GameObject("Linen cheese "+i).transform;
                stash.SetParent(room,false);
                stash.localPosition=linenSpots[i];
                stash.localRotation=Quaternion.Euler(0,i==8?90:i is 6 or 7?-90:0,0);
                for(int j=0;j<cheesePerLoad;j++){
                    var piece=Instantiate(source,stash,false);
                    piece.gameObject.layer=11;
                    piece.sharedMaterial=CheeseFinish();
                    var tr=piece.transform;
                    tr.localRotation=Quaternion.Euler(0,j*28-23,0)*source.transform.localRotation;
                    tr.localScale=Vector3.one*scale;
                    tr.localPosition=new Vector3((j-1)*.088f,0,j==1?-.046f:0);
                    tr.position+=Vector3.up*(stash.position.y-piece.bounds.min.y);
                }
                var glint=stash.position+Vector3.up*.042f;
                if(i>=5)glint-=stash.forward*.16f;
                var sparkle=PickupSparkle(stash,glint);
                sparkle.transform.localScale*=.42f;
            }
        }

        void RestoreCheese(int count,int collected){
            cheeseCount=Mathf.Clamp(count,0,startingCheese+linenSpots.Length*cheesePerLoad);
            collectedLinen=collected&((1<<linenSpots.Length)-1);
            for(int i=0;i<linenCheese.Length;i++)
                linenCheese[i].gameObject.SetActive((collectedLinen&(1<<i))==0);
        }

        void SaveCheese(){
            PlayerPrefs.SetInt(cheeseKey,cheeseCount);
            PlayerPrefs.SetInt(linenCheeseKey,collectedLinen);
        }

        bool TryLinenCheese(bool use){
            if(!Entered||level!=0||BlockInput||player.Busy||EatingCheese)return false;
            var p=player.transform.position;
            if(p.z<34.5f||p.x< -8||p.x> -1.7f)return false;
            var from=p+Vector3.up*1.18f;
            var forward=Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
            int best=-1;
            float score=float.PositiveInfinity;
            for(int i=0;i<linenCheese.Length;i++){
                var stash=linenCheese[i];
                if(!stash.gameObject.activeInHierarchy)continue;
                var delta=Vector3.ProjectOnPlane(stash.position-from,Vector3.up);
                if(delta.sqrMagnitude>1.5f*1.5f||Vector3.Dot(forward,delta.normalized)<.55f)continue;
                float miss=Vector3.Cross(forward,delta).sqrMagnitude+.12f*delta.sqrMagnitude;
                if(miss>=score)continue;
                if(Physics.Linecast(from,stash.position+Vector3.up*.075f,out var hit,1,QueryTriggerInteraction.Ignore)
                    &&hit.collider.bounds.SqrDistance(stash.position)>.01f)continue;
                best=i;
                score=miss;
            }
            if(best<0)return false;
            nearLinenCheese=!use;
            if(!use)return true;
            bool first=collectedLinen==0;
            collectedLinen|=1<<best;
            linenCheese[best].gameObject.SetActive(false);
            cheeseCount+=cheesePerLoad;
            PlayItemPickup();
            if(ReadControls){SaveCheese();PlayerPrefs.Save();}
            linenNoticeUntil=Time.time+2f;
            if(first)opening.Begin(player,ArrivalDialogue.Scene.LinenCheese);
            return true;
        }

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
                model.sharedMaterial=CheeseFinish();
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
                SaveCheese();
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

        // Base and tip for each finger, index to little, then thumb.
        static readonly float[] cheeseCurl={.13f,.68f, .18f,.65f, .21f,.60f, .22f,.52f, 1f,.88f};

        // Overlay the bite on the current gait without disturbing the left-hand torch.
        internal void PoseCheese(){
            float t=Mathf.Clamp01((Time.time-eatStarted)/eatDuration);
            float lift=Mathf.SmoothStep(0,1,t/biteAt)*(1-Mathf.SmoothStep(0,1,(t-.69f)/.31f));
            float bite=Mathf.SmoothStep(0,1,(t-.5f)/.17f);
            var body=player.transform;
            head.rotation=Quaternion.AngleAxis((10+5*bite)*lift,body.right)*head.rotation;
            var fingers=(index.position+little.position)*.5f-hand.position;
            var basis=Quaternion.LookRotation(fingers,index.position-little.position);
            // The index edge faces in toward the lips. The thumb supports the lower face.
            var palm=body.rotation*Quaternion.LookRotation(new Vector3(-.59f,.81f,-.08f),new Vector3(-.03f,-.12f,-1));
            var offset=new Vector3(-.046f,.003f,.074f);
            var mouth=head.position+body.TransformDirection(.01f,-.013f,.168f-.024f*bite);
            var wrist=mouth-palm*offset;
            // Start from the animated elbow plane so the running arm doesn't flip on entry.
            float arc=Mathf.Sin(lift*Mathf.PI);
            var bend=Vector3.ProjectOnPlane(elbow.position-arm.position,hand.position-arm.position).normalized;
            var pole=Vector3.Slerp(bend,body.TransformDirection(.79f,-1,.14f),Mathf.SmoothStep(0,1,lift*1.7f));
            PoseRightArm(Vector3.Lerp(hand.position,wrist,lift)+body.TransformDirection(.095f,0,.15f)*arc,
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,lift),
                pole);
            AlignRightWrist(arc,lift);
            float grip=Mathf.SmoothStep(0,1,lift*5);
            float remaining=Mathf.SmoothStep(0,1,lift*3)*(1-bite);
            float pinch=1-remaining;
            var hold=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            for(int i=0;i<cheeseCurl.Length;i++){
                var joint=player.gripJoints[i];
                float curlAmount=cheeseCurl[i]+(i<8&&i%2==0?.22f*pinch:0);
                var curl=Quaternion.Slerp(Quaternion.identity,player.closedGrip[i],curlAmount);
                joint.localRotation=Quaternion.Slerp(joint.localRotation,curl,grip);
            }
            var thumb=player.gripJoints[8];
            thumb.rotation=Quaternion.AngleAxis((-24+35*pinch)*grip,hold*Vector3.up)*thumb.rotation;
            float size=wedgeScale*remaining;
            cheeseWedge.gameObject.SetActive(size>0);
            if(size<=0)return;
            offset+=new Vector3(.005f,.010f,.008f)*pinch;
            var turn=hold*Quaternion.Euler(7,0,-90);
            cheeseWedge.localScale=Vector3.one*size;
            cheeseWedge.SetPositionAndRotation(hand.position+hold*offset-turn*(wedgeCenter*size),turn);
        }
    }
}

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
            &&!player.Busy&&!player.TurningBack&&!InSequence&&!ViewingBoard;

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

        const int ultrasoundPerLoad=7;
        // Save bit order: visitor chair, linen hamper, foot of the exam table.
        static readonly Vector3[] ultrasoundSpots={
            new(-10.13f,.425f,25.40f),new(-11.92f,.834f,22.69f),new(-13.79f,.701f,24.63f)
        };
        // Contact heights relative to each bundle, following the seat and fabric folds.
        static readonly float[][] wedgeOffsets={
            new[]{0f,.006f,.020f,.023f,.019f,.007f,-.003f},
            new[]{0f,.036f,.004f,-.006f,-.007f,.004f,-.013f},
            new[]{0f,.006f,.003f,.004f,.005f,.009f,0f}
        };
        readonly Transform[] ultrasoundCheese=new Transform[ultrasoundSpots.Length];
        int collectedUltrasound;

        Material CheeseFinish(){
            if(!cheeseMaterial){
                cheeseMaterial=sceneAssets.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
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
            for(int i=0;i<linenSpots.Length;i++){
                float yaw=i==8?90:i is 6 or 7?-90:0;
                linenCheese[i]=PlaceCheese(room,"Linen cheese "+i,linenSpots[i],yaw,shelf:i>=5);
            }
        }

        void PrepareUltrasoundCheese(){
            for(int i=0;i<ultrasoundSpots.Length;i++){
                var stash=PlaceCheese(ultrasound.transform,"Ultrasound cheese "+i,ultrasoundSpots[i],i*37,wedgeOffsets[i]);
                ultrasoundCheese[i]=stash;
                stash.gameObject.SetActive((collectedUltrasound&(1<<i))==0);
            }
        }

        Transform PlaceCheese(Transform room,string name,Vector3 position,float yaw,float[] offsets=null,bool shelf=false){
            var source=Resources.Load<GameObject>("Cheese/Wedge").GetComponentInChildren<MeshRenderer>();
            var bounds=source.GetComponent<MeshFilter>().sharedMesh.bounds;
            bool bundle=offsets!=null;
            int count=bundle?ultrasoundPerLoad:cheesePerLoad;
            float scale=(bundle ? .084f : .109f)/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            var stash=new GameObject(name).transform;
            stash.SetParent(room,false);
            stash.localPosition=position;
            stash.localRotation=Quaternion.Euler(0,yaw,0);
            for(int j=0;j<count;j++){
                var piece=Instantiate(source,stash,false);
                piece.gameObject.layer=11;
                piece.sharedMaterial=CheeseFinish();
                var tr=piece.transform;
                if(bundle){
                    // One central wedge, with six around it.
                    var turn=Quaternion.Euler(0,j*60,0);
                    tr.localRotation=turn*source.transform.localRotation;
                    tr.localPosition=j==0?Vector3.zero:turn*Vector3.forward*.097f;
                }else{
                    tr.localRotation=Quaternion.Euler(0,j*28-23,0)*source.transform.localRotation;
                    tr.localPosition=new Vector3((j-1)*.088f,0,j==1?-.046f:0);
                }
                tr.localScale=Vector3.one*scale;
                float surface=stash.position.y+(bundle?offsets[j]:0f);
                tr.position+=Vector3.up*(surface-piece.bounds.min.y);
            }
            var glint=stash.position+Vector3.up*.042f;
            if(shelf)glint-=stash.forward*.16f;
            var sparkle=PickupSparkle(stash,glint);
            sparkle.transform.localScale*=.42f;
            return stash;
        }

        void RestoreCheese(HospitalEntry entry){
            if(entry.ReachedFilm)
                RestoreCheese(startingCheese+linenSpots.Length*cheesePerLoad+ultrasoundSpots.Length*ultrasoundPerLoad,
                    (1<<linenSpots.Length)-1,(1<<ultrasoundSpots.Length)-1);
            else if(entry.FirstFloorComplete)
                RestoreCheese(startingCheese+linenSpots.Length*cheesePerLoad,(1<<linenSpots.Length)-1);
            else
                RestoreCheese(entry.Load?progress.cheese:startingCheese,entry.Value(progress.linenCheese),entry.Value(progress.ultrasoundCheese));
        }

        void RestoreCheese(int count,int collected,int ultrasoundMask=0){
            cheeseCount=Mathf.Clamp(count,0,startingCheese+linenSpots.Length*cheesePerLoad+ultrasoundSpots.Length*ultrasoundPerLoad);
            collectedLinen=collected&((1<<linenSpots.Length)-1);
            collectedUltrasound=ultrasoundMask&((1<<ultrasoundSpots.Length)-1);
            for(int i=0;i<linenCheese.Length;i++)
                linenCheese[i].gameObject.SetActive((collectedLinen&(1<<i))==0);
            for(int i=0;i<ultrasoundCheese.Length;i++)
                if(ultrasoundCheese[i])ultrasoundCheese[i].gameObject.SetActive((collectedUltrasound&(1<<i))==0);
        }

        // Only SaveEntry commits the count and pickup locations so retries rewind both together.
        void SaveCheese(){
            progress.cheese=cheeseCount;
            progress.linenCheese=collectedLinen;
            progress.ultrasoundCheese=collectedUltrasound;
        }

        void FindCheese(){
            if(!Entered||level>1)return;
            var p=player.transform.position;
            if(level==0){
                if(p.z<34.5f||p.x< -8||p.x> -1.7f)return;
            }else if(p.x< -16||p.x> -8.5f||p.z<22||p.z>26)return;
            var from=p+Vector3.up*1.18f;
            var loads=level==1?ultrasoundCheese:linenCheese;
            var size=level==1?new Vector3(.28f,.1f,.28f):new Vector3(.27f,.1f,.19f);
            for(int i=0;i<loads.Length;i++){
                var stash=loads[i];
                if(!stash||!stash.gameObject.activeInHierarchy)continue;
                if(Vector3.ProjectOnPlane(stash.position-from,Vector3.up).sqrMagnitude>1.5f*1.5f)continue;
                if(Physics.Linecast(from,stash.position+Vector3.up*.075f,out var hit,1,QueryTriggerInteraction.Ignore)
                    &&hit.collider.bounds.SqrDistance(stash.position)>.01f)continue;
                Offer(FocusKind.Cheese,stash,i,new Bounds(stash.position+Vector3.up*.04f,size));
            }
        }
        int CheesePerPickup=>level==1?ultrasoundPerLoad:cheesePerLoad;
        void TakeCheese(){
            if(!focus.root||!focus.root.gameObject.activeInHierarchy)return;
            bool first=level==0&&collectedLinen==0;
            if(level==1)collectedUltrasound|=1<<focus.index;
            else collectedLinen|=1<<focus.index;
            focus.root.gameObject.SetActive(false);
            int amount=CheesePerPickup;
            cheeseCount+=amount;
            PlayItemPickup(ItemView.Cheese,amount);
            if(first)opening.Begin(player,ArrivalDialogue.Scene.LinenCheese);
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

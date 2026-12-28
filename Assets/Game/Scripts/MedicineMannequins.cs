using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Offsets from each doorway, in the same order looking into either room.
        // The centre aisle, door swings and furniture in both rooms stay clear.
        static readonly (float x,float z,string model,float yaw,float otherYaw,float tilt)[] figureSpots={
            (-1.45f, .62f,"Folded",     62,194, 14),
            (-1.05f,1.98f,"Signal",    163, 41,-12),
            (-1.52f,3.07f,"Reach",      77,218, 18),
            (-1.83f,4.52f,"Listener",  203, 93,-22),
            ( 1.40f,1.47f,"Hollow",    318,182, 12),
            (  .57f,2.38f,"Shattered", 166,283,-15),
            ( -.06f,3.53f,"Severed",   287,151, 22),
            (  .01f,5.06f,"Listener",  138,260,-17)
        };

        // The first sketch pairs the same poses across the aisle, except for the traitor.
        // Two ordinary raised hands keep the clue about the tilted head meaningful.
        static readonly (string model,float yaw,float pitch,float turn,float tilt)[] traitorRoomPoses={
            ("Folded",    128, 22, 25, -8),
            ("Signal",    208,-14,-26,-16),
            ("Reach",     104, 10, 32,  5),
            ("Listener",  167, -8, 14, 26),
            ("Hollow",    239, 24,-30,-12),
            ("Shattered", 150,-15, 32,  9),
            ("Severed",   216, 18, 17,-24),
            ("Signal",    119, 12, 21,  0)
        };

        sealed class MedicineFigure {
            public Transform body,head;
            public CapsuleCollider collider;
        }

        MedicineFigure[] medicineFigures;
        Transform figureBook;
        GameObject figureGlint;
        Texture2D figurePage;
        bool figureBlackout;
        bool FindingTraitor=>progress.mannequinOdd>0;
        // The saved index picks the altered model. Either room's half of that pair is valid.
        int TraitorSpot=>(progress.mannequinOdd-1)%figureSpots.Length;

        bool FigureSearchPending=>progress.mannequinPair>=0&&progress.mannequinRounds<3&&!releasedDoors.Contains(DoorId.CT);

        void PlaceInternalMedicineFigures(){
            if(medicineFigures!=null||!FigureSearchPending)return;
            if(progress.mannequinOdd==0){
                progress.mannequinOdd=Random.Range(1,2*figureSpots.Length+1);
                MarkProgressChanged();
            }
            medicineFigures=new MedicineFigure[figureSpots.Length];
            for(int i=0;i<figureSpots.Length;i++)
                medicineFigures[i]=PlaceFigure(internalMedicine.transform,-5.5f,i,i);
            ShowFigureBook(FindingTraitor?"TraitorSketch":"ScapegoatSketch");
        }

        void ShowFigureBook(string sketchName){
            figurePage=Resources.Load<Texture2D>("WardClutter/"+sketchName);
            if(figureBook){
                var paper=figureBook.GetComponentInChildren<MeshRenderer>();
                var print=new MaterialPropertyBlock();
                paper.GetPropertyBlock(print);
                print.SetTexture("_BaseMap",figurePage);
                paper.SetPropertyBlock(print);
                figureGlint.SetActive(!progress.mannequinClueRead);
                return;
            }
            figureBook=PlaceSheet(internalMedicine.transform,"Child's sketchbook",figurePage,-8);
            figureBook.localScale=new Vector3(.54f/.084f,.36f/.126f,1);
            figureBook.localPosition=new Vector3(-5.5f,.035f,37.72f);
            figureGlint=PickupSparkle(internalMedicine.transform,figureBook.position,!progress.mannequinClueRead);
            figureGlint.transform.localScale*=.64f;
            figureGlint.transform.position=figureBook.position+Vector3.up*.075f;
        }

        void CheckChildSearch(){
            if(pediatricScare!=PediatricStage.Escaped)return;
            if(progress.mannequinPair<0&&!figureBook)ShowFigureBook("FindMeSketch");
            if(!FigureSearchPending)return;
            int count=figureSpots.Length;
            // A checkpoint can resume between the ambush and the first visit.
            if(medicineFigures==null)PlaceInternalMedicineFigures();
            if(medicineFigures.Length>count)return;
            bool first=progress.mannequinPair==0;
            if(first){
                var p=player.transform.position;
                if(p.z<=35.5f||p.z>=42||p.x<=-9||p.x>=-2.5f||player.Busy||EatingCheese||BlockInput)return;
                progress.mannequinPair=Random.Range(1,count+1);
                MarkProgressChanged();
            }

            // Populate pediatrics on the exact frame the line opens, or restore a saved pair.
            PopulatePediatrics();
            if(first)opening.Begin(player,ArrivalDialogue.Scene.MedicineFigures);
        }

        void PopulatePediatrics(){
            int count=figureSpots.Length;
            int match=progress.mannequinPair-1;
            System.Array.Resize(ref medicineFigures,count*2);
            for(int i=0;i<count;i++){
                int other=(i+count-1)%count;
                if(other==match)other=(other+count-1)%count;
                medicineFigures[count+i]=PlaceFigure(pediatrics.transform,-11.6f,i,i==match?i:other);
            }
        }

        MedicineFigure PlaceFigure(Transform room,float doorX,int spotIndex,int modelIndex){
            var spot=figureSpots[spotIndex];
            var anchor=new GameObject("Clinic mannequin "+(spotIndex+1)).transform;
            anchor.SetParent(room,false);
            anchor.localPosition=new Vector3(doorX+spot.x,0,35.5f+spot.z);
            int index=spotIndex+(room==pediatrics.transform?figureSpots.Length:0);
            bool different=spotIndex!=modelIndex;
            string model=figureSpots[modelIndex].model;
            float yaw=different?spot.otherYaw:spot.yaw;
            float pitch=different?-23:12,turn=different?-22:18,tilt=different?-2*spot.tilt:spot.tilt;
            if(FindingTraitor){
                (model,yaw,pitch,turn,tilt)=traitorRoomPoses[spotIndex];
                if(index+1==progress.mannequinOdd)
                    (model,yaw,pitch,turn,tilt)=("Signal",180f,0f,0f,32f);
                else if(model=="Signal"&&TraitorSpot==spotIndex)
                    model="Folded";
            }
            var body=Instantiate(mannequins.transform.Find(model),anchor,true);
            var head=body.Find("Head");
            body.localPosition=Vector3.zero;
            body.localRotation=Quaternion.Euler(-90,yaw,0);
            head.rotation=Quaternion.Euler(pitch,yaw+turn,tilt);
            body.gameObject.SetActive(true);
            var capsule=anchor.gameObject.AddComponent<CapsuleCollider>();
            capsule.radius=.225f;
            capsule.height=1.72f;
            capsule.center=Vector3.up*.86f;
            return new MedicineFigure{body=body,head=head,collider=capsule};
        }

        void ReadFigureBook(){
            if(progress.mannequinClueRead)return;
            progress.mannequinClueRead=true;
            figureGlint.SetActive(false);
            MarkProgressChanged();
        }

        void FindMedicineFigures(){
            if(level!=1)return;
            var from=player.transform.position+Vector3.up*1.29f;
            if(from.z<=35.5f||from.z>=42||from.x<=-16||from.x>=-2.5f)return;
            if(figureBook&&progress.mannequinPair!=0&&(player.transform.position-figureBook.position).sqrMagnitude<2.25f*2.25f)
                Offer(FocusKind.Sheet,figureBook,(int)RecordId.FigureBook);
            if(medicineFigures==null||progress.mannequinPair<=0||!progress.mannequinClueRead)return;
            int first=from.x< -9?figureSpots.Length:0;
            for(int i=first;i<first+figureSpots.Length;i++){
                var f=medicineFigures[i];
                var area=f.collider.bounds;
                if(area.SqrDistance(from)>1.4f*1.4f)continue;
                var aim=area.center+Vector3.up*.36f;
                if(Physics.Linecast(from,aim,out var hit,1,QueryTriggerInteraction.Ignore)&&hit.collider!=f.collider)continue;
                Offer(FocusKind.MedicineFigure,f.body,i,area);
            }
        }

        IEnumerator InspectMedicineFigure(int index){
            if(!progress.mannequinClueRead||medicineFigures==null||InSequence)yield break;
            focus=default;
            showAim=false;
            InSequence=true;
            try{
                bool first=FindingTraitor;
                int answerSpot=first?TraitorSpot:progress.mannequinPair-1;
                if(index%figureSpots.Length!=answerSpot){
                    yield return FigureStrike(medicineFigures[index]);
                    if(player.hp<=0)yield break;
                    int misses=++progress.mannequinMistakes;
                    MarkProgressChanged();
                    if(misses is 2 or 4){
                        var hint=first
                            ? (misses==2?ArrivalDialogue.Scene.TraitorHint:ArrivalDialogue.Scene.TraitorRooms)
                            : (misses==2?ArrivalDialogue.Scene.ScapegoatHint:ArrivalDialogue.Scene.ScapegoatRooms);
                        opening.Begin(player,hint);
                        while(opening.BlocksInput)yield return null;
                    }
                    yield break;
                }
                progress.mannequinMistakes=0;
                bool left=index>=figureSpots.Length;
                yield return FigureParty();
                FigureLights(false);
                foreach(var f in medicineFigures){
                    focusModels.Remove(f.body);
                    Destroy(f.collider.gameObject);
                }
                medicineFigures=null;
                progress.mannequinClueRead=false;
                if(first){
                    progress.mannequinOdd=-1;
                    PlaceInternalMedicineFigures();
                    PopulatePediatrics();
                    MarkProgressChanged();
                }else ShowFigureBook("FindMeSketch");
                yield return WaitForTorch(autoLight:false);
                if(!first){
                    yield return FigureChildEscape(left?-11.6f:-5.5f);
                    progress.mannequinPair=-1;
                    SaveEntry(left?Checkpoint.FiguresPediatrics:Checkpoint.FiguresMedicine);
                }
            }finally{
                if(figureBlackout)FigureLights(true);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }

        IEnumerator WaitForTorch(bool autoLight){
            double deadline=Time.timeAsDouble+3;
            bool prompted=false;
            while(true){
                yield return null;
                if(paused)continue;
                if(ReadControls&&Keyboard.current!=null&&(Down(Key.F)||Down(Key.Digit1)))break;
                if(prompted||Time.timeAsDouble<deadline)continue;
                if(autoLight)break;
                if(!ReadControls)continue;
                prompted=true;
                opening.Begin(player,progress.figureTorchHintSeen
                    ?ArrivalDialogue.Scene.FigureTorchReminder:ArrivalDialogue.Scene.FigureTorchHint);
                if(!progress.figureTorchHintSeen){
                    progress.figureTorchHintSeen=true;
                    MarkProgressChanged();
                }
            }
            if(prompted&&opening.Active)opening.Finish();
            FigureLights(true);
        }

        void FigureLights(bool on){
            figureBlackout=!on;
            player.flashlight.enabled=player.lightOn=on;
            RoomLighting(DarkRoom.None);
            cues.PlayOneShot(on?torchOn:torchOff,.62f);
        }

        IEnumerator FigureParty(){
            var overlay=new GameObject("Party poppers",typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(transform,false);
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder=opening.canvas.sortingOrder;
            var effect=new GameObject("Foil and streamers",typeof(RectTransform),typeof(CanvasRenderer),typeof(PrizeConfetti)).GetComponent<PrizeConfetti>();
            var rect=effect.rectTransform;
            rect.SetParent(overlay.transform,false);
            rect.anchorMin=rect.offsetMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.offsetMax=Vector2.zero;
            try{
                FilmSound("Foley/MannequinPrize",.62f);
                FilmSound("Foley/MannequinPop",.72f);
                yield return Shot(2.1f,u=>effect.Sample(2.1f*u));
            }finally{
                Destroy(overlay.gameObject);
            }
        }

        IEnumerator FigureChildEscape(float x){
            var lamp=player.flashlight;
            float power=lamp.intensity,lens=player.view.fieldOfView;
            var door=ClinicDoor(x,35.5f);
            float floor=player.transform.position.y;
            var start=new Vector3(x,floor,37.5f);
            var girl=PediatricChild.Spawn(floors[1].transform,start,Quaternion.identity);
            player.SetPlayerVisible(false);
            try{
                girl.eyes=1.65f;
                girl.Act("Lunge",1,0);
                var lunge=girl.clips["Lunge"];
                lunge.speed=0;
                FilmSound("Foley/PediatricAmbush",.37f);
                girl.voice.PlayOneShot(Resources.Load<AudioClip>("Foley/NeuroSpiderScream"),.19f);
                yield return Shot(.62f,u=>{
                    float drive=Soft(u*5);
                    lunge.time=.32f+.06f*drive+.14f*u;
                    girl.clips.Sample();
                    var skull=girl.head;
                    var face=skull.TransformPoint(0,.072f,.09f);
                    float distance=.73f-.42f*drive-.041f*u;
                    lamp.intensity=distance*distance*1.55f;
                    FilmShot(face+skull.forward*distance+Vector3.up*.016f,face,48,2.5f*(1-Soft(u*2)));
                });
                girl.voice.Stop();
                girl.eyes=0;
                if(!door.Open)PushDoor(door,1,cues,.34f);
                girl.Act("Rush",1.82f,.055f);
                lamp.intensity=power;
                var corner=new Vector3(x,floor,33.92f);
                var gone=corner+new Vector3(2.2f,0,-.22f);
                yield return Shot(1.55f,u=>{
                    girl.RunTo(u<.62f?Vector3.Lerp(start,corner,u/.62f):Vector3.Lerp(corner,gone,(u-.62f)/.38f));
                    FilmShot(new Vector3(x-.21f,floor+1.22f,39.28f-u*.84f),
                        new Vector3(x+.48f*u*u,floor+.88f,36.7f-1.58f*u),48-9*u);
                });
            }finally{
                Destroy(girl.gameObject);
                lamp.intensity=power;
                player.view.fieldOfView=lens;
                player.SetPlayerVisible(true);
                player.PlaceCamera(1);
            }
        }

        IEnumerator FigureStrike(MedicineFigure f){
            var origin=f.body.position;
            var rotation=f.body.rotation;
            var face=f.head.rotation;
            var delta=Vector3.ProjectOnPlane(player.transform.position-origin,Vector3.up);
            var axis=Vector3.Cross(Vector3.up,delta.normalized);
            var cam=player.view;
            var lamp=player.flashlight;
            var lens=cam.fieldOfView;
            var power=lamp.intensity;
            var motor=player.GetComponent<CharacterController>();
            player.SetPlayerVisible(false);
            // Cut to Horora's eyes. A shoulder camera hides the blow behind her hair.
            void StrikeView(float jolt){
                var eye=player.transform.position+Vector3.up*1.48f;
                var target=f.head.position+Vector3.up*.075f;
                FilmShot(eye,target,56,jolt);
                lamp.transform.position-=Vector3.up*.07f;
                lamp.intensity=2.1f*Mathf.Max(.075f,(eye-target).sqrMagnitude);
            }
            try{
                var turn=Quaternion.LookRotation(delta);
                yield return Shot(.18f,u=>{
                    f.head.rotation=Quaternion.Slerp(face,turn,Mathf.Min(1,u*2.7f));
                    StrikeView(0);
                });
                // Pivot from the planted feet, leaving a gap between the head and the lens.
                var tilt=Quaternion.AngleAxis(Mathf.Clamp((delta.magnitude-.36f)*39,5,51),axis);
                yield return Shot(.15f,u=>{
                    f.body.rotation=Quaternion.Slerp(rotation,tilt*rotation,u*u);
                    f.head.rotation=turn*Quaternion.Euler(-8*u,0,17*u);
                    StrikeView(0);
                });
                player.WardDamage(Resources.Load<AudioClip>("WardAudio/WardPatientImpact"));
                player.WardRecoil(origin);
                float offset=0;
                yield return Shot(.23f,u=>{
                    float distance=.32f*(1-(1-u)*(1-u));
                    motor.Move(delta.normalized*(distance-offset));
                    offset=distance;
                    StrikeView(5*(1-u));
                });
            }finally{
                f.body.rotation=rotation;
                f.head.rotation=face;
                cam.fieldOfView=lens;
                lamp.intensity=power;
                player.SetPlayerVisible(true);
                player.PlaceCamera(1);
            }
        }
    }
}

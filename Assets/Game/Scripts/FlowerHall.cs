using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public partial class HororaPlayer {
        // A released movement key means stop now. Do not count normal walking inertia.
        void WalkFlowerHall(Vector2 axes,bool run){
            var direction=TravelDirection(axes);
            FaceTravel(direction,Time.deltaTime);
            var before=transform.position;
            var travel=direction*((run?runSpeed:walkSpeed)*Time.deltaTime);
            travel.z=Max(travel.z,HospitalTour.flowerStart.z-before.z);
            motor.Move(travel-Vector3.up*(2*Time.deltaTime));
            UpdateTravelGait(before,axes,run);
            tour.FlowerStep(Vector3.ProjectOnPlane(transform.position-before,Vector3.up).sqrMagnitude>.0000001f,run);
        }
    }

    public sealed partial class HospitalTour {
        const string ctKeyName="CT실 열쇠";
        Transform ctDrop;
        internal static readonly Vector3 flowerStart=new(100,.015f,1.35f);
        static readonly Vector3 flowerSpot=new(100,.01f,19.4f);
        static readonly Vector3 flowerReturn=new(-11.44f,.015f,37.57f);
        const float flowerReturnPitch=30;
        PediatricChild counter;
        Transform farewell;
        bool readingFarewell;
        bool watching,caught,touched,leavingClinic,heardRunning;
        internal bool FlowerGame=>counter!=null;
        internal Vector3 FlowerFace=>flowerSpot+Vector3.up*.99f;
        internal float FlowerApproach=>SmoothStep(0,1,InverseLerp(3.3f,.75f,flowerSpot.z-player.transform.position.z));

        void CheckFlowerHall(){
            if(pediatricScare!=PediatricStage.Escaped||progress.mannequinPair>=0||releasedDoors.Contains(DoorId.CT))return;
            var p=player.transform.position;
            // Arm inside either puzzle room. Loading an earlier checkpoint in the hall isn't an exit.
            if(p.z>35.5f&&p.z<42&&p.x> -16&&p.x< -2.5f)leavingClinic=true;
            if(!leavingClinic||p.z>35.29f||player.Busy||EatingCheese)return;
            leavingClinic=false;
            StartCoroutine(PlayFlowers());
        }

        internal void FlowerStep(bool moved,bool run){
            if(caught||touched)return;
            if(watching&&moved){caught=true;return;}
            if(moved&&run)heardRunning=true;
            var d=player.transform.position-counter.transform.position;
            touched=d.x*d.x+d.z*d.z<.58f*.58f;
        }

        void FaceCounter(){
            player.Teleport(flowerStart);
            player.pitch=4;
            player.PlaceCamera(1);
        }

        // A short turn is rare and never follows another short turn. Give the first walk room.
        static float FlowerDelay(float previous){
            if(previous<=0)return Random.Range(3f,5f);
            if(previous>=1.5f&&Random.value<.06f)return Random.Range(.5f,.95f);
            return Random.Range(1.5f,5f);
        }

        IEnumerator PlayFlowers(){
            InSequence=true;
            focus=default;
            showAim=false;
            var cam=player.view;
            float lens=cam.fieldOfView;
            var beam=player.flashlight;
            float power=beam.intensity;
            GameObject hall=null;
            try{
                FigureLights(false);
                yield return WaitForTorch(autoLight:true);
                hall=BuildFlowerCorridor();
                beam.intensity=power*.55f;
                var scareChord=Resources.Load<AudioClip>("Foley/FlowerScare");
                var childShriek=Resources.Load<AudioClip>("Foley/NeuroSpiderScream");
                counter=PediatricChild.Spawn(hall.transform,flowerSpot,Quaternion.identity);
                counter.Act("Count",1,0);
                Physics.SyncTransforms();
                FaceCounter();
                // The cut lands on the far wall, then reveals the full distance to the child.
                yield return Shot(.87f,u=>{
                    FilmShot(flowerSpot+new Vector3(.32f,1.21f,-2.35f-.68f*u),FlowerFace,37+6*u);
                });
                cam.fieldOfView=Min(lens,42);
                FaceCounter();
                opening.Begin(player,ArrivalDialogue.Scene.FlowerGame);
                while(opening.BlocksInput)yield return null;
                yield return new WaitForSeconds(.3f);
                while(true){
                    caught=touched=watching=false;
                    counter.Act("Count",1,.045f);
                    float delay=0;
                    InSequence=false;
                    while(!caught&&!touched){
                        delay=FlowerDelay(delay);
                        heardRunning=false;
                        for(float t=0;t<delay&&!touched&&!heardRunning;t+=Time.deltaTime)yield return null;
                        if(touched)break;
                        counter.Act("LookBack",3.65f);
                        // With no chant, the start of the turn is the only warning.
                        for(float t=0;t<.31f&&!touched;t+=Time.deltaTime)yield return null;
                        if(touched)break;
                        watching=true;
                        float hold=Random.Range(.74f,1.27f);
                        for(float t=0;t<hold&&!caught;t+=Time.deltaTime)yield return null;
                        if(caught)break;
                        counter.Act("Return",2.85f);
                        for(float t=0;t<.15f&&!caught;t+=Time.deltaTime)yield return null;
                        watching=false;
                        if(!caught)counter.Act("Count");
                    }
                    InSequence=true;
                    if(touched)break;
                    yield return FlowerScare(scareChord,childShriek);
                    if(player.hp<=0)yield break;
                    FaceCounter();
                    yield return new WaitForSeconds(.45f);
                }

                counter=null;
                hall.SetActive(false);
                beam.intensity=power;
                var door=ClinicDoor(-11.6f,35.5f);
                door.Swing(0,1);
                player.Teleport(flowerReturn);
                player.yaw=180;
                player.pitch=flowerReturnPitch;
                player.transform.rotation=Quaternion.Euler(0,180,0);
                cam.fieldOfView=lens;
                Physics.SyncTransforms();
                player.PlaceCamera(1);
                // Teleport and camera placement both restore the player layer. Black it out last.
                FigureLights(false);
                HangFarewell();
                yield return WaitForTorch(autoLight:true);

                ctDrop.gameObject.SetActive(true);
                player.SetPlayerVisible(false);
                var key=ctDrop.GetComponentInChildren<MeshRenderer>().bounds.center;
                var paper=farewell.position;
                FilmShot(key+new Vector3(.16f,.74f,.84f),key,41);
                beam.intensity=1.55f;
                yield return FigureParty();
                yield return Shot(.84f,u=>{
                    float a=Soft(u);
                    var eye=Vector3.Lerp(key+new Vector3(.16f,.74f,.84f),paper+Vector3.forward*.93f,a);
                    FilmShot(eye,Vector3.Lerp(key,paper,a),41-6*a);
                    beam.intensity=Lerp(1.55f,.92f,a);
                });
                readingFarewell=true;
                try{yield return new WaitForSeconds(1.18f);}
                finally{readingFarewell=false;}
                // Keep the paper above the caption during Horora's reply.
                FilmShot(paper+new Vector3(.19f,.03f,1.36f),paper+new Vector3(.17f,-.09f,0),38);
                beam.intensity=2.1f;
                opening.Begin(player,ArrivalDialogue.Scene.FlowerFarewell);
                while(opening.BlocksInput)yield return null;
                pediatricScare=PediatricStage.Won;
                if(figureBook){
                    focusModels.Remove(figureBook);
                    Destroy(figureBook.gameObject);
                    Destroy(figureGlint);
                }
                SaveEntry(Checkpoint.Flowers);
            }finally{
                counter=null;
                Destroy(hall);
                watching=caught=touched=false;
                if(figureBlackout)FigureLights(true);
                beam.intensity=power;
                beam.enabled=player.lightOn;
                cam.fieldOfView=lens;
                player.SetPlayerVisible(true);
                if(!ending){
                    InSequence=false;
                    player.PlaceCamera(1);
                    resumeFrame=Time.frameCount;
                }
            }
        }

        void HangFarewell(){
            if(farewell)return;
            var door=ClinicDoor(-11.6f,35.5f);
            farewell=PlaceSheet(door.hinges[0],"Play again",Resources.Load<Texture2D>("WardClutter/PlayAgain"),0);
            farewell.localPosition=new Vector3(.354f,1.29f,.038f);
            farewell.localRotation=Quaternion.Euler(0,180,0);
            farewell.localScale=new Vector3(.63f/.084f,.42f/.126f,1);
        }

        IEnumerator FlowerScare(AudioClip chord,AudioClip shriek){
            var cam=player.view;
            var lamp=player.flashlight;
            float lens=cam.fieldOfView,power=lamp.intensity;
            player.SetPlayerVisible(false);
            var actor=counter.transform;
            var original=new Pose(actor.position,actor.rotation);
            var anim=counter.clips;
            counter.eyes=-1;
            actor.rotation=Quaternion.Euler(0,180,0);
            counter.Act("Lunge",1,0);
            var state=anim["Lunge"];
            state.speed=0;
            lamp.enabled=true;
            const float closeUp=.18f;
            var voice=counter.voice;
            float pitch=voice.pitch,volume=voice.volume;
            bool screamed=false;
            cues.PlayOneShot(chord,.35f);
            yield return Shot(.86f,u=>{
                // The chord hits on detection. The scream belongs to the face at the lens.
                if(!screamed&&u>=closeUp){
                    screamed=true;
                    voice.pitch=1.18f;
                    voice.PlayOneShot(shriek,.205f);
                }
                voice.volume=volume*(1-Soft((u-.78f)/.18f));
                state.time=.23f+.38f*Soft(u*1.85f);
                anim.Sample();
                var face=counter.head;
                var center=face.TransformPoint(0,.071f,.09f);
                float jolt=1-Soft((u-.14f)/.62f);
                float distance=.246f+.64f*(1-Soft(u/closeUp))+.02f*Cos(u*34)*jolt;
                var eye=center+face.forward*distance+face.up*.014f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(center-eye,face.up)*Quaternion.Euler(1.5f*jolt*Sin(u*77),0,7*Sin(u*12)*jolt));
                cam.fieldOfView=45;
                lamp.transform.SetPositionAndRotation(eye-face.up*.074f,Quaternion.LookRotation(center-eye+face.up*.074f));
                lamp.intensity=distance*distance*1.95f;
            });
            voice.Stop();
            voice.pitch=pitch;
            voice.volume=volume;
            actor.SetPositionAndRotation(original.position,original.rotation);
            counter.eyes=0;
            counter.Act("Count",1,0);
            player.SetPlayerVisible(true);
            cam.fieldOfView=lens;
            lamp.intensity=power;
            lamp.enabled=player.lightOn;
            player.WardDamage(null,20);
        }
    }
}

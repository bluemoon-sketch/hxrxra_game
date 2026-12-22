using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public partial class HororaPlayer {
        // A released movement key means stop now. Do not count normal walking inertia.
        void WalkFlowerHall(Vector2 axes){
            var direction=TravelDirection(axes);
            FaceTravel(direction,Time.deltaTime);
            var before=transform.position;
            var travel=direction*(walkSpeed*Time.deltaTime);
            travel.z=Min(travel.z,HospitalTour.flowerStart.z-before.z);
            travel.x=Clamp(before.x+travel.x,-8.12f,-5.36f)-before.x;
            motor.Move(travel-Vector3.up*(2*Time.deltaTime));
            UpdateTravelGait(before,axes,false);
            tour.FlowerStep(Vector3.ProjectOnPlane(transform.position-before,Vector3.up).sqrMagnitude>.0000001f);
        }
    }

    public sealed partial class HospitalTour {
        const string ctKeyName="CT실 열쇠";
        Transform ctDrop;
        internal static readonly Vector3 flowerStart=new(-6.53f,.015f,33.55f);
        static readonly Vector3 flowerSpot=new(-6.65f,.01f,26.57f);
        PediatricChild counter;
        bool watching,caught,touched;
        internal bool FlowerGame=>counter!=null;
        internal Vector3 FlowerFace=>flowerSpot+Vector3.up*.99f;
        internal float FlowerApproach=>SmoothStep(0,1,InverseLerp(3.3f,.75f,player.transform.position.z-flowerSpot.z));

        void CheckFlowerHall(){
            if(FlowerGame||pediatricScare!=PediatricStage.Escaped||player.Busy||EatingCheese||releasedDoors.Contains(DoorId.CT))return;
            var p=player.transform.position;
            if(p.x< -8.52f||p.x> -5||p.z<31.75f||p.z>35.46f)return;
            StartCoroutine(PlayFlowers());
        }

        internal void FlowerStep(bool moved){
            if(caught||touched)return;
            if(watching&&moved){caught=true;return;}
            var d=player.transform.position-counter.transform.position;
            touched=d.x*d.x+d.z*d.z<.58f*.58f;
        }

        void FaceCounter(){
            player.Teleport(flowerStart);
            player.yaw=181;player.pitch=8;
            player.transform.rotation=Quaternion.Euler(0,181,0);
            player.PlaceCamera(1);
        }

        IEnumerator PlayFlowers(){
            InSequence=true;
            focus=default;
            showAim=false;
            var floor=floors[1].transform;
            var body=player.transform;
            var cam=player.view;
            float lens=cam.fieldOfView;
            var beam=player.flashlight;
            float power=beam.intensity;
            var closed=new List<(HospitalDoor door,float side)>();
            var chants=new AudioClip[5];
            string[] takes={"A","A1","A2","B","C"};
            for(int i=0;i<takes.Length;i++)chants[i]=Resources.Load<AudioClip>("Foley/Flower"+takes[i]);
            counter=PediatricChild.Spawn(floor,flowerSpot,Quaternion.Euler(0,180,0));
            counter.Act("Count",1,0);
            var voice=counter.voice;
            voice.minDistance=6;
            voice.volume=.68f;
            try{
                // The partition closes off the south. Close actual leaves along the playable lane.
                foreach(var door in doors){
                    if(!door||door.transform.parent!=floor||door.heldOpen||!door.Open)continue;
                    var p=door.transform.localPosition;
                    if(p.x< -8.6f||p.x> -4.9f||p.z<26||p.z>35.6f)continue;
                    closed.Add((door,door.Side));
                }
                if(scopeExit.Open)doorAudio.Interior(cues,scopeExit,true);
                var from=body.position;
                var turn=body.rotation;
                var walk=Vector3.ProjectOnPlane(flowerStart-from,Vector3.up);
                var facing=walk.sqrMagnitude>.01f?Quaternion.LookRotation(walk):turn;
                float duration=Max(.52f,walk.magnitude/1.75f);
                player.SetCrouch(false);
                player.UpdateGait(walk.magnitude/duration,false);
                beam.enabled=true;
                beam.intensity=4;
                yield return Shot(duration,u=>{
                    foreach(var entry in closed)entry.door.Swing(1-Clamp01(u*duration/.42f),entry.side);
                    body.position=Vector3.Lerp(from,flowerStart,u);
                    body.rotation=Quaternion.Slerp(turn,facing,Soft(u*4));
                    FilmShot(new(-6.07f,1.16f,29.18f-.57f*u),flowerSpot+Vector3.up*.89f,38);
                });
                FaceCounter();
                beam.intensity=power;
                opening.Begin(player,ArrivalDialogue.Scene.FlowerGame);
                while(opening.BlocksInput)yield return null;
                yield return new WaitForSeconds(.3f);

                int previous=-1;
                while(true){
                    caught=touched=watching=false;
                    counter.Act("Count",1,.045f);
                    InSequence=false;
                    while(!caught&&!touched){
                        int take=previous<0?0:UnityEngine.Random.Range(0,chants.Length-1);
                        if(previous>=0&&take>=previous)take++;
                        previous=take;
                        voice.clip=chants[take];
                        voice.Play();
                        // A feint is one clip including its silence. Never use volume as a turn signal.
                        while(!touched&&(paused||voice.isPlaying))yield return null;
                        if(touched)break;
                        counter.Act("LookBack",3.65f);
                        for(float t=0;t<.13f&&!touched;t+=Time.deltaTime)yield return null;
                        watching=true;
                        float hold=UnityEngine.Random.Range(.74f,1.27f);
                        for(float t=0;t<hold&&!caught&&!touched;t+=Time.deltaTime)yield return null;
                        if(caught||touched)break;
                        counter.Act("Return",2.85f);
                        for(float t=0;t<.26f&&!caught;t+=Time.deltaTime)yield return null;
                        watching=false;
                        if(!caught)counter.Act("Count");
                    }
                    InSequence=true;
                    voice.Stop();
                    if(touched)break;
                    yield return FlowerScare();
                    if(player.hp<=0)yield break;
                    FaceCounter();
                    previous=-1;
                    yield return new WaitForSeconds(.45f);
                }

                // The key is a physical pickup. Only closing its inspection releases the CT door.
                var girl=counter.transform;
                var target=girl.position;
                player.SetPlayerVisible(false);
                FilmSound("Foley/NeuroClick",.36f);
                yield return Shot(.16f,u=>{
                    FilmShot(target+new Vector3(.62f,.96f,1.22f),target+Vector3.up*.72f,52);
                    beam.intensity=1.7f*(1-Soft(u));
                });
                counter.gameObject.SetActive(false);
                ctDrop.gameObject.SetActive(true);
                pediatricScare=PediatricStage.Won;
                progress.pediatricScare=(int)pediatricScare;
                MarkProgressChanged();
                yield return Shot(.95f,u=>{
                    beam.intensity=.38f*Soft(u*4);
                    FilmShot(target+new Vector3(.24f,.55f,.58f-.18f*u),ctDrop.position,32);
                });
                // Leave enough room for the floor pickup to be visible at the camera's pitch limit.
                player.Teleport(flowerSpot+new Vector3(.19f,0,1.55f));
                player.yaw=180;player.pitch=38;
                body.rotation=Quaternion.Euler(0,180,0);
            }finally{
                // Scope I stays shut. Other doors recover their actual pre-game state.
                foreach(var entry in closed)
                    if(entry.door&&entry.door!=scopeExit)entry.door.Swing(1,entry.side);
                if(counter)Destroy(counter.gameObject);
                counter=null;
                watching=caught=touched=false;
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

        IEnumerator FlowerScare(){
            var cam=player.view;
            var lamp=player.flashlight;
            float lens=cam.fieldOfView,power=lamp.intensity;
            player.SetPlayerVisible(false);
            var actor=counter.transform;
            var original=new Pose(actor.position,actor.rotation);
            var anim=counter.clips;
            counter.eyes=-1;
            actor.rotation=Quaternion.identity;
            counter.Act("Lunge",1,0);
            var state=anim["Lunge"];
            state.speed=0;
            lamp.enabled=true;
            FilmSound("Foley/NeuroFigureSting",.51f);
            yield return Shot(.86f,u=>{
                state.time=.23f+.38f*Soft(u*1.85f);
                anim.Sample();
                var face=counter.head;
                var center=face.TransformPoint(0,.071f,.09f);
                float jolt=1-Soft((u-.14f)/.62f);
                float distance=.246f+.64f*(1-Soft(u/.18f))+.02f*Cos(u*34)*jolt;
                var eye=center+face.forward*distance+face.up*.014f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(center-eye,face.up)*Quaternion.Euler(1.5f*jolt*Sin(u*77),0,7*Sin(u*12)*jolt));
                cam.fieldOfView=45;
                lamp.transform.SetPositionAndRotation(eye-face.up*.074f,Quaternion.LookRotation(center-eye+face.up*.074f));
                lamp.intensity=distance*distance*1.95f;
            });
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

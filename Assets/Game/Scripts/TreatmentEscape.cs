using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        float keyReach,doorPull,doorAngle,doorGap;

        IEnumerator EscapeTreatment(){
            if(InSequence||HasOrthoKey||!orthoDrop.gameObject.activeSelf)yield break;
            InSequence=true;
            focus=default;
            UpdateFocusOutline();
            var room=damagedStation;
            var body=player.transform;
            var motor=player.GetComponent<CharacterController>();
            bool torch=player.TorchEquipped,light=player.lightOn;
            float intensity=player.flashlight.intensity,fov=player.view.fieldOfView;
            var start=body.position;
            var floor=new Vector3(-1.64f,.016f,2.74f);
            var sill=treatmentDoor.transform.position;
            sill.y=floor.y;
            var exit=sill-Vector3.right*1.08f;
            var arm=new SurgeonReach(orthoDrop.parent,room.breach,true);
            var faceWall=Quaternion.Euler(0,90,0);
            var run=Quaternion.Euler(0,-90,0);
            try{
                player.StopLocomotion();
                motor.enabled=false;
                player.SetPlayerVisible(true);
                player.SetRoomTorch(false);
                player.ShowEquipment(false);
                player.flashlight.enabled=true;
                trialComputerScene=true;
                surgeonDodge=new HororaTumble(player);
                if(!yelpBubble)yelpBubble=Resources.Load<Texture2D>("HororaYelp");
                var key=orthoDrop.position;
                var lowEye=key+new Vector3(-.78f,.67f,-.92f);
                // Cut down to the key so every approach angle leads into the same stunt.
                body.SetPositionAndRotation(floor,faceWall);
                player.Animate("Crouch",.25f);
                yield return Shot(.47f,u=>{
                    keyReach=.63f*Soft(u);
                    FilmShot(lowEye,key+Vector3.up*.13f,43-6*u);
                });
                keyReach=0;
                player.Animate("Idle",.08f);
                room.Crack(8);
                FilmSound("PatientEscape/Breach",.88f);
                FilmSound("Foley/HeavyHitA",.74f);
                int cut=0;
                var recoil=new Vector3(-2.35f,floor.y,3.09f);
                yield return Shot(2.22f,u=>{
                    float t=u*2.22f;
                    float Ease(float a,float b)=>Soft((t-a)/(b-a));
                    arm.Saw(room.breach,t);
                    if(t<1)room.Scatter(t,0,14);
                    if(cut==0&&t>=.31f){
                        cut++;
                        FilmSound("Foley/HeavyAirA",.77f);
                        player.Animate("Crouch",.14f);
                    }
                    if(cut==1&&t>=.86f){
                        cut++;
                        player.Animate("Walk",.11f);
                        player.animationPlayer["Walk"].speed=-1.65f;
                    }
                    if(cut==2&&t>=1.05f){
                        cut++;
                        FilmSound("Foley/HeavyAirB",.86f);
                        FilmSound("Foley/CutterAirA",.58f);
                    }
                    if(cut==3&&t>=1.52f){
                        cut++;
                        player.Animate("Idle",.1f);
                        FilmSound("Foley/CastScrape",.44f);
                    }
                    float duck=Ease(.27f,.47f)*(1-Ease(.68f,.96f));
                    float leap=Ease(.92f,1.38f);
                    float guard=Ease(0,.13f)*(1-Ease(1.57f,2.14f));
                    dodgeArm=.51f*duck;
                    shieldFace=guard*(1-.86f*duck);
                    yelpScale=Ease(.06f,.15f)*(1+.14f*Sin(PI*Ease(.06f,.32f)))*(1-Ease(.8f,.97f));
                    body.position=Vector3.Lerp(floor,recoil,leap)+new Vector3(-.17f*guard,.075f*Sin(PI*leap),.09f*duck);
                    body.rotation=Quaternion.Euler(0,90+13*guard+17*leap,0);
                    var eye=new Vector3(-1.69f-.72f*leap,1.39f+.22f*leap,4.52f);
                    FilmShot(eye,new Vector3(-.50f-.40f*leap,1.13f-.16f*duck,2.52f),
                        67+4*leap,2.3f*Exp(-7*t)+.46f*Sin(PI*leap));
                });
                arm.actor.SetActive(false);
                room.Scatter(1,0,14);
                player.Animate("Walk",.07f);
                yield return Shot(.40f,u=>{
                    body.SetPositionAndRotation(Vector3.Lerp(recoil,floor,Soft(u)),Quaternion.Euler(0,120-30*Soft(u),0));
                    FilmShot(new Vector3(-2.78f,1.18f,3.98f),Vector3.Lerp(recoil+Vector3.up,key+Vector3.up*.35f,u),57);
                });
                player.Animate("Crouch",.16f);
                yield return Shot(.56f,u=>{
                    keyReach=Soft((u-.12f)/.60f);
                    // Lift the key with the fingers before cutting to the inspection view.
                    orthoDrop.position=key+new Vector3(-.08f,.13f,.03f)*Soft((u-.74f)/.26f);
                    FilmShot(lowEye,key+Vector3.up*.16f,50-7*u);
                });
                orthoDrop.gameObject.SetActive(false);
                keyReach=0;
                // Preserve the inspect/rotate view and its existing acquisition and save on close.
                Resume(true);
                BeginItemView(ItemView.OrthoKey);
                while(inspectingItem)yield return null;
                player.Animate("Idle",.22f);
                int beat=0;
                float lastHit=-1;
                yield return Shot(1.68f,u=>{
                    float t=1.68f*u;
                    while(beat<3&&t>=.1f+.42f*beat){
                        lastHit=t;
                        room.Crack(9+beat);
                        FilmSound(beat==1?"Foley/HeavyHitA":"Foley/HeavyHitB",.9f);
                        FilmSound(beat==2?"PatientEscape/Breach":"Foley/CastTileBreak",.58f+.14f*beat);
                        beat++;
                    }
                    for(int i=0;i<beat;i++)room.Scatter(t-.1f-i*.42f,i*12,12);
                    float shock=Exp(-5*(t-lastHit));
                    shieldFace=(.32f+.63f*shock)*(1-Soft((u-.75f)*4));
                    var eye=new Vector3(-2.43f,1.62f,3.57f);
                    FilmShot(eye,room.breach-Vector3.up*.20f,47-13*Soft(u),2.3f*shock);
                });
                room.Scatter(1);
                surgeonDodge=null;
                yield return FleeTreatment(floor,sill,exit,run,faceWall);
                surgeonDodge=null;
                yield return BlockTreatmentExit(sill);
            }finally{
                Destroy(arm.actor);
                barricade=null;
                trialComputerScene=false;
                surgeonDodge=null;
                keyReach=doorPull=dodgeArm=shieldFace=yelpScale=0;
                player.Teleport(HasOrthoKey?treatmentStand:start);
                player.yaw=90;
                player.pitch=8;
                body.rotation=faceWall;
                player.SetRoomTorch(torch);
                player.flashlight.enabled=player.lightOn=light;
                player.flashlight.intensity=intensity;
                player.ShowEquipment(true);
                player.view.fieldOfView=fov;
                player.animationPlayer.Sample();
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }

        IEnumerator FleeTreatment(Vector3 from,Vector3 sill,Vector3 exit,Quaternion run,Quaternion faceWall){
            var body=player.transform;
            bool open=treatmentDoor.Open;
            float side=open?treatmentDoor.Side:Sign(treatmentDoor.transform.forward.x);
            bool inward=side*treatmentDoor.transform.forward.x<0;
            var pivot=inward?sill-Vector3.right*.23f:exit;
            if(!open)doorAudio.Interior(cues,treatmentDoor,false);
            player.Animate("Run",.07f);
            int step=0;
            yield return Shot(1.32f,u=>{
                if(!open)treatmentDoor.Swing(Soft((u-.26f)/.32f),side);
                float turn=Soft(u/.21f);
                float dash=u<.2f?u*u/.32f:u>.8f?1-(1-u)*(1-u)/.32f:(u-.1f)/.8f;
                var pos=Vector3.Lerp(from,pivot,dash);
                body.SetPositionAndRotation(pos,Quaternion.Slerp(faceWall,run,turn));
                if(step<6&&u>=.13f+step*.15f)
                    FilmSound("WardAudio/Steps/HororaStep"+step++,.51f);
                if(u<.55f)
                    FilmShot(new Vector3(-1.16f,1.37f,3.95f),Vector3.Lerp(pos,sill,.38f)+Vector3.up,63);
                else
                    FilmShot(sill+new Vector3(-2.64f,1.43f,.54f),pos+Vector3.up*1.12f,57+11*Soft((u-.55f)/.45f));
            });
            player.Animate("Walk",.07f);
            player.animationPlayer["Walk"].speed=-1.32f;
            surgeonDodge=new HororaTumble(player);
            doorAudio.Interior(cues,treatmentDoor,true);
            bool slam=false;
            yield return Shot(1.02f,u=>{
                float turn=Soft(u/.27f);
                float close=Clamp01((u-.27f)/.38f);
                var pos=Vector3.Lerp(pivot,exit,Soft((u-.39f)/.45f));
                body.SetPositionAndRotation(pos,Quaternion.Slerp(run,faceWall,turn));
                doorPull=Soft((u-.13f)/.14f)*(1-Soft((u-.62f)/.19f));
                doorAngle=(inward?1:-1)*89*Deg2Rad*Soft(1-close*close);
                doorGap=sill.x-pos.x;
                treatmentDoor.Swing(1-close*close,side);
                if(!slam&&close>=1){
                    slam=true;
                    player.Animate("Idle",.20f);
                    FilmSound("Foley/WallHitA",.82f);
                }
                float shake=slam?1.6f*Exp(-9*(u-.65f)):0;
                FilmShot(sill+new Vector3(-2.72f,1.60f,-.87f),sill+Vector3.up*1.2f,54,shake);
            });
            treatmentDoor.Swing(0,side);
            Physics.SyncTransforms();
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum PediatricStage { Fresh, Wound, Escaped, Won }
        PediatricStage pediatricScare;

        void CheckPediatricScare(){
            if(pediatricScare>=PediatricStage.Escaped||!musicBox||!musicBox.isActiveAndEnabled)return;
            if(player.Busy||EatingCheese)return;
            if(pediatricScare==PediatricStage.Fresh){
                StartCoroutine(HearMusicBox());
                return;
            }
            if(!musicBox.Winding)musicBox.WindUp();
            var delta=player.transform.position-musicBox.transform.position;
            if(delta.z<0&&delta.x*delta.x+delta.z*delta.z<1.82f*1.82f)
                StartCoroutine(ChildAmbush());
        }

        IEnumerator HearMusicBox(){
            InSequence=true;
            var view=player.view;
            float lens=view.fieldOfView;
            var body=player.transform;
            var start=body.rotation;
            var box=musicBox.Area.center;
            var face=Quaternion.LookRotation(Vector3.ProjectOnPlane(box-body.position,Vector3.up));
            var lamp=player.flashlight;
            float power=lamp.intensity;
            try{
                player.SetCrouch(false);
                player.SetPlayerVisible(true);
                player.Flinch();
                var wide=new Vector3(-11.39f,1.55f,35.24f);
                var ceiling=new Vector3(-12.13f,2.04f,38.68f);
                lamp.enabled=true;
                lamp.intensity=2.7f;
                yield return ChildReaction(Resources.Load<Texture2D>("HororaArarak"),.5f,u=>{
                    flinch=Soft(u*5)*(1-Soft((u-.42f)/.58f));
                    FilmShot(wide,ceiling,61,1.8f*(1-Soft(u*2)));
                });
                flinch=0;
                musicBox.WindUp();
                player.Animate("Idle",.12f);
                yield return Shot(2,u=>body.rotation=Quaternion.Slerp(start,face,Soft((u-.28f)/.72f)));
                player.yaw=face.eulerAngles.y;
                player.pitch=12;
                // Clear the pigtails, then settle at the height of the carousel.
                var close=box+new Vector3(-.25f,.18f,-.51f);
                yield return Shot(5,u=>{
                    float dolly=Soft(u);
                    var eye=Vector3.Lerp(wide,close,dolly)+new Vector3(.55f,.86f,0)*Sin(PI*dolly);
                    var look=Vector3.Lerp(ceiling,box,Soft(u*1.48f));
                    lamp.intensity=Lerp(2.7f,.78f,Soft((dolly-.68f)/.32f));
                    FilmShot(eye,look,Lerp(61,34,dolly));
                });
                opening.Begin(player,ArrivalDialogue.Scene.MusicBox);
                while(opening.BlocksInput){
                    if(opening.Line==1){
                        var eye=body.position+new Vector3(1.24f,1.48f,1.32f);
                        FilmShot(eye,body.position+Vector3.up*1.33f,41);
                        lamp.intensity=1.65f;
                    }
                    yield return null;
                }
                pediatricScare=PediatricStage.Wound;
            }finally{
                flinch=0;
                view.fieldOfView=lens;
                lamp.intensity=power;
                lamp.enabled=player.lightOn;
                InSequence=false;
                player.PlaceCamera(1);
            }
        }

        // Screen-space marks follow the head, independent of the room's light level.
        IEnumerator ChildReaction(Texture2D sticker,float duration,System.Action<float> pose){
            bool question=!sticker;
            var overlay=new GameObject("Reaction",typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(transform,false);
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder=opening.canvas.sortingOrder;
            var rect=new GameObject("Balloon",typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(overlay.transform,false);
            float aspect=1;
            if(question){
                var text=rect.gameObject.AddComponent<Text>();
                text.font=opening.speaker.font;
                text.fontSize=108;
                text.fontStyle=FontStyle.Bold;
                text.alignment=TextAnchor.MiddleCenter;
                text.color=new Color(1,.94f,.68f);
                text.text="?";
                var rim=rect.gameObject.AddComponent<Outline>();
                rim.effectColor=new Color(.16f,.045f,.1f);
                rim.effectDistance=new Vector2(4,-4);
                rect.sizeDelta=Vector2.one*166;
            }else{
                var bubble=rect.gameObject.AddComponent<RawImage>();
                bubble.texture=localizedPrint.Read(sticker);
                aspect=(float)sticker.width/sticker.height;
                rect.sizeDelta=new Vector2(178,178/aspect);
            }
            try{
                for(float t=0;t<duration;t+=Time.deltaTime){
                    float u=t/duration;
                    pose(u);
                    var cam=player.view;
                    var anchor=cam.WorldToViewportPoint(head.position+cam.transform.up*.31f);
                    rect.anchorMin=rect.anchorMax=new Vector2(Clamp(anchor.x,.15f,.85f),Clamp(anchor.y+.065f,.19f,.90f));
                    rect.anchoredPosition=Vector2.zero;
                    rect.localRotation=Quaternion.Euler(0,0,question?-10+22*Soft(u*3):6);
                    float pop=.76f+.42f*Soft(t/.065f)-.18f*Soft((t-.065f)/.10f);
                    rect.localScale=Vector3.one*(pop*Min(cam.pixelHeight/720f,cam.pixelWidth/1280f));
                    yield return null;
                }
            }finally{
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
            }
        }

        IEnumerator ChildAmbush(){
            InSequence=true;
            var body=player.transform;
            var cam=player.view;
            var lamp=player.flashlight;
            float lens=cam.fieldOfView,power=lamp.intensity;
            var floor=floors[1].transform;
            Vector3 At(float x,float z)=>new(x,body.position.y,z);
            var stand=At(-11.43f,38.24f);
            var back=At(-10.49f,37.46f);
            var dark=At(-13.44f,39.96f);
            var door=ClinicDoor(-11.6f,35.5f);
            var box=musicBox.Area.center;
            var girl=PediatricChild.Spawn(floor,dark,Quaternion.LookRotation(stand-dark));
            var laugh=Resources.Load<AudioClip>("Foley/ChildLaughC");
            var ambush=Resources.Load<AudioClip>("Foley/PediatricAmbush");
            var scream=Resources.Load<AudioClip>("Foley/NeuroSpiderScream");
            girl.gameObject.SetActive(false);
            try{
                player.SetCrouch(false);
                player.SetPlayerVisible(true);
                var aim=Quaternion.LookRotation(Vector3.ProjectOnPlane(box-stand,Vector3.up));
                var from=body.position;
                lamp.enabled=true;
                lamp.intensity=.73f;
                // The reverse insert hides the last step into the clear aisle beside the chairs.
                player.UpdateGait(1.32f,false);
                yield return Shot(Clamp(Vector3.Distance(from,stand)/1.55f,.22f,.78f),u=>{
                    FilmShot(box+new Vector3(-.24f,.12f,-.50f+.08f*u),box,36);
                    body.SetPositionAndRotation(Vector3.Lerp(from,stand,u),aim);
                });
                body.SetPositionAndRotation(stand,aim);
                player.Animate("Idle",.09f);
                musicBox.Jam();
                lamp.intensity=1.55f;
                yield return ChildReaction(null,.5f,u=>{
                    body.rotation=aim*Quaternion.Euler(0,-24*Soft(u),0);
                    FilmShot(stand+new Vector3(1.31f,1.45f,1.45f),stand+Vector3.up*1.44f,43-4*u);
                });

                var rush=(stand-dark).normalized;
                var hit=stand-rush*.41f;
                PlaceInternalMedicineFigures();
                girl.gameObject.SetActive(true);
                girl.eyes=1.65f;
                girl.Act("Lunge",1,0);
                var initial=body.rotation;
                var recoil=Quaternion.LookRotation(-rush);
                player.SetPlayerVisible(false);
                var lunge=girl.clips["Lunge"];
                lunge.speed=0;
                bool startled=false;
                // Snap out of the dark, then hold on the animated face for half a second.
                yield return Shot(.64f,u=>{
                    float t=u*.64f;
                    float drive=Soft(t/.14f);
                    if(!startled&&t>=.14f){
                        startled=true;
                        cues.PlayOneShot(ambush,.37f);
                        girl.voice.PlayOneShot(scream,.19f);
                    }
                    // Leave only the chord ringing over the cut back to Horora.
                    girl.voice.volume=1-Soft((t-.50f)/.115f);
                    girl.transform.position=Vector3.Lerp(dark,hit,drive);
                    body.rotation=Quaternion.Slerp(initial,recoil,drive);
                    lunge.time=.18f+.18f*drive+.14f*Soft((t-.14f)/.5f);
                    girl.clips.Sample();
                    var skull=girl.head;
                    var center=skull.TransformPoint(0,.072f,.09f);
                    float distance=Lerp(2.25f,.31f,drive)-.042f*Soft((t-.14f)/.5f);
                    // The child's head hangs down at the start of Lunge. Follow the
                    // approach axis until she raises her face, keeping the lens above the floor.
                    var axis=Vector3.Slerp(rush,skull.forward,Soft((drive-.62f)/.38f));
                    var eye=center+axis*distance+Vector3.up*.016f;
                    lamp.intensity=distance*distance*(.09f+1.55f*drive);
                    FilmShot(eye,center,48,2.6f*drive*(1-Soft((t-.14f)/.22f)));
                });
                girl.voice.Stop();
                girl.voice.volume=1;
                player.SetPlayerVisible(true);
                player.Animate("Idle",.04f);
                tumble=new HororaTumble(player,holdingTool:player.Tool!=0);
                FilmSound("Foley/PunchHitB",.355f);
                lamp.intensity=2.65f;
                bool running=false,landed=false;
                if(!door.Open)PushDoor(door,1,cues,.34f);
                var threshold=At(-11.6f,35.21f);
                yield return ChildReaction(yelpBubble,1.05f,u=>{
                    float t=tumbleTime=u*1.05f;
                    float down=Soft(t/.5f);
                    body.position=Vector3.Lerp(stand,back,1-Pow(1-Clamp01(t/.52f),2));
                    if(!landed&&t>=.44f){
                        landed=true;
                        FilmSound("Foley/HororaTumble",.78f);
                    }
                    if(t>.15f&&!running){girl.Act("Rush",1.82f,.075f);running=true;}
                    if(running){
                        float run=(t-.15f)/.90f;
                        girl.RunTo(Vector3.Lerp(hit,threshold,run)-Vector3.right*(.46f*Sin(PI*run)));
                    }
                    float jolt=2*(1-Soft(t/.17f))+2.4f*Exp(-12*Abs(t-.45f));
                    var target=body.position+Vector3.up*(1.08f-.53f*down)+rush*(.30f*down);
                    // Cut inside the child's escape path so she cannot obscure the landing.
                    if(t<.23f)FilmShot(At(-12.86f,36.91f)+Vector3.up*1.23f,target,54,jolt);
                    else FilmShot(At(-11.40f,36.28f)+Vector3.up*(1.42f-.23f*down),target,59-9*down,jolt);
                });
                var corner=At(-11.54f,33.93f);
                var gone=At(-9.48f,33.71f);
                void ExitShot(float u){
                    FilmShot(At(-11.82f,38.15f-u*.28f)+Vector3.up*.91f,
                        At(-11.61f+.53f*u,35.22f)+Vector3.up*.83f,40-5*u);
                }
                // By the reverse cut she is already through the door. Horora gets up off-camera.
                yield return Shot(.73f,u=>{
                    tumbleTime=1.05f+.73f*u;
                    girl.RunTo(u<.39f?Vector3.Lerp(threshold,corner,u/.39f):Vector3.Lerp(corner,gone,(u-.39f)/.61f));
                    ExitShot(u);
                });
                girl.gameObject.SetActive(false);
                yield return Shot(.5f,u=>tumbleTime=1.78f+.5f*u);
                var echo=new GameObject("Child beyond the door");
                echo.transform.SetParent(floor,false);
                echo.transform.position=gone+Vector3.up;
                var sound=echo.AddGameAudio();
                sound.spatialBlend=1;
                sound.minDistance=4;
                sound.maxDistance=16;
                sound.rolloffMode=AudioRolloffMode.Linear;
                sound.PlayOneShot(laugh,.78f);
                Destroy(echo,laugh.length+.2f);
                yield return Shot(1.22f,u=>{
                    tumbleTime=2.28f+1.22f*u;
                    body.rotation=Quaternion.Slerp(recoil,Quaternion.Euler(0,198,0),Soft((u-.28f)/.72f));
                    ExitShot(1+u*.25f);
                });
                tumble=null;
                player.yaw=198;
                player.pitch=6;
                FilmShot(At(-11.59f,35.92f)+Vector3.up*1.36f,back+Vector3.up*1.29f,42);
                opening.Begin(player,ArrivalDialogue.Scene.ChildEscaped);
                while(opening.BlocksInput)yield return null;
                musicBox.Stop();
                pediatricScare=PediatricStage.Escaped;
                progress.pediatricScare=(int)pediatricScare;
                MarkProgressChanged();
            }finally{
                if(girl)Destroy(girl.gameObject);
                player.SetPlayerVisible(true);
                tumble=null;
                cam.fieldOfView=lens;
                lamp.intensity=power;
                lamp.enabled=player.lightOn;
                InSequence=false;
                player.PlaceCamera(1);
            }
        }
    }
}

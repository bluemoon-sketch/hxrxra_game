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
            if(!musicBox.Winding)musicBox.WindUp();
            if(player.Busy||EatingCheese)return;
            if(pediatricScare==PediatricStage.Fresh){
                StartCoroutine(HearMusicBox());
                return;
            }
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
                // Let the glass hit the floor before cutting to the moving horses.
                yield return Shot(.83f,u=>body.rotation=Quaternion.Slerp(start,face,Soft(u)));
                player.yaw=face.eulerAngles.y;
                player.pitch=12;
                lamp.enabled=true;
                lamp.intensity=.78f;
                void Close(float u)=>FilmShot(box+new Vector3(-.38f+.13f*u,.18f,-.62f+.11f*u),box,34);
                yield return Shot(.86f,Close);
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
                view.fieldOfView=lens;
                lamp.intensity=power;
                lamp.enabled=player.lightOn;
                InSequence=false;
                player.PlaceCamera(1);
            }
        }

        // Screen-space marks follow the head, independent of the room's light level.
        IEnumerator ChildReaction(bool question,float duration,System.Action<float> pose){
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
                bubble.texture=yelpBubble;
                aspect=(float)yelpBubble.width/yelpBubble.height;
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
                yield return ChildReaction(true,.5f,u=>{
                    body.rotation=aim*Quaternion.Euler(0,-24*Soft(u),0);
                    FilmShot(stand+new Vector3(1.31f,1.45f,1.45f),stand+Vector3.up*1.44f,43-4*u);
                });

                var rush=(stand-dark).normalized;
                var hit=stand-rush*.41f;
                girl.gameObject.SetActive(true);
                girl.eyes=1.65f;
                girl.Act("Lunge",1,0);
                var initial=body.rotation;
                var recoil=Quaternion.LookRotation(-rush);
                player.SetPlayerVisible(false);
                lamp.enabled=false;
                yield return Shot(.43f,u=>{
                    float drive=Pow(Clamp01((u-.28f)/.72f),1.45f);
                    girl.transform.position=Vector3.Lerp(dark,hit,drive);
                    body.rotation=Quaternion.Slerp(initial,recoil,Soft(u));
                    FilmShot(stand+new Vector3(.32f,1.04f,.28f),
                        Vector3.Lerp(dark,hit,drive)+Vector3.up*(1-.1f*Sin(PI*u)),49);
                    lamp.enabled=u>.38f;
                    lamp.intensity=.15f+.72f*Sin(PI*u);
                });
                player.SetPlayerVisible(true);
                player.Flinch();
                FilmSound("Foley/PunchHitB",.47f);
                lamp.enabled=true;
                lamp.intensity=2.65f;
                var bend=At(-11.91f,37.18f);
                bool running=false;
                if(!door.Open)PushDoor(door,1,cues,.34f);
                yield return ChildReaction(false,.67f,u=>{
                    float kick=1-Soft(u*2);
                    flinch=Soft(u*6)*(1-Soft((u-.31f)/.69f));
                    body.position=Vector3.Lerp(stand,back,1-Pow(1-Clamp01(u*1.27f),3));
                    if(u>.34f&&!running){girl.Act("Rush",1.82f,.10f);running=true;}
                    if(running)girl.RunTo(Vector3.Lerp(hit,bend,Pow((u-.34f)/.66f,1.55f)));
                    FilmShot(At(-12.98f,36.79f)+Vector3.up*1.14f,
                        Vector3.Lerp(body.position,girl.transform.position,.40f)+Vector3.up*1.05f,52+6*u,3*kick);
                });
                flinch=0;
                player.Animate("Idle",.09f);
                var threshold=At(-11.6f,35.33f);
                var corner=At(-11.54f,33.93f);
                var gone=At(-9.48f,33.71f);
                void ExitShot(float u){
                    FilmShot(At(-11.82f,38.65f-u*.6f)+Vector3.up*1.27f,
                        At(-11.61f+.36f*u,35.22f)+Vector3.up*.92f,48-8*u);
                }
                yield return Shot(1.13f,u=>{
                    body.rotation=Quaternion.Slerp(recoil,Quaternion.Euler(0,198,0),Soft(u*2.1f));
                    girl.RunTo(u<.35f?Vector3.Lerp(bend,threshold,u/.35f):
                        u<.61f?Vector3.Lerp(threshold,corner,(u-.35f)/.26f):Vector3.Lerp(corner,gone,(u-.61f)/.39f));
                    ExitShot(u);
                });
                girl.gameObject.SetActive(false);
                yield return new WaitForSeconds(.5f);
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
                yield return Shot(1.22f,u=>ExitShot(1+u*.25f));
                player.yaw=198;
                player.pitch=6;
                FilmShot(At(-11.59f,35.92f)+Vector3.up*1.36f,back+Vector3.up*1.29f,42);
                opening.Begin(player,ArrivalDialogue.Scene.ChildEscaped);
                while(opening.BlocksInput)yield return null;
                pediatricScare=PediatricStage.Escaped;
            }finally{
                if(girl)Destroy(girl.gameObject);
                player.SetPlayerVisible(true);
                flinch=0;
                cam.fieldOfView=lens;
                lamp.intensity=power;
                lamp.enabled=player.lightOn;
                InSequence=false;
                player.PlaceCamera(1);
            }
        }
    }
}

using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Ponyeo {
    [DefaultExecutionOrder(340)]
    internal sealed class LuminolReveal : MonoBehaviour {
        static readonly int Torch=Shader.PropertyToID("_Torch");
        HospitalTour tour;
        Renderer ink;
        MaterialPropertyBlock props;

        internal void Bind(HospitalTour owner){
            tour=owner;
            ink=GetComponent<Renderer>();
            props=new MaterialPropertyBlock();
            tour.PrepareOrderNote(transform.parent);
        }

        void LateUpdate(){
            var player=tour?tour.player:null;
            var lamp=player?player.flashlight:null;
            bool lit=lamp&&player.lightOn&&lamp.isActiveAndEnabled&&lamp.intensity>0
                &&tour.level==1&&!tour.InFlashback;
            ink.enabled=lit;
            if(!lit)return;
            var pos=lamp.transform.position;
            props.SetVector(Torch,new Vector4(pos.x,pos.y,pos.z,Mathf.Min(1,lamp.intensity)));
            ink.SetPropertyBlock(props);
            if(tour.CanPhotograph&&VisibleInk(lamp,player.view))tour.NoticeSymbols(transform.position);
        }

        // Sample both halves of each cell in Luminol.shader. The beam can graze
        // a corner of the chart without ever touching the centre of the quad.
        bool VisibleInk(Light lamp,Camera view){
            var origin=lamp.transform.position;
            float cutoff=Mathf.Cos((lamp.spotAngle*.5f-1.8f)*Mathf.Deg2Rad);
            for(int row=0;row<3;row++)
            for(int col=0;col<3;col++)
            for(int half=0;half<2;half++)
            for(int i=0;i<5;i++){
                float x=(half==0?.27f:.676f)+(i==0?0:i<=2?-.107f:.107f);
                float y=(half==0?.48f+.043f*row:.5f)+(i==0?0:i%2==0?.17f:-.17f);
                var point=transform.TransformPoint((col+x)/3-.5f,(row+y)/3-.5f,0);
                var ray=point-origin;
                if(ray.sqrMagnitude>lamp.range*lamp.range||Vector3.Dot(ray.normalized,lamp.transform.forward)<cutoff)continue;
                var v=view.WorldToViewportPoint(point);
                if(v.z>view.nearClipPlane&&v.x>0&&v.x<1&&v.y>0&&v.y<1&&
                    !Physics.Linecast(origin,point,1,QueryTriggerInteraction.Ignore))return true;
            }
            return false;
        }

        void OnDisable(){
            if(ink)ink.enabled=false;
        }
    }

    public sealed partial class HospitalTour {
        Vector3? stalledAt;
        internal bool CanPhotograph=>!FilmFight&&!symbolsPhoto&&darkRoom==DarkRoom.Fluoroscopy&&Entered&&!BlockInput&&
            !Hidden&&!player.Busy&&!EatingCheese&&player.hp>0&&Time.deltaTime>0&&
            (!stalledAt.HasValue||(player.transform.position-stalledAt.Value).sqrMagnitude>.09f);
        internal void NoticeSymbols(Vector3 target)=>StartCoroutine(PhotographSymbols(target));

        static Vector3 PhotoWaypoint(WardPath path,Vector3 here,Vector3 stand){
            // The gap between the sink and the film trolley falls between navigation cells.
            if(here.x<-14.68f&&here.z<17.98f){
                if(here.x<-15.54f&&Mathf.Abs(here.z-17.7f)>.01f)return new Vector3(here.x,here.y,17.7f);
                return new Vector3(-14.64f,here.y,17.7f);
            }
            return path.Next(here,stand);
        }

        IEnumerator GlanceAtCrescent(float heading){
            if(!filmMoon||!filmMoon.gameObject.activeInHierarchy)yield break;
            var body=player.transform;
            var view=player.view;
            var beam=player.flashlight;
            float lens=view.fieldOfView,power=beam.intensity;
            float turn=Quaternion.LookRotation(filmMoon.position-body.position).eulerAngles.y;
            void Look(float k){
                player.yaw=Mathf.LerpAngle(heading,turn,k);
                player.pitch=Mathf.Lerp(-3.1f,filmDoor.heldOpen?14:3,k);
                body.rotation=Quaternion.Euler(0,player.yaw,0);
                player.PlaceCamera(Time.deltaTime);
            }
            try{
                yield return Shot(.42f,u=>Look(Mathf.SmoothStep(0,1,u)));
                // Cut along Horora's eyeline. The marked leaf can already be on the floor.
                var center=filmMoon.position;
                var up=filmMoon.up;
                var outwards=-filmMoon.forward;
                var eye=center+outwards*1.24f+up*.12f-filmMoon.right*.16f;
                if(filmDoor.heldOpen)eye=center+outwards*.95f+up*.26f;
                var gaze=Quaternion.LookRotation(center-eye,up);
                beam.intensity=1.45f;
                beam.transform.SetPositionAndRotation(eye,gaze);
                view.transform.SetPositionAndRotation(eye,gaze);
                yield return Shot(.57f,u=>view.fieldOfView=Mathf.Lerp(45,32,1-Mathf.Pow(1-u,3)));
                yield return new WaitForSeconds(.5f);
                beam.intensity=power;
                view.fieldOfView=lens;
                yield return Shot(.46f,u=>Look(1-Mathf.SmoothStep(0,1,u)));
            }finally{
                view.fieldOfView=lens;
                beam.intensity=power;
                player.yaw=heading;
                player.pitch=-3.1f;
                body.rotation=Quaternion.Euler(0,heading,0);
                player.PlaceCamera(1);
            }
            yield return new WaitForSeconds(.21f);
        }

        IEnumerator PhotographSymbols(Vector3 target){
            InSequence=true;
            var body=player.transform;
            try{
                // Hand tracking pauses for the entire sequence, including the dialogue after the photo.
                player.ShowEquipment(false);
                yield return null;
                player.SetCrouch(false);
                var stand=new Vector3(-13.37f,body.position.y,18.88f);
                var path=new WardPath(.23f,1.65f);
                float yaw=player.yaw,pitch=player.pitch;
                for(float t=0;t<7;t+=Time.deltaTime){
                    var here=body.position;
                    if((stand-here).sqrMagnitude<.0004f)break;
                    var next=PhotoWaypoint(path,here,stand);
                    next.y=here.y;
                    if((next-here).sqrMagnitude<.00001f)break;
                    var step=Vector3.MoveTowards(here,next,1.65f*Time.deltaTime);
                    if(step==next)path.Reset();
                    body.SetPositionAndRotation(step,Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(next-here),450*Time.deltaTime));
                    player.UpdateGait(1.65f,false);
                    var aim=Quaternion.LookRotation(target-here).eulerAngles;
                    float k=Mathf.SmoothStep(0,1,t/.68f);
                    player.yaw=Mathf.LerpAngle(yaw,aim.y-6,k);
                    player.pitch=Mathf.LerpAngle(pitch,-6,k);
                    player.PlaceCamera(Time.deltaTime);
                    yield return null;
                }
                player.StopLocomotion();
                if((stand-body.position).sqrMagnitude>.01f){
                    stalledAt=body.position;
                    yield break;
                }
                var initial=body.rotation;
                yaw=player.yaw;pitch=player.pitch;
                float heading=Quaternion.LookRotation(target-body.position).eulerAngles.y-8;
                yield return Shot(.5f,u=>{
                    float k=Mathf.SmoothStep(0,1,u);
                    body.rotation=Quaternion.Slerp(initial,Quaternion.Euler(0,heading,0),k);
                    player.yaw=Mathf.LerpAngle(yaw,heading,k);
                    player.pitch=Mathf.LerpAngle(pitch,-3.1f,k);
                    player.PlaceCamera(Time.deltaTime);
                });
                player.PlaceCamera(1);
                yield return null;
                opening.Begin(player,ArrivalDialogue.Scene.Luminol);
                while(opening.BlocksInput)yield return null;
                yield return TakeSymbolsPhoto(target);
                if(!symbolsPhoto||(knownRoomMarks&(1<<7))!=0)yield break;
                yield return new WaitForSeconds(.5f);
                opening.Begin(player,ArrivalDialogue.Scene.Crescent);
                while(opening.BlocksInput)yield return null;
                yield return GlanceAtCrescent(heading);
                if(!CanViewMap)yield break;
                opening.Begin(player,ArrivalDialogue.Scene.MarkDoors);
                while(opening.BlocksInput)yield return null;
                yield return SketchRoomMark(7);
            }finally{
                InSequence=false;
                resumeFrame=Time.frameCount;
                if(player)player.ShowEquipment(true);
            }
        }

        RenderTexture symbolFrame;
        AsyncGPUReadbackRequest? symbolReadback;

        // A scene change can stop the lift before the shutter coroutine resumes.
        void ReleaseSymbolFrame(){
            if(!symbolFrame)return;
            if(symbolReadback.HasValue&&!symbolReadback.Value.done)symbolReadback.Value.WaitForCompletion();
            symbolReadback=null;
            RenderTexture.ReleaseTemporary(symbolFrame);
            symbolFrame=null;
        }

        IEnumerator TakeSymbolsPhoto(Vector3 target){
            var view=player.view;
            float lens=view.fieldOfView;
            var torch=player.torchLens.Find("WardTorch");
            bool carried=torch.gameObject.activeSelf;
            var frame=symbolFrame=RenderTexture.GetTemporary(1440,960,24,RenderTextureFormat.ARGB32);
            Texture2D shot=null;
            Task<byte[]> encoding=null;
            try{
                shot=sceneAssets.Own(new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false));
                torch.gameObject.SetActive(false);
                // Take a clean frame before the handset enters the shot.
                CaptureSymbols(target,frame);
                frame.filterMode=shot.filterMode;
                frame.wrapMode=shot.wrapMode;
                if(SystemInfo.supportsAsyncGPUReadback&&SystemInfo.IsFormatSupported(frame.graphicsFormat,GraphicsFormatUsage.ReadPixels))
                    symbolReadback=AsyncGPUReadback.Request(frame,0,TextureFormat.RGB24);
                mobile=FlashbackPhone.Create(floors[1].transform,frame);
                mobileSubject=target;
                SetMobileGrip(true);
                yield return Shot(.56f,u=>{
                    mobileLift=Mathf.SmoothStep(0,1,u);
                    if(encoding==null&&(!symbolReadback.HasValue||symbolReadback.Value.done)){
                        encoding=PreparePhoto(frame,shot,symbolReadback);
                        symbolReadback=null;
                    }
                });
                yield return null;
                PhoneCloseup(1);
                touchPoint=mobile.transform.InverseTransformPoint(mobile.ShutterPoint);
                yield return Shot(.35f,u=>screenTouch=Mathf.SmoothStep(0,1,u));
                encoding??=PreparePhoto(frame,shot,symbolReadback);
                symbolReadback=null;
                StorePhoto(shot,encoding,frame);
                yield return FinishPhotograph(shot,lens);
            }finally{
                ReleaseSymbolFrame();
                if(shot&&shot!=symbolsPhoto)Destroy(shot);
                if(holdingMobile){
                    screenTouch=mobileLift=0;
                    SetMobileGrip(false);
                    mobileSubject=null;
                    if(mobile)Destroy(mobile.gameObject);
                    mobile=null;
                }
                if(player){
                    torch.gameObject.SetActive(carried);
                    view.fieldOfView=lens;
                    player.PlaceCamera(1);
                }
            }
        }

        void CaptureSymbols(Vector3 target,RenderTexture rt){
            var cam=player.view;
            var prev=RenderTexture.active;
            var output=cam.targetTexture;
            float lens=cam.fieldOfView;
            try{
                player.SetPlayerVisible(false);
                player.flashlight.transform.LookAt(target);
                cam.targetTexture=rt;
                var eye=player.transform.position+Vector3.up*1.77f+Vector3.right*.72f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye-Vector3.right*.075f));
                cam.fieldOfView=2*Mathf.Atan(.913f/Vector3.Distance(target,eye))*Mathf.Rad2Deg;
                cam.Render();
            }finally{
                cam.targetTexture=output;
                cam.fieldOfView=lens;
                RenderTexture.active=prev;
                player.PlaceCamera(1);
            }
        }

        static void ReadPhotoPixels(RenderTexture frame,Texture2D photo){
            var prev=RenderTexture.active;
            try{
                RenderTexture.active=frame;
                photo.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
            }finally{RenderTexture.active=prev;}
        }

        // The viewfinder uses the frozen frame directly. Prepare the same RGB24
        // pixels during the lift, without granting the photo before the shutter.
        static Task<byte[]> PreparePhoto(RenderTexture frame,Texture2D photo,AsyncGPUReadbackRequest? request){
            if(request.HasValue&&!request.Value.done)request.Value.WaitForCompletion();
            byte[] pixels;
            if(request.HasValue&&!request.Value.hasError){
                pixels=request.Value.GetData<byte>().ToArray();
                photo.LoadRawTextureData(pixels);
            }else{
                ReadPhotoPixels(frame,photo);
                pixels=photo.GetRawTextureData<byte>().ToArray();
            }
            // The encoder owns a separate copy. Gallery and map only sample the GPU texture.
            photo.Apply(false,true);
            uint width=(uint)photo.width,height=(uint)photo.height;
            return Task.Run(()=>ImageConversion.EncodeArrayToJPG(pixels,GraphicsFormat.R8G8B8_UNorm,width,height,0,94));
        }

        Texture2D printingPhoto;
        float printAt;
        IEnumerator FinishPhotograph(Texture2D photo,float lens){
            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/PhoneShutter"),.67f);
            mobile.ScreenOff();
            ReleaseSymbolFrame();
            printingPhoto=photo;
            printAt=Time.time;
            try{
                yield return Shot(.32f,u=>screenTouch=1-Mathf.SmoothStep(0,1,u));
                player.view.fieldOfView=lens;
                player.PlaceCamera(1);
                yield return Shot(.48f,u=>mobileLift=1-Mathf.SmoothStep(0,1,u));
                yield return new WaitForSeconds(.74f);
            }finally{
                printingPhoto=null;
            }
        }

        void DrawPrint(){
            if(Event.current.type!=EventType.Repaint)return;
            float t=Time.time-printAt;
            float shrink=Mathf.SmoothStep(0,1,t/.47f);
            float outT=Mathf.SmoothStep(0,1,(t-1.06f)/.44f);
            float h=Mathf.Lerp(Mathf.Max(Screen.height,Screen.width/1.5f),Mathf.Min(Screen.height*.71f,Screen.width*.56f),shrink)*(1-.86f*outT);
            Vector2 center=Vector2.Lerp(new Vector2(Screen.width*.5f,Screen.height*.5f),new Vector2(Screen.width*.13f,Screen.height*.87f),outT);
            var frame=new Rect(0,0,1.5f*h,h){center=center};
            GUI.color=new Color(0,0,0,.71f*(1-outT));
            var full=new Rect(0,0,Screen.width,Screen.height);
            GUI.DrawTexture(full,Texture2D.whiteTexture);
            var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(-3*shrink-6*outT,center);
            GUI.color=new Color(1,1,1,1-outT);
            float pad=.031f*h*shrink;
            GUI.DrawTexture(new Rect(frame.x-pad,frame.y-pad,frame.width+2*pad,frame.height+3*pad),Texture2D.whiteTexture);
            GUI.DrawTexture(frame,printingPhoto);
            GUI.matrix=old;
            GUI.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,t/.19f));
            GUI.DrawTexture(full,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
    }
}

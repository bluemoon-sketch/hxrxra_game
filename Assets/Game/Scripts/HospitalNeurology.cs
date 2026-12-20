using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Line=Ponyeo.ArrivalDialogue.Scene;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum NeuroPhase { Waiting, Printing, Intro, Puzzle, Opening, Clear }
        NeuroPhase neuroPhase;
        HospitalDoor neuroDoor;
        SpriteRenderer bloodNote;
        bool inNeurology,neuroBlackout,originalView;
        CameraClearFlags savedClear;
        Color savedSky;
        int savedMask;
        AudioClip torchClick;

        internal bool PrepareNeurology(Transform room){
            neuroDoor=doors.First(d=>d&&d.transform.IsChildOf(floors[1].transform)&&
                Vector3.Distance(d.transform.position,new Vector3(7,0,35.5f))<.25f);
            PreparePlaces(room);
            torchClick=Resources.Load<AudioClip>("Foley/NeuroClick");
            if(neuroSave<0)neuroPhase=NeuroPhase.Clear;
            return neuroSave!=0;
        }
        bool NeuroLocked(HospitalDoor door)=>door==neuroDoor&&neuroPhase is NeuroPhase.Printing or NeuroPhase.Intro or NeuroPhase.Puzzle or NeuroPhase.Opening;

        internal void NeuroLighting(bool insideRoom){
            if(!player||!player.view)return;
            if(insideRoom!=inNeurology){
                inNeurology=insideRoom;
                Brightness();
            }
            if(bloodNote&&bloodNote.gameObject.activeSelf){
                var lamp=player.flashlight.transform;
                var dir=(bloodNote.transform.position-lamp.position).normalized;
                float lit=Mathf.InverseLerp(.86f,.975f,Vector3.Dot(dir,lamp.forward));
                bloodNote.color=Color.Lerp(new Color(.055f,.055f,.055f),Color.white,lit);
            }
            bool dark=inNeurology&&!player.lightOn;
            if(dark==neuroBlackout)return;
            var cam=player.view;
            neuroBlackout=dark;
            if(dark){
                savedMask=cam.cullingMask;
                savedClear=cam.clearFlags;
                savedSky=cam.backgroundColor;
                cam.cullingMask=0;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=Color.black;
            }else{
                cam.cullingMask=savedMask;
                cam.clearFlags=savedClear;
                cam.backgroundColor=savedSky;
            }
        }
        void CutTorch(bool lit){
            player.flashlight.enabled=player.lightOn=lit;
            NeuroLighting(true);
            cues.PlayOneShot(torchClick,.62f);
        }

        internal bool BeginNeuroEvent(){
            if(neuroPhase!=NeuroPhase.Waiting||neuroDoor.OpeningByMonster||player.Jumping||EatingCheese)return false;
            if(neuroSave>0){
                neuroDoor.Swing(0,1);
                EnterNeuroPuzzle();
                return false;
            }
            neuroPhase=NeuroPhase.Printing;
            InSequence=true;
            player.Animate("Idle",.1f);
            if(neuroDoor.Open)StartCoroutine(ShutNeuroDoor());
            return true;
        }
        IEnumerator ShutNeuroDoor(){
            float side=neuroDoor.Side;
            doorAudio.Interior(cues,neuroDoor,true);
            for(float t=0;t<.67f;t+=Time.deltaTime){
                neuroDoor.Swing(1-t/.67f,side);
                yield return null;
            }
            neuroDoor.Swing(0,side);
        }
        internal void PaperLanded(){
            if(neuroPhase!=NeuroPhase.Printing)return;
            neuroPhase=NeuroPhase.Intro;
            StartCoroutine(NeuroScare());
        }
        IEnumerator NeuroLine(Line line){
            opening.Begin(player,line);
            while(opening.BlocksInput)yield return null;
        }
        IEnumerator NeuroScare(){
            CutTorch(false);
            ApplyPlaces(false);
            if(!yelpBubble)yelpBubble=Resources.Load<Texture2D>("HororaYelp");
            for(float t=0;t<.84f;t+=Time.deltaTime){
                yelpScale=Mathf.SmoothStep(0,1,t/.07f)*(1+.15f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.2f)))
                    *Mathf.SmoothStep(0,1,(.84f-t)/.13f);
                yield return null;
            }
            yelpScale=0;
            yield return NeuroLine(Line.NeuroDark);
            // Do not let a key used during the conversation turn the torch back on.
            while(!ReadControls||paused||Keyboard.current==null||!(Down(Key.F)||Down(Key.Digit1)))yield return null;
            CutTorch(true);
            yield return new WaitForSeconds(.35f);
            yield return NeuroLine(Line.NeuroUnease);
            var figure=places[0].root;
            yield return NeuroFocus(figure.position+new Vector3(.93f,1.46f,1.06f),figure.position+Vector3.up*1.30f,1.15f);
            yield return NeuroLine(Line.NeuroLeave);
            yield return WalkToNeuroDoor();
            for(int i=0;i<3;i++){
                player.Animate("Interact",.075f);
                yield return new WaitForSeconds(.20f);
                doorAudio.Locked(cues,neuroDoor);
                for(float t=0;t<.29f;t+=Time.deltaTime){
                    neuroDoor.Swing(.067f*Mathf.Abs(Mathf.Sin(t*22)),1);
                    yield return null;
                }
                neuroDoor.Swing(0,1);
                player.Animate("Idle",.09f);
                yield return new WaitForSeconds(i==0?.24f:.13f);
            }
            player.ShowEquipment(true);
            yield return NeuroLine(Line.NeuroLocked);
            RevealNote();
            yield return NeuroFocus(new Vector3(9.02f,1.85f,37.47f),bloodNote.transform.position,2.2f);
            yield return NeuroLine(Line.NeuroHint);
            EnterNeuroPuzzle();
            InSequence=false;
            resumeFrame=Time.frameCount;
        }
        IEnumerator WalkToNeuroDoor(){
            player.ShowEquipment(false);
            var body=player.transform;
            var stand=new Vector3(7.02f,body.position.y,36.22f);
            var from=body.position;
            var initial=body.rotation;
            var walk=Quaternion.LookRotation(stand-from);
            float yaw=player.yaw,pitch=player.pitch;
            float duration=Mathf.Max(1.05f,Vector3.Distance(stand,from)/1.55f);
            player.UpdateGait(1.5f,false);
            for(float t=0;t<duration;t+=Time.deltaTime){
                float k=t/duration;
                var turn=Quaternion.Slerp(walk,Quaternion.Euler(0,180,0),Mathf.SmoothStep(0,1,(k-.72f)/.28f));
                body.SetPositionAndRotation(Vector3.Lerp(from,stand,k),Quaternion.Slerp(initial,turn,Mathf.SmoothStep(0,1,t/.33f)));
                float blend=Mathf.SmoothStep(0,1,t/.65f);
                player.yaw=Mathf.LerpAngle(yaw,180,blend);
                player.pitch=Mathf.Lerp(pitch,9,blend);
                player.PlaceCamera(Time.deltaTime);
                yield return null;
            }
            player.Teleport(stand);
            player.yaw=180;player.pitch=9;
            body.rotation=Quaternion.Euler(0,180,0);
            player.PlaceCamera(1);
        }
        void FrameNeuroShot(Vector3 eye,Quaternion rotation){
            player.view.transform.SetPositionAndRotation(eye,rotation);
            player.flashlight.transform.SetPositionAndRotation(eye,rotation);
        }
        IEnumerator NeuroFocus(Vector3 eye,Vector3 look,float hold){
            var cam=player.view.transform;
            var from=cam.position;
            var rotation=cam.rotation;
            float intensity=player.flashlight.intensity;
            var to=Quaternion.LookRotation(look-eye);
            const float push=.61f,pull=.48f;
            player.SetPlayerVisible(false);
            for(float t=0;t<push+hold+pull;t+=Time.deltaTime){
                float k=Mathf.SmoothStep(0,1,Mathf.Min(t/push,(push+hold+pull-t)/pull));
                FrameNeuroShot(Vector3.Lerp(from,eye,k),Quaternion.Slerp(rotation,to,k));
                player.flashlight.intensity=Mathf.Lerp(intensity,2.65f,k);
                yield return null;
            }
            FrameNeuroShot(from,rotation);
            player.flashlight.intensity=intensity;
            player.SetPlayerVisible(true);
        }
        void RevealNote(){
            if(bloodNote)return;
            var tex=Resources.Load<Texture2D>("NeurologyInk");
            bloodNote=new GameObject("Return them").AddComponent<SpriteRenderer>();
            bloodNote.transform.SetParent(neurology.transform,false);
            bloodNote.transform.SetPositionAndRotation(new Vector3(9.04f,1.86f,35.625f),Quaternion.Euler(0,180,-3));
            bloodNote.sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,tex.width/1.72f,0,SpriteMeshType.FullRect);
        }

        void EnterNeuroPuzzle(){
            RevealNote();
            neuroPhase=NeuroPhase.Puzzle;
            ApplyPlaces(false);
            SaveNeuroLayout();
        }
        internal void NeuroTorch(bool lit){
            if(level!=1||!inNeurology)return;
            if(neuroPhase==NeuroPhase.Puzzle){
                cues.PlayOneShot(torchClick,.48f);
                if(lit)ApplyPlaces(!originalView);
                neuroTarget=null;
            }
            NeuroLighting(true);
        }
        IEnumerator OpenNeuroDoor(){
            neuroPhase=NeuroPhase.Opening;
            InSequence=true;
            player.Animate("Idle");
            CutTorch(false);
            bloodNote.gameObject.SetActive(false);
            yield return new WaitForSeconds(.29f);
            var toDoor=Vector3.ProjectOnPlane(neuroDoor.transform.position-player.transform.position,Vector3.up);
            player.yaw=toDoor.sqrMagnitude<1?180:Quaternion.LookRotation(toDoor).eulerAngles.y;
            player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            player.pitch=9;
            player.PlaceCamera(1);
            CutTorch(true);
            doorAudio.Interior(cues,neuroDoor,false);
            for(float t=0;t<1.53f;t+=Time.deltaTime){
                neuroDoor.Swing(t/1.53f,1);
                yield return null;
            }
            neuroDoor.Swing(1,1);
            neuroPhase=NeuroPhase.Clear;
            SaveNeuroLayout();
            InSequence=false;
            resumeFrame=Time.frameCount;
        }
    }
}

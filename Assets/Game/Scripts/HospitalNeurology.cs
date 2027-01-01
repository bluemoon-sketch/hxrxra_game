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
        bool roomBlackout,originalView,waitingForNeuroTorch;
        CameraClearFlags savedClear;
        Color savedSky;
        int savedMask;
        AudioClip torchOn,torchOff,figureSting,roomShift;
        internal enum DarkRoom { None, Neurology, Fluoroscopy }
        DarkRoom darkRoom;
        Light[] neuroSpill,fluoroSpill;
        bool InDarkRoom=>darkRoom!=DarkRoom.None;
        Light[] SpillLights=>darkRoom switch{
            DarkRoom.Neurology=>neuroSpill,
            DarkRoom.Fluoroscopy=>fluoroSpill,
            _=>System.Array.Empty<Light>()
        };

        internal bool PrepareNeurology(Transform room){
            neuroDoor=doors.First(d=>d&&d.transform.IsChildOf(floors[1].transform)&&
                Vector3.Distance(d.transform.position,new Vector3(7,0,35.5f))<.25f);
            PreparePlaces(room);
            torchOn=Resources.Load<AudioClip>("Foley/NeuroTorchOn");
            torchOff=Resources.Load<AudioClip>("Foley/NeuroTorchOff");
            shriek=Resources.Load<AudioClip>("Foley/NeuroSpiderScream");
            sting=Resources.Load<AudioClip>("Foley/NeuroSpiderSting");
            figureSting=Resources.Load<AudioClip>("Foley/NeuroFigureSting");
            roomShift=Resources.Load<AudioClip>("Foley/NeuroRoomShift");
            // These unshadowed ceiling lights reach through solid walls.
            var ward=floors[1].transform;
            var lights=ward.GetComponentsInChildren<Light>(true);
            Light[] Spill(Bounds bounds)=>lights.Where(l=>
                l.transform.parent==ward&&l.type==LightType.Point&&l.enabled&&l.gameObject.activeSelf&&
                bounds.SqrDistance(l.transform.position)<l.range*l.range).ToArray();
            neuroSpill=Spill(new Bounds(new Vector3(7.5f,1.83f,38.75f),new Vector3(6,3.66f,6.5f)));
            fluoroSpill=Spill(new Bounds(new Vector3(-12.25f,1.83f,19.25f),new Vector3(7.5f,3.66f,5.5f)));
            if(neuroSave<0)neuroPhase=NeuroPhase.Clear;
            return neuroSave!=0;
        }
        bool NeuroLocked(HospitalDoor door)=>door==neuroDoor&&neuroPhase is NeuroPhase.Printing or NeuroPhase.Intro or NeuroPhase.Puzzle or NeuroPhase.Opening;

        internal void RoomLighting(DarkRoom next){
            if(!player||!player.view)return;
            if(next!=darkRoom){
                foreach(var pool in SpillLights)if(pool)pool.enabled=true;
                darkRoom=next;
                foreach(var pool in SpillLights)if(pool)pool.enabled=false;
                Brightness();
            }
            if(bloodNote&&bloodNote.gameObject.activeSelf){
                var lamp=player.flashlight.transform;
                var dir=(bloodNote.transform.position-lamp.position).normalized;
                float lit=Mathf.InverseLerp(.86f,.975f,Vector3.Dot(dir,lamp.forward));
                bloodNote.color=Color.Lerp(new Color(.055f,.055f,.055f),Color.white,lit);
            }
            bool dark=figureBlackout||InDarkRoom&&!player.lightOn;
            if(dark==roomBlackout)return;
            var cam=player.view;
            roomBlackout=dark;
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
            RoomLighting(DarkRoom.Neurology);
            cues.PlayOneShot(lit?torchOn:torchOff,.62f);
        }

        internal void BeginNeuroEvent(NeurologyRoom room){
            if(neuroPhase!=NeuroPhase.Waiting||neuroDoor.OpeningByMonster||player.Stepping||EatingCheese)return;
            if(neuroSave>0){
                neuroDoor.Swing(0,1);
                EnterNeuroPuzzle();
                return;
            }
            neuroPhase=NeuroPhase.Printing;
            InSequence=true;
            player.StopLocomotion();
            player.Animate("Idle",.1f);
            if(neuroDoor.Open)StartCoroutine(ShutNeuroDoor());
            StartCoroutine(SurveyNeurology(room));
        }
        IEnumerator SurveyNeurology(NeurologyRoom room){
            // Scan the original layout from just inside the entrance, before the room shifts.
            if(!player.lightOn)CutTorch(true);
            player.SetPlayerVisible(false);
            var beam=player.flashlight;
            float power=beam.intensity,outer=beam.spotAngle,inner=beam.innerSpotAngle;
            beam.spotAngle=68;
            beam.innerSpotAngle=35;
            var eye=new Vector3(7.08f,1.51f,37.33f);
            for(float t=0;t<4.65f;t+=Time.deltaTime){
                float left=Mathf.SmoothStep(0,1,t/1.05f);
                float right=Mathf.SmoothStep(0,1,(t-1.24f)/3.18f);
                float yaw=Mathf.Lerp(-33*left,109,right);
                float pitch=14-11*Mathf.SmoothStep(0,1,1-Mathf.Abs(yaw)/32);
                FrameNeuroShot(eye+Vector3.right*(.18f*right),Quaternion.Euler(pitch,yaw,0));
                yield return null;
            }
            // Let the rollers draw attention before cutting to the printer.
            room.Print(true);
            yield return new WaitForSeconds(.18f);
            var close=new Vector3(7.27f,1.02f,39.02f);
            beam.spotAngle=outer;
            beam.innerSpotAngle=inner;
            beam.intensity=1.65f;
            // Count from first contact, including the sheet's final bounce.
            while(Time.timeAsDouble<room.ImpactTime+.3){
                FrameNeuroShot(close,Quaternion.LookRotation(room.PrintTarget-close));
                yield return null;
            }
            beam.intensity=power;
            player.SetPlayerVisible(true);
            neuroPhase=NeuroPhase.Intro;
            yield return NeuroScare();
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
        IEnumerator NeuroLine(Line line){
            opening.Begin(player,line);
            while(opening.BlocksInput)yield return null;
        }
        internal bool LookingForFigure {get; private set;}

        IEnumerator ScanNeuroRight(){
            // Start facing the back wall and bring the beam down across the right-hand furniture.
            const float duration=1.45f;
            for(float t=0;;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,t/duration);
                player.yaw=49*u;
                player.pitch=Mathf.Lerp(5,10,u);
                player.TurnInPlace();
                if(t>=duration)break;
                yield return null;
            }
        }

        float figureZoom;
        IEnumerator FindFigure(float yaw,float pitch){
            float startYaw=player.yaw,startPitch=player.pitch;
            // The figure can be more than a half-turn to the left. Don't shortcut via the door.
            float sweep=Mathf.Repeat(startYaw-yaw,360f);
            float duration=Mathf.Clamp(sweep/85f,.65f,2.8f);
            var mark=places[0].root.position+Vector3.up*1.56f;
            var cam=player.view;
            var beam=player.flashlight;
            float lens=cam.fieldOfView,age=-1,power=beam.intensity;
            try{
                for(float t=0;age<1.14f;t+=Time.deltaTime){
                    float u=Mathf.SmoothStep(0,1,t/duration);
                    player.yaw=startYaw-sweep*u;
                    player.pitch=Mathf.Lerp(startPitch,pitch,u);
                    // Always start from the normal shoulder camera and its collision arm.
                    cam.fieldOfView=lens;
                    player.TurnInPlace();
                    var ray=mark-beam.transform.position;
                    if(age<0&&(Vector3.Angle(ray,beam.transform.forward)<beam.innerSpotAngle*.5f||t>=duration)){
                        age=0;
                        if(figureSting)cues.PlayOneShot(figureSting,.9f);
                    }
                    if(age>=0){
                        float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
                        figureZoom=E(0,.115f)*(1-E(.61f,1.14f));
                        float shock=Mathf.Exp(-10*age);
                        float roll=shock*(6*Mathf.Sin(88*age)-2*Mathf.Cos(53*age));
                        var eye=cam.transform.position;
                        // Push past the privacy screen, maintaining the player's line of sight.
                        var closeEye=mark+Vector3.Scale(-ray.normalized,new Vector3(1,.1f,1))*1.12f;
                        eye=Vector3.Lerp(eye,closeEye,figureZoom);
                        var aim=Quaternion.Slerp(cam.transform.rotation,Quaternion.LookRotation(mark-eye),figureZoom);
                        float scale=(mark-eye).magnitude/ray.magnitude;
                        beam.intensity=power*scale*scale;
                        if(figureZoom>.29f)player.SetPlayerVisible(false);
                        aim*=Quaternion.Euler(shock*3*Mathf.Cos(86*age),shock*2*Mathf.Sin(57*age),roll);
                        float close=2*Mathf.Atan((.213f+.056f*E(.12f,.67f))/(mark-eye).magnitude)*Mathf.Rad2Deg;
                        cam.fieldOfView=Mathf.Lerp(lens,close,figureZoom);
                        FrameNeuroShot(eye,aim);
                        yelpScale=E(0,.055f)*(1+.21f*Mathf.Sin(Mathf.PI*E(0,.21f)))*(1-E(.76f,.95f));
                        age+=Time.deltaTime;
                    }
                    yield return null;
                }
            }finally{
                figureZoom=yelpScale=0;
                beam.intensity=power;
                cam.fieldOfView=lens;
                player.TurnInPlace();
            }
        }

        IEnumerator NeuroScare(){
            CutTorch(false);
            if(roomShift)cues.PlayOneShot(roomShift,.8f);
            ApplyPlaces(false);
            var delta=places[0].root.position-player.transform.position;
            delta.y=0;
            float yaw=Quaternion.LookRotation(delta).eulerAngles.y-
                Mathf.Asin(Mathf.Clamp01(.45f/delta.magnitude))*Mathf.Rad2Deg;
            float pitch=Mathf.Atan2(.38f,delta.magnitude)*Mathf.Rad2Deg;
            // Reset under cover of darkness so the sweep is independent of the entry angle.
            LookingForFigure=true;
            player.yaw=0;
            player.pitch=5;
            player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            player.PlaceCamera(1);
            yield return new WaitForSeconds(2f);
            yield return NeuroLine(Line.NeuroDark);
            waitingForNeuroTorch=true;
            try{
                while(!ReadControls||paused||Keyboard.current==null||!(Down(Key.F)||Down(Key.Digit1)))yield return null;
            }finally{waitingForNeuroTorch=false;}
            CutTorch(true);
            yield return new WaitForSeconds(.2f);
            yield return ScanNeuroRight();
            yield return NeuroLine(Line.NeuroUnease);
            yield return FindFigure(yaw,pitch);
            yield return NeuroLine(Line.NeuroLeave);
            LookingForFigure=false;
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
            bloodNote.sprite=sceneAssets.Own(Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,tex.width/1.72f,0,SpriteMeshType.FullRect));
        }

        void EnterNeuroPuzzle(){
            RevealNote();
            neuroPhase=NeuroPhase.Puzzle;
            ApplyPlaces(false);
            SaveNeuroLayout();
        }
        internal void NeuroTorch(bool lit){
            if(level!=1||!InDarkRoom)return;
            if(darkRoom==DarkRoom.Fluoroscopy){
                RoomLighting(darkRoom);
                return;
            }
            if(neuroPhase==NeuroPhase.Puzzle){
                if(neuroPick!=null)EndChoice(false);
                if(lit)ApplyPlaces(!originalView);
                neuroTarget=null;
            }
            RoomLighting(DarkRoom.Neurology);
            if(neuroPhase!=NeuroPhase.Puzzle)return;
            if(lit&&!neuroSeen&&places.Count(p=>p.displaced&&p.current==p.home)>=3)
                StartCoroutine(NeuroSpider());
            else cues.PlayOneShot(lit?torchOn:torchOff,.48f);
        }

        bool neuroSeen;
        AudioClip shriek,sting;
        float spiderTime;
        static readonly Vector3 breach=new(7.5f,3.68f,38.75f);
        Transform intruder;
        NeuroSpiderScare ambush;
        IEnumerator NeuroSpider(){
            bool nested=InSequence;
            InSequence=true;
            var view=player.view;
            var lamp=player.flashlight;
            float lens=view.fieldOfView,beam=lamp.intensity,range=lamp.range;
            var model=Resources.Load<UpperWardRoster>("UpperWardRoster").spider;
            intruder=Instantiate(model,neurology.transform,false).transform;
            var audio=view.gameObject.AddGameAudio();
            audio.spatialBlend=0;
            // The effects bus can boost the mix by 2.5x. Keep this close-up below
            // clipping at the top of the slider without changing other effects.
            float effectsDb=HospitalAudio.VolumeDb(SoundBus.Effects,values[firstAudio+(int)SoundBus.Effects]);
            float boost=Mathf.Pow(10f,effectsDb/20f);
            float trim=1f/Mathf.Lerp(1,2,Mathf.InverseLerp(1,2.5f,boost));
            audio.volume=trim;
            if(torchOn)audio.PlayOneShot(torchOn,.08f);
            try{
                sujinFx=new SujinDistortion(view);
                ambush=new NeuroSpiderScare(intruder,player,audio,breach);
                if(shriek)audio.PlayOneShot(shriek,.96f);
                if(sting)audio.PlayOneShot(sting,.84f);
                for(spiderTime=0;spiderTime<NeuroSpiderScare.Duration;spiderTime+=Time.deltaTime){
                    audio.volume=trim*Mathf.Lerp(1,.78f,Mathf.SmoothStep(0,1,(spiderTime-1.67f)/.065f));
                    ambush.Tick(spiderTime);
                    yield return null;
                }
                intruder.gameObject.SetActive(false);
                player.Animate("Idle",.12f);
                lamp.intensity=beam;
                view.fieldOfView=lens;
                var eye=view.transform.position;
                var look=view.transform.rotation;
                yield return NeuroLine(Line.NeuroSpider);
                player.pitch=7;
                for(float t=0;t<.61f;t+=Time.deltaTime){
                    player.PlaceCamera(Time.deltaTime);
                    float k=Mathf.SmoothStep(0,1,t/.61f);
                    lamp.range=Mathf.Lerp(3.44f,range,k);
                    FrameNeuroShot(Vector3.Lerp(eye,view.transform.position,k),Quaternion.Slerp(look,view.transform.rotation,k));
                    yield return null;
                }
            }finally{
                ReleaseSujinFx();
                ambush?.Dispose();
                ambush=null;
                if(intruder)Destroy(intruder.gameObject);
                intruder=null;
                Destroy(audio);
                view.fieldOfView=lens;
                lamp.intensity=beam;
                player.pitch=7;
                lamp.range=range;
                player.SetPlayerVisible(true);
                player.ShowEquipment(true);
                player.PlaceCamera(1);
                InSequence=nested;
                resumeFrame=Time.frameCount;
            }
            neuroSeen=true;
            progress.neuroSpider=1;
            MarkProgressChanged();
            RevealPrintedMap();
        }
        void PoseNeuroSpider(){
            if(ambush==null)return;
            ambush.Pose(spiderTime);
            if(spiderTime<.79f){
                float burst=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.37f,spiderTime));
                float echo=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.475f,.515f,spiderTime))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.79f,spiderTime)));
                sujinFx?.Set(0,burst+.9f*echo,spiderTime,ambush.Focus,clearRadius:.146f);
            }else if(sujinFx!=null)ReleaseSujinFx();
        }

        IEnumerator OpenNeuroDoor(){
            neuroPhase=NeuroPhase.Opening;
            InSequence=true;
            // Solving without cycling the torch bypasses the usual three-object trigger.
            if(!neuroSeen)yield return NeuroSpider();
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

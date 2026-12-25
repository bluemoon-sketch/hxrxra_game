using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    // Sample the final shoulder camera, after HororaPlayer has positioned it.
    [DefaultExecutionOrder(1100)]
    public sealed class CTTechnician : MonoBehaviour {
        const float Exposure=3.5f, Rest=1.2f, Damage=10f;
        static readonly int Charge=Shader.PropertyToID("_Charge");
        static readonly int Flash=Shader.PropertyToID("_Flash");
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        readonly RaycastHit[] hits=new RaycastHit[24];
        HospitalTour tour;
        Transform yoke,optic,lens,partition;
        Quaternion shoulders,head;
        Vector3 rest;
        Renderer body,flare;
        Light spill;
        MaterialPropertyBlock props;
        AudioSource charging,shutter,laugh;
        AudioClip hitSound;
        bool audioPaused,alerted;
        float elapsed,cooldown,twist;

        internal void Bind(HospitalTour game){
            tour=game;
            partition=transform.parent.Find("Observation partition");
            yoke=transform.Find("Scanner/Harness/Boots/Yoke");
            optic=yoke.Find("Optic");
            lens=optic.Find("Lens");
            shoulders=yoke.localRotation;
            head=optic.localRotation;
            rest=yoke.localPosition;
            body=GetComponentInChildren<SkinnedMeshRenderer>();
            flare=transform.Find("Lens glow").GetComponent<Renderer>();
            spill=flare.GetComponent<Light>();
            props=new MaterialPropertyBlock();
            charging=LensAudio("Foley/CTCharge",.48f);
            shutter=LensAudio("Foley/CTFlash",.72f);
            laugh=LensAudio("Foley/CTLaugh",.62f);
            hitSound=Resources.Load<AudioClip>("WardAudio/WardPatientImpact");
            Illuminate(0);
        }

        AudioSource LensAudio(string path,float volume){
            var source=lens.gameObject.AddGameAudio();
            source.playOnAwake=false;
            source.clip=Resources.Load<AudioClip>(path);
            source.volume=volume;
            source.spatialBlend=.35f;
            source.minDistance=3;
            source.dopplerLevel=0;
            return source;
        }

        void Track(Vector3 target,float dt){
            var dir=transform.InverseTransformPoint(target);
            float yaw=Mathf.Atan2(dir.x,Mathf.Max(.01f,dir.z))*Mathf.Rad2Deg;
            twist=Mathf.MoveTowards(twist,Mathf.Clamp(yaw*.25f,-24,24),dt*70);
            yoke.localPosition=rest+yoke.parent.InverseTransformVector(Vector3.up*(.009f*Mathf.Sin(Time.time*2.2f)));
            yoke.localRotation=shoulders;
            yoke.rotation=Quaternion.AngleAxis(twist,Vector3.up)*yoke.rotation;
            var last=optic.rotation;
            optic.localRotation=head;
            var aim=Quaternion.FromToRotation(lens.position-optic.position,target-optic.position);
            optic.rotation=Quaternion.RotateTowards(last,Quaternion.RotateTowards(Quaternion.identity,aim,82)*optic.rotation,dt*185);
        }

        // The booth uses solid collision boxes across both panes. Allow only
        // rays inside the glazed openings, leaving the sill, frame and door opaque.
        bool ThroughGlass(RaycastHit hit){
            if(hit.transform!=partition)return false;
            return CTGlass.PaneAt(hit)!=CTGlass.Pane.None;
        }

        bool ClearView(Vector3 from,Vector3 to,bool requirePane=false){
            var ray=to-from;
            int n=Physics.RaycastNonAlloc(from,ray.normalized,hits,ray.magnitude,1,QueryTriggerInteraction.Ignore);
            if(n==hits.Length||requirePane&&n==0)return false;
            for(int i=0;i<n;i++)if(!ThroughGlass(hits[i]))return false;
            return true;
        }

        // Sample the moving silhouette in bone space. The corner post can hide
        // the lens while one shoulder is still visible through the other pane.
        static readonly Vector3[] headPoints={
            new(-.21f,.16f,0),new(.21f,.16f,0),
            new(0,.16f,.21f),new(0,.16f,-.21f),
            new(-.14f,.24f,.13f),new(.14f,.24f,.13f)
        };
        static readonly Vector3[] upperBodyPoints={
            new(-.46f,.01f,.54f),new(.44f,.01f,.54f), // shoulders
            new(-.66f,.19f,.10f),new(.67f,-.12f,.09f), // elbows
            new(-.57f,.36f,.04f),new(.55f,-.08f,.34f),
            new(0,.27f,.18f),new(0,.22f,.42f), // apron
            new(-.28f,-.04f,.88f),new(.26f,.12f,.90f),new(0,0,.99f), // harness
            new(.17f,-.31f,.28f)
        };

        bool Visible(Camera cam){
            if(!body.enabled||(cam.cullingMask&(1<<body.gameObject.layer))==0)return false;
            var from=cam.transform.position;
            float near=cam.nearClipPlane,far=cam.farClipPlane;
            bool InSight(Vector3 point){
                var v=cam.WorldToViewportPoint(point);
                return v.z>=near&&v.z<=far&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1&&ClearView(from,point);
            }
            if(InSight(lens.position))return true;
            foreach(var point in headPoints)if(InSight(optic.TransformPoint(point)))return true;
            foreach(var point in upperBodyPoints)if(InSight(yoke.TransformPoint(point)))return true;
            return false;
        }

        void LateUpdate(){
            if(pending)EndCapture();
            if(imprint){
                float age=Time.time-exposedAt;
                if(age>=Recovery)ReleaseImprint();
                else{
                    exposureFx.active=Time.timeScale>0;
                    exposureFx.fx.SetFloat("_Age",age);
                    if(exposureFx.active&&age<.92f&&!tour.BlockInput&&tour.player.hp>0)
                        reaction.FlashFlinch(age);
                }
            }
            if(!tour)return;
            if(Time.timeScale==0){
                if(!audioPaused){
                    charging.Pause();
                    shutter.Pause();
                    laugh.Pause();
                    audioPaused=true;
                }
                return;
            }
            if(audioPaused){
                charging.UnPause();
                shutter.UnPause();
                laugh.UnPause();
                audioPaused=false;
            }
            if(Time.deltaTime<=0)return;
            var p=tour.player;
            bool active=tour.level==1&&tour.Entered&&!tour.BlockInput&&!tour.Hidden&&p.hp>0;
            Tick(p,active,Time.deltaTime);
        }

        void Tick(HororaPlayer p,bool active,float dt){
            var pos=p.transform.position;
            if(!CTGlass.InRoom(pos)){
                alerted=false;
                ResetExposure();
                return;
            }
            if(!active){ResetExposure();return;}
            var target=pos+Vector3.up*(p.Crouched?1.03f:1.53f);
            bool visible=Visible(p.view);
            if(!alerted&&(visible||ClearView(optic.position,target)))alerted=true;
            Track(alerted?target:transform.TransformPoint(new Vector3(1.2f,1,1.25f)),dt);
            if(tour.CanShowDressingKey){
                var camera=p.view.transform;
                var key=tour.DressingKeyPosition;
                bool LookingAt(Vector3 point)=>Vector3.Dot(camera.forward,(point-camera.position).normalized)>.9f
                    &&ClearView(camera.position,point,true);
                if(LookingAt(key)||visible&&LookingAt(optic.position)){
                    ResetExposure();
                    tour.StartCoroutine(tour.ShowDressingKey());
                    return;
                }
            }
            // Only the part of this frame after the shutter rest counts as charge.
            if(cooldown>0){
                float wait=Mathf.Min(dt,cooldown);
                cooldown-=wait;
                dt-=wait;
            }
            if(alerted&&dt>.00001f){
                if(elapsed==0)charging.Play();
                elapsed+=dt;
                if(elapsed>=Exposure-.00001f){
                    elapsed=0;
                    cooldown=Rest;
                    charging.Stop();
                    shutter.Play();
                    // The shutter keeps its cadence behind cover. Only a frontal
                    // view at the instant of exposure can hurt Horora.
                    if(visible&&Vector3.Dot(p.transform.forward,optic.position-pos)>0){
                        float before=p.hp;
                        p.WardDamage(hitSound,Damage,.38f);
                        if(p.hp<before){
                            p.ShoveBack(optic.position);
                            Expose(p.view);
                            laugh.PlayDelayed(.18f);
                        }
                    }
                }
            }
            Illuminate(elapsed/Exposure);
        }

        void Illuminate(float amount){
            float burst=1-Mathf.SmoothStep(0,1,(Rest-cooldown)/.17f);
            float energy=amount*amount;
            props.SetColor(Emission,new Color(.23f+5*energy,.006f+.045f*energy,.002f)+Color.white*(8*burst));
            body.SetPropertyBlock(props);
            flare.enabled=spill.enabled=amount>0||burst>0;
            if(!flare.enabled)return;
            flare.transform.position=lens.position+(lens.position-optic.position).normalized*.05f;
            props.SetFloat(Charge,amount);
            props.SetFloat(Flash,burst);
            flare.SetPropertyBlock(props);
            spill.color=burst>0?new Color(.84f,.93f,1):new Color(1,.045f,.018f);
            spill.range=burst>0?8.5f:1.2f;
            spill.intensity=.32f*energy+burst*32;
        }

        void StopAudio(){
            charging.Stop();
            shutter.Stop();
            laugh.Stop();
            audioPaused=false;
        }

        void ResetExposure(){
            if(elapsed==0&&cooldown==0&&!shutter.isPlaying&&!laugh.isPlaying&&!audioPaused)return;
            StopAudio();
            elapsed=cooldown=0;
            Illuminate(0);
        }
        // Capture once before the HUD. The residue stays in screen space
        // even when Horora turns away during the next charge.
        const float Recovery=1.65f;
        float exposedAt;
        PlayerViewPass exposureFx;
        HororaTumble reaction;
        Camera pending;
        RenderTexture imprint;
        bool captured;

        void Expose(Camera cam){
            reaction??=new HororaTumble(tour.player);
            exposureFx??=new PlayerViewPass(cam,"CTAfterimage",1);
            if(!exposureFx.fx)return;
            exposedAt=Time.time;
            exposureFx.fx.SetVector("_Lens",cam.WorldToViewportPoint(lens.position));
            exposureFx.fx.SetFloat("_Seed",Mathf.Repeat(exposedAt,1));
            imprint=RenderTexture.GetTemporary(Mathf.Max(1,cam.pixelWidth/4),Mathf.Max(1,cam.pixelHeight/4),0,RenderTextureFormat.ARGB32);
            imprint.filterMode=FilterMode.Bilinear;
            imprint.wrapMode=TextureWrapMode.Clamp;
            captured=false;
            pending=cam;
            CameraCaptureBridge.AddCaptureAction(cam,Capture);
        }

        void Capture(RenderTargetIdentifier source,CommandBuffer cmd){
            cmd.Blit(source,imprint);
            captured=true;
        }

        void EndCapture(){
            // Removing the callback during the render pass would invalidate its enumerator.
            if(pending)CameraCaptureBridge.RemoveCaptureAction(pending,Capture);
            pending=null;
        }

        void ReleaseImprint(){
            if(exposureFx!=null)exposureFx.active=false;
            if(!imprint)return;
            RenderTexture.ReleaseTemporary(imprint);
            imprint=null;
        }

        void OnDisable(){
            alerted=false;
            EndCapture();
            ReleaseImprint();
            if(charging&&shutter)ResetExposure();
        }

        void OnDestroy(){
            exposureFx?.Release();
        }

        void OnGUI(){
            if(Time.timeScale==0||Event.current.type!=EventType.Repaint)return;
            if(!imprint){
                // Reflected light reaches the screen even if the lens is out of view.
                float fade=Mathf.Clamp01(1-(Rest-cooldown)/.24f);
                if(fade<=0)return;
                var previous=GUI.color;
                GUI.color=new Color(.87f,.94f,1,.56f*fade*fade);
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
                GUI.color=previous;
                return;
            }
            var afterimage=exposureFx.fx;
            afterimage.SetFloat("_Age",Time.time-exposedAt);
            afterimage.SetFloat("_Aspect",(float)Screen.width/Mathf.Max(1,Screen.height));
            Texture image=captured?imprint:Texture2D.blackTexture;
            Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),image,afterimage,0);
        }
    }
}

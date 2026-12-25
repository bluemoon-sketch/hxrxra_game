using UnityEngine;

namespace Ponyeo {
    // Sample the final shoulder camera, after HororaPlayer has positioned it.
    [DefaultExecutionOrder(1100)]
    public sealed class CTTechnician : MonoBehaviour {
        const float Exposure=3.5f, Damage=10f;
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
        AudioSource charging,shutter;
        bool audioPaused;
        float elapsed,flash,twist;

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
            // The next charge can start while the shutter is still ringing.
            charging=LensAudio("Foley/CTCharge",.48f);
            shutter=LensAudio("Foley/CTFlash",.72f);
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
            var p=partition.InverseTransformPoint(hit.point);
            if(p.y<1.01f||p.y>2.39f)return false;
            return Mathf.Abs(hit.normal.z)>.9f ? p.x>-12.49f&&p.x<-10.45f :
                   Mathf.Abs(hit.normal.x)>.9f&&p.z>29.98f&&p.z<31.57f;
        }

        bool ClearView(Vector3 from,Vector3 to,bool requirePane=false){
            var ray=to-from;
            int n=Physics.RaycastNonAlloc(from,ray.normalized,hits,ray.magnitude,1,QueryTriggerInteraction.Ignore);
            if(n==hits.Length||requirePane&&n==0)return false;
            for(int i=0;i<n;i++)if(!ThroughGlass(hits[i]))return false;
            return true;
        }

        bool Visible(Camera cam,Vector3 player){
            var eye=lens.position;
            var v=cam.WorldToViewportPoint(eye);
            if(v.z<cam.nearClipPlane||v.z>cam.farClipPlane||v.x<0||v.x>1||v.y<0||v.y>1)return false;
            var flat=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up);
            if(Vector3.Dot(eye-player,flat)<=0)return false;
            return ClearView(cam.transform.position,eye);
        }

        void LateUpdate(){
            if(!tour)return;
            if(Time.timeScale==0){
                if(!audioPaused){
                    charging.Pause();
                    shutter.Pause();
                    audioPaused=true;
                }
                return;
            }
            if(audioPaused){
                charging.UnPause();
                shutter.UnPause();
                audioPaused=false;
            }
            if(Time.deltaTime<=0)return;
            var p=tour.player;
            bool active=tour.level==1&&tour.Entered&&!tour.BlockInput&&!tour.Hidden&&p.hp>0;
            Tick(p,active,Time.deltaTime);
        }

        void Tick(HororaPlayer p,bool active,float dt){
            var pos=p.transform.position;
            if(!active||(pos-transform.position).sqrMagnitude>144){
                ResetExposure();
                return;
            }
            var target=pos+Vector3.up*(p.Crouched?1.03f:1.53f);
            Track(ClearView(optic.position,target)?target:transform.TransformPoint(new Vector3(1.2f,1,1.25f)),dt);
            flash=Mathf.Max(0,flash-dt);
            bool visible=Visible(p.view,pos);
            if(pos.x< -8.5f&&pos.z>25.5f&&pos.z<31.6f&&tour.CanShowDressingKey){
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
            if(visible){
                if(elapsed==0)charging.Play();
                elapsed+=dt;
                if(elapsed>=Exposure-.00001f){
                    elapsed=0;
                    flash=.36f;
                    charging.Stop();
                    shutter.Play();
                    p.WardDamage(null,Damage);
                }
            }else if(elapsed>0||shutter.isPlaying){
                StopAudio();
                elapsed=0;
            }
            Illuminate(elapsed/Exposure);
        }

        void Illuminate(float amount){
            float burst=Mathf.Clamp01((flash-.23f)/.13f);
            float energy=amount*amount;
            props.SetColor(Emission,new Color(.23f+5*energy,.006f+.045f*energy,.002f)+Color.white*(8*burst));
            body.SetPropertyBlock(props);
            flare.enabled=spill.enabled=amount>0||burst>0;
            if(!flare.enabled)return;
            flare.transform.position=lens.position+(lens.position-optic.position).normalized*.05f;
            props.SetFloat(Charge,amount);
            props.SetFloat(Flash,burst);
            flare.SetPropertyBlock(props);
            spill.color=Color.Lerp(new Color(1,.045f,.018f),Color.white,burst);
            spill.intensity=.32f*energy+burst*4;
        }

        void StopAudio(){
            charging.Stop();
            shutter.Stop();
            audioPaused=false;
        }

        void ResetExposure(){
            if(elapsed==0&&flash==0&&!shutter.isPlaying&&!audioPaused)return;
            StopAudio();
            elapsed=flash=0;
            Illuminate(0);
        }
        void OnDisable(){
            if(charging&&shutter)ResetExposure();
        }

        void OnGUI(){
            if(flash<=0||Event.current.type!=EventType.Repaint)return;
            var prev=GUI.color;
            GUI.color=new Color(.95f,.98f,1,Mathf.SmoothStep(0,.88f,flash/.32f));
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=prev;
        }
    }
}

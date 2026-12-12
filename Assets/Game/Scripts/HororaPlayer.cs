using UnityEngine;
using UnityEngine.InputSystem;
namespace Ponyeo {
    [RequireComponent(typeof(CharacterController))]
    public partial class HororaPlayer : MonoBehaviour {
        public Transform visual;
        public Camera view;
        public Light flashlight;
        public Animation animationPlayer;
        public Transform torchLens,torchAim;
        public float walkSpeed=1.25f;
        public float runSpeed=>walkSpeed*2.2f;
        public HospitalTour tour;
        public bool Jumping{get;private set;}
        Vector3 takeoff; float landingUntil,shakeUntil,launchAt;
        bool loadingJump;
        public float yaw, pitch=12;
        public float hp=100,rage,charge=180;
        public int batteries=18;
        public bool lightOn=true;
        CharacterController motor;
        float gravity, attackUntil, nextAttack, attackHitAt, invulnerableUntil, reloadAt, dodgeUntil;
        bool hitPending,heavy;
        StrikeAudio strikes;
        void OnEnable(){
            strikes??=new StrikeAudio();
            if(hitPending)strikes.Begin(Tool,heavy);
        }
        Vector3 dodgeDirection;
        Vector3 movement, movementSmooth;
        string locomotion;
        public bool Guarding => Mouse.current!=null && Mouse.current.rightButton.isPressed;
        public bool Busy => Time.time<attackUntil || Time.time<staggerUntil || reloadAt>0 || Jumping || Time.time<landingUntil;
        float standingHeight,crouchBlend;
        Vector3 standingCenter;
        public bool Crouched {get;private set;}
        public bool TurningBack {get;private set;}
        float turnTime,startYaw,startPitch,goalYaw;
        Quaternion startRotation;
        bool waitForRelease;
        void Awake(){
            motor=GetComponent<CharacterController>();
            standingHeight=motor.height;standingCenter=motor.center;
        }
        void Stance(bool low){
            Crouched=low;
            float drop=low?.34f:0;
            motor.height=standingHeight-drop;
            motor.center=standingCenter-Vector3.up*(drop*.5f);
        }
        public void SetCrouch(bool held){
            if(Crouched==held||Busy)return;
            if(!held){
                float top=standingCenter.y+standingHeight*.5f-motor.radius;
                var end=transform.position+Vector3.up*top;
                if(Physics.CheckCapsule(end-Vector3.up*.34f,end,motor.radius,1,QueryTriggerInteraction.Ignore))return;
            }
            Stance(held);
        }
        public Vector3 LimitDrive(Vector3 delta){
            if(!tour||tour.level!=0||delta.z>=0||transform.position.z+delta.z>HospitalTour.ReturnLine)return delta;
            delta.z=HospitalTour.ReturnLine-transform.position.z;
            movement.z=movementSmooth.z=takeoff.z=0;
            if(!TurningBack){
                startYaw=yaw;startPitch=pitch;startRotation=transform.rotation;
                goalYaw=Mathf.Atan2(-transform.position.x,-transform.position.z)*Mathf.Rad2Deg;
                turnTime=0;TurningBack=waitForRelease=true;
                movement=movementSmooth=takeoff=Vector3.zero;
                tour.TurnNotice();
            }
            return delta;
        }
        void FaceEntrance(){
            turnTime+=Time.deltaTime;
            float u=Mathf.SmoothStep(0,1,turnTime/.84f);
            yaw=Mathf.LerpAngle(startYaw,goalYaw,u);pitch=Mathf.Lerp(startPitch,-6,u);
            transform.rotation=Quaternion.Slerp(startRotation,Quaternion.Euler(0,goalYaw,0),u);
            if(u>=1)TurningBack=false;
        }
        public void Teleport(Vector3 p){ResetCombo();cameraDistance=3;shoulder=.45f;lift=.15f;SetPlayerVisible(true);motor.enabled=false;Stance(false);TurningBack=waitForRelease=false;crouchBlend=0;transform.position=p;motor.enabled=true;gravity=0;movement=Vector3.zero;movementSmooth=Vector3.zero;yaw=0;pitch=5;Jumping=hitPending=false;landingUntil=attackUntil=reloadAt=dodgeUntil=0;transform.rotation=Quaternion.identity;Animate("Idle",.04f);}
        public void Jump(Vector3 input,bool sprint){
            if(Crouched||TurningBack||!motor.isGrounded||Busy||Time.time<dodgeUntil)return;
            takeoff=Vector3.ClampMagnitude(input,1)*1.21f*(sprint?runSpeed:walkSpeed);
            movement=takeoff;movementSmooth=Vector3.zero;
            if(takeoff.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(takeoff);
            Jumping=loadingJump=true;launchAt=Time.time+.055f;Timed("Load",.055f,.016f);
        }
        public void Animate(string name,float fade=.18f){if(animationPlayer && animationPlayer[name]!=null){
            bool gait=(name=="Walk"||name=="Run")&&(locomotion=="Walk"||locomotion=="Run");
            if(gait&&animationPlayer[locomotion]!=null)animationPlayer[name].normalizedTime=animationPlayer[locomotion].normalizedTime%1;
            if(name is "Walk" or "Run" or "Idle" or "Crouch" or "Sneak")animationPlayer[name].wrapMode=WrapMode.Loop;
            animationPlayer.CrossFade(name,fade);locomotion=name;
        }}
        public void UpdateGait(float actualSpeed,bool run){
            if(Busy||Time.time<=dodgeUntil||!animationPlayer)return;
            string clip=Crouched?(actualSpeed>.1f?"Sneak":"Crouch"):actualSpeed>.12f?(run&&actualSpeed>1.5f?"Run":"Walk"):"Idle";
            var state=animationPlayer[clip];
            if(state==null)return;
            if(locomotion!=clip||!animationPlayer.IsPlaying(clip))Animate(clip);
            state.speed=clip is "Idle" or "Crouch"?1:Mathf.Clamp(actualSpeed/(clip=="Run"?2.75f:clip=="Sneak"?.70f:1.125f),.35f,1.65f);
        }
        void Update(){
            var g=AdventureGame.Instance;if(tour?tour.BlockInput:(!g||g.Paused))return;
            var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
            bool input=!tour||tour.ReadControls;
            if(TurningBack){FaceEntrance();input=false;}
            if(input)yaw+=m.delta.ReadValue().x*.12f*(tour?tour.Sensitivity:1);if(input)pitch=Mathf.Clamp(pitch-m.delta.ReadValue().y*.10f*(tour?tour.Sensitivity:1),-25,55);
            Vector2 axes=!input?Vector2.zero:tour?new Vector2((tour.Held(Key.D)?1:0)-(tour.Held(Key.A)?1:0),(tour.Held(Key.W)?1:0)-(tour.Held(Key.S)?1:0)):new Vector2((k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0),(k.wKey.isPressed||k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed||k.downArrowKey.isPressed?1:0));
            if(input&&waitForRelease){
                if(axes.sqrMagnitude==0)waitForRelease=false;
                else axes=Vector2.zero;
            }
            if(input&&tour)SetCrouch(tour.Held(Key.LeftCtrl));
            crouchBlend=Mathf.MoveTowards(crouchBlend,Crouched?1:0,Time.deltaTime*5);
            Vector3 direction=Quaternion.Euler(0,yaw,0)*new Vector3(axes.x,0,axes.y).normalized;
            bool run=input&&!Crouched&&(tour?tour.Held(Key.LeftShift):k.leftShiftKey.isPressed||k.rightShiftKey.isPressed);
            if(input&&(tour?tour.Down(Key.Space):k.spaceKey.wasPressedThisFrame))Jump(direction,run);
            if(!tour&&input&&k.ctrlKey.wasPressedThisFrame && Time.time>dodgeUntil+.6f && !Busy){dodgeUntil=Time.time+.28f;invulnerableUntil=Time.time+.18f;dodgeDirection=direction.sqrMagnitude>.01f?direction:transform.forward;Animate("Dodge");}
            if(direction.sqrMagnitude>.01f && !Busy)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(direction),Time.deltaTime*14);
            else if(!TurningBack&&!Busy && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,yaw))>35)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.Euler(0,yaw,0),Time.deltaTime*4);
            if(tour)UpdateCombo(k,input);
            if(input&&m.leftButton.wasPressedThisFrame) Attack(false);
            if(input&&(tour?tour.Down(Key.Q):k.qKey.wasPressedThisFrame) && (tour||rage>=100)) Attack(true);
            if(hitPending){
                strikes.Swing(tour?tour.cues:g.audioSource,attackHitAt-Time.time);
                if(Time.time>=attackHitAt){
                    hitPending=false;
                    if(tour)impactDue=true;
                    else if(g.Strike(heavy))strikes.Impact(g.audioSource,true);
                    shakeUntil=Time.time+(heavy?.14f:.06f);
                }
            }
            float speed=Busy?.35f:Crouched?.70f:(Guarding?.9f:(run?runSpeed:walkSpeed));
            if(Jumping&&loadingJump&&Time.time>=launchAt){
                loadingJump=false;gravity=5.05f;
                Timed(takeoff.sqrMagnitude>.01f?"Leap":"Jump",.455f,.025f);
            }
            if(motor.isGrounded && gravity<0)gravity=-2;
            float accel=Jumping&&!loadingJump?-22.2f:Physics.gravity.y;
            float vertical=gravity+.5f*accel*Time.deltaTime;
            gravity+=accel*Time.deltaTime;
            movement=Vector3.SmoothDamp(movement,direction*speed,ref movementSmooth,axes.sqrMagnitude>.01f?.13f:.1f);
            var velocity=Time.time<dodgeUntil?dodgeDirection*6.5f:movement;
            if(Jumping)velocity=loadingJump?takeoff*.45f:takeoff;
            else if(Time.time<staggerUntil)velocity=recoil*(5.4f*(staggerUntil-Time.time));
            if(Time.time<attackUntil)velocity=transform.forward*Mathf.Max(0,1-Mathf.Abs(Time.time-attackHitAt+.032f)/.105f)*(heavy?3.35f:1.5f);
            var before=transform.position;
            var contact=motor.Move(LimitDrive(LimitTorchApproach((velocity+Vector3.up*vertical)*Time.deltaTime)));
            if((contact&CollisionFlags.Above)!=0)gravity=Mathf.Min(0,gravity);
            if(Jumping&&!loadingJump&&gravity<0&&motor.isGrounded){Jumping=false;landingUntil=Time.time+.10f;Timed("Land",.10f,.021f);}
            float actualSpeed=Vector3.ProjectOnPlane(transform.position-before,Vector3.up).magnitude/Mathf.Max(.001f,Time.deltaTime);
            UpdateGait(actualSpeed,run);
            if(input&&(!tour||TorchEquipped)&&(tour?tour.Down(Key.F):k.fKey.wasPressedThisFrame))lightOn=!lightOn;
            if(lightOn&&!tour)charge=Mathf.Max(0,charge-Time.deltaTime);
            if(g&&k.rKey.wasPressedThisFrame && !Busy && AdventureRules.CanReplace(charge,batteries)){reloadAt=Time.time+1.2f;Animate("Interact");g.Toast("건전지 교체 중…");}
            if(reloadAt>0 && Time.time>=reloadAt){batteries-=2;charge=180;reloadAt=0;g.Sound(620,.12f,.12f);}
            flashlight.enabled=lightOn&&(!tour||!tour.BlockInput);if(!tour){flashlight.range=charge>0?17:4;flashlight.intensity=charge>0?32:2.5f;}
        }
        public void Attack(bool strong){
            if(tour){QueueStrike();return;}
            if(Crouched||TurningBack||Time.time<nextAttack || Busy||Time.time<dodgeUntil)return;
            heavy=strong;if(strong)rage=0;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            attackUntil=Time.time+(strong?1.05f:.6f);nextAttack=attackUntil;
            attackHitAt=Time.time+(strong?.42f:.23f);hitPending=true;
            strikes.Begin(0,strong);
            if(strong)invulnerableUntil=attackUntil;
            Animate(strong?"Heavy":"Punch",.06f);
        }
        public void Damage(float amount,Vector3 source){
            if(Time.time<invulnerableUntil || AdventureGame.Instance.Paused)return;
            if(Guarding && Vector3.Dot(transform.forward,(source-transform.position).normalized)>.3f)amount*=.3f;
            hp=Mathf.Max(0,hp-amount);reloadAt=0;invulnerableUntil=Time.time+.7f;
            Animate("Hit",.03f);AdventureGame.Instance.Hurt();
            if(hp<=0)AdventureGame.Instance.Die();
        }
        float cameraDistance=3,shoulder=.45f,lift=.15f;
        bool hidden;
        const int PlayerMask=1<<9;
        public void SetPlayerVisible(bool show){
            if(!view)return;
            hidden=!show;
            if(show)view.cullingMask|=PlayerMask;
            else view.cullingMask&=~PlayerMask;
        }
        public void PlaceCamera(float dt){
            var target=transform.position+Vector3.up*(1.42f-.35f*Mathf.SmoothStep(0,1,crouchBlend));
            var aim=Quaternion.Euler(pitch,yaw,0);
            float tan=Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float radius=Mathf.Max(.16f,.035f+view.nearClipPlane*Mathf.Sqrt(1+tan*tan*(1+view.aspect*view.aspect)));
            float Safe(Vector3 delta){
                if(Physics.CheckSphere(target,radius,1,QueryTriggerInteraction.Ignore))return 0;
                if(!Physics.SphereCast(target,radius,delta.normalized,out var hit,delta.magnitude,1,QueryTriggerInteraction.Ignore))return delta.magnitude;
                return Mathf.Max(0,hit.distance-.035f);
            }
            float focus=0;
            if(tour&&tour.level>=0){
                Vector3 posInRoom=transform.position;
                float dz=posInRoom.z>=5?posInRoom.z-5:posInRoom.z;
                if(posInRoom.x< -12.86f&&posInRoom.x> -15.54f&&posInRoom.z<7&&dz>.35f){
                    focus=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.1f,1.27f,dz))*
                          Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,.94f,-(aim*Vector3.forward).z));
                }
            }
            float boom=Mathf.Lerp(1.68f,.97f,focus);
            var offset=new Vector3(Mathf.Lerp(.45f,.477f,focus),.15f, -boom);
            float best=Safe(aim*offset);
            if(best<1.45f&&focus<.1f){
                void Try(float x,float y){
                    var candidate=new Vector3(x,y,-boom);
                    float available=Safe(aim*candidate)*boom/candidate.magnitude;
                    if(available<best+.19f)return;
                    offset=candidate;best=available;
                }
                Try(-.47f,.15f);Try(0,.79f);
            }
            float blend=1-Mathf.Exp(-13*dt);
            shoulder=Mathf.Lerp(shoulder,offset.x,blend);lift=Mathf.Lerp(lift,offset.y,blend);
            float shake=shakeUntil>Time.time?Mathf.Sin(Time.time*115)*(shakeUntil-Time.time)*.21f:0;
            var delta=aim*new Vector3(shoulder,lift+shake,-boom);
            // Test the interpolated path too. Retreat immediately, recover gradually.
            float max=Safe(delta);
            cameraDistance=Mathf.Min(max,Mathf.Lerp(cameraDistance,max,1-Mathf.Exp(-7*dt)));
            var pos=target+delta.normalized*cameraDistance;
            view.transform.SetPositionAndRotation(pos,aim);
            float depth=Vector3.Dot(target-pos,view.transform.forward);
            SetPlayerVisible(depth>(hidden&&focus<.5f?1.09f:.88f));
        }
        float spread;
        void AimBeam(Vector3 source,Vector3 forward){
            if(tour&&flashlight.enabled){
                const int walls=1;
                const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
                const float reach=2.35f;
                var cam=view.transform;
                var chest=transform.position+Vector3.up*(source.y-transform.position.y);
                // The animated hand may have passed through the wall already.
                var arm=source-chest;
                if(Physics.SphereCast(chest,.085f,arm.normalized,out var block,arm.magnitude,walls,ignore))
                    source=chest+arm.normalized*Mathf.Max(0,block.distance-.035f);
                float distance=Physics.SphereCast(source,.095f,forward,out var hit,reach,walls,ignore)
                    ?hit.distance:reach;
                if(Physics.CheckSphere(source,.09f,walls,ignore))distance=0;
                float target=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.22f,reach,distance));
                // Back off instantly on contact. Ease back to the real lens as we leave.
                spread=Mathf.Max(target,Mathf.MoveTowards(spread,target,Time.deltaTime*5));
                if(spread>0){
                    Vector3 nearOrigin=Vector3.Lerp(chest,cam.position,.36f);
                    var shift=nearOrigin-chest;
                    if(Physics.SphereCast(chest,.09f,shift.normalized,out var back,shift.magnitude,walls,ignore))
                        nearOrigin=chest+shift.normalized*Mathf.Max(0,back.distance-.04f);
                    source=Vector3.Lerp(source,nearOrigin,spread);
                    float depth=Vector3.Dot(source-cam.position,cam.forward);
                    var focus=cam.position+cam.forward*(depth+Mathf.Max(.81f,distance));
                    forward=Vector3.Slerp(forward,(focus-source).normalized,spread);
                }
                // Sample the cone as well as its axis so an off-centre basin rim
                // or door jamb cannot receive the full long-range intensity.
                float clear=Physics.Raycast(source,forward,out hit,3,walls,ignore)?hit.distance:3;
                float radius=.415f*(clear+Vector3.Dot(source-cam.position,cam.forward));
                float angle=2*Mathf.Atan2(radius,clear)*Mathf.Rad2Deg;
                flashlight.spotAngle=Mathf.Lerp(55,Mathf.Clamp(angle,55,126),Mathf.Clamp01(spread*6));
                flashlight.innerSpotAngle=Mathf.Lerp(24,36,spread);
                float exposure=clear;
                for(int i=0;i<4;i++){
                    var edge=i<2?cam.right:cam.up;
                    var ray=forward+edge*((i%2==0?1:-1)*.34f);
                    if(Physics.Raycast(source,ray,out var rim,exposure,walls,ignore))
                        exposure=Mathf.Min(exposure,rim.distance*1.12f);
                }
                float normal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.45f,2.35f,exposure));
                flashlight.intensity=Mathf.Lerp(Mathf.Max(.05f,1.28f*exposure*exposure),32,normal);
                flashlight.shadowNearPlane=.055f;
            }
            flashlight.transform.SetPositionAndRotation(source,Quaternion.LookRotation(forward));
        }
        void LateUpdate(){
            if(tour)SupportTorch();
            if(!view||tour&&(tour.InSequence||tour.opening&&tour.opening.Active))return;
            if(tour)PoseEquipment();
            PlaceCamera(Time.deltaTime);
            if(torchLens&&torchAim){
                var beam=(torchAim.position-torchLens.position).normalized;
                var aimPoint=view.transform.position+view.transform.forward*12;
                var desiredBeam=(aimPoint-torchLens.position).normalized;
                if(hidden){
                    AimBeam(view.transform.position,view.transform.forward);
                    return;
                }
                // Keep the emission at the actual glass and limit steering away from the modeled barrel.
                beam=Vector3.RotateTowards(beam,desiredBeam,48*Mathf.Deg2Rad,0);
                AimBeam(torchLens.position,beam);
            }else flashlight.transform.SetPositionAndRotation(view.transform.position+view.transform.right*.12f,view.transform.rotation);
        }
    }
}

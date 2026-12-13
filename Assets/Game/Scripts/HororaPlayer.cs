using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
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
        const float maxTravelYaw=30f;
        float travelYaw,turnSpeed,lensBlend;
        internal float TravelYaw=>travelYaw;
        string locomotion;
        public bool Guarding => !tour && Mouse.current!=null && Mouse.current.rightButton.isPressed;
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
            if(tour&&flashlight)ConfigureHospitalBeam(flashlight);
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
        public void Teleport(Vector3 p){ResetCombo();sideStep=0;SideRun=0;cameraDistance=-1;SetPlayerVisible(true);motor.enabled=false;Stance(false);TurningBack=waitForRelease=false;crouchBlend=0;transform.position=p;motor.enabled=true;gravity=0;movement=movementSmooth=Vector3.zero;yaw=travelYaw=turnSpeed=lensBlend=0;pitch=5;Jumping=hitPending=false;landingUntil=attackUntil=reloadAt=dodgeUntil=0;transform.rotation=Quaternion.identity;Animate("Idle",.04f);}
        Quaternion MovementFacing(Vector3 direction){
            // Backpedal relative to the view, including diagonal steps and takeoff.
            var facing=Quaternion.Euler(0,yaw,0);
            return Vector3.Dot(direction,facing*Vector3.forward)<-.001f ? facing : Quaternion.LookRotation(direction);
        }
        void FaceTravel(Vector3 direction,float dt){
            if(TurningBack){travelYaw=turnSpeed=lensBlend=0;return;}
            // A lateral sprint turns the legs in FootContact, not the torch or camera.
            if(sideSprint)direction=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            bool moving=direction.sqrMagnitude>.01f;
            var facing=moving?MovementFacing(direction):Quaternion.Euler(0,yaw,0);
            float offset=Mathf.DeltaAngle(yaw,facing.eulerAngles.y);
            bool turningSideways=Mathf.Abs(offset)>.01f;
            if(tour&&(turningSideways||travelYaw!=0||lensBlend>0)){
                // Keep the source at the lens even when a reversal crosses zero yaw.
                lensBlend=Mathf.MoveTowards(lensBlend,turningSideways?1:0,dt*4);
                // Keep full diagonal movement while limiting how far the body turns.
                offset=Mathf.Clamp(offset,-maxTravelYaw,maxTravelYaw);
                travelYaw=Mathf.SmoothDamp(travelYaw,offset,ref turnSpeed,.095f,540f,dt);
                if(Mathf.Abs(travelYaw-offset)<.05f){
                    travelYaw=Mathf.Abs(offset)<.01f?0:offset;
                    turnSpeed=0;
                }
                transform.rotation=Quaternion.Euler(0,yaw+travelYaw,0);
            }else if(sideStep!=0){
                transform.rotation=Quaternion.RotateTowards(transform.rotation,facing,dt*240f);
            }else if(moving||Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,yaw))>35){
                transform.rotation=Quaternion.Slerp(transform.rotation,facing,dt*(moving?14:4));
            }
        }
        public void Jump(Vector3 input,bool sprint){
            if(Crouched||TurningBack||!motor.isGrounded||Busy||Time.time<dodgeUntil)return;
            takeoff=Vector3.ClampMagnitude(input,1)*1.21f*(sprint?runSpeed:walkSpeed);
            movement=takeoff;movementSmooth=Vector3.zero;
            if(!tour&&takeoff.sqrMagnitude>.01f)transform.rotation=MovementFacing(takeoff);
            Jumping=loadingJump=true;launchAt=Time.time+.055f;Timed("Load",.055f,.016f);
        }
        public void Animate(string name,float fade=.18f){if(animationPlayer && animationPlayer[name]!=null){
            bool gait=(name=="Walk"||name=="Run")&&(locomotion=="Walk"||locomotion=="Run");
            if(gait&&animationPlayer[locomotion]!=null)animationPlayer[name].normalizedTime=Mathf.Repeat(animationPlayer[locomotion].normalizedTime,1);
            // Scripted walks (doors, lockers, phone) must not inherit reverse playback.
            if(name is "Walk" or "Run" or "Sneak")animationPlayer[name].speed=1;
            if(name is "Walk" or "Run" or "Idle" or "Crouch" or "Sneak")animationPlayer[name].wrapMode=WrapMode.Loop;
            animationPlayer.CrossFade(name,fade);locomotion=name;
        }}
        internal void StopLocomotion(){
            // BlockInput skips Update, but the previous loop and SmoothDamp velocity survive it.
            movement=movementSmooth=Vector3.zero;
            sideStep=0;
            sideSprint=false;
            SideRun=0;
            turnSpeed=0;
            if(tour&&tour.InFlashback)travelYaw=lensBlend=0;
            if(locomotion is "Walk" or "Run" or "Sneak")
                Animate(Crouched?"Crouch":"Idle",Time.timeScale==0?0:.08f);
        }
        public void UpdateGait(float actualSpeed,bool run,bool backwards=false){
            if(Busy||Time.time<=dodgeUntil||!animationPlayer)return;
            string clip=Crouched?(actualSpeed>.1f?"Sneak":"Crouch"):actualSpeed>.12f?(run&&actualSpeed>1.5f?"Run":"Walk"):"Idle";
            var state=animationPlayer[clip];
            if(state==null)return;
            if(locomotion!=clip||!animationPlayer.IsPlaying(clip))Animate(clip);
            state.speed=clip is "Idle" or "Crouch"?1:Mathf.Clamp(actualSpeed/(clip=="Run"?2.75f:clip=="Sneak"?.70f:1.125f),.35f,1.65f);
            if(backwards && (clip is "Walk" or "Run" or "Sneak"))state.speed=-state.speed;
        }
        // One tap completes a single step. Holding repeats it without changing the view.
        const float sideLength=.27f,heldStepRate=1.2f;
        int sideStep;
        bool sideHeld,repeatStep,sideSprint;
        float sidePhase,sideTravel;
        internal float SideRun {get;private set;}
        internal float SidePhase=>sidePhase;
        internal float SideStride=>sideStep*sideLength;
        internal float SideProgress=>Mathf.SmoothStep(0,1,sidePhase);
        Vector2 ResolveTravel(bool left,bool right,float forward,bool sprint){
            int side=(right?1:0)-(left?1:0);
            sideSprint=false;
            if(forward!=0||left&&right||Busy||TurningBack||waitForRelease||Time.time<dodgeUntil){
                sideStep=0;
                return new Vector2(forward!=0?side:0,forward);
            }
            if(sprint&&side!=0){
                sideSprint=true;
                sideStep=0;
                sideHeld=false;
                return new Vector2(side,0);
            }
            if(sidePhase>=1||(side!=0&&side!=sideStep)){
                repeatStep=sideHeld&&side!=0&&side==sideStep;
                sideStep=side;
                sidePhase=sideTravel=0;
            }
            sideHeld=side!=0;
            return Vector2.zero;
        }
        Vector2 ReadTravelInput(Keyboard k,Mouse m,bool sprint){
            if(m!=null){
                var look=m.delta.ReadValue()*(tour?tour.Sensitivity:1);
                yaw+=look.x*.12f;
                pitch=Mathf.Clamp(pitch-look.y*.10f,-25,55);
            }
            if(tour){
                int Axis(Key plus,Key minus)=>(tour.Held(plus)?1:0)-(tour.Held(minus)?1:0);
                return ResolveTravel(tour.Held(Key.A),tour.Held(Key.D),Axis(Key.W,Key.S),sprint);
            }
            return ResolveTravel(k.aKey.isPressed||k.leftArrowKey.isPressed,k.dKey.isPressed||k.rightArrowKey.isPressed,
                (k.wKey.isPressed||k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed||k.downArrowKey.isPressed?1:0),sprint);
        }
        Vector3 TravelDirection(Vector2 axes)=>Quaternion.Euler(0,yaw,0)*new Vector3(axes.x,0,axes.y).normalized;
        void SmoothTravel(Vector3 direction,float speed){
            if(sideStep!=0&&!Busy&&Time.deltaTime>0){
                float duration=(Crouched?.56f:.36f)/(repeatStep?heldStepRate:1f);
                sidePhase+=Time.deltaTime/duration;
                if(sidePhase>=.99999f)sidePhase=1;
                float distance=SideStride*SideProgress;
                var right=Quaternion.Euler(0,yaw,0)*Vector3.right;
                movement=right*((distance-sideTravel)/Time.deltaTime);
                movementSmooth=Vector3.zero;
                sideTravel=distance;
                return;
            }
            sideStep=0;
            movement=Vector3.SmoothDamp(movement,direction*speed,ref movementSmooth,direction.sqrMagnitude>.01f?.13f:.1f);
        }
        float UpdateTravelGait(Vector3 before,Vector2 axes,bool run){
            var travel=Vector3.ProjectOnPlane(transform.position-before,Vector3.up);
            float actualSpeed=travel.magnitude/Mathf.Max(.001f,Time.deltaTime);
            float target=sideSprint&&!Busy&&actualSpeed>.12f?axes.x:0;
            SideRun=Mathf.MoveTowards(SideRun,target,Time.deltaTime*8);
            if(sideStep!=0){
                // FootContact drives both legs over the idle pose. Don't coast into the next step.
                // Tiny increments at either end of a step can fall below the controller threshold.
                if(actualSpeed<.001f&&movement.magnitude*Time.deltaTime>=motor.minMoveDistance)sideStep=0;
                movement=Vector3.zero;
                UpdateGait(0,false);
                return actualSpeed;
            }
            // Match the feet to the smoothed motion, including coasting after S is released.
            bool backwards=(axes.y<0||axes==Vector2.zero)&&Vector3.Dot(travel,Quaternion.Euler(0,yaw,0)*Vector3.forward)<-.05f*Time.deltaTime;
            UpdateGait(actualSpeed,run,backwards);
            return actualSpeed;
        }
        // Packing runs inside a sequence, so only free movement is enabled here.
        internal float MoveInRoom(){
            bool run=tour.Held(Key.LeftShift);
            var axes=ReadTravelInput(Keyboard.current,Mouse.current,run);
            var direction=TravelDirection(axes);
            FaceTravel(direction,Time.deltaTime);
            SmoothTravel(direction,run?runSpeed:walkSpeed);
            var before=transform.position;
            motor.Move((movement+Vector3.down*2)*Time.deltaTime);
            PlaceCamera(Time.deltaTime);
            return UpdateTravelGait(before,axes,run);
        }
        void Update(){
            var g=AdventureGame.Instance;if(tour?tour.BlockInput:(!g||g.Paused))return;
            var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
            bool input=!tour||tour.ReadControls;
            if(TurningBack){FaceEntrance();input=false;}
            if(input&&tour)SetCrouch(tour.Held(Key.LeftCtrl));
            bool run=input&&!Crouched&&(tour?tour.Held(Key.LeftShift):k.leftShiftKey.isPressed||k.rightShiftKey.isPressed);
            var axes=input?ReadTravelInput(k,m,run&&!Guarding):Vector2.zero;
            if(!input){sideStep=0;sideSprint=false;}
            if(input&&waitForRelease){
                if(axes.sqrMagnitude==0)waitForRelease=false;
                else axes=Vector2.zero;
            }
            crouchBlend=Mathf.MoveTowards(crouchBlend,Crouched?1:0,Time.deltaTime*5);
            var direction=TravelDirection(axes);
            if(input&&(tour?tour.Down(Key.Space):k.spaceKey.wasPressedThisFrame))Jump(direction,run);
            if(!tour&&input&&k.ctrlKey.wasPressedThisFrame && Time.time>dodgeUntil+.6f && !Busy){dodgeUntil=Time.time+.28f;invulnerableUntil=Time.time+.18f;dodgeDirection=direction.sqrMagnitude>.01f?direction:transform.forward;Animate("Dodge");}
            if(!Busy||tour&&Jumping)FaceTravel(Jumping?takeoff:direction,Time.deltaTime);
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
            SmoothTravel(direction,speed);
            var velocity=Time.time<dodgeUntil?dodgeDirection*6.5f:movement;
            if(Jumping)velocity=loadingJump?takeoff*.45f:takeoff;
            else if(Time.time<staggerUntil)velocity=recoil*(5.4f*(staggerUntil-Time.time));
            if(Time.time<attackUntil)velocity=transform.forward*Mathf.Max(0,1-Mathf.Abs(Time.time-attackHitAt+.032f)/.105f)*(heavy?3.35f:1.5f);
            var before=transform.position;
            var contact=motor.Move(LimitDrive(LimitTorchApproach((velocity+Vector3.up*vertical)*Time.deltaTime)));
            if((contact&CollisionFlags.Above)!=0)gravity=Mathf.Min(0,gravity);
            if(Jumping&&!loadingJump&&gravity<0&&motor.isGrounded){Jumping=false;landingUntil=Time.time+.10f;Timed("Land",.10f,.021f);}
            // LimitDrive can start a dialogue in the middle of this movement frame.
            if(!tour||!tour.BlockInput)UpdateTravelGait(before,axes,run);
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
        float cameraDistance=-1,shoulder,clearTime;
        Vector3 previousTarget,previousArm;
        bool hidden;
        static readonly int FadeCamera=Shader.PropertyToID("_HororaFadeCamera");
        public float CameraFade {get;private set;}
        void SetCameraFade(float amount){
            if(amount==0&&CameraFade==0)return;
            CameraFade=amount;
            var eye=view.transform.position;
            Shader.SetGlobalVector(FadeCamera,new Vector4(eye.x,eye.y,eye.z,amount));
        }
        void OnDisable(){
            if(CameraFade>0)Shader.SetGlobalVector(FadeCamera,Vector4.zero);
            CameraFade=0;
        }
        const int PlayerMask=1<<9;
        public void SetPlayerVisible(bool show){
            if(!view)return;
            SetCameraFade(0);
            hidden=!show;
            if(show)view.cullingMask|=PlayerMask;
            else view.cullingMask&=~PlayerMask;
        }
        static float CameraClearance(Vector3 origin,Vector3 arm,float radius){
            if(!Physics.SphereCast(origin,radius,arm.normalized,out var hit,arm.magnitude,1,QueryTriggerInteraction.Ignore))return arm.magnitude;
            return Mathf.Max(0,hit.distance-.035f);
        }
        void FollowCameraArm(Vector3 target,Vector3 arm,float radius,float dt,bool reset){
            bool overlap=Physics.CheckSphere(target,radius,1,QueryTriggerInteraction.Ignore);
            float limit=overlap?0:CameraClearance(target,arm,radius);
            if(reset||overlap){
                cameraDistance=limit;clearTime=0;
            }else if(dt>0){
                // Start retracting before the camera sweeps across a shelf edge.
                // A predicted pivot inside a wall is not a reachable player position.
                var move=Vector3.ClampMagnitude((target-previousTarget)/dt,3);
                var swing=Vector3.ClampMagnitude((arm-previousArm)/dt,5);
                float pullSpeed=0,returnLimit=limit;
                if(move.sqrMagnitude+swing.sqrMagnitude>.0001f){
                    for(int i=1;i<=6;i++){
                        float time=i*.04f;
                        var origin=target+move*time;
                        if(Physics.CheckSphere(origin,radius,1,QueryTriggerInteraction.Ignore))break;
                        var predicted=(arm+swing*time).normalized*arm.magnitude;
                        float space=CameraClearance(origin,predicted,radius);
                        pullSpeed=Mathf.Max(pullSpeed,(cameraDistance-space)/Mathf.Max(dt,time));
                        returnLimit=Mathf.Min(returnLimit,space+2*time);
                    }
                }
                // Always respect the current collision, even on a fast mouse turn.
                if(pullSpeed>0||limit<cameraDistance){
                    cameraDistance=Mathf.Min(limit,cameraDistance-pullSpeed*dt);
                    clearTime=0;
                }else if(returnLimit>cameraDistance){
                    clearTime+=dt;
                    if(clearTime>.08f){
                        float speed=Mathf.Min(2.4f,(returnLimit-cameraDistance)*6);
                        cameraDistance=Mathf.MoveTowards(cameraDistance,returnLimit,speed*dt);
                    }
                }
            }
            cameraDistance=Mathf.Max(0,cameraDistance);
            previousTarget=target;previousArm=arm;
        }
        // A wall behind the player can leave less space than the head radius.
        // Keep a little shoulder in frame, then lift above the crown in tight corners.
        static Vector3 ClearHead(Vector3 target,Vector3 eye,Vector3 right,float radius){
            var offset=eye-target;
            float lateral=new Vector2(offset.x,offset.z).magnitude;
            if(lateral>=.70f)return eye;
            float slide=.34f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.14f,lateral));
            eye+=right*CameraClearance(eye,right*slide,radius);
            offset=eye-target;
            lateral=new Vector2(offset.x,offset.z).magnitude;
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.21f,lateral));
            float rise=(.48f-Mathf.Min(offset.y,0))*lift-Mathf.Max(offset.y,0);
            if(rise<=0)return eye;
            var raised=eye+Vector3.up*CameraClearance(eye,Vector3.up*rise,radius);
            if((raised-target).sqrMagnitude>=.39f*.39f)return raised;
            // A lintel or shelf can obstruct the vertical slide at the wall.
            var above=target+Vector3.up*CameraClearance(target,Vector3.up*.51f,radius);
            return (above-target).sqrMagnitude>(raised-target).sqrMagnitude?above:raised;
        }
        public void PlaceCamera(float dt){
            var target=transform.position+Vector3.up*(1.42f-.35f*Mathf.SmoothStep(0,1,crouchBlend));
            var aim=Quaternion.Euler(pitch,yaw,0);
            float tan=Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float radius=Mathf.Max(.16f,.035f+view.nearClipPlane*Mathf.Sqrt(1+tan*tan*(1+view.aspect*view.aspect)));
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
            // Keep the center ray in the aisle. Swapping shoulders moves the
            // flashlight almost a metre sideways even with no change in aim.
            bool reset=cameraDistance<0||dt>=.5f;
            float side=CameraClearance(target,aim*Vector3.right,radius);
            float room=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.85f,side));
            float desired=Mathf.Lerp(.45f*room,.477f,focus);
            shoulder=reset?desired:Mathf.MoveTowards(shoulder,desired,1.5f*dt);
            float shake=shakeUntil>Time.time?Mathf.Sin(Time.time*115)*(shakeUntil-Time.time)*.21f:0;
            var delta=aim*new Vector3(shoulder,.15f+shake,-boom);
            FollowCameraArm(target,delta,radius,dt,reset);
            var pos=ClearHead(target,target+delta.normalized*cameraDistance,aim*Vector3.right,radius);
            view.transform.SetPositionAndRotation(pos,aim);
            if(tour&&flashlight)flashlight.transform.SetPositionAndRotation(pos,aim);
            if(hidden)SetPlayerVisible(true);
            // Use arm compression before the safety slide so lifting the camera
            // above the head doesn't suddenly bring the hair back to full opacity.
            float depth=boom*cameraDistance/delta.magnitude;
            float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Lerp(1.26f,.94f,focus),.36f,depth));
            SetCameraFade(.86f*fade);
        }
        public static void ConfigureHospitalBeam(Light beam){
            beam.spotAngle=49;beam.innerSpotAngle=19;beam.intensity=10.5f;
            beam.shadowNearPlane=.055f;
            // URP's normal offset can push the back of thin fabric and locker doors
            // through their front surface. Use depth bias only on this light.
            beam.GetUniversalAdditionalLightData().usePipelineSettings=false;
            beam.shadowBias=.1f;beam.shadowNormalBias=0;
        }
        void LateUpdate(){
            if(tour&&!tour.InFlashback)SupportTorch();
            if(!view||tour&&(tour.InSequence||tour.opening&&tour.opening.Active))return;
            if(tour)PoseEquipment();
            PlaceCamera(Time.deltaTime);
            if(tour){
                if(TorchEquipped&&leftPalm)AimHospitalTorch();
                return;
            }
            if(torchLens&&torchAim){
                var beam=(torchAim.position-torchLens.position).normalized;
                var aimPoint=view.transform.position+view.transform.forward*12;
                var desiredBeam=(aimPoint-torchLens.position).normalized;
                if(CameraFade>.5f){
                    flashlight.transform.SetPositionAndRotation(view.transform.position,view.transform.rotation);
                    return;
                }
                // Keep the emission at the actual glass and limit steering away from the modeled barrel.
                beam=Vector3.RotateTowards(beam,desiredBeam,48*Mathf.Deg2Rad,0);
                flashlight.transform.SetPositionAndRotation(torchLens.position,Quaternion.LookRotation(beam));
            }else flashlight.transform.SetPositionAndRotation(view.transform.position+view.transform.right*.12f,view.transform.rotation);
        }
    }
}

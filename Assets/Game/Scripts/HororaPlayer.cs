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
        public float hp=100;
        public bool lightOn=true;
        CharacterController motor;
        float gravity, attackUntil, attackHitAt;
        bool hitPending,heavy;
        StrikeAudio strikes;
        void OnEnable(){
            footfalls.Prepare(gameObject,"Horora",false);
            strikes??=new StrikeAudio();
            if(hitPending)strikes.Begin(Tool,heavy);
        }
        Vector3 movement, movementSmooth;
        const float maxTravelYaw=30f;
        float travelYaw,turnSpeed,lensBlend;
        internal float TravelYaw=>travelYaw;
        internal float LateralBlend {get;private set;}
        internal float GlanceYaw=>Mathf.SmoothStep(-16f,16f,.5f+.5f*(LateralBlend+travelYaw/maxTravelYaw));
        string locomotion;
        public bool Busy => ultimate || Time.time<attackUntil || Time.time<staggerUntil || Jumping || Time.time<landingUntil;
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
        public void Teleport(Vector3 p){ResetCombo();LateralBlend=0;cameraDistance=-1;SetPlayerVisible(true);motor.enabled=false;Stance(false);TurningBack=waitForRelease=false;crouchBlend=0;transform.position=p;motor.enabled=true;gravity=0;movement=movementSmooth=Vector3.zero;yaw=travelYaw=turnSpeed=lensBlend=0;pitch=5;Jumping=hitPending=false;landingUntil=attackUntil=0;transform.rotation=Quaternion.identity;Animate("Idle",.04f);}
        Quaternion MovementFacing(Vector3 direction){
            // Lateral strides turn the legs in FootContact. Keep the torch and view facing forward.
            var facing=Quaternion.Euler(0,yaw,0);
            return Vector3.Dot(direction,facing*Vector3.forward)<=.001f ? facing : Quaternion.LookRotation(direction);
        }
        internal void TurnInPlace(){
            FaceTravel(Vector3.zero,Time.deltaTime);
            PlaceCamera(Time.deltaTime);
        }
        void FaceTravel(Vector3 direction,float dt){
            if(TurningBack){travelYaw=turnSpeed=lensBlend=0;return;}
            bool moving=direction.sqrMagnitude>.01f;
            var facing=moving?MovementFacing(direction):Quaternion.Euler(0,yaw,0);
            float offset=Mathf.DeltaAngle(yaw,facing.eulerAngles.y);
            bool turningSideways=Mathf.Abs(offset)>.01f;
            if(tour&&(turningSideways||travelYaw!=0||lensBlend>0)){
                // Keep the torch arm steady when a reversal crosses zero yaw.
                lensBlend=Mathf.MoveTowards(lensBlend,turningSideways?1:0,dt*4);
                // Keep full diagonal movement while limiting how far the body turns.
                offset=Mathf.Clamp(offset,-maxTravelYaw,maxTravelYaw);
                travelYaw=Mathf.SmoothDamp(travelYaw,offset,ref turnSpeed,.095f,540f,dt);
                if(Mathf.Abs(travelYaw-offset)<.05f){
                    travelYaw=Mathf.Abs(offset)<.01f?0:offset;
                    turnSpeed=0;
                }
                transform.rotation=Quaternion.Euler(0,yaw+travelYaw,0);
            }else if(moving||Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,yaw))>35){
                transform.rotation=Quaternion.Slerp(transform.rotation,facing,dt*(moving?14:4));
            }
        }
        public void Jump(Vector3 input,bool sprint){
            if(Crouched||TurningBack||!motor.isGrounded||Busy)return;
            takeoff=Vector3.ClampMagnitude(input,1)*1.21f*(sprint?runSpeed:walkSpeed);
            movement=takeoff;movementSmooth=Vector3.zero;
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
            LateralBlend=0;
            turnSpeed=0;
            if(tour&&tour.InFlashback)travelYaw=lensBlend=0;
            if(locomotion is "Walk" or "Run" or "Sneak")
                Animate(Crouched?"Crouch":"Idle",Time.timeScale==0?0:.08f);
        }
        public void UpdateGait(float actualSpeed,bool run,bool backwards=false){
            if((Busy&&!MobileUltimate)||!animationPlayer)return;
            string clip=Crouched?(actualSpeed>.1f?"Sneak":"Crouch"):actualSpeed>.12f?(run&&actualSpeed>1.5f?"Run":"Walk"):"Idle";
            var state=animationPlayer[clip];
            if(state==null)return;
            if(locomotion!=clip||!animationPlayer.IsPlaying(clip))Animate(clip);
            state.speed=clip is "Idle" or "Crouch"?1:Mathf.Clamp(actualSpeed/(clip=="Run"?2.75f:clip=="Sneak"?.70f:1.125f),.35f,1.65f);
            if(backwards && (clip is "Walk" or "Run" or "Sneak"))state.speed=-state.speed;
        }
        Vector2 ResolveTravel(bool left,bool right,float forward){
            if(forward==0&&((Busy&&!MobileUltimate)||TurningBack||waitForRelease))return Vector2.zero;
            return new Vector2((right?1:0)-(left?1:0),forward);
        }
        Vector2 ReadTravelInput(Mouse m){
            if(m!=null){
                var look=m.delta.ReadValue()*tour.Sensitivity;
                yaw+=look.x*.12f;
                pitch=Mathf.Clamp(pitch-look.y*.10f,-25,55);
            }
            int Axis(Key plus,Key minus)=>(tour.Held(plus)?1:0)-(tour.Held(minus)?1:0);
            return ResolveTravel(tour.Held(Key.A),tour.Held(Key.D),Axis(Key.W,Key.S));
        }
        Vector3 TravelDirection(Vector2 axes)=>Quaternion.Euler(0,yaw,0)*new Vector3(axes.x,0,axes.y).normalized;
        void SmoothTravel(Vector3 direction,float speed){
            movement=Vector3.SmoothDamp(movement,direction*speed,ref movementSmooth,direction.sqrMagnitude>.01f?.13f:.1f);
        }
        float UpdateTravelGait(Vector3 before,Vector2 axes,bool run){
            var travel=Vector3.ProjectOnPlane(transform.position-before,Vector3.up);
            float actualSpeed=travel.magnitude/Mathf.Max(.001f,Time.deltaTime);
            // Match the feet to the smoothed motion, including coasting after S is released.
            bool backwards=(axes.y<0||axes==Vector2.zero)&&Vector3.Dot(travel,Quaternion.Euler(0,yaw,0)*Vector3.forward)<-.05f*Time.deltaTime;
            float target=axes.y==0&&!Busy&&actualSpeed>.12f?axes.x:0;
            if(CutterStride&&actualSpeed>.12f){
                var local=transform.InverseTransformDirection(backwards?-travel:travel);
                target=Mathf.Clamp(Mathf.Atan2(local.x,Mathf.Abs(local.z))*Mathf.Rad2Deg/88f,-1,1);
            }
            LateralBlend=Mathf.MoveTowards(LateralBlend,target,Time.deltaTime*8);
            UpdateGait(actualSpeed,run,backwards);
            return actualSpeed;
        }
        // Packing runs inside a sequence, so only free movement is enabled here.
        internal float MoveInRoom(){
            bool run=tour.Held(Key.LeftShift);
            var axes=ReadTravelInput(Mouse.current);
            var direction=TravelDirection(axes);
            FaceTravel(direction,Time.deltaTime);
            SmoothTravel(direction,run?runSpeed:walkSpeed);
            var before=transform.position;
            motor.Move((movement+Vector3.down*2)*Time.deltaTime);
            PlaceCamera(Time.deltaTime);
            return UpdateTravelGait(before,axes,run);
        }
        void Update(){
            if(!tour||tour.BlockInput)return;
            if(HeldByMonster())return;
            if(ultimate&&!Bar)return;
            var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
            bool input=tour.ReadControls;
            if(TurningBack){FaceEntrance();input=false;}
            if(input)SetCrouch(tour.Held(Key.LeftCtrl));
            bool run=input&&!Crouched&&tour.Held(Key.LeftShift);
            var axes=input?ReadTravelInput(m):Vector2.zero;
            if(input&&waitForRelease){
                if(axes.sqrMagnitude==0)waitForRelease=false;
                else axes=Vector2.zero;
            }
            crouchBlend=Mathf.MoveTowards(crouchBlend,Crouched?1:0,Time.deltaTime*5);
            var direction=TravelDirection(axes);
            if(input&&tour.Down(Key.Space))Jump(direction,run);
            if(!Busy||Jumping)FaceTravel(Jumping?takeoff:direction,Time.deltaTime);
            UpdateCombo(k,input);
            bool slowUltimate=false;
#if !HORORA_DEMO
            if(input&&!ultimate&&tour.Down(Key.R)&&BeginUltimate()&&!Bar)return;
            if(MobileUltimate){
                transform.rotation=Quaternion.Euler(0,yaw,0);
                // Remove last frame's windup before FootContact samples the walking pose.
                if(UsingCutters)visual.localRotation=visualRest;
                if(chargingCutter)UpdateCutterCharge(!input||tour.Held(Key.R));
                slowUltimate=Tool==1||chargingCutter;
                if(slowUltimate)run=false;
            }
#endif
            if(input&&m.leftButton.wasPressedThisFrame) Attack(false);
            if(input&&tour.Down(Key.Q)) Attack(true);
            if(hitPending){
                strikes.Swing(tour.cues,attackHitAt-Time.time);
                if(Time.time>=attackHitAt){
                    hitPending=false;
                    impactDue=true;
                    shakeUntil=Time.time+(heavy?.14f:.06f);
                }
            }
            float speed=Busy&&!MobileUltimate?.35f:Crouched?.70f:(run?runSpeed:walkSpeed);
            if(slowUltimate)speed=walkSpeed*.5f;
            if(Jumping&&loadingJump&&Time.time>=launchAt){
                loadingJump=false;gravity=5.05f;
                Timed(takeoff.sqrMagnitude>.01f?"Leap":"Jump",.455f,.025f);
            }
            if(motor.isGrounded && gravity<0)gravity=-2;
            float accel=Jumping&&!loadingJump?-22.2f:Physics.gravity.y;
            float vertical=gravity+.5f*accel*Time.deltaTime;
            gravity+=accel*Time.deltaTime;
            SmoothTravel(direction,speed);
            // Don't carry sprint momentum into the first frames of a spin or charge.
            if(slowUltimate)movement=Vector3.ClampMagnitude(movement,speed);
            var velocity=movement;
            if(Jumping)velocity=loadingJump?takeoff*.45f:takeoff;
            else if(Time.time<staggerUntil)velocity=recoil*(5.4f*(staggerUntil-Time.time));
            if(Time.time<attackUntil)velocity=transform.forward*Mathf.Max(0,1-Mathf.Abs(Time.time-attackHitAt+.032f)/.105f)*(heavy?3.35f:1.5f);
            var before=transform.position;
            var travel=shoveTime>0?ShoveStep(Time.deltaTime):(velocity+Vector3.up*vertical)*Time.deltaTime;
            var contact=motor.Move(LimitDrive(LimitTorchApproach(travel)));
            if((contact&CollisionFlags.Above)!=0)gravity=Mathf.Min(0,gravity);
            if(Jumping&&!loadingJump&&gravity<0&&motor.isGrounded){
                Jumping=false;landingUntil=Time.time+.10f;Timed("Land",.10f,.021f);
                if(!tour.InBedroom)footfalls.Play(.41f,.88f);
            }
            // LimitDrive can start a dialogue in the middle of this movement frame.
            if(!tour.BlockInput)UpdateTravelGait(before,axes,run);
            flashlight.enabled=lightOn&&!tour.BlockInput;
        }
        public void Attack(bool strong)=>QueueStrike();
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
            footfalls.Stop();
#if !HORORA_DEMO
            ReleaseUltimate();
#endif
            ReleaseStrikeFX();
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
#if !HORORA_DEMO
            if(ultimate)FrameUltimate(ref delta,ref aim);
#endif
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
            if(!tour||tour.ViewingBoard)return;
            PlayerSteps();
#if !HORORA_DEMO
            if(ultimate){
                if(!view||tour.InSequence||tour.opening&&tour.opening.Active||hp<=0)EndUltimate();
                else {PoseUltimate();return;}
            }
#endif
            if(!tour.InFlashback&&!tour.InWardenThrow&&!tour.HoldingMobile)SupportTorch();
            if(tour.LookingForFigure){
                PoseEquipment();
                if(TorchEquipped&&leftPalm)AimHospitalTorch();
                return;
            }
            if(!view||tour.InSequence||tour.opening&&tour.opening.Active)return;
            PoseEquipment();
            PlaceCamera(Time.deltaTime);
            if(TorchEquipped&&leftPalm)AimHospitalTorch();
        }
    }
}

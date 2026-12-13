using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public interface IStrikeTarget {
        void Hit(int damage,Vector3 point);
    }

    public partial class HororaPlayer {
        public Texture2D toolbelt;
        public Renderer[] torchParts;
        public Transform leftShoulder,leftElbow,leftPalm,leftIndex,leftLittle;
        public Transform[] leftFingers;
        public bool TorchEquipped {get;private set;}=true;
        public Transform crowbar, cutters, rightPalm, knuckle, pinky, ankle;
        public Transform[] gripJoints;
        public Quaternion[] closedGrip;
        public TrailRenderer streak;
        public SpriteRenderer flash;
        public int Tool {get;private set;}
        public int Combo {get;private set;}
        public int Impacts {get;private set;}
        bool buffered,impactDue;
        float started,burstTime=-10;
        float staggerUntil;
        Vector3 recoil;

        public void WardImpact(Vector3 source,AudioClip impact){
            if(!tour||tour.BlockInput||Time.time<staggerUntil)return;
            WardDamage(impact);
            WardRecoil(source);
        }
        internal void WardDamage(AudioClip impact){
            // The hospital has no death transition. Keep its last pulse alive.
            hp=Mathf.Max(1f,hp-15f);
            tour.cues.PlayOneShot(impact,.65f);
        }
        internal void WardRecoil(Vector3 source){
            ResetCombo();
            hitPending=false;attackUntil=0;
            recoil=Vector3.ProjectOnPlane(transform.position-source,Vector3.up).normalized;
            staggerUntil=Time.time+.38f;
            shakeUntil=Time.time+.21f;
            if(!Jumping)Timed("Hit",.38f,.035f);
        }
        bool Bar=>Tool!=0;
        bool Kicking=>!Bar&&Combo==2;
        static readonly string[] arcs={"ArcIn","ArcOut","ArcDown"};
        public void Equip(int slot){
            if(Busy||TurningBack||!tour||tour.BlockInput||slot<0||slot>2)return;
            ToggleEquipment(slot);
        }
        internal void ToggleEquipment(int slot){
            if(slot==0){
                TorchEquipped=!TorchEquipped;
                foreach(var part in torchParts)part.enabled=TorchEquipped;
                lightOn=TorchEquipped;flashlight.enabled=lightOn;
                return;
            }
            Tool=slot==Tool?0:slot;
            ShowEquipment(true);
        }
        public void ShowEquipment(bool show){
            if(crowbar)crowbar.gameObject.SetActive(show&&Tool==1);
            if(cutters)cutters.gameObject.SetActive(show&&Tool==2);
        }
        internal void Timed(string clip,float seconds,float fade){
            var a=animationPlayer?[clip];
            if(a!=null){
                a.wrapMode=WrapMode.ClampForever;a.time=0;a.speed=a.length/seconds;
                Animate(clip,fade);
            }
        }
        void ResetCombo(){
            staggerUntil=0;
            buffered=impactDue=false;Combo=0;
            if(streak){streak.emitting=false;streak.Clear();}
            if(flash)flash.enabled=false;
            burstTime=-10;
            ShowEquipment(true);
        }
        void QueueStrike(){
            if(tour.BlockInput||Crouched||TurningBack||Jumping||Time.time<landingUntil||Time.time<dodgeUntil)return;
            if(Combo>0){
                if(Combo<(Bar?3:2)&&Time.time>=started+.075f&&Time.time<attackUntil)buffered=true;
                return;
            }
            if(!Busy&&motor.isGrounded)BeginStrike(1);
        }
        void BeginStrike(int index){
            Combo=index;buffered=false;started=Time.time;
            heavy=Kicking||Bar&&index==3;
            float length=Bar?(index==3?.74f:index==2?.55f:.52f):Kicking?.75f:.51f;
            attackUntil=started+length;
            attackHitAt=started+length*(heavy?.49f:Bar?.42f:.3833f);
            strikes.Begin(Tool,heavy);
            hitPending=true;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            Timed(Bar?arcs[index-1]:Kicking?"FlyKick":"Punch",length,.055f);
            ShowEquipment(true);
            if(streak){streak.emitting=false;streak.Clear();}
        }
        void UpdateCombo(Keyboard k,bool input){
            if(Combo!=0&&!hitPending){
                if(buffered&&Time.time>=attackHitAt+.145f)BeginStrike(Combo+1);
                else if(Time.time>=attackUntil){Combo=0;ShowEquipment(true);}
            }
            if(!input)return;
            if(tour.Down(Key.Digit1))Equip(0);
            if(tour.Down(Key.Digit2))Equip(1);
            if(tour.Down(Key.Digit3))Equip(2);
        }
        // Reserve room for the raised hand, not a wider full-body collider.
        // A cast from the body also works just after a turn into a wall.
        public Vector3 LimitTorchApproach(Vector3 step){
            if(!tour||!TorchEquipped||!torchLens||tour.InSequence)return step;
            Vector3 travel=new Vector3(step.x,0,step.z);
            if(travel.sqrMagnitude<1e-9f)return step;
            var start=transform.position+Vector3.up*(Crouched?.55f:.72f);
            var top=transform.position+Vector3.up*(Crouched?1.04f:1.45f);
            var extent=transform.forward*.39f-transform.right*.21f;
            var path=extent+travel;
            if(Physics.CapsuleCast(start,top,.106f,path.normalized,out var h,path.magnitude,1,QueryTriggerInteraction.Ignore)){
                var normal=Vector3.ProjectOnPlane(h.normal,Vector3.up).normalized;
                float closing=-Vector3.Dot(travel,normal);
                if(closing>0){
                    float overlap=Vector3.Dot(path.normalized*h.distance-path,normal)+.008f;
                    step+=normal*Mathf.Clamp(overlap,0,closing);
                }
            }
            return step;
        }
        Quaternion leftWristRest,leftElbowRest;
        bool readLeftBindPose;
        internal void AlignLeftWrist(){
            if(!readLeftBindPose){
                readLeftBindPose=true;
                if(!visual)return;
                foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(!skin.sharedMesh)continue;
                    var bones=skin.bones;
                    int a=System.Array.IndexOf(bones,leftShoulder),e=System.Array.IndexOf(bones,leftElbow),h=System.Array.IndexOf(bones,leftPalm);
                    if(a<0||e<0||h<0)continue;
                    var bind=skin.sharedMesh.bindposes;
                    leftWristRest=(bind[e]*bind[h].inverse).rotation;
                    leftElbowRest=(bind[a]*bind[e].inverse).rotation;
                    break;
                }
            }
            if(leftWristRest.Equals(default(Quaternion)))return;
            // Roll the arm around its existing joint axes. Keep the hand pose
            // and grip fixed while removing the twist from the wrist skin.
            var hand=leftPalm.rotation;
            var fore=hand*Quaternion.Inverse(leftWristRest);
            fore=Quaternion.FromToRotation(fore*leftPalm.localPosition,leftPalm.position-leftElbow.position)*fore;
            var upper=fore*Quaternion.Inverse(leftElbowRest);
            upper=Quaternion.FromToRotation(upper*leftElbow.localPosition,leftElbow.position-leftShoulder.position)*upper;
            leftShoulder.rotation=Quaternion.RotateTowards(leftShoulder.rotation,upper,50);
            leftElbow.rotation=fore;
            leftPalm.rotation=hand;
        }
        internal void SupportTorch(){
            if(!TorchEquipped||!leftPalm)return;
            // Bend at the elbow first. Keep the barrel across the curled fingers.
            Vector3 up=transform.up;
            var shoulder=leftShoulder.position;
            var arm=leftElbow.position-shoulder;
            var origin=transform.position+up*(shoulder.y-transform.position.y);
            var probe=transform.forward*.43f-transform.right*.23f;
            if(Physics.SphereCast(origin,.095f,probe.normalized,out var hit,probe.magnitude,1,QueryTriggerInteraction.Ignore)){
                float tuck=1-Mathf.InverseLerp(.10f,probe.magnitude,hit.distance);
                var folded=-up-transform.forward*.28f+transform.right*.12f;
                leftShoulder.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(arm,folded),tuck)*leftShoulder.rotation;
            }
            Vector3 forearm=leftPalm.position-leftElbow.position;
            Vector3 lifted=Vector3.RotateTowards(up,forearm.normalized,17*Mathf.Deg2Rad,0);
            leftElbow.rotation=Quaternion.FromToRotation(forearm,lifted)*leftElbow.rotation;
            Vector3 axis=(leftIndex.position+leftLittle.position)*.5f-leftPalm.position;
            Vector3 barrel=torchAim.position-torchLens.position;
            Vector3 straight=Vector3.RotateTowards(lifted,up,9*Mathf.Deg2Rad,0);
            leftPalm.rotation=Quaternion.LookRotation(straight,transform.forward)
                *Quaternion.Inverse(Quaternion.LookRotation(axis,barrel))*leftPalm.rotation;
            AlignLeftWrist();
        }
        // WardTorch's rear cap sits 181 mm behind the glass (HaewolBuilder).
        // Check it after aiming, including the backswing of the run.
        bool ClearTorchFromHair(){
            var forward=transform.forward;
            var left=-transform.right;
            var barrel=(torchAim.position-torchLens.position).normalized;
            var cap=torchLens.position-.181f*barrel-leftShoulder.position;
            float depth=Vector3.Dot(cap,forward);
            float push=Mathf.Max(0,.113f-depth);
            float outwards=Mathf.Max(0,.04f-Vector3.Dot(cap,left))*Mathf.InverseLerp(.18f,.11f,depth);
            if(push+outwards<=0)return false;

            // Distribute the horizontal correction and keep the original bone
            // lengths. Restore each child's world rotation to preserve the aim.
            var up=transform.up;
            Vector3 Shift(Transform joint,Transform end,Vector3 offset){
                var link=end.position-joint.position;
                float height=Vector3.Dot(link,up);
                var flat=link-up*height;
                var target=Vector3.ClampMagnitude(flat+offset,Mathf.Max(flat.magnitude,.91f*link.magnitude));
                var lift=Mathf.Sqrt(Mathf.Max(0,link.sqrMagnitude-target.sqrMagnitude));
                var rotation=end.rotation;
                joint.rotation=Quaternion.FromToRotation(link,target+up*(Mathf.Sign(height)*lift))*joint.rotation;
                end.rotation=rotation;
                return target-flat;
            }
            var delta=forward*push+left*outwards;
            var moved=Shift(leftShoulder,leftElbow,delta-Vector3.ClampMagnitude(delta*.37f,.11f));
            Shift(leftElbow,leftPalm,delta-moved);
            return true;
        }
        internal void AimHospitalTorch(){
            // Move the source to the lens on a diagonal, keeping the camera heading.
            float turn=Mathf.SmoothStep(0,1,lensBlend);
            var cam=view.transform;
            var aim=cam.rotation;
            var direction=aim*Vector3.forward;
            var goal=Vector3.Lerp(cam.position,leftElbow.position,turn)+direction*6f;
            void AimJoint(Transform joint){
                var pivot=joint.position;
                var target=goal-pivot;
                var barrel=(torchAim.position-torchLens.position).normalized;
                var perpendicular=Vector3.ProjectOnPlane(torchLens.position-pivot,barrel);
                var point=perpendicular+barrel*Mathf.Sqrt(target.sqrMagnitude-perpendicular.sqrMagnitude);
                var converge=Quaternion.FromToRotation(point,target);
                joint.rotation=Quaternion.Slerp(converge,Quaternion.FromToRotation(barrel,direction),turn)*joint.rotation;
            }
            bool aiming=!Busy||Jumping;
            if(aiming)AimJoint(leftElbow);
            // After moving the grip, recover convergence on the same camera point.
            if(ClearTorchFromHair()&&aiming&&turn<1)AimJoint(leftPalm);
            if(turn==0)return;
            var origin=Vector3.Lerp(cam.position,torchLens.position,turn);
            // Keep the emitting point on the player's side of a nearby wall.
            var center=transform.position+Vector3.up*(1.42f-.35f*Mathf.SmoothStep(0,1,crouchBlend));
            var path=origin-center;
            if(Physics.SphereCast(center,.045f,path.normalized,out var hit,path.magnitude,1,QueryTriggerInteraction.Ignore))
                origin=center+path.normalized*Mathf.Max(0,hit.distance-.01f);
            flashlight.transform.SetPositionAndRotation(origin,aim);
        }
        internal Vector3 FitToolToHand(){
            Vector3 grip=(knuckle.position+pinky.position)*.5f;
            if(Bar){
                for(int i=0;i<gripJoints.Length;i++)gripJoints[i].localRotation=closedGrip[i];
                // Keep the wrist in the authored pose. Only the prop follows the finger axis.
                var axis=(knuckle.position-pinky.position).normalized;
                var palmDir=(grip-rightPalm.position).normalized;
                // The shaft sits in the curl, between the proximal and middle joints.
                Vector3 jointCenter=(gripJoints[3].position+gripJoints[5].position)*.5f;
                grip=Vector3.Lerp(grip,jointCenter,.65f)-palmDir*.012f;
                var rot=Quaternion.LookRotation(-palmDir,axis);
                var item=Tool==1?crowbar:cutters;
                item.SetPositionAndRotation(grip-rot*new Vector3(Tool==1?.029f:.057f,Tool==1?.113f:.098f,Tool==1?.004f:0),rot);
            }
            return grip;
        }
        void PoseEquipment(){
            if(!crowbar)return;
            if(!TorchEquipped){
                var down=transform.TransformDirection(new Vector3(-.26f,-1,.09f));
                leftShoulder.rotation=Quaternion.FromToRotation(leftElbow.position-leftShoulder.position,down)*leftShoulder.rotation;
                var wrist=leftPalm;
                leftElbow.rotation=Quaternion.FromToRotation(wrist.position-leftElbow.position,down+transform.forward*.27f)*leftElbow.rotation;
                var along=(wrist.position-leftElbow.position).normalized;
                var axis=(leftIndex.position+leftLittle.position)*.5f-wrist.position;
                var fingers=leftIndex.position-leftLittle.position;
                var across=Vector3.ProjectOnPlane(transform.forward,along).normalized;
                wrist.rotation=Quaternion.LookRotation(along,across)*Quaternion.Inverse(Quaternion.LookRotation(axis,fingers))*wrist.rotation;
                for(int i=0;i<8;i++){
                    var joint=leftFingers[i];
                    joint.localRotation=Quaternion.Slerp(Quaternion.identity,joint.localRotation,.19f+.044f*(i/2));
                }
            }
            Vector3 grip=FitToolToHand();
            Vector3 point=Tool==2?cutters.TransformPoint(0,.514f,0):Bar?crowbar.TransformPoint(.014f,.649f,0):Kicking?ankle.position+transform.forward*.105f:grip;
            streak.transform.position=point;
            streak.emitting=Combo!=0&&Bar&&Time.time>attackHitAt-.113f&&Time.time<attackHitAt+.115f;
            if(impactDue){
                impactDue=false;Impacts++;
                var origin=transform.position+Vector3.up*(Bar?1.01f:1.11f);
                int damage=Bar?(Combo==3?55:32):Kicking?38:20;
                float radius=Bar?.45f:.26f;
                // SphereCast skips colliders already inside its initial volume at point-blank range.
                if(Physics.Raycast(origin,transform.forward,out var hit,radius,~(1<<9),QueryTriggerInteraction.Ignore)||
                   Physics.SphereCast(origin,radius,transform.forward,out hit,Bar?1.53f:Kicking?1.18f:.88f,~(1<<9),QueryTriggerInteraction.Ignore)){
                    var target=hit.collider.GetComponentInParent<IStrikeTarget>();
                    target?.Hit(damage,hit.point);
                    strikes.Impact(tour.cues,target!=null);
                    if(hit.rigidbody&&!hit.rigidbody.isKinematic)hit.rigidbody.AddForceAtPosition(transform.forward*(damage*.06f),hit.point,ForceMode.Impulse);
                    point=hit.point-transform.forward*.034f;
                }
                burstTime=Time.time;
                flash.transform.SetPositionAndRotation(point,view.transform.rotation*Quaternion.Euler(0,0,Impacts*137.51f));
                flash.enabled=true;
            }
            float u=(Time.time-burstTime)/.175f;
            if(u>=1)flash.enabled=false;
            else{
                float strength=Bar?(Combo==3?1.27f:.84f):heavy?.79f:.52f;
                flash.transform.localScale=Vector3.one*(strength*(.24f+.88f*Mathf.Sqrt(u)));
                var tint=Bar?new Color(1,.73f,.38f):new Color(.62f,.89f,1);
                tint.a=(1-u)*(1-u)*(Bar?1:.74f);
                flash.color=tint;
            }
        }
        [System.NonSerialized] GUIStyle slotKey;
        public void DrawToolbelt(GUIStyle baseStyle,Rect bounds){
            if(!toolbelt)return;
            const int count=3;
            const float width=72,height=76,gap=6,margin=12,iconSize=51;
            float left=bounds.xMax-margin-count*width-(count-1)*gap,top=bounds.yMax-margin-height;
            slotKey??=new GUIStyle{
                font=baseStyle.font,fontSize=13,fontStyle=FontStyle.Bold,
                alignment=TextAnchor.MiddleLeft,normal={textColor=Color.white},hover={textColor=Color.white}
            };
            var previousColor=GUI.color;
            var previousContentColor=GUI.contentColor;
            GUI.contentColor=Color.white;
            for(int i=0;i<count;i++){
                var slot=new Rect(left+i*(width+gap),top,width,height);
                bool current=i==0?TorchEquipped:i==Tool;
                GUI.color=current?new Color(1,.84f,.75f):new Color(.61f,.69f,.76f,.76f);
                GUI.DrawTexture(slot,tour.actionPlate);
                if(tour.HasSlot(i)){
                    GUI.color=i==0&&!lightOn?Color.gray:Color.white;
                    var icon=new Rect(0,0,iconSize,iconSize){center=slot.center};
                    GUI.DrawTextureWithTexCoords(icon,toolbelt,new Rect((float)i/count,0,1f/count,1));
                }
                GUI.color=Color.white;
                GUI.Label(new Rect(slot.x+5,slot.y+2,width-10,18),tour.Binding(Key.Digit1+i),slotKey);
            }
            GUI.color=previousColor;
            GUI.contentColor=previousContentColor;
        }
    }
}

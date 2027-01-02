using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public interface IStrikeTarget {
        void Hit(int damage,Vector3 point,int hitUnits=1);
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
        float started;
        float staggerUntil;
        WardMonster chainAttacker;
        int nextLinkedHit;
        Vector3 recoil;

        public void WardImpact(Vector3 source,AudioClip impact){
            if(Dodging||!tour||tour.BlockMonsters||Time.time<staggerUntil)return;
            WardDamage(impact);
            WardRecoil(source);
        }
        internal void WardDamage(AudioClip impact,float damage=15f,float volume=.65f,bool cameraKick=true){
            if(Dodging)return;
            // Scripted bites, throws and drains own the camera during their sequences.
            if(cameraKick&&damage>0&&hp>0&&(!tour||!tour.InSequence))KickHitCamera(damage);
            hp=Mathf.Max(0,hp-damage);
            if(hp<.001f)hp=0;
            if(impact)tour.cues.PlayOneShot(impact,volume);
        }
        internal bool BileContact(float damage,AudioClip impact,bool firstContact=true){
            if(Dodging||tour.BlockMonsters||tour.Hidden||hp<=0||Time.time<staggerUntil)return false;
            // Do not force recoil or lock movement while the player is trying to sidestep.
            WardDamage(impact,damage,cameraKick:firstContact);
            return true;
        }
        internal void WardRecoil(Vector3 source,float duration=.38f){
            if(Dodging||(ultimate&&hp>0))return;
            ResetCombo();
            hitPending=false;attackUntil=0;
            recoil=Vector3.ProjectOnPlane(transform.position-source,Vector3.up).normalized;
            staggerUntil=Time.time+duration;
            Timed("Hit",duration,InTrackSuit&&Tool==1?Mathf.Min(.115f,duration*.3f):.035f);
        }
        bool Bar=>Tool!=0;
        bool UsingCutters=>Tool==2;
        bool Kicking=>!Bar&&Combo==2;
        const float cutterDurationScale=3f;
        const float crowbarRangeScale=1.15f;
        const int cutterDamageScale=2;
        float ChainDelay=>Bar?.125f*(UsingCutters?cutterDurationScale:1f):.145f;
        static readonly string[] arcs={"ArcIn","ArcOut","ArcDown"};
        public void Equip(int slot){
            if(TurningBack||!tour||tour.BlockInput||slot<0||slot>2)return;
            if(slot!=0&&(Busy||tour.EatingCheese||tour.FightingSpider))return;
            ToggleEquipment(slot);
        }
        // Only the bedroom lets the player pick up and put away the flashlight.
        internal void SetRoomTorch(bool held){
            TorchEquipped=held;
            RelaxLeftHand(!held);
            foreach(var part in torchParts)part.enabled=held;
            flashlight.enabled=lightOn=held;
        }
        internal void ToggleEquipment(int slot){
            if(slot==0){
                if(TorchEquipped){
                    flashlight.enabled=lightOn=!lightOn;
                    if(tour)tour.NeuroTorch(lightOn);
                }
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
            stepDuration=0;
#if !HORORA_DEMO
            EndUltimate();
#endif
            staggerUntil=shoveTime=0;
            bossShove=false;
            chainAttacker=null;
            nextLinkedHit=0;
            buffered=impactDue=false;Combo=0;
            if(streak){streak.emitting=false;streak.Clear();}
            if(flash)flash.enabled=false;
            ClearStrikeFX();
            ShowEquipment(true);
        }
        void QueueStrike(){
            if(tour.BlockInput||tour.EatingCheese||Crouched||TurningBack||Stepping)return;
            if(Combo>0){
                if(Combo<(Tool==1?3:2)&&Time.time>=started+.075f&&Time.time<attackUntil)buffered=true;
                return;
            }
            if(!Busy&&motor.isGrounded)BeginStrike(1);
        }
        void BeginStrike(int index){
            slashCount=0;
            Combo=index;started=Time.time;
            buffered=false;
            heavy=UsingCutters||Kicking||index==3;
            float length=Bar?(index==3?.65f:index==2?.48f:.45f):Kicking?.75f:.51f;
            if(UsingCutters)length*=cutterDurationScale;
            attackUntil=started+length;
            // Both horizontal clips cross the target at 42%, including the heavier pair.
            attackHitAt=started+length*(Kicking||index==3?.49f:Bar?.42f:.3833f);
            strikes.Begin(Tool,heavy);
            hitPending=true;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            Timed(Bar?arcs[index-1]:Kicking?"FlyKick":"Punch",length,InTrackSuit&&Tool==1?.092f:.055f);
            ShowEquipment(true);
            if(streak){streak.emitting=false;streak.Clear();}
        }
        void UpdateCombo(Keyboard k,bool input){
            if(Combo!=0&&!hitPending){
                if(buffered&&Time.time>=attackHitAt+ChainDelay)BeginStrike(Combo+1);
                else if(Time.time>=attackUntil){Combo=0;ShowEquipment(true);}
            }
            if(!input)return;
            if(tour.Down(Key.Digit1)||tour.Down(Key.F))Equip(0);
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
        internal void AlignLeftWrist(bool free=false){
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
            AlignArmRoll(leftShoulder,leftElbow,leftPalm,leftElbowRest,leftWristRest,free);
        }
        // Keep the grip fixed while rolling the forearm. Also used when saving
        // the prefab, where the runtime torch pose hasn't run yet.
        public static void AlignArmRoll(Transform shoulder,Transform elbow,Transform palm,
                                        Quaternion elbowRest,Quaternion wristRest,bool free=false){
            var hand=palm.rotation;
            var fore=hand*Quaternion.Inverse(wristRest);
            fore=Quaternion.FromToRotation(fore*palm.localPosition,palm.position-elbow.position)*fore;
            var upper=fore*Quaternion.Inverse(elbowRest);
            upper=Quaternion.FromToRotation(upper*elbow.localPosition,elbow.position-shoulder.position)*upper;
            shoulder.rotation=free?upper:Quaternion.RotateTowards(shoulder.rotation,upper,50);
            elbow.rotation=fore;
            palm.rotation=hand;
        }
        SkinnedMeshRenderer freeHandSkin;
        int freeHandKey=-1,runHandKey=-1;
        internal void RelaxLeftHand(bool relaxed,float run=0){
            if(!freeHandSkin && relaxed && visual){
                foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    if(!skin.sharedMesh)continue;
                    int key=skin.sharedMesh.GetBlendShapeIndex("RelaxedHand");
                    if(key<0)continue;
                    freeHandSkin=skin;
                    freeHandKey=key;
                    runHandKey=skin.sharedMesh.GetBlendShapeIndex("RunningHand");
                    break;
                }
            }
            if(!freeHandSkin)return;
            float curl=relaxed&&runHandKey>=0?Mathf.Clamp01(run):0;
            freeHandSkin.SetBlendShapeWeight(freeHandKey,relaxed?100*(1-curl):0);
            if(runHandKey>=0)freeHandSkin.SetBlendShapeWeight(runHandKey,100*curl);
        }
        internal void PoseFreeArm(){
            if(!leftPalm)return;
            float runWeight=0;
            // Blend the actual sampled phases. This follows reverse playback,
            // scripted walks and the fade to idle even when travel input stops.
            float upper=-.055f,fore=.295f,lateral=-.19f;
            void Swing(string clip,float lift,float reach,float pump,float curl,float lead=0){
                var state=animationPlayer[clip];
                if(state==null||!state.enabled||state.weight<=0)return;
                // All gaits start on the left foot. The free left arm leads
                // on the right footfall, half a cycle after the baked right arm.
                float phase=state.normalizedTime*(2*Mathf.PI)+Mathf.PI+lead;
                upper+=state.weight*(lift+pump*Mathf.Cos(phase-.17f));
                fore+=state.weight*(reach+curl*Mathf.Cos(phase-.41f));
                if(clip=="Run"){
                    runWeight=state.weight;
                    lateral+=state.weight*(.24f+.20f*Mathf.Cos(phase-.07f));
                }
            }
            if(animationPlayer){
                Swing("Walk",.026f,.055f,.28f,.26f);
                Swing("Run",-.138f,1.105f,.595f,.78f,.24f);
                Swing("Sneak",.07f,.36f,.17f,.21f);
            }
            RelaxLeftHand(true,runWeight);
            var arm=transform.TransformDirection(InLayeredSleeves?-.535f:-.32f,-Mathf.Cos(upper),Mathf.Sin(upper));
            var lower=transform.TransformDirection(lateral-(InLayeredSleeves?.086f:0),-Mathf.Cos(fore),Mathf.Sin(fore)).normalized;
            leftShoulder.rotation=Quaternion.FromToRotation(leftElbow.position-leftShoulder.position,arm)*leftShoulder.rotation;
            leftElbow.rotation=Quaternion.FromToRotation(leftPalm.position-leftElbow.position,lower)*leftElbow.rotation;

            // The empty-hand shape puts the thumb on the lens side. Match
            // the hand frame to the forearm without rolling the sleeve.
            Vector3 axis=(torchAim.position-torchLens.position).normalized;
            Vector3 offset=torchLens.position-leftPalm.position;
            Vector3 front=Vector3.Cross(lower,transform.right).normalized;
            Vector3 outside=Vector3.Cross(lower,front);
            var basis=Quaternion.LookRotation(axis,offset);
            var target=Quaternion.LookRotation(front,.060f*lower+.027f*outside);
            leftPalm.rotation=Quaternion.AngleAxis(-23*runWeight,lower)*target*Quaternion.Inverse(basis)*leftPalm.rotation;
            AlignLeftWrist(true);
        }
        internal float webGrip;
        internal void SupportTorch(){
            if(!TorchEquipped||!leftPalm)return;
            RelaxLeftHand(false);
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
            if(InLayeredSleeves&&webGrip<=0){
                // Open the bend from the shoulder. Leave the forearm and
                // flashlight orientation intact for camera convergence.
                var upper=leftElbow.position-shoulder;
                float fold=Vector3.Angle(upper,lifted);
                float limit=InGhostPunk?110:104;
                if(fold>limit){
                    var rest=leftElbow.rotation;
                    leftShoulder.rotation=Quaternion.AngleAxis(fold-limit,Vector3.Cross(upper,lifted))*leftShoulder.rotation;
                    leftElbow.rotation=rest;
                }
            }
            AlignLeftWrist();
            if(webGrip>0){
                // The web pulls the torch arm down against the hip, clear of the bite.
                var upper=Quaternion.FromToRotation(leftElbow.position-shoulder,-up-transform.right*.28f);
                leftShoulder.rotation=Quaternion.Slerp(Quaternion.identity,upper,webGrip)*leftShoulder.rotation;
                var hinge=Vector3.Cross(up,transform.forward*.76f-transform.right*.65f);
                leftElbow.rotation=Quaternion.AngleAxis(117*webGrip,hinge)*leftElbow.rotation;
            }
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
            // Only pose the arm here. PlaceCamera owns the light's origin and direction
            // so a diagonal stride doesn't shorten the cone between camera and wall.
            float turn=Mathf.SmoothStep(0,1,lensBlend);
            var cam=view.transform;
            var direction=cam.forward;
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
            bool aiming=!Busy||Stepping;
            if(aiming)AimJoint(leftElbow);
            // After moving the grip, recover convergence on the same camera point.
            if(ClearTorchFromHair()&&aiming&&turn<1)AimJoint(leftPalm);
        }
        internal Vector3 FitToolToHand()=>FitToolToHand(Tool);
        internal Vector3 FitToolToHand(int slot){
            // The charged cutter already aligns the grip while sampling ArcDown.
            if(slot!=0&&tour&&!CutterStride){
                bool swing=System.Array.IndexOf(arcs,locomotion)>=0;
                if(InLayeredSleeves&&(swing||MobileUltimate)&&(!tour.InSequence||MobileUltimate))outfit.ClearSwing(slot==1);
                tour.EaseRightWrist(MobileUltimate||swing);
            }
            return PlaceToolAtGrip(slot);
        }
        Vector3 PlaceToolAtGrip(int slot){
            Vector3 grip=(knuckle.position+pinky.position)*.5f;
            if(slot!=0){
                for(int i=0;i<gripJoints.Length;i++)gripJoints[i].localRotation=closedGrip[i];
                // Keep the wrist in the authored pose. Only the prop follows the finger axis.
                var axis=(knuckle.position-pinky.position).normalized;
                var palmDir=(grip-rightPalm.position).normalized;
                // The shaft sits in the curl, between the proximal and middle joints.
                Vector3 jointCenter=(gripJoints[3].position+gripJoints[5].position)*.5f;
                grip=Vector3.Lerp(grip,jointCenter,.65f)-palmDir*.012f;
                var rot=Quaternion.LookRotation(-palmDir,axis);
                var item=slot==1?crowbar:cutters;
                item.SetPositionAndRotation(grip-rot*new Vector3(slot==1?.029f:.057f,slot==1?.113f:.098f,slot==1?.004f:0),rot);
            }
            return grip;
        }
        readonly System.Collections.Generic.HashSet<IStrikeTarget> struckTargets=new();
        readonly System.Collections.Generic.HashSet<Rigidbody> pushedBodies=new();
        readonly System.Collections.Generic.List<BoxCollider> swingPartitions=new(8);
        RaycastHit[] swingHits=new RaycastHit[16];

        int CastSwing(Vector3 origin,float radius,Vector3 forward,float reach){
            while(true){
                int count=Physics.SphereCastNonAlloc(origin,radius,forward,swingHits,reach,~(1<<9),QueryTriggerInteraction.Ignore);
                if(count<swingHits.Length)return count;
                // A full query may omit a target or the partition in front of it.
                swingHits=new RaycastHit[swingHits.Length*2];
            }
        }

        // Props can share the swing. Only solid partitions and door panels cut it short.
        void FindSwingPartitions(int count){
            swingPartitions.Clear();
            for(int i=0;i<count;i++){
                if(swingHits[i].collider is not BoxCollider box)continue;
                var frame=box.transform;
                var parent=frame.parent;
                if(!parent||!parent.TryGetComponent<HospitalDoor>(out _)){
                    var size=box.size;
                    if(size.y<1.15f||Mathf.Min(size.x,size.z)>.28f||frame.name!="Collision")continue;
                }
                swingPartitions.Add(box);
            }
        }

        bool BehindPartition(Collider contact,Vector3 origin,Vector3 destination){
            if(swingPartitions.Count==0)return false;
            var path=destination-origin;
            var ray=new Ray(origin,path);
            float length=path.magnitude;
            foreach(var box in swingPartitions){
                if(box&&box!=contact&&box.Raycast(ray,out _,length))return true;
            }
            return false;
        }

        void ResolveSwing(Vector3 origin,float radius,float reach,int damage,int hitUnits,bool radial=false){
            var forward=transform.forward;
            tour.StrikeBoothGlass(origin,forward,reach+radius,radial);
            int count=CastSwing(origin,radius,forward,reach);
            FindSwingPartitions(count);
            struckTargets.Clear();
            pushedBodies.Clear();
            float nearestBody=float.PositiveInfinity,nearestProp=float.PositiveInfinity;
            Vector3 point=origin,propNormal=-forward;
            bool struckMatron=false;
            for(int i=0;i<count;i++){
                var hit=swingHits[i];
                var collider=hit.collider;
                if(!collider)continue;
                // A wide horizontal spin should not strike the floor or ceiling.
                if(radial&&(collider.bounds.max.y<origin.y-.67f||collider.bounds.min.y>origin.y+.67f))continue;
                var direction=radial?(collider.bounds.center-origin).normalized:forward;
                var contact=hit.point;
                // Initial overlaps have a zero hit point. Recover the front surface at close range.
                if(hit.distance==0){
                    contact=collider.Raycast(new Ray(origin,direction),out var near,radius)
                        ?near.point:collider.ClosestPointOnBounds(origin);
                    if(!radial&&Vector3.Dot(collider.bounds.center-origin,forward)<0)continue;
                }
                var target=collider.GetComponentInParent<IStrikeTarget>();
                if(target is WardMonster immune&&immune.IgnoresStrike)continue;
                var body=hit.rigidbody;
                var destination=target!=null||body?collider.bounds.center:contact;
                if(BehindPartition(collider,origin,destination))continue;
                if(target!=null){
                    if(struckTargets.Add(target)){
                        if(target is not WardMonster ward||ward.CanReceiveStrike)
                            StrikeBurst(contact,-direction,true);
                        target.Hit(damage,contact,hitUnits);
                    }
                    if(target is WardMonster monster&&monster.voice==WardVoice.Matron)struckMatron=true;
                    if(hit.distance<nearestBody){
                        nearestBody=hit.distance;
                        point=contact;
                    }
                }else if(hit.distance<nearestProp){
                    nearestProp=hit.distance;
                    propNormal=hit.distance>0?hit.normal:-direction;
                    if(struckTargets.Count==0)point=contact;
                }
                if(body&&!body.isKinematic&&pushedBodies.Add(body))
                    body.AddForceAtPosition(direction*(damage*.06f),contact,ForceMode.Impulse);
            }
            bool hitBody=struckTargets.Count!=0;
            bool hitProp=nearestProp<float.PositiveInfinity;
            if(!hitBody&&!hitProp)return;
            if(!struckMatron)tour.ReportImpact(point);
            if(hitProp)strikes.Impact(tour.cues,false);
            if(hitBody)strikes.Impact(tour.cues,true);
            if(!hitBody)StrikeBurst(point,propNormal,false);
        }

        void PoseEquipment(){
            if(!crowbar)return;
            if(!TorchEquipped)PoseFreeArm();
            if(tour.EatingCheese){tour.PoseCheese();return;}
            Vector3 grip=FitToolToHand();
            Vector3 point=Tool==2?cutters.TransformPoint(0,.514f,0):Bar?crowbar.TransformPoint(.014f,.649f,0):Kicking?ankle.position+transform.forward*.105f:grip;
            // The lounge sequence owns the original streak and flash renderers.
            if(Combo!=0)DrawSwing(point,grip,Time.time-attackHitAt);
            if(impactDue){
                impactDue=false;Impacts++;
                var origin=transform.position+Vector3.up*(Bar?1.01f:1.11f);
                int hitUnits=UsingCutters?cutterDamageScale:1;
                int damage=Bar?(Combo==3?55:32):Kicking?38:20;
                float radius=UsingCutters?.68f:Bar?.54f*crowbarRangeScale:.26f;
                float reach=UsingCutters?1.72f:Bar?1.62f*crowbarRangeScale:Kicking?1.18f:.88f;
                ResolveSwing(origin,radius,reach,damage*hitUnits,hitUnits);
            }
            DrawStrikeBursts();
        }
        [System.NonSerialized] GUIStyle slotKey,slotCount;
        readonly GUIContent[] beltKeys={new(),new(),new(),new()};
        readonly GUIContent beltCount=new();
        int displayedCheese=int.MinValue;
        static readonly Color beltMint=new Color32(96,242,190,255);
        static void BeltPanel(Rect rect,Color ink,float radius,float border=0){
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,border,radius);
        }
        void DrawBeltKey(Rect slot,GUIContent content,bool available,bool active){
            slotKey.fontSize=14;
            float width=slotKey.CalcSize(content).x;
            // Let rebound keys use the full top edge without spilling into the next slot.
            float room=slot.width-14;
            if(width>room)slotKey.fontSize=Mathf.Max(8,Mathf.FloorToInt(14*room/width));
            var cap=new Rect(slot.x+4,slot.y+4,Mathf.Clamp(Mathf.Ceil(width)+8,19,slot.width-8),19);
            BeltPanel(cap,active?beltMint:available?new Color(.19f,.25f,.29f,.96f):new Color(.12f,.16f,.19f,.7f),4);
            GUI.color=active?new Color(.02f,.12f,.12f):available?Color.white:new Color(.62f,.71f,.75f,.75f);
            GUI.Label(cap,content,slotKey);
            GUI.color=Color.white;
        }
        public void DrawToolbelt(GUIStyle baseStyle,Rect bounds){
            if(tour&&!TurningBack&&(!ultimate||Bar)&&!tour.FlowerGame&&(!tour.BlockInput||tour.InFlashback))
                tour.DrawTorchTip();
            if(!toolbelt||Event.current.type!=EventType.Repaint)return;
            const int tools=3;
            const float size=64,gap=6,margin=12;
            float right=bounds.xMax-margin,top=bounds.yMax-margin-size;
            slotKey??=new GUIStyle{
                font=baseStyle.font,fontSize=14,fontStyle=FontStyle.Bold,clipping=TextClipping.Clip,
                alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white},hover={textColor=Color.white}
            };
            slotCount??=new GUIStyle(slotKey){fontSize=16};
            var previousColor=GUI.color;
            var previousContentColor=GUI.contentColor;
            GUI.color=GUI.contentColor=Color.white;
            int remaining=tour.CheeseCount;
            for(int i=0;i<=tools;i++){
                var slot=new Rect(right-size-(tools-i)*(size+gap),top,size,size);
                bool cheese=i==tools;
                bool available=cheese?remaining>0:tour.HasSlot(i);
                bool active=available&&(cheese?tour.EatingCheese:i==0?TorchEquipped&&(tour.InFlashback||lightOn):i==Tool&&!tour.EatingCheese);

                BeltPanel(slot,active?new Color(.03f,.16f,.16f,.86f):new Color(.025f,.055f,.082f,available?.79f:.52f),7);
                BeltPanel(slot,active?beltMint:new Color(.68f,.80f,.85f,available?.48f:.22f),7,active?1.6f:1);
                if(active)BeltPanel(new Rect(slot.center.x-11,slot.yMax-3,22,3),beltMint,1.5f);

                if(cheese){
                    var icon=tour.CheeseIcon;
                    GUI.color=available?Color.white:new Color(.7f,.76f,.82f,.3f);
                    if(icon)GUI.DrawTexture(new Rect(slot.x+11,slot.y+5,50,50),icon,ScaleMode.ScaleToFit);
                    GUI.color=Color.white;
                    var count=new Rect(slot.xMax-35,slot.yMax-22,31,19);
                    BeltPanel(count,new Color(.02f,.045f,.065f,.93f),4);
                    GUI.color=available?Color.white:new Color(.62f,.71f,.75f,.75f);
                    if(displayedCheese!=remaining){
                        displayedCheese=remaining;
                        beltCount.text=remaining.ToString();
                    }
                    GUI.Label(count,beltCount,slotCount);
                    GUI.color=Color.white;
                }else if(available){
                    GUI.color=i==0&&!lightOn?new Color(.69f,.75f,.79f):Color.white;
                    GUI.DrawTextureWithTexCoords(new Rect(slot.x+8,slot.y+7,50,50),toolbelt,new Rect((float)i/tools,0,1f/tools,1));
                    GUI.color=Color.white;
                }
                var label=tour.Binding(cheese?Key.C:Key.Digit1+i);
                if(beltKeys[i].text!=label)beltKeys[i].text=label;
                DrawBeltKey(slot,beltKeys[i],available,active);
            }
            GUI.color=previousColor;
            GUI.contentColor=previousContentColor;
        }
    }
}

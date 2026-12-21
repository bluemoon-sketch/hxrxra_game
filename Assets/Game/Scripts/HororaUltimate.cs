using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        internal void AlignCutterWrist(float phase){
            // As ArcDown straightens the arm, let the upper arm follow the forearm
            // so the elbow doesn't pinch under the raised cutter.
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.075f,phase));
            float settle=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.59f,.95f,phase));
            float relax=.58f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.46f,phase)));
            float overhead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.16f,phase))
                          *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.43f,phase)));
            AlignRightWrist(relax*lift,lift*settle,Mathf.Lerp(50,118,overhead));
        }
    }

    public partial class HororaPlayer {
        internal bool CutterStride=>MobileUltimate&&UsingCutters;
#if HORORA_DEMO
        bool ultimate=>false;
        bool MobileUltimate=>false;
#else
        // Double tempo for the first six. Preserve the full spin, contact hold and landing.
        const float KickStart=1.86f;
        float UltimateDuration=>Tool==0?KickStart+1.28f:5f;
        static readonly float[] fistBeats={.26f,.525f,.89f,1.20f,1.41f,1.60f,KickStart+.52f};
        static readonly float[] barBeats={.55f,1.16f,1.72f,2.24f,2.72f,3.16f,3.56f,4.43f};
        static readonly float[] cutterBeats={3.81f};
        const float ChargeSeconds=5f, FullChargeHoldSeconds=5f, CutterWindup=3.59f;
        float[] beats;
        bool ultimate,chargingCutter;
        bool MobileUltimate=>ultimate&&Bar;
        int nextBeat;
        float ultimateStart;
        float UltimateTime=>chargingCutter?CutterWindup*Mathf.Clamp01((Time.time-ultimateStart)/ChargeSeconds):Time.time-ultimateStart;
        Vector3 cutterImpact;
        [System.NonSerialized] Transform[] strideJoints;
        [System.NonSerialized] Transform strideHips,strideSpine;
        Pose gaitRoot;
        readonly Quaternion[] stridePose=new Quaternion[6];
        float strideWeight;
        Quaternion visualRest;
        Material ultimateInk;
        Light ultimateLight;
        AudioSource ultimateSound;

        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        bool KickBeat(int i)=>Tool==0&&i is 2 or 6;
        bool StrongBeat(int i)=>KickBeat(i)||i==beats.Length-1;

        bool watcherCombo;
        internal System.Collections.IEnumerator StrikeWatcher(Vector3 target){
            int saved=Tool;
            Tool=0;
            watcherCombo=true;
            try{
                if(!BeginUltimate())yield break;
                // Step through the windup and arrive just before the first punch connects.
                var start=transform.position;
                while(ultimate&&nextBeat==0){
                    transform.position=Vector3.Lerp(start,target,Ease(0,fistBeats[0]-.03f,UltimateTime));
                    yield return null;
                }
                while(ultimate)yield return null;
            }finally{
                EndUltimate();
                watcherCombo=false;
                Tool=saved;
            }
        }

        bool BeginUltimate(){
            if(hp<=0||!animationPlayer)return false;
            if(!watcherCombo&&(Busy||TurningBack||Crouched||tour.EatingCheese||!motor.isGrounded))return false;
            if(!Bar)StopLocomotion();
            ResetCombo();
            travelYaw=lensBlend=0;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            visualRest=visual.localRotation;
            if(!Bar)Animate("Idle",.06f);
            ultimate=true;
            chargingCutter=UsingCutters;
            strideWeight=UsingCutters?1:0;
            ultimateStart=Time.time;
            nextBeat=0;
            beats=Tool==0?fistBeats:Tool==1?barBeats:cutterBeats;
            strikes.Begin(Tool,StrongBeat(0));
            if(!ultimateInk){
                ultimateInk=new Material(Resources.Load<Shader>("HororaUltimate"));
                ultimateLight=new GameObject("Horora • Ultimate").AddComponent<Light>();
                ultimateLight.transform.SetParent(transform,false);
                ultimateLight.type=LightType.Point;
                ultimateLight.shadows=LightShadows.None;
                ultimateSound=ultimateLight.gameObject.AddGameAudio();
                ultimateSound.playOnAwake=false;
                ultimateSound.volume=.38f;
            }
            ultimateLight.color=Tool==0?new Color(.24f,.76f,1):Tool==1?new Color(1,.43f,.11f):new Color(1,.13f,.42f);
            ultimateLight.range=UsingCutters?4.2f:3.3f;
            ultimateSound.clip=Resources.Load<AudioClip>("Foley/"+(Tool==0?"PulseCombo":Tool==1?"SteelCyclone":"RiftGather"));
            ultimateSound.Play();
            return true;
        }

        void UpdateCutterCharge(bool held){
            float elapsed=Time.time-ultimateStart;
            if(held&&elapsed<ChargeSeconds+FullChargeHoldSeconds)return;
            if(elapsed<ChargeSeconds){
                EndUltimate();
                return;
            }
            chargingCutter=false;
            ultimateStart=Time.time-CutterWindup;
            ultimateSound.clip=Resources.Load<AudioClip>("Foley/RiftCharge");
            ultimateSound.time=CutterWindup;
            ultimateSound.Play();
        }

        void EndUltimate(){
            if(!ultimate)return;
            ultimate=chargingCutter=false;
            if(visual)visual.localRotation=visualRest;
            if(ultimateLight)ultimateLight.enabled=false;
            if(ultimateSound)ultimateSound.Stop();
            ClearStrikeFX();
        }
        void ReleaseUltimate(){
            EndUltimate();
            if(ultimateLight)Destroy(ultimateLight.gameObject);
            if(ultimateInk)Destroy(ultimateInk);
        }

        // A script reload can leave an empty array or only part of the old rig.
        // Rebind the whole walking pose together before sampling either weapon.
        bool EnsureStrideRig(){
            if(strideHips&&strideSpine&&strideJoints?.Length==stridePose.Length&&
               System.Array.TrueForAll(strideJoints,joint=>joint))return true;

            var bones=visual.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
            strideHips=Bone("Hips");
            strideSpine=Bone("Spine");
            strideJoints=new[]{Bone("Thigh.L"),Bone("Shin.L"),Bone("Foot.L"),
                               Bone("Thigh.R"),Bone("Shin.R"),Bone("Foot.R")};
            return strideHips&&strideSpine&&System.Array.TrueForAll(strideJoints,joint=>joint);
        }

        // Sample contact poses on the same clock as the hits. Hold extension briefly,
        // then spend the rest of the beat on recoil and the next windup.
        float SampleUltimate(float t){
            float phase,turn=0;
            string clip;
            if(Tool==0){
                float Boundary(int index)=>index switch{
                    0=>0,6=>KickStart,7=>UltimateDuration,_=>(beats[index-1]+beats[index])*.5f
                };
                int i=0;
                while(i<6&&t>Boundary(i+1))i++;
                float a=Boundary(i),b=Boundary(i+1);
                float contact=beats[i];
                bool kick=KickBeat(i);
                clip=kick?"FlyKick":"Punch";
                float pose=kick?.5f:.42f;
                phase=t<contact ? pose*Mathf.InverseLerp(a,contact,t)
                    : Mathf.Lerp(pose,1,Mathf.InverseLerp(contact+(i==6?.12f:.0125f),b,t));
                float side=i%2==0?1:-1;
                turn=side*(18*Ease(0,.2f,phase)-22*Ease(.2f,.42f,phase)+4*Ease(.5f,1,phase));
                if(i==6)turn-=360*Ease(0,.49f,phase);
            }else if(Tool==1){
                clip="ArcIn";
                // Keep the bar extended, dipping between passes. Only the rig spins.
                if(t<beats[0]){
                    phase=.46f*Mathf.InverseLerp(0,beats[0],t);
                    turn=38*Ease(0,.31f,t)-52*Ease(.31f,beats[0],t);
                }else if(t<beats[6]){
                    int i=0;
                    while(t>=beats[i+1])i++;
                    float u=Mathf.InverseLerp(beats[i],beats[i+1],t);
                    turn=-14-360*(i+u);
                    phase=.46f+.073f*Mathf.Sin(u*2*Mathf.PI);
                }else{
                    // Carry the same swing through two revolutions. Brake into
                    // the rising strike, let the shoulder follow through, then settle.
                    float hit=beats[^1];
                    float u=Mathf.InverseLerp(beats[6],hit,t);
                    float follow=Mathf.InverseLerp(hit,hit+.27f,t);
                    turn=-14-720*(u+u*(1-u)*(.1f+.52f*u))
                         -42*follow*(2-follow)+56*Ease(hit+.27f,UltimateDuration,t);
                    phase=.46f+.54f*Ease(hit+.17f,UltimateDuration,t);
                }
            }else{
                clip="ArcDown";
                float hit=beats[^1];
                float release=CutterWindup;
                phase=.14f*Ease(0,.74f,t)+.105f*Ease(.74f,release,t)
                     +.295f*Mathf.InverseLerp(release,hit,t)+.12f*Ease(hit,hit+.12f,t)
                     +.34f*Ease(hit+.12f,UltimateDuration,t);
                turn=27*Ease(0,release,t)-39*Ease(release,hit,t)+12*Ease(hit+.15f,UltimateDuration,t);
            }
            var action=animationPlayer[clip].clip;
            visual.localRotation=visualRest;
            // Save the evaluated walk/run legs before sampling the full-body strike.
            if(Bar&&EnsureStrideRig()){
                // The held attack frame has one foot in the air. Let walk fade
                // into idle on stops, and only plant for a stationary downswing.
                bool keepGait=chargingCutter||locomotion is "Walk" or "Run";
                strideWeight=Mathf.MoveTowards(strideWeight,keepGait?1:0,Time.deltaTime*8);
                if(UsingCutters)gaitRoot=new Pose(strideHips.position,strideHips.rotation);
                for(int i=0;i<strideJoints.Length;i++)stridePose[i]=strideJoints[i].localRotation;
            }else strideWeight=0; // Fall back to the full-body strike if the gait rig is unavailable.
            action.SampleAnimation(visual.gameObject,phase*action.length);
            if(UsingCutters)tour.AlignCutterWrist(phase);
            if(Bar&&strideWeight>0){
                for(int i=0;i<strideJoints.Length;i++){
                    var bone=strideJoints[i];
                    bone.localRotation=Quaternion.Slerp(bone.localRotation,stridePose[i],strideWeight);
                }
            }
            if(Tool==1&&t>=beats[6]){
                var upperArm=rightPalm.parent.parent;
                float hit=beats[^1];
                float sweep=51*Ease(beats[6],hit-.21f,t)-102*Ease(hit-.16f,hit+.16f,t)
                           +51*Ease(hit+.18f,UltimateDuration,t);
                upperArm.rotation=Quaternion.AngleAxis(sweep,transform.right)*upperArm.rotation;
            }
            return turn;
        }

        void PoseUltimate(){
            float t=UltimateTime;
            if(Time.timeScale==0)ultimateSound.Pause();
            else if(!ultimateSound.isPlaying)ultimateSound.UnPause();
            float turn=SampleUltimate(t);
            // Solve the supporting arm in its usual frame, then turn the whole pose.
            if(TorchEquipped)SupportTorch();
            else PoseFreeArm();
            visual.localRotation=Quaternion.AngleAxis(turn,Vector3.up)*visualRest;
            if(UsingCutters&&strideWeight>0){
                // ArcDown sinks and turns the pelvis. Keep the winding motion above
                // the waist while the feet follow the ground in the travel frame.
                var upper=strideSpine.rotation;
                strideHips.SetPositionAndRotation(
                    Vector3.Lerp(strideHips.position,gaitRoot.position,strideWeight),
                    Quaternion.Slerp(strideHips.rotation,gaitRoot.rotation,strideWeight));
                strideSpine.rotation=upper;
            }
            var grip=FitToolToHand();
            if(!chargingCutter&&(!tour.BlockInput||watcherCombo)){
                // Cross every marker once even when a frame skips a contact.
                while(nextBeat<beats.Length){
                    strikes.Swing(tour.cues,beats[nextBeat]-t);
                    if(t<beats[nextBeat])break;
                    int i=nextBeat++;
                    heavy=StrongBeat(i);
                    bool finish=nextBeat==beats.Length;
                    // The frozen doctor sounds like stone. No damage, aggro or breakable props.
                    if(watcherCombo){
                        strikes.Impact(tour.cues,false);
                        StrikeBurst(KickBeat(i)?ankle.position+visual.forward*.105f:grip,-transform.forward,false);
                        if(!finish)strikes.Begin(0,StrongBeat(nextBeat));
                        continue;
                    }
                    Impacts++;
                    var center=transform.position+Vector3.up*(Bar?1.03f:1.14f);
                    if(UsingCutters){
                        cutterImpact=transform.position+transform.forward*1.4f+Vector3.up*.72f;
                        ResolveSwing(center,.83f,2.1f,352,10);
                    }
                    else if(Bar)ResolveSwing(center,finish?1.92f:1.57f,.001f,finish?66:32,finish?2:1,true);
                    else ResolveSwing(center,heavy?.48f:.36f,heavy?1.47f:1.10f,finish?80:heavy?42:25,finish?2:1);
                    if(tour.InSequence||!ultimate){EndUltimate();return;}
                    if(!finish)strikes.Begin(Tool,StrongBeat(nextBeat));
                }
            }

            int beat=Mathf.Max(0,nextBeat-1);
            if(nextBeat<beats.Length&&beats[nextBeat]-t<(Tool==0&&nextBeat<6?.09f:.18f))beat=nextBeat;
            var tip=UsingCutters?cutters.TransformPoint(0,.514f,0):Bar?crowbar.TransformPoint(.014f,.649f,0)
                :KickBeat(beat)?ankle.position+visual.forward*.105f:grip;
            if(slashCount>0&&t-beats[beat]<slashPath[0].w)slashCount=0;
            heavy=StrongBeat(beat);
            DrawSwing(tip,grip,t-beats[beat]);
            DrawStrikeBursts();
            DrawUltimate(t,tip);
            if(watcherCombo){
                // Shoot across the threshold from inside recovery, clear of the open leaves.
                var arm=Vector3.zero;
                var aim=Quaternion.identity;
                FrameUltimate(ref arm,ref aim);
                var eye=transform.position+Vector3.up*1.42f+arm;
                view.transform.SetPositionAndRotation(eye,aim);
                flashlight.transform.SetPositionAndRotation(eye,aim);
            }else PlaceCamera(Time.deltaTime);
            if(t>=UltimateDuration)EndUltimate();
        }

        // Blend into an offset tracking shot before the normal wall sweep. A compressed
        // camera still points down the attack lane rather than spinning with the rig.
        void FrameUltimate(ref Vector3 arm,ref Quaternion aim){
            float t=UltimateTime;
            float blend=Ease(0,Bar?.62f:.43f,t)*(1-Ease(UltimateDuration-.59f,UltimateDuration,t));
            float end=beats[^1];
            float age=nextBeat==0?10:t-beats[nextBeat-1];
            float kick=Ease(0,.044f,age)*(1-Ease(.044f,.23f,age));
            float pull=Ease(end-.045f,end+.21f,t);
            float side,height,back;
            if(Tool==0){
                side=1.32f+.46f*Mathf.Sin(1.95f*t);
                height=.26f+.31f*Mathf.Cos(1.72f*t);
                back=1.48f+.48f*pull;
                if(watcherCombo){
                    var eye=new Vector3(1.14f-.29f*Mathf.Sin(t*1.6f),1.53f+height*.75f,
                        22.34f-.31f*pull+.08f*kick);
                    arm=eye-transform.position-Vector3.up*1.42f;
                    aim=Quaternion.LookRotation(new Vector3(2.68f,1.16f+.05f*kick,23.85f)-eye);
                    return;
                }
            }else if(Tool==1){
                float swing=Ease(3.31f,end,t);
                side=1.08f+.5f*Ease(1,3,t)+.69f*swing;
                height=.56f+1.06f*Mathf.Sin(.73f*t)-1.01f*Ease(3.41f,end-.16f,t)+.88f*Ease(end-.12f,end+.25f,t);
                back=2.36f-.84f*swing;
            }else{
                // Keep the approach aligned with the controls until the player releases.
                blend*=.15f+.85f*Ease(CutterWindup,end+.18f,t);
                float gather=Ease(.35f,3.58f,t);
                side=1.72f-.64f*gather;
                height=.66f-1.12f*gather+.89f*pull;
                back=1.57f-.38f*gather+1.15f*pull;
            }
            var shot=transform.TransformDirection(side,height+.036f*kick,-back-.09f*kick);
            arm=Vector3.Slerp(arm,shot,blend);
            var look=transform.forward*.65f-Vector3.up*(UsingCutters?.32f*pull:.34f);
            if(Tool==1)look+=Vector3.up*(.59f*Ease(end-.15f,end+.19f,t)-.2f*Ease(3.6f,end-.15f,t));
            aim=Quaternion.Slerp(aim,Quaternion.LookRotation(look-shot),blend);
        }

        void DrawUltimate(float t,Vector3 tip){
            float age=nextBeat==0?10:t-beats[nextBeat-1];
            bool finish=nextBeat==beats.Length;
            float pulse=1-Ease(0,finish?.48f:.23f,age);
            float power=Ease(0,.42f,t)*(1-Ease(beats[^1],beats[^1]+.48f,t));
            var center=transform.position;
            var impact=center+transform.forward*1.06f+Vector3.up*1.12f;
            if(UsingCutters){
                impact=finish?cutterImpact:tip;
                if(finish)center.y=cutterImpact.y-.72f;
            }
            if(Tool==1)impact+=Vector3.up*(.18f+.51f*Ease(4.41f,4.66f,t));
            ultimateLight.enabled=power+pulse>.01f;
            ultimateLight.transform.position=Vector3.Lerp(tip,impact,pulse);
            ultimateLight.intensity=power*(UsingCutters?1+3*Ease(1,3.7f,t):1.3f)+pulse*(finish?6:2);
            if(Tool==1)power*=1-.81f*Ease(3.74f,4.37f,t);
            ultimateInk.SetVector("_Origin",center);
            ultimateInk.SetVector("_Forward",transform.forward);
            ultimateInk.SetVector("_Tip",tip);
            ultimateInk.SetVector("_Impact",impact);
            if(chargingCutter&&t>=CutterWindup){
                float held=Time.time-ultimateStart-ChargeSeconds;
                t+=held;
                power*=1.25f+.21f*Mathf.Cos(held*7);
                ultimateLight.intensity+=3.5f*(1-Ease(0,.38f,held));
            }
            ultimateInk.SetVector("_Clock",new Vector4(t,age,power,finish?1:0));
            ultimateInk.SetFloat("_Tool",Tool);
            var draw=new RenderParams(ultimateInk){
                camera=view,layer=gameObject.layer,worldBounds=new Bounds(center,Vector3.one*10),
                receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*(4*48+80));
        }
#endif
    }
}
